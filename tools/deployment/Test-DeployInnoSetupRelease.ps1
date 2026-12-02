$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = Join-Path ([IO.Path]::GetTempPath()) "certifbuddy-inno-tests-$([guid]::NewGuid().ToString('N'))"
$publicCertificate = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\installer\CertifBuddySigningCertificate.cer'))
$certificate = [Security.Cryptography.X509Certificates.X509Certificate2]::CreateFromPem(
    (Get-Content -LiteralPath $publicCertificate -Raw))
$deploy = Join-Path $PSScriptRoot 'Deploy-InnoSetupRelease.ps1'

function Get-AuthenticodeSignature {
    param([string] $LiteralPath)
    return [pscustomobject]@{
        Status = 'Valid'
        SignerCertificate = [pscustomobject]@{ Subject = 'CN=test'; RawData = $global:InnoTestState.Signer }
    }
}

function az {
    $arguments = @($args)
    $operation = $arguments[2]
    $index = [array]::IndexOf($arguments, '--name')
    $name = if ($index -ge 0) { $arguments[$index + 1] } else { '' }
    $global:LASTEXITCODE = 0
    switch ($operation) {
        'exists' { return 'false' }
        'list' { return }
        'upload' {
            $file = $arguments[[array]::IndexOf($arguments, '--file') + 1]
            $global:InnoTestState.Uploads.Add($name)
            $global:InnoTestState.Blobs[$name] = [IO.File]::ReadAllBytes($file)
        }
        'download' {
            $file = $arguments[[array]::IndexOf($arguments, '--file') + 1]
            [IO.File]::WriteAllBytes($file, $global:InnoTestState.Blobs[$name])
        }
        default { throw "Unexpected Azure operation: $operation" }
    }
}

function Invoke-WebRequest {
    param([string] $Uri, [string] $OutFile)
    $name = ([uri]$Uri).AbsolutePath.Substring('/certifbuddy/'.Length)
    $bytes = $global:InnoTestState.Blobs[$name]
    if ($global:InnoTestState.CorruptCertificate -and $name.EndsWith('.cer')) {
        $bytes = [byte[]](1, 2, 3)
    }
    [IO.File]::WriteAllBytes($OutFile, $bytes)
}

function Invoke-RestMethod {
    param([string] $Uri, [hashtable] $Headers)
    return [Text.Encoding]::UTF8.GetString($global:InnoTestState.Blobs['latest.json']) | ConvertFrom-Json
}

try {
    New-Item -ItemType Directory -Path $root | Out-Null
    $installer = Join-Path $root 'setup.exe'
    [IO.File]::WriteAllText($installer, 'test installer')
    foreach ($case in @('Success', 'WrongSigner', 'CorruptCertificate')) {
        $global:InnoTestState = @{
            Signer = if ($case -eq 'WrongSigner') { [byte[]](1, 2, 3) } else { $certificate.RawData }
            CorruptCertificate = $case -eq 'CorruptCertificate'
            Blobs = @{}
            Uploads = [Collections.Generic.List[string]]::new()
        }
        $failure = $null
        try {
            & $deploy -Installer $installer -PublicCertificate $publicCertificate -Version '1.2.0.4' `
                -StorageAccount 'certifbuddy' -Container 'certifbuddy' -ExpectedPublisher 'CN=test' -InitializeLatest
        }
        catch {
            $failure = $_
        }
        if ($case -eq 'Success') {
            $expected = 'releases/1.2.0.4/CertifBuddy-1.2.0.4-Setup.exe,releases/1.2.0.4/CertifBuddySigningCertificate.cer,latest.json'
            if ($failure -or ($global:InnoTestState.Uploads -join ',') -ne $expected) {
                throw "Unexpected publication result: $failure"
            }
        }
        elseif ($case -eq 'WrongSigner') {
            if (-not $failure -or $failure.ToString() -notlike '*signer does not match*' -or $global:InnoTestState.Uploads.Count -ne 0) {
                throw 'A mismatched certificate must stop publication before uploading.'
            }
        }
        elseif (-not $failure -or $failure.ToString() -notlike '*Public certificate download does not match*' -or
            $global:InnoTestState.Uploads.Contains('latest.json')) {
            throw 'A corrupt public certificate must prevent latest.json publication.'
        }
        Write-Host "PASS $case"
    }
}
finally {
    Remove-Variable -Name InnoTestState -Scope Global -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force }
}
