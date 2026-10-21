# BETA-US-017 — Visualiser la répartition des autoévaluations

- **Feature :** Statistiques
- **Priorité :** 2 — Medium
- **État :** [ ] À faire
- **Dépendances :** BETA-US-002, BETA-US-015
- **Références :** [UI/UX beta, AC-6 à AC-8](../../../../specifications/08-beta-ui-ux.md)

## User Story

En tant qu’utilisateur, je veux comparer mes quatre autoévaluations afin de comprendre les difficultés que je déclare.

## Critères d’acceptation

- [ ] Le graphique distingue À revoir, Difficile, Correct et Facile avec leurs nombres exacts.
- [ ] Passages et sans-résultat ne sont pas incorporés aux quatre catégories.
- [ ] Libellés et valeurs permettent de comprendre la répartition sans dépendre seulement des couleurs.
- [ ] Le graphique suit les mêmes dates et paquet que l’évolution temporelle.
- [ ] Aucune autoévaluation donne un état vide explicite, sans division par zéro ni répartition fictive.
- [ ] Les textes parlent d’autoévaluation, pas de prédiction de réussite à un examen.

## Checklist de réalisation et vérification

- [ ] Appliquer le style graphique validé et les libellés localisés.
- [ ] Tester quatre résultats connus, catégorie nulle et historique composé uniquement de passages.
- [ ] Vérifier valeurs, légende, contrastes et absence de trafic réseau.
