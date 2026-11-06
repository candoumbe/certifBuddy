# PRD — Certif Buddy, révision locale de questions-réponses

Version 1.2 — décisions de plateforme, cadence et répétition espacée intégrées.

> **Type :** produit/fonctionnalité. **Frameworks principaux :** résultat, limites de périmètre, critères d’acceptation
> et contexte d’exécution. **Décideur et exécutant :** porteur du projet.  
> **Statut :** périmètre et décisions produit/techniques confirmés ; l’adéquation du schéma JSON avec un corpus réel et
> le tri Q-6 restent à vérifier avant les implémentations concernées.  
> **Score Zero-Question :** les décisions en attente sont limitées aux points explicitement listés
> au [registre](../06-decisions-et-questions.md).

## Comment lire ce document

| Lecteur     | Sections essentielles                                                         |
|-------------|-------------------------------------------------------------------------------|
| Développeur | Résultat, périmètre, exigences, décisions, dépendances et architecture locale |
| Testeur     | Critères d’acceptation, erreurs d’import, cas de pause et recette             |
| Porteur     | Résultat, exclusions, hypothèses et décisions à prendre                       |

## Notation

`[Validated]` signifie confirmé par le porteur ; `[Assumed: verify]` désigne une proposition à confirmer ;
`[Unknown: TBD — porteur, jalon]` désigne une inconnue non résolue. H/M/L représente un niveau de confiance. Un score de
critère 3 signifie test binaire possible, pas test déjà réalisé.

## 1. Résultat attendu

Après réalisation, l’utilisateur peut importer un fichier de questions-réponses dans l’application locale, sélectionner
un paquet, recevoir des questions à la fréquence qu’il a choisie, revoir chaque question à un intervalle adapté à son
autoévaluation et consulter ses statistiques, le tout sans compte ni connexion réseau.
`[Validated — périmètre fonctionnel/local et répétition selon autoévaluation, demande du porteur, 19/10/2026]`

**Vérification :** sur une installation sans connexion réseau, importer un petit fichier JSON conforme, sélectionner son
paquet, effectuer une sollicitation, fermer et relancer l’application, puis vérifier la persistance du paquet, du
réglage, de l’échéance adaptative et de l’activité dans les statistiques.

**Score du résultat : 3** — le parcours et les données observables sont vérifiables de bout en bout.

## 2. Périmètre

### Inclus

| ID  | Capacité                             | Description                                                                                                                                                                                                     | Spécification                                                                    |
|-----|--------------------------------------|-----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|----------------------------------------------------------------------------------|
| S-1 | Import                               | Importer un fichier JSON défini par un schéma versionné de questions-réponses, vérifier les données et présenter un aperçu avant création.                                                                      | [01 — Import et paquets](../01-import-paquets.md)                                |
| S-2 | Paquets                              | Conserver plusieurs paquets localement, les nommer, les sélectionner et les supprimer.                                                                                                                          | [01 — Import et paquets](../01-import-paquets.md)                                |
| S-3 | Sollicitations et répétition espacée | Régler le rythme des sollicitations, démarrer ou mettre en pause l’assistant, afficher une question et enregistrer l’autoévaluation ; cette évaluation détermine la prochaine échéance de révision de la carte. | [02 — Assistant de révision](../02-assistant-revision.md)                        |
| S-4 | Statistiques                         | Afficher les questions présentées, évaluations et passages, avec un résumé par paquet.                                                                                                                          | [03 — Statistiques et données locales](../03-statistiques-et-donnees-locales.md) |
| S-5 | Stockage local                       | Conserver contenu, préférences et activité sur l’appareil, indépendamment du réseau.                                                                                                                            | [04 — Architecture locale](../04-architecture-locale.md)                         |

### Hors périmètre

