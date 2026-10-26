# US-014 — Vérifier automatiquement les règles métier et les cas limites

- **Feature :** Recette et livraison
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** US-002, US-003, US-007, US-008, US-009, US-011
-
**Références :** [Recette et livraison](../../../specifications/05-recette-et-livraison.md), [Schéma des données](../../../specifications/07-schema-des-donnees.md)

## User Story

En tant que développeur/porteur, je veux des tests automatisés des règles déterminantes afin de détecter les erreurs
d’import, de répétition, de persistance et de comptage avant la recette sur Windows.

## Description

Ajouter les tests unitaires et d’intégration appropriés aux composants sans attendre les délais réels. Utiliser une
horloge contrôlée pour les échéances et la cadence. Couvrir limites/import invalide, calculs de répétition,
disponibilité, actions idempotentes, statistiques, transaction et persistance après réouverture de SQLite.

## Critères d’acceptation

- [x] Les tests de répétition vérifient chaque résultat, les niveaux 0 et 5, et les délais exacts.
- [x] Les tests d’ordonnanceur couvrent cadence globale, admissibilité, pause, reprise, lancement manuel et absence de
  rattrapage sans attente réelle.
- [x] Les tests d’import couvrent JSON valide/invalide, encodage, champs inconnus, erreurs par carte, limites et ordre.
- [x] Les tests vérifient qu’une sollicitation et sa finalisation ne sont comptabilisées qu’une fois.
- [x] Les tests SQLite vérifient transaction atomique, migration, clés étrangères et persistance après
  fermeture/réouverture.
- [x] Les tests des statistiques vérifient les compteurs exacts, les cartes dues et la prochaine échéance sur un jeu
  connu.
- [x] Les tests automatisés ciblés passent sur Windows et leurs échecs sont visibles dans la sortie du runner.

## Checklist de réalisation et vérification

- [x] Créer/compléter les projets de tests adaptés au socle.
- [x] Injecter temps et stockage de test plutôt que d’utiliser des attentes réelles.
- [x] Couvrir les chemins positifs, négatifs, limites et erreurs de persistance.
- [x] Exécuter le jeu ciblé avec la commande du projet.
- [x] Corriger tout test intermittent ou dépendant de l’heure système.
- [x] Noter dans la recette les commandes de test reproductibles.

## Preuves

- Répétition et disponibilité : `CalculateNextState_GoodAdvancesOneLevelAndUsesLevelInterval`,
  `CalculateNextState_EasyAdvancesTwoLevelsAndCapsAtFive`, `PauseAndRestart_WaitAFullIntervalBeforePresentingAgain`,
  `SuspendAndResume_WaitAFullIntervalAfterSystemAvailabilityReturns`.
- Import : `Parse_ValidPackage_PreservesContentOrderAndDuplicateCards`, `Parse_InvalidUtf8_ReportsEncodingDiagnostic`,
  `Parse_UnknownCardProperty_ReportsCardPropertyPath`, `Parse_ExactlyMaximumCards_AcceptsPackage`,
  `Parse_TooManyCards_RejectsPackageWithoutTruncation`.
- Idempotence et statistiques : `GetReviewStatistics_PersistsOnceAcrossReopenAndRepeatedCompletion`,
  `GetReviewStatistics_ReturnsExactPackageEventCountsAndReviewStates`.
- SQLite : `Initialize_MigratesAnExistingVersionZeroDatabaseToCurrentSchema`,
  `CreatePackage_RollsBackPackageAndCardsWhenOneCardViolatesConstraints`,
  `CompleteReview_AtomicallyPersistsResultAndReviewStateAcrossDatabaseReopen`,
  `EveryOpenedConnection_EnablesForeignKeyEnforcement`.
- Commande reproductible :
  `dotnet test .\CertifBuddy.Tests\CertifBuddy.Tests.csproj --logger "console;verbosity=normal"`
  (voir [la recette du MVP](../../../specifications/05-recette-et-livraison.md)).

## Fichiers concernés

- `CertifBuddy.Tests/LocalStoreTestBase.cs`, `LocalDatabaseSchemaTests.cs` et `LocalStore*Tests.cs` (paquets, cartes,
  réglages, révisions, statistiques)
- `specifications/05-recette-et-livraison.md`
- `backlog/features/06-recette-et-livraison/US-014-tests-automatises.md`
- `backlog/README.md`
