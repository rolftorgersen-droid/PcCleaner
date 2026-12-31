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
        (["securityhealth", "windows defender", "msmpeng"], L.T("Windows säkerhet", "Windows Security"),
            L.T("Visar skölden i aktivitetsfältet och varnar om något är fel med skyddet mot virus.", "Shows the shield in the taskbar and warns if something is wrong with the virus protection."), Keep),
        (["avast", "avg ", "avgui", "norton", "mcafee", "eset", "egui", "bitdefender", "kaspersky", "avp.exe", "f-secure", "fsecure", "sophos", "trend micro", "webroot"],
            L.T("Antivirusprogram", "Antivirus program"), L.T("Skyddar datorn mot virus och skadlig kod. Ska alltid starta.", "Protects the computer against viruses and malware. Should always start."), Keep),
        (["malwarebytes", "mbamtray"], "Malwarebytes",
            L.T("Skydd mot skadlig kod. Behövs om du använder Malwarebytes realtidsskydd (premium); i gratisversionen kan den stängas av.", "Protection against malware. Needed if you use Malwarebytes real-time protection (premium); in the free version it can be turned off."), Opt),

        // ---- Drivrutiner och hårdvara: låt vara
        (["realtek", "rtkaud", "ravcpl", "rtkngui", "rthdvcpl"], L.T("Realtek ljud", "Realtek audio"),
            L.T("Ljuddrivrutinens hjälpprogram – sköter t.ex. att ljudet byter till hörlurar när de kopplas in.", "Helper program for the audio driver – for example, it switches the sound to headphones when they are plugged in."), Keep),
        (["waves maxxaudio", "maxxaudio", "wavesvc"], "Waves MaxxAudio",
            L.T("Ljudinställningar och förbättring som följer med många bärbara datorer (Dell m.fl.).", "Audio settings and enhancement included with many laptops (Dell and others)."), Keep),
        (["synaptics", "syntpenh", "etdctrl", "elan smart", "elantech", "touchpad", "smart gesture"], L.T("Pekplatta (Synaptics/ELAN)", "Touchpad (Synaptics/ELAN)"),
            L.T("Hjälpprogram för pekplattan, t.ex. gester och rullning med två fingrar.", "Helper program for the touchpad, for example gestures and two-finger scrolling."), Keep),
        (["igfx", "intel graphics", "intel(r) graphics", "igcc"], L.T("Intel grafik", "Intel graphics"),
            L.T("Hjälpprogram för Intels grafikdrivrutin.", "Helper program for Intel's graphics driver."), Keep),
        (["nvidia", "nvbackend", "nvcpl", "nvtray"], "NVIDIA",
            L.T("Hjälpprogram för NVIDIA-grafikkortet (GeForce Experience, kontrollpanelen). Själva drivrutinen påverkas inte om den stängs av, men låt den vara om du är osäker.", "Helper program for the NVIDIA graphics card (GeForce Experience, control panel). The driver itself is not affected if this is turned off, but leave it on if you are unsure."), Keep),
        (["radeonsoftware", "amd software", "amdrsserv", "cnext"], "AMD Radeon",
            L.T("Hjälpprogram för AMD-grafikkortet. Själva drivrutinen påverkas inte om den stängs av, men låt den vara om du är osäker.", "Helper program for the AMD graphics card. The driver itself is not affected if this is turned off, but leave it on if you are unsure."), Keep),
        (["bluetooth", "bttray", "btsendto"], "Bluetooth",
            L.T("Hjälpprogram för Bluetooth-enheter som hörlurar, mus och tangentbord.", "Helper program for Bluetooth devices such as headphones, mice and keyboards."), Keep),
        (["hotkey", "fnhotkey", "hkcmd", "atkosd", "lenovo hotkeys"], L.T("Funktionstangenter", "Function keys"),
            L.T("Sköter specialtangenter för ljud, ljusstyrka och flygplansläge på bärbara datorer.", "Handles special keys for sound, brightness and airplane mode on laptops."), Keep),

        // ---- Uppdaterare: låt vara (säkerhet)
        (["googleupdate", "google update", "googleupdatetask"], L.T("Google uppdatering", "Google update"),
            L.T("Håller Chrome och andra Google-program uppdaterade med säkerhetsrättningar.", "Keeps Chrome and other Google programs up to date with security fixes."), Keep),
        (["microsoftedgeupdate", "edgeupdate"], L.T("Microsoft Edge uppdatering", "Microsoft Edge update"),
            L.T("Håller Edge uppdaterad med säkerhetsrättningar.", "Keeps Edge up to date with security fixes."), Keep),
        (["onedrivestandaloneupdate", "onedrive standalone update"], L.T("OneDrive uppdatering", "OneDrive update"),
            L.T("Håller OneDrive uppdaterad.", "Keeps OneDrive up to date."), Keep),
        (["adobearm", "adobe acrobat update", "acrobat update"], L.T("Adobe Acrobat uppdatering", "Adobe Acrobat update"),
            L.T("Letar efter säkerhetsuppdateringar till Adobe Reader/Acrobat. Låt den vara om du öppnar PDF-filer i Adobe.", "Checks for security updates for Adobe Reader/Acrobat. Leave it on if you open PDF files in Adobe."), Keep),

        // ---- Molnlagring och synk: valfritt
        (["onedrive"], "OneDrive",
            L.T("Synkar dina filer med molnet. Behövs om du vill att Skrivbordet, Dokument och Bilder säkerhetskopieras automatiskt. Stänger du av den synkas inget förrän du öppnar OneDrive.", "Syncs your files with the cloud. Needed if you want Desktop, Documents and Pictures to be backed up automatically. If you turn it off, nothing is synced until you open OneDrive."), Opt),
        (["dropbox"], "Dropbox", L.T("Synkar filer med Dropbox. Stängs den av synkas inget förrän du öppnar Dropbox.", "Syncs files with Dropbox. If it is turned off, nothing is synced until you open Dropbox."), Opt),
        (["googledrivefs", "google drive"], "Google Drive", L.T("Synkar filer med Google Drive. Stängs den av synkas inget förrän du öppnar Google Drive.", "Syncs files with Google Drive. If it is turned off, nothing is synced until you open Google Drive."), Opt),
        (["synology drive", "cloudstation"], "Synology Drive", L.T("Synkar filer med din Synology NAS. Stängs den av synkas inget förrän du öppnar programmet.", "Syncs files with your Synology NAS. If it is turned off, nothing is synced until you open the program."), Opt),
        (["icloud"], "iCloud", L.T("Synkar bilder och filer med Apples iCloud.", "Syncs pictures and files with Apple's iCloud."), Opt),

        // ---- Lösenord och fjärrhjälp: valfritt
        (["1password", "bitwarden", "keepass", "lastpass", "dashlane"], L.T("Lösenordshanterare", "Password manager"),
            L.T("Låser upp och fyller i lösenord. Smidigt att ha igång om du använder den varje dag.", "Unlocks and fills in passwords. Handy to have running if you use it every day."), Opt),
        (["teamviewer"], "TeamViewer",
            L.T("Fjärrhjälp. Behövs bara om någon ska kunna ansluta till datorn utan att du startar programmet – annars säkrare avstängd.", "Remote support. Only needed if someone should be able to connect to the computer without you starting the program – otherwise safer turned off."), Opt),
        (["anydesk"], "AnyDesk",
            L.T("Fjärrhjälp. Behövs bara om någon ska kunna ansluta till datorn utan att du startar programmet – annars säkrare avstängd.", "Remote support. Only needed if someone should be able to connect to the computer without you starting the program – otherwise safer turned off."), Opt),

        // ---- Tillverkarnas verktyg: valfritt
        (["lenovo vantage", "lenovovantage"], "Lenovo Vantage", L.T("Lenovos verktyg för uppdateringar av drivrutiner och batteriinställningar.", "Lenovo's tool for driver updates and battery settings."), Opt),
        (["supportassist", "dell update", "dell digital delivery"], "Dell SupportAssist", L.T("Dells verktyg för drivrutiner och felsökning.", "Dell's tool for drivers and troubleshooting."), Opt),
        (["hp support assistant", "hpsa", "hp smart", "hpwuschd"], L.T("HP-verktyg", "HP tools"), L.T("HP:s verktyg för drivrutiner, skrivare och felsökning.", "HP's tools for drivers, printers and troubleshooting."), Opt),
        (["armoury crate", "myasus", "asus live update", "asus software"], L.T("ASUS-verktyg", "ASUS tools"), L.T("ASUS verktyg för belysning, fläktar och drivrutiner.", "ASUS tools for lighting, fans and drivers."), Opt),
        (["logitech", "logioptions", "lghub", "logi options"], "Logitech",
            L.T("Inställningar för Logitech-mus och tangentbord. Behövs om du använder egna knappinställningar.", "Settings for Logitech mice and keyboards. Needed if you use your own button settings."), Opt),
        (["razer synapse", "razer"], "Razer Synapse", L.T("Inställningar och belysning för Razer-tillbehör.", "Settings and lighting for Razer accessories."), Opt),
        (["corsair", "icue"], "Corsair iCUE", L.T("Belysning och inställningar för Corsair-tillbehör.", "Lighting and settings for Corsair accessories."), Opt),

        // ---- Skärmklipp och småverktyg: valfritt
        (["sharex", "greenshot", "lightshot", "snagit"], L.T("Skärmklippsverktyg", "Screenshot tool"),
            L.T("Tar skärmbilder med Print Screen. Behövs om du vill att tangenten ska fungera direkt.", "Takes screenshots with Print Screen. Needed if you want the key to work right away."), Opt),
        (["f.lux", "flux.exe"], "f.lux", L.T("Gör skärmen varmare i färgen på kvällen. Windows har samma sak inbyggt (Nattljus).", "Makes the screen colors warmer in the evening. Windows has the same thing built in (Night light)."), Opt),
        (["everything.exe", "voidtools"], "Everything", L.T("Snabb filsökning. Behövs om du vill kunna söka direkt.", "Fast file search. Needed if you want to be able to search right away."), Opt),
        (["looper2"], "Looper2", L.T("Visar bilder och filmer i en slinga. Låt den vara om skärmen ska börja rulla av sig själv när datorn startar.", "Shows pictures and videos in a loop. Leave it on if the screen should start playing by itself when the computer starts."), Opt),

        // ---- Kommunikation: kan stängas av (eller valfritt)
        (["ms-teams", "msteams", "teams.exe", "microsoft teams"], "Microsoft Teams",
            L.T("Chatt och möten. Stängs den av startar Teams när du öppnar den – men du får inga samtal eller meddelanden innan dess.", "Chat and meetings. If it is turned off, Teams starts when you open it – but you get no calls or messages until then."), Opt),
        (["slack"], "Slack", L.T("Chatt för arbete. Stängs den av får du meddelanden först när du öppnar Slack.", "Chat for work. If it is turned off, you only get messages once you open Slack."), Opt),
        (["skype"], "Skype", L.T("Samtal och chatt. Startar när du öppnar den.", "Calls and chat. Starts when you open it."), Off),
        (["zoom"], "Zoom", L.T("Videomöten. Startar automatiskt när du klickar på en möteslänk.", "Video meetings. Starts automatically when you click a meeting link."), Off),
        (["discord"], "Discord", L.T("Chatt och röstsamtal. Startar när du öppnar den.", "Chat and voice calls. Starts when you open it."), Off),
        (["whatsapp"], "WhatsApp", L.T("Meddelanden. Startar när du öppnar den.", "Messages. Starts when you open it."), Off),
        (["telegram"], "Telegram", L.T("Meddelanden. Startar när du öppnar den.", "Messages. Starts when you open it."), Off),
        (["messenger"], "Messenger", L.T("Facebook-meddelanden. Startar när du öppnar den.", "Facebook messages. Starts when you open it."), Off),
        (["yourphone", "phoneexperiencehost", "mobil länk", "phone link"], L.T("Mobil länk", "Phone Link"),
            L.T("Kopplar mobilen till datorn (sms, bilder, samtal). Startar när du öppnar den.", "Connects your phone to the computer (texts, pictures, calls). Starts when you open it."), Off),

        // ---- Musik, spel och media: kan stängas av
        (["spotify"], "Spotify", L.T("Musik. Startar när du öppnar den.", "Music. Starts when you open it."), Off),
        (["steam"], "Steam", L.T("Spelbutik och spelstartare. Startar när du öppnar den; spel uppdateras då först.", "Game store and launcher. Starts when you open it; games are updated then."), Off),
        (["epicgameslauncher", "epic games"], "Epic Games", L.T("Spelbutik. Startar när du öppnar den.", "Game store. Starts when you open it."), Off),
        (["eadesktop", "ea app", "origin.exe"], "EA app", L.T("Spelbutik. Startar när du öppnar den.", "Game store. Starts when you open it."), Off),
        (["ubisoft", "upc.exe"], "Ubisoft Connect", L.T("Spelbutik. Startar när du öppnar den.", "Game store. Starts when you open it."), Off),
        (["battle.net"], "Battle.net", L.T("Spelbutik från Blizzard. Startar när du öppnar den.", "Game store from Blizzard. Starts when you open it."), Off),
        (["gog galaxy"], "GOG Galaxy", L.T("Spelbutik. Startar när du öppnar den.", "Game store. Starts when you open it."), Off),
        (["itunes", "ituneshelper"], "iTunes", L.T("Hjälpprogram som startar iTunes när en iPhone kopplas in. Behövs inte för att ladda telefonen.", "Helper program that starts iTunes when an iPhone is connected. Not needed to charge the phone."), Off),
        (["vlc"], "VLC", L.T("Mediaspelare. Startar när du öppnar en film.", "Media player. Starts when you open a video."), Off),
        (["utorrent", "bittorrent", "qbittorrent"], L.T("Torrentprogram", "Torrent program"), L.T("Fildelning. Startar när du öppnar det.", "File sharing. Starts when you open it."), Off),

        // ---- Webbläsare och Microsoft-extra: kan stängas av
        (["microsoftedgeautolaunch", "msedge.exe --no-startup-window"], L.T("Edge förladdning", "Edge preloading"),
            L.T("Startar Edge i bakgrunden så att den öppnas lite snabbare. Edge fungerar lika bra utan.", "Starts Edge in the background so that it opens a little faster. Edge works just as well without it."), Off),
        (["googlechromeautolaunch", "chrome.exe --no-startup-window"], L.T("Chrome i bakgrunden", "Chrome in the background"),
            L.T("Startar Chrome i bakgrunden. Chrome fungerar lika bra utan.", "Starts Chrome in the background. Chrome works just as well without it."), Off),
        (["opera browser assistant", "opera"], "Opera", L.T("Webbläsare eller dess hjälpprogram. Startar när du öppnar den.", "Web browser or its helper program. Starts when you open it."), Off),
        (["brave"], "Brave", L.T("Webbläsare. Startar när du öppnar den.", "Web browser. Starts when you open it."), Off),
        (["cortana"], "Cortana", L.T("Microsofts röstassistent. Används sällan – kan stängas av.", "Microsoft's voice assistant. Rarely used – can be turned off."), Off),
        (["copilot"], "Copilot", L.T("Microsofts AI-assistent. Startar när du öppnar den.", "Microsoft's AI assistant. Starts when you open it."), Off),
        (["send to onenote", "onenotem"], L.T("Skicka till OneNote", "Send to OneNote"), L.T("Snabbklipp till OneNote. Används sällan.", "Quick clippings to OneNote. Rarely used."), Off),
        (["gamebar", "xbox"], "Xbox / Game Bar", L.T("Spelfunktioner från Microsoft. Startar när du behöver dem.", "Gaming features from Microsoft. Start when you need them."), Off),
        (["adobe creative cloud", "creative cloud", "ccxprocess", "adobe desktop service"], "Adobe Creative Cloud",
            L.T("Adobes programstartare. Photoshop och de andra fungerar ändå – Creative Cloud startar när du öppnar dem.", "Adobe's launcher. Photoshop and the others still work – Creative Cloud starts when you open them."), Off),
        (["ccleaner"], "CCleaner", L.T("CCleaners bevakning i bakgrunden. Behövs inte för att rensa.", "CCleaner's background monitoring. Not needed for cleaning."), Off),
        (["docker desktop", "docker"], "Docker Desktop", L.T("Utvecklarverktyg. Tar mycket minne – starta det när du behöver det.", "Developer tool. Uses a lot of memory – start it when you need it."), Off),
        (["jusched", "java update"], L.T("Java uppdatering", "Java update"), L.T("Letar efter Java-uppdateringar. Behövs bara om du använder program som kräver Java.", "Checks for Java updates. Only needed if you use programs that require Java."), Opt),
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
