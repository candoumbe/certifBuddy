# BETA-US-017 — Visualiser la répartition des autoévaluations

- **Feature :** Statistiques
- **Priorité :** 2 — Medium
- **État :** [ ] À faire
- **Dépendances :** BETA-US-002, BETA-US-015
- **Références :** [UI/UX beta, AC-6 à AC-8](../../../../specifications/08-beta-ui-ux.md)

## User Story

En tant qu’utilisateur, je veux comparer mes quatre autoévaluations afin de comprendre les difficultés que je déclare.

## Critères d’acceptation

- [x] Le graphique distingue À revoir, Difficile, Correct et Facile avec leurs nombres exacts.
- [x] Passages et sans-résultat ne sont pas incorporés aux quatre catégories.
- [x] Libellés et valeurs permettent de comprendre la répartition sans dépendre seulement des couleurs.
- [x] Le graphique suit les mêmes dates et paquet que l’évolution temporelle.
- [x] Aucune autoévaluation donne un état vide explicite, sans division par zéro ni répartition fictive.
- [x] Les textes parlent d’autoévaluation, pas de prédiction de réussite à un examen.

## Checklist de réalisation et vérification

- [x] Appliquer le style graphique validé et les libellés localisés.
- [x] Tester quatre résultats connus, catégorie nulle et historique composé uniquement de passages.
- [x] Vérifier valeurs, légende, contrastes et absence de trafic réseau.

## Fichiers pertinents

- `CertifBuddy.Core/ReviewOutcomeDistribution.cs` — agrégation des quatre autoévaluations sans inclure les passages ou
  événements sans résultat.
- `CertifBuddy.Core/UiText.cs` — libellés et états vides localisés en français et en anglais.
- `CertifBuddy.Desktop/MainWindow.xaml` et `MainWindow.Statistics.cs` — graphique et raccordement aux filtres de période
  et de paquet.
- `CertifBuddy.Tests/ReviewOutcomeDistributionTests.cs` — vérification des décomptes et des états sans autoévaluation.
