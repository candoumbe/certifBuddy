# Specification: Beta — navigation, gestion et statistiques

> **Spec type:** Product/feature  
> **Load-bearing frameworks:** F1 (outcome), F2 (acceptance criteria), F3 (scope), F4 (executor context) |
> **Supporting:** F5 (failure conditions), F6 (ambiguity audit)  
> **Date:** 2026-10-21 | **Author:** Copilot avec le porteur de projet | **Decision owner:** porteur de projet  
> **Statut:** Prêt pour implémentation, sous réserve de la qualification des assets avatar (Atelier ou repli local
> autorisé) et de la validation graphique des maquettes.  
> **Zero-Question Score:** 0 question produit sans résolution.

---

## How to Read This Spec

| Rôle                  | À lire en priorité                                            | À consulter si nécessaire                         |
|-----------------------|---------------------------------------------------------------|---------------------------------------------------|
| Ingénieur / exécutant | §1 Outcome, §2 Scope, §3 Acceptance Criteria, §4 Dependencies | §5 Failure Conditions, §7 Implementation Guidance |
| QA / test             | §3 Acceptance Criteria, §5 Failure Conditions                 | §2 Scope                                          |
| Designer              | §1 Outcome, §2 Scope, §3 AC-1 à AC-8                          | §6 Ambiguity Audit                                |
| Porteur / décideur    | §1 Outcome, §2 Scope, Open Tensions, Assumption Registry      | §3 Acceptance Criteria                            |

## Notation Key

- `[Validated]` : confirmé par le porteur à la date indiquée ; à appliquer.
- `[Assumed: verify]` : proposition de cadrage ; à faire valider avant l’implémentation concernée.
- `[Unknown: TBD by porteur before implementation]` : choix manquant qui bloque la version finale de la spécification.
- **H/M/L** : confiance dans une hypothèse (H élevée, M moyenne, L faible).
- **Score AC 0–3** : 0 non testable, 1 exige du contexte externe, 2 testable par un tiers à l’aide de la spec, 3
  vérifiable de façon binaire.
- Les liens vers les spécifications alpha indiquent les règles métier à préserver, sauf changement indiqué ici.

---

## 1. Outcome Statement

**After this spec is executed:** Depuis une fenêtre principale à cinq espaces identifiables, l’utilisateur peut
démarrer ou interrompre ses révisions, régler leur cadence et le nombre de questions par série, gérer ses paquets et
leurs questions, consulter des statistiques graphiques, personnaliser l’avatar et régler la langue et la pause Teams.

**Verification method:** Exécuter les parcours de l’AC-1 à l’AC-10 sur Windows, puis fermer et rouvrir l’application
pour vérifier la persistance des changements.

**Outcome rubric score:** 3 — les cinq espaces, leurs actions principales et leurs états observables sont définis et
vérifiables.

---

## 2. Scope: Une interface de bureau cohérente, sans étendre le produit local

### Lien Autres ressources

