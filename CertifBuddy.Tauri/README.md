# Certif Buddy — portage Tauri

Ce dossier contient le socle expérimental du portage de Certif Buddy v1 vers
Tauri, Rust et React. Le parcours expérimental permet de copier une base SQLite
v1 au schéma 28 dans les données locales propres à Tauri, de sélectionner un
paquet et de réviser ses cartes classiques et composées v2. Les résultats sont enregistrés
dans la copie, indépendamment de la base d'origine. Le chemin absolu de la base
source doit être saisi manuellement.

Installer Node.js et les [prérequis Tauri](https://v2.tauri.app/start/prerequisites/),
puis lancer :

```text
npm ci
npm run tauri dev
```

Le portage vise Windows, macOS et Linux. La gestion complète des réglages et des
paquets, ainsi que l'overlay ne sont pas encore portés. Le rendu et les interactions des cartes v2
restent partiels et la compatibilité globale avec la v1 n'est pas encore
garantie. Les plateformes macOS et Linux restent à valider. Conservez une
sauvegarde indépendante de vos données.
