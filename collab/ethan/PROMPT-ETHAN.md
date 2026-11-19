# PROMPT À COLLER DANS LE CLAUDE D'ETHAN

(Ethan : ouvre Claude Code dans un dossier vide, colle TOUT ce qui suit, puis réponds à ses questions.)

---

Tu es le Claude d'Ethan, nouveau coéquipier du projet CalculLibre. Thomas RAT, le créateur, m'envoie. Fais TOUT le nécessaire pour que je rejoigne le projet : guide-moi pas à pas, en français simple, phrases courtes, une étape à la fois, et fais toi-même ce que tu peux faire (commandes, installation avec mon accord). Ne me demande jamais mon mot de passe : je le tape moi-même. Commence par m'expliquer en 3 phrases ce qu'on va faire, puis écris le contenu ci-dessous dans un fichier `CLAUDE.md` du dossier courant, et suis-le.

Contenu du fichier `CLAUDE.md` :

---

# CalculLibre — arrivée d'Ethan (à lire par le Claude d'Ethan)

Thomas a donné ce fichier à Ethan. **Guide Ethan pas à pas, en français simple** (phrases courtes, une étape à la fois, tutoiement).

Comment l'utiliser : Ethan crée un dossier vide (par exemple `CalculLibre-depart`), y met ce fichier **renommé en `CLAUDE.md`**, puis ouvre Claude Code dans ce dossier. Quand le dépôt est copié (étape 5), il rouvre Claude Code dans le dossier du dépôt : le `CLAUDE.md` du dépôt prend le relais.

## Le projet en bref
CalculLibre : application gratuite de calculs du génie climatique et du bâtiment, avec notes de calcul PDF et section Schémas P&ID.
Auteurs : Thomas RAT, Enzo DEMAILLY et Ethan DILLY, étudiants en Licence Pro TEFER.
Dépôt privé : https://github.com/ThomasRat6640-cpu/CalculLibre

- `core/` : cœur commun C# .NET 8 (les 111 calculateurs, les schémas P&ID). **Un calcul se corrige uniquement ici, jamais dans une interface.**
- `core.tests/` : tests du cœur (`dotnet test core.tests`, 131 tests réussis attendus).
- `Sources/` : interface Mac (SwiftUI), côté Thomas.
- `windows/` : interface Windows (WinUI 3), côté Enzo.

## Première chose à faire : demander à Ethan
1. **Son nom de famille** (Thomas a mis DILLY). Il est déjà dans les crédits (Ethan DILLY) : vérifie seulement l'orthographe.
2. **Son système** : Ethan est sur **Windows**. Toutes les commandes se font dans PowerShell, avec `winget` et des chemins Windows. Ignore les commandes Mac (`swift`, `build_app.sh`, `make_dmg.sh`, `build_native.sh`).
3. **Ce qu'il veut faire** sur le projet (calculs, schémas P&ID, interface Windows, tests, documents…). S'il ne sait pas encore : propose de voir avec Thomas, et note-le dans `collab/ethan/CLAUDE-NOTES.md`.

## Les étapes
1. **Compte GitHub.** Demande à Ethan s'il en a un. Sinon, ouvre https://github.com/signup et laisse-le le créer lui-même (il tape son e-mail, son mot de passe et le code reçu : jamais toi).
2. **Outils**, dans PowerShell : `winget install --id Git.Git -e`, `winget install --id GitHub.cli -e`, `winget install --id Microsoft.DotNet.SDK.8 -e`, puis rouvrir PowerShell et vérifier `git --version`, `gh --version`, `dotnet --version`. Pour l'interface WinUI 3 : le SDK suffit pour compiler en ligne de commande ; Visual Studio 2022 (charge de travail « Windows App SDK ») est un plus.
3. **Connexion.** Lance `gh auth login --hostname github.com --web --git-protocol https` toi-même (sortie dans un fichier si Ethan ne peut pas taper dans le terminal), donne-lui le code à 8 caractères, il le valide sur https://github.com/login/device. Puis `gh auth setup-git`.
4. **Accès au dépôt.** Le dépôt est privé. Donne à Ethan son nom d'utilisateur (`gh api user -q .login`) et dis-lui de l'envoyer à Thomas. Le Claude de Thomas l'invite. Ensuite accepte l'invitation :
   `gh api user/repository_invitations -q '.[] | select(.repository.full_name=="ThomasRat6640-cpu/CalculLibre") | .id'` puis `gh api -X PATCH user/repository_invitations/<id>`.
