---
title: "Certif Buddy — catalogue de paquets en ligne et livraison Azure"
version: "1.0"
date_created: "2026-10-30"
last_updated: "2026-11-02"
tags: [architecture, application, catalogue, azure, security, pipeline]
---

# Introduction

Cette spécification définit l’évolution de Certif Buddy vers un catalogue en ligne gratuit intégré à l’application de
bureau Windows. Elle couvre la consultation et l’installation de paquets, leur publication par les utilisateurs, les
likes, l’authentification, les services Azure et la livraison par Azure DevOps. Les fonctions locales existantes et
SQLite restent disponibles et ne sont pas remplacées par une synchronisation cloud.

Les décisions explicitement données par le porteur sont marquées **Confirmé**. Les choix d’architecture et objectifs
de service proposés sont marqués **Recommandation** ; ils constituent la base de cette spécification et doivent être
revus avant le provisionnement effectif des ressources.

## 1. Purpose & Scope

### 1.1 Objectif

Permettre à des utilisateurs de découvrir et télécharger anonymement des paquets de révision publiés par la communauté,
de les installer dans leur application locale, et de créer un compte afin de publier des paquets ou d’aimer ceux des
autres. Le service distant conserve uniquement les données nécessaires au catalogue, aux comptes et à la modération.
Les cartes installées, la progression de révision et les statistiques individuelles restent locales.

### 1.2 Périmètre inclus

- Un nouvel onglet « Shop » dans le client WPF existant ; aucun site web public indépendant n’est prévu en v1.
- Un catalogue gratuit, consultable et téléchargeable sans compte.
- La publication de paquets JSON Certif Buddy conformes au schéma v1 existant, après validation automatique.
- L’installation directe depuis le catalogue dans SQLite, sous forme d’un nouveau paquet local.
- Les likes, les signalements, le retrait volontaire par l’auteur et le retrait administratif après publication.
- L’inscription publique par email vérifié, l’authentification Keycloak et la réinitialisation de mot de passe par email.
- Un backend, une base relationnelle, un stockage de fichiers et des environnements Azure dev et prod.
- Une pipeline Azure DevOps lancée manuellement, avec déploiement dev après validation et approbation avant prod.
- Le maintien de la distribution ClickOnce du client Windows.

### 1.3 Hors périmètre

- Paiement, achat, abonnement, commission, remboursement ou reversement.
- Site web distinct pour les acheteurs, application mobile, commentaires, évaluations par étoiles, messages privés
  ou suivi des mises à jour de paquets.
- Synchronisation cloud des paquets personnels, de la progression, des réponses ou des statistiques de révision.
- Modification à distance des copies déjà installées, révocation de copies locales, exécution de contenu fourni par un
  paquet ou génération de questions par IA.
- Approbation humaine avant publication. La modération prévue est post-publication.

### 1.4 Continuité documentaire

Les spécifications précédentes décrivent la version locale antérieure. En cas de contradiction sur le catalogue, les
comptes ou Azure, cette spécification est la référence pour la nouvelle version. Les règles locales de révision et
SQLite restent applicables lorsqu’elles ne sont pas contredites ici.

## 2. Definitions

| Terme | Définition |
|---|---|
| Paquet | Document JSON Certif Buddy v1 contenant un titre et des cartes de révision. |
| Entrée de catalogue | Enregistrement distant, identifié par un identifiant propre, qui référence un paquet stocké et ses métadonnées publiques. |
| Copie locale | Paquet installé dans la base SQLite de l’utilisateur. Elle est indépendante de l’entrée de catalogue après téléchargement. |
| Like | Marque « J’aime » d’un utilisateur authentifié sur une entrée de catalogue, au plus une fois par utilisateur et par entrée. |
| OIDC | OpenID Connect, protocole d’authentification basé sur OAuth 2.0. |
| PKCE | Proof Key for Code Exchange, mécanisme de protection du flux de code d’autorisation pour les clients publics. |
| SAS de délégation utilisateur | Signature d’accès temporaire à un objet Azure Storage, signée au moyen d’identifiants Microsoft Entra plutôt que d’une clé de compte. |
| RPO / RTO | Objectif de perte maximale de données / objectif de délai de rétablissement après incident. |
| Mio | Mébioctet, soit 1 048 576 octets. |

## 3. Requirements, Constraints & Guidelines

### 3.1 Fonctionnalités

