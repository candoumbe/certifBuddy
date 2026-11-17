# Spécification 16 : création et édition des cartes composées

> **US 16 :** créer et modifier les cartes locales avec leurs nouveaux contrôles.
> **Statut :** cadrage validé ; points ouverts explicités en section 8. À implémenter.
> **Date :** 17/11/2026.

## 1. Objectif et périmètre

**En tant qu'utilisateur**, je veux créer et modifier une carte directement dans l'application,
y compris ses consignes, son pseudo-Markdown, ses images et ses contrôles, afin de ne pas devoir
décompiler et réimporter un deck pour chaque correction.

Le contenu suit [le contrat des cartes](12-format-decks-et-cartes.md) : `instructions`, `question`,
`answer`, images, `checkbox`, `radio` (dont `layout: inline`) et `select`.
Cette US remplace, une fois implémentée, la restriction de la spécification 12 §13 réservant l'édition
des cartes v2 au YAML externe. Elle ne modifie pas le format des decks ni leurs règles d'import/export.

« Simple » et « avancée » sont des qualifications déduites du contenu, pas de nouveaux types de carte
à sérialiser. Une carte sans élément est simple ; une carte avec au moins un élément est avancée.
L'éditeur approprié est choisi à l'ouverture. Une nouvelle carte s'ouvre en mode simple.

## 2. Fenêtre et aperçu

La fenêtre comporte deux parties :

- **À gauche :** l'éditeur simple ou avancé, avec possibilité de basculer entre les deux.
- **À droite :** l'aperçu, un bouton **Actualiser** et une bascule **Question / Réponse**,
  positionnée sur **Réponse** par défaut.

L'aperçu utilise le même composant et les mêmes règles que les cartes affichées dans la bibliothèque
et en révision, y compris les consignes, références, images, contrôles et corrections.
Le mode réponse correspond à l'état révélé : la question et ses contrôles corrigés restent visibles
avec la réponse explicite ou générée. Le mode question ne révèle aucune correction.

Le bouton Actualiser prend en compte le brouillon courant ; il n'y a pas d'actualisation automatique
à chaque frappe. La bascule change l'état question/réponse du dernier aperçu validé, sans appliquer
implicitement des changements de texte non actualisés. Signaler quand l'aperçu n'est plus à jour.
À l'ouverture d'une carte existante valide, afficher son aperçu sans exiger une première action manuelle.

Un brouillon invalide produit un diagnostic visible, avec champ ou ligne YAML quand possible.
Ne pas présenter un ancien aperçu comme celui du brouillon invalide. Conserver intégralement la saisie
pour permettre sa correction.

L'aperçu ne crée aucune sollicitation et ne modifie ni progression, ni planification, ni historique.
Ses choix de réponse sont temporaires et ne sont pas sauvegardés comme contenu ou comme état de révision.
Enregistrer valide toujours le brouillon courant, même si Actualiser n'a pas été utilisé.

### 2.1 Validation pendant la saisie

Après une courte pause de saisie, valider automatiquement le brouillon avec les parseur et validateur
partagés : syntaxe YAML en mode avancé, puis règles de contenu dans les deux modes.
Cette validation n'actualise pas l'aperçu. Afficher les erreurs et avertissements près de l'éditeur,
avec champ et ligne/colonne quand disponibles et accès à l'emplacement concerné.

Enregistrer est désactivé tant que la validation du brouillon courant est en attente ou qu'une erreur
bloquante subsiste ; les avertissements seuls ne bloquent pas. Ne jamais appliquer le résultat d'une
validation à une saisie plus récente. Revalider le brouillon courant avant toute sauvegarde.
La saisie reste disponible en cas d'erreur, sans correction destructive automatique.

### 2.2 Notice intégrée

Un bouton **Notice du format** reste accessible dans les deux modes. Il ouvre une aide consultable
sans quitter l'éditeur ni perdre le brouillon, disponible hors ligne et localisée FR/EN.
L'ouverture de la notice ne sauvegarde, ne convertit et n'actualise pas le brouillon.

La notice explique le sous-ensemble de pseudo-Markdown réellement supporté, ses échappements,
les champs obligatoires et facultatifs, le YAML de carte sans identités critiques, les références,
les images et leur import, les contrôles et `expected`, `layout`, les réponses générées et les
conversions entre modes. Fournir des exemples courts copiables et signaler les constructions non
supportées. Le contenu doit rester cohérent avec la spécification 12 et la version livrée.

## 3. Éditeur simple

Trois champs indépendants acceptent le pseudo-Markdown textuel :

- `instructions`, facultatif ;
- `question` ;
- `answer`.

Le mode simple ne contient aucun élément et n'accepte aucune référence active `{{id}}`.
Le texte littéral ressemblant à une référence reste possible via les règles d'échappement existantes.
La consigne ne remplace pas une question et une réponse obligatoires après composition.

