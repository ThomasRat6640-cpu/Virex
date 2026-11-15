// Opérations P&ID de l'API JSON (appelées par l'app Mac via cl_call ; l'app Windows peut appeler PidCalc/PidGen directement).
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using static CalculLibre.Core.PidCalc;
using static CalculLibre.Core.PidGen;

namespace CalculLibre.Core;

public static class PidApi
{
    [ModuleInitializer]
    internal static void Register()
    {
        Api.Extensions["pid.symbols"] = _ => new JsonObject { ["symbols"] = Pid.symbolsJson(), ["roles"] = Pid.rolesJson() };
        Api.Extensions["pid.data"] = _ => data();
        Api.Extensions["pid.generate"] = q =>
        {
            var (s, c) = SchemaGenerator.generer(q["texte"]?.GetValue<string>() ?? "", q["nom"]?.GetValue<string>());
            return new JsonObject { ["schema"] = Pid.toJson(s), ["comprehension"] = comprehension(c) };
        };
        Api.Extensions["pid.analyse"] = q => comprehension(SchemaGenerator.analyser(q["texte"]?.GetValue<string>() ?? ""));
        Api.Extensions["pid.autoDN"] = q => { var s = schema(q); SchemaGenerator.autoDN(s); return Pid.toJson(s); };
        Api.Extensions["pid.compute"] = q => { var s = schema(q); var r = SchemaCalc.compute(s); return new JsonObject { ["results"] = results(r), ["tables"] = tables(SchemaCalc.tables(s, r)) }; };
        Api.Extensions["pid.note"] = q =>
        {
            var n = new SchemaNote(schema(q));
            return new JsonObject { ["result"] = Api.result(n.compute(new Inputs([], []))), ["summary"] = n.summary, ["hypotheses"] = new JsonArray(n.hypotheses().Select(x => (JsonNode)strs(x)).ToArray()), ["references"] = strs(n.references), ["limits"] = strs(n.limits) };
        };
        Api.Extensions["pid.check"] = q => strs(SchemaGenerator.controler(schema(q)));
        Api.Extensions["pid.planPrompt"] = _ => JsonValue.Create(SchemaGenerator.consigneLecturePlan)!;
        Api.Extensions["pid.cartouche"] = q =>
        {
            var c = DXFExport.cartouche(schema(q), q["date"]?.GetValue<string>(), modele: modele(q));
            return new JsonObject { ["titre"] = c.titre, ["objet"] = strs(c.objet),
                ["cases"] = new JsonArray(c.cases.Select(x => (JsonNode)new JsonObject { ["titre"] = x.titre, ["valeur"] = x.valeur }).ToArray()) };
        };
        Api.Extensions["pid.dxf"] = q => JsonValue.Create(DXFExport.data(schema(q), modele: modele(q)))!;
    }

