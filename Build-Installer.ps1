param([string]$ProductionDriverPackage,[string]$SignTool,[string]$DevCon,[switch]$UnsignedPreview,[string]$PublisherPin,[string]$SourceCommit)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
try {
 $iscc = @((Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),(Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),(Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')) | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
 if (!$iscc) { throw 'Install Inno Setup 6 from https://jrsoftware.org/isdl.php first.' }
 $stage = Join-Path $PSScriptRoot 'installer-publish'
 if (Test-Path -LiteralPath $stage) { throw 'Move or remove the previous installer-publish directory before rebuilding.' }
 $oldManifest = Join-Path $PSScriptRoot 'dist\release-manifest.json'
 if (Test-Path -LiteralPath $oldManifest) { Remove-Item -LiteralPath $oldManifest -ErrorAction Stop }
 & .\Fetch-HidMaestro.ps1
 & dotnet publish .\BdmAudioMixer.csproj -c Release -r win-x64 --self-contained true -o $stage
 if ($LASTEXITCODE -ne 0 -or !(Test-Path (Join-Path $stage 'BDM PC Control Hub.exe'))) { throw 'App publish failed.' }
 & .\Fetch-ControllerRuntime.ps1 -Destination $stage
 & .\Fetch-OpenRgb.ps1 -Destination $stage
 if($PublisherPin){
  if(!$UnsignedPreview -or $PublisherPin -notmatch '^[0-9A-Fa-f]{64}$' -or $SourceCommit -notmatch '^[0-9a-f]{40}$'){throw 'Invalid CI candidate metadata'}
  Set-Content -LiteralPath (Join-Path $stage 'update-publisher.sha256') -Value $PublisherPin.ToUpperInvariant() -Encoding ASCII
 }elseif(!$UnsignedPreview -and (Test-Path .\update-publisher.sha256)){Copy-Item .\update-publisher.sha256 $stage}
 $includeDriver = [bool]$ProductionDriverPackage
 if ($includeDriver) {
  if (!$SignTool -or !$DevCon) { throw 'Supply Microsoft-signed SignTool and DevCon.' }
  & .\driver\install-production.ps1 -Package $ProductionDriverPackage -SignTool $SignTool -DevCon $DevCon
  $driverStage=Join-Path $stage 'production-driver'
  New-Item -ItemType Directory -Path $driverStage | Out-Null
  foreach($name in @('sysvad.cat','ComponentizedAudioSample.inf','TabletAudioSample.sys','KeywordDetectorContosoAdapter.dll')) {
   Copy-Item -LiteralPath (Join-Path $ProductionDriverPackage $name) -Destination $driverStage
  }
  Copy-Item -LiteralPath $SignTool -Destination (Join-Path $driverStage 'signtool.exe')
  Copy-Item -LiteralPath $DevCon -Destination (Join-Path $driverStage 'devcon.exe')
  & .\driver\install-production.ps1 -Package $driverStage -SignTool (Join-Path $driverStage 'signtool.exe') -DevCon (Join-Path $driverStage 'devcon.exe')
 }
 & $iscc (Join-Path $PSScriptRoot 'installer\BDM.iss')
 if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed.' }
 $setup = Join-Path $PSScriptRoot 'dist\BDM-PC-Control-Hub-Setup.exe'
 if (!(Test-Path -LiteralPath $setup -PathType Leaf)) { throw 'Setup executable missing.' }
 Write-Host "Installer ready: $setup"
 if(!$UnsignedPreview -and (Test-Path .\update-publisher.sha256)){
  $pin=(Get-Content .\update-publisher.sha256 -Raw).Trim()
  $cert=Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Where-Object { $_.HasPrivateKey -and [BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($_.RawData)).Replace('-','') -eq $pin } | Select-Object -First 1
  if(!$cert){throw 'Pinned signing certificate not found'}
  $sig=Set-AuthenticodeSignature -FilePath $setup -Certificate $cert -HashAlgorithm SHA256
  if($sig.Status -ne 'Valid'){throw "Signature not trusted: $($sig.Status)"}
 }
 $version=([xml](Get-Content .\BdmAudioMixer.csproj -Raw)).SelectSingleNode("/Project/PropertyGroup/Version").InnerText.Trim()
 $actualVersion=([string][Diagnostics.FileVersionInfo]::GetVersionInfo($setup).ProductVersion).Trim()
 Write-Host "Installer product version: '$actualVersion'; expected: '$version'"
 if ($actualVersion -ne $version) { throw 'Installer product version does not match project' }
 $hash=Get-FileHash -LiteralPath $setup -Algorithm SHA256
 $hash
 [pscustomobject]@{Version=$version;File=(Split-Path $setup -Leaf);SHA256=$hash.Hash;Bytes=(Get-Item -LiteralPath $setup).Length;Signature=(Get-AuthenticodeSignature -FilePath $setup).Status.ToString();DriverIncluded=$includeDriver;PublisherSHA256=$PublisherPin;SourceCommit=$SourceCommit} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'dist\release-manifest.json') -Encoding UTF8
 exit 0
} catch { Write-Host $_ -ForegroundColor Red; exit 1 }
