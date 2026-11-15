// Câblage électrique de chaufferie : il se déduit du schéma P&ID (régulateur, sondes, circulateurs, vannes, générateur).
using System.Text.Json.Nodes;
using CalculLibre.Core;
using Xunit;
using static CalculLibre.Core.PidGen;

public class CablageTests
{
    const string Texte = "Chaudière gaz 24 kW, 2 circuits radiateurs, 1 circuit plancher chauffant, ballon ECS";

    static bool Cable(SymbolKind k) => new[] { SymbolKind.sonde, SymbolKind.pompe, SymbolKind.vanne3V, SymbolKind.vanne2VMot, SymbolKind.chaudiere, SymbolKind.aquastat }.Contains(k);

    [Fact]
    public void ChaqueAppareilDuSchemaEstCable()
    {
        var (s, _) = SchemaGenerator.generer(Texte);
        var r = Cablage.compute(s);
        var liaisons = r.liaisons.ToList();
        Assert.NotEmpty(r.regulateurs);
        Assert.Equal(s.items.Where(i => Cable(i.kind)).Select(i => i.id).Order(), liaisons.Select(l => l.itemId).Order());
        Assert.Equal(Enumerable.Range(1, liaisons.Count).Select(k => "W" + k), liaisons.Select(l => l.repere));   // un repère par câble, dans l'ordre

        int pompes = s.items.Count(i => i.kind == SymbolKind.pompe);
        Assert.True(pompes >= 3);
        Assert.Equal(pompes, liaisons.Count(l => l.nom == "Circulateur"));
        Assert.All(liaisons.Where(l => l.nom == "Circulateur"), l => { Assert.Equal("3G1,5 mm²", l.cable); Assert.True(l.puissance); Assert.EndsWith("· N · PE", l.bornes); });
        var ext = liaisons.Single(l => l.appareil == "S ext");
        Assert.Equal("2 × 0,75 mm²", ext.cable);
        Assert.False(ext.puissance);
        Assert.StartsWith("B", ext.bornes);
        Assert.Contains(liaisons, l => l.nom == "Chaudière" && l.bornes.Contains("contact sec"));
    }

    [Fact]
    public void CompteLesEntreesEtLesSorties()
    {
        var (s, _) = SchemaGenerator.generer(Texte);
        var r = Cablage.compute(s);
        foreach (var g in r.regulateurs)
        {
            Assert.Equal(g.liaisons.Count(l => l.rang == 0), g.entreesSonde);
            int v3v = g.liaisons.Count(l => l.nom == "Vanne 3 voies"), aquastats = g.liaisons.Count(l => l.nom == "Aquastat");
            Assert.Equal(g.liaisons.Count(l => l.rang >= 2) + v3v - aquastats, g.sortiesRelais);   // 2 relais par vanne 3 voies, aucun pour l'aquastat
            Assert.Equal(g.liaisons.OrderBy(l => l.rang).Select(l => l.repere), g.liaisons.Select(l => l.repere));   // sondes d'abord, sorties ensuite
        }
        Assert.Contains(r.alimentations, a => a.appareil.Contains("régulateur") && a.protection == "Disjoncteur 2 A");
        Assert.Contains(r.alimentations, a => a.protection == "Disjoncteur 10 A" && a.cable == "3G1,5 mm²");   // chaudière
        Assert.Null(Cablage.note(s).error);
    }

    [Fact]
    public void RegulateurSolaireSepare()
    {
        var (s, _) = SchemaGenerator.generer("Chauffe-eau solaire 4 m2 avec ballon et appoint électrique");
        var r = Cablage.compute(s);
        var solaire = r.regulateurs.Single(g => g.label.Contains("solaire"));
        Assert.Contains(solaire.liaisons, l => l.appareil.Contains("capteur"));
        Assert.Contains(solaire.liaisons, l => l.nom == "Circulateur");
    }

    [Fact]
    public void DonneLeTableauElectrique()
    {
        var (s, _) = SchemaGenerator.generer(Texte);
        string texte = Cablage.texteTableau(s);
        var (t, _) = Elec.generer(texte);
        Assert.Equal(s.items.Count(i => i.kind == SymbolKind.pompe), t.circuits.Count(c => c.type == "circulateur"));
        Assert.Single(t.circuits, c => c.type == "chaudiere");
        Assert.Single(t.circuits, c => c.type == "regulation");
        Assert.Null(Elec.note(t).error);
    }

    [Fact]
    public void SchemaSansRienACabler()
    {
        Assert.NotNull(Cablage.note(new Schema("vide")).error);
        var rep = (JsonObject)JsonNode.Parse(Api.call(new JsonObject { ["op"] = "elec.cablage", ["schema"] = Pid.toJson(SchemaGenerator.generer(Texte).Item1) }.ToJsonString()))!;
        Assert.Null(rep["exception"]);
        Assert.NotEmpty((JsonArray)rep["results"]!["regulateurs"]!);
    }
}
