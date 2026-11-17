# Spécification 02 — assistant de révision à l’écran

> **Type :** produit/fonctionnalité. **Statut :** Windows, WPF, interface FR/EN, cadence globale et règles de répétition
> confirmés.  
> **Décideur/exécutant :** porteur du projet. **Date :** 19/10/2026.

> **Évolution beta — 21/10/2026 :** la [spécification 08](08-beta-ui-ux.md) remplace la règle alpha d’attente entre
> chaque question planifiée par des séries d’au plus X questions distinctes (1 par défaut, sans maximum métier), suivies
> de Y minutes d’attente après leur fin. Les échéances individuelles, l’affichage d’une seule question à la fois et
> l’absence de rattrapage restent applicables. La [spécification 09](09-beta-avatar.md) conserve une seule question pour
> la demande manuelle depuis l’avatar. Les critères alpha ci-dessous restent la référence de l’alpha ; en cas de
> divergence sur les séries, les règles beta prévalent.

## 1. Résultat attendu

### Évolution du 03/11/2026 — fréquence des paquets

- Dans la gestion des paquets, dès que plusieurs paquets sont sélectionnés, le bouton **Fréquence des paquets**
  permet de régler un pourcentage entier par paquet avec un curseur ou un champ numérique synchronisés :
  minimum 1 %, total automatiquement maintenu à 100 %. Modifier un paquet ajuste d'abord le premier ;
  modifier le premier ajuste d'abord le deuxième. Si ce paquet atteint sa borne, les suivants absorbent
  le reste dans l'ordre d'affichage, sans modifier le paquet manipulé. Le maximum par paquet est
  `101 - nombre de paquets`, afin de réserver au moins 1 % à chacun des autres.
  La sélection est limitée à 100 paquets. Une saisie invalide ne modifie pas les réglages enregistrés ;
  annuler ferme l'éditeur sans changement.
- Après enregistrement, le paquet est tiré au sort selon cette répartition avant de choisir sa question
  de plus faible niveau. Les règles de départage dans le paquet restent inchangées.
  La proportion est une cible sur la durée, pas un quota garanti dans chaque série.
- Les questions déjà présentées dans la série restent exclues ; les paquets sans question restante
  sont temporairement ignorés et leurs parts redistribuées proportionnellement aux paquets disponibles.
- La répartition est conservée après redémarrage. Ajouter ou retirer un paquet sélectionné,
  y compris par suppression, réinitialise une répartition déjà configurée à des parts aussi égales
  que possible, avec arrondi entier totalisant 100 %. Renommer un paquet ne change pas sa fréquence.
- Sans répartition enregistrée, le comportement précédent (priorité globale aux niveaux et rotation)
  est conservé. L'éditeur propose initialement des parts égales sans les enregistrer avant confirmation.

### Évolution du 02/11/2026 — priorité aux niveaux

- Toutes les questions des paquets sélectionnés sont disponibles, même avant leur échéance individuelle.
- Le niveau le plus bas est prioritaire. À niveau égal, les paquets alternent en rotation dans
  l'ordre ordinal de leurs identifiants ; les paquets sans question restante à ce niveau sont sautés.
  La rotation reprend après le paquet de la dernière question présentée, y compris au changement de niveau.
- Dans un même paquet et niveau, l'échéance la plus ancienne puis l'identifiant ordinal départagent les cartes.
  La dernière carte est évitée seulement si une autre carte du paquet et du niveau retenus est disponible.
- Une série ne présente toujours chaque question qu'une fois. La cadence globale et les horaires restent inchangés.
- Sous chaque bouton d'autoévaluation, afficher le niveau actuel et le niveau obtenu : « Niv. 3 → 0 »,
  « Niv. 3 → 3 », « Niv. 3 → 4 », « Niv. 3 → 5 ». Le niveau a pour seule borne inférieure 0.
  Ces indications remplacent les délais sous les notes ; les échéances restent enregistrées pour les statistiques.
- Ces règles remplacent les anciennes règles d'admissibilité et de priorité par échéance ci-dessous.

Lorsque l’utilisateur active l’assistant pour un paquet et n’est pas en pause, un compagnon animé, flottant et sans
cadre classique se déplace dans la zone de travail de l’écran et présente les questions admissibles dans une bulle
attachée au compagnon. L’utilisateur peut révéler la réponse et indiquer le résultat de sa révision.

