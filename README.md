# Certif Buddy

Première version exécutable du POC : un catalogue de démonstration bilingue
(français/anglais), servi par une API ASP.NET Core et un portail React.

> **Périmètre actuel :** les certifications sont des données d’exemple en
> mémoire. L’API propose un profil et une bibliothèque personnelle de paquets de
> cartes, persistés en SQLite pour le développement. Le portail et l’API utilisent
> désormais Entra ID mono-tenant (à configurer). Le partage, les fichiers, les
> likes, la persistance Azure, les conversions
> PDF/DOCX avec IA et l’assistant Windows ne sont pas encore implémentés.
> Cette version ne doit pas être utilisée pour partager de vraies ressources.

## Prérequis

- .NET SDK 10
- Node.js 22.12 ou version ultérieure
- npm
- Aspire CLI

## Démarrage avec Aspire

Configurer d’abord Entra ID comme indiqué ci-dessous. Les variables définies
dans le même terminal que `aspire start` sont transmises à l’API. Sans
configuration en Development, seuls la santé et le diagnostic de configuration
sont disponibles : aucune identité de démonstration ne permet de contourner la
connexion.

Depuis la racine du dépôt :

```powershell
aspire start
aspire wait api
aspire wait portal
```

Aspire démarre l’API et le portail Vite, puis affiche l’adresse du dashboard.
Les URL des ressources sont visibles dans le dashboard ou avec
`aspire describe`. Le portail reçoit automatiquement l’URL de l’API pour son
proxy `/api`.

Arrêter l’application avec :

```powershell
aspire stop
```

## Démarrage manuel

L’API et Vite peuvent toujours être lancés séparément. Dans deux terminaux,
depuis la racine du dépôt :

```powershell
dotnet run --project src\CertifBuddy.Api\CertifBuddy.Api.csproj --launch-profile http
```

```powershell
Set-Location src\CertifBuddy.Portal
npm install
npm run dev
```

En mode manuel, l’API écoute sur `http://localhost:5198` et le proxy Vite
utilise cette adresse par défaut. L’API expose son état sur
`http://localhost:5198/api/health`.

## Vérification

Depuis la racine du dépôt :

```powershell
dotnet test tests\CertifBuddy.Api.Tests\CertifBuddy.Api.Tests.csproj
dotnet build src\CertifBuddy.Api\CertifBuddy.Api.csproj
Set-Location src\CertifBuddy.Portal
npm run build
npm run lint
npm test
```

## Fonctionnalités de cette version

- Recherche dans le nom, le code, l’organisme et la version.
- Filtres par organisme, langue du contenu et statut.
- Bascule de l’interface français/anglais, initialisée selon la langue du
  navigateur.
- États de chargement, d’erreur avec nouvelle tentative et de recherche vide.
- API `GET /api/certifications` et `GET /api/health`.
- Profil local et bibliothèque personnelle : import JSON v1, liste/lecture,
  confirmation explicite des cartes, export JSON v1 des paquets confirmés et
  suppression du paquet.
- Import structuré CSV UTF-8 et XLSX : aperçu des colonnes et des premières
  lignes, sélection du séparateur/feuille/ligne d’en-tête, mapping Basic/QCM,
  diagnostics par ligne et création atomique d’un brouillon sans approbation
  automatique. Les formules XLSX doivent être remplacées par leurs valeurs ;
  elles ne sont jamais exécutées.

Les filtres API acceptent `search`, `provider`, `language` (`fr` ou `en`) et
`status` (`active` ou `outdated`). Les valeurs de langue ou de statut inconnues
sont rejetées avec une erreur HTTP 400.

### Connexion Entra ID — première sous-tâche P0

Créer deux inscriptions d’application **mono-tenant distinctes** :

1. **API** : exposer `api://<client-id-api>/access_as_user` ; demander des
   jetons d’accès v2 (`api.requestedAccessTokenVersion: 2`) et ajouter la
   revendication optionnelle **`acct` aux access tokens**, pas seulement aux
   ID tokens. `acct=0` identifie un membre ; un invité (`1`) ou un jeton sans
   cette revendication est refusé.
