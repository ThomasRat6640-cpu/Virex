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
- Section Schémas P&ID faite le 15/11/2026 (`PidDraw.cs`, `PidView.cs`) : texte → schéma, calculs, export DXF. Le schéma solaire est dessiné aussi. Pas d'éditeur (déplacer, ajouter un organe) pour l'instant.
- PDF, profil, projets et mini IA faits le 15/11/2026 (`NotePdf.cs`, `Store.cs`, `ProfilView.cs`, `ProjectsView.cs`, `Dialogues.cs`, `MiniIA.cs`). Pour relire un PDF : `--snapshot <dossier> <préfixe>` rend ses pages en PNG.
- Interface Windows, reste à faire : éditeur de schéma P&ID, à faire après la fusion de `thomas/schemas-pro` (qui refond le moteur P&ID du cœur). Voir `windows/README.md`.
- Dépendance ajoutée côté Windows : PDFsharp 6.1.1 (MIT). À signaler à Thomas dans la PR.
- Fait le 15/11/2026 sur `enzo/cartouches` : schémas enregistrés, lecture de plan papier (`PlanPapier.cs`, kit `Anthropic`), installateur (`windows\make_installer.ps1`, Inno Setup 6 installé sur le PC d'Enzo), mise à jour (`Maj.cs`).
- Les scripts `.ps1` et `.iss` doivent rester en UTF-8 avec BOM, sinon PowerShell 5.1 et Inno Setup lisent mal les accents.
- Mise à jour : ne marchera chez les utilisateurs que si les versions sont publiées à une adresse lisible sans compte. À décider avec Thomas (une constante à changer dans `Maj.cs`).
- Reste : éditeur de schéma, icône de l'application, signature du fichier d'installation.
- Fait le 16/11/2026 sur `enzo/saisie-rapide` : recalcul à chaque touche, avertissement de bornes, duplication (calcul, schéma, projet). Les nombres ne se valident donc plus à la sortie du champ : ils sont pris à chaque touche.
- Favoris et cas types de l'utilisateur faits le 16/11/2026 (`Favoris`, `CasTypes` dans `Store.cs`). Des cas types fournis d'office demanderaient des valeurs métier dans le cœur.
- Hypothèses en haut et cartouche au choix sur les notes faits le 16/11/2026 (`ResultsView.Fill(..., methodeEnHaut:)`, `NoteContext.Cartouche`).
- Jauges faites le 16/11/2026 sans toucher au cœur (`Taux.cs` lit les textes de `Check`). Le mode `--snapshot` contrôle chaque jauge contre le statut (« JAUGE INCOHÉRENTE » dans `snapshot.txt` si désaccord).
- Mode terrain fait le 16/11/2026 (`Store.D.ModeTerrain`, `Ui.Echelle`, `Ui.AppliquerModeTerrain`, `MainWindow.rafraichir`). Toute nouvelle page doit passer par `AfficherPage(...)` pour être redessinée au changement de mode, et utiliser `Ui.Text` pour suivre l'agrandissement.
- Piège WinUI rencontré : un élément d'interface ne peut avoir qu'un parent. Ne jamais réutiliser un `StackPanel` gardé en champ dans un nouveau `Border`/`Card` : le recréer.
- Tests d'interface : `SelectionItemPattern.Select` sur un élément de menu `SelectsOnInvoked = false` ne reproduit pas un clic ; pour ce bouton, tester avec un vrai clic souris (SendInput).
- Suite de l'audit, dans l'ordre conseillé : aide au choix du matériel (avec Thomas).
- Enzo veut à terme PC, Android et iOS, et vendre l'appli (modèle pas décidé). WinUI 3 ne couvre que Windows : prévoir une interface mobile sur le même cœur.

### Idées d'Enzo (15/11/2026), à discuter avec Thomas
- **Android** : l'appli Android sera faite, mais à la fin. Elle réutilisera le même cœur C# (par ex. .NET MAUI). Non prévue par le CLAUDE.md actuel.
- **Vente** : créer un site où les gens achètent l'application (20 €), avec en plus une version gratuite d'essai, temporaire ou limitée. Attention : le README présente aujourd'hui l'appli comme « gratuite » et « logiciel libre » ; il faudra choisir et mettre les textes d'accord.
- **Plan du réseau ECS** : à partir des calculs ECS et des données saisies, générer un plan du réseau au format AutoCAD, exportable en AutoCAD (DXF) et en PDF, en choisissant les données à afficher sur le plan.
- **Cartouches personnalisés** : pouvoir créer plusieurs cartouches dans les paramètres (pour soi-même), et choisir lequel utiliser à chaque plan ou export. → Fait le 15/11/2026 sur la branche `enzo/cartouches` (bâtie sur `thomas/schemas-pro`, touche le cœur : `CartoucheModele`). Reste possible : logo dans le cartouche, plus de 8 cases.
- **Export de tout plan** : tout plan ou schéma de l'appli doit pouvoir s'exporter en PDF et en AutoCAD par un petit bouton (pour les schémas P&ID, le DXF et la note PDF existent ; un PDF du plan seul, avec cartouche, reste à faire).
