// Carte de France de l'ensoleillement, pour le calculateur photovoltaïque (ecl.photovoltaique) : les départements,
// leur zone solaire, et l'irradiation reçue par le plan des panneaux selon la zone, l'orientation et l'inclinaison.
// Les valeurs sont celles du calculateur (moyennes par grande zone, table d'orientation simplifiée) : la carte ne dit
// rien de plus précis que le calcul. Les contours viennent de l'IGN (voir tools/carte/generer-france.ps1).
using System.Text.Json.Nodes;
using static CalculLibre.Core.EclairageModules;

namespace CalculLibre.Core;

/// `penteOptimale` (°) et `hOptimale` (kWh/m²/an à cette pente, plein sud) : PVGIS au centre du département (lat, lon).
public sealed record Departement(string code, string nom, string zone, List<List<(double lon, double lat)>> contours, double lat = 0, double lon = 0, double penteOptimale = 0, double hOptimale = 0);

/// Pays voisin, pour le fond de la carte (la France est dessinée par départements) : contours et point où écrire son nom.
/// `iso2` : code à deux lettres ; `europe` : pays européen, calculable avec `penteOptimale` (°) et `hOptimale` (kWh/m²/an, plein sud)
/// tirés de PVGIS au point de repère du pays (latPvgis, lonPvgis).
public sealed record Pays(string code, string nom, double lon, double lat, List<List<(double lon, double lat)>> contours,
                         string iso2 = "", bool europe = false, double penteOptimale = 0, double hOptimale = 0, double latPvgis = 0, double lonPvgis = 0)
{
    /// Identifiant du pays dans la liste « dep » du calculateur photovoltaïque.
    public string choix => "pays:" + code;
}

/// Région d'un pays européen (province, canton, comté…) avec son ensoleillement PVGIS au point de repère (lat, lon).
public sealed record Region(string id, string pays, string nom, double lon, double lat, double penteOptimale, double hOptimale, List<List<(double lon, double lat)>> contours);

/// Grande ville d'Europe (Natural Earth) : position réelle, pays (code à trois lettres), population, capitale.
public sealed record Ville(string nom, string pays, double lon, double lat, int population, bool capitale);

public static class CarteSolaire
{
    /// Grandes villes d'Europe (capitales, plus de 400 000 habitants), pour les repères de la carte.
    public static readonly List<Ville> villesEurope = ChargerVilles();

