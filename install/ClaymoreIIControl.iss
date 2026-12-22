; Claymore II Control — Windows installer (Inno Setup 6.7+, https://jrsoftware.org/isinfo.php).
; Built by  .\build.ps1 -Release  (needs build\ from the self-contained build; output in release\).
; Decisions (user, 2026-11-13): Inno wizard .exe; .NET bundled (v2.0.1: no longer, see NetUrl below);
; per user only, %LOCALAPPDATA%\Programs, no admin (v2.0.1: the "for all users" choice was removed, owner); folder changeable; pages: Start with Windows, desktop shortcut; finish page: short OpenRGB note (no
; separate page), sleep/wake recommendation, launch the app, OpenRGB download page and GitHub page (both unticked). Settings and profiles live in
; %LOCALAPPDATA%\ClaymoreIIControl (never touched by updates); the uninstaller asks whether to delete them (default No).

#ifndef AppVer
  #define AppVer "1.14.0"
#endif
#ifndef ShortVer
  #define ShortVer "1.9.6"
#endif
#define AppName "Claymore II Control"
#define Src "..\build"
; v2.0.1 (owner, 2026-12-09): the app no longer carries .NET; when the PC lacks the .NET 10 Desktop Runtime, Setup
; downloads Microsoft's own installer (pinned by build.ps1: URL + SHA-256) and runs it. That installer is machine-wide,
; so Windows asks for admin once - accepted by the owner as the one exception to the no-admin rule (Setup itself and
; the app still never need admin).
#ifndef NetUrl
  #error Build with build.ps1 -Release (it passes NetUrl, NetName, NetSha256, NetVer, NetMB)
#endif

[Setup]
AppId={{6F0C2D41-9B7E-4E52-A3C8-2D7A1B5E9C40}
AppName={#AppName}
AppVersion={#AppVer}
AppVerName={#AppName} {#AppVer}
AppPublisher=Claymore II Control (open source, MIT)
AppComments=Unofficial lightweight control app for the ASUS ROG Claymore II keyboard. Not affiliated with ASUS.
VersionInfoVersion={#AppVer}
VersionInfoDescription={#AppName} Setup
VersionInfoProductName={#AppName}
VersionInfoProductVersion={#AppVer}
VersionInfoCompany={#AppName}
DefaultDirName={autopf}\ClaymoreIIControl
UsePreviousAppDir=yes
DisableProgramGroupPage=yes
; v2.0.1 (owner): per user only, never admin (the "for all users" choice was against the no-admin rule; removed)
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
WizardStyle=modern dynamic
WizardImageFile=wizard-large.bmp
WizardSmallImageFile=wizard-small.bmp
; dark mode has its own image settings (otherwise Inno's default box picture shows)
WizardImageFileDynamicDark=wizard-large.bmp
WizardSmallImageFileDynamicDark=wizard-small.bmp
SetupIconFile=..\app\ClaymoreIIControl\app.ico
UninstallDisplayIcon={app}\ClaymoreIIControl.exe
UninstallDisplayName={#AppName}
OutputDir=..\release
OutputBaseFilename=ClaymoreIIControl-{#ShortVer}-Setup
Compression=lzma2/ultra64
SolidCompression=yes
; we close the bridge and the app ourselves (PrepareToInstall); Restart Manager would ask about them
CloseApplications=no
; v1.11: the wizard follows the Windows display language; the language list only shows when none matches
ShowLanguageDialog=auto
RestartApplications=no

; v1.11 (D8): [Languages], the English [Messages] changes and every text of this script in the app's languages;
; the finish text itself is set in CurPageChanged (it says whether OpenRGB was found)
#include "Languages.iss"

[Tasks]
Name: "startnow";   Description: "{cm:StartNow}"; GroupDescription: "{cm:StartGroup}"; Flags: exclusive; Check: IsFreshInstall
Name: "startdelay"; Description: "{cm:StartDelay}"; GroupDescription: "{cm:StartGroup}"; Flags: exclusive unchecked; Check: IsFreshInstall
Name: "startoff";   Description: "{cm:StartOff}"; GroupDescription: "{cm:StartGroup}"; Flags: exclusive unchecked; Check: IsFreshInstall
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; GroupDescription: "{cm:ShortcutsGroup}"; Flags: unchecked
Name: "updates"; Description: "{cm:Updates}"; GroupDescription: "{cm:UpdatesGroup}"; Flags: unchecked; Check: IsFreshInstall

[InstallDelete]
; left over from the v1.6 / v1.7 script install (install-simple.ps1)
Type: files; Name: "{app}\install-simple.ps1"
; v2.0.1: the .NET files bundled by older self-contained versions (list made by build.ps1)
#include "..\build\old-runtime.iss"

[UninstallDelete]
; folders made by the older script install are not Inno's own: remove them when empty
Type: dirifempty; Name: "{app}\Fonts"
Type: dirifempty; Name: "{app}"

[Files]
Source: "{#Src}\ClaymoreIIBridge.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Src}\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; v1.20 (review PUB-10): MIT asks for the notice in every copy
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; DestName: "THIRD-PARTY-NOTICES.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\ClaymoreIIControl.exe"; WorkingDir: "{app}"; AppUserModelID: "ClaymoreIIControl"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\ClaymoreIIControl.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Registry]
; v1.9.5: the focus notification's id and its button link (the app also writes these at run time; setting them here
; means a notification click never depends on how the app was started). Per user, no admin.
Root: HKCU; Subkey: "Software\Classes\AppUserModelId\ClaymoreIIControl"; ValueType: string; ValueName: "DisplayName"; ValueData: "{#AppName}"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\claymoreii-control"; ValueType: string; ValueName: ""; ValueData: "URL:{#AppName}"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\claymoreii-control"; ValueType: string; ValueName: "URL Protocol"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\claymoreii-control\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\ClaymoreIIControl.exe"" ""%1"""

[Run]
; Start with Windows = a per-user sign-in task made by the app itself (same code as Settings); updates keep the choice
Filename: "{app}\ClaymoreIIControl.exe"; Parameters: "--startup now";  Tasks: startnow;   Flags: runhidden waituntilterminated runasoriginaluser
Filename: "{app}\ClaymoreIIControl.exe"; Parameters: "--startup 30";   Tasks: startdelay; Flags: runhidden waituntilterminated runasoriginaluser
Filename: "{app}\ClaymoreIIControl.exe"; Parameters: "--startup off";  Tasks: startoff;   Flags: runhidden waituntilterminated runasoriginaluser
Filename: "{app}\ClaymoreIIControl.exe"; Parameters: "--startup keep"; Check: not IsFreshInstall; Flags: runhidden waituntilterminated runasoriginaluser
Filename: "{app}\ClaymoreIIControl.exe"; Parameters: "--updates on"; Tasks: updates; Flags: runhidden waituntilterminated runasoriginaluser
; the keyboard driver, running at once
Filename: "{app}\ClaymoreIIBridge.exe"; WorkingDir: "{app}"; Flags: nowait runasoriginaluser
; finish page
Filename: "{app}\ClaymoreIIControl.exe"; WorkingDir: "{app}"; Description: "{cm:Launch}"; Flags: nowait postinstall skipifsilent runasoriginaluser
; always offered, never ticked by default (user, 2026-11-13)
Filename: "https://openrgb.org/releases.html"; Description: "{cm:OpenRgbPage}"; Flags: shellexec nowait postinstall skipifsilent runasoriginaluser unchecked
Filename: "https://github.com/TheGed/Claymore-II-Control"; Description: "{cm:GitHubPage}"; Flags: shellexec nowait postinstall skipifsilent runasoriginaluser unchecked

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM ClaymoreIIControl.exe"; Flags: runhidden waituntilterminated; RunOnceId: "killapp"
; "--uninstall" (sign-in task, tray entry) runs from CurUninstallStepChanged since v2.0.6
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM ClaymoreIIBridge.exe"; Flags: runhidden waituntilterminated; RunOnceId: "killbridge"

[Code]
const
  UninstKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\';

function OpenRgbExe: String;
var
  Paths: array of String;
  I: Integer;
begin
  Result := '';
  SetArrayLength(Paths, 4);
  Paths[0] := ExpandConstant('{commonpf64}\OpenRGB\OpenRGB.exe');
  Paths[1] := ExpandConstant('{commonpf32}\OpenRGB\OpenRGB.exe');
  Paths[2] := ExpandConstant('{localappdata}\Programs\OpenRGB\OpenRGB.exe');
  Paths[3] := ExpandConstant('{%USERPROFILE}\OpenRGB\OpenRGB.exe');
  for I := 0 to GetArrayLength(Paths) - 1 do
    if FileExists(Paths[I]) then begin Result := Paths[I]; Exit; end;
end;

function OpenRgbFound: Boolean;
begin
  Result := OpenRgbExe <> '';
end;

{ an update (this folder already has the program): keep the user's Start-with-Windows choice instead of asking again }
function IsFreshInstall: Boolean;
begin
  Result := not FileExists(AddBackslash(WizardDirValue) + 'ClaymoreIIBridge.exe');
end;

// v1.17 (user): the "unofficial, as is" notice (InfoBeforeFile, install\info) only on a fresh install, no accept click
function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = wpInfoBefore) and not IsFreshInstall;
end;

{ finish page text (user, 2026-11-13: no separate OpenRGB page; a short note here instead) }
procedure CurPageChanged(CurPageID: Integer);
var
  Rgb: String;
begin
  if CurPageID <> wpFinished then Exit;
  if OpenRgbFound then
    Rgb := CustomMessage('RgbFound')
  else
    Rgb := CustomMessage('RgbMissing');
  WizardForm.FinishedLabel.Caption :=
    CustomMessage('Installed') + #13#10#13#10 +
    Rgb + #13#10#13#10 +
    CustomMessage('WakeHint') + #13#10#13#10 + SetupMessage(msgClickFinish);
  { the text is longer than Inno's own: re-measure it and put the checkboxes under it }
  WizardForm.AdjustLabelHeight(WizardForm.FinishedLabel);
  WizardForm.RunList.Top := WizardForm.FinishedLabel.Top + WizardForm.FinishedLabel.Height + ScaleY(12);
  WizardForm.RunList.Height := WizardForm.FinishedPage.ClientHeight - WizardForm.RunList.Top - ScaleY(8);
end;

{ v1.20 (review SEC-12): first ask the bridge to close (taskkill without /F sends WM_CLOSE; since v1.20 the bridge
  then hands the lighting back to the keyboard and lets go of keys a remap holds), wait up to 3 s for it, and only then
  end whatever is left with /F. }
procedure CloseBridgeGently;
var
  Code, I: Integer;
begin
  if not Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM ClaymoreIIBridge.exe', '', SW_HIDE, ewWaitUntilTerminated, Code) then Exit;
  if Code <> 0 then Exit;
  for I := 1 to 12 do
  begin
    if not CheckForMutexes('Local\ClaymoreIIBridge') then Exit;
    Sleep(250);
  end;
end;

procedure KillRunning;
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM ClaymoreIIControl.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  CloseBridgeGently;
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM ClaymoreIIBridge.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(800);
end;

{ v2.0.1: .NET 10 Desktop Runtime (the app is framework-dependent). Found where the app's launcher looks for it. }
var
  NeedNet: Boolean;
  DownloadPage: TDownloadWizardPage;

{ a 10.x folder of framework Name under Root that really holds the framework (Probe = one of its files) }
function FrameworkIn(const Root, Name, Probe: String): Boolean;
var
  F: TFindRec;
  Dir: String;
begin
  Result := False;
  Dir := Root + '\shared\' + Name + '\';
  if not FindFirst(Dir + '10.*', F) then Exit;
  try
    repeat
      if ((F.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0) and FileExists(Dir + F.Name + '\' + Probe) then
      begin
        Result := True;
        Exit;
      end;
    until not FindNext(F);
  finally
    FindClose(F);
  end;
end;

function NetIn(const Root: String): Boolean;
begin
  Result := FrameworkIn(Root, 'Microsoft.NETCore.App', 'System.Private.CoreLib.dll') and
            FrameworkIn(Root, 'Microsoft.WindowsDesktop.App', 'PresentationFramework.dll');
end;

{ v2.0.1 (review): the x64 runtime where the app's x64 launcher looks: Program Files\dotnet (x64 Windows) or
  Program Files\dotnet\x64 (ARM64 Windows, where Program Files\dotnet is the ARM64 one), or the x64 install location
  .NET registers. Both frameworks must be there. }
function NetMissing: Boolean;
var
  Loc: String;
begin
  if IsArm64 then
    Result := not NetIn(ExpandConstant('{commonpf64}\dotnet\x64'))
  else
    Result := not NetIn(ExpandConstant('{commonpf64}\dotnet'));
  if Result and RegQueryStringValue(HKLM32, 'SOFTWARE\dotnet\Setup\InstalledVersions\x64', 'InstallLocation', Loc) and (Loc <> '') then
    Result := not NetIn(RemoveBackslashUnlessRoot(Loc));
end;

{ the bundled .NET files of an older version are only removed over an install of this app ([InstallDelete]) }
function OldInstallHere: Boolean;
begin
  Result := FileExists(ExpandConstant('{app}\ClaymoreIIControl.exe')) and FileExists(ExpandConstant('{app}\ClaymoreIIBridge.exe'));
end;

{ v2.0.1 (review): a v2.0.0-or-older "for all users" install is not seen by this per-user Setup; installing next to
  it would leave two copies. Ask for it to be uninstalled first. }
function InitializeSetup: Boolean;
var
  Key: String;
begin
  Result := True;
  Key := UninstKey + '{6F0C2D41-9B7E-4E52-A3C8-2D7A1B5E9C40}_is1';
  if RegKeyExists(HKLM64, Key) or RegKeyExists(HKLM32, Key) then
  begin
    SuppressibleMsgBox(CustomMessage('OldAllUsers'), mbError, MB_OK, IDOK);
    Result := False;
  end;
end;

procedure InitializeWizard;
begin
  NeedNet := NetMissing;
  DownloadPage := CreateDownloadPage(CustomMessage('NetDownload'), '{#NetName}', nil);
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo, MemoComponentsInfo,
  MemoGroupInfo, MemoTasksInfo: String): String;
begin
  Result := MemoDirInfo;
  if MemoTasksInfo <> '' then Result := Result + NewLine + NewLine + MemoTasksInfo;
  if NeedNet then Result := Result + NewLine + NewLine + FmtMessage(CustomMessage('NetReady'), ['{#NetMB}']);
end;

{ downloads Microsoft's installer (SHA-256 checked by Inno) and runs it; Windows asks for admin (UAC) once.
  Returns '' when .NET 10 is there afterwards, otherwise the text for Setup's error page. }
function InstallNet: String;
var
  Code: Integer;
  Ok: Boolean;
begin
  Result := '';
  if not NeedNet or not NetMissing then Exit;
  try
    if WizardSilent then
      DownloadTemporaryFile('{#NetUrl}', '{#NetName}', '{#NetSha256}', nil)
    else begin
      DownloadPage.Clear;
      DownloadPage.Add('{#NetUrl}', '{#NetName}', '{#NetSha256}');
      DownloadPage.Show;
      try
        DownloadPage.Download;
      finally
        DownloadPage.Hide;
      end;
    end;
  except
    Result := FmtMessage(CustomMessage('NetFailed'), [GetExceptionMessage]);
    Exit;
  end;
  if not WizardSilent then
  begin
    DownloadPage.SetText(CustomMessage('NetInstalling'), '');
    DownloadPage.ProgressBar.Style := npbstMarquee;
    DownloadPage.Show;
  end;
  try
    { ShellExec, not Exec: only ShellExec lets Windows raise the UAC prompt the installer asks for }
    if WizardSilent then
      Ok := ShellExec('', ExpandConstant('{tmp}\{#NetName}'), '/install /quiet /norestart', '', SW_SHOW,
        ewWaitUntilTerminated, Code)
    else
      Ok := ShellExec('', ExpandConstant('{tmp}\{#NetName}'), '/install /passive /norestart', '', SW_SHOW,
        ewWaitUntilTerminated, Code);
  finally
    if not WizardSilent then DownloadPage.Hide;
  end;
  if not NetMissing then Exit;
  if Ok then
    Result := FmtMessage(CustomMessage('NetFailed'), [IntToStr(Code)])
  else
    Result := FmtMessage(CustomMessage('NetFailed'), [SysErrorMessage(Code)]);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := InstallNet;
  if Result <> '' then Exit;
  KillRunning;
end;

{ after installing: remove the Installed-apps entry a script install (install-simple.ps1) left behind.
  Settings are never touched. }
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep <> ssPostInstall then Exit;
  RegDeleteKeyIncludingSubkeys(HKCU, UninstKey + 'ClaymoreIIControl');
end;

{ v2.0.6 (review): the sign-in task and the tray's Run entry go even when .NET 10 was uninstalled first: the app can't
  start then (Windows would show "install .NET" instead), so Setup removes both itself. }
procedure RemoveStartup;
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM ClaymoreIIControl.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  if not NetMissing then
    Exec(ExpandConstant('{app}\ClaymoreIIControl.exe'), '--uninstall', '', SW_HIDE, ewWaitUntilTerminated, Code)
  else begin
    Exec(ExpandConstant('{sys}\schtasks.exe'), '/Delete /TN "Claymore II Control" /F', '', SW_HIDE, ewWaitUntilTerminated, Code);
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Claymore II Control (tray)');
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Data: String;
begin
  if CurUninstallStep = usUninstall then RemoveStartup;
  if CurUninstallStep = usUninstall then CloseBridgeGently;     { v1.20 (SEC-12); [UninstallRun] still ends it with /F after }
  if (CurUninstallStep <> usPostUninstall) or UninstallSilent then Exit;
  Data := ExpandConstant('{localappdata}\ClaymoreIIControl');
  if not DirExists(Data) then Exit;
  if MsgBox(CustomMessage('DeleteData') + #13#10#13#10 + Data + #13#10#13#10 +
            CustomMessage('KeepData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
    DelTree(Data, True, True, True);
end;
