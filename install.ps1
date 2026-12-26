[CmdletBinding(SupportsShouldProcess)]
param([switch]$IncludeDriver,[switch]$ConfirmDisposableTestVM,[string]$DriverPackage,[string]$Devcon)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
if (Get-Process BdmAudioMixer -ErrorAction SilentlyContinue) { throw 'Close BDM Audio Mixer first.' }
if ($IncludeDriver) {
 if (!$ConfirmDisposableTestVM) { throw 'Experimental driver: use a disposable Windows VM and explicitly confirm.' }
 if (!$DriverPackage -or !$Devcon) { throw 'Supply a built, signed driver package directory and WDK devcon.exe path.' }
 & "$PSScriptRoot\driver\install-driver.ps1" -Package $DriverPackage -Devcon $Devcon -ConfirmDisposableTestVM -WhatIf:$WhatIfPreference
}
if (!$PSCmdlet.ShouldProcess('Current user','Build and install BDM Audio Mixer')) { return }
& .\build.ps1
$dest = Join-Path $env:LOCALAPPDATA 'Programs\BDM Audio Mixer'
New-Item -ItemType Directory -Force $dest | Out-Null
Copy-Item .\publish\* $dest -Recurse -Force
$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'BDM Audio Mixer.lnk'))
$link.TargetPath = Join-Path $dest 'BdmAudioMixer.exe'
$link.WorkingDirectory = $dest
$link.Save()
Write-Host "Installed to $dest. Audio starts stopped. No default audio device changed."
