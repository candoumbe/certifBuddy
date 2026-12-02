$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = Join-Path ([IO.Path]::GetTempPath()) "certifbuddy-version-tests-$([guid]::NewGuid().ToString('N'))"
$resolver = Join-Path $PSScriptRoot 'Resolve-ReleaseVersion.ps1'

function Assert-Version {
    param([string] $History, [string] $Release, [string] $Expected)
    $actual = @(& $resolver -ReleaseVersion $Release -HistoryDirectory $History 6>$null)[-1]
    if ($actual -ne $Expected) {
        throw "Expected $Expected, got $actual."
    }
}

function Assert-Fails {
    param([scriptblock] $Action, [string] $ExpectedMessage)
    try {
        & $Action
    }
    catch {
        if ($_.Exception.Message -like "*$ExpectedMessage*") { return }
        throw
    }
    throw "Expected an error containing '$ExpectedMessage'."
}

try {
    $fresh = Join-Path $root 'fresh'
    Assert-Version $fresh '1.2.0' '1.2.0.0'
    Assert-Version $fresh '1.2.0' '1.2.0.1'
    Assert-Version $fresh '1.2.1' '1.2.1.0'
    Assert-Version $fresh '1.2.0' '1.2.0.2'

    $legacy = Join-Path $root 'legacy'
    New-Item -ItemType Directory -Path $legacy -Force | Out-Null
    [IO.File]::WriteAllLines((Join-Path $legacy 'build-history.txt'), @('1.2.0', '1.2.1', '1.2.0.3'))
    Assert-Version $legacy '1.2.0' '1.2.0.4'
    Assert-Version $legacy '1.2.1' '1.2.1.0'

    $overflow = Join-Path $root 'overflow'
    New-Item -ItemType Directory -Path $overflow -Force | Out-Null
    [IO.File]::WriteAllLines((Join-Path $overflow 'build-history.txt'), @('1.2.0.65534'))
    Assert-Fails { & $resolver -ReleaseVersion '1.2.0' -HistoryDirectory $overflow 6>$null } 'Build number overflow'
    Assert-Fails { & $resolver -ReleaseVersion '1.2.65535' -HistoryDirectory $fresh 6>$null } 'components must be between'

    $invalid = Join-Path $root 'invalid'
    New-Item -ItemType Directory -Path $invalid -Force | Out-Null
    [IO.File]::WriteAllLines((Join-Path $invalid 'build-history.txt'), @('1.2.invalid'))
    Assert-Fails { & $resolver -ReleaseVersion '1.2.0' -HistoryDirectory $invalid 6>$null } 'invalid version'

    $staging = Join-Path $root 'skill'
    & (Join-Path $PSScriptRoot 'Prepare-SkillStaging.ps1') -Version '1.2.0.4' -OutputDirectory $staging
    if (-not ([IO.File]::ReadAllText((Join-Path $staging 'SKILL.md')).Contains('1.2.0.4'))) {
        throw 'The skill does not contain the four-component version.'
    }
    Assert-Fails {
        & (Join-Path $PSScriptRoot 'Deploy-InnoSetupRelease.ps1') `
            -Installer (Join-Path $root 'missing.exe') -PublicCertificate (Join-Path $root 'missing.cer') -Version '1.2.0.4' `
            -StorageAccount 'certifbuddy' -Container 'certifbuddy' -ExpectedPublisher 'test'
    } 'Installer not found'
    Write-Host 'Release version tests passed.'
}
finally {
    if (Test-Path -LiteralPath $root) {
        Remove-Item -LiteralPath $root -Recurse -Force
    }
}
