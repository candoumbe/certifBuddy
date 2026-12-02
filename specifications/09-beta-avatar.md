# Specification: Beta — compagnon avatar, Atelier et génération locale de repli

> **Spec type:** Product/feature  
> **Load-bearing frameworks:** F1 (outcome), F2 (acceptance criteria), F3 (scope), F4 (executor context) |
> **Supporting:** F5 (failure conditions), F6 (ambiguity audit)  
> **Date:** 2026-10-20 | **Author:** Copilot avec le porteur de projet | **Decision owner:** porteur de projet  
> **Statut:** DRAFT — story-board et contrat BETA-US-020 approuvés par le porteur (2026-10-21) ; production et
> validation des presets finaux restent dans BETA-US-021/022/023.<br>
> **Zero-Question Score:** 0 décision du porteur en suspens pour BETA-US-020 ; les inventaires de provenance/droits des
> exports finaux sont suivis avec chaque preset.

---

## How to Read This Spec

| Rôle                  | À lire en priorité                                            | À consulter si nécessaire                         |
|-----------------------|---------------------------------------------------------------|---------------------------------------------------|
| Ingénieur / exécutant | §1 Outcome, §2 Scope, §3 Acceptance Criteria, §4 Dependencies | §5 Failure Conditions, §7 Implementation Guidance |
| QA / test             | §3 Acceptance Criteria, §5 Failure Conditions                 | §6 Ambiguity Audit                                |
| Designer / artiste    | §1 Outcome, §2 Scope, §3 AC-5 à AC-8                          | §4 Dependencies, §6 questions                     |
| Porteur / décideur    | §1 Outcome, §2 Scope, Open Tensions, Assumption Registry      | §3 Acceptance Criteria                            |

## Notation Key

- `[Validated]` : confirmé par le porteur à la date indiquée ; à appliquer.
- `[Assumed: verify]` : proposition raisonnable à valider avant l’implémentation concernée.
- `[Unknown: TBD by porteur before implementation]` : choix manquant qui bloque la spécification finale correspondante.
- **H/M/L** : confiance dans une hypothèse.
- **Score AC 0–3** : 0 non testable, 1 exige du contexte externe, 2 testable par un tiers à l’aide de la spec, 3
  vérifiable de façon binaire.

---

## 1. Outcome Statement

**After this spec is executed:** L’utilisateur peut masquer le compagnon, le faire revenir pour une sollicitation,
demander une question admissible immédiatement sans attendre la cadence, choisir un avatar prédéfini, et voir celui-ci
jouer des animations adaptées à l’état de révision.

**Verification method:** Exécuter la matrice de transitions et les parcours de l’AC-1 à l’AC-9 sur Windows ; vérifier
les assets livrés, la décision de chaîne d’auteur et l’absence de tout outil de création à l’exécution.

**Outcome rubric score:** 3 — chaque transition, action, choix de personnage et animation est observable.

---

## 2. Scope: Compagnon optionnel, sollicitation maîtrisée et assets locaux

### IN Scope

| #   | Capability          | Description                                                                                                                                                                                  | Acceptance Criteria |
|-----|---------------------|----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|---------------------|
| S-1 | Masquer et rappeler | En dehors d’une question, le compagnon peut être masqué ; à la prochaine sollicitation planifiée, une invitation apparaît au bord de l’écran.                                                | AC-1, AC-2          |
| S-2 | Relance immédiate   | L’interaction volontaire sur le compagnon déclenche une question admissible sans attendre la cadence globale.                                                                                | AC-3, AC-4          |
| S-3 | Refonte visuelle    | Remplacer la représentation pixel art actuelle par trois presets créés avec Atelier en priorité, ou par génération locale par scripts après validation du repli ; livrer les exports locaux. | AC-5, AC-6, AC-9    |
| S-4 | Presets             | L’utilisateur choisit un avatar prédéfini dans la page Avatar ; le choix est conservé.                                                                                                       | AC-7                |
| S-5 | Animations          | Fournir repos, déplacement, apparition/disparition, demande, réflexion, célébration et pause/sommeil.                                                                                        | AC-8                |

### OUT of Scope

| #   | Excluded Capability                                                                                        | Rationale                                                                                                    | Where/When Addressed                                                           |
|-----|------------------------------------------------------------------------------------------------------------|--------------------------------------------------------------------------------------------------------------|--------------------------------------------------------------------------------|
| X-1 | Exécution d’un outil d’auteur par l’application ou éditeur graphique embarqué                              | Atelier ou les scripts de repli servent uniquement pendant le développement ; l’app utilise les exports.     | Hors périmètre beta confirmé.                                                  |
| X-2 | Personnalisation libre de chaque partie du corps, palette, vêtements ou accessoires                        | La personnalisation beta retenue porte sur un choix de presets.                                              | Évolution ultérieure possible après validation des presets.                    |
| X-3 | Téléchargement d’avatars, partage de créations ou boutique en ligne                                        | Incompatible avec le périmètre local sans réseau.                                                            | Explicitement hors périmètre produit.                                          |
| X-4 | Captures d’écran, surveillance des autres applications, activation au démarrage de Windows ou vol de focus | Non requis et contraire aux limites de l’overlay alpha.                                                      | Exclu ; conserver les protections de la spécification 04.                      |
| X-5 | Génération d’avatar par IA à partir d’une photo ou de données personnelles                                 | Atelier est utilisé pour générer des assets pixel art ; aucune capture ou entrée personnelle n’est demandée. | Hors périmètre beta.                                                           |
| X-6 | Achat imposé d’un éditeur, génération cloud ou développement d’un éditeur pixel art complet                | Le repli retenu utilise des scripts locaux et des sources versionnées, sans autre éditeur obligatoire.       | Hors beta ; toute nouvelle dépendance de ce type exige une décision distincte. |

