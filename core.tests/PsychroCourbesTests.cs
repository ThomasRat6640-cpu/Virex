using Xunit;

namespace Virex.Core.Tests;

/// Courbes du diagramme de l'air humide qui passent par un point.
public class PsychroCourbesTests
{
    static readonly PsychroPoint A = PsychroPoint.hr("A", 25, 50);

    [Fact]
    public void SixCourbesPassentParLePoint()
    {
        var cs = PsychroCourbes.passantPar(A);
        Assert.Equal(6, cs.Count);
        foreach (var c in cs)
        {
            Assert.True(c.trace.Count >= 2, c.libelle);
            // distance du point au tracé (segments), en unités du diagramme
            double d = double.MaxValue;
            for (int k = 0; k + 1 < c.trace.Count; k++) d = Math.Min(d, Dist(A.t, A.w, c.trace[k], c.trace[k + 1]));
            Assert.True(d < 0.05, $"{c.libelle} passe à {d} du point");
        }
    }

    [Fact]
    public void ValeursLuesAuPoint()
    {
        var cs = PsychroCourbes.passantPar(A).ToDictionary(c => c.nature);
        Assert.Equal(25, cs[PsychroNature.temperature].valeur, 6);
        Assert.Equal(50, cs[PsychroNature.humiditeRelative].valeur, 3);
        // Valeurs usuelles à 25 °C / 50 % au niveau de la mer : W ≈ 9,9 g/kg, h ≈ 50,3 kJ/kg, Th ≈ 17,9 °C, v ≈ 0,858 m³/kg
        Assert.InRange(A.w, 9.7, 10.1);
        Assert.InRange(cs[PsychroNature.enthalpie].valeur, 49.8, 50.8);
        Assert.InRange(cs[PsychroNature.temperatureHumide].valeur, 17.6, 18.2);
        Assert.InRange(cs[PsychroNature.volume].valeur, 0.855, 0.861);
    }

    [Fact]
    public void LesCourbesSArretentALaSaturation()
    {
        foreach (var c in PsychroCourbes.passantPar(A))
        {
            if (c.nature is PsychroNature.humiditeRelative or PsychroNature.humiditeAbsolue) continue;
            foreach (var (t, w) in c.trace) Assert.True(w <= Psy.wSat(t) * 1000 + 0.05, $"{c.libelle} au-dessus de la saturation à {t} °C");
            Assert.True(c.trace.Min(q => q.w) < 0.05 || c.nature == PsychroNature.volume && c.trace.Min(q => q.t) <= PsychroCourbes.tMin + 0.3, c.libelle);
        }
    }

    [Fact]
    public void TemperatureHumideEgaleSecheASaturation()
    {
        Assert.Equal(20, Psy.tHumide(20, Psy.wSat(20)), 2);
    }

    static double Dist(double x, double y, (double t, double w) a, (double t, double w) b)
    {
        double dx = b.t - a.t, dy = b.w - a.w, l2 = dx * dx + dy * dy;
        double u = l2 == 0 ? 0 : Math.Clamp(((x - a.t) * dx + (y - a.w) * dy) / l2, 0, 1);
        return Math.Sqrt(Math.Pow(x - a.t - u * dx, 2) + Math.Pow(y - a.w - u * dy, 2));
    }
}
