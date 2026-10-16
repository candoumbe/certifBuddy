# Spécification — convertir une source autorisée en cartes personnelles

> **Type :** produit/fonctionnalité et workflow de traitement. **Principaux :** F1/F2/F3/F4 ; **support :** F5/F6.
> **Version :** 0.2, POC solo. **Décideur/exécutant :** porteur.
> **Statut :** format natif confirmé ; corpus et modèle IA à expérimenter.
> **Score Zero-Question :** 0 question non consignée ; inconnues techniques au §6.

## Guide de lecture et notation

Parcours/éditeur : §1–3. Extraction/API et tests par le développeur : §2–5/7 et annexe.
`[Validated]` = confirmé dans la conversation ; `[Assumed: verify]` = proposition au porteur ; `[Unknown: TBD]` = information à obtenir au moment indiqué. H/M/L = confiance forte/moyenne/faible. Score 3 = résultat binaire à vérifier, pas test déjà réalisé. Voir le [PRD](tasks/prd-certif-buddy.md).

## 1. Résultat attendu

Un utilisateur transforme une source accessible en paquet personnel relu et confirmé, révisable dans Certif Buddy et exportable/réimportable en JSON sans perdre le contenu des cartes supportées. `[Validated]`

**Vérification :** source → aperçu → correction/confirmation → export/réimport → comparaison des cartes. **Score :** 3.

## 2. Périmètre

### Formats et frontières

Capacités générales `[Validated]` ; profils techniques `[Assumed: verify — porteur, H, avant chaque parseur]`.

| Format | Entrée prise en charge | Limites annoncées |
|---|---|---|
| CSV | UTF-8, séparateur choisi/confirmé, guillemets et retours à la ligne ; mapping colonnes | Pas d'encodage deviné silencieusement |
| XLSX | Feuille/en-tête choisis, cellules texte/nombres | Formules signalées à remplacer, jamais exécutées ; pas de XLS/XLSM |
| DOCX | Paragraphes/tableaux textuels dans l'ordre extrait | Pas de DOC, ni fidélité de mise en page ; images ignorées avec bilan |
| PDF | Couche texte et numéros de pages | Pas d'OCR ; ordre des colonnes/tableaux à vérifier dans l'aperçu |
| JSON Certif Buddy v1 | Schéma de l'annexe, Basic et QCM | Version inconnue refusée, aucune confiance dans les IDs/droits contenus dans le fichier |

**Anki/APKG : hors POC, sans bibliothèque ni recette de compatibilité requise.** `[Validated — clarification]` Le JSON est un contrat propre à Certif Buddy et non un format universel.

IN : upload privé ou sélection d'une version partagée autorisée, mapping structuré sans IA, extraction documentaire assistée par IA Azure, éditeur, paquet privé versionné, import/export natif.

OUT : OCR, médias indispensables, documents chiffrés, macros/scripts, cloze, traduction automatique, recherche web, génération de réponses externes, synchronisation AnkiWeb et transfert d'historique de révision. Ces fonctions ne sont pas nécessaires pour démontrer le parcours POC.

### Cartes et validation utilisateur

- Basic : question, réponse non vide, explication optionnelle.
- QCM : énoncé, ≥2 choix identifiés, ensemble non vide de choix corrects, explication optionnelle. Indiquer si une ou plusieurs réponses sont attendues.
- Chaque carte porte langue `fr` ou `en`, tags et référence à la source quand disponible. Les contenus ne sont pas traduits avec l'interface.
- CSV/XLSX : question/réponse requises pour Basic ; QCM avec colonnes `choices` et `correctChoiceIds` en JSON, plus `type`, `explanation`, `language`, `tags` optionnels ; feuille/ligne conservées.
- PDF/DOCX : propositions IA clairement étiquetées, avec fichier/version, page ou paragraphe/tableau et extrait. Une réponse absente reste nulle et « à compléter ».
- L'utilisateur modifie, approuve ou exclut les candidats ; aucun candidat n'est approuvé par défaut. Une approbation en lot est possible par action explicite, pas par simple ouverture de l'aperçu.
- Confirmer le paquet exige ≥1 carte incluse, toutes complètes et approuvées. L'auteur de ses propres corrections en reste responsable ; provenance d'une réponse saisie manuellement marquée « complétée par l'utilisateur », pas attribuée faussement au document.

