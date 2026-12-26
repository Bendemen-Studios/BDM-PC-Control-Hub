[CmdletBinding(SupportsShouldProcess)]
param([Parameter(Mandatory)][string]$Package,[Parameter(Mandatory)][string]$Devcon,[switch]$ConfirmDisposableTestVM)
$ErrorActionPreference = 'Stop'
if (!$ConfirmDisposableTestVM) { throw 'Disposable test VM confirmation required.' }
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
if (!([Security.Principal.WindowsPrincipal]::new($identity)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Run elevated in the test VM.' }
$Package = (Resolve-Path -LiteralPath $Package).Path
$Devcon = (Resolve-Path -LiteralPath $Devcon).Path
if ((Get-AuthenticodeSignature -FilePath $Devcon).Status -ne 'Valid') { throw 'Devcon must have a valid signature.' }
$inf = Join-Path $Package 'ComponentizedAudioSample.inf'
$cat = Join-Path $Package 'sysvad.cat'
foreach ($p in @($inf,$cat,(Join-Path $Package 'tabletaudiosample.sys'),(Join-Path $Package 'keyworddetectorcontosoadapter.dll'))) { if (!(Test-Path -LiteralPath $p -PathType Leaf)) { throw "Missing package file: $p" } }
if ((Get-AuthenticodeSignature -FilePath $cat).Status -ne 'Valid') { throw 'Catalog signature is not trusted. No security settings will be changed.' }
$id = 'Root\BDMVirtualAudio'
if (!(Select-String -LiteralPath $inf -SimpleMatch $id -Quiet)) { throw 'Not the BDM INF.' }
$existing = @(Get-PnpDevice -ErrorAction Stop | Where-Object { $h = Get-PnpDeviceProperty -InstanceId $_.InstanceId -KeyName DEVPKEY_Device_HardwareIds -ErrorAction SilentlyContinue; $h.Data -contains $id })
if ($existing.Count) { throw 'BDM device already exists. Remove it explicitly before reinstalling.' }
if ($PSCmdlet.ShouldProcess($id,'Install experimental root audio device')) {
 & $Devcon install $inf $id
 if ($LASTEXITCODE -notin @(0,1)) { throw "Driver installation failed ($LASTEXITCODE). Inspect Device Manager and setupapi.dev.log; revert VM snapshot if necessary." }
 if ($LASTEXITCODE -eq 1) { Write-Warning 'Restart required.' }
}
