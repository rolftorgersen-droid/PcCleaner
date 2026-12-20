using System.Diagnostics;
using System.IO;
using PcCleaner.Core.Cleaning;

namespace PcCleaner.Core.DiskAnalysis;

/// <summary>En mapp i diskanalysen med total storlek för allt under den.</summary>
public sealed class FolderNode
{
    public FolderNode(string fullPath, string name, FolderNode? parent)
    {
        FullPath = fullPath;
        Name = name;
        Parent = parent;
    }

    public string FullPath { get; }

    public string Name { get; }

    public FolderNode? Parent { get; }

    public List<FolderNode> Children { get; } = [];

    /// <summary>Storleken på allt i mappen och dess undermappar.</summary>
    public long Size { get; set; }

    /// <summary>Antal filer i mappen och dess undermappar.</summary>
    public int Files { get; set; }

    /// <summary>Storlek per filtyp (index = <see cref="FileKind"/>) för allt under mappen.</summary>
    public long[] KindSizes { get; } = new long[FileKinds.Count];

    /// <summary>Mappen gick inte att läsa (oftast behörighet).</summary>
    public bool Inaccessible { get; set; }

    /// <summary>Drar av storleken från mappen och alla mappar ovanför, t.ex. efter en borttagning.</summary>
    public void Subtract(long bytes, int files, long[]? kinds = null)
    {
        for (var node = this; node is not null; node = node.Parent)
        {
            node.Size = Math.Max(0, node.Size - bytes);
            node.Files = Math.Max(0, node.Files - files);
            if (kinds is not null)
            {
                for (int k = 0; k < FileKinds.Count; k++)
                {
                    node.KindSizes[k] = Math.Max(0, node.KindSizes[k] - kinds[k]);
                }
            }
        }
    }

    /// <summary>Undermappen med en viss fullständig sökväg, var som helst under den här.</summary>
    public FolderNode? Find(string path)
    {
        if (string.Equals(FullPath, path, StringComparison.OrdinalIgnoreCase))
        {
            return this;
        }

        foreach (var child in Children)
        {
            if (path.StartsWith(child.FullPath, StringComparison.OrdinalIgnoreCase) &&
                (path.Length == child.FullPath.Length || path[child.FullPath.Length] == Path.DirectorySeparatorChar))
            {
                return child.Find(path);
            }
        }

        return null;
    }
}

/// <summary>Förloppet under en analys.</summary>
public sealed record DiskScanProgress(int Folders, int Files, long Bytes, string Current);

/// <summary>Resultatet av en analys.</summary>
public sealed record DiskScanResult(FolderNode Root, IReadOnlyList<FileItem> LargestFiles, int InaccessibleFolders, TimeSpan Duration);

/// <summary>
/// Går igenom en hel enhet eller mapp och räknar ut hur mycket varje mapp tar.
/// Länkar och kopplingspunkter följs aldrig, så inget räknas två gånger och
/// genomgången kan inte hamna i en slinga.
/// </summary>
public static class DiskScanner
{
    private const int LargestFileCount = 200;

    // FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS och RECALL_ON_OPEN: filen finns bara i molnet.
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x400000;
    private const FileAttributes RecallOnOpen = (FileAttributes)0x40000;

    private static bool IsCloudOnly(FileAttributes attributes) =>
        (attributes & (RecallOnDataAccess | RecallOnOpen | FileAttributes.Offline)) != 0;

    public static DiskScanResult Scan(string rootPath, IProgress<DiskScanProgress>? progress, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var lastReport = Stopwatch.StartNew();
        string rootFull = Path.GetFullPath(rootPath);
        string rootName = Path.GetPathRoot(rootFull) == rootFull ? rootFull : Path.GetFileName(Path.TrimEndingDirectorySeparator(rootFull));
        var root = new FolderNode(rootFull, rootName, null);

        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = false,
            AttributesToSkip = 0,
            ReturnSpecialDirectories = false,
        };

