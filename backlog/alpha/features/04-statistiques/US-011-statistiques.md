# US-011 — Consulter les statistiques fiables d’un paquet et le résumé global

- **Feature :** Statistiques
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** US-002, US-005, US-007, US-008
-
**Références :** [Statistiques et données locales](../../../specifications/03-statistiques-et-donnees-locales.md), [Schéma des données](../../../specifications/07-schema-des-donnees.md)

## User Story

En tant qu’utilisateur, je veux consulter le nombre de questions présentées et leurs résultats, ainsi que les cartes
dues et la prochaine échéance, afin de suivre mon activité sans interpréter ces résultats comme une prédiction d’examen.

## Description

Dériver les indicateurs des événements locaux, sans compteur dupliqué : présentées, À revoir, Difficile, Correct,
Facile, Passées, Sans résultat, cartes dues et prochaine échéance. Montrer les valeurs pour le paquet actif/sélectionné
et fournir un résumé global dont le niveau de répétition n’additionne pas les niveaux de plusieurs cartes. Préciser que
les résultats sont des autoévaluations. Les événements ne sont comptés qu’une fois.

## Critères d’acceptation

- [x] Les compteurs par paquet distinguent présentées, les quatre autoévaluations, passées et sans résultat.
- [x] Les cartes dues incluent les cartes non vues et celles dont l’échéance est atteinte.
- [x] La prochaine échéance affichée est la plus proche parmi les cartes du paquet ; aucune échéance future n’est
  comptée comme due.
- [x] Le résumé global est cohérent et ne calcule pas une somme de niveaux de répétition entre cartes ; il affiche le
  niveau moyen par carte.
- [x] Pour un jeu d’événements contrôlé, tous les compteurs et cartes dues correspondent exactement aux valeurs
  attendues.
- [x] Une sollicitation ou une action finale répétée ne compte pas deux fois, y compris après redémarrage.
- [x] L’interface indique que les résultats sont des autoévaluations et ne prétend pas prédire la réussite à un examen.
- [x] Après suppression confirmée d’un paquet, ses statistiques ne sont plus visibles.

## Checklist de réalisation et vérification

- [x] Créer les requêtes statistiques à partir des événements et états de cartes persistés.
- [x] Implémenter l’affichage par paquet et le résumé global.
- [x] Définir explicitement l’agrégation globale sans somme de niveaux par carte.
- [x] Ajouter le libellé d’interprétation des autoévaluations.
- [x] Tester un jeu connu, les échéances, les résultats distincts et l’idempotence.
- [x] Vérifier persistance après redémarrage et disparition après suppression.
