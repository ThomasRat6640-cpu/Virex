// Câblage électrique de chaufferie : il se déduit du schéma P&ID (régulateur, sondes, circulateurs, vannes, générateur).
using System.Text.Json.Nodes;
using Virex.Core;
using Xunit;
using static Virex.Core.PidGen;

public class CablageTests
{
    const string Texte = "Chaudière gaz 24 kW, 2 circuits radiateurs, 1 circuit plancher chauffant, ballon ECS";

    static bool Cable(SymbolKind k) => new[] { SymbolKind.sonde, SymbolKind.pompe, SymbolKind.vanne3V, SymbolKind.vanne2VMot, SymbolKind.chaudiere, SymbolKind.aquastat }.Contains(k);

    [Fact]
    public void ChaqueAppareilDuSchemaEstCable()
    {
        var (s, _) = SchemaGenerator.generer(Texte);
        var r = Cablage.compute(s);
        var liaisons = r.liaisons.ToList();
        Assert.NotEmpty(r.regulateurs);
        Assert.Equal(s.items.Where(i => Cable(i.kind)).Select(i => i.id).Order(), liaisons.Select(l => l.itemId).Order());
        Assert.Equal(Enumerable.Range(1, liaisons.Count).Select(k => "W" + k), liaisons.Select(l => l.repere));   // un repère par câble, dans l'ordre

        int pompes = s.items.Count(i => i.kind == SymbolKind.pompe);
        Assert.True(pompes >= 3);
        Assert.Equal(pompes, liaisons.Count(l => l.nom == "Circulateur"));
        Assert.All(liaisons.Where(l => l.nom == "Circulateur"), l => { Assert.Equal("3G1,5 mm²", l.cable); Assert.True(l.puissance); Assert.EndsWith("· N · PE", l.bornes); });
        var ext = liaisons.Single(l => l.appareil == "S ext");
        Assert.Equal("2 × 0,75 mm²", ext.cable);
        Assert.False(ext.puissance);
        Assert.StartsWith("B", ext.bornes);
        Assert.Contains(liaisons, l => l.nom == "Chaudière" && l.bornes.Contains("contact sec"));
    }

    [Fact]
    public void CompteLesEntreesEtLesSorties()
    {
        var (s, _) = SchemaGenerator.generer(Texte);
        var r = Cablage.compute(s);
        foreach (var g in r.regulateurs)
        {
            Assert.Equal(g.liaisons.Count(l => l.rang == 0), g.entreesSonde);
            int v3v = g.liaisons.Count(l => l.nom == "Vanne 3 voies"), aquastats = g.liaisons.Count(l => l.nom == "Aquastat");
            Assert.Equal(g.liaisons.Count(l => l.rang >= 2) + v3v - aquastats, g.sortiesRelais);   // 2 relais par vanne 3 voies, aucun pour l'aquastat
            Assert.Equal(g.liaisons.OrderBy(l => l.rang).Select(l => l.repere), g.liaisons.Select(l => l.repere));   // sondes d'abord, sorties ensuite
        }
        // Audit A7 : aucune protection inventée, tout est à calculer d'après la notice ou la plaque
        Assert.Contains(r.alimentations, a => a.appareil.Contains("régulateur"));
        Assert.All(r.alimentations, a => Assert.Equal(("à calculer", "à calculer"), (a.cable, a.protection)));
        Assert.Null(Cablage.note(s).error);
    }

    [Fact]
    public void RegulateurSolaireSepare()
    {
        var (s, _) = SchemaGenerator.generer("Chauffe-eau solaire 4 m2 avec ballon et appoint électrique");
        var r = Cablage.compute(s);
        var solaire = r.regulateurs.Single(g => g.label.Contains("solaire"));
        Assert.Contains(solaire.liaisons, l => l.appareil.Contains("capteur"));
        Assert.Contains(solaire.liaisons, l => l.nom == "Circulateur");
    }

    [Fact]
    public void DonneLeTableauElectrique()
    {
        var (s, _) = SchemaGenerator.generer(Texte);
        string texte = Cablage.texteTableau(s);
        var (t, _) = Elec.generer(texte);
        Assert.Equal(s.items.Count(i => i.kind == SymbolKind.pompe), t.circuits.Count(c => c.type == "circulateur"));
        Assert.Single(t.circuits, c => c.type == "chaudiere");
        Assert.Single(t.circuits, c => c.type == "regulation");
        Assert.Null(Elec.note(t).error);
    }

