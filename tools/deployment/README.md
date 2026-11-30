# Publication manuelle ClickOnce avec Azure DevOps

La pipeline [azure-pipelines.yml](../../azure-pipelines.yml) compile et signe
CertifBuddy Windows x64, execute les tests, conserve la publication comme artefact,
puis deploie vers `https://certifbuddy.blob.core.windows.net/certifbuddy/`.
Elle ne se declenche ni sur un commit ni sur une pull request.

Le profil [ClickOnce.CI.pubxml](../../CertifBuddy.Desktop/Properties/PublishProfiles/ClickOnce.CI.pubxml)
est independant du profil local Visual Studio : aucun chemin de votre PC ni cle
privee n'est necessaire dans Git. Ne modifiez pas les fichiers apres signature.

Les deux profils ClickOnce (local Visual Studio et CI) definissent le nom affiche
**Certif Buddy** (`ProductName`) et creent un raccourci sur le bureau
(`CreateDesktopShortcut`), avec l'icone de l'application. Le nom technique
`CertifBuddy.Desktop` reste inchange pour conserver l'identite des mises a jour.
Ces parametres prennent effet apres publication et installation de la nouvelle
version. Verifiez sur une installation Windows le nom affiche et le lancement
depuis le raccourci du bureau.

## 1. Retrouver et exporter le certificat existant

Sur le PC et sous le compte Windows ayant realise la derniere publication :

1. Dans Visual Studio, ouvrez le profil ClickOnce utilise et la configuration de
   signature. Notez l'empreinte du certificat selectionne.
2. Verifiez qu'il s'agit du certificat de la version actuellement disponible :
   telechargez le manifeste `.application` public et inspectez son certificat
   `X509Certificate`. En cas de doute, utilisez PowerShell pour afficher son
   empreinte et sa date d'expiration :

   ```powershell
   $url = 'https://certifbuddy.blob.core.windows.net/certifbuddy/CertifBuddy.Desktop.application'
   $manifest = Invoke-RestMethod -Uri $url
   if ($manifest -isnot [xml]) { $manifest = [xml]$manifest }
   $node = $manifest.SelectSingleNode("//*[local-name()='X509Certificate']")
   $certificate = [Security.Cryptography.X509Certificates.X509Certificate2]::new(
       [Convert]::FromBase64String($node.InnerText))
   $certificate | Select-Object Subject, Thumbprint, NotAfter
   ```

3. Ouvrez `Win + R`, saisissez `certmgr.msc`, puis **Personnel > Certificats**.
4. Retrouvez le certificat avec cette empreinte, puis **clic droit > Toutes les
   taches > Exporter**.
5. Selectionnez **Oui, exporter la cle privee**, puis **PFX / PKCS #12**.
6. Protegez le fichier avec un mot de passe fort, puis enregistrez-le sous le nom
   `certifbuddy-clickonce.pfx`, hors du depot.

Si l'export de la cle privee est indisponible, retrouvez le PFX d'origine ou
realisez l'export sur le bon PC/compte Windows. Le manifeste public ne contient
PAS la cle privee : il ne permet pas de recreer un PFX de signature.

La publication locale examinee le 27 octobre 2026 contenait un certificat
expirant le **3 novembre 2026**. Verifiez le certificat reellement deploye et
preparez son renouvellement avant expiration. Ne generez pas automatiquement un
nouveau certificat a chaque execution. Un changement de cle demande une strategie
de migration et une verification sur les installations existantes ; la pipeline
refuse volontairement un changement de `publicKeyToken`.

## 2. Configurer Azure DevOps une seule fois

### Depot et agent

