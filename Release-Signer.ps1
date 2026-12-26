# Local signing worker. Never builds or executes code downloaded from GitHub.
[CmdletBinding()]
param([switch]$Publish)
$ErrorActionPreference='Stop'
$repo='Bendemen-Studios/BDM-PC-Control-Hub'
$root=$PSScriptRoot
$log=Join-Path $root 'signer.log'
function Log([string]$message){Add-Content -LiteralPath $log -Value ("{0:o} {1}" -f [DateTime]::UtcNow,$message);Write-Host $message}
function Gh([string[]]$Arguments){
 $out=& $script:gh @Arguments
 if($LASTEXITCODE -ne 0){throw "GitHub CLI failed: $($Arguments[0])"}
 return ($out -join "`n")
}
function Api([string]$path){Gh @('api',$path)|ConvertFrom-Json}
function Pin($cert){[BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($cert.RawData)).Replace('-','')}
$mutex=[System.Threading.Mutex]::new($false,'Local\BdmReleaseSigner')
$held=$false;$tmp=$null
try{
 $held=$mutex.WaitOne(0);if(!$held){return}
 $gh=(Get-Command gh.exe -CommandType Application -ErrorAction Stop).Source
 $pin=(Get-Content -LiteralPath (Join-Path $root 'update-publisher.sha256') -Raw).Trim().ToUpperInvariant()
 if($pin -notmatch '^[0-9A-F]{64}$'){throw 'Invalid local publisher pin'}
 $cert=@(Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert|Where-Object {$_.HasPrivateKey -and (Pin $_) -eq $pin -and $_.NotBefore -le (Get-Date) -and $_.NotAfter -gt (Get-Date)})
 if($cert.Count -ne 1){throw 'Exactly one valid pinned local signing certificate is required.'}
 $sha=(Api "repos/$repo/branches/main").commit.sha
 if($sha -notmatch '^[0-9a-f]{40}$'){throw 'Invalid main commit'}
 $runs=Api "repos/$repo/actions/workflows/build.yml/runs?branch=main&head_sha=$sha&status=success&per_page=20"
 $run=$runs.workflow_runs|Where-Object {$_.head_sha -eq $sha -and $_.head_branch -eq 'main' -and $_.conclusion -eq 'success' -and $_.event -in @('push','workflow_dispatch') -and $_.head_repository.full_name -eq $repo -and $_.repository.full_name -eq $repo}|Select-Object -First 1
 if(!$run){Log "Waiting for successful main CI: $sha";return}
 $artifacts=(Api "repos/$repo/actions/runs/$($run.id)/artifacts?name=BDM-release-candidate").artifacts
 $artifact=@($artifacts|Where-Object {$_.name -eq 'BDM-release-candidate' -and !$_.expired -and $_.size_in_bytes -gt 0 -and $_.size_in_bytes -le 510000000})
 if($artifact.Count -ne 1){Log 'No unique eligible release candidate. Check repository public pin variable.';return}
 $tmp=Join-Path $root ([Guid]::NewGuid().ToString('N'))
 New-Item -ItemType Directory -Path $tmp|Out-Null
 Gh @('run','download',[string]$run.id,'--repo',$repo,'--name','BDM-release-candidate','--dir',$tmp)|Out-Null
 $setup=Get-Item -LiteralPath (Join-Path $tmp 'BDM-PC-Control-Hub-Setup.exe')
 $manifest=Join-Path $tmp 'release-manifest.json'
 if(@(Get-ChildItem -LiteralPath $tmp -Force).Count -ne 2){throw 'Unexpected artifact contents'}
 $m=Get-Content -LiteralPath $manifest -Raw|ConvertFrom-Json
 $version=[string]$m.Version
 if($version -notmatch '^1\.0\.0-rc\.(0|[1-9]\d{0,3})\.(0|[1-9]\d{0,3})(\.(0|[1-9]\d{0,3}))?$'){throw 'Unsupported candidate version'}
 $tag="v$version"
 if($m.File -ne $setup.Name -or $m.SourceCommit -ne $sha -or $m.PublisherSHA256 -ne $pin -or $m.Signature -ne 'NotSigned' -or $m.DriverIncluded -isnot [bool] -or $m.DriverIncluded -ne $false -or $m.Bytes -ne $setup.Length -or $setup.Length -le 0 -or $setup.Length -gt 500000000 -or $m.SHA256 -ne (Get-FileHash -LiteralPath $setup.FullName).Hash -or ([string]$setup.VersionInfo.ProductVersion).Trim() -ne $version -or (Get-AuthenticodeSignature -LiteralPath $setup.FullName).Status -ne 'NotSigned'){throw 'Candidate integrity or metadata mismatch'}
 # Check existing release (including drafts) and tags; never overwrite. Fail closed on API errors.
 $releases=Gh @('api','--paginate',"repos/$repo/releases?per_page=100",'--jq',".[] | .tag_name")
 if(($releases -split "`n") -contains $tag){Log "Release or draft already exists: $tag";return}
 $tags=Api "repos/$repo/git/matching-refs/tags/$tag"
 if(@($tags|Where-Object {$_.ref -eq "refs/tags/$tag"}).Count -gt 0){Log "Tag exists: $tag";return}
 # Refuse downgrade or republishing an older candidate, including previous RC patches.
 function RcNumber([string]$t){if($t -match '^v1\.0\.0-rc\.(\d{1,4})\.(\d{1,4})(?:\.(\d{1,4}))?$'){return ([long]$Matches[1]*100000000+[long]$Matches[2]*10000+[long]$Matches[3])};return -1}
 $number=RcNumber $tag
 foreach($existing in ($releases -split "`n")){if((RcNumber $existing) -ge $number -or $existing -match '^v1\.0\.0$'){throw "Candidate is not newer than $existing"}}
 if(!$Publish){Log "Verified unsigned candidate $tag for $sha; no signing or publishing performed.";return}
 if((Api "repos/$repo/branches/main").commit.sha -ne $sha){throw 'Main advanced before signing'}
 $sig=Set-AuthenticodeSignature -FilePath $setup.FullName -Certificate $cert[0] -HashAlgorithm SHA256
 if($sig.Status -ne 'Valid' -or !$sig.SignerCertificate -or (Pin $sig.SignerCertificate) -ne $pin){throw 'Local signature failed trust or pin verification'}
 $m.Signature='Valid';$m.Bytes=(Get-Item -LiteralPath $setup.FullName).Length;$m.SHA256=(Get-FileHash -LiteralPath $setup.FullName).Hash
 $m|ConvertTo-Json|Set-Content -LiteralPath $manifest -Encoding UTF8
 if($m.Bytes -gt 500000000){throw 'Signed installer too large'}
 if((Api "repos/$repo/branches/main").commit.sha -ne $sha){throw 'Main advanced before publication'}
 Gh @('release','create',$tag,$setup.FullName,$manifest,'--repo',$repo,'--target',$sha,'--draft','--prerelease','--title',"BDM PC Control Hub $version",'--notes',"Verified signed RC from main $sha. See repository changelog.")|Out-Null
 $draft=Gh @('release','view',$tag,'--repo',$repo,'--json','isDraft,assets,tagName')|ConvertFrom-Json
 if(!$draft.isDraft -or $draft.tagName -ne $tag -or @($draft.assets).Count -ne 2){throw 'Draft verification failed; review manually'}
 foreach($path in @($setup.FullName,$manifest)){
  $item=Get-Item -LiteralPath $path
  $remote=@($draft.assets|Where-Object {$_.name -eq $item.Name})
  # gh release view exposes digest in modern gh; use REST asset metadata for independent verification.
  if($remote.Count -ne 1 -or $remote[0].size -ne $item.Length){throw 'Draft asset size mismatch'}
  $releaseList=Api "repos/$repo/releases?per_page=100"
  $candidate=@($releaseList|Where-Object {$_.tag_name -eq $tag -and $_.draft})
  if($candidate.Count -ne 1){throw 'Draft not found'}
  $asset=@($candidate[0].assets|Where-Object {$_.name -eq $item.Name})
  if($asset.Count -ne 1 -or $asset[0].digest -ne ('sha256:'+(Get-FileHash -LiteralPath $path).Hash.ToLowerInvariant())){throw 'Draft asset digest mismatch; review manually'}
 }
 if((Api "repos/$repo/branches/main").commit.sha -ne $sha){throw 'Main advanced; draft retained for manual review'}
 Gh @('release','edit',$tag,'--repo',$repo,'--draft=false')|Out-Null
 Log "Published $tag ($sha)"
}catch{Log ("ERROR: "+$_.Exception.Message);exit 1}
finally{if($tmp -and (Test-Path -LiteralPath $tmp)){Remove-Item -LiteralPath $tmp -Recurse -Force};if($held){$mutex.ReleaseMutex()};$mutex.Dispose()}
