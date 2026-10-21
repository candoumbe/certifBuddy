# BETA-US-024 — Lire les assets et animations locaux dans WPF

- **Feature :** Assets avatar — Atelier ou repli local
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** BETA-US-019, BETA-US-020
- **Références :** [Avatar beta, AC-5 et AC-6](../../../../specifications/09-beta-avatar.md)

## User Story

En tant qu’utilisateur, je veux un compagnon animé net et transparent sans logiciel additionnel afin de l’utiliser hors ligne.

## Description

Implémenter le lecteur du contrat commun validé ; les exports de démonstration de la voie qualifiée (Atelier ou scripts locaux autorisés) suffisent avant la livraison des trois presets. Aucun succès Atelier supplémentaire n’est requis en cas de repli qualifié.

## Critères d’acceptation

- [ ] Le contrôle lit les séquences, temporisations et boucles du contrat depuis les ressources locales.
- [ ] L’affichage conserve transparence et rendu pixel art à l’échelle retenue.
- [ ] Déchargement, pause et remplacement de séquence libèrent ou arrêtent les animations concernées, sans minuteur résiduel.
- [ ] Une ressource manquante ou invalide produit un diagnostic explicite, pas un succès visuel silencieux.
- [ ] Le même lecteur consomme le contrat sans branche liée à l’outil d’auteur ; aucune installation ni exécution d’Atelier, de scripts de génération ou d’un éditeur, ni ressource distante, n’est requise.

## Checklist de réalisation et vérification

- [ ] Réutiliser le contrôle compagnon existant ou son hôte plutôt que créer un second overlay.
- [ ] Vérifier frames, boucles, changements répétés et arrêt au déchargement.
- [ ] Exécuter une démonstration Windows hors réseau sans outil d’auteur avec les exports de la voie retenue ; vérifier qu’un manifeste invalide ou une frame absente produit le diagnostic prévu.
