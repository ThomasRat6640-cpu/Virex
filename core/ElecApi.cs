// Opérations « schéma électrique » de l'API JSON (app Mac via cl_call ; l'app Windows appelle Elec directement).
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

namespace Virex.Core;

public static class ElecApi
{
    [ModuleInitializer]
    internal static void Register()
    {
        // { "op": "elec.generate", "texte": "...", "nom": "..." } → tableau + ce qui a été compris
        Api.Extensions["elec.generate"] = q =>
        {
            var (t, c) = Elec.generer(q["texte"]?.GetValue<string>() ?? "", q["nom"]?.GetValue<string>());
            return new JsonObject { ["tableau"] = Elec.toJson(t), ["comprehension"] = new JsonObject { ["lignes"] = strs(c.lignes), ["hypotheses"] = strs(c.hypotheses), ["questions"] = strs(c.questions) } };
        };
        // { "op": "elec.compute", "tableau": {...} } → résultats pour le dessin + note de calcul
        Api.Extensions["elec.compute"] = q =>
        {
            var t = Elec.fromJson(q["tableau"] as JsonObject ?? new JsonObject());
            var res = Elec.compute(t);
            return new JsonObject { ["results"] = Elec.resultsJson(res), ["plan"] = Electrique.Plan.json(Electrique.Plan.unifilaire(t, res)), ["note"] = Api.result(Elec.note(t)), ["summary"] = Elec.summary,
                                    ["references"] = strs(Elec.references), ["limits"] = strs(Elec.limits) };
        };
        // { "op": "elec.cablage", "schema": {...schéma P&ID...} } → câblage de la chaufferie + note + texte du tableau électrique
        Api.Extensions["elec.cablage"] = q =>
        {
            // Soit la liste d'appareils ("installation", avec les références de l'utilisateur dans "catalogue"), soit un schéma P&ID ("schema")
            var inst = q["installation"] is JsonObject i ? Cablage.fromJson(i) : Cablage.depuisSchema(Pid.fromJson(q["schema"] as JsonObject ?? new JsonObject()));
            var perso = Cablage.referencesFromJson(q["catalogue"]);
            var cr = Cablage.compute(inst, perso);
            return new JsonObject { ["installation"] = Cablage.toJson(inst), ["results"] = Cablage.resultsJson(cr), ["plan"] = Electrique.Plan.json(Electrique.Plan.cablage(inst, cr)), ["note"] = Api.result(Cablage.note(inst, perso)),
                                    ["summary"] = Cablage.summary, ["references"] = strs(Cablage.references), ["limits"] = strs(Cablage.limits), ["tableau"] = Cablage.texteTableau(inst) };
        };
        // { "op": "elec.cablageCatalogue" } → types d'appareils câblables et références génériques du catalogue chaufferie
        Api.Extensions["elec.cablageCatalogue"] = _ => Cablage.catalogueJson();
        // Tableau tel que réalisé (TableauRealise.cs) : familles d'appareils, ajout, calcul (départs, note, étiquettes), lecture d'une photo
        Api.Extensions["tableau.familles"] = _ => new JsonArray(Tableau.familles.Select(f => (JsonNode)new JsonObject
            { ["id"] = f.id, ["nom"] = f.nom, ["prefixe"] = f.prefixe, ["groupe"] = f.groupe, ["poles"] = strs(f.poles), ["calibre"] = f.calibre, ["courbe"] = f.courbe,
              ["differentiel"] = f.differentiel, ["amont"] = f.amont }).ToArray());
        Api.Extensions["tableau.ajouter"] = q =>
        {
            var t = Tableau.fromJson(q["tableau"] as JsonObject ?? new JsonObject());
            Tableau.ajouter(t, q["famille"]?.GetValue<string>() ?? "disjoncteur");
            return Tableau.toJson(t);
        };
        Api.Extensions["tableau.compute"] = q => tableauCalcule(Tableau.fromJson(q["tableau"] as JsonObject ?? new JsonObject()));
        // { "rangees": [["C16","C20"],["40A 30mA"]] } : textes lus sur la photo, rangée par rangée (reconnaissance de texte de l'appareil)
        Api.Extensions["tableau.marquages"] = q =>
        {
            var rangees = (q["rangees"] as JsonArray ?? []).Select(r => (r as JsonArray ?? []).Select(x => x?.GetValue<string>() ?? "").ToList()).ToList();
            var (t, reste) = Tableau.depuisMarquages(rangees, q["nom"]?.GetValue<string>() ?? "Tableau relevé sur photo");
            var o = tableauCalcule(t); o["nonCompris"] = strs(reste); return o;
        };
        // { "image": base64, "dossier": ... } : photo lue par l'IA embarquée
        Api.Extensions["tableau.lirePhoto"] = q =>
        {
            try
            {
                var img = Convert.FromBase64String(q["image"]?.GetValue<string>() ?? "");
                var rep = MoteurIA.demander(Tableau.consigneLecture, "Voici la photo du tableau. Relève les appareils.", [img], json: true, jetons: 2500, propose: q["dossier"]?.GetValue<string>());
                var (t, verifier) = Tableau.depuisLecture(rep);
                var o = tableauCalcule(t); o["nonCompris"] = strs(verifier); return o;
            }
            catch (MoteurIA.Erreur e) { return new JsonObject { ["erreur"] = e.Message }; }
        };
        // Carte de l'ensoleillement (calculateur photovoltaïque) : départements de France et pays d'Europe calculables, avec leur
        // irradiation sur le plan des panneaux. { "orient": "s", "tilt": 30 }
        Api.Extensions["solaire.carte"] = q =>
        {
            string o = q["orient"]?.GetValue<string>() ?? "s"; double t = q["tilt"] is JsonValue v && v.TryGetValue<double>(out var x) ? x : 30;
            JsonArray contours(List<List<(double lon, double lat)>> l) => new(l.Select(c => (JsonNode)new JsonArray(c.Select(p => (JsonNode)new JsonArray(p.lon, p.lat)).ToArray())).ToArray());
            return new JsonObject
            {
                ["cadre"] = new JsonArray(CarteSolaire.cadre.lonMin, CarteSolaire.cadre.lonMax, CarteSolaire.cadre.latMin, CarteSolaire.cadre.latMax),
                ["departements"] = new JsonArray(CarteSolaire.departements.Select(d => (JsonNode)new JsonObject
                    { ["code"] = d.code, ["nom"] = d.nom, ["h"] = CarteSolaire.irradiationDepartement(d.code, o, t), ["pente"] = d.penteOptimale, ["lon"] = d.lon, ["lat"] = d.lat, ["contours"] = contours(d.contours) }).ToArray()),
                ["pays"] = new JsonArray(CarteSolaire.pays.Select(p => (JsonNode)new JsonObject
                    { ["choix"] = p.choix, ["nom"] = p.nom, ["calculable"] = p.europe && p.hOptimale > 0, ["h"] = p.hOptimale > 0 ? CarteSolaire.irradiationDepartement(p.choix, o, t) : 0,
                      ["lon"] = p.lon, ["lat"] = p.lat, ["contours"] = contours(p.contours) }).ToArray()),
                // Grandes villes : repères cliquables ; `choix` = département (France) ou pays calculable, `region` = région du pays
                ["villes"] = new JsonArray(CarteSolaire.villesEurope.Select(v =>
                {
                    string choix = "", region = "";
                    if (v.pays == "FRA") choix = CarteSolaire.departementEn(v.lon, v.lat)?.code ?? "";
                    else if (CarteSolaire.pays.FirstOrDefault(p => p.code == v.pays && p.europe && p.hOptimale > 0) is { } pa)
                    { choix = pa.choix; if (CarteSolaire.regionEn(v.lon, v.lat) is { } rg && rg.pays == pa.code) region = rg.id; }
                    return (JsonNode)new JsonObject { ["nom"] = v.nom, ["lon"] = v.lon, ["lat"] = v.lat, ["population"] = v.population, ["capitale"] = v.capitale,
                                                      ["choix"] = choix, ["region"] = region };
                }).ToArray()),
            };
        };
        // ——— Adresse précise (carte du photovoltaïque, app Mac) : le cœur donne les adresses des services et lit leurs réponses ;
        // l'interface fait les appels réseau (AdresseSolaire n'accède jamais au réseau).
        static JsonObject adresseJson(AdresseTrouvee a) => new()
        {
            ["libelle"] = a.libelle, ["lon"] = a.lon, ["lat"] = a.lat, ["departement"] = a.departement, ["pays"] = a.pays, ["enFrance"] = a.enFrance,
            ["region"] = !a.enFrance && a.departement.Length > 0 ? CarteSolaire.regionEn(a.lon, a.lat)?.id ?? "" : "",
        };
        static double Nb(JsonObject q, string k, double d = 0) => q[k] is JsonValue v && v.TryGetValue<double>(out var x) ? x : d;
        static string Tx(JsonObject q, string k) => q[k] is JsonValue v && v.TryGetValue<string>(out var x) ? x : "";
        // { "texte": "..." } → adresses des services de recherche
        Api.Extensions["adresse.urls"] = q => new JsonObject
        {
            ["france"] = AdresseSolaire.urlRecherche(Tx(q, "texte")), ["monde"] = AdresseSolaire.urlRechercheMonde(Tx(q, "texte"), 5),
            ["suggestions"] = AdresseSolaire.urlSuggestionsMonde(Tx(q, "texte")),
        };
        // { "mode": "fr" | "monde" | "photon", "json": "<réponse>" } → adresses trouvées
        Api.Extensions["adresse.lire"] = q =>
        {
            string j = Tx(q, "json");
            var l = Tx(q, "mode") switch { "monde" => AdresseSolaire.lireAdressesMonde(j), "photon" => AdresseSolaire.lireAdressesPhoton(j), _ => AdresseSolaire.lireAdresses(j) };
            return new JsonObject { ["adresses"] = new JsonArray(l.Select(a => (JsonNode)adresseJson(a)).ToArray()) };
        };
        // { "lon", "lat", "pays", "demi", "pixels" } → adresses des bâtiments (IGN, OpenStreetMap) et de la photo aérienne
        Api.Extensions["adresse.urlsBatiment"] = q =>
        {
            double lon = Nb(q, "lon"), lat = Nb(q, "lat");
            var (photo, source) = AdresseSolaire.photoPays(Tx(q, "pays") is { Length: 2 } p ? p : "FR", lon, lat, Nb(q, "demi", 30), (int)Nb(q, "pixels", 1024));
            return new JsonObject
            {
                ["ign"] = AdresseSolaire.urlBatiments(lon, lat), ["parcelles"] = AdresseSolaire.urlParcelles(lon, lat), ["osmApi"] = AdresseSolaire.urlBatimentsOsmApi(lon, lat),
                ["overpass"] = new JsonArray(AdresseSolaire.serveursOverpass.Select(x => (JsonNode)x).ToArray()), ["requeteOverpass"] = AdresseSolaire.requeteBatimentsOsm(lon, lat),
                ["photo"] = photo, ["sourcePhoto"] = source, ["source"] = AdresseSolaire.source, ["sourceOsm"] = AdresseSolaire.sourceOsm,
            };
        };
        // { "mode": "ign" | "osm" | "osmxml", "texte": "<réponse>", "lon", "lat" } → bâtiment (mètres autour de l'adresse), ou { "aucun": true }
        // Faîtage deviné le long des grands murs ; « tourne » : faîtage tourné de 90° (bouton « Inverser le sens du toit »).
        Api.Extensions["adresse.batiment"] = q =>
        {
            string t = Tx(q, "texte"); double lon = Nb(q, "lon"), lat = Nb(q, "lat");
            // BD TOPO : bâtiment de la parcelle de l'adresse (cadastre), ou celui choisi d'un clic (« point ») ; OpenStreetMap : le plus proche
            (double, double)? point = q["point"] is JsonArray pa && pa.Count == 2 ? (pa[0]!.GetValue<double>(), pa[1]!.GetValue<double>()) : null;
            var b = Tx(q, "mode") switch
            {
                "osm" => AdresseSolaire.lireBatimentOsm(t, lon, lat), "osmxml" => AdresseSolaire.lireBatimentOsmXml(t, lon, lat),
                _ => AdresseSolaire.choisirBatiment(AdresseSolaire.lireBatiments(t, lon, lat), AdresseSolaire.lireParcelles(Tx(q, "parcelles"), lon, lat), point),
            };
            if (b == null) return new JsonObject { ["aucun"] = true };
            // Voisins (BD TOPO) : décor de la maquette et ombres
            var voisins = Tx(q, "mode") == "ign" ? AdresseSolaire.lireBatiments(t, lon, lat).Where(x => !ReferenceEquals(x, b) && x.emprise != b.emprise && !(x.emprise.Count == b.emprise.Count && x.emprise[0] == b.emprise[0])).ToList() : [];
            JsonObject toit(double f) { double az = AdresseSolaire.azimutPanExpose(f); return new JsonObject { ["faitage"] = f, ["azimut"] = az, ["orientation"] = AdresseSolaire.orientationProche(az) }; }
            double f0 = AdresseSolaire.directionFaitage(b);
            return new JsonObject
            {
                ["emprise"] = new JsonArray(b.emprise.Select(p => (JsonNode)new JsonArray(p.x, p.y)).ToArray()), ["hauteur"] = b.hauteur, ["etages"] = b.etages,
                ["usage"] = b.usage, ["dedans"] = b.dedans, ["surface"] = b.surface, ["deuxPans"] = AdresseSolaire.toitDeuxPans(b), ["faitage"] = b.faitage,
                ["toit"] = toit(f0), ["toitTourne"] = toit((f0 + 90) % 180),
                ["voisins"] = new JsonArray(voisins.Select(x => (JsonNode)new JsonObject { ["hauteur"] = x.hauteur, ["faitage"] = x.faitage,
                    ["emprise"] = new JsonArray(x.emprise.Select(p => (JsonNode)new JsonArray(Math.Round(p.x, 2), Math.Round(p.y, 2))).ToArray()) }).ToArray()),
            };
        };
        // Relief LiDAR HD de l'IGN : adresses des grilles MNS et MNT. { "lon", "lat", "demi", "n" }
        Api.Extensions["toit.urls"] = q =>
        {
            double N(string k, double d) => q[k] is JsonValue v && v.TryGetValue<double>(out var x) ? x : d;
            double lon = N("lon", 0), lat = N("lat", 0), demi = N("demi", 30); int n = (int)N("n", 128);
            return new JsonObject { ["mns"] = ToitLidar.url("mns", lon, lat, demi, n), ["mnt"] = ToitLidar.url("mnt", lon, lat, demi, n), ["classes"] = ToitLidar.urlClasses(lon, lat, demi, n), ["source"] = ToitLidar.source };
        };
        // Forme réelle du toit et pose des modules. { "mns": base64, "mnt": base64, "n", "demi", "emprise": [[x,y]...], "largeur", "hauteur", "nombre" }
        Api.Extensions["toit.lidar"] = q =>
        {
            double N(string k, double d) => q[k] is JsonValue v && v.TryGetValue<double>(out var x) ? x : d;
            byte[] B(string k) { try { return Convert.FromBase64String(q[k]?.GetValue<string>() ?? ""); } catch { return []; } }
            int n = (int)N("n", 128);
            var mns = ToitLidar.lireBil(B("mns")); var mnt = ToitLidar.lireBil(B("mnt"));
            if (mns.Length != n * n || mnt.Length != n * n) return new JsonObject { ["erreur"] = "Relief LiDAR illisible (réponse incomplète du service de l'IGN)." };
            var emprise = (q["emprise"] as JsonArray ?? []).OfType<JsonArray>().Where(p => p.Count == 2).Select(p => (p[0]!.GetValue<double>(), p[1]!.GetValue<double>())).ToList();
            // Carte des classes : pixels RGBA (n × n × 4), convertis en classes IGN (1 végétation, 2 bâtiment)
            var rgba = B("classes"); byte[]? cl = null;
            if (rgba.Length == n * n * 4) { cl = new byte[n * n]; for (int k = 0; k < n * n; k++) cl[k] = rgba[4 * k + 3] < 128 ? (byte)0 : ToitLidar.classeCouleur(rgba[4 * k], rgba[4 * k + 1], rgba[4 * k + 2]); }
            var l = ToitLidar.analyser(mns, mnt, n, N("demi", 30), emprise, N("largeur", 1.13), N("hauteur", 1.72), (int)N("nombre", 0), cl);
            return ToitLidar.json(l);
        };
        // Maquette simple du bâtiment (volumes nets) : contour, hauteurs BD TOPO, relief LiDAR (facultatif), lecture de l'IA (facultative), modules.
        // { "emprise": [[x,y]], "egout", "faitage", "mns", "mnt", "classes", "n", "demi", "ia": {forme, faitage, obstacles:[{type,x,y,rayon}]},
        //   "largeur", "hauteur", "nombre", "penteModules", "azimutModules" }
        Api.Extensions["maquette.simple"] = q =>
        {
            double N(string k, double d) => q[k] is JsonValue v && v.TryGetValue<double>(out var x) ? x : d;
            byte[] B(string k) { try { return Convert.FromBase64String(q[k]?.GetValue<string>() ?? ""); } catch { return []; } }
            var emprise = (q["emprise"] as JsonArray ?? []).OfType<JsonArray>().Where(p => p.Count == 2).Select(p => (p[0]!.GetValue<double>(), p[1]!.GetValue<double>())).ToList();
            if (emprise.Count < 3) return new JsonObject { ["erreur"] = "Contour du bâtiment inconnu." };
            double largeur = N("largeur", 1.13), hauteur = N("hauteur", 1.72); int nombre = (int)N("nombre", 0);
            ToitLidar.Lecture? lidar = null;
            int n = (int)N("n", 0);
            if (n > 0)
            {
                var mns = ToitLidar.lireBil(B("mns")); var mnt = ToitLidar.lireBil(B("mnt"));
                if (mns.Length == n * n && mnt.Length == n * n)
                {
                    var rgba = B("classes"); byte[]? cl = null;
                    if (rgba.Length == n * n * 4) { cl = new byte[n * n]; for (int k = 0; k < n * n; k++) cl[k] = rgba[4 * k + 3] < 128 ? (byte)0 : ToitLidar.classeCouleur(rgba[4 * k], rgba[4 * k + 1], rgba[4 * k + 2]); }
                    lidar = ToitLidar.analyser(mns, mnt, n, N("demi", 30), emprise, largeur, hauteur, 0, cl);
                }
            }
            LectureToit.Lecture? ia = null;
            if (q["ia"] is JsonObject o)
            {
                string S(JsonNode? x) => x is JsonValue v && v.TryGetValue<string>(out var t) ? t : "";
                double? D(JsonNode? x) => x is JsonValue v && v.TryGetValue<double>(out var d) ? d : null;
                var obs = (o["obstacles"] as JsonArray ?? []).OfType<JsonObject>().Select(x => new LectureToit.Obstacle(S(x["type"]), D(x["x"]) ?? 0, D(x["y"]) ?? 0, D(x["rayon"]) ?? 0.6)).ToList();
                ia = new LectureToit.Lecture(S(o["forme"]), D(o["faitage"]), D(o["azimut"]), S(o["orientation"]), obs, [], S(o["confiance"]), "");
            }
            // Voisins (BD TOPO) : chacun reconstruit simplement avec ses hauteurs ; mitoyens entre eux et avec le bâtiment
            var voisins = (q["voisins"] as JsonArray ?? []).OfType<JsonObject>().Select(v => (
                emprise: (v["emprise"] as JsonArray ?? []).OfType<JsonArray>().Where(p => p.Count == 2).Select(p => (p[0]!.GetValue<double>(), p[1]!.GetValue<double>())).ToList(),
                egout: v["hauteur"] is JsonValue h && h.TryGetValue<double>(out var hh) ? hh : 6, faitage: v["faitage"] is JsonValue f && f.TryGetValue<double>(out var ff) ? ff : 0))
                .Where(v => v.emprise.Count >= 3).ToList();
            var m = MaquetteSimple.construire(emprise, N("egout", 0), N("faitage", 0), lidar, ia, largeur, hauteur, nombre, N("penteModules", 30), N("azimutModules", 0),
                                              voisins.Select(v => v.emprise).ToList());
            var res = MaquetteSimple.json(m);
            var facesVoisins = new JsonArray();
            for (int k = 0; k < voisins.Count; k++)
            {
                var autres = voisins.Where((_, i) => i != k).Select(v => v.emprise).Append(emprise).ToList();
                var mv = MaquetteSimple.construire(voisins[k].emprise, voisins[k].egout, voisins[k].faitage, null, null, largeur, hauteur, 0, mitoyens: autres);
                foreach (var f in mv.faces)
                    facesVoisins.Add(new JsonObject { ["nature"] = f.nature, ["pts"] = new JsonArray(f.pts.Select(p => (JsonNode)new JsonArray(p.Select(x => (JsonNode)x).ToArray())).ToArray()) });
            }
            res["voisins"] = facesVoisins;
            return res;
        };
        // Parking réel autour d'un point (OpenStreetMap) : { "lon", "lat" } → requête Overpass ; { "json", "lon", "lat" } → parking retenu
        Api.Extensions["parking.requete"] = q =>
        {
            double N(string k) => q[k] is JsonValue v && v.TryGetValue<double>(out var x) ? x : 0;
            return new JsonObject { ["requete"] = Parkings.requete(N("lon"), N("lat")), ["serveurs"] = new JsonArray(AdresseSolaire.serveursOverpass.Select(x => (JsonNode)x).ToArray()) };
        };
        // { "contour": [[x,y]], "batiments": [[[x,y]...]...], "longueur", "profondeur", "angle" } → centre de l'ombrière dans le parking
        Api.Extensions["parking.placer"] = q =>
        {
            double N(string k) => q[k] is JsonValue v && v.TryGetValue<double>(out var x) ? x : 0;
            List<(double x, double y)> Pts(JsonNode? n) => (n as JsonArray ?? []).OfType<JsonArray>().Where(p => p.Count == 2).Select(p => (p[0]!.GetValue<double>(), p[1]!.GetValue<double>())).ToList();
            var bat = (q["batiments"] as JsonArray ?? []).Select(Pts).ToList();
            var r = Parkings.placer(Pts(q["contour"]), bat, N("longueur"), N("profondeur"), N("angle"));
            return r is { } c ? new JsonObject { ["x"] = c.x, ["y"] = c.y } : new JsonObject { ["aucun"] = true };
        };
        Api.Extensions["parking.lire"] = q =>
        {
            double N(string k) => q[k] is JsonValue v && v.TryGetValue<double>(out var x) ? x : 0;
            var p = Parkings.lire(q["json"]?.GetValue<string>() ?? "", N("lon"), N("lat"));
            if (p == null) return new JsonObject { ["aucun"] = true };
            return new JsonObject { ["cx"] = p.cx, ["cy"] = p.cy, ["angle"] = p.angle, ["longueur"] = p.longueur, ["largeur"] = p.largeur, ["dedans"] = p.dedans,
                ["contour"] = new JsonArray(p.contour.Select(c => (JsonNode)new JsonArray(Math.Round(c.x, 2), Math.Round(c.y, 2))).ToArray()), ["source"] = Parkings.source };
        };
        // Pan exposé d'un faîtage (° depuis l'est) : { "faitage": 45 } → { azimut, orientation }
        Api.Extensions["solaire.toit"] = q =>
        {
            double f = q["faitage"] is JsonValue v && v.TryGetValue<double>(out var x) ? x : 0;
            double az = AdresseSolaire.azimutPanExpose(f);
            return new JsonObject { ["azimut"] = az, ["orientation"] = AdresseSolaire.orientationProche(az) };
        };
        // Solaire thermique (carte et maquette 3D) : site de calcul le plus proche d'une adresse (villes de référence des sites,
        // « Altitude » jamais choisi d'office) et nombre de capteurs du type choisi pour la surface saisie (arrondi au-dessus).
        // { "lon", "lat", "surface", "capteur" } → { site, nomSite, nombre, surfaceUnitaire, tubes }
        Api.Extensions["solaire.thermique"] = q =>
        {
            double N(string k, double d = 0) => q[k] is JsonValue v && v.TryGetValue<double>(out var x) ? x : d;
            string T(string k) => q[k] is JsonValue v && v.TryGetValue<string>(out var x) ? x : "";
            (string id, double lon, double lat)[] villes = [("lille", 3.06, 50.63), ("paris", 2.35, 48.86), ("strasbourg", 7.75, 48.58), ("rennes", -1.68, 48.11),
                ("lyon", 4.84, 45.76), ("bordeaux", -0.58, 44.84), ("toulouse", 1.44, 43.60), ("marseille", 5.37, 43.30)];
            double lon = N("lon"), lat = N("lat"), k = Math.Cos(lat * Math.PI / 180);
            var proche = villes.OrderBy(v => Math.Pow((v.lon - lon) * k, 2) + Math.Pow(v.lat - lat, 2)).First();
            // Site déjà choisi dans le calcul (sans adresse) : on rend son nom et sa latitude
            var site = SolaireModules.sitesSol.FirstOrDefault(s => s.id == (q["lon"] == null && T("site").Length > 0 ? T("site") : proche.id));
            var c = SolaireModules.capteurs.FirstOrDefault(x => x.id == T("capteur")) ?? SolaireModules.capteurs[0];
            double su = Math.Max(0.5, c.surface);
            return new JsonObject
            {
                ["site"] = site?.id ?? proche.id, ["nomSite"] = site?.nom ?? proche.id, ["latSite"] = site?.lat ?? 46.5,
                ["nombre"] = (int)Math.Ceiling(Math.Max(0, N("surface")) / su - 1e-9), ["surfaceUnitaire"] = su, ["tubes"] = c.id.StartsWith("tsv"),
            };
        };
        // Département sous un point de la carte (épingle du parking). { "lon": 2.3, "lat": 48.8 }
        Api.Extensions["solaire.lieu"] = q =>
        {
            double N(string k) => q[k] is JsonValue v && v.TryGetValue<double>(out var x) ? x : 0;
            return new JsonObject { ["dep"] = CarteSolaire.departementEn(N("lon"), N("lat"))?.code ?? "" };
        };
        // Course du soleil pour la vue 3D (Soleil) : { "lat": 46.5, "mois": 6, "heure": 12, "pente": 30, "az": [0, 180] }
        // → lever, coucher, position à l'heure, arc du lever au coucher (pas de 15 min), éclairement par ciel clair sur chaque azimut.
        Api.Extensions["solaire.soleil"] = q =>
        {
            double N(string k, double d) => q[k] is JsonValue v && v.TryGetValue<double>(out var x) ? x : d;
            double lat = N("lat", 46.5), heure = N("heure", 12), pente = N("pente", 30);
            int jour = Soleil.jour21((int)N("mois", 6));
            var (lever, coucher) = Soleil.leverCoucher(lat, jour);
            var (h, az) = Soleil.position(lat, jour, heure);
            var arc = new JsonArray();
            for (double t = lever; t <= coucher + 1e-6; t += 0.25) { double tt = Math.Min(t, coucher); var (ht, at) = Soleil.position(lat, jour, tt); arc.Add(new JsonArray(tt, ht, at)); }
            var azs = (q["az"] as JsonArray)?.Select(x => x!.GetValue<double>()).ToList() ?? [0];
            return new JsonObject
            {
                ["lever"] = lever, ["coucher"] = coucher, ["hauteur"] = h, ["azimut"] = az, ["arc"] = arc,
                ["eclairement"] = new JsonArray(azs.Select(a => (JsonNode)Soleil.eclairement(h, az, pente, a)).ToArray()),
                ["heureTexte"] = Soleil.heureTexte(heure), ["leverTexte"] = Soleil.heureTexte(lever), ["coucherTexte"] = Soleil.heureTexte(coucher),
            };
        };
        // Photovoltaïque et ombrière : matériel indispensable et fourchette de prix (MaterielPV). { "panneaux": 8, "puissance": 500, "portiques": 0 }
        Api.Extensions["solaire.materiel"] = q =>
        {
            double N(string k) => q[k] is JsonValue v && v.TryGetValue<double>(out var x) ? x : 0;
            var e = MaterielPV.estimer((int)N("panneaux"), N("puissance"), (int)N("portiques"));
            return new JsonObject
            {
                ["panneaux"] = e.Panneaux, ["kwc"] = e.PuissanceKWc, ["bas"] = e.TotalBas, ["haut"] = e.TotalHaut, ["parWcBas"] = e.ParWcBas, ["parWcHaut"] = e.ParWcHaut,
                ["lignes"] = new JsonArray(e.Lignes.Select(l => (JsonNode)new JsonObject
                    { ["poste"] = l.Poste, ["designation"] = l.Designation, ["quantite"] = l.Quantite, ["unite"] = l.Unite, ["bas"] = l.PrixBas, ["haut"] = l.PrixHaut, ["remarque"] = l.Remarque }).ToArray()),
                ["notes"] = strs(e.Notes),
            };
        };
        // { "op": "elec.plan", "vue": "unifilaire" | "cablage" | "tableau", + "tableau" / "installation" / "schema" } → plan en folios (mise en page du cœur)
        Api.Extensions["elec.plan"] = q => Electrique.Plan.json(plan(q));
        // { "op": "elec.dxf", même entrée } → [ texte DXF d'un folio, … ]
        Api.Extensions["elec.dxf"] = q => new JsonArray(Electrique.DxfElec.folios(plan(q)).Select(d => (JsonNode)JsonValue.Create(d)!).ToArray());
        // { "op": "elec.types" } → types de circuits proposés dans la liste
        Api.Extensions["elec.types"] = _ => new JsonArray(Elec.types.Select(t => (JsonNode)new JsonObject
            { ["id"] = t.id, ["label"] = t.label, ["puissance"] = t.puissance, ["section"] = t.section, ["calibre"] = t.calibre, ["typeA"] = t.typeA }).ToArray());
    }

