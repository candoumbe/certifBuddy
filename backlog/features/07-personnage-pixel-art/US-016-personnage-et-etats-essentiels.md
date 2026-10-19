# US-016 — Créer le personnage pixel art et ses états essentiels

- **Feature :** Personnage pixel art
- **Priorité :** 2 — Medium
- **État :** [ ] À faire
- **Dépendances :** US-001 pour le socle WPF
- **Références :** [Assistant de révision](../../../specifications/02-assistant-revision.md), [Compagnon WPF](../03-assistant-de-revision/US-010-compagnon-wpf.md)

## User Story

En tant qu’utilisateur, je veux voir un personnage dessiné en pixel art qui réagit aux questions et à mon autoévaluation afin de rendre l’assistant plus reconnaissable et engageant.

## Description

Créer un personnage original en pixel art, adapté à l’affichage transparent du compagnon WPF et lisible à sa taille cible. Fournir les ressources et leur intégration pour un état **idle**, un état **question** pendant la présentation d’une carte et une réaction visuelle après chacun des quatre résultats d’autoévaluation : **À revoir**, **Difficile**, **Correct** et **Facile**. Les réactions doivent être clairement associées à leur résultat sans modifier ou juger les statistiques de l’utilisateur. « Passer » et la fermeture sans résultat reviennent à l’état neutre/idle ; aucune réaction dédiée à ces actions n’est nécessaire pour cette US.

## Critères d’acceptation

- [ ] Le personnage est fourni en pixel art avec fond transparent et s’affiche correctement dans le compagnon WPF.
- [ ] Un état idle est disponible lorsque le compagnon n’affiche pas de question ni de réaction.
- [ ] Un état question est affiché pendant la sollicitation, avant et après révélation de la réponse.
- [ ] Une réaction distincte est disponible pour chacun des résultats À revoir, Difficile, Correct et Facile.
- [ ] Chaque réaction correspond au résultat réellement enregistré et ne peut pas être déclenchée par une action répétée de la même sollicitation.
- [ ] « Passer » et fermeture sans résultat ne sont pas présentés comme une autoévaluation ; le personnage revient à l’état neutre/idle.
- [ ] Les animations essentielles peuvent être suspendues avec le compagnon en pause et ne perturbent ni l’affichage de la question ni l’interaction avec les fenêtres sous-jacentes.
- [ ] Les ressources sont locales ; aucun téléchargement ou service distant n’est nécessaire à leur affichage.

## Checklist de réalisation et vérification

- [ ] Définir la grille, la palette, les dimensions et le rendu cible du personnage avant la production des sprites.
- [ ] Produire les sprites ou séquences d’images idle et question.
- [ ] Produire une réaction identifiable par autoévaluation (À revoir, Difficile, Correct, Facile).
- [ ] Définir et implémenter le mapping entre l’état du compagnon, l’action enregistrée et l’animation à afficher.
- [ ] Intégrer les ressources au compagnon WPF sans requête réseau.
- [ ] Vérifier lisibilité, transparence, transitions, pause et affichage à l’échelle réelle sur Windows.
- [ ] Tester que passage et fermeture sans résultat ramènent à idle sans déclencher une réaction d’autoévaluation.
