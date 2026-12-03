# Chaîne d’auteur des assets avatar — Atelier vers WPF

Procédure qualifiée par le
spike [BETA-US-019](../../backlog/beta/features/05-assets-atelier/BETA-US-019-spike-atelier-wpf.md) le 21/10/2026.
Atelier est un **outil d’auteur** utilisé pendant le développement : Certif Buddy ne le démarre, ne l’installe ni ne
l’embarque jamais ([spécification 09, AC-6](../../specifications/09-beta-avatar.md)).

## Vue d’ensemble

```text
recette Atelier (.recipe, JSONL versionné)
  └─ WSL : atelier replay + doc_export op=sheet   → sheet.png (RGBA 8 bits) + sheet.json
      └─ Windows : CertifBuddy.AvatarAssets normalize → frames PNG RGBA + manifest.json (versionnés)
          └─ WPF : lecture des seuls PNG + manifeste, sans Atelier, WSL, script ni réseau
```

| Élément                                               | Emplacement                                                                |
|-------------------------------------------------------|----------------------------------------------------------------------------|
| Recette source du démonstrateur                       | [atelier/owl-demo.recipe](atelier/owl-demo.recipe)                         |
| Export Atelier rejoué dans un `ATELIER_HOME` jetable  | [atelier/export-sheet.sh](atelier/export-sheet.sh)                         |
| Normalisation, vérification, comparaison et rendu WPF | [CertifBuddy.AvatarAssets/](CertifBuddy.AvatarAssets/)                     |
| Régénération complète hors réseau                     | [regenerate-spike.ps1](regenerate-spike.ps1)                               |
| Exports versionnés du démonstrateur                   | [../../assets/avatar-spike/owl-demo/](../../assets/avatar-spike/owl-demo/) |
| Kits de poses des presets livrés                      | [presets/](presets/)                                                       |
| Recettes Atelier compilées des presets                | [atelier/preset-*.recipe](atelier/)                                        |
| Régénération des presets livrés                       | [regenerate-presets.ps1](regenerate-presets.ps1)                           |
| Exports livrés et inventaire                          | [../../assets/avatars/](../../assets/avatars/README.md)                    |

## Environnement d’auteur testé

| Composant    | Version testée                                                                                                                                                              |
|--------------|-----------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| Windows      | 11 Entreprise 10.0.26200                                                                                                                                                    |
| WSL          | 2.4.13.0, noyau 5.15.167.4-microsoft-standard-WSL2                                                                                                                          |
| Distribution | Ubuntu 24.04.2 LTS (`curl`, `python3` 3.12.3, `unshare` util-linux 2.39.3)                                                                                                  |
| Atelier      | 0.2.0, release officielle `atelier-x86_64-unknown-linux-musl.tar.gz` (commit `4e644e4`), binaire SHA-256 `f36556911a02155e932d4623b902eb61f88ce0e17f4700d143694c991ccbfc12` |
| .NET SDK     | 10.0.112 (`net10.0-windows`, WPF)                                                                                                                                           |

Atelier ne publie pas de binaire Windows (releases macOS/Linux uniquement) ; WSL2 est donc requis **sur le poste
d’auteur seulement**.

### Installation d’Atelier (poste d’auteur, une fois, réseau requis)

Dans WSL, version épinglée, sans modifier le profil shell ni enregistrer d’agent :

```sh
curl -fsSL https://github.com/marmikshah/atelier/releases/download/v0.2.0/install.sh |
  ATELIER_VERSION=v0.2.0 ATELIER_INSTALL_DIR="$HOME/.local/atelier-v0.2.0/bin" \
  ATELIER_NO_MODIFY_PATH=1 ATELIER_NO_CONNECT=1 sh
~/.local/atelier-v0.2.0/bin/atelier --version   # atelier 0.2.0
```

Le script d’installation vérifie l’archive contre le `SHA256SUMS` de la release. `export-sheet.sh` refuse toute autre
version qu’`atelier 0.2.0` (surcharge du chemin par `ATELIER_BIN`).

## Régénérer et vérifier (hors réseau)

Depuis la racine du dépôt, sous Windows :

```powershell
# Compare une régénération complète aux exports versionnés, sans les modifier
pwsh tools/avatar-assets/regenerate-spike.ps1 -Verify

# Réécrit les exports versionnés après modification de la recette
pwsh tools/avatar-assets/regenerate-spike.ps1
```

