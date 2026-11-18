# BETA-US-009 — Présenter et finaliser les questions d’une série

- **Feature :** Séries de révision
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** BETA-US-002, BETA-US-008
-
**Références :** [UI/UX beta, AC-2 et AC-10](../../../../specifications/08-beta-ui-ux.md), [Événements alpha](../../../../specifications/03-statistiques-et-donnees-locales.md)

## User Story

En tant qu’utilisateur, je veux répondre aux questions l’une après l’autre afin de terminer une série sans fenêtres
concurrentes ni résultats dupliqués.

## Critères d’acceptation

- [x] Une seule question est ouverte ; la réponse n’est révélée que sur demande.
- [x] Une autoévaluation persistée ou « Passer » permet la question suivante selon le moteur de série.
- [x] Chaque question réellement affichée crée sa sollicitation ; sa finalisation est idempotente et les cartes non
  présentées ne créent rien.
- [x] Chaque autoévaluation recalcule l’échéance à son propre instant ; « Passer » et « sans résultat » ne changent pas
  le niveau.
- [x] Le compteur de série est incrémental, sans total, masqué sur la première question et réinitialisé à la fin de la
  série ou après fermeture sans résultat.
- [x] Fermeture ou interruption termine la série et finalise seulement la question ouverte en « sans résultat ».
- [x] Un échec de persistance est visible ; il n’entraîne ni faux succès ni avancée silencieuse à la carte suivante.

## Checklist de réalisation et vérification

- [x] Raccorder la fenêtre de question alpha au moteur de séries et aux styles partagés.
- [x] Tester la progression unique, l’arrêt après « sans résultat », la finalisation idempotente et les erreurs de
  persistance.
- [x] Comparer événements, niveaux et échéances attendus après une série partielle puis une relance.
