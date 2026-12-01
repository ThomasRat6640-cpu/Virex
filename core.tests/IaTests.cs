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
        Assert.DoesNotContain("Disconnecteur :", froid);   // le rôle des organes ne va qu'à l'assistant et à la conversation
        Assert.DoesNotContain(Virex.Core.Hydro.Domaine.Pac, SavoirHydro.domaines("quelle capacité et quel impact"));   // « pac » est un mot, pas un bout de mot
        Assert.Contains(Virex.Core.Hydro.Domaine.Pac, SavoirHydro.domaines("PAC air/eau 12 kW"));
    }

    /// Les 10 questions types de l'accueil (mesurées avec `Virex --ia`, voir collab/thomas/CONVERSATIONS.md) : chacune reçoit le rôle
    /// de l'organe qu'elle nomme, en tête ; le nom le plus précis gagne (« purgeur vapeur » n'apporte pas le purgeur d'air).
    [Theory]
    [InlineData("à quoi sert une bouteille de découplage", "ROLE-BOUTEILLE", "")]
    [InlineData("à quoi sert un vase d'expansion", "ROLE-VASE", "")]
    [InlineData("à quoi sert une soupape de sécurité", "ROLE-SOUPAPE", "ROLE-SOUPAPE-DIFFERENTIELLE")]
    [InlineData("à quoi sert une soupape différentielle", "ROLE-SOUPAPE-DIFFERENTIELLE", "ROLE-SOUPAPE")]
    [InlineData("à quoi sert une vanne 3 voies", "ROLE-V3V", "")]
    [InlineData("à quoi sert un clapet anti-retour", "ROLE-CLAPET", "")]
    [InlineData("pourquoi mettre un ballon tampon sur une pompe à chaleur", "ROLE-TAMPON-PAC", "")]
    [InlineData("à quoi sert un désemboueur", "ROLE-DESEMBOUEUR", "")]
    [InlineData("à quoi sert un disconnecteur", "ROLE-DISCONNECTEUR", "")]
    [InlineData("à quoi sert un purgeur vapeur", "ROLE-PURGEUR-VAPEUR", "ROLE-PURGEUR-AIR")]
    [InlineData("pourquoi le débit primaire doit être plus grand que le débit secondaire", "ROLE-DEBIT-PRIMAIRE", "")]
    [InlineData("pourquoi faut-il plus de débit au primaire qu'au secondaire", "ROLE-DEBIT-PRIMAIRE", "")]
    public void RoleDesOrganes(string question, string attendu, string absent)
    {
        var roles = SavoirHydro.roles(question).Select(r => r.Id).ToList();
        Assert.Equal(attendu, roles.FirstOrDefault());
        if (absent != "") Assert.DoesNotContain(absent, roles);
        Assert.True(roles.Count <= 6);
        var message = Ia.questionAvecSavoir(question);
        Assert.StartsWith(question, message);   // la question d'abord, puis le savoir ; la consigne, elle, ne change pas (cache du moteur)
        Assert.Contains(Virex.Core.Hydro.Regles.get(attendu).Enonce, message);
    }

    /// Une question hors hydraulique ne reçoit aucun savoir ; une question de suite reprend celui du message d'avant.
    /// Aucun rôle ne porte de chiffre de dimensionnement : un chiffre se calcule.
    [Fact]
    public void SavoirSeulementSiUtile()
    {
        Assert.Equal("", SavoirHydro.pourQuestion("quelle section de câble pour 32 A sur 25 m"));
        Assert.Equal("bonjour", Ia.questionAvecSavoir("bonjour"));
        var suite = Ia.questionAvecSavoir("et pourquoi on le met là ?", [("user", "à quoi sert un disconnecteur"), ("assistant", "…")]);
        Assert.StartsWith("et pourquoi on le met là ?", suite);
        Assert.Contains(Virex.Core.Hydro.Regles.get("ROLE-DISCONNECTEUR").Enonce, suite);
        foreach (var r in Virex.Core.Hydro.Regles.toutes.Where(r => r.Nature == Virex.Core.Hydro.Nature.Role))
            Assert.DoesNotMatch(@"\d\s*(kW|W|bar|°C|%|L|m3|m³|kPa|mm)\b", r.Enonce);
    }
}
