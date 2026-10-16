# Spécification — architecture .NET/Azure et contrats du POC

> **Type :** infrastructure, secondaire contrat API. **Principaux :** F5/F4/F2 ; **support :** F1/F3/F6.
> **Version :** 0.2, POC solo. **Décideur et exécutant :** porteur.
> **Statut :** recommandation technique, non déployée. Pas de validation d'architecture externe.
> **Score Zero-Question :** 0 question non consignée ; choix de services/modèle à vérifier lors de leur configuration.

## Guide de lecture et notation

Conception : §1/2/4 ; développement et vérifications par le porteur : §3/5/7 et annexes.
`[Validated]` = confirmé dans la conversation ; `[Assumed: verify]` = proposition au porteur ; `[Unknown: TBD]` = information à obtenir au moment indiqué. H/M/L = confiance forte/moyenne/faible ; score 3 = résultat binaire, pas test exécuté.

## 1. Résultat attendu

Le portail et l'assistant utilisent une API .NET dans Azure qui applique audiences et propriété des données, conserve les jobs lors d'un redémarrage et ne divulgue aucune progression à un autre compte. `[Validated — .NET/Azure/confidentialité ; Assumed: verify — mécanisme de jobs]`

**Vérification :** parcours Azure A/B/C, redémarrage de l'application pendant conversion et rejeu d'une réponse. **Score :** 3.

## 2. Périmètre et stack proposée

`[Assumed: verify — porteur, M, avant initialisation technique]`

| Composant | Proposition et raison | Alternative seulement si nécessaire |
|---|---|---|
| API | ASP.NET Core sur .NET LTS supporté, .NET 10 proposé | Version corrective à figer au démarrage |
| Organisation | Monolithe modulaire : catalogue, partage, conversion, bibliothèque, révision | Pas de microservices sans besoin mesuré |
| Portail | React/TypeScript strict/Vite, servi avec l'API | Pas de SSR nécessaire pour un portail interne |
| Windows | .NET/WPF, client public Clerk | React/WebView2 si la réutilisation UI devient plus importante |
| Données | EF Core/Azure SQL et Blob Storage privé | Un seul moteur relationnel |
| Conversion | Traitement de fond .NET avec jobs persistés SQL, dans le même déploiement que l'API au départ | Worker isolé si contention ou exigences de parsing l'imposent |
| IA | Modèle Azure avec sortie structurée, appelé côté backend uniquement | Pas d'agent autonome ni de fournisseur externe de repli |
| IaC | Bicep lorsque le déploiement sera automatisé | Pas d'IaC générée dans cette livraison documentaire |

.NET/Azure obligatoires, React souhaité `[Validated]`. Les recommandations ne sont pas des packages déjà installés ou une architecture déjà testée.

### Organisation du POC local

Le POC exécutable suit une architecture en couches DDD, sans prétendre
implémenter les fonctionnalités Azure cibles :

- `CertifBuddy.Domain` contient le modèle de certification.
- `CertifBuddy.Application` porte la recherche du catalogue et son abstraction
  de dépôt.
- `CertifBuddy.Infrastructure` fournit le dépôt de démonstration en mémoire.
- `CertifBuddy.Api` compose ces dépendances et expose les routes HTTP.
- Le portail regroupe page, client API, types, traductions et styles de
  catalogue sous `src/CertifBuddy.Portal/src/features/catalog`.

L’AppHost Aspire démarre l’API et le serveur Vite en local. L’URL de l’API est
fournie au proxy Vite par une référence d’endpoint Aspire ; les ports du portail
sont attribués à l’exécution. Cette topologie n’ajoute ni base de données, ni
abonnement Azure, ni ressource cloud.

### Topologie Azure minimale

1. App Service : API + fichiers statiques React + traitement de fond. Configurer le maintien d'activité nécessaire au traitement ; **ne pas supposer qu'un timer en mémoire survit à un recyclage**.
2. Azure SQL : métadonnées, ACL, likes, jobs et révisions.
3. Storage Account : conteneurs privés `sources`, `exports`, `temporary` ; pas de conteneur « sain » ou de flux de verdict antivirus.
4. Modèle Azure via Foundry/Azure OpenAI pour les conversions documentaires.
5. Identité managée pour les accès applicatifs aux services Azure ; secrets restants hors code. Logs techniques sans contenu des documents/cartes.