L’autoévaluation d’une carte détermine sa prochaine échéance individuelle : une carte difficile revient plus tôt, une
carte maîtrisée revient plus tard. Le rythme global règle la cadence maximale de présentation ; il ne remplace pas le
calendrier individuel de répétition espacée.

## 2. Périmètre

### Options et réunions Teams — 23/10/2026

- L’espace **Options** regroupe la langue de l’interface (FR/EN) et la case « Masquer et mettre en pause
  l’assistant pendant les réunions Teams ». Cette case est activée par défaut, y compris après migration,
  et sa valeur est conservée après redémarrage.
- Pour Teams Windows, les commandes d’accessibilité de la fenêtre de réunion sont interrogées localement
  toutes les trois secondes, hors du thread d’interface. La présence du bouton Quitter/Raccrocher
  (interface Teams FR/EN) signale une réunion ou un appel ; la seule présence du processus Teams ne suffit pas.
  Aucun état du microphone, contenu de conversation, capture, identifiant de réunion ni accès réseau n’est utilisé.
- Pendant la réunion, le compagnon, ses invitations et la question en cours sont masqués/fermés ; les
  sollicitations et les déplacements sont suspendus. La question interrompue suit la finalisation habituelle
  sans résultat ; aucune autoévaluation n’est inventée.
- À la fin, la visibilité antérieure est restaurée. Les sollicitations reprennent si l’assistant était activé et
  qu’aucune autre cause de suspension (pause manuelle ou veille) ne subsiste. Une pause manuelle, y compris pendant
  la réunion, est conservée. La cadence reprend sans rattrapage (délai complet ou prochain horaire configuré).
  Le verrouillage masque les fenêtres mais ne suspend pas le délai. Décocher l’option lève immédiatement la
  suspension Teams sans annuler une autre cause de suspension.
- Limites : Teams dans le navigateur, interfaces Teams autres que FR/EN et versions n’exposant pas les
  commandes de réunion ne sont pas garanties. Une erreur d’accessibilité conserve le dernier état connu,
  affiche un avertissement dans l’Accueil et les Options, puis entraîne une nouvelle tentative automatique.
  Une recette sur la version réelle de Teams reste nécessaire, notamment fenêtre réduite ou appel en arrière-plan.

### Option horaires fixes — 23/10/2026

- Le mode par intervalle reste disponible et conserve ses réglages et son comportement.
- Dans « Votre rythme », choisir « Horaires fixes », ajouter des lignes puis enregistrer :
  chaque ligne associe une heure locale quotidienne au format `HH:mm` (00:00 à 23:59)
  à son propre nombre entier positif de questions, sans plafond métier ajouté.
  Les horaires sont uniques et affichés dans l'ordre chronologique après enregistrement.
- Le choix du mode et les horaires sont persistants. Revenir au mode par intervalle
  ne supprime ni les horaires enregistrés ni les réglages de l'autre mode.
- En mode horaires fixes, activer l'assistant ne lance pas immédiatement une série :
  le prochain créneau futur est attendu. À chaque créneau, seules les cartes admissibles
  sont proposées, sans répétition d'une carte dans la même série ; la série peut donc
  contenir moins de questions que demandé.
- Aucun rattrapage après arrêt, pause ou veille. Le délai continue pendant le verrouillage, sans affichage ;
  un créneau non commencé expire toujours à la fin de sa minute. Les créneaux dépassés pendant une série ou une question
  manuelle ne sont pas mis en file d'attente. Une question manuelle reste une seule
  question et ne décale pas les horaires suivants.
- Une modification des horaires ne change pas la taille d'une série déjà commencée.
  Les séries ne se chevauchent pas.
- Les heures inexistantes au passage à l'heure d'été sont ignorées ce jour-là.
  Une heure répétée au passage à l'heure d'hiver ne déclenche qu'à sa première occurrence.

### Inclus

- Sélection d’un paquet non vide et activation/désactivation de l’assistant.
- Réglage de l’intervalle entre sollicitations.
- Compagnon WPF transparent sans cadre, animé, déplaçable par glisser-déposer et pouvant être mis en pause séparément.
- Bulle affichant une question, puis sa réponse sur demande.
- Actions d’autoévaluation « À revoir », « Difficile », « Correct » et « Facile », ainsi que « Passer » et « Mettre en
  pause ».
