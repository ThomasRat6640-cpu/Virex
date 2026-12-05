# Air humide : PR 59 (Ethan) et PR 72 (Thomas)

Comparaison du 05/12/2026, par lecture du code et de l'historique. Aucune capture Windows n'a encore été faite.
PR 59 = `0fd6497`, PR 72 = `297ae57`. `0fd6497` est un ancêtre de `297ae57` ; le candidat Windows `4b93588` contient aussi ces apports.

| Ce que l'utilisateur peut faire | PR 59 | PR 72 / candidat | Preuve |
|---|---|---|---|
| Voir les six courbes passant par un point (Windows) | oui | gardé | `passantPar` présent aux trois SHA |
| Diagramme en plein écran (Windows) | oui | gardé | bouton « Plein écran » présent |
| Température humide (cœur) | oui | gardé | `tHumide` présent |
| Étiquettes sans chevauchement (Windows) | oui | gardé | seules 4 lignes de `PsychroDraw.cs` changent (légende, axe) |
| Lire l'humidité absolue | kge/kgas, 4 décimales | g d'eau/kg d'air sec | décision de Thomas du 04/12, écrite dans la PR 72 |
| Courbes du point sur Mac | non | non | dit par la PR 59 ; reste à faire |

Conclusion : aucune capacité perdue d'après le code ; le seul changement visible est l'unité, décidé.
Ordre de fusion : la PR 72 apporte la PR 59 ; fusionner la 59 ensuite ne doit pas ramener l'ancienne unité (vérifier l'axe après fusion).
**Reste (Ethan, Windows)** : deux captures du même point, à `0fd6497` et à `4b93588`, courbes affichées puis plein écran.
