[CmdletBinding()]
param([string]$Package,[string]$SignToolPath,[switch]$TestPolicy)
if (!$Package) { $Package = Join-Path $PSScriptRoot 'reference\audio\sysvad\x64\Debug\package' }
$ErrorActionPreference = 'Stop'
$Package = (Resolve-Path -LiteralPath $Package).Path
$cat = Join-Path $Package 'sysvad.cat'
$inf = Join-Path $Package 'ComponentizedAudioSample.inf'
foreach ($name in @('sysvad.cat','ComponentizedAudioSample.inf','TabletAudioSample.sys','KeywordDetectorContosoAdapter.dll')) {
 if (!(Test-Path -LiteralPath (Join-Path $Package $name) -PathType Leaf)) { throw "Missing $name" }
}
$sig = Get-AuthenticodeSignature -FilePath $cat
$thumb = if ($sig.SignerCertificate) { $sig.SignerCertificate.Thumbprint } else { $null }
$secure = try { Confirm-SecureBootUEFI -ErrorAction Stop } catch { 'Unknown' }
$guard = try { Get-CimInstance -Namespace root\Microsoft\Windows\DeviceGuard -ClassName Win32_DeviceGuard } catch { $null }
$boot = & bcdedit /enum '{current}' 2>&1 | Out-String
[pscustomobject]@{
 Package = $Package
 HardwareIdCorrect = [bool](Select-String -LiteralPath $inf -SimpleMatch 'Root\BDMVirtualAudio' -Quiet)
 CatalogStatus = $sig.Status
 CatalogMessage = $sig.StatusMessage
 Signer = $sig.SignerCertificate.Subject
 Thumbprint = $thumb
 TrustedRoot = if ($thumb) { Test-Path "Cert:\LocalMachine\Root\$thumb" } else { $false }
 TrustedPublisher = if ($thumb) { Test-Path "Cert:\LocalMachine\TrustedPublisher\$thumb" } else { $false }
 SecureBoot = $secure
 VBS = $guard.VirtualizationBasedSecurityStatus
 HVCIRunning = if ($guard) { $guard.SecurityServicesRunning -contains 2 } else { 'Unknown' }
 TestSigning = if ($LASTEXITCODE -eq 0) { [bool]($boot -match '(?im)^testsigning\s+(Yes|Ja)\s*$') } else { 'Unknown' }
} | Format-List
$kit = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
if (!$SignToolPath) { $SignToolPath = Join-Path (Split-Path $PSScriptRoot -Parent) 'tools\signtool.exe' }
$signTool = if (Test-Path -LiteralPath $SignToolPath -PathType Leaf) { Get-Item -LiteralPath $SignToolPath } else { Get-ChildItem $kit -Filter signtool.exe -Recurse -ErrorAction SilentlyContinue | Where-Object { $_.Directory.Name -eq 'x64' } | Sort-Object FullName -Descending | Select-Object -First 1 }
if ($signTool -and (Get-AuthenticodeSignature $signTool.FullName).Status -eq 'Valid') {
 $policy = if ($TestPolicy) { '/pa' } else { '/kp' }
 & $signTool.FullName verify $policy /v /c $cat (Join-Path $Package 'TabletAudioSample.sys')
 Write-Host "Signature verification ($policy) exit code: $LASTEXITCODE"
} else { Write-Warning 'SignTool not found; kernel signature not verified.' }
Write-Host 'Read-only diagnostic. No certificates, boot settings or drivers changed. HVCI runtime compatibility is not established by this check.'
