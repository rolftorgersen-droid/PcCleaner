using System.IO;

namespace PcCleaner.Core.Cleaning;

/// <summary>De kategorier som programmet erbjuder att rensa.</summary>
public static class CleanTargets
{
    private static readonly TimeSpan OneDay = TimeSpan.FromDays(1);

    private static string LocalAppData => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    private static string RoamingAppData => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

    private static string WindowsDir => Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    public static IReadOnlyList<CleanTarget> CreateDefault() =>
    [
        new FolderContentsTarget(
            "Temporära filer",
            "Tillfälliga filer som program lämnat kvar i din användarprofil. Filer från det senaste dygnet sparas.",
            () => [Path.GetTempPath()],
            minAge: OneDay),

        new RecycleBinTarget(),

        Chromium("Google Chrome", "chrome", Path.Combine(LocalAppData, "Google", "Chrome", "User Data")),
        Chromium("Microsoft Edge", "msedge", Path.Combine(LocalAppData, "Microsoft", "Edge", "User Data")),
        Chromium("Brave", "brave", Path.Combine(LocalAppData, "BraveSoftware", "Brave-Browser", "User Data")),
        Firefox(),

        // Aldrig förvalda, och ingår inte i Snabbrensa eller veckorensningen.
        new CookieTarget(trackersOnly: true),
        new CookieTarget(trackersOnly: false),

        Teams(),
        AppCache(
            "Discord – cache",
            "discord",
            "Discord",
            Path.Combine(RoamingAppData, "discord")),
        AppCache(
            "Spotify – cache",
            "Spotify",
            "Spotify",
            Path.Combine(LocalAppData, "Spotify", "Browser")),

        new FolderContentsTarget(
            "Miniatyrbilder",
            "Förhandsvisningar av bilder och filer i Utforskaren. De skapas automatiskt igen vid behov.",
            () => [Path.Combine(LocalAppData, "Microsoft", "Windows", "Explorer")],
            pattern: "thumbcache_*.db",
            recursive: false,
            removeEmptyFolders: false),

        new FolderContentsTarget(
            "Grafikcache (shader)",
            "Förberäknade grafikprogram för spel och appar från DirectX, NVIDIA och AMD. Skapas igen automatiskt, men första starten av ett spel kan gå lite långsammare.",
            () =>
            [
                Path.Combine(LocalAppData, "D3DSCache"),
                Path.Combine(LocalAppData, "NVIDIA", "DXCache"),
                Path.Combine(LocalAppData, "NVIDIA", "GLCache"),
                Path.Combine(LocalAppData, "AMD", "DxCache"),
                Path.Combine(LocalAppData, "AMD", "DxcCache"),
            ],
            selectedByDefault: false),

        new FolderContentsTarget(
            "Felrapporter och kraschdumpar",
            "Rapporter som skapats när program har kraschat.",
            () =>
            [
                Path.Combine(LocalAppData, "Microsoft", "Windows", "WER"),
                Path.Combine(LocalAppData, "CrashDumps"),
            ]),

        new FolderContentsTarget(
            "Gamla filer i Hämtade filer",
            "Filer i mappen Hämtade filer som inte har ändrats på 90 dagar. De flyttas till papperskorgen, så de går att få tillbaka.",
            () => [ShellFiles.DownloadsFolder],
            minAge: TimeSpan.FromDays(90),
            removeEmptyFolders: false,
            selectedByDefault: false,
            recycle: true),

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

        new FolderContentsTarget(
            "Leveransoptimering",
            "Uppdateringar som Windows sparat för att dela med andra datorer. Hämtas igen vid behov.",
            () => [Path.Combine(WindowsDir, "ServiceProfiles", "NetworkService", "AppData", "Local", "Microsoft", "Windows", "DeliveryOptimization", "Cache")],
            requiresAdmin: true),

        new FolderContentsTarget(
            "Windows loggfiler",
            "Loggfiler i Windows\\Logs som är äldre än en vecka. Behövs bara vid felsökning.",
            () => [Path.Combine(WindowsDir, "Logs")],
            pattern: "*.log",
            minAge: TimeSpan.FromDays(7),
            removeEmptyFolders: false,
            requiresAdmin: true,
            selectedByDefault: false),

        new FolderContentsTarget(
            "Minnesdumpar efter krascher",
            "Filer som Windows sparar när datorn har fått en blåskärm (MEMORY.DMP och Minidump). Behövs bara om kraschen ska felsökas.",
            () => [Path.Combine(WindowsDir, "Minidump"), Path.Combine(WindowsDir, "LiveKernelReports")],
            requiresAdmin: true,
            extraFiles: () => [Path.Combine(WindowsDir, "MEMORY.DMP")]),

        new ComponentCleanupTarget(),
        new PreviousWindowsTarget(),
        new ShadowCopyTarget(),
    ];

