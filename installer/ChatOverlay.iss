#define AppName "ChatOverlay"
#define AppVersion GetEnv("CHATOVERLAY_APP_VERSION")
#define PublishDir GetEnv("CHATOVERLAY_PUBLISH_DIR")
#define InstallerOutput GetEnv("CHATOVERLAY_INSTALLER_OUTPUT")
#define IconPath GetEnv("CHATOVERLAY_ICON_PATH")

[Setup]
AppId={{61B1B106-FC55-482F-8940-C9164FB8E186}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=ChatOverlay
DefaultDirName={localappdata}\Programs\ChatOverlay
DefaultGroupName=ChatOverlay
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
MinVersion=10.0.14393
CloseApplications=no
RestartApplications=no
Uninstallable=yes
CreateUninstallRegKey=yes
UninstallDisplayName=ChatOverlay
UninstallDisplayIcon={app}\ChatOverlay.exe
SetupIconFile={#IconPath}
OutputDir={#InstallerOutput}
OutputBaseFilename=ChatOverlay-Setup-{#AppVersion}-x64
VersionInfoVersion={#AppVersion}.0
VersionInfoProductName=ChatOverlay
VersionInfoProductVersion={#AppVersion}
VersionInfoCompany=ChatOverlay
VersionInfoDescription=ChatOverlay per-user Windows installer
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\ChatOverlay"; Filename: "{app}\ChatOverlay.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\ChatOverlay"; Filename: "{app}\ChatOverlay.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\ChatOverlay.exe"; Description: "Launch ChatOverlay"; WorkingDir: "{app}"; Flags: postinstall nowait skipifsilent

[Code]
const
  WebView2RuntimeClientGuid = '{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';

function HasValidRuntimeVersion(const VersionText: String): Boolean;
var
  PackedVersion: Int64;
begin
  Result := StrToVersion(VersionText, PackedVersion);
  if Result then
    Result := PackedVersion > 0;
end;

function IsWebView2EvergreenRuntimeInstalled: Boolean;
var
  VersionText: String;
begin
  Result := RegQueryStringValue(HKLM64,
    'SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\' + WebView2RuntimeClientGuid,
    'pv', VersionText);
  if Result then
    Result := HasValidRuntimeVersion(VersionText);
  if not Result then
  begin
    Result := RegQueryStringValue(HKCU64,
      'Software\Microsoft\EdgeUpdate\Clients\' + WebView2RuntimeClientGuid,
      'pv', VersionText);
    if Result then
      Result := HasValidRuntimeVersion(VersionText);
  end;
end;

function ChatOverlayProcessState(var CheckSucceeded: Boolean): Boolean;
var
  ResultCode: Integer;
  Output: TExecOutput;
  Executed: Boolean;
  Index: Integer;
begin
  Result := False;
  CheckSucceeded := False;
  try
    Executed := ExecAndCaptureOutput(ExpandConstant('{sys}\tasklist.exe'),
      '/FI "IMAGENAME eq ChatOverlay.exe" /FO CSV /NH', '', SW_SHOWNORMAL,
      ewWaitUntilTerminated, ResultCode, Output);
  except
    Log('Could not inspect running ChatOverlay processes.');
    Exit;
  end;

  if not Executed then
    Exit;
  if ResultCode <> 0 then
    Exit;
  if Output.Error then
    Exit;
  CheckSucceeded := True;

  if GetArrayLength(Output.StdOut) = 0 then
    Exit;
  for Index := 0 to GetArrayLength(Output.StdOut) - 1 do
    if CompareText(Copy(Output.StdOut[Index], 1, Length('"ChatOverlay.exe"')), '"ChatOverlay.exe"') = 0 then
    begin
      Result := True;
      Exit;
    end;
end;

function InitializeSetup: Boolean;
var
  CanCheckProcesses: Boolean;
begin
  if not IsWebView2EvergreenRuntimeInstalled then
  begin
    MsgBox('The Microsoft Edge WebView2 Evergreen Runtime is required. Install it from the official Microsoft download page, then run ChatOverlay Setup again:' + #13#10 + #13#10 + 'https://developer.microsoft.com/microsoft-edge/webview2/',
      mbInformation, MB_OK);
    Result := False;
    Exit;
  end;

  if ChatOverlayProcessState(CanCheckProcesses) then
  begin
    MsgBox('ChatOverlay is running. Close it normally, wait for the window and browser session to close, then run Setup again. The installer will not close ChatOverlay for you.',
      mbInformation, MB_OK);
    Result := False;
    Exit;
  end;
  if not CanCheckProcesses then
  begin
    MsgBox('Setup could not confirm whether ChatOverlay is running. Close ChatOverlay if it is open, then retry. Setup will not modify files when process status cannot be checked.',
      mbError, MB_OK);
    Result := False;
    Exit;
  end;

  Result := True;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  CanCheckProcesses: Boolean;
begin
  NeedsRestart := False;
  if ChatOverlayProcessState(CanCheckProcesses) then
    Result := 'ChatOverlay is running. Close it normally, wait for the browser session to close, and retry Setup. The installer will not close it.'
  else if not CanCheckProcesses then
    Result := 'Setup could not confirm whether ChatOverlay is running. Close ChatOverlay if open and retry; no application files have been changed.'
  else
    Result := '';
end;

function InitializeUninstall: Boolean;
var
  CanCheckProcesses: Boolean;
begin
  if ChatOverlayProcessState(CanCheckProcesses) then
  begin
    MsgBox('ChatOverlay is running. Close it normally and retry the uninstall. The uninstaller will not close ChatOverlay for you.',
      mbInformation, MB_OK);
    Result := False;
    Exit;
  end;
  if not CanCheckProcesses then
  begin
    MsgBox('The uninstaller could not confirm whether ChatOverlay is running. Close ChatOverlay if it is open, then retry. No files were removed.',
      mbError, MB_OK);
    Result := False;
    Exit;
  end;

  Result := True;
end;
