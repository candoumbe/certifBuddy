# PRD — Certif Buddy

Version 0.2 — POC solo. Source : conversation avec le porteur, cadrage initial du 15/10/2026 et clarifications suivantes. Conventions dans le [guide](../README.md).

## 1. Problème et résultat recherché

Les collaborateurs préparent leurs certifications avec des ressources dispersées et hétérogènes. Certif Buddy permet de retrouver les ressources auxquelles on a accès, d'en faire des cartes personnelles puis de réviser ponctuellement dans la journée.

`[Validated]` Parcours cible : certification → ressource partagée → conversion et correction → paquet personnel → assistant Windows → évaluation et progression privée.

Une contribution source, une copie personnelle de cartes et un historique de révision sont des objets distincts. Une nouvelle version ou un retrait de la source ne modifie pas silencieusement les cartes déjà confirmées.

## 2. Objectifs et utilisateurs

| Utilisateur | Résultat observable |
|---|---|
| Contributeur | Publier un fichier, un outil ou un retex avec provenance et audience |
| Candidat | Filtrer les ressources accessibles et trier fichiers/outils par popularité |
| Apprenant | Transformer une source autorisée en cartes modifiables et confirmer son paquet |
| Utilisateur Windows | Recevoir des questions uniquement dans les plages et limites choisies |
| Chaque utilisateur | Consulter seul sa progression et ses prochaines échéances |
| Porteur/développeur unique | Réaliser et tester le POC sans circuit d'approbation ni équipe fictive |

Capacités `[Validated]`. L'application ne garantit pas la réussite d'un examen et n'est pas un outil d'évaluation RH.

## 3. Partage et popularité

`[Validated]` Chaque certification rassemble des fichiers de questions, des outils/liens et des retex. Un utilisateur peut limiter le partage à certaines personnes.

`[Assumed: verify — porteur, H, avant implémentation du partage]` Une contribution a une audience : **privée**, **tous les utilisateurs admis**, ou **personnes désignées**. Son auteur conserve l'accès ; ses fichiers héritent de cette audience. La sélection nominative porte sur les comptes déjà inscrits dans l'application, sans synchronisation d'annuaire complète.

`[Validated]` Likes sur les fichiers et outils pour trier par popularité. `[Assumed: verify — porteur, H]` Un like par compte et fichier logique ou outil, révocable ; pas de like sur les retex, pas de classement des salariés. Le tri s'applique uniquement aux ressources accessibles.

`[Validated]` Une révocation empêche les nouveaux accès à la source. Un paquet personnel déjà confirmé reste utilisable, sans droit implicite de repartager l'original. Aucun rappel à distance des fichiers déjà téléchargés ou exportés n'est promis.

## 4. Conversion et format natif

`[Validated]` Sources : PDF textuels, Word, CSV et Excel ; aperçu/correction et propositions IA Azure pour les documents libres. `[Assumed: verify — porteur, H]` Word = DOCX, Excel = XLSX ; pas d'OCR ni d'anciens formats binaires au POC.

Les données structurées sont converties sans IA. Les documents libres produisent des cartes candidates avec références à la source. Une réponse absente est signalée « à compléter » ; elle n'est pas inventée et présentée comme certaine.

La relecture et la confirmation du paquet par son utilisateur sont conservées selon la décision initiale. **Ce n'est pas une validation par un lead ou un comité.** Une carte exclue ne bloque pas les cartes complètes explicitement approuvées.

`[Validated — clarification format]` Modèle interne et import/export JSON versionné. Anki/APKG n'est plus une dépendance du POC. Basic recto-verso et QCM sont les types proposés ; pas de transfert de progression via un fichier de cartes.

## 5. Révisions et progression

`[Validated]` Assistant Windows volontaire, horaires et position aléatoires encadrés, évaluations enregistrées pour adapter les échéances et suivre la progression.

`[Assumed: verify — porteur, M, avant moteur de révision]` Révisions connectées, autoévaluation Basic, correction QCM exacte, quatre évaluations et algorithme simple décrit dans la [spécification Windows](../03-revisions-assistant-windows.md). Valeurs initiales proposées : 6 sollicitations/jour, espacement de 30 minutes, 5 nouvelles cartes/jour.

Une question ignorée n'est pas une mauvaise réponse. Pause/quitter, non-vol de focus et protections Windows priment sur le tirage aléatoire. L'affichage sur UAC, écran verrouillé ou plein écran exclusif n'est pas garanti.

`[Validated]` Aucun accès fonctionnel manager/RH aux réponses ou à la progression. Le développeur peut avoir des droits techniques sur Azure ; le produit ne prétend pas rendre les données illisibles à son exploitant.

## 6. FR/EN et UX

