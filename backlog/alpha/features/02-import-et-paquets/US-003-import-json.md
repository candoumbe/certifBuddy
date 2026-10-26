# US-003 — Importer un paquet JSON v1 valide sans perte ni exécution de contenu

- **Feature :** Import et paquets
- **Priorité :** 1 — High
- **État :** [~] En cours — validation du corpus réel requise
- **Dépendances :** US-002
-
**Références :** [Import et paquets](../../../specifications/01-import-paquets.md), [JSON Schema v1](../../../specifications/schemas/certif-buddy-package-v1.schema.json)

## User Story

En tant qu’utilisateur, je veux importer un fichier JSON de questions-réponses conforme afin de créer un paquet local
avec les mêmes cartes et le même ordre.

## Description

Permettre la sélection d’un fichier local UTF-8 conforme au contrat `certif-buddy` version 1. Vérifier format, version,
titre, cartes, champs facultatifs, tags et propriétés inconnues. Respecter les limites de 10 Mio et 5 000 cartes avec
refus intégral en cas de dépassement. Les chaînes importées sont du texte inerte ; aucune donnée de progression n’est
importée et le fichier source n’est pas conservé. Avant de figer le parseur, vérifier le schéma avec un exemple réel
autorisé fourni par le porteur.

## Critères d’acceptation

- [x] Un paquet valide avec N cartes est analysé avec son titre, ses cartes et l’ordre source préservés.
- [x] Les champs `format`, `schemaVersion`, `title`, `cards`, `question` et `answer` sont validés conformément au
  contrat v1.
- [x] `explanation`, `language` et `tags` sont traités conformément au contrat ; les tags sont nettoyés et dédupliqués
  sans distinction de casse.
- [x] Un fichier de plus de 10 Mio ou de plus de 5 000 cartes est refusé entièrement, sans import partiel ou troncature
  silencieuse.
- [x] Une racine invalide, un JSON mal formé, un encodage non UTF-8, des propriétés JSON dupliquées ou une version
  inconnue produisent un diagnostic explicite.
- [x] Les contenus qui ressemblent à du HTML, script ou balisage sont traités comme texte inerte.
- [x] Les cartes identiques restent distinctes et dans l’ordre source ; un avertissement de doublon peut être présenté.
- [x] Un modèle JSON v1 peut être enregistré depuis l’application et son contenu est accepté par le parseur d’import.
- [ ] L’adéquation du contrat v1 est vérifiée sur un exemple de corpus réel autorisé avant la finalisation du parseur.

## Checklist de réalisation et vérification

- [ ] Obtenir un exemple de corpus réel dont l’usage est autorisé et vérifier qu’il est représentable par le contrat v1.
- [x] Implémenter le sélecteur de fichier et le parseur UTF-8 strict.
- [x] Appliquer les validations et limites du schéma v1, y compris les champs inconnus.
- [x] Préserver l’ordre et le texte brut ; générer les identifiants localement.
- [x] Refuser intégralement les entrées hors limite ou structurellement invalides.
- [x] Tester accents, Unicode, caractères échappés, champs facultatifs, tags et doublons.
- [x] Générer un modèle d’import modifiable conforme au contrat v1 et au parseur.
- [x] Vérifier que le fichier source n’est pas modifié ni conservé après l’import.

## Fichiers concernés

- `CertifBuddy.Core/PackageImportParser.cs` — validation JSON v1, UTF-8 strict, diagnostics et limites.
- `CertifBuddy.Core/PackageImportTemplate.cs` — génération d’un exemple JSON v1 conforme.
- `CertifBuddy.Core/ImportedPackage.cs` — données d’aperçu et génération locale des enregistrements.
- `CertifBuddy.Core/PackageImportException.cs` — erreurs d’import explicites.
- `CertifBuddy.Infrastructure/PackageImportFileReader.cs` — lecture bornée du fichier sélectionné sans copie
  persistante.
- `CertifBuddy.Desktop/MainWindow.xaml` et `.xaml.cs` — import, sélection de fichier, enregistrement du modèle et
  persistance après confirmation.
- `CertifBuddy.Desktop/ImportPreviewWindow.xaml` et `.xaml.cs` — aperçu en lecture seule et modification du titre avant
  création.
- `CertifBuddy.Tests/PackageImportParserTests.cs`, `PackageImportFileReaderTests.cs` et
  `ImportedPackagePersistenceTests.cs` — validation, limites, source inchangée et persistance.

La correction et l’exclusion de cartes invalides dans l’aperçu restent dans le périmètre de l’US-004.
