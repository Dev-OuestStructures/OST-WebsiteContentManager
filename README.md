# JASP

**JSON Administrator for Sites & Publishing** (anciennement « OST Website Content Manager » ; le dépôt,
les projets et les espaces de noms gardent le nom WebsiteContentManager).

Application de bureau (Windows, .NET 10, Avalonia) qui remplace l'écran
« Gestion du site Web » d'OST-Gestion pour le **nouveau site**
(provisoirement https://poc.ouest-structures.com/).

- Les **affaires** (exécutions, conceptions, sociétés, contenu web saisi dans
  OST-Gestion) sont lues dans la base de gestion, **en lecture seule**.
- Le **contenu du site** (titre, textes, images, partenaires, catégories,
  localisation, visibilité) est enregistré **sur le site**, par son API de
  contenu (`/api/v1`, voir le dépôt OSTWebSite, `src/content-api/`).

## Ce que fait l'application

Mode d'emploi illustré pour les administrateurs (JASP et espace admin du site) : [docs/guide/index.html](docs/guide/index.html), à ouvrir dans un navigateur.

| Besoin | Écran |
| --- | --- |
| Retrouver une affaire ou un projet | Liste de gauche : recherche instantanée (numéro, nom, ville, titre, année), filtres courants au-dessus de la liste (Tout, En ligne, À améliorer) ; le bouton « Filtrer et trier » donne les autres (Masqués, Pas sur le site, Sans affaire, Modifiés), les compteurs et le tri (ordre du site, numéro, nom, année, présentation) |
| Ajouter un projet au site | Bouton « Nouveau » (Ctrl+N) : chercher l'affaire à publier parmi celles qui ne sont pas sur le site (fiche préremplie), ou « Créer un projet sans affaire » (fiche vide, en tête de liste jusqu'à sa publication) |
| Choisir les projets à la une de l'accueil | Rubrique « Accueil » : ajouter un projet en ligne, le retirer, glisser pour changer l'ordre (ou Alt+↑ / Alt+↓), modifier le titre et la photo avec un aperçu, afficher ou masquer le diaporama. En ligne après « Enregistrer sur le site » (Ctrl+S) |
| Choisir l'ordre des projets sur le site | Tri « Ordre du site » : glisser une ligne, Alt+↑ / Alt+↓, ou clic droit (premier, dernier, position précise). Les déplacements s'annulent un par un (Ctrl+Z) et ne sont en ligne qu'après « Enregistrer l'ordre » |
| Juger la qualité d'une fiche | Point de couleur dans la liste (libellé au survol) ; dans la fiche, « Présentation … » ouvre la liste de ce qui manque, recalculée à chaque saisie (même règle qu'OST-Gestion) |
| Publier / modifier une fiche | Fiche de droite : image principale et visibilité en tête, puis cinq onglets (Textes, Images, Partenaires, Catégories, Lieu). La barre du bas, toujours visible, compte et nomme ce qui a changé ; **Ctrl+S** publie |
| Voir la fiche dans le navigateur | « Voir sur le site » ; pour un projet masqué, « Aperçu » montre la fiche telle qu'elle sera une fois publiée (compte administrateur du site demandé) |
| Images | Glisser-déposer n'importe où sur la fiche, Parcourir…, photos du dossier de l'affaire sur le NAS, images déjà en ligne ; ★ = image principale (vignette et en-tête recadrés automatiquement) ; ordre par glisser-déposer ou flèches |
| Compléter à la main | Onglet « Partenaires » : ajouter un nom absent de l'affaire ; onglet « Lieu » : coller des coordonnées |
| Relier les 349 projets repris de l'ancien site | Onglet « Rapprochement » : propositions automatiques (sûres pré-cochées), recherche d'une autre affaire, validation en lot |
| Voir les changements faits sur le site | Automatique : ce qui change dans l'administration du site ou sur un autre poste apparaît sans actualiser (globe au point vert en bas du menu, « Site web · en direct » au survol). Le bouton Actualiser (F5) relit aussi la base de gestion |
| Changer la clé API du site | Roue dentée en bas du menu : la clé collée est essayée sur le site, puis gardée chiffrée sur ce poste |
| Travailler en clair ou en sombre | Lune / soleil en bas du menu ; choix propre à chaque poste, gardé dans `%LOCALAPPDATA%\OuestStructures\JASP\affichage.json` |

