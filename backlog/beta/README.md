# Backlog beta — Certif Buddy

Version 1.1 — 21/10/2026. **34 US**, regroupées en **7 features** ; plan B local des assets intégré.

Ce backlog est séparé du [backlog alpha](../alpha/README.md) : aucune US alpha n’est renumérotée, rouverte ou marquée
terminée par ce découpage. Les identifiants `BETA-US-001` à `BETA-US-034` sont propres à la beta.

Sources : [UI/UX et séries de révision](../../specifications/08-beta-ui-ux.md), [avatar, Atelier et repli local](../../specifications/09-beta-avatar.md), [décisions confirmées](../../specifications/06-decisions-et-questions.md).
Les règles alpha restent applicables sauf remplacement explicite dans ces spécifications.

## Priorités, état et définition de terminé

- **1 — High** : parcours cœur ou prérequis qui débloque d’autres US.
- **2 — Medium** : obligatoire pour la beta, réalisable après ses prérequis.
- **3 — Low** : facultatif ; aucune US n’est ajoutée artificiellement à ce niveau.
- `[ ]` À faire · `[~]` en cours · `[x]` terminé. Le tableau ci-dessous est le registre de référence ; les cases des
  fiches suivent critères et vérifications.

**Toutes les US sont initialement à faire.** L’existence de code alpha ne prouve pas la réalisation d’une exigence beta.
Les critères de chaque fiche, ses tests ciblés et sa documentation directement liée font partie de l’US. Les US de
validation finale ne remplacent pas ces tests.

Les checklists découpent le travail en unités visées de 1 à 4 h ; il ne s’agit pas d’un engagement de délai. Le spike
Atelier est timeboxé à 4 h avant décision de poursuite ou de bascule par le porteur. Le démonstrateur de repli,
uniquement si autorisé, forme une unité distincte de 4 h maximum avant replanification si nécessaire. La production
artistique peut nécessiter plusieurs unités (états stables, transitions, validation) ; redécouper avant exécution si une
unité dépasse ce créneau, sans supprimer un état requis.

## Registre des US

