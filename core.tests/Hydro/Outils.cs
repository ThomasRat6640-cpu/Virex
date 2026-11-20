// Outils des tests hydrauliques : fiches types, mutations (retirer, insérer, supprimer un organe) et banc de schémas piégés.
using System.Text.Json.Nodes;
using Virex.Core;
using Virex.Core.Hydro;

static class Outils
{
    public static (Schema s, PidGen.SchemaGenerator.Comprehension c) Composer(string json) => PidCompose.composer(PidCompose.lire((JsonObject)JsonNode.Parse(json)!), "Essai");
    public static Schema S(string json) => Composer(json).s;
    public static string Audit(string nom) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fiches", nom + ".json"));
    /// Les 10 schémas de la galerie du dessin (collab/thomas/galerie/) et toutes les fiches, par chemin relatif « dossier/nom ».
    public static IEnumerable<string> FichesEtGalerie => new[] { "fiches", "galerie" }.SelectMany(d => Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, d), "*.json").Select(f => d + "/" + Path.GetFileNameWithoutExtension(f))).OrderBy(x => x);
    public static string Fiche(string chemin) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, chemin + ".json"));
    public static IEnumerable<string> FichesAudit => Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "fiches"), "*.json").Select(Path.GetFileNameWithoutExtension).OrderBy(x => x)!;

    public static List<Constat> V(Schema s) => Verificateur.verifier(s);
    public static bool A(Schema s, string regle) => V(s).Any(c => c.Regle == regle);
    public static IEnumerable<Constat> Bloquants(Schema s) => V(s).Where(c => c.Gravite == Gravite.Bloquant);

    // Fiches types
    public const string Simple = """{"generateurs":[{"type":"chaudiere gaz","kW":24}],"decouplage":"aucun","circuits":[{"nom":"Radiateurs","emetteur":"radiateur","nombre":4,"kW":6}],"ecs":{"ballon_L":150,"kW":12}}""";
    public const string Bouteille = """{"generateurs":[{"type":"chaudiere gaz","kW":35}],"decouplage":"bouteille","circuits":[{"nom":"RDC","emetteur":"radiateur","nombre":4,"kW":6},{"nom":"Étage","emetteur":"radiateur","nombre":3,"kW":4.5}],"ecs":{"ballon_L":200,"kW":15}}""";
    public const string FicheCascade = """{"generateurs":[{"type":"chaudiere gaz","kW":60},{"type":"chaudiere gaz","kW":60}],"circuits":[{"emetteur":"radiateur","nombre":6,"kW":9}]}""";
    public const string Plancher = """{"generateurs":[{"type":"chaudiere gaz","kW":30}],"decouplage":"bouteille","circuits":[{"nom":"Plancher","emetteur":"plancher chauffant","kW":6}]}""";
    public const string Tampon = """{"generateurs":[{"type":"chaudiere fioul","kW":45}],"decouplage":"tampon 4 piquages","circuits":[{"emetteur":"radiateur","nombre":6,"kW":9}]}""";
    public const string PacDirect = """{"generateurs":[{"type":"pompe a chaleur air eau","kW":12}],"decouplage":"aucun","circuits":[{"emetteur":"radiateur","nombre":5,"kW":7.5}]}""";
    public const string Condensation = """{"generateurs":[{"type":"chaudiere condensation","kW":20}],"circuits":[{"emetteur":"radiateur","nombre":3,"kW":4.5},{"emetteur":"radiateur","nombre":3,"kW":4.5}]}""";
    public const string Buches = """{"generateurs":[{"type":"chaudiere buches","kW":30}],"circuits":[{"emetteur":"radiateur","nombre":8,"kW":12}]}""";
    public const string Granules = """{"generateurs":[{"type":"chaudiere granules","kW":25}],"circuits":[{"emetteur":"radiateur","nombre":6,"kW":9}]}""";
    public const string FicheSousStation = """{"generateurs":[{"type":"sous-station","kW":80}],"regime_primaire":"90/60","circuits":[{"emetteur":"radiateur","nombre":4,"kW":6}]}""";
    public const string Froid = """{"generateurs":[{"type":"groupe froid","kW":200},{"type":"groupe froid","kW":200}],"circuits":[{"nom":"CTA","emetteur":"CTA","nombre":1,"kW":150},{"nom":"Ventilos","emetteur":"ventilo-convecteur","nombre":3,"kW":60}]}""";
    public const string SolaireChaudiere = """{"generateurs":[{"type":"chaudiere gaz","kW":24}],"decouplage":"bouteille","circuits":[{"emetteur":"radiateur","nombre":4,"kW":6}],"ecs":{"ballon_L":300,"solaire_m2":4,"kW":10}}""";
    public const string ChauffeEauBouclage = """{"ecs":{"ballon_L":500,"solaire_m2":8,"bouclage":true}}""";
    public const string FicheVapeur = """{"generateurs":[{"type":"chaudiere vapeur","kW":500}],"circuits":[{"nom":"Process","emetteur":"echangeur","nombre":1}],"vapeur":{"pression_bar":8,"condensats":"relevage"}}""";

    // Mutations
    public static IEnumerable<SchemaPipe> Tuyaux(Schema s, SchemaItem it) => s.pipes.Where(p => p.role != PipeRole.signal && (p.from == it.id || p.to == it.id)).ToList();
    public static SchemaItem Voisin(Schema s, SchemaItem it, int port)
    {
        var p = s.pipes.First(x => x.role != PipeRole.signal && ((x.from == it.id && x.fromPort == port) || (x.to == it.id && x.toPort == port)));
        return s.item(p.from == it.id ? p.to : p.from)!;
    }
    /// Retire un organe en ligne et recolle ses deux voisins.
    public static void Retirer(Schema s, SchemaItem it)
    {
        var ps = Tuyaux(s, it).ToList();
        if (ps.Count == 2)
        {
            (string id, int port) bout(SchemaPipe p) => p.from == it.id ? (p.to, p.toPort) : (p.from, p.fromPort);
            var (a, pa) = bout(ps[0]); var (b, pb) = bout(ps[1]);
            s.pipes.Add(new SchemaPipe(a, pa, b, pb, "T+", ps[0].role));
        }
        Supprimer(s, it);
    }
    public static void Supprimer(Schema s, SchemaItem it) { s.pipes.RemoveAll(p => p.from == it.id || p.to == it.id); s.items.Remove(it); }
    /// Pose un organe au milieu d'une conduite.
    public static SchemaItem Inserer(Schema s, SchemaPipe p, SymbolKind k)
    {
        var a = s.item(p.from)!; var b = s.item(p.to)!;
        var it = new SchemaItem(k, (a.x + b.x) / 2 + 3, (a.y + b.y) / 2 + 3, label: k.prefixe + "+");
        s.items.Add(it); s.pipes.Remove(p);
        s.pipes.Add(new SchemaPipe(p.from, p.fromPort, it.id, 0, "Ta", p.role));
        s.pipes.Add(new SchemaPipe(it.id, 1, p.to, p.toPort, "Tb", p.role));
        return it;
    }
    /// Retire une vanne 3 voies de mélange : A et AB recollés, dérivation B supprimée.
    public static void RetirerV3V(Schema s, SchemaItem v)
    {
        (string, int) bout(int port) { var p = s.pipes.First(x => x.role != PipeRole.signal && ((x.from == v.id && x.fromPort == port) || (x.to == v.id && x.toPort == port))); return p.from == v.id ? (p.to, p.toPort) : (p.from, p.fromPort); }
        var (a, pa) = bout(0); var (b, pb) = bout(1);
        s.pipes.Add(new SchemaPipe(a, pa, b, pb, "T+", PipeRole.retour));
        Supprimer(s, v);
    }

    /// Retire une bouteille ou un tampon 4 piquages : le primaire est raccordé directement au secondaire.
    public static void RetirerDecouplage(Schema s, SchemaItem d)
    {
        (string, int)? bout(int port) { var p = s.pipes.FirstOrDefault(x => x.role != PipeRole.signal && ((x.from == d.id && x.fromPort == port) || (x.to == d.id && x.toPort == port))); return p == null ? null : (p.from == d.id ? (p.to, p.toPort) : (p.from, p.fromPort)); }
        if (bout(0) is { } a && bout(2) is { } b) s.pipes.Add(new SchemaPipe(a.Item1, a.Item2, b.Item1, b.Item2, "T+", PipeRole.aller));
        if (bout(3) is { } c && bout(1) is { } e) s.pipes.Add(new SchemaPipe(c.Item1, c.Item2, e.Item1, e.Item2, "T+", PipeRole.retour));
        Supprimer(s, d);
    }

    /// Banc de schémas piégés : chaque piège est un schéma correct qu'on fausse, et la règle qui doit le voir.
    public static readonly List<(string nom, string fiche, Action<Schema> fausser, string regle)> Pieges =
    [
        ("raccord de radiateur libre", Simple, s => s.pipes.Remove(s.pipes.First(x => s.item(x.from)?.kind == SymbolKind.radiateur && x.fromPort == 1)), "BOUCLE-FERMEE"),
        ("conduite après le dernier piquage", Simple, s => { var n = s.items.First(i => i.kind == SymbolKind.noeud && Math.Abs(i.y - 300) < 1); var m = new SchemaItem(SymbolKind.noeud, n.x, n.y + 60); s.items.Add(m); s.pipes.Add(new SchemaPipe(n.id, 0, m.id, 0, "T+", PipeRole.aller)); }, "CONDUITE-APRES-DERNIER-PIQUAGE"),
        ("clapet absent au refoulement", Simple, s => Retirer(s, Voisin(s, s.items.First(i => i.label == "P1"), 1)), "POMPE-CLAPET-REFOULEMENT"),
        ("plancher sans vanne au retour", Plancher, s => Retirer(s, Voisin(s, s.items.First(i => i.kind == SymbolKind.plancher), 1)), "ISOLEMENT-EQUIPEMENT"),
        ("générateur sans soupape", Simple, s => Supprimer(s, s.items.First(i => i.kind == SymbolKind.soupape)), "SECU-SOUPAPE-PRESENTE"),
        ("vanne entre la chaudière et sa soupape", Simple, s => Inserer(s, s.pipes.First(p => s.item(p.from)?.kind == SymbolKind.chaudiere && p.fromPort == 1), SymbolKind.vanne), "SECU-SOUPAPE-SANS-ISOLEMENT"),
        ("vanne entre le groupe froid et sa soupape", Froid, s => Inserer(s, s.pipes.First(p => s.item(p.from)?.kind == SymbolKind.groupeFroid && p.fromPort == 1), SymbolKind.vanne), "SECU-SOUPAPE-SANS-ISOLEMENT"),
        ("circuit fermé sans vase", Simple, s => Supprimer(s, s.items.First(i => i.kind == SymbolKind.vase)), "SECU-VASE-PRESENT"),
        ("vanne du vase non condamnée", Simple, s => s.items.First(i => Topologie.condamnee(i)).info = "", "SECU-VASE-ISOLEMENT"),
        ("cascade sans conduite d'expansion", FicheCascade, s => s.pipes.Remove(s.pipes.First(p => p.label == "Expansion")), "SECU-VASE-ISOLEMENT"),
        ("eau froide sans disconnecteur", Simple, s => Retirer(s, s.items.First(i => i.kind == SymbolKind.disconnecteur)), "REMPLISSAGE-DISCONNECTEUR"),
        ("disconnecteur sans filtre", Simple, s => Retirer(s, Voisin(s, s.items.First(i => i.kind == SymbolKind.disconnecteur), 0)), "DISCONNECTEUR-ENSEMBLE"),
        ("pompes en série sans découplage", Bouteille, s => RetirerDecouplage(s, s.items.First(i => i.kind == SymbolKind.bouteilleMelange)), "DECOUPLAGE-POMPES-SERIE"),
        ("PAC en direct sans soupape différentielle", PacDirect, s => Supprimer(s, s.items.First(i => i.kind == SymbolKind.soupapeDiff)), "DECOUPLAGE-DEBIT-PRODUCTION"),
        ("vanne 3 voies aux voies inversées", Plancher, s => { var v = s.items.First(i => i.kind == SymbolKind.vanne3V); foreach (var p in s.pipes.Where(p => p.role != PipeRole.signal && (p.from == v.id || p.to == v.id))) { if (p.from == v.id) p.fromPort = p.fromPort == 0 ? 2 : p.fromPort == 2 ? 0 : p.fromPort; if (p.to == v.id) p.toPort = p.toPort == 0 ? 2 : p.toPort == 2 ? 0 : p.toPort; } }, "V3V-PORTS"),
        ("vanne 3 voies de mélange en répartition", Plancher, s => s.items.First(i => i.kind == SymbolKind.vanne3V).info = "répartition", "V3V-PAS-EN-REPARTITION"),
        ("pompe fixe contre des robinets thermostatiques", Bouteille, s => s.items.First(i => i.label == "P 1").info = "", "DEBIT-VARIABLE-SANS-PROTECTION"),
        ("thermostat de plancher non câblé", Plancher, s => s.pipes.RemoveAll(p => p.role == PipeRole.signal && (s.item(p.from)?.kind == SymbolKind.aquastat || s.item(p.to)?.kind == SymbolKind.aquastat)), "PLANCHER-SECURITE-TEMPERATURE"),
        ("plancher sans thermostat de sécurité", Plancher, s => Supprimer(s, s.items.First(i => i.kind == SymbolKind.aquastat)), "PLANCHER-SECURITE-TEMPERATURE"),
        ("ballon ECS sans groupe de sécurité", Simple, s => Retirer(s, s.items.First(i => i.kind == SymbolKind.groupeSecu)), "ECS-GROUPE-SECURITE"),
        ("bûches sans protection retour", Buches, s => RetirerV3V(s, s.items.First(i => i.kind == SymbolKind.vanne3V && i.label.Contains("anti-retour"))), "BOIS-PROTECTION-RETOUR"),
        ("granulés sans protection retour", Granules, s => RetirerV3V(s, s.items.First(i => i.kind == SymbolKind.vanne3V && i.label.Contains("anti-retour"))), "GRANULES-PROTECTION-RETOUR"),
        ("bûches sans décharge thermique", Buches, s => Retirer(s, s.items.First(i => i.kind == SymbolKind.soupapeThermique)), "BOIS-DECHARGE-THERMIQUE"),
        ("sous-station sans régulation primaire", FicheSousStation, s => Retirer(s, s.items.First(i => i.label == "V2V primaire")), "SST-REGULATION-PRIMAIRE"),
        ("collecteur vapeur sans purgeur", FicheVapeur, s => Retirer(s, s.items.Where(i => i.kind == SymbolKind.purgeurVapeur).OrderBy(i => Math.Abs(i.y - s.items.First(p => p.kind == SymbolKind.potPurge).y)).First()), "VAP-PURGE-LIGNE"),
        ("échangeur vapeur sans purgeur", FicheVapeur, s => Retirer(s, s.items.Where(i => i.kind == SymbolKind.purgeurVapeur).OrderBy(i => s.items.Where(e => e.kind == SymbolKind.echangeur).Min(e => Math.Abs(e.x - i.x) + Math.Abs(e.y - i.y))).First()), "VAP-ECHANGEUR-PURGEUR"),
        ("secondaire d'échangeur vapeur sans pompe", FicheVapeur, s => Retirer(s, s.items.First(i => i.label.StartsWith("P sec"))), "ECH-SECONDAIRE-BOUCLE"),
        ("secondaire d'échangeur vapeur ouvert", FicheVapeur, s => s.pipes.RemoveAll(p => (s.item(p.to)?.kind == SymbolKind.echangeur && p.toPort == 3) || (s.item(p.from)?.kind == SymbolKind.echangeur && p.fromPort == 3)), "ECH-SECONDAIRE-BOUCLE"),
        ("échangeur vapeur sans vase au secondaire", FicheVapeur, s => Supprimer(s, s.items.Where(i => i.kind == SymbolKind.vase).OrderByDescending(i => i.y).First()), "SECU-VASE-ECHANGEUR"),
        ("clapet inversé entre la chaudière et son vase", Simple, s => Inserer(s, s.pipes.First(p => s.item(p.to)?.kind == SymbolKind.chaudiere && p.toPort == 0), SymbolKind.clapet), "SECU-ETATS-VANNES"),
        ("générateur qui charge seul le ballon sans vase", Simple, s =>
        {
            // Le vase est déplacé sur le collecteur chauffage, après la vanne 2 voies coupée pendant la charge du ballon
            Supprimer(s, s.items.First(i => i.kind == SymbolKind.vase));
            var v2 = s.items.First(i => i.label == "V2V chauffage");
            var n = s.item(s.pipes.First(p => p.from == v2.id && p.fromPort == 1).to)!;
            var vc = new SchemaItem(SymbolKind.vanne, n.x + 5, n.y + 40, rotation: 90, label: "V+", info: "condamnée (cadenas)"); s.items.Add(vc);
            var ve = new SchemaItem(SymbolKind.vase, n.x + 5, n.y + 90, label: "VE+"); s.items.Add(ve);
            s.pipes.Add(new SchemaPipe(n.id, 0, vc.id, 0, "Ta", PipeRole.aller)); s.pipes.Add(new SchemaPipe(vc.id, 1, ve.id, 0, "Tb", PipeRole.aller));
        }, "SECU-VASE-ISOLEMENT"),
        ("émetteurs sans puissance", Simple, s => { foreach (var r in s.items.Where(i => i.kind == SymbolKind.radiateur)) r.puissance = 0; }, "PUISSANCE-A-CALCULER"),
        ("eau froide arrivant hors du piquage bas", """{"ecs":{"ballon_L":300,"solaire_m2":5}}""", s => { var b = s.items.First(i => i.kind == SymbolKind.ballon); foreach (var p in s.pipes.Where(p => p.role == PipeRole.ef && ((p.to == b.id && p.toPort == 3) || (p.from == b.id && p.fromPort == 3)))) { if (p.to == b.id) p.toPort = 7; else p.fromPort = 7; } }, "SOL-EF-ENTREE"),
        ("bouclage revenant dans le stockage solaire", ChauffeEauBouclage, s => s.items.First(i => i.kind == SymbolKind.ballon).info = "", "SOL-BOUCLAGE-BALLON-SOLAIRE"),
        ("solaire en haut du ballon, appoint en bas", SolaireChaudiere, s => { var b = s.items.First(i => i.kind == SymbolKind.ballon); int sw(int p) => p switch { 0 => 4, 1 => 5, 4 => 0, 5 => 1, _ => p }; foreach (var p in s.pipes) { if (p.from == b.id) p.fromPort = sw(p.fromPort); if (p.to == b.id) p.toPort = sw(p.toPort); } }, "SOL-APPOINT-AU-DESSUS"),
        ("solaire et appoint sur le même circuit", SolaireChaudiere, s => { var cs = s.items.First(i => i.kind == SymbolKind.capteurSolaire); var nSol = s.item(s.pipes.First(p => p.to == cs.id || p.from == cs.id && p.role != PipeRole.signal).from == cs.id ? s.pipes.First(p => p.from == cs.id && p.role != PipeRole.signal).to : s.pipes.First(p => p.to == cs.id && p.role != PipeRole.signal).from)!; var bt = s.items.First(i => i.kind == SymbolKind.bouteilleMelange); s.pipes.Add(new SchemaPipe(nSol.id, 0, bt.id, 1, "T+", PipeRole.retour)); }, "SOL-APPOINT-EAU-MORTE"),
        ("condensats qui ne reviennent pas", FicheVapeur, s => s.pipes.RemoveAll(p => (s.item(p.to)?.kind == SymbolKind.bache && p.toPort == 0) || (s.item(p.from)?.kind == SymbolKind.bache && p.fromPort == 0)), "VAP-CONDENSATS-RETOUR"),
    ];
    public static Schema Piege(string nom)
    {
        var (_, fiche, fausser, _) = Pieges.First(p => p.nom == nom);
        var s = S(fiche); fausser(s); return s;
    }
}
