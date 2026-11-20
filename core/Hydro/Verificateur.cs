// Vérificateur hydraulique : applique les règles de nature « contrôle » à n'importe quel schéma (composé par l'IA, généré depuis un texte,
// dessiné à la main dans l'éditeur). Rend une liste structurée : règle, gravité, organe, message court en français, source.
using static Virex.Core.PidCalc;

namespace Virex.Core.Hydro;

public sealed record Constat(string Regle, Gravite Gravite, string Organe, string Message, string Source);

public static class Verificateur
{
    static string nom(SchemaItem it) => it.label.Trim() != "" ? it.label : it.kind.nom;

    public static List<Constat> verifier(Schema s)
    {
        var o = new List<Constat>();
        if (s.kind != SchemaKind.hydraulique || s.items.Count == 0) return o;
        var t = new Topologie(s);
        void C(string regle, SchemaItem? it, string msg) { var r = Regles.get(regle); o.Add(new Constat(regle, r.Gravite, it == null ? "" : nom(it), msg, r.Source)); }

        BoucleFermee(s, t, C);
        Pompes(s, t, C);
        Securite(s, t, C);
        Remplissage(s, t, C);
        Decouplage(s, t, C);
        Regulation(s, t, C);
        Isolement(s, t, C);
        Domaines(s, t, C);
        EtatsVannes(s, t, C);
        Puissances(s, C);
        return o.OrderBy(c => c.Gravite).ToList();
    }

    /// Textes des bloquants et avertissements (la forme de l'ancien contrôle).
    public static List<string> textes(Schema s) => verifier(s).Where(c => c.Gravite != Gravite.Conseil).Select(c => c.Message).Distinct().ToList();

    // MARK: - Doctrine : boucles fermées, conduites, clapets

    static void BoucleFermee(Schema s, Topologie t, Action<string, SchemaItem?, string> C)
    {
        // Les vannes en bout de réseau (arrivée d'un réseau de chaleur, vidange) et les ballons ont un côté libre : c'est normal.
        // Un ballon tampon peut avoir des piquages bouchés (2 piquages en série) : au moins deux doivent être raccordés.
        var libresAdmis = new[] { SymbolKind.noeud, SymbolKind.regulateur, SymbolKind.vanne, SymbolKind.vanneNF, SymbolKind.ballon, SymbolKind.vannePapillon, SymbolKind.ballonTampon };
        foreach (var bt in s.items.Where(i => i.kind == SymbolKind.ballonTampon && Enumerable.Range(0, 4).Count(p => t.liaisons(i, p).Count > 0) < 2))
            C("BOUCLE-FERMEE", bt, $"{bt.kind.nom} {bt.label} : un raccord n'est relié à rien (une boucle doit être fermée).");
        foreach (var it in s.items.Where(i => !libresAdmis.Contains(i.kind)))
        {
            var g = PidCalc.groupes(it.kind);
            var libres = Enumerable.Range(0, Math.Min(2, it.kind.ports.Count)).Where(k => g.Any(x => x.Contains(k)) && t.liaisons(it, k).Count == 0);
            if (libres.Any()) C("BOUCLE-FERMEE", it, $"{it.kind.nom} {it.label} : un raccord n'est relié à rien (une boucle doit être fermée).");
        }
        foreach (var n in s.items.Where(i => i.kind == SymbolKind.noeud && t.degre(i) == 1))
            C("CONDUITE-APRES-DERNIER-PIQUAGE", n, "Une conduite continue après le dernier piquage : à couper au dernier té.");
    }

    static void Pompes(Schema s, Topologie t, Action<string, SchemaItem?, string> C)
    {
        foreach (var p in s.items.Where(Topologie.estPompe))
        {
            if (p.kind == SymbolKind.pompeDouble && Assistant.norm(p.info).Contains("clapet integre")) continue;
            if (Assistant.norm(p.info).Contains("autovidang")) continue;   // solaire autovidangeable : pas de clapet, voulu (R14 p. 15-18)
            if (!t.liaisons(p, 1).Any(l => l.vers.kind == SymbolKind.clapet))
                C("POMPE-CLAPET-REFOULEMENT", p, $"Pompe {p.label} : pas de clapet anti-retour collé à son refoulement.");
        }
    }

    // MARK: - Sécurité : soupape, vase, liaisons de sécurité

