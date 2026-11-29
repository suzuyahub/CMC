; CMC インストーラー (Inno Setup 6)
; 事前に build-release.bat で dist\release を作ってからコンパイルしてください。
; (build-release.bat は Inno Setup が入っていれば自動でこのスクリプトも実行します)

#define MyAppName "CMC"
#define MyAppVersion "1.0.0"
#define MyAppExe "CMC.exe"
#define PublishDir "..\dist\release"

[Setup]
AppId={{25516E1F-BC85-47E9-8A91-9CFC0015DC9F}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
DefaultDirName={autopf}\{#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist\installer
OutputBaseFilename=CMC_Setup_{#MyAppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#MyAppExe}
SetupIconFile=..\app.ico

[Languages]
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"

[Tasks]
Name: "autostart"; Description: "PC の起動時に CMC を自動起動する"; GroupDescription: "オプション:"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"

[Registry]
; アプリ内メニュー「起動時に自動起動」と同じキー(HKCU Run / 値名 CMC)を使用
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#MyAppName}"; ValueData: """{app}\{#MyAppExe}"""; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\{#MyAppExe}"; Description: "CMC を起動する"; Flags: nowait postinstall skipifsilent

[Code]
procedure KillCMC();
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#MyAppExe}', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  KillCMC();   { 更新インストール時に常駐中の CMC を止める }
  Result := '';
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    KillCMC();
end;