| ID  | Capacité exclue                                                                                                       | Justification                                                                                                                       |
|-----|-----------------------------------------------------------------------------------------------------------------------|-------------------------------------------------------------------------------------------------------------------------------------|
| X-1 | Partage, publication, catalogue public/privé, destinataires, likes, commentaires et révocation                        | Le produit est exclusivement personnel.                                                                                             |
| X-2 | Comptes, authentification, collaboration, fonctions manager/RH et statistiques d’autres personnes                     | Non nécessaires à l’utilisation locale individuelle.                                                                                |
| X-3 | API, backend, Azure, bases hébergées, synchronisation ou sauvegarde cloud                                             | Aucun service distant n’est requis pour le MVP.                                                                                     |
| X-4 | Génération de cartes par IA, chatbot, recherche web ou validation par modèle                                          | L’utilisateur importe des questions-réponses déjà constituées.                                                                      |
| X-5 | Génération de réponses par IA, OCR, analyse de contenu non structuré et exécution de macros                           | Le MVP importe un JSON structuré de questions-réponses déjà constitué.                                                              |
| X-6 | Synchronisation entre appareils, import/export de progression, Anki et formats de cartes autres que le format initial | Extensions possibles après validation de l’usage local ; aucune n’est un prérequis.                                                 |
| X-7 | Prédiction de réussite à un examen ou revendication d’efficacité pédagogique démontrée                                | Le MVP adapte les échéances selon l’autoévaluation, sans prétendre prédire une réussite ni mesurer objectivement les connaissances. |
| X-8 | Application macOS, Linux ou mobile ; service obligatoire en arrière-plan au démarrage                                 | La cible est Windows et l’utilisateur ne demande pas de rattrapage quand l’application est indisponible.                            |

**Dépendance de périmètre :** le JSON retenu suppose que les questions-réponses peuvent être représentées dans le schéma
versionné de la spécification 01. Vérifier un exemple réel avant de figer les champs et limites du parseur.

### Carte des capacités adjacentes exclues

| Inclus                                               | Exclusion adjacente explicite                                                     | Raison                                                                            |
|------------------------------------------------------|-----------------------------------------------------------------------------------|-----------------------------------------------------------------------------------|
| Import JSON versionné                                | Extraction IA ou conversion automatique de PDF/Word/tableurs non structurés       | Ces fonctions dépassent l’import de questions-réponses existantes.                |
| Paquets locaux                                       | Partage et synchronisation entre appareils                                        | Ajoutent identité, réseau et résolution de conflits.                              |
| Répétition espacée simple pilotée par autoévaluation | Implémentation ou revendication de conformité à FSRS/SM-2, prédiction de réussite | Le MVP adapte les échéances, sans promettre une méthode validée scientifiquement. |
| Statistiques personnelles                            | Classement, comparaison ou tableau de bord d’équipe                               | Contradictoire avec le produit personnel.                                         |
| Assistant à l’écran                                  | Surveillance des applications, captures ou frappes globales                       | Non nécessaire à la présentation de questions et intrusif.                        |

## 3. Exigences et critères d’acceptation

Les critères sont les résultats attendus ; les détails de format et de comportement sont spécifiés dans les documents
liés.

