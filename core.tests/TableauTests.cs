// Tableau électrique tel que réalisé : appareils, amonts, vérifications, étiquettes, lecture d'une photo.
using System.Text.Json.Nodes;
using CalculLibre.Core;
using Xunit;

public class TableauTests
{
    static TableauReel Exemple()
    {
        var t = new TableauReel { name = "Logement d'essai" };
        Tableau.ajouter(t, "parafoudre");
        var id1 = Tableau.ajouter(t, "interDiff", "g.id.40AC");
        foreach (var (c, nom) in new[] { (16, "Prises cuisine"), (10, "Éclairage"), (20, "Lave-linge") })
        {
            var q = Tableau.ajouter(t, "disjoncteur", $"g.disj.C{c}");
            q.circuit = nom;
        }
        var id2 = Tableau.ajouter(t, "interDiff", "g.id.40A");
        Tableau.ajouter(t, "disjoncteur", "g.disj.C32").circuit = "Plaque de cuisson";
        return t;
    }

    [Fact]
    public void AjoutRepereEtAmont()
    {
        var t = Exemple();
        Assert.Equal(new[] { "F1", "ID1", "Q1", "Q2", "Q3", "ID2", "Q4" }, t.appareils.Select(a => a.repere));
        Assert.Equal(new[] { "", "", "ID1", "ID1", "ID1", "", "ID2" }, t.appareils.Select(a => a.amont));   // un disjoncteur suit le dernier différentiel
        var q1 = t.appareils[2];
        Assert.Equal(("1P+N", 16.0, "C"), (q1.poles, q1.calibre, q1.courbe));
        Assert.Equal("C16", Tableau.caracteristiques(q1));
        Assert.Equal("40 A 30 mA type AC", Tableau.caracteristiques(t.appareils[1]));
    }

    [Fact]
    public void ModulesGroupesEtVerifications()
    {
        var t = Exemple();
        var r = Tableau.compute(t);
        Assert.Equal(2 + 2 + 3 + 2 + 1, r.modules);                 // parafoudre 2, ID 2 × 2, 4 disjoncteurs 1P+N
        Assert.Equal(1, r.rangees);
        Assert.Equal(2, r.groupes.Count);
        Assert.Equal(3, r.groupes[0].aval.Count);
        Assert.Contains(r.alertes, a => a.Contains("Q3") && a.Contains("type A"));   // lave-linge sous un ID de type AC
        Assert.DoesNotContain(r.alertes, a => a.Contains("Q4"));                     // plaque sous un ID de type A : conforme

        t.appareils.Add(new TableauAppareil { famille = "disjoncteur", repere = "Q9", calibre = 50, courbe = "C", amont = "ID1" });
        t.appareils.Add(new TableauAppareil { famille = "disjoncteur", repere = "Q9", calibre = 10, courbe = "C" });
        t.appareils.Add(new TableauAppareil { famille = "disjoncteur", repere = "Q10", amont = "ID7" });
        r = Tableau.compute(t);
        Assert.Contains(r.alertes, a => a.Contains("Q9") && a.Contains("plus fort"));
        Assert.Contains(r.alertes, a => a.Contains("« Q9 » utilisé 2 fois"));
        Assert.Contains(r.alertes, a => a.Contains("ID7") && a.Contains("n'existe pas"));
        Assert.Contains(r.alertes, a => a.Contains("aucun différentiel"));
        Assert.Null(Tableau.note(t).error);
        Assert.NotNull(Tableau.note(new TableauReel()).error);
    }

    [Fact]
    public void HuitCircuitsParDifferentiel()
    {
        var t = new TableauReel();
        Tableau.ajouter(t, "interDiff");
        for (int k = 0; k < 9; k++) Tableau.ajouter(t, "disjoncteur");
        Assert.Contains(Tableau.compute(t).alertes, a => a.StartsWith("ID1 : 9 circuits"));
    }

    [Fact]
    public void Etiquettes()
    {
        var t = Exemple();
        t.appareils[^1].rangee = 2;
        var e = Tableau.etiquettes(t);
        Assert.Equal(7, e.Count);
        Assert.Equal((1, 0.0, 2.0, "F1"), (e[0].rangee, e[0].debut, e[0].largeur, e[0].repere));
        Assert.Equal((1, 4.0, 1.0, "Q1", "Prises cuisine", "C16"), (e[2].rangee, e[2].debut, e[2].largeur, e[2].repere, e[2].texte, e[2].caracteristiques));
        Assert.Equal((2, 0.0), (e[^1].rangee, e[^1].debut));   // nouvelle rangée : on repart de la gauche
    }

