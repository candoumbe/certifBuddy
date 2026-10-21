# BETA-US-013 — Supprimer une carte et son historique après confirmation

- **Feature :** Paquets et cartes
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** BETA-US-010
- **Références :** [UI/UX beta, AC-5 et FC-2](../../../../specifications/08-beta-ui-ux.md)

## User Story

En tant qu’utilisateur, je veux retirer une question devenue inutile en connaissant les conséquences afin de nettoyer mon paquet en sécurité.

## Critères d’acceptation

- [ ] La confirmation indique que carte, progression et historique associé seront supprimés.
- [ ] Annuler conserve toutes les données.
- [ ] Confirmer supprime transactionnellement ces données ; aucune autre carte ni son historique n’est affecté.
- [ ] Les statistiques sont recalculées sans les événements supprimés.
- [ ] Une carte supprimée ne peut plus être sélectionnée dans une série ; aucune finalisation concurrente ne recrée son historique.
- [ ] Une erreur de stockage ne laisse pas une suppression partielle et est affichée.

## Checklist de réalisation et vérification

- [ ] Réutiliser les mécanismes transactionnels et confirmations alpha.
- [ ] Tester suppression avec historique, annulation et échec partiel simulé.
- [ ] Vérifier suppression de la carte affichée et suppression de la dernière carte du paquet.
