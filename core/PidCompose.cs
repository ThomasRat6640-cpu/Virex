// Schéma composé depuis une « fiche » : l'IA (ou une interface) range ce que l'utilisateur décrit ; le cœur choisit les briques
// (core/Hydro/Briques), dessine, et vérifie (core/Hydro/Verificateur.cs). Ce qui n'est pas dit est choisi par la doctrine de Thomas et
// écrit en clair dans la compréhension ; « aucun » est toujours respecté ; aucune puissance ni HMT n'est inventée.
using System.Text.Json.Nodes;
using Virex.Core.Hydro;
using static Virex.Core.PidGen;
using static Virex.Core.PidGen.SchemaGenerator;

namespace Virex.Core;

public static class PidCompose
{
    /// Consigne de base donnée à l'IA : elle range la description dans la fiche. `consignePour` y ajoute le savoir et un exemple du domaine utile.
    public const string consigneFiche = """
        Tu es hydraulicien en génie climatique. On te décrit une installation, ou on te montre son plan. Tu la ranges dans une fiche pour qu'un logiciel la dessine. Tu ne dessines pas, tu ne calcules pas : tu comptes et tu ranges.
        Rends UNIQUEMENT un objet JSON de cette forme :
        {"generateurs":[{"type":"chaudiere gaz","kW":0,"pompe_double":false}],
         "decouplage":"non dit","montage_cascade":"non dit","regime":"","regime_primaire":"",
         "circuits":[{"nom":"Départ 1","emetteur":"radiateur","nombre":1,"kW":0,"vanne":"non dit","pompe_double":false,"organes_en_plus":[]}],
         "ecs":{"ballon_L":0,"bouclage":false,"solaire_m2":0,"kW":0},
         "fluide":"non dit","volume_eau_L":0,"vapeur":{"pression_bar":0,"condensats":"non dit"},
         "remarques":[]}

        Comment remplir :
        - "generateurs" : UN objet PAR machine. "type" : chaudiere gaz, chaudiere condensation, chaudiere fioul, chaudiere buches, chaudiere granules, chaudiere plaquettes, pompe a chaleur air eau, pompe a chaleur eau eau, sous-station, groupe froid, chaudiere vapeur. "kW" : puissance d'UNE machine. "pompe_double" : true si sa pompe est double, "monobloc clapet integre" si c'est écrit.
        - "decouplage" : non dit, aucun, bouteille, bipasse, tampon 4 piquages, tampon 2 piquages, tampon 2 piquages retour, ballon par depart. « aucun » quand la description dit qu'il n'y en a pas : « sans ballon tampon », « sans bouteille », « en direct » donnent "aucun".
        - "montage_cascade" : non dit, pompes individuelles, pompe commune.
        - "regime" : températures départ/retour écrites, comme "70/50" ou "7/12". "regime_primaire" : celui du réseau d'une sous-station. Vide si ce n'est pas écrit.
        - "circuits" : UN objet PAR départ. "emetteur" : radiateur, plancher chauffant, CTA, aerotherme, ventilo-convecteur, batterie froide, batterie chaude, echangeur. "nombre" : émetteurs de CE départ. "kW" : puissance de CE départ.
          "vanne" : non dit, aucune, 3 voies melange, 3 voies repartition, 2 voies. "organes_en_plus" : filtre, compteur energie, desemboueur, vanne equilibrage, thermometre, manometre.
        - "ecs" : "ballon_L" volume (0 s'il n'y en a pas), "bouclage" true si écrit, "solaire_m2" surface de capteurs, "solaire_type" : autovidangeable si c'est écrit, "kW" puissance d'échange si écrite.
        - "fluide" : eau, eau glycolee 30, eau glycolee 40, ou non dit. "volume_eau_L" : volume d'eau de l'installation s'il est écrit.
        - "vapeur" : "pression_bar" si écrite ; "condensats" : gravitaire, relevage, ou non dit.

        Règles :
        - N'écris une valeur que si elle est écrite ou lisible. Sinon 0, "" ou "non dit". N'invente rien : une puissance se calcule.
        - Des émetteurs du même genre cités ensemble font UN seul départ ; ne coupe que si la description le dit.
        - Un générateur produit le chaud, le froid ou la vapeur. Un ballon, une bouteille, une pompe ou un échangeur n'est PAS un générateur (sauf la sous-station).
        - Compte ce qui est dit ou dessiné. Les vannes, clapets, soupapes et vases sont ajoutés par le logiciel : ne les mets pas.
        - Ce qui ne rentre pas dans la fiche va dans "remarques" : 4 phrases courtes au plus.
        """;