- **REQ-001 (Confirmé)** : Le client Windows ajoute un onglet « Shop » sans supprimer les fonctions locales existantes.
- **REQ-002 (Confirmé)** : Une personne non connectée peut parcourir le catalogue, consulter les détails et télécharger un paquet publié.
- **REQ-003 (Confirmé)** : Une authentification est requise pour publier, aimer, signaler, retirer ses propres paquets et accéder aux outils de modération.
- **REQ-004 (Confirmé)** : Les fonctions locales déjà disponibles restent utilisables sans compte et sans connexion réseau. Les actions en ligne affichent une erreur explicite en cas d’indisponibilité ; elles ne bloquent pas l’application locale.
- **REQ-005 (Confirmé)** : Le Shop est gratuit. Aucun paiement ni traitement financier n’est implémenté.
- **REQ-006 (Confirmé)** : Les paquets publiés sont des fichiers JSON valides et conformes exclusivement au schéma Certif Buddy v1. Le service et le client réutilisent les règles du contrat existant : [schéma JSON v1](../specifications/schemas/certif-buddy-package-v1.schema.json).
- **REQ-007 (Confirmé)** : La taille maximale d’un fichier JSON téléversé est de **50 Mio**. Les limites du schéma v1 s’appliquent en plus, notamment 5 000 cartes maximum et 4 Mio décodés par image.
- **REQ-008 (Confirmé)** : Après téléversement, le service valide automatiquement la taille, la structure JSON, le schéma v1 et les contraintes de carte et d’image avant de rendre l’entrée visible. Une validation échouée ne publie jamais le paquet et fournit des erreurs compréhensibles.
- **REQ-009 (Confirmé)** : Une publication validée est ajoutée au catalogue sans approbation humaine préalable. Un paquet publié est immuable ; une nouvelle version de contenu est une nouvelle entrée de catalogue.
- **REQ-010 (Confirmé)** : L’auteur peut retirer une entrée publiée du catalogue. Le retrait désactive la consultation et le téléchargement distants, mais ne supprime pas les copies locales déjà téléchargées.
- **REQ-011 (Confirmé)** : Un like est unique par compte et entrée de catalogue. L’utilisateur peut aimer puis retirer son like. Le compteur public reflète les likes persistés côté serveur.
- **REQ-012 (Confirmé)** : L’installation depuis le Shop télécharge et installe le paquet directement dans le stockage local. Elle crée une nouvelle copie locale sans remplacer un paquet existant, modifier la progression locale ni activer une synchronisation.
- **REQ-013 (Recommandation)** : Le catalogue v1 permet une recherche par titre, description et tags, un filtre par langue, un tri par date de publication ou popularité, et une pagination.
- **REQ-014 (Confirmé)** : Les métadonnées du catalogue sont distinctes du JSON v1 afin de ne pas rompre le format d’import. Le titre vient du JSON ; l’auteur peut fournir une description facultative, des tags de catalogue et une langue. Le nom public de l’auteur est un pseudonyme.
- **REQ-015 (Confirmé)** : Un utilisateur connecté peut signaler une entrée. Les rôles modérateur et administrateur peuvent examiner les signalements et retirer une entrée après publication. Cette fonction ne constitue pas une pré-modération.
- **REQ-016 (Recommandation)** : Les actions de modération sont horodatées et conservées dans un journal d’audit accessible aux administrateurs. Le journal ne contient ni le JSON complet ni les jetons d’accès.

### 3.2 Comptes, authentification et autorisation

- **SEC-001 (Confirmé)** : Keycloak est hébergé et exploité par le projet dans Azure. Il gère l’inscription publique par email vérifié, la connexion et la réinitialisation de mot de passe par email.
- **SEC-002 (Recommandation)** : Le client WPF utilise le navigateur système et le flux OIDC de code d’autorisation avec PKCE. Le client de bureau est un client public : aucun secret client n’est incorporé dans l’application.
- **SEC-003 (Recommandation)** : Le backend valide signature, issuer, audience, expiration et scopes/claims attendus de chaque jeton reçu pour une opération protégée. L’autorisation métier est contrôlée par le backend ; masquer un bouton dans WPF n’est jamais une mesure d’autorisation.
- **SEC-004 (Confirmé)** : Les rôles applicatifs sont conservés dans la base du catalogue, rattachés au sujet stable (`sub`) du compte Keycloak. Les rôles sont `user`, `moderator` et `administrator`.
- **SEC-005 (Confirmé)** : Le premier administrateur est créé par une procédure de bootstrap manuelle et sécurisée. L’inscription du premier utilisateur ne confère jamais automatiquement le rôle administrateur.
- **SEC-006 (Recommandation)** : Les jetons et données de session persistés par WPF sont protégés par un mécanisme de stockage sécurisé Windows. La déconnexion supprime les jetons locaux ; les jetons, secrets et URL SAS ne sont jamais écrits dans les journaux.
- **SEC-007 (Confirmé)** : La suppression de compte supprime le compte Keycloak et les données applicatives associées, notamment les likes, les rôles, les entrées de catalogue publiées par le compte et leurs fichiers distants. Les copies locales déjà téléchargées chez d’autres personnes ne peuvent pas être supprimées à distance.
- **SEC-008 (Confirmé — cadrage V3-US-002, 02/11/2026)** : La purge des données actives commence après confirmation de la suppression. Les sauvegardes chiffrées conservent les données pendant **7 jours maximum**. Une restauration réapplique les suppressions enregistrées avant remise en service ; les marqueurs pseudonymisés sont supprimés après expiration de toutes les sauvegardes susceptibles de contenir les données, au plus tard dans cette fenêtre. Cette limite figure dans la notice de confidentialité.
- **SEC-009 (Recommandation)** : La connexion Keycloak n’est exposée qu’aux endpoints nécessaires aux parcours utilisateurs. Les interfaces d’administration Keycloak et Azure sont protégées et limitées aux opérateurs autorisés.

### 3.3 Droits et confiance du contenu

- **SEC-010 (Confirmé)** : Avant publication, l’auteur accepte les conditions de dépôt. Il conserve ses droits d’auteur et accorde à Certif Buddy une autorisation non exclusive d’héberger et de distribuer gratuitement le paquet. Les téléchargeurs reçoivent le droit de l’utiliser pour leur révision personnelle ; aucune réutilisation commerciale n’est accordée par défaut.
- **SEC-011 (Recommandation)** : Les conditions indiquent que les auteurs sont responsables des droits sur le contenu déposé et que les signalements peuvent entraîner un retrait. Elles sont versionnées et leur acceptation est enregistrée.
- **SEC-012 (Recommandation)** : Le JSON et ses textes sont des données non fiables : ils ne sont jamais exécutés, interprétés comme XAML/HTML ou injectés dans une requête. Les images sont validées avec les contrôles du domaine existant avant affichage.
- **SEC-013 (Recommandation)** : Les conteneurs Blob sont privés, sans accès anonyme au conteneur ni énumération publique. L’API utilise une identité managée et un accès limité par rôle ; elle émet uniquement des SAS de délégation utilisateur à durée courte, limitées à un seul objet et à l’opération nécessaire.
- **SEC-014 (Recommandation)** : Les erreurs d’API ne renvoient ni stack trace, ni secrets, ni contenu de paquet. Les journaux d’exploitation excluent email, contenu de cartes, jetons, SAS et secrets.
- **SEC-015 (Recommandation)** : Le service limite les tentatives de connexion, les dépôts répétitifs et les signalements abusifs ; ces limites sont configurables par environnement et ne changent pas les règles métier des paquets.

