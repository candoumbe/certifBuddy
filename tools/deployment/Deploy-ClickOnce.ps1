[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $PublishDirectory,
    [Parameter(Mandatory)][version] $ApplicationVersion,
    [Parameter(Mandatory)][ValidatePattern('^[a-z0-9]{3,24}$')][string] $StorageAccount,
    [Parameter(Mandatory)][ValidatePattern('^[a-z0-9][a-z0-9-]{1,61}[a-z0-9]$')][string] $Container,
    # Accepts a new signing certificate (publicKeyToken). Installed copies cannot auto-update and must be reinstalled.
    [switch] $AllowIdentityChange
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

function Read-Manifest {
    param([string] $Content)
    # Blob content may start with a UTF-8 BOM, which [xml] rejects.
    $xml = [xml]($Content.TrimStart([char]0xFEFF))
    $identity = $xml.SelectSingleNode("/*[local-name()='assembly']/*[local-name()='assemblyIdentity']")
    $deployment = $xml.SelectSingleNode("/*[local-name()='assembly']/*[local-name()='deployment']")
    if ($null -eq $identity -or $null -eq $deployment) { throw 'Invalid ClickOnce deployment manifest.' }
    return @{ Xml = $xml; Identity = $identity; Deployment = $deployment }
}

$manifestName = 'CertifBuddy.Desktop.application'
$baseUrl = "https://$StorageAccount.blob.core.windows.net/$Container/"
$manifestPath = Join-Path $PublishDirectory $manifestName
$setupPath = Join-Path $PublishDirectory 'setup.exe'
$payloadPath = Join-Path $PublishDirectory 'Application Files'
foreach ($path in @($manifestPath, $setupPath, $payloadPath)) {
    if (-not (Test-Path -LiteralPath $path)) { throw "Missing ClickOnce publication item: $path" }
}
$local = Read-Manifest (Get-Content -LiteralPath $manifestPath -Raw)
if ([version]$local.Identity.GetAttribute('version') -ne $ApplicationVersion) {
    throw 'The generated manifest does not match the requested version.'
}
$provider = $local.Deployment.SelectSingleNode("*[local-name()='deploymentProvider']")
if ($null -eq $provider -or $provider.GetAttribute('codebase') -cne "$baseUrl$manifestName") {
    throw 'The ClickOnce update URL does not match the deployment destination.'
}
if ($null -eq $local.Xml.SelectSingleNode("/*/*[local-name()='Signature']")) {
    throw 'The ClickOnce deployment manifest is not signed.'
}
$dependency = $local.Xml.SelectSingleNode("/*/*[local-name()='dependency']/*[local-name()='dependentAssembly']")
if ($null -eq $dependency) { throw 'The application manifest reference is missing.' }
$codebase = $dependency.GetAttribute('codebase').Replace('\', '/')
if ($codebase -notmatch '^Application Files/([^/]+)/[^/]+\.manifest$' -or $codebase.Contains('..')) {
    throw 'Unexpected ClickOnce application manifest path.'
}
$versionFolder = $Matches[1]
$versionPath = Join-Path $payloadPath $versionFolder
if (-not (Test-Path -LiteralPath (Join-Path $PublishDirectory $codebase.Replace('/', '\')))) {
    throw 'The referenced application manifest is missing from the publication.'
}

$temporaryManifest = Join-Path ([IO.Path]::GetTempPath()) "certifbuddy-$([guid]::NewGuid().ToString('N')).application"
try {
    # Refuse a stale release even if another run changes the manifest during upload.
    $etag = Invoke-Storage -Arguments @('show', '--name', $manifestName, '--query', 'properties.etag', '--output', 'tsv')
    if ([string]::IsNullOrWhiteSpace($etag)) { throw 'The current deployment ETag is missing.' }
    $null = Invoke-Storage -Arguments @('download', '--name', $manifestName, '--file', $temporaryManifest, '--if-match', $etag, '--output', 'none')
    $current = Read-Manifest (Get-Content -LiteralPath $temporaryManifest -Raw)
    foreach ($attribute in @('name', 'publicKeyToken', 'language', 'processorArchitecture')) {
        if ([string]::IsNullOrWhiteSpace($local.Identity.GetAttribute($attribute))) {
            throw "ClickOnce identity attribute is missing ($attribute)."
        }
        if ($local.Identity.GetAttribute($attribute) -cne $current.Identity.GetAttribute($attribute)) {
            if ($AllowIdentityChange -and $attribute -eq 'publicKeyToken') {
                Write-Warning 'The signing certificate changed: installed copies will not auto-update and must be reinstalled.'
                continue
            }
            throw "ClickOnce identity changed ($attribute). Use the existing signing certificate and application identity."
        }
    }
    if ($ApplicationVersion -le [version]$current.Identity.GetAttribute('version')) {
        throw 'The release version must be strictly higher than the deployed version.'
    }
    $prefix = "Application Files/$versionFolder/"
    $existing = Invoke-Storage -Arguments @('list', '--prefix', $prefix, '--num-results', '1', '--query', '[].name', '--output', 'tsv')
    # Avoid parentheses in --query: az.cmd is a batch file and mis-parses them.
    if (-not [string]::IsNullOrWhiteSpace((@($existing) -join ''))) { throw 'This version folder already exists. Publish a new, unused version.' }

    $null = & az storage blob upload-batch --account-name $StorageAccount --destination $Container `
        --destination-path "Application Files/$versionFolder" --source $versionPath `
        --auth-mode login --overwrite false --only-show-errors --output none
    if ($LASTEXITCODE -ne 0) { throw 'Application payload upload failed; the deployment manifest was not changed.' }

    $null = Invoke-Storage -Arguments @('upload', '--name', 'setup.exe', '--file', $setupPath, '--overwrite', 'true',
        '--content-type', 'application/octet-stream', '--content-cache-control', 'no-cache', '--output', 'none')
    $null = Invoke-Storage -Arguments @('upload', '--name', $manifestName, '--file', $manifestPath, '--overwrite', 'true',
        '--if-match', $etag, '--content-type', 'application/x-ms-application',
        '--content-cache-control', 'no-cache', '--output', 'none')

    # These requests deliberately omit credentials to test the users' public download path.
    $response = Invoke-WebRequest -Uri "$baseUrl$manifestName"
    $content = $response.Content
    if ($content -is [byte[]]) { $content = [Text.Encoding]::UTF8.GetString($content) }
    $published = Read-Manifest $content
    if ([version]$published.Identity.GetAttribute('version') -ne $ApplicationVersion) {
        throw 'The public endpoint does not serve the expected release version.'
    }
    $null = Invoke-WebRequest -Uri "${baseUrl}setup.exe" -Method Head
    $null = Invoke-WebRequest -Uri ([uri]::new([uri]$baseUrl, $codebase)) -Method Head
    Write-Host "ClickOnce $ApplicationVersion deployed and publicly accessible: ${baseUrl}setup.exe"
}
finally {
    if (Test-Path -LiteralPath $temporaryManifest) { Remove-Item -LiteralPath $temporaryManifest -Force }
}
