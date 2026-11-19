// Schéma composé pièce par pièce depuis une « fiche » : générateurs (un ou plusieurs en cascade), découplage,
// circuits (chacun avec ses émetteurs, sa pompe, sa vanne 3 voies, ses organes en plus), eau chaude sanitaire.
// La fiche vient d'une IA (qui range ce que l'utilisateur décrit) ou d'une interface ; le tracé et la doctrine restent ici.
using System.Globalization;
using System.Text.Json.Nodes;
using static CalculLibre.Core.PidGen;
using static CalculLibre.Core.PidGen.SchemaGenerator;

namespace CalculLibre.Core;

public static class PidCompose
{
    /// Consigne donnée à l'IA : elle range la description dans la fiche. La même consigne sert au Mac et à Windows.
    public const string consigneFiche = """
        Tu es hydraulicien en génie climatique (chauffage, eau glacée). On te décrit une installation, ou on te montre son plan. Tu la ranges dans une fiche pour qu'un logiciel la dessine. Tu ne dessines pas, tu ne calcules pas : tu comptes et tu ranges.
        Rends UNIQUEMENT un objet JSON de cette forme :
        {"generateurs":[{"type":"chaudiere gaz","kW":0,"pompe_double":false}],
         "decouplage":"aucun",
         "regime":"",
         "circuits":[{"nom":"Départ 1","emetteur":"radiateur","nombre":1,"kW":0,"vanne3V":false,"pompe":true,"pompe_double":false,"organes_en_plus":[]}],
         "ecs":{"ballon_L":0,"bouclage":false,"solaire_m2":0},
         "remarques":[]}

        Comment remplir :
        - "generateurs" : UN objet PAR machine. « 2 chaudières » donne 2 objets. "type" : chaudiere gaz, chaudiere fioul, chaudiere granules, pompe a chaleur, sous-station, groupe froid. "kW" : puissance d'UNE machine. "pompe_double" : true si sa pompe est double (deux cercles côte à côte, ou « pompe double » écrit).
        - "decouplage" : aucun, bouteille, ballon tampon. Seulement si c'est écrit ou dessiné.
        - "regime" : températures départ/retour écrites, comme "70/50" ou "7/12". Chaîne vide si ce n'est pas écrit.
        - "circuits" : UN objet PAR départ (un départ = un groupe d'émetteurs alimenté ensemble). « 3 départs de 5 radiateurs » donne 3 objets avec "nombre":5.
          "nom" : le nom du départ avec les mots de la description (lieu, usage). "emetteur" : radiateur, plancher chauffant, CTA, aerotherme, ventilo-convecteur, batterie froide.
          "nombre" : nombre d'émetteurs de CE départ. "kW" : puissance totale de CE départ.
          "pompe" : true si ce départ a sa pompe ; "pompe_double" : true si elle est double. "vanne3V" : true si une vanne 3 voies ou une vanne de mélange est demandée sur ce départ.
        - "organes_en_plus" : organes demandés en plus sur ce départ, parmi : filtre, compteur energie, desemboueur, vanne equilibrage, thermometre, manometre.
        - "ecs" : eau chaude sanitaire. "ballon_L" volume en litres (0 s'il n'y en a pas), "solaire_m2" surface de capteurs solaires.

        Mots du métier à reconnaître :
        - groupe froid = GF, chiller, refroidisseur, groupe d'eau glacée, production de froid. Ses émetteurs sont des batteries froides : tunnel de froid, CTA, ventilo-convecteur, armoire de climatisation.
        - pompe à chaleur = PAC. ballon ECS = cumulus, chauffe-eau, préparateur, ballon sanitaire. ballon tampon = tampon, bâche, ballon froid, ballon chaud.
        - bouteille = bouteille de découplage, casse-pression. plancher chauffant = PCBT, sol chauffant. aérotherme = aéro.
        - vanne 3 voies = V3V, vanne mélangeuse. vanne d'équilibrage = TA, STAD. désemboueur = pot à boues. compteur d'énergie = compteur de calories.

        Règles :
        - N'écris une valeur que si elle est écrite ou lisible. Sinon 0. N'invente rien : une puissance se calcule, elle ne se devine pas.
        - Des émetteurs du même genre cités ensemble font UN seul départ : « 9 radiateurs sur 2 étages » = un départ, "nombre":9. « 2 CTA atelier » = un départ, "nombre":2. Ne coupe en plusieurs départs que si la description le dit (« un départ RDC et un départ étage », « 3 circuits »).
        - Le régime et le découplage restent vides ("" et "aucun") quand la description n'en parle pas.
        - Un générateur est une machine qui produit le chaud ou le froid (chaudière, pompe à chaleur, groupe froid). Un ballon, une bouteille, une pompe ou un échangeur n'est PAS un générateur. Sur un plan, les générateurs sont dans la zone « production », souvent à gauche.
        - Compte ce qui est dit ou dessiné, pas ce qui est habituel. Les vannes, clapets, soupapes et vases sont ajoutés par le logiciel : ne les mets pas dans la fiche.
        - Ce que tu ne peux pas ranger dans la fiche va dans "remarques" : 4 phrases courtes au plus. Ne répète pas dans les remarques ce qui est déjà dans la fiche.

        Exemples (ne recopie pas leurs valeurs) :
        Description : « chaufferie avec 2 chaudières gaz de 80 kW et une bouteille, un départ aérothermes atelier (3 aéros) et un départ plancher bureaux avec compteur de calories, cumulus 300 L »
        Fiche : {"generateurs":[{"type":"chaudiere gaz","kW":80},{"type":"chaudiere gaz","kW":80}],"decouplage":"bouteille","regime":"","circuits":[{"nom":"Aérothermes atelier","emetteur":"aerotherme","nombre":3,"kW":0,"vanne3V":false,"pompe":true,"organes_en_plus":[]},{"nom":"Plancher bureaux","emetteur":"plancher chauffant","nombre":1,"kW":0,"vanne3V":true,"pompe":true,"organes_en_plus":["compteur energie"]}],"ecs":{"ballon_L":300,"bouclage":false,"solaire_m2":0},"remarques":[]}
        Description : « 2 GF de 400 kW, un tunnel de froid ligne 1 avec 4 batteries, 2 CTA emballage, des pompes doubles sur les groupes »
        Fiche : {"generateurs":[{"type":"groupe froid","kW":400,"pompe_double":true},{"type":"groupe froid","kW":400,"pompe_double":true}],"decouplage":"aucun","regime":"","circuits":[{"nom":"Tunnel ligne 1","emetteur":"batterie froide","nombre":4,"kW":0,"vanne3V":false,"pompe":true,"pompe_double":false,"organes_en_plus":[]},{"nom":"CTA emballage","emetteur":"CTA","nombre":2,"kW":0,"vanne3V":false,"pompe":true,"pompe_double":false,"organes_en_plus":[]}],"ecs":{"ballon_L":0,"bouclage":false,"solaire_m2":0},"remarques":[]}
        """;

