# BETA-US-007 — Sélectionner une série de cartes admissibles distinctes

- **Feature :** Séries de révision
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** BETA-US-005
- **Références :** [UI/UX beta, AC-10](../../../../specifications/08-beta-ui-ux.md), [Sélection alpha](../../../../specifications/02-assistant-revision.md)

## User Story

En tant qu’utilisateur, je veux réviser jusqu’à X questions différentes par série afin de travailler plusieurs cartes sans répétition immédiate.

## Critères d’acceptation

- [ ] La série conserve sa cible X initiale et ne présente jamais plus de X cartes.
- [ ] Chaque sélection recontrôle l’admissibilité et exclut les identifiants déjà présentés dans cette série.
- [ ] L’ordre reste échéance la plus ancienne, puis identifiant stable ordinal.
- [ ] Une carte passée ou redevenue admissible ne revient pas dans la même série.
- [ ] Avec X = 5 et seulement deux cartes admissibles, la série finit après deux cartes, sans attendre d’en réunir cinq.
- [ ] Aucun tableau ni préchargement de taille X n’est alloué ; les cartes sont sélectionnées au fil de la série.

## Checklist de réalisation et vérification

- [ ] Étendre le moteur métier sans dupliquer le calcul alpha des échéances.
- [ ] Tester X = 1, X = 3, grand X, épuisement, égalités et « Passer ».
- [ ] Tester une longue série où une carte déjà présentée redevient due.