`[Assumed: verify — porteur, M]` Un environnement Azure de POC suffit ; développement/tests locaux avec données synthétiques. Container Apps Jobs, Storage Queue, Registry et outbox ne sont **pas des dépendances initiales**. Si un worker séparé est retenu plus tard, réviser la topologie et sa livraison plutôt qu'ajouter ces services par défaut.

**Compromis explicite :** le parseur partage les ressources et l'identité technique du backend au départ. Les limites de fichiers/temps/concurrence réduisent le risque sans constituer une isolation forte. Si une bibliothèque ne peut être bornée/arrêtée sans nuire à l'API, déplacer son traitement dans un processus ou job isolé avant d'activer ce format.

Entrée web authentifiée via HTTPS ; identité ne signifie pas réseau privé. Aucun Blob public. La fermeture réseau/VPN complète est une évolution, pas une promesse implicite du POC.

### Exclusions et dépendances

OUT : AKS, Redis, recherche vectorielle, bus distribué, API Management, multi-région, antivirus, annuaire Graph complet, homologation et signature obligatoire du desktop. Motif : pas nécessaires au parcours POC.

OUT `[depends-on: instance Clerk configurée, abonnement Azure et poste Windows — statut: configuration Clerk à effectuer ; accès Azure annoncés mais non vérifiés]`. Le porteur configure les accès nécessaires au moment des essais ; pas d'approbateurs à nommer.

## 3. Critères d'acceptation

| ID | Type | Critère | Score | Annotation |
|---|---|---|---|---|
| ARCH-01 | Dépendance | Avec instance Clerk, client web, client Windows et API configurés par le porteur, un compte invité et admis utilise ses données, tandis qu'un compte inactif est refusé | 3 | `[Validated — Clerk sur invitation ; configuration réelle à effectuer]` |
| ARCH-02 | Négatif | Jeton expiré, mauvaise signature, issuer, audience ou origine `azp` refusé ; sujet Clerk invalide non admis ; aucun secret client dans React ni Windows | 3 | `[Validated — vérifications locales par JWT signé ; configuration réelle à effectuer]` |
| ARCH-03 | Négatif | Matrice d'accès A/B/C sur chaque route : ni source restreinte, ni brouillon, paquet, export ou progression n'est accessible sans audience/propriété ; rôle maintenance ne donne pas accès aux historiques d'un autre compte | 3 | `[Validated — confidentialité/partage]` |
| ARCH-04 | Comportement | Une conversion retourne 202 et URL de suivi seulement après persistance ; redémarrer pendant un job permet reprise/échec explicite après expiration du bail ; rejeu ne crée pas deux paquets | 3 | `[Assumed: verify — durabilité]` |
| ARCH-05 | Limite | Au plus 3 tentatives et 10 min par job ; échec/expiration persistants ; panne IA n'empêche ni catalogue ni révisions existantes ; dépassement de quota refuse de nouveaux jobs IA explicitement | 3 | `[Assumed: verify — bornes]` |
| ARCH-06 | Non fonctionnel | Sous le profil PART-10, p95 lectures catalogue et acceptation de révision ≤1 s ; authentification, upload, cold start et conversion mesurés séparément | 3 | `[Assumed: verify — cible POC]` |
| ARCH-07 | Négatif | Blob anonyme inaccessible ; téléchargement passe par autorisation API courante ; aucune dépendance à un verdict de scan et aucun badge sain ; aucun document/carte/jeton dans les logs | 3 | `[Validated — sans scan ; Assumed: verify — protection]` |
| ARCH-08 | Comportement | Révoquer B fait disparaître la source des listes, totaux et tris ; interdit download/like/conversion/confirmation ; paquet confirmé de B demeure accessible à B seul | 3 | `[Validated — révocation]` |
| ARCH-09 | Comportement | `uiLanguage` persiste pour le compte ; FR/EN portail et Windows utilisent les mêmes codes fonctionnels ; les erreurs n'exposent ni clé de traduction brute ni stack technique | 3 | `[Validated — FR/EN ; Assumed: verify — contrat]` |
| ARCH-10 | Dépendance | Avant démo avec vraies données, le porteur fixe quota IA/dépense cible et durées de conservation ; démontre purge des temporaires et restauration d'un jeu SQL/Blob en conservant les ACL | 3 | `[Assumed: verify — précautions POC, pas approbation externe]` |

