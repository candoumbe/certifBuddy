# Certif Buddy

Première version exécutable du POC : un catalogue de démonstration bilingue
(français/anglais), servi par une API ASP.NET Core et un portail React.

> **Périmètre actuel :** les certifications sont des données d’exemple en
> mémoire. L’authentification Entra ID, les comptes, le partage, les fichiers,
> les likes, la persistance Azure, la conversion en cartes et l’assistant
> Windows ne sont pas encore implémentés. Cette version ne doit pas être
> utilisée pour partager de vraies ressources.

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

Les filtres API acceptent `search`, `provider`, `language` (`fr` ou `en`) et
`status` (`active` ou `outdated`). Les valeurs de langue ou de statut inconnues
sont rejetées avec une erreur HTTP 400.

## Organisation du code

- Backend en couches DDD : `CertifBuddy.Domain` porte le modèle,
  `CertifBuddy.Application` les cas d’usage et abstractions,
  `CertifBuddy.Infrastructure` le catalogue en mémoire et
  `CertifBuddy.Api` les routes HTTP et la composition.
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
