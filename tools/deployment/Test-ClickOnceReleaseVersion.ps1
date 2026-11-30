[CmdletBinding()]
param(
    [Parameter(Mandatory)][version] $ApplicationVersion,
    [Parameter(Mandatory)][ValidatePattern('^[a-z0-9]{3,24}$')][string] $StorageAccount,
    [Parameter(Mandatory)][ValidatePattern('^[a-z0-9][a-z0-9-]{1,61}[a-z0-9]$')][string] $Container
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Invoke-Storage {
    param([string[]] $Arguments)
    $result = & az storage blob @Arguments --account-name $StorageAccount --container-name $Container --auth-mode login --only-show-errors
    if ($LASTEXITCODE -ne 0) {
        throw "Azure Storage command failed: $($Arguments[0]) (exit $LASTEXITCODE)."
    }
    return $result
}

$manifestName = 'CertifBuddy.Desktop.application'
$temporaryManifest = Join-Path ([IO.Path]::GetTempPath()) "certifbuddy-version-check-$([guid]::NewGuid().ToString('N')).application"
try {
    $null = Invoke-Storage -Arguments @('download', '--name', $manifestName, '--file', $temporaryManifest, '--output', 'none')
    $content = (Get-Content -LiteralPath $temporaryManifest -Raw).TrimStart([char]0xFEFF)
    $xml = [xml]$content
    $identity = $xml.SelectSingleNode("/*[local-name()='assembly']/*[local-name()='assemblyIdentity']")
    if ($null -eq $identity) { throw 'The deployed ClickOnce manifest is invalid.' }

    $deployedVersion = [version]$identity.GetAttribute('version')
    if ($ApplicationVersion -le $deployedVersion) {
        throw "Release version $ApplicationVersion must be higher than deployed version $deployedVersion."
    }

    Write-Host "Release version $ApplicationVersion is higher than deployed version $deployedVersion."
}
finally {
    if (Test-Path -LiteralPath $temporaryManifest) { Remove-Item -LiteralPath $temporaryManifest -Force }
}
