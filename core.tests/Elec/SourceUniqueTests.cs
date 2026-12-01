// Une seule source de vérité : l'unifilaire, le tableau réalisé, le câblage et le calculateur « Tableau électrique »
// passent tous par les mêmes règles (core/Elec/Regles.cs, Normes.cs).
using Virex.Core;
using Virex.Core.Electrique;
using Xunit;

public class SourceUniqueTests
{
    [Fact]
    public void LUnifilairePasseParLeVerificateur()
    {
        var (t, _) = Elec.generer("Tableau mono 9 kVA, éclairage, 4 prises");
        var r = Elec.compute(t);
        Assert.Contains(r.constats, c => c.Regle == "VX-SCH-001" && c.Message.Contains("pièces"));   // pièces non dites
        Assert.Contains(Elec.note(t).tables, x => x.title == "Vérification des règles");
        Assert.NotNull(Elec.resultsJson(r)["constats"]);
    }

    [Fact]
    public void LeTableauRealisePasseParLeVerificateur()
    {
        // Audit A5 : un différentiel 300 mA ne remplace pas le 30 mA
        var t = new TableauReel();
        var id = Tableau.ajouter(t, "interDiff"); id.sensibilite = 300; id.typeDiff = "AC"; id.calibre = 40;
        Tableau.ajouter(t, "disjoncteur").circuit = "Prises séjour";
        var r = Tableau.compute(t);
        Assert.Contains(r.constats, c => c.Regle == "VX-DDR-004" && c.Gravite == Gravite.Erreur);
        Assert.Contains(r.alertes, a => a.Contains("VX-DDR-004"));
    }

    [Fact]
    public void UsageAuMotEntier()
    {
        // Audit B6 : « espace repas » ne contient pas « pac »
        Assert.Equal("prises", Normes.usageDuTexte("Prises espace repas"));
        Assert.Equal("pac", Normes.usageDuTexte("PAC extérieure"));
        Assert.Equal("lavelinge", Normes.usageDuTexte("Lave-linge"));
        Assert.Equal("irve", Normes.usageDuTexte("Borne garage"));
    }

    [Fact]
    public void LaChaufferieEstSignaleeNonCouverte()
    {
        var inst = new CablageInstallation { appareils = [new CablageAppareil { type = "pompe", repere = "P1" }] };
        Assert.Contains(Cablage.note(inst).notes, n => n.Contains("VX-DOM-001") && n.Contains("non couvert"));
    }

    [Fact]
    public void LeCalculateurNeCompteplusParSurface()
    {
        var c = Catalog.calculator("elec.tableau")!;
        Assert.DoesNotContain(c.fields, f => f.id == "surface");
        // 3 circuits sans type A : 2 différentiels quand même (VX-DDR-001), pas un seul
        var v = (System.Text.Json.Nodes.JsonObject)System.Text.Json.Nodes.JsonNode.Parse("""{"cEcl":{"n":1},"cPc":{"n":1},"cSpe":{"n":1},"cChauf":{"n":0},"cTypeA":{"n":0},"cTri":{"n":0}}""")!;
        var res = Api.compute(c, v)["result"]!;
        Assert.StartsWith("2 ", (string)res["keyResults"]![1]!["value"]!);
    }
}

public class AuditLot1Lot2Tests
{
    [Fact]
    public void A6_LaPhotoNInventeRien()
    {
        var (t, _) = Tableau.depuisLecture("""{"appareils":[{"rangee":1,"famille":"interDiff","calibre":0,"sensibilite":0},{"rangee":1,"famille":"disjoncteur","calibre":0,"courbe":""}]}""");
        Assert.Equal(0, t.appareils[0].sensibilite);
        Assert.Equal("", t.appareils[1].courbe);
        var (m, _) = Tableau.depuisMarquages(new[] { new[] { "40A type AC interrupteur" } });
        Assert.All(m.appareils, a => Assert.Equal(0, a.sensibilite));
        // La sensibilité non lue ne passe pas pour 30 mA
        Assert.Contains(Tableau.compute(t).constats, c => c.Regle is "VX-DDR-004" or "VX-SCH-001");
    }

    [Fact]
    public void A7_ChaufferieSansProtectionInventee()
    {
        var inst = new CablageInstallation { appareils = [new() { type = "groupeFroid", repere = "GF 150 kW" }, new() { type = "pac", repere = "PAC1" }] };
        Assert.All(Cablage.compute(inst).alimentations, a => Assert.Equal("à calculer", a.protection));
    }

    [Fact]
    public void B7_RangeeTropPleine()
    {
        var t = new TableauReel();
        for (int k = 0; k < 14; k++) Tableau.ajouter(t, "disjoncteur");
        Assert.Contains(Tableau.compute(t).alertes, a => a.StartsWith("Rangée 1 : 14 modules pour 13"));
    }

    [Fact]
    public void B8_BoucleDAmont()
    {
        var t = new TableauReel { appareils = [new() { famille = "interDiff", repere = "ID1", amont = "ID2" }, new() { famille = "interDiff", repere = "ID2", amont = "ID1" }] };
        Assert.Contains(Tableau.compute(t).alertes, a => a.Contains("boucle d'amont"));
    }

    [Fact]
    public void B9_LienChaufferieTableau()
    {
        var inst = new CablageInstallation { appareils = [new() { type = "pac" }, new() { type = "compresseur" }, new() { type = "groupeFroid" }] };
        string texte = Cablage.texteTableau(inst);
        Assert.DoesNotContain("kVA", texte);
        var (t, _) = Elec.generer(texte);
        Assert.Single(t.circuits, c => c.type == "pac");                       // le compresseur de la PAC n'est pas compté deux fois
        Assert.Equal(0, t.abonnement);
        Assert.All(Elec.compute(t).lignes.Where(l => l.type.id is "pac" or "moteur"), l => Assert.NotNull(l.aCalculer));
    }
}
