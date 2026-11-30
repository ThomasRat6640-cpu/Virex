// Règles électriques : chaque règle a sa source, sa gravité tirée de sa certitude, et deux pièges au moins :
// un cas valide où elle ne dit rien, un cas faux où elle se déclenche.
using System.Reflection;
using Virex.Core.Electrique;
using Xunit;

public class ElecReglesTests
{
    /// Un T3 conforme : 9 kVA monophasé, AGCP 45 A 500 mA S, 2 différentiels, circuits du tableau 10-1F, pièces dites.
    public static Installation Base() => new()
    {
        neuf = true, abonnement = 9,
        agcp = new Agcp { calibre = 45, sensibilite = 500, type = "S", sectionAlim = 10, longueurAlim = 10 },
        ligneAerienne = false, paratonnerre = false, securitePersonnes = false,
        modules = 20, modulesCoffret = 26,
        ddrs = [new Ddr { repere = "ID1", calibre = 40, sensibilite = 30, type = "AC" }, new Ddr { repere = "ID2", calibre = 63, sensibilite = 30, type = "A" }],
        circuits =
        [
            new Circuit { repere = "Q1", usage = "eclairage", application = "Éclairage", pieces = "Séjour, entrée", calibre = 16, section = 1.5, ddr = "ID1" },
            new Circuit { repere = "Q2", usage = "eclairage", application = "Éclairage", pieces = "Chambres", calibre = 16, section = 1.5, ddr = "ID2" },
            new Circuit { repere = "Q3", usage = "prises", application = "Prises", pieces = "Séjour", calibre = 20, section = 2.5, prises = 8, ddr = "ID1" },
            new Circuit { repere = "Q4", usage = "prises", application = "Prises", pieces = "Chambres", calibre = 16, section = 1.5, prises = 6, ddr = "ID2" },
            new Circuit { repere = "Q5", usage = "plaque", application = "Plaque de cuisson", pieces = "Cuisine", puissance = 7200, calibre = 32, section = 6, ddr = "ID2" },
            new Circuit { repere = "Q6", usage = "lavelinge", application = "Lave-linge", pieces = "Cellier", puissance = 2500, calibre = 20, section = 2.5, ddr = "ID2" },
            new Circuit { repere = "Q7", usage = "chauffeeau", application = "Chauffe-eau", pieces = "Cellier", puissance = 3000, calibre = 20, section = 2.5, ddr = "ID1" },
        ],
    };

    static List<Constat> V(Installation x) => Verificateur.verifier(x);
    static Circuit Q(Installation x, string rep) => x.circuits.First(c => c.repere == rep);
    static Ddr D(Installation x, string rep) => x.ddrs.First(d => d.repere == rep);

    /// Le cas valide ne déclenche pas la règle ; le cas faux la déclenche avec la gravité attendue.
    static void Piege(string regle, Action<Installation>? valide, Action<Installation> faux, Gravite? gravite = null)
    {
        var a = Base(); valide?.Invoke(a);
        Assert.DoesNotContain(V(a), c => c.Regle == regle);
        var b = Base(); faux(b);
        var c = V(b).Where(k => k.Regle == regle).ToList();
        Assert.True(c.Count > 0, $"{regle} ne se déclenche pas");
        Assert.All(c, k => Assert.Equal(gravite ?? Regles.get(regle).Gravite, k.Gravite));
    }

    static Circuit Borne(string ddr = "ID3", double cal = 40, double s = 10, bool tri = false) =>
        new() { repere = "Q8", usage = "irve", application = "Borne de recharge", pieces = "Garage", puissance = 7400, calibre = cal, section = s, tri = tri, mode = "3", rdcdd = true, ddr = ddr };
    static Ddr IdBorne(string type = "A") => new() { repere = "ID3", calibre = 40, sensibilite = 30, type = type };

    [Fact] public void LeLogementConformeNeDitRien() => Assert.DoesNotContain(V(Base()), c => c.Gravite != Gravite.ControleImpossible);

    [Fact] public void DomaineNonCouvert() => Piege("VX-DOM-001", null, x => x.local = Local.Chaufferie);

