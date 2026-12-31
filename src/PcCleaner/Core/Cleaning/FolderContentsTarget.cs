using System.IO;

namespace PcCleaner.Core.Cleaning;

/// <summary>
/// Rensar innehållet i en eller flera mappar. Själva mapparna lämnas kvar.
/// Symboliska länkar och kopplingspunkter följs aldrig, så rensningen kan inte
/// av misstag gå vidare in i andra delar av disken.
/// </summary>
public sealed class FolderContentsTarget : CleanTarget
{
    private readonly Func<IEnumerable<string>> _roots;
    private readonly Func<bool>? _isAvailable;
    private readonly string _pattern;
    private readonly bool _recursive;
    private readonly bool _removeEmptyFolders;
    private readonly TimeSpan _minAge;
    private readonly bool _recycle;
    private readonly Func<IEnumerable<string>>? _extraFiles;

    /// <param name="roots">Mapparna vars innehåll ska rensas. Läses om vid varje analys.</param>
    /// <param name="pattern">Filmönster, t.ex. "thumbcache_*.db".</param>
    /// <param name="minAge">Filer som ändrats senare än så här lämnas kvar, eftersom de kan vara i bruk.</param>
    /// <param name="recycle">Flytta filerna till papperskorgen i stället för att ta bort dem direkt.</param>
    /// <param name="processNames">Program som bör vara stängda, t.ex. "chrome".</param>
    public FolderContentsTarget(
        (string Sv, string En) name,
        string description,
        Func<IEnumerable<string>> roots,
        string pattern = "*",
        bool recursive = true,
        bool removeEmptyFolders = true,
        TimeSpan minAge = default,
        bool requiresAdmin = false,
        bool selectedByDefault = true,
        Func<bool>? isAvailable = null,
        bool recycle = false,
        IReadOnlyList<string>? processNames = null,
        Func<IEnumerable<string>>? extraFiles = null)
        : base(name, description, requiresAdmin, selectedByDefault, processNames)
    {
        _roots = roots;
        _pattern = pattern;
        _recursive = recursive;
        _removeEmptyFolders = removeEmptyFolders;
        _minAge = minAge;
        _isAvailable = isAvailable;
        _recycle = recycle;
        _extraFiles = extraFiles;
    }

    public override bool IsAvailable => _isAvailable?.Invoke() ?? true;

    public override bool UsesRecycleBin => _recycle;

    public override IReadOnlyList<string> Locations =>
        SafeRoots().Concat(ExtraFiles().Select(f => f.FullName)).ToList();

    public override ScanResult Scan(CancellationToken ct)
    {
        long bytes = 0;
        int files = 0;
        foreach (var file in EnumerateCandidates())
        {
            ct.ThrowIfCancellationRequested();
            bytes += SafeLength(file);
            files++;
        }

        return new ScanResult(bytes, files);
    }

    public override CleanResult Clean(IProgress<int>? progress, CancellationToken ct)
    {
        long freed = 0;
        int deleted = 0;
        int skipped = 0;
        int handled = 0;

        // Listan tas fram först så att mapparna inte ändras medan de gås igenom.
        foreach (var file in EnumerateCandidates().ToList())
        {
            if (ct.IsCancellationRequested)
            {
                break;
            }

            try
            {
                long length = file.Length;
                if (_recycle)
                {
                    if (ShellFiles.MoveToRecycleBin(file.FullName))
                    {
                        freed += length;
                        deleted++;
                    }
                    else
                    {
                        skipped++;
                    }
                }
                else
                {
                    if (file.IsReadOnly)
                    {
                        file.IsReadOnly = false;
                    }

                    file.Delete();
                    freed += length;
                    deleted++;
                }
            }
            catch (Exception ex) when (FileSystemSafety.IsExpected(ex))
            {
                skipped++;
            }

            if (++handled % 100 == 0)
            {
                progress?.Report(handled);
            }
        }

        progress?.Report(handled);

        if (_removeEmptyFolders && !ct.IsCancellationRequested)
        {
            RemoveEmptyFolders();
        }

        return new CleanResult(freed, deleted, skipped);
    }

    public override IReadOnlyList<FileItem> LargestFiles(int count, CancellationToken ct)
    {
        // Behåller bara de största under genomgången, så att minnet inte fylls av stora mappar.
        var top = new PriorityQueue<FileItem, long>();
        foreach (var file in EnumerateCandidates())
        {
            ct.ThrowIfCancellationRequested();
            long length = SafeLength(file);
            top.Enqueue(new FileItem(file.FullName, length, SafeModified(file)), length);
            if (top.Count > count)
            {
                top.Dequeue();
            }
        }

        var list = new List<FileItem>(top.Count);
        while (top.Count > 0)
        {
            list.Add(top.Dequeue());
        }

        list.Reverse();
        return list;
    }

