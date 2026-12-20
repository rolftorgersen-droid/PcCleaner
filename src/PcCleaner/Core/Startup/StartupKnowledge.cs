using System.IO;

namespace PcCleaner.Core.Startup;

/// <summary>Vad PcCleaner råder om en autostartpost.</summary>
public enum StartupAdvice
{
    /// <summary>PcCleaner känner inte igen posten.</summary>
    Unknown,

    /// <summary>Programmet fungerar ändå – det startar bara när du öppnar det.</summary>
    CanDisable,

    /// <summary>Beror på hur du använder programmet.</summary>
    Optional,

    /// <summary>Behövs för ljud, grafik, säkerhet, uppdateringar eller liknande.</summary>
    Keep,
}

/// <summary>Förklaring och råd för ett känt autostartprogram.</summary>
public sealed record StartupInfo(string Title, string Explanation, StartupAdvice Advice);

/// <summary>
/// Inbyggd kunskap om vanliga autostartprogram: vad de är och om de kan stängas av.
/// Råden är försiktiga – är det minsta tveksamt blir det "Låt vara" eller "Valfritt".
/// Posten matchas mot namnet och kommandot (t.ex. filnamnet på programmet), utan hänsyn till stora/små bokstäver.
/// Listan går att bygga ut: lägg till en rad i <see cref="Known"/>.
/// </summary>
public static class StartupKnowledge
{
    private const StartupAdvice Off = StartupAdvice.CanDisable;
    private const StartupAdvice Opt = StartupAdvice.Optional;
    private const StartupAdvice Keep = StartupAdvice.Keep;

