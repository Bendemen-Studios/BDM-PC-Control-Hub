[CmdletBinding()]
param([switch]$ApproveAutomaticSigning,[switch]$Disable)
$ErrorActionPreference='Stop'
$task='BDM Release Signer'
$repo='Bendemen-Studios/BDM-PC-Control-Hub'
if($Disable){Unregister-ScheduledTask -TaskName $task -Confirm:$false -ErrorAction SilentlyContinue;Write-Host 'Automatic signing disabled.';return}
if(!$ApproveAutomaticSigning){throw 'Use -ApproveAutomaticSigning only if you trust every maintainer and CI workflow on main. This authorizes signing future eligible builds.'}
$gh=(Get-Command gh.exe -CommandType Application -ErrorAction Stop).Source
$pin=(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'update-publisher.sha256') -Raw).Trim().ToUpperInvariant()
if($pin -notmatch '^[0-9A-F]{64}$'){throw 'Existing public certificate SHA256 pin is required.'}
$cert=@(Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert|Where-Object {$_.HasPrivateKey -and [BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($_.RawData)).Replace('-','') -eq $pin -and $_.NotAfter -gt (Get-Date)})
if($cert.Count -ne 1){throw 'Existing pinned signing certificate required.'}
& $gh auth status
if($LASTEXITCODE -ne 0){throw 'GitHub CLI authentication required.'}
& $gh variable set BDM_UPDATE_PUBLISHER_PIN --body $pin --repo $repo
if($LASTEXITCODE -ne 0){throw 'Unable to configure public pin variable.'}
$root=Join-Path $env:LOCALAPPDATA 'Bendemen\BDMReleaseSigner'
New-Item -ItemType Directory -Path $root -Force|Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Release-Signer.ps1') -Destination $root -Force
Set-Content -LiteralPath (Join-Path $root 'update-publisher.sha256') -Value $pin -Encoding ASCII
$user=[Security.Principal.WindowsIdentity]::GetCurrent().Name
$action=New-ScheduledTaskAction -Execute "$PSHOME\powershell.exe" -Argument ('-NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File "'+(Join-Path $root 'Release-Signer.ps1')+'" -Publish')
$trigger=New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(1) -RepetitionInterval (New-TimeSpan -Minutes 15)
$principal=New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Limited
$settings=New-ScheduledTaskSettingsSet -MultipleInstances IgnoreNew -StartWhenAvailable -ExecutionTimeLimit (New-TimeSpan -Minutes 30)
Register-ScheduledTask -TaskName $task -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Force|Out-Null
& $gh workflow run build.yml --ref main --repo $repo
if($LASTEXITCODE -ne 0){Write-Warning 'Signer installed; trigger the Windows build manually or wait for next main push.'}
Write-Host "Signer installed. Log: $root\signer.log. Unregister with -Disable."
