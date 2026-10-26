# PcCleaner

Ett enkelt Windows-program för att städa datorn: rensa skräpfiler, tömma papperskorgen och få en överblick över installerade program.

## Funktioner

**Rensning**
- Temporära filer i användarprofilen (filer från senaste dygnet sparas)
- Papperskorgen
- Cache för Chrome, Edge, Brave och Firefox (inloggningar och historik påverkas inte)
- Miniatyrbilder i Utforskaren
- Felrapporter och kraschdumpar
- Windows temporära filer och Windows Update-filer (kräver administratör)

Klicka **Analysera** för att se hur mycket som kan rensas, välj kategorier och klicka **Rensa**. Inget tas bort utan att du bekräftar. Filer som används av andra program hoppas över.

**Program**
- Lista över installerade program med utgivare, version, datum och storlek
- Sök och sortera
- Avinstallera via programmets egen avinstallation
- Öppna programmets installationsmapp

**Autostart**
- Program som startar vid inloggning, från registret och autostartmapparna
- Slå av och på med ett reglage, på samma sätt som Aktivitetshanteraren gör, så att ändringen syns även där och alltid kan ångras
- Visa programfilen i Utforskaren

## Installera

Ladda ner den senaste `PcCleaner-Setup-x.y.z.exe` under [Releases](https://github.com/rolftorgersen-droid/PcCleaner/releases) och kör den. .NET följer med, så inget annat behöver installeras.

Installationsfilen är inte kodsignerad, så Windows SmartScreen kan visa "Windows skyddade datorn". Klicka då på **Mer information** och sedan **Kör ändå**.

## Släppa en ny version

1. Ändra `<Version>` i `src/PcCleaner/PcCleaner.csproj` och pusha.
2. På GitHub: **Releases → Draft a new release**. Skriv en ny tagg med samma nummer, t.ex. `v0.3.0`, och klicka **Publish release**.
3. Efter några minuter har GitHub byggt installationsfilen och lagt till den i releasen.

## Krav för utveckling

- Windows 10 eller 11
- .NET 10 SDK och Visual Studio 2022 17.14 eller senare (för `.slnx`)

## Bygga och köra

Öppna `PcCleaner.slnx` i Visual Studio och tryck F5, eller från en terminal:

```
dotnet run --project src/PcCleaner
```

Programmet startar som vanlig användare. Systemkategorierna låses upp med knappen **Starta om som administratör**.

## Struktur

```
src/PcCleaner/
  Core/Cleaning/   Rensningskategorier och filhantering
  Core/Programs/   Läsning av installerade program och avinstallation
  Core/Startup/    Program som startar automatiskt
  Dialogs/         Dialogrutor i programmets stil
  ViewModels/      Logik för sidorna (MVVM)
  Views/           Sidornas utseende (XAML)
  Themes/          Färger och stilar
```
