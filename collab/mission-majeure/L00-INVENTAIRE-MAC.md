# L00 · Inventaire restaurable des contributions (poste Mac de Thomas)

Relevé du 2026-12-03, 07:18 à 07:40 (+0100), par Claude Code. Lecture seule sur les dépôts ; seules écritures : la sauvegarde privée et ce dossier de suivi.
Sauvegarde privée (hors Git, droits 700) : `~/Virex-sauvegardes/2026-12-03-L00/` · 72 fichiers, 162 Mo · manifeste `SHA256SUMS.txt` à sa racine (empreinte du manifeste : bd473ee10d32bfaf80d8f0900771f7d5a384417b8d21bae8d07ac31024596429 ; `shasum -a 256 -c SHA256SUMS.txt` : 72 OK).
`dist/Virex-1.2.dmg` : b8a71032f35a420ad29fb92ba60515b31934a5a40215c008ffdfec6a03e510a2.

## 1. Écart avec les audits du 2 décembre

| Point | Audit (2/12) | Relevé (3/12) | Écart |
|---|---|---|---|
| 33 branches distantes | pointes de `branches.tsv` | `git fetch --prune` puis comparaison des 33 pointes | aucun |
| 15 PR ouvertes (#31-#38, #48, #50-#56) | `pr.json` | `gh pr list` : mêmes numéros, mêmes pointes | aucun |
| `main` local et distant | 4032108 | 4032108 | aucun |
| 6 worktrees Claude | `worktrees.json` | mêmes HEAD, mêmes fichiers modifiés et non suivis | aucun ; + le worktree de cette mission (propre, = main) |
| Copie de build `/private/tmp/Virex-preview-build` (copie de build temporaire) | 5e5ae4f | 5e5ae4f, propre | encore là, **dossier temporaire** |
| App installée `~/Applications/Virex.app` | binaire 454899…dad6, dylib fe645c…9ae5 | identiques | aucun |
| Clones `~/Virex` et `~/Virex-bot` | **non relevés** | trouvés, propres | nouveaux dans l'inventaire |
| Stashes | aucun signalé | aucun (`git stash list` vide dans les 4 dépôts) | aucun |

Conclusion : les audits restent valables sur ce poste pour Git. Rien n'a bougé sur GitHub depuis le 2/12.

## 2. Travail présent uniquement sur ce poste (à risque avant L00)

| Témoin | Où | Pourquoi c'est à risque | Protégé par |
|---|---|---|---|
| **5e5ae4f** « Temporary build merge » (fusion de 0aa413b et 457bf65), source de l'app installée | `/private/tmp/Virex-preview-build` (copie de build temporaire), HEAD détachée | n'existe que dans `/private/tmp`, vidable au redémarrage ; absent du dépôt principal | `bundles/virex-preview-build.bundle` (ref `refs/sauvegarde/preview-5e5ae4f`) |
| **0aa413b** « Maquette : toit décidé par volume… » (5 fichiers, +74/−30, dont `core/MaquetteSimple.cs` et son test) | branche locale `claude/virex-update-mac-e45736`, un commit devant `thomas/virex-reunion` | jamais poussé | `bundles/virex-depot-principal.bundle` |
| Modifications DJU non commitées (7 fichiers suivis + `core/Climat/Detail.cs`) | worktree `virex-dju-module-99063d` | non commité | `worktrees/virex-dju-module-99063d/` (index, diff, non suivis) |
| `AGENTS.md`, deux variantes non suivies | `main` et `nice-bell` (a94a68…) ; `dju-module`, `maj-complete`, `update-mac` (5c0b8e…, + section Climat/DJU et nouveau slogan du 30/11) | non suivi | archives `non-suivis.tar` de chaque worktree |
| `collab/thomas/PROPRETE 2.md` | `main` | non suivi ; **diffère** de `PROPRETE.md` (version courte : il lui manque la section « Refonte du dessin ») | `worktrees/main-CalculLibre/non-suivis.tar` |
| 10 images `… 2.png` de la schémathèque | `main` | non suivies ; octet pour octet identiques aux originaux suivis (doublons du Finder) | idem |

Constat sur le DJU local : 6 des 7 fichiers modifiés et `Detail.cs` sont **identiques** à `thomas/virex-reunion` et `enzo/ecran-dju`. Seul `Sources/Virex/UI/App.swift` diffère (+3/−8 côté local) : la branche a évolué depuis. Le travail DJU est donc intégré dans la PR #54, à confirmer en L01 pour `App.swift`.

## 3. Inventaire par dépôt et worktree (poste de Thomas)

| Emplacement | Branche | HEAD | Non poussé | Suivis modifiés | Non suivis |
|---|---|---|---|---|---|
| `…/CalculLibre` (principal) | main | 4032108 | 0 | 0 | 12 (`AGENTS.md`, `PROPRETE 2.md`, 10 png) |
| `worktrees/nice-bell-b602be` | thomas/plans-familles | 457bf65 | 0 | 0 | `AGENTS.md`, lien `ia` → `…/CalculLibre/ia` |
| `worktrees/virex-dju-module-99063d` | claude/virex-dju-module-99063d | a3b74b4 | 0 | 7 | `AGENTS.md`, `core/Climat/Detail.cs` |
| `worktrees/virex-maj-complete-a6d6a2` | claude/virex-maj-complete-a6d6a2 | cb11917 (2 derrière virex-reunion) | 0 | 0 | `AGENTS.md` |
| `worktrees/virex-update-mac-e45736` | claude/virex-update-mac-e45736 | 0aa413b | **1** | 0 | `AGENTS.md` |
| `worktrees/virex-major-update-7f326a` (mission) | claude/virex-major-update-7f326a | 4032108 | 0 | 0 | 0 |
| `~/Virex` | main | 0e90e12 (contenu dans virex-reunion) | 0 | 0 | 0 · dernier changement 20/11 |
| `~/Virex-bot` | main | 4032108 | 0 | 0 | 0 · dernier changement 20/11 |
| `/private/tmp/Virex-preview-build` (copie de build temporaire) | HEAD détachée | 5e5ae4f | **1** (absent du dépôt principal) | 0 | 0 |

Branches locales : 26 dans le dépôt principal, toutes poussées sauf `claude/virex-update-mac-e45736`. Tag : `v1.0` (efedba4).

## 4. Hors Git (empreintes seulement, rien de copié)

| Élément | Empreinte SHA-256 | Constat |
|---|---|---|
| `ia/modele.gguf` (2,74 Go) | 00fe79…11a4 | = attendu par `tools/telecharger_ia.sh` ; mêmes octets dans l'app installée et dans 2 worktrees |
| `ia/vision.gguf` (672 Mo) | cd88ed…f864 | = attendu ; identique dans l'app |
| `ia/llama-macos-arm64.tar.gz`, `…-x64.tar.gz` | 82b00a…de75, 25320d…de56 | = attendu |
| App installée : `Virex` / `libVirexCore.dylib` | 454899…dad6 / fe645c…9ae5 | = audit ; construite depuis 5e5ae4f |
| `dist/CalculLibre-1.0.dmg`, `1.1.dmg`, `Virex-1.2.dmg` | voir `hors-git/ia-et-dmg.sha256` | anciennes distributions conservées |

**Écart de version (V-14)** : l'app installée annonce `CFBundleShortVersionString = 1.0` et `CFBundleVersion = 1.0`, alors que le dernier DMG produit s'appelle 1.2 et que le binaire vient d'un commit temporaire. La version affichée ne permet pas de savoir quel code tourne.

## 5. Preuves de restauration (copie vierge)

Copie vierge : dépôt nu dans le scratchpad de session, alimenté uniquement par les bundles, puis worktrees recréés depuis les sauvegardes.

| Contrôle | Résultat |
|---|---|
| `git bundle verify` des 4 bundles | OK × 4 |
| 61 références du dépôt principal (branches, remotes, tag) | identiques à `refs/depot-principal.refs` |
| `git fsck --no-dangling` | aucune erreur |
| Commit témoin **Thomas** : 0aa413b, 5e5ae4f, abe87d2 | restaurés, auteur « Thomas » |
| Commit témoin **Enzo** : 11e76e8 (DJU Windows), 681cd36 (accueil IA), 7f514ef (éditeur P&ID) | restaurés, auteur « RumblEnzo » |
| Commit témoin **Ethan** : 8d2537c (PV, ombrière), 78c04c4 (Windows semaine) | restaurés, auteur « Ethan DILLY » |
| Clones `~/Virex` et `~/Virex-bot` | `main` restauré au même SHA |
| Changement local témoin (DJU, 7 suivis modifiés + 2 non suivis) | empreintes des 9 fichiers identiques ; `git status --porcelain=v2` identique (index compris) |
| Autres worktrees (main, nice-bell, update-mac, maj-complete) | empreintes et statut identiques |

Limite : les témoins Enzo et Ethan sont leurs commits **poussés**. Leur travail local éventuel n'est pas couvert.

## 6. Postes encore à inventorier (aucune opération sur leur travail avant)

| Poste | Accès | À protéger avant toute intégration | Outil |
|---|---|---|---|
| PC d'Enzo (Windows) | aucun depuis ce Mac | branches locales non poussées, stashes, modifications non commitées, `ia/` (moteur-win-x64), Virex.exe construit et installé, données `%AppData%\Virex` (projets, profil, cartouches) | `suivi/outils/inventaire-poste.ps1` (non testé sous Windows) |
| PC d'Ethan (Windows) | aucun depuis ce Mac | idem, plus les données PV, ombrière et tarifs | idem |
| Données de l'app Mac | accessible | **fait** : `~/Library/Application Support/Virex` (donnees.json, donnees-copie.json, 2 caches climat ; 1 affaire, 49 schémas, 6 récents, lieu maison) et ancien magasin `…/CalculLibre` (1 affaire, 22 schémas), plus 4 fichiers de préférences : copiés dans `hors-git/donnees-app-mac/`, 6 fichiers identiques par empreinte, app fermée pendant la copie. Contenu non lu (données d'affaire). | — |

Tant que ces inventaires ne sont pas faits, L01 se limite aux commits poussés et aux témoins listés ici.
