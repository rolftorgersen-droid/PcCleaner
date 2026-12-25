# PcCleaner

Ett enkelt Windows-program för att städa datorn: rensa skräpfiler, tömma papperskorgen och få en överblick över installerade program.

## Funktioner

**Översikt**
- Datorns status: ledigt utrymme, skräp som kan rensas, autostart och programuppdateringar
- Konkreta förslag och **Snabbrensa** för tillfälliga filer och cache

**Rensning**
- Temporära filer i användarprofilen (filer från senaste dygnet sparas)
- Papperskorgen
- Cache för Chrome, Edge, Brave, Firefox, Microsoft Teams, Discord och Spotify (inloggningar och historik påverkas inte)
- **Spårare**: kakor från kända annons- och spårningsföretag i Chrome, Edge, Brave och Firefox (inloggningar påverkas inte)
- **Alla kakor** (valfritt, loggar ut dig från webbplatser). Kakor ingår aldrig i Snabbrensa eller veckorensningen
- Miniatyrbilder, grafikcache (DirectX, NVIDIA, AMD), felrapporter och kraschdumpar
- Gamla filer i Hämtade filer (äldre än 90 dagar, flyttas till papperskorgen)
- **Automatisk rensning en gång i veckan** (valfritt, via Windows Schemaläggaren): samma säkra kategorier som Snabbrensa, tyst och utan fönster
- Kräver administratör: Windows temporära filer, Windows Update-filer, leveransoptimering, Windows loggfiler, minnesdumpar, Windows komponentrensning (DISM), tidigare Windows-installation (Windows.old) och gamla återställningspunkter
- En återställningspunkt skapas före systemrensning och avinstallation

**Diskanalys**
- Vilka mappar och filer som tar mest plats, med de 200 största filerna på enheten
- Stapel med vilka sorters filer som tar plats (bilder, filmer, musik, dokument, program, arkiv)
- Förklaring av stora systemfiler och systemmappar (hiberfil.sys, pagefile.sys, WinSxS, Windows.old …)
- Flytta till papperskorgen; Windows, programmappar och systemfiler är skyddade

**Dubbletter**
- Hittar filer med exakt samma innehåll i mapparna du väljer (storlek, sedan hela innehållet – namnet spelar ingen roll)
- En av filerna behålls alltid; kopiorna du markerar flyttas till papperskorgen efter en sista jämförelse
- Windows, programmappar, dolda mappar, länkar och filer som bara finns i molnet hoppas över

**Programuppdateringar**
- Installerade program med nyare versioner, uppdateras via Windows Pakethanterare (winget)

Klicka **Analysera** för att se hur mycket som kan rensas, välj kategorier och klicka **Rensa**. **Detaljer** visar vilka mappar som rensas och de största filerna. Allt kan avbrytas, inget tas bort utan att du bekräftar, och PcCleaner varnar om webbläsaren är igång. Filer som används av andra program hoppas över. Historiken visar hur mycket som har frigjorts.

**Program**
- Vanliga program och Microsoft Store-appar med utgivare, version, datum och storlek
- Sök, filtrera och sortera; exportera listan som CSV (Excel) eller PDF
- Avinstallera via programmets egen avinstallation – därefter letar PcCleaner efter rester (mappar och registerposter) som du kan välja att ta bort
- Öppna programmets installationsmapp

**Autostart**
- Program som startar vid inloggning: registret, autostartmapparna, schemalagda uppgifter och Store-appar
- Slå av och på med ett reglage, på samma sätt som Aktivitetshanteraren gör, så att ändringen syns även där och alltid kan ångras
- Poster vars program inte finns kvar markeras med *Saknas* och kan tas bort
- **Råd** för ett 70-tal vanliga program: *Kan stängas av*, *Valfritt*, *Låt vara* eller *Okänd*, med en förklaring av vad programmet gör

**Inställningar och Om**
- Automatisk sökning efter nya versioner, varningar, historik och loggfil

## Installera

Ladda ned installationsprogrammet från **[rolfit.se/program/pccleaner](https://rolfit.se/program/pccleaner/)** och kör det.
Det installeras för den egna användaren utan administratörsrättigheter, och .NET följer med.
PcCleaner uppdaterar sig självt (*Installera nu* överst i fönstret).

Installationsfilen är inte kodsignerad, så Windows SmartScreen kan visa "Windows skyddade datorn". Klicka då på **Mer information** och sedan **Kör ändå**.

## Publicering (automatisk)

Bygget i GitHub Actions körs **bara vid släpp**: när en commit på `main` har `[släpp]` i meddelandet. Vanliga ändringar kontrolleras automatiskt (arbetsflödet *Kontroll*) men publiceras inte.

Höj versionsnumret i `Directory.Build.props` inför släppet. Då gör bygget så här:
1. bygger programmet och installationsfilen,
2. skapar en release på GitHub med ändringarna från `CHANGELOG.md`,
3. laddar upp installationsfilen, nedladdningssidan och `version.json` till **rolfit.se/program/pccleaner/** via FTP.

FTP-uppgifterna läggs in en gång under *Settings → Secrets and variables → Actions*:
`ROLFIT_FTP_HOST`, `ROLFIT_FTP_USER` och `ROLFIT_FTP_PASSWORD` (samma som för NetInfo, CaptureScreen och Looper2).
Mappen på servern är `public_html/program/pccleaner` och kan ändras med variabeln `ROLFIT_FTP_DIR_PCCLEANER`.
Saknas uppgifterna finns filerna i stället som `rolfit-pccleaner.zip` på releasen och kan laddas upp för hand.

Ett bygge som inte gäller senaste koden på `main`, eller som har en lägre version än den som redan är publicerad, publiceras aldrig.

## Krav för utveckling

- Windows 10 eller 11
- .NET 10 SDK och Visual Studio 2022 17.14 eller senare, eller Visual Studio 2026 (för `.slnx`)

## Bygga och köra

Öppna `PcCleaner.slnx` i Visual Studio och tryck F5, eller från en terminal:

```
dotnet run --project src/PcCleaner
```

Programmet startar som vanlig användare. Systemkategorierna låses upp med knappen **Starta om som administratör**.

## Struktur

```
Directory.Build.props   Versionsnummer
CHANGELOG.md            Ändringar per version (visas på rolfit.se)
installer/              Installationsprogram (Inno Setup)
web/                    Nedladdningssidan på rolfit.se
src/PcCleaner/
  Core/Cleaning/   Rensningskategorier och filhantering
  Core/Browsers/   Kakor och kända spårare
  Core/Duplicates/ Sökning efter likadana filer
  Core/Programs/   Läsning av installerade program och avinstallation
  Core/Startup/    Program som startar automatiskt
  Core/Storage/    Inställningar och historik
  Core/Updates/    Automatisk uppdatering
  Dialogs/         Dialogrutor i programmets stil
  ViewModels/      Logik för sidorna (MVVM)
  Views/           Sidornas utseende (XAML)
  Themes/          Färger och stilar
```

## Licens

PcCleaner är fritt att använda, ändra och sprida enligt [MIT-licensen](LICENSE). © 2026 Rolf Torgersen.

Programmet använder dessa bibliotek, som har egna licenser:

- [QuestPDF](https://www.questpdf.com/) – Community-licens (gratis för privatpersoner och företag under 1 MUSD i omsättning).
- System.Management – MIT.