**Terminé :** preuves des dix critères conservées par le développeur. Pas d'engagement de disponibilité/RPO/RTO de production pour ce POC.

## 4. Contexte, données et décisions

### Exécutant et vocabulaire

Porteur = produit, développement et vérification. Un rôle applicatif de maintenance est une permission de son compte, pas un nouveau poste ni une équipe.

| Terme | Définition |
|---|---|
| Audience | Accès courant à une contribution |
| Copie personnelle | Paquet confirmé indépendant des ACL de sa source |
| Bail de job | Réservation temporaire empêchant deux traitements concurrents |
| Idempotence | Rejeu du même identifiant sans répéter son effet |
| Donnée privée | Non accessible aux autres comptes via l'application ; pas chiffrement de bout en bout contre l'exploitant |

### Modèle logique proposé

`[Assumed: verify — porteur, H, avant schéma de données]` UUID opaques, instants UTC, clés étrangères et contraintes d'unicité.

| Entité | Champs structurants | Invariants |
|---|---|---|
| User | id, identityIssuer, identitySubject, displayName, professionalEmail, status, uiLanguage | Unicité issuer/sujet Clerk ; email non clé ; langue `fr/en` |
| UserRole | userId, role | Maintenance explicite pour le porteur ; pas de rôle manager |
| Certification | id, provider, code, title, versionLabel, language, status | Catalogue commun, pas de compteur de ressources cachées |
| Contribution | id, authorId, certificationId, kind, title, description, language, status, visibility, publishedAt, rowVersion | kind set/tool/retex ; visibility private/all/selected |
| ContributionRecipient | contributionId, userId | Paire unique, compte actif même entreprise |
| SharedFile | id, contributionId, title, currentVersionId, publishedAt | Appartient à un set ; cible stable des likes |
| FileVersion | id, sharedFileId nullable, privateOwnerId nullable, blobKey, sha256, size, mediaType, provenance, rightsDeclaration, createdAt | Source partagée OU privée ; binaire immuable ; aucun `scanStatus` |
| Tool / Retex | contributionId, URL/description OU preparationContext/body | URL non récupérée côté serveur |
| FileLike / ToolLike | userId, sharedFileId OU toolContributionId, createdAt | Deux tables avec FK réelles, paire unique ; cible autorisée au moment de mutation |
| Report | id, contributionId, reporterId, category, reason, state | Signalement par lecteur autorisé ; retrait par porteur |
| ConversionJob | id, ownerId, sourceVersionId, state, parserVersion, modelVersion, promptVersion, diagnostics, attempt, leaseUntil, deadline | Job privé, reprise après bail expiré, confirmation unique |
| DraftCard | id, jobId, contenu, language, tags, locator, excerpt, answerOrigin, approvalState | Non révisable ; original inaccessible → lecture bloquée |
| Deck / DeckVersion | id, ownerId, certificationId, sourceVersionId nullable, sourceSnapshot, status, activeVersionId, progressGeneration / versionId, createdAt | Copie privée ; snapshot minimal pour survivre au retrait source |
| CardVersion | id, deckVersionId, logicalCardId, revision, type, contenu, language, tags, provenance | Contenu immuable ; correction → version neuve |
| StudySettings | userId, timeZone, days, windows, quotas, selectedDecks, pauseUntil, rowVersion | Privé, validation des bornes |
| ReviewState | userId, cardVersionId, progressGeneration, level, dueAtUtc, count, rowVersion | Paire user/carte/génération unique |
| ReviewEvent | id, reviewEventId, userId, cardVersionId, progressGeneration, grade, selectedChoiceIds, acceptedAtUtc, algorithmVersion | user/reviewEventId unique, événement immuable |
| DeviceLease / PromptReservation | userId, deviceId, expiresAt / id, cardId, status, expiresAt | Un assistant actif, quotas réservés |
| ExportJob | id, ownerId, kind, deckVersionId nullable, status, blobKey, expiresAt | JSON de cartes ou export personnel distinct, téléchargement privé |
| DeletionRequest | id, ownerId, state, requestedAt, completedAt | Suivi de suppression accessible au demandeur jusqu'à achèvement |

Supprimer une source ne supprime pas en cascade les Deck/CardVersion : garder un snapshot de provenance et rendre nullable la référence physique si purge. Ne pas garder un binaire source indéfiniment uniquement parce qu'il a produit un paquet.

### Autorisations

`[Assumed: verify — porteur, H]`

