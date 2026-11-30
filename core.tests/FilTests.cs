// Fil d'un plan : une demande ne change que ce qu'elle dit ; rien n'est retiré sans qu'on le demande.
using System.Text.Json.Nodes;
using Virex.Core;
using Xunit;

public class FilTests
{
    static JsonObject J(string s) => (JsonObject)JsonNode.Parse(s)!;
    static readonly JsonObject Fiche = J("""
        {"generateurs":[{"type":"chaudiere gaz","kW":60}],"decouplage":"bouteille",
         "circuits":[{"nom":"Radiateurs RDC","emetteur":"radiateur","nombre":8},{"nom":"Plancher étage","emetteur":"plancher chauffant","nombre":1}],
         "ecs":{"ballon_L":300}}
        """);
    static string[] Noms(JsonObject f) => ((JsonArray)f["circuits"]!).Select(c => c!["nom"]!.GetValue<string>()).ToArray();

    [Fact]
    public void AjouterNeToucheARienDAutre()
    {
        var (f, ch) = Fil.appliquer(Fiche, J("""{"ajouter_circuits":[{"nom":"Radiateurs combles","emetteur":"radiateur","nombre":3}]}"""), "ajoute 3 radiateurs dans les combles");
        Assert.Equal(new[] { "Radiateurs RDC", "Plancher étage", "Radiateurs combles" }, Noms(f));
        Assert.Equal("bouteille", f["decouplage"]!.GetValue<string>());
        Assert.Equal(300, f["ecs"]!["ballon_L"]!.GetValue<int>());
        Assert.Single(ch, c => c.StartsWith("Ajouté"));
        Assert.Equal(2, Noms(Fiche).Length);   // la fiche d'origine n'a pas bougé (étape précédente gardée)
    }

    [Fact]
    public void UneFicheEntiereNeSertQuAAjouter()
    {
        // Le petit modèle refait tout et oublie le plancher : le plancher est gardé
        var (f, ch) = Fil.appliquer(Fiche, J("""{"generateurs":[{"type":"chaudiere gaz","kW":60}],"circuits":[{"nom":"Radiateurs RDC","emetteur":"radiateur","nombre":8},{"nom":"Ventilo bureau","emetteur":"ventilo","nombre":2}]}"""), "ajoute 2 ventilos au bureau");
        Assert.Equal(new[] { "Radiateurs RDC", "Plancher étage", "Ventilo bureau" }, Noms(f));
        Assert.DoesNotContain(ch, c => c.StartsWith("Retiré"));
    }

    [Fact]
    public void RetirerSeulementSiOnLeDemande()
    {
        var change = J("""{"retirer_circuits":["Plancher étage"]}""");
        Assert.Throws<MoteurIA.Erreur>(() => Fil.appliquer(Fiche, change, "mets un ballon de 500 L"));   // rien d'autre : refusé, rien ne change
        var (f, ch) = Fil.appliquer(Fiche, change, "retire le plancher de l'étage");
        Assert.Equal(new[] { "Radiateurs RDC" }, Noms(f));
        Assert.Single(ch, c => c.StartsWith("Retiré"));
    }

    [Fact]
    public void ModifierUnCircuitEtLeReste()
    {
        var (f, ch) = Fil.appliquer(Fiche, J("""{"modifier_circuits":[{"nom":"Radiateurs RDC","nombre":10}],"modifier":{"ecs":{"bouclage":true}}}"""), "10 radiateurs au RDC et un bouclage");
        Assert.Equal(10, f["circuits"]![0]!["nombre"]!.GetValue<int>());
        Assert.Equal(300, f["ecs"]!["ballon_L"]!.GetValue<int>());                 // le ballon reste
        Assert.True(f["ecs"]!["bouclage"]!.GetValue<bool>());
        Assert.Equal(2, ch.Count);
    }

