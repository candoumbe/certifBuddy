# Spécification — réviser avec un assistant Windows volontaire

> **Type :** produit/fonctionnalité. **Principaux :** F1/F2/F3/F4 ; **support :** F5/F6.
> **Version :** 0.2, POC solo. **Décideur/exécutant :** porteur.
> **Statut :** parcours confirmé ; paramètres et algorithme proposés.
> **Score Zero-Question :** 0 question non consignée ; dépendances à tester sur le poste réel.

## Guide de lecture et notation

Produit/UX : §1–3 ; développement et tests par le porteur : §2–5/7.
`[Validated]` = confirmé par le porteur ; `[Assumed: verify]` = proposition ; `[Unknown: TBD]` = inconnu à résoudre au moment indiqué. H/M/L = confiance forte/moyenne/faible. Score 3 = critère binaire, non exécuté. Voir le [PRD](tasks/prd-certif-buddy.md).

## 1. Résultat attendu

L'utilisateur volontaire reçoit des cartes dans ses seules plages autorisées et retrouve une progression privée mise à jour une seule fois par réponse acceptée. `[Validated]`

**Vérification :** horloge/hasard contrôlés, vrais essais Windows et comptes distincts. **Score :** 3.

## 2. Périmètre

### Inclus et limites

IN `[Validated]` : assistant Windows, opt-in, révisions ponctuelles, statistiques personnelles, interface FR/EN sans traduction des cartes.

IN `[Assumed: verify — porteur, H]` : icône de notification, révisions connectées, pause/quitter, configuration web et Windows commune, révision manuelle et autoévaluation Basic/correction exacte QCM.

OUT `[Assumed: verify — porteur, H]` : service système obligatoire, mode hors ligne complet, plusieurs assistants actifs simultanément, macOS/Linux/mobile natif, notation IA de texte libre, prédiction de réussite à l'examen, capture écran/clavier/noms d'applications. Les protections Windows ne sont jamais contournées.

Signature de l'installateur et canal de mise à jour industriel : hors POC ; exécutable de développement ou installation utilisateur locale pour démonstration. `[Validated — POC solo ; Assumed: verify — mode de distribution]` Ne pas désactiver une protection du poste pour contourner un blocage.

OUT `[depends-on: paquets confirmés et API authentifiée par Clerk — statut: à implémenter]`. Le retrait d'un partage source n'interrompt pas les révisions d'un paquet personnel déjà confirmé.

### Préférences et comportement proposés

`[Assumed: verify — porteur, M, avant réalisation du moteur]`

- Paquets inclus, jours, fuseau, plages, quota et espacement configurables ; aucun planning actif avant confirmation.
- Fuseau proposé depuis le poste et confirmé explicitement ; pas de fuseau codé en dur.
- Exemple initial : lundi–vendredi, 09:00–12:00 et 14:00–17:00 ; 6 sollicitations/jour, 30 minutes minimum entre affichages, 1 carte par sollicitation, 5 nouvelles cartes/jour.
- Bornes : 0–20 sollicitations/jour, espacement 15–240 minutes, 0–20 nouvelles cartes/jour ; plages sans chevauchement. Plage traversant minuit saisie en deux plages.
- Pause 15 minutes, 1 heure ou jusqu'au prochain jour local ; quitter arrête l'assistant ; lancement au démarrage seulement sur opt-in.
- Ignorer ferme sans évaluation ; reporter ne crée pas une mauvaise réponse ni une exemption aux quotas.
- Position fixe ou tirée dans la zone de travail d'un écran autorisé ; aucune fenêtre hors écran.
- Fenêtre non activante au-dessus des fenêtres ordinaires, sans voler le focus ; fermeture immédiate au verrouillage. Rien sur UAC/écran sécurisé ni promesse au-dessus d'un plein écran exclusif.
- Pause pendant plein écran/mode présentation détecté ; pas de détection universelle des visioconférences ou partages d'écran. Avertissement à l'activation et pause manuelle toujours accessible.
- Réveil, reconnexion ou changement de fuseau : recalcul d'un seul prochain créneau, sans rattrapage en rafale.

### FR/EN

`[Validated]` Navigation, paramètres, avertissements, états réseau, question/réponse et boutons d'évaluation sont localisés. La langue de la carte reste celle du contenu.

`[Assumed: verify — porteur, H]` Langue UI issue de la préférence du compte ; synchronisée à l'ouverture/retour réseau puis avant le prochain affichage, sans interrompre une carte en cours. Première connexion : `fr` si navigateur français, `en` sinon. Le filtrage de paquets par langue reste indépendant ; ne pas exclure silencieusement les cartes anglaises quand l'UI est française.

### Mémorisation proposée

