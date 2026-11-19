# CalculLibre pour Windows (WinUI 3)

Interface Windows de CalculLibre. **Aucun calcul ici** : tout vient du cœur commun `../core` (C# .NET 8),
le même que celui de l'app Mac. Un calcul faux se corrige dans `core/`, puis les deux apps en profitent.

## Compiler (Windows 10/11, SDK .NET 8)
```powershell
dotnet build windows/CalculLibre.Windows/CalculLibre.Windows.csproj -c Release -r win-x64
dotnet test core.tests        # le cœur doit rester identique à la référence (98 tests)
```

## Ce qu'il reste à faire (Claude d'Enzo)
- Navigation : accueil (mini IA), catégories, projets, profil — comme l'app Mac.
- Formulaire d'un calculateur à partir de `Calculator.fields` (nombre, choix, case, texte, groupes, `isVisible`).
- Résultats : `CalcResult` (résultats clés, vérifications, étapes, tableaux, notes, diagrammes `PsychroChart`, schémas `FigureSpec`).
- Dessin des schémas `FigureSpec` (kind + args) et des symboles P&ID (`SymbolKind.primitives`), note de calcul PDF.
- Section Schémas P&ID : `PidGen.SchemaGenerator.generer`, `PidCalc.SchemaCalc.compute`, `DXFExport.data`.

## IA embarquée (sans clé, sans internet) — déjà dans le cœur
L'IA est dans `core/Ia.cs`, la même pour le Mac et pour Windows. Rien à recoder côté Windows, seulement des boutons.
1. **Une fois** : `powershell -ExecutionPolicy Bypass -File tools\telecharger_ia.ps1` (3,4 Go : moteur llama.cpp pour Windows + modèle Qwen3.5 4B, empreintes vérifiées). Le dossier `ia\` n'est pas dans le dépôt (trop lourd pour GitHub).
2. `dotnet build` copie `ia\` à côté de `CalculLibre.exe`. Le cœur le trouve tout seul.
3. Appels, à faire hors du fil de l'interface (`await Task.Run(...)`) car une réponse prend de 5 secondes à 2 minutes :
   - `MoteurIA.disponible()` : l'IA est-elle livrée ? (immédiat ; sinon cacher les boutons IA)
   - `Ia.assistant(question)` → `Reponse(texte, calculateurs, schema)` : barre d'accueil, « Demander à l'IA ».
   - `Ia.composer(description)` ou `Ia.composer(null, imageJpeg)` → `(Schema, Comprehension)` : « Composer avec l'IA » et plan papier dans les Schémas, « Redessiner avec l'IA » dans l'éditeur.
   - `Ia.lirePlan(imageJpeg)` / `Ia.reformuler(texte)` → `Lecture(description, aVerifier)`.
   - Une erreur prévue (IA absente, réponse illisible) lève `MoteurIA.Erreur` avec un message à afficher tel quel.
   - `MoteurIA.arreter()` à la fermeture de la fenêtre (le moteur est aussi arrêté à la sortie du programme).
