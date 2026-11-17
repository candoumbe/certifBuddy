# Spécification 12 : format des decks et des cartes

> **Statut :** format v2 implémenté ; disposition radio `inline` spécifiée, à implémenter.
> **Date :** 17/11/2026.
> **Objet :** contrat source YAML, pseudo-Markdown, éléments et identité des contenus.

## 1. Lecture et périmètre

Ce document rassemble les décisions prises pour le nouveau format des decks.

- **Confirmé** : comportement explicitement retenu pendant le cadrage.
- **À décider** : choix qui n'est pas encore arrêté et ne doit pas être supposé implémenté.

Les décisions intègrent le questionnaire de validation complété le 12/11/2026.
Ce document suffit à un auteur ou un agent pour préparer une source au nouveau format, sans connaître les anciens
schémas. Le fonctionnement de l'outil est décrit dans [la spécification 13](13-outil-decks.md).

### Confirmé

- Le YAML est le format source destiné aux auteurs et aux agents.
- Un fichier binaire typé et versionné est le format consommé par l'application.
- Les decks fournis avec l'application et ses imports/exports utilisent ce format compilé.
- Le stockage local reste SQLite.
- Une carte n'a pas de type explicite tel que `Card`, `QCM` ou « interactive ».
- La présence de contrôles dans une carte détermine ses interactions.
- La création d'un skill agentique d'adaptation de sources tierces est un objectif ultérieur, pas un livrable
  de cette spécification.

L'application consomme exclusivement les fichiers compilés `.bdeck`, y compris les 39 decks du catalogue
embarqué. Les anciens JSON restent des sources de conversion pour l'outil, sans lecteur legacy dans l'application.

## 2. Contrat source du deck

**Confirmé :** les cartes ont un UID stable ; l'upsert est limité au même deck. Le deck doit donc lui aussi être
identifiable de manière stable.

**Confirmé :**

| Champ | Type | Présence | Rôle |
|---|---|---|---|
| `schemaVersion` | Entier | Obligatoire | Valeur exacte `2`. |
| `uid` | Chaîne identifiante | Facultatif dans le YAML | Identité stable du deck. Générée à la compilation si absente. |
| `title` | Chaîne | Obligatoire | Nom non vide du deck. |
| `language` | Chaîne BCP 47 | Facultatif | Langue commune aux cartes du deck, sans traduction automatique. |
| `cards` | Liste de cartes | Obligatoire | Au moins une carte ; l'ordre de la liste définit l'ordre de présentation initial. |

**Confirmé :** `language` est défini uniquement au niveau du deck, sans surcharge par carte.

L'extension du fichier compilé est `.bdeck`. Le choix du codec binaire reste ouvert.

## 3. Contrat d'une carte

### 3.1 Champs

| Champ | Type | Présence | Rôle |
|---|---|---|---|
| `uid` | Chaîne identifiante | Facultatif dans le YAML | Identité stable de la carte ; générée à la compilation si absente. |
| `instructions` | Pseudo-Markdown | Facultatif | Consigne propre à cette carte. |
| `question` | Pseudo-Markdown | Facultatif individuellement | Texte et références composant la question. |
| `answer` | Pseudo-Markdown | Facultatif individuellement | Texte et références composant la réponse. |
| `elements` | Liste ordonnée | Facultatif | Registre unique des images et contrôles de la carte. |
| `tags` | Liste de chaînes | Facultatif | Métadonnées de classement. |

**Confirmé :** l'explication et la justification font partie de `answer`, sans champ séparé.
Il n'existe pas de champ `type` au niveau de la carte.

L'absence de `elements` ou de `tags` équivaut à une liste vide. Les chaînes de contenu absentes ou
uniquement constituées d'espaces n'apportent aucun contenu.

### 3.2 Règle fondamentale de validité

**Confirmé :** la question et la réponse doivent chacune avoir du contenu après composition.

Il n'est pas nécessaire que leurs champs pseudo-Markdown soient renseignés. Le contenu peut être apporté par :

- du texte visible ;
- une ou plusieurs images ;
- des contrôles et leurs libellés, pour la question ;
- une correction générée à partir des réponses attendues des contrôles ;
- une combinaison de ces contenus.

Une question constituée uniquement d'une liste de cases à cocher est donc valide. Une question ou une réponse
constituée uniquement d'une image est également valide.

