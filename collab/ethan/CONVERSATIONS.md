# Séances d'Ethan avec son Claude

## 15/11/2026 — Arrivée sur le projet
- Demande : suivre le fichier d'arrivée donné par Thomas et tout installer.
- Fait :
  - Installation de Git, GitHub CLI et du SDK .NET 8 avec `winget`.
  - Connexion GitHub du compte `ethandilly63-web`, invitation de Thomas acceptée.
  - Dépôt copié dans `Documents\Virex`.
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

## 15/11/2026 — Schémas électriques (étape 2 : câblage de chaufferie)
- Demande : continuer avec le câblage électrique de chaufferie.
- Idée retenue : le câblage se déduit du schéma P&ID (même texte). Les liaisons de régulation du schéma disent quel régulateur câble quel appareil.
- Fait (issue 6, branche `ethan/cablage-chaufferie`, PR 8 en brouillon, bâtie sur la PR 7) :
  - Cœur : `core/ElecCablage.cs`, opération `elec.cablage`, 5 tests dans `core.tests/CablageTests.cs` (146 tests réussis).
  - Windows : onglet « Câblage de chaufferie » (`CablageView.cs`, `CablageDraw.cs`), schéma PDF, note PDF, lien vers le schéma hydraulique et vers le tableau électrique.
- Vérifié : tests, compilation, dessins et PDF relus avec `--snapshot <dossier> elec-`.
- Pas fait : boutons non testés clic par clic ; écran Mac ; enregistrement dans un projet ; cartouche ; DXF ; thermostats d'ambiance.
- Suite : faire valider par Thomas les câbles conseillés et le câblage de l'aquastat.

## 15/11/2026 — Câblage de chaufferie : lecture d'un schéma hydraulique en PDF
- Demande : pouvoir ajouter un schéma hydraulique en PDF pour dessiner le schéma électrique à partir de lui.
- Fait (PR 8) : bouton « Lire un schéma hydraulique (PDF)… » dans `CablageView.cs`. Il réutilise `PlanPapier.Lire` d'Enzo : même clé d'accès, même confirmation avant l'envoi.
- Vérifié : compilation. Pas vérifié : la lecture en ligne elle-même (pas de clé d'accès sur le poste d'Ethan pendant la séance).

## 15 et 16/11/2026 — IA locale (Ollama), crédits, import du schéma
- Demande : lire le schéma de chaufferie sans Claude. Fait (PR 8) : `PlanLocal.cs`, lecture par Ollama sur le PC, au choix avec Claude en ligne ; deux réglages ajoutés dans `Store.cs` (`LecturePlans`, `ModeleOllama`).
- Ollama 0.40.16 installé sur le poste d'Ethan avec `winget`. Aucun modèle téléchargé pour l'instant : la lecture locale n'a donc jamais été essayée sur un vrai schéma.
- Demande : ajouter « Ethan DILLY » après « Enzo DEMAILLY » partout dans le logiciel. Fait (PR 9, branche `ethan/credits`, bâtie sur `enzo/cartouches`) : cœur, notes PDF Windows et Mac, projet et installateur Windows, `make_dmg.sh`, `CLAUDE.md`. Fusionnée aussi dans `ethan/cablage-chaufferie`.
- Demande : que le bouton de lecture ouvre les fichiers du PC. Fait (PR 8) : le bouton « Importer un schéma hydraulique (PDF)… » ouvre tout de suite le sélecteur ; le fichier choisi est gardé si l'IA n'est pas prête.
- Vérifié : 146 tests, compilation. Pas vérifié : les clics dans l'application, la lecture par Ollama.

