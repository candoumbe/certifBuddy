# Spécification 03 — statistiques et données locales

> **Type :** produit/fonctionnalité et persistance locale. **Statut :** données personnelles locales et indicateurs MVP
> définis.  
> **Décideur/exécutant :** porteur du projet. **Date :** 19/10/2026.

## 1. Résultat attendu

L’utilisateur peut consulter, pour chaque paquet, un résumé fidèle aux questions présentées et aux actions enregistrées,
qui demeure disponible après fermeture et redémarrage de l’application.

## 2. Modèle de mesure

Une sollicitation est enregistrée lorsqu’une fenêtre de question est effectivement affichée. Un résultat est enregistré
au plus une fois par sollicitation.

| Indicateur    | Définition                                                                                                     |
|---------------|----------------------------------------------------------------------------------------------------------------|
| Présentées    | Nombre de sollicitations effectivement affichées.                                                              |
| À revoir      | Nombre terminées par l’autoévaluation « À revoir ».                                                            |
| Difficile     | Nombre terminées par l’autoévaluation « Difficile ».                                                           |
| Correct       | Nombre terminées par l’autoévaluation « Correct ».                                                             |
| Facile        | Nombre terminées par l’autoévaluation « Facile ».                                                              |
| Passées       | Nombre terminées par l’action « Passer ».                                                                      |
| Sans résultat | Sollicitation affichée mais quittée/fermée sans résultat ; indicateur distinct, non compté comme « À revoir ». |

Indicateurs de répétition espacée :

| Indicateur           | Définition                                                                                                                                                                                                                                                                                                                                  |
|----------------------|---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| Cartes dues          | Nombre de cartes non vues ou dont l’échéance est atteinte.                                                                                                                                                                                                                                                                                  |
| Prochaine révision   | Échéance locale la plus proche parmi les cartes du paquet.                                                                                                                                                                                                                                                                                  |
| Niveau de répétition | Niveau de progression de 0 à 5 conservé pour chaque carte, selon la règle confirmée dans la spécification [02 — Assistant](02-assistant-revision.md). Le résumé global affiche la moyenne arithmétique par carte (niveaux inclusifs de 0 à 5, y compris les cartes non révisées au niveau 0) ; il ne somme jamais les niveaux entre cartes. |

L’écran affiche les compteurs et indicateurs de répétition pour le paquet sélectionné et un total global adapté (pas
d’addition de niveaux entre cartes). La visualisation par période est hors MVP alpha ; son contrat beta est défini au
§2.1. Les données mesurent des actions déclarées, pas la connaissance objective ni la probabilité de réussir une
certification.

## 2.1 Contrat des agrégats temporels (beta)

Les agrégats temporels beta sont calculés à partir des événements `review_events` réellement enregistrés, selon
`ShownAt`. Ils respectent les règles suivantes :

- Les dates de début et de fin sont des dates calendaires locales inclusives. Un événement appartient à la plage si sa
  date, après conversion de son instant UTC vers le fuseau local fourni à la consultation, est comprise entre ces deux
  dates. Il n’est jamais filtré sur la date de réponse.
- La granularité est choisie à partir du nombre inclusif de jours calendaires : quotidienne de 1 à 30 jours,
  hebdomadaire de 31 à 180 jours, mensuelle à partir de 181 jours.
- Une semaine commence le lundi et se termine le dimanche ; un mois va du premier au dernier jour calendaire. Chaque
  période intersectant la sélection produit un agrégat, y compris si son compteur est nul. Les dates `StartDate` et
  `EndDate` retournées sont bornées à la sélection : la première et la dernière période peuvent donc être partielles.
- Chaque présentation de l’historique est affectée à une seule période. Les compteurs `À revoir`, `Difficile`, `Correct`
  et `Facile` sont distincts des compteurs `Passée` et `Sans résultat`. Un événement sans issue (`Outcome` nul) est une
  sollicitation en cours : il compte comme présenté et en cours, jamais comme sans résultat. Seule l’issue enregistrée
  `NoResult` signifie « Sans résultat ».
- Un identifiant d’événement vide, dupliqué dans la plage, un événement absent ou une issue non reconnue rend la source
  invalide : le service échoue explicitement et ne renvoie pas d’agrégat partiel.
- Le périmètre est un identifiant de paquet ou `null` pour tous les paquets. Le calcul et le filtrage sont locaux ;
  aucun accès réseau n’est nécessaire.

## 3. Données conservées

Minimum fonctionnel proposé :

- Paquet : identifiant local, nom, date de création.
- Carte : identifiant local, question, réponse et ordre/index dans le paquet.
- Préférences : paquet actif, intervalle, état de pause/activation.
- Révision : identifiant local de sollicitation, carte et paquet concernés, instant horodaté, autoévaluation éventuelle,
  niveau avant/après et prochaine échéance calculée. Les échéances calculées respectent la règle confirmée : À revoir +2
  min, Difficile +8 min, Correct +1 niveau, Facile +2 niveaux, avec niveaux 1 à 5 fixés à 1 h, 4 h, 1 j, 3 j et 7 j.

