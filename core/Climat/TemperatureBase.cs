// Température extérieure de base : estimation par percentile des températures horaires 1991-2020, et valeurs
// normatives par pays (core/donnees/temperatures-base-normatives.json) qui prennent la priorité quand elles existent.
using System.Globalization;
using System.Text.Json.Nodes;

namespace Virex.Core.Climat;

/// `niveau` : 99,6 ou 99 (part des heures plus chaudes que la valeur, en %).
public sealed record Estimation(double valeur, double niveau, int heures, int manquantes);

/// Valeur d'une table normative. `reserve` : ce qu'il reste à vérifier (source de la reprise, corrections non appliquées).
public sealed record ValeurNormative(double valeur, string norme, string detail, string reserve);

public static class TemperatureBase
{
    public static Estimation? Percentile(SerieClimat serie, double niveau)
    {
        var jours = serie.Jours();
        var l = new List<float>(263_000);
        int attendus = 0;
        for (var d = new DateOnly(1991, 1, 1); d.Year <= 2020; d = d.AddDays(1))
        {
            attendus += 24;
            if (jours.TryGetValue(d, out var j)) l.AddRange(j.heures);
        }
        if (l.Count < 0.95 * attendus) return null;
        l.Sort();
        return new Estimation(Quantile(l, (100 - niveau) / 100), niveau, l.Count, attendus - l.Count);
    }

    /// Quantile par interpolation linéaire d'une liste triée.
    public static double Quantile(IReadOnlyList<float> trie, double q)
    {
        double p = q * (trie.Count - 1);
        int i = (int)Math.Floor(p), k = Math.Min(i + 1, trie.Count - 1);
        return trie[i] + (trie[k] - trie[i]) * (p - i);
    }

    public static string libelle(double niveau)
        => $"Température de base estimée (ERA5-Land, percentile {niveau.ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',')} %)";

    static readonly Lazy<JsonObject> table = new(() =>
    {
        var asm = typeof(TemperatureBase).Assembly;
        var nom = asm.GetManifestResourceNames().First(n => n.EndsWith("temperatures-base-normatives.json"));
        using var r = new StreamReader(asm.GetManifestResourceStream(nom)!);
        return JsonNode.Parse(r.ReadToEnd())!.AsObject();
    });

    /// Valeur normative du lieu, ou null avec la raison. Un pays absent de la table n'a pas de valeur.
    public static (ValeurNormative? valeur, string raison) Normative(LieuClimat lieu)
    {
        if (table.Value["pays"]?[lieu.pays.ToUpperInvariant()] is not JsonObject pays)
            return (null, "aucune table normative pour ce pays");
        // Seule méthode connue pour l'instant : valeur du département puis correction d'altitude (France).
        string dep = lieu.departement.Length > 0 && !lieu.departement.StartsWith("pays:") ? lieu.departement
                   : CarteSolaire.departementEn(lieu.lon, lieu.lat)?.code ?? "";
        if (dep.Length == 0) return (null, "département non trouvé pour ce lieu");
        if (pays["departements"]?[dep] is not JsonValue v)
            return (null, $"département {dep} sans valeur retenue (sources non concordantes ou absentes)");
        int baseMer = v.GetValue<int>();
        var tranches = pays["tranches"]!.AsArray().Select(x => x!.GetValue<int>()).ToList();
        int t = tranches.FindIndex(haut => Math.Round(lieu.altitude) <= haut);
        if (t < 0) return (null, $"altitude {Math.Round(lieu.altitude)} m hors de la table");
        double valeur = baseMer;
        if (t > 0)
        {
            if (pays["grille"]?[baseMer.ToString(CultureInfo.InvariantCulture)] is not JsonArray colonne || t >= colonne.Count || colonne[t] == null)
                return (null, $"pas de correction d'altitude publiée pour la base {baseMer} °C à {Math.Round(lieu.altitude)} m");
            valeur = colonne[t]!.GetValue<int>();
        }
        string bas = t == 0 ? "0" : (tranches[t - 1] + 1).ToString();
        return (new ValeurNormative(valeur, pays["norme"]!.GetValue<string>(),
            $"département {dep} : {baseMer} °C jusqu'à 200 m ; tranche {bas} à {tranches[t]} m : {valeur} °C",
            pays["reserve"]!.GetValue<string>()), "");
    }

    /// Puissance de dimensionnement (kW) : H (W/K) × (θi − θe,base). Ce n'est pas un besoin annuel.
    public static double Puissance(double H, double thetaI, double thetaBase) => H * Math.Max(0, thetaI - thetaBase) / 1000;
}
