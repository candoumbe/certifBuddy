# BETA-US-011 — Créer une carte directement dans un paquet

- **Feature :** Paquets et cartes
- **Priorité :** 2 — Medium
- **État :** [x] Terminé
- **Dépendances :** BETA-US-010
- **Références :** [UI/UX beta, AC-5](../../../../specifications/08-beta-ui-ux.md), [Contrat des cartes](../../../../specifications/01-import-paquets.md)

## User Story

En tant qu’utilisateur, je veux ajouter une question sans réimporter un fichier afin de compléter un paquet existant.

## Description

Créer le formulaire et la validation partagés avec l’édition : question/réponse obligatoires, explication/langue/tags facultatifs, contraintes identiques au contrat de cartes existant.

## Critères d’acceptation

- [x] Une carte valide reçoit un identifiant stable et apparaît dans le paquet choisi après confirmation.
- [x] Les champs obligatoires et facultatifs respectent la validation du modèle alpha.
- [x] La carte nouvelle commence au niveau initial et est immédiatement admissible.
- [x] Annuler ne crée rien ; un échec d’écriture est affiché sans carte fantôme.
- [x] La carte et tous ses champs sont identiques après redémarrage.

## Checklist de réalisation et vérification

- [x] Ajouter la création transactionnelle et le formulaire réutilisable par l’édition.
- [x] Tester champs manquants, facultatifs, annulation, stockage et redémarrage.
- [x] Vérifier son admissibilité avec le moteur existant.
