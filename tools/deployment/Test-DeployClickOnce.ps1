[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$deployScript = Join-Path $PSScriptRoot 'Deploy-ClickOnce.ps1'
$versionCheckScript = Join-Path $PSScriptRoot 'Test-ClickOnceReleaseVersion.ps1'
$testRoot = Join-Path ([IO.Path]::GetTempPath()) "certifbuddy-deploy-tests-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $testRoot | Out-Null

function New-TestManifest {
    param([string] $Version = '1.0.0.5', [string] $Token = 'existing-key')
    return @"
<assembly xmlns="urn:schemas-microsoft-com:asm.v1">
  <assemblyIdentity name="CertifBuddy.Desktop.application" version="$Version" publicKeyToken="$Token" language="neutral" processorArchitecture="msil" />
  <deployment><deploymentProvider codebase="https://certifbuddy.blob.core.windows.net/certifbuddy/CertifBuddy.Desktop.application" /></deployment>
  <dependency><dependentAssembly codebase="Application Files\CertifBuddy.Desktop_1_0_0_5\CertifBuddy.Desktop.dll.manifest" /></dependency>
  <Signature xmlns="http://www.w3.org/2000/09/xmldsig#" />
</assembly>
"@
}

function Assert-True {
    param([bool] $Condition, [string] $Message)
    if (-not $Condition) { throw $Message }
}

# Shadow external commands only in this test process: no network or Azure writes.
function az {
    $arguments = @($args)
    $operation = $arguments[2]
    $nameIndex = [array]::IndexOf($arguments, '--name')
    $name = if ($nameIndex -ge 0) { $arguments[$nameIndex + 1] } else { '' }
    $key = if ($name) { "${operation}:$name" } else { $operation }
    $global:ClickOnceTestState.Calls.Add(@{ Key = $key; Arguments = $arguments })
    $global:LASTEXITCODE = 0
    if ($global:ClickOnceTestState.FailAt -eq $key) {
        $global:LASTEXITCODE = 1
        return
    }
    switch ($operation) {
        'show' { return '"original-etag"' }
        'download' {
            $file = $arguments[[array]::IndexOf($arguments, '--file') + 1]
            Set-Content -LiteralPath $file -Value $global:ClickOnceTestState.RemoteManifest
        }
        'list' { if ($global:ClickOnceTestState.ExistingFolder -gt 0) { return 'Application Files/CertifBuddy.Desktop_1_0_0_5/file.dll.deploy' } }
    }
}

function Invoke-WebRequest {
    param($Uri, $Method = 'Get')
    $global:ClickOnceTestState.Requests.Add([string]$Uri)
    return @{ Content = $global:ClickOnceTestState.PublicManifest }
}

$cases = @(
    @{ Name = 'UploadsPayloadBeforeManifest'; Success = $true },
    @{ Name = 'AcceptsBinaryHttpContent'; Success = $true; BinaryContent = $true },
    @{ Name = 'RejectsSameVersion'; RemoteVersion = '1.0.0.5'; Error = 'strictly higher'; Writes = 0 },
    @{ Name = 'RejectsDowngrade'; RemoteVersion = '1.0.0.6'; Error = 'strictly higher'; Writes = 0 },
    @{ Name = 'RejectsDifferentCertificate'; RemoteToken = 'different-key'; Error = 'identity changed'; Writes = 0 },
    @{ Name = 'AcceptsNewCertificateWhenAllowed'; RemoteToken = 'different-key'; AllowIdentityChange = $true; Success = $true },
    @{ Name = 'RejectsReusedPayloadFolder'; ExistingFolder = 1; Error = 'already exists'; Writes = 0 },
    @{ Name = 'RejectsMissingSetup'; MissingSetup = $true; Error = 'Missing ClickOnce'; Writes = 0 },
    @{ Name = 'RejectsWrongManifestVersion'; LocalVersion = '1.0.0.4'; Error = 'requested version'; Writes = 0 },
    @{ Name = 'RejectsWrongUpdateUrl'; WrongUrl = $true; Error = 'update URL'; Writes = 0 },
    @{ Name = 'RejectsUnsignedManifest'; Unsigned = $true; Error = 'not signed'; Writes = 0 },
    @{ Name = 'RejectsMissingApplicationManifest'; MissingApplicationManifest = $true; Error = 'referenced application manifest'; Writes = 0 },
    @{ Name = 'StopsOnAzureReadFailure'; FailAt = 'show:CertifBuddy.Desktop.application'; Error = 'Azure Storage command failed'; Writes = 0 },
    @{ Name = 'StopsOnPayloadFailure'; FailAt = 'upload-batch'; Error = 'payload upload failed'; Writes = 1 },
    @{ Name = 'StopsOnSetupFailure'; FailAt = 'upload:setup.exe'; Error = 'Azure Storage command failed'; Writes = 2 },
    @{ Name = 'RejectsConcurrentManifestChange'; FailAt = 'upload:CertifBuddy.Desktop.application'; Error = 'Azure Storage command failed'; Writes = 3 },
    @{ Name = 'DetectsStalePublicManifest'; PublicVersion = '1.0.0.4'; Error = 'public endpoint'; Writes = 3 }
)

$versionCases = @(
    @{ Name = 'AcceptsHigherVersion'; DeployedVersion = '1.0.0.4'; Success = $true },
    @{ Name = 'RejectsSameVersionBeforeBuild'; DeployedVersion = '1.0.0.5'; Error = 'must be higher' },
    @{ Name = 'RejectsDowngradeBeforeBuild'; DeployedVersion = '1.0.0.6'; Error = 'must be higher' },
    @{ Name = 'StopsOnVersionCheckReadFailure'; DeployedVersion = '1.0.0.4'; FailAt = 'download:CertifBuddy.Desktop.application'; Error = 'Azure Storage command failed' }
)

try {
    foreach ($case in $versionCases) {
        $global:ClickOnceTestState = @{
            Calls = [Collections.Generic.List[object]]::new()
            Requests = [Collections.Generic.List[string]]::new()
            RemoteManifest = New-TestManifest -Version $case.DeployedVersion
            PublicManifest = ''
            ExistingFolder = 0
            FailAt = $case['FailAt']
        }
        $failure = $null
        try {
            & $versionCheckScript -ApplicationVersion '1.0.0.5' -StorageAccount 'certifbuddy' -Container 'certifbuddy'
        }
        catch {
            $failure = $_
        }

        if ($case['Success']) {
            Assert-True ($null -eq $failure) "$($case.Name): unexpected failure: $failure"
        }
        else {
            Assert-True ($null -ne $failure -and $failure.ToString() -like "*$($case['Error'])*") "$($case.Name): expected '$($case['Error'])', received '$failure'."
        }
        Assert-True ($global:ClickOnceTestState.Calls.Count -eq 1) "$($case.Name): expected only one read-only Azure call."
        Assert-True ($global:ClickOnceTestState.Calls[0].Key -eq 'download:CertifBuddy.Desktop.application') "$($case.Name): unexpected Azure command."
        Assert-True (@($global:ClickOnceTestState.Calls | Where-Object { $_.Key -like 'upload*' }).Count -eq 0) "$($case.Name): the version check must not write to Azure."
        Write-Host "PASS $($case.Name)"
    }

    foreach ($case in $cases) {
        $directory = Join-Path $testRoot $case.Name
        $payload = Join-Path $directory 'Application Files\CertifBuddy.Desktop_1_0_0_5'
        New-Item -ItemType Directory -Path $payload -Force | Out-Null
        Set-Content -LiteralPath (Join-Path $payload 'CertifBuddy.Desktop.dll.manifest') -Value '<assembly />'
        if (-not $case['MissingSetup']) { Set-Content -LiteralPath (Join-Path $directory 'setup.exe') -Value 'test fixture' }
        $localVersion = if ($case['LocalVersion']) { $case['LocalVersion'] } else { '1.0.0.5' }
        $remoteVersion = if ($case['RemoteVersion']) { $case['RemoteVersion'] } else { '1.0.0.4' }
        $remoteToken = if ($case['RemoteToken']) { $case['RemoteToken'] } else { 'existing-key' }
        $publicVersion = if ($case['PublicVersion']) { $case['PublicVersion'] } else { '1.0.0.5' }
        $localManifest = New-TestManifest -Version $localVersion
        if ($case['WrongUrl']) { $localManifest = $localManifest.Replace('https://certifbuddy.', 'https://otheraccount.') }
        if ($case['Unsigned']) { $localManifest = $localManifest.Replace('<Signature xmlns="http://www.w3.org/2000/09/xmldsig#" />', '') }
        if ($case['MissingApplicationManifest']) {
            Remove-Item -LiteralPath (Join-Path $payload 'CertifBuddy.Desktop.dll.manifest')
        }
        Set-Content -LiteralPath (Join-Path $directory 'CertifBuddy.Desktop.application') -Value $localManifest
        $global:ClickOnceTestState = @{
            Calls = [Collections.Generic.List[object]]::new()
            Requests = [Collections.Generic.List[string]]::new()
            RemoteManifest = New-TestManifest -Version $remoteVersion -Token $remoteToken
            PublicManifest = New-TestManifest -Version $publicVersion
            ExistingFolder = [int]$case['ExistingFolder']
            FailAt = $case['FailAt']
        }
        if ($case['BinaryContent']) {
            $global:ClickOnceTestState.PublicManifest = [byte[]]([Text.Encoding]::UTF8.GetPreamble() +
                [Text.Encoding]::UTF8.GetBytes($global:ClickOnceTestState.PublicManifest))
        }
        $failure = $null
        try {
            $deployArguments = @{
                PublishDirectory = $directory; ApplicationVersion = '1.0.0.5'
                StorageAccount = 'certifbuddy'; Container = 'certifbuddy'
                AllowIdentityChange = [bool]$case['AllowIdentityChange']
            }
            & $deployScript @deployArguments 3>$null
        }
        catch {
            $failure = $_
        }
        $writes = @($global:ClickOnceTestState.Calls | Where-Object { $_.Key -like 'upload*' })
        if ($case['Success']) {
            Assert-True ($null -eq $failure) "$($case.Name): unexpected failure: $failure"
            Assert-True (($writes.Key -join ',') -eq 'upload-batch,upload:setup.exe,upload:CertifBuddy.Desktop.application') 'Incorrect upload order.'
            $commit = $writes[-1].Arguments
            Assert-True ($commit[[array]::IndexOf($commit, '--if-match') + 1] -eq '"original-etag"') 'ETag concurrency guard missing.'
            Assert-True ($commit -contains 'no-cache') 'Deployment manifest caching must be disabled.'
            Assert-True ($writes[0].Arguments[[array]::IndexOf($writes[0].Arguments, '--overwrite') + 1] -eq 'false') 'Versioned payload must not be overwritten.'
            Assert-True ($global:ClickOnceTestState.Requests.Count -eq 3) 'Public manifest, setup and application manifest must be checked.'
        }
        else {
            Assert-True ($null -ne $failure -and $failure.ToString() -like "*$($case.Error)*") "$($case.Name): expected '$($case.Error)', received '$failure'."
            Assert-True ($writes.Count -eq $case.Writes) "$($case.Name): unexpected writes after failure."
            if ($case.Name -ne 'DetectsStalePublicManifest') {
                Assert-True ($global:ClickOnceTestState.Requests.Count -eq 0) 'Public checks must not run after an Azure failure.'
            }
        }
        Write-Host "PASS $($case.Name)"
    }
    Write-Host "Passed: $($cases.Count + $versionCases.Count), Failed: 0"
}
finally {
    Remove-Variable -Name ClickOnceTestState -Scope Global -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $testRoot -Recurse -Force
}
