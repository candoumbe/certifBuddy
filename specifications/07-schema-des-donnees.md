# Spécification 07 — schéma visuel des données

> **Type :** référence technique. **Audience :** porteur du projet, développeurs et futurs contributeurs.  
> **Objectif :** visualiser le contrat JSON d’import, le modèle SQLite local et le passage de l’un à l’autre.  
> **Statut :** modèle et format décidés pour le MVP ; valider l’adéquation du contrat avec un fichier réel avant de
> figer le parseur.

Cette page est la référence lisible pour les schémas.
Le [schéma JSON Schema v1](schemas/certif-buddy-package-v1.schema.json) reste le fichier machine-readable destiné à
valider la structure d’un paquet complet. Les règles de l’import et de correction dans l’aperçu sont détaillées
dans [01 — Import et paquets](01-import-paquets.md) ; les choix de stockage et de cycle de vie sont détaillés
dans [04 — Architecture locale](04-architecture-locale.md).

## 1. Vue d’ensemble

Un fichier JSON décrit un paquet et ses cartes. À la confirmation de l’import, l’application crée un paquet SQLite, ses
cartes, leurs tags et un état initial de répétition pour chacune. Les événements ne sont créés qu’au moment où une
question est effectivement affichée.

```mermaid
flowchart LR
    JSON["Fichier JSON v1<br/>1 paquet, 1..5000 cartes"]
    PREVIEW["Analyse et aperçu<br/>validation, correction, exclusion"]
    DB["SQLite local"]
    PACKAGE["packages"]
    CARDS["cards"]
    TAGS["card_tags"]
    STATE["card_review_state"]
    EVENTS["review_events"]
    SETTINGS["app_settings"]

    JSON --> PREVIEW
    PREVIEW -->|"confirmation"| PACKAGE
    PREVIEW --> CARDS
    PREVIEW --> TAGS
    PREVIEW --> STATE
    PACKAGE --- DB
    CARDS --- DB
    TAGS --- DB
    STATE --- DB
    EVENTS --- DB
    SETTINGS --- DB
    CARDS -->|"affichage effectif"| EVENTS
```

## 2. Modèle relationnel SQLite

### Diagramme des relations

```mermaid
erDiagram
    PACKAGES {
        text id PK
        text name
        text created_at
        text updated_at
    }

    CARDS {
        text id PK
        text package_id FK
        integer position
        text question
        blob image_data
        text answer
        text explanation
        text language
        text created_at
        text type
    }

    CARD_TAGS {
        text card_id PK, FK
        text tag PK
        integer position
    }

    CARD_CHOICES {
        text card_id PK, FK
        integer position PK
        text text
        integer is_correct
    }

    CARD_REVIEW_STATE {
        text card_id PK, FK
        integer level
        text due_at
        text last_reviewed_at
    }

    REVIEW_EVENTS {
        text id PK
        text card_id FK
        text shown_at
        text answered_at
        text outcome
        integer level_before
        integer level_after
        text due_at_before
        text due_at_after
    }

    APP_SETTINGS {
        integer id PK
        text active_package_id FK
        integer interval_seconds
        integer assistant_enabled
        text ui_language
        text monitor_device_id
        real position_x
        real position_y
    }

    PACKAGES ||--|{ CARDS : contains
    CARDS ||--o{ CARD_TAGS : has
    CARDS ||--o{ CARD_CHOICES : offers
    CARDS ||--|| CARD_REVIEW_STATE : tracks
    CARDS ||--o{ REVIEW_EVENTS : records
    PACKAGES o|--o| APP_SETTINGS : selected_by
```

### Tables et contraintes

Tous les identifiants sont des UUID v4 en texte. Les dates sont des horodatages UTC au format ISO 8601
(`YYYY-MM-DDTHH:mm:ss.sssZ`). Chaque connexion active `PRAGMA foreign_keys = ON`. `PRAGMA user_version` contient la
version du schéma SQLite ; les migrations sont transactionnelles.

