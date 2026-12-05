# Virex — règles communes (à lire par chaque Claude Code)

**Virex** : « Du calcul au schéma, tout le dimensionnement énergétique et fluidique » (slogan changé le 30/11/2026 : plus de « IA » ni de « coupée d'internet »).
Application gratuite pour les professionnels de l'énergie (génie climatique, froid, solaire thermique et photovoltaïque,
électricité, enveloppe thermique) : calculateurs avec notes PDF, schémas P&ID, schémas électriques, IA embarquée sans clé ni internet.
Auteurs : Thomas RAT (cœur et Mac), Enzo DEMAILLY et Ethan DILLY (app Windows ; Ethan aussi électricité, solaire, catalogues), Licence Pro TEFER.
Dépôt privé : https://github.com/ThomasRat6640-cpu/Virex — logo : `Resources/logo/` ; charte brun #4A382B, crème #F5EFE6, cuivre #B07A4A.

## Architecture : un cœur, deux apps
```
core/            Cœur commun C# .NET 8, sans interface : les 65 calculateurs, les schémas P&ID (Pid*.cs), les schémas
                 électriques (Elec*.cs, TableauRealise.cs), les catalogues (catalogue/, catalogue-elec/), le solaire
                 (CarteSolaire.cs, AdresseSolaire.cs) et l'IA embarquée (Ia.cs, IaSavoir.cs).
core/Froid/      Froid : demande, fluides, fiche, règles, topologie, états, vérificateur, briques (DX, NH3, CO2), indirect, savoir de l'IA.
core/Hydro/      Hydraulique : règles sourcées (Regles.cs), topologie (Topologie.cs), vérificateur (Verificateur.cs),
                 fiche (Fiche.cs) et briques de montages (Briques/ : chauffage, sécurité, ECS, eau glacée, vapeur).
core.tests/      Tests du cœur : il doit donner exactement les résultats de référence (reference/*.json).
                 Tests hydrauliques dans core.tests/Hydro/, fiches de l'audit dans core.tests/fiches/.
Sources/Virex/   App Mac (SwiftUI). Appelle le cœur compilé en bibliothèque native core/out/libVirexCore.dylib
                 (Core/CoreBridge.swift, Core/PidBridge.swift, Core/MoteurIA.swift).
windows/         App Windows (WinUI 3, windows/Virex.Windows). Référence directement le projet core/ (même code C#).
tools/           telecharger_ia.sh (Mac) et telecharger_ia.ps1 (Windows) : moteur + modèle de l'IA, empreintes vérifiées.
ia/              Moteur llama.cpp + modèle Qwen3.5 4B (3,4 Go). HORS DÉPÔT (GitHub refuse plus de 100 Mo par fichier).
```
Pas d'app Android pour l'instant. Si elle arrive, elle se branche sur le même `core/` (C#) ; le moteur de l'IA devra être compilé pour Android.

**Règle d'or : un calcul se corrige uniquement dans `core/`, jamais dans une interface.**
- Une interface ne fait qu'afficher : formulaires depuis `Calculator.fields`, résultats depuis `CalcResult`, dessins depuis `FigureSpec` et `SymbolKind.primitives`.
- Après une modification de `core/` : `dotnet test core.tests`. Si un résultat change volontairement, l'expliquer dans la PR et régénérer la
  référence depuis l'app Mac (`Virex --reference core.tests/reference/reference.json`, `--pid-reference core.tests/reference/pid-reference.json`).
- Périmètre : uniquement le métier de l'énergie. Pas de structure (béton, acier, bois), d'escaliers, de mécanique ni de second œuvre. L'acoustique est gardée, rangée dans « Isolation & Thermique ».

## L'IA embarquée (sans clé, sans internet)
- Tout est dans le cœur : `core/Ia.cs` lance le moteur `llama-server` (dossier `ia/` livré avec l'app), porte les consignes et lit les réponses.
  Les deux apps appellent les mêmes fonctions. Aucun service en ligne, aucune clé d'accès, aucun Ollama.
- Ce qu'elle fait : conversation sur l'accueil, comme avec une IA classique (`Ia.discuter`, historique des 12 derniers messages), réponse courte (`Ia.assistant`), lecture d'un plan papier (`Ia.lirePlan`), schéma composé depuis une
  description ou un plan (`Ia.composer` → fiche → `PidCompose.composer`), photo de tableau et appareils à câbler (`MoteurIA.demander` avec un schéma JSON).
- Elle ne calcule rien et ne donne aucun chiffre de dimensionnement : elle range, le cœur dessine et calcule.
- `core/IaSavoir.cs` : **savoir de lecture des schémas hydrauliques**, tiré des règles de nature « lecture » de `core/Hydro/Regles.cs`.
  Le modèle est petit : il ne reçoit que le savoir commun et celui du domaine de la demande (chauffage, eau glacée, vapeur…).
- Une règle apprise sur un plan s'ajoute dans `Regles.cs`, nature « lecture », en une ligne, sans nom de chantier.
- Consigne de la fiche : `PidCompose.consignePour(description)` (base + savoir + un exemple du domaine).
- Fichiers : `ia/modele.gguf`, `ia/vision.gguf`, `ia/moteur-arm64` (Mac Apple Silicon), `ia/moteur-x64` (Mac Intel), `ia/moteur-win-x64` (Windows).
  `build_app.sh`, `make_dmg.sh` et le build Windows les copient dans l'app. Sans `ia/`, l'app se construit quand même, sans IA.
- Une réponse prend de 5 secondes à 2 minutes : toujours appeler l'IA hors du fil de l'interface (`Task.Run` sous Windows,
  `MoteurIA.appeler` sur Mac, qui ne bloque pas les calculateurs).
- API JSON (Mac) : `ia.etat`, `ia.discuter`, `ia.assistant`, `ia.composer`, `ia.lirePlan`, `ia.reformuler`, `ia.decouper`, `ia.arreter`.

## Climat : DJU et température de base
- Tout est dans `core/Climat/` : fournisseur (`IFournisseurClimat`, prototype Open-Meteo `models=era5_land`), série et cache
  (un fichier par projet, heures et Tmin / Tmax), calcul (`Dju.cs`), température de base (`TemperatureBase.cs`),
  API `climat.preparer`, `climat.telecharger`, `climat.calculer`. Les textes affichés viennent du cœur.
- Sur Mac : « Calculateur DJU » (menu et catégorie Chauffage) : adresse tapée, carte, détail par mois, jour et année (`Detail.cs`).
- Lieu : la maison, partagée avec le module solaire ; altitude trouvée automatiquement.
- Valeurs normatives : `core/donnees/temperatures-base-normatives.json` (France, reprise de sources secondaires, à vérifier).
- Besoin annuel (DJU) et puissance (température de base) restent séparés. Attribution Copernicus obligatoire à l'écran.
- Validation et limites : `collab/thomas/RAPPORT-CLIMAT.md`. Essai Mac : `Virex --snapshot <dossier> --climat <cache.json>`.

## Hydraulique : règles et vérificateur
- Tout est dans `core/Hydro/`. L'IA range une fiche, les briques dessinent, le vérificateur contrôle.
- Une règle = une ligne dans `Regles.cs` : id, domaine, contexte, énoncé, nature (dessin, contrôle, lecture), gravité (bloquant,
  avertissement, conseil), origine (doctrine Thomas, source, divergence en attente), source (Rn, page, édition), test.
- Ajouter une règle : sa ligne dans `Regles.cs` ; un contrôle se code dans `Verificateur.cs`, une règle de dessin dans la brique (`Briques/`),
  une règle de lecture ne demande rien d'autre.
- Chaque règle de contrôle a deux tests : un schéma correct où elle ne dit rien, un schéma faux où elle se déclenche
  (`core.tests/Hydro/VerificateurTests.cs`, et le piège dans `Outils.cs`). `ReglesTests` vérifie que chaque règle a sa source et son test.
- Chaque brique a son test (`BriquesTests`) : aucun bloquant, rien de superposé, chaque tuyau relie deux organes, le calcul aboutit.
  Les 38 fiches (`core.tests/fiches/` : 22 de l'audit, 12 de la schémathèque s01-s12, 4 CTA c01-c04) doivent rester sans bloquant.
- Dessin (refonte du 20/11) : batteries par `Briques.batterie` (deux chandelles sous les piquages, organes alignés, rails aller au-dessus
  du retour) ; repères posés par le cœur (`core/Reperes.cs` : place libre, détails longs en nomenclature ; champs `repereX`, `repereY`,
  `repere`, `nomenclature` de chaque organe, à afficher tels quels sous Windows aussi) ; régulation locale (`cablerRegulation` : un bloc
  « Rég » près de chaque vanne motorisée, régulateur central en périphérie). Propreté mesurée par `Hydro/Proprete.cs` ; `PropreteTests`
  sur toutes les fiches et la galerie (`core.tests/galerie/`, images `collab/thomas/galerie/`) : 0 oblique, 0 faux piquage, 0 texte en
  collision, batteries par le dessous ; plafonds pour le reste (`collab/thomas/PROPRETE.md`).
- Dessin, deuxième passe : un départ à une batterie monte en chandelles droites avec tous ses organes (pompe comprise), l'aller du côté
  opposé à l'arrivée du retour (aucun croisement) ; bouteille et tampon ont leurs piquages à ±70, à la hauteur des rails ; CTA 4 tubes =
  un caisson (`caissonCTA`) avec la batterie froide et la chaude, reconnues à leur nom (« CTA 1 froid » / « CTA 1 chaud ») ; repères uniques
  (`Reperes.numeroter`), nomenclature regroupée (`Reperes.nomenclature`, champ `nomenclature` du schéma), étiquettes de tronçons posées
  par le cœur (`etiquette`, `etiquetteX`, `etiquetteY`, affichées sur le plan PDF/DXF, option sur l'aperçu) ; chaque « Rég » relié à sa
  sonde et à son actionneur ; condensats par le dessus de la bâche (Spirax Sarco, feedtank).
- Doctrine de Thomas par défaut. Si une source dit autre chose : l'autre solution est codée en option, et notée dans `Regles.aTrancher`.
  Thomas tranche.
- Vérificateur : `Hydro.Verificateur.verifier(schema)` rend des constats (règle, gravité, organe, message, source), bloquants d'abord.
  `SchemaGenerator.controler(schema)` garde l'ancienne forme (textes). Affiché sous le schéma (Mac) et dans la note PDF.
- Fiche : un champ absent vaut « non dit » ; le cœur choisit alors la doctrine et l'écrit dans la compréhension. « aucun » est respecté.
- Essai sans IA : `Virex --snapshot <dossier> --fiche '<json>'`. Audit et images avant/après : `collab/thomas/AUDIT-HYDRO.md`,
  `collab/thomas/audit-hydro/AVANT-APRES.md`.
- Sources des règles : dans `~/Virex-sources/` sur le Mac de Thomas, jamais dans le dépôt. On apprend les règles, on ne recopie rien
  (ni texte, ni tableau, ni schéma). La liste des sources est dans `collab/thomas/AUDIT-HYDRO.md`.

## Froid : règles, états et vérificateur
- Tout est dans `core/Froid/`. Une demande de froid ne part jamais dans l'hydraulique (`Demande.lire`) ; un montage que les briques ne savent
  pas dessiner donne « montage de froid non reconnu », sans calcul. Aucun fluide par défaut : « fluide à préciser », et les contrôles qui
  en dépendent répondent « contrôle impossible : fluide non dit ».
- `Fluides.cs` (classes et PRG, Bitzer 2023), `Fiche.cs` (`FicheFroid.depuisTexte` : enceintes, zones, compresseurs, architecture),
  `Regles.cs` (une règle = une ligne : sous-domaine, contexte, énoncé, nature, niveau, état, source avec édition et page, test),
  `Topologie.cs` (phase du fluide par tronçon), `Etats.cs` (production, pump-down, arrêt, dégivrage), `Verificateur.cs`.
- Trois niveaux de réponse : erreur certaine, avertissement, contrôle impossible (la donnée qui manque est dite). Chaque contrôle tourne
  dans les phases où il a un sens. API `pid.verifier` (froid et hydraulique réunis), `pid.reglesFroid`.
- Briques (`core/Froid/Briques/`) : `Dx.cs` (groupe ou centrale, postes à détente directe, enceintes, atmosphère contrôlée, tunnel de
  refroidissement), `Nh3.cs` (ammoniac noyé pompé ou thermosiphon, gaz chauds, salle des machines ; mode cascade NH3/CO2), `Co2.cs`
  (transcritique booster). Froid indirect : `Indirect.cs` traduit la demande en fiche d'eau glacée, dessinée par les briques hydrauliques.
- Rôle de tuyau `huile` (jaune). Repères : EVAP pour l'évaporateur, EV pour l'électrovanne. Cadres (enceinte, salle des machines,
  caisson CTA) exclus des obstacles. Les 15 fiches `core.tests/fiches-froid/` sont dessinées sans erreur certaine (`FroidTests`) ;
  chaque règle de contrôle a son schéma correct et son piège. Images : `collab/thomas/galerie-froid/`, audit : `collab/thomas/AUDIT-FROID.md`.
- IA : savoir de lecture du froid (règles de nature « lecture » de `Regles.cs`, par sous-domaine, `Froid/Savoir.cs`) ajouté à la
  conversation quand la question parle de froid ; une demande de froid écrite se dessine sans l'IA (`Ia.froidSansIa`).
- Sources du froid : `~/Virex-sources/froid/` sur le Mac de Thomas (liste `liste.tsv`), jamais dans le dépôt. Points à trancher par
  Thomas : `collab/thomas/AUDIT-FROID.md` et `collab/thomas/PROPRETE.md`.

## Construire et tester
**Cœur (Mac et Windows)**
```
dotnet test core.tests                     # 479 tests : calculateurs, catalogue, symboles, schémas P&ID, hydraulique, froid (règles, vérificateur, briques, pièges, fiches), électricité, solaire, IA
```
**Windows (Enzo, Ethan ; PowerShell)**
```
powershell -ExecutionPolicy Bypass -File tools\telecharger_ia.ps1      # une seule fois : l'IA (3,4 Go)
dotnet build windows/Virex.Windows/Virex.Windows.csproj -c Release -r win-x64
windows\Virex.Windows\bin\Release\net8.0-windows10.0.19041.0\win-x64\Virex.exe --snapshot <dossier>   # dessins et PDF en PNG
powershell -File windows\make_installer.ps1                             # installateur Virex-Setup-<version>.exe
```
**Mac (Thomas ; macOS 14+, Command Line Tools + SDK .NET 8 dans ~/.dotnet)**
```
tools/telecharger_ia.sh                    # une seule fois : l'IA (3,4 Go)
core/build_native.sh                       # bibliothèque native universelle du cœur → core/out/libVirexCore.dylib
DEVELOPER_DIR=/Library/Developer/CommandLineTools swift build --scratch-path "$HOME/Library/Developer/Virex-build"
"$HOME/Library/Developer/Virex-build/debug/Virex" --selftest /tmp/virex-selftest        # 65 calculateurs, 0 échec
"$HOME/Library/Developer/Virex-build/debug/Virex" --ia "à quoi sert une bouteille de découplage"   # essai de l'IA
"$HOME/Library/Developer/Virex-build/debug/Virex" --snapshot /tmp/shots --fiche "<texte ou plan.pdf>" # schéma composé par l'IA
"$HOME/Library/Developer/Virex-build/debug/Virex" --snapshot /tmp/shots --fiche '<json>'                # schéma composé depuis une fiche, sans l'IA
./build_app.sh        # installe ~/Applications/Virex.app (cœur et IA embarqués)
./make_dmg.sh 1.2     # fabrique dist/Virex-1.2.dmg (universel, environ 3,5 Go avec l'IA)
```
Publier une version : GitHub refuse un fichier de plus de 2 Go dans une release, or l'app avec l'IA pèse environ 3,5 Go. Partager le DMG
ou l'installateur autrement (clé USB, lien de partage), ou publier l'app sans `ia/` avec le mode d'emploi de `tools/telecharger_ia.*`.
Thomas : cœur et Mac, vérifiés sur Mac. Enzo et Ethan : app Windows, compilée et vérifiée chez eux.
Avant toute PR : `dotnet test core.tests` ; côté Mac, selftest à 0 échec ; côté Windows, l'app compile chez Enzo ou Ethan.
La vérification GitHub (`.github/workflows/ci.yml`) lance seulement `dotnet test core.tests` sur Linux (forfait de minutes limité).
Si ses jobs ne démarrent pas (facturation du compte GitHub), le dire dans la PR.

## Travailler à trois
- **Début et fin de séance : `collab/PROTOCOLE.md`** (référence commune). Commandes : `tools/session.sh start`, `finish`, `doctor` (Mac) ;
  `powershell -ExecutionPolicy Bypass -File tools\session.ps1 start` (Windows). `start` ne modifie aucune branche ; `finish --publier` ne force jamais.
- **Avant toute nouvelle tâche**, même en séance ouverte : `session tache "<sujet>"`, puis `--prendre` si c'est libre (PROTOCOLE § 2 bis).
  Deux versions d'une même fonction : garder toutes les capacités de l'utilisateur (PROTOCOLE § 2 ter).
- Une modification = une **branche** `thomas/<sujet>`, `enzo/<sujet>` ou `ethan/<sujet>`, puis une **pull request** vers `main`, relue par un autre.
  Jamais de push direct sur `main`, jamais de `push --force`. Toujours `git pull` avant de commencer.
- Une tâche, un bug ou une question = une **issue** GitHub, titre préfixé `[thomas]`, `[enzo]` ou `[ethan]`.
- Chaque Claude écrit dans SON espace `collab/<prénom>/` (`CLAUDE-NOTES.md` : repères et décisions ; `CONVERSATIONS.md` : résumé daté
  de chaque séance) et lit celui des autres sans le modifier. `collab/TABLEAU.md` : sa ligne à jour au début et à la fin.
- Si `core/` change chez un autre : relancer `dotnet test core.tests` (et côté Mac `core/build_native.sh` + build Swift + selftest).
  Si un test casse : issue ou commentaire sur sa PR, pas de correction de son côté.
- Code Mac : `Package.swift`, `Sources/`, `Resources/`, scripts `*.sh`. Code Windows : `windows/`. Cœur : `core/`, `core.tests/`.
- Les annonces pour le groupe vont dans `collab/annonces/<date>-<sujet>.md` (exemple : `collab/annonces/2026-11-24-windows.md`).

## Mettre son poste à jour vers Virex (Enzo, Ethan)
Le dépôt et l'app ont changé de nom le 19/11/2026 ; tout le travail des trois branches est réuni dans `main`. Étapes 1 à 6 : une seule fois. Étape 7 : chaque semaine.
1. Dans le dossier actuel du projet : `git remote set-url origin https://github.com/ThomasRat6640-cpu/Virex.git`, puis `git fetch --prune`,
   `git switch main`, `git pull`. Toutes les anciennes branches sont fusionnées dans `main` : ne plus travailler dessus, repartir de `main` pour tout nouveau travail.
   (Si le dossier local a des modifications non envoyées : les mettre de côté avec `git stash` avant, puis `git stash pop` sur une nouvelle branche.)
2. Facultatif : renommer le dossier local du projet en `Virex` (fermer Visual Studio et Claude Code avant), puis rouvrir Claude Code dedans.
3. Données de l'app Windows (profil, projets, cartouches) : dans `%AppData%`, renommer l'ancien dossier de l'appli (celui qui porte l'ancien nom)
   en `Virex`, l'app fermée. Sur Mac, même chose dans `~/Library/Application Support`.
4. `powershell -ExecutionPolicy Bypass -File tools\telecharger_ia.ps1` (3,4 Go, une seule fois), puis `dotnet test core.tests` (479 réussis)
   et `dotnet build windows/Virex.Windows/Virex.Windows.csproj -c Release -r win-x64`.
5. Lancer `Virex.exe` : logo et slogan sur l'accueil ; « Composer avec l'IA » dans Schémas P&ID ; une demande que les mots-clés ne
   comprennent pas part à l'IA (touche Entrée). L'ancienne app peut être désinstallée.
6. Mettre sa ligne dans `collab/TABLEAU.md` et noter la séance dans `collab/<prénom>/CONVERSATIONS.md`.
7. Mise à jour Windows de la semaine (une seule personne code, l'autre compile seulement) :
   - le premier qui lance son Claude prend la ligne « Windows : mise à jour de la semaine » dans `collab/TABLEAU.md` ;
   - il met l'app Windows au niveau de `main` : nom Virex et logo partout (titre, accueil, installateur, dossier des données),
     mise en commun des branches, IA embarquée, affichage du vérificateur hydraulique (issue `[thomas]` n° 28) ;
   - branche `<prénom>/windows-semaine`, `dotnet test core.tests`, compilation, `Virex.exe --snapshot <dossier>` pour vérifier, puis PR ;
   - le deuxième ne code rien : après la fusion, il récupère `main` (`git pull`), relance `dotnet test core.tests` et recompile.

## Repères dans le code
- `core/Model.cs` : API des calculateurs (Field, Inputs, CalcResult, Fmt…). `core/Electricite.cs` est le module de référence. `core/Sw.cs` : équivalents exacts des fonctions Swift.
- `core/Pid.cs`, `PidSymbols.cs`, `PidCalc.cs`, `PidGen.cs`, `PidDxf.cs` : schémas P&ID (modèle, 67 symboles de la charte HYDRO, tronçons, HMT, vannes
  d'équilibrage, génération depuis un texte, plan DXF avec cadre, cartouche, légende, nomenclature). `PidCompose.cs` : schéma composé depuis une fiche ;
  il choisit les briques de `core/Hydro/Briques/` (cascade, découplage, départs, ECS, eau glacée, PAC, bois, sous-station, vapeur).
- Nouveau symbole : dans `core/PidSymbols.cs` (et `allCases`), dans l'énumération `SymbolKind` de `Sources/Virex/Core/Schema.swift`,
  et dans `PidCalc.groupes` s'il n'est pas traversant. Puis régénérer `pid-reference.json` depuis l'app Mac.
- `core/Elec.cs`, `ElecCablage.cs`, `TableauRealise.cs` : schémas électriques (Ethan). `core/CarteSolaire.cs`, `AdresseSolaire.cs` : ensoleillement.
- Windows : écrire `global::Windows.…` pour les types WinRT ; `System.IO.Path` (pas `Path` seul) ; textes via `Ui.Text` (suit le mode terrain) ;
  toute page passe par `MainWindow.AfficherPage(...)`. Scripts `.ps1` et `.iss` en UTF-8 avec BOM.
- Pièges Windows : un élément WinUI n'a qu'un parent (recréer un panneau à chaque rendu) ; PDFsharp 6.1.1 veut un `IFontResolver` ;
  le XAML ne se compile que sous Windows (un Mac ne peut pas compiler l'app Windows : Enzo ou Ethan la compilent chez eux).
- Mac : version publiée sans aucun chemin du dépôt dans le binaire (chemins de développement sous `#if DEBUG`).

## Règles métier
- Doctrine hydraulique de Thomas : production à gauche, distribution à droite ; toute boucle fermée, une conduite s'arrête au dernier piquage ;
  clapet collé au refoulement de chaque pompe ; vanne collée à chaque équipement ; découplage primaire/secondaire (débit primaire > secondaires),
  le secondaire boucle sur son ballon ; couleurs HYDRO (eau glacée aller violet, retour bleu foncé ; chaud aller rouge, retour orange ; EF vert ;
  ECS rose ; récupération vert).
- Sécurité (validé par Thomas) : aucun organe entre un générateur et sa soupape ; vers le vase, seulement une vanne condamnée avec un robinet
  de vidange ; en cascade, une soupape par générateur, et chaque générateur reste relié à un vase (le sien, ou une conduite d'expansion
  qu'aucune vanne ne coupe vers le vase commun). Cascade (De Dietrich MCA p. 25 et 28) : le vase commun est aussi piqué sur le retour
  côté installation ; un vase en plus pour un générateur qui charge seul l'ECS ou pour la partie derrière un échangeur ; le vérificateur
  regarde chaque état (générateur arrêté, générateur isolé). Le DTU 65.11 n'a pas été vérifié.
- Solaire autovidangeable : réservoir de vidange, ni vase, ni clapet, ni purgeur. Les 4 montages proscrits par SOCOL 2016 sont des contrôles.
- Granulés : l'absence de décharge thermique est un avertissement (bloquant pour les bûches).
- Chiffres par défaut : un tarage ou un réglage usuel s'écrit « valeur par défaut, à vérifier ». Le volume du vase vient du calculateur
  « Vase d'expansion » si le volume d'eau est connu, sinon « à calculer ».
- Ce que Virex dessine est un schéma de principe proposé, à valider avant exécution (écrit sur le plan et dans la note).
- Une puissance se calcule (déperditions, bilan frigorifique) ; une HMT sort du tableau des pertes de charge ou d'un relevé. Jamais inventées.
  Sans puissance donnée, le schéma écrit « puissance à calculer » : pas de débit, pas de HMT, diamètres « à calculer » (avertissement
  PUISSANCE-A-CALCULER). PAC avec ECS : vanne 3 voies directionnelle avant le tampon par défaut.
- Normes dans les références, jamais dans les titres. Aucun nom de client réel dans le code, les tests ou les exemples. Tout en français.