### Scope Dependencies

- Le moteur de révision conserve la règle alpha : l’échéance rend une carte admissible ; le compteur global retarde les
  sollicitations planifiées. `[Validated — spécification 02]`
- Les animations doivent s’appuyer sur les états existants ou futurs de l’assistant sans modifier les résultats
  statistiques ni les règles de répétition.
- Une chaîne d’auteur doit être qualifiée : Atelier en priorité, ou génération locale par scripts selon AC-9. Le README
  du projet Atelier décrit l’outil comme un éditeur pixel art hors ligne, headless, avec exports PNG, spritesheet, GIF
  et APNG ; ses releases documentées sont macOS/Linux, sans binaire Windows documenté à la date de vérification
  (2026-10-20). La faisabilité des deux voies restait à démontrer ; BETA-US-019 a qualifié Atelier 0.2.0 sous WSL2 le
  2026-10-21 (D-AV-9).

### Open Scope Tensions

**OPEN TENSION:** Le porteur demande Atelier pour générer le nouvel avatar sur une application Windows, mais la page
actuelle du dépôt Atelier ne documente pas de binaire Windows prêt à l’emploi.  
**RESOLUTION VALIDÉE (2026-10-21):** Atelier reste prioritaire ; si le spike constate un blocage, le porteur peut
activer le plan B de génération locale par scripts décrit ci-dessous. Seuls les exports sont chargés par Certif Buddy.
L’activation n’est pas automatique.  
**DECISION OWNER:** porteur du projet et responsable technique.  
**DEADLINE:** avant le premier jalon de production des assets.  
**Annotation:**
`[Validated — choix du porteur pour le plan B et sa validation préalable ; faisabilité technique encore à vérifier]`.

---

## 3. Acceptance Criteria

