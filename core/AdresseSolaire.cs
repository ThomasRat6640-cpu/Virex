// Adresse d'une installation photovoltaïque : lecture des réponses des services publics de l'IGN (Géoplateforme)
// et forme du bâtiment à cette adresse, pour la carte et la vue 3D du calculateur photovoltaïque.
// Aucun accès réseau ici : l'interface interroge les services et passe leurs réponses (GeoJSON) à ces fonctions.
//  - Géocodage : https://data.geopf.fr/geocodage/search (Base Adresse Nationale).
//  - Bâtiments : flux WFS BDTOPO_V3:batiment (BD TOPO de l'IGN : emprise au sol, hauteur, nombre d'étages).
using System.Globalization;
using System.Text.Json.Nodes;

namespace Virex.Core;

/// Adresse trouvée : libellé complet, position (degrés) et département (code INSEE, ex. "63", "2A").
/// `departement` : code du département (France) ou choix « pays:XXX » du calculateur (pays européen) ; vide si hors du calcul.
/// `pays` : code à deux lettres du pays (FR pour la France).
public sealed record AdresseTrouvee(string libelle, double lon, double lat, string departement, string pays = "FR")
{
    public bool enFrance => pays == "FR";
}

/// Bâtiment à l'adresse, en mètres autour du point de l'adresse (x vers l'est, y vers le nord).
/// `hauteur` : hauteur des murs (m) ; `etages` : nombre d'étages (0 = inconnu) ; `dedans` : l'adresse tombe dans son emprise.
public sealed record Batiment(List<(double x, double y)> emprise, double hauteur, int etages, string usage, bool dedans)
{
    /// Surface au sol (m²).
    public double surface => Math.Abs(AdresseSolaire.Aire(emprise));
    /// Hauteur du point le plus haut du toit au-dessus du sol (m, BD TOPO) ; 0 si inconnue.
    public double faitage { get; init; }
}

public static class AdresseSolaire
{
    public const string source = "Adresse : Base Adresse Nationale ; bâtiment : BD TOPO de l'IGN (Géoplateforme, licence ouverte Etalab 2.0)";

    /// Adresse du service de géocodage pour un texte saisi (`nombre` propositions au plus).
    public static string urlRecherche(string texte, int nombre = 5)
        => $"https://data.geopf.fr/geocodage/search?q={Uri.EscapeDataString(texte.Trim())}&limit={nombre}";

    /// Adresse du flux des bâtiments à moins de 30 m du point (la BD TOPO attend latitude puis longitude).
    public static string urlBatiments(double lon, double lat)
    {
        string p = string.Create(CultureInfo.InvariantCulture, $"DWITHIN(geometrie,POINT({lat:0.######} {lon:0.######}),60,meters)");
        return "https://data.geopf.fr/wfs/ows?SERVICE=WFS&VERSION=2.0.0&REQUEST=GetFeature&TYPENAMES=BDTOPO_V3:batiment"
             + "&OUTPUTFORMAT=application/json&COUNT=80&CQL_FILTER=" + Uri.EscapeDataString(p);
    }

    /// Parcelles cadastrales (Parcellaire Express de l'IGN) à moins de 12 m du point : le point d'adresse est souvent posé au portail,
    /// en bordure de parcelle, voire sur la rue.
    public static string urlParcelles(double lon, double lat)
    {
        string p = string.Create(CultureInfo.InvariantCulture, $"DWITHIN(geom,POINT({lat:0.######} {lon:0.######}),12,meters)");
        return "https://data.geopf.fr/wfs/ows?SERVICE=WFS&VERSION=2.0.0&REQUEST=GetFeature&TYPENAMES=CADASTRALPARCELS.PARCELLAIRE_EXPRESS:parcelle"
             + "&OUTPUTFORMAT=application/json&COUNT=10&CQL_FILTER=" + Uri.EscapeDataString(p);
    }

