# Certif Buddy — décisions et questions ouvertes

Version 1.4 — Q-6 confirmé avant l’implémentation de la sélection des cartes.

## 1. Décisions confirmées

| ID | Décision | Source |
|---|---|---|
| D-1 | Abandon définitif de toute fonctionnalité de partage d’information ou de ressources. | `[Validated — demande du porteur, 19/10/2026]` |
| D-2 | Le produit importe des questions-réponses préexistantes, propose le choix du paquet, la fréquence des sollicitations et des statistiques. | `[Validated — demande du porteur, 19/10/2026]` |
| D-3 | Le produit fonctionne localement pour le moment. | `[Validated — demande du porteur, 19/10/2026]` |
| D-4 | Aucun partage, compte distant, rôle d’entreprise, API/Azure ou génération IA ne fait partie du périmètre refondu. | `[Validated — conséquence directe du périmètre, 19/10/2026]` |
| D-5 | JSON est le format initial d’import des questions-réponses. | `[Validated — demande du porteur, 19/10/2026]` |
| D-6 | Les cartes doivent être reproposées à des intervalles qui dépendent de l’autoévaluation de l’utilisateur. | `[Validated — demande du porteur, 19/10/2026]` |
| D-7 | La première version cible Windows uniquement. | `[Validated — choix du porteur]` |
| D-8 | La cadence globale est de 10 minutes par défaut, réglable de 1 minute à 2 heures. | `[Validated — choix du porteur]` |
| D-9 | L’interface est disponible en français et en anglais ; les cartes importées ne sont pas traduites. | `[Validated — choix du porteur]` |
| D-10 | « À revoir » rend la carte admissible après 2 minutes et remet son niveau à 0 ; « Difficile » la rend admissible après 8 minutes sans changer son niveau ; « Correct » avance d’un niveau et « Facile » de deux. Les niveaux 1 à 5 correspondent à 1 h, 4 h, 1 j, 3 j et 7 j. | `[Validated — choix du porteur]` |
| D-11 | Aucun rattrapage de sollicitations manquées après fermeture, pause, veille, verrouillage ou autre indisponibilité. Le délai global repart à la reprise. | `[Validated — choix du porteur]` |
| D-12 | Le format d’import MVP est le contrat JSON v1 : `format`, `schemaVersion`, `title`, `cards`, avec `question` et `answer` requis par carte et `explanation`, `language`, `tags` facultatifs. | `[Validated — proposition acceptée par le porteur]` |
| D-13 | L’interface de bureau est une application WPF en C#/.NET avec un compagnon transparent, flottant, animé et sans cadre classique. | `[Validated — proposition acceptée par le porteur]` |
| D-14 | SQLite est le stockage structuré du MVP ; Cosmos DB est écarté car il s’agit d’un service cloud incompatible avec la cible hors ligne. | `[Validated — proposition acceptée par le porteur]` |
| D-15 | L’assistant ne démarre pas avec Windows. Le réglage d’activation est conservé ; au lancement manuel avec ce réglage actif, attendre un intervalle global complet avant la première sollicitation. | `[Validated — réponse du porteur à Q-4]` |
| D-16 | Lors de la première activation manuelle pendant une session active, afficher immédiatement la première carte admissible, s’il en existe une. | `[Validated — réponse du porteur à Q-5]` |
| D-17 | Parmi les cartes admissibles, choisir l’échéance la plus ancienne ; départager les égalités par identifiant stable en ordre ordinal croissant, sans aléatoire. | `[Validated — confirmation du porteur pour Q-6, 19/10/2026]` |

Les délais de 2 et 8 minutes rendent une carte admissible ; ils ne garantissent pas son affichage à cet instant. L’affichage reste soumis à la cadence globale. Par exemple, avec la cadence par défaut de 10 minutes, une carte rendue admissible 2 minutes après une réponse attendra le prochain créneau global autorisé.

## 2. Propositions techniques ou fonctionnelles — acceptées

