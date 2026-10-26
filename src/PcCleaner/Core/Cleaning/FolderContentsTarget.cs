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

    /// <param name="roots">Mapparna vars innehåll ska rensas. Läses om vid varje analys.</param>
    /// <param name="pattern">Filmönster, t.ex. "thumbcache_*.db".</param>
    /// <param name="minAge">Filer som ändrats senare än så här lämnas kvar, eftersom de kan vara i bruk.</param>
    public FolderContentsTarget(
        string name,
        string description,
        Func<IEnumerable<string>> roots,
        string pattern = "*",
        bool recursive = true,
        bool removeEmptyFolders = true,
        TimeSpan minAge = default,
        bool requiresAdmin = false,
        bool selectedByDefault = true,
        Func<bool>? isAvailable = null)
        : base(name, description, requiresAdmin, selectedByDefault)
    {
        _roots = roots;
        _pattern = pattern;
        _recursive = recursive;
        _removeEmptyFolders = removeEmptyFolders;
        _minAge = minAge;
        _isAvailable = isAvailable;
    }

    public override bool IsAvailable => _isAvailable?.Invoke() ?? true;

    public override ScanResult Scan()
    {
        long bytes = 0;
        int files = 0;
        foreach (var file in EnumerateCandidates())
        {
            bytes += file.Length;
            files++;
        }

        return new ScanResult(bytes, files);
    }

    public override CleanResult Clean()
    {
        long freed = 0;
        int deleted = 0;
        int skipped = 0;

        // Listan tas fram först så att mapparna inte ändras medan de gås igenom.
        foreach (var file in EnumerateCandidates().ToList())
        {
            try
            {
                long length = file.Length;
                if (file.IsReadOnly)
                {
                    file.IsReadOnly = false;
                }

                file.Delete();
                freed += length;
                deleted++;
            }
            catch (Exception ex) when (FileSystemSafety.IsExpected(ex))
            {
                skipped++;
            }
        }

        if (_removeEmptyFolders)
        {
            RemoveEmptyFolders();
        }

        return new CleanResult(freed, deleted, skipped);
    }

    private EnumerationOptions Options => new()
    {
        IgnoreInaccessible = true,
        RecurseSubdirectories = _recursive,
        // Dolda filer och systemfiler ska med, men länkar ska aldrig följas.
        AttributesToSkip = FileAttributes.ReparsePoint,
    };

    private DateTime Cutoff => DateTime.UtcNow - _minAge;

    private IEnumerable<string> SafeRoots() =>
        _roots().Where(FileSystemSafety.IsSafeRoot).Distinct(StringComparer.OrdinalIgnoreCase);

    private IEnumerable<FileInfo> EnumerateCandidates()
    {
        var cutoff = Cutoff;
        foreach (var root in SafeRoots())
        {
            var files = FileSystemSafety.Enumerate(() => new DirectoryInfo(root).EnumerateFiles(_pattern, Options));
            foreach (var file in files)
            {
                if (_minAge > TimeSpan.Zero && file.LastWriteTimeUtc > cutoff)
                {
                    continue;
                }

                yield return file;
            }
        }
    }

    private void RemoveEmptyFolders()
    {
        var cutoff = Cutoff;
        foreach (var root in SafeRoots())
        {
            // Djupast först, så att en mapp hinner bli tom innan dess förälder provas.
            var folders = FileSystemSafety
                .Enumerate(() => new DirectoryInfo(root).EnumerateDirectories("*", Options))
                .Where(d => _minAge <= TimeSpan.Zero || d.LastWriteTimeUtc <= cutoff)
                .Select(d => d.FullName)
                .OrderByDescending(path => path.Length)
                .ToList();

            foreach (var folder in folders)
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
