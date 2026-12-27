[CmdletBinding(SupportsShouldProcess)]
param([switch]$IncludeDriver,[switch]$ConfirmDisposableTestVM,[string]$DriverPackage,[string]$Devcon)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
if (Get-Process -Name BdmAudioMixer,"BDM PC Control Hub" -ErrorAction SilentlyContinue) { throw 'Close BDM PC Control Hub first.' }
if ($IncludeDriver) {
 if (!$ConfirmDisposableTestVM) { throw 'Experimental driver: use a disposable Windows VM and explicitly confirm.' }
 if (!$DriverPackage -or !$Devcon) { throw 'Supply a built, signed driver package directory and WDK devcon.exe path.' }
 & "$PSScriptRoot\driver\install-driver.ps1" -Package $DriverPackage -Devcon $Devcon -ConfirmDisposableTestVM -WhatIf:$WhatIfPreference
}
if (!$PSCmdlet.ShouldProcess('Current user','Build and install BDM PC Control Hub')) { return }
& .\build.ps1
$dest = Join-Path $env:LOCALAPPDATA 'Programs\BDM PC Control Hub'
New-Item -ItemType Directory -Force $dest | Out-Null
Copy-Item .\publish\* $dest -Recurse -Force
$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'BDM PC Control Hub.lnk'))
$link.TargetPath = Join-Path $dest 'BDM PC Control Hub.exe'
$link.WorkingDirectory = $dest
$link.Save()
$oldLink=Join-Path ([Environment]::GetFolderPath('Programs')) 'BDM Audio Mixer.lnk'
if(Test-Path -LiteralPath $oldLink){Remove-Item -LiteralPath $oldLink -Force}
$oldExe=Join-Path $env:LOCALAPPDATA 'Programs\BDM Audio Mixer\BdmAudioMixer.exe'
if((Test-Path -LiteralPath $oldExe) -and !(Test-Path -LiteralPath "$oldExe.legacy-backup")){Move-Item -LiteralPath $oldExe -Destination "$oldExe.legacy-backup"}
Write-Host "Installed to $dest. Audio starts stopped. No default audio device changed."
