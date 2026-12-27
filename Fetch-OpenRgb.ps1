param([Parameter(Mandatory)][string]$Destination)
$ErrorActionPreference='Stop'
# Fixed upstream release, official GitHub asset digest cross-checked with Chocolatey.
$version='1.1'
$asset='OpenRGB_1.1_Windows_64_8e16de2.zip'
$url="https://github.com/CalcProgrammer1/OpenRGB/releases/download/release_1.1/$asset"
$sha='63291726C6FC84EB479EF2EE752E97E1187F6CE9C49FD27EEE40DED588A8172A'
$sourceUrl='https://github.com/CalcProgrammer1/OpenRGB/archive/8e16de27858cf2be6af54a33ce003df74cb9fd3e.zip'
$cache=Join-Path $PSScriptRoot '.dependencies\openrgb'
New-Item -ItemType Directory -Force $cache | Out-Null
$zip=Join-Path $cache $asset
$source=Join-Path $cache 'OpenRGB-1.1-source.zip'
if(!(Test-Path -LiteralPath $zip)){
 try{Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile "$zip.partial" -TimeoutSec 120}
 catch{Invoke-WebRequest -UseBasicParsing -Uri "https://codeberg.org/OpenRGB/OpenRGB/releases/download/release_1.1/$asset" -OutFile "$zip.partial" -TimeoutSec 120}
 if((Get-FileHash -LiteralPath "$zip.partial" -Algorithm SHA256).Hash -cne $sha){Remove-Item -LiteralPath "$zip.partial" -Force;throw 'OpenRGB archive digest mismatch.'}
 Move-Item -LiteralPath "$zip.partial" -Destination $zip
}
if((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -cne $sha){throw 'Cached OpenRGB archive digest mismatch.'}
if(!(Test-Path -LiteralPath $source)){
 Invoke-WebRequest -UseBasicParsing -Uri $sourceUrl -OutFile "$source.partial" -TimeoutSec 120
 Move-Item -LiteralPath "$source.partial" -Destination $source
}
$tmp=Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
try{
 $bin=Join-Path $tmp 'binary';$src=Join-Path $tmp 'source'
 Expand-Archive -LiteralPath $zip -DestinationPath $bin
 Expand-Archive -LiteralPath $source -DestinationPath $src
 $exe=@(Get-ChildItem -LiteralPath $bin -Recurse -File -Filter OpenRGB.exe)
 $license=@(Get-ChildItem -LiteralPath $src -Recurse -File | Where-Object {$_.Name -in @('LICENSE','LICENSE.txt','COPYING','COPYING.txt') -and $_.Directory.Parent.FullName -eq $src})
 if($exe.Count -ne 1 -or $license.Count -lt 1){throw 'OpenRGB executable or corresponding source license missing.'}
 $target=Join-Path $Destination 'openrgb'
 if(Test-Path -LiteralPath $target){Remove-Item -LiteralPath $target -Recurse -Force}
 New-Item -ItemType Directory -Path $target -Force | Out-Null
 Get-ChildItem -LiteralPath $exe[0].DirectoryName -Force | Copy-Item -Destination $target -Recurse -Force
 Copy-Item -LiteralPath $source -Destination $target
 Copy-Item -LiteralPath $license[0].FullName -Destination (Join-Path $target 'OpenRGB-GPL-2.0.txt')
 @("OpenRGB $version (unmodified portable backend)","Binary: $url","SHA256: $sha","Corresponding source: $sourceUrl","Checksum reference: https://community.chocolatey.org/packages/openrgb.portable/1.1.0","GPL-2.0: see OpenRGB-GPL-2.0.txt and the included source archive. BDM communicates with the separate process via the published SDK.") | Set-Content -LiteralPath (Join-Path $target 'BDM-OpenRGB-NOTICE.txt') -Encoding UTF8
 Write-Host "Bundled verified OpenRGB $version with source. No driver installation or execution."
}finally{Remove-Item -LiteralPath $tmp -Recurse -Force}
