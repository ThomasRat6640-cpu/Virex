using Virex.Core;
using Xunit;

namespace Virex.Core.Tests;

/// Décision de Thomas (04/12) : affichage en g d'eau/kg d'air sec, moteur en kg/kg, une seule conversion à l'affichage.
public class HumiditeAbsolueTests
{
    [Fact]
    public void Temoin_0_008_kg_par_kg_donne_8_g()
    {
        Assert.Equal(8.0, HumiditeAbsolue.EnGrammes(0.008), 12);
        Assert.Equal(Fmt.n(8.0, 2), HumiditeAbsolue.Texte(0.008));
        Assert.Equal($"{Fmt.n(8.0, 2)} g d'eau/kg d'air sec", HumiditeAbsolue.AvecUnite(0.008));
    }

    [Fact]
    public void Le_libelle_se_distingue_de_l_humidite_relative()
    {
        Assert.Equal("g d'eau/kg d'air sec", HumiditeAbsolue.Unite);
        Assert.DoesNotContain("%", HumiditeAbsolue.Unite);
    }

    [Theory]
    [InlineData("vent.air-humide", "Humidité absolue")]
    [InlineData("don.air-humide", "Humidité absolue x")]
    public void Les_calculateurs_affichent_des_grammes_le_moteur_reste_en_kg(string id, string libelle)
    {
        var c = Catalog.calculator(id)!;
        var r = c.compute(new Inputs(c.defaults, c.fields));
        var k = r.keyResults.Single(x => x.label == libelle);
        Assert.Equal(HumiditeAbsolue.Unite, k.unit);
        var valeur = double.Parse(k.value.Replace(" ", "").Replace(",", "."), System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(valeur, 1, 30);   // des grammes par kilogramme (moteur : 0,001 à 0,030 kg/kg)
        Assert.All(r.steps, s => Assert.DoesNotContain("kge/kgas", s.result + s.formula + s.substituted));
    }

    [Fact]
    public void Diagramme_courbe_de_l_humidite_absolue_en_grammes()
    {
        var courbes = PsychroCourbes.passantPar(new PsychroPoint("A", 25, 8.0));
        var w = courbes.Single(x => x.nature == PsychroNature.humiditeAbsolue);
        Assert.Contains("g d'eau/kg d'air sec", w.libelle);
        Assert.Contains(Fmt.n(8.0, 2), w.libelle);
    }
}
