// Le cœur C# doit donner exactement les résultats de l'app Mac (reference.json, généré par
// « CalculLibre --reference »). Toute différence de texte ou de chiffre fait échouer le test.
using System.Text.Json.Nodes;
using CalculLibre.Core;
using Xunit;

public class ReferenceTests
{
    static readonly JsonObject Ref = (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "reference", "reference.json")))!;
    static IEnumerable<JsonObject> Calcs => ((JsonArray)Ref["calculators"]!).Select(n => (JsonObject)n!);

    public static IEnumerable<object[]> Ids => Calcs.Select(c => new object[] { (string)c["id"]! });

    /// Compare deux arbres JSON ; les nombres à 1e-9 près (relatif). Renvoie le premier écart.
    public static string? Diff(JsonNode? a, JsonNode? b, string path = "")
    {
        if (a is null || b is null)
        {
            bool aNull = a is null || (a is JsonValue && a.ToJsonString() == "null");
            bool bNull = b is null || (b is JsonValue && b.ToJsonString() == "null");
            return aNull == bNull ? null : $"{path} : attendu {a?.ToJsonString() ?? "null"}, obtenu {b?.ToJsonString() ?? "null"}";
        }
        switch (a)
        {
            case JsonObject oa:
                if (b is not JsonObject ob) return $"{path} : objet attendu";
                foreach (var k in oa.Select(p => p.Key).Union(ob.Select(p => p.Key)))
                    if (Diff(oa[k], ob[k], path + "." + k) is string d) return d;
                return null;
            case JsonArray xa:
                if (b is not JsonArray xb) return $"{path} : tableau attendu";
                if (xa.Count != xb.Count) return $"{path} : {xa.Count} éléments attendus, {xb.Count} obtenus";
                for (int k = 0; k < xa.Count; k++) if (Diff(xa[k], xb[k], $"{path}[{k}]") is string d) return d;
                return null;
            default:
                var va = (JsonValue)a; var vb = b as JsonValue;
                if (vb is null) return $"{path} : valeur attendue";
                if (va.TryGetValue<double>(out var da) && vb.TryGetValue<double>(out var db))
                    return Math.Abs(da - db) <= 1e-9 * Math.Max(1, Math.Abs(da)) ? null : $"{path} : attendu {da:R}, obtenu {db:R}";
                return a.ToJsonString() == b.ToJsonString() ? null : $"{path} : attendu {a.ToJsonString()}, obtenu {b.ToJsonString()}";
        }
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void MemeResultatQueLeMac(string id)
    {
        var c = Catalog.calculator(id);
        if (c is null) return;   // pas encore porté : couvert par TousLesCalculateursSontPortes
        var r = Calcs.First(x => (string)x["id"]! == id);
        var meta = Api.meta(c); meta.Remove("module");
        foreach (var k in new[] { "title", "category", "summary", "references", "limits", "collapsedGroups", "fields" })
            Assert.True(Diff(r[k], meta[k], k) is null, $"{id} {Diff(r[k], meta[k], k)}");
        foreach (var cas in ((JsonArray)r["cases"]!).Select(n => (JsonObject)n!))
        {
            var got = Api.compute(c, (JsonObject)cas["values"]!.DeepClone());
            var d = Diff(cas["visible"], got["visible"], "visible") ?? Diff(cas["result"], got["result"], "result");
            Assert.True(d is null, $"{id} [{cas["name"]}] {d}");
        }
    }

    [Fact]
    public void TousLesCalculateursSontPortes()
    {
        var manquants = Calcs.Select(c => (string)c["id"]!).Where(id => Catalog.calculator(id) is null).ToList();
        Assert.True(manquants.Count == 0, $"{manquants.Count} calculateurs à porter : {string.Join(", ", manquants.Take(20))}");
    }

    [Fact]
    public void MemeOrdreQueLeMac()
    {
        var attendu = Calcs.Select(c => (string)c["id"]!).Where(id => Catalog.calculator(id) != null).ToList();
        Assert.Equal(attendu, Catalog.all.Select(c => c.id).ToList());
    }
}
