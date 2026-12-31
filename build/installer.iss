#ifndef MBarVersion
  #define MBarVersion "1.0.0"
#endif
[Setup]
AppId={{6F0C4B7E-3B0B-4C39-9D52-6D1B7A51C0E4}
AppName=M Bar
AppVersion={#MBarVersion}
AppPublisher=Mondiro
DefaultDirName={localappdata}\Programs\M Bar
PrivilegesRequired=lowest
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
MinVersion=10.0.18362
OutputDir=..\dist
OutputBaseFilename=M-Bar-Setup-{#MBarVersion}
SetupIconFile=icon.ico
UninstallDisplayIcon={app}\MBar.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=no

[Files]
Source: "..\out\MBar.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\out\MBar.exe.config"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist

[Icons]
Name: "{autoprograms}\M Bar"; Filename: "{app}\MBar.exe"
Name: "{autodesktop}\M Bar"; Filename: "{app}\MBar.exe"

[Run]
Filename: "{app}\MBar.exe"; Flags: nowait

[UninstallRun]
Filename: "{app}\MBar.exe"; Parameters: "--quit"; RunOnceId: "quit"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "M Bar"; ValueType: none; Flags: uninsdeletevalue

[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Code: Integer;
begin
  if FileExists(ExpandConstant('{app}\MBar.exe')) then
  begin
    Exec(ExpandConstant('{app}\MBar.exe'), '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code);
    Sleep(1000);
  end;
  Result := '';
end;