| ID | Proposition acceptée | Source / limite |
|---|---|---|
| P-1 | Prévisualiser, corriger ou exclure les cartes invalides et confirmer explicitement la création du paquet. | `[Validated — proposition acceptée]` |
| P-2 | Afficher une carte à la fois, révéler la réponse sur demande, puis proposer les quatre autoévaluations et l’action distincte « Passer ». | `[Validated — proposition acceptée]` |
| P-3 | Afficher des statistiques personnelles de sollicitations, autoévaluations, passages, cartes dues et prochaine échéance par paquet. | `[Validated — proposition acceptée]` |

Le contenu détaillé du contrat JSON v1 est fixé dans la spécification 01 et le schéma JSON Schema associé. Le porteur doit fournir un exemple de corpus réel pour vérifier son adéquation avant de figer définitivement l’implémentation ; cela ne remet pas en cause le format JSON confirmé.

## 3. Question fonctionnelle résolue

| ID | Question | Proposition par défaut | Responsable / moment |
|---|---|---|---|
| Q-6 | Quel ordre appliquer quand plusieurs cartes sont dues ? | Échéance la plus ancienne, puis identifiant stable en ordre ordinal croissant ; aucune sélection aléatoire. | Confirmée par le porteur avant l’implémentation du moteur de sélection (19/10/2026). |

Les choix de plateforme, stockage, format, cycle de vie et ordre de sélection sont décidés. L’adéquation du schéma aux cartes réelles reste une vérification de données, pas un choix de format en suspens.

## 4. Éléments explicitement retirés

Ne plus traiter comme exigences ou décisions actives : Clerk, Azure, Entra, API backend, portail web comme produit final, entreprise unique, 100 utilisateurs, audiences privée/tous/personnes désignées, fichier partagé, likes, popularité, signalement, révocation, licences de partage, Blob Storage, conversion IA de documents, jobs de conversion, commentaires, retex, rôle maintenance, tableaux de managers, synchronisation et rétention cloud. CSV n’est pas retenu pour le MVP ; JSON est le format initial.

Le code déjà présent peut contenir ces éléments ; leur présence dans le code ne les réactive pas comme exigences produit.

## 5. Hypothèses à surveiller

| ID | Hypothèse | Niveau | Signal d’invalidation |
|---|---|:---:|---|
| A-1 | Le schéma JSON v1 représente les questions-réponses réelles du porteur. | M | Les cartes réelles nécessitent des champs ou types non prévus ; vérifier un échantillon avant le parseur final. |
| A-2 | Le créneau global de présentation peut être indépendant de l’admissibilité individuelle des cartes. | H | Les premiers essais montrent que la distinction empêche le rythme de révision souhaité. |
| A-3 | Le prototype WPF pourra satisfaire l’exigence d’overlay transparent, mobile et non intrusif sous Windows. | M | Le prototype intercepte les clics, vole le focus ou échoue en multi-écran. |

Si deux hypothèses ou plus sont invalidées par les premières utilisations, revoir le périmètre avant de poursuivre l’architecture.

## 6. Historique de cadrage

| Version | Évolution |
|---|---|
| 0.x | Produit précédemment orienté partage de ressources, conversion documentaire assistée et infrastructure cloud. Retiré de la cible. |
| 1.0 — 19/10/2026 | Refonte vers une application locale personnelle d’import, de révision à fréquence choisie et de statistiques. |
| 1.1 — 19/10/2026 | JSON retenu comme format initial ; répétition espacée selon autoévaluation ajoutée au périmètre. |
| 1.2 | Windows uniquement, interface FR/EN, cadence 10 min (réglable de 1 min à 2 h), barème de répétition, non-rattrapage et recommandation SQLite intégrés. |
| 1.3 | Contrat JSON v1, WPF, SQLite, activation manuelle, attente au redémarrage et première sollicitation immédiate à la première activation confirmés ; Q-6 demeure à confirmer. |
| 1.4 | Q-6 confirmé : échéance la plus ancienne, puis identifiant stable en ordre ordinal croissant. |
