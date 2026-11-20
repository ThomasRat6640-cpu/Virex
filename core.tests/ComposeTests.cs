// Schémas composés depuis une fiche (PidCompose) : la doctrine hydraulique doit être respectée quel que soit le montage.
using System.Text.Json.Nodes;
using Virex.Core;
using Xunit;
using static Virex.Core.PidCalc;
using static Virex.Core.PidGen;

public class ComposeTests
{
    static (Schema, SchemaGenerator.Comprehension) Composer(string json) => PidCompose.composer(PidCompose.lire((JsonObject)JsonNode.Parse(json)!), "Essai");

    public static IEnumerable<object[]> Fiches => new[]
    {
        """{"generateurs":[{"type":"chaudiere gaz","kW":24}],"decouplage":"aucun","circuits":[{"nom":"Radiateurs","emetteur":"radiateur","nombre":4,"pompe":false}],"ecs":{"ballon_L":200}}""",
        """{"generateurs":[{"type":"chaudiere gaz","kW":60},{"type":"chaudiere gaz","kW":60}],"decouplage":"bouteille","circuits":[{"nom":"Radiateurs RDC","emetteur":"radiateur","nombre":12},{"nom":"Plancher étage","emetteur":"plancher chauffant"},{"nom":"CTA","emetteur":"CTA","kW":30,"organes_en_plus":["filtre","compteur energie"]}],"ecs":{"ballon_L":500,"bouclage":true}}""",
        """{"generateurs":[{"type":"pompe a chaleur","kW":12}],"decouplage":"ballon tampon","regime":"45/40","circuits":[{"nom":"Plancher bas","emetteur":"plancher chauffant","vanne3V":true},{"nom":"Radiateurs haut","emetteur":"radiateur","nombre":5,"organes_en_plus":["désemboueur","vanne equilibrage","thermometre"]}]}""",
        """{"generateurs":[{"type":"chaudiere fioul"},{"type":"chaudiere fioul"},{"type":"chaudiere fioul"}],"circuits":[{"nom":"Mélangé","emetteur":"radiateur","nombre":"9","vanne3V":"oui","organes_en_plus":["filtre","manometre","compteur energie","desemboueur","vanne equilibrage"]},{"emetteur":"aerotherme","nombre":2,"kW":40}],"ecs":{"ballon_L":300,"solaire_m2":6}}""",
        """{"generateurs":[{"type":"sous-station","kW":80}],"circuits":[{"emetteur":"radiateur","nombre":1,"kW":2}]}""",
        // Eau glacée : 2 groupes froids, collecteurs, 3 départs avec ballon froid
        """{"generateurs":[{"type":"groupe froid","kW":300},{"type":"groupe froid","kW":300}],"circuits":[{"nom":"Tunnel 1","emetteur":"batterie froide","nombre":4},{"nom":"CTA atelier","emetteur":"CTA","nombre":2,"kW":80},{"nom":"Tunnel 2","emetteur":"batterie froide","nombre":2,"organes_en_plus":["compteur energie"]}]}""",
        // Écarts de forme d'une IA : une chaîne à la place d'une liste, un seul circuit sans crochets
        """{"generateurs":{"type":"chaudiere fioul","kW":40},"decouplage":"aucun","regime":"","circuits":{"nom":"RDC","emetteur":"radiateur","nombre":6,"organes_en_plus":"filtre"},"ecs":{"ballon_L":300},"remarques":""}""",
    }.Select(f => new object[] { f });

