# Spécification 14 : conversion des decks legacy

> **Statut :** conversion implémentée dans l'outil de decks, avec tests ciblés.
> **Date :** 12/11/2026.
> **Public :** développeur ou agent chargé de convertir l'ancien format.

## 1. Périmètre

Ce document contient les règles historiques nécessaires à la conversion uniquement.
Un agent créant directement un deck au nouveau format n'a pas besoin de le charger.

- Source supportée : JSON Certif Buddy v1 documenté, avec cartes simples, QCM et images.
- Cible : le même fichier `.bdeck` que pour une compilation normale.
- L'activation du mode legacy est explicite dans l'outil.
- L'application n'accepte plus le JSON ; elle n'intègre pas ce convertisseur.
- La conversion ne transporte aucune progression ou statistique locale.
- Les formats tiers supplémentaires ne sont pas implicitement supportés.

Références nécessaires à cette tâche :

- [Contrat historique JSON v1](01-import-paquets.md).
- [Schéma historique machine-readable](schemas/certif-buddy-package-v1.schema.json).
- [Contrat cible YAML et cartes](12-format-decks-et-cartes.md).
- [Fonctionnement de l'outil](13-outil-decks.md).

## 2. Correspondances

| Ancien contenu | Contenu cible |
|---|---|
| Titre | `title` du deck. |
| Absence d'UID | Génération d'un UID de deck et d'un UID pour chaque carte. |
| `question` en texte brut | `question`, après échappement du pseudo-Markdown. |
| `answer` et `explanation` | `answer`, dans cet ordre, séparés par un paragraphe si les deux existent. |
| `image` | Élément `image` rattaché à `question`. |
| `answerImage` | Élément `image` rattaché à `answer`. |
| QCM avec une seule bonne réponse | Élément `radio` avec `expected` égal à l'identifiant de la bonne option. |
| QCM avec plusieurs bonnes réponses | Élément `checkbox` par choix, avec `expected` explicitement vrai ou faux. |
| Tags de carte | Tags conservés au niveau de la carte. |

Les identifiants d'éléments et d'options générés sont uniques dans leur portée et canoniques en majuscules.
L'ordre des cartes et des choix est conservé.
Les images ne sont pas recompressées et sont embarquées dans le compilé.
Les éléments non référencés sont affichés après le contenu de leur section.

## 3. Texte et réponse

Les anciennes chaînes sont du texte brut, pas du pseudo-Markdown.
La conversion échappe les caractères désormais interprétés, afin de préserver l'affichage littéral :
une ancienne chaîne contenant `{{id}}`, des astérisques, des accents graves ou une syntaxe de liste ne doit pas
devenir accidentellement une référence, du code inline ou une mise en forme.
Elle applique exclusivement la règle normative d'échappement minimal du §4.1 de la spécification 12 :
le comportement équivaut à `text escape --no-slots`, sans `--keep-lists`. Les marqueurs `⟦id⟧` restent donc
littéraux et les listes sont neutralisées. Aucun antislash n'est ajouté devant les autres caractères.
L'échappement est produit par le convertisseur, sans demander aux auteurs legacy de modifier leur contenu.

Les decks embarqués déjà distribués sont normalisés une fois depuis leurs `.bdeck` décompilés, sans reconvertir
les JSON ni régénérer les UID. Seuls les champs dont le parseur ne produit que du texte sans gras ni italique
sont rééchappés depuis leur rendu littéral. Le rendu de chaque carte est comparé avant/après, puis les compilés
sont validés avant leur remplacement.
L'upsert compare le contenu brut : cette normalisation apparaît comme une modification de contenu même si
le rendu est identique. Les UID inchangés préservent les identités locales, la progression et l'historique.

Pour un QCM sans réponse explicite, l'ancienne réponse effective est d'abord reconstituée à partir des bonnes
options. Si une explication existe, cette réponse et l'explication sont réunies dans `answer`.
Sans explication ni réponse explicite, le nouveau contrat peut générer la correction directement à partir
des contrôles. Une explication existante n'entraîne donc pas la perte de l'ancienne réponse effective.

Une ancienne image de réponse devient un élément de section `answer`, pas une image de question.

## 4. Langue du deck

La langue est désormais définie au niveau du deck, sans surcharge par carte.

| Langues du fichier source | Comportement |
|---|---|
| Toutes les cartes déclarent la même langue | Cette langue devient `language` du deck. |
| Aucune carte ne déclare de langue | `language` reste absent. |
| Plusieurs langues déclarées | Langue explicite requise par option de conversion, sinon erreur. |
| Langue absente sur certaines cartes seulement | Langue explicite requise par option de conversion, sinon erreur. |

La langue n'est pas devinée. Une option explicite ne traduit pas le contenu et doit être décrite comme une
déclaration de langue du deck, pas comme une garantie d'homogénéité linguistique.

## 5. Identité et données déjà installées

Une compilation legacy indépendante génère de nouvelles identités lorsque la source n'en possède pas.
Elle ne retrouve pas un deck installé par comparaison des titres ou textes.

La migration des données SQLite existantes attribue séparément des UID stables sans perdre progression
ni historique. Un éventuel rattachement à un deck externe doit faire l'objet d'une action explicite.

Les règles d'upsert du [contrat cible](12-format-decks-et-cartes.md) s'appliquent uniquement aux UID du fichier
compilé importé, pas à une ressemblance entre fichiers.

## 6. Validation et erreurs

- Le parseur legacy vérifie les types et la structure nécessaires à une conversion non ambiguë.
- Une entrée non supportée ou une image invalide est signalée explicitement.
- Les limites, protections de lecture et règles de sortie de l'outil restent applicables.
- La compilation cible effectue sa validation métier par défaut.
- L'option permettant d'ignorer cette validation ne permet ni de contourner les protections de sécurité,
  ni d'inventer une conversion pour une structure illisible.
- Une erreur ne produit pas de deck partiellement converti.

## 7. Critères d'acceptation

1. Les cartes simples, QCM à choix unique et QCM à choix multiples sont convertis sans perte de contenu.
2. Réponse et explication sont présentes dans `answer` et dans le bon ordre.
3. Images de question et de réponse conservent leur destination et leurs octets.
4. Les anciennes syntaxes littérales ne deviennent pas du contenu interprété.
5. Les langues homogènes ou absentes suivent le tableau ; les situations ambiguës nécessitent une option explicite.
6. La conversion n'introduit pas de rapprochement automatique avec les decks locaux.

Ces critères sont couverts par `LegacyDeckConverterTests`, `DeckToolTests`, `DeckExportTests`
et les tests de persistance et de migration.

## 8. Mise en oeuvre

Le lecteur JSON v1 et le convertisseur résident dans le projet `tools\decks\CertifBuddy.Decks`,
sans référence depuis l'application Desktop, Infrastructure ou Core.
La famille `legacy` active explicitement la conversion et ne s'active jamais par détection de fichier.

- `CertifBuddy.Decks.exe legacy validate ancien.json [--language fr]` valide le JSON v1 sans compiler,
  décompiler ou écrire de fichier. La validation métier ne peut pas être ignorée sur cette commande.
- `CertifBuddy.Decks.exe legacy convert ancien.json --output deck.bdeck [--language fr]` compile
  vers le format cible. Les options `--enriched-yaml deck.yaml --images images` permettent d'extraire
  les images et d'écrire un YAML réutilisable avec les UID.

`--language fr` déclare la langue du deck lorsque les langues des cartes sources sont hétérogènes
ou partiellement absentes. Cette option ne traduit aucun texte. Sans langue explicite dans ce cas,
`legacy validate` et `legacy convert` renvoient le diagnostic stable `LEGACY_LANGUAGE_REQUIRED`.

Le format de sortie et les codes de sortie sont définis par [la spécification 13](13-outil-decks.md).
La pipeline d'empaquetage du skill n'est pas nécessaire pour convertir un fichier et relève de
[l'US 15](15-installation-et-deploiement.md). Celle-ci demande d'utiliser le skill et le CLI pour une
conversion directe des JSON existants, sans réécriture éditoriale ni régénération des UID à chaque build.

Les 39 paquets embarqués sont livrés en `.bdeck`. Leurs JSON historiques restent dans le dépôt
comme sources legacy, mais ne sont plus copiés dans l'application. Pour faire évoluer un deck déjà
distribué, décompiler sa version `.bdeck` ou conserver son YAML enrichi plutôt que reconvertir le JSON
sans identités, ce qui créerait un nouveau deck.

Les données locales existantes restent révisables. Leur export `.bdeck` conserve leurs identifiants
SQLite comme UID stables, sans exporter la progression. Les cartes v2 ne passent pas par l'ancien
éditeur de texte : il faut modifier leur source puis réimporter pour ne pas perdre images et contrôles.
La bibliothèque ne rattache plus automatiquement un deck à un paquet local par similitude de titre.
Elle reconnaît toutefois un même UID déjà importé, même si le paquet a été renommé, et ne propose pas de le
télécharger une seconde fois.
