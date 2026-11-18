// Adresse de l'installation PV : lecture des réponses de l'IGN (sans réseau : réponses écrites à la main au même format).
using System.Globalization;
using CalculLibre.Core;
using Xunit;

public class AdresseSolaireTests
{
    const double Lon = 3.08, Lat = 45.77;

    /// Réponse WFS d'un bâtiment rectangulaire (longueur × largeur m), tourné de `angle`° depuis l'est, décalé de (dx, dy) m.
    static string Rectangle(double longueur, double largeur, double angle, double dx = 0, double dy = 0, string hauteur = "6.2", int etages = 2)
    {
        double kx = 111_320 * Math.Cos(Lat * Math.PI / 180), ky = 110_574, a = angle * Math.PI / 180;
        var coins = new[] { (-1.0, -1.0), (1.0, -1.0), (1.0, 1.0), (-1.0, 1.0), (-1.0, -1.0) }.Select(c =>
        {
            double x = c.Item1 * longueur / 2, y = c.Item2 * largeur / 2;
            double xr = x * Math.Cos(a) - y * Math.Sin(a) + dx, yr = x * Math.Sin(a) + y * Math.Cos(a) + dy;
            return string.Create(CultureInfo.InvariantCulture, $"[{Lon + xr / kx:0.#########},{Lat + yr / ky:0.#########},400]");
        });
        return "{\"type\":\"Feature\",\"geometry\":{\"type\":\"MultiPolygon\",\"coordinates\":[[[" + string.Join(",", coins) + "]]]},"
             + $"\"properties\":{{\"hauteur\":{hauteur},\"nombre_d_etages\":{etages},\"usage_1\":\"Résidentiel\",\"construction_legere\":false}}}}";
    }

    static string Reponse(params string[] batiments) => "{\"type\":\"FeatureCollection\",\"features\":[" + string.Join(",", batiments) + "]}";

    [Fact]
    public void LitLAdresse()
    {
        const string json = "{\"type\":\"FeatureCollection\",\"features\":[{\"type\":\"Feature\",\"geometry\":{\"type\":\"Point\",\"coordinates\":[2.308628,48.850699]},"
                          + "\"properties\":{\"label\":\"20 Avenue de Ségur 75007 Paris\",\"citycode\":\"75107\",\"depcode\":\"75\"}}]}";
        var a = Assert.Single(AdresseSolaire.lireAdresses(json));
        Assert.Equal("20 Avenue de Ségur 75007 Paris", a.libelle);
        Assert.Equal("75", a.departement);
        Assert.Equal(48.850699, a.lat, 6);
        Assert.Empty(AdresseSolaire.lireAdresses("pas du json"));
        Assert.Contains("q=12%20rue%20des%20Lilas", AdresseSolaire.urlRecherche(" 12 rue des Lilas "));
        Assert.Contains("POINT(45.77 3.08)", Uri.UnescapeDataString(AdresseSolaire.urlBatiments(Lon, Lat)));   // latitude d'abord pour la BD TOPO
    }

    [Fact]
    public void TrouveLeBatimentDeLAdresse()
    {
        // La maison qui contient le point, pas le grand voisin plus loin
        var json = Reponse(Rectangle(40, 20, 0, dx: 35), Rectangle(12, 8, 30));
        var b = AdresseSolaire.lireBatiment(json, Lon, Lat)!;
        Assert.True(b.dedans);
        Assert.Equal(4, b.emprise.Count);
        Assert.Equal(96, b.surface, 0);
        Assert.Equal(6.2, b.hauteur);
        Assert.Equal(30, AdresseSolaire.directionFaitage(b), 0);   // faîtage le long du grand côté
        Assert.True(AdresseSolaire.toitDeuxPans(b));
        // Pan exposé : faîtage à 30° depuis l'est → pan tourné de 30° vers l'est
        Assert.Equal(-30, AdresseSolaire.azimutPanExpose(30), 1);
        Assert.Equal("seso", AdresseSolaire.orientationProche(-30));

        // Aucun bâtiment contenant le point : le plus proche ; hauteur inconnue → étages × 2,8 m
        var proche = AdresseSolaire.lireBatiment(Reponse(Rectangle(10, 10, 0, dx: 30), Rectangle(10, 10, 0, dx: 12, hauteur: "null", etages: 3)), Lon, Lat)!;
        Assert.False(proche.dedans);
        Assert.Equal(8.4, proche.hauteur);
        Assert.Null(AdresseSolaire.lireBatiment(Reponse(), Lon, Lat));
    }

    [Fact]
    public void OrientationsDuPan()
    {
        Assert.Equal(0, AdresseSolaire.azimutPanExpose(0));        // faîtage est-ouest : pan plein sud
        Assert.Equal(45, AdresseSolaire.azimutPanExpose(135), 1);  // pan sud-ouest
        Assert.Equal(90, Math.Abs(AdresseSolaire.azimutPanExpose(90)), 1);   // faîtage nord-sud : pans est et ouest
        Assert.Equal("s", AdresseSolaire.orientationProche(10));
        Assert.Equal("eo", AdresseSolaire.orientationProche(-80));
        // Maison carrée tournée de 70° : faîtage à 160°, pan tourné de 20° vers l'ouest (le plus au sud des deux possibles)
        var carre = AdresseSolaire.lireBatiment(Reponse(Rectangle(10, 10, 70)), Lon, Lat)!;
        Assert.Equal(20, AdresseSolaire.azimutPanExpose(AdresseSolaire.directionFaitage(carre)), 0);
    }
}