    private EnumerationOptions Options => new()
    {
        IgnoreInaccessible = true,
        RecurseSubdirectories = _recursive,
        // Dolda filer och systemfiler ska med, men länkar ska aldrig följas.
        AttributesToSkip = FileAttributes.ReparsePoint,
    };

    private DateTime Cutoff => DateTime.UtcNow - _minAge;

    /// <summary>
    /// Mapparna som finns och får rensas. En mapp som ligger inuti en annan i listan
    /// tas bort, så att samma filer inte räknas två gånger.
    /// </summary>
    private List<string> SafeRoots()
    {
        var roots = _roots()
            .Where(FileSystemSafety.IsSafeRoot)
            .Select(r => Path.TrimEndingDirectorySeparator(Path.GetFullPath(r)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return roots
            .Where(r => !roots.Any(other =>
                !ReferenceEquals(other, r) &&
                r.StartsWith(other + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    private IEnumerable<FileInfo> EnumerateCandidates()
    {
        var cutoff = Cutoff;
        foreach (string root in SafeRoots())
        {
            var files = FileSystemSafety.Enumerate(() => new DirectoryInfo(root).EnumerateFiles(_pattern, Options));
            foreach (var file in files)
            {
                if (_minAge > TimeSpan.Zero && SafeModifiedUtc(file) > cutoff)
                {
                    continue;
                }

                yield return file;
            }
        }

        foreach (var file in ExtraFiles())
        {
            if (_minAge > TimeSpan.Zero && SafeModifiedUtc(file) > cutoff)
            {
                continue;
            }

            yield return file;
        }
    }

    /// <summary>Enskilda filer som också rensas, t.ex. Windows\MEMORY.DMP. Bara riktiga filer i säkra mappar.</summary>
    private IEnumerable<FileInfo> ExtraFiles()
    {
        if (_extraFiles is null)
        {
            yield break;
        }

        foreach (string path in _extraFiles())
        {
            FileInfo? file = null;
            try
            {
                var info = new FileInfo(path);
                if (info.Exists && !info.Attributes.HasFlag(FileAttributes.ReparsePoint) &&
                    FileSystemSafety.IsSafeRoot(info.DirectoryName))
                {
                    file = info;
                }
            }
            catch (Exception ex) when (FileSystemSafety.IsExpected(ex) || ex is ArgumentException or NotSupportedException)
            {
                // Ogiltig sökväg eller oåtkomlig fil; hoppa över.
            }

            if (file is not null)
            {
                yield return file;
            }
        }
    }

    private static long SafeLength(FileInfo file)
    {
        try
        {
            return file.Length;
        }
        catch (Exception ex) when (FileSystemSafety.IsExpected(ex))
        {
            return 0;
        }
    }

    private static DateTime SafeModified(FileInfo file)
    {
        try
        {
            return file.LastWriteTime;
        }
        catch (Exception ex) when (FileSystemSafety.IsExpected(ex))
        {
            return DateTime.MinValue;
        }
    }

    private static DateTime SafeModifiedUtc(FileInfo file)
    {
        try
        {
            return file.LastWriteTimeUtc;
        }
        catch (Exception ex) when (FileSystemSafety.IsExpected(ex))
        {
            // Okänd ålder: behandla som ny, så att den lämnas kvar.
            return DateTime.MaxValue;
        }
    }

    private void RemoveEmptyFolders()
    {
        var cutoff = Cutoff;
        foreach (string root in SafeRoots())
        {
            // Djupast först, så att en mapp hinner bli tom innan dess förälder provas.
            var folders = FileSystemSafety
                .Enumerate(() => new DirectoryInfo(root).EnumerateDirectories("*", Options))
                .Where(d => _minAge <= TimeSpan.Zero || d.LastWriteTimeUtc <= cutoff)
                .Select(d => d.FullName)
                .OrderByDescending(path => path.Length)
                .ToList();

            foreach (string folder in folders)
            {
                try
                {
                    // Utan recursive tas mappen bara bort om den är tom.
                    Directory.Delete(folder, recursive: false);
                }
                catch (Exception ex) when (FileSystemSafety.IsExpected(ex))
                {
                    // Inte tom eller används; lämnas kvar.
                }
            }
        }
    }
}
