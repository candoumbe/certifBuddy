# Traitement de la source

Ce document couvre tout ce qui précède l'écriture du deck. Tu y as de la liberté : choisis les outils et les
scripts adaptés à la source. Les règles du deck lui-même sont dans `SKILL.md`.

## Sommaire

1. Principe
2. Enquêter sur les outils
3. Dossier de travail
4. Fichier intermédiaire
5. Étapes du traitement
6. Images
7. Sous-agent
8. Générer le YAML par script

## 1. Principe

Lis la source pour comprendre sa structure, puis écris un script qui extrait toutes les questions. Ne recopie pas
les questions une à une : chaque recopie à la main risque une faute, une reformulation ou un oubli.

Exceptions, à noter dans le rapport :

- Petite source (une dizaine de questions) : une extraction par lecture directe est acceptable.
- Source qu'aucun script ne lit (PDF scanné, capture d'écran) : extrais par lecture directe, avec un contrôle
  question par question.

## 2. Enquêter sur les outils

Teste les capacités dans cet ordre. Une capacité compte, pas seulement un interpréteur : Python sans
`pdfplumber` et sans accès à `pip` ne lit pas un PDF.

| Priorité | Outil | Test (Git Bash et PowerShell) | Usage typique |
|---|---|---|---|
| 1 | Outils natifs de l'agent | Ton contexte | Lire un PDF, une image, une page web |
| 2 | Python 3 | `py -3 --version`, puis `python --version` | Extraction, nettoyage, génération du YAML |
| 2a | Bibliothèques Python | `py -3 -c "import pdfplumber"`, `py -3 -c "import docx"`, `py -3 -c "import PIL"` | PDF, Word, images |
| 3 | Node.js | `node --version` | Extraction, génération du YAML |
| 4 | PowerShell 7 | `pwsh -NoProfile -Command '$PSVersionTable.PSVersion.ToString()'` | Tout, sauf la lecture de PDF |
| 5 | Windows PowerShell 5.1 | `powershell -NoProfile -Command '$PSVersionTable.PSVersion.ToString()'` | Dernier recours, toujours présent sous Windows |

Pièges connus :

- `python` peut être l'alias du Microsoft Store : il affiche « Python was not found » et renvoie le code 9009.
  Ce n'est pas un Python installé.
- Installer une bibliothèque (`pip install`, `npm install`) demande l'accord de l'utilisateur et un accès réseau.
  En cas d'échec réseau, ne réessaie pas : passe à l'outil suivant.
- Une entreprise peut imposer le mode de langage restreint à PowerShell, qui bloque `Add-Type` et
  `System.Drawing`. Teste `powershell -NoProfile -Command '$ExecutionContext.SessionState.LanguageMode'` :
  il faut `FullLanguage`.
- La stratégie d'exécution peut bloquer un fichier `.ps1`. Lance-le avec
  `powershell -NoProfile -ExecutionPolicy Bypass -File <script>.ps1`. Si une stratégie de groupe l'interdit,
  arrête et explique.
- Garde les commandes entre guillemets simples dans Git Bash : entre guillemets doubles, bash remplace
  `$PSVersionTable` par une chaîne vide.

Confirmation :

1. Présente à l'utilisateur, en une seule question, les outils trouvés et la chaîne recommandée pour chaque
   tâche (lecture de la source, images, génération du YAML).
2. Note la réponse dans `<travail>/environnement.md` : date, outils et versions, choix, confirmation. Ne repose
   pas la question tant que ce fichier existe.
3. Sans utilisateur présent, prends le premier outil disponible pour chaque tâche et note ce choix dans le
   rapport.

## 3. Dossier de travail

```text
<travail>/
├── environnement.md      Outils trouvés et chaîne confirmée
├── source/               Copies des fichiers sources. Ne modifie jamais les originaux.
├── scripts/              Scripts écrits pour ce deck
├── extraction/           Fichiers intermédiaires et pièces extraites
├── images/               Images conformes, référencées par `asset`
├── deck.yaml
└── deck.rapport.md
```

N'écris rien dans le dossier du skill. Garde les scripts : le rapport les cite, et ils servent à régénérer le
deck après une correction.

## 4. Fichier intermédiaire

Le fichier intermédiaire sépare l'extraction de l'écriture du deck. Choisis un format que ton langage lit et
écrit sans bibliothèque externe (CSV, JSON Lines). Une entrée par question :

