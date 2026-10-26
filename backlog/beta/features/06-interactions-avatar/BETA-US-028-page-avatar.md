# BETA-US-028 — Prévisualiser et sélectionner un des trois avatars

- **Feature :** Interactions avatar
- **Priorité :** 2 — Medium
- **État :** [x] Réalisée
- **Dépendances :** BETA-US-003, BETA-US-021, BETA-US-022, BETA-US-023, BETA-US-024
- **Références :** [Avatar beta, AC-7](../../../../specifications/09-beta-avatar.md)

## User Story

En tant qu’utilisateur, je veux comparer les trois presets puis conserver mon choix afin de personnaliser mon compagnon.

## Critères d’acceptation

- [x] La page présente exactement les trois presets livrés, prévisualisables sans modifier involontairement le choix
  courant.
- [x] La sélection est identifiable autrement que par la couleur.
- [x] Confirmer un preset l’applique au compagnon et à toutes ses animations.
- [x] L’identifiant sélectionné persiste après redémarrage ; la compatibilité avec une base alpha est vérifiée.
- [x] Un échec de persistance ou de chargement est visible et ne donne pas une fausse confirmation.
- [x] Aucune personnalisation libre, téléchargement ou exécution d’Atelier n’est ajouté.

Le preset initial documenté est `preset-owl`, premier élément du catalogue approuvé. La migration SQLite v3 l’attribue
aux bases alpha et aux réglages existants sans effacer les autres préférences.

## Checklist de réalisation et vérification

- [x] Raccorder catalogue local, prévisualisation, lecteur et préférences SQLite.
- [x] Définir et documenter le preset initial à partir du catalogue approuvé.
- [x] Tester les trois choix, redémarrage, changement pendant une animation et erreur de stockage.