- `CanReadContribution` : compte actif admis ET (auteur OU (contribution publiée ET (visibilité all OU (visibilité selected ET destinataire courant)))). Brouillon réservé à l'auteur.
- Retrait : l'auteur garde uniquement les métadonnées nécessaires à la gestion ; lecture de fichier, like, conversion et confirmation sont bloqués pour tous tant que la contribution n'est pas republiée. Utiliser un contrôle d'action distinct du simple droit de lire les métadonnées.
- Un rôle maintenance permet gestion catalogue et retrait d'une contribution signalée, **sans contourner les audiences pour lire son fichier ni accéder aux cartes/statistiques d'autrui**.
- Chaque liste applique l'audience avant comptage/tri/pagination. Une liste à popularité ne constitue pas un index parallèle public.
- Chaque accès fichier utilise l'audience **courante**, même pour une ancienne version. Mutation du like vérifie accès et cible ; compteur n'inclut que les likes encore éligibles.
- Changement d'audience et confirmation d'une conversion sont sérialisés sur la contribution : un retrait commis avant confirmation fait échouer celle-ci. Pas de contrôle seulement à l'enqueue.
- Deck, brouillon, job, export et événements privés : propriétaire issu du jeton, jamais un `userId` arbitraire du client.
- Provenance exportée est déclarative : réimport ne recrée pas un droit d'accès à la source.
- Catalogue de comptes minimal pour le partage : comptes actifs inscrits ; pas de droit Graph administrateur nécessaire pour cette proposition.

### Identité et localisation

Clerk est le fournisseur d'identité des comptes utilisateurs, distinct d'Entra ID qui reste réservé à l'accès aux ressources Azure. Le portail et l'API utilisent des clients publics ; le portail acquiert un JWT du modèle `certif-buddy-api`. L'API valide la signature via le JWKS Clerk, l'issuer, l'audience, l'expiration, l'algorithme et l'origine `azp`. Aucun secret Clerk n'est embarqué. Admission POC : instance Clerk en mode Invite-only ; à la première requête authentifiée, l'API enregistre le sujet Clerk immuable, puis vérifie le statut actif à chaque requête. `[Validated — fournisseur et mode d'accès ; configuration réelle de l'instance à effectuer]`

La révocation d'ACL applicative est immédiate pour les nouvelles requêtes après commit ; ne pas confondre avec l'expiration/révocation d'un jeton Clerk autonome. Téléchargement déjà en cours non rappelable.

Libellés FR/EN côté clients, erreurs API à codes stables et messages localisés via `Accept-Language` (`fr/en`, défaut en). Profil `uiLanguage` partagé ; langue du contenu séparée. Champs libres jamais traduits automatiquement.

### Coût, données et confidentialité technique

`[Unknown: TBD — porteur, avant provisionnement payant/premier appel IA]` Région, modèle/version/type de déploiement, quotas et budget cible. Pas de prix inventé ni d'estimation d'effort engagée.

Comparer App Service/SQL provisionné ou serverless avec minimums et démarrages réels ; pas de promesse de gratuité. Les alertes budgétaires ne coupent pas les dépenses. Plafonds applicatifs proposés : concurrence conversion 1 initialement, 10 conversions/utilisateur/jour, tokens bornés par job et jour, refus explicite à épuisement.

Vérifier résidence d'inférence selon déploiement régional/Data Zone/Global et conservation fournisseur ; « Azure » ne signifie pas automatiquement « aucune conservation/hors région impossible ». Les vrais documents ne partent pas vers le modèle avant cette vérification par le porteur.

Le développeur peut avoir des accès techniques étendus ; aucune route métier ne leur correspond. Pas de promesse d'illisibilité par l'exploitant. Rétention proposée dans le [registre](06-decisions-et-questions.md).

## 5. Conditions d'échec

| Type | Signal | Action du porteur | Gravité |
|---|---|---|---|
| Autorisation | C obtient une source restreinte ou une carte de B | Suspendre le parcours fautif, corriger contrôle commun et rejouer toutes les routes | Critique |
| Intégration | Service/région/quota indisponible | Ajuster le choix Azure ; conserver branches structurées, pas d'ouverture anonyme des données | Majeure |
| Données | Redémarrage perd un job ou duplique un paquet | Corriger réservation/persistance/idempotence avant reprise | Critique |
| Processus | Parseur sature l'API ou dépasse sa borne d'arrêt | Désactiver le format concerné, déplacer vers exécution isolée et retester | Majeure |
| Données | Restauration rend des sources privées publiques | Ne pas réouvrir la démo avant correction et restauration rejouée | Critique |

