$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$installer = Join-Path $PSScriptRoot '..\installer\Install-CertifBuddyCertificate.ps1'
$certificatePath = Join-Path $PSScriptRoot '..\installer\CertifBuddySigningCertificate.cer'
$tempPath = Join-Path ([IO.Path]::GetTempPath()) "certifbuddy-certificate-$([guid]::NewGuid().ToString('N')).cer"
$certificate = [Security.Cryptography.X509Certificates.X509Certificate2]::new($certificatePath)
try {
    & $installer -CertificatePath $certificatePath -WhatIf

    $tampered = [byte[]]$certificate.RawData.Clone()
    $tampered[$tampered.Length - 1] = $tampered[$tampered.Length - 1] -bxor 1
    [IO.File]::WriteAllBytes($tempPath, $tampered)
    try {
        & $installer -CertificatePath $tempPath -WhatIf
        throw 'A modified certificate was accepted.'
    }
    catch {
        if ($_.Exception.Message -notlike '*does not match the approved certificate*') {
            throw
        }
    }
    Write-Host 'Certificate installation validation tests passed.'
}
finally {
    $certificate.Dispose()
    Remove-Item -LiteralPath $tempPath -Force -ErrorAction SilentlyContinue
}