    [Fact]
    public void SchemaSansRienACabler()
    {
        Assert.NotNull(Cablage.note(new Schema("vide")).error);
        var rep = (JsonObject)JsonNode.Parse(Api.call(new JsonObject { ["op"] = "elec.cablage", ["schema"] = Pid.toJson(SchemaGenerator.generer(Texte).Item1) }.ToJsonString()))!;
        Assert.Null(rep["exception"]);
        Assert.NotEmpty((JsonArray)rep["results"]!["regulateurs"]!);
    }

    /// Liste d'appareils saisie à la main, sans schéma hydraulique : n'importe quelle chaufferie se câble.
    [Fact]
    public void ListeSaisieALaMain()
    {
        var inst = new CablageInstallation { name = "Cascade" };
        foreach (string t in new[] { "chaudiere", "chaudiere", "pompe", "vanne3V", "sondeExt", "thermostat", "appoint" })
            inst.appareils.Add(new CablageAppareil { type = t, repere = Cablage.repereSuivant(inst, t) });
        Assert.Equal(new[] { "CH1", "CH2", "P1", "V3V1", "SE1", "TA1", "RE1" }, inst.appareils.Select(a => a.repere));

        var r = Cablage.compute(inst);
        var g = r.regulateurs.Single();
        Assert.Equal("Régulation", g.label);
        Assert.Equal(new[] { "SE1", "TA1", "P1", "V3V1", "CH1", "CH2", "RE1" }, g.liaisons.Select(l => l.appareil));   // sondes, contacts, sorties, générateurs
        Assert.Equal((1, 1, 6, 0), (g.entreesSonde, g.entreesContact, g.sortiesRelais, g.sortiesAnalogiques));           // 1 + 2 (vanne) + 2 chaudières + appoint
        Assert.Equal("B1 · M", g.liaisons[0].bornes);
        Assert.Equal("D1 · M", g.liaisons[1].bornes);
        Assert.Equal("Q2 · Q3 · N · PE", g.liaisons[3].bornes);
        Assert.All(g.liaisons, l => Assert.StartsWith("Générique — ", l.reference));
        Assert.Equal(1 + 3, r.alimentations.Count);   // régulateur, 2 chaudières, appoint
        Assert.Equal(2, Elec.generer(Cablage.texteTableau(inst)).tableau.circuits.Count(c => c.type == "chaudiere"));

        var nomenclature = Cablage.note(inst).tables.Single(t => t.title.StartsWith("Nomenclature"));
        Assert.Contains(nomenclature.rows, row => row[0] == "2" && row[1] == "Chaudière" && row[3] == "CH1, CH2");
        Assert.NotNull(Cablage.note(new CablageInstallation()).error);
    }

    /// La référence choisie dans le catalogue change le câble, les bornes et le compte des sorties.
    [Fact]
    public void LaReferenceChangeLeCablage()
    {
        var inst = new CablageInstallation();
        inst.appareils.Add(new CablageAppareil { type = "vanne3V", repere = "V3V1", reference = "g.vanne3V.010" });
        inst.appareils.Add(new CablageAppareil { type = "pompe", repere = "P1", reference = "g.pompe.pwm" });
        inst.appareils.Add(new CablageAppareil { type = "chaudiere", repere = "CH1", reference = "g.chaudiere.bus" });
        inst.appareils.Add(new CablageAppareil { type = "sonde", repere = "S1", reference = "inconnue" });   // référence disparue : celle par défaut
        var g = Cablage.compute(inst).regulateurs.Single();
        var v = g.liaisons.Single(l => l.appareil == "V3V1");
        Assert.Equal("3 × 0,75 mm²", v.cable);
        Assert.Equal("Y1 · M · 24 V", v.bornes);
        Assert.False(v.puissance);
        var p = g.liaisons.Single(l => l.appareil == "P1");
        Assert.Equal("Q1 · N · PE + Y2 · M", p.bornes);
        Assert.True(p.puissance);
        Assert.Equal("bus", g.liaisons.Single(l => l.appareil == "CH1").bornes);
        Assert.Equal((1, 2), (g.sortiesRelais, g.sortiesAnalogiques));
        Assert.Contains("NTC", g.liaisons.Single(l => l.appareil == "S1").reference);
    }