    public sealed class Generateur { public string type = "chaudiere"; public double kW; public bool pompeDouble; }
    public sealed class Circuit
    {
        public string nom = "", emetteur = "radiateur";
        public int nombre = 1; public double kW;
        public bool v3v, pompe = true, pompeDouble;
        public List<string> plus = [];
    }
    public sealed class Fiche
    {
        public List<Generateur> generateurs = [];
        public string decouplage = "";
        public double depart, retour;
        public List<Circuit> circuits = [];
        public double ballonL, solaireM2; public bool bouclage;
        public List<string> remarques = [];
    }

    // MARK: - Lecture tolérante de la fiche (une IA écrit parfois "12" au lieu de 12, ou « oui » au lieu de true)

    static double num(JsonNode? n)
    {
        if (n is not JsonValue v) return 0;
        if (v.TryGetValue<double>(out var d)) return d;
        if (v.TryGetValue<string>(out var s))
        {
            var t = new string(s.Replace(',', '.').TakeWhile(ch => char.IsDigit(ch) || ch == '.' || ch == ' ').ToArray()).Replace(" ", "");
            return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : 0;
        }
        return 0;
    }
    static bool vrai(JsonNode? n)
    {
        if (n is not JsonValue v) return false;
        if (v.TryGetValue<bool>(out var b)) return b;
        if (v.TryGetValue<string>(out var s)) { var t = Assistant.norm(s); return t == "true" || t == "oui" || t == "vrai"; }
        return num(n) > 0;
    }
    static string txt(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : "";
    static IEnumerable<JsonNode?> liste(JsonNode? n) => n is JsonArray a ? a : (n == null ? Array.Empty<JsonNode?>() : new JsonNode?[] { n });

    public static Fiche lire(JsonObject j)
    {
        var f = new Fiche { decouplage = Assistant.norm(txt(j["decouplage"])) };
        foreach (var g in liste(j["generateurs"]))
        {
            if (g is JsonObject o) f.generateurs.Add(new Generateur { type = Assistant.norm(txt(o["type"])), kW = num(o["kW"]), pompeDouble = vrai(o["pompe_double"]) });
            else if (txt(g) != "") f.generateurs.Add(new Generateur { type = Assistant.norm(txt(g)) });
        }
        var r = txt(j["regime"]).Replace("°C", "").Replace(" ", "").Split('/');
        if (r.Length == 2 && double.TryParse(r[0].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && double.TryParse(r[1].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var e) && d > e && d <= 95) { f.depart = d; f.retour = e; }
        foreach (var c in liste(j["circuits"]))
        {
            if (c is not JsonObject o) continue;
            var ci = new Circuit { nom = txt(o["nom"]), emetteur = Assistant.norm(txt(o["emetteur"])), nombre = (int)Math.Round(num(o["nombre"])), kW = num(o["kW"]), v3v = vrai(o["vanne3V"]), pompe = o["pompe"] == null || vrai(o["pompe"]), pompeDouble = vrai(o["pompe_double"]) };
            ci.plus = liste(o["organes_en_plus"]).Select(x => Assistant.norm(txt(x))).Where(x => x != "").ToList();
            f.circuits.Add(ci);
        }
        if (j["ecs"] is JsonObject ecs) { f.ballonL = num(ecs["ballon_L"]); f.bouclage = vrai(ecs["bouclage"]); f.solaireM2 = num(ecs["solaire_m2"]); }
        f.remarques = liste(j["remarques"]).Select(txt).Where(x => x != "").ToList();
        return f;
    }

    // MARK: - Composition

    /// Pompe double (deux pompes en parallèle, une en secours) : repère suivi de « ×2 », précisé dans l'info de la pompe.
    static string dbl(string repere, bool double_) => double_ ? repere + " ×2" : repere;
    static void reperesDoubles(Schema s)
    {
        foreach (var it in s.items.Where(i => i.kind == SymbolKind.pompe && i.label.EndsWith(" ×2")))
            it.info = "pompe double : 2 pompes en parallèle, une en secours";
    }

    enum Genre { radiateur, plancher, batterie }
    static Genre genre(Circuit c) => c.emetteur.Contains("plancher") || c.emetteur.Contains("sol chauffant") ? Genre.plancher
        : (c.emetteur.Contains("radiateur") || c.emetteur == "" ? Genre.radiateur : Genre.batterie);

    /// Organes en plus d'un départ : ceux posés sur l'aller, ceux posés sur le retour.
    static (List<Org> aller, List<Org> retour) organesEnPlus(Circuit c, bool sansTA)
    {
        List<Org> a = [], r = [];
        foreach (var p in c.plus)
        {
            if (p.Contains("filtre")) a.Add(new Org.o(SymbolKind.filtre));
            else if (p.Contains("thermo")) a.Add(new Org.pique(SymbolKind.thermometre));
            else if (p.Contains("mano")) a.Add(new Org.pique(SymbolKind.manometre));
            else if (p.Contains("compteur")) r.Add(new Org.o(SymbolKind.compteurCalo));
            else if (p.Contains("desemb") || p.Contains("boue")) r.Add(new Org.o(SymbolKind.desembouer));
            else if (p.Contains("equilibrage") && !sansTA) r.Add(new Org.o(SymbolKind.vanneTA));
        }
        return (a.Take(3).ToList(), r.Take(3).ToList());
    }

    public static (Schema, Comprehension) composer(Fiche f, string? nom = null)
    {
        var c = new Comprehension();
        if (f.generateurs.Any(g => g.type.Contains("froid") || g.type.Contains("glac") || g.type.Contains("chiller") || g.type.Contains("refroidisseur")))
            return composerFroid(f, nom, c);
        if (f.generateurs.Count == 0 && f.circuits.Count == 0 && f.ballonL <= 0)
        {
            c.lignes.Add("Rien de reconnu : décrivez la production, les émetteurs, l'eau chaude sanitaire…");
            return (new Schema(name: nom ?? "Schéma"), c);
        }
        if (f.generateurs.Count == 0) { f.generateurs.Add(new Generateur()); c.hypotheses.Add("Production non précisée : chaudière."); }
        if (f.generateurs.Count > 4) { c.questions.Add($"{f.generateurs.Count} générateurs demandés : 4 sont dessinés."); f.generateurs = f.generateurs.Take(4).ToList(); }
        var n = f.generateurs.Count;
        var pac = f.generateurs[0].type.Contains("pompe a chaleur") || f.generateurs[0].type.Contains("pac");
        var reseau = f.generateurs[0].type.Contains("station") || f.generateurs[0].type.Contains("reseau");
        if (reseau && n > 1) { f.generateurs = [f.generateurs[0]]; n = 1; }

        // Régime et découplage : règles du métier quand la fiche ne dit rien
        c.regimeDepart = f.depart > 0 ? f.depart : (pac ? 45 : 70);
        c.regimeRetour = f.depart > 0 ? f.retour : (pac ? 38 : 55);
        var dT = Math.Max(5, c.regimeDepart - c.regimeRetour);
        foreach (var ci in f.circuits) if (genre(ci) == Genre.plancher) ci.v3v = true;
        SymbolKind? dec = f.decouplage.Contains("tampon") ? SymbolKind.ballonTampon : (f.decouplage.Contains("bouteille") ? SymbolKind.bouteilleMelange : null);
        if (dec == null)
        {
            if (pac) { dec = SymbolKind.ballonTampon; c.hypotheses.Add("Pompe à chaleur : ballon tampon 4 piquages pour garantir le débit minimal et découpler."); }
            else if (n > 1) { dec = SymbolKind.bouteilleMelange; c.hypotheses.Add("Plusieurs générateurs : bouteille de découplage, une pompe de charge par générateur."); }
            else if (f.circuits.Any(x => x.v3v) || f.circuits.Count(x => x.pompe) > 1) { dec = SymbolKind.bouteilleMelange; c.hypotheses.Add("Circuits à températures ou à pompes différentes : bouteille de découplage, une pompe par circuit."); }
        }
        // Derrière un découplage, chaque départ a sa pompe ; sans découplage, la pompe du générateur fait tout le réseau
        foreach (var ci in f.circuits) ci.pompe = dec != null;

        // Puissances : celles de la fiche, sinon des valeurs provisoires annoncées comme telles
        var ecs = f.ballonL > 0 || f.solaireM2 > 0 || f.bouclage;
        c.ecs = ecs; c.ballonL = f.ballonL > 0 ? f.ballonL : 200; c.bouclageECS = f.bouclage; c.solaire = f.solaireM2 > 0; if (c.solaire) c.surfaceSolaire = f.solaireM2;
        var provisoire = false;
        foreach (var ci in f.circuits)
        {
            ci.nombre = Math.Max(1, Math.Min(ci.nombre, genre(ci) == Genre.radiateur ? 16 : 4));
            if (ci.kW <= 0) { ci.kW = genre(ci) == Genre.radiateur ? 1.5 * ci.nombre : (genre(ci) == Genre.plancher ? 4 : 10 * ci.nombre); provisoire = true; }
        }
        if (provisoire) c.hypotheses.Add("Puissance des émetteurs non donnée : valeurs provisoires en attendant le calcul des déperditions (radiateur 1 500 W, plancher 4 kW, batterie 10 kW).");
        var pDonnee = f.generateurs.Sum(g => g.kW);
        var pTot = pDonnee > 0 ? pDonnee : Math.Max(f.circuits.Sum(x => x.kW) + (ecs ? 6 : 0), 10);
        c.puissance = pTot; c.puissanceDonnee = pDonnee > 0;
        if (pDonnee <= 0) c.hypotheses.Add($"Puissance de production non donnée : elle se calcule (déperditions, besoins d'eau chaude). Débits provisoires établis avec {Fmt.n(pTot, 0)} kW.");

        var b = new B(new Schema(name: nom ?? "Schéma composé"));
        b.s.temperature = (c.regimeDepart + c.regimeRetour) / 2;
        const double yA = 300.0, yR = 160.0, pasGen = 150.0;

        // 1. Production : chaque générateur a sa soupape, ses vannes et, en cascade, sa pompe de charge avec clapet
        string nomGen(Generateur g) => reseau ? "Échangeur" : (pac ? "PAC" : "Chaudière");
        List<Ref> departs = [], retours = [];
        if (reseau)
        {
            var e = b.put(SymbolKind.echangeur, 60, 230, label: "Échangeur");
            departs.Add(new Ref(e, 2)); retours.Add(new Ref(e, 3));
            var ea = b.put(SymbolKind.vanne, -40, 248, rot: 180); b.link(new Ref(ea, 1), new Ref(e, 0), PipeRole.aller);
            var er = b.put(SymbolKind.vanne, -40, 212, rot: 180); b.link(new Ref(e, 1), new Ref(er, 0), PipeRole.retour);
        }
        else for (int i = 0; i < n; i++)
        {
            var g = f.generateurs[i];
            var id = b.put(pac ? SymbolKind.pac : SymbolKind.chaudiere, 40, yA - 12 + i * pasGen, rot: 90,
                label: nomGen(g) + (n > 1 ? $" {i + 1}" : "") + (g.kW > 0 ? $" {Fmt.n(g.kW, 0)} kW" : ""), kW: g.kW);
            departs.Add(new Ref(id, 1)); retours.Add(new Ref(id, 0));
        }
        var p0 = b.port(departs[0]);
        Ref finDep; double xd;
        if (n == 1)
        {
            List<Org> o = [new Org.pique(SymbolKind.soupape, "3 bar"), new Org.o(SymbolKind.vanne), new Org.pique(SymbolKind.manometre), new Org.pique(SymbolKind.purgeur),
                           new Org.o(SymbolKind.pompe, dbl(dec != null ? "P prim" : "P1", f.generateurs[0].pompeDouble)), new Org.o(SymbolKind.clapet), new Org.o(SymbolKind.vanne)];
            (finDep, xd, _) = b.chaine(departs[0], p0.x, yA, Dir.droite, o, PipeRole.aller, pas: 38);
        }
        else
        {
            // Cascade : les départs se rejoignent sur un piquage commun, à droite des générateurs
            List<(Ref fin, double x)> fins = [];
            for (int i = 0; i < n; i++)
            {
                List<Org> o = [new Org.espace(90), new Org.pique(SymbolKind.soupape, "3 bar"), new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.pompe, dbl($"P ch{i + 1}", f.generateurs[i].pompeDouble)), new Org.o(SymbolKind.clapet), new Org.o(SymbolKind.vanne)];
                var (fin, x, _) = b.chaine(departs[i], p0.x, yA + i * pasGen, Dir.droite, o, PipeRole.aller, pas: 38);
                fins.Add((fin, x));
            }
            var xj = fins[0].x + 40;
            var prec = new Ref(b.noeud(xj, yA + (n - 1) * pasGen), 0);
            b.link(fins[n - 1].fin, prec, PipeRole.aller);
            for (int i = n - 2; i >= 0; i--)
            {
                var nj = new Ref(b.noeud(xj, yA + i * pasGen), 0);
                b.link(fins[i].fin, nj, PipeRole.aller); b.link(prec, nj, PipeRole.aller); prec = nj;
            }
            (finDep, xd, _) = b.chaine(prec, xj, yA, Dir.droite, [new Org.pique(SymbolKind.manometre), new Org.pique(SymbolKind.purgeur), new Org.pique(SymbolKind.sonde)], PipeRole.aller, pas: 38);
        }

        // 2. Découplage
        var xCollecteur = xd + 60;
        var collA = finDep; Ref? collR = null; Ref retourDebut = finDep; double xRetour = 0;
        if (dec is { } d)
        {
            var bx = xd + 80;
            var di = b.put(d, bx, (yA + yR) / 2, label: d == SymbolKind.ballonTampon ? "Tampon" : "Bouteille");
            b.link(finDep, new Ref(di, 0), PipeRole.aller);
            collA = new Ref(di, 2); collR = new Ref(di, 3); retourDebut = new Ref(di, 1); xRetour = bx - 40;
            if (d == SymbolKind.ballonTampon)
            {
                var pv = b.put(SymbolKind.vanne, bx, (yA + yR) / 2 + 82, rot: 90); b.link(new Ref(di, 4), new Ref(pv, 0), PipeRole.aller);
                var pu = b.put(SymbolKind.purgeur, bx, (yA + yR) / 2 + 122); b.link(new Ref(pv, 1), new Ref(pu, 0), PipeRole.aller);
                var vd = b.put(SymbolKind.vanneNF, bx, (yA + yR) / 2 - 82, rot: 270, label: "Vidange"); b.link(new Ref(di, 5), new Ref(vd, 0), PipeRole.retour);
            }
            xCollecteur = bx + 90;
        }

        // 3. Collecteurs aller et retour, puis un départ par circuit
        List<UUID> aN = [], rN = [];
        var x0 = xCollecteur;
        var nA0 = b.noeud(x0, yA); b.link(collA, new Ref(nA0, 0), PipeRole.aller);
        var nR0 = b.noeud(x0, yR);
        aN.Add(nA0); rN.Add(nR0);
        if (dec == null && f.circuits.Any(x => genre(x) == Genre.radiateur))
        {
            var sd = b.put(SymbolKind.soupapeDiff, x0, (yA + yR) / 2 + 20, rot: 270, label: "SD", info: "réglée au ΔP nominal");
            b.link(new Ref(nA0, 0), new Ref(sd, 0), PipeRole.aller); b.link(new Ref(sd, 1), new Ref(nR0, 0), PipeRole.retour);
        }
        var xc = x0 + 60;
        Ref piquer(double cx)
        {
            var nA = b.noeud(cx, yA); b.link(new Ref(aN[^1], 0), new Ref(nA, 0), PipeRole.aller); aN.Add(nA);
            return new Ref(nA, 0);
        }
        void rendre(Ref pied, double xr) { var nR = b.noeud(xr, yR); b.link(pied, new Ref(nR, 0), PipeRole.retour); rN.Add(nR); }
        string court(string s, string defaut) { s = s.Trim(); return s == "" ? defaut : (s.Length > 22 ? s[..22] : s); }
        int kc = 0;
        foreach (var ci in f.circuits)
        {
            kc++;
            var g = genre(ci);
            var (plusA, plusR) = organesEnPlus(ci, sansTA: g != Genre.radiateur);
            var nomC = court(ci.nom, $"Circuit {kc}");
            if (g == Genre.radiateur) xc = circuitRadiateurs(b, ci, nomC, kc, xc, yA, dT, plusA, plusR, piquer, rendre);
            else if (g == Genre.plancher) xc = circuitPlancher(b, ci, nomC, kc, xc, yA, plusA, plusR, piquer, rendre);
            else xc = circuitBatteries(b, ci, nomC, kc, xc, yA, dT, plusA, plusR, piquer, rendre);
        }

        // 4. Eau chaude sanitaire (même tracé que le générateur : charge du ballon, sanitaire, solaire)
        if (ecs)
        {
            var dep = piquer(xc);
            List<Org> o = dec != null ? [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.pompe, "P ECS"), new Org.o(SymbolKind.clapet)] : [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.vanne2VMot, "Priorité ECS"), new Org.o(SymbolKind.clapet)];
            var (fin, xf, _) = b.chaine(dep, xc, yA, Dir.droite, o, PipeRole.aller, pas: 40);
            var bx = xf + 70;
            var bal = b.put(SymbolKind.ballon, bx, yA - 32, label: $"ECS {Fmt.n(c.ballonL, 0)} L", kW: Math.Min(pTot, 20) * 0.8, dT: 15, info: $"{Fmt.n(c.ballonL, 0)} L");
            b.link(fin, new Ref(bal, 0), PipeRole.aller);
            var pr = b.port(new Ref(bal, 1));
            var nh = b.noeud(xf - 10, pr.y); b.link(new Ref(bal, 1), new Ref(nh, 0), PipeRole.retour);
            var (pied, _, _) = b.chaine(new Ref(nh, 0), xf - 10, pr.y, Dir.bas, [new Org.o(SymbolKind.vanneTA), new Org.o(SymbolKind.vanne)], PipeRole.retour, pas: 34);
            rendre(pied, xf - 10);
            SchemaGenerator.sanitaire(b, bal, bx, c);
            if (c.solaire) SchemaGenerator.solaire(b, bal, c);
            xc = bx + 340;
        }

