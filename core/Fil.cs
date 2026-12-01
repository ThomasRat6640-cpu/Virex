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

    /// L'IA n'est pas sûre de ce qu'on lui demande : elle pose une question au lieu de modifier le plan.
    public sealed class Question(string texte) : Exception(texte);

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
        // « les 2 circuits radiateurs », « chaque circuit », « tous les… » : le changement vaut pour tous les circuits du même émetteur
        var mods = Elements(changement["modifier_circuits"]).OfType<JsonObject>().ToList();
        if (Regex.IsMatch(Assistant.norm(demande), @"\b(chaque|tous les|toutes les|les deux|les \d+)\b"))
            foreach (var m in mods.ToList())
            {
                var cible0 = Elements(f["circuits"]).OfType<JsonObject>().FirstOrDefault(c => Cle(c) == Cle(m));
                if (cible0 == null) continue;
                foreach (var autre in Elements(f["circuits"]).OfType<JsonObject>().Where(c => c != cible0 && N(c["emetteur"]) == N(cible0["emetteur"]) && !mods.Any(x => Cle(x) == Cle(c))))
                {
                    var copie = (JsonObject)m.DeepClone(); copie["nom"] = autre["nom"]?.DeepClone(); mods.Add(copie);
                }
            }
        foreach (var m in mods)
        {
            var cible = Elements(f["circuits"]).OfType<JsonObject>().FirstOrDefault(c => Cle(c) == Cle(m));
            if (cible == null) { ch.Add($"Non trouvé : circuit « {m["nom"]} » (rien changé)"); continue; }
            // Seuls les vrais champs d'un circuit sont modifiés (un petit modèle recopie parfois l'exemple : « champ », « nouvelle valeur »)
            foreach (var (k, v) in m.Where(p => p.Key is "nombre" or "kW" or "emetteur" or "vanne" or "pompe" or "pompe_double" or "organes_en_plus"))
            {
                if (v is JsonValue jv && jv.TryGetValue<string>(out var sv) && Assistant.norm(sv).Contains("nouvelle valeur")) continue;
                cible[k] = v?.DeepClone(); ch.Add($"Modifié : circuit « {cible["nom"]} », {k} → {v}");
            }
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
        "modifier_circuits": [ {"nom": "nom exact du circuit dans la fiche", "nombre": 10} ] (champs possibles : nombre, kW, emetteur, vanne, pompe),
        "modifier": { "decouplage" | "regime" | "ecs" | ...: "nouvelle valeur" }.
        "modifier_circuits" peut viser plusieurs circuits : une ligne par circuit, avec son nom exact dans la fiche.
        Exemple : fiche avec les circuits « Circuit 1 » et « Circuit 2 » (radiateurs), demande « 10 radiateurs sur chaque circuit radiateur » →
        {"modifier_circuits": [{"nom": "Circuit 1", "nombre": 10}, {"nom": "Circuit 2", "nombre": 10}]}
        Tout ce que la demande ne cite pas reste tel quel : ne le répète pas. Ne retire rien que la demande ne dise de retirer.
        Si la demande est floue, ou ne dit pas quel circuit ou quel appareil changer, ne change rien et réponds :
        {"question": "ta question courte en français"}.
        """;

    /// Modification par l'IA : la fiche actuelle + la demande → la fiche modifiée, puis le cœur recompose le plan.
    public static Resultat modifier(JsonObject fiche, string demande, string nom, string? dossier = null, IEnumerable<string>? avant = null)
    {
        var consigne = PidCompose.consignePour(demande) + consigneModif;
        var deja = (avant ?? []).Where(x => x.Trim().Length > 0).ToList();
        var question = $"Fiche actuelle (le plan tel qu'il est) :\n{fiche.ToJsonString()}\n"
                     + (deja.Count > 0 ? "Demandes déjà faites sur ce plan, dans l'ordre : " + string.Join(" ; ", deja.Select(d => $"« {d} »")) + "\n" : "")
                     + $"Nouvelle demande : « {demande} »\nRends seulement le changement, en JSON (ou une question si la demande est floue).";
        JsonObject? changement = null;
        foreach (var jetons in new[] { 900, 1600 })
        {
            try { changement = JsonNode.Parse(MoteurIA.demander(consigne, question, json: true, jetons: jetons, propose: dossier)) as JsonObject; }
            catch (System.Text.Json.JsonException) { changement = null; }
            if (changement != null) break;
        }
        if (changement == null) throw new MoteurIA.Erreur("L'IA n'a pas rendu un changement lisible. Reformulez la demande.");
        if (changement["question"] is JsonValue q && q.TryGetValue<string>(out var qt) && qt.Trim().Length > 0 && changement.Count == 1) throw new Question(qt.Trim());
        var (f, ch) = appliquer(fiche, changement, demande);
        var (s, c) = PidCompose.composer(PidCompose.lire(f), nom);
        if (s.items.Count == 0) throw new MoteurIA.Erreur("Après ce changement, il n'y a plus rien à dessiner. Rien n'a été modifié.");
        return new(s, c, f, ch);
    }

    /// Plan sans fiche (dessiné avant le fil, ou sans l'IA) : l'IA range d'abord la description de départ dans une fiche,
    /// puis applique la demande à cette fiche, comme pour un plan composé par l'IA.
    public static Resultat modifierDepuisTexte(string texte, IEnumerable<string> avant, string demande, string nom, string? dossier = null)
    {
        // D'abord la lecture sans IA (celle qui a dessiné le plan) : la fiche décrit exactement le plan affiché.
        var fiche = ficheDepuisTexte(string.Join(", ", new[] { texte }.Concat(avant).Where(x => x.Trim().Length > 0)));
        if (fiche == null) (_, _, fiche) = Ia.composerFiche(string.Join(", ", new[] { texte }.Concat(avant).Where(x => x.Trim().Length > 0)), null, nom, dossier);
        if (fiche == null) throw new MoteurIA.Erreur("Ce plan de froid se modifie sans l'IA : décrivez le changement avec les mots du froid (ex. « ajoute une chambre négative 4 kW »).");
        return modifier(fiche, demande, nom, dossier, avant);
    }

    /// Fiche tirée de la lecture sans IA d'une description (générateur, circuits de radiateurs et de plancher, ballon), ou null si elle n'y suffit pas.
    /// Chaque radiateur lu est un circuit, comme sur le plan dessiné par le générateur.
    public static JsonObject? ficheDepuisTexte(string texte)
    {
        var c = SchemaGenerator.analyser(texte);
        if (c.frigo || c.production == null || c.radiateurs.Count + c.planchers.Count + c.batteries.Count == 0) return null;
        string type = c.production == SchemaGenerator.Production.pac ? "pompe a chaleur" : c.production == SchemaGenerator.Production.groupeFroid ? "groupe froid"
                    : c.production == SchemaGenerator.Production.reseau ? "sous-station" : ("chaudiere " + c.combustible).Trim();
        var gen = new JsonObject { ["type"] = type };
        if (c.puissanceDonnee && c.puissance is double kw) gen["kW"] = kw;
        var circuits = new JsonArray();
        int n = 1;
        foreach (var r in c.radiateurs) circuits.Add(new JsonObject { ["nom"] = $"Radiateurs {n++}", ["emetteur"] = "radiateur", ["nombre"] = 1 });
        n = 1;
        foreach (var p in c.planchers) circuits.Add(new JsonObject { ["nom"] = c.planchers.Count > 1 ? $"Plancher {n++}" : "Plancher", ["emetteur"] = "plancher chauffant", ["nombre"] = 1 });
        n = 1;
        foreach (var b in c.batteries) circuits.Add(new JsonObject { ["nom"] = $"Batterie {n++}", ["emetteur"] = "batterie", ["nombre"] = 1 });
        var f = new JsonObject { ["generateurs"] = new JsonArray(gen), ["circuits"] = circuits };
        if (c.decouplage == SymbolKind.bouteilleMelange) f["decouplage"] = "bouteille";
        if (c.ecs) f["ecs"] = new JsonObject { ["ballon_L"] = c.ballonL, ["bouclage"] = c.bouclageECS, ["solaire_m2"] = c.solaire ? c.surfaceSolaire : 0 };
        return f;
    }

    /// Sans l'IA (froid, ou IA absente) : la description et toutes les demandes, mises bout à bout, redonnent le plan.
    /// Si le plan obtenu est le même qu'avant, la demande n'a pas été comprise : rien ne change.
    public static Resultat parTexte(IEnumerable<string> textes, string nom, Schema? ancien = null)
    {
        var l = textes.Select(x => x.Trim().TrimEnd('.', ',')).Where(x => x.Length > 0).ToList();
        string t = string.Join(", ", l);
        var (s, c) = Ia.froidSansIa(t, nom) ?? SchemaGenerator.generer(t, nom);
        var ch = ancien == null ? [$"Plan recomposé depuis : « {t} »"] : Ecarts(ancien, s);
        if (ancien != null && ch.Count == 0)
            throw new MoteurIA.Erreur($"Je n'ai pas compris « {l.LastOrDefault()} » : le plan ne change pas. Dites quoi ajouter, retirer ou modifier (ex. « 10 radiateurs sur chaque circuit »).");
        return new(s, c, null, ch);
    }

    /// Ce qui a changé entre deux plans, compté par sorte d'appareil (« Ajouté : 4 × Radiateur »).
    public static List<string> Ecarts(Schema avant, Schema apres)
    {
        var a = avant.items.Where(i => i.kind != SymbolKind.noeud).GroupBy(i => i.kind).ToDictionary(g => g.Key, g => g.Count());
        var b = apres.items.Where(i => i.kind != SymbolKind.noeud).GroupBy(i => i.kind).ToDictionary(g => g.Key, g => g.Count());
        var l = new List<string>();
        foreach (var k in a.Keys.Union(b.Keys).OrderBy(k => k.nom))
        {
            int d = b.GetValueOrDefault(k) - a.GetValueOrDefault(k);
            if (d > 0) l.Add($"Ajouté : {d} × {k.nom}"); else if (d < 0) l.Add($"Retiré : {-d} × {k.nom}");
        }
        return l;
    }
}