    /// Plan d'une vue, depuis la même entrée que son calcul.
    static Electrique.PlanElec plan(JsonObject q)
    {
        string vue = q["vue"]?.GetValue<string>() ?? "unifilaire";
        // Folios puissance et commande : depuis la chaufferie (installation ou schéma P&ID) ou depuis le tableau du logement
        if (vue == "developpe")
        {
            if (q["installation"] is JsonObject || q["schema"] is JsonObject)
            {
                var ci = q["installation"] is JsonObject ii ? Cablage.fromJson(ii) : Cablage.depuisSchema(Pid.fromJson((JsonObject)q["schema"]!));
                return Electrique.Plan.developpe(ci.name, Cablage.compute(ci, Cablage.referencesFromJson(q["catalogue"])));
            }
            var te = Elec.fromJson(q["tableau"] as JsonObject ?? new JsonObject());
            return Electrique.Plan.developpe(te, Elec.compute(te));
        }
        if (vue == "tableau") { var t = Tableau.fromJson(q["tableau"] as JsonObject ?? new JsonObject()); return Electrique.Plan.tableauRealise(t, Tableau.compute(t)); }
        if (vue == "cablage")
        {
            var inst = q["installation"] is JsonObject i ? Cablage.fromJson(i) : Cablage.depuisSchema(Pid.fromJson(q["schema"] as JsonObject ?? new JsonObject()));
            return Electrique.Plan.cablage(inst, Cablage.compute(inst, Cablage.referencesFromJson(q["catalogue"])));
        }
        var e = Elec.fromJson(q["tableau"] as JsonObject ?? new JsonObject());
        return Electrique.Plan.unifilaire(e, Elec.compute(e));
    }

