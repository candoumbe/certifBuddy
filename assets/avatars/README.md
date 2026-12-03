# Presets avatar livrés — inventaire

Exports finaux de BETA-US-021, BETA-US-022, BETA-US-023 et des presets Esquie (ex-Soleil), Chat, Chien, Panda et Gibbon (ajoutés le
2026-10-28) et du preset Caméléon (ajouté le 2026-11-30), au [contrat commun v1.0.0](../../specifications/avatars/BETA-US-020-storyboard.md) : un dossier par preset,
`manifest.json` et 33 frames PNG RGBA 32 × 32 (huit animations, sept familles). Ils sont copiés à côté de l’application
(`Assets/Avatars/<preset>/`) et lus par le lecteur WPF (BETA-US-024) sans Atelier, script, WSL ni réseau. Ce README
n’est pas livré.

| Preset           | Concept approuvé   | Source éditable (kit de poses)                                                       | Recette Atelier compilée                                                         | Exports                            | Planche validée                                                    |
|------------------|--------------------|--------------------------------------------------------------------------------------|----------------------------------------------------------------------------------|------------------------------------|--------------------------------------------------------------------|
| `preset-owl`     | Chouette mentor    | [preset-owl.kit.json](../../tools/avatar-assets/presets/preset-owl.kit.json)         | [preset-owl.recipe](../../tools/avatar-assets/atelier/preset-owl.recipe)         | [preset-owl/](preset-owl/)         | [planche](../../specifications/avatars/preset-owl-planche.png)     |
| `preset-fox`     | Renard explorateur | [preset-fox.kit.json](../../tools/avatar-assets/presets/preset-fox.kit.json)         | [preset-fox.recipe](../../tools/avatar-assets/atelier/preset-fox.recipe)         | [preset-fox/](preset-fox/)         | [planche](../../specifications/avatars/preset-fox-planche.png)     |
| `preset-axolotl` | Axolotl botaniste  | [preset-axolotl.kit.json](../../tools/avatar-assets/presets/preset-axolotl.kit.json) | [preset-axolotl.recipe](../../tools/avatar-assets/atelier/preset-axolotl.recipe) | [preset-axolotl/](preset-axolotl/) | [planche](../../specifications/avatars/preset-axolotl-planche.png) |
| `preset-sun`     | Esquie             | [preset-sun.kit.json](../../tools/avatar-assets/presets/preset-sun.kit.json)         | [preset-sun.recipe](../../tools/avatar-assets/atelier/preset-sun.recipe)         | [preset-sun/](preset-sun/)         | [planche](../../specifications/avatars/preset-sun-planche.png)     |
| `preset-cat`     | Chat charbon       | [preset-cat.kit.json](../../tools/avatar-assets/presets/preset-cat.kit.json)         | [preset-cat.recipe](../../tools/avatar-assets/atelier/preset-cat.recipe)         | [preset-cat/](preset-cat/)         | [planche](../../specifications/avatars/preset-cat-planche.png)     |
| `preset-dog`     | Chiot brun         | [preset-dog.kit.json](../../tools/avatar-assets/presets/preset-dog.kit.json)         | [preset-dog.recipe](../../tools/avatar-assets/atelier/preset-dog.recipe)         | [preset-dog/](preset-dog/)         | [planche](../../specifications/avatars/preset-dog-planche.png)     |
| `preset-panda`   | Panda              | [preset-panda.kit.json](../../tools/avatar-assets/presets/preset-panda.kit.json)     | [preset-panda.recipe](../../tools/avatar-assets/atelier/preset-panda.recipe)     | [preset-panda/](preset-panda/)     | [planche](../../specifications/avatars/preset-panda-planche.png)   |
| `preset-gibbon`  | Gibbon             | [preset-gibbon.kit.json](../../tools/avatar-assets/presets/preset-gibbon.kit.json)   | [preset-gibbon.recipe](../../tools/avatar-assets/atelier/preset-gibbon.recipe)   | [preset-gibbon/](preset-gibbon/)   | [planche](../../specifications/avatars/preset-gibbon-planche.png)  |
| `preset-chameleon` | Caméléon           | [preset-chameleon.kit.json](../../tools/avatar-assets/presets/preset-chameleon.kit.json)   | [preset-chameleon.recipe](../../tools/avatar-assets/atelier/preset-chameleon.recipe)   | [preset-chameleon/](preset-chameleon/)   | [planche](../../specifications/avatars/preset-chameleon-planche.png)  |

## Provenance et droits

- Grilles, palettes et poses ont été dessinées pour Certif Buddy dans les kits ci-dessus ; aucune image tierce, aucun
  asset alpha et aucune génération distante. Chaque preset a sa palette propre (couleurs approuvées en BETA-US-020) et
  ses propres parties : aucune frame n’est partagée entre presets (vérifié par test).
- Voie qualifiée en BETA-US-019 : Atelier 0.2.0 (MIT) rejoue la recette sous WSL2 dans un espace réseau isolé ; Atelier
  reste sur le poste d’auteur et n’est ni redistribué ni lié.
- Le porteur a autorisé le 2026-10-21 la distribution avec l’application des assets créés pour le projet (BETA-US-020)
  et validé les trois planches à la taille cible le 2026-10-21.
- `preset-sun` reprend pixel pour pixel l’image `soleil_32x32_v6.png` fournie par le porteur le 2026-10-28 (fond
  `#2b2b2b` rendu transparent) ; pétales, bulles « Weee »/« Wooo » et poses ont été ajoutés dans son kit.
- `preset-cat`, `preset-dog`, `preset-panda` et `preset-gibbon` ont été dessinés pour Certif Buddy le 2026-10-28 dans
  leurs kits, à la demande du porteur (aucune image tierce).
- Le porteur a fait redessiner `preset-fox` le 2026-11-27 sur le gabarit du chat, du chien, du panda et du gibbon,
  sans écharpe ni accessoire. Le preset garde ses trois couleurs approuvées (rouille, miel, ivoire).
- Le porteur a fait ajouter `preset-chameleon` le 2026-11-30 : un jeune caméléon vert qui grimpe sur une branche à 70°.
  Ses couleurs suivent la règle 60-30-10 : vert `#66ba4f`, écorce `#9c6b45` et accent vert foncé `#2c7a35`.
  Il est le seul preset de profil pour le sommeil ; sa branche reste fixe dans toutes les frames.
- Le porteur a fait redessiner `preset-cat` le 2026-12-02 : un chat gris charbon assis de trois-quarts, tête de face,
  yeux noirs sur blanc, sans accessoire. Ses couleurs suivent la règle 60-30-10 : pelage `#6b6d78`, blanc `#f5f2ec`
  et nez rose `#f2a0b0`. Ses pieds touchent la ligne de sol y = 29, comme les autres presets.

## Régénération

```powershell
pwsh tools/avatar-assets/regenerate-presets.ps1 -Verify   # compare sans modifier
pwsh tools/avatar-assets/regenerate-presets.ps1           # réécrit recettes, exports et planches
```

Procédure
détaillée : [chaîne d’auteur des assets avatar](../../tools/avatar-assets/README.md#presets-livrés-beta-us-021022023).
