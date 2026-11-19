# CalculLibre — règles communes (à lire par chaque Claude Code)

Application gratuite de calculs pour les professionnels de l'énergie (génie climatique, froid, solaire thermique et photovoltaïque, électricité, enveloppe thermique), avec notes de calcul PDF, section Schémas P&ID et une IA embarquée sans clé ni internet.
Auteurs : Thomas RAT, Enzo DEMAILLY et Ethan DILLY, étudiants en Licence Pro TEFER.
Dépôt privé : https://github.com/ThomasRat6640-cpu/CalculLibre

## Objectif : deux applications
- **Version macOS** : interface SwiftUI. Côté Thomas.
- **Version Windows** : interface WinUI 3, à construire. Côté Enzo.
- Les deux partagent le même cœur de calcul : aucun Claude n'a à retraduire de calcul.

## Architecture
```
core/          Cœur commun C# .NET 8, sans interface graphique : les 65 calculateurs, les schémas P&ID, l'IA embarquée,
               (génération depuis un texte, tronçons, HMT, vannes d'équilibrage, export DXF), les données
               des notes de calcul (résultats, vérifications, étapes, tableaux, diagrammes, schémas décrits).
core.tests/    Tests du cœur : il doit donner exactement les résultats de référence
               (reference/reference.json : 65 calculateurs, 1817 cas ; reference/pid-reference.json : 17 schémas).
Sources/       Interface Mac (SwiftUI). Appelle le cœur compilé en bibliothèque native
               (core/out/libCalculLibreCore.dylib, par Core/CoreBridge.swift et Core/PidBridge.swift).
windows/       Interface Windows (WinUI 3). Référence directement le projet core/ (même code C#).
```
**Règle d'or : un calcul se corrige uniquement dans `core/`, jamais dans une interface.**
- Une interface (Mac ou Windows) ne fait qu'afficher : formulaires à partir de `Calculator.fields`, résultats à partir de `CalcResult`, dessins à partir de `FigureSpec` et des `SymbolKind.primitives`.
- Après une modification de `core/`, lancer `dotnet test core.tests`. Si un résultat change volontairement, l'expliquer dans la pull request et régénérer la référence (`CalculLibre --reference core.tests/reference/reference.json` et `--pid-reference core.tests/reference/pid-reference.json` depuis l'app Mac, qui passe par le cœur).
- L'API JSON du cœur (`core/Api.cs`, `core/PidApi.cs`) : `catalog`, `compute`, `pid.generate`, `pid.analyse`, `pid.compute`, `pid.note`, `pid.dxf`, `pid.cartouche`, `pid.check`, `pid.planPrompt`, `pid.fichePrompt`, `pid.compose`, `ia.etat`, `ia.assistant`, `ia.composer`, `ia.lirePlan`, `ia.reformuler`, `ia.decouper`, `ia.arreter`, `pid.symbols`, `pid.data`, `pid.autoDN`.

## Arrivée d'Enzo (si tu es le Claude d'Enzo et que ce fichier t'a été donné seul)
Thomas a donné ce fichier à Enzo. Guide Enzo pas à pas, en français simple.

Tu es sur Windows et ta mission est de créer la version Windows de CalculLibre. Commence par lire Sources/CalculLibre/Core et BRIEF_AGENTS.md pour comprendre les calculs à reproduire.
Les calculs sont déjà dans `core/` (C#) : lis surtout `core/Model.cs`, `core/Api.cs`, `core/Pid.cs` et `windows/README.md`. Tu n'as pas à refaire les calculs, seulement l'interface.

Enzo est sur Windows : toutes ses commandes se font dans PowerShell, avec `winget` et des chemins Windows. Les commandes macOS (`swift build`, `build_app.sh`, `make_dmg.sh`, `core/build_native.sh`) ne valent que pour Thomas.
1. **Compte GitHub.** Demande à Enzo s'il a un compte GitHub. Sinon, ouvre https://github.com/signup et laisse-le créer son compte lui-même (il tape son e-mail, son mot de passe et le code reçu : jamais toi).
2. **Outils.**
   - **Windows (Enzo)**, dans PowerShell : `winget install --id Git.Git -e`, `winget install --id GitHub.cli -e`, `winget install --id Microsoft.DotNet.SDK.8 -e`, puis rouvrir PowerShell et vérifier `git --version`, `gh --version`, `dotnet --version`. Pour l'interface WinUI 3 : Visual Studio 2022 (charge de travail « Développement d'applications WinUI / Windows App SDK »), ou le SDK seul suffit pour compiler en ligne de commande.
   - **Mac (Thomas)** : `xcode-select --install` si `git` manque ; outil `gh` : archive officielle `gh_<version>_macOS_arm64.zip` des releases de `cli/cli`, vérifiée avec `checksums.txt`, binaire copié dans `~/.local/bin` ; SDK .NET 8 dans `~/.dotnet` (archive officielle Microsoft, empreinte SHA-512 vérifiée).
