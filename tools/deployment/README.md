# Publication Inno Setup avec Azure DevOps

La pipeline `azure-pipelines.yml` remplace la distribution ClickOnce. Elle ne se déclenche ni sur un commit ni sur une pull request.

## Version

Le lancement exige une version majeure.mineure.correctif explicite, par exemple `1.2.0`. Le numéro de build est réservé automatiquement pour cette version et ajouté à l’historique sous verrou : les tentatives successives produisent `1.2.0.0`, `1.2.0.1`, etc. Une saisie absente ou invalide bloque la compilation.

Les anciennes réservations à trois composantes, où la dernière représentait le build, sont interprétées comme des builds du correctif zéro : `1.2.1` devient `1.2.0.1` pour la réservation. Une version majeure.mineure.correctif inférieure à l’historique précédent émet un avertissement Azure DevOps visible, mais ne bloque pas le build. Elle ne contourne pas le refus de publication d’une version réutilisée ou obsolète.

Le paramètre manuel `skipTests` est désactivé par défaut. L'activer ignore les tests et affiche un avertissement : une publication peut alors avoir lieu sans validation de la suite de tests.

## Artefacts et signatures

La pipeline prépare une copie de staging du skill, injecte la version commune, publie l’application WPF et le CLI Windows x64, vérifie les `.bdeck`, compile avec Inno Setup 6 puis signe l’exécutable distribué avec Authenticode.

La pipeline télécharge le runtime Microsoft .NET Desktop 10.0.15 x64 depuis les métadonnées officielles .NET, vérifie son SHA-512 et sa signature Authenticode, puis l’embarque hors ligne dans l’installateur. Il est exécuté uniquement si nécessaire.

## Azure

Configurer `certifbuddy-azure`, le conteneur `certifbuddy`, le Secure File de signature `certifbuddy-clickonce.pfx`, la variable secrète `ClickOnceCertificatePassword`, `AuthenticodeExpectedPublisher`, ainsi que l’environnement verrouillé `certifbuddy-production`. Autoriser le pipeline à utiliser le Secure File.

Le déploiement écrit d’abord `releases/<version>/CertifBuddy-<version>-Setup.exe`, vérifie le téléchargement public et son SHA-256, puis publie `latest.json` en dernier. Aucun ancien artefact n’est écrasé.

En cas d’échec, conserver les journaux, vérifier quel payload a été transféré et relancer avec une nouvelle version réservée. L’absence de `latest.json` avant vérification complète est obligatoire.