Une déclaration technique, un marqueur de mise en forme vide ou un UID ne constitue pas un contenu visible.
La consigne ne remplace pas une question manquante.

### 3.3 Consigne

**Confirmé :**

- La consigne est facultative.
- Elle concerne uniquement la carte qui la déclare, sans héritage depuis le deck.
- Elle est affichée au-dessus de la question dans un petit encadré discret, avec une typographie réduite.
- Cet encadré est gris, avec une bordure uniforme, sans barre latérale de citation.
- Elle accepte le même sous-ensemble de Markdown textuel que les autres champs.

L'encadré est un rendu du champ `instructions`, pas une prise en charge générale des citations Markdown `>`.

## 4. Pseudo-Markdown

### 4.1 Constructions supportées

**Confirmé :**

| Construction | Exemple |
|---|---|
| Texte et paragraphes | Paragraphes séparés par une ligne vide |
| Sauts de ligne | Retours à la ligne dans le contenu |
| Gras | `**important**` |
| Italique | `*important*` |
| Code inline | `` `valeur` `` |
| Listes | Éléments de liste |
| Insertion d'éléments déclarés | Référence vers une image ou un contrôle |

**Confirmé :**

- Chaque retour à la ligne est conservé comme saut de ligne visible.
- Les listes non ordonnées utilisent `- ` et les listes ordonnées `1. `, `2. `, etc.
- Cette première livraison prend en charge les listes à un seul niveau.
- Pour transformer un texte brut en pseudo-Markdown littéral, la règle normative d'échappement minimal est :
  - `\` devient `\\`, `*` devient `\*` et un accent grave devient un accent grave précédé de `\`.
  - Les accolades sont échappées une par une uniquement lorsqu'elles forment une paire `{{` ou `}}` :
    `{{id}}` devient `\{\{id\}\}`. Ne jamais produire `\{{`.
  - En début de ligne uniquement, `- ` devient `\- ` et `N. ` devient `N\. `, où `N` est une suite de chiffres ASCII.
  - Tous les autres caractères restent inchangés, y compris les accolades isolées, `[lien](url)`, `#`, `>`,
    `_` et la ponctuation `, . ? !`.
- Le code inline est délimité par une séquence d'accents graves. Si le contenu contient déjà une telle séquence,
  le délimiteur utilisé doit être plus long.
- Le contenu du code inline est affiché littéralement : ni Markdown ni référence d'élément ne sont interprétés.
- Le code inline est limité à une ligne. Les blocs de code, notamment les blocs délimités par trois accents graves,
  ne sont pas pris en charge.
- Les libellés des contrôles et de leurs options restent du texte simple.
- Dans les instructions, la question et la réponse, les URL visibles commençant par `http://`, `https://`
  ou `www.` sont détectées automatiquement et deviennent cliquables, y compris dans le texte en gras ou italique.
  La ponctuation finale ne fait pas partie du lien. Les URL en code inline restent littérales et non cliquables.
  Seuls HTTP et HTTPS sont autorisés (`www.` utilise HTTPS). Un clic ouvre le navigateur par défaut ;
  aucun accès réseau n'est déclenché par le simple affichage d'une carte.

L'affichage des cartes dans « Paquets de révision » utilise le même composant de rendu que les bulles :
instructions, pseudo-Markdown, références, contrôles, images, réponse explicite ou générée et styles sont identiques.
La liste affiche la réponse révélée, sans créer de sollicitation ni modifier la progression ou l'historique.
Les commandes de révision et le cadre de la bulle restent propres au compagnon.

### 4.2 Hors périmètre de la première livraison

**Confirmé :** pas de HTML, de syntaxe de lien Markdown `[texte](url)`, de blocs de code, de tableaux, de titres, de citations Markdown ni d'autres
constructions Markdown. Pas d'audio, de vidéo ou de pièce jointe.

Les syntaxes Markdown non supportées restent du texte littéral. Elles ne déclenchent ni navigation,
ni téléchargement, ni exécution, hors détection des URL visibles décrite en 4.1.
Les références d'éléments mal formées ou invalides sont en revanche des erreurs
explicites, et non du contenu supprimé silencieusement.

### 4.3 Références d'éléments

**Syntaxe confirmée :**

```text
{{identifiant-element}}
```

Le type de l'élément est défini dans `elements`, pas dans la référence.

```text
Observez le schéma :

{{architecture}}

Le service à choisir est {{storage}}.

- Cette affirmation est-elle correcte ? {{statement}}
- {{public-access}}
```

**Confirmé :**

- Un identifiant est unique dans toute la carte, sans distinction de casse.
- Il commence et se termine par une lettre ASCII ou un chiffre. À l'intérieur, `_` et `-` sont également autorisés.
- Un identifiant d'un seul caractère alphanumérique est valide.
- Les minuscules sont acceptées dans la source et converties en majuscules ASCII à la compilation.
- La normalisation concerne les UID du deck et des cartes, les identifiants d'éléments et d'options,
  leurs références et les valeurs `expected` qui référencent une option ; pas les libellés ni les chemins d'images.
- Deux identifiants tels que `storage` et `STORAGE` constituent un doublon, pas deux éléments différents.
- Les valeurs identifiantes sont des chaînes, jamais des nombres. En YAML, les UID et les identifiants sont écrits
  entre guillemets, en particulier les valeurs numériques comme `"1"`.
- Les identifiants `"1"` et `"01"` sont distincts et ne sont jamais convertis en nombres.
- Un GUID valide est une chaîne identifiante valide, mais le format GUID n'est pas obligatoire.
- Un élément ne peut être référencé qu'une seule fois dans la carte pour cette première livraison.
- Une référence inconnue est une erreur.
- `\{{identifiant}}` affiche littéralement `{{identifiant}}`.
- La portée d'une référence est toujours la carte courante, jamais une autre carte.

## 5. Registre unique des éléments

### 5.1 Rattachement et affichage

**Confirmé :** images et contrôles sont déclarés dans une seule liste `elements`. Ils peuvent être insérés dans
le pseudo-Markdown. Les éléments non référencés ne disparaissent pas : ils sont affichés après le contenu
de leur section, dans l'ordre de déclaration.
Les checkboxes non référencées consécutives forment un groupe compact : leur espacement est celui de deux
lignes de texte successives, sans saut de paragraphe entre les cases.
Un espace de paragraphe sépare le contenu visible de la section, chaque image et chaque groupe de contrôles.
Il n'est ajouté que si du contenu précède effectivement le bloc, sans cumul avec les marges propres aux images
ni double espace si un saut de paragraphe termine déjà le texte.
Après révélation, les retours de correction conservent leur espacement supplémentaire à l'intérieur du groupe,
sans modifier l'espace de paragraphe entre le groupe et une image.

Chaque élément possède les champs communs suivants :

| Champ | Présence | Rôle |
|---|---|---|
| `id` | Obligatoire | Identifiant local utilisé par les références pseudo-Markdown. Distinct de l'UID de la carte. |
| `kind` | Obligatoire | Nature de l'élément : `image`, `checkbox`, `radio` ou `select`. |
| `section` | Obligatoire | Rattachement à `question` ou `answer`. |

La section est nécessaire même avec un registre commun : elle indique notamment où placer un élément sans référence,
et empêche d'afficher une image de correction avant la révélation.

**Confirmé pour cette première livraison :**

- Une référence doit se trouver dans la section déclarée par l'élément.
- Les contrôles sont rattachés à `question` ; la réponse présente une correction, pas un second questionnaire.
- Les images peuvent être rattachées à `question` ou à `answer`.
- `instructions` contient du pseudo-Markdown textuel, sans insertion d'éléments.

Les cases à cocher et les options radio sont sans cadre autour du libellé et du contrôle, y compris après
révélation. Leurs couleurs et libellés de correction sont conservés.
Les fonds de correction disposent d'un espacement intérieur et sont séparés entre les choix ;
les libellés des options d'un même groupe radio restent alignés. Dans les cartes, les indicateurs radio
mesurent 14 px (point intérieur de 6 px), sans réduire le texte ni la zone cliquable au seul indicateur.
Les contrôles ont une hauteur compacte correspondant à une ligne de texte, hors libellés multilignes et correction.

### 5.2 Images

| Champ spécifique | Présence | Rôle |
|---|---|---|
| `asset` | Obligatoire | Chemin relatif de l'image dans le dossier fourni au compilateur. |
| `alt` | Facultatif | Texte alternatif, recommandé pour l'accessibilité. |

**Confirmé :** plusieurs images peuvent être déclarées, placées dans le texte ou affichées après celui-ci.
Une image seule peut constituer la question ou la réponse.

**Confirmé :**

- Les images sont embarquées dans le fichier compilé.
- Les références distantes, chemins absolus et chemins sortant du dossier d'images sont refusés.
- Aucun téléchargement distant n'est nécessaire pour lire un deck.
- Une image manquante ou illisible bloque la compilation.

### 5.3 Case à cocher : `checkbox`

| Champ spécifique | Présence | Rôle |
|---|---|---|
| `label` | Obligatoire | Texte non vide affiché avec la case, y compris lors d'une insertion dans le texte. |
| `expected` | Facultatif | Booléen : la case doit être cochée (`true`) ou décochée (`false`). |

L'absence de `expected` signifie que la correction automatique n'est pas disponible. Elle ne signifie pas `false`.

Plusieurs cases peuvent être déclarées sur la même carte, notamment pour représenter un QCM à réponses multiples.

### 5.4 Groupe radio : `radio`

| Champ spécifique | Présence | Rôle |
|---|---|---|
| `label` | Facultatif | Intitulé du groupe. |
| `options` | Obligatoire | Liste ordonnée des options proposées. |
| `expected` | Facultatif | Identifiant de l'unique option correcte. |
| `layout` | Facultatif | Disposition des options : `stacked` ou `inline`. Par défaut : `stacked`. |

Chaque option possède un `id` et un `label` non vide. Les identifiants sont uniques dans le groupe.
Une seule option peut être sélectionnée, indépendamment des autres groupes de la carte.

Au moins deux options sont requises, sans présélection. Les mêmes règles de syntaxe et de normalisation
s'appliquent aux identifiants d'options et aux identifiants d'éléments.
Les groupes radio conservent le rendu vertical existant par défaut. Avec `layout: inline`, les options sont
présentées côte à côte dans l'ordre déclaré et continuent sur la ligne suivante quand la largeur disponible
ne suffit plus. Le groupe reste sélectionnable comme un seul groupe radio ; chaque option demeure accessible
au clavier et possède un libellé accessible. Cette disposition ne s'applique qu'au groupe concerné.
La valeur est conservée à la compilation et à la décompilation. Dans les anciens fichiers compilés où
`layout` est absent, le rendu reste vertical.

Une référence au groupe, par exemple `{{region}}`, place le groupe à cet endroit dans le texte de la question.
Le champ `layout` contrôle l'orientation de ses options, pas le placement du groupe dans la question.
`layout` n'est pas applicable à `checkbox` ou `select`.

### 5.5 Liste déroulante : `select`

Le contrat est le même que pour `radio`, avec un rendu sous forme de liste déroulante.

**Confirmé :** plusieurs listes déroulantes peuvent être insérées dans une même question pour représenter plusieurs
trous. Chaque liste possède ses propres choix et sa réponse attendue facultative.

Un état initial vide permet de laisser le trou sans réponse. Une liste non référencée est affichée
sous la question comme les autres contrôles.
À l'état vide, le select affiche « Choisir une réponse… » (localisé selon la langue de l'interface).
Cet indicateur n'est ni configurable dans le deck, ni une option sélectionnable ; aucune réponse n'est présélectionnée.

## 6. Réponse explicite et réponse générée

### 6.1 Réponse explicite

**Confirmé :** `answer` contient à la fois la réponse et son éventuelle explication. Des images de section `answer`
peuvent compléter ou remplacer entièrement le texte.

Un contrôle sans réponse attendue est autorisé si une réponse explicite permet à l'utilisateur de se corriger.
Le compilateur vérifie la présence de contenu, pas l'exactitude pédagogique d'une réponse ou d'une image.

### 6.2 Génération

**Confirmé :** une réponse peut être générée si tous les contrôles déclarés ont une réponse attendue.

**Règle confirmée :**

1. Si la section `answer` produit du contenu explicite, ce contenu est utilisé sans ajout automatique de texte.
2. Sinon, s'il existe au moins un contrôle et que chacun possède `expected`, la réponse est générée.
3. Sinon, la carte est invalide : sa réponse est vide et ne peut pas être générée complètement.

La génération suit l'ordre d'affichage des contrôles. Elle restitue leur libellé et la réponse attendue :

- `checkbox` : affirmation et état attendu, coché ou décoché ;
- `radio` et `select` : intitulé ou identifiant du contrôle, puis libellé de la bonne option.

La correction visuelle des contrôles disposant de `expected` reste disponible même avec une réponse explicite.
La zone de réponse conserve son fond discret, sans barre latérale colorée de citation.

## 7. Cycle de révision

### Confirmé

1. L'application affiche la consigne éventuelle et la question composée.
2. L'utilisateur effectue ses choix.
3. Il clique sur « Révéler la réponse », même si certains contrôles sont sans réponse.
4. Les contrôles corrigibles sont annotés ; la réponse composée est affichée.
5. L'utilisateur s'auto-évalue. Cette autoévaluation reste le résultat utilisé pour la répétition.

Les contrôles sans `expected` ne sont pas marqués automatiquement justes ou faux.
La réponse explicite sert alors de correction.

**Correction confirmée :**

- Les sélections sont figées après révélation.
- Un choix correct est signalé en vert ; un choix incorrect en rouge.
- Une bonne option non sélectionnée est signalée comme manquée, avec la bonne réponse indiquée.
- Pour une case attendue cochée mais laissée décochée, l'état est « bonne réponse manquée ».
- Une case attendue décochée et laissée décochée reste neutre : ni couleur de correction ni libellé
  « bonne réponse ». Si elle est cochée, elle est signalée comme une mauvaise réponse.
- Les statuts ne reposent pas uniquement sur la couleur : ils ont également un libellé accessible.
- Aucun résultat automatique ne remplace l'autoévaluation et aucun choix de contrôle n'alimente directement
  le planificateur.

## 8. UID et mise à jour par import

### 8.1 Compilation et décompilation

**Confirmé :**

- `uid` est facultatif pour une carte dans le YAML.
- Un GUID est généré à la compilation s'il manque.
- Un UID fourni est conservé ; une recompilation ne le remplace pas.
- Le fichier compilé contient les UID, et la décompilation les restitue dans le YAML.
- Les mises à jour sont limitées au même deck, pas à l'ensemble des decks installés.

La même règle de génération et de conservation s'applique à l'UID du deck. Un UID fourni est une chaîne
respectant les règles d'identifiant de la section 4.3 ; les formes GUID restent acceptées, sans être obligatoires.
Les UID invalides et les doublons après normalisation en majuscules sont des erreurs.

L'UID du deck identifie ce deck dans le stockage local. Les UID de cartes sont uniques dans leur deck.
Les UID et identifiants sont lus comme des chaînes, sans conversion numérique : `"1"` et `"01"` sont distincts.
Les valeurs numériques doivent être citées dans le YAML pour rester des chaînes.

Attention : deux compilations indépendantes d'un YAML sans UID produisent de nouvelles identités.
Le parcours garantissant une identité stable est :

```text
Deck compilé -> décompilation avec UID -> modification du YAML -> recompilation -> import
```

Le compilateur propose l'écriture d'un YAML enrichi des UID générés dans un fichier de sortie distinct.
Réutiliser ce fichier stabilise les compilations suivantes. Le YAML d'origine n'est jamais réécrit implicitement.

### 8.2 Upsert

La compilation ne modifie pas SQLite. C'est l'import dans l'application qui applique l'upsert.

**Contrat confirmé :**

| Situation | Résultat |
|---|---|
| UID du deck inconnu | Création d'un nouveau deck local. |
| Même UID de deck, même UID de carte | Mise à jour du contenu de la carte existante. |
| Même UID de deck, nouvel UID de carte | Ajout d'une carte. |
| Carte locale du même deck absente du fichier importé | Suppression de la carte active, avec conservation de l'historique pour les statistiques. |
| Même UID de carte dans un autre deck | Aucune modification du premier deck. |

La progression et l'historique sont conservés lors d'une mise à jour de contenu.

Un UID absent du fichier signifie ici qu'une carte locale n'y figure plus. Il ne faut pas confondre ce cas avec une
carte YAML sans champ `uid`, qui reçoit une nouvelle identité à la compilation.

Avant confirmation, l'interface présente un bilan léger : « n cartes ajoutées, m modifiées, o supprimées ».
La confirmation autorise le remplacement des contenus différents, y compris les modifications locales,
et les suppressions annoncées. Annuler ne modifie rien. L'import confirmé est transactionnel.

L'ordre des cartes actives suit celui du fichier importé. Les cartes supprimées ne participent plus aux révisions,
mais leurs événements passés restent disponibles pour les statistiques.

Les cartes retirées sont archivées avec `is_active = 0`, sans supprimer leur ligne, leur progression ou leurs
événements. Si leur UID réapparaît dans le même deck, la ligne existante est réactivée et mise à jour :
son identité locale et son historique sont conservés, sans duplication. Cette restauration est transactionnelle,
comme le reste de l'import.

### 8.3 Données locales déjà installées

La migration attribue des UID stables aux decks et cartes existants, sans perte de progression ou d'historique.
Les exports suivants conservent ces UID.

Un deck externe compilé indépendamment n'est pas associé automatiquement à ces données par titre ou texte.
Un éventuel rattachement doit être explicite, pas fondé sur une fusion heuristique.

## 9. Limites et images

Les limites suivantes sont confirmées et indépendantes les unes des autres.
Un Mio vaut 1 048 576 octets ; les plafonds en caractères portent sur les points de code Unicode.

| Objet | Limite |
|---|---|
| Formats d'image | PNG et JPEG uniquement. |
| Image individuelle | 4 Mio et 16 000 000 pixels maximum, largeur multipliée par hauteur. |
| Cartes par deck | De 1 à 5 000. |
| Fichier YAML source | 50 Mio. |
| Fichier compilé | 50 Mio. |
| Images cumulées après extraction | 50 Mio. |
| Éléments par carte | 100 maximum. |
| Options par radio ou dropdown | De 2 à 100. |
| Champ pseudo-Markdown | 100 000 caractères maximum. |

Les images compilées et décompilées gardent leurs octets d'origine, sans recompression.

## 10. Exemple de deck source

Cet exemple illustre le contrat accepté par l'outil ; les deux images indiquées doivent être fournies.
Les chemins `asset` sont relatifs au dossier d'images fourni séparément.
Les identifiants en minuscules y sont autorisés ; ils seront normalisés en majuscules à la compilation,
y compris dans les références et les réponses attendues.

```yaml
schemaVersion: 2
uid: "DECK-1"
title: "Exemples Azure"
language: fr
cards:
  - uid: "1"
    instructions: "Pour chaque affirmation, choisissez la bonne réponse."
    question: |
      Observez l'architecture :

      {{architecture}}

      - Le stockage à utiliser est {{storage}}.
      - Une identité managée évite un secret applicatif. {{identity}}
      - {{public-access}}
      - Région de déploiement : {{region}}.
    elements:
      - id: architecture
        kind: image
        section: question
        asset: architecture.png
        alt: "Application connectée à un service de stockage."
      - id: storage
        kind: select
        section: question
        options:
          - id: blob
            label: "Azure Blob Storage"
          - id: files
            label: "Azure Files"
        expected: blob
      - id: identity
        kind: radio
        section: question
        options:
          - id: option-yes
            label: "Oui"
          - id: option-no
            label: "Non"
        expected: option-yes
      - id: region
        kind: radio
        section: question
        layout: inline
        options:
          - id: east
            label: "East US"
          - id: west
            label: "West Europe"
        expected: east
      - id: public-access
        kind: checkbox
        section: question
        label: "Le stockage doit être accessible publiquement."
        expected: false
    tags:
      - azure
      - stockage

  - uid: "01"
    question: "Reproduisez mentalement l'architecture cible."
    elements:
      - id: correction
        kind: image
        section: answer
        asset: architecture-corrigee.png
        alt: "Architecture cible corrigée."

  - uid: "QUESTION-A"
    question: "Le stockage à choisir est {{storage}}."
    answer: |
      Choisissez **Azure Blob Storage** pour conserver ces objets.

      Cette justification est la correction, sans évaluation automatique du menu.
    elements:
      - id: storage
        kind: select
        section: question
        options:
          - id: blob
            label: "Azure Blob Storage"
          - id: files
            label: "Azure Files"
```

- Première carte : réponse générée ; tous les contrôles ont une correction.
- Deuxième carte : réponse composée d'une image seule ; UID généré à la compilation.
- Troisième carte : réponse explicite ; pas de correction automatique pour le menu sans `expected`.

Exemple de carte sans champ `question`, avec une question constituée uniquement de contrôles :

```yaml
answer: "Seule la première affirmation est correcte."
elements:
  - id: first
    kind: checkbox
    section: question
    label: "Première affirmation."
    expected: true
  - id: second
    kind: checkbox
    section: question
    label: "Deuxième affirmation."
    expected: false
```

## 11. Validation et sécurité

- Un champ inconnu, une propriété YAML dupliquée ou un type d'élément inconnu provoque une erreur explicite.
- Aucun champ absent n'est assimilé à une réponse attendue implicite.
- Les erreurs indiquent la carte, le champ ou l'élément concerné et, si possible, la ligne du YAML.
- Les identifiants d'options sont uniques dans leur contrôle ; `expected` doit référencer une option existante.
- Un deck sans carte, une question composée vide ou une réponse composée non générable sont refusés.
- Le YAML est traité comme des données : pas de construction d'objets arbitraires ni d'exécution de tags.
- L'extraction des images à la décompilation ne peut pas écrire hors du dossier de sortie choisi.
- Le lecteur binaire valide le contenu ; l'application ne fait pas confiance à un fichier parce qu'il est compilé.
- Une version non supportée est refusée explicitement.
- L'outil ne récupère pas automatiquement de contenu distant et ne transmet pas les sources à un service tiers.

L'outil permet une validation seule de la source ou du fichier compilé, sans générer de sortie.
La compilation valide par défaut. L'option permettant d'ignorer la validation métier n'ignore jamais les protections
de sécurité, les limites ou la cohérence nécessaire à l'encodage.
L'application valide toujours le fichier compilé. Voir [le contrat de l'outil](13-outil-decks.md).