| ID                                                                                         | Feature                                | User Story                                                  |  Priorité  | État |
|--------------------------------------------------------------------------------------------|----------------------------------------|-------------------------------------------------------------|:----------:|:----:|
| [BETA-US-001](features/01-interface-et-accueil/BETA-US-001-maquettes.md)                   | Interface et accueil                   | Valider les maquettes des quatre espaces                    |  1 — High  | [ ]  |
| [BETA-US-002](features/01-interface-et-accueil/BETA-US-002-styles-partages.md)             | Interface et accueil                   | Appliquer un langage visuel WPF partagé                     |  1 — High  | [ ]  |
| [BETA-US-003](features/01-interface-et-accueil/BETA-US-003-navigation.md)                  | Interface et accueil                   | Naviguer entre les quatre espaces                           |  1 — High  | [x]  |
| [BETA-US-004](features/01-interface-et-accueil/BETA-US-004-accueil.md)                     | Interface et accueil                   | Piloter les révisions depuis l’accueil                      |  1 — High  | [ ]  |
| [BETA-US-005](features/02-series-de-revision/BETA-US-005-reglages-persistants.md)          | Séries de révision                     | Conserver le nombre de questions et la cadence              |  1 — High  | [ ]  |
| [BETA-US-006](features/02-series-de-revision/BETA-US-006-reglage-xy.md)                    | Séries de révision                     | Régler X questions toutes les Y minutes                     |  1 — High  | [ ]  |
| [BETA-US-007](features/02-series-de-revision/BETA-US-007-selection-serie.md)               | Séries de révision                     | Sélectionner une série de cartes admissibles distinctes     |  1 — High  | [ ]  |
| [BETA-US-008](features/02-series-de-revision/BETA-US-008-cadence-cycle-de-vie.md)          | Séries de révision                     | Attendre Y minutes après la fin d’une série                 |  1 — High  | [ ]  |
| [BETA-US-009](features/02-series-de-revision/BETA-US-009-presentation-et-finalisation.md)  | Séries de révision                     | Présenter et finaliser les questions d’une série            |  1 — High  | [x]  |
| [BETA-US-010](features/03-paquets-et-cartes/BETA-US-010-page-paquets.md)                   | Paquets et cartes                      | Retrouver les paquets et leurs cartes dans la nouvelle page |  1 — High  | [x]  |
| [BETA-US-011](features/03-paquets-et-cartes/BETA-US-011-creation-carte.md)                 | Paquets et cartes                      | Créer une carte directement dans un paquet                  | 2 — Medium | [ ]  |
| [BETA-US-012](features/03-paquets-et-cartes/BETA-US-012-edition-carte.md)                  | Paquets et cartes                      | Modifier une carte sans perdre sa progression               |  1 — High  | [ ]  |
| [BETA-US-013](features/03-paquets-et-cartes/BETA-US-013-suppression-carte.md)              | Paquets et cartes                      | Supprimer une carte et son historique après confirmation    |  1 — High  | [x]  |
| [BETA-US-014](features/04-statistiques/BETA-US-014-agregats-temporels.md)                  | Statistiques                           | Calculer des agrégats temporels exacts                      |  1 — High  | [ ]  |
| [BETA-US-015](features/04-statistiques/BETA-US-015-filtres-et-periode.md)                  | Statistiques                           | Choisir le paquet et la période des graphiques              |  1 — High  | [x]  |
| [BETA-US-016](features/04-statistiques/BETA-US-016-graphique-evolution.md)                 | Statistiques                           | Visualiser les questions présentées dans le temps           | 2 — Medium | [x]  |
| [BETA-US-017](features/04-statistiques/BETA-US-017-graphique-evaluations.md)               | Statistiques                           | Visualiser la répartition des autoévaluations               | 2 — Medium | [ ]  |
| [BETA-US-018](features/04-statistiques/BETA-US-018-syntheses-et-etats.md)                  | Statistiques                           | Conserver les indicateurs fiables et états vides            | 2 — Medium | [ ]  |
| [BETA-US-019](features/05-assets-atelier/BETA-US-019-spike-atelier-wpf.md)                 | Assets avatar — Atelier ou repli local | Qualifier Atelier ou le repli local vers WPF                |  1 — High  | [x]  |
| [BETA-US-020](features/05-assets-atelier/BETA-US-020-storyboard-et-contrat.md)             | Assets avatar — Atelier ou repli local | Valider trois concepts et le contrat des animations         |  1 — High  | [x]  |
| [BETA-US-021](features/05-assets-atelier/BETA-US-021-preset-un.md)                         | Assets avatar — Atelier ou repli local | Produire le premier preset complet                          | 2 — Medium | [x]  |
| [BETA-US-022](features/05-assets-atelier/BETA-US-022-preset-deux.md)                       | Assets avatar — Atelier ou repli local | Produire le deuxième preset complet                         | 2 — Medium | [x]  |
| [BETA-US-023](features/05-assets-atelier/BETA-US-023-preset-trois.md)                      | Assets avatar — Atelier ou repli local | Produire le troisième preset complet                        | 2 — Medium | [x]  |
| [BETA-US-024](features/05-assets-atelier/BETA-US-024-lecteur-wpf.md)                       | Assets avatar — Atelier ou repli local | Lire les assets et animations locaux dans WPF               |  1 — High  | [x]  |
| [BETA-US-025](features/06-interactions-avatar/BETA-US-025-masquage.md)                     | Interactions avatar                    | Masquer le compagnon sans arrêter les révisions             |  1 — High  | [x]  |
| [BETA-US-026](features/06-interactions-avatar/BETA-US-026-invitation-laterale.md)          | Interactions avatar                    | Revenir par une invitation pour la série due                |  1 — High  | [x]  |
| [BETA-US-027](features/06-interactions-avatar/BETA-US-027-demande-et-glisser.md)           | Interactions avatar                    | Demander une question au clic sans casser le déplacement    |  1 — High  | [x]  |
| [BETA-US-028](features/06-interactions-avatar/BETA-US-028-page-avatar.md)                  | Interactions avatar                    | Prévisualiser et sélectionner un des trois avatars          | 2 — Medium | [x]  |
| [BETA-US-029](features/06-interactions-avatar/BETA-US-029-transitions-animees.md)          | Interactions avatar                    | Jouer les animations selon l’état réel                      | 2 — Medium | [x]  |
| [BETA-US-030](features/07-validation-et-livraison/BETA-US-030-localisation.md)             | Validation et livraison                | Finaliser les parcours en français et en anglais            | 2 — Medium | [ ]  |
| [BETA-US-031](features/07-validation-et-livraison/BETA-US-031-accessibilite.md)            | Validation et livraison                | Valider clavier, focus et contrastes                        | 2 — Medium | [ ]  |
| [BETA-US-032](features/07-validation-et-livraison/BETA-US-032-recette-overlay.md)          | Validation et livraison                | Vérifier le compagnon sur le bureau Windows                 |  1 — High  | [ ]  |
| [BETA-US-033](features/07-validation-et-livraison/BETA-US-033-regressions-et-migration.md) | Validation et livraison                | Vérifier non-régression, migration alpha et hors-ligne      |  1 — High  | [ ]  |
| [BETA-US-034](features/07-validation-et-livraison/BETA-US-034-recette-beta.md)             | Validation et livraison                | Réaliser la recette et préparer la livraison beta           | 2 — Medium | [ ]  |

