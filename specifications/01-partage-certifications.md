# Spécification — partager et retrouver des ressources autorisées

> **Type :** produit/fonctionnalité. **Principaux :** F1/F2/F3/F4 ; **support :** F5/F6.
> **Version :** 0.2, POC solo. **Décideur et exécutant :** porteur du projet.
> **Statut :** cadrage confirmé, règles détaillées proposées ; aucun approbateur externe.
> **Score Zero-Question :** 0 question non consignée ; propositions identifiées, pas de preuve d'implémentation.

## Guide de lecture et notation

Produit/UX : §1–3. Développement et tests, réalisés par le porteur : §2–5 et §7.
`[Validated]` = confirmé dans la conversation ; `[Assumed: verify]` = proposition au porteur ; `[Unknown: TBD]` = inconnu à résoudre au moment indiqué. H/M/L = confiance forte/moyenne/faible. Score 3 = critère binaire non encore exécuté. Contexte : [PRD](tasks/prd-certif-buddy.md).

## 1. Résultat attendu

Un collaborateur retrouve, consulte, télécharge et apprécie uniquement les ressources qui lui sont accessibles, sans accéder aux cartes ni à la progression de ses collègues. `[Validated]`

**Vérification :** comptes auteur A, destinataire B et non-destinataire C ; partage, recherche, téléchargement, like et révocation. **Score :** 3.

## 2. Périmètre

### Inclus

| Capacité | Règle | Critères |
|---|---|---|
| Catalogue | Organisme, code, titre, version, langue et statut actif/obsolète | PART-01 |
| Contributions | Set de questions avec fichiers, outil/lien ou retex | PART-02/03 |
| Audience | Privée, tous les comptes admis ou personnes désignées ; fichiers hérités | PART-04/05 |
| Likes | Fichier logique ou outil ; tri populaire et récent | PART-06/07 |
| Retrait et avertissements | Interdictions affichées, signalement et retrait manuel, sans antivirus | PART-08/09 |

Capacités `[Validated]` ; modalités ci-dessous `[Assumed: verify — porteur, H, avant réalisation du partage]`.

### Audience et cycle de vie proposés

- Audience par **contribution**, commune à ses fichiers et versions ; s'applique aussi aux outils et retex.
- Brouillon visible seulement par l'auteur. Audience initiale privée ; publication explicite pour « tous » ou « personnes désignées ». Une contribution publiée privée reste accessible à son seul auteur.
- Destinataires : comptes actifs déjà inscrits dans l'application ; sélection par nom et adresse professionnelle. Pas d'invitation externe ni de recherche Graph globale au POC.
- L'auteur choisit l'audience et reste seul éditeur. Un destinataire peut consulter, télécharger, liker et créer ses cartes privées ; il ne peut ni modifier l'original ni étendre son audience.
- Un set contient un ou plusieurs **fichiers logiques**, chacun avec versions binaires immuables et version courante explicite. Les likes restent attachés au fichier logique, pas à chaque binaire.
- Toutes les versions d'un fichier héritent de l'audience actuelle. Changer l'audience ou retirer la contribution coupe les nouveaux accès dès la validation de la mutation en base.
- Une contribution retirée reste identifiable par son auteur pour gestion, mais son contenu n'est plus téléchargeable/convertible et elle n'est plus likable, même par lui. La réouverture nécessite une republication explicite.
- Une requête de téléchargement déjà autorisée et en cours peut se terminer ; pas de lien de téléchargement permanent ni de cache partagé.
- Une conversion non encore confirmée nécessite encore l'accès à la source ; après révocation, elle ne peut plus afficher les extraits ni créer un paquet. Le paquet **déjà confirmé** reste une copie privée utilisable, avec son contenu et sa provenance minimale. `[Validated — conservation des copies ; Assumed: verify — frontière à la confirmation]`
- Retrait ou suppression source ne rappelle pas les copies déjà téléchargées/exportées. Le POC ne fournit pas de bouton « repartager l'original » aux destinataires ; il ne peut empêcher une redistribution manuelle hors outil.

### Likes et tri proposés

