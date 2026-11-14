# CalculLibre — règles communes (à lire par chaque Claude Code)

App macOS gratuite (SwiftUI, Swift Package) de calculs du génie climatique et du bâtiment, avec notes de calcul PDF et section Schémas P&ID.
Auteurs : Thomas RAT et Enzo DEMAILLY, étudiants en Licence Pro TEFER.
Dépôt privé : https://github.com/ThomasRat6640-cpu/CalculLibre

## Objectif : deux applications
- **Version macOS** : celle qui existe, en SwiftUI. Côté Thomas.
- **Version Windows** : à créer. Côté Enzo.
- La version Mac est la référence (voir « Cohérence Mac / Windows »).

## Arrivée d'Enzo (si tu es le Claude d'Enzo et que ce fichier t'a été donné seul)
Thomas a donné ce fichier à Enzo. Guide Enzo pas à pas, en français simple :

Tu es sur Windows et ta mission est de créer la version Windows de CalculLibre. Commence par lire Sources/CalculLibre/Core et BRIEF_AGENTS.md pour comprendre les calculs à reproduire.

Enzo est sur Windows : adapte toutes les commandes ci-dessous (PowerShell, `winget`, chemins Windows). Les commandes macOS (`xcode-select`, `swift build`, `build_app.sh`, `make_dmg.sh`) ne valent que pour Thomas.
1. **Compte GitHub.** Demande à Enzo s'il a un compte GitHub. Sinon, ouvre https://github.com/signup et laisse-le créer son compte lui-même (il tape son e-mail, son mot de passe et le code reçu : jamais toi).
2. **Outils.** Vérifie `git --version` (sinon `xcode-select --install`). Installe l'outil `gh` : https://cli.github.com (sur Mac : archive officielle `gh_<version>_macOS_arm64.zip` ou `_amd64.zip` des releases de `cli/cli`, vérifiée avec le fichier `checksums.txt`, binaire copié dans `~/.local/bin`).
   **Sur Windows (Enzo)**, dans PowerShell : `winget install --id Git.Git -e` puis `winget install --id GitHub.cli -e`, puis rouvrir PowerShell pour que `git` et `gh` soient reconnus.
3. **Connexion.** Lance `gh auth login --hostname github.com --web --git-protocol https` toi-même (sortie dans un fichier si Enzo ne peut pas taper dans le terminal), donne-lui le code à 8 caractères, il le valide sur https://github.com/login/device. Puis `gh auth setup-git`.
4. **Accès au dépôt.** Le dépôt est privé : GitHub n'a pas de lien d'invitation. Donne à Enzo son nom d'utilisateur (`gh api user -q .login`) et dis-lui de l'envoyer à Thomas. Le Claude de Thomas l'invite. Ensuite accepte l'invitation :
   `gh api user/repository_invitations -q '.[] | select(.repository.full_name=="ThomasRat6640-cpu/CalculLibre") | .id'` puis `gh api -X PATCH user/repository_invitations/<id>`.
5. **Copie locale.** `gh repo clone ThomasRat6640-cpu/CalculLibre ~/Documents/CalculLibre`. Désormais, ouvre Claude Code dans ce dossier : ce fichier y est, avec tout le reste.
   **Sur Windows** : `gh repo clone ThomasRat6640-cpu/CalculLibre "$env:USERPROFILE\Documents\CalculLibre"`.
6. **Ton espace.** Sur une branche `enzo/installation` : crée `collab/enzo/CLAUDE-NOTES.md` (tes repères : la façon de travailler d'Enzo, ce que vous faites, vos décisions) et `collab/enzo/CONVERSATIONS.md` (le résumé de vos séances), ajoute la ligne d'Enzo dans `collab/TABLEAU.md`. Sur Mac : compile et lance le selftest (plus bas). Sur Windows : pas de compilation Swift possible, passe directement à la mission ci-dessous. Puis `git push` et `gh pr create` vers `main`.
7. Lis `collab/thomas/` pour savoir où en est Thomas.
8. **Choix technique Windows.** SwiftUI ne tourne pas sur Windows. Propose d'abord une technologie (par exemple C# avec WinUI 3 ou WPF, ou une autre), avec avantages et limites (PDF, dessin des schémas, export DXF, distribution d'un installeur). Fais valider le choix par Enzo et Thomas (issue GitHub `[enzo] Choix technique Windows`), puis note-le dans `collab/enzo/CLAUDE-NOTES.md` avant d'écrire du code.

