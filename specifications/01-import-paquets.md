# Spécification 01 — importer des questions et gérer les paquets

> **Type :** produit/fonctionnalité. **Statut :** JSON v1 retenu et parseur implémenté ; vérifier son adéquation avec un
> exemple réel avant de finaliser le contrat.  
> **Décideur/exécutant :** porteur du projet. **Date :** 19/10/2026.

## 1. Résultat attendu

L’utilisateur peut sélectionner un fichier structuré, vérifier les questions-réponses reconnues et créer un paquet local
sans qu’une ligne invalide soit silencieusement transformée ou perdue.

**Vérification :** importer un fichier JSON de test conforme et plusieurs fichiers mal formés ou invalides ; comparer le
bilan et les cartes créées avec le contenu affiché avant confirmation.

## 2. Périmètre

### Inclus

- Sélection d’un fichier local, aperçu, validation et confirmation de création.
- Paquets nommés conservés localement ; liste, sélection du paquet actif, renommage et suppression.
- Question au format texte et/ou image ; une carte peut être uniquement illustrée. Une réponse peut aussi comporter une image facultative.
- Erreurs d’import explicites et associées à un enregistrement ou emplacement équivalent du format retenu.
- Export local d’un paquet au même format JSON v1, réimportable.

### Exclu

- Génération de questions/réponses par IA, OCR, interprétation libre de documents et exécution de contenu actif.
- Import de progression, de comptes, de droits, de partage ou de métadonnées distantes.
- Formats propriétaires de flashcards, dont Anki/APKG, jusqu’à décision distincte.
- Synchronisation automatique ou partage distant de paquets.

### Contrat JSON d’import — version 1

Le contrat est décrit visuellement dans [07 — Schéma visuel des données](07-schema-des-donnees.md) ; le schéma
machine-readable est [certif-buddy-package-v1.schema.json](schemas/certif-buddy-package-v1.schema.json).

JSON est le seul format d’import du MVP. Un fichier conforme est encodé en UTF-8 et représente un seul paquet. Le nom
dans `title` est proposé comme nom initial du paquet et reste modifiable dans l’aperçu.

```json
{
  "format": "certif-buddy",
  "schemaVersion": 1,
  "title": "Exemple de paquet",
  "cards": [
    {
      "type": "Card",
      "question": "Que signifie ... ?",
      "answer": "La réponse attendue.",
      "explanation": "Contexte ou moyen mnémotechnique facultatif.",
      "language": "fr",
      "tags": ["réseau", "fondamentaux"]
    },
    {
      "type": "QCM",
      "question": "Quels protocoles fonctionnent au-dessus de TCP ?",
      "choices": [
        { "text": "HTTP", "correct": true },
        { "text": "DNS sur UDP", "correct": false },
        { "text": "SMTP", "correct": true }
      ],
      "explanation": "Réponse facultative pour un QCM : elle reprend alors les bonnes réponses."
    }
  ]
}
```

