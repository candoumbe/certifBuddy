<#
.SYNOPSIS
    Régénère hors réseau le preset de démonstration du spike BETA-US-019 depuis sa recette Atelier.

.DESCRIPTION
    1. Sous WSL, dans un espace de noms réseau isolé (unshare -rn), rejoue la recette avec Atelier 0.2.0
       et exporte la spritesheet PNG RGBA + métadonnées.
    2. Sous Windows, normalise l'export en frames PNG RGBA + manifest.json.
    3. Avec -Verify, compare le résultat aux exports versionnés (pixels décodés et métadonnées)
       sans les modifier ; sinon, remplace les exports versionnés.

.EXAMPLE
    pwsh tools/avatar-assets/regenerate-spike.ps1 -Verify
#>
[CmdletBinding()]
param(
    [switch] $Verify,
    [string] $Distribution = 'Ubuntu'
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$recipe = 'tools/avatar-assets/atelier/owl-demo.recipe'
$preset = 'owl-demo'
$committed = Join-Path $repo "assets\avatar-spike\$preset"
$project = Join-Path $PSScriptRoot 'CertifBuddy.AvatarAssets'

$work = Join-Path ([IO.Path]::GetTempPath()) ("certifbuddy-avatar-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
try
{
    $toWsl = { param($path) (& wsl.exe -d $Distribution -- wslpath -a ($path -replace '\\', '/')).Trim() }
    $wslRepo = & $toWsl $repo
    $wslSheet = & $toWsl (Join-Path $work 'sheet')

    & wsl.exe -d $Distribution -- unshare -rn sh "$wslRepo/tools/avatar-assets/atelier/export-sheet.sh" "$wslRepo/$recipe" $wslSheet
    if ($LASTEXITCODE -ne 0)
    {
        throw "Export Atelier en échec (code $LASTEXITCODE)."
    }

    $target = if ($Verify)
    {
        Join-Path $work $preset
    }
    else
    {
        $committed
    }
    & dotnet run --project $project -- normalize (Join-Path $work 'sheet\sheet.json') $target --preset $preset --recipe $recipe
    if ($LASTEXITCODE -ne 0)
    {
        throw "Normalisation en échec (code $LASTEXITCODE)."
    }

    if ($Verify)
    {
        & dotnet run --no-build --project $project -- compare $committed $target
        if ($LASTEXITCODE -ne 0)
        {
            throw 'La régénération diffère des exports versionnés.'
        }
    }
}
finally
{
    Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
}
