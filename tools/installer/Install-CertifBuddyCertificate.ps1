[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string] $CertificatePath
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$expectedHash = 'DDDA89C5F71C84870BB5535F4E6828E286B80A7ACAC530EDE61F12C1C88132B6'
$certificate = [Security.Cryptography.X509Certificates.X509Certificate2]::new($CertificatePath)
$sha256 = [Security.Cryptography.SHA256]::Create()
try {
    $hash = [BitConverter]::ToString($sha256.ComputeHash([byte[]]$certificate.RawData)).Replace('-', '')
    if ($hash -ne $expectedHash -or $certificate.HasPrivateKey) {
        throw 'The public certificate does not match the approved certificate.'
    }

    if ($PSCmdlet.ShouldProcess('CurrentUser\Root', 'Trust the Certif Buddy signing certificate')) {
        $store = [Security.Cryptography.X509Certificates.X509Store]::new('Root', 'CurrentUser')
        $store.Open([Security.Cryptography.X509Certificates.OpenFlags]::ReadWrite)
        try {
            $existing = @($store.Certificates | Where-Object Thumbprint -eq $certificate.Thumbprint)
            foreach ($trusted in $existing) {
                $trustedHash = [BitConverter]::ToString($sha256.ComputeHash([byte[]]$trusted.RawData)).Replace('-', '')
                if ($trustedHash -ne $expectedHash) {
                    throw 'An unexpected certificate has the approved thumbprint.'
                }
            }
            if ($existing.Count -eq 0) {
                $store.Add($certificate)
            }
            if (@($store.Certificates | Where-Object Thumbprint -eq $certificate.Thumbprint).Count -eq 0) {
                throw 'The certificate was not added to the current user trust store.'
            }
        }
        finally {
            $store.Close()
        }
    }
}
finally {
    $sha256.Dispose()
    $certificate.Dispose()
}
