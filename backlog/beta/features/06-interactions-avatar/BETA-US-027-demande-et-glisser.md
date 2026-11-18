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

- [x] Le réglage **Révision lancée par clic** propose une question (par défaut), une série ou une révision infinie et
  est conservé après redémarrage. La migration conserve les anciens choix question/série.
- [x] Un clic bref hors invitation et hors question respecte ce réglage ; une question unique reste unique, même si X
  est supérieur à 1.
- [x] Une série manuelle utilise X questions en mode intervalle et relance l’intervalle à sa fin ; en horaires fixes,
  elle utilise et consomme la taille du prochain créneau sans déplacer sa date.
- [x] Une question et une série gardent leur admissibilité actuelle; en mode infini, les cartes actives sont parcourues
  sans attendre leur échéance, puis le cycle recommence sans répétition avant d’avoir parcouru les autres cartes.
- [x] Une réponse continue le mode infini dans une nouvelle bulle. La croix ou un clic sur le compagnon masque la bulle
  sans finaliser la question; en mode infini, cela arrête le mode et remet le compteur à zéro. Un clic suivant rouvre
  la même question en attente; « Une autre » permet de passer à une autre carte.
- [x] En série et en mode infini, le compteur affiche 2, 3, 4… sans total et reste caché sur la première question.
- [x] Le mouvement dépassant le seuil Windows déclenche uniquement le déplacement ; le relâchement ne demande pas de
  question.
- [x] Une question déjà ouverte empêche une seconde présentation, y compris après clics rapides.
- [x] Sans carte admissible, un message explique l’indisponibilité sans événement fictif ni changement de compteur.
- [x] Une question manuelle finalisée redémarre le délai global selon la règle spécifiée.
- [x] En pause volontaire, une demande ponctuelle reste possible sans reprendre ni replanifier l’assistant; en mode
  infini, les réponses continuent jusqu’à fermeture sans résultat. Les pauses Teams et de verrouillage/suspension
  continuent de bloquer la présentation.
- [x] En pause volontaire, une question ponctuelle joue l’animation normale de demande et de réaction, puis le
  compagnon retourne au sommeil. En mode infini, il reste éveillé entre les questions et ne retourne au sommeil qu’à
  la fin du mode.
- [x] Un clic sur le compagnon masque ou rouvre la même question ou invitation. La croix de la bulle masque aussi la
  question sans enregistrer « sans résultat »; quitter l’application finalise encore la question en attente.
- [x] Le compagnon reste éveillé tant qu’une question ou une invitation est visible, même après l’animation de demande
  et même si l’assistant est en pause.

## Checklist de réalisation et vérification

- [x] Réutiliser les seuils horizontaux/verticaux système et la priorité alpha de sélection.
- [x] Tester en dessous/au-delà des seuils, clic multiple et X = 3.
- [x] Vérifier conservation de la position et demande sans carte admissible.
