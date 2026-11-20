// Froid indirect (groupe d'eau glacée ou glycolée, frigoporteur) : le réseau est hydraulique. La demande est traduite en fiche
// hydraulique et dessinée par les briques d'eau glacée (core/Hydro/Briques), comme une fiche composée : groupe froid, batteries,
// vannes, découplage selon la doctrine. Le circuit frigorifique interne du groupe n'est pas dessiné (il est dans le groupe).
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Virex.Core.Froid;

public static class Indirect
{
    static readonly string[] mots = ["", "un", "deux", "trois", "quatre", "cinq", "six", "sept", "huit"];
    static int nombre(string s) => int.TryParse(s, out var n) ? n : Math.Max(1, Array.IndexOf(mots, s));

    /// Vrai quand le texte compte ses utilisations (zones d'un tunnel, chambres, batteries) : la fiche sait alors les dessiner une par une.
    /// Sinon (« CTA bureaux 30 kW, CTA atelier 25 kW »), le générateur hydraulique à mots-clés garde la main.
    public static bool compte(string t) => Regex.IsMatch(t, @"\b(\d+|deux|trois|quatre|cinq|six|sept|huit)\s+(zones|chambres?|batteries)\b");

    /// Fiche hydraulique tirée d'un texte normalisé (minuscules, sans accents).
    public static JsonObject fiche(string t)
    {
        double? kw = Regex.Match(t, @"(\d+(?:[.,]\d+)?)\s?kw") is { Success: true } m ? double.Parse(m.Groups[1].Value.Replace(",", "."), System.Globalization.CultureInfo.InvariantCulture) : null;
        var glycol = t.Contains("glycol");
        var vanne = Regex.IsMatch(t, @"(2|deux) voies") ? "2 voies" : Regex.IsMatch(t, @"(3|trois) voies") ? "3 voies melange" : "non dit";
        // Les utilisations : zones d'un tunnel, chambres, sinon une batterie par utilisation nommée
        var circuits = new JsonArray();
        var mz = Regex.Match(t, @"\b(\d+|deux|trois|quatre|cinq|six|sept|huit)\s+zones");
        var mc = Regex.Match(t, @"\b(\d+|deux|trois|quatre|cinq|six|sept|huit)\s+chambres?\s*(positives?|negatives?)?");
        var mb = Regex.Match(t, @"\b(\d+|deux|trois|quatre|cinq|six|sept|huit)\s+batteries");
        if (mz.Success)
            for (int k = 1; k <= nombre(mz.Groups[1].Value); k++) circuits.Add((JsonNode)circuit($"{(t.Contains("tunnel") ? "Tunnel zone" : "Zone")} {k}", vanne));
        else if (mc.Success)
        {
            var type = mc.Groups[2].Value.StartsWith("neg") ? "négative" : mc.Groups[2].Value.StartsWith("pos") ? "positive" : "";
            for (int k = 1; k <= nombre(mc.Groups[1].Value); k++) circuits.Add((JsonNode)circuit($"Chambre {type} {k}".Replace("  ", " "), vanne));
        }
        else if (mb.Success)
            for (int k = 1; k <= nombre(mb.Groups[1].Value); k++) circuits.Add((JsonNode)circuit($"Batterie {k}", vanne));
        else circuits.Add((JsonNode)circuit(t.Contains("cta") ? "CTA" : "Batterie 1", vanne));
        return new JsonObject
        {
            ["generateurs"] = new JsonArray(new JsonObject { ["type"] = "groupe froid", ["kW"] = kw ?? 0 }),
            ["decouplage"] = t.Contains("tampon") ? "tampon 4 piquages" : "non dit",
            ["regime"] = Regex.Match(t, @"\b(-?\d+)\s?/\s?(-?\d+)\b") is { Success: true } r ? r.Value.Replace(" ", "") : "",
            ["circuits"] = circuits,
            ["fluide"] = glycol ? "eau glycolee 30" : "eau",
        };
    }

    static JsonObject circuit(string nom, string vanne) => new()
    {
        ["nom"] = nom, ["emetteur"] = "batterie froide", ["nombre"] = 1, ["kW"] = 0, ["vanne"] = vanne, ["organes_en_plus"] = new JsonArray(),
    };
}
