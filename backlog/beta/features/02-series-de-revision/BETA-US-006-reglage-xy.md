# BETA-US-006 — Régler « X questions toutes les Y minutes »

- **Feature :** Séries de révision
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** BETA-US-004, BETA-US-005
- **Références :** [UI/UX beta, AC-3 et règles des séries](../../../../specifications/08-beta-ui-ux.md)

## User Story

En tant qu’utilisateur, je veux régler séparément quantité et intervalle sur l’accueil afin d’adapter la durée de mes
révisions.

## Critères d’acceptation

- [ ] Les champs montrent X et Y persistés ; l’aide précise que Y démarre après la fin de la série.
- [ ] X vaut au moins 1, sans maximum métier ; Y vaut au moins 1 minute, sans maximum métier.
- [ ] Vide, zéro, négatif, décimal ou texte non numérique sont refusés avec un message localisé, sans écraser le réglage
  valide.
- [ ] La saisie et l’affichage d’un grand X ne passent pas par un contrôle imposant un maximum caché.
- [ ] Modifier X pendant une série ne change que la cible de la suivante.
- [ ] L’échec de sauvegarde est visible et n’est pas présenté comme un succès.

## Checklist de réalisation et vérification

- [ ] Réutiliser la validation métier et les ressources d’interface partagées.
- [ ] Vérifier saisie clavier, messages FR/EN, grands entiers et persistance.
- [ ] Modifier X pendant une série de trois questions et contrôler les deux séries successives.
