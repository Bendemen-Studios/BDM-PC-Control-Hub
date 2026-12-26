# One-time setup on the owner's Windows PC. Never print or commit signing secrets.
[CmdletBinding()]
param([switch]$ApprovePrivateSigning)
$ErrorActionPreference='Stop'
$repo='Bendemen-Studios/BDM-PC-Control-Hub'
$environment='release-signing'
if(!$ApprovePrivateSigning){throw 'Use -ApprovePrivateSigning only if you authorize GitHub Actions on main to sign future private-test releases.'}
$gh=(Get-Command gh.exe -CommandType Application -ErrorAction Stop).Source
function Gh([string[]]$Arguments){
 $out=& $script:gh @Arguments
 if($LASTEXITCODE -ne 0){throw "GitHub CLI failed: $($Arguments[0])"}
 return ($out -join "`n")
}
function SetSecret([string]$Name,[string]$Value){
 if($Name -notin @('BDM_SIGNING_PFX_BASE64','BDM_SIGNING_PFX_PASSWORD')){throw 'Unexpected secret name'}
 $psi=New-Object Diagnostics.ProcessStartInfo
 $psi.FileName=$script:gh
 $psi.Arguments="secret set $Name --env release-signing --repo Bendemen-Studios/BDM-PC-Control-Hub"
 $psi.UseShellExecute=$false
 $psi.RedirectStandardInput=$true
 $p=[Diagnostics.Process]::Start($psi)
 try{$p.StandardInput.Write($Value);$p.StandardInput.Close();$p.WaitForExit();if($p.ExitCode -ne 0){throw "Secret upload failed: $Name"}}finally{$p.Dispose()}
}
Gh @('auth','status') | Out-Null
if((Gh @('api',"repos/$repo",'--jq','.permissions.admin')) -ne 'true'){throw 'Repository administrator access required.'}
$vars=Gh @('variable','list','--repo',$repo,'--json','name')|ConvertFrom-Json
if(@($vars|Where-Object {$_.name -in @('BDM_CLOUD_RELEASES','BDM_UPDATE_PUBLISHER_PIN','BDM_PRIVATE_SIGNING')}).Count -gt 0){throw 'Existing signing configuration found. Do not overwrite or rotate a publisher automatically.'}
$envs=Gh @('api','--paginate',"repos/$repo/environments",'--jq','.environments[].name')
if(($envs -split "`n") -notcontains $environment){
 Gh @('api','--method','PUT',"repos/$repo/environments/$environment",'-F','deployment_branch_policy[protected_branches]=false','-F','deployment_branch_policy[custom_branch_policies]=true')|Out-Null
 Gh @('api','--method','POST',"repos/$repo/environments/$environment/deployment-branch-policies",'-f','name=main','-f','type=branch')|Out-Null
}
$envInfo=Gh @('api',"repos/$repo/environments/$environment")|ConvertFrom-Json
$policies=Gh @('api','--paginate',"repos/$repo/environments/$environment/deployment-branch-policies",'--jq','.branch_policies[] | [.name,.type] | @tsv')
if(!$envInfo.deployment_branch_policy.custom_branch_policies -or $policies.Trim() -ne "main`tbranch"){throw 'Restrict release-signing environment to only the main branch before continuing.'}
$secrets=Gh @('secret','list','--env',$environment,'--repo',$repo,'--json','name')|ConvertFrom-Json
if(@($secrets|Where-Object {$_.name -in @('BDM_SIGNING_PFX_BASE64','BDM_SIGNING_PFX_PASSWORD')}).Count -gt 0){throw 'Existing signing secrets found; refusing overwrite.'}
$dir=Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'BDM Private Signing'
if(Test-Path -LiteralPath $dir){throw 'Signing folder already exists. Review the previous setup before generating a new publisher.'}
New-Item -ItemType Directory -Path $dir|Out-Null
$cert=New-SelfSignedCertificate -Type CodeSigningCert -Subject 'CN=Bendemen BDM Private Cloud Signing' -CertStoreLocation Cert:\CurrentUser\My -KeyAlgorithm RSA -KeyLength 3072 -HashAlgorithm SHA256 -KeyExportPolicy Exportable -NotAfter (Get-Date).AddYears(2)
$cer=Join-Path $dir 'BDM-Private-Publisher.cer'
Export-Certificate -Cert $cert -FilePath $cer|Out-Null
$pin=[BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($cert.RawData)).Replace('-','')
Set-Content -LiteralPath (Join-Path $dir 'update-publisher.sha256') -Value $pin -Encoding ASCII
$pfx=Join-Path $env:TEMP ([Guid]::NewGuid().ToString('N')+'.pfx')
try{
 $random=New-Object byte[] 48
 $rng=[Security.Cryptography.RandomNumberGenerator]::Create()
 try{$rng.GetBytes($random)}finally{$rng.Dispose()}
 $password=[Convert]::ToBase64String($random)
 $secure=ConvertTo-SecureString $password -AsPlainText -Force
 Export-PfxCertificate -Cert $cert -FilePath $pfx -Password $secure -ChainOption EndEntityCertOnly|Out-Null
 SetSecret 'BDM_SIGNING_PFX_BASE64' ([Convert]::ToBase64String([IO.File]::ReadAllBytes($pfx)))
 SetSecret 'BDM_SIGNING_PFX_PASSWORD' $password
 Gh @('variable','set','BDM_UPDATE_PUBLISHER_PIN','--repo',$repo,'--body',$pin)|Out-Null
 Gh @('variable','set','BDM_PRIVATE_SIGNING','--repo',$repo,'--body','true')|Out-Null
 Gh @('variable','set','BDM_CLOUD_RELEASES','--repo',$repo,'--body','true')|Out-Null
}finally{
 if(Test-Path -LiteralPath $pfx){Remove-Item -LiteralPath $pfx -Force}
 $password=$null
}
Write-Host "Public certificate: $cer"
Write-Host "SHA256: $pin"
Write-Host 'Private key remains in your Windows certificate store and protected GitHub environment secrets. Never share it.'
Write-Host 'For this PC only, review the exact public certificate and explicitly trust it before installing the initial signed release.'
Gh @('workflow','run','build.yml','--ref','main','--repo',$repo)|Out-Null
Write-Host 'Cloud release build requested. Check GitHub Actions. If a prior setup failed, inspect the existing secrets and variables instead of rerunning.'
