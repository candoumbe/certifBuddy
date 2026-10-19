# US-014 — Vérifier automatiquement les règles métier et les cas limites

- **Feature :** Recette et livraison
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** US-002, US-003, US-007, US-008, US-009, US-011
- **Références :** [Recette et livraison](../../../specifications/05-recette-et-livraison.md), [Schéma des données](../../../specifications/07-schema-des-donnees.md)

## User Story

En tant que développeur/porteur, je veux des tests automatisés des règles déterminantes afin de détecter les erreurs d’import, de répétition, de persistance et de comptage avant la recette sur Windows.

## Description

Ajouter les tests unitaires et d’intégration appropriés aux composants sans attendre les délais réels. Utiliser une horloge contrôlée pour les échéances et la cadence. Couvrir limites/import invalide, calculs de répétition, disponibilité, actions idempotentes, statistiques, transaction et persistance après réouverture de SQLite.

## Critères d’acceptation

- [ ] Les tests de répétition vérifient chaque résultat, les niveaux 0 et 5, et les délais exacts.
- [ ] Les tests d’ordonnanceur couvrent cadence globale, admissibilité, pause, reprise, lancement manuel et absence de rattrapage sans attente réelle.
- [ ] Les tests d’import couvrent JSON valide/invalide, encodage, champs inconnus, erreurs par carte, limites et ordre.
- [ ] Les tests vérifient qu’une sollicitation et sa finalisation ne sont comptabilisées qu’une fois.
- [ ] Les tests SQLite vérifient transaction atomique, migration, clés étrangères et persistance après fermeture/réouverture.
- [ ] Les tests des statistiques vérifient les compteurs exacts, les cartes dues et la prochaine échéance sur un jeu connu.
- [ ] Les tests automatisés ciblés passent sur Windows et leurs échecs sont visibles dans la sortie du runner.

## Checklist de réalisation et vérification

- [ ] Créer/compléter les projets de tests adaptés au socle.
- [ ] Injecter temps et stockage de test plutôt que d’utiliser des attentes réelles.
- [ ] Couvrir les chemins positifs, négatifs, limites et erreurs de persistance.
- [ ] Exécuter le jeu ciblé avec la commande du projet.
- [ ] Corriger tout test intermittent ou dépendant de l’heure système.
- [ ] Noter dans la recette les commandes de test reproductibles.
