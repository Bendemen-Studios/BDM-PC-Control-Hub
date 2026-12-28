$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
try {
 $computer = Get-CimInstance Win32_ComputerSystem
 if ($computer.Manufacturer -ne 'Microsoft Corporation' -or $computer.Model -ne 'Virtual Machine') { throw 'Hyper-V guest required.' }
 if (!([Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
  $child = Start-Process -FilePath "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -ArgumentList ('-NoProfile -ExecutionPolicy Bypass -File "' + $PSCommandPath + '"') -Verb RunAs -Wait -PassThru
  exit $child.ExitCode
 }
 $manifest = Get-Content -LiteralPath "$PSScriptRoot\build-manifest.json" -Raw | ConvertFrom-Json
 if ($manifest.Version -ne '1.0.0-rc.25.0.4' -or $manifest.SigningMode -ne 'Test' -or $manifest.CertificateSubject -ne 'CN=WDKTestCert Bendemen BDM Audio Driver Test') { throw 'Unsupported test build manifest.' }
 $pkg = Join-Path $PSScriptRoot 'package'
 if ((Get-FileHash (Join-Path $pkg 'TabletAudioSample.sys')).Hash -ne $manifest.DriverSHA256 -or (Get-FileHash (Join-Path $pkg 'sysvad.cat')).Hash -ne $manifest.CatalogSHA256) { throw 'Package hash mismatch.' }
 Write-Host "Experimental VM installer; driver build $($manifest.Version). Certificate: $($manifest.Thumbprint)"
 if ((Read-Host 'Compare thumbprint with host build; confirm disposable VM checkpoint and certificate trust (type YES)') -cne 'YES') { throw 'Cancelled.' }
 & "$PSScriptRoot\driver\install-personal-test.ps1" -Package $pkg -ExpectedThumbprint $manifest.Thumbprint -ConfirmDisposableTestVM -TrustLocalTestCertificate
 exit 0
} catch { Write-Host $_ -ForegroundColor Red; exit 1 }