    /// Contours des parcelles de la réponse (m autour du point), avec leur surface ; la parcelle qui contient le point d'abord,
    /// puis les autres de la plus proche à la plus lointaine.
    public static List<List<(double x, double y)>> lireParcelles(string json, double lon, double lat)
    {
        var l = new List<List<(double x, double y)>>();
        JsonNode? racine;
        try { racine = JsonNode.Parse(json); } catch { return l; }
        double kx = 111_320 * Math.Cos(lat * Math.PI / 180), ky = 110_574;
        foreach (var f in (racine?["features"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var g = f["geometry"];
            var morceaux = g?["type"]?.GetValue<string>() == "MultiPolygon" ? (g["coordinates"] as JsonArray ?? []).OfType<JsonArray>().ToList()
                         : g?["coordinates"] is JsonArray seul ? [seul] : [];
            foreach (var m in morceaux)
            {
                if (m.Count == 0 || m[0] is not JsonArray ext) continue;
                var pts = ext.OfType<JsonArray>().Select(q => ((q[0]!.GetValue<double>() - lon) * kx, (q[1]!.GetValue<double>() - lat) * ky)).ToList();
                if (pts.Count > 1 && pts[0] == pts[^1]) pts.RemoveAt(pts.Count - 1);
                if (pts.Count >= 3) l.Add(pts);
            }
        }
        return l.OrderBy(c => Contient(c, 0, 0) ? 0 : 1).ThenBy(c => DistanceAuContour(c, 0, 0)).ToList();
    }

    /// Bâtiment de l'adresse : celui qui contient `point` s'il est donné (choix d'un clic sur le plan) ; sinon le plus grand bâtiment
    /// dont le centre est dans la parcelle de l'adresse (les parcelles les plus proches d'abord) ; sinon le plus proche du point.
    public static Batiment? choisirBatiment(List<Batiment> liste, List<List<(double x, double y)>> parcelles, (double x, double y)? point = null)
    {
        if (liste.Count == 0) return null;
        if (point is { } q)
            return liste.FirstOrDefault(b => Contient(b.emprise, q.x, q.y)) ?? liste.OrderBy(b => DistanceAuContour(b.emprise, q.x, q.y)).First();
        foreach (var parcelle in parcelles.Take(3))
        {
            var dedans = liste.Where(b => Contient(parcelle, b.emprise.Average(p => p.x), b.emprise.Average(p => p.y))).OrderByDescending(b => b.surface).ToList();
            if (dedans.Count > 0 && dedans[0].surface >= 25) return dedans[0];
        }
        return liste.OrderBy(b => b.dedans ? 0 : DistanceAuContour(b.emprise, 0, 0)).First();
    }

    public const string sourcePhoto = "Photographies aériennes : IGN, BD ORTHO (Géoplateforme, licence ouverte Etalab 2.0)";

    /// Photo aérienne carrée (JPEG) de `pixels` de côté, centrée sur le point, couvrant `demiCote` mètres de chaque côté.
    /// Projection Web Mercator (EPSG:3857) : ses mètres sont étirés de 1 / cos(latitude), d'où la correction du cadre.
    public static string urlPhoto(double lon, double lat, double demiCote, int pixels = 640)
    {
        double x = lon * 20037508.34 / 180, y = Math.Log(Math.Tan((90 + lat) * Math.PI / 360)) * 6378137;
        double r = demiCote / Math.Cos(lat * Math.PI / 180);
        string bbox = string.Create(CultureInfo.InvariantCulture, $"{x - r:0.##},{y - r:0.##},{x + r:0.##},{y + r:0.##}");
        return "https://data.geopf.fr/wms-r/wms?SERVICE=WMS&VERSION=1.3.0&REQUEST=GetMap&LAYERS=ORTHOIMAGERY.ORTHOPHOTOS&STYLES=&CRS=EPSG:3857"
             + $"&BBOX={bbox}&WIDTH={pixels}&HEIGHT={pixels}&FORMAT=image/jpeg";
    }

    /// Position dans la photo (pixels, origine en haut à gauche) d'un point donné en mètres autour du centre de la photo (x est, y nord).
    public static (double px, double py) versPhoto(double x, double y, double demiCote, int pixels)
        => (pixels / 2.0 + x / (2 * demiCote) * pixels, pixels / 2.0 - y / (2 * demiCote) * pixels);

    /// Inverse de `versPhoto` : point de la photo (pixels) → mètres autour du centre de la photo.
    public static (double x, double y) depuisPhoto(double px, double py, double demiCote, int pixels)
        => ((px - pixels / 2.0) / pixels * 2 * demiCote, (pixels / 2.0 - py) / pixels * 2 * demiCote);

    /// Bâtiment dessiné à la main sur la photo aérienne (quand la BD TOPO n'a rien) : contour en mètres autour de l'adresse,
    /// hauteur des murs saisie. Null s'il a moins de 3 points ou une surface quasi nulle.
    public static Batiment? batimentDessine(List<(double x, double y)> contour, double hauteur)
    {
        var c = contour.ToList();
        if (c.Count >= 2 && Math.Abs(c[0].x - c[^1].x) < 0.01 && Math.Abs(c[0].y - c[^1].y) < 0.01) c.RemoveAt(c.Count - 1);
        if (c.Count < 3 || Math.Abs(Aire(c)) < 4) return null;
        if (Aire(c) < 0) c.Reverse();
        return new Batiment(c, Math.Round(Math.Clamp(hauteur, 2, 60), 1), 0, "Dessiné sur la photo", Contient(c, 0, 0));
    }

    /// Propositions du géocodage (réponse GeoJSON). Liste vide si la réponse est illisible.
    public static List<AdresseTrouvee> lireAdresses(string json)
    {
        var l = new List<AdresseTrouvee>();
        JsonNode? racine;
        try { racine = JsonNode.Parse(json); } catch { return l; }
        foreach (var f in (racine?["features"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if (f["geometry"]?["coordinates"] is not JsonArray c || c.Count < 2) continue;
            var p = f["properties"];
            string libelle = p?["label"]?.GetValue<string>() ?? "";
            string dep = p?["depcode"]?.GetValue<string>() ?? "";
            if (dep.Length == 0 && p?["citycode"]?.GetValue<string>() is { Length: >= 2 } insee) dep = insee[..2];
            l.Add(new AdresseTrouvee(libelle, c[0]!.GetValue<double>(), c[1]!.GetValue<double>(), dep));
        }
        return l;
    }

    /// Bâtiment de l'adresse dans la réponse des bâtiments : celui qui contient le point, sinon le plus proche.
    /// Null s'il n'y en a aucun (réponse vide ou illisible).
    public static Batiment? lireBatiment(string json, double lon, double lat) =>
        lireBatiments(json, lon, lat).OrderBy(b => b.dedans ? 0 : DistanceAuContour(b.emprise, 0, 0)).FirstOrDefault();

    /// Tous les bâtiments de la réponse (le bâtiment de l'adresse et ses voisins), en mètres autour de l'adresse.
    public static List<Batiment> lireBatiments(string json, double lon, double lat)
    {
        var liste = new List<Batiment>();
        JsonNode? racine;
        try { racine = JsonNode.Parse(json); } catch { return liste; }
        double kx = 111_320 * Math.Cos(lat * Math.PI / 180), ky = 110_574;
        foreach (var f in (racine?["features"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var p = f["properties"];
            if (p?["construction_legere"] is JsonValue leger && leger.TryGetValue<bool>(out var l) && l) continue;
            // Polygon ou MultiPolygon : on garde le contour extérieur du plus grand morceau
            var g = f["geometry"];
            var morceaux = g?["type"]?.GetValue<string>() == "MultiPolygon" ? (g["coordinates"] as JsonArray ?? []).OfType<JsonArray>().ToList()
                         : g?["coordinates"] is JsonArray seul ? [seul] : [];
            List<(double x, double y)>? contour = null;
            foreach (var m in morceaux)
            {
                if (m.Count == 0 || m[0] is not JsonArray ext) continue;
                var pts = ext.OfType<JsonArray>().Select(q => ((q[0]!.GetValue<double>() - lon) * kx, (q[1]!.GetValue<double>() - lat) * ky)).ToList();
                if (pts.Count > 1 && pts[0] == pts[^1]) pts.RemoveAt(pts.Count - 1);
                if (pts.Count >= 3 && (contour == null || Math.Abs(Aire(pts)) > Math.Abs(Aire(contour)))) contour = pts;
            }
            if (contour == null) continue;
            contour = Simplifier(contour, 0.25);
            if (Aire(contour) < 0) contour.Reverse();      // sens trigonométrique
            bool dedans = Contient(contour, 0, 0);
            double h = Nombre(p?["hauteur"]);
            int etages = (int)Nombre(p?["nombre_d_etages"]);
            if (h <= 0) h = etages > 0 ? etages * 2.8 : 3;
            double solMin = Nombre(p?["altitude_minimale_sol"]), toitMax = Nombre(p?["altitude_maximale_toit"]);
            double faitage = solMin > 0 && toitMax > solMin ? Math.Round(toitMax - solMin, 1) : 0;
            liste.Add(new Batiment(contour, Math.Round(h, 1), etages, p?["usage_1"]?.GetValue<string>() ?? "", dedans) { faitage = faitage });
        }
        return liste;
    }

    // ——— Hors de France : OpenStreetMap (adresse : Nominatim ; bâtiment : Overpass). Données © les contributeurs d'OpenStreetMap, licence ODbL.
    public const string sourceOsm = "Adresse et bâtiment hors de France : © les contributeurs d'OpenStreetMap (licence ODbL), services Nominatim et Overpass";

    /// Recherche d'adresse dans le monde (Nominatim) ; à n'appeler qu'à la validation (une demande par seconde au plus).
    public static string urlRechercheMonde(string texte, int nombre = 5)
        => $"https://nominatim.openstreetmap.org/search?q={Uri.EscapeDataString(texte.Trim())}&format=jsonv2&limit={nombre}&addressdetails=1&accept-language=fr";

    /// Propositions de Nominatim : pays (code à deux lettres) et choix du calculateur (département en France, pays européen sinon).
    public static List<AdresseTrouvee> lireAdressesMonde(string json)
    {
        var l = new List<AdresseTrouvee>();
        JsonNode? racine;
        try { racine = JsonNode.Parse(json); } catch { return l; }
        foreach (var r in (racine as JsonArray ?? []).OfType<JsonObject>())
        {
            if (!double.TryParse(r["lat"]?.GetValue<string>(), NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)
                || !double.TryParse(r["lon"]?.GetValue<string>(), NumberStyles.Float, CultureInfo.InvariantCulture, out var lon)) continue;
            string pays = (r["address"]?["country_code"]?.GetValue<string>() ?? "").ToUpperInvariant();
            string choix = pays == "FR" ? CarteSolaire.departementEn(lon, lat)?.code ?? "" : CarteSolaire.paysIso2(pays)?.choix ?? "";
            l.Add(new AdresseTrouvee(r["display_name"]?.GetValue<string>() ?? "", lon, lat, choix, pays.Length == 2 ? pays : "??"));
        }
        return l;
    }

    /// Serveurs publics Overpass, essayés dans l'ordre (ils sont souvent saturés).
    public static readonly string[] serveursOverpass = ["https://overpass-api.de/api/interpreter", "https://maps.mail.ru/osm/tools/overpass/api/interpreter", "https://overpass.private.coffee/api/interpreter", "https://overpass.kumi.systems/api/interpreter"];

    /// Requête Overpass : bâtiments à moins de 30 m du point, avec leur contour et leurs étiquettes.
    public static string requeteBatimentsOsm(double lon, double lat)
        => string.Create(CultureInfo.InvariantCulture, $"[out:json][timeout:20];way[\"building\"](around:30,{lat:0.######},{lon:0.######});out geom tags;");

    /// Bâtiment d'OpenStreetMap à l'adresse : celui qui contient le point, sinon le plus proche. Hauteur : étiquette `height`,
    /// sinon `building:levels` × 3 m, sinon 6 m (deux niveaux). Null s'il n'y en a aucun.
    public static Batiment? lireBatimentOsm(string json, double lon, double lat)
    {
        JsonNode? racine;
        try { racine = JsonNode.Parse(json); } catch { return null; }
        double kx = 111_320 * Math.Cos(lat * Math.PI / 180), ky = 110_574;
        Batiment? meilleur = null; double distance = double.MaxValue;
        foreach (var w in (racine?["elements"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var pts = (w["geometry"] as JsonArray ?? []).OfType<JsonObject>()
                .Select(g => ((g["lon"]!.GetValue<double>() - lon) * kx, (g["lat"]!.GetValue<double>() - lat) * ky)).ToList();
            if (pts.Count > 1 && pts[0] == pts[^1]) pts.RemoveAt(pts.Count - 1);
            if (pts.Count < 3) continue;
            pts = Simplifier(pts, 0.25);
            if (Aire(pts) < 0) pts.Reverse();
            bool dedans = Contient(pts, 0, 0);
            double d = dedans ? 0 : DistanceAuContour(pts, 0, 0);
            if (d >= distance) continue;
            var t = w["tags"];
            static double Lire(JsonNode? n) => n?.GetValue<string>() is { } s && double.TryParse(s.Replace(" m", "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : 0;
            int niveaux = (int)Lire(t?["building:levels"]);
            double h = Lire(t?["height"]);
            if (h <= 0) h = niveaux > 0 ? niveaux * 3 : 6;
            meilleur = new Batiment(pts, Math.Round(h, 1), niveaux, "OpenStreetMap", dedans);
            distance = d;
        }
        return meilleur;
    }

    // ——— Photos aériennes en Europe : source nationale libre quand elle existe, sinon la mosaïque européenne Copernicus (2 m).
    /// Photo aérienne carrée (JPEG) pour une adresse du pays `pays` (code à deux lettres), et sa source à citer.
    public static (string url, string source) photoPays(string pays, double lon, double lat, double demiCote, int pixels = 640)
    {
        double x = lon * 20037508.34 / 180, y = Math.Log(Math.Tan((90 + lat) * Math.PI / 360)) * 6378137;
        double r = demiCote / Math.Cos(lat * Math.PI / 180);
        string bbox = string.Create(CultureInfo.InvariantCulture, $"{x - r:0.##},{y - r:0.##},{x + r:0.##},{y + r:0.##}");
        string Wms(string service, string couche) => $"{service}SERVICE=WMS&REQUEST=GetMap&VERSION=1.3.0&LAYERS={couche}&STYLES=&CRS=EPSG:3857&BBOX={bbox}&WIDTH={pixels}&HEIGHT={pixels}&FORMAT=image/jpeg";
        return pays.ToUpperInvariant() switch
        {
            "FR" => (urlPhoto(lon, lat, demiCote, pixels), sourcePhoto),
            "ES" => (Wms("https://www.ign.es/wms-inspire/pnoa-ma?", "OI.OrthoimageCoverage"), "Photographies aériennes : PNOA, © Instituto Geográfico Nacional d'Espagne (CC BY 4.0)"),
            "CH" => (Wms("https://wms.geo.admin.ch/?", "ch.swisstopo.swissimage"), "Photographies aériennes : SWISSIMAGE, © swisstopo (données ouvertes)"),
            "NL" => (Wms("https://service.pdok.nl/hwh/luchtfotorgb/wms/v1_0?", "Actueel_orthoHR"), "Photographies aériennes : Beeldmateriaal Nederland, PDOK (CC BY 4.0)"),
            "IT" => (Wms("http://wms.pcn.minambiente.it/ogc?map=/ms_ogc/WMS_v1.3/raster/ortofoto_colore_12.map&", "OI.ORTOIMMAGINI.2012"), "Photographies aériennes : Geoportale Nazionale, ministère italien de l'Environnement (orthophotos 2012)"),
            "PL" => (Wms("https://mapy.geoportal.gov.pl/wss/service/PZGIK/ORTO/WMS/StandardResolution?", "Raster"), "Photographies aériennes : Geoportal.gov.pl, GUGiK (Pologne)"),
            "CZ" => (Wms("https://ags.cuzk.cz/arcgis1/services/ORTOFOTO/MapServer/WMSServer?", "0"), "Photographies aériennes : ČÚZK (Tchéquie)"),
            "HR" => (Wms("https://geoportal.dgu.hr/services/inspire/orthophoto_2021_2022/wms?", "OI.OrthoimageCoverage"), "Photographies aériennes : DGU, Administration géodésique de Croatie"),
            "BE" when lat > 50.77 => (Wms("https://geo.api.vlaanderen.be/OMWRGBMRVL/wms?", "Ortho"), "Photographies aériennes : Digitaal Vlaanderen (licence ouverte)"),
            "BE" => (Wms("https://geoservices.wallonie.be/arcgis/services/IMAGERIE/ORTHO_LAST/MapServer/WMSServer?", "0"), "Photographies aériennes : Service public de Wallonie (Géoportail de la Wallonie)"),
            // Allemagne : orthophotos ouvertes des Länder de Rhénanie-du-Nord-Westphalie et de Bavière ; ailleurs, la mosaïque européenne
            "DE" when lon is > 5.86 and < 9.46 && lat is > 50.32 and < 52.53 => (Wms("https://www.wms.nrw.de/geobasis/wms_nw_dop?", "nw_dop_rgb"), "Photographies aériennes : Geobasis NRW (dl-de/zero-2-0)"),
            "DE" when lon is > 8.97 and < 13.84 && lat is > 47.27 and < 50.56 => (Wms("https://geoservices.bayern.de/od/wms/dop/v1/dop40?", "by_dop40c"), "Photographies aériennes : Bayerische Vermessungsverwaltung (CC BY 4.0)"),
            _ => ($"https://image.discomap.eea.europa.eu/arcgis/rest/services/GioLand/VHR_2018_LAEA/ImageServer/exportImage?bbox={bbox}&bboxSR=3857&imageSR=3857&size={pixels},{pixels}&format=jpg&f=image",
                  "Images : mosaïque européenne VHR 2018 (2 m), © Union européenne, Copernicus Land Monitoring Service, Agence européenne pour l'environnement"),
        };
    }

    // ——— Suggestions d'adresses hors de France pendant la frappe : Photon (OpenStreetMap, fait pour la saisie au fil de l'eau)
    public static string urlSuggestionsMonde(string texte, int nombre = 6)
        => $"https://photon.komoot.io/api/?q={Uri.EscapeDataString(texte.Trim())}&limit={nombre}&lang=fr";

    /// Propositions de Photon : libellé lisible (nom, rue, code postal, ville, pays), pays et choix du calculateur.
    public static List<AdresseTrouvee> lireAdressesPhoton(string json)
    {
        var l = new List<AdresseTrouvee>();
        JsonNode? racine;
        try { racine = JsonNode.Parse(json); } catch { return l; }
        foreach (var f in (racine?["features"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if (f["geometry"]?["coordinates"] is not JsonArray c || c.Count < 2) continue;
            var p = f["properties"];
            string S(string k) => p?[k] is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";
            double lon = c[0]!.GetValue<double>(), lat = c[1]!.GetValue<double>();
            string rue = string.Join(" ", new[] { S("housenumber"), S("street") }.Where(s => s.Length > 0));
            string ville = string.Join(" ", new[] { S("postcode"), S("city").Length > 0 ? S("city") : S("county") }.Where(s => s.Length > 0));
            var morceaux = new[] { S("name"), rue, ville, S("country") }.Where(s => s.Length > 0).Distinct().ToList();
            string pays = S("countrycode").ToUpperInvariant();
            string choix = pays == "FR" ? CarteSolaire.departementEn(lon, lat)?.code ?? "" : CarteSolaire.paysIso2(pays)?.choix ?? "";
            l.Add(new AdresseTrouvee(string.Join(", ", morceaux), lon, lat, choix, pays.Length == 2 ? pays : "??"));
        }
        return l;
    }

    /// Secours quand les serveurs Overpass sont saturés : l'API d'OpenStreetMap, sur un petit carré (≈ 80 m) autour de l'adresse.
    /// Une seule demande par adresse choisie (usage léger, comme le demande OpenStreetMap).
    public static string urlBatimentsOsmApi(double lon, double lat)
    {
        double dLat = 40 / 110_574.0, dLon = 40 / (111_320 * Math.Cos(lat * Math.PI / 180));
        return string.Create(CultureInfo.InvariantCulture, $"https://api.openstreetmap.org/api/0.6/map?bbox={lon - dLon:0.######},{lat - dLat:0.######},{lon + dLon:0.######},{lat + dLat:0.######}");
    }

    /// Bâtiment depuis la réponse XML de l'API OpenStreetMap (nœuds + chemins « building ») : même choix que pour Overpass.
    public static Batiment? lireBatimentOsmXml(string xml, double lon, double lat)
    {
        System.Xml.Linq.XDocument doc;
        try { doc = System.Xml.Linq.XDocument.Parse(xml); } catch { return null; }
        var noeuds = new Dictionary<string, (double lon, double lat)>();
        foreach (var n in doc.Descendants("node"))
            if (double.TryParse((string?)n.Attribute("lon"), NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
                && double.TryParse((string?)n.Attribute("lat"), NumberStyles.Float, CultureInfo.InvariantCulture, out var y))
                noeuds[(string)n.Attribute("id")!] = (x, y);
        var elements = new JsonArray();
        foreach (var w in doc.Descendants("way"))
        {
            var tags = w.Elements("tag").ToDictionary(t => (string)t.Attribute("k")!, t => (string)t.Attribute("v")!);
            if (!tags.ContainsKey("building")) continue;
            var geometrie = new JsonArray();
            foreach (var nd in w.Elements("nd"))
                if (noeuds.TryGetValue((string)nd.Attribute("ref")!, out var p)) geometrie.Add(new JsonObject { ["lat"] = p.lat, ["lon"] = p.lon });
            var t = new JsonObject(); foreach (var (k, v) in tags) t[k] = v;
            elements.Add(new JsonObject { ["type"] = "way", ["tags"] = t, ["geometry"] = geometrie });
        }
        return lireBatimentOsm(new JsonObject { ["elements"] = elements }.ToJsonString(), lon, lat);
    }

    static double Nombre(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var x) ? x : 0;

    /// Aire signée d'un contour (positive dans le sens trigonométrique).
    public static double Aire(List<(double x, double y)> c)
    {
        double a = 0;
        for (int i = 0, j = c.Count - 1; i < c.Count; j = i++) a += c[j].x * c[i].y - c[i].x * c[j].y;
        return a / 2;
    }

    public static bool Contient(List<(double x, double y)> c, double x, double y)
    {
        bool dedans = false;
        for (int i = 0, j = c.Count - 1; i < c.Count; j = i++)
            if ((c[i].y > y) != (c[j].y > y) && x < (c[j].x - c[i].x) * (y - c[i].y) / (c[j].y - c[i].y) + c[i].x) dedans = !dedans;
        return dedans;
    }

    static double DistanceAuContour(List<(double x, double y)> c, double x, double y)
    {
        double d = double.MaxValue;
        for (int i = 0, j = c.Count - 1; i < c.Count; j = i++)
        {
            double dx = c[i].x - c[j].x, dy = c[i].y - c[j].y, l2 = dx * dx + dy * dy;
            double t = l2 > 0 ? Math.Clamp(((x - c[j].x) * dx + (y - c[j].y) * dy) / l2, 0, 1) : 0;
            double ex = c[j].x + t * dx - x, ey = c[j].y + t * dy - y;
            d = Math.Min(d, Math.Sqrt(ex * ex + ey * ey));
        }
        return d;
    }

    /// Retire les sommets presque alignés (écart < `tolerance` m) : le cadastre découpe souvent un mur droit en plusieurs points.
    static List<(double x, double y)> Simplifier(List<(double x, double y)> c, double tolerance)
    {
        var l = new List<(double x, double y)>(c);
        bool change = true;
        while (change && l.Count > 3)
        {
            change = false;
            for (int i = 0; i < l.Count && l.Count > 3; i++)
            {
                var a = l[(i + l.Count - 1) % l.Count]; var b = l[i]; var n = l[(i + 1) % l.Count];
                double dx = n.x - a.x, dy = n.y - a.y, lg = Math.Sqrt(dx * dx + dy * dy);
                double ecart = lg > 0 ? Math.Abs((b.x - a.x) * dy - (b.y - a.y) * dx) / lg : 0;
                if (ecart < tolerance) { l.RemoveAt(i); change = true; i--; }
            }
        }
        return l;
    }

    /// Direction du faîtage (degrés depuis l'est, 0 à 180) : direction des murs la plus représentée, pondérée par leur longueur.
    public static double directionFaitage(Batiment b)
    {
        // Moyenne des directions modulo 90° (angle × 4), puis on garde, des deux axes, celui des murs les plus longs
        double sx = 0, sy = 0;
        var e = b.emprise;
        for (int i = 0, j = e.Count - 1; i < e.Count; j = i++)
        {
            double dx = e[i].x - e[j].x, dy = e[i].y - e[j].y, l = Math.Sqrt(dx * dx + dy * dy), a = Math.Atan2(dy, dx);
            sx += l * Math.Cos(4 * a); sy += l * Math.Sin(4 * a);
        }
        double axe = Math.Atan2(sy, sx) / 4;
        double Etendue(double ang) { double ux = Math.Cos(ang), uy = Math.Sin(ang); var proj = e.Select(p => p.x * ux + p.y * uy).ToList(); return proj.Max() - proj.Min(); }
        double e1 = Etendue(axe), e2 = Etendue(axe + Math.PI / 2);
        if (Math.Max(e1, e2) > 1.15 * Math.Min(e1, e2)) { if (e2 > e1) axe += Math.PI / 2; }
        // Bâtiment presque carré : le sens du faîtage n'est pas lisible ; on prend celui qui donne le pan le plus au sud
        else if (Math.Abs(azimutPanExpose(axe * 180 / Math.PI + 90)) < Math.Abs(azimutPanExpose(axe * 180 / Math.PI))) axe += Math.PI / 2;
        double deg = axe * 180 / Math.PI;
        while (deg < 0) deg += 180; while (deg >= 180) deg -= 180;
        return Math.Round(deg, 1);
    }

    /// Azimut du pan de toit le mieux exposé (degrés, 0 = plein sud, négatif vers l'est, positif vers l'ouest) pour un faîtage donné.
    public static double azimutPanExpose(double faitage)
    {
        // Les deux pans regardent à faitage ± 90° (angles depuis l'est) ; on garde celui le plus tourné vers le sud (−90°)
        double a = faitage - 90;
        double azimut = -(a + 90);                       // depuis le sud, positif vers l'ouest
        while (azimut > 90) azimut -= 180; while (azimut < -90) azimut += 180;
        return Math.Round(azimut, 1) + 0.0;
    }

    /// Orientation du calculateur la plus proche d'un azimut de pan : "s" (±22,5°), "seso" (jusqu'à ±67,5°), sinon "eo".
    public static string orientationProche(double azimut)
        => Math.Abs(azimut) <= 22.5 ? "s" : Math.Abs(azimut) <= 67.5 ? "seso" : "eo";

    /// Toit à deux pans dessinable : bâtiment bas (2 étages ou moins) et pas trop grand ; sinon toit-terrasse.
    public static bool toitDeuxPans(Batiment b) => (b.etages is >= 0 and <= 2 || b.hauteur <= 7.5) && b.surface <= 450;
}