- Répétition espacée : enregistrer l’autoévaluation de chaque carte et recalculer sa prochaine échéance.
- Une sollicitation au plus à la fois ; reprise sans rattrapage des occasions manquées.
- Interface et messages en français/anglais ; la langue des questions et réponses reste celle du contenu importé.
  `[Validated — choix du porteur]`

### Exclu

- Forcer l’apparition au-dessus d’une session verrouillée, d’un écran sécurisé ou d’une fenêtre plein écran exclusive.
- Voler le focus, simuler des frappes, prendre des captures ou surveiller le contenu des autres applications.
- Exécuter obligatoirement comme service système ou démarrer automatiquement sans opt-in.
- Plusieurs appareils, une file d’attente distribuée ou fonctionnement connecté à un backend.
- Prédiction de réussite à l’examen ou prétention que l’autoévaluation constitue une mesure objective des connaissances.

## 3. Comportement et règle de répétition

- **Rythme des sollicitations** : délai minimum configurable entre la finalisation d’une sollicitation et l’affichage de
  la suivante : 10 minutes par défaut, réglable de 1 minute à 2 heures. Une sollicitation est finalisée par une
  autoévaluation, « Passer » ou la fermeture de la bulle. `[Validated — choix du porteur ; sémantique précisée]`
- **Échéance de répétition** : délai individuel avant qu’une carte déjà vue puisse revenir, calculé à partir de
  l’autoévaluation précédente. Les cartes non encore vues sont disponibles immédiatement ; parmi les cartes admissibles,
  la plus ancienne échéance passe en premier, puis égalité par identifiant stable en ordre ordinal croissant.
  `[Validated — confirmation du porteur pour Q-6]`
- Une question est présentée seulement s’il existe une carte non vue ou arrivée à échéance et si l’intervalle global
  minimum après finalisation de la sollicitation précédente est écoulé. Si aucune carte n’est admissible à l’expiration
  de cet intervalle, l’assistant attend ; une carte qui devient admissible ensuite peut être affichée dès qu’elle est
  due. Le verrouillage de Windows ne suspend pas ce délai ; aucune question ni invitation ne s’affiche pendant le
  verrouillage, et une question devenue due peut être présentée au déverrouillage.
- Une même sollicitation ne présente qu’une seule carte. Après réponse, l’assistant attend le délai global complet avant
  le prochain affichage, même si d’autres cartes sont dues. Ne pas répéter immédiatement la dernière carte s’il existe
  une autre carte admissible.
- La question est affichée d’abord ; la réponse reste cachée jusqu’à l’action « Révéler la réponse ».
- Dans la bulle, les petits mouvements de défilement du pavé tactile sont proportionnels à leur amplitude,
  y compris à une taille de bulle de 150 %. Les crans de molette classiques gardent le comportement natif WPF.
- Les boutons restent entièrement visibles, bordure inférieure comprise, avant et après révélation, quelle que soit
  la taille de la bulle. L'espacement inférieur ne doit pas rogner leur rendu.
- L’échelle de réponse est « À revoir », « Difficile », « Correct » et « Facile ». L’autoévaluation recalcule
  l’échéance ; « Passer » enregistre uniquement un passage et ne modifie pas l’échéance.
  `[Validated — choix du porteur]`
- Règle de répétition retenue, simple et transparente, sans revendication de conformité à FSRS ou SM-2 : chaque carte a
  un niveau de progression supérieur ou égal à 0 ; une carte nouvelle commence au niveau 0. « À revoir » remet la carte
  au niveau 0 et la rend admissible 2 minutes après l’évaluation ; « Difficile » conserve son niveau et la rend
  admissible 8 minutes après l’évaluation. « Correct » avance d’un niveau et « Facile » de deux niveaux, sans plafond.
  Les niveaux 1 à 4 correspondent respectivement à 1 heure, 4 heures, 1 jour et 3 jours ; le niveau 5 et les suivants
  correspondent à 7 jours après l’évaluation. Un jour = 24 heures. `[Validated — choix du porteur]`
- Une carte passée n’est pas notée comme erreur et sa prochaine échéance demeure inchangée ; elle pourra être choisie de
  nouveau après les autres cartes admissibles.
- À la première activation manuelle de l’assistant pendant une session active, la première carte admissible est
  présentée immédiatement. `[Validated — choix du porteur]`
