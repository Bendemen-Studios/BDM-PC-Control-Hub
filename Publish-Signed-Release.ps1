[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$repo='Bendemen-Studios/BDM-PC-Control-Hub'
if (!(Get-Command gh -ErrorAction SilentlyContinue)) { throw 'Install GitHub CLI and run gh auth login first.' }
if (!(Test-Path .\update-publisher.sha256)) { throw 'Copy your existing PUBLIC signing pin to this checkout. Do not generate a different signing key.' }
$pin=(Get-Content .\update-publisher.sha256 -Raw).Trim()
if($pin -notmatch '^[0-9A-Fa-f]{64}$'){throw 'Invalid publisher pin'}
& gh auth status
if($LASTEXITCODE -ne 0){throw 'GitHub authentication failed'}
& git fetch origin main
if($LASTEXITCODE -ne 0){throw 'Cannot fetch remote main'}
$head=(& git rev-parse HEAD).Trim()
$remote=(& git rev-parse origin/main).Trim()
if($head -ne $remote){throw 'Checkout is not current GitHub main. Pull the latest source first.'}
if(@(& git status --porcelain --untracked-files=normal).Count -gt 0){throw 'Uncommitted files found; use a clean checkout.'}
$version=([xml](Get-Content .\BdmAudioMixer.csproj -Raw)).SelectSingleNode("/Project/PropertyGroup/Version").InnerText.Trim()
$tag="v$version"
if($version -notmatch '^\d+\.\d+\.\d+-rc\.\d+(\.\d+)?$'){throw 'This script publishes release candidates only.'}
$existing=@(& git ls-remote --tags origin "refs/tags/$tag")
if($LASTEXITCODE -ne 0){throw 'Tag check failed'}
if($existing.Count -gt 0){throw 'Release tag already exists; refusing to overwrite it.'}
if(Test-Path .\installer-publish){throw 'Move the previous installer-publish directory before building.'}
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build-Installer.ps1
if($LASTEXITCODE -ne 0){throw 'Installer build/signing failed'}
$setup=Get-Item .\dist\BDM-PC-Control-Hub-Setup.exe
$m=Get-Content .\dist\release-manifest.json -Raw | ConvertFrom-Json
$s=Get-AuthenticodeSignature -LiteralPath $setup.FullName
if($s.Status -ne 'Valid' -or !$s.SignerCertificate){throw 'Signature invalid'}
$actual=[BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($s.SignerCertificate.RawData)).Replace('-','')
if($actual -ne $pin -or $m.Version -ne $version -or $m.Signature -ne 'Valid' -or $m.File -ne $setup.Name -or $m.DriverIncluded -ne $false -or $m.Bytes -ne $setup.Length -or $m.SHA256 -ne (Get-FileHash $setup.FullName -Algorithm SHA256).Hash -or ([string]$setup.VersionInfo.ProductVersion).Trim() -ne $version){throw 'Release verification failed'}
& gh release create $tag $setup.FullName .\dist\release-manifest.json --repo $repo --target $head --title "BDM PC Control Hub $version" --prerelease --notes "Verified signed release candidate $version. See source documentation."
if($LASTEXITCODE -ne 0){throw 'Release creation failed. Check GitHub before retrying.'}
Write-Host "Signed release published: https://github.com/$repo/releases/tag/$tag"
