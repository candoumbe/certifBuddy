# BETA-US-031 — Valider clavier, focus et contrastes des parcours beta

- **Feature :** Validation et livraison
- **Priorité :** 2 — Medium
- **État :** [ ] À faire
- **Dépendances :** BETA-US-030
- **Références :** [UI/UX beta, AC-8 et D-BETA-7](../../../../specifications/08-beta-ui-ux.md)

## User Story

En tant qu’utilisateur, je veux des contrôles accessibles au clavier et des états lisibles afin d’utiliser l’application
sans dépendre d’un code couleur.

## Critères d’acceptation

- [ ] Les quatre pages et les contrôles de révision sont parcourables et actionnables au clavier, avec focus visible et
  ordre cohérent.
- [ ] Le focus est géré lors d’une validation de formulaire, confirmation ou fermeture, sans piège clavier.
- [ ] Texte courant : au moins 4,5:1 ; grand texte et composants graphiques : au moins 3:1.
- [ ] États actif/erreur/sélection et légendes restent compréhensibles sans la couleur seule.
- [ ] Les mesures et parcours FR/EN sont consignés ; toute non-conformité est corrigée avant la recette.

## Checklist de réalisation et vérification

- [ ] Exécuter les parcours sans souris et mesurer les couples de couleurs effectivement rendus.
- [ ] Vérifier formulaires invalides, confirmations, graphes et choix de preset.
- [ ] Refaire les contrôles après correction ; ne pas déduire une conformité WCAG complète du seul contraste.
