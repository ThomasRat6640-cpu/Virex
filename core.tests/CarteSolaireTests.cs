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

    /// Par département : valeurs PVGIS présentes partout, et la carte × PR = le productible du calculateur avec ce département choisi.
    [Fact]
    public void ParDepartement()
    {
        Assert.All(CarteSolaire.departements, d => { Assert.InRange(d.hOptimale, 1100, 2200); Assert.InRange(d.penteOptimale, 20, 45); });
        var calc = Catalog.calculator("ecl.photovoltaique")!;
        foreach (string code in new[] { "13", "59", "75", "2A", "74" })
            foreach (double tilt in new[] { 15.0, 38, 60 })
            {
                var r = Api.compute(calc, new JsonObject { ["dep"] = new JsonObject { ["s"] = code }, ["orient"] = new JsonObject { ["s"] = "seso" },
                                                          ["tilt"] = new JsonObject { ["n"] = tilt }, ["pr"] = new JsonObject { ["n"] = 0.8 } });
                var cles = (JsonArray)r["result"]!["keyResults"]!;
                string specif = cles.First(k => (string)k!["label"]! == "Productible spécifique")!["value"]!.GetValue<string>();
                Assert.Equal(specif, Fmt.n(CarteSolaire.irradiationDepartement(code, "seso", tilt) * 0.8, 0));
                var d = CarteSolaire.departements.First(x => x.code == code);
                Assert.Equal(Fmt.n(d.penteOptimale, 0), cles.First(k => (string)k!["label"]! == "Inclinaison optimale du département")!["value"]!.GetValue<string>());
                Assert.DoesNotContain("zone", ((JsonArray)r["visible"]!).Select(x => (string)x!));   // la grande zone est masquée
            }
        // Sans département : l'ancienne méthode par zone, inchangée
        var sans = Api.compute(calc, new JsonObject());
        Assert.Contains("zone", ((JsonArray)sans["visible"]!).Select(x => (string)x!));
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

public class CarteEuropeTests
{
    [Fact]
    public void PaysVoisins()
    {
        // Fond de carte : les voisins sont là, la France n'y est pas (dessinée par départements)
        Assert.True(CarteSolaire.pays.Count > 30);
        foreach (var nom in new[] { "Espagne", "Italie", "Allemagne", "Belgique", "Suisse", "Royaume-Uni" })
            Assert.Contains(CarteSolaire.pays, p => p.nom == nom);
        Assert.DoesNotContain(CarteSolaire.pays, p => p.code == "FRA");
        Assert.All(CarteSolaire.pays, p => Assert.NotEmpty(p.contours));
        Assert.Contains("Natural Earth", CarteSolaire.sourcePays);
        // Le cadre de la carte contient toute la France métropolitaine
        var (lonMin, lonMax, latMin, latMax) = CarteSolaire.cadre;
        Assert.True(lonMin < -5 && lonMax > 10 && latMin < 41 && latMax > 51.5);
    }
}

public class CalculParPaysTests
{
    [Fact]
    public void EspagneDansLeCalcul()
    {
        // Les pays européens sont dans la liste « dep » et le calcul prend leur ensoleillement PVGIS
        var calc = Catalog.calculator("ecl.photovoltaique")!;
        var espagne = CarteSolaire.paysIso2("es")!;
        Assert.Equal("pays:ESP", espagne.choix);
        Assert.Contains(calc.fields[0].choices, c => c.id == "pays:ESP" && c.label == "Espagne (pays)");
        Assert.True(CarteSolaire.paysCalculables.Count() >= 40);
        Assert.Null(CarteSolaire.paysIso2("MA"));   // Maroc : fond de carte, hors calcul
        var valeurs = calc.defaults.ToDictionary(kv => kv.Key, kv => kv.Value);
        valeurs["dep"] = Value.text("pays:ESP");
        var r = calc.compute(new Inputs(valeurs, calc.fields));
        Assert.Contains(r.keyResults, k => k.label == "Inclinaison optimale du pays");
        Assert.Contains(r.notes, n => n.StartsWith("Ensoleillement du pays (Espagne)"));
        // 3 kWc visés → 8 panneaux de 425 Wc = 3,4 kWc ; × H Espagne × f (sud, 30° : 1) × PR 0,8
        Assert.Equal(Fmt.n(3.4 * espagne.hOptimale * 1 * 0.8, 0), r.keyResults[0].value);
        Assert.Equal(espagne.hOptimale * CarteSolaire.facteur("s", 30), CarteSolaire.irradiationDepartement("pays:ESP", "s", 30), 6);
    }
}

public class RegionsTests
{
    [Fact]
    public void CantonsEtProvinces()
    {
        // Régions européennes chargées, avec une valeur PVGIS ; Genève est dans un canton suisse
        Assert.True(CarteSolaire.regions.Count > 300);
        Assert.All(CarteSolaire.regions, r => Assert.True(r.hOptimale > 0 && r.contours.Count > 0));
        Assert.Contains("Natural Earth", CarteSolaire.sourceRegions);
        var geneve = CarteSolaire.regionEn(6.14, 46.20);
        Assert.NotNull(geneve);
        Assert.Equal("CHE", geneve!.pays);
        // Le calcul prend la valeur de la région quand elle appartient au pays choisi
        var calc = Catalog.calculator("ecl.photovoltaique")!;
        var valeurs = calc.defaults.ToDictionary(kv => kv.Key, kv => kv.Value);
        valeurs["dep"] = Value.text("pays:CHE");
        valeurs["region"] = Value.text(geneve.id);
        var r = calc.compute(new Inputs(valeurs, calc.fields));
        Assert.Contains(r.keyResults, k => k.label == "Inclinaison optimale de la région");
        Assert.Equal(Fmt.n(3.4 * geneve.hOptimale * 0.8, 0), r.keyResults[0].value);
        // Région d'un autre pays : ignorée, valeur du pays entier
        valeurs["dep"] = Value.text("pays:ESP");
        Assert.Contains(calc.compute(new Inputs(valeurs, calc.fields)).keyResults, k => k.label == "Inclinaison optimale du pays");
    }
}

public class VillesEuropeTests
{
    [Fact]
    public void GrandesVillesAuBonEndroit()
    {
        Assert.True(CarteSolaire.villesEurope.Count > 100);
        var madrid = CarteSolaire.villesEurope.First(v => v.nom == "Madrid");
        Assert.Equal("ESP", madrid.pays); Assert.True(madrid.capitale);
        Assert.InRange(madrid.lat, 40.3, 40.5); Assert.InRange(madrid.lon, -3.8, -3.6);
        // Chaque ville d'un pays européen calculable tombe dans ce pays ou une de ses régions (position cohérente)
        var londres = CarteSolaire.villesEurope.First(v => v.nom == "Londres");
        // (les petits arrondissements de Londres ne sont pas dans les régions : le calcul prend alors la valeur du Royaume-Uni)
        Assert.True(CarteSolaire.regionEn(londres.lon, londres.lat)?.pays is null or "GBR");
        var rome = CarteSolaire.villesEurope.First(v => v.nom == "Rome");
        Assert.Equal("ITA", CarteSolaire.regionEn(rome.lon, rome.lat)?.pays);
        Assert.Contains(CarteSolaire.villesEurope, v => v.nom == "Genève" || v.nom == "Berne");
    }
}