| Champ | Contenu |
|---|---|
| `source` | Emplacement : fichier, page, numéro de question, URL |
| `numero` | Numéro de la question dans la source |
| `enonce` | Texte brut de l'énoncé, tel que dans la source après nettoyage |
| `options` | Liste ordonnée de couples marqueur et texte |
| `cle` | Bonne réponse telle que la source l'écrit (marqueurs, valeur) |
| `explication` | Texte brut de l'explication |
| `pieces` | Images, code, tableaux, avec le chemin des fichiers extraits |
| `forme` | Ligne de `correspondances.md` retenue |
| `uid` | UID de carte (`Q0001`), attribué une fois pour toutes |
| `notes` | Doutes sur la clé, pertes, raison d'un refus |

Les textes restent bruts : n'échappe rien dans ce fichier. L'échappement se fait seulement à l'écriture du YAML,
par `<deck> text escape`.

## 5. Étapes du traitement

1. **Extraire.** Repère la structure de la source : numérotation, marqueurs d'options (`A.`, `B)`), mots-clés
   de réponse (« Answer », « Correct answer », « Explanation »). Garde la page et le numéro de chaque question.
2. **Nettoyer.**
   - Retire les en-têtes, pieds de page, numéros de page et filigranes.
   - Recolle les mots coupés en fin de ligne, et les lignes d'un même paragraphe : dans le deck, chaque retour à
     la ligne s'affiche.
   - Réduis les espaces multiples.
   - Ne reformule rien, ne corrige pas le fond, ne traduis rien.
3. **Dédoublonner.** Une question avec le même énoncé normalisé et les mêmes options qu'une autre est un
   doublon. Garde la première, et liste les autres dans le rapport.
4. **Classer.** Remplis `forme` d'après `correspondances.md`. Une forme refusée reste dans le fichier, avec la
   raison dans `notes`.
5. **Préparer les images** (§ 6).
6. **Découper.** Une carte a 100 éléments au plus, et un deck une seule langue. Découpe une étude de cas trop
   longue, et sépare les langues.
7. **Contrôler par script.** Avant d'écrire le YAML, vérifie automatiquement :
   - chaque `enonce` est non vide ;
   - une forme à choix a au moins 2 options ;
   - chaque `cle` désigne une option existante ;
   - chaque `enonce` normalisé figure dans le texte de la source, ce qui détecte une reformulation ;
   - la numérotation est continue : un numéro manquant est une question oubliée, à signaler.

## 6. Images

Le format `.bdeck` accepte uniquement des images PNG ou JPEG, de 4 Mio et 16 000 000 pixels au plus. Contrôle
toutes les images avant la première validation : l'outil s'arrête à la première image non conforme.

- Extrais les pièces de la source dans `extraction/`, puis écris les versions conformes dans `images/`.
  Ne modifie jamais un original.
- Réduis en gardant les proportions, et n'agrandis jamais.
- Si un PNG dépasse encore 4 Mio après réduction, enregistre-le en JPEG.
- Les GIF et BMP doivent être convertis. `System.Drawing` ne lit ni WebP ni SVG : utilise un autre outil
  (Pillow, un navigateur), ou demande une autre version de l'image à l'utilisateur.

Exemple en Windows PowerShell 5.1, à adapter puis à tester sur une image avant le lot :

```powershell
Add-Type -AssemblyName System.Drawing
$maxPixels = 16000000   # limite du format .bdeck
$maxBytes = 4MB         # limite du format .bdeck
# Chemins absolus : .NET ne suit pas Set-Location.
$images = (Resolve-Path 'images').Path

Get-ChildItem (Resolve-Path 'extraction').Path -File | ForEach-Object {
    $image = [System.Drawing.Image]::FromFile($_.FullName)
    try {
        $png = $image.RawFormat.Equals([System.Drawing.Imaging.ImageFormat]::Png)
        $jpeg = $image.RawFormat.Equals([System.Drawing.Imaging.ImageFormat]::Jpeg)
        $pixels = [long]$image.Width * $image.Height
        $target = Join-Path $images ($_.BaseName + '.png')
        if (($png -or $jpeg) -and $pixels -le $maxPixels -and $_.Length -le $maxBytes) {
            Copy-Item $_.FullName (Join-Path $images $_.Name)
        }
        else {
            $scale = [Math]::Min(1.0, [Math]::Sqrt($maxPixels / $pixels))
            $width = [int][Math]::Floor($image.Width * $scale)
            $height = [int][Math]::Floor($image.Height * $scale)
            $bitmap = New-Object System.Drawing.Bitmap $image, $width, $height
            try {
                $bitmap.Save($target, [System.Drawing.Imaging.ImageFormat]::Png)
                if ((Get-Item $target).Length -gt $maxBytes) {
                    Remove-Item $target
                    $bitmap.Save((Join-Path $images ($_.BaseName + '.jpg')), [System.Drawing.Imaging.ImageFormat]::Jpeg)
                }
            }
            finally { $bitmap.Dispose() }
        }
    }
    finally { $image.Dispose() }
}
```

