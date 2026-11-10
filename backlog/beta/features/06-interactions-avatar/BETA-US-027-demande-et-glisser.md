# BETA-US-027 — Choisir la révision lancée au clic sans casser le déplacement

- **Feature :** Interactions avatar
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** BETA-US-025, BETA-US-009
-
**Références :** [Avatar beta, AC-3, AC-4 et AMB-1](../../../../specifications/09-beta-avatar.md), [Règles des séries](../../../../specifications/08-beta-ui-ux.md)

## User Story

En tant qu’utilisateur, je veux choisir si un clic lance une question ou une série, et glisser pour déplacer l’avatar
afin de conserver les deux usages.

## Critères d’acceptation

- [x] Le réglage **Révision lancée par clic** choisit une question (par défaut) ou une série et est conservé après
  redémarrage.
- [x] Un clic bref hors invitation et hors question respecte ce réglage ; une question unique reste unique, même si X
  est supérieur à 1.
- [x] Une série manuelle utilise X questions en mode intervalle et relance l’intervalle à sa fin ; en horaires fixes,
  elle utilise et consomme la taille du prochain créneau sans déplacer sa date.
- [x] Le clic contourne uniquement Y ; aucune carte future n’est rendue admissible artificiellement.
- [x] Le mouvement dépassant le seuil Windows déclenche uniquement le déplacement ; le relâchement ne demande pas de
  question.
- [x] Une question déjà ouverte empêche une seconde présentation, y compris après clics rapides.
- [x] Sans carte admissible, un message explique l’indisponibilité sans événement fictif ni changement de compteur.
- [x] Une question manuelle finalisée redémarre le délai global selon la règle spécifiée.

## Checklist de réalisation et vérification

- [x] Réutiliser les seuils horizontaux/verticaux système et la priorité alpha de sélection.
- [x] Tester en dessous/au-delà des seuils, clic multiple et X = 3.
- [x] Vérifier conservation de la position et demande sans carte admissible.