    // (sökord, titel, förklaring, råd). Det första som passar används, så specifika sökord står före allmänna.
    private static readonly (string[] Match, string Title, string Text, StartupAdvice Advice)[] Known =
    [
        // ---- Säkerhet: låt vara
        (["securityhealth", "windows defender", "msmpeng"], "Windows säkerhet",
            "Visar skölden i aktivitetsfältet och varnar om något är fel med skyddet mot virus.", Keep),
        (["avast", "avg ", "avgui", "norton", "mcafee", "eset", "egui", "bitdefender", "kaspersky", "avp.exe", "f-secure", "fsecure", "sophos", "trend micro", "webroot"],
            "Antivirusprogram", "Skyddar datorn mot virus och skadlig kod. Ska alltid starta.", Keep),
        (["malwarebytes", "mbamtray"], "Malwarebytes",
            "Skydd mot skadlig kod. Behövs om du använder Malwarebytes realtidsskydd (premium); i gratisversionen kan den stängas av.", Opt),

        // ---- Drivrutiner och hårdvara: låt vara
        (["realtek", "rtkaud", "ravcpl", "rtkngui", "rthdvcpl"], "Realtek ljud",
            "Ljuddrivrutinens hjälpprogram – sköter t.ex. att ljudet byter till hörlurar när de kopplas in.", Keep),
        (["waves maxxaudio", "maxxaudio", "wavesvc"], "Waves MaxxAudio",
            "Ljudinställningar och förbättring som följer med många bärbara datorer (Dell m.fl.).", Keep),
        (["synaptics", "syntpenh", "etdctrl", "elan smart", "elantech", "touchpad", "smart gesture"], "Pekplatta (Synaptics/ELAN)",
            "Hjälpprogram för pekplattan, t.ex. gester och rullning med två fingrar.", Keep),
        (["igfx", "intel graphics", "intel(r) graphics", "igcc"], "Intel grafik",
            "Hjälpprogram för Intels grafikdrivrutin.", Keep),
        (["nvidia", "nvbackend", "nvcpl", "nvtray"], "NVIDIA",
            "Hjälpprogram för NVIDIA-grafikkortet (GeForce Experience, kontrollpanelen). Själva drivrutinen påverkas inte om den stängs av, men låt den vara om du är osäker.", Keep),
        (["radeonsoftware", "amd software", "amdrsserv", "cnext"], "AMD Radeon",
            "Hjälpprogram för AMD-grafikkortet. Själva drivrutinen påverkas inte om den stängs av, men låt den vara om du är osäker.", Keep),
        (["bluetooth", "bttray", "btsendto"], "Bluetooth",
            "Hjälpprogram för Bluetooth-enheter som hörlurar, mus och tangentbord.", Keep),
        (["hotkey", "fnhotkey", "hkcmd", "atkosd", "lenovo hotkeys"], "Funktionstangenter",
            "Sköter specialtangenter för ljud, ljusstyrka och flygplansläge på bärbara datorer.", Keep),

        // ---- Uppdaterare: låt vara (säkerhet)
        (["googleupdate", "google update", "googleupdatetask"], "Google uppdatering",
            "Håller Chrome och andra Google-program uppdaterade med säkerhetsrättningar.", Keep),
        (["microsoftedgeupdate", "edgeupdate"], "Microsoft Edge uppdatering",
            "Håller Edge uppdaterad med säkerhetsrättningar.", Keep),
        (["onedrivestandaloneupdate", "onedrive standalone update"], "OneDrive uppdatering",
            "Håller OneDrive uppdaterad.", Keep),
        (["adobearm", "adobe acrobat update", "acrobat update"], "Adobe Acrobat uppdatering",
            "Letar efter säkerhetsuppdateringar till Adobe Reader/Acrobat. Låt den vara om du öppnar PDF-filer i Adobe.", Keep),

        // ---- Molnlagring och synk: valfritt
        (["onedrive"], "OneDrive",
            "Synkar dina filer med molnet. Behövs om du vill att Skrivbordet, Dokument och Bilder säkerhetskopieras automatiskt. Stänger du av den synkas inget förrän du öppnar OneDrive.", Opt),
        (["dropbox"], "Dropbox", "Synkar filer med Dropbox. Stängs den av synkas inget förrän du öppnar Dropbox.", Opt),
        (["googledrivefs", "google drive"], "Google Drive", "Synkar filer med Google Drive. Stängs den av synkas inget förrän du öppnar Google Drive.", Opt),
        (["synology drive", "cloudstation"], "Synology Drive", "Synkar filer med din Synology NAS. Stängs den av synkas inget förrän du öppnar programmet.", Opt),
        (["icloud"], "iCloud", "Synkar bilder och filer med Apples iCloud.", Opt),

        // ---- Lösenord och fjärrhjälp: valfritt
        (["1password", "bitwarden", "keepass", "lastpass", "dashlane"], "Lösenordshanterare",
            "Låser upp och fyller i lösenord. Smidigt att ha igång om du använder den varje dag.", Opt),
        (["teamviewer"], "TeamViewer",
            "Fjärrhjälp. Behövs bara om någon ska kunna ansluta till datorn utan att du startar programmet – annars säkrare avstängd.", Opt),
        (["anydesk"], "AnyDesk",
            "Fjärrhjälp. Behövs bara om någon ska kunna ansluta till datorn utan att du startar programmet – annars säkrare avstängd.", Opt),

        // ---- Tillverkarnas verktyg: valfritt
        (["lenovo vantage", "lenovovantage"], "Lenovo Vantage", "Lenovos verktyg för uppdateringar av drivrutiner och batteriinställningar.", Opt),
        (["supportassist", "dell update", "dell digital delivery"], "Dell SupportAssist", "Dells verktyg för drivrutiner och felsökning.", Opt),
        (["hp support assistant", "hpsa", "hp smart", "hpwuschd"], "HP-verktyg", "HP:s verktyg för drivrutiner, skrivare och felsökning.", Opt),
        (["armoury crate", "myasus", "asus live update", "asus software"], "ASUS-verktyg", "ASUS verktyg för belysning, fläktar och drivrutiner.", Opt),
        (["logitech", "logioptions", "lghub", "logi options"], "Logitech",
            "Inställningar för Logitech-mus och tangentbord. Behövs om du använder egna knappinställningar.", Opt),
        (["razer synapse", "razer"], "Razer Synapse", "Inställningar och belysning för Razer-tillbehör.", Opt),
        (["corsair", "icue"], "Corsair iCUE", "Belysning och inställningar för Corsair-tillbehör.", Opt),

        // ---- Skärmklipp och småverktyg: valfritt
        (["sharex", "greenshot", "lightshot", "snagit"], "Skärmklippsverktyg",
            "Tar skärmbilder med Print Screen. Behövs om du vill att tangenten ska fungera direkt.", Opt),
        (["f.lux", "flux.exe"], "f.lux", "Gör skärmen varmare i färgen på kvällen. Windows har samma sak inbyggt (Nattljus).", Opt),
        (["everything.exe", "voidtools"], "Everything", "Snabb filsökning. Behövs om du vill kunna söka direkt.", Opt),
        (["looper2"], "Looper2", "Visar bilder och filmer i en slinga. Låt den vara om skärmen ska börja rulla av sig själv när datorn startar.", Opt),

        // ---- Kommunikation: kan stängas av (eller valfritt)
        (["ms-teams", "msteams", "teams.exe", "microsoft teams"], "Microsoft Teams",
            "Chatt och möten. Stängs den av startar Teams när du öppnar den – men du får inga samtal eller meddelanden innan dess.", Opt),
        (["slack"], "Slack", "Chatt för arbete. Stängs den av får du meddelanden först när du öppnar Slack.", Opt),
        (["skype"], "Skype", "Samtal och chatt. Startar när du öppnar den.", Off),
        (["zoom"], "Zoom", "Videomöten. Startar automatiskt när du klickar på en möteslänk.", Off),
        (["discord"], "Discord", "Chatt och röstsamtal. Startar när du öppnar den.", Off),
        (["whatsapp"], "WhatsApp", "Meddelanden. Startar när du öppnar den.", Off),
        (["telegram"], "Telegram", "Meddelanden. Startar när du öppnar den.", Off),
        (["messenger"], "Messenger", "Facebook-meddelanden. Startar när du öppnar den.", Off),
        (["yourphone", "phoneexperiencehost", "mobil länk", "phone link"], "Mobil länk",
            "Kopplar mobilen till datorn (sms, bilder, samtal). Startar när du öppnar den.", Off),

        // ---- Musik, spel och media: kan stängas av
        (["spotify"], "Spotify", "Musik. Startar när du öppnar den.", Off),
        (["steam"], "Steam", "Spelbutik och spelstartare. Startar när du öppnar den; spel uppdateras då först.", Off),
        (["epicgameslauncher", "epic games"], "Epic Games", "Spelbutik. Startar när du öppnar den.", Off),
        (["eadesktop", "ea app", "origin.exe"], "EA app", "Spelbutik. Startar när du öppnar den.", Off),
        (["ubisoft", "upc.exe"], "Ubisoft Connect", "Spelbutik. Startar när du öppnar den.", Off),
        (["battle.net"], "Battle.net", "Spelbutik från Blizzard. Startar när du öppnar den.", Off),
        (["gog galaxy"], "GOG Galaxy", "Spelbutik. Startar när du öppnar den.", Off),
        (["itunes", "ituneshelper"], "iTunes", "Hjälpprogram som startar iTunes när en iPhone kopplas in. Behövs inte för att ladda telefonen.", Off),
        (["vlc"], "VLC", "Mediaspelare. Startar när du öppnar en film.", Off),
        (["utorrent", "bittorrent", "qbittorrent"], "Torrentprogram", "Fildelning. Startar när du öppnar det.", Off),

        // ---- Webbläsare och Microsoft-extra: kan stängas av
        (["microsoftedgeautolaunch", "msedge.exe --no-startup-window"], "Edge förladdning",
            "Startar Edge i bakgrunden så att den öppnas lite snabbare. Edge fungerar lika bra utan.", Off),
        (["googlechromeautolaunch", "chrome.exe --no-startup-window"], "Chrome i bakgrunden",
            "Startar Chrome i bakgrunden. Chrome fungerar lika bra utan.", Off),
        (["opera browser assistant", "opera"], "Opera", "Webbläsare eller dess hjälpprogram. Startar när du öppnar den.", Off),
        (["brave"], "Brave", "Webbläsare. Startar när du öppnar den.", Off),
        (["cortana"], "Cortana", "Microsofts röstassistent. Används sällan – kan stängas av.", Off),
        (["copilot"], "Copilot", "Microsofts AI-assistent. Startar när du öppnar den.", Off),
        (["send to onenote", "onenotem"], "Skicka till OneNote", "Snabbklipp till OneNote. Används sällan.", Off),
        (["gamebar", "xbox"], "Xbox / Game Bar", "Spelfunktioner från Microsoft. Startar när du behöver dem.", Off),
        (["adobe creative cloud", "creative cloud", "ccxprocess", "adobe desktop service"], "Adobe Creative Cloud",
            "Adobes programstartare. Photoshop och de andra fungerar ändå – Creative Cloud startar när du öppnar dem.", Off),
        (["ccleaner"], "CCleaner", "CCleaners bevakning i bakgrunden. Behövs inte för att rensa.", Off),
        (["docker desktop", "docker"], "Docker Desktop", "Utvecklarverktyg. Tar mycket minne – starta det när du behöver det.", Off),
        (["jusched", "java update"], "Java uppdatering", "Letar efter Java-uppdateringar. Behövs bara om du använder program som kräver Java.", Opt),
    ];

    /// <summary>Förklaring och råd för en post, eller null om den är okänd.</summary>
    public static StartupInfo? Lookup(StartupEntry entry)
    {
        string name = entry.Name.ToLowerInvariant();
        string command = entry.Command.ToLowerInvariant();
        string file = (entry.FilePath is null ? "" : Path.GetFileName(entry.FilePath)).ToLowerInvariant();
        string publisher = (entry.Publisher ?? "").ToLowerInvariant();

        foreach (var k in Known)
        {
            foreach (var m in k.Match)
            {
                if (name.Contains(m) || file.Contains(m) || command.Contains(m) || (m.Length > 5 && publisher.Contains(m)))
                {
                    return new StartupInfo(k.Title, k.Text, k.Advice);
                }
            }
        }

        return null;
    }
}