**Pire interprétation :** authentifié n'est pas autorisé ; traitement en arrière-plan n'est pas durable par magie ; avertissement n'est pas antivirus.

## 6. Audit d'ambiguïté

| Question | Résolution |
|---|---|
| Qui décide de l'architecture ? | Le porteur seul ; choix proposés, pas comité |
| Queue et worker obligatoires ? | Non ; SQL durable initialement, séparation conditionnelle |
| Où stocker likes/audiences/langue ? | Modèle §4 et contrats annexe |
| Quel budget/modèle/région ? | `[Unknown: TBD — porteur, avant création payante/appel IA]` |

**Score :** 0 question non consignée ; faisabilité Azure à démontrer, pas supposée.

## 7. Conseils d'implémentation et exploitation POC

- Persister un job dans la transaction d'acceptation puis le réclamer atomiquement par bail SQL. Reprise des baux expirés, tentatives bornées et publication/confirmation transactionnelles ; pas de fire-and-forget non persisté.
- Upload streamé vers blob privé temporaire ; publication seulement après contrôles techniques et déclaration de droits, **sans scan**. Nettoyer les uploads incomplets.
- Borner CPU/mémoire/temps et décompression ; aucun lancement de macro/script. Annulation coopérative seule insuffisante si une bibliothèque peut bloquer indéfiniment : isoler ce parseur.
- Sortie IA à schéma fermé, localisateurs vérifiés ; conserver version parseur/prompt/modèle. Un document est une donnée non fiable, pas une instruction pour l'agent.
- Tests ciblés .NET/React, contrats API et matrice d'autorisation avant démo. Sauvegarde avant migration destructive ; restaurer SQL/Blob de façon cohérente.
- Journaliser codes/IDs/durées/erreurs techniques sans texte source ni résultat personnel. Le porteur exploite le POC ; pas d'astreinte/SLA d'entreprise.

Jalons : base identité/partage → cartes structurées → IA → assistant. Risques : coût plan App Service (M/M), parseurs dans API (M/H), oubli ACL (M/H).

## Tensions ouvertes

Simplicité contre isolation : colocalisation initiale explicitement proposée ; le porteur sépare le worker avant activation d'un parseur non bornable. Confidentialité métier contre accès technique : pas de tableau RH, pas de promesse de chiffrement bout en bout. Ces compromis ne sont pas des approbations de production.

## Registre d'hypothèses

| Hypothèse | Confiance | Invalidation |
|---|---|---|
| Monolithe et faible concurrence suffisent `[Assumed: verify]` | M | Latence dégradée pendant conversion |
| Modèle disponible dans région retenue `[Assumed: verify]` | L | Quota/capacité absents, à vérifier avant expérimentation |
| Comptes inscrits suffisent au partage `[Assumed: verify]` | H | Besoin de destinataires avant première connexion |

`[ASSUMPTION-HEAVY — capacité modèle non vérifiée ; pas de promesse de disponibilité IA.]`

## Auto-critique contradictoire

1. **Application unique :** recyclage ou crash parseur peut toucher l'API ; simuler ces pannes avant de valider la colocalisation.
2. **ACL sur plusieurs chemins :** filtrer la liste ne suffit pas ; tester anciennes versions, likes, exports et confirmation concurrente.
3. **Coût caché :** un petit volume ne rend pas gratuits App Service/SQL/IA ; comparer consommation réelle et enveloppe définie par le porteur.

## Déclencheurs de révision

1. Contention ou parseur non bornable → worker isolé et topologie §2.
2. Dépassement du POC mono-entreprise → identité/ACL/résidence à respécifier.
3. Diffusion élargie ou besoin de SLA → scan, distribution signée, reprise et exploitation à dimensionner.

## Annexe A — contrats API proposés

`[Assumed: verify — porteur, H]` Table de conception, **pas un OpenAPI déjà livré**. Matérialiser schémas et erreurs pendant l'implémentation avant intégration des clients.

### Conventions

Racine `/api/v1`, JSON UTF-8, UUID, UTC ISO 8601. Pagination : `items`, `nextCursor`, limite 1–100 (défaut 20), audience filtrée avant total/tri. Tri de popularité défini dans le [partage](01-partage-certifications.md) ; compteur vivant, pas de snapshot garanti si des likes changent entre deux pages.

