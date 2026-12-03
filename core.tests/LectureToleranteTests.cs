using System.Text.Json;
using System.Text.Json.Nodes;
using Virex.Core.Magasin;
using Xunit;

namespace Virex.Core.Tests;

// Classes d'essai construites comme le magasin Windows (propriétés publiques, listes, valeurs par défaut).
public sealed class DonneesEssai
{
    public List<AffaireEssai> Projects { get; set; } = [];
    public List<string> Favoris { get; set; } = [];
    public ProfilEssai Profil { get; set; } = new();
    public ProfilEssai? Option { get; set; }
}
public sealed class AffaireEssai
{
    public string Id { get; set; } = "";
    public string Nom { get; set; } = "";
    public int Version { get; set; }
    public List<CalculEssai> Calculs { get; set; } = [];
    public Dictionary<string, CalculEssai> Valeurs { get; set; } = new();
}
public sealed class CalculEssai { public string Id { get; set; } = ""; public double Valeur { get; set; } }
public sealed class ProfilEssai { public string Prenom { get; set; } = ""; }

public class LectureToleranteTests
{
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    static Lecture<DonneesEssai>? Lire(string json) => LectureTolerante.Lire<DonneesEssai>(json, Options, "Projects");

    const string Fichier = """
    {
      "Projects": [
        { "Id": "a", "Nom": "Affaire saine", "Version": 2, "Couleur": "rouge",
          "Calculs": [ { "Id": "c1", "Valeur": 13.6, "Unite": "kW" } ] },
        { "Id": "b", "Nom": "Affaire abîmée", "Version": "pas un nombre" },
        { "Id": "c", "Nom": "Troisième", "Version": 1 }
      ],
      "Favoris": ["chauf.vase-expansion"],
      "Profil": { "Prenom": "Essai", "Signature": "ajoutée par une version plus récente" },
      "Futur": { "Option": true }
    }
    """;

    [Fact]
    public void Un_element_illisible_est_isole_les_autres_gardent_leur_ordre()
    {
        var l = Lire(Fichier)!;
        Assert.Equal(["Affaire saine", "Troisième"], l.Valeur.Projects.Select(p => p.Nom));
        var r = Assert.Single(l.Rejets);
        Assert.Equal("Projects", r.Collection);
        Assert.Equal(1, r.Position);
        Assert.Contains("Affaire abîmée", r.Json);
        Assert.False(string.IsNullOrEmpty(r.Erreur));
        Assert.False(l.Complete);
    }

    [Fact]
    public void Les_champs_inconnus_survivent_a_l_ecriture_y_compris_dans_les_objets_valides()
    {
        var l = Lire(Fichier)!;
        var ecrit = JsonNode.Parse(LectureTolerante.Ecrire(l.Valeur, l, Options))!;
        Assert.True(ecrit["Futur"]!["Option"]!.GetValue<bool>());                          // racine
        Assert.Equal("ajoutée par une version plus récente", ecrit["Profil"]!["Signature"]!.GetValue<string>());
        Assert.Equal("rouge", ecrit["Projects"]![0]!["Couleur"]!.GetValue<string>());              // élément valide
        Assert.Equal("kW", ecrit["Projects"]![0]!["Calculs"]![0]!["Unite"]!.GetValue<string>());   // objet imbriqué
    }

    [Fact]
    public void Les_rejets_ne_sont_pas_reecrits_dans_le_fichier()
    {
        var l = Lire(Fichier)!;
        var ecrit = LectureTolerante.Ecrire(l.Valeur, l, Options);
        Assert.DoesNotContain("Affaire abîmée", ecrit);
        Assert.Equal(2, JsonNode.Parse(ecrit)!["Projects"]!.AsArray().Count);
        Assert.True(Lire(ecrit)!.Complete);                                                         // pas de nouveau blocage au redémarrage
    }

    [Fact]
    public void Un_objet_modifie_garde_ses_champs_inconnus_un_nouvel_objet_n_en_a_pas()
    {
        var l = Lire(Fichier)!;
        l.Valeur.Projects[0].Nom = "Affaire renommée";
        l.Valeur.Projects.Insert(0, new AffaireEssai { Id = "n", Nom = "Nouvelle" });
        var ecrit = JsonNode.Parse(LectureTolerante.Ecrire(l.Valeur, l, Options))!;
        Assert.Null(ecrit["Projects"]![0]!["Couleur"]);
        Assert.Equal("Affaire renommée", ecrit["Projects"]![1]!["Nom"]!.GetValue<string>());
        Assert.Equal("rouge", ecrit["Projects"]![1]!["Couleur"]!.GetValue<string>());
    }

