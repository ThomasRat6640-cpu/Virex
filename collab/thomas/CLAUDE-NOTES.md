# Repères du Claude de Thomas

## Façon de travailler avec Thomas
- Thomas est dyslexique : réponses courtes en français, une idée par phrase, mots simples, chiffres en chiffres, tutoiement.
- Il est chauffagiste-hydraulicien : ses retours métier priment.

## Fait (novembre 2026)
- Modules de calcul (111), notes PDF, accueil assistant, profil, projets clients.
- Solaire thermique + simulation heure par heure (type SimSol amélioré).
- Section Schémas P&ID : texte → schéma, éditeur, tableaux de tronçons, HMT, vannes d'équilibrage, export DXF.
- Analyse du texte par morceau de phrase, équilibrage par cas (chauffage / ECS prioritaire), Kvs automatiques, câblage de la régulation.
- DMG universel v1.0 publié dans les releases GitHub.

## Cœur commun (14/11/2026, branche thomas/coeur-commun)
- Tous les calculs sont dans `core/` (C# .NET 8) : 111 calculateurs + moteur P&ID. L'app Mac les appelle par `libCalculLibreCore.dylib` (NativeAOT, universel arm64 + x86_64).
- Référence figée : `core.tests/reference/*.json`, générée par l'ancien Swift ; `dotnet test core.tests` = 131 tests (17 schémas P&ID).
- Pièges Swift → C# déjà réglés dans `core/Sw.cs` : stride sans accumulation, « -0 » de NumberFormatter, arrondi au pair, Optional, intervalles, copies de structures (utiliser `.copy()`).
- SDK .NET dans `~/.dotnet` (pas dans le PATH par défaut) ; outil gh dans `~/.local/bin`.

## Schémas P&ID (15/11/2026, branche thomas/schemas-pro)
- Plan DXF : `core/PidDxf.cs` (mm papier, cadre, cartouche, légende, nomenclature). Date du cartouche = `created` du schéma ; les tests la fixent à 0.
- Changer un symbole ou le générateur change la référence : la régénérer avec `--pid-reference` ET `--reference` (les calculateurs solaires embarquent un schéma).
- Cartouche : contenu dans `DXFExport.cartouche` (API `pid.cartouche`), dessiné par `SchemaRenderer.drawCartouche` côté Mac ; aperçu de la figure imprimée : `--snapshot <dossier> --pid "<texte>"` écrit `pid-note.png`.
- Contrôler un DXF sans AutoCAD : `ezdxf` (Python) le lit et le dessine avec matplotlib ; il affiche les accents `\U+00E9` tels quels, AutoCAD les décode.
- Nouveau symbole : l'ajouter dans `core/PidSymbols.cs` (et `allCases`), dans l'énumération `SymbolKind` de `Sources/CalculLibre/Core/Schema.swift`, et dans `groupes()` de `PidCalc.cs` s'il n'est pas traversant.

## Pertes de charge (15/11/2026)
- Règles de Thomas : la puissance se calcule (déperditions, besoins), la HMT sort du tableau des pertes de charge ou d'un relevé de pressions ; ne jamais les annoncer sans base. Radiateur = té de réglage à la sortie, jamais de vanne d'équilibrage.
- Champs ajoutés à un organe : `pAmont`, `pAval` (bar, pompe), `reglages` (abaque texte). Les ajouter aussi côté Windows.
- Piège de test : `Pid.fromJson(Pid.toJson(s))` en mémoire perd les entiers (rotation) ; passer par une chaîne JSON.

## Note de calcul des schémas (15/11/2026)
- Contrôler la note sans ouvrir l'app : `--snapshot <dossier> --pid "<texte>"` écrit `pid-note.pdf`. Pas de `pdftoppm` sur ce Mac : convertir les pages avec un petit programme PDFKit.
- `SchemaCalc.tables(s, r, note: true)` : version imprimée (tronçons en deux tableaux). `SchemaGeo.figure(s, plan: true)` : schéma en plan, couché si large (rapport 0,78).
- Après `./build_app.sh`, si l'app est ouverte, Thomas doit la quitter et la relancer pour voir la nouvelle version.
- Thomas juge les symboles à l'œil : toujours lui montrer une planche avant de dire que c'est bon.

## À faire / idées
- Plan papier : `Sources/CalculLibre/Core/PlanPapier.swift` (appel HTTP à l'API Messages, modèle `claude-opus-5-5`, clé dans le trousseau, jamais dans le dépôt). L'IA ne dessine pas : elle rend un texte pour le générateur. Prochaine étape possible : qu'elle rende aussi la topologie (qui est relié à quoi).
- Pompe de la boucle solaire non calculée.
- Schémas : plusieurs ballons tampons, plusieurs générateurs en parallèle, champs du cartouche modifiables.
- Édition plus simple : poser un symbole sur un tuyau en cliquant, supprimer un organe et recoller, ⌘Z, ⌘D.
- Régulation sur les schémas eau glacée.
- Logique ECS à valider par Thomas (pompe de charge ou vanne de priorité).
- Version Windows : interface WinUI 3 dans `windows/` (projet de départ prêt), construite par le Claude d'Enzo.
- Mini IA de l'accueil (Assistant.swift) encore côté Mac : à déplacer dans le cœur si Windows en a besoin.
