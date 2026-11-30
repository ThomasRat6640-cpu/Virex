// Schéma électrique unifilaire : lecture du texte, calcul des circuits, différentiels, phases et modules.
using System.Text.Json.Nodes;
using Virex.Core;
using Xunit;

public class ElecTests
{
    const string Exemple = "Tableau mono 9 kVA, chaudière, 2 circulateurs, 8 prises, éclairage, plaque de cuisson, chauffe-eau 3 kW à 25 m";

    [Fact]
    public void LitLeTexte()
    {
        var (t, c) = Elec.generer(Exemple);
        Assert.False(t.tri);
        Assert.Equal(9, t.abonnement);
        Assert.Equal(new[] { "chaudiere", "circulateur", "circulateur", "prises", "eclairage", "plaque", "chauffeeau" }, t.circuits.Select(x => x.type));
        Assert.Equal(new[] { "Circulateur 1", "Circulateur 2" }, t.circuits.Where(x => x.type == "circulateur").Select(x => x.label));
        var ce = t.circuits[^1];
        Assert.Equal(3000, ce.puissance);
        Assert.Equal(25, ce.longueur);
        Assert.Equal(15, t.circuits[0].longueur);
        Assert.Contains("monophasé", c.lignes[0]);
        Assert.Empty(c.questions);
        Assert.Equal("Tableau électrique monophasé 9 kVA", t.name);
    }

    [Fact]
    public void ComptePrisesEtChauffage()
    {
        var (t, c) = Elec.generer("20 prises, 12 points lumineux, 3 radiateurs électriques 1,5 kW, 4 radiateurs");
        Assert.Equal(2, t.circuits.Count(x => x.type == "prises"));       // 12 socles au plus par circuit
        Assert.Equal(2, t.circuits.Count(x => x.type == "eclairage"));    // 8 points au plus par circuit
        var chauffage = t.circuits.Where(x => x.type == "chauffage").ToList();
        Assert.Single(chauffage);                                         // 4 500 W sur un circuit
        Assert.Equal(4500, chauffage[0].puissance);
        Assert.Equal(9, t.abonnement);                                    // abonnement par défaut, signalé
        Assert.Contains(c.questions, q => q.Contains("abonnement"));
        Assert.Contains(c.questions, q => q.Contains("4 radiateurs"));    // radiateurs à eau : pas un circuit électrique
    }

    [Fact]
    public void TexteSansCircuit()
        => Assert.Throws<ArgumentException>(() => Elec.generer("bonjour"));

    [Fact]
    public void CalculeUnCircuit()
    {
        var t = new ElecTableau { abonnement = 9, circuits = [new ElecCircuit { type = "chauffeeau", label = "Chauffe-eau", puissance = 3000, longueur = 25 }] };
        var r = Elec.compute(t);
        var l = r.lignes.Single();
        Assert.Equal(45, r.branchement);
        Assert.Equal(3000 / 230.0, l.ib, 9);                                           // IB = P / U
        Assert.Equal(20, l.calibre);
        Assert.Equal(2.5, l.section);
        Assert.Equal(2 * 0.0225 * 25 * (3000 / 230.0) / 2.5 / 230 * 100, l.chute, 9);  // 2,55 %
        Assert.Equal("3G2,5", l.cable);
        Assert.Equal("Q1", l.repere);
        Assert.Equal(63, r.groupes.Single().calibre);                                  // différentiel ≥ réglage du branchement (45 A)
        Assert.False(r.groupes[0].typeA);
        Assert.Equal(3, r.modules);                                                    // 1 disjoncteur + 1 différentiel bipolaire
        Assert.Equal(1, r.rangees);
    }

    [Fact]
    public void AugmenteLaSectionSiLeCableEstLong()
    {
        var t = new ElecTableau { circuits = [new ElecCircuit { type = "chauffeeau", puissance = 3000, longueur = 60 }] };
        var l = Elec.compute(t).lignes.Single();
        Assert.Equal(4, l.section);          // 6,1 % en 2,5 mm², 3,8 % en 4 mm²
        Assert.True(l.sectionAugmentee);
        Assert.True(l.chute <= 5);
        Assert.Contains(Elec.note(t).notes, n => n.Contains("section portée à 4 mm²"));
    }

