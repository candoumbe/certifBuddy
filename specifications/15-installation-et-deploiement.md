# Spécification 15 : installation, mises à jour et déploiement

> **US 15 :** installer et mettre à jour Certif Buddy, son CLI et son serveur MCP.
> **Statut :** cible à implémenter ; la distribution effective reste ClickOnce jusqu'à sa migration.
> **Date :** 17/11/2026.

## 1. Objectif et périmètre

Un installateur Windows x64 Inno Setup distribue l'application et le CLI de decks, qui embarque le serveur MCP
et le skill `bdeck-authoring`. Il remplace la distribution ClickOnce pour les nouvelles releases.
Il n'y a pas de plan de transition des installations ClickOnce : aucune dernière release de migration,
aucun transfert automatique ni désinstallation automatique de ClickOnce ne sont demandés.
Cette exclusion n'autorise pas la suppression des données personnelles locales.

Cette spécification remplace les exigences ClickOnce des documents antérieurs pour cette livraison.
La pipeline d'empaquetage du skill, exclue de la refonte du CLI, entre dans le périmètre de cette US.
L'implémentation doit mettre à jour [la pipeline](../azure-pipelines.yml) et
[son guide opérateur](../tools/deployment/README.md).

## 2. Installation et destinations

- L'application et `CertifBuddy.Decks.exe` sont installés ensemble par utilisateur, à un emplacement applicatif
  stable. Le runtime partagé, s'il manque, peut nécessiter une élévation distincte.
- Le CLI n'est plus embarqué dans le skill. Une option ajoute son dossier au PATH ; les mises à jour ne
  doivent pas dupliquer cette entrée ni supprimer des entrées étrangères.
- La seule intégration nommée dans l'interface est **GitHub Copilot CLI**. Aucun choix VS Code ou Claude
  n'est affiché.
- L'enregistrement du MCP auprès de Copilot CLI est proposé par défaut et peut être désactivé.
  Il référence le chemin absolu stable de `CertifBuddy.Decks.exe` avec l'argument `mcp`.
- Le skill et ses références sont distribués uniquement par le serveur MCP, sans copie séparée ni choix
  de dossier de skills. Leur utilisation dépend du support de l'extension expérimentale par le client :
  l'enregistrement du serveur ne garantit pas que le skill soit chargé.
- La détection de Copilot CLI est indicative, jamais une preuve d'authentification ou de disponibilité.
  Son absence ou un échec d'enregistrement ne bloque pas l'installation de l'application ; le résultat
  partiel et les instructions de configuration manuelle sont signalés.
- L'enregistrement ne modifie pas les autorisations, l'authentification ni les politiques des agents.

L'installateur signale que l'utilisation du skill nécessite un CLI accessible par le PATH. Si l'ajout
au PATH est refusé, ne pas annoncer que cette accessibilité est garantie.

La configuration manuelle et ses limites sont décrites dans [la spécification 13](13-outil-decks.md).
L'enregistrement ne doit pas écraser les autres serveurs ni accorder automatiquement leurs permissions.
La confirmation d'import reste obligatoire côté serveur et dépend du client MCP.

## 3. Version commune et contrôle au lancement du skill

La pipeline de build est responsable d'une version commune `majeur.mineur.build`, injectée dans :

- la version produit et les informations de version de l'application ;
- la version exposée par le CLI, notamment `--version` et `tool.version` en JSON ;
- les métadonnées du skill : sa version et la version de CLI attendue ;
- l'installateur, les noms d'artefacts et les métadonnées publiées de release.

Les versions du schéma YAML et du codec `.bdeck` restent indépendantes de la version de release.
Les champs Windows nécessitant quatre composantes reçoivent une représentation compatible, avec une
quatrième composante à zéro. Les bornes des formats cibles sont vérifiées avant compilation.
Les substitutions dans le skill sont faites dans une copie de staging avant compilation et embarquement,
sans modifier les sources du dépôt.

### 3.1 Version saisie par l'opérateur

- L'opérateur doit définir explicitement majeur et mineur à chaque lancement, par exemple `1.2`.
  Aucune sélection automatique, reprise implicite d'une release précédente ni valeur de repli `1.0`
  n'est utilisée. Une saisie absente ou invalide bloque le build avant compilation.
- La composante build est attribuée automatiquement, sans saisie manuelle, avec unicité et progression
  pour une même série majeur/mineur. Les échecs peuvent laisser des trous.
- Avant compilation, comparer numériquement le couple majeur/mineur saisi au plus grand couple des
  builds précédents ayant une version attribuée pour cette distribution, y compris ceux non publiés.
  Les anciennes versions ClickOnce ne font pas partie de cette comparaison.
- Si le couple saisi est inférieur, émettre un avertissement très visible dans Azure DevOps et dans le
  résumé du run, indiquant la version demandée et la plus haute version antérieure. Cet avertissement
  ne bloque pas à lui seul la fabrication du build. Un couple identique ne déclenche pas cet avertissement,
  quelle que soit la composante build.
