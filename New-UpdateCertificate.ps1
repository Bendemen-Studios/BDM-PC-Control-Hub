$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
if(Test-Path .\update-publisher.sha256){throw 'Publisher pin already exists. Do not rotate automatically.'}
$c=New-SelfSignedCertificate -Type CodeSigningCert -Subject 'CN=Bendemen BDM Private Update Signing' -CertStoreLocation Cert:\CurrentUser\My -KeyAlgorithm RSA -KeyLength 3072 -HashAlgorithm SHA256 -KeyExportPolicy NonExportable -NotAfter (Get-Date).AddYears(2)
Export-Certificate -Cert $c -FilePath .\BDM-Update-Publisher.cer | Out-Null
$h=[Security.Cryptography.SHA256]::Create()
[BitConverter]::ToString($h.ComputeHash($c.RawData)).Replace('-','') | Set-Content .\update-publisher.sha256 -Encoding ASCII
Write-Host "Certificate thumbprint: $($c.Thumbprint). Public certificate and pin exported. Private key stays in your certificate store."