    static void Securite(Schema s, Topologie t, Action<string, SchemaItem?, string> C)
    {
        var circuits = t.circuits();
        foreach (var g in s.items.Where(Topologie.estGenerateur))
        {
            var ports = Topologie.portsGenerateur(g).Where(p => t.liaisons(g, p).Count > 0).ToList();
            if (ports.Count == 0) continue;
            // Soupape : seulement des tés entre le générateur et elle
            var directe = t.atteints(g, ports, x => x.kind == SymbolKind.noeud).Any(x => x.kind == SymbolKind.soupape);
            if (!directe)
            {
                var loin = t.atteints(g, ports, x => !Topologie.estGenerateur(x)).Any(x => x.kind == SymbolKind.soupape);
                if (loin) C("SECU-SOUPAPE-SANS-ISOLEMENT", g, $"{nom(g)} : un organe sépare le générateur de sa soupape (aucun organe n'est admis).");
                else C("SECU-SOUPAPE-PRESENTE", g, $"{nom(g)} : générateur sans soupape de sécurité.");
            }
            if (g.kind == SymbolKind.chaudiereVapeur || autovidangeable(g)) continue;   // vapeur : bâche à l'air libre ; solaire autovidangeable : pas de vase (R14 p. 15-18)
            // Vase : rien de fermable entre le générateur et lui, sauf une vanne condamnée
            var relie = t.atteints(g, ports, passeExpansion).Any(x => x.kind == SymbolKind.vase);
            if (!relie)
            {
                var circuit = circuits.FirstOrDefault(c => c.Contains(g.id)) ?? [];
                var vase = s.items.Any(i => i.kind == SymbolKind.vase && circuit.Contains(i.id));
                if (vase) C("SECU-VASE-ISOLEMENT", g, $"{nom(g)} : une vanne non condamnée peut couper le générateur de son vase.");
                else C("SECU-VASE-PRESENT", g, "Circuit fermé sans vase d'expansion.");
            }
        }
        foreach (var v in s.items.Where(i => i.kind == SymbolKind.vase && t.degre(i) > 0))
            if (!t.atteints(v, [0], x => x.kind == SymbolKind.noeud).Any(x => x.kind == SymbolKind.vanneNF))
                C("VASE-PURGE-CONTROLE", v, $"Vase {v.label} : prévoir un robinet de vidange pour contrôler le gonflage.");
        foreach (var c in circuits)
        {
            var its = c.Select(t.item).OfType<SchemaItem>().ToList();
            var g = its.FirstOrDefault(i => Topologie.estGenerateur(i) && i.kind != SymbolKind.chaudiereVapeur);
            if (g == null || !its.Any(i => i.kind == SymbolKind.vase)) continue;
            if (!its.Any(i => i.kind == SymbolKind.purgeur) || !its.Any(i => i.kind == SymbolKind.vanneNF && Topologie.fonction(i) == Fonction.Vidange))
                C("PURGEUR-ET-VIDANGE", g, $"Circuit de {nom(g)} : prévoir un purgeur au point haut et une vidange au point bas.");
        }
    }

    static bool autovidangeable(SchemaItem g) => g.kind == SymbolKind.capteurSolaire && Assistant.norm(g.info).Contains("autovidang");

    /// Traversée admise entre un générateur et son vase.
    static bool passeExpansion(SchemaItem x)
    {
        var k = x.kind;
        if (k == SymbolKind.vanne || k == SymbolKind.vannePapillon || k == SymbolKind.vanneNF) return Topologie.condamnee(x);
        return !new[] { SymbolKind.vanne2VMot, SymbolKind.robinetThermo, SymbolKind.teReglage, SymbolKind.soupapeThermique, SymbolKind.detendeurPression,
                        SymbolKind.disconnecteur, SymbolKind.groupeSecu, SymbolKind.mitigeur, SymbolKind.detendeurVapeur, SymbolKind.purgeurVapeur }.Contains(k);
    }

    // MARK: - Eau froide et disconnecteur

