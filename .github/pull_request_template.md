## Quoi et pourquoi
<!-- Une phrase par intention. Lot de la mission (L00 à L09) et identifiants du registre si connus. -->

## Origine et attribution
- Auteur(s) d'origine et commits repris :
- Base de la PR (branche et SHA) :

## Capacités de l'utilisateur
<!-- Si une autre version de la fonction existe (PR, branche) : ce que chacune permet, ce que celle-ci garde, captures comparables. Prise de sujet : #… -->

## Zones touchées
<!-- Coller la sortie de `tools/session.sh finish --base <branche>` (ou tools\session.ps1 sous Windows). -->
- [ ] cœur  - [ ] Mac  - [ ] Windows  - [ ] collab  - [ ] outils

## Contrôles (commande, poste, SHA, résultat)
| Contrôle | Poste | SHA | Résultat |
|---|---|---|---|
| `dotnet test core.tests -c Release` | | | |
| App Mac : build + selftest | | | |
| App Windows : build `-r win-x64` + `--snapshot` | | | |

Un contrôle manquant reste « en attente » ; un essai sur un OS ne vaut pas pour l'autre.

## Registre des fonctions
- [ ] `collab/fonctions.json` mis à jour (état Mac et Windows, SHA, preuve)

## Ce qui reste
<!-- Recette de l'autre OS, décision humaine, limite connue. -->
