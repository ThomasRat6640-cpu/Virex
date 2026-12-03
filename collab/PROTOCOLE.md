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
Commande : `tools/session.sh start` (Mac) ou `powershell -File tools\session.ps1 start` (Windows). Le hook de Claude Code lance tout seul `start --court` : lecture locale seulement, sans réseau ni écriture.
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
1. **Constater** : diff par rapport à la base de la PR, index, nouveaux fichiers ; chaque fichier rangé par zone (cœur, Mac, Windows, collab, outils).
2. **Contrôler selon l'impact** : cœur → `dotnet test core.tests` ; Mac → build Swift + selftest ; Windows → build `-r win-x64` + `--snapshot`. Noter commande, poste, SHA, résultat.
3. **Noter** : `collab/<prénom>/CONVERSATIONS.md`, ligne du `collab/TABLEAU.md` (branche, base, SHA testé, preuve, prochain responsable).
4. **Partager** (seulement avec `--publier`, jamais par le hook) : push de la branche de sujet, PR créée ou mise à jour sans doublon, base explicite.
   Hors ligne : rien n'est perdu, le partage est noté « en attente ».
5. Le marqueur « dernier SHA validé » n'avance qu'après réussite. Relancer `finish` ne crée ni doublon de PR ni double commit.

## 4. Preuves et recette croisée
- Un changement d'interface, de format de projet ou de paquet est vérifié par quelqu'un de l'autre OS, au même SHA.
- Une compilation ou un essai sur Mac ne prouve rien pour Windows, et inversement : un résultat manquant reste « en attente ».
- Une fonction a cinq moments distincts : écrite, intégrée (dans `main`), construite, installée, reçue. On les note séparément.

## 5. Revenir en arrière
- Sur une branche partagée : `git revert`, jamais de réécriture d'historique.
- Avant une intégration ou une migration : sauvegarde du poste (`collab/mission-majeure/L00-PROTOCOLE-CONSERVATION.md`).
- Une installation de test se fait à côté de l'installation utilisée, jamais à sa place ; la version précédente est gardée.

## 6. Diagnostic : `session doctor`
Outils (git, gh, SDK .NET 8, Claude Code), remote, verrous orphelins (`doctor --lever-verrou` lève seulement un verrou dont le processus est mort),
fichiers de l'IA comparés aux empreintes de `tools/telecharger_ia.*` (absent ou empreinte fausse, distingués).
L'état de chaque poste (dernier relevé, dernier SHA validé, journal) est hors du dépôt : `~/Library/Application Support/Virex-session` (Mac),
`%LOCALAPPDATA%\Virex-session` (Windows).

## 7. Protection de `main` (proposition, décision de Thomas)
PR obligatoire, une relecture par quelqu'un d'autre que l'auteur, contrôle « coeur » (CI Linux) obligatoire, pas de push forcé ni de suppression.
À activer seulement après vérification des droits et du forfait GitHub du dépôt privé.

## 8. Ce qui reste une décision humaine
Publier une release, supprimer une branche, changer les accès ou la protection de `main`, migrer des données sans retour possible.
