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
        FileKind.Images => "Bilder",
        FileKind.Videos => "Filmer",
        FileKind.Music => "Musik och ljud",
        FileKind.Documents => "Dokument",
        FileKind.Programs => "Program och installationsfiler",
        FileKind.Archives => "Arkiv och skivavbilder",
        _ => "Övrigt (systemfiler, data, cache …)",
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
        (@"hiberfil.sys", "Viloläget (hiberfil.sys)",
            "Här sparar Windows minnets innehåll när datorn går i viloläge, och vid snabbstart. Den är ofta lika stor som en stor del av datorns minne (RAM). " +
            "Den kan krympas eller tas bort genom att stänga av viloläget: öppna Kommandotolken som administratör och skriv powercfg /h off – då försvinner viloläge och snabbstart. " +
            "Ta aldrig bort filen på annat sätt. PcCleaner rör den inte."),
        (@"pagefile.sys", "Växlingsfilen (pagefile.sys)",
            "Windows använder den som extra minne när RAM inte räcker. Låt Windows sköta storleken – utan den kan program krascha när minnet tar slut. PcCleaner rör den inte."),
        (@"swapfile.sys", "Växlingsfil för appar (swapfile.sys)",
            "Används av Microsoft Store-appar när de pausas. Den är liten och sköts av Windows."),
        (@"Windows\WinSxS", "Windows komponentarkiv (WinSxS)",
            "Innehåller Windows egna delar och gamla versioner efter uppdateringar. Den ser större ut än den är, eftersom många filer delas med andra mappar. " +
            "Ta aldrig bort något här för hand – använd Windows komponentrensning under Rensning (kräver administratör)."),
        (@"Windows\Installer", "Installationsfiler för program (Windows\\Installer)",
            "Behövs för att kunna avinstallera, reparera och uppdatera program. Ta aldrig bort något här för hand."),
        (@"Windows\SoftwareDistribution", "Windows Update (SoftwareDistribution)",
            "Nedladdade uppdateringar. Det som inte behövs längre rensas av Windows själv och under Rensning."),
        (@"System Volume Information", "Återställningspunkter (System Volume Information)",
            "Här ligger systemets återställningspunkter. Mappen går inte att öppna, så storleken syns inte här. Gamla återställningspunkter kan rensas under Rensning – den senaste behålls alltid."),
        (@"Windows.old", "Tidigare Windows-installation (Windows.old)",
            "Skapas när Windows uppgraderas, så att du kan gå tillbaka. Windows tar bort den själv efter en tid. Är du nöjd med uppdateringen kan den rensas under Rensning (kräver administratör)."),
        (@"$Recycle.Bin", "Papperskorgen ($Recycle.Bin)",
            "Det du har tagit bort. Töms under Rensning eller genom att högerklicka på Papperskorgen på skrivbordet."),
        (@"ProgramData\Package Cache", "Paketcache (Package Cache)",
            "Installationsfiler som Visual Studio och andra program behöver för att kunna uppdateras och avinstalleras. Låt den vara."),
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
            return ("Tillfälliga filer (Temp)", "Program lägger tillfälliga filer här och glömmer ofta att städa efter sig. Rensas säkert under Rensning → Tillfälliga filer.");
        }

        return null;
    }
}
