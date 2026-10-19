# US-013 — Utiliser l’application hors ligne et comprendre les erreurs de stockage

- **Feature :** Confidentialité et interface
- **Priorité :** 1 — High
- **État :** [ ] À faire
- **Dépendances :** US-002, US-003, US-007, US-011
- **Références :** [Architecture locale](../../../specifications/04-architecture-locale.md), [Statistiques et données locales](../../../specifications/03-statistiques-et-donnees-locales.md)

## User Story

En tant qu’utilisateur, je veux que mes données de révision restent sur mon appareil et que les erreurs locales soient signalées clairement afin de ne pas croire à tort que mes données sont enregistrées ou transmises de façon sécurisée.

## Description

Garantir que le parcours principal fonctionne sans réseau et qu’aucune donnée de questions, réponses, préférences ou révision n’est transmise à un service distant. Ne pas écrire le contenu des cartes dans les journaux de diagnostic. Les erreurs de lecture/écriture/corruption ne doivent jamais produire une confirmation de succès ou remplacer automatiquement la base par un état vide. Les limites de protection locale (pas de chiffrement garanti, pas de sauvegarde/synchronisation) ne doivent pas être masquées par des promesses UI.

## Critères d’acceptation

- [ ] Import, révision, statistiques et gestion des paquets restent utilisables hors réseau.
- [ ] L’inspection du trafic d’un parcours complet ne révèle aucune connexion nécessaire ou transmission du contenu de révision.
- [ ] Les journaux ne contiennent ni questions, ni réponses, ni détails de contenu de cartes.
- [ ] Une erreur d’accès, d’écriture ou de corruption SQLite est affichée clairement et aucune réussite non enregistrée n’est annoncée.
- [ ] Une base inaccessible/corrompue n’est pas remplacée par une base vide présentée comme un état normal.
- [ ] Aucun compte, service distant, démarrage automatique, surveillance globale, capture d’écran ou frappe globale n’est activé.
- [ ] L’interface ne prétend pas fournir chiffrement, sauvegarde, synchronisation ou protection contre un administrateur local.

## Checklist de réalisation et vérification

- [ ] Éviter toute dépendance fonctionnelle à un service en ligne.
- [ ] Centraliser les messages d’erreur de persistance et les remonter aux vues utilisatrices.
- [ ] Vérifier que les logs sont sans contenu de carte et qu’aucune télémétrie n’est ajoutée.
- [ ] Tester les parcours avec le réseau désactivé.
- [ ] Tester les scénarios de base inaccessible, erreur d’écriture et corruption contrôlée.
- [ ] Inspecter connexions et journaux lors de l’import et d’une session de révision.
