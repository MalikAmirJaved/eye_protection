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

[Code]
const
  AppExeFileName = '{#MyAppExeName}';
  // Must match Program.MutexName in src/EyeProtection/Program.cs.
  AppMutexName = 'EyeProtection.SingleInstance.8E1C0B6A';
  // Total polling time while waiting for the app to disappear (500 ms steps).
  StopAppWaitTicks = 20;

function IsAppRunning(): Boolean;
begin
  Result := CheckForMutexes(AppMutexName);
end;

function WaitForAppExit(): Boolean;
var
  Tick: Integer;
begin
  for Tick := 1 to StopAppWaitTicks do
  begin
    if not IsAppRunning() then
    begin
      Result := True;
      Exit;
    end;
    Sleep(500);
  end;
  Result := not IsAppRunning();
end;

// Upgrades and reinstalls must not ask the user to close the app: stop it here.
// The Linux package does the same in its preinst/prerm scripts. Settings are
// written when they change, so force-terminating loses nothing.
// Note: this runs before the {app} constant is available, so it must not use it.
function StopRunningApp(): Boolean;
var
  ResultCode: Integer;
begin
  if not IsAppRunning() then
  begin
    Result := True;
    Exit;
  end;

  Log('Eye Protection is running; stopping it before continuing.');

  // Terminate every copy, wherever it was launched from (install dir or portable).
  Exec('taskkill.exe', '/f /t /im ' + AppExeFileName,
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode);

  Result := WaitForAppExit();
  if Result then
    Log('Eye Protection stopped.')
  else
    Log('Eye Protection is still running after taskkill.');
end;

function InitializeSetup(): Boolean;
begin
  Result := StopRunningApp();
  if not Result then
    MsgBox('Eye Protection is still running and could not be stopped. Close it from the tray menu, then run Setup again.',
      mbError, MB_OK);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if not StopRunningApp() then
    Result := 'Eye Protection is still running and could not be stopped. Close it from the tray menu, then run Setup again.';
end;

function InitializeUninstall(): Boolean;
begin
  Result := StopRunningApp();
  if not Result then
    MsgBox('Eye Protection is still running and could not be stopped. Close it from the tray menu, then run the uninstaller again.',
      mbError, MB_OK);
end;
