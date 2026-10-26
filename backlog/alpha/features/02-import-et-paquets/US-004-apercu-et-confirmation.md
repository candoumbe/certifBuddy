# US-004 — Vérifier, corriger ou exclure les cartes avant création

- **Feature :** Import et paquets
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** US-003
-
**Références :** [Import et paquets](../../../specifications/01-import-paquets.md), [Recette et livraison](../../../specifications/05-recette-et-livraison.md)

## User Story

En tant qu’utilisateur, je veux inspecter l’aperçu d’un import, corriger ou exclure les cartes invalides et confirmer le
résultat afin de savoir exactement ce qui sera créé.

## Description

Présenter le titre proposé, les cartes, les diagnostics localisés par index/chemin JSON et un bilan des cartes valides,
corrigées, exclues et invalides. Permettre de corriger question/réponse dans l’aperçu sans modifier le fichier source.
La confirmation explicite est requise ; annuler l’aperçu ne crée aucune donnée. Les champs inconnus ou erreurs de
structure qui invalident le fichier doivent rester bloquants et être corrigés dans le fichier source.

## Critères d’acceptation

- [x] Le titre, le nombre de cartes et leur contenu sont visibles avant la création du paquet.
- [x] Une question ou réponse vide/blanche est signalée avec la carte et le chemin concernés.
- [x] L’utilisateur peut corriger ces champs ou exclure explicitement la carte invalide.
- [x] Un champ inconnu ou une erreur structurelle bloque la confirmation et fournit un diagnostic exploitable.
- [x] Le bilan reflète exactement le nombre de cartes acceptées, corrigées, exclues et invalides.
- [x] Une confirmation explicite crée exactement les cartes affichées et retenues ; annuler ne crée aucun paquet ni
  carte.
- [x] Les corrections ne modifient jamais le fichier source.

## Checklist de réalisation et vérification

- [x] Concevoir une vue d’aperçu accessible avec erreurs associées à leur carte/champ.
- [x] Ajouter la correction des champs requis, l’exclusion et la modification du nom proposé.
- [x] Calculer le bilan à partir du contenu réellement retenu.
- [x] Enregistrer paquet, cartes, tags et états initiaux dans une transaction après confirmation.
- [x] Vérifier annulation (aucune écriture avant confirmation), correction, exclusion, confirmation et erreurs
  bloquantes.
- [x] Comparer le résultat enregistré à l’aperçu confirmé.
