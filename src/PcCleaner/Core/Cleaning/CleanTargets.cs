using System.IO;

namespace PcCleaner.Core.Cleaning;

/// <summary>De kategorier som programmet erbjuder att rensa.</summary>
public static class CleanTargets
{
    private static readonly TimeSpan OneDay = TimeSpan.FromHours(24);

    private static string LocalAppData => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    private static string WindowsDir => Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    public static IReadOnlyList<CleanTarget> CreateDefault() =>
    [
        new FolderContentsTarget(
            "Temporära filer",
            "Tillfälliga filer som program lämnat kvar i din användarprofil. Filer från det senaste dygnet sparas.",
            () => [Path.GetTempPath()],
            minAge: OneDay),

        new RecycleBinTarget(),

        Chromium("Google Chrome", Path.Combine(LocalAppData, "Google", "Chrome", "User Data")),
        Chromium("Microsoft Edge", Path.Combine(LocalAppData, "Microsoft", "Edge", "User Data")),
        Chromium("Brave", Path.Combine(LocalAppData, "BraveSoftware", "Brave-Browser", "User Data")),
        Firefox(),

        new FolderContentsTarget(
            "Miniatyrbilder",
            "Förhandsvisningar av bilder och filer i Utforskaren. De skapas automatiskt igen vid behov.",
            () => [Path.Combine(LocalAppData, "Microsoft", "Windows", "Explorer")],
            pattern: "thumbcache_*.db",
            recursive: false,
            removeEmptyFolders: false),

        new FolderContentsTarget(
            "Felrapporter och kraschdumpar",
            "Rapporter som skapats när program har kraschat.",
            () =>
            [
                Path.Combine(LocalAppData, "Microsoft", "Windows", "WER"),
                Path.Combine(LocalAppData, "CrashDumps"),
            ]),

        new FolderContentsTarget(
            "Windows temporära filer",
            "Systemets tillfälliga filer i Windows\\Temp. Filer från det senaste dygnet sparas.",
            () => [Path.Combine(WindowsDir, "Temp")],
            minAge: OneDay,
            requiresAdmin: true),

        new FolderContentsTarget(
            "Windows Update-filer",
            "Nedladdade uppdateringar som redan är installerade. Rensa inte medan en uppdatering pågår.",
            () => [Path.Combine(WindowsDir, "SoftwareDistribution", "Download")],
            requiresAdmin: true,
            selectedByDefault: false),
    ];

    /// <summary>Cache för webbläsare byggda på Chromium, för alla webbläsarprofiler.</summary>
    private static FolderContentsTarget Chromium(string browser, string userDataDir) =>
        new(
            $"{browser} – cache",
            $"Tillfälligt sparade webbsidor och bilder. Inloggningar och historik påverkas inte. Stäng {browser} först för bästa resultat.",
            () => ChromiumCacheFolders(userDataDir),
            isAvailable: () => Directory.Exists(userDataDir));

    private static IEnumerable<string> ChromiumCacheFolders(string userDataDir)
    {
        if (!Directory.Exists(userDataDir))
        {
            yield break;
        }

        var profiles = FileSystemSafety
            .Enumerate(() => Directory.EnumerateDirectories(userDataDir))
            .Where(dir =>
            {
                string name = Path.GetFileName(dir);
                return name == "Default" || name.StartsWith("Profile ", StringComparison.Ordinal);
            });

        foreach (var profile in profiles)
        {
            yield return Path.Combine(profile, "Cache", "Cache_Data");
            yield return Path.Combine(profile, "Code Cache");
            yield return Path.Combine(profile, "GPUCache");
        }
    }

    private static FolderContentsTarget Firefox()
    {
        string profilesDir = Path.Combine(LocalAppData, "Mozilla", "Firefox", "Profiles");
        return new(
            "Mozilla Firefox – cache",
            "Tillfälligt sparade webbsidor och bilder. Inloggningar och historik påverkas inte. Stäng Firefox först för bästa resultat.",
            () => FileSystemSafety
                .Enumerate(() => Directory.Exists(profilesDir) ? Directory.EnumerateDirectories(profilesDir) : Enumerable.Empty<string>())
                .Select(profile => Path.Combine(profile, "cache2")),
            isAvailable: () => Directory.Exists(profilesDir));
    }
}