| ID    | Type            | Critère de réussite                                                                                                                                                                                                                                                                                                    | Score | Statut                                                                                |
|-------|-----------------|------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|:-----:|---------------------------------------------------------------------------------------|
| AC-1  | Fonctionnel     | Un fichier JSON valide conforme au schéma versionné contenant N cartes complètes permet de prévisualiser N cartes et de créer un paquet contenant exactement les cartes confirmées.                                                                                                                                    |   3   | `[Validated — JSON retenu par le porteur, 19/10/2026]`                                |
| AC-2  | Erreur / limite | Une carte JSON incomplète ou mal formée est localisée dans l’aperçu ; elle ne devient pas une carte complète sans correction explicite de l’utilisateur.                                                                                                                                                               |   3   | `[Assumed: verify — comportement de validation proposé]`                              |
| AC-3  | Fonctionnel     | L’utilisateur peut sélectionner un paquet actif parmi les paquets locaux et modifier cette sélection sans affecter le contenu des autres paquets.                                                                                                                                                                      |   3   | `[Validated — choix du paquet demandé]`                                               |
| AC-4  | Fonctionnel     | Lorsque l’assistant est démarré et non en pause, il présente au plus une question à la fois, selon le rythme global de 10 minutes par défaut (réglable de 1 minute à 2 heures) ; les cartes sont admissibles selon la règle du document 02 ; réglages et échéances survivent au redémarrage.                           |   3   | `[Validated — choix du porteur]`                                                      |
| AC-5  | Non fonctionnel | Lors d’une sollicitation, la fenêtre ne vole pas le focus clavier d’une autre application.                                                                                                                                                                                                                             |   3   | `[Assumed: verify — proposition UX]`                                                  |
| AC-6  | Fonctionnel     | Une autoévaluation met à jour une seule fois l’historique et l’échéance : À revoir remet le niveau à 0 et fixe +2 min ; Difficile conserve le niveau et fixe +8 min ; Correct avance d’un niveau, Facile de deux sans plafond ; les niveaux 1 à 4 valent 1 h, 4 h, 1 j, 3 j et le niveau 5 et plus vaut 7 j. « Passer » ne modifie ni niveau ni échéance. |   3   | `[Validated — choix du porteur]`                                                      |
| AC-7  | Fonctionnel     | Les statistiques locales affichent, pour le paquet sélectionné, le nombre de questions présentées, le nombre de résultats pour chacune des quatre autoévaluations, les passages, les sollicitations sans résultat, les cartes dues et la prochaine échéance.                                                           |   3   | `[Validated — statistiques demandées ; indicateurs détaillés proposés]`               |
| AC-8  | Négatif         | Le produit ne requiert ni compte, ni API, ni connexion réseau, et n’envoie aucun contenu de fichier, question, réponse ou événement de révision vers un service distant.                                                                                                                                               |   3   | `[Validated — application locale, demande du porteur]`                                |
| AC-9  | Négatif         | Le produit ne comporte aucune fonction de partage, d’audience, de recherche d’autres utilisateurs, de like, de génération IA ou de conversion de document libre.                                                                                                                                                       |   3   | `[Validated — abandon définitif du partage et nouveau périmètre, demande du porteur]` |
| AC-10 | Cas limite      | Si aucun paquet n’est actif ou si le paquet est vide, aucune question n’est présentée et l’interface indique l’action nécessaire à l’utilisateur.                                                                                                                                                                      |   3   | `[Assumed: verify — proposition UX]`                                                  |
| AC-11 | Persistance     | Après fermeture normale et redémarrage, les paquets, la sélection, la fréquence et l’historique de révision sont restaurés à l’identique ; aucun créneau manqué pendant fermeture, veille ou autre indisponibilité n’est rattrapé, et le délai global repart de la reprise. Pendant le verrouillage, le délai continue sans affichage ; une question due peut apparaître au déverrouillage. |   3   | `[Validated — évolution 2026-11-05]`                                                  |

**Complexité :** moyenne, 11 critères couvrant import, gestion locale, fenêtre de sollicitation, persistance et
statistiques. Les exigences détaillées restent réparties dans les spécifications fonctionnelles.

**Définition de terminé :** AC-1 à AC-11 passent sur le poste cible, les scénarios
de [recette](../05-recette-et-livraison.md) sont exécutés, et les choix bloquants
de [06 — Décisions](../06-decisions-et-questions.md) sont résolus avant leur jalon.

## 4. Contexte et décisions

### Profil d’exécution

| Élément                                           | Valeur                              |
|---------------------------------------------------|-------------------------------------|
| Exécutant et décideur                             | Porteur du projet, seul             |
| Connaissance du domaine                           | Forte                               |
| Connaissance technique de l’implémentation future | À vérifier au démarrage du chantier |
| Questions / approbations externes                 | Aucun circuit externe requis        |

### Glossaire

| Terme           | Définition                                                                                                   |
|-----------------|--------------------------------------------------------------------------------------------------------------|
| Carte           | Un enregistrement local contenant une question et la réponse correspondante.                                 |
| Paquet          | Ensemble de cartes importées et révisées comme une unité.                                                    |
| Sollicitation   | Présentation effective d’une question par l’assistant ; un timer sans fenêtre affichée n’en est pas une.     |
| Réponse évaluée | Résultat d’une autoévaluation explicite après consultation de la réponse.                                    |
| Passage         | Question présentée et ignorée/sautée sans la compter comme incorrecte.                                       |
| Donnée locale   | Donnée stockée sur l’appareil par l’application ; cela ne signifie pas automatiquement qu’elle est chiffrée. |