Le schéma v6 ajoute `app_settings.pause_during_teams_meetings` : entier non nul, limité à 0/1,
valant 1 par défaut pour les nouvelles installations et les migrations. Ce réglage utilisateur est distinct
de `assistant_enabled` : une réunion suspend temporairement la session sans désactiver durablement l’assistant.

Le schéma v15 ajoute `cards.type` (`card` par défaut, ou `qcm`) et la table `card_choices` ; les cartes existantes
deviennent des cartes `card` sans choix. Le schéma v16 ajoute `cards.image_data` et autorise une question textuelle
vide lorsqu’une image est présente. Le schéma v17 ajoute `cards.answer_image_data` pour l’image facultative associée
à la réponse ; le texte de réponse reste obligatoire.

| Table               | Rôle et colonnes                                                                                                                   | Contraintes principales                                                                                                                                                                                                          |
|---------------------|------------------------------------------------------------------------------------------------------------------------------------|----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `packages`          | `id`, `name`, `created_at`, `updated_at`                                                                                           | `id` clé primaire ; `name` obligatoire, 1 à 100 caractères après trim.                                                                                                                                                           |
| `cards`             | `id`, `package_id`, `position`, `question`, `image_data`, `answer`, `answer_image_data`, `explanation`, `language`, `created_at`, `type` | FK vers `packages` avec `ON DELETE CASCADE` ; `UNIQUE(package_id, position)` ; position ≥ 0 ; question non blanche ou image PNG/JPEG (4 Mio maximum), réponse non blanche (pour un QCM sans réponse, les bonnes réponses sont stockées), image de réponse PNG/JPEG facultative (4 Mio maximum) ; `type` parmi `card`, `qcm`. |
| `card_tags`         | `card_id`, `tag`, `position`                                                                                                       | FK vers `cards` avec cascade ; clé primaire `(card_id, tag)` ; position ≥ 0 ; l’ordre d’import est conservé. Le parseur supprime les espaces de bord et élimine les doublons de tags sans distinction de casse avant l’écriture. |
| `card_choices`      | `card_id`, `position`, `text`, `is_correct`                                                                                        | FK vers `cards` avec cascade ; clé primaire `(card_id, position)` ; texte non blanc ; `is_correct` limité à 0/1. Présent uniquement pour les cartes `qcm` (2 à 10 lignes, au moins une correcte, contrôlé par l’application).     |
| `card_review_state` | `card_id`, `level`, `due_at`, `last_reviewed_at`                                                                                   | Une ligne par carte ; niveau entier supérieur ou égal à 0, sans plafond supérieur ; état supprimé en cascade avec la carte.                                                                                                                                              |
| `review_events`     | `id`, `card_id`, `shown_at`, `answered_at`, `outcome`, `level_before`, `level_after`, `due_at_before`, `due_at_after`              | Une ligne par affichage effectif ; FK vers `cards` avec cascade ; issue parmi `again`, `hard`, `good`, `easy`, `passed`, `no_result` ou `NULL` tant que la sollicitation est en cours.                                           |
| `app_settings`      | `id`, `active_package_id`, `interval_seconds`, `assistant_enabled`, `ui_language`, `monitor_device_id`, `position_x`, `position_y` | Ligne singleton `id=1` ; paquet actif nullable, FK `ON DELETE SET NULL` ; intervalle 60–7200 secondes (600 par défaut) ; booléen stocké en 0/1 ; langue `fr` ou `en` ; coordonnées nulles ou normalisées entre 0 et 1.           |

Index requis : `cards(package_id, position)`, `card_review_state(due_at)` et `review_events(card_id, shown_at)`. Les
statistiques sont dérivées des cartes et événements présents, sans compteurs dupliqués stockés séparément.

### État initial et cycle de révision

- À l’import, chaque carte reçoit un identifiant local et une ligne `card_review_state` initialisée avec `level=0`,
  `due_at` égal à l’instant d’import et `last_reviewed_at=NULL`.
- L’affichage effectif crée une ligne `review_events` avec l’instant `shown_at`, le niveau et l’échéance avant révision.
- Une autoévaluation met à jour l’événement et l’état de la carte dans une seule transaction SQLite. `answered_at`
  désigne l’instant de finalisation de la sollicitation, même si elle est passée ou clôturée sans autoévaluation.