| #    | Type                   | Criterion                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                            | Score | Annotation                                                                                                                                                                                                                        |
|------|------------------------|------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|:-----:|-----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| AC-1 | Behavioral             | Lorsque l’utilisateur masque le compagnon hors d’une question, celui-ci n’est plus rendu à l’écran ; l’assistant et les échéances continuent de fonctionner selon leurs règles normales. À la première question planifiée admissible, le compagnon réapparaît dans une zone latérale visible de l’écran actif avec une invitation localisée à reprendre.                                                                                                                                                                                                                                                                                             |   3   | `[Validated — choix du porteur, 2026-10-20]`                                                                                                                                                                                      |
| AC-2 | Behavioral             | Cliquer l’invitation de retour restaure le compagnon et commence la série planifiée définie dans la [spécification 08](08-beta-ui-ux.md) : une première carte admissible, puis les suivantes une à une dans la limite de X, sans doublon. L’invitation peut être ignorée ; cela ne crée pas de résultat de révision et aucun rattrapage en rafale n’a lieu.                                                                                                                                                                                                                                                                                          |   3   | `[Validated — rappel confirmé le 2026-10-20 ; séries ajoutées le 2026-10-21]`                                                                                                                                                     |
| AC-3 | Behavioral             | Lorsqu’aucune question n’est ouverte, le réglage **Révision lancée par clic** choisit une question, une série finie ou une révision infinie. Une question reste unique même si X est supérieur à 1 ; une série suit les règles manuelles de BETA-US-027 ; le mode infini parcourt les cartes actives des paquets sélectionnés sans répétition avant d’avoir terminé un cycle, puis recommence jusqu’à arrêt explicite. En pause volontaire, une question ponctuelle reste possible sans reprendre ni replanifier l’assistant ; en mode infini, les réponses continuent jusqu’à masquage de la bulle. Les pauses de protection bloquent cette demande.                                                                                                                                 |   3   | `[Question unique confirmée le 2026-10-21 ; trois modes et question ponctuelle en pause volontaire confirmés par le porteur]`                                                                                                     |
| AC-4 | Edge case              | Une demande volontaire pendant une question déjà ouverte n’ouvre pas une seconde question. Si aucune carte n’est admissible, l’application indique qu’aucune question n’est disponible, sans afficher de carte prématurée, créer un événement de sollicitation ou changer un compteur.                                                                                                                                                                                                                                                                                                                                                               |   3   | `[Assumed: verify — comportement de demande sans carte admissible]`                                                                                                                                                               |
| AC-5 | Dependency             | Les trois presets et leurs sept familles d’animations sont produits par la voie qualifiée dans BETA-US-019 (Atelier, ou scripts locaux après activation du plan B), exportés selon le contrat commun validé dans BETA-US-020 et inclus dans l’application. Depuis les sources versionnées, la procédure documentée régénère hors réseau les mêmes pixels, ordre de frames, durées et boucles. L’inventaire contient provenance et droits de distribution des sources et exports ; aucun service distant n’intervient.                                                                                                                                |   3   | `[Validated — trois presets produits avec Atelier 0.2.0, régénérés hors réseau à l’identique et inventoriés (assets/avatars/README.md) en BETA-US-021/022/023 ; planches validées par le porteur le 2026-10-21]`                  |
| AC-6 | Negative               | Certif Buddy ne démarre ni n’installe Atelier, les scripts ou un autre outil d’auteur à l’exécution. Sur un poste Windows dépourvu de ces outils, les trois presets, leur prévisualisation et leurs animations fonctionnent hors réseau à partir des exports livrés.                                                                                                                                                                                                                                                                                                                                                                                 |   3   | `[Validated — rôle de création uniquement, étendu au repli local le 2026-10-21 ; lecteur WPF démontré hors réseau sans outil d’auteur en BETA-US-024 le 2026-10-21 ; prévisualisation des presets en BETA-US-028]`                |
| AC-7 | Behavioral             | La page Avatar présente exactement trois presets livrés avec l’application, permet de les prévisualiser et d’en sélectionner un. Après sélection, toutes les animations prises en charge utilisent ce preset ; le choix reste identique après redémarrage.                                                                                                                                                                                                                                                                                                                                                                                           |   3   | `[Validated — trois presets confirmés par le porteur, 2026-10-20]`                                                                                                                                                                |
| AC-8 | Behavioral             | L’application dispose d’une séquence identifiable pour chacun des états suivants : repos quand visible et sans action, déplacement lorsqu’un mouvement est permis, apparition/disparition aux transitions de visibilité, demande lors de l’invitation ou de l’affichage d’une question, réflexion après une réponse à retravailler/difficile, célébration après une évaluation Correct/Facile, sommeil pendant la pause. Lorsqu’une question ponctuelle est lancée par clic pendant une pause volontaire, la demande et la réaction au résultat sont jouées normalement puis le sommeil reprend, sans réactiver l’assistant. Pendant une révision infinie en pause volontaire, le compagnon reste éveillé entre les questions et ne retourne au sommeil qu’à l’arrêt du mode. Les pauses de protection bloquent cette demande. Les transitions n’altèrent ni le résultat ni l’échéance de la carte. |   2   | `[Liste, déclencheurs, transitions et durées approuvés en BETA-US-020 ; exception de question ponctuelle pendant une pause volontaire confirmée par le porteur]` |
| AC-9 | Dependency / Edge case | Après au plus 4 h de spike Atelier sans démonstrateur reproductible lisible dans WPF, ou dès un blocage technique/de droits établi, le responsable technique consigne les preuves et demande au porteur la poursuite d’Atelier ou l’activation du plan B. Sans accord, la branche assets reste bloquée. Après accord de repli, un sprite transparent et une animation générés localement par scripts doivent être régénérés puis lus dans WPF Windows avant production finale. Si le repli échoue, la branche reste bloquée et le porteur décide de la suite ; aucun retour silencieux à l’avatar alpha ni retrait de preset/animation n’est permis. |   3   | `[Validated — choix du porteur pour la voie et l’autorisation ; timebox et protocole de preuve définis dans le backlog]`                                                                                                          |

**Complexity check:** Medium (9 critères, avec une dépendance d’assets indépendante de l’interface principale).

**Definition of done:** AC-1 à AC-9 passent ; la chaîne retenue reproduit les assets livrés ; story-board, contrat et
chaîne d’auteur sont validés avant production finale. Si Atelier réussit, la preuve technique du repli est non
applicable, avec justification consignée ; la livraison n’exige pas deux chaînes de production.

### Plan B — génération locale par scripts et contrat commun

**Choix de voie :** `[Validated — porteur, 2026-10-21]` Le repli fabrique les assets pendant le développement, sans
éditeur supplémentaire obligatoire. Il ne génère rien chez l’utilisateur et ne change ni les interactions, ni les trois
presets, ni les sept familles d’animations.

**Pipeline proposé :**
`[Contrat d’export validé par le porteur en BETA-US-020, 2026-10-21 ; génération locale de repli non activée]`

1. Décrire chaque personnage par une palette explicite, une grille de pixels/couches et des poses clés versionnées.
   Produire les frames par poses et transformations contrôlées (déplacement, clignement, oscillation, expression), sans
   génération aléatoire non maîtrisée.
2. Utiliser un petit générateur local déterministe, de préférence avec l’outillage .NET déjà présent. BETA-US-019 fixe
   les versions, prérequis et commandes réellement testés sous Windows ; aucune installation ni faisabilité n’est
   déclarée acquise ici.
3. Exporter des frames PNG RGBA transparentes et un manifeste JSON versionné selon le contrat v1.0.0 approuvé dans
   BETA-US-020 ; un export Atelier peut être normalisé avant intégration. Le manifeste décrit version du contrat,
   identifiants stables de preset et d’animation, dimensions logiques, chemins/ordre des frames, durée positive de
   chaque frame en millisecondes et boucle. Dimensions, échelle et nombre de frames sont fixés au storyboard ; le
   lecteur WPF ne dépend pas du logiciel d’auteur.
