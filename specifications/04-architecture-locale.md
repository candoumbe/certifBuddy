# Spécification 04 — architecture locale et confidentialité

> **Type :** architecture produit/technique. **Statut :** Windows, WPF et SQLite retenus pour le MVP local.  
> **Décideur/exécutant :** porteur du projet. **Date :** 19/10/2026.

## 1. Résultat attendu

L’application exécute import, gestion des paquets, sollicitations et statistiques sur le même appareil, sans dépendance
fonctionnelle ou transfert de données vers une infrastructure distante.

## 2. Contraintes confirmées et choix proposés

### Confirmé

- Les questions, réponses, réglages et statistiques restent locaux pour le moment.
- Aucun compte, API, fournisseur d’identité, abonnement Azure, base cloud ou modèle IA n’est requis par le MVP.
- L’application n’accède pas aux questions d’autres utilisateurs et ne met pas en place de partage.
- Le réseau peut être indisponible sans empêcher les fonctions principales.

### Décisions et recommandations techniques

- Cible : Windows uniquement. `[Validated — choix du porteur]`
- Interface : application de bureau WPF en C#/.NET. Le compagnon est une surcouche flottante sans bordure ni barre de
  titre classique, à fond transparent, qui peut se déplacer sur l’écran et être repositionnée par glisser-déposer. WPF
  est retenu pour la maturité de son modèle de fenêtre de bureau, son rendu 2D/animations et sa prise en charge des
  fenêtres transparentes sous Windows. `[Validated — choix recommandé par l’assistant puis accepté par le porteur]`
- Socle applicatif : solution .NET 10 avec projets distincts `CertifBuddy.Desktop` (WPF), `CertifBuddy.Core` (logique
  métier sans dépendance à WPF ou à l’horloge système), `CertifBuddy.Infrastructure` (services Windows et emplacement
  des données locales) et `CertifBuddy.Tests`. La cible WPF et l’infrastructure sont `net10.0-windows`.
- La surcouche reste dans la zone de travail de l’écran où se trouve le compagnon ; elle ne couvre pas la barre des
  tâches, ne vole pas le focus et n’intercepte pas la souris en dehors du personnage ou de la bulle de question. Le
  déplacement autonome du compagnon est suspendu pendant l’affichage d’une question, la pause, le verrouillage ou la
  fermeture de l’application. L’utilisateur peut le déplacer et mettre son animation en pause.
- Stockage structuré : SQLite, confirmé. Cosmos DB n’est pas retenu : c’est un service cloud, non une base embarquée, et
  son ajout imposerait une dépendance réseau/service contraire au MVP hors ligne.
  `[Validated — choix accepté par le porteur]`
- Fichier SQLite : `%LOCALAPPDATA%\CertifBuddy\certif-buddy.db`. La base n’est pas chiffrée dans le MVP. Les fichiers
  JSON sources sont lus depuis le poste et ne sont pas conservés après import.
- Pas de mise à jour automatique. Le lancement au démarrage de Windows est une option utilisateur (voir « Zone de
  notification et démarrage Windows »).
- Une seule instance de l’application à la fois. Un mutex local à l’utilisateur et à la session, associé à un canal
  nommé limité à l’utilisateur courant, transmet la demande d’activation à la fenêtre principale existante.
  `[Validated — test d’intégration Windows]`
- L’assistant démarre uniquement après action explicite ; seule l’option « Lancer Certif Buddy au démarrage de
  Windows » installe une entrée de démarrage, limitée à l’utilisateur courant. La cadence et la programmation des sollicitations seront ajoutées dans les US dédiées.

Avant l’US-001, le dépôt contenait les spécifications et fichiers de configuration IDE, mais aucun projet applicatif.
WPF/.NET constitue le nouveau socle de ce MVP, et non une reprise du code React/API/Azure précédent.

### Socle applicatif livré (US-001 et US-002)

La solution `CertifBuddy.sln` sépare l’interface WPF, le domaine testable, les services d’infrastructure Windows et les
tests MSTest. Le domaine ne lit pas l’horloge système ; l’état initial de l’assistant est inactif et seules les
commandes explicites Démarrer/Mettre en pause le modifient.

