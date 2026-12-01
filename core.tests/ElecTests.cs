// Schéma électrique unifilaire : lecture du texte, dimensionnement par le tableau 10-1F, différentiels, phases, modules.
// Chaque défaut de l'audit (collab/thomas/AUDIT-ELEC.md, lots A et B) a son piège.
using System.Text.Json.Nodes;
using Virex.Core;
using Virex.Core.Electrique;
using Xunit;

public class ElecTests
{
    const string Exemple = "Tableau mono 9 kVA, chaudière 150 W chaufferie, 2 circulateurs 100 W chaufferie, 8 prises séjour, éclairage séjour, plaque de cuisson cuisine, chauffe-eau 3 kW cellier à 25 m";

    static ElecResultats C(string texte) => Elec.compute(Elec.generer(texte).tableau);
    static ElecLigne L(ElecResultats r, string type) => r.lignes.First(l => l.type.id == type);
    static ElecGroupe G(ElecResultats r, ElecLigne l) => r.groupes.First(g => g.lignes.Contains(l));

    [Fact]
    public void LitLeTexte()
    {
        var (t, c) = Elec.generer(Exemple);
        Assert.False(t.tri);
        Assert.Equal(9, t.abonnement);
        Assert.Equal(new[] { "chaudiere", "circulateur", "circulateur", "prises", "eclairage", "plaque", "chauffeeau" }, t.circuits.Select(x => x.type));
        Assert.Equal(new[] { "Circulateur 1", "Circulateur 2" }, t.circuits.Where(x => x.type == "circulateur").Select(x => x.label));
        Assert.Equal((3000.0, 25.0, "Cellier"), (t.circuits[^1].puissance, t.circuits[^1].longueur, t.circuits[^1].pieces));
        Assert.Equal(8, t.circuits.Single(x => x.type == "prises").prises);
        Assert.Contains("monophasé", c.lignes[0]);
        Assert.Equal("Tableau électrique monophasé 9 kVA", t.name);
        Assert.DoesNotContain(c.questions, q => q.Contains("pièces"));   // chaque circuit a sa pièce
    }

    [Fact]
    public void AucuneValeurParDefaut()
    {
        // Décision 3 : ni puissance ni abonnement inventés
        var (t, c) = Elec.generer("pompe, éclairage, 4 prises");
        Assert.Equal(0, t.abonnement);
        Assert.Equal(0, t.circuits.Single(x => x.type == "moteur").puissance);
        Assert.Contains(c.questions, q => q.Contains("abonnement"));
        Assert.Contains(c.questions, q => q.Contains("Pompe") || q.Contains("Moteur"));
        var r = Elec.compute(t);
        var pompe = L(r, "moteur");
        Assert.NotNull(pompe.aCalculer);
        Assert.Equal(0, pompe.calibre);
        Assert.Contains(r.constats, k => k.Regle == "VX-PUI-001" && k.ACalculer);
        Assert.Equal(16, L(r, "eclairage").calibre);   // ligne fixe du tableau 10-1F : pas besoin de puissance
        Assert.Null(Elec.note(t).error);
    }

    [Fact]
    public void ComptePrisesEtChauffage()
    {
        var (t, _) = Elec.generer("20 prises, 12 points lumineux, 3 radiateurs électriques 1,5 kW, 4 radiateurs");
        Assert.Equal(2, t.circuits.Count(x => x.type == "prises"));
        Assert.Equal(2, t.circuits.Count(x => x.type == "eclairage"));
        var chauffage = t.circuits.Single(x => x.type == "chauffage");
        Assert.Equal(4500, chauffage.puissance);
        var r = Elec.compute(t);
        Assert.Equal((20.0, 2.5), (L(r, "chauffage").calibre, L(r, "chauffage").section));   // 4 500 W : 2,5 mm² / 20 A
    }

    [Fact]
    public void CalculeUnCircuit()
    {
        var t = new ElecTableau { abonnement = 9, circuits = [new ElecCircuit { type = "chauffeeau", label = "Chauffe-eau", puissance = 3000, longueur = 25 }] };
        var r = Elec.compute(t);
        var l = r.lignes.Single();
        Assert.Equal(45, r.branchement);
        Assert.Equal(3000 / 230.0, l.ib, 9);
        Assert.Equal((20.0, 2.5, "3G2,5", "Q1"), (l.calibre, l.section, l.cable, l.repere));
        Assert.Equal(2 * 0.0225 * 25 * (3000 / 230.0) / 2.5 / 230 * 100, l.chute, 9);
        Assert.Equal(2, r.groupes.Count);                                  // VX-DDR-001 : au moins 2 différentiels
        Assert.Equal(25, G(r, l).calibre);                                 // 10-1G : 1 × 20 A en aval, donc 25 A suffit
    }

