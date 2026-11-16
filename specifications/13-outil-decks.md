# Spécification 13 : outil de compilation, décompilation et validation

> **Statut :** décisions fonctionnelles validées, pas encore implémentées.
> **Date :** 12/11/2026.
> **Format compilé :** `.bdeck`.

## 1. Objet et séparation des documents

L'outil transforme un deck source en fichier binaire typé et versionné, et effectue l'opération inverse.
Il est utilisable sans interaction par un agent, avec diagnostics explicites et code de sortie indiquant
le succès ou l'échec.

- Les auteurs du nouveau format utilisent [le contrat YAML](12-format-decks-et-cartes.md).
- Les conversions d'anciens fichiers utilisent uniquement si nécessaire [le contrat legacy](14-conversion-legacy-decks.md).
- Ce document décrit l'outil sans inclure le schéma historique.

Choix d'implémentation : outil C#/.NET 10, commandes `compile`, `validate` et `decompile`.
Le codec `.bdeck` est une archive ZIP avec manifeste JSON typé et versionné et images embarquées.
La validation des images nécessite Windows, comme l'application Desktop.

## 2. Opérations

| Opération | Entrée | Résultat |
|---|---|---|
| Compilation normale | YAML du deck + dossier d'images explicite | Fichier `.bdeck` autonome. |
| Compilation legacy, option explicite | Ancien fichier supporté et éventuelles options de conversion | Fichier `.bdeck` au même contrat cible. |
| Décompilation | Fichier `.bdeck` | YAML et dossier d'images. |
| Validation seule d'une source | YAML + dossier d'images | Diagnostics uniquement. |
| Validation seule d'un compilé | Fichier `.bdeck` | Diagnostics uniquement. |

La compilation legacy n'est pas une détection implicite du mode normal.
L'application n'accepte que le nouveau format compilé ; elle n'embarque pas le lecteur legacy.
L'outil ne modifie jamais SQLite et ne réalise pas d'upsert.

## 3. Validation

### 3.1 Comportement normal

- Une compilation effectue la validation métier du contrat avant de publier sa sortie.
- La décompilation contrôle et valide le fichier compilé avant de publier les fichiers extraits.
- Les erreurs sont explicites, localisées si possible par carte, champ, élément et ligne source.
- Aucun contenu invalide n'est silencieusement supprimé ou remplacé par une valeur de repli.

### 3.2 Option « validation only »

Cette option valide une source YAML ou un `.bdeck`, sans compilation ni décompilation.

- Elle ne produit ni binaire, ni YAML enrichi, ni dossier d'images.
- Elle ne modifie pas la source et n'attribue pas d'UID persistants.
- L'absence d'UID dans un YAML reste valide, puisque leur génération appartient à la compilation.
- Pour le YAML, elle applique les mêmes normalisations logiques et règles que la validation préalable
  à une compilation, notamment la détection des collisions d'identifiants sans distinction de casse.
- Pour un compilé, elle vérifie également la présence des UID et la forme canonique des identifiants.
- Elle renvoie un succès uniquement si la validation est complète et réussie.

### 3.3 Option « skip validation »

Cette option concerne exclusivement la compilation et désactive la validation métier préalable.
Elle est incompatible avec « validation only » et n'est pas disponible pour contourner les contrôles
de décompilation.

Elle ne désactive jamais :

- le parsing et les vérifications de types nécessaires à l'encodage ;
- les protections contre l'exécution ou les expansions YAML excessives ;
- les restrictions sur les chemins, y compris les liens permettant de sortir des dossiers autorisés ;
- les limites de tailles, quantités et décodages du contrat ;
- la lecture effective et sûre des images ;
- la cohérence technique requise pour encoder le fichier, les UID et les identifiants canoniques.

Elle ne désactive pas la génération des UID manquants ni la normalisation des identifiants locaux en majuscules.
Dans l'implémentation, seules la présence d'une question composée visible et la présence d'une réponse
explicite ou générable peuvent être omises. Toutes les autres règles restent obligatoires, notamment les
références, les sections, les valeurs attendues, les libellés, les langues et les limites.

Un avertissement doit signaler que la validation métier a été ignorée. La production d'un fichier dans ce mode
ne garantit pas qu'il sera accepté par l'application. Celle-ci valide toujours les fichiers à l'import.

**Point de sécurité :** aucune option de l'outil ne rend l'application permissive envers un fichier non conforme.

## 4. Compilation et UID

- Un UID de deck ou de carte fourni dans le YAML est conservé.
- Un UID manquant reçoit un GUID lors de la compilation.
- Les identifiants locaux d'éléments et d'options sont normalisés en majuscules ASCII.
- Les références pseudo-Markdown et les réponses attendues référencées sont normalisées de manière cohérente.
- Les textes, noms de champs et chemins d'images ne sont pas mis en majuscules.
- Les images référencées sont embarquées dans le `.bdeck`.

Une option permet de produire un YAML enrichi des UID générés dans un fichier distinct.
Ce YAML utilise les mêmes UID que le binaire produit par cette compilation.
La source n'est jamais réécrite implicitement.

Compiler plusieurs fois une source dépourvue d'UID produit de nouvelles identités. Réutiliser le YAML enrichi
ou décompilé permet de conserver les identités pour les imports suivants.

## 5. Décompilation et aller-retour

La décompilation restitue :

- les UID du deck et des cartes ;
- les textes, éléments, options et réponses attendues ;
- l'ordre des cartes, éléments et options ;
- les identifiants locaux canoniques ;
- les images extraites à l'identique et les références YAML correspondantes.

Une recompilation conserve ces données et les octets des images. L'identité binaire des fichiers `.bdeck`
successifs n'est pas une exigence ; l'équivalence du contenu l'est.
Les commentaires YAML, le choix des guillemets, les espaces et la casse d'origine des identifiants
n'ont pas à être restaurés.

Les noms d'images extraites sont stables et sans collision. Leur extraction ne peut pas sortir du dossier choisi.

## 6. Écriture des sorties

- Aucun fichier existant n'est écrasé sans option explicite.
- L'outil ne supprime pas le contenu préexistant d'un dossier de sortie.
- En cas d'erreur, il ne publie pas de résultat partiel et préserve les fichiers existants.
- Le YAML enrichi, le binaire et les images d'une opération réussie doivent être cohérents.
- Les images ne sont pas recompressées.
- Aucun téléchargement distant ou service tiers n'est utilisé.

Les modalités d'écriture temporaire et de publication des sorties sont à choisir lors de l'implémentation.
<!-- TODO(edge-case): garantir la préservation des sorties existantes en cas d'échec lors de la publication de plusieurs fichiers. -->

## 7. Critères d'acceptation

1. Une compilation normale valide avant de produire un `.bdeck` autonome.
2. Une validation seule de YAML ou de `.bdeck` ne crée ni ne modifie aucun fichier.
3. La validation d'une source accepte les UID absents sans les inscrire dans la source.
4. « skip validation » est refusé avec « validation only » et hors compilation.
5. Les contrôles de sécurité et les plafonds restent actifs avec « skip validation ».
6. Un fichier produit sans validation métier est néanmoins soumis à la validation intégrale de l'application.
7. Le YAML enrichi et le compilé d'une même opération contiennent les mêmes UID.
8. La décompilation et la recompilation préservent les contenus et les images sans perte.
9. Les collisions d'identifiants ne sont pas masquées par la conversion en majuscules.
10. Une erreur indique sa cause et ne laisse pas une sortie partielle présentée comme réussie.

Ces critères sont des exigences futures, pas des tests déjà exécutés.
