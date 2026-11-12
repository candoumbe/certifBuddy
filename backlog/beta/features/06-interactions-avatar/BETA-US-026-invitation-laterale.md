# BETA-US-026 — Afficher une invitation au début d’une série due

- **Feature :** Interactions avatar
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** BETA-US-025, BETA-US-009
- **Références :** [Avatar beta, AC-1 et AC-2](../../../../specifications/09-beta-avatar.md)

## User Story

En tant qu’utilisateur, je veux voir une invitation quand une série est due afin de choisir de la démarrer ou de la
reporter.

## Critères d’acceptation

- [x] Au créneau planifié avec carte admissible, le compagnon apparaît avec le message localisé « C’est l’heure de
  réviser ! » et les actions **Démarrer la série** et **Reporter**, qu’il soit masqué ou visible.
- [x] Le message reste affiché jusqu’à une action ; cliquer sur le compagnon quand une série est due réaffiche
  l’invitation au lieu de démarrer directement une révision manuelle.
- [x] **Démarrer la série** revalide l’admissibilité et démarre une série planifiée, sans tenir compte du choix de
  révision manuelle.
- [x] **Reporter** applique le délai de report configuré et masque le compagnon si **Rester affiché** est désactivé.
- [x] Le compagnon reste visible entre les questions d’une série ; à la fin, il est masqué uniquement si
  **Rester affiché** est désactivé.
- [x] Pause, interruption, verrouillage ou disparition du paquet ne laissent pas une invitation ouvrant une série
  devenue invalide.
- [x] La restauration ne vole pas le focus à une autre application.

## Checklist de réalisation et vérification

- [x] Raccorder échéance, visibilité et déclenchement de série, avec revalidation au clic.
- [x] Tester clic répété, invitation ignorée et changement d’état pendant l’invitation.
- [x] Vérifier le positionnement de l’invitation près du compagnon et l’historique réellement enregistré.
