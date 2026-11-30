// Folios puissance et commande : chaque contacteur a sa bobine, les renvois se répondent, l'aquastat coupe la commande de son circulateur.
using Virex.Core;
using Virex.Core.Electrique;
using Xunit;
using static Virex.Core.PidGen;

public class DeveloppeTests
{
    static PlanElec Chaufferie()
    {
        var (s, _) = SchemaGenerator.generer("Chaudière gaz 24 kW, 2 circuits radiateurs, 1 circuit plancher chauffant, ballon ECS");
        var inst = Cablage.depuisSchema(s);
        return Plan.developpe(inst.name, Cablage.compute(inst), "30/11/2026");
    }
    static IEnumerable<(Folio f, Objet o)> Tous(PlanElec p) => p.folios.SelectMany(f => f.objets.Select(o => (f, o)));

    [Fact]
    public void ChaqueContacteurASaBobineEtSesRenvois()
    {
        var p = Chaufferie();
        var contacts = Tous(p).Where(x => x.o.symbole is Symbole.KM3 or Symbole.KM2).ToList();
        Assert.NotEmpty(contacts);
        foreach (var (f, km) in contacts)
        {
            var bob = Tous(p).Single(x => x.o.symbole == Symbole.Bobine && x.o.attributs["REPERE"] == km.attributs["REPERE"]);
            Assert.Equal($"/{bob.f.numero}.{Plan.colonne(bob.o.x)}", km.attributs["RENVOI"]);    // le contact renvoie à sa bobine
            Assert.Contains($"/{f.numero}.{Plan.colonne(km.x)}", bob.o.attributs["RENVOI"]);     // la bobine renvoie à ses contacts
            Assert.Equal("A1", bob.o.attributs["B1"]);
        }
        Assert.Contains(p.folios, f => f.textes.Any(t => t.t == "PUISSANCE"));
        Assert.Contains(p.folios, f => f.textes.Any(t => t.t == "COMMANDE"));
    }

    [Fact]
    public void AquastatEnSerieDansLaCommandeDeSonCirculateur()
    {
        var p = Chaufferie();
        var aq = Tous(p).Single(x => x.o.symbole == Symbole.ContactNF && x.o.attributs["REPERE"].StartsWith("-AQ"));
        var bobine = Tous(p).Single(x => x.o.symbole == Symbole.Bobine && Math.Abs(x.o.x - aq.o.x) < 0.1 && x.f == aq.f);
        Assert.Contains("PC", bobine.o.attributs["TEXTE"]);   // la bobine du circulateur du plancher, dans la même colonne
    }

    [Fact]
    public void ChaufferieACalculerEtNonCouverte()
    {
        var p = Chaufferie();
        Assert.All(Tous(p).Where(x => x.o.symbole is Symbole.Disj2 or Symbole.Disj3), x => Assert.Equal("à calculer", x.o.attributs["CALIBRE"]));
        Assert.Contains(Tous(p), x => x.o.symbole == Symbole.Moteur1);       // circulateurs monophasés : moteur 1~ avec son PE
        Assert.Contains(p.alertes, a => a.Contains("non couverts"));
        Assert.Equal(2, Tous(p).Count(x => x.o.symbole == Symbole.Bobine && x.o.attributs["TEXTE"] is "ouverture" or "fermeture"));   // vanne 3 voies : ouverture et fermeture
    }

    [Fact]
    public void LogementChauffeEauHeuresCreusesEtMoteurAvecAutoMaintien()
    {
        var (t, _) = Elec.generer("Tableau mono 9 kVA, éclairage séjour, prises séjour, chauffe-eau 3 kW cellier, pompe 750 W garage");
        var p = Plan.developpe(t, Elec.compute(t), "30/11/2026");
        Assert.Contains(Tous(p), x => x.o.attributs.GetValueOrDefault("REPERE") == "-P1" && x.o.attributs["B1"] == "C1");   // contact heures creuses
        Assert.Contains(Tous(p), x => x.o.attributs.GetValueOrDefault("TEXTE") == "marche" && x.o.attributs["B1"] == "13");
        Assert.Contains(Tous(p), x => x.o.symbole == Symbole.ContactNO && x.o.attributs.GetValueOrDefault("TEXTE") == "13-14");   // auto-maintien
        Assert.Contains(Tous(p), x => x.o.symbole == Symbole.Disj2 && x.o.attributs["CALIBRE"] == "20 A");   // chauffe-eau : ligne 10-1F
        Assert.Contains(Tous(p), x => x.o.symbole is Symbole.Bornes3 or Symbole.Bornes4);
        Assert.Empty(p.alertes);
    }

    [Fact]
    public void SansDepartCommandeLePlanLeDit()
    {
        var (t, _) = Elec.generer("Tableau mono 9 kVA, éclairage séjour, prises séjour");
        var p = Plan.developpe(t, Elec.compute(t));
        Assert.Empty(p.folios);
        Assert.Contains(p.alertes, a => a.StartsWith("Aucun départ commandé"));
    }
}
