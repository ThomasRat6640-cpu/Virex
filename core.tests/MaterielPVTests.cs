// Matériel et prix indicatifs d'une installation photovoltaïque selon le nombre de panneaux.
using Virex.Core;
using Xunit;

public class MaterielPVTests
{
    [Fact]
    public void PetiteInstallationEnMicroOnduleurs()
    {
        var e = MaterielPV.estimer(8, 425);
        Assert.Equal(3.4, e.PuissanceKWc, 6);
        Assert.Contains(e.Lignes, l => l.Designation.StartsWith("Micro-onduleur") && l.Quantite == 8);
        Assert.DoesNotContain(e.Lignes, l => l.Designation.StartsWith("Onduleur de chaîne"));
        Assert.True(e.TotalBas > 0 && e.TotalHaut > e.TotalBas);
        // Ordre de grandeur d'une installation résidentielle : entre 0,8 et 4 € HT par Wc
        Assert.InRange(e.ParWcBas, 0.8, 4); Assert.InRange(e.ParWcHaut, 0.8, 4);
    }

    [Fact]
    public void LesQuantitesSuiventLeNombreDePanneaux()
    {
        var a = MaterielPV.estimer(100, 425); var b = MaterielPV.estimer(2000, 425);
        Assert.Contains(b.Lignes, l => l.Designation.StartsWith("Onduleur de chaîne"));
        double Rails(EstimationPV e) => e.Lignes.First(l => l.Designation == "Rail aluminium").Quantite;
        Assert.True(Rails(b) > 15 * Rails(a));
        Assert.True(b.TotalHaut > 10 * a.TotalBas);
        Assert.All(b.Lignes, l => Assert.True(l.PrixBas <= l.PrixHaut && l.Quantite >= 0));
    }

    [Fact]
    public void AucunPanneauRienAChiffrer()
    {
        var e = MaterielPV.estimer(0, 425);
        Assert.Empty(e.Lignes); Assert.Equal(0, e.TotalHaut);
    }
}

public class OmbriereParkingTests
{
    [Fact]
    public void LeParkingDonneLesPanneauxEtLaProduction()
    {
        var c = Catalog.calculator("ab.ombriere-pv")!;
        var v = c.defaults; v["places"] = Value.number(20); v["dep"] = Value.text("63");
        var r = c.compute(new Inputs(v, c.fields));
        // 20 places de 2,5 m = 50 m ; console de 5 m à 7° : 43 colonnes × 2 rangées de panneaux de 1,95 m²
        Assert.Equal("86", r.keyResults.First(k => k.label == "Nombre de panneaux").value);
        Assert.Equal("11", r.keyResults.First(k => k.label == "Nombre de portiques").value);
        Assert.Contains(r.keyResults, k => k.label == "Production annuelle estimée");
        Assert.Equal("36,55", r.keyResults.First(k => k.label == "Puissance crête installée").value);
    }

    [Fact]
    public void LeMaterielDUneOmbriereAUneStructureEtPasDeCrochets()
    {
        var e = MaterielPV.estimer(88, 425, portiques: 11);
        Assert.Contains(e.Lignes, l => l.Designation.StartsWith("Portique acier") && l.Quantite == 11);
        Assert.Contains(e.Lignes, l => l.Poste == "Fondations");
        Assert.DoesNotContain(e.Lignes, l => l.Designation.StartsWith("Crochet de toit"));
    }
}

public class OmbriereRangeesTests
{
    [Fact]
    public void DeuxRangeesDoublentLeParking()
    {
        var c = Catalog.calculator("ab.ombriere-pv")!;
        var v = c.defaults; v["places"] = Value.number(20); v["rangees"] = Value.number(2);
        var r = c.compute(new Inputs(v, c.fields));
        Assert.Equal("40", r.keyResults.First(k => k.label == "Places de parking couvertes").value);
        Assert.Equal("22", r.keyResults.First(k => k.label == "Nombre de portiques").value);
        Assert.Equal("172", r.keyResults.First(k => k.label == "Nombre de panneaux").value);
    }
}
