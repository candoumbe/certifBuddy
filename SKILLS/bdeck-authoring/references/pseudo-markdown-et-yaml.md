# Pseudo-Markdown et YAML

Un texte de carte traverse 2 couches : le YAML, puis le pseudo-Markdown. Chaque couche a ses échappements.
Ce document décrit le comportement du parseur `CertifBuddy.Core/DeckMarkdown.cs` (commit `5bad08e`).

## Syntaxe prise en charge

Champs concernés : `question`, `answer`, `instructions`. Les autres champs sont du texte simple.

| Construction | Syntaxe | Remarque |
|---|---|---|
| Paragraphe | Ligne vide | |
| Saut de ligne | Retour à la ligne | Chaque retour à la ligne s'affiche : ne coupe pas une phrase. |
| Gras | `**texte**` | |
| Italique | `*texte*` | Le texte peut couvrir plusieurs lignes jusqu'au `*` suivant. |
| Code inline | `` `code` `` | Une ligne au plus. Contenu affiché tel quel, en Consolas. |
| Liste à puces | `- ` en début de ligne | Un seul niveau. |
| Liste numérotée | `1. ` en début de ligne | Un seul niveau. |
| Référence | `{{id}}` | Interdite dans `instructions`. Sur une seule ligne. |

Le reste reste littéral : `#`, `>`, `[lien](url)`, `_`, `|`, HTML, blocs ```` ``` ````.

## Échapper du texte littéral

Toute ponctuation ASCII précédée d'un antislash s'affiche telle quelle (règle CommonMark). Un antislash suivi
d'un autre caractère reste un antislash : `C:\Users` s'affiche tel quel.

La commande `text escape` applique l'échappement minimal suivant :

| Source | Écrit | Raison |
|---|---|---|
| `\` | `\\` | Sûr dans tous les cas, y compris avant une ponctuation. |
| `*` | `\*` | Sinon, gras ou italique jusqu'au `*` suivant, même plusieurs lignes plus loin. |
| `` ` `` | `` \` `` | Sinon, début de code inline. |
| `{{`, `}}` | `\{\{`, `\}\}` | Sinon, référence, ou erreur « référence d'élément mal formée ». |
| `- ` en début de ligne | `\- ` | Sinon, puce. |
| `2026. ` en début de ligne | `2026\. ` | Sinon, liste numérotée. |

Une accolade isolée (`{`, `}`) n'est pas échappée. Le texte échappé reste ainsi lisible.

N'écris jamais la forme `\{{` dans un texte généré. Le parseur affiche alors tout le texte jusqu'au `}}`
suivant de façon littérale, même plusieurs lignes plus loin et même par-dessus une vraie référence :
`Tapez \{{ puis choisissez {{storage}}` n'insère pas le contrôle `storage`, et l'outil ne signale aucune
erreur. L'outil échappe donc chaque accolade séparément.

Pour la même raison, une accolade ouvrante ne peut pas précéder directement un trou : `{{{id}}` et
`\{{{id}}` perdent tous deux la référence. La commande `text escape` refuse ce cas : ajoute une espace entre
l'accolade et le marqueur `⟦id⟧`.

Exemples de pièges :

| Source | Écrit | Affiché |
|---|---|---|
| `${{ parameters.env }}` | `$\{\{ parameters.env \}\}` | `${{ parameters.env }}` |
| `SELECT * FROM Logs` | `SELECT \* FROM Logs` | `SELECT * FROM Logs` |
| `*.contoso.com` | `\*.contoso.com` | `*.contoso.com` |
| `{"a":{"b":1}}` | `{"a":{"b":1\}\}` | `{"a":{"b":1}}` |
| `- pas une puce` | `\- pas une puce` | `- pas une puce` |

Les decks convertis depuis l'ancien format utilisent un autre échappement, valide lui aussi : chaque
ponctuation y est échappée (`\,`, `\.`, `\?`). Ne le corrige pas dans un texte que tu ne modifies pas.

## Code inline

La commande `text code` convertit chaque ligne en code inline :

- Le délimiteur compte un accent grave de plus que la plus longue suite d'accents graves du contenu. Le code
  PowerShell et son accent grave de continuation passent donc sans perte.
- Si le contenu commence ou finit par un accent grave, l'outil ajoute une espace entre le délimiteur et le
  contenu. Cette espace s'affiche : le parseur ne la retire pas.
- Le contenu est littéral : ni Markdown ni référence. Un trou doit donc sortir du code. Dans l'entrée de
  la commande, un marqueur `⟦id⟧` devient `{{id}}` entre 2 segments de code.
- L'indentation est conservée. Les tabulations deviennent 4 espaces (`--tab-size`).
- Une ligne vide reste vide.
- Une ligne qui commence par un accent grave ne devient jamais une puce.

Exemple d'entrée :

```text
Get-AzVM -ResourceGroupName rg01 `
    | Where-Object { $_.Location -eq ⟦region⟧ }
```

Sortie :

```text
``Get-AzVM -ResourceGroupName rg01 ` ``
`    | Where-Object { $_.Location -eq `{{region}}` }`
```

Pour du code au milieu d'une phrase, écris le segment à la main ou passe la phrase par `text` puis le
segment par `code`.

## Utiliser les commandes `text`

`<deck>` désigne l'appel de l'outil, défini dans `SKILL.md`. Chaque commande lit un fichier UTF-8, ou l'entrée
standard avec `-` (ou sans argument d'entrée). `text escape` et `text code` écrivent sur la sortie standard, ou
dans le fichier donné par `-o`. `text render` écrit uniquement sur la sortie standard. L'outil retire un saut de
ligne final de l'entrée et en ajoute un à la sortie.

```text
<deck> text escape source.txt -o question.txt
<deck> text code code.txt -o code-inline.txt
<deck> text render question.txt
<deck> text render question.txt --tokens
```

- `text code --tab-size` accepte un entier de 0 à 16 (4 par défaut). Avec 0, les tabulations restent telles
  quelles.
- `text escape --keep-lists` garde les marqueurs de liste en début de ligne, pour une série d'affirmations
  écrite d'un bloc.
- `--no-slots` garde `⟦id⟧` comme texte littéral.
- `text render` affiche le texte tel que l'application le rendra, avec les références sous la forme `⟦ID⟧`.
  `--tokens` liste les jetons (`Text`, `Code`, `Reference`, `ListMarker`) avec gras (`B`) et italique (`I`).
  Une référence mal formée renvoie le code 1.
- `text render` utilise le parseur de l'application. Il ne contrôle ni les identifiants ni les sections : seul
  `yaml validate` valide une carte complète.
- Depuis Windows PowerShell 5.1, impose l'UTF-8 avant un pipe vers l'outil (voir
  `traitement-source.md`, § 8). Sinon, les accents et `⟦ ⟧` se perdent.

## Couche YAML

Il existe 2 façons correctes d'écrire une valeur texte.

**À la main :**

- Écris `question`, `answer` et `instructions` en bloc littéral `|-`. Le contenu est indenté sous la clé,
  l'antislash y est littéral, et `-` retire le retour à la ligne final.
- Si la première ligne du bloc commence par une espace, ajoute un indicateur d'indentation (`|2-`) :
  sinon, YAML déduit une indentation trop grande.
- N'indente jamais avec des tabulations. Une tabulation dans le contenu est permise.
- Dans un bloc `|-`, `#`, `:` et `'` sont du contenu ordinaire.
- Les autres chaînes vont entre guillemets simples. Seule l'apostrophe s'y échappe, en la doublant.
- Les guillemets doubles interprètent `\` : `"\*"` est une erreur YAML et `"\\*"` donne `\*`. Ne les écris
  jamais à la main.

**Par un script :**

- Sérialise chaque valeur texte avec l'encodeur JSON du langage (`json.dumps(texte, ensure_ascii=False)`,
  `ConvertTo-Json -InputObject $texte`). Une chaîne JSON est un scalaire YAML valide entre guillemets doubles :
  l'encodeur double l'antislash et code les sauts de ligne en `\n`.
- Avec Python, garde `ensure_ascii=False` : sinon, un caractère hors du plan de base (un emoji) devient une
  paire `\ud83d\ude00`.

**Dans les 2 cas :**

- Une valeur nue qui ressemble à un nombre ou à un booléen (`1`, `1e3`, `true`, `False`) est refusée pour un
  champ texte ou un identifiant : mets-la entre guillemets.
- Le YAML produit par `bdeck decompile` peut utiliser des guillemets doubles. Pour modifier un champ,
  réécris-le en entier à partir de sa valeur décodée, en bloc `|-` ou par un encodeur JSON.
