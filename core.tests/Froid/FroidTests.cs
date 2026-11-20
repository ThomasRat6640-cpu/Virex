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
        Assert.DoesNotContain(s.items, i => i.kind == SymbolKind.chaudiere || i.kind == SymbolKind.radiateur || (i.kind == SymbolKind.pompe && !s.items.Any(b => b.kind == SymbolKind.bouteilleBP)));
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

    static (Schema s, FicheFroid f) DxFiche(string nom) { var txt = Fiche(nom); var (s, _) = generer(txt); return (s, FicheFroid.depuisTexte(Assistant.norm(System.Text.RegularExpressions.Regex.Replace(txt, @"(?<![\w])-\s?(\d)", "moins$1")))); }

    /// Les fiches à détente directe sont dessinées (groupe, postes, enceintes), sans erreur certaine, propres.
    [Theory]
    [InlineData("f01-chambre-positive-dx-pump-down")]
    [InlineData("f02-chambre-negative-detendeur-electronique")]
    [InlineData("f03-positive-negative-sas-deux-compresseurs")]
    [InlineData("f05-salle-de-travail-double-flux")]
    [InlineData("f14-chambre-positive-a2l")]
    public void FichesDxDessinees(string nom)
    {
        var (s, f) = DxFiche(nom);
        Assert.Contains(s.items, i => i.kind == SymbolKind.compresseur);
        Assert.Equal(f.enceintes.Count, s.items.Count(i => i.kind == SymbolKind.enceinte));
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Niveau == Niveau.ErreurCertaine);
        var p = Virex.Core.Hydro.Dessin.mesurer(s);
        Assert.Equal(0, p.diagonales); Assert.Equal(0, p.chevauchements); Assert.Equal(0, p.textesChevauches); Assert.Equal(0, p.textesSurTrait);
        Assert.Equal(0, p.tuyauxSurOrgane); Assert.Equal(0, p.croisementsSurPiquage); Assert.Equal(0, p.reperesDoubles);
        Assert.True(p.regulationSurTuyau <= 1, $"{nom} : {p.regulationSurTuyau}");
    }

    [Fact]
    public void FicheDepuisTexte()
    {
        var f = FicheFroid.depuisTexte(Assistant.norm("Un groupe au R449A pour trois enceintes : chambre positive +2 °C 4 kW, chambre négative moins20 °C 5 kW, sas +8 °C 2 kW, détendeurs thermostatiques, pump-down, charge 4,5 kg, local de 30 m3"));
        Assert.Equal(3, f.enceintes.Count);
        Assert.Equal(-20, f.enceintes[1].temperature);
        Assert.Equal(TypeEnceinte.sas, f.enceintes[2].type);
        Assert.Equal(11, f.kW);
        Assert.True(f.pumpDown); Assert.Equal(4.5, f.chargeKg); Assert.Equal(30, f.volumeLocalM3);
        Assert.Equal(Detente.thermostatique, f.detente);
    }

    [Fact]
    public void DxBulbe()
    {
        var (s, f) = DxFiche("f01-chambre-positive-dx-pump-down");
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-DX-BULBE");
        // Piège : le bulbe déplacé sur le rail d'aspiration, loin de l'évaporateur
        var dt = s.items.First(i => i.kind == SymbolKind.detendeurThermo);
        var cap = s.pipes.First(p => p.role == PipeRole.signal && (p.from == dt.id || p.to == dt.id) && (p.fromPort == 2 || p.toPort == 2));
        var loin = s.items.First(i => i.kind == SymbolKind.noeud && Math.Abs(i.y - 170) < 1);
        if (cap.from == dt.id) cap.to = loin.id; else cap.from = loin.id;
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-DX-BULBE" && x.Niveau == Niveau.ErreurCertaine);
    }

    [Fact]
    public void DxEgalisation()
    {
        var (s, f) = DxFiche("f01-chambre-positive-dx-pump-down");
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-DX-EGALISATION");
        // Piège : l'égalisation raccordée sur le rail d'aspiration, pas juste après le bulbe
        var dt = s.items.First(i => i.kind == SymbolKind.detendeurThermo);
        var eg = s.pipes.First(p => p.label == "Égalisation");
        var loin = s.items.First(i => i.kind == SymbolKind.noeud && Math.Abs(i.y - 170) < 1);
        if (eg.from == dt.id) eg.to = loin.id; else eg.from = loin.id;
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-DX-EGALISATION");
    }

    [Fact]
    public void EevFiltreCapteurs()
    {
        var (s, f) = DxFiche("f02-chambre-negative-detendeur-electronique");
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-EEV-FILTRE-CAPTEURS");
        foreach (var k in new[] { SymbolKind.sondePression }) s.items.RemoveAll(i => i.kind == k);
        s.pipes.RemoveAll(p => s.item(p.from) == null || s.item(p.to) == null);
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-EEV-FILTRE-CAPTEURS" && x.Message.Contains("pression"));
    }

    [Fact]
    public void ChambreSondes()
    {
        var (s, f) = DxFiche("f01-chambre-positive-dx-pump-down");
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-CH-SONDES");
        // Piège (AKO) : la sonde d'ambiance posée contre l'évaporateur, plus aucune sonde dans le volume
        var sa = s.items.First(i => i.label == "SA1"); var ev = s.items.First(i => i.kind == SymbolKind.evaporateurPlafonnier);
        sa.x = ev.x + 40; sa.y = ev.y;
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-CH-SONDES" && x.Message.Contains("ambiance"));
        s.items.RemoveAll(i => i.label.StartsWith("SD"));
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-CH-SONDES" && x.Message.Contains("dégivrage"));
    }

    [Fact]
    public void NegativeEquilibrageSol()
    {
        var (s, f) = DxFiche("f02-chambre-negative-detendeur-electronique");
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-NEG-EQUILIBRAGE-SOL");
        s.items.RemoveAll(i => i.kind == SymbolKind.rechauffageSol || i.label.StartsWith("RSE"));
        s.pipes.RemoveAll(p => s.item(p.from) == null || s.item(p.to) == null);
        var v = VerificateurFroid.verifier(s, f).Where(x => x.Regle == "FR-NEG-EQUILIBRAGE-SOL").ToList();
        Assert.Contains(v, x => x.Message.Contains("sol")); Assert.Contains(v, x => x.Message.Contains("non chauffée"));
    }

    [Fact]
    public void AlarmePersonne()
    {
        var (s, f) = DxFiche("f01-chambre-positive-dx-pump-down");
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-ALARME-PERSONNE");
        s.items.RemoveAll(i => i.kind == SymbolKind.alarmePersonne);
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-ALARME-PERSONNE" && x.Message.Contains("à vérifier"));
    }

    [Fact]
    public void CentraleDessinee()
    {
        var (s, f) = DxFiche("f04-centrale-positive-multi-compresseurs");
        Assert.Equal(4, s.items.Count(i => i.kind == SymbolKind.compresseur));
        Assert.Equal(5, s.items.Count(i => i.kind == SymbolKind.enceinte));
        Assert.Contains(s.pipes, p => p.role == PipeRole.huile);
        Assert.Equal(4, s.items.Count(i => i.kind == SymbolKind.clapet));   // un clapet au refoulement de chaque compresseur
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Niveau == Niveau.ErreurCertaine || x.Regle == "FR-ALARME-PERSONNE" && x.Organe.StartsWith("Meuble"));
        var p = Virex.Core.Hydro.Dessin.mesurer(s);
        Assert.Equal(0, p.tuyauxSurOrgane); Assert.Equal(0, p.textesChevauches); Assert.Equal(0, p.chevauchements); Assert.Equal(0, p.reperesDoubles);
    }

    [Fact]
    public void HuileRetour()
    {
        var (s, f) = DxFiche("f04-centrale-positive-multi-compresseurs");
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-HUILE-RETOUR");
        s.pipes.RemoveAll(p => p.role == PipeRole.huile);
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-HUILE-RETOUR" && x.Niveau == Niveau.ErreurCertaine);
    }

    [Fact]
    public void SeparateurObligatoire()
    {
        var (s, f) = DxFiche("f04-centrale-positive-multi-compresseurs");
        f.architecture = Architecture.cascade;
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-HUILE-SEPARATEUR-OBLIGATOIRE");
        var (s1, f1) = DxFiche("f01-chambre-positive-dx-pump-down");
        f1.architecture = Architecture.cascade;
        Assert.Contains(VerificateurFroid.verifier(s1, f1), x => x.Regle == "FR-HUILE-SEPARATEUR-OBLIGATOIRE");
    }

    /// Les fiches à l'ammoniac sont dessinées (salle des machines, bouteille BP, acier), sans erreur certaine.
    [Theory]
    [InlineData("f08-tunnel-surgelation-nh3-pompe")]
    [InlineData("f09-entrepot-nh3-thermosiphon")]
    [InlineData("f10-nh3-pompe-purges")]
    public void FichesNh3Dessinees(string nom)
    {
        var (s, f) = DxFiche(nom);
        Assert.Contains(s.items, i => i.kind == SymbolKind.bouteilleBP);
        Assert.Contains(s.items, i => i.kind == SymbolKind.salleMachines);
        Assert.DoesNotContain(s.pipes, p => p.role != PipeRole.signal && Assistant.norm(p.materiau).Contains("cuivre"));
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Niveau == Niveau.ErreurCertaine);
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-A2L-CHARGE");
        var p = Virex.Core.Hydro.Dessin.mesurer(s);
        Assert.Equal(0, p.diagonales); Assert.Equal(0, p.chevauchements); Assert.Equal(0, p.tuyauxSurOrgane); Assert.Equal(0, p.reperesDoubles);
    }

    static void retirer(Schema s, Func<SchemaItem, bool> quoi)
    {
        var ids = s.items.Where(quoi).Select(i => i.id).ToHashSet();
        s.items.RemoveAll(i => ids.Contains(i.id)); s.pipes.RemoveAll(p => ids.Contains(p.from) || ids.Contains(p.to));
    }

    [Fact]
    public void Nh3Purge()
    {
        var (s, f) = DxFiche("f10-nh3-pompe-purges");
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-NH3-PURGE");
        var v = s.items.First(i => i.label == "Purge 2"); v.kind = SymbolKind.vanne; v.info = null;
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-NH3-PURGE" && x.Message.Contains("contrepoids"));
    }

    [Fact]
    public void Nh3Detection()
    {
        var (s, f) = DxFiche("f09-entrepot-nh3-thermosiphon");
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-NH3-DETECTION");
        retirer(s, i => i.kind == SymbolKind.detecteurGaz);
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-NH3-DETECTION");
    }

    [Fact]
    public void Nh3Ventilation()
    {
        var (s, f) = DxFiche("f09-entrepot-nh3-thermosiphon");
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-NH3-VENTILATION");
        retirer(s, i => i.kind == SymbolKind.extracteur);
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-NH3-VENTILATION");
    }

    [Fact]
    public void Nh3ArretUrgence()
    {
        var (s, f) = DxFiche("f08-tunnel-surgelation-nh3-pompe");
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-NH3-ARRET-URGENCE");
        retirer(s, i => i.label == "AU2");
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-NH3-ARRET-URGENCE");
    }

    [Fact]
    public void Nh3Icpe()
    {
        var (s, f) = DxFiche("f08-tunnel-surgelation-nh3-pompe");
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-NH3-ICPE-4735" && x.Niveau == Niveau.ControleImpossible);
        f.chargeKg = 800;
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-NH3-ICPE-4735" && x.Niveau == Niveau.Avertissement && x.Message.Contains("déclaration"));
        f.chargeKg = 3000;
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-NH3-ICPE-4735" && x.DonneeManquante == "capacité unitaire des récipients");
        Assert.Equal(1200, FicheFroid.depuisTexte(Assistant.norm("installation a l'ammoniac, 1,2 t d'ammoniac")).chargeKg);
    }

    [Fact]
    public void GazChaudsStructure()
    {
        var (s, f) = DxFiche("f08-tunnel-surgelation-nh3-pompe");
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-GC-STRUCTURE");
        retirer(s, i => i.kind == SymbolKind.regulateurPression);
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-GC-STRUCTURE");
    }

    /// Cascade NH3/CO2 et CO2 transcritique booster : dessinés, sans erreur certaine.
    [Theory]
    [InlineData("f11-cascade-nh3-co2")]
    [InlineData("f12-supermarche-co2-transcritique")]
    public void FichesCo2Dessinees(string nom)
    {
        var (s, f) = DxFiche(nom);
        Assert.Equal(SchemaKind.frigorifique, s.kind);
        Assert.Contains(s.items, i => i.kind == SymbolKind.compresseur);
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Niveau == Niveau.ErreurCertaine);
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Regle.StartsWith("FR-CO2") || x.Regle.StartsWith("FR-TC"));
        var p = Virex.Core.Hydro.Dessin.mesurer(s);
        Assert.Equal(0, p.diagonales); Assert.Equal(0, p.chevauchements); Assert.Equal(0, p.tuyauxSurOrgane); Assert.Equal(0, p.reperesDoubles);
        if (nom.StartsWith("f11")) { Assert.Contains(s.items, i => i.label == "Échangeur cascade"); Assert.Equal(6, s.items.Count(i => i.kind == SymbolKind.evaporateurPlafonnier)); }
        else { Assert.Equal(Architecture.booster, f.architecture); Assert.True(f.parallele); Assert.True(f.recuperation); }
    }

    [Fact]
    public void Co2ArretPression()
    {
        var (s, f) = DxFiche("f12-supermarche-co2-transcritique");
        retirer(s, i => i.label == "Groupe de maintien");
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-CO2-ARRET-PRESSION" && x.Phase == Phase.Arret);
    }

    [Fact]
    public void Co2Soupape()
    {
        var (s, f) = DxFiche("f11-cascade-nh3-co2");
        s.items.First(i => i.label == "Soupape CO2").info = "rejet par une conduite vers l'extérieur";
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-CO2-SOUPAPE");
    }

    [Fact]
    public void Co2Detection()
    {
        var (s, f) = DxFiche("f12-supermarche-co2-transcritique");
        retirer(s, i => i.kind == SymbolKind.detecteurGaz);
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-CO2-DETECTION");
    }

    [Fact]
    public void TranscritiqueStructure()
    {
        var (s, f) = DxFiche("f12-supermarche-co2-transcritique");
        retirer(s, i => i.label == "VFG" || i.label == "CPP");
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-TC-STRUCTURE" && x.Message.Contains("gaz flash"));
    }

    /// Froid indirect : le réseau d'eau glycolée est dessiné par les briques hydrauliques, une batterie par zone ou par chambre.
    [Theory]
    [InlineData("f07a-tunnel-chocolat-indirect")]
    [InlineData("f13-groupe-glycol-r290")]
    public void FichesIndirectes(string nom)
    {
        var (s, c) = generer(Fiche(nom));
        Assert.Equal(SchemaKind.hydraulique, s.kind);
        Assert.Single(s.items, i => i.kind == SymbolKind.groupeFroid);
        Assert.Equal(3, s.items.Count(i => i.kind == SymbolKind.batterieFroide));
        Assert.Equal(3, s.items.Count(i => i.kind == SymbolKind.vanne2VMot));
        Assert.DoesNotContain(Virex.Core.Hydro.Verificateur.verifier(s), x => x.Gravite == Virex.Core.Hydro.Gravite.Bloquant);
        var p = Virex.Core.Hydro.Dessin.mesurer(s);
        Assert.Equal(0, p.diagonales); Assert.Equal(0, p.chevauchements); Assert.Equal(0, p.tuyauxSurOrgane);
        Assert.StartsWith("Froid indirect", c.lignes[0]);
        if (nom.StartsWith("f13")) Assert.Contains(c.hypotheses, h => h.Contains("inflammable"));
    }

    /// Atmosphère contrôlée et tunnel de refroidissement en détente directe : dessinés, sans erreur certaine.
    [Theory]
    [InlineData("f06-atmosphere-controlee")]
    [InlineData("f07b-tunnel-chocolat-detente-directe")]
    public void FichesTunnelEtAtmosphere(string nom)
    {
        var (s, f) = DxFiche(nom);
        Assert.Single(s.items, i => i.kind == SymbolKind.enceinte);
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Niveau == Niveau.ErreurCertaine || x.Niveau == Niveau.Avertissement);
        var p = Virex.Core.Hydro.Dessin.mesurer(s);
        Assert.Equal(0, p.diagonales); Assert.Equal(0, p.chevauchements); Assert.Equal(0, p.tuyauxSurOrgane); Assert.Equal(0, p.textesChevauches);
        if (nom.StartsWith("f07b")) Assert.Equal(3, s.items.Count(i => i.kind == SymbolKind.evaporateurPlafonnier));
        else Assert.Equal(2, s.items.Count(i => i.kind == SymbolKind.equipementProcess));
    }

    [Fact]
    public void AtmosphereControleeCellule()
    {
        var (s, f) = DxFiche("f06-atmosphere-controlee");
        Assert.DoesNotContain(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-AC-CELLULE");
        retirer(s, i => i.kind == SymbolKind.analyseurGaz);
        Assert.Contains(VerificateurFroid.verifier(s, f), x => x.Regle == "FR-AC-CELLULE" && x.Message.Contains("analyseur"));
    }

    /// Savoir de l'IA : chaque fiche de froid reçoit le savoir commun et celui de son sous-domaine, jamais celui des autres ;
    /// une demande de froid écrite se dessine sans l'IA.
    [Theory]
    [InlineData("f01-chambre-positive-dx-pump-down", SousDomaine.DxCommercial)]
    [InlineData("f02-chambre-negative-detendeur-electronique", SousDomaine.DxCommercial)]
    [InlineData("f03-positive-negative-sas-deux-compresseurs", SousDomaine.DxCommercial)]
    [InlineData("f04-centrale-positive-multi-compresseurs", SousDomaine.DxCommercial)]
    [InlineData("f05-salle-de-travail-double-flux", SousDomaine.DxCommercial)]
    [InlineData("f06-atmosphere-controlee", SousDomaine.ChambresFroides)]
    [InlineData("f07a-tunnel-chocolat-indirect", SousDomaine.Indirect)]
    [InlineData("f07b-tunnel-chocolat-detente-directe", SousDomaine.DxCommercial)]
    [InlineData("f08-tunnel-surgelation-nh3-pompe", SousDomaine.Nh3)]
    [InlineData("f09-entrepot-nh3-thermosiphon", SousDomaine.Nh3)]
    [InlineData("f10-nh3-pompe-purges", SousDomaine.Nh3)]
    [InlineData("f11-cascade-nh3-co2", SousDomaine.Co2)]
    [InlineData("f12-supermarche-co2-transcritique", SousDomaine.Co2)]
    [InlineData("f13-groupe-glycol-r290", SousDomaine.Indirect)]
    [InlineData("f14-chambre-positive-a2l", SousDomaine.DxCommercial)]
    public void SavoirFroid(string nom, SousDomaine attendu)
    {
        var txt = Fiche(nom);
        var d = Virex.Core.Froid.SavoirFroid.domaines(txt);
        Assert.Contains(attendu, d);
        var savoir = Virex.Core.Froid.SavoirFroid.pour(d);
        foreach (var r in ReglesFroid.toutes.Where(r => r.Nature == Virex.Core.Hydro.Nature.Lecture))
            if (d.Contains(r.Domaine)) Assert.Contains(r.Enonce, savoir); else Assert.DoesNotContain(r.Enonce, savoir);
        Assert.Contains("Couleurs de Virex", Ia.consignePourQuestion(txt));
        var sansIa = Ia.froidSansIa(txt);
        Assert.NotNull(sansIa);
        Assert.NotEmpty(sansIa.Value.Item1.items);
    }

    [Fact]
    public void SavoirFroidHorsFroid()
    {
        Assert.Empty(Virex.Core.Froid.SavoirFroid.domaines("chaudière gaz 24 kW, 4 radiateurs"));
        Assert.Null(Ia.froidSansIa("chaudière gaz 24 kW, 4 radiateurs"));
        Assert.DoesNotContain("Couleurs de Virex", Ia.consignePourQuestion("pourquoi ma chaudière fait des cycles courts"));
    }
}
