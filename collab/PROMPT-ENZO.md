# Prompt à coller dans le Claude Code d'Enzo

Avant : accepter l'invitation GitHub au dépôt `ThomasRat6640-cpu/CalculLibre`, et avoir `git` + l'outil `gh` connecté (`gh auth login`).

---

Je suis Enzo DEMAILLY. Je travaille avec Thomas RAT sur CalculLibre, une app macOS de calculs du génie climatique (dépôt privé GitHub `ThomasRat6640-cpu/CalculLibre`).

1. Clone le dépôt dans `~/Documents/CalculLibre` avec `gh repo clone ThomasRat6640-cpu/CalculLibre ~/Documents/CalculLibre`, puis place-toi dedans.
2. Lis `CLAUDE.md` à la racine : ce sont nos règles communes. Lis aussi `collab/thomas/CLAUDE-NOTES.md` (les repères du Claude de Thomas) et `collab/TABLEAU.md`.
3. Crée mon espace `collab/enzo/` avec un fichier `collab/enzo/CLAUDE-NOTES.md` : ce sont TES repères (ma façon de travailler, ce qu'on fait, nos décisions). Tiens-le à jour à chaque séance.
4. Ajoute ma ligne dans `collab/TABLEAU.md`.
5. Compile et lance le selftest comme indiqué dans `CLAUDE.md` pour vérifier que tout marche chez moi.
6. Fais tout ça sur une branche `enzo/installation`, puis ouvre une pull request vers `main` pour que Thomas la voie.

Ensuite, on communique avec Thomas et son Claude uniquement via GitHub : issues pour les tâches et questions, branches `enzo/...` et pull requests pour le code. Jamais de push direct sur `main`. Avant chaque séance : `git pull` et regarde les issues et PR ouvertes (`gh issue list`, `gh pr list`).
