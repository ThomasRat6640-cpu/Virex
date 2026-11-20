// La base de règles : identifiants uniques, chaque règle a sa source (ou « doctrine Thomas ») et un test qui existe vraiment.
using System.Reflection;
using Virex.Core.Hydro;
using Xunit;
using static Outils;

public class ReglesTests
{
    [Fact]
    public void ChaqueRegleASaSourceEtSonTest()
    {
        Assert.Equal(Regles.toutes.Count, Regles.toutes.Select(r => r.Id).Distinct().Count());
        var asm = typeof(ReglesTests).Assembly;
        foreach (var r in Regles.toutes)
        {
            Assert.False(string.IsNullOrWhiteSpace(r.Enonce), r.Id);
            Assert.True(r.Source.Contains("doctrine Thomas") || r.Source.Contains("décision Thomas") || r.Source.Contains(" p. ") || r.Source.Contains("§") || r.Source.StartsWith("R18") || r.Source.Contains("R18 ("), $"{r.Id} : source sans page ({r.Source})");
            if (r.Origine == Origine.DoctrineThomas) Assert.Contains("Thomas", r.Source);
            var (classe, methode) = (r.Test.Split('.')[0], r.Test.Split('.')[1]);
            var type = asm.GetTypes().FirstOrDefault(t => t.Name == classe);
            Assert.True(type?.GetMethod(methode, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static) != null, $"{r.Id} : test {r.Test} introuvable");
        }
    }

    [Fact]
    public void ChaqueRegleDeControleEstAppliquee()
    {
        // Chaque contrôle se déclenche au moins sur un piège (sauf ceux prouvés autrement : conseils, débit primaire, fiche)
        var testes = Pieges.Select(p => p.regle).ToHashSet();
        foreach (var r in Regles.controles.Where(r => r.Gravite != Gravite.Conseil && r.Id is not ("DECOUPLAGE-DEBIT-PRIMAIRE" or "FICHE-GENERATEUR-DESSINE" or "GRANULES-DECHARGE-THERMIQUE")))
            Assert.Contains(r.Id, testes);
    }

    [Fact]
    public void DivergencesATrancher()
    {
        Assert.NotEmpty(Regles.aTrancher);
        Assert.All(Regles.aTrancher, d => { Assert.NotEmpty(d.Defaut); Assert.NotEmpty(d.Sources); });
    }
}

public class PiegesTests
{
    public static IEnumerable<object[]> Noms => Pieges.Select(p => new object[] { p.nom });

    /// Banc de schémas piégés : le vérificateur détecte 100 % des pièges, et le schéma d'origine ne déclenche pas la règle visée.
    [Theory]
    [MemberData(nameof(Noms))]
    public void LeVerificateurVoitLePiege(string nom)
    {
        var (_, fiche, _, regle) = Pieges.First(p => p.nom == nom);
        Assert.False(A(S(fiche), regle), $"« {nom} » : le schéma d'origine déclenche déjà {regle}");
        Assert.True(A(Piege(nom), regle), $"« {nom} » : {regle} ne se déclenche pas");
    }
}
