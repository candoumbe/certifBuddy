# BETA-US-008 — Attendre Y minutes après la fin d’une série

- **Feature :** Séries de révision
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** BETA-US-007
- **Références :** [UI/UX beta, AC-10 et règles des séries](../../../../specifications/08-beta-ui-ux.md)

## User Story

En tant qu’utilisateur, je veux une vraie pause après une série afin de ne pas recevoir de questions planifiées pendant
ou juste après celle-ci.

## Critères d’acceptation

- [ ] Les questions d’une série s’enchaînent sans attente Y après autoévaluation ou « Passer ».
- [ ] Une série terminée à 9 h 04 avec Y = 10 interdit la suivante avant 9 h 14, même si elle a commencé à 9 h.
- [ ] À l’expiration de Y sans carte admissible, attendre la prochaine admissibilité sans série vide ni faux événement.
- [ ] Fermer la bulle termine la série ; le délai repart de cette fermeture.
- [ ] Interruption, pause, veille, verrouillage et fermeture annulent le reliquat ; il n’est jamais rattrapé.
- [ ] Redémarrage/reprise attendent l’intervalle complet ; activation manuelle et demande immédiate gardent leurs
  exceptions définies.

## Checklist de réalisation et vérification

- [ ] Réutiliser l’horloge contrôlable et les mécanismes alpha d’indisponibilité.
- [ ] Tester les instants juste avant, à et après l’échéance, sans délais réels dans les tests.
- [ ] Tester fin normale, épuisement de cartes, fermeture et reprise pendant une série.
