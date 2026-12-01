// Trois cas de référence électriques (équivalent de pid-reference.json) : le plan attendu, les constats et le DXF de chaque folio.
// Fichiers : core.tests/reference/elec/<cas>.json (plan + constats) et <cas>-<folio>.dxf, avec <cas>-<folio>.json = appareils attendus
// dans le DXF (relus par tools/elec/verifier_dxf.py avec ezdxf). Régénérer : VIREX_REGENERER_ELEC=<dossier core.tests/reference/elec> dotnet test.
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Virex.Core;
using Virex.Core.Electrique;
using Xunit;

public class ElecReferenceTests
{
    const string Date = "30/11/2026";

    public static (string nom, PlanElec plan, List<Constat> constats) Cas(string nom)
    {
        switch (nom)
        {
            case "t3-simple":
            {
                var (t, _) = Elec.generer("Tableau mono 9 kVA, éclairage séjour, éclairage chambres, prises séjour, prises chambres, prises cuisine, plaque de cuisson cuisine, "
                                        + "lave-linge salle de bain, lave-vaisselle cuisine, four cuisine, chauffe-eau 3 kW cellier, VMC cellier", "T3 simple");
                t.neuf = true; t.ligneAerienne = false; t.paratonnerre = false; t.securitePersonnes = false; t.sectionAlim = 10; t.longueurAlim = 12;
                var r = Elec.compute(t);
                return (nom, Plan.unifilaire(t, r, Date), r.constats);
            }
            case "maison-borne-pac":
            {
                var (t, _) = Elec.generer("Tableau mono 12 kVA, borne 7,4 kW garage, PAC 4 kW plaque inverter extérieur, éclairage séjour, éclairage chambres, prises séjour, "
                                        + "prises chambres, plaque de cuisson cuisine, lave-linge cellier, chauffe-eau 3 kW cellier", "Maison avec borne et PAC");
                t.neuf = true; t.ligneAerienne = true; t.nk = 30; t.aq2 = true; t.paratonnerre = false; t.sectionAlim = 16; t.longueurAlim = 15;
                var r = Elec.compute(t);
                return (nom, Plan.unifilaire(t, r, Date), r.constats);
            }
            case "developpe-chaufferie":
            {
                var (s, _) = Virex.Core.PidGen.SchemaGenerator.generer("Chaudière gaz 24 kW, 2 circuits radiateurs, 1 circuit plancher chauffant, ballon ECS", "Chaufferie gaz");
                var inst = Cablage.depuisSchema(s);
                return (nom, Plan.developpe(inst.name, Cablage.compute(inst), Date), []);
            }
            case "developpe-logement":
            {
                var (t, _) = Elec.generer("Tableau mono 9 kVA, éclairage séjour, prises séjour, chauffe-eau 3 kW cellier, pompe 750 W garage", "Maison, chauffe-eau et pompe");
                var r = Elec.compute(t);
                return (nom, Plan.developpe(t, r, Date), r.constats);
            }
            default:   // tableau réalisé avec des erreurs volontaires
            {
                var t = new TableauReel { name = "Tableau relevé avec erreurs" };
                TableauAppareil A(string fam, string rep, string circuit, double cal, string amont, double ma = 0, string ty = "", string section = "", int rangee = 1)
                {
                    var a = new TableauAppareil { famille = fam, repere = rep, circuit = circuit, calibre = cal, amont = amont, sensibilite = ma, typeDiff = ty, section = section, rangee = rangee,
                                                  courbe = fam == "disjoncteur" ? "C" : "", poles = fam == "interDiff" ? "2P" : "1P+N" };
                    t.appareils.Add(a); return a;
                }
                A("interDiff", "ID1", "", 40, "", 300, "AC");                              // 300 mA en tête de prises (VX-DDR-004)
                A("disjoncteur", "Q1", "Prises séjour", 20, "ID1", section: "1,5");        // 20 A en 1,5 mm² (VX-SEC-001)
                A("disjoncteur", "Q2", "Éclairage séjour", 16, "ID1", section: "1,5");
                A("interDiff", "ID2", "", 40, "", 30, "AC");
                A("disjoncteur", "Q3", "Plaque de cuisson", 32, "ID2", section: "6");      // plaque sous un type AC (VX-DDR-002)
                A("disjoncteur", "Q4", "Borne garage", 40, "ID2", section: "10");          // borne non dédiée (VX-IRVE-001)
                for (int k = 5; k <= 11; k++) A("disjoncteur", "Q" + k, $"Prises chambre {k - 4}", 16, "ID2", section: "1,5", rangee: 2);   // 9 circuits sous ID2 (VX-DDR-001)
                var r = Tableau.compute(t);
                return (nom, Plan.tableauRealise(t, r, Date), r.constats);
            }
        }
    }

    public static readonly string[] Noms = ["t3-simple", "maison-borne-pac", "tableau-realise-erreurs", "developpe-chaufferie", "developpe-logement"];
    public static IEnumerable<object[]> Tous => Noms.Select(n => new object[] { n });

    static string Dossier => Path.Combine(AppContext.BaseDirectory, "reference", "elec");

