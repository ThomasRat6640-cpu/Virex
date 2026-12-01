# Conversations de Thomas avec son Claude

Résumé des séances, du plus ancien au plus récent.

## Séance 1 — reprise et modules
- Demande : retrouver une session Claude Code interrompue dans le terminal et finir le travail.
- Fait : modules de calcul terminés, notes de calcul PDF.

## Séance 2 — air humide
- Demande : ajouter les diagrammes de l'air humide (enthalpique) pour chaque cas, comme sur le site d'origine.
- Fait : diagrammes tracés pour chaque calcul de traitement d'air.

## Séance 3 — cours de M. Dahbi, design
- Demande : rendre l'app plus lisible, dessiner les murs, poutres, escaliers… ; intégrer l'Excel de chambre froide du cours ; faire une app vraiment propre, à diffuser gratuitement à des professionnels.
- Fait : nouveau design, schémas de dimensionnement, module chambre froide du tableur.

## Séance 4 — accueil assistant, profil, projets
- Demande : menu principal avec une mini IA (« dimensionner une chambre froide », « tracer l'air humide », « créer un projet ») ; projets industriels, commerciaux ou particuliers ; onglet profil (infos perso obligatoires, entreprise facultative) ; menu latéral simple.
- Fait : accueil assistant, profil obligatoire, projets clients, menu simplifié.

## Séance 5 — solaire
- Demande : refaire le vieux logiciel solaire Windows (dossier solaire) avec les pratiques actuelles et anciennes encore valables ; normes hors des titres ; crédits « Thomas RAT et Enzo DEMAILLY, Licence Pro TEFER ».
- Fait : module solaire thermique, normes dans les références, crédits.

## Séance 6 — SimSol amélioré
- Demande : intégrer une version améliorée de SimSol2.
- Fait : simulation heure par heure (CESI et système combiné).

## Séance 7 — section Schémas P&ID
- Demande : schémas justes (soleil aligné, régulation, sondes, clapets, soupape, vanne 3 voies ECS) ; nouvelle section où l'on décrit son installation à la mini IA et qui dessine un P&ID, basé sur Hydraulique 2D ; tableaux de pertes de charge par tronçon (longueur, coudes…), vannes TA, HMT, partie frigo.
- Fait : section P&ID (texte → schéma, éditeur, tronçons, HMT, vannes TA, export DXF) ; schéma solaire refait.

## Séance 8 — P&ID niveau pro (14/11/2026)
- Demande : beaucoup d'erreurs dans les schémas ; mieux comprendre le métier de chauffagiste-hydraulicien ; mini IA plus pro ; schémas plus simples à modifier. Références : Hydraulique 2D, relevé de cotes, 3 photos d'installations.
- Fait :
  - lecture du texte morceau par morceau (planchers, CTA, radiateurs avec leur puissance) ;
  - indice et vannes d'équilibrage calculés à part pour le chauffage et pour l'ECS prioritaire ;
  - vanne 3 voies ouverte en voie directe au dimensionnement (la pompe primaire PAC est enfin calculée) ;
  - Kvs automatiques des vannes motorisées et d'équilibrage (eau glacée : HMT 59,6 → 5,2 mCE) ;
  - pied de colonne sous le collecteur avec pont, vase sur piquage avec vanne cadenassée ;
  - régulateur câblé à la chaudière, aux sondes et aux moteurs ;
  - repères lisibles ; 111 calculs, 0 échec.
- Reste : édition plus simple (poser un symbole sur un tuyau, ⌘Z), régulation en eau glacée, logique ECS à valider par Thomas.

## Séance 8 (suite) — diffusion et travail avec Enzo
- Demande : version Mac téléchargeable, version Windows si possible ; partager avec Enzo via un projet commun.
- Fait :
  - DMG universel (Apple Silicon + Intel) : `make_dmg.sh`, publié en release v1.0 ;
  - dépôt GitHub privé https://github.com/ThomasRat6640-cpu/Virex ;
  - espace commun : `CLAUDE.md` (règles + arrivée d'Enzo), `collab/thomas/`, `collab/TABLEAU.md`.
- Windows : impossible sans refaire l'interface (SwiftUI = Mac seulement). À décider.
- Enzo invité comme collaborateur du dépôt.

## Séance 9 — cœur commun Mac / Windows (14/11/2026)
- Demande : deux apps (Mac pour Thomas, Windows pour Enzo) avec un cœur de calcul commun en C# .NET 8 ; tests d'équivalence avec le Swift ; interface Mac branchée sur le cœur ; projet WinUI 3 vide ; CLAUDE.md réécrit ; travail autonome sur une branche et pull request.
- Fait :
  - référence générée depuis le Swift (111 calculateurs, 2 331 cas ; 14 schémas P&ID, symboles, DXF) ;
  - 16 modules et le moteur P&ID portés en C# dans `core/` (convertisseur Swift → C# puis corrections) ; 128 tests réussis ;
  - app Mac : plus aucun calcul en Swift, appels au cœur (bibliothèque native embarquée) ; selftest 111/0 ; références régénérées par l'app identiques ;
  - `windows/` : projet WinUI 3 relié au cœur ; vérification automatique GitHub (tests du cœur sur Windows et macOS, compilation Windows) ;
  - CLAUDE.md : architecture, règle d'or, décision figée, outils Mac/Windows, « quand l'autre modifie quelque chose ».

## Séance 10 — schémas P&ID plus propres et générateur plus malin (15/11/2026, branche thomas/schemas-pro)
- Demande : les schémas imprimés ne sont pas beaux, la bibliothèque de symboles est pauvre, pas de cartouche ; rendre le générateur plus poussé (s'inspirer du savoir Hydraulique 2D, des plans du gros chantier P&ID et du site Cloudairy).
- Constat sur les 4 schémas imprimés : repères de tronçons empilés, pas de cadre ni de cartouche, accents cassés, vannes fermées non noircies, aspiration frigo en orange, pressostat BP marqué HP, liaisons de régulation posées sur les tuyaux, « chiller » compris comme une chaudière, chaudière inventée pour un chauffe-eau solaire seul, station solaire dessinée dans les circuits de chauffage.
- Cloudairy : page commerciale, aucune méthode décrite. Idées gardées : repères automatiques, contrôle après génération, plan fini (cartouche, légende).
- Fait (tout dans `core/`, donc Mac et Windows) :
  - `core/PidDxf.cs` : plan DXF en mm, format choisi seul (A4 à A0), cadre, cartouche, légende, nomenclature, calques HYDRO, ponts, flèches de sens, points de raccordement, repères sans chevauchement, police ISO, accents ;
  - symboles redessinés selon la charte HYDRO (vanne, filtre en Y, manomètre, chaudière, PAC, groupe froid, pressostat…) et 5 nouveaux (vanne papillon, manchon, compteur d'eau, sonde de pression, contrôleur de débit) ;
  - générateur : fautes de frappe corrigées, « chiller » reconnu, chauffe-eau seul sans chaudière, groupe froid à gauche avec soupape, station solaire sous le schéma, liaisons de régulation à côté des tuyaux, contrôle de la doctrine (`pid.check`) ;
  - référence régénérée : 57 symboles, 17 schémas ; 131 tests réussis ; selftest 111/0.
- Non vérifié : ouverture du DXF dans AutoCAD (contrôlé seulement avec un lecteur DXF). Aperçus dans `dist/apercus/` (non versionné).
- Suite (même jour) : cadre et cartouche aussi sur le schéma de la note de calcul PDF (Mac). Le contenu vient du cœur (`pid.cartouche`), le Mac ne fait que le dessiner. Pas de cartouche sur le petit schéma des calculateurs solaires ni dans l'éditeur.
- Reste : plusieurs ballons ou plusieurs générateurs, champs du cartouche modifiables (n° de plan, auteur).

## Séance 11 — pertes de charge fiables, rénovation, abaque (15/11/2026, même branche thomas/schemas-pro)
- Demande : tableau de pertes de charge précis comme un tableur (repère, tube, DN, longueur, coudes, tés, vannes, équipements) pour trouver la pompe et régler l'équilibrage ; sur les radiateurs, pas de vanne d'équilibrage mais un té de réglage à la sortie ; saisir l'abaque du fabricant pour sortir le réglage ; ne pas annoncer une puissance ou une HMT inventée ; mode rénovation (HMT = pression après la pompe − pression avant) ; CTA et batteries chaudes et froides cohérentes ; dessiner un plan papier envoyé ; s'inspirer de schémas de chauffage central et d'une schémathèque de fabricant.
- Fait dans `core/` :
  - équilibrage des radiateurs par le té de réglage (plus de vanne d'équilibrage au pied des colonnes) ; tableau « Tés de réglage des radiateurs » ;
  - abaque saisi sur une vanne ou un té (`reglages` : « position=Kv ; … ») : le tableau donne la position de réglage ;
  - rénovation : `pAmont` / `pAval` sur la pompe, HMT relevée et écart avec la HMT calculée, même sans réseau décrit ;
  - tableau des tronçons : colonnes Tube, Vannes, Autres ζ ;
  - puissance non donnée : plus affichée sur le générateur, dite « à calculer » ;
  - batteries chaudes (CTA, aérotherme) dessinées sur une production de chaleur ; derrière un découplage, une pompe par colonne de radiateurs.
- Fait côté Mac : saisie des tronçons en tableau dans la feuille « Tableau » (recalcul à chaque frappe), pressions relevées sur la pompe, abaque sur les vannes.
- Non vérifié à l'écran : la feuille « Tableau » et les nouveaux champs (compilés, pas regardés dans l'app).
- Plan papier (accord de Thomas pour une IA en ligne) : bouton « Depuis un plan papier… » dans l'écran des schémas. La photo, le scan ou le PDF part à l'API Claude d'Anthropic, qui rend une description dans les mots du générateur ; Thomas la relit, puis « Dessiner ». Ce que l'IA voit sans pouvoir le dire s'affiche en « à ajouter à la main ». Clé d'accès personnelle dans le trousseau du Mac. Consigne de lecture dans le cœur (`pid.planPrompt`) pour Windows.
- Non vérifié : l'appel réel à l'IA (aucune clé enregistrée). Essai possible : `Virex --plan <fichier>`.
- Reste : pompe solaire non calculée (le capteur n'est pas un terminal), plusieurs générateurs, modèles tirés de la schémathèque.

## Séance 12 — symboles refaits et note de calcul des schémas (15/11/2026, même branche)
- Demande : mettre à jour l'app installée ; la note de calcul d'un schéma doit donner la puissance, les pertes de charge, la HMT de la pompe et l'équilibrage, puis s'imprimer en PDF ; symboles jugés très laids : filtre à tamis, groupe de sécurité, disconnecteur, vase d'expansion, ballons, plancher chauffant, échangeur à plaques, bouteille de découplage.
- Fait :
  - 9 symboles redessinés (`core/PidSymbols.cs`) : filtre en Y avec vidange, groupe de sécurité (vanne, clapet, soupape, entonnoir), disconnecteur (2 clapets et décharge), vase à membrane, ballons à fonds bombés sur pieds, plancher en serpentin, échangeur à plaques, bouteille cylindrique ;
  - note de calcul : bilan de puissance (somme des émetteurs, ECS, puissance à installer), données d'entrée du schéma, vitesses résumées en une ligne, tableau des tronçons coupé en deux (relevé, pertes de charge), schéma couché sur une pleine page avec cartouche ;
  - tous les tableaux des notes PDF : largeur des colonnes selon le contenu (vaut aussi pour les 111 calculateurs) ;
  - Mac : puissance et écart de température saisissables sur chaque émetteur ;
  - app installée dans `~/Applications` par `./build_app.sh`.
- Vérifié : 131 tests, selftest 111/0, note PDF relue page par page, planche des symboles.
- Non vérifié : les nouveaux écrans dans l'app ouverte (Thomas doit la quitter et la relancer).

## 16/11/2026 — IA locale sans clé (branche thomas/ia-locale)
- Demande : intégrer le modèle qwen3.5:4b installé sur le Mac (Ollama) dans l'app : schémas, barre d'accueil. But : une IA interne, sans clé d'accès, sans internet.
- Fait : `Core/MoteurIA.swift` (appel du moteur local sur 127.0.0.1). Plan papier lu par l'IA locale (l'API en ligne ne sert plus qu'en secours). Bouton « Reformuler avec l'IA » dans les schémas. Bouton « Demander à l'IA » dans la barre d'accueil (courte réponse + calculateurs à ouvrir).
- Testé en ligne de commande (`--ia`, `--plan`) : ça marche, réponse en 5 à 30 s. Le petit modèle se trompe parfois sur un plan (radiateurs lus comme planchers, bouclage inventé) : Thomas relit toujours avant de dessiner.
- Suite, même jour — Thomas : « l'IA doit être dans l'app, pas ailleurs ». Fait : moteur llama.cpp (`llama-server`) + modèle Qwen3.5 4B en GGUF copiés dans le .app (`Contents/Resources/ia`). `tools/telecharger_ia.sh` remplit `ia/` (hors dépôt, 3,4 Go). L'app lance le moteur à la première demande et l'arrête en quittant. Ollama n'est plus utilisé.
- Vérifié : app installée (3,2 Go) lancée depuis un autre dossier, Ollama arrêté : `--ia` et `--plan` répondent (18 à 26 s la première fois), signature valide, selftest 111/0, aucun moteur ne reste allumé.
- Non vérifié : les boutons dans l'app ouverte ; le DMG (`make_dmg.sh` non relancé, environ 3,5 Go) ; le moteur Intel ; un Mac autre que celui de Thomas.
- Reste : Windows (même moteur en `.exe`, appel à écrire en C#).
- Suite, même jour — Thomas : « je veux que l'IA dessine directement, pas une phrase pour un schéma tout fait ». Essai graphe (organes + liaisons) : raté avec ce petit modèle. Retenu : l'IA remplit une fiche, le cœur compose pièce par pièce (`core/PidCompose.cs`, bouton « Composer avec l'IA »). Cascade de générateurs, organes par départ, débit primaire partagé entre pompes de charge.
- Vérifié : 140 tests du cœur (8 nouveaux, références inchangées), selftest 111/0, 2 descriptions libres passées par l'IA puis tracées (13 à 25 s), planches relues à l'œil par Claude. Non vérifié : jugement de Thomas sur les planches, bouton dans l'app ouverte, version Windows.
- Suite, même jour — Thomas compare son plan d'eau glacée et celui rendu par l'app : pas bon. Il veut aussi que « Redessiner le schéma » passe par l'IA, et que l'IA soit mieux instruite. Fait : eau glacée composée dans le cœur (groupes en parallèle, collecteurs verticaux, un ballon froid par départ), consigne de l'IA réécrite avec le vocabulaire du métier et 2 exemples, plan papier lu directement en fiche, bouton « Redessiner avec l'IA » dans l'éditeur.
- Vérifié : 141 tests du cœur, références inchangées ; 8 descriptions libres bien rangées par l'IA ; le plan réel relu (2 groupes, 7 départs) et retracé. Non vérifié : boutons cliqués dans l'app ouverte ; avis de Thomas sur la nouvelle planche.

## 19/11/2026 — Fusion, IA pour toutes les apps, app recentrée sur l'énergie (branche thomas/ia-coeur-energie)
- Demandes : fusionner ; l'IA doit être visible par Enzo et Ethan (dans le cœur, pas seulement le Mac), même une future app Android ; retirer tout ce qui sort de l'énergie.
- Fait : PR 4 et 10 fusionnées. IA déplacée dans `core/Ia.cs`, Mac branché dessus, outillage Windows prêt. 49 calculateurs hors énergie retirés, 62 restent.
- Vérifié : 98 tests du cœur, selftest Mac 62/0, `--ia`, `--plan`, `--fiche` passent par le cœur et répondent (10 à 30 s), aucun moteur ne reste allumé.
- Non vérifié : build Windows avec le dossier `ia\` (pas de Windows ici, la vérification GitHub compile sans lui) ; boutons IA côté Windows (à faire par Enzo) ; pas d'app Android.

## 2026-11-14 — Analyse REA de l'app livrée
- Demande : analyser l'app avec REA (binaires livrés) et proposer des corrections.
- Constats : app installée et DMG 1.0 antérieurs au passage au cœur C# ; le pont chargeait aussi en release une variable d'environnement et le chemin du dépôt (écrit dans le binaire) ; signature ad hoc sans runtime renforcé.
- Fait (branche thomas/release-coeur) : chemins de dev limités au build debug ; build_app.sh et make_dmg.sh vérifient le cœur embarqué, l'absence du chemin du dépôt et lancent le selftest depuis l'app finie ; version en paramètre. App 1.1 reconstruite (111 calculateurs, 0 échec) et DMG 1.1 fabriqué.
## 2026-11-19 — Nouveau nom : Virex
- Demande de Thomas : renommer l'app en **Virex** (slogan : « la première IA de dimensionnement énergétique et fluidique 100 % coupée d'internet »), nouveau logo, charte de couleurs tirée du logo, renommer le dépôt.
- Fait : logo redessiné en vectoriel (`Resources/logo/virex-logo.svg`, icône `virex-icon.svg`, PNG 1024), `Resources/AppIcon.icns` et `windows/Virex.Windows/Virex.ico` régénérés. Charte brun #4A382B / crème #F5EFE6 / cuivre #B07A4A dans `Theme.swift` (fonds, accent global) et `App.xaml`. Nom affiché « Virex » : fenêtre, pied de page, note PDF, Info.plist, fenêtre Windows. Noms internes (dossiers, exécutable, dylib, bundle id, dossier de données, trousseau) gardés pour ne rien casser.
- Non fait : renommage du dépôt GitHub (pas d'accès réglages depuis la session cloud, à faire par Thomas). Non vérifié : build Swift et Windows (pas de Mac ni Windows dans la session).

## 19/11/2026 — Réunification sous le nom Virex (branche thomas/virex)
- Demandes : mettre l'app à jour pour les trois (logo, nom Virex, slogan) ; la lecture de plans doit être faite par l'IA de l'app, avec le
  savoir HYDRO ; tout réunifier (Mac, Windows ; pas d'Android, rien n'est sur GitHub) ; un CLAUDE.md pour qu'Enzo et Ethan se mettent à
  jour ; renommer le dépôt et faire le ménage ; plus aucun « ancien nom » dans le code.
- Fait : 7 branches réunies, IA de lecture sans internet sur les deux apps avec le savoir HYDRO, nom Virex partout, logo et slogan sur les
  accueils, CLAUDE.md réécrit (section de mise à jour pour Enzo et Ethan), README réécrit.
- Vérifié : 147 tests du cœur, selftest Mac 62/0, app Windows compilée par GitHub, lecture du plan d'eau glacée de référence (2 groupes, 7 départs).
- Non vérifié : app Windows lancée (pas de Windows ici) ; boutons IA cliqués dans les apps ouvertes.


## 2026-11-19 — Acoustique remise, dans « Isolation »
- Demande de Thomas : garder l'acoustique, rangée dans la section Isolation (le reste hors énergie était déjà retiré par la PR #21).
- Fait : `core/Acoustique.cs` restauré (3 calculateurs : loi de masse, double paroi, salle), catégorie `isolation`, ajouté au module isolation. Entrées de référence restaurées à l'identique (seule la catégorie change). Mots-clés de l'assistant ajoutés. 65 calculateurs.
- Vérifié : `dotnet test core.tests` 101/101. Non vérifié : build Swift et selftest (pas de Mac dans la session).

## 19/11/2026 — Hydraulique implacable, phase 0 : audit (branche thomas/hydro-audit)
- Demande : feuille de route pour refondre le moteur hydraulique du cœur (règles sourcées, topologie, vérificateur, briques, fiche élargie). Cette séance : phase 0 seulement, sans code.
- Fait : 22 fiches de montages courants (`collab/thomas/audit-hydro/fiches/`), schémas générés sans IA, images relues, `collab/thomas/AUDIT-HYDRO.md` (verdict par fiche, 17 défauts, proposition `core/Hydro/` et format des règles, règle de sécurité soupape/vase à valider). Sources dans `~/Virex-sources/` (hors dépôt).
- Vérifié : `dotnet test core.tests` 152/152 au départ (rien changé depuis). Bilan : 3 bons, 6 à revoir, 13 faux ; le contrôle actuel ne signale rien.
- Reste : avis de Thomas sur l'audit, l'emplacement, le format des règles et la règle soupape/vase ; R4, R8, R22 (Belimo), R19, R20 (TLV), R24 (Grundfos) à enregistrer depuis un navigateur.

## 19/11/2026 — Refonte hydraulique (branche thomas/hydro-refonte)
- Demande : la grosse mise à jour hydraulique en une fois (socle core/Hydro, défauts D1 à D17, domaines, IA, Mac, issue Enzo, PR, fusion, puis CLAUDE.md).
- Fait : `core/Hydro/` (Regles.cs : 71 règles dont 29 contrôles, 14 points « À trancher » ; Topologie.cs ; Verificateur.cs ; Fiche.cs avec « non dit » ;
  Briques : chauffage, sécurité, ECS, eau glacée, vapeur, assemblage). 10 symboles (vapeur, bois, pompe double…), 3 rôles (récupération, vapeur,
  condensats). Générateur par mots mis aux mêmes règles. IA : savoir par domaine tiré des règles, consigne avec un exemple du domaine.
  Mac : contrôle hydraulique sous le schéma ; note PDF : tableau du contrôle et mention « schéma de principe proposé ».
- Vérifié : 267 tests du cœur ; selftest Mac 65/0 ; 22 fiches sans bloquant ; 27 schémas piégés tous détectés ; 5 descriptions lues par l'IA (10 à 23 s).
- Références régénérées depuis l'app Mac : pid-reference (symboles, schémas du générateur, note) ; reference.json seulement sol.cesi et sol.simulation (légende « rose »).
- Pas fait : un commit et un selftest par domaine (les domaines ont été écrits ensemble ; commits rangés par domaine, seul l'état final est testé) ;
  bipasse, free-cooling, solaire autovidangeable, ECS instantanée, banc de lecture Éduscol ; app Windows (issue pour Enzo).
- Reste : relecture des images par Thomas, décisions « À trancher », CLAUDE.md (branche thomas/claude-md).

## 19/11/2026 — CLAUDE.md à jour après la refonte (branche thomas/claude-md)
- Demande : CLAUDE.md juste et complet pour Enzo et Ethan (chiffres, core/Hydro, règles et vérificateur, sécurité, sources, chiffres par défaut,
  mise à jour Windows de la semaine, annonces), TABLEAU à jour, chaque commande Mac vérifiée.
- Fait : CLAUDE.md, `collab/annonces/README.md`, TABLEAU. PR 29 (refonte) fusionnée avant ; la vérification GitHub n'a pas tourné (facturation du compte).
- Vérifié : dotnet test 267/0, build_native, swift build, selftest 65/0, --ia, --snapshot --fiche (texte et json), --pid, --reference et
  --pid-reference (vers un dossier de travail), telecharger_ia.sh, build_app.sh (app installée), make_dmg.sh 1.2 (dist/Virex-1.2.dmg, 3,3 Go).
- À noter : `--ia` sur la bouteille de découplage répond faux (« chocs thermiques et vibrations ») : l'assistant de l'accueil est à revoir.

## 20/11/2026 — Corrections, schémathèque, propreté (branche thomas/hydro-schematheque)
- Partie A faite : ci.yml = dotnet test sur Linux seulement (commit 43de7da) ; CLAUDE.md (PR 30) : Thomas = cœur + Mac, Enzo/Ethan = Windows.
- Partie B en cours : sources lues (RAGE PAC p. 20 et 27 ; De Dietrich MCA p. 25 et 28 ; Cegibat N°118 et dossier bouteilles).
- Partie B faite (20/11) : B1 plus de puissance par défaut (émetteurs, batteries, ballon ECS : « puissance à calculer », diamètres « à calculer »,
  avertissement PUISSANCE-A-CALCULER) ; B2 ECS de PAC par vanne 3 voies directionnelle avant le tampon (R12 p. 20 et 27), options circulateur/tampon ;
  B3 cascade : source De Dietrich MCA p. 25 et 28, vase commun aussi piqué sur le retour côté installation, contrôle des états (arrêté / isolé),
  vase derrière un échangeur (SECU-VASE-ECHANGEUR), DTU 65.11 non vérifié ; B4 conseil condensation selon Cegibat N°118 et dossier bouteilles.
  Vérifié : 275 tests, selftest 65/0, 22 fiches sans bloquant, IA OK. Reste : C, C bis, D, E.
- Partie C faite : 12 montages types (s01 à s12) comparés aux sources, `collab/thomas/SCHEMATHEQUE.md` ; solaire autovidangeable ;
  4 montages proscrits SOCOL 2016 (p. 35, 37, 39, 41) en contrôles et en pièges ; granulés : décharge thermique en avertissement.
- Partie C bis faite : `core/Hydro/Proprete.cs` (mesure), briques reprises (CTA, eau glacée, vapeur, ECS, sécurité), 4 fiches CTA (c01 à c04),
  `PropreteTests` (0 diagonale ; plafonds), `collab/thomas/PROPRETE.md` (avant/après : 17 eau glacée 92 → 34, CTA 4 tubes 76 → 15, vapeur 58 → 13),
  images de toutes les fiches dans `collab/thomas/schematheque/`.
- Partie D : 336 tests, build_native, swift build, selftest 65/0, référence P&ID régénérée depuis l'app Mac (dessins changés, voulu) ;
  reference.json inchangé.
- Reste noté (À trancher par Thomas) : aller sous retour sur les départs d'eau glacée ; clapet en autovidangeable ;
  quelques croisements sur piquage (10, s05) et textes qui se touchent.
- Partie E : PR 33 ouverte puis fusionnée sur décision de Thomas (20/11). La vérification GitHub ne démarre pas (compte) : ce n'est pas un blocage,
  les résultats Mac font foi (336 tests, selftest 65/0, IA OK sur 5 descriptions). ci.yml vérifié : Linux seulement, dotnet test core.tests.
- Toujours À trancher par Thomas : départ d'eau glacée (aller sous le retour) ; solaire autovidangeable (clapet ou pas).

## 20/11/2026 — Refonte du dessin (branche thomas/dessin-propre)
- Demande : schémas propres (tracé, batteries, vapeur, textes, symboles, régulation) sans changer l'hydraulique, plus le point 8
  (secondaire d'échangeur vapeur fermé avec sa pompe).
- Fait : galerie de 10 schémas avant/après (`collab/thomas/galerie/`) ; brique batterie par le dessous ; eau glacée aller au-dessus ;
  vapeur entrée haute, condensats bas, secondaire fermé (règle ECH-SECONDAIRE-BOUCLE, bloquant) ; `core/Reperes.cs` (repères sans
  collision, nomenclature) affiché par l'app Mac ; régulation locale ; symboles batterie (contre-courant, flèche d'air, signe centré) et
  régulateur (« Rég ») redessinés ; mesure de propreté complétée et testée.
- Vérifié : 397 tests ; selftest 65/0 ; vérificateur identique avant/après sur 48 schémas (seul s11 gagne « puissance à calculer » pour
  l'utilisation process ajoutée) ; références P&ID régénérées depuis l'app Mac ; reference.json : seulement l'`aspect` des 43 figures
  solaires (cadre de nomenclature).
- Reste : branche ECS sous la ligne retour (PAC, priorité ECS), vidange du tampon sous la V3V ECS, repères des tronçons pas encore placés
  par le cœur ; app Windows à mettre à jour pour afficher les repères et la nomenclature (Enzo/Ethan).
- Note : 4 copies « … 2.json » identiques des fiches (doublons du Finder, jamais versionnées) mises de côté hors du dépôt.

## 20/11/2026 — Dessin propre, deuxième passe (branche thomas/dessin-propre-2)
- Demande : corriger les défauts vus par Thomas sur la galerie de la PR 39 et apprendre à la mesure à les voir.
- Fait : CTA 4 tubes dans un seul caisson ; 0 croisement dans un départ (aller du côté opposé au retour, organes du secondaire froid sur
  le tronc) ; chandelles droites avec tous leurs organes ; bouteille et tampon redessinés (piquages à ±70 = hauteur des rails) ; tampon en
  série posé sur ses lignes ; étiquettes de tronçons posées par le cœur (option sur l'aperçu Mac, toujours sur le PDF) ; repères uniques
  (PVE1…), nomenclature regroupée ; chaque « Rég » relié à sa sonde et à son actionneur (sinon commandé par le régulateur central) ;
  condensats par le dessus de la bâche (Spirax Sarco « The feedtank and feedwater conditioning » : Condensate return, Feedpump take-off) ;
  textes des générateurs dessous ; 9 nouveaux compteurs ; 2 fiches (c05 CTA 4 tubes une CTA, c06 eau glacée 3 CTA).
- Vérifié : 403 tests ; selftest 65/0 ; vérificateur identique à main sur 50 schémas ; pid-reference régénérée depuis l'app Mac (symboles
  bouteille, tampon, batterie, régulateur, caisson ; positions) ; reference.json : seulement l'`aspect` des 43 figures solaires.
- Reste : voir la fin de PROPRETE.md (régulation sur un symbole par manque de place, tampons PAC/bois, branche ECS sous le retour).
  Windows : afficher repères, étiquettes et nomenclature du cœur, et le symbole caissonCTA (Enzo/Ethan).

## 20/11/2026 — Finitions hydrauliques (branche thomas/dessin-propre-3), partie A du prompt froid
- Fait : caisson CTA 4 tubes (une flèche, froid puis chaud, contre-courant, un titre, repères BF/BC) ; production de chaud à droite de
  la production de froid et juste sous elle ; organes des chandelles sous leur batterie ; régulateur central à gauche ; régulation de la
  batterie chaude placée entre les deux batteries ; 2 compteurs (flèches, organes loin).
- Vérifié : 403 tests ; selftest 65/0 ; vérificateur identique à main ; pid-reference régénérée (caisson, positions).
- À trancher : branche ECS sous le retour, vidange du point bas (voir PROPRETE.md).
- Suite : partie B (froid), B0 état des lieux puis STOP.

## 20/11/2026 — Froid, B0 : état des lieux (branche thomas/froid-audit)
- Fait : lecture du froid (PidGen.frigo, PidCalc.Fluides, symboles, Froid.cs) ; 15 fiches (f01 à f14, f07 en deux variantes) dans
  `core.tests/fiches-froid/`, dessinées par Virex tel qu'il est dans `collab/thomas/galerie-froid/avant/` ; `collab/thomas/AUDIT-FROID.md`
  (0 fiche juste : 7 circuits DX identiques, 6 partis en hydraulique) et proposition d'architecture B1.
- STOP : attente de la réponse de Thomas sur l'audit et l'architecture avant B1. Sources de froid pas encore téléchargées.

## 20/11/2026 — Froid, B1 : socle (branche thomas/froid-socle)
- Réponses de Thomas : repères EVAP / EV ; aucun fluide par défaut (« fluide à préciser », contrôle impossible) ; garde-fou dès la
  première PR (une demande de froid ne part jamais dans l'hydraulique) ; f07 à valider par Thomas ; ECS et vidange restent à trancher.
- Sources : 30 téléchargées dans ~/Virex-sources/froid/ (rapport.txt) ; bloquées, ouvertes dans Safari pour Thomas : F8 (Bitzer AT-660),
  F16 (SCM, 403), F22 (Kelvion, 404), F26 (Intarcon, 404), F32 (F-Gas, EUR-Lex). Le guide Danfoss est en édition 2025.01 (AB13778641621700-000801).
- Fait : core/Froid/ — Fluides (classes et PRG relevés Bitzer 2023 p. 6-9), Demande (reconnaissance, garde-fou), Fiche (B2, non dit),
  Regles (5 règles sourcées), Topologie (HP/BP, phases, volumes isolables, liquide emprisonné), Etats (phases et états par organe),
  Verificateur (erreur certaine, avertissement, contrôle impossible avec la donnée manquante). Plus de R32 ni de 5 kW par défaut ;
  préfixe EVAP. Vérificateur de froid branché sur pid.verifier ; Mac : « Contrôle frigorifique », niveau « contrôle impossible » en bleu.
- Vérifié : 428 tests (25 de froid) ; selftest 65/0 ; hydraulique identique à main ; pid-reference régénérée (préfixe EVAP, compréhension).
- Suite : PR thomas/froid-dx (symboles, briques DX, pump-down, enceintes, dégivrages électrique et air ; f01 à f05, f14).

## 20/11/2026 — Froid, B3/B5 détente directe (branche thomas/froid-dx)
- Fait : 9 symboles (détendeurs thermostatique et électronique, évaporateurs plafonnier et double flux raccordés par le dessous, enceinte,
  résistance, soupape d'équilibrage, alarme personne enfermée, réchauffage de sol) ; raccord de commande du compresseur ; fiche de froid
  lue depuis un texte (enceintes, températures signées, puissances, détente, dégivrage, pump-down, charge, volume) ; brique DX
  (HP en haut, BP en bas, rails liquide et aspiration, chandelles par le dessous, enceinte en cadre, accessoires des négatives, sondes,
  régulateur par enceinte, pump-down) ; 6 règles DX et chambres froides (Danfoss Fitters Notes 10-2006 p. 6 et 8-9 ; Carel E2V-C ;
  AKO 3516524A33 Ed. 01 ; Énergie Plus ; alarme « seuil à vérifier »).
- Dessinées : f01, f02, f03, f05, f14 (propreté 0, 1 liaison de régulation sur f02). Restent non reconnues : f04 (centrale, prochaine
  PR), f06, f07b, f08 à f12 (PR NH3, CO2, tunnels).
- Vérifié : 440 tests ; selftest 65/0 ; hydraulique identique à main ; pid-reference régénérée (77 symboles).
- À trancher : porte chauffée des négatives (aucune source relue ne la confirme) ; seuil de l'alarme personne enfermée.

## 20/11/2026 — Froid, centrale (branche thomas/froid-centrale)
- Fait : production à plusieurs compresseurs en parallèle (collecteurs d'aspiration et de refoulement, clapet et pressostat HP par
  compresseur, séparateur d'huile avec raccord d'huile et retour d'huile vers l'aspiration), condenseur HP flottante, BP flottante dans la
  compréhension ; meubles positifs et négatifs (pas d'alarme personne enfermée dans un meuble) ; fiche : « trois meubles »,
  « deux chambres », « quatre compresseurs » ; rôle de tuyau « Huile » (jaune, convention proposée) ; 2 règles d'huile (Copeland AE-104 PDF p. 10).
- Dessinée : f04 (4 compresseurs, 5 enceintes). f03 passe à 2 compresseurs en parallèle. Le régulateur de pression d'évaporation de f03
  n'est pas encore dessiné.
- Vérifié : 443 tests ; selftest 65/0 ; hydraulique identique ; pid-reference régénérée.

### 20/11/2026 — Froid B4 : ammoniac (PR thomas/froid-nh3)
- Brique NH3 (`core/Froid/Briques/Nh3.cs`) : compresseurs en parallèle, séparateur et pot d'huile (purge à deux vannes dont une à contrepoids, captage), condenseur évaporatif, purgeur d'incondensables, réservoir HP avec double soupape, vanne de niveau, bouteille BP, pompes de recirculation ou thermosiphon, dégivrage par gaz chauds (trois électrovannes, régulateur de pression sur l'évacuation), salle des machines (détecteur, extracteur, deux arrêts d'urgence opposés). Tuyauteries en acier.
- 6 règles : FR-NH3-PURGE (arrêté du 16/07/1997, art. 43), FR-NH3-DETECTION (art. 42 ; arrêté du 19/11/2009, 4.3.1), FR-NH3-VENTILATION (art. 3), FR-NH3-ARRET-URGENCE (art. 39 ; 2.12.2 C), FR-NH3-ICPE-4735 (contrôle impossible sans quantité ni capacité des récipients), FR-GC-STRUCTURE (Danfoss 2025.01 p. 76-78). FR-A2L-CHARGE ne s'applique plus à l'ammoniac. Quantité lue en « t » aussi.
- Tests : 452 réussis ; selftest 0 échec ; pid-reference régénérée (symboles ajoutés seulement) ; vérificateur hydraulique identique à main.
- À trancher par Thomas : double soupape (source non retrouvée), technologie des compresseurs et économiseur.

### 20/11/2026 — Froid B5 : CO2 (PR thomas/froid-co2)
- Cascade NH3/CO2 (f11) : la brique ammoniac a un mode cascade : l'échangeur cascade remplace la bouteille BP côté ammoniac ; côté CO2, séparateur, pompes, évaporateurs noyés ; groupe de maintien, soupape CO2 côté vapeur (rejet direct à l'atmosphère), détecteur de CO2. Puissance répartie par évaporateur (400 kW / 6).
- CO2 transcritique booster (f12, `core/Froid/Briques/Co2.cs`) : compresseurs BT refoulant dans l'aspiration MT, compresseurs MT, compresseur parallèle, séparateur d'huile, récupération de chaleur, gas cooler, vanne HP, réservoir flash, vanne de gaz flash ; postes à détente électronique (MT positif, BT négatif).
- 4 règles : FR-CO2-ARRET-PRESSION (Danfoss 2025.01 § 10.3.3 ; Hussmann 3182569_G p. 6), FR-CO2-SOUPAPE (Danfoss § 10.4.1), FR-CO2-DETECTION (Hussmann p. 6), FR-TC-STRUCTURE (Hussmann p. 8 ; Danfoss AK-PC 782A § 5.7). La règle du détendeur électronique ne vise plus VHP ni VFG.
- Demande : cascade NH3/CO2 et transcritique booster reconnus ; CO2 seul, autres cascades et éjecteurs restent « non reconnus ».
- 458 tests réussis, selftest 0 échec, référence P&ID inchangée, hydraulique identique à main.
- À trancher par Thomas : nombre de compresseurs MT/BT (2 + 2 par défaut), pressions de calcul du CO2, côté eau de la récupération de chaleur à raccorder, groupe de maintien dessiné avec le symbole « groupe froid ».

### 20/11/2026 — Froid B6 : indirect, tunnels, atmosphère contrôlée (PR thomas/froid-indirect-tunnels)
- Froid indirect (f07a, f13) : quand le texte compte ses zones, chambres ou batteries, il devient une fiche hydraulique (`core/Froid/Indirect.cs`) dessinée par les briques d'eau glacée : groupe froid avec sa puissance, une batterie et une vanne 2 voies par zone ou chambre, eau glycolée. Le circuit interne du groupe n'est pas dessiné ; groupe au R290 : remarque « fluide inflammable ». Les autres textes d'eau glacée (« CTA bureaux 30 kW ») restent au générateur à mots-clés (référence P&ID inchangée).
- Tunnel de refroidissement en détente directe (f07b) : une enceinte, un évaporateur par zone, pas d'alarme « personne enfermée » (convoyeur). Les deux variantes du tunnel chocolat restent « à valider par Thomas ».
- Atmosphère contrôlée (f06) : cellule étanche (le « sas étanche » n'est plus une enceinte à part), soupape de surpression, analyseur O2/CO2, générateur d'azote et épurateur de CO2 raccordés sans détail. Règle FR-AC-CELLULE (Storex, CA storage V1, PDF p. 9). « épurateur de CO2 » ne fait plus croire à un circuit au CO2.
- 3 symboles : equipementProcess, analyseurGaz, groupeMaintien (le groupe de maintien du CO2 n'utilise plus le symbole « groupe froid »).
- 463 tests réussis, selftest 0 échec, pid-reference régénérée (symboles ajoutés seulement), hydraulique identique à main.

### 20/11/2026 — Froid B7 : savoir de l'IA, CLAUDE.md, annonce (PR thomas/froid-ia)
- 10 règles de lecture du froid dans `core/Froid/Regles.cs` (couleurs, cycle, bulbe, centrale, NH3 noyé, salle des machines, cascade, booster, sondes des chambres, indirect), chacune sourcée.
- `core/Froid/Savoir.cs` : sous-domaines d'une demande ; le savoir est ajouté à la conversation et à l'assistant quand la question parle de froid. Essai : « à quoi sert une bouteille BP » répondait faux (bouteille de découplage), répond juste avec le savoir.
- `Ia.froidSansIa` : une demande de froid écrite se dessine sans l'IA (les briques la lisent) ; test sur les 15 fiches.
- CLAUDE.md : section « Froid : règles, états et vérificateur », 479 tests ; TABLEAU ; annonce `collab/annonces/2026-11-20-froid.md` pour Windows.
- 479 tests réussis, selftest 0 échec.

## 20/11/2026 — Assistant IA de l'accueil : savoir des organes (branche thomas/ia-assistant)
- Demande : `Virex --ia "à quoi sert une bouteille de découplage"` répondait « absorbe les chocs thermiques et les vibrations ». Faux.
- Cause : l'assistant et la conversation ne recevaient aucun savoir hydraulique ; `SavoirHydro` n'allait qu'à la fiche du schéma composé,
  et ses règles « lecture » disent comment remplir la fiche, pas à quoi sert un organe.
- Fait : nature « rôle » dans `core/Hydro/Regles.cs` (13 règles sourcées, une ligne, sans chiffre) ; `SavoirHydro.pourQuestion` donne le rôle
  des organes nommés dans la question (le nom le plus précis gagne), 6 lignes au plus ; `Ia.questionAvecSavoir` colle ce savoir à la question
  (la consigne ne change pas, elle reste en cache) ; conversation à température 0,1 quand un savoir est donné ; « pac » reconnu comme un mot.
- Mesure (10 questions types, détail dans `collab/thomas/ia-assistant/AVANT-APRES.md`) : avant 3 justes sur 10 ; après 9 justes et 1 à moitié
  (débit primaire : « température de l'eau produite » au lieu de « des départs »), sans chiffre, avec `--ia` comme en conversation.
- Vérifié : `dotnet test core.tests` 280/280 ; `core/build_native.sh` ; build Swift ; selftest 65 calculateurs, 0 échec.
- Reste : ajouter la nature « rôle » dans `CLAUDE.md` après la PR #30 ; calculateurs proposés parfois hors sujet (« Vase d'expansion » pour le tampon de PAC).

## 28/11/2026 - Mise à jour de Virex sur Mac (branche locale claude/virex-update-mac-e45736, non poussée)
- Demande : mettre Virex à jour sur le Mac avec les nouveautés du dépôt, proprement.
- Fait (réunion LOCALE des PR 31, 32, 34, 35, 36, 37, 48, 50, 51 ; rien fusionné sur GitHub) : tirets « - » aussi dans l'interface Mac ;
  tarifs et matériel PV, carte pour l'ombrière, annuler / dupliquer / information / repères replacés dans l'éditeur P&ID (op pid.replacer,
  solaire.materiel) ; références régénérées depuis le Mac. Virex 1.3 installé.
- Vérifié : 498 tests, selftest 65/0, --ia (bouteille de découplage juste). Écrans nouveaux NON vérifiés à l'œil.
- Pas porté : vue 3D (toiture et parking), photo satellite et recherche de ville (besoin d'internet). PR 38 (vente) non prise : à décider.
- Attention : le dossier ia/ du dépôt principal est « dataless » (retiré du disque par iCloud) ; construit avec la copie de l'app installée.
- Le plantage à la fermeture signalé sur la PR 32 (Windows, Store.Reprendre) est repris tel quel dans cette réunion : à corriger avant toute fusion.

- Suite du 28/11, vérification des écrans dans l'app installée : carte, prix et liste du matériel (Ombrière et Panneaux PV), clic sur le Vaucluse (la production change), éditeur P&ID (pose, ⌘D, ⌘Z, champ Information) : tout marche. Corrigé : la case « Numéros de tronçons » était écrasée par les nouveaux boutons (devenue « N° tronçons »). App reconstruite (65 calculateurs, 0 échec). Un schéma d'essai « Schéma vierge 38 » reste dans la liste.

## 30/11/2026 - Mac : maquette 3D et options de la carte (travail d'Enzo et Ethan porté)
- Demande : « il manque la maquette des ombrières et les voitures, les petites options d'Ethan et Enzo ».
- Fait : vue 3D sur Mac (`Sources/Virex/UI/Installation3DView.swift`, d'après `windows/.../Installation3D.cs`) : maison type ou ombrière avec voitures, ombre portée, course du soleil (jour, heure, animation), rayons, rotation, zoom, vues toutes faites, plein écran, pans équipés, alerte toit plein et « Limiter le calcul ».
- Carte : zoom +/−, glisser pour se déplacer, villes cliquables, pente optimale sur chaque département, épingle du parking (ombrière : le clic pose l'épingle, choisit le département et donne la latitude du soleil).
- Cœur : API sans calcul nouveau : `solaire.soleil` (Soleil), `solaire.lieu` (département sous un point), villes dans `solaire.carte`. 498 tests réussis, selftest 65/0, vérifié à l'écran.
- Pas porté (internet) : photo satellite, recherche d'adresse ou de ville, bâtiment réel de la BD TOPO.
- Suite du 30/11 : options avec internet portées aussi (Thomas l'a demandé) : fond satellite de la carte (tuiles Esri), adresse en France (IGN) et en Europe (Photon, Nominatim), bâtiment réel (BD TOPO, sinon OpenStreetMap) dessiné en 3D avec photo aérienne, boutons « Prendre l'orientation de ce toit » et « Inverser le sens du toit », photo aérienne sous l'ombrière (IGN/Copernicus : l'export Esri est refusé). Réseau dans `Sources/Virex/UI/AdresseSolaireView.swift` ; le cœur donne les adresses des services et lit les réponses (`adresse.urls`, `adresse.lire`, `adresse.urlsBatiment`, `adresse.batiment`). Sans internet, tout le reste marche comme avant. Vérifié : Montpellier (bâtiment 293 m², toit-terrasse) et Lyon (parking). 498 tests, selftest 65/0.
- À trancher à trois : le slogan « 100 % coupée d'internet » ; ces options (comme sous Windows) appellent des services en ligne quand on tape une adresse ou active le satellite. Le bâtiment dessiné à la main sur la photo (Windows) n'est pas porté.
- Suite du 30/11, « c'est moche » : onglet « Plan 3D » (Apple Plans, `Sources/Virex/UI/Plan3DView.swift` : relief et bâtiments en volume, épingle, emprise du bâtiment, rangées de l'ombrière à l'échelle, clic pour poser le parking) à côté de la carte d'ensoleillement ; tout rangé en cartes (« Lieu du projet », « Maquette en 3D ») ; commandes posées sur la carte et sur la maquette (zoom, satellite, barre du soleil), légende des couleurs, ciel qui suit l'heure, compteur de panneaux en pastille. Vérifié à Lyon (place Bellecour).
- Piège : build_app.sh lance tools/telecharger_ia.sh (3,4 Go) si ia/modele.gguf manque ; copier d'abord le dossier ia/ de l'app installée.
- Suite du 30/11 : nouveau slogan « Du calcul au schéma, tout le dimensionnement énergétique et fluidique » (plus de « IA » ni de « coupée d'internet ») : Mac, accueil Windows (`HomeView.cs`, non compilé), README, CLAUDE.md. Plan 3D pour Windows : page MapLibre prête (`windows/Virex.Windows/Assets/plan3d/index.html`, essayée sur Mac) et marche à suivre dans `collab/annonces/2026-11-30-plan-3d-windows.md` (WebView2, sans clé).
- Suite du 30/11 : maquette 3D refaite avec SceneKit (`Sources/Virex/UI/Maquette3DRendu.swift` : vraie profondeur, soleil et ombres douces, textures dessinées : tuiles, cellules, capteurs, enrobé, herbe ; ciel selon l'heure ; caméra en orbite). Solaire thermique (sol.cesi, sol.simulation) : plan 3D + adresse (site le plus proche, API `solaire.thermique`) et maquette avec les capteurs (plans vitrés ou tubes). Vérifié sur la simulation solaire. Reste à voir à l'écran : ombrière et bâtiment réel avec le nouveau rendu ; « panneau(x) » encore écrit dans une ligne pour le thermique.
- Suite du 30/11 : maquette avec « Vue réelle (Plans) » (Apple Plans 3D, panneaux et capteurs tracés à leur place, emprise du bâtiment) quand le lieu est connu (bâtiment réel ou parking) ; maquette dessinée en second onglet. Non vérifié à l'écran (pas d'accès à l'écran à ce moment). Windows : piste Google Photorealistic 3D Tiles + CesiumJS ajoutée à l'annonce (clé Google à décider).
- Suite du 30/11 : lecture du toit par l'IA embarquée (`core/LectureToit.cs`, API `ia.lireToit`, 3 tests ; carte « Lecture du toit par l'IA » sur Mac : photo IGN, contour jaune, obstacles marqués, faîtage lu → pan exposé, panneaux qui évitent les obstacles). Essai Montpellier : lecture en moins d'une minute, confiance faible. Rendu maquette : occlusion ambiante, chants des panneaux, débords de toit ; vue réelle avec « Panneaux sur le toit » (à plat) ou « Relief 3D ».
- Thomas juge que la maquette ne représente pas le bâtiment et que la vue Apple ne suffit pas. Piste proposée : Google (tuiles 3D photoréalistes + Solar API) dans CesiumJS, même page sur Mac et Windows ; repli gratuit : LiDAR HD de l'IGN pour la forme des toits en France. Décision et clé Google à voir à trois.
- Suite du 30/11, « IGN gratuit d'abord » : maquette bâtie sur le relief LiDAR HD de l'IGN (`core/ToitLidar.cs`, API `toit.urls` / `toit.lidar`, tests `ToitLidarTests`) : pans réels du toit (plans ajustés, contours nets), obstacles (cheminées), pose des modules sur les vrais pans, carte « Toit relevé au LiDAR » et bouton « Prendre le meilleur pan pour le calcul » (PV : inclinaison + orientation ; thermique : pente + écart au sud). Voisins : BD TOPO (rayon 60 m) en blocs blancs ; arbres : carte des classes LiDAR (végétation) en couronnes. Ombrière : arbres et voisins autour du parking. Vérifié à Montpellier (pans relevés, 8 panneaux sur le pan sud-est). Reste : cadrage de la caméra, page qui défile seule pendant les essais, vérification d'une maison individuelle et d'un parking.
- Suite du 30/11 : rendu repris (« pas acceptable ») : arêtes fines sur les volumes bâtis, ombres sans rayures (occlusion coupée, biais d'ombre), plus de HDR qui brûlait les blancs, voisins gris clair ombrés, photo du sol fondue sur les bords, arbres arrondis et plus petits, obstacles filtrés (12 plus gros, ≥ 0,6 m), pans de plus de 60° retirés, caméra plus plongeante, heures et soleil plus petits. Vérifié à Montpellier en plein écran. Reste : essai sur une maison individuelle (toit simple) et sur un parking.
- Suite du 01/12 : rendu de la maquette travaillé sur images (nouvel essai sans écran : `Virex --maquette <dossier> "<adresse>" ["parking:<adresse>"]` → PNG). Corrigé : photo du sol fondue (vraie transparence), murs sans rayures (un trait aux coins seulement), sommets des pans collés au contour et fusionnés (plus de fentes), bord des murs pris sur le plan du pan (plus de pointes), sous-toit sombre, grand toit plat d'un seul tenant, arbres proportionnés et espacés (3,5 m), parking avec les bâtiments BD TOPO, contours LiDAR des voisins simplifiés à 1 m. Cœur : lissage médian du toit avant découpe, plans finaux sur les mesures brutes, fusion des pans voisins (12°, 0,35 m). Essais : maison ancienne (Lavérune), bâtiment commercial et parking (Baillargues). 503 tests réussis.


## 01/12/2026 — Module climat (DJU et température de base)
- Demande : DJU valables en Europe et température extérieure de base, avec la localisation du module solaire.
- Fait : core/Climat, écran Mac « Climat du lieu », table française à vérifier, rapport RAPPORT-CLIMAT.md.
- Reste : vérifier la table sur la norme, écran Windows, autres pays.

### 30/11/2026 — Schémas électriques fiables (branche thomas/elec-regles)
- Audit des schémas électriques (`collab/thomas/AUDIT-ELEC.md`) puis recherche normative (`docs/elec/nf-c-15-100-regles-virex.md`, série août 2024).
- Décisions de Thomas : logement seul ; gravité selon la certitude (confirmé = erreur, probable = avertissement, non confirmé = contrôle impossible) ;
  aucune valeur par défaut (puissance, plaque signalétique, hors tableau 10-1F : « à calculer ») ; pas de seuil en m² pour les différentiels.
- `core/Elec/` : 26 règles VX sourcées (`Regles.cs`), vérificateur à 3 niveaux, valeurs de la norme en un seul endroit (`Normes.cs`), adaptateurs :
  unifilaire, tableau réalisé, câblage et calculateur « Tableau électrique » passent par les mêmes règles.
- Audit corrigé : A1-A7, B1-B9 (chacun son test), C1-C3 par l'arbre d'amont et la mise en page du cœur (`Plan.cs`, folios A3, cartouche, terre, AGCP, parafoudre).
- Export AutoCAD : écrivain DXF commun (`core/Dxf.cs`, DXF des P&ID inchangé à l'octet), `DxfElec.cs` (blocs ELEC_*, valeurs en attributs, calques ELEC-*).
- Références : `core.tests/reference/elec/` (T3, maison borne + PAC, tableau réalisé à erreurs) ; `tools/elec/verifier_dxf.py` relit les DXF avec ezdxf : OK.
- Windows et Mac dessinent le plan du cœur et exportent le DXF des 3 vues. Mac compilé, selftest 0 échec, images vérifiées ; Windows non compilé (Ethan).
- 534 tests réussis. Référence `elec.tableau` régénérée par le cœur (champ surface retiré) : à confirmer depuis l'app Mac (`Virex --reference`).

## 01/12/2026 - Réunion des trois derniers fils (branche locale claude/virex-maj-complete-a6d6a2, non poussée)
- Réunis : mise à jour Mac et maquette 3D, module DJU (avec son travail non commité), schémas électriques (PR 52) et plans (PR 53).
- Références régénérées depuis le Mac (reference.json : tableau électrique, règles NF C 15-100 de 2024) ; pid-reference inchangée.
- Vérifié : 591 tests, selftest 65/0, rendus d'un schéma P&ID et d'un plan de câblage.
- Vu au rendu : textes qui débordent des petites boîtes du plan de câblage.

- Suite du 01/12 : maquette simple (demande de Thomas : « analyser la forme, les dimensions, l'orientation de la toiture et reconstruire lisse »). Cœur `core/MaquetteSimple.cs` (API `maquette.simple`, tests `MaquetteSimpleTests`) : contour BD TOPO ramené à 1 à 4 rectangles alignés sur les murs ; forme du toit (deux pans, quatre pans, un pan, plat), pente et sens relevés sur les pans LiDAR, sinon lus par l'IA, sinon déduits des hauteurs BD TOPO (égout `hauteur`, faîtage `altitude_maximale_toit` − `altitude_minimale_sol`, nouveau champ `Batiment.faitage`) ; débords de toit, acrotère, cheminées (LiDAR et IA) ; modules posés sur les pans exposés, rangées centrées ; toit plat : rangées inclinées. Mac : la maquette du bâtiment réel utilise ce modèle ; l'IA lit le toit d'office dès que l'adresse est connue (plus de bouton), la maquette en tient compte ; carte « Maquette reconstruite » (résumé et « Prendre ce toit pour le calcul »). Ombrière : vrai parking OpenStreetMap (`core/Parkings.cs`, `parking.requete` / `parking.lire` / `parking.placer`), rangées le long de la grande longueur, place libre hors des bâtiments, scène centrée sur le parking ; serveur Overpass maps.mail.ru ajouté (overpass-api.de saturé). Essais en image : Lavérune (toit à quatre pans net), Baillargues (toit plat, parking). 507 tests réussis. Non vérifié dans l'interface (contrôle de l'ordinateur coupé dans les réglages).
- Suite du 01/12, reprise depuis `thomas/virex-reunion` (avance rapide). Toit « jamais dans la bonne orientation » : à l'adresse donnée par Thomas (Palau-del-Vidre), la maquette tirée du LiDAR est juste (faîtage nord-sud) ; mais l'app montrait d'abord un toit deviné (faîtage dans la longueur) avant le relevé laser, et les voisins de la rangée étaient des blocs plats. Corrigé : la maquette attend la fin du relevé laser (« Relevé laser de l'IGN en cours… », photo seule en attendant) ; sans laser, maison mitoyenne → faîtage perpendiculaire aux murs partagés (test `MaisonDeRangee`) ; voisins BD TOPO reconstruits par le cœur avec leurs hauteurs (toits gris clair). Contrôle en image : `Virex --maquette` écrit aussi `controle-N.png` (photo IGN, contour jaune, arêtes du toit en rouge) et une vue de dessus. Page photovoltaïque, ombrière et solaire thermique disposées comme sous Windows (carte 3/5 et maquette + prix 2/5 en haut ; saisie 2/5 et résultats 3/5 dessous). 596 tests réussis. Non vérifié dans l'interface (contrôle de l'ordinateur coupé).
- Suite du 01/12 : adresse postale mal placée (point au portail : l'app prenait la maison du voisin). Le bâtiment retenu est maintenant le plus grand bâtiment de la parcelle cadastrale de l'adresse (Parcellaire Express de l'IGN, `AdresseSolaire.urlParcelles` / `lireParcelles` / `choisirBatiment`, test `BatimentDeLaParcelleDeLAdresse`) ; sinon le plus proche. Et dans « Plan 3D », un clic sur un autre bâtiment le prend pour le projet (« Pas le bon bâtiment ? Clique sur le bon. »). Essai sur une maison d'un membre de l'équipe (adresse non notée ici) : bonne maison, faîtage juste. 597 tests réussis.
- Suite du 01/12 : orientation des toits pas toujours juste, maisons floues, photo écrasée sous la maquette (demande de Thomas). Cœur : le toit se décide maintenant volume par volume sur les pans LiDAR qui tombent dans chaque rectangle (maison en L : chaque aile son faîtage, test `MaisonEnLChaqueAileSonFaitage`), avec la même règle que pour toute la maison (`FormeParQuadrants` : un pan de croupe caché par un arbre ne fait plus un toit à deux pans). Mac : plus de photo aérienne sous la maquette (maquette simple et nette : sol clair, voisins gris, arbres) ; vue par défaut nord en haut (maquette et Plan 3D). Contrôle sur 8 maisons (photo IGN + arêtes du modèle) : 8 justes après correction (un toit à quatre pans était dessiné à deux pans ; un toit vu en pente sur la photo est plat d'après le laser). 598 tests réussis, selftest 65/0, app installée. Non vérifié dans l'interface (contrôle de l'ordinateur coupé).
