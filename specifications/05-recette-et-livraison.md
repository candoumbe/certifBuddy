# Certif Buddy — recette du MVP local

Version 1.2 — règles confirmées de cadence et de répétition intégrées. Les scénarios ci-dessous sont un plan de tests,
pas un compte rendu d’exécution.

## 1. Jeu de données de test

Créer un JSON synthétique de version 1 selon le contrat de la [spécification Import](01-import-paquets.md) ; les données
doivent être autorisées :

1. Trois cartes valides, dont une avec accents, une explication, une langue et des tags.
2. Une question ou réponse contenant guillemets, antislash, retour à la ligne et caractères Unicode.
3. Une carte avec question vide, une avec réponse vide, et un tableau de cartes vide.
4. Deux cartes identiques pour vérifier la politique de doublon.
5. Un fichier vide, un JSON mal formé, une version de schéma inconnue, un champ requis absent et un champ inconnu.
6. Un fichier dépassant les limites proposées pour valider le refus intégral.
7. Une chaîne ressemblant à du HTML/script ; elle doit s’afficher comme texte inerte.

Ne pas utiliser de données confidentielles ou de banques de questions dont l’utilisation n’est pas autorisée.

## 2. Scénarios bout en bout

| ID     | Procédure                                                                                                                                                    | Résultat attendu                                                                                                                                                                                           | Critères                        |
|--------|--------------------------------------------------------------------------------------------------------------------------------------------------------------|------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|---------------------------------|
| E2E-01 | Lancer l’application hors réseau, sélectionner un JSON valide et examiner l’aperçu.                                                                          | Questions, réponses et cartes affichées correctement ; aucune connexion réseau nécessaire.                                                                                                                 | IMP-01, IMP-03, LOC-01          |
| E2E-02 | Importer le corpus avec cartes vides et incomplètes.                                                                                                         | Cartes invalides localisées par index/chemin JSON ; aucune carte incomplète créée sans correction ou exclusion.                                                                                            | IMP-02, IMP-07                  |
| E2E-03 | Corriger puis confirmer l’aperçu.                                                                                                                            | Le paquet contient exactement les cartes valides confirmées et le bilan correspond au contenu créé.                                                                                                        | IMP-01, IMP-07                  |
| E2E-04 | Tenter JSON mal formé, version inconnue, champs manquants/inconnus et taille dépassée.                                                                       | Refus explicite, aucun import partiel ou tronqué caché.                                                                                                                                                    | IMP-03, IMP-04                  |
| E2E-05 | Créer deux paquets, renommer, basculer le paquet actif et supprimer un paquet.                                                                               | Seul le paquet visé change ; suppression confirmée enlève également sa sélection et ses données associées.                                                                                                 | IMP-06, STAT-06                 |
| E2E-06 | Régler la cadence à 1 minute, démarrer, révéler une réponse et s’autoévaluer.                                                                                | Une carte admissible apparaît ; la réponse demeure cachée jusque-là ; le réglage est accepté et l’échéance suivante est enregistrée.                                                                       | AST-01, AST-02, AST-03          |
| E2E-07 | Passer une question, mettre en pause et reprendre.                                                                                                           | Passage n’est pas compté comme incorrect ; aucune sollicitation pendant pause ; reprise sans rattrapage en rafale.                                                                                         | AST-03, AST-04, AST-05          |
| E2E-08 | Avec horloge contrôlée, appliquer À revoir, Difficile, Correct puis Facile à des cartes aux niveaux connus, notamment 5 et au-delà.                              | À revoir fixe +2 min et niveau 0 ; Difficile fixe +8 min sans changer le niveau ; Correct avance d’un niveau ; Facile de deux sans plafond ; les niveaux 1–4 valent 1 h, 4 h, 1 j, 3 j et le niveau 5+ vaut 7 j. | AST-03, AST-07                  |
| E2E-09 | Fermer et rouvrir l’application après des révisions.                                                                                                         | Paquets, sélection, rythme, niveaux, échéances et statistiques restaurés sans doublon.                                                                                                                     | IMP-08, AST-01, LOC-04, STAT-03 |
| E2E-10 | Enregistrer un jeu de sollicitations et échéances de composition connue.                                                                                     | Compteurs par résultat, nombre de cartes dues et prochaine échéance correspondent exactement au calcul attendu.                                                                                            | STAT-01, STAT-02                |
| E2E-11 | Vérifier la sollicitation alors qu’une autre application a le focus, puis simuler fermeture, pause, verrouillage et veille pendant qu’une carte devient due. | Aucun focus volé ; aucune fenêtre sur l’écran verrouillé ; le délai continue pendant le verrouillage et une carte due peut apparaître au déverrouillage. Fermeture, pause et veille n’entraînent aucun rattrapage. | AST-05, AST-06                  |
| E2E-12 | Inspecter les requêtes réseau et journaux pendant import et révision.                                                                                        | Aucun envoi réseau du contenu ; aucune question/réponse dans les journaux.                                                                                                                                 | LOC-02, LOC-03, STAT-05         |
| E2E-13 | Faire échouer l’accès au stockage, puis relancer l’application.                                                                                              | Erreur explicite ; pas de confirmation de succès ni d’état vide trompeur.                                                                                                                                  | LOC-04, LOC-05                  |

