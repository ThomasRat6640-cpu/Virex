# CalculLibre — règles communes (à lire par chaque Claude Code)

App macOS gratuite (SwiftUI, Swift Package) de calculs du génie climatique et du bâtiment, avec notes de calcul PDF et section Schémas P&ID.
Auteurs : Thomas RAT et Enzo DEMAILLY, étudiants en Licence Pro TEFER.
Dépôt privé : https://github.com/ThomasRat6640-cpu/CalculLibre

## Deux équipes, un dépôt
- Thomas + son Claude : espace `collab/thomas/`.
- Enzo + son Claude : espace `collab/enzo/`.
- Chaque Claude écrit dans SON espace : `collab/<prénom>/CLAUDE-NOTES.md` (ses repères : ce qu'il fait, ce qu'il a appris, ses décisions).
- Il lit l'espace de l'autre, sans le modifier.
- `collab/TABLEAU.md` : qui travaille sur quoi en ce moment. Mettre sa ligne à jour avant de commencer, et à la fin.

## Communiquer via GitHub
- Une tâche, un bug ou une question = une **issue** GitHub. Préfixe du titre : `[thomas]` ou `[enzo]` selon qui l'ouvre.
- Une modification de code = une **branche** `thomas/<sujet>` ou `enzo/<sujet>`, puis une **pull request** vers `main`. Jamais de push direct sur `main`.
- L'autre relit la PR avant la fusion. Le Claude qui relit laisse ses remarques en commentaire.
- Toujours `git pull` avant de commencer.
- Ne jamais réécrire l'historique partagé (pas de `push --force` sur `main`).

## Construire et tester (macOS 14+, Command Line Tools suffisent)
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
