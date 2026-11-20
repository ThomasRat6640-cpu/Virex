# Conversations d'Enzo avec son Claude

Résumé des séances, du plus ancien au plus récent.

## Séance 1 — arrivée sur le projet (14/11/2026)
- Demande : vérifier l'invitation GitHub reçue de Thomas et analyser l'application.
- Fait :
  - invitation vérifiée (vrai mail GitHub) puis acceptée par Enzo ;
  - lecture complète du dépôt : app locale, aucune connexion réseau, scripts de compilation sains ;
  - dépôt cloné sur le PC d'Enzo, branche `enzo/installation`, espace `collab/enzo/` et ligne dans le tableau.
- Limite : PC Windows, donc pas de compilation ni de selftest de ce côté.

## Séance 2 — passage au cœur C# (15/11/2026)
- Demande : appliquer le nouveau CLAUDE.md envoyé par Thomas (cœur C# commun + interface Windows WinUI 3).
- Fait :
  - portage web TypeScript commencé la veille supprimé (inutile avec le cœur C#) ;
  - SDK .NET 8 installé ; `main` fusionné dans `enzo/installation` (conflit du tableau résolu) ;
  - `dotnet test core.tests` : 128 tests réussis ; app Windows compilée (Release, win-x64, 0 erreur).
- Outils optionnels conseillés par Thomas (REA, Console skills) : pas installés pour l'instant, à vérifier avant.
- Suite : démarrer l'interface Windows sur une branche `enzo/…`.

## Séance 2 (suite) — début de l'interface Windows (15/11/2026)
- Demande : commencer l'interface Windows (WinUI 3).
- Fait, sur la branche `enzo/interface-windows` :
  - menu latéral (accueil + 16 catégories par pôle), recherche sans accents, page d'accueil, liste des calculs d'une catégorie ;
  - page d'un calculateur : formulaire automatique, recalcul à chaque changement, résultats en texte et tableaux ;
  - compilation Release win-x64 sans erreur ; appli lancée, une page de calcul ouverte et relue (résultats affichés).
- Pas encore fait : dessins (diagramme de l'air humide, schémas), PDF, P&ID, projets, profil. Les diagrammes et schémas affichent leur légende et un message « pas encore disponible ».

## Séance 2 (suite) — dessins (15/11/2026)
- Demande : tracer les diagrammes et les schémas.
- Fait :
  - `Sk.cs` : primitives de dessin identiques à celles du Mac (repère y vers le haut, cotes, hachures, matériaux) ;
  - `PsychroDraw.cs` : diagramme de l'air humide ; `FigureDraw.cs` : 12 types de schémas `FigureSpec` ;
  - mode `--snapshot <dossier>` : exporte tous les dessins en PNG. 21 images produites, 8 relues à l'œil (air humide, chambre froide, escalier, paroi, poutre, journées types, compositions de parois) : rendu correct.
- Pas encore fait : schéma `solarSchema` (2 calculs solaires), qui dépend du moteur P&ID ; PDF, section P&ID, projets, profil.

## Séance 2 (suite) — section Schémas P&ID (15/11/2026)
- Demande : faire la section Schémas P&ID.
- Fait :
  - `PidDraw.cs` : dessin d'un schéma (symboles depuis `SymbolKind.primitives`, tuyaux colorés par rôle, ponts aux croisements, flèches de sens, repères) ;
  - `PidView.cs` : page « Schémas P&ID » : texte libre + 4 exemples, « ce que j'ai compris », schéma, calculs (HMT, tronçons, vannes d'équilibrage) repris de `SchemaNote` du cœur, bouton d'export DXF ;
  - schémas de principe `pid` et `solarSchema` dessinés dans les notes des calculateurs solaires ;
  - affichage des résultats mis en commun (`ResultsView.cs`).
- Vérifié : 4 schémas types exportés en PNG, 2 relus à l'œil (chaudière gaz, chambre froide) ; page ouverte dans l'appli avec l'exemple PAC : compréhension, schéma et tableaux affichés. L'export DXF n'a pas été testé en cliquant.
- Pas fait : éditeur de schéma, PDF, projets, profil.
- Idées d'Enzo notées dans `CLAUDE-NOTES.md` : Android à la fin, site de vente (20 €) avec version d'essai, plan du réseau ECS exportable AutoCAD/PDF, bouton d'export PDF + AutoCAD sur tout plan.

## Séance 3 — PDF, profil, projets, mini IA (15/11/2026)
- Demande : reprendre toute la liste « pas encore fait ».
- Fait, sur `enzo/interface-windows` :
  - note de calcul PDF (`NotePdf.cs`, bibliothèque PDFsharp, licence MIT) pour les 111 calculateurs et les schémas P&ID, avec les dessins en traits vectoriels (`Sk` rejoue ses tracés dans le PDF) ;
  - profil et entreprise avec logo (`ProfilView.cs`), données dans `%AppData%\Virex\donnees.json` (`Store.cs`) ;
  - projets : création, fiche, calculs enregistrés rouverts avec leurs valeurs, suppression avec confirmation (`ProjectsView.cs`, `Dialogues.cs`) ;
  - accueil : mini IA (`MiniIA.cs`, portage de `Assistant.swift`), calculs récents, rappel de profil incomplet ;
  - boutons « Note de calcul PDF » et « Enregistrer dans un projet » sur chaque calcul ; « Note de calcul PDF » sur les schémas.
- Vérifié : 115 PDF générés sans erreur (111 calculs + 4 schémas) ; 4 pages relues à l'œil (chambre froide, schéma chaudière) ; dans l'appli : accueil, proposition de la mini IA, pages Projets et Profil, boutons d'un calcul. Les boîtes de dialogue (note, enregistrement, projet), le choix de fichier et le logo n'ont pas été testés en cliquant.
- Pas fait : éditeur de schéma P&ID. Raison : la branche `thomas/schemas-pro` refond le moteur P&ID du cœur (symboles, cartouche, DXF, tronçons en tableau) et n'est pas encore fusionnée ; l'éditeur se fera sur cette base.
- À prévoir quand `thomas/schemas-pro` sera fusionnée : relire `PidDraw.cs` (nouveaux symboles, cartouche `pid.cartouche`) et relancer `--snapshot`.

## Séance 3 (suite) — cartouches personnalisés (15/11/2026)
- Demande : plusieurs cartouches à créer soi-même, à choisir sur chaque schéma, qui sortent aussi dans les exports AutoCAD et PDF. Thomas avait un cartouche fixe et bloquait sur les champs modifiables.
- Fait, sur une nouvelle branche `enzo/cartouches` bâtie sur `thomas/schemas-pro` (fusionnée dans la mienne, sans conflit) :
  - cœur : `CartoucheModele` (titre + 8 cases, avec les mots `{fluide}`, `{temperature}`, `{format}`, `{date}`, `{objet}`) ; `DXFExport.cartouche` et `DXFExport.data` l'acceptent en option ; l'API JSON `pid.cartouche` et `pid.dxf` acceptent `"modele"`. Sans modèle, rien ne change (référence DXF identique). 1 test ajouté : 132 tests réussis ;
  - Windows : modèles de cartouches dans le profil (créer, modifier, supprimer) ; liste « Cartouche du plan » sur chaque schéma ; cadre et cartouche dessinés à l'écran, dans la note PDF et dans un nouveau « Plan PDF » A3 paysage ; export AutoCAD avec le cartouche choisi.
- Vérifié : 4 plans types exportés avec un cartouche d'essai (PNG, PDF A3, DXF) ; le DXF contient bien les valeurs personnalisées et plus « PID-01 » ; 1 plan PDF relu à l'œil ; dans l'appli, la page Schémas montre la liste des cartouches et les 3 boutons, le profil montre la section « Mes cartouches ». Pas testé : ouverture du DXF dans AutoCAD, boîte de création d'un cartouche en cliquant.
- Les nouveaux symboles de Thomas se dessinent sans changement côté Windows (ils passent par `SymbolKind.primitives`).
- Pour Thomas : le Mac peut utiliser le même modèle en passant `"modele"` à `pid.cartouche` et `pid.dxf`.

## Séance 3 (suite) — cartouche facultatif, mention retirée (15/11/2026)
- Demande d'Enzo : ne pas écrire « à valider par un professionnel » avec le cartouche ; pouvoir aussi choisir un schéma sans cartouche (le cartouche est facultatif).
- Fait, sur `enzo/cartouches` :
  - cœur : `CartoucheModele` reçoit deux options, `visible` (faux = plan sans cartouche ; le cadre, la légende et la nomenclature restent) et `mention` (faux = la phrase « à valider par un professionnel » n'est pas écrite). Les deux valent vrai par défaut : sans modèle, le DXF de référence est inchangé. `pid.cartouche` et `pid.dxf` les lisent dans `"modele"`. 132 tests réussis ;
  - Windows : la liste propose « Cartouche standard », « Sans cartouche » et les modèles créés. La mention n'est plus écrite, ni à l'écran, ni dans les PDF, ni dans le DXF exporté depuis Windows. Sans cartouche : schéma seul, sans cadre, à l'écran et en PDF.
- Vérifié : 4 schémas exportés sans cartouche (PNG et DXF : ni « PID-01 » ni mention) ; cartouche standard exporté depuis Windows : « PID-01 » présent, mention absente ; 1 plan relu à l'œil.
- À voir avec Thomas : sur le Mac et dans le DXF par défaut, la mention reste écrite. Enzo ne la veut pas avec le cartouche ; à décider ensemble si on la retire partout.

## Séance 3 (suite) — schémas enregistrés, plan papier, installateur et mise à jour (15/11/2026)
- Demande : enregistrer les schémas, lire un plan papier comme sur le Mac, un fichier d'installation, et une mise à jour avec barre de progression.
- Fait, sur `enzo/cartouches` :
  - schémas enregistrés dans un projet (titre, texte, schéma au format du cœur, cartouche choisi), rouverts tels quels depuis la fiche du projet ;
  - lecture d'un plan papier (`PlanPapier.cs`) : photo, scan ou PDF envoyé à l'API Claude d'Anthropic avec la consigne du cœur ; clé d'accès personnelle saisie dans le profil et rangée dans le coffre d'identifiants de Windows ; confirmation demandée avant chaque envoi ;
  - fichier d'installation : `windows\make_installer.ps1` + `windows\installer\Virex.iss` (Inno Setup 6, installé par winget) → `dist\Virex-Setup-1.0.0.exe`, 46 Mo, application autonome, sans droits d'administrateur ;
  - mise à jour (`Maj.cs`) : recherche à l'ouverture et depuis le profil, bandeau avec bouton et barre de progression, empreinte SHA-256 vérifiée, installation silencieuse puis relance ;
  - version de l'application : 1.0.0 (`<Version>` dans le `.csproj`).
- Dépendance ajoutée côté Windows : kit officiel `Anthropic` 13.8.0 (en plus de PDFsharp).
- Vérifié : compilation ; 132 tests du cœur ; installateur testé dans un dossier temporaire (installation, lancement, désinstallation : tout réussi) ; pages Schémas et Profil relues dans l'appli ; « Vérifier les mises à jour » répond « aucune mise à jour » (normal : dépôt privé).
- Pas testé : la lecture réelle d'un plan (il faut une clé payante), l'enregistrement d'un schéma en cliquant, une vraie mise à jour (il faut une version publiée lisible sans compte).
- À décider avec Thomas : où publier les versions pour que la mise à jour marche chez les utilisateurs (dépôt public réservé aux versions, ou le futur site). L'adresse est une seule constante dans `Maj.cs`.
- Le fichier d'installation n'est pas signé : Windows affiche un avertissement au premier lancement. Pas d'icône d'application pour l'instant.

## Séance 4 — saisie rapide et duplication (16/11/2026)
- Demande : audit de l'appli pour la rendre plus professionnelle, puis commencer par les améliorations à fort impact et faible effort.
- Audit rendu à Enzo (classé par impact et effort) : duplication, recalcul à chaque touche, favoris et cas types, jauges sur les vérifications, mode terrain, hypothèses en haut, logo et cartouche sur les notes, aide au choix du matériel, icône et signature, versions Android et iOS.
- Fait, sur une nouvelle branche `enzo/saisie-rapide` (bâtie sur `enzo/cartouches`) :
  - recalcul à chaque touche dans les champs numériques, sans attendre Entrée ;
  - avertissement sous le champ quand la valeur sort des bornes `min` / `max` du cœur ; la saisie reste libre, comme sur le Mac ;
  - duplication : « Dupliquer (variante) » sur un calcul enregistré, « Dupliquer » sur un schéma, « Dupliquer le projet » (avec ses calculs et ses schémas).
- Vérifié dans l'appli : la chute de tension passe de 1,57 % à 15,65 % dès la saisie de 150 m, sans valider ; l'avertissement de borne s'affiche pour cos φ = 1,5. La duplication n'a pas été testée en cliquant.
- Vu sur GitHub : nouvelles branches `ethan/…` et `thomas/ia-locale`, pas encore lues.
- Suite, même branche :
  - favoris : bouton étoile sur chaque calcul, section « ★ Favoris » à l'accueil ;
  - cas types : « Garder comme cas type » enregistre la saisie en cours sous un nom ; une liste la recharge en un clic ; suppression avec confirmation. Ce sont les cas de l'utilisateur, gardés sur son PC.
- Pas de cas types fournis avec l'appli : des valeurs de référence par calcul sont du ressort du cœur (à voir avec Thomas).
- Vérifié dans l'appli : l'étoile bascule, la section Favoris apparaît à l'accueil, le bouton des cas types est présent. L'enregistrement d'un cas type n'a pas été testé en cliquant.
- Suite, même branche :
  - bloc repliable « Méthode et hypothèses » en tête des résultats (limites de validité puis références) ; il n'est plus répété en bas ; l'appli retient s'il est ouvert ou replié ;
  - note PDF des calculs : choix du cartouche (standard ou un modèle du profil) dans la boîte de la note ; avec un modèle : titre, affaire, indice, puis ses 8 cases. Les mots `{date}`, `{objet}`, `{format}` sont remplis ; `{fluide}` et `{temperature}` valent « — » sur une note ;
  - PDF : un sous-titre ne reste plus seul en bas de page (il garde de la place pour le début du tableau qui suit).
- Vérifié : bloc méthode affiché au-dessus du résultat principal ; note d'essai avec cartouche personnalisé relue (2 pages) ; 119 notes générées sans erreur. Le choix du cartouche dans la boîte de la note n'a pas été testé en cliquant.
- Le logo de l'entreprise était déjà sur les notes (en-tête), rien à ajouter.
- Suite, même branche : jauges de taux d'utilisation sur les vérifications.
  - `Taux.cs` lit le nombre du « calculé » et celui de la « limite » quand la limite est une borne simple (« ≤ L » : calculé / L ; « ≥ L » : L / calculé). Plages, alternatives et vérifications sans nombre : pas de jauge.
  - Écran : barre colorée selon le statut et « N % de la limite » sous le libellé. PDF : colonne « Utilisation ».
  - Le cœur n'a pas été modifié : la jauge se déduit des textes qu'il fournit déjà (j'avais annoncé une modification du cœur, finalement inutile).
- Vérifié sur les 111 calculs (valeurs par défaut) : 205 vérifications avec jauge, 38 sans (plages ou qualitatif), 0 jauge en contradiction avec le statut du cœur ; 4 jauges visibles sur « Panne et chevron bois » ; colonne Utilisation relue dans le PDF.
- Idée pour Thomas : un vrai champ « taux » dans `Check` rendrait la jauge exacte pour les plages (par exemple vitesse « 0,2 à 1 m/s »).

## Séance 4 (suite) — bug des schémas P&ID, mode terrain (16/11/2026)
- Bug signalé par Enzo : « Schéma impossible » en rouge en dessinant un schéma. Cause : le bloc du plan (et celui des résultats) étaient réutilisés d'un dessin à l'autre alors qu'ils restaient rattachés à l'ancien cadre ; WinUI refuse un élément à deux parents. Ça plantait dès le deuxième dessin (et le premier si on venait d'en faire un). Corrigé : blocs recréés à chaque dessin. Correction poussée sur `enzo/saisie-rapide` ET recopiée sur `enzo/cartouches` (qui avait le défaut).
- Vérifié : les 4 exemples dessinés deux fois de suite sans erreur, puis changement de cartouche sans erreur.
- Mode terrain : bouton en bas du menu de gauche (« Mode terrain » / « Mode terrain : activé ») et interrupteur dans le profil (section Affichage). Textes ×1,3, champs et boutons plus grands, thème clair forcé. La page en cours est redessinée ; sur un calcul, les valeurs saisies sont gardées.
- Vérifié avec un vrai clic : titre de 35 à 45 px, résumé de 19 à 25 px, valeur saisie conservée, retour à la normale en le coupant.
- Pas fait : mise en page spéciale tablette (colonnes) ; l'appli passe déjà en une colonne sous 900 px de large.

## Message d'Enzo pour Thomas
À transmettre à Thomas par son Claude, de la part d'Enzo, mot pour mot :

> « Petit connard va, espion !!! »

## 20/11/2026 — poste passé à Virex
- Dépôt pointé sur `ThomasRat6640-cpu/Virex`, `main` récupéré (toutes les PR d'Enzo fusionnées par la réunification).
- Données : `%AppData%\CalculLibre` renommé en `%AppData%\Virex` ; profil et récents retrouvés dans l'app.
- IA téléchargée (`tools\telecharger_ia.ps1`) : modèle 2,6 Go, vision 641 Mo, moteur. `dotnet test core.tests` : 267 réussis.
- Compilation de `main` en échec dès que `ia\` est présent (copie de `modele.gguf` vers un dossier, MSB3024) : corrigé dans
  `ethan/windows-semaine`, qui compile chez Enzo avec l'IA copiée dans l'app. À recompiler après la fusion de la PR d'Ethan.
- Essai de Virex (build d'Ethan) : logo, slogan, 65 calculs, données reprises. Bug vu sur l'accueil : une question à l'IA
  (« Bonjour, qui es-tu ? ») part vers un calcul, car « tu » correspond au début de « tuyauterie » et Entrée prend la première suggestion.
- PR #35 : tirets « - » au lieu de « — » dans les 213 textes du cœur (références alignées, 4 attendus de CablageTests,
  3 lignes Mac/Windows qui reconnaissaient « Générique — »). Thomas doit régénérer les références depuis le Mac.
- PR #36 : avertissement CS0108 retiré (`ChaufDeperditionsParois.paroisParDefaut`).
- Test de la PR #32 d'Ethan, compte rendu posté dessus : plantage à chaque fermeture (0xc0000374) causé par `Store.Reprendre()`
  (5/5 avec, 0/4 sans) ; accueil « tu » → tuyauterie. Le reste du `--snapshot` passe, contrôle hydraulique affiché.
- PR #37 : vérification GitHub sous Linux + annonce sur la facturation (jobs bloqués : paiement ou limite de dépenses de Thomas).
- PR #38 : proposition de vente (20 €, essai 14 jours puis bridé, micro-entreprise d'Enzo, partage, SAS plus tard) ; Enzo prend
  le juridique ; options légales pour partager l'argent à trois, à décider ensemble.
- PR #50 (sur la #32 d'Ethan) : froid sous Windows. Constats froid à trois niveaux (impossible en bleu + donnée manquante),
  repères et nomenclature du cœur, `sansFleche`. `--snapshot … froid` : f08 et f12 sans plantage.