Mutations avec concurrence : ETag/If-Match, 428 absent et 412 obsolète. Créations rejouables : `Idempotency-Key`, utilisateur/opération, conservation proposée 7 jours ; même clé/payload = même résultat, payload différent =409. Réponse de révision dédupliquée par `reviewEventId` pendant sa rétention, avant contrôle d'état concurrent.

Likes par PUT/DELETE naturellement idempotents ; doublons ne créent pas de nouvelle ligne. Erreurs Problem Details : `status`, `code`, `traceId`, erreurs de champs, texte localisé sans stack.

400 invalide ; 401 authentification ; 403 opération interdite sur ressource visible ; 404 absent **ou invisible** ; 409 état métier ; 413 taille ; 415 format ; 422 contenu inexploitable ; 429 quota avec délai ; 503 service indisponible. Codes stables : `source_access_revoked`, `unsupported_schema_version`, `conversion_expired`, `review_conflict`, `quota_exceeded`.

Téléchargement streamé par API après contrôle courant, `attachment`, pas d'URL publique/permanente ; données privées avec `Cache-Control: no-store`.

### Profil, catalogue et partage

| Route | Contrat et autorisation |
|---|---|
| `GET /me`, `PATCH /me/preferences` | Profil, `uiLanguage` fr/en, rôles ; compte courant |
| `GET /users?query=` | Nom/adresse/ID des comptes actifs inscrits, paginés ; compte admis ; pas d'autres données |
| `GET /certifications`, `GET /certifications/{id}` | Catalogue commun filtrable q/provider/language/status |
| `POST /certifications`, `PATCH /certifications/{id}` | Maintenance par compte du porteur |
| `GET /certifications/{id}/contributions?kind=&sort=` | Contributions accessibles ; tri populaire pour outils ; pas de compteur set agrégé |
| `GET /certifications/{id}/files?sort=popular` | Fichiers logiques accessibles, `likeCount/likedByMe` et version courante ; tri récent également |
| `POST /contributions` | kind, certification, contenu, langue ; brouillon privé auteur |
| `GET /contributions/{id}`, `PATCH /contributions/{id}` | Lecture si autorisé ; édition auteur |
| `GET /contributions/{id}/sharing`, `PUT /contributions/{id}/sharing` | visibility et recipientIds ; auteur seul, ETag ; changement atomique |
| `POST /contributions/{id}/files` | Nouveau fichier logique + première version ; auteur, multipart/provenance/droits |
| `POST /files/{id}/versions` | Nouvelle version binaire ; auteur ; nouvelle version courante explicite dans réponse |
| `GET /files/{id}`, `GET /files/{id}/versions/{versionId}/content` | Audience courante requise, y compris ancienne version ; `not_scanned` informatif constant |
| `GET /files/{id}/versions` | Versions du fichier logique accessibles selon audience courante, sans contourner un retrait |
| `GET /file-versions/{id}`, `GET /file-versions/{id}/content` | Métadonnées/binaire d'une version ; audience et état courant si partagée, propriétaire si dépôt privé ; mêmes contrôles que via fichier logique |
| `PUT /files/{id}/like`, `DELETE /files/{id}/like` | Lecteur éligible non auteur ; 200 likeCount/likedByMe |
| `PUT /contributions/{id}/like`, `DELETE /contributions/{id}/like` | Idem, outil uniquement ; mauvais type →400 |
| `POST /contributions/{id}/publish` | Auteur ; champs/contrôles/droits, sans scan ; 200 ou 409 incomplet |
| `POST /contributions/{id}/withdraw` | Auteur ou porteur maintenance ; aucun rappel des copies |
| `POST /contributions/{id}/reports`, `GET /me/reports` | Signaler si lecteur ; suivre ses propres signalements |
| `GET /maintenance/reports`, `PATCH /maintenance/reports/{id}` | Porteur ; motif/état/IDs nécessaires au retrait, pas de contournement d'audience pour lire le fichier |

### Bibliothèque et conversion

