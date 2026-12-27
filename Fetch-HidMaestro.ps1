$ErrorActionPreference='Stop'
# Fetch the exact upstream release; verify the official GitHub asset digest.
# This script only copies SDK and license files. No driver execution in CI.
$tag='v2.4.3'
$name="HIDMaestro-$tag.zip"
$api="https://api.github.com/repos/hifihedgehog/HIDMaestro/releases/tags/$tag"
$url="https://github.com/hifihedgehog/HIDMaestro/releases/download/$tag/$name"
$release=Invoke-RestMethod -Uri $api -Headers @{'User-Agent'='BDM-ControllerRuntime'} -TimeoutSec 30
$assets=@($release.assets | Where-Object {$_.name -ceq $name})
if($assets.Count -ne 1 -or $assets[0].browser_download_url -cne $url -or $assets[0].digest -notmatch '^sha256:[a-f0-9]{64}$'){throw 'Official HIDMaestro asset or digest unavailable.'}
$tmp=Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
try{
 $zip=Join-Path $tmp $name
 Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $zip -TimeoutSec 120
 if(('sha256:'+(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()) -cne $assets[0].digest){throw 'HIDMaestro digest mismatch.'}
 Expand-Archive -LiteralPath $zip -DestinationPath (Join-Path $tmp 'extracted')
 $root=Join-Path $tmp 'extracted'
 $dll=@(Get-ChildItem $root -Recurse -File -Filter 'HIDMaestro.Core.dll' | Where-Object {$_.DirectoryName -eq $root})
 if($dll.Count -ne 1){
  $dll=@(Get-ChildItem $root -Recurse -File -Filter 'HIDMaestro.Core.dll' | Where-Object {Test-Path (Join-Path $_.DirectoryName 'LICENSE')})
 }
 if($dll.Count -ne 1){throw 'HIDMaestro SDK missing or ambiguous.'}
 $folder=$dll[0].DirectoryName
 $dest=Join-Path $PSScriptRoot '.dependencies\hidmaestro'
 New-Item -ItemType Directory -Path $dest -Force | Out-Null
 foreach($pair in @(@('HIDMaestro.Core.dll','HIDMaestro.Core.dll'),@('LICENSE','HIDMaestro-LICENSE.txt'),@('THIRD-PARTY-NOTICES.txt','HIDMaestro-THIRD-PARTY-NOTICES.txt'))){
  $source=Join-Path $folder $pair[0]
  if(!(Test-Path -LiteralPath $source -PathType Leaf)){throw "HIDMaestro missing $($pair[0])."}
  Copy-Item -LiteralPath $source -Destination (Join-Path $dest $pair[1]) -Force
 }
}finally{Remove-Item -LiteralPath $tmp -Recurse -Force}
