# US-005 — Gérer les paquets locaux

- **Feature :** Import et paquets
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** US-002, US-004
-
**Références :** [Import et paquets](../../../specifications/01-import-paquets.md), [Statistiques et données locales](../../../specifications/03-statistiques-et-donnees-locales.md)

## User Story

En tant qu’utilisateur, je veux lister, choisir, renommer et supprimer mes paquets afin de gérer les contenus que je
révise.

## Description

Fournir une liste de paquets locaux et permettre d’en choisir un seul comme paquet actif. Le renommage doit valider un
nom non blanc de 1 à 100 caractères. La suppression doit demander confirmation et supprimer le paquet, ses cartes, tags,
états et événements associés. Supprimer le paquet actif doit désactiver l’assistant et remettre la sélection active à
vide.

## Critères d’acceptation

- [x] L’utilisateur peut consulter la liste des paquets et le nombre de cartes de chacun
  (`GetPackageSummaries_ReturnsEveryPackageWithItsCardCount`).
- [x] Un paquet peut être sélectionné comme paquet actif sans modifier les autres paquets
  (`SaveSettings_SelectsOnePackageAndPersistsSelectionWithoutChangingOthers`).
- [x] Un paquet peut être renommé avec un nom valide de 1 à 100 caractères après trim
  (`RenamePackage_TrimsValidNamesAndRejectsNamesOutsideOneToOneHundredCharacters`,
  `RenamePackage_UsesUnicodeCharacterCountConsistentWithSqlite`).
- [x] La suppression requiert confirmation et n’affecte que le paquet choisi (confirmation Oui/Non dans l’interface ;
  `DeletePackage_RemovesOnlyTargetAndItsCardsTagsReviewStatesAndEvents`,
  `DeletePackage_NonActivePackageKeepsActivePackageAndAssistantEnabled`).
- [x] La suppression confirmée enlève les cartes, tags, états de révision et statistiques associés
  (`DeletePackage_RemovesOnlyTargetAndItsCardsTagsReviewStatesAndEvents`).
- [x] La suppression du paquet actif désactive l’assistant et efface la sélection active
  (`DeletePackage_RemovesOnlyTargetAndItsCardsTagsReviewStatesAndEvents`).
- [x] Les opérations sont persistées après redémarrage du stockage
  (`SaveSettings_SelectsOnePackageAndPersistsSelectionWithoutChangingOthers`,
  `RenamePackage_TrimsValidNamesAndRejectsNamesOutsideOneToOneHundredCharacters`,
  `DeletePackage_RemovesOnlyTargetAndItsCardsTagsReviewStatesAndEvents`).

## Checklist de réalisation et vérification

- [x] Ajouter les vues/actions de liste, sélection, renommage et suppression.
- [x] Valider les noms et présenter les erreurs sans ignorer l’opération.
- [x] Implémenter la confirmation et s’appuyer sur les cascades/contraintes SQLite.
- [x] Gérer la désactivation de l’assistant lors de la suppression du paquet actif.
- [x] Tester plusieurs paquets afin de vérifier l’isolation de chaque action.
- [x] Redémarrer le stockage SQLite dans les tests et vérifier la sélection et les changements persistés.
