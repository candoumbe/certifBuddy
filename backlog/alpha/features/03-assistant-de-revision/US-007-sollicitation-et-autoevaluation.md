# US-007 — Répondre à une sollicitation et enregistrer son résultat

- **Feature :** Assistant de révision
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** US-002, US-006, US-008
- **Références :** [Assistant de révision](../../../specifications/02-assistant-revision.md), [Statistiques et données locales](../../../specifications/03-statistiques-et-donnees-locales.md)

## User Story

En tant qu’utilisateur, je veux voir une question, révéler sa réponse et m’autoévaluer ou passer afin d’enregistrer mon résultat sans le confondre avec une réponse incorrecte.

## Description

Afficher une seule carte à la fois. La réponse reste masquée jusqu’à « Révéler la réponse ». Les actions terminales sont « À revoir », « Difficile », « Correct », « Facile », « Passer » et la fermeture de la bulle (sans résultat). Chaque affichage effectif crée une sollicitation ; son résultat ne peut être enregistré qu’une fois. Une fermeture ou récupération après arrêt termine la sollicitation `no_result` sans modifier l’échéance.

## Critères d’acceptation

- [x] Une sollicitation affiche une question à la fois et ne révèle pas la réponse avant une action explicite.
- [x] La réponse peut être révélée, puis une des quatre autoévaluations peut être sélectionnée.
- [x] « Passer » est distinct d’une mauvaise réponse et ne modifie pas l’échéance de la carte.
- [x] La fermeture sans résultat est enregistrée comme `no_result` et ne modifie pas l’échéance.
- [x] Une sollicitation est finalisée au plus une fois, même après double clic ou rejeu de l’action.
- [x] L’événement d’affichage et son résultat sont persistés avec leur horodatage UTC.
- [x] La fermeture/récupération d’une sollicitation encore ouverte la finalise sans résultat au prochain démarrage.

## Checklist de réalisation et vérification

- [x] Implémenter l’affichage de la question et la révélation conditionnelle de la réponse.
- [x] Ajouter les actions d’autoévaluation, passage et fermeture.
- [x] Créer un événement à l’affichage effectif, pas au simple déclenchement du minuteur.
- [x] Rendre la finalisation idempotente par identifiant de sollicitation.
- [x] Inscrire résultat et état de carte dans la transaction définie par US-002/US-008.
- [x] Tester double clic, fermeture, reprise après arrêt et absence de modification en cas de passage.
