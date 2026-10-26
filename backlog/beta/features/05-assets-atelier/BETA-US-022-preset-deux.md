# BETA-US-022 — Produire le deuxième preset complet par la voie qualifiée

- **Feature :** Assets avatar — Atelier ou repli local
- **Priorité :** 2 — Medium
- **État :** [x] Terminée — 2026-10-21
- **Dépendances :** BETA-US-020
- **Références :** [Avatar beta, AC-5 à AC-8](../../../../specifications/09-beta-avatar.md)

## User Story

En tant qu’utilisateur, je veux un deuxième personnage distinct afin de choisir un compagnon qui me correspond.

## Critères d’acceptation

- [x] Le preset respecte le deuxième concept validé et possède un identifiant propre.
- [x] Les sept familles d’animations sont livrées avec les dimensions, durées et boucles du contrat.
- [x] Les sources/recettes Atelier ou les grilles, palettes, poses et scripts locaux de la voie autorisée et qualifiée
  sont conservés avec les exports, la procédure de régénération et leur provenance/droits de distribution.
- [x] Une régénération hors réseau reproduit les pixels et métadonnées du contrat partagé ; le repli n’impose aucun
  éditeur ni réduction de qualité ou d’animation.
- [x] L’inventaire ne référence aucune animation du premier preset par erreur.
- [x] La prévisualisation de toutes les séquences est validée à la taille d’utilisation.

## Checklist de réalisation et vérification

- [x] Produire indépendamment du premier preset en utilisant le contrat partagé.
- [x] Contrôler présence, transparence et métadonnées de chaque séquence.
- [x] Comparer le résultat au concept approuvé, sans réduire les animations pour cette variante.

## Résultat — 2026-10-21

Deuxième preset : **renard explorateur** (`preset-fox`), produit indépendamment du premier (aucune partie ni couleur
commune) ; oreilles hautes, museau clair, queue-flèche portant les accents de déplacement et de célébration.

| Contrôle                       | Résultat                                                                                                                                                                                                                       |
|--------------------------------|--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| Source et voie qualifiée       | Kit de poses [preset-fox.kit.json](../../../../tools/avatar-assets/presets/preset-fox.kit.json) compilé en [recette Atelier](../../../../tools/avatar-assets/atelier/preset-fox.recipe), rejouée par Atelier 0.2.0 sous WSL2.  |
| Exports                        | [assets/avatars/preset-fox](../../../../assets/avatars/preset-fox/) : 8 animations (7 familles), 33 PNG RGBA 32 × 32 transparents, durées et boucles du storyboard, `presetId` = `preset-fox`. `verify --complete` sans écart. |
| Régénération hors réseau       | `regenerate-presets.ps1 -Verify` (`unshare -rn`) le 2026-10-21 : recette à jour, manifeste et pixels décodés identiques.                                                                                                       |
| Inventaire, provenance, droits | [assets/avatars/README.md](../../../../assets/avatars/README.md) : dessin original du projet, distribution autorisée par le porteur (2026-10-21) ; Atelier (MIT) reste sur le poste d’auteur.                                  |
| Planche à taille cible         | [Planche 128 × 128 DIP](../../../../specifications/avatars/preset-fox-planche.png) validée par le porteur le 2026-10-21 ; rendu WPF pixel exact à 120 dpi (test `WpfRender_DeliveredPreset_IsPixelExactAtTargetScale`).        |
| Tests                          | `AvatarPresetAssetsTests` : storyboard et manifeste, recette = compilation du kit, pixels Atelier = composition du kit, palette propre, aucune frame partagée entre presets.                                                   |
