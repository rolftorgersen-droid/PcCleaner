using System.IO;
using System.Security;
using Microsoft.Win32;

namespace PcCleaner.Core.Programs;

public enum LeftoverKind
{
    Folder,
    RegistryKey,
}

/// <summary>Något som ett avinstallerat program har lämnat kvar.</summary>
public sealed record Leftover(LeftoverKind Kind, string Path, long SizeBytes, RegistryHive Hive = RegistryHive.CurrentUser)
{
    public string KindText => Kind == LeftoverKind.Folder ? L.T("Mapp", "Folder") : L.T("Registret", "Registry");

    public string DisplayPath => Kind == LeftoverKind.Folder
        ? Path
        : $"{(Hive == RegistryHive.LocalMachine ? "HKEY_LOCAL_MACHINE" : "HKEY_CURRENT_USER")}\\{Path}";
}

/// <summary>
/// Letar försiktigt efter rester efter en avinstallation: mappar och registernycklar
/// som har exakt programmets (eller utgivarens\programmets) namn. Bara sådant som inte
/// används av något annat installerat program föreslås, och inget tas bort utan att
/// användaren har valt det.
/// </summary>
public static class LeftoverScanner
{
    /// <summary>Namn som aldrig föreslås, eftersom de delas av många program eller av Windows.</summary>
    private static readonly HashSet<string> Protected = new(StringComparer.OrdinalIgnoreCase)
    {
        "Microsoft", "Windows", "Common Files", "Microsoft Shared", "Windows NT", "Intel", "AMD", "NVIDIA",
        "NVIDIA Corporation", "Google", "Mozilla", "Apple", "Adobe", "Packages", "Programs", "Temp", "Package Cache",
        "Microsoft.NET", "dotnet", "WindowsApps", "Classes", "Policies", "Wow6432Node", "Clients", "Software",
        "Installer", "Default", "Users", "Public", "System", "Drivers", "Realtek", "Oracle", "Java", "Steam",
    };

    public static IReadOnlyList<Leftover> Find(InstalledProgram removed, IReadOnlyList<InstalledProgram> stillInstalled)
    {
        var names = CandidateNames(removed).ToList();
        if (names.Count == 0)
        {
            return [];
        }

        string? publisher = CleanName(removed.Publisher);
        var inUse = stillInstalled
            .Where(p => p.HasInstallLocation)
            .Select(p => Normalize(p.InstallLocation!))
            .ToList();
        var otherNames = new HashSet<string>(
            stillInstalled.SelectMany(CandidateNames),
            StringComparer.OrdinalIgnoreCase);

        // Namn som ett annat installerat program också använder föreslås inte.
        names = names.Where(n => !otherNames.Contains(n)).ToList();

        var found = new List<Leftover>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddFolder(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            try
            {
                string full = Normalize(path);
                if (!seen.Add(full) || !IsSafeFolder(full) || inUse.Any(u => IsSameOrInside(u, full) || IsSameOrInside(full, u)))
                {
                    return;
                }

                found.Add(new Leftover(LeftoverKind.Folder, full, FolderSize(full)));
            }
            catch (Exception ex) when (IsExpected(ex) || ex is ArgumentException or NotSupportedException)
            {
                // Ogiltig sökväg; hoppa över.
            }
        }

        // Installationsmappen, om den finns kvar och avinstallationen inte tog bort den.
        if (removed.Kind == ProgramKind.Desktop && removed.HasInstallLocation &&
            names.Any(n => Path.GetFileName(Normalize(removed.InstallLocation!.Trim('"'))).Contains(n, StringComparison.OrdinalIgnoreCase)))
        {
            AddFolder(removed.InstallLocation!.Trim('"'));
        }

        foreach (string root in FolderRoots())
        {
            foreach (string name in names)
            {
                AddFolder(Path.Combine(root, name));
                if (publisher is not null && !Protected.Contains(publisher) && !string.Equals(publisher, name, StringComparison.OrdinalIgnoreCase))
                {
                    AddFolder(Path.Combine(root, publisher, name));
                }
            }
        }

        foreach (var (hive, view) in new[]
                 {
                     (RegistryHive.CurrentUser, RegistryView.Registry64),
                     (RegistryHive.LocalMachine, RegistryView.Registry64),
                     (RegistryHive.LocalMachine, RegistryView.Registry32),
                 })
        {
            foreach (string name in names)
            {
                AddKey(found, seen, hive, view, $@"Software\{name}");
                if (publisher is not null && !Protected.Contains(publisher) && !string.Equals(publisher, name, StringComparison.OrdinalIgnoreCase))
                {
                    AddKey(found, seen, hive, view, $@"Software\{publisher}\{name}");
                }
            }
        }

        return found;
    }

