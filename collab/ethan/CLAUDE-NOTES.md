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

- Schémas électriques (issue 6) : bâtis sur `enzo/cartouches`, car la section Schémas Windows n'est pas sur `main`. PR 7 à fusionner après celles de Thomas et d'Enzo.
- Schémas électriques : valeurs par défaut des circuits = hypothèses affichées, à faire valider par Thomas.

## Repères schémas électriques
- Tout le calcul est dans `core/Elec.cs` (`generer`, `compute`, `note`). L'interface ne fait que dessiner (`ElecDraw.cs`).
- Contrôle du dessin : `CalculLibre.exe --snapshot <dossier> elec-` (PNG et PDF des 3 exemples).
- Si l'app est ouverte, la compilation Release échoue (fichier bloqué) : fermer l'app ou compiler en Debug.

- Câblage de chaufferie : `core/ElecCablage.cs` part d'un `Schema` P&ID. Ajouter un appareil à câbler = une ligne dans `Cablage.Regle`.
- Ordre de fusion : PR 4 (Thomas), branches d'Enzo, puis PR 7, puis PR 8.

## À faire
- Faire valider par Thomas : valeurs par défaut des circuits, câbles conseillés, câblage de l'aquastat.
- Schémas électriques : enregistrement dans un projet, cartouche, export DXF, thermostats d'ambiance.
- Une branche `ethan/<sujet>` et une PR par sujet. Les calculs se corrigent uniquement dans `core/`.

## Repères panneaux solaires (PR 18)
- Données de carte générées par `tools/carte/*.ps1` (Natural Earth, IGN, PVGIS) dans `core/donnees/` ; lecture dans `CarteSolaire.cs`.
- Services en ligne, sans clé : BAN et BD TOPO (IGN), Photon, Nominatim et API OpenStreetMap (bâtiments ; Overpass souvent saturé, en secours), photos par pays dans `AdresseSolaire.photoPays`.
- Contrôle en image : `--snapshot <dossier> ecl-carte`, `ecl-3d`, `ecl-soleil`, `ecl-maison` (ce dernier utilise Internet).
- Photos nettes partout (Esri World Imagery) : conditions d'utilisation à vérifier avant de l'ajouter ; décision à prendre avec Thomas et Enzo.
- Si l'app d'Ethan est ouverte, la compilation Release échoue : compiler à part avec `-o` dans un dossier temporaire pour les essais.
