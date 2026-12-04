using System.Text.Json.Nodes;
using Xunit;

namespace Virex.Core.Tests;

// Échange d'affaire v1 (L03) : aller-retour sans perte, refus motivés, champ inconnu ignoré. Données fictives.
public class EchangeTests
{
    static readonly byte[] PdfA = System.Text.Encoding.UTF8.GetBytes("%PDF témoin : note A");
    static readonly byte[] PdfB = System.Text.Encoding.UTF8.GetBytes("%PDF témoin : note B");

    static readonly string PidTemoin = $"{{\"name\":\"Plan\",\"items\":[{{\"kind\":\"{SymbolKind.allCases[0].rawValue}\",\"x\":0,\"y\":0}}],\"pipes\":[]}}";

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
        Plans = [new() { Id = "44444444-4444-4444-4444-444444444444", Titre = "Plan chaufferie", Texte = "chaudière gaz 24 kW", Pid = PidTemoin,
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

    static JsonObject Calcul0(JsonObject o) => (JsonObject)((JsonArray)o["calculs"]!)[0]!;
    static JsonObject Plan0(JsonObject o) => (JsonObject)((JsonArray)o["plans"]!)[0]!;

    [Fact]
    public void IdentifiantNonUuidOuDoublonDeCasseRefuse()
    {
        Assert.Contains("UUID attendu", Echange.Lire(Modifier(o => ((JsonObject)o["projet"]!)["id"] = "affaire-1")).Erreur);
        Assert.Contains("UUID attendu", Echange.Lire(Modifier(o => Calcul0(o)["id"] = "x")).Erreur);
        Assert.Contains("UUID attendu", Echange.Lire(Modifier(o => Plan0(o)["id"] = "plan")).Erreur);
        // Même UUID, casse différente (Mac écrit en majuscules, Windows en minuscules) : c'est un doublon
        Assert.Contains("en double", Echange.Lire(Modifier(o => { ((JsonObject)o["projet"]!)["id"] = "AAAAAAAA-0000-0000-0000-000000000000"; Plan0(o)["id"] = "aaaaaaaa-0000-0000-0000-000000000000"; })).Erreur);
        // Un UUID en majuscules est accepté et gardé tel quel
        var (a, err) = Echange.Lire(Modifier(o => ((JsonObject)o["projet"]!)["id"] = "ABCDEF12-0000-0000-0000-000000000000"));
        Assert.Null(err); Assert.Equal("ABCDEF12-0000-0000-0000-000000000000", a!.Projet.Id);
    }

    [Theory]
    [InlineData(" AAAAAAAA-0000-0000-0000-000000000000")] [InlineData("AAAAAAAA-0000-0000-0000-000000000000 ")] [InlineData("{AAAAAAAA-0000-0000-0000-000000000000}")] [InlineData("AAAAAAAA000000000000000000000000")] [InlineData("(AAAAAAAA-0000-0000-0000-000000000000)")]
    public void UuidNonCanoniqueRefuse(string id)
    {
        Assert.Contains("UUID attendu", Echange.Lire(Modifier(o => ((JsonObject)o["projet"]!)["id"] = id)).Erreur);
    }

    [Theory]
    [InlineData("\"version\": 1,", "\"version\": 1, \"version\": 2,")]
    [InlineData("\"nom\": ", "\"nom\": \"autre\", \"nom\": ")]
    [InlineData("\"indice\": \"B\",", "\"indice\": \"B\", \"indice\": \"Z\",")]
    public void CleRepeteeRefusee(string avant, string apres)
    {
        var t = Echange.Ecrire(Fictive());
        Assert.Contains(avant, t);
        var i = t.IndexOf(avant, StringComparison.Ordinal);
        var (a, err) = Echange.Lire(t[..i] + apres + t[(i + avant.Length)..]);
        Assert.Null(a); Assert.Contains("répétée", err);
        var api = Api.call(new JsonObject { ["op"] = "echange.lire", ["texte"] = t[..i] + apres + t[(i + avant.Length)..] }.ToJsonString());
        Assert.Contains("erreur", api);
    }

    [Theory]
    [InlineData("nom-nombre")] [InlineData("titre-liste")] [InlineData("valeur-deux-champs")] [InlineData("valeur-vide")] [InlineData("n-texte")]
    [InlineData("b-texte")] [InlineData("s-nombre")] [InlineData("principal-texte")] [InlineData("lieu-texte")] [InlineData("lon-absent")] [InlineData("lat-texte")]
    [InlineData("date-nombre")] [InlineData("version-texte")] [InlineData("logo-nombre")]
    public void TypeInvalideRefuse(string cas)
    {
        var t = Modifier(o =>
        {
            var p = (JsonObject)o["projet"]!; var c = Calcul0(o); var v = (JsonObject)c["valeurs"]!;
            var e = (JsonObject)((JsonArray)c["emissions"]!)[0]!; var r = (JsonObject)((JsonArray)e["resultats"]!)[0]!; var l = (JsonObject)p["lieu"]!;
            switch (cas)
            {
                case "nom-nombre": p["nom"] = 12; break;
                case "titre-liste": c["titre"] = new JsonArray(); break;
                case "valeur-deux-champs": v["v"] = new JsonObject { ["n"] = 1, ["s"] = "1" }; break;
                case "valeur-vide": v["v"] = new JsonObject(); break;
                case "n-texte": v["v"] = new JsonObject { ["n"] = "220" }; break;
                case "b-texte": v["ok"] = new JsonObject { ["b"] = "true" }; break;
                case "s-nombre": v["note"] = new JsonObject { ["s"] = 3 }; break;
                case "principal-texte": r["principal"] = "oui"; break;
                case "lieu-texte": p["lieu"] = "Paris"; break;
                case "lon-absent": l.Remove("lon"); break;
                case "lat-texte": l["lat"] = "48.85"; break;
                case "date-nombre": c["date"] = 20260502; break;
                case "version-texte": o["version"] = "1"; break;
                case "logo-nombre": p["logo"] = 5; break;
            }
        });
        var (a, err) = Echange.Lire(t);
        Assert.Null(a); Assert.NotNull(err);
    }

    [Fact]
    public void NombreNonFiniRefuse()
    {
        // JSON n'écrit pas NaN ni l'infini : un nombre hors des doubles (1e400) se lit comme l'infini et doit être refusé
        var t = Modifier(o => Calcul0(o)["valeurs"]!["v"] = new JsonObject { ["n"] = 0 }).Replace("\"n\": 0", "\"n\": 1e400").Replace("\"n\":0", "\"n\":1e400");
        Assert.Contains("1e400", t);
        Assert.Contains("nombre fini", Echange.Lire(t).Erreur);
    }

    [Theory]
    [InlineData("pas du JSON")] [InlineData("[]")] [InlineData("{\"name\":\"P\"}")] [InlineData("{\"items\":[],\"pipes\":{}}")]
    [InlineData("{\"items\":[{\"kind\":\"inconnu\"}],\"pipes\":[]}")] [InlineData("{\"items\":[3],\"pipes\":[]}")] [InlineData("{\"items\":[],\"pipes\":[1]}")] [InlineData("")]
    public void PlanIllisibleRefuse(string pid)
    {
        var (a, err) = Echange.Lire(Modifier(o => Plan0(o)["pid"] = pid));
        Assert.Null(a); Assert.Contains("plan « Plan chaufferie »", err);
    }

    [Fact]
    public void CleRepeteeDansLePlanRefusee()
    {
        var (a, err) = Echange.Lire(Modifier(o => Plan0(o)["pid"] = "{\"items\":[],\"pipes\":[],\"name\":\"A\",\"name\":\"B\"}"));
        Assert.Null(a); Assert.Contains("répétée", err); Assert.Contains("schéma", err);
    }

    [Fact]
    public void PlanValideGardeSonTexte()
    {
        var pid = "{ \"name\" : \"Plan\", \"items\" : [], \"pipes\" : [], \"champInconnu\" : 1 }";
        var (a, err) = Echange.Lire(Modifier(o => Plan0(o)["pid"] = pid));
        Assert.Null(err); Assert.Equal(pid, a!.Plans[0].Pid);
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
