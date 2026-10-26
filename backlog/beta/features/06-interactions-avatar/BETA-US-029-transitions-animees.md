# BETA-US-029 — Jouer les animations selon l’état réel de l’assistant

- **Feature :** Interactions avatar
- **Priorité :** 2 — Medium
- **État :** [x] Terminé
- **Dépendances :** BETA-US-021, BETA-US-022, BETA-US-023, BETA-US-024, BETA-US-025, BETA-US-026, BETA-US-027
- **Références :** [Avatar beta, AC-8](../../../../specifications/09-beta-avatar.md)

## User Story

En tant qu’utilisateur, je veux voir le compagnon réagir à ma révision afin de comprendre son état sans perturber les
questions.

## Critères d’acceptation

- [x] Les sept familles sont raccordées aux déclencheurs, durées et priorités du storyboard validé.
- [x] Une question active suspend le déplacement autonome et garde la bulle utilisable.
- [x] Les réactions d’autoévaluation correspondent à un résultat réellement enregistré, jamais à un double-clic ou à une
  erreur de stockage.
- [x] « Passer » et « sans résultat » n’affichent pas une fausse évaluation.
- [x] Pause, masquage, restauration et questions successives ne laissent pas une animation bloquée ou un mouvement
  résiduel.
- [x] Changer de preset conserve l’état métier ; animations et transitions ne changent aucun résultat, niveau ou délai.

## Checklist de réalisation et vérification

- [x] Raccorder le modèle d’états au lecteur sans déplacer les règles de révision dans le rendu.
- [x] Parcourir la matrice complète pour chacun des trois presets.
- [x] Tester les transitions rapides et comparer l’historique avec/sans rendu animé.
