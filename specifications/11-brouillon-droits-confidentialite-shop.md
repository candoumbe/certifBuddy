# Shop Certif Buddy — droits et confidentialité

**Version de travail :** 0.1 — 02/11/2026  
**Statut :** brouillon de cadrage, non publiable. Les textes et les traitements doivent encore être
approuvés par le responsable produit et relus par une personne compétente en droit France/UE.

Ce document matérialise les choix de cadrage de V3-US-002. Il ne constitue ni des conditions définitives,
ni un avis juridique. Les éléments entre crochets et les points listés dans « À résoudre avant ouverture »
doivent être vérifiés avant toute inscription publique.

## 1. Choix de cadrage approuvés

- Les sauvegardes contenant des données personnelles sont chiffrées et conservées au plus sept jours.
- Une suppression est appliquée aux données actives dès sa confirmation. Un marqueur pseudonymisé de
  suppression peut être conservé uniquement jusqu'à l'expiration de toutes les sauvegardes susceptibles de
  contenir les données supprimées ; cette fenêtre ne dépasse pas sept jours après la suppression.
  Une restauration réapplique les marqueurs avant de remettre le service en ligne.
- La preuve d'acceptation contient uniquement le sujet du compte, le type et la version du texte accepté,
  ainsi que l'horodatage UTC. Elle ne contient ni adresse IP, ni empreinte d'appareil, ni contenu de carte.
- La preuve d'acceptation est supprimée avec les autres données associées au compte.
- L'email du compte reste géré par le fournisseur d'identité ; il n'est pas copié dans le profil public.
- Les données personnelles de révision et les paquets installés restent dans SQLite. Ils ne sont pas
  synchronisés avec le catalogue.

Ces choix ne constituent pas une validation juridique de leur conformité ou de leur durée.

## 2. Conditions de dépôt — texte de travail

### Publication d'un paquet

En publiant un paquet, vous confirmez disposer des droits nécessaires sur son contenu et être autorisé à le
mettre à disposition selon les présentes conditions. Vous conservez vos droits d'auteur.

Vous accordez à Certif Buddy une autorisation non exclusive et gratuite d'héberger votre paquet, de le rendre
visible dans le catalogue et de le distribuer aux personnes qui le téléchargent, uniquement pour faire
fonctionner le Shop et permettre la révision personnelle. Cette autorisation n'emporte aucune cession de
droits d'auteur ni autorisation d'exploitation commerciale.

Les personnes qui téléchargent le paquet peuvent en faire usage pour leur révision personnelle. Les droits
de réutilisation commerciale ne sont pas accordés par défaut. La publication ne garantit ni approbation
éditoriale, ni disponibilité permanente du service.

Vous êtes responsable des droits portant sur les textes, images et autres éléments déposés. Ne publiez pas
de contenu illicite, de données personnelles concernant autrui sans autorisation appropriée, ni de contenu
que vous n'êtes pas autorisé à partager. Les utilisateurs peuvent signaler une publication ; un signalement
peut conduire à son retrait après examen. Les publications sont contrôlées automatiquement, mais ne font pas
l'objet d'une approbation humaine préalable.

Vous pouvez retirer votre publication. Le retrait désactive sa consultation et son téléchargement depuis le
service ; il ne supprime pas les copies déjà téléchargées ou installées sur les appareils d'autres personnes.
La suppression de votre compte entraîne le retrait des publications associées conformément à la notice.

**Version de travail :** `1.0-brouillon` — ne pas présenter à l'acceptation avant approbation finale.  
**Entrée en vigueur :** à fixer après approbation.  
**Éditeur / contact :** `[identité et coordonnées à compléter]`

## 3. Notice de confidentialité — texte de travail

### Qui gère le service ?

Le service est édité par `[identité juridique et coordonnées à compléter]`. Pour toute question ou demande
relative à vos données, contactez `[adresse de contact à compléter]`. La désignation éventuelle d'un délégué
à la protection des données reste à vérifier.

### Quelles données sont concernées ?

- **Compte :** adresse email, vérification et authentification gérées par Keycloak, identifiant technique
  `sub`, pseudonyme et date de création. L'adresse email n'est pas affichée dans le catalogue.
- **Publication :** paquet JSON v1 et son contenu (titre, questions, réponses et éventuelles explications),
  ainsi que description, tags, langue, identifiant de l'auteur et dates/état de publication. Un paquet publié
  est accessible publiquement dans le catalogue et peut être téléchargé sans compte.
- **Likes :** identifiant du compte, publication et date ; le catalogue expose le compteur, pas l'identité
  des personnes qui ont aimé.
- **Signalements et modération :** publication concernée, catégorie, description bornée, état et éléments
  nécessaires à leur traitement. L'accès aux signalements est réservé aux rôles autorisés.
- **Preuve d'acceptation :** sujet du compte, type et version du texte, horodatage UTC. Aucun contenu de carte,
  adresse IP ou empreinte d'appareil n'est inclus dans cette preuve.
- **Données locales :** paquets installés, progression, réponses et statistiques de révision restent dans la
  base SQLite de votre appareil ; elles ne sont pas transmises au Shop.

Les journaux applicatifs ne doivent pas contenir d'adresse email, de contenu de carte, de jeton ou d'URL SAS.
Les informations techniques éventuellement traitées par l'hébergeur, le fournisseur de courrier ou les
composants réseau (notamment les journaux de connexion) restent à vérifier avec les prestataires retenus ;
aucune absence de collecte par ces tiers n'est affirmée ici.

