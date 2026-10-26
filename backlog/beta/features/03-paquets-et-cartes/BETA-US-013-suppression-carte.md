# BETA-US-013 — Supprimer une carte et son historique après confirmation

- **Feature :** Paquets et cartes
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** BETA-US-010
- **Références :** [UI/UX beta, AC-5 et FC-2](../../../../specifications/08-beta-ui-ux.md)

## User Story

En tant qu’utilisateur, je veux retirer une question devenue inutile en connaissant les conséquences afin de nettoyer
mon paquet en sécurité.

## Critères d’acceptation

- [x] La confirmation indique que carte, progression et historique associé seront supprimés.
- [x] Annuler conserve toutes les données.
- [x] Confirmer supprime transactionnellement ces données ; aucune autre carte ni son historique n’est affecté.
- [x] Les statistiques sont recalculées sans les événements supprimés.
- [x] Une carte supprimée ne peut plus être sélectionnée dans une série ; aucune finalisation concurrente ne recrée son
  historique.
- [x] Une erreur de stockage ne laisse pas une suppression partielle et est affichée.

## Checklist de réalisation et vérification

- [x] Réutiliser les mécanismes transactionnels et confirmations alpha.
- [x] Tester suppression avec historique et échec partiel simulé ; l’annulation sort avant toute écriture.
- [x] Vérifier la fermeture sans finalisation d’une sollicitation de la carte supprimée et la suppression de la dernière
  carte du paquet.
