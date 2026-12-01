// Rangement des plans : Hydraulique (eau chaude / eau glacée / mixte), Frigo.
using Virex.Core;
using Xunit;
using static Virex.Core.PidGen;

public class RubriquesTests
{
    static string R(string texte) => Rubriques.de(SchemaGenerator.generer(texte).Item1);

    [Fact]
    public void RangeLesPlans()
    {
        Assert.Equal(Rubriques.eauChaude, R("Chaudière gaz 24 kW, 2 circuits radiateurs, ballon ECS"));
        Assert.Equal(Rubriques.frigo, R("Chambre froide positive 6 kW au R32"));
        var glacee = SchemaGenerator.generer("Groupe froid 50 kW, 2 CTA").Item1;
        Assert.Contains(Rubriques.de(glacee), new[] { Rubriques.eauGlacee, Rubriques.mixte });
        Assert.True(Rubriques.filtre(glacee, Rubriques.eauGlacee));
        Assert.False(Rubriques.filtre(SchemaGenerator.generer("Chambre froide positive 6 kW au R32").Item1, "tous"));
    }
}