### Pourquoi et sur quelle base ?

Les données de compte servent à authentifier les utilisateurs et à protéger les actions réservées aux comptes.
Les données de publication servent à héberger, présenter, télécharger et modérer les paquets. Les likes et
signalements servent à fournir les fonctions communautaires et de modération. La preuve minimale établit
la version des conditions de dépôt acceptée.

La base juridique applicable à chaque finalité, la nécessité de distinguer l'acceptation des conditions du
consentement au traitement, et les éventuelles obligations légales de conservation doivent être déterminées
et validées avant publication de cette notice. L'acceptation des conditions de dépôt n'est pas présentée ici
comme un consentement général à tous les traitements.

### Qui peut accéder aux données ?

Les visiteurs peuvent consulter et télécharger les publications rendues publiques. Les opérateurs autorisés
administrent le service ; les modérateurs et administrateurs accèdent aux signalements dans le cadre de leurs
fonctions. Keycloak traite les données nécessaires aux comptes et le fournisseur de courrier envoie les
messages de vérification et de récupération. Les fournisseurs d'hébergement, de stockage, de sauvegarde et
de courrier restent à identifier précisément.

La région primaire prévue est West Europe. La résidence effective des sauvegardes et du courrier, les
transferts éventuels hors Espace économique européen et les garanties correspondantes ne sont pas encore
vérifiés. Aucun prestataire ne doit être présenté comme conforme ou localisé dans l'UE avant vérification
documentée.

### Combien de temps les conservons-nous ?

Les données actives d'un compte sont supprimées après confirmation de la suppression du compte, y compris
ses rôles, likes, publications et fichiers distants. La preuve d'acceptation est supprimée avec ces données.
Les sauvegardes chiffrées peuvent contenir des données supprimées pendant sept jours au maximum. En cas de
restauration, les suppressions enregistrées sont réappliquées avant la réouverture du service. Le marqueur
pseudonymisé nécessaire à cette opération est supprimé dès que toutes les sauvegardes concernées ont expiré.

Les copies téléchargées ou installées par d'autres utilisateurs sont indépendantes : leur suppression à
distance n'est pas possible. La durée de conservation des signalements et journaux de modération, hors
éléments supprimés avec le compte, doit être définie avant l'ouverture publique.

### Vos choix et vos droits

Vous pouvez retirer une publication ou demander la suppression de votre compte depuis `[parcours à définir]`.
Selon le cadre applicable et sous réserve de vérification juridique, vous pouvez également exercer vos droits
d'accès, de rectification, d'effacement, de limitation, d'opposition et de portabilité auprès de
`[coordonnées à compléter]`, et introduire une réclamation auprès de l'autorité compétente.

La navigation et le téléchargement du catalogue sont disponibles sans compte. La création d'un compte et
l'acceptation de la version courante des conditions de dépôt sont requises pour publier. Le consentement à
la licence de dépôt est recueilli séparément de la notice de confidentialité.

**Version de travail de la notice :** `1.0-brouillon` — non publiable.  
**Date d'effet :** à fixer après approbation.

## 4. Contrat de preuve et de suppression

### Preuve d'acceptation

Pour chaque acceptation de conditions de dépôt, conserver uniquement :

| Champ | Règle |
|---|---|
| `keycloakSubject` | Sujet stable du compte ; jamais exposé publiquement. |
| `documentType` | Type/versionné du document accepté. |
| `documentVersion` | Version exacte des conditions. |
| `acceptedAt` | Horodatage UTC de l'acceptation. |

Ne pas enregistrer d'adresse IP, d'empreinte d'appareil, de contenu de paquet ou de copie des cartes dans
le reçu. Supprimer le reçu avec les données du compte. Tout changement matériel des conditions nécessite
une nouvelle acceptation avant le dépôt suivant.

### Suppression et restauration

Après confirmation, supprimer des données actives le compte Keycloak et ses données applicatives associées,
notamment les rôles, likes, publications et fichiers distants. Conserver temporairement un marqueur
pseudonymisé strictement nécessaire pour empêcher la restauration d'un compte ou d'une publication supprimés.
Le marqueur ne contient pas de contenu de paquet ni de reçu d'acceptation et expire à la disparition de toutes
les sauvegardes qui pourraient réintroduire les données, au plus tard dans la limite de sept jours définie
ci-dessus. La procédure de restauration doit appliquer ces marqueurs avant la remise en service.

La forme exacte de pseudonymisation, son contrôle d'accès et les preuves opérationnelles de purge doivent
être définis et testés lors des US de persistance, suppression et restauration.

## 5. À résoudre avant ouverture des inscriptions publiques

- Compléter l'identité du responsable, les coordonnées de contact, les versions et dates d'effet.
- Faire relire et approuver les textes complets par le responsable produit et une personne compétente en
  droit France/UE ; confirmer les bases juridiques, les mentions obligatoires et le parcours d'exercice des droits.
- Choisir les prestataires email, hébergement et sauvegarde ; vérifier et documenter leurs régions de traitement,
  la résidence des sauvegardes, les sous-traitants et tout transfert hors EEE.
- Fixer la durée et les règles de conservation des signalements et des journaux de modération.
- Définir où et comment l'utilisateur demande l'effacement, ainsi que l'information affichée lors d'un retrait
  ou d'une suppression de compte.
- Implémenter et tester l'enregistrement minimal, la suppression du reçu avec le compte et la réapplication des
  marqueurs après restauration.

L'inscription publique reste désactivée tant que ces points et l'approbation finale ne sont pas documentés.
