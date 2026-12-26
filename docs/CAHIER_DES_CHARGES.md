# Faucon Convert pour Windows : cahier des charges

24 décembre 2026 · LeFaucon

## Présentation et périmètre

Faucon Convert pour Windows convertit des vidéos MOV en MP4 et dans d’autres formats, et extrait le son d’une vidéo. Tout se passe sur l’ordinateur : aucune vidéo n’est envoyée sur Internet, aucun compte n’est demandé.

**Éditeur :** LeFaucon, Alexandre Nyankoye Haomou, Guinée. **Nom :** « Faucon Convert » est provisoire et doit rester modifiable à un seul endroit du projet.

Cette version a les mêmes écrans et les mêmes fonctions que la version macOS. Son code est séparé : chaque logiciel utilise les outils de son propre système.

**Dans la version 1.0 :**

- Convertir une ou plusieurs vidéos, ou un dossier entier
- Compresser, découper et fusionner des vidéos
- Extraire le son, ou retirer le son d’une vidéo
- Historique, réglages et page À propos
- Interface en français, prête à être traduite en anglais

**Hors de la version 1.0 :** montage avancé, sous-titres, téléchargement de vidéos depuis Internet et mise à jour automatique.

## Prérequis

Un PC sous Windows suffit pour développer, tester et créer l’installateur. Visual Studio n’est pas obligatoire.

### Pour développer