`LocalDatabase` initialise `%LOCALAPPDATA%\CertifBuddy\certif-buddy.db` au démarrage de l’instance principale et
applique des migrations SQLite transactionnelles versionnées via `PRAGMA user_version`. Chaque connexion active et
vérifie `PRAGMA foreign_keys`. Le schéma version 1 contient les six tables métier, les index requis, les contraintes
documentées et la ligne singleton de réglages par défaut. Les versions futures inconnues, erreurs de migration,
corruption et erreurs d’accès sont remontées comme erreurs explicites ; aucune base existante n’est remplacée par un
état vide.

`LocalStore` expose les opérations typées de paquets, cartes/tags, états et événements de révision et réglages sans
exposer de connexion SQLite à l’interface. La création d’un paquet, de ses cartes, tags et états initiaux est
transactionnelle. La finalisation d’une révision met à jour événement et état dans une transaction unique ; « Passer »
et « sans résultat » finalisent l’événement sans changer l’état de répétition. La suppression d’un paquet cascade sur
ses données et met la sélection active à `NULL`. L’interface initialise le stockage avant d’afficher sa fenêtre et
signale les erreurs locales ; ses actions Démarrer/Mettre en pause persistent également l’activation choisie.

### Hors ligne et erreurs de stockage (US-013)

Les erreurs SQLite et fichier sont classées par `LocalStorageException.Kind` (inaccessible, échec d’écriture,
corruption, version incompatible, autre) et présentées par un formateur bilingue unique (opération, explication, détail
technique ; emplacement du fichier au démarrage). Seule l’initialisation peut créer `certif-buddy.db` : les opérations
courantes ouvrent la base sans création, si bien qu’un fichier disparu produit une erreur et non une base vide. Le
démarrage exécute `PRAGMA quick_check` avant migration, puis vérifie la présence des six tables et de la ligne de
réglages ; un échec bloque l’ouverture sans modifier le fichier. Aucun journal applicatif n’est écrit, les exceptions
inattendues de l’interface sont interceptées pour ne pas être consignées par le runtime, et la fenêtre principale
affiche les limites de protection locale. Des tests statiques interdisent les API réseau, de journalisation, de
démarrage automatique (hors de la seule classe `StartupRegistration`) et de surveillance globale ainsi que les paquets
de télémétrie.

### Zone de notification et démarrage Windows

- Certif Buddy s’exécute comme un processus résident signalé par une icône (l’avatar actif) dans la zone de notification.
  Fermer la fenêtre principale (bouton de fermeture, Alt+F4, barre des tâches) la masque seulement : le compagnon
  continue à se promener et à poser des questions. Seule la commande « Quitter Certif Buddy » de l’icône arrête
  l’application.
- Un clic gauche sur l’icône ouvre le menu : prochaine question, Masquer/Afficher le compagnon, Mettre en
  pause/Reprendre l’assistant, Afficher l’application, marche du compagnon et Quitter. Le clic droit n’ouvre pas de
  menu.
- Quand le compagnon est masqué, l’invitation de révision s’affiche dans le coin inférieur droit de la zone de travail
  principale, au niveau de la zone de notification.
- L’option « Lancer Certif Buddy au démarrage de Windows » (activée par défaut, colonne `launch_at_startup`, schéma
  version 10) écrit la valeur `CertifBuddy` de `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` avec l’argument
  `--startup`, réécrite à chaque lancement pour suivre l’emplacement de l’exécutable. Avec cet argument, seuls le
  compagnon et l’icône apparaissent ; décocher l’option supprime l’entrée.
- Le thème de l’interface (colonne `ui_theme`, schéma version 11) vaut `system` par défaut, `light` ou `dark`. En mode
  `system`, l’application lit sans l’écrire la valeur `AppsUseLightTheme` de
  `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize` et suit ses changements en direct. Les couleurs
  claires et sombres transcrivent les tokens du Magellan Design System ; la barre de titre suit le même mode.

### Schéma des données

