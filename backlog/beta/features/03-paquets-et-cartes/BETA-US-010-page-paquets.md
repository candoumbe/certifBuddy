# BETA-US-010 — Retrouver les paquets et leurs cartes dans la nouvelle page

- **Feature :** Paquets et cartes
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** BETA-US-003
-
**Références :** [UI/UX beta, AC-4](../../../../specifications/08-beta-ui-ux.md), [Import alpha](../../../../specifications/01-import-paquets.md)

## User Story

En tant qu’utilisateur, je veux consulter mes paquets et leurs questions dans un espace dédié afin de gérer mon contenu
sans quitter l’application.

## Critères d’acceptation

- [x] La page liste les paquets locaux et les cartes du paquet consulté.
- [x] Import JSON, aperçu/correction/exclusion, confirmation, sélection active, renommage et suppression de paquet
  restent disponibles.
- [x] Consulter un paquet ne change pas implicitement le paquet actif de révision.
- [x] L’annulation d’un import ou d’une suppression ne modifie aucune donnée.
- [x] La suppression confirmée d’un paquet supprime cartes et historique ; le planificateur ne conserve pas un paquet
  actif invalide.
- [x] Les états sans paquet, paquet vide et erreur sont explicitement affichés.

## Checklist de réalisation et vérification

- [x] Raccorder les services alpha plutôt que refaire le parseur ou l’import.
- [x] Vérifier chaque parcours alpha dans la nouvelle disposition.
- [x] Vérifier une suppression du paquet actif pendant une série, sans question orpheline.
