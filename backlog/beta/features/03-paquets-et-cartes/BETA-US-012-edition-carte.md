# BETA-US-012 — Modifier une carte sans perdre sa progression

- **Feature :** Paquets et cartes
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** BETA-US-011
- **Références :** [UI/UX beta, AC-5](../../../../specifications/08-beta-ui-ux.md)

## User Story

En tant qu’utilisateur, je veux corriger question, réponse et métadonnées afin de garder un contenu juste sans remettre mes révisions à zéro.

## Description

Réutiliser le formulaire et la validation introduits par BETA-US-011 ; cette réutilisation est le prérequis, pas la création préalable d’une carte par l’utilisateur.

## Critères d’acceptation

- [ ] Question, réponse, explication, langue et tags sont modifiables sur une carte importée ou créée.
- [ ] Enregistrer conserve identifiant, historique, niveau et prochaine échéance.
- [ ] Annuler ou saisir une carte invalide ne change pas les données persistées.
- [ ] L’échec de stockage est explicite ; le contenu original reste récupérable.
- [ ] Une édition pendant une révision ne crée pas de seconde sollicitation ni de résultat supplémentaire.
- [ ] Les modifications sont conservées après redémarrage.

## Checklist de réalisation et vérification

- [ ] Implémenter une mise à jour des champs éditables uniquement.
- [ ] Tester une carte avec historique et échéance future avant/après correction.
- [ ] Vérifier annulation, erreur et édition d’une carte utilisée par l’assistant.