    static void Remplissage(Schema s, Topologie t, Action<string, SchemaItem?, string> C)
    {
        var fermes = new[] { PipeRole.aller, PipeRole.retour, PipeRole.egAller, PipeRole.egRetour, PipeRole.recup };
        foreach (var ef in s.items.Where(i => i.kind == SymbolKind.eauFroide))
        {
            var arr = t.parcourir(ef, [0], x => x.kind != SymbolKind.disconnecteur && x.kind != SymbolKind.groupeSecu && x.kind != SymbolKind.soupapeThermique);
            var touche = arr.Any(a => t.item(a.id) is { } x && x.kind != SymbolKind.disconnecteur && x.kind != SymbolKind.groupeSecu && x.kind != SymbolKind.soupapeThermique
                && (x.kind == SymbolKind.noeud ? [0] : Topologie.groupes(x.kind).Where(g => g.Contains(a.port)).SelectMany(g => g).DefaultIfEmpty(a.port))
                    .Any(p => t.liaisons(x, p).Any(l => fermes.Contains(l.pipe.role))));
            if (touche) C("REMPLISSAGE-DISCONNECTEUR", ef, $"{nom(ef)} : l'eau froide arrive dans un circuit fermé sans disconnecteur.");
        }
        foreach (var d in s.items.Where(i => i.kind == SymbolKind.disconnecteur))
        {
            var amont = suite(t, d, 0, 2);
            var aval = suite(t, d, 1, 1);
            var ok = amont.Count == 2 && amont[0].kind == SymbolKind.filtre && estVanne(amont[1]) && aval.Count == 1 && estVanne(aval[0]);
            if (!ok) C("DISCONNECTEUR-ENSEMBLE", d, $"Disconnecteur {d.label} : vanne et filtre en amont, vanne en aval.");
        }
    }
    static bool estVanne(SchemaItem x) => x.kind == SymbolKind.vanne || x.kind == SymbolKind.vanneNF || x.kind == SymbolKind.vannePapillon;
    /// Les `n` premiers organes (hors tés) en suivant la conduite depuis un raccord.
    static List<SchemaItem> suite(Topologie t, SchemaItem it, int port, int n)
    {
        var o = new List<SchemaItem>();
        var l = t.liaisons(it, port).FirstOrDefault();
        var venu = it;
        while (l.pipe != null && o.Count < n)
        {
            var x = l.vers;
            if (x.kind != SymbolKind.noeud) o.Add(x);
            var sortie = x.kind == SymbolKind.noeud ? t.liaisons(x).Where(z => z.pipe.id != l.pipe.id && !t.brancheMorte(x, z.pipe)).Select(z => (z.pipe, z.vers, z.port)).ToList()
                : Topologie.groupes(x.kind).Where(g => g.Contains(l.port)).SelectMany(g => g).Where(p => p != l.port).SelectMany(p => t.liaisons(x, p)).ToList();
            if (sortie.Count != 1) break;
            l = sortie[0];
        }
        return o;
    }

    // MARK: - Découplage

    static void Decouplage(Schema s, Topologie t, Action<string, SchemaItem?, string> C)
    {
        var decs = s.items.Where(t.estDecouplage).ToList();
        foreach (var c in t.circuits())
        {
            var its = c.Select(t.item).OfType<SchemaItem>().ToList();
            var pompes = its.Where(i => Topologie.estPompe(i)).ToList();
            if (pompes.Count >= 2 && !its.Any(t.estDecouplage))
                C("DECOUPLAGE-POMPES-SERIE", pompes[1], $"{pompes.Count} pompes dans le même circuit sans découplage : elles se gênent.");
        }
        foreach (var g in s.items.Where(i => i.kind == SymbolKind.pac || i.kind == SymbolKind.groupeFroid))
        {
            var bouclee = t.parcourir(g, [1], x => x.id != g.id && toujoursOuvert(x)).Contains((g.id, 0));
            if (!bouclee && t.liaisons(g, 1).Count > 0) C("DECOUPLAGE-DEBIT-PRODUCTION", g, $"{nom(g)} : son débit peut tomber à zéro quand les vannes 2 voies ferment (découplage).");
        }
        foreach (var ch in s.items.Where(i => i.kind == SymbolKind.chaudiere && Assistant.norm(i.label + " " + i.info).Contains("condens")))
            if (t.atteints(ch, [0, 1], x => !t.estDecouplage(x)).Any(t.estDecouplage))
                C("DECOUPLAGE-CONDENSATION", ch, $"{nom(ch)} : bouteille inutile si la chaudière n'a pas de débit minimal ; sinon loi d'eau basse, sondes sur la bouteille, pompe primaire à débit variable.");
        if (decs.Count == 0) return;
        var r = SchemaCalc.compute(s);
        var debit = r.pompes.GroupBy(p => p.pompe.id).ToDictionary(g => g.Key, g => g.Sum(x => x.debit));
        foreach (var (d, qp, qs) in debitsDecouplage(s, t, debit))
            if (qp > 0 && qs > 0 && qp < qs * 0.999)
                C("DECOUPLAGE-DEBIT-PRIMAIRE", d, $"Débit primaire ({Fmt.n(qp, 0)} L/h) inférieur à la somme des secondaires ({Fmt.n(qs, 0)} L/h).");
    }