## 12. Critères d'acceptation

Ces critères guident les tests du parseur, du codec, de l'outil, de la persistance et du rendu WPF.

1. Une carte texte seule est compilable et révisable.
2. Une question faite uniquement de contrôles est acceptée si sa réponse est explicite ou générable.
3. Une question ou une réponse faite uniquement d'images est acceptée.
4. Une carte mélange images, menus, radios et cases dans le texte, sans type de carte explicite.
5. Les éléments non référencés apparaissent dans leur section, sans révéler prématurément une correction.
6. Des réponses attendues partielles sont acceptées avec une réponse explicite ; seuls les contrôles corrigibles
   sont évalués automatiquement.
7. La révélation est possible sans avoir rempli tous les contrôles.
8. L'autoévaluation reste indépendante de la correction automatique.
9. L'absence de réponse explicite ne permet une génération que si tous les contrôles ont leur réponse attendue.
10. Le cycle compilation, décompilation, recompilation conserve les UID présents et le contenu du deck.
11. Un radio sans `layout` conserve son rendu vertical ; `layout: inline` affiche les options horizontalement,
    avec retour à la ligne quand l'espace manque, sans changer l'ordre, la sélection unique, la correction ni
    l'accessibilité du groupe.
12. Un import avec les mêmes UID de deck et de carte met à jour la carte sans en créer une seconde.
13. Un UID de carte identique dans un autre deck ne modifie pas le premier deck.
14. Un réimport retire les cartes absentes des révisions sans supprimer leur historique statistique.
15. Les identifiants locaux sont normalisés en majuscules et leurs collisions sont détectées sans distinction de casse.
16. Une entrée invalide, une image manquante ou une référence inconnue est signalée sans perte silencieuse.
17. La validation seule n'écrit aucun fichier ; les contrôles de sécurité restent actifs même en compilation
    sans validation métier.