    /// Cartouche personnalisé facultatif : { "modele": { "titre": "...", "cases": [ { "titre": "...", "valeur": "..." }, … ], "visible": true, "mention": true } }.
    static CartoucheModele? modele(JsonObject q)
    {
        if (q["modele"] is not JsonObject m) return null;
        string S(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";
        bool B(JsonNode? n) => !(n is JsonValue v && v.TryGetValue<bool>(out var b)) || b;   // absent = vrai
        return new CartoucheModele(S(m["titre"]), (m["cases"] as JsonArray ?? []).Select(x => (S(x?["titre"]), S(x?["valeur"]))).ToList())
        { visible = B(m["visible"]), mention = B(m["mention"]) };
    }

    static Schema schema(JsonObject q) => Pid.fromJson(q["schema"] as JsonObject ?? new JsonObject());
    static JsonArray strs(IEnumerable<string> v) => new(v.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray());
    static JsonNode? N(double? d) => d is double v ? JsonValue.Create(v) : null;

    static JsonObject comprehension(SchemaGenerator.Comprehension c) => new()
    { ["lignes"] = strs(c.lignes), ["hypotheses"] = strs(c.hypotheses), ["questions"] = strs(c.questions) };

    static JsonArray tables(List<ResultTable> ts) => new(ts.Select(t => (JsonNode)new JsonObject { ["title"] = t.title, ["headers"] = strs(t.headers),
        ["rows"] = new JsonArray(t.rows.Select(r => (JsonNode)strs(r)).ToArray()), ["highlightRow"] = t.highlightRow }).ToArray());

    static JsonObject data() => new()
    {
        ["materiaux"] = new JsonArray(Tubes.materiaux.Select(m => (JsonNode)new JsonObject { ["id"] = m.id, ["nom"] = m.nom, ["rugosite"] = m.rugosite }).ToArray()),
        ["tubes"] = new JsonObject(Tubes.liste.Select(kv => new KeyValuePair<string, JsonNode?>(kv.Key,
            new JsonArray(kv.Value.Select(t => (JsonNode)new JsonObject { ["nom"] = t.nom, ["di"] = t.di }).ToArray())))),
        ["hydrauliques"] = new JsonArray(Fluides.hydrauliques.Select(f => (JsonNode)new JsonObject { ["id"] = f.id, ["nom"] = f.nom }).ToArray()),
        ["frigorigenes"] = new JsonArray(Fluides.frigorigenes.Select(f => (JsonNode)new JsonObject { ["id"] = f.id, ["nom"] = f.nom }).ToArray()),
    };

    /// Résultats : éléments repérés par leur identifiant (UUID du schéma).
    public static JsonObject results(SchemaResults r) => new()
    {
        ["pipes"] = new JsonObject(r.pipes.Select(kv => new KeyValuePair<string, JsonNode?>(kv.Key, new JsonObject {
            ["debit"] = kv.Value.debit, ["masse"] = kv.Value.masse, ["vitesse"] = kv.Value.vitesse, ["reynolds"] = kv.Value.reynolds, ["r"] = kv.Value.r,
            ["dpLin"] = kv.Value.dpLin, ["zeta"] = kv.Value.zeta, ["dpSing"] = kv.Value.dpSing, ["dpEquip"] = kv.Value.dpEquip, ["puissance"] = kv.Value.puissance,
            ["vMin"] = kv.Value.vMin, ["vMax"] = kv.Value.vMax, ["sens"] = kv.Value.sens }))),
        ["equip"] = new JsonArray(r.equip.Select(e => (JsonNode)new JsonObject { ["item"] = e.item.id, ["debit"] = e.debit, ["dp"] = e.dp }).ToArray()),
        ["chemins"] = new JsonArray(r.chemins.Select(c => (JsonNode)new JsonObject {
            ["terminal"] = c.terminal.id, ["pompe"] = c.pompe.id, ["debit"] = c.debit, ["pipes"] = strs(c.pipes), ["items"] = strs(c.items),
            ["longueur"] = c.longueur, ["coudes"] = c.coudes, ["dpTuyaux"] = c.dpTuyaux, ["dpOrganes"] = c.dpOrganes, ["ecart"] = c.ecart,
            ["ta"] = c.ta?.id, ["kvReglage"] = N(c.kvReglage) }).ToArray()),
        ["pompes"] = new JsonArray(r.pompes.Select(p => (JsonNode)new JsonObject { ["pompe"] = p.pompe.id, ["label"] = p.pompe.label, ["debit"] = p.debit,
            ["hmt"] = p.hmt, ["dp"] = p.dp, ["indice"] = p.indice, ["hmtMesuree"] = N(p.hmtMesuree) }).ToArray()),
        ["ta"] = new JsonArray(r.ta.Select(t => (JsonNode)new JsonObject { ["item"] = t.item.id, ["debit"] = t.debit, ["kvNecessaire"] = t.kvNecessaire,
            ["modele"] = t.modele, ["kvs"] = t.kvs, ["ouverture"] = t.ouverture, ["dpVanne"] = t.dpVanne, ["reglage"] = t.reglage }).ToArray()),
        ["hmt"] = r.hmt, ["dpIndice"] = r.dpIndice, ["debitPompe"] = r.debitPompe, ["alertes"] = strs(r.alertes),
    };
}
