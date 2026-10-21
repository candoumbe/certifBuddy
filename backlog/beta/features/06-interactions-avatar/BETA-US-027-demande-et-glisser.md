# BETA-US-027 — Demander une question au clic sans casser le déplacement

- **Feature :** Interactions avatar
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** BETA-US-025, BETA-US-009
- **Références :** [Avatar beta, AC-3, AC-4 et AMB-1](../../../../specifications/09-beta-avatar.md), [Règles des séries](../../../../specifications/08-beta-ui-ux.md)

## User Story

En tant qu’utilisateur, je veux cliquer pour une question immédiate et glisser pour déplacer l’avatar afin de conserver les deux usages.

## Critères d’acceptation

- [ ] Un clic bref hors invitation et hors question ouvre une seule carte admissible prioritaire, même si X est supérieur à 1.
- [ ] Le clic contourne uniquement Y ; aucune carte future n’est rendue admissible artificiellement.
- [ ] Le mouvement dépassant le seuil Windows déclenche uniquement le déplacement ; le relâchement ne demande pas de question.
- [ ] Une question déjà ouverte empêche une seconde présentation, y compris après clics rapides.
- [ ] Sans carte admissible, un message explique l’indisponibilité sans événement fictif ni changement de compteur.
- [ ] Une question manuelle finalisée redémarre le délai global selon la règle spécifiée.

## Checklist de réalisation et vérification

- [ ] Réutiliser les seuils horizontaux/verticaux système et la priorité alpha de sélection.
- [ ] Tester en dessous/au-delà des seuils, clic multiple et X = 3.
- [ ] Vérifier conservation de la position et demande sans carte admissible.
