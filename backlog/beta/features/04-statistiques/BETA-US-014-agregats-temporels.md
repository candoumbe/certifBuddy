# BETA-US-014 — Calculer des agrégats temporels exacts

- **Feature :** Statistiques
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** Aucune US beta ; événements SQLite et statistiques alpha existants.
-
**Références :** [UI/UX beta, AC-6](../../../../specifications/08-beta-ui-ux.md), [Mesures alpha](../../../../specifications/03-statistiques-et-donnees-locales.md)

## User Story

En tant qu’utilisateur, je veux des graphiques calculés sur mon historique réel afin de comprendre mon activité sans
chiffres inventés.

## Critères d’acceptation

- [ ] Les événements alpha réels permettent de distinguer présentations, quatre autoévaluations, passages et
  sans-résultat ; tout manque bloquant est signalé avant les graphes.
- [ ] Le service filtre par paquet ou global et par plage de dates selon le fuseau local.
- [ ] Le regroupement est journalier jusqu’à 30 jours, hebdomadaire de 31 à 180 jours, mensuel au-delà.
- [ ] Les bornes de dates, le début de semaine et les périodes partielles sont définis explicitement dans le contrat et
  les spécifications avant intégration des graphes.
- [ ] Aucun événement n’est omis ou compté deux fois aux bornes, changements de mois ou d’heure.
- [ ] Les autoévaluations n’incluent ni passages ni sans-résultat ; aucun réseau n’est utilisé.

## Checklist de réalisation et vérification

- [ ] Examiner les horodatages existants et fixer les conventions calendaires avec le porteur si un choix produit est
  nécessaire.
- [ ] Tester des jeux connus sur 30/31/180/181 jours, minuit et changements d’heure.
- [ ] Comparer sommes des agrégats et compteurs des événements source, avec période partielle.
