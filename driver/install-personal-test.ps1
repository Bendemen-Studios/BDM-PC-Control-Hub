[CmdletBinding(SupportsShouldProcess)]
param([string]$Package,[string]$Devcon,[string]$SignTool,[string]$Certificate,[Parameter(Mandatory)][string]$ExpectedThumbprint,[switch]$ConfirmDisposableTestVM,[switch]$TrustLocalTestCertificate)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'endpoint-identity.ps1')
if (!$ConfirmDisposableTestVM) { throw 'Use a disposable Windows VM with a snapshot; explicit confirmation required.' }
if (!([Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Run elevated.' }
if (!$Package) { throw 'Use the RC13.7 Build-BDM.cmd output and its VM installer.' }
$Package = (Resolve-Path -LiteralPath $Package).Path
$computer = Get-CimInstance Win32_ComputerSystem
if ($computer.Manufacturer -ne 'Microsoft Corporation' -or $computer.Model -ne 'Virtual Machine') { throw 'Hyper-V guest required.' }
$tools = Join-Path (Split-Path $PSScriptRoot -Parent) 'tools'
if (!$Devcon) { $Devcon = Join-Path $tools 'devcon.exe' }
if (!$SignTool) { $SignTool = Join-Path $tools 'signtool.exe' }
if (!$Certificate) { $Certificate = Join-Path $tools 'BDM-Test.cer' }
$SignTool = (Resolve-Path -LiteralPath $SignTool).Path
$Certificate = (Resolve-Path -LiteralPath $Certificate).Path
if ((Get-AuthenticodeSignature $SignTool).Status -ne 'Valid') { throw 'SignTool signature invalid.' }
$Devcon = (Resolve-Path -LiteralPath $Devcon).Path
if ((Get-AuthenticodeSignature $Devcon).Status -ne 'Valid') { throw 'Devcon signature invalid.' }
$boot = & bcdedit /enum '{current}' | Out-String
if ($LASTEXITCODE -ne 0 -or $boot -notmatch '(?im)^testsigning\s+(Yes|Ja)\s*$') { throw 'Test signing is not enabled. No boot settings changed.' }
$cat = Join-Path $Package 'sysvad.cat'
$inf = Join-Path $Package 'ComponentizedAudioSample.inf'
$sys = Join-Path $Package 'TabletAudioSample.sys'
foreach ($p in @($cat,$inf,$sys,(Join-Path $Package 'KeywordDetectorContosoAdapter.dll'))) { if (!(Test-Path -LiteralPath $p -PathType Leaf)) { throw "Missing $p" } }
$id = 'Root\BDMVirtualAudio'
if (!(Select-String -LiteralPath $inf -SimpleMatch $id -Quiet)) { throw 'Wrong hardware ID.' }
function Get-BdmDevices { Get-PnpDevice -ErrorAction Stop | Where-Object { (Get-PnpDeviceProperty -InstanceId $_.InstanceId -KeyName DEVPKEY_Device_HardwareIds -ErrorAction SilentlyContinue).Data -contains $id } }
if (@(Get-BdmDevices).Count) { throw 'Existing BDM device; uninstall first.' }
$sig = Get-AuthenticodeSignature $cat
$cert = $sig.SignerCertificate
if (!$cert -or $cert.Subject -ne 'CN=WDKTestCert Bendemen BDM Audio Driver Test' -or $cert.Subject -ne $cert.Issuer) { throw 'Expected local self-signed WDK certificate.' }
$thumb = $cert.Thumbprint
$public = [Security.Cryptography.X509Certificates.X509Certificate2]::new($Certificate)
if ($public.HasPrivateKey -or $public.Thumbprint -ne $thumb -or $thumb -ne $ExpectedThumbprint -or $cert.NotBefore -gt (Get-Date) -or $cert.NotAfter -lt (Get-Date)) { throw 'Public certificate must match catalog signer and explicitly supplied thumbprint.' }
$cert = $public
$stores = @('Root','TrustedPublisher')
$missing = @($stores | Where-Object { !(Test-Path "Cert:\LocalMachine\$_\$thumb") })
if ($missing.Count -and !$TrustLocalTestCertificate) { throw 'Explicit -TrustLocalTestCertificate required in disposable VM.' }
if (!$PSCmdlet.ShouldProcess($id,'Trust local test certificate and install experimental driver')) { return }
$logDir = Join-Path (Split-Path $PSScriptRoot -Parent) ('validation-results\install-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $logDir -Force | Out-Null
function Get-AudioEndpoints {
 # Enumerate present devices first: an empty AudioEndpoint class is normal in a VM.
 Get-PnpDevice -PresentOnly -ErrorAction Stop | Where-Object { $_.Class -eq 'AudioEndpoint' }
}
foreach ($serviceName in @('AudioEndpointBuilder','Audiosrv')) {
 $service = Get-Service -Name $serviceName -ErrorAction Stop
 if ($service.Status -ne 'Running') { throw "Audio service $serviceName is not running. Start it before retrying." }
}
if (Test-BdmRemoteAudio @(Get-AudioEndpoints)) { throw 'Remote Audio detected. Disable Enhanced Session Mode and reconnect before installing.' }
$before = @(Get-AudioEndpoints | Select-Object -ExpandProperty InstanceId)
Write-Host "Existing audio endpoints: $($before.Count)"
Write-Host "Diagnostics: $logDir"
function Get-EndpointRows {
 $roots = @(Get-BdmDevices | Select-Object -ExpandProperty InstanceId)
 foreach ($d in @(Get-AudioEndpoints)) {
  $props = @(Get-PnpDeviceProperty -InstanceId $d.InstanceId -ErrorAction SilentlyContinue)
  $parent = ($props | Where-Object KeyName -eq 'DEVPKEY_Device_Parent' | Select-Object -First 1).Data
  $render = $d.InstanceId -match '^SWD\\MMDEVAPI\\\{0\.0\.0\.'
  $guid = [regex]::Match($d.InstanceId,'\{[0-9a-fA-F-]{36}\}$').Value
  $reg = $null; $state = $null
  if ($guid) {
   $direction = if ($render) {'Render'} else {'Capture'}
   $key = "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\$direction\$guid"
   $state = (Get-ItemProperty -LiteralPath $key -ErrorAction SilentlyContinue).DeviceState
   $reg = Get-ItemProperty -LiteralPath "$key\Properties" -ErrorAction SilentlyContinue
  }
  $values = @($props | ForEach-Object { $_.Data } | Where-Object { $_ -is [string] })
  if ($reg) { $values += @($reg.PSObject.Properties | Where-Object { $_.Name -notlike 'PS*' -and $_.Value -is [string] } | ForEach-Object Value) }
  [pscustomobject]@{Channel=(Get-BdmChannel $d.InstanceId);Name=$d.FriendlyName;Status=$d.Status;InstanceId=$d.InstanceId;New=($before -notcontains $d.InstanceId);Render=$render;DeviceState=$state;Parent=$parent;RootParent=($roots -contains $parent);Values=$values;Properties=@($props | Select-Object KeyName,Type,Data);Registry=$reg}
 }
}
function Save-EndpointDiagnostics {
 $rows = @(Get-EndpointRows)
 ConvertTo-Json -InputObject $rows -Depth 10 | Set-Content (Join-Path $logDir 'endpoints.json') -Encoding UTF8
 $rows | Select-Object Name,Status,InstanceId,New,Render,DeviceState,Parent,RootParent | Format-Table -AutoSize | Out-String -Width 400 | Set-Content (Join-Path $logDir 'endpoints.txt')
 $rows | Select-Object Name,InstanceId,Values | Format-List | Out-String -Width 400 | Set-Content (Join-Path $logDir 'endpoint-identities.txt')
 Get-BdmDevices | ForEach-Object { Get-PnpDeviceProperty -InstanceId $_.InstanceId -ErrorAction SilentlyContinue } | Format-List * | Out-String -Width 300 | Set-Content (Join-Path $logDir 'root-properties.txt')
 Get-Content "$env:windir\INF\setupapi.dev.log" -Tail 500 | Set-Content (Join-Path $logDir 'setupapi.txt')
 Write-Host "Diagnostics: $logDir"
}
$added = @(); $attempted = $false
Start-Transcript -Path (Join-Path $logDir 'install-transcript.txt') -ErrorAction Stop | Out-Null
try {
 foreach ($name in $missing) {
  $store = [Security.Cryptography.X509Certificates.X509Store]::new($name,'LocalMachine')
  try { $store.Open('ReadWrite'); $store.Add($cert); $added += $name } finally { $store.Close() }
 }
 if ((Get-AuthenticodeSignature $cat).Status -ne 'Valid') { throw 'Catalog trust validation failed.' }
 # Test-only Authenticode validation; Windows still enforces kernel loading policy.
 foreach ($member in @($sys,$inf,(Join-Path $Package 'KeywordDetectorContosoAdapter.dll'))) {
  & $SignTool verify /pa /v /c $cat $member
  if ($LASTEXITCODE -ne 0) { throw "Test catalog member verification failed: $member" }
 }

 $attempted = $true
 Write-Host 'Installing driver; Windows may take time to enumerate devices.'
 & $Devcon install $inf $id
 if ($LASTEXITCODE -notin @(0,1)) { throw 'Install failed or requires reboot; reverting device and trust changes.' }
 $rootDevices = @(Get-BdmDevices)
 if ($rootDevices.Count -ne 1 -or $rootDevices[0].Status -ne 'OK') { throw 'Root device missing, duplicate or unhealthy after installation.' }
 $expected = (Get-Content (Join-Path $PSScriptRoot 'endpoint-contract.json') -Raw | ConvertFrom-Json).channels.name
 $ready = $false
  $timer=[Diagnostics.Stopwatch]::StartNew()
 while ($timer.Elapsed.TotalSeconds -lt 90) {
  Write-Host "Checking endpoints ($([int]$timer.Elapsed.TotalSeconds)/90 seconds)"
  $rows = @(Get-EndpointRows)
  $mapping = @(); $bad = @()
  foreach ($n in $expected) {
   $matches = @($rows | Where-Object { $_.New -and $_.Render -and $_.Status -eq 'OK' -and $_.DeviceState -eq 1 -and $_.Channel -eq $n })
   if ($matches.Count -ne 1) { $bad += $n } else { $mapping += [pscustomobject]@{Channel=$n;InstanceId=$matches[0].InstanceId;Name=$matches[0].Name} }
  }
  if (!$bad.Count -and @($mapping.InstanceId | Select-Object -Unique).Count -eq 6) { $ready = $true; break }
  Start-Sleep -Seconds 2
 }
 Save-EndpointDiagnostics
 ConvertTo-Json -InputObject @($mapping) -Depth 4 | Set-Content (Join-Path $logDir 'channel-mapping.json') -Encoding UTF8
 if (!$ready) { throw "Missing, inactive or ambiguous endpoints: $($bad -join ', '). See $logDir before retrying." }
 Write-Host 'Six endpoints detected. Playback and HVCI runtime compatibility still require testing.'
} catch {
 if ($attempted) { try { Save-EndpointDiagnostics } catch { Write-Warning "Diagnostic capture failed: $_" } }
 if ($attempted) {
  try { Get-WinEvent -FilterHashtable @{LogName='Microsoft-Windows-CodeIntegrity/Operational'; StartTime=(Get-Date).AddMinutes(-5)} -MaxEvents 10 -ErrorAction Stop | Select-Object TimeCreated,Id,Message | Format-List | Out-Host } catch { Write-Warning 'No recent Code Integrity events available.' }
 }
 if ($attempted) { try { foreach ($d in @(Get-BdmDevices)) { & pnputil.exe /remove-device $d.InstanceId; if ($LASTEXITCODE -ne 0) { Write-Warning 'Device rollback failed; restore VM snapshot.' } } } catch { Write-Warning 'Device rollback incomplete; restore VM snapshot.' } }
 foreach ($name in $added) { try { Remove-Item -LiteralPath "Cert:\LocalMachine\$name\$thumb" -ErrorAction Stop } catch { Write-Warning 'Certificate rollback incomplete; restore VM snapshot.' } }
 throw
} finally { Stop-Transcript | Out-Null }
