#define MyAppName "Flame Meteor Launcher"
#ifndef MyAppVersion
  #define MyAppVersion "0.1.0"
#endif

[Setup]
AppId={{9A8B5C9E-8D47-4C18-9E9B-4CC2C35A2F10}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher=Flame Meteor
DefaultDirName={localappdata}\Programs\FlameMeteorLauncher
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesInstallIn64BitMode=x64
OutputDir=..\installer-output
OutputBaseFilename=FlameMeteorLauncher-Setup-win-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\FlameMeteorLauncher.exe
CloseApplications=yes
RestartApplications=no
VersionInfoCompany=Flame Meteor
VersionInfoDescription=Flame Meteor Launcher Setup
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyAppVersion}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"; GroupDescription: "Дополнительные ярлыки:"; Flags: unchecked

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\FlameMeteorLauncher.exe"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\FlameMeteorLauncher.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\FlameMeteorLauncher.exe"; Description: "Запустить {#MyAppName}"; Flags: postinstall nowait skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}"