    [Fact]
    public void PuissanceACalculer()
    {
        Piege("VX-PUI-001", x => x.circuits.Add(new() { repere = "Q8", usage = "pac", application = "PAC", pieces = "Extérieur", puissance = 3000, plaque = true, variateur = false, calibre = 16, section = 1.5, ddr = "ID2" }),
              x => x.circuits.Add(new() { repere = "Q8", usage = "pac", application = "PAC", pieces = "Extérieur", puissance = 3000, calibre = 16, section = 1.5, ddr = "ID2" }));
        Circuit Pompe(double? p) => new() { repere = "Q8", usage = "moteur", application = "Pompe", pieces = "Garage", puissance = p, calibre = 10, section = 1.5, ddr = "ID1" };
        Piege("VX-PUI-001", x => { Q(x, "Q7").puissance = null; x.circuits.Add(Pompe(800)); }, x => x.circuits.Add(Pompe(null)));   // chauffe-eau : ligne fixe du 10-1F, puissance non exigée
        var x = Base(); x.circuits.Add(Pompe(null));
        Assert.True(V(x).Single(c => c.Regle == "VX-PUI-001").ACalculer);
    }

    [Fact]
    public void SectionParCalibre()
    {
        Piege("VX-SEC-001", x => { Q(x, "Q4").calibre = 16; Q(x, "Q4").section = 2.5; }, x => Q(x, "Q3").section = 1.5);   // prises 16 A en 2,5 : valide ; 20 A en 1,5 : faux
        Piege("VX-SEC-001", null, x => Q(x, "Q1").calibre = 20);                                                           // éclairage 20 A
        Piege("VX-SEC-001", x => { x.ddrs.Add(IdBorne()); x.circuits.Add(Borne()); }, x => { x.ddrs.Add(IdBorne()); x.circuits.Add(Borne(s: 6)); });   // borne 32 A en 6 mm²
    }

    [Fact]
    public void Plaque()
    {
        Piege("VX-SEC-002", x => { Q(x, "Q5").tri = true; Q(x, "Q5").section = 6; Q(x, "Q5").calibre = 20; }, x => { Q(x, "Q5").section = 2.5; Q(x, "Q5").calibre = 20; });
        Piege("VX-SEC-002", x => { Q(x, "Q5").tri = true; Q(x, "Q5").section = 2.5; Q(x, "Q5").calibre = 20; }, x => { Q(x, "Q5").tri = true; Q(x, "Q5").calibre = 32; });
    }

    [Fact] public void AlimentationTableau() => Piege("VX-SEC-003", x => x.agcp.sectionAlim = 10, x => { x.abonnement = 12; x.agcp.calibre = 60; x.agcp.sectionAlim = 10; });

    [Fact] public void PrisesParCircuit() => Piege("VX-SEC-004", x => Q(x, "Q3").prises = 12, x => Q(x, "Q4").prises = 9);

    [Fact]
    public void Chauffage()
    {
        Circuit Conv(double p, double s, double i) => new() { repere = "Q8", usage = "convecteur", application = "Convecteurs", pieces = "Chambres", puissance = p, calibre = i, section = s, ddr = "ID1" };
        Piege("VX-SEC-005", x => x.circuits.Add(Conv(4500, 2.5, 20)), x => x.circuits.Add(Conv(4500, 1.5, 16)));
        Piege("VX-SEC-005", x => x.circuits.Add(new() { repere = "Q8", usage = "plancher", application = "Plancher", pieces = "Séjour", puissance = 5400, calibre = 40, section = 6, ddr = "ID1" }),
              x => x.circuits.Add(new() { repere = "Q8", usage = "plancher", application = "Plancher", pieces = "Séjour", puissance = 5400, calibre = 40, section = 4, ddr = "ID1" }));
    }

    [Fact]
    public void HorsTableau()
    {
        Piege("VX-SEC-006", x => x.circuits.Add(new() { repere = "Q8", usage = "moteur", application = "Pompe", pieces = "Garage", puissance = 1500, calibre = 32, section = 6, ddr = "ID1" }),
              x => x.circuits.Add(new() { repere = "Q8", usage = "moteur", application = "Pompe", pieces = "Garage", puissance = 30000, calibre = 63, section = 16, ddr = "ID1" }) );
        var y = Base(); y.circuits.Add(new() { repere = "Q8", usage = "moteur", application = "Pompe", pieces = "Garage", puissance = 15000, calibre = 50, section = 10, ddr = "ID1" });
        Assert.True(V(y).Single(c => c.Regle == "VX-SEC-006").ACalculer);
    }