    /// <summary>Cache för webbläsare byggda på Chromium, för alla webbläsarprofiler.</summary>
    private static FolderContentsTarget Chromium(string browser, string process, string userDataDir) =>
        new(
            $"{browser} – cache",
            $"Tillfälligt sparade webbsidor och bilder. Inloggningar och historik påverkas inte. Stäng {browser} först för bästa resultat.",
            () => ChromiumProfiles(userDataDir).SelectMany(ChromiumCacheFolders),
            isAvailable: () => Directory.Exists(userDataDir),
            processNames: [process]);

    internal static IEnumerable<string> ChromiumProfiles(string userDataDir)
    {
        if (!Directory.Exists(userDataDir))
        {
            return [];
        }

        return FileSystemSafety
            .Enumerate(() => Directory.EnumerateDirectories(userDataDir))
            .Where(dir =>
            {
                string name = Path.GetFileName(dir);
                return name == "Default" || name.StartsWith("Profile ", StringComparison.Ordinal);
            })
            .ToList();
    }

    /// <summary>Cachemapparna i en Chromium-profil (även Electron-appar och WebView2 ser ut så här).</summary>
    private static IEnumerable<string> ChromiumCacheFolders(string profile) =>
    [
        Path.Combine(profile, "Cache", "Cache_Data"),
        Path.Combine(profile, "Cache"),
        Path.Combine(profile, "Code Cache"),
        Path.Combine(profile, "GPUCache"),
        Path.Combine(profile, "Service Worker", "CacheStorage"),
    ];

    private static FolderContentsTarget Firefox()
    {
        string profilesDir = Path.Combine(LocalAppData, "Mozilla", "Firefox", "Profiles");
        return new(
            "Mozilla Firefox – cache",
            "Tillfälligt sparade webbsidor och bilder. Inloggningar och historik påverkas inte. Stäng Firefox först för bästa resultat.",
            () => FileSystemSafety
                .Enumerate(() => Directory.Exists(profilesDir) ? Directory.EnumerateDirectories(profilesDir) : Enumerable.Empty<string>())
                .Select(profile => Path.Combine(profile, "cache2"))
                .ToList(),
            isAvailable: () => Directory.Exists(profilesDir),
            processNames: ["firefox"]);
    }

    /// <summary>Microsoft Teams, både nya Teams (Store-app med WebView2) och klassiska Teams.</summary>
    private static FolderContentsTarget Teams()
    {
        string newTeams = Path.Combine(LocalAppData, "Packages", "MSTeams_8wekyb3d8bbwe", "LocalCache", "Microsoft", "MSTeams", "EBWebView");
        string classic = Path.Combine(RoamingAppData, "Microsoft", "Teams");

        return new(
            "Microsoft Teams – cache",
            "Tillfälligt sparade bilder och sidor i Teams. Inloggning, chattar och filer påverkas inte. Stäng Teams först.",
            () => ChromiumProfiles(newTeams).SelectMany(ChromiumCacheFolders).Concat(ChromiumCacheFolders(classic)).ToList(),
            isAvailable: () => Directory.Exists(newTeams) || Directory.Exists(classic),
            processNames: ["ms-teams", "Teams"]);
    }

    /// <summary>Cache för en app byggd på Electron/Chromium, t.ex. Discord eller Spotify.</summary>
    private static FolderContentsTarget AppCache(string name, string process, string app, string folder) =>
        new(
            name,
            $"Tillfälligt sparade bilder och sidor i {app}. Inloggning och inställningar påverkas inte. Stäng {app} först.",
            () => ChromiumCacheFolders(folder),
            isAvailable: () => Directory.Exists(folder),
            processNames: [process]);
}
