# Presets avatar livrés — inventaire

Exports finaux de BETA-US-021, BETA-US-022 et BETA-US-023,
au [contrat commun v1.0.0](../../specifications/avatars/BETA-US-020-storyboard.md) : un dossier par preset,
`manifest.json` et 33 frames PNG RGBA 32 × 32 (huit animations, sept familles). Ils sont copiés à côté de l’application
(`Assets/Avatars/<preset>/`) et lus par le lecteur WPF (BETA-US-024) sans Atelier, script, WSL ni réseau. Ce README
n’est pas livré.

| Preset           | Concept approuvé   | Source éditable (kit de poses)                                                       | Recette Atelier compilée                                                         | Exports                            | Planche validée                                                    |
|------------------|--------------------|--------------------------------------------------------------------------------------|----------------------------------------------------------------------------------|------------------------------------|--------------------------------------------------------------------|
| `preset-owl`     | Chouette mentor    | [preset-owl.kit.json](../../tools/avatar-assets/presets/preset-owl.kit.json)         | [preset-owl.recipe](../../tools/avatar-assets/atelier/preset-owl.recipe)         | [preset-owl/](preset-owl/)         | [planche](../../specifications/avatars/preset-owl-planche.png)     |
| `preset-fox`     | Renard explorateur | [preset-fox.kit.json](../../tools/avatar-assets/presets/preset-fox.kit.json)         | [preset-fox.recipe](../../tools/avatar-assets/atelier/preset-fox.recipe)         | [preset-fox/](preset-fox/)         | [planche](../../specifications/avatars/preset-fox-planche.png)     |
| `preset-axolotl` | Axolotl botaniste  | [preset-axolotl.kit.json](../../tools/avatar-assets/presets/preset-axolotl.kit.json) | [preset-axolotl.recipe](../../tools/avatar-assets/atelier/preset-axolotl.recipe) | [preset-axolotl/](preset-axolotl/) | [planche](../../specifications/avatars/preset-axolotl-planche.png) |

## Provenance et droits

- Grilles, palettes et poses ont été dessinées pour Certif Buddy dans les kits ci-dessus ; aucune image tierce, aucun
  asset alpha et aucune génération distante. Chaque preset a sa palette propre (couleurs approuvées en BETA-US-020) et
  ses propres parties : aucune frame n’est partagée entre presets (vérifié par test).
- Voie qualifiée en BETA-US-019 : Atelier 0.2.0 (MIT) rejoue la recette sous WSL2 dans un espace réseau isolé ; Atelier
  reste sur le poste d’auteur et n’est ni redistribué ni lié.
- Le porteur a autorisé le 2026-10-21 la distribution avec l’application des assets créés pour le projet (BETA-US-020)
  et validé les trois planches à la taille cible le 2026-10-21.

## Régénération

```powershell
pwsh tools/avatar-assets/regenerate-presets.ps1 -Verify   # compare sans modifier
pwsh tools/avatar-assets/regenerate-presets.ps1           # réécrit recettes, exports et planches
```

Procédure
détaillée : [chaîne d’auteur des assets avatar](../../tools/avatar-assets/README.md#presets-livrés-beta-us-021022023).