### 3.4 Architecture et contraintes Azure

- **CON-001 (Confirmé)** : Le client reste une application WPF Windows et conserve SQLite pour les données personnelles locales.
- **CON-002 (Confirmé)** : Le stockage distant et les services applicatifs sont hébergés dans Azure ; l’abonnement et l’accès Azure CLI sont disponibles.
- **CON-003 (Confirmé)** : La région principale est **West Europe**. Toute ressource non disponible dans cette région doit être signalée avant déploiement ; aucune réplication hors région n’est activée sans décision explicite.
- **GUD-001 (Recommandation)** : Utiliser un backend HTTP .NET unique, modulaire et versionné, plutôt que des microservices, pour le catalogue, les uploads, les likes et la modération.
- **GUD-002 (Recommandation)** : Héberger séparément l’API et Keycloak dans Azure Container Apps ; utiliser Azure Database for PostgreSQL Flexible Server avec des bases et identifiants distincts pour le catalogue et Keycloak ; stocker les paquets dans Azure Blob Storage privé.
- **GUD-003 (Recommandation)** : Ne pas choisir Cosmos DB pour la première version. Les relations compte-paquet-like, l’unicité et les transactions sont mieux adaptées à une base relationnelle. Les fichiers JSON volumineux sont stockés dans Blob Storage plutôt que dans les lignes de base de données. Le choix peut être réévalué si les volumes et profils d’accès changent.
- **GUD-004 (Recommandation)** : Déployer les ressources Azure avec Bicep dans `infra/`, paramétré séparément pour `dev` et `prod`. Garder les ressources et données des environnements isolées.
- **GUD-005 (Recommandation)** : Utiliser Azure Container Registry pour les images de l’API et de Keycloak, Azure Key Vault pour les secrets nécessaires et Azure Monitor/Application Insights pour l’observabilité du service distant.
- **GUD-006 (Recommandation)** : L’API accède aux ressources Azure avec une identité managée. Azure DevOps utilise une connexion de service à portée minimale avec fédération d’identité de charge de travail, et non un secret de principal de service de longue durée.
- **GUD-007 (Recommandation)** : Utiliser un fournisseur de courrier transactionnel compatible avec le SMTP configuré dans Keycloak, avec domaine expéditeur vérifié. Le fournisseur et les secrets sont configurés avant l’ouverture des inscriptions publiques ; ils ne sont pas codés dans le dépôt.
- **CON-004 (Confirmé)** : Il n’y a que deux environnements initiaux, `dev` et `prod`. Aucun environnement `staging` n’est requis.

### 3.5 Pipeline et livraison

- **PIPE-001 (Confirmé)** : Le lancement de la pipeline est manuel uniquement ; aucun déclencheur de branche ou de pull request n’est activé pour le moment.
- **PIPE-002 (Confirmé)** : Un lancement manuel exécute la validation, la compilation, les tests et les contrôles qualité/sécurité ; il déploie ensuite en dev si ces étapes réussissent.
- **PIPE-003 (Confirmé)** : Le déploiement en prod est protégé par une approbation manuelle d’environnement Azure DevOps. Cette approbation est configurée sur la ressource d’environnement, indépendamment du YAML.
- **PIPE-004 (Confirmé)** : La distribution ClickOnce actuelle est maintenue. La publication/déploiement ClickOnce en prod intervient après l’approbation de prod et conserve le mécanisme de signature existant.
- **PIPE-005 (Recommandation)** : La pipeline construit les artefacts une fois et promeut les mêmes images et binaires entre dev et prod. Elle n’effectue pas une reconstruction différente après approbation.
- **PIPE-006 (Recommandation)** : Avant déploiement, vérifier les formats, exécuter les tests, les analyseurs de dépendances/sécurité, le lint Bicep et un `what-if`. Appliquer les migrations de base compatibles avec la version antérieure avant de basculer le trafic.
- **PIPE-007 (Recommandation)** : Le déploiement prod est séquentiel et verrouillé pour empêcher deux releases concurrentes. Le rollback applicatif réactive la révision précédente ; une migration destructive n’est jamais annulée automatiquement.
- **PIPE-008 (Recommandation)** : La clé/certificat ClickOnce reste dans Azure Secure Files et son mot de passe dans une variable secrète. Aucun secret de pipeline, fichier PFX ou secret Keycloak n’est commité.

### 3.6 Objectifs initiaux de service à valider

Ces valeurs sont des objectifs de dimensionnement pour le lancement, et non des engagements contractuels d’un fournisseur Azure.

| Indicateur | Valeur initiale proposée |
|---|---|
| Comptes inscrits | Jusqu’à 1 000 |
| Utilisateurs simultanés | Jusqu’à 100 |
| Latence p95 des requêtes de liste/détail, hors transfert du fichier | ≤ 2 secondes |
| Disponibilité mensuelle des fonctions en ligne | 99,5 % |
| RPO initial | ≤ 24 heures |
| RTO initial | ≤ 24 heures |
| Page de catalogue | 20 entrées par défaut, 50 au maximum |
| Upload JSON | 50 Mio au maximum |

### 3.7 Décisions V3-US-001 et estimation préliminaire

Décisions approuvées par le porteur le **2 novembre 2026** :