| Route | Contrat et autorisation |
|---|---|
| `POST /me/files` | Upload privé avec mêmes bornes/avertissements |
| `POST /me/conversions` | sourceFileVersionId/options ; 202 id/status/statusUrl après persistance |
| `GET /me/conversions`, `GET /me/conversions/{id}` | Propriétaire, état/bilan ; si accès source perdu, aucun extrait et statut public d'échec |
| `POST /me/conversions/{id}/cancel` | Propriétaire ; 409 si déjà confirmé |
| `GET /me/conversions/{id}/cards`, `PATCH /me/conversions/{id}/cards/{cardId}` | Propriétaire ET source accessible ; candidats/contenu/approbation/exclusion |
| `POST /me/conversions/{id}/validate` | Confirmation transactionnelle + contrôle ACL courant + ≥1 carte complète approuvée ; 201 DeckVersion, unique par job |
| `GET /me/decks`, `GET /me/decks/{id}` | Paquets du propriétaire, indépendants de l'accès actuel source |
| `PATCH /me/decks/{id}/cards/{cardId}` | Nouvelle CardVersion ; propriétaire, progression non transférée |
| `DELETE /me/decks/{id}` | Retrait de sélection immédiat puis purge selon rétention |
| `POST /me/decks/{id}/reset-progress` | Confirmation + version ; nouvelle progressGeneration, anciens événements exclus du tableau courant |
| `POST /me/decks/{id}/exports` | `format: "certif-buddy-json"`, paquet confirmé ; 202 job |
| `GET /me/exports/{id}`, `GET /me/exports/{id}/content` | Propriétaire, avant expiration ; JSON sans historique/ACL/identités |

### Révisions et données personnelles

| Route | Contrat et autorisation |
|---|---|
| `GET /me/study-settings`, `PUT /me/study-settings` | Jours/fuseau/plages/quotas/paquets/pause, ETag |
| `POST /me/device-lease`, `PUT /me/device-lease`, `DELETE /me/device-lease` | Acquisition/renouvellement/libération ; 409 si autre appareil actif |
| `POST /me/prompts` | Bail et autorisation d'affichage ; 201 réservation/carte ou 204 si aucune |
| `POST /me/prompts/{id}/displayed`, `POST /me/prompts/{id}/dismiss` | Accusés idempotents, consommation quota ou ignorer/reporter sans note |
| `POST /me/review-sessions`, `POST /me/review-sessions/{id}/next` | Session manuelle, hors quota d'interruptions ; 200 carte ou 204 fin |
| `POST /me/review-events` | reviewEventId, prompt/session, cardVersionId, génération/version attendue, grade/choix ; un effet, 409 conflit |
| `GET /me/reviews`, `GET /me/progress?deckId=&from=&to=` | Données personnelles uniquement, période/fuseau renvoyés |
| `POST /me/data-exports`, `GET /me/data-exports/{id}`, `GET /me/data-exports/{id}/content` | Export personnel avec historique distinct du JSON de cartes ; 202, suivi, téléchargement privé |
| `DELETE /me`, `GET /me/deletion-requests/{id}` | Demande confirmée 202 et suivi privé ; accès limité au suivi jusqu'à achèvement de purge/désactivation |

Indicateurs : nouvelle = aucun événement sur version active/génération courante ; vue = ≥1 événement accepté ; due = dueAtUtc ≤ instant serveur ; évaluations = événements dans `[from,to[`. Résultat QCM = exacts/soumissions QCM, distinct de l'autoévaluation. Affichage/ignorance ne sont pas des évaluations.

La réponse peut être fournie avec la carte : « révéler » est une règle UI, pas une protection antifraude d'examen. Correction QCM et échéances restent calculées côté serveur.

## Annexe B — références techniques

Références consultées pour le cadrage initial le 15/10/2026 ; vérifier versions/capacités avant implémentation si plus de 30 jours se sont écoulés.

- [WPF et Windows](https://learn.microsoft.com/dotnet/desktop/wpf/overview/).
- [Clerk : JWT templates](https://clerk.com/docs/backend-requests/making/jwt-templates).
- [Confidentialité et traitement des modèles Azure](https://learn.microsoft.com/azure/foundry/responsible-ai/openai/data-privacy).
- [SQL serverless : auto-pause et reprise](https://learn.microsoft.com/azure/azure-sql/database/serverless-tier-auto-pause-resume?view=azuresql).
- [Container Apps Jobs, seulement si séparation nécessaire](https://learn.microsoft.com/azure/container-apps/jobs).

Ces références ne prouvent ni coût, ni disponibilité régionale, ni comportement déjà testé du POC.
