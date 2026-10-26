# Maquettes beta — proposition de direction visuelle

**État :** direction visuelle validée explicitement par le porteur le 21/10/2026 avant intégration des styles finaux.
**Périmètre :** Accueil, Paquets & questions, Statistiques et Avatar.

## Direction proposée

- Interface de bureau claire et contemporaine : fond gris bleuté très léger, surfaces blanches, titres bleu nuit et
  accent indigo.
- Typographie système sans empattement ; hiérarchie nette entre titre, libellé, aide et valeur.
- Navigation latérale persistante avec icône et libellé, l’espace actif indiqué par un fond, un accent de bord et un
  état accessible.
- Cartes sobres, rayons modérés, espacements réguliers et boutons d’action explicites.
- Le pixel art reste réservé à l’avatar et à ses prévisualisations ; les autres pages gardent une présentation
  typographique moderne.
- Les états ne reposent jamais sur la couleur seule : libellés, icônes, bordures et annonces accessibles les
  accompagnent.

### Palette candidate et contraste

Les rapports ci-dessous sont calculés selon la formule WCAG relative luminance, avec le fond indiqué. Ils dépassent les
seuils demandés, mais devront être revalidés sur les composants et leurs états réels.

| Usage                         | Avant-plan | Fond      | Contraste |
|-------------------------------|------------|-----------|----------:|
| Texte principal               | `#17243A`  | `#FFFFFF` |    15,6:1 |
| Texte secondaire              | `#526078`  | `#FFFFFF` |     6,4:1 |
| Action principale             | `#FFFFFF`  | `#3858D6` |     5,9:1 |
| Erreur                        | `#B42318`  | `#FFFFFF` |     6,6:1 |
| Focus / accent graphique      | `#3858D6`  | `#FFFFFF` |     5,9:1 |
| Bordure des cartes            | `#64748B`  | `#FFFFFF` |     4,8:1 |
| Libellé sur fond clair d’état | `#17243A`  | `#F5F7FB` |    14,5:1 |

Le focus clavier est matérialisé par un contour indigo épais avec décalage. Les erreurs affichent une icône, un libellé
explicite et un message proche du champ. Les actions désactivées restent identifiables par leur libellé et leur état
clavier, sans dépendre d’une nuance de couleur.

## Maquette 1 — Accueil

```text
┌─────────────────┬────────────────────────────────────────────────────────┐
│                 │ Bonjour                                  [avatar pixel] │
│                 │ Reprenez votre apprentissage où vous l'avez laissé.   │
│ ▸ Accueil       │                                                        │
│   Paquets &     │ ┌─ Révisions ────────────────────────────────────────┐ │
│   questions     │ │ ● En pause     Paquet : Sécurité cloud             │ │
│   Statistiques  │ │ 3 questions toutes les 10 minutes                   │ │
│   Avatar        │ │ [Démarrer les révisions]                            │ │
│                 │ └────────────────────────────────────────────────────┘ │
│                 │ ┌─ Votre prochaine série ───────────────────────────┐ │
│                 │ │ X Questions par série [ 3 ]   Y Minutes [ 10 ]    │ │
│                 │ │ L'attente commence à la fin de la série. [Enregistrer]│
│                 │ └────────────────────────────────────────────────────┘ │
└─────────────────┴────────────────────────────────────────────────────────┘
```

- Chaque réglage X/Y possède son libellé, sa valeur persistée et une erreur localisée au niveau du champ.
- Exemple d’erreur : icône d’avertissement + « Entrez un nombre entier supérieur ou égal à 1. » ; le dernier réglage
  valide reste affiché.
- Le statut est exprimé par texte (« En pause » / « Révisions actives ») et icône ; l’action bascule vers «
  Interrompre » quand elle est valide.
- État sans paquet : carte d’accueil conservée, message « Aucun paquet sélectionné » et action vers Paquets & questions.

## Maquette 2 — Paquets & questions

```text
┌─────────────────┬────────────────────────────────────────────────────────┐
│ ▸ Paquets &     │ Paquets & questions               [Importer] [+ Créer] │
│   questions     │                                                        │
│                 │                                                        │
│                 │ ┌ Paquets locaux ───────┐ ┌ Cartes de Sécurité cloud ┐│
│                 │ │ Sécurité cloud  24    │ │ Question             …   ││
│                 │ │ Réseau          12    │ │ Question             …   ││
│                 │ │ [Renommer] [Supprimer]│ │ [Modifier] [Supprimer]  ││
│                 │ └───────────────────────┘ └─────────────────────────┘│
└─────────────────┴────────────────────────────────────────────────────────┘
```

- État vide des paquets : message « Aucun paquet pour le moment », explication courte et actions « Importer un
  paquet » / « Créer un paquet ».
- État vide des cartes : nom du paquet conservé, texte « Aucune question pour le moment » et action « Créer une carte ».
- Le formulaire de carte regroupe Question et Réponse, puis Explication, Langue et Tags facultatifs ; les erreurs sont
  affichées sous le champ concerné.
