// IA embarquée (core/Ia.cs) : lecture des réponses, sans lancer le modèle.
using Virex.Core;
using Xunit;

public class IaTests
{
    [Fact]
    public void ReponseDeLAssistant()
    {
        var r = Ia.lireReponse("""{"reponse":"Le vase absorbe la dilatation.","calculateurs":["chauf.vase-expansion","inconnu","sol.vase"],"schema":""}""");
        Assert.Equal("Le vase absorbe la dilatation.", r.texte);
        Assert.Equal(["chauf.vase-expansion", "sol.vase"], r.calculateurs);   // les identifiants inventés sont écartés
    }

    [Fact]
    public void LectureDUnPlanNettoyee()
    {
        var l = Ia.decouper("production : « chaudière gaz 24 kW » ; émetteurs : « 4 radiateurs » ; À vérifier : vanne cadenassée, À vérifier : texte illisible");
        Assert.Equal("chaudière gaz 24 kW, 4 radiateurs", l.description);
        Assert.Equal(2, l.aVerifier.Count);
    }

    [Fact]
    public void LaConsigneNeCiteQueLeCatalogue()
    {
        Assert.Contains("chauf.vase-expansion", Ia.consigneAssistant);
        Assert.DoesNotContain("beton.", Ia.consigneAssistant);
    }

    [Fact]
    public void SansDossierIaUneErreurClaire()
    {
        if (MoteurIA.disponible()) return;   // poste de développement avec le dossier ia : rien à vérifier ici
        var e = Assert.Throws<MoteurIA.Erreur>(() => Ia.assistant("bonjour"));
        Assert.Contains("ia", e.Message);
    }

    [Fact]
    public void CatalogueDeLEnergie()
    {
        // L'app ne garde que le métier de l'énergie : plus de structure ni de second œuvre.
        // L'acoustique reste, rangée dans « Isolation » (bruit des installations, parois).
        Assert.DoesNotContain(Catalog.all, c => c.id.StartsWith("beton.") || c.id.StartsWith("esc.") || c.id.StartsWith("reno.") || c.id.StartsWith("meca."));
        Assert.All(Catalog.all.Where(c => c.id.StartsWith("acou.")), c => Assert.Equal("isolation", c.category.id));
        Assert.Contains(Catalog.all, c => c.id == "ab.ombriere-pv" && c.category.id == "eclairage");
        Assert.Equal(65, Catalog.all.Count);
    }
}

public class SavoirTests
{
    /// Le savoir donné à l'IA reste court et suit le domaine de la demande.
    [Fact]
    public void SavoirParDomaine()
    {
        Assert.Contains(Virex.Core.Hydro.Domaine.EauGlacee, SavoirHydro.domaines("2 GF de 400 kW et un tunnel"));
        Assert.Contains(Virex.Core.Hydro.Domaine.Vapeur, SavoirHydro.domaines("chaudière vapeur et retour des condensats"));
        var froid = PidCompose.consignePour("2 groupes froids, 3 CTA");
        Assert.Contains("GF", froid);
        Assert.DoesNotContain("Bûches, plaquettes", froid);
        var bois = PidCompose.consignePour("chaudière à bûches 30 kW");
        Assert.Contains("Bûches, plaquettes", bois);
        Assert.True(froid.Length < 9000, $"consigne trop longue : {froid.Length} caractères");
        Assert.Contains("non dit", PidCompose.consigneFiche);
    }
}
