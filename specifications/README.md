# Certif Buddy — spécifications du POC

Version 0.2 — révision du cadrage initial du 15/10/2026.

**Projet développé seul par le porteur.** Pas de lead, de QA, d'architecte ni de circuit d'approbation externe à désigner. Les tests décrivent des comportements à vérifier par le développeur, pas une organisation à mettre en place.

## Documents

| Document | Contenu |
|---|---|
| [Cadrage produit](tasks/prd-certif-buddy.md) | Besoin, parcours, périmètre POC et exclusions |
| [01 — Partage](01-partage-certifications.md) | Fichiers, outils, retex, audiences et likes |
| [02 — Conversion](02-conversion-flashcards.md) | Formats, propositions IA, relecture et JSON natif |
| [03 — Révisions](03-revisions-assistant-windows.md) | Assistant Windows, planification et progression privée |
| [04 — Architecture](04-architecture-donnees-api-azure.md) | Proposition technique .NET/Azure, données et API |
| [05 — Recette](05-recette-et-livraison.md) | Vérifications et ordre de réalisation du POC |
| [06 — Décisions](06-decisions-et-questions.md) | Décisions confirmées, propositions et inconnues restantes |

## Conventions

- `[Validated]` : décision confirmée par le porteur dans la conversation.
- `[Assumed: verify]` : proposition explicite, à ajuster par le porteur pendant l'implémentation ; pas de comité ni de validation externe.
- `[Unknown: TBD]` : information manquante, avec responsable et moment où elle devient nécessaire.
- H/M/L : confiance forte/moyenne/faible d'une hypothèse, pas probabilité mesurée.
- Score 3 : critère vérifiable par un résultat binaire ; **ne signifie pas que le test a été exécuté**.
- Le terme « validation des cartes » désigne une action de l'utilisateur sur son paquet, pas une approbation organisationnelle.

## Décisions confirmées

1. Backend .NET et infrastructure Azure ; React souhaité pour le portail.
2. POC solo, jusqu'à 100 utilisateurs, avec portail et assistant Windows.
3. Partage de fichiers de questions, outils et retex par certification.
4. Likes sur les fichiers et outils, avec tri par popularité.
5. Partage pouvant être limité à des personnes désignées.
6. Portail et assistant en FR/EN ; contenu dans sa langue d'origine, sans traduction automatique.
7. Interdictions de contenu affichées ; **pas de scan antivirus dans le POC**.
8. Conversion PDF/Word textuels et CSV/Excel avec aperçu/correction ; IA Azure autorisée pour proposer des cartes, confirmation utilisateur avant révision.
9. Cartes internes et import/export **JSON versionné** ; aucune compatibilité Anki requise au POC.
10. Entreprise unique et authentification Clerk, avec accès sur invitation.
11. Progression personnelle privée, sans tableau ni API manager/RH.
12. Retirer un partage coupe les nouveaux accès à la source, mais laisse utilisables les paquets personnels déjà créés ; les copies téléchargées/exportées ne peuvent pas être rappelées.

## Proposition technique et limites

Portail React/TypeScript, API ASP.NET Core modulaire et assistant .NET/WPF. Pour limiter l'exploitation, l'API et un traitement de conversion en arrière-plan peuvent commencer dans la même application Azure App Service, avec jobs persistés en SQL et fichiers dans Blob Storage. Un worker séparé reste une évolution si les mesures de charge ou d'isolation le justifient.

Le format JSON est propre à Certif Buddy, pas un standard universel de flashcards. Il conserve les types de cartes, choix QCM, langues et provenance. CSV reste un format d'entrée simple ; un connecteur Anki pourra être ajouté si un usage concret apparaît.

Le POC n'est pas une mise en production homologuée. L'absence d'antivirus est un risque accepté pour cette portée, pas une garantie d'innocuité. Authentification, autorisations, limites de fichiers et absence d'exécution des contenus restent nécessaires.

## État de la livraison

La version 0.1.0 contient un catalogue de démonstration exécutable localement
(portail React et API ASP.NET Core). Les tests du catalogue API, la compilation
du portail et son lint ont été exécutés avec succès pour ce jalon.

L'authentification Clerk est intégrée au portail et à l'API, mais l'instance
Clerk doit encore être configurée dans son tableau de bord pour valider une
connexion réelle. Le partage réel, la persistance Azure et l'assistant Windows
ne sont pas encore implémentés ou provisionnés. Les détails proposés et les
dépendances à vérifier restent isolés dans le registre. Aucun blocage
administratif préalable au développement n'est imposé.
