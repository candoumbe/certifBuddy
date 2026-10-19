# US-005 — Gérer les paquets locaux

- **Feature :** Import et paquets
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** US-002, US-004
- **Références :** [Import et paquets](../../../specifications/01-import-paquets.md), [Statistiques et données locales](../../../specifications/03-statistiques-et-donnees-locales.md)

## User Story

En tant qu’utilisateur, je veux lister, choisir, renommer et supprimer mes paquets afin de gérer les contenus que je révise.

## Description

Fournir une liste de paquets locaux et permettre d’en choisir un seul comme paquet actif. Le renommage doit valider un nom non blanc de 1 à 100 caractères. La suppression doit demander confirmation et supprimer le paquet, ses cartes, tags, états et événements associés. Supprimer le paquet actif doit désactiver l’assistant et remettre la sélection active à vide.

## Critères d’acceptation

- [ ] L’utilisateur peut consulter la liste des paquets et le nombre de cartes de chacun.
- [ ] Un paquet peut être sélectionné comme paquet actif sans modifier les autres paquets.
- [ ] Un paquet peut être renommé avec un nom valide de 1 à 100 caractères après trim.
- [ ] La suppression requiert confirmation et n’affecte que le paquet choisi.
- [ ] La suppression confirmée enlève les cartes, tags, états de révision et statistiques associés.
- [ ] La suppression du paquet actif désactive l’assistant et efface la sélection active.
- [ ] Les opérations sont persistées après redémarrage.

## Checklist de réalisation et vérification

- [ ] Ajouter les vues/actions de liste, sélection, renommage et suppression.
- [ ] Valider les noms et présenter les erreurs sans ignorer l’opération.
- [ ] Implémenter la confirmation et s’appuyer sur les cascades/contraintes SQLite.
- [ ] Gérer la désactivation de l’assistant lors de la suppression du paquet actif.
- [ ] Tester plusieurs paquets afin de vérifier l’isolation de chaque action.
- [ ] Redémarrer l’application et vérifier la sélection et les changements persistés.