    [Fact]
    public void RecomposerDepuisLaFicheModifiee()
    {
        var (f, _) = Fil.appliquer(Fiche, J("""{"ajouter_circuits":[{"nom":"Radiateurs combles","emetteur":"radiateur","nombre":3}]}"""), "ajoute");
        var (s, _) = PidCompose.composer(PidCompose.lire(f), "Essai");
        var (s0, _) = PidCompose.composer(PidCompose.lire(Fiche), "Essai");
        Assert.True(s.items.Count > s0.items.Count);
    }

    [Fact]
    public void SansFicheLeTexteSAccumule()
    {
        var r = Fil.parTexte(["Chambre froide positive 6 kW au R32", "ajoute une chambre froide négative 4 kW"], "Essai");
        Assert.Null(r.fiche);
        Assert.NotEmpty(r.schema.items);
        Assert.Contains("ajoute une chambre froide négative", r.changements[0]);
    }
}

public class FilRecopieTests
{
    [Fact]
    public void LExempleRecopieNeModifieRien()
    {
        var fiche = (System.Text.Json.Nodes.JsonObject)System.Text.Json.Nodes.JsonNode.Parse("""{"circuits":[{"nom":"Circuit 1","emetteur":"radiateur","nombre":1}]}""")!;
        var c = (System.Text.Json.Nodes.JsonObject)System.Text.Json.Nodes.JsonNode.Parse("""{"modifier_circuits":[{"nom":"Circuit 1","champ":"nombre"}]}""")!;
        Assert.Throws<Virex.Core.MoteurIA.Erreur>(() => Virex.Core.Fil.appliquer(fiche, c, "10 radiateurs"));
    }
}

public class FilChaqueTests
{
    [Fact]
    public void LesDeuxCircuitsSontModifies()
    {
        var fiche = (System.Text.Json.Nodes.JsonObject)System.Text.Json.Nodes.JsonNode.Parse("""{"circuits":[{"nom":"Circuit 1","emetteur":"radiateur","nombre":1},{"nom":"Circuit 2","emetteur":"radiateur","nombre":1},{"nom":"Plancher","emetteur":"plancher chauffant","nombre":1}]}""")!;
        var c = (System.Text.Json.Nodes.JsonObject)System.Text.Json.Nodes.JsonNode.Parse("""{"modifier_circuits":[{"nom":"Circuit 1","nombre":10}]}""")!;
        var (f, ch) = Virex.Core.Fil.appliquer(fiche, c, "les 2 circuits radiateurs à 10 radiateurs");
        Assert.Equal(new[] { 10, 10, 1 }, ((System.Text.Json.Nodes.JsonArray)f["circuits"]!).Select(x => x!["nombre"]!.GetValue<int>()));
        Assert.Equal(2, ch.Count);
    }
}

public class FilSansFicheTests
{
    [Fact]
    public void LaFicheDeDepartDecritLePlanAffiche()
    {
        var f = Virex.Core.Fil.ficheDepuisTexte("Chaudière gaz 24 kW, 2 circuits radiateurs, 1 circuit plancher chauffant, ballon ECS")!;
        var c = (System.Text.Json.Nodes.JsonArray)f["circuits"]!;
        Assert.Equal(2, c.Count(x => x!["emetteur"]!.GetValue<string>() == "radiateur"));
        Assert.Single(c, x => x!["emetteur"]!.GetValue<string>() == "plancher chauffant");
        Assert.NotNull(f["ecs"]);
        Assert.Null(Virex.Core.Fil.ficheDepuisTexte("Chambre froide positive 6 kW au R32"));   // le froid se modifie par le texte
    }

    [Fact]
    public void SansIALeTexteIncomprisEstRefuse()
    {
        string t = "Chaudière gaz 24 kW, 2 circuits radiateurs, 1 circuit plancher chauffant, ballon ECS";
        var avant = Virex.Core.PidGen.SchemaGenerator.generer(t, "Essai").Item1;
        Assert.Throws<Virex.Core.MoteurIA.Erreur>(() => Virex.Core.Fil.parTexte([t, "fait"], "Essai", avant));
    }
}
