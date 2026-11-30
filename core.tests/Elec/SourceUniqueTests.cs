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
        Assert.Contains(r.constats, c => c.Regle == "VX-DDR-001");                       // un seul différentiel : 2 au moins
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