Validation humaine `[Validated — décision initiale maintenue]` ; types/mapping et détails `[Assumed: verify — porteur, H]`.

### Accès, versions et révocation

`[Validated]` Le paquet confirmé est une copie privée ; pas de synchronisation automatique de l'original ni de rappel après retrait du partage.

`[Assumed: verify — porteur, H]` L'accès source est vérifié au lancement du job, à chaque consultation d'un brouillon et atomiquement à sa confirmation. Source retirée ou accès révoqué avant confirmation : aucun nouveau paquet, code `source_access_revoked` ; candidats/extraits non consultables, nettoyage suivant rétention. Un job ne devient pas lecteur privilégié de sources retirées, même si son propriétaire est l'auteur.

Un paquet confirmé conserve ses cartes et provenance minimale copiées, même si la source devient inaccessible ; l'interface ne fournit plus de lien actif vers l'original. Modifier une carte crée une version, sans transférer silencieusement sa progression.

### Limites initiales proposées

20 Mio par fichier, 200 pages PDF, 2 000 cartes candidates, DOCX/XLSX ≤100 Mio décompressés et ≤5 000 entrées d'archive, durée par job ≤10 minutes. Aucun tronquage silencieux. `[Assumed: verify — porteur, M, à ajuster sur corpus]`

Pas de scan antivirus : avertissement identique au [partage](01-partage-certifications.md), y compris sur dépôt privé. Les contrôles de parsing ne garantissent pas l'innocuité.

OUT `[depends-on: authentification/stockage — statut: à réaliser]` ; le modèle Azure est nécessaire seulement à la branche documentaire IA, pas à CSV/XLSX/JSON.

## 3. Critères d'acceptation

| ID | Type | Critère | Score | Annotation |
|---|---|---|---|---|
| CONV-01 | Comportement | Une source accessible crée un job privé lié à sa version immuable ; une source inaccessible est refusée ; la révocation avant confirmation interdit création du paquet et consultation des candidats | 3 | `[Validated — partage ; Assumed: verify — moment de contrôle]` |
| CONV-02 | Comportement | CSV/XLSX affiche feuille/colonnes/mapping avant conversion ; chaque ligne valide du corpus produit la carte attendue, chaque ligne invalide une erreur localisée ; aucun appel IA | 3 | `[Validated — aperçu ; Assumed: verify — mapping]` |
| CONV-03 | Comportement | Chaque candidat PDF/DOCX affiche source/localisateur/extrait et étiquette IA ; une réponse absente ou un localisateur invalide empêche l'approbation jusqu'à correction ou exclusion explicite | 3 | `[Validated — pas de certitude inventée]` |
| CONV-04 | Limite | JSON v1 conforme importe Basic/QCM et langues sans perte ; version inconnue, choix correct inexistant et type inconnu donnent des erreurs localisées ; IDs/droits/progression importés ne sont pas adoptés | 3 | `[Validated — JSON ; Assumed: verify — schéma]` |
| CONV-05 | Négatif | Aucune carte n'est révisable avant confirmation utilisateur ; le paquet vide ou avec carte incluse non approuvée/incomplète est refusé | 3 | `[Validated — confirmation utilisateur]` |
| CONV-06 | Négatif | Aucun script, macro ou instruction du document n'est exécuté ; le modèle n'a ni outils ni accès web, jetons utilisateur ou historique de révision | 3 | `[Assumed: verify — porteur]` |
| CONV-07 | Comportement | Export JSON puis réimport conserve ordre/type/question/réponse/choix/réponses correctes/explication/langue/tags/provenance ; aucun événement, échéance, ACL ni identité d'auteur n'est exporté | 3 | `[Validated — format ; Assumed: verify — contenu]` |
| CONV-08 | Limite | Les limites du §2 sont testées à la borne et au-delà ; tout dépassement donne un diagnostic explicite, jamais un paquet prétendument complet | 3 | `[Assumed: verify — porteur]` |
| CONV-09 | Non fonctionnel | Chaque job termine, expire ou fournit un brouillon avec bilan incomplet sous 10 min ; crash/rejeu ne crée pas deux paquets et ne confirme jamais automatiquement les cartes | 3 | `[Assumed: verify — porteur]` |
| CONV-10 | Dépendance | Sur corpus figé ≥100 questions sur ≥10 PDF/DOCX, mesurer précision/rappel avec seuils cibles 95 %/90 % ; résultat sous cible affiche conversion expérimentale et liste d'erreurs, sans être présenté comme qualité acquise | 3 | `[Assumed: verify — cible à mesurer par le porteur]` |

