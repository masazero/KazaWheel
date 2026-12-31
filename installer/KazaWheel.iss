#ifndef AppVersion
  #define AppVersion "0.3.3"
#endif

#ifndef SourceDir
  #define SourceDir "..\dist-standalone"
#endif

#ifndef OutputDir
  #define OutputDir "..\out\installer"
#endif

[Setup]
AppId={{B4A1E6A9-49D1-4B5D-92DF-7E8A1C9F04E2}
AppName=KazaWheel
AppVersion={#AppVersion}
AppPublisher=KazaWheel
DefaultDirName={autopf}\KazaWheel
DefaultGroupName=KazaWheel
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
OutputDir={#OutputDir}
OutputBaseFilename=KazaWheel-v{#AppVersion}-Setup
SetupIconFile=..\src\KazaWheel.App\Assets\KazaWheel.ico
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\KazaWheel.exe
CloseApplications=yes

[Languages]
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "autostart"; Description: "Windows 起動時に自動起動する（管理者権限・UAC 確認なし）"; GroupDescription: "追加オプション:"; Flags: checkedonce
Name: "desktopicon"; Description: "デスクトップにショートカットを作成する"; GroupDescription: "追加オプション:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\KazaWheel.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\scripts\register-autostart.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\KazaWheel"; Filename: "{app}\KazaWheel.exe"
Name: "{autodesktop}\KazaWheel"; Filename: "{app}\KazaWheel.exe"; Tasks: desktopicon

[Run]
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File ""{app}\register-autostart.ps1"" -ExePath ""{app}\KazaWheel.exe"""; StatusMsg: "自動起動タスクを登録しています..."; Flags: runhidden waituntilterminated; Tasks: autostart
Filename: "{app}\KazaWheel.exe"; WorkingDir: "{app}"; Description: "KazaWheel を今すぐ起動する"; Flags: nowait postinstall skipifsilent runascurrentuser

[UninstallRun]
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File ""{app}\register-autostart.ps1"" -Unregister"; Flags: runhidden waituntilterminated; RunOnceId: "RemoveKazaWheelAutoStart"

[Code]
procedure StopRunningKazaWheel();
var
  ResultCode: Integer;
begin
  Exec('taskkill.exe', '/F /IM KazaWheel.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopRunningKazaWheel();
  Result := '';
end;

function InitializeUninstall(): Boolean;
begin
  StopRunningKazaWheel();
  Result := True;
end;
