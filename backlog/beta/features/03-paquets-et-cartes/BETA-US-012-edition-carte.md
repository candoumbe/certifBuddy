# BETA-US-012 — Modifier une carte sans perdre sa progression

- **Feature :** Paquets et cartes
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** BETA-US-011
- **Références :** [UI/UX beta, AC-5](../../../../specifications/08-beta-ui-ux.md)

## User Story

En tant qu’utilisateur, je veux corriger question, réponse et métadonnées afin de garder un contenu juste sans remettre
mes révisions à zéro.

## Description

Réutiliser le formulaire et la validation introduits par BETA-US-011 ; cette réutilisation est le prérequis, pas la
création préalable d’une carte par l’utilisateur.

## Critères d’acceptation

- [x] Question, réponse, explication, langue et tags sont modifiables sur une carte importée ou créée.
- [x] Enregistrer conserve identifiant, historique, niveau et prochaine échéance.
- [x] Annuler ou saisir une carte invalide ne change pas les données persistées.
- [x] L’échec de stockage est explicite ; le contenu original reste récupérable.
- [x] Une édition pendant une révision ne crée pas de seconde sollicitation ni de résultat supplémentaire.
- [x] Les modifications sont conservées après redémarrage.

## Checklist de réalisation et vérification

- [x] Implémenter une mise à jour des champs éditables uniquement.
- [x] Tester une carte avec historique et échéance future avant/après correction.
- [x] Vérifier annulation, erreur et édition d’une carte utilisée par l’assistant.
