# Backlog V3 — Shop communautaire et livraison Azure

Version 1.0 — 02/11/2026.

**Source :** [spécification du catalogue en ligne v1.0](../specifications/10-spec-architecture-online-package-shop.md).
**Livrables :** 30 User Stories (US) et leur [graphe de dépendances](graph-online-package-shop.md).
**Cible :** développement WPF/.NET, services du catalogue et exploitation Azure.

Ce backlog est indépendant des [US alpha](../backlog/alpha/README.md) et des
[US beta](../backlog/beta/README.md). Il ne renumérote ni ne rouvre leurs US.
Toutes les US V3 sont **à faire** ; aucune implémentation ou création de ticket distant n'est réalisée par ce document.

## Règles de lecture et définition de terminé

- **P1** : parcours essentiel ou prérequis technique ; **P2** : fonction ou préparation de lancement obligatoire.
  P2 ne signifie pas facultatif. Aucun parcours demandé n'est reporté implicitement.
- Les exigences **Confirmé** de la source s'imposent. Ses **Recommandations** restent proposées :
  V3-US-001 valide les choix techniques et V3-US-002 les politiques de droits/confidentialité avant réalisation.
- Une dépendance est un prérequis à la **finalisation et à la vérification** d'une US, pas une interdiction de
  prototyper avec des doubles de test. Le tableau est la source de vérité des dépendances directes.
- Chaque US inclut code, tests ciblés, erreurs explicites et documentation directement liée.
  La recette finale ne remplace pas les tests des US.
- Les tâches visent des unités de **1 à 4 heures**, sans engagement de délai. Redécouper une tâche plus longue
  avant exécution ; les US réunissent plusieurs unités et ne représentent pas chacune 1 à 4 heures.
- Conserver MSTest et les outils du dépôt ; justifier les outils supplémentaires.
  Données synthétiques uniquement et nettoyage des ressources de test.
- Aucun paiement, site web public distinct, synchronisation de progression ni nouveau format de paquet.
  SQLite, les révisions et ClickOnce restent conservés.
- Une US est terminée lorsque tous ses critères et tests passent, ses prérequis sont satisfaits et son résultat
  est persisté. Une décision non validée empêche de déclarer terminée l'US concernée.

## Registre et dépendances directes

Les numéros dans la colonne « Prérequis » désignent les identifiants `V3-US-NNN`.