    /// Débits primaire et secondaire par groupe de découplages (reliés par les mêmes pompes primaires). Une pompe est primaire si elle n'atteint
    /// le découplage que par ses piquages 0 et 1, secondaire par les piquages 2 et 3.
    public static List<(SchemaItem dec, double primaire, double secondaire)> debitsDecouplage(Schema s, Topologie t, Dictionary<string, double> debit)
    {
        var decs = s.items.Where(t.estDecouplage).ToList();
        var prim = new Dictionary<string, HashSet<string>>(); var sec = new Dictionary<string, HashSet<string>>();
        foreach (var p in s.items.Where(Topologie.estPompe))
        {
            var arr = t.parcourir(p, [0, 1], x => !t.estDecouplage(x));
            var cotePrim = arr.Where(a => decs.Any(d => d.id == a.id) && a.port <= 1).Select(a => a.id).ToHashSet();
            var coteSec = arr.Where(a => decs.Any(d => d.id == a.id) && a.port is 2 or 3).Select(a => a.id).ToHashSet();
            if (cotePrim.Count > 0 && coteSec.Count == 0) prim[p.id] = cotePrim;
            else if (coteSec.Count > 0 && cotePrim.Count == 0) sec[p.id] = coteSec;
        }
        var groupes = new List<(HashSet<string> decs, HashSet<string> pompes)>();
        foreach (var (pid, ds) in prim)
        {
            var g = groupes.FirstOrDefault(x => x.decs.Overlaps(ds));
            if (g.decs == null) groupes.Add((new HashSet<string>(ds), [pid])); else { g.decs.UnionWith(ds); g.pompes.Add(pid); }
        }
        return groupes.Select(g => (t.item(g.decs.First())!, g.pompes.Sum(x => debit.GetValueOrDefault(x)), sec.Where(kv => kv.Value.Overlaps(g.decs)).Sum(kv => debit.GetValueOrDefault(kv.Key)))).ToList();
    }

    // MARK: - Régulation : vannes 3 voies, débit variable, plancher

    /// Organe qui laisse toujours passer l'eau : une vanne 2 voies de régulation ou un robinet thermostatique peut fermer ; une vanne 2 voies
    /// tout ou rien de séquence ou de priorité ECS non (une des vannes du jeu reste ouverte) ; une vanne normalement fermée est fermée.
    static bool toujoursOuvert(SchemaItem x)
    {
        if (x.kind == SymbolKind.vanne2VMot) { var i = Assistant.norm(x.info); return i.Contains("tout ou rien") || i.Contains("priorite"); }
        return x.kind != SymbolKind.robinetThermo && x.kind != SymbolKind.vanneNF;
    }
    /// La pompe garde un chemin toujours ouvert de son refoulement à son aspiration (bipasse, soupape différentielle, découplage, vanne 3 voies).
    public static bool boucleePermanente(Topologie t, SchemaItem p) => t.parcourir(p, [1], x => x.id != p.id && toujoursOuvert(x)).Contains((p.id, 0));

    static void Regulation(Schema s, Topologie t, Action<string, SchemaItem?, string> C)
    {
        foreach (var v in s.items.Where(i => i.kind == SymbolKind.vanne3V))
        {
            PipeRole? a = t.role(v, 0), b = t.role(v, 1), m = t.role(v, 2);
            if (a == null || b == null || m == null) continue;
            if (Assistant.norm(v.info).Contains("directionnelle")) continue;   // vanne d'inversion prévue pour (ECS de PAC, bascule de générateurs)
            var repartition = Assistant.norm(v.info).Contains("repartition");
            var coherent = (Topologie.estFamilleAller(a) && Topologie.estFamilleAller(b) && Topologie.estFamilleRetour(m)) || (Topologie.estFamilleRetour(a) && Topologie.estFamilleRetour(b) && Topologie.estFamilleAller(m));
            if (repartition && !Assistant.norm(v.info).Contains("prevue en repartition"))
                C("V3V-PAS-EN-REPARTITION", v, $"Vanne 3 voies {v.label} : montée en répartition, vérifier que le modèle le permet.");
            else if (!coherent && !repartition)
                C("V3V-PORTS", v, $"Vanne 3 voies {v.label} : voies A, B, AB incohérentes (A depuis l'aller, B depuis le retour, AB vers le circuit).");
        }
        foreach (var p in s.items.Where(i => Topologie.estPompe(i) && !Topologie.vitesseVariable(i)))
        {
            if (t.liaisons(p, 1).Count == 0 || t.liaisons(p, 0).Count == 0) continue;
            if (!boucleePermanente(t, p)) C("DEBIT-VARIABLE-SANS-PROTECTION", p, $"Pompe {p.label} : à vitesse fixe contre des vannes 2 voies, sans soupape différentielle ni bipasse.");
        }
        foreach (var pl in s.items.Where(i => i.kind == SymbolKind.plancher))
        {
            var aq = t.atteints(pl, [0], x => Topologie.fonction(x) != Fonction.Decouplage && !Topologie.estGenerateur(x) && Topologie.fonction(x) != Fonction.Emission && x.kind != SymbolKind.vanne3V)
                .Where(x => x.kind == SymbolKind.aquastat).ToList();
            if (aq.Count == 0) C("PLANCHER-SECURITE-TEMPERATURE", pl, $"Plancher {pl.label} : pas de thermostat de sécurité sur le départ.");
            else if (!aq.Any(a => t.relies(a).Any(Topologie.estPompe)))
                C("PLANCHER-SECURITE-TEMPERATURE", pl, $"Plancher {pl.label} : le thermostat de sécurité ne coupe pas la pompe.");
        }
    }