    [Theory]
    [MemberData(nameof(Fiches))]
    public void LaDoctrineEstRespectee(string fiche)
    {
        var (s, c) = Composer(fiche);
        Assert.NotEmpty(s.items);
        // Aucun bloquant ni avertissement, sauf « puissance à calculer » (fiches sans puissance : décision Thomas du 20/11)
        Assert.Empty(Virex.Core.Hydro.Verificateur.verifier(s).Where(x => x.Gravite != Virex.Core.Hydro.Gravite.Conseil && x.Regle != "PUISSANCE-A-CALCULER").Select(x => x.Message));
        // Chaque tuyau relie deux organes qui existent
        Assert.All(s.pipes, p => { Assert.NotNull(s.item(p.from)); Assert.NotNull(s.item(p.to)); });
        // Aucun organe posé sur un autre
        var poses = s.items.Where(i => i.kind != SymbolKind.noeud).ToList();
        for (int a = 0; a < poses.Count; a++)
            for (int b = a + 1; b < poses.Count; b++)
                Assert.False(Math.Abs(poses[a].x - poses[b].x) < 12 && Math.Abs(poses[a].y - poses[b].y) < 12, $"{poses[a].label} et {poses[b].label} sont superposés");
        // Le calcul hydraulique aboutit quand des puissances sont données : chaque émetteur a un chemin jusqu'à une pompe
        var r = SchemaCalc.compute(s);
        if (s.items.Any(i => i.estTerminal)) Assert.NotEmpty(r.pompes);
        Assert.NotEmpty(c.lignes);
    }

    [Fact]
    public void CascadeUnePompeEtUnClapetParGenerateur()
    {
        var (s, _) = Composer("""{"generateurs":[{"type":"chaudiere gaz","kW":60},{"type":"chaudiere gaz","kW":60}],"circuits":[{"emetteur":"radiateur","nombre":6,"kW":9}]}""");
        Assert.Equal(2, s.items.Count(i => i.kind == SymbolKind.chaudiere));
        Assert.Equal(2, s.items.Count(i => i.label.StartsWith("P ch")));
        Assert.Contains(s.items, i => i.kind == SymbolKind.bouteilleMelange);
        Assert.Equal(6, s.items.Count(i => i.kind == SymbolKind.radiateur));
    }

    [Fact]
    public void CascadeDebitAuProrataDesPuissances()
    {
        // 80 kW + 40 kW : la pompe de la grosse chaudière porte deux fois plus de débit
        var (s, _) = Composer("""{"generateurs":[{"type":"chaudiere gaz","kW":80},{"type":"chaudiere gaz","kW":40}],"circuits":[{"emetteur":"radiateur","nombre":6,"kW":9}]}""");
        var p = SchemaCalc.compute(s).pompes.Where(x => x.pompe.label.StartsWith("P ch")).OrderBy(x => x.pompe.label).ToList();
        Assert.Equal(2, p.Count);
        Assert.Equal(2.0, p[0].debit / p[1].debit, 2);
        // Puissances inconnues : parts égales
        var (s2, _) = Composer("""{"generateurs":[{"type":"chaudiere gaz"},{"type":"chaudiere gaz"}],"circuits":[{"emetteur":"radiateur","nombre":6,"kW":9}]}""");
        var p2 = SchemaCalc.compute(s2).pompes.Where(x => x.pompe.label.StartsWith("P ch")).ToList();
        Assert.Equal(p2[0].debit, p2[1].debit, 3);
    }

    [Fact]
    public void OrganesEnPlusSurLeBonDepart()
    {
        var (s, _) = Composer("""{"generateurs":[{"type":"chaudiere gaz","kW":30}],"decouplage":"bouteille","circuits":[{"emetteur":"radiateur","nombre":3},{"emetteur":"CTA","kW":20,"organes_en_plus":["filtre","compteur energie"]}]}""");
        // Deux filtres : celui demandé sur le départ CTA, et celui de l'ensemble du disconnecteur (remplissage)
        Assert.Equal(2, s.items.Count(i => i.kind == SymbolKind.filtre));
        Assert.Single(s.items, i => i.kind == SymbolKind.compteurCalo);
    }

