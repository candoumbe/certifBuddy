# BETA-US-016 — Visualiser les questions présentées dans le temps

- **Feature :** Statistiques
- **Priorité :** 2 — Medium
- **État :** [ ] À faire
- **Dépendances :** BETA-US-002, BETA-US-015
- **Références :** [UI/UX beta, AC-6 à AC-8](../../../../specifications/08-beta-ui-ux.md)

## User Story

En tant qu’utilisateur, je veux un graphique d’évolution des questions présentées afin d’identifier mon rythme de révision.

## Critères d’acceptation

- [ ] Les valeurs correspondent aux présentations réellement enregistrées, passages et sans-résultat inclus.
- [ ] Les axes et la granularité jour/semaine/mois sont explicites et suivent la période choisie.
- [ ] Les graduations et valeurs restent lisibles avec les textes FR/EN ; le contraste des composants est au moins 3:1.
- [ ] Aucun point ni valeur négative n’est inventé en l’absence de données.
- [ ] Le graphe se met à jour après changement de filtres sans charger de ressource distante.

## Checklist de réalisation et vérification

- [ ] Choisir un rendu WPF compatible avec le fonctionnement hors ligne et les styles validés.
- [ ] Comparer chaque valeur avec les agrégats d’un jeu connu.
- [ ] Vérifier visuellement 30, 31, 180 et 181 jours ainsi qu’une période vide.
