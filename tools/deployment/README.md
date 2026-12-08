# Publication Inno Setup avec Azure DevOps

La pipeline `azure-pipelines.yml` remplace la distribution ClickOnce. Elle ne se déclenche ni sur un commit ni sur une pull request.

## Version

Le lancement exige une version majeure.mineure.correctif explicite, par exemple `1.2.0`. Le numéro de build est réservé automatiquement pour cette version et ajouté à l’historique sous verrou : les tentatives successives produisent `1.2.0.0`, `1.2.0.1`, etc. Une saisie absente ou invalide bloque la compilation.

Les anciennes réservations à trois composantes, où la dernière représentait le build, sont interprétées comme des builds du correctif zéro : `1.2.1` devient `1.2.0.1` pour la réservation. Une version majeure.mineure.correctif inférieure à l’historique précédent émet un avertissement Azure DevOps visible, mais ne bloque pas le build. Elle ne contourne pas le refus de publication d’une version réutilisée ou obsolète.

Le paramètre manuel `skipTests` est désactivé par défaut. L'activer ignore les tests et affiche un avertissement : une publication peut alors avoir lieu sans validation de la suite de tests.

## Artefacts et signatures

La pipeline prépare une copie de staging du skill, injecte la version commune, publie l’application WPF et le CLI Windows x64, vérifie les `.bdeck`, compile avec Inno Setup 6 puis signe l’exécutable distribué avec Authenticode.

La pipeline télécharge le runtime Microsoft .NET Desktop 10.0.15 x64 depuis les métadonnées officielles .NET, vérifie son SHA-512 et sa signature Authenticode, puis l’embarque hors ligne dans l’installateur. Celui-ci vérifie les runtimes Desktop et .NET 10 x64 dans le répertoire système standard et lance le runtime embarqué s’ils sont absents.

En fin d'installation interactive, une case cochée par défaut permet de lancer Certif Buddy. Une installation silencieuse ne lance pas l'application.

Avant de copier les fichiers, l’installateur arrête le serveur MCP `CertifBuddy.Decks.exe` s’il est en cours d’exécution (lancé par Copilot ou VS Code), au lieu de laisser Restart Manager le fermer : les échecs `0xC0000142` observés n’apparaissaient que dans ce cas. Les clients MCP relancent le serveur au besoin.

Si le processus de configuration du PATH et du MCP ou celui d’approbation du certificat ne démarre pas ou renvoie une erreur, l’installation de l’application reste en place et l’échec est signalé. L’installateur renvoie alors le code de sortie `20`, y compris en mode silencieux pour la configuration du PATH et du MCP. Le journal Inno, activé avec `/LOG`, indique le code d’erreur ou de sortie du processus concerné.

Dans l'application, **Paramètres > Application** affiche la version installée et permet de rechercher une mise à jour manuellement. La recherche automatique au démarrage reste active.

Le client vérifie l’URL, le SHA-256 et la signature Authenticode de l’installateur. Il accepte aussi le certificat autosigné attendu lorsqu’il n’est pas approuvé par Windows, après vérification de son empreinte et de sa validité pour la signature de code, sans modifier le magasin de certificats. Un fichier non signé, altéré ou signé avec un autre certificat reste refusé. Les versions antérieures à ce correctif doivent être mises à jour manuellement depuis la source officielle si elles bloquent sur ce certificat.

## Azure

Configurer `certifbuddy-azure`, le conteneur `certifbuddy`, le Secure File de signature `certifbuddy-clickonce.pfx`, la variable secrète `ClickOnceCertificatePassword`, `AuthenticodeExpectedPublisher`, ainsi que l’environnement verrouillé `certifbuddy-production`. Autoriser le pipeline à utiliser le Secure File.

La pipeline vérifie que le PFX correspond au certificat public approuvé, puis ajoute temporairement ce certificat au magasin de confiance de la machine de l'agent. L'agent doit disposer des droits nécessaires et être éphémère : cette confiance s'applique à tous les comptes de sa machine. La pipeline tente de retirer uniquement le certificat qu'elle a elle-même ajouté, y compris en cas d'échec, mais une interruption brutale peut empêcher le nettoyage. La vérification Authenticode reste obligatoire.

Le déploiement écrit d’abord `releases/<version>/CertifBuddy-<version>-Setup.exe` et `releases/<version>/CertifBuddySigningCertificate.cer`, vérifie leurs téléchargements publics et leurs SHA-256, puis publie `latest.json` en dernier. Aucun ancien artefact n’est écrasé.

## Confiance sur les postes individuels

L’installateur interactif propose d’ajouter le certificat public embarqué aux autorités racines de confiance
de l’utilisateur actuel. La case est cochée par défaut à chaque installation interactive et peut être
décochée. L’installateur explique la portée de cette confiance, vérifie le SHA-256 du certificat avant
l’ajout et signale tout échec. Une installation silencieuse ne modifie pas le magasin de confiance ;
la désinstallation ne retire pas le certificat, qui peut servir à d’autres logiciels.

Sur une version de l’installateur qui ne propose pas encore cette option, chaque utilisateur qui choisit
de faire confiance au certificat peut l’installer manuellement :

1. Télécharger le certificat public de la version depuis `https://certifbuddy.blob.core.windows.net/certifbuddy/releases/<version>/CertifBuddySigningCertificate.cer`.
2. Ouvrir ses propriétés et vérifier, dans **Détails > Empreinte**, la valeur `FF1CD364810D7A45AF980D136D97FD1263232824` (sans les espaces). En cas de différence, ne pas installer le certificat et contacter l’équipe Certif Buddy.
3. Choisir **Installer le certificat**, puis **Utilisateur actuel**, et sélectionner explicitement le magasin **Autorités de certification racines de confiance**. Accepter l’avertissement Windows seulement après avoir vérifié l’empreinte et décidé de faire confiance au certificat.
4. Installer ou mettre à jour l’application. Une installation dans le magasin de l’utilisateur actuel ne s’applique pas aux autres comptes Windows.

Cette opération approuve également les autres logiciels signés avec la même clé. Elle ne garantit pas la réputation SmartScreen, et le premier lancement de l’installateur peut provoquer un avertissement Windows avant l’ajout du certificat. Ne jamais distribuer le PFX ou sa clé privée aux utilisateurs.

En cas d’échec, conserver les journaux, vérifier quel payload a été transféré et relancer avec une nouvelle version réservée. L’absence de `latest.json` avant vérification complète est obligatoire.
