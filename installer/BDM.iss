#define AppVersion "1.0.0-rc.25.0.4"
[Setup]
AppId=Bendemen.BDMAudioMixer
AppName=BDM PC Control Hub
AppVersion={#AppVersion}
AppPublisher=Bendemen
AppPublisherURL=https://www.bendemen.com
DefaultDirName={autopf}\Bendemen\BDM PC Control Hub
UsePreviousAppDir=no
DefaultGroupName=BDM PC Control Hub
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=BDM-PC-Control-Hub-Setup
SetupIconFile=bdm.ico
UninstallDisplayName=BDM PC Control Hub
VersionInfoVersion=1.0.0.249
VersionInfoProductVersion=1.0.0.249
VersionInfoTextVersion=1.0.0-rc.25.0.4
VersionInfoProductTextVersion=1.0.0-rc.25.0.4
UninstallDisplayIcon={app}\BDM PC Control Hub.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
[Tasks]
Name: desktopicon; Description: "Create a desktop shortcut"; Flags: unchecked
[Files]
Source: "..\installer-publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\driver\verify-production.ps1"; DestDir: "{app}\driver"; Flags: ignoreversion
Source: "..\driver\install-production.ps1"; DestDir: "{app}\driver"; Flags: ignoreversion
Source: "..\docs\rc164-installer.md"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "Backup-Settings.ps1"; DestDir: "{app}\tools"; Flags: ignoreversion
Source: "Backup-Settings.cmd"; DestDir: "{app}\tools"; Flags: ignoreversion
Source: "..\docs\rc210.md"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\driver\Install-Production-Audio.cmd"; DestDir: "{app}\driver"; Flags: ignoreversion
[InstallDelete]
Type: files; Name: "{commonprograms}\BDM Audio Mixer.lnk"
Type: files; Name: "{commondesktop}\BDM Audio Mixer.lnk"
[Icons]
Name: "{commonprograms}\BDM Install Audio Driver"; Filename: "{app}\driver\Install-Production-Audio.cmd"; WorkingDir: "{app}\driver"; Check: HasProductionDriver
Name: "{commonprograms}\BDM Settings Backup"; Filename: "{app}\tools\Backup-Settings.cmd"; WorkingDir: "{app}\tools"
Name: "{commonprograms}\BDM PC Control Hub"; Filename: "{app}\BDM PC Control Hub.exe"; WorkingDir: "{app}"
Name: "{commondesktop}\BDM PC Control Hub"; Filename: "{app}\BDM PC Control Hub.exe"; Tasks: desktopicon
[Run]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -File ""{app}\driver\install-production.ps1"" -Package ""{app}\production-driver"" -SignTool ""{app}\production-driver\signtool.exe"" -DevCon ""{app}\production-driver\devcon.exe"" -Install"; Description: "Install verified BDM audio driver (experimental runtime; reboot may be required)"; Flags: postinstall unchecked skipifsilent; Check: HasProductionDriver
Filename: "{app}\BDM PC Control Hub.exe"; Description: "Launch BDM PC Control Hub"; Flags: nowait postinstall skipifsilent runasoriginaluser

[Code]
procedure CurStepChanged(CurStep: TSetupStep);
var OldExe: String;
begin
  if CurStep = ssPostInstall then
  begin
    OldExe := ExpandConstant('{autopf}\Bendemen\BDM Audio Mixer\BdmAudioMixer.exe');
    if FileExists(OldExe) and not FileExists(OldExe + '.legacy-backup') then
      if not RenameFile(OldExe, OldExe + '.legacy-backup') then
        Log('Legacy executable retained; close it and use the new shortcut.');
  end;
end;

function HasProductionDriver: Boolean;
begin
  Result := FileExists(ExpandConstant('{app}\production-driver\sysvad.cat'));
end;
