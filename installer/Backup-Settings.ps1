[CmdletBinding()]
param([ValidateSet('Backup','Restore')][string]$Mode='Backup',[string]$BackupPath)
$ErrorActionPreference='Stop'
if (Get-Process -Name BdmAudioMixer,"BDM PC Control Hub" -ErrorAction SilentlyContinue) { throw 'Close BDM PC Control Hub first.' }
$roots=@('BDM Audio Mixer','BDM PC Control Hub')
if ($Mode -eq 'Backup') {
 if (!$BackupPath) { $BackupPath=Join-Path ([Environment]::GetFolderPath('MyDocuments')) ('BDM Backups\'+[guid]::NewGuid().ToString()) }
 if (Test-Path -LiteralPath $BackupPath) { throw 'Backup destination already exists.' }
 New-Item -ItemType Directory -Path $BackupPath -Force | Out-Null
 foreach ($name in $roots) { $source=Join-Path $env:LOCALAPPDATA $name; if (Test-Path -LiteralPath $source) { Copy-Item -LiteralPath $source -Destination (Join-Path $BackupPath $name) -Recurse -ErrorAction Stop } }
 Set-Content -LiteralPath (Join-Path $BackupPath 'bdm-backup.txt') -Value 'BDM settings backup v1'
 Write-Host "Backup saved: $BackupPath"
} else {
 if (!$BackupPath -or !(Test-Path -LiteralPath (Join-Path $BackupPath 'bdm-backup.txt') -PathType Leaf)) { throw 'Select a BDM backup folder.' }
 foreach ($name in $roots) { if (Test-Path -LiteralPath (Join-Path $env:LOCALAPPDATA $name)) { throw 'Move existing settings folders to a safe location before restoring. No overwrite allowed.' } }
 foreach ($name in $roots) { $source=Join-Path $BackupPath $name; if (Test-Path -LiteralPath $source) { Copy-Item -LiteralPath $source -Destination (Join-Path $env:LOCALAPPDATA $name) -Recurse -ErrorAction Stop } }
 Write-Host 'Settings restored.'
}
