# Faucon Convert pour Windows

Application Windows (C# 14, .NET 10, WPF) qui convertit des vidéos et extrait leur son, avec FFmpeg inclus. Éditeur : LeFaucon.

La référence complète est `docs/CAHIER_DES_CHARGES.md`. La lire en entier avant de commencer.

## Règles à toujours respecter
- Suivre le « Plan de développement » dans l'ordre, une étape à la fois. À la fin de chaque étape : compiler, lancer les tests, résumer ce qui est fait et expliquer comment l'essayer, puis attendre l'accord avant l'étape suivante.
- Reproduire les écrans de `docs/design/` (01 à 10). Les couleurs et les tailles sont dans le cahier des charges.
- Cible : Windows 10 22H2 et Windows 11, 64 bits.
- Tout doit se compiler avec `dotnet`, sans obliger à installer Visual Studio.
- `FauconConvert.Core` ne dépend pas de WPF, pour rester testable seul.
- FFmpeg : variante `win64-lgpl` uniquement. Jamais de variante `gpl` ou `nonfree`, ni libx264, ni libx265. Vérifier l'empreinte SHA-256.
- Lancer FFmpeg avec `ProcessStartInfo.ArgumentList`, sans fenêtre visible, et rattaché à un Job Object pour qu'il s'arrête avec le logiciel.
- Ne jamais modifier, écraser ou supprimer le fichier d'origine.
- Aucune connexion réseau dans l'application.
- Logo de l'entreprise : `docs/design/lefaucon-logo.svg`, à reprendre tel quel. Ne jamais le remplacer par l'icône de l'application (`docs/design/icone-application.ico`).
- Le nom « Faucon Convert » est provisoire : le définir à un seul endroit.
- Textes de l'interface en français dans les fichiers `.resx`. Code et noms de variables en anglais.
- Répondre en français, avec des mots simples.

## Avant la première étape
Vérifier la version de Windows, le SDK .NET 10, Git et Inno Setup. S'il manque quelque chose, donner la commande `winget` à lancer. Inno Setup ne sert qu'à l'étape 9.

## Commandes
- `dotnet build` : compiler
- `dotnet test` : lancer les tests
- `dotnet run --project src/FauconConvert.App` : essayer le logiciel
- `scripts\get-ffmpeg.ps1` : récupérer FFmpeg (à créer à l'étape 2)
- `scripts\build.ps1` : créer l'installateur (à créer à l'étape 9)