Le modèle relationnel et le diagramme des relations sont décrits
dans [07 — Schéma visuel des données](07-schema-des-donnees.md). Le contenu textuel ne doit pas être copié dans les
journaux techniques. Le détail de l’historique n’est pas exporté vers un service distant. La suppression d’un paquet
supprime ses cartes et son historique associé après confirmation.

## 4. Critères d’acceptation

| ID      | Type           | Critère                                                                                                                                                                                                        | Score | Annotation                                 |
|---------|----------------|----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|:-----:|--------------------------------------------|
| STAT-01 | Fonctionnel    | Les statistiques par paquet montrent les sollicitations présentées, les résultats distincts des quatre autoévaluations, les passages et les sans-résultat, ainsi que les cartes dues et la prochaine échéance. |   3   | `[Assumed: verify — indicateurs proposés]` |
| STAT-02 | Exactitude     | Pour un jeu de sollicitations de composition connue, les compteurs par résultat et le nombre de cartes dues correspondent exactement aux événements et échéances attendus.                                     |   3   | `[Assumed: verify]`                        |
| STAT-03 | Persistance    | Après redémarrage, tous les compteurs correspondent aux événements locaux déjà confirmés, sans doublon.                                                                                                        |   3   | `[Assumed: verify]`                        |
| STAT-04 | Négatif        | Une action répétée pour la même sollicitation ne modifie pas les compteurs une seconde fois.                                                                                                                   |   3   | `[Assumed: verify]`                        |
| STAT-05 | Négatif        | Aucun endpoint distant, compte ou télémétrie transmet les questions, réponses ou résultats de révision.                                                                                                        |   3   | `[Validated — local uniquement]`           |
| STAT-06 | Suppression    | Après confirmation de suppression d’un paquet, celui-ci, ses cartes et ses statistiques ne sont plus visibles ni sélectionnables dans l’application.                                                           |   3   | `[Assumed: verify]`                        |
| STAT-07 | Interprétation | L’interface indique que les résultats sont des autoévaluations et ne présente aucun taux comme une prédiction de réussite à l’examen.                                                                          |   3   | `[Assumed: verify]`                        |

## 5. Conditions d’échec

| ID        | Hypothèse                                                            | Signal                                                                                              | Action                                                                                     |
|-----------|----------------------------------------------------------------------|-----------------------------------------------------------------------------------------------------|--------------------------------------------------------------------------------------------|
| FC-STAT-1 | Une action de réponse peut être associée à une sollicitation unique. | Double-clic, fermeture ou rejeu compte deux résultats.                                              | Rendre la finalisation idempotente au niveau de la sollicitation, puis refaire STAT-02/04. |
| FC-STAT-2 | Le stockage local survit aux arrêts normaux et accidentels.          | Les événements validés disparaissent ou produisent des compteurs contradictoires après redémarrage. | Ne pas annoncer la persistance ; corriger et tester récupération avant livraison.          |

## 6. Ambiguïtés et décisions ouvertes

| Question                                                     | Proposition / état                                                                                          |
|--------------------------------------------------------------|-------------------------------------------------------------------------------------------------------------|
| Faut-il un historique détaillé ou uniquement des compteurs ? | Compteurs exacts et événement minimal sont retenus ; conserver l’historique nécessaire à leur calcul local. |
| Quelles périodes/graphes ?                                   | Hors MVP ; aucun graphique ou analyse temporelle requis.                                                    |
| Combien de temps conserver ?                                 | Tant que le paquet local existe ; suppression avec le paquet. Durée de rétention indépendante non requise.  |
| L’autoévaluation mesure-t-elle la maîtrise ?                 | Non ; elle mesure l’action déclarée par l’utilisateur.                                                      |

## Registre d’hypothèses

| ID       | Hypothèse                                                                              | Confiance | Invalidation                                                                  |
|----------|----------------------------------------------------------------------------------------|:---------:|-------------------------------------------------------------------------------|
| A-STAT-1 | Compteurs par résultat, nombre dû et prochaine échéance suffisent pour le premier MVP. |     M     | Le porteur précise d’autres métriques obligatoires.                           |
| A-STAT-2 | L’historique n’est conservé qu’aussi longtemps que le paquet.                          |     H     | Le porteur demande de conserver des statistiques après suppression du paquet. |
| A-STAT-3 | Aucun export de statistiques n’est requis.                                             |     M     | Le porteur demande une sauvegarde ou un rapport exportable.                   |

## Déclencheurs de révision

1. Demande de statistiques par jour/semaine — définir période, fuseau et règles d’agrégation.
2. Demande de sauvegarde/restauration — définir format, emplacement, chiffrement et traitement des collisions.
3. Suppression d’un paquet sans perte de statistiques — séparer les règles de conservation et clarifier les données
   conservées.
