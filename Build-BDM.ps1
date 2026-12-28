$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
try {
 $out = Join-Path $PSScriptRoot 'BDM-VM-Package'
 if (Test-Path -LiteralPath $out) { throw 'Move the existing BDM-VM-Package folder away before rebuilding.' }
 & "$PSScriptRoot\build.ps1"
 & "$PSScriptRoot\driver\build-driver.ps1"
 $base = Join-Path $PSScriptRoot 'driver\reference\audio\sysvad'
 $pkg = Join-Path $base 'x64\Debug\package'
 $pdb = Join-Path $base 'TabletAudioSample\x64\Debug\TabletAudioSample.pdb'
 foreach ($f in @($pdb,(Join-Path $pkg 'TabletAudioSample.sys'),(Join-Path $pkg 'sysvad.cat'))) { if (!(Test-Path -LiteralPath $f -PathType Leaf)) { throw "Missing $f" } }
 $cert = (Get-AuthenticodeSignature (Join-Path $pkg 'sysvad.cat')).SignerCertificate
 if (!$cert -or $cert.Subject -ne 'CN=WDKTestCert Bendemen BDM Audio Driver Test' -or $cert.Subject -ne $cert.Issuer) { throw 'Expected local WDK test certificate.' }
 $kit = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots' -Name KitsRoot10).KitsRoot10
 $tool = @((Get-ChildItem (Join-Path $kit 'bin') -Directory | Where-Object Name -Match '^\d+\.\d+\.\d+\.\d+$' | Sort-Object { [version]$_.Name } -Descending) | ForEach-Object { Join-Path $_.FullName 'x64\signtool.exe' } | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf }) | Select-Object -First 1
 $dev = @((Get-ChildItem (Join-Path $kit 'Tools') -Directory | Where-Object Name -Match '^\d+\.\d+\.\d+\.\d+$' | Sort-Object { [version]$_.Name } -Descending) | ForEach-Object { Join-Path $_.FullName 'x64\devcon.exe' } | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf }) | Select-Object -First 1
 if (!$tool -or !$dev) { throw 'WDK tools not found.' }
 foreach ($f in @($tool,$dev)) { if ((Get-AuthenticodeSignature $f).Status -ne 'Valid') { throw "Invalid tool signature: $f" } }
 foreach ($folder in @('driver','package','symbols','tools')) { New-Item -ItemType Directory -Path (Join-Path $out $folder) -Force | Out-Null }
 Copy-Item -Path (Join-Path $pkg '*') -Destination (Join-Path $out 'package') -Recurse
 Copy-Item -LiteralPath $pdb -Destination (Join-Path $out 'symbols\TabletAudioSample.pdb')
 Copy-Item -LiteralPath (Join-Path $pkg 'TabletAudioSample.sys') -Destination (Join-Path $out 'symbols\TabletAudioSample.sys')
 Copy-Item -LiteralPath $tool -Destination (Join-Path $out 'tools\signtool.exe')
 Copy-Item -LiteralPath $dev -Destination (Join-Path $out 'tools\devcon.exe')
 [IO.File]::WriteAllBytes((Join-Path $out 'tools\BDM-Test.cer'),$cert.Export([Security.Cryptography.X509Certificates.X509ContentType]::Cert))
 Copy-Item -LiteralPath "$PSScriptRoot\driver\install-personal-test.ps1","$PSScriptRoot\driver\endpoint-contract.json" -Destination (Join-Path $out 'driver')
 Copy-Item -LiteralPath "$PSScriptRoot\Install-BDM-Test.cmd","$PSScriptRoot\Install-BDM-Test.ps1" -Destination $out
 Copy-Item -LiteralPath "$PSScriptRoot\driver\collect-stability.ps1","$PSScriptRoot\driver\endpoint-identity.ps1" -Destination (Join-Path $out 'driver')
 Copy-Item -LiteralPath "$PSScriptRoot\Collect-Stability.cmd" -Destination $out
 Copy-Item -LiteralPath "$PSScriptRoot\publish" -Destination $out -Recurse
 [pscustomobject]@{Version='1.0.0-rc.25.0.1';SigningMode='Test';CertificateSubject=$cert.Subject;CertificateExpires=$cert.NotAfter.ToString('o');Thumbprint=$cert.Thumbprint;DriverSHA256=(Get-FileHash (Join-Path $pkg 'TabletAudioSample.sys')).Hash;CatalogSHA256=(Get-FileHash (Join-Path $pkg 'sysvad.cat')).Hash} | ConvertTo-Json | Set-Content (Join-Path $out 'build-manifest.json') -Encoding UTF8
 Write-Host "Copy $out to the disposable VM. Certificate thumbprint: $($cert.Thumbprint)"
 exit 0
} catch { Write-Host $_ -ForegroundColor Red; exit 1 }
