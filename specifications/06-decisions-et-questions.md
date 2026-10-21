# Certif Buddy — décisions et questions ouvertes

Version 2.4 — séries configurables et plan B local pour les assets avatar.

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
| D-18 | La beta organise l’application en quatre espaces : accueil, paquets/questions, statistiques graphiques et avatar ; l’interface reste moderne avec un compagnon pixel art. | `[Validated — réponse du porteur, 20/10/2026]` |
| D-19 | L’accueil expose le démarrage, l’interruption (désactivation) et le réglage de cadence de révision. | `[Validated — demande du porteur, 20/10/2026]` |
| D-20 | La gestion beta ajoute l’édition directe des questions-réponses des paquets ; les statistiques ajoutent l’évolution temporelle et la répartition par autoévaluation. | `[Validated — réponse du porteur, 20/10/2026]` |
| D-21 | L’utilisateur choisit un avatar parmi plusieurs presets ; les animations à prévoir sont repos, déplacement, apparition/disparition, demande, réflexion, célébration et sommeil/pause. | `[Validated — réponse du porteur, 20/10/2026]` |
| D-22 | Lorsque l’avatar est masqué et qu’une question planifiée devient due, il apparaît au bord de l’écran avec une invitation ; le clic le restaure et affiche la question. | `[Validated — réponse du porteur, 20/10/2026]` |
| D-23 | Une interaction volontaire avec l’avatar peut demander une question immédiatement en ignorant uniquement le compteur global ; la carte doit toujours être admissible selon sa répétition individuelle. | `[Validated — réponse du porteur, 20/10/2026]` |
| D-24 | Atelier est prioritaire pendant le développement pour produire et exporter les assets ; Certif Buddy n’exécute aucun outil d’auteur à l’usage. Le repli local conditionnel est défini en D-39. | `[Validated — réponse du porteur, 20/10/2026 ; complétée le 21/10/2026]` |
| D-25 | La période des graphiques est réglable, avec les 30 derniers jours affichés par défaut. | `[Validated — réponse du porteur, 20/10/2026]` |
| D-26 | La suppression confirmée d’une question supprime aussi son état de répétition et son historique de révision associé. | `[Validated — réponse du porteur, 20/10/2026]` |
| D-27 | La demande immédiate se déclenche par un clic bref sur le compagnon ; un geste dépassant le seuil système Windows conserve le déplacement par glisser-déposer. | `[Validated — réponse du porteur, 20/10/2026]` |
| D-28 | La beta livre exactement trois avatars prédéfinis. | `[Validated — réponse du porteur, 20/10/2026]` |
| D-29 | Depuis l’accueil, « Interrompre » désactive l’assistant ; l’action « Démarrer » le réactive. | `[Validated — réponse du porteur, 20/10/2026]` |
| D-30 | Si une question est affichée au moment d’interrompre l’assistant, elle est fermée et enregistrée une seule fois comme « sans résultat ». | `[Validated — réponse du porteur, 20/10/2026]` |
| D-31 | Les graphiques regroupent les événements par jour jusqu’à 30 jours, par semaine de 31 à 180 jours, puis par mois au-delà ; les jours calendaires suivent le fuseau local de l’appareil. | `[Validated — réponse du porteur, 20/10/2026]` |
| D-32 | L’interface vise WCAG 2.1 AA : contraste minimum de 4,5:1 pour le texte courant et de 3:1 pour le grand texte et les composants graphiques. | `[Validated — réponse du porteur, 20/10/2026]` |
| D-33 | L’accueil permet de régler X questions par série : entier supérieur ou égal à 1, valeur par défaut 1, sans maximum métier ; ce réglage est conservé avec la cadence Y. | `[Validated — demande du porteur, 21/10/2026]` |
| D-34 | Une série présente les cartes une à une ; après sa fin, attendre Y minutes avant la série suivante. Exemple : une série de 3 questions de 9 h à 9 h 04 avec Y = 10 donne la prochaine série au plus tôt à 9 h 14. | `[Validated — clarification du porteur, 21/10/2026]` |
| D-35 | Si moins de X cartes admissibles distinctes sont disponibles, présenter seulement celles-ci ; ne pas attendre X cartes et ne répéter aucune carte dans une même série. | `[Validated — réponse du porteur, 21/10/2026]` |
| D-36 | Le clic de demande immédiate sur l’avatar présente une seule question admissible, quel que soit X ; le clic sur l’invitation de retour commence au contraire la série planifiée. | `[Validated — réponse du porteur, 21/10/2026 ; distinction rappel/demande volontaire]` |
| D-37 | Fermer la bulle termine la série en cours ; seule la question ouverte est enregistrée comme « sans résultat », puis le délai Y repart de la fermeture. | `[Validated — réponse du porteur, 21/10/2026]` |
| D-38 | Modifier X pendant une série n’en change pas la cible ; la nouvelle valeur s’applique à la série suivante. | `[Validated — réponse du porteur, 21/10/2026]` |
| D-39 | Si le spike Atelier échoue avec preuves, le porteur peut autoriser un plan B de génération locale par scripts et sources pixel art versionnées, sans autre éditeur obligatoire. Cet accord de principe ne vaut pas activation : la bascule exige sa validation explicite, puis une qualification WPF de la voie retenue. Trois presets, sept familles d’animations, exports locaux et absence d’outil d’auteur au runtime restent obligatoires. | `[Validated — choix du porteur par formulaire, 21/10/2026 ; détails techniques à qualifier selon la spécification 09]` |
| D-40 | Atelier 0.2.0, exécuté sous WSL2 sur le poste d’auteur, est la chaîne qualifiée pour les assets avatar ; le plan B est non applicable. La mascotte alpha n’est pas conservée : les presets beta sont de nouveaux personnages. | `[Validated — porteur, 21/10/2026, sur preuves BETA-US-019 ; spécification 09 D-AV-8 et D-AV-9]` |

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

