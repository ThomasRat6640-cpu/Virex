// Fiche de froid (B2) : ce que l'utilisateur ou l'IA décrit. Tout champ absent vaut « non dit » : le cœur ne l'invente pas, il le dit
// dans la compréhension, et les contrôles qui en dépendent répondent « contrôle impossible : donnée manquante ».
using System.Text.Json.Nodes;

namespace Virex.Core.Froid;

public enum Architecture { nonDit, groupeCondensation, centrale, detenteDirecte, noyeThermosiphon, pompe, indirect, cascade, booster, transcritique, compressionParallele, ejecteurs }
public enum TypeEnceinte { nonDit, positive, negative, meublePositif, meubleNegatif, sas, salleTravail, atmosphereControlee, maturation, tunnelRefroidissement, tunnelSurgelation, congelateurPlaques, spirale }
public enum Detente { nonDit, thermostatique, electronique, flotteur, niveau }
public enum Degivrage { nonDit, naturel, electrique, gazChauds, eau, frigoporteurChaud }
public enum Condensation { nonDit, air, evaporatif, eau, gasCooler }

public sealed class Enceinte
{
    public TypeEnceinte type = TypeEnceinte.nonDit;
    public string nom = "";
    public double? temperature;
    public int evaporateurs = 1;
    public double? kW;
    public double? volumeM3;
}

public sealed class FicheFroid
{
    public string? fluide;                 // id de Fluides.tous, ou null (non dit)
    public string? fluideInconnu;          // code écrit mais absent de la table
    public Architecture architecture = Architecture.nonDit;
    public bool parallele;   // CO2 transcritique : compression parallèle
    public List<Enceinte> enceintes = [];
    public Detente detente = Detente.nonDit;
    public Degivrage degivrage = Degivrage.nonDit;
    public Condensation condensation = Condensation.nonDit;
    public bool? hpFlottante, bpFlottante, recuperation, pumpDown;
    public double? chargeKg;               // charge de fluide
    public double? volumeLocalM3;          // volume du plus petit local occupé où le fluide peut se répandre
    public double? kW;                     // donnée ou calculée par froid.chambre-* ; jamais inventée
    public int? compresseurs;              // nombre de compresseurs (centrale)

    public Fluide? Fluide => Fluides.get(fluide);

    static string? s(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var x) && x.Trim() != "" ? x : null;
    static double? d(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var x) ? x : null;
    static bool? b(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var x) ? x : null;
    static T e<T>(JsonNode? n, T defaut) where T : struct, Enum
    {
        var t = s(n); if (t == null) return defaut;
        var norm = Assistant.norm(t).Replace(" ", "").Replace("-", "");
        return Enum.GetValues<T>().FirstOrDefault(x => Assistant.norm(x.ToString()).Replace(" ", "") == norm, defaut);
    }

    /// Lecture tolérante d'une fiche JSON (champs absents → non dit).
    public static FicheFroid lire(JsonObject j)
    {
        var f = new FicheFroid();
        if (s(j["fluide"]) is { } fl)
        {
            var n = Assistant.norm(fl);
            f.fluide = Fluides.dansTexte(n)?.Id;
            if (f.fluide == null) f.fluideInconnu = Fluides.codeDansTexte(n) ?? fl;
        }
        f.architecture = e(j["architecture"], Architecture.nonDit);
        f.detente = e(j["detente"], Detente.nonDit);
        f.degivrage = e(j["degivrage"], Degivrage.nonDit);
        f.condensation = e(j["condensation"], Condensation.nonDit);
        f.hpFlottante = b(j["hp_flottante"]); f.bpFlottante = b(j["bp_flottante"]); f.recuperation = b(j["recuperation"]); f.pumpDown = b(j["pump_down"]);
        f.chargeKg = d(j["charge_kg"]); f.volumeLocalM3 = d(j["volume_local_m3"]); f.kW = d(j["kW"]);
        if (j["enceintes"] is JsonArray a)
            foreach (var o in a.OfType<JsonObject>())
                f.enceintes.Add(new Enceinte { type = e(o["type"], TypeEnceinte.nonDit), nom = s(o["nom"]) ?? "", temperature = d(o["temperature"]), evaporateurs = (int)(d(o["evaporateurs"]) ?? 1), kW = d(o["kW"]), volumeM3 = d(o["volume_m3"]) });
        return f;
    }

