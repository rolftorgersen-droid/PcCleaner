; Installationsprogram för PcCleaner, byggs med Inno Setup 6.
; Bygg lokalt:  iscc /DAppVersion=0.2.0 /DSourceDir=..\publish installer\PcCleaner.iss
; I GitHub Actions sköts det av .github/workflows/release.yml.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\publish"
#endif

#define AppName "PcCleaner"
#define AppExe "PcCleaner.exe"
#define AppPublisher "Rolf Torgersen"
#define AppUrl "https://github.com/rolftorgersen-droid/PcCleaner"

[Setup]
; AppId identifierar programmet vid uppdateringar och får aldrig ändras.
AppId={{BFC05A70-B9C5-42C8-A26D-6364CD498396}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}/issues
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=..\dist
OutputBaseFilename=PcCleaner-Setup-{#AppVersion}
SetupIconFile=..\src\PcCleaner\Assets\app.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
WizardStyle=modern
Compression=lzma2/ultra64
SolidCompression=yes
; Stänger PcCleaner automatiskt om det är igång vid uppdatering eller avinstallation.
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "swedish"; MessagesFile: "compiler:Languages\Swedish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
; Startas som den inloggade användaren, inte som administratör.
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent runasoriginaluser
