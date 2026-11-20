// Chaque brique : son sous-schéma passe le vérificateur sans bloquant, aucun organe superposé, chaque tuyau relie deux organes qui existent,
// le calcul hydraulique aboutit. Puis ce que la brique doit dessiner (règles de nature « dessin »).
using Virex.Core;
using Virex.Core.Hydro;
using Xunit;
using static Outils;

public class BriquesTests
{
    internal static void Saine(Schema s, bool calcul = true)
    {
        Assert.NotEmpty(s.items);
        Assert.Empty(Bloquants(s).Select(c => c.Message));
        Assert.All(s.pipes, p => { Assert.NotNull(s.item(p.from)); Assert.NotNull(s.item(p.to)); });
        var poses = s.items.Where(i => i.kind != SymbolKind.noeud).ToList();
        for (int a = 0; a < poses.Count; a++)
            for (int b = a + 1; b < poses.Count; b++)
                Assert.False(Math.Abs(poses[a].x - poses[b].x) < 12 && Math.Abs(poses[a].y - poses[b].y) < 12, $"{poses[a].label} et {poses[b].label} sont superposés");
        var r = PidCalc.SchemaCalc.compute(s);
        if (calcul && s.items.Any(Topologie.estPompe) && s.items.Any(i => i.estTerminal)) Assert.NotEmpty(r.pompes);
        // Aucune conduite d'expansion ne porte de débit
        Assert.DoesNotContain(s.pipes, p => p.label == "Expansion" && r.pipes.TryGetValue(p.id, out var x) && x.debit > 0);
    }