- Si l’application est relancée avec l’assistant déjà activé dans les préférences, elle ne démarre pas automatiquement
  avec Windows ; au lancement manuel, elle attend un intervalle global complet avant la première sollicitation. Une
  pause reprise et le retour de veille appliquent la même attente complète. Le verrouillage ne remet pas le délai à
  zéro : le décompte continue, sans affichage sur l’écran verrouillé. Les sollicitations manquées pendant la fermeture,
  la veille ou la pause ne sont jamais rattrapées.
- Hors affichage d’une question, le compagnon se déplace de façon autonome, lentement, dans la zone de travail du
  moniteur où il se trouve. Le mouvement est suspendu pendant la pause, lorsqu’une question est affichée, pendant le
  verrouillage et lorsque l’application est fermée. Le glisser-déposer par l’utilisateur repositionne le compagnon et
  met à jour sa position enregistrée. `[Validated — compagnon choisi ; détail de comportement recommandé]`
- La bulle se place à côté du compagnon sans sortir de la zone de travail ; près d’un bord, elle bascule du côté
  disposant de l’espace. La position du compagnon est mémorisée par moniteur et normalisée à la zone de travail.
- Assistant non activé par défaut au premier lancement.

## 4. Critères d’acceptation

| ID     | Type            | Critère                                                                                                                                                                                                                                                                                                                                                      | Score | Annotation                                                       |
|--------|-----------------|--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|:-----:|------------------------------------------------------------------|
| AST-01 | Fonctionnel     | L’utilisateur sélectionne un paquet non vide, règle l’intervalle en minutes entières (au moins 1, sans maximum métier depuis le 2026-10-26 ; 10 par défaut) et active l’assistant ; les réglages persistent après redémarrage.                                                                                                                                                                                       |   3   | `[Validated — choix du porteur]`                                 |
| AST-02 | Fonctionnel     | Une carte non vue ou arrivée à échéance du paquet actif est affichée si et seulement si elle est admissible et que le délai global depuis la finalisation précédente est écoulé ; une carte future n’est jamais affichée avant son échéance. La première question après activation manuelle est immédiate. La réponse reste cachée jusqu’à action explicite. |   3   | `[Validated — règles du porteur]`                                |
| AST-03 | Fonctionnel     | « À revoir » remet le niveau à 0 et fixe l’échéance à +2 min ; « Difficile » conserve le niveau et fixe l’échéance à +8 min ; « Correct » avance d’un niveau et « Facile » de deux, sans plafond, selon les intervalles du §3 (7 jours à partir du niveau 5) ; « Passer » ne modifie ni niveau ni échéance. Une seule action finale est enregistrée par sollicitation. |   3   | `[Validated — choix du porteur]`                                 |
| AST-04 | Négatif         | Pause, assistant désactivé, application fermée, paquet absent ou vide entraînent zéro nouvelle fenêtre de question.                                                                                                                                                                                                                                          |   3   | `[Assumed: verify]`                                              |
| AST-05 | Négatif         | Après lancement manuel avec préférence activée, veille ou reprise de pause, aucune sollicitation manquée n’est rattrapée ; la prochaine question survient au plus tôt après un intervalle global complet depuis le lancement/reprise. Pendant le verrouillage, le délai continue sans afficher de fenêtre ; une question due peut être présentée au déverrouillage. |   3   | `[Validated — choix du porteur et réponse Q-4 ; évolution 2026-11-05]` |
| AST-06 | Non fonctionnel | La fenêtre ne prend pas le focus clavier à une autre application lors de son affichage.                                                                                                                                                                                                                                                                      |   3   | `[Assumed: verify — comportement à vérifier sur le poste cible]` |
| AST-07 | Limite          | Une carte dont l’échéance est dans le futur n’est pas présentée avant cette échéance, même si aucune autre carte n’est due ; les nouvelles cartes restent admissibles. Parmi plusieurs cartes admissibles, la plus ancienne échéance est prioritaire, puis l’identifiant stable en ordre ordinal croissant départage les égalités.                           |   3   | `[Validated — sélection et départage Q-6 confirmés]`             |
| AST-08 | Négatif         | Aucun accès réseau, capture d’écran, frappe globale ou surveillance des autres applications n’a lieu ; le seul démarrage automatique est l’option utilisateur « Lancer Certif Buddy au démarrage de Windows », désactivable dans les options.                                                                                                                                                                                               |   3   | `[Assumed: verify — périmètre local]`                            |
| AST-09 | Cas limite      | Si la configuration devient invalide ou si le paquet est supprimé alors que l’assistant est actif, l’assistant s’arrête et affiche la raison ; aucune question n’est émise.                                                                                                                                                                                  |   3   | `[Assumed: verify]`                                              |
| AST-10 | Interface       | Sur Windows, le compagnon sans bordure se déplace dans la zone de travail de son moniteur ; en 60 secondes d’activité non suspendue, sa position change. Le glisser-déposer le repositionne, la bulle reste intégralement visible et l’interaction avec l’application sous-jacente fonctionne hors des surfaces du compagnon.                                |   3   | `[Validated — demande de compagnon ; comportement WPF choisi]`   |
| AST-11 | Reprise         | Une relance de l’application avec `assistant_enabled=1`, manuelle ou au démarrage de Windows, ne déclenche pas de question immédiate ; la première question admissible apparaît après un intervalle global complet depuis le lancement manuel.                                                                                                                             |   3   | `[Validated — réponse Q-4]`                                      |

