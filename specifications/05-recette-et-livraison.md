# Certif Buddy — vérification et réalisation du POC

Version 0.2. **Plan de tests, pas compte rendu de tests exécutés.**
Le porteur développe, teste et décide seul. Aucun rôle QA, lead, architecte, comité ou procès-verbal d'approbation n'est requis. `[Validated]`

Conventions : [guide](README.md). Les règles détaillées ci-dessous sont `[Assumed: verify — porteur]`, sauf les décisions produit confirmées auxquelles elles se rapportent.

## 1. Comptes et corpus de démonstration

### Comptes de test

- A : auteur et apprenant.
- B : destinataire autorisé.
- C : compte admis mais non destinataire.
- P : compte du porteur avec permission de maintenance, sans accès fonctionnel aux historiques d'autrui.
- X : compte non invité, qui ne peut pas s'authentifier en mode Invite-only ; N : compte désactivé dans l'application.

Ces identités servent aux tests ; elles ne représentent pas des membres d'une équipe projet.

### Corpus synthétique ou autorisé

1. CSV UTF-8 FR/EN : accents, guillemets, séparateurs, retours à la ligne, ligne invalide.
2. XLSX : plusieurs feuilles, en-têtes décalés, cellules vides/formules ; XLS/XLSM refusés.
3. PDF textuel simple, multi-colonnes, sans réponse et PDF scanné exclu.
4. DOCX texte/tableau et image ignorée signalée.
5. JSON v1 Basic/QCM, langues/tags/provenance ; version inconnue, ID de choix inexistant, champs de droits/historique interdits.
6. Bornes : 20 Mio/+1 octet, 200/201 pages, 2 000/2 001 cartes, archives DOCX/XLSX >100 Mio décompressés ou >5 000 entrées.
7. Contenu HTML/script inerte, archive à chemin sortant et instructions documentaires de détournement du modèle ; **pas de malware réel ni d'essai de scan antivirus**.
8. Évaluation IA : ≥100 questions sur ≥10 PDF/DOCX avec réponses attendues annotées par le porteur ; garder un jeu distinct pour vérifier les ajustements.

Noter modèle/prompt/parseur, version Windows, DPI et configuration utilisée. Un essai local ne prouve pas les mêmes performances sur Azure.

## 2. Scénarios transversaux

| Test | Procédure | Résultat attendu | Critères |
|---|---|---|---|
| E2E-01 | A publie un CSV pour tous avec déclaration de droits ; B le recherche/télécharge | Version exacte, provenance et mention « non analysé » ; aucun scan attendu | PART-01/02/03/08, ARCH-07 |
| E2E-02 | B convertit, corrige, exclut une carte et confirme | Aucun candidat révisable avant confirmation ; paquet privé complet | CONV-01/02/05, ARCH-03 |
| E2E-03 | Convertir PDF/DOCX avec puis sans réponse | Localisateurs/extraits visibles ; réponse absente bloquée jusqu'à correction ou exclusion | CONV-03/06/10 |
| E2E-04 | Exporter/réimporter JSON Basic/QCM et essayer version inconnue | Contenu/langues conservés, nouveaux IDs et approbations requises ; aucun historique/ACL, version inconnue refusée | CONV-04/07 |
| E2E-05 | Confirmer planning, répondre Basic/QCM et consulter tableau | Une évaluation et échéance exacte, mesures QCM distinctes | REV-01/02/05/06/08 |
| E2E-06 | Pause, hors plage, verrouillage, réveil, plein écran détecté, ignore | Aucun affichage interdit/rafale ni note pour ignore | REV-03/04/09 |
| E2E-07 | B/C/P/X/N appellent toutes les routes avec IDs privés de A | Seul propriétaire obtient données personnelles ; tenant/activité vérifiés ; maintenance sans passe-droit historique | ARCH-01/02/03, REV-08/10 |
| E2E-08 | Perdre le réseau après réponse puis rejouer ; lancer second appareil | Une évaluation ; attente/conflit explicite ; pas deux assistants actifs | REV-07/09 |
| E2E-09 | Redémarrer backend pendant extraction, couper modèle, rejouer job | Job durable/repris ou échec explicite ; pas double paquet ; lectures/révisions maintenues | CONV-09, ARCH-04/05 |
| E2E-10 | B confirme un paquet, démarre un second brouillon ; A révoque B | Nouveaux accès/brouillon/confirmation bloqués ; premier paquet toujours utilisable, sans lien source actif | PART-05, CONV-01, ARCH-08 |
| E2E-11 | Simuler fuseau/heure été-hiver/fin de plage/quota épuisé | Seulement minutes autorisées, quota respecté, aucune rafale | REV-02/03/09 |
| E2E-12 | Export personnel, suppression puis restauration jeu SQL/Blob | Export réservé au demandeur ; purge selon durées retenues ; restauration conserve ACL et réapplique suppressions | ARCH-03/10 |
| E2E-13 | A partage seulement à B ; C cherche titre, IDs et liste populaire | Aucun titre/fichier/extrait/compteur/like privé divulgué ; les totaux ne révèlent pas le set caché | PART-04/07, ARCH-03/08 |
| E2E-14 | B ajoute/retire deux fois le même like, y compris en parallèle ; A se like | Un effet par cible ; auto-like refusé ; tri stable ; après révocation, like de B exclu du compteur | PART-06/07 |
| E2E-15 | A ajoute une version à un fichier puis un second fichier ; tester outil/retex | Like conservé sur fichier logique uniquement ; outil likable ; retex non likable ; aucune somme opaque de likes du set | PART-03/06/07 |
| E2E-16 | Exécuter parcours portail/Windows en FR puis EN, y compris erreurs | Tous les libellés sont localisés, préférence persistée ; aucune traduction des cartes ni échéance changée | REV-05, ARCH-09 |
| E2E-17 | Révoquer pendant job et exactement avant confirmation ; tenter de modifier audience comme B | Pas de création après révocation commise ; B ne modifie pas l'audience ; téléchargement déjà emporté non rappelé | PART-04/05, CONV-01, ARCH-08 |
| E2E-18 | Retirer une contribution puis tenter download/conversion comme auteur et destinataire ; republier explicitement | Contenu bloqué pour tous pendant retrait, métadonnées de gestion accessibles à l'auteur ; après republication, audience courante appliquée ; anciens paquets confirmés inchangés | PART-03/05, CONV-01, ARCH-08 |

