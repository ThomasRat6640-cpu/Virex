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
- Tous les calculs sont dans `core/` (C# .NET 8) : 111 calculateurs + moteur P&ID. L'app Mac les appelle par `libVirexCore.dylib` (NativeAOT, universel arm64 + x86_64).
- Référence figée : `core.tests/reference/*.json`, générée par l'ancien Swift ; `dotnet test core.tests` = 131 tests (17 schémas P&ID).
- Pièges Swift → C# déjà réglés dans `core/Sw.cs` : stride sans accumulation, « -0 » de NumberFormatter, arrondi au pair, Optional, intervalles, copies de structures (utiliser `.copy()`).
- SDK .NET dans `~/.dotnet` (pas dans le PATH par défaut) ; outil gh dans `~/.local/bin`.

## Schémas P&ID (15/11/2026, branche thomas/schemas-pro)
- Plan DXF : `core/PidDxf.cs` (mm papier, cadre, cartouche, légende, nomenclature). Date du cartouche = `created` du schéma ; les tests la fixent à 0.
- Changer un symbole ou le générateur change la référence : la régénérer avec `--pid-reference` ET `--reference` (les calculateurs solaires embarquent un schéma).
- Cartouche : contenu dans `DXFExport.cartouche` (API `pid.cartouche`), dessiné par `SchemaRenderer.drawCartouche` côté Mac ; aperçu de la figure imprimée : `--snapshot <dossier> --pid "<texte>"` écrit `pid-note.png`.
- Contrôler un DXF sans AutoCAD : `ezdxf` (Python) le lit et le dessine avec matplotlib ; il affiche les accents `\U+00E9` tels quels, AutoCAD les décode.
- Nouveau symbole : l'ajouter dans `core/PidSymbols.cs` (et `allCases`), dans l'énumération `SymbolKind` de `Sources/Virex/Core/Schema.swift`, et dans `groupes()` de `PidCalc.cs` s'il n'est pas traversant.

## Pertes de charge (15/11/2026)
- Règles de Thomas : la puissance se calcule (déperditions, besoins), la HMT sort du tableau des pertes de charge ou d'un relevé de pressions ; ne jamais les annoncer sans base. Radiateur = té de réglage à la sortie, jamais de vanne d'équilibrage.
- Champs ajoutés à un organe : `pAmont`, `pAval` (bar, pompe), `reglages` (abaque texte). Les ajouter aussi côté Windows.
- Piège de test : `Pid.fromJson(Pid.toJson(s))` en mémoire perd les entiers (rotation) ; passer par une chaîne JSON.

## Note de calcul des schémas (15/11/2026)
- Contrôler la note sans ouvrir l'app : `--snapshot <dossier> --pid "<texte>"` écrit `pid-note.pdf`. Pas de `pdftoppm` sur ce Mac : convertir les pages avec un petit programme PDFKit.
- `SchemaCalc.tables(s, r, note: true)` : version imprimée (tronçons en deux tableaux). `SchemaGeo.figure(s, plan: true)` : schéma en plan, couché si large (rapport 0,78).
- Après `./build_app.sh`, si l'app est ouverte, Thomas doit la quitter et la relancer pour voir la nouvelle version.
- Thomas juge les symboles à l'œil : toujours lui montrer une planche avant de dire que c'est bon.

## IA embarquée (16/11/2026, branche thomas/ia-locale)
- But de Thomas : l'app a sa propre IA, sans clé, sans internet, livrée DANS l'app (rien à installer à côté).
- Moteur : llama.cpp, programme `llama-server` (version figée b12359). Modèle : Qwen3.5 4B en GGUF Q4_K_M (2,7 Go) + `vision.gguf` (0,7 Go), licence Apache 2.0, dépôt Hugging Face `unsloth/Qwen3.5-4B-GGUF`.
- Ces fichiers sont dans `ia/` (ignoré par git : GitHub refuse plus de 100 Mo par fichier). `tools/telecharger_ia.sh` les télécharge une fois et vérifie les empreintes SHA-256.
- `build_app.sh` et `make_dmg.sh` copient `ia/` dans `Contents/Resources/ia` (clone APFS `cp -c`, pas de place perdue). Le DMG pèse donc environ 3,5 Go.
- `Sources/Virex/Core/MoteurIA.swift` : lance `llama-server` à la première demande sur 127.0.0.1:47811, l'arrête quand l'app quitte. Appel `POST /v1/chat/completions`.
- Sert à 3 endroits : lecture d'un plan papier (`PlanPapier.lire`, API en ligne en secours seulement si l'IA n'est pas livrée), « Reformuler avec l'IA » (`PlanPapier.reformuler`), « Demander à l'IA » de l'accueil (`Assistant.demanderIA`, réponse JSON : reponse, calculateurs, schema).
- Essais sans ouvrir l'app, depuis le dossier du projet : `--ia "<demande>"`, `--plan <fichier>` ou `--plan "<texte à reformuler>"`.
- L'IA ne calcule rien et ne donne aucun chiffre : elle renvoie vers un calculateur ou rend un texte pour le générateur du cœur.
- Petit modèle : il recopie les titres de la consigne et se trompe parfois sur un plan. `PlanPapier.decouper` nettoie sa réponse.
- Ollama n'est plus utilisé par l'app.
- À faire côté Windows : même principe en C# (`llama-server.exe` de la même version + les mêmes fichiers GGUF).

## Schémas composés par l'IA (16/11/2026, branche thomas/ia-locale)
- Demande de Thomas : que l'IA dessine vraiment, pas un schéma tout fait.
- Essai raté à ne pas refaire : demander au petit modèle les organes ET les liaisons (graphe). Même sur « chaudière, 2 radiateurs » il met les radiateurs en série et double la soupape.
- Ce qui marche : l'IA remplit une FICHE (générateurs, découplage, régime, circuits avec nombre, pompe, vanne 3 voies, organes en plus, ECS). Le cœur compose et trace : `core/PidCompose.cs`, API `pid.fichePrompt` et `pid.compose`.
- Nouveau par rapport au générateur par mots : 2 à 4 générateurs en cascade (pompe de charge + clapet + vannes par générateur), organes par départ (filtre, thermomètre, manomètre à l'aller ; compteur d'énergie, désemboueur, vanne d'équilibrage au retour), radiateurs d'un départ en colonnes de 4, vanne 3 voies sur un départ radiateurs.
- Règles appliquées par le cœur, pas par l'IA : plancher = vanne 3 voies ; plusieurs générateurs ou PAC = découplage ; sans découplage, pas de pompe par départ.
- `PidCalc.compute` : le débit primaire est partagé entre les pompes de charge en cascade, au prorata de la puissance des générateurs (`SchemaItem.puissance` du générateur), à parts égales si une puissance manque. Question d'Enzo sur la PR 10. Références inchangées.
- Mac : bouton « Composer avec l'IA » dans les schémas (`PlanPapier.composer`). Essai sans ouvrir l'app : `--snapshot <dossier> --fiche '<json>'` ou `--fiche "<texte>"` (passe par l'IA).
- Pas encore dessiné en composition : bouclage ECS (signalé à l'utilisateur), eau glacée (renvoyée au générateur par mots), plusieurs ballons.
- Planches à montrer à Thomas : `dist/planches/`.

## Eau glacée composée et IA mieux instruite (16/11/2026, suite)
- Retour de Thomas : un plan d'eau glacée envoyé dans l'app (2 groupes froids, collecteurs, 7 départs avec ballon) ressortait en 1 groupe + 1 tampon + 1 CTA. « Pas terrible ».
- `PidCompose.composerFroid` : groupes froids à gauche (pompe, filtre, clapet par groupe), 2 collecteurs verticaux, un départ par ligne avec son ballon froid, sa pompe, vase, soupape, batteries (TA à l'aller, V2V + thermomètre au retour). Jusqu'à 4 groupes, 8 départs, 6 batteries par départ.
- `PidCalc.compute` : une pompe primaire peut charger plusieurs ballons (avant : un seul). Références inchangées.
- Consigne de l'IA (`consigneFiche`) : vocabulaire du métier (GF, chiller, bâche, cumulus, PCBT, V3V, pot à boues…), règles de comptage, ce qu'est un générateur, 2 exemples complets. Piège : le petit modèle recopie les valeurs des exemples (régime) → ne mettre dans les exemples que ce qui est dans leur description.
- Plan papier : l'IA remplit la fiche directement depuis l'image (`PlanPapier.composerPlan`), puis le cœur trace. Sur le plan réel de Thomas : 2 groupes et 7 départs bien lus (85 à 90 s). Sur un plan de chauffage dessiné par l'app : échec (fiche qui boucle). La lecture d'image reste inégale.
- Éditeur : « Redessiner avec l'IA » remplace « Redessiner le schéma » quand l'IA est livrée.
- Pas encore dessiné : pompes doubles, boucles de récupération et de chaud à côté du froid, bouclage ECS.
- Aucun nom de client dans le code, les tests ou les exemples : noms génériques seulement.

## IA dans le cœur commun et app recentrée sur l'énergie (19/11/2026, branche thomas/ia-coeur-energie)
- Thomas : l'IA n'était visible que sur Mac ; il la veut dans toutes les apps. Fait : `core/Ia.cs` (moteur llama.cpp lancé par le cœur, consignes, lecture des réponses, composition). Le Mac (`MoteurIA.swift`) ne fait plus qu'appeler les opérations `ia.*`. Windows : `tools/telecharger_ia.ps1` + copie de `ia\` par le csproj + mode d'emploi dans `windows/README.md` (boutons à faire par Enzo).
- `CoreBridge.callSansVerrou` : les appels IA ne prennent pas le verrou du pont, sinon les calculateurs restent bloqués pendant une réponse.
- Pas d'app Android dans le dépôt. L'IA du cœur est en C# : une future app .NET Android pourrait l'appeler, mais llama.cpp ne publie pas de serveur Android tout prêt.
- Périmètre énergie : 49 calculateurs retirés (béton, acier et bois sauf l'ombrière PV, mécanique, escaliers, acoustique, rénovation, éclairage intérieur, mât d'éclairage, évacuations, pluvial, adoucisseur, surpresseur, relevage, cloisons placo, coût de construction). Reste 62. L'ombrière PV passe dans « Solaire photovoltaïque » (ancien « Éclairage & Solaire »).
- Référence : les entrées retirées sont enlevées de `reference.json` ligne par ligne (même mise en forme), aucun résultat changé.
- PR 4 et 10 fusionnées dans `main` le 19/11.

## Réunification Virex (19/11/2026, branche thomas/virex)
- Branches réunies dans une seule : enzo/exports (interface Windows complète, cartouches, saisie rapide, exports), ethan/carte-solaire,
  ethan/tableau-realise (électricité, catalogues), ethan/installation, enzo/ci-mac, thomas/release-coeur, et la branche Virex (logo, slogan).
  Conflits réglés en gardant les deux côtés ; piège : une fusion automatique a laissé une signature en double dans Snapshot.cs (Windows).
- Nom Virex partout (dossiers, espaces de noms, libVirexCore.dylib, Virex.app = fr.virex.app, Virex.exe). Slogan (depuis le 30/11/2026) :
  « Du calcul au schéma, tout le dimensionnement énergétique et fluidique » (l'ancien, avec « IA » et « coupée d'internet », est abandonné).
- IA : plus aucun service en ligne ni Ollama, ni sur Mac ni sur Windows ; Windows passe par core/Ia.cs (PlanPapier.cs réécrit).
  core/IaSavoir.cs = savoir de lecture HYDRO (tiré de ~/Documents/Hydraulique 2D/.claude/rules). Pompes doubles dans la fiche (« ×2 »).
- Lecture d'un plan par le petit modèle : le nombre de générateurs et de départs est bon sur le plan d'eau glacée de référence, mais il
  invente encore des puissances et lit mal certains textes. Les plans de chauffage dessinés par l'app restent difficiles. Relire toujours.
- Un Mac ne compile pas l'app Windows (XamlCompiler.exe) : lancer la vérification GitHub à la main sur une branche
  (`gh workflow run CI --ref <branche>`), elle ne part seule que sur une PR ou sur main.

## À faire / idées
- Plan papier : `Sources/Virex/Core/PlanPapier.swift` (appel HTTP à l'API Messages, modèle `claude-opus-5-5`, clé dans le trousseau, jamais dans le dépôt). L'IA ne dessine pas : elle rend un texte pour le générateur. Prochaine étape possible : qu'elle rende aussi la topologie (qui est relié à quoi).
- Pompe de la boucle solaire non calculée.
- Schémas : plusieurs ballons tampons, plusieurs générateurs en parallèle, champs du cartouche modifiables.
- Édition plus simple : poser un symbole sur un tuyau en cliquant, supprimer un organe et recoller, ⌘Z, ⌘D.
- Régulation sur les schémas eau glacée.
- Logique ECS à valider par Thomas (pompe de charge ou vanne de priorité).
- Version Windows : interface WinUI 3 dans `windows/` (projet de départ prêt), construite par le Claude d'Enzo.
- Mini IA de l'accueil (Assistant.swift) encore côté Mac : à déplacer dans le cœur si Windows en a besoin.

## Hydraulique implacable (19/11/2026, branche thomas/hydro-audit)
- Feuille de route : `~/Downloads/prompt-hydro-virex.md` (phases 0 à 11 + examen). Une phase = une branche = une PR ; tableau de règles validé par Thomas avant de coder.
- Sources hors dépôt dans `~/Virex-sources/<id>/` avec le texte extrait (`.txt`, programme PDFKit). Ne jamais copier de texte ni de schéma des guides dans le dépôt.
- Pro'Réno a déplacé ses PDF vers `media.proreno.fr`. Belimo et TLV refusent curl (403).
- Essai sans IA : `Virex --snapshot <dossier> --fiche '<json>'` ; les 22 fiches d'audit sont dans `collab/thomas/audit-hydro/fiches/`.
- Divergences et décisions de Thomas : à noter ici au fur et à mesure (aucune tranchée pour l'instant).
- Décision de Thomas (19/11/2026) : règle de sécurité validée telle que proposée dans AUDIT-HYDRO.md.
  1. Générateur → soupape : aucun organe (bloquant). 2. Générateur → vase : seulement une vanne condamnée (cadenassée ou sans poignée)
  avec robinet de vidange, toute autre vanne bloquante. 3. Vannes d'isolement du générateur après le piquage de la soupape.
  Sources : R16 p. 15, R14 p. 13, R1 p. 61. Cascade (décision de Thomas, 19/11/2026) : chaque générateur reste relié à un vase, même isolé.
  Défaut : vase commun sur le retour collecteur ; chaque générateur garde vers lui une liaison non fermable (pas de vanne, ou vanne
  condamnée) que ses vannes d'isolement ne coupent pas. Option : un petit vase par générateur, côté générateur des vannes.
  Une soupape par générateur, toujours. Le dessin actuel de la cascade ne respecte pas ce défaut (vannes retour entre générateur et vase).
- Décision de Thomas (19/11/2026) : emplacement `core/Hydro/` (même projet Virex.Core) et format de règle en record C#
  (Id, Domaine, Contexte, Enonce, Nature, Gravite, Origine, Source, Test) validés. Prochaine étape : phase 1 (socle, sans changer les dessins).

## Refonte hydraulique (19/11/2026, branche thomas/hydro-refonte)
- Règles : `core/Hydro/Regles.cs` (une ligne par règle, test nommé). Les règles de lecture (nature « lecture ») sont le savoir de l'IA, par domaine.
- Vérificateur : `Hydro.Verificateur.verifier(s)` ; `SchemaGenerator.controler(s)` rend les textes des bloquants et avertissements (ancienne signature).
- Topologie : la soupape différentielle relie l'aller au retour, la vanne 3 voies ses trois voies ; une conduite « Expansion » ne compte pas comme branche
  (longueur 30 m pour qu'aucun chemin de calcul ne la prenne).
- Décisions de Thomas appliquées : rien entre générateur et soupape ; vers le vase une vanne condamnée (info « condamnée (cadenas) ») avec purge ;
  cascade : soupape par générateur, conduite d'expansion vers le vase commun (option `vase_par_generateur`) ; volume du vase par le calculateur
  `chauf.vase-expansion` si `volume_eau_L` est donné ; tarages « défaut, à vérifier » ; « non dit » / « aucun » ; divergences : doctrine par défaut,
  option codée, liste `Regles.aTrancher`.
- Pièges : le calcul des chemins ne sait pas traiter deux pompes en série (pas de découplage) : il ne rend pas de pompe ; c'est signalé.
- Références : régénérer avec l'app Mac ; reference.json contient aussi un écart ancien sur ecl.photovoltaique (cas en plus côté Mac) :
  ne garder que les blocs touchés (sol.cesi, sol.simulation) pour ne pas mélanger.
- L'IA : « sans ballon tampon » doit donner "aucun" ; la consigne le dit en toutes lettres (le petit modèle ne le déduit pas seul).

## Schémas électriques (30/11/2026, branche thomas/elec-regles)
- Méthode Hydro/Froid appliquée : `core/Elec/Regles.cs` (VX-…, source, certitude ; gravité tirée de la certitude), `Verificateur.cs` (donnée absente = contrôle impossible,
  jamais erreur), `Normes.cs` (seul endroit des valeurs 10-1F, 10-1G, 8 circuits, 2 DDR, 20 %), `Adaptateurs.cs`.
- Namespace `Virex.Core.Electrique` (le type `Elec` existe déjà dans `Virex.Core`).
- Plan : `Plan.cs` met en page (mm, y vers le haut, A3) ; Windows (`PlanDraw.cs`), Mac (`PlanDessin` dans `ElecBridge.swift`) et DXF le lisent sans rien calculer.
- DXF : `DxfEcrivain` commun ; un DXF par folio ; régénérer les références : `VIREX_REGENERER_ELEC=<chemin>/core.tests/reference/elec dotnet test core.tests`.
- Pièges du texte : « plaque » d'une PAC = plaque signalétique ; « pas de… », « sans… » ignorés ; ballon tampon ou ECS sans résistance : pas de circuit.
- Restent « non couverts » ou « à calculer » : tertiaire, chaufferie, départs hors 10-1F, Iz hors méthode A1, chute de tension (seuils non lus).
