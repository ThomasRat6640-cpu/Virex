# Ethan, Enzo : voir qui travaille sur quoi (5 minutes, GitHub suffit)

À donner tel quel à votre Claude, dans votre dossier Virex. L'outil n'est pas encore dans `main` : on le prend à côté, sans changer votre branche.
Il faut Git, GitHub CLI connecté (`gh auth status`) et le SDK .NET 8.

```powershell
git fetch origin
git worktree add --detach ..\Virex-outils origin/thomas/l02-visibilite
$virex = (Get-Location).Path
powershell -ExecutionPolicy Bypass -File ..\Virex-outils\tools\session.ps1 start --ouverture --depot $virex
```

Avant de coder :

```powershell
powershell -ExecutionPolicy Bypass -File ..\Virex-outils\tools\session.ps1 tache "votre sujet en quelques mots" --depot $virex
```
Libre : même commande avec `--prendre --auteur ethan` (ou `enzo`). Pris : on teste, on relit ou on prend une autre partie.

## À rapporter dans l'issue ou la PR de L02
1. La base commune affichée. 2. La liste « qui travaille sur quoi ». 3. La ligne « Travail local intact », et `git status` identique avant et après.
4. Le résultat du contrôle (relancer `start --ouverture` après quelques minutes). 5. Wi-Fi coupé : « état des autres postes inconnu ».
Attendu : « Je vois la base commune, je vois qui travaille sur quoi, et mon travail local est intact. »

N'activez pas encore le lancement automatique (`collab/PROTOCOLE.md` § 8) avant ces cinq points.
Mettre l'outil à jour : `git fetch origin` puis, dans `..\Virex-outils`, `git switch --detach origin/thomas/l02-visibilite`.
Retirer : `git worktree remove ..\Virex-outils`.
Le dépôt est visible publiquement en ce moment : données fictives seulement dans les titres de sujets.
