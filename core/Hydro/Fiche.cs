// Fiche d'une installation : ce que l'utilisateur (ou l'IA) a dit, rangé, sans rien inventer. Lecture tolérante (« oui », « 12 » en texte,
// une chaîne au lieu d'une liste). Une valeur absente vaut « non dit » : le cœur applique alors la doctrine de Thomas et le dit en clair.
// « aucun » n'est jamais un défaut : quand l'utilisateur le dit, le cœur respecte son choix.
using System.Globalization;
using System.Text.Json.Nodes;

namespace Virex.Core.Hydro;

public enum TypeGen { chaudiere, condensation, classique, buches, plaquettes, granules, pacAirEau, pacEauEau, groupeFroid, sousStation, vapeur }
public enum Decouplage { nonDit, aucun, bouteille, bipasse, tampon2, tampon2Retour, tampon4, ballonParDepart }
public enum Cascade { nonDit, individuelles, commune }
public enum VanneDepart { nonDit, aucune, v3vMelange, v3vRepartition, v2v }
public enum Condensats { nonDit, gravitaire, relevage }
public enum ChargeEcs { nonDit, vanne3V, circulateur, tampon }

public sealed class Generateur
{
    public string type = "chaudiere"; public TypeGen genre = TypeGen.chaudiere; public double kW;
    public bool pompeDouble; public bool clapetIntegre;
    public bool estPac => genre is TypeGen.pacAirEau or TypeGen.pacEauEau;
    public bool estBois => genre is TypeGen.buches or TypeGen.plaquettes or TypeGen.granules;
    public bool estChaud => genre is not (TypeGen.groupeFroid or TypeGen.vapeur);
}
public sealed class Circuit
{
    public string nom = "", emetteur = "radiateur";
    public int nombre = 1; public double kW;
    public VanneDepart vanne = VanneDepart.nonDit;
    public bool? pompe; public bool pompeDouble;
    public List<string> plus = [];
    public bool v3v { get => vanne is VanneDepart.v3vMelange or VanneDepart.v3vRepartition; set => vanne = value ? (vanne == VanneDepart.v3vRepartition ? vanne : VanneDepart.v3vMelange) : (vanne is VanneDepart.v3vMelange or VanneDepart.v3vRepartition ? VanneDepart.nonDit : vanne); }
    public bool estFroid => emetteur.Contains("froid") || emetteur.Contains("glac") || emetteur.Contains("ventilo") && emetteur.Contains("froid");
    public bool estChaudExplicite => emetteur.Contains("chaud") || emetteur.Contains("radiateur") || emetteur.Contains("plancher") || emetteur.Contains("aero");
}
public sealed class Fiche
{
    public List<Generateur> generateurs = [];
    public Decouplage decouplage = Decouplage.nonDit;
    public Cascade cascade = Cascade.nonDit;
    public double depart, retour, departPrimaire, retourPrimaire;
    public List<Circuit> circuits = [];
    public double ballonL, solaireM2, ecsKW; public bool bouclage;
    public ChargeEcs chargeEcs = ChargeEcs.nonDit;
    public bool solaireAutovidangeable;
    public bool freeCooling, vaseParGenerateur;
    public double volumeEauL;
    public string fluide = "";
    public double pressionVapeurBar; public Condensats condensats = Condensats.nonDit;
    public List<string> remarques = [];

    // MARK: - Lecture tolérante

