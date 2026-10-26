# US-002 — Persister les paquets, cartes, réglages et révisions dans SQLite

- **Feature :** Socle local
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** US-001
-
**Références :** [Schéma des données](../../../specifications/07-schema-des-donnees.md), [Architecture locale](../../../specifications/04-architecture-locale.md)

## User Story

En tant qu’utilisateur, je veux que mes paquets, cartes, réglages et révisions soient enregistrés localement afin de les
retrouver après fermeture de l’application.

## Description

Implémenter SQLite à `%LOCALAPPDATA%\CertifBuddy\certif-buddy.db`, les tables et contraintes définies dans le schéma de
données, ainsi que des migrations transactionnelles versionnées. Activer les clés étrangères pour chaque connexion.
L’écriture d’un résultat de révision et de l’état de répétition correspondant doit être atomique. Une erreur d’accès ou
de migration doit être rapportée explicitement, sans état vide présenté comme un succès.

## Critères d’acceptation

- [x] Les tables `packages`, `cards`, `card_tags`, `card_review_state`, `review_events` et `app_settings` respectent les
  champs et contraintes de la spécification 07.
- [x] Le fichier de base est créé à l’emplacement local prévu et aucune connexion réseau n’est nécessaire.
- [x] Chaque connexion active `PRAGMA foreign_keys = ON` ; `PRAGMA user_version` identifie le schéma.
- [x] Les migrations s’exécutent dans une transaction et ne suppriment pas silencieusement de données.
- [x] Une mise à jour de résultat et d’échéance est atomique : elle est entièrement appliquée ou entièrement annulée.
- [x] Une erreur de lecture, d’écriture, de migration ou une base inaccessible est remontée à l’interface comme erreur
  explicite.

## Checklist de réalisation et vérification

- [x] Ajouter le fournisseur SQLite et l’initialisation de la base au chemin local défini.
- [x] Créer le schéma, les index et les clés étrangères du document 07.
- [x] Implémenter le versionnement et les migrations transactionnelles.
- [x] Implémenter les opérations de persistance nécessaires aux autres features sans exposer SQLite à l’interface.
- [x] Tester création, contraintes, cascade de suppression, transaction et migration.
- [x] Tester l’échec d’accès et vérifier qu’aucun succès ou état vide trompeur n’est affiché.