Le modèle relationnel complet, les relations Mermaid, le contrat JSON v1 et la correspondance JSON vers SQLite sont
centralisés dans [07 — Schéma visuel des données](07-schema-des-donnees.md).
Le [JSON Schema machine-readable](schemas/certif-buddy-package-v1.schema.json) sert à valider automatiquement la
structure d’un paquet final.

Les identifiants internes sont des UUID v4 texte et les horodatages sont en UTC ISO 8601. `PRAGMA foreign_keys = ON` est
activé sur chaque connexion ; `PRAGMA user_version` porte la version du schéma SQLite. Les migrations sont
transactionnelles et ne suppriment jamais silencieusement les données. Une réponse finale et la mise à jour de l’état de
répétition sont écrites dans une transaction SQLite unique. La fermeture ou récupération après arrêt marque toute
sollicitation sans issue `no_result` et ne modifie pas l’échéance de la carte. L’activation initiale manuelle peut
afficher immédiatement la première carte admissible ; au lancement de l’application avec le réglage activé restauré, le
minuteur attend un intervalle global complet, y compris lors d’un lancement au démarrage de Windows.

## 3. Confidentialité et limites

- Aucune transmission de fichiers, questions, réponses, choix de paquet, fréquence ou événements de révision à Internet.
- Aucune télémétrie contenant le contenu des révisions.
- Les données sont protégées par les permissions du profil local du système d’exploitation. Ce choix ne protège pas d’un
  administrateur local ou d’une personne pouvant ouvrir le même profil.
- Le chiffrement de base de données, la sauvegarde, la restauration, la synchronisation et l’effacement sécurisé ne sont
  pas promis par ce MVP.
- Le minuteur d’assistant continue pendant le verrouillage de Windows, mais aucune sollicitation ni invitation ne
  s’affiche alors ; une question devenue due peut apparaître au déverrouillage. Après fermeture, veille ou autre
  indisponibilité, aucun créneau manqué n’est rattrapé ; le prochain créneau est programmé après un intervalle global
  complet à la reprise.
- Les erreurs d’écriture/lecture locale sont visibles ; ne pas répondre « enregistré » si la persistance a échoué.

## 4. Critères d’acceptation

| ID     | Type        | Critère                                                                                                                                                                                                                        | Score | Annotation                                                                   |
|--------|-------------|--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|:-----:|------------------------------------------------------------------------------|
| LOC-01 | Dépendance  | Importer, réviser et consulter des statistiques fonctionne lorsque le réseau est déconnecté.                                                                                                                                   |   3   | `[Validated — local uniquement]`                                             |
| LOC-02 | Négatif     | Au cours d’un parcours complet, aucune connexion sortante n’est nécessaire pour traiter les fichiers ou afficher questions/réponses.                                                                                           |   3   | `[Validated — local uniquement]`                                             |
| LOC-03 | Négatif     | Le contenu des questions/réponses et les événements ne sont pas écrits dans des journaux de diagnostic.                                                                                                                        |   3   | `[Validated — US-013 : aucun journal, tests statiques et de messages]`       |
| LOC-04 | Persistance | Fermer et relancer l’application restaure paquets, états de révision, paramètres et statistiques ; une erreur de stockage est signalée comme erreur et non comme succès. Toute réponse et mise à jour d’échéance est atomique. |   3   | `[Validated — SQLite et modèle local retenus ; validation par test]`         |
| LOC-05 | Erreur      | Une corruption ou une base inaccessible produit un message explicite et ne remplace pas automatiquement les données par un état vide présenté comme normal.                                                                    |   3   | `[Validated — US-013 : tests d’accès, d’écriture et de corruption]`          |
| LOC-06 | Négatif     | Aucun démarrage système, surveillance globale, capture d’écran ou accès distant n’est activé sans consentement/choix distinct.                                                                                                 |   3   | `[Validated — US-013 : garde-fous statiques]`                                |
| LOC-07 | Interface   | Sur Windows, le compagnon s’affiche sans bordure ni barre de titre, avec un fond transparent ; il peut être déplacé par glisser-déposer et sa position réapparaît après redémarrage lorsque l’écran est disponible.            |   3   | `[Validated — choix WPF accepté]`                                            |
| LOC-08 | Interaction | La surcouche ne prend pas le focus et ne bloque pas l’interaction avec les applications sous-jacentes en dehors de la mascotte et de la bulle de question.                                                                     |   3   | `[Validated — exigence de compagnon non classique ; à vérifier sur Windows]` |