    [Fact]
    public void FicheVideOuFroid()
    {
        var (vide, c) = Composer("{}");
        Assert.Empty(vide.items); Assert.NotEmpty(c.lignes);
        var (froid, _) = Composer("""{"generateurs":[{"type":"groupe froid","kW":50},{"type":"groupe froid","kW":50}],"circuits":[{"emetteur":"batterie froide","nombre":3,"kW":30},{"emetteur":"CTA","nombre":2,"kW":40}]}""");
        Assert.Equal(2, froid.items.Count(i => i.kind == SymbolKind.groupeFroid));
        Assert.Equal(2, froid.items.Count(i => i.kind == SymbolKind.ballonTampon));
        Assert.Equal(5, froid.items.Count(i => i.kind == SymbolKind.batterieFroide));
        // Chaque groupe porte la moitié du débit primaire
        var pg = SchemaCalc.compute(froid).pompes.Where(p => p.pompe.label.StartsWith("P gf")).ToList();
        Assert.Equal(2, pg.Count);
        Assert.Equal(pg[0].debit, pg[1].debit, 3);
        // Les groupes chargent TOUS les ballons : leur débit total dépasse celui des départs (primaire > secondaires)
        var sec = SchemaCalc.compute(froid).pompes.Where(p => !p.pompe.label.StartsWith("P gf")).Sum(p => p.debit);
        Assert.True(pg.Sum(p => p.debit) > sec, "débit primaire inférieur aux secondaires");
    }
}

/// Fiches de l'audit (collab/thomas/AUDIT-HYDRO.md) et règles de la fiche : « non dit », « aucun », générateurs, fluide.
public class FichesAuditTests
{
    public static IEnumerable<object[]> Noms => Outils.FichesAudit.Select(n => new object[] { n });

    /// Chaque fiche de l'audit donne un schéma sans bloquant, sain (voir BriquesTests.Saine).
    [Theory]
    [MemberData(nameof(Noms))]
    public void FicheDeLAuditSansBloquant(string nom)
    {
        var (s, c) = Outils.Composer(Outils.Audit(nom));
        // Pompes en série refusées au découplage : le calcul des chemins ne sait pas les traiter (il le dit), le dessin reste vérifié
        BriquesTests.Saine(s, calcul: !Outils.A(s, "DECOUPLAGE-POMPES-SERIE"));
        Assert.NotEmpty(c.lignes);
        // Avertissements admis : pompes en série quand l'utilisateur a refusé le découplage, puissance à calculer quand elle n'est pas donnée
        Assert.All(Outils.V(s).Where(x => x.Gravite == Virex.Core.Hydro.Gravite.Avertissement), x => Assert.Contains(x.Regle, new[] { "DECOUPLAGE-POMPES-SERIE", "PUISSANCE-A-CALCULER", "GRANULES-DECHARGE-THERMIQUE" }));
    }
}

