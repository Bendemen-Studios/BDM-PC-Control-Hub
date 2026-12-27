# Only invoked for the tested main commit on an isolated GitHub-hosted Windows runner.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$CandidateDir)
$ErrorActionPreference='Stop'
$repo='Bendemen-Studios/BDM-PC-Control-Hub'
function Invoke-GitHubCli([string[]]$Arguments){
 $out=& gh.exe @Arguments
 if($LASTEXITCODE -ne 0){throw "GitHub CLI failed: $($Arguments[0])"}
 return ($out -join "`n")
}
function Api([string]$Path){Invoke-GitHubCli @('api',$Path)|ConvertFrom-Json}
function Pin($cert){[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($cert.RawData))}
function Assert-Main {
 if((Api "repos/$repo/branches/main").commit.sha -ne $sha){throw 'Main advanced; release this newer commit instead.'}
}
function ReleaseNumber([string]$Tag){
 if($Tag -match '^v?1\.0\.0-rc\.(\d{1,4})\.(\d{1,4})(?:\.(\d{1,4}))?$'){
  return ([long]$Matches[1]*100000000+[long]$Matches[2]*10000+[long]$Matches[3])
 }
 return -1
}
function Assert-Signature([string]$File){
 $sig=Get-AuthenticodeSignature -LiteralPath $File
 if($sig.Status -ne 'Valid' -or !$sig.SignerCertificate -or (Pin $sig.SignerCertificate) -cne $pin){throw 'Invalid or unpinned Authenticode signature.'}
}
if($env:GITHUB_ACTIONS -ne 'true' -or $env:GITHUB_REPOSITORY -cne $repo -or $env:GITHUB_REF -cne 'refs/heads/main' -or $env:GITHUB_EVENT_NAME -notin @('push','workflow_dispatch')){throw 'Not an eligible main CI run.'}
$sha=$env:GITHUB_SHA
$pin=([string]$env:BDM_RELEASE_PIN).Trim().ToUpperInvariant()
if($sha -notmatch '^[a-f0-9]{40}$' -or $pin -notmatch '^[A-F0-9]{64}$'){throw 'Invalid release metadata or missing public certificate pin.'}
Assert-Main
Write-Host "Validating candidate and release metadata."
$setup=Get-Item -LiteralPath (Join-Path $CandidateDir 'BDM-PC-Control-Hub-Setup.exe')
$manifest=Join-Path $CandidateDir 'release-manifest.json'
if(@(Get-ChildItem -LiteralPath $CandidateDir -Force).Count -ne 2){throw 'Unexpected build artifact contents.'}
$m=Get-Content -LiteralPath $manifest -Raw|ConvertFrom-Json
$version=([xml](Get-Content -LiteralPath (Join-Path $env:GITHUB_WORKSPACE 'BdmAudioMixer.csproj') -Raw)).SelectSingleNode('/Project/PropertyGroup/Version').InnerText.Trim()
if($version -notmatch '^1\.0\.0-rc\.(0|[1-9]\d{0,3})\.(0|[1-9]\d{0,3})(\.(0|[1-9]\d{0,3}))?$'){throw 'Unsupported RC version.'}
$tag="v$version"
if($m.Version -cne $version -or $m.File -cne $setup.Name -or $m.SourceCommit -cne $sha -or $m.PublisherSHA256 -cne $pin -or $m.Signature -cne 'NotSigned' -or $m.DriverIncluded -isnot [bool] -or $m.DriverIncluded -or $m.Bytes -ne $setup.Length -or $setup.Length -le 0 -or $setup.Length -gt 500000000 -or $m.SHA256 -ne (Get-FileHash -LiteralPath $setup.FullName).Hash -or ([string]$setup.VersionInfo.ProductVersion).Trim() -cne $version -or (Get-AuthenticodeSignature -LiteralPath $setup.FullName).Status -ne 'NotSigned'){throw 'Build artifact verification failed.'}
$releases=Invoke-GitHubCli @('api','--paginate',"repos/$repo/releases?per_page=100",'--jq','.[] | [.tag_name,.draft] | @tsv')
foreach($line in ($releases -split "`n")){
 if(!$line){continue}
 $fields=$line.TrimEnd("`r") -split "`t"
 if($fields[0] -ceq $tag){
  if($fields[1] -eq 'true'){throw 'An existing draft requires manual review; refusing overwrite.'}
  Write-Host "Release already published: $tag. No overwrite.";return
 }
 if((ReleaseNumber $fields[0]) -ge (ReleaseNumber $tag) -or $fields[0] -match '^v?1\.0\.0$'){throw 'Refusing older RC publication.'}
}
$tags=Api "repos/$repo/git/matching-refs/tags/$tag"
if(@($tags|Where-Object {$_.ref -ceq "refs/tags/$tag"}).Count -gt 0){throw 'Tag already exists; refusing overwrite.'}
if([string]::IsNullOrWhiteSpace($env:BDM_SIGNING_PFX_BASE64) -or [string]::IsNullOrWhiteSpace($env:BDM_SIGNING_PFX_PASSWORD)){throw 'Configure the code-signing certificate secrets in GitHub environment release-signing.'}
Write-Host "Importing and checking the pinned signing certificate."
$cert=$null;$pfxFile=$null;$imported=@();$temporaryTrust=@()
try{
 # Never commit the PFX, expose it as an artifact, print it, or reuse the runner.
 $pfxFile=Join-Path $env:RUNNER_TEMP ([Guid]::NewGuid().ToString('N')+'.pfx')
 [IO.File]::WriteAllBytes($pfxFile,[Convert]::FromBase64String($env:BDM_SIGNING_PFX_BASE64))
 $password=ConvertTo-SecureString $env:BDM_SIGNING_PFX_PASSWORD -AsPlainText -Force
 Remove-Item Env:BDM_SIGNING_PFX_BASE64,Env:BDM_SIGNING_PFX_PASSWORD
 $imported=@(Import-PfxCertificate -FilePath $pfxFile -CertStoreLocation Cert:\CurrentUser\My -Password $password)
 Remove-Item -LiteralPath $pfxFile -Force
 $pfxFile=$null
 $valid=@($imported|Where-Object {$_.HasPrivateKey -and (Pin $_) -ceq $pin -and $_.NotBefore -le (Get-Date) -and $_.NotAfter -gt (Get-Date) -and (@($_.Extensions | Where-Object { $_ -is [Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension] } | ForEach-Object { $_.EnhancedKeyUsages } | ForEach-Object { $_.Value }) -contains '1.3.6.1.5.5.7.3.3')})
 if($valid.Count -ne 1){throw 'No unique valid code-signing certificate matches the public pin.'}
 $cert=$valid[0]
 if($env:BDM_PRIVATE_SIGNING -eq 'true'){
  # Trust only the exact pinned non-CA code-signing certificate on this disposable runner.
  $eku=@($cert.Extensions | Where-Object { $_ -is [Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension] } | ForEach-Object { $_.EnhancedKeyUsages } | ForEach-Object { $_.Value })
  $ca=@($cert.Extensions | Where-Object { $_ -is [Security.Cryptography.X509Certificates.X509BasicConstraintsExtension] -and $_.CertificateAuthority })
  if($cert.Subject -cne $cert.Issuer -or $ca.Count -ne 0 -or $eku.Count -ne 1 -or $eku[0] -ne '1.3.6.1.5.5.7.3.3'){throw 'Private signing requires a pinned, self-issued non-CA code-signing-only certificate.'}
  if($env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Private signing requires a disposable GitHub-hosted runner.'}
  Write-Host "Establishing temporary machine trust on the isolated runner."
  $public=[Security.Cryptography.X509Certificates.X509Certificate2]::new($cert.RawData)
  foreach($storeName in @('Root','TrustedPublisher')){
   $store=[Security.Cryptography.X509Certificates.X509Store]::new($storeName,'LocalMachine')
   try{
    $store.Open('ReadWrite')
    if(!($store.Certificates | Where-Object { (Pin $_) -ceq $pin })){
     $store.Add($public)
     $temporaryTrust+=$storeName
    }
   }finally{$store.Close()}
  }
 }
 Assert-Main
 Write-Host "Signing and timestamping the installer."
 $signature=Set-AuthenticodeSignature -LiteralPath $setup.FullName -Certificate $cert -HashAlgorithm SHA256 -TimestampServer 'http://timestamp.digicert.com'
 Assert-Signature $setup.FullName
 if(!$signature.TimeStamperCertificate){throw 'Timestamp missing; refusing publication.'}
 $m.Signature='Valid'
 $m.Bytes=(Get-Item -LiteralPath $setup.FullName).Length
 $m.SHA256=(Get-FileHash -LiteralPath $setup.FullName).Hash
 if($m.Bytes -gt 500000000){throw 'Signed installer too large.'}
 $m|ConvertTo-Json -Depth 4|Set-Content -LiteralPath $manifest -Encoding utf8NoBOM
 Assert-Main
 Write-Host "Signature and timestamp verified; uploading release assets."
 # Publish only a verified pair. A failed/interrupted draft is never exposed to the updater.
 Invoke-GitHubCli @('release','create',$tag,$setup.FullName,$manifest,'--repo',$repo,'--target',$sha,'--draft','--prerelease','--title',"BDM PC Control Hub $version",'--notes',$(if($env:BDM_PRIVATE_SIGNING -eq 'true'){"Private-test signing only. Install only on PCs that explicitly trust the pinned Bendemen test certificate. Tested main $sha."}else{"Signed and tested release from main $sha."}))|Out-Null
 $drafts=@((Api "repos/$repo/releases?per_page=100")|Where-Object {$_.tag_name -ceq $tag -and $_.draft})
 if($drafts.Count -ne 1 -or @($drafts[0].assets).Count -ne 2){throw 'Draft release verification failed.'}
 $draft=Api "repos/$repo/releases/$($drafts[0].id)"
 if(!$draft.draft -or $draft.tag_name -cne $tag -or @($draft.assets).Count -ne 2 -or $draft.target_commitish -cne $sha){throw 'Draft metadata mismatch.'}
 foreach($path in @($setup.FullName,$manifest)){
  $item=Get-Item -LiteralPath $path
  $remote=@($draft.assets|Where-Object {$_.name -ceq $item.Name})
  if($remote.Count -ne 1 -or $remote[0].size -ne $item.Length){throw 'Uploaded release asset size mismatch.'}
  $asset=Api "repos/$repo/releases/assets/$($remote[0].id)"
  if($asset.digest -cne ('sha256:'+(Get-FileHash -LiteralPath $path).Hash.ToLowerInvariant())){throw 'Uploaded asset digest mismatch.'}
 }
 Assert-Main
 Invoke-GitHubCli @('release','edit',$tag,'--repo',$repo,'--draft=false')|Out-Null
 Write-Host "Published $tag"
 if($env:GITHUB_STEP_SUMMARY){Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Value "Signed update published: https://github.com/$repo/releases/tag/$tag"}
}finally{
 if($pfxFile -and (Test-Path -LiteralPath $pfxFile)){Remove-Item -LiteralPath $pfxFile -Force}
 foreach($storeName in $temporaryTrust){
  $store=[Security.Cryptography.X509Certificates.X509Store]::new($storeName,'LocalMachine')
  try{$store.Open('ReadWrite');foreach($entry in @($store.Certificates|Where-Object {(Pin $_) -ceq $pin})){$store.Remove($entry)}}finally{$store.Close()}
 }
 foreach($c in $imported){Remove-Item -LiteralPath ("Cert:\CurrentUser\My\"+$c.Thumbprint) -DeleteKey -ErrorAction SilentlyContinue}
}
