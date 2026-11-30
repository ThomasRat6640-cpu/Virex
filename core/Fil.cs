// Fil d'un plan : la fiche de départ et chaque demande de modification, dans l'ordre. Une modification ne refait pas le plan :
// l'IA rend seulement le changement (ajouter, retirer, modifier), le cœur l'applique à la fiche actuelle et garde tout le reste.
// Garde-fou : rien n'est retiré si la demande ne dit pas de retirer ; une fiche entière rendue par l'IA ne sert qu'à ajouter.
// Sans fiche (froid, plan dessiné sans l'IA) : le plan est recomposé depuis la description et toutes les demandes mises bout à bout.
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using static Virex.Core.PidGen;

namespace Virex.Core;

public static class Fil
{
    public sealed record Resultat(Schema schema, SchemaGenerator.Comprehension compris, JsonObject? fiche, List<string> changements);

    /// La demande parle-t-elle de retirer quelque chose ?
    public static bool retrait(string demande) => Regex.IsMatch(Assistant.norm(demande), @"\b(retire\w*|enleve\w*|supprim\w*|sans|plus de|pas de|ote\w*)\b");

    static string N(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? Assistant.norm(s) : "";
    static string Cle(JsonNode? c) => c is JsonObject o ? N(o["nom"]) : N(c);
    static string CleGen(JsonNode? g) => g is JsonObject o ? N(o["type"]) + "|" + N(o["kW"]?.ToString()) : N(g);
    static JsonArray Liste(JsonObject f, string k) => f[k] as JsonArray ?? (JsonArray)(f[k] = new JsonArray());
    static IEnumerable<JsonNode?> Elements(JsonNode? n) => n is JsonArray a ? a : n == null ? [] : [n];

    static string Decrire(JsonNode? c)
    {
        if (c is not JsonObject o) return $"« {c} »";
        static bool Rien(JsonNode? n) => n == null || n.ToString() is "" or "0";
        var details = new[] { N(o["emetteur"]), Rien(o["nombre"]) ? "" : o["nombre"] + " émetteur(s)", Rien(o["kW"]) ? "" : o["kW"] + " kW" }.Where(x => x.Length > 0);
        return $"« {(o["nom"] ?? o["type"])?.ToString()} » ({string.Join(", ", details)})";
    }

    /// Applique un changement à la fiche (copie) et dit ce qui a changé. Lève une erreur si rien n'a changé.
    public static (JsonObject fiche, List<string> changements) appliquer(JsonObject ficheActuelle, JsonObject changement, string demande)
    {
        var f = (JsonObject)ficheActuelle.DeepClone();
        var ch = new List<string>();
        bool peutRetirer = retrait(demande);

        // L'IA a rendu une fiche entière au lieu du seul changement : on n'en garde que les ajouts (et les retraits si la demande en parle)
        if (changement["generateurs"] != null || changement["circuits"] != null)
        {
            var c = new JsonObject();
            var circ = Elements(changement["circuits"]).ToList();
            var gens = Elements(changement["generateurs"]).ToList();
            c["ajouter_circuits"] = new JsonArray(circ.Where(x => !Elements(f["circuits"]).Any(y => Cle(y) == Cle(x))).Select(x => x?.DeepClone()).ToArray());
            c["ajouter_generateurs"] = new JsonArray(gens.Where(x => !Elements(f["generateurs"]).Any(y => CleGen(y) == CleGen(x))).Select(x => x?.DeepClone()).ToArray());
            if (peutRetirer && changement["circuits"] != null)
                c["retirer_circuits"] = new JsonArray(Elements(f["circuits"]).Where(y => !circ.Any(x => Cle(x) == Cle(y))).Select(y => (JsonNode)JsonValue.Create(y is JsonObject o ? o["nom"]?.ToString() ?? "" : y?.ToString() ?? "")!).ToArray());
            var mod = new JsonObject();
            foreach (var k in new[] { "decouplage", "montage_cascade", "regime", "regime_primaire", "free_cooling" })
                if (changement[k] is JsonNode v && N(v).Length > 0 && N(v) != N(f[k])) mod[k] = v.DeepClone();
            if (mod.Count > 0) c["modifier"] = mod;
            changement = c;
        }

        foreach (var g in Elements(changement["ajouter_generateurs"])) { Liste(f, "generateurs").Add(g?.DeepClone()); ch.Add("Ajouté : générateur " + Decrire(g)); }
        foreach (var c in Elements(changement["ajouter_circuits"])) { Liste(f, "circuits").Add(c?.DeepClone()); ch.Add("Ajouté : circuit " + Decrire(c)); }
        foreach (var m in Elements(changement["modifier_circuits"]).OfType<JsonObject>())
        {
            var cible = Elements(f["circuits"]).OfType<JsonObject>().FirstOrDefault(c => Cle(c) == Cle(m));
            if (cible == null) { ch.Add($"Non trouvé : circuit « {m["nom"]} » (rien changé)"); continue; }
            foreach (var (k, v) in m.Where(p => p.Key != "nom")) { cible[k] = v?.DeepClone(); ch.Add($"Modifié : circuit « {cible["nom"]} », {k} → {v}"); }
        }
        if (changement["modifier"] is JsonObject md)
            foreach (var (k, v) in md)
            {
                if (k is "generateurs" or "circuits") continue;
                if (k == "ecs" && v is JsonObject e && f["ecs"] is JsonObject ea) { foreach (var (ek, ev) in e) ea[ek] = ev?.DeepClone(); }
                else f[k] = v?.DeepClone();
                ch.Add($"Modifié : {k} → {v?.ToJsonString().Trim('"')}");
            }
        foreach (var (cle, nomListe, quoi) in new[] { ("retirer_circuits", "circuits", "circuit"), ("retirer_generateurs", "generateurs", "générateur") })
            foreach (var r in Elements(changement[cle]))
            {
                if (!peutRetirer) { ch.Add($"Gardé : {quoi} « {r} » (la demande ne dit pas de le retirer)"); continue; }
                var l = Liste(f, nomListe);
                string k = N(r);
                var x = l.FirstOrDefault(y => (nomListe == "circuits" ? Cle(y) : N(y is JsonObject o ? o["type"] : y)).Contains(k) && k.Length > 0);
                if (x == null) { ch.Add($"Non trouvé : {quoi} « {r} » (rien retiré)"); continue; }
                l.Remove(x); ch.Add($"Retiré : {quoi} {Decrire(x)}");
            }
        if (!ch.Any(c => c.StartsWith("Ajouté") || c.StartsWith("Modifié") || c.StartsWith("Retiré")))
            throw new MoteurIA.Erreur("L'IA n'a rien changé au plan." + (ch.Count > 0 ? " " + string.Join(" ; ", ch) : "") + " Reformulez la demande.");
        return (f, ch);
    }

    const string consigneModif = """

        MODIFICATION D'UN PLAN EXISTANT. On te donne la fiche actuelle et une demande. Ne refais pas la fiche.
        Réponds UNIQUEMENT par un objet JSON avec seulement ce qui change, parmi ces clés :
        "ajouter_generateurs": [ {fiche de générateur} ], "retirer_generateurs": ["type"],
        "ajouter_circuits": [ {fiche de circuit} ], "retirer_circuits": ["nom du circuit"],
        "modifier_circuits": [ {"nom": "nom exact du circuit", "champ": "nouvelle valeur"} ],
        "modifier": { "decouplage" | "regime" | "ecs" | ...: "nouvelle valeur" }.
        Tout ce que la demande ne cite pas reste tel quel : ne le répète pas. Ne retire rien que la demande ne dise de retirer.
        """;

    /// Modification par l'IA : la fiche actuelle + la demande → la fiche modifiée, puis le cœur recompose le plan.
    public static Resultat modifier(JsonObject fiche, string demande, string nom, string? dossier = null)
    {
        var consigne = PidCompose.consignePour(demande) + consigneModif;
        var question = $"Fiche actuelle :\n{fiche.ToJsonString()}\nDemande : « {demande} »\nRends seulement le changement, en JSON.";
        JsonObject? changement = null;
        foreach (var jetons in new[] { 900, 1600 })
        {
            try { changement = JsonNode.Parse(MoteurIA.demander(consigne, question, json: true, jetons: jetons, propose: dossier)) as JsonObject; }
            catch (System.Text.Json.JsonException) { changement = null; }
            if (changement != null) break;
        }
        if (changement == null) throw new MoteurIA.Erreur("L'IA n'a pas rendu un changement lisible. Reformulez la demande.");
        var (f, ch) = appliquer(fiche, changement, demande);
        var (s, c) = PidCompose.composer(PidCompose.lire(f), nom);
        if (s.items.Count == 0) throw new MoteurIA.Erreur("Après ce changement, il n'y a plus rien à dessiner. Rien n'a été modifié.");
        return new(s, c, f, ch);
    }

    /// Sans fiche : la description et toutes les demandes, mises bout à bout, redonnent le plan (froid, plan dessiné sans l'IA).
    public static Resultat parTexte(IEnumerable<string> textes, string nom)
    {
        string t = string.Join(", ", textes.Select(x => x.Trim().TrimEnd('.', ',')).Where(x => x.Length > 0));
        var (s, c) = Ia.froidSansIa(t, nom) ?? SchemaGenerator.generer(t, nom);
        return new(s, c, null, [$"Plan recomposé depuis : « {t} »"]);
    }
}
