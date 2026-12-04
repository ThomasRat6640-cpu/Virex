using System.Globalization;
using System.Text.Json.Nodes;
using Xunit;

namespace Virex.Core.Tests;

// V-17 (L04) : une longueur négative est refusée au point d'entrée commun ; 0 m donne exactement 0 mCE ;
// une longueur positive concorde avec un calcul Colebrook-White indépendant (écart ≤ max(0,001 mCE ; 0,5 %)).
public class LongueurTests
{
    static readonly Calculator Calc = Catalog.calculator("plomb.perte-charge")!;

    static CalcResult Calculer(double L)
    {
        var v = Calc.defaults; v["longueur"] = Value.number(L);
        return Calc.calculer(new Inputs(v, Calc.fields));
    }

    static double Nombre(CalcResult r, string debut) =>
        double.Parse(r.keyResults.First(k => k.label.StartsWith(debut)).value.Replace(',', '.').Replace(" ", ""), CultureInfo.InvariantCulture);

    /// Référence écrite à part : Q 0,4 L/s, D 20 mm, k 0,01 mm, 10 °C, singularités 20 %.
    static double Reference(double L)
    {
        double q = 0.4e-3, d = 0.020, k = 0.01e-3, t = 10;
        double nu = 1.79e-6 / (1 + 0.0337 * t + 0.000221 * t * t);
        double v = q / (Math.PI * d * d / 4), re = v * d / nu, f = 0.02;
        for (int n = 0; n < 200; n++) f = Math.Pow(-2 * Math.Log10(k / (3.7 * d) + 2.51 / (re * Math.Sqrt(f))), -2);
        return f * v * v / (2 * 9.81 * d) * L * 1.2;
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(-0.001)]
    [InlineData(double.NaN)]
    public void LongueurNegativeRefusee(double L)
    {
        var r = Calculer(L);
        Assert.Equal("La longueur développée doit être positive ou nulle.", r.error);
        Assert.Empty(r.keyResults);
    }

    [Fact]
    public void LongueurNegativeRefuseeParLApi()
    {
        var res = Api.compute(Calc, new JsonObject { ["longueur"] = new JsonObject { ["n"] = -1.0 } })["result"]!.ToJsonString();
        Assert.Contains("positive ou nulle", res);
        Assert.DoesNotContain("-0,135", res);
    }

    [Fact]
    public void LongueurNulleDonneZero()
    {
        var r = Calculer(0);
        Assert.Null(r.error);
        Assert.Equal(0, Nombre(r, "Perte de charge du tronçon"));
        Assert.Equal(0, Nombre(r, "Perte de charge (Flamant)"));
        Assert.Contains(r.checks, c => c.status == Status.info && c.label.StartsWith("Longueur nulle."));
    }

    [Theory]
    [InlineData(0.1)]
    [InlineData(25.0)]
    public void LongueurPositiveConcordeAvecLaReference(double L)
    {
        var r = Calculer(L);
        Assert.Null(r.error);
        var attendu = Reference(L);
        Assert.InRange(Math.Abs(Nombre(r, "Perte de charge du tronçon") - attendu), 0, Math.Max(0.001, 0.005 * attendu));
        Assert.DoesNotContain(r.checks, c => c.label.StartsWith("Longueur nulle."));
    }

    [Fact]
    public void LeMinimumMetierNeVautQueSurLesChampsDeclares()
    {
        // Les autres minimums restent ceux des flèches : hauteur géométrique, températures et azimuts négatifs légitimes.
        Assert.Equal(["plomb.perte-charge/longueur"],
            Catalog.all.SelectMany(c => c.fields.Where(f => f.minStrict).Select(f => c.id + "/" + f.id)).ToList());
    }
}
