# Séances d'Ethan avec son Claude

## 15/11/2026 — Arrivée sur le projet
- Demande : suivre le fichier d'arrivée donné par Thomas et tout installer.
- Fait :
  - Installation de Git, GitHub CLI et du SDK .NET 8 avec `winget`.
  - Connexion GitHub du compte `ethandilly63-web`, invitation de Thomas acceptée.
  - Dépôt copié dans `Documents\CalculLibre`.
  - Sur `enzo/cartouches` (version Windows la plus complète) : 132 tests du cœur réussis, app Windows compilée et lancée.
  - Branche `ethan/installation` : espace `collab/ethan/`, ligne d'Ethan dans `collab/TABLEAU.md`, nom « Ethan DILLY » ajouté aux crédits.
- Résultat : le poste d'Ethan est prêt.
- Suite : choisir un premier sujet avec Thomas et Enzo.

## 15/11/2026 — Section Schémas électriques (étape 1 : unifilaire de tableau)
- Demande : créer une section « schéma électrique » dans la section Schémas, si elle n'existe pas.
- Constat : elle n'existait sur aucune branche.
- Choix d'Ethan : les deux types (unifilaire de tableau, puis câblage de chaufferie) ; saisie par texte, puis liste modifiable.
- Fait (issue 6, branche `ethan/schema-electrique`, PR 7 en brouillon) :
  - Cœur : `core/Elec.cs`, `core/ElecApi.cs`, 9 tests dans `core.tests/ElecTests.cs` (141 tests réussis).
  - Windows : page `ElecView.cs`, dessin `ElecDraw.cs`, entrée « Schémas électriques » dans le menu, schéma PDF et note PDF.
- Vérifié : tests, compilation, dessins et PDF relus avec `--snapshot <dossier> elec-`.
- Pas fait : liste modifiable non testée clic par clic ; écran Mac ; enregistrement dans un projet ; cartouche ; DXF.
- Suite : étape 2, câblage électrique de chaufferie. Thomas doit valider les valeurs par défaut des circuits.
