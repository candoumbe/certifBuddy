; Certif Buddy Inno Setup installer

#ifndef CertifBuddyVersion
  #define CertifBuddyVersion "1.0.0"
#endif

#define AppId "{{5A8A9F52-53C1-4D67-A7A2-5A7D37A8F16D}}"
#define AppName "Certif Buddy"
#define AppExeName "CertifBuddy.Desktop.exe"
#define CliExeName "CertifBuddy.Decks.exe"

[Setup]
AppId={#AppId}
AppName={#AppName}
AppVersion={#CertifBuddyVersion}
AppPublisher=Magellan
DefaultDirName={userpf}\Certif Buddy
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
OutputBaseFilename=CertifBuddy-{#CertifBuddyVersion}-Setup
OutputDir={#SourceDir}\output
Compression=lzma2
SolidCompression=yes
ChangesEnvironment=yes
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\{#AppExeName}

[Files]
Source: "{#SourceDir}\desktop\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
Source: "{#SourceDir}\cli\{#CliExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\tools\installer\Configure-CertifBuddy.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\prerequisites\windowsdesktop-runtime-10-x64.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall; Check: NeedsDesktopRuntime
Source: "CertifBuddySigningCertificate.cer"; DestDir: "{tmp}"; Flags: deleteafterinstall
Source: "Install-CertifBuddyCertificate.ps1"; DestDir: "{tmp}"; Flags: deleteafterinstall

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"

[Run]
Filename: "{tmp}\windowsdesktop-runtime-10-x64.exe"; Parameters: "/install /quiet /norestart"; Verb: "runas"; Description: "Install the Microsoft .NET Desktop 10 x64 runtime"; Check: NeedsDesktopRuntime; Flags: shellexec waituntilterminated; StatusMsg: "Installing the Microsoft .NET Desktop 10 x64 runtime..."
Filename: "{app}\{#AppExeName}"; Description: "Launch Certif Buddy"; Flags: postinstall nowait skipifsilent

[UninstallRun]
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\Configure-CertifBuddy.ps1"" -CliPath ""{app}\{#CliExeName}"" -Uninstall -Silent"; Flags: runhidden waituntilterminated

[Tasks]
Name: addpath; Description: "Add the Certif Buddy folder to the user PATH"; Flags: checkedonce
Name: registermcp; Description: "Register Certif Buddy MCP with GitHub Copilot CLI"; Flags: checkedonce

[Code]
var
  PreviousTasks: String;
  CertificatePage: TInputOptionWizardPage;
  PostInstallFailed: Boolean;

function NeedsDesktopRuntime: Boolean;
var
  RuntimeRoot, Version: String;
  FindRec: TFindRec;
begin
  Result := True;
  RuntimeRoot := ExpandConstant('{commonpf64}\dotnet\shared\');
  if FindFirst(RuntimeRoot + 'Microsoft.WindowsDesktop.App\10.0.*', FindRec) then
    try
      repeat
        Version := FindRec.Name;
        if (FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY <> 0) and
           (StrToIntDef(Copy(Version, 6, Length(Version)), -1) >= 0) and
           FileExists(RuntimeRoot + 'Microsoft.WindowsDesktop.App\' + Version + '\Microsoft.WindowsDesktop.App.deps.json') and
           FileExists(RuntimeRoot + 'Microsoft.NETCore.App\' + Version + '\Microsoft.NETCore.App.deps.json') then
        begin
          Result := False;
          Exit;
        end;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
end;

function GetConfigurationSwitches(Param: String): String;
begin
  Result := ' -PathOptionSpecified -McpOptionSpecified';
  if WizardIsTaskSelected('addpath') then
    Result := Result + ' -AddToPath';
  if WizardIsTaskSelected('registermcp') then
    Result := Result + ' -RegisterMcp';
  if WizardSilent then
    Result := Result + ' -Silent';
end;

procedure InitializeWizard;
begin
  PreviousTasks := GetPreviousData('Tasks', '');
  if PreviousTasks <> '' then
    WizardSelectTasks(PreviousTasks);

  CertificatePage := CreateInputOptionPage(wpSelectTasks,
    'Certificate trust', 'Allow update verification',
    'The certificate will be added to the trusted root certification authorities for your Windows account. ' +
    'This also trusts other software signed with the same key. ' +
    'It does not guarantee SmartScreen reputation.' + #13#10#13#10 +
    'Thumbprint: FF1CD364810D7A45AF980D136D97FD1263232824',
    False, False);
  CertificatePage.Add('I trust the publisher of this application and want to install its certificate.');
  CertificatePage.Values[0] := True;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = CertificatePage.ID) and WizardSilent;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if CurStep <> ssPostInstall then
    Exit;

  WizardForm.StatusLabel.Caption := 'Configuring PATH and GitHub Copilot CLI...';
  if not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
    '-NoProfile -ExecutionPolicy Bypass -File "' +
    ExpandConstant('{app}\Configure-CertifBuddy.ps1') + '" -CliPath "' +
    ExpandConstant('{app}\{#CliExeName}') + '"' + GetConfigurationSwitches(''),
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
  begin
    PostInstallFailed := True;
    Log('Could not launch PATH and MCP configuration. Error: ' + IntToStr(ResultCode));
    if not WizardSilent then
      MsgBox('Certif Buddy is installed, but PATH and GitHub Copilot CLI configuration could not start. Error code: ' + IntToStr(ResultCode), mbError, MB_OK);
  end
  else if ResultCode <> 0 then
  begin
    PostInstallFailed := True;
    Log('PATH and MCP configuration failed. Exit code: ' + IntToStr(ResultCode));
    if not WizardSilent then
      MsgBox('Certif Buddy is installed, but PATH and GitHub Copilot CLI configuration failed. Exit code: ' + Format('0x%.8x', [ResultCode]), mbError, MB_OK);
  end;

  if not WizardSilent and CertificatePage.Values[0] then
  begin
    if not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
      '-NoProfile -ExecutionPolicy Bypass -File "' +
      ExpandConstant('{tmp}\Install-CertifBuddyCertificate.ps1') + '" -CertificatePath "' +
      ExpandConstant('{tmp}\CertifBuddySigningCertificate.cer') + '"',
      '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    begin
      PostInstallFailed := True;
      Log('Could not launch certificate installation. Error: ' + IntToStr(ResultCode));
      MsgBox('Certif Buddy is installed, but certificate installation could not start. Automatic updates cannot be verified.' + #13#10 + 'Error code: ' + IntToStr(ResultCode), mbError, MB_OK);
    end
    else if ResultCode <> 0 then
    begin
      PostInstallFailed := True;
      Log('Certificate installation failed. Exit code: ' + IntToStr(ResultCode));
      MsgBox('Certif Buddy is installed, but the certificate could not be trusted. Automatic updates cannot be verified.' + #13#10 + 'Exit code: ' + Format('0x%.8x', [ResultCode]), mbError, MB_OK);
    end;

  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
begin
  { A running MCP server (started by Copilot or VS Code) must not be left to Restart Manager:
    the installs where it was shut down by Restart Manager are the ones where the following
    PowerShell steps failed with 0xC0000142. Stop it here, before any Restart Manager shutdown. }
  Result := '';
  if Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /T /IM {#CliExeName}', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    Log('Stopped running Certif Buddy MCP servers. taskkill exit code: ' + IntToStr(ResultCode))
  else
    Log('Could not run taskkill for the Certif Buddy MCP server. Error: ' + IntToStr(ResultCode));
end;

function GetCustomSetupExitCode: Integer;
begin
  Result := 0;
  if PostInstallFailed then
    Result := 20;
end;

procedure RegisterPreviousData(PreviousDataKey: Integer);
begin
  SetPreviousData(PreviousDataKey, 'Tasks', WizardSelectedTasks(False));
end;