## Cohérence Mac / Windows
- La version Mac est la référence.
- La version Windows reproduit les mêmes 111 calculateurs, les mêmes résultats, les mêmes notes de calcul PDF et la même section Schémas P&ID.
- Les calculs donnent exactement les mêmes chiffres. Le selftest du Mac (`--selftest`, valeurs par défaut de chaque calculateur) sert de modèle pour écrire un selftest équivalent côté Windows.
- Une correction de calcul faite d'un côté est signalée à l'autre par une issue, pour garder les deux versions alignées.

## Organisation du dépôt
- Code Mac : là où il est (`Package.swift`, `Sources/`, `Resources/`, scripts `*.sh`). Ne pas le déplacer.
- Code Windows : dans le dossier séparé `windows/`, pour que les deux ne se gênent pas.

## Deux équipes, un dépôt
- Thomas + son Claude : espace `collab/thomas/`.
- Enzo + son Claude : espace `collab/enzo/`.
- Chaque Claude écrit dans SON espace : `collab/<prénom>/CLAUDE-NOTES.md` (ses repères : ce qu'il fait, ce qu'il a appris, ses décisions) et `collab/<prénom>/CONVERSATIONS.md` (résumé daté de chaque séance : demandes, réponses, résultat). Mettre à jour à la fin de chaque séance, puis pousser.
- Il lit l'espace de l'autre, sans le modifier.
- `collab/TABLEAU.md` : qui travaille sur quoi en ce moment. Mettre sa ligne à jour avant de commencer, et à la fin.

## Communiquer via GitHub
- Une tâche, un bug ou une question = une **issue** GitHub. Préfixe du titre : `[thomas]` ou `[enzo]` selon qui l'ouvre.
- Une modification de code = une **branche** `thomas/<sujet>` ou `enzo/<sujet>`, puis une **pull request** vers `main`. Jamais de push direct sur `main`.
- L'autre relit la PR avant la fusion. Le Claude qui relit laisse ses remarques en commentaire.
- Toujours `git pull` avant de commencer.
- Ne jamais réécrire l'historique partagé (pas de `push --force` sur `main`).

## Construire et tester — Mac uniquement (Thomas ; macOS 14+, Command Line Tools suffisent)
```
DEVELOPER_DIR=/Library/Developer/CommandLineTools swift build --scratch-path "$HOME/Library/Developer/CalculLibre-build"
"$HOME/Library/Developer/CalculLibre-build/debug/CalculLibre" --selftest /tmp/calcul-selftest     # 111 calculateurs, 0 échec attendu
"$HOME/Library/Developer/CalculLibre-build/debug/CalculLibre" --snapshot /tmp/shots --pid "chaudière gaz 24 kW, 4 radiateurs, ballon ECS 200 L"
./build_app.sh        # installe dans ~/Applications
./make_dmg.sh 1.1     # fabrique dist/CalculLibre-1.1.dmg (universel)
```
Le selftest doit rester à 0 échec avant toute PR.

## Repères dans le code
- `Sources/CalculLibre/Core/Model.swift` : API des calculateurs. `Modules/Electricite.swift` est le module de référence.
- `Core/Schema*.swift` : schémas P&ID (symboles, génération depuis un texte, calcul des tronçons, HMT, vannes d'équilibrage, DXF).
- `UI/` : interface. `BRIEF_AGENTS.md` : règles pour écrire un module de calcul.

## Règles métier
- Doctrine hydraulique de Thomas : production à gauche, distribution à droite ; clapet collé au refoulement de chaque pompe ; vanne collée à chaque équipement ; découplage primaire/secondaire (débit primaire > secondaires) ; couleurs et calques HYDRO (aller rouge, retour orange, eau glacée violet/bleu foncé, EF vert).
- Normes dans les références, jamais dans les titres.
- Aucun nom de client réel dans le code ou les exemples.
- Tout en français.
