[CmdletBinding()]
param([ValidateSet('Baseline','Installed','AfterReboot','AfterSleep','AfterRemoval')][string]$Phase='Installed',[ValidateRange(1,168)][int]$Hours=24)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'endpoint-identity.ps1')
$vm=Get-CimInstance Win32_ComputerSystem
if ($vm.Manufacturer -ne 'Microsoft Corporation' -or $vm.Model -ne 'Virtual Machine') { throw 'Disposable Hyper-V guest required.' }
$dir=Join-Path (Split-Path $PSScriptRoot -Parent) ('validation-results\'+$Phase+'-'+(Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Path $dir -ErrorAction Stop | Out-Null
$expected=@((Get-Content (Join-Path $PSScriptRoot 'endpoint-contract.json') -Raw | ConvertFrom-Json).channels.name)
$devices=@(Get-PnpDevice -PresentOnly)
$roots=@($devices | Where-Object { $_.Class -eq 'MEDIA' -and (Get-PnpDeviceProperty -InstanceId $_.InstanceId -KeyName DEVPKEY_Device_HardwareIds -ErrorAction SilentlyContinue).Data -contains 'Root\BDMVirtualAudio' })
$render=@($devices | Where-Object { $_.Class -eq 'AudioEndpoint' -and $_.InstanceId -match '^SWD\\MMDEVAPI\\\{0\.0\.0\.' })
$rows=@(foreach($name in $expected){
 $matches=@($render | Where-Object { (Get-BdmChannel $_.InstanceId) -eq $name })
 $active=@($matches | Where-Object { $guid=[regex]::Match($_.InstanceId,'\{[0-9a-fA-F-]{36}\}$').Value; $guid -and $_.Status -eq 'OK' -and (Get-ItemProperty -LiteralPath "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\$guid" -ErrorAction SilentlyContinue).DeviceState -eq 1 })
 [pscustomobject]@{Name=$name;Matches=$matches.Count;Active=$active.Count;InstanceIds=@($matches | Select-Object -ExpandProperty InstanceId)}
})
$remote=Test-BdmRemoteAudio $devices
if($remote){Write-Warning 'Remote Audio detected; use Hyper-V basic session for endpoint validation.'}
$absent=$Phase -in @('Baseline','AfterRemoval')
$pass=if($remote){$false}elseif($absent){$roots.Count -eq 0 -and @($rows | Where-Object Matches -ne 0).Count -eq 0}else{$roots.Count -eq 1 -and $roots[0].Status -eq 'OK' -and @($rows | Where-Object {$_.Matches -ne 1 -or $_.Active -ne 1}).Count -eq 0 -and @($rows.InstanceIds | Select-Object -Unique).Count -eq 6}
$guard=try{Get-CimInstance -Namespace root\Microsoft\Windows\DeviceGuard -ClassName Win32_DeviceGuard}catch{$null}
$secure=try{Confirm-SecureBootUEFI}catch{'Unknown'}
$os=Get-CimInstance Win32_OperatingSystem
[pscustomobject]@{Phase=$Phase;Time=(Get-Date).ToString('o');OSBuild=$os.BuildNumber;LastBoot=$os.LastBootUpTime;SecureBoot=$secure;HVCI=if($guard){$guard.SecurityServicesRunning -contains 2}else{'Unknown'};RootCount=$roots.Count;RemoteAudioDetected=$remote;EndpointCheckPassed=$pass;Channels=$rows;PlaybackValidated=$false} | ConvertTo-Json -Depth 8 | Set-Content (Join-Path $dir 'report.json') -Encoding UTF8
foreach($log in @('System','Microsoft-Windows-CodeIntegrity/Operational')){
 $file=Join-Path $dir (($log -replace '[^a-zA-Z0-9-]','_')+'.txt')
 try { Get-WinEvent -FilterHashtable @{LogName=$log;StartTime=(Get-Date).AddHours(-$Hours);Level=@(1,2,3)} -MaxEvents 300 -ErrorAction Stop | Select-Object TimeCreated,Id,ProviderName,Message | Format-List | Out-String -Width 300 | Set-Content $file } catch { Set-Content $file "Unavailable or no matching events: $_" }
}
Get-ChildItem "$env:SystemRoot\Minidump" -Filter '*.dmp' -ErrorAction SilentlyContinue | Select-Object Name,Length,LastWriteTime | ConvertTo-Json | Set-Content (Join-Path $dir 'minidumps.json')
$rows | Format-Table Name,Matches,Active
Write-Host "Report: $dir. Endpoint check: $pass. Playback and driver stability NOT certified."
if(!$pass){exit 2}
