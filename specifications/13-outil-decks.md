# Spécification 13 : CLI de l'outil de decks

> **Statut :** CLI et serveur MCP local implémentés ; intégration automatique à l'installateur à réaliser.
> **Date :** 17/11/2026.
> **Exécutable :** `CertifBuddy.Decks.exe` ; format compilé : `.bdeck`.

## Mode MCP local

`CertifBuddy.Decks.exe mcp` démarre un serveur MCP local en transport stdio, dans le même exécutable que le CLI.
Les commandes CLI habituelles restent disponibles. Le client démarre le processus ; la sortie standard est réservée
aux messages MCP et les journaux du serveur sont écrits sur la sortie d'erreur.

Le serveur expose les outils `deck_yaml_validate`, `deck_yaml_compile`, `deck_bdeck_validate`, `deck_bdeck_info`,
`deck_bdeck_decompile`, `deck_legacy_validate`, `deck_legacy_convert`, `deck_text_escape`, `deck_text_code` et
`deck_text_render`. Les chemins de fichiers et dossiers transmis aux outils sont absolus. Les outils de texte
acceptent directement le contenu en paramètre, sans utiliser l'entrée standard réservée au protocole.

Les résultats reprennent l'enveloppe JSON et les diagnostics du CLI dans `structuredContent` et dans un bloc texte.
Un échec de commande renseigne `isError` ; un chemin non absolu est également signalé comme erreur. La compilation,
la conversion et la décompilation écrivent des fichiers, sans écrasement par défaut. Elles ne modifient pas la base
locale. L'accès aux decks stockés utilise les outils suivants :

| Outil | Fonction |
|---|---|
| `deck_list` | Liste paginée des decks locaux, filtrable par titre. |
| `deck_export` | Exporte un deck complet en `.bdeck`, sans progression. |
| `deck_draft_import` | Valide un `.bdeck` complet et prépare un brouillon en mémoire, sans écrire en base. |
| `deck_draft_details` | Liste paginée des changements ou contenu avant/après d'une carte. Les images sont résumées par taille et empreinte SHA-256. |
| `deck_discard_draft` | Supprime un brouillon. |
| `deck_apply_draft` | Demande une confirmation explicite, puis applique le brouillon transactionnellement. |

Un import est un remplacement complet : les cartes absentes sont archivées, avec leur progression et leur historique
conservés. Un UID réintroduit réactive la carte. Le brouillon contient un instantané de la proposition, expire après
30 minutes et reste propre au processus serveur, avec un maximum de cinq brouillons. Avant confirmation, l'agent peut
consulter les détails ; la demande de confirmation présente l'identité, les métadonnées et les nombres de changements.
Le serveur exige une réponse positive à une demande de formulaire MCP, même si le client autorise déjà l'outil.
Sans prise en charge de cette demande, en cas de refus, d'expiration ou de conflit, aucune écriture n'a lieu.
La révision est vérifiée dans la transaction d'écriture. Une modification concurrente du contenu du deck impose de
recréer le brouillon ; une progression de révision seule ne provoque pas de conflit.
Les propriétés nullable des schémas MCP utilisent des branches `anyOf`, dont une branche `null`, plutôt qu'un
tableau de types ; l'absence d'une propriété et la valeur explicite `null` restent distinctes.

Le serveur vérifie la base existante sans la créer ni la migrer. Il expose également le skill `bdeck-authoring` et
ses références en ressources MCP avec manifeste vérifiable. L'extension skills est expérimentale et sa disponibilité
dépend du client ; elle ne permet pas de présumer que celui-ci charge les instructions automatiquement.

**Limite actuelle :** l'application desktop ne rafraîchit pas automatiquement les écrans déjà ouverts après une
écriture externe. Une carte affichée ou un éditeur ouvert peut être périmé ; fermer l'application avant l'application
d'un brouillon et la rouvrir ensuite évite cette situation. Un éditeur de carte simple ouvert avant l'import ne peut
pas écraser une carte archivée ou convertie en carte de deck ; ses modifications non enregistrées sont refusées.