Sur une carte existante simple, enregistrer ne modifie que ces trois champs.
Les UID, tags et autres métadonnées non éditées sont conservés, sans réinitialisation implicite.
La conversion volontaire avancé → simple décrite en section 5 est la seule exception concernant
la suppression des éléments et de leurs ressources devenues inutiles.

## 4. Éditeur avancé

L'éditeur avancé est un seul bloc YAML, pas un formulaire par élément. Il représente une carte,
pas un document de deck complet.

Les UID du deck et de la carte, les identifiants de base de données et les données de révision sont
cachés et conservés par l'application ; ils ne sont ni éditables ni régénérés lors d'une modification.
Une tentative de les injecter dans le YAML doit être refusée explicitement.
Les identifiants d'éléments et d'options restent visibles et modifiables : ils sont nécessaires aux
références et à `expected`. Leur cohérence est validée avant sauvegarde.

Les contenus composés suivent exactement les mêmes règles que les cartes importées : sections,
consignes, éléments non référencés, réponse explicite ou générée, contrôles sans `expected` et
disposition des radios. Aucun schéma de carte parallèle n'est introduit pour l'éditeur.
Les tags sont conservés hors éditeur et ne sont pas modifiables dans le bloc YAML pour cette US.
La langue reste celle du deck, pas un champ de carte.

### 4.1 Images et ressources du brouillon

Une barre d'actions permet d'importer et de gérer les images PNG/JPEG sans transformer le bloc YAML
en formulaire. Les images existantes de la carte sont disponibles dès l'ouverture.

- L'import attribue une ressource locale au brouillon et fournit sa référence relative utilisable dans
  `asset`. Le fichier sélectionné ne devient pas un chemin absolu dans le contenu sauvegardé.
- Le YAML déclare l'élément `image`, son identifiant, sa section et son éventuel texte alternatif.
- Les noms de ressources ne doivent pas entrer en collision ni remplacer silencieusement une image.
- Une ressource référencée absente ou supprimée rend le brouillon invalide, avec diagnostic explicite.
- Appliquer les validations d'image, limites et protections du format existant. Aucun accès réseau ni
  lecture arbitraire de fichier via un `asset` saisi n'est autorisé.
- Les imports et suppressions sont provisoires jusqu'à Enregistrer. Annuler préserve les images stockées
  et ne modifie jamais les fichiers sources importés.

Les octets d'une image conservée sont préservés, sans recompression implicite.
L'import d'une ressource reste possible si le YAML est invalide, mais ne tente pas d'y insérer
automatiquement un élément tant qu'il est illisible.

## 5. Bascule des modes

### 5.1 Simple → avancé

Construire le YAML à partir du brouillon courant, sans perte de consigne, question ou réponse, et sans
changer les identités ou métadonnées cachées. Le passage ne sauvegarde rien.
Il est permis de rester dans l'éditeur avancé sans avoir encore ajouté d'élément ; à la prochaine
ouverture, la qualification sera de nouveau déduite du contenu enregistré.

### 5.2 Avancé → simple

Si le brouillon est illisible, demander de corriger les erreurs avant conversion ; ne pas convertir
silencieusement la dernière version valide à la place du texte saisi.

Lorsque des éléments sont présents, afficher une confirmation explicite : passer en mode simple
supprimera les images et transformera les contrôles en texte non interactif.
Annuler la confirmation laisse le brouillon et le mode inchangés.

Après confirmation :

- remplacer chaque contrôle référencé par son texte à l'emplacement de sa référence dans la question :
  pour `radio` et `select`, intitulé éventuel puis libellés de toutes les options séparés par des virgules ;
  pour `checkbox`, libellé de la case ;
- ajouter les contrôles non référencés après le texte de la question, dans leur ordre d'affichage ;
- conserver la réponse explicite existante sans y ajouter de correction automatique ; si la réponse
  était générée, la matérialiser avant suppression des contrôles : libellés des bonnes options pour
  `radio` et `select`, libellé suivi de l'état attendu pour chaque `checkbox` (par exemple « Activé : décoché »
  pour `expected: false`), séparés par des virgules, dans l'ordre d'affichage des contrôles ;
- un contrôle sans `expected` n'entraîne aucune correction inventée : conserver la réponse explicite ;
- échapper minimalement les textes insérés selon la spécification 12 pour préserver les libellés littéraux ;
- supprimer tous les éléments ; pour les références d'images, conserver la règle de transformation
  en texte littéral, sans prétendre préserver le contenu visuel de l'image ;
- ne pas doubler l'échappement des références déjà littérales ni modifier le contenu du code inline ;
- préserver le reste de la mise en forme, sans échapper à nouveau la totalité du champ ;
- détacher les images supprimées du brouillon, sans suppression persistante avant Enregistrer.

