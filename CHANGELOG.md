# Ändringslogg

Alla viktiga ändringar i PcCleaner dokumenteras här.
Versionsnumret sätts i `Directory.Build.props` och följer [Semantic Versioning](https://semver.org/lang/sv/).

## [1.4.0] – 2026-12-31

- **Nytt**: **PcCleaner på engelska.** Välj *Svenska* eller *English* överst under *Inställningar*. Allt följer med: sidorna, råden om autostart, förklaringarna och exporten till PDF och CSV. Första gången väljs språket efter Windows. Vad som rensas är precis som förut, och dina val av kategorier finns kvar när du byter språk.
- **Nytt**: installationsprogrammet och nedladdningssidan finns också på engelska.

## [1.3.0] – 2026-12-25

- **Nytt**: **Dubbletter** – en egen sida som hittar filer med exakt samma innehåll, även om de heter olika. Välj mappar, markera kopiorna och flytta dem till papperskorgen. En av filerna behålls alltid, och innehållet jämförs en gång till innan något flyttas.
- **Nytt**: **Spårare** under *Rensning* tar bort kakor från kända annons- och spårningsföretag i Chrome, Edge, Brave och Firefox. Du förblir inloggad på dina vanliga sidor.
- **Nytt**: **Alla kakor** under *Rensning*, för dig som vill börja om helt i webbläsaren. Du loggas då ut från nästan alla webbplatser, så valet är aldrig ikryssat från början. Kakor och spårare ingår varken i Snabbrensa eller den automatiska veckorensningen, och webbläsaren måste vara stängd.

## [1.2.1] – 2026-12-25

- **Rättat**: beskrivningen på GitHub (README) stämmer nu med hur programmet byggs och släpps. Programmet fungerar som tidigare.

## [1.2.0] – 2026-12-20

- **Nytt**: **Autostart förklarar vad programmen är.** Kolumnen *Råd* visar *Kan stängas av*, *Valfritt*, *Låt vara* eller *Okänd* för ett 70-tal vanliga program (OneDrive, Teams, Spotify, Steam, Realtek-ljud, NVIDIA, antivirus, uppdaterare …). Markera en rad så förklaras vad den gör, och knappen *Sök på webben* hjälper med de okända. Sammanfattningen visar hur många påslagna som kan stängas av utan att något slutar fungera.
- **Nytt**: **Diskanalys visar vilka sorters filer som tar plats** – en stapel med bilder, filmer, musik, dokument, program, arkiv och övrigt för mappen du tittar på.
- **Nytt**: **Diskanalys förklarar stora systemfiler och systemmappar** när du markerar dem, t.ex. *hiberfil.sys* (viloläget), *pagefile.sys*, *WinSxS*, *Windows.old* och *System Volume Information* – vad de är och vad du säkert kan göra. PcCleaner rör dem inte.
- **Nytt**: **Automatisk rensning en gång i veckan** (*Inställningar*). Varje söndag kl. 12, eller nästa gång datorn är på, rensas samma säkra saker som Snabbrensa – tyst, utan fönster. Papperskorgen, Hämtade filer och dina egna filer rörs aldrig, och program som är igång hoppas över. Resultatet hamnar i historiken.
- **Förbättrat**: sidan *Om* är kortare.

## [1.1.3] – 2026-12-12

- **Förbättrat**: nytt grönt tema som matchar programikonen – knappar, markeringar, inforutor och dialogrutor.
- **Förbättrat**: Ramen längst upp (titelraden) har samma färger som programmet i Windows 11.

## [1.1.2] – 2026-12-12

- **Rättat**: logotypen i sidomenyn är nu grön, som den nya programikonen.

## [1.1.1] – 2026-12-12

- **Förbättrat**: PcCleaner har fått en ny, grön programikon, så att programmet är lättare att känna igen på skrivbordet och i aktivitetsfältet.

## [1.1.0] – 2026-11-20

- **Nytt**: startsidan **Översikt** visar datorns status – ledigt utrymme, skräp som kan rensas, autostart och programuppdateringar – med konkreta förslag och knappen **Snabbrensa**, som tar bort tillfälliga filer och cache på ett säkert sätt.
- **Nytt**: **Diskanalys** visar vilka mappar och filer som tar mest plats på en enhet. Gå ner i mapparna med dubbelklick, se de 200 största filerna och flytta det du inte behöver till papperskorgen. Windows, programmappar och systemfiler är skyddade.
- **Nytt**: **Programuppdateringar** visar installerade program som har en nyare version och uppdaterar dem med ett klick, via Windows Pakethanterare (winget).
- **Nytt**: fler rensningskategorier som kräver administratör: **tidigare Windows-installation (Windows.old)**, **minnesdumpar efter krascher** och **gamla återställningspunkter** (den senaste behålls alltid).
- **Nytt**: en **återställningspunkt** skapas automatiskt före systemrensning och avinstallation när PcCleaner körs som administratör. Kan stängas av under *Inställningar*.
- **Förbättrat**: blir något för stort för papperskorgen frågar Windows innan det tas bort permanent.

## [1.0.0] – 2026-11-06

- **Nytt**: PcCleaner uppdaterar sig självt. Vid start och var tolfte timme letar programmet efter en ny version på **rolfit.se/program/pccleaner**. Finns en visas en rad överst i fönstret med *Installera nu*, *Nyheter*, *Senare* och *Hoppa över*. Kan stängas av under *Inställningar*.
- **Nytt**: sidorna **Inställningar** och **Om PcCleaner**. Versionsnumret syns i fönstertiteln, i menyn och under Om.
- **Nytt**: fler rensningskategorier – cache för **Microsoft Teams, Discord och Spotify**, Service Worker-cache i Chrome, Edge och Brave, **grafikcache** (DirectX, NVIDIA, AMD), **gamla filer i Hämtade filer** (äldre än 90 dagar, flyttas till papperskorgen), **leveransoptimering** och **Windows loggfiler**.
- **Nytt**: **Windows komponentrensning** (DISM) som eget val. Frigör ofta flera GB men tar 5–20 minuter.
- **Nytt**: **varning om webbläsaren eller programmet är igång** innan dess cache rensas.
- **Nytt**: **Avbryt** under analys och rensning, och ett förlopp som visar hur långt det har kommit.
- **Nytt**: **Detaljer** för varje kategori: vilka mappar som rensas och de 50 största filerna.
- **Nytt**: **historik** – hur mycket som har frigjorts totalt och när du senast rensade. Valda kategorier sparas till nästa gång.
- **Nytt**: **rester efter avinstallation**. När ett program är avinstallerat letar PcCleaner efter mappar och registerposter med programmets namn och låter dig välja vad som tas bort. Mappar flyttas till papperskorgen.
- **Nytt**: **Microsoft Store-appar** visas i programlistan och kan avinstalleras.
- **Nytt**: **filter** i programlistan (vanliga program, Store-appar, installerade senaste 30 dagarna, stora program) och **export** av listan som **CSV** för Excel eller **PDF**.
- **Nytt**: **schemalagda uppgifter** och **Store-appar** som startar vid inloggning visas under Autostart och kan slås av och på.
- **Nytt**: **trasiga autostartposter** (där programmet inte finns kvar) markeras med *Saknas* och kan tas bort.
- **Nytt**: **loggfil** i `%LocalAppData%\PcCleaner\logg` som hjälper vid felsökning. Alla fel loggas, även de i bakgrunden.
- **Förbättrat**: om du säger nej i Windows fråga vid *Starta om som administratör* eller vid en avinstallation får du nu ett besked i stället för att ingenting händer.
- **Ändrat**: installeras för den egna användaren utan administratörsrättigheter och är fristående (.NET behövs inte). En äldre version installerad för alla användare tas bort automatiskt.
- **Ändrat**: kräver Windows 10 version 2004 eller senare, eller Windows 11.

## [0.2.0] – 2026-10-26

- Fliken **Autostart**: slå av och på program som startar vid inloggning.
- Installationsfil som byggs när en release publiceras på GitHub.

## [0.1.0] – 2026-10-26

- Första versionen: rensning av temporära filer, papperskorgen, webbläsarcache, miniatyrbilder och kraschrapporter, samt lista över installerade program med avinstallation.