| Chemin                         | Type               | Présence                   | Règles de validation                                                                                                                                                                                            |
|--------------------------------|--------------------|----------------------------|-----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `format`                       | chaîne             | obligatoire                | Valeur exacte `certif-buddy`.                                                                                                                                                                                   |
| `schemaVersion`                | entier             | obligatoire                | Valeur exacte `1`.                                                                                                                                                                                              |
| `title`                        | chaîne             | obligatoire                | Après suppression des espaces de bord, 1 à 100 caractères ; devient le nom proposé du paquet.                                                                                                                   |
| `cards`                        | tableau            | obligatoire                | De 1 à 5 000 cartes ; l’ordre du tableau définit l’ordre initial des cartes.                                                                                                                                    |
| `cards[].type`                 | chaîne             | facultatif                 | `Card` (question / réponse libre, valeur par défaut) ou `QCM` (choix de réponses) ; comparaison sans distinction de casse.                                                                                     |
| `cards[].question`             | chaîne             | conditionnelle              | Au moins un caractère non blanc, sauf si une image est fournie ; conservée comme texte brut. |
| `cards[].image`                | chaîne base64      | facultatif                  | Image PNG ou JPEG encodée en base64, 4 Mio maximum décodée. Elle peut constituer à elle seule la question. |
| `cards[].answer`               | chaîne             | obligatoire pour `Card`    | Au moins un caractère non blanc ; conservée comme texte brut. Facultative pour un `QCM` : absente ou blanche, elle reprend le texte des bonnes réponses, une par ligne.                                         |
| `cards[].answerImage`          | chaîne base64      | facultatif                  | Image PNG ou JPEG encodée en base64, 4 Mio maximum décodée ; affichée avec la réponse révélée et ne la remplace pas. |
| `cards[].choices`              | tableau d’objets   | obligatoire pour `QCM`     | Interdit pour `Card`. De 2 à 10 choix dans l’ordre d’affichage ; textes distincts après trim et sans distinction de casse ; au moins un choix correct.                                                          |
| `cards[].choices[].text`       | chaîne             | obligatoire                | 1 à 500 caractères après trim ; texte brut.                                                                                                                                                                     |
| `cards[].choices[].correct`    | booléen            | facultatif                 | `true` pour une bonne réponse ; `false` par défaut.                                                                                                                                                             |
| `cards[].explanation`          | chaîne ou `null`   | facultatif                 | Texte brut facultatif ; `null` équivaut à l’absence.                                                                                                                                                            |
| `cards[].language`             | chaîne             | facultatif                 | Balise de langue BCP 47 (par exemple `fr`, `en`, `fr-CA`) ; aucune traduction n’est effectuée.                                                                                                                  |
| `cards[].tags`                 | tableau de chaînes | facultatif                 | Valeur par défaut `[]` ; au plus 20 tags, chacun de 1 à 64 caractères après trim. Deux tags identiques après trim et comparaison sans distinction de casse sont signalés en doublon et importés une seule fois. |

Règles complémentaires :

- Seuls les champs listés sont autorisés. Un champ inconnu est signalé avec son chemin JSON et bloque la confirmation
  tant qu’il n’est pas corrigé dans le fichier source.
- Les valeurs question, réponse, explication et tags sont du texte inerte : aucune interprétation HTML, script, Markdown
  ou expression n’est exécutée.
- Les identifiants internes sont générés localement à l’import ; aucun état de révision, échéance, statistique ou
  identifiant de carte n’est importé.
- Les cartes identiques ne sont ni fusionnées ni supprimées ; elles sont conservées dans l’ordre source. L’aperçu peut
  avertir l’utilisateur des doublons.
- Limites d’entrée : 50 Mio par fichier, 5 000 cartes maximum, refus intégral au-delà de l’une ou l’autre limite.
- Les champs `question` et `answer` invalides sont affichés comme erreurs par carte. L’utilisateur peut corriger ces
  champs dans l’aperçu ou exclure la carte ; la création exige ensuite une confirmation explicite du nombre et du
  contenu des cartes retenues. Les corrections sont enregistrées dans le paquet local seulement ; le fichier source
  n’est jamais modifié.
- Les propriétés JSON dupliquées dans un même objet, un encodage non UTF-8, une racine qui n’est pas un objet ou une
  version de schéma inconnue entraînent un refus explicite du fichier.
- Une seule importation crée un seul paquet. Le nom du paquet peut être modifié avant confirmation.

Exemple minimal valide :

```json
{
  "format": "certif-buddy",
  "schemaVersion": 1,
  "title": "Questions système",
  "cards": [
    {
      "question": "Quelle est la fonction de X ?",
      "answer": "X remplit la fonction Y."
    }
  ]
}
```

Le contrat JSON v1 est retenu et le parseur décrit par ce contrat est implémenté. Vérifier qu’il représente un fichier
réel autorisé avant de finaliser le contrat ; cette vérification ne remet pas en cause JSON comme format d’import.
Le corpus initial livré avec l’application comprend les paquets actuellement enregistrés dans
[`assets/default-packages/`](../assets/default-packages/). `[À valider — adéquation du corpus réel]`

### Questions QCM

Les champs `type` et `choices` sont des ajouts compatibles à la version 1 : un fichier sans `type` reste une liste de
cartes `Card`. En révision, une question `QCM` affiche ses choix sous la question :

