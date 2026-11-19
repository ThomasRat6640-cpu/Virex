// Le moteur P&ID du cœur doit produire exactement les schémas, calculs, notes et DXF de l'app Mac (pid-reference.json).
using System.Text.Json.Nodes;
using CalculLibre.Core;
using Xunit;
using static CalculLibre.Core.PidCalc;
using static CalculLibre.Core.PidGen;

public class PidTests
{
    static readonly JsonObject Ref = (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "reference", "pid-reference.json")))!;
    static JsonArray Cases => (JsonArray)Ref["cases"]!;
    public static IEnumerable<object[]> Indices => Enumerable.Range(0, Cases.Count).Select(k => new object[] { k });

    static JsonNode? N(double? d) => d is double v ? JsonValue.Create(v) : null;

    /// Même forme que PidReference.schema côté Swift (liaisons par index).
    public static JsonObject SchemaJson(Schema s)
    {
        var idx = s.items.Select((it, k) => (it.id, k)).ToDictionary(x => x.id, x => x.k);
        return new JsonObject
        {
            ["name"] = s.name, ["kind"] = s.kind.rawValue(), ["fluide"] = s.fluide, ["temperature"] = s.temperature,
            ["items"] = new JsonArray(s.items.Select(i => (JsonNode)new JsonObject { ["kind"] = i.kind.rawValue, ["x"] = i.x, ["y"] = i.y, ["rotation"] = i.rotation,
                ["label"] = i.label, ["dp"] = i.dp, ["kvs"] = N(i.kvs), ["mirror"] = i.mirror, ["puissance"] = i.puissance, ["deltaT"] = i.deltaT, ["info"] = i.info }).ToArray()),
            ["pipes"] = new JsonArray(s.pipes.Select(p => (JsonNode)new JsonObject { ["from"] = idx.GetValueOrDefault(p.from, -1), ["fromPort"] = p.fromPort,
                ["to"] = idx.GetValueOrDefault(p.to, -1), ["toPort"] = p.toPort, ["label"] = p.label, ["role"] = p.role.name, ["materiau"] = p.materiau, ["dn"] = p.dn,
                ["longueur"] = p.longueur, ["puissance"] = p.puissance, ["deltaT"] = p.deltaT, ["debitManuel"] = p.debitManuel, ["coudes"] = p.coudes,
                ["tesPassage"] = p.tesPassage, ["tesDerivation"] = p.tesDerivation, ["vannes"] = p.vannes, ["zetaAutre"] = p.zetaAutre, ["indice"] = p.indice,
                ["bendX"] = N(p.bendX) }).ToArray()),
        };
    }

    public static JsonObject ResultsJson(Schema s, SchemaResults r)
    {
        var ii = s.items.Select((it, k) => (it.id, k)).ToDictionary(x => x.id, x => x.k);
        var pi = s.pipes.Select((p, k) => (p.id, k)).ToDictionary(x => x.id, x => x.k);
        static JsonArray ints(IEnumerable<int> v) => new(v.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray());
        return new JsonObject
        {
            ["pipes"] = new JsonArray(s.pipes.Select(pp => r.pipes.TryGetValue(pp.id, out var x) ? (JsonNode)new JsonObject {
                ["debit"] = x.debit, ["masse"] = x.masse, ["vitesse"] = x.vitesse, ["reynolds"] = x.reynolds, ["r"] = x.r, ["dpLin"] = x.dpLin, ["zeta"] = x.zeta,
                ["dpSing"] = x.dpSing, ["dpEquip"] = x.dpEquip, ["puissance"] = x.puissance, ["vMin"] = x.vMin, ["vMax"] = x.vMax, ["sens"] = x.sens } : null).ToArray()),
            ["equip"] = new JsonArray(r.equip.Select(e => (JsonNode)new JsonObject { ["item"] = ii.GetValueOrDefault(e.item.id, -1), ["debit"] = e.debit, ["dp"] = e.dp }).ToArray()),
            ["chemins"] = new JsonArray(r.chemins.Select(c => (JsonNode)new JsonObject {
                ["terminal"] = ii.GetValueOrDefault(c.terminal.id, -1), ["pompe"] = ii.GetValueOrDefault(c.pompe.id, -1), ["debit"] = c.debit,
                ["pipes"] = ints(c.pipes.Select(p => pi.GetValueOrDefault(p, -1))), ["items"] = ints(c.items.Select(i => ii.GetValueOrDefault(i, -1))),
                ["longueur"] = c.longueur, ["coudes"] = c.coudes, ["dpTuyaux"] = c.dpTuyaux, ["dpOrganes"] = c.dpOrganes, ["ecart"] = c.ecart,
                ["ta"] = c.ta == null ? null : JsonValue.Create(ii.GetValueOrDefault(c.ta.id, -1)), ["kvReglage"] = N(c.kvReglage) }).ToArray()),
            ["pompes"] = new JsonArray(r.pompes.Select(p => (JsonNode)new JsonObject { ["pompe"] = ii.GetValueOrDefault(p.pompe.id, -1), ["label"] = p.pompe.label,
                ["debit"] = p.debit, ["hmt"] = p.hmt, ["dp"] = p.dp, ["indice"] = p.indice }).ToArray()),
            ["ta"] = new JsonArray(r.ta.Select(t => (JsonNode)new JsonObject { ["item"] = ii.GetValueOrDefault(t.item.id, -1), ["debit"] = t.debit, ["kvNecessaire"] = t.kvNecessaire,
                ["modele"] = t.modele, ["kvs"] = t.kvs, ["ouverture"] = t.ouverture, ["dpVanne"] = t.dpVanne }).ToArray()),
            ["hmt"] = r.hmt, ["dpIndice"] = r.dpIndice, ["debitPompe"] = r.debitPompe,
            ["alertes"] = new JsonArray(r.alertes.Select(a => (JsonNode)JsonValue.Create(a)!).ToArray()),
        };
    }

    [Fact]
    public void MemesSymbolesQueLeMac()
    {
        Assert.True(ReferenceTests.Diff(Ref["symbols"], Pid.symbolsJson(), "symbols") is null, ReferenceTests.Diff(Ref["symbols"], Pid.symbolsJson(), "symbols"));
        Assert.True(ReferenceTests.Diff(Ref["roles"], Pid.rolesJson(), "roles") is null, ReferenceTests.Diff(Ref["roles"], Pid.rolesJson(), "roles"));
    }

    [Theory]
    [MemberData(nameof(Indices))]
    public void MemeSchemaQueLeMac(int k)
    {
        var c = (JsonObject)Cases[k]!;
        string texte = (string)c["texte"]!;
        var (s, comp) = SchemaGenerator.generer(texte);
        var compJ = new JsonObject { ["lignes"] = new JsonArray(comp.lignes.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray()),
            ["hypotheses"] = new JsonArray(comp.hypotheses.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray()),
            ["questions"] = new JsonArray(comp.questions.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray()) };
        Check(texte, "comprehension", c["comprehension"], compJ);
        Check(texte, "schema", c["schema"], SchemaJson(s));
        var r = SchemaCalc.compute(s);
        Check(texte, "results", c["results"], ResultsJson(s, r));
        var note = Api.result(new SchemaNote(schema: s).compute(new Inputs([], [])));
        foreach (var f in ((JsonArray)note["figures"]!).OfType<JsonObject>()) { f["kind"] = ""; f["args"] = new JsonObject(); }
        Check(texte, "note", c["note"], note);
        s.created = 0;   // date fixe dans le cartouche (01/01/2001), comme dans la référence
        var dxf = DXFExport.data(s);
        for (int n = 0; n < s.items.Count; n++) dxf = dxf.Replace(s.items[n].id, $"ITEM{n}");
        Assert.True((string)c["dxf"]! == dxf, $"« {texte} » : DXF différent");
        var b = SchemaGeo.bounds(s);
        Check(texte, "bounds", c["bounds"], new JsonArray(b.minX, b.minY, b.width, b.height));
    }

    /// Cartouche personnalisé : il remplace le titre et les cases données, garde les autres, et ne change rien quand il est absent.
    [Fact]
    public void CartouchePersonnalise()
    {
        var (s, _) = SchemaGenerator.generer("chaudière gaz 24 kW, 4 radiateurs");
        s.created = 0;
        var standard = DXFExport.cartouche(s, format: "A3");
        Assert.Equal(8, standard.cases.Count);
        Assert.Equal("PID-01", standard.cases[6].valeur);

        var modele = new CartoucheModele("PLAN D'EXÉCUTION", [("Fluide", "{fluide}"), ("", "ignorée"), ("Format", "{format}"), ("Échelle", "1/50"),
                                                             ("Date", "{date}"), ("Dessiné par", "E. Demailly"), ("N° de plan", "CH-12")]);
        var perso = DXFExport.cartouche(s, format: "A3", modele: modele);
        Assert.Equal("PLAN D'EXÉCUTION", perso.titre);
        Assert.Equal(standard.cases[0], perso.cases[0]);          // {fluide} remplacé par le fluide du schéma
        Assert.Equal(standard.cases[1], perso.cases[1]);          // case sans libellé : celle du cœur
        Assert.Equal(("Format", "A3"), perso.cases[2]);
        Assert.Equal(("Échelle", "1/50"), perso.cases[3]);
        Assert.Equal(("Date", "01/01/2001"), perso.cases[4]);
        Assert.Equal(("Dessiné par", "E. Demailly"), perso.cases[5]);
        Assert.Equal(("N° de plan", "CH-12"), perso.cases[6]);
        Assert.Equal(standard.cases[7], perso.cases[7]);          // case absente du modèle : celle du cœur

        Assert.Equal(DXFExport.data(s), DXFExport.data(s, modele: null));
        var dxf = DXFExport.data(s, modele: modele);
        Assert.Contains("CH-12", dxf);
        Assert.DoesNotContain("PID-01", dxf);

        // Options : plan sans la mention « à valider », plan sans cartouche. Par défaut, les deux sont présents.
        const string mention = "valider par un professionnel";
        Assert.Contains(mention, DXFExport.data(s));
        Assert.Contains(mention, dxf);
        Assert.DoesNotContain(mention, DXFExport.data(s, modele: new CartoucheModele { mention = false }));
        var sans = DXFExport.data(s, modele: new CartoucheModele { visible = false });
        Assert.DoesNotContain("PID-01", sans);
        Assert.Contains("NOMENCLATURE", DXFExport.data(s));
        Assert.Equal(DXFExport.data(s).Contains("NOMENCLATURE\n"), sans.Contains("NOMENCLATURE\n"));   // légende et nomenclature conservées
    }

    static void Check(string texte, string what, JsonNode? exp, JsonNode? got)
    {
        var d = ReferenceTests.Diff(exp, got, what);
        Assert.True(d is null, $"« {texte} » {d}");
    }
}
