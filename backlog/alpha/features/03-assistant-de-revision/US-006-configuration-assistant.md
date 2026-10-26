# US-006 — Choisir le paquet et configurer l’assistant

- **Feature :** Assistant de révision
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** US-002, US-005
-
**Références :** [Assistant de révision](../../../specifications/02-assistant-revision.md), [Schéma des données](../../../specifications/07-schema-des-donnees.md)

## User Story

En tant qu’utilisateur, je veux choisir le paquet actif, régler le rythme et activer ou désactiver l’assistant afin de
contrôler les sollicitations.

## Description

Exposer les préférences persistantes du paquet actif, de la cadence globale (10 minutes par défaut, de 1 à 120 minutes),
de l’activation de l’assistant et de la langue de l’interface. L’assistant est désactivé au premier lancement. Il ne
peut pas être activé pour un paquet absent ou vide ; la raison et l’action attendue doivent être indiquées.

## Critères d’acceptation

- [x] La cadence initiale est de 10 minutes ; les valeurs configurables sont comprises entre 1 et 120 minutes
  inclusivement (`Initialize_CreatesDatabaseSchemaIndexesAndDefaultSettings`,
  `SaveSettings_PersistsValidValuesAndRejectsConstraintViolations`).
- [x] Une valeur hors limites ou non entière est refusée avec une erreur visible et n’écrase pas la préférence
  précédente (`SaveSettings_PersistsValidValuesAndRejectsConstraintViolations`).
- [x] L’utilisateur peut choisir un paquet non vide et activer/désactiver l’assistant
  (`SaveSettings_PersistsValidValuesAndRejectsConstraintViolations`).
- [x] Au premier lancement, l’assistant est désactivé (`Initialize_CreatesDatabaseSchemaIndexesAndDefaultSettings`).
- [x] Les préférences de paquet, cadence, activation et langue sont restaurées après fermeture et relance
  (`Initialize_IsIdempotentAndKeepsExistingSettingsAndPackageData`).
- [x] L’utilisateur peut choisir français ou anglais comme préférence de langue de l’interface ; les traductions sont
  réalisées par US-012 (`Initialize_IsIdempotentAndKeepsExistingSettingsAndPackageData`).
- [x] L’activation sans paquet actif ou avec un paquet vide est refusée sans modifier les préférences
  (`SaveSettings_RefusesToEnableAssistantWithoutActivePackage`,
  `SaveSettings_RefusesToEnableAssistantForAnEmptyPackage`).

## Checklist de réalisation et vérification

- [x] Créer les contrôles de paquet actif, d’intervalle, de langue et d’activation.
- [x] Valider l’intervalle en minutes et convertir en secondes pour le stockage.
- [x] Persister/récupérer les préférences via SQLite.
- [x] Gérer le cas paquet absent/vide et la suppression du paquet actif.
- [x] Tester les bornes 1, 10 et 120 minutes ainsi que les valeurs invalides.
- [x] Vérifier les préférences après redémarrage.
