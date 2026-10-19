# US-017 — Ajouter des animations complémentaires facultatives

- **Feature :** Personnage pixel art
- **Priorité :** 3 — Low
- **État :** [ ] À faire
- **Dépendances :** US-016
- **Références :** [Personnage et états essentiels](US-016-personnage-et-etats-essentiels.md)

## User Story

En tant qu’utilisateur, je veux que le personnage dispose de quelques animations complémentaires afin d’apporter de la variété sans retarder la livraison des états indispensables.

## Description

Ajouter, si cela apporte une amélioration visuelle utile, des animations facultatives qui ne sont pas nécessaires au parcours de révision. Exemples possibles : transition de déplacement, attente, réponse révélée, pause ou retour après passage. Ces animations ne doivent pas ajouter de comportement fonctionnel, distraire excessivement ni remplacer les états indispensables livrés par US-016.

## Critères d’acceptation

- [ ] Les états idle, question et les quatre réactions d’autoévaluation d’US-016 restent disponibles et prioritaires.
- [ ] Toute animation ajoutée a un déclencheur défini et revient à un état essentiel connu.
- [ ] Les animations complémentaires ne bloquent pas les contrôles, la lecture de la question ou la révélation de la réponse.
- [ ] L’animation peut être suspendue avec le compagnon en pause et n’intercepte pas les clics hors de la zone interactive.
- [ ] Aucun asset distant ou service réseau n’est requis.
- [ ] L’absence de ces animations n’empêche pas la recette ni la livraison du MVP.

## Checklist de réalisation et vérification

- [ ] Confirmer que l’US-016 est terminée avant de commencer.
- [ ] Choisir uniquement les animations complémentaires ayant une valeur UX identifiée.
- [ ] Définir pour chacune le déclencheur, la durée et l’état de retour.
- [ ] Ajouter les ressources et le mapping sans modifier les règles métier.
- [ ] Vérifier lisibilité, fréquence, pause et absence d’interférence.
- [ ] Confirmer que la recette MVP reste réussie si les animations optionnelles sont absentes.