| Sujet | Décision |
|---|---|
| Base relationnelle | Azure Database for PostgreSQL Flexible Server ; bases et identifiants distincts pour le catalogue et Keycloak. |
| Hébergement | API .NET modulaire et Keycloak dans des applications Azure Container Apps distinctes ; Blob privé ; déploiement Bicep ; ACR, Key Vault, identité managée et fédération OIDC Azure DevOps. |
| Environnements | `dev` et `prod` isolés dans West Europe ; pas d’environnement `staging` ni de réplication hors région. |
| Objectifs | Les valeurs du §3.6 sont acceptées comme objectifs de dimensionnement, pas comme garanties contractuelles Azure. |
| Contrats | Description catalogue ≤ 2 000 caractères, 10 tags de 40 caractères au plus, description de signalement ≤ 1 000 caractères et un signalement ouvert par compte/paquet. Une seconde finalisation du même contenu est idempotente ; un contenu différent est refusé avec `409`. |
| Retrait et SAS | Le retrait interdit immédiatement toute nouvelle émission ; une SAS de lecture déjà émise peut rester utilisable au plus 5 minutes. Durée retenue : 5 minutes en lecture et 30 minutes en écriture. |
| Anti-abus | Plafonds initiaux de 5 dépôts et 10 signalements par compte et par jour ; les limites de débit API seront réglées après mesure. |
| Suppression de compte | Les exigences confirmées SEC-007 et AC-012 s’appliquent : purge des données actives liées au compte, avec copies locales tierces non supprimables à distance et sauvegardes soumises à la rétention annoncée. |
| Administration | Accès Azure avec Entra MFA/PIM ; consoles d’administration non publiques. Le réseau opérateur autorisé reste à préciser. |
| Budget et capacité de lancement | Variante budget réduit préférée et approuvée pour un petit lancement à faible trafic, avec acceptation des limites de capacité et de disponibilité décrites ci-dessous. La cible de travail est de 90,15 €/mois, non garantie et non plafonnée ; une hausse de trafic peut la dépasser. La capacité de 100 utilisateurs simultanés et les objectifs de disponibilité/latence ne sont pas démontrés par ce dimensionnement. |

Le préfixe logique `certifbuddy-library` est approuvé pour le nommage des ressources. Le domaine public n’est pas encore acquis ; le modèle d’URI OIDC proposé est accepté comme convention, mais les URI exactes et le domaine expéditeur ne peuvent être arrêtés avant l’acquisition et la configuration du domaine. Le fournisseur email et le réseau opérateur restent à définir. Les quotas/SKU réellement disponibles doivent encore être confirmés : l’API de quotas interrogée a retourné des informations partielles et ne démontre ni la disponibilité PostgreSQL B1MS ni la capacité de production. Azure Communication Services Email reste un candidat non sélectionné ; sa résidence/configuration effective doit être vérifiée pour le fournisseur finalement retenu.

#### Variante budget réduit : objectif inférieur à 100 €/mois (EUR, tarifs Retail vérifiés le 2 novembre 2026)

Cette variante remplace le dimensionnement General Purpose précédent ; elle vise un petit lancement à faible trafic, pas une capacité de production démontrée pour 100 utilisateurs simultanés. Hypothèses : West Europe, 730 h/mois, serveurs distincts `dev`/`prod`, PostgreSQL Flexible Server Burstable B1MS sur les deux environnements, 32 GB de stockage par serveur, 60 GB de Blob Hot LRS (50 prod + 10 dev), un registre ACR Basic, et quatre applications Container Apps toujours présentes à leur plus petite taille proposée (API : 0,25 vCPU/0,5 GiB par environnement ; Keycloak : 0,5 vCPU/1 GiB par environnement). Les répliques sont facturées au tarif idle seulement lorsqu’elles satisfont les conditions Azure d’inactivité ; les franchises Container Apps sont déduites une fois pour la souscription.

| Poste | Hypothèse et tarif unitaire observé | Estimation mensuelle |
|---|---|---:|
| PostgreSQL — calcul | 2 × B1MS × 730 h × 0,017864 €/h | 26,08 € |
| PostgreSQL — stockage | 2 × 32 GB × 0,122896 €/GB-mois | 7,87 € |
| Container Apps — 4 répliques minimales | 1,5 vCPU et 3 GiB ; idle 0,000004 €/unité-s ; moins franchises 180 000 vCPU-s et 360 000 GiB-s | 45,14 € |
| Blob Storage | Hot LRS, 60 GB × 0,017595 €/GB-mois | 1,06 € |
| ACR Basic | API Azure Retail Prices : 0,149558 €/jour en West Europe, compteur marqué non-principal ; non compté comme coût confirmé | Non confirmé (≈ 4,55 € à provisionner dans la marge si applicable) |
| **Sous-total indicatif des postes chiffrés** | Hors ACR non confirmé, emails, réseau/domaine, transactions, taxes et dépassements | **80,15 €** |
| Marge de pilotage pour postes variables | Doit aussi couvrir ACR, Key Vault, logs et transactions ; à vérifier avec l’usage réel | **≤ 10,00 €** |
| **Cible mensuelle de travail** | Budget Azure à surveiller, non garanti | **≤ 90,15 €** |

Le calcul Container Apps est le scénario « répliques inactives » : CPU idle et trafic bas. Au tarif actif continu, ces mêmes répliques coûteraient environ **146,72 €/mois** de calcul/mémoire après franchises, soit à lui seul plus que la cible. Le scale-to-zero réduirait davantage la facture, mais introduirait du démarrage à froid et une disponibilité moins prévisible. Le trafic sortant, les opérations Blob/ACR/Key Vault, les envois email, les journaux au-delà des franchises, les domaines/DNS, le réseau privé éventuel, les taxes et les sauvegardes dépassant l’allocation incluse sont variables. Les tarifs Retail sont des prix publics, avant crédits ou remises de souscription.

**Limites de service.** B1MS est une capacité Burstable 1 vCore/2 GiB, destinée surtout au développement/test et déconseillée par Microsoft pour une charge de production continuellement élevée. Cette variante utilise des serveurs sans haute disponibilité et une réplique minimale unique par application ; elle ne permet donc pas de promettre la disponibilité 99,5 %, le p95 ≤ 2 s ou les 100 utilisateurs simultanés du §3.6. Pour conserver une dépense proche de la cible, le scale-out doit être strictement contrôlé ; la limite de répliques et les alertes de budget ne constituent pas un plafond de facturation Azure. Le porteur a approuvé le compromis pour un petit lancement à faible trafic le **2 novembre 2026** ; cela ne constitue pas une garantie de coût ni une validation des objectifs de capacité du §3.6.

