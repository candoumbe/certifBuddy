# BETA-US-033 — Vérifier la non-régression, la migration alpha et le hors-ligne

- **Feature :** Validation et livraison
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** BETA-US-006, BETA-US-009, BETA-US-011, BETA-US-012, BETA-US-013, BETA-US-016, BETA-US-017,
  BETA-US-018, BETA-US-028, BETA-US-029
-
**Références :** [UI/UX beta, AC-3, AC-9 et AC-10](../../../../specifications/08-beta-ui-ux.md), [Avatar beta, AC-5 et AC-6](../../../../specifications/09-beta-avatar.md)

## User Story

En tant qu’utilisateur de l’alpha, je veux retrouver mes données et mes parcours en beta afin de mettre à jour
l’application sans perdre mes révisions.

## Description

Chaque US livre déjà ses tests ciblés. Cette US assemble les preuves de régression et les scénarios d’intégration, sans
devenir le seul endroit où les tests sont écrits.

## Critères d’acceptation

- [ ] Les tests existants et nouveaux couvrent X = 1, série partielle, doublons exclus, cadence après fin, interruption
  idempotente et demande manuelle unique.
- [ ] Une copie de base alpha migre sans perdre cartes, historique, niveaux, échéances et préférences ; X absent devient
  1.
- [ ] Création/édition/suppression et agrégats ont des résultats exacts après redémarrage.
- [ ] Les parcours et les trois presets avec leurs sept familles fonctionnent hors réseau sans Atelier, scripts de
  génération ni éditeur sur le poste d’exécution ; aucun compte ou service distant n’est requis.
- [ ] Les preuves de la voie retenue incluent régénération hors réseau depuis les sources versionnées, égalité des
  pixels/métadonnées, conformité du manifeste et provenance/droits. Si le repli est utilisé, son autorisation datée
  précède sa qualification ; une voie non retenue n’est pas exigée pour la recette.
- [ ] Les erreurs attendues restent explicites ; aucun contenu de carte n’est ajouté aux journaux techniques.
- [ ] Build et suites pertinentes passent ; un échec préexistant est identifié, pas masqué par un changement sans
  rapport.

## Checklist de réalisation et vérification

- [ ] Réutiliser les runners et la CI existants ; compléter les seuls scénarios transversaux manquants.
- [ ] Tester sur une copie isolée de base alpha, jamais sur les données personnelles originales.
- [ ] Consigner commandes, résultats, version testée et limites non vérifiées.
