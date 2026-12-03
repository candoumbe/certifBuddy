<#
.SYNOPSIS
    Régénère hors réseau les presets avatar (BETA-US-021/022/023, soleil, chat, chien, panda, gibbon et caméléon) depuis leurs sources versionnées.

.DESCRIPTION
    Pour chaque preset :
    1. Compile le kit de poses (tools/avatar-assets/presets/<preset>.kit.json) en recette Atelier
       (tools/avatar-assets/atelier/<preset>.recipe). Avec -Verify, contrôle seulement que la recette versionnée
       est à jour.
    2. Sous WSL, dans un espace de noms réseau isolé (unshare -rn), rejoue la recette avec Atelier 0.2.0 et
       exporte la spritesheet PNG RGBA + métadonnées.
    3. Sous Windows, normalise l'export en frames PNG RGBA + manifest.json en imposant le storyboard approuvé
       (huit animations, ordre, frames, durées et boucles).
    4. Avec -Verify, compare le résultat aux exports versionnés (assets/avatars/<preset>) sans les modifier ;
       sinon, remplace les exports et la planche de validation (specifications/avatars/<preset>-planche.png).

.EXAMPLE
    pwsh tools/avatar-assets/regenerate-presets.ps1 -Verify
.EXAMPLE
    pwsh tools/avatar-assets/regenerate-presets.ps1 -Preset preset-fox
#>
[CmdletBinding()]
param(
    [switch] $Verify,
    [ValidateSet('preset-owl', 'preset-fox', 'preset-axolotl', 'preset-sun', 'preset-cat', 'preset-dog', 'preset-panda', 'preset-gibbon', 'preset-chameleon')]
    [string[]] $Preset = @('preset-owl', 'preset-fox', 'preset-axolotl', 'preset-sun', 'preset-cat', 'preset-dog', 'preset-panda', 'preset-gibbon', 'preset-chameleon'),
    [string] $Distribution = 'Ubuntu'
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$project = Join-Path $PSScriptRoot 'CertifBuddy.AvatarAssets'

& dotnet build $project --nologo -v quiet
if ($LASTEXITCODE -ne 0)
{
    throw "Compilation de l'outil d'auteur en échec (code $LASTEXITCODE)."
}

function Invoke-Tool
{
    & dotnet run --no-build --project $project -- @args
    if ($LASTEXITCODE -ne 0)
    {
        throw "CertifBuddy.AvatarAssets $( $args[0] ) en échec (code $LASTEXITCODE)."
    }
}

$work = Join-Path ([IO.Path]::GetTempPath()) ("certifbuddy-presets-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
try
{
    $toWsl = { param($path) (& wsl.exe -d $Distribution -- wslpath -a ($path -replace '\\', '/')).Trim() }
    $wslRepo = & $toWsl $repo

    foreach ($id in $Preset)
    {
        Write-Host "== $id"
        $kit = Join-Path $repo "tools\avatar-assets\presets\$id.kit.json"
        $recipe = "tools/avatar-assets/atelier/$id.recipe"
        $committed = Join-Path $repo "assets\avatars\$id"

        if ($Verify)
        {
            Invoke-Tool compile $kit (Join-Path $repo $recipe) --check
        }
        else
        {
            Invoke-Tool compile $kit (Join-Path $repo $recipe)
        }

        $sheet = Join-Path $work "$id-sheet"
        $wslSheet = & $toWsl $sheet
        & wsl.exe -d $Distribution -- unshare -rn sh "$wslRepo/tools/avatar-assets/atelier/export-sheet.sh" "$wslRepo/$recipe" $wslSheet
        if ($LASTEXITCODE -ne 0)
        {
            throw "Export Atelier de $id en échec (code $LASTEXITCODE)."
        }

        $target = if ($Verify)
        {
            Join-Path $work $id
        }
        else
        {
            $committed
        }
        Invoke-Tool normalize (Join-Path $sheet 'sheet.json') $target --preset $id --recipe $recipe --kit $kit --complete

        if ($Verify)
        {
            Invoke-Tool compare $committed $target
            Invoke-Tool verify $committed --complete
        }
        else
        {
            Invoke-Tool planche $committed (Join-Path $repo "specifications\avatars\$id-planche.png") --scale 4
        }
    }
}
finally
{
    Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
}
