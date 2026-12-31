using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using PcCleaner.Core.Cleaning;
using PcCleaner.Core.DiskAnalysis;

namespace PcCleaner.Core.Duplicates;

/// <summary>Filer med exakt samma innehåll. Den första är den som föreslås att behålla.</summary>
public sealed record DuplicateGroup(long FileSize, IReadOnlyList<FileItem> Files)
{
    /// <summary>Så mycket som frigörs om bara en fil behålls.</summary>
    public long Reclaimable => FileSize * (Files.Count - 1);
}

public sealed record DuplicateProgress(string Text, double Percent);

/// <param name="CloudOnly">Filer som bara finns i molnet och därför inte jämfördes.</param>
public sealed record DuplicateResult(IReadOnlyList<DuplicateGroup> Groups, int FilesChecked, int CloudOnly, TimeSpan Duration);

/// <summary>Resultatet av att flytta en kopia till papperskorgen. <paramref name="Problem"/> är null om det gick bra.</summary>
public sealed record RemoveResult(string Path, long Bytes, string? Problem);

/// <summary>
/// Letar efter filer med exakt samma innehåll. Först jämförs storleken, sedan början av filen och
/// till sist hela innehållet (SHA-256). Namnet spelar ingen roll. Inget ändras under sökningen.
/// </summary>
public static partial class DuplicateFinder
{
    private const int HeadBytes = 64 * 1024;

    // Filen finns bara i molnet (OneDrive). Att läsa den skulle ladda ner den.
    private const FileAttributes CloudOnlyAttributes =
        (FileAttributes)0x400000 | (FileAttributes)0x40000 | FileAttributes.Offline;

    public static DuplicateResult Find(
        IEnumerable<string> folders, long minBytes, IProgress<DuplicateProgress>? progress, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var report = Stopwatch.StartNew();
        int cloudOnly = 0;
        var bySize = new Dictionary<long, List<FileItem>>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int count = 0;

        foreach (var file in Enumerate(folders, () => cloudOnly++, ct))
        {
            // Tomma filer är alltid "lika" men tar ingen plats.
            if (file.Bytes < Math.Max(1, minBytes) || !seen.Add(file.Path))
            {
                continue;
            }

            count++;
            if (!bySize.TryGetValue(file.Bytes, out var list))
            {
                bySize[file.Bytes] = list = [];
            }

            list.Add(file);
            if (report.ElapsedMilliseconds > 200)
            {
                report.Restart();
                progress?.Report(new DuplicateProgress(L.T($"Letar filer… {count:N0} hittills", $"Looking for files… {count:N0} so far"), 0));
            }
        }

        var candidates = bySize.Values.Where(l => l.Count > 1).ToList();
        long totalBytes = Math.Max(1, candidates.Sum(l => l.Sum(f => f.Bytes)));
        long doneBytes = 0;
        var groups = new List<DuplicateGroup>();

        foreach (var sameSize in candidates)
        {
            long size = sameSize[0].Bytes;
            foreach (var sameHead in GroupByHash(sameSize, HeadBytes, ct))
            {
                // Små filer är redan helt lästa.
                var equal = size <= HeadBytes ? [sameHead] : GroupByHash(sameHead, long.MaxValue, ct);
                foreach (var files in equal)
                {
                    var distinct = DistinctOnDisk(files);
                    if (distinct.Count > 1)
                    {
                        groups.Add(new DuplicateGroup(size, OrderByKeep(distinct)));
                    }
                }
            }

            doneBytes += size * sameSize.Count;
            if (report.ElapsedMilliseconds > 200)
            {
                report.Restart();
                progress?.Report(new DuplicateProgress(
                    L.T($"Jämför innehållet… {groups.Count:N0} grupper med kopior hittills", $"Comparing contents… {groups.Count:N0} groups with copies so far"), 100.0 * doneBytes / totalBytes));
            }
        }

        return new DuplicateResult(
            groups.OrderByDescending(g => g.Reclaimable).ToList(), count, cloudOnly, watch.Elapsed);
    }