Les choix alpha de plateforme, stockage, format, cycle de vie et ordre de sélection sont décidés. La beta remplace l’attente entre chaque question planifiée par une attente après chaque série ; les échéances individuelles et l’absence de rattrapage restent inchangées. Les règles des séries, y compris la fermeture de bulle et la modification de X en cours de série, sont confirmées dans la spécification 08. Le story-board détaillé et la qualification de la chaîne d’auteur (Atelier prioritaire ou scripts locaux après accord de bascule) restent des travaux de conception et de validation technique dans la spécification 09.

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
| 2.5 — 21/10/2026 | Chaîne d’auteur Atelier qualifiée vers WPF (BETA-US-019) ; plan B non applicable ; nouvelle mascotte demandée en remplacement de l’avatar alpha. |
| 2.4 — 21/10/2026 | Plan B local des assets avatar accepté en principe ; activation après échec documenté d’Atelier et validation du porteur, puis qualification technique sans réduction du périmètre. |
| 0.x | Produit précédemment orienté partage de ressources, conversion documentaire assistée et infrastructure cloud. Retiré de la cible. |
| 1.0 — 19/10/2026 | Refonte vers une application locale personnelle d’import, de révision à fréquence choisie et de statistiques. |
| 1.1 — 19/10/2026 | JSON retenu comme format initial ; répétition espacée selon autoévaluation ajoutée au périmètre. |
| 1.2 | Windows uniquement, interface FR/EN, cadence 10 min (réglable de 1 min à 2 h), barème de répétition, non-rattrapage et recommandation SQLite intégrés. |
| 1.3 | Contrat JSON v1, WPF, SQLite, activation manuelle, attente au redémarrage et première sollicitation immédiate à la première activation confirmés ; Q-6 demeure à confirmer. |
| 1.4 | Q-6 confirmé : échéance la plus ancienne, puis identifiant stable en ordre ordinal croissant. |
| 2.0 — 20/10/2026 | Première cadrage beta : quatre espaces UI, édition directe des questions, deux catégories de graphiques, presets pixel art, animations, rappel après masquage, relance immédiate limitée aux cartes admissibles et Atelier en outil de création d’assets. |
| 2.1 — 20/10/2026 | Période des graphiques réglable (30 jours par défaut), suppression des historiques avec la carte, clic court distinct du drag, trois presets et interruption par désactivation confirmés. |
| 2.2 — 20/10/2026 | Interruption d’une question ouverte enregistrée comme « sans résultat », regroupement graphique adaptatif (jour/semaine/mois) et seuils WCAG 2.1 AA confirmés. |
| 2.3 — 21/10/2026 | Nombre X de questions configurable (1 par défaut, sans maximum métier), attente Y après la fin d’une série, séries partielles sans doublon et demande manuelle d’une seule question confirmés. Fermer la bulle termine la série ; modifier X ne concerne que la suivante. |
