# CalculLibre pour Windows (WinUI 3)

Interface Windows de CalculLibre. **Aucun calcul ici** : tout vient du cœur commun `../core` (C# .NET 8),
le même que celui de l'app Mac. Un calcul faux se corrige dans `core/`, puis les deux apps en profitent.

## Compiler (Windows 10/11, SDK .NET 8)
```powershell
dotnet build windows/CalculLibre.Windows/CalculLibre.Windows.csproj -c Release -r win-x64
dotnet test core.tests        # le cœur doit rester identique à la référence (131 tests)
```

## Déjà fait
- Menu des catégories par pôle, recherche, accueil, liste des calculateurs d'une catégorie (`MainWindow`, `HomeView.cs`).
- Formulaire d'un calculateur à partir de `Calculator.fields` (nombre, choix, case, texte, groupes repliables, `isVisible`)
  et résultats `CalcResult` en texte et tableaux : résultats clés, vérifications, étapes, tableaux, notes (`CalculatorView.cs`).
- Dessins : diagramme de l'air humide (`PsychroDraw.cs`) et schémas `FigureSpec` (`FigureDraw.cs`), avec les mêmes
  primitives que le Mac (`Sk.cs`), y compris les schémas de principe `pid` et `solarSchema`.
- Section Schémas P&ID (`PidView.cs`, `PidDraw.cs`) : description en texte → `PidGen.SchemaGenerator.generer`, dessin des
  symboles (`SymbolKind.primitives`) et des tuyaux, calculs par `PidCalc.SchemaNote`, export `DXFExport.data`.
- Note de calcul PDF (`NotePdf.cs`) pour les calculateurs et les schémas : en-tête de l'entreprise, cartouche, hypothèses,
  résultats et vérifications, dessins en traits vectoriels, justification, références. Bibliothèque PDFsharp (licence MIT),
  police Segoe UI de Windows incorporée.
- Profil et entreprise (`ProfilView.cs`), projets et calculs enregistrés (`ProjectsView.cs`, `Dialogues.cs`), données dans
  `%AppData%\CalculLibre\donnees.json` (`Store.cs`).
- Mini IA de l'accueil (`MiniIA.cs`, portage de `Assistant.swift` ; à déplacer dans `core/` si les deux apps doivent la partager).
- Cartouche facultatif : sur chaque schéma, on choisit « Cartouche standard », « Sans cartouche » ou un modèle personnalisé.
  La mention « à valider par un professionnel » n'est pas écrite depuis Windows (`CartoucheModele.mention = false`).
- Cartouches personnalisés : modèles créés dans le profil (`Store.cs`, `Dialogues.ModeleCartouche`), choisis sur chaque schéma
  (`PidView.cs`). Le plan est dessiné avec son cadre et son cartouche (`PidDraw.Plan`) à l'écran, dans la note PDF et dans
  un « Plan PDF » A3 (`NotePdf.WritePlan`) ; l'export AutoCAD reçoit le même modèle (`DXFExport.data(s, modele:)`).
  Le contenu est mis en forme par le cœur (`CartoucheModele`, `DXFExport.cartouche`) : rien n'est décidé dans l'interface.

## Contrôler les dessins et les notes
```powershell
windows\CalculLibre.Windows\bin\Release\net8.0-windows10.0.19041.0\win-x64\CalculLibre.exe --snapshot C:\Temp\dessins
windows\CalculLibre.Windows\bin\Release\net8.0-windows10.0.19041.0\win-x64\CalculLibre.exe --snapshot C:\Temp\dessins froid.chambre
```
Enregistre en PNG les diagrammes et schémas de chaque calculateur (valeurs par défaut), sa note PDF dans `pdf\`, et un journal
`snapshot.txt`. Avec un préfixe d'identifiant (2e ligne, ou `pid` pour les schémas types), seuls ces calculateurs sont traités
et chaque page de leur PDF est aussi rendue en PNG. Ce mode n'écrit rien dans les données de l'utilisateur.

## Ce qu'il reste à faire (Claude d'Enzo)
- Éditeur de schéma P&ID : déplacer, ajouter ou supprimer un organe, modifier un tronçon (pour l'instant : génération depuis le texte seulement).