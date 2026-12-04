# Recette Windows L03/L04 — compte rendu pour Thomas (04/12/2026)

Poste Windows d'Ethan, sans Codex. Données d'essai isolées (`APPDATA`/`LOCALAPPDATA` redirigés vers un dossier d'essai) : le profil habituel et l'app installée n'ont pas été touchés.

## Candidat
- Point confirmé : PR 81, `71f3eda` (contient `c2b5e53`, vérifié par `git merge-base`).
- Successeur trouvé : PR 82, `c7536f5` (`thomas/l04-v17`, base `thomas/l03-echange`). Descend de `71f3eda`, un seul commit en plus : V-17, refus d'une longueur de tronçon négative, 8 fichiers.
- **SHA récupéré : `c7536f5`.**
- **SHA final testé : `c7536f5` + `348b93f` (compilation) + option `--donnees`**, sur la branche locale `ethan/recette-l04`, non poussée.

## Erreur reproduite et corrigée
- **L'app WinUI ne compile pas** sur `71f3eda` ni sur `c7536f5` : `ProjectsView.cs(443)` donne l'erreur CS0136, car la variable `k` est déclarée deux fois. L'erreur vient de `8b0c5ac`.
- Le correctif renomme la boucle en `kr`, sur la branche `ethan/fix-projectsview-k`, depuis `71f3eda`. PR brouillon vers `thomas/l03-echange` (le lien est dans la PR).
- Aucun ancien exécutable n'a été utilisé.

## Exécutable réellement lancé
`windows\Virex.Windows\bin\Release\net8.0-windows10.0.19041.0\win-x64\Virex.exe`, compilé à partir de `c7536f5` + correctif.
- Lancé en mode banc d'essai : `--essai-donnees`.
- Lancé aussi en interface, sur un profil isolé.

## Résultats
| Parcours | Résultat | Comment |
|---|---|---|
| `dotnet test core.tests` | réussi | 674 sur 674 |
| Compilation WinUI | échec, puis réussi | échec sur le candidat, réussie avec le correctif |
| Banc des données dans l'app WinUI (`--essai-donnees`) | réussi | 124 contrôles conformes, journal : `essai-donnees-winui.txt` |
| Homonymes distingués (affaires, plans) | réussi | automatisé |
| Récupération après erreur (V-01, écriture refusée) | réussi | automatisé |
| Corbeilles affaires, plans et calculs, puis restauration | réussi | automatisé |
| Duplication sans les PDF de l'original | réussi, sauf un chemin | « variante » et « projet dupliqué » vérifiés ; le 3e chemin, côté interface, n'a pas d'essai propre |
| PDF historique et indice intacts après modification | réussi | automatisé, à l'octet près |
| Témoin d'humidité 0,008 kg/kg → 8 g d'eau/kg d'air sec | réussi | `HumiditeAbsolueTests` |
| Fichier du Mac `aller-mac.virex-affaire.json` importé | réussi | automatisé : note émise jointe, indice C non émis |
| Réexport vers le Mac | réussi | identique, hors date et application : `retour-windows.virex-affaire.json` |
| Second import refusé sans perte | réussi | automatisé |
| Import dans l'**interface Windows** (`--donnees`, dossier d'essai) | réussi | affaire, 1 plan, 2 calculs (indices A et C) affichés |
| Calcul et plan ouverts dans l'interface | réussi | « Vase réseau » à l'indice C (35 L, conforme) ; le plan s'ouvre, rattaché à l'affaire |
| Second import dans l'interface | réussi | « Import refusé : cette affaire est déjà dans Virex… Rien n'est importé. » ; l'affaire reste entière |
| Réexport depuis l'interface | réussi | `retour-windows-ui.virex-affaire.json`, identique au fichier du Mac hors date et application |
| Empreintes des PDF | réussi | vérifiées à l'import (un PDF altéré est refusé) ; les 2 notes sont réarchivées dans le dossier d'essai |
| Carte PV au pavé tactile | non testé | geste matériel, à faire par Ethan |
| Démarrage automatique | non activé sur ce candidat | seulement `.claude/settings.exemple.json`, pas de `settings.json` |

## Constat sur ce poste (pas un bug de Virex)
Lancé dans `Documents`, `Virex.exe --essai-donnees` s'arrête en silence (code 0) sur un `File.Delete`. Lancé hors de `Documents`, il passe en entier, avec le même binaire et le même code. C'est probablement une protection de dossiers de Windows ou un antivirus de ce poste.

## Profil isolé : option `--donnees` ajoutée
Windows ne tient pas compte de la variable `APPDATA` pour `GetFolderPath(ApplicationData)`. Un premier lancement « isolé » a donc ouvert le vrai profil ; je l'ai fermé aussitôt, sans rien y faire, et `donnees.json` est intact (03/12, inchangé).
Correctif dans cette PR : `Virex.exe --donnees <dossier>` fait travailler l'app dans ce dossier, sans reprise des anciennes données et avec un cache d'images séparé. Sans l'option, rien ne change. Tous les essais d'interface ci-dessus ont été faits ainsi ; le vrai profil n'a pas été modifié.

## Geste restant (Ethan)
Lancer `Virex.exe --donnees <dossier d'essai>`, ouvrir une page avec la carte PV, puis pincer pour zoomer et glisser à deux doigts pour déplacer.
La retouche tactile est dans le candidat : commit `7c9b44f` (pincement, deux doigts, manipulations dans `CarteSolaireView.cs`).

## Si la session est interrompue
- Branches : `ethan/recette-l04` (locale, avec des traces de diagnostic, à ne pas pousser) et `ethan/fix-projectsview-k` (PR 85).
- Dernier test exécuté : import, refus du second import et réexport dans l'interface, tous conformes.
- Prochaine action : le geste sur le pavé tactile.
