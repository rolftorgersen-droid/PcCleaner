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
            ("Temporära filer", "Temporary files"),
            L.T("Tillfälliga filer som program lämnat kvar i din användarprofil. Filer från det senaste dygnet sparas.", "Temporary files that programs have left in your user profile. Files from the last 24 hours are kept."),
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
            ("Discord – cache", "Discord – cache"),
            "discord",
            "Discord",
            Path.Combine(RoamingAppData, "discord")),
        AppCache(
            ("Spotify – cache", "Spotify – cache"),
            "Spotify",
            "Spotify",
            Path.Combine(LocalAppData, "Spotify", "Browser")),

        new FolderContentsTarget(
            ("Miniatyrbilder", "Thumbnails"),
            L.T("Förhandsvisningar av bilder och filer i Utforskaren. De skapas automatiskt igen vid behov.", "Previews of pictures and files in File Explorer. They are created again automatically when needed."),
            () => [Path.Combine(LocalAppData, "Microsoft", "Windows", "Explorer")],
            pattern: "thumbcache_*.db",
            recursive: false,
            removeEmptyFolders: false),

        new FolderContentsTarget(
            ("Grafikcache (shader)", "Graphics cache (shaders)"),
            L.T("Förberäknade grafikprogram för spel och appar från DirectX, NVIDIA och AMD. Skapas igen automatiskt, men första starten av ett spel kan gå lite långsammare.", "Precompiled graphics programs for games and apps from DirectX, NVIDIA and AMD. Created again automatically, but a game may start a little slower the first time."),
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
            ("Felrapporter och kraschdumpar", "Error reports and crash dumps"),
            L.T("Rapporter som skapats när program har kraschat.", "Reports created when programs have crashed."),
            () =>
            [
                Path.Combine(LocalAppData, "Microsoft", "Windows", "WER"),
                Path.Combine(LocalAppData, "CrashDumps"),
            ]),

        new FolderContentsTarget(
            ("Gamla filer i Hämtade filer", "Old files in Downloads"),
            L.T("Filer i mappen Hämtade filer som inte har ändrats på 90 dagar. De flyttas till papperskorgen, så de går att få tillbaka.", "Files in the Downloads folder that have not been changed for 90 days. They are moved to the Recycle Bin, so you can get them back."),
            () => [ShellFiles.DownloadsFolder],
            minAge: TimeSpan.FromDays(90),
            removeEmptyFolders: false,
            selectedByDefault: false,
            recycle: true),

        new FolderContentsTarget(
            ("Windows temporära filer", "Windows temporary files"),
            L.T("Systemets tillfälliga filer i Windows\\Temp. Filer från det senaste dygnet sparas.", "The system's temporary files in Windows\\Temp. Files from the last 24 hours are kept."),
            () => [Path.Combine(WindowsDir, "Temp")],
            minAge: OneDay,
            requiresAdmin: true),

        new FolderContentsTarget(
            ("Windows Update-filer", "Windows Update files"),
            L.T("Nedladdade uppdateringar som redan är installerade. Rensa inte medan en uppdatering pågår.", "Downloaded updates that are already installed. Do not clean while an update is in progress."),
            () => [Path.Combine(WindowsDir, "SoftwareDistribution", "Download")],
            requiresAdmin: true,
            selectedByDefault: false),

        new FolderContentsTarget(
            ("Leveransoptimering", "Delivery Optimization"),
            L.T("Uppdateringar som Windows sparat för att dela med andra datorer. Hämtas igen vid behov.", "Updates that Windows has saved to share with other computers. Downloaded again when needed."),
            () => [Path.Combine(WindowsDir, "ServiceProfiles", "NetworkService", "AppData", "Local", "Microsoft", "Windows", "DeliveryOptimization", "Cache")],
            requiresAdmin: true),

        new FolderContentsTarget(
            ("Windows loggfiler", "Windows log files"),
            L.T("Loggfiler i Windows\\Logs som är äldre än en vecka. Behövs bara vid felsökning.", "Log files in Windows\\Logs that are older than a week. Only needed for troubleshooting."),
            () => [Path.Combine(WindowsDir, "Logs")],
            pattern: "*.log",
            minAge: TimeSpan.FromDays(7),
            removeEmptyFolders: false,
            requiresAdmin: true,
            selectedByDefault: false),

        new FolderContentsTarget(
            ("Minnesdumpar efter krascher", "Memory dumps after crashes"),
            L.T("Filer som Windows sparar när datorn har fått en blåskärm (MEMORY.DMP och Minidump). Behövs bara om kraschen ska felsökas.", "Files that Windows saves when the computer has had a blue screen (MEMORY.DMP and Minidump). Only needed if the crash is going to be investigated."),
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
            ($"{browser} – cache", $"{browser} – cache"),
            L.T($"Tillfälligt sparade webbsidor och bilder. Inloggningar och historik påverkas inte. Stäng {browser} först för bästa resultat.", $"Temporarily saved web pages and images. Sign-ins and history are not affected. Close {browser} first for the best result."),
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
            ("Mozilla Firefox – cache", "Mozilla Firefox – cache"),
            L.T("Tillfälligt sparade webbsidor och bilder. Inloggningar och historik påverkas inte. Stäng Firefox först för bästa resultat.", "Temporarily saved web pages and images. Sign-ins and history are not affected. Close Firefox first for the best result."),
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
            ("Microsoft Teams – cache", "Microsoft Teams – cache"),
            L.T("Tillfälligt sparade bilder och sidor i Teams. Inloggning, chattar och filer påverkas inte. Stäng Teams först.", "Temporarily saved images and pages in Teams. Your sign-in, chats and files are not affected. Close Teams first."),
            () => ChromiumProfiles(newTeams).SelectMany(ChromiumCacheFolders).Concat(ChromiumCacheFolders(classic)).ToList(),
            isAvailable: () => Directory.Exists(newTeams) || Directory.Exists(classic),
            processNames: ["ms-teams", "Teams"]);
    }

    /// <summary>Cache för en app byggd på Electron/Chromium, t.ex. Discord eller Spotify.</summary>
    private static FolderContentsTarget AppCache((string Sv, string En) name, string process, string app, string folder) =>
        new(
            name,
            L.T($"Tillfälligt sparade bilder och sidor i {app}. Inloggning och inställningar påverkas inte. Stäng {app} först.", $"Temporarily saved images and pages in {app}. Your sign-in and settings are not affected. Close {app} first."),
            () => ChromiumCacheFolders(folder),
            isAvailable: () => Directory.Exists(folder),
            processNames: [process]);
}