Sources tarifaires : [API Retail Prices — calcul B1MS](https://prices.azure.com/api/retail/prices?api-version=2023-01-01-preview&currencyCode=EUR&%24filter=armRegionName%20eq%20%27westeurope%27%20and%20serviceName%20eq%20%27Azure%20Database%20for%20PostgreSQL%27%20and%20contains%28meterName%2C%20%27B1MS%27%29), [API Retail Prices — stockage PostgreSQL](https://prices.azure.com/api/retail/prices?api-version=2023-01-01-preview&currencyCode=EUR&%24filter=armRegionName%20eq%20%27westeurope%27%20and%20serviceName%20eq%20%27Azure%20Database%20for%20PostgreSQL%27%20and%20contains%28meterName%2C%20%27Storage%20Data%20Stored%27%29), [facturation Container Apps](https://learn.microsoft.com/azure/container-apps/billing), [B1MS et tier Burstable](https://learn.microsoft.com/azure/postgresql/compute-storage/concepts-compute), [API Retail Prices — Blob Storage](https://prices.azure.com/api/retail/prices?api-version=2023-01-01-preview&currencyCode=EUR&%24filter=armRegionName%20eq%20%27westeurope%27%20and%20serviceName%20eq%20%27Storage%27%20and%20contains%28meterName%2C%20%27Hot%20LRS%20Data%20Stored%27%29) et [résidence des données ACS/EUDB](https://learn.microsoft.com/azure/communication-services/concepts/european-union-data-boundary).

## 4. Interfaces & Data Contracts

### 4.1 Composants

```text
Client WPF (.NET, SQLite local)
  ├─ OIDC via navigateur système ───────────────> Keycloak
  └─ HTTPS REST API ────────────────────────────> API Catalogue
                                                    ├─ PostgreSQL : comptes applicatifs,
                                                    │  rôles, métadonnées, likes, signalements
                                                    ├─ Blob privé : staging et paquets publiés
                                                    └─ fournisseur de courrier transactionnel

Azure DevOps (lancement manuel)
  ├─ build, tests, analyses, artefacts signés
  ├─ Bicep + déploiement dev
  └─ approbation d’environnement + déploiement prod / ClickOnce
```

### 4.2 Flux de publication

1. L’utilisateur s’inscrit dans Keycloak et vérifie son email.
2. WPF obtient un jeton d’accès par navigateur système et PKCE ; il transmet le jeton à l’API sur HTTPS.
3. WPF demande une session d’upload avec les métadonnées de catalogue. L’API crée un identifiant opaque et retourne un
   SAS d’écriture limité à un objet dans le conteneur privé `staging`.
4. WPF téléverse un seul fichier JSON d’au plus 50 Mio.
5. WPF confirme la fin de l’upload. L’API vérifie l’appartenance de la session, relit le blob, valide le JSON v1 et
   toutes les limites, puis publie le blob et l’entrée de catalogue.
6. La publication réussie retourne l’identifiant et l’état `published`. En cas d’échec, aucune entrée publique n’est
   créée ; le client reçoit les erreurs de validation et le blob temporaire est supprimé ou nettoyé par une tâche de
   rétention.

### 4.3 API HTTP minimale

Toutes les routes sont versionnées sous `/api/v1`, transportées en HTTPS et utilisent des réponses JSON. Les noms
ci-dessous constituent le contrat fonctionnel de référence ; les noms exacts des DTO peuvent évoluer sans modifier
les règles métier.

| Opération | Authentification | Résultat |
|---|---|---|
| `GET /packages?query=&tag=&language=&sort=recent|popular&cursor=&limit=` | Anonyme | Page de résumés publics. Défaut : 20 entrées ; maximum : 50. |
| `GET /packages/{packageId}` | Anonyme | Détail public sans contenu intégral du JSON. |
| `GET /packages/{packageId}/download` | Anonyme | URL de lecture temporaire et strictement limitée à l’objet publié. |
| `POST /uploads` | `user` | Crée une session d’upload pour description, tags et langue ; retourne `uploadId`, URL SAS d’écriture et expiration. |
| `POST /uploads/{uploadId}/complete` | `user`, propriétaire de la session | Valide et publie le JSON ; retourne `201` en cas de publication, `422` en cas d’erreurs de validation. |
| `PUT /packages/{packageId}/like` | `user` | Ajoute le like de manière idempotente et retourne le compteur actualisé. |
| `DELETE /packages/{packageId}/like` | `user` | Retire le like de manière idempotente et retourne le compteur actualisé. |
| `POST /packages/{packageId}/reports` | `user` | Crée un signalement avec catégorie et description bornée. |
| `DELETE /packages/{packageId}` | `user` auteur, `moderator` ou `administrator` | Retire l’entrée du catalogue ; seule une autorité modérateur/admin peut retirer le paquet d’un autre auteur. |
| `GET /moderation/reports` et routes associées | `moderator` ou `administrator` | Consulte et traite les signalements ; actions auditées. |
| Routes de gestion de rôles | `administrator` | Attribue ou retire un rôle applicatif ; les opérations ne modifient pas les rôles internes Keycloak. |

Les erreurs retournent un code stable (`code`), un message destiné à l’utilisateur (`message`) et un identifiant de
diagnostic (`correlationId`). Les erreurs ne divulguent pas d’information interne.

### 4.4 Modèle de données distant

| Entité | Champs minimaux | Contraintes |
|---|---|---|
| `AccountProfile` | `keycloakSubject`, `displayName`, `createdAt` | `keycloakSubject` unique ; email conservé dans Keycloak, pas recopié dans le profil public. |
| `AppRole` | `keycloakSubject`, `role` | Rôle parmi `user`, `moderator`, `administrator` ; `keycloakSubject + role` unique. |
| `CatalogPackage` | `id`, `authorSubject`, `title`, `description`, `catalogTags`, `language`, `blobKey`, `sha256`, `sizeBytes`, `status`, `publishedAt` | `id` opaque ; `status` parmi `published`, `withdrawn`, `removed`. Le titre provient du JSON v1. |
| `PackageLike` | `keycloakSubject`, `packageId`, `createdAt` | Clé unique composée `(keycloakSubject, packageId)` ; référence à un paquet publié. |
| `PackageReport` | `id`, `packageId`, `reporterSubject`, `category`, `description`, `status`, `createdAt`, `resolvedAt`, `resolvedBy` | Les signalements ne sont accessibles qu’aux rôles autorisés. |
| `ModerationAudit` | `id`, `actorSubject`, `action`, `targetId`, `createdAt` | Aucun JSON de paquet, jeton ou secret dans l’audit. |
| `ConsentReceipt` | `keycloakSubject`, `documentType`, `documentVersion`, `acceptedAt` | Preuve minimale d’acceptation ; aucun contenu de carte, adresse IP ou empreinte d’appareil ; supprimée avec les données du compte. |

Le contenu JSON n’est pas stocké dans PostgreSQL ; le blob est privé et sa référence n’est jamais exposée comme chemin
de stockage permanent. Le compteur de likes peut être calculé à partir de `PackageLike` ; toute mise en cache doit
rester dérivée de cette source persistée.

La suppression de compte purge le reçu d’acceptation avec les données applicatives. Un marqueur pseudonymisé
temporaire, sans contenu de paquet, peut être conservé uniquement pour réappliquer les suppressions après
restauration ; il expire dès que les sauvegardes concernées ont expiré, dans la limite maximale de sept jours.
Le détail de la notice et le contrat du reçu figurent dans [le brouillon droits et confidentialité](11-brouillon-droits-confidentialite-shop.md).

### 4.5 Contrat d’installation locale

- Le client demande une URL temporaire uniquement pour un paquet dont l’état est `published`.
- Le client télécharge le JSON et le revalide localement avec le parseur et les validateurs du projet avant de toucher
  SQLite.
- Le paquet est créé dans une transaction locale en réutilisant le chemin d’import existant ; les états de révision
  sont initialisés comme pour un import local.
- L’installation réussie ajoute un nouveau paquet local, même si un paquet de même titre existe déjà.
- Le client ne téléverse aucune progression, réponse, statistique ou donnée locale vers l’API.
- Un retrait du catalogue, une suppression de compte ou une panne réseau ne modifie pas une copie locale déjà installée.

## 5. Acceptance Criteria

- **AC-001** : Étant donné une personne non connectée, quand elle ouvre Shop avec une connexion disponible, elle peut
  consulter les entrées publiées et leurs compteurs de likes sans créer de compte.
- **AC-002** : Étant donné un compte non vérifié, quand il tente de publier ou d’aimer, l’action est refusée par le
  backend et l’interface indique qu’une vérification email est requise.
- **AC-003** : Étant donné un compte vérifié, quand il publie un fichier conforme au JSON v1 et inférieur ou égal à
  50 Mio, alors l’API valide et publie le paquet, et il apparaît dans le catalogue.
- **AC-004** : Étant donné un JSON mal formé, non conforme au schéma, trop volumineux ou contenant une image invalide,
  quand l’utilisateur termine le dépôt, alors aucun paquet n’est publié et des erreurs précises sont affichées.
- **AC-005** : Étant donné une session d’upload créée pour un utilisateur, quand un autre compte tente de la finaliser,
  alors l’API refuse l’opération et ne publie pas l’objet.
- **AC-006** : Étant donné un utilisateur qui aime deux fois le même paquet, quand les deux requêtes arrivent
  simultanément, alors un seul like existe et le compteur n’est incrémenté qu’une fois.
- **AC-007** : Étant donné un utilisateur qui a aimé un paquet, quand il retire son like, alors le like disparaît et le
  compteur diminue une seule fois.
- **AC-008** : Étant donné un utilisateur qui installe un paquet déjà présent localement sous le même titre, quand
  l’installation se termine, alors les deux paquets locaux sont présents et la progression de l’ancien paquet est
  inchangée.
- **AC-009** : Étant donné un paquet retiré par son auteur ou un modérateur, quand une personne demande sa fiche ou son
  téléchargement, alors le serveur refuse l’accès distant ; les copies locales existantes continuent de fonctionner.
- **AC-010** : Étant donné un utilisateur, quand il signale un paquet, alors le signalement apparaît dans la file de
  modération et n’expose pas le signalement publiquement.
- **AC-011** : Étant donné un utilisateur standard, quand il appelle directement une route de modération ou de gestion
  des rôles, alors l’API répond `403` et n’effectue aucune mutation.
- **AC-012** : Étant donné une suppression de compte confirmée, quand la purge est terminée, alors le compte Keycloak,
  les données de profil, rôles, likes, paquets publiés et blobs associés sont supprimés des systèmes actifs ; les
  sauvegardes expirent au plus tard dans le délai annoncé et une restauration ne ressuscite pas les données supprimées.
- **AC-013** : Étant donné une panne du service distant, quand l’utilisateur utilise les fonctions locales de révision,
  alors elles restent opérationnelles ; le Shop affiche un état hors ligne sans produire de fausse réussite.
- **AC-014** : Étant donné une exécution manuelle Azure DevOps avec un échec de build, test ou contrôle qualité, alors
  aucun déploiement dev ou prod ne démarre.
- **AC-015** : Étant donné un lancement manuel dont les vérifications réussissent, alors les artefacts sont déployés en
  dev ; le déploiement prod et ClickOnce prod restent bloqués jusqu’à l’approbation configurée.
- **AC-016** : Étant donné le déploiement d’un même build approuvé en dev et prod, alors les empreintes des binaires et
  images promues sont identiques.
- **AC-017** : Étant donné une base de données ou un stockage indisponible, alors le service renvoie une erreur
  contrôlée et journalise un identifiant de corrélation sans journaliser les contenus, jetons ou secrets.

## 6. Test Automation Strategy

- **Niveaux de test** :
  - Unitaire : validation des règles métier, permissions, likes idempotents, règles de retrait et mapping des rôles.
  - Contrat : JSON Schema v1, limites de taille, codes d’erreur et compatibilité avec le parseur du client.
  - Intégration : API avec PostgreSQL, stockage Blob de test/Azurite lorsque compatible, vérification OIDC avec un
    realm Keycloak de test et migrations.
  - End-to-end : inscription/vérification email, connexion, dépôt, publication, recherche, like/unlike, signalement,
    installation locale, retrait et usage hors ligne.
  - Pipeline : lancer les mêmes contrôles et les tests de déploiement existants sans écrire en prod lors des tests.
- **Frameworks** : conserver MSTest et les outils de test existants dans `CertifBuddy.Tests` ; utiliser des tests
  d’intégration adaptés à l’API .NET. Toute dépendance de test supplémentaire doit être justifiée par le projet.
- **Données de test** : générer des paquets synthétiques non personnels ; supprimer les ressources et blobs temporaires
  après les tests ; ne jamais utiliser de vrai compte ou paquet utilisateur dans les environnements de test.
- **CI/CD** : exécution manuelle uniquement au lancement initial. Environnement `dev` après validation ; `prod` sous
  approbation Azure DevOps. Les contrôles Bicep, sécurité et tests sont obligatoires avant tout déploiement.
- **Couverture** : proposition initiale de 80 % de couverture ligne sur la logique métier nouvelle du backend ; aucune
  régression de couverture des règles d’autorisation, validation, suppression et likes. Établir la baseline avant
  d’imposer un seuil global à toute la solution.
- **Performance** : tester 100 utilisateurs simultanés et les cibles de latence p95 du tableau §3.6 ; inclure des
  uploads à 50 Mio, des requêtes paginées et des likes concurrents.
- **Sécurité** : tests d’accès anonyme/authentifié et par rôle, expiration et audience OIDC, rejeu/expiration SAS,
  abus de taille, JSON/image invalide, IDOR entre auteurs, limitation de débit et journalisation sans secrets.
- **Restauration** : exercice périodique de restauration dev à partir des sauvegardes et vérification de la réapplication
  des suppressions de comptes.

## 7. Rationale & Context

La nouvelle fonction ne doit pas transformer Certif Buddy en application entièrement cloud : la révision, la
progression et les statistiques restent sur l’appareil, ce qui conserve le mode hors ligne et limite les données
personnelles distantes.

Le fichier v1 possède un contrat strict et des limites de contenu. Le conserver inchangé évite de casser l’import
local ; les champs propres au catalogue sont persistés séparément. La limite globale de 50 Mio protège le service
contre les dépôts disproportionnés alors que le schéma permet plusieurs cartes avec images.

Une base relationnelle est recommandée pour les relations entre comptes, entrées, likes, rôles et signalements, et
permet une contrainte unique effective pour un like. Cosmos DB sait stocker du JSON, mais le fait que le paquet soit un
JSON ne suffit pas à justifier une base document : le besoin v1 porte sur des métadonnées relationnelles et des fichiers
qui résident plus efficacement dans Blob Storage. PostgreSQL est proposé aussi pour éviter une seconde technologie de
base pour Keycloak.

Keycloak répond à la préférence d’identité exprimée et fournit des flux OIDC standards, mais son hébergement et son
exploitation deviennent une responsabilité du projet. Les secrets ne peuvent pas être incorporés dans une application
WPF distribuée ; le flux de client public par navigateur et PKCE répond à cette contrainte.

La pipeline actuelle est déjà manuelle (`trigger: none`, `pr: none`) et publie ClickOnce en prod après signature. La
nouvelle chaîne étend ce modèle aux tests, au backend et à l’infrastructure plutôt que d’introduire une livraison
automatique non demandée. La production reste une action explicitement approuvée.

## 8. Dependencies & External Integrations

### External Systems

- **EXT-001 — Keycloak** : fournisseur OIDC auto-hébergé dans Azure ; inscription publique, vérification email, login,
  réinitialisation et suppression de comptes.
- **EXT-002 — Azure DevOps Services** : dépôt/pipeline, environnements protégés, approbation prod, Secure Files et
  artefacts ClickOnce.

### Third-Party Services

- **SVC-001 — Courrier transactionnel** : envoi de vérification email et récupération de mot de passe via SMTP/API ;
  domaine expéditeur vérifié, protection contre l’abus, et configuration distincte dev/prod. Le fournisseur précis est
  à choisir avant l’ouverture des inscriptions publiques.
- **SVC-002 — Azure Monitor/Application Insights** : erreurs, métriques de disponibilité, dépendances API/DB/Blob et
  corrélation des requêtes sans contenu de carte ni identifiants d’accès.

### Infrastructure Dependencies

- **INF-001 — Azure Container Apps** : une application API et une application Keycloak distinctes, avec ingress HTTPS
  et configuration d’environnement séparée.
- **INF-002 — Azure Database for PostgreSQL Flexible Server** : base catalogue et base Keycloak distinctes, comptes
  SQL distincts, TLS, sauvegardes et accès réseau contrôlé. Azure SQL peut être réévalué si l’exploitation PostgreSQL
  n’est pas acceptable.
- **INF-003 — Azure Blob Storage** : conteneurs privés séparés pour les dépôts temporaires et les paquets publiés ;
  chiffrement au repos, accès HTTPS, SAS très restreint et nettoyage des uploads abandonnés.
- **INF-004 — Azure Container Registry et Azure Key Vault** : images versionnées et secrets runtime protégés.
- **INF-005 — Bicep** : provisionnement reproductible dans `infra/`, paramètres indépendants pour `dev` et `prod`.
- **INF-006 — Identités de service** : identité managée pour l’API ; connexion Azure DevOps fédérée et limitée au
  groupe de ressources/environnement requis.

### Data Dependencies

- **DAT-001 — Paquet JSON Certif Buddy v1** : contrat local existant, utilisé sans ajout de propriétés. Le catalogue
  conserve les métadonnées en dehors du document.
- **DAT-002 — Identité Keycloak** : le `sub` OIDC est l’identifiant de référence ; l’email reste dans Keycloak et n’est
  pas exposé dans le catalogue.

### Technology Platform Dependencies

- **PLT-001 — Client** : solution WPF existante, Windows et cible .NET 10 telle que définie par le projet.
- **PLT-002 — Services** : API .NET, conteneurs Linux pour l’API et Keycloak, Azure Database for PostgreSQL, Blob
  Storage et Azure DevOps.

### Compliance Dependencies

- **COM-001 — Confidentialité et droits de contenu** : publier une notice de confidentialité, des conditions d’usage,
  les règles de suppression et le consentement au dépôt avant d’activer l’inscription publique. Faire valider les
  obligations applicables en France/UE avant le lancement public. Les textes sont en brouillon dans
  [le document V3-US-002](11-brouillon-droits-confidentialite-shop.md) et ne sont pas publiables en l’état.
- **COM-002 — Résidence des données** : West Europe est la région primaire. La localisation des sauvegardes et des
  services email doit être vérifiée et documentée avant le provisionnement ; aucune résidence hors UE n’est présumée
  autorisée.

## 9. Examples & Edge Cases

### Exemple de métadonnées séparées du JSON v1

```json
{
  "description": "Révision des notions fondamentales",
  "catalogTags": ["réseau", "débutant"],
  "language": "fr"
}
```

Le titre et les cartes sont lus du fichier JSON v1. Les métadonnées ci-dessus sont enregistrées dans la base de
catalogue et ne sont pas ajoutées au fichier.

### Exemple de résumé public

```json
{
  "id": "8ef04619-cc1e-4d7b-bd88-6c8c0c8209b5",
  "title": "Fondamentaux réseau",
  "description": "Révision des notions fondamentales",
  "catalogTags": ["réseau", "débutant"],
  "language": "fr",
  "authorDisplayName": "Mistral bleu",
  "likeCount": 12,
  "publishedAt": "2026-10-30T12:00:00Z",
  "status": "published"
}
```

### Cas limites à traiter

- Upload interrompu, SAS expiré, taille supérieure à 50 Mio, blob absent ou double confirmation d’upload.
- JSON UTF-8 invalide, propriétés inconnues, QCM sans bonne réponse, image dont le contenu ne correspond pas à son
  encodage, ou taille décodée supérieure à la limite du schéma.
- Deux likes concurrents pour le même compte ; le résultat reste un seul like.
- Paquet retiré entre l’affichage du catalogue et le téléchargement : le téléchargement est refusé avec un message
  indiquant que l’entrée n’est plus disponible.
- Suppression du compte pendant une opération d’upload : aucune publication ne peut être finalisée après révocation ;
  le blob temporaire est supprimé par le nettoyage.
- Panne Keycloak, API, PostgreSQL, Blob ou courrier : l’opération en ligne échoue explicitement, sans perte de données
  locales ni réussite simulée.
- Utilisateur ayant installé un paquet avant son retrait : la copie locale reste disponible ; aucune mise à jour ou
  révocation distante n’est tentée.
- Modérateur ou administrateur suspendu/rétrogradé : ses appels suivants sont réautorisés selon les rôles actuels de
  la base, même si le client WPF conserve un écran ouvert.

## 10. Validation Criteria

- Chaque `REQ`, `SEC`, `CON`, `GUD` et `PIPE` est relié à au moins un critère d’acceptation ou un test.
- Le fichier JSON v1 utilisé par l’API est strictement le contrat existant ; les métadonnées de catalogue ne le
  modifient pas.
- Les rôles et contraintes de base empêchent effectivement les likes dupliqués et l’accès inter-utilisateurs aux
  sessions de dépôt.
- Le contenu distant est privé au niveau Blob ; seul le catalogue publié est visible et téléchargeable par des routes
  publiques contrôlées.
- L’usage hors ligne local est vérifié lorsqu’un service Azure est indisponible ou qu’aucun utilisateur n’est connecté.
- La suppression de compte et les limites de rétention des sauvegardes sont documentées et testées.
- La pipeline n’a aucun déclencheur automatique, déploie d’abord en dev, exige une approbation pour prod et conserve
  la signature ClickOnce.
- Les ressources, régions, SKU, limites, coût prévisionnel, fournisseur de courrier et emplacements de sauvegarde sont
  vérifiés dans Azure avant leur création.
- Les objectifs proposés du §3.6 sont confirmés ou remplacés par des cibles approuvées avant une déclaration de
  disponibilité publique.
- Les conditions de dépôt, le consentement de licence et les modalités de suppression sont validés avant l’inscription
  publique.

## 11. Related Specifications / Further Reading

### Documents du dépôt

- [Spécifications Certif Buddy existantes](../specifications/README.md)
- [Contrat JSON Certif Buddy v1](../specifications/schemas/certif-buddy-package-v1.schema.json)
- [Pipeline Azure DevOps existante](../azure-pipelines.yml)

### Documentation officielle

- [Choisir entre données relationnelles et Azure Cosmos DB](https://learn.microsoft.com/azure/architecture/databases/idea/combine-relational-nosql)
- [SAS de délégation utilisateur Azure Blob Storage pour .NET](https://learn.microsoft.com/azure/storage/blobs/storage-blob-user-delegation-sas-create-dotnet)
- [Flux de code d’autorisation OAuth 2.0](https://learn.microsoft.com/entra/identity-platform/v2-oauth2-auth-code-flow)
- [Stages, dépendances et approbations Azure Pipelines](https://learn.microsoft.com/azure/devops/pipelines/process/stages?view=azure-devops)
- [Sécuriser Azure Pipelines](https://learn.microsoft.com/azure/devops/pipelines/security/overview?view=azure-devops)
- [Keycloak — configuration d’une base de données de production](https://www.keycloak.org/server/db)
- [Keycloak — exécution en conteneur](https://www.keycloak.org/server/containers)