- Une fermeture sans résultat finalise l’événement avec `outcome='no_result'` sans changer l’échéance de la carte.
- La suppression confirmée d’un paquet supprime ses cartes, tags, états et événements associés. La sélection active est
  remise à `NULL`.
- L’intervalle global, l’activation de l’assistant, la langue et la position de la mascotte sont enregistrés dans
  `app_settings`.

## 3. Contrat JSON d’import v1

### Arborescence

```mermaid
mindmap
  root((package))
  format
  schemaVersion
  title
  cards
    card
      type
      question
      answer
      choices
        text
        correct
      explanation
      language
      tags
```

`format` vaut `certif-buddy`, `schemaVersion` vaut `1`, `title` est une chaîne de 1 à 100 caractères et `cards` contient
de 1 à 5 000 cartes. `question` est requis ; `answer` est requis pour une carte `Card` et facultatif pour un `QCM`, qui
exige `choices`. Les autres champs de carte sont optionnels.

### Exemple valide

```json
{
  "format": "certif-buddy",
  "schemaVersion": 1,
  "title": "Fondamentaux réseau",
  "cards": [
    {
      "question": "À quoi sert le DNS ?",
      "answer": "À associer des noms de domaine à des informations comme des adresses IP.",
      "explanation": "Le DNS fonctionne comme un annuaire distribué.",
      "language": "fr",
      "tags": ["réseau", "fondamentaux"]
    },
    {
      "question": "What does DHCP provide?",
      "answer": "Automatic configuration of network parameters.",
      "language": "en",
      "tags": ["network"]
    },
    {
      "type": "QCM",
      "question": "Quels enregistrements DNS associent un nom à une adresse IP ?",
      "choices": [
        { "text": "A", "correct": true },
        { "text": "AAAA", "correct": true },
        { "text": "MX" }
      ]
    }
  ]
}
```

### Champs et validation

| Chemin                      | Requis      | Règles                                                                                                             |
|-----------------------------|:-----------:|--------------------------------------------------------------------------------------------------------------------|
| `format`                    |  Oui        | Valeur exacte `certif-buddy`.                                                                                      |
| `schemaVersion`             |  Oui        | Entier `1`.                                                                                                        |
| `title`                     |  Oui        | Chaîne non blanche, maximum 100 caractères après trim. Nom proposé pour le paquet ; modifiable avant confirmation. |
| `cards`                     |  Oui        | Tableau de 1 à 5 000 cartes ; ordre du tableau conservé.                                                           |
| `cards[].type`              |  Non        | `Card` (défaut) ou `QCM`, sans distinction de casse.                                                               |
| `cards[].question`          | Conditionnel | Texte non blanc, sauf si une image est fournie.                                                                     |
| `cards[].image`             |  Non        | Image PNG/JPEG encodée en base64 ; 4 Mio maximum après décodage. Peut être la seule question.                        |
| `cards[].answer`            | `Card` seul | Texte non blanc ; pour un `QCM`, absente ou blanche, elle reprend les bonnes réponses (une par ligne).             |
| `cards[].answerImage`        |  Non        | Image PNG/JPEG encodée en base64 ; 4 Mio maximum après décodage. Affichée avec la réponse révélée ; ne remplace pas le texte de réponse. |
| `cards[].choices`           | `QCM` seul  | Interdit pour `Card` ; 2 à 10 choix distincts (trim, sans casse), au moins un correct.                             |
| `cards[].choices[].text`    |  Oui        | 1 à 500 caractères après trim.                                                                                     |
| `cards[].choices[].correct` |  Non        | Booléen, `false` par défaut. Une seule bonne réponse : boutons radio ; plusieurs : cases à cocher.                 |
| `cards[].explanation`       |  Non        | Texte ou `null` ; `null` équivaut à l’absence.                                                                     |
| `cards[].language`          |  Non        | Balise BCP 47, par exemple `fr`, `en` ou `fr-CA` ; le parseur valide le format ; aucune traduction automatique.    |
| `cards[].tags`              |  Non        | 0 à 20 chaînes non blanches de 1 à 64 caractères après trim.                                                       |

