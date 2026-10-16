# Certif Buddy

Première version exécutable du POC : un catalogue de démonstration bilingue
(français/anglais), servi par une API ASP.NET Core et un portail React.

> **Périmètre actuel :** les certifications sont des données d’exemple en
> mémoire. L’API propose un profil et une bibliothèque personnelle de paquets de
> cartes, persistés en SQLite pour le développement. L’authentification Entra
> ID, le partage, les fichiers, les likes, la persistance Azure, les conversions
> PDF/DOCX avec IA et l’assistant Windows ne sont pas encore implémentés.
> Cette version ne doit pas être utilisée pour partager de vraies ressources.

## Prérequis

- .NET SDK 10
- Node.js 22.12 ou version ultérieure
- npm
- Aspire CLI

## Démarrage avec Aspire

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

En environnement `Development`, `GET` et `PUT /api/me/profile` utilisent
l’en-tête temporaire `X-Demo-User-ID` pour isoler les profils de test. Cet
en-tête est ignoré hors développement ; les routes personnelles répondent alors
HTTP 401 tant que l’authentification n’est pas intégrée. La base SQLite est
créée dans le répertoire de l’API sous `certifbuddy-userdata.db` (ou configurée
via `ConnectionStrings:UserData`) et n’est pas destinée à la production.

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

Le jalon suivant est le socle de partage : configuration Entra, modèle de
données persistant, ressources et autorisations. La connexion à un abonnement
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

Le workflow n'a pas été lancé contre Azure. Le POC utilise toujours des
données en mémoire ; SQL et Blob Storage sont des fondations non encore
consommées par l'application.
