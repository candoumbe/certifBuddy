# US-015 — Démontrer le parcours MVP complet sur Windows

- **Feature :** Recette et livraison
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** US-003, US-004, US-005, US-006, US-007, US-008, US-009, US-010, US-011, US-012, US-013, US-014,
  US-016
-
**Références :** [Recette et livraison](../../../specifications/05-recette-et-livraison.md), [PRD](../../../specifications/tasks/prd-certif-buddy.md)

## User Story

En tant que porteur du projet, je veux vérifier le parcours complet sur Windows, hors réseau et après redémarrage afin
de démontrer que le MVP répond à son périmètre sans introduire de fonction exclue.

## Description

Exécuter la recette de référence avec un corpus synthétique autorisé : import conforme et invalide, aperçu/correction,
gestion de paquets, révision, cadence, pause/reprise, statistiques, persistance, erreurs et confidentialité. Vérifier le
compagnon sur le poste cible. Produire une version Release lançable et consigner les résultats observés. Cette US ne
requiert pas d’installateur ou de mise à jour automatique non spécifiés.

## Critères d’acceptation

- [ ] Un fichier JSON conforme crée exactement le paquet confirmé ; les erreurs et dépassements sont refusés
  explicitement.
- [ ] Le paquet peut être sélectionné, renommé et supprimé avec les effets attendus sur ses données.
- [ ] L’assistant révèle la réponse sur demande et enregistre les évaluations/passages sans doublon.
- [ ] La cadence et les échéances sont respectées ; pause, fermeture, veille et reprise n’entraînent aucun rattrapage en
  rafale.
- [ ] Les compteurs sont exacts pour le jeu de sollicitations de recette et persistent après redémarrage.
- [ ] Le parcours principal fonctionne hors réseau, sans transfert de contenu ni contenu de carte dans les journaux.
- [ ] L’interface FR/EN et le compagnon WPF sont vérifiés sur le poste Windows cible.
- [ ] Le personnage pixel art affiche au minimum ses états idle, question et les réactions correspondant aux quatre
  autoévaluations.
- [ ] Aucun partage, compte, API/backend, cloud, synchronisation, génération IA ou conversion de document libre
  n’apparaît dans le parcours.
- [ ] La version Release démarre manuellement et l’application ne s’installe pas au démarrage Windows.
- [ ] Le compte rendu de recette indique les scénarios exécutés, les résultats, les écarts et les blocages résiduels ;
  aucun échec critique n’est déclaré accepté silencieusement.

## Checklist de réalisation et vérification

- [ ] Préparer un jeu de données synthétique couvrant accents, Unicode, caractères échappés, erreurs, doublons et
  dépassements.
- [ ] Exécuter les scénarios E2E-01 à E2E-13 de la spécification 05.
- [ ] Vérifier la base après redémarrage et après une interruption contrôlée.
- [ ] Vérifier focus, interactions, déplacement et multi-écran du compagnon sur Windows.
- [ ] Inspecter le trafic réseau et les journaux de l’application.
- [ ] Produire et lancer la build Release sur le poste cible.
- [ ] Consigner l’état de chaque scénario et corriger les écarts avant de déclarer le MVP démontré.
