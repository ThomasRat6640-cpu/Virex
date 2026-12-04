using System.Text.Json.Nodes;
using Xunit;

namespace Virex.Core.Tests;

// Échange d'affaire v1 (L03) : aller-retour sans perte, refus motivés, champ inconnu ignoré. Données fictives.
public class EchangeTests
{
    static readonly byte[] PdfA = System.Text.Encoding.UTF8.GetBytes("%PDF témoin : note A");
    static readonly byte[] PdfB = System.Text.Encoding.UTF8.GetBytes("%PDF témoin : note B");

    static Echange.Affaire Fictive() => new()
    {
        Application = "essai", ExporteLe = new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero),
        Projet = new()
        {
            Id = "11111111-1111-1111-1111-111111111111", Nom = "Chaufferie collège (fictive)", Societe = "Client d'essai", Site = "Ville d'essai",
            Cree = new DateTimeOffset(2026, 5, 1, 8, 0, 0, TimeSpan.Zero), Logo = [0x89, 0x50, 0x4E, 0x47, 1, 2, 3],
            Lieu = new() { Libelle = "Lieu d'essai", Lon = 2.35, Lat = 48.85, Pays = "FR", Departement = "75" },
        },
        Calculs =
        [
            new()
            {
                Id = "22222222-2222-2222-2222-222222222222", Calculateur = "chauf.vase-expansion", Titre = "Vase", Indice = "B",
                Valeurs = new() { ["v"] = new() { N = 220 }, ["note"] = new() { S = "texte, « guillemets »" }, ["ok"] = new() { B = true } },
                Date = new DateTimeOffset(2026, 5, 2, 8, 0, 0, 123, TimeSpan.Zero), Observations = "essai",
                Emissions =
                [
                    new() { Date = new DateTimeOffset(2026, 5, 2, 9, 0, 0, TimeSpan.Zero), Indice = "A", Objet = "Vase", Statut = "conforme", Version = "1.2",
                            Empreinte = Echange.Empreinte(PdfA), Pdf = PdfA, Resultats = [new() { Libelle = "Volume", Valeur = "18", Unite = "L", Principal = true }],
                            Saisies = new() { ["v"] = new() { N = 120 } }, Commentaire = "" },
                    new() { Date = new DateTimeOffset(2026, 5, 3, 9, 0, 0, TimeSpan.Zero), Indice = "B", Objet = "Vase", Statut = "conforme", Version = "1.2",
                            Empreinte = Echange.Empreinte(PdfB), Pdf = PdfB, Resultats = [new() { Libelle = "Volume", Valeur = "25", Unite = "L" }] },
                ],
            },
            new() { Id = "33333333-3333-3333-3333-333333333333", Calculateur = "chauf.vase-expansion", Titre = "Vase (variante)", Indice = "A",
                    Date = new DateTimeOffset(2026, 5, 4, 8, 0, 0, TimeSpan.Zero) },
        ],
        Plans = [new() { Id = "44444444-4444-4444-4444-444444444444", Titre = "Plan chaufferie", Texte = "chaudière gaz 24 kW", Pid = "{\"name\":\"Plan\",\"items\":[]}",
                         Date = new DateTimeOffset(2026, 5, 5, 8, 0, 0, TimeSpan.Zero) }],
    };

    [Fact]
    public void AllerRetourSansPerte()
    {
        var texte = Echange.Ecrire(Fictive());
        var (a, err) = Echange.Lire(texte);
        Assert.Null(err);
        Assert.Equal(texte, Echange.Ecrire(a!));   // relu puis réécrit : octet pour octet
        Assert.Equal(PdfA, a!.Calculs[0].Emissions[0].Pdf);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 1, 2, 3 }, a.Projet.Logo);
        Assert.Equal(220, a.Calculs[0].Valeurs["v"].N);
        Assert.Equal(123, a.Calculs[0].Date.Millisecond);
        Assert.Equal(["A", "B"], a.Calculs[0].Emissions.Select(e => e.Indice));
    }

    static string Modifier(Action<JsonObject> f) { var o = Echange.EnJson(Fictive()); f(o); return o.ToJsonString(); }

    [Fact]
    public void VersionFutureRefusee()
    {
        var (a, err) = Echange.Lire(Modifier(o => o["version"] = 2));
        Assert.Null(a);
        Assert.Contains("version plus récente", err);
    }

    [Fact]
    public void ChampInconnuIgnore()
    {
        var (a, err) = Echange.Lire(Modifier(o => { o["futur"] = new JsonObject { ["x"] = 1 }; ((JsonObject)o["projet"]!)["autre"] = "y"; }));
        Assert.Null(err);
        Assert.Equal(Echange.Ecrire(Fictive()), Echange.Ecrire(a!));
    }

    [Fact]
    public void PdfAltereRefuse()
    {
        var (a, err) = Echange.Lire(Modifier(o => ((JsonObject)((JsonArray)((JsonObject)((JsonArray)o["calculs"]!)[0]!)["emissions"]!)[1]!)["pdf"] = Convert.ToBase64String(PdfA)));
        Assert.Null(a);
        Assert.Contains("empreinte", err);
    }

    [Theory]
    [InlineData("{}", "pas une affaire Virex")]
    [InlineData("pas du json", "pas un JSON lisible")]
    [InlineData("[1]", "pas un objet JSON")]
    public void FichierEtrangerRefuse(string texte, string motif)
    {
        var (a, err) = Echange.Lire(texte);
        Assert.Null(a);
        Assert.Contains(motif, err);
    }

    [Fact]
    public void IdentifiantEnDoubleOuManquantRefuse()
    {
        Assert.Contains("en double", Echange.Lire(Modifier(o => ((JsonObject)((JsonArray)o["calculs"]!)[1]!)["id"] = "22222222-2222-2222-2222-222222222222")).Erreur);
        Assert.Contains("« id » manquant", Echange.Lire(Modifier(o => ((JsonObject)o["projet"]!).Remove("id"))).Erreur);
    }

    [Fact]
    public void ApiLireEtEcrire()
    {
        var texte = Echange.Ecrire(Fictive());
        var lu = JsonNode.Parse(Api.call(new JsonObject { ["op"] = "echange.lire", ["texte"] = texte }.ToJsonString()))!;
        Assert.Equal(texte, JsonNode.Parse(Api.call(new JsonObject { ["op"] = "echange.ecrire", ["affaire"] = lu["affaire"]!.DeepClone() }.ToJsonString()))!["texte"]!.GetValue<string>());
        var refus = JsonNode.Parse(Api.call(new JsonObject { ["op"] = "echange.lire", ["texte"] = Modifier(o => o["version"] = 9) }.ToJsonString()))!;
        Assert.Contains("version plus récente", refus["erreur"]!.GetValue<string>());
    }
}
