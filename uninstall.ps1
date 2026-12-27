[CmdletBinding(SupportsShouldProcess)]
param([switch]$RemoveDriver,[switch]$ConfirmDisposableTestVM)
$ErrorActionPreference = 'Stop'
if (Get-Process -Name BdmAudioMixer,"BDM PC Control Hub" -ErrorAction SilentlyContinue) { throw 'Close mixer first.' }
if ($RemoveDriver) {
 if (!$ConfirmDisposableTestVM) { throw 'Confirm disposable test VM.' }
 $devices = @(Get-PnpDevice | Where-Object { (Get-PnpDeviceProperty -InstanceId $_.InstanceId -KeyName DEVPKEY_Device_HardwareIds -ErrorAction SilentlyContinue).Data -contains 'Root\BDMVirtualAudio' })
 foreach ($d in $devices) { if ($PSCmdlet.ShouldProcess($d.InstanceId,'Remove BDM device')) { & pnputil.exe /remove-device $d.InstanceId; if ($LASTEXITCODE -ne 0) { throw 'Device removal failed.' } } }
 Write-Host 'Driver store packages retained intentionally; inspect pnputil /enum-drivers before manual removal.'
}
foreach ($p in @((Join-Path $env:LOCALAPPDATA 'Programs\BDM PC Control Hub'),(Join-Path ([Environment]::GetFolderPath('Programs')) 'BDM PC Control Hub.lnk'))) { if ((Test-Path -LiteralPath $p) -and $PSCmdlet.ShouldProcess($p,'Remove installed application')) { Remove-Item -LiteralPath $p -Recurse -Force } }
Write-Host 'User settings preserved.'
