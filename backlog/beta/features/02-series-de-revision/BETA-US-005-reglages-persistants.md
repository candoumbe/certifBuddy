# BETA-US-005 — Conserver le nombre de questions et la cadence

- **Feature :** Séries de révision
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** Aucune US beta ; stockage et réglages alpha existants.
- **Références :** [UI/UX beta, AC-3](../../../../specifications/08-beta-ui-ux.md)

## User Story

En tant qu’utilisateur, je veux conserver X questions et Y minutes après redémarrage afin de ne pas reconfigurer mon
rythme.

## Description

Étendre le contrat de préférences et le stockage SQLite existants. X est un entier positif sans maximum métier ; choisir
une représentation qui ne crée pas de plafond arbitraire ni de conversion silencieuse.

## Critères d’acceptation

- [ ] Une installation neuve utilise X = 1 et Y = 10 minutes.
- [ ] Une base alpha sans X est compatible et reçoit X = 1 sans perte des autres données.
- [ ] X entier positif et Y entier d’au moins 1 minute (sans maximum métier) sont conservés exactement.
- [ ] Une valeur invalide ou une erreur de stockage n’écrase pas la dernière configuration valide et produit une erreur
  explicite.
- [ ] Une valeur X supérieure aux bornes d’un entier 32 bits n’est ni tronquée ni plafonnée.

## Checklist de réalisation et vérification

- [ ] Examiner le mécanisme existant de migration et de persistance des préférences.
- [ ] Vérifier installations neuve/alpha, seconde ouverture et échec d’écriture.
- [ ] Ajouter les vérifications ciblées des bornes et de la conservation des données alpha.