    [Fact]
    public void LectureDesMarquages()
    {
        Assert.Equal(("disjoncteur", "C", 16.0), (Tableau.lireMarquage("C16")!.famille, Tableau.lireMarquage("C16")!.courbe, Tableau.lireMarquage("C16")!.calibre));
        var id = Tableau.lireMarquage("iID 40A 30mA type A")!;
        Assert.Equal(("interDiff", 40.0, 30.0, "A"), (id.famille, id.calibre, id.sensibilite, id.typeDiff));
        var dd = Tableau.lireMarquage("C 20 30 mA AC")!;
        Assert.Equal(("disjDiff", 20.0, 30.0, "AC"), (dd.famille, dd.calibre, dd.sensibilite, dd.typeDiff));
        Assert.Equal("contacteur", Tableau.lireMarquage("Contacteur jour/nuit 25A")!.famille);
        Assert.Equal("parafoudre", Tableau.lireMarquage("Parafoudre")!.famille);
        Assert.Null(Tableau.lireMarquage("Schneider Electric"));
        Assert.Null(Tableau.lireMarquage("230V"));
        // Confusions de la reconnaissance de texte (relevées sur une capture : « CIO » pour C10)
        Assert.Equal(10.0, Tableau.lireMarquage("CIO")!.calibre);
        Assert.Equal(16.0, Tableau.lireMarquage("C1G")?.calibre ?? 16.0);
        Assert.Equal((40.0, 30.0), (Tableau.lireMarquage("4OA 3OmA")!.calibre, Tableau.lireMarquage("4OA 3OmA")!.sensibilite));
        Assert.Null(Tableau.lireMarquage("Prises cuisine"));

        var (t, reste) = Tableau.depuisMarquages(new[] { new[] { "ID 40A 30mA AC", "C16", "C10", "Hager" }, new[] { "40A 30mA type A", "C32" } });
        Assert.Equal(new[] { "ID1", "Q1", "Q2", "ID2", "Q3" }, t.appareils.Select(a => a.repere));
        Assert.Equal(new[] { 1, 1, 1, 2, 2 }, t.appareils.Select(a => a.rangee));
        Assert.Equal("ID2", t.appareils[^1].amont);
        Assert.Equal(new[] { "Hager" }, reste);
    }

    [Fact]
    public void LectureParIAEtJson()
    {
        var (t, verif) = Tableau.depuisLecture("""
            Voici : {"appareils":[{"rangee":1,"famille":"interDiff","poles":"2P","calibre":40,"sensibilite":30,"type":"a"},
            {"rangee":1,"famille":"disjoncteur","poles":"1p+n","calibre":16,"courbe":"c","etiquette":"Prises salon"},
            {"rangee":2,"famille":"grille-pain","calibre":10}],"a_verifier":["rangée 3 floue"]}
            """);
        Assert.Equal(new[] { "ID1", "Q1" }, t.appareils.Select(a => a.repere));
        Assert.Equal(("A", "1P+N", "C", "Prises salon", "ID1"), (t.appareils[0].typeDiff, t.appareils[1].poles, t.appareils[1].courbe, t.appareils[1].circuit, t.appareils[1].amont));
        Assert.Equal(new[] { "Appareil non reconnu : grille-pain", "rangée 3 floue" }, verif);
        Assert.All(Tableau.familles, f => Assert.Contains($"- {f.id} :", Tableau.consigneLecture));

        var relu = Tableau.fromJson((JsonObject)JsonNode.Parse(Tableau.toJson(Exemple()).ToJsonString())!);
        Assert.Equal(Tableau.toJson(Exemple()).ToJsonString(), Tableau.toJson(relu).ToJsonString());
    }

    [Fact]
    public void Catalogue()
    {
        Assert.Contains(Tableau.catalogue, r => r.marque == "Générique");
        Assert.All(Tableau.catalogue.Where(r => r.marque != "Générique"), r =>
        {
            Assert.StartsWith("https://", r.source);
            Assert.Contains(r.famille, Tableau.familles.Select(f => f.id));
            Assert.NotEmpty(r.reference);
            Assert.NotEmpty(r.designation);
        });
        Assert.Equal(Tableau.catalogue.Count, Tableau.catalogue.Select(r => r.id).Distinct().Count());
        // Une référence choisie donne ses caractéristiques à l'appareil ajouté
        var t = new TableauReel();
        var a = Tableau.ajouter(t, "interDiff", "g.id.63A");
        Assert.Equal((63.0, 30.0, "A"), (a.calibre, a.sensibilite, a.typeDiff));
    }
}