4. Conserver sources éditables, scripts/recettes de la voie retenue, versions des outils, commande de régénération,
   exports et inventaire de provenance/licences dans le dépôt. Une régénération propre vérifie pixels décodés et
   métadonnées, sans exiger l’identité binaire d’un encodage PNG.
5. Produire les trois presets à partir de la planche et des séquences approuvées dans BETA-US-020. Des transformations
   d’un dessin ne remplacent pas les réactions prévues : aucun placeholder, avatar alpha recyclé ou état manquant ne
   vaut une validation artistique.

**Décision de bascule :** le constat de BETA-US-019 nomme le blocage (exécution/build d’Atelier, export WPF
inutilisable, non-reproductibilité ou droits incompatibles), les essais/versions, le résultat, la décision du porteur,
sa date et la voie retenue. L’absence de binaire Windows ne suffit pas seule à déclarer Atelier impossible si un
environnement d’auteur compatible est disponible. L’accord de principe sur ce plan B ne vaut pas activation.

**Sorties du jalon :** Atelier qualifié ; ou repli autorisé puis qualifié ; ou blocage explicite. Seules les deux
premières sorties débloquent BETA-US-020 et la production. La voie non retenue est indiquée non applicable, pas
artificiellement « réussie ».

---

## 4. Context and Decisions

### Executor Profile

| Field                    | Value                                                                              |
|--------------------------|------------------------------------------------------------------------------------|
| Executor type            | Ingénieur WPF/.NET et créateur d’assets pixel art                                  |
| Domain familiarity       | Moyenne : comportement du compagnon défini en partie par la spécification alpha 02 |
| Codebase familiarity     | À acquérir en examinant les fenêtres/contrôles WPF existants et les états Core     |
| Available for questions? | Oui — choix produit au porteur ; décisions d’intégration au responsable technique  |

### Glossary

| Term                 | Definition                                                                                                                                                                                                    | Why non-obvious                                                                                                  |
|----------------------|---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|------------------------------------------------------------------------------------------------------------------|
| Cadence globale      | Attente après la fin d’une série planifiée avant la suivante, valeur initiale 10 minutes, réglable en minutes entières à partir de 1, sans maximum métier ; le nombre X de questions est défini dans la [spécification 08](08-beta-ui-ux.md). | Ce compteur peut être contourné par une demande manuelle unique, distincte du clic sur une invitation planifiée. |
| Carte admissible     | Carte nouvelle ou dont l’échéance de répétition est atteinte.                                                                                                                                                 | Une demande immédiate ne rend pas admissible une carte dont l’échéance est future.                               |
| Invitation de retour | État visuel compact de l’avatar au bord de l’écran, avec un texte invitant à revenir à la révision ; elle n’expose pas la question avant le clic.                                                             | Distingue le rappel de la présentation de la question.                                                           |
| Preset               | Variante de personnage intégralement dessinée/livrée, sélectionnée comme un ensemble.                                                                                                                         | N’implique pas l’édition indépendante des couleurs ou des vêtements.                                             |
| Atelier              | Outil local et headless du dépôt `marmikshah/atelier`, utilisé ici comme chaîne d’auteur/export d’assets, pas comme fonctionnalité embarquée.                                                                 | Son interface de création et son binaire ne sont pas inclus dans l’expérience Certif Buddy.                      |
| Plan B               | Création locale déterministe de sprites et animations par scripts, à activer par le porteur après constat de blocage Atelier.                                                                                 | Une alternative d’auteur, pas un mode dégradé visible par l’utilisateur.                                         |

### Decisions Already Made

