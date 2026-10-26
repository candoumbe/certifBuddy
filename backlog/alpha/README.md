# Backlog — Certif Buddy

Backlog du MVP local décrit dans [les spécifications](../specifications/README.md) et
le [PRD](../specifications/tasks/prd-certif-buddy.md).

Ce registre conserve les **US alpha**. Les nouvelles US et le graphe de dépendances de la beta sont dans
le [backlog beta séparé](beta/README.md).

## Priorités

- **1 — High** : indispensable au parcours cœur ou bloque une autre fonctionnalité.
- **2 — Medium** : nécessaire au MVP, mais peut être réalisé après les fonctionnalités P1.
- **3 — Low** : amélioration non bloquante, à planifier après le MVP.

Les priorités ordonnent le travail ; une US P2 reste à terminer avant de considérer le MVP comme livré. Aucun besoin
hors périmètre n’a été ajouté pour remplir artificiellement la priorité 3.

## État

`[ ]` À faire · `[~]` en cours · `[x]` terminé. Les états ci-dessous sont le registre de référence ; les cases des
fiches US servent à suivre leurs critères et vérifications.

| ID                                                                                    | Feature                      | User Story                                                              |  Priorité  | État |
|---------------------------------------------------------------------------------------|------------------------------|-------------------------------------------------------------------------|:----------:|:----:|
| [US-001](features/01-socle-local/US-001-application-wpf.md)                           | Socle local                  | Créer et lancer l’application Windows WPF                               |  1 — High  | [x]  |
| [US-002](features/01-socle-local/US-002-stockage-sqlite.md)                           | Socle local                  | Persister les paquets, cartes, réglages et révisions dans SQLite        |  1 — High  | [x]  |
| [US-003](features/02-import-et-paquets/US-003-import-json.md)                         | Import et paquets            | Importer un paquet JSON v1 valide sans perte ni exécution de contenu    |  1 — High  | [~]  |
| [US-004](features/02-import-et-paquets/US-004-apercu-et-confirmation.md)              | Import et paquets            | Vérifier, corriger ou exclure les cartes avant création                 |  1 — High  | [x]  |
| [US-005](features/02-import-et-paquets/US-005-gestion-des-paquets.md)                 | Import et paquets            | Gérer les paquets locaux                                                |  1 — High  | [x]  |
| [US-006](features/03-assistant-de-revision/US-006-configuration-assistant.md)         | Assistant de révision        | Choisir le paquet et configurer l’assistant                             |  1 — High  | [x]  |
| [US-007](features/03-assistant-de-revision/US-007-sollicitation-et-autoevaluation.md) | Assistant de révision        | Répondre à une sollicitation et enregistrer son résultat                |  1 — High  | [x]  |
| [US-008](features/03-assistant-de-revision/US-008-repetition-et-selection.md)         | Assistant de révision        | Calculer l’admissibilité et l’échéance des cartes                       |  1 — High  | [x]  |
| [US-009](features/03-assistant-de-revision/US-009-cadence-et-reprise.md)              | Assistant de révision        | Respecter la cadence, la pause et la reprise sans rattrapage            |  1 — High  | [x]  |
| [US-010](features/03-assistant-de-revision/US-010-compagnon-wpf.md)                   | Assistant de révision        | Utiliser le compagnon flottant sans gêner les autres applications       | 2 — Medium | [x]  |
| [US-016](features/07-personnage-pixel-art/US-016-personnage-et-etats-essentiels.md)   | Personnage pixel art         | Créer le personnage pixel art et ses états essentiels                   | 2 — Medium | [x]  |
| [US-017](features/07-personnage-pixel-art/US-017-animations-complementaires.md)       | Personnage pixel art         | Ajouter des animations complémentaires facultatives                     |  3 — Low   | [x]  |
| [US-011](features/04-statistiques/US-011-statistiques.md)                             | Statistiques                 | Consulter les statistiques fiables d’un paquet et le résumé global      |  1 — High  | [x]  |
| [US-012](features/05-confidentialite-et-interface/US-012-interface-bilingue.md)       | Confidentialité et interface | Utiliser l’interface en français ou en anglais                          | 2 — Medium | [x]  |
| [US-013](features/05-confidentialite-et-interface/US-013-hors-ligne-et-erreurs.md)    | Confidentialité et interface | Utiliser l’application hors ligne et comprendre les erreurs de stockage |  1 — High  | [x]  |
| [US-014](features/06-recette-et-livraison/US-014-tests-automatises.md)                | Recette et livraison         | Vérifier automatiquement les règles métier et les cas limites           |  1 — High  | [x]  |
| [US-015](features/06-recette-et-livraison/US-015-recette-mvp.md)                      | Recette et livraison         | Démontrer le parcours MVP complet sur Windows                           |  1 — High  | [ ]  |