`[Assumed: verify — porteur, M]` Algorithme déterministe simple, **pas une implémentation revendiquée de FSRS ou SM-2**.

État par utilisateur/version de carte/génération de progression : niveau `0..5`, échéance UTC, nombre et dernière évaluation. Nouvelle carte : niveau 0, due immédiatement. Référence : instant serveur d'acceptation.

| Évaluation | Nouveau niveau | Échéance |
|---|---|---|
| À revoir / Again | 0 | +10 minutes |
| Difficile / Hard | max(0, niveau−1) | +1 jour |
| Correct / Good | min(5, niveau+1) | Intervalle du nouveau niveau |
| Facile / Easy | min(5, niveau+2) | Intervalle du nouveau niveau |

Intervalles niveaux 1..5 : **1/3/7/14/30 jours**, un jour = 24 h. Exemple : niveau 2 + Facile → niveau 4, +14 jours. L'échéance ne force pas une sollicitation hors plage ou trop rapprochée.

Sélection : cartes déjà vues dues, de la plus ancienne échéance à la plus récente, puis nouvelles dans leur quota ; égalité par identifiant. Pas de carte future pour remplir un quota.

Basic : révéler puis autoévaluer ; pas de conservation d'une réponse libre. QCM : sélectionner exactement l'ensemble correct ; pas de crédit partiel. Réponse fausse → À revoir ; juste → Difficile/Correct/Facile au choix.

### Tirage horaire proposé

À l'activation, après affichage ou modification de préférences, construire les minutes futures autorisées de la journée locale compatibles avec pause/espacement/quotas et cartes disponibles ; tirer une minute uniformément. Sans carte disponible actuellement, réévaluer à la prochaine échéance connue ou au changement de bibliothèque. Sans créneau aujourd'hui, attendre le prochain jour autorisé.

Si le créneau est bloqué à l'instant prévu, ne pas afficher et recalculer, sans rattrapage. Au passage heure d'été/hiver : supprimer les minutes inexistantes, n'utiliser qu'une occurrence des minutes répétées. Hasard sur instants/position, pas sur le respect des échéances.

## 3. Critères d'acceptation

| ID | Type | Critère | Score | Annotation |
|---|---|---|---|---|
| REV-01 | Dépendance | Sur le poste Windows de démonstration, l'application démarre, se connecte avec Clerk et se ferme ; aucun démarrage automatique sans opt-in et aucune approbation/signature externe n'est requise par la spec POC | 3 | `[Validated — solo ; Assumed: verify — distribution]` |
| REV-02 | Comportement | Enregistrer paquets/fuseau/jours/plages/quotas conserve les valeurs ; chevauchement, borne invalide ou paquet non confirmé donne une erreur localisée sans activer le planning invalide | 3 | `[Assumed: verify — porteur]` |
| REV-03 | Négatif | Horloge et hasard contrôlés : zéro affichage hors plage, pendant pause/verrouillage/plein écran détecté, au-delà du quota ou avant espacement ; ignorer ne change pas l'état de rappel | 3 | `[Assumed: verify — porteur]` |
| REV-04 | Non fonctionnel | Focus clavier conservé ; fenêtre entièrement visible à 100/150/200 % sur un et deux écrans ; débrancher un écran replace la fenêtre sur le principal | 3 | `[Assumed: verify — porteur]` |
| REV-05 | Comportement | Basic et QCM suivent les règles de réponse §2 ; chaque interaction, erreur et état réseau est disponible en FR/EN ; changer l'UI conserve la langue et le contenu des cartes | 3 | `[Validated — FR/EN ; Assumed: verify — correction]` |
| REV-06 | Comportement | Les 24 combinaisons niveau/évaluation produisent exactement niveaux/intervalles §2 ; une version corrigée ne récupère pas automatiquement la progression de sa précédente version | 3 | `[Assumed: verify — algorithme]` |
| REV-07 | Limite | Deux envois du même `reviewEventId` produisent une seule évaluation ; état concurrent modifié → conflit explicite ; sans confirmation serveur, afficher « en attente », jamais « enregistré » | 3 | `[Assumed: verify — fiabilité]` |
| REV-08 | Négatif | Tableau personnel montre nouvelles/dues/vues/évaluations et résultats QCM distincts ; B et rôle de maintenance du porteur ne peuvent les lire pour A par l'application | 3 | `[Validated — confidentialité]` |
| REV-09 | Limite | Réveil/reconnexion/fuseau ne déclenche pas de rafale ; hors connexion aucune nouvelle carte ; paquet personnel retiré non sélectionné, paquet dont seule la source est révoquée toujours sélectionnable | 3 | `[Validated — copie conservée ; Assumed: verify — connecté]` |
| REV-10 | Négatif | Aucun écran/frappe/nom d'application collecté ; aucun texte de carte ni évaluation nominative dans les journaux d'exploitation | 3 | `[Validated — confidentialité ; Assumed: verify — minimisation]` |

