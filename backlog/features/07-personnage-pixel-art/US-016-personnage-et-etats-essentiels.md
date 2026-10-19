# US-016 — Créer le personnage pixel art et ses états essentiels

- **Feature :** Personnage pixel art
- **Priorité :** 2 — Medium
- **État :** [~] Implémentation prête, validation avec l’hôte US-010 à terminer
- **Dépendances :** US-001 pour le socle WPF
- **Références :** [Assistant de révision](../../../specifications/02-assistant-revision.md), [Compagnon WPF](../03-assistant-de-revision/US-010-compagnon-wpf.md)

## User Story

En tant qu’utilisateur, je veux voir un personnage dessiné en pixel art qui réagit aux questions et à mon autoévaluation afin de rendre l’assistant plus reconnaissable et engageant.

## Description

Créer un personnage original en pixel art, adapté à l’affichage transparent du compagnon WPF et lisible à sa taille cible. Fournir les ressources et leur intégration pour un état **idle**, un état **question** pendant la présentation d’une carte et une réaction visuelle après chacun des quatre résultats d’autoévaluation : **À revoir**, **Difficile**, **Correct** et **Facile**. Les réactions doivent être clairement associées à leur résultat sans modifier ou juger les statistiques de l’utilisateur. « Passer » et la fermeture sans résultat reviennent à l’état neutre/idle ; aucune réaction dédiée à ces actions n’est nécessaire pour cette US.

## Critères d’acceptation

- [~] Le personnage est fourni en pixel art transparent dans un contrôle WPF réutilisable et affiché dans l’application ; son intégration et sa validation dans l’hôte compagnon restent à faire avec l’US-010.
- [x] Un état idle est disponible lorsque le compagnon n’affiche pas de question ni de réaction.
- [x] Un état question est affiché pendant la sollicitation, avant et après révélation de la réponse.
- [x] Une réaction distincte est disponible pour chacun des résultats À revoir, Difficile, Correct et Facile.
- [x] Chaque réaction correspond au résultat transmis après enregistrement et ne peut pas être déclenchée par une action répétée de la même sollicitation.
- [x] « Passer » et fermeture sans résultat ne sont pas présentés comme une autoévaluation ; le personnage revient à l’état neutre/idle.
- [x] L’animation de clignement s’arrête lorsque l’assistant est en pause ou que le contrôle est déchargé ; elle reste confinée au contrôle WPF.
- [x] Les sprites sont intégrés au binaire ; aucun téléchargement ou service distant n’est nécessaire à leur affichage.

## Checklist de réalisation et vérification

- [x] Définir la grille 16 × 16, la palette, les dimensions d’affichage et le rendu pixelisé.
- [x] Produire les sprites idle et question, avec une animation de clignement.
- [x] Produire une réaction identifiable par autoévaluation (À revoir, Difficile, Correct, Facile).
- [x] Définir et implémenter le mapping entre l’état du compagnon, le résultat enregistré et le sprite affiché.
- [x] Intégrer le contrôle WPF local dans l’interface existante, prêt à être hébergé par le compagnon de l’US-010.
- [ ] Vérifier visuellement lisibilité, transparence et échelle réelle sur le compagnon Windows (à valider avec l’hôte US-010).
- [x] Tester que passage et fermeture sans résultat ramènent à idle sans déclencher une réaction d’autoévaluation.