public partial class ComposeTestsHydro
{
    [Fact]
    public void ChaqueGenerateurEstDessine()
    {
        // PAC + chaudière : les deux symboles (avant, la chaudière devenait une 2e PAC)
        var s = Outils.S("""{"generateurs":[{"type":"pompe a chaleur","kW":16},{"type":"chaudiere gaz","kW":24}],"circuits":[{"emetteur":"radiateur","nombre":5}]}""");
        Assert.Single(s.items, i => i.kind == SymbolKind.pac);
        Assert.Single(s.items, i => i.kind == SymbolKind.chaudiere);
        // Bûches : chaudière bois, pas « granulés »
        Assert.Contains(Outils.S(Outils.Buches).items, i => i.kind == SymbolKind.chaudiereBois && i.label.Contains("bûches"));
        // Groupe froid + chaudière : les deux productions, les batteries chaudes côté chaud
        var m = Outils.S("""{"generateurs":[{"type":"groupe froid","kW":120},{"type":"chaudiere gaz","kW":100}],"circuits":[{"emetteur":"batterie froide","nombre":2},{"emetteur":"batterie chaude","nombre":2}]}""");
        Assert.Single(m.items, i => i.kind == SymbolKind.groupeFroid);
        Assert.Single(m.items, i => i.kind == SymbolKind.chaudiere);
        Assert.Equal(2, m.items.Count(i => i.kind == SymbolKind.batterieChaude));
        Assert.Equal(2, m.items.Count(i => i.kind == SymbolKind.batterieFroide));
        // Vapeur : chaudière vapeur, jamais une chaudière à eau chaude
        var v = Outils.S(Outils.FicheVapeur);
        Assert.Contains(v.items, i => i.kind == SymbolKind.chaudiereVapeur);
        Assert.DoesNotContain(v.items, i => i.kind == SymbolKind.chaudiere);
        // Chauffe-eau solaire seul : aucune chaudière inventée
        Assert.DoesNotContain(Outils.S("""{"ecs":{"ballon_L":300,"solaire_m2":5}}""").items, i => i.kind == SymbolKind.chaudiere);
        // Plus de 4 générateurs : 4 dessinés, et c'est dit
        var (c5, comp) = Outils.Composer("""{"generateurs":[{"type":"chaudiere gaz"},{"type":"chaudiere gaz"},{"type":"chaudiere gaz"},{"type":"chaudiere gaz"},{"type":"chaudiere gaz"}],"circuits":[{"emetteur":"radiateur","nombre":4}]}""");
        Assert.Equal(4, c5.items.Count(i => i.kind == SymbolKind.chaudiere));
        Assert.Contains(comp.questions, q => q.Contains("4 sont dessinés"));
    }

    [Fact]
    public void NonDitEtAucun()
    {
        // « non dit » : la doctrine choisit (bouteille) et le dit ; « aucun » : respecté
        var (s1, c1) = Outils.Composer("""{"generateurs":[{"type":"chaudiere gaz","kW":30}],"circuits":[{"emetteur":"radiateur","nombre":3},{"emetteur":"radiateur","nombre":3}]}""");
        Assert.Contains(s1.items, i => i.kind == SymbolKind.bouteilleMelange);
        Assert.Contains(c1.hypotheses, h => h.Contains("non dit"));
        var (s2, c2) = Outils.Composer("""{"generateurs":[{"type":"chaudiere gaz","kW":30}],"decouplage":"aucun","circuits":[{"emetteur":"radiateur","nombre":3},{"emetteur":"radiateur","nombre":3}]}""");
        Assert.DoesNotContain(s2.items, i => i.kind == SymbolKind.bouteilleMelange);
        Assert.Contains(c2.hypotheses, h => h.Contains("aucun, comme demandé"));
        // Lecture tolérante : « non dit », « Non dit », chaîne vide ou champ absent = non dit
        foreach (var d in new[] { "\"non dit\"", "\"Non dit\"", "\"\"" })
            Assert.Equal(Virex.Core.Hydro.Decouplage.nonDit, PidCompose.lire((JsonObject)JsonNode.Parse($$"""{"decouplage":{{d}}}""")!).decouplage);
    }

    [Fact]
    public void PacDirect()
    {
        var s = Outils.S(Outils.PacDirect);
        Assert.DoesNotContain(s.items, i => i.kind == SymbolKind.ballonTampon);
        Assert.Contains(s.items, i => i.kind == SymbolKind.soupapeDiff);   // débit minimal de la PAC quand les robinets ferment
        BriquesTests.Saine(s);
    }

    [Fact]
    public void FluideNonDit()
    {
        var (s, c) = Outils.Composer(Outils.Froid);
        Assert.Equal("eau", s.fluide);
        Assert.Contains(c.questions, q => q.Contains("Antigel non dit"));
        var (g, _) = Outils.Composer(Outils.Froid.Replace("\"circuits\"", "\"fluide\":\"eau glycolee 30\",\"circuits\""));
        Assert.Equal("mpg30", g.fluide);
    }
}

