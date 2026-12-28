[CmdletBinding()]
param([switch]$SkipDriver)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$logs = Join-Path $root 'validation-results'
New-Item -ItemType Directory -Force $logs | Out-Null
$results = [ordered]@{ version='1.0.0-rc.25.0.1'; utc=[DateTime]::UtcNow.ToString('o'); mixer='not run'; driver='not run'; endpoints='not run'; hardware='not tested' }
function Invoke-Logged([string]$Name,[scriptblock]$Action) {
  try { & $Action *>&1 | Out-File (Join-Path $logs "$Name.log") -Encoding utf8; $results[$Name]='passed' }
  catch { $_ | Out-File (Join-Path $logs "$Name.log") -Append; $results[$Name]='failed' }
}
Invoke-Logged mixer { & (Join-Path $root 'build.ps1') }
if (!$SkipDriver) { Invoke-Logged driver { & (Join-Path $root 'driver/build-driver.ps1') } }
Invoke-Logged endpoints {
  $expected = (Get-Content (Join-Path $root 'driver/endpoint-contract.json') -Raw | ConvertFrom-Json).channels.name
  $devices = @(Get-PnpDevice -Class AudioEndpoint -PresentOnly -ErrorAction Stop)
  $devices | Select-Object FriendlyName,Status,InstanceId | Format-Table -AutoSize | Out-String
  foreach ($name in $expected) {
    $matches = @($devices | Where-Object { $_.Status -eq 'OK' -and ($_.FriendlyName -eq $name -or ([string]$_.FriendlyName).StartsWith("$name (") -or ([string]$_.FriendlyName).EndsWith(" ($name)")) })
    if ($matches.Count -ne 1) { throw "Expected one healthy endpoint for $name; found $($matches.Count)" }
  }
}
$results | ConvertTo-Json | Set-Content (Join-Path $logs 'summary.json') -Encoding utf8
$results | Format-Table
if ($results.mixer -ne 'passed' -or (!$SkipDriver -and $results.driver -ne 'passed')) { Get-Content (Join-Path $logs 'mixer.log') | Write-Host; exit 1 }
# Endpoint enumeration is diagnostic only; it is not proof of playback.
