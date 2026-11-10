# BETA-US-003 — Naviguer entre les quatre espaces

- **Feature :** Interface et accueil
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** BETA-US-002
- **Références :** [UI/UX beta, AC-1 et AC-9](../../../../specifications/08-beta-ui-ux.md)

## User Story

En tant qu’utilisateur, je veux accéder à Accueil, Paquets & questions, Statistiques et Avatar depuis la fenêtre
principale afin de retrouver chaque fonctionnalité au même endroit.

## Description

Mettre en place le cadre de navigation dans l’application WPF existante. Les contenus seront raccordés par leurs US
respectives ; cette US ne réécrit pas les services métier.

## Critères d’acceptation

- [x] Les quatre destinations sont accessibles et l’espace courant est indiqué.
- [x] La navigation fonctionne au clavier et ne dépend pas uniquement de la couleur.
- [x] Changer de page ne désactive pas les révisions, ne remet pas les réglages à zéro et ne crée aucune sollicitation.
- [x] Les commandes alpha restent accessibles jusqu’au raccord de leurs nouveaux écrans.
- [x] La fenêtre principale s’ouvre centrée, avec une taille plafonnée à 1000 × 760 unités WPF
  et à 90 % de la zone de travail de l’écran du curseur (barre des tâches exclue). Ses dimensions
  minimales s’adaptent aux petits écrans ; le redimensionnement et l’agrandissement restent libres.

## Checklist de réalisation et vérification

- [x] Structurer les vues et commandes en suivant les patterns WPF existants.
- [x] Parcourir les quatre destinations au clavier et vérifier leur état actif avec UI Automation.
- [x] Vérifier que la navigation ne modifie que l’affichage et ne déclenche aucun comportement métier.

La vérification WPF a parcouru les quatre destinations avec leurs raccourcis `Alt+...`, contrôlé les titres et l’annonce
UI Automation de l’espace actif, puis est revenue à l’Accueil. Les commandes alpha restent regroupées dans le contenu
existant de l’Accueil jusqu’au raccord de leurs nouveaux écrans.
