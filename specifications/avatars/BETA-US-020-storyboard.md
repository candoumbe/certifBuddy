# BETA-US-020 — planche et contrat approuvés

> **Décision du porteur (2026-10-21) :** concepts, palettes, IDs, transitions, durées, contrat v1.0.0 et compatibilité
> avec les maquettes BETA-US-001 approuvés. La distribution avec l’application des assets créés pour le projet est
> autorisée. Aucun asset final n'est produit par cette US ; la production suivra BETA-US-021/022/023.

La [planche de concepts](BETA-US-020-storyboard.svg) compare exactement trois silhouettes originales approuvées. Les
croquis sont des dessins vectoriels éditables, pas des sprites ni des livrables d'avatar définitifs. Les trois
directions respectent la décision de remplacer la mascotte alpha et n'en reprennent aucun pixel.

## Trois concepts approuvés

| ID stable approuvé | Concept            | Silhouette et signes distinctifs                                                                                | Palette approuvée                                   |
|--------------------|--------------------|-----------------------------------------------------------------------------------------------------------------|-----------------------------------------------------|
| `preset-owl`       | Chouette mentor    | Tête large, grands yeux, mortier court ; clignement et inclinaison de tête pour réfléchir.                      | Marine `#283657`, ambre `#EAB45E`, crème `#F4E7C9`  |
| `preset-fox`       | Renard explorateur | Oreilles hautes, museau clair, queue-flèche ; oreilles et queue portent les accents de déplacement/célébration. | Rouille `#C85B35`, miel `#F2C35D`, ivoire `#FFF0D7` |
| `preset-axolotl`   | Axolotl botaniste  | Corps rond, branchies en éventail, petite feuille ; branchies et queue animent les poses.                       | Sauge `#4D9F98`, corail `#E77991`, menthe `#E9F4F2` |

Les identifiants approuvés sont ASCII en kebab-case et ne dépendent pas des noms localisés. Tout remplacement ultérieur
exige une migration explicite des préférences de preset.

## Storyboard commun aux trois concepts

Chaque séquence conserve la silhouette, la palette et le signe propre au concept. Le nombre de frames et leur ordre sont
identiques pour les trois personnages ; les poses sont spécifiques, jamais un sprite générique ou un placeholder
partagé.

| Famille                  | IDs d'animation       | Déclencheur                                                                                 | Frames et durées validées (ms)                                                         | Boucle                    | Fin / état stable                                                                                                  |
|--------------------------|-----------------------|---------------------------------------------------------------------------------------------|----------------------------------------------------------------------------------------|---------------------------|--------------------------------------------------------------------------------------------------------------------|
| Repos                    | `idle`                | Compagnon visible, aucune transition ou réaction prioritaire.                               | 4 : `400, 200, 400, 150`                                                               | Oui                       | Boucle de respiration/clignement ; reste `idle`.                                                                   |
| Déplacement              | `move`                | Déplacement réel du compagnon alors que le mouvement est permis.                            | 4 : `100, 100, 100, 100`                                                               | Oui, pendant le mouvement | Arrêt du déplacement → `idle` ou priorité active.                                                                  |
| Apparition / disparition | `appear`, `disappear` | `appear` à la restauration visible ; `disappear` lorsque l'utilisateur masque le compagnon. | 4 par séquence : `60, 60, 80, 120` pour `appear` ; `120, 80, 60, 40` pour `disappear`. | Non                       | `appear` → résoudre l'état actif (`sleep`, réaction, `request`, `move`, `idle`) ; `disappear` → caché, sans rendu. |
| Demande                  | `request`             | Une invitation est affichée ou une question admissible s'ouvre.                             | 4 : `100, 100, 180, 300`                                                               | Non                       | `idle`, sauf si un état prioritaire est actif.                                                                     |
| Réflexion                | `think`               | Réponse finalisée par « À retravailler » ou « Difficile ».                                  | 4 : `150, 250, 150, 350`                                                               | Non                       | `idle` ; n'altère pas la carte ni sa prochaine échéance.                                                           |
| Célébration              | `celebrate`           | Réponse finalisée par « Correct » ou « Facile ».                                            | 5 : `80, 100, 100, 160, 280`                                                           | Non                       | `idle` ; n'altère pas la carte ni sa prochaine échéance.                                                           |
| Sommeil / pause          | `sleep`               | Pause explicite de la révision pendant que le compagnon est visible.                        | 4 : `500, 500, 800, 1200`                                                              | Oui, jusqu'à la reprise   | Reprise → résoudre l'état actif ; sinon reste `sleep`.                                                             |

La famille apparition/disparition contient deux animations directionnelles ; le contrat comporte donc **huit IDs
d'animation** pour les sept familles demandées. Une durée est attachée à chaque frame, en millisecondes. Le porteur a
validé les nombres de frames, leurs durées et les boucles le 2026-10-21.

## Priorité et transitions approuvées

Ordre de priorité validé, du plus prioritaire au moins prioritaire :

1. **Masquage** : termine/interrompt la séquence visible et joue `disappear`, puis passe à l'état caché. Aucune
   animation n'est rendue quand l'avatar est caché.
2. **Apparition** : à la restauration, joue `appear` une seule fois puis réévalue l'état métier courant ; une invitation
   en attente déclenche ensuite `request`.
3. **Pause** : `sleep` interrompt `idle`, `move` et les réactions ; il boucle jusqu'à la reprise. Un masquage garde la
   priorité sur le sommeil.