**Terminé :** moteur testé et comportement réel vérifié sur le poste du porteur. Cela ne prouve pas encore une efficacité pédagogique.

## 4. Contexte et décisions

Exécutant/décideur : porteur seul ; pas d'équipe desktop ou de validation poste externe à organiser.

| Terme | Définition |
|---|---|
| Sollicitation | Affichage effectif, pas timer bloqué |
| Due | Échéance ≤ maintenant côté serveur |
| Bail | Un seul assistant autorisé temporairement à solliciter |
| Progression | Activité et mémorisation individuelles, pas productivité |

Dépendances : poste Windows et identité à vérifier avant première démo ; paquets confirmés et API à construire ; paramètres pédagogiques à choisir par le porteur avant moteur. WPF est une recommandation technique, pas une décision utilisateur imposant de renoncer à React sur le web.

## 5. Conditions d'échec

| Type | Signal | Action du porteur | Gravité |
|---|---|---|---|
| Intégration | Focus volé ou apparition malgré pause/verrouillage | Désactiver l'automatique jusqu'à correction et nouvel essai réel | Critique |
| Données | Rejeu modifie deux fois l'échéance | Suspendre écriture de révision, corriger idempotence et rejouer les cas réseau | Critique |
| Autorisation | Protection du poste empêche exécution | Adapter le packaging ou tester sur poste autorisé ; ne pas désactiver la protection | Majeure |
| Processus | Interruptions jugées gênantes | Ajuster avec retours volontaires, sans augmenter automatiquement la pression | Majeure |

**Pire interprétation :** « n'importe où » n'autorise pas de contourner Windows ; « statuer » n'implique pas une correction IA des réponses ouvertes.

## 6. Audit d'ambiguïté

| Question | Résolution |
|---|---|
| Plusieurs appareils ? | Un bail actif, proposition ; pas d'affichages concurrents |
| Hors ligne ? | Pas de nouvelles cartes ; seule une réponse déjà soumise peut rester en attente |
| Quels réglages pédagogiques ? | Proposition §2 ; porteur ajuste avant moteur |
| Quel poste de référence ? | `[Unknown: TBD — porteur, relever version Windows/DPI avant démo]` |

**Score :** 0 question non consignée.

## 7. Conseils d'implémentation

Horloge/fuseau/hasard injectables ; serveur source de vérité du rappel, desktop responsable de l'affichage. Bail proposé : 120 s, renouvellement toutes les 30 s. Sans bail, aucune sollicitation.

Avant affichage : réserver côté serveur carte/quota et obtenir une autorisation courte ; affichage consomme la réservation. Réservation abandonnée sans affichage libérée à expiration ; affichage incertain après perte réseau compté par prudence. Réconcilier avant prochaine carte.

Réponse non confirmée conservée dans un stockage utilisateur protégé avec ID stable ; pas de nouvelle carte avant résolution. Rejouer l'ID, ou afficher le conflit et refaire la carte si l'état a changé. Cache MSAL protégé Windows, pas de jeton en clair.

Jalon : un paquet confirmé → question Windows → une échéance persistée, en FR puis EN. Risques : partage d'écran non détectable universellement (H/H), absence réseau (M/M), gênes utilisateur (M/H).

## Tensions ouvertes

Apparition partout contre discrétion : pause et protections Windows priment. Améliorer la détection ne doit pas devenir une surveillance des applications. Porteur tranche toute extension avant réalisation.

## Registre d'hypothèses

| Hypothèse | Confiance | Invalidation |
|---|---|---|
| Autoévaluation Basic suffisante `[Assumed: verify]` | H | Besoin réel de notation automatique |
| Algorithme simple acceptable `[Assumed: verify]` | M | Répétitions jugées inadaptées sur essai |
| Connexion pendant les plages `[Assumed: verify]` | M | Usage principalement nomade hors ligne |

## Auto-critique contradictoire

1. **Rappel simpliste :** retour au niveau zéro potentiellement pénible ; surveiller les retours utilisateur avant d'annoncer une méthode optimisée.
2. **Partage d'écran :** aucune détection universelle ; l'avertissement et la pause ne doivent pas être cachés.
3. **Réseau perdu :** le silence de l'assistant peut sembler un bug ; afficher état de connexion et attente sans fausse confirmation.

## Déclencheurs de révision

1. Besoin hors ligne → revoir événements, cache et conflits.
2. Adoption FSRS/autre algorithme → versionner et revoir REV-06.
3. Distribution au-delà des postes POC → revoir packaging, signature et mises à jour, sans les imposer rétroactivement à la démo.
