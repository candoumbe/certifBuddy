# BETA-US-030 — Finaliser tous les parcours beta en français et en anglais

- **Feature :** Validation et livraison
- **Priorité :** 2 — Medium
- **État :** [ ] À faire
- **Dépendances :** BETA-US-006, BETA-US-009, BETA-US-011, BETA-US-012, BETA-US-013, BETA-US-016, BETA-US-017,
  BETA-US-018, BETA-US-026, BETA-US-027, BETA-US-028, BETA-US-029
-
**Références :** [UI/UX beta, AC-8](../../../../specifications/08-beta-ui-ux.md), [Avatar beta, C-4](../../../../specifications/09-beta-avatar.md)

## User Story

En tant qu’utilisateur francophone ou anglophone, je veux une interface entièrement traduite afin de comprendre chaque
action et chaque erreur.

## Description

Les textes sont localisés dès chaque US fonctionnelle ; cette US vérifie et termine la cohérence transversale, sans
reporter toute la traduction en fin de développement.

## Critères d’acceptation

- [ ] Navigation, réglage X/Y, formulaires, confirmations, filtres, graphes, invitation et indisponibilité sont
  disponibles en FR/EN.
- [ ] Messages d’erreur, validation et états vides utilisent les mêmes mécanismes de localisation.
- [ ] Les textes longs restent visibles, y compris valeurs X élevées et dates locales.
- [ ] Le choix de langue suit le comportement alpha ; les cartes importées ne sont jamais traduites.

## Checklist de réalisation et vérification

- [ ] Parcourir chaque vue et erreur attendue dans les deux langues.
- [ ] Corriger clés manquantes, textes codés en dur et troncatures.
- [ ] Vérifier persistance du choix de langue et conservation des contenus de cartes.