| #      | Decision                                                                                                                                                                                                                             | Rationale                                                                                                                                                                      | Date       | Annotation                                                  |
|--------|--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|------------|-------------------------------------------------------------|
| D-AV-1 | Avatar masquable entre les questions ; quand une question planifiée devient due, l’avatar apparaît sur un côté avec une invitation ; cliquer restaure l’avatar et montre la question.                                                | Comportement confirmé par le porteur.                                                                                                                                          | 2026-10-20 | `[Validated]`                                               |
| D-AV-2 | Une interaction volontaire avec l’avatar peut demander une question immédiatement, en contournant seulement la cadence globale et en respectant l’admissibilité individuelle.                                                        | Évite de répéter trop tôt une carte et garde la répétition espacée cohérente.                                                                                                  | 2026-10-20 | `[Validated — porteur]`                                     |
| D-AV-3 | Atelier est prioritaire pour générer les assets pendant le développement ; en cas de blocage documenté, le porteur peut activer la génération locale par scripts. L’application affiche uniquement les exports de la voie qualifiée. | Évite un blocage d’outillage sans ajouter de dépendance runtime ni réduire le périmètre visuel.                                                                                | 2026-10-21 | `[Validated — porteur ; complète le choix du 2026-10-20]`   |
| D-AV-4 | La page Avatar propose des presets ; la direction générale est un compagnon pixel art dans une interface d’application moderne.                                                                                                      | Sélection confirmée par le porteur.                                                                                                                                            | 2026-10-20 | `[Validated — porteur]`                                     |
| D-AV-5 | Inclure repos, déplacement, apparition/disparition, demande, réflexion, célébration et sommeil/pause.                                                                                                                                | Liste confirmée par le porteur.                                                                                                                                                | 2026-10-20 | `[Validated — porteur]`                                     |
| D-AV-6 | La beta contient exactement trois presets.                                                                                                                                                                                           | Nombre confirmé par le porteur ; les concepts visuels sont à valider sur une planche.                                                                                          | 2026-10-20 | `[Validated — porteur]`                                     |
| D-AV-7 | Un clic bref sur le compagnon déclenche une demande immédiate ; un mouvement dépassant le seuil système Windows le déplace.                                                                                                          | Le geste reste utilisable sans supprimer le glisser-déposer alpha.                                                                                                             | 2026-10-20 | `[Validated — porteur]`                                     |
| D-AV-8 | La mascotte alpha n’est pas conservée : les trois presets beta sont de nouveaux personnages, de meilleure qualité, sans dérivation de l’avatar alpha.                                                                                | Demande du porteur.                                                                                                                                                            | 2026-10-21 | `[Validated — porteur]`                                     |
| D-AV-9 | Atelier 0.2.0, exécuté sous WSL2 sur le poste d’auteur, est la chaîne d’auteur qualifiée ; le plan B par scripts locaux est non applicable.                                                                                          | Démonstrateur transparent et animé régénéré hors réseau puis affiché dans WPF Windows en BETA-US-019 ; procédure dans [tools/avatar-assets](../tools/avatar-assets/README.md). | 2026-10-21 | `[Validated — porteur, sur preuves techniques BETA-US-019]` |
| D-AV-10 | Un quatrième preset `preset-sun` (Soleil) est ajouté d’après l’image fournie par le porteur : flottement vertical en repos et déplacement, apparition/disparition en pétales rouges et blancs, bulle « Wooo » en réflexion et « Weee » en célébration. Remplace D-AV-6 (quatre presets). | Demande du porteur ; produit par la même chaîne Atelier (contrat v1.0.0 inchangé) ; migration de schéma v12 pour accepter le nouvel identifiant. | 2026-10-28 | `[Validated — porteur]` |
| D-AV-11 | Trois presets animaux sont ajoutés : `preset-cat` (Chat), `preset-dog` (Chien) et `preset-panda` (Panda), soit sept presets. La page Avatar les présente sur une grille de trois colonnes. | Demande du porteur ; mêmes huit animations et même chaîne Atelier ; migration de schéma v13 pour accepter les nouveaux identifiants. | 2026-10-28 | `[Validated — porteur]` |
| D-AV-12 | Le preset `preset-sun` s’affiche « Esquie » (identifiant inchangé). Uniquement lorsqu’Esquie est le preset appliqué, les boutons d’autoévaluation deviennent « Wooo » (À revoir), « Whooo-Wheee » (Difficile), « Wheee-Whooo » (Correct) et « Wheee » (Facile), « Mettre en pause » devient « Perfectionner l’art de la sieste » et « Reprendre l’assistant » devient « Réveiller Esquie ». Les libellés des statistiques restent inchangés. | Demande du porteur ; libellés propres à un preset déclarés dans `UiText`, appliqués dès la confirmation du choix, sans migration de schéma. | 2026-10-28 | `[Validated — porteur]` |
| D-AV-13 | Un preset `preset-gibbon` (Gibbon : anneau facial crème, longs bras, sans queue, effets en bananes) est ajouté, soit huit presets. | Demande du porteur ; même chaîne Atelier ; migration de schéma v14 pour accepter le nouvel identifiant. | 2026-10-28 | `[Validated — porteur]` |
| D-AV-14 | En pause volontaire, le clic peut lancer une question ponctuelle sans reprendre l’assistant ; la demande et la réaction au résultat sont animées normalement, puis le compagnon retourne au sommeil. En révision infinie, il reste éveillé entre les questions et retourne au sommeil à l’arrêt du mode. La croix masque la question sans la finaliser; un clic compagnon rouvre la même question. Les pauses de protection restent bloquantes. | Préserve la pause, permet une demande ponctuelle et conserve le contexte lors du masquage d’une question. | 2026-11-18 | `[Confirmé par le porteur]` |
| D-AV-15 | Un preset `preset-chameleon` (Caméléon : jeune caméléon vert qui grimpe sur une branche fixe à 70°, tête de face penchée, tête de profil pour le sommeil, couleurs 60-30-10) est ajouté, soit neuf presets. | Demande du porteur ; mêmes huit animations et même contrat ; migration de schéma v28 qui reconstruit `app_settings` depuis sa définition stockée pour accepter le nouvel identifiant. | 2026-11-30 | `[Validated — porteur]` |
| D-AV-16 | Le preset `preset-cat` est redessiné : chat gris charbon assis de trois-quarts, tête de face, yeux noirs sur blanc, pattes séparées par le plastron blanc, sans accessoire ; pour `move`, le chat marche sur 4 pattes en séquence latérale, queue dressée, tête de trois-quarts vers la droite (l'application retourne l'image selon le sens) ; couleurs 60-30-10 (pelage `#6b6d78`, blanc `#f5f2ec`, nez `#f2a0b0`). | Demande du porteur ; même identifiant, mêmes huit animations et même contrat ; aucune migration de schéma. | 2026-12-02 | `[Validated — porteur]` |

### Dependencies

