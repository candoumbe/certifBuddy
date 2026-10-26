# BETA-US-018 — Conserver les indicateurs fiables dans la page Statistiques

- **Feature :** Statistiques
- **Priorité :** 2 — Medium
- **État :** [x] Terminé
- **Dépendances :** BETA-US-015
-
**Références :** [UI/UX beta, AC-6 et AC-7](../../../../specifications/08-beta-ui-ux.md), [Indicateurs alpha](../../../../specifications/03-statistiques-et-donnees-locales.md)

## User Story

En tant qu’utilisateur, je veux retrouver mes compteurs et ma progression à côté des graphes afin de ne pas perdre les
informations utiles de l’alpha.

## Critères d’acceptation

- [x] Présentées, quatre autoévaluations, passages, sans-résultat, cartes dues et prochaine échéance restent
  disponibles.
- [x] Le niveau global reste la moyenne par carte, nouvelles cartes au niveau 0 incluses, jamais une somme.
- [x] Les indicateurs courants et les graphes filtrés par période sont libellés sans confusion de périmètre.
- [x] Sans paquet ou événement, titres et filtres restent visibles avec une explication.
- [x] Les erreurs de lecture ne sont pas remplacées par des zéros de succès.

## Checklist de réalisation et vérification

- [x] Réutiliser les calculs alpha et clarifier le périmètre de chaque synthèse.
- [x] Vérifier un ensemble connu, un paquet vide et un total global.
- [x] Vérifier l’actualisation après révision et suppression d’une carte ou d’un paquet.

La page Statistiques reprend les indicateurs du stockage alpha pour le paquet choisi ou tous les paquets. Ils couvrent
tout l’historique ; la période filtre uniquement les graphiques. Un état vide explicite est affiché sans présentation et
les erreurs de lecture restent distinctes. Les tests couvrent les niveaux globaux incluant les cartes neuves, les
événements, et la suppression en cascade d’une carte ou d’un paquet.

## Fichiers pertinents

- `CertifBuddy.Desktop/MainWindow.xaml` et `MainWindow.Statistics.cs` — synthèse courante, périmètre et états de
  lecture.
- `CertifBuddy.Core/UiText.cs` — explications FR/EN des périmètres et états vides.
- `CertifBuddy.Tests/LocalStoreStatisticsTests.cs` et `UiTextTests.cs` — agrégats, suppression et libellés.
