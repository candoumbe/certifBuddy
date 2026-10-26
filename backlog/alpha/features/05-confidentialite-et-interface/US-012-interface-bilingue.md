# US-012 — Utiliser l’interface en français ou en anglais

- **Feature :** Confidentialité et interface
- **Priorité :** 2 — Medium
- **État :** [x] Terminé
- **Dépendances :** US-001, US-006
-
**Références :** [Décisions et questions](../../../specifications/06-decisions-et-questions.md), [Recette et livraison](../../../specifications/05-recette-et-livraison.md)

## User Story

En tant qu’utilisateur francophone ou anglophone, je veux afficher l’interface et ses messages dans ma langue choisie
afin d’utiliser l’application confortablement.

## Description

Fournir les libellés d’interface, erreurs, actions, paramètres et statistiques en français et en anglais. Enregistrer la
langue choisie localement. La langue des cartes importées demeure celle du contenu fourni ; l’application ne traduit pas
les cartes. Les libellés doivent rester cohérents sur l’interface principale, l’aperçu et le compagnon.

## Critères d’acceptation

- [x] L’utilisateur peut sélectionner français ou anglais comme langue d’interface.
- [x] La langue choisie est restaurée après redémarrage.
- [x] Les libellés de la fenêtre principale, de l’import, les erreurs et le nom accessible du compagnon sont disponibles
  dans les deux langues ; le catalogue centralisé couvre également les actions de révision et les statistiques.
- [x] Le changement de langue ne traduit ni ne modifie les questions, réponses, explications ou tags importés.
- [x] Les chaînes FR/EN sont vérifiées par tests et compilation des vues WPF.

## Checklist de réalisation et vérification

- [x] Centraliser les chaînes d’interface pour éviter les textes dispersés dans les vues.
- [x] Ajouter les ressources françaises et anglaises pour les écrans, actions, statistiques et messages du MVP.
- [x] Persister et appliquer la préférence de langue.
- [x] Vérifier les longueurs de libellés dans les vues principales et le compagnon.
- [x] Vérifier les parcours représentés dans l’application en français et en anglais via tests et compilation.

> Les écrans de statistiques et de révision interactive ne sont pas encore présents dans cette version. Leurs libellés
> FR/EN sont centralisés dès maintenant ; leur vérification visuelle sera faite avec les US qui livreront ces écrans.