Avec Python et Pillow, la même logique tient en quelques lignes (`Image.open`, `thumbnail`, `save`).

## 7. Sous-agent

Si ton environnement propose des sous-agents, un modèle plus léger peut traiter les gros volumes : classer,
nettoyer, repérer des doublons. Un modèle léger reformule et invente plus facilement. Applique donc ces règles :

- Le sous-agent produit des données structurées (une forme par question, des champs nettoyés), jamais le YAML.
- Il ne crée, ne complète ni ne corrige jamais une clé de réponse.
- Un script compare sa sortie à la source (§ 5, étape 7).
- Contrôle toi-même un échantillon, et toutes les questions qu'il signale comme ambiguës.
- Sans sous-agent, fais ce travail toi-même ou par script.

## 8. Générer le YAML par script

Le script lit le fichier intermédiaire et écrit `deck.yaml` :

1. Pour chaque texte copié de la source, appelle `<deck> text escape -` : le texte brut entre par l'entrée
   standard en UTF-8, le texte échappé sort par la sortie standard. Utilise `text code -` pour le code, et
   `--keep-lists` pour une série d'affirmations écrite en liste.
2. Écris la structure YAML ligne par ligne : clés, indentation de 2 espaces, listes.
3. Sérialise chaque valeur texte avec l'encodeur JSON du langage. Une chaîne JSON est un scalaire YAML valide
   entre guillemets doubles. N'écris jamais ces guillemets à la main.
4. Écris `schemaVersion`, `kind`, `section`, `language` et l'`expected` d'une `checkbox` sans guillemets.
5. Enregistre le fichier en UTF-8 sans BOM, avec des fins de ligne LF.
6. Lance `<deck> yaml validate`. En cas d'erreur, corrige le script ou le fichier intermédiaire, puis régénère.

Exemple en Python pour une carte à choix unique, à compléter pour les autres formes :

```python
import json
import subprocess

DECK = r"C:/chemin/du/skill/bin/CertifBuddy.Decks.exe"


def escape(text, *options):
    run = subprocess.run([DECK, "text", "escape", "-", *options],
                         input=text.encode("utf-8"), capture_output=True)
    if run.returncode != 0:
        raise RuntimeError(run.stderr.decode("utf-8", "replace"))
    return run.stdout.decode("utf-8").removesuffix("\n")  # l'outil ajoute un saut de ligne final


def q(value):
    return json.dumps(value, ensure_ascii=False)


def single_choice(item):
    markers = [marker for marker, _text in item["options"]]
    key = markers.index(item["cle"])            # la clé telle que la source l'écrit, par exemple "B"
    correct = item["options"][key][1]
    answer = f"{correct}\n\n{item['explication']}" if item["explication"] else correct
    lines = [
        f"  - uid: {q(item['uid'])}",
        f"    question: {q(escape(item['enonce']))}",
        f"    answer: {q(escape(answer))}",     # bonne réponse, puis explication
        "    elements:",
        "      - id: 'choix'",
        "        kind: radio",
        "        section: question",
        "        options:",
    ]
    for index, (_marker, text) in enumerate(item["options"]):
        lines += [f"          - id: {q(f'o{index + 1}')}", f"            label: {q(text)}"]
    lines.append(f"        expected: {q(f'o{key + 1}')}")
    return lines


def write_deck(path, title, language, items):
    lines = ["schemaVersion: 2", f"title: {q(title)}", f"language: {language}", "cards:"]
    for item in items:
        lines += single_choice(item)
    with open(path, "w", encoding="utf-8", newline="\n") as handle:
        handle.write("\n".join(lines) + "\n")
```

Points d'attention en Windows PowerShell 5.1 :

- Avant d'appeler l'outil, impose l'UTF-8 dans les 2 sens :
  `$utf8 = New-Object System.Text.UTF8Encoding $false; $OutputEncoding = $utf8; [Console]::OutputEncoding = $utf8`.
  Sinon, PowerShell transmet le texte en ASCII et perd les accents.
- La sortie d'un programme externe arrive en tableau de lignes : rejoins-la avec ``-join "`n"``.
- `ConvertTo-Json -InputObject $texte` sérialise une chaîne. Pour un objet, ajoute `-Depth 10` : par défaut,
  PowerShell coupe tout objet au-delà de la profondeur 2.
- `Out-File` écrit en UTF-16 et `Set-Content` en ANSI. Écris avec
  `[System.IO.File]::WriteAllText($chemin, $texte, $utf8)`.
