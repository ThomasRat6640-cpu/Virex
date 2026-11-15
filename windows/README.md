# CalculLibre pour Windows (WinUI 3)

Interface Windows de CalculLibre. **Aucun calcul ici** : tout vient du cœur commun `../core` (C# .NET 8),
le même que celui de l'app Mac. Un calcul faux se corrige dans `core/`, puis les deux apps en profitent.

## Compiler (Windows 10/11, SDK .NET 8)
```powershell
dotnet build windows/CalculLibre.Windows/CalculLibre.Windows.csproj -c Release -r win-x64
dotnet test core.tests        # le cœur doit rester identique à la référence (128 tests)
```

## Déjà fait
- Menu des catégories par pôle, recherche, accueil, liste des calculateurs d'une catégorie (`MainWindow`, `HomeView.cs`).
- Formulaire d'un calculateur à partir de `Calculator.fields` (nombre, choix, case, texte, groupes repliables, `isVisible`)
  et résultats `CalcResult` en texte et tableaux : résultats clés, vérifications, étapes, tableaux, notes (`CalculatorView.cs`).
- Dessins : diagramme de l'air humide (`PsychroDraw.cs`) et schémas `FigureSpec` (`FigureDraw.cs`), avec les mêmes
  primitives que le Mac (`Sk.cs`). Seul le type `solarSchema` (moteur P&ID) n'est pas encore dessiné.

## Contrôler les dessins
```powershell
windows\CalculLibre.Windows\bin\Release\net8.0-windows10.0.19041.0\win-x64\CalculLibre.exe --snapshot C:\Temp\dessins
```
Enregistre en PNG les diagrammes et schémas de chaque calculateur (valeurs par défaut) et un journal `snapshot.txt`.

## Ce qu'il reste à faire (Claude d'Enzo)
- Accueil : mini IA ; projets ; profil — comme l'app Mac.
- Symboles P&ID (`SymbolKind.primitives`) et schéma `solarSchema`, note de calcul PDF.
- Section Schémas P&ID : `PidGen.SchemaGenerator.generer`, `PidCalc.SchemaCalc.compute`, `DXFExport.data`.