    // MARK: - Vanne collée à chaque équipement

    static readonly SymbolKind[] equipements = [SymbolKind.pompe, SymbolKind.pompeDouble, SymbolKind.chaudiere, SymbolKind.chaudiereBois, SymbolKind.pac, SymbolKind.groupeFroid,
        SymbolKind.ballon, SymbolKind.ballonTampon, SymbolKind.echangeur, SymbolKind.batterieChaude, SymbolKind.batterieFroide, SymbolKind.plancher, SymbolKind.chaudiereVapeur, SymbolKind.pompeRelevage];
    static readonly SymbolKind[] isolants = [SymbolKind.vanne, SymbolKind.vannePapillon, SymbolKind.vanneNF, SymbolKind.robinetThermo, SymbolKind.teReglage, SymbolKind.groupeSecu];
    static readonly SymbolKind[] passants = [SymbolKind.clapet, SymbolKind.filtre, SymbolKind.desembouer, SymbolKind.manchette, SymbolKind.debitmetre, SymbolKind.compteurCalo,
        SymbolKind.compteurEau, SymbolKind.vanneTA, SymbolKind.vanne3V, SymbolKind.vanne2VMot, SymbolKind.purgeurVapeur, SymbolKind.detendeurPression, SymbolKind.detendeurVapeur];

    static void Isolement(Schema s, Topologie t, Action<string, SchemaItem?, string> C)
    {
        foreach (var e in s.items.Where(i => equipements.Contains(i.kind)))
        {
            var ports = Topologie.portsHydro(e.kind).Where(p => !(e.kind == SymbolKind.ballon && p == 6) && !(e.kind == SymbolKind.chaudiereBois && p >= 3)).ToList();
            foreach (var p in ports)
            {
                foreach (var (pipe, vers, port) in t.liaisons(e, p))
                {
                    if (!isole(t, e, pipe, vers, port))
                    {
                        C("ISOLEMENT-EQUIPEMENT", e, $"{nom(e)} : pas de vanne collée à un de ses raccords (maintenance).");
                        goto suivant;
                    }
                }
            }
        suivant:;
        }
    }
    static bool isole(Topologie t, SchemaItem e, SchemaPipe pipe, SchemaItem x, int port)
    {
        for (int pas = 0; pas < 8; pas++)
        {
            if (isolants.Contains(x.kind)) return true;
            if (Topologie.fonction(x) is Fonction.Mesure or Fonction.Securite or Fonction.Purge && t.degre(x) <= 1) return true;   // instrument posé directement
            SchemaPipe? suivant = null; SchemaItem? y = null; int py = 0;
            if (x.kind == SymbolKind.noeud)
            {
                if (t.vraiTe(x, pipe)) return false;
                var l = t.liaisons(x).Where(z => z.pipe.id != pipe.id && !t.brancheMorte(x, z.pipe)).ToList();
                if (l.Count != 1) return l.Count == 0;
                (suivant, y, py) = (l[0].pipe, l[0].vers, l[0].port);
            }
            else if (passants.Contains(x.kind))
            {
                // Vanne 3 voies : on suit la voie principale (A ↔ AB), pas la dérivation B
                var sorties = x.kind == SymbolKind.vanne3V ? (port == 2 ? [] : new List<int> { port == 0 ? 1 : 0 })
                    : Topologie.groupes(x.kind).Where(g => g.Contains(port)).SelectMany(g => g).Where(q => q != port).ToList();
                var l = sorties.SelectMany(q => t.liaisons(x, q)).ToList();
                if (l.Count != 1) return false;
                (suivant, y, py) = (l[0].pipe, l[0].vers, l[0].port);
            }
            else return false;
            pipe = suivant!; x = y!; port = py;
        }
        return false;
    }

    // MARK: - États des vannes : générateur arrêté, générateur isolé

