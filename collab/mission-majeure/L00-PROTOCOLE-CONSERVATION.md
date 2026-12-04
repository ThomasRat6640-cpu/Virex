# L00 · Protocole de conservation d'un poste

But : avant toute intégration (L01) ou migration (L03), chaque poste garde une copie restaurable de tout son travail,
et on a vérifié qu'elle se restaure. Un poste non inventorié : aucune opération sur son travail.

## Règles
- Lecture seule sur le dépôt : pas de `fetch`, `reset`, `stash`, `checkout`, `clean`, ni de suppression de branche pendant l'inventaire.
  Toute mutation de référence inévitable est notée dans la passation (commande, heure, effet constaté).
- La sauvegarde reste privée, sur le poste, hors Git : dossier `Virex-sauvegardes/<date>-L00/`, accès au seul utilisateur.
- Pas de copie des modèles d'IA (3,4 Go) : leur empreinte suffit, comparée à celle de `tools/telecharger_ia.*`.
- Les données de l'app (projets, affaires, profil) sont copiées telles quelles, sans les lire ni les transmettre.
- On ne transmet à l'équipe qu'un résumé : chemins abrégés, aucun contenu d'affaire.

## Ce qu'on garde
| Élément | Forme |
|---|---|
| Toutes les références (branches, distantes, tags, stash) | `git bundle create … --all`, puis `git bundle verify` |
| Commit hors de toute branche (HEAD détachée, copie de build) | ref temporaire, bundle de cette ref, puis ref retirée |
| Commits orphelins (`git fsck --unreachable`, par exemple un ancien `stash pop`) | dépôt nu temporaire qui emprunte les objets (`objects/info/alternates`), une ref par commit, bundle : aucune ref créée dans le dépôt |
| Pour chaque worktree | `HEAD`, `status --porcelain=v2`, `diff --cached --binary` (index), `diff --binary` (fichiers), copie du fichier d'index, copie octet par octet des non suivis et des fichiers suivis présents (listes `ls-files -z`) |
| Hors Git | empreintes de `ia/`, des exécutables construits, installés et lancés, des paquets `dist/` ; copie des données de l'app |
| Manifeste | `SHA256SUMS.txt` calculé en dernier, sans s'inclure, puis contrôlé |

## Vérifier la restauration (obligatoire)
1. Dépôt nu vierge, alimenté par le seul bundle : `git init --bare`, `git fetch <bundle> '+refs/*:refs/*'`.
2. Les références restaurées sont identiques à la liste relevée ; `git fsck --no-dangling` sans erreur.
3. Un commit témoin de chaque auteur se relit (auteur, date, message).
4. Un changement local témoin : worktree recréé sur le `HEAD` sauvé, puis dans cet ordre : `git apply --cached index.diff`
   (le contenu indexé n'est pas dans le bundle : recopier l'index seul donne « unable to read sha1 file »), `git checkout-index -a -f`,
   `git apply --binary worktree.diff`, copies octet par octet remises en place, enfin copie du fichier d'index ;
   empreintes des fichiers et `git status --porcelain=v2` identiques à l'original.
   Windows : avec `core.autocrlf=true`, un fichier en LF revient en CRLF au checkout ; seule la copie octet par octet le rend à l'identique.

## Par poste
- **Mac (Thomas)** : fait le 2026-12-03, voir `L00-INVENTAIRE-MAC.md`.
- **Windows (Enzo, Ethan)** : `powershell -ExecutionPolicy Bypass -File collab\mission-majeure\outils\inventaire-poste.ps1 -Depot <dossier du dépôt>`.
  Le script fait les points 1 et 2 ci-dessus et écrit `resume.txt`, à envoyer à Thomas. Les points 3 et 4 se font ensuite avec Claude Code.
  Premier lancement : à valider sur un des deux PC avant l'autre (script rédigé sur Mac, jamais exécuté sous Windows).
  v3 du script (2026-12-04) : essayée sous Windows sur un dépôt témoin (fichier modifié, indexé, supprimé, stash, commit non poussé,
  binaire, nom accentué, commits orphelins) : restauration à l'identique.