## Ordre de réalisation et travaux parallèles

1. **Démarrage parallèle** : BETA-US-001 (maquettes), BETA-US-005 (préférences), BETA-US-014 (contrat statistique) et
   BETA-US-019 (qualification Atelier ou repli) n’ont aucun prérequis beta. Tous s’appuient sur le socle alpha existant.
2. **Interface et séries** : les styles puis la navigation débloquent les pages ; préférences, sélection, cadence et
   présentation débloquent le contrôle réel de l’accueil puis le formulaire X/Y. Une page d’accueil raccordée dépend
   donc du moteur, pas seulement de sa maquette.
3. **Contenu et statistiques** : création/édition et suppression peuvent progresser parallèlement aux graphes. L’édition
   réutilise le formulaire/validation de la création ; la suppression n’attend pas cette édition.
4. **Avatar** : une voie qualifiée dans BETA-US-019 (Atelier en priorité, ou scripts locaux après constat d’échec et
   accord du porteur), puis le contrat commun validé, débloquent les trois productions de presets, parallélisables entre
   elles, et le lecteur WPF. Masquage/rappel/clic peuvent avancer sur l’hôte alpha sans attendre les assets finaux. Leur
   intégration animée finale attend tous les raccords nécessaires.
5. **Finalisation** : localisation et accessibilité, recette du bureau, régression/migration/hors-ligne puis recette
   beta approuvée. Toutes les branches obligatoires atteignent BETA-US-034 par leurs dépendances transitives.

Une flèche décrit un vrai prérequis de la fiche, pas une préférence d’ordre. Une tâche P2 peut donc être préalable à une
P1. Les composants et tests alpha sont un socle partagé, pas de nouvelles US à recréer. Les anciens états alpha restent
historiques : ce backlog ne certifie pas les validations alpha encore marquées incomplètes dans leur registre.

## Graphe des dépendances entre US beta

Chaque flèche va du **prérequis** vers l’ **US dépendante**. Les groupes sont des features, pas des étapes strictement
successives. Les regroupements avec `&` développent plusieurs flèches individuelles ; les relations reproduisent
exactement les champs « Dépendances » des fiches.

BETA-US-019 est un jalon à deux voies alternatives : **Atelier qualifié OU repli autorisé puis qualifié**. Les deux
chaînes ne sont jamais exigées ensemble. Sans voie qualifiée, le jalon reste bloqué. Les identifiants et chemins
historiques `05-assets-atelier` sont conservés ; le graphe reste à 34 US et 72 relations.

