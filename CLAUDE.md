# CalculLibre — règles communes (Claude de Thomas et Claude d'Enzo)

Appli gratuite de calculs du génie climatique et du bâtiment : 111 calculateurs, notes de calcul PDF, schémas P&ID.
Auteurs : Thomas RAT (Mac) et Enzo DEMAILLY (Windows), Licence Pro TEFER. Dépôt privé `ThomasRat6640-cpu/CalculLibre`.

## Stack et architecture
- `core/` : cœur commun C# .NET 8 sans interface. `Model.cs` (Field, Inputs, CalcResult, Check, Fmt), `Api.cs` et `PidApi.cs` (API JSON),
  `Electricite.cs` (module de référence), `Sw.cs` (équivalents des fonctions Swift), `Pid*.cs` (schémas P&ID : modèle, symboles HYDRO,
  calcul des tronçons et HMT, génération depuis un texte, DXF avec cartouche).
- `core.tests/` : 2 331 cas de référence (`reference/reference.json`) et 17 schémas (`reference/pid-reference.json`).
- `Sources/` : interface Mac SwiftUI, appelle le cœur en bibliothèque native (`Core/CoreBridge.swift`, `Core/PidBridge.swift`).
- `windows/CalculLibre.Windows/` : interface Windows WinUI 3 (Windows App SDK 1.6), vues écrites en C# sans XAML sauf `MainWindow.xaml`.
  Clés : `MainWindow.xaml.cs` (menu, navigation), `CalculatorView.cs`, `ResultsView.cs`, `PidView.cs`, `NotePdf.cs` (PDFsharp), `Store.cs`
  (données dans `%AppData%\CalculLibre\donnees.json`), `Ui.cs` (outils d'affichage), `Snapshot.cs` (contrôle des dessins en PNG).
- Technique figée : cœur C# + WinUI 3 côté Windows, SwiftUI côté Mac. Ne pas proposer d'autre technologie.

## Règle d'or
Un calcul se corrige uniquement dans `core/`. Une interface affiche seulement : formulaires depuis `Calculator.fields`, résultats depuis
`CalcResult`, dessins depuis `FigureSpec` et `SymbolKind.primitives`. Si un résultat change volontairement : l'expliquer dans la PR et
régénérer les références depuis l'app Mac (`--reference`, `--pid-reference`).

## Commandes
```
dotnet test core.tests                                                              # avant toute PR (132 tests)
dotnet build windows/CalculLibre.Windows/CalculLibre.Windows.csproj -c Release -r win-x64
windows/.../bin/Release/net8.0-windows10.0.19041.0/win-x64/CalculLibre.exe --snapshot <dossier>   # dessins et PDF en PNG
core/build_native.sh ; swift build ; CalculLibre --selftest <dossier>               # Mac (Thomas) uniquement, selftest à 0 échec
```
Windows : PowerShell et chemins Windows. Les scripts `.ps1` et `.iss` restent en UTF-8 avec BOM.

## Collaboration (GitHub)
- Branche `thomas/<sujet>` ou `enzo/<sujet>`, PR vers `main`, relue par l'autre. Jamais de push sur `main`, jamais de `push --force`.
- `git pull` avant de commencer. Issue GitHub pour une tâche, un bug ou une question, titre préfixé `[thomas]` ou `[enzo]`.
- Chaque Claude écrit dans SON espace `collab/<prénom>/` (notes, résumé des séances) et lit celui de l'autre sans le modifier.
  `collab/TABLEAU.md` : sa ligne à jour au début et à la fin.
- Si `core/` change chez l'autre : relancer `dotnet test core.tests`. Si un test casse : issue ou commentaire sur sa PR, pas de correction de son côté.
- Code Mac là où il est (`Package.swift`, `Sources/`, `Resources/`, `*.sh`) ; code Windows dans `windows/`.

## Conventions de code
- Tout en français : interface, commentaires, noms métier. Normes dans les références, jamais dans les titres. Aucun nom de client réel.
- Windows : écrire `global::Windows.…` pour les types WinRT ; `System.IO.Path` (pas `Path` seul) ; textes via `Ui.Text` (suit le mode terrain) ;
  toute page passe par `MainWindow.AfficherPage(...)`.
- Clés d'accès jamais dans un fichier (coffre d'identifiants Windows, `CleIA`).

## Pièges connus
- WinUI : un élément n'a qu'un parent. Ne jamais remettre un panneau gardé en champ dans un nouveau cadre : le recréer à chaque rendu.
- PDFsharp 6.1.1 : il faut un `IFontResolver` (Segoe UI chargé à la main).
- Tests d'interface (UIA) : un élément de menu `SelectsOnInvoked = false` se teste par un vrai clic souris, pas `SelectionItemPattern.Select`.
- Le dépôt est dans OneDrive : avertissements LF/CRLF normaux à chaque commit.

## Règles métier (doctrine hydraulique de Thomas)
Production à gauche, distribution à droite ; clapet collé au refoulement de chaque pompe ; vanne collée à chaque équipement ;
découplage primaire/secondaire (débit primaire > secondaires) ; calques HYDRO : aller rouge, retour orange, eau glacée violet/bleu foncé, EF vert.

Notes de travail : `collab/thomas/` et `collab/enzo/NOTES.md`.
