using System.Globalization;
using Xunit;

namespace Virex.Core.Tests;

// V-03 (L04) : bilan d'eau de « Évolutions de l'air humide ». Un mélange n'injecte ni ne condense d'eau ;
// l'eau injectée et les condensats sont des postes distincts ; le bilan global (A, B, injectée = soufflé, écarté, condensats) est fermé.
// Références écrites à part (Pws Hyland-Wexler, p = 101 325 Pa), tolérance max(0,01 kg/h ; 0,5 %).
public class BilanEauCtaTests
{
    static readonly Calculator Calc = Catalog.calculator("vent.evolutions-air")!;
    const double P = 101325;

    static double Pws(double t)
    {
        double T = t + 273.15;
        return Math.Exp(-5.8002206e3 / T + 1.3914993 - 4.8640239e-2 * T + 4.1764768e-5 * T * T - 1.4452093e-8 * T * T * T + 6.5459673 * Math.Log(T));
    }
    static double W(double t, double hr) { var pw = hr / 100 * Pws(t); return 0.621945 * pw / (P - pw); }
    static double H(double t, double w) => 1.006 * t + w * (2501 + 1.86 * t);
    static double Hr(double t, double w) => 100 * (P * w / (0.621945 + w)) / Pws(t);
    static double Qm(double qv, double t, double w) => qv / (0.287042 * (t + 273.15) * (1 + 1.607858 * w) / (P / 1000));
    /// Humidification adiabatique à h constant jusqu'à hr : nouvelle teneur en eau.
    static double Adiab(double t, double w, double hr)
    {
        double h = H(t, w), lo = -30, hi = t;
        for (int k = 0; k < 100; k++) { var m = (lo + hi) / 2; var wm = (h - 1.006 * m) / (2501 + 1.86 * m); if (Hr(m, wm) > hr) lo = m; else hi = m; }
        var tt = (lo + hi) / 2; return (h - 1.006 * tt) / (2501 + 1.86 * tt);
    }

    static CalcResult Calculer(params (string id, object v)[] saisies)
    {
        var v = Calc.defaults;
        foreach (var k in new[] { "type1", "type2", "type3" }) v[k] = Value.text("aucun");
        foreach (var (id, x) in saisies) v[id] = x is string s ? Value.text(s) : Value.number(Convert.ToDouble(x));
        return Calc.calculer(new Inputs(v, Calc.fields));
    }
    static double Cle(CalcResult r, string debut) =>
        double.Parse(r.keyResults.First(k => k.label.StartsWith(debut)).value.Replace(',', '.').Replace(" ", ""), CultureInfo.InvariantCulture);
    static void Proche(double attendu, double obtenu) => Assert.InRange(Math.Abs(obtenu - attendu), 0, Math.Max(0.01, 0.005 * Math.Abs(attendu)));
    static void BilanFerme(CalcResult r)
    {
        Assert.Null(r.error);
        Assert.Equal(Status.ok, r.checks.Single(c => c.label.StartsWith("Bilan d'eau fermé")).status);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(60.0)]
    [InlineData(100.0)]
    public void MelangeSeulNInjecteRien(double part)
    {
        var r = Calculer(("type1", "melange"), ("val1", part));
        BilanFerme(r);
        Assert.Equal(0, Cle(r, "Eau injectée"));
        Assert.Equal(0, Cle(r, "Condensats"));
    }

    [Fact]
    public void BilanDuMelangeAvecLesFluxEntrants()
    {
        // Cas de la fiche : A 5 °C / 80 %, B 20 °C / 50 %, 60 % de B, 2 000 m³/h → A qm·wA 10,875 ; B 10,983 ; écarté 0,6·qm·wA 6,525 ; soufflé 15,333 kg/h (10,875 + 10,983 − 6,525)
        var r = Calculer(("type1", "melange"), ("val1", 60));
        var bilan = r.tables.Single(t => t.title == "Bilan d'eau").rows;
        double wa = W(5, 80), wb = W(20, 50), qm = Qm(2000, 5, wa);
        double Ligne(string debut) => double.Parse(bilan.First(l => l[0].Contains(debut))[2].Replace(',', '.').Replace(" ", ""), CultureInfo.InvariantCulture);
        Proche(qm * wa, Ligne("Air A entrant"));
        Proche(qm * 0.6 * wb, Ligne("Air B entrant"));
        Proche(qm * 0.6 * wa, Ligne("Air amont écarté"));
        Proche(qm * (0.4 * wa + 0.6 * wb), Ligne("Air soufflé"));
    }

    [Fact]
    public void ChauffageSecNInjecteRien()
    {
        var r = Calculer(("type1", "chauffage"), ("val1", 25));
        BilanFerme(r);
        Assert.Equal(0, Cle(r, "Eau injectée"));
        Assert.Equal(0, Cle(r, "Condensats"));
    }

    [Fact]
    public void BatterieHumideDonneDesCondensats()
    {
        var r = Calculer(("ta", 30), ("hra", 60), ("adp", 10), ("type1", "refroid"), ("val1", 14));
        BilanFerme(r);
        double w0 = W(30, 60), wAdp = W(10, 100), s = (30 - 14) / (30.0 - 10);
        Proche(Qm(2000, 30, w0) * s * (w0 - wAdp), Cle(r, "Condensats"));
        Assert.Equal(0, Cle(r, "Eau injectée"));
    }

    [Fact]
    public void HumidificationSeule()
    {
        var r = Calculer(("ta", 20), ("hra", 30), ("type1", "adiab"), ("val1", 50));
        BilanFerme(r);
        double w0 = W(20, 30);
        Proche(Qm(2000, 20, w0) * (Adiab(20, w0, 50) - w0), Cle(r, "Eau injectée"));
        Assert.Equal(0, Cle(r, "Condensats"));
    }

    [Fact]
    public void ChaineParDefautInjecteSeulementLHumidification()
    {
        var r = Calc.calculer(new Inputs(Calc.defaults, Calc.fields));   // mélange 60 %, chauffage 25 °C, adiabatique 40 %
        BilanFerme(r);
        double wa = W(5, 80), wb = W(20, 50), qm = Qm(2000, 5, wa), wm = 0.4 * wa + 0.6 * wb;
        double h2 = H(25, wm), t2 = 25;
        Proche(qm * (Adiab(t2, wm, 40) - wm), Cle(r, "Eau injectée"));   // ≈ 2,13 kg/h (avant : 6,59)
        Proche(2.13, Cle(r, "Eau injectée"));
        _ = h2;
    }

    [Fact]
    public void MelangeApresHumidification()
    {
        var r = Calculer(("ta", 20), ("hra", 30), ("type1", "adiab"), ("val1", 50), ("type2", "melange"), ("val2", 50));
        BilanFerme(r);
        double w0 = W(20, 30);
        Proche(Qm(2000, 20, w0) * (Adiab(20, w0, 50) - w0), Cle(r, "Eau injectée"));
    }
}