    static List<Ville> ChargerVilles()
    {
        var l = new List<Ville>();
        var asm = typeof(CarteSolaire).Assembly;
        string? nom = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("europe-villes.json"));
        if (nom == null) return l;
        using var flux = asm.GetManifestResourceStream(nom)!;
        if (JsonNode.Parse(flux) is not JsonObject o) return l;
        foreach (var v in (o["villes"] as JsonArray ?? []).OfType<JsonObject>())
            l.Add(new Ville(v["nom"]!.GetValue<string>(), v["pays"]!.GetValue<string>(), v["lon"]!.GetValue<double>(), v["lat"]!.GetValue<double>(),
                            v["population"]!.GetValue<int>(), v["capitale"]!.GetValue<bool>()));
        return l;
    }

    /// Régions des pays européens (Natural Earth, PVGIS), pour la carte et le calcul hors de France.
    public static readonly List<Region> regions = ChargerRegions(out sourceRegions);
    public static readonly string sourceRegions;

    static List<Region> ChargerRegions(out string src)
    {
        src = "";
        var l = new List<Region>();
        var asm = typeof(CarteSolaire).Assembly;
        string? nom = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("europe-regions.json"));
        if (nom == null) return l;
        using var flux = asm.GetManifestResourceStream(nom)!;
        if (JsonNode.Parse(flux) is not JsonObject o) return l;
        src = o["source"]?.GetValue<string>() ?? "";
        static double N(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var x) ? x : 0;
        foreach (var r in (o["regions"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var contours = (r["contours"] as JsonArray ?? []).OfType<JsonArray>()
                .Select(a => a.OfType<JsonArray>().Select(q => (q[0]!.GetValue<double>(), q[1]!.GetValue<double>())).ToList()).ToList();
            l.Add(new Region(r["id"]!.GetValue<string>(), r["pays"]!.GetValue<string>(), r["nom"]!.GetValue<string>(), N(r["lon"]), N(r["lat"]), N(r["penteOptimale"]), N(r["hOptimale"]), contours));
        }
        return l;
    }

    /// Région d'identifiant donné, si elle appartient au pays (code à trois lettres) ; sinon null.
    public static Region? regionDuCode(string id, string pays) => id.Length == 0 ? null : regions.FirstOrDefault(r => r.id == id && r.pays == pays && r.hOptimale > 0);

    /// Région européenne qui contient le point, ou null.
    public static Region? regionEn(double lon, double lat) => regions.FirstOrDefault(r => r.contours.Any(c => Contient(c, lon, lat)));

    /// Fond de carte : pays d'Europe (Natural Earth), et cadre de la carte (longitudes, latitudes).
    public static readonly List<Pays> pays = ChargerPays(out sourcePays, out cadre);
    public static readonly string sourcePays;
    public static readonly (double lonMin, double lonMax, double latMin, double latMax) cadre;

    static List<Pays> ChargerPays(out string src, out (double, double, double, double) c)
    {
        src = ""; c = (-5.3, 9.7, 41.3, 51.15);
        var l = new List<Pays>();
        var asm = typeof(CarteSolaire).Assembly;
        string? nom = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("europe-pays.json"));
        if (nom == null) return l;
        using var flux = asm.GetManifestResourceStream(nom)!;
        if (JsonNode.Parse(flux) is not JsonObject o) return l;
        src = o["source"]?.GetValue<string>() ?? "";
        if (o["cadre"] is JsonArray k && k.Count == 4) c = (k[0]!.GetValue<double>(), k[1]!.GetValue<double>(), k[2]!.GetValue<double>(), k[3]!.GetValue<double>());
        foreach (var p in (o["pays"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var contours = (p["contours"] as JsonArray ?? []).OfType<JsonArray>()
                .Select(a => a.OfType<JsonArray>().Select(q => (q[0]!.GetValue<double>(), q[1]!.GetValue<double>())).ToList()).ToList();
            static double N(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var x) ? x : 0;
            l.Add(new Pays(p["code"]!.GetValue<string>(), p["nom"]!.GetValue<string>(), N(p["lon"]), N(p["lat"]), contours,
                           p["iso2"]?.GetValue<string>() ?? "", p["europe"]?.GetValue<bool>() ?? false, N(p["penteOptimale"]), N(p["hOptimale"]), N(p["latPvgis"]), N(p["lonPvgis"])));
        }
        return l;
    }

    public static readonly string source;
    public static readonly List<Departement> departements = Charger(out source);

    static List<Departement> Charger(out string src)
    {
        src = "";
        var l = new List<Departement>();
        var asm = typeof(CarteSolaire).Assembly;
        string? nom = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("france-departements.json"));
        if (nom == null) return l;
        using var flux = asm.GetManifestResourceStream(nom)!;
        if (JsonNode.Parse(flux) is not JsonObject o) return l;
        src = o["source"]?.GetValue<string>() ?? "";
        foreach (var d in (o["departements"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var contours = (d["contours"] as JsonArray ?? []).OfType<JsonArray>()
                .Select(a => a.OfType<JsonArray>().Select(p => (p[0]!.GetValue<double>(), p[1]!.GetValue<double>())).ToList()).ToList();
            static double D(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var x) ? x : 0;
            l.Add(new Departement(d["code"]!.GetValue<string>(), d["nom"]!.GetValue<string>(), d["zone"]!.GetValue<string>(), contours,
                                  D(d["lat"]), D(d["lon"]), D(d["penteOptimale"]), D(d["hOptimale"])));
        }
        return l;
    }

    /// Zones du calculateur : identifiant, libellé, irradiation annuelle à l'inclinaison optimale (kWh/m²/an).
    public static IReadOnlyList<(string id, string label, double h)> zones => pvZones;

    /// Facteur d'orientation et d'inclinaison du calculateur (table simplifiée, interpolée sur l'inclinaison).
    public static double facteur(string orientation, double inclinaison)
    {
        var o = pvOrient.FirstOrDefault(x => x.id == orientation);
        if (o.f == null) o = pvOrient[0];
        return eclInterp(Math.Min(Math.Max(inclinaison, 0), 90), pvTilts, o.f);
    }

    /// Irradiation annuelle reçue par le plan des panneaux (kWh/m²/an) : H de la zone × facteur d'orientation et d'inclinaison.
    /// Multipliée par le PR, c'est le « productible spécifique » du calculateur (kWh/kWc/an).
    public static double irradiationPlan(string zone, string orientation, double inclinaison)
    {
        var z = pvZones.FirstOrDefault(x => x.id == zone);
        if (z.label == null) z = pvZones[1];
        return z.h * facteur(orientation, inclinaison);
    }

    /// Irradiation annuelle reçue par le plan des panneaux dans un département (kWh/m²/an) : H optimale PVGIS du département
    /// × facteur d'orientation et d'inclinaison du calculateur. × PR = le productible spécifique du calculateur.
    /// Pays européens calculables (avec une valeur PVGIS), par nom.
    public static IEnumerable<Pays> paysCalculables => pays.Where(p => p.europe && p.hOptimale > 0).OrderBy(p => SansAccents(p.nom), StringComparer.OrdinalIgnoreCase);

    // Tri alphabétique sans accents (Égypte avec les E), sans dépendre des réglages de langue de l'ordinateur
    // (table écrite à la main : la normalisation Unicode n'est pas disponible partout, ex. bibliothèque native du Mac)
    static string SansAccents(string s)
    {
        const string avec = "ÅÀÂÄÁåàâäáÉÈÊËéèêëÎÏÍîïíÔÖÓôöóÛÜÙÚûüùúÇç", sans = "AAAAAaaaaaEEEEeeeeIIIiiiOOOoooUUUUuuuuCc";
        return new string(s.Select(c => avec.IndexOf(c) is var k && k >= 0 ? sans[k] : c).ToArray());
    }

    /// Pays d'un choix « pays:XXX » de la liste du calculateur (null sinon).
    public static Pays? paysDuChoix(string choix) => choix.StartsWith("pays:") ? pays.FirstOrDefault(p => p.choix == choix && p.hOptimale > 0) : null;

    /// Pays européen calculable d'un code à deux lettres (adresse à l'étranger), ou null.
    public static Pays? paysIso2(string iso2) => pays.FirstOrDefault(p => p.europe && p.hOptimale > 0 && string.Equals(p.iso2, iso2, StringComparison.OrdinalIgnoreCase));

    public static double irradiationDepartement(string code, string orientation, double inclinaison)
        => (departements.FirstOrDefault(d => d.code == code)?.hOptimale ?? paysDuChoix(code)?.hOptimale ?? 0) * facteur(orientation, inclinaison);

    /// Département qui contient le point (longitude, latitude), ou null (en mer, hors de la métropole).
    public static Departement? departementEn(double lon, double lat)
        => departements.FirstOrDefault(d => d.contours.Any(c => Contient(c, lon, lat)));

    static bool Contient(List<(double lon, double lat)> c, double x, double y)
    {
        bool dedans = false;
        for (int i = 0, j = c.Count - 1; i < c.Count; j = i++)
            if ((c[i].lat > y) != (c[j].lat > y) && x < (c[j].lon - c[i].lon) * (y - c[i].lat) / (c[j].lat - c[i].lat) + c[i].lon) dedans = !dedans;
        return dedans;
    }

    /// Ville de repère de chaque zone (pour placer son bouton sur la carte) : longitude, latitude.
    public static readonly Dictionary<string, (string ville, double lon, double lat)> villes = new()
    {
        ["nord"] = ("Lille", 3.06, 50.63), ["idf"] = ("Paris", 2.35, 48.86), ["ouest"] = ("Nantes", -1.55, 47.22), ["centre-est"] = ("Lyon", 4.84, 45.76),
        ["so"] = ("Toulouse", 1.44, 43.60), ["sud"] = ("Marseille", 5.37, 43.30), ["corse"] = ("Ajaccio", 8.74, 41.93),
    };
}