    [Fact] public void ChuteAlimentation() => Piege("VX-CDT-001", x => x.agcp.longueurAlim = 22, x => x.agcp.longueurAlim = 23);

    [Fact]
    public void IzMethodeA1()
    {
        Circuit Tri(double s, double k) => new() { repere = "Q8", usage = "moteur", application = "Pompe", pieces = "Garage", puissance = 11000, tri = true, calibre = 16, section = s, pose = "A1", k = k, ddr = "ID1" };
        Piege("VX-IZ-001", x => x.circuits.Add(Tri(2.5, 1)), x => x.circuits.Add(Tri(2.5, 0.7)));   // 11 kW, 16 A : 2,5 mm² seul ; avec 0,70 il faut 4 mm²
        Piege("VX-IZ-001", x => x.circuits.Add(Tri(4, 0.7)), x => x.circuits.Add(Tri(1.5, 1)));
    }

    [Fact]
    public void IzAutreMethode() => Piege("VX-IZ-002", x => { Q(x, "Q7").pose = "A1"; Q(x, "Q7").tri = true; }, x => Q(x, "Q7").pose = "B1");

    [Fact]
    public void NombreDeDifferentiels()
    {
        Piege("VX-DDR-001", null, x => { x.ddrs.RemoveAt(0); foreach (var c in x.circuits) c.ddr = "ID2"; });
        Piege("VX-DDR-001", x => { for (int k = 0; k < 2; k++) x.circuits.Add(new() { repere = "QV" + k, usage = "volets", application = "Volets", pieces = "Séjour", calibre = 16, section = 1.5, ddr = "ID2" }); },   // 6 et 3 : valide
              x => { for (int k = 0; k < 5; k++) x.circuits.Add(new() { repere = "QV" + k, usage = "volets", application = "Volets", pieces = "Séjour", calibre = 16, section = 1.5, ddr = "ID2" }); });  // 9 sous ID2
    }

    [Fact]
    public void TypeA()
    {
        Piege("VX-DDR-002", null, x => Q(x, "Q5").ddr = "ID1");   // plaque sous l'ID de type AC
        Piege("VX-DDR-002", x => D(x, "ID1").type = "A", x => Q(x, "Q6").ddr = "ID1");
    }

    [Fact] public void CalibreDifferentiel() => Piege("VX-DDR-003",
        x => { x.abonnement = 12; x.agcp.calibre = 60; x.agcp.sectionAlim = 16; D(x, "ID1").calibre = 40; },   // somme pondérée 38 A ≤ 40 : valide par l'aval
        x => D(x, "ID2").calibre = 40);                                                                         // 42 A en aval, AGCP 45 A

    [Fact] public void Trente_mA() => Piege("VX-DDR-004", x => x.circuits.Add(new() { repere = "QP", usage = "autre", application = "Parafoudre", parafoudre = true, ddr = "" }),
        x => D(x, "ID1").sensibilite = 300);

    [Fact] public void Repartition() => Piege("VX-DDR-005", null, x => Q(x, "Q4").ddr = "ID1");

    [Fact]
    public void TypeFouB()
    {
        Circuit Pac(bool tri) => new() { repere = "Q8", usage = "pac", application = "PAC", pieces = "Extérieur", puissance = 3000, plaque = true, variateur = true, tri = tri, calibre = 16, section = 1.5, ddr = "ID3" };
        Piege("VX-DDR-006", x => { x.ddrs.Add(IdBorne("F")); x.circuits.Add(Pac(false)); }, x => { x.ddrs.Add(IdBorne("A")); x.circuits.Add(Pac(false)); });
        Piege("VX-DDR-006", x => { x.tri = true; x.ddrs.Add(IdBorne("B")); x.circuits.Add(Pac(true)); }, x => { x.ddrs.Add(IdBorne("F")); x.circuits.Add(Pac(true)); });
    }

    [Fact]
    public void BorneDediee()
    {
        Piege("VX-IRVE-001", x => { x.ddrs.Add(IdBorne()); x.circuits.Add(Borne()); }, x => x.circuits.Add(Borne("ID2")));   // borne sous ID2 avec 3 autres circuits
        Piege("VX-IRVE-001", null, x => { x.ddrs.Add(IdBorne("AC")); x.circuits.Add(Borne()); });
    }