2. **Portail SPA** : déclarer l’origine exacte du portail comme URI de
   redirection SPA, par exemple `http://localhost:5173` pour Vite lancé sur ce
   port, puis l’origine HTTPS App Service. Autoriser la permission déléguée
   `access_as_user` de l’API et accorder le consentement nécessaire dans le
   tenant. Utiliser code d’autorisation + PKCE, **sans secret ni flux implicite**.
   Avec Aspire, enregistrer l’origine effectivement affichée ; un changement
   de port nécessite une URI correspondante dans Entra.

Configurer l’API avant son lancement (identifiants publics, pas des secrets) :

```powershell
$env:Entra__TenantId = '<tenant-guid>'
$env:Entra__ApiClientId = '<client-id-api-guid>'
$env:Entra__PortalClientId = '<client-id-spa-guid>'
```

Lancer ensuite `aspire start` depuis ce terminal ; `apphost.cs` transmet ces
valeurs à l’API Aspire. Après une modification, arrêter puis redémarrer Aspire.
Le scope court est `access_as_user` par défaut (`Entra__RequiredScope` pour
le changer, avec adaptation de l’inscription API). Le portail obtient ces
identifiants publics via `GET /api/auth/config` ; aucun jeton ni secret n’est
renvoyé par cette route. MSAL conserve sa session dans le stockage de session
du navigateur, acquiert un access token de l’API et l’envoie uniquement à
`/api/`. Connexion, refus, erreur et déconnexion sont affichés en FR/EN.
L’autorité fournie à MSAL est `https://login.microsoftonline.com/<tenant-guid>`
(sans `/v2.0`) ; l’API, elle, valide l’émetteur v2
`https://login.microsoftonline.com/<tenant-guid>/v2.0`.

Toutes les routes métier, catalogue compris, exigent un access token signé,
non expiré, du bon issuer/tenant et de la bonne audience, avec le scope délégué
requis. Les ID tokens, invités et appels applicatifs sans utilisateur sont
refusés. L’en-tête `X-Demo-User-ID` n’est plus utilisé, même en développement.
L’identité personnelle est la paire immuable `tenantId:oid`, jamais un email
ou un identifiant fourni par la requête. Les données des anciens utilisateurs
de démonstration ne sont pas réaffectées automatiquement à un vrai compte.

Un membre est enregistré dans `UserAccounts` à sa première requête autorisée.
La colonne `IsActive` est vérifiée en base à **chaque requête**, sans cache.
Pour désactiver un compte, l’exploitant autorisé met cette colonne à faux ;
ne pas supprimer cette ligne, ce qui permettrait une réinscription. Il n’existe
pas de route permettant à un utilisateur de modifier son admission.
La désactivation dans Entra elle-même reste soumise à la durée de validité de
ses jetons ; ce n’est pas une révocation instantanée d’un JWT déjà émis.

La policy `Maintenance` exige en plus le rôle applicatif Entra `Maintenance`
(à déclarer et affecter explicitement pour les futures opérations de P1).
Elle ne donne aucun passe-droit sur les profils, paquets ou exports d’autrui.
Aucune route de maintenance de catalogue n’est ajoutée à ce stade.
Les réponses API portent `Cache-Control: no-store` ; les refus d’authentification
utilisent des codes stables et des messages FR/EN sans détail de jeton.

Sans configuration en Development, `/api/auth/config` retourne 503 et les
routes métier 401. Une configuration partielle ou une absence de configuration
hors Development empêche le démarrage. La base SQLite est créée dans le
répertoire de l’API sous `certifbuddy-userdata.db` (ou configurée via
`ConnectionStrings:UserData`) ; les migrations locales incluent les comptes.
**La bascule Azure SQL/Blob et la gouvernance restent les sous-tâches P0
suivantes : cette étape d’authentification ne rend pas l’application prête
pour des données personnelles réelles ni pour la production.**

Les tests HTTP utilisent de vrais JWT synthétiques signés et une base isolée :
signatures, expiration, issuer, audience, tenant, scope, invités, désactivation,
concurrence d’inscription et isolation A/B/C, y compris avec le rôle maintenance.
Ils ne remplacent pas un essai de connexion réel dans le tenant Entra, qui reste
à réaliser après configuration des inscriptions et des URI.