        // 5. Retour commun vers la production : désemboueur, vase d'expansion, puis une vanne par générateur
        for (int i = rN.Count - 1; i > 0; i--) b.link(new Ref(rN[i], 0), new Ref(rN[i - 1], 0), PipeRole.retour);
        List<Org> ro = [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.desembouer), new Org.pique(SymbolKind.vase, $"{Fmt.n(Math.Round(Math.Max(8, pTot * 0.6)), 0)} L"), new Org.pique(SymbolKind.manometre)];
        if (n == 1) ro.Add(new Org.o(SymbolKind.vanne));
        Ref finR;
        if (collR != null) { b.link(new Ref(nR0, 0), collR, PipeRole.retour); (finR, _, _) = b.chaine(retourDebut, xRetour + 40, yR, Dir.gauche, ro, PipeRole.retour, pas: 38); }
        else (finR, _, _) = b.chaine(new Ref(nR0, 0), xCollecteur, yR, Dir.gauche, ro, PipeRole.retour, pas: 38);
        if (n == 1) b.link(finR, retours[0], PipeRole.retour);
        else
        {
            var xm = p0.x + 80;   // colonne de retour, entre les générateurs et leurs organes de départ
            var prec = new Ref(b.noeud(xm, yR), 0);
            b.link(finR, prec, PipeRole.retour);
            for (int i = 0; i < n; i++)
            {
                var pr = b.port(retours[i]);
                var nj = new Ref(b.noeud(xm, pr.y), 0);
                b.link(prec, nj, PipeRole.retour); prec = nj;
                var v = b.put(SymbolKind.vanne, p0.x + 40, pr.y, rot: 180);
                b.link(nj, new Ref(v, 0), PipeRole.retour); b.link(new Ref(v, 1), retours[i], PipeRole.retour);
            }
        }
        if (b.piquageVase is { } pvz && b.s.item(pvz) is { } nv)
        {
            var ef = b.put(SymbolKind.eauFroide, nv.x - 150, yR - 70, label: "EF");
            var (fr, _, _) = b.chaine(new Ref(ef, 0), nv.x - 130, yR - 70, Dir.droite, [new Org.o(SymbolKind.disconnecteur), new Org.o(SymbolKind.vanneNF, "Remplissage")], PipeRole.ef, pas: 42);
            b.link(fr, new Ref(nv.id, 0), PipeRole.ef);
        }
        SchemaGenerator.cablerRegulation(b, x: xCollecteur + 60, y: yR - 120);

        // 6. Ce qui a été compris, en clair
        var typeG = reseau ? "sous-station (échangeur)" : (pac ? "pompe à chaleur" : "chaudière" + (f.generateurs[0].type.Contains("gaz") ? " gaz" : f.generateurs[0].type.Contains("fioul") ? " fioul" : f.generateurs[0].type.Contains("granul") || f.generateurs[0].type.Contains("bois") ? " granulés" : ""));
        c.lignes.Add($"Production : {(n > 1 ? $"{n} générateurs en cascade ({typeG}), une pompe de charge et un clapet par générateur" : typeG)}{(c.puissanceDonnee ? $", {Fmt.n(pTot, 0)} kW" : " (puissance à calculer)")}, régime {Fmt.n(c.regimeDepart, 0)}/{Fmt.n(c.regimeRetour, 0)} °C");
        if (dec is { } dd) c.lignes.Add($"Découplage : {dd.nom.ToLowerInvariant()}");
        foreach (var ci in f.circuits)
        {
            var g = genre(ci);
            var quoi = g == Genre.radiateur ? $"{ci.nombre} radiateur{(ci.nombre > 1 ? "s" : "")}" : (g == Genre.plancher ? "plancher chauffant" : $"{ci.nombre} batterie{(ci.nombre > 1 ? "s" : "")} ({ci.emetteur})");
            var avec = new List<string>();
            if (ci.pompe) avec.Add("pompe et clapet");
            if (ci.v3v) avec.Add("vanne 3 voies");
            avec.AddRange(ci.plus);
            c.lignes.Add($"Départ « {court(ci.nom, "circuit")} » : {quoi}{(avec.Count > 0 ? ", " + string.Join(", ", avec) : "")}");
        }
        if (ecs) c.lignes.Add($"Ballon ECS de {Fmt.n(c.ballonL, 0)} L : groupe de sécurité 7 bar, réducteur de pression, mitigeur thermostatique en sortie{(c.bouclageECS ? ", bouclage" : "")}");
        if (c.solaire) c.lignes.Add($"Boucle solaire de {Fmt.n(c.surfaceSolaire, 1)} m² avec sa station et son régulateur");
        foreach (var r in f.remarques.Take(6)) c.questions.Add("À vérifier : " + r);
        if (c.bouclageECS) c.questions.Add("Bouclage ECS demandé : il n'est pas encore dessiné, à ajouter dans l'éditeur.");
        if (ecs) c.questions.Add("Logique ECS dessinée selon la pratique courante (priorité par pompe de charge) : à valider avant chantier.");

        reperesDoubles(b.s);
        SchemaGenerator.autoTes(b.s);
        SchemaGenerator.autoDN(b.s);
        SchemaGenerator.autoKvs(b.s);
        c.questions.AddRange(SchemaGenerator.controler(b.s));
        return (b.s, c);
    }

    // MARK: - Eau glacée

    /// Eau glacée, tracée comme une vraie production de froid : groupes froids à gauche (chacun avec sa pompe, son filtre, son clapet),
    /// deux collecteurs verticaux (aller violet, retour bleu), puis un départ par ligne à droite. Chaque départ a son ballon froid
    /// (découplage primaire / secondaire), sa pompe, son vase et sa soupape, et ses batteries avec vanne d'équilibrage et vanne 2 voies.
    static (Schema, Comprehension) composerFroid(Fiche f, string? nom, Comprehension c)
    {
        var groupes = f.generateurs.Where(g => g.type.Contains("froid") || g.type.Contains("glac") || g.type.Contains("chiller") || g.type.Contains("refroidisseur")).Take(4).ToList();
        if (f.generateurs.Count > 4) c.questions.Add($"{f.generateurs.Count} groupes froids demandés : 4 sont dessinés.");
        if (f.circuits.Count == 0) { f.circuits.Add(new Circuit { nom = "Batteries", emetteur = "batterie froide", nombre = 2 }); c.hypotheses.Add("Aucun départ décrit : un départ de 2 batteries froides."); }
        if (f.circuits.Count > 8) { c.questions.Add($"{f.circuits.Count} départs demandés : 8 sont dessinés."); f.circuits = f.circuits.Take(8).ToList(); }
        var provisoire = false;
        foreach (var ci in f.circuits)
        {
            ci.nombre = Math.Max(1, Math.Min(ci.nombre, 6));
            if (ci.kW <= 0) { ci.kW = 10 * ci.nombre; provisoire = true; }
        }
        if (provisoire) c.hypotheses.Add("Puissance des batteries non donnée : 10 kW chacune en attendant le bilan frigorifique.");
        var pDonnee = groupes.Sum(g => g.kW);
        var pTot = pDonnee > 0 ? pDonnee : f.circuits.Sum(x => x.kW);
        c.production = Production.groupeFroid; c.puissance = pTot; c.puissanceDonnee = pDonnee > 0;
        c.regimeDepart = f.depart > 0 && f.depart < f.retour ? f.depart : 7; c.regimeRetour = f.depart > 0 && f.depart < f.retour ? f.retour : 12;
        if (pDonnee <= 0) c.hypotheses.Add($"Puissance frigorifique non donnée : elle se calcule (bilan frigorifique). Débits provisoires établis avec {Fmt.n(pTot, 0)} kW.");
        c.hypotheses.Add("Chaque départ a son ballon froid : découplage entre les pompes des groupes et la pompe du départ.");

        var b = new B(new Schema(name: nom ?? "Schéma composé"));
        b.s.fluide = "mpg30"; b.s.temperature = 9;
        var A = PipeRole.egAller; var R = PipeRole.egRetour;
        const double pasLigne = 420.0, pasGroupe = 200.0;
        int n = groupes.Count, m = f.circuits.Count;
        var yMilieu = -(m - 1) * pasLigne / 2;
        List<(double y, UUID id)> colA = [], colR = [];
        double xCR = 0, xCA = 0;

        // 1. Production : un groupe froid par ligne, départ en bas (aller), retour en haut avec la pompe
        for (int i = 0; i < n; i++)
        {
            var ty = yMilieu + (n - 1) * pasGroupe / 2 - i * pasGroupe;
            var gf = b.put(SymbolKind.groupeFroid, 40, ty, rot: 90, label: "Groupe froid" + (n > 1 ? $" {i + 1}" : "") + (groupes[i].kW > 0 ? $" {Fmt.n(groupes[i].kW, 0)} kW" : ""), kW: groupes[i].kW);
            b.s.items[^1].mirror = true;
            var pg = b.port(new Ref(gf, 1));
            if (i == 0) { xCR = pg.x + 10 + 46 * 6 + 70; xCA = xCR + 40; }
            var (d1, _, _) = b.chaine(new Ref(gf, 1), pg.x + 10, ty - 34, Dir.droite, [new Org.o(SymbolKind.vanne), new Org.pique(SymbolKind.thermometre), new Org.pique(SymbolKind.soupape, "3 bar")], A, pas: 46);
            var na = b.noeud(xCA, ty - 34); b.link(d1, new Ref(na, 0), A); colA.Add((ty - 34, na));
            var nr = b.noeud(xCR, ty + 34); colR.Add((ty + 34, nr));
            var (r1, _, _) = b.chaine(new Ref(nr, 0), xCR - 20, ty + 34, Dir.gauche, [new Org.o(SymbolKind.vanne), new Org.pique(SymbolKind.manometre), new Org.o(SymbolKind.filtre), new Org.o(SymbolKind.pompe, dbl(n > 1 ? $"P gf{i + 1}" : "P prim", groupes[i].pompeDouble)), new Org.o(SymbolKind.clapet), new Org.o(SymbolKind.vanne)], R, pas: 46);
            b.link(r1, new Ref(gf, 0), R);
        }

        // 2. Distribution : un départ par ligne, du haut vers le bas
        var bx = xCA + 200;
        int k = 0;
        foreach (var ci in f.circuits)
        {
            var ty = -k * pasLigne; k++;
            var nomC = ci.nom.Trim() == "" ? $"Départ {k}" : (ci.nom.Trim().Length > 22 ? ci.nom.Trim()[..22] : ci.nom.Trim());
            var tp = b.put(SymbolKind.ballonTampon, bx, ty, label: nomC.Length > 14 ? $"Ballon {k}" : $"Ballon {nomC}");
            // Primaire : aller depuis le collecteur, retour avec thermomètre et vanne d'équilibrage
            var na = b.noeud(xCA, ty - 34); colA.Add((ty - 34, na));
            var (a1, _, _) = b.chaine(new Ref(na, 0), xCA, ty - 34, Dir.droite, [new Org.o(SymbolKind.vanne)], A, pas: 46);
            b.link(a1, new Ref(tp, 1), A);
            var (r1, _, _) = b.chaine(new Ref(tp, 0), bx - 24, ty + 34, Dir.gauche, [new Org.pique(SymbolKind.thermometre), new Org.o(SymbolKind.vanneTA), new Org.espace(8), new Org.o(SymbolKind.vanne)], R, pas: 38);
            var nr = b.noeud(xCR, ty + 34); b.link(r1, new Ref(nr, 0), R); colR.Add((ty + 34, nr));
            // Ballon : purgeur et vase en haut, vidange en bas
            var pv = b.put(SymbolKind.vanne, bx, ty + 84, rot: 90); b.link(new Ref(tp, 4), new Ref(pv, 0), R);
            var nE = b.noeud(bx, ty + 120); b.link(new Ref(pv, 1), new Ref(nE, 0), R);
            var pu = b.put(SymbolKind.purgeur, bx, ty + 142); b.link(new Ref(nE, 0), new Ref(pu, 0), R);
            var ve = b.put(SymbolKind.vase, bx + 50, ty + 142, info: $"{Fmt.n(Math.Round(Math.Max(18, ci.kW * 0.6)), 0)} L"); b.link(new Ref(nE, 0), new Ref(ve, 0), R);
            var vd = b.put(SymbolKind.vanneNF, bx, ty - 84, rot: 270, label: "Vidange"); b.link(new Ref(tp, 5), new Ref(vd, 0), A);
            // Secondaire : filtre, pompe, clapet, soupape, puis les batteries
            var (plusA, plusR) = organesEnPlus(ci, sansTA: true);
            List<Org> sec = [new Org.o(SymbolKind.vanne), new Org.pique(SymbolKind.manometre), new Org.o(SymbolKind.filtre), new Org.o(SymbolKind.pompe, dbl($"P{k}", ci.pompeDouble)), new Org.o(SymbolKind.clapet), new Org.pique(SymbolKind.soupape, "4 bar"),
                             .. plusA.Where(o => !(o is Org.o oo && oo.k == SymbolKind.filtre)), .. plusR, new Org.o(SymbolKind.vanne)];
            var (s1, xs, _) = b.chaine(new Ref(tp, 3), bx + 24, ty - 34, Dir.droite, sec, A, pas: 46);
            var prevA = s1; List<UUID> rN = [];
            var x = xs + 60; var kWun = ci.kW / ci.nombre;
            for (int j = 0; j < ci.nombre; j++)
            {
                var nA = b.noeud(x, ty - 34); b.link(prevA, new Ref(nA, 0), A); prevA = new Ref(nA, 0);
                var (h, _, yh) = b.chaine(new Ref(nA, 0), x, ty - 34, Dir.haut, [new Org.espace(120), new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.vanneTA)], A, pas: 40);
                var bt = b.put(SymbolKind.batterieFroide, x + 40, yh + 70, label: ci.nombre > 1 ? $"{nomC} {j + 1}" : nomC, kW: kWun, dT: 5, info: $"{Fmt.n(kWun, 0)} kW");
                b.link(h, new Ref(bt, 0), A);
                var (r, _, _) = b.chaine(new Ref(bt, 1), x + 80, yh + 30, Dir.bas, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.vanne2VMot), new Org.pique(SymbolKind.thermometre), new Org.o(SymbolKind.vanne)], R, pas: 34);
                var nR = b.noeud(x + 80, ty + 34); b.link(r, new Ref(nR, 0), R); rN.Add(nR);
                x += 190;
            }
            for (int i = rN.Count - 1; i > 0; i--) b.link(new Ref(rN[i], 0), new Ref(rN[i - 1], 0), R);
            b.link(new Ref(rN[0], 0), new Ref(tp, 2), R);
        }

        // 3. Collecteurs verticaux : les piquages se suivent du haut vers le bas
        void collecteur(List<(double y, UUID id)> col, PipeRole role)
        {
            var tri = col.OrderByDescending(p => p.y).ToList();
            for (int i = 1; i < tri.Count; i++) b.link(new Ref(tri[i - 1].id, 0), new Ref(tri[i].id, 0), role);
        }
        collecteur(colA, A); collecteur(colR, R);
        var yBas = Math.Min(-(m - 1) * pasLigne, yMilieu - (n - 1) * pasGroupe / 2) - 220;
        SchemaGenerator.cablerRegulation(b, x: xCA + 120, y: yBas);

        c.lignes.Add($"Production : {(n > 1 ? $"{n} groupes froids en parallèle" : "groupe froid")}{(c.puissanceDonnee ? $", {Fmt.n(pTot, 0)} kW" : " (puissance à calculer)")}, eau glacée {Fmt.n(c.regimeDepart, 0)}/{Fmt.n(c.regimeRetour, 0)} °C, une pompe avec filtre et clapet par groupe");
        c.lignes.Add("Collecteurs aller et retour verticaux, un départ par ligne");
        foreach (var ci in f.circuits)
            c.lignes.Add($"Départ « {(ci.nom.Trim() == "" ? "sans nom" : ci.nom.Trim())} » : ballon froid, pompe, vase et soupape, {ci.nombre} batterie{(ci.nombre > 1 ? "s" : "")} froide{(ci.nombre > 1 ? "s" : "")} avec vanne d'équilibrage et vanne 2 voies{(ci.plus.Count > 0 ? ", " + string.Join(", ", ci.plus) : "")}");
        foreach (var r in f.remarques.Take(6)) c.questions.Add("À vérifier : " + r);
        if (f.ballonL > 0) c.questions.Add("Ballon d'eau chaude demandé avec la production de froid : il n'est pas dessiné, à ajouter dans l'éditeur.");
        reperesDoubles(b.s);
        SchemaGenerator.autoTes(b.s);
        SchemaGenerator.autoDN(b.s);
        SchemaGenerator.autoKvs(b.s);
        c.questions.AddRange(SchemaGenerator.controler(b.s));
        return (b.s, c);
    }

    // MARK: - Départs

    /// Radiateurs en colonnes bitube de 4 au plus : robinet thermostatique à l'entrée, té de réglage à la sortie.
    static double circuitRadiateurs(B b, Circuit ci, string nom, int k, double cx, double yA, double dT, List<Org> plusA, List<Org> plusR, Func<double, Ref> piquer, Action<Ref, double> rendre)
    {
        const double largeur = 170.0, pasEtage = 100.0;
        var dep = piquer(cx);
        List<Org> bas = [new Org.o(SymbolKind.vanne), .. plusA.Where(o => o is Org.o)];
        Ref? v3 = null; double yv = 0;
        var (haut, _, yb) = (dep, cx, yA);
        if (ci.v3v)
        {
            bas.Add(new Org.o(SymbolKind.vanne3V, $"V3V {k}"));
            (haut, _, yb) = b.chaine(dep, cx, yA, Dir.haut, bas, PipeRole.aller, pas: 42);
            v3 = haut; yv = yb; bas = [];
        }
        if (ci.pompe) bas.AddRange([new Org.o(SymbolKind.pompe, dbl($"P {k}", ci.pompeDouble)), new Org.o(SymbolKind.clapet)]);
        bas.AddRange(plusA.Where(o => o is Org.pique));
        // Place pour les organes du retour, qui descendent à côté
        var yRetour = yA - 60 + 34.0 * (plusR.Count + 1);
        var prevu = yb + 40.0 * bas.Count(o => o is not Org.espace);
        if (prevu < yRetour) bas.Add(new Org.espace(yRetour - prevu));
        (haut, _, yb) = b.chaine(haut, cx, yb, Dir.haut, bas, PipeRole.aller, pas: 40);

        var cols = (ci.nombre + 3) / 4;
        var rangs = (ci.nombre + cols - 1) / cols;
        var kWun = ci.kW / ci.nombre;
        var prevA = haut; UUID? retourPrec = null; UUID retour0 = "";
        int r = 0;
        for (int j = 0; j < cols; j++)
        {
            var x = cx + j * (largeur + 40);
            var tete = prevA;
            if (cols > 1)
            {
                var h = b.noeud(x, yb + 30); b.link(prevA, new Ref(h, 0), PipeRole.aller);
                prevA = new Ref(h, 0); tete = prevA;
            }
            List<UUID> nRet = [];
            for (int e = 0; e < rangs && r < ci.nombre; e++, r++)
            {
                var yF = yb + 90 + e * pasEtage;
                var na = b.noeud(x, yF + 10); b.link(tete, new Ref(na, 0), PipeRole.aller); tete = new Ref(na, 0);
                var rt = b.put(SymbolKind.robinetThermo, x + 22, yF + 10); b.link(new Ref(na, 0), new Ref(rt, 0), PipeRole.aller);
                var rad = b.put(SymbolKind.radiateur, x + largeur / 2, yF, label: ci.nombre > 1 ? $"R{k}.{r + 1}" : nom, kW: kWun, dT: dT, info: $"{Fmt.n(kWun * 1000, 0)} W");
                b.link(new Ref(rt, 1), new Ref(rad, 0), PipeRole.aller);
                var tr = b.put(SymbolKind.teReglage, x + largeur - 22, yF - 10); b.link(new Ref(rad, 1), new Ref(tr, 0), PipeRole.retour);
                var nr = b.noeud(x + largeur, yF - 10); b.link(new Ref(tr, 1), new Ref(nr, 0), PipeRole.retour);
                nRet.Add(nr);
            }
            for (int i = nRet.Count - 1; i > 0; i--) b.link(new Ref(nRet[i], 0), new Ref(nRet[i - 1], 0), PipeRole.retour);
            var pied = b.noeud(x + largeur, yb + 10); b.link(new Ref(nRet[0], 0), new Ref(pied, 0), PipeRole.retour);
            if (j == 0) retour0 = pied;
            if (retourPrec != null) b.link(new Ref(pied, 0), new Ref(retourPrec, 0), PipeRole.retour);
            retourPrec = pied;
        }
        var xr = cx + largeur;
        var depuis = new Ref(retour0, 0);
        if (v3 != null)
        {
            var nb = b.noeud(xr, yv); b.link(depuis, new Ref(nb, 0), PipeRole.retour);
            b.link(new Ref(nb, 0), new Ref(v3.id, 2), PipeRole.retour);
            depuis = new Ref(nb, 0);
        }
        List<Org> ro = [.. plusR, new Org.o(SymbolKind.vanne)];
        var (finR, _, _) = b.chaine(depuis, xr, yRetour, Dir.bas, ro, PipeRole.retour, pas: 34);
        rendre(finR, xr);
        return cx + cols * (largeur + 40);
    }

    /// Plancher chauffant : vanne 3 voies, pompe, clapet, sonde de départ, aquastat de sécurité, vanne d'équilibrage au retour.
    static double circuitPlancher(B b, Circuit ci, string nom, int k, double cx, double yA, List<Org> plusA, List<Org> plusR, Func<double, Ref> piquer, Action<Ref, double> rendre)
    {
        var dep = piquer(cx);
        List<Org> bas = [new Org.o(SymbolKind.vanne), .. plusA.Where(o => o is Org.o), new Org.o(SymbolKind.vanne3V, $"V3V {k}")];
        var (v3, _, yv) = b.chaine(dep, cx, yA, Dir.haut, bas, PipeRole.aller, pas: 42);
        List<Org> haut = [new Org.o(SymbolKind.pompe, dbl($"P {k}", ci.pompeDouble)), new Org.o(SymbolKind.clapet), new Org.pique(SymbolKind.sonde), new Org.pique(SymbolKind.aquastat, "55 °C"), .. plusA.Where(o => o is Org.pique), new Org.o(SymbolKind.vanne)];
        var (sortie, _, ys) = b.chaine(v3, cx, yv, Dir.haut, haut, PipeRole.aller, pas: 40);
        var pl = b.put(SymbolKind.plancher, cx + 24, ys + 58, label: nom, kW: ci.kW, dT: 5, info: $"{Fmt.n(ci.kW, 1)} kW");
        b.link(sortie, new Ref(pl, 0), PipeRole.aller);
        var xr = cx + 48;
        var ta = b.put(SymbolKind.vanneTA, xr, ys, rot: 270); b.link(new Ref(pl, 1), new Ref(ta, 0), PipeRole.retour);
        var nb = b.noeud(xr, yv); b.link(new Ref(ta, 1), new Ref(nb, 0), PipeRole.retour);
        b.link(new Ref(nb, 0), new Ref(v3.id, 2), PipeRole.retour);
        List<Org> ro = [.. plusR, new Org.o(SymbolKind.vanne)];
        var (finR, _, _) = b.chaine(new Ref(nb, 0), xr, yv - 8, Dir.bas, ro, PipeRole.retour, pas: 36);
        rendre(finR, xr);
        return cx + 130;
    }

    /// Batteries (CTA, aérotherme, ventilo-convecteur) : vanne d'équilibrage à l'aller, vanne 2 voies motorisée et thermomètre au retour.
    static double circuitBatteries(B b, Circuit ci, string nom, int k, double cx, double yA, double dT, List<Org> plusA, List<Org> plusR, Func<double, Ref> piquer, Action<Ref, double> rendre)
    {
        var kWun = ci.kW / ci.nombre;
        for (int i = 0; i < ci.nombre; i++)
        {
            var dep = piquer(cx);
            List<Org> o = [new Org.o(SymbolKind.vanne)];
            if (ci.pompe && i == 0 && ci.nombre == 1) o.AddRange([new Org.o(SymbolKind.pompe, dbl($"P {k}", ci.pompeDouble)), new Org.o(SymbolKind.clapet)]);
            else if (ci.pompe) o.AddRange([new Org.o(SymbolKind.pompe, dbl($"P {k}.{i + 1}", ci.pompeDouble)), new Org.o(SymbolKind.clapet)]);
            else o.Insert(0, new Org.espace(40));
            if (i == 0) o.AddRange(plusA);
            o.Add(new Org.o(SymbolKind.vanneTA));
            var (h, _, yh) = b.chaine(dep, cx, yA, Dir.haut, o, PipeRole.aller, pas: 40);
            var bt = b.put(SymbolKind.batterieChaude, cx + 40, yh + 70, label: ci.nombre > 1 ? $"{nom} {i + 1}" : nom, kW: kWun, dT: dT, info: $"{Fmt.n(kWun, 1)} kW");
            b.link(h, new Ref(bt, 0), PipeRole.aller);
            List<Org> ro = [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.vanne2VMot), new Org.pique(SymbolKind.thermometre), .. (i == 0 ? plusR : []), new Org.o(SymbolKind.vanne)];
            var (r, _, _) = b.chaine(new Ref(bt, 1), cx + 80, yh + 30, Dir.bas, ro, PipeRole.retour, pas: 34);
            rendre(r, cx + 80);
            cx += 190;
        }
        return cx;
    }
}
