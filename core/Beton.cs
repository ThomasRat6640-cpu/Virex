// Porté depuis Sources/CalculLibre/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace CalculLibre.Core;

public static partial class BetonModules
{
    public static List<Calculator> all => [new PoutreFlexion(), new DallePleine(), new Poinconnement(), new PoteauCompression(), new SemelleFondation(), new VoileBeton(), new EscalierPaillasse(), new Linteau(), new DescenteCharges(), new FeuPoutre()];
    public sealed class BetonClasse {
        public string id;
        public double fck;
        public double fctm;
        public double ecm;
        public BetonClasse(string id, double fck, double fctm, double ecm) {
            this.id = id;
            this.fck = fck;
            this.fctm = fctm;
            this.ecm = ecm;
        }
    }
    public static readonly List<BetonClasse> classesBeton = [new BetonClasse(id: "C20/25", fck: 20, fctm: 2.2, ecm: 30000), new BetonClasse(id: "C25/30", fck: 25, fctm: 2.6, ecm: 31000), new BetonClasse(id: "C30/37", fck: 30, fctm: 2.9, ecm: 33000), new BetonClasse(id: "C35/45", fck: 35, fctm: 3.2, ecm: 34000), new BetonClasse(id: "C40/50", fck: 40, fctm: 3.5, ecm: 35000), new BetonClasse(id: "C45/55", fck: 45, fctm: 3.8, ecm: 36000), new BetonClasse(id: "C50/60", fck: 50, fctm: 4.1, ecm: 37000), ];
    public static BetonClasse beton(string id) {
        return classesBeton.first(a0 => a0.id == id) ?? classesBeton [1];
    }
    public static List<Choice> choixBeton => classesBeton.map(a0 => new Choice(a0.id, a0.id));
    public static readonly double gammaC = 1.5;
    public static readonly double gammaS = 1.15;
    public static readonly double alphaCC = 1.0;
    public static readonly double fyk = 500.0;
    public static readonly double fyd = 500.0 / 1.15;
    public static double fcd(BetonClasse c) {
        return alphaCC * c.fck / gammaC;
    }
    public static readonly List<(string id, string label, double cnom)> enrobages = [("XC1", "XC1 — sec ou humide en permanence (intérieur)", 25), ("XC2", "XC2/XC3 — humide rarement sec / humidité modérée", 30), ("XC4", "XC4 — alternance humidité / séchage (extérieur abrité)", 35), ("XF", "XF1 à XF4 — gel/dégel", 40), ("XS1", "XS1 — air véhiculant du sel marin", 45), ];
    public static double cnom(string id) {
        return enrobages.firstV(a0 => a0.id == id)?.cnom ?? 30;
    }
    public static List<Choice> choixExposition => enrobages.map(a0 => new Choice(a0.id, a0.label));
    public static readonly List<double> diametresHA = [6, 8, 10, 12, 14, 16, 20, 25, 32];
    public static double aireBarre(double phi) {
        return Math.PI * phi * phi / 400;
    }
    public static List<Choice> choixDiametre => diametresHA.map(a0 => new Choice(Fmt.n(a0, 0), $"HA {(Fmt.n(a0, 0))}"));
    public static double diamSaisi(string s) {
        return Double(s.replacingOccurrences(",", ".")) ?? 8;
    }
    public sealed class LitBarres {
        public int n;
        public double phi;
        public double aire;
        public bool unLit;
        public string libelle => $"{(n)} HA {(Fmt.n(phi, 0))}";
        public LitBarres(int n, double phi, double aire, bool unLit) {
            this.n = n;
            this.phi = phi;
            this.aire = aire;
            this.unLit = unLit;
        }
    }
    public static List<LitBarres> litsPossibles(double asReq, double b, double c, double phiT, int nMax = 10, bool pair = false) {
        List<LitBarres> @out = [];
        foreach (var phi in diametresHA) {
            var a = aireBarre(phi);
            if (!(asReq > 0)) {
                continue;
            }
            var n = max(2, Int(ceil(asReq / a - 1e-9)));
            if (pair && n % 2 == 1) {
                n += 1;
            }
            if (!(n <= nMax)) {
                continue;
            }
            var eh = max(phi, 21, 20);
            var largeur = Double(n) * phi + Double(n - 1) * eh + 2 * (c + phiT);
            @out.append(new LitBarres(n: n, phi: phi, aire: Double(n) * a, unLit: largeur <= b));
        }
        return @out.sorted((l, r) => { if (l.unLit != r.unLit) { return l.unLit; } return l.aire < r.aire; });
    }
    public static double asMin(BetonClasse c, double b, double d) {
        return max(0.26 * c.fctm / fyk * b * d, 0.0013 * b * d) * 1e4;
    }
    public static double elancementAdmissible(BetonClasse c, double rho, double K, double rhoComp = 0) {
        var rho0 = 1e-3 * c.fck.squareRoot();
        var r = max(rho, 1e-6);
        if (r <= rho0) {
            return K * (11 + 1.5 * c.fck.squareRoot() * rho0 / r + 3.2 * c.fck.squareRoot() * pow(rho0 / r - 1, 1.5));
        } else {
            return K * (11 + 1.5 * c.fck.squareRoot() * rho0 / max(r - rhoComp, 1e-6) + c.fck.squareRoot() / 12 * (max(rhoComp, 0) / rho0).squareRoot());
        }
    }
    public sealed class FlexionSimple {
        public double mu;
        public double alpha;
        public double z;
        public double asReq;
        public bool pivotOK;
        public FlexionSimple(double mu, double alpha, double z, double asReq, bool pivotOK) {
            this.mu = mu;
            this.alpha = alpha;
            this.z = z;
            this.asReq = asReq;
            this.pivotOK = pivotOK;
        }
    }
    public static FlexionSimple flexionSimple(double med, double b, double d, BetonClasse c) {
        var mu = med / (b * d * d * fcd(c));
        var muLim = 0.372;
        var muEff = min(mu, 0.48);
        var alpha = 1.25 * (1 - (1 - 2 * muEff).squareRoot());
        var z = d * (1 - 0.4 * alpha);
        var asReq = med / (z * fyd) * 1e4;
        return new FlexionSimple(mu: mu, alpha: alpha, z: z, asReq: asReq, pivotOK: mu <= muLim);
    }
    public static double vRdC(BetonClasse c, double b, double d, double rhoL) {
        var dmm = d * 1000;
        var k = min(1 + (200 / dmm).squareRoot(), 2.0);
        var rho = min(rhoL, 0.02);
        var v = 0.18 / gammaC * k * pow(100 * rho * c.fck, 1.0 / 3.0);
        var vmin = 0.035 * pow(k, 1.5) * c.fck.squareRoot();
        return max(v, vmin) * b * d * 1000;
    }
    public static double vRdMax(BetonClasse c, double b, double z, double cotTheta = 1) {
        var nu1 = 0.6 * (1 - c.fck / 250);
        return b * z * nu1 * fcd(c) / (cotTheta + 1 / cotTheta) * 1000;
    }
    public sealed class PoutreFlexion : Calculator {
        public override string id => "beton.poutre-flexion";
        public override string title => "Poutre béton armé : flexion et effort tranchant";
        public override Category category => Cat.beton;
        public override string summary => "Poutre rectangulaire isostatique : moment et effort tranchant ELU, armatures longitudinales proposées en barres HA, cadres et vérification de flèche.";
        public override List<string> references => ["NF EN 1992-1-1 § 6.1 (flexion simple ELU)", "NF EN 1992-1-1 § 6.2.2 et 6.2.3 (effort tranchant, VRd,c et VRd,max)", "NF EN 1992-1-1 § 7.4.2 formule (7.16) (limitation de l'élancement)", "NF EN 1992-1-1 § 9.2.1.1 (9.1N) et § 9.2.2 (armatures minimales)", "NF EN 1992-1-1 § 5.3.2.2 (portée utile leff)", "NF EN 1992-1-1/NA France (αcc = 1, γc = 1,5, γs = 1,15)", "NF EN 1990 § 6.4.3.2 (combinaison ELU : 1,35 G + 1,5 Q)"];
        public override List<string> limits => ["Poutre rectangulaire sur deux appuis simples, charge uniformément répartie", "Flexion simple (pas de torsion, pas d'effort normal)", "Si μu > 0,372, des armatures comprimées sont nécessaires : calcul non couvert", "Bielles inclinées à 45° (cot θ = 1), choix sécuritaire", "Flèche vérifiée par l'élancement portée/hauteur utile, pas par calcul direct", "Dispositions constructives (ancrages, arrêts de barres) à traiter séparément"];
        public override List<Field> fields => [Field.number("b", "Largeur b", unit: "cm", 20, min: 10, max: 200, step: 5, group: "Géométrie"), Field.number("h", "Hauteur h", unit: "cm", 45, min: 15, max: 200, step: 5, group: "Géométrie"), Field.number("ln", "Portée entre nus d'appuis", unit: "m", 5, min: 0.5, max: 20, step: 0.1, group: "Géométrie"), Field.number("t", "Largeur d'appui t", unit: "cm", 20, min: 5, max: 100, step: 5, group: "Géométrie", help: "leff = ln + 2 × min(h/2 ; t/2)"), Field.number("g", "Charge permanente G (hors poids propre)", unit: "kN/m", 15, min: 0, step: 0.5, group: "Charges"), Field.number("q", "Charge d'exploitation Q", unit: "kN/m", 10, min: 0, step: 0.5, group: "Charges"), Field.toggle("pp", "Ajouter le poids propre de la poutre (25 kN/m³)", false, group: "Charges"), Field.choice("classe", "Classe de béton", choixBeton, "C25/30", group: "Matériaux"), Field.choice("expo", "Classe d'exposition", choixExposition, "XC1", group: "Matériaux"), Field.choice("phil", "Diamètre des barres longitudinales", choixDiametre, "16", group: "Matériaux", help: "Sert au calcul de d ; le choix de barres proposé peut différer"), Field.choice("phit", "Diamètre des cadres", choixDiametre, "8", group: "Matériaux"), ];
        public override CalcResult compute(Inputs i) {
            var c = beton(i.str("classe"));
            var b = i.num("b") / 100;
            var h = i.num("h") / 100;
            var ln = i.num("ln");
            var t = i.num("t") / 100;
            if (!((b > 0) && (h > 0) && (ln > 0) && (t > 0))) {
                return CalcResult.failure("Les dimensions doivent être positives.");
            }
            var cv = cnom(i.str("expo"));
            var phiL = diamSaisi(i.str("phil"));
            var phiT = diamSaisi(i.str("phit"));
            var d = h - (cv + phiT + phiL / 2) / 1000;
            if (!(d > 0.05)) {
                return CalcResult.failure("Hauteur utile d trop faible : augmenter h ou réduire l'enrobage.");
            }
            var pp = i.@bool("pp") ? 25 * b * h : 0;
            var g = i.num("g") + pp;
            var q = i.num("q");
            var pu = 1.35 * g + 1.5 * q;
            var pser = g + q;
            var leff = ln + 2 * min(h / 2, t / 2);
            var med = pu * leff * leff / 8;
            var ved = pu * leff / 2;
            var f = flexionSimple(med / 1000, b: b, d: d, c);
            if (!(f.pivotOK)) {
                return CalcResult.failure($"μu = {(Fmt.n(f.mu, 3))} > 0,372 : la section est trop faible, des armatures comprimées seraient nécessaires. Augmenter h, b ou la classe de béton.");
            }
            var aMin = asMin(c, b: b, d: d);
            var aMax = 0.04 * b * h * 1e4;
            var asReq = max(f.asReq, aMin);
            var lits = litsPossibles(asReq, b: i.num("b") * 10, c: cv, phiT: phiT);
            if (!((lits.first()) is {} lit)) {
                return CalcResult.failure("Aucun lit d'armatures ne convient : revoir la section.");
            }
            var rhoL = lit.aire * 1e-4 / (b * d);
            var vrdc = vRdC(c, b: b, d: d, rhoL: rhoL);
            var vrdmax = vRdMax(c, b: b, z: 0.9 * d);
            var fywd = fyd;
            var aswS = ved * 1000 / (0.9 * d * 1000 * fywd);
            var aswSmin = 0.08 * c.fck.squareRoot() / fyk * i.num("b") * 10;
            var aswSret = max(aswS, aswSmin);
            var aireCadre = 2 * aireBarre(phiT) * 100;
            var sCalc = aireCadre / max(aswSret, 1e-9);
            var sMax = min(0.75 * d * 1000, 600);
            var s = min(floor(min(sCalc, sMax) / 5) * 5, sMax);
            var K = 1.0;
            var rho = asReq * 1e-4 / (b * d);
            var ldLim = elancementAdmissible(c, rho: rho, K: K);
            var corr = min(1.5, lit.aire / max(asReq, 1e-9));
            ldLim *= corr;
            var ldReel = leff / d;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Armatures tendues", value: lit.libelle, unit: $"= {(Fmt.n(lit.aire, 2))} cm²", highlight: true), new KeyResult(label: "Section requise As", value: Fmt.n(asReq, 2), unit: "cm²"), new KeyResult(label: "Moment ELU MEd", value: Fmt.n(med, 1), unit: "kN·m"), new KeyResult(label: "Effort tranchant ELU VEd", value: Fmt.n(ved, 1), unit: "kN"), new KeyResult(label: "Cadres", value: $"HA {(Fmt.n(phiT, 0))} tous les {(Fmt.n(s, 0))} mm", unit: ""), new KeyResult(label: "Hauteur utile d", value: Fmt.n(d * 100, 1), unit: "cm"), new KeyResult(label: "Moment réduit μu", value: Fmt.n(f.mu, 3), unit: ""), ];
            r.checks = [checkLE("Moment réduit μu (sinon armatures comprimées)", f.mu, 0.372, decimals: 3, warnAbove: 0.9), checkGE("Section d'acier ≥ As,min", lit.aire, aMin, unit: "cm²", decimals: 2), checkLE("Section d'acier ≤ As,max = 4 % b h", lit.aire, aMax, unit: "cm²", decimals: 2), checkLE("Effort tranchant VEd ≤ VRd,max (bielles)", ved, vrdmax, unit: "kN", decimals: 1, warnAbove: 0.9), checkLE("Élancement leff/d", ldReel, ldLim, decimals: 1, warnAbove: 0.9), checkLE("Espacement des cadres", s, sMax, unit: "mm", decimals: 0), ];
            if (!lit.unLit) {
                r.checks.append(new Check(label: "Disposition des barres", computed: lit.libelle, limit: "ne tient pas en une nappe", status: Status.warning));
            }
            r.steps = [new Step(label: "Portée utile (§ 5.3.2.2)", formula: "leff = ln + 2 × min(h/2 ; t/2)", substituted: $"leff = {(Fmt.n(ln))} + 2 × min({(Fmt.n(h / 2, 3))} ; {(Fmt.n(t / 2, 3))})", result: $"leff = {(Fmt.n(leff, 2))} m"), new Step(label: "Charge à l'ELU", formula: "pu = 1,35 G + 1,5 Q", substituted: $"pu = 1,35 × {(Fmt.n(g, 2))} + 1,5 × {(Fmt.n(q, 2))}", result: $"pu = {(Fmt.n(pu, 2))} kN/m  (ELS : {(Fmt.n(pser, 2))} kN/m)"), new Step(label: "Sollicitations", formula: "MEd = pu × leff² / 8   ;   VEd = pu × leff / 2", substituted: $"MEd = {(Fmt.n(pu, 2))} × {(Fmt.n(leff, 2))}² / 8", result: $"MEd = {(Fmt.n(med, 1))} kN·m   ;   VEd = {(Fmt.n(ved, 1))} kN"), new Step(label: "Hauteur utile", formula: "d = h − cnom − øcadre − øl/2", substituted: $"d = {(Fmt.n(i.num("h"), 0))} − {(Fmt.n(cv / 10, 1))} − {(Fmt.n(phiT / 10, 1))} − {(Fmt.n(phiL / 20, 1))} (cm)", result: $"d = {(Fmt.n(d * 100, 1))} cm"), new Step(label: "Moment réduit", formula: "μu = MEd / (b × d² × fcd),  fcd = αcc fck / γc", substituted: $"μu = {(Fmt.n(med / 1000, 4))} / ({(Fmt.n(b, 2))} × {(Fmt.n(d, 3))}² × {(Fmt.n(fcd(c), 2))})", result: $"μu = {(Fmt.n(f.mu, 3))}  ≤ 0,372"), new Step(label: "Bras de levier", formula: "α = 1,25 (1 − √(1 − 2 μu))  ;  z = d (1 − 0,4 α)", substituted: $"α = 1,25 (1 − √(1 − 2 × {(Fmt.n(f.mu, 3))}))", result: $"α = {(Fmt.n(f.alpha, 3))}  ;  z = {(Fmt.n(f.z, 3))} m"), new Step(label: "Section d'acier", formula: "As = MEd / (z × fyd),  fyd = fyk / γs = 434,8 MPa", substituted: $"As = {(Fmt.n(med / 1000, 4))} / ({(Fmt.n(f.z, 3))} × {(Fmt.n(fyd, 1))})", result: $"As = {(Fmt.n(f.asReq, 2))} cm²  →  retenu {(Fmt.n(asReq, 2))} cm²  →  {(lit.libelle)} = {(Fmt.n(lit.aire, 2))} cm²"), new Step(label: "Armatures minimales (9.1N)", formula: "As,min = max(0,26 fctm/fyk × b d ; 0,0013 b d)", substituted: $"As,min = max(0,26 × {(Fmt.n(c.fctm, 1))}/500 × {(Fmt.n(b, 2))} × {(Fmt.n(d, 3))} ; 0,0013 × …)", result: $"As,min = {(Fmt.n(aMin, 2))} cm²  ;  As,max = {(Fmt.n(aMax, 2))} cm²"), new Step(label: "Effort tranchant résistant sans armatures (6.2.a)", formula: "VRd,c = [0,18/γc × k × (100 ρl fck)^(1/3)] × b × d,  k = 1 + √(200/d) ≤ 2", substituted: $"ρl = {(Fmt.n(rhoL, 4))}  ;  k = {(Fmt.n(min(1 + (200 / (d * 1000)).squareRoot(), 2), 3))}", result: $"VRd,c = {(Fmt.n(vrdc, 1))} kN {(ved > vrdc ? "< VEd → armatures d'effort tranchant nécessaires" : "≥ VEd → armatures minimales suffisantes")}"), new Step(label: "Armatures d'effort tranchant (6.8)", formula: "Asw/s = VEd / (0,9 d × fywd × cot θ),  θ = 45°", substituted: $"Asw/s = {(Fmt.n(ved * 1000, 0))} / (0,9 × {(Fmt.n(d * 1000, 0))} × {(Fmt.n(fywd, 1))})", result: $"Asw/s = {(Fmt.n(aswSret * 10, 2))} cm²/m  →  cadres HA {(Fmt.n(phiT, 0))} (2 brins, {(Fmt.n(aireCadre / 100, 2))} cm²) tous les {(Fmt.n(s, 0))} mm"), new Step(label: "Armatures d'âme minimales (9.5N)", formula: "ρw,min = 0,08 √fck / fyk  ;  sl,max = min(0,75 d ; 600 mm)", substituted: $"ρw,min = 0,08 × {(Fmt.n(c.fck.squareRoot(), 2))} / 500 = {(Fmt.n(0.08 * c.fck.squareRoot() / fyk, 5))}", result: $"(Asw/s)min = {(Fmt.n(aswSmin * 10, 2))} cm²/m  ;  sl,max = {(Fmt.n(sMax, 0))} mm"), new Step(label: "Flèche par l'élancement (7.16)", formula: "l/d ≤ K [11 + 1,5 √fck ρ0/ρ + …],  ρ0 = 10⁻³ √fck,  K = 1 (travée isolée)", substituted: $"ρ = {(Fmt.n(rho, 4))}  ;  ρ0 = {(Fmt.n(1e-3 * c.fck.squareRoot(), 4))}  ; correction As,prov/As,req = {(Fmt.n(corr, 2))}", result: $"leff/d = {(Fmt.n(ldReel, 1))} ≤ {(Fmt.n(ldLim, 1))}"), ];
            List<List<string>> rows = [];
            foreach (var l in lits.prefix(6)) {
                rows.append([l.libelle, Fmt.n(l.aire, 2), Fmt.n(l.aire - asReq, 2), l.unLit ? "1 nappe" : "2 nappes"]);
            }
            r.tables = [new ResultTable(title: $"Choix de barres possibles (As,req = {(Fmt.n(asReq, 2))} cm²)", headers: ["Barres", "As (cm²)", "Excédent (cm²)", "Disposition"], rows: rows, highlightRow: 0)];
            r.notes = [$"Enrobage nominal retenu : cnom = {(Fmt.n(cv, 0))} mm ({(i.choiceLabel("expo"))}, classe structurale S4).", "Le choix de barres privilégie un nombre pair tenant en une seule nappe, avec l'excédent le plus faible.", "Les cadres sont espacés régulièrement (calcul sécuritaire avec l'effort tranchant d'appui) ; un échelonnement est possible vers la mi-portée."];
            if (pp > 0) {
                r.notes.append($"Poids propre inclus : 25 × {(Fmt.n(b, 2))} × {(Fmt.n(h, 2))} = {(Fmt.n(pp, 2))} kN/m.");
            }
            return r;
        }
    }
    public sealed class NappeDalle {
        public double phi;
        public double s;
        public double aire;
        public string libelle => $"HA {(Fmt.n(phi, 0))} e = {(Fmt.n(s / 10, 0))} cm";
        public NappeDalle(double phi, double s, double aire) {
            this.phi = phi;
            this.s = s;
            this.aire = aire;
        }
    }
    public static NappeDalle nappeDalle(double asReq, double sMax) {
        foreach (var phi in diametresHA) {
            if (!(phi <= 20)) continue;
            var a_ = aireBarre(phi);
            var sCalc = asReq > 0 ? 1000 * a_ / asReq : sMax;
            var s_ = min(floor(sCalc / 10) * 10, floor(sMax / 10) * 10);
            if (s_ >= 100) {
                return new NappeDalle(phi: phi, s: s_, aire: a_ * 1000 / s_);
            }
        }
        var a = aireBarre(20);
        var s = max(50, floor(1000 * a / max(asReq, 1e-9) / 10) * 10);
        return new NappeDalle(phi: 20, s: s, aire: a * 1000 / s);
    }
    public static readonly List<(double alpha, double mux, double muy)> coeffsDalle = [(0.40, 0.1101, 0.2500), (0.45, 0.1036, 0.2500), (0.50, 0.0966, 0.2500), (0.55, 0.0894, 0.2500), (0.60, 0.0822, 0.2948), (0.65, 0.0751, 0.3613), (0.70, 0.0684, 0.4320), (0.75, 0.0621, 0.5105), (0.80, 0.0561, 0.5959), (0.85, 0.0506, 0.6864), (0.90, 0.0456, 0.7834), (0.95, 0.0410, 0.8875), (1.00, 0.0368, 1.0000), ];
    public static (double, double) muDalle(double alpha) {
        var a = min(max(alpha, 0.40), 1.0);
        for (int k = 0; k < (coeffsDalle.count() - 1); k++) {
            var p = coeffsDalle [k];
            var n = coeffsDalle [k + 1];
            if (a >= p.alpha && a <= n.alpha) {
                var t = (a - p.alpha) / (n.alpha - p.alpha);
                return (p.mux + t * (n.mux - p.mux), p.muy + t * (n.muy - p.muy));
            }
        }
        return (0.0368, 1.0);
    }
    public sealed class DallePleine : Calculator {
        public override string id => "beton.dalle";
        public override string title => "Dalle pleine portant dans 1 ou 2 sens";
        public override Category category => Cat.beton;
        public override string summary => "Dalle pleine rectangulaire : moments par coefficients, armatures par mètre en barres HA, effort tranchant et élancement.";
        public override List<string> references => ["NF EN 1992-1-1 § 6.1 (flexion), § 6.2.2 (effort tranchant sans armatures)", "NF EN 1992-1-1 § 9.3.1.1 (armatures minimales et espacements des dalles)", "NF EN 1992-1-1 § 7.4.2 formule (7.16) et tableau 7.4N (élancement)", "NF EN 1992-1-1/NA France (αcc = 1, γc = 1,5, γs = 1,15)", "BAEL 91 annexe E3 : coefficients μx, μy des dalles articulées (méthode usuelle)"];
        public override List<string> limits => ["Charge uniformément répartie, dalle rectangulaire", "Portée dans 2 sens si lx/ly ≥ 0,4 ; sinon portée dans un seul sens (bande de 1 m)", "Continuité forfaitaire : travée 0,85 M0, appuis 0,5 M0 (panneau de rive)", "Pas d'armatures d'effort tranchant (VEd ≤ VRd,c exigé)", "Portées entre axes d'appuis prises comme portées de calcul", "Élancement admissible (7.16) plafonné à 40 K pour les dalles très peu armées"];
        public override List<Field> fields => [Field.number("lx", "Petite portée lx", unit: "m", 4, min: 0.5, max: 15, step: 0.1, group: "Géométrie"), Field.number("ly", "Grande portée ly", unit: "m", 5, min: 0.5, max: 30, step: 0.1, group: "Géométrie"), Field.number("h", "Épaisseur h", unit: "cm", 18, min: 8, max: 60, step: 1, group: "Géométrie"), Field.choice("sens", "Fonctionnement", [new Choice("auto", "Automatique selon lx/ly"), new Choice("un", "Portée dans un seul sens (lx)")], "auto", group: "Géométrie"), Field.choice("appuis", "Conditions d'appui", [new Choice("simple", "Appuis simples (isostatique)"), new Choice("continu", "Continuité sur appuis (0,85 / 0,5 M0)")], "simple", group: "Géométrie"), Field.number("g", "Charges permanentes hors poids propre G", unit: "kN/m²", 1.5, min: 0, step: 0.1, group: "Charges", help: "Revêtements, chape, cloisons…"), Field.number("q", "Charge d'exploitation Q", unit: "kN/m²", 2.5, min: 0, step: 0.5, group: "Charges"), Field.toggle("pp", "Ajouter le poids propre (25 kN/m³)", true, group: "Charges"), Field.choice("classe", "Classe de béton", choixBeton, "C25/30", group: "Matériaux"), Field.choice("expo", "Classe d'exposition", choixExposition, "XC1", group: "Matériaux"), Field.choice("phi", "Diamètre présumé (calcul de d)", choixDiametre, "10", group: "Matériaux"), ];
        public override CalcResult compute(Inputs i) {
            var c = beton(i.str("classe"));
            var lx = i.num("lx");
            var ly = i.num("ly");
            if (lx > ly) {
                (lx, ly) = (ly, lx);
            }
            var h = i.num("h") / 100;
            if (!((lx > 0) && (ly > 0) && (h > 0))) {
                return CalcResult.failure("Portées et épaisseur doivent être positives.");
            }
            var cv = cnom(i.str("expo"));
            var phi = diamSaisi(i.str("phi"));
            var dx = h - (cv + phi / 2) / 1000;
            var dy = dx - phi / 1000;
            if (!(dy > 0.03)) {
                return CalcResult.failure("Épaisseur insuffisante pour l'enrobage choisi.");
            }
            var pp = i.@bool("pp") ? 25 * h : 0;
            var g = i.num("g") + pp;
            var q = i.num("q");
            var pu = 1.35 * g + 1.5 * q;
            var alpha = lx / ly;
            var deuxSens = i.str("sens") == "auto" && alpha >= 0.4;
            var continu = i.str("appuis") == "continu";
            var kt = continu ? 0.85 : 1.0;
            var mux = 0.125;
            var muy = 0.0;
            if (deuxSens) {
                (mux, muy) = muDalle(alpha);
            }
            var m0x = deuxSens ? mux * pu * lx * lx : pu * lx * lx / 8;
            var m0y = deuxSens ? max(muy * m0x, m0x / 4) : 0;
            var mtx = kt * m0x;
            var mty = kt * m0y;
            var ma = continu ? 0.5 * m0x : 0;
            var fx = flexionSimple(mtx / 1000, b: 1, d: dx, c);
            var fy = flexionSimple(mty / 1000, b: 1, d: dy, c);
            var fa = flexionSimple(ma / 1000, b: 1, d: dx, c);
            if (!(fx.pivotOK && fy.pivotOK && fa.pivotOK)) {
                return CalcResult.failure("μu > 0,372 : épaisseur de dalle insuffisante. Augmenter h.");
            }
            var aMinX = asMin(c, b: 1, d: dx);
            var asX = max(fx.asReq, aMinX);
            var asY = deuxSens ? max(fy.asReq, asMin(c, b: 1, d: dy)) : 0.2 * asX;
            var asA = continu ? max(fa.asReq, aMinX) : 0;
            var sMaxP = min(3 * h * 1000, 400);
            var sMaxS = min(3.5 * h * 1000, 450);
            var nx = nappeDalle(asX, sMax: sMaxP);
            var ny = nappeDalle(asY, sMax: deuxSens ? sMaxP : sMaxS);
            var na = continu ? nappeDalle(asA, sMax: sMaxP) : null;
            var vx = deuxSens ? pu * lx * ly / (2 * ly + lx) : pu * lx / 2;
            var ved = continu ? 1.15 * vx : vx;
            var vrdc = vRdC(c, b: 1, d: dx, rhoL: nx.aire * 1e-4 / dx);
            var K = continu ? 1.3 : 1.0;
            var rho = asX * 1e-4 / dx;
            var ldLim = min(elancementAdmissible(c, rho: rho, K: K) * min(1.5, nx.aire / max(asX, 1e-9)), 40 * K);
            var ld = lx / dx;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Nappe inférieure sens lx", value: nx.libelle, unit: $"= {(Fmt.n(nx.aire, 2))} cm²/m", highlight: true), new KeyResult(label: deuxSens ? "Nappe inférieure sens ly" : "Armatures de répartition", value: ny.libelle, unit: $"= {(Fmt.n(ny.aire, 2))} cm²/m"), new KeyResult(label: "Moment en travée Mx", value: Fmt.n(mtx, 2), unit: "kN·m/m"), new KeyResult(label: "Moment en travée My", value: Fmt.n(mty, 2), unit: "kN·m/m"), new KeyResult(label: "Charge ELU pu", value: Fmt.n(pu, 2), unit: "kN/m²"), ];
            if (na != null) {
                r.keyResults.insert(new KeyResult(label: "Chapeaux sur appuis", value: na.libelle, unit: $"= {(Fmt.n(na.aire, 2))} cm²/m"), at: 2);
            }
            r.checks = [checkLE("Moment réduit μu (sens lx)", fx.mu, 0.372, decimals: 3), checkGE("As,x ≥ As,min", nx.aire, aMinX, unit: "cm²/m", decimals: 2), checkLE("Effort tranchant VEd ≤ VRd,c (sans armatures)", ved, vrdc, unit: "kN/m", decimals: 1, warnAbove: 0.9), checkLE("Élancement lx/d", ld, ldLim, decimals: 1, warnAbove: 0.9), checkLE("Espacement nappe principale", nx.s, sMaxP, unit: "mm", decimals: 0), ];
            r.steps = [new Step(label: "Charge ELU", formula: "pu = 1,35 (G + 25 h) + 1,5 Q", substituted: $"pu = 1,35 × {(Fmt.n(g, 2))} + 1,5 × {(Fmt.n(q, 2))}", result: $"pu = {(Fmt.n(pu, 2))} kN/m²"), new Step(label: "Fonctionnement", formula: "α = lx / ly", substituted: $"α = {(Fmt.n(lx))} / {(Fmt.n(ly))}", result: $"α = {(Fmt.n(alpha, 2))} → {(deuxSens ? "dalle portant dans 2 sens" : "dalle portant dans un sens")}"), deuxSens ? new Step(label: "Moments isostatiques (coefficients ν = 0)", formula: "M0x = μx pu lx²  ;  M0y = μy M0x ≥ M0x/4", substituted: $"μx = {(Fmt.n(mux, 4))} ; μy = {(Fmt.n(muy, 4))} ; M0x = {(Fmt.n(mux, 4))} × {(Fmt.n(pu, 2))} × {(Fmt.n(lx))}²", result: $"M0x = {(Fmt.n(m0x, 2))} ; M0y = {(Fmt.n(m0y, 2))} kN·m/m") : new Step(label: "Moment isostatique (bande de 1 m)", formula: "M0 = pu lx² / 8", substituted: $"M0 = {(Fmt.n(pu, 2))} × {(Fmt.n(lx))}² / 8", result: $"M0 = {(Fmt.n(m0x, 2))} kN·m/m"), new Step(label: "Moments de calcul", formula: continu ? "Mt = 0,85 M0  ;  Ma = 0,5 M0x" : "Mt = M0", substituted: "", result: $"Mtx = {(Fmt.n(mtx, 2))} ; Mty = {(Fmt.n(mty, 2))}{(continu ? $" ; Ma = {(Fmt.n(ma, 2))}" : "")} kN·m/m"), new Step(label: "Hauteurs utiles", formula: "dx = h − cnom − ø/2  ;  dy = dx − ø", substituted: $"dx = {(Fmt.n(h * 100, 0))} − {(Fmt.n(cv / 10, 1))} − {(Fmt.n(phi / 20, 1))} (cm)", result: $"dx = {(Fmt.n(dx * 100, 1))} cm ; dy = {(Fmt.n(dy * 100, 1))} cm"), new Step(label: "Armatures sens lx", formula: "μu = Mtx / (1 × dx² × fcd)  ;  As = M / (z fyd)", substituted: $"μu = {(Fmt.n(fx.mu, 3))} ; z = {(Fmt.n(fx.z, 3))} m", result: $"As,x = {(Fmt.n(fx.asReq, 2))} cm²/m (min {(Fmt.n(aMinX, 2))}) → {(nx.libelle)}"), new Step(label: deuxSens ? "Armatures sens ly" : "Armatures de répartition (≥ 20 % As,x)", formula: deuxSens ? "As,y = Mty / (z fyd)" : "As,y = 0,2 × As,x", substituted: deuxSens ? $"μu = {(Fmt.n(fy.mu, 3))} ; z = {(Fmt.n(fy.z, 3))} m" : $"As,y = 0,2 × {(Fmt.n(asX, 2))}", result: $"As,y = {(Fmt.n(asY, 2))} cm²/m → {(ny.libelle)}"), new Step(label: "Effort tranchant sans armatures (6.2.a)", formula: deuxSens ? "VEd = pu lx ly / (2 ly + lx)" : "VEd = pu lx / 2", substituted: continu ? "majoration 1,15 sur appui de continuité" : "", result: $"VEd = {(Fmt.n(ved, 1))} kN/m ; VRd,c = {(Fmt.n(vrdc, 1))} kN/m"), new Step(label: "Élancement (7.16)", formula: "lx/d ≤ K [11 + 1,5 √fck ρ0/ρ + …]", substituted: $"K = {(Fmt.n(K, 1))} ; ρ = {(Fmt.n(rho, 4))}", result: $"lx/d = {(Fmt.n(ld, 1))} ≤ {(Fmt.n(ldLim, 1))}"), ];
            r.notes = [$"Enrobage nominal cnom = {(Fmt.n(cv, 0))} mm ({(i.choiceLabel("expo"))}, classe structurale S4).", $"Espacements maxi : {(Fmt.n(sMaxP, 0))} mm (principal), {(Fmt.n(sMaxS, 0))} mm (secondaire) — § 9.3.1.1(3).", "Le moment My retenu n'est jamais inférieur à Mx/4 (règle usuelle des dalles portant dans 2 sens)."];
            if (continu) {
                r.notes.append("Chapeaux à prolonger d'au moins 0,2 lx au-delà du nu de l'appui.");
            }
            return r;
        }
    }
    public sealed class Poinconnement : Calculator {
        public override string id => "beton.poinconnement";
        public override string title => "Poinçonnement d'une dalle";
        public override Category category => Cat.beton;
        public override string summary => "Résistance au poinçonnement d'une dalle sous poteau ou charge concentrée : contour u1 à 2d, vRd,c, vRd,max et armatures éventuelles.";
        public override List<string> references => ["NF EN 1992-1-1 § 6.4.2 (contour de contrôle de référence u1 à 2d)", "NF EN 1992-1-1 § 6.4.3 (6.38) et figure 6.21N (coefficient β)", "NF EN 1992-1-1 § 6.4.4 (6.47) (vRd,c)", "NF EN 1992-1-1 § 6.4.5 (6.52) et (6.53) modifiée par NF EN 1992-1-1/A1 (vRd,max = 0,4 ν fcd)", "NF EN 1992-1-1/NA France"];
        public override List<string> limits => ["Poteau rectangulaire, dalle d'épaisseur constante sans chapiteau", "β forfaitaire (figure 6.21N) : structures contreventées, travées voisines peu différentes (±25 %)", "Sans réduction de l'effort par les charges situées à l'intérieur du contour", "Armatures de poinçonnement : cadres verticaux, sr = 0,75 d"];
        public override List<Field> fields => [Field.number("c1", "Dimension du poteau c1", unit: "cm", 30, min: 10, max: 200, group: "Géométrie"), Field.number("c2", "Dimension du poteau c2", unit: "cm", 30, min: 10, max: 200, group: "Géométrie"), Field.number("h", "Épaisseur de dalle h", unit: "cm", 22, min: 12, max: 100, group: "Géométrie"), Field.choice("pos", "Position du poteau", [new Choice("int", "Intérieur (β = 1,15)"), new Choice("rive", "De rive (β = 1,4)"), new Choice("angle", "D'angle (β = 1,5)")], "int", group: "Géométrie"), Field.number("ved", "Effort de poinçonnement VEd (ELU)", unit: "kN", 350, min: 1, group: "Charges"), Field.number("rhox", "Taux d'armatures tendues ρlx", unit: "%", 0.8, min: 0.1, max: 4, step: 0.05, group: "Armatures", help: "Nappe supérieure au droit du poteau, sur une largeur c + 3d de part et d'autre"), Field.number("rhoy", "Taux d'armatures tendues ρly", unit: "%", 0.8, min: 0.1, max: 4, step: 0.05, group: "Armatures"), Field.choice("classe", "Classe de béton", choixBeton, "C25/30", group: "Matériaux"), Field.choice("expo", "Classe d'exposition", choixExposition, "XC1", group: "Matériaux"), Field.choice("phi", "Diamètre des barres de la nappe", choixDiametre, "12", group: "Matériaux"), ];
        public override CalcResult compute(Inputs i) {
            var c = beton(i.str("classe"));
            var c1 = i.num("c1") / 100;
            var c2 = i.num("c2") / 100;
            var h = i.num("h") / 100;
            var ved = i.num("ved");
            if (!((c1 > 0) && (c2 > 0) && (h > 0) && (ved > 0))) {
                return CalcResult.failure("Dimensions et effort doivent être positifs.");
            }
            var cv = cnom(i.str("expo"));
            var phi = diamSaisi(i.str("phi"));
            var d = h - (cv + phi) / 1000;
            if (!(d > 0.05)) {
                return CalcResult.failure("Hauteur utile trop faible.");
            }
            var pos = i.str("pos");
            double beta = pos == "int" ? 1.15 : pos == "rive" ? 1.4 : 1.5;
            double u0 = default;
            double u1 = default;
            switch (pos) {
              case "rive":
                u0 = min(c2 + 3 * d, c2 + 2 * c1);
                u1 = 2 * c1 + c2 + 2 * Math.PI * d;
                break;
              case "angle":
                u0 = min(3 * d, c1 + c2);
                u1 = c1 + c2 + Math.PI * d;
                break;
              default:
                u0 = 2 * (c1 + c2);
                u1 = 2 * (c1 + c2) + 4 * Math.PI * d;
                break;
            }
            var rhoL = min((max(i.num("rhox"), 0) / 100 * max(i.num("rhoy"), 0) / 100).squareRoot(), 0.02);
            var dmm = d * 1000;
            var k = min(1 + (200 / dmm).squareRoot(), 2);
            var vmin = 0.035 * pow(k, 1.5) * c.fck.squareRoot();
            var vrdc = max(0.18 / gammaC * k * pow(100 * rhoL * c.fck, 1.0 / 3.0), vmin);
            var ved1 = beta * ved / 1000 / (u1 * d);
            var ved0 = beta * ved / 1000 / (u0 * d);
            var nu = 0.6 * (1 - c.fck / 250);
            var vrdmax = 0.4 * nu * fcd(c);
            var uout = beta * ved / 1000 / (vrdc * d);
            var r = new CalcResult();
            var besoin = ved1 > vrdc;
            r.keyResults = [new KeyResult(label: "Taux de travail vEd / vRd,c", value: Fmt.n(ved1 / vrdc, 2), unit: "", highlight: true), new KeyResult(label: "Contrainte vEd sur u1", value: Fmt.n(ved1, 3), unit: "MPa"), new KeyResult(label: "Résistance vRd,c", value: Fmt.n(vrdc, 3), unit: "MPa"), new KeyResult(label: "Contour de contrôle u1", value: Fmt.n(u1, 3), unit: "m"), new KeyResult(label: "Hauteur utile moyenne deff", value: Fmt.n(d * 100, 1), unit: "cm"), ];
            r.checks = [checkLE("vEd ≤ vRd,max au nu du poteau (u0)", ved0, vrdmax, unit: "MPa", decimals: 3), new Check(label: "vEd ≤ vRd,c sur u1 (sans armatures)", computed: Fmt.u(ved1, "MPa", 3), limit: "≤ " + Fmt.u(vrdc, "MPa", 3), status: besoin ? (ved1 <= 2 * vrdc ? Status.warning : Status.fail) : Status.ok), ];
            r.steps = [new Step(label: "Hauteur utile moyenne", formula: "deff = (dy + dz)/2 ≈ h − cnom − ø", substituted: $"deff = {(Fmt.n(h * 100, 0))} − {(Fmt.n(cv / 10, 1))} − {(Fmt.n(phi / 10, 1))} (cm)", result: $"deff = {(Fmt.n(d * 100, 1))} cm"), new Step(label: "Contours", formula: pos == "int" ? "u0 = 2 (c1 + c2)  ;  u1 = 2 (c1 + c2) + 4π d" : pos == "rive" ? "u0 = min(c2 + 3d ; c2 + 2c1)  ;  u1 = 2c1 + c2 + 2π d" : "u0 = min(3d ; c1 + c2)  ;  u1 = c1 + c2 + π d", substituted: $"c1 = {(Fmt.n(c1, 2))} ; c2 = {(Fmt.n(c2, 2))} ; d = {(Fmt.n(d, 3))} m", result: $"u0 = {(Fmt.n(u0, 3))} m ; u1 = {(Fmt.n(u1, 3))} m"), new Step(label: "Contrainte de poinçonnement (6.38)", formula: "vEd = β VEd / (u1 d)", substituted: $"vEd = {(Fmt.n(beta, 2))} × {(Fmt.n(ved / 1000, 3))} / ({(Fmt.n(u1, 3))} × {(Fmt.n(d, 3))})", result: $"vEd = {(Fmt.n(ved1, 3))} MPa"), new Step(label: "Résistance sans armatures (6.47)", formula: "vRd,c = 0,18/γc × k × (100 ρl fck)^(1/3) ≥ vmin = 0,035 k^1,5 √fck,  ρl = √(ρlx ρly) ≤ 2 %", substituted: $"k = {(Fmt.n(k, 3))} ; ρl = {(Fmt.n(rhoL * 100, 2))} % ; vmin = {(Fmt.n(vmin, 3))} MPa", result: $"vRd,c = {(Fmt.n(vrdc, 3))} MPa"), new Step(label: "Bielle au nu du poteau (6.53 / A1)", formula: "vEd,0 = β VEd / (u0 d) ≤ vRd,max = 0,4 ν fcd,  ν = 0,6 (1 − fck/250)", substituted: $"ν = {(Fmt.n(nu, 3))}", result: $"vEd,0 = {(Fmt.n(ved0, 3))} ≤ {(Fmt.n(vrdmax, 3))} MPa"), ];
            if (besoin) {
                var fywdef = min(250 + 0.25 * dmm, fyd);
                var sr = 0.75 * d;
                var asw = max(0, (ved1 - 0.75 * vrdc)) * u1 * d * sr / (1.5 * d * fywdef) * 1e4;
                r.keyResults.append(new KeyResult(label: "Armatures de poinçonnement Asw par cours", value: Fmt.n(asw, 2), unit: "cm²"));
                r.keyResults.append(new KeyResult(label: "Contour extérieur uout,ef", value: Fmt.n(uout, 2), unit: "m"));
                r.steps.append(new Step(label: "Armatures de poinçonnement (6.52)", formula: "Asw = (vEd − 0,75 vRd,c) u1 sr / (1,5 fywd,ef),  fywd,ef = 250 + 0,25 d ≤ fywd,  sr = 0,75 d", substituted: $"fywd,ef = {(Fmt.n(fywdef, 1))} MPa ; sr = {(Fmt.n(sr * 1000, 0))} mm", result: $"Asw = {(Fmt.n(asw, 2))} cm² par cours ; uout = β VEd/(vRd,c d) = {(Fmt.n(uout, 2))} m"));
                if (ved1 > 2 * vrdc) {
                    r.notes.append("vEd > 2 vRd,c : augmenter l'épaisseur ou la section du poteau plutôt qu'armer (limite usuelle de l'AN France).");
                }
                r.notes.append("Le dernier cours d'armatures doit se situer à au plus 1,5 d à l'intérieur de uout (§ 9.4.3).");
            } else {
                r.notes.append("Pas d'armatures de poinçonnement nécessaires.");
            }
            return r;
        }
    }
    public sealed class PoteauCompression : Calculator {
        public override string id => "beton.poteau";
        public override string title => "Poteau en compression centrée";
        public override Category category => Cat.beton;
        public override string summary => "Poteau rectangulaire ou circulaire sous effort centré : élancement, coefficient α, NRd, armatures longitudinales et cadres.";
        public override List<string> references => ["Recommandations professionnelles pour l'application de l'EC2 (FFB/FNTP, 2007) : méthode forfaitaire des poteaux", "NF EN 1992-1-1 § 5.8.3.2 (longueur efficace et élancement)", "NF EN 1992-1-1 § 9.5.2 (armatures longitudinales : As,min, As,max) et § 9.5.3 (armatures transversales)", "NF EN 1992-1-1/NA France"];
        public override List<string> limits => ["Compression centrée (excentricité de 1er ordre négligeable), structure contreventée", "Élancement λ ≤ 120 ; béton ≤ C50/60 ; h ≥ 15 cm", "Enrobage à l'axe des aciers d' ≤ min(0,3 h ; 100 mm)", "Acier B500 : ks = 1"];
        public override List<Field> fields => [Field.choice("forme", "Section", [new Choice("rect", "Rectangulaire"), new Choice("circ", "Circulaire")], "rect", group: "Géométrie"), Field.number("a", "Petit côté a (ou diamètre D)", unit: "cm", 25, min: 15, max: 150, group: "Géométrie"), Field.number("bb", "Grand côté b (rectangulaire)", unit: "cm", 25, min: 15, max: 300, group: "Géométrie"), Field.number("l", "Hauteur libre l", unit: "m", 2.8, min: 0.5, max: 20, step: 0.1, group: "Géométrie"), Field.choice("k0", "Longueur efficace l0", [new Choice("1", "l0 = l (bi-articulé, cas courant)"), new Choice("0.7", "l0 = 0,7 l (encastré – articulé)"), new Choice("0.5", "l0 = 0,5 l (bi-encastré)"), new Choice("2", "l0 = 2 l (mât en console)")], "1", group: "Géométrie"), Field.number("ned", "Effort normal ELU NEd", unit: "kN", 550, min: 1, group: "Charges"), Field.choice("classe", "Classe de béton", choixBeton, "C25/30", group: "Matériaux"), Field.choice("expo", "Classe d'exposition", choixExposition, "XC1", group: "Matériaux"), Field.choice("phit", "Diamètre des cadres", choixDiametre, "6", group: "Matériaux"), ];
        public override CalcResult compute(Inputs i) {
            var c = beton(i.str("classe"));
            var circ = i.str("forme") == "circ";
            var a = i.num("a") / 100;
            var bb = circ ? a : max(i.num("bb"), i.num("a")) / 100;
            var l = i.num("l");
            var k0 = Double(i.str("k0")) ?? 1;
            var ned = i.num("ned") / 1000;
            if (!((a >= 0.15) && (l > 0) && (ned > 0))) {
                return CalcResult.failure("Dimension ≥ 15 cm, hauteur et effort positifs requis.");
            }
            var l0 = k0 * l;
            var lambda = circ ? 4 * l0 / a : 12.0.squareRoot() * l0 / a;
            if (!(lambda <= 120)) {
                return CalcResult.failure($"Élancement λ = {(Fmt.n(lambda, 1))} > 120 : méthode forfaitaire non applicable.");
            }
            double alpha = default;
            if (circ) {
                alpha = lambda <= 60 ? 0.84 / (1 + pow(lambda / 52, 2)) : pow(27 / lambda, 1.24);
            } else {
                alpha = lambda <= 60 ? 0.86 / (1 + pow(lambda / 62, 2)) : pow(32 / lambda, 1.3);
            }
            var ac = circ ? Math.PI * a * a / 4 : a * bb;
            var cv = cnom(i.str("expo"));
            var phiT = diamSaisi(i.str("phit"));
            var asReq = 0.0;
            var kh = 1.0;
            var phiL = 12.0;
            var delta = 0.0;
            for (int _k = 0; _k < 6; _k++) {
                var dprime = (cv + phiT + phiL / 2) / 1000;
                delta = dprime / a;
                var rho = asReq / ac;
                if (a < 0.5) {
                    kh = circ ? (0.7 + 0.5 * a) * (1 - 8 * rho * delta) : (0.75 + 0.5 * a) * (1 - 6 * rho * delta);
                } else {
                    kh = 1;
                }
                asReq = max(0, (ned / (kh * alpha) - ac * fcd(c)) / fyd);
            }
            var aMin = max(0.10 * ned / fyd, 0.002 * ac) * 1e4;
            var aMax = 0.04 * ac * 1e4;
            var asCalc = asReq * 1e4;
            var asRet = max(asCalc, aMin);
            var nMin = circ ? 6 : 4;
            LitBarres? choix = default;
            foreach (var phi in diametresHA) {
                if (!(phi >= 8)) continue;
                var n = max(nMin, Int(ceil(asRet / aireBarre(phi) - 1e-9)));
                if (!circ && n % 2 == 1) {
                    n += 1;
                }
                if (n <= (circ ? 12 : 8)) {
                    choix = new LitBarres(n: n, phi: phi, aire: Double(n) * aireBarre(phi), unLit: true);
                    break;
                }
            }
            if (!((choix) is {} ch)) {
                return CalcResult.failure("Section d'acier excessive : agrandir le poteau.");
            }
            if (a < 0.5) {
                delta = (cv + phiT + ch.phi / 2) / 1000 / a;
                var rhoP = ch.aire * 1e-4 / ac;
                kh = circ ? (0.7 + 0.5 * a) * (1 - 8 * rhoP * delta) : (0.75 + 0.5 * a) * (1 - 6 * rhoP * delta);
            }
            var nrd = kh * alpha * (ac * fcd(c) + ch.aire * 1e-4 * fyd) * 1000;
            var phiTmin = max(6, ch.phi / 4);
            var st = min(20 * ch.phi, a * 1000, 400);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Armatures longitudinales", value: ch.libelle, unit: $"= {(Fmt.n(ch.aire, 2))} cm²", highlight: true), new KeyResult(label: "Effort résistant NRd", value: Fmt.n(nrd, 0), unit: "kN"), new KeyResult(label: "Élancement λ", value: Fmt.n(lambda, 1), unit: ""), new KeyResult(label: "Coefficient α", value: Fmt.n(alpha, 3), unit: ""), new KeyResult(label: "Cadres", value: $"HA {(Fmt.n(max(phiT, phiTmin), 0))} e ≤ {(Fmt.n(st / 10, 0))} cm", unit: ""), ];
            r.checks = [checkLE("NEd ≤ NRd", ned * 1000, nrd, unit: "kN", decimals: 0, warnAbove: 0.95), checkGE("As ≥ As,min = max(0,1 NEd/fyd ; 0,2 % Ac)", ch.aire, aMin, unit: "cm²", decimals: 2), checkLE("As ≤ As,max = 4 % Ac", ch.aire, aMax, unit: "cm²", decimals: 2), checkLE("Élancement λ (méthode forfaitaire)", lambda, 120, decimals: 1), checkGE("Diamètre des cadres ≥ max(6 ; øl/4)", phiT, phiTmin, unit: "mm", decimals: 0), checkLE("Enrobage d'axe d' ≤ min(0,3 h ; 100 mm)", delta * a * 1000, min(0.3 * a * 1000, 100), unit: "mm", decimals: 0), ];
            r.steps = [new Step(label: "Élancement", formula: circ ? "λ = 4 l0 / D" : "λ = √12 × l0 / a", substituted: $"l0 = {(Fmt.n(k0, 1))} × {(Fmt.n(l))} = {(Fmt.n(l0, 2))} m ; λ = {(circ ? "4" : "3,464")} × {(Fmt.n(l0, 2))} / {(Fmt.n(a, 2))}", result: $"λ = {(Fmt.n(lambda, 1))}"), new Step(label: "Coefficient de flambement", formula: circ ? "α = 0,84 / (1 + (λ/52)²) si λ ≤ 60 ; (27/λ)^1,24 sinon" : "α = 0,86 / (1 + (λ/62)²) si λ ≤ 60 ; (32/λ)^1,3 sinon", substituted: $"λ = {(Fmt.n(lambda, 1))}", result: $"α = {(Fmt.n(alpha, 3))}"), new Step(label: "Coefficient kh", formula: a < 0.5 ? (circ ? "kh = (0,7 + 0,5 D)(1 − 8 ρ δ)" : "kh = (0,75 + 0,5 h)(1 − 6 ρ δ)") : "kh = 1 (h ≥ 0,50 m)", substituted: $"δ = d'/h = {(Fmt.n(delta, 3))}", result: $"kh = {(Fmt.n(kh, 3))} ; ks = 1 (B500)"), new Step(label: "Section d'acier requise", formula: "As = [NEd / (kh ks α) − Ac fcd] / fyd", substituted: $"As = [{(Fmt.n(ned, 3))} / ({(Fmt.n(kh, 3))} × {(Fmt.n(alpha, 3))}) − {(Fmt.n(ac, 4))} × {(Fmt.n(fcd(c), 2))}] / {(Fmt.n(fyd, 1))}", result: $"As = {(Fmt.n(asCalc, 2))} cm² ; As,min = {(Fmt.n(aMin, 2))} cm² → {(ch.libelle)}"), new Step(label: "Effort résistant", formula: "NRd = kh ks α (Ac fcd + As fyd)", substituted: $"NRd = {(Fmt.n(kh, 3))} × {(Fmt.n(alpha, 3))} × ({(Fmt.n(ac, 4))} × {(Fmt.n(fcd(c), 2))} + {(Fmt.n(ch.aire * 1e-4, 6))} × {(Fmt.n(fyd, 1))})", result: $"NRd = {(Fmt.n(nrd, 0))} kN"), new Step(label: "Armatures transversales (§ 9.5.3)", formula: "øt ≥ max(6 mm ; øl/4) ; scl,max = min(20 øl ; a ; 400 mm)", substituted: $"øl = {(Fmt.n(ch.phi, 0))} mm", result: $"scl,max = {(Fmt.n(st, 0))} mm (× 0,6 près des extrémités et recouvrements)"), ];
            r.notes = ["Au moins une barre dans chaque angle (4 barres mini en rectangulaire, 6 en circulaire), ø ≥ 8 mm.", "Espacement des cadres réduit à 0,6 scl,max sur une hauteur égale à la plus grande dimension du poteau au-dessus et en dessous des poutres/dalles."];
            return r;
        }
    }
    public sealed class SemelleFondation : Calculator {
        public override string id => "beton.semelle";
        public override string title => "Semelle de fondation superficielle";
        public override Category category => Cat.beton;
        public override string summary => "Semelle isolée ou filante sous charge centrée : dimensions selon la contrainte du sol, hauteur et armatures par la méthode des bielles.";
        public override List<string> references => ["NF EN 1997-1 et NF P 94-261 (fondations superficielles, contrainte de calcul du sol)", "NF EN 1992-1-1 § 9.8.2 (semelles de poteaux et de voiles)", "Méthode des bielles (règle usuelle : (A − a)/4 ≤ d ≤ A − a), cf. DTU 13.12 et Recommandations professionnelles EC2", "NF EN 1992-1-1/NA France (γc = 1,5, γs = 1,15)", "NF EN 1990 § 6.4.3.2 (combinaisons ELU et ELS)"];
        public override List<string> limits => ["Charge centrée (pas de moment ni d'effort horizontal)", "Sol homogène, contrainte de calcul donnée par l'étude géotechnique", "Semelle rigide : d ≥ (A − a)/4, poinçonnement alors non dimensionnant", "Poids propre de la semelle et des terres au-dessus pris à 25 kN/m³ sur la hauteur h (sécuritaire)"];
        public override List<Field> fields => [Field.choice("type", "Type", [new Choice("iso", "Semelle isolée sous poteau"), new Choice("fil", "Semelle filante sous mur")], "iso", group: "Géométrie"), Field.number("a", "Poteau a (ou épaisseur du mur)", unit: "cm", 30, min: 10, max: 200, group: "Géométrie"), Field.number("bb", "Poteau b (semelle isolée)", unit: "cm", 30, min: 10, max: 200, group: "Géométrie"), Field.number("ng", "Charge permanente G", unit: "kN (ou kN/m)", 500, min: 0, group: "Charges", help: "Par mètre linéaire pour une semelle filante"), Field.number("nq", "Charge d'exploitation Q", unit: "kN (ou kN/m)", 200, min: 0, group: "Charges"), Field.choice("crit", "Critère de dimensionnement", [new Choice("els", "Contrainte admissible σ (ELS)"), new Choice("elu", "Contrainte de calcul qRd (ELU)")], "els", group: "Sol"), Field.number("sigma", "Contrainte du sol", unit: "MPa", 0.25, min: 0.02, max: 2, step: 0.01, group: "Sol"), Field.choice("classe", "Classe de béton", choixBeton, "C25/30", group: "Matériaux"), Field.number("cnom", "Enrobage cnom (béton coulé contre le sol : 50 mm conseillé)", unit: "mm", 50, min: 30, max: 100, group: "Matériaux", help: "EC2 § 4.4.1.3(4) : ≥ 40 mm sur béton de propreté, 75 mm au contact direct du sol"), ];
        public override CalcResult compute(Inputs i) {
            var iso = i.str("type") == "iso";
            var a = i.num("a") / 100;
            var bb = iso ? i.num("bb") / 100 : 1;
            var G = i.num("ng");
            var Q = i.num("nq");
            var sig = i.num("sigma") * 1000;
            if (!((a > 0) && (bb > 0) && (G + Q > 0) && (sig > 0))) {
                return CalcResult.failure("Dimensions, charges et contrainte doivent être positives.");
            }
            var elu = i.str("crit") == "elu";
            var cv = i.num("cnom");
            var A = 0.0;
            var B = 0.0;
            var h = 0.3;
            var d = 0.25;
            for (int _k = 0; _k < 8; _k++) {
                var pp_ = 25 * h;
                if (iso) {
                    var ratio = a / bb;
                    var nd = elu ? 1.35 * G + 1.5 * Q : G + Q;
                    var area = nd / max(sig - (elu ? 1.35 : 1) * pp_, 1);
                    B = (area / ratio).squareRoot();
                    A = ratio * B;
                    A = ceil(A * 20) / 20;
                    B = ceil(B * 20) / 20;
                } else {
                    var nd = elu ? 1.35 * G + 1.5 * Q : G + Q;
                    A = ceil(nd / max(sig - (elu ? 1.35 : 1) * pp_, 1) * 20) / 20;
                    B = 1;
                }
                var dmin = max((A - a) / 4, iso ? (B - bb) / 4 : 0, 0.15);
                d = ceil(dmin * 20) / 20;
                h = max(d + (cv + 10) / 1000, 0.20);
                h = ceil(h * 20) / 20;
                d = h - (cv + 10) / 1000;
            }
            if (!(sig - 25 * h > 0)) {
                return CalcResult.failure("Contrainte du sol trop faible vis-à-vis du poids propre de la semelle.");
            }
            var c = beton(i.str("classe"));
            var pp = 25 * h * A * B;
            var nu = 1.35 * (G + pp) + 1.5 * Q;
            var nser = G + pp + Q;
            var sigEls = nser / (A * B);
            var sigElu = nu / (A * B);
            var nuBielle = 1.35 * G + 1.5 * Q;
            var asA = nuBielle / 1000 * (A - a) / (8 * d * fyd) * 1e4;
            var asB = iso ? nuBielle / 1000 * (B - bb) / (8 * d * fyd) * 1e4 : asA / 4;
            LitBarres repartir(double asReq, double largeur) {
                foreach (var phi in diametresHA) {
                    if (!(phi >= (iso ? 10 : 8))) continue;
                    var n0 = Int(ceil(asReq / aireBarre(phi) - 1e-9));
                    var nEsp = Int(ceil((largeur - 2 * cv / 1000) / 0.25)) + 1;
                    var n = max(n0, nEsp, 3);
                    if ((largeur - 2 * cv / 1000) / Double(max(n - 1, 1)) >= 0.10 || phi >= 25) {
                        return new LitBarres(n: n, phi: phi, aire: Double(n) * aireBarre(phi), unLit: true);
                    }
                }
                return new LitBarres(n: 3, phi: 32, aire: 3 * aireBarre(32), unLit: false);
            }
            var litA = repartir(asA, largeur: B);
            var litB = repartir(asB, largeur: A);
            var sigLim = sig;
            var sigCalc = elu ? sigElu : sigEls;
            var r = new CalcResult();
            var dims = iso ? $"{(Fmt.n(A, 2))} × {(Fmt.n(B, 2))} × {(Fmt.n(h, 2))}" : $"{(Fmt.n(A, 2))} × {(Fmt.n(h, 2))}";
            r.keyResults = [new KeyResult(label: iso ? "Semelle A × B × h" : "Largeur × hauteur", value: dims, unit: "m", highlight: true), new KeyResult(label: iso ? "Nappe parallèle à A" : "Armatures transversales (par m)", value: litA.libelle, unit: $"= {(Fmt.n(litA.aire, 2))} cm²{(iso ? "" : "/m")}"), new KeyResult(label: iso ? "Nappe parallèle à B" : "Armatures de répartition", value: litB.libelle, unit: $"= {(Fmt.n(litB.aire, 2))} cm²{(iso ? "" : " (largeur totale)")}"), new KeyResult(label: "Hauteur utile d", value: Fmt.n(d * 100, 0), unit: "cm"), new KeyResult(label: $"Contrainte sous semelle ({(elu ? "ELU" : "ELS")})", value: Fmt.n(sigCalc / 1000, 3), unit: "MPa"), ];
            r.checks = [checkLE($"Contrainte appliquée au sol ({(elu ? "ELU" : "ELS")})", sigCalc / 1000, sigLim / 1000, unit: "MPa", decimals: 3, warnAbove: 0.98), checkGE("Rigidité : d ≥ (A − a)/4", d, (A - a) / 4, unit: "m", decimals: 3), checkLE("Bielles : d ≤ A − a", d, max(A - a, 0.15), unit: "m", decimals: 3), checkGE("Hauteur mini h ≥ 20 cm", h * 100, 20, unit: "cm", decimals: 0), checkGE("Section A", litA.aire, asA, unit: "cm²", decimals: 2), checkGE("Section B", litB.aire, asB, unit: "cm²", decimals: 2), ];
            r.steps = [new Step(label: "Surface portante", formula: iso ? "A × B ≥ N / (σ − 25 h),  A/B = a/b (homothétie)" : "A ≥ N / (σ − 25 h)", substituted: $"N = {(elu ? "1,35 G + 1,5 Q" : "G + Q")} = {(Fmt.n(elu ? 1.35 * G + 1.5 * Q : G + Q, 1))} ; σ = {(Fmt.n(sig, 0))} kPa ; h = {(Fmt.n(h, 2))} m", result: iso ? $"A = {(Fmt.n(A, 2))} m ; B = {(Fmt.n(B, 2))} m (arrondis à 5 cm)" : $"A = {(Fmt.n(A, 2))} m"), new Step(label: "Hauteur (méthode des bielles)", formula: "(A − a)/4 ≤ d ≤ A − a  ;  h = d + cnom + ø", substituted: $"(A − a)/4 = {(Fmt.n((A - a) / 4, 3))} m{(iso ? $" ; (B − b)/4 = {(Fmt.n((B - bb) / 4, 3))} m" : "")}", result: $"d = {(Fmt.n(d, 3))} m ; h = {(Fmt.n(h, 2))} m"), new Step(label: "Vérification de la contrainte", formula: elu ? "σu = [1,35 (G + Gsem) + 1,5 Q] / (A B)" : "σser = (G + Gsem + Q) / (A B)", substituted: $"Gsem = 25 × {(Fmt.n(A, 2))} × {(Fmt.n(B, 2))} × {(Fmt.n(h, 2))} = {(Fmt.n(pp, 1))} kN", result: $"σ = {(Fmt.n(sigCalc, 0))} kPa ≤ {(Fmt.n(sigLim, 0))} kPa"), new Step(label: "Armatures inférieures (bielles)", formula: "As,A = Nu (A − a) / (8 d fyd),  Nu = 1,35 G + 1,5 Q", substituted: $"As,A = {(Fmt.n(nuBielle / 1000, 4))} × {(Fmt.n(A - a, 2))} / (8 × {(Fmt.n(d, 3))} × {(Fmt.n(fyd, 1))})", result: $"As,A = {(Fmt.n(asA, 2))} cm²{(iso ? "" : "/m")} → {(litA.libelle)}"), new Step(label: iso ? "Armatures dans l'autre sens" : "Armatures de répartition", formula: iso ? "As,B = Nu (B − b) / (8 d fyd)" : "As,rép = As,A / 4 (par mètre de semelle)", substituted: "", result: $"As,B = {(Fmt.n(asB, 2))} cm² → {(litB.libelle)}"), ];
            r.notes = [$"Béton {(c.id)}, enrobage {(Fmt.n(cv, 0))} mm. Prévoir 5 cm de béton de propreté.", "Ancrer les barres par crochets d'extrémité si la longueur d'ancrage droite ls > A/4.", $"Valeurs ELU : Nu = {(Fmt.n(nu, 1))} ; ELS : Nser = {(Fmt.n(nser, 1))} (poids propre inclus)."];
            return r;
        }
    }
    public sealed class VoileBeton : Calculator {
        public override string id => "beton.voile";
        public override string title => "Voile en béton non ou faiblement armé";
        public override Category category => Cat.beton;
        public override string summary => "Résistance à la compression d'un voile en béton non armé (EC2 § 12) : excentricités, coefficient Φ et effort résistant NRd par mètre.";
        public override List<string> references => ["NF EN 1992-1-1 § 12.6.5.2 (6.10 → 12.10 : NRd = b hw fcd,pl Φ)", "NF EN 1992-1-1 § 12.3.1 (fcd,pl = αcc,pl fck / γc, αcc,pl = 0,8)", "NF EN 1992-1-1 § 12.6.5.1 (longueur efficace l0 = β lw)", "NF EN 1992-1-1 § 5.2 (imperfections : ei = l0/400)", "NF EN 1992-1-1/NA France ; NF DTU 23.1 (murs en béton banché)"];
        public override List<string> limits => ["Voile de bâtiment contreventé, charge répartie sur la longueur", "Élancement λ = l0/i ≤ 86 (l0/hw ≤ 25) pour un voile non armé (§ 12.6.5.1(5))", "Effets du second ordre couverts par la formule simplifiée de Φ", "Un voile « faiblement armé » (< As,min de § 9.6) est justifié comme non armé"];
        public override List<Field> fields => [Field.number("hw", "Épaisseur du voile hw", unit: "cm", 20, min: 10, max: 60, group: "Géométrie"), Field.number("lw", "Hauteur libre lw", unit: "m", 2.7, min: 0.5, max: 10, step: 0.05, group: "Géométrie"), Field.choice("beta", "Maintien des bords", [new Choice("1", "Tenu en tête et en pied (β = 1)"), new Choice("0.85", "Tenu en tête et pied, encastrement partiel (β = 0,85)"), new Choice("2", "Libre en tête (β = 2)")], "1", group: "Géométrie"), Field.number("e0", "Excentricité de 1er ordre e0", unit: "cm", 0, min: 0, max: 20, step: 0.5, group: "Charges", help: "Excentricité de la charge des planchers (ex. appui partiel)"), Field.number("ng", "Charge permanente G", unit: "kN/m", 300, min: 0, group: "Charges"), Field.number("nq", "Charge d'exploitation Q", unit: "kN/m", 100, min: 0, group: "Charges"), Field.choice("classe", "Classe de béton", choixBeton, "C25/30", group: "Matériaux"), ];
        public override CalcResult compute(Inputs i) {
            var c = beton(i.str("classe"));
            var hw = i.num("hw") / 100;
            var lw = i.num("lw");
            var beta = Double(i.str("beta")) ?? 1;
            if (!((hw > 0) && (lw > 0))) {
                return CalcResult.failure("Épaisseur et hauteur doivent être positives.");
            }
            var l0 = beta * lw;
            var ei = l0 / 400;
            var etot = i.num("e0") / 100 + ei;
            var ned = 1.35 * i.num("ng") + 1.5 * i.num("nq");
            var fcdpl = 0.8 * c.fck / gammaC;
            var r1 = 1 - 2 * etot / hw;
            if (!(r1 > 0)) {
                return CalcResult.failure("Excentricité totale ≥ hw/2 : le voile n'est plus comprimé sur toute sa section.");
            }
            var phi = min(1.14 * r1 - 0.02 * l0 / hw, r1);
            if (!(phi > 0)) {
                return CalcResult.failure("Coefficient Φ ≤ 0 : voile trop élancé, augmenter l'épaisseur.");
            }
            var nrd = 1.0 * hw * fcdpl * phi * 1000;
            var lambda = l0 * 12.0.squareRoot() / hw;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Effort résistant NRd", value: Fmt.n(nrd, 0), unit: "kN/m", highlight: true), new KeyResult(label: "Effort agissant NEd", value: Fmt.n(ned, 1), unit: "kN/m"), new KeyResult(label: "Coefficient Φ", value: Fmt.n(phi, 3), unit: ""), new KeyResult(label: "Taux de travail", value: Fmt.pct(100 * ned / nrd), unit: ""), ];
            r.checks = [checkLE("NEd ≤ NRd", ned, nrd, unit: "kN/m", decimals: 0, warnAbove: 0.95), checkLE("Élancement λ (non armé)", lambda, 86, decimals: 1), checkGE("Épaisseur mini (§ 12.9.1 : 12 cm coulé en place)", hw * 100, 12, unit: "cm", decimals: 0), ];
            r.steps = [new Step(label: "Charge ELU", formula: "NEd = 1,35 G + 1,5 Q", substituted: $"NEd = 1,35 × {(Fmt.n(i.num("ng")))} + 1,5 × {(Fmt.n(i.num("nq")))}", result: $"NEd = {(Fmt.n(ned, 1))} kN/m"), new Step(label: "Longueur efficace et élancement", formula: "l0 = β lw  ;  λ = √12 l0 / hw", substituted: $"l0 = {(Fmt.n(beta, 2))} × {(Fmt.n(lw))} = {(Fmt.n(l0, 2))} m", result: $"λ = {(Fmt.n(lambda, 1))}"), new Step(label: "Excentricité totale", formula: "etot = e0 + ei,  ei = l0/400", substituted: $"etot = {(Fmt.n(i.num("e0") / 100, 3))} + {(Fmt.n(ei, 4))}", result: $"etot = {(Fmt.n(etot * 100, 2))} cm"), new Step(label: "Coefficient Φ (12.11)", formula: "Φ = 1,14 (1 − 2 etot/hw) − 0,02 l0/hw ≤ 1 − 2 etot/hw", substituted: $"Φ = 1,14 × {(Fmt.n(r1, 4))} − 0,02 × {(Fmt.n(l0, 2))} / {(Fmt.n(hw, 2))}", result: $"Φ = {(Fmt.n(phi, 3))}"), new Step(label: "Résistance (12.10)", formula: "NRd = b hw fcd,pl Φ,  fcd,pl = 0,8 fck / γc", substituted: $"NRd = 1 × {(Fmt.n(hw, 2))} × {(Fmt.n(fcdpl, 2))} × {(Fmt.n(phi, 3))} (MN/m)", result: $"NRd = {(Fmt.n(nrd, 0))} kN/m"), ];
            r.notes = ["Prévoir les chaînages horizontaux et verticaux réglementaires (NF DTU 23.1, § 9.10 EC2).", $"Contrainte moyenne ELU : {(Fmt.n(ned / 1000 / hw, 2))} MPa pour fcd,pl = {(Fmt.n(fcdpl, 2))} MPa."];
            return r;
        }
    }
    public sealed class EscalierPaillasse : Calculator {
        public override string id => "beton.escalier-paillasse";
        public override string title => "Escalier béton à paillasse";
        public override Category category => Cat.beton;
        public override string summary => "Volée droite à paillasse porteuse sur deux appuis : charges projetées, moment, armatures par mètre de largeur et vérifications.";
        public override List<string> references => ["NF EN 1991-1-1 tableau 6.2 et NA France (escaliers : qk = 2,5 kN/m² en habitation)", "NF EN 1992-1-1 § 6.1 et § 9.3.1 (dalle : flexion et armatures minimales)", "NF EN 1992-1-1 § 6.2.2 (effort tranchant sans armatures)", "NF EN 1992-1-1 § 7.4.2 (élancement)", "NF EN 1992-1-1/NA France"];
        public override List<string> limits => ["Paillasse sur deux appuis simples (palier et dalle), sans palier intermédiaire porteur", "Portée de calcul mesurée en projection horizontale", "Marches en béton coulées avec la paillasse (25 kN/m³)", "Encastrements partiels sur appuis couverts par des chapeaux forfaitaires (0,25 As de travée, § 9.3.1.2(2))"];
        public override List<Field> fields => [Field.number("l", "Portée horizontale de la volée", unit: "m", 3.5, min: 0.5, max: 8, step: 0.05, group: "Géométrie"), Field.number("hm", "Hauteur de marche", unit: "cm", 17, min: 10, max: 25, step: 0.5, group: "Géométrie"), Field.number("gi", "Giron", unit: "cm", 28, min: 15, max: 40, step: 0.5, group: "Géométrie"), Field.number("e", "Épaisseur de paillasse (perpendiculaire)", unit: "cm", 16, min: 8, max: 40, group: "Géométrie"), Field.number("rev", "Revêtement + enduit sous face", unit: "kN/m²", 1.0, min: 0, step: 0.1, group: "Charges"), Field.number("q", "Charge d'exploitation Q", unit: "kN/m²", 2.5, min: 0, step: 0.5, group: "Charges"), Field.choice("classe", "Classe de béton", choixBeton, "C25/30", group: "Matériaux"), Field.choice("expo", "Classe d'exposition", choixExposition, "XC1", group: "Matériaux"), Field.choice("phi", "Diamètre présumé", choixDiametre, "10", group: "Matériaux"), ];
        public override CalcResult compute(Inputs i) {
            var c = beton(i.str("classe"));
            var L = i.num("l");
            var hm = i.num("hm") / 100;
            var gi = i.num("gi") / 100;
            var e = i.num("e") / 100;
            if (!((L > 0) && (hm > 0) && (gi > 0) && (e > 0))) {
                return CalcResult.failure("Dimensions positives requises.");
            }
            var alpha = atan(hm / gi);
            var cosA = cos(alpha);
            var cv = cnom(i.str("expo"));
            var phi = diamSaisi(i.str("phi"));
            var d = e - (cv + phi / 2) / 1000;
            if (!(d > 0.04)) {
                return CalcResult.failure("Épaisseur de paillasse insuffisante.");
            }
            var gPaillasse = 25 * e / cosA;
            var gMarches = 25 * hm / 2;
            var g = gPaillasse + gMarches + i.num("rev");
            var q = i.num("q");
            var pu = 1.35 * g + 1.5 * q;
            var m0 = pu * L * L / 8;
            var ved = pu * L / 2;
            var f = flexionSimple(m0 / 1000, b: 1, d: d, c);
            if (!(f.pivotOK)) {
                return CalcResult.failure("μu > 0,372 : paillasse trop mince.");
            }
            var aMin = asMin(c, b: 1, d: d);
            var asReq = max(f.asReq, aMin);
            var sMax = min(3 * e * 1000, 400);
            var np = nappeDalle(asReq, sMax: sMax);
            var nr = nappeDalle(0.2 * asReq, sMax: min(3.5 * e * 1000, 450));
            var asCh = max(0.25 * asReq, 0.5 * aMin);
            var nch = nappeDalle(asCh, sMax: sMax);
            var vrdc = vRdC(c, b: 1, d: d, rhoL: np.aire * 1e-4 / d);
            var lPente = L / cosA;
            var ld = L / d;
            var ldLim = min(elancementAdmissible(c, rho: asReq * 1e-4 / d, K: 1) * min(1.5, np.aire / asReq), 40);
            var blondel = 2 * hm * 100 + gi * 100;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Armatures principales (inférieures)", value: np.libelle, unit: $"= {(Fmt.n(np.aire, 2))} cm²/m", highlight: true), new KeyResult(label: "Armatures de répartition", value: nr.libelle, unit: $"= {(Fmt.n(nr.aire, 2))} cm²/m"), new KeyResult(label: "Chapeaux sur appuis", value: nch.libelle, unit: $"= {(Fmt.n(nch.aire, 2))} cm²/m"), new KeyResult(label: "Moment ELU M0", value: Fmt.n(m0, 2), unit: "kN·m/m"), new KeyResult(label: "Inclinaison", value: Fmt.n(alpha * 180 / Math.PI, 1), unit: "°"), new KeyResult(label: "Longueur rampante", value: Fmt.n(lPente, 2), unit: "m"), ];
            r.checks = [checkLE("Moment réduit μu", f.mu, 0.372, decimals: 3), checkGE("As ≥ As,min", np.aire, aMin, unit: "cm²/m", decimals: 2), checkLE("VEd ≤ VRd,c", ved, vrdc, unit: "kN/m", decimals: 1, warnAbove: 0.9), checkLE("Élancement l/d", ld, ldLim, decimals: 1, warnAbove: 0.9), new Check(label: "Confort (Blondel 2h + g)", computed: Fmt.u(blondel, "cm", 1), limit: "60 à 64 cm", status: (blondel >= 59.5 && blondel <= 64.5) ? Status.ok : Status.warning), ];
            r.steps = [new Step(label: "Inclinaison", formula: "α = arctan(h / g)", substituted: $"α = arctan({(Fmt.n(hm * 100, 1))} / {(Fmt.n(gi * 100, 1))})", result: $"α = {(Fmt.n(alpha * 180 / Math.PI, 1))}° ; cos α = {(Fmt.n(cosA, 3))}"), new Step(label: "Charges permanentes projetées", formula: "G = 25 e / cos α + 25 h/2 + revêtements", substituted: $"G = 25 × {(Fmt.n(e, 2))} / {(Fmt.n(cosA, 3))} + 25 × {(Fmt.n(hm, 3))}/2 + {(Fmt.n(i.num("rev")))}", result: $"G = {(Fmt.n(gPaillasse, 2))} + {(Fmt.n(gMarches, 2))} + {(Fmt.n(i.num("rev"), 2))} = {(Fmt.n(g, 2))} kN/m²"), new Step(label: "Charge ELU", formula: "pu = 1,35 G + 1,5 Q", substituted: $"pu = 1,35 × {(Fmt.n(g, 2))} + 1,5 × {(Fmt.n(q, 2))}", result: $"pu = {(Fmt.n(pu, 2))} kN/m²"), new Step(label: "Sollicitations (portée horizontale)", formula: "M0 = pu L² / 8  ;  VEd = pu L / 2", substituted: $"M0 = {(Fmt.n(pu, 2))} × {(Fmt.n(L))}² / 8", result: $"M0 = {(Fmt.n(m0, 2))} kN·m/m ; VEd = {(Fmt.n(ved, 1))} kN/m"), new Step(label: "Armatures", formula: "d = e − cnom − ø/2 ; μu = M0/(d² fcd) ; As = M0/(z fyd)", substituted: $"d = {(Fmt.n(d * 100, 1))} cm ; μu = {(Fmt.n(f.mu, 3))} ; z = {(Fmt.n(f.z, 3))} m", result: $"As = {(Fmt.n(f.asReq, 2))} cm²/m (min {(Fmt.n(aMin, 2))}) → {(np.libelle)}"), new Step(label: "Répartition et chapeaux", formula: "Ar ≥ 0,2 As ; chapeaux ≥ 0,25 As (encastrement partiel, § 9.3.1.2(2))", substituted: "", result: $"{(nr.libelle)} ; chapeaux {(nch.libelle)}"), ];
            r.notes = ["Les armatures principales suivent la pente de la paillasse ; prévoir les ancrages dans le palier et la dalle.", "Au pli bas (angle rentrant), ne pas faire suivre l'angle aux barres inférieures : les croiser et les ancrer de part et d'autre."];
            return r;
        }
    }
    public sealed class Linteau : Calculator {
        public override string id => "beton.linteau";
        public override string title => "Linteau béton armé sur baie";
        public override Category category => Cat.beton;
        public override string summary => "Linteau au-dessus d'une baie : charge triangulaire de décharge de la maçonnerie, charges de plancher éventuelles, moment et ferraillage.";
        public override List<string> references => ["NF EN 1992-1-1 § 6.1 et § 9.2.1.1 (flexion, armatures minimales)", "NF EN 1992-1-1 § 6.2 (effort tranchant)", "NF EN 1996-1-1 § 6.6 (effet d'arc dans la maçonnerie au-dessus d'une baie)", "NF DTU 20.1 P1-1 (appuis de linteaux : 20 cm minimum par rive)", "NF EN 1992-1-1/NA France ; NF EN 1991-1-1 (poids volumiques)"];
        public override List<string> limits => ["Linteau rectangulaire isostatique sur deux appuis en maçonnerie", "Décharge par effet d'arc admise si la maçonnerie au-dessus est continue sur une hauteur ≥ 0,5 L et sans baie proche", "Charge de plancher reprise intégralement si le plancher repose à moins de 0,5 L au-dessus du linteau", "Flexion simple, pas de torsion ; appuis supposés non déplaçables"];
        public override List<Field> fields => [Field.number("lbaie", "Largeur de baie (entre tableaux)", unit: "m", 1.6, min: 0.3, max: 6, step: 0.05, group: "Géométrie"), Field.number("appui", "Longueur d'appui de chaque côté", unit: "cm", 20, min: 5, max: 60, step: 5, group: "Géométrie"), Field.number("b", "Largeur du linteau b", unit: "cm", 20, min: 10, max: 60, step: 5, group: "Géométrie"), Field.number("h", "Hauteur du linteau h", unit: "cm", 20, min: 10, max: 80, step: 5, group: "Géométrie"), Field.number("hmac", "Hauteur de maçonnerie au-dessus", unit: "m", 2.0, min: 0, max: 6, step: 0.1, group: "Maçonnerie"), Field.number("poids", "Poids volumique de la maçonnerie", unit: "kN/m³", 14, min: 5, max: 25, step: 0.5, group: "Maçonnerie", help: "Blocs creux béton ≈ 14, brique creuse ≈ 10, béton plein ≈ 22"), Field.toggle("arc", "Tenir compte de l'effet d'arc (charge triangulaire à 60°)", true, group: "Maçonnerie"), Field.number("gplancher", "Charge permanente de plancher G", unit: "kN/m", 0, min: 0, step: 0.5, group: "Charges", help: "Réaction linéique si un plancher ou une poutre s'appuie au-dessus du linteau"), Field.number("qplancher", "Charge d'exploitation Q", unit: "kN/m", 0, min: 0, step: 0.5, group: "Charges"), Field.choice("classe", "Classe de béton", choixBeton, "C25/30", group: "Matériaux"), Field.choice("expo", "Classe d'exposition", choixExposition, "XC2", group: "Matériaux"), Field.choice("phil", "Diamètre des barres", choixDiametre, "10", group: "Matériaux"), Field.choice("phit", "Diamètre des cadres", choixDiametre, "6", group: "Matériaux"), ];
        public override CalcResult compute(Inputs i) {
            var c = beton(i.str("classe"));
            var lb = i.num("lbaie");
            var ap = i.num("appui") / 100;
            var b = i.num("b") / 100;
            var h = i.num("h") / 100;
            var hm = i.num("hmac");
            var gamma = i.num("poids");
            if (!((lb > 0) && (b > 0) && (h > 0))) {
                return CalcResult.failure("Dimensions positives requises.");
            }
            var cv = cnom(i.str("expo"));
            var phiL = diamSaisi(i.str("phil"));
            var phiT = diamSaisi(i.str("phit"));
            var d = h - (cv + phiT + phiL / 2) / 1000;
            if (!(d > 0.04)) {
                return CalcResult.failure("Hauteur de linteau insuffisante pour l'enrobage choisi.");
            }
            var leff = lb + 2 * min(h / 2, ap / 2);
            var gLinteau = 25 * b * h;
            var htTriangle = 0.866 * leff;
            var arc = i.@bool("arc") && hm >= htTriangle;
            var gMacTriangle = arc ? 4 * gamma * b * (leff * htTriangle / 2) / (3 * leff) : 0;
            var gMacTotale = arc ? gMacTriangle : gamma * b * hm;
            var gTot = gLinteau + gMacTotale + i.num("gplancher");
            var q = i.num("qplancher");
            var pu = 1.35 * gTot + 1.5 * q;
            var med = pu * leff * leff / 8;
            var ved = pu * leff / 2;
            var f = flexionSimple(med / 1000, b: b, d: d, c);
            if (!(f.pivotOK)) {
                return CalcResult.failure($"μu = {(Fmt.n(f.mu, 3))} > 0,372 : augmenter la hauteur du linteau.");
            }
            var aMin = asMin(c, b: b, d: d);
            var aMax = 0.04 * b * h * 1e4;
            var asReq = max(f.asReq, aMin);
            var lits = litsPossibles(asReq, b: i.num("b") * 10, c: cv, phiT: phiT).filter(a0 => a0.phi >= 10);
            if (!((lits.first()) is {} lit)) {
                return CalcResult.failure("Aucun lit d'armatures ne convient.");
            }
            var rhoL = lit.aire * 1e-4 / (b * d);
            var vrdc = vRdC(c, b: b, d: d, rhoL: rhoL);
            var vrdmax = vRdMax(c, b: b, z: 0.9 * d);
            var aswS = max(ved * 1000 / (0.9 * d * 1000 * fyd), 0.08 * c.fck.squareRoot() / fyk * i.num("b") * 10);
            var aireCadre = 2 * aireBarre(phiT) * 100;
            var sMax = min(0.75 * d * 1000, 600);
            var s = min(floor(min(aireCadre / max(aswS, 1e-9), sMax) / 5) * 5, sMax);
            var ldLim = min(elancementAdmissible(c, rho: asReq * 1e-4 / (b * d), K: 1) * min(1.5, lit.aire / asReq), 40);
            var ld = leff / d;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Armatures inférieures", value: lit.libelle, unit: $"= {(Fmt.n(lit.aire, 2))} cm²", highlight: true), new KeyResult(label: "Moment ELU MEd", value: Fmt.n(med, 2), unit: "kN·m"), new KeyResult(label: "Effort tranchant VEd", value: Fmt.n(ved, 1), unit: "kN"), new KeyResult(label: "Charge ELU pu", value: Fmt.n(pu, 2), unit: "kN/m"), new KeyResult(label: "Cadres", value: $"HA {(Fmt.n(phiT, 0))} tous les {(Fmt.n(s, 0))} mm", unit: ""), new KeyResult(label: "Portée utile leff", value: Fmt.n(leff, 2), unit: "m"), ];
            r.checks = [checkLE("Moment réduit μu", f.mu, 0.372, decimals: 3), checkGE("As ≥ As,min", lit.aire, aMin, unit: "cm²", decimals: 2), checkLE("As ≤ As,max", lit.aire, aMax, unit: "cm²", decimals: 2), checkLE("VEd ≤ VRd,max", ved, vrdmax, unit: "kN", decimals: 1, warnAbove: 0.9), checkLE("Élancement leff/d", ld, ldLim, decimals: 1, warnAbove: 0.9), checkGE("Longueur d'appui (NF DTU 20.1)", ap * 100, 20, unit: "cm", decimals: 0), checkGE("Hauteur de linteau usuelle h ≥ L/10", h * 100, lb * 10, unit: "cm", decimals: 0), ];
            r.steps = [new Step(label: "Portée utile", formula: "leff = Lbaie + 2 × min(h/2 ; appui/2)", substituted: $"leff = {(Fmt.n(lb, 2))} + 2 × min({(Fmt.n(h / 2, 3))} ; {(Fmt.n(ap / 2, 3))})", result: $"leff = {(Fmt.n(leff, 2))} m"), new Step(label: "Poids propre du linteau", formula: "g1 = 25 × b × h", substituted: $"g1 = 25 × {(Fmt.n(b, 2))} × {(Fmt.n(h, 2))}", result: $"g1 = {(Fmt.n(gLinteau, 2))} kN/m"), arc ? new Step(label: "Charge de maçonnerie — effet d'arc (60°)", formula: "triangle de hauteur ht = 0,866 leff ; W = γ b leff ht / 2 ; g2 = 4 W / (3 leff)", substituted: $"ht = 0,866 × {(Fmt.n(leff, 2))} = {(Fmt.n(htTriangle, 2))} m ; W = {(Fmt.n(gamma))} × {(Fmt.n(b, 2))} × {(Fmt.n(leff, 2))} × {(Fmt.n(htTriangle, 2))} / 2 = {(Fmt.n(gamma * b * leff * htTriangle / 2, 1))} kN", result: $"g2 = {(Fmt.n(gMacTotale, 2))} kN/m (uniforme équivalente, même moment)") : new Step(label: "Charge de maçonnerie — pas d'effet d'arc", formula: "g2 = γ × b × hmaçonnerie", substituted: $"g2 = {(Fmt.n(gamma))} × {(Fmt.n(b, 2))} × {(Fmt.n(hm, 2))}", result: $"g2 = {(Fmt.n(gMacTotale, 2))} kN/m"), new Step(label: "Charge ELU", formula: "pu = 1,35 (g1 + g2 + G) + 1,5 Q", substituted: $"pu = 1,35 × {(Fmt.n(gTot, 2))} + 1,5 × {(Fmt.n(q, 2))}", result: $"pu = {(Fmt.n(pu, 2))} kN/m"), new Step(label: "Sollicitations", formula: "MEd = pu leff² / 8  ;  VEd = pu leff / 2", substituted: $"MEd = {(Fmt.n(pu, 2))} × {(Fmt.n(leff, 2))}² / 8", result: $"MEd = {(Fmt.n(med, 2))} kN·m ; VEd = {(Fmt.n(ved, 1))} kN"), new Step(label: "Armatures de flexion", formula: "μu = MEd/(b d² fcd) ; α = 1,25(1−√(1−2μu)) ; z = d(1−0,4α) ; As = MEd/(z fyd)", substituted: $"d = {(Fmt.n(d * 100, 1))} cm ; μu = {(Fmt.n(f.mu, 3))} ; z = {(Fmt.n(f.z, 3))} m", result: $"As = {(Fmt.n(f.asReq, 2))} cm² (min {(Fmt.n(aMin, 2))}) → {(lit.libelle)}"), new Step(label: "Effort tranchant", formula: "VRd,c sans armatures ; sinon Asw/s = VEd/(0,9 d fywd)", substituted: $"VRd,c = {(Fmt.n(vrdc, 1))} kN", result: $"cadres HA {(Fmt.n(phiT, 0))} tous les {(Fmt.n(s, 0))} mm (Asw/s = {(Fmt.n(aswS * 10, 2))} cm²/m)"), ];
            r.notes = ["Prolonger les barres inférieures sur toute la longueur d'appui avec crochets ; 2 barres filantes minimum.", "NF DTU 20.1 : appui de 20 cm minimum de chaque côté de la baie."];
            if (i.@bool("arc") && !arc) {
                r.notes.append($"Effet d'arc demandé mais hauteur de maçonnerie ({(Fmt.n(hm, 2))} m) < 0,866 leff = {(Fmt.n(htTriangle, 2))} m : le poids total de la maçonnerie a été repris (calcul sécuritaire).");
            } else if (arc) {
                r.notes.append("Effet d'arc : la maçonnerie au-dessus doit être continue, sans baie dans le triangle de décharge, et chaînée.");
            }
            return r;
        }
    }
    public sealed class DescenteCharges : Calculator {
        public override string id => "beton.descente-charges";
        public override string title => "Descente de charges sur poteau ou mur";
        public override Category category => Cat.beton;
        public override string summary => "Cumul des charges de 1 à 5 niveaux sur un porteur vertical : surface d'influence, dégression des charges d'exploitation et combinaisons ELU/ELS au pied.";
        public override List<string> references => ["NF EN 1991-1-1 § 6.3.1.2 (charges d'exploitation des planchers) et tableau 6.2", "NF EN 1991-1-1/NA France § 6.3.1.2(11) : dégression αn = 0,5 + 1,36/n (catégorie A), 0,7 + 0,8/n (catégories B et F)", "NF EN 1991-1-1 tableau A.1 (poids volumiques) et § 6.3.1.2(8) (cloisons mobiles)", "NF EN 1990 § 6.4.3.2 : ELU 1,35 G + 1,5 Q ; ELS caractéristique G + Q", "NF EN 1991-1-3 (neige) et NF EN 1991-1-4 (vent) non traitées ici"];
        public override List<string> limits => ["Charges centrées, porteur vertical continu, surface d'influence constante par niveau", "Dégression appliquée aux niveaux de même catégorie (la toiture et les niveaux non dégressibles sont exclus)", "Pas de prise en compte de la neige, du vent ni des effets dynamiques", "Surface d'influence à estimer par l'utilisateur (demi-portées des poutres encadrantes)"];
        public static readonly int niveaux = 5;
        public override List<Field> fields { get {
                List<Field> f = [Field.number("surf", "Surface d'influence par niveau", unit: "m²", 20, min: 0.5, max: 200, step: 0.5, group: "Géométrie", help: "Produit des demi-portées des travées encadrant le porteur"), Field.number("n", "Nombre de niveaux portés", unit: "", 4, min: 1, max: 5, step: 1, group: "Géométrie"), Field.choice("cat", "Catégorie d'usage (dégression)", [new Choice("A", "A — habitation (αn = 0,5 + 1,36/n)"), new Choice("B", "B — bureaux (αn = 0,7 + 0,8/n)"), new Choice("aucune", "Autres catégories — pas de dégression")], "A", group: "Géométrie"), Field.number("gpoteau", "Poids propre du porteur par niveau", unit: "kN", 8, min: 0, step: 0.5, group: "Porteur", help: "Ex. poteau 25×25 sur 2,8 m : 25 × 0,0625 × 2,8 = 4,4 kN"), ];
                for (int k = 1; k <= niveaux; k++) {
                    var g = $"Niveau {(k)}" + (k == 1 ? " (le plus haut)" : "");
                    f.append(Field.number($"g{(k)}", $"G niveau {(k)}", unit: "kN/m²", k == 1 ? 6.5 : 6.0, min: 0, step: 0.1, group: g));
                    f.append(Field.number($"q{(k)}", $"Q niveau {(k)}", unit: "kN/m²", k == 1 ? 1.0 : 1.5, min: 0, step: 0.1, group: g));
                    f.append(Field.toggle($"deg{(k)}", "Niveau dégressible", k != 1, group: g));
                }
                return f;
        } }
        public override CalcResult compute(Inputs i) {
            var s = i.num("surf");
            var n = Int(min(max(i.num("n").rounded(), 1), Double(niveaux)));
            if (!(s > 0)) {
                return CalcResult.failure("La surface d'influence doit être positive.");
            }
            var cat = i.str("cat");
            var gpot = i.num("gpoteau");
            List<List<string>> rows = [];
            var gCum = 0.0;
            var qBrutCum = 0.0;
            var qPondCum = 0.0;
            var nDeg = 0;
            for (int k = 1; k <= n; k++) {
                var g = i.num($"g{(k)}") * s + gpot;
                var qk = i.num($"q{(k)}") * s;
                var deg = i.@bool($"deg{(k)}") && cat != "aucune";
                if (deg) {
                    nDeg += 1;
                }
                var alpha = 1.0;
                if (deg && nDeg > 2) {
                    alpha = cat == "A" ? 0.5 + 1.36 / Double(nDeg) : 0.7 + 0.8 / Double(nDeg);
                    alpha = min(alpha, 1);
                }
                gCum += g;
                qBrutCum += qk;
                var qDegCum = 0.0;
                var qNonDeg = 0.0;
                var cptDeg = 0;
                for (int j = 1; j <= k; j++) {
                    var qj = i.num($"q{(j)}") * s;
                    if (i.@bool($"deg{(j)}") && cat != "aucune") {
                        cptDeg += 1;
                        qDegCum += qj;
                    } else {
                        qNonDeg += qj;
                    }
                }
                var a = 1.0;
                if (cptDeg > 2) {
                    a = min(cat == "A" ? 0.5 + 1.36 / Double(cptDeg) : 0.7 + 0.8 / Double(cptDeg), 1);
                }
                qPondCum = qNonDeg + a * qDegCum;
                rows.append([$"{(k)}", Fmt.n(g, 1), Fmt.n(qk, 1), Fmt.n(gCum, 1), Fmt.n(qBrutCum, 1), Fmt.n(a, 3), Fmt.n(qPondCum, 1), Fmt.n(1.35 * gCum + 1.5 * qPondCum, 1), ]);
                _ = alpha;
            }
            var nu = 1.35 * gCum + 1.5 * qPondCum;
            var nser = gCum + qPondCum;
            var nuSansDeg = 1.35 * gCum + 1.5 * qBrutCum;
            var alphaFinal = qBrutCum > 0 ? qPondCum / qBrutCum : 1;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Effort ELU au pied NEd", value: Fmt.n(nu, 1), unit: "kN", highlight: true), new KeyResult(label: "Effort ELS caractéristique", value: Fmt.n(nser, 1), unit: "kN"), new KeyResult(label: "Total G cumulé", value: Fmt.n(gCum, 1), unit: "kN"), new KeyResult(label: "Total Q après dégression", value: Fmt.n(qPondCum, 1), unit: "kN"), new KeyResult(label: "Total Q sans dégression", value: Fmt.n(qBrutCum, 1), unit: "kN"), new KeyResult(label: "Coefficient de dégression global", value: Fmt.n(alphaFinal, 3), unit: ""), ];
            r.checks = [new Check(label: "Dégression appliquée (niveaux dégressibles > 2)", computed: $"{(nDeg)} niveau(x) dégressible(s)", limit: cat == "aucune" ? "catégorie non dégressible" : "n > 2 requis", status: (cat != "aucune" && nDeg > 2) ? Status.ok : Status.info), new Check(label: "Économie par rapport au calcul sans dégression", computed: Fmt.u(nuSansDeg - nu, "kN", 1), limit: Fmt.pct(100 * (1 - nu / max(nuSansDeg, 1e-9))), status: Status.info), ];
            r.steps = [new Step(label: "Charges par niveau", formula: "Gniv = g × S + Gporteur  ;  Qniv = q × S", substituted: $"S = {(Fmt.n(s))} m² ; Gporteur = {(Fmt.n(gpot, 1))} kN/niveau", result: "voir tableau de cumul"), new Step(label: "Dégression des charges d'exploitation (AN France)", formula: cat == "A" ? "αn = 0,5 + 1,36/n (n > 2)" : cat == "B" ? "αn = 0,7 + 0,8/n (n > 2)" : "pas de dégression", substituted: cat == "aucune" ? "" : $"n = {(nDeg)} niveaux dégressibles", result: cat == "aucune" ? "αn = 1" : $"αn = {(Fmt.n(min(cat == "A" ? 0.5 + 1.36 / Double(max(nDeg, 1)) : 0.7 + 0.8 / Double(max(nDeg, 1)), 1), 3))}{(nDeg > 2 ? "" : " (non applicable : n ≤ 2 → αn = 1)")}"), new Step(label: "Combinaison ELU", formula: "NEd = 1,35 ΣG + 1,5 αn ΣQ", substituted: $"NEd = 1,35 × {(Fmt.n(gCum, 1))} + 1,5 × {(Fmt.n(qPondCum, 1))}", result: $"NEd = {(Fmt.n(nu, 1))} kN"), new Step(label: "Combinaison ELS caractéristique", formula: "Nser = ΣG + αn ΣQ", substituted: $"Nser = {(Fmt.n(gCum, 1))} + {(Fmt.n(qPondCum, 1))}", result: $"Nser = {(Fmt.n(nser, 1))} kN"), ];
            r.tables = [new ResultTable(title: "Cumul niveau par niveau (du haut vers le bas)", headers: ["Niveau", "G (kN)", "Q (kN)", "ΣG (kN)", "ΣQ brut (kN)", "αn", "ΣQ pondéré (kN)", "NEd (kN)"], rows: rows, highlightRow: rows.count() - 1)];
            r.notes = [$"La charge du poteau/mur est ajoutée à chaque niveau ({(Fmt.n(gpot, 1))} kN par niveau).", "Reporter NEd au calculateur « Poteau en compression centrée » ou « Semelle de fondation ».", "Les niveaux non dégressibles (toiture-terrasse accessible, archives, catégories C à E) doivent être décochés."];
            return r;
        }
    }
    public sealed class FeuPoutre : Calculator {
        public override string id => "beton.feu-poutre";
        public override string title => "Résistance au feu d'une poutre (méthode tabulée)";
        public override Category category => Cat.beton;
        public override string summary => "Vérification d'une poutre béton armé au feu R30 à R240 par les tableaux de l'EC2-1-2 : largeur minimale bmin et distance d'axe a des armatures.";
        public override List<string> references => ["NF EN 1992-1-2 § 5.6.2 et tableau 5.5 (poutres sur appuis simples)", "NF EN 1992-1-2 tableau 5.6 (poutres continues)", "NF EN 1992-1-2 tableau 5.5, note : asd = a + 10 mm pour les barres d'angle des poutres à une seule nappe", "NF EN 1992-1-2/NA France", "Arrêté du 22 mars 2004 (résistance au feu des éléments de construction)"];
        public override List<string> limits => ["Méthode tabulée : béton de granulats siliceux, exposition sur trois faces", "Valide pour des poutres dont la largeur reste constante sur la hauteur utile (sinon b = bw à mi-hauteur)", "Tableau 5.6 (poutres continues) applicable si les règles de détail du § 5.6.3 sont respectées", "Ne remplace pas une vérification par le calcul (zones, isotherme 500 °C) dans les cas particuliers"];
        public static readonly List<(int r, List<(double b, double a)> comb, double bw)> t55 = [(30, [(80, 25), (120, 20), (160, 15), (200, 15)], 80), (60, [(120, 40), (160, 35), (200, 30), (300, 25)], 100), (90, [(150, 55), (200, 45), (300, 40), (400, 35)], 110), (120, [(200, 65), (240, 60), (300, 55), (500, 50)], 130), (180, [(240, 80), (300, 70), (400, 65), (600, 60)], 150), (240, [(280, 90), (350, 80), (500, 75), (700, 70)], 170), ];
        public static readonly List<(int r, List<(double b, double a)> comb, double bw)> t56 = [(30, [(80, 15), (160, 12)], 80), (60, [(120, 25), (200, 12)], 100), (90, [(150, 35), (250, 25)], 110), (120, [(200, 45), (300, 35), (450, 35), (500, 30)], 130), (180, [(240, 60), (400, 50), (550, 50), (600, 40)], 150), (240, [(280, 75), (500, 60), (650, 60), (700, 50)], 170), ];
        public override List<Field> fields => [Field.choice("r", "Degré de résistance au feu exigé", [new Choice("30", "R30"), new Choice("60", "R60"), new Choice("90", "R90"), new Choice("120", "R120"), new Choice("180", "R180"), new Choice("240", "R240")], "60", group: "Exigence"), Field.choice("statique", "Fonctionnement", [new Choice("iso", "Sur appuis simples (tableau 5.5)"), new Choice("continu", "Continue (tableau 5.6)")], "iso", group: "Exigence"), Field.number("b", "Largeur de la poutre b", unit: "mm", 200, min: 60, max: 1500, step: 10, group: "Section"), Field.number("bw", "Largeur d'âme bw (si poutre en I/T)", unit: "mm", 200, min: 60, max: 1500, step: 10, group: "Section"), Field.number("h", "Hauteur h", unit: "mm", 450, min: 100, max: 2000, step: 10, group: "Section"), Field.number("cnom", "Enrobage nominal cnom", unit: "mm", 25, min: 10, max: 80, step: 5, group: "Section"), Field.choice("phil", "Diamètre des barres tendues", choixDiametre, "16", group: "Section"), Field.choice("phit", "Diamètre des cadres", choixDiametre, "8", group: "Section"), Field.toggle("unelit", "Une seule nappe d'armatures inférieures", true, group: "Section"), ];
        public override CalcResult compute(Inputs i) {
            var rExig = Int(i.str("r")) ?? 60;
            var continu = i.str("statique") == "continu";
            var table = continu ? t56 : t55;
            if (!((table.firstV(a0 => a0.r == rExig)) is {} ligne)) {
                return CalcResult.failure("Degré de résistance au feu non tabulé.");
            }
            var b = i.num("b");
            var bw = min(i.num("bw"), i.num("b"));
            var h = i.num("h");
            var cv = i.num("cnom");
            var phiL = diamSaisi(i.str("phil"));
            var phiT = diamSaisi(i.str("phit"));
            if (!((b > 0) && (h > 0))) {
                return CalcResult.failure("Dimensions positives requises.");
            }
            var a = cv + phiT + phiL / 2;
            var aLat = a;
            (double b, double a)? retenue = null;
            foreach (var comb in ligne.comb) {
                if (!(b >= comb.b)) continue;
                if (retenue == null || comb.a < retenue.Value.a) {
                    retenue = comb;
                }
            }
            var bminAbs = ligne.comb.map((a0 => a0.b)).minV() ?? 0;
            var aRequis = retenue?.a ?? (ligne.comb.firstV()?.a ?? 0);
            var col4 = ligne.comb.count() > 2 ? ligne.comb [2].b : 0;
            var majAngle = !continu && i.@bool("unelit") && b < col4;
            var asdReq = aRequis + (majAngle ? 10 : 0);
            List<List<string>> rows = [];
            int? hl = default;
            foreach (var (k, comb) in ligne.comb.enumerated()) {
                var ok = b >= comb.b;
                if (((retenue) is {} ret) && (abs(ret.b - comb.b) < 0.5)) {
                    hl = k;
                }
                rows.append([Fmt.n(comb.b, 0), Fmt.n(comb.a, 0), ok ? "b ≥ bmin" : "b insuffisant"]);
            }
            var r = new CalcResult();
            var conforme = retenue != null && a >= aRequis && bw >= ligne.bw && aLat >= asdReq;
            r.keyResults = [new KeyResult(label: $"Conclusion R{(rExig)}", value: conforme ? "Section vérifiée" : "Section à corriger", unit: "", highlight: true), new KeyResult(label: "Distance d'axe requise a", value: Fmt.n(aRequis, 0), unit: "mm"), new KeyResult(label: "Distance d'axe réelle", value: Fmt.n(a, 1), unit: "mm"), new KeyResult(label: "Largeur minimale bmin (combinaison retenue)", value: Fmt.n(retenue?.b ?? bminAbs, 0), unit: "mm"), new KeyResult(label: "Largeur d'âme minimale bw,min", value: Fmt.n(ligne.bw, 0), unit: "mm"), ];
            r.checks = [checkGE($"Largeur b ≥ bmin (tableau {(continu ? "5.6" : "5.5")})", b, retenue?.b ?? bminAbs, unit: "mm", decimals: 0), checkGE("Distance d'axe a ≥ a,requis", a, aRequis, unit: "mm", decimals: 1), checkGE("Largeur d'âme bw ≥ bw,min", bw, ligne.bw, unit: "mm", decimals: 0), checkGE("Distance d'axe latérale des barres d'angle asd", aLat, asdReq, unit: "mm", decimals: 1), ];
            r.steps = [new Step(label: "Distance d'axe réelle", formula: "a = cnom + øcadre + øl / 2", substituted: $"a = {(Fmt.n(cv, 0))} + {(Fmt.n(phiT, 0))} + {(Fmt.n(phiL, 0))}/2", result: $"a = {(Fmt.n(a, 1))} mm ; asd requis = {(Fmt.n(asdReq, 0))} mm{(majAngle ? " (a + 10 mm, une seule nappe)" : "")}"), new Step(label: $"Lecture du tableau {(continu ? "5.6 (poutres continues)" : "5.5 (poutres sur appuis simples)")}", formula: $"R{(rExig)} : combinaisons (bmin ; a) et bw,min", substituted: ligne.comb.map(a0 => $"({(Fmt.n(a0.b, 0))} ; {(Fmt.n(a0.a, 0))})").joined(" "), result: $"combinaison retenue : bmin = {(Fmt.n(retenue?.b ?? bminAbs, 0))} mm, a = {(Fmt.n(aRequis, 0))} mm"), new Step(label: "Conclusion", formula: "b ≥ bmin et a ≥ a,requis et bw ≥ bw,min", substituted: $"b = {(Fmt.n(b, 0))} mm ; a = {(Fmt.n(a, 1))} mm ; bw = {(Fmt.n(bw, 0))} mm", result: conforme ? $"Section conforme R{(rExig)}" : "Section non conforme : augmenter b, l'enrobage ou le nombre de barres"), ];
            r.tables = [new ResultTable(title: $"Tableau {(continu ? "5.6" : "5.5")} — R{(rExig)}", headers: ["bmin (mm)", "a (mm)", "Statut vis-à-vis de b"], rows: rows, highlightRow: hl)];
            r.notes = ["Granulats siliceux, exposition sur trois faces (face supérieure protégée par la dalle).", "L'enrobage au feu se mesure à l'axe des aciers, à ne pas confondre avec cnom (EC2-1-1 § 4.4).", "Pour une poutre continue, les règles de redistribution du § 5.6.3 (chapeaux prolongés) doivent être respectées."];
            if (!conforme) {
                r.notes.append("Solutions : élargir la poutre, augmenter l'enrobage des aciers inférieurs, ou justifier par le calcul (§ 4.2 / annexe B).");
            }
            return r;
        }
    }
}