    static double num(JsonNode? n)
    {
        if (n is not JsonValue v) return 0;
        if (v.TryGetValue<double>(out var d)) return d;
        if (v.TryGetValue<string>(out var s))
        {
            var t = new string(s.Replace(',', '.').TakeWhile(ch => char.IsDigit(ch) || ch == '.' || ch == ' ').ToArray()).Replace(" ", "");
            return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : 0;
        }
        return 0;
    }
    static bool? oui(JsonNode? n)
    {
        if (n is not JsonValue v) return null;
        if (v.TryGetValue<bool>(out var b)) return b;
        if (v.TryGetValue<string>(out var s)) { var t = Assistant.norm(s); if (t is "true" or "oui" or "vrai") return true; if (t is "false" or "non" or "faux" or "aucun" or "aucune") return false; return null; }
        return num(n) > 0;
    }
    static bool vrai(JsonNode? n) => oui(n) == true;
    static string txt(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : "";
    static IEnumerable<JsonNode?> liste(JsonNode? n) => n is JsonArray a ? a : (n == null ? Array.Empty<JsonNode?>() : new JsonNode?[] { n });
    static bool nonDit(string t) => t == "" || t.Contains("non dit") || t.Contains("inconnu") || t == "?";
    static (double, double) regime(string s)
    {
        var r = s.Replace("°C", "").Replace("°", "").Replace(" ", "").Split('/');
        if (r.Length == 2 && double.TryParse(r[0].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && double.TryParse(r[1].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var e) && d != e && d <= 150 && d >= -20) return (d, e);
        return (0, 0);
    }

    public static TypeGen genreDe(string t)
    {
        if (t.Contains("vapeur")) return TypeGen.vapeur;
        if (t.Contains("froid") || t.Contains("glac") || t.Contains("chiller") || t.Contains("refroidisseur")) return TypeGen.groupeFroid;
        if (t.Contains("station") || t.Contains("reseau")) return TypeGen.sousStation;
        if (t.Contains("pompe a chaleur") || t == "pac" || t.StartsWith("pac ") || t.Contains(" pac") || t.Contains("geotherm"))
            return t.Contains("eau eau") || t.Contains("eau/eau") || t.Contains("geotherm") || t.Contains("sol") ? TypeGen.pacEauEau : TypeGen.pacAirEau;
        if (t.Contains("granul")) return TypeGen.granules;
        if (t.Contains("plaquette")) return TypeGen.plaquettes;
        if (t.Contains("buche") || t.Contains("bois")) return TypeGen.buches;
        if (t.Contains("condens")) return TypeGen.condensation;
        if (t.Contains("fioul") || t.Contains("classique") || t.Contains("standard")) return TypeGen.classique;
        return TypeGen.chaudiere;
    }

    public static Fiche lire(JsonObject j)
    {
        var f = new Fiche();
        foreach (var g in liste(j["generateurs"]))
        {
            if (g is JsonObject o)
            {
                var t = Assistant.norm(txt(o["type"]));
                var pd = Assistant.norm(txt(o["pompe_double"]));
                f.generateurs.Add(new Generateur { type = t, genre = genreDe(t), kW = num(o["kW"]), pompeDouble = vrai(o["pompe_double"]) || pd.Contains("monobloc") || pd.Contains("double"), clapetIntegre = pd.Contains("integre") });
            }
            else if (txt(g) != "") { var t = Assistant.norm(txt(g)); f.generateurs.Add(new Generateur { type = t, genre = genreDe(t) }); }
        }
        var dc = Assistant.norm(txt(j["decouplage"]));
        f.decouplage = nonDit(dc) ? Decouplage.nonDit
            : dc.Contains("aucun") || dc == "non" || dc.Contains("direct") || dc.StartsWith("sans") ? Decouplage.aucun
            : dc.Contains("par depart") || dc.Contains("ballon froid") ? Decouplage.ballonParDepart
            : dc.Contains("bipasse") || dc.Contains("by-pass") || dc.Contains("bypass") ? Decouplage.bipasse
            : dc.Contains("2 piquages") || dc.Contains("deux piquages") || dc.Contains("serie") ? (dc.Contains("retour") ? Decouplage.tampon2Retour : Decouplage.tampon2)
            : dc.Contains("tampon") || dc.Contains("4 piquages") || dc.Contains("hydroaccumulation") ? Decouplage.tampon4
            : dc.Contains("bouteille") || dc.Contains("casse") ? Decouplage.bouteille : Decouplage.nonDit;
        var cs = Assistant.norm(txt(j["montage_cascade"]));
        f.cascade = cs.Contains("commun") ? Cascade.commune : cs.Contains("individ") || cs.Contains("par generateur") ? Cascade.individuelles : Cascade.nonDit;
        (f.depart, f.retour) = regime(txt(j["regime"]));
        (f.departPrimaire, f.retourPrimaire) = regime(txt(j["regime_primaire"]));
        foreach (var c in liste(j["circuits"]))
        {
            if (c is not JsonObject o) continue;
            var ci = new Circuit { nom = txt(o["nom"]), emetteur = Assistant.norm(txt(o["emetteur"])), nombre = (int)Math.Round(num(o["nombre"])), kW = num(o["kW"]), pompe = oui(o["pompe"]), pompeDouble = vrai(o["pompe_double"]) };
            var va = Assistant.norm(txt(o["vanne"]));
            ci.vanne = va.Contains("repartition") ? VanneDepart.v3vRepartition : va.Contains("3 voies") || va.Contains("v3v") || va.Contains("melang") ? VanneDepart.v3vMelange
                : va.Contains("2 voies") || va.Contains("v2v") ? VanneDepart.v2v : va.Contains("aucune") ? VanneDepart.aucune : VanneDepart.nonDit;
            if (ci.vanne == VanneDepart.nonDit && vrai(o["vanne3V"])) ci.vanne = VanneDepart.v3vMelange;
            ci.plus = liste(o["organes_en_plus"]).Select(x => Assistant.norm(txt(x))).Where(x => x != "").ToList();
            f.circuits.Add(ci);
        }
        if (j["ecs"] is JsonObject ecs)
        {
            f.ballonL = num(ecs["ballon_L"]); f.bouclage = vrai(ecs["bouclage"]); f.solaireM2 = num(ecs["solaire_m2"]); f.ecsKW = num(ecs["kW"]);
            f.solaireAutovidangeable = Assistant.norm(txt(ecs["solaire_type"])).Contains("autovidang");
            var ch = Assistant.norm(txt(ecs["charge"]));
            f.chargeEcs = ch.Contains("tampon") ? ChargeEcs.tampon : ch.Contains("circulateur") || ch.Contains("pompe") ? ChargeEcs.circulateur : ch.Contains("3 voies") || ch.Contains("inversion") || ch.Contains("direction") ? ChargeEcs.vanne3V : ChargeEcs.nonDit;
        }
        f.freeCooling = vrai(j["free_cooling"]);
        f.vaseParGenerateur = vrai(j["vase_par_generateur"]);
        f.volumeEauL = num(j["volume_eau_L"]);
        f.fluide = Assistant.norm(txt(j["fluide"]));
        if (j["vapeur"] is JsonObject vp)
        {
            f.pressionVapeurBar = num(vp["pression_bar"]);
            var cd = Assistant.norm(txt(vp["condensats"]));
            f.condensats = cd.Contains("relev") || cd.Contains("pompe") ? Condensats.relevage : cd.Contains("gravit") ? Condensats.gravitaire : Condensats.nonDit;
        }
        f.remarques = liste(j["remarques"]).Select(txt).Where(x => x != "").ToList();
        return f;
    }
}