/// Propreté du dessin (core/Hydro/Proprete.cs, collab/thomas/PROPRETE.md), sur toutes les fiches et les 10 schémas de la galerie :
/// zéro pour ce qui est tenu, plafonds (qui ne doivent que baisser) pour les quelques défauts restants, listés dans PROPRETE.md.
public class PropreteTests
{
    public static IEnumerable<object[]> Noms => Outils.FichesEtGalerie.Select(n => new object[] { n });

    [Theory]
    [MemberData(nameof(Noms))]
    public void FicheDessineeProprement(string nom)
    {
        var (s, _) = Outils.Composer(Outils.Fiche(nom));
        var p = Virex.Core.Hydro.Dessin.mesurer(s);
        Assert.Equal(0, p.diagonales);
        Assert.True(p.croisementsSurPiquage == 0, $"{nom} : {p.croisementsSurPiquage} points posés sur un croisement");
        Assert.True(p.chevauchements == 0, $"{nom} : {p.chevauchements} chevauchements");
        Assert.True(p.textesChevauches == 0, $"{nom} : {p.textesChevauches} textes qui se chevauchent");
        Assert.True(p.textesSurTrait == 0, $"{nom} : {p.textesSurTrait} textes sur un trait ou un symbole");
        Assert.True(p.batteriesMalRaccordees == 0, $"{nom} : {p.batteriesMalRaccordees} batteries pas raccordées par le dessous");
        Assert.True(p.croisementsDepart == 0, $"{nom} : {p.croisementsDepart} croisements à l'intérieur d'un départ");
        Assert.True(p.coudesBatterie == 0, $"{nom} : {p.coudesBatterie} chandelles avec plus d'un coude");
        Assert.True(p.organesHorsChandelle == 0, $"{nom} : {p.organesHorsChandelle} organes hors de la chandelle droite");
        Assert.True(p.marches == 0, $"{nom} : {p.marches} marches d'escalier avant un piquage");
        Assert.True(p.etiquettesChevauchees == 0, $"{nom} : {p.etiquettesChevauchees} étiquettes de tronçons gênées");
        Assert.True(p.reperesDoubles == 0, $"{nom} : {p.reperesDoubles} repères en double");
        Assert.True(p.nomenclatureDoubles == 0, $"{nom} : {p.nomenclatureDoubles} lignes en double dans la nomenclature");
        Assert.True(p.regIncomplets == 0, $"{nom} : {p.regIncomplets} blocs Rég reliés à moins de 2 éléments");
        Assert.True(p.flechesCaisson == 0, $"{nom} : {p.flechesCaisson} caissons aux flèches d'air de sens différents");
        Assert.True(p.organesLoin == 0, $"{nom} : {p.organesLoin} organes trop loin de leur batterie");
        Assert.True(p.cta4TubesSepares == 0, $"{nom} : {p.cta4TubesSepares} CTA 4 tubes en caissons séparés");
        Assert.True(p.tuyauxSurOrgane <= 1, $"{nom} : {p.tuyauxSurOrgane} tuyaux sur un organe");
        Assert.True(p.regulationSurTuyau <= 3, $"{nom} : {p.regulationSurTuyau} liaisons de régulation sur un tuyau ou un symbole");
        Assert.True(p.allersSousRetours <= 2, $"{nom} : {p.allersSousRetours} allers sous un retour");
        Assert.True(p.note <= 12, $"{nom} : note de propreté {p.note}");
    }

    /// Les 10 schémas de la galerie restent sans bloquant hydraulique.
    [Theory]
    [MemberData(nameof(Noms))]
    public void SansBloquant(string nom)
    {
        var (s, _) = Outils.Composer(Outils.Fiche(nom));
        Assert.DoesNotContain(Outils.V(s), c => c.Gravite == Virex.Core.Hydro.Gravite.Bloquant);
    }
}