    /// Références ajoutées par l'utilisateur au catalogue chaufferie, et aller-retour JSON.
    [Fact]
    public void CatalogueDeLUtilisateur()
    {
        var perso = new List<CablageReference> { new("u1", "pompe", "Marque d'essai", "Modèle 25-60", cable: "3G2,5 mm²") };
        var pompes = Cablage.referencesDe("pompe", perso).Select(x => x.id).ToList();
        Assert.Equal(new[] { "g.pompe.fixe", "g.pompe.pwm" }, pompes.Take(2));   // les génériques d'abord : la première est prise par défaut
        Assert.Contains("th.EVA36013026A", pompes);                             // puis la sélection Thermador
        Assert.Equal("u1", pompes[^1]);                                         // puis les références de l'utilisateur
        Assert.All(Cablage.types, t => Assert.NotEmpty(Cablage.referencesDe(t.id)));   // chaque type a au moins une référence générique
        Assert.Equal(Cablage.catalogue.Count, Cablage.catalogue.Select(x => x.id).Distinct().Count());

        var inst = new CablageInstallation { name = "Essai" };
        inst.appareils.Add(new CablageAppareil { type = "pompe", repere = "P chauffage", reference = "u1", regulateur = "Régul. A" });
        inst.appareils.Add(new CablageAppareil { type = "sonde", repere = "S1", regulateur = "Régul. B" });
        var l = Cablage.compute(inst, perso).liaisons.First();
        Assert.Equal("Marque d'essai — Modèle 25-60", l.reference);
        Assert.Equal("3G2,5 mm²", l.cable);
        Assert.Equal(2, Cablage.compute(inst, perso).regulateurs.Count);

        var relu = Cablage.fromJson((JsonObject)JsonNode.Parse(Cablage.toJson(inst).ToJsonString())!);
        Assert.Equal(Cablage.toJson(inst).ToJsonString(), Cablage.toJson(relu).ToJsonString());
        var rep = (JsonObject)JsonNode.Parse(Api.call(new JsonObject { ["op"] = "elec.cablage", ["installation"] = Cablage.toJson(inst),
            ["catalogue"] = new JsonArray(perso.Select(Cablage.referenceJson).ToArray()) }.ToJsonString()))!;
        Assert.Null(rep["exception"]);
        Assert.Equal("3G2,5 mm²", (string)rep["results"]!["regulateurs"]![0]!["liaisons"]![0]!["cable"]!);
        Assert.NotEmpty((JsonArray)JsonNode.Parse(Api.call("{\"op\":\"elec.cablageCatalogue\"}"))!["types"]!);
    }

    /// Lecture d'un plan par une IA : la réponse devient une liste d'appareils, sans rien inventer.
    [Fact]
    public void LectureDUnPlanParLIA()
    {
        // Réponse propre, en JSON
        var (inst, verif) = Cablage.depuisLecture("""
            Voici la liste : {"appareils":[{"type":"pompe","repere":"P1"},{"type":"pompe","repere":"P1"},{"type":"vanne3V","repere":""},
            {"type":"Sonde extérieure","repere":"S ext"},{"type":"chaudiere","repere":"CH1"},{"type":"vase d'expansion","repere":"VE1"}],
            "a_verifier":["un organe illisible près du ballon"]}
            """);
        Assert.Equal(new[] { "pompe", "pompe", "vanne3V", "sondeExt", "chaudiere" }, inst.appareils.Select(a => a.type));
        Assert.Equal(new[] { "P1", "P2", "V3V1", "S ext", "CH1" }, inst.appareils.Select(a => a.repere));   // repère en double renuméroté, repère vide rempli
        Assert.Equal(new[] { "vase d'expansion VE1", "un organe illisible près du ballon" }, verif);        // type inconnu : à vérifier, pas ajouté
        Assert.Null(Cablage.note(inst).error);

        // Réponse en texte libre, avec des quantités
        var (libre, reste) = Cablage.depuisLecture("- 3 circulateurs\n- 2 x vannes 3 voies motorisées\n- sonde de départ\n- quelque chose d'autre");
        Assert.Equal((3, 2, 1), (libre.appareils.Count(a => a.type == "pompe"), libre.appareils.Count(a => a.type == "vanne3V"), libre.appareils.Count(a => a.type == "sonde")));
        Assert.Equal(new[] { "quelque chose d'autre" }, reste);
        Assert.Empty(Cablage.depuisLecture("").installation.appareils);
        Assert.Empty(Cablage.depuisLecture("{ pas du json").installation.appareils);

        // La consigne cite tous les types, et le schéma de réponse n'accepte qu'eux
        Assert.All(Cablage.types, t => Assert.Contains($"- {t.id} :", Cablage.consigneLecture));
        Assert.Equal(Cablage.types.Count, ((JsonArray)Cablage.schemaLecture()["properties"]!["appareils"]!["items"]!["properties"]!["type"]!["enum"]!).Count);

        // Mesure d'une lecture : trouvés, manqués, en trop
        var attendu = new CablageInstallation();
        foreach (string t in new[] { "pompe", "pompe", "pompe", "sonde", "chaudiere" }) attendu.appareils.Add(new CablageAppareil { type = t });
        Assert.Equal((4, 1, 2), Cablage.comparer(attendu, libre));   // 3 pompes + 1 sonde trouvées, chaudière manquée, 2 vannes en trop
    }