Les modifications non publiées restent en mémoire (crayon dans la liste,
barre « Enregistrer l'ordre ») et une confirmation est demandée avant de quitter.

## Architecture

Clean Architecture : les dépendances pointent vers le domaine.

```
Desktop (Avalonia, MVVM) ──► Application (cas d'utilisation) ──► Domain (règles)
        │                          ▲
        └──► Infrastructure ───────┘  (implémente les interfaces d'Application)
```

| Projet | Contenu | Dépend de |
| --- | --- | --- |
| `WebsiteContentManager.Domain` | Affaire, partenaires, projet du site, note de présentation, rapprochement (`ProjectMatcher`) | rien |
| `WebsiteContentManager.Application` | Chargement du catalogue, brouillons, publication (`ProjectPublisher`, `CarouselPublisher`), rapprochement ; interfaces `IAffaireReader`, `IWebsiteGateway`, `IHomeCarouselGateway`, `IWebsiteEvents`, `IPhotoLibrary`, `IImageProcessor`, `IImageReader` | Domain |
| `WebsiteContentManager.Infrastructure` | MySQL en lecture seule (`MySqlAffaireReader`, toutes les requêtes dans `AffaireSql.cs`), client de l'API du site, NAS, SkiaSharp | Application |
| `WebsiteContentManager.Desktop` | Vues Avalonia, vues-modèles (CommunityToolkit.Mvvm), composition (`CompositionRoot.cs`) | Infrastructure |
| `tests/*` | xUnit, un projet de tests par couche | la couche testée |

Points clés :

- **Lecture seule garantie par le serveur** : chaque connexion exécute
  `SET SESSION TRANSACTION READ ONLY` ; le code ne contient que des `SELECT`.
- **Schéma de la base en un seul fichier** : `Infrastructure/Database/AffaireSql.cs`.
- **Ordre du site** : `Domain/Website/ProjectOrder.cs` garde l'ordre enregistré et
  l'ordre en préparation. L'application envoie les deux (`PUT /api/v1/projets/ordre`) ;
  si quelqu'un a changé l'ordre entre-temps, le site refuse (409) au lieu d'écraser.
  Nécessite un site à jour : sinon l'application l'indique à l'enregistrement.
- **Synchronisation** : `WebsiteWatcher` écoute le flux SSE du site (`GET /api/v1/evenements`,
  client `WebsiteEventClient`) et se reconnecte seul, en espaçant ses essais jusqu'à une minute.
  Le site annonce la version de chaque contenu (projets, diaporama de l'accueil) ; l'application
  ne relit que celui dont la version diffère, jamais la base. Nécessite un site à jour : sinon, F5 comme avant.
- **Aucune saisie écrasée** : une fiche en cours dont le projet change sur le site demande
  quelle version garder avant de pouvoir être enregistrée ; les déplacements en préparation sont
  rejoués sur le nouvel ordre (`ProjectOrder.RebasedOn`) ; les rapprochements cochés restent.
- **Diaporama de l'accueil** : `Application/Home`, `CarouselViewModel`, API `/api/v1/accueil`.
  La photo d'une diapositive est une copie : modifier ensuite la fiche du projet ne change pas
  l'accueil. L'application envoie la version de départ ; si le diaporama a changé entre-temps, le
  site refuse (409). Nécessite un site à jour : sinon la rubrique l'indique, le reste fonctionne.
- **Glisser-déposer** : `Desktop/Behaviors/DragReorder`, commun à la liste, au diaporama et aux
  photos ; la vue-modèle décide par `IReorderHost`, et déplace par `ObservableCollectionExtensions`.
- **Grandes vues-modèles** (fiche, diaporama, liste, fenêtre principale) : une classe répartie en
  fichiers partiels, un par sujet (`ProjectEditorViewModel.Images.cs`, `.Publishing.cs`…) ; le
  premier fichier en donne le plan.
- **Une seule règle à un seul endroit** : formats de photo acceptés (`Application/Editing/ImageFormats`),
  recherche instantanée (`Domain/Matching/SearchQuery`), étapes de publication (`PublishProgress`).
- **Couleurs** : toutes dans `Desktop/Styles/Palette.axaml`, en clair et en sombre, avec les
  teintes de l'administration du site. Les vues utilisent `DynamicResource` ; un état métier
  (qualité, en ligne…) devient une classe de style par `Behaviors/StateClass`.
- **Logo** : `Desktop/Assets/logo.svg` (et `logo-small.svg` pour 24 pixels et moins) sont les originaux de
  `logo.png` et `logo.ico`. Ses bleus sont ceux de l'application, choisis pour rester lisibles sur fond clair comme sur
  les tuiles sombres de Géode.
- **Nom, signification, rôle (titre de la fenêtre) et version** affichés : `Desktop/Services/AppIdentity.cs`.
- **Rien à moitié** : si l'enregistrement échoue, les images déjà envoyées
  sont retirées du site.

## Performances (par rapport à OST-Gestion)

| OST-Gestion | Ici |
| --- | --- |
| Chargement paresseux du contenu web, une requête par affaire | 4 requêtes en parallèle, assemblage en mémoire |
| Comptage des images en téléchargeant un manifeste FTP par projet | Une seule requête à l'API du site |
| Coloration des lignes cellule par cellule, avec pauses | Liaisons de données, tableau virtualisé |
| Filtre sur Entrée, en parcourant les lignes de la grille | Recherche instantanée sur une clé normalisée précalculée |
| Images envoyées telles quelles | Images allégées (2000 px), décodage réduit des grosses photos, 3 envois en parallèle |
| Aperçus chargés dans le fil de l'interface | Aperçus redressés (EXIF), chargés en arrière-plan, mis en cache |

## Configuration

`src/WebsiteContentManager.Desktop/appsettings.json` contient les valeurs non
secrètes. Les secrets vont dans **`appsettings.Local.json`** (ignoré par Git),
à créer à côté à partir de `appsettings.Local.example.json` :

```json
{
  "Database": { "ConnectionString": "server=…;port=3307;database=hypergestion;user=…;pwd=…;" },
  "Website": { "ApiToken": "même valeur que CONTENT_API_TOKEN sur le site" }
}
```

La clé API peut aussi être changée **dans l'application** (Réglages, roue dentée en bas du menu).
Elle passe alors avant les fichiers et les variables d'environnement. Elle est gardée dans
`%LOCALAPPDATA%\OuestStructures\JASP\cle-api.dat`, chiffrée par Windows pour
l'utilisateur du poste (`ApiKeyStore`) ; « Revenir à la clé fournie avec l'application » l'efface.
Les réglages des anciens emplacements (dossier « Ouest Structures ») sont repris au premier démarrage (`UserFolder`).

Variables d'environnement possibles à la place : `OSTWCM_Database__ConnectionString`,
`OSTWCM_Website__ApiToken`, `OSTWCM_Photos__AffairesRoot` (par défaut
`NAS_AffairesRoot`, sinon `X:\`).

Côté site : définir `CONTENT_API_TOKEN` (32 caractères minimum ; sans valeur,
l'API est désactivée).

## Compiler et lancer

Prérequis : SDK .NET 10, Visual Studio 2022 17.14+ / 2026 ou Rider.

```powershell
dotnet build OST.WebsiteContentManager.slnx
dotnet test OST.WebsiteContentManager.slnx
dotnet run --project src/WebsiteContentManager.Desktop
```

Publication autonome, avec le programme d'installation :

```powershell
dotnet publish src/WebsiteContentManager.Desktop -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

Dans `bin/Release/net10.0/win-x64/publish` :

- **`Installer.msi`** : installe l'application pour tous les utilisateurs du poste
  (`C:\Program Files\Ouest Structures\JASP`, droits d'administrateur demandés), avec
  un raccourci dans le menu Démarrer et un sur le bureau ; une fenêtre annonce la fin de
  l'installation. Un nouveau MSI remplace la version installée : le numéro de version
  (année.mois.minute du mois) augmente à chaque publication. Installation silencieuse :
  `msiexec /i Installer.msi /qn`.
- **`Installer.exe`** : le même MSI dans un programme, qui le lance. Au choix : l'un remplace l'autre.
  Installation silencieuse : `Installer.exe --silencieux`. Le code de retour est celui de Windows Installer.
- les fichiers de l'application, toujours utilisables par simple copie du dossier.

**`appsettings.Local.json` est inclus dans `Installer.msi` et `Installer.exe`** comme dans le dossier : il contient le mot de passe de
la base et la clé API. Ne les diffuser qu'en interne.

Le MSI est décrit dans `installer/` (WiX Toolset 5, téléchargé par NuGet : rien à installer) :
`Package.wxs` pour le contenu, `Windows.wxs` pour les fenêtres, dont `banner.bmp` et `dialog.bmp` sont les images.
`installer/Setup` est le programme `Installer.exe` (.NET Framework 4.8, fourni avec Windows).
`-p:BuildInstaller=false` publie sans le construire.

## Règles reprises d'OST-Gestion

- **Présentation** (`Domain/Catalog/Presentability.cs`) : Nulle sans titre,
  Mauvaise sans image, Moyenne sans texte ou sans partenaire, Bonne avec
  1 image, Excellente au-delà.
- **Chantier en cours** : facturation < 90 %.
- **Mission par défaut** : « EXE » (exécution), « APD/PRO » (conception),
  « APD/PRO + EXE » si l'affaire est liée. Note : OST-Gestion contient deux
  règles contradictoires (formulaire et export XML) ; celle du formulaire est
  reprise.
- **Partenaires** : principaux (architectes, maîtres d'ouvrage, gros œuvre)
  et « autres intervenants » retrouvés par nom ou ancien nom ; seules les
  sociétés avec `Web_Afficher` sont proposées. Les activités sans liste sur
  le site sont rangées avec les entreprises.
- **Dossier photos** : `{racine}\Executions|Conceptions\{année}…\{numéro}…\photo…`.

Non repris : le « niveau de valorisation » (remplacé par l'ordre du site,
modifiable dans la liste) ; l'écriture de la durée, de la surface et du coût dans la base.
