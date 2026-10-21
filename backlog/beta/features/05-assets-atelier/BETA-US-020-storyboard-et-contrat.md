# BETA-US-020 — Valider trois concepts et le contrat des animations

- **Feature :** Assets avatar — Atelier ou repli local
- **Type :** Conception et validation
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** BETA-US-001, BETA-US-019
- **Références :** [Avatar beta, AC-7, AC-8 et AMB-3](../../../../specifications/09-beta-avatar.md)

## User Story

En tant qu’utilisateur, je veux trois avatars cohérents et des réactions compréhensibles afin de choisir un compagnon agréable.

## Critères d’acceptation

- [ ] Une planche distingue exactement trois concepts de presets, validés par le porteur.
- [ ] Chaque concept couvre repos, déplacement, apparition/disparition, demande, réflexion, célébration et sommeil/pause.
- [ ] Déclencheurs, priorités de transition, durée, boucle, nombre de frames et retour à l’état stable sont définis et validés.
- [ ] Taille logique, échelle, transparence, nommage et identifiants stables sont fixés selon la voie qualifiée en BETA-US-019 ; un succès Atelier n’est pas exigé si le repli est autorisé et qualifié.
- [ ] Le contrat commun est validé indépendamment du logiciel d’auteur : cible PNG RGBA transparents + manifeste JSON versionné (version du contrat, IDs preset/animation, dimensions, chemins/ordre des frames, durées positives en ms et boucle). Toute adaptation est reportée dans la spécification avant le lecteur et la production finale.
- [ ] Sources éditables, recettes/scripts et exports de la voie retenue ont un inventaire de provenance, de droits de distribution et une procédure de régénération ; un éditeur externe n’est pas imposé par le repli.
- [ ] « Passer » et « sans résultat » ne deviennent pas une autoévaluation ; les animations ne modifient pas le calendrier.
- [ ] Les décisions complètent la spécification avatar ; aucune production finale ne commence sur un storyboard non approuvé.

## Checklist de réalisation et vérification

- [ ] Préparer la planche et une matrice états/transitions pour les sept familles d’animations.
- [ ] Vérifier compatibilité avec les maquettes et le contrat de rendu démontré, quelle que soit la voie ; le repli conserve les trois concepts et les sept familles, sans placeholder.
- [ ] Faire valider concepts et déclencheurs, puis reporter les décisions dans les spécifications.
