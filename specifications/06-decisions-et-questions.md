# Certif Buddy — décisions et points restant à préciser

Version 0.2. Source : conversation avec le porteur, cadrage initial du 15/10/2026 et clarifications suivantes.

**Un seul décideur/exécutant : le porteur.** Pas de rôles lead/QA/architecte à nommer ni d'approbations externes exigées par ces specs. Les propositions ne sont pas des décisions déjà confirmées.

## 1. Décisions confirmées

| ID | Décision | Statut |
|---|---|---|
| D01 | Backend .NET | `[Validated]` |
| D02 | Infrastructure Azure | `[Validated]` |
| D03 | React souhaité pour le web, alternatives recevables | `[Validated — préférence]` |
| D04 | Portail et assistant Windows dès le POC | `[Validated]` |
| D05 | Parcours complet limité : partage, conversion, révisions et progression | `[Validated]` |
| D06 | Sources PDF/Word textuelles et CSV/Excel avec aperçu/correction ; Anki n'est plus une exigence | `[Validated — remplace le périmètre APKG initial]` |
| D07 | Une entreprise, authentification Clerk avec accès sur invitation ; Entra reste réservé à l'identité Azure | `[Validated — choix après indisponibilité de l'administration Entra]` |
| D08 | IA Azure pour proposer des cartes et confirmation humaine du paquet avant révision | `[Validated — décision initiale maintenue ; pas de validation organisationnelle]` |
| D09 | Pas de réponse inventée présentée comme certaine | `[Validated]` |
| D10 | Réponses et progression privées, aucun tableau/API manager ou RH | `[Validated]` |
| D11 | POC solo jusqu'à 100 utilisateurs, enveloppe budgétaire à préciser | `[Validated]` |
| D12 | Livraison documentaire complète, pas de développement lancé dans cette phase | `[Validated — phase de cadrage documentaire terminée avant le jalon 0.1.0]` |
| D13 | Likes sur fichiers/outils et tri par popularité | `[Validated]` |
| D14 | Portail et assistant FR/EN ; langue originale des contenus, sans traduction automatique | `[Validated — clarification]` |
| D15 | Interdictions de fichiers/contenus affichées, pas de scan antivirus pour le POC | `[Validated]` |
| D16 | Possibilité de limiter le partage à des personnes désignées | `[Validated]` |
| D17 | Cartes internes + JSON versionné ; aucune compatibilité Anki requise au POC | `[Validated — choix explicite]` |
| D18 | Révocation coupe les nouveaux accès source mais conserve les paquets personnels déjà créés ; copies téléchargées/exportées non rappelables | `[Validated — choix explicite]` |
| D19 | Pas de lead, QA, architecte ou autre intervenant à inventer : le porteur réalise le projet seul | `[Validated — clarification]` |

## 2. Propositions de détail

Toutes `[Assumed: verify — porteur]`. Le porteur peut les adopter ou ajuster au moment indiqué, sans workflow d'approbation.

| ID | Proposition | Confiance / moment de vérification |
|---|---|---|
| P01 | React/TypeScript/Vite, ASP.NET Core modulaire, WPF pour Windows | M ; avant socle technique |
| P02 | API + traitement de fond initialement dans un même App Service, jobs durables SQL, Blob privé | M ; avant déploiement, réviser si parseur non bornable ou contention |
| P03 | DOCX/XLSX, sans anciens formats/OCR/médias indispensables ; JSON v1 Basic/QCM | H ; sur corpus avant parseurs |
| P04 | Audience private/all/selected au niveau contribution, privée initialement ; fichiers héritent | H ; avant partage |
| P05 | Destinataires déjà inscrits dans l'application, sans annuaire Graph complet | M ; avant sélection nominative |
| P06 | Likes par fichier logique et outil, un par compte, retirable, sans auto-like ni liste nominative | H ; avant popularité |
| P07 | Compteur excluant les likes de comptes inactifs ou sans accès courant ; tri stable compteur/date/ID | H ; avant popularité |
| P08 | Conversion non confirmée bloquée après révocation, paquet confirmé indépendant ; référence source non active si retirée | H ; avant bibliothèque |
| P09 | Révisions connectées, Basic autoévaluée, QCM exact sans crédit partiel, un assistant actif | M ; avant moteur |
| P10 | Niveaux 0..5, quatre évaluations, intervalles 1/3/7/14/30 jours | M ; avant moteur |
| P11 | 6 sollicitations/jour, espacement 30 minutes, 5 nouvelles cartes/jour ; opt-in et pause prioritaires | M ; avant assistant |
| P12 | Préférence FR/EN commune au compte, initialisée depuis navigateur (`fr` sinon `en`) | H ; avant UI |
| P13 | Limites 20 Mio, 200 pages, 2 000 cartes, archives 100 Mio/5 000 entrées, job 10 min/3 tentatives | M ; sur premiers exemples |
| P14 | Maintenance catalogue et retrait des signalements par le compte du porteur, sans passe-droit progression | H ; avant partage |

## 3. Ce qui reste réellement à préciser

Plus de contradiction majeure de périmètre après les clarifications. Ce registre ne signifie pas que toute faisabilité technique est prouvée.

| ID | Inconnue ou choix | Proposition / preuve attendue | Responsable et moment nécessaire |
|---|---|---|---|
| Q01 | Corpus réel | Quelques exemples autorisés FR/EN par format ; proportion de documents sans réponses/scannés ; aucun dump d'examen illicite | `[Unknown: TBD — porteur, avant qualification de chaque parseur et IA]` |
| Q02 | Modèle/région/type de déploiement IA et quota | Vérifier disponibilité, traitement/conservation, mesurer qualité/coût ; pas d'agent autonome | `[Unknown: TBD — porteur, avant premier appel IA sur données réelles]` |
| Q03 | Budget Azure cible | Enveloppe mensuelle choisie, limites tokens/conversions et coût des services ; pas de prix inventé | `[Unknown: TBD — porteur, avant provisionnement payant]` |
| Q04 | Versions/accès effectifs | SDK .NET/React, licences parseurs, tenant/app registrations et poste Windows de référence ; accès annoncés disponibles mais non testés | `[Unknown: TBD — porteur, pendant initialisation et avant essais intégrés]` |
| Q05 | Réglages de révision | P09/P10/P11 proposés complètement dans la spec ; ajuster selon usage, pas besoin d'un comité pédagogique | Porteur, avant moteur/assistant |
| Q06 | Durées de conservation | Proposition §4, modalités de suppression et sauvegardes à tester | Porteur, avant démo avec données personnelles réelles |

Ne pas refaire valider au porteur les choix déjà confirmés, notamment JSON sans Anki, absence de scan et FR/EN sans traduction.

## 4. Conservation proposée pour le POC

`[Assumed: verify — porteur, M, avant données personnelles réelles]` Durées techniques proposées, pas politique juridique approuvée ni obligation de production.

| Donnée | Durée proposée | Effet |
|---|---|---|
| Source partagée publiée | Tant que publiée | Retrait immédiat des nouveaux accès ; purge source sous 30 jours après demande de suppression |
| Fichier privé/candidats non confirmés | 30 jours après activité | Avertir avant expiration ; après révocation source, candidats immédiatement non consultables |
| Temporaires | Fin de job, au plus 24 h après échec | Supprimer fichiers/extraits techniques inutiles |
| Export JSON de cartes/export personnel | 24 h | Téléchargement privé puis purge ; copie emportée non rappelable |
| Paquets personnels confirmés | Jusqu'à suppression par leur propriétaire | Révocation source sans effet sur contenu/progression ; référence nullable à la purge source |
| Historiques de révision | 12 mois glissants | Réinitialisation crée une génération et exclut immédiatement l'ancien historique du tableau courant |
| Demande d'effacement de compte | Purge active sous 30 jours | Bloquer nouveaux usages, laisser suivi de la demande jusqu'à achèvement ; retirer contributions du compte puis purger sources ; copies d'autres utilisateurs déjà confirmées préservées |
| Journaux techniques | 30 jours | Aucun texte de document/carte ni évaluation nominative |
| Sauvegardes | 35 jours, à vérifier selon services/SKU | Expiration différée ; réappliquer suppressions avant remise en service d'une restauration |

Cette proposition de suppression de compte conserve le choix D18 pour les copies dérivées et leur provenance minimale, sans identité d'auteur dans les exports. Un contenu interdit exige un traitement manuel distinct : ne pas prétendre effacer ses exports hors application. La rétention du fournisseur IA est indépendante des durées applicatives.

## 5. Limites et contradictions résolues

- **Solo n'est pas une équipe :** les anciennes validations IT/DPO/lead/QA ne sont plus des prérequis du POC.
- **Confirmation utilisateur ≠ approbation externe :** elle évite de réviser des propositions IA non relues ; elle reste dans le parcours.
- **Sans scan ≠ sain :** interdictions et avertissement visibles, bornes/type/parsing conservés.
- **Partage restreint ≠ rappel de copies :** contrôle courant des accès source, pas DRM.
- **Popularité ≠ qualité certifiée :** compteur fichier/outil, pas score des collaborateurs ni garantie d'exactitude.
- **Bilingue ≠ traduction :** interface FR/EN, texte des cartes inchangé.
- **JSON ≠ standard universel :** contrat natif versionné ; connecteur Anki différé.
- **Privé ≠ illisible par l'exploitant :** pas de fonctionnalités RH, mais accès technique du développeur possible.
- **Alerte budget ≠ arrêt des dépenses :** quotas applicatifs en complément.

## 6. Évolutions non engagées

OCR/médias/cloze, import/export Anki, FSRS, mode hors ligne complet, autres OS, commentaires/coédition, groupes d'annuaire, connecteurs Teams/SharePoint et plusieurs entreprises : réouvrir le périmètre uniquement sur besoin concret.

Avant diffusion élargie au-delà du POC : réexaminer antivirus, distribution signée/mises à jour, sauvegarde/reprise, protection des données et exploitation. Ce n'est pas une liste d'approbations à obtenir pour commencer le prototype.

## 7. Journal des révisions

| Version | Modification | Source |
|---|---|---|
| 0.1 — 15/10/2026 | Premier cadrage, trop orienté pilote entreprise et gouvernance | Demande initiale et propositions de rédaction |
| 0.2 | Recadrage solo ; likes/audiences/FR-EN ; scan retiré ; JSON sans Anki ; copies conservées ; architecture et recette allégées | Remarques et clarifications du porteur dans la conversation |

Prochaine action recommandée : rassembler un petit corpus autorisé et choisir les détails techniques au début de chaque étape, pas créer de circuit de validation.
