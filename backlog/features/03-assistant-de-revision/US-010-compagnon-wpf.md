# US-010 — Utiliser le compagnon flottant sans gêner les autres applications

- **Feature :** Assistant de révision
- **Priorité :** 2 — Medium
- **État :** [ ] À faire
- **Dépendances :** US-001, US-007, US-009, US-016
- **Références :** [Assistant de révision](../../../specifications/02-assistant-revision.md), [Architecture locale](../../../specifications/04-architecture-locale.md)

## User Story

En tant qu’utilisateur Windows, je veux un compagnon transparent et déplaçable qui présente les questions sans voler le focus ni bloquer les fenêtres sous-jacentes.

## Description

Réaliser la surcouche WPF flottante, sans bordure ni barre de titre classique, transparente et animée dans la zone de travail du moniteur. L’utilisateur peut la déplacer par glisser-déposer ; la position est conservée et normalisée par moniteur. La bulle reste dans la zone visible et bascule de côté près des bords. L’interaction avec l’application sous-jacente doit rester possible hors de la mascotte et de la bulle.

## Critères d’acceptation

- [ ] Le compagnon est sans bordure classique, avec fond transparent, et reste dans la zone de travail du moniteur.
- [ ] En activité, sa position varie au cours du temps ; son animation s’arrête en pause, pendant une question, verrouillage ou fermeture.
- [ ] Le glisser-déposer repositionne le compagnon et la position est restaurée après redémarrage.
- [ ] La bulle reste entièrement visible et se place du côté disposant de l’espace près des bords.
- [ ] L’apparition de la fenêtre ne prend pas le focus clavier d’une autre application.
- [ ] Les clics et interactions passent aux fenêtres sous-jacentes en dehors des surfaces du compagnon et de la bulle.
- [ ] Le comportement est validé sur le poste Windows cible, y compris lorsqu’il y a plusieurs moniteurs disponibles.

## Checklist de réalisation et vérification

- [ ] Prototyper rapidement transparence, focus, hit-testing et multi-écran avant de finaliser le rendu.
- [ ] Créer la fenêtre compagnon et l’animation avec suspension selon le cycle de vie.
- [ ] Implémenter le déplacement, la persistance et la normalisation par zone de travail.
- [ ] Positionner la bulle en fonction des bords et de l’espace disponible.
- [ ] Tester focus, clics traversants, déplacement et restauration sur le poste cible.
- [ ] Si les critères de non-intrusion échouent, ne pas activer les sollicitations automatiques avant correction.
