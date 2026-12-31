# PcCleaner – instruktioner för Claude

PcCleaner är ett WPF-program (.NET 10, Windows 10/11) av Rolf Torgersen som städar datorn på ett säkert sätt: skräpfiler, cache, program och deras rester samt autostart.
Commits och dokumentation skrivs på **svenska**. Användaren skriver ofta från telefonen.

**Programmet finns på svenska och engelska.** Varje text som användaren ser skrivs på båda språken på samma ställe:
`L.T("Mapp", "Folder")` i koden och `{l:T 'Mapp', 'Folder'}` i XAML (se `src/PcCleaner/L.cs`). Loggen är bara på svenska.
Avgör aldrig något i koden med en översatt text: sidorna har fasta nycklar i `Pages` (MainViewModel.cs) och
rensningens kategorier har `CleanTarget.Key` (det svenska namnet – byt det inte, då glöms användarens sparade val).

## Ändringar och släpp

Rolf testar själv i Visual Studio innan något släpps. Repot är publikt, så GitHub Actions är gratis: arbetsflödet **Kontroll**
kontrollerar varje push. Publiceringen körs **bara vid släpp**.

1. **Gör ändringen** på en gren (eller direkt på `main` om Rolf vill), följ befintlig stil och pusha.
   Rolf hämtar i Visual Studio, bygger och testar. Vänta tills **Kontroll** är grön innan du svarar
   att ändringen är klar – är den röd, läs loggen, rätta och pusha igen.
2. **När Rolf säger "släpp":**
   - Höj versionen i `Directory.Build.props` (`VersionPrefix`): rättningar → PATCH, nya funktioner → MINOR.
   - Skriv ett nytt avsnitt överst i `CHANGELOG.md`: `## [X.Y.Z] – ÅÅÅÅ-MM-DD` med punkter som börjar med
     `**Nytt**:`, `**Förbättrat**:` eller `**Rättat**:` (skrivet för användaren). Skriv samma avsnitt på
     engelska i `CHANGELOG.en.md` (`**New**:`, `**Improved**:`, `**Fixed**:`). Uppdatera versionen i `README.md` om den står där.
   - Commit till `main` med **`[släpp]`** i meddelandet (t.ex. `X.Y.Z: … [släpp]`) – vid merge av en gren:
     squash-merge med `[släpp]` i titeln. Bara då startar arbetsflödet **Bygg** och publicerar release `vX.Y.Z`
     på GitHub och filerna på `rolfit.se/program/pccleaner/`. Commits utan `[släpp]` kontrolleras bara, inget publiceras.
   - Rött bygge: läs loggen, rätta och gör en ny commit med `[släpp]`. Hoppa aldrig över eller stäng av kontroller.
3. **Kontrollera** att `https://rolfit.se/program/pccleaner/version.json` visar den nya versionen och svara Rolf kort:
   vad som ändrades, ny version och länken https://rolfit.se/program/pccleaner/.

Säg ärligt att programmet inte har körts i molnmiljön – kontrollen där är att koden kompilerar och att installationsfilen byggs.

## Bra att veta

- Uppdateringar i programmet: `src/PcCleaner/Core/Updates/Updater.cs` läser `version.json` på rolfit.se (reserv: GitHub-release).
  Samma lösning i alla Rolfs program (CaptureScreen, IPTV Player, Looper2, NetInfo, NetTester, PcCleaner, PcInfo) – håll dem lika.
- Bygget och publiceringen: `.github/workflows/build.yml`. FTP-uppgifterna finns som hemligheter
  (`ROLFIT_FTP_HOST`, `ROLFIT_FTP_USER`, `ROLFIT_FTP_PASSWORD`).
- Nedladdningssidan: `web/template.html` + `web/build_page.py` bygger både `index.html` (svenska) och `en.html` (engelska).
  Texter skrivs på båda språken i mallen: `{{T:svenska||engelska}}`. Ska bara sidan ändras: commit på `main` med **`[sida]`**
  startar arbetsflödet **Sida**, som laddar upp sidan utan att röra programmet eller versionen.
- Kortet på programsidan `rolfit.se/program/`: `web/card.json` (namn, ikon, beskrivning) + `web/program_card.py`.
  Vid publicering hämtar bygget sidan från servern och lägger in/uppdaterar kortet; andra programs kort lämnas orörda.
  Versionen på kortet läses automatiskt från `version.json`.
- Allt som tar bort filer eller program ska vara försiktigt: hellre lämna något kvar än ta bort fel sak. Ändra aldrig skydden för vad som får rensas utan att Rolf uttryckligen ber om det.
- Kontrollen körs på alla grenar, men bara bygget från `main` publicerar.
