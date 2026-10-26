# US-010 — Utiliser le compagnon flottant sans gêner les autres applications

- **Feature :** Assistant de révision
- **Priorité :** 2 — Medium
- **État :** [x] Terminé
- **Dépendances :** US-001, US-007, US-009, US-016
-
**Références :** [Assistant de révision](../../../specifications/02-assistant-revision.md), [Architecture locale](../../../specifications/04-architecture-locale.md)

## User Story

En tant qu’utilisateur Windows, je veux un compagnon transparent et déplaçable qui présente les questions sans voler le
focus ni bloquer les fenêtres sous-jacentes.

## Description

Réaliser la surcouche WPF flottante, sans bordure ni barre de titre classique, transparente et animée dans la zone de
travail du moniteur. L’utilisateur peut la déplacer par glisser-déposer ; la position est conservée et normalisée par
moniteur. La bulle reste dans la zone visible et bascule de côté près des bords. L’interaction avec l’application
sous-jacente doit rester possible hors de la mascotte et de la bulle.

## Critères d’acceptation

- [x] Le compagnon est sans bordure classique, avec fond transparent, et reste dans la zone de travail du moniteur.
- [x] En activité, sa position varie au cours du temps ; son animation s’arrête en pause, pendant une question,
  verrouillage ou fermeture.
- [x] Le glisser-déposer repositionne le compagnon et la position est restaurée après redémarrage.
- [x] La bulle reste entièrement visible et se place du côté disposant de l’espace près des bords.
- [x] L’apparition de la fenêtre ne prend pas le focus clavier d’une autre application.
- [x] Les clics et interactions passent aux fenêtres sous-jacentes en dehors des surfaces du compagnon et de la bulle.
- [x] Le comportement est validé sur le poste Windows cible, y compris lorsqu’il y a plusieurs moniteurs disponibles.

## Checklist de réalisation et vérification

- [x] Prototyper rapidement transparence, focus, hit-testing et multi-écran avant de finaliser le rendu.
- [x] Créer la fenêtre compagnon et l’animation avec suspension selon le cycle de vie.
- [x] Implémenter le déplacement, la persistance et la normalisation par zone de travail.
- [x] Positionner la bulle en fonction des bords et de l’espace disponible.
- [x] Tester focus, clics traversants, déplacement et restauration sur le poste cible.
- [x] Si les critères de non-intrusion échouent, ne pas activer les sollicitations automatiques avant correction.

## Réalisation

- `CompanionWindow` : fenêtre WPF `WindowStyle=None`, `AllowsTransparency`, fond transparent, `Topmost`, hors barre des
  tâches, `ShowActivated=False` et styles Win32 `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW` (réponse `MA_NOACTIVATE` à
  `WM_MOUSEACTIVATE`). Seuls les pixels opaques du sprite captent la souris ; les pixels transparents laissent passer
  les clics.
- Le compagnon est affiché tant que l’application est ouverte. Il se déplace lentement (≈ 24 unités/s, pauses aléatoires
  de 2 à 8 s) dans la zone de travail de son moniteur uniquement si l’assistant est actif, sans question affichée et
  sans glisser-déposer ; il est immobile en pause, pendant une question, un verrouillage/une veille et à la fermeture.
- Le glisser-déposer utilise la boucle de déplacement système (`DragMove`) contrainte par `WM_MOVING` à la zone de
  travail du moniteur sous le curseur. Au dépôt, l’identifiant du moniteur et la position normalisée (0..1) sont
  enregistrés via `LocalStore.SaveCompanionPosition`, sans modifier les autres préférences. Au lancement, la position
  est restaurée sur ce moniteur s’il est disponible, sinon sur le moniteur principal ; un changement d’affichage replace
  le compagnon dans la zone utile.
- La sollicitation est désormais une bulle non modale et non activante (`ReviewPromptWindow`) attachée au compagnon : à
  droite si la place suffit, sinon du côté disposant de plus d’espace, toujours entièrement dans la zone de travail (y
  compris après révélation de la réponse ou déplacement du compagnon). Elle propose « Passer », « Mettre en pause » et
  une fermeture (✕) sans résultat.
- Le personnage pixel art de l’US-016 est hébergé par le compagnon et reçoit les états question/réaction de la
  sollicitation.
- La logique pure est dans `CertifBuddy.Core` (`CompanionLayout`, `CompanionWanderer`, `CompanionMotionPolicy`).

## Vérifications réalisées

- Tests automatisés : `CompanionLayoutTests` (bornage, normalisation aller-retour, moniteur secondaire à coordonnées
  négatives, placement et bascule de la bulle), `CompanionWandererTests` (déplacement lent, variation de position,
  repos, absence de saut, politique de mouvement selon pause/question/glisser/verrouillage/fermeture) et
  `LocalStoreSettingsTests` (persistance de la position normalisée et rejet des valeurs invalides).
  `dotnet test CertifBuddy.sln` passe.
- Validation sur le poste Windows cible (20/10/2026, deux moniteurs : `DISPLAY1` principal 1920 × 1032 utile et
  `DISPLAY2` 1920 × 1080 au-dessus), par un scénario automatisé Win32/UI Automation sur le bureau réel avec une autre
  application au premier plan :
    - styles `WS_EX_NOACTIVATE`, `WS_EX_TOOLWINDOW`, `WS_EX_LAYERED` et `WS_EX_TOPMOST` présents sur le compagnon et la
      bulle ;
    - l’application au premier plan le reste à l’apparition de la bulle, pendant les clics « Révéler la réponse »/«
      Correct », pendant le glisser-déposer et à l’apparition d’une seconde bulle ;
    - `WindowFromPoint` renvoie la fenêtre sous-jacente sur un pixel transparent du compagnon et hors de la bulle, et le
      compagnon sur un pixel opaque du sprite ;
    - position variable en activité, immobile pendant une question et en pause, reprise après la question ;
    - bulle entièrement visible, placée à gauche lorsque l’espace à droite est insuffisant, et toujours visible après
      agrandissement ;
    - glisser-déposer vers `DISPLAY2`, enregistrement du moniteur et de la position normalisée, restauration exacte au
      pixel près après redémarrage et bulle affichée sur le moniteur secondaire ;
    - contrôle visuel : transparence, sprite net à l’échelle 112 × 112 et pointe de bulle orientée vers le compagnon.
