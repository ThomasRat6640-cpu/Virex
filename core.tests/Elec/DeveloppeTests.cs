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
        var contacts = Tous(p).Where(x => x.o.symbole == Symbole.ContactKM).ToList();
        Assert.NotEmpty(contacts);
        foreach (var (f, km) in contacts)
        {
            var bob = Tous(p).Single(x => x.o.symbole == Symbole.Bobine && x.o.attributs["REPERE"] == km.attributs["REPERE"]);
            int col = (int)Math.Round((bob.o.x - 52) / 26 + 0.5);
            Assert.EndsWith($"/{bob.f.numero}.{col}", km.attributs["RENVOI"]);                 // le contact renvoie à sa bobine
            int colKm = (int)Math.Round((km.x - 52) / 26 + 0.5);
            Assert.Contains($"/{f.numero}.{colKm}", bob.o.attributs["RENVOI"]);              // la bobine renvoie à ses contacts
        }
        Assert.Contains(p.folios, f => f.textes.Any(t => t.t == "PUISSANCE"));
        Assert.Contains(p.folios, f => f.textes.Any(t => t.t == "COMMANDE"));
    }

    [Fact]
    public void AquastatEnSerieDansLaCommandeDeSonCirculateur()
    {
        var p = Chaufferie();
        var aq = Tous(p).Single(x => x.o.symbole == Symbole.ContactNF && x.o.attributs["REPERE"].StartsWith("AQ"));
        var bobine = Tous(p).Single(x => x.o.symbole == Symbole.Bobine && Math.Abs(x.o.x - aq.o.x) < 0.1 && x.f == aq.f);
        Assert.Contains("PC", bobine.o.attributs["TEXTE"]);   // la bobine du circulateur du plancher, dans la même colonne
    }

    [Fact]
    public void ChaufferieACalculerEtNonCouverte()
    {
        var p = Chaufferie();
        Assert.All(Tous(p).Where(x => x.o.symbole == Symbole.Disjoncteur), x => Assert.Equal("à calculer", x.o.attributs["CALIBRE"]));
        Assert.Contains(p.alertes, a => a.Contains("non couverts"));
        Assert.Contains(Tous(p), x => x.o.symbole == Symbole.Bobine && x.o.attributs["TEXTE"].StartsWith("servomoteur"));   // vanne 3 voies : ouverture et fermeture
    }

    [Fact]
    public void LogementChauffeEauHeuresCreusesEtMoteurAvecAutoMaintien()
    {
        var (t, _) = Elec.generer("Tableau mono 9 kVA, éclairage séjour, prises séjour, chauffe-eau 3 kW cellier, pompe 750 W garage");
        var p = Plan.developpe(t, Elec.compute(t), "30/11/2026");
        Assert.Contains(Tous(p), x => x.o.attributs.GetValueOrDefault("REPERE") == "HC");
        Assert.Contains(Tous(p), x => x.o.attributs.GetValueOrDefault("REPERE") == "S1");
        Assert.Contains(Tous(p), x => x.o.symbole == Symbole.ContactNO && x.o.attributs.GetValueOrDefault("TEXTE", "").StartsWith("13-14"));
        Assert.Contains(Tous(p), x => x.o.symbole == Symbole.Disjoncteur && x.o.attributs["CALIBRE"] == "20 A");   // chauffe-eau : ligne 10-1F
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