| #     | Dependency                                                      | Type                      | Status                                                                                          | Owner                                           | Blocker?   |
|-------|-----------------------------------------------------------------|---------------------------|-------------------------------------------------------------------------------------------------|-------------------------------------------------|------------|
| DEP-1 | Chaîne d’auteur qualifiée : Atelier ou scripts locaux autorisés | Outil créatif / technique | Qualifiée le 2026-10-21 : Atelier 0.2.0 sous WSL2 (BETA-US-019, D-AV-9) ; plan B non applicable | Responsable technique ; porteur pour la bascule | No — levée |
| DEP-2 | Export(s) du personnage et animations pixel art                 | Design / données          | À produire ; inventaire et formats à approuver                                                  | Artiste / responsable des assets                | Yes        |
| DEP-3 | États du compagnon et règles de révision de la spécification 02 | Technique / métier        | Existent dans le produit alpha ; vérifier le raccord avec masquage/rappel                       | Équipe d’implémentation                         | Yes        |
| DEP-4 | Paramètres locaux pour l’identifiant de preset sélectionné      | Persistance               | SQLite local déjà utilisé pour les réglages ; schéma à vérifier/faire évoluer                   | Équipe d’implémentation                         | No         |

### Constraints

| #   | Constraint                                                                                                                              | Type              | Source                                                |
|-----|-----------------------------------------------------------------------------------------------------------------------------------------|-------------------|-------------------------------------------------------|
| C-1 | Certif Buddy cible Windows, WPF, et doit continuer à fonctionner hors réseau.                                                           | Technique/produit | `[Validated — spécifications alpha]`                  |
| C-2 | Le compagnon ne doit pas voler le focus ni intercepter les interactions avec les fenêtres sous-jacentes hors de ses zones interactives. | UX/sécurité       | `[Validated — spécifications 02 et 04]`               |
| C-3 | Les assets finaux sont des ressources locales livrées avec l’application.                                                               | Déploiement       | `[Validated — choix Atelier comme outil de création]` |
| C-4 | L’interface reste bilingue FR/EN ; les textes d’invitation et d’indisponibilité sont localisés.                                         | Localisation      | `[Validated — décision alpha]`                        |

### Stakeholders

| Role            | Name                    | Involvement                                                                 |
|-----------------|-------------------------|-----------------------------------------------------------------------------|
| Decision owner  | Porteur du projet       | Valide le flux de rappel et le contenu des presets                          |
| Technical lead  | À désigner par l’équipe | Qualifie la voie Atelier ou scripts locaux vers WPF et consigne les preuves |
| Art owner       | À désigner              | Produit et valide les assets et animations                                  |
| QA / validation | À désigner par l’équipe | Vérifie transitions, minuteur, focus et rendu multi-écran                   |

---

## 5. Failure Conditions

| #    | Type                  | Assumption at Risk                                                                                                                | Deviation Signal                                                                                                                       | Escalation Action                                                                                                                                                                   | Severity |
|------|-----------------------|-----------------------------------------------------------------------------------------------------------------------------------|----------------------------------------------------------------------------------------------------------------------------------------|-------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|----------|
| FC-1 | External dependency   | Atelier peut produire des exports reproductibles et distribuables lisibles dans WPF.                                              | Exécution/build bloqué, export inutilisable, droits incompatibles ou absence de démonstrateur après la timebox de 4 h.                 | **STOP** la production finale ; documenter les preuves et faire décider le porteur selon AC-9. S’il autorise le plan B, qualifier les scripts locaux avant de débloquer les assets. | Major    |
| FC-2 | Process / Temporal    | Le calendrier alpha peut continuer pendant que l’avatar est masqué et déclencher un rappel unique au prochain créneau admissible. | Masquer l’avatar met implicitement le minuteur en pause, crée des sollicitations répétées, ou saute une échéance sans invitation.      | **STOP** les changements de visibilité ; vérifier les transitions avec horloge contrôlée et corriger sans modifier l’absence de rattrapage alpha.                                   | Major    |
| FC-3 | UX / Interaction      | Le geste de demande immédiate peut coexister avec le déplacement par glisser-déposer du compagnon.                                | Un clic déplace l’avatar, un drag ouvre une question, ou l’utilisateur ne peut plus déclencher l’une de ces actions de manière fiable. | **STOP** la validation du geste ; faire confirmer par le porteur un bouton/zone dédiée ou une règle clic-versus-glisser, puis retester les deux actions.                            | Major    |
| FC-4 | Process / Integration | La voie de repli autorisée peut produire les assets attendus.                                                                     | Démonstrateur non reproductible, manifeste invalide, rendu incorrect, provenance non établie ou planche rejetée.                       | **STOP** la branche assets et soumettre au porteur preuves et replanification. Ne pas choisir un troisième outil, réduire les animations ou déclarer l’US terminée sans décision.   | Major    |

**Worst Misinterpretation Test:** « Demander une question immédiatement » pourrait être interprété comme forcer la
répétition d’une carte dont l’échéance est future ; AC-3 exclut ce comportement. « Apparaît sur un côté » signifie dans
la zone de travail visible du moniteur actif, sans passage au-dessus d’un écran sécurisé ni vol de focus. L’avatar
masqué ne doit pas suspendre le minuteur.

---

## 6. Ambiguity Audit

