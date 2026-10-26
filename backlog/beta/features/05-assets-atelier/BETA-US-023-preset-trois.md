# BETA-US-023 — Produire le troisième preset complet par la voie qualifiée

- **Feature :** Assets avatar — Atelier ou repli local
- **Priorité :** 2 — Medium
- **État :** [x] Terminée — 2026-10-21
- **Dépendances :** BETA-US-020
- **Références :** [Avatar beta, AC-5 à AC-8](../../../../specifications/09-beta-avatar.md)

## User Story

En tant qu’utilisateur, je veux un troisième personnage distinct avec les mêmes capacités afin que le choix ne limite
pas les animations.

## Critères d’acceptation

- [x] Le troisième concept validé est livré sous un identifiant stable distinct.
- [x] Il dispose des sept familles d’animations prévues, sans état manquant.
- [x] Les exports respectent dimensions, transparence, durées, boucles et nommage partagés.
- [x] Les sources/recettes Atelier ou les grilles, palettes, poses et scripts locaux de la voie autorisée et qualifiée
  sont conservés avec les exports, la procédure de régénération et leur provenance/droits de distribution.
- [x] Une régénération hors réseau reproduit les pixels et métadonnées du contrat partagé ; le repli n’impose aucun
  éditeur ni réduction de qualité ou d’animation.
- [x] La prévisualisation est validée à la taille cible et ne mélange pas les autres presets.

## Checklist de réalisation et vérification

- [x] Produire les séquences du troisième concept, sans dépendre de la livraison des deux autres.
- [x] Contrôler l’inventaire complet et les métadonnées.
- [x] Vérifier chaque séquence puis faire valider la planche finale.

## Résultat — 2026-10-21

Troisième preset : **axolotl botaniste** (`preset-axolotl`), produit sans dépendre des deux autres ; branchies en
éventail qui ondulent, petite feuille, queue rythmant le déplacement.

| Contrôle                       | Résultat                                                                                                                                                                                                                                   |
|--------------------------------|--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| Source et voie qualifiée       | Kit de poses [preset-axolotl.kit.json](../../../../tools/avatar-assets/presets/preset-axolotl.kit.json) compilé en [recette Atelier](../../../../tools/avatar-assets/atelier/preset-axolotl.recipe), rejouée par Atelier 0.2.0 sous WSL2.  |
| Exports                        | [assets/avatars/preset-axolotl](../../../../assets/avatars/preset-axolotl/) : 8 animations (7 familles), 33 PNG RGBA 32 × 32 transparents, durées et boucles du storyboard, `presetId` = `preset-axolotl`. `verify --complete` sans écart. |
| Régénération hors réseau       | `regenerate-presets.ps1 -Verify` (`unshare -rn`) le 2026-10-21 : recette à jour, manifeste et pixels décodés identiques.                                                                                                                   |
| Inventaire, provenance, droits | [assets/avatars/README.md](../../../../assets/avatars/README.md) : dessin original du projet, distribution autorisée par le porteur (2026-10-21) ; Atelier (MIT) reste sur le poste d’auteur.                                              |
| Planche à taille cible         | [Planche 128 × 128 DIP](../../../../specifications/avatars/preset-axolotl-planche.png) validée par le porteur le 2026-10-21 ; rendu WPF pixel exact à 120 dpi (test `WpfRender_DeliveredPreset_IsPixelExactAtTargetScale`).                |
| Tests                          | `AvatarPresetAssetsTests` : storyboard et manifeste, recette = compilation du kit, pixels Atelier = composition du kit, palette propre, aucune frame partagée entre presets.                                                               |
