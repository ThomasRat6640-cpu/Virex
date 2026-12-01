# Qui fait quoi

État au 20/11/2026 : tout le travail est réuni dans `main`, sous le nom **Virex** ; la refonte hydraulique est fusionnée (PR 29).

| Qui | Sujet | Branche / issue | État |
|---|---|---|---|
| Thomas | Réunification, nom Virex, IA dans le cœur (lecture de plans, schémas composés, savoir HYDRO), app Mac | thomas/virex | fait |
| Thomas | Refonte hydraulique : core/Hydro (règles, topologie, vérificateur, briques), 22 fiches sans bloquant, IA, Mac | thomas/hydro-refonte (PR 29) | fait |
| Thomas | CLAUDE.md à jour (hydraulique, mise à jour Windows de la semaine, annonces) | thomas/claude-md (PR 30) | fait |
| Thomas | Corrections B, schémathèque C, propreté du dessin C bis, CLAUDE.md | thomas/hydro-schematheque | fait |
| Thomas | Refonte du froid : socle, DX, centrale, NH3, CO2, indirect et tunnels, savoir de l'IA (PR 42 à 47, 49) | thomas/froid-* | fait |
| Thomas | Schémas électriques fiables : règles NF C 15-100 sourcées, vérificateur, audit corrigé, plan en folios, DXF à blocs | thomas/elec-regles (PR 52) | fait, à relire |
| Thomas | Plans : PDF et AutoCAD partout, 3 rubriques (hydraulique, frigo, élec) ; à venir : fil de l'IA par plan, folios puissance et commande | thomas/plans-familles | en cours |
| Enzo | Windows : afficher le froid (nouveaux symboles, rôle huile, constats à trois niveaux) - annonce 2026-11-20-froid | enzo/windows-froid (bâtie sur ethan/windows-semaine) | en cours |
| Ethan | Windows : mise à jour de la semaine (nom, logo, mise en commun, IA, hydraulique) | ethan/windows-semaine, issue 28, PR 32 | PR à relire ; Enzo recompile après la fusion |
| Enzo | Mettre son poste à jour vers Virex (section « Mettre son poste à jour » de CLAUDE.md) | — | fait (22/11 : app installée sous le nom Virex, CalculLibre retiré) |
| Enzo | App Windows : éditeur de schéma P&ID (déplacer, ajouter, relier, supprimer, annuler) ; infobulle Ctrl+F retirée | enzo/editeur-pid (bâtie sur enzo/windows-froid, PR 50) | PR à relire après la 50 |
| Ethan | Mettre son poste à jour vers Virex (section « Mettre son poste à jour » de CLAUDE.md) | — | fait (20/11) |
| Ethan | Schémas électriques sur l'app Mac (aujourd'hui seulement sous Windows) | à créer | à discuter |
| Thomas | Climat : DJU Europe et température de base (cœur et Mac), à la suite de claude/virex-update-mac-e45736 ; écran Windows à faire | claude/virex-dju-module-99063d | fait |
| Ethan | Tester les schémas électriques (fiches docs/elec/fiches-ethan.md, DXF dans AutoCAD, compilation Windows) | thomas/elec-regles | à faire |