    [Fact]
    public void BorneMode3()
    {
        Piege("VX-IRVE-002", x => { x.ddrs.Add(IdBorne("B")); var b = Borne(); b.rdcdd = false; x.circuits.Add(b); },
              x => { x.ddrs.Add(IdBorne("A")); var b = Borne(); b.rdcdd = false; x.circuits.Add(b); });
    }

    [Fact] public void BorneTriphasee() => Piege("VX-IRVE-003", x => { x.ddrs.Add(IdBorne("B")); x.circuits.Add(Borne(cal: 20, s: 2.5, tri: true)); },
        x => { x.ddrs.Add(IdBorne("B")); x.circuits.Add(Borne(cal: 20, s: 1.5, tri: true)); });

    [Fact]
    public void Abonnement()
    {
        Piege("VX-ABT-001", x => { x.neuf = false; x.abonnement = 18; x.agcp.calibre = 90; x.agcp.sectionAlim = 25; }, x => { x.abonnement = 18; x.agcp.calibre = 90; x.agcp.sectionAlim = 25; });
        Piege("VX-ABT-001", x => { x.tri = true; x.abonnement = 36; x.agcp.calibre = 60; x.agcp.sectionAlim = 16; }, x => { x.tri = true; x.abonnement = 48; }, Gravite.ControleImpossible);
    }

    [Fact] public void ReglageAgcp() => Piege("VX-ABT-002", x => { x.tri = true; x.abonnement = 18; x.agcp.calibre = 30; }, x => x.agcp.calibre = 60);

    [Fact] public void AgcpTypeS() => Piege("VX-AGCP-001", x => { x.neuf = false; x.agcp.type = "G"; }, x => x.agcp.type = "G");

    [Fact]
    public void Parafoudre()
    {
        Piege("VX-SPD-001", x => { x.ligneAerienne = false; }, x => { x.ligneAerienne = true; x.nk = 30; x.aq2 = true; });
        Piege("VX-SPD-001", x => { x.paratonnerre = true; x.parafoudre = "1"; }, x => { x.paratonnerre = true; x.parafoudre = "2"; });
        var y = Base(); y.ligneAerienne = null;   // donnée absente : jamais une erreur
        Assert.Equal(Gravite.ControleImpossible, V(y).Single(c => c.Regle == "VX-SPD-001").Gravite);
    }

    [Fact] public void ContenuDuSchema() => Piege("VX-SCH-001", x => Q(x, "Q3").pieces = "Séjour", x => Q(x, "Q3").pieces = "");

    [Fact] public void Reserve() => Piege("VX-RES-001", x => x.modulesCoffret = 24, x => x.modulesCoffret = 23);

    // MARK: La base elle-même

    [Fact]
    public void ChaqueRegleASaSourceSonTestEtSaGravite()
    {
        Assert.Equal(Regles.toutes.Count, Regles.toutes.Select(r => r.Id).Distinct().Count());
        foreach (var r in Regles.toutes)
        {
            Assert.StartsWith("VX-", r.Id);
            Assert.False(string.IsNullOrWhiteSpace(r.Enonce), r.Id);
            Assert.True(r.Source.Contains("NF C") || r.Source.Contains("Enedis") || r.Source.Contains("décision Thomas"), $"{r.Id} : source ({r.Source})");
            Assert.Equal(r.Certitude switch { Certitude.Confirme => Gravite.Erreur, Certitude.Probable => Gravite.Avertissement, _ => Gravite.ControleImpossible }, r.Gravite);
            var (classe, methode) = (r.Test.Split('.')[0], r.Test.Split('.')[1]);
            var type = typeof(ElecReglesTests).Assembly.GetTypes().FirstOrDefault(t => t.Name == classe);
            Assert.True(type?.GetMethod(methode, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static) != null, $"{r.Id} : test {r.Test} introuvable");
        }
    }

    [Fact]
    public void UneDonneeAbsenteNeDonneJamaisUneErreur()
    {
        var x = new Installation { circuits = [new Circuit { repere = "Q1", usage = "eclairage", calibre = 16, section = 1.5, ddr = "ID1" }], ddrs = [new Ddr { repere = "ID1" }, new Ddr { repere = "ID2", sensibilite = 30 }] };
        Assert.DoesNotContain(V(x), c => c.Gravite == Gravite.Erreur && c.Regle is "VX-DDR-004" or "VX-SPD-001" or "VX-AGCP-001" or "VX-RES-001");
    }
}
