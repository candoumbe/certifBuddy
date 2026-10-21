# BETA-US-019 — Qualifier Atelier ou le repli local vers WPF

- **Feature :** Assets avatar — Atelier ou repli local
- **Type :** Spike technique bloquant pour les assets
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** Aucune US beta ; environnement WPF alpha existant.
- **Références :** [Avatar beta, AC-5, AC-6 et FC-1](../../../../specifications/09-beta-avatar.md)

## User Story

En tant qu’équipe de développement, je veux qualifier Atelier en priorité ou une génération locale par scripts autorisée afin de produire les avatars sans dépendre d’un outil inutilisable.

## Description

Deux voies alternatives, pas deux prérequis cumulatifs : A — Atelier ; B — scripts locaux déterministes et sources pixel art versionnées, sans autre éditeur obligatoire. Le choix de repli est accepté en principe ; son activation exige encore le constat d’échec d’Atelier et l’accord explicite du porteur. Aucune voie n’est déjà démontrée.

## Critères d’acceptation

- [ ] L’essai prioritaire Atelier consigne soit un sprite transparent et une animation générés, exportés, régénérés puis affichés dans WPF Windows, soit les preuves du blocage déclenchant la décision du porteur. Un constat d’échec seul ne qualifie pas la chaîne.
- [ ] L’environnement d’auteur réellement utilisé, les versions, commandes et formats sont documentés pour reproduction.
- [ ] Le rendu de la voie retenue fonctionne sans Atelier, scripts ou outil d’auteur sur le poste d’exécution, et sans réseau.
- [ ] Les limites Windows, les éventuelles conditions de distribution et la reproductibilité sont vérifiées, pas supposées.
- [ ] En cas de blocage Atelier (exécution/build, export, reproductibilité ou droits), les essais, versions et preuves sont consignés ; après 4 h sans démonstrateur, le porteur décide de poursuivre Atelier ou d’activer le plan B. Sans accord, la branche assets reste bloquée.
- [ ] Si le plan B est autorisé, des grilles/couches pixel art, palettes et poses versionnées alimentent un générateur local déterministe ; un sprite transparent et une animation sont exportés, régénérés et affichés dans WPF Windows. Le choix d’outillage/versions/commandes est consigné, de préférence avec .NET déjà présent.
- [ ] La voie qualifiée propose le même contrat PNG RGBA + manifeste JSON à BETA-US-020 ; le lecteur ne dépend pas du logiciel d’auteur. Pixels décodés, ordre des frames, durées et boucles sont identiques après régénération hors réseau.
- [ ] L’US se termine avec une voie qualifiée et une décision datée ; un succès Atelier rend le démonstrateur B non applicable, pas obligatoire. Un échec des deux voies ne clôt pas l’US et n’autorise ni retour à l’avatar alpha ni retrait d’animation/preset.

## Checklist de réalisation et vérification

- [ ] Timebox Atelier de 4 h ; consigner la preuve et faire décider avant toute poursuite ou bascule. L’absence de binaire Windows seule ne prouve pas l’impossibilité d’un environnement d’auteur compatible.
- [ ] Après autorisation du repli seulement, consacrer une unité de 4 h maximum à son démonstrateur ; si insuffisant, consigner le blocage et faire replanifier par le porteur avant de poursuivre.
- [ ] Tester transparence, animation et rendu pixel art à l’échelle cible.
- [ ] Consigner décision, procédure retenue, provenance/droits et résultat Windows ; supprimer les essais temporaires inutiles. Le démonstrateur technique ne vaut pas validation artistique des trois presets.