- Un like par utilisateur et cible, retirable ; pas d'auto-like pour l'auteur.
- Cible : `SharedFile` pour un fichier, contribution de type outil pour un outil ; aucun like au niveau du set ni des retex.
- Compteur = likes des comptes actifs ayant **encore accès** à la cible publiée. Une révocation exclut donc leurs likes du compteur sans les supprimer ; un accès rétabli les réinclut.
- Pas de liste nominative des personnes ayant liké. Les réponses exposent seulement `likeCount` et `likedByMe`.
- Tri populaire : compteur décroissant, date de publication décroissante, identifiant croissant ; tri récent : date de publication décroissante, identifiant croissant.
- Recherche, pagination, totaux et tri ne considèrent que les contributions autorisées. Un catalogue de certifications commun n'affiche pas de compteur global révélant des contributions cachées.
- La popularité mesure l'utilité perçue, pas la validité des réponses. Après nouvelle version, les likes hérités ne valent pas approbation de cette version.

### Exclusions et dépendances

Commentaires, followers, classement de contributeurs, coédition, groupes dynamiques, invitations externes et synchronisation Teams/SharePoint : aucun besoin POC confirmé. Pas d'ACL différente par fichier d'un même set ; créer une autre contribution si les audiences diffèrent. `[Assumed: verify — porteur, H]`

Antivirus et approbation préalable des publications : explicitement hors POC. `[Validated]` Les autorisations ne sont pas exclues : elles sont indispensables au partage nominatif.

OUT `[depends-on: comptes Clerk sur invitation et stockage Azure — statut: instance Clerk à configurer]` : contrats dans l'[architecture](04-architecture-donnees-api-azure.md).

## 3. Critères d'acceptation

| ID | Type | Critère | Score | Annotation |
|---|---|---|---|---|
| PART-01 | Comportement | Rechercher code/titre et filtrer organisme/langue/statut donne les certifications correspondantes ; les listes de ressources et leurs totaux n'incluent aucune contribution inaccessible | 3 | `[Validated — recherche ; Assumed: verify — filtres]` |
| PART-02 | Comportement | Un set exige titre, certification, langue, description, provenance, déclaration de droits et ≥1 fichier ; un outil exige titre, URL HTTPS et description ; un retex exige titre et texte | 3 | `[Assumed: verify — porteur]` |
| PART-03 | Limite | Un brouillon reste visible seulement par l'auteur ; publier vérifie champs/type/taille/droits déclarés, sans attendre un verdict antivirus ; une nouvelle version ne remplace pas le binaire précédent | 3 | `[Validated — absence de scan ; Assumed: verify — cycle]` |
| PART-04 | Comportement | Après partage nominatif de A vers B, B consulte/télécharge/convertit ; C ne voit rien de cette ressource dans recherche, compteurs, liste populaire, métadonnées, contenu ou tentative de like | 3 | `[Validated — partage ciblé]` |
| PART-05 | Négatif | B ne peut modifier ni audience ni original ; après révocation, ses nouveaux accès et la confirmation d'un brouillon dérivé échouent ; son paquet confirmé avant révocation reste utilisable | 3 | `[Validated — révocation ; Assumed: verify — brouillon]` |
| PART-06 | Limite | Deux ajouts du même like, y compris concurrents, donnent un seul like ; deux retraits laissent zéro like ; auto-like et like retex sont refusés explicitement | 3 | `[Validated — likes ; Assumed: verify — règles]` |
| PART-07 | Comportement | Le compteur exclut comptes inactifs et likes sans accès courant ; le tri populaire et les égalités suivent §2 ; la pagination ne répète pas une cible sur un jeu de données inchangé | 3 | `[Assumed: verify — porteur]` |
| PART-08 | Négatif | Dépôt et téléchargement affichent interdictions et absence d'analyse ; aucun badge « sain » n'est présenté ; type incohérent, format exclu ou taille >20 Mio est refusé ; aucun script/macro n'est exécuté | 3 | `[Validated — pas de scan ; Assumed: verify — limite]` |
| PART-09 | Comportement | Un lecteur autorisé peut signaler une ressource avec motif ; le porteur peut la retirer sans workflow d'approbation ni accès fonctionnel à la progression d'un collègue | 3 | `[Assumed: verify — porteur]` |
| PART-10 | Non fonctionnel | Sur 5 000 contributions synthétiques, 100 inscrits, 20 sessions simultanées, p95 lectures API catalogue ≤1 s pendant 10 min après échauffement ; attente démarrage et téléchargements mesurés à part | 3 | `[Assumed: verify — objectif POC]` |

**Terminé :** dix critères démontrés par le développeur ; aucun compte rendu de test n'est livré ici.

## 4. Contexte et décisions

Exécutant : développeur unique, aidé éventuellement d'un agent. Décisions produit et techniques : porteur, sans validation externe.