        // Alla mappar i den ordning de hittas; föräldrar kommer alltid före sina barn.
        var all = new List<FolderNode> { root };
        var stack = new Stack<FolderNode>();
        stack.Push(root);
        var largest = new PriorityQueue<FileItem, long>();
        int folders = 0;
        int files = 0;
        long bytes = 0;
        int inaccessible = 0;

        while (stack.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var folder = stack.Pop();
            folders++;

            IEnumerable<FileSystemInfo> entries;
            try
            {
                entries = new DirectoryInfo(folder.FullPath).EnumerateFileSystemInfos("*", options);
            }
            catch (Exception ex) when (FileSystemSafety.IsExpected(ex))
            {
                folder.Inaccessible = true;
                inaccessible++;
                continue;
            }

            bool any = false;
            foreach (var entry in FileSystemSafety.Enumerate(() => entries))
            {
                any = true;
                try
                {
                    if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    {
                        // Länkade mappar och kopplingspunkter följs inte. OneDrive-filer räknas bara
                        // om de verkligen ligger på datorn (inte "endast online").
                        if (entry is FileInfo linkedFile && !IsCloudOnly(linkedFile.Attributes))
                        {
                            AddFile(folder, linkedFile);
                        }

                        continue;
                    }

                    if (entry is DirectoryInfo dir)
                    {
                        var child = new FolderNode(dir.FullName, dir.Name, folder);
                        folder.Children.Add(child);
                        all.Add(child);
                        stack.Push(child);
                    }
                    else if (entry is FileInfo file)
                    {
                        AddFile(folder, file);
                    }
                }
                catch (Exception ex) when (FileSystemSafety.IsExpected(ex))
                {
                    // Posten försvann eller gick inte att läsa.
                }
            }

            if (!any)
            {
                // En tom mapp och en spärrad mapp ser likadana ut ovan; kontrollera vilket det är.
                try
                {
                    using var check = Directory.EnumerateFileSystemEntries(folder.FullPath).GetEnumerator();
                    check.MoveNext();
                }
                catch (UnauthorizedAccessException)
                {
                    folder.Inaccessible = true;
                    inaccessible++;
                }
                catch (Exception ex) when (FileSystemSafety.IsExpected(ex))
                {
                    // Försvann under tiden.
                }
            }

            if (lastReport.ElapsedMilliseconds > 200)
            {
                lastReport.Restart();
                progress?.Report(new DiskScanProgress(folders, files, bytes, folder.FullPath));
            }
        }

        // Summera från de djupaste mapparna och uppåt.
        for (int i = all.Count - 1; i > 0; i--)
        {
            var node = all[i];
            node.Parent!.Size += node.Size;
            node.Parent.Files += node.Files;
            for (int k = 0; k < FileKinds.Count; k++)
            {
                node.Parent.KindSizes[k] += node.KindSizes[k];
            }
        }

        foreach (var node in all)
        {
            node.Children.Sort((a, b) => b.Size.CompareTo(a.Size));
        }

        var list = new List<FileItem>(largest.Count);
        while (largest.Count > 0)
        {
            list.Add(largest.Dequeue());
        }

        list.Reverse();
        progress?.Report(new DiskScanProgress(folders, files, bytes, ""));
        return new DiskScanResult(root, list, inaccessible, watch.Elapsed);

        void AddFile(FolderNode owner, FileInfo file)
        {
            long length = file.Length;
            owner.Size += length;
            owner.KindSizes[(int)FileKinds.Of(file.Name)] += length;
            owner.Files++;
            files++;
            bytes += length;

            if (largest.Count < LargestFileCount)
            {
                largest.Enqueue(new FileItem(file.FullName, length, file.LastWriteTime), length);
            }
            else if (largest.TryPeek(out _, out long smallest) && length > smallest)
            {
                largest.DequeueEnqueue(new FileItem(file.FullName, length, file.LastWriteTime), length);
            }
        }
    }
}
