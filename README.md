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

## Démarrage local

Dans un premier terminal, à la racine du dépôt :

```powershell
dotnet run --project src\CertifBuddy.Api\CertifBuddy.Api.csproj --launch-profile http
```

L’API est disponible sur `http://localhost:5198`. Vérifier son état avec
`http://localhost:5198/api/health`.

Dans un second terminal :

```powershell
Set-Location src\CertifBuddy.Portal
npm install
npm run dev
```

Ouvrir l’adresse locale affichée par Vite. Le serveur de développement relaie
les appels `/api` vers l’API sur le port 5198.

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

## Suite envisagée

Le jalon suivant est le socle de partage : configuration Entra, modèle de
données persistant, ressources et autorisations. La connexion à un abonnement
Azure et le choix d’un budget seront nécessaires avant tout déploiement ou
utilisation de services payants.

Le cadrage produit et les critères détaillés sont dans [specifications](./specifications/README.md).
