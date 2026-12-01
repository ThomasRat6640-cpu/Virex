// Lecture d'un toit par l'IA : conversion de la réponse (pourcentages de l'image → mètres, faîtage → pan exposé).
using Virex.Core;
using Xunit;

public class LectureToitTests
{
    [Fact]
    public void ReponseLue()
    {
        // Photo de 2 × 30 m ; cheminée au centre-haut, faîtage est-ouest : pan exposé plein sud
        var l = LectureToit.lire("""{"forme":"deux pans","faitage":"est-ouest","obstacles":[{"type":"cheminée","x":50,"y":25}],"ombres":[{"cote":"est","cause":"arbre"}],"confiance":"moyenne"}""", 30);
        Assert.Equal("deux pans", l.forme);
        Assert.Equal(0, l.faitage);
        Assert.Equal(0, l.azimut!.Value, 1);
        Assert.Equal("s", l.orientation);
        var c = Assert.Single(l.obstacles);
        Assert.Equal(0, c.x, 2); Assert.Equal(15, c.y, 2);
        Assert.Equal(LectureToit.rayonLibre("cheminée"), c.rayon);
        Assert.Equal("ombre d'un arbre côté est", Assert.Single(l.ombres));
    }

    [Fact]
    public void ReponseIncomplete()
    {
        // Terrasse : pas de faîtage ; valeurs inconnues ramenées à « autre » et confiance faible
        var l = LectureToit.lire("""{"forme":"terrasse","faitage":"nord-sud","obstacles":[{"type":"piscine","x":150,"y":-3}],"ombres":[],"confiance":"?"}""", 20);
        Assert.Null(l.faitage); Assert.Null(l.orientation);
        Assert.Equal("autre", l.obstacles[0].type);
        Assert.Equal(20, l.obstacles[0].x, 2); Assert.Equal(20, l.obstacles[0].y, 2);
        Assert.Equal("faible", l.confiance);
    }

    [Fact]
    public void FaitageNordSudDonneLePanOuestOuEst()
    {
        var l = LectureToit.lire("""{"forme":"deux pans","faitage":"nord-sud","obstacles":[],"ombres":[],"confiance":"bonne"}""", 30);
        Assert.Equal(90, Math.Abs(l.azimut!.Value), 1);
        Assert.Equal("eo", l.orientation);
    }
}
