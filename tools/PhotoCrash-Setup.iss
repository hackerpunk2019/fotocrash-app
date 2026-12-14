; PhotoCrash — installer (Inno Setup 6)
; Compilato da tools/Publish-Release.ps1
; Destinazione consigliata: LocalAppData (senza admin) oppure Program Files.

#define MyAppName "PhotoCrash"
#ifndef MyAppVersion
  #define MyAppVersion "0.0.0"
#endif
#define MyAppPublisher "PhD Curzi F.L"
#define MyAppURL "https://github.com/hackerpunk2019/fotocrash-app/releases"
#ifndef MyAppSource
  #define MyAppSource "..\_release\stage"
#endif
#ifndef MyAppOutputDir
  #define MyAppOutputDir "..\_release"
#endif
#ifndef MyAppOutputBase
  #define MyAppOutputBase "PhotoCrash-Setup-win-x64"
#endif

[Setup]
AppId={{8F2C4A1E-9B7D-4E6F-A1C3-PhotoCrashWPF01}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={localappdata}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
LicenseFile={#MyAppSource}\LICENSE
OutputDir={#MyAppOutputDir}
OutputBaseFilename={#MyAppOutputBase}
SetupIconFile={#MyAppSource}\Assets\app.ico
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\PhotoCrash.exe
VersionInfoVersion={#MyAppVersion}.0
VersionInfoCompany={#MyAppPublisher}
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyAppVersion}

[Languages]
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Crea icona sul Desktop"; GroupDescription: "Opzioni aggiuntive:"; Flags: unchecked

[Files]
Source: "{#MyAppSource}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\PhotoCrash.exe"
Name: "{group}\Disinstalla {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\PhotoCrash.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\PhotoCrash.exe"; Description: "Avvia {#MyAppName}"; Flags: nowait postinstall skipifsilent
