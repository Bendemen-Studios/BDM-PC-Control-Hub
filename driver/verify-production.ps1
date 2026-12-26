[CmdletBinding()]
param([Parameter(Mandatory)][string]$Package,[Parameter(Mandatory)][string]$SignTool)
$ErrorActionPreference='Stop'
$Package=(Resolve-Path -LiteralPath $Package).Path
$SignTool=(Resolve-Path -LiteralPath $SignTool).Path
 $toolSignature=Get-AuthenticodeSignature -FilePath $SignTool
if ($toolSignature.Status -ne 'Valid' -or $toolSignature.SignerCertificate.Subject -notmatch 'CN=Microsoft Corporation(,|$)') { throw 'Untrusted SignTool' }
$cat=Join-Path $Package 'sysvad.cat'
$inf=Join-Path $Package 'ComponentizedAudioSample.inf'
if (!(Select-String -LiteralPath $inf -SimpleMatch 'Root\BDMVirtualAudio' -Quiet)) { throw 'Wrong hardware ID' }
$sig=Get-AuthenticodeSignature -FilePath $cat
if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch 'CN=Microsoft Windows Hardware Compatibility Publisher(,|$)') { throw 'Microsoft production catalog required' }
foreach ($name in @('ComponentizedAudioSample.inf','TabletAudioSample.sys','KeywordDetectorContosoAdapter.dll')) {
 $file=Join-Path $Package $name
 if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing $name" }
 & $SignTool verify /kp /v /c $cat $file
 if ($LASTEXITCODE -ne 0) { throw "Kernel catalog verification failed: $name" }
}
Write-Host 'Signature gate passed. Runtime stability and HVCI compatibility are NOT established. No installation performed.'
