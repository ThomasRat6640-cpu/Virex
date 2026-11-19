# Qui fait quoi

| Qui | Sujet | Branche / issue | État |
|---|---|---|---|
| Thomas | Cœur commun C# (calculs + P&ID) et app Mac branchée dessus | thomas/coeur-commun | fusionné |
| Thomas | Schémas P&ID : plan avec cartouche, symboles HYDRO, générateur plus malin (touche `core/`) | thomas/schemas-pro | fusionné |
| Thomas | IA dans le cœur commun pour toutes les apps ; app recentrée sur l'énergie (62 calculateurs) | thomas/ia-coeur-energie | PR à relire |
| Thomas | Édition simple des schémas P&ID (côté Mac) | à créer | prévu |
| Enzo | Installation sur PC Windows (SDK .NET 8, tests du cœur, compilation) | `enzo/installation` | en cours |
| Enzo | Interface Windows WinUI 3 (`windows/`) : navigation, recherche, formulaires, résultats, dessins, schémas P&ID, note PDF, profil, projets, mini IA | `enzo/interface-windows` | en cours (reste : éditeur de schéma, après la fusion de thomas/schemas-pro) |
| Enzo | Saisie rapide (recalcul à chaque touche, avertissement de bornes), duplication, favoris, cas types, méthode et hypothèses en haut, cartouche au choix sur les notes PDF, jauges d’utilisation, mode terrain | `enzo/saisie-rapide`, bâtie sur `enzo/cartouches` | PR #12, à relire |
| Enzo | Cartouches personnalisés ou sans cartouche (écran, PDF, AutoCAD ; touche `core/` : `CartoucheModele`, 1 test ajouté), schémas enregistrés, lecture de plan papier, installateur Windows, mise à jour | `enzo/cartouches`, bâtie sur `thomas/schemas-pro` | PR #11, à relire après #4 |
| Enzo | Icône de l'appli, logo de l'entreprise dans le cartouche des plans, logo des notes PDF réparé | `enzo/finitions`, bâtie sur `enzo/saisie-rapide` | PR #13, à relire ; issue #14 (aide au matériel, cartouche 12 cases) pour Thomas |
| Ethan | Installation sur PC Windows (outils, tests du cœur, compilation), espace `collab/ethan/`, crédits | `ethan/installation` | PR ouverte, à relire |
| Ethan | Schémas électriques : unifilaire de tableau (touche `core/` : `Elec.cs`, 9 tests ajoutés ; page Windows) | `ethan/schema-electrique`, issue 6, bâtie sur `enzo/cartouches` | PR 7 en brouillon, à relire après la fusion d'enzo/cartouches |
| Ethan | Schémas électriques : câblage de chaufferie déduit du schéma P&ID (touche `core/` : `ElecCablage.cs`, 5 tests ajoutés ; page Windows) | `ethan/cablage-chaufferie`, issue 6, bâtie sur `ethan/schema-electrique` | PR 8 en brouillon, à relire après la PR 7 |
| Ethan | Catalogue chaufferie vérifié (107 réf.), lecture de plan sans IA, interface simplifiée | `ethan/catalogue-chaufferie`, PR 16 | brouillon, à relire après la PR 8 |
| Ethan | Tableau réalisé : unifilaire, étiquettes, catalogue électrique (49 réf.), lecture de photo | `ethan/tableau-realise`, PR 17 | brouillon, à relire après la PR 16 |
| Ethan | Panneaux solaires : carte d'Europe (pays, régions, villes), adresse France et étranger, vue satellite, vue 3D du bâtiment réel avec soleil et ombres (touche `core/`) | `ethan/carte-solaire`, PR 18 | prête, à relire ; référence Mac à régénérer |
| Ethan | Retrait du calculateur « Mât d'éclairage au vent » (touche `core/`) | `ethan/sans-mat-eclairage`, PR 20 | à relire |
