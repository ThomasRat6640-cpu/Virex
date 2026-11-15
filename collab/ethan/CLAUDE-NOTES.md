# Repères du Claude d'Ethan

## Façon de travailler avec Ethan
- Ethan DILLY, étudiant en Licence Pro TEFER. Compte GitHub : `ethandilly63-web`.
- Réponses en français simple : phrases courtes, une étape à la fois, tutoiement.
- Ethan préfère que Claude fasse les étapes techniques lui-même et lui explique le résultat.
- Il est sur Windows 11 : PowerShell, `winget`, chemins Windows. Les commandes Mac ne le concernent pas.

## Installation (15/11/2026)
- Outils installés avec `winget` : Git 2.56, GitHub CLI 2.104, SDK .NET 8.0.428.
- Dépôt copié dans `Documents\CalculLibre`.
- Après une installation par `winget`, le PATH n'est pas à jour dans le terminal déjà ouvert : rouvrir PowerShell.
- Sur `main` : la version Windows n'est encore que le projet de départ.
- La version Windows complète est sur `enzo/interface-windows`, puis `enzo/cartouches` (bâtie sur `thomas/schemas-pro`).
- Vérifié sur `enzo/cartouches` : `dotnet test core.tests` = 132 tests réussis ; l'app Windows compile et se lance.
- L'exécutable est dans `windows\CalculLibre.Windows\bin\Release\net8.0-windows10.0.19041.0\win-x64\CalculLibre.exe`.

## Décisions
- Le sujet d'Ethan n'est pas encore choisi : à voir avec Thomas et Enzo.
- Crédits : « Thomas RAT, Enzo DEMAILLY et Ethan DILLY » (demande de Thomas).

## À faire
- Choisir un premier sujet avec Thomas et Enzo, puis ouvrir une issue `[ethan]`.
- Une branche `ethan/<sujet>` et une PR par sujet. Les calculs se corrigent uniquement dans `core/`.
