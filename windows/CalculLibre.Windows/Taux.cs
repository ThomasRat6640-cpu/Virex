// Taux d'utilisation d'une vérification, lu sur les textes « calculé » et « limite » fournis par le cœur.
// Aucun calcul métier : on compare deux nombres déjà affichés. Si la limite n'est pas une borne simple
// (« ≤ 5 % », « ≥ 20 A »), il n'y a pas de taux et donc pas de jauge.
using System.Globalization;
using System.Text.RegularExpressions;
using CalculLibre.Core;

namespace CalculLibre.Windows;

static partial class Taux
{
    // Nombre au format français : chiffres groupés par espaces (normales, insécables ou fines), virgule décimale.
    [GeneratedRegex(@"[-−]?\d{1,3}(?:[   ]\d{3})+(?:,\d+)?|[-−]?\d+(?:,\d+)?")]
    private static partial Regex Nombre();

    static double? Premier(string s)
    {
        var m = Nombre().Match(s);
        if (!m.Success) return null;
        var t = m.Value.Replace(" ", "").Replace(" ", "").Replace(" ", "").Replace('−', '-').Replace(',', '.');
        return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
    }

    /// Part de la limite utilisée (1 = pile à la limite), ou null quand il n'y a pas de borne simple.
    /// « ≤ L » : calculé / L. « ≥ L » : L / calculé (une marge qui fond fait monter le taux).
    public static double? De(Check c)
    {
        var lim = c.limit.Trim();
        if (lim.Length < 2) return null;
        char signe = lim[0];
        bool max = signe is '≤' or '<', min = signe is '≥' or '>';
        if (!max && !min) return null;
        var reste = lim[1..];
        // Plage ou alternative (« < 200 ou > 2 500 Hz », « 0,1 à 1,5 m/s ») : pas de taux simple.
        if (reste.Contains(" ou ") || reste.Contains(" à ") || c.computed.Contains('>') || c.computed.Contains('<')) return null;
        var l = Premier(reste);
        var v = Premier(c.computed);
        if (l == null || v == null) return null;
        double r;
        if (max) { if (!(l > 0) || v < 0) return null; r = v.Value / l.Value; }
        else { if (!(v > 0) || l < 0) return null; r = l.Value / v.Value; }
        return double.IsFinite(r) ? r : null;
    }

    /// Texte court : « 78 % de la limite ».
    public static string Texte(double r) => $"{Fmt.n(r * 100, 0)} % de la limite";
}
