// Opérations « schéma électrique » de l'API JSON (app Mac via cl_call ; l'app Windows appelle Elec directement).
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

namespace Virex.Core;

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
            var res = Elec.compute(t);
            return new JsonObject { ["results"] = Elec.resultsJson(res), ["plan"] = Electrique.Plan.json(Electrique.Plan.unifilaire(t, res)), ["note"] = Api.result(Elec.note(t)), ["summary"] = Elec.summary,
                                    ["references"] = strs(Elec.references), ["limits"] = strs(Elec.limits) };
        };
        // { "op": "elec.cablage", "schema": {...schéma P&ID...} } → câblage de la chaufferie + note + texte du tableau électrique
        Api.Extensions["elec.cablage"] = q =>
        {
            // Soit la liste d'appareils ("installation", avec les références de l'utilisateur dans "catalogue"), soit un schéma P&ID ("schema")
            var inst = q["installation"] is JsonObject i ? Cablage.fromJson(i) : Cablage.depuisSchema(Pid.fromJson(q["schema"] as JsonObject ?? new JsonObject()));
            var perso = Cablage.referencesFromJson(q["catalogue"]);
            var cr = Cablage.compute(inst, perso);
            return new JsonObject { ["installation"] = Cablage.toJson(inst), ["results"] = Cablage.resultsJson(cr), ["plan"] = Electrique.Plan.json(Electrique.Plan.cablage(inst, cr)), ["note"] = Api.result(Cablage.note(inst, perso)),
                                    ["summary"] = Cablage.summary, ["references"] = strs(Cablage.references), ["limits"] = strs(Cablage.limits), ["tableau"] = Cablage.texteTableau(inst) };
        };
        // { "op": "elec.cablageCatalogue" } → types d'appareils câblables et références génériques du catalogue chaufferie
        Api.Extensions["elec.cablageCatalogue"] = _ => Cablage.catalogueJson();
        // Tableau tel que réalisé (TableauRealise.cs) : familles d'appareils, ajout, calcul (départs, note, étiquettes), lecture d'une photo
        Api.Extensions["tableau.familles"] = _ => new JsonArray(Tableau.familles.Select(f => (JsonNode)new JsonObject
            { ["id"] = f.id, ["nom"] = f.nom, ["prefixe"] = f.prefixe, ["groupe"] = f.groupe, ["poles"] = strs(f.poles), ["calibre"] = f.calibre, ["courbe"] = f.courbe,
              ["differentiel"] = f.differentiel, ["amont"] = f.amont }).ToArray());
        Api.Extensions["tableau.ajouter"] = q =>
        {
            var t = Tableau.fromJson(q["tableau"] as JsonObject ?? new JsonObject());
            Tableau.ajouter(t, q["famille"]?.GetValue<string>() ?? "disjoncteur");
            return Tableau.toJson(t);
        };
        Api.Extensions["tableau.compute"] = q => tableauCalcule(Tableau.fromJson(q["tableau"] as JsonObject ?? new JsonObject()));
        // { "rangees": [["C16","C20"],["40A 30mA"]] } : textes lus sur la photo, rangée par rangée (reconnaissance de texte de l'appareil)
        Api.Extensions["tableau.marquages"] = q =>
        {
            var rangees = (q["rangees"] as JsonArray ?? []).Select(r => (r as JsonArray ?? []).Select(x => x?.GetValue<string>() ?? "").ToList()).ToList();
            var (t, reste) = Tableau.depuisMarquages(rangees, q["nom"]?.GetValue<string>() ?? "Tableau relevé sur photo");
            var o = tableauCalcule(t); o["nonCompris"] = strs(reste); return o;
        };
        // { "image": base64, "dossier": ... } : photo lue par l'IA embarquée
        Api.Extensions["tableau.lirePhoto"] = q =>
        {
            try
            {
                var img = Convert.FromBase64String(q["image"]?.GetValue<string>() ?? "");
                var rep = MoteurIA.demander(Tableau.consigneLecture, "Voici la photo du tableau. Relève les appareils.", [img], json: true, jetons: 2500, propose: q["dossier"]?.GetValue<string>());
                var (t, verifier) = Tableau.depuisLecture(rep);
                var o = tableauCalcule(t); o["nonCompris"] = strs(verifier); return o;
            }
            catch (MoteurIA.Erreur e) { return new JsonObject { ["erreur"] = e.Message }; }
        };
        // Carte de l'ensoleillement (calculateur photovoltaïque) : départements de France et pays d'Europe calculables, avec leur
        // irradiation sur le plan des panneaux. { "orient": "s", "tilt": 30 }
        Api.Extensions["solaire.carte"] = q =>
        {
            string o = q["orient"]?.GetValue<string>() ?? "s"; double t = q["tilt"] is JsonValue v && v.TryGetValue<double>(out var x) ? x : 30;
            JsonArray contours(List<List<(double lon, double lat)>> l) => new(l.Select(c => (JsonNode)new JsonArray(c.Select(p => (JsonNode)new JsonArray(p.lon, p.lat)).ToArray())).ToArray());
            return new JsonObject
            {
                ["cadre"] = new JsonArray(CarteSolaire.cadre.lonMin, CarteSolaire.cadre.lonMax, CarteSolaire.cadre.latMin, CarteSolaire.cadre.latMax),
                ["departements"] = new JsonArray(CarteSolaire.departements.Select(d => (JsonNode)new JsonObject
                    { ["code"] = d.code, ["nom"] = d.nom, ["h"] = CarteSolaire.irradiationDepartement(d.code, o, t), ["pente"] = d.penteOptimale, ["lon"] = d.lon, ["lat"] = d.lat, ["contours"] = contours(d.contours) }).ToArray()),
                ["pays"] = new JsonArray(CarteSolaire.pays.Select(p => (JsonNode)new JsonObject
                    { ["choix"] = p.choix, ["nom"] = p.nom, ["calculable"] = p.europe && p.hOptimale > 0, ["h"] = p.hOptimale > 0 ? CarteSolaire.irradiationDepartement(p.choix, o, t) : 0,
                      ["lon"] = p.lon, ["lat"] = p.lat, ["contours"] = contours(p.contours) }).ToArray()),
            };
        };
        // { "op": "elec.plan", "vue": "unifilaire" | "cablage" | "tableau", + "tableau" / "installation" / "schema" } → plan en folios (mise en page du cœur)
        Api.Extensions["elec.plan"] = q => Electrique.Plan.json(plan(q));
        // { "op": "elec.dxf", même entrée } → [ texte DXF d'un folio, … ]
        Api.Extensions["elec.dxf"] = q => new JsonArray(Electrique.DxfElec.folios(plan(q)).Select(d => (JsonNode)JsonValue.Create(d)!).ToArray());
        // { "op": "elec.types" } → types de circuits proposés dans la liste
        Api.Extensions["elec.types"] = _ => new JsonArray(Elec.types.Select(t => (JsonNode)new JsonObject
            { ["id"] = t.id, ["label"] = t.label, ["puissance"] = t.puissance, ["section"] = t.section, ["calibre"] = t.calibre, ["typeA"] = t.typeA }).ToArray());
    }

    /// Plan d'une vue, depuis la même entrée que son calcul.
    static Electrique.PlanElec plan(JsonObject q)
    {
        string vue = q["vue"]?.GetValue<string>() ?? "unifilaire";
        // Folios puissance et commande : depuis la chaufferie (installation ou schéma P&ID) ou depuis le tableau du logement
        if (vue == "developpe")
        {
            if (q["installation"] is JsonObject || q["schema"] is JsonObject)
            {
                var ci = q["installation"] is JsonObject ii ? Cablage.fromJson(ii) : Cablage.depuisSchema(Pid.fromJson((JsonObject)q["schema"]!));
                return Electrique.Plan.developpe(ci.name, Cablage.compute(ci, Cablage.referencesFromJson(q["catalogue"])));
            }
            var te = Elec.fromJson(q["tableau"] as JsonObject ?? new JsonObject());
            return Electrique.Plan.developpe(te, Elec.compute(te));
        }
        if (vue == "tableau") { var t = Tableau.fromJson(q["tableau"] as JsonObject ?? new JsonObject()); return Electrique.Plan.tableauRealise(t, Tableau.compute(t)); }
        if (vue == "cablage")
        {
            var inst = q["installation"] is JsonObject i ? Cablage.fromJson(i) : Cablage.depuisSchema(Pid.fromJson(q["schema"] as JsonObject ?? new JsonObject()));
            return Electrique.Plan.cablage(inst, Cablage.compute(inst, Cablage.referencesFromJson(q["catalogue"])));
        }
        var e = Elec.fromJson(q["tableau"] as JsonObject ?? new JsonObject());
        return Electrique.Plan.unifilaire(e, Elec.compute(e));
    }

    /// Tableau calculé : le tableau, ses départs rangés pour le dessin (têtes et aval), la note et les étiquettes.
    static JsonObject tableauCalcule(TableauReel t)
    {
        var r = Tableau.compute(t);
        JsonObject dep(TableauDepart d) => new()
        {
            ["repere"] = d.appareil.repere, ["circuit"] = d.appareil.circuit, ["famille"] = d.famille.id, ["nomFamille"] = d.famille.nom, ["prefixe"] = d.famille.prefixe,
            ["differentiel"] = d.famille.differentiel, ["caracteristiques"] = Tableau.caracteristiques(d.appareil), ["section"] = d.appareil.section,
        };
        var colonnes = new JsonArray();
        foreach (var d in r.departs)
        {
            if (d.famille.amont) colonnes.Add(new JsonObject { ["tete"] = dep(d), ["aval"] = new JsonArray(r.groupes.First(g => g.tete == d).aval.Select(a => (JsonNode)dep(a)).ToArray()) });
            else if (d.amont == null) colonnes.Add(new JsonObject { ["aval"] = new JsonArray(dep(d)) });
        }
        return new JsonObject
        {
            ["tableau"] = Tableau.toJson(t), ["colonnes"] = colonnes, ["plan"] = Electrique.Plan.json(Electrique.Plan.tableauRealise(t, r)), ["alertes"] = strs(r.alertes), ["constats"] = Elec.constatsJson(r.constats), ["modules"] = r.modules, ["rangees"] = r.rangees, ["modulesLibres"] = r.modulesLibres,
            ["note"] = Api.result(Tableau.note(t)),
            ["summary"] = Tableau.summary, ["references"] = strs(Tableau.references), ["limits"] = strs(Tableau.limits),
            ["etiquettes"] = new JsonArray(Tableau.etiquettes(t).Select(e => (JsonNode)new JsonObject
                { ["rangee"] = e.rangee, ["debut"] = e.debut, ["largeur"] = e.largeur, ["repere"] = e.repere, ["texte"] = e.texte, ["caracteristiques"] = e.caracteristiques }).ToArray()),
        };
    }

    static JsonArray strs(IEnumerable<string> v) => new(v.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray());
}
