# Repères techniques Windows

- Lancer : `windows/CalculLibre.Windows/bin/Release/net8.0-windows10.0.19041.0/win-x64/CalculLibre.exe`.
- `--snapshot <dossier> [préfixe]` : rend dessins et pages PDF en PNG, écrit `snapshot.txt` (« JAUGE INCOHÉRENTE » si une jauge contredit le statut).
- Dessins : `Sk.cs` (repère y vers le haut, rejoue en PDF), `FigureDraw.cs`, `PsychroDraw.cs`, `PidDraw.cs`.
- Notes PDF : `NotePdf.cs` (`NoteContext` avec cartouche, `WritePlan` A3 paysage, colonne « Utilisation »).
- Données : `Store.cs` (`Donnees` : projets, récents, profil, entreprise, cartouches, favoris, cas types, `ModeTerrain`).
- Jauges (`Taux.cs`) : « ≤ L » → calculé/L ; « ≥ L » → L/calculé ; plage, « ou », « à » ou sans nombre → pas de jauge. 205 jauges, 38 sans.
- Mode terrain : `Store.D.ModeTerrain`, `Ui.Echelle` (×1,3), `Ui.AppliquerModeTerrain` (thème clair, tailles des contrôles),
  `MainWindow.rafraichir` redessine la page ; un calcul garde ses valeurs (`CalculatorView.Valeurs`).
- Mise à jour : `Maj.cs` ; installateur : `windows\make_installer.ps1` → `dist\CalculLibre-Setup-<version>.exe`.
- SDK Anthropic : `BetaMessageParam` est en lecture seule, utiliser `BetaUserMessageParam`.
- Tests d'interface : UIA depuis PowerShell ; mesurer des éléments visibles (hors écran → rectangle infini).