| Terme | Définition |
|---|---|
| Contribution | Un set, un outil ou un retex appartenant à un auteur |
| Fichier logique | Ressource stable avec plusieurs versions et un compteur de likes commun |
| Audience | Droit courant de consulter une contribution, pas propriété d'une copie personnelle |
| Retrait | Fin de la consultation source, pas rappel des copies |

Contraintes confirmées : .NET/Azure, FR/EN et progression privée. Dépendances techniques encore non réalisées : comptes, SQL et Blob ; le porteur les configure avant tests intégrés.

**Mention proposée, FR/EN :**

> Partagez uniquement des contenus que vous êtes autorisé à diffuser. Fichiers malveillants, données confidentielles non autorisées et contenus d'examen diffusés en violation de leurs conditions sont interdits. Aucun scan antivirus n'est effectué dans ce POC ; les fichiers ne sont pas garantis sûrs.

> Share only content you are authorized to distribute. Malicious files, unauthorized confidential data and exam content disclosed in breach of its terms are prohibited. This POC does not perform antivirus scanning; files are not guaranteed safe.

`[Assumed: verify — libellés, porteur]` Une mention ne constitue pas un contrôle des droits ou une protection antivirus.

## 5. Conditions d'échec

| Type | Signal | Action du porteur | Gravité |
|---|---|---|---|
| Autorisation | C obtient titre, compteur ou binaire privé de A | Suspendre le partage concerné, corriger tous les chemins d'accès et rejouer la matrice A/B/C | Critique |
| Processus | On attend de rappeler une copie déjà exportée | Ne pas promettre cette capacité ; revoir le besoin avant d'ajouter une contrainte de révocation | Majeure |
| Données | Un type de fichier indispensable est rejeté | Examiner un exemple autorisé et élargir explicitement les formats, sans supprimer les bornes de parsing | Majeure |

**Pire interprétation :** « connecté à l'entreprise » ne signifie pas autorisé à tout lire ; « sans scan » ne signifie pas « sans limite ».

## 6. Audit d'ambiguïté

| Question | Résolution |
|---|---|
| Qui tranche et teste ? | Le porteur seul |
| Les copies survivent-elles au retrait ? | Oui, si paquet confirmé avant retrait ; fichier déjà téléchargé non rappelable |
| Likes par version ou fichier ? | Fichier logique, proposition explicite §2 |
| Comment choisir les destinataires ? | Comptes inscrits uniquement, proposition ; annuaire complet hors POC |

**Score :** 0 question non consignée ; règles proposées à ajuster avant leur implémentation, pas de blocage administratif.

## 7. Conseils d'implémentation

Autorisation commune réutilisée par requêtes de liste et actions objet, sans filtrage seulement côté React. Index SQL sur audience, destinataires et likes ; rendu texte/Markdown sûr. Ne pas récupérer les URL d'outils côté serveur pour générer des aperçus.

Jalon : A publie, B consulte/like, C ne voit rien, puis A révoque B. Risques : oubli d'un endpoint (M/H), redistribution hors outil (H/H), popularité d'une ancienne version (H/M).

## Tensions ouvertes

Protection ciblée contre simplicité : pas de DRM ni de rappel d'exports. Le choix confirmé privilégie le contrôle des nouveaux accès ; tout besoin contraire doit être tranché par le porteur avant extension.

## Registre d'hypothèses

| Hypothèse | Confiance | Invalidation observable |
|---|---|---|
| Audience au niveau contribution suffisante `[Assumed: verify]` | H | Besoin d'audiences différentes dans un même set |
| Destinataires déjà inscrits suffisants `[Assumed: verify]` | M | Partage nécessaire avant première connexion |
| Limite 20 Mio suffisante `[Assumed: verify]` | M | Corpus courant dépassant cette taille |

## Auto-critique contradictoire

1. **Likes hérités :** l'ancienne version peut avoir acquis sa popularité ; afficher date/version et revoir la granularité si les retours signalent un classement trompeur.
2. **Avertissement seul :** un fichier malveillant n'est pas détecté ; un incident impose de suspendre sa diffusion et de reconsidérer le scan.
3. **Accès nominatif limité :** les comptes non inscrits ne sont pas sélectionnables ; mesurer ce frein avant d'ajouter une dépendance Graph.

## Déclencheurs de révision

1. Besoin de partager à des groupes/externes → revoir audiences et sélection §2.
2. Incident fichier ou diffusion élargie → revoir PART-08 et protection avant ouverture.
3. Besoin de rappel des copies → revoir PART-05, conversion et exports, sans prétendre contrôler les fichiers hors application.