Poussez les fichiers de cette modification dans votre depot, sans certificat ni
mot de passe. Azure DevOps peut lire un depot GitHub via une connexion autorisee.
L'agent est un **Managed DevOps Pool** Azure (`certifbuddy-mdp`) utilisant l'image
Azure Pipelines `windows-2025-g2` (Windows Server 2025 + Visual Studio 2026) ;
la pipeline installe explicitement un SDK .NET 10 stable. Aucun parallelisme
Microsoft-hosted n'est requis : le pool consomme le job self-hosted gratuit
d'un projet prive. Un agent Linux/Docker ne convient pas : WPF, `vswhere`,
MSBuild Visual Studio et le magasin de certificats exigent Windows.

Chaque job demarre une VM neuve, detruite apres execution (aucun certificat ne
persiste). Sans agent en attente, le pool ne coute rien au repos ; comptez
quelques minutes de demarrage par execution et le prix a la minute de la VM
(`Standard_D4ads_v5`) pendant le job.

Creation unique du pool (voir [infrastructure/build-agents](../../infrastructure/build-agents/main.bicep)) :

1. Verifiez que l'organisation Azure DevOps est connectee au tenant Entra de
   l'abonnement (`https://dev.azure.com/<org>/_settings/organizationAad`).
2. Le compte Azure qui deploie doit etre membre du projet `Certif_Buddy` avec le
   role **Administrator** ou **Creator** dans **Project settings > Agent pools >
   Security** (automatique pour un administrateur de projet).
3. Lancez, apres `az login` :

   ```powershell
   .\infrastructure\build-agents\Deploy-BuildAgentPool.ps1 -WhatIf   # apercu
   .\infrastructure\build-agents\Deploy-BuildAgentPool.ps1
   ```

   Le script enregistre les fournisseurs `Microsoft.DevOpsInfrastructure` et
   `Microsoft.DevCenter`, cree le groupe `certif-buddy-build`, puis deploie le
   Dev Center, son projet et le pool.
4. Verifiez que le pool `certifbuddy-mdp` apparait dans **Project settings >
   Agent pools**. Les VM tournent en `swedencentral` : le quota Managed DevOps
   Pools par defaut de l'abonnement y est de 5 vCPU, contre 0 en `westeurope`.
   Pour changer de region, demandez du quota pour la famille `Standard DADSv5`
   puis adaptez `poolLocation` dans `main.bicepparam`.

Pour supprimer l'agent : `az group delete --name certif-buddy-build`.

### Connexion Azure

Dans **Project settings > Service connections > New service connection** :

1. Choisissez **Azure Resource Manager**.
2. Utilisez **Workload identity federation**, de preference sans secret client.
3. Selectionnez l'abonnement et le groupe de ressources appropries.
4. Nommez la connexion **certifbuddy-azure**.
5. Autorisez uniquement cette pipeline a utiliser la connexion.

Dans Azure, attribuez a l'identite de cette connexion le role
**Storage Blob Data Contributor** sur le conteneur `certifbuddy` du compte
`certifbuddy`. Le role Contributor de gestion seul ne donne pas l'acces aux
donnees Blob. Attendez la propagation des droits. Le pare-feu du stockage doit
permettre l'acces depuis l'agent choisi.

La pipeline utilise `--auth-mode login` : aucune cle de stockage ni SAS dans Git.
Elle ne modifie ni les droits d'acces public ni les parametres du stockage.

### Certificat et mot de passe

1. **Pipelines > Library > Secure files > + Secure file** :
   chargez `certifbuddy-clickonce.pfx`.
2. Dans les permissions du fichier, autorisez seulement cette pipeline.
3. Dans les variables de la pipeline, ajoutez
   **ClickOnceCertificatePassword**, avec le mot de passe du PFX.
4. Cochez **Keep this value secret**. Ne placez pas ce mot de passe dans le YAML
   ou dans les parametres de lancement.

Le PFX est importe temporairement dans le magasin de l'agent pour signer les
manifestes, puis retire. Azure DevOps supprime le fichier Secure files telecharge
a la fin du job.

### Serialisation des publications