Précision = propositions question/réponse correctes et justifiées / propositions évaluées ; rappel = questions attendues correctement représentées / questions attendues. Le porteur annote le corpus et conserve numérateurs, dénominateurs et erreurs ; aucune exigence de deux relecteurs.

**Terminé :** critères vérifiés sur les formats annoncés, avec résultat qualité réel documenté. Un corpus difficile ne doit pas être retiré pour embellir les chiffres.

## 4. Contexte et décisions

| Terme | Définition |
|---|---|
| Candidat | Carte encore non révisable |
| Paquet personnel | Copie privée confirmée avec versions de cartes |
| Confirmation | Action de l'utilisateur, différente de la conformité technique JSON |
| Localisateur | Page PDF, paragraphe/table DOCX ou feuille/ligne |

Exécutant et décideur : porteur unique. Contraintes : backend .NET, IA Azure, langue originale préservée `[Validated]`. Extraction structurée déterministe et sorties IA à schéma fermé `[Assumed: verify — H]`.

Dépendances non disponibles : corpus autorisé à rassembler avant évaluation ; parseurs/licences à qualifier avant chaque format ; modèle/région/quota à choisir avant premier appel IA. Le porteur s'en charge ; pas d'approbation externe imposée.

## 5. Conditions d'échec

| Type | Signal | Action du porteur | Gravité |
|---|---|---|---|
| Données | Documents principalement scannés ou images indispensables | Ne pas promettre conversion textuelle complète ; demander des sources textuelles ou rouvrir OCR/médias | Majeure |
| Intégration | Modèle indisponible/quota épuisé | Échec explicite de branche IA, conversions structurées et révisions maintenues ; aucun fournisseur de repli silencieux | Majeure |
| Autorisation | Une confirmation passe après retrait source commis | Suspendre ce parcours et corriger transaction/contrôle d'audience avant reprise | Critique |
| Données | Réponses sans appui source présentées comme certaines | Corriger extraction/contrôles et réévaluer ; la relecture n'excuse pas l'étiquetage trompeur | Critique |

**Pire interprétation :** JSON conforme ne signifie pas carte vraie ; citation présente ne signifie pas bonne interprétation ; import partiel ne signifie pas succès complet.

## 6. Audit d'ambiguïté

| Question | Résolution |
|---|---|
| APKG est-il obligatoire ? | Non, JSON natif confirmé |
| FR/EN signifie-t-il traduction ? | Non, UI bilingue et langue source conservée |
| Relecture supprimée avec les comités ? | Non, confirmation par utilisateur maintenue |
| Quel modèle et quels exemples réels ? | `[Unknown: TBD — porteur, avant expérimentation IA et évaluation]` |

**Score :** 0 question non consignée ; faisabilité IA non prouvée.

## 7. Conseils d'implémentation

États : `queued → extracting → generating` (si IA) `→ review_ready → confirmed` ; branches `failed/cancelled/expired`. Le bilan distingue lignes/segments traités, exclus et échoués. Un traitement partiel reste explicitement incomplet ; l'utilisateur décide quelles cartes inclure.