| #     | Ambiguity Type      | Question an Executor Would Ask                                                                               | Resolution                                                                                                                                                                                                                                                                          | Confidence |
|-------|---------------------|--------------------------------------------------------------------------------------------------------------|-------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|------------|
| AMB-1 | Interaction         | Comment distinguer un clic de demande immédiate du glisser-déposer déjà utilisé pour déplacer le compagnon ? | Résolu : un clic bref déclenche la demande ; un déplacement qui dépasse le seuil système de glisser-déposer repositionne le compagnon. `[Validated — porteur, 2026-10-20]`                                                                                                          |
| AMB-2 | Scope / Design      | Combien de presets faut-il livrer ?                                                                          | Résolu : exactement trois presets ; concepts visuels approuvés sur la planche avant production finale. `[Validated — porteur, 2026-10-21]`                                                                                                                                          |
| AMB-3 | Temporal / Visual   | Les animations ont-elles des durées, boucles ou variantes imposées ?                                         | Résolu : 7 familles (8 IDs), transitions, priorités, frames, durées, concepts et contrat v1.0.0 approuvés par le porteur le 2026-10-21 dans le [storyboard BETA-US-020](avatars/BETA-US-020-storyboard.md).                                                                         |
| AMB-4 | External dependency | Que faire si Atelier est inutilisable ?                                                                      | Résolu : Atelier qualifié le 2026-10-21 sous WSL2 ; versions, commandes, formats et contraintes dans [tools/avatar-assets](../tools/avatar-assets/README.md). Le repli par scripts reste le recours documenté si Atelier devenait inutilisable, après constat et accord du porteur. | H          |

**Zero-Question Score:** 0 décision du porteur en suspens pour BETA-US-020. La chaîne d’auteur Atelier est qualifiée
(AMB-4) ; le choix et l’autorité de bascule du plan B sont résolus. La production finale reste dans
BETA-US-021/022/023.<br>
**Spec status:** Draft — les concepts, le contrat et les transitions sont approuvés ; la production des presets et leur
validation de rendu restent à réaliser.

---

## 7. Implementation Guidance

### Suggested Approach

- Modéliser explicitement les états visible, masqué, invitation, question, pause et animation transitoire ; empêcher
  deux fenêtres/questions simultanées.
- Distinguer le clic du déplacement à l’aide des seuils système Windows `SystemParameters.MinimumHorizontalDragDistance`
  et `SystemParameters.MinimumVerticalDragDistance` : un geste en dessous des seuils est un clic, au-delà le compagnon
  est déplacé.
- Maintenir séparément les deux règles de temps : le déclenchement planifié respecte cadence globale et admissibilité ;
  la demande volontaire contourne uniquement la cadence.
- Définir un contrat d’assets versionné (preset, animation, séquence/cadres, taille logique, transparence, durée et
  boucle) puis vérifier les exports avant intégration.
- Garder les sources/recettes Atelier ou les grilles, palettes et scripts de repli, ainsi que les exports reproductibles
  et leur provenance dans le dépôt ; aucun outil d’auteur n’entre dans le runtime.
- Respecter les mécanismes de pause, verrouillage, fermeture, multi-écran, zone de travail et absence de focus définis
  dans les spécifications alpha.

### Known Risks

| Risk                                                                                               | Likelihood | Impact | Mitigation                                                                                                                    |
|----------------------------------------------------------------------------------------------------|------------|--------|-------------------------------------------------------------------------------------------------------------------------------|
| Le binaire/outillage Atelier documenté ne fonctionne pas dans l’environnement d’auteur disponible. | M          | H      | Spike timeboxé, preuves, puis repli local uniquement après accord du porteur.                                                 |
| Le format animé exporté n’est pas lu nativement par le contrôle WPF.                               | M          | M      | Valider un format d’export et son lecteur hors réseau avant livraison.                                                        |
| Les scripts produisent des animations techniquement valides mais visuellement insuffisantes.       | M          | H      | Valider concepts et storyboard, puis chaque séquence à la taille cible ; aucune réduction de qualité implicite liée au repli. |
| Le clic et le déplacement sont confondus.                                                          | M          | H      | Implémenter et tester le seuil système de différenciation clic/drag.                                                          |

### Milestones / Checkpoints

| #   | Milestone                           | Checkpoint Criteria                                                                                                                                                                                                                    | Estimated Effort                                |
|-----|-------------------------------------|----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|-------------------------------------------------|
| M-1 | Qualification de la chaîne d’auteur | Atelier en premier (4 h maximum avant décision) ; si bloqué, décision du porteur puis qualification du repli local. Sprite et animation reproductibles visibles dans WPF Windows sans outils d’auteur au runtime ; sinon jalon bloqué. | S pour chaque essai ; replanifier si nécessaire |
| M-2 | Modèle d’états et interactions      | Masquage, invitation, demande immédiate et absence de question simultanée passent avec horloge contrôlée.                                                                                                                              | M                                               |
| M-3 | Presets et animations               | Chaque preset dispose de toutes les séquences requises ; sélection persistée ; aucun état ne modifie la répétition.                                                                                                                    | M                                               |
| M-4 | Validation UX                       | Clic/drag, focus, multi-écran, pause et invitation localisée FR/EN validés.                                                                                                                                                            | M                                               |

---

## Open Tensions

