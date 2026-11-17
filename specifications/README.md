# Certif Buddy — spécifications

Version 3 — évolution vers un catalogue communautaire en ligne.

## Vision

Certif Buddy est une application Windows de révision qui conserve localement les paquets installés, la progression et
les statistiques personnelles, et ajoute un catalogue en ligne gratuit. Les utilisateurs peuvent parcourir et
télécharger anonymement des paquets JSON v1, créer un compte pour en publier ou les aimer, et les installer localement.
Les paquets, comptes et likes du catalogue sont hébergés dans Azure ; la progression personnelle reste dans SQLite.

## Documents

| Document                                                                      | Contenu                                                                                             |
|-------------------------------------------------------------------------------|-----------------------------------------------------------------------------------------------------|
| [12 — Nouveau format des decks et cartes](12-format-decks-et-cartes.md) | Contrat source YAML validé : pseudo-Markdown, éléments, limites, UID et réimport |
| [13 — Outil de decks](13-outil-decks.md) | Compilation `.bdeck`, décompilation, validation seule et gestion des sorties |
| [14 — Conversion legacy](14-conversion-legacy-decks.md) | Conversion du JSON v1, isolée du contexte nécessaire aux auteurs du nouveau format |
| [15 — Installation et déploiement](15-installation-et-deploiement.md) | US 15 : Inno Setup, CLI et skill, version commune, mises à jour et pipeline Azure DevOps |
| [16 — Édition des cartes](16-edition-des-cartes.md) | US 16 : création et édition simple ou YAML avancé, aperçu et images |
| [Nouvelle version — catalogue et Azure](10-spec-architecture-online-package-shop.md) | Exigences du Shop, contrats, Keycloak, architecture Azure, sécurité, recette et pipeline Azure DevOps |
| [Brouillon droits et confidentialité](11-brouillon-droits-confidentialite-shop.md) | Conditions de dépôt, notice de confidentialité et contrat minimal de preuve — à faire relire et approuver avant ouverture publique |
| [Backlog V3 — Shop et Azure](../tasks/task-list-online-package-shop.md) | 30 US, critères d'acceptation, tâches, priorités et couverture des exigences |
| [Graphe des dépendances V3](../tasks/graph-online-package-shop.md) | Dépendances directes des US, vagues parallélisables et prérequis de lancement |
| [Backlog alpha](../backlog/alpha/README.md)                                   | User Stories du MVP par feature, priorités et état d’avancement                                     |
| [Backlog beta](../backlog/beta/README.md)                                     | 34 nouvelles US séparées de l’alpha, couverture des exigences et graphe de dépendances              |
| [PRD](tasks/prd-certif-buddy.md)                                              | Résultat attendu, parcours, périmètre et critères de réussite                                       |
| [01 — Import et paquets](01-import-paquets.md)                                | Import JSON, aperçu, validation et gestion des paquets                                              |
| [02 — Assistant de révision](02-assistant-revision.md)                        | Fréquence, affichage, réponse, pause et sélection des questions                                     |
| [03 — Statistiques et données locales](03-statistiques-et-donnees-locales.md) | Événements, indicateurs et persistance locale                                                       |
| [04 — Architecture locale](04-architecture-locale.md)                         | Frontières techniques, stockage, confidentialité et distribution                                    |
| [05 — Recette et livraison](05-recette-et-livraison.md)                       | Cas de test et définition de terminé                                                                |
| [06 — Décisions et questions](06-decisions-et-questions.md)                   | Hypothèses, choix proposés et inconnues à résoudre                                                  |
| [07 — Schéma visuel des données](07-schema-des-donnees.md)                    | Diagrammes Mermaid, modèle SQLite, contrat JSON v1 et correspondance                                |
| [08 — Beta UI/UX](08-beta-ui-ux.md)                                           | Accueil, navigation, gestion des paquets/cartes et statistiques graphiques                          |
| [09 — Beta avatar](09-beta-avatar.md)                                         | Visibilité, interactions, personnalisation, animations et assets Atelier ou repli local par scripts |

## Notation

- `[Validated]` : confirmé explicitement par le porteur.
- `[Assumed: verify]` : proposition de cadrage, à confirmer avant d’engager l’implémentation concernée.
- `[Unknown: TBD]` : information inconnue à résoudre par le porteur au jalon indiqué.
- H/M/L : confiance de l’hypothèse, et non mesure statistique.
- Un critère noté 3 est testable de façon binaire ; cette note ne signifie pas que le test a déjà été exécuté.

## Décisions de périmètre confirmées

1. Le partage d’informations, de fichiers, de paquets et de statistiques est définitivement abandonné.
   `[Validated — demande du porteur, 19/10/2026]`
2. L’application sert uniquement à importer des questions-réponses, choisir un paquet, programmer des sollicitations et
   consulter des statistiques personnelles. `[Validated — demande du porteur, 19/10/2026]`
3. Le produit doit fonctionner localement pour le moment ; aucun service distant n’est requis par le nouveau périmètre.
   `[Validated — demande du porteur, 19/10/2026]`
4. La génération de questions par IA, l’extraction de questions depuis des documents libres et les fonctionnalités de
   partage ne font pas partie de la cible.

La cible Windows, l’interface FR/EN, le compagnon WPF, SQLite, le contrat JSON v1, le rythme global (10 minutes par
défaut, réglable de 1 minute à 2 heures), les délais de répétition, le cycle de vie manuel, l’absence de rattrapage et
le tri par échéance la plus ancienne avec identifiant stable comme départage sont confirmés.

La fréquence de présentation et l’intervalle adaptatif restent deux notions distinctes : le rythme global détermine
quand l’assistant peut afficher la prochaine question ; l’autoévaluation détermine quand une carte devient admissible.
La beta ajoute une exception explicite à la cadence globale : l’action volontaire « demander une question » sur l’avatar
la contourne, sans rendre admissible une carte dont l’échéance n’est pas atteinte.

La beta permet aussi de régler « X questions toutes les Y minutes » : X est un entier positif, vaut 1 par défaut et n’a
pas de maximum métier. Les cartes admissibles distinctes sont présentées une à une, au plus X, puis Y minutes sont
comptées après la fin de la série. S’il manque des cartes admissibles, la série est plus courte, sans doublon ni attente
pour atteindre X. Le clic de demande immédiate sur l’avatar reste limité à une seule question. Voir les règles et
exemples de la [spécification 08](08-beta-ui-ux.md).

Les décisions beta confirmées et les points encore ouverts sont consignés
dans [06 — Décisions et questions](06-decisions-et-questions.md) et détaillés dans les
spécifications [08](08-beta-ui-ux.md) et [09](09-beta-avatar.md).

## Portée des décisions historiques

Les spécifications alpha et beta décrivent la version locale antérieure. Toute ancienne décision indiquant l’absence
de comptes, de partage, d’API, d’Azure ou de likes est remplacée pour la nouvelle version par la
[spécification du catalogue en ligne](10-spec-architecture-online-package-shop.md). Les règles de révision locale,
de WPF et de SQLite restent applicables lorsqu’elles ne sont pas contredites par cette nouvelle spécification.