L’étape WSL s’exécute dans `unshare -rn` : seul le loopback existe et toute résolution réseau échoue. Le script
fonctionne aussi sous Windows PowerShell 5.1.

Commandes unitaires de l’outil Windows (`dotnet run --project tools/avatar-assets/CertifBuddy.AvatarAssets -- …`) :

| Commande                                                                        | Rôle                                                                                                                                                                   |
|---------------------------------------------------------------------------------|------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `compile <kit.json> <recette.recipe> [--check]`                                 | Compile un kit de poses en recette Atelier (une grille par frame, un tag par animation) ; `--check` vérifie que la recette versionnée est à jour                       |
| `draft <kit.json> <dossier>`                                                    | Écrit un brouillon du preset directement depuis le kit, sans Atelier, pour itérer sur le dessin                                                                        |
| `normalize <sheet.json> <dossier> --preset <id> --recipe <chemin> [--kit <kit.json>] [--complete]` | Découpe la spritesheet en frames PNG RGBA et écrit `manifest.json` ; le kit facultatif fournit les options du preset et `--complete` exige les huit animations dans l’ordre |
| `verify <dossier> [--complete]`                                                 | Contrôle dimensions, durées positives et empreintes des pixels décodés ; `--complete` contrôle aussi preset approuvé, animations, boucles et durées du storyboard      |
| `compare <attendu> <obtenu>`                                                    | Compare manifestes et pixels décodés de deux exports                                                                                                                   |
| `planche <dossier> <planche.png> [--scale 4]`                                   | Rend toutes les séquences, lues par WPF depuis les PNG, à la taille cible sur damier                                                                                   |
| `render <dossier> <capture.png> [--scale 4] [--dpi 96]`                         | Rend chaque frame dans des `Image` WPF et contrôle chaque pixel logique                                                                                                |
| `show <dossier> [--animation idle] [--seconds 3] [--screenshot capture.png]`    | Joue l’animation dans une fenêtre de bureau transparente, sans focus                                                                                                   |

## Contrat commun des exports

Le storyboard BETA-US-020 et le contrat indépendant de l’outil d’auteur en version `1.0.0` ont été approuvés par le
porteur le 2026-10-21. Les presets finaux ont été produits en BETA-US-021/022/023 (voir ci-dessous) :

- un dossier par preset ; `manifest.json` (UTF-8, LF) et une frame PNG RGBA 8 bits non entrelacée par fichier,
  `<animation>/<NN>.png` ;
- dimensions de production : 32 × 32 pixels logiques ; identifiants ASCII stables en kebab-case ;
- manifeste : `contractVersion`, `presetId`, `logicalWidth`, `logicalHeight`, `source` (`tool`, `toolVersion`, `recipe`)
  et `animations[]` (`id`, `loop`, `frames[]` ordonnées avec `path`, `durationMs` > 0, `rgbaSha256`) ;
- `mirrorMoveWhenGoingLeft` est facultatif et vaut `false` par défaut. À `true`, les frames `move` orientées vers la droite
  sont retournées au rendu lors d'un déplacement vers la gauche. Les anciens lecteurs stricts rejettent cette propriété ;
- le [JSON Schema v1.0.0](../../specifications/schemas/avatar-asset-manifest.schema.json) fixe la structure et les
  types ; le vérificateur contrôle aussi versions, identifiants, chemins, durées, empreintes et dimensions réelles des
  PNG ;
- `rgbaSha256` est l’empreinte des octets RGBA **décodés**, non prémultipliés : la reproductibilité porte sur les
  pixels, pas sur l’encodage binaire du PNG ;
- les animations proviennent des tags Atelier (`forward` ou `reverse`) ; `pingpong` n’est pas pris en charge et doit
  être converti explicitement par la recette avant export. Le lecteur ne dépend ni d’Atelier ni de ses métadonnées.

## Presets livrés (BETA-US-021/022/023)

```text
kit de poses (presets/<preset>.kit.json : palette, parties, composition des 33 frames)
  └─ Windows : CertifBuddy.AvatarAssets compile → atelier/<preset>.recipe (JSONL, LF, versionnée)
      └─ WSL hors réseau : export-sheet.sh (Atelier 0.2.0 replay + doc_export)
          └─ Windows : normalize --kit <kit.json> --complete → assets/avatars/<preset>/ ; planche → specifications/avatars/<preset>-planche.png
```