    /// Appareils attendus dans le DXF d'un folio : bloc et attributs.
    static JsonArray Attendus(Folio f) => new(f.objets.Select(o => (JsonNode)new JsonObject
        { ["bloc"] = DxfElec.nomBloc(o.symbole), ["attributs"] = new JsonObject(o.attributs.OrderBy(a => a.Key, StringComparer.Ordinal).Select(a => KeyValuePair.Create(a.Key, (JsonNode?)JsonValue.Create(DxfEcrivain.normaliser(a.Value))))) }).ToArray());

    static JsonObject Contenu(PlanElec p, List<Constat> c) => new()
    {
        ["plan"] = Plan.json(p),
        ["constats"] = new JsonArray(c.Select(k => (JsonNode)new JsonObject { ["regle"] = k.Regle, ["gravite"] = k.Gravite.ToString(), ["repere"] = k.Repere, ["message"] = k.Message, ["aCalculer"] = k.ACalculer }).ToArray()),
    };

    static readonly JsonSerializerOptions joli = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    [Theory]
    [MemberData(nameof(Tous))]
    public void MemeResultatQueLaReference(string nom)
    {
        var (_, p, c) = Cas(nom);
        var dxf = DxfElec.folios(p);
        if (Environment.GetEnvironmentVariable("VIREX_REGENERER_ELEC") is { Length: > 0 } sortie)
        {
            Directory.CreateDirectory(sortie);
            File.WriteAllText(Path.Combine(sortie, nom + ".json"), Contenu(p, c).ToJsonString(joli) + "\n");
            for (int i = 0; i < dxf.Count; i++)
            {
                File.WriteAllText(Path.Combine(sortie, $"{nom}-{i + 1}.dxf"), dxf[i]);
                File.WriteAllText(Path.Combine(sortie, $"{nom}-{i + 1}.json"), Attendus(p.folios[i]).ToJsonString(joli) + "\n");
            }
        }
        var ref_ = JsonNode.Parse(File.ReadAllText(Path.Combine(Dossier, nom + ".json")))!;
        Assert.True(ReferenceTests.Diff(ref_, Contenu(p, c)) is null, $"{nom} : {ReferenceTests.Diff(ref_, Contenu(p, c))}");
        for (int i = 0; i < dxf.Count; i++) Assert.True(File.ReadAllText(Path.Combine(Dossier, $"{nom}-{i + 1}.dxf")) == dxf[i], $"{nom} folio {i + 1} : DXF différent");
    }

    /// Lecture du DXF par un petit lecteur de codes de groupe : chaque appareil du modèle a son bloc (défini) et ses attributs.
    [Theory]
    [MemberData(nameof(Tous))]
    public void ChaqueAppareilASonBlocEtSesAttributs(string nom)
    {
        var (_, p, _) = Cas(nom);
        foreach (var (f, dxf) in p.folios.Zip(DxfElec.folios(p)))
        {
            var lu = LireInserts(dxf, out var blocs);
            foreach (var o in f.objets)
            {
                string bloc = DxfElec.nomBloc(o.symbole);
                Assert.Contains(bloc, blocs);
                Assert.Contains(lu, i => i.bloc == bloc && o.attributs.All(a => i.att.TryGetValue(a.Key, out var v) && v == DxfEcrivain.normaliser(a.Value)));
            }
            Assert.Equal(f.objets.Count, lu.Count);
        }
    }

    [Fact]
    public void LesErreursVolontairesSontVues()
    {
        var (_, _, c) = Cas("tableau-realise-erreurs");
        foreach (var regle in new[] { "VX-DDR-004", "VX-SEC-001", "VX-DDR-002", "VX-IRVE-001", "VX-DDR-001" })
            Assert.Contains(c, k => k.Regle == regle && k.Gravite == Gravite.Erreur);
    }

    [Fact]
    public void LesCasConformesNOntPasDErreurDeDimensionnement()
    {
        foreach (var nom in new[] { "t3-simple", "maison-borne-pac" })
            Assert.DoesNotContain(Cas(nom).constats, k => k.Gravite == Gravite.Erreur);
    }

    static List<(string bloc, Dictionary<string, string> att)> LireInserts(string dxf, out HashSet<string> blocs)
    {
        var l = dxf.Split('\n');
        var paires = new List<(string code, string val)>();
        for (int k = 0; k + 1 < l.Length; k += 2) paires.Add((l[k].Trim(), l[k + 1]));
        blocs = [];
        var inserts = new List<(string, Dictionary<string, string>)>();
        string Dec(string s) => Regex.Replace(s, @"\\U\+([0-9A-F]{4})", m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
        for (int k = 0; k < paires.Count; k++)
        {
            if (paires[k] == ("0", "BLOCK")) blocs.Add(paires.Skip(k + 1).First(x => x.code == "2").val);
            if (paires[k] == ("0", "INSERT"))
            {
                string bloc = paires.Skip(k + 1).First(x => x.code == "2").val;
                var att = new Dictionary<string, string>();
                int j = k + 1;
                while (j < paires.Count && paires[j].code != "0") j++;
                while (j < paires.Count && paires[j] == ("0", "ATTRIB"))
                {
                    int fin = j + 1; while (fin < paires.Count && paires[fin].code != "0") fin++;
                    var champs = paires.Skip(j + 1).Take(fin - j - 1).ToList();
                    att[champs.First(x => x.code == "2").val] = Dec(champs.First(x => x.code == "1").val);
                    j = fin;
                }
                inserts.Add((bloc, att));
            }
        }
        return inserts;
    }
}
