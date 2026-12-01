# Site vitrine Certif Buddy

Site vitrine React (Vite) pensé comme un bureau Windows, isolé de l’application. Il n’utilise que des ressources du
dépôt : les polices Inter et Josefin Sans partagées avec le client desktop et les sprites des compagnons
(`assets/avatars/*`), lus via leur `manifest.json` pour reproduire les mêmes animations que l’application. Le fond
d’écran et les icônes pixel art sont générés en SVG dans le code.

```powershell
npm install
npm run dev
```

Pour générer le site statique dans `dist/` :

```powershell
npm run build
npm run preview
```

## Bureau et fenêtres

La page tient sur un seul écran, sans défilement. `src/desktop/windowManager.jsx` gère les fenêtres : ouverture
depuis une icône ou la barre des tâches, fermeture, réduction, agrandissement (double-clic sur la barre de titre),
déplacement (GSAP Draggable) et premier plan au clic. Échap ferme la fenêtre active et rend le focus au lanceur.
Une URL comme `/#compagnons` ouvre directement la fenêtre correspondante. Sous 760 px, les fenêtres s’ouvrent en
plein écran.

`src/motion.jsx` regroupe les animations GSAP (démarrage du bureau, ouverture depuis le lanceur, réduction vers la
barre des tâches, contenu révélé à l’ouverture, « boops » des éléments `data-boop`). Elles sont désactivées si
l’utilisateur a demandé à réduire les animations.

## Captures d’écran

La fenêtre « Captures » affiche les fichiers de `public/screenshots/` s’ils existent, sinon un cadre vide indiquant
le nom attendu :

| Fichier | Contenu attendu |
|---------|-----------------|
| `accueil.png` | Écran d’accueil de l’application |
| `revision.png` | Le compagnon sur le bureau avec une question affichée |
| `statistiques.png` | Espace Statistiques |
| `bibliotheque.png` | Bibliothèque ou éditeur de cartes |

Format conseillé : PNG en 16:10 (par exemple 1600 × 1000), fenêtre seule, thème clair. L’image est recadrée
depuis le coin supérieur gauche si le ratio diffère. Relancer `npm run build` après l’ajout.

Le lien de téléchargement est défini par `DOWNLOAD_URL` dans `src/main.jsx`.

## Déploiement Azure

`infrastructure/website/main.bicep` déploie une Azure Static Web App publique, sans API, avec le module Azure Verified
Modules. Les valeurs de production (nom, région `westeurope`, offre Free et étiquettes) sont dans
`infrastructure/website/main.bicepparam`. Le groupe de ressources `rg-certifbuddy-website` doit déjà exister.
Le site ClickOnce et son compte de stockage ne sont pas modifiés.

Créer une pipeline Azure DevOps à partir de `azure-pipelines-website.yml` et autoriser la connexion de service
`certifbuddy-azure` sur ce groupe de ressources. Elle doit pouvoir déployer les ressources et lire le jeton de
déploiement Static Web Apps (`Microsoft.Web/staticSites/listSecrets/action`). La construction utilise l'image Windows
par défaut du pool `certifbuddy-mdp` ; le déploiement utilise son image `ubuntu-24.04-g2`, nécessaire à la tâche Static
Web Apps. Ajouter cette image au pool en appliquant `infrastructure/build-agents/main.bicep` avant de lancer la
pipeline. Configurer une approbation sur l'environnement Azure DevOps `certifbuddy-website-production` pour examiner
le résultat `what-if` avant la phase de déploiement.

La pipeline construit le site depuis le dépôt complet, publie l'artefact, affiche le `what-if`, puis déploie
l'infrastructure et l'artefact en production. Elle est déclenchée par les changements pertinents sur `master` ; une
exécution manuelle depuis une autre branche ne déploie pas en production. Le jeton est récupéré à chaque déploiement et
masqué dans la pipeline, sans être stocké dans le dépôt. Adapter les variables et le fichier de paramètres avant usage.
