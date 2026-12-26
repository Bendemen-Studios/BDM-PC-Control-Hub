[CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
param([Parameter(Mandatory)][string]$Package,[Parameter(Mandatory)][string]$SignTool,[Parameter(Mandatory)][string]$DevCon,[switch]$Install)
$ErrorActionPreference='Stop'
$Package=(Resolve-Path -LiteralPath $Package).Path
$DevCon=(Resolve-Path -LiteralPath $DevCon).Path
$sig=Get-AuthenticodeSignature -FilePath $DevCon
if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch 'CN=Microsoft Corporation(,|$)') { throw 'Microsoft-signed DevCon required.' }
& "$PSScriptRoot\verify-production.ps1" -Package $Package -SignTool $SignTool
if (!$Install) { Write-Host 'Verification only. No driver installed.'; return }
$principal=[Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
if (!$principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Run in an elevated PowerShell.' }
if (!(Confirm-SecureBootUEFI)) { throw 'Secure Boot must be enabled for this production workflow.' }
$dg=Get-CimInstance -Namespace root\Microsoft\Windows\DeviceGuard -ClassName Win32_DeviceGuard
if ($dg.SecurityServicesRunning -notcontains 2) { throw 'Memory integrity must be running for this production workflow.' }
$bcd=& "$env:SystemRoot\System32\bcdedit.exe" /enum '{current}'
if ($LASTEXITCODE -ne 0 -or ($bcd -match '^\s*(testsigning|nointegritychecks)\s+')) { throw 'Non-default or unverifiable boot integrity settings. Installation refused.' }
$existing=@(Get-PnpDevice -Class MEDIA | Where-Object { $ids=(Get-PnpDeviceProperty -InstanceId $_.InstanceId -KeyName DEVPKEY_Device_HardwareIds -ErrorAction Stop).Data; $ids -contains 'Root\BDMVirtualAudio' })
if ($existing.Count) { throw 'Existing BDM device found. Migration is not supported by this installer.' }
if ($PSCmdlet.ShouldProcess('Root\BDMVirtualAudio','Install Microsoft-signed BDM driver')) {
 & $DevCon install (Join-Path $Package 'ComponentizedAudioSample.inf') 'Root\BDMVirtualAudio'
 if ($LASTEXITCODE -notin @(0,1)) { throw "DevCon failed ($LASTEXITCODE). Inspect setupapi.dev.log before retrying." }
 Write-Host 'Installation requested. Reboot if required and validate all six endpoints. No runtime certification is implied.'
}