## 16/11/2026 — Câblage de chaufferie : tableau d'appareils et catalogue chaufferie
- Demande : remplacer la description par un tableau où l'on ajoute avec des « + » tous les éléments câblables d'une chaufferie, et pouvoir changer la référence de chaque matériel grâce à un catalogue chaufferie.
- Fait (PR 8) :
  - Cœur : `Cablage.types` (21 types d'appareils), `Cablage.catalogue` (références génériques : des technologies, pas des produits), `CablageInstallation`, `Cablage.compute(installation, références de l'utilisateur)`. La référence change le câble, les bornes et le compte des sorties. 149 tests.
  - Windows : palette de « + » par famille, tableau des appareils (repère, référence, régulateur), catalogue chaufferie de l'utilisateur (gardé dans `Store`), nomenclature du matériel dans la note.
  - L'import d'un schéma (PDF ou description) reste possible : il remplit le tableau.
- Essai d'Ollama (`gemma3:4b`, sans carte graphique) sur le plan P&ID d'exemple : 63 s, lecture fausse (chaudière fioul, solaire et groupe froid inventés). Conclusion : la lecture locale est une aide à corriger, le tableau à la main est la voie sûre.
- Pas vérifié : les clics dans l'application. Aucune marque réelle dans le catalogue fourni : c'est à l'utilisateur d'ajouter les siennes.

## 16/11/2026 — Catalogue chaufferie : sélection Thermador
- Demande : répertorier les références de matériel avec le Catalogue Général Thermador.
- Choix d'Ethan : une sélection fournie avec l'application (pas tout le catalogue), relevée sur le site public.
- Fait (PR 8) : 21 références dans `Cablage.Thermador()` (servomoteurs, circulateurs EVOSTA 3, aquastats, flussostats, thermostats, sondes AUTOMIX), chacune avec l'URL de sa page. Seules les références dont la tension et la commande sont écrites sur le site ont été gardées. 150 tests.
- Limites : relevé du 16/11/2026, désignations abrégées, prix non repris. Vannes de zone et vannes directionnelles non reprises (câblage non confirmé sur les pages lues).
- Décision laissée à Thomas (commentaire sur la PR 8) : une marque de distributeur a-t-elle sa place dans le cœur commun ?
- Demande suivante : que le catalogue soit une source de sélection de matériel. Fait (PR 8) : liste du catalogue avec recherche, un « + » par référence qui ajoute l'appareil au tableau avec sa référence ; lien vers la fiche du distributeur. Compilé, clics non testés.

## 16 et 17/11/2026 — Catalogue vérifié, lecture de plan sans IA, interface simplifiée (PR 16)
- Demandes : marques Siemens, Sauter, Distech Controls, De Dietrich, Grundfos, Wilo rangées par marque et désignation (PR 8) ; puis plus de références avec images, IA plus précise, interface plus simple.
- Catalogue : 107 références dans `core/catalogue/*.json`. Règle : le code doit être écrit dans le document cité (vérifié avec pdftotext). Les 30 références non confirmées de la PR 8 sont remplacées.
- Photos : affichées depuis la page du distributeur (choix d'Ethan), jamais copiées. Seul Thermador en donne pour l'instant ; sinon pictogramme.
- Lecture de plan : un PDF est lu sans IA par ses repères (PdfPig). Mesuré : 11/11, 9/9, 4/4. L'IA locale gemma3:4b fait 1/11, 1/9, 3/4 : elle ne sert plus qu'aux photos et scans.
- Interface : une recherche unique, 8 boutons, tableau en colonnes avec vignette, le reste replié.
- Pas vérifié : les clics, l'affichage réel des photos. Thomas doit dire si des marques ont leur place dans le cœur.
## 17/11/2026 — Tableau réalisé (PR 17)
- Demande : même principe que le câblage de chaufferie avec du matériel électrique (Schneider, Legrand, ABB, Hager, Siemens, Distech) et une IA qui lit la photo d'un tableau pour générer l'unifilaire et les étiquettes de repères.
- Fait : onglet « Tableau réalisé », cœur `core/TableauRealise.cs`, 49 références vérifiées (Distech n'a pas de protection modulaire), étiquettes PDF à l'échelle 1 (ligne de 100 mm), lecture de photo par la reconnaissance de texte de Windows puis IA en secours.
- Corrigé aussi : le plantage au deuxième ajout dans le câblage de chaufferie (PR 16).
- Vérifié : 160 tests, ajouts dans la fenêtre réelle, PDF des étiquettes mesuré. Pas vérifié : lecture sur une vraie photo de tableau (il en faut 2 ou 3, sans nom de client).
## 17/11/2026 — Catalogue électrique agrandi, carte solaire (PR 17, PR 18)
- Catalogue électrique : 157 références vérifiées (49 avant). Catalogue chaufferie : agrandissement commencé puis mis en pause à la demande d'Ethan.
- Panneaux solaires : carte de France interactive à la place de la liste des zones (PR 18). Calcul et référence Mac inchangés : la carte choisit une des 7 zones existantes. Vérifié dans la vraie fenêtre (Marseille 1 360, Lille 920, inclinaison 60° → 940 kWh/kWc/an).
- Vue 3D d'une installation : demandée puis retirée par Ethan, pas faite.
- Idée pour plus tard, à voir avec Thomas : valeurs par ville (PVGIS), ce qui change les champs du calcul.
- 17/11/2026 : vue 3D d'une installation simple ajoutée sous la carte solaire (PR 18), demandée par Ethan. Vérifiée dans la fenêtre réelle.

- 17/11/2026 : carte solaire par département (PVGIS au centre de chaque département, inclinaison optimale affichée), demande d'Ethan. Champ « dep » ajouté au calcul partagé : Thomas prévenu sur la PR 18. Vérifié dans la fenêtre réelle.

## 18 et 19/11/2026 — Panneaux solaires : Europe, adresse, vue 3D réaliste (PR 18) ; mât retiré (PR 20)
- Mise à jour du logiciel : branche locale `essai/version-complete` (non envoyée) qui assemble les branches de Thomas, d'Enzo et d'Ethan pour tester sur le PC d'Ethan.
- Demandes successives d'Ethan sur la page Panneaux solaires, toutes faites sur `ethan/carte-solaire` (PR 18) :
  - Adresse précise (BAN), épingle, bâtiment réel (BD TOPO) en 3D ; vue satellite IGN zoomable ; carte de France zoomable.
  - Vue 3D : photo aérienne au sol, façades (fenêtres, porte), toits en couleur, bâtiment dessiné à la main si inconnu, « inverser le sens du toit », choix des pans, compteur de panneaux et alerte « toit plein », course du soleil avec jauge horaire et animation, ombre portée, rayons parallèles, légende, plein écran.
  - Carte d'Europe : 45 pays et 712 régions avec leur valeur PVGIS, 197 villes, frontière française en noir, mer en bleu, zoom animé.
  - Adresse en France (drapeau) et hors de France (globe ; Photon et Nominatim d'OpenStreetMap), bâtiment OpenStreetMap à l'étranger.
  - Photos aériennes : sources nationales libres (France, Espagne, Suisse, Pays-Bas, Italie, Pologne, Tchéquie, Croatie, Belgique, NRW, Bavière), mosaïque Copernicus VHR 2018 (2 m) ailleurs.
  - Saisie PV en tableau, carte et 3D côte à côte, remarques et références sous la saisie, adresse et bâtiment dans la note PDF.
- Cœur modifié : `Soleil.cs`, `AdresseSolaire.cs`, `CarteSolaire.cs` (pays, régions, villes) ; dans `ecl.photovoltaique`, liste « Département ou pays » (+45 pays) et champ `region`. Aucun résultat de cas ne change ; `reference.json` modifié à la main : Thomas doit régénérer la référence depuis le Mac (commentaire sur la PR 18).
- Retrait du calculateur « Mât d'éclairage au vent » : PR 20 (110 calculateurs, 2 319 cas).
- Vérifié : 152 tests sur la branche, images de contrôle, essais dans l'appli (Clermont-Ferrand, Madrid, Genève, Rome). Pas vérifié : la fluidité ressentie du zoom ; un plantage WinUI vu une fois pendant un essai à Rome, non reproduit.
- Reste dans la seule branche d'essai : « Méthode et hypothèses » en bas de la page PV (touche le code d'Enzo, à refaire après sa fusion).

## 20/11/2026 — Mise à jour Windows de la semaine (branche ethan/windows-semaine, PR 32)
- Demande : poste mis à jour vers Virex, puis étape 7 de CLAUDE.md (ligne du TABLEAU libre : prise par Ethan).
- Vérifié sur main : `git pull`, 267 tests du cœur réussis, l'app Windows compile. Le nom Virex, le logo, le slogan, le dossier
  `%AppData%\Virex`, l'installateur et les appels à l'IA étaient déjà dans main (travail de Thomas).
- Fait :
  - Issue 28 : bloc « Contrôle hydraulique » sous le plan des schémas P&ID (vérificateur du cœur : bilan rouge/orange/vert,
    chaque constat avec organe et source, mention « schéma de principe proposé ») ; image de contrôle `pid-controle<n>.png`.
    La note PDF affichait déjà la vérification. Pas de palette de symboles sous Windows : rien à ajouter pour la famille « Vapeur ».
  - IA embarquée : téléchargée par la compilation (3,4 Go, empreintes vérifiées). La copie de `ia\` à côté de Virex.exe échouait
    (erreur MSB3024) : corrigée dans `Virex.Windows.csproj`. Essai : l'IA répond sous Windows en 35 s et propose le bon calculateur ;
    la réponse elle-même reste approximative (petit modèle).
  - Données : au premier lancement, `%AppData%\CalculLibre` est copié dans `%AppData%\Virex` (ancien dossier gardé). Vérifié.
- Vérifié : 267 tests, compilation avec l'IA, `Virex.exe --snapshot` complet (156 fichiers, aucun plantage).
- Pas fait : installateur (Inno Setup n'est pas installé sur ce PC) ; « mise en commun des branches » : toutes les branches d'Ethan
  sont déjà dans main, restent les PR de Thomas (hydro-schematheque, ia-assistant) et la PR 20 d'Ethan (mât), à relire par d'autres.
- Suite (20/11) : ce qui n'était pas fait.
  - Inno Setup 6 installé (winget). `windows\make_installer.ps1` : tests passés, publication autonome avec l'IA,
    `dist\Virex-Setup-1.0.0.exe` (2 Mo) + `dist\Virex-Setup-1.0.0-1.bin` (3,1 Go, à garder à côté). Vérifié : installation silencieuse
    dans un dossier d'essai, Virex démarre, l'IA est copiée ; désinstallation. Remarque : l'installateur relance Virex à la fin.
  - Version portable : `dist\Virex-portable-2026-11-20.zip` (3,2 Go, app + IA + LISEZMOI). Vérifié : extraite, Virex démarre,
    modèle de l'IA identique à l'original.
  - Rien de tout cela n'est dans le dépôt (trop lourd pour GitHub) : à partager par clé USB ou lien de partage.
