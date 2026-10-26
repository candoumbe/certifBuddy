# BETA-US-015 — Choisir le paquet et la période des graphiques

- **Feature :** Statistiques
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** BETA-US-003, BETA-US-014
- **Références :** [UI/UX beta, AC-6 et AC-7](../../../../specifications/08-beta-ui-ux.md)

## User Story

En tant qu’utilisateur, je veux régler les dates et le périmètre des statistiques afin de consulter la période qui
m’intéresse.

## Critères d’acceptation

- [x] La période initiale couvre les 30 derniers jours selon le contrat calendaire de BETA-US-014.
- [x] Dates de début et de fin sont réglables ; début après fin est refusé explicitement.
- [x] Le paquet consulté ou le périmètre global est identifiable et transmis aux vues statistiques.
- [x] Un changement de filtre recalcule les données sans changer le paquet actif de révision.
- [x] Une période vide conserve titres et filtres et affiche un état vide, pas un graphe inventé.
- [x] Une erreur de lecture est distincte d’une absence de données.

## Checklist de réalisation et vérification

- [x] Raccorder filtres et service d’agrégats dans l’espace Statistiques.
- [x] Tester période initiale, une journée, bornes invalides et paquet supprimé.
- [x] Vérifier l’absence d’effet métier sur une session active.

La page Statistiques utilise le fuseau local et transmet les événements agrégés au rendu des périodes. Les filtres
restent indépendants du paquet actif de révision ; les graphiques visuels restent dans BETA-US-016/017.

## Fichiers pertinents

- `CertifBuddy.Core/ReviewTimelineFilter.cs` — période par défaut et validation des bornes.
- `CertifBuddy.Core/UiText.cs` — libellés et états localisés.
- `CertifBuddy.Desktop/MainWindow.xaml` et `MainWindow.Statistics.cs` — filtres et rendu de la page Statistiques.
- `CertifBuddy.Tests/ReviewTimelineFilterTests.cs`, `LocalStoreStatisticsTests.cs` et `UiTextTests.cs` — tests des
  bornes, périmètres, états et absence d’effet sur le paquet actif.
