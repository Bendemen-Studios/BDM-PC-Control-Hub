param([Parameter(Mandatory)][string]$Destination)
$ErrorActionPreference='Stop'
# Fixed official SDL release. Require GitHub's published SHA256 on the exact asset.
$tag='release-2.32.10'
$name='SDL2-2.32.10-win32-x64.zip'
$release=Invoke-RestMethod -Uri "https://api.github.com/repos/libsdl-org/SDL/releases/tags/$tag" -Headers @{'User-Agent'='BDM-ControllerRuntime'} -TimeoutSec 30
$assets=@($release.assets | Where-Object {$_.name -ceq $name})
$url="https://github.com/libsdl-org/SDL/releases/download/$tag/$name"
if($assets.Count -ne 1 -or $assets[0].browser_download_url -cne $url -or $assets[0].digest -notmatch '^sha256:[a-f0-9]{64}$'){throw 'Official SDL asset or SHA256 unavailable.'}
$tmp=Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
try{
 $zip=Join-Path $tmp $name
 Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $zip -TimeoutSec 60
 if(('sha256:'+(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()) -cne $assets[0].digest){throw 'SDL digest mismatch.'}
 Expand-Archive -LiteralPath $zip -DestinationPath (Join-Path $tmp 'extracted')
 $dll=@(Get-ChildItem (Join-Path $tmp 'extracted') -Recurse -File -Filter SDL2.dll)
 $license=@(Get-ChildItem (Join-Path $tmp 'extracted') -Recurse -File | Where-Object {$_.Name -match '^(LICENSE|COPYING)(\.txt)?$'})
 if($dll.Count -ne 1){throw 'SDL runtime missing.'}
 if($license.Count -eq 0){
  # Windows binary archives may omit the standalone license. Obtain it from
  # the same official version's source archive, also verified by asset digest.
  $sourceName='SDL2-2.32.10.zip'
  $source=@($release.assets | Where-Object {$_.name -ceq $sourceName})
  $sourceUrl="https://github.com/libsdl-org/SDL/releases/download/$tag/$sourceName"
  if($source.Count -ne 1 -or $source[0].browser_download_url -cne $sourceUrl -or $source[0].digest -notmatch '^sha256:[a-f0-9]{64}$'){throw 'SDL source asset or SHA256 unavailable.'}
  $sourceZip=Join-Path $tmp $sourceName
  Invoke-WebRequest -UseBasicParsing -Uri $sourceUrl -OutFile $sourceZip -TimeoutSec 60
  if(('sha256:'+(Get-FileHash -LiteralPath $sourceZip -Algorithm SHA256).Hash.ToLowerInvariant()) -cne $source[0].digest){throw 'SDL source digest mismatch.'}
  Expand-Archive -LiteralPath $sourceZip -DestinationPath (Join-Path $tmp 'source')
  $license=@(Get-ChildItem (Join-Path $tmp 'source') -Recurse -File | Where-Object {$_.FullName -match '[\\/]SDL2-2\.32\.10[\\/]LICENSE\.txt$'})
 }
 if($license.Count -lt 1){throw 'SDL license missing.'}
 Copy-Item -LiteralPath $dll[0].FullName -Destination (Join-Path $Destination 'SDL2.dll') -Force
 Copy-Item -LiteralPath $license[0].FullName -Destination (Join-Path $Destination 'SDL2-LICENSE.txt') -Force
}finally{Remove-Item -LiteralPath $tmp -Recurse -Force}