Seuls les champs décrits sont autorisés. Le fichier est UTF-8, limité à 50 Mio et ne transporte aucun identifiant local,
état de révision, historique ou échéance. Les questions, réponses, explications et tags sont du texte inerte ; les
images de question et de réponse sont stockées comme PNG/JPEG base64 dans le JSON puis en BLOB. Le JSON
Schema décrit un paquet final conforme ; l’import peut aussi présenter des erreurs par carte dans son aperçu afin que
l’utilisateur corrige ou exclue une carte avant confirmation. La validation applicative normalise les tags par trim et
comparaison sans distinction de casse, au-delà du contrôle `uniqueItems` du JSON Schema qui ne repère que les doublons
exactement identiques. Les détails de validation sont définis dans [01 — Import et paquets](01-import-paquets.md).

## 4. Correspondance JSON vers SQLite

```mermaid
flowchart TD
    TITLE["title"] -->|"nom proposé"| PNAME["packages.name"]
    CARDARRAY["cards[i]"] -->|"nouvel UUID et index i"| CARD["cards"]
    QUESTION["cards[i].question"] --> CARD
    IMAGE["cards[i].image"] -->|"base64 décodé en BLOB"| CARD
    ANSWER["cards[i].answer"] --> CARD
    EXPLANATION["cards[i].explanation"] --> CARD
    LANGUAGE["cards[i].language"] --> CARD
    TYPE["cards[i].type"] -->|"card ou qcm"| CARD
    TAGARRAY["cards[i].tags[j]"] -->|"une ligne par tag, ordre j"| TAGS["card_tags"]
    CHOICEARRAY["cards[i].choices[k]"] -->|"une ligne par choix, ordre k"| CHOICES["card_choices"]
    CARD -->|"création initiale"| STATE["card_review_state<br/>level=0, due_at=instant import"]
    FORMAT["format"] -. "contrôle du parseur" .-> VALIDATE["Validation d'import"]
    VERSION["schemaVersion"] -. "contrôle du parseur" .-> VALIDATE
```

| JSON                                            | Écriture locale                                                                                                                          |
|-------------------------------------------------|------------------------------------------------------------------------------------------------------------------------------------------|
| `title`                                         | `packages.name` après trim et confirmation ; génération d’un UUID et des dates de création/mise à jour.                                  |
| Position de `cards[i]`                          | `cards.position = i`, conservée dans l’ordre d’import.                                                                                   |
| `question`, `answer`, `explanation`, `language` | Colonnes correspondantes dans `cards` ; `explanation` et `language` peuvent être `NULL`.                                                 |
| Chaque élément de `tags`                        | Ligne `card_tags` associée à la carte, avec son index de position.                                                                       |
| `type`                                          | `cards.type` : `card` (défaut) ou `qcm`.                                                                                                 |
| Chaque élément de `choices`                     | Ligne `card_choices` (texte après trim, `is_correct` 0/1) avec son index de position.                                                    |
| Aucune propriété du JSON                        | `card_review_state` est initialisé localement ; `review_events` est vide jusqu’au premier affichage ; aucune statistique n’est importée. |

## 5. Références et limites

- [01 — Import et paquets](01-import-paquets.md) : parcours d’import, validation, aperçu, correction, limites et
  erreurs.
- [02 — Assistant de révision](02-assistant-revision.md) : cadence globale et règles d’échéance adaptative.
- [03 — Statistiques et données locales](03-statistiques-et-donnees-locales.md) : définition des indicateurs dérivés des
  événements.
- [04 — Architecture locale](04-architecture-locale.md) : choix Windows/WPF/SQLite, confidentialité et cycle de vie.
- [Schéma JSON Schema machine-readable v1](schemas/certif-buddy-package-v1.schema.json) : validation automatisée de la
  forme finale du paquet.

Les diagrammes Mermaid illustrent le modèle cible et sont informatifs. Les contraintes explicites des tables et le JSON
Schema machine-readable font foi pour l’implémentation ; toute modification de l’un doit être répercutée dans cette page
et dans les spécifications liées.