    [Fact] public void ProductionAGauche()
    {
        foreach (var f in new[] { Simple, FicheCascade, Tampon, Froid, FicheSousStation })
        {
            var s = S(f); Saine(s);
            var xg = s.items.Where(Topologie.estGenerateur).Max(i => i.x);
            var xe = s.items.Where(i => i.estTerminal && i.kind != SymbolKind.ballonTampon).Min(i => i.x);
            Assert.True(xg < xe, "un émetteur est à gauche d'un générateur");
        }
    }
    [Fact] public void CouleursHydro()
    {
        // Aller rouge, retour orange, eau glacée violet / bleu foncé, EF vert, ECS rose, récupération vert
        Assert.True(PipeRole.aller.rgb[0] > 0.8 && PipeRole.aller.rgb[1] < 0.3);
        Assert.True(PipeRole.retour.rgb[0] > 0.9 && PipeRole.retour.rgb[1] > 0.5);
        Assert.True(PipeRole.egAller.rgb[2] > 0.7 && PipeRole.egAller.rgb[0] > 0.5);
        Assert.True(PipeRole.egRetour.rgb[2] > 0.6 && PipeRole.egRetour.rgb[0] < 0.2);
        Assert.True(PipeRole.ef.rgb[1] > 0.6 && PipeRole.recup.rgb[1] > 0.5);
        Assert.True(PipeRole.ecs.rgb[0] > 0.7 && PipeRole.ecs.rgb[2] > 0.4);
        Assert.Contains("rose", SchemaGeo.figure(S(Simple)).legend[0]);
    }
    [Fact] public void SecondaireBoucleSurSonBallon()
    {
        var s = S(Froid); Saine(s); var t = new Topologie(s);
        foreach (var tp in s.items.Where(i => i.kind == SymbolKind.ballonTampon))
        {
            // Depuis le départ secondaire du ballon, sans le traverser, on revient sur son retour secondaire
            var arr = t.parcourir(tp, [3], x => x.id != tp.id && x.kind != SymbolKind.vanneNF);
            Assert.Contains((tp.id, 2), arr);
        }
    }
    [Fact] public void CascadeVaseRelie()
    {
        var s = S(FicheCascade); Saine(s);
        // Deux conduites d'expansion vers les générateurs, une vers le retour côté installation (De Dietrich MCA p. 28)
        Assert.Equal(3, s.pipes.Count(p => p.label == "Expansion" && s.item(p.from)!.kind == SymbolKind.noeud && s.item(p.to)!.kind == SymbolKind.noeud));
        Assert.Single(s.items, i => i.kind == SymbolKind.vase);
        // Option : un vase par générateur
        var o = S(FicheCascade.Replace("\"circuits\"", "\"vase_par_generateur\":true,\"circuits\""));
        Saine(o);
        Assert.Equal(2, o.items.Count(i => i.kind == SymbolKind.vase));
    }
    [Fact] public void VaseSurRetour()
    {
        var s = S(Simple); var vase = s.items.First(i => i.kind == SymbolKind.vase);
        var t = new Topologie(s);
        var te = t.atteints(vase, [0], x => x.kind == SymbolKind.noeud || Topologie.condamnee(x)).First(x => x.kind == SymbolKind.noeud && t.liaisons(x).Any(l => l.pipe.role == PipeRole.retour && !Topologie.estExpansion(l.pipe)));
        Assert.Contains(t.liaisons(te), l => l.pipe.role == PipeRole.retour);
    }
    [Fact] public void VolumeVaseCalcule()
    {
        Assert.Contains("à calculer", S(Simple).items.First(i => i.kind == SymbolKind.vase).info);
        var s = S(Simple.Replace("\"circuits\"", "\"volume_eau_L\":300,\"circuits\""));
        var v = s.items.First(i => i.kind == SymbolKind.vase).info;
        Assert.Contains("calculé", v);
        Assert.Contains("300 L d'eau", v);
    }
    [Fact] public void ReglagesParDefaut()
    {
        var s = S(Plancher);
        Assert.All(s.items.Where(i => i.kind is var k && (k == SymbolKind.soupape || k == SymbolKind.aquastat)), i => Assert.Contains(Briques.defaut, i.info));
    }
    [Fact] public void PompesDesDeuxCotes()
    {
        var s = S(Bouteille); Saine(s);
        var t = new Topologie(s); var bt = s.items.First(i => i.kind == SymbolKind.bouteilleMelange);
        var debit = PidCalc.SchemaCalc.compute(s).pompes.GroupBy(p => p.pompe.id).ToDictionary(g => g.Key, g => g.Sum(x => x.debit));
        var d = Verificateur.debitsDecouplage(s, t, debit).Single();
        Assert.True(d.primaire > 0 && d.secondaire > 0);
    }
    [Fact] public void BouteilleVerticale() { var b = S(Bouteille).items.First(i => i.kind == SymbolKind.bouteilleMelange); Assert.Equal(0, b.rotation % 180); }
    [Fact] public void CascadePompesIndividuelles()
    {
        var s = S(FicheCascade); Saine(s);
        Assert.Equal(2, s.items.Count(i => i.label.StartsWith("P ch")));
        Assert.True(s.items.Count(i => i.kind == SymbolKind.vanneTA) >= 2);
        Assert.Equal(2, s.items.Count(i => i.kind == SymbolKind.soupape));
    }
    [Fact] public void CascadePompeCommune()
    {
        var s = S("""{"generateurs":[{"type":"chaudiere gaz","kW":60},{"type":"chaudiere gaz","kW":60}],"decouplage":"aucun","circuits":[{"emetteur":"radiateur","nombre":6}]}""");
        Saine(s);
        Assert.Single(s.items, i => Topologie.estPompe(i));
        Assert.Equal(2, s.items.Count(i => i.kind == SymbolKind.vanne2VMot && i.info.Contains("tout ou rien")));
        Assert.Equal(2, s.items.Count(i => i.kind == SymbolKind.soupape));
        Assert.DoesNotContain(s.items, i => i.kind == SymbolKind.bouteilleMelange);
    }
    [Fact] public void PompeApresV3V()
    {
        var s = S(Plancher); var t = new Topologie(s);
        var v = s.items.First(i => i.kind == SymbolKind.vanne3V);
        Assert.Contains(t.atteints(v, [1], x => x.kind == SymbolKind.noeud), Topologie.estPompe);
    }
    [Fact] public void RadiateurTeDeReglage()
    {
        var s = S(Simple); var t = new Topologie(s);
        foreach (var r in s.items.Where(i => i.kind == SymbolKind.radiateur))
        {
            Assert.Equal(SymbolKind.robinetThermo, t.liaisons(r, 0)[0].vers.kind);
            Assert.Equal(SymbolKind.teReglage, t.liaisons(r, 1)[0].vers.kind);
        }
        Assert.DoesNotContain(s.items, i => i.kind == SymbolKind.vanneTA && t.liaisons(i).Any(l => l.vers.kind == SymbolKind.radiateur));
    }
    [Fact] public void PlancherV3V()
    {
        Assert.Contains(S(Plancher).items, i => i.kind == SymbolKind.vanne3V);
        var pac = S("""{"generateurs":[{"type":"pompe a chaleur","kW":10}],"decouplage":"aucun","regime":"35/30","circuits":[{"emetteur":"plancher chauffant","kW":8}]}""");
        Saine(pac);
        Assert.DoesNotContain(pac.items, i => i.kind == SymbolKind.vanne3V);
    }
    [Fact] public void PrioriteEcs()
    {
        var s = S(Simple); Saine(s);
        Assert.Contains(s.items, i => i.kind == SymbolKind.vanne2VMot && i.label == "Priorité ECS");
        Assert.Contains(s.items, i => i.kind == SymbolKind.vanne2VMot && i.label == "V2V chauffage");
    }
    [Fact] public void BouclageEcs()
    {
        var s = S("""{"generateurs":[{"type":"chaudiere gaz","kW":60}],"decouplage":"bouteille","circuits":[{"emetteur":"radiateur","nombre":4}],"ecs":{"ballon_L":500,"bouclage":true}}""");
        Saine(s);
        var p = s.items.First(i => i.label == "P bouclage");
        Assert.Contains(s.pipes, x => x.from == p.id && x.fromPort == 1 && s.item(x.to)!.kind == SymbolKind.clapet);
        Assert.Contains(s.items, i => i.label == "TA bouclage");
    }
    [Fact] public void BallonParDepart() { var s = S(Froid); Saine(s); Assert.Equal(2, s.items.Count(i => i.kind == SymbolKind.ballonTampon)); }
    [Fact] public void GroupesPompesIndividuelles() { var s = S(Froid); Assert.Equal(2, s.items.Count(i => i.label.StartsWith("P gf"))); }
    [Fact] public void PacTampon()
    {
        var s = S("""{"generateurs":[{"type":"pompe a chaleur","kW":12}],"circuits":[{"emetteur":"radiateur","nombre":5}]}""");
        Saine(s); Assert.Contains(s.items, i => i.kind == SymbolKind.ballonTampon);
        // Option : tampon 2 piquages en série (il ne découple pas)
        var o = S("""{"generateurs":[{"type":"pompe a chaleur","kW":12}],"decouplage":"tampon 2 piquages","circuits":[{"emetteur":"plancher chauffant"}]}""");
        Saine(o); var t = new Topologie(o);
        Assert.False(t.estDecouplage(o.items.First(i => i.kind == SymbolKind.ballonTampon)));
    }
    [Fact] public void BoisTampon() { var s = S(Buches); Saine(s); Assert.Contains(s.items, i => i.kind == SymbolKind.ballonTampon); Assert.Contains(s.items, i => i.kind == SymbolKind.chaudiereBois && i.info == "bûches"); }
    [Fact] public void CondensationSansProtectionRetour() { var s = S(Condensation); Saine(s); Assert.DoesNotContain(s.items, i => i.label.Contains("anti-retour")); }
    [Fact] public void SolaireSoupape()
    {
        var s = S("""{"generateurs":[],"circuits":[],"ecs":{"ballon_L":300,"solaire_m2":5}}"""); Saine(s);
        var t = new Topologie(s); var cs = s.items.First(i => i.kind == SymbolKind.capteurSolaire);
        Assert.Contains(t.atteints(cs, [0], x => x.kind == SymbolKind.noeud), x => x.kind == SymbolKind.soupape);
        Assert.DoesNotContain(s.items, i => i.kind == SymbolKind.chaudiere);
    }
    [Fact] public void SolairePurgeur()
    {
        var s = S("""{"generateurs":[],"circuits":[],"ecs":{"ballon_L":300,"solaire_m2":5}}""");
        Assert.Contains(s.items, i => i.kind == SymbolKind.purgeur);
        Assert.False(A(s, "ISOLEMENT-EQUIPEMENT"));
    }
    [Fact] public void SolaireAutovidangeable()
    {
        var s = S("""{"ecs":{"ballon_L":300,"solaire_m2":5,"solaire_type":"autovidangeable"}}"""); Saine(s);
        var t = new Topologie(s); var cs = s.items.First(i => i.kind == SymbolKind.capteurSolaire);
        var boucle = t.circuits().First(c => c.Contains(cs.id)).Select(t.item).OfType<SchemaItem>().ToList();
        Assert.DoesNotContain(boucle, i => i.kind is var k && (k == SymbolKind.vase || k == SymbolKind.purgeur || k == SymbolKind.clapet || k == SymbolKind.manometre));
        Assert.Contains(boucle, i => i.kind == SymbolKind.reservoirLiquide);
        Assert.Empty(V(s).Where(c => c.Gravite != Gravite.Conseil && c.Regle != "PUISSANCE-A-CALCULER"));
    }
    [Fact] public void SousStation()
    {
        var s = S(FicheSousStation); Saine(s);
        Assert.Contains(s.items, i => i.label == "V2V primaire");
        Assert.Contains(s.items, i => i.kind == SymbolKind.compteurCalo);
        Assert.Contains(s.items, i => i.kind == SymbolKind.filtre && i.x < 60);
        Assert.Contains(s.pipes, p => p.debitManuel > 0);
    }
    [Fact] public void Vapeur()
    {
        var s = S(FicheVapeur); Saine(s);
        foreach (var k in new[] { SymbolKind.chaudiereVapeur, SymbolKind.bache, SymbolKind.potPurge, SymbolKind.purgeurVapeur, SymbolKind.detendeurVapeur, SymbolKind.pompeRelevage })
            Assert.Contains(s.items, i => i.kind == k);
        Assert.Contains(s.pipes, p => p.role == PipeRole.vapeur);
        Assert.Contains(s.pipes, p => p.role == PipeRole.condensats);
        Assert.All(s.pipes.Where(p => p.role == PipeRole.vapeur), p => Assert.Equal("à calculer", p.dn));
    }
}