- une seule bonne réponse : boutons radio (un seul choix possible) ;
- plusieurs bonnes réponses : cases à cocher, avec l’indication que plusieurs réponses sont attendues.

Au clic sur « Révéler la réponse », la sélection est figée et chaque choix est annoté : en vert les bonnes réponses
cochées, en rouge les mauvaises réponses cochées, en orange « Bonne réponse non cochée » pour une bonne réponse oubliée.
La réponse libre n’est affichée que si elle apporte une information différente des bonnes réponses ; l’explication
reste affichée. Cette correction est indicative : aucun résultat n’est déduit des choix, et seule l’autoévaluation
(À revoir, Difficile, Bien, Facile) ou le passage est enregistré et alimente le planificateur.

Le modèle téléchargeable illustre les trois variantes : une carte `Card`, un `QCM` à réponse unique sans `answer` et un
`QCM` à réponses multiples avec une `answer` personnalisée. L’éditeur de carte propose le type de question et un champ
« Choix de réponse » (un choix par ligne, préfixe `[x]` pour une bonne réponse).

### Bibliothèque des paquets intégrés

Les fichiers JSON de `assets/default-packages/` sont inclus dans la publication ClickOnce. Ils ne sont plus importés
automatiquement au premier démarrage : ils sont proposés dans l’onglet « Bibliothèque », situé juste après l’Accueil.
Le catalogue est lu et validé en arrière-plan à la première ouverture de l’onglet ; en cas d’échec, l’onglet affiche
la cause et une nouvelle ouverture relance le chargement.

Chaque certification de la bibliothèque affiche son titre et son nombre de cartes, et propose deux actions :

- « Voir les cartes » ouvre un aperçu en lecture seule de toutes les cartes (question, choix QCM, réponse, explication,
  langue et tags), sans rien enregistrer ;
- « Télécharger » copie le paquet et ses cartes dans la base locale, dans une transaction unique : il apparaît alors
  dans « Paquets & questions », où il peut être révisé, modifié, renommé ou supprimé comme un paquet importé.
  Les identifiants locaux et états de révision sont créés sur l’appareil.

Un paquet téléchargé reste lié à son entrée de bibliothèque (colonne `packages.library_source`, unique), même après
un renommage : l’entrée affiche alors « Téléchargé » et ne peut pas être téléchargée une seconde fois. La suppression
du paquet dans « Paquets & questions » rend l’entrée de nouveau téléchargeable. Les paquets créés par l’ancienne
initialisation automatique sont rattachés à l’entrée de même titre au premier chargement de la bibliothèque, ce qui
évite les doublons ; ils ne sont ni supprimés ni modifiés.

### Export JSON

La liste affiche aussi la date et l’heure de dernière modification de chaque paquet, dans le fuseau horaire local
et selon la langue de l’interface. Cette date est actualisée au renommage et à l’ajout, la modification ou la suppression
d’une carte ; une révision ou un export ne la modifie pas.

Chaque ligne de paquet propose une action « Exporter le paquet JSON », accessible au survol ou au clavier comme les
autres actions. L’utilisateur choisit le fichier `.json` de destination et confirme tout remplacement de fichier existant.
L’annulation ne crée aucun fichier.

L’export contient le nom actuel du paquet dans `title` et les cartes dans leur ordre actuel, avec leur type, leurs
questions, réponses, choix (pour un `QCM`), explications, langues et tags. Une langue absente est omise ; les cartes
identiques sont conservées.
Les identifiants locaux, dates, statistiques et données de progression ne sont pas exportés.

Le fichier est du JSON indenté UTF-8 sans BOM, validé par le parseur d’import avant toute écriture. Un paquet vide ou un
export dépassant les limites du contrat (5 000 cartes, 50 Mio) est refusé avec un message explicite. Les erreurs de lecture
locale ou d’écriture du fichier sont signalées ; une confirmation avec le chemin du fichier apparaît après l’enregistrement.
La réimportation crée un nouveau paquet sans modifier le paquet d’origine.

### Implémentation US-003

