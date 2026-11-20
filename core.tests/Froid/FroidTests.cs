using Virex.Core;
using Virex.Core.Froid;
using Xunit;
using static Virex.Core.PidGen.SchemaGenerator;

/// Socle du froid : garde-fou (une demande de froid ne part jamais dans l'hydraulique), aucun fluide ni puissance par défaut,
/// règles sourcées, vérificateur à trois niveaux (un schéma correct et un faux par contrôle, dans la phase concernée).
public class FroidTests
{
    static string Fiche(string nom) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fiches-froid", nom + ".txt"));
    public static IEnumerable<object[]> Fiches => Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "fiches-froid"), "*.txt").Select(f => new object[] { Path.GetFileNameWithoutExtension(f) });

    /// Aucune des 15 fiches de froid n'est dessinée en hydraulique (sauf le froid indirect, qui est un réseau d'eau) ; aucune HMT inventée.
    [Theory]
    [MemberData(nameof(Fiches))]
    public void JamaisEnHydraulique(string nom)
    {
        var (s, c) = generer(Fiche(nom));
        var indirect = nom.Contains("indirect") || nom.Contains("glycol");
        if (indirect) { Assert.Equal(SchemaKind.hydraulique, s.kind); Assert.Contains(s.items, i => i.kind == SymbolKind.groupeFroid); return; }
        Assert.Equal(SchemaKind.frigorifique, s.kind);
        Assert.DoesNotContain(s.items, i => i.kind == SymbolKind.chaudiere || i.kind == SymbolKind.radiateur || i.kind == SymbolKind.pompe);
        var res = PidCalc.SchemaCalc.compute(s);
        Assert.All(res.pipes.Values, r => Assert.True(r.debit == 0 || s.fluide != "", "pas de débit sans fluide"));
        if (s.items.Count == 0) Assert.Contains(c.questions, q => q.StartsWith("Montage de froid non reconnu"));
    }

    [Fact]
    public void PlusDeR32ParDefaut()
    {
        var (s, c) = generer("Chambre froide positive, détendeur thermostatique");
        Assert.Equal("", s.fluide);
        Assert.Contains(c.lignes, l => l.Contains("Fluide à préciser"));
        Assert.Contains(VerificateurFroid.verifier(s), x => x.Regle == "FR-FLUIDE-DIT" && x.Niveau == Niveau.ControleImpossible && x.DonneeManquante == "fluide");
        // pas de puissance inventée : ni débit
        Assert.All(PidCalc.SchemaCalc.compute(s).pipes.Values, r => Assert.Equal(0, r.debit));
        Assert.Contains(c.hypotheses, h => h.Contains("Puissance frigorifique non donnée"));
    }

    [Fact]
    public void FluideReconnuEtClasse()
    {
        var (s, c) = generer("Chambre positive 5 kW au R454C, détente directe");
        Assert.Equal("r454c", s.fluide);
        Assert.Contains(c.lignes, l => l.Contains("R454C") && l.Contains("A2L"));
        Assert.Equal("A3", Fluides.get("r290")!.Classe);
        Assert.Equal("B2L", Fluides.get("r717")!.Classe);
        Assert.Equal("r717", Fluides.dansTexte("installation a l ammoniac")!.Id);
        Assert.Null(Fluides.dansTexte("chambre froide positive"));
    }

    [Fact]
    public void ReperesEvaporateurEtElectrovanne()
    {
        Assert.Equal("EVAP", SymbolKind.evaporateur.prefixe);
        Assert.Equal("EV", SymbolKind.electrovanne.prefixe);
        var (s, _) = generer("Chambre froide positive 4 kW au R449A, détendeur thermostatique");
        Assert.Equal(s.items.Count(i => i.label.Trim() != "" && i.kind != SymbolKind.noeud), s.items.Where(i => i.label.Trim() != "" && i.kind != SymbolKind.noeud).Select(i => i.label).Distinct().Count());
    }

    [Fact]
    public void FicheDeFroidNonReconnueNePartPasEnHydraulique()
    {
        var f = PidCompose.lire(System.Text.Json.Nodes.JsonNode.Parse("""{"generateurs":[{"type":"groupe de condensation"}],"circuits":[{"nom":"Chambre positive","emetteur":"evaporateur"}],"fluide":"R449A"}""")!.AsObject());
        var (s, c) = PidCompose.composer(f);
        Assert.Equal(SchemaKind.frigorifique, s.kind);
        Assert.Empty(s.items);
        Assert.Contains(c.questions, q => q.StartsWith("Montage de froid non reconnu"));
    }

    [Fact]
    public void ReglesSourcees()
    {
        foreach (var r in ReglesFroid.toutes)
        {
            Assert.False(string.IsNullOrWhiteSpace(r.Source), r.Id);
            Assert.StartsWith("FroidTests.", r.Test);
            Assert.True(typeof(FroidTests).GetMethod(r.Test["FroidTests.".Length..]) != null, $"{r.Id} : test {r.Test} absent");
            Assert.NotEmpty(r.Etats);
        }
    }

    static Schema Dx(string fluide, string texte = "Chambre froide positive 4 kW, détendeur thermostatique") { var (s, _) = generer(texte); s.fluide = fluide; return s; }

    [Fact]
    public void FluideDit()
    {
        Assert.DoesNotContain(VerificateurFroid.verifier(Dx("r449a")), x => x.Regle == "FR-FLUIDE-DIT");
        Assert.Contains(VerificateurFroid.verifier(Dx("")), x => x.Regle == "FR-FLUIDE-DIT");
    }

    [Fact]
    public void Nh3Cuivre()
    {
        var s = Dx("r717");
        Assert.Contains(VerificateurFroid.verifier(s), x => x.Regle == "FR-NH3-CUIVRE" && x.Niveau == Niveau.ErreurCertaine);
        foreach (var p in s.pipes) p.materiau = "acier";
        Assert.DoesNotContain(VerificateurFroid.verifier(s), x => x.Regle == "FR-NH3-CUIVRE");
    }

    [Fact]
    public void ChargeA2L()
    {
        var s = Dx("r454c");
        Assert.Contains(VerificateurFroid.verifier(s, new FicheFroid { fluide = "r454c" }), x => x.Regle == "FR-A2L-CHARGE" && x.Niveau == Niveau.ControleImpossible && x.DonneeManquante!.Contains("charge"));
        Assert.Contains(VerificateurFroid.verifier(s, new FicheFroid { fluide = "r454c", chargeKg = 4.5, volumeLocalM3 = 30 }), x => x.Regle == "FR-A2L-CHARGE" && x.Niveau == Niveau.Avertissement);
        Assert.DoesNotContain(VerificateurFroid.verifier(s, new FicheFroid { fluide = "r454c", chargeKg = 1, volumeLocalM3 = 30 }), x => x.Regle == "FR-A2L-CHARGE");
        Assert.DoesNotContain(VerificateurFroid.verifier(Dx("r449a"), new FicheFroid { fluide = "r449a" }), x => x.Regle == "FR-A2L-CHARGE");   // A1 : sans objet
    }

    [Fact]
    public void PumpDown()
    {
        var s = Dx("r449a");
        var f = new FicheFroid { fluide = "r449a", pumpDown = true };
        // Le circuit de base a l'électrovanne et le pressostat BP, mais le pressostat ne commande rien : erreur certaine en pump-down
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-PUMPDOWN" && x.Niveau == Niveau.ErreurCertaine && x.Phase == Phase.PumpDown);
        var bp = s.items.First(i => i.kind == SymbolKind.pressostat && i.label == "BP"); var cp = s.items.First(i => i.kind == SymbolKind.compresseur);
        s.pipes.Add(new SchemaPipe(bp.id, 1, cp.id, 2, "S1", PipeRole.signal));
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-PUMPDOWN");
        s.items.RemoveAll(i => i.kind == SymbolKind.electrovanne);
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-PUMPDOWN" && x.Message.Contains("électrovanne"));
    }

    [Fact]
    public void LiquideEmprisonne()
    {
        var s = Dx("r449a");
        Assert.DoesNotContain(VerificateurFroid.verifier(s), x => x.Regle == "FR-LIQUIDE-EMPRISONNE");
        // Une vanne d'arrêt fermée à l'arrêt en amont de l'électrovanne : le liquide entre les deux est enfermé
        var ev = s.items.First(i => i.kind == SymbolKind.electrovanne);
        var amont = s.pipes.First(p => p.to == ev.id || p.from == ev.id);
        var v = new SchemaItem(SymbolKind.vanneNF, ev.x + 26, ev.y, label: "VA");
        s.items.Add(v);
        var autre = amont.from == ev.id ? amont.to : amont.from;
        s.pipes.Remove(amont);
        s.pipes.Add(new SchemaPipe(autre, 0, v.id, 0, "Ta", PipeRole.liquide)); s.pipes.Add(new SchemaPipe(v.id, 1, ev.id, amont.from == ev.id ? amont.fromPort : amont.toPort, "Tb", PipeRole.liquide));
        Assert.Contains(VerificateurFroid.verifier(s), x => x.Regle == "FR-LIQUIDE-EMPRISONNE" && x.Niveau == Niveau.Avertissement);
    }
}
