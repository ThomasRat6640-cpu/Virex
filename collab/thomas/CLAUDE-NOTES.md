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
- Référence figée : `core.tests/reference/*.json`, générée par l'ancien Swift ; `dotnet test core.tests` = 128 tests.
- Pièges Swift → C# déjà réglés dans `core/Sw.cs` : stride sans accumulation, « -0 » de NumberFormatter, arrondi au pair, Optional, intervalles, copies de structures (utiliser `.copy()`).
- SDK .NET dans `~/.dotnet` (pas dans le PATH par défaut) ; outil gh dans `~/.local/bin`.

## À faire / idées
- Édition plus simple : poser un symbole sur un tuyau en cliquant, supprimer un organe et recoller, ⌘Z, ⌘D.
- Régulation sur les schémas eau glacée.
- Logique ECS à valider par Thomas (pompe de charge ou vanne de priorité).
- Version Windows : interface WinUI 3 dans `windows/` (projet de départ prêt), construite par le Claude d'Enzo.
- Mini IA de l'accueil (Assistant.swift) encore côté Mac : à déplacer dans le cœur si Windows en a besoin.
