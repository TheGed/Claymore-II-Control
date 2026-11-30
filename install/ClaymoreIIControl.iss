; Claymore II Control — Windows installer (Inno Setup 6.7+, https://jrsoftware.org/isinfo.php).
; Built by  .\build.ps1 -Release  (needs build\ from the self-contained build; output in release\).
; Decisions (user, 2026-11-13): Inno wizard .exe; .NET bundled (self-contained, nothing else to install, no admin);
; "Install for me only" (default, %LOCALAPPDATA%\Programs, no admin) or "for all users" (Program Files, asks for
; admin once); folder changeable; pages: Start with Windows, desktop shortcut; finish page: short OpenRGB note (no
; separate page), sleep/wake recommendation, launch the app, OpenRGB download page and GitHub page (both unticked). Settings and profiles live in
; %LOCALAPPDATA%\ClaymoreIIControl (never touched by updates); the uninstaller asks whether to delete them (default No).

#ifndef AppVer
  #define AppVer "1.9.13"
#endif
#ifndef ShortVer
  #define ShortVer "1.9.6"
#endif
#define AppName "Claymore II Control"
#define Src "..\build"

[Setup]
AppId={{6F0C2D41-9B7E-4E52-A3C8-2D7A1B5E9C40}
AppName={#AppName}
AppVersion={#AppVer}
AppVerName={#AppName} {#AppVer}
AppPublisher=Claymore II Control (open source, MIT)
AppComments=Lightweight control app for the ASUS ROG Claymore II keyboard.
VersionInfoVersion={#AppVer}
VersionInfoDescription={#AppName} Setup
DefaultDirName={autopf}\ClaymoreIIControl
UsePreviousAppDir=yes
DisableProgramGroupPage=yes
; per user without admin by default; the first page offers "for all users" (Program Files, admin)
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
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
RestartApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"

[Messages]
FinishedHeadingLabel=Installation complete
; the finish text itself is set in CurPageChanged (it says whether OpenRGB was found)
ClickFinish=Click Finish to close Setup.

[Tasks]
Name: "startnow";   Description: "Right after I sign in (fastest)"; GroupDescription: "Start the keyboard lighting with Windows:"; Flags: exclusive; Check: IsFreshInstall
Name: "startdelay"; Description: "30 seconds after I sign in"; GroupDescription: "Start the keyboard lighting with Windows:"; Flags: exclusive unchecked; Check: IsFreshInstall
Name: "startoff";   Description: "Off — I start it myself"; GroupDescription: "Start the keyboard lighting with Windows:"; Flags: exclusive unchecked; Check: IsFreshInstall
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Shortcuts:"; Flags: unchecked
Name: "updates"; Description: "Check for app updates (at start and once a day; nothing installs without your click)"; GroupDescription: "Updates:"; Flags: unchecked; Check: IsFreshInstall

[InstallDelete]
; left over from the v1.6 / v1.7 script install (install-simple.ps1)
Type: files; Name: "{app}\install-simple.ps1"

[UninstallDelete]
; folders made by the older script install are not Inno's own: remove them when empty
Type: dirifempty; Name: "{app}\Fonts"
Type: dirifempty; Name: "{app}"

[Files]
Source: "{#Src}\ClaymoreIIBridge.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Src}\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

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
Filename: "{app}\ClaymoreIIControl.exe"; WorkingDir: "{app}"; Description: "Launch Claymore II Control"; Flags: nowait postinstall skipifsilent runasoriginaluser
; always offered, never ticked by default (user, 2026-11-13)
Filename: "https://openrgb.org/releases.html"; Description: "Open the OpenRGB download page"; Flags: shellexec nowait postinstall skipifsilent runasoriginaluser unchecked
Filename: "https://github.com/TheGed/Claymore-II-Control"; Description: "Open the Claymore II Control project page on GitHub"; Flags: shellexec nowait postinstall skipifsilent runasoriginaluser unchecked

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM ClaymoreIIControl.exe"; Flags: runhidden waituntilterminated; RunOnceId: "killapp"
Filename: "{app}\ClaymoreIIControl.exe"; Parameters: "--uninstall"; Flags: runhidden waituntilterminated; RunOnceId: "startup"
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

{ finish page text (user, 2026-11-13: no separate OpenRGB page; a short note here instead) }
procedure CurPageChanged(CurPageID: Integer);
var
  Rgb: String;
begin
  if CurPageID <> wpFinished then Exit;
  if OpenRgbFound then
    Rgb := 'OpenRGB was found on this PC. To sync the keyboard with the rest of your RGB lighting, select OpenRGB under Lighting in Claymore II Control.'
  else
    Rgb := 'Optional: install OpenRGB (free) to sync the keyboard with the rest of your RGB lighting, such as fans, memory and motherboard.';
  WizardForm.FinishedLabel.Caption :=
    'Claymore II Control has been installed and the keyboard lighting is active.' + #13#10#13#10 +
    Rgb + #13#10#13#10 +
    'Recommended: so the keyboard responds after sleep, open Device Manager, go to Keyboards, and for each HID Keyboard Device of the Claymore II enable "Allow this device to wake the computer" under Power Management.' + #13#10#13#10 + SetupMessage(msgClickFinish);
  { the text is longer than Inno's own: re-measure it and put the checkboxes under it }
  WizardForm.AdjustLabelHeight(WizardForm.FinishedLabel);
  WizardForm.RunList.Top := WizardForm.FinishedLabel.Top + WizardForm.FinishedLabel.Height + ScaleY(12);
  WizardForm.RunList.Height := WizardForm.FinishedPage.ClientHeight - WizardForm.RunList.Top - ScaleY(8);
end;

procedure KillRunning;
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM ClaymoreIIControl.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM ClaymoreIIBridge.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(800);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  KillRunning;
  Result := '';
end;

{ after installing: remove the Installed-apps entry a script install (install-simple.ps1) left behind.
  Settings are never touched. }
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep <> ssPostInstall then Exit;
  RegDeleteKeyIncludingSubkeys(HKCU, UninstKey + 'ClaymoreIIControl');
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Data: String;
begin
  if (CurUninstallStep <> usPostUninstall) or UninstallSilent then Exit;
  Data := ExpandConstant('{localappdata}\ClaymoreIIControl');
  if not DirExists(Data) then Exit;
  if MsgBox('Also delete your settings, profiles, looks and macros?' + #13#10#13#10 + Data + #13#10#13#10 +
            'Choose No to keep them for a later install.', mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
    DelTree(Data, True, True, True);
end;
