# US-009 — Respecter la cadence, la pause et la reprise sans rattrapage

- **Feature :** Assistant de révision
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** US-006, US-007, US-008
-
**Références :** [Assistant de révision](../../../specifications/02-assistant-revision.md), [Recette et livraison](../../../specifications/05-recette-et-livraison.md)

## User Story

En tant qu’utilisateur, je veux que les sollicitations suivent mon rythme et s’arrêtent pendant une pause ou une
indisponibilité afin de ne pas recevoir de questions en rafale à la reprise.

## Description

Distinguer l’intervalle global entre présentations de l’échéance individuelle d’une carte. Après finalisation, attendre
un intervalle global complet avant la sollicitation suivante ; si aucune carte n’est admissible à ce moment-là, attendre
qu’une carte le devienne. La première activation manuelle en session peut montrer immédiatement une carte admissible. Au
lancement manuel après fermeture, à la reprise de pause, de veille ou de verrouillage, attendre un intervalle complet.
Ne jamais démarrer automatiquement avec Windows ni rattraper les créneaux manqués.

## Critères d’acceptation

- [x] L’assistant ne montre au plus qu’une sollicitation à la fois.
- [x] Après une finalisation, aucune nouvelle sollicitation n’apparaît avant l’intervalle global configuré.
- [x] Une carte déjà admissible est présentée dès que l’intervalle global est écoulé ; une carte qui devient admissible
  après ce délai attend jusqu’à son échéance.
- [x] À la première activation manuelle de la session, la première carte admissible peut être présentée immédiatement.
- [x] Pause, désactivation, fermeture, absence de paquet, veille et verrouillage empêchent toute sollicitation.
- [x] À la reprise et après lancement manuel avec préférence activée, l’application attend un intervalle complet ;
  aucune sollicitation manquée n’est rattrapée.
- [x] Aucun démarrage automatique de Windows n’est installé ou activé.

## Checklist de réalisation et vérification

- [x] Implémenter l’ordonnanceur avec une horloge contrôlable (`TimeProvider`).
- [x] Séparer intervalle global et échéance individuelle au niveau métier.
- [x] Gérer activation initiale, pause/reprise et lancement manuel après redémarrage.
- [x] Réinitialiser la prochaine échéance globale au retour de veille/déverrouillage.
- [x] Vérifier l’arrêt en cas de paquet absent/vide, assistant désactivé ou application fermée.
- [x] Tester absence de rattrapage et absence de rafale avec des scénarios temporels contrôlés.
- [x] Vérifier qu’aucun mécanisme de démarrage Windows n’est enregistré.

## Vérifications réalisées

- `AssistantSessionTests` couvre l’activation immédiate, le délai exact, l’absence de carte admissible, les
  présentations concurrentes, la pause/reprise, la veille/verrouillage, la fermeture et les limites de cadence.
- La solution et le projet WPF compilent ; `dotnet test CertifBuddy.sln` passe.
- L’intégration WPF interroge séparément l’admissibilité de la carte, attend via un minuteur sans rattrapage, ferme la
  sollicitation pendant le verrouillage/la veille et retire ses écouteurs à la fermeture.
- Recherche dans le dépôt : aucun mécanisme de démarrage automatique Windows n’est présent.