    /// Exemples courts par domaine (descriptions inventées, sans nom de client). Le modèle recopie les valeurs : les exemples ne portent que ce que leur description dit.
    static readonly Dictionary<Domaine, string> exemples = new()
    {
        [Domaine.Chauffage] = """
            Description : « chaufferie avec 2 chaudières gaz de 80 kW et une bouteille, un départ aérothermes atelier (3 aéros) et un départ plancher bureaux avec compteur de calories, cumulus 300 L »
            Fiche : {"generateurs":[{"type":"chaudiere gaz","kW":80},{"type":"chaudiere gaz","kW":80}],"decouplage":"bouteille","montage_cascade":"non dit","regime":"","circuits":[{"nom":"Aérothermes atelier","emetteur":"aerotherme","nombre":3,"kW":0,"vanne":"non dit","organes_en_plus":[]},{"nom":"Plancher bureaux","emetteur":"plancher chauffant","nombre":1,"kW":0,"vanne":"non dit","organes_en_plus":["compteur energie"]}],"ecs":{"ballon_L":300,"bouclage":false,"solaire_m2":0,"kW":0},"fluide":"non dit","volume_eau_L":0,"remarques":[]}
            """,
        [Domaine.EauGlacee] = """
            Description : « 2 GF de 400 kW, un tunnel de froid ligne 1 avec 4 batteries, 2 CTA emballage, des pompes doubles sur les groupes »
            Fiche : {"generateurs":[{"type":"groupe froid","kW":400,"pompe_double":true},{"type":"groupe froid","kW":400,"pompe_double":true}],"decouplage":"non dit","regime":"","circuits":[{"nom":"Tunnel ligne 1","emetteur":"batterie froide","nombre":4,"kW":0,"vanne":"non dit","organes_en_plus":[]},{"nom":"CTA emballage","emetteur":"CTA","nombre":2,"kW":0,"vanne":"non dit","organes_en_plus":[]}],"ecs":{"ballon_L":0,"bouclage":false,"solaire_m2":0,"kW":0},"fluide":"non dit","remarques":[]}
            """,
        [Domaine.Pac] = """
            Description : « PAC air/eau 14 kW sans ballon tampon, plancher chauffant en direct, ballon ECS 200 L »
            Fiche : {"generateurs":[{"type":"pompe a chaleur air eau","kW":14}],"decouplage":"aucun","regime":"","circuits":[{"nom":"Plancher","emetteur":"plancher chauffant","nombre":1,"kW":0,"vanne":"non dit","organes_en_plus":[]}],"ecs":{"ballon_L":200,"bouclage":false,"solaire_m2":0,"kW":0},"remarques":[]}
            """,
        [Domaine.Bois] = """
            Description : « chaudière à bûches 30 kW avec ballon d'hydroaccumulation, 8 radiateurs »
            Fiche : {"generateurs":[{"type":"chaudiere buches","kW":30}],"decouplage":"tampon 4 piquages","regime":"","circuits":[{"nom":"Radiateurs","emetteur":"radiateur","nombre":8,"kW":0,"vanne":"non dit","organes_en_plus":[]}],"ecs":{"ballon_L":0,"bouclage":false,"solaire_m2":0,"kW":0},"remarques":[]}
            """,
        [Domaine.Vapeur] = """
            Description : « chaudière vapeur 500 kW à 8 bar, deux échangeurs vapeur/eau pour le process, condensats relevés vers la bâche »
            Fiche : {"generateurs":[{"type":"chaudiere vapeur","kW":500}],"decouplage":"non dit","regime":"","circuits":[{"nom":"Process 1","emetteur":"echangeur","nombre":1,"kW":0,"vanne":"non dit","organes_en_plus":[]},{"nom":"Process 2","emetteur":"echangeur","nombre":1,"kW":0,"vanne":"non dit","organes_en_plus":[]}],"ecs":{"ballon_L":0,"bouclage":false,"solaire_m2":0,"kW":0},"vapeur":{"pression_bar":8,"condensats":"relevage"},"remarques":[]}
            """,
        [Domaine.SousStation] = """
            Description : « sous-station réseau de chaleur 90/60, échangeur 150 kW, 2 départs radiateurs et un ballon ECS de 1000 L avec bouclage »
            Fiche : {"generateurs":[{"type":"sous-station","kW":150}],"decouplage":"non dit","regime":"","regime_primaire":"90/60","circuits":[{"nom":"Départ 1","emetteur":"radiateur","nombre":1,"kW":0,"vanne":"non dit","organes_en_plus":[]},{"nom":"Départ 2","emetteur":"radiateur","nombre":1,"kW":0,"vanne":"non dit","organes_en_plus":[]}],"ecs":{"ballon_L":1000,"bouclage":true,"solaire_m2":0,"kW":0},"remarques":[]}
            """,
    };

