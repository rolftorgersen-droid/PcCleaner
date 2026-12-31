using System.IO;

namespace PcCleaner.Core.DiskAnalysis;

/// <summary>
/// Platser som diskanalysen aldrig flyttar till papperskorgen: Windows, programmappar,
/// systemfiler och de viktiga mapparna i användarprofilen. Program tas bort under
/// Program, och Windows egna filer under Rensning.
/// </summary>
public static class ProtectedPaths
{
    private static readonly string[] SystemFileNames =
    [
        "pagefile.sys", "hiberfil.sys", "swapfile.sys", "DumpStack.log", "DumpStack.log.tmp", "bootmgr", "BOOTNXT",
    ];

    /// <summary>Null om sökvägen får flyttas till papperskorgen, annars en förklaring.</summary>
    public static string? WhyProtected(string path)
    {
        string full;
        try
        {
            full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return L.T("Sökvägen är ogiltig.", "The path is not valid.");
        }

        string? root = Path.GetPathRoot(full);
        if (root is null || string.Equals(full, Path.TrimEndingDirectorySeparator(root), StringComparison.OrdinalIgnoreCase))
        {
            return L.T("En hel enhet kan inte tas bort.", "An entire drive cannot be deleted.");
        }

        try
        {
            var drive = new DriveInfo(root);
            if (drive.DriveType != DriveType.Fixed)
            {
                return L.T("Papperskorgen finns bara på datorns egna hårddiskar. Ta bort filer på USB-minnen och nätverksenheter i Utforskaren.", "The Recycle Bin only exists on the computer's own hard drives. Delete files on USB drives and network drives in File Explorer.");
            }
        }
        catch (Exception ex) when (ex is ArgumentException or IOException)
        {
            return L.T("Enheten kunde inte läsas.", "The drive could not be read.");
        }

        if (SystemFileNames.Any(name => string.Equals(Path.GetFileName(full), name, StringComparison.OrdinalIgnoreCase)) &&
            string.Equals(Path.GetDirectoryName(full), Path.TrimEndingDirectorySeparator(root), StringComparison.OrdinalIgnoreCase))
        {
            return L.T("Det är en av Windows systemfiler.", "This is one of Windows' system files.");
        }

        if (IsInProtectedTree(full))
        {
            return L.T("Mappen hör till Windows eller installerade program. Avinstallera program under Program, och rensa Windows filer under Rensning.", "The folder belongs to Windows or installed programs. Uninstall programs under Programs, and clean Windows files under Cleanup.");
        }

        // De här mapparna får inte tas bort i sin helhet, men innehållet går bra.
        Environment.SpecialFolder[] exactFolders =
        [
            Environment.SpecialFolder.UserProfile,
            Environment.SpecialFolder.ApplicationData,
            Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolder.Desktop,
            Environment.SpecialFolder.MyDocuments,
            Environment.SpecialFolder.MyPictures,
            Environment.SpecialFolder.MyMusic,
            Environment.SpecialFolder.MyVideos,
            Environment.SpecialFolder.StartMenu,
        ];

        var exact = exactFolders
            .Select(Environment.GetFolderPath)
            .Append(Core.ShellFiles.DownloadsFolder)
            .Append(Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)) ?? "")
            .Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData"))
            .Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "OneDrive"))
            .Where(p => !string.IsNullOrEmpty(p))
            .Select(Path.TrimEndingDirectorySeparator);

        if (exact.Any(p => string.Equals(full, p, StringComparison.OrdinalIgnoreCase)))
        {
            return L.T("Det är en av Windows standardmappar. Den kan inte tas bort, men det går att ta bort det som finns i den.", "This is one of Windows' standard folders. It cannot be deleted, but you can delete what is inside it.");
        }

        return null;
    }

    /// <summary>
    /// Ligger i (eller är) en mapp som hör till Windows eller installerade program. Hela trädet
    /// under de här mapparna är skyddat. Sökvägen ska vara fullständig.
    /// </summary>
    public static bool IsInProtectedTree(string full)
    {
        string root = Path.GetPathRoot(full) ?? "";
        string[] protectedTrees =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            Path.Combine(root, "$Recycle.Bin"),
            Path.Combine(root, "System Volume Information"),
            Path.Combine(root, "Recovery"),
            Path.Combine(root, "Boot"),
            Path.Combine(root, "Windows.old"),
            Path.Combine(root, "$WinREAgent"),
            Path.Combine(root, "$SysReset"),
        ];

        return protectedTrees
            .Where(t => !string.IsNullOrEmpty(t))
            .Select(Path.TrimEndingDirectorySeparator)
            .Any(t => string.Equals(full, t, StringComparison.OrdinalIgnoreCase) ||
                      full.StartsWith(t + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Ligger under AppData, där program sparar inställningar.</summary>
    public static bool IsInAppData(string path) =>
        path.StartsWith(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData") + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);
}
