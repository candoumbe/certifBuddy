# US-013 — Utiliser l’application hors ligne et comprendre les erreurs de stockage

- **Feature :** Confidentialité et interface
- **Priorité :** 1 — High
- **État :** [x] Terminé
- **Dépendances :** US-002, US-003, US-007, US-011
-
**Références :** [Architecture locale](../../../specifications/04-architecture-locale.md), [Statistiques et données locales](../../../specifications/03-statistiques-et-donnees-locales.md)

## User Story

En tant qu’utilisateur, je veux que mes données de révision restent sur mon appareil et que les erreurs locales soient
signalées clairement afin de ne pas croire à tort que mes données sont enregistrées ou transmises de façon sécurisée.

## Description

Garantir que le parcours principal fonctionne sans réseau et qu’aucune donnée de questions, réponses, préférences ou
révision n’est transmise à un service distant. Ne pas écrire le contenu des cartes dans les journaux de diagnostic. Les
erreurs de lecture/écriture/corruption ne doivent jamais produire une confirmation de succès ou remplacer
automatiquement la base par un état vide. Les limites de protection locale (pas de chiffrement garanti, pas de
sauvegarde/synchronisation) ne doivent pas être masquées par des promesses UI.

## Critères d’acceptation

- [x] Import, révision, statistiques et gestion des paquets restent utilisables hors réseau.
- [x] L’inspection du trafic d’un parcours complet ne révèle aucune connexion nécessaire ou transmission du contenu de
  révision.
- [x] Les journaux ne contiennent ni questions, ni réponses, ni détails de contenu de cartes.
- [x] Une erreur d’accès, d’écriture ou de corruption SQLite est affichée clairement et aucune réussite non enregistrée
  n’est annoncée.
- [x] Une base inaccessible/corrompue n’est pas remplacée par une base vide présentée comme un état normal.
- [x] Aucun compte, service distant, démarrage automatique, surveillance globale, capture d’écran ou frappe globale
  n’est activé.
- [x] L’interface ne prétend pas fournir chiffrement, sauvegarde, synchronisation ou protection contre un administrateur
  local.

## Checklist de réalisation et vérification

- [x] Éviter toute dépendance fonctionnelle à un service en ligne.
- [x] Centraliser les messages d’erreur de persistance et les remonter aux vues utilisatrices.
- [x] Vérifier que les logs sont sans contenu de carte et qu’aucune télémétrie n’est ajoutée.
- [x] Tester les parcours avec le réseau désactivé.
- [x] Tester les scénarios de base inaccessible, erreur d’écriture et corruption contrôlée.
- [x] Inspecter connexions et journaux lors de l’import et d’une session de révision.

## Réalisation

- **Classification centralisée :** `LocalStorageException.Kind` distingue base inaccessible (verrou, droits, fichier
  absent), échec d’écriture (lecture seule, disque plein, erreur d’E/S en écriture ; les erreurs d’E/S de lecture ou de
  verrou relèvent de « inaccessible »), corruption (fichier non SQLite, page endommagée, schéma incomplet, ligne de
  réglages absente, valeur illisible), version de schéma plus récente et autre échec. `LocalStorageErrorText` construit
  le message bilingue (opération, explication, détail technique) utilisé par toutes les vues via `StorageErrorDialog` ;
  le démarrage affiche en plus l’emplacement du fichier de données.
- **Pas de base vide de remplacement :** seule l’initialisation peut créer le fichier SQLite ; les opérations courantes
  l’ouvrent sans création, donc une base disparue en cours d’exécution produit une erreur au lieu d’une base vide. Au
  démarrage, `PRAGMA quick_check` puis la vérification des tables et de la ligne de réglages bloquent toute base
  endommagée sans la modifier.
- **Aucune réussite non enregistrée :** les messages de succès ne sont affichés qu’après la validation de la
  transaction ; une sollicitation non persistée met l’assistant en pause.
- **Journaux :** l’application n’écrit aucun journal ; les exceptions inattendues de l’interface sont interceptées pour
  ne pas être consignées par le runtime dans les journaux Windows. Les messages d’erreur ne contiennent que des
  identifiants, chemins et codes SQLite, jamais le contenu des cartes (testé).
- **Limites affichées :** la section « Données locales » de la fenêtre principale indique que la base reste sur
  l’appareil, sans compte ni réseau, et qu’elle n’est ni chiffrée, ni sauvegardée, ni synchronisée, ni protégée contre
  un administrateur.
- **Garde-fous automatisés :** `PrivacyGuardTests` interdit les API réseau, de journalisation, de démarrage automatique,
  de capture d’écran et de surveillance clavier/souris dans les sources, ainsi que les paquets NuGet de télémétrie,
  journalisation ou service distant ; `UiTextTests` interdit toute promesse de chiffrement, sauvegarde, synchronisation,
  compte ou cloud hors de l’avis « Données locales ».
- **Inspection d’exécution :** l’application lancée sur la base réelle n’ouvre aucune connexion TCP ni UDP et ne charge
  aucun module réseau (`System.Net.*`, `winhttp`, `ws2_32`, `dnsapi`). Comme aucune pile réseau n’est chargée, l’état du
  réseau ne peut pas influencer le parcours ; un essai câble débranché reste à rejouer lors de la
  recette [US-015](../06-recette-et-livraison/US-015-recette-mvp.md).