    /// Consigne complète pour une demande : la base, le savoir de lecture et un exemple du (des) domaine(s) reconnu(s) dans la demande.
    /// Pour un plan (pas de texte), chauffage et eau glacée, les plus courants.
    public static string consignePour(string? description, bool plan = false)
    {
        var d = SavoirHydro.domaines(description ?? "");
        if (plan && d.Count == 0) d = [Domaine.Chauffage, Domaine.EauGlacee];
        if (d.Count == 0) d = [Domaine.Chauffage];
        var ex = d.Where(exemples.ContainsKey).Take(2).Select(x => exemples[x]).ToList();
        if (ex.Count == 0) ex.Add(exemples[Domaine.Chauffage]);
        return consigneFiche + "\n" + SavoirHydro.pour(d, plan) + "\nExemples (ne recopie pas leurs valeurs) :\n" + string.Join("\n", ex);
    }

    public static Fiche lire(JsonObject j) => Fiche.lire(j);

    // MARK: - Composition

    public static (Schema, Comprehension) composer(Fiche f, string? nom = null)
    {
        nom ??= "Schéma composé";
        // Froid à détente directe (décision Thomas) : jamais dans l'hydraulique ; tant que les briques de froid n'existent pas, non dessiné
        var texteFroid = Assistant.norm(string.Join(" ", f.generateurs.Select(g => g.type).Concat(f.circuits.Select(ci => ci.emetteur + " " + ci.nom)).Append(f.fluide)));
        var lf = Froid.Demande.lire(texteFroid);
        if (lf.Froid && !lf.Indirect && f.generateurs.All(g => g.genre != TypeGen.groupeFroid || Froid.Fluides.dansTexte(Assistant.norm(f.fluide)) != null))
        {
            var cf = new Comprehension();
            cf.lignes.Add(Froid.Demande.ligneFluide(lf));
            cf.questions.Add(Froid.Demande.nonReconnu(lf with { Reconnu = false, NonDessine = lf.NonDessine.Count > 0 ? lf.NonDessine : ["détente directe depuis une fiche"] }));
            return (new Schema(name: nom) { kind = SchemaKind.frigorifique, fluide = lf.Fluide?.Id ?? "" }, cf);
        }
        var froids = f.generateurs.Where(g => g.genre == TypeGen.groupeFroid).ToList();
        var vapeurs = f.generateurs.Where(g => g.genre == TypeGen.vapeur).ToList();
        var chauds = f.generateurs.Where(g => g.estChaud).ToList();
        var ecs = f.ballonL > 0 || f.solaireM2 > 0 || f.bouclage;
        if (f.generateurs.Count == 0 && f.circuits.Count == 0 && !ecs)
        {
            var vide = new Comprehension();
            vide.lignes.Add("Rien de reconnu : décrivez la production, les émetteurs, l'eau chaude sanitaire…");
            return (new Schema(name: nom), vide);
        }
        // Répartition des départs entre les productions présentes
        List<Circuit> cFroid = [], cChaud = [], cVapeur = [];
        foreach (var ci in f.circuits)
        {
            var froid = ci.emetteur.Contains("froid") || ci.emetteur.Contains("glac") || ci.emetteur.Contains("ventilo") || ci.emetteur.Contains("tunnel") || ci.emetteur.Contains("climatis");
            var chaud = ci.emetteur.Contains("chaud") || ci.emetteur.Contains("radiateur") || ci.emetteur.Contains("plancher") || ci.emetteur.Contains("aero");
            if (vapeurs.Count > 0 && chauds.Count == 0 && froids.Count == 0) cVapeur.Add(ci);
            else if (froids.Count > 0 && (chauds.Count == 0 || (froid && !chaud) || (!chaud && !ci.emetteur.Contains("cta")) || (ci.emetteur.Contains("cta") && !chaud))) cFroid.Add(ci);
            else if (vapeurs.Count > 0 && chauds.Count == 0 && ci.emetteur.Contains("echangeur")) cVapeur.Add(ci);
            else cChaud.Add(ci);
        }
        var parts = new List<(Schema s, Comprehension c)>();
        if (vapeurs.Count > 0) parts.Add(Briques.vapeur(f, vapeurs, cVapeur, nom, new Comprehension()));
        if (froids.Count > 0) parts.Add(Briques.eauGlacee(f, froids, cFroid, nom, new Comprehension()));
        if (chauds.Count > 0 || cChaud.Count > 0 || (ecs && froids.Count == 0 && vapeurs.Count == 0) || (vapeurs.Count == 0 && froids.Count == 0))
        {
            var sc = new Fiche { generateurs = chauds, circuits = cChaud, decouplage = f.decouplage, cascade = f.cascade, depart = f.depart, retour = f.retour, departPrimaire = f.departPrimaire, retourPrimaire = f.retourPrimaire,
                                 ballonL = f.ballonL, solaireM2 = f.solaireM2, ecsKW = f.ecsKW, bouclage = f.bouclage, chargeEcs = f.chargeEcs, solaireAutovidangeable = f.solaireAutovidangeable, vaseParGenerateur = f.vaseParGenerateur, volumeEauL = f.volumeEauL, fluide = f.fluide };
            if (froids.Count > 0) { sc.depart = 0; sc.retour = 0; sc.decouplage = f.decouplage == Decouplage.ballonParDepart ? Decouplage.nonDit : f.decouplage; }
            parts.Add(composerChaud(sc, nom, new Comprehension()));
        }
        else if (ecs && froids.Count > 0) parts[0].c.questions.Add("Ballon d'eau chaude demandé sans production de chaleur : il n'est pas dessiné (préciser la production).");

        // Assemblage : chaque partie sous la précédente
        var (s, c) = parts[0];
        for (int i = 1; i < parts.Count; i++)
        {
            var (s2, c2) = parts[i];
            var (bas, _) = Briques.hauteur(s); var (_, haut2) = Briques.hauteur(s2);
            var paires = Briques.pairesCta4Tubes(s, s2);
            var dxPart = paires.Count > 0 ? Briques.alignerCta4Tubes(s, s2, paires) : 0;
            var dyPart = bas - haut2 - 120;
            if (paires.Count > 0)
            {
                // CTA 4 tubes : la production de chaud se pose juste sous la partie froide qui est au-dessus d'elle (pas sous tout le schéma)
                var b2 = SchemaGeo.bounds(s2);
                var dessus = s.items.Where(i => i.x + SchemaGeo.extent(i).width + 40 > b2.minX + dxPart && i.x - SchemaGeo.extent(i).width - 40 < b2.maxX + dxPart).ToList();
                var pipesDessus = s.pipes.SelectMany(p => SchemaGeo.route(s, p)).Where(q => q.x > b2.minX + dxPart - 40 && q.x < b2.maxX + dxPart + 40).Select(q => q.y);
                var basLocal = dessus.Select(i => i.y - SchemaGeo.extent(i).height - 30).Concat(pipesDessus.Select(y => y - 30)).DefaultIfEmpty(bas).Min();
                // Hauteur du chauffage sans les batteries des CTA et leurs chandelles (elles montent ensuite dans le caisson)
                var montent = paires.SelectMany(pp => Briques.chandelle(s2, s2.item(pp.chaude)!).Select(i => i.id).Append(pp.chaude)).ToHashSet();
                var haut2b = s2.items.Where(i => !montent.Contains(i.id)).Select(i => i.y + SchemaGeo.extent(i).height + 20)
                    .Concat(s2.pipes.Where(p => !montent.Contains(p.from) && !montent.Contains(p.to)).SelectMany(p => SchemaGeo.route(s2, p)).Select(q => q.y + 10)).Max();
                dyPart = Math.Max(dyPart, basLocal - haut2b - 60);
            }
            Briques.fusionner(s, s2, dxPart, dyPart);
            if (paires.Count > 0) Briques.caissonsCta4Tubes(s, paires);
            c.lignes.AddRange(c2.lignes); c.hypotheses.AddRange(c2.hypotheses); c.questions.AddRange(c2.questions);
            c.ecs |= c2.ecs; c.solaire |= c2.solaire; c.bouclageECS |= c2.bouclageECS;
        }
        if (parts.Count > 1) { Briques.renumeroter(s); c.lignes.Insert(0, $"{parts.Count} productions sur la même feuille, chacune avec son réseau"); }
        foreach (var r in f.remarques.Take(6)) c.questions.Add("À vérifier : " + r);
        SchemaGenerator.autoTes(s);
        SchemaGenerator.autoDN(s);
        foreach (var p in s.pipes.Where(p => p.role == PipeRole.vapeur || p.role == PipeRole.condensats)) { p.materiau = "acier"; p.dn = "à calculer"; }
        // Pas de débit (puissance à calculer) : pas de diamètre inventé sur les conduites du circuit (les branches mortes gardent le leur)
        var topo = new Topologie(s); var res = PidCalc.SchemaCalc.compute(s);
        foreach (var p in s.pipes.Where(p => p.role != PipeRole.signal && !Topologie.estExpansion(p) && p.dn != "à calculer"))
        {
            if (res.pipes.TryGetValue(p.id, out var x) && x.debit > 0) continue;
            if ((s.item(p.from) is { } a && a.kind == SymbolKind.noeud && topo.brancheMorte(a, p)) || (s.item(p.to) is { } z && z.kind == SymbolKind.noeud && topo.brancheMorte(z, p))) continue;
            if (p.role == PipeRole.ef || p.role == PipeRole.ecs) continue;   // sanitaire : non calculé par le moteur hydraulique, diamètre courant gardé
            p.dn = "à calculer";
        }
        SchemaGenerator.autoKvs(s);
        c.questions.AddRange(SchemaGenerator.controler(s));
        Reperes.numeroter(s); Reperes.placer(s); Reperes.placerTroncons(s);
        return (s, c);
    }