## 3. Vérifications ciblées

- Import JSON : accents, Unicode, caractères échappés, champs optionnels, tableaux vides, JSON mal formé, version
  inconnue, champs inconnus, doublons et limites exactes.
- Rythme global : 10 minutes par défaut, limites 1 minute et 2 heures ; aucune fenêtre avant le délai configuré après
  une présentation ; si aucune carte n’est due à l’expiration du délai, afficher dès qu’une carte devient due ; pause
  bloque ; fermeture/indisponibilité n’entraîne pas de rattrapage et remet le délai global à la reprise.
- Répétition espacée : tester chaque autoévaluation, l’intervalle exact, les plafonds, les cartes dues/futures et le
  choix entre plusieurs cartes dues avec horloge contrôlée.
- Statistiques : chaque sollicitation et finalisation est comptée au plus une fois ; résultats distincts ; suppression
  de paquet conforme.
- Persistance : fermeture normale et interruption contrôlée ; état local cohérent au redémarrage.
- Interface : question et réponse restent lisibles, fenêtre fermable, clavier utilisable ; libellés UI vérifiés en
  français et en anglais.

### Commande des tests automatisés

Depuis la racine du dépôt sous Windows, exécuter le projet MSTest :

```powershell
dotnet test .\CertifBuddy.Tests\CertifBuddy.Tests.csproj --logger "console;verbosity=normal"
```

La sortie détaillée affiche les cas exécutés, le bilan `Passed` / `Failed` / `Skipped` et les diagnostics des tests en
échec ; un échec conserve un code de sortie non nul.

## 4. Ordre de réalisation proposé

| Jalon                       | Livrable                                                                      | Vérification de sortie                                                                                                     |
|-----------------------------|-------------------------------------------------------------------------------|----------------------------------------------------------------------------------------------------------------------------|
| 1. Cadrage technique        | Socle WPF/.NET, SQLite et contrat JSON v1                                     | Vérifier l’adéquation du format sur un corpus réel et valider le prototype d’overlay transparent/non intrusif sur Windows. |
| 2. Import local             | Prévisualisation, corrections/exclusions, création et persistance des paquets | E2E-01 à E2E-05 passent.                                                                                                   |
| 3. Révision manuelle        | Afficher une question, révéler et enregistrer un résultat sans minuteur       | Réponses et statistiques vérifiables.                                                                                      |
| 4. Sollicitation planifiée  | Intervalle, pause, fenêtre et reprise après fermeture/veille                  | E2E-06/07/10 passent sur le poste cible.                                                                                   |
| 5. Statistiques et finition | Compteurs, suppression, messages d’erreur et vérification réseau              | E2E-09 à E2E-13 passent.                                                                                                   |

Le modèle SQLite, les relations, le JSON v1 et leur correspondance sont visualisés
dans [07 — Schéma visuel des données](07-schema-des-donnees.md). La validation du diagramme n’est pas un substitut aux
tests d’import, de migration et de persistance.

## 5. Définition de « MVP démontré »

- L’import d’un JSON conforme produit le paquet attendu ; les erreurs de schéma/version sont visibles et les données ne
  sont pas tronquées silencieusement.
- L’utilisateur sélectionne un paquet et règle le rythme entre sollicitations.
- L’assistant présente une carte due ou nouvelle et permet de révéler la réponse, s’autoévaluer ou passer.
- Une autoévaluation modifie l’échéance de cette carte conformément à la règle retenue ; aucune carte future n’est
  présentée en avance.
- Pause, fermeture et absence de paquet empêchent l’émission de questions ; aucun rattrapage en rafale.
- Les indicateurs correspondent exactement à un jeu d’événements connu et persistent après redémarrage.
- L’utilisation principale fonctionne hors réseau ; les données de révision ne sont pas transmises.
- Aucun partage, compte, service distant, génération IA ou conversion de document libre ne subsiste dans le parcours
  testé.

## 6. Ce que la recette ne démontre pas

La recette ne démontre ni efficacité pédagogique, ni préparation garantie à une certification, ni sécurité contre un
administrateur local, ni compatibilité avec d’autres OS. Toute diffusion élargie, synchronisation ou traitement de
documents non structurés demanderait une nouvelle spécification.
