# Chaîne d’auteur des assets avatar — Atelier vers WPF

Procédure qualifiée par le spike [BETA-US-019](../../backlog/beta/features/05-assets-atelier/BETA-US-019-spike-atelier-wpf.md) le 21/10/2026. Atelier est un **outil d’auteur** utilisé pendant le développement : Certif Buddy ne le démarre, ne l’installe ni ne l’embarque jamais ([spécification 09, AC-6](../../specifications/09-beta-avatar.md)).

## Vue d’ensemble

```text
recette Atelier (.recipe, JSONL versionné)
  └─ WSL : atelier replay + doc_export op=sheet   → sheet.png (RGBA 8 bits) + sheet.json
      └─ Windows : CertifBuddy.AvatarAssets normalize → frames PNG RGBA + manifest.json (versionnés)
          └─ WPF : lecture des seuls PNG + manifeste, sans Atelier, WSL, script ni réseau
```

| Élément | Emplacement |
|---|---|
| Recette source du démonstrateur | [atelier/owl-demo.recipe](atelier/owl-demo.recipe) |
| Export Atelier rejoué dans un `ATELIER_HOME` jetable | [atelier/export-sheet.sh](atelier/export-sheet.sh) |
| Normalisation, vérification, comparaison et rendu WPF | [CertifBuddy.AvatarAssets/](CertifBuddy.AvatarAssets/) |
| Régénération complète hors réseau | [regenerate-spike.ps1](regenerate-spike.ps1) |
| Exports versionnés du démonstrateur | [../../assets/avatar-spike/owl-demo/](../../assets/avatar-spike/owl-demo/) |

## Environnement d’auteur testé

| Composant | Version testée |
|---|---|
| Windows | 11 Entreprise 10.0.26200 |
| WSL | 2.4.13.0, noyau 5.15.167.4-microsoft-standard-WSL2 |
| Distribution | Ubuntu 24.04.2 LTS (`curl`, `python3` 3.12.3, `unshare` util-linux 2.39.3) |
| Atelier | 0.2.0, release officielle `atelier-x86_64-unknown-linux-musl.tar.gz` (commit `4e644e4`), binaire SHA-256 `f36556911a02155e932d4623b902eb61f88ce0e17f4700d143694c991ccbfc12` |
| .NET SDK | 10.0.112 (`net10.0-windows`, WPF) |

Atelier ne publie pas de binaire Windows (releases macOS/Linux uniquement) ; WSL2 est donc requis **sur le poste d’auteur seulement**.

### Installation d’Atelier (poste d’auteur, une fois, réseau requis)

Dans WSL, version épinglée, sans modifier le profil shell ni enregistrer d’agent :

```sh
curl -fsSL https://github.com/marmikshah/atelier/releases/download/v0.2.0/install.sh |
  ATELIER_VERSION=v0.2.0 ATELIER_INSTALL_DIR="$HOME/.local/atelier-v0.2.0/bin" \
  ATELIER_NO_MODIFY_PATH=1 ATELIER_NO_CONNECT=1 sh
~/.local/atelier-v0.2.0/bin/atelier --version   # atelier 0.2.0
```

Le script d’installation vérifie l’archive contre le `SHA256SUMS` de la release. `export-sheet.sh` refuse toute autre version qu’`atelier 0.2.0` (surcharge du chemin par `ATELIER_BIN`).

## Régénérer et vérifier (hors réseau)

Depuis la racine du dépôt, sous Windows :

```powershell
# Compare une régénération complète aux exports versionnés, sans les modifier
pwsh tools/avatar-assets/regenerate-spike.ps1 -Verify

# Réécrit les exports versionnés après modification de la recette
pwsh tools/avatar-assets/regenerate-spike.ps1
```

L’étape WSL s’exécute dans `unshare -rn` : seul le loopback existe et toute résolution réseau échoue. Le script fonctionne aussi sous Windows PowerShell 5.1.

Commandes unitaires de l’outil Windows (`dotnet run --project tools/avatar-assets/CertifBuddy.AvatarAssets -- …`) :

