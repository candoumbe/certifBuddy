# Certif Buddy — spécifications du MVP local

Version 1.3 — décisions de plateforme, stockage, import et cycle de vie intégrées.

## Vision

Certif Buddy est une application personnelle de révision. L’utilisateur importe un fichier de questions-réponses, crée et choisit un paquet, règle la fréquence des sollicitations, répond aux questions présentées par un assistant à l’écran et consulte ses statistiques. Les données restent locales sur son appareil.

Le produit n’est ni un réseau de partage ni un service de génération de questions.

## Documents

| Document | Contenu |
|---|---|
| [Backlog du MVP](../backlog/README.md) | User Stories par feature, priorités et état d’avancement |
| [PRD](tasks/prd-certif-buddy.md) | Résultat attendu, parcours, périmètre et critères de réussite |
| [01 — Import et paquets](01-import-paquets.md) | Import JSON, aperçu, validation et gestion des paquets |
| [02 — Assistant de révision](02-assistant-revision.md) | Fréquence, affichage, réponse, pause et sélection des questions |
| [03 — Statistiques et données locales](03-statistiques-et-donnees-locales.md) | Événements, indicateurs et persistance locale |
| [04 — Architecture locale](04-architecture-locale.md) | Frontières techniques, stockage, confidentialité et distribution |
| [05 — Recette et livraison](05-recette-et-livraison.md) | Cas de test et définition de terminé |
| [06 — Décisions et questions](06-decisions-et-questions.md) | Hypothèses, choix proposés et inconnues à résoudre |
| [07 — Schéma visuel des données](07-schema-des-donnees.md) | Diagrammes Mermaid, modèle SQLite, contrat JSON v1 et correspondance |

## Notation

- `[Validated]` : confirmé explicitement par le porteur.
- `[Assumed: verify]` : proposition de cadrage, à confirmer avant d’engager l’implémentation concernée.
- `[Unknown: TBD]` : information inconnue à résoudre par le porteur au jalon indiqué.
- H/M/L : confiance de l’hypothèse, et non mesure statistique.
- Un critère noté 3 est testable de façon binaire ; cette note ne signifie pas que le test a déjà été exécuté.

## Décisions de périmètre confirmées

1. Le partage d’informations, de fichiers, de paquets et de statistiques est définitivement abandonné. `[Validated — demande du porteur, 19/10/2026]`
2. L’application sert uniquement à importer des questions-réponses, choisir un paquet, programmer des sollicitations et consulter des statistiques personnelles. `[Validated — demande du porteur, 19/10/2026]`
3. Le produit doit fonctionner localement pour le moment ; aucun service distant n’est requis par le nouveau périmètre. `[Validated — demande du porteur, 19/10/2026]`
4. La génération de questions par IA, l’extraction de questions depuis des documents libres et les fonctionnalités de partage ne font pas partie de la cible.

La cible Windows, l’interface FR/EN, le compagnon WPF, SQLite, le contrat JSON v1, le rythme global (10 minutes par défaut, réglable de 1 minute à 2 heures), les délais de répétition, le cycle de vie manuel et l’absence de rattrapage sont confirmés. Le tri par échéance la plus ancienne, avec identifiant stable comme départage, reste une proposition à confirmer.

La fréquence de présentation et l’intervalle adaptatif sont deux notions distinctes : le rythme global détermine quand l’assistant peut afficher la prochaine question ; l’autoévaluation détermine quand une carte devient admissible. Une carte devenue admissible attend le prochain créneau global. À la première activation manuelle, la première carte admissible peut être affichée immédiatement ; au lancement manuel suivant ou après une indisponibilité, aucun créneau manqué n’est rattrapé et un intervalle global complet est attendu.

## Rupture avec les anciennes spécifications

Les anciennes spécifications de partage, de conversion assistée par IA, d’API/Azure, de Clerk, de stockage Blob, de likes, d’audiences et de révocation sont retirées de l’ensemble actif. Elles ne constituent ni des exigences ni des dépendances du MVP. Le dépôt contient les spécifications, mais pas encore de projet applicatif ; la création du socle WPF/.NET fait partie du futur chantier d’implémentation.
