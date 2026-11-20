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
