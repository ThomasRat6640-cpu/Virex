# Plan 3D du lieu sous Windows (photovoltaïque et ombrière) - 30/11/2026

Pour Enzo et Ethan. Thomas l'a demandé : que l'app Windows ait elle aussi un vrai plan 3D du lieu, comme le Mac.

## Ce que fait le Mac
Dans « Lieu du projet », un onglet **Plan 3D** à côté de la carte d'ensoleillement (`Sources/Virex/UI/Plan3DView.swift`) :
- photo satellite avec le relief et les bâtiments en volume (Apple Plans, intégré à macOS) ;
- l'épingle de l'adresse, le contour du bâtiment trouvé (BD TOPO ou OpenStreetMap) et les rangées de l'ombrière à l'échelle ;
- vue 3D ou de dessus, tourner ; sur l'ombrière, un clic sur le plan pose le parking et choisit le département.

Apple Plans n'existe pas sous Windows. Il faut une autre solution.

## Les pistes pour Windows
| Piste | 3D des bâtiments | Clé ou compte | Avis |
|---|---|---|---|
| `MapControl` de WinUI 3 (Windows App SDK) | non, plan 2D | clé Azure Maps payante | à écarter |
| CesiumJS + Google Photorealistic 3D Tiles | photo en 3D, comme Apple | clé Google, facturation | à écarter (pas de clé dans Virex) |
| **WebView2 + MapLibre GL JS** | volumes des bâtiments OpenStreetMap sur la photo satellite, relief | aucune | **recommandée** |

MapLibre ne donne pas la photo en relief d'Apple : les bâtiments sont des volumes clairs posés sur la photo satellite.
C'est propre, libre et sans clé. Il faut internet, comme le fond satellite et la recherche d'adresse.

## Ce qui est déjà prêt
`windows/Virex.Windows/Assets/plan3d/index.html` : la page complète, essayée sur Mac (Lyon, place Bellecour : immeubles en volume,
ombrière en bleu). Photo Esri World Imagery, relief Terrarium (AWS), bâtiments OpenFreeMap (OpenStreetMap), MapLibre 4.7.1.
Pour la voir dans un navigateur : ouvrir `index.html?essai` servi en local (par exemple `python -m http.server`).

Dialogue avec l'app :
- C# → page : `await webView.CoreWebView2.ExecuteScriptAsync("placer(" + json + ")")`, avec
  `{ lon, lat, libelle, emprise: [[lon,lat],...] ou null, hauteur, rangees: [[[lon,lat],...],...], hauteurPanneaux, vueDessus }` ;
- page → C# : un clic envoie `{ type: "clic", lon, lat }` par `chrome.webview.postMessage` (`WebMessageReceived` côté C#).

## Reste à faire sous Windows (Enzo ou Ethan, compilé chez vous)
1. Ajouter `Assets\plan3d\index.html` au `.csproj` (`Content`, `CopyToOutputDirectory=PreserveNewest`).
2. Nouveau `Plan3D.cs` : un `WebView2`, `EnsureCoreWebView2Async()`, puis
   `SetVirtualHostNameToFolderMapping("virex.plan3d", <dossier Assets\plan3d>, Allow)` et `Source = https://virex.plan3d/index.html`.
3. Dans `CalculatorView.cs` (photovoltaïque et ombrière) : un choix « Ensoleillement / Plan 3D » au-dessus de la carte ;
   à chaque adresse ou épingle, appeler `placer(...)` :
   - emprise : `Batiment.emprise` (mètres autour de l'adresse) convertie en degrés
     (lat + y / 110 574 ; lon + x / (111 320 × cos lat)) ;
   - rangées de l'ombrière : rectangles de `places × 2,5 m` sur la console `lc`, une rangée tous les `lc + 6 m`, tournés selon
     l'orientation (s : 0°, seso : 45°, eo : 90°), comme `Plan3DView.rangees` sur Mac.
4. Clic reçu sur l'ombrière : même effet que le clic sur la carte d'ensoleillement (épingle du parking, département par
   `CarteSolaire.departementEn`).
5. Si la page ne charge pas (pas d'internet), garder la carte d'ensoleillement et écrire « Plan 3D : internet nécessaire ».

## Autre changement du 30/11
Nouveau slogan, sans « IA » ni « coupée d'internet » : « Du calcul au schéma, tout le dimensionnement énergétique et fluidique ».
Changé dans `HomeView.cs` (accueil Windows), sur Mac, dans `README.md` et `CLAUDE.md`. À vérifier à la compilation chez vous.

## Mise à jour : le rendu « Google Earth » (souhait de Thomas)
Thomas trouve la vue Apple Plans (photo en relief) bien plus belle que des volumes clairs. Sous Windows, l'équivalent est
**Google Photorealistic 3D Tiles** (le relief de Google Earth), affiché par **CesiumJS** dans le même WebView2 :
- rendu : villes et maisons en photo 3D, comme Apple Plans ;
- **il faut une clé Google Maps Platform** (compte Google Cloud avec moyen de paiement ; un quota gratuit mensuel existe,
  à vérifier sur la page des tarifs de Google avant de choisir) ; la clé ne doit pas être écrite dans le dépôt :
  à saisir dans les réglages de l'app, gardée sur le poste ;
- obligation d'afficher le logo Google et les attributions des données.
Proposition : Plan 3D Windows en deux temps : MapLibre sans clé (page prête), puis CesiumJS + Google si une clé est saisie.
Décision à prendre à trois (coût et compte Google).
Sur Mac, la maquette a maintenant une « Vue réelle (Plans) » : panneaux ou capteurs tracés sur le plan Apple en 3D
(bâtiment réel ou parking), la maquette dessinée reste en second onglet.