    [Fact]
    public void Aller_retour_a_l_identique_quand_tout_est_lisible()
    {
        const string propre = """{"Projects":[{"Id":"a","Nom":"A","Version":1,"Calculs":[{"Id":"c","Valeur":2.5}],"Valeurs":{}}],"Favoris":["x"],"Profil":{"Prenom":"P"},"Option":null}""";
        var l = Lire(propre)!;
        Assert.True(l.Complete);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(propre), JsonNode.Parse(LectureTolerante.Ecrire(l.Valeur, l, Options))));
    }

    [Fact]
    public void Ancien_format_les_champs_absents_gardent_leur_valeur_par_defaut()
    {
        var l = Lire("""{"Projects":[{"Id":"a","Nom":"Ancienne"}]}""")!;
        Assert.True(l.Complete);
        Assert.Equal("Ancienne", Assert.Single(l.Valeur.Projects).Nom);
        Assert.Empty(l.Valeur.Favoris);
        Assert.Equal("", l.Valeur.Profil.Prenom);
    }

    [Fact]
    public void Une_propriete_entiere_de_mauvais_type_est_rejetee_sans_toucher_au_reste()
    {
        var l = Lire("""{"Projects":[{"Id":"a","Nom":"A"}],"Favoris":{"pas":"une liste"},"Profil":[1,2]}""")!;
        Assert.Equal(["Favoris", "Profil"], l.Rejets.Select(r => r.Collection).Order());
        Assert.All(l.Rejets, r => Assert.Equal(-1, r.Position));
        Assert.Single(l.Valeur.Projects);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"Projects":null}""")]
    [InlineData("""{"Projects":{"a":1}}""")]
    [InlineData("""[{"Projects":[]}]""")]
    [InlineData("{ pas du JSON")]
    [InlineData("")]
    public void Ce_qui_n_est_pas_un_fichier_de_donnees_est_refuse(string json) => Assert.Null(Lire(json));

    [Fact]
    public void Les_nulls_interdits_sont_rejetes_les_nulls_permis_acceptes()
    {
        var l = Lire("""{"Projects":[null,{"Id":"a","Nom":"A"},{"Id":"b","Nom":"B","Calculs":null}],"Profil":null,"Option":null}""")!;
        Assert.Equal(["A"], l.Valeur.Projects.Select(p => p.Nom));
        Assert.Equal(["Profil", "Projects", "Projects"], l.Rejets.Select(r => r.Collection).Order());
        Assert.Contains(l.Rejets, r => r.Collection == "Projects" && r.Position == 0);
        Assert.Contains(l.Rejets, r => r.Collection == "Projects" && r.Position == 2 && r.Erreur.Contains("Calculs"));
        Assert.NotNull(l.Valeur.Profil);            // la valeur par défaut est gardée
        Assert.Null(l.Valeur.Option);               // null permis : pas un rejet
        Assert.DoesNotContain(l.Rejets, r => r.Collection == "Option");
    }

    [Fact]
    public void Les_champs_inconnus_des_valeurs_d_un_dictionnaire_survivent()
    {
        var l = Lire("""{"Projects":[{"Id":"a","Nom":"A","Valeurs":{"debit":{"Id":"v","Valeur":1.5,"Unite":"m3/h"}}}]}""")!;
        Assert.True(l.Complete);
        var ecrit = JsonNode.Parse(LectureTolerante.Ecrire(l.Valeur, l, Options))!;
        Assert.Equal("m3/h", ecrit["Projects"]![0]!["Valeurs"]!["debit"]!["Unite"]!.GetValue<string>());
    }

    [Fact]
    public void Une_valeur_nulle_dans_un_dictionnaire_rend_l_element_illisible()
    {
        var l = Lire("""{"Projects":[{"Id":"a","Nom":"A","Valeurs":{"debit":null}},{"Id":"b","Nom":"B","Valeurs":{"debit":{"Id":"v","Valeur":1}}}]}""")!;
        Assert.Equal(["B"], l.Valeur.Projects.Select(p => p.Nom));
        var r = Assert.Single(l.Rejets);
        Assert.Equal(0, r.Position);
        Assert.Contains("Valeurs[debit]", r.Erreur);
    }
}