La navigation propose « Autres ressources » immédiatement sous « Avatar », avant « Options ».
Une icône de lien externe et une infobulle annoncent l’ouverture du
[wiki Certifications](https://dev.azure.com/exakis-lyn-log-net/Exakis%20-%20Collectif%20Industrialisation%20et%20Amelioration/_wiki/wikis/Exakis%20-%20CIA%20Wiki/53/Certifications)
dans le navigateur par défaut. Ce lien ne change pas la page active dans l’application.
Il est accessible au clavier (Alt+R), localisé FR/EN et signale explicitement tout échec d’ouverture.

### IN Scope

| #   | Capability                      | Description                                                                                                                                                              | Acceptance Criteria     |
|-----|---------------------------------|--------------------------------------------------------------------------------------------------------------------------------------------------------------------------|-------------------------|
| S-1 | Accueil et contrôle de révision | État, paquet actif, cadence, nombre de questions par série, action de démarrage ou d’interruption/désactivation et état de la prochaine série visibles depuis l’accueil. | AC-1, AC-2, AC-3, AC-10 |
| S-2 | Navigation                      | Accès depuis la fenêtre principale aux espaces Accueil, Paquets & questions, Statistiques, Avatar et Options (langue, thème et pause Teams).                                    | AC-1                    |
| S-3 | Gestion de paquets et cartes    | Conserver l’import existant et ajouter les opérations directes sur les questions-réponses d’un paquet.                                                                   | AC-4, AC-5              |
| S-4 | Statistiques graphiques         | Préserver les indicateurs alpha et ajouter l’évolution temporelle des révisions ainsi que la répartition des autoévaluations.                                            | AC-6, AC-7              |
| S-5 | Cohérence de l’interface        | Interface Windows WPF bilingue FR/EN, avec un style d’application moderne qui intègre le compagnon pixel art.                                                            | AC-8, AC-9              |

### OUT of Scope

| #   | Excluded Capability                                                                         | Rationale                                                                                    | Where/When Addressed                         |
|-----|---------------------------------------------------------------------------------------------|----------------------------------------------------------------------------------------------|----------------------------------------------|
| X-1 | Version Web, mobile, macOS ou Linux                                                         | La cible confirmée reste Windows/WPF.                                                        | Hors beta ; décision distincte requise.      |
| X-2 | Comptes, partage de paquets, synchronisation, sauvegarde cloud ou télémétrie                | L’application reste locale et personnelle.                                                   | Explicitement hors périmètre produit.        |
| X-3 | Création de QCM, réponses libres évaluées automatiquement ou génération de questions par IA | Le modèle de carte actuel reste question/réponse textuelle.                                  | Spécification distincte si besoin ultérieur. |
| X-4 | Analyses prédictives de réussite à une certification                                        | Les statistiques reflètent les sollicitations et autoévaluations, pas la maîtrise objective. | Hors beta.                                   |
| X-5 | Thèmes visuels entièrement configurables et éditeur de disposition des pages                | Seuls les thèmes clair et sombre du Magellan Design System sont proposés (Système par défaut). | Hors beta.                                   |

### Scope Dependencies

- Les contrôles partagés et l'indicateur de focus WPF par défaut n'affichent plus
  de cadre de focus. Le focus reste actif pour la saisie, la navigation clavier
  et la sauvegarde à la sortie des champs. Les états sélectionnés, survolés et
  invalides restent visibles. Ce choix rend le repérage du focus moins accessible
  pour les utilisateurs qui naviguent uniquement au clavier.
- Dans Réglages, les champs de cadence, d'horaires et de report sont enregistrés
  automatiquement à la sortie du champ, uniquement si leur formulaire est valide.
  La frappe seule ne persiste rien. Un changement de mode, un ajout ou une suppression
  d'horaire est enregistré si la configuration résultante est valide. Les saisies
  invalides restent visibles avec un message localisé et ne remplacent pas la
  configuration enregistrée. La liste affichée n'est pas reconstruite après sauvegarde.
  Le choix d'avatar est enregistré et appliqué dès sa sélection ; un échec conserve
  l'avatar actif et rétablit sa sélection. Ces réglages n'ont plus de boutons
  Enregistrer, Appliquer ou Annuler.
- Les aperçus d'avatars utilisent des cases carrées fixes de 162 × 162 unités WPF,
  avec retour à la ligne automatique selon la largeur disponible (quatre cases
  par ligne à la largeur habituelle). Le panneau global des réglages n'a ni
  contour ni marge latérale laissant apparaître le fond. `[Validated — 2026-11-09]`
- La Bibliothèque est accessible par un bouton dans « Paquets & questions », et non
  dans la navigation latérale. Ce bouton ouvre une fenêtre dédiée avec recherche,
  aperçu des cartes et téléchargement. Les paquets ajoutés actualisent la liste de
  la fenêtre principale ; le catalogue fourni reste chargé une seule fois en
  arrière-plan pour la session. `[Validated — 2026-11-09]`
- La page Paquets & questions affiche uniquement les paquets et leurs actions (import, renommage,
  suppression, activation pour les révisions). Le bouton « Gérer les questions » ouvre une fenêtre
  dédiée au paquet sélectionné, sans modifier le paquet actif. Cette fenêtre permet de consulter,
  ajouter, modifier et supprimer les questions ; les compteurs et statistiques sont actualisés après
  chaque changement. `[Validated — 2026-10-23]`
- Les actions renommer, supprimer, utiliser pour les révisions et gérer les questions sont intégrées à
  chaque ligne de paquet, visibles au survol ou au focus clavier. Elles ciblent toujours le paquet de
  leur ligne, même si un autre paquet est sélectionné. Le renommage ouvre une boîte de dialogue ;
  la zone d'actions sous la liste est supprimée pour agrandir celle-ci. `[Validated — 2026-10-23]`

- La création et la modification de cartes dépendent du modèle local existant, limité au texte de question et de
  réponse, avec explication, langue et tags facultatifs. `[Validated — spécifications 01 et 07]`
- Les graphiques dépendent de la persistance locale des événements et horodatages de révision.
  `[Validated — spécification 03]`
- La page Avatar et les interactions avec le compagnon sont détaillées dans la [spécification 09](09-beta-avatar.md). La
  présente spécification ne redéfinit pas son cycle de vie.

### Open Scope Tensions

La beta remplace explicitement la règle alpha « une question puis un intervalle complet » par « jusqu’à X questions
consécutives, puis un intervalle complet ». Les délais individuels de répétition et l’absence de rattrapage restent
inchangés. La règle beta prévaut pour les séries ; les validations de données et de faisabilité technique restent des
tâches d’implémentation.

---

## 3. Acceptance Criteria

| #     | Type                              | Criterion                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                              | Score | Annotation                                                                                                             |
|-------|-----------------------------------|----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|:-----:|------------------------------------------------------------------------------------------------------------------------|
| AC-1  | Behavioral                        | La fenêtre principale donne accès à cinq espaces nommés Accueil, Paquets & questions, Statistiques, Avatar et Options. Chaque espace peut être ouvert depuis la navigation principale et indique visuellement l’espace actif. Les Options regroupent la langue et la pause automatique pendant les réunions Teams Windows, activée par défaut. |   3   | `[Validated — structure initiale du 2026-10-20, ajout Options le 2026-10-23]` |
| AC-2  | Behavioral                        | L’accueil affiche le paquet sélectionné, l’état du planificateur (arrêté ou actif), la cadence configurée et l’action valide pour démarrer ou interrompre les révisions. « Interrompre » désactive le planificateur sans effacer le paquet ni les préférences ; si une question est ouverte, elle est fermée et enregistrée une seule fois comme « sans résultat ». Un démarrage manuel le réactive et applique la règle alpha de présentation immédiate lorsqu’une carte est admissible. Le changement est visible sans changer de page.                                                                                                                                                                                                                                              |   3   | `[Validated — choix du porteur, 2026-10-20 ; règle immédiate D-16]`                                                    |
| AC-3  | Edge case                         | L’accueil permet de régler séparément l’intervalle Y (10 minutes par défaut, entier supérieur ou égal à 1, sans maximum métier) et le nombre X de questions par série (1 par défaut, entier supérieur ou égal à 1, sans maximum métier). Pour chacun des réglages, une saisie vide, non entière, nulle ou négative est refusée avec un message localisé et ne remplace pas le dernier réglage valide ; seule la limite technique de stockage de Y (35 791 394 minutes) peut également entraîner un refus. Les deux valeurs persistent après redémarrage ; une installation alpha sans réglage X utilise 1. Aucun plafond arbitraire, troncage ou débordement silencieux de X ou de Y n’est autorisé.                                                                                                                                                                                     |   3   | `[Validated — D-8 et demande du porteur, 2026-10-21]`                                                                  |
| AC-4  | Behavioral                        | La page Paquets & questions liste les paquets locaux et permet de conserver les parcours existants d’import, sélection, renommage et suppression confirmée. La suppression d’un paquet continue de supprimer ses cartes et son historique associé, conformément au comportement alpha.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                 |   3   | `[Validated — spécifications 01 et 03]`                                                                                |
| AC-5  | Behavioral                        | Pour un paquet existant, l’utilisateur peut créer, modifier et supprimer une carte contenant une question et une réponse, ainsi que modifier ses champs facultatifs explication, langue et tags. Un enregistrement valide persiste après redémarrage ; modifier une carte conserve son identifiant et son état de répétition. Une suppression confirmée supprime la carte et tout son historique associé.                                                                                                                                                                                                                                                                                                                                                                              |   3   | `[Validated — champs et règle de suppression confirmés par le porteur, 2026-10-20]`                                    |
| AC-6  | Behavioral                        | La page Statistiques affiche les compteurs alpha par paquet et un total global non additif pour les niveaux de répétition, ainsi que deux graphiques : (1) le nombre de questions présentées par période, passages et sans-résultat inclus ; (2) le nombre de réponses dans chacune des quatre catégories d’autoévaluation. La période est réglable par date de début et de fin et couvre par défaut les 30 derniers jours. Les événements sont regroupés par jour pour une période de 30 jours au plus, par semaine pour une période de 31 à 180 jours, puis par mois au-delà ; les jours calendaires suivent le fuseau local de l’appareil.                                                                                                                                          |   3   | `[Validated — période et granularité confirmées par le porteur, 2026-10-20 ; séries alignées sur les métriques alpha]` |
| AC-7  | Edge case                         | Sans paquet sélectionné, sans événement de révision ou sans données pour la période affichée, la page conserve ses titres et filtres, affiche un état vide explicite et ne dessine pas de données inventées ou de valeurs négatives.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                   |   3   | `[Validated — exigence UX de la spécification beta]`                                                                   |
| AC-8  | Non-behavioral                    | Les quatre espaces et les contrôles de révision sont disponibles en français et en anglais. Les éléments interactifs peuvent recevoir le focus clavier et leur état actif ou erreur n’est pas indiqué par la couleur seule. Le contraste atteint au moins 4,5:1 pour le texte courant et 3:1 pour le grand texte et les composants graphiques.                                                                                                                                                                                                                                                                                                                                                                                                                                         |   3   | `[Validated — porteur a confirmé WCAG 2.1 AA, 2026-10-20]`                                                             |
| AC-9  | Negative                          | Les pages et graphiques ne transmettent ni question, ni réponse, ni historique, ni préférence vers un service distant ; elles n’ajoutent aucun compte, partage, prédiction de réussite ou génération automatique de contenu.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                           |   3   | `[Validated — produit local et personnel]`                                                                             |
| AC-10 | Behavioral / Edge case / Negative | Une série planifiée présente au plus X cartes distinctes du paquet actif, une seule à la fois. Après chaque autoévaluation ou « Passer », la carte admissible prioritaire non encore présentée dans cette série est proposée sans attendre Y minutes. La série se termine après X présentations ou dès qu’il n’existe plus de carte admissible non présentée ; elle n’attend pas d’en réunir X et ne répète aucune carte, même passée ou redevenue admissible. Le prochain intervalle Y commence à la finalisation de la dernière question, jamais au début de la série. Aucune série ne se chevauche et aucune question manquante n’est rattrapée. Chaque question présentée conserve son événement et son résultat propres ; les questions non présentées ne créent aucun événement. |   3   | `[Validated — choix du porteur sur les séries, 2026-10-21 ; priorité alpha D-17]`                                      |

**Complexity check:** Complex (10 critères, quatre espaces d’interface cohérents ; le sous-système Avatar est séparé en
spécification 09).

**Definition of done:** AC-1 à AC-10 passent ; les maquettes sont vérifiées pour respecter les règles d’accessibilité et
les données d’essai donnent des agrégats exacts.

### Règles des séries et exemples de recette

- Les présentations successives d’une série sont une exception explicite au délai global alpha ; l’admissibilité
  individuelle et le tri par échéance puis identifiant stable restent vérifiés avant chaque présentation. Une
  autoévaluation continue de calculer l’échéance individuelle à partir de son propre instant d’enregistrement.
  `[Validated — D-10, D-17 et choix du porteur, 2026-10-21]`
- Avec X = 3 et Y = 10 minutes, une série commencée à 9 h et terminée à 9 h 04 permet la série suivante au plus tôt à 9
  h 14. Avec X = 5 et seulement 2 cartes admissibles distinctes, seules ces 2 cartes sont présentées ; il n’y a ni
  attente de 3 cartes supplémentaires ni doublon dans la série.
  `[Validated — exemples issus des réponses du porteur, 2026-10-21]`
- Un clic volontaire sur l’avatar demande toujours une seule question, même si X est supérieur à 1 ; il ne démarre pas
  une série planifiée et ne s’intercale pas dans une question déjà ouverte. Une demande manuelle finalisée suit la règle
  alpha de redémarrage du délai global. Le clic sur l’invitation de retour d’une série planifiée, lui, commence cette
  série. `[Validated — demande manuelle unique confirmée par le porteur, 2026-10-21 ; absence de chevauchement alpha]`
- « Interrompre » annule le reste de la série : la question ouverte est fermée une fois en « sans résultat » ; aucune
  question restante non présentée ne produit d’historique. Pause, veille et redémarrage ne rejouent pas le reste d’une
  série ; la reprise attend l’intervalle complet selon les règles alpha. Le verrouillage seul ne suspend pas la série ni
  le délai ; aucune fenêtre n’est affichée avant le déverrouillage.
  `[Validated — D-11, D-30 et application aux séries]`
- La fermeture de la bulle sans autoévaluation ni « Passer » termine la série et enregistre uniquement la question
  ouverte comme « sans résultat » ; elle ne force pas l’ouverture de la suivante. Le délai Y repart de cette fermeture.
  `[Validated — porteur, 2026-10-21]`
- Un changement de X pendant une série s’applique à la série suivante, sans allonger ni raccourcir celle en cours.
  `[Validated — porteur, 2026-10-21]`
- Recette obligatoire : X = 1 ; X = 3 avec au moins 3 cartes admissibles ; X supérieur au nombre de cartes
  admissibles ; « Passer » sans doublon ; carte redevenue admissible au cours d’une longue série ; interruption après la
  première question ; saisies invalides ; conservation d’une valeur élevée de X sans plafond ajouté par l’interface.
  `[Validated — vérification de AC-3 et AC-10]`

---

## 4. Context and Decisions

### Executor Profile

| Field                    | Value                                                                                              |
|--------------------------|----------------------------------------------------------------------------------------------------|
| Executor type            | Ingénieur ou agent de développement intervenant dans la solution WPF existante                     |
| Domain familiarity       | Moyenne : règles de révision documentées dans les spécifications 01 à 07                           |
| Codebase familiarity     | À acquérir en examinant la solution .NET existante                                                 |
| Available for questions? | Oui — décisions produit par le porteur ; aucun choix produit implicite n’est délégué à l’exécutant |

### Glossary

| Term                 | Definition                                                                                                                                   | Why non-obvious                                                                                                     |
|----------------------|----------------------------------------------------------------------------------------------------------------------------------------------|---------------------------------------------------------------------------------------------------------------------|
| Cadence globale      | Attente Y entre la finalisation d’une série et le début de la suivante, configurée en minutes entières (au moins 1, sans maximum métier), valeur initiale 10 minutes.       | Ne s’applique pas entre les questions d’une même série et ne remplace pas l’échéance individuelle.                  |
| Série planifiée      | Suite d’au plus X questions admissibles distinctes du paquet actif, présentées une à une ; X vaut 1 par défaut et n’a pas de maximum métier. | X est une cible, pas une condition imposant d’attendre assez de cartes ; un clic manuel demande une seule question. |
| Carte admissible     | Carte nouvelle ou dont l’échéance de répétition est atteinte.                                                                                | Une demande manuelle contourne la cadence globale mais pas cette règle.                                             |
| Sans résultat        | Question présentée puis quittée/fermée sans réponse enregistrée.                                                                             | Ce résultat n’est pas équivalent à « À revoir ».                                                                    |
| Niveau de répétition | Valeur individuelle de 0 à 5 ; le total global est une moyenne, jamais une somme.                                                            | Évite une statistique globale trompeuse.                                                                            |

### Decisions Already Made

| #         | Decision                                                                                                                                                                  | Rationale                                                                                       | Date       | Annotation                           |
|-----------|---------------------------------------------------------------------------------------------------------------------------------------------------------------------------|-------------------------------------------------------------------------------------------------|------------|--------------------------------------|
| D-BETA-1  | Maintenir une application locale Windows en WPF avec langue FR/EN.                                                                                                        | Ce sont les choix de plateforme et de langue confirmés pour le produit existant.                | 2026-10-20 | `[Validated — spécifications alpha]` |
| D-BETA-2  | Organiser l’accès produit en quatre espaces : accueil, paquets/questions, statistiques et avatar.                                                                         | Correspond aux parcours demandés pour la beta.                                                  | 2026-10-20 | `[Validated — porteur]`              |
| D-BETA-3  | Les graphiques couvrent l’évolution dans le temps et la répartition par autoévaluation ; leur période est réglable, avec 30 jours par défaut.                             | Le porteur a choisi les deux vues et la période par défaut.                                     | 2026-10-20 | `[Validated — porteur]`              |
| D-BETA-4  | L’édition directe porte sur question, réponse, explication facultative, langue et tags ; supprimer une carte supprime son historique associé après confirmation.          | Champs disponibles alignés sur le contrat JSON ; règle de suppression confirmée par le porteur. | 2026-10-20 | `[Validated — porteur]`              |
| D-BETA-5  | Depuis l’accueil, interrompre désactive le planificateur et ferme toute question ouverte en l’enregistrant une seule fois comme « sans résultat » ; démarrer le réactive. | Réponse du porteur au choix de comportement.                                                    | 2026-10-20 | `[Validated — porteur]`              |
| D-BETA-6  | Regrouper les statistiques par jour jusqu’à 30 jours, par semaine de 31 à 180 jours, puis par mois au-delà ; utiliser le fuseau local de l’appareil.                      | Granularité explicitement choisie pour préserver la lisibilité des plages longues.              | 2026-10-20 | `[Validated — porteur]`              |
| D-BETA-7  | Appliquer le contraste WCAG 2.1 AA : minimum 4,5:1 pour le texte courant et 3:1 pour le grand texte et les composants graphiques.                                         | Seuil d’accessibilité confirmé par le porteur.                                                  | 2026-10-20 | `[Validated — porteur]`              |
| D-BETA-8  | Configurer X questions par série (entier positif, 1 par défaut, sans maximum métier) et Y minutes d’attente après la fin de la série.                                     | Permettre des sessions de plusieurs questions sans changer les échéances individuelles.         | 2026-10-21 | `[Validated — porteur]`              |
| D-BETA-9  | Présenter uniquement les cartes admissibles distinctes disponibles, sans attendre X cartes ni répéter une carte dans la série ; le clic manuel reste une question unique. | Préserver la répétition espacée et distinguer la cadence planifiée de la demande volontaire.    | 2026-10-21 | `[Validated — porteur]`              |
| D-BETA-10 | Fermer la bulle termine la série en enregistrant uniquement la question ouverte comme « sans résultat » ; modifier X ne s’applique qu’à la prochaine série.               | Respecter une fermeture volontaire et éviter de changer la cible d’une série en cours.          | 2026-10-21 | `[Validated — porteur]`              |

### Dependencies

| #     | Dependency                                                                                             | Type       | Status                                                                            | Owner                        | Blocker?      |
|-------|--------------------------------------------------------------------------------------------------------|------------|-----------------------------------------------------------------------------------|------------------------------|---------------|
| DEP-1 | Solution WPF/.NET et persistance SQLite existantes                                                     | Technique  | Disponibles dans le dépôt ; vérifier les points d’entrée avant réalisation        | Équipe d’implémentation      | No            |
| DEP-2 | Événements et horodatages de révision de la spécification 03                                           | Données    | Modèle alpha documenté ; valider les données réelles utilisées par les graphiques | Équipe d’implémentation      | Yes pour AC-6 |
| DEP-3 | Vérification du regroupement temporel et des seuils WCAG 2.1 AA dans les maquettes et l’implémentation | Validation | Critères fixés ; vérification à réaliser                                          | Équipe d’implémentation / QA | No            |

### Constraints

| #   | Constraint                                                                                                               | Type                    | Source                              |
|-----|--------------------------------------------------------------------------------------------------------------------------|-------------------------|-------------------------------------|
| C-1 | L’application cible Windows et WPF ; les parcours alpha fonctionnels doivent rester utilisables.                         | Technique               | `[Validated — décisions alpha]`     |
| C-2 | Les données, réglages et statistiques restent locaux ; le fonctionnement principal ne dépend pas du réseau.              | Confidentialité/produit | `[Validated — décision alpha]`      |
| C-3 | Les traductions d’interface sont FR/EN ; les cartes importées ne sont pas traduites.                                     | Produit                 | `[Validated — décision alpha]`      |
| C-4 | Le style demandé est une interface moderne et un compagnon pixel art, pas une interface pixel art intégrale.             | Design                  | `[Validated — porteur, 2026-10-20]` |
| C-5 | Le contraste respecte WCAG 2.1 AA : 4,5:1 pour le texte courant et 3:1 pour le grand texte et les composants graphiques. | Accessibilité           | `[Validated — porteur, 2026-10-20]` |

### Stakeholders

| Role            | Name                    | Involvement                                                           |
|-----------------|-------------------------|-----------------------------------------------------------------------|
| Decision owner  | Porteur du projet       | Tranche les questions produit et valide les critères ouverts          |
| Technical lead  | À désigner par l’équipe | Vérifie la faisabilité WPF/SQLite et la compatibilité avec l’existant |
| QA / validation | À désigner par l’équipe | Vérifie les parcours, les calculs et les états vides                  |

---

## 5. Failure Conditions

| #    | Type               | Assumption at Risk                                                                                                                                                                                                         | Deviation Signal                                                                                                                                                                              | Escalation Action                                                                                                                                                                  | Severity |
|------|--------------------|----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|-----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|----------|
| FC-1 | Data               | Les événements alpha suffisent à calculer les séries temporelles et répartitions.                                                                                                                                          | Un événement n’a pas d’horodatage exploitable, ou les valeurs ne permettent pas de distinguer les quatre autoévaluations, les passages et les sans-résultat.                                  | **STOP** la définition des graphiques ; vérifier le modèle/statistiques avec le porteur. Ne pas inventer de données ni reclasser les événements.                                   | Major    |
| FC-2 | Technical          | Les opérations locales peuvent être ajoutées sans rompre les états de répétition ou les statistiques.                                                                                                                      | Une modification de carte remet l’échéance à zéro, une opération non confirmée est persistée, ou une suppression produit un état orphelin.                                                    | **STOP** la livraison de la gestion des cartes ; corriger la transaction et demander une décision sur les événements liés avant de poursuivre.                                     | Major    |
| FC-3 | UX / Process       | « Interrompre » désactive les sollicitations futures sans supprimer le réglage ou les données ; toute question ouverte est fermée avec un seul résultat « sans résultat » ; un démarrage manuel réactive le planificateur. | Une question reste ouverte, plusieurs résultats sont créés, une sollicitation future survient ou l’action efface le paquet/préférences.                                                       | **STOP** la livraison du contrôle d’accueil ; corriger l’état et vérifier par test la fermeture idempotente ainsi que l’absence de sollicitations après interruption.              | Major    |
| FC-4 | Process / Temporal | Une série enchaîne au plus X cartes admissibles distinctes, puis attend Y minutes après sa fin.                                                                                                                            | Attente entre deux questions de la série, doublon, dépassement de X, délai démarrant à la première question, plafond métier ajouté ou allocation proportionnelle à un X arbitrairement grand. | **STOP** la livraison des séries ; corriger la sélection, la validation et le minuteur. Vérifier AC-3 et AC-10 avec horloge contrôlée et sans matérialiser X questions à l’avance. | Major    |

**Worst Misinterpretation Test:** L’interruption pourrait être prise pour une pause temporaire ; AC-2 la définit comme
une désactivation sans suppression des préférences et ferme la question active en « sans résultat ». La suppression de
carte efface aussi son historique. AC-6 fixe la période par défaut et les seuils de regroupement afin d’éviter une série
dense sur les plages longues.

---

## 6. Ambiguity Audit

| #     | Ambiguity Type | Question an Executor Would Ask                                                                       | Resolution                                                                                                                                                                      | Confidence |
|-------|----------------|------------------------------------------------------------------------------------------------------|---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|------------|
| AMB-1 | Behavioral     | Que devient une question déjà ouverte lorsqu’on interrompt le planificateur ?                        | Résolu : fermer la question et enregistrer une seule fois « sans résultat ». `[Validated — porteur, 2026-10-20]`                                                                | H          |
| AMB-2 | Data           | Lorsqu’une carte avec historique est supprimée, ses sollicitations et résultats sont-ils supprimés ? | Résolu : la suppression confirmée supprime aussi l’état de répétition et l’historique associé. `[Validated — porteur, 2026-10-20]`                                              | H          |
| AMB-3 | Temporal       | Quelle période utiliser par défaut ?                                                                 | Résolu : période réglable par dates, 30 derniers jours par défaut. `[Validated — porteur, 2026-10-20]`                                                                          | H          |
| AMB-4 | Definitional   | Quelle granularité et quelles interactions graphiques sont requises ?                                | Résolu : jour jusqu’à 30 jours, semaine de 31 à 180 jours, mois au-delà ; fuseau local de l’appareil. `[Validated — porteur, 2026-10-20]`                                       | H          |
| AMB-5 | Non-functional | Quel seuil de contraste/accessibilité visuelle est obligatoire ?                                     | Résolu : WCAG 2.1 AA, soit 4,5:1 pour le texte courant et 3:1 pour le grand texte et les composants graphiques. `[Validated — porteur, 2026-10-20]`                             | H          |
| AMB-6 | Temporal       | Quand commence Y minutes pour X questions ?                                                          | Résolu : après la finalisation de la dernière question de la série ; 9 h–9 h 04 donne une prochaine série au plus tôt à 9 h 14 pour Y = 10. `[Validated — porteur, 2026-10-21]` | H          |
| AMB-7 | Behavioral     | Faut-il attendre X cartes et combien de questions lance un clic sur l’avatar ?                       | Résolu : présenter seulement les cartes admissibles distinctes disponibles ; le clic manuel demande une seule question. `[Validated — porteur, 2026-10-21]`                     | H          |
| AMB-8 | Behavioral     | Une fermeture de bulle termine-t-elle la série et quand un changement de X prend-il effet ?          | Résolu : terminer la série à la fermeture et appliquer X à la série suivante. `[Validated — porteur, 2026-10-21]`                                                               | H          |

**Zero-Question Score:** 0 question produit ouverte.  
**Spec status:** Prêt pour implémentation ; les règles des séries sont confirmées. La validation des données alpha et la
qualification de la chaîne avatar vers WPF restent des tâches techniques : Atelier prioritaire, ou génération locale par
scripts après échec documenté et validation du porteur selon la [spécification 09](09-beta-avatar.md).

---

## 7. Implementation Guidance

### Suggested Approach

- Garder l’accueil orienté vers la prochaine action : état de révision, paquet actif, réglage « X questions toutes les Y
  minutes » et commande de démarrage/interruption. Indiquer que Y est compté après la fin de la série.
- Ne pas préparer une collection de X questions : sélectionner les cartes au fil de la série et mémoriser les
  identifiants déjà présentés. L’absence de maximum métier ne justifie ni préallocation de taille X ni plafond
  arbitraire.
- Réutiliser les commandes et services existants plutôt que dupliquer les règles de répétition dans les vues.
- Présenter uniquement la liste et les actions des paquets dans la page ; ouvrir les cartes du paquet sélectionné
  dans une fenêtre dédiée via « Gérer les questions ». Utiliser une confirmation explicite pour les suppressions.
- Calculer les graphiques exclusivement depuis les événements locaux confirmés et leurs horodatages ; les libellés
  doivent rappeler que les notes sont des autoévaluations.
- Séparer la disposition visuelle et les ressources de style du contrôle de l’assistant. La direction convenue est une
  interface moderne cohérente avec le pixel art de l’avatar, sans figer ici les couleurs ou wireframes.

### Known Risks

| Risk                                                                                 | Likelihood | Impact | Mitigation                                                                                  |
|--------------------------------------------------------------------------------------|------------|--------|---------------------------------------------------------------------------------------------|
| Les événements stockés ne suffisent pas à produire les graphiques demandés.          | M          | H      | Vérifier le schéma et les données avant de choisir les contrôles graphiques.                |
| La suppression d’une carte efface des résultats que l’utilisateur voulait conserver. | M          | H      | Exiger une confirmation explicite et informer que l’historique associé sera aussi supprimé. |
| Une refonte de navigation interrompt les parcours alpha fonctionnels.                | M          | M      | Ajouter des tests de parcours et conserver import/révision/persistance.                     |

### Milestones / Checkpoints

| #   | Milestone                        | Checkpoint Criteria                                                                                                                                     | Estimated Effort |
|-----|----------------------------------|---------------------------------------------------------------------------------------------------------------------------------------------------------|------------------|
| M-1 | Navigation et accueil            | Les quatre espaces sont accessibles ; X, Y et état activé/désactivé persistent ; séries partielles, absence de doublons et attente après fin vérifiées. | M                |
| M-2 | Gestion des cartes               | Création/modification/suppression, confirmation et suppression de l’historique associé vérifiées.                                                       | M                |
| M-3 | Statistiques graphiques          | Données d’essai calculées exactement ; période par défaut, options et granularité approuvées ; états vides présents.                                    | M                |
| M-4 | Cohérence visuelle/accessibilité | FR/EN, navigation clavier et états visibles validés sur Windows.                                                                                        | M                |

---

## Open Tensions

La règle de délai alpha entre chaque question est remplacée, pour les séries planifiées, par AC-10. Les comportements de
fermeture de bulle et de changement de X pendant une série sont confirmés ; aucune tension produit ne reste ouverte sur
les séries.

---

## Assumption Registry

| #   | Assumption                                                                                                                                               | Section Underpinned  | Confidence | Evidence                                                          | What Would Invalidate                                                                                             |
|-----|----------------------------------------------------------------------------------------------------------------------------------------------------------|----------------------|:----------:|-------------------------------------------------------------------|-------------------------------------------------------------------------------------------------------------------|
| A-1 | Interrompre désactive le planificateur sans supprimer les préférences ; une question ouverte est fermée et enregistrée une fois comme « sans résultat ». | AC-2                 |     H      | Choix explicite du porteur le 2026-10-20.                         | Le porteur demande ultérieurement une pause seule ou un état supplémentaire.                                      |
| A-2 | Les événements alpha contiennent une date permettant un regroupement temporel local conforme à la granularité choisie.                                   | AC-6, DEP-2          |     M      | Le modèle de statistiques conserve des sollicitations horodatées. | Les événements historiques n’ont pas d’horodatage ou leur format est incomplet.                                   |
| A-3 | La suppression confirmée de carte entraîne l’effacement de son historique de révision.                                                                   | AC-5, AMB-2          |     H      | Choix explicite du porteur le 2026-10-20.                         | Le porteur demande une corbeille, une rétention ou une restauration après suppression.                            |
| A-4 | Une série utilise une cible X fixe ; elle termine plus tôt si les cartes admissibles distinctes sont épuisées ou si l’utilisateur ferme la bulle.        | AC-10, AMB-6 à AMB-8 |     H      | Choix explicites du porteur le 2026-10-21.                        | Le porteur demande de compléter une série interrompue, d’attendre X cartes ou de répéter une carte dans la série. |

---

## Adversarial Self-Critique

### Weakness 1: Résultat d’interruption dupliqué

- **Assumption being made:** La fermeture d’une question ouverte à l’interruption persiste exactement un événement «
  sans résultat ».
- **What happens if wrong:** Les statistiques comptent plusieurs fois la même fermeture ou une carte est traitée comme
  répondue.
- **Watch indicator:** Un test répété ou une interruption en concurrence crée plus d’un événement ou modifie l’état de
  répétition.

### Weakness 2: Effacement irréversible

- **Assumption being made:** L’effacement de l’historique d’une carte est acceptable après confirmation.
- **What happens if wrong:** L’utilisateur perd des statistiques qu’il souhaitait conserver.
- **Watch indicator:** Les essais utilisateurs montrent une attente de restauration ou de conservation de l’historique.

### Weakness 3: Lisibilité des graphiques aux seuils de regroupement

- **Assumption being made:** Les seuils jour/semaine/mois choisis restent lisibles pour les périodes réglables.
- **What happens if wrong:** Un changement de granularité peut être inattendu à 30/31 ou 180/181 jours.
- **Watch indicator:** Les prototypes ou tests révèlent des trous, doublons ou regroupements incorrects aux bornes.

---

## Revision Triggers

| # | Trigger                                                                        | Affected Section              | Why                                                            |
|---|--------------------------------------------------------------------------------|-------------------------------|----------------------------------------------------------------|
| 1 | Le porteur change la règle d’effacement de l’historique d’une carte supprimée. | §2 scope, §3 AC-5, §4 données | Les statistiques et règles de suppression doivent être revues. |
| 2 | Le porteur change la période, la granularité ou les métriques graphiques.      | §3 AC-6, §4 DEP-2, §7 M-3     | Requêtes, axes et tests de données changent.                   |

---

## Appendix

### Références internes

- [01 — Import et paquets](01-import-paquets.md)
- [02 — Assistant de révision](02-assistant-revision.md)
- [03 — Statistiques et données locales](03-statistiques-et-donnees-locales.md)
- [07 — Schéma visuel des données](07-schema-des-donnees.md)
- [09 — Beta avatar](09-beta-avatar.md)