    /// Pour chaque générateur, deux états fictifs : arrêté (sa pompe à l'arrêt, les clapets ne laissent passer que dans leur sens) et isolé
    /// (en plus, ses propres organes d'isolement fermés). Dans les deux, il garde un chemin vers une soupape ET un chemin vers une expansion.
    /// Une soupape ne prouve jamais que l'expansion est assurée (décision Thomas ; De Dietrich MCA p. 28 ; R1 p. 60-61).
    static void EtatsVannes(Schema s, Topologie t, Action<string, SchemaItem?, string> C)
    {
        foreach (var g in s.items.Where(i => Topologie.estGenerateur(i) && i.kind != SymbolKind.chaudiereVapeur))
        {
            var ports = Topologie.portsGenerateur(g).Where(p => t.liaisons(g, p).Count > 0).ToList();
            if (ports.Count == 0) continue;
            var propres = ports.SelectMany(p => t.liaisons(g, p).Select(l => premiereVanne(t, g, l.pipe, l.vers, l.port))).OfType<SchemaItem>().Select(x => x.id).ToHashSet();
            foreach (var (etat, fermees) in new[] { ("arrêté", new HashSet<string>()), ("isolé", propres) })
            {
                var arr = parcoursSens(t, g, ports, x => !fermees.Contains(x.id) && x.kind != SymbolKind.vanneNF && !Topologie.estGenerateur(x));
                var soupape = arr.Any(x => x.kind == SymbolKind.soupape);
                var vase = autovidangeable(g) || arr.Any(x => x.kind == SymbolKind.vase);
                if (!soupape || !vase)
                    C("SECU-ETATS-VANNES", g, $"{nom(g)} {etat}{(etat == "isolé" ? " (ses vannes fermées)" : " (pompe arrêtée, clapets fermés)")} : plus de chemin vers {(!soupape && !vase ? "une soupape ni vers une expansion" : !soupape ? "une soupape" : "une expansion")}.");
            }
        }
    }
    /// Parcours où un clapet ne laisse passer que de son entrée (raccord 0) vers sa sortie (raccord 1).
    static List<SchemaItem> parcoursSens(Topologie t, SchemaItem g, List<int> ports, Func<SchemaItem, bool> ouvert)
    {
        var vus = new HashSet<(string, int)>(); var atteints = new Dictionary<string, SchemaItem>();
        var file = new Queue<(SchemaItem it, int port)>();
        foreach (var p in ports) foreach (var (_, v, q) in t.liaisons(g, p)) file.Enqueue((v, q));
        while (file.Count > 0)
        {
            var (x, q) = file.Dequeue();
            if (!vus.Add((x.id, q))) continue;
            atteints[x.id] = x;
            if (x.id == g.id || !ouvert(x)) continue;
            IEnumerable<int> sorties = x.kind == SymbolKind.noeud ? [0]
                : x.kind == SymbolKind.clapet ? (q == 0 ? [1] : [])
                : Topologie.groupes(x.kind).Where(gr => gr.Contains(q)).SelectMany(gr => gr).Where(o => o != q);
            if (x.kind == SymbolKind.vanne || x.kind == SymbolKind.vannePapillon) { /* vanne ouverte dans les deux états, sauf les siennes */ }
            foreach (var o in sorties) foreach (var (_, v, r) in t.liaisons(x, o)) file.Enqueue((v, r));
        }
        return atteints.Values.ToList();
    }
    /// Premier organe d'isolement en suivant une conduite depuis le générateur (en passant les tés, les instruments et les organes en ligne).
    static SchemaItem? premiereVanne(Topologie t, SchemaItem g, SchemaPipe pipe, SchemaItem x, int port)
    {
        for (int pas = 0; pas < 12; pas++)
        {
            if ((x.kind == SymbolKind.vanne || x.kind == SymbolKind.vannePapillon) && !Topologie.condamnee(x)) return x;
            List<(SchemaPipe pipe, SchemaItem vers, int port)> l;
            if (x.kind == SymbolKind.noeud) l = t.liaisons(x).Where(z => z.pipe.id != pipe.id && !t.brancheMorte(x, z.pipe)).Select(z => (z.pipe, z.vers, z.port)).ToList();
            else if (passants.Contains(x.kind) || x.kind == SymbolKind.pompe || x.kind == SymbolKind.pompeDouble)
                l = (x.kind == SymbolKind.vanne3V ? (port == 2 ? new List<int>() : [port == 0 ? 1 : 0]) : Topologie.groupes(x.kind).Where(gr => gr.Contains(port)).SelectMany(gr => gr).Where(o => o != port).ToList())
                    .SelectMany(o => t.liaisons(x, o)).ToList();
            else return null;
            if (l.Count != 1) return null;
            (pipe, x, port) = (l[0].pipe, l[0].vers, l[0].port);
        }
        return null;
    }

    // MARK: - Puissances

