# BETA-US-021 — Produire le premier preset complet par la voie qualifiée

- **Feature :** Assets avatar — Atelier ou repli local
- **Priorité :** 2 — Medium
- **État :** [x] Terminée — 2026-10-21
- **Dépendances :** BETA-US-020
- **Références :** [Avatar beta, AC-5 à AC-8](../../../../specifications/09-beta-avatar.md)

## User Story

En tant qu’utilisateur, je veux disposer du premier personnage approuvé avec toutes ses animations afin de le choisir
comme compagnon.

## Critères d’acceptation

- [x] Le preset correspond au premier concept approuvé, sans imposer ici une identité artistique non décidée.
- [x] Les sept familles du storyboard sont exportées avec transparence, dimensions et temporisation conformes.
- [x] Les sources/recettes Atelier ou les grilles, palettes, poses et scripts locaux de la voie autorisée et qualifiée
  sont versionnés avec les exports, la procédure de régénération et leur provenance/droits de distribution.
- [x] Une régénération hors réseau reproduit les pixels et métadonnées du contrat partagé ; le repli n’impose aucun
  éditeur ni réduction de qualité ou d’animation.
- [x] L’inventaire associe chaque état à une ressource existante ; aucun état requis n’est remplacé silencieusement.
- [x] Une planche ou prévisualisation à la taille cible est validée avant intégration finale.

## Checklist de réalisation et vérification

- [x] Produire les états stables, puis les transitions et réactions selon le contrat approuvé.
- [x] Contrôler chaque export, son identifiant et sa durée.
- [x] Vérifier visuellement netteté, transparence et cohérence de toutes les séquences.

## Résultat — 2026-10-21

Premier preset : **chouette mentor** (`preset-owl`), conforme au premier concept approuvé en BETA-US-020 ; mortier et
pompon, grands yeux, ailes en cape.

| Contrôle                       | Résultat                                                                                                                                                                                                                       |
|--------------------------------|--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| Source et voie qualifiée       | Kit de poses [preset-owl.kit.json](../../../../tools/avatar-assets/presets/preset-owl.kit.json) compilé en [recette Atelier](../../../../tools/avatar-assets/atelier/preset-owl.recipe), rejouée par Atelier 0.2.0 sous WSL2.  |
| Exports                        | [assets/avatars/preset-owl](../../../../assets/avatars/preset-owl/) : 8 animations (7 familles), 33 PNG RGBA 32 × 32 transparents, durées et boucles du storyboard, `presetId` = `preset-owl`. `verify --complete` sans écart. |
| Régénération hors réseau       | `regenerate-presets.ps1 -Verify` (`unshare -rn`) le 2026-10-21 : recette à jour, manifeste et pixels décodés identiques.                                                                                                       |
| Inventaire, provenance, droits | [assets/avatars/README.md](../../../../assets/avatars/README.md) : dessin original du projet, distribution autorisée par le porteur (2026-10-21) ; Atelier (MIT) reste sur le poste d’auteur.                                  |
| Planche à taille cible         | [Planche 128 × 128 DIP](../../../../specifications/avatars/preset-owl-planche.png) validée par le porteur le 2026-10-21 ; rendu WPF pixel exact à 120 dpi (test `WpfRender_DeliveredPreset_IsPixelExactAtTargetScale`).        |
| Tests                          | `AvatarPresetAssetsTests` : storyboard et manifeste, recette = compilation du kit, pixels Atelier = composition du kit, palette propre, aucune frame partagée entre presets.                                                   |