    /// Tableau calculé : le tableau, ses départs rangés pour le dessin (têtes et aval), la note et les étiquettes.
    static JsonObject tableauCalcule(TableauReel t)
    {
        var r = Tableau.compute(t);
        JsonObject dep(TableauDepart d) => new()
        {
            ["repere"] = d.appareil.repere, ["circuit"] = d.appareil.circuit, ["famille"] = d.famille.id, ["nomFamille"] = d.famille.nom, ["prefixe"] = d.famille.prefixe,
            ["differentiel"] = d.famille.differentiel, ["caracteristiques"] = Tableau.caracteristiques(d.appareil), ["section"] = d.appareil.section,
        };
        var colonnes = new JsonArray();
        foreach (var d in r.departs)
        {
            if (d.famille.amont) colonnes.Add(new JsonObject { ["tete"] = dep(d), ["aval"] = new JsonArray(r.groupes.First(g => g.tete == d).aval.Select(a => (JsonNode)dep(a)).ToArray()) });
            else if (d.amont == null) colonnes.Add(new JsonObject { ["aval"] = new JsonArray(dep(d)) });
        }
        return new JsonObject
        {
            ["tableau"] = Tableau.toJson(t), ["colonnes"] = colonnes, ["plan"] = Electrique.Plan.json(Electrique.Plan.tableauRealise(t, r)), ["alertes"] = strs(r.alertes), ["constats"] = Elec.constatsJson(r.constats), ["modules"] = r.modules, ["rangees"] = r.rangees, ["modulesLibres"] = r.modulesLibres,
            ["note"] = Api.result(Tableau.note(t)),
            ["summary"] = Tableau.summary, ["references"] = strs(Tableau.references), ["limits"] = strs(Tableau.limits),
            ["etiquettes"] = new JsonArray(Tableau.etiquettes(t).Select(e => (JsonNode)new JsonObject
                { ["rangee"] = e.rangee, ["debut"] = e.debut, ["largeur"] = e.largeur, ["repere"] = e.repere, ["texte"] = e.texte, ["caracteristiques"] = e.caracteristiques }).ToArray()),
        };
    }

    static JsonArray strs(IEnumerable<string> v) => new(v.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray());
}
