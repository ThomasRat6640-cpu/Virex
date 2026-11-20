// Porté depuis Sources/Virex/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace Virex.Core;

public static partial class PidCalc
{
    public sealed class TubeDN {
        public string nom;
        public double di;
        public TubeDN(string nom, double di) {
            this.nom = nom;
            this.di = di;
        }
    }
    public static class Tubes {
        public static readonly List<(string id, string nom, double rugosite)> materiaux = [("cuivre", "Cuivre", 0.0015), ("acier", "Acier noir (NF EN 10255)", 0.045), ("multicouche", "Multicouche", 0.007), ("per", "PER", 0.007), ("inox", "Inox annelé", 0.15), ("pehd", "PEHD (réseau enterré)", 0.007), ];
        public static readonly Dictionary<string, List<TubeDN>> liste = new() { ["cuivre"] = new[] { ("10 × 1", 8), ("12 × 1", 10), ("14 × 1", 12), ("16 × 1", 14), ("18 × 1", 16), ("22 × 1", 20), ("28 × 1", 26), ("35 × 1", 33), ("42 × 1,2", 39.6), ("54 × 1,5", 51), ("64 × 2", 60), ("76,1 × 2", 72.1), ("88,9 × 2", 84.9), ("108 × 2,5", 103) }.ToList().map(a0 => new TubeDN(nom: a0.Item1, di: a0.Item2)), ["acier"] = new[] { ("DN 10 (3/8\")", 12.5), ("DN 15 (1/2\")", 16.0), ("DN 20 (3/4\")", 21.6), ("DN 25 (1\")", 27.2), ("DN 32 (1\"1/4)", 35.9), ("DN 40 (1\"1/2)", 41.8), ("DN 50 (2\")", 53.0), ("DN 65", 68.8), ("DN 80", 80.8), ("DN 100", 105.3), ("DN 125", 130.0), ("DN 150", 155.4) }.ToList().map(a0 => new TubeDN(nom: a0.Item1, di: a0.Item2)), ["multicouche"] = new[] { ("16 × 2", 12), ("20 × 2", 16), ("26 × 3", 20), ("32 × 3", 26), ("40 × 3,5", 33), ("50 × 4", 42), ("63 × 4,5", 54) }.ToList().map(a0 => new TubeDN(nom: a0.Item1, di: a0.Item2)), ["per"] = new[] { ("12 × 1,1", 9.8), ("16 × 1,5", 13), ("20 × 1,9", 16.2), ("25 × 2,3", 20.4), ("32 × 2,9", 26.2) }.ToList().map(a0 => new TubeDN(nom: a0.Item1, di: a0.Item2)), ["inox"] = new[] { ("DN 12", 12), ("DN 16", 16), ("DN 20", 20), ("DN 25", 25), ("DN 32", 32), ("DN 40", 40), ("DN 50", 50) }.ToList().map(a0 => new TubeDN(nom: a0.Item1, di: a0.Item2)), ["pehd"] = new[] { ("25 × 2,3", 20.4), ("32 × 2,9", 26.2), ("40 × 3,7", 32.6), ("50 × 4,6", 40.8), ("63 × 5,8", 51.4), ("75 × 6,8", 61.4), ("90 × 8,2", 73.6), ("110 × 10", 90) }.ToList().map(a0 => new TubeDN(nom: a0.Item1, di: a0.Item2)) };
        public static TubeDN? dn(string mat, string nom) {
            return liste [mat]?.first(a0 => a0.nom == nom);
        }
        public static double rugosite(string mat) {
            return (materiaux.firstV(a0 => a0.id == mat)?.rugosite ?? 0.0015) / 1000;
        }
    }
    public sealed class FluideProps {
        public double rho;
        public double nu;
        public double cp;
        public FluideProps(double rho, double nu, double cp) {
            this.rho = rho;
            this.nu = nu;
            this.cp = cp;
        }
    }
    public static class Fluides {
        public static readonly List<(string id, string nom)> hydrauliques = [("eau", "Eau"), ("mpg30", "Eau + propylène glycol 30 %"), ("mpg40", "Eau + propylène glycol 40 %"), ("meg30", "Eau + éthylène glycol 30 %")];
        public static readonly List<(string id, string nom)> frigorigenes = [("r32", "R32"), ("r410a", "R410A"), ("r134a", "R134a"), ("r290", "R290 (propane)"), ("r744", "R744 (CO2, sous-critique)"), ("r1234ze", "R1234ze")];
        public static FluideProps eau(string id, double t) {
            var tt = min(max(t, 0), 95);
            var rhoW = 1000.2 - 0.0094 * tt - 0.0052 * tt * tt + 0.0000146 * pow(tt, 3);
            var nuW = 1.792e-6 / (1 + 0.0337 * tt + 0.000221 * tt * tt);
            switch (id) {
              case "mpg30":
                return new FluideProps(rho: rhoW + 25, nu: nuW * 2.4, cp: 3.85);
              case "mpg40":
                return new FluideProps(rho: rhoW + 35, nu: nuW * 3.3, cp: 3.70);
              case "meg30":
                return new FluideProps(rho: rhoW + 40, nu: nuW * 1.9, cp: 3.65);
              default:
                return new FluideProps(rho: rhoW, nu: nuW, cp: 4.186);
            }
        }
        public static (double dh, double rhoAsp, double rhoRef, double rhoLiq, double muV, double muL) frigo(string id) {
            switch (id) {
              case "r410a":
                return (165, 30.5, 105, 1010, 1.25e-5, 1.15e-4);
              case "r134a":
                return (148, 14.4, 50, 1145, 1.10e-5, 1.60e-4);
              case "r290":
                return (275, 10.3, 33, 470, 0.85e-5, 0.95e-4);
              case "r744":
                return (230, 97, 270, 920, 1.5e-5, 0.80e-4);
              case "r1234ze":
                return (150, 11.7, 39, 1110, 1.15e-5, 1.75e-4);
              default:
                return (245, 22.4, 74, 930, 1.25e-5, 1.15e-4);
            }
        }
    }
    public static class Zeta {
        public static readonly double coude = 0.7, tePassage = 0.5, teDerivation = 1.5, vanne = 0.3;
    }
    public sealed class PipeResult {
        public double debit = 0.0;
        public double masse = 0.0;
        public double vitesse = 0.0;
        public double reynolds = 0.0;
        public double r = 0.0;
        public double dpLin = 0.0;
        public double zeta = 0.0;
        public double dpSing = 0.0;
        public double dpEquip = 0.0;
        public double puissance = 0.0;
        public double vMin = 0.0, vMax = 0.0;
        public bool? sens = null;
        public double dpTuyau => dpLin + dpSing;
        public double dpTotal => dpLin + dpSing + dpEquip;
        public bool ok => debit <= 0 || (vitesse >= vMin && vitesse <= vMax);
        public PipeResult(double debit = 0.0, double masse = 0.0, double vitesse = 0.0, double reynolds = 0.0, double r = 0.0, double dpLin = 0.0, double zeta = 0.0, double dpSing = 0.0, double dpEquip = 0.0, double puissance = 0.0, bool? sens = null) {
            this.debit = debit;
            this.masse = masse;
            this.vitesse = vitesse;
            this.reynolds = reynolds;
            this.r = r;
            this.dpLin = dpLin;
            this.zeta = zeta;
            this.dpSing = dpSing;
            this.dpEquip = dpEquip;
            this.puissance = puissance;
            this.sens = sens;
        }
    }
    public sealed class TAResult {
        public SchemaItem item;
        public double debit;
        public double kvNecessaire;
        public string modele;
        public double kvs;
        public double ouverture;
        public double dpVanne;
        /// Position de réglage lue sur l'abaque saisi (vide si pas d'abaque).
        public string reglage = "";
        public TAResult(SchemaItem item, double debit, double kvNecessaire, string modele, double kvs, double ouverture, double dpVanne) {
            this.item = item;
            this.debit = debit;
            this.kvNecessaire = kvNecessaire;
            this.modele = modele;
            this.kvs = kvs;
            this.ouverture = ouverture;
            this.dpVanne = dpVanne;
        }
    }
    public sealed class Chemin {
        public SchemaItem terminal;
        public SchemaItem pompe;
        public double debit;
        public List<UUID> pipes;
        public List<UUID> items;
        public double longueur = 0.0;
        public int coudes = 0;
        public double dpTuyaux = 0.0;
        public double dpOrganes = 0.0;
        public double dpTotal => dpTuyaux + dpOrganes;
        public double ecart = 0.0;
        public SchemaItem? ta = null;
        public double? kvReglage = null;
        public Chemin(SchemaItem terminal, SchemaItem pompe, double debit, List<UUID> pipes, List<UUID> items, double longueur = 0.0, int coudes = 0, double dpTuyaux = 0.0, double dpOrganes = 0.0, double ecart = 0.0, SchemaItem? ta = null, double? kvReglage = null) {
            this.terminal = terminal;
            this.pompe = pompe;
            this.debit = debit;
            this.pipes = pipes;
            this.items = items;
            this.longueur = longueur;
            this.coudes = coudes;
            this.dpTuyaux = dpTuyaux;
            this.dpOrganes = dpOrganes;
            this.ecart = ecart;
            this.ta = ta;
            this.kvReglage = kvReglage;
        }
    }
    public sealed class PompeResult {
        public SchemaItem pompe;
        public double debit;
        public double hmt;
        public double dp;
        public string indice;
        /// Rénovation : HMT tirée des pressions relevées (aval − amont), en mCE. Null si pas de relevé.
        public double? hmtMesuree = null;
        public PompeResult(SchemaItem pompe, double debit, double hmt, double dp, string indice) {
            this.pompe = pompe;
            this.debit = debit;
            this.hmt = hmt;
            this.dp = dp;
            this.indice = indice;
        }
    }
    public sealed class SchemaResults {
        public Dictionary<UUID, PipeResult> pipes = new();
        public List<(SchemaItem item, double debit, double dp)> equip = [];
        public List<Chemin> chemins = [];
        public List<PompeResult> pompes = [];
        public double hmt = 0.0;
        public double dpIndice = 0.0;
        public double debitPompe = 0.0;
        public List<TAResult> ta = [];
        public List<string> alertes = [];
        public SchemaResults() { }
    }
    public static List<List<int>> groupes(SymbolKind k) {
        switch (k.rawValue) {
          case "noeud":
            return [[0]];
          case "vanne3V":
            return [[0, 1], [2]];
          case "mitigeur":
          case "groupeSecu":
            return [[0, 1, 2]];
          case "ballon":
            return [[0, 1], [4, 5], [2, 3, 6, 7]];
          case "ballonTampon":
          case "bouteilleMelange":
          case "nourrice":
          case "bache":
          case "potPurge":
          case "bouteilleBP":
            return [toList(range(0, k.ports.count()))];
          case "chaudiereBois":
            return [[0, 1], [3, 4]];
          case "echangeur":
          case "condenseur":
          case "evaporateur":
            return [[0, 1], [2, 3]];
          case "soupape":
          case "soupapeDiff":
          case "vase":
          case "purgeur":
          case "manometre":
          case "thermometre":
          case "sonde":
          case "aquastat":
          case "puisage":
          case "eauFroide":
          case "regulateur":
          case "pressostat":
          case "sondePression":
          case "flowSwitch":
          case "vanneNF":
          case "egout":
          case "detecteurGaz":
          case "extracteur":
          case "arretUrgence":
          case "equipementProcess":
          case "analyseurGaz":
          case "groupeMaintien":
          case "doubleSoupape":
          case "purgeurIncondensables":
            return [];
          default:
            return k.ports.count() >= 2 ? [[0, 1]] : [];
        }
    }
    /// Sommet du graphe : comparé par valeur (struct Hashable côté Swift).
    public sealed record Sommet(UUID item, int g);
    public sealed class Graphe {
        public Dictionary<Sommet, List<(UUID pipe, Sommet vers)>> adj = new();
        public Dictionary<string, Sommet> sommetDe = new();
        public Graphe(Schema s) {
            foreach (var it in s.items) {
                foreach (var (g, ports) in groupes(it.kind).enumerated()) {
                    foreach (var p in ports) {
                        sommetDe [$"{(it.id)}:{(p)}"] = new Sommet(item: it.id, g: g);
                    }
                }
            }
            foreach (var pp in s.pipes) {
                if (!(pp.role != PipeRole.signal)) continue;
                if (!(((sommetDe.get($"{(pp.from)}:{(pp.fromPort)}")) is {} a) && ((sommetDe.get($"{(pp.to)}:{(pp.toPort)}")) is {} b))) {
                    continue;
                }
                adj.getOrAdd(a).append((pp.id, b));
                adj.getOrAdd(b).append((pp.id, a));
            }
        }
        public Sommet? sommet(UUID it, int port) {
            return sommetDe.get($"{(it)}:{(port)}");
        }
        public List<(UUID pipe, Sommet de, Sommet vers)>? chemin(Sommet de, Sommet vers, HashSet<Sommet> interdits, HashSet<UUID>? departPipes, HashSet<UUID>? arriveePipes, Dictionary<UUID, double> longueurs) {
            var a = de;
            var b = vers;
            Dictionary<Sommet, double> dist = new() { [a] = 0 };
            Dictionary<Sommet, (UUID, Sommet)> prev = new();
            List<Sommet> file = [a];
            var vus = new HashSet<Sommet>();
            while (!file.isEmpty()) {
                file.sort((a0, a1) => (dist.getV(a0) ?? double.PositiveInfinity) < (dist.getV(a1) ?? double.PositiveInfinity));
                var u = file.removeFirst();
                if (vus.contains(u)) {
                    continue;
                }
                vus.insert(u);
                if (u == b) {
                    break;
                }
                foreach (var (pipe, v) in adj.get(u) ?? []) {
                    if ((u == a) && ((departPipes) is {} dp) && !dp.contains(pipe)) {
                        continue;
                    }
                    if ((v == b) && ((arriveePipes) is {} ap) && !ap.contains(pipe)) {
                        continue;
                    }
                    if (v != b && interdits.contains(v)) {
                        continue;
                    }
                    var nd = (dist.getV(u) ?? 0) + (longueurs.getV(pipe) ?? 1) + 0.001;
                    if (nd < (dist.getV(v) ?? double.PositiveInfinity)) {
                        dist [v] = nd;
                        prev [v] = (pipe, u);
                        file.append(v);
                    }
                }
            }
            if (!((dist.getV(b) != null) && (a != b))) {
                return null;
            }
            List<(UUID, Sommet, Sommet)> @out = [];
            var cur = b;
            while (cur != a) {
                if (!prev.TryGetValue(cur, out var pp_)) {
                    return null;
                }
                var (pipe, p) = pp_;
                @out.append((pipe, p, cur));
                cur = p;
            }
            return @out.reversed();
        }
    }
    public static class SchemaCalc {
        public static readonly List<(string, double)> gammeTA = [("DN 10", 1.47), ("DN 15", 2.52), ("DN 20", 5.70), ("DN 25", 8.70), ("DN 32", 14.2), ("DN 40", 19.2), ("DN 50", 33.0), ("DN 65", 85.0), ("DN 80", 120.0)];
        public static double lambda(double re, double eps, double d) {
            if (re < 2300) {
                return 64 / max(re, 1);
            }
            var l = 0.02;
            for (int _k = 0; _k < 40; _k++) {
                l = pow(- 2 * log10(eps / (3.7 * d) + 2.51 / (re * l.squareRoot())), - 2);
            }
            return l;
        }
        public static double debitTerminal(SchemaItem it, FluideProps fl) {
            var dT = it.deltaT > 0 ? it.deltaT : 10;
            return it.puissance * 3600 / (fl.rho / 1000 * fl.cp * dT);
        }
        /// Rénovation : HMT = pression aval − pression amont de la pompe en marche (bar → mCE du fluide).
        public static double? hmtRelevee(SchemaItem pompe, FluideProps fl) {
            return pompe.pAval > pompe.pAmont ? (pompe.pAval - pompe.pAmont) * 100000 / (fl.rho * 9.81) : null;
        }
        /// Abaque du fabricant saisi en texte : « position=Kv ; position=Kv… ». Renvoie les points triés par Kv.
        public static List<(double pos, double kv)> abaque(string texte) {
            List<(double pos, double kv)> pts = [];
            foreach (var morceau in texte.Split(';', '\n', '|')) {
                var p = morceau.Split('=', ':');
                if (p.Length == 2 && double.TryParse(p[0].Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var pos)
                    && double.TryParse(p[1].Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var kv) && kv > 0) {
                    pts.Add((pos, kv));
                }
            }
            return pts.OrderBy(a0 => a0.kv).ToList();
        }
        /// Position de réglage pour un Kv voulu, par interpolation entre deux points de l'abaque.
        public static string position(List<(double pos, double kv)> ab, double kv) {
            if (ab.Count == 0) {
                return "";
            }
            if (kv <= ab[0].kv) {
                return (kv < ab[0].kv * 0.95 ? "< " : "") + Fmt.n(ab[0].pos, 1);
            }
            if (kv >= ab[^1].kv) {
                return kv > ab[^1].kv * 1.05 ? $"vanne trop petite (Kv maxi {Fmt.n(ab[^1].kv, 2)})" : Fmt.n(ab[^1].pos, 1);
            }
            for (int k = 0; k < ab.Count - 1; k++) {
                if (kv <= ab[k + 1].kv) {
                    return Fmt.n(ab[k].pos + (ab[k + 1].pos - ab[k].pos) * (kv - ab[k].kv) / (ab[k + 1].kv - ab[k].kv), 1);
                }
            }
            return "";
        }
        public static double dpOrgane(SchemaItem it, double q) {
            if (((it.kvs) is {} kvs) && (kvs > 0)) {
                return pow(q / 1000 / kvs, 2) * 100;
            }
            return it.dp;
        }
        public static PipeResult tuyau(SchemaPipe pp, double debit, Schema s, FluideProps fl) {
            var r = new PipeResult();
            if (!((Tubes.dn(pp.materiau, pp.dn)) is {} dn)) {
                return r;
            }
            var d = dn.di / 1000;
            var A = Math.PI * d * d / 4;
            var eps = Tubes.rugosite(pp.materiau);
            var rho = fl.rho;
            var nu = fl.nu;
            if (s.kind == SchemaKind.hydraulique) {
                r.debit = debit;
                r.puissance = debit / 3600 * fl.rho / 1000 * fl.cp * max(pp.deltaT, 0);
                r.vMin = 0.1;
                r.vMax = pp.role == PipeRole.ecs || pp.role == PipeRole.ef ? 2.0 : (dn.di < 21 ? 0.8 : (dn.di < 40 ? 1.0 : 1.5));
            } else {
                // Fluide non dit ou sans propriétés connues : aucun débit, aucun diamètre (jamais de R32 par défaut)
                if (!Fluides.frigorigenes.Any(f => f.id == s.fluide) || pp.puissance <= 0) return r;
                var fr = Fluides.frigo(s.fluide);
                var m = pp.puissance / fr.dh;
                r.masse = m * 3600;
                r.puissance = pp.puissance;
                switch (pp.role.name) {
                  case "aspiration":
                    rho = fr.rhoAsp;
                    nu = fr.muV / rho;
                    r.vMin = 6;
                    r.vMax = 15;
                    break;
                  case "refoulement":
                    rho = fr.rhoRef;
                    nu = fr.muV / rho;
                    r.vMin = 8;
                    r.vMax = 18;
                    break;
                  default:
                    rho = fr.rhoLiq;
                    nu = fr.muL / rho;
                    r.vMin = 0.4;
                    r.vMax = 1.5;
                    break;
                }
                r.debit = m / rho * 3.6e6;
            }
            r.vitesse = r.debit / 3.6e6 / A;
            r.reynolds = r.vitesse * d / max(nu, 1e-9);
            var lam = lambda(re: r.reynolds, eps: eps, d: d);
            r.r = lam / d * rho * r.vitesse * r.vitesse / 2;
            r.dpLin = r.r * pp.longueur / 1000;
            r.zeta = Double(pp.coudes) * Zeta.coude + Double(pp.tesPassage) * Zeta.tePassage + Double(pp.tesDerivation) * Zeta.teDerivation + Double(pp.vannes) * Zeta.vanne + pp.zetaAutre;
            r.dpSing = r.zeta * rho * r.vitesse * r.vitesse / 2.0 / 1000;
            return r;
        }
        public static SchemaResults compute(Schema s) {
            var res = new SchemaResults();
            var fl = Fluides.eau(s.fluide, t: s.temperature);
            var itemsById = s.items.ToDictionary(a0 => a0.id, a0 => a0);
            var pipesById = s.pipes.ToDictionary(a0 => a0.id, a0 => a0);
            Dictionary<UUID, double> debit = new();
            Dictionary<UUID, double> debitItem = new();
            Dictionary<UUID, bool> sens = new();
            if (s.kind == SchemaKind.hydraulique) {
                var g = new Graphe(s);
                var longueurs = s.pipes.ToDictionary(a0 => a0.id, a0 => a0.longueur);
                var pompes = s.items.filter(a0 => a0.estPompe);
                var terminaux = s.items.filter((a0 => a0.estTerminal));
                var bloques = new HashSet<Sommet>();
                foreach (var it in s.items) {
                    if (!(it.estPompe || it.estTerminal)) continue;
                    foreach (var gi in groupes(it.kind).indices()) {
                        bloques.insert(new Sommet(item: it.id, g: gi));
                    }
                }
                (List<(UUID, bool)> pipes, List<UUID> items, double L)? cycle(SchemaItem p, SchemaItem t, List<int> tGroupe) {
                    if (!(((g.sommet(p.id, 1)) is {} pOut) && ((g.sommet(p.id, 0)) is {} pIn) && (tGroupe.count() >= 2) && ((g.sommet(t.id, tGroupe [0])) is {} tS))) {
                        return null;
                    }
                    var outPipes = new HashSet<string>(s.pipes.filter(a0 => (a0.from == p.id && a0.fromPort == 1) || (a0.to == p.id && a0.toPort == 1)).map((a0 => a0.id)));
                    var inPipes = new HashSet<string>(s.pipes.filter(a0 => (a0.from == p.id && a0.fromPort == 0) || (a0.to == p.id && a0.toPort == 0)).map((a0 => a0.id)));
                    (List<(UUID, bool)> pipes, List<UUID> items, double L)? meilleur = default;
                    foreach (var (a, b) in new[] { (tGroupe [0], tGroupe [1]), (tGroupe [1], tGroupe [0]) }.ToList()) {
                        var pa = new HashSet<string>(s.pipes.filter(a0 => (a0.from == t.id && a0.fromPort == a) || (a0.to == t.id && a0.toPort == a)).map((a0 => a0.id)));
                        var pb = new HashSet<string>(s.pipes.filter(a0 => (a0.from == t.id && a0.fromPort == b) || (a0.to == t.id && a0.toPort == b)).map((a0 => a0.id)));
                        if (!(!pa.isEmpty() && !pb.isEmpty())) {
                            continue;
                        }
                        var interdits = bloques.subtracting([pOut, pIn, tS]);
                        if (!((g.chemin(de: pOut, vers: tS, interdits: interdits, departPipes: outPipes, arriveePipes: pa, longueurs: longueurs)) is {} c1)) {
                            continue;
                        }
                        foreach (var e in c1) {
                            interdits.insert(e.de);
                            interdits.insert(e.vers);
                        }
                        interdits.remove(tS);
                        interdits.remove(pIn);
                        if (!((g.chemin(de: tS, vers: pIn, interdits: interdits.subtracting([pOut]).union([pOut]), departPipes: pb, arriveePipes: inPipes, longueurs: longueurs)) is {} c2)) {
                            continue;
                        }
                        var tout = c1.Concat(c2).ToList();
                        var L = tout.reduce(0.0, (a0, a1) => a0 + (longueurs.getV(a1.pipe) ?? 0));
                        if (meilleur == null || L < meilleur.Value.L) {
                            var pipes = tout.map(e => { var pp = pipesById.get(e.pipe); var deFrom = (pp == null ? null : g.sommet(pp.from, pp.fromPort)) == e.de; return (e.pipe, deFrom); });
                            List<UUID> its = [];
                            foreach (var e in tout) {
                                foreach (var v in new[] { e.de, e.vers }.ToList()) {
                                    if (!(!its.contains(v.item))) continue;
                                    its.append(v.item);
                                }
                            }
                            meilleur = (pipes, its, L);
                        }
                    }
                    return meilleur;
                }
                List<(SchemaItem t, SchemaItem p, double q, List<(UUID, bool)> pipes, List<UUID> items)> cycles = [];
                void affecter(SchemaItem t, double q) {
                    var grp = groupes(t.kind).first(a0 => a0.count() >= 2 && a0.allSatisfy(p => s.pipes.contains(a0 => (a0.from == t.id && a0.fromPort == p) || (a0.to == t.id && a0.toPort == p)))) ?? groupes(t.kind).first(a0 => a0.count() >= 2) ?? [];
                    (SchemaItem, (List<(UUID, bool)> pipes, List<UUID> items, double L))? best = default;
                    foreach (var p_ in pompes) {
                        if (((cycle(p_, t, tGroupe: toList(grp.prefix(2)))) is {} c_) && (best == null || c_.L < best.Value.Item2.L)) {
                            best = (p_, c_);
                        }
                    }
                    if (best is var (p, c) && p != null) {
                        cycles.append((t, p, q, c.pipes, c.items));
                    } else {
                        res.alertes.append($"{(t.label)} : aucune boucle fermée vers une pompe (vérifier les raccordements).");
                    }
                }
                foreach (var t in terminaux) {
                    affecter(t, q: debitTerminal(t, fl));
                }
                // Pompes des circuits secondaires : elles ne peuvent pas être aussi une pompe primaire.
                // (Une même pompe primaire peut charger plusieurs ballons : un ballon par départ sur des collecteurs.)
                var pompesSecondaires = new HashSet<string>(cycles.map(a0 => a0.p.id));
                foreach (var d in s.items) {
                    if (!(new[] { SymbolKind.bouteilleMelange, SymbolKind.ballonTampon }.ToList().contains(d.kind))) continue;
                    var qSec = cycles.filter(a0 => a0.items.contains(d.id)).reduce(0.0, (a0, a1) => a0 + a1.q);
                    if (!(qSec > 0)) {
                        continue;
                    }
                    var dd = d.copy();
                    dd.puissance = 1;
                    var grp = groupes(d.kind) [0];
                    // Générateurs en cascade : chaque pompe de charge qui boucle sur le découplage porte sa part du débit primaire.
                    List<(SchemaItem, (List<(UUID, bool)> pipes, List<UUID> items, double L))> primaires = [];
                    foreach (var p_ in pompes) {
                        if (pompesSecondaires.Contains(p_.id)) continue;
                        if ((cycle(p_, dd, tGroupe: [grp [0], grp [1]])) is {} c_) {
                            primaires.Add((p_, c_));
                        }
                    }
                    if (primaires.Count > 0) {
                        // Le chemin le plus court d'abord (c'est lui qui était seul retenu avant la cascade)
                        primaires = primaires.OrderBy(a0 => a0.Item2.L).ToList();
                        // Part de chaque pompe de charge : au prorata de la puissance de son générateur quand toutes sont connues,
                        // à parts égales sinon (générateurs supposés identiques).
                        double puiss((List<(UUID, bool)> pipes, List<UUID> items, double L) c) => c.items.Select(id => itemsById.get(id)).Where(it => it != null && (it.kind == SymbolKind.chaudiere || it.kind == SymbolKind.chaudiereBois || it.kind == SymbolKind.pac || it.kind == SymbolKind.groupeFroid)).Sum(it => it!.puissance);
                        var parts = primaires.Select(a0 => puiss(a0.Item2)).ToList();
                        var total = parts.Sum();
                        var prorata = parts.All(x => x > 0);
                        for (int k = 0; k < primaires.Count; k++) {
                            var (p, c) = primaires [k];
                            cycles.append((d, p, qSec * 1.15 * (prorata ? parts [k] / total : 1.0 / primaires.Count), c.pipes, c.items));
                        }
                        terminaux.append(d);
                    }
                }
                bool prioritaire(List<UUID> items) {
                    return items.contains(id => (itemsById.get(id) is {} a0 && a0.kind == SymbolKind.vanne2VMot && Assistant.norm(a0.label).contains("priorit")));
                }
                Dictionary<UUID, double> dA = new();
                Dictionary<UUID, double> dP = new();
                Dictionary<UUID, double> iA = new();
                Dictionary<UUID, double> iP = new();
                foreach (var c in cycles) {
                    var p = prioritaire(c.items);
                    foreach (var (pid, dir) in c.pipes) {
                        if (p) {
                            dP[pid] = dP.GetValueOrDefault(pid, 0) + c.q;
                        } else {
                            dA[pid] = dA.GetValueOrDefault(pid, 0) + c.q;
                        }
                        sens [pid] = dir;
                    }
                    foreach (var iid in c.items) {
                        if (p) {
                            iP[iid] = iP.GetValueOrDefault(iid, 0) + c.q;
                        } else {
                            iA[iid] = iA.GetValueOrDefault(iid, 0) + c.q;
                        }
                    }
                }
                foreach (var k in new HashSet<string>(dA.Keys).union(dP.Keys)) {
                    debit [k] = max(dA.getV(k) ?? 0, dP.getV(k) ?? 0);
                }
                foreach (var k in new HashSet<string>(iA.Keys).union(iP.Keys)) {
                    debitItem [k] = max(iA.getV(k) ?? 0, iP.getV(k) ?? 0);
                }
                foreach (var pp in s.pipes) {
                    if (!(pp.role != PipeRole.signal)) continue;
                    var q = debit.getV(pp.id) ?? (pp.debitManuel > 0 ? pp.debitManuel : (pp.puissance > 0 && pp.deltaT > 0 ? pp.puissance * 3600 / (fl.rho / 1000 * fl.cp * pp.deltaT) : 0));
                    var r = tuyau(pp, debit: q, s, fl: fl);
                    r.sens = sens.getV(pp.id);
                    res.pipes [pp.id] = r;
                }
                foreach (var c in cycles) {
                    if (!(c.p.estPompe)) {
                        continue;
                    }
                    var ch = new Chemin(terminal: c.t, pompe: c.p, debit: c.q, pipes: c.pipes.map((a0 => a0.Item1)), items: c.items);
                    foreach (var (pid, _) in c.pipes) {
                        ch.longueur += pipesById.get(pid)?.longueur ?? 0;
                        ch.coudes += pipesById.get(pid)?.coudes ?? 0;
                        ch.dpTuyaux += res.pipes.get(pid)?.dpTuyau ?? 0;
                    }
                    foreach (var iid in c.items) {
                        if (!(((itemsById.get(iid)) is {} it) && (!it.estPompe))) {
                            continue;
                        }
                        var q = it.id == c.t.id ? c.q : (debitItem.getV(iid) ?? c.q);
                        // Organe d'équilibrage : le té de réglage à la sortie d'un radiateur, sinon la vanne d'équilibrage
                        if ((it.kind == SymbolKind.vanneTA && ch.ta?.kind != SymbolKind.teReglage) || (it.kind == SymbolKind.teReglage && c.t.kind == SymbolKind.radiateur)) {
                            ch.ta = it;
                            ch.dpOrganes += dpOrgane(it, q: q);
                        } else {
                            ch.dpOrganes += dpOrgane(it, q: q);
                        }
                    }
                    res.chemins.append(ch);
                }
                Func<Chemin, bool> estPrio = c => c.items.contains(id => (itemsById.get(id) is {} a0 && a0.kind == SymbolKind.vanne2VMot && Assistant.norm(a0.label).contains("priorit")));
                foreach (var p in pompes) {
                    foreach (var cas in new[] { false, true }.ToList()) {
                        var cs = res.chemins.filter(a0 => a0.pompe.id == p.id && estPrio(a0) == cas);
                        if (!((cs.maxBy((a0, a1) => a0.dpTotal < a1.dpTotal)) is {} ind)) {
                            continue;
                        }
                        var q = cs.reduce(0.0, (a0, a1) => a0 + a1.debit);
                        var pv = p.copy();
                        if (cas) {
                            pv.label += " (ECS prioritaire)";
                        } else if (res.chemins.contains(a0 => a0.pompe.id == p.id && estPrio(a0))) {
                            pv.label += " (chauffage)";
                        }
                        res.pompes.append(new PompeResult(pompe: pv, debit: q, hmt: ind.dpTotal * 1000 / (fl.rho * 9.81), dp: ind.dpTotal, indice: ind.terminal.label) { hmtMesuree = hmtRelevee(p, fl) });
                        foreach (var k in res.chemins.indices()) {
                            if (!(res.chemins [k].pompe.id == p.id && estPrio(res.chemins [k]) == cas)) continue;
                            res.chemins [k].ecart = ind.dpTotal - res.chemins [k].dpTotal;
                            if ((res.chemins [k].ta) is {} ta) {
                                var q_ = res.chemins [k].debit;
                                var dpOuvert = dpOrgane(ta, q: q_);
                                // Vanne d'équilibrage : 3 kPa au moins pour pouvoir mesurer le débit ; té de réglage : pas de minimum
                                var dpVoulu = ta.kind == SymbolKind.teReglage ? max(dpOuvert, dpOuvert + res.chemins [k].ecart) : max(3, dpOuvert + res.chemins [k].ecart);
                                var kv = q_ / 1000 / (dpVoulu / 100).squareRoot();
                                res.chemins [k].kvReglage = kv;
                            }
                        }
                    }
                }
                // Rénovation sans calcul : une pompe dont on a relevé les pressions donne sa HMT même si le réseau n'est pas décrit
                foreach (var p in s.items.filter(a0 => a0.estPompe && !res.pompes.contains(x => x.pompe.id == a0.id))) {
                    if ((hmtRelevee(p, fl)) is {} hm) {
                        res.pompes.append(new PompeResult(pompe: p, debit: 0, hmt: 0, dp: 0, indice: "—") { hmtMesuree = hm });
                    }
                }
                if ((res.pompes.maxBy((a0, a1) => a0.hmt < a1.hmt)) is {} top) {
                    res.hmt = top.hmt;
                    res.dpIndice = top.dp;
                    res.debitPompe = top.debit;
                }
                var vusTA = new HashSet<UUID>();
                foreach (var ch in res.chemins) {
                    if (!(((ch.ta) is {} ta) && !vusTA.contains(ta.id) && ((ch.kvReglage) is {} kv))) {
                        continue;
                    }
                    vusTA.insert(ta.id);
                    var modele = gammeTA.firstV(a0 => a0.Item2 >= kv * 1.1) ?? gammeTA[^1];
                    var ab = abaque(ta.reglages);
                    if (ta.kind == SymbolKind.teReglage) {
                        modele = ("Té de réglage", ta.kvs ?? 1.6);
                    }
                    if (!ab.isEmpty()) {
                        modele = ("Abaque saisi", ab.Max(a0 => a0.kv));
                    }
                    res.ta.append(new TAResult(item: ta, debit: ch.debit, kvNecessaire: kv, modele: modele.Item1, kvs: modele.Item2, ouverture: min(100, kv / modele.Item2 * 100), dpVanne: pow(ch.debit / 1000 / kv, 2) * 100) { reglage = position(ab, kv) });
                }
                foreach (var it in s.items) {
                    if (!(it.kind != SymbolKind.noeud && !it.estPompe)) continue;
                    if (!(((debitItem.getV(it.id)) is {} q) && (q > 0))) {
                        continue;
                    }
                    var dp = dpOrgane(it, q: q);
                    if (dp > 0) {
                        res.equip.append((it, q, dp));
                    }
                }
            } else {
                foreach (var pp in s.pipes) {
                    if (!(pp.role != PipeRole.signal)) continue;
                    res.pipes [pp.id] = tuyau(pp, debit: 0, s, fl: fl);
                }
                res.dpIndice = s.pipes.filter(a0 => a0.indice).reduce(0.0, (a0, a1) => a0 + (res.pipes.get(a1.id)?.dpTuyau ?? 0));
            }
            foreach (var pp in s.pipes) {
                if (!(pp.role != PipeRole.signal)) continue;
                if (((res.pipes.get(pp.id)) is {} r) && (r.debit > 0) && !r.ok) {
                    res.alertes.append($"{(pp.label)} : vitesse {(Fmt.n(r.vitesse, 2))} m/s hors de la plage {(Fmt.n(r.vMin, 1))} à {(Fmt.n(r.vMax, 1))} m/s ({(r.vitesse > r.vMax ? "tube trop petit : bruit, érosion" : "tube trop gros")})");
                }
            }
            return res;
        }
        public static string deA(SchemaPipe pp, Schema s, PipeResult? r) {
            string nom(UUID id) {
                if (!((s.item(id)) is {} it)) {
                    return "?";
                }
                return it.kind == SymbolKind.noeud ? "piquage" : (it.label.isEmpty() ? it.kind.nom.lowercased() : it.label);
            }
            var a = nom(pp.from);
            var b = nom(pp.to);
            return r?.sens == false ? $"{(b)} → {(a)}" : $"{(a)} → {(b)}";
        }
        /// Puissances utiles du schéma hydraulique (kW) : chauffage ou froid des émetteurs, eau chaude sanitaire.
        /// La puissance à installer en découle : c'est un résultat, jamais une valeur posée au départ.
        public static (double emetteurs, double ecs) puissances(Schema s) {
            var term = s.items.filter(a0 => a0.estTerminal && a0.kind != SymbolKind.evaporateur && a0.kind != SymbolKind.condenseur && a0.kind != SymbolKind.echangeur);
            return (term.filter(a0 => a0.kind != SymbolKind.ballon).reduce(0.0, (a0, a1) => a0 + a1.puissance), term.filter(a0 => a0.kind == SymbolKind.ballon).reduce(0.0, (a0, a1) => a0 + a1.puissance));
        }
        public static ResultTable? bilanPuissance(Schema s) {
            if (s.kind != SchemaKind.hydraulique) {
                return null;
            }
            var fl = Fluides.eau(s.fluide, t: s.temperature);
            var term = s.items.filter(a0 => a0.estTerminal && a0.kind != SymbolKind.evaporateur && a0.kind != SymbolKind.condenseur && a0.kind != SymbolKind.echangeur);
            if (term.isEmpty()) {
                return null;
            }
            var (pe, pecs) = puissances(s);
            var rows = term.map(a0 => new[] { a0.label, a0.kind.nom.Split(" (")[0].Split(",")[0], Fmt.n(a0.puissance, 2), Fmt.n(a0.deltaT > 0 ? a0.deltaT : 10, 0), Fmt.n(debitTerminal(a0, fl) / 1000, 3) }.ToList());
            rows.append(["Total émetteurs", "", Fmt.n(pe, 2), "", ""]);
            if (pecs > 0) {
                rows.append(["Eau chaude sanitaire", "", Fmt.n(pecs, 2), "", ""]);
                rows.append(["Puissance à installer", "priorité ECS : la plus grande des deux", Fmt.n(max(pe, pecs), 2), "", ""]);
                rows.append(["Puissance à installer", "sans priorité ECS : la somme", Fmt.n(pe + pecs, 2), "", ""]);
            } else {
                rows.append(["Puissance à installer", "", Fmt.n(pe, 2), "", ""]);
            }
            return new ResultTable(title: "Bilan de puissance (d'après les déperditions ou les besoins saisis sur chaque émetteur)", headers: ["Repère", "Émetteur", "Puissance (kW)", "ΔT (K)", "Débit (m³/h)"], rows: rows, highlightRow: rows.count() - 1);
        }
        /// Tableaux de calcul. `note` : version imprimée, où le grand tableau des tronçons est coupé en deux (relevé, puis pertes de charge).
        public static List<ResultTable> tables(Schema s, SchemaResults r, bool note = false) {
            var hydro = s.kind == SchemaKind.hydraulique;
            List<List<string>> rows = [];
            foreach (var pp in s.pipes) {
                if (!(pp.role != PipeRole.signal)) continue;
                if (!((r.pipes.get(pp.id)) is {} x)) {
                    continue;
                }
                rows.append([pp.label, new[] { PipeRole.retour, PipeRole.egRetour, PipeRole.aspiration }.ToList().contains(pp.role) ? "Retour" : (new[] { PipeRole.aller, PipeRole.egAller, PipeRole.refoulement }.ToList().contains(pp.role) ? "Aller" : pp.role.rawValue), deA(pp, s, x), Tubes.materiaux.Where(m => m.id == pp.materiau).Select(m => m.nom.Split(" (")[0]).FirstOrDefault() ?? pp.materiau, pp.dn, Fmt.n(pp.longueur, 1), $"{(pp.coudes)}", $"{(pp.tesPassage)}", $"{(pp.tesDerivation)}", $"{(pp.vannes)}", Fmt.n(pp.zetaAutre, 1), hydro ? Fmt.n(x.debit / 1000, 2) : Fmt.n(x.masse, 0), Fmt.n(x.vitesse, 2) + (x.ok ? "" : " ⚠"), Fmt.n(x.r, 0), Fmt.n(x.dpLin, 2), Fmt.n(x.zeta, 1), Fmt.n(x.dpSing, 2), Fmt.n(x.dpTuyau, 2)]);
            }
            var bilan = bilanPuissance(s);
            var t = new[] { new ResultTable(title: "Tronçons", headers: ["Repère", "Circuit", "De → à", "Tube", "DN", "L (m)", "Coudes", "Tés passage", "Tés dériv.", "Vannes", "Autres ζ", hydro ? "Débit (m³/h)" : "Débit (kg/h)", "v (m/s)", "R (Pa/m)", "ΔP lin. (kPa)", "Σζ", "ΔP sing. (kPa)", "ΔP (kPa)"], rows: rows) }.ToList();
            if (note) {
                var parcourus = rows.filter(a0 => a0[11] != "0");
                string court(string x) => x.Length > 34 ? x[..33] + "…" : x;
                t = [new ResultTable(title: "Relevé des tronçons parcourus", headers: ["Repère", "Circuit", "De → à", "Tube", "DN", "L (m)", "Coudes", "Tés pass.", "Tés dér.", "Vannes", "ζ autres"], rows: parcourus.map(a0 => a0.Take(11).Select((x, k) => k == 2 ? court(x) : x).ToList())),
                     new ResultTable(title: "Pertes de charge des tronçons", headers: ["Repère", "De → à", hydro ? "Débit (m³/h)" : "Débit (kg/h)", "v (m/s)", "R (Pa/m)", "ΔP lin. (kPa)", "Σζ", "ΔP sing. (kPa)", "ΔP (kPa)"], rows: parcourus.map(a0 => new[] { a0[0], court(a0[2]) }.Concat(a0.Skip(11)).ToList()))];
            }
            if (bilan != null) {
                t.insert(bilan, at: 0);
            }
            if (!r.chemins.isEmpty()) {
                var indices = new HashSet<string>(r.pompes.map((a0 => a0.indice)));
                t.append(new ResultTable(title: "Chemins par terminal (le plus défavorable fixe la HMT)", headers: ["Terminal", "Pompe", "Débit (m³/h)", note ? "Tronçons" : "Tronçons parcourus", "L (m)", "Coudes", "ΔP tuyaux", "ΔP organes", "ΔP total (kPa)", "À dissiper (kPa)", "Kv de réglage"], rows: r.chemins.map(c => { var tr = note ? $"{c.pipes.count()}" : c.pipes.compactMap(id => s.pipes.first(a0 => a0.id == id)?.label).joined("+"); return new[] { c.terminal.label + (indices.contains(c.terminal.label) ? " ★" : ""), c.pompe.label, Fmt.n(c.debit / 1000, 2), tr, Fmt.n(c.longueur, 1), $"{(c.coudes)}", Fmt.n(c.dpTuyaux, 2), Fmt.n(c.dpOrganes, 2), Fmt.n(c.dpTotal, 2), Fmt.n(c.ecart, 2), c.kvReglage.map(a0 => Fmt.n(a0, 2)) ?? "—" }.ToList(); })));
            }
            if (!r.pompes.isEmpty()) {
                t.append(new ResultTable(title: "Pompes", headers: ["Repère", "Débit (m³/h)", "HMT calculée (mCE)", "ΔP (kPa)", "Chemin indice", "HMT relevée (mCE)", "Écart"], rows: r.pompes.map(a0 => new[] { a0.pompe.label, a0.debit > 0 ? Fmt.n(a0.debit / 1000, 2) : "—", a0.hmt > 0 ? Fmt.n(a0.hmt, 2) : "—", a0.dp > 0 ? Fmt.n(a0.dp, 1) : "—", a0.indice, a0.hmtMesuree is double hm ? Fmt.n(hm, 2) : "—", a0.hmtMesuree is double hm2 && a0.hmt > 0 ? Fmt.pct((hm2 - a0.hmt) / a0.hmt * 100, 0) : "—" }.ToList())));
            }
            if (!r.equip.isEmpty()) {
                t.append(new ResultTable(title: "Organes et équipements", headers: ["Repère", "Organe", "Débit (m³/h)", "ΔP (kPa)", "Base"], rows: r.equip.map(e => new[] { e.item.label, e.item.kind.nom, Fmt.n(e.debit / 1000, 2), Fmt.n(e.dp, 2), e.item.kvs != null ? $"Kvs {(Fmt.n(e.item.kvs ?? 0, 2))}" : "ΔP saisie" }.ToList())));
            }
            foreach (var te in new[] { false, true }) {
                var lignes = r.ta.filter(a0 => (a0.item.kind == SymbolKind.teReglage) == te);
                if (lignes.isEmpty()) {
                    continue;
                }
                t.append(new ResultTable(title: te ? "Tés de réglage des radiateurs" : "Vannes d'équilibrage", headers: ["Repère", "Débit (m³/h)", "ΔP à créer (kPa)", "Kv de réglage", te ? "Organe" : "Taille proposée", "Kvs", "Ouverture ≈", "Réglage (abaque)"], rows: lignes.map(a0 => new[] { a0.item.label, Fmt.n(a0.debit / 1000, 3), Fmt.n(a0.dpVanne, 2), Fmt.n(a0.kvNecessaire, 2), a0.modele, Fmt.n(a0.kvs, 2), Fmt.pct(a0.ouverture, 0), a0.reglage.isEmpty() ? "abaque à saisir" : a0.reglage }.ToList())));
            }
            return t;
        }
    }
    public sealed class SchemaNote : Calculator {
        public Schema schema;
        public SchemaNote(Schema schema) { this.schema = schema; }
        public override string id => "schema." + schema.id;
        public override string title => schema.name;
        public override Category category => schema.kind == SchemaKind.hydraulique ? Cat.chauffage : Cat.froid;
        public override string summary => $"Schéma {(schema.kind.rawValue().lowercased())} et calcul des tronçons.";
        public override List<string> references => ["Symboles : NF E 04-051 et ISO 14617 (schémas de tuyauteries)", "Pertes de charge linéaires : Darcy-Weisbach, Colebrook-White", "Pertes singulières : coefficients ζ usuels (coude 0,7 ; té passage 0,5 ; té dérivation 1,5 ; vanne 0,3)", "Méthode : puissance à installer = somme des puissances saisies sur les émetteurs (déperditions, besoins) ; débits d'après puissance et écart de température, cumulés sur chaque tronçon ; HMT = chemin le plus défavorable ; équilibrage par écart au chemin indice (té de réglage sur un radiateur, vanne d'équilibrage ailleurs)"];
        public override List<string> limits => ["Coefficients ζ moyens : pour un calcul fin des tés soudés et des coudes à grand rayon, reprendre Idelchik ou Crane TP-41", "Organes : perte saisie, ou calculée par le Kvs au débit qui les traverse ; batteries et équipements à recouper avec les données constructeur", "Froid : propriétés des fluides approchées (évaporation 0 °C, condensation 40 °C)"];
        public override List<Field> fields => [];
        /// Données d'entrée du schéma, imprimées en tête de la note (libellé, valeur).
        public List<List<string>> hypotheses() {
            var hydro = schema.kind == SchemaKind.hydraulique;
            var tuyaux = schema.pipes.filter(a0 => a0.role != PipeRole.signal);
            List<List<string>> h = [
                ["Type de schéma", schema.kind.rawValue()],
                ["Fluide", (hydro ? Fluides.hydrauliques : Fluides.frigorigenes).firstV(a0 => a0.id == schema.fluide)?.nom ?? schema.fluide],
            ];
            if (hydro) {
                var term = schema.items.filter(a0 => a0.estTerminal);
                h.append(["Température moyenne du fluide", $"{Fmt.n(schema.temperature, 0)} °C"]);
                h.append(["Émetteurs avec une puissance saisie", $"{term.count()}"]);
                h.append(["Origine des puissances", "déperditions ou besoins saisis sur chaque émetteur"]);
            }
            h.append(["Tronçons décrits", $"{tuyaux.count()}"]);
            h.append(["Longueur totale de tube", $"{Fmt.n(tuyaux.reduce(0.0, (a0, a1) => a0 + a1.longueur), 1)} m"]);
            h.append(["Tubes", string.Join(", ", tuyaux.map(a0 => a0.materiau).Distinct().Select(m => Tubes.materiaux.Where(x => x.id == m).Select(x => x.nom.Split(" (")[0]).FirstOrDefault() ?? m))]);
            if (hydro) {
                h.append(["Pompes", $"{schema.items.filter(a0 => a0.estPompe).count()}"]);
                var relevees = schema.items.filter(a0 => a0.estPompe && a0.pAval > a0.pAmont);
                h.append(["HMT", relevees.isEmpty() ? "calculée par les pertes de charge du chemin le plus défavorable" : $"calculée, et relevée sur {relevees.count()} pompe{(relevees.count() > 1 ? "s" : "")} (pression après − pression avant)"]);
                h.append(["Abaques de réglage saisis", $"{schema.items.filter(a0 => !a0.reglages.isEmpty()).count()}"]);
            }
            return h;
        }
        public override CalcResult compute(Inputs i) {
            var r = SchemaCalc.compute(schema);
            var c = new CalcResult();
            if (schema.kind == SchemaKind.hydraulique) {
                var (pe, pecs) = SchemaCalc.puissances(schema);
                c.keyResults = [new KeyResult(label: "Puissance à installer", value: Fmt.n(max(pe, pecs), 1), unit: "kW", highlight: true), new KeyResult(label: "HMT de la pompe la plus sollicitée", value: Fmt.n(r.hmt, 2), unit: "mCE", highlight: true), new KeyResult(label: "Débit de cette pompe", value: Fmt.n(r.debitPompe / 1000, 2), unit: "m³/h"), new KeyResult(label: "Perte du chemin indice", value: Fmt.n(r.dpIndice, 1), unit: "kPa"), new KeyResult(label: "Fluide", value: Fluides.hydrauliques.firstV(a0 => a0.id == schema.fluide)?.nom ?? schema.fluide, unit: $"à {(Fmt.n(schema.temperature, 0))} °C")];
            } else {
                c.keyResults = [new KeyResult(label: "Pertes de charge des lignes", value: Fmt.n(r.dpIndice, 1), unit: "kPa", highlight: true), new KeyResult(label: "Fluide frigorigène", value: Fluides.frigorigenes.firstV(a0 => a0.id == schema.fluide)?.nom ?? schema.fluide)];
            }
            c.checks = schema.pipes.filter(a0 => a0.role != PipeRole.signal).compactMap(pp => { if (!(((r.pipes.get(pp.id)) is {} x) && (x.debit > 0))) { return null; } return new Check(label: $"Vitesse {(pp.label)} ({(SchemaCalc.deA(pp, schema, x))})", computed: Fmt.u(x.vitesse, "m/s", 2), limit: $"{(Fmt.n(x.vMin, 1))} à {(Fmt.n(x.vMax, 1))} m/s", status: x.ok ? Status.ok : Status.warning); });
            // Vitesses : on détaille seulement les tronçons hors limites, les autres tiennent en une ligne
            var hors = c.checks.filter(a0 => a0.status != Status.ok);
            var nbOk = c.checks.count() - hors.count();
            if (nbOk > 0) {
                hors.insert(new Check(label: $"Vitesse dans {nbOk} tronçon{(nbOk > 1 ? "s" : "")} parcouru{(nbOk > 1 ? "s" : "")}", computed: "dans les limites", limit: "selon le diamètre", status: Status.ok), at: 0);
            }
            c.checks = hors;
            c.figures = [SchemaGeo.figure(schema, plan: true)];
            c.tables = SchemaCalc.tables(schema, r, note: true);
            c.notes = r.alertes;
            // Contrôle hydraulique (core/Hydro/Verificateur.cs) : un résumé dans les vérifications, le détail en tableau, bloquants d'abord
            if (schema.kind == SchemaKind.hydraulique) {
                var v = Hydro.Verificateur.verifier(schema);
                int nb = v.Count(x => x.Gravite == Hydro.Gravite.Bloquant), na = v.Count(x => x.Gravite == Hydro.Gravite.Avertissement), nc = v.Count(x => x.Gravite == Hydro.Gravite.Conseil);
                c.checks.insert(new Check(label: "Contrôle hydraulique (règles de Virex)", computed: nb + na == 0 ? "rien à corriger" : $"{nb} bloquant{(nb > 1 ? "s" : "")}, {na} avertissement{(na > 1 ? "s" : "")}",
                                          limit: nc > 0 ? $"{nc} conseil{(nc > 1 ? "s" : "")}" : "", status: nb > 0 ? Status.fail : (na > 0 ? Status.warning : Status.ok)), at: 0);
                if (v.Count > 0)
                    c.tables.append(new ResultTable(title: "Contrôle hydraulique", headers: ["Gravité", "Règle", "Organe", "Constat", "Source"],
                        rows: v.Select(x => new List<string> { x.Gravite switch { Hydro.Gravite.Bloquant => "bloquant", Hydro.Gravite.Avertissement => "avertissement", _ => "conseil" }, x.Regle, x.Organe, x.Message, x.Source }).ToList(), highlightRow: null));
                c.notes.Insert(0, "Schéma de principe proposé, à valider par un professionnel avant exécution : il ne remplace pas un projet d'exécution.");
            }
            return c;
        }
    }
}
