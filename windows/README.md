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
- Schémas enregistrés dans les projets (`SavedSchema` dans `Store.cs`) : rouverts tels quels, avec leur texte et leur cartouche.
- Lecture d'un plan papier (`PlanPapier.cs`) : photo, scan ou PDF envoyé à l'API Claude d'Anthropic (kit officiel `Anthropic`,
  modèle `claude-opus-5-5`, même consigne que le Mac : `consigneLecturePlan` du cœur). Chacun utilise sa propre clé, rangée dans
  le coffre d'identifiants de Windows (`CleIA`). Rien n'est envoyé sans une confirmation de l'utilisateur.
- Mise à jour (`Maj.cs`) : cherche une version plus récente dans les versions publiées sur GitHub, télécharge
  `CalculLibre-Setup-<version>.exe` avec une barre de progression, vérifie son empreinte SHA-256, lance l'installation.

## Fabriquer le fichier d'installation
```powershell
powershell -ExecutionPolicy Bypass -File windows\make_installer.ps1     # → dist\CalculLibre-Setup-<version>.exe
```
Prérequis : Inno Setup 6 (`winget install --id JRSoftware.InnoSetup -e`). Le script lance les tests du cœur, publie l'application
autonome (rien d'autre à installer chez l'utilisateur) et fabrique l'installateur (`installer\CalculLibre.iss`, installation
sans droits d'administrateur). Pour publier une version : augmenter `<Version>` dans le `.csproj`, lancer le script, puis
joindre le `.exe` à une version GitHub (son nom doit rester `CalculLibre-Setup-<version>.exe`).
Limites : le fichier n'est pas signé (Windows affiche un avertissement SmartScreen au premier lancement) ; tant que le dépôt
est privé, l'application ne peut pas lire la page des versions, donc elle ne propose pas de mise à jour.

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