## Ordre et dépendances

1. **Socle local** : US-001, puis US-002.
2. **Import et paquets** : US-003, US-004 et US-005 s’appuient sur le socle SQLite (US-002). La vérification d’un
   exemple de corpus réel est un préalable à la finalisation du parseur.
3. **Assistant** : US-006 et US-007 s’appuient sur le stockage ; US-008 définit le calcul avant son intégration à
   US-007/US-009. La règle de départage Q-6 doit être confirmée avant le moteur de sélection.
4. **Personnage et finition** : US-016 livre les visuels essentiels utilisés par US-010 ; US-017 est une amélioration
   facultative et ne bloque pas le MVP. US-011 utilise les événements persistés par US-007 ; US-012 complète
   l’expérience.
5. **Validation** : US-014 accompagne les règles métier dès leur implémentation ; US-015 valide l’ensemble après les
   autres US.

### Graphe des dépendances entre US

Chaque flèche va de l’US parente (prérequis) vers l’US qui en dépend. Le graphe reprend les dépendances déclarées dans
les fiches US ; une US peut avoir plusieurs parents. US-017 reste facultative et ne bloque pas la recette MVP (US-015).

```mermaid
flowchart TD
    US001["US-001 · Application WPF"]
    US002["US-002 · Stockage SQLite"]
    US003["US-003 · Import JSON"]
    US004["US-004 · Aperçu et confirmation"]
    US005["US-005 · Gestion des paquets"]
    US006["US-006 · Configuration de l’assistant"]
    US007["US-007 · Sollicitation et autoévaluation"]
    US008["US-008 · Répétition et sélection"]
    US009["US-009 · Cadence et reprise"]
    US010["US-010 · Compagnon WPF"]
    US011["US-011 · Statistiques"]
    US012["US-012 · Interface bilingue"]
    US013["US-013 · Hors ligne et erreurs"]
    US014["US-014 · Tests automatisés"]
    US015["US-015 · Recette MVP"]
    US016["US-016 · Personnage et états essentiels"]
    US017["US-017 · Animations facultatives"]

    US001 --> US002
    US002 --> US003
    US003 --> US004
    US002 & US004 --> US005
    US002 & US005 --> US006
    US002 & US006 --> US007
    US002 --> US008
    US008 --> US007
    US006 & US007 & US008 --> US009
    US001 & US007 & US009 & US016 --> US010
    US002 & US005 & US007 & US008 --> US011
    US001 & US006 --> US012
    US002 & US003 & US007 & US011 --> US013
    US002 & US003 & US007 & US008 & US009 & US011 --> US014
    US003 & US004 & US005 & US006 & US007 & US008 & US009 & US010 & US011 & US012 & US013 & US014 & US016 --> US015
    US001 --> US016
    US016 --> US017
```

## Hors périmètre

Pas de partage, compte, backend, synchronisation, service cloud, génération par IA, extraction de documents libres,
import Anki, ni prédiction de réussite à une certification. Voir les exclusions
du [PRD](../specifications/tasks/prd-certif-buddy.md).