Jobs persistants, parsing borné, extraction de texte sans ouvrir Word/Excel, fichiers temporaires isolés. Les DOCX/XLSX sont aussi des archives : limiter leur expansion et normaliser les chemins. Le modèle reçoit seulement les extraits nécessaires, jamais un historique de révision.

Jalons : CSV/XLSX/JSON puis PDF/DOCX/IA. Risques : ordre PDF erroné (H/H), réponses absentes (M/H), coût de relecture (M/M).

## Tensions ouvertes

Conversion libre contre fidélité : relecture et bilan d'omissions priment sur quantité de cartes. Si les questions sans réponses dominent, le porteur devra décider d'un autre parcours avant d'ajouter une génération de connaissances.

## Registre d'hypothèses

| Hypothèse | Confiance | Invalidation |
|---|---|---|
| DOCX/XLSX suffisent `[Assumed: verify]` | H | Corpus courant uniquement DOC/XLS |
| Sources avec réponses exploitables `[Assumed: verify]` | M | Majorité de questions seules |
| Modèle Azure atteint les cibles `[Assumed: verify]` | L | Mesures sous cible ; branche IA expérimentale tant que non démontrée |

`[ASSUMPTION-HEAVY — qualité IA non mesurée ; ne pas la présenter comme démontrée.]`

## Auto-critique contradictoire

1. **Format maison :** JSON exige un contrat maintenu ; tester aller-retour et version inconnue avant d'annoncer l'interopérabilité.
2. **Relecture lourde :** trop de candidats « à compléter » peut annuler le gain ; mesurer les corrections sur corpus réel.
3. **Source retirée pendant un job :** une seule vérification au lancement est insuffisante ; simuler révocation au moment de confirmation.

## Déclencheurs de révision

1. Utilisateurs utilisant réellement Anki → connecteur séparé, sans remplacer le moteur interne.
2. Nouveau modèle/prompt/parseur → rejouer corpus et CONV-10.
3. Besoin médias/OCR/traduction → revoir types de cartes, limites et coûts.

## Annexe — contrat d'échange JSON v1 proposé

`[Assumed: verify — porteur, H, à matérialiser en schéma JSON avant import/export]`

Document UTF-8, objet racine : `format: "certif-buddy"`, `schemaVersion: 1`, `title` non vide (1–200 caractères) et `cards` (1–2 000 entrées). Pas d'archive ni binaire intégré.

| Champ de carte | Règle |
|---|---|
| `type` | `basic` ou `mcq` |
| `front` | Texte non vide |
| `back` | Texte non vide pour Basic ; nul pour QCM, dont la réponse est définie par les choix |
| `choices` | Liste vide pour Basic ; pour QCM ≥2 objets `{id,text}`, IDs uniques et textes non vides |
| `correctChoiceIds` | Vide pour Basic ; sous-ensemble non vide des IDs des choix pour QCM |
| `explanation` | Texte ou nul |
| `language` | `fr` ou `en`, indépendant de l'interface |
| `tags` | Liste de chaînes |
| `provenance` | Nul ou objet avec `sourceName`, `locator`, `excerpt`, `answerOrigin` (`source` ou `user_completed`) ; textes/nul selon disponibilité |

Les noms/localisateurs/extraits sont des métadonnées copiées, non des droits ni une preuve de vérité. Aucun lien signé, blobKey, jeton, identifiant utilisateur, destinataire ou historique. Le nom d'un fichier exporté peut être sensible : avertir que le JSON contient les cartes et extraits.

Import : refuser les propriétés inconnues, créer de nouveaux IDs serveur, traiter la provenance comme déclarative, remettre les cartes en candidats non approuvés. Export : paquet confirmé seulement, contenu texte/Markdown restreint. L'historique complet d'un utilisateur relève d'un export personnel distinct, pas de ce format de cartes.
