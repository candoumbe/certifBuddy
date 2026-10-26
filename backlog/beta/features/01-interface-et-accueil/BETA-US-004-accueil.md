# BETA-US-004 — Piloter les révisions depuis l’accueil

- **Feature :** Interface et accueil
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** BETA-US-003, BETA-US-009
- **Références :** [UI/UX beta, AC-2](../../../../specifications/08-beta-ui-ux.md)

## User Story

En tant qu’utilisateur, je veux voir mon paquet actif, l’état des révisions et les commandes Démarrer/Interrompre afin
de maîtriser ma session.

## Description

Raccorder l’accueil au moteur de séries et à l’état réel de l’assistant. L’interruption est une désactivation, pas une
pause temporaire.

## Critères d’acceptation

- [ ] L’accueil affiche paquet actif, état arrêté/actif, X, Y et état de la prochaine série.
- [ ] Démarrer suit la règle alpha d’activation manuelle immédiate lorsqu’une carte est admissible.
- [ ] Interrompre annule la série restante et ferme la question ouverte avec un seul « sans résultat ».
- [ ] Paquet, contenu et préférences sont conservés ; l’état s’actualise sans changer de page.
- [ ] Sans paquet utilisable, l’action indisponible est expliquée et aucune question n’est produite.

## Checklist de réalisation et vérification

- [ ] Brancher les commandes sur les services existants, sans double ordonnanceur.
- [ ] Tester démarrage, interruption entre séries et interruption pendant une question.
- [ ] Vérifier l’absence de double résultat et la conservation des préférences après relance.