| Commande | Rôle |
|---|---|
| `normalize <sheet.json> <dossier> --preset <id> --recipe <chemin>` | Découpe la spritesheet en frames PNG RGBA et écrit `manifest.json` |
| `verify <dossier>` | Contrôle dimensions, durées positives et empreintes des pixels décodés |
| `compare <attendu> <obtenu>` | Compare manifestes et pixels décodés de deux exports |
| `render <dossier> <capture.png> [--scale 4] [--dpi 96]` | Rend chaque frame dans des `Image` WPF et contrôle chaque pixel logique |
| `show <dossier> [--animation idle] [--seconds 3] [--screenshot capture.png]` | Joue l’animation dans une fenêtre de bureau transparente, sans focus |

## Contrat commun des exports

Le storyboard BETA-US-020 et le contrat indépendant de l’outil d’auteur en version `1.0.0` ont été approuvés par le porteur le 2026-10-21. La production des presets finaux relève de BETA-US-021/022/023 :

- un dossier par preset ; `manifest.json` (UTF-8, LF) et une frame PNG RGBA 8 bits non entrelacée par fichier, `<animation>/<NN>.png` ;
- dimensions de production : 32 × 32 pixels logiques ; identifiants ASCII stables en kebab-case ;
- manifeste : `contractVersion`, `presetId`, `logicalWidth`, `logicalHeight`, `source` (`tool`, `toolVersion`, `recipe`) et `animations[]` (`id`, `loop`, `frames[]` ordonnées avec `path`, `durationMs` > 0, `rgbaSha256`) ;
- le [JSON Schema v1.0.0](../../specifications/schemas/avatar-asset-manifest.schema.json) fixe la structure et les types ; le vérificateur contrôle aussi versions, identifiants, chemins, durées, empreintes et dimensions réelles des PNG ;
- `rgbaSha256` est l’empreinte des octets RGBA **décodés**, non prémultipliés : la reproductibilité porte sur les pixels, pas sur l’encodage binaire du PNG ;
- les animations proviennent des tags Atelier (`forward` ou `reverse`) ; `pingpong` n’est pas pris en charge et doit être converti explicitement par la recette avant export. Le lecteur ne dépend ni d’Atelier ni de ses métadonnées.

## Contraintes vérifiées

| Contrainte | Constat |
|---|---|
| `ATELIER_HOME` sur le système de fichiers Windows (`/mnt/c`, 9p) | Échec systématique (5/5) : `renameat2(RENAME_EXCHANGE)` renvoie `EINVAL`. Le home doit être sur ext4 WSL ; `export-sheet.sh` utilise `mktemp -d` (`/tmp`). Recette et sorties peuvent rester sur `/mnt/c`. |
| `--home` vide | Atelier écrit alors `documents/` dans le répertoire courant ; toujours passer un home explicite. |
| Fins de ligne | Avec `core.autocrlf=true`, un `.sh` en CRLF échoue (`set: Illegal option -`) ; `.gitattributes` force LF pour `*.sh` et `*.recipe`. Une recette CRLF est tolérée. |
| Identifiant de document | `atelier replay` réattribue un nouvel identifiant ; le script le relit via `list_docs`. |
| Mise à l’échelle Windows | Avec `BitmapScalingMode.NearestNeighbor`, aucune couleur interpolée de 96 à 192 dpi. À l’échelle 3, les pixels logiques font 3/4 px à 125 %, 4/5 px à 150 %, 5/6 px à 175 % ; à l’échelle 4, ils restent réguliers (4, 5, 6, 7, 8 px). Choisir une taille d’affichage multiple de 4 DIP par pixel logique. |
| Minuterie WPF | `DispatcherTimer` respecte ordre et boucle ; durées mesurées ≈ +4 ms, première frame allongée par le démarrage. Le lecteur BETA-US-024 doit planifier sur une horloge plutôt qu’accumuler les intervalles s’il vise une dérive nulle. |

## Provenance et droits

- Atelier est distribué sous licence MIT (© Marmik Shah). Il n’est ni redistribué ni lié à Certif Buddy : seuls les PNG et manifestes produits sont livrés, donc aucune notice Atelier n’est requise dans l’application.
- La recette du démonstrateur et ses pixels ont été écrits pour ce projet (aucun asset tiers, aucune génération distante) ; la palette et la grille sont dans la recette.
- Le README Atelier précise que son code est intégralement écrit par IA sans revue humaine ligne à ligne : l’outil reste confiné au poste d’auteur, dans un home jetable, et son exécution d’export se fait sans réseau.
