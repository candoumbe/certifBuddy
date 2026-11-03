# Graphe de dépendances — US V3

Version 1.1 — 02/11/2026.

Source de vérité : [registre des 30 US](task-list-online-package-shop.md#registre-et-dépendances-directes).

**Sens des flèches :** `A --> B` signifie que **B dépend de A** pour être terminée et vérifiée.
Chaque nœud représente `V3-US-NNN`. Les flèches reproduisent les dépendances directes du registre,
y compris lorsqu'un prérequis est également accessible par transitivité.
Les groupes correspondent aux features, pas à des sprints imposés.
**Couleurs des nœuds :** une couleur par vague de réalisation. Les US de même couleur peuvent être
traitées en parallèle une fois leurs prérequis satisfaits. La légende figure dans le tableau des vagues ;
les couleurs ne représentent ni la priorité ni l'état d'avancement.

## Graphe complet

```mermaid
flowchart TB
  subgraph F1["1 - Cadrage et socle"]
    U001["001 - Decisions techniques"]
    U002["002 - Droits et confidentialite"]
    U003["003 - API et contrats"]
    U004["004 - Donnees relationnelles"]
    U005["005 - Infrastructure Azure"]
  end
  subgraph F2["2 - Identite"]
    U006["006 - Keycloak / OIDC"]
    U007["007 - Inscription et email"]
    U008["008 - Bootstrap des roles"]
    U009["009 - Connexion WPF"]
    U010["010 - Autorisation API"]
  end
  subgraph F3["3 - Decouverte"]
    U011["011 - Catalogue API"]
    U012["012 - Shop WPF"]
    U013["013 - Telechargement"]
    U014["014 - Installation locale"]
  end
  subgraph F4["4 - Publication"]
    U015["015 - Sessions upload"]
    U016["016 - Validation / publication"]
    U017["017 - Publication WPF"]
  end
  subgraph F5["5 - Communaute et moderation"]
    U018["018 - Likes API"]
    U019["019 - Likes WPF"]
    U020["020 - Retrait auteur"]
    U021["021 - Signalements"]
    U022["022 - Moderation et audit"]
    U023["023 - Gestion des roles"]
    U024["024 - Suppression de compte"]
  end
  subgraph F6["6 - Exploitation"]
    U025["025 - Observabilite / anti-abus"]
    U026["026 - Nettoyage / restauration"]
  end
  subgraph F7["7 - Azure DevOps et recette"]
    U027["027 - Controles / artefacts"]
    U028["028 - Deploiement dev"]
    U029["029 - Prod / ClickOnce"]
    U030["030 - Recette publique"]
  end

  U001 --> U003
  U003 --> U004
  U001 --> U005
  U005 --> U006
  U002 --> U007
  U006 --> U007
  U004 --> U008
  U006 --> U008
  U006 --> U009
  U007 --> U009
  U003 --> U010
  U004 --> U010
  U006 --> U010
  U008 --> U010
  U003 --> U011
  U004 --> U011
  U011 --> U012
  U005 --> U013
  U011 --> U013
  U012 --> U014
  U013 --> U014
  U005 --> U015
  U010 --> U015
  U004 --> U016
  U015 --> U016
  U002 --> U017
  U009 --> U017
  U016 --> U017
  U010 --> U018
  U011 --> U018
  U009 --> U019
  U012 --> U019
  U018 --> U019
  U009 --> U020
  U010 --> U020
  U011 --> U020
  U013 --> U020
  U009 --> U021
  U010 --> U021
  U012 --> U021
  U008 --> U022
  U020 --> U022
  U021 --> U022
  U008 --> U023
  U009 --> U023
  U010 --> U023
  U002 --> U024
  U009 --> U024
  U010 --> U024
  U020 --> U024
  U003 --> U025
  U005 --> U025
  U010 --> U025
  U005 --> U026
  U016 --> U026
  U024 --> U026
  U003 --> U027
  U005 --> U027
  U006 --> U028
  U007 --> U028
  U008 --> U028
  U025 --> U028
  U027 --> U028
  U026 --> U029
  U028 --> U029
  U014 --> U030
  U017 --> U030
  U019 --> U030
  U020 --> U030
  U022 --> U030
  U023 --> U030
  U024 --> U030
  U029 --> U030

  classDef wave0 fill:#fff3cd,stroke:#856404,color:#222
  classDef wave1 fill:#dbeafe,stroke:#1d4ed8,color:#222
  classDef wave2 fill:#dcfce7,stroke:#15803d,color:#222
  classDef wave3 fill:#f3e8ff,stroke:#7e22ce,color:#222
  classDef wave4 fill:#ffedd5,stroke:#c2410c,color:#222
  classDef wave5 fill:#cffafe,stroke:#0e7490,color:#222
  classDef wave6 fill:#fce7f3,stroke:#be185d,color:#222
  classDef wave7 fill:#e0e7ff,stroke:#4338ca,color:#222
  classDef wave8 fill:#e2e8f0,stroke:#475569,color:#222
  classDef wave9 fill:#fecaca,stroke:#b91c1c,color:#222
  class U001,U002 wave0
  class U003,U005 wave1
  class U004,U006,U027 wave2
  class U007,U008,U011 wave3
  class U009,U010,U012,U013 wave4
  class U014,U015,U018,U020,U021,U023,U025 wave5
  class U016,U019,U022,U024,U028 wave6
  class U017,U026 wave7
  class U029 wave8
  class U030 wave9
```

## Ordre de réalisation possible

Ces vagues sont un **ordre topologique**, sans dépendance à l'intérieur d'une même vague.
Elles ne donnent ni charge, ni durée, ni engagement de livraison ; une équipe peut démarrer une US
dès que ses propres prérequis sont satisfaits, sans attendre toute la vague précédente.

| Vague | Couleur des nœuds (fond) | US réalisables en parallèle |
|---|---|---|
| 0 | Jaune `#fff3cd` | 001, 002 |
| 1 | Bleu `#dbeafe` | 003, 005 |
| 2 | Vert `#dcfce7` | 004, 006, 027 |
| 3 | Violet `#f3e8ff` | 007, 008, 011 |
| 4 | Orange `#ffedd5` | 009, 010, 012, 013 |
| 5 | Cyan `#cffafe` | 014, 015, 018, 020, 021, 023, 025 |
| 6 | Rose `#fce7f3` | 016, 019, 022, 024, 028 |
| 7 | Indigo `#e0e7ff` | 017, 026 |
| 8 | Gris `#e2e8f0` | 029 |
| 9 | Rouge `#fecaca` | 030 |

## Points de convergence et blocages

- **001 et 002** : décisions à faire approuver, pas des choix déjà validés. Elles peuvent être traitées en parallèle.
- **010** : socle des actions protégées ; publication, likes et modération ne peuvent être qualifiés sans lui.
- **014** : premier parcours complet anonyme possible avant finalisation de la publication communautaire,
  à l'aide de paquets synthétiques publiés dans l'environnement de test.
- **016 et 024 → 026** : restauration doit vérifier à la fois la cohérence des publications et la non-résurrection
  des comptes supprimés ; la seule sauvegarde de DB ne suffit pas.
- **027 → 028 → 029** : contrôles manuels, dev, puis prod avec approbation. La validation de restauration
  **026** est également un prérequis prod.
- **030** : toutes les branches fonctionnelles et opérationnelles convergent vers la recette publique.

Sans estimations de charge et de capacité, aucun **chemin critique en durée** n'est déclaré.
Le graphe et les vagues donnent uniquement les précédences nécessaires.
