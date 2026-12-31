; =====================================================================
;  Installationsprogram för PcCleaner (Inno Setup 6)
;  Byggs automatiskt av GitHub Actions. Versionen skickas in med
;  /DAppVersion=x.y.z och läses från Directory.Build.props.
;  Programmet är fristående – .NET behöver inte vara installerat.
;  Bygg lokalt:  iscc /DAppVersion=1.0.0 /DPublishDir=..\publish installer\PcCleaner.iss
; =====================================================================

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef PublishDir
  #define PublishDir "..\publish"
#endif

#define AppName "PcCleaner"
#define AppExe "PcCleaner.exe"
#define AppUrl "https://rolfit.se/program/pccleaner/"
; AppId identifierar programmet vid uppdateringar och får aldrig ändras.
#define AppId "{BFC05A70-B9C5-42C8-A26D-6364CD498396}"

[Setup]
AppId={{#AppId}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Rolf Torgersen
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}
AppUpdatesURL={#AppUrl}
; Installeras för den egna användaren – inga administratörsrättigheter behövs, och
; uppdateringar inifrån programmet kan installeras utan att Windows frågar om behörighet.
; PcCleaner kan själv starta om sig som administratör när det behövs.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline
UsePreviousPrivileges=no
UsePreviousAppDir=yes
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
SetupIconFile=..\src\PcCleaner\Assets\app.ico
WizardStyle=modern
ShowLanguageDialog=auto
Compression=lzma2/max
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=..\installer-output
OutputBaseFilename=PcCleaner-Setup-{#AppVersion}
CloseApplications=yes
RestartApplications=no
VersionInfoVersion={#AppVersion}
VersionInfoProductName={#AppName}
VersionInfoDescription={#AppName} installationsprogram

[Languages]
; Windows språk avgör; engelska används om det varken är svenska eller engelska.
Name: "english"; MessagesFile: "compiler:Default.isl"
; Svenska följer med Inno Setup sedan version 6.3 (annars hämtas filen vid bygget).
#ifexist "Swedish.isl"
Name: "swedish"; MessagesFile: "Swedish.isl"
#define HasSwedish
#elif FileExists(AddBackslash(CompilerPath) + "Languages\Swedish.isl")
Name: "swedish"; MessagesFile: "compiler:Languages\Swedish.isl"
#define HasSwedish
#endif

[CustomMessages]
english.OldFound=An older version of PcCleaner is installed for all users. It is removed first – Windows may ask for permission.%n%nPcCleaner is then installed for you and can update itself.
english.OldFailed=The older version could not be removed automatically. Uninstall it from Settings → Apps and run the installation again.
english.OldFirst=An older version of PcCleaner must be uninstalled first.
english.DesktopIcon=Create a desktop shortcut
english.Extra=Extra:
english.LaunchApp=Start PcCleaner now
#ifdef HasSwedish
swedish.OldFound=En äldre version av PcCleaner är installerad för alla användare. Den tas bort först – Windows kan fråga om behörighet.%n%nDärefter installeras PcCleaner för dig och kan uppdatera sig själv.
swedish.OldFailed=Den äldre versionen kunde inte tas bort automatiskt. Avinstallera den via Inställningar → Appar och kör installationen igen.
swedish.OldFirst=En äldre version av PcCleaner behöver avinstalleras först.
swedish.DesktopIcon=Skapa en genväg på skrivbordet
swedish.Extra=Extra:
swedish.LaunchApp=Starta PcCleaner nu
#endif

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; GroupDescription: "{cm:Extra}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent
; Uppdatering inifrån programmet (tyst installation): starta PcCleaner igen när den är klar.
Filename: "{app}\{#AppExe}"; Flags: nowait; Check: WizardSilent

[UninstallDelete]
; Inställningar, historik och logg.
Type: filesandordirs; Name: "{localappdata}\PcCleaner"

[Code]
const
  OldKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#AppId}_is1';

{ Version 0.x installerades för alla användare (i Program Files). Den tas bort först,
  så att det inte finns två PcCleaner på datorn. Kräver en gång att Windows frågar om behörighet. }
function RemoveOldAllUsersVersion: Boolean;
var
  Uninstall: String;
  Code: Integer;
begin
  Result := True;
  if not RegQueryStringValue(HKLM64, OldKey, 'UninstallString', Uninstall) then
    if not RegQueryStringValue(HKLM32, OldKey, 'UninstallString', Uninstall) then
      Exit;
  Uninstall := RemoveQuotes(Uninstall);
  if not FileExists(Uninstall) then Exit;
  if not WizardSilent then
    MsgBox(CustomMessage('OldFound'), mbInformation, MB_OK);
  if not ShellExec('runas', Uninstall, '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART', '', SW_HIDE, ewWaitUntilTerminated, Code) then
  begin
    if not WizardSilent then
      MsgBox(CustomMessage('OldFailed'), mbError, MB_OK);
    Result := False;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if not RemoveOldAllUsersVersion then
    Result := CustomMessage('OldFirst');
end;
