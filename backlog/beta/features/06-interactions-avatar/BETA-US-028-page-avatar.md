# BETA-US-028 — Prévisualiser et sélectionner un des trois avatars

- **Feature :** Interactions avatar
- **Priorité :** 2 — Medium
- **État :** [ ] À faire
- **Dépendances :** BETA-US-003, BETA-US-021, BETA-US-022, BETA-US-023, BETA-US-024
- **Références :** [Avatar beta, AC-7](../../../../specifications/09-beta-avatar.md)

## User Story

En tant qu’utilisateur, je veux comparer les trois presets puis conserver mon choix afin de personnaliser mon compagnon.

## Critères d’acceptation

- [ ] La page présente exactement les trois presets livrés, prévisualisables sans modifier involontairement le choix courant.
- [ ] La sélection est identifiable autrement que par la couleur.
- [ ] Confirmer un preset l’applique au compagnon et à toutes ses animations.
- [ ] L’identifiant sélectionné persiste après redémarrage ; la compatibilité avec une base alpha est vérifiée.
- [ ] Un échec de persistance ou de chargement est visible et ne donne pas une fausse confirmation.
- [ ] Aucune personnalisation libre, téléchargement ou exécution d’Atelier n’est ajouté.

## Checklist de réalisation et vérification

- [ ] Raccorder catalogue local, prévisualisation, lecteur et préférences SQLite.
- [ ] Définir et documenter le preset initial à partir du catalogue approuvé.
- [ ] Tester les trois choix, redémarrage, changement pendant une animation et erreur de stockage.