    [Fact]
    public void A1_AuDelaDuTableauCestACalculer()
    {
        var r = C("Tableau mono 12 kVA, four 40 kW cuisine, pompe 15 kW garage");
        var pompe = L(r, "moteur");
        Assert.NotNull(pompe.aCalculer);
        Assert.Equal("à calculer", pompe.cable);
        Assert.Equal(20, L(r, "four").calibre);                            // four : circuit spécialisé 2,5 mm² / 20 A
        Assert.DoesNotContain(r.lignes, l => l.section == 50);
        Assert.Contains(r.constats, k => k.Regle == "VX-SEC-006" && k.ACalculer && k.Repere == pompe.repere);   // à calculer, pas « schéma incomplet »
        Assert.DoesNotContain(r.constats, k => k.Regle == "VX-SCH-001" && k.Message.Contains("calibre"));
    }

    [Fact]
    public void A2_A3_BorneDediee()
    {
        var r = C("Tableau mono 12 kVA, VE 7,4 kW garage, plaque de cuisson cuisine, lave-linge cellier, PAC 3 kW plaque extérieur");
        var borne = L(r, "ve");                                            // « VE » reconnu
        var g = G(r, borne);
        Assert.Single(g.lignes);
        Assert.Equal("A", g.type);
        Assert.Equal((40.0, 10.0), (borne.calibre, borne.section));        // 32 A : 10 mm² / 40 A
        Assert.DoesNotContain(r.constats, k => k.Regle == "VX-IRVE-001");
        // « PAC 3 kW plaque » : la PAC avec sa puissance de plaque signalétique, pas une plaque de cuisson
        Assert.Single(r.lignes, l => l.type.id == "pac" && l.aCalculer == null && l.circuit.plaque);
        Assert.Single(r.lignes, l => l.type.id == "plaque");
    }

    [Fact]
    public void A4_DeuxDifferentielsEtTypeA()
    {
        var r = C("éclairage séjour, éclairage chambres, prises séjour, prises chambres, lave-linge cellier");
        Assert.True(r.groupes.Count >= 2);
        Assert.Equal("A", G(r, L(r, "lavelinge")).type);
        Assert.Equal(2, r.lignes.Where(l => l.type.id == "eclairage").Select(l => G(r, l)).Distinct().Count());   // VX-DDR-005
        Assert.Equal(2, r.lignes.Where(l => l.type.id == "prises").Select(l => G(r, l)).Distinct().Count());
        Assert.DoesNotContain(r.constats, k => k.Regle is "VX-DDR-001" or "VX-DDR-002" or "VX-DDR-005");
    }

    [Fact]
    public void DeuxDifferentielsMemeAvecUnSeulCircuit()
    {
        foreach (var texte in new[] { "Tableau mono 9 kVA, éclairage séjour", "Tableau mono 12 kVA, borne 7,4 kW garage", "Tableau mono 9 kVA, PAC 4 kW plaque inverter extérieur" })
        {
            var r = C(texte);
            Assert.Equal(2, r.groupes.Count);
            Assert.DoesNotContain(r.constats, k => k.Regle == "VX-DDR-001");
        }
    }

    [Fact]
    public void HuitCircuitsParDifferentiel()
    {
        var t = new ElecTableau { abonnement = 12 };
        for (int k = 0; k < 18; k++) t.circuits.Add(new ElecCircuit { type = "eclairage", label = $"Éclairage {k + 1}", pieces = "Séjour" });
        var r = Elec.compute(t);
        Assert.All(r.groupes, g => Assert.True(g.lignes.Count <= 8));
        Assert.Equal(3, r.groupes.Count);
        Assert.Equal(Enumerable.Range(1, 18).Select(k => "Q" + k), r.lignes.Select(l => l.repere));
    }

