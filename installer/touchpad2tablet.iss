; Touchpad2Tablet installer.
;
; Per-user by design: everything the app needs (the exe, the scripts, the shortcuts) lives under
; %LOCALAPPDATA%, so installing and upgrading never needs an administrator. The one thing that does need
; one - the kernel driver for the virtual tablet - is an optional task that elevates on its own through
; the shipped script, which is also what keeps this installer honest about what it is doing.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif

#ifndef SourceDir
  #define SourceDir "..\stage"
#endif

[Setup]
AppId={{8F2B7A54-3C4D-4E8B-9A61-2D7F4C1B9E30}
AppName=Touchpad 2 Tablet
AppVersion={#AppVersion}
AppVerName=Touchpad 2 Tablet {#AppVersion}
AppPublisher=ShakeCrane
AppPublisherURL=https://github.com/ShakeCrane/Touchpad2Tablet
AppSupportURL=https://github.com/ShakeCrane/Touchpad2Tablet/issues
AppUpdatesURL=https://github.com/ShakeCrane/Touchpad2Tablet/releases
DefaultDirName={autopf}\Touchpad2Tablet
DefaultGroupName=Touchpad2Tablet
DisableProgramGroupPage=yes
UninstallDisplayName=Touchpad 2 Tablet
UninstallDisplayIcon={app}\Touchpad2Tablet.exe
; Per-user only, on purpose. Everything the product stores is per-user (%LOCALAPPDATA%\Touchpad2Tablet), and the
; startup entry and uninstall registration are HKCU. Allowing "install for all users" therefore put half the state
; under the administrator account and half under the user's, and the two could disagree - a second user on the same
; machine would keep launching a copy that no longer exists. /CURRENTUSER and /ALLUSERS are still accepted on the
; command line, so a deployment script can pass either.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline
OutputDir=..\installer-output
OutputBaseFilename=Touchpad2Tablet-{#AppVersion}-setup
SetupIconFile=..\assets\icon.ico
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
RestartApplications=no
LicenseFile=..\LICENSE
MinVersion=10.0.17763

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "chinese"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"

[CustomMessages]
english.ViewReadmeFile=Read the quick guide
chinese.ViewReadmeFile=查看快速上手指南
japanese.ViewReadmeFile=クイックガイドを読む
korean.ViewReadmeFile=빠른 시작 가이드 보기
english.DriverTask=Set up game drivers automatically (administrator approval only if needed)
chinese.DriverTask=自动准备游戏驱动（仅缺失或无响应时请求管理员授权）
japanese.DriverTask=ゲーム用ドライバーを自動設定（必要時のみ管理者承認）
korean.DriverTask=게임 드라이버 자동 설정(필요한 경우에만 관리자 승인)
english.GameInput=Game input:
chinese.GameInput=游戏输入：
japanese.GameInput=ゲーム入力：
korean.GameInput=게임 입력:
english.Checking=Checking game drivers…
chinese.Checking=正在检查游戏驱动…
japanese.Checking=ドライバーを確認中…
korean.Checking=게임 드라이버 확인 중…
english.Preparing=Waiting for Windows approval and driver setup…
chinese.Preparing=正在准备游戏驱动，请等待 Windows 授权和安装完成…
japanese.Preparing=Windows の承認とインストールをお待ちください…
korean.Preparing=Windows 승인과 드라이버 설치를 기다려 주세요…
english.Verifying=Verifying drivers…
chinese.Verifying=正在验证游戏驱动…
japanese.Verifying=ドライバーを検証中…
korean.Verifying=드라이버 검증 중…
english.Reboot=Save your work, restart Windows and reopen the app.
chinese.Reboot=请保存工作并重启电脑，然后打开应用检查驱动。
japanese.Reboot=保存して再起動後にアプリを開いてください。
korean.Reboot=저장하고 다시 시작한 후 앱을 여세요.
english.PenFailed=Retry pen setup in Home. Report the problem if it persists.
chinese.PenFailed=虚拟笔驱动安装未完成。请在首页重试，若仍失败请提交问题。
japanese.PenFailed=ホームで仮想ペンの導入を再試行し、失敗が続く場合は報告してください。
korean.PenFailed=홈에서 가상 펜 설치를 재시도하고 계속 실패하면 신고하세요.
english.BadCommand=Invalid pen setup command. Report from Home.
chinese.BadCommand=虚拟笔安装命令无效。请在首页提交问题。
japanese.BadCommand=ペン導入コマンドが無効です。ホームから報告してください。
korean.BadCommand=펜 설치 명령 오류. 홈에서 신고하세요.
english.Conflict=Existing third-party driver preserved. Pen support may be limited.
chinese.Conflict=已保留现有第三方驱动。部分游戏可能无法使用虚拟笔。
japanese.Conflict=既存ドライバーを保持しました。一部のゲームでペンが使えない場合があります。
korean.Conflict=기존 드라이버를 유지했습니다. 일부 게임에서 펜을 쓸 수 없습니다.
english.Canceled=Approval canceled. Continue later in Home.
chinese.Canceled=已取消驱动授权。可稍后从首页继续。
japanese.Canceled=承認を取り消しました。ホームで再開できます。
korean.Canceled=승인 취소. 홈에서 계속할 수 있습니다.
english.Incomplete=Drivers not ready. Check your connection and retry in Home.
chinese.Incomplete=游戏驱动未准备完成。请检查网络，在首页重试。
japanese.Incomplete=接続を確認しホームで再試行してください。
korean.Incomplete=연결을 확인하고 홈에서 재시도하세요.
english.Installed=App installed. %1 (code %2)
chinese.Installed=应用已安装。%1（代码 %2）
japanese.Installed=インストール完了。%1（コード %2）
korean.Installed=설치 완료. %1(코드 %2)

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "installdriver"; Description: "{cm:DriverTask}"; GroupDescription: "{cm:GameInput}"

[Files]
Source: "{#SourceDir}\Touchpad2Tablet.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\README.en.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\README.ja.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\README.ko.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\README.ja.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\README.ko.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\RELEASE-NOTES.md"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist
Source: "{#SourceDir}\LICENSE-*.txt"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist
Source: "{#SourceDir}\NOTICE-*.txt"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist
Source: "{#SourceDir}\tools\install-virtual-tablet.ps1"; DestDir: "{app}\tools"; Flags: ignoreversion

[InstallDelete]
; The older script-based installer put its shortcut straight into Programs; this one uses a group
; folder. Without this line an upgrade leaves a dead shortcut behind next to the new one.
Type: files; Name: "{userprograms}\Touchpad2Tablet.lnk"

; Old scripts are executed by the app, so a stale copy is not harmless clutter.
Type: files; Name: "{app}\tools\install-virtual-tablet.ps1"
Type: files; Name: "{app}\tools\install-app.ps1"
[Registry]
; A previous script-based install leaves a separate uninstall entry behind for the same directory, which
; makes the product appear twice in "Apps & features" and lets two uninstallers fight over one folder.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Uninstall\Touchpad2Tablet"; \
  ValueType: none; ValueName: ""; Flags: deletekey

; The app writes this value when the user ticks "start with Windows". Left behind, it points at an executable
; that no longer exists and fails silently at every login.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; \
  ValueType: none; ValueName: "Touchpad2Tablet"; Flags: uninsdeletevalue

[Icons]
Name: "{group}\Touchpad2Tablet"; Filename: "{app}\Touchpad2Tablet.exe"
Name: "{group}\{cm:UninstallProgram,Touchpad2Tablet}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Touchpad2Tablet"; Filename: "{app}\Touchpad2Tablet.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\README.en.md"; Languages: english; Description: "{cm:ViewReadmeFile}"; Flags: shellexec postinstall skipifsilent unchecked
Filename: "{app}\README.md"; Languages: chinese; Description: "{cm:ViewReadmeFile}"; Flags: shellexec postinstall skipifsilent unchecked
Filename: "{app}\README.ja.md"; Languages: japanese; Description: "{cm:ViewReadmeFile}"; Flags: shellexec postinstall skipifsilent unchecked
Filename: "{app}\README.ko.md"; Languages: korean; Description: "{cm:ViewReadmeFile}"; Flags: shellexec postinstall skipifsilent unchecked
Filename: "{app}\README.en.md"; Languages: english; Description: "{cm:ViewReadmeFile}"; Flags: shellexec postinstall skipifsilent unchecked
Filename: "{app}\README.md"; Languages: chinese; Description: "{cm:ViewReadmeFile}"; Flags: shellexec postinstall skipifsilent unchecked
Filename: "{app}\README.ja.md"; Languages: japanese; Description: "{cm:ViewReadmeFile}"; Flags: shellexec postinstall skipifsilent unchecked
Filename: "{app}\README.ko.md"; Languages: korean; Description: "{cm:ViewReadmeFile}"; Flags: shellexec postinstall skipifsilent unchecked
Filename: "{app}\Touchpad2Tablet.exe"; Description: "{cm:LaunchProgram,Touchpad 2 Tablet}"; \
  Parameters: "--setup-result={code:SetupResult}"; Flags: nowait postinstall skipifsilent runasoriginaluser

[UninstallRun]
; Stop the app before its files disappear; failures here are not fatal.
Filename: "{cmd}"; Parameters: "/c taskkill /IM Touchpad2Tablet.exe /F"; Flags: runhidden; RunOnceId: "StopApp"

[UninstallDelete]
; Deliberately NOT "filesandordirs {app}": the user can point {app} at an existing folder (D:\Tools, a game
; directory) and a recursive delete there would destroy files this product never created. Inno removes the files
; it installed by itself; only our own subfolder needs an explicit line.
Type: files; Name: "{app}\tools\install-virtual-tablet.ps1"
Type: files; Name: "{app}\tools\install-app.ps1"
Type: dirifempty; Name: "{app}\tools"

[Code]
var
  DriverResult: Integer;

function SetupResult(Param: String): String;
begin
  Result := IntToStr(DriverResult);
end;

function ProbeDrivers: Integer;
var
  Code: Integer;
begin
  Result := 1;
  if ExecAsOriginalUser(ExpandConstant('{app}\Touchpad2Tablet.exe'), '--check-game-drivers',
       ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, Code) then
    Result := Code;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Plan: Integer;
  Notice: String;
begin
  if (CurStep <> ssPostInstall) or (not WizardIsTaskSelected('installdriver')) then
    Exit;

  WizardForm.StatusLabel.Caption := CustomMessage('Checking');
  Plan := ProbeDrivers;
  DriverResult := Plan;
  if (Plan >= 10) and (Plan <= 12) then
  begin
    WizardForm.StatusLabel.Caption := CustomMessage('Preparing');
    if not ShellExec('runas', ExpandConstant('{app}\Touchpad2Tablet.exe'),
        '--install-game-drivers ' + IntToStr(Plan), ExpandConstant('{app}'),
        SW_HIDE, ewWaitUntilTerminated, DriverResult) then
    begin
      if DriverResult <> 1223 then DriverResult := 1;
    end
    else if DriverResult = 0 then
    begin
      WizardForm.StatusLabel.Caption := CustomMessage('Verifying');
      DriverResult := ProbeDrivers;
      if DriverResult = 11 then DriverResult := 20004
      else if (DriverResult = 10) or (DriverResult = 12) then DriverResult := 3010;
    end;
  end;
  if DriverResult = 0 then Exit;
  if (DriverResult = 3010) or (DriverResult = 20005) or (DriverResult = 20006) then
    Notice := CustomMessage('Reboot')
  else if (DriverResult = 20004) or (DriverResult = 20007) then
    Notice := CustomMessage('PenFailed')
  else if DriverResult = 20008 then
    Notice := CustomMessage('BadCommand')
  else if DriverResult = 13 then
    Notice := CustomMessage('Conflict')
  else if DriverResult = 1223 then
    Notice := CustomMessage('Canceled')
  else
    Notice := CustomMessage('Incomplete');
  Log('Game driver setup result ' + IntToStr(DriverResult));
  SuppressibleMsgBox(FmtMessage(CustomMessage('Installed'), [Notice, IntToStr(DriverResult)]),
                     mbInformation, MB_OK, IDOK);
end;
