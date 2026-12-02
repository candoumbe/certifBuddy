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
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\Configure-CertifBuddy.ps1"" -CliPath ""{app}\{#CliExeName}""{code:GetConfigurationSwitches}"; Flags: runhidden waituntilterminated; StatusMsg: "Configuring PATH and GitHub Copilot CLI..."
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

function NeedsDesktopRuntime: Boolean;
var
  Versions: TArrayOfString;
  I: Integer;
begin
  Result := True;
  if RegGetSubkeyNames(HKLM64,
     'SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.WindowsDesktop.App',
     Versions) then
  begin
    for I := 0 to GetArrayLength(Versions) - 1 do
      if (Versions[I] = '10.0') or (Pos('10.0.', Versions[I]) = 1) then
      begin
        Result := False;
        Exit;
      end;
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
  if (CurStep = ssPostInstall) and not WizardSilent and CertificatePage.Values[0] then
  begin
    if not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
      '-NoProfile -ExecutionPolicy Bypass -File "' +
      ExpandConstant('{tmp}\Install-CertifBuddyCertificate.ps1') + '" -CertificatePath "' +
      ExpandConstant('{tmp}\CertifBuddySigningCertificate.cer') + '"',
      '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    begin
      Log('Could not launch certificate installation. Error: ' + IntToStr(ResultCode));
      MsgBox('Certif Buddy is installed, but certificate installation could not start. Automatic updates cannot be verified.', mbError, MB_OK);
    end
    else if ResultCode <> 0 then
    begin
      Log('Certificate installation failed. Exit code: ' + IntToStr(ResultCode));
      MsgBox('Certif Buddy is installed, but the certificate could not be trusted. Automatic updates cannot be verified.', mbError, MB_OK);
    end;
  end;
end;

procedure RegisterPreviousData(PreviousDataKey: Integer);
begin
  SetPreviousData(PreviousDataKey, 'Tasks', WizardSelectedTasks(False));
end;