- Le choix de version et la réservation du numéro tiennent compte des exécutions concurrentes.
  La publication comme dernière release refuse toujours une version déjà publiée ou inférieure à la
  release courante ; l'avertissement de build ne contourne pas cette protection.
- La première publication initialise explicitement l'état de release. Une erreur de lecture de l'état
  existant ne doit jamais être interprétée silencieusement comme une première publication.
- La promotion utilise les artefacts déjà versionnés et signés, sans recompilation ni changement de version.

La version complète retenue est affichée dans le résumé du run avant compilation. Une erreur de lecture
de l'historique ne doit pas faire disparaître silencieusement le contrôle de régression de majeur/mineur.

### 3.2 Adaptation du skill

L'implémentation doit faire évoluer toutes les mentions du CLI dans le skill : remplacer les appels
relatifs à `bin\CertifBuddy.Decks.exe` par l'exécutable résolu via le PATH et supprimer l'exigence d'un
binaire embarqué. Au lancement du skill, l'agent :

1. Vérifie que le CLI est accessible et peut démarrer, puis lit sa version.
2. S'il est absent ou ne démarre pas, arrête le workflow et explique comment corriger l'environnement.
3. Compare la version détectée à celle attendue par le skill.
4. En cas de divergence, continue sans avertissement systématique à l'auteur. Il conserve les deux
   versions dans le contexte de la session et les considère comme piste de diagnostic en cas d'échec.
5. Ne masque jamais une erreur réelle de validation ou compilation et ne présente pas un échec comme un succès.

La pipeline vérifie que les versions app/CLI/skill du paquet correspondent avant sa publication.
La tolérance d'une divergence sur un poste n'autorise pas à fabriquer une release incohérente.

## 4. Mise à jour et protection des fichiers

- Conserver les choix d'enregistrement MCP et d'option PATH des installations précédentes.
- Mettre à jour ensemble application et CLI avec son skill embarqué, instructions et références comprises.
- Ne modifier automatiquement une entrée MCP homonyme que si elle est gérée et inchangée. Si elle est modifiée
  ou non gérée, demander de la conserver ou de la remplacer ; en mode silencieux, la conserver.
- À la désinstallation, retirer uniquement l'entrée créée par Certif Buddy si elle est inchangée. Conserver les
  autres serveurs, les entrées modifiées et les données personnelles.
- Si Copilot CLI n'est pas détecté ou si l'enregistrement échoue, signaler le résultat partiel sans bloquer
  l'installation ou la mise à jour de l'application.
- Si un client utilise encore le serveur, demander de le fermer avant de remplacer l'exécutable. Si le verrou
  persiste, reporter la mise à jour et signaler le résultat, sans tuer automatiquement de processus.
- Préserver les données locales de l'application. Une erreur de mise à jour ne doit pas laisser silencieusement
  un mélange partiellement publié de fichiers du même composant.

Inno Setup ne remplace pas à lui seul la recherche automatique de mises à jour de ClickOnce.
Reproduire le comportement du profil ClickOnce actuel : rechercher les mises à jour avant le lancement,
sans les rendre obligatoires. Consulter les métadonnées de dernière release, télécharger et vérifier
l'installateur signé, puis le lancer avec confirmation utilisateur. Le mécanisme conserve les choix
précédents, signale les échecs et ne bloque pas l'application en cas d'indisponibilité réseau.

## 5. Conversion des JSON existants

Lors de l'implémentation, utiliser les instructions du skill `bdeck-authoring` et le CLI pour convertir les
JSON historiques du dépôt en `.bdeck`. C'est une conversion directe (« straight-forward »), selon
[le contrat legacy](14-conversion-legacy-decks.md), sans réécriture, traduction ni enrichissement éditorial.

- Lire les instructions du skill et utiliser `legacy validate`, puis `legacy convert`, avec validation active.
- Conserver contenu, ordre, choix corrects et images selon les correspondances déjà spécifiées.
  Ne pas inventer une langue pour lever une ambiguïté.
- Valider chaque `.bdeck` produit. Pour les fichiers déjà convertis, vérifier l'existant et conserver
  les UID plutôt que régénérer de nouvelles identités.
- Conserver les JSON historiques comme sources, mais ne distribuer que les `.bdeck`.
- Conserver les identités générées dans les sources enrichies si une conversion est nécessaire.
  Il ne faut pas reconvertir indépendamment des JSON sans UID à chaque build.
- La pipeline vérifie la présence, l'intégrité et la validité des `.bdeck` attendus dans le paquet installé,
  et l'absence des JSON legacy dans ce paquet. Elle ne s'appuie plus sur des fichiers `.json.deploy`.

Cette conversion est une préparation des assets du dépôt, pas une migration des installations ClickOnce
ni une conversion de la progression des utilisateurs.

## 6. Pipeline Azure DevOps cible

1. Résoudre et réserver la version commune ; vérifier les versions et entrées requises.
2. Préparer et versionner le skill embarqué, puis compiler et tester l'application et le CLI avec le SDK .NET retenu.
3. Publier l'application et le CLI Windows x64 avec ce skill.
   Vérifier les assets `.bdeck` et les ressources attendues.
