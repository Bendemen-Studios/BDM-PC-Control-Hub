[CmdletBinding()]
param([Parameter(Mandatory)][string]$SignTool)
$ErrorActionPreference = 'Stop'
if ((Get-AuthenticodeSignature -FilePath $SignTool).Status -ne 'Valid') { throw 'SignTool signature is not valid.' }
function Test-Candidate($cert) {
    $id = [guid]::NewGuid().ToString('N')
    $temp = Join-Path ([IO.Path]::GetTempPath()) ('BDM-sign-' + $id + '.dll')
    try {
        # A fresh unsigned PE avoids selecting the original Microsoft signature
        # or catalog signature of a copied Windows system executable.
        Add-Type -TypeDefinition "public sealed class BdmSignProbe$id {}" -OutputAssembly $temp -OutputType Library -ErrorAction Stop
        $old = $ErrorActionPreference
        try {
            $ErrorActionPreference = 'Continue'
            $output = & $SignTool sign /s My /sha1 $cert.Thumbprint /fd SHA256 /ph $temp 2>&1
            $code = $LASTEXITCODE
        } finally { $ErrorActionPreference = $old }
        foreach ($line in $output) { Write-Host $line }
        Write-Host "Signing preflight exit code: $code"
        if ($code -ne 0) { return $false }
        $signature = Get-AuthenticodeSignature -FilePath $temp
        Write-Host "Probe signature status: $($signature.Status); signer: $($signature.SignerCertificate.Thumbprint)"
        if (!$signature.SignerCertificate -or $signature.SignerCertificate.Thumbprint -ne $cert.Thumbprint -or $signature.Status -in @('HashMismatch','NotSigned','NotSupportedFileFormat','Incompatible')) {
            throw 'SignTool succeeded but probe signature verification was inconsistent. No new certificate will be created.'
        }
        # Local self-signed certificates need not be trusted on the build host.
        # The VM installer independently verifies the trusted package.
        return $true
    } finally { Remove-Item -LiteralPath $temp -Force -ErrorAction SilentlyContinue }
}
$now = Get-Date
$candidates = @(Get-ChildItem Cert:\CurrentUser\My | Where-Object {
    $_.Subject -eq 'CN=WDKTestCert Bendemen BDM Audio Driver Test' -and $_.Subject -eq $_.Issuer -and $_.HasPrivateKey -and $_.NotBefore -le $now -and $_.NotAfter -gt $now.AddDays(1) -and @($_.EnhancedKeyUsageList | Where-Object { $_.ObjectId -eq '1.3.6.1.5.5.7.3.3' }).Count -gt 0
} | Sort-Object @{Expression={$_.NotAfter};Descending=$true})
foreach ($cert in $candidates) { if (Test-Candidate $cert) { Write-Host "Using test certificate $($cert.Thumbprint)"; return $cert } }
Write-Host 'No usable local test certificate; creating a dedicated non-exportable signing key.'
$cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject 'CN=WDKTestCert Bendemen BDM Audio Driver Test' -CertStoreLocation Cert:\CurrentUser\My -KeyAlgorithm RSA -KeyLength 2048 -HashAlgorithm SHA256 -KeyExportPolicy NonExportable -Provider 'Microsoft Enhanced RSA and AES Cryptographic Provider' -NotAfter $now.AddYears(2)
if (!(Test-Candidate $cert)) { throw 'New test certificate failed signing preflight. No driver build attempted.' }
return $cert
