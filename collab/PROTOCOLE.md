# Protocole commun · Thomas, Enzo, Ethan et leurs Claude Code

Référence unique pour commencer et finir une séance, partager son travail et revenir en arrière. `CLAUDE.md` et `AGENTS.md` y renvoient.
Les règles métier restent dans `CLAUDE.md`. Ce fichier ne parle que de la façon de travailler ensemble.

## 1. Branches
- `main` reçoit seulement des PR relues par un autre que l'auteur. Jamais de push direct, jamais de `--force`.
- Une modification = une branche `<prénom>/<sujet>` partie de `main` (ou de la branche candidate annoncée dans `collab/TABLEAU.md`), puis une PR.
- Une PR qui dépend d'une autre le dit dans sa description et vise la branche dont elle dépend.
- On ne supprime ni ne ferme la branche ou la PR d'un autre sans son accord écrit.
- Branches d'essai locales (`essai/…`) : jamais poussées sans le dire ; elles restent dans la sauvegarde du poste.

## 2. Début de séance : `session start`
Commande : `tools/session.sh start` (Mac) ou `powershell -File tools\session.ps1 start` (Windows). À l'ouverture de Claude Code, un hook lancera `start --court` (lecture locale seulement, sans réseau ni écriture) : il est fourni en exemple dans `.claude/settings.exemple.json` et ne sera activé (dans `.claude/settings.json`) qu'après la recette sur les trois postes (§ 8).
1. **Constater** : dépôt, remote attendu (`Virex.git`), branche, HEAD, worktrees, fichiers indexés, modifiés, non suivis, fusion ou rebase en cours.
   Un worktree dans un état intermédiaire est laissé tel quel à son auteur.
2. **Verrou** : une seule séance à la fois par dépôt et par poste. Un verrou orphelin se lève avec `doctor`, jamais en silence.
3. **Récupérer** : `git fetch` sans suppression de références. Sans réseau : on le dit, avec la date du dernier relevé, et on continue.
4. **Comparer** : ce qui a changé sur `main` depuis le dernier SHA validé **de ce poste** (distinct du dernier relevé réussi) ; les PR ouvertes ; ce qui touche Mac, Windows, cœur, collab.
   Première séance sur ce poste : comparaison avec `main`, et on l'écrit.
5. **Actualiser** (seulement avec `--actualiser`) : `main` avance en avance rapide, seulement si c'est la branche courante, qu'elle est propre,
   en retard et pas en avance, et que le relevé vient de réussir. Sinon rien ne bouge. Par défaut, `start` ne modifie aucune branche.
6. **Résumer** : SHA d'avant et d'après, nouveautés, PR, travail local, ce qui reste à vérifier sur l'autre OS.

## 3. Fin de séance : `session finish`
Commande : `tools/session.sh finish` (Mac) ou `powershell -File tools\session.ps1 finish` (Windows). Sans option, il ne fait que constater.
1. **Constater** : diff depuis la base (`--base <branche>`, `main` par défaut), index, fichiers modifiés ; chaque fichier rangé par zone
   (cœur, Mac, Windows, collab, outils). Signalés : fichiers dans l'espace `collab/` d'un autre, non suivis (hors du lot),
   secrets, modèles ou fichiers de `ia/` (jamais publiés).
2. **Contrôler selon l'impact** (`--controler`) : tests du cœur et de l'outil lancés sur ce poste ; builds natifs Mac et Windows
   toujours listés avec leur commande, à faire sur l'OS concerné. Chaque contrôle est journalisé (poste, SHA, résultat).
   Le dernier SHA validé du poste avance seulement si tous les contrôles lancés ont réussi sur un commit exact.
3. **Noter** (`--noter "résumé"`) : un bloc daté dans `collab/<prénom>/CONVERSATIONS.md` et la ligne de la branche dans
   `collab/TABLEAU.md`, en un commit qui ne contient que ces deux fichiers. Relancer avec le même résumé n'écrit rien de plus.
4. **Partager** (`--publier --base <branche>`, jamais par le hook) : seulement depuis une branche de sujet propre ; relevé, refus si la
   branche distante a des commits absents d'ici (jamais de push forcé), push, PR brouillon créée vers la base ou PR ouverte réutilisée.
   Hors ligne ou GitHub injoignable : « partage en attente », rien n'est perdu.

## 4. Preuves et recette croisée
- Un changement d'interface, de format de projet ou de paquet est vérifié par quelqu'un de l'autre OS, au même SHA.
- Une compilation ou un essai sur Mac ne prouve rien pour Windows, et inversement : un résultat manquant reste « en attente ».
- Une fonction a cinq moments distincts : écrite, intégrée (dans `main`), construite, installée, reçue. On les note séparément.

## 5. Revenir en arrière
- Sur une branche partagée : `git revert`, jamais de réécriture d'historique.
- Avant une intégration ou une migration : sauvegarde du poste (protocole de conservation L00, apporté par la PR #57 dans `collab/mission-majeure/`).
- Une installation de test se fait à côté de l'installation utilisée, jamais à sa place ; la version précédente est gardée.

## 6. Diagnostic : `session doctor`
Outils (git, gh, SDK .NET 8, Claude Code), remote, verrous orphelins (`doctor --lever-verrou` lève seulement un verrou dont le processus est mort),
fichiers de l'IA comparés aux empreintes de `tools/telecharger_ia.*` (absent ou empreinte fausse, distingués).
L'état de chaque poste (dernier relevé, dernier SHA validé, journal) est hors du dépôt : `~/Library/Application Support/Virex-session` (Mac),
`%LOCALAPPDATA%\Virex-session` (Windows).

## 7. Protection de `main` (proposition, décision de Thomas)
PR obligatoire, une relecture par quelqu'un d'autre que l'auteur, contrôle « coeur » (CI Linux) obligatoire, pas de push forcé ni de suppression.
À activer seulement après vérification des droits et du forfait GitHub du dépôt privé.

## 8. Activer le hook de début de séance
Avant d'activer : sur le Mac et les deux PC, relever `claude --version` ; lancer `doctor` (qui compile l'outil hors du dépôt), `start`,
`finish` sans publier ; puis lancer à la main la commande du hook depuis un chemin avec espaces, avec et sans outil compilé :
sortie courte, code 0, aucune compilation, aucune écriture, aucun réseau. Sous Windows, vérifier que le hook (Git Bash) retrouve l'outil
compilé par `tools\session.ps1 doctor` (même dossier `%LOCALAPPDATA%\Virex-session`, même empreinte des sources).
Ensuite seulement : copier le bloc `hooks` de `.claude/settings.exemple.json` dans `.claude/settings.json`, en un commit séparé.

## 9. Ce qui reste une décision humaine
Publier une release, supprimer une branche, changer les accès ou la protection de `main`, migrer des données sans retour possible.
