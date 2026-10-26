# BETA-US-032 — Vérifier le compagnon sur le bureau Windows

- **Feature :** Validation et livraison
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** BETA-US-029
-
**Références :** [Avatar beta, C-1 et C-2](../../../../specifications/09-beta-avatar.md), [Overlay alpha](../../../../specifications/02-assistant-revision.md)

## User Story

En tant qu’utilisateur, je veux un compagnon visible quand nécessaire et non intrusif afin de continuer à travailler
dans les autres applications.

## Critères d’acceptation

- [ ] Compagnon, invitation et bulle restent dans la zone de travail, y compris près des bords et de la barre des
  tâches.
- [ ] Clic bref et glisser-déposer sont distingués aux seuils système ; la position conservée reste exploitable après
  relance.
- [ ] Les transitions d’écran et les configurations multi-écran disponibles sont testées ; une configuration
  indisponible n’est pas annoncée validée.
- [ ] L’apparition ne vole pas le focus ; les interactions hors surfaces du compagnon atteignent l’application
  sous-jacente.
- [ ] Pause, verrouillage et veille ne produisent ni overlay sur écran sécurisé ni rattrapage au retour.
- [ ] Les trois presets et les animations sont vérifiés sous Windows à l’échelle cible.

## Checklist de réalisation et vérification

- [ ] Exécuter une matrice Windows : bords, mise à l’échelle, moniteurs disponibles et états de session.
- [ ] Consigner environnement, manipulations et résultats visuels.
- [ ] Corriger puis rejouer chaque anomalie ; signaler explicitement toute validation matérielle manquante.
