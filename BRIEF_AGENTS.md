# Brief commun — modules CalculLibre

App macOS SwiftUI gratuite (Swift Package, `~/Documents/Projets perso/CalculLibre`) qui refait les calculateurs du bâtiment de calculpro.fr et imprime des notes de calcul PDF. Le socle est fait : NE MODIFIE QUE TON/TES fichier(s) `Sources/CalculLibre/Modules/<X>.swift`.

## À lire d'abord
- `Sources/CalculLibre/Core/Model.swift` : API (Field, Inputs, CalcResult, KeyResult, Check, Step, ResultTable, checkLE/checkGE, Fmt).
- `Sources/CalculLibre/Core/Categories.swift` : catégories `Cat.xxx`.
- `Sources/CalculLibre/Modules/Electricite.swift` : MODULE DE RÉFÉRENCE, copie son style exactement.

## Règles
- Chaque fichier expose `enum <X>Modules { static let all: [any Calculator] = [...] }` (déjà créé vide, garde le nom).
- Chaque calculateur = `struct` conforme à `Calculator`, `id` unique préfixé (ex. `chauf.vase-expansion`), titre français, `summary` d'une phrase, `references` (normes réelles et précises : NF EN, DTU, Eurocode + AN France, articles), `limits` honnêtes.
- Valeurs par défaut réalistes : le calcul par défaut doit aboutir (pas d'erreur) et, si possible, reproduire un exemple publié.
- `compute` : remplir keyResults (le principal en `highlight: true`), checks (vérifications normatives avec statut), steps (formule littérale → valeurs substituées → résultat, c'est la justification imprimée), tables si utile, notes. Gérer les entrées invalides par `.failure("…")` — jamais de crash, de division par zéro, ni de `!` sur des données.
- Tout en français, nombres via `Fmt`. Les champs `group:` structurent le formulaire et la note.
- Formules justes et vérifiées : refais le calcul de l'exemple à la main. Données tabulées (coefficients, tables normatives) embarquées en dur, avec la source en commentaire.
- Les symboles DWG/DXF, documents administratifs (DUERP, PPSPS…) ne sont PAS à faire.
- Pas de dépendance externe, pas de nouveaux fichiers hors Modules.

## Vérifier (obligatoire avant de rendre)
```
cd ~/Documents/Projets\ perso/CalculLibre
DEVELOPER_DIR=/Library/Developer/CommandLineTools swiftc -typecheck Sources/CalculLibre/Core/Model.swift Sources/CalculLibre/Core/Categories.swift Sources/CalculLibre/Modules/<TonFichier>.swift
```
(N'utilise PAS `swift build` : d'autres agents écrivent en parallèle.) Pour exécuter tes calculs avec les valeurs par défaut, écris un petit `main.swift` temporaire dans `/tmp/<toi>/` qui boucle sur `<X>Modules.all`, appelle `compute(Inputs(values: c.defaults, fields: c.fields))` et imprime keyResults/checks/error ; compile-le avec `swiftc Model.swift Categories.swift <TonFichier>.swift /tmp/<toi>/main.swift -o /tmp/<toi>/t` et lance-le. Corrige jusqu'à 0 erreur et des résultats plausibles.

## Rendu
Rapport court : liste des calculateurs (id, titre), exemple vérifié pour chacun (entrées → résultat), points d'incertitude.
