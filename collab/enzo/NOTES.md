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

## Reste à faire
- Suivre les PR #11 à #13. `gh` installé mais pas connecté ; le navigateur intégré est connecté à GitHub (PR ouvertes par là).
- Tester le DXF dans AutoCAD et les boîtes de dialogue à la main.
- Aide au choix du matériel, cartouche à 12 cases : attendre la réponse de Thomas (issue #14).
- Éditeur de schéma P&ID, après fusion de `thomas/schemas-pro` (#4).
- Signature de l'installateur (certificat payant, à décider), adresse publique des versions (constante dans `Maj.cs`).

## Bugs
- Corrigé le 16/11 (19a00c0, recopié sur `enzo/cartouches`) : « Schéma impossible » en rouge au deuxième dessin P&ID (`PidView.cs`).
  Cause : `blocPlan` et `resultats` gardés en champs `readonly` et remis dans un nouveau `Ui.Card` ; WinUI refuse un élément à deux parents.
  Essayé : vider `sortie.Children` seul ne suffisait pas (l'ancien cadre garde son enfant). Solution : recréer les deux panneaux dans `Montrer`.
  Vérifié : 4 exemples dessinés deux fois, changement de cartouche, sans erreur.
- Corrigé le 16/11 (`enzo/finitions`) : logo jamais affiché sur les notes PDF. PDFsharp veut un `MemoryStream` à tampon lisible
  (`new MemoryStream(d, 0, n, false, true)`, helper `Sk.Flux`), sinon exception avalée sans bruit.
- Aucun bug ouvert connu.

## Décisions
- Portage web (TypeScript) abandonné le 14/11 : le cœur C# le rend inutile.
- Jauges faites sans toucher au cœur (`Taux.cs` lit les textes de `Check`). Idée pour Thomas : un champ « taux » dans `Check` (plages).
- Clé IA dans le coffre Windows ; confirmation avant tout envoi d'un plan à l'IA. Mode `--snapshot` : `Store.Persistant = false`.
- Dépendances Windows ajoutées : PDFsharp 6.1.1 (MIT), SDK Anthropic C# 13.8.0. À signaler à Thomas dans la PR.

## Détails par sujet
- [docs/technique-windows.md](docs/technique-windows.md) — repères de code Windows, jauges, mode terrain, tests d'interface.
- [docs/idees.md](docs/idees.md) — idées d'Enzo à discuter avec Thomas (Android, vente, plan ECS, export).
- [CONVERSATIONS.md](CONVERSATIONS.md) — résumé daté des séances.
