// Opérations « schéma électrique » de l'API JSON (app Mac via cl_call ; l'app Windows appelle Elec directement).
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

namespace CalculLibre.Core;

public static class ElecApi
{
    [ModuleInitializer]
    internal static void Register()
    {
        // { "op": "elec.generate", "texte": "...", "nom": "..." } → tableau + ce qui a été compris
        Api.Extensions["elec.generate"] = q =>
        {
            var (t, c) = Elec.generer(q["texte"]?.GetValue<string>() ?? "", q["nom"]?.GetValue<string>());
            return new JsonObject { ["tableau"] = Elec.toJson(t), ["comprehension"] = new JsonObject { ["lignes"] = strs(c.lignes), ["hypotheses"] = strs(c.hypotheses), ["questions"] = strs(c.questions) } };
        };
        // { "op": "elec.compute", "tableau": {...} } → résultats pour le dessin + note de calcul
        Api.Extensions["elec.compute"] = q =>
        {
            var t = Elec.fromJson(q["tableau"] as JsonObject ?? new JsonObject());
            return new JsonObject { ["results"] = Elec.resultsJson(Elec.compute(t)), ["note"] = Api.result(Elec.note(t)), ["summary"] = Elec.summary,
                                    ["references"] = strs(Elec.references), ["limits"] = strs(Elec.limits) };
        };
        // { "op": "elec.cablage", "schema": {...schéma P&ID...} } → câblage de la chaufferie + note + texte du tableau électrique
        Api.Extensions["elec.cablage"] = q =>
        {
            // Soit la liste d'appareils ("installation", avec les références de l'utilisateur dans "catalogue"), soit un schéma P&ID ("schema")
            var inst = q["installation"] is JsonObject i ? Cablage.fromJson(i) : Cablage.depuisSchema(Pid.fromJson(q["schema"] as JsonObject ?? new JsonObject()));
            var perso = Cablage.referencesFromJson(q["catalogue"]);
            return new JsonObject { ["installation"] = Cablage.toJson(inst), ["results"] = Cablage.resultsJson(Cablage.compute(inst, perso)), ["note"] = Api.result(Cablage.note(inst, perso)),
                                    ["summary"] = Cablage.summary, ["references"] = strs(Cablage.references), ["limits"] = strs(Cablage.limits), ["tableau"] = Cablage.texteTableau(inst) };
        };
        // { "op": "elec.cablageCatalogue" } → types d'appareils câblables et références génériques du catalogue chaufferie
        Api.Extensions["elec.cablageCatalogue"] = _ => Cablage.catalogueJson();
        // { "op": "elec.types" } → types de circuits proposés dans la liste
        Api.Extensions["elec.types"] = _ => new JsonArray(Elec.types.Select(t => (JsonNode)new JsonObject
            { ["id"] = t.id, ["label"] = t.label, ["puissance"] = t.puissance, ["section"] = t.section, ["calibre"] = t.calibre, ["typeA"] = t.typeA }).ToArray());
    }

    static JsonArray strs(IEnumerable<string> v) => new(v.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray());
}
