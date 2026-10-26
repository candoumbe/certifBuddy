# US-017 — Ajouter des animations complémentaires facultatives

- **Feature :** Personnage pixel art
- **Priorité :** 3 — Low
- **État :** [x] Terminée
- **Dépendances :** US-016
- **Références :** [Personnage et états essentiels](US-016-personnage-et-etats-essentiels.md)

## User Story

En tant qu’utilisateur, je veux que le personnage dispose de quelques animations complémentaires afin d’apporter de la
variété sans retarder la livraison des états indispensables.

## Description

Ajouter, si cela apporte une amélioration visuelle utile, des animations facultatives qui ne sont pas nécessaires au
parcours de révision. Exemples possibles : transition de déplacement, attente, réponse révélée, pause ou retour après
passage. Ces animations ne doivent pas ajouter de comportement fonctionnel, distraire excessivement ni remplacer les
états indispensables livrés par US-016.

## Critères d’acceptation

- [x] Les états idle, question et les quatre réactions d’autoévaluation d’US-016 restent disponibles et prioritaires.
- [x] Après une réaction d’autoévaluation, le personnage effectue une pulsation d’échelle discrète (5 images sur 300
  ms), puis retrouve son échelle initiale sans changer d’état.
- [x] La pulsation est déclenchée uniquement par l’entrée dans un des quatre états de réaction ; aucun autre état
  essentiel n’est remplacé.
- [x] L’animation est non bloquante et le contrôle du personnage ne capte pas les clics.
- [x] La pulsation est suspendue en pause et reprend ensuite à l’image courante ; le clignement essentiel reste
  également suspendu.
- [x] Aucun asset distant ou service réseau n’est requis.
- [x] L’absence de cette animation ne change pas le parcours de révision ni la disponibilité des états essentiels.

## Checklist de réalisation et vérification

- [x] Vérifier que l’implémentation essentielle d’US-016 est présente sur la branche de base ; sa validation visuelle
  dans l’hôte US-010 reste suivie séparément.
- [x] Choisir une pulsation courte à l’enregistrement d’une autoévaluation, pour souligner le retour sans ajouter de
  comportement fonctionnel.
- [x] Définir son déclencheur (entrée dans un état de réaction), sa durée (300 ms) et son retour à l’échelle initiale
  dans le même état.
- [x] Ajouter l’animation au contrôle réutilisable sans modifier les règles métier ni les sprites essentiels.
- [x] Vérifier par build et tests que les états essentiels et leur mapping restent inchangés ; la pulsation est confinée
  au contrôle.
- [x] Confirmer que la recette MVP reste possible sans cette animation facultative.