    /// Lecture des repères écrits sur un plan, sans IA : chaque repère reconnu donne un appareil, rien n'est inventé.
    [Fact]
    public void LectureDesReperesDUnPlan()
    {
        var textes = new[] { "P prim", "P rad 1", "P rad 2", "P PC1", "P ECS", "V3V 1", "AQ1", "S1", "S ballon", "S ext", "Chaudière 24 kW", "Régulation",
                             "T1 · 22 × 1", "façade nord", "55 °C", "R1", "VE1", "V1", "CL1", "PLAN D'EXÉCUTION", "P prim", "Radiateurs", "EV1", "M1" };
        var inst = Cablage.depuisReperes(textes);
        Assert.Equal(new[] { "pompe", "pompe", "pompe", "pompe", "pompe", "vanne3V", "aquastat", "sonde", "sonde", "sondeExt", "chaudiere" }, inst.appareils.Select(a => a.type));
        Assert.Equal("P rad 1", inst.appareils[1].repere);                 // le repère du plan est gardé
        Assert.All(inst.appareils, a => Assert.Equal("Régulation", a.regulateur));
        Assert.Null(Cablage.typeDuRepere("EV1"));                          // ambigu (électrovanne ou évaporateur) : pas reconnu
        Assert.Null(Cablage.typeDuRepere("Radiateurs"));
        Assert.Equal("pac", Cablage.typeDuRepere("PAC 12 kW"));
        Assert.Equal("sonde", Cablage.typeDuRepere("S1 capteur"));
        Assert.Equal("debitmetre", Cablage.typeDuRepere("D1"));
        // Le sigle dessiné dans un symbole ne fait pas un deuxième appareil ; seul sur le plan, il compte
        Assert.Equal(new[] { "Chaudière 24 kW", "AQ1" }, Cablage.depuisReperes(new[] { "CH", "Chaudière 24 kW", "AQ", "AQ1" }).appareils.Select(a => a.repere));
        Assert.Equal(new[] { "CH" }, Cablage.depuisReperes(new[] { "CH" }).appareils.Select(a => a.repere));

        // Sur les schémas types du cœur, les repères redonnent exactement la liste des appareils à câbler
        foreach (string texte in new[] { "Chaudière gaz 24 kW, 2 circuits radiateurs, 1 circuit plancher chauffant, ballon ECS",
                                         "Pompe à chaleur 12 kW, plancher chauffant, bouteille de découplage, ballon ECS",
                                         "Chauffe-eau solaire 4 m2 avec ballon et appoint électrique" })
        {
            var (s, _) = SchemaGenerator.generer(texte);
            var attendu = Cablage.depuisSchema(s);
            var lu = Cablage.depuisReperes(s.items.SelectMany(i => new[] { i.label, i.info }).Concat(s.pipes.Select(p => p.label)));
            var c = Cablage.comparer(attendu, lu);
            Assert.True(c.manques == 0 && c.enTrop == 0, $"« {texte} » : trouvés {c.trouves}, manqués {c.manques}, en trop {c.enTrop} — "
                + string.Join(", ", s.items.Select(i => $"{i.kind.rawValue}:{i.label}")));
        }
    }

