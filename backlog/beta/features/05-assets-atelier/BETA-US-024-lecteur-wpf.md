# BETA-US-024 — Lire les assets et animations locaux dans WPF

- **Feature :** Assets avatar — Atelier ou repli local
- **Priorité :** 1 — High
- **État :** [x] Terminée — 2026-10-21
- **Dépendances :** BETA-US-019, BETA-US-020
- **Références :** [Avatar beta, AC-5 et AC-6](../../../../specifications/09-beta-avatar.md)

## User Story

En tant qu’utilisateur, je veux un compagnon animé net et transparent sans logiciel additionnel afin de l’utiliser hors
ligne.

## Description

Implémenter le lecteur du contrat commun validé ; les exports de démonstration de la voie qualifiée (Atelier ou scripts
locaux autorisés) suffisent avant la livraison des trois presets. Aucun succès Atelier supplémentaire n’est requis en
cas de repli qualifié.

## Critères d’acceptation

- [x] Le contrôle lit les séquences, temporisations et boucles du contrat depuis les ressources locales.
- [x] L’affichage conserve transparence et rendu pixel art à l’échelle retenue.
- [x] Déchargement, pause et remplacement de séquence libèrent ou arrêtent les animations concernées, sans minuteur
  résiduel.
- [x] Une ressource manquante ou invalide produit un diagnostic explicite, pas un succès visuel silencieux.
- [x] Le même lecteur consomme le contrat sans branche liée à l’outil d’auteur ; aucune installation ni exécution
  d’Atelier, de scripts de génération ou d’un éditeur, ni ressource distante, n’est requise.

## Checklist de réalisation et vérification

- [x] Réutiliser le contrôle compagnon existant ou son hôte plutôt que créer un second overlay.
- [x] Vérifier frames, boucles, changements répétés et arrêt au déchargement.
- [x] Exécuter une démonstration Windows hors réseau sans outil d’auteur avec les exports de la voie retenue ; vérifier
  qu’un manifeste invalide ou une frame absente produit le diagnostic prévu.

## Résultat — 2026-10-21

| Élément                           | Réalisation                                                                                                                                                                                                                                                                                                                                                                                                            |
|-----------------------------------|------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| Contrat                           | [AvatarStoryboard](../../../../CertifBuddy.Core/AvatarStoryboard.cs) (8 IDs, frames, durées, boucles, 32 px à 4 DIP), [AvatarManifestReader](../../../../CertifBuddy.Core/AvatarManifest.cs) (version, preset attendu, dimensions, chemins, durées, empreintes, animations requises) et [AvatarAnimationTimeline](../../../../CertifBuddy.Core/AvatarAnimationTimeline.cs).                                            |
| Chargement local                  | [AvatarPresetLoader](../../../../CertifBuddy.Desktop/AvatarPresetLoader.cs) lit `Assets/Avatars/<preset>/` copié avec l’application : PNG RGBA 8 bits non entrelacé, 32 × 32, empreinte des pixels décodés vérifiée ; frames gelées. Aucune branche liée à l’outil d’auteur (`source` n’est que de la provenance).                                                                                                     |
| Lecture                           | Le contrôle compagnon existant [PixelArtCharacterControl](../../../../CertifBuddy.Desktop/PixelArtCharacterControl.xaml.cs) est réutilisé dans le même overlay, à 128 × 128 DIP en `NearestNeighbor`. Un seul `DispatcherTimer` planifié sur une horloge monotone jusqu’à la frame suivante ; boucle ou fin unique puis retour à `idle` (`disappear` garde sa dernière frame).                                         |
| Arrêt des minuteurs               | Aucun minuteur pendant pause, masquage, déchargement, après une séquence terminée ou sans preset ; un remplacement de séquence ou de preset repart de la première frame.                                                                                                                                                                                                                                               |
| Diagnostic                        | Manifeste absent/invalide, frame absente, non RGBA, mauvaise taille ou altérée : `AvatarAssetException` explicite, aucun sprite affiché, message d’erreur à l’ouverture (`AvatarLoadFailure`) et texte d’aide d’accessibilité. Les révisions restent disponibles.                                                                                                                                                      |
| Raccord                           | `MainWindow` charge `preset-owl` (premier preset approuvé) jusqu’à la sélection persistée de BETA-US-028 ; les états alpha sont projetés vers `idle`/`request`/`think`/`celebrate`. Priorités, `move`, `appear`/`disappear` et `sleep` en contexte réel relèvent de BETA-US-029.                                                                                                                                       |
| Démonstration Windows hors réseau | Hôte autonome hors dépôt (DLL + `Assets/Avatars` seulement, sans Atelier, WSL, script ni recette) : 8 séquences jouées pour les 3 presets, 0 connexion TCP/UDP, 0 processus enfant ; `request` 680 ms mesurés pour 680 ms attendus ; minuteurs arrêtés à la fermeture. Frame supprimée et manifeste tronqué : diagnostics « Frame absente ou illisible : preset-fox/celebrate/02.png » et « Manifeste JSON invalide ». |
| Tests                             | `AvatarContractTests` (contrat, chronologie, manifestes invalides) et `AvatarPresetPlaybackTests` (presets installés, diagnostics, boucle, fin, pause/reprise, remplacement, masquage/déchargement, changement de preset).                                                                                                                                                                                             |