| Outil | Rôle | Installation dans PowerShell |
| --- | --- | --- |
| PC 64 bits, Windows 10 22H2 ou Windows 11 | Compiler et tester | Vérifier avec `winver` |
| [SDK .NET 10](https://dotnet.microsoft.com/download) | Compiler le logiciel | `winget install Microsoft.DotNet.SDK.10` |
| [Claude Code](https://code.claude.com/docs/en/setup) | Écrire le code | `irm https://claude.ai/install.ps1 \| iex` |
| Git pour Windows | Historique du code, recommandé pour Claude Code | `winget install Git.Git` |
| [Inno Setup 7](https://jrsoftware.org/isdl.php) | Créer l’installateur `.exe` | `winget install --id JRSoftware.InnoSetup.7 -e -s winget` |

Claude Code demande un forfait payant (Pro, Max, Ultra, Team ou Enterprise) ou un compte Console. Prévoir environ 10 Go libres (estimation) pour les outils et les vidéos de test.

### Pour utiliser le logiciel

| Élément | Minimum |
| --- | --- |
| Système | Windows 10 22H2 ou Windows 11, 64 bits |
| Mémoire | 4 Go, 8 Go conseillés pour la 4K |
| Disque | 500 Mo pour le logiciel, plus la place des vidéos créées |
| Carte graphique | Aucune obligation ; Intel, NVIDIA et AMD récentes accélèrent la conversion |
| Autre logiciel | Aucun : .NET et FFmpeg sont inclus |

## Technologies

Le logiciel est une application Windows en C# et WPF, avec FFmpeg inclus comme moteur de conversion. WPF fonctionne sur Windows 10 et 11, et Claude Code peut tout compiler avec la commande `dotnet`.

| Besoin | Technologie |
| --- | --- |
| Langage | C# 14 |
| Plateforme | .NET 10, version à support long [jusqu’en novembre 2028](https://dotnet.microsoft.com/platform/support/policy) |
| Interface | WPF, avec des styles maison inspirés de Windows 11 |
| Organisation | MVVM avec CommunityToolkit.Mvvm |
| Conversion | FFmpeg et ffprobe, inclus dans l’application |
| Encodage H.264 et H.265 | NVENC, Quick Sync, AMF ou Media Foundation, selon l’ordinateur |
| Lecture et aperçu | `MediaElement`, avec aperçu créé par FFmpeg si Windows ne sait pas lire le fichier |
| Forme d’onde du son | FFmpeg vers PCM, puis dessin WPF |
| Historique et réglages | Fichiers JSON dans `%LocalAppData%\FauconConvert` |
| Notifications de fin | Notifications Windows |
| Tests | xUnit, et FlaUI pour l’interface |
| Installation | Inno Setup 7 |

### Licence de FFmpeg

Il faut la variante `win64-lgpl` de [BtbN FFmpeg-Builds](https://github.com/BtbN/FFmpeg-Builds), branche de la dernière version stable. Elle ne contient ni libx264 ni libx265, qui sont sous licence GPL. Les variantes `gpl` et `nonfree` sont interdites.

- Noter la version exacte et l’empreinte SHA-256 du fichier téléchargé, et les vérifier à chaque compilation
- Garder une copie du fichier : les anciennes versions finissent par disparaître du site
- Créditer FFmpeg dans la page À propos et sur la page de téléchargement
- Mettre à disposition le code source correspondant et la ligne de configuration

Source : [page juridique de FFmpeg](https://ffmpeg.org/legal.html). Les formats comme H.264 peuvent être couverts par des brevets dans certains pays. À vérifier avec un juriste avant une vente.

## Fonctions détaillées et formats

Le fichier d’origine n’est jamais modifié ni supprimé : chaque outil crée un nouveau fichier.

**Formats acceptés en entrée :** MOV, MP4, M4V, MKV, AVI, WebM, FLV, WMV, 3GP, MPG, TS.

### Formats créés

| Format | Vidéo | Son | Usage |
| --- | --- | --- | --- |
| MP4 (par défaut) | H.264 ou H.265 | AAC | Lu partout |
| MOV | H.264 ou H.265 | AAC | Logiciels Apple |
| MKV | Copie, H.264 ou H.265 | Copie ou AAC | Archivage |
| WebM | VP9 | Opus | Sites web |
| AVI | MPEG-4 | MP3 | Anciens lecteurs |
| GIF | Palette de 256 couleurs | Aucun | Courte animation, 30 s maximum |
| MP3 | Aucune | 128, 192 ou 320 kb/s | Lu partout |
| M4A, AAC | Aucune | 128 ou 256 kb/s | Téléphones, appareils Apple |
| WAV | Aucune | PCM 16 ou 24 bits | Montage |
| FLAC | Aucune | Sans perte | Archivage du son |
| OGG | Aucune | Vorbis | Format libre |

### Convertir

- Ajouter des vidéos par glisser-déposer, par le bouton, ou par « Ouvrir avec » dans l’Explorateur
- Un dossier déposé est parcouru, sous-dossiers compris ; les fichiers non vidéo sont ignorés
- Chaque ligne montre miniature, nom, durée, résolution, taille, format de sortie et état
- États : En attente, En cours (avec pourcentage), En pause, Terminé, Échec, Annulé
- Le format choisi à droite s’applique aux vidéos sélectionnées, ou à toutes si rien n’est sélectionné
- Réglages : résolution (original, 4K, 1080p, 720p, 480p), codec, qualité, son
- L’image n’est jamais agrandie au-delà de sa taille d’origine
- L’option « Extraire aussi le son en MP3 » crée les deux fichiers
- La progression s’affiche aussi sur l’icône de la barre des tâches

**Conversion directe.** Quand le format de sortie accepte les codecs d’origine, le logiciel copie la vidéo sans la recompresser. Il le fait seulement si résolution, codec et qualité sont restés sur « original ». Si seul le son est incompatible, il convertit uniquement le son.

### Compresser

- Trois niveaux : Légère, Équilibrée, Forte
- Ou une taille maximale à atteindre, en Mo
- Taille finale estimée affichée avant de lancer
- Si la taille demandée donnerait une image trop dégradée, le logiciel prévient et propose une résolution plus basse

### Découper

- Aperçu vidéo, frise d’images et deux poignées pour le début et la fin
- Saisie possible des temps au format `hh:mm:ss`
- Coupe rapide sans perte (proche de l’image clé) ou coupe précise (avec recompression)

### Fusionner

- Au moins deux vidéos, ordre modifiable à la souris
- Même codec, taille et cadence : assemblage direct, sans perte
- Sinon : recompression à la taille de la première vidéo, avec bandes noires si besoin

### Extraire le son

- Aperçu, forme d’onde et choix de la partie à garder
- Équilibrage du volume et fondu au début et à la fin, facultatifs
- S’il y a plusieurs pistes sonores, l’utilisateur choisit la piste
- Une vidéo sans son affiche « Cette vidéo n’a pas de son »

### Retirer le son

- Crée une copie muette, sans recompresser l’image

### Historique

- Date, fichier, opération, format, taille avant et après, état
- Actions : afficher dans l’Explorateur, refaire, retirer de la liste, tout effacer
- Effacer l’historique ne supprime aucun fichier

### Règles de gestion

| N° | Règle |
| --- | --- |
| RG1 | Dossier de sortie par défaut : `Vidéos\Convertis` ; `Musique\Extraits` pour le son |
| RG2 | Si le nom existe déjà, ajouter `  (2) `, `  (3) `… ; ne jamais écraser |
| RG3 | Écrire dans un fichier temporaire, puis le renommer une fois terminé |
| RG4 | En cas d’annulation ou d’échec, supprimer le fichier temporaire |
| RG5 | Vérifier l’espace disque avant de lancer ; bloquer s’il manque de la place |
| RG6 | Conversions en même temps : 1 par défaut, 2 si l’ordinateur a au moins 8 cœurs ; réglable de 1 à 4 |
| RG7 | L’échec d’une vidéo n’arrête pas les autres |
| RG8 | Empêcher la mise en veille pendant une conversion |
| RG9 | Demander confirmation avant de quitter si une conversion est en cours |
| RG10 | Garder la rotation, la date de création et les couleurs de la vidéo d’origine |
| RG11 | Aucune connexion réseau, aucune collecte de données |
| RG12 | Sur une clé USB en FAT32, prévenir si le fichier dépassera 4 Go |

### Messages d’erreur

| Cas | Message affiché |
| --- | --- |
| Fichier abîmé | Ce fichier est illisible ou incomplet. |
| Format inconnu | Ce format n’est pas pris en charge. |
| Disque plein | Il manque {taille} sur le disque. Libérez de la place ou changez de dossier. |
| Dossier interdit | Impossible d’écrire dans ce dossier. Choisissez-en un autre. |
| Fichier ouvert ailleurs | Ce fichier est utilisé par un autre logiciel. Fermez-le, puis réessayez. |
| Échec de conversion | La conversion a échoué. Réessayez avec un autre codec. |

Un bouton « Détails » affiche le journal technique et permet de le copier.

## Écrans et charte graphique

Le logiciel garde l’organisation du design A : menu à gauche, travail au centre, réglages à droite. Le cadre, les boutons et le menu suivent le style de Windows 11.

### Différences avec la version macOS

| Élément | macOS | Windows |
| --- | --- | --- |
| Boutons de fenêtre | Trois ronds à gauche | Réduire, agrandir et fermer à droite |
| Barre de titre | Intégrée au menu | Icône et nom du logiciel en haut |
| Menu choisi | Fond bleu | Fond gris bleuté et trait bleu à gauche |
| Réglages | Dans la liste du menu | En bas du menu |
| Options des réglages | Cases à cocher | Interrupteurs |
| Dossier des vidéos | Films › Convertis | Vidéos › Convertis |

### Charte graphique

| Élément | Valeur |
| --- | --- |
| Bleu principal (boutons, sélection) | `#1F5FD6` |
| Bleu clair (encadrés) | `#E6EEFC` |
| Texte | `#1B1F27` |
| Texte secondaire | `#5C6473`, `#505867` dans le menu |
| Fond de la fenêtre et du menu | `#F0F3F8` |
| Élément de menu choisi | `#DFE6F1` |
| Fond du centre | `#FFFFFF` |
| Fond des réglages | `#F9FAFC` |
| Bordures | `#E1E6ED`, `#C9D0DB` pour les champs, `#7F8898` sous les champs |
| Succès | `#1B7340` |
| Erreur | `#B3261E` |
| Police | Segoe UI Variable sous Windows 11, Segoe UI sous Windows 10 |
| Tailles | Titre 20, sous-titre 15, texte 14, détail 13, étiquette 12 |
| Arrondis | Cartes 8, boutons et champs 5 |
| Icônes | Dessins SVG du projet, identiques sous Windows 10 et 11 |
| Fenêtre | 1280 × 800 au départ, 1040 × 680 minimum |

### Règles d’interface

- Bouton principal bleu en bas à droite, avec l’action et le format : « Convertir en MP4 »
- Mode clair dans la version 1.0 ; couleurs centralisées pour ajouter le mode sombre plus tard
- Utilisable au clavier et avec le Narrateur ; lisible avec le contraste élevé de Windows
- Net à 100 %, 125 %, 150 % et 200 % de mise à l’échelle
- Raccourcis : Ctrl+O ajouter, Ctrl+Entrée lancer, Échap arrêter, Suppr retirer de la liste, Ctrl+, réglages
- Échap demande une confirmation avant d’arrêter une conversion

### Page À propos

- Logo officiel LeFaucon (tête de faucon pèlerin), repris à l’identique depuis `docs/design/lefaucon-logo.svg` ; ne jamais le remplacer par l’icône de l’application
- « LeFaucon · Studio d’applications · Guinée »
- Fondateur : Alexandre Nyankoye Haomou
- Suggestions d’amélioration : alexandrehaomou999@gmail.com
- Version du logiciel, crédit FFmpeg, texte de la licence LGPL et lien vers les sources

### Maquettes

Les dix écrans sont à reproduire fidèlement. Les noms de fichiers et les paysages sont des exemples. Le nom de chaque écran est écrit sous son image.

![Accueil, sans vidéo](design/01-Accueil.png)

**Écran 1 : Accueil, sans vidéo**

![Convertir](design/02-Convertir.png)

**Écran 2 : Convertir**

![Compresser](design/03-Compresser.png)

**Écran 3 : Compresser**

![Découper](design/04-Decouper.png)

**Écran 4 : Découper**

![Fusionner](design/05-Fusionner.png)

**Écran 5 : Fusionner**

![Extraire le son](design/06-ExtraireSon.png)

**Écran 6 : Extraire le son**

![Retirer le son](design/07-RetirerSon.png)

**Écran 7 : Retirer le son**

![Historique](design/08-Historique.png)

**Écran 8 : Historique**

![Réglages](design/09-Reglages.png)

**Écran 9 : Réglages**

![À propos](design/10-APropos.png)

**Écran 10 : À propos**

## Architecture et moteur de conversion

L’interface ne parle jamais directement à FFmpeg : elle ajoute des tâches à une file, et le moteur les exécute dans des processus séparés. Si FFmpeg plante, le logiciel reste ouvert.

![Architecture](design/architecture.png)

### Organisation du code

```
FauconConvertWindows/
├── CLAUDE.md
├── FauconConvert.sln
├── src/
│   ├── FauconConvert.App/         # interface WPF
│   │   ├── Views/                 # un écran par fichier
│   │   ├── ViewModels/
│   │   ├── Styles/                # couleurs, boutons, champs
│   │   └── Assets/                # icône, logo, textes (.resx)
│   └── FauconConvert.Core/        # sans interface, testable seul
│       ├── Models/                # MediaFile, ConversionJob, OutputPreset
│       ├── Engine/                # FFmpegRunner, FFprobeService, CommandBuilder
│       │                          # EncoderDetector
│       ├── Queue/                 # JobQueue
│       └── Storage/               # HistoryStore, AppSettings, OutputNamer
├── tests/                         # unitaires, intégration, interface
├── vendor/ffmpeg/                 # ffmpeg.exe et ffprobe.exe
├── scripts/                       # get-ffmpeg.ps1, build.ps1
├── installer/                     # FauconConvert.iss
└── docs/                          # cahier des charges, maquettes
```

### Données principales

| Modèle | Champs |
| --- | --- |
| `MediaFile` | chemin, nom, taille, durée, largeur, hauteur, cadence, codec vidéo, pistes son, HDR, rotation |
| `ConversionJob` | identifiant, fichiers source, opération, réglages, état, progression, temps restant, fichier créé, erreur |
| `OutputPreset` | format, codec vidéo, codec son, résolution, qualité, débit son |
| `HistoryEntry` | date, opération, source, sortie, taille avant, taille après, durée, état |

### Choix de l’encodeur vidéo

Au premier lancement, `EncoderDetector` fait un très court essai avec chaque encodeur, dans cet ordre, et garde le premier qui réussit. L’essai recommence si la carte graphique change.

| Ordre | H.264 | H.265 | Matériel |
| --- | --- | --- | --- |
| 1 | `h264_nvenc` | `hevc_nvenc` | Carte NVIDIA |
| 2 | `h264_qsv` | `hevc_qsv` | Processeur Intel |
| 3 | `h264_amf` | `hevc_amf` | Carte ou processeur AMD |
| 4 | `h264_mf` | `hevc_mf` | Encodeur de Windows |
| 5 | `libopenh264` | Aucun | Sans accélération |

Si aucun encodeur H.265 ne fonctionne, l’option est grisée avec l’explication « Non disponible sur cet ordinateur ».

### Commandes FFmpeg de référence

Les arguments sont passés un par un avec `ProcessStartInfo.ArgumentList`, jamais dans une ligne de commande : un nom de fichier avec espaces, accents ou lettres russes doit fonctionner.

| Opération | Arguments |
| --- | --- |
| Conversion directe vers MP4 | `-map 0:v:0 -map 0:a? -c copy -movflags +faststart` ; ajouter `-tag:v hvc1` pour du H.265 |
| MP4 H.264 | `-c:v {encodeur} -b:v {débit} -pix_fmt nv12 -c:a aac -b:a 256k -movflags +faststart` |
| MP4 H.265 | `-c:v {encodeur} -b:v {débit} -pix_fmt nv12 -tag:v hvc1 -c:a aac -b:a 256k -movflags +faststart` |
| WebM | `-c:v libvpx-vp9 -crf 32 -b:v 0 -row-mt 1 -c:a libopus -b:a 128k` |
| AVI | `-c:v mpeg4 -q:v 4 -c:a libmp3lame -b:a 192k` |
| GIF | `-vf fps=12,scale=480:-1:flags=lanczos,split[a][b];[a]palettegen[p];[b][p]paletteuse` |
| Son en MP3 | `-vn -c:a libmp3lame -b:a 320k` |
| Son en WAV, FLAC, OGG | `-vn -c:a pcm_s16le`, `-vn -c:a flac`, `-vn -c:a libvorbis -q:a 6` |
| Retirer le son | `-map 0:v:0 -c copy -an` |
| Coupe rapide | `-ss {début} -to {fin} -i {fichier} -c copy` |
| Équilibrer le volume | `-af loudnorm=I=-16:TP=-1.5:LRA=11 -ar 48000` |

Ces commandes sont un point de départ : les tests automatiques doivent les valider avec la version de FFmpeg incluse. `libopenh264` demande `-pix_fmt yuv420p`.

### Points techniques à respecter

- **Processus :** `UseShellExecute = false`, `CreateNoWindow = true`, sorties lues en UTF-8
- **Analyse :** `ffprobe -v error -print_format json -show_format -show_streams`
- **Progression :** lancer avec `-progress pipe:1 -nostats` et comparer `out_time_us` à la durée
- **Taille visée :** débit vidéo = (taille × 8 ÷ durée) − débit du son, avec 3 % de marge
- **Arrêt :** `Process.Kill(entireProcessTree: true)`, puis suppression du fichier temporaire
- **Fermeture ou plantage :** rattacher FFmpeg à un Job Object Windows avec `KILL_ON_JOB_CLOSE`, pour qu’il ne continue jamais seul
- **Pause :** suspendre et reprendre le processus FFmpeg avec les fonctions de Windows
- **Veille :** `SetThreadExecutionState` pendant une conversion
- **Chemins longs :** activer `longPathAware` dans le manifeste et tester au-delà de 260 caractères
- **Écrans haute résolution :** `PerMonitorV2` dans le manifeste
- **Vidéos HDR de l’iPhone :** garder le H.265 10 bits par défaut ; pour du H.264, convertir les couleurs avec `zscale` et `tonemap`
- **Son PCM dans un MOV :** copier l’image et convertir seulement le son en AAC
- **Aperçu :** si `MediaElement` ne lit pas le fichier, créer une petite vidéo H.264 temporaire de l’extrait affiché

## Installation et distribution

L’utilisateur télécharge `FauconConvert-Setup-1.0.exe`, l’ouvre et suit l’assistant en français. Rien d’autre n’est à installer.

### L’installateur

- Installation pour l’utilisateur seul, sans mot de passe administrateur
- Raccourci dans le menu Démarrer, et sur le Bureau si l’utilisateur le veut
- « Ouvrir avec Faucon Convert » dans le menu des fichiers vidéo, sans devenir le lecteur par défaut
- Désinstallation depuis les Paramètres de Windows ; les vidéos créées restent en place
- Une nouvelle version remplace l’ancienne en gardant l’historique et les réglages

### Façons de distribuer

|  | Fichier `.exe` sans signature | Fichier `.exe` signé | Microsoft Store (MSIX) |
| --- | --- | --- | --- |
| Prix | Gratuit | 150 à 300 USD par an | Gratuit |
| Alerte SmartScreen | Forte | Au début, le temps de gagner en réputation | Aucune |
| Usage conseillé | Tests, et proches | Vente sur ton propre site | Publication au grand public |

Source : [options de signature, Microsoft](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options). Le service de signature de Microsoft à environ 10 USD par mois n’est pas ouvert aux particuliers hors des États-Unis et du Canada.

Commencer par le `.exe` sans signature pour les tests, puis viser le Microsoft Store pour la publication.

**Première ouverture sans signature :** dans l’alerte bleue de Windows, cliquer sur « Informations complémentaires », puis sur « Exécuter quand même ».

### Fabriquer l’installateur

1. `scripts\get-ffmpeg.ps1` télécharge la version notée de FFmpeg, vérifie son empreinte et place `ffmpeg.exe` et `ffprobe.exe` dans `vendor\ffmpeg`.
2. `dotnet test` lance les tests.
3. `dotnet publish -c Release -r win-x64 --self-contained true` prépare le logiciel avec .NET inclus.
4. Inno Setup crée l’installateur depuis `installer\FauconConvert.iss`.
5. `scripts\build.ps1` enchaîne ces quatre étapes en une seule commande.
6. Tester l’installateur sur un PC qui n’a ni .NET ni FFmpeg.

Inno Setup est gratuit pour un usage non commercial. Ses auteurs demandent d’[acheter une licence](https://jrsoftware.org/isorder.php) pour un usage commercial.

## Plan de développement, tests et recette

Claude Code avance étape par étape. À la fin de chacune, le logiciel compile, les tests passent et tu peux l’essayer avec `dotnet run`.

| Étape | Contenu | Terminé quand |
| --- | --- | --- |
| 1. Base | Projet WPF, fenêtre, menu, couleurs, icône | La fenêtre s’ouvre comme sur la maquette |
| 2. FFmpeg | Téléchargement vérifié, analyse des vidéos, choix de l’encodeur | Les informations d’un MOV s’affichent |
| 3. MOV vers MP4 | Conversion directe et avec recompression, progression, annulation | Un MOV d’iPhone devient un MP4 lisible |
| 4. File d’attente | Plusieurs vidéos, dossiers, pause, erreurs | Dix vidéos passent, même si une échoue |
| 5. Autres formats | MKV, WebM, AVI, MOV, GIF | Tous les formats vidéo sont testés |
| 6. Son | Extraire et retirer le son, forme d’onde | Les six formats de son sont testés |
| 7. Outils | Compresser, découper, fusionner | Les trois écrans fonctionnent |
| 8. Finition | Historique, réglages, À propos, clavier, Narrateur | Tous les écrans suivent les maquettes |
| 9. Installation | Installateur, « Ouvrir avec », essai sur un autre PC | Le logiciel s’installe sans autre outil |

### Tests

- **Unitaires :** commandes FFmpeg, noms de fichiers, calcul du débit, lecture de la progression
- **Intégration :** petites vidéos créées par FFmpeg (H.264, H.265, ProRes, son PCM, sans son, verticale, abîmée)
- **Interface :** ajouter, choisir un format, convertir, annuler
- **À la main :** vraies vidéos d’iPhone, HDR, fichier de plus de 4 Go, noms avec accents ou en russe, chemin très long, disque presque plein, écran à 100 %, 125 % et 150 %

### Critères d’acceptation de la version 1.0

- [ ] Un MOV H.264 devient un MP4 lu par le lecteur de Windows et par VLC
- [ ] La conversion directe ne recompresse pas l’image
- [ ] Durée du fichier créé identique à l’original, à 0,1 seconde près
- [ ] Son et image restent synchronisés
- [ ] Une annulation ne laisse aucun fichier incomplet
- [ ] Le fichier d’origine reste intact dans tous les cas
- [ ] L’interface reste fluide avec 50 vidéos dans la liste
- [ ] Aucune fenêtre noire de commande n’apparaît pendant une conversion
- [ ] Fermer le logiciel arrête aussi FFmpeg
- [ ] Le logiciel s’installe et fonctionne sur Windows 10 22H2 et Windows 11, sans .NET installé
- [ ] `ffmpeg -version` ne contient ni `--enable-gpl` ni `--enable-nonfree`
- [ ] La page À propos affiche le logo officiel LeFaucon et le crédit FFmpeg

### À décider plus tard

- Nom définitif du logiciel
- Publication dans le Microsoft Store ou sur le Faucon Store
- Logiciel gratuit ou payant