    /// Fiche depuis un texte (normalisé) : enceintes avec leur température et leur puissance, détente, dégivrage, pump-down, charge,
    /// volume du local. Ce qui n'est pas écrit reste non dit.
    public static FicheFroid depuisTexte(string t)
    {
        var f = new FicheFroid();
        var fl = Fluides.dansTexte(t); f.fluide = fl?.Id; if (fl == null) f.fluideInconnu = Fluides.codeDansTexte(t);
        double? nb(string s) => double.TryParse(s.Replace(",", "."), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : null;
        // Les enceintes : un segment par enceinte (séparés par virgules, points-virgules, « et »)
        foreach (var seg in System.Text.RegularExpressions.Regex.Split(t, @"[,;:]| et "))
        {
            // une enceinte : un segment qui la nomme (chambre, salle, sas en tête) ou qui donne sa température
            var aTemp = System.Text.RegularExpressions.Regex.IsMatch(seg, @"\d\s?(?:°|deg)");
            if (seg.Contains("etanche") && t.Contains("atmosphere controlee")) continue;   // le sas étanche fait partie de la cellule
            if (!(seg.Contains("chambre") || seg.Contains("meuble") || seg.Contains("tunnel") || seg.Contains("entrepot") || seg.Contains("salle de travail") || seg.TrimStart().StartsWith("sas") || aTemp)) continue;
            // « trois meubles », « deux chambres positives » : autant d'enceintes
            var mn = System.Text.RegularExpressions.Regex.Match(seg, @"\b(\d+|deux|trois|quatre|cinq|six)\s+(?:meubles?|chambres?)");
            var combien = mn.Success ? (int.TryParse(mn.Groups[1].Value, out var nn) ? nn : Array.IndexOf(new[] { "", "un", "deux", "trois", "quatre", "cinq", "six" }, mn.Groups[1].Value)) : 1;
            if (seg.Contains("meuble"))
            {
                var neg = seg.Contains("negati") || seg.Contains("surgel");
                var mkm = System.Text.RegularExpressions.Regex.Match(seg, @"(\d+(?:[.,]\d+)?)\s?kw");
                for (int q = 0; q < Math.Max(1, combien); q++) f.enceintes.Add(new Enceinte { type = neg ? TypeEnceinte.meubleNegatif : TypeEnceinte.meublePositif, nom = seg.Trim(), kW = mkm.Success ? nb(mkm.Groups[1].Value) / Math.Max(1, combien) : null });
                continue;
            }
            TypeEnceinte? ty = seg.Contains("surgelation") ? TypeEnceinte.tunnelSurgelation : seg.Contains("tunnel") ? TypeEnceinte.tunnelRefroidissement : seg.Contains("entrepot") ? (seg.Contains("negati") ? TypeEnceinte.negative : TypeEnceinte.positive) : seg.Contains("negative") ? TypeEnceinte.negative : seg.Contains("positive") ? TypeEnceinte.positive : seg.Contains(" sas") || seg.StartsWith("sas") ? TypeEnceinte.sas
                : seg.Contains("salle de travail") ? TypeEnceinte.salleTravail : seg.Contains("atmosphere controlee") ? TypeEnceinte.atmosphereControlee : seg.Contains("chambre froide") ? TypeEnceinte.nonDit : null;
            if (ty == null) continue;
            var e = new Enceinte { type = ty.Value, nom = seg.Trim() };
            var mt = System.Text.RegularExpressions.Regex.Match(seg, @"(moins|[+-])?\s?(\d+(?:[.,]\d+)?)\s?(?:°|deg)");
            if (mt.Success) e.temperature = (mt.Groups[1].Value is "moins" or "-" ? -1 : 1) * nb(mt.Groups[2].Value);
            var mk = System.Text.RegularExpressions.Regex.Match(seg, @"(\d+(?:[.,]\d+)?)\s?kw");
            if (mk.Success) e.kW = nb(mk.Groups[1].Value);
            if (seg.Contains("deux evaporateurs") || seg.Contains("2 evaporateurs")) e.evaporateurs = 2;
            f.enceintes.Add(e);
            for (int q = 1; q < combien; q++) f.enceintes.Add(new Enceinte { type = e.type, nom = e.nom, temperature = e.temperature, kW = e.kW });
        }
        var mev = System.Text.RegularExpressions.Regex.Match(t, @"\b(\d+|deux|trois|quatre|cinq|six)\s+evaporateurs");
        if (mev.Success && f.enceintes.Count >= 1 && f.enceintes.All(e => e.evaporateurs == 1))
        {
            var nev = int.TryParse(mev.Groups[1].Value, out var ne) ? ne : Array.IndexOf(new[] { "", "un", "deux", "trois", "quatre", "cinq", "six" }, mev.Groups[1].Value);
            if (f.enceintes.Count == 1) f.enceintes[0].evaporateurs = nev;
        }
        var mzo = System.Text.RegularExpressions.Regex.Match(t, @"\b(\d+|deux|trois|quatre|cinq|six)\s+zones");
        if (mzo.Success && f.enceintes.Count == 1) f.enceintes[0].evaporateurs = int.TryParse(mzo.Groups[1].Value, out var nz) ? nz : Array.IndexOf(new[] { "", "un", "deux", "trois", "quatre", "cinq", "six" }, mzo.Groups[1].Value);
        if (f.enceintes.Count == 1 && f.enceintes[0].kW == null && System.Text.RegularExpressions.Regex.Match(t, @"(\d+(?:[.,]\d+)?)\s?kw") is { Success: true } m1) f.enceintes[0].kW = nb(m1.Groups[1].Value);
        f.detente = t.Contains("electronique") ? Detente.electronique : t.Contains("thermostatique") ? Detente.thermostatique : Detente.nonDit;
        f.degivrage = t.Contains("gaz chauds") ? Degivrage.gazChauds : t.Contains("degivrage electrique") || t.Contains("resistances") ? Degivrage.electrique
            : t.Contains("degivrage naturel") || t.Contains("par arret") || t.Contains("degivrage par air") ? Degivrage.naturel : Degivrage.nonDit;
        f.parallele = t.Contains("compression parallele") || t.Contains("compresseur parallele");
        f.recuperation = t.Contains("recuperation de chaleur") ? true : null;
        f.pumpDown = t.Contains("pump down") || t.Contains("pump-down") ? true : null;
        f.condensation = t.Contains("evaporatif") ? Condensation.evaporatif : t.Contains("gas cooler") ? Condensation.gasCooler : t.Contains("a air") || t.Contains("air ") && t.Contains("condens") ? Condensation.air : Condensation.nonDit;
        if (t.Contains("transcritique") || t.Contains("booster")) f.architecture = Architecture.booster;
        else if (t.Contains("cascade")) f.architecture = Architecture.cascade;
        else if (t.Contains("thermosiphon")) f.architecture = Architecture.noyeThermosiphon;
        else if (t.Contains("pompe") && (f.Fluide?.Famille == Famille.NH3 || t.Contains("recirculation"))) f.architecture = Architecture.pompe;
        else if (t.Contains("groupe de condensation")) f.architecture = Architecture.groupeCondensation;
        else if (t.Contains("centrale")) f.architecture = Architecture.centrale;
        var mcp = System.Text.RegularExpressions.Regex.Match(t, @"\b(\d+|deux|trois|quatre|cinq|six)\s+compresseurs");
        if (mcp.Success) f.compresseurs = int.TryParse(mcp.Groups[1].Value, out var ncp) ? ncp : Array.IndexOf(new[] { "", "un", "deux", "trois", "quatre", "cinq", "six" }, mcp.Groups[1].Value);
        f.hpFlottante = t.Contains("hp flottante") ? true : null; f.bpFlottante = t.Contains("bp flottante") ? true : null;
        if (System.Text.RegularExpressions.Regex.Match(t, @"(\d+(?:[.,]\d+)?)\s?kg") is { Success: true } mc) f.chargeKg = nb(mc.Groups[1].Value);
        else if (System.Text.RegularExpressions.Regex.Match(t, @"(\d+(?:[.,]\d+)?)\s?(?:t|tonnes?)\b") is { Success: true } mt) f.chargeKg = nb(mt.Groups[1].Value) * 1000;
        if (System.Text.RegularExpressions.Regex.Match(t, @"(\d+(?:[.,]\d+)?)\s?m(?:3|³)") is { Success: true } mv) f.volumeLocalM3 = nb(mv.Groups[1].Value);
        var tot = f.enceintes.Where(e => e.kW != null).Sum(e => e.kW!.Value); if (f.enceintes.Count > 0 && f.enceintes.All(e => e.kW != null)) f.kW = tot;
        return f;
    }

    /// Ce qui n'est pas dit, pour la compréhension.
    public List<string> nonDits()
    {
        var l = new List<string>();
        if (fluide == null) l.Add(fluideInconnu != null ? $"fluide {fluideInconnu} inconnu de la table interne" : "fluide à préciser");
        if (architecture == Architecture.nonDit) l.Add("architecture non dite");
        if (kW == null && enceintes.All(x => x.kW == null)) l.Add("puissance à calculer (bilan frigorifique)");
        if (Fluide is { Inflammable: true } && (chargeKg == null || volumeLocalM3 == null)) l.Add("charge et volume du local non dits : limite de charge non vérifiable");
        return l;
    }
}