```mermaid
flowchart TD
    subgraph UI["01 - Interface et accueil"]
        B001["BETA-US-001 - Maquettes"]
        B002["BETA-US-002 - Styles WPF"]
        B003["BETA-US-003 - Navigation"]
        B004["BETA-US-004 - Accueil"]
    end
    subgraph SERIES["02 - Series de revision"]
        B005["BETA-US-005 - Reglages persistants"]
        B006["BETA-US-006 - Formulaire X/Y"]
        B007["BETA-US-007 - Selection sans doublon"]
        B008["BETA-US-008 - Cadence et cycle de vie"]
        B009["BETA-US-009 - Presentation et finalisation"]
    end
    subgraph CARTES["03 - Paquets et cartes"]
        B010["BETA-US-010 - Page paquets"]
        B011["BETA-US-011 - Creation carte"]
        B012["BETA-US-012 - Edition carte"]
        B013["BETA-US-013 - Suppression carte"]
    end
    subgraph STATS["04 - Statistiques"]
        B014["BETA-US-014 - Agregats"]
        B015["BETA-US-015 - Filtres"]
        B016["BETA-US-016 - Evolution"]
        B017["BETA-US-017 - Autoevaluations"]
        B018["BETA-US-018 - Syntheses"]
    end
    subgraph ASSETS["05 - Assets avatar - Atelier ou repli local"]
        B019["BETA-US-019 - Qualifier Atelier OU repli local/WPF"]
        B020["BETA-US-020 - Storyboard et contrat"]
        B021["BETA-US-021 - Preset 1"]
        B022["BETA-US-022 - Preset 2"]
        B023["BETA-US-023 - Preset 3"]
        B024["BETA-US-024 - Lecteur WPF"]
    end
    subgraph AVATAR["06 - Interactions avatar"]
        B025["BETA-US-025 - Masquage"]
        B026["BETA-US-026 - Invitation laterale"]
        B027["BETA-US-027 - Clic et deplacement"]
        B028["BETA-US-028 - Page Avatar"]
        B029["BETA-US-029 - Transitions animees"]
    end
    subgraph QA["07 - Validation et livraison"]
        B030["BETA-US-030 - FR/EN"]
        B031["BETA-US-031 - Accessibilite"]
        B032["BETA-US-032 - Recette overlay"]
        B033["BETA-US-033 - Regression et migration"]
        B034["BETA-US-034 - Livraison beta"]
    end

    B001 --> B002
    B002 --> B003
    B003 & B009 --> B004
    B004 & B005 --> B006
    B005 --> B007
    B007 --> B008
    B002 & B008 --> B009
    B003 --> B010
    B010 --> B011
    B011 --> B012
    B010 --> B013
    B003 & B014 --> B015
    B002 & B015 --> B016
    B002 & B015 --> B017
    B015 --> B018
    B001 & B019 --> B020
    B020 --> B021
    B020 --> B022
    B020 --> B023
    B019 & B020 --> B024
    B008 --> B025
    B025 & B009 --> B026
    B025 & B009 --> B027
    B003 & B021 & B022 & B023 & B024 --> B028
    B021 & B022 & B023 & B024 & B025 & B026 & B027 --> B029
    B006 & B009 & B011 & B012 & B013 & B016 & B017 & B018 & B026 & B027 & B028 & B029 --> B030
    B030 --> B031
    B029 --> B032
    B006 & B009 & B011 & B012 & B013 & B016 & B017 & B018 & B028 & B029 --> B033
    B031 & B032 & B033 --> B034
```

## Couverture des spécifications

| Source                  | Exigence                                                                                  | US responsables                                    |
|-------------------------|-------------------------------------------------------------------------------------------|----------------------------------------------------|
| UI/UX AC-1              | Quatre espaces et navigation                                                              | BETA-US-001 à BETA-US-004                          |
| UI/UX AC-2              | Activation, interruption et fermeture unique                                              | BETA-US-004, BETA-US-008, BETA-US-009              |
| UI/UX AC-3              | X/Y, validation, persistance et compatibilité alpha                                       | BETA-US-005, BETA-US-006, BETA-US-033              |
| UI/UX AC-4              | Import et gestion des paquets préservés                                                   | BETA-US-010                                        |
| UI/UX AC-5              | Création, édition conservant la progression, suppression de l’historique                  | BETA-US-011 à BETA-US-013                          |
| UI/UX AC-6 et AC-7      | Agrégats, période, deux graphes, synthèses et états vides                                 | BETA-US-014 à BETA-US-018                          |
| UI/UX AC-8              | Style moderne, FR/EN, clavier et contraste                                                | BETA-US-001, BETA-US-002, BETA-US-030, BETA-US-031 |
| UI/UX AC-9              | Fonctionnement local sans service distant                                                 | Toutes les US ; preuve transversale BETA-US-033    |
| UI/UX AC-10             | Séries partielles, une question à la fois, absence de doublon, délai après fin            | BETA-US-007 à BETA-US-009, BETA-US-033             |
| Avatar AC-1 et AC-2     | Masquage, invitation et reprise d’une série                                               | BETA-US-025, BETA-US-026                           |
| Avatar AC-3 et AC-4     | Demande manuelle unique, geste clic/drag et absence de carte                              | BETA-US-027                                        |
| Avatar AC-5 et AC-6     | Voie qualifiée, contrat commun, exports reproductibles et aucun outil d’auteur au runtime | BETA-US-019 à BETA-US-024, BETA-US-033             |
| Avatar AC-9             | Échec Atelier documenté, autorisation du repli, qualification ou blocage explicite        | BETA-US-019, BETA-US-020, BETA-US-033, BETA-US-034 |
| Avatar AC-7             | Trois presets complets et sélection persistée                                             | BETA-US-021 à BETA-US-023, BETA-US-028             |
| Avatar AC-8             | Sept familles d’animations et transitions sans effet métier                               | BETA-US-020 à BETA-US-024, BETA-US-029             |
| Validation et livraison | Windows, données alpha, hors-ligne et recette approuvée                                   | BETA-US-030 à BETA-US-034                          |