4. Signer les exécutables distribués, compiler Inno Setup avec une version d'outil maîtrisée, puis signer
   l'installateur. Vérifier les signatures après fabrication ; ne plus modifier les fichiers signés.
5. Tester installation neuve et mise à niveau dans un environnement Windows isolé et réinitialisable,
   notamment PATH, configuration MCP, options, versions et préservation des données.
6. Conserver l'artefact signé et ses métadonnées dans Azure DevOps.
7. Déployer ce même artefact vers Azure Blob Storage dans un emplacement versionné immuable.
8. Vérifier le téléchargement public et l'intégrité de l'artefact, puis publier l'annonce de dernière
   version en dernier. Sérialiser cette opération et protéger la mise à jour contre les écritures concurrentes.

Restent conservés : déclenchement manuel, connexion Azure avec authentification sans clé de stockage
dans Git, secrets protégés dans Azure DevOps, verrou de déploiement, refus des versions réutilisées et
conservation des anciennes releases.
La signature Authenticode nécessite un certificat approprié : vérifier l'usage et la confiance du certificat
existant, sans présumer que la signature des manifestes ClickOnce suffit.
Les métadonnées de mise à jour doivent référencer l'artefact exact et son empreinte ; le client vérifie aussi
sa signature et son éditeur attendu avant exécution. Une empreinte publiée seule ne prouve pas l'authenticité.

Le guide opérateur et les tests de déploiement doivent être adaptés au nouveau format, y compris les
échecs d'upload, les écritures concurrentes et l'absence d'annonce avant vérification du payload.

### 6.1 Runtime embarqué dans l'installateur

Embarquer le programme d'installation officiel du .NET Desktop Runtime 10 x64 requis et ne l'exécuter
que si nécessaire, en conservant les publications dépendantes du framework. Le Desktop Runtime inclut
aussi le runtime .NET nécessaire au CLI.

La pipeline vérifie la signature Microsoft du programme embarqué et maintient sa version de correctif
dans les releases. L'installation des prérequis doit fonctionner hors ligne.
Gérer explicitement l'élévation nécessaire à l'installation système du runtime, le refus d'élévation
et les éventuels redémarrages. Le runtime partagé ne doit pas être supprimé lors de la désinstallation
de Certif Buddy.

## 7. Critères d'acceptation

1. Un installateur Inno Setup installe application et CLI ; le skill est fourni uniquement via le MCP.
2. Seul « GitHub Copilot CLI » apparaît comme intégration ; son enregistrement MCP est optionnel et activé
   par défaut. Son absence ou un échec est signalé sans empêcher l'installation.
3. Le CLI fonctionne via le PATH depuis un nouveau terminal, hors du dossier de l'application.
4. Majeur/mineur doivent être saisis ; une valeur absente ou invalide bloque la compilation.
   Après un build `1.2`, saisir `1.1` produit un avertissement très visible sans bloquer à lui seul le build ;
   saisir `1.2` ou `1.3` ne produit pas cet avertissement. La comparaison est numérique (`1.10` > `1.2`),
   ignore la composante build et prend aussi en compte les builds non publiés.
5. Des exécutions concurrentes ne produisent pas de collision ; la publication comme dernière release
   refuse une version obsolète ou réutilisée.
6. Application, CLI, skill et installateur exposent la version commune ; toute incohérence bloque le packaging.
7. Le skill vérifie présence et version du CLI ; absence bloquante, divergence non bloquante et sans
   avertissement systématique, erreurs réelles toujours explicites.
8. Les JSON sont convertis sans changement éditorial et les `.bdeck` distribués préservent leurs UID
   entre releases. La pipeline vérifie les assets réellement publiés.
9. Une mise à niveau conserve options et données ; une entrée MCP modifiée ou étrangère n'est jamais écrasée
   silencieusement. Une désinstallation ne retire que l'entrée gérée et inchangée. Les échecs sont visibles.
10. Tests et signatures sont vérifiés avant publication ; l'annonce de dernière version ne référence
    jamais un artefact non vérifié ou partiellement transféré.
11. Sur un poste sans .NET, l'installateur fournit le Desktop Runtime requis sans téléchargement ;
    un runtime déjà compatible ne provoque pas de réinstallation inutile. Tester également refus
    d'élévation et redémarrage requis.

## 8. Points ouverts et recommandations

- `TODO(edge-case): définir la récupération après interruption de mise à niveau ; changer l'annonce de release ne restaure pas les postes déjà mis à jour.`
- `TODO(edge-case): un agent déjà ouvert peut conserver un ancien PATH ; prévoir une indication de redémarrage du terminal ou de l'application hôte.`

## Références techniques

- [Paramètres Azure Pipelines](https://learn.microsoft.com/en-us/azure/devops/pipelines/process/runtime-parameters?view=azure-devops) :
  évaluation des paramètres avant exécution.
- [Modes de publication .NET](https://learn.microsoft.com/en-us/dotnet/core/deploying/) :
  publications dépendantes du framework et autonomes.
- [Installation .NET sous Windows](https://learn.microsoft.com/en-us/dotnet/core/install/windows) :
  contenu du Desktop Runtime et privilèges requis pour l'installation système.
