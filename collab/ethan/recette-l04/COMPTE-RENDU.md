# Recette Windows L03/L04 — compte rendu pour Thomas (04/12/2026)

Poste Windows d'Ethan, sans Codex. Données d'essai isolées (`APPDATA`/`LOCALAPPDATA` redirigés vers un dossier d'essai) : le profil habituel et l'app installée n'ont pas été touchés.

## Candidat
- Point confirmé : PR 81, `71f3eda` (contient `c2b5e53`, vérifié par `git merge-base`).
- Successeur trouvé : PR 82, `c7536f5` (`thomas/l04-v17`, base `thomas/l03-echange`). Descend de `71f3eda`, un seul commit en plus : V-17, refus d'une longueur de tronçon négative, 8 fichiers.
- **SHA récupéré : `c7536f5`.**
- **SHA final testé : `c7536f5` + correctif `348b93f`**, sur la branche locale `ethan/recette-l04`, non poussée.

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
| Import, ouverture et réexport **dans l'interface** | non testé | l'accès à l'écran n'a pas été accordé (Ethan absent) |
| Carte PV au pavé tactile | non testé | geste matériel |
| Démarrage automatique | non activé sur ce candidat | seulement `.claude/settings.exemple.json`, pas de `settings.json` |

## Constat sur ce poste (pas un bug de Virex)
Lancé dans `Documents`, `Virex.exe --essai-donnees` s'arrête en silence (code 0) sur un `File.Delete`. Lancé hors de `Documents`, il passe en entier, avec le même binaire et le même code. C'est probablement une protection de dossiers de Windows ou un antivirus de ce poste. La version en console passe dans les deux dossiers.

## Gestes restant à faire (Ethan)
1. Lancer l'app sur le profil d'essai :
   `$env:APPDATA='C:\Users\<toi>\Documents\recette-l04\ui-appdata'; $env:LOCALAPPDATA='...\ui-local'; & '<worktree>\...\win-x64\Virex.exe'`
2. Dans l'interface, faire dans l'ordre :
   - Affaires → Importer `aller-mac.virex-affaire.json` ;
   - ouvrir les deux calculs et le plan ;
   - réimporter le même fichier : il doit être refusé ;
   - Exporter.
3. Carte PV : pincer pour zoomer, glisser à deux doigts pour déplacer.

## Si la session est interrompue
- Branches : `ethan/recette-l04` (locale, avec des traces de diagnostic, à ne pas pousser) et `ethan/fix-projectsview-k` (poussée).
- Dernier test exécuté : banc WinUI hors de `Documents`, 124 contrôles conformes.
- Prochaine action : les gestes en interface ci-dessus.
