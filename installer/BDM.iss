#define AppVersion "1.0.0-rc.24.2"
[Setup]
AppId=Bendemen.BDMAudioMixer
AppName=BDM PC Control Hub
AppVersion={#AppVersion}
AppPublisher=Bendemen
AppPublisherURL=https://www.bendemen.com
DefaultDirName={autopf}\Bendemen\BDM Audio Mixer
DefaultGroupName=BDM PC Control Hub
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=BDM-PC-Control-Hub-Setup
SetupIconFile=bdm.ico
UninstallDisplayName=BDM PC Control Hub
VersionInfoVersion=1.0.0.242
VersionInfoProductVersion=1.0.0.242
VersionInfoTextVersion=1.0.0-rc.24.2
VersionInfoProductTextVersion=1.0.0-rc.24.2
UninstallDisplayIcon={app}\BdmAudioMixer.exe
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
[Icons]
Name: "{commonprograms}\BDM Install Audio Driver"; Filename: "{app}\driver\Install-Production-Audio.cmd"; WorkingDir: "{app}\driver"; Check: HasProductionDriver
Name: "{commonprograms}\BDM Settings Backup"; Filename: "{app}\tools\Backup-Settings.cmd"; WorkingDir: "{app}\tools"
Name: "{commonprograms}\BDM PC Control Hub"; Filename: "{app}\BdmAudioMixer.exe"; WorkingDir: "{app}"
Name: "{commondesktop}\BDM PC Control Hub"; Filename: "{app}\BdmAudioMixer.exe"; Tasks: desktopicon
[Run]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -File ""{app}\driver\install-production.ps1"" -Package ""{app}\production-driver"" -SignTool ""{app}\production-driver\signtool.exe"" -DevCon ""{app}\production-driver\devcon.exe"" -Install"; Description: "Install verified BDM audio driver (experimental runtime; reboot may be required)"; Flags: postinstall unchecked skipifsilent; Check: HasProductionDriver
Filename: "{app}\BdmAudioMixer.exe"; Description: "Launch BDM PC Control Hub"; Flags: nowait postinstall skipifsilent runasoriginaluser

[Code]
function HasProductionDriver: Boolean;
begin
  Result := FileExists(ExpandConstant('{app}\production-driver\sysvad.cat'));
end;