Dans **Pipelines > Environments**, creez l'environnement
**certifbuddy-production**. Dans **Approvals and checks**, ajoutez
**Exclusive lock**. Autorisez la pipeline a utiliser cet environnement.

Cette verification est indispensable pour ne pas entrelacer deux publications.
Le YAML demande `lockBehavior: sequential`. N'effectuez pas non plus de
televersement manuel pendant un deploiement.

### Creation de la pipeline

**Pipelines > New pipeline > votre depot > Existing Azure Pipelines YAML file** :
selectionnez `/azure-pipelines.yml`, puis enregistrez sans lancer si les
permissions, le certificat ou la connexion ne sont pas encore prets.
Si Azure Repos a une politique de branche de validation automatique, n'y associez
pas cette pipeline de deploiement.

## 3. Lancer une mise a jour

1. Commitez et poussez le code a distribuer.
2. Dans **Pipelines**, selectionnez la pipeline puis **Run pipeline**.
3. Selectionnez la branche et donnez une version ClickOnce explicite, par exemple
   `1.0.0.5`. Elle doit etre strictement superieure a la version en ligne.
   Chaque composante doit etre comprise entre 0 et 65535.
4. Lancez et autorisez les ressources demandees au premier passage.

La pipeline affiche cette version dans le numero du build et la compare au manifeste
en ligne avant les tests et la signature. Le deploiement refait le controle juste
avant l'ecriture pour detecter une publication concurrente.

Le manifeste existant en ligne doit etre present : cette pipeline met a jour
votre installation actuelle, elle n'initialise pas un nouveau stockage vide.
Si vous changez le compte ou le conteneur, adaptez aussi les URL du profil CI.

Les tests doivent reussir avant publication. Le deploiement refuse une autre
identite ClickOnce, une version inferieure/identique ou un dossier de version
deja present. Il charge d'abord le nouveau dossier `Application Files`, puis
`setup.exe`, puis le manifeste `.application` en dernier, avec un controle ETag
contre une modification concurrente et sans cache pour les fichiers racine.
Les anciennes versions ne sont ni supprimees ni ecrasees.

Si un test d'instance unique echoue sur votre poste, quittez completement
CertifBuddy (y compris l'icone de notification) avant de retester. La pipeline
ne contourne ni n'exclut les tests qui echouent.

Apres transfert, la pipeline verifie les URL publiques du manifeste, de
l'installateur et du manifeste d'application. Un echec de verification APRES
transfert n'annule pas la publication : consultez les journaux avant de relancer.
Un transfert interrompu peut laisser un dossier de version partiel ; choisissez
alors une nouvelle version superieure et inutilisee.

L'artefact `clickonce-<version>` permet d'inspecter exactement les fichiers signes.
Testez ensuite sur un PC avec l'ancienne version, en quittant completement
l'application puis en la relancant depuis le raccourci ClickOnce. Les tests HTTP
ne prouvent pas a eux seuls la confiance du certificat, l'installation Windows
ni la conservation des donnees.

## Validation locale sans Azure

Sous Windows avec le SDK .NET 10, depuis la racine du depot :

```powershell
.\tools\deployment\Test-DeployClickOnce.ps1
dotnet test .\CertifBuddy.Tests\CertifBuddy.Tests.csproj --configuration Release --logger trx
```

Le script remplace les commandes Azure et HTTP par des doubles en memoire.
Les deux commandes reproduisent les etapes de test de la pipeline sans signer
ni publier de fichiers.

References :
[ClickOnce en ligne de commande](https://learn.microsoft.com/visualstudio/deployment/building-dotnet-clickonce-applications-from-the-command-line),
[Managed DevOps Pools](https://learn.microsoft.com/azure/devops/managed-devops-pools/overview),
[Secure files](https://learn.microsoft.com/azure/devops/pipelines/library/secure-files),
[verrous exclusifs](https://learn.microsoft.com/azure/devops/pipelines/process/approvals#exclusive-lock).