    static void Puissances(Schema s, Action<string, SchemaItem?, string> C)
    {
        var sans = s.items.Where(i => (i.kind == SymbolKind.radiateur || i.kind == SymbolKind.plancher || i.kind == SymbolKind.batterieChaude || i.kind == SymbolKind.batterieFroide) && i.puissance <= 0).ToList();
        if (sans.Count > 0) C("PUISSANCE-A-CALCULER", sans[0], $"{sans.Count} émetteur{(sans.Count > 1 ? "s" : "")} sans puissance : débits, diamètres et HMT de leur{(sans.Count > 1 ? "s" : "")} départ{(sans.Count > 1 ? "s" : "")} à calculer.");
        foreach (var b in s.items.Where(i => i.kind == SymbolKind.ballon && i.puissance <= 0 && s.pipes.Any(p => (p.from == i.id && p.fromPort == 0) || (p.to == i.id && p.toPort == 0))))
            C("PUISSANCE-A-CALCULER", b, $"Ballon {b.label} : puissance d'échange à calculer (besoins d'ECS) ; pas de débit de charge sans elle.");
    }

    // MARK: - Domaines : ECS, bois, sous-station, vapeur

    static void Domaines(Schema s, Topologie t, Action<string, SchemaItem?, string> C)
    {
        foreach (var b in s.items.Where(i => i.kind == SymbolKind.ballon && t.liaisons(i, 3).Count > 0))
            if (!t.atteints(b, [3], x => x.kind == SymbolKind.noeud).Any(x => x.kind == SymbolKind.groupeSecu))
                C("ECS-GROUPE-SECURITE", b, $"Ballon {b.label} : l'eau froide n'entre pas par un groupe de sécurité.");

        foreach (var cb in s.items.Where(i => i.kind == SymbolKind.chaudiereBois))
        {
            var type = Assistant.norm(cb.info + " " + cb.label);
            var granules = type.Contains("granul");
            var primaire = t.atteints(cb, [0, 1], x => Topologie.fonction(x) != Fonction.Decouplage && Topologie.fonction(x) != Fonction.Emission && Topologie.fonction(x) != Fonction.Stockage);
            if (!primaire.Any(x => x.kind == SymbolKind.vanne3V))
                C(granules ? "GRANULES-PROTECTION-RETOUR" : "BOIS-PROTECTION-RETOUR", cb, granules ? $"{nom(cb)} : pas d'anti-retour froid (à prévoir si la chaudière ne l'intègre pas)." : $"{nom(cb)} : pas de vanne 3 voies anti-retour froid (retour au-dessus de 60 °C).");
            if (!t.atteints(cb, [3, 4], x => !Topologie.estGenerateur(x)).Any(x => x.kind == SymbolKind.soupapeThermique))
                C(granules ? "GRANULES-DECHARGE-THERMIQUE" : "BOIS-DECHARGE-THERMIQUE", cb, granules ? $"{nom(cb)} : décharge thermique non raccordée ; à prévoir si le fabricant la demande (l'appareil coupe vite sa combustion)." : $"{nom(cb)} : serpentin de décharge thermique non raccordé (eau froide, vanne thermique, égout).");
        }

        // Toute partie séparée par un échangeur a son vase (De Dietrich MCA p. 28) : côté secondaire fermé (sans eau froide ni puisage)
        var circs = t.circuits();
        foreach (var e in s.items.Where(i => i.kind == SymbolKind.echangeur && t.liaisons(i, 2).Count > 0))
        {
            var voisins = t.liaisons(e, 2).Concat(t.liaisons(e, 3)).Select(l => l.vers.id).ToHashSet();
            var sec = circs.Where(c => c.Contains(e.id) && c.Overlaps(voisins)).Select(c => c.Select(t.item).OfType<SchemaItem>().ToList()).FirstOrDefault();
            if (sec == null || sec.Any(x => x.kind is var k && (k == SymbolKind.eauFroide || k == SymbolKind.puisage))) continue;
            if (!sec.Any(x => x.kind == SymbolKind.vase)) C("SECU-VASE-ECHANGEUR", e, $"{nom(e)} : le circuit derrière l'échangeur n'a pas de vase d'expansion.");
        }
        foreach (var e in s.items.Where(Topologie.estSousStation))
            if (!t.atteints(e, [0, 1], x => x.kind != SymbolKind.echangeur).Any(x => x.kind == SymbolKind.vanne2VMot))
                C("SST-REGULATION-PRIMAIRE", e, $"{nom(e)} : pas de vanne 2 voies de régulation au primaire.");

        // Solaire collectif : les quatre montages à proscrire de SOCOL 2016 (p. 35, 37, 39, 41)
        foreach (var bl in s.items.Where(i => i.kind == SymbolKind.ballon))
        {
            bool solaireSur(params int[] ports) => t.atteints(bl, ports, x => !Topologie.estGenerateur(x)).Any(x => x.kind == SymbolKind.capteurSolaire);
            if (Enumerable.Range(0, 8).Where(p => p != 3).Any(p => t.liaisons(bl, p).Any(l => l.pipe.role == PipeRole.ef)))
                C("SOL-EF-ENTREE", bl, $"Ballon {bl.label} : l'eau froide n'arrive pas par son piquage bas prévu (arrivée sans précaution).");
            var solaireBas = solaireSur(4, 5); var solaireHaut = solaireSur(0, 1);
            if (solaireHaut && !solaireBas)
                C("SOL-APPOINT-AU-DESSUS", bl, $"Ballon {bl.label} : l'échangeur solaire doit être en bas, l'appoint au-dessus et loin de lui.");
            var appointDansBallon = t.liaisons(bl, 0).Count > 0 || Assistant.norm(bl.info).Contains("appoint");
            if (solaireBas && !appointDansBallon && t.liaisons(bl, 7).Count > 0)
                C("SOL-BOUCLAGE-BALLON-SOLAIRE", bl, $"Ballon {bl.label} : le retour de bouclage revient dans le stockage solaire (il doit aller vers l'appoint).");
        }
        foreach (var c in t.circuits())
        {
            var its = c.Select(t.item).OfType<SchemaItem>().ToList();
            var cs = its.FirstOrDefault(i => i.kind == SymbolKind.capteurSolaire);
            var autre = its.FirstOrDefault(i => Topologie.estGenerateur(i) && i.kind != SymbolKind.capteurSolaire);
            if (cs != null && autre != null)
                C("SOL-APPOINT-EAU-MORTE", cs, $"{nom(cs)} et {nom(autre)} sur le même circuit d'eau : l'appoint casse la stratification du stockage solaire.");
        }

        // Vapeur
        foreach (var c in s.items.Where(i => i.kind == SymbolKind.nourrice && t.liaisons(i).Any(l => l.pipe.role == PipeRole.vapeur)))
        {
            var lignes = t.atteints(c, Enumerable.Range(0, c.kind.ports.Count), x => x.kind == SymbolKind.noeud || x.kind == SymbolKind.vanne);
            var pots = lignes.Where(x => x.kind == SymbolKind.potPurge).ToList();
            var purge = pots.Any(p => t.atteints(p, [1], x => estVanne(x) || x.kind == SymbolKind.filtre).Any(x => x.kind == SymbolKind.purgeurVapeur));
            if (!purge) C("VAP-PURGE-LIGNE", c, $"{nom(c)} : pas de poste de purge (pot de purge et purgeur) sur la ligne de vapeur.");
        }
        // Secondaire d'un échangeur vapeur/eau : une pompe, et le circuit revient à l'échangeur (doctrine Thomas : toute boucle fermée)
        foreach (var e in s.items.Where(i => i.kind == SymbolKind.echangeur && t.liaisons(i, 0).Concat(t.liaisons(i, 1)).Any(l => l.pipe.role == PipeRole.vapeur)))
        {
            var sec = t.atteints(e, [2], x => !Topologie.estGenerateur(x));
            var ferme = t.liaisons(e, 2).Any() && t.liaisons(e, 3).Any() && sec.Any(x => x.id == e.id);
            if (!ferme || !sec.Any(Topologie.estPompe)) C("ECH-SECONDAIRE-BOUCLE", e, $"{nom(e)} : le circuit d'eau du secondaire {(ferme ? "n'a pas de pompe" : "ne revient pas à l'échangeur (boucle ouverte)")}.");
        }
        foreach (var e in s.items.Where(i => i.kind == SymbolKind.echangeur && t.liaisons(i, 0).Concat(t.liaisons(i, 1)).Any(l => l.pipe.role == PipeRole.vapeur)))
            if (!t.atteints(e, [1], x => estVanne(x) || x.kind == SymbolKind.filtre).Any(x => x.kind == SymbolKind.purgeurVapeur))
                C("VAP-ECHANGEUR-PURGEUR", e, $"{nom(e)} : les condensats ne sortent pas par un purgeur.");
        foreach (var pv in s.items.Where(i => i.kind == SymbolKind.purgeurVapeur))
            if (!t.atteints(pv, [1], x => x.kind != SymbolKind.chaudiereVapeur).Any(x => x.kind == SymbolKind.bache))
                C("VAP-CONDENSATS-RETOUR", pv, $"Purgeur {pv.label} : les condensats ne reviennent pas à la bâche.");
    }
}
