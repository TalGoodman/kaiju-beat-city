; The installer and the uninstaller. Packed by release\make-downloads.ps1, which fills in Version, Folder and Out.
#ifndef Version
  #error Run release\make-downloads.ps1 instead.
#endif
#define Game "Kaiju Beat City"
#define Site "https://kaiju-beat-city.tal-goodman.workers.dev"

[Setup]
; Windows knows the game by this number. It must stay the same in every version.
AppId={{130C82A8-CC60-4467-AF18-C3CCEF035C5F}
AppName={#Game}
AppVersion={#Version}
AppPublisher=TalGoodman
AppPublisherURL={#Site}
AppSupportURL={#Site}/feedback?v={#Version}
AppUpdatesURL={#Site}/#download
VersionInfoVersion={#Version}
UninstallDisplayName={#Game}
UninstallDisplayIcon={app}\KaijuBeatCity.exe
; For one Windows user, so that nobody needs an administrator's password.
PrivilegesRequired=lowest
; The player closes the game, see GameIsClosed. Otherwise Windows would end it in the middle of a round.
CloseApplications=no
DefaultDirName={autopf}\{#Game}
DisableProgramGroupPage=yes
DisableReadyPage=yes
DisableWelcomePage=no
; Windows 11 on a 64-bit computer.
MinVersion=10.0.22000
SetupArchitecture=x64
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#Out}
OutputBaseFilename=KaijuBeatCity-{#Version}-Setup
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern dark includetitlebar
WizardBackColor=#0b1a36
WizardImageFile=womp.png
WizardSmallImageFile=icon.png
WizardSmallImageBackColor=#0b1a36
SetupIconFile=icon.ico

[Messages]
SetupAppTitle={#Game}
SetupWindowTitle={#Game}
WelcomeLabel1=Hello, kaiju!
WelcomeLabel2=This puts {#Game} {#Version} on your computer.%n%nIt is only for your own Windows account, and you don't need an administrator's password.
FinishedHeadingLabel=Ready to smash
FinishedLabel=You'll find {#Game} in the Start menu. The very first start takes about 20 seconds.%n%nTo remove it again, open Windows Settings and choose Apps.
ClickNext=
ClickFinish=
WizardSelectDir=Where should it live?
SelectDirDesc=This folder is fine for almost everybody.
SelectDirLabel3=Womp moves in here:
SelectDirBrowseLabel=For another folder or another drive, click Browse.
DiskSpaceMBLabel=It needs [mb] MB of free space.
WizardSelectTasks=One last question
SelectTasksDesc=The game always gets a place in the Start menu.
SelectTasksLabel2=Would you like anything else?
WizardInstalling=Womp is moving in
InstallingLabel=This takes a few seconds.
ConfirmUninstall=Do you want to remove %1 from your computer?
UninstalledAll=%1 is gone. Thank you for playing!

[Tasks]
Name: desktop; Description: "A shortcut on the desktop"; Flags: unchecked

[InstallDelete]
; What an older version may have left behind. Scores and settings are somewhere else and stay.
Type: filesandordirs; Name: "{app}\KaijuBeatCity_Data"
Type: filesandordirs; Name: "{app}\MonoBleedingEdge"
Type: filesandordirs; Name: "{app}\D3D12"

[Files]
Source: "{#Folder}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{autoprograms}\{#Game}"; Filename: "{app}\KaijuBeatCity.exe"
Name: "{autodesktop}\{#Game}"; Filename: "{app}\KaijuBeatCity.exe"; Tasks: desktop

[Run]
Filename: "{app}\KaijuBeatCity.exe"; Description: "Play now"; Flags: postinstall nowait skipifsilent

[Code]
const
  Settings = 'Software\TalGoodman\{#Game}';

{ Windows doesn't let anybody write to a program while it is running. }
function GameIsRunning: Boolean;
var
  Game: TFileStream;
begin
  Result := False;
  if FileExists(ExpandConstant('{app}\KaijuBeatCity.exe')) then
    try
      Game := TFileStream.Create(ExpandConstant('{app}\KaijuBeatCity.exe'), fmOpenReadWrite or fmShareExclusive);
      Game.Free;
    except
      Result := True;
    end;
end;

{ Asks the player to close the game, as often as it takes. }
function GameIsClosed: Boolean;
begin
  Result := True;
  while Result and GameIsRunning do
    Result := SuppressibleTaskDialogMsgBox('{#Game} is still running', 'Close the game first. Then try again.',
      mbInformation, MB_RETRYCANCEL, ['&Try again'], 0, IDCANCEL) = IDRETRY;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if not GameIsClosed then
    Result := '{#Game} is still running. Close the game first. Then try again.';
end;

procedure CurPageChanged(Page: Integer);
begin
  if Page = wpSelectTasks then
    WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall);
end;

function InitializeUninstall: Boolean;
begin
  Result := GameIsClosed;
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
begin
  if Step <> usUninstall then
    exit;

  if RegKeyExists(HKCU, Settings) then
    if SuppressibleTaskDialogMsgBox('Keep your scores and settings?', 'If you keep them, they are back when you install the game again.',
      mbConfirmation, MB_YESNO, ['&Keep them', '&Delete them too'], 0, IDYES) = IDNO then begin
      RegDeleteKeyIncludingSubkeys(HKCU, Settings);
      RegDeleteKeyIfEmpty(HKCU, 'Software\TalGoodman');
    end;

  { The game's notes about its last starts. }
  DelTree(ExpandConstant('{localappdata}Low\TalGoodman\{#Game}'), True, True, True);
  RemoveDir(ExpandConstant('{localappdata}Low\TalGoodman'));
end;