- Une suppression ouvre une confirmation nommant l’objet et explicitant les conséquences. Pour une carte : « Cette
  action supprimera aussi son historique de révision. » Pour un paquet, elle précise que ses cartes et leur historique
  seront supprimés. Actions distinctes « Annuler » et « Supprimer ».
- Les erreurs d’import ou d’enregistrement apparaissent dans un bandeau avec icône, message compréhensible et
  possibilité de réessayer quand elle existe.

## Maquette 3 — Statistiques

```text
┌─────────────────┬────────────────────────────────────────────────────────┐
│ Navigation      │ Statistiques                                            │
│                 │ Paquet [Tous les paquets ▾]  Du [date] au [date]       │
│ ▸ Statistiques  │ [Appliquer les filtres]                                 │
│                 │                                                        │
│                 │ ┌ Résumé ─────────────┐ ┌ Questions présentées ───────┐ │
│                 │ │ Indicateurs alpha   │ │ nombre par période         │ │
│                 │ └─────────────────────┘ └─────────────────────────────┘ │
│                 │ ┌ Autoévaluations — vos appréciations                  │
│                 │ │ À revoir | Difficile | Correct | Facile              │
│                 │ │ nombre par catégorie                                │
│                 │ └─────────────────────────────────────────────────────┘ │
└─────────────────┴────────────────────────────────────────────────────────┘
```

- Filtres visibles au-dessus des graphiques : paquet, date de début, date de fin ; plage par défaut de 30 jours.
- Les titres et axes précisent les unités ; les catégories d’autoévaluation gardent leur libellé et ne sont pas
  distinguées par la seule couleur.
- Sans paquet, événement ou donnée sur la période : filtres et titres restent affichés, le graphique est remplacé par un
  état vide explicite, sans valeur inventée.
- Une période incohérente ou une erreur de lecture affiche un message explicite sans présenter de résultat comme valide.

## Maquette 4 — Avatar

```text
┌─────────────────┬────────────────────────────────────────────────────────┐
│ ▸ Avatar        │ Avatar                                                  │
│                 │ Choisissez l'apparence de votre compagnon               │
│                 │                                                        │
│                 │ ┌─────────────┐ ┌─────────────┐ ┌─────────────┐        │
│                 │ │ aperçu pixel│ │ aperçu pixel│ │ aperçu pixel│        │
│                 │ │ Preset 1    │ │ Preset 2    │ │ Preset 3    │        │
│                 │ │ [Sélectionner]│[Sélectionner]│[Sélectionner]│         │
│                 │ └─────────────┘ └─────────────┘ └─────────────┘        │
│                 │                         [Enregistrer la sélection]     │
└─────────────────┴────────────────────────────────────────────────────────┘
```

- La sélection est visible par une bordure, une coche et le libellé « Sélectionné ».
- Aucun réglage libre de vêtements, couleurs ou accessoires n’est proposé.
- Si une prévisualisation est indisponible, son emplacement conserve sa taille avec un message explicite ; les autres
  options restent lisibles.
- État vide / indisponibilité : « Aucun avatar n’est disponible pour le moment » et action « Réessayer », sans aperçu
  pixel inventé.

## Adaptation clavier et français / anglais

- Ordre de tabulation de haut en bas puis de gauche à droite ; navigation, filtres, champs, actions et dialogues sont
  tous focalisables.
- Les libellés de focus, sélection, erreur, désactivation et sélection active sont distincts du seul code couleur.
- Les contrôles et cartes peuvent grandir en hauteur ; les textes français et anglais longs sont renvoyés à la ligne,
  sans troncature des messages d’erreur ni recouvrement des actions.
- Exemples de libellés longs à vérifier : « Nombre de questions par série » / “Number of questions per session” et «
  Cette action supprimera aussi son historique de révision. » / “This will also delete its review history.”

## Validation du porteur

Le porteur a validé explicitement cette direction visuelle et l’organisation des quatre espaces le 21/10/2026. Aucune
correction n’a été demandée. Les valeurs de contraste ont été recalculées selon la luminance relative WCAG ; la
vérification finale des composants rendus reste à faire sur Windows.

## Ressources WPF partagées

La palette, la typographie, les cartes, les variantes de boutons, les champs, les cases à cocher, les éléments
sélectionnés, les états de focus, d’erreur et de désactivation sont centralisés
dans [SharedStyles.xaml](../CertifBuddy.Desktop/Styles/SharedStyles.xaml), fusionné au niveau de l’application dans
`App.xaml`. Les contrôles présents dans la fenêtre principale et l’aperçu d’import l’utilisent déjà ; les quatre espaces
peuvent référencer ces mêmes clés sans redéfinir leurs couleurs ou états.

La navigation et les pages beta ne sont pas ajoutées par ces deux US ; les styles `NavigationButtonStyle` et
`ActiveNavigationButtonStyle` sont disponibles pour leur intégration ultérieure. La comparaison visuelle sur les quatre
pages réelles et le contrôle du focus clavier restent à effectuer lorsque ces pages seront livrées.
