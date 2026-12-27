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
 if($dll.Count -ne 1 -or $license.Count -lt 1){throw 'SDL runtime or license missing.'}
 Copy-Item -LiteralPath $dll[0].FullName -Destination (Join-Path $Destination 'SDL2.dll') -Force
 Copy-Item -LiteralPath $license[0].FullName -Destination (Join-Path $Destination 'SDL2-LICENSE.txt') -Force
}finally{Remove-Item -LiteralPath $tmp -Recurse -Force}
