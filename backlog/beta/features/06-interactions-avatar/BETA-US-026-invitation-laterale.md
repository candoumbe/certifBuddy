# BETA-US-026 — Revenir par une invitation latérale pour la série due

- **Feature :** Interactions avatar
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** BETA-US-025, BETA-US-009
- **Références :** [Avatar beta, AC-1 et AC-2](../../../../specifications/09-beta-avatar.md)

## User Story

En tant qu’utilisateur ayant masqué l’avatar, je veux une invitation au bord de l’écran quand une série est due afin de
reprendre volontairement.

## Critères d’acceptation

- [x] Au créneau planifié avec carte admissible, une invitation localisée apparaît dans la zone de travail visible de
  l’écran actif.
- [x] La question reste cachée avant le clic ; l’invitation seule ne crée aucun événement de présentation ou résultat.
- [x] Cliquer restaure le compagnon et commence une seule série planifiée de jusqu’à X cartes, pas une demande manuelle
  unique.
- [x] Une invitation ignorée ne crée ni résultats, ni rappels empilés, ni rattrapage.
- [x] Pause, interruption, verrouillage ou disparition du paquet ne laissent pas une invitation ouvrant une série
  devenue invalide.
- [x] La restauration ne vole pas le focus à une autre application.

## Checklist de réalisation et vérification

- [x] Raccorder échéance, visibilité et déclenchement de série, avec revalidation au clic.
- [x] Tester clic répété, invitation ignorée et changement d’état pendant l’invitation.
- [x] Vérifier bord d’écran, barre des tâches et historique réellement enregistré.
