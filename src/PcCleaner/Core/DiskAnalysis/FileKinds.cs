using System.IO;

namespace PcCleaner.Core.DiskAnalysis;

/// <summary>Grova filtyper för diskanalysens staplar.</summary>
public enum FileKind
{
    Images,
    Videos,
    Music,
    Documents,
    Programs,
    Archives,
    Other,
}

/// <summary>Sorterar filer i filtyper efter filändelsen (.jpg, .mp4 …).</summary>
public static class FileKinds
{
    public const int Count = 7;

    private static readonly Dictionary<string, FileKind> ByExtension = Build();

    public static FileKind Of(string fileName) =>
        ByExtension.TryGetValue(Path.GetExtension(fileName), out var kind) ? kind : FileKind.Other;

    public static string Name(FileKind kind) => kind switch
    {
        FileKind.Images => L.T("Bilder", "Pictures"),
        FileKind.Videos => L.T("Filmer", "Videos"),
        FileKind.Music => L.T("Musik och ljud", "Music and audio"),
        FileKind.Documents => L.T("Dokument", "Documents"),
        FileKind.Programs => L.T("Program och installationsfiler", "Programs and installers"),
        FileKind.Archives => L.T("Arkiv och skivavbilder", "Archives and disk images"),
        _ => L.T("Övrigt (systemfiler, data, cache …)", "Other (system files, data, cache …)"),
    };

    /// <summary>Stapelns färg.</summary>
    public static string Color(FileKind kind) => kind switch
    {
        FileKind.Images => "#22C55E",
        FileKind.Videos => "#3B82F6",
        FileKind.Music => "#A855F7",
        FileKind.Documents => "#F59E0B",
        FileKind.Programs => "#EF4444",
        FileKind.Archives => "#14B8A6",
        _ => "#94A3B8",
    };

    private static Dictionary<string, FileKind> Build()
    {
        var d = new Dictionary<string, FileKind>(StringComparer.OrdinalIgnoreCase);
        void Add(FileKind kind, params string[] exts)
        {
            foreach (var e in exts)
            {
                d["." + e] = kind;
            }
        }

        Add(FileKind.Images, "jpg", "jpeg", "png", "gif", "bmp", "tif", "tiff", "heic", "heif", "webp", "raw", "cr2", "cr3", "nef", "arw", "dng", "orf", "rw2", "psd", "svg", "ico");
        Add(FileKind.Videos, "mp4", "mov", "avi", "mkv", "wmv", "m4v", "mpg", "mpeg", "mts", "m2ts", "3gp", "webm", "flv", "vob", "ts");
        Add(FileKind.Music, "mp3", "wav", "flac", "aac", "m4a", "ogg", "wma", "opus", "aiff", "alac", "mid");
        Add(FileKind.Documents, "pdf", "doc", "docx", "odt", "rtf", "txt", "xls", "xlsx", "ods", "csv", "ppt", "pptx", "odp", "pages", "numbers", "key", "epub", "md", "one");
        Add(FileKind.Programs, "exe", "msi", "msix", "msixbundle", "appx", "dll", "sys", "cab", "msp");
        Add(FileKind.Archives, "zip", "rar", "7z", "tar", "gz", "bz2", "xz", "iso", "img", "vhd", "vhdx", "vmdk", "wim", "esd");
        return d;
    }
}

