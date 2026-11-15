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

- 15/11/2026 : première interface Windows (branche `enzo/interface-windows`) : menu des catégories par pôle, recherche, accueil, formulaire depuis `Calculator.fields` (groupes repliables, `isVisible`), résultats depuis `CalcResult` (résultats clés, vérifications, tableaux, justification, remarques, références, limites).

## Repères techniques Windows
- Vues écrites en C# sans XAML (`HomeView.cs`, `CalculatorView.cs`, `Ui.cs`) ; seul `MainWindow.xaml` porte le menu.
- Lancer après le build : `windows/CalculLibre.Windows/bin/Release/net8.0-windows10.0.19041.0/win-x64/CalculLibre.exe`.
- Dans ce projet, écrire `global::Windows.…` pour les types WinRT (l'espace de noms `CalculLibre.Windows` masque `Windows`).
- Les nombres se valident à la sortie du champ ou avec Entrée (NumberBox), pas à chaque touche.

## Décisions
- Un portage web (TypeScript) commencé le 14/11 a été abandonné et supprimé, jamais poussé : le cœur C# de Thomas le rend inutile.
- Techno Windows figée : WinUI 3 sur le cœur C# (`core/`). Aucun calcul dans l'interface.

## À faire / idées
- Dessins faits le 15/11/2026 (`Sk.cs`, `PsychroDraw.cs`, `FigureDraw.cs`). Pour vérifier un dessin : lancer l'exe avec `--snapshot <dossier>` et regarder les PNG.
- Interface Windows, reste à faire : schéma `solarSchema`, note de calcul PDF, section Schémas P&ID, projets, profil, mini IA de l'accueil (voir `windows/README.md`).
- Idée à discuter avec Thomas : une version Android réutilisant le même cœur C# (par ex. .NET MAUI). Non prévue par le CLAUDE.md actuel.