| ID | Feature | Résultat | Priorité | Prérequis | État |
|---|---|---|:---:|---|:---:|
| [V3-US-001](#v3-us-001) | Cadrage | Valider les décisions techniques et opérationnelles | P1 | Aucun | [ ] |
| [V3-US-002](#v3-us-002) | Cadrage | Valider droits, consentements et confidentialité | P1 | Aucun | [ ] |
| [V3-US-003](#v3-us-003) | Socle | Préparer l'API et ses contrats | P1 | 001 | [ ] |
| [V3-US-004](#v3-us-004) | Socle | Persister les données relationnelles du catalogue | P1 | 003 | [ ] |
| [V3-US-005](#v3-us-005) | Socle | Provisionner les ressources Azure dev/prod | P1 | 001 | [ ] |
| [V3-US-006](#v3-us-006) | Identité | Exploiter Keycloak et configurer OIDC | P1 | 005 | [ ] |
| [V3-US-007](#v3-us-007) | Identité | Inscrire, vérifier et récupérer un compte | P1 | 002, 006 | [ ] |
| [V3-US-008](#v3-us-008) | Identité | Initialiser les rôles et le premier administrateur | P1 | 004, 006 | [ ] |
| [V3-US-009](#v3-us-009) | Identité | Se connecter et se déconnecter dans WPF | P1 | 006, 007 | [ ] |
| [V3-US-010](#v3-us-010) | Identité | Autoriser les opérations côté API | P1 | 003, 004, 006, 008 | [ ] |
| [V3-US-011](#v3-us-011) | Découverte | Exposer le catalogue public et la recherche | P1 | 003, 004 | [ ] |
| [V3-US-012](#v3-us-012) | Découverte | Parcourir le Shop WPF sans compte | P1 | 011 | [ ] |
| [V3-US-013](#v3-us-013) | Découverte | Télécharger un paquet publié via un accès temporaire | P1 | 005, 011 | [ ] |
| [V3-US-014](#v3-us-014) | Découverte | Installer une nouvelle copie locale | P1 | 012, 013 | [ ] |
| [V3-US-015](#v3-us-015) | Publication | Créer une session de dépôt sécurisée | P1 | 005, 010 | [ ] |
| [V3-US-016](#v3-us-016) | Publication | Valider et publier le JSON v1 | P1 | 004, 015 | [ ] |
| [V3-US-017](#v3-us-017) | Publication | Publier son fichier depuis WPF | P1 | 002, 009, 016 | [ ] |
| [V3-US-018](#v3-us-018) | Communauté | Persister les likes idempotents | P1 | 010, 011 | [ ] |
| [V3-US-019](#v3-us-019) | Communauté | Aimer et retirer son like dans WPF | P1 | 009, 012, 018 | [ ] |
| [V3-US-020](#v3-us-020) | Communauté | Retirer sa publication | P2 | 009, 010, 011, 013 | [ ] |
| [V3-US-021](#v3-us-021) | Modération | Signaler une entrée depuis WPF | P2 | 009, 010, 012 | [ ] |
| [V3-US-022](#v3-us-022) | Modération | Traiter les signalements et auditer les retraits | P2 | 008, 020, 021 | [ ] |
| [V3-US-023](#v3-us-023) | Modération | Administrer les rôles applicatifs | P2 | 008, 009, 010 | [ ] |
| [V3-US-024](#v3-us-024) | Confidentialité | Supprimer son compte et ses données distantes | P2 | 002, 009, 010, 020 | [ ] |
| [V3-US-025](#v3-us-025) | Exploitation | Observer et protéger les services contre les abus | P1 | 003, 005, 010 | [ ] |
| [V3-US-026](#v3-us-026) | Exploitation | Nettoyer, sauvegarder et restaurer les données | P2 | 005, 016, 024 | [ ] |
| [V3-US-027](#v3-us-027) | Azure DevOps | Vérifier et fabriquer les artefacts manuellement | P1 | 003, 005 | [ ] |
| [V3-US-028](#v3-us-028) | Azure DevOps | Déployer et vérifier dev après les contrôles | P1 | 006, 007, 008, 025, 027 | [ ] |
| [V3-US-029](#v3-us-029) | Azure DevOps | Promouvoir en prod et publier ClickOnce après approbation | P1 | 026, 028 | [ ] |
| [V3-US-030](#v3-us-030) | Recette | Qualifier la version avant ouverture publique | P1 | 014, 017, 019, 020, 022, 023, 024, 029 | [ ] |

## Feature 1 — Cadrage et socle

<a id="v3-us-001"></a>
### V3-US-001 — Valider les décisions techniques et opérationnelles

**En tant que** responsable du produit et de l'exploitation, **je veux** arrêter les choix encore proposés,
**afin de** ne pas provisionner une architecture ou promettre des niveaux de service non approuvés.

**Sources :** GUD-001 à GUD-007, CON-002 à CON-004, §3.6, §4.3, §9 et §10.

**Critères d'acceptation**
- Le choix de base du catalogue (PostgreSQL proposé, Azure SQL alternative), l'hébergement API/Keycloak,
  les SKU, coûts prévisionnels, noms et isolation dev/prod sont consignés et approuvés.
- Le fournisseur email, les domaines, les URI de retour OIDC, la topologie Keycloak, les réseaux et accès
  d'administration, les limites anti-abus et les durées SAS sont définis ; leur résidence est vérifiée.
- Les cibles proposées (1 000 comptes, 100 utilisateurs simultanés, p95 ≤ 2 s, disponibilité 99,5 %,
  RPO/RTO ≤ 24 h, couverture ligne de la nouvelle logique ≥ 80 %) sont acceptées ou remplacées explicitement.
- Les contrats précisent les bornes de métadonnées/signalements, le comportement de double finalisation,
  la suppression de compte et la gestion des SAS de lecture déjà émises au moment d'un retrait.
  Un retrait doit au minimum empêcher toute nouvelle émission ; le délai résiduel ou la révocation des SAS
  existantes doit être accepté avant de déclarer le téléchargement immédiatement inaccessible.

**Tâches**
- [x] Inventorier les recommandations et ambiguïtés ; préparer les options et leurs contraintes.
- [ ] Vérifier disponibilité régionale, coût et résidence des ressources/services envisagés.
  - [x] Vérifier la disponibilité régionale des types de ressources examinés en West Europe et établir une estimation Retail pour le scénario budget réduit.
  - [x] Interroger en lecture seule les quotas régionaux disponibles : Storage indique 1/250 comptes, Container Apps 0/50 environnements gérés ; ACR, Key Vault et ACS Email répondent « No Limit ». Ces résultats ne confirment pas la disponibilité de SKU/capacité ; PostgreSQL n’a retourné aucune donnée de quota exploitable.
  - [ ] Confirmer la capacité/quota PostgreSQL B1MS dans la souscription et obtenir une confirmation ACR applicable : le tarif public Retail trouvé est 0,149558 €/jour en West Europe, mais le compteur est marqué non-principal.
  - [ ] Chiffrer les postes variables (dont email, réseau et transfert Blob) et confirmer la résidence du fournisseur email retenu.
- [ ] Faire approuver les décisions et actualiser les contrats/objectifs de la spécification source.
  - [x] Enregistrer l’approbation du choix PostgreSQL, de l’architecture proposée, des objectifs du §3.6 et des limites/contrats proposés.
  - [x] Faire approuver la variante budget réduit pour un petit lancement à faible trafic, avec acceptation explicite de ses limites de capacité/disponibilité et d’un coût cible non garanti sous 100 €/mois.
  - [x] Approuver le préfixe logique `certifbuddy-library` et le modèle d’URI OIDC proposé, sous réserve de l’acquisition du domaine.
  - [ ] Acquérir/choisir le domaine public, puis figer les noms complets, URI OIDC exactes et domaine expéditeur.
  - [ ] Choisir le fournisseur email et confirmer sa résidence/configuration.
  - [ ] Définir le réseau opérateur autorisé.

**État au 02/11/2026 :** cadrage partiel. Le porteur a approuvé la variante petit lancement à faible trafic et accepté ses limites de capacité/disponibilité. Elle estime à 80,15 €/mois les postes chiffrés et réserve au plus 10 €/mois aux postes variables et à l’ACR non confirmé, soit une cible de travail de 90,15 €/mois sous hypothèse de faible trafic et d’inactivité des répliques. L’API de quotas interrogée a fourni des résultats partiels et ne valide pas les SKUs/capacités de production ; le tarif ACR Retail disponible est non-principal. Le budget n’est ni un devis ni un plafond garanti ; l’autoscaling ou les coûts variables peuvent le dépasser. V3-US-001 reste ouverte jusqu’à la confirmation des quotas, des postes variables et des décisions opérationnelles restantes (noms, domaines, email et réseau opérateur) ; voir le §3.7 de la spécification.

<a id="v3-us-002"></a>
### V3-US-002 — Valider droits, consentements et confidentialité

**En tant que** auteur ou utilisateur, **je veux** connaître les droits accordés et le devenir de mes données,
**afin de** consentir en connaissance de cause.

**Sources :** SEC-007, SEC-008, SEC-010, SEC-011, COM-001, COM-002.

**Critères d'acceptation**
- Les conditions versionnées conservent les droits d'auteur et autorisent la distribution gratuite non exclusive
  ainsi que la révision personnelle, sans autorisation commerciale implicite.
- La notice expose données distantes/locales, signalements, retrait, suppression et impossibilité de révoquer
  les copies locales ; la conservation des sauvegardes (7 jours maximum) et la politique de preuve de suppression
  approuvées sont documentées.
- Les textes et leur présentation sont validés avant inscription publique ; le modèle de preuve d'acceptation
  n'enregistre pas de contenu de carte et applique la politique de suppression approuvée.

**Tâches**
- [x] Préparer un brouillon versionnable des conditions, de la notice et du consentement de dépôt.
- [x] Faire approuver le cadrage : sauvegardes chiffrées limitées à 7 jours, reçu minimal supprimé avec le compte,
  marqueur pseudonymisé supprimé après expiration des sauvegardes.
- [ ] Vérifier la résidence du fournisseur de courrier et des sauvegardes après sélection des prestataires.
- [ ] Faire relire juridiquement puis approuver les textes finaux et leur contrat d'enregistrement avant toute inscription publique.

<a id="v3-us-003"></a>
### V3-US-003 — Préparer l'API et ses contrats

**En tant que** développeur, **je veux** un socle HTTP .NET versionné et testable,
**afin de** implémenter les parcours sans dupliquer les règles métier.

**Sources :** GUD-001, SEC-014, §4.3, PLT-002.

**Critères d'acceptation**
- L'API suit la séparation du dépôt ; ses contrats `/api/v1` documentent DTO, codes et pagination.
- Une erreur expose `code`, `message`, `correlationId`, jamais stack trace, secret ou contenu de paquet.
- Un test d'intégration vérifie démarrage et erreur de dépendance ; les références de projets/build sont câblées.

**Tâches**
- [ ] Créer le projet API et ses points de composition selon les conventions .NET existantes.
- [ ] Définir DTO et erreurs centralisées, configuration et vérification de disponibilité.
- [ ] Câbler tests de contrats/démarrage et documentation de développement.

<a id="v3-us-004"></a>
### V3-US-004 — Persister les données relationnelles du catalogue

**En tant que** exploitant, **je veux** des données cohérentes et migrables,
**afin de** garantir intégrité, propriété des publications et unicité des likes.

**Sources :** SEC-004, GUD-002, GUD-003, §4.4, DAT-002.

**Critères d'acceptation**
- Les entités du §4.4, les sessions d'upload et les preuves de consentement sont persistées selon les contrats
  validés ; `sub` identifie le compte et l'email n'est pas recopié dans le profil public.
- Les contraintes uniques compte/rôle et compte/like, relations et états sont vérifiées en base.
  JSON volumineux et données de révision ne sont pas stockés dans le catalogue.
- Les migrations sont reproductibles sur base vide et base existante ; les identifiants catalogue/Keycloak
  sont distincts et les suppressions ne laissent pas de références incohérentes.

**Tâches**
- [ ] Définir modèles, contraintes, index et migrations pour les entités distantes.
- [ ] Implémenter les accès transactionnels et jeux de données synthétiques.
- [ ] Tester migrations, unicité concurrente et intégrité des relations.

<a id="v3-us-005"></a>
### V3-US-005 — Provisionner les ressources Azure dev/prod

**En tant que** opérateur, **je veux** une infrastructure reproductible et isolée,
**afin de** exploiter dev et prod sans exposer leurs données ou secrets.

**Sources :** CON-002 à CON-004, GUD-002 à GUD-006, SEC-009, SEC-013, INF-001 à INF-006.

**Critères d'acceptation**
- Les ressources approuvées sont définies en Bicep paramétré dev/prod dans la région West Europe ;
  aucune réplication hors région n'est introduite sans accord.
- API et Keycloak sont séparés ; DB, Blob temporaire/publié privés, registre, coffre et observabilité
  sont isolés selon le cadrage. TLS, chiffrement, accès réseau et administration sont vérifiés.
- Les identités managées et la connexion Azure DevOps fédérée utilisent la portée minimale ;
  aucun secret ou état sensible n'est commité. Validation et aperçu précèdent le déploiement.

**Tâches**
- [ ] Définir les ressources et paramètres indépendants dans l'emplacement `infra` prévu par la source.
- [ ] Configurer identités, droits, réseau, stockage privé et références aux secrets.
- [ ] Valider Bicep/aperçu et vérifier l'isolation sur dev ; documenter le provisionnement prod.

## Feature 2 — Identité et autorisation

<a id="v3-us-006"></a>
### V3-US-006 — Exploiter Keycloak et configurer OIDC

**En tant que** opérateur, **je veux** un fournisseur d'identité hébergé par le projet,
**afin de** contrôler les comptes et le flux de connexion.

**Sources :** SEC-001, SEC-002, SEC-009, EXT-001, INF-001, INF-002.

**Critères d'acceptation**
- Keycloak démarre en configuration de production sur sa base persistante distincte ;
  realm/client/issuer/audience et URI autorisées sont explicitement configurés par environnement.
- Le client WPF est public, avec code d'autorisation et PKCE ; aucun secret de client desktop n'existe.
- HTTPS utilisateur et accès opérateur restreint sont testés ; un redémarrage conserve les comptes
  et une URI de retour non autorisée est refusée.

**Tâches**
- [ ] Configurer conteneur, stockage DB et paramètres Keycloak dev/prod.
- [ ] Définir realm, client public, audience/scopes et URI de retour.
- [ ] Vérifier persistance, flux OIDC et restriction de l'administration.

<a id="v3-us-007"></a>
### V3-US-007 — Inscrire, vérifier et récupérer un compte

**En tant que** visiteur, **je veux** créer un compte par email vérifié et récupérer mon mot de passe,
**afin de** accéder aux actions communautaires.

**Sources :** SEC-001, GUD-007, SVC-001, AC-002.

**Critères d'acceptation**
- Inscription publique, email de vérification et récupération fonctionnent avec le domaine vérifié
  du fournisseur approuvé, distinctement en dev/prod.
- Un compte non vérifié ne peut publier ni aimer ; les erreurs email/identité sont explicites
  sans indiquer à un tiers si une adresse possède un compte.
- Aucun mot de passe SMTP n'est dans le dépôt ; les liens expirés et les tentatives abusives sont traités.

**Tâches**
- [ ] Configurer fournisseur de courrier, domaine, secrets et parcours Keycloak.
- [ ] Présenter les textes validés et les messages de vérification/récupération.
- [ ] Tester inscription, expiration, récupération et indisponibilité du courrier.

<a id="v3-us-008"></a>
### V3-US-008 — Initialiser les rôles et le premier administrateur

**En tant que** opérateur autorisé, **je veux** créer manuellement le premier administrateur,
**afin de** éviter toute attribution automatique de privilèges.

**Sources :** SEC-004, SEC-005, §4.4.

**Critères d'acceptation**
- Les rôles `user`, `moderator`, `administrator` sont en base catalogue et rattachés au `sub` stable ;
  les nouveaux comptes obtiennent uniquement les droits standards.
- La procédure de bootstrap nécessite une identité/opération autorisée et une cible explicite ;
  la rejouer ne duplique pas un rôle.
- Le premier inscrit ne devient jamais administrateur et aucun identifiant opérateur n'est embarqué dans WPF.

**Tâches**
- [ ] Implémenter initialisation du profil et attribution standard.
- [ ] Fournir une procédure manuelle de bootstrap avec contrôles et traçabilité.
- [ ] Tester rejeu, premier inscrit et refus des appels non autorisés.

<a id="v3-us-009"></a>
### V3-US-009 — Se connecter et se déconnecter dans WPF

**En tant que** utilisateur, **je veux** me connecter avec le navigateur système,
**afin de** publier et interagir sans confier mon mot de passe à l'application.

**Sources :** REQ-003, SEC-002, SEC-006, AC-002, AC-013.

**Critères d'acceptation**
- Connexion par navigateur/PKCE, retour contrôlé et annulation fonctionnent ; les actions protégées
  indiquent la nécessité de se connecter ou vérifier l'email.
- Expiration/renouvellement suivent la configuration approuvée ; les données de session persistées
  sont protégées sous Windows et la déconnexion les supprime.
- Une panne Keycloak ne bloque pas les révisions ; journaux et diagnostics excluent jetons et secrets.

**Tâches**
- [ ] Intégrer le flux OIDC et la session WPF avec stockage Windows sécurisé.
- [ ] Ajouter état connecté, déconnexion, expiration et messages localisés FR/EN.
- [ ] Tester retour invalide, annulation, jeton expiré et usage local hors ligne.

<a id="v3-us-010"></a>
### V3-US-010 — Autoriser les opérations côté API

**En tant que** utilisateur, **je veux** que le serveur protège mes données et mes actions,
**afin de** ne pas dépendre des seuls boutons visibles dans WPF.

**Sources :** REQ-003, SEC-003, SEC-004, AC-002, AC-005, AC-011, §9.

**Critères d'acceptation**
- Chaque route protégée valide signature, issuer, audience, expiration et claims/scopes attendus ;
  l'email vérifié et les droits métier sont contrôlés.
- Propriété de session/paquet et rôles sont lus côté serveur ; jeton invalide → `401`,
  droits insuffisants → `403`, sans mutation.
- Une rétrogradation ou suppression bloque les appels suivants malgré un écran ou jeton encore présent.

**Tâches**
- [ ] Implémenter validation OIDC et politiques de rôle/propriété.
- [ ] Appliquer les contrôles aux services et contrats protégés.
- [ ] Tester accès anonyme, email non vérifié, mauvais issuer/audience et privilèges révoqués.

## Feature 3 — Découverte et installation

<a id="v3-us-011"></a>
### V3-US-011 — Exposer le catalogue public et la recherche

**En tant que** visiteur, **je veux** rechercher et consulter les paquets publiés,
**afin de** trouver un contenu de révision pertinent sans compte.

**Sources :** REQ-002, REQ-005, REQ-013, REQ-014, §4.3, AC-001.

**Critères d'acceptation**
- Liste et fiche anonymes exposent uniquement les entrées publiées, pseudonyme et compteur persistant ;
  ni email, signalement, clé Blob permanente ni JSON intégral n'est exposé.
- Recherche titre/description/tags, filtre langue, tri récent/populaire et pagination suivent le contrat validé ;
  20 entrées par défaut, maximum 50, avec départage stable des tris.
- Catalogue vide, paramètres invalides et panne DB produisent des réponses contrôlées, pas une fausse liste réussie.

**Tâches**
- [ ] Implémenter projections publiques, liste et fiche.
- [ ] Ajouter recherche, filtres, tris et curseurs validés.
- [ ] Tester pagination, égalités de tri, confidentialité et états non publiés.

<a id="v3-us-012"></a>
### V3-US-012 — Parcourir le Shop WPF sans compte

**En tant que** visiteur, **je veux** un onglet Shop intégré à mon application,
**afin de** découvrir des paquets sans perdre mes fonctions locales.

**Sources :** REQ-001, REQ-002, REQ-004, REQ-013, REQ-014, CON-001, AC-001, AC-013.

**Critères d'acceptation**
- L'onglet permet liste, détail, recherche, langue, tri et pages sans authentification ni paiement.
- Chargement, vide, hors ligne et erreur sont distincts, avec possibilité de réessayer ;
  les appels réseau n'immobilisent pas l'interface et une ancienne réponse ne remplace pas une recherche récente.
- Navigation, clavier et textes FR/EN suivent WPF existant ; révisions et statistiques restent disponibles hors ligne.

**Tâches**
- [ ] Intégrer onglet, client HTTP et modèles de présentation.
- [ ] Ajouter liste/détail/filtres et gestion des requêtes annulées/obsolètes.
- [ ] Tester navigation anonyme, erreurs et absence de régression locale.

<a id="v3-us-013"></a>
### V3-US-013 — Télécharger un paquet publié via un accès temporaire

**En tant que** visiteur, **je veux** télécharger un paquet gratuit sans compte,
**afin de** l'installer tout en conservant le stockage distant privé.

**Sources :** REQ-002, SEC-013, §4.3, §4.5, AC-009.

**Critères d'acceptation**
- La route vérifie `published` et émet une SAS de délégation utilisateur de lecture HTTPS
  pour un seul objet avec durée approuvée ; l'accès anonyme au conteneur et son énumération restent interdits.
- Un paquet retiré ne reçoit plus de SAS ; le traitement des liens déjà émis respecte la décision V3-US-001.
- Expiration, objet absent et panne Blob sont explicitement signalés ; URL SAS jamais journalisée.

**Tâches**
- [ ] Implémenter contrôle d'état et émission d'accès temporaire.
- [ ] Appliquer la stratégie validée pour les liens émis avant retrait.
- [ ] Tester portée lecture/objet, expiration, retrait et accès direct au conteneur.

<a id="v3-us-014"></a>
### V3-US-014 — Installer une nouvelle copie locale

**En tant que** utilisateur, **je veux** installer un paquet du Shop directement dans SQLite,
**afin de** le réviser ensuite sans réseau.

**Sources :** REQ-006, REQ-012, CON-001, §4.5, AC-008, AC-009, AC-013.

**Critères d'acceptation**
- Le téléchargement est revalidé avec le parseur/validateurs v1 existants avant toute mutation SQLite ;
  la transaction utilise le chemin d'import local existant.
- Deux installations créent deux copies indépendantes même si le titre est identique ;
  progression et statistiques des copies précédentes sont inchangées.
- Interruption, fichier invalide et retrait avant obtention du lien ne créent aucune copie partielle ;
  retrait ultérieur et suppression de l'auteur ne modifient pas les copies installées.

**Tâches**
- [ ] Relier téléchargement et validation à l'import transactionnel existant.
- [ ] Afficher résultat/erreur et nettoyer les fichiers temporaires.
- [ ] Tester doublons de titre, rollback local, hors ligne et absence d'upload de données personnelles.

## Feature 4 — Publication

<a id="v3-us-015"></a>
### V3-US-015 — Créer une session de dépôt sécurisée

**En tant que** auteur connecté, **je veux** téléverser mon JSON dans une session privée,
**afin de** éviter sa publication avant validation.

**Sources :** REQ-003, REQ-007, REQ-014, SEC-013, §4.2, §4.3, AC-005.

**Critères d'acceptation**
- `POST /uploads` crée une session opaque, liée au compte, aux métadonnées et à l'expiration ;
  SAS d'écriture limitée à un seul objet temporaire, sans droit de liste ou lecture des autres objets.
- La limite exacte de 50 Mio = 52 428 800 octets est vérifiée à la finalisation, même si
  le téléversement Blob ne permet pas d'imposer seul cette limite.
- Session expirée, accès inter-compte et métadonnées invalides sont refusés sans publication.

**Tâches**
- [ ] Créer contrats/persistance des sessions et valider métadonnées.
- [ ] Émettre la SAS temporaire avec les permissions minimales.
- [ ] Tester propriété, portée, expiration et upload abandonné.

<a id="v3-us-016"></a>
### V3-US-016 — Valider et publier le JSON v1

**En tant que** auteur, **je veux** que mon dépôt valide soit publié automatiquement,
**afin de** partager sans attendre une pré-modération humaine.

**Sources :** REQ-006 à REQ-009, REQ-014, SEC-010 à SEC-012, §4.2, AC-003 à AC-005.

**Critères d'acceptation**
- Le serveur vérifie compte actif/propriétaire/consentement, blob, UTF-8/JSON, schéma v1,
  50 Mio inclus, 5 000 cartes maximum et images ≤ 4 Mio décodés selon les règles existantes.
- Un dépôt valide retourne `201` et une entrée immuable `published` avec titre issu du JSON,
  taille et SHA-256 ; fichier et métadonnées restent séparés.
- Un dépôt invalide retourne `422` avec erreurs précises, jamais d'entrée visible.
  Double finalisation/concurrence ne crée pas deux publications ; une mutation du blob après validation
  ne peut remplacer le contenu validé. Une suppression de compte interdit la publication en cours.

**Tâches**
- [ ] Réutiliser les validateurs v1 et vérifier les bornes exactes, dont +1 octet/carte.
- [ ] Implémenter finalisation cohérente DB/Blob, immutabilité et compensation des échecs.
- [ ] Tester concurrence, modification du blob, compte supprimé et panne pendant publication.

<a id="v3-us-017"></a>
### V3-US-017 — Publier son fichier depuis WPF

**En tant que** auteur connecté, **je veux** sélectionner mon fichier et ses métadonnées,
**afin de** publier mon paquet avec un retour compréhensible.

**Sources :** REQ-003, REQ-006 à REQ-009, REQ-014, SEC-010, SEC-011, AC-003, AC-004.

**Critères d'acceptation**
- Sélection JSON, validation locale préalable, description/tags/langue et acceptation des conditions
  versionnées précèdent le dépôt ; le titre vient du JSON, pas d'un champ divergent.
- Progression, annulation et erreurs SAS/réseau/validation sont affichées ; aucune réussite
  n'est annoncée avant confirmation de publication serveur.
- Le paquet publié devient consultable ; modifier son contenu nécessite une nouvelle entrée,
  sans écraser le paquet distant ou un paquet local.

**Tâches**
- [ ] Créer le formulaire localisé et le consentement de dépôt.
- [ ] Câbler session, upload, finalisation et affichage des erreurs.
- [ ] Tester 50 Mio/+1 octet, annulation, double clic et expiration de session.

## Feature 5 — Communauté, modération et confidentialité

<a id="v3-us-018"></a>
### V3-US-018 — Persister les likes idempotents

**En tant que** utilisateur connecté, **je veux** aimer ou retirer mon like une seule fois,
**afin de** obtenir un compteur fiable.

**Sources :** REQ-011, §4.3, §4.4, AC-006, AC-007.

**Critères d'acceptation**
- `PUT` et `DELETE` like sont idempotents et renvoient le compteur persisté actualisé.
- Deux ajouts simultanés pour le même compte/paquet créent un seul like ;
  deux retraits ne décrémentent qu'une fois et le compteur ne devient pas négatif.
- Un compte non autorisé ou un paquet non publié ne reçoit pas de nouveau like ;
  l'état personnel est disponible uniquement pour le compte concerné.

**Tâches**
- [ ] Implémenter ajout/retrait transactionnels et projection du compteur.
- [ ] Définir la lecture de l'état personnel sans exposer les comptes des autres utilisateurs.
- [ ] Tester idempotence, concurrence, retrait et refus d'autorisation.

<a id="v3-us-019"></a>
### V3-US-019 — Aimer et retirer son like dans WPF

**En tant que** utilisateur connecté, **je veux** voir et changer mon état « J'aime »,
**afin de** recommander un paquet.

**Sources :** REQ-003, REQ-011, AC-001, AC-006, AC-007.

**Critères d'acceptation**
- Le compteur reste visible anonymement ; aimer requiert connexion et email vérifié.
- Le bouton et le compteur sont réconciliés avec le résultat serveur, y compris après reconnexion.
- Double clic, erreur ou paquet retiré ne laissent pas un succès ou compteur fictif.

**Tâches**
- [ ] Ajouter état personnel et action like/unlike dans liste/fiche.
- [ ] Câbler réponse serveur et états de chargement/erreur.
- [ ] Tester anonyme, double clic, panne et réconciliation du compteur.

<a id="v3-us-020"></a>
### V3-US-020 — Retirer sa publication

**En tant que** auteur, **je veux** retirer mon entrée du catalogue,
**afin de** arrêter sa distribution distante sans toucher aux copies installées.

**Sources :** REQ-010, §4.3, AC-009.

**Critères d'acceptation**
- WPF permet de retrouver ses publications et confirmer un retrait ;
  le serveur vérifie le propriétaire et passe l'entrée à `withdrawn`.
- Liste, fiche et nouvelles demandes de téléchargement excluent l'entrée ;
  les SAS déjà émises suivent la politique approuvée et les copies locales restent inchangées.
- Un auteur ne peut retirer le paquet d'un autre et un retrait répété reste cohérent.

**Tâches**
- [ ] Implémenter consultation des publications personnelles et retrait contrôlé.
- [ ] Ajouter confirmation WPF et actualisation du catalogue.
- [ ] Tester propriété, rejeu et retrait pendant consultation/téléchargement.

<a id="v3-us-021"></a>
### V3-US-021 — Signaler une entrée depuis WPF

**En tant que** utilisateur connecté, **je veux** signaler un contenu problématique,
**afin de** permettre sa modération après publication.

**Sources :** REQ-003, REQ-015, SEC-015, §4.3, AC-010.

**Critères d'acceptation**
- Une catégorie et description bornée sont transmises sur une entrée publiée ;
  les règles validées de doublon/fréquence sont appliquées.
- Le signalement rejoint la file privée sans retrait automatique ni exposition publique de son auteur/texte.
- Erreur, compte non autorisé ou contenu retiré sont signalés ; aucune soumission fictive.

**Tâches**
- [ ] Implémenter route, validation et persistance des signalements.
- [ ] Ajouter formulaire WPF et confirmation d'envoi.
- [ ] Tester confidentialité, abus et paquet retiré.

<a id="v3-us-022"></a>
### V3-US-022 — Traiter les signalements et auditer les retraits

**En tant que** modérateur ou administrateur, **je veux** une file de signalements et des actions de traitement,
**afin de** retirer les contenus après publication et tracer mes décisions.

**Sources :** REQ-015, REQ-016, SEC-014, §4.3, §4.4, AC-009 à AC-011.

**Critères d'acceptation**
- Les outils intégrés WPF et les routes de file/traitement ne sont accessibles qu'aux rôles autorisés ;
  les détails d'un signalement restent privés.
- Le traitement conserve état, acteur et horodatage ; un retrait administratif utilise `removed`
  et les mêmes protections de téléchargement que le retrait auteur.
- L'audit est consultable par les administrateurs sans JSON/jeton/SAS ;
  une rétrogradation bloque les actions suivantes et un compte standard reçoit `403`.

**Tâches**
- [ ] Implémenter file, résolution et retrait administratif.
- [ ] Ajouter écran WPF réservé et consultation d'audit administrateur.
- [ ] Tester droits, actions concurrentes et absence de données sensibles dans l'audit.

<a id="v3-us-023"></a>
### V3-US-023 — Administrer les rôles applicatifs

**En tant que** administrateur, **je veux** attribuer et retirer les rôles de modération,
**afin de** gérer les permissions sans changer les rôles internes Keycloak.

**Sources :** SEC-004, SEC-005, SEC-003, §4.3, AC-011, §9.

**Critères d'acceptation**
- Routes et écran WPF permettent les mutations de rôles applicatifs seulement à un administrateur,
  avec cible explicite, contrôle et traçabilité.
- Aucun rôle interne Keycloak n'est modifié ; le rôle est rattaché au `sub` et ne se duplique pas.
- Une révocation s'applique dès l'appel suivant ; un modérateur ne peut se promouvoir administrateur.

**Tâches**
- [ ] Implémenter gestion contrôlée et audit des rôles.
- [ ] Ajouter écran administrateur et confirmations.
- [ ] Tester promotion interdite, rejeu et révocation avec session active.

<a id="v3-us-024"></a>
### V3-US-024 — Supprimer son compte et ses données distantes

**En tant que** utilisateur, **je veux** confirmer la suppression de mon compte,
**afin de** supprimer mon identité et les données actives du catalogue.

**Sources :** SEC-007, SEC-008, AC-012, §9.

**Critères d'acceptation**
- Après confirmation contrôlée, la purge démarre immédiatement : compte Keycloak, profil,
  rôles, likes, publications et blobs associés, y compris dépôts temporaires.
- Le traitement est reprenable/idempotent en cas de panne DB/Blob/Keycloak ; les accès et nouvelles
  finalisations sont bloqués, l'état réel est affiché sans annoncer prématurément une suppression terminée.
- Copies locales préservées ; relations de signalement/audit/consentement et preuve minimale de suppression
  suivent la politique approuvée. La preuve permet de réappliquer la purge après restauration.

**Tâches**
- [ ] Définir contrat de suppression, confirmation WPF et suivi d'état.
- [ ] Implémenter orchestration reprenable et purge de toutes les données associées.
- [ ] Tester panne partielle, rejeu et course avec upload/like.

## Feature 6 — Exploitation

<a id="v3-us-025"></a>
### V3-US-025 — Observer et protéger les services contre les abus

**En tant que** opérateur, **je veux** métriques, alertes et limites de débit,
**afin de** diagnostiquer les pannes et limiter les abus sans exposer les données.

**Sources :** SEC-012, SEC-014, SEC-015, GUD-005, SVC-002, AC-017.

**Critères d'acceptation**
- API/DB/Blob/Keycloak ont diagnostics et corrélation ; erreurs et disponibilité alimentent
  les alertes selon les seuils approuvés.
- Journaux excluent email, cartes, JSON intégral, jetons, SAS et secrets ;
  contenu distant jamais exécuté ou interprété comme HTML/XAML.
- Limites par environnement couvrent connexion, uploads et signalements ;
  un dépassement est explicite et ne bloque pas les fonctions locales.

**Tâches**
- [ ] Instrumenter dépendances, métriques et alertes utiles.
- [ ] Appliquer filtres de journalisation et limites de débit aux routes concernées.
- [ ] Tester injection de contenu, dépassements et panne de chaque dépendance.

<a id="v3-us-026"></a>
### V3-US-026 — Nettoyer, sauvegarder et restaurer les données

**En tant que** opérateur, **je veux** nettoyer les dépôts et restaurer les systèmes,
**afin de** maîtriser coûts, continuité et respect des suppressions.

**Sources :** SEC-008, INF-002, INF-003, §3.6, §6, AC-012.

**Critères d'acceptation**
- Sessions/blobs abandonnés, invalides et orphelins sont nettoyés selon les durées approuvées
  sans supprimer une publication valide ou un upload encore actif.
- Un exercice dev restaure de façon cohérente DB catalogue/Keycloak et fichiers ;
  RPO/RTO mesurés respectent les cibles acceptées.
- Sauvegardes respectent résidence et rétention annoncées (7 jours proposés pour données supprimées) ;
  avant réouverture, les suppressions sont réappliquées et aucun compte/paquet supprimé ne réapparaît.

**Tâches**
- [ ] Implémenter nettoyage et contrôles de cohérence DB/Blob.
- [ ] Configurer rétention et documenter restauration coordonnée.
- [ ] Exécuter un exercice dev avec preuves de RPO/RTO et réapplication des suppressions.

## Feature 7 — Azure DevOps et recette

<a id="v3-us-027"></a>
### V3-US-027 — Vérifier et fabriquer les artefacts manuellement

**En tant que** responsable de livraison, **je veux** lancer les contrôles manuellement et construire une fois,
**afin de** obtenir des artefacts testés et traçables.

**Sources :** PIPE-001, PIPE-002, PIPE-005, PIPE-006, PIPE-008, AC-014, AC-016.

**Critères d'acceptation**
- Pipeline sans déclencheur branche/PR (`trigger: none`, `pr: none`) ;
  formats, build, tests, dépendances/sécurité et validation Bicep précèdent les déploiements.
- Échec d'un contrôle bloque dev/prod ; images API/Keycloak et binaires ClickOnce signés
  sont produits une fois, versionnés et identifiés par leurs empreintes.
- PFX en Secure Files, mots de passe en variables secrètes, accès Azure fédéré ;
  aucun secret dans YAML, artefacts publics ou journaux.

**Tâches**
- [ ] Étendre la pipeline manuelle existante avec contrôles et tests.
- [ ] Construire, signer et publier images/binaires avec manifeste d'empreintes.
- [ ] Tester scénario d'échec et intégrité/confidentialité des artefacts.

<a id="v3-us-028"></a>
### V3-US-028 — Déployer et vérifier dev après les contrôles

**En tant que** responsable de livraison, **je veux** déployer automatiquement en dev après un lancement validé,
**afin de** vérifier une release avant de demander son passage en prod.

**Sources :** PIPE-002, GUD-004, GUD-006, AC-014, AC-015.

**Critères d'acceptation**
- Un lancement manuel réussi déploie infrastructure/configuration, migrations puis révisions dev
  en utilisant uniquement les artefacts produits ; aucune reconstruction.
- Tests de disponibilité et fumée vérifient API, Keycloak, DB, Blob et courrier de test ;
  secrets/configuration dev ne pointent pas vers prod.
- Échec de migration ou test de fumée bloque la promotion ; résultat et diagnostic sont explicites.

**Tâches**
- [ ] Câbler déploiement dev et migrations contrôlées.
- [ ] Exécuter tests de fumée avec comptes/paquets synthétiques et nettoyage.
- [ ] Vérifier blocage prod et traçabilité du build en cas d'échec.

<a id="v3-us-029"></a>
### V3-US-029 — Promouvoir en prod et publier ClickOnce après approbation

**En tant que** approbateur de production, **je veux** promouvoir la release dev et le client signé,
**afin de** maîtriser la mise en production et le retour arrière.

**Sources :** PIPE-003 à PIPE-005, PIPE-007, PIPE-008, AC-015, AC-016.

**Critères d'acceptation**
- Approbation obligatoire configurée sur l'environnement Azure DevOps, indépendamment du YAML ;
  refus/absence d'approbation ne déploie ni services ni ClickOnce prod.
- Les mêmes empreintes images/binaires signés sont promues depuis dev, avec configuration prod séparée ;
  les releases prod sont séquentielles/verrouillées.
- Tests de fumée post-déploiement et procédure de rollback réactivant la révision précédente sont vérifiés ;
  aucune migration destructive n'est annulée automatiquement. La récupération ClickOnce est documentée.

**Tâches**
- [ ] Configurer approbateurs, permissions d'environnement et verrou de release.
- [ ] Promouvoir les artefacts inchangés, appliquer migrations compatibles et publier ClickOnce.
- [ ] Vérifier refus/concurrence/empreintes et répéter le rollback en environnement contrôlé.

<a id="v3-us-030"></a>
### V3-US-030 — Qualifier la version avant ouverture publique

**En tant que** responsable du produit, **je veux** une recette de bout en bout avec preuves,
**afin de** ouvrir le Shop sans dégrader la révision locale ni ignorer les risques d'exploitation.

**Sources :** AC-001 à AC-017, §6, §10.

**Critères d'acceptation**
- Consultation anonyme, compte vérifié, dépôt, installation, likes, signalement, modération,
  rôles et suppression passent de bout en bout ; non-régression WPF/SQLite/ClickOnce vérifiée.
- Tests limites exactes, concurrence, permissions, SAS, dépendances indisponibles et journaux sans secrets
  passent ; performances à 100 utilisateurs simultanés et p95 ≤ 2 s sont mesurées si ces cibles sont approuvées.
- Couverture nouvelle logique backend ≥ 80 % si seuil confirmé, avec baseline conservée ;
  disponibilité 99,5 % est instrumentée pour mesure mensuelle, pas déclarée prouvée par un seul test de charge.
- Décisions/textes approuvés, restauration, refus prod/rollback et critères source ont des preuves ;
  aucune décision bloquante n'est laissée « à confirmer » lors de l'ouverture publique.

**Tâches**
- [ ] Exécuter recette E2E et matrice d'autorisations/cas limites avec données synthétiques.
- [ ] Mesurer charge/couverture et non-régression locale ; nettoyer toutes les données de test.
- [ ] Consolider preuves, procédure d'exploitation et décision explicite d'ouverture.

## Couverture des exigences

Cette matrice indique les US responsables, sans prétendre que leurs tests ont déjà été exécutés.

| Exigences source | US responsables |
|---|---|
| REQ-001, REQ-002, REQ-004, REQ-005 | 011, 012, 013, 014, 030 |
| REQ-003 | 007, 009, 010, 017, 019, 020, 021, 022 |
| REQ-006, REQ-007, REQ-008, REQ-009 | 014, 015, 016, 017 |
| REQ-010, REQ-011, REQ-012 | 014, 018, 019, 020 |
| REQ-013, REQ-014 | 001, 004, 011, 012, 015, 016, 017 |
| REQ-015, REQ-016 | 021, 022 |
| SEC-001, SEC-002 | 006, 007, 009, 010 |
| SEC-003, SEC-004, SEC-005 | 004, 008, 010, 023 |
| SEC-006 | 009 |
| SEC-007, SEC-008 | 002, 024, 026 |
| SEC-009 | 001, 005, 006 |
| SEC-010, SEC-011 | 002, 004, 016, 017 |
| SEC-012 | 014, 016, 025 |
| SEC-013 | 005, 013, 015, 016 |
| SEC-014, SEC-015 | 003, 007, 021, 022, 025 |
| CON-001 | 012, 014, 030 |
| CON-002, CON-003, CON-004 | 001, 005 |
| GUD-001, GUD-002, GUD-003 | 001, 003, 004, 005, 006 |
| GUD-004, GUD-005, GUD-006, GUD-007 | 001, 005, 007, 025, 027, 028 |
| PIPE-001, PIPE-002, PIPE-005, PIPE-006, PIPE-008 | 027, 028, 029 |
| PIPE-003, PIPE-004, PIPE-007 | 029 |
| §3.6, §6, §10 | 001, 025, 026, 030 |
| EXT-001, EXT-002, SVC-001, SVC-002 | 005, 006, 007, 025, 027, 028, 029 |
| INF-001 à INF-006, DAT-001, DAT-002, PLT-001, PLT-002 | 003, 004, 005, 006, 014, 016, 027 |
| COM-001, COM-002 | 001, 002, 005, 007, 024, 026, 030 |

| Critères source | Vérification portée par les US |
|---|---|
| AC-001, AC-002 | 007, 009, 010, 011, 012, 019 |
| AC-003, AC-004, AC-005 | 015, 016, 017 |
| AC-006, AC-007 | 018, 019 |
| AC-008, AC-009 | 013, 014, 020, 022 |
| AC-010, AC-011 | 010, 021, 022, 023 |
| AC-012, AC-013 | 009, 012, 014, 024, 026 |
| AC-014, AC-015, AC-016 | 027, 028, 029 |
| AC-017 | 003, 011, 013, 025 |
| Recette transversale AC-001 à AC-017 | 030 |

## Fichiers de référence et emplacements d'implémentation

- [Spécification V3](../specifications/10-spec-architecture-online-package-shop.md) : règles et contrats faisant autorité.
- [Brouillon droits et confidentialité V3-US-002](../specifications/11-brouillon-droits-confidentialite-shop.md) : conditions et notice à finaliser avant l'ouverture publique.
- [Schéma JSON v1](../specifications/schemas/certif-buddy-package-v1.schema.json) : inchangé.
- [Core](../CertifBuddy.Core) : domaine, règles de validation et textes partagés existants.
- [Infrastructure](../CertifBuddy.Infrastructure) : import et transactions locales existants.
- [Desktop](../CertifBuddy.Desktop) : Shop, connexion et parcours WPF.
- [Tests](../CertifBuddy.Tests) : tests existants et non-régression.
- [Pipeline actuelle](../azure-pipelines.yml) : extension manuelle, signature et ClickOnce.
- [Décisions et estimation de V3-US-001](../specifications/10-spec-architecture-online-package-shop.md#37-décisions-v3-us-001-et-estimation-préliminaire) : choix approuvés et variante petit lancement à moins de 100 €/mois sous hypothèses.

Les chemins exacts du nouveau projet API, de ses tests et des modules Bicep seront arrêtés dans les US de socle.
Leur existence n'est pas présumée par ce backlog.