## 13. Mise en oeuvre et limites

- Le codec `.bdeck` est une archive ZIP avec un `manifest.json` typé et versionné et des images embarquées
  sous `images/{cardUid}/{elementId}.bin`. Leurs octets d'origine sont conservés.
- Les commandes de validation, compilation, décompilation, information et transformation pseudo-Markdown
  sont décrites dans [la spécification 13](13-outil-decks.md), avec la grammaire `<famille> <verbe>`.
  La conversion JSON historique appartient à la famille `legacy` et est détaillée séparément dans
  [la spécification 14](14-conversion-legacy-decks.md). La validation des images nécessite Windows.
- SQLite conserve les cartes composées, y compris les questions ou réponses constituées uniquement d'images
  ou de contrôles, sans inventer de texte de remplacement.
- L'export applicatif conserve les UID et les contenus, sans progression. Les cartes v2 se modifient dans leur
  source YAML, puis se recompilent et se réimportent ; l'ancien éditeur de texte est désactivé pour ces cartes.
- La bibliothèque reconnaît un deck déjà importé par son UID, même renommé, mais jamais par son seul titre.
- Aucune action de rattachement d'identités différentes n'est proposée. Un tel rapprochement reste à définir
  explicitement avant une éventuelle implémentation.

Les contrôles de lecture YAML, d'extraction et de taille restent obligatoires ; leurs choix d'implémentation
ne doivent pas affaiblir les garanties décrites ici.