La fenêtre principale propose un sélecteur de fichier JSON local et un bouton d’enregistrement du modèle JSON v1 dans un
emplacement choisi par l’utilisateur. Le modèle généré par l’application est validé par le même parseur que les imports.
Le lecteur refuse les fichiers de plus de 50 Mio et le parseur vérifie l’UTF-8 strict, le contrat v1, les doublons de
propriétés, les champs inconnus et les limites avant de présenter les cartes et le titre dans un aperçu. Le titre peut
être ajusté ; Annuler ne modifie pas la base. La confirmation génère des UUID locaux puis crée le paquet, ses cartes,
tags et états initiaux via l’écriture transactionnelle de l’US-002. Le chemin du fichier source n’est pas transmis au
stockage.

Les questions, réponses, explications et tags sont affichés comme texte simple. Les cartes identiques restent présentes
et ordonnées. Une entrée structurellement invalide est refusée avec son chemin JSON. Une question sans texte ni image, ainsi qu’une réponse vide
ou blanche, restent disponibles dans l’aperçu pour correction ou exclusion (US-004).

### Implémentation US-004

L’aperçu affiche le titre proposé, toutes les cartes, leurs champs modifiables, les diagnostics liés aux chemins JSON et
le bilan des cartes valides, corrigées, exclues et encore invalides. Les cartes invalides ne peuvent être confirmées
qu’après correction ou exclusion explicite ; la confirmation est désactivée lorsqu’il reste une carte invalide ou
qu’aucune carte n’est retenue. L’annulation ou la fermeture de l’aperçu ne lance aucune écriture. Après confirmation,
seuls les champs corrigés et les cartes retenues sont remis à la création transactionnelle ; leur ordre et métadonnées
optionnelles sont conservés. Les modifications restent en mémoire et ne touchent pas au fichier source. Les erreurs
structurelles et propriétés inconnues restent bloquantes au parseur.

## 3. Critères d’acceptation

| ID     | Type        | Critère                                                                                                                                                                                      | Score | Annotation                                                                                 |
|--------|-------------|----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|:-----:|--------------------------------------------------------------------------------------------|
| IMP-01 | Fonctionnel | Un fichier JSON conforme au contrat ci-dessus contenant N cartes permet de prévisualiser N cartes ; confirmer crée exactement les cartes retenues dans l’ordre source.                       |   3   | `[Implémenté — parser et persistance testés ; aperçu WPF compilé ; corpus réel à valider]` |
| IMP-02 | Cas limite  | Une carte sans texte de question ni image, ou avec une réponse vide/blanche, est identifiée par son index/chemin JSON et ne devient pas une carte tant qu’elle n’est pas corrigée dans l’aperçu ou exclue explicitement. |   3   | `[Implémenté — aperçu, correction et exclusion testés]` |
| IMP-03 | Fonctionnel | Format, titre, nombre de cartes et contenu sont visibles avant confirmation ; JSON invalide, version inconnue ou champs requis absents produisent un diagnostic compréhensible.              |   3   | `[Implémenté — parseur testé, aperçu WPF compilé]`                                         |
| IMP-04 | Limite      | Un fichier de plus de 50 Mio ou contenant plus de 5 000 cartes est refusé intégralement avec indication de la limite dépassée.                                                               |   3   | `[Implémenté — limites exactes testées]`                                                   |
| IMP-05 | Négatif     | Le contenu importé est traité comme texte ; l’application n’exécute pas de contenu du fichier et n’envoie pas le fichier à un service distant.                                               |   3   | `[Implémenté — texte simple et import local ; tests de contenu inerte]`                    |
| IMP-06 | Fonctionnel | Créer, renommer, choisir comme actif et supprimer un paquet modifie uniquement ce paquet et sa sélection locale ; suppression du paquet demande confirmation.                                |   3   | `[Assumed: verify]`                                                                        |
| IMP-07 | Cas limite  | Annuler l’import avant confirmation ne crée pas de paquet ni de carte ; le bilan indique le nombre accepté, corrigé, exclu et invalide.                                                      |   3   | `[Implémenté — annulation sans écriture ; bilan et contenu confirmé testés]`               |
| IMP-08 | Persistance | Après fermeture et redémarrage, le paquet confirmé, son titre et ses cartes sont identiques.                                                                                                 |   3   | `[Implémenté — création et relecture SQLite testées]`                                      |

