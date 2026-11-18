# Correspondances : forme de question → carte `.bdeck`

Le format n'a que 4 éléments (`image`, `checkbox`, `radio`, `select`) et du pseudo-Markdown. Chaque forme de
question source a une représentation fixe, ou un refus. Note toute représentation dégradée dans le rapport.

Les exemples montrent une carte, sous `cards:`. Leurs UID suivent le compteur du deck (`'Q0001'`,
`'Q0002'`), comme le prescrit `SKILL.md`. Les textes copiés d'une source passent par `<deck> text escape` et `<deck> text code`.

Dans un bloc `|-`, chaque retour à la ligne s'affiche. Écris donc chaque paragraphe sur une seule ligne,
même longue.

## Table

| Forme source | Représentation | Statut | Exemple |
|---|---|---|---|
| Question ouverte, réponse courte, définition | `question` et `answer` en texte | Pris en charge | 1 |
| Choix unique, « best answer » | `radio` | Pris en charge | 2 |
| Choix multiple, « choisissez N réponses » | 1 `checkbox` par option, cardinalité dans `instructions` | Pris en charge | 3 |
| Série Oui/Non par affirmation | Liste d'affirmations, 1 `radio` Oui/Non par affirmation | Pris en charge | 4 |
| Phrase à trous à choix, hot area à listes déroulantes | 1 `select` inséré par trou | Pris en charge | 5 |
| Code à trous à choix | Code inline ligne par ligne, 1 `select` par trou | Pris en charge | 6 |
| Classement, build list | 1 `select` par position, mêmes options dans chaque liste | Dégradé : l'unicité des choix n'est pas contrôlée | 7 |
| Appariement, glisser-déposer vers des cibles | 1 `select` par cible, les sources en options | Dégradé : même limite | 8 |
| Catégorisation | 1 `select` par élément, les catégories en options | Dégradé : même limite | 8 |
| Hot area sur image, active screen | Image + `radio` qui nomme les zones | Dégradé : le clic sur l'image disparaît | 9 |
| Étude de cas | Scénario répété dans chaque carte, repère dans `instructions` | Dégradé : pas de contexte partagé | 10 |
| Série problème-solution (« la solution répond-elle à l'objectif ? ») | 1 carte par solution, `radio` Oui/Non | Pris en charge | 11 |
| Trou libre, valeur numérique, date | Trou visible dans `question`, valeur dans `answer` | Dégradé : autoévaluation seule | 12 |
| Lab, simulation | Tâche dans `question`, étapes dans `answer` | Dégradé : pas d'environnement | 13 |
| Correction sous forme de schéma | Image en section `answer` | Pris en charge | 14 |
| Pièce en tableau | Liste dans le texte, ou image | Dégradé : pas de tableau | 10 |
| Pièce en code sans trou | Code inline ligne par ligne, ou image si le code est long | Pris en charge | 6 |
| Arbre à construire | Aucune | Refusé | |
| Téléversement de fichier, signature, zone libre sur image | Aucune | Refusé | |
| Logique conditionnelle, crédit partiel, ordre aléatoire des options | Aucune (l'ordre des options est fixe) | Refusé | |
| Question sans clé ni explication | Aucune, sauf si l'utilisateur fournit la clé | Refusé | |

## Exemples

### 1. Question ouverte

```yaml
  - uid: 'Q0001'
    question: |-
      Quelle commande Azure CLI liste les groupes de ressources de l'abonnement courant ?
    answer: |-
      `az group list`
    tags: ['az-104', 'gouvernance']
```

### 2. Choix unique

```yaml
  - uid: 'Q0002'
    question: |-
      Vous devez stocker des millions d'images servies par une application web. Quel service utilisez-vous ?
    answer: |-
      **Azure Blob Storage**.

      Le stockage Blob est conçu pour les objets non structurés à grande échelle.
    elements:
      - id: 'service'
        kind: radio
        section: question
        options:
          - id: 'blob'
            label: 'Azure Blob Storage'
          - id: 'files'
            label: 'Azure Files'
          - id: 'queue'
            label: 'Azure Queue Storage'
        expected: 'blob'
```

### 3. Choix multiple

Mets `expected` sur chaque case. La cardinalité de la source va dans `instructions`.

```yaml
  - uid: 'Q0003'
    instructions: |-
      Choisissez 2 réponses.
    question: |-
      Quels protocoles de partage de fichiers Azure Files prend-il en charge ?
    answer: |-
      SMB et NFS.
    elements:
      - id: 'smb'
        kind: checkbox
        section: question
        label: 'SMB'
        expected: true
      - id: 'nfs'
        kind: checkbox
        section: question
        label: 'NFS'
        expected: true
      - id: 'ftp'
        kind: checkbox
        section: question
        label: 'FTP'
        expected: false
      - id: 'iscsi'
        kind: checkbox
        section: question
        label: 'iSCSI'
        expected: false
```

Sans explication, `answer` peut être omis : la correction est générée à partir des cases.

### 4. Série Oui/Non

Un `radio` par affirmation. Un `radio` force un choix explicite, alors qu'une case laissée décochée ne
distingue pas « non » de « sans réponse ». Les affirmations passent par la commande `text escape --keep-lists`.
Avec un CLI qui prend en charge `layout`, `inline` affiche les options côte à côte ; sans ce champ,
elles restent verticales.

```yaml
  - uid: 'Q0004'
    instructions: |-
      Pour chaque affirmation, choisissez Oui ou Non.
    question: |-
      - Une identité managée attribuée par le système est supprimée avec sa ressource. {{s1}}
      - Une identité managée attribuée par l'utilisateur peut servir à plusieurs ressources. {{s2}}
    elements:
      - id: 's1'
        kind: radio
        section: question
        layout: inline
        options:
          - id: 'oui'
            label: 'Oui'
          - id: 'non'
            label: 'Non'
        expected: 'oui'
      - id: 's2'
        kind: radio
        section: question
        layout: inline
        options:
          - id: 'oui'
            label: 'Oui'
          - id: 'non'
            label: 'Non'
        expected: 'oui'
```

Les identifiants d'options sont uniques par contrôle : `oui` et `non` se répètent sans conflit.

### 5. Phrase à trous à choix

```yaml
  - uid: 'Q0005'
    question: |-
      Pour écrire des journaux en ajout seul, utilisez des blobs {{type}}.
    elements:
      - id: 'type'
        kind: select
        section: question
        options:
          - id: 'blocs'
            label: 'de blocs'
          - id: 'ajout'
            label: 'd''ajout'
          - id: 'pages'
            label: 'de pages'
        expected: 'ajout'
```

### 6. Code à trous

Écris le code source avec un marqueur `⟦id⟧` par trou, puis convertis-le avec la commande `text code` :
`<deck> text code code.txt`. Chaque ligne devient un code inline, et chaque trou reste hors du code.

Entrée `code.txt` :

```text
az storage account create \
    --name stcontoso01 \
    --sku ⟦sku⟧ \
    --kind ⟦kind⟧
```

Carte :

```yaml
  - uid: 'Q0006'
    question: |-
      Vous devez créer un compte de stockage v2 à redondance locale. Complétez la commande.

      `az storage account create \`
      `    --name stcontoso01 \`
      `    --sku `{{sku}}` \`
      `    --kind `{{kind}}
    elements:
      - id: 'sku'
        kind: select
        section: question
        options:
          - id: 'standard-lrs'
            label: 'Standard_LRS'
          - id: 'standard-grs'
            label: 'Standard_GRS'
          - id: 'premium-lrs'
            label: 'Premium_LRS'
        expected: 'standard-lrs'
      - id: 'kind'
        kind: select
        section: question
        options:
          - id: 'storagev2'
            label: 'StorageV2'
          - id: 'blobstorage'
            label: 'BlobStorage'
          - id: 'filestorage'
            label: 'FileStorage'
        expected: 'storagev2'
```

Le code garde son indentation et s'affiche en police à chasse fixe. Un code sans trou suit la même méthode,
sans marqueur.

### 7. Classement (build list)

Un `select` par position, avec toutes les actions en options, distracteurs compris. Chaque `select` répète la
liste complète d'options : les ancres et alias YAML sont refusés.

```yaml
  - uid: 'Q0007'
    instructions: |-
      Certaines actions ne servent pas.
    question: |-
      Une application App Service doit lire un secret Key Vault sans secret applicatif. Placez les actions dans l'ordre.

      1. {{etape1}}
      2. {{etape2}}
      3. {{etape3}}
    answer: |-
      1. Activer l'identité managée de l'application.
      2. Accorder à cette identité l'accès aux secrets du coffre.
      3. Référencer le secret dans les paramètres de l'application.
    elements:
      - id: 'etape1'
        kind: select
        section: question
        options:
          - id: 'identite'
            label: 'Activer l''identité managée de l''application'
          - id: 'acces'
            label: 'Accorder l''accès aux secrets du coffre'
          - id: 'reference'
            label: 'Référencer le secret dans les paramètres'
          - id: 'principal'
            label: 'Créer un principal de service avec un secret'
        expected: 'identite'
      - id: 'etape2'
        kind: select
        section: question
        options:
          - id: 'identite'
            label: 'Activer l''identité managée de l''application'
          - id: 'acces'
            label: 'Accorder l''accès aux secrets du coffre'
          - id: 'reference'
            label: 'Référencer le secret dans les paramètres'
          - id: 'principal'
            label: 'Créer un principal de service avec un secret'
        expected: 'acces'
      - id: 'etape3'
        kind: select
        section: question
        options:
          - id: 'identite'
            label: 'Activer l''identité managée de l''application'
          - id: 'acces'
            label: 'Accorder l''accès aux secrets du coffre'
          - id: 'reference'
            label: 'Référencer le secret dans les paramètres'
          - id: 'principal'
            label: 'Créer un principal de service avec un secret'
        expected: 'reference'
```

Le nombre de positions révèle le nombre d'étapes. Si la source le cache, note cette perte dans le rapport.

### 8. Appariement et catégorisation

Appariement : un `select` par cible, les sources en options. Catégorisation : un `select` par élément, les
catégories en options.

```yaml
  - uid: 'Q0008'
    instructions: |-
      Un service peut servir plusieurs fois ou pas du tout.
    question: |-
      Associez chaque besoin au service de stockage.

      - Partage de fichiers monté en SMB : {{besoin1}}
      - Messages entre composants d'une application : {{besoin2}}
    elements:
      - id: 'besoin1'
        kind: select
        section: question
        options:
          - id: 'files'
            label: 'Azure Files'
          - id: 'queue'
            label: 'Azure Queue Storage'
          - id: 'table'
            label: 'Azure Table Storage'
        expected: 'files'
      - id: 'besoin2'
        kind: select
        section: question
        options:
          - id: 'files'
            label: 'Azure Files'
          - id: 'queue'
            label: 'Azure Queue Storage'
          - id: 'table'
            label: 'Azure Table Storage'
        expected: 'queue'
```

Recopie la consigne de réutilisation de la source dans `instructions` (« chaque service sert une seule fois »,
« un service peut servir plusieurs fois »).

### 9. Hot area sur image, active screen

L'image montre l'écran. Un `radio` nomme les zones cliquables.

```yaml
  - uid: 'Q0009'
    question: |-
      Vous devez autoriser le trafic HTTPS entrant vers la machine virtuelle. Quelle zone de l'écran sélectionnez-vous ?

      {{ecran}}

      {{zone}}
    elements:
      - id: 'ecran'
        kind: image
        section: question
        asset: 'vm01-portail.png'
        alt: 'Page de la machine virtuelle vm01 dans le portail Azure, menu de gauche visible.'
      - id: 'zone'
        kind: radio
        section: question
        options:
          - id: 'reseau'
            label: 'Paramètres réseau'
          - id: 'disques'
            label: 'Disques'
          - id: 'taille'
            label: 'Taille'
        expected: 'reseau'
```

### 10. Étude de cas

Il n'existe pas de contexte partagé entre cartes. Répète dans chaque carte la partie du scénario utile à la
question, et repère la carte dans `instructions`. Convertis les tableaux du scénario en listes, ou en images
s'ils sont trop larges.

```yaml
  - uid: 'Q0010'
    instructions: |-
      Étude de cas Contoso, question 2 sur 5.
    question: |-
      **Contexte**

      Contoso héberge 40 machines virtuelles dans la région France Central.

      - Exigence 1 : les sauvegardes sont conservées 90 jours.
      - Exigence 2 : une restauration doit être possible dans une autre région.

      **Question**

      Quelle redondance choisissez-vous pour le coffre Recovery Services ? {{redondance}}
    elements:
      - id: 'redondance'
        kind: select
        section: question
        options:
          - id: 'lrs'
            label: 'Stockage localement redondant (LRS)'
          - id: 'grs'
            label: 'Stockage géoredondant (GRS)'
        expected: 'grs'
```

Une pièce image répétée sur plusieurs cartes est stockée une fois par carte : surveille la limite de 50 Mio.

### 11. Série problème-solution

Une carte par solution proposée, avec le même objectif répété.

```yaml
  - uid: 'Q0011'
    instructions: |-
      Cette question fait partie d'une série qui présente le même objectif avec des solutions différentes.
    question: |-
      **Objectif** : empêcher la suppression accidentelle d'un groupe de ressources.

      **Solution** : vous appliquez un verrou de type `CanNotDelete` au groupe de ressources.

      La solution répond-elle à l'objectif ? {{reponse}}
    answer: |-
      Oui. Un verrou `CanNotDelete` autorise la lecture et la modification, mais bloque la suppression.
    elements:
      - id: 'reponse'
        kind: radio
        section: question
        options:
          - id: 'oui'
            label: 'Oui'
          - id: 'non'
            label: 'Non'
        expected: 'oui'
```

### 12. Trou libre

Le format n'a pas de champ de saisie. Le trou reste visible, la valeur va dans `answer`, et l'utilisateur
s'autoévalue.

```yaml
  - uid: 'Q0012'
    question: |-
      Complétez : le port TCP par défaut du protocole RDP est ______.
    answer: |-
      3389.
```

### 13. Lab, simulation

```yaml
  - uid: 'Q0013'
    instructions: |-
      Tâche pratique : décrivez les étapes, puis révélez la réponse.
    question: |-
      Créez un groupe de ressources `rg-lab` dans la région France Central, puis un compte de stockage `stlab01` dans ce groupe.
    answer: |-
      1. `az group create --name rg-lab --location francecentral`
      2. `az storage account create --name stlab01 --resource-group rg-lab --sku Standard_LRS`
```

### 14. Correction sous forme de schéma

```yaml
  - uid: 'Q0014'
    question: |-
      Dessinez l'architecture cible : une application web, une base Azure SQL et un coffre Key Vault.
    elements:
      - id: 'schema'
        kind: image
        section: answer
        asset: 'architecture-cible.png'
        alt: 'Application web reliée à Azure SQL et à Key Vault par une identité managée.'
```