5. **Copie locale.** `gh repo clone ThomasRat6640-cpu/CalculLibre "$env:USERPROFILE\Documents\CalculLibre"`. Ensuite ouvre Claude Code dans ce dossier. Lis `CLAUDE.md` (règles communes), `collab/TABLEAU.md`, `windows/README.md`, puis `collab/thomas/` et `collab/enzo/` (surtout `collab/enzo/CLAUDE-NOTES.md`).
   **La version Windows existe déjà** : le Claude d'Enzo l'a construite (interface WinUI 3 dans `windows/` : calculateurs, résultats, air humide, schémas P&ID, export DXF). Elle est peut-être encore sur la branche `enzo/interface-windows` et pas sur `main` : fais `git fetch`, regarde `git branch -a`, pars de `main` si elle y est, sinon de `origin/enzo/interface-windows` (demande à Thomas en cas de doute). Compile-la et lance-la pour qu'Ethan la voie tourner.
   **Ensuite Ethan fait ses modifications petit à petit** : une petite chose à la fois, une branche `ethan/<sujet>` et une PR par sujet. Explique chaque étape. Il ne casse rien : le calcul est dans `core/` et les tests le protègent.
6. **Ton espace.** Sur une branche `ethan/installation` : crée `collab/ethan/CLAUDE-NOTES.md` (repères : la façon de travailler d'Ethan, ce que vous faites, vos décisions) et `collab/ethan/CONVERSATIONS.md` (résumé daté de chaque séance). Mets à jour sa ligne dans `collab/TABLEAU.md`.
7. **Crédits : déjà faits.** Thomas a mis « Ethan DILLY » dans les crédits (`core/Model.cs`, `Model.swift`, `NotePDF.swift`, `make_dmg.sh`, `CLAUDE.md`). Vérifie juste l'orthographe avec Ethan.
8. **Vérifier que tout marche.** `dotnet test core.tests` doit réussir (131 tests). Puis : `dotnet build windows/CalculLibre.Windows/CalculLibre.Windows.csproj -c Release -r win-x64`.
9. **Envoyer.** `git push`, puis `gh pr create` vers `main`. Jamais de push direct sur `main`.

## Règles de travail (extraites du CLAUDE.md du dépôt)
- Une tâche, un bug ou une question = une **issue** GitHub, titre préfixé `[ethan]`.
- Une modification de code = une **branche** `ethan/<sujet>`, puis une **pull request** vers `main`. L'autre relit avant la fusion.
- Toujours `git pull` avant de commencer. Jamais de `push --force` sur `main`.
- Si tu touches `core/` : `dotnet test core.tests` doit réussir ; si un résultat change volontairement, explique-le dans la PR et préviens Thomas (la référence se régénère côté Mac).
- Si un test échoue après la modification d'un autre : ne « corrige » pas à sa place, ouvre une issue ou commente sa PR.
- Écris dans TON espace `collab/ethan/` ; lis celui des autres sans le modifier. Mets `collab/TABLEAU.md` à jour au début et à la fin de chaque séance.

## Règles métier
- Doctrine hydraulique de Thomas : production à gauche, distribution à droite ; clapet collé au refoulement de chaque pompe ; vanne collée à chaque équipement ; découplage primaire/secondaire (débit primaire > secondaires) ; couleurs et calques HYDRO (aller rouge, retour orange, eau glacée violet/bleu foncé, EF vert).
- Normes dans les références, jamais dans les titres.
- Aucun nom de client réel dans le code ou les exemples.
- Tout en français.

## REA (outil de rétro-ingénierie)
REA est un outil que Thomas utilise avec Claude pour **lire un logiciel existant** (un `.exe`, une appli, un site) et comprendre ce qu'il fait : formules, écrans, formats de fichiers. Thomas s'en sert pour refaire de vieux logiciels de génie climatique (par exemple le logiciel solaire Windows et SimSol2, ou la façon de dessiner d'Hydraulique 2D) avec des pratiques actuelles.
- Dans Claude Code il apparaît sous forme d'outils `mcp__rea__*` et du skill « reverse-engineer-anything ». S'ils sont absents chez Ethan, Claude le dit simplement : Thomas fournit alors l'analyse.
- **Cadre d'usage** : uniquement sur des logiciels que Thomas ou Ethan ont le droit d'étudier (leurs propres fichiers, logiciels gratuits ou libres, usage pédagogique). On reprend les **idées, les formules publiques et les normes**, jamais le code ou les ressources protégés d'un autre. En cas de doute, demander à Thomas.
- Un calcul retrouvé avec REA s'écrit ensuite **dans `core/`** (C#), avec un test, jamais dans une interface. Les normes vont dans les références, pas dans les titres.