4. **Retour de révision** : `think` ou `celebrate` après finalisation ; aucune seconde question ne s'ouvre pour laisser
   passer une réaction.
5. **Demande** : `request` à l'invitation ou à l'ouverture d'une question, avant le déplacement.
6. **Déplacement** : `move` seulement pendant un mouvement effectif et autorisé.
7. **Stable par défaut** : `idle` quand le compagnon est visible et qu'aucune autre condition ne s'applique.

Les animations ponctuelles ne sont pas mises en file si leur événement métier est périmé ; la résolution repart de
l'état courant. Une pause/reprise, un mouvement ou une animation n'écrit aucun résultat de révision et ne touche ni
calendrier, ni compteur, ni statistique.

**Neutralité métier :** « Passer » et « Sans résultat » restent des issues sans autoévaluation ; ils ne déclenchent ni
`think` ni `celebrate`. Ils ne modifient pas l'échéance au titre de l'animation. Seules les évaluations explicites « À
retravailler », « Difficile », « Correct » ou « Facile » choisissent une réaction.

## Dimensions, échelle et export cible

- Référence des trois presets : **32 × 32 pixels logiques**, chaque frame à dimensions identiques.
- Taille cible d'affichage : **128 × 128 DIP** (4 DIP/pixel logique) avec `NearestNeighbor` ; à 125 % un pixel logique
  occupe 5 pixels écran, conforme à la preuve de BETA-US-019. Le lecteur peut préserver ce rapport lors des autres
  facteurs DPI entiers qualifiés.
- Une frame est un PNG non entrelacé, RGBA 8 bits, alpha non prémultiplié, sans fond opaque. Les frames de chaque
  séquence gardent un canvas constant ; les poses, l'ombre et les fondus sont rendus dans ce canvas.
- Le manifeste est UTF-8, LF, `manifest.json`, un dossier par preset ; les chemins sont relatifs au dossier, séparateurs
  `/`, sans chemin absolu ni `..`.
- Identifiants d'animation : `idle`, `move`, `appear`, `disappear`, `request`, `think`, `celebrate`, `sleep`. Les frames
  sont référencées en ordre de lecture dans `frames[]` et nommées `<animationId>/<index sur au moins 2 chiffres>.png`.
- Toutes les durées sont des entiers positifs en ms. `loop` est explicite. Les pixels sont vérifiés sur RGBA décodé non
  prémultiplié ; l'encodage binaire PNG peut varier.

Le contrat commun **`1.0.0`** est approuvé et indépendant d'Atelier : le runtime ne lit que les PNG et ce manifeste. Sa
structure exécutable est décrite par le [JSON Schema](../schemas/avatar-asset-manifest.schema.json) ; les règles métier
et la compatibilité WPF sont vérifiées par l'outil du spike. Le normaliseur Atelier peut évoluer sans changer le format
lu par le runtime.

Le manifeste peut également déclarer `mirrorMoveWhenGoingLeft` (booléen facultatif, `false` par défaut). Si cette
option est vraie, les frames `move` sont dessinées vers la droite et retournées horizontalement lors d'un déplacement
vers la gauche. Seule `move` est retournée ; une direction horizontale inchangée conserve la dernière direction connue,
initialement la droite. Les pixels et leurs empreintes restent inchangés. Les anciens manifestes restent valides, mais
les anciens lecteurs stricts rejettent un manifeste contenant cette nouvelle propriété.

## Provenance, droits et régénération

| Source / export          | État                                                             | Provenance et droits                                                                                                                                                                 | Régénération                                                                                                                                                                                                            |
|--------------------------|------------------------------------------------------------------|--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|-------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| Cette planche SVG        | Présente, concept approuvé                                       | Croquis vectoriels originaux de ce dépôt, sans image tierce embarquée ; le porteur autorise leur distribution avec l’application (2026-10-21).                                       | Éditer `specifications/avatars/BETA-US-020-storyboard.svg`.                                                                                                                                                             |
| Démonstrateur `owl-demo` | Présent, preuve technique seulement                              | [Recette](../../tools/avatar-assets/atelier/owl-demo.recipe) et pixels propres au projet ; Atelier 0.2.0 est MIT et reste sur le poste d'auteur. Il ne s'agit pas d'un preset final. | [Exports versionnés](../../assets/avatar-spike/owl-demo/) ; régénération par [`regenerate-spike.ps1`](../../tools/avatar-assets/regenerate-spike.ps1) avec `-Verify` (Atelier sous WSL2, hors réseau durant le replay). |
| Trois presets finaux     | Produits en BETA-US-021/022/023, planches validées le 2026-10-21 | Kits de poses et recettes propres au projet ; distribution autorisée par le porteur ([inventaire](../../assets/avatars/README.md)).                                                  | `regenerate-presets.ps1 -Verify` ([procédure](../../tools/avatar-assets/README.md#presets-livrés-beta-us-021022023)).                                                                                                   |

## Décisions du porteur enregistrées

Le 2026-10-21, le porteur a approuvé les trois concepts, palettes/IDs, les transitions (priorités, déclencheurs,
boucles, frames et durées), le contrat v1.0.0 (32 × 32, PNG RGBA transparent, 128 DIP, manifeste) et sa compatibilité
avec les maquettes BETA-US-001. Il a aussi autorisé la distribution avec l’application des assets créés pour le projet.
Ces décisions terminent BETA-US-020 ; les sources, recettes et droits des exports finaux seront consignés dans
BETA-US-021/022/023.
