# CalculLibre pour Windows (WinUI 3)

Interface Windows de CalculLibre. **Aucun calcul ici** : tout vient du cœur commun `../core` (C# .NET 8),
le même que celui de l'app Mac. Un calcul faux se corrige dans `core/`, puis les deux apps en profitent.

## Compiler (Windows 10/11, SDK .NET 8)
```powershell
dotnet build windows/CalculLibre.Windows/CalculLibre.Windows.csproj -c Release -r win-x64
dotnet test core.tests        # le cœur doit rester identique à la référence (128 tests)
```

## Ce qu'il reste à faire (Claude d'Enzo)
- Navigation : accueil (mini IA), catégories, projets, profil — comme l'app Mac.
- Formulaire d'un calculateur à partir de `Calculator.fields` (nombre, choix, case, texte, groupes, `isVisible`).
- Résultats : `CalcResult` (résultats clés, vérifications, étapes, tableaux, notes, diagrammes `PsychroChart`, schémas `FigureSpec`).
- Dessin des schémas `FigureSpec` (kind + args) et des symboles P&ID (`SymbolKind.primitives`), note de calcul PDF.
- Section Schémas P&ID : `PidGen.SchemaGenerator.generer`, `PidCalc.SchemaCalc.compute`, `DXFExport.data`.