    [Fact]
    public void B1_CalibresDuTriphase()
    {
        var r = C("Tableau tri 36 kVA, borne 11 kW tri garage, plaque tri cuisine, chauffe-eau 3 kW tri cellier");
        Assert.Equal((20.0, 2.5, "5G2,5"), (L(r, "ve").calibre, L(r, "ve").section, L(r, "ve").cable));   // 15,9 A : 2,5 mm² / 20 A
        Assert.Equal((20.0, 2.5), (L(r, "plaque").calibre, L(r, "plaque").section));                      // plaque tri : 2,5 / 20
    }

    [Fact]
    public void B2_B3_NegationsEtBallonTampon()
    {
        var (t, c) = Elec.generer("chaudière 150 W, ballon tampon 500 L, pas de climatisation, sans VMC");
        Assert.Equal(new[] { "chaudiere" }, t.circuits.Select(x => x.type));
        Assert.Contains(c.questions, q => q.Contains("tampon"));
    }

    [Fact]
    public void B4_AbonnementMonophaseTropFort() => Assert.Contains(C("Tableau mono 36 kVA, éclairage séjour").constats, k => k.Regle == "VX-ABT-001" && k.Gravite == Gravite.Erreur);

    [Fact]
    public void B5_DifferentielAssezGros()
    {
        var r = C("Tableau tri 36 kVA, plaque cuisine, four cuisine, lave-linge cellier, lave-vaisselle cuisine, chauffe-eau 3 kW cellier, sèche-linge cellier");
        Assert.DoesNotContain(r.constats, k => k.Regle == "VX-DDR-003");
    }

    [Fact]
    public void RepartitLesPhasesEnTriphase()
    {
        var (t, _) = Elec.generer("Tableau tri 18 kVA, pompe 3 kW tri, chauffe-eau 3 kW, four 3 kW, lave-linge 2,5 kW");
        var r = Elec.compute(t);
        Assert.Equal(30, r.branchement);
        var pompe = r.lignes.Single(l => l.circuit.tri);
        Assert.Equal(("D", "5G1,5", "L1-L2-L3"), (pompe.courbe, pompe.cable, pompe.phase));
        Assert.Equal(3000 / (Math.Sqrt(3) * 400 * 0.8), pompe.ib, 9);
        Assert.Equal(new[] { "L1", "L2", "L3" }, r.lignes.Where(l => !l.circuit.tri).Select(l => l.phase).Order());
        Assert.True(r.groupes.All(g => g.tetra));
    }

    [Fact]
    public void Parafoudre()
    {
        var t = new ElecTableau { abonnement = 9, ligneAerienne = true, nk = 30, aq2 = true, circuits = [new ElecCircuit { type = "eclairage", pieces = "Séjour" }] };
        var r = Elec.compute(t);
        Assert.Equal("2", r.parafoudre);
        Assert.DoesNotContain(r.constats, k => k.Regle == "VX-SPD-001");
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
        Assert.NotNull(calc["results"]!["constats"]);
        Assert.Null(calc["note"]!["error"]);
    }

    [Fact]
    public void PasDeNormeDansLesTitres()
    {
        var note = Elec.note(Elec.generer(Exemple).tableau);
        Assert.DoesNotContain(note.tables, x => x.title.Contains("NF C"));
        Assert.DoesNotContain(note.keyResults, x => x.label.Contains("NF C"));
        Assert.NotEmpty(Elec.references);
    }
}

public class TableauApiTests
{
    static JsonObject Appel(string json) => (JsonObject)JsonNode.Parse(Api.call(json))!;

    [Fact]
    public void AjouterPuisCalculerUnTableau()
    {
        var t = Appel("""{"op":"tableau.ajouter","tableau":{"name":"Essai"},"famille":"interDiff"}""");
        t = Appel($$"""{"op":"tableau.ajouter","tableau":{{t.ToJsonString()}},"famille":"disjoncteur"}""");
        var r = Appel($$"""{"op":"tableau.compute","tableau":{{t.ToJsonString()}}}""");
        Assert.Equal(2, ((JsonArray)r["tableau"]!["appareils"]!).Count);
        Assert.NotEmpty((JsonArray)r["colonnes"]!);
        Assert.NotEmpty((JsonArray)r["etiquettes"]!);
        Assert.NotNull(r["constats"]);
    }

    [Fact]
    public void LireDesMarquages()
    {
        var r = Appel("""{"op":"tableau.marquages","rangees":[["40A 30mA Type A"],["C16","C20"]]}""");
        Assert.True(((JsonArray)r["tableau"]!["appareils"]!).Count >= 2);
    }
}
