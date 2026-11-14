// Point d'entrée unique du cœur : une requête JSON → une réponse JSON.
// L'app Mac l'appelle par la bibliothèque native (cl_call), l'app Windows peut l'appeler directement en C#.
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CalculLibre.Core;

public static class Api
{
    // MARK: Sérialisation

    public static JsonObject value(Value v) => v.kind switch
    {
        ValueKind.number => new JsonObject { ["n"] = v.d },
        ValueKind.text => new JsonObject { ["s"] = v.s },
        _ => new JsonObject { ["b"] = v.b },
    };
    public static Value parseValue(JsonNode? n)
    {
        if (n is JsonObject o)
        {
            if (o["n"] is JsonNode d) return Value.number(d.GetValue<double>());
            if (o["s"] is JsonNode s) return Value.text(s.GetValue<string>());
            if (o["b"] is JsonNode b) return Value.@bool(b.GetValue<bool>());
        }
        return Value.number(0);
    }
    static JsonArray strs(IEnumerable<string> s) => new(s.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray());

    public static JsonObject field(Field f)
    {
        var d = new JsonObject { ["id"] = f.id, ["label"] = f.label, ["group"] = f.group, ["default"] = value(f.defaultValue), ["help"] = f.help, ["kind"] = f.kind.ToString() };
        switch (f.kind)
        {
            case FieldKind.number: d["unit"] = f.unit; d["min"] = f.min; d["max"] = f.max; d["step"] = f.step; break;
            case FieldKind.choice: d["choices"] = new JsonArray(f.choices.Select(c => (JsonNode)new JsonObject { ["id"] = c.id, ["label"] = c.label }).ToArray()); break;
        }
        return d;
    }

    public static JsonObject result(CalcResult r) => new()
    {
        ["keyResults"] = new JsonArray(r.keyResults.Select(k => (JsonNode)new JsonObject { ["label"] = k.label, ["value"] = k.value, ["unit"] = k.unit, ["highlight"] = k.highlight }).ToArray()),
        ["checks"] = new JsonArray(r.checks.Select(c => (JsonNode)new JsonObject { ["label"] = c.label, ["computed"] = c.computed, ["limit"] = c.limit, ["status"] = c.status.ToString() }).ToArray()),
        ["steps"] = new JsonArray(r.steps.Select(s => (JsonNode)new JsonObject { ["label"] = s.label, ["formula"] = s.formula, ["substituted"] = s.substituted, ["result"] = s.result }).ToArray()),
        ["tables"] = new JsonArray(r.tables.Select(t => (JsonNode)new JsonObject { ["title"] = t.title, ["headers"] = strs(t.headers),
            ["rows"] = new JsonArray(t.rows.Select(row => (JsonNode)strs(row)).ToArray()), ["highlightRow"] = t.highlightRow }).ToArray()),
        ["notes"] = strs(r.notes),
        ["charts"] = new JsonArray(r.charts.Select(c => (JsonNode)new JsonObject { ["title"] = c.title, ["pressure"] = c.pressure, ["comfort"] = c.comfort,
            ["points"] = new JsonArray(c.points.Select(p => (JsonNode)new JsonObject { ["label"] = p.label, ["t"] = p.t, ["w"] = p.w }).ToArray()),
            ["segments"] = new JsonArray(c.segments.Select(s => (JsonNode)new JsonObject { ["from"] = s.from, ["to"] = s.to, ["label"] = s.label, ["dashed"] = s.dashed }).ToArray()) }).ToArray()),
        ["figures"] = new JsonArray(r.figures.Select(f => (JsonNode)new JsonObject { ["title"] = f.title, ["aspect"] = f.aspect, ["legend"] = strs(f.legend),
            ["kind"] = f.kind, ["args"] = f.args.DeepClone() }).ToArray()),
        ["error"] = r.error,
    };

    public static JsonObject meta(Calculator c) => new()
    {
        ["id"] = c.id, ["module"] = Catalog.moduleOf(c), ["title"] = c.title, ["category"] = c.category.id, ["summary"] = c.summary,
        ["references"] = strs(c.references), ["limits"] = strs(c.limits), ["collapsedGroups"] = strs(c.collapsedGroups),
        ["fields"] = new JsonArray(c.fields.Select(f => (JsonNode)field(f)).ToArray()),
    };

    public static Inputs inputs(Calculator c, JsonObject? values)
    {
        var vals = c.defaults;
        if (values != null) foreach (var (k, v) in values) vals[k] = parseValue(v);
        return new Inputs(vals, c.fields);
    }

    /// Calcul complet : résultat + champs visibles pour cette saisie.
    public static JsonObject compute(Calculator c, JsonObject? values)
    {
        var inp = inputs(c, values);
        return new JsonObject { ["result"] = result(c.compute(inp)), ["visible"] = strs(c.fields.Where(f => c.isVisible(f, inp)).Select(f => f.id)) };
    }

    // MARK: Requêtes

    /// { "op": "catalog" } | { "op": "compute", "id": "...", "values": {...} }
    public static string call(string request)
    {
        try
        {
            var q = JsonNode.Parse(request) as JsonObject ?? throw new Exception("requête invalide");
            string op = q["op"]?.GetValue<string>() ?? "";
            JsonNode res;
            switch (op)
            {
                case "catalog":
                    res = new JsonObject { ["calculators"] = new JsonArray(Catalog.all.Select(c => (JsonNode)meta(c)).ToArray()),
                                           ["categories"] = new JsonArray(Cat.all.Select(k => (JsonNode)new JsonObject { ["id"] = k.id, ["name"] = k.name, ["symbol"] = k.symbol, ["pole"] = k.pole }).ToArray()) };
                    break;
                case "compute":
                    var id = q["id"]?.GetValue<string>() ?? "";
                    var c = Catalog.calculator(id) ?? throw new Exception("calculateur inconnu : " + id);
                    res = compute(c, q["values"] as JsonObject);
                    break;
                default:
                    if (Extensions.TryGetValue(op, out var f)) { res = f(q); break; }
                    throw new Exception("opération inconnue : " + op);
            }
            return res.ToJsonString();
        }
        catch (Exception e)
        {
            return new JsonObject { ["exception"] = e.Message }.ToJsonString();
        }
    }

    /// Autres opérations (schémas P&ID…), enregistrées par leur module.
    public static readonly Dictionary<string, Func<JsonObject, JsonNode>> Extensions = new();

    // MARK: Bibliothèque native (app Mac)

    [UnmanagedCallersOnly(EntryPoint = "cl_call")]
    public static nint NativeCall(nint request)
    {
        var s = Marshal.PtrToStringUTF8(request) ?? "";
        return Marshal.StringToCoTaskMemUTF8(call(s));
    }

    [UnmanagedCallersOnly(EntryPoint = "cl_free")]
    public static void NativeFree(nint p) => Marshal.FreeCoTaskMem(p);
}

public static partial class Catalog
{
    public static Calculator? calculator(string id) => all.FirstOrDefault(c => c.id == id);
    public static List<Calculator> inCategory(Category c) => all.Where(k => k.category.id == c.id).ToList();
}
