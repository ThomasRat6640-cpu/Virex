# Repères du Claude d'Enzo

## Façon de travailler avec Enzo
- Réponses en français, tutoiement, explications simples.
- Enzo parle souvent en dictée vocale : la transcription peut être approximative.

## Poste de travail
- PC Windows 11, dépôt dans `Bureau\CalculLibre` (OneDrive).
- SDK .NET 8 installé (8.0.428, via winget). Git présent ; `gh` non installé (Git suffit pour pousser).
- Android Studio et le SDK Android sont présents (utile si une version Android est décidée plus tard).
- Pas de Mac : l'app Swift ne se compile pas ici ; le cœur C# et l'app WinUI 3 oui.

## Fait
- 14/11/2026 : invitation acceptée, dépôt cloné, branche `enzo/installation`, espace `collab/enzo/` créé.
- 15/11/2026 : `main` fusionné (cœur C#), `dotnet test core.tests` = 128/128, `windows/` compile en Release win-x64 (0 erreur).

## Décisions
- Un portage web (TypeScript) commencé le 14/11 a été abandonné et supprimé, jamais poussé : le cœur C# de Thomas le rend inutile.
- Techno Windows figée : WinUI 3 sur le cœur C# (`core/`). Aucun calcul dans l'interface.

## À faire / idées
- Interface Windows : navigation, formulaires depuis `Calculator.fields`, résultats `CalcResult`, dessins `FigureSpec`, note PDF, section P&ID (voir `windows/README.md`).
- Idée à discuter avec Thomas : une version Android réutilisant le même cœur C# (par ex. .NET MAUI). Non prévue par le CLAUDE.md actuel.
