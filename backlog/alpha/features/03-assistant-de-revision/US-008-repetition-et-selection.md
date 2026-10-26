# US-008 — Calculer l’admissibilité et l’échéance des cartes

- **Feature :** Assistant de révision
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** US-002
-
**Références :** [Assistant de révision](../../../specifications/02-assistant-revision.md), [Décisions et questions](../../../specifications/06-decisions-et-questions.md)

## User Story

En tant qu’utilisateur, je veux que chaque autoévaluation fixe l’échéance de la carte selon la règle convenue afin que
les questions difficiles reviennent plus tôt et les questions maîtrisées plus tard.

## Description

Implémenter la règle déterministe de répétition par carte. Une nouvelle carte commence au niveau 0 et est admissible
immédiatement. « À revoir » remet le niveau à 0 et rend la carte admissible après 2 minutes ; « Difficile » garde le
niveau et fixe +8 minutes ; « Correct » avance d’un niveau ; « Facile » avance de deux niveaux. Les niveaux de 1 à 5 ont
respectivement les délais 1 h, 4 h, 1 j, 3 j et 7 j ; le niveau ne dépasse jamais 5. Le jour correspond à 24 heures.
Avant le moteur de sélection, confirmer le départage Q-6 : échéance la plus ancienne, puis identifiant stable.

## Critères d’acceptation

- [x] Une carte nouvellement importée a le niveau 0, une échéance égale à l’instant d’import et aucune date de révision
  antérieure.
- [x] « À revoir » produit le niveau 0 et une échéance exactement 2 minutes après la finalisation.
- [x] « Difficile » conserve le niveau et produit une échéance exactement 8 minutes après la finalisation.
- [x] « Correct » avance d’un niveau et « Facile » de deux, avec un plafond strict de niveau 5.
- [x] Aux niveaux 1 à 5, les échéances utilisent respectivement +1 h, +4 h, +24 h, +72 h et +168 h.
- [x] Une carte à échéance future n’est jamais sélectionnée ; une carte non vue ou arrivée à échéance est admissible.
- [x] Le porteur confirme explicitement le départage Q-6 avant intégration du moteur de sélection ; les égalités
  utilisent alors un ordre stable déterministe.
- [x] Les résultats indépendants sont testables avec un instant de référence contrôlé, sans attendre le temps réel.

## Checklist de réalisation et vérification

- [x] Confirmer et documenter la décision Q-6 avant de coder le départage.
- [x] Implémenter une fonction métier pure calculant niveau et échéance à partir du résultat et de l’instant.
- [x] Injecter un instant de référence pour rendre les tests déterministes.
- [x] Ajouter la sélection des cartes admissibles et l’ordre stable confirmé.
- [x] Tester toutes les évaluations, frontières de niveau, égalités, cartes futures et cartes nouvelles.
- [x] Persister le niveau avant/après et l’échéance dans l’événement et l’état de carte de manière atomique.