    [Fact]
    public void HuitCircuitsParDifferentielEtTypeA()
    {
        var t = new ElecTableau { abonnement = 12 };
        for (int k = 0; k < 10; k++) t.circuits.Add(new ElecCircuit { type = "eclairage", label = $"Éclairage {k + 1}", puissance = 800 });
        t.circuits.Add(new ElecCircuit { type = "plaque", puissance = 7200 });
        t.circuits.Add(new ElecCircuit { type = "lavelinge", puissance = 2500 });
        var r = Elec.compute(t);
        Assert.Equal(new[] { 5, 5, 2 }, r.groupes.Select(g => g.lignes.Count));
        Assert.Equal(new[] { false, false, true }, r.groupes.Select(g => g.typeA));
        Assert.Equal(new[] { "ID1", "ID2", "ID3" }, r.groupes.Select(g => g.repere));
        Assert.Equal(Enumerable.Range(1, 12).Select(k => "Q" + k), r.lignes.Select(l => l.repere));
        var plaque = r.lignes.Single(l => l.type.id == "plaque");
        Assert.Equal(32, plaque.calibre);
        Assert.Equal(6, plaque.section);
        Assert.Equal(12 + 3 * 2, r.modules);
        Assert.Equal(Status.fail, Elec.note(t).globalStatus);      // pièces desservies non dites : schéma incomplet (VX-SCH-001)
        Assert.Contains(r.constats, c => c.Regle == "VX-SCH-001" && c.Message.Contains("pièces"));
    }

    [Fact]
    public void RepartitLesPhasesEnTriphase()
    {
        var (t, _) = Elec.generer("Tableau tri 18 kVA, pompe 3 kW tri, chauffe-eau 3 kW, four 3 kW, lave-linge 2,5 kW");
        Assert.True(t.tri);
        var r = Elec.compute(t);
        Assert.Equal(30, r.branchement);
        var pompe = r.lignes.Single(l => l.circuit.tri);
        Assert.Equal("moteur", pompe.type.id);
        Assert.Equal("D", pompe.courbe);
        Assert.Equal("5G1,5", pompe.cable);
        Assert.Equal("L1-L2-L3", pompe.phase);
        Assert.Equal(3000 / (Math.Sqrt(3) * 400 * 0.8), pompe.ib, 9);
        Assert.Equal(new[] { "L1", "L2", "L3" }, r.lignes.Where(l => !l.circuit.tri).Select(l => l.phase).Order());   // une phase chacun
        Assert.Equal(3, r.phases.Count);
        Assert.True(r.groupes.All(g => g.tetra));
        Assert.Equal(40, r.groupes[0].calibre);
    }

    [Fact]
    public void JsonEtApi()
    {
        var (t, _) = Elec.generer(Exemple);
        var relu = Elec.fromJson((JsonObject)JsonNode.Parse(Elec.toJson(t).ToJsonString())!);
        Assert.Equal(Elec.toJson(t).ToJsonString(), Elec.toJson(relu).ToJsonString());

        var rep = (JsonObject)JsonNode.Parse(Api.call(new JsonObject { ["op"] = "elec.generate", ["texte"] = Exemple }.ToJsonString()))!;
        Assert.Null(rep["exception"]);
        var calc = (JsonObject)JsonNode.Parse(Api.call(new JsonObject { ["op"] = "elec.compute", ["tableau"] = rep["tableau"]!.DeepClone() }.ToJsonString()))!;
        Assert.Null(calc["exception"]);
        Assert.Equal(7, ((JsonArray)calc["results"]!["groupes"]!).Sum(g => ((JsonArray)g!["lignes"]!).Count));
        Assert.Null(calc["note"]!["error"]);
    }

    /// Normes dans les références, jamais dans les titres.
    [Fact]
    public void PasDeNormeDansLesTitres()
    {
        var (t, _) = Elec.generer(Exemple);
        var note = Elec.note(t);
        Assert.DoesNotContain(note.tables, x => x.title.Contains("NF C"));
        Assert.DoesNotContain(note.keyResults, x => x.label.Contains("NF C"));
        Assert.NotEmpty(Elec.references);
    }
}

public class TableauApiTests
{
    static System.Text.Json.Nodes.JsonObject Appel(string json) => (System.Text.Json.Nodes.JsonObject)System.Text.Json.Nodes.JsonNode.Parse(Virex.Core.Api.call(json))!;

    [Xunit.Fact]
    public void AjouterPuisCalculerUnTableau()
    {
        var t = Appel("""{"op":"tableau.ajouter","tableau":{"name":"Essai"},"famille":"interDiff"}""");
        t = Appel($$"""{"op":"tableau.ajouter","tableau":{{t.ToJsonString()}},"famille":"disjoncteur"}""");
        var r = Appel($$"""{"op":"tableau.compute","tableau":{{t.ToJsonString()}}}""");
        Xunit.Assert.Equal(2, ((System.Text.Json.Nodes.JsonArray)r["tableau"]!["appareils"]!).Count);
        Xunit.Assert.NotEmpty((System.Text.Json.Nodes.JsonArray)r["colonnes"]!);
        Xunit.Assert.NotEmpty((System.Text.Json.Nodes.JsonArray)r["etiquettes"]!);
    }

    [Xunit.Fact]
    public void LireDesMarquages()
    {
        var r = Appel("""{"op":"tableau.marquages","rangees":[["40A 30mA Type A"],["C16","C20"]]}""");
        Xunit.Assert.True(((System.Text.Json.Nodes.JsonArray)r["tableau"]!["appareils"]!).Count >= 2);
    }
}