    /// <summary>
    /// Tar bort de valda resterna. Mappar flyttas till papperskorgen. Returnerar
    /// de rester som inte gick att ta bort (oftast för att administratör krävs).
    /// </summary>
    public static IReadOnlyList<Leftover> Remove(IEnumerable<Leftover> leftovers)
    {
        var failed = new List<Leftover>();
        foreach (var leftover in leftovers)
        {
            try
            {
                if (leftover.Kind == LeftoverKind.Folder)
                {
                    if (!ShellFiles.MoveToRecycleBin(leftover.Path))
                    {
                        failed.Add(leftover);
                    }
                }
                else
                {
                    // Sökvägen är den riktiga (med WOW6432Node för 32-bitarsprogram), så 64-bitarsvyn används.
                    using var baseKey = RegistryKey.OpenBaseKey(leftover.Hive, RegistryView.Registry64);
                    baseKey.DeleteSubKeyTree(leftover.Path, throwOnMissingSubKey: false);
                }

                Log.Info($"Tog bort rest: {leftover.DisplayPath}");
            }
            catch (Exception ex) when (IsExpected(ex) || ex is ArgumentException)
            {
                Log.Warning($"Rest kunde inte tas bort ({leftover.DisplayPath}): {ex.Message}");
                failed.Add(leftover);
            }
        }

        return failed;
    }

    private static void AddKey(List<Leftover> found, HashSet<string> seen, RegistryHive hive, RegistryView view, string subKey)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var key = baseKey.OpenSubKey(subKey);
            if (key is null)
            {
                return;
            }

            // 32-bitarsvyn under HKLM ligger egentligen i WOW6432Node; spara den riktiga sökvägen.
            string path = hive == RegistryHive.LocalMachine && view == RegistryView.Registry32
                ? @"Software\WOW6432Node\" + subKey["Software\\".Length..]
                : subKey;

            if (seen.Add($"{hive}|{path}"))
            {
                found.Add(new Leftover(LeftoverKind.RegistryKey, path, 0, hive));
            }
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            // Nyckeln går inte att läsa.
        }
    }

    /// <summary>Programmets namn, med och utan versionsnummer i slutet ("Foo 2.1" → "Foo").</summary>
    private static IEnumerable<string> CandidateNames(InstalledProgram program)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string? name = CleanName(program.Name);
        if (name is not null)
        {
            names.Add(name);

            string withoutVersion = System.Text.RegularExpressions.Regex
                .Replace(name, @"[\s\-_]*(v(ersion)?\s*)?\d+([.,]\d+)*\s*(\((x64|x86|64-bit|32-bit)\))?$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                .Trim();
            if (withoutVersion.Length > 0)
            {
                names.Add(withoutVersion);
            }
        }

        // Korta eller allmänna namn ger för många felträffar.
        return names.Where(n => n.Length >= 4 && !Protected.Contains(n));
    }

    private static string? CleanName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string trimmed = value.Trim().TrimEnd('.');
        foreach (char c in Path.GetInvalidFileNameChars())
        {
            if (trimmed.Contains(c))
            {
                return null;
            }
        }

        return trimmed;
    }

    private static IEnumerable<string> FolderRoots()
    {
        Environment.SpecialFolder[] folders =
        [
            Environment.SpecialFolder.ProgramFiles,
            Environment.SpecialFolder.ProgramFilesX86,
            Environment.SpecialFolder.CommonApplicationData,
            Environment.SpecialFolder.ApplicationData,
            Environment.SpecialFolder.LocalApplicationData,
        ];

        foreach (var folder in folders)
        {
            string path = Environment.GetFolderPath(folder);
            if (!string.IsNullOrEmpty(path))
            {
                yield return path;
            }
        }

        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs");
    }

    /// <summary>Bara mappar som finns, inte är länkar och ligger under någon av de kända programmapparna.</summary>
    private static bool IsSafeFolder(string full)
    {
        var info = new DirectoryInfo(full);
        if (!info.Exists || info.Attributes.HasFlag(FileAttributes.ReparsePoint) || Protected.Contains(info.Name))
        {
            return false;
        }

        return FolderRoots().Select(Normalize).Any(root => IsSameOrInside(root, full) && !string.Equals(root, full, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsSameOrInside(string parent, string child) =>
        string.Equals(parent, child, StringComparison.OrdinalIgnoreCase) ||
        child.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string path) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'))));

    private static long FolderSize(string folder)
    {
        long total = 0;
        try
        {
            var options = new EnumerationOptions
            {
                IgnoreInaccessible = true,
                RecurseSubdirectories = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
            };
            foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", options))
            {
                total += file.Length;
            }
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            // Delvis oåtkomlig; visa det som hann räknas.
        }

        return total;
    }

    private static bool IsExpected(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or SecurityException;
}