## Jalons de décision et points bloquants connus

- **BETA-US-001** : le porteur valide la direction visuelle avant les styles définitifs.
- **BETA-US-014** : vérifier les événements réels et préciser les conventions calendaires (bornes inclusives, semaine,
  périodes partielles) avant les graphes. Ne pas inventer un contrat que les spécifications ne fixent pas encore.
- **BETA-US-019** : levé le 21/10/2026 — Atelier 0.2.0 sous WSL2 est qualifié vers WPF Windows (procédure
  dans [tools/avatar-assets](../../tools/avatar-assets/README.md)) ; le plan B par scripts est non applicable. Le
  porteur a aussi demandé une nouvelle mascotte : l’avatar alpha n’est pas conservé.
- **BETA-US-020** : concepts, durées, boucles et déclencheurs des animations ont été approuvés par le porteur le
  21/10/2026 ; la production des trois presets et l’inventaire de leurs sources restent suivis dans BETA-US-021/022/023.
- **BETA-US-021/022/023** : trois presets (`preset-owl`, `preset-fox`, `preset-axolotl`) produits par Atelier depuis des
  kits de poses versionnés, régénérés hors réseau à l’identique et planches validées par le porteur le 21/10/2026
  ([inventaire](../../assets/avatars/README.md)).
- **BETA-US-024** : lecteur WPF des exports locaux livré le 21/10/2026 dans le contrôle compagnon existant ;
  `preset-owl` est affiché jusqu’à la sélection de BETA-US-028.
- **BETA-US-032 / BETA-US-034** : les vérifications réelles de bureau Windows et la validation visuelle ne sont pas
  remplacées par un build ou un test unitaire.

## Surfaces existantes à examiner avant implémentation

Ces points d’entrée sont des repères, pas une obligation de concentrer toute la logique dans les fenêtres. Chaque US
actualise ses fichiers concernés et ses preuves au moment de son implémentation.

| Surface                               | Point d’entrée actuel                                                                    | US principalement concernées                                                  |
|---------------------------------------|------------------------------------------------------------------------------------------|-------------------------------------------------------------------------------|
| Fenêtre principale                    | [MainWindow.xaml](../../CertifBuddy.Desktop/MainWindow.xaml)                             | BETA-US-002 à BETA-US-006, BETA-US-010 à BETA-US-018, BETA-US-028             |
| Aperçu d’import alpha                 | [ImportPreviewWindow.xaml](../../CertifBuddy.Desktop/ImportPreviewWindow.xaml)           | BETA-US-010                                                                   |
| Bulle de révision                     | [ReviewPromptWindow.xaml](../../CertifBuddy.Desktop/ReviewPromptWindow.xaml)             | BETA-US-009                                                                   |
| Hôte du compagnon                     | [CompanionWindow.xaml](../../CertifBuddy.Desktop/CompanionWindow.xaml)                   | BETA-US-025 à BETA-US-029, BETA-US-032                                        |
| Rendu pixel art alpha                 | [PixelArtCharacterControl.xaml](../../CertifBuddy.Desktop/PixelArtCharacterControl.xaml) | BETA-US-024, BETA-US-029                                                      |
| Chaîne d’auteur des assets avatar     | [tools/avatar-assets](../../tools/avatar-assets/README.md)                               | BETA-US-020 à BETA-US-024, BETA-US-033                                        |
| Règles métier et session              | [CertifBuddy.Core](../../CertifBuddy.Core)                                               | BETA-US-005, BETA-US-007, BETA-US-008, BETA-US-014                            |
| Persistance locale                    | [CertifBuddy.Infrastructure](../../CertifBuddy.Infrastructure)                           | BETA-US-005, BETA-US-011 à BETA-US-014, BETA-US-028                           |
| Vérifications automatisées existantes | [CertifBuddy.Tests](../../CertifBuddy.Tests)                                             | Tests ciblés dans chaque US ; BETA-US-033 pour l’intégration et la régression |

## Hors périmètre

Aucun compte, cloud, partage, télémétrie, génération de questions par IA, téléchargement d’avatars, boutique ou éditeur
de vêtements/palettes. Aucun portage Web/mobile/macOS/Linux ni changement du barème de répétition individuel. Atelier
reste un outil de création d’assets, pas une dépendance de l’application à l’usage.
