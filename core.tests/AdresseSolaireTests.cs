// Adresse de l'installation PV : lecture des réponses de l'IGN (sans réseau : réponses écrites à la main au même format).
using System.Globalization;
using Virex.Core;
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
    public void PhotoAerienne()
    {
        // Cadre de 2 × 60 m réels à 45,77° de latitude : 2 × 60 / cos(45,77°) ≈ 172,1 m Web Mercator
        var u = AdresseSolaire.urlPhoto(Lon, Lat, 60);
        var b = u[(u.IndexOf("BBOX=") + 5)..].Split('&')[0].Split(',').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        Assert.Equal(2 * 60 / Math.Cos(Lat * Math.PI / 180), b[2] - b[0], 1);
        Assert.Equal(b[2] - b[0], b[3] - b[1], 6);
        Assert.Contains("ORTHOIMAGERY.ORTHOPHOTOS", u);
        // Le centre au milieu, 30 m à l'est et 30 m au nord : trois quarts à droite, un quart en haut
        Assert.Equal((320.0, 320.0), AdresseSolaire.versPhoto(0, 0, 60, 640));
        Assert.Equal((480.0, 160.0), AdresseSolaire.versPhoto(30, 30, 60, 640));
        Assert.Equal((30.0, 30.0), AdresseSolaire.depuisPhoto(480, 160, 60, 640));

        // Bâtiment dessiné à la main, dans le sens des aiguilles d'une montre : remis dans l'autre sens, 10 × 8 m
        var dessine = AdresseSolaire.batimentDessine([(-5, -4), (-5, 4), (5, 4), (5, -4)], 6)!;
        Assert.Equal(80, dessine.surface, 3);
        Assert.True(AdresseSolaire.Aire(dessine.emprise) > 0);
        Assert.True(dessine.dedans);
        Assert.True(AdresseSolaire.toitDeuxPans(dessine));
        Assert.Null(AdresseSolaire.batimentDessine([(0, 0), (1, 1)], 6));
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

public class AdresseEtrangerTests
{
    [Fact]
    public void AdresseEnEspagne()
    {
        // Réponse de Nominatim (format jsonv2) : l'adresse donne le pays et le choix « pays:ESP » du calculateur
        const string json = "[{\"lat\":\"40.4155\",\"lon\":\"-3.7074\",\"display_name\":\"Plaza Mayor, Madrid, Espagne\",\"address\":{\"country_code\":\"es\"}},"
                          + "{\"lat\":\"45.7797\",\"lon\":\"3.0861\",\"display_name\":\"Clermont-Ferrand, France\",\"address\":{\"country_code\":\"fr\"}}]";
        var l = AdresseSolaire.lireAdressesMonde(json);
        Assert.Equal(2, l.Count);
        Assert.Equal("ES", l[0].pays); Assert.False(l[0].enFrance);
        Assert.Equal("pays:ESP", l[0].departement);
        Assert.Equal("63", l[1].departement); Assert.True(l[1].enFrance);   // en France : le département, par la carte
        Assert.Contains("nominatim.openstreetmap.org", AdresseSolaire.urlRechercheMonde("Plaza Mayor Madrid"));
        Assert.Empty(AdresseSolaire.lireAdressesMonde("pas du json"));
    }

    [Fact]
    public void BatimentOpenStreetMap()
    {
        // Carré de 10 m autour du point, 4 niveaux sans hauteur : 4 × 3 m
        double lon = -3.7074, lat = 40.4155, kx = 111_320 * Math.Cos(lat * Math.PI / 180), ky = 110_574;
        string P(double x, double y) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{{\"lat\":{lat + y / ky:0.########},\"lon\":{lon + x / kx:0.########}}}");
        string json = "{\"elements\":[{\"type\":\"way\",\"tags\":{\"building\":\"yes\",\"building:levels\":\"4\"},\"geometry\":["
                    + string.Join(",", P(-5, -5), P(5, -5), P(5, 5), P(-5, 5), P(-5, -5)) + "]}]}";
        var b = AdresseSolaire.lireBatimentOsm(json, lon, lat)!;
        Assert.True(b.dedans);
        Assert.Equal(100, b.surface, 0);
        Assert.Equal(12, b.hauteur);
        Assert.Equal(4, b.etages);
        Assert.Null(AdresseSolaire.lireBatimentOsm("{\"elements\":[]}", lon, lat));
        Assert.Contains("around:30,40.4155,-3.7074", AdresseSolaire.requeteBatimentsOsm(lon, lat));
    }
}

public class PhotosEtSuggestionsEuropeTests
{
    [Fact]
    public void PhotoSelonLePays()
    {
        Assert.Contains("data.geopf.fr", AdresseSolaire.photoPays("FR", 3.08, 45.77, 60).url);
        Assert.Contains("ign.es", AdresseSolaire.photoPays("es", -3.7, 40.4, 60).url);
        Assert.Contains("swissimage", AdresseSolaire.photoPays("CH", 6.14, 46.2, 60).url);
        var (url, source) = AdresseSolaire.photoPays("SE", 18.07, 59.33, 60);   // Suède : pas de source nationale libre, mosaïque européenne
        Assert.Contains("VHR_2018", url); Assert.Contains("Copernicus", source);
    }

    [Fact]
    public void SuggestionsPhoton()
    {
        const string json = "{\"features\":[{\"geometry\":{\"coordinates\":[-3.707,40.4154]},\"properties\":{\"name\":\"Plaza Mayor\",\"postcode\":\"28012\",\"city\":\"Madrid\",\"country\":\"Espagne\",\"countrycode\":\"ES\"}}]}";
        var a = Assert.Single(AdresseSolaire.lireAdressesPhoton(json));
        Assert.Equal("Plaza Mayor, 28012 Madrid, Espagne", a.libelle);
        Assert.Equal("pays:ESP", a.departement);
        Assert.Contains("photon.komoot.io", AdresseSolaire.urlSuggestionsMonde("plaza mayor"));
    }
}

public class BatimentApiOsmTests
{
    [Fact]
    public void ReponseXml()
    {
        // Carré de 10 m autour du point, 5 niveaux
        double lon = -3.7074, lat = 40.4155, kx = 111_320 * Math.Cos(lat * Math.PI / 180), ky = 110_574;
        string N(int id, double x, double y) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"<node id=\"{id}\" lat=\"{lat + y / ky:0.########}\" lon=\"{lon + x / kx:0.########}\"/>");
        string xml = "<osm>" + N(1, -5, -5) + N(2, 5, -5) + N(3, 5, 5) + N(4, -5, 5)
                   + "<way id=\"9\"><nd ref=\"1\"/><nd ref=\"2\"/><nd ref=\"3\"/><nd ref=\"4\"/><nd ref=\"1\"/><tag k=\"building\" v=\"apartments\"/><tag k=\"building:levels\" v=\"5\"/></way>"
                   + "<way id=\"10\"><nd ref=\"1\"/><nd ref=\"2\"/><tag k=\"highway\" v=\"footway\"/></way></osm>";
        var b = AdresseSolaire.lireBatimentOsmXml(xml, lon, lat)!;
        Assert.True(b.dedans);
        Assert.Equal(100, b.surface, 0);
        Assert.Equal(15, b.hauteur);
        Assert.Null(AdresseSolaire.lireBatimentOsmXml("<osm/>", lon, lat));
        Assert.Contains("api.openstreetmap.org/api/0.6/map?bbox=", AdresseSolaire.urlBatimentsOsmApi(lon, lat));
    }
}

public class PhotosNationalesTests
{
    [Fact]
    public void SourcesParPays()
    {
        Assert.Contains("minambiente", AdresseSolaire.photoPays("IT", 12.49, 41.9, 60).url);
        Assert.Contains("vlaanderen", AdresseSolaire.photoPays("BE", 4.40, 51.22, 60).url);   // Anvers
        Assert.Contains("wallonie", AdresseSolaire.photoPays("BE", 4.87, 50.47, 60).url);     // Namur
        Assert.Contains("nrw", AdresseSolaire.photoPays("DE", 6.96, 50.94, 60).url);          // Cologne
        Assert.Contains("bayern", AdresseSolaire.photoPays("DE", 11.58, 48.14, 60).url);      // Munich
        Assert.Contains("VHR_2018", AdresseSolaire.photoPays("DE", 13.40, 52.52, 60).url);    // Berlin : mosaïque européenne
    }

    [Fact]
    public void BatimentDeLaParcelleDeLAdresse()
    {
        // Point d'adresse au portail (bord de la parcelle) : le bâtiment voisin est plus près du point, mais c'est la maison de la parcelle qui est retenue
        var voisin = new Batiment([(-14, 2), (-4, 2), (-4, 10), (-14, 10)], 6, 1, "", false);
        var maison = new Batiment([(6, 4), (18, 4), (18, 14), (6, 14)], 6, 1, "", false);
        var abri = new Batiment([(2, 2), (5, 2), (5, 4), (2, 4)], 2.5, 0, "", false);
        List<(double, double)> parcelle = [(0, 0), (25, 0), (25, 20), (0, 20)];
        Assert.Same(maison, AdresseSolaire.choisirBatiment([voisin, maison, abri], [parcelle]));
        Assert.Same(voisin, AdresseSolaire.choisirBatiment([voisin, maison, abri], [parcelle], (-10, 5)));   // choix d'un clic
        Assert.Same(voisin, AdresseSolaire.choisirBatiment([voisin, maison], []));                             // sans cadastre : le plus proche
    }
}