Les critères unitaires de chaque spec restent à tester ; le tableau E2E ne remplace pas les tests de composants.

## 3. Vérifications ciblées

- **Likes/audiences :** unicité en base, retrait idempotent, comptes inactifs, accès rétabli, anciennes versions, publication privée/all/selected, filtrage avant totaux/tri/pagination.
- **Moteur :** 24 combinaisons niveau/évaluation, cartes dues/futures, quota nouvelles, ordre stable, génération après reset, état concurrent.
- **Import/export :** comparaison des champs exacts, rejet des propriétés interdites, contenu non approuvé après import, origine manuelle distincte d'une réponse sourcée.
- **IA :** publier numérateurs/dénominateurs et erreurs de précision/rappel ; cibles proposées 95 %/90 %, sans les prétendre mesurées. Document avec instruction malveillante = donnée, jamais déclencheur d'action externe.
- **FR/EN :** navigation, formulaires, aides, avertissements, erreurs API, états vide/attente/conflit, évaluations Windows ; pas de clés brutes ou de libellés manquants dans les parcours supportés.
- **Desktop réel :** 1/2 écrans, DPI 100/150/200 %, débranchement écran, focus, UAC et session verrouillée ; pas seulement mocks.
- **Accessibilité :** parcours clavier, libellés de lecteur d'écran, absence de piège de focus ; cible web WCAG 2.2 AA, contraste texte normal ≥4,5:1 proposée.
- **Charge :** PART-10/ARCH-06 ; noter p50/p95, erreurs, cold start et impact d'une conversion sur l'API.
- **Données :** zéro contenu sensible dans logs, purge temporaires/exports, restauration cohérente SQL/Blob, pas de cascade effaçant les paquets lors de purge source.

## 4. Ordre de réalisation proposé

| Étape | Livrable démontrable | Vérification avant suite |
|---|---|---|
| 1 — socle partage | Authentification Clerk sur invitation, catalogue, fichiers/outils/retex, audiences, likes, UI FR/EN | E2E-01/07/13/14/15 ; contrôles d'accès testés |
| 2 — cartes structurées | CSV/XLSX/JSON, éditeur, confirmation, bibliothèque, révision manuelle | E2E-02/04/10/17 ; aucune carte approuvée implicitement |
| 3 — extraction documentaire | PDF/DOCX/IA Azure, sources et bilans | E2E-03/09 et mesure qualité réelle, limites connues affichées |
| 4 — assistant Windows | Planning, affichage, progression et FR/EN | E2E-05/06/08/11/16 et poste réel |
| 5 — démo POC complète | Parcours Azure, nettoyage et reprise | E2E-12, jeu complet et limitations documentées |

Pas de « J0 » administratif, de signature du périmètre ou de validation d'équipe préalable. Le porteur choisit versions/modèle/budget au moment nécessaire. L'algorithme et les paramètres restent ajustables par lui, sans comité.

## 5. Définition de « POC démontré »

- Parcours de bout en bout exécuté, y compris audience refusée et révocation.
- Likes/popularité et interface FR/EN fonctionnent sur ressources accessibles seulement.
- Cartes JSON fidèles au profil annoncé ; erreurs de conversion visibles ; confirmation utilisateur effective.
- Progression privée, événements idempotents et assistant désactivable sans voler le focus.
- Aucun échec connu d'isolation ou de duplication des révisions laissé ouvert.
- Risque « pas d'antivirus », limites Windows et choix expérimentaux IA explicitement affichés.
- Budget et durées choisis par le porteur ; aucun engagement de production/SLA implicite.

## 6. Vérification de la présente livraison documentaire

Contrôler présence des huit documents, liens locaux, références de critères et cohérence du recadrage. Aucun test applicatif/Windows/Azure n'est possible ici puisqu'aucun logiciel n'a été implémenté.