    /// <summary>
    /// Flyttar en kopia till papperskorgen, men bara om <paramref name="keep"/> finns kvar och
    /// innehållet fortfarande är exakt likadant. Annars rörs ingenting.
    /// </summary>
    public static RemoveResult RemoveCopy(string copy, string keep, Func<string, string?> whyProtected, Func<string, bool> recycle)
    {
        try
        {
            if (string.Equals(Path.GetFullPath(copy), Path.GetFullPath(keep), StringComparison.OrdinalIgnoreCase))
            {
                return new RemoveResult(copy, 0, L.T("Det är samma fil som den som ska behållas.", "This is the same file as the one to be kept."));
            }

            if (whyProtected(copy) is { } reason)
            {
                return new RemoveResult(copy, 0, reason);
            }

            if (!File.Exists(copy) || !File.Exists(keep))
            {
                return new RemoveResult(copy, 0, L.T("Filen eller originalet finns inte kvar.", "The file or the original no longer exists."));
            }

            if (OperatingSystem.IsWindows())
            {
                var a = FileIdentity.Get(copy);
                var b = FileIdentity.Get(keep);
                if (a is null || b is null || a == b)
                {
                    return new RemoveResult(copy, 0, L.T("Det gick inte att bekräfta att det är två olika filer.", "Could not confirm that these are two different files."));
                }
            }

            if (!SameContent(copy, keep))
            {
                return new RemoveResult(copy, 0, L.T("Filen har ändrats sedan sökningen.", "The file has changed since the search."));
            }

            long bytes = new FileInfo(copy).Length;
            return recycle(copy)
                ? new RemoveResult(copy, bytes, null)
                : new RemoveResult(copy, 0, L.T("Filen används eller kunde inte flyttas.", "The file is in use or could not be moved."));
        }
        catch (Exception ex) when (FileSystemSafety.IsExpected(ex))
        {
            return new RemoveResult(copy, 0, L.T("Filen används eller kunde inte läsas.", "The file is in use or could not be read."));
        }
    }

    /// <summary>Jämför två filer byte för byte.</summary>
    public static bool SameContent(string first, string second)
    {
        using var a = OpenRead(first);
        using var b = OpenRead(second);
        if (a.Length != b.Length)
        {
            return false;
        }

        var bufferA = new byte[128 * 1024];
        var bufferB = new byte[128 * 1024];
        while (true)
        {
            int readA = a.ReadAtLeast(bufferA, bufferA.Length, throwOnEndOfStream: false);
            int readB = b.ReadAtLeast(bufferB, bufferB.Length, throwOnEndOfStream: false);
            if (readA != readB || !bufferA.AsSpan(0, readA).SequenceEqual(bufferB.AsSpan(0, readB)))
            {
                return false;
            }

            if (readA == 0)
            {
                return true;
            }
        }
    }

