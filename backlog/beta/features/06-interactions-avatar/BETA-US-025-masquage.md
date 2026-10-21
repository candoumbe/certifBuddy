# BETA-US-025 — Masquer le compagnon sans arrêter les révisions

- **Feature :** Interactions avatar
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** BETA-US-008
- **Références :** [Avatar beta, AC-1](../../../../specifications/09-beta-avatar.md)

## User Story

En tant qu’utilisateur, je veux cacher l’avatar entre les questions afin de libérer mon écran sans interrompre le rythme de révision.

## Description

Introduire les états visible, masqué, invitation, question et pause en réutilisant l’hôte alpha ; le nouveau lecteur et les assets finaux ne sont pas requis pour tester ces états.

## Critères d’acceptation

- [x] Hors question ouverte, une action permet de masquer le compagnon et le retirer de l’écran.
- [x] Masquer ne désactive pas le planificateur et ne remet pas son délai à zéro.
- [x] Une question ouverte ne peut pas disparaître par une action de masquage sans sa finalisation normale.
- [x] Pause et masquage restent distincts ; les indisponibilités alpha gardent leur priorité.
- [x] Les transitions ne produisent ni question ni événement de révision par elles-mêmes.

## Checklist de réalisation et vérification

- [x] Modéliser les transitions séparément du rendu des sprites.
- [x] Tester masquage, pause puis reprise avec horloge contrôlée.
- [x] Vérifier l’absence de surfaces invisibles interceptant les clics.