- Un kit décrit la palette (`#rrggbb` ou `#rrggbbaa`), des parties en grilles de caractères et, pour chacune des huit
  animations, la liste de couches de chaque frame : `[partie|@groupe, x, y, options…]` avec `flip` (miroir), `d50`/`d25`
  (tramage des fondus d’apparition/disparition) et `o:<couleur>` (contour). Le compilateur refuse un preset non
  approuvé, une animation manquante, un nombre de frames différent du storyboard ou une frame entièrement opaque/vide.
- Le kit peut définir `mirrorMoveWhenGoingLeft` ; `draft` et `normalize --kit` transmettent cette option au manifeste.
  Sans `--kit`, `normalize` utilise `false`, comme pour les anciens exports.
- La recette n’utilise que `doc_new`, `doc_palette`, `doc_layer`, `doc_frame`, `doc_paint_grid` (une grille 32 × 32 par
  frame) et `doc_add_tag` (`forward`) : aucun effet dépendant de l’implémentation d’Atelier. Les durées viennent du
  storyboard ; les boucles sont fixées par `normalize` depuis le storyboard, Atelier ne les exportant pas.
- Les trois presets sont produits indépendamment : leurs kits ne partagent ni partie ni couleur, et un test vérifie
  qu’aucune frame n’est commune à deux presets.
- `regenerate-presets.ps1 -Verify` contrôle que chaque recette versionnée est à jour, rejoue Atelier sous `unshare -rn`,
  puis compare pixels décodés et manifestes aux exports versionnés. Exécuté le 2026-10-21 : trois presets identiques.
  Les tests vérifient aussi que chaque frame exportée par Atelier reproduit exactement la composition du kit.

Inventaire, provenance et droits : [assets/avatars](../../assets/avatars/README.md).

## Contraintes vérifiées

| Contrainte                                                       | Constat                                                                                                                                                                                                                                                                                                    |
|------------------------------------------------------------------|------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `ATELIER_HOME` sur le système de fichiers Windows (`/mnt/c`, 9p) | Échec systématique (5/5) : `renameat2(RENAME_EXCHANGE)` renvoie `EINVAL`. Le home doit être sur ext4 WSL ; `export-sheet.sh` utilise `mktemp -d` (`/tmp`). Recette et sorties peuvent rester sur `/mnt/c`.                                                                                                 |
| `--home` vide                                                    | Atelier écrit alors `documents/` dans le répertoire courant ; toujours passer un home explicite.                                                                                                                                                                                                           |
| Fins de ligne                                                    | Avec `core.autocrlf=true`, un `.sh` en CRLF échoue (`set: Illegal option -`) ; `.gitattributes` force LF pour `*.sh` et `*.recipe`. Une recette CRLF est tolérée.                                                                                                                                          |
| Identifiant de document                                          | `atelier replay` réattribue un nouvel identifiant ; le script le relit via `list_docs`.                                                                                                                                                                                                                    |
| Mise à l’échelle Windows                                         | Avec `BitmapScalingMode.NearestNeighbor`, aucune couleur interpolée de 96 à 192 dpi. À l’échelle 3, les pixels logiques font 3/4 px à 125 %, 4/5 px à 150 %, 5/6 px à 175 % ; à l’échelle 4, ils restent réguliers (4, 5, 6, 7, 8 px). Choisir une taille d’affichage multiple de 4 DIP par pixel logique. |
| Minuterie WPF                                                    | `DispatcherTimer` respecte ordre et boucle ; durées mesurées ≈ +4 ms, première frame allongée par le démarrage. Le lecteur BETA-US-024 planifie chaque frame depuis une horloge monotone (`Stopwatch`) : le retard d’un tick n’est pas reporté sur les frames suivantes.                                   |

## Provenance et droits

- Atelier est distribué sous licence MIT (© Marmik Shah). Il n’est ni redistribué ni lié à Certif Buddy : seuls les PNG
  et manifestes produits sont livrés, donc aucune notice Atelier n’est requise dans l’application.
- La recette du démonstrateur et ses pixels ont été écrits pour ce projet (aucun asset tiers, aucune génération
  distante) ; la palette et la grille sont dans la recette.
- Le README Atelier précise que son code est intégralement écrit par IA sans revue humaine ligne à ligne : l’outil reste
  confiné au poste d’auteur, dans un home jetable, et son exécution d’export se fait sans réseau.