### Décisions et dépendances

Les décisions confirmées et les choix proposés à résoudre figurent
dans [06 — Décisions et questions](../06-decisions-et-questions.md). Aucun service externe, modèle IA, abonnement Azure
ou fournisseur d’identité ne constitue une dépendance de ce produit.

### Contraintes de confidentialité

Le contenu des questions, les réponses, les préférences et l’historique sont privés à l’utilisateur de l’appareil via
les contrôles d’accès locaux du système. Le MVP ne promet pas le chiffrement de bout en bout ni une protection contre un
autre utilisateur ayant accès au même profil système. La télémétrie contenant du contenu de révision est interdite.

## 5. Conditions d’échec

| ID   | Hypothèse à risque                                                                       | Signal observable                                                                                       | Action                                                                                                            | Gravité  |
|------|------------------------------------------------------------------------------------------|---------------------------------------------------------------------------------------------------------|-------------------------------------------------------------------------------------------------------------------|----------|
| FC-1 | Le schéma JSON convient aux cartes réelles.                                              | Le porteur ne peut pas représenter ses cartes avec les champs du schéma versionné.                      | Suspendre le parseur et faire évoluer le schéma avant l’import de son corpus réel.                                | Majeure  |
| FC-2 | Le système d’exploitation permet une sollicitation discrète.                             | La fenêtre vole le focus, est inaccessible ou ne se comporte pas correctement avec verrouillage/veille. | Désactiver la sollicitation automatique jusqu’à correction ; ne pas contourner les protections de l’OS.           | Critique |
| FC-3 | Les données persistent correctement localement.                                          | Après fermeture ou interruption, le paquet ou l’historique est perdu, dupliqué ou corrompu.             | Préserver la base concernée, corriger la persistance et valider restauration/récupération avant reprise.          | Critique |
| FC-4 | Les occasions manquées ne sont pas rattrapées après fermeture, pause ou indisponibilité. | Une ou plusieurs questions s’affichent immédiatement à la reprise ou en rafale.                         | Bloquer les sollicitations jusqu’à ce que l’intervalle global complet après reprise soit écoulé ; valider AST-05. | Majeure  |

**Pire interprétation :** « faire apparaître l’assistant » ne signifie ni voler le focus, ni interrompre une session
verrouillée, ni surveiller l’activité d’autres applications. « Statistiques » ne signifie pas classement ou partage.

## 6. Audit d’ambiguïté

| Question qu’un exécutant pourrait poser                                               | Résolution                                                                                                                                                                                                                           |
|---------------------------------------------------------------------------------------|--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| S’agit-il d’une application cloud ou multi-utilisateur ?                              | Non. Produit personnel local, sans service distant.                                                                                                                                                                                  |
| Doit-elle créer des questions par IA ou extraire les questions d’un PDF ?             | Non. Elle importe des questions-réponses déjà structurées.                                                                                                                                                                           |
| Quel format est pris en charge au premier jalon ?                                     | JSON versionné, décision confirmée ; les champs optionnels du schéma restent à vérifier sur un exemple.                                                                                                                              |
| Quelle plateforme et quelle technologie d’interface ?                                 | Windows uniquement et une application de bureau WPF/C#/.NET sont confirmés ; le compagnon est une surcouche transparente sans cadre classique.                                                                                       |
| L’assistant peut-il rattraper les alertes manquées ?                                  | Non après fermeture, veille, pause ou autre indisponibilité : le délai global complet repart à la reprise. Le verrouillage ne suspend pas le délai, mais bloque tout affichage jusqu’au déverrouillage.                                  |
| Cosmos DB est-il le stockage local ?                                                  | Non. Cosmos DB est un service cloud ; SQLite est retenu comme base locale hors ligne.                                                                                                                                                |
| Quelles langues ?                                                                     | Interface FR/EN ; les questions/réponses importées ne sont pas traduites.                                                                                                                                                            |
| L’assistant est-il activé au redémarrage et la première question est-elle immédiate ? | Le réglage reste conservé, aucun démarrage Windows n’est installé ; après lancement manuel, attendre un intervalle complet. À la première activation manuelle en session active, afficher immédiatement si une carte est admissible. |
| Quel ordre appliquer quand plusieurs cartes sont dues ?                               | Proposition d’échéance la plus ancienne puis identifiant stable, à confirmer avant le moteur de sélection ; voir Q-6 du registre.                                                                                                    |
| Que signifie une statistique de réponse ?                                             | Les métriques proposées sont définies dans la spécification 03 ; passage distinct d’une réponse à revoir.                                                                                                                            |

