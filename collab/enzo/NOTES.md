# Notes du Claude d'Enzo (interface Windows)

Enzo : français, tutoiement, explications simples, dictée vocale (transcription approximative). Concis, économe en tokens.
Poste : Windows 11, dépôt dans `Bureau\CalculLibre` (OneDrive), .NET 8.0.428, Git (pas `gh` : les PR s'ouvrent sur github.com), Inno Setup 6.

## Fait (interface Windows)
- 15/11 : menu, recherche, formulaires, résultats, dessins, P&ID (texte → schéma, calculs, DXF), notes PDF, profil, projets, mini IA.
- 15/11 (`enzo/cartouches`, bâtie sur `thomas/schemas-pro`, touche le cœur : `CartoucheModele`) : cartouches personnalisés ou aucun,
  schémas enregistrés, lecture de plan papier (IA Anthropic), installateur, mise à jour.
- 16/11 (`enzo/saisie-rapide`) : recalcul à chaque touche, avertissement de bornes, duplication, favoris, cas types, hypothèses en haut,
  cartouche au choix sur les notes, jauges d'utilisation, mode terrain.

## Reste à faire
- Ouvrir les PR de `enzo/cartouches` et `enzo/saisie-rapide` (github.com, `gh` absent).
- Tester le DXF dans AutoCAD et les boîtes de dialogue à la main.
- Aide au choix du matériel (avec Thomas : données dans le cœur).
- Éditeur de schéma P&ID, après fusion de `thomas/schemas-pro`.
- Icône de l'appli, signature de l'installateur, adresse publique des versions pour la mise à jour (constante dans `Maj.cs`).
- PDF du plan seul avec cartouche ; logo et plus de 8 cases dans le cartouche.

## Bugs
- Corrigé le 16/11 (19a00c0, recopié sur `enzo/cartouches`) : « Schéma impossible » en rouge au deuxième dessin P&ID (`PidView.cs`).
  Cause : `blocPlan` et `resultats` gardés en champs `readonly` et remis dans un nouveau `Ui.Card` ; WinUI refuse un élément à deux parents.
  Essayé : vider `sortie.Children` seul ne suffisait pas (l'ancien cadre garde son enfant). Solution : recréer les deux panneaux dans `Montrer`.
  Vérifié : 4 exemples dessinés deux fois, changement de cartouche, sans erreur.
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