    private static IEnumerable<FileItem> Enumerate(IEnumerable<string> folders, Action onCloudOnly, CancellationToken ct)
    {
        var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = 0 };
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var stack = new Stack<string>(folders.Select(f => Path.TrimEndingDirectorySeparator(Path.GetFullPath(f))));
        while (stack.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            string folder = stack.Pop();
            if (!visited.Add(folder) || ProtectedPaths.IsInProtectedTree(folder))
            {
                continue;
            }

            foreach (var entry in FileSystemSafety.Enumerate(() => new DirectoryInfo(folder).EnumerateFileSystemInfos("*", options)))
            {
                FileItem? item = null;
                try
                {
                    // Länkar följs aldrig. Mappar i OneDrive är också "reparse points" men saknar mål, och tas med.
                    if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint) && entry.LinkTarget is not null)
                    {
                        continue;
                    }

                    if (entry is DirectoryInfo dir)
                    {
                        if (!SkipFolder(dir))
                        {
                            stack.Push(dir.FullName);
                        }
                    }
                    else if (entry is FileInfo file && (file.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0)
                    {
                        if ((file.Attributes & CloudOnlyAttributes) != 0)
                        {
                            onCloudOnly();
                        }
                        else
                        {
                            item = new FileItem(file.FullName, file.Length, file.LastWriteTime);
                        }
                    }
                }
                catch (Exception ex) when (FileSystemSafety.IsExpected(ex))
                {
                    // Posten försvann eller gick inte att läsa.
                }

                if (item is not null)
                {
                    yield return item;
                }
            }
        }
    }

    /// <summary>Dolda mappar och mappar som hör till program och utveckling, där likadana filer är meningen.</summary>
    private static bool SkipFolder(DirectoryInfo dir) =>
        (dir.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0 ||
        dir.Name.StartsWith('.') ||
        dir.Name.StartsWith('$') ||
        string.Equals(dir.Name, "node_modules", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(dir.Name, "AppData", StringComparison.OrdinalIgnoreCase);

    /// <summary>Delar upp filerna efter innehållets kontrollsumma. Bara grupper med minst två filer returneras.</summary>
    private static List<List<FileItem>> GroupByHash(List<FileItem> files, long maxBytes, CancellationToken ct)
    {
        var groups = new Dictionary<string, List<FileItem>>();
        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                string hash = Hash(file.Path, maxBytes, ct);
                if (!groups.TryGetValue(hash, out var list))
                {
                    groups[hash] = list = [];
                }

                list.Add(file);
            }
            catch (Exception ex) when (FileSystemSafety.IsExpected(ex))
            {
                // Används av ett annat program eller saknar behörighet; hoppa över.
            }
        }

        return groups.Values.Where(g => g.Count > 1).ToList();
    }

    private static string Hash(string path, long maxBytes, CancellationToken ct)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var stream = OpenRead(path);
        var buffer = new byte[128 * 1024];
        long left = maxBytes;
        while (left > 0)
        {
            ct.ThrowIfCancellationRequested();
            int read = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
            if (read == 0)
            {
                break;
            }

            hash.AppendData(buffer, 0, read);
            left -= read;
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static FileStream OpenRead(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan);

    /// <summary>Tar bort sökvägar som pekar på samma fil på disken, t.ex. hårda länkar.</summary>
    private static List<FileItem> DistinctOnDisk(List<FileItem> files)
    {
        var seen = new HashSet<(uint, ulong)>();
        var result = new List<FileItem>();
        foreach (var file in files)
        {
            try
            {
                if (FileIdentity.Get(file.Path) is not { } id || seen.Add(id))
                {
                    result.Add(file);
                }
            }
            catch (Exception ex) when (FileSystemSafety.IsExpected(ex))
            {
                // Försvann eller låst; ta inte med den.
            }
        }

        return result;
    }

    /// <summary>
    /// Den som troligast är originalet först: inte ett kopienamn, inte i Hämtade filer, äldst och kortast sökväg.
    /// </summary>
    private static List<FileItem> OrderByKeep(List<FileItem> files)
    {
        string downloads = ShellFiles.DownloadsFolder + Path.DirectorySeparatorChar;
        return files
            .OrderBy(f => CopyName().IsMatch(Path.GetFileNameWithoutExtension(f.Path)) ? 1 : 0)
            .ThenBy(f => f.Path.StartsWith(downloads, StringComparison.OrdinalIgnoreCase) ? 1 : 0)
            .ThenBy(f => f.Modified)
            .ThenBy(f => f.Path.Length)
            .ThenBy(f => f.Path, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>"Bild (1)", "Bild - kopia", "Bild - Copy (2)", "Kopia av Bild".</summary>
    [GeneratedRegex(@"\(\d+\)$|\b(kopia|copy)\b", RegexOptions.IgnoreCase)]
    private static partial Regex CopyName();
}