**Comportement cible, à implémenter :** refuser l'application d'un import si un éditeur du deck concerné est ouvert
ou si l'import modifie ou archive une carte en cours de révision. La carte affichée reste répondable ; l'agent peut
réessayer après fermeture de l'éditeur ou fin de la révision. La vérification et l'écriture doivent être coordonnées
entre processus sans fenêtre de course, y compris lors de l'ouverture d'un éditeur ou d'une révision. Un refus ne
modifie ni le deck ni la progression. Après une application réussie, les vues desktop concernées sont rechargées
sans perdre d'édition ni perturber une révision non concernée. Préserver l'historique et la progression.

### Configuration manuelle

L'installateur Inno décrit dans la spécification 15 n'est pas encore implémenté et la distribution actuelle ne
configure pas le MCP. Après avoir publié et installé l'exécutable à un emplacement connu, on peut l'ajouter à Copilot
CLI sans remplacer les autres serveurs configurés :

```powershell
copilot mcp add certifbuddy -- 'C:\chemin\vers\CertifBuddy.Decks.exe' mcp
```

Le chemin est à adapter au poste. Si l'exécutable est dans le PATH du client, son nom peut remplacer le chemin.
La configuration manuelle et les capacités de confirmation et de skills dépendent du client et de ses politiques.
L'accès accordé au serveur permet des lectures locales et des écritures sur les chemins fournis, ainsi qu'une
modification de la base après confirmation : n'autoriser que des clients et des instructions de confiance.
Source : [configuration MCP de Copilot CLI](https://docs.github.com/en/copilot/how-tos/copilot-cli/customize-copilot/add-mcp-servers).

## 1. Objet et contraintes

L'outil crée, valide, décrit et décompile les decks Certif Buddy. Il expose également des transformations textuelles
du pseudo-Markdown pour les agents qui produisent un deck.

- Les auteurs du nouveau format utilisent [le contrat YAML](12-format-decks-et-cartes.md).
- La conversion de l'ancien JSON est décrite séparément dans [le contrat legacy](14-conversion-legacy-decks.md).
- Un seul exécutable, `CertifBuddy.Decks.exe`, fournit toutes les commandes.
- Le CLI est sans interaction, ne dépend pas de la solution, ne fait aucun accès réseau et n'écrit jamais dans
  les sources.
- La validation est active par défaut. `--skip-validation` ne désactive ni les contrôles de sécurité,
  ni les limites, ni le parsing ou la cohérence nécessaire à l'encodage.
- Aucune sortie partielle n'est publiée. Une erreur de publication préserve les sorties déjà présentes ou les
  restaure ; une restauration incomplète est diagnostiquée explicitement.
- L'empaquetage et la publication par une pipeline restent couverts par la spécification 15.

Le codec `.bdeck` est une archive ZIP avec manifeste JSON typé et versionné et images embarquées.
La validation des images nécessite Windows, comme l'application Desktop.

## 2. Grammaire des commandes

```text
CertifBuddy.Decks.exe <famille> <verbe> [<entrée>] [options]
CertifBuddy.Decks.exe --version [--format text|json]
CertifBuddy.Decks.exe help [<famille> [<verbe>]] [--format text|json]
```

Familles : `yaml`, `bdeck`, `legacy`, `text`.
Les options longues sont en kebab-case. Alias : `-o` pour `--output`, `-i` pour `--images`,
`-h` pour `--help`.

- `--format text|json` est une option globale de toutes les commandes ; `text` est la valeur par défaut.
- `--help` est accepté sans commande, après une famille, après un verbe ou après une commande complète.
- `-` désigne l'entrée standard uniquement pour la famille `text`. L'entrée textuelle omise équivaut aussi
  à l'entrée standard ; l'outil ne demande jamais de saisie interactive.
- Les chemins acceptent les séparateurs `/` et `\`; le shell interprète les guillemets qui protègent les espaces.
- L'entrée et la sortie standard sont toujours en UTF-8 sans BOM, quelles que soient la page de code et la console.
- Une famille, un verbe, une option ou une extension inconnus ou incompatibles constituent un usage invalide.
  Le message d'erreur suggère une commande connue quand c'est possible.
- Aucune compatibilité ni aucun alias ne sont maintenus pour l'ancienne grammaire (`compile`, `validate`,
  `decompile`, `--legacy`).

## 3. Commandes, options et résultats

| Commande | Entrée | Options | Résultat |
|---|---|---|---|
| `yaml validate <deck.yaml>` | YAML `.yaml` ou `.yml` | `--images` obligatoire | Diagnostics seuls ; aucune sortie fichier. |
| `yaml compile <deck.yaml>` | YAML `.yaml` ou `.yml` | `--images` et `--output` obligatoires ; `--enriched-yaml`, `--skip-validation`, `--force` facultatifs | `.bdeck` et éventuellement YAML enrichi. |
| `bdeck validate <deck.bdeck>` | `.bdeck` | Aucune | Diagnostics seuls ; aucune sortie fichier. |
| `bdeck decompile <deck.bdeck>` | `.bdeck` | `--output` (YAML) et `--images` obligatoires ; `--force` facultatif | YAML et images extraites. |
| `bdeck info <deck.bdeck>` | `.bdeck` | Aucune | Identité, titre, langue, nombres de cartes/images, taille et versions de format. |
| `legacy validate <deck.json>` | JSON Certif Buddy v1 | `--language` facultatif pour lever une ambiguïté linguistique | Diagnostics seuls ; aucun `.bdeck` ni fichier temporaire publié. |
| `legacy convert <deck.json>` | JSON Certif Buddy v1 | `--output` obligatoire ; `--language`, `--enriched-yaml`, `--images`, `--skip-validation`, `--force` facultatifs | `.bdeck`, éventuellement YAML enrichi et images extraites. |
| `text escape [<fichier> \| -]` | Texte brut, ou entrée standard | `--output`, `--keep-lists`, `--no-slots` | Texte échappé. |
| `text code [<fichier> \| -]` | Code source, ou entrée standard | `--output`, `--tab-size`, `--no-slots` | Code converti ligne par ligne en segments de code inline ; trous hors des segments. |
| `text render [<fichier> \| -]` | Pseudo-Markdown, ou entrée standard | `--tokens` | Texte rendu ou liste de jetons. |

Règles complémentaires :

- `yaml` exige `.yaml` ou `.yml` ; `bdeck` exige `.bdeck` ; `legacy` exige `.json`.
  Une extension incorrecte indique la famille attendue et renvoie le code de sortie 2.
- Le dossier d'images `--images` est obligatoire pour les deux commandes YAML.
- Pour `legacy validate` et `legacy convert`, `--language` déclare explicitement la langue du deck.
  Sans cette option, une source dont les langues sont hétérogènes ou partiellement absentes est refusée.
- Pour `legacy convert`, `--images` n'est accepté qu'avec `--enriched-yaml` afin d'extraire ses images.
  `legacy validate` n'accepte ni `--images` ni `--skip-validation`.
- `--skip-validation` n'est accepté que par `yaml compile` et `legacy convert`. Un avertissement
  `VALIDATION_SKIPPED` est émis ; les règles de sécurité et de structure technique restent actives.
- `text` normalise les fins de ligne en LF, retire un seul saut de ligne final de l'entrée et en ajoute un à la sortie.
- `text escape` applique la règle normative d'échappement minimal du §4.1 de la spécification 12.
  Il convertit `⟦id⟧` en référence `{{id}}`, sauf avec `--no-slots`, qui le garde littéral.
  `--keep-lists` conserve les marqueurs de listes en début de ligne.
- `text code` convertit chaque ligne en code inline ; le délimiteur est plus long que toute série d'accents graves
  dans son contenu. Il ajoute un espace visible si le contenu commence ou finit par un accent grave.
  Les marqueurs `⟦id⟧` sont insérés hors des segments de code, sauf avec `--no-slots`.
- `text escape` refuse avec `TEXT_SLOT_BRACE_CONFLICT` une accolade ouvrante directement avant `⟦id⟧`,
  car cette séquence ne peut pas préserver la référence.
- `text code --tab-size` vaut 4 par défaut et accepte un entier entre 0 et 16 inclus.
- `text render --tokens` retourne les jetons du parseur ; sans `--tokens`, il retourne le texte affiché,
  les références rendues sous la forme `⟦ID⟧`.
- Les trois commandes suivent les règles de [pseudo-Markdown](12-format-decks-et-cartes.md).

`yaml compile` et `legacy convert` retournent dans `result.uid` l'UID du deck effectivement compilé,
généré ou fourni. Le YAML enrichi conserve les UID générés pour les réutiliser.

## 4. Enveloppe de sortie et diagnostics

### 4.1 Mode texte

La sortie standard contient le résultat de la commande. La sortie d'erreur contient les diagnostics textuels
et avertissements. Aucune commande ne demande d'interaction.

### 4.2 Mode JSON

Quand `--format json` est reconnu, la sortie standard contient un seul objet JSON UTF-8 sans BOM.
Cela s'applique aussi à toute erreur d'usage, afin qu'un agent n'ait pas à gérer un second format de réponse.
La sortie d'erreur reste vide, sauf incident interne au processus.

```json
{
  "tool": {
    "name": "CertifBuddy.Decks",
    "version": "1.2.0",
    "schemaVersion": 2,
    "bdeckFileVersion": 1
  },
  "command": "yaml validate",
  "ok": false,
  "exitCode": 1,
  "diagnostics": [
    {
      "severity": "error",
      "code": "REFERENCE_UNKNOWN",
      "path": "$.cards[3].question",
      "line": 42,
      "column": 17,
      "card": { "index": 3, "uid": "Q0004" },
      "message": "la référence ne correspond à aucun élément"
    }
  ],
  "result": null
}
```

- `tool.version` vient de l'`InformationalVersion` de l'assembly.
- `command` contient la commande canonique reconnue, ou `null` si l'erreur précède l'identification
  d'une commande.
- `diagnostics` est vide en cas de succès, sinon contient en phase 1 un seul diagnostic d'erreur.
  Un avertissement seul ne rend pas `ok` faux.
- `path`, `line`, `column` et `card` sont fournis quand connus, sinon `null`.
- `result` vaut `null` en cas d'erreur. En succès :
  - compilation/conversion : chemins produits, UID du deck, nombre de cartes et d'images ;
  - décompilation : chemins produits ;
  - `bdeck info` : `uid`, `title`, `language`, `cards`, `images`, `sizeBytes`,
    `schemaVersion`, `bdeckFileVersion` ;
  - commandes `text` : `{ "text": "..." }`, ou jetons structurés avec `--tokens`.
  - `help` : texte d'aide ou aide structurée de la famille/commande demandée ;
  - `--version` : objet `tool` de l'enveloppe commune.
- La phase 1 s'arrête à la première erreur et produit un seul élément dans `diagnostics`.
- `--format json` est considéré reconnu si l'option et la valeur littérale `json` sont présentes.
  Une erreur d'usage ailleurs dans les arguments produit alors l'enveloppe JSON. Si la valeur de `--format`
  est absente ou invalide, le format texte est utilisé.

### 4.3 Codes de diagnostic stables

Les codes sont sensibles à la casse, en majuscules avec `_`. Ils sont indépendants du texte, de la langue
et de la localisation du message. Le `message` est destiné à un humain et peut évoluer ; le code ne change
jamais de sens. Les variations d'index, chemin ou limite restent dans `path` et `message`, pas dans le code.

Chaque condition d'erreur existante du parseur, du validateur et de l'outil est associée à un code ci-dessous.
Des messages différents relevant de la même condition sémantique partagent le code ; deux conditions qu'un agent
doit corriger différemment ont des codes différents. Tout code effectivement émis doit figurer dans cette table.

| Code | Sévérité | Condition |
|---|---|---|
| `YAML_INVALID_UTF8` | error | Source qui n'est pas un UTF-8 valide. |
| `YAML_TOO_LARGE` | error | Source YAML au-delà de la taille autorisée. |
| `YAML_SYNTAX_INVALID` | error | Syntaxe YAML invalide ou document YAML absent/multiple. |
| `YAML_ALIAS_UNSUPPORTED` | error | Alias YAML ou référence d'alias interdits. |
| `YAML_TAG_UNSUPPORTED` | error | Tag YAML explicite interdit. |
| `YAML_DEPTH_EXCEEDED` | error | Profondeur YAML excessive. |
| `YAML_STRUCTURE_INVALID` | error | Racine, objet, séquence, nom de propriété ou forme structurelle invalide. |
| `YAML_FIELD_MISSING` | error | Champ obligatoire absent. |
| `YAML_FIELD_UNKNOWN` | error | Propriété inconnue. |
| `YAML_VALUE_TYPE_INVALID` | error | Type de valeur invalide, chaîne non citée ou booléen/entier invalide. |
| `YAML_VALUE_EMPTY` | error | Chaîne requise vide ou blanche. |
| `FIELD_TOO_LONG` | error | Champ texte au-delà de la limite. |
| `SCHEMA_VERSION_UNSUPPORTED` | error | Version de schéma autre que 2. |
| `DECK_TITLE_INVALID` | error | Titre absent, vide ou invalide. |
| `DECK_LANGUAGE_INVALID` | error | Langue BCP 47 invalide. |
| `DECK_CARD_COUNT_INVALID` | error | Nombre de cartes hors limites. |
| `UID_INVALID` | error | UID absent/invalide dans un compilé ou chaîne qui ne suit pas les règles d'identifiant. |
| `UID_DUPLICATE` | error | UID de carte dupliqué dans le deck après normalisation. |
| `IDENTIFIER_INVALID` | error | Identifiant d'élément ou d'option invalide ou non canonique dans un compilé. |
| `IDENTIFIER_DUPLICATE` | error | Identifiant d'élément ou d'option dupliqué après normalisation. |
| `ELEMENT_COUNT_INVALID` | error | Trop d'éléments dans une carte. |
| `ELEMENT_KIND_UNSUPPORTED` | error | Type d'élément inconnu ou incohérent avec sa représentation. |
| `ELEMENT_SECTION_INVALID` | error | Section inconnue ou élément dans une section interdite. |
| `ELEMENT_INVALID` | error | Déclaration d'image, checkbox ou contrôle incohérente. |
| `OPTION_COUNT_INVALID` | error | Nombre d'options hors limites. |
| `OPTION_LABEL_INVALID` | error | Libellé d'option vide ou absent. |
| `EXPECTED_OPTION_UNKNOWN` | error | Réponse attendue ne référant pas à une option existante. |
| `TAG_INVALID` | error | Liste, nombre ou contenu des tags invalide. |
| `QUESTION_EMPTY` | error | Question composée vide. |
| `ANSWER_UNAVAILABLE` | error | Réponse composée vide et non générable. |
| `MARKDOWN_REFERENCE_MALFORMED` | error | Référence d'élément mal formée. |
| `REFERENCE_UNKNOWN` | error | Référence sans élément déclaré correspondant. |
| `REFERENCE_SECTION_MISMATCH` | error | Référence dans une section différente de celle de l'élément. |
| `REFERENCE_DUPLICATE` | error | Même élément référencé plusieurs fois. |
| `INSTRUCTIONS_REFERENCE_FORBIDDEN` | error | Référence d'élément utilisée dans les instructions. |
| `IMAGE_PATH_INVALID` | error | Chemin absolu, vide, distant ou contenant un segment interdit. |
| `IMAGE_PATH_OUTSIDE_ROOT` | error | Chemin d'image sortant du dossier autorisé. |
| `IMAGE_DIRECTORY_NOT_FOUND` | error | Dossier d'images demandé absent. |
| `IMAGE_NOT_FOUND` | error | Image déclarée absente. |
| `IMAGE_LINK_FORBIDDEN` | error | Lien symbolique ou jonction interdite dans le chemin. |
| `IMAGE_FORMAT_UNSUPPORTED` | error | Format autre que PNG/JPEG. |
| `IMAGE_SIZE_INVALID` | error | Image vide ou au-delà de la limite en octets/pixels. |
| `IMAGE_INVALID` | error | Image illisible, malformée ou non décodable. |
| `IMAGE_TOTAL_SIZE_EXCEEDED` | error | Total d'images au-delà de la limite. |
| `BDECK_INVALID` | error | Archive, manifeste, chemin d'entrée, entrée dupliquée ou contenu compilé invalide. |
| `BDECK_VERSION_UNSUPPORTED` | error | Version de fichier compilé ou de schéma inconnue. |
| `LEGACY_JSON_INVALID` | error | JSON v1 mal formé ou non conforme au contrat legacy. |
| `LEGACY_JSON_TOO_LARGE` | error | Fichier JSON legacy au-delà de la taille autorisée. |
| `LEGACY_LANGUAGE_REQUIRED` | error | Langue explicite nécessaire pour convertir/valider des cartes hétérogènes ou partiellement non déclarées. |
| `TEXT_SLOT_BRACE_CONFLICT` | error | Accolade juste avant un marqueur de trou, empêchant une représentation non ambiguë. |
| `USAGE_FAMILY_UNKNOWN` | error | Famille inconnue. |
| `USAGE_VERB_UNKNOWN` | error | Verbe inconnu ou commande incomplète. |
| `USAGE_INPUT_REQUIRED` | error | Entrée requise pour une commande non interactive absente. |
| `USAGE_OPTION_UNKNOWN` | error | Option inconnue. |
| `USAGE_OPTION_DUPLICATE` | error | Option répétée. |
| `USAGE_OPTION_VALUE_MISSING` | error | Valeur d'option absente. |
| `USAGE_OPTION_VALUE_INVALID` | error | Valeur ou argument invalide. |
| `USAGE_OPTION_REQUIRED` | error | Option obligatoire absente. |
| `USAGE_OPTION_INCOMPATIBLE` | error | Option non admise pour cette commande ou combinaison invalide. |
| `USAGE_EXTENSION_MISMATCH` | error | Extension incompatible avec la famille. |
| `USAGE_PATH_COLLISION` | error | Plusieurs sorties ciblent le même chemin ou une sortie est le dossier d'une autre. |
| `SOURCE_OUTPUT_CONFLICT` | error | Une sortie cible la source d'entrée. |
| `INPUT_NOT_FOUND` | error | Fichier d'entrée absent. |
| `INPUT_READ_FAILED` | error | Échec d'accès ou de lecture de l'entrée. |
| `IMAGE_DECODER_UNAVAILABLE` | error | Décodeur d'image indisponible sur l'environnement Windows courant. |
| `OUTPUT_PATH_UNSAFE` | error | Lien symbolique ou jonction interdit dans le chemin de sortie. |
| `OUTPUT_EXISTS` | error | Sortie existante sans `--force`. |
| `OUTPUT_WRITE_FAILED` | error | Échec de publication des sorties. |
| `OUTPUT_RESTORE_FAILED` | error | Restauration incomplète après échec de publication. |
| `OUTPUT_CLEANUP_WARNING` | warning | Sorties publiées, sauvegarde temporaire impossible à supprimer. |
| `VALIDATION_SKIPPED` | warning | Validation métier ignorée par option explicite. |
| `INTERNAL_ERROR` | error | Incident interne inattendu, sans détail sensible dans le message. |

Les diagnostics d'usage portent le code de sortie 2, les données invalides le code 1, et les erreurs
d'environnement/entrée-sortie le code 3. En particulier, `IMAGE_DECODER_UNAVAILABLE`, `IMAGE_DIRECTORY_NOT_FOUND`,
`INPUT_NOT_FOUND`, `INPUT_READ_FAILED`, `OUTPUT_PATH_UNSAFE`, `OUTPUT_EXISTS`, `OUTPUT_WRITE_FAILED` et
`OUTPUT_RESTORE_FAILED` utilisent le code 3. `VALIDATION_SKIPPED` accompagne le code 0 si l'opération réussit.
Le nettoyage d'une sauvegarde échoué après une publication cohérente accompagne également le code 0.

## 5. Codes de sortie

| Code | Sens |
|---|---|
| 0 | Succès, éventuellement avec avertissements. |
| 1 | Données invalides : YAML, JSON legacy, pseudo-Markdown, validation métier ou `.bdeck`. |
| 2 | Usage invalide : famille, verbe, option, argument, combinaison ou extension. |
| 3 | Environnement ou entrées-sorties : accès, lecture, écriture, publication ou restauration. |

## 6. Version et publication

- `--version` affiche `CertifBuddy.Decks {InformationalVersion} (schemaVersion 2, bdeck 1)`.
  Avec `--format json`, il produit l'enveloppe commune et remplit `tool`.
- L'exécutable est Windows `win-x64`, publié en un seul fichier dépendant du framework.
- Le runtime déclaré requis est .NET 10 ; `<RollForward>Major</RollForward>` permet aussi les majeures plus récentes.
- Le projet reste autonome de la solution : il doit pouvoir être publié et lancé depuis un autre dossier.
- La livraison du skill embarqué est traitée dans [l'US 15](15-installation-et-deploiement.md), qui prévoit
  l'injection d'une version commune dans l'application, le CLI et le skill avant la compilation.

Publication :

```powershell
dotnet publish tools\decks\CertifBuddy.Decks -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true
```

Pour la distribution installée décrite par [l'US 15](15-installation-et-deploiement.md), le CLI est installé
avec l'application et accessible via le PATH, jamais embarqué dans le skill. Le skill vérifie sa présence
et compare sa version à celle attendue, sans bloquer sur une simple divergence.
Le dépôt local du binaire généré est ignoré.

### 6.1 Exemples d'utilisation

```powershell
CertifBuddy.Decks.exe yaml validate deck.yaml --images images --format json
CertifBuddy.Decks.exe yaml compile deck.yaml --images images --output deck.bdeck --enriched-yaml deck-avec-uid.yaml
CertifBuddy.Decks.exe bdeck validate deck.bdeck
CertifBuddy.Decks.exe bdeck info deck.bdeck --format json
CertifBuddy.Decks.exe bdeck decompile deck.bdeck --output sortie\deck.yaml --images sortie\images
CertifBuddy.Decks.exe legacy validate ancien.json --language fr
CertifBuddy.Decks.exe legacy convert ancien.json --output deck.bdeck --language fr
CertifBuddy.Decks.exe text escape source.txt --output question.txt
CertifBuddy.Decks.exe text code code.txt --tab-size 4
CertifBuddy.Decks.exe text render question.txt --tokens
CertifBuddy.Decks.exe help yaml compile
CertifBuddy.Decks.exe --version
```

Pour les commandes de compilation avec `--skip-validation`, les garanties de la section 1 demeurent obligatoires.

### 6.2 Démarrage et environnement

L'exécutable est un fichier Windows `win-x64` dépendant du framework. Les erreurs qui surviennent avant le
démarrage du processus peuvent être émises par le système ou l'hôte .NET, et non par l'enveloppe JSON de l'outil.

| Symptôme | Cause probable |
|---|---|
| « cannot execute binary file », « Exec format error » | Système autre que Windows. |
| Hôte .NET demandant d'installer ou de mettre à jour le runtime .NET 10 | Runtime requis absent ; un runtime de version majeure ultérieure est accepté par `RollForward=Major`. |
| « command not found », « n'est pas reconnu », fichier introuvable | Chemin de l'exécutable incorrect ou publication absente. |

`--version` confirme que l'exécutable démarre dans l'environnement courant.

## 7. Critères d'acceptation et tests

Les critères ci-dessous sont requis ; ils ne signifient pas que les tests ont déjà été exécutés.

1. Toutes les familles et commandes documentées fonctionnent selon leur table d'options et types d'entrée.
2. Familles/verbes inconnus, options inconnues ou répétées, extensions incorrectes et valeurs absentes
   renvoient le code 2 et une suggestion adaptée si possible.
3. Aucun alias de l'ancienne syntaxe n'est accepté.
4. `legacy validate` valide sans sortie ni conversion ; la langue ambiguë requiert `--language`.
5. Les codes de sortie 0, 1, 2 et 3 sont vérifiés sur des cas représentatifs.
6. Chaque code de diagnostic de la table a un test de stabilité, couvrant au moins un cas correspondant.
7. `VALIDATION_SKIPPED` est un avertissement stable et ne désactive aucun contrôle de sécurité.
8. Toute commande valide avec `--format json` écrit exactement un objet JSON valide en stdout.
9. Toute erreur d'usage produit aussi une enveloppe JSON dès que `--format json` est reconnu ; stderr est vide.
10. Le mode texte fournit les messages et diagnostics sur stderr, et le résultat sur stdout.
11. Entrées/sorties standard restent UTF-8 sans BOM, avec caractères non ASCII, quelle que soit la page de code.
12. La famille `text` normalise CRLF/CR en LF, retire un seul LF final à l'entrée et ajoute un LF final en sortie.
13. Les transformations textuelles sont vérifiées avec `DeckMarkdown.Parse`, notamment sur 20 000 chaînes
    à graine fixe. Les cas de référence sont maintenus dans
    [DeckTextTests](../CertifBuddy.Tests/DeckTextTests.cs), avec passage par la conversion legacy pour
    vérifier le même affichage littéral.
14. La famille `text` couvre les trous, tabulations (`--tab-size` par défaut 4, plage 0 à 16), accolades avant
    un trou, `--keep-lists`, `--no-slots`, contenu déjà composé d'accents graves et erreur en cas de combinaison
    non représentable.
15. La version publiée exécute `--version` et `yaml validate` depuis un dossier hors du dépôt avec espaces
    dans son chemin, sur Windows avec le runtime .NET 10.
16. L'exécutable publié contient tout le nécessaire propre à l'outil et démarre aussi avec un runtime d'une
    version majeure supérieure grâce au roll-forward.
17. Le YAML écrit par un script avec des chaînes JSON (`\n`, `\t`, `\\`, `\"`, `\uXXXX` et caractères non ASCII)
    se comporte comme un YAML équivalent à blocs littéraux `|-`.
18. Erreurs de lecture, validation ou publication n'écrivent aucune sortie partielle et préservent les sources.
19. Un import touchant une carte en cours de révision ou un deck en cours d'édition est refusé sans écriture ;
    les ouvertures concurrentes ne peuvent pas contourner le refus. Après fermeture ou fin de révision, un nouvel
    essai conserve progression et historique. Les vues affectées sont actualisées après une application réussie.

## 8. Décisions actées

- **Nom de l'exécutable :** recommandation confirmée, garder `CertifBuddy.Decks.exe`.
- **Dossier d'images :** recommandation confirmée, garder `--images` obligatoire pour les commandes YAML.
- **Erreurs multiples :** phase 1, arrêt à la première erreur, un seul élément d'erreur dans
  `diagnostics`. Une collecte multiple est hors périmètre de cette phase.
- **`legacy validate` :** inclus dans la phase 1, sans génération de fichier.
