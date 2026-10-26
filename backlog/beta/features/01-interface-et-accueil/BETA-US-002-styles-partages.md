# BETA-US-002 — Appliquer un langage visuel WPF partagé

- **Feature :** Interface et accueil
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** BETA-US-001
- **Références :** [UI/UX beta, AC-8](../../../../specifications/08-beta-ui-ux.md)

## User Story

En tant qu’utilisateur, je veux des contrôles et des états visuels uniformes afin de comprendre les interactions dans
toute l’application.

## Description

Décliner les maquettes validées en ressources WPF partagées : typographie, espacements, couleurs, boutons, champs,
cartes de synthèse et messages. Ne pas introduire un système de thèmes configurables.

## Critères d’acceptation

- [ ] Les styles sont réutilisables dans les quatre espaces, sans copies divergentes.
- [ ] Focus, sélection, erreur et désactivation ont un rendu identifiable ; la couleur n’est pas leur seul signal.
- [ ] Le texte courant atteint 4,5:1 ; grand texte et composants graphiques atteignent 3:1.
- [ ] Les textes longs FR/EN et les messages d’erreur restent lisibles dans les dispositions retenues.

## Checklist de réalisation et vérification

- [ ] Réutiliser les mécanismes WPF et ressources de l’application existante.
- [ ] Intégrer les styles et comparer leurs états aux maquettes.
- [ ] Mesurer les contrastes et vérifier le focus dans une fenêtre Windows.
