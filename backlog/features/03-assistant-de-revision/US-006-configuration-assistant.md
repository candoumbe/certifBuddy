# US-006 — Choisir le paquet et configurer l’assistant

- **Feature :** Assistant de révision
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** US-002, US-005
- **Références :** [Assistant de révision](../../../specifications/02-assistant-revision.md), [Schéma des données](../../../specifications/07-schema-des-donnees.md)

## User Story

En tant qu’utilisateur, je veux choisir le paquet actif, régler le rythme et activer ou désactiver l’assistant afin de contrôler les sollicitations.

## Description

Exposer les préférences persistantes du paquet actif, de la cadence globale (10 minutes par défaut, de 1 à 120 minutes), de l’activation de l’assistant et de la langue de l’interface. L’assistant est désactivé au premier lancement. Il ne peut pas être activé pour un paquet absent ou vide ; la raison et l’action attendue doivent être indiquées.

## Critères d’acceptation

- [ ] La cadence initiale est de 10 minutes ; les valeurs configurables sont comprises entre 1 et 120 minutes inclusivement.
- [ ] Une valeur hors limites est refusée avec une erreur visible et n’écrase pas la préférence précédente.
- [ ] L’utilisateur peut choisir un paquet non vide et activer/désactiver l’assistant.
- [ ] Au premier lancement, l’assistant est désactivé.
- [ ] Les préférences sont restaurées après fermeture et relance.
- [ ] L’activation avec aucun paquet ou un paquet vide est refusée avec une indication de l’action nécessaire.

## Checklist de réalisation et vérification

- [ ] Créer les contrôles de paquet actif, d’intervalle et d’activation.
- [ ] Valider l’intervalle en minutes et convertir en secondes pour le stockage.
- [ ] Persister/récupérer les préférences via SQLite.
- [ ] Gérer le cas paquet absent/vide et la suppression du paquet actif.
- [ ] Tester les bornes 1, 10 et 120 minutes ainsi que les valeurs invalides.
- [ ] Vérifier les préférences après redémarrage.
