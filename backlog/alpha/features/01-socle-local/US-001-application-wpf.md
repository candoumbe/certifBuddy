# US-001 — Créer et lancer l’application Windows WPF

- **Feature :** Socle local
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** aucune
-
**Références :** [Architecture locale](../../../specifications/04-architecture-locale.md), [PRD](../../../specifications/tasks/prd-certif-buddy.md)

## User Story

En tant qu’utilisateur Windows, je veux lancer Certif Buddy comme application de bureau WPF afin d’utiliser ses
fonctions localement, sans compte ni service distant.

## Description

Créer le socle applicatif C#/.NET WPF du dépôt, avec un démarrage explicite par l’utilisateur et une séparation
permettant de tester la logique métier sans interface ni horloge réelle. Le premier lancement ne doit pas activer
l’assistant automatiquement ni installer de démarrage Windows. La gestion d’instance unique est à inclure : une seconde
ouverture réactive l’instance existante au lieu de créer un second minuteur.

## Critères d’acceptation

- [x] Le projet WPF compile en configuration Debug et Release sur un environnement Windows pris en charge.
- [x] L’application se lance manuellement et présente une fenêtre principale utilisable.
- [x] Le premier lancement n’active pas l’assistant et n’ajoute pas de démarrage automatique Windows.
- [x] Une seconde tentative de lancement réactive l’instance existante et ne démarre pas un deuxième assistant/minuteur.
- [x] Les règles métier peuvent être testées indépendamment des vues WPF et du temps réel.

## Checklist de réalisation et vérification

- [x] Créer le projet WPF C#/.NET et le point d’entrée de l’application.
- [x] Définir une organisation minimale séparant interface, logique métier et accès aux données.
- [x] Ajouter la gestion d’instance unique et le transfert d’activation à l’instance existante.
- [x] Vérifier l’absence de démarrage automatique Windows et d’activation par défaut.
- [x] Construire les configurations Debug et Release sur Windows.