## 5. Dépendances et conditions d’échec

| Risque                                                                      | Signal                                                                           | Action                                                                                                                             |
|-----------------------------------------------------------------------------|----------------------------------------------------------------------------------|------------------------------------------------------------------------------------------------------------------------------------|
| Limitation WPF sur la transparence, l’animation, le focus ou le multi-écran | Le prototype intercepte la souris, vole le focus ou sort de la zone utile.       | Arrêter l’implémentation de la mascotte et valider un prototype de surcouche sous Windows avant de développer le parcours complet. |
| Stockage local inadapté                                                     | Un arrêt ou un double clic perd/duplique des événements ou corrompt les paquets. | Corriger les transactions/migrations SQLite et vérifier les scénarios de reprise avant usage réel.                                 |
| Besoin de synchronisation émergent                                          | Un second appareil doit partager la même bibliothèque.                           | Traiter cela comme une nouvelle décision de produit ; ne pas ajouter implicitement un backend au MVP.                              |

**Pire interprétation :** « local » signifie absence de dépendance réseau et de transfert fonctionnel, pas chiffrement
fort ou protection contre tous les utilisateurs du même poste.

## 6. Ambiguïtés et décisions ouvertes

| Question                                                           | État                                                                                                                       |
|--------------------------------------------------------------------|----------------------------------------------------------------------------------------------------------------------------|
| Windows uniquement ?                                               | Oui, confirmé.                                                                                                             |
| Application de bureau native ou application locale en navigateur ? | Application desktop WPF/C#/.NET retenue pour l’overlay transparent animé sous Windows.                                     |
| Cosmos DB ou SQLite ?                                              | SQLite est confirmé ; Cosmos DB est exclu car c’est un service cloud. Voir [06 — Décisions](06-decisions-et-questions.md). |
| Conserver le fichier d’origine après import ?                      | Proposition : non ; seules les cartes importées sont conservées.                                                           |
| Environnement multi-utilisateur sur le même appareil ?             | Hors hypothèse du MVP ; les permissions locales du compte OS sont le périmètre.                                            |

## Registre d’hypothèses

| ID      | Hypothèse                                                                                                                          | Confiance | Invalidation                                                                                |
|---------|------------------------------------------------------------------------------------------------------------------------------------|:---------:|---------------------------------------------------------------------------------------------|
| A-LOC-1 | ~~L’application doit être lancée manuellement et active pour afficher les questions ; elle ne s’exécute pas au démarrage de Windows.~~ Invalidée : le porteur a demandé le lancement au démarrage (désactivable) et la poursuite des sollicitations fenêtre fermée. |     H     | Le porteur demande le démarrage automatique ou les sollicitations application fermée.       |
| A-LOC-2 | WPF peut réaliser le compagnon transparent/animé avec les comportements de focus et de souris exigés.                              |     M     | Le prototype d’overlay échoue aux critères LOC-07/08 ou n’est pas fluide sur Windows cible. |
| A-LOC-3 | SQLite répond aux besoins de données personnelles hors ligne sans chiffrement spécifique.                                          |     H     | Besoin explicite de chiffrement, de synchronisation ou de stockage multi-appareils.         |

## Déclencheurs de révision

1. Le prototype WPF n’atteint pas LOC-07/08 — réévaluer le mécanisme de fenêtre et le framework d’affichage.
2. Demande d’usage simultané sur plusieurs appareils — revoir stockage, synchronisation et conflits.
3. Usage partagé d’un profil local ou exigence de confidentialité renforcée — revoir identité locale et chiffrement.
4. Demande de démarrage quand l’application est fermée — réévaluer le cycle de vie système et le consentement.
