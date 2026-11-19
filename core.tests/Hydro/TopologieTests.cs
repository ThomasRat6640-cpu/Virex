// Modèle topologique : fonctions des organes, circuits séparés par les groupes de raccords, série ou dérivation, branches mortes.
using Virex.Core;
using Virex.Core.Hydro;
using Xunit;
using static Outils;

public class TopologieTests
{
    [Fact]
    public void FonctionsDesOrganes()
    {
        Assert.Equal(Fonction.Isolement, Topologie.fonction(new SchemaItem(SymbolKind.vanne, 0, 0)));
        Assert.Equal(Fonction.Securite, Topologie.fonction(new SchemaItem(SymbolKind.soupape, 0, 0)));
        Assert.Equal(Fonction.Vidange, Topologie.fonction(new SchemaItem(SymbolKind.vanneNF, 0, 0, label: "Vidange")));
        Assert.Equal(Fonction.Remplissage, Topologie.fonction(new SchemaItem(SymbolKind.vanneNF, 0, 0, label: "Remplissage")));
        Assert.Equal(Fonction.Production, Topologie.fonction(new SchemaItem(SymbolKind.chaudiereBois, 0, 0)));
        Assert.True(Topologie.estGenerateur(new SchemaItem(SymbolKind.echangeur, 0, 0, info: "sous-station")));
        Assert.False(Topologie.estGenerateur(new SchemaItem(SymbolKind.echangeur, 0, 0, info: "vapeur/eau")));
    }

    [Fact]
    public void LeBallonSepareLeSanitaireDuChauffage()
    {
        var s = S(Simple); var t = new Topologie(s);
        var circuits = t.circuits();
        var ballon = s.items.First(i => i.kind == SymbolKind.ballon);
        var chaudiere = s.items.First(i => i.kind == SymbolKind.chaudiere);
        var gs = s.items.First(i => i.kind == SymbolKind.groupeSecu);
        Assert.Contains(circuits, c => c.Contains(ballon.id) && c.Contains(chaudiere.id) && !c.Contains(gs.id));
        Assert.Contains(circuits, c => c.Contains(ballon.id) && c.Contains(gs.id) && !c.Contains(chaudiere.id));
    }

    /// Un ballon à deux piquages en série sur le départ ajoute du volume ; un ballon raccordé par 4 piquages découple.
    [Fact]
    public void SerieOuDerivation()
    {
        var serie = S("""{"generateurs":[{"type":"pompe a chaleur","kW":10}],"decouplage":"tampon 2 piquages","circuits":[{"emetteur":"plancher chauffant"}]}""");
        var t1 = new Topologie(serie); var b1 = serie.items.First(i => i.kind == SymbolKind.ballonTampon);
        Assert.True(t1.enSerie(b1));
        Assert.False(t1.estDecouplage(b1));
        var quatre = S(Tampon);
        var t2 = new Topologie(quatre); var b2 = quatre.items.First(i => i.kind == SymbolKind.ballonTampon);
        Assert.True(t2.estDecouplage(b2));
    }

    [Fact]
    public void BranchesMortes()
    {
        var s = S(Simple); var t = new Topologie(s);
        // Le té du vase : vase, purge et remplissage sont des branches mortes ; le té n'est donc pas un vrai té de circuit
        var vase = s.items.First(i => i.kind == SymbolKind.vase);
        var te = t.atteints(vase, [0], x => x.kind == SymbolKind.noeud || Topologie.condamnee(x)).First(x => x.kind == SymbolKind.noeud && t.liaisons(x).Count(l => l.pipe.role == PipeRole.retour) >= 2 && t.liaisons(x).Any(l => l.pipe.role == PipeRole.ef));
        var principal = t.liaisons(te).First(l => l.pipe.role == PipeRole.retour && !t.brancheMorte(te, l.pipe));
        Assert.False(t.vraiTe(te, principal.pipe));
    }
}