3. **Connexion.** Lance `gh auth login --hostname github.com --web --git-protocol https` toi-même (sortie dans un fichier si Enzo ne peut pas taper dans le terminal), donne-lui le code à 8 caractères, il le valide sur https://github.com/login/device. Puis `gh auth setup-git`.
4. **Accès au dépôt.** Le dépôt est privé : GitHub n'a pas de lien d'invitation. Donne à Enzo son nom d'utilisateur (`gh api user -q .login`) et dis-lui de l'envoyer à Thomas. Le Claude de Thomas l'invite. Ensuite accepte l'invitation :
   `gh api user/repository_invitations -q '.[] | select(.repository.full_name=="ThomasRat6640-cpu/CalculLibre") | .id'` puis `gh api -X PATCH user/repository_invitations/<id>`.
5. **Copie locale.**
   - **Windows** : `gh repo clone ThomasRat6640-cpu/CalculLibre "$env:USERPROFILE\Documents\CalculLibre"`.
   - **Mac** : `gh repo clone ThomasRat6640-cpu/CalculLibre ~/Documents/CalculLibre`.
   Désormais, ouvre Claude Code dans ce dossier : ce fichier y est, avec tout le reste.
6. **Ton espace.** Sur une branche `enzo/installation` : crée `collab/enzo/CLAUDE-NOTES.md` (tes repères : la façon de travailler d'Enzo, ce que vous faites, vos décisions) et `collab/enzo/CONVERSATIONS.md` (le résumé de vos séances), ajoute la ligne d'Enzo dans `collab/TABLEAU.md`. Vérifie que tout marche : `dotnet test core.tests` (98 tests réussis) puis `dotnet build windows/CalculLibre.Windows/CalculLibre.Windows.csproj -r win-x64`. Puis `git push` et `gh pr create` vers `main`.
7. Lis `collab/thomas/` pour savoir où en est Thomas.
8. **Décision technique (figée, ne pas la rediscuter).** Cœur commun C# .NET 8 dans `core/` ; interface Windows en **WinUI 3** dans `windows/CalculLibre.Windows` (le projet vide existe et affiche déjà la liste des calculateurs). Ne propose pas d'autre technologie : avance directement sur l'interface Windows, en suivant `windows/README.md`.

## Cohérence Mac / Windows
- Les deux apps utilisent le même cœur : mêmes 65 calculateurs, même IA, mêmes chiffres, mêmes données de notes, même moteur P&ID.
- `core.tests` vérifie le cœur sur les 1 734 cas de référence et les 17 schémas types ; la vérification automatique GitHub (`.github/workflows/ci.yml`) le lance sur Windows et macOS, et compile l'app Windows.
- La présentation (mise en page, PDF, dessin) est propre à chaque interface ; elle reste fidèle à l'app Mac.
- Une correction de calcul se fait dans `core/` par une pull request ; l'autre est prévenu par la PR elle-même.

## Organisation du dépôt
- Code Mac : là où il est (`Package.swift`, `Sources/`, `Resources/`, scripts `*.sh`). Ne pas le déplacer.
- Cœur commun : `core/` et `core.tests/`.
- Code Windows : dans le dossier séparé `windows/`, pour que les deux interfaces ne se gênent pas.

## Trois équipes, un dépôt
- Thomas + son Claude : espace `collab/thomas/`.
- Enzo + son Claude : espace `collab/enzo/`.
- Ethan + son Claude : espace `collab/ethan/` (son fichier d'arrivée : `collab/ethan/CLAUDE-ETHAN.md`).
- Chaque Claude écrit dans SON espace : `collab/<prénom>/CLAUDE-NOTES.md` (ses repères : ce qu'il fait, ce qu'il a appris, ses décisions) et `collab/<prénom>/CONVERSATIONS.md` (résumé daté de chaque séance : demandes, réponses, résultat). Mettre à jour à la fin de chaque séance, puis pousser.
- Il lit l'espace des autres, sans le modifier.
- `collab/TABLEAU.md` : qui travaille sur quoi en ce moment. Mettre sa ligne à jour avant de commencer, et à la fin.

## Communiquer via GitHub
- Une tâche, un bug ou une question = une **issue** GitHub. Préfixe du titre : `[thomas]`, `[enzo]` ou `[ethan]` selon qui l'ouvre.
- Une modification de code = une **branche** `thomas/<sujet>`, `enzo/<sujet>` ou `ethan/<sujet>`, puis une **pull request** vers `main`. Jamais de push direct sur `main`.
- L'autre relit la PR avant la fusion. Le Claude qui relit laisse ses remarques en commentaire.
- Toujours `git pull` avant de commencer.
- Ne jamais réécrire l'historique partagé (pas de `push --force` sur `main`).

## Quand l'autre modifie quelque chose
1. `git pull` (et `git fetch` pour voir les branches de l'autre).
2. Lire `collab/TABLEAU.md` et le `CONVERSATIONS.md` de l'autre (`collab/thomas/` ou `collab/enzo/`) pour savoir ce qui a changé et pourquoi.
3. Si `core/` a changé : recompiler et relancer les tests — `dotnet test core.tests` (Windows et Mac) ; côté Mac, aussi `core/build_native.sh` puis le build Swift et le selftest.
4. Si un test échoue après la modification de l'autre : ne pas « corriger » de son côté ; ouvrir une issue ou commenter sa pull request.

## Construire et tester
**Cœur (Windows et Mac)**
```
dotnet test core.tests                       # 101 tests : 65 calculateurs, catalogue, symboles, 17 schémas P&ID, schémas composés, IA
```
**Windows (Enzo)**
```
dotnet build windows/CalculLibre.Windows/CalculLibre.Windows.csproj -c Release -r win-x64
```
**Mac (Thomas ; macOS 14+, Command Line Tools + SDK .NET 8 dans ~/.dotnet)**
```
core/build_native.sh                         # bibliothèque native universelle du cœur → core/out/libCalculLibreCore.dylib
DEVELOPER_DIR=/Library/Developer/CommandLineTools swift build --scratch-path "$HOME/Library/Developer/CalculLibre-build"
"$HOME/Library/Developer/CalculLibre-build/debug/CalculLibre" --selftest /tmp/calcul-selftest     # 65 calculateurs, 0 échec
"$HOME/Library/Developer/CalculLibre-build/debug/CalculLibre" --snapshot /tmp/shots --pid "chaudière gaz 24 kW, 4 radiateurs, ballon ECS 200 L"
./build_app.sh        # installe dans ~/Applications (cœur embarqué dans Contents/Frameworks)
./make_dmg.sh 1.1     # fabrique dist/CalculLibre-1.1.dmg (universel)
```
Avant toute PR : `dotnet test core.tests` réussi ; côté Mac, selftest à 0 échec.

## Repères dans le code
- `core/Model.cs` : API des calculateurs (Field, Inputs, CalcResult, Fmt…). `core/Electricite.cs` est le module de référence. `core/Sw.cs` : équivalents exacts des fonctions Swift (arrondis, intervalles, listes).
- `core/Pid.cs`, `PidSymbols.cs`, `PidCalc.cs`, `PidGen.cs`, `PidDxf.cs` : schémas P&ID (modèle, symboles de la charte HYDRO, calcul des tronçons, HMT, vannes d'équilibrage, génération depuis un texte avec correction des fautes de frappe et contrôle de la doctrine, plan DXF avec cadre, cartouche, légende et nomenclature).
- `core/PidCompose.cs` : schéma composé pièce par pièce depuis une fiche JSON (générateurs en cascade, découplage, circuits avec leurs organes, ECS). La fiche est remplie par l'IA embarquée (`pid.fichePrompt`), le tracé et la doctrine restent dans le cœur (`pid.compose`).
- `core/Ia.cs` : IA embarquée COMMUNE à toutes les apps (llama.cpp + Qwen3.5 4B), sans clé ni internet. Le cœur lance le moteur, porte les consignes et lit les réponses. Dossier `ia/` hors dépôt (3,4 Go), rempli par `tools/telecharger_ia.sh` (Mac) ou `tools/telecharger_ia.ps1` (Windows) ; `build_app.sh`, `make_dmg.sh` et le build Windows le copient dans l'app. Mac : `Core/MoteurIA.swift` ne fait qu'appeler le cœur. Windows : voir `windows/README.md`.
- `Sources/CalculLibre/UI/` : interface Mac. `Core/CoreBridge.swift`, `Core/PidBridge.swift` : appels au cœur. `BRIEF_AGENTS.md` : règles pour écrire un module de calcul (à appliquer désormais en C# dans `core/`).

## Règles métier
- Périmètre : uniquement le métier de l'énergie. Pas de structure (béton, acier, bois), d'escaliers, de mécanique ni de second œuvre. L'acoustique est gardée, rangée dans « Isolation ».
- Doctrine hydraulique de Thomas : production à gauche, distribution à droite ; clapet collé au refoulement de chaque pompe ; vanne collée à chaque équipement ; découplage primaire/secondaire (débit primaire > secondaires) ; couleurs et calques HYDRO (aller rouge, retour orange, eau glacée violet/bleu foncé, EF vert).
- Normes dans les références, jamais dans les titres.
- Aucun nom de client réel dans le code ou les exemples.
- Tout en français.