    /// Chauffage (et chauffe-eau seul) : production, découplage, collecteurs, départs, ECS, retour et sécurité.
    static (Schema, Comprehension) composerChaud(Fiche f, string nom, Comprehension c)
    {
        var ecs = f.ballonL > 0 || f.solaireM2 > 0 || f.bouclage;
        c.ecs = ecs; c.ballonL = f.ballonL > 0 ? f.ballonL : 200; c.bouclageECS = f.bouclage; c.solaire = f.solaireM2 > 0; if (c.solaire) c.surfaceSolaire = f.solaireM2;
        c.solaireAutovidangeable = f.solaireAutovidangeable;
        var gens = f.generateurs;
        if (gens.Count == 0 && f.circuits.Count == 0 && ecs) return chauffeEau(f, nom, c);
        if (gens.Count == 0) { gens = [new Generateur()]; c.questions.Add("Production non dite : une chaudière est dessinée, à préciser."); }
        if (gens.Count > 4) { c.questions.Add($"{gens.Count} générateurs demandés : 4 sont dessinés."); gens = gens.Take(4).ToList(); }
        var reseau = gens[0].genre == TypeGen.sousStation;
        if (reseau && gens.Count > 1) { c.questions.Add("Sous-station avec d'autres générateurs : seul l'échangeur est dessiné."); gens = [gens[0]]; }
        var n = gens.Count;
        var pac = gens.Any(g => g.estPac);
        var bois = gens.Any(g => g.estBois);

        // Régime : celui de la fiche, sinon le défaut du métier, annoncé
        var regimeDit = f.depart > f.retour && f.depart > 0;
        c.regimeDepart = regimeDit ? f.depart : (pac ? 45 : 70);
        c.regimeRetour = regimeDit ? f.retour : (pac ? 38 : 55);
        if (!regimeDit) c.hypotheses.Add($"Régime non dit : {Fmt.n(c.regimeDepart, 0)}/{Fmt.n(c.regimeRetour, 0)} °C ({Briques.defaut}).");
        var dT = Math.Max(5, c.regimeDepart - c.regimeRetour);
        var circuits = f.circuits;
        // Plancher : vanne 3 voies si la production sort plus chaud que 45 °C (règle PLANCHER-V3V-SI-EAU-CHAUDE)
        foreach (var ci in circuits.Where(Chaud.estPlancher))
        {
            if (ci.vanne == VanneDepart.nonDit && c.regimeDepart > 45) ci.vanne = VanneDepart.v3vMelange;
            else if (ci.vanne == VanneDepart.nonDit) c.hypotheses.Add($"Plancher « {(ci.nom == "" ? "plancher" : ci.nom)} » sans vanne 3 voies : la production sort à {Fmt.n(c.regimeDepart, 0)} °C au plus.");
        }
        // Découplage : celui de la fiche, « aucun » respecté, sinon la doctrine
        SymbolKind? dec = null; bool decouple = false, serieRetour = false;
        switch (f.decouplage)
        {
            case Decouplage.aucun: c.hypotheses.Add("Découplage : aucun, comme demandé."); break;
            case Decouplage.bouteille: dec = SymbolKind.bouteilleMelange; decouple = true; break;
            case Decouplage.bipasse: dec = SymbolKind.bouteilleMelange; decouple = true; c.questions.Add("Bipasse demandé : dessiné en bouteille de découplage (même rôle ; la brique bipasse reste à faire)."); break;
            case Decouplage.tampon4 or Decouplage.ballonParDepart: dec = SymbolKind.ballonTampon; decouple = true; break;
            case Decouplage.tampon2: dec = SymbolKind.ballonTampon; c.hypotheses.Add("Tampon 2 piquages en série sur le départ (entrée en bas, sortie en haut) : il ajoute du volume, il ne découple pas."); break;
            case Decouplage.tampon2Retour: dec = SymbolKind.ballonTampon; serieRetour = true; c.hypotheses.Add("Tampon 2 piquages en série sur le retour : il ajoute du volume, il ne découple pas."); break;
            default:
                if (pac) { dec = SymbolKind.ballonTampon; decouple = true; c.hypotheses.Add("Découplage non dit, pompe à chaleur : ballon tampon 4 piquages (débit minimal et découplage). Dire « aucun » pour la PAC en direct."); }
                else if (bois) { dec = SymbolKind.ballonTampon; decouple = true; c.hypotheses.Add("Découplage non dit, chaudière bois : ballon d'hydroaccumulation 4 piquages (la chaleur doit pouvoir être stockée, R1 p. 56)."); }
                else if (n > 1) { dec = SymbolKind.bouteilleMelange; decouple = true; c.hypotheses.Add("Découplage non dit, plusieurs générateurs : bouteille de découplage, une pompe de charge par générateur."); }
                else if (circuits.Any(x => x.v3v) || circuits.Count > 1 || (ecs && circuits.Count > 0)) { dec = SymbolKind.bouteilleMelange; decouple = true; c.hypotheses.Add("Découplage non dit, circuits à températures ou à pompes différentes : bouteille de découplage, une pompe par circuit."); }
                break;
        }
        if (decouple && gens.Any(g => g.genre == TypeGen.condensation) && f.decouplage == Decouplage.nonDit)
            c.hypotheses.Add("Chaudière à condensation : un découplage remonte son retour (R1 p. 48) ; dire « aucun découplage » pour l'éviter.");
        var commune = n > 1 && (f.cascade == Cascade.commune || (f.cascade == Cascade.nonDit && !decouple));
        // Pompes des départs : derrière un découplage, chaque départ a la sienne ; sans découplage, seulement si c'est demandé ou si une vanne 3 voies de mélange l'impose
        foreach (var ci in circuits) ci.pompe = decouple || ci.pompe == true || (Chaud.estPlancher(ci) && ci.v3v) || (Chaud.estRadiateur(ci) && ci.v3v);
        if (!decouple && circuits.Any(ci => ci.pompe == true)) c.questions.Add("Pompes de départ sans découplage : elles se mettent en série avec la pompe de production (à vérifier, ou dire « bouteille »).");

        // Puissances : celles de la fiche seulement. Sans puissance, le départ est « à calculer » : ni débit ni HMT (décision Thomas, 20/11/2026)
        var sansPuissance = 0;
        foreach (var ci in circuits)
        {
            var max = Chaud.estRadiateur(ci) ? 16 : 4;
            if (ci.nombre > max) c.questions.Add($"Départ « {(ci.nom == "" ? "sans nom" : ci.nom)} » : {ci.nombre} émetteurs demandés, {max} sont dessinés (les autres sont identiques).");
            ci.nombre = Math.Max(1, Math.Min(ci.nombre, max));
            if (ci.kW <= 0) { ci.kW = 0; sansPuissance++; }
        }
        if (sansPuissance > 0) c.hypotheses.Add($"Puissance non donnée sur {sansPuissance} départ{(sansPuissance > 1 ? "s" : "")} : « puissance à calculer » (déperditions) ; ni débit ni HMT pour ce{(sansPuissance > 1 ? "s" : "")} départ{(sansPuissance > 1 ? "s" : "")}.");
        var pDonnee = gens.Sum(g => g.kW);
        var pTot = pDonnee > 0 ? pDonnee : circuits.Sum(x => x.kW) + f.ecsKW;
        c.puissance = pTot; c.puissanceDonnee = pDonnee > 0;
        if (pDonnee <= 0) c.hypotheses.Add(pTot > 0 ? $"Puissance de production non donnée : somme des puissances données, {Fmt.n(pTot, 0)} kW (à vérifier)." : "Puissance de production à calculer (déperditions, besoins d'eau chaude).");

        var b = new B(new Schema(name: nom));
        b.s.temperature = (c.regimeDepart + c.regimeRetour) / 2;
        // ECS d'une PAC : vanne 3 voies directionnelle en sortie de PAC, avant le tampon (RAGE PAC 2013 p. 20 et p. 27) ; options : circulateur dédié, charge depuis le tampon
        var ecsV3V = ecs && pac && f.chargeEcs is ChargeEcs.nonDit or ChargeEcs.vanne3V;
        if (ecs && pac) c.hypotheses.Add(ecsV3V ? "ECS de la PAC : vanne 3 voies directionnelle en sortie de PAC, avant le tampon (priorité ECS, R12 p. 20 et 27). Options : circulateur dédié, charge depuis le tampon."
                                                 : "ECS de la PAC : charge par circulateur depuis le réseau (option demandée).");
        var k = new Chaud(b, c, f) { gens = gens, circuits = circuits, ecs = ecs, reseau = reseau, dT = dT, pTot = pTot, dec = dec, decouple = decouple, serieRetour = serieRetour, commune = commune, ecsV3V = ecsV3V };
        var (fd, xd) = k.production();
        var (ca, cr, rd, xr, xcol) = k.decouplage(fd, xd);
        var sd = !decouple && circuits.Any(Chaud.aDebitVariable);
        var x = k.collecteurs(ca, xcol, sd, prioriteEcs: ecs && !decouple && !ecsV3V);
        x = k.departs(x);
        if (ecs) k.ecsBallon(x);
        k.retour(cr, rd, xr, xcol);
        k.finir(xcol + 60);

        // Ce qui a été compris, en clair
        var types = string.Join(" + ", gens.Select(Chaud.nomType).Distinct()).ToLowerInvariant();
        var prod = reseau ? "sous-station (échangeur), vanne 2 voies de régulation au primaire" : n > 1 ? $"{n} générateurs en cascade ({types}), {(commune ? "pompe commune et une vanne 2 voies tout ou rien par générateur" : "une pompe de charge, un clapet et une vanne d'équilibrage par générateur")}" : types;
        c.lignes.Add($"Production : {prod}{(c.puissanceDonnee ? $", {Fmt.n(pTot, 0)} kW" : " (puissance à calculer)")}, régime {Fmt.n(c.regimeDepart, 0)}/{Fmt.n(c.regimeRetour, 0)} °C");
        if (n > 1) c.lignes.Add(f.vaseParGenerateur ? "Un vase par générateur, côté générateur de ses vannes" : "Vase commun relié à chaque générateur par une conduite d'expansion qu'aucune vanne ne coupe");
        if (bois) c.lignes.Add("Protection retour : vanne 3 voies anti-retour froid sur le retour chaudière" + (gens.Any(g => g.genre == TypeGen.buches) ? ", décharge thermique raccordée" : ""));
        if (dec is { } dd) c.lignes.Add($"Découplage : {(decouple ? dd.nom.ToLowerInvariant() : "tampon 2 piquages en série")}");
        if (sd) c.lignes.Add("Soupape différentielle en tête de distribution (pompe de production sans découplage)");
        foreach (var ci in circuits)
        {
            var quoi = Chaud.estRadiateur(ci) ? $"{ci.nombre} radiateur{(ci.nombre > 1 ? "s" : "")}" : (Chaud.estPlancher(ci) ? "plancher chauffant" : $"{ci.nombre} batterie{(ci.nombre > 1 ? "s" : "")} ({ci.emetteur})");
            var avec = new List<string>();
            if (ci.pompe == true) avec.Add(Chaud.estPlancher(ci) ? "pompe et clapet" : "pompe à vitesse variable et clapet");
            if (ci.v3v) avec.Add("vanne 3 voies");
            if (Chaud.estPlancher(ci)) avec.Add("thermostat de sécurité qui coupe la pompe");
            avec.AddRange(ci.plus);
            c.lignes.Add($"Départ « {(ci.nom.Trim() == "" ? "circuit" : ci.nom.Trim())} » : {quoi}{(avec.Count > 0 ? ", " + string.Join(", ", avec) : "")}");
        }
        if (ecs) c.lignes.Add($"Ballon ECS de {Fmt.n(c.ballonL, 0)} L : groupe de sécurité 7 bar, réducteur de pression, mitigeur thermostatique{(c.bouclageECS ? ", bouclage avec pompe, clapet et vanne d'équilibrage" : "")}{(decouple ? ", charge par pompe" : ", priorité ECS par deux vannes 2 voies")}");
        if (c.solaire) c.lignes.Add($"Boucle solaire de {Fmt.n(c.surfaceSolaire, 1)} m² avec sa station et son régulateur");
        if (ecs) c.questions.Add("Logique ECS dessinée selon la pratique courante : à valider avant chantier.");
        return (b.s, c);
    }

    /// Chauffe-eau seul (sans générateur décrit) : ballon, sanitaire et boucle solaire. Aucun générateur n'est inventé.
    static (Schema, Comprehension) chauffeEau(Fiche f, string nom, Comprehension c)
    {
        var b = new B(new Schema(name: nom));
        var bal = b.put(SymbolKind.ballon, 300, 268, label: $"ECS {Fmt.n(c.ballonL, 0)} L", info: $"{Fmt.n(c.ballonL, 0)} L, appoint électrique");
        Briques.sanitaire(b, bal, 300, c, f.bouclage);
        if (c.solaire) { SchemaGenerator.solaire(b, bal, c); SchemaGenerator.cablerRegulation(b, 0, 0); }
        Briques.finirPompes(b);
        c.lignes.Add($"Chauffe-eau seul : ballon de {Fmt.n(c.ballonL, 0)} L avec appoint électrique, groupe de sécurité, réducteur, mitigeur");
        if (c.solaire) c.lignes.Add($"Boucle solaire de {Fmt.n(c.surfaceSolaire, 1)} m² avec sa station et son régulateur");
        c.hypotheses.Add("Aucun générateur décrit : pas de chaudière dessinée ; préciser l'appoint s'il n'est pas électrique.");
        return (b.s, c);
    }
}
