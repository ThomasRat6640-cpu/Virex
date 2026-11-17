// Carte de l'ensoleillement : elle doit donner exactement les valeurs du calculateur photovoltaïque.
using System.Text.Json.Nodes;
using CalculLibre.Core;
using Xunit;

public class CarteSolaireTests
{
    [Fact]
    public void LesDepartementsCouvrentLaMetropole()
    {
        Assert.Equal(96, CarteSolaire.departements.Count);
        Assert.All(CarteSolaire.departements, d => { Assert.NotEmpty(d.contours); Assert.Contains(d.zone, CarteSolaire.zones.Select(z => z.id)); });
        Assert.All(CarteSolaire.zones, z => Assert.Contains(CarteSolaire.departements, d => d.zone == z.id));   // chaque zone a des départements
        Assert.Contains("IGN", CarteSolaire.source);
        // Chaque ville de repère est dans un département de sa zone
        foreach (var (zone, v) in CarteSolaire.villes)
            Assert.Equal(zone, CarteSolaire.departementEn(v.lon, v.lat)?.zone);
        Assert.Equal("13", CarteSolaire.departementEn(5.37, 43.30)!.code);   // Marseille
        Assert.Null(CarteSolaire.departementEn(-5.0, 46.0));                 // océan Atlantique
    }

    /// La valeur de la carte × PR = le productible spécifique du calculateur, pour toutes les zones, orientations et inclinaisons.
    [Fact]
    public void MemeValeurQueLeCalculateur()
    {
        var calc = Catalog.calculator("ecl.photovoltaique")!;
        foreach (var z in CarteSolaire.zones)
            foreach (string o in new[] { "s", "seso", "eo" })
                foreach (double tilt in new[] { 0.0, 10, 30, 35, 45, 90 })
                {
                    var r = Api.compute(calc, new JsonObject { ["zone"] = new JsonObject { ["s"] = z.id }, ["orient"] = new JsonObject { ["s"] = o },
                                                              ["tilt"] = new JsonObject { ["n"] = tilt }, ["pr"] = new JsonObject { ["n"] = 0.8 } });
                    string specif = ((JsonArray)r["result"]!["keyResults"]!).First(k => (string)k!["label"]! == "Productible spécifique")!["value"]!.GetValue<string>();
                    Assert.Equal(specif, Fmt.n(CarteSolaire.irradiationPlan(z.id, o, tilt) * 0.8, 0));
                }
    }
}