## 4. Contexte et règles métier

- Le nom du paquet est saisi avant ou au moment de la confirmation ; il doit contenir au moins un caractère non blanc.
  Proposition de longueur maximale : 100 caractères.
- Le paquet est créé seulement après confirmation explicite ; l’aperçu n’est pas une création implicite.
- JSON est le format d’import initial. Une carte contient une question textuelle ou une image, et une réponse, sans
  réponse générée ni interprétation pédagogique.
- Supprimer un paquet supprime également son contenu et son historique local associés après confirmation. Une fonction
  de corbeille/restauration n’est pas incluse.
- Le choix « supprimer un paquet actif » désactive ce paquet et arrête ses sollicitations.

## 5. Conditions d’échec

| ID       | Hypothèse                                                        | Signal                                                                                                  | Action                                                                              |
|----------|------------------------------------------------------------------|---------------------------------------------------------------------------------------------------------|-------------------------------------------------------------------------------------|
| FC-IMP-1 | Le schéma JSON proposé représente les cartes réelles du porteur. | Les fichiers actuels demandent des champs ou types de cartes impossibles à représenter raisonnablement. | Suspendre le parseur et faire évoluer le schéma versionné avant l’import réel.      |
| FC-IMP-2 | Les fichiers restent petits et structurés.                       | L’import bloque l’interface ou dépasse les limites proposées.                                           | Refuser proprement ; mesurer un échantillon autorisé avant de modifier les limites. |

**Pire interprétation :** un import « réussi » ne doit jamais cacher des lignes rejetées ou créer des questions vides.
Un paquet partiellement valide exige que l’utilisateur voie le bilan et confirme les cartes retenues.

## 6. Ambiguïtés et décisions ouvertes

| Question                                               | Résolution / état                                                                                                                               |
|--------------------------------------------------------|-------------------------------------------------------------------------------------------------------------------------------------------------|
| JSON est-il le format retenu ?                         | Oui, décision du porteur du 19/10/2026.                                                                                                         |
| Le schéma JSON v1 représente-t-il les fichiers réels ? | Vérifier l’adéquation avec un exemple de corpus réel avant de figer le parseur ; JSON v1 reste le format confirmé.                              |
| Quels champs additionnels sont nécessaires ?           | Question et réponse sont obligatoires pour une `Card` ; un `QCM` exige 2 à 10 choix dont au moins un correct, sa réponse devient facultative. Explication, langue BCP 47 et tags (20 maximum, 64 caractères chacun) sont optionnels. |
| Doublons ?                                             | Conserver les cartes identiques dans l’ordre source et les signaler ; dédupliquer les tags après trim et comparaison sans distinction de casse. |
| Limites taille/nombre ?                                | 50 Mio et 5 000 cartes sont les limites du MVP ; les valider sur les corpus réels.                                                             |

## Registre d’hypothèses

| ID      | Hypothèse                                                                           | Confiance | Invalidation                                                                 |
|---------|-------------------------------------------------------------------------------------|:---------:|------------------------------------------------------------------------------|
| A-IMP-1 | Le schéma JSON versionné peut représenter les questions-réponses utiles au porteur. |     H     | Les exemples réels nécessitent des champs ou des types de cartes non prévus. |
| A-IMP-2 | Les doublons peuvent être conservés avec avertissement.                             |     M     | Le porteur demande une déduplication systématique.                           |
| A-IMP-3 | Une carte minimale question/réponse textuelles couvre le besoin initial.            |     M     | Les fichiers contiennent des QCM, médias ou métadonnées requises.            |

## Déclencheurs de révision

1. Les exemples réels nécessitent des champs incompatibles avec le schéma — revoir et versionner le contrat JSON.
2. Des médias sont requis — définir un nouveau modèle de carte et un format d’échange avant développement (les QCM
   textuels sont couverts par le type `QCM`).
3. Des besoins de sauvegarde/export apparaissent — spécifier explicitement le cycle de vie des fichiers exportés et leur
   confidentialité.