Le jalon M-1 est atteint le 2026-10-21 : Atelier est qualifié (D-AV-9) et le repli local, non activé, est non
applicable. Le porteur a approuvé le storyboard et le contrat BETA-US-020 le 2026-10-21 ; les nouveaux personnages ne
dérivent pas de l’avatar alpha (D-AV-8).

---

## Assumption Registry

| #   | Assumption                                                                                              | Section Underpinned | Confidence | Evidence                                                                                                                                                  | What Would Invalidate                                                                                                            |
|-----|---------------------------------------------------------------------------------------------------------|---------------------|:----------:|-----------------------------------------------------------------------------------------------------------------------------------------------------------|----------------------------------------------------------------------------------------------------------------------------------|
| A-1 | La cadence planifiée continue pendant que le compagnon est masqué.                                      | AC-1, AC-2          |     H      | La demande décrit une apparition quand une question doit être posée ; les règles alpha ne définissent pas le masquage.                                    | Le porteur veut que masquer le compagnon mette aussi les révisions en pause.                                                     |
| A-2 | Un clic de relance peut être distingué du drag avec les seuils système Windows.                         | AC-3, FC-3          |     H      | Geste confirmé par le porteur le 2026-10-20.                                                                                                              | Les essais confondent les deux gestes ou rendent le drag inaccessible.                                                           |
| A-3 | Les presets sont des variantes complètes, pas des éléments mélangeables.                                | AC-7, D-AV-4        |     H      | Le porteur a choisi une sélection d’avatars prédéfinis.                                                                                                   | Le porteur demande de combiner séparément vêtements, couleurs et accessoires.                                                    |
| A-4 | Les exports statiques/animés d’Atelier peuvent être intégrés dans une application WPF.                  | AC-5, DEP-1         |     H      | Vérifié en BETA-US-019 : spritesheet PNG RGBA normalisée en frames + manifeste, rendue pixel pour pixel par WPF de 96 à 192 dpi, sans Atelier au runtime. | Un export nécessaire aux presets finaux (autre taille, tag `pingpong`, effet) n’entre pas dans le contrat validé en BETA-US-020. |
| A-5 | Le générateur local peut reproduire le contrat et le rendu artistique attendu sans éditeur obligatoire. | AC-5, AC-9, FC-4    |     M      | `[Assumed: verify — solution de repli retenue en principe, non implémentée ; responsable technique en BETA-US-019 et porteur en BETA-US-020]`             | Échec du démonstrateur local ou rejet visuel des concepts/séquences.                                                             |

---

## Adversarial Self-Critique

### Weakness 1: Interaction de relance contre drag

- **Assumption being made:** Les seuils système distinguent suffisamment les clics brefs des déplacements voulus.
- **What happens if wrong:** L’avatar se déplace accidentellement ou les utilisateurs ne découvrent pas la relance.
- **Watch indicator:** Les essais nécessitent des clics répétés ou provoquent des déplacements involontaires.

### Weakness 2: Disponibilité de la chaîne Atelier sous Windows

- **Assumption being made:** La création peut se faire sur Windows ou via un environnement externe compatible.
- **What happens if wrong:** Le plan A est bloqué ; le plan B nécessite encore une autorisation et une preuve technique,
  pas seulement un changement de nom d’outil.
- **Watch indicator:** M-1 ne produit pas d’export reproductible ; un passage aux scripts sans décision enregistrée doit
  être refusé.

### Weakness 3: Concepts visuels des presets

- **Assumption being made:** Trois personnages distincts couvrent l’attente de personnalisation beta.
- **What happens if wrong:** Le nombre convient mais les personnages ou leur diversité ne correspondent pas au public
  visé.
- **Watch indicator:** Le porteur rejette la planche des trois concepts avant production finale.

---

## Revision Triggers

| # | Trigger                                                                                      | Affected Section                                             | Why                                                                                                                                      |
|---|----------------------------------------------------------------------------------------------|--------------------------------------------------------------|------------------------------------------------------------------------------------------------------------------------------------------|
| 1 | Le porteur demande que la relance puisse afficher une carte avant son échéance individuelle. | §2, §3 AC-3, §4 D-AV-2, §5                                   | Cela change les règles de répétition, l’historique et les métriques alpha.                                                               |
| 2 | Le spike Atelier échoue ou le repli est autorisé puis échoue aussi.                          | §2 tensions, §3 AC-5 et AC-9, §4 DEP-1, §5 FC-1/FC-4, §7 M-1 | Consigner la décision et la voie retenue ; si les deux voies sont bloquées, replanifier avec le porteur plutôt que réduire le périmètre. |
| 3 | Le porteur demande des éléments personnalisables plutôt qu’un choix de presets.              | §2 X-2, §3 AC-7, §4 D-AV-4                                   | Le modèle des ressources, l’interface et les tests doivent être étendus.                                                                 |

---

## Appendix

### Références

- [Dépôt Atelier](https://github.com/marmikshah/atelier) — README consulté le 2026-10-20 ; outil pixel art hors ligne et
  headless, exports image/spritesheet/animations, version annoncée 0.2, releases documentées macOS/Linux.
- [02 — Assistant de révision](02-assistant-revision.md)
- [04 — Architecture locale et confidentialité](04-architecture-locale.md)
- [08 — Beta UI/UX](08-beta-ui-ux.md)