Références :
[revendications optionnelles Entra](https://learn.microsoft.com/entra/identity-platform/optional-claims-reference),
[validation des revendications](https://learn.microsoft.com/entra/identity-platform/claims-validation),
[MSAL Browser](https://learn.microsoft.com/entra/msal/javascript/browser/initialization).

La bibliothèque personnelle expose `POST /api/me/decks/import` (JSON v1),
`POST /api/me/decks/import/tabular/preview` et
`POST /api/me/decks/import/tabular` (CSV/XLSX multipart),
`GET /api/me/decks`, `GET /api/me/decks/{id}`,
`POST /api/me/decks/{id}/confirm`, `GET /api/me/decks/{id}/export` et
`DELETE /api/me/decks/{id}`. L’import JSON est limité à 20 Mio et suit le
contrat strict `certif-buddy` v1 décrit dans
[`specifications/02-conversion-flashcards.md`](./specifications/02-conversion-flashcards.md) :
propriétés inconnues ou répétées refusées, 1 à 2 000 cartes, Basic/QCM,
titre de 1 à 200 caractères, langue, tags et provenance validés. Les identifiants de cartes sont générés par
le serveur ; une importation crée toujours un brouillon dont les cartes ne sont
pas approuvées. La confirmation reçoit les IDs des cartes approuvées et exclues
explicitement ; au moins une carte complète et approuvée doit rester incluse.
L’export ne contient que les cartes incluses d’un paquet confirmé, sans identité,
IDs de cartes, ni progression. Il renvoie directement le JSON ; les exports
persistants et asynchrones ne sont pas encore implémentés.

Pour les imports tabulaires, envoyer le fichier dans le champ multipart `file`.
L’aperçu et l’import acceptent aussi `delimiter` (CSV : `,`, `;`, tabulation ou
`|`), `headerRowNumber` (à partir de 1) et `sheetName` (XLSX). L’import requiert
`title` et un champ `mapping` contenant un objet JSON avec des index de colonnes
à base zéro (`frontColumnIndex`, `backColumnIndex`, `typeColumnIndex`,
`choicesColumnIndex`, `correctChoiceIdsColumnIndex`, `explanationColumnIndex`,
`languageColumnIndex`, `tagsColumnIndex`) et `defaultLanguage` (`fr` ou `en`).
Les cellules `choices`, `correctChoiceIds` et `tags` doivent contenir des
tableaux JSON. Les fichiers sont limités à 20 Mio, 2 000 lignes candidates et
1 024 colonnes ; les XLSX sont également limités à 100 Mio décompressés et
5 000 entrées d’archive. Une erreur sur une ligne rejette l’import entier ;
aucun paquet partiel n’est persisté.

## Organisation du code

- Backend en couches DDD : `CertifBuddy.Domain` porte le modèle,
  `CertifBuddy.Application` les cas d’usage et abstractions,
  `CertifBuddy.Infrastructure` le catalogue en mémoire et les dépôts SQLite
  personnels, et `CertifBuddy.Api` les routes HTTP et la composition.
- Frontend feature-first : la fonctionnalité catalogue, son API, ses types,
  traductions, styles et page sont regroupés sous
  `src\CertifBuddy.Portal\src\features\catalog`.
- `apphost.cs` orchestre l’API et Vite pour le développement local. Aucune
  base de données ni ressource cloud n’est nécessaire à ce stade.

## Suite envisagée

Le jalon en cours est P0 : l’authentification est implémentée localement ;
restent la persistance Azure et la gestion des données avant le partage.
La connexion à un abonnement
Azure et le choix d’un budget seront nécessaires avant tout déploiement ou
utilisation de services payants.

Le cadrage produit et les critères détaillés sont dans [specifications](./specifications/README.md).

## Infrastructure et livraison Azure

Le socle Bicep et le pipeline GitHub Actions sont décrits dans
[infra/README.md](./infra/README.md). Les PR vérifient les tests .NET, le lint
et le build du portail, ainsi que la compilation Bicep. Après fusion sur
`main`, le pipeline déploie automatiquement vers Azure App Service après un
`what-if`. Configure les SKU, la région et l'identité OIDC de l'environnement
GitHub `production` après avoir fixé le budget.

Le workflow n'a pas été lancé contre Azure. Le catalogue utilise toujours des
données en mémoire ; SQL et Blob Storage sont des fondations non encore
consommées par l'application.
