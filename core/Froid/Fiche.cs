// Fiche de froid (B2) : ce que l'utilisateur ou l'IA décrit. Tout champ absent vaut « non dit » : le cœur ne l'invente pas, il le dit
// dans la compréhension, et les contrôles qui en dépendent répondent « contrôle impossible : donnée manquante ».
using System.Text.Json.Nodes;

namespace Virex.Core.Froid;

public enum Architecture { nonDit, groupeCondensation, centrale, detenteDirecte, noyeThermosiphon, pompe, indirect, cascade, booster, transcritique, compressionParallele, ejecteurs }
public enum TypeEnceinte { nonDit, positive, negative, sas, salleTravail, atmosphereControlee, maturation, tunnelRefroidissement, tunnelSurgelation, congelateurPlaques, spirale }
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
    public List<Enceinte> enceintes = [];
    public Detente detente = Detente.nonDit;
    public Degivrage degivrage = Degivrage.nonDit;
    public Condensation condensation = Condensation.nonDit;
    public bool? hpFlottante, bpFlottante, recuperation, pumpDown;
    public double? chargeKg;               // charge de fluide
    public double? volumeLocalM3;          // volume du plus petit local occupé où le fluide peut se répandre
    public double? kW;                     // donnée ou calculée par froid.chambre-* ; jamais inventée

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
