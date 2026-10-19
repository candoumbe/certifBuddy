# US-012 — Utiliser l’interface en français ou en anglais

- **Feature :** Confidentialité et interface
- **Priorité :** 2 — Medium
- **État :** [ ] À faire
- **Dépendances :** US-001, US-006
- **Références :** [Décisions et questions](../../../specifications/06-decisions-et-questions.md), [Recette et livraison](../../../specifications/05-recette-et-livraison.md)

## User Story

En tant qu’utilisateur francophone ou anglophone, je veux afficher l’interface et ses messages dans ma langue choisie afin d’utiliser l’application confortablement.

## Description

Fournir les libellés d’interface, erreurs, actions, paramètres et statistiques en français et en anglais. Enregistrer la langue choisie localement. La langue des cartes importées demeure celle du contenu fourni ; l’application ne traduit pas les cartes. Les libellés doivent rester cohérents sur l’interface principale, l’aperçu et le compagnon.

## Critères d’acceptation

- [ ] L’utilisateur peut sélectionner français ou anglais comme langue d’interface.
- [ ] La langue choisie est restaurée après redémarrage.
- [ ] Les vues principales, l’import, les erreurs, le compagnon, les actions et statistiques sont disponibles dans les deux langues.
- [ ] Le changement de langue ne traduit ni ne modifie les questions, réponses, explications ou tags importés.
- [ ] Les chaînes FR/EN sont vérifiées lors de la recette de chaque parcours MVP.

## Checklist de réalisation et vérification

- [ ] Centraliser les chaînes d’interface pour éviter les textes dispersés dans les vues.
- [ ] Ajouter les ressources françaises et anglaises pour les écrans et messages du MVP.
- [ ] Persister et appliquer la préférence de langue.
- [ ] Vérifier les longueurs de libellés dans les vues principales et le compagnon.
- [ ] Exécuter les scénarios de recette en français et en anglais.
