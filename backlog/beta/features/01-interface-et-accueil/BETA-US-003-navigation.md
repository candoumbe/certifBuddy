# BETA-US-003 — Naviguer entre les quatre espaces

- **Feature :** Interface et accueil
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** BETA-US-002
- **Références :** [UI/UX beta, AC-1 et AC-9](../../../../specifications/08-beta-ui-ux.md)

## User Story

En tant qu’utilisateur, je veux accéder à Accueil, Paquets & questions, Statistiques et Avatar depuis la fenêtre principale afin de retrouver chaque fonctionnalité au même endroit.

## Description

Mettre en place le cadre de navigation dans l’application WPF existante. Les contenus seront raccordés par leurs US respectives ; cette US ne réécrit pas les services métier.

## Critères d’acceptation

- [ ] Les quatre destinations sont accessibles et l’espace courant est indiqué.
- [ ] La navigation fonctionne au clavier et ne dépend pas uniquement de la couleur.
- [ ] Changer de page ne désactive pas les révisions, ne remet pas les réglages à zéro et ne crée aucune sollicitation.
- [ ] Les commandes alpha restent accessibles jusqu’au raccord de leurs nouveaux écrans.

## Checklist de réalisation et vérification

- [ ] Structurer les vues et commandes en suivant les patterns WPF existants.
- [ ] Parcourir les quatre destinations et revenir sur chacune pendant une session active.
- [ ] Vérifier l’absence de changement métier provoqué par la navigation.