/// <summary>
/// Förklaringar till stora systemfiler och systemmappar som syns i diskanalysen.
/// PcCleaner rör dem inte – texten berättar bara vad de är och vad man säkert kan göra.
/// </summary>
public static class SystemItems
{
    // (sökväg från enhetens rot, rubrik, förklaring)
    private static readonly (string Path, string Title, string Text)[] Known =
    [
        (@"hiberfil.sys", L.T("Viloläget (hiberfil.sys)", "Hibernation (hiberfil.sys)"),
            L.T("Här sparar Windows minnets innehåll när datorn går i viloläge, och vid snabbstart. Den är ofta lika stor som en stor del av datorns minne (RAM). ", "Windows saves the contents of the memory here when the computer hibernates, and for Fast Startup. It is often as large as a big part of the computer's memory (RAM). ") +
            L.T("Den kan krympas eller tas bort genom att stänga av viloläget: öppna Kommandotolken som administratör och skriv powercfg /h off – då försvinner viloläge och snabbstart. ", "It can be removed by turning off hibernation: open Command Prompt as administrator and type powercfg /h off – hibernation and Fast Startup then disappear. ") +
            L.T("Ta aldrig bort filen på annat sätt. PcCleaner rör den inte.", "Never delete the file in any other way. PcCleaner does not touch it.")),
        (@"pagefile.sys", L.T("Växlingsfilen (pagefile.sys)", "The page file (pagefile.sys)"),
            L.T("Windows använder den som extra minne när RAM inte räcker. Låt Windows sköta storleken – utan den kan program krascha när minnet tar slut. PcCleaner rör den inte.", "Windows uses it as extra memory when there is not enough RAM. Let Windows manage the size – without it, programs may crash when the memory runs out. PcCleaner does not touch it.")),
        (@"swapfile.sys", L.T("Växlingsfil för appar (swapfile.sys)", "Swap file for apps (swapfile.sys)"),
            L.T("Används av Microsoft Store-appar när de pausas. Den är liten och sköts av Windows.", "Used by Microsoft Store apps when they are paused. It is small and managed by Windows.")),
        (@"Windows\WinSxS", L.T("Windows komponentarkiv (WinSxS)", "Windows component store (WinSxS)"),
            L.T("Innehåller Windows egna delar och gamla versioner efter uppdateringar. Den ser större ut än den är, eftersom många filer delas med andra mappar. ", "Contains Windows' own parts and old versions after updates. It looks larger than it is, because many files are shared with other folders. ") +
            L.T("Ta aldrig bort något här för hand – använd Windows komponentrensning under Rensning (kräver administratör).", "Never delete anything here by hand – use Windows component cleanup under Cleanup (requires administrator).")),
        (@"Windows\Installer", L.T("Installationsfiler för program (Windows\\Installer)", "Installation files for programs (Windows\\Installer)"),
            L.T("Behövs för att kunna avinstallera, reparera och uppdatera program. Ta aldrig bort något här för hand.", "Needed to uninstall, repair and update programs. Never delete anything here by hand.")),
        (@"Windows\SoftwareDistribution", "Windows Update (SoftwareDistribution)",
            L.T("Nedladdade uppdateringar. Det som inte behövs längre rensas av Windows själv och under Rensning.", "Downloaded updates. What is no longer needed is cleaned by Windows itself and under Cleanup.")),
        (@"System Volume Information", L.T("Återställningspunkter (System Volume Information)", "Restore points (System Volume Information)"),
            L.T("Här ligger systemets återställningspunkter. Mappen går inte att öppna, så storleken syns inte här. Gamla återställningspunkter kan rensas under Rensning – den senaste behålls alltid.", "The system's restore points are stored here. The folder cannot be opened, so its size is not shown here. Old restore points can be removed under Cleanup – the latest one is always kept.")),
        (@"Windows.old", L.T("Tidigare Windows-installation (Windows.old)", "Previous Windows installation (Windows.old)"),
            L.T("Skapas när Windows uppgraderas, så att du kan gå tillbaka. Windows tar bort den själv efter en tid. Är du nöjd med uppdateringen kan den rensas under Rensning (kräver administratör).", "Created when Windows is upgraded, so that you can go back. Windows removes it by itself after a while. If you are happy with the update, it can be removed under Cleanup (requires administrator).")),
        (@"$Recycle.Bin", L.T("Papperskorgen ($Recycle.Bin)", "The Recycle Bin ($Recycle.Bin)"),
            L.T("Det du har tagit bort. Töms under Rensning eller genom att högerklicka på Papperskorgen på skrivbordet.", "What you have deleted. Emptied under Cleanup or by right-clicking the Recycle Bin on the desktop.")),
        (@"ProgramData\Package Cache", L.T("Paketcache (Package Cache)", "Package cache (Package Cache)"),
            L.T("Installationsfiler som Visual Studio och andra program behöver för att kunna uppdateras och avinstalleras. Låt den vara.", "Installation files that Visual Studio and other programs need to be updated and uninstalled. Leave it alone.")),
    ];

    /// <summary>Rubrik och förklaring för en sökväg, eller null om den inte är en känd systemfil eller systemmapp.</summary>
    public static (string Title, string Text)? Explain(string? fullPath)
    {
        if (string.IsNullOrEmpty(fullPath))
        {
            return null;
        }

        string root = Path.GetPathRoot(fullPath) ?? "";
        string rel = Path.TrimEndingDirectorySeparator(fullPath[root.Length..]);
        foreach (var k in Known)
        {
            if (string.Equals(rel, k.Path, StringComparison.OrdinalIgnoreCase))
            {
                return (k.Title, k.Text);
            }
        }

        if (rel.EndsWith(@"AppData\Local\Temp", StringComparison.OrdinalIgnoreCase))
        {
            return (L.T("Tillfälliga filer (Temp)", "Temporary files (Temp)"), L.T("Program lägger tillfälliga filer här och glömmer ofta att städa efter sig. Rensas säkert under Rensning → Tillfälliga filer.", "Programs put temporary files here and often forget to clean up after themselves. Safely cleaned under Cleanup → Temporary files."));
        }

        return null;
    }
}