    /// Le catalogue est rangé par marque (génériques d'abord, puis ordre alphabétique) et par désignation dans chaque marque.
    [Fact]
    public void CatalogueRangeParMarqueEtDesignation()
    {
        var perso = new List<CablageReference> { new("u1", "pompe", "", "Pompe de mon stock"), new("u2", "sonde", "Wilo", "ZZ — accessoire d'essai") };
        var rangs = Cablage.parMarque(perso);
        Assert.Equal(new[] { "Générique", "De Dietrich", "Distech Controls", "Grundfos", "Mes références", "Sauter", "Siemens", "Thermador", "Wilo" }, rangs.Select(x => x.marque));
        Assert.All(rangs, g => Assert.Equal(g.references.OrderBy(r => r.tri, StringComparer.Ordinal).Select(r => r.tri), g.references.Select(r => r.tri)));
        var siemens = rangs.Single(x => x.marque == "Siemens").references;
        Assert.StartsWith("Servomoteur", siemens[0].designation);   // « Servomoteur… » avant « Sonde… »
        Assert.StartsWith("Thermostat", siemens[^1].designation);   // … et « Thermostat… » en dernier
        Assert.Contains(rangs.Single(x => x.marque == "Wilo").references, r => r.id == "u2");   // une référence de l'utilisateur rejoint sa marque

        // Chaque référence de marque : un code, une désignation, un document source, un type connu, un identifiant unique
        var marques = Cablage.catalogue.Where(r => r.marque != "Générique").ToList();
        Assert.All(marques, r => { Assert.NotEmpty(r.reference); Assert.NotEmpty(r.designation); Assert.StartsWith("https://", r.source); Assert.Contains(r.type, Cablage.types.Select(t => t.id)); });
        Assert.True(Cablage.catalogue.Count(r => r.marque != "Générique") >= 100);

        // Le choix d'une référence de marque suit sa tension et sa commande
        var inst = new CablageInstallation();
        inst.appareils.Add(new CablageAppareil { type = "vanne3V", repere = "V3V1", reference = "si.SSB81" });        // 24 V, 3 points
        inst.appareils.Add(new CablageAppareil { type = "vanne3V", repere = "V3V2", reference = "sa.AVM105SF132" });  // 24 V, 0-10 V
        inst.appareils.Add(new CablageAppareil { type = "sondeExt", repere = "SE1", reference = "sa.EGT301F031" });   // transmetteur 0-10 V
        inst.appareils.Add(new CablageAppareil { type = "pompe", repere = "P1", reference = "gr.99411175" });
        var g1 = Cablage.compute(inst).regulateurs.Single();
        Assert.Equal("Q3 · N · PE", g1.liaisons.Single(l => l.appareil == "P1").bornes);   // après les 2 relais de la vanne V3V1
        Assert.Equal("Q1 · Q2 · 24 V", g1.liaisons.Single(l => l.appareil == "V3V1").bornes);
        Assert.Equal("Y1 · M · 24 V", g1.liaisons.Single(l => l.appareil == "V3V2").bornes);
        Assert.Equal("3 × 0,75 mm²", g1.liaisons.Single(l => l.appareil == "SE1").cable);
        Assert.Equal("Grundfos — 99411175 — ALPHA2 25-60 180", g1.liaisons.Single(l => l.appareil == "P1").reference);
    }

    /// Sélection Thermador : chaque référence cite la page où elle a été relevée, et son câblage suit sa tension et sa commande.
    [Fact]
    public void SelectionThermador()
    {
        var thermador = Cablage.catalogue.Where(x => x.marque == "Thermador").ToList();
        Assert.NotEmpty(thermador);
        Assert.All(thermador, x => { Assert.StartsWith("https://www.thermador.fr/fr/", x.source); Assert.StartsWith("th.", x.id); Assert.Contains(x.type, Cablage.types.Select(t => t.id)); });
        Assert.Equal(("SME130", "Servomoteur 230 V, 3 points"), (thermador[0].reference, thermador[0].designation));   // code et désignation séparés

        var inst = new CablageInstallation();
        inst.appareils.Add(new CablageAppareil { type = "vanne3V", repere = "V3V1", reference = "th.SME130" });      // 230 V, 3 points
        inst.appareils.Add(new CablageAppareil { type = "vanne3V", repere = "V3V2", reference = "th.SM24S" });       // 24 V, 3 points
        inst.appareils.Add(new CablageAppareil { type = "vanne3V", repere = "V3V3", reference = "th.SM24010S" });    // 24 V, 0-10 V
        var g = Cablage.compute(inst).regulateurs.Single();
        Assert.Equal(("4G1,5 mm²", "Q1 · Q2 · N · PE", true), (g.liaisons[0].cable, g.liaisons[0].bornes, g.liaisons[0].puissance));
        Assert.Equal(("3 × 0,75 mm²", "Q3 · Q4 · 24 V", false), (g.liaisons[1].cable, g.liaisons[1].bornes, g.liaisons[1].puissance));
        Assert.Equal(("3 × 0,75 mm²", "Y1 · M · 24 V", false), (g.liaisons[2].cable, g.liaisons[2].bornes, g.liaisons[2].puissance));
        Assert.Equal((4, 1), (g.sortiesRelais, g.sortiesAnalogiques));
        Assert.StartsWith("Thermador — SME130", g.liaisons[0].reference);
        Assert.Contains(Cablage.releveMarques, Cablage.note(inst).notes);
    }
}