## 5. Conditions d’échec

| ID       | Hypothèse                                                                                                      | Signal                                                                                           | Action                                                                                                                       |
|----------|----------------------------------------------------------------------------------------------------------------|--------------------------------------------------------------------------------------------------|------------------------------------------------------------------------------------------------------------------------------|
| FC-AST-1 | L’overlay WPF peut rester flottant sans perturber les applications en dessous.                                 | L’overlay vole le focus ou intercepte clics/clavier hors de la mascotte ou de la bulle.          | Suspendre le mouvement et les sollicitations automatiques ; corriger et revalider AST-10 avant livraison.                    |
| FC-AST-2 | L’intervalle global est mesuré après finalisation de chaque question et après toute reprise d’indisponibilité. | Deux bulles apparaissent à moins d’un intervalle global après l’action précédente ou la reprise. | Bloquer le minuteur de sollicitation jusqu’à ce que le délai complet soit écoulé ; ne jamais rattraper une occasion manquée. |

**Pire interprétation :** « apparaît à l’écran » ne donne pas le droit de forcer le focus, d’interrompre un écran
sécurisé ou de surveiller l’activité de l’utilisateur.

## 6. Précisions et décisions encore ouvertes

| Question                                                             | État                                                                                                                                                                                   |
|----------------------------------------------------------------------|----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| Quelle est la forme de la fenêtre et le framework ?                  | Compagnon WPF/C#/.NET transparent, animé, flottant et sans cadre classique ; le choix est documenté dans la spécification 04.                                                          |
| Comment choisir parmi plusieurs cartes admissibles ?                 | Échéance la plus ancienne, puis identifiant stable en ordre ordinal croissant ; décision Q-6 confirmée avant le moteur de sélection. Voir le [registre](06-decisions-et-questions.md). |
| Le premier affichage après activation manuelle est-il immédiat ?     | Oui, si une carte est admissible.                                                                                                                                                      |
| L’assistant reste-t-il activé dans les préférences après fermeture ? | Oui. Fermer la fenêtre laisse Certif Buddy actif dans la zone de notification ; au prochain lancement (manuel ou au démarrage de Windows), attendre un intervalle global complet avant toute question. |

## Registre d’hypothèses

| ID      | Hypothèse                                                                                                     | Confiance | Invalidation                                                                           |
|---------|---------------------------------------------------------------------------------------------------------------|:---------:|----------------------------------------------------------------------------------------|
| A-AST-1 | Un rythme global de sollicitations distinct des échéances individuelles est utile.                            |     H     | Le porteur demande une cadence de questions et une répétition liée à l’autoévaluation. |
| A-AST-2 | ~~Les questions ne s’affichent que lorsque l’application est lancée manuellement et que Windows est disponible.~~ Invalidée : l’application peut démarrer avec Windows et continue fenêtre fermée. |     H     | Le porteur demande des notifications application fermée ou le démarrage automatique.   |
| A-AST-3 | Les niveaux et intervalles confirmés fournissent un MVP suffisamment simple.                                  |     M     | Les essais montrent que les niveaux ou délais sont incompréhensibles/inadaptés.        |

## Déclencheurs de révision

1. Le porteur demande des plages horaires plutôt qu’un rythme de sollicitation — revoir le déclencheur sans confondre
   celui-ci avec l’échéance des cartes.
2. Le système cible ne permet pas une fenêtre discrète — revoir le mode de présentation et l’architecture.
3. Des réponses doivent être tapées ou des QCM ajoutés — définir le modèle de carte avant modification de l’interface.
