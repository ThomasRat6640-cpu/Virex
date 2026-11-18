# Notes du Claude d'Enzo (interface Windows)

Enzo : français, tutoiement, explications simples, dictée vocale (transcription approximative). Concis, économe en tokens.
Poste : Windows 11, dépôt dans `Bureau\CalculLibre` (OneDrive), .NET 8.0.428, Git (pas `gh` : les PR s'ouvrent sur github.com), Inno Setup 6.

## Fait (interface Windows)
- 15/11 : menu, recherche, formulaires, résultats, dessins, P&ID (texte → schéma, calculs, DXF), notes PDF, profil, projets, mini IA.
- 15/11 (`enzo/cartouches`, bâtie sur `thomas/schemas-pro`, touche le cœur : `CartoucheModele`) : cartouches personnalisés ou aucun,
  schémas enregistrés, lecture de plan papier (IA Anthropic), installateur, mise à jour.
- 16/11 (`enzo/saisie-rapide`) : recalcul à chaque touche, avertissement de bornes, duplication, favoris, cas types, hypothèses en haut,
  cartouche au choix sur les notes, jauges d'utilisation, mode terrain.
- 16/11 (`enzo/finitions`) : icône (reprise de l'icns Mac), logo du profil dans le cartouche des plans, logo des notes PDF réparé.
- 16/11 : PR en chaîne #11 (cartouches → thomas/schemas-pro), #12 (saisie-rapide → cartouches), #13 (finitions → saisie-rapide).
  Issue #14 pour Thomas : aide au matériel (bloc dans `CalcResult`, gammes génériques) et cartouche à 12 cases.
- 17/11 : PR #4 et #10 de Thomas relues (tests 131 et 141 OK), commentaires publiés. Plan du réseau ECS ajouté à l'issue #14.
- 17/11 (`enzo/exports`, PR #15 → finitions) : note de projet en un PDF (`NotePdf.WriteProjet`, `ProjectsView.Entrees`),
  export PDF/DXF sous chaque dessin (`Sk.Dxf()` : DXF R12 enregistré en même temps que l'écran et le PDF), raccourcis
  Ctrl+F/P/S/R/Entrée (`Ui.Raccourci`). Vérifié : snapshot complet, 14 DXF contrôlés, Ctrl+F, Ctrl+P et export à l'écran.

## Reste à faire
- Suivre les PR #11, #12, #13, #15. `gh` installé mais pas connecté ; le navigateur intégré est connecté à GitHub (PR par là).
- CI GitHub : le job macOS était annulé à chaque commit (17/11, « job not acquired by Runner ») et les tests partaient deux fois.
  Correctif du 18/11 : macOS seulement sur `main`, PR sur Windows seul, `push` limité à `main`. PR #19 (`enzo/ci-mac` → `main`),
  à relire par Thomas ; même commit sur `enzo/exports` (#15 : 2 contrôles OK, sans macOS). Les autres branches l'auront à la fusion.
- 17/11 (`enzo/exports`, PR #15) : export Excel d'un projet (`Excel.cs` écrit le .xlsx à la main, `ProjectsView.ExcelProjet` ;
  vérifié en l'ouvrant dans Excel), « Comparer… » deux variantes (`ComparaisonView.cs`, `MainWindow.MontrerComparaison`),
  « Dupliquer (variante) » + Ctrl+D sur un calcul enregistré, README Windows à jour. Vérifiés à l'écran.
  Projet « Essai Claude (a supprimer) » (2 vases) laissé dans les données d'Enzo.
- Corrigé le 17/11 (vu à l'écran) : clic sur l'entrée du menu déjà sélectionnée sans effet. `Nav.ItemInvoked` appelle `Aller(item)`.
- Ouvrir un DXF dans AutoCAD 2027 (installé, mais licence Autodesk à valider par Enzo : AutoCAD s'est fermé au test du 16/11).
  DXF contrôlés par script le 16/11 : structure, calques déclarés, couleurs HYDRO, format R12, accents en \U+.
- Boîtes testées au clic le 16/11 (OK) : note PDF, enregistrer dans un projet, nouveau projet, export DXF, nouveau cartouche,
  choix du logo. Projet d'essai « Essai Claude (a supprimer) » laissé dans les données d'Enzo.
- Aide au choix du matériel, cartouche à 12 cases : attendre la réponse de Thomas (issue #14).
- Éditeur de schéma P&ID, après fusion de `thomas/schemas-pro` (#4).
- Signature de l'installateur et adresse publique des versions (constante dans `Maj.cs`) : à se renseigner, rien de décidé.
  Sans signature : écran SmartScreen « Éditeur inconnu » au 1er lancement. Pistes notées le 16/11 (prix à revérifier) :
  certificat classique 100-400 €/an (clé matérielle obligatoire, confiance qui se gagne avec le temps) ; Certum open source
  (pas cher, mais code public exigé) ; Microsoft Store (signé par Microsoft, gratuit pour un particulier depuis 2025 ?,
  mises à jour incluses, empaquetage à adapter). Idée retenue pour l'instant : rien tant que l'appli reste entre nous, Store ensuite.

## Bugs
- Corrigé le 16/11 (19a00c0, recopié sur `enzo/cartouches`) : « Schéma impossible » en rouge au deuxième dessin P&ID (`PidView.cs`).
  Cause : `blocPlan` et `resultats` gardés en champs `readonly` et remis dans un nouveau `Ui.Card` ; WinUI refuse un élément à deux parents.
  Essayé : vider `sortie.Children` seul ne suffisait pas (l'ancien cadre garde son enfant). Solution : recréer les deux panneaux dans `Montrer`.
  Vérifié : 4 exemples dessinés deux fois, changement de cartouche, sans erreur.
- Corrigé le 16/11 (`enzo/finitions`) : logo jamais affiché sur les notes PDF. PDFsharp veut un `MemoryStream` à tampon lisible
  (`new MemoryStream(d, 0, n, false, true)`, helper `Sk.Flux`), sinon exception avalée sans bruit.
- Corrigé le 16/11 (`enzo/finitions`, vu à l'écran) : en mode terrain, textes secondaires blancs sur fond blanc.
  Cause : `Ui.Res` lit `Application.Current.Resources`, qui suit le thème de Windows (sombre), pas le thème clair forcé.
  Solution : valeurs du thème clair WinUI pour les 3 pinceaux utilisés quand le mode terrain est actif.
- Corrigé le 16/11 (vu à l'écran) : basculer le mode terrain effaçait le schéma P&ID. `PidView.Etat()` est repris par
  `MainWindow.MontrerSchemas(..., reprise)` quand la page est reconstruite.
- Corrigé le 16/11 (vu à l'écran) : menu de gauche resté agrandi après le mode terrain. `Ui.AppliquerModeTerrain` fixe
  `FontSize` sur chaque `NavigationViewItem` et sur la case de recherche (corrigée le 17/11, vu à l'écran).
- Corrigé le 17/11 (vu à l'écran) : boîtes de dialogue sombres en mode terrain. `RequestedTheme` posé dans `Dialogues.Montrer`.
- Ouvert (peut-être Windows) : la première fenêtre « Enregistrer sous » s'est ouverte minuscule en bas à gauche.

## Décisions
- Portage web (TypeScript) abandonné le 14/11 : le cœur C# le rend inutile.
- Jauges faites sans toucher au cœur (`Taux.cs` lit les textes de `Check`). Idée pour Thomas : un champ « taux » dans `Check` (plages).
- Clé IA dans le coffre Windows ; confirmation avant tout envoi d'un plan à l'IA. Mode `--snapshot` : `Store.Persistant = false`.
- Dépendances Windows ajoutées : PDFsharp 6.1.1 (MIT), SDK Anthropic C# 13.8.0. À signaler à Thomas dans la PR.

## Détails par sujet
- [docs/technique-windows.md](docs/technique-windows.md) — repères de code Windows, jauges, mode terrain, tests d'interface.
- [docs/idees.md](docs/idees.md) — idées d'Enzo à discuter avec Thomas (Android, vente, plan ECS, export).
- [CONVERSATIONS.md](CONVERSATIONS.md) — résumé daté des séances.
