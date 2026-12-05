; Inno Setup script for Eye Protection.
; Build with: ISCC.exe /DMyAppVersion=1.0.0 /DSourceExe=..\..\artifacts\windows\eye_protection.exe eye_protection.iss

#define MyAppName "Eye Protection"
#define MyAppExeName "eye_protection.exe"

#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif

#ifndef SourceExe
  #define SourceExe "..\..\artifacts\windows\eye_protection.exe"
#endif

[Setup]
AppId={{9B5CA39E-DD9D-4038-9D03-BAF7B556E8C4}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher=Eye Protection
DefaultDirName={localappdata}\Programs\Eye Protection
DefaultGroupName=Eye Protection
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=..\..\artifacts\windows
OutputBaseFilename=EyeProtection-{#MyAppVersion}-setup
SetupIconFile=..\..\src\EyeProtection\Assets\eye_protection.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
AppMutex=EyeProtection.SingleInstance.8E1C0B6A

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional icons:"; Flags: unchecked

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Registry]
; Remove the app's optional autostart value during uninstall.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "Eye Protection"; Flags: uninsdeletevalue

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}"
