# BETA-US-019 — Qualifier Atelier ou le repli local vers WPF

- **Feature :** Assets avatar — Atelier ou repli local
- **Type :** Spike technique bloquant pour les assets
- **Priorité :** 1 — High
- **État :** [x] Terminé — voie A Atelier qualifiée le 21/10/2026, plan B non applicable
- **Dépendances :** Aucune US beta ; environnement WPF alpha existant.
- **Références :** [Avatar beta, AC-5, AC-6 et FC-1](../../../../specifications/09-beta-avatar.md)

## User Story

En tant qu’équipe de développement, je veux qualifier Atelier en priorité ou une génération locale par scripts autorisée
afin de produire les avatars sans dépendre d’un outil inutilisable.

## Description

Deux voies alternatives, pas deux prérequis cumulatifs : A — Atelier ; B — scripts locaux déterministes et sources pixel
art versionnées, sans autre éditeur obligatoire. Le choix de repli est accepté en principe ; son activation exige encore
le constat d’échec d’Atelier et l’accord explicite du porteur. Aucune voie n’est déjà démontrée.

## Critères d’acceptation

- [x] L’essai prioritaire Atelier consigne soit un sprite transparent et une animation générés, exportés, régénérés puis
  affichés dans WPF Windows, soit les preuves du blocage déclenchant la décision du porteur. Un constat d’échec seul ne
  qualifie pas la chaîne.
- [x] L’environnement d’auteur réellement utilisé, les versions, commandes et formats sont documentés pour reproduction.
- [x] Le rendu de la voie retenue fonctionne sans Atelier, scripts ou outil d’auteur sur le poste d’exécution, et sans
  réseau.
- [x] Les limites Windows, les éventuelles conditions de distribution et la reproductibilité sont vérifiées, pas
  supposées.
- [x] En cas de blocage Atelier (exécution/build, export, reproductibilité ou droits), les essais, versions et preuves
  sont consignés ; après 4 h sans démonstrateur, le porteur décide de poursuivre Atelier ou d’activer le plan B. Sans
  accord, la branche assets reste bloquée. — Sans objet : aucun blocage, démonstrateur obtenu en ≈ 1 h 20.
- [x] Si le plan B est autorisé, des grilles/couches pixel art, palettes et poses versionnées alimentent un générateur
  local déterministe ; un sprite transparent et une animation sont exportés, régénérés et affichés dans WPF Windows. Le
  choix d’outillage/versions/commandes est consigné, de préférence avec .NET déjà présent. — Non applicable : plan B non
  activé.
- [x] La voie qualifiée utilise le contrat PNG RGBA + manifeste JSON v1.0.0 validé en BETA-US-020 ; le lecteur ne dépend
  pas du logiciel d’auteur. Pixels décodés, ordre des frames, durées et boucles sont identiques après régénération hors
  réseau.
- [x] L’US se termine avec une voie qualifiée et une décision datée ; un succès Atelier rend le démonstrateur B non
  applicable, pas obligatoire. Un échec des deux voies ne clôt pas l’US et n’autorise ni retour à l’avatar alpha ni
  retrait d’animation/preset.

## Checklist de réalisation et vérification

- [x] Timebox Atelier de 4 h ; consigner la preuve et faire décider avant toute poursuite ou bascule. L’absence de
  binaire Windows seule ne prouve pas l’impossibilité d’un environnement d’auteur compatible.
- [x] Après autorisation du repli seulement, consacrer une unité de 4 h maximum à son démonstrateur ; si insuffisant,
  consigner le blocage et faire replanifier par le porteur avant de poursuivre. — Non applicable.
- [x] Tester transparence, animation et rendu pixel art à l’échelle cible.
- [x] Consigner décision, procédure retenue, provenance/droits et résultat Windows ; supprimer les essais temporaires
  inutiles. Le démonstrateur technique ne vaut pas validation artistique des trois presets.

## Résultat du spike — 21/10/2026

**Décision :** Atelier 0.2.0 sous WSL2 est la voie qualifiée ; le plan B par scripts locaux est non applicable (non
activé). Décision technique validée par le porteur le 21/10/2026. Procédure, versions, contrat v1.0.0 approuvé et
contraintes : [chaîne d’auteur des assets avatar](../../../../tools/avatar-assets/README.md).

**Exigence ajoutée par le porteur (21/10/2026) :** la mascotte alpha n’est pas conservée ; une nouvelle mascotte,
meilleure, est attendue. Le démonstrateur utilise donc un concept neuf (chouette à mortier 32×32), sans valeur de
validation artistique : les trois concepts ont été approuvés en BETA-US-020 le 21/10/2026.

| Preuve                         | Résultat                                                                                                                                                                                                                     |
|--------------------------------|------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| Environnement d’auteur         | Pas de binaire Windows Atelier ; release officielle Linux musl v0.2.0 installée dans WSL2 Ubuntu 24.04, empreintes vérifiées, profil shell et agents non modifiés.                                                           |
| Sprite transparent + animation | [Recette](../../../../tools/avatar-assets/atelier/owl-demo.recipe) de 21 appels : 32×32, fond transparent, ombre à alpha 96, 4 frames `idle` (400/200/400/150 ms, boucle) avec rebond et clignement.                         |
| Export                         | Spritesheet PNG RGBA 8 bits + métadonnées, normalisée en [frames PNG RGBA + manifeste](../../../../assets/avatar-spike/owl-demo/manifest.json).                                                                              |
| Régénération hors réseau       | `regenerate-spike.ps1 -Verify` sous `unshare -rn` (loopback seul, DNS en échec) : manifeste et pixels décodés identiques ; 2 exécutions PowerShell 7.6 et 5.1, plus 20 exports consécutifs réussis.                          |
| Affichage WPF Windows          | `Image` WPF en `NearestNeighbor` : 4 096 pixels logiques conformes au compositing attendu, 0 couleur interpolée de 96 à 192 dpi ; fenêtre de bureau transparente, sans focus, ordre 0→1→2→3→0 et durées mesurées ≈ +4 ms.    |
| Exécution sans outil d’auteur  | Copie autonome hors dépôt (lecteur + PNG + manifeste) : aucune commande `atelier` sous Windows, aucun script ni recette, 0 connexion TCP/UDP, 0 processus enfant pendant l’animation.                                        |
| Limites Windows/WSL            | `ATELIER_HOME` sur `/mnt/c` en échec 5/5 (`RENAME_EXCHANGE` non pris en charge) ; scripts LF obligatoires avec `core.autocrlf=true` ; échelle multiple de 4 DIP par pixel logique pour des pixels réguliers à 125/150/175 %. |
| Distribution                   | Atelier (MIT) reste sur le poste d’auteur ; seuls les PNG et manifestes produits seraient livrés.                                                                                                                            |
| Tests automatisés              | 7 tests MSTest (`AvatarAssetsSpikeTests`) : découpe, refus des durées nulles et du `pingpong`, aller-retour PNG, détection d’écarts, validité du preset versionné et rendu WPF ; suite complète 237/237.                     |

Un premier export a échoué une fois sans cause reproduite (plus de 40 replays et exports suivants réussis, home sur
ext4). Le second échec observé venait d’un `--home` vide pendant le diagnostic ; le script impose désormais un home
temporaire explicite.
