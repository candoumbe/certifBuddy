# BETA-US-015 — Choisir le paquet et la période des graphiques

- **Feature :** Statistiques
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** BETA-US-003, BETA-US-014
- **Références :** [UI/UX beta, AC-6 et AC-7](../../../../specifications/08-beta-ui-ux.md)

## User Story

En tant qu’utilisateur, je veux régler les dates et le périmètre des statistiques afin de consulter la période qui m’intéresse.

## Critères d’acceptation

- [ ] La période initiale couvre les 30 derniers jours selon le contrat calendaire de BETA-US-014.
- [ ] Dates de début et de fin sont réglables ; début après fin est refusé explicitement.
- [ ] Le paquet consulté ou le périmètre global est identifiable et transmis aux vues statistiques.
- [ ] Un changement de filtre recalcule les données sans changer le paquet actif de révision.
- [ ] Une période vide conserve titres et filtres et affiche un état vide, pas un graphe inventé.
- [ ] Une erreur de lecture est distincte d’une absence de données.

## Checklist de réalisation et vérification

- [ ] Raccorder filtres et service d’agrégats dans l’espace Statistiques.
- [ ] Tester période initiale, une journée, bornes invalides et paquet supprimé.
- [ ] Vérifier l’absence d’effet métier sur une session active.
