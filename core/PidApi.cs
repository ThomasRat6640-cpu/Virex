// Opérations P&ID de l'API JSON (appelées par l'app Mac via cl_call ; l'app Windows peut appeler PidCalc/PidGen directement).
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using static Virex.Core.PidCalc;
using static Virex.Core.PidGen;

namespace Virex.Core;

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
        // Après une modification à la main : le cœur renumérote et replace repères et étiquettes (comme l'éditeur Windows)
        Api.Extensions["pid.replacer"] = q => { var s = schema(q); Reperes.numeroter(s); Reperes.placer(s); Reperes.placerTroncons(s); return Pid.toJson(s); };
        Api.Extensions["pid.check"] = q => strs(SchemaGenerator.controler(schema(q)));
        // Vérificateur hydraulique : constats structurés (bloquants d'abord), à afficher sous le schéma
        // Froid : trois niveaux (erreur certaine → « bloquant », avertissement, « impossible » : contrôle impossible, la donnée manquante est dite)
        Api.Extensions["pid.verifier"] = q => { var s = schema(q); return new JsonArray(Hydro.Verificateur.verifier(s).Select(c => (JsonNode)new JsonObject {
            ["regle"] = c.Regle, ["gravite"] = c.Gravite.ToString().ToLowerInvariant(), ["organe"] = c.Organe, ["message"] = c.Message, ["source"] = c.Source })
            .Concat(Froid.VerificateurFroid.verifier(s).Select(c => (JsonNode)new JsonObject {
            ["regle"] = c.Regle, ["gravite"] = c.Niveau switch { Froid.Niveau.ErreurCertaine => "bloquant", Froid.Niveau.Avertissement => "avertissement", Froid.Niveau.ControleImpossible => "impossible", _ => "conseil" },
            ["organe"] = c.Organe, ["message"] = c.Message, ["source"] = c.Source, ["etat"] = c.Phase is { } ph ? Froid.Etats.nom(ph) : null, ["manque"] = c.DonneeManquante })).ToArray()); };
        Api.Extensions["pid.reglesFroid"] = _ => new JsonArray(Froid.ReglesFroid.toutes.Select(r => (JsonNode)new JsonObject { ["id"] = r.Id, ["domaine"] = r.Domaine.ToString(),
            ["contexte"] = r.Contexte, ["enonce"] = r.Enonce, ["niveau"] = r.Niveau.ToString(), ["natureSource"] = r.NatureSource.ToString(), ["fluide"] = r.Fluide,
            ["etats"] = new JsonArray(r.Etats.Select(e => (JsonNode)Froid.Etats.nom(e)).ToArray()), ["source"] = r.Source, ["test"] = r.Test }).ToArray());
        Api.Extensions["pid.regles"] = _ => new JsonObject {
            ["regles"] = new JsonArray(Hydro.Regles.toutes.Select(r => (JsonNode)new JsonObject { ["id"] = r.Id, ["domaine"] = r.Domaine.ToString(), ["contexte"] = r.Contexte,
                ["enonce"] = r.Enonce, ["nature"] = r.Nature.ToString(), ["gravite"] = r.Gravite.ToString(), ["origine"] = r.Origine.ToString(), ["source"] = r.Source, ["test"] = r.Test }).ToArray()),
            ["aTrancher"] = new JsonArray(Hydro.Regles.aTrancher.Select(d => (JsonNode)new JsonObject { ["id"] = d.Id, ["sujet"] = d.Sujet, ["defaut"] = d.Defaut, ["option"] = d.Option, ["sources"] = d.Sources }).ToArray()) };
        Api.Extensions["pid.planPrompt"] = _ => JsonValue.Create(SchemaGenerator.consigneLecturePlan)!;
        // Schéma composé pièce par pièce depuis une fiche (remplie par une IA ou par une interface)
        Api.Extensions["pid.fichePrompt"] = q => JsonValue.Create(PidCompose.consignePour(txt(q, "texte"), plan: q["plan"]?.GetValue<bool>() == true))!;
        Api.Extensions["pid.compose"] = q =>
        {
            var fiche = q["fiche"] is JsonObject o ? o : (JsonNode.Parse(q["fiche"]?.GetValue<string>() ?? "{}") as JsonObject ?? new JsonObject());
            var (s, c) = PidCompose.composer(PidCompose.lire(fiche), q["nom"]?.GetValue<string>());
            return new JsonObject { ["schema"] = Pid.toJson(s), ["comprehension"] = comprehension(c) };
        };
        Api.Extensions["pid.cartouche"] = q =>
        {
            var c = DXFExport.cartouche(schema(q), q["date"]?.GetValue<string>(), modele: modele(q));
            return new JsonObject { ["titre"] = c.titre, ["objet"] = strs(c.objet),
                ["cases"] = new JsonArray(c.cases.Select(x => (JsonNode)new JsonObject { ["titre"] = x.titre, ["valeur"] = x.valeur }).ToArray()) };
        };
        // IA embarquée (core/Ia.cs) : « dossier » = dossier ia livré avec l'app ; erreur rendue dans « erreur ».
        Api.Extensions["ia.etat"] = q => new JsonObject { ["disponible"] = MoteurIA.disponible(txt(q, "dossier")) };
        Api.Extensions["ia.arreter"] = _ => { MoteurIA.arreter(); return new JsonObject(); };
        Api.Extensions["ia.assistant"] = q => ia(() => { var r = Ia.assistant(txt(q, "question") ?? "", txt(q, "dossier"));
            return new JsonObject { ["reponse"] = r.texte, ["calculateurs"] = strs(r.calculateurs), ["schema"] = r.schema }; });
        // { "historique": [{"role":"user","texte":"..."},{"role":"assistant","texte":"..."}], "question": "..." } → réponse de la conversation
        Api.Extensions["ia.discuter"] = q => ia(() =>
        {
            var h = (q["historique"] as JsonArray ?? []).OfType<JsonObject>().Select(m => (txt(m, "role") ?? "user", txt(m, "texte") ?? "")).ToList();
            var r = Ia.discuter(h, txt(q, "question") ?? "", txt(q, "dossier"));
            return new JsonObject { ["reponse"] = r.texte, ["calculateurs"] = strs(r.calculateurs), ["schema"] = r.schema };
        });
        // Lecture d'un toit sur une photo aérienne (photovoltaïque, solaire thermique) : { "image": base64, "demi": m }
        Api.Extensions["ia.lireToit"] = q => ia(() =>
        {
            double demi = q["demi"] is JsonValue v && v.TryGetValue<double>(out var d) ? d : 30;
            var l = LectureToit.demander(Convert.FromBase64String(txt(q, "image") ?? ""), demi, txt(q, "dossier"));
            return new JsonObject
            {
                ["forme"] = l.forme, ["faitage"] = N(l.faitage), ["azimut"] = N(l.azimut), ["orientation"] = l.orientation,
                ["obstacles"] = new JsonArray(l.obstacles.Select(x => (JsonNode)new JsonObject { ["type"] = x.type, ["x"] = x.x, ["y"] = x.y, ["rayon"] = x.rayon }).ToArray()),
                ["ombres"] = strs(l.ombres), ["confiance"] = l.confiance, ["remarque"] = l.remarque,
            };
        });
        Api.Extensions["ia.lirePlan"] = q => ia(() => lecture(Ia.lirePlan(Convert.FromBase64String(txt(q, "image") ?? ""), txt(q, "dossier"))));
        Api.Extensions["ia.decouper"] = q => ia(() => lecture(Ia.decouper(txt(q, "texte") ?? "")));
        Api.Extensions["ia.reformuler"] = q => ia(() => lecture(Ia.reformuler(txt(q, "texte") ?? "", txt(q, "dossier"))));
        Api.Extensions["ia.composer"] = q => ia(() =>
        {
            var img = txt(q, "image") is { Length: > 0 } b ? Convert.FromBase64String(b) : null;
            var (s, c, f) = Ia.composerFiche(txt(q, "texte"), img, txt(q, "nom"), txt(q, "dossier"));
            return new JsonObject { ["schema"] = Pid.toJson(s), ["comprehension"] = comprehension(c), ["fiche"] = f?.DeepClone() };
        });
        // Fil du plan. { "fiche": {...}, "demande": "...", "nom": "..." } → le plan modifié, seulement ce que la demande dit (Fil.cs)
        // Sans fiche : { "texte": description de départ, "avant": [demandes déjà faites], ... } → l'IA range d'abord la fiche.
        // Si l'IA a une question (demande floue), la réponse est { "question": "..." } et le plan ne change pas.
        Api.Extensions["ia.modifier"] = q =>
        {
            try
            {
                var avant = (q["avant"] as JsonArray ?? []).Select(x => x?.GetValue<string>() ?? "").ToList();
                return ia(() => resultatFil(q["fiche"] is JsonObject f
                    ? Fil.modifier(f, txt(q, "demande") ?? "", txt(q, "nom") ?? "Schéma", txt(q, "dossier"), avant)
                    : Fil.modifierDepuisTexte(txt(q, "texte") ?? "", avant, txt(q, "demande") ?? "", txt(q, "nom") ?? "Schéma", txt(q, "dossier"))));
            }
            catch (Fil.Question e) { return new JsonObject { ["question"] = e.Message }; }
        };
        // { "textes": ["description", "demande 1", ...], "nom": "..." } → le plan recomposé sans l'IA (froid, plan sans fiche)
        Api.Extensions["pid.filTexte"] = q => ia(() => resultatFil(Fil.parTexte((q["textes"] as JsonArray ?? []).Select(x => x?.GetValue<string>() ?? ""), txt(q, "nom") ?? "Schéma",
                                                                         q["schema"] is JsonObject a ? Pid.fromJson(a) : null)));
        // { "op": "pid.rubrique", "schema": {...} } → "eauChaude" | "eauGlacee" | "mixte" | "frigo"
        Api.Extensions["pid.rubrique"] = q => JsonValue.Create(Rubriques.de(schema(q)))!;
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

    static string? txt(JsonObject q, string k) => q[k] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
    static JsonObject lecture(Ia.Lecture l) => new() { ["description"] = l.description, ["aVerifier"] = strs(l.aVerifier) };
    /// Appel de l'IA : une erreur prévue (IA absente, réponse illisible) revient en clair dans « erreur ».
    static JsonObject resultatFil(Fil.Resultat r) => new()
    {
        ["schema"] = Pid.toJson(r.schema), ["comprehension"] = comprehension(r.compris), ["fiche"] = r.fiche?.DeepClone(),
        ["changements"] = strs(r.changements),
    };

    static JsonObject ia(Func<JsonObject> f) { try { return f(); } catch (MoteurIA.Erreur e) { return new JsonObject { ["erreur"] = e.Message }; } catch (System.Text.Json.JsonException) { return new JsonObject { ["erreur"] = "L'IA n'a pas rendu une réponse lisible. Reformulez la demande." }; } }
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