`[Validated]` Portail et assistant entièrement disponibles en français et anglais : navigation, formulaires, erreurs, avertissements et messages de révision. Les contenus restent dans leur langue originale, sans traduction automatique.

`[Assumed: verify — porteur, H]` Préférence UI commune au compte, initialisée depuis le navigateur : français si langue `fr`, anglais sinon. Le changement ne modifie ni les cartes ni leurs échéances. La langue des ressources/cartes est un filtre distinct de la langue UI.

Écrans : catalogue, fiche certification, contribution/audience/likes, suivi et éditeur de conversion, bibliothèque, paramètres, progression et fenêtre de révision Windows. Les états vides, les refus d'accès et les erreurs de traitement doivent être visibles. Parcours principaux utilisables au clavier, sans se reposer uniquement sur les couleurs.

## 7. Protection proportionnée au POC

`[Validated]` Une mention explicite interdit les fichiers/contenus malveillants, les données confidentielles non autorisées et les banques d'examen ou œuvres diffusées sans droit. Aucun scan antivirus n'est réalisé au POC.

`[Assumed: verify — porteur, H]` Afficher « fichier non analysé » au dépôt et avant téléchargement ; contrôler type, taille et parsing ; ne jamais exécuter de scripts/macros. Ces contrôles ne prouvent pas qu'un fichier est sain. Un signalement et un retrait manuel par le porteur suffisent ; aucun workflow d'approbation préalable.

Les blobs restent non publics ; l'API vérifie l'audience pour les listes, recherches, compteurs, téléchargements, likes et conversions. Un identifiant connu ne donne aucun droit.

## 8. Périmètre et exclusions

| Inclus | Adjacent explicitement exclu et motif |
|---|---|
| Catalogue mono-entreprise, partage nominatif | Multi-tenant, groupes dynamiques et connecteurs Teams/SharePoint : inutiles au POC |
| Likes fichiers/outils, tri populaire | Commentaires, followers et classement des contributeurs : pas de réseau social |
| PDF/DOCX textuels, CSV/XLSX, JSON natif | OCR, médias indispensables, macros et Anki : conversion universelle non visée |
| IA Azure de proposition | Chatbot, recherche web et correction sémantique de réponses libres : autre besoin |
| Assistant Windows et révision manuelle | macOS/Linux/mobile natif et mode hors ligne complet : complexité différée |
| Interface FR/EN | Traduction automatique des documents/cartes : explicitement non demandée |
| Avertissement de contenus interdits | Scan antivirus, homologation et signature obligatoire : hors POC, à reconsidérer avant diffusion élargie |

## 9. Stack et faisabilité

`[Validated]` Backend .NET, infrastructure Azure, authentification Clerk sur invitation et React souhaité ; jusqu'à 100 utilisateurs. Entra ID reste réservé à l'identité Azure et n'est pas le fournisseur de comptes de l'application. `[Assumed: verify — porteur, M]` React/TypeScript/Vite, ASP.NET Core modulaire, WPF, SQL/Blob et un traitement de fond durable dans le même App Service pour commencer. Séparation du worker seulement si nécessaire.

Les accès Azure/Entra sont annoncés largement disponibles mais pas techniquement vérifiés. Modèle IA, région, corpus réel et budget sont à choisir par le porteur avant leur utilisation, pas à faire approuver par des rôles inexistants.

## 10. Définition du POC réussi

- A publie une ressource ; B autorisé la trouve, la like et la convertit ; C non autorisé ne la voit pas.
- B confirme ses cartes, exporte/réimporte le JSON et révise avec l'assistant.
- Le changement d'audience n'efface pas le paquet déjà confirmé de B.
- Portail et assistant réalisent le même parcours en FR et EN.
- Une évaluation modifie l'échéance une seule fois, y compris après rejeu réseau.
- Les résultats personnels ne sont pas accessibles à un autre compte.

La [recette](../05-recette-et-livraison.md) détaille les preuves attendues. Les seuils qualité IA et limites de charge sont des propositions à mesurer, pas des performances acquises.

## 11. Questions restantes

Plus de contradiction majeure de périmètre après les clarifications. Restent à décider par le porteur pendant les étapes concernées : corpus d'exemples, modèle/région/budget Azure, paramètres de révision et durées de conservation. Les hypothèses de détail sont explicites dans le [registre](../06-decisions-et-questions.md).

La version 0.1.0 fournit le premier jalon local du catalogue de démonstration.
Elle ne constitue pas encore le socle de partage décrit dans la recette et
n'inclut pas encore de déploiement Azure. Le parcours d'authentification Clerk
est intégré au portail et à l'API ; une instance Clerk configurée est nécessaire
pour valider une connexion réelle.
