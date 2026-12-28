[CmdletBinding()]
param([switch]$BuildInstaller)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$results=[ordered]@{Version='1.0.0-rc.25.0.5'; UTC=[DateTime]::UtcNow.ToString('o'); Build='Not run'; Installer='Not run'; Manifest='Not run'; AudioPlayback='Manual test required'; Hardware='Manual test required'; UpdateRecovery='Manual test required'; StableReady=$false}
try {
 & dotnet build .\BdmAudioMixer.csproj -c Release -r win-x64
 if($LASTEXITCODE -ne 0){throw 'Compilation failed'}
 $results.Build='Passed'
 if($BuildInstaller){
  $results.Installer='Failed'
  & powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build-Installer.ps1
  if($LASTEXITCODE -ne 0){throw 'Installer build failed'}
  $results.Installer='Passed'; $results.Manifest='Failed'
  $m=Get-Content .\dist\release-manifest.json -Raw | ConvertFrom-Json
  $setup=Get-Item .\dist\BDM-PC-Control-Hub-Setup.exe
  if($m.Version -ne $results.Version -or $m.File -ne $setup.Name -or $m.Bytes -ne $setup.Length -or $m.DriverIncluded -ne $false -or $m.SHA256 -ne (Get-FileHash $setup.FullName -Algorithm SHA256).Hash){throw 'Manifest mismatch'}
  $results.Manifest='Passed'
 }
} catch { if($results.Build -ne 'Passed'){$results.Build='Failed'}; Write-Warning $_; $failed=$true }
finally { $results | ConvertTo-Json | Set-Content .\release-readiness.json -Encoding UTF8; $results | Format-Table }
if($failed){exit 1}
