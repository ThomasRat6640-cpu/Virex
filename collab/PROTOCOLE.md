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
Commande : `tools/session.sh start` (Mac) ou `powershell -ExecutionPolicy Bypass -File tools\session.ps1 start` (Windows).
`start --ouverture` est la forme lancée à l'ouverture d'une séance par le hook de Claude Code (délais courts, ne bloque jamais). Le hook est
fourni en exemple dans `.claude/settings.exemple.json` et ne sera activé (dans `.claude/settings.json`) qu'après la recette sur les trois postes (§ 8).
`start --court` reste la lecture locale seule (ni réseau ni écriture).
1. **Constater** : dépôt, remote attendu (`Virex.git`), branche, HEAD, worktrees, fichiers indexés, modifiés, non suivis, fusion ou rebase en cours.
   Un worktree dans un état intermédiaire est laissé tel quel à son auteur.
2. **Verrou** : une seule séance à la fois par dépôt et par poste. Un verrou orphelin se lève avec `doctor`, jamais en silence.
3. **Récupérer** : `git fetch` sans suppression de références. Sans réseau : on le dit, avec la date du dernier relevé, et on continue.
4. **Comparer** : base commune avec `main` ; ce qui a changé depuis le dernier SHA validé **de ce poste** (distinct du dernier relevé réussi) ; qui travaille sur quoi (sujets pris, PR ouvertes par personne, dernières branches poussées). GitHub non lu : « état des autres postes inconnu », jamais « rien ».
   Première séance sur ce poste : comparaison avec `main`, et on l'écrit.
5. **Actualiser** (seulement avec `--actualiser`) : `main` avance en avance rapide, seulement si c'est la branche courante, qu'elle est propre,
   en retard et pas en avance, et que le relevé vient de réussir. Sinon rien ne bouge. Par défaut, `start` ne modifie aucune branche.
6. **Résumer** : SHA d'avant et d'après, nouveautés, PR, travail local, ce qui reste à vérifier sur l'autre OS.

À l'ouverture (`--ouverture`), un **contrôle de démarrage** porte sur le dernier état intégré (`origin/main`) : sources copiées hors du dépôt,
tests du cœur lancés en fond, résultat gardé par SHA et environnement (`session verifier` pour le lancer ou le relire). Il ne compile pas
encore les apps natives et n'installe rien.

## 2 bis. Avant toute nouvelle tâche, même en séance ouverte : `session tache`
1. `session tache "rotation des ombrières"` : relève GitHub à nouveau et cherche dans les sujets pris, les PR, les issues, le registre des fonctions, le tableau et les commits de toutes les branches.
2. Si c'est libre : `session tache "…" --prendre --auteur <prénom>` crée l'issue « [prise] sujet · prénom · branche », visible de tous, **avant de coder**.
3. Déjà pris (code 7) : on ne recommence pas. On propose en commentaire de tester, relire, ou prendre une partie distincte.
4. Travail proche (code 8) : l'ouvrir et le lire ; pour réserver quand même, dire la différence avec `--distinct "…"`.
5. Deux prises en même temps : le plus petit numéro d'issue garde le sujet, l'autre se referme seule.
6. GitHub injoignable (code 4) : rien n'est réservé ; on peut travailler en local, on prend le sujet avant de partager.
7. PR ouverte ou sujet abandonné : `session tache --rendre <numéro> --auteur <prénom>`.
La recherche porte sur les mots : un même besoin dit autrement peut échapper. Lire aussi la liste de `start`.

## 2 ter. Deux versions d'une même fonction : ne rien perdre en fusionnant
1. Lister ce que **l'utilisateur** peut faire dans chaque version (voir, saisir, déplacer, tourner, exporter, rouvrir…), pas les fichiers.
2. Le candidat commun garde l'union. Une capacité retirée ne l'est que par décision écrite (qui, quand, pourquoi).
3. Interface : captures comparables (même projet fictif, même écran) et parcours complet rejoué sur le candidat, par OS concerné.
4. Un travail inachevé reste sur sa branche. On garde les commits d'origine (fusion, pas recopie) ; marche arrière par `git revert`.
5. La comparaison s'écrit dans `collab/comparaisons/<date>-<sujet>.md` ou dans la PR.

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
avec `--court` : code 0, aucune compilation, aucune écriture, aucun réseau ; avec `--ouverture` : code 0, aucune branche ni aucun fichier du dépôt modifié. Sous Windows, vérifier que le hook (Git Bash) retrouve l'outil
compilé par `tools\session.ps1 doctor` (même dossier `%LOCALAPPDATA%\Virex-session`, même empreinte des sources).
Ensuite seulement : copier le bloc `hooks` de `.claude/settings.exemple.json` dans `.claude/settings.json`, en un commit séparé.

## 9. Ce qui reste une décision humaine
Publier une release, supprimer une branche, changer les accès ou la protection de `main`, migrer des données sans retour possible.