Les décisions encore ouvertes sur le framework, le schéma JSON réel, le stockage SQLite et quelques détails
d’interaction sont consignées au registre avec leur moment de résolution. La plateforme, la cadence, les délais
adaptatifs et les langues sont confirmés.

**Score Zero-Question :** 0 question non recensée ; choix proposés assignés au porteur avec jalons. **État :**
spécification exploitable pour cadrage ; l’architecture technique ne doit pas être figée avant résolution des décisions
bloquantes.

## 7. Conseils d’implémentation non prescriptifs

Livrer d’abord l’import/aperçu et la persistance d’un paquet, puis la révision manuelle, ensuite la sollicitation
planifiée et enfin les statistiques. Garder les données de révision et le minuteur testables sans horloge réelle ni
attente réelle. Ne pas réintroduire un serveur uniquement pour réutiliser une architecture antérieure.

## Registre d’hypothèses

| ID  | Hypothèse                                                                                                       | Confiance | Éléments                                                                                      | Invalidation                                                                        |
|-----|-----------------------------------------------------------------------------------------------------------------|:---------:|-----------------------------------------------------------------------------------------------|-------------------------------------------------------------------------------------|
| A-1 | Le format JSON versionné est adapté aux fichiers de questions-réponses utilisés par le porteur.                 |     H     | Le porteur a explicitement choisi JSON ; le schéma doit encore être éprouvé avec son contenu. | Les fichiers utilisés ne peuvent être exportés ou préparés raisonnablement en JSON. |
| A-2 | Une application Windows locale est la cible de départ.                                                          |     H     | Le porteur a confirmé Windows uniquement.                                                     | Le porteur révise explicitement la décision de plateforme.                          |
| A-3 | Un rythme global de sollicitations peut coexister avec un intervalle de répétition différent pour chaque carte. |     H     | Le porteur a confirmé une cadence globale et une règle liée à l’autoévaluation.               | Les essais montrent que cette distinction empêche le rythme de révision souhaité.   |
| A-4 | Les statistiques élémentaires d’exposition et d’autoévaluation sont suffisantes au MVP.                         |     M     | Aucun indicateur précis n’a encore été demandé.                                               | Le porteur demande des courbes, périodes, séries ou mesures différentes.            |

## Auto-critique

1. **Schéma JSON trop restrictif** — si les cartes réelles nécessitent des champs non prévus, l’utilisateur devra
   transformer son contenu ou perdre des informations. Signal : le premier exemple réel ne se représente pas avec le
   schéma v1.
2. **Sollicitation intrusive** — une fenêtre fréquente peut nuire au travail. Signal : l’utilisateur met immédiatement
   en pause ou ferme la fonction dans les essais.
3. **Statistiques mal interprétées** — l’autoévaluation n’est pas une mesure objective de maîtrise. Signal : des
   indicateurs sont utilisés comme score de réussite à une certification.

## Déclencheurs de révision

1. Les fichiers d’étude réels ne sont pas représentables raisonnablement avec le schéma JSON — revoir S-1 et la
   spécification 01.
2. L’utilisateur demande un fonctionnement sur macOS, Linux ou mobile — revoir la décision plateforme et la
   spécification 04.
3. Le rythme global et l’intervalle adaptatif par carte doivent être un seul réglage — revoir AC-4 et la spécification
   02.
4. Des données doivent être synchronisées ou partagées — rouvrir le périmètre dans une nouvelle spécification, sans
   considérer l’ancienne plateforme de partage comme implicitement réactivée.