Une réponse générée est donc conservée sous forme de texte au lieu de devenir vide. La conversion
ne garantit toutefois pas une carte valide dans tous les cas : expliquer les champs à compléter
et bloquer Enregistrer tant que la carte est invalide.

## 6. Sauvegarde, annulation et identité

- Toute modification reste un brouillon jusqu'à Enregistrer ; Annuler ne modifie aucune donnée persistée.
- À la fermeture avec un brouillon modifié, proposer **Enregistrer / Abandonner / Annuler**.
  Une sauvegarde échouée ou invalide ne ferme pas la fenêtre et ne perd pas le brouillon.
- Si la carte a été modifiée ailleurs depuis l'ouverture, refuser l'écrasement silencieux, conserver
  le brouillon et signaler explicitement le conflit.
- Valider via les mécanismes partagés du format, pas via une validation simplifiée propre à l'éditeur.
- Sauvegarder carte et ressources de manière transactionnelle. En cas d'erreur, conserver la saisie,
  signaler l'échec et préserver l'ancienne carte complète.
- Une modification conserve les UID, la progression, le niveau de révision et l'historique existants.
  Elle ne crée ni nouvelle carte ni événement de révision.
- Une création reçoit une nouvelle identité selon les règles existantes, sans réutiliser celle d'une
  carte retirée.
- Les modifications locales sont conservées dans le stockage de l'application et exportables en `.bdeck`.
  L'éditeur ne réécrit pas le fichier d'import d'origine.
- Un réimport ultérieur des mêmes UID reste soumis aux règles de remplacement et de confirmation existantes.
- Localiser les libellés et diagnostics FR/EN selon les mécanismes existants ; assurer navigation clavier,
  noms accessibles et accès à l'éditeur comme à l'aperçu.

## 7. Critères d'acceptation

1. Une création s'ouvre en simple ; une carte existante avec éléments s'ouvre en avancé.
   Aucun champ de type simple/avancée n'est ajouté au deck.
2. Les trois champs simples acceptent le pseudo-Markdown et conservent les métadonnées non éditées.
3. Le YAML avancé permet de modifier images et trois types de contrôles, dont les radios inline,
   sans exposer ou modifier les identités critiques.
4. L'aperçu s'ouvre en réponse et suit le rendu partagé. Actualiser applique le brouillon ;
   la bascule question/réponse ne sauvegarde rien et n'actualise pas implicitement la saisie.
5. Une erreur de YAML, référence, contrôle ou image est explicite et ne détruit ni saisie ni données.
   La sauvegarde valide le texte actuel indépendamment du dernier aperçu.
6. Simple → avancé préserve le texte et les identités. Avancé → simple exige une confirmation avant
   suppression des éléments ; son annulation ne change rien.
7. Après conversion en simple, les contrôles deviennent du texte, y compris les contrôles non référencés ;
   la mise en forme restante, les références déjà échappées et le code inline ne sont pas altérés.
8. Une réponse générée devient du texte avec les bonnes options séparées par des virgules et l'état
   explicite des cases. Une réponse explicite est préservée, sans correction inventée en l'absence de `expected`.
9. Importer une image puis annuler ne modifie pas la carte ; une sauvegarde réussie permet de retrouver
   les images au rendu et après export/réimport. Les octets des images inchangées sont identiques.
10. Modifier puis sauvegarder conserve UID, tags non édités, progression et historique ;
    ni l'aperçu ni la sauvegarde ne créent de révision.
11. Une erreur de sauvegarde ne laisse aucune modification partielle de carte ou de ressources.
12. Les anciennes cartes locales texte/QCM sont normalisées vers le modèle composé pour l'édition,
    sans perte de texte, d'explication, d'images ou de choix corrects, et sans changer identité ou progression.
    Cette préparation du brouillon ne persiste rien avant Enregistrer.
13. Fermer avec modifications propose les trois actions prévues ; un conflit de modification ne remplace
    pas silencieusement la carte et conserve la saisie.
14. Un import d'image pendant une erreur YAML conserve la ressource sans modifier automatiquement le YAML illisible.

## 8. Points restant à préciser

- **Composant d'édition :** AvalonEdit (WPF, licence MIT) est recommandé pour le bloc YAML, à valider
  avant intégration. Il fournit le socle d'édition, pas la validation métier des cartes ; coloration YAML
  et affichage des diagnostics doivent être intégrés. Une alternative commerciale est Actipro SyntaxEditor.
  Sources : [AvalonEdit](https://github.com/icsharpcode/AvalonEdit),
  [Actipro SyntaxEditor](https://www.actiprosoftware.com/products/controls/wpf/syntaxeditor).
- `TODO(edge-case): préciser la gestion des images importées non utilisées et la suppression d'une ressource encore référencée.`
- `TODO(edge-case): préciser la présentation des diagnostics et de l'aperçu initial pour une nouvelle carte encore vide.`
