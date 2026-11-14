// Porté depuis Sources/CalculLibre/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace CalculLibre.Core;

public static partial class AcierBoisModules
{
    public static List<Calculator> all => [new PoutreAcier(), new OmbrierePV(), new GardeCorps(), new PanneBois(), new SolivageBois(), new TerrasseBois(), new FlexionBois()];
    public static readonly double abE = 210000.0;
    public static readonly double abG = 81000.0;
    public static readonly double abGammaM0 = 1.0, abGammaM1 = 1.0;
    public static double abInterp(double x, List<double> xs, List<double> ys) {
        if (!(!xs.isEmpty() && (xs.count() == ys.count()))) {
            return 0;
        }
        if (x <= xs [0]) {
            return ys [0];
        }
        for (int k = 1; k < xs.count(); k++) {
            if (!(x <= xs [k])) continue;
            var t = (x - xs [k - 1]) / (xs [k] - xs [k - 1]);
            return ys [k - 1] + t * (ys [k] - ys [k - 1]);
        }
        return ys [ys.count() - 1];
    }
    public sealed class Profil {
        public string nom;
        public double h;
        public double b;
        public double tw;
        public double tf;
        public double r;
        public double A;
        public double G;
        public double Iy;
        public double Wel;
        public double Wpl;
        public double Iz;
        public double It;
        public double Iw;
        public Profil(string nom, double h, double b, double tw, double tf, double r, double A, double G, double Iy, double Wel, double Wpl, double Iz, double It, double Iw) {
            this.nom = nom;
            this.h = h;
            this.b = b;
            this.tw = tw;
            this.tf = tf;
            this.r = r;
            this.A = A;
            this.G = G;
            this.Iy = Iy;
            this.Wel = Wel;
            this.Wpl = Wpl;
            this.Iz = Iz;
            this.It = It;
            this.Iw = Iw;
        }
        public int classe(double fy) {
            var eps = (235 / fy).squareRoot();
            var cf = (b - tw - 2 * r) / 2 / tf;
            var cw = (h - 2 * tf - 2 * r) / tw;
            var clF = cf <= 9 * eps ? 1 : (cf <= 10 * eps ? 2 : (cf <= 14 * eps ? 3 : 4));
            var clW = cw <= 72 * eps ? 1 : (cw <= 83 * eps ? 2 : (cw <= 124 * eps ? 3 : 4));
            return max(clF, clW);
        }
        public double w(double fy) {
            return classe(fy: fy) <= 2 ? Wpl : Wel;
        }
        public double av => max(A * 100 - 2 * b * tf + (tw + 2 * r) * tf, (h - 2 * tf) * tw) / 100;
        public double mcr(double L) {
            var Lm = L * 1000;
            var EIz = abE * Iz * 1e4;
            var GIt = abG * It * 1e4;
            var zg = h / 2;
            var c1 = 1.13;
            var c2 = 0.45;
            var p = Math.PI * Math.PI * EIz / (Lm * Lm);
            var racine = (Iw * 1e6 / (Iz * 1e4) + GIt / p + pow(c2 * zg, 2)).squareRoot();
            return c1 * p * (racine - c2 * zg) / 1e6;
        }
        public (double chi, double lambda, double mcr, string courbe) chiLT(double L, double fy) {
            var m = mcr(L: L);
            var lam = (w(fy: fy) * fy / 1000 / max(m, 1e-9)).squareRoot();
            var (alpha, courbe) = h / b <= 2 ? (0.21, "a") : (0.34, "b");
            var phi = 0.5 * (1 + alpha * (lam - 0.2) + lam * lam);
            var chi = min(1, 1 / (phi + (max(phi * phi - lam * lam, 0)).squareRoot()));
            return (lam <= 0.2 ? 1 : chi, lam, m, courbe);
        }
    }
    public static readonly List<Profil> profilsIPE = [new Profil(nom: "IPE 80", h: 80, b: 46, tw: 3.8, tf: 5.2, r: 5, A: 7.64, G: 6.0, Iy: 80.1, Wel: 20.0, Wpl: 23.2, Iz: 8.49, It: 0.70, Iw: 118), new Profil(nom: "IPE 100", h: 100, b: 55, tw: 4.1, tf: 5.7, r: 7, A: 10.3, G: 8.1, Iy: 171, Wel: 34.2, Wpl: 39.4, Iz: 15.9, It: 1.20, Iw: 351), new Profil(nom: "IPE 120", h: 120, b: 64, tw: 4.4, tf: 6.3, r: 7, A: 13.2, G: 10.4, Iy: 318, Wel: 53.0, Wpl: 60.7, Iz: 27.7, It: 1.74, Iw: 890), new Profil(nom: "IPE 140", h: 140, b: 73, tw: 4.7, tf: 6.9, r: 7, A: 16.4, G: 12.9, Iy: 541, Wel: 77.3, Wpl: 88.3, Iz: 44.9, It: 2.45, Iw: 1980), new Profil(nom: "IPE 160", h: 160, b: 82, tw: 5.0, tf: 7.4, r: 9, A: 20.1, G: 15.8, Iy: 869, Wel: 109, Wpl: 124, Iz: 68.3, It: 3.60, Iw: 3960), new Profil(nom: "IPE 180", h: 180, b: 91, tw: 5.3, tf: 8.0, r: 9, A: 23.9, G: 18.8, Iy: 1317, Wel: 146, Wpl: 166, Iz: 101, It: 4.79, Iw: 7430), new Profil(nom: "IPE 200", h: 200, b: 100, tw: 5.6, tf: 8.5, r: 12, A: 28.5, G: 22.4, Iy: 1943, Wel: 194, Wpl: 221, Iz: 142, It: 6.98, Iw: 12990), new Profil(nom: "IPE 220", h: 220, b: 110, tw: 5.9, tf: 9.2, r: 12, A: 33.4, G: 26.2, Iy: 2772, Wel: 252, Wpl: 285, Iz: 205, It: 9.07, Iw: 22670), new Profil(nom: "IPE 240", h: 240, b: 120, tw: 6.2, tf: 9.8, r: 15, A: 39.1, G: 30.7, Iy: 3892, Wel: 324, Wpl: 367, Iz: 284, It: 12.9, Iw: 37390), new Profil(nom: "IPE 270", h: 270, b: 135, tw: 6.6, tf: 10.2, r: 15, A: 45.9, G: 36.1, Iy: 5790, Wel: 429, Wpl: 484, Iz: 420, It: 15.9, Iw: 70580), new Profil(nom: "IPE 300", h: 300, b: 150, tw: 7.1, tf: 10.7, r: 15, A: 53.8, G: 42.2, Iy: 8356, Wel: 557, Wpl: 628, Iz: 604, It: 20.1, Iw: 125900), new Profil(nom: "IPE 330", h: 330, b: 160, tw: 7.5, tf: 11.5, r: 18, A: 62.6, G: 49.1, Iy: 11770, Wel: 713, Wpl: 804, Iz: 788, It: 28.2, Iw: 199100), new Profil(nom: "IPE 360", h: 360, b: 170, tw: 8.0, tf: 12.7, r: 18, A: 72.7, G: 57.1, Iy: 16270, Wel: 904, Wpl: 1019, Iz: 1043, It: 37.3, Iw: 313600), new Profil(nom: "IPE 400", h: 400, b: 180, tw: 8.6, tf: 13.5, r: 21, A: 84.5, G: 66.3, Iy: 23130, Wel: 1156, Wpl: 1307, Iz: 1318, It: 51.1, Iw: 490000), new Profil(nom: "IPE 450", h: 450, b: 190, tw: 9.4, tf: 14.6, r: 21, A: 98.8, G: 77.6, Iy: 33740, Wel: 1500, Wpl: 1702, Iz: 1676, It: 66.9, Iw: 791000), new Profil(nom: "IPE 500", h: 500, b: 200, tw: 10.2, tf: 16.0, r: 21, A: 116, G: 90.7, Iy: 48200, Wel: 1928, Wpl: 2194, Iz: 2142, It: 89.3, Iw: 1249000), new Profil(nom: "IPE 550", h: 550, b: 210, tw: 11.1, tf: 17.2, r: 24, A: 134, G: 106, Iy: 67120, Wel: 2441, Wpl: 2787, Iz: 2668, It: 123, Iw: 1884000), new Profil(nom: "IPE 600", h: 600, b: 220, tw: 12.0, tf: 19.0, r: 24, A: 156, G: 122, Iy: 92080, Wel: 3069, Wpl: 3512, Iz: 3387, It: 165, Iw: 2846000), ];
    public static readonly List<Profil> profilsHEA = [new Profil(nom: "HEA 100", h: 96, b: 100, tw: 5, tf: 8, r: 12, A: 21.2, G: 16.7, Iy: 349, Wel: 72.8, Wpl: 83.0, Iz: 134, It: 5.24, Iw: 2580), new Profil(nom: "HEA 120", h: 114, b: 120, tw: 5, tf: 8, r: 12, A: 25.3, G: 19.9, Iy: 606, Wel: 106, Wpl: 119, Iz: 231, It: 5.99, Iw: 6470), new Profil(nom: "HEA 140", h: 133, b: 140, tw: 5.5, tf: 8.5, r: 12, A: 31.4, G: 24.7, Iy: 1033, Wel: 155, Wpl: 173, Iz: 389, It: 8.13, Iw: 15060), new Profil(nom: "HEA 160", h: 152, b: 160, tw: 6, tf: 9, r: 15, A: 38.8, G: 30.4, Iy: 1673, Wel: 220, Wpl: 245, Iz: 616, It: 12.2, Iw: 31410), new Profil(nom: "HEA 180", h: 171, b: 180, tw: 6, tf: 9.5, r: 15, A: 45.3, G: 35.5, Iy: 2510, Wel: 294, Wpl: 325, Iz: 925, It: 14.8, Iw: 60210), new Profil(nom: "HEA 200", h: 190, b: 200, tw: 6.5, tf: 10, r: 18, A: 53.8, G: 42.3, Iy: 3692, Wel: 389, Wpl: 430, Iz: 1336, It: 21.0, Iw: 108000), new Profil(nom: "HEA 220", h: 210, b: 220, tw: 7, tf: 11, r: 18, A: 64.3, G: 50.5, Iy: 5410, Wel: 515, Wpl: 568, Iz: 1955, It: 28.5, Iw: 193300), new Profil(nom: "HEA 240", h: 230, b: 240, tw: 7.5, tf: 12, r: 21, A: 76.8, G: 60.3, Iy: 7763, Wel: 675, Wpl: 745, Iz: 2769, It: 41.6, Iw: 328500), new Profil(nom: "HEA 260", h: 250, b: 260, tw: 7.5, tf: 12.5, r: 24, A: 86.8, G: 68.2, Iy: 10450, Wel: 836, Wpl: 920, Iz: 3668, It: 52.4, Iw: 516400), new Profil(nom: "HEA 280", h: 270, b: 280, tw: 8, tf: 13, r: 24, A: 97.3, G: 76.4, Iy: 13670, Wel: 1013, Wpl: 1112, Iz: 4763, It: 62.1, Iw: 785400), new Profil(nom: "HEA 300", h: 290, b: 300, tw: 8.5, tf: 14, r: 27, A: 112.5, G: 88.3, Iy: 18260, Wel: 1260, Wpl: 1383, Iz: 6310, It: 85.2, Iw: 1200000), new Profil(nom: "HEA 320", h: 310, b: 300, tw: 9, tf: 15.5, r: 27, A: 124.4, G: 97.6, Iy: 22930, Wel: 1479, Wpl: 1628, Iz: 6985, It: 108, Iw: 1512000), new Profil(nom: "HEA 340", h: 330, b: 300, tw: 9.5, tf: 16.5, r: 27, A: 133.5, G: 105, Iy: 27690, Wel: 1678, Wpl: 1850, Iz: 7436, It: 127, Iw: 1824000), new Profil(nom: "HEA 360", h: 350, b: 300, tw: 10, tf: 17.5, r: 27, A: 142.8, G: 112, Iy: 33090, Wel: 1891, Wpl: 2088, Iz: 7887, It: 149, Iw: 2177000), new Profil(nom: "HEA 400", h: 390, b: 300, tw: 11, tf: 19, r: 27, A: 159.0, G: 125, Iy: 45070, Wel: 2311, Wpl: 2562, Iz: 8564, It: 189, Iw: 2942000), new Profil(nom: "HEA 450", h: 440, b: 300, tw: 11.5, tf: 21, r: 27, A: 178.0, G: 140, Iy: 63720, Wel: 2896, Wpl: 3216, Iz: 9465, It: 244, Iw: 4148000), new Profil(nom: "HEA 500", h: 490, b: 300, tw: 12, tf: 23, r: 27, A: 197.5, G: 155, Iy: 86970, Wel: 3550, Wpl: 3949, Iz: 10370, It: 309, Iw: 5643000), ];
    public static readonly List<Profil> tousProfils = [.. profilsIPE, .. profilsHEA];
    public static readonly List<Choice> choixNuances = [new Choice("235", "S235"), new Choice("275", "S275"), new Choice("355", "S355")];
    public sealed class PoutreAcier : Calculator {
        public override string id => "ab.poutre-acier";
        public override string title => "Poutre acier IPE / HEA";
        public override Category category => Cat.acierBois;
        public override string summary => "Poutre acier isostatique sous charge répartie : flexion, cisaillement, déversement et flèches, avec choix automatique du profil.";
        public override List<string> references => ["NF EN 1993-1-1 et AN France : § 6.2.5 (flexion), § 6.2.6 (cisaillement), § 6.3.2 (déversement), § 7.2 (flèches)", "NF EN 1990 : combinaisons ELU 1,35 G + 1,5 Q et ELS caractéristiques", "Profilés : EN 10365, caractéristiques des catalogues de producteurs"];
        public override List<string> limits => ["Poutre bi-appuyée de section constante, charge uniformément répartie", "Déversement : moment critique avec C1 = 1,13 et charge sur la semelle supérieure (méthode générale, courbe a ou b)", "Flèches limitées à L/250 (totale) et L/300 (variable), planchers courants — à adapter (toitures L/200)", "Interaction flexion-cisaillement non prise en compte (valable si VEd ≤ 0,5 Vpl,Rd, vérifié)"];
        public override List<Field> fields => [Field.number("L", "Portée L", unit: "m", 6, min: 0.5, step: 0.25, group: "Poutre"), Field.choice("nuance", "Nuance d'acier", choixNuances, "275", group: "Poutre"), Field.choice("famille", "Famille (choix automatique)", [new Choice("IPE", "IPE"), new Choice("HEA", "HEA")], "IPE", group: "Poutre"), Field.choice("profil", "Profil", [new Choice("auto", "Automatique : le plus léger conforme"), .. tousProfils.map(a0 => new Choice(a0.nom, a0.nom))], "auto", group: "Poutre"), Field.number("g", "Charge permanente G (hors poids propre)", unit: "kN/m", 3, min: 0, step: 0.5, group: "Charges"), Field.number("q", "Charge d'exploitation Q", unit: "kN/m", 5, min: 0, step: 0.5, group: "Charges"), Field.toggle("maintenue", "Semelle comprimée maintenue (pas de déversement)", true, group: "Stabilité"), Field.number("lLT", "Longueur entre maintiens latéraux", unit: "m", 6, min: 0.1, step: 0.25, group: "Stabilité"), ];
        public override CalcResult compute(Inputs i) {
            var L = i.num("L");
            var G = i.num("g");
            var Q = i.num("q");
            var fy = Double(i.str("nuance")) ?? 275;
            var maint = i.@bool("maintenue");
            var lLT = min(i.num("lLT"), L);
            if (!((L > 0) && (G >= 0) && (Q >= 0) && (G + Q > 0) && (lLT > 0))) {
                return CalcResult.failure("Portée et charges doivent être positives.");
            }
            var limTot = L * 1000.0 / 250;
            var limQ = L * 1000.0 / 300;
            (double med, double ved, double mrd, double vrd, double chi, double lam, double mcr, double wTot, double wQ, int cl, string courbe, double gTot) verifier(Profil p) {
                var gTot = G + p.G * 9.81 / 1000;
                var qu = 1.35 * gTot + 1.5 * Q;
                var med = qu * L * L / 8;
                var ved = qu * L / 2;
                var cl = p.classe(fy: fy);
                var mrd = p.w(fy: fy) * fy / abGammaM0 / 1000;
                var chi = 1.0;
                var lam = 0.0;
                var mcr = 0.0;
                var courbe = "-";
                if (!maint) {
                    (chi, lam, mcr, courbe) = p.chiLT(L: lLT, fy: fy);
                    mrd = chi * p.w(fy: fy) * fy / abGammaM1 / 1000;
                }
                var vrd = p.av * 100 * fy / 3.0.squareRoot() / abGammaM0 / 1000;
                var EI = abE * p.Iy * 1e4;
                var Lmm = L * 1000;
                var wTot = 5 * (gTot + Q) * pow(Lmm, 4) / (384 * EI);
                var wQ = 5 * Q * pow(Lmm, 4) / (384 * EI);
                return (med, ved, mrd, vrd, chi, lam, mcr, wTot, wQ, cl, courbe, gTot);
            }
            bool conforme(Profil p) {
                var v = verifier(p);
                return v.cl <= 3 && v.med <= v.mrd && v.ved <= 0.5 * v.vrd && v.wTot <= limTot && v.wQ <= limQ;
            }
            var famille = i.str("famille") == "HEA" ? profilsHEA : profilsIPE;
            var auto = i.str("profil") == "auto";
            if (!((auto ? famille.first(conforme) : tousProfils.first(a0 => a0.nom == i.str("profil"))) is {} p)) {
                return CalcResult.failure($"Aucun profil {(i.str("famille"))} du catalogue ne convient : changer de famille, de nuance ou ajouter des appuis.");
            }
            var v = verifier(p);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Profil", value: p.nom, unit: $"{(i.choiceLabel("nuance"))} — {(Fmt.n(p.G, 1))} kg/m", highlight: true), new KeyResult(label: "Taux de travail en flexion", value: Fmt.n(v.med / v.mrd * 100, 0), unit: "%"), new KeyResult(label: "Moment ELU MEd", value: Fmt.n(v.med, 1), unit: "kN·m"), new KeyResult(label: "Effort tranchant ELU VEd", value: Fmt.n(v.ved, 1), unit: "kN"), new KeyResult(label: "Flèche totale", value: Fmt.n(v.wTot, 1), unit: "mm"), new KeyResult(label: "Réaction d'appui ELS / ELU", value: $"{(Fmt.n((v.gTot + Q) * L / 2, 1))} / {(Fmt.n(v.ved, 1))}", unit: "kN"), ];
            r.checks = [checkLE(maint ? "Flexion MEd ≤ Mc,Rd" : "Flexion avec déversement MEd ≤ Mb,Rd", v.med, v.mrd, unit: "kN·m", decimals: 1), checkLE("Cisaillement VEd ≤ Vpl,Rd", v.ved, v.vrd, unit: "kN", decimals: 1), checkLE("Interaction M-V négligeable : VEd ≤ 0,5 Vpl,Rd", v.ved, 0.5 * v.vrd, unit: "kN", decimals: 1), checkLE("Flèche totale ≤ L/250", v.wTot, limTot, unit: "mm", decimals: 1), checkLE("Flèche sous Q ≤ L/300", v.wQ, limQ, unit: "mm", decimals: 1), new Check(label: "Classe de section", computed: $"Classe {(v.cl)}", limit: "≤ 3", status: v.cl <= 3 ? Status.ok : Status.fail), ];
            r.steps = [new Step(label: "Charge ELU", formula: "qu = 1,35 (G + pp) + 1,5 Q", substituted: $"qu = 1,35 × ({(Fmt.n(G))} + {(Fmt.n(p.G * 9.81 / 1000, 2))}) + 1,5 × {(Fmt.n(Q))}", result: $"qu = {(Fmt.n(1.35 * v.gTot + 1.5 * Q, 2))} kN/m"), new Step(label: "Sollicitations", formula: "MEd = qu L² / 8 ; VEd = qu L / 2", substituted: $"L = {(Fmt.n(L))} m", result: $"MEd = {(Fmt.n(v.med, 1))} kN·m ; VEd = {(Fmt.n(v.ved, 1))} kN"), new Step(label: $"Résistance en flexion (classe {(v.cl)})", formula: maint ? "Mc,Rd = W × fy / γM0" : "Mb,Rd = χLT × W × fy / γM1", substituted: $"W = {(Fmt.n(p.w(fy: fy), 0))} cm³ ; fy = {(Fmt.n(fy, 0))} MPa" + (maint ? "" : $" ; χLT = {(Fmt.n(v.chi, 3))}"), result: $"{(Fmt.n(v.mrd, 1))} kN·m"), new Step(label: "Résistance au cisaillement", formula: "Vpl,Rd = Av × fy / (√3 × γM0)", substituted: $"Av = {(Fmt.n(p.av, 2))} cm²", result: $"Vpl,Rd = {(Fmt.n(v.vrd, 1))} kN"), new Step(label: "Flèche", formula: "w = 5 q L⁴ / (384 E Iy)", substituted: $"q = {(Fmt.n(v.gTot + Q, 2))} kN/m ; Iy = {(Fmt.n(p.Iy, 0))} cm⁴", result: $"w = {(Fmt.n(v.wTot, 1))} mm (sous Q : {(Fmt.n(v.wQ, 1))} mm)"), ];
            if (!maint) {
                r.steps.insert(new Step(label: $"Déversement (courbe {(v.courbe)})", formula: "Mcr = C1 π²EIz/L² [√(Iw/Iz + L²GIt/(π²EIz) + (C2 zg)²) − C2 zg] ; λLT = √(W fy / Mcr)", substituted: $"L = {(Fmt.n(lLT))} m ; Mcr = {(Fmt.n(v.mcr, 1))} kN·m", result: $"λLT = {(Fmt.n(v.lam, 3))} → χLT = {(Fmt.n(v.chi, 3))}"), at: 2);
            }
            var tableProfils = famille;
            int? hl = default;
            r.tables = [new ResultTable(title: $"Profils {(i.str("famille"))} — taux de travail", headers: ["Profil", "kg/m", "Flexion", "Flèche / limite", "Statut"], rows: tableProfils.enumerated().compactMap(kq_ => { var (k, q) = kq_; var w = verifier(q); if (q.nom == p.nom) { hl = k; } return new[] { q.nom, Fmt.n(q.G, 1), Fmt.pct(w.med / w.mrd * 100, 0), Fmt.pct(w.wTot / limTot * 100, 0), conforme(q) ? "Conforme" : "Non conforme" }.ToList(); }), highlightRow: null)];
            r.tables [0].highlightRow = hl;
            r.figures = [Fig.beam(span: $"L = {(Fmt.n(L))} m", load: $"qu = {(Fmt.n(1.35 * v.gTot + 1.5 * Q, 2))} kN/m (ELU)", moment: $"MEd = {(Fmt.n(v.med, 1))} kN·m", shear: $"VEd = {(Fmt.n(v.ved, 1))} kN", deflection: $"flèche {(Fmt.n(v.wTot, 1))} mm", section: new Fig.Section.i(name: p.nom, h: p.h, b: p.b, tw: p.tw, tf: p.tf))];
            r.notes = ["Poids propre du profil inclus dans G.", "Vérifier aussi les appuis (écrasement de l'âme) et les assemblages."];
            return r;
        }
    }
    public static readonly List<(string id, double sk, string lettre)> neigeRegions = [("A1", 0.45, "A"), ("A2", 0.45, "A"), ("B1", 0.55, "B"), ("B2", 0.55, "B"), ("C1", 0.65, "C"), ("C2", 0.65, "C"), ("D", 0.90, "D"), ("E", 1.40, "E"), ];
    public static double deltaNeige(double alt, bool regionE) {
        if (alt <= 200) {
            return 0;
        }
        if (regionE) {
            if (alt <= 500) {
                return 0.15 * alt / 100 - 0.30;
            }
            if (alt <= 1000) {
                return 0.35 * alt / 100 - 1.30;
            }
            return 0.70 * min(alt, 2000) / 100 - 4.80;
        }
        if (alt <= 500) {
            return alt / 1000 - 0.20;
        }
        if (alt <= 1000) {
            return 1.5 * alt / 1000 - 0.45;
        }
        return 3.5 * min(alt, 2000) / 1000 - 2.45;
    }
    public static double sk(string region, double alt) {
        var r = neigeRegions.firstV(a0 => a0.id == region) ?? neigeRegions [1];
        return r.sk + deltaNeige(alt, regionE: r.lettre == "E");
    }
    public static double mu1(double pente) {
        if (pente <= 30) {
            return 0.8;
        }
        if (pente < 60) {
            return 0.8 * (60 - pente) / 30;
        }
        return 0;
    }
    public static readonly List<Choice> choixNeige = neigeRegions.map(a0 => new Choice(a0.id, $"Région {(a0.id)} — sk = {(Fmt.n(a0.sk, 2))} kN/m²"));
    public static readonly List<(string id, string label, double z0, double zmin)> abTerrains = [("0", "0 — mer, lac", 0.005, 1), ("II", "II — rase campagne", 0.05, 2), ("IIIa", "IIIa — bocage, campagne avec haies", 0.2, 5), ("IIIb", "IIIb — zone industrielle, urbaine dispersée", 0.5, 9), ("IV", "IV — zone urbaine dense", 1.0, 15), ];
    public static double abQp(double z, double vb, string terrain) {
        var t = abTerrains.firstV(a0 => a0.id == terrain) ?? abTerrains [2];
        var ze = max(z, t.zmin);
        var kr = 0.19 * pow(t.z0 / 0.05, 0.07);
        var vm = kr * log(ze / t.z0) * vb;
        var iv = 1 / log(ze / t.z0);
        return (1 + 7 * iv) * 0.5 * 1.225 * vm * vm / 1000;
    }
    public sealed class OmbrierePV : Calculator {
        public override string id => "ab.ombriere-pv";
        public override string title => "Ombrière photovoltaïque de parking";
        public override Category category => Cat.acierBois;
        public override string summary => "Prédimensionnement d'un portique d'ombrière à poteau unique et poutre en console, sous neige et vent.";
        public override List<string> references => ["NF EN 1991-1-3 et AN France (neige : régions, altitude, μ1)", "NF EN 1991-1-4 et AN France § 7.3 (toitures isolées à un versant, coefficients de force cf, φ = 0)", "NF EN 1993-1-1 (résistance des sections, flambement § 6.3.1)", "NF EN 1990 (combinaisons ELU)"];
        public override List<string> limits => ["Prédimensionnement : poteau encastré en pied, console encastrée en tête, efforts par portique selon l'entraxe", "Ombrière vide en dessous (φ = 0) ; véhicules stationnés → majoration à étudier", "Interaction N-M simplifiée N/(χ Npl) + M/Mpl ≤ 1, sans déversement ; assemblages, platine et fondations non vérifiés", "Flèche en bout de console limitée à L/150 (indicatif)"];
        public override List<Field> fields => [Field.number("hp", "Hauteur du poteau", unit: "m", 3, min: 1, step: 0.1, group: "Géométrie"), Field.number("lc", "Porte-à-faux de la console", unit: "m", 5, min: 0.5, step: 0.25, group: "Géométrie"), Field.number("e", "Entraxe des portiques", unit: "m", 5, min: 0.5, step: 0.25, group: "Géométrie"), Field.number("pente", "Pente des panneaux", unit: "°", 7, min: 0, max: 30, step: 1, group: "Géométrie"), Field.number("g", "Poids panneaux + pannes", unit: "kN/m²", 0.2, min: 0, step: 0.05, group: "Charges"), Field.choice("neige", "Région de neige", choixNeige, "A2", group: "Charges"), Field.number("alt", "Altitude", unit: "m", 100, min: 0, max: 2000, step: 50, group: "Charges"), Field.choice("vent", "Région de vent", [new Choice("1", "Région 1 — 22 m/s"), new Choice("2", "Région 2 — 24 m/s"), new Choice("3", "Région 3 — 26 m/s"), new Choice("4", "Région 4 — 28 m/s")], "2", group: "Charges"), Field.choice("terrain", "Catégorie de terrain", abTerrains.map(a0 => new Choice(a0.id, a0.label)), "IIIa", group: "Charges"), Field.choice("nuance", "Nuance d'acier", choixNuances, "275", group: "Acier"), ];
        public override CalcResult compute(Inputs i) {
            var hp = i.num("hp");
            var lc = i.num("lc");
            var e = i.num("e");
            var pente = i.num("pente");
            var g = i.num("g");
            var fy = Double(i.str("nuance")) ?? 275;
            if (!((hp > 0) && (lc > 0) && (e > 0) && (g >= 0))) {
                return CalcResult.failure("Dimensions et charges doivent être positives.");
            }
            Dictionary<string, double> vents = new() { ["1"] = 22, ["2"] = 24, ["3"] = 26, ["4"] = 28 };
            double vb = vents.getV(i.str("vent")) ?? 24;
            var skv = sk(i.str("neige"), alt: i.num("alt"));
            var s = mu1(pente) * skv;
            var ztop = hp + lc * sin(pente * Math.PI / 180);
            var qp = abQp(z: ztop, vb: vb, terrain: i.str("terrain"));
            List<double> alphas = [0, 5, 10, 15, 20, 25, 30];
            var cfPlus = abInterp(pente, alphas, [0.2, 0.4, 0.5, 0.7, 0.8, 1.0, 1.2]);
            var cfMoins = abInterp(pente, alphas, [- 0.5, - 0.7, - 0.9, - 1.0, - 1.1, - 1.3, - 1.4]);
            var wPlus = cfPlus * qp;
            var wMoins = cfMoins * qp;
            var cosA = cos(pente * Math.PI / 180);
            var pDown = max(1.35 * g + 1.5 * s + 1.5 * 0.6 * wPlus, 1.35 * g + 1.5 * wPlus + 1.5 * 0.5 * s);
            var pUp = 1.0 * g + 1.5 * wMoins;
            var pDownS = g + s;
            double momentConsole(double p, double pp, double f) {
                return (p * e + f * pp) * lc * lc / 2;
            }
            (double med, double mrd, double fl, bool ok) verifPoutre(Profil pr) {
                var pp = pr.G * 9.81 / 1000;
                var med = max(momentConsole(pDown, pp: pp, f: 1.35), abs(momentConsole(pUp, pp: pp, f: 1.0)));
                var mrd = pr.w(fy: fy) * fy / abGammaM0 / 1000;
                var q = (pDownS * e + pp) / cosA;
                var fl = q * pow(lc * 1000, 4) / (8 * abE * pr.Iy * 1e4);
                return (med, mrd, fl, med <= mrd && fl <= lc * 1000.0 / 150 && pr.classe(fy: fy) <= 3);
            }
            if (!((profilsIPE.first(a0 => verifPoutre(a0).ok)) is {} poutre)) {
                return CalcResult.failure("Aucun IPE ne convient pour la console : réduire le porte-à-faux ou l'entraxe.");
            }
            var vp = verifPoutre(poutre);
            var ppPoutre = poutre.G * 9.81 / 1000;
            var ned = 1.35 * g * e * lc + 1.5 * s * e * lc + 1.35 * ppPoutre * lc;
            var medPot = vp.med;
            (double taux, double chi, bool ok) verifPoteau(Profil pr) {
                var npl = pr.A * 100 * fy / 1000;
                var lcr = 2 * hp * 1000;
                var iy = (pr.Iy / pr.A).squareRoot() * 10;
                var lam = lcr / iy / (93.9 * (235 / fy).squareRoot());
                var alpha = pr.h / pr.b > 1.2 ? 0.21 : 0.34;
                var phi = 0.5 * (1 + alpha * (lam - 0.2) + lam * lam);
                var chi = min(1, 1 / (phi + max(phi * phi - lam * lam, 0).squareRoot()));
                var mrd = pr.w(fy: fy) * fy / 1000;
                var taux = ned / (chi * npl) + medPot / mrd;
                return (taux, chi, taux <= 1 && pr.classe(fy: fy) <= 3);
            }
            if (!((profilsHEA.first(a0 => verifPoteau(a0).ok)) is {} poteau)) {
                return CalcResult.failure("Aucun HEA du catalogue ne convient pour le poteau.");
            }
            var vpo = verifPoteau(poteau);
            var surface = e * lc;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Poteau", value: poteau.nom, unit: $"{(i.choiceLabel("nuance"))} — taux {(Fmt.n(vpo.taux * 100, 0))} %", highlight: true), new KeyResult(label: "Poutre console", value: poutre.nom, unit: $"taux {(Fmt.n(vp.med / vp.mrd * 100, 0))} %", highlight: true), new KeyResult(label: "Charge de neige s", value: Fmt.n(s, 2), unit: "kN/m²"), new KeyResult(label: "Pression de pointe qp", value: Fmt.n(qp, 2), unit: "kN/m²"), new KeyResult(label: "Moment d'encastrement ELU", value: Fmt.n(vp.med, 1), unit: "kN·m"), new KeyResult(label: "Surface couverte par portique", value: Fmt.n(surface, 1), unit: "m²"), ];
            r.checks = [checkLE("Console : MEd ≤ Mc,Rd", vp.med, vp.mrd, unit: "kN·m", decimals: 1), checkLE("Console : flèche ≤ L/150", vp.fl, lc * 1000.0 / 150, unit: "mm", decimals: 0), checkLE("Poteau : N/(χ Npl) + M/Mpl", vpo.taux, 1, decimals: 2), ];
            if (pUp < 0) {
                r.notes.append($"Soulèvement au vent : charge nette {(Fmt.n(pUp, 2))} kN/m² ; le massif doit reprendre un moment de {(Fmt.n(abs(momentConsole(pUp, pp: ppPoutre, f: 1)), 1))} kN·m vers le haut.");
            }
            r.steps = [new Step(label: "Neige", formula: "s = μ1 × (sk + Δs)", substituted: $"s = {(Fmt.n(mu1(pente), 2))} × {(Fmt.n(skv, 2))}", result: $"s = {(Fmt.n(s, 2))} kN/m²"), new Step(label: "Vent", formula: "w = cf × qp(z)", substituted: $"z = {(Fmt.n(ztop, 2))} m ; qp = {(Fmt.n(qp, 3))} kN/m² ; cf = +{(Fmt.n(cfPlus, 2))} / {(Fmt.n(cfMoins, 2))}", result: $"w = +{(Fmt.n(wPlus, 2))} / {(Fmt.n(wMoins, 2))} kN/m²"), new Step(label: "Charge ELU descendante", formula: "max(1,35G + 1,5S + 0,9W+ ; 1,35G + 1,5W+ + 0,75S)", substituted: $"G = {(Fmt.n(g, 2))} ; S = {(Fmt.n(s, 2))} ; W+ = {(Fmt.n(wPlus, 2))}", result: $"p = {(Fmt.n(pDown, 2))} kN/m² ; soulèvement G + 1,5W− = {(Fmt.n(pUp, 2))} kN/m²"), new Step(label: "Moment d'encastrement de la console", formula: "MEd = (p × e + 1,35 pp) × Lc² / 2", substituted: $"MEd = ({(Fmt.n(pDown, 2))} × {(Fmt.n(e))} + 1,35 × {(Fmt.n(ppPoutre, 2))}) × {(Fmt.n(lc))}² / 2", result: $"MEd = {(Fmt.n(vp.med, 1))} kN·m"), new Step(label: $"Poteau (Lcr = 2 H, χ = {(Fmt.n(vpo.chi, 3))})", formula: "NEd / (χ Npl,Rd) + MEd / Mpl,Rd ≤ 1", substituted: $"NEd = {(Fmt.n(ned, 1))} kN ; MEd = {(Fmt.n(medPot, 1))} kN·m", result: $"{(Fmt.n(vpo.taux, 2))}"), ];
            r.notes.append($"Puissance PV indicative par portique : {(Fmt.n(surface * 0.21, 1))} kWc (≈ 210 Wc/m²).");
            return r;
        }
    }
    public static readonly List<(string id, string label, double q)> gcCharges = [("A", "Logement (cat. A) — 0,6 kN/m", 0.6), ("B", "Bureaux, ERP, locaux publics (cat. B, C1–C4, D) — 1,0 kN/m", 1.0), ("C5", "Lieux de foule (cat. C5) — 3,0 kN/m", 3.0), ];
    public sealed class GardeCorps : Calculator {
        public override string id => "ab.garde-corps";
        public override string title => "Garde-corps métallique";
        public override Category category => Cat.acierBois;
        public override string summary => "Vérification d'un montant de garde-corps encastré en pied sous l'effort horizontal réglementaire sur la main courante.";
        public override List<string> references => ["NF EN 1991-1-1 et AN France tableau 6.12(F) (charges horizontales sur garde-corps)", "NF P 01-012 (dimensions des garde-corps : hauteur ≥ 1,00 m, 0,80 m si épaisseur ≥ 0,50 m)", "NF P 01-013 (essais des garde-corps)", "NF EN 1993-1-1 (résistance élastique des sections)"];
        public override List<string> limits => ["Montant console encastré en pied, effort appliqué en tête (hauteur de la main courante)", "Flèche en tête limitée à H/50 sous charge de service : critère indicatif, les essais NF P 01-013 restent la référence", "Fixations et support (dalle, nez de dalle) non vérifiés : effort et moment fournis pour leur dimensionnement"];
        public override List<Field> fields => [Field.number("h", "Hauteur de la main courante", unit: "m", 1.0, min: 0.5, step: 0.05, group: "Géométrie"), Field.number("e", "Entraxe des montants", unit: "m", 1.0, min: 0.1, step: 0.05, group: "Géométrie"), Field.choice("usage", "Usage", gcCharges.map(a0 => new Choice(a0.id, a0.label)), "A", group: "Charges"), Field.choice("section", "Section du montant", [new Choice("carre", "Tube carré"), new Choice("rond", "Tube rond"), new Choice("plat", "Plat (fléchi sur l'épaisseur)")], "carre", group: "Montant"), Field.number("a", "Côté / diamètre / largeur", unit: "mm", 40, min: 5, step: 1, group: "Montant"), Field.number("t", "Épaisseur", unit: "mm", 3, min: 0.5, step: 0.5, group: "Montant"), Field.choice("nuance", "Nuance d'acier", choixNuances, "235", group: "Montant"), ];
        public override CalcResult compute(Inputs i) {
            var H = i.num("h") * 1000;
            var e = i.num("e");
            var a = i.num("a");
            var t = i.num("t");
            var fy = Double(i.str("nuance")) ?? 235;
            var ch = gcCharges.firstV(a0 => a0.id == i.str("usage")) ?? gcCharges [0];
            if (!((H > 0) && (e > 0) && (a > 0) && (t > 0))) {
                return CalcResult.failure("Dimensions positives requises.");
            }
            double I = default;
            double W = default;
            string desc = default;
            switch (i.str("section")) {
              case "rond":
                if (!(2 * t < a)) {
                    return CalcResult.failure("L'épaisseur doit être inférieure au rayon.");
                }
                I = Math.PI * (pow(a, 4) - pow(a - 2 * t, 4)) / 64;
                W = I / (a / 2);
                desc = $"tube Ø {(Fmt.n(a))} × {(Fmt.n(t))}";
                break;
              case "plat":
                I = a * pow(t, 3) / 12;
                W = a * t * t / 6;
                desc = $"plat {(Fmt.n(a))} × {(Fmt.n(t))}";
                break;
              default:
                if (!(2 * t < a)) {
                    return CalcResult.failure("L'épaisseur doit être inférieure au demi-côté.");
                }
                I = (pow(a, 4) - pow(a - 2 * t, 4)) / 12;
                W = I / (a / 2);
                desc = $"tube □ {(Fmt.n(a))} × {(Fmt.n(t))}";
                break;
            }
            var F = ch.q * e;
            var Mser = F * H / 1000;
            var Med = 1.5 * Mser;
            var sigma = Med * 1e6 / W;
            var fl = F * 1000 * pow(H, 3) / (3 * abE * I);
            var flLim = H / 50;
            var hOK = H >= 1000;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Taux de travail du montant", value: Fmt.n(sigma / fy * 100, 0), unit: "%", highlight: true), new KeyResult(label: "Effort horizontal par montant", value: Fmt.n(F, 2), unit: "kN"), new KeyResult(label: "Moment en pied ELU", value: Fmt.n(Med, 2), unit: "kN·m"), new KeyResult(label: "Contrainte σ", value: Fmt.n(sigma, 0), unit: "MPa"), new KeyResult(label: "Flèche en tête (service)", value: Fmt.n(fl, 1), unit: "mm"), ];
            r.checks = [checkLE("Contrainte σ ≤ fy / γM0", sigma, fy, unit: "MPa", decimals: 0, warnAbove: 0.9), checkLE("Flèche en tête ≤ H/50 (indicatif)", fl, flLim, unit: "mm", decimals: 1), new Check(label: "Hauteur de protection (NF P 01-012)", computed: Fmt.u(H / 1000, "m", 2), limit: "≥ 1,00 m (0,80 m si allège ≥ 0,50 m d'épaisseur)", status: hOK ? Status.ok : Status.warning), ];
            r.steps = [new Step(label: "Effort par montant", formula: "F = q × e", substituted: $"F = {(Fmt.n(ch.q, 1))} × {(Fmt.n(e))}", result: $"F = {(Fmt.n(F, 2))} kN"), new Step(label: "Moment ELU en pied", formula: "MEd = 1,5 × F × H", substituted: $"MEd = 1,5 × {(Fmt.n(F, 2))} × {(Fmt.n(H / 1000, 2))}", result: $"MEd = {(Fmt.n(Med, 3))} kN·m"), new Step(label: $"Caractéristiques ({(desc)})", formula: "I ; Wel = I / v", substituted: "", result: $"I = {(Fmt.n(I / 1e4, 2))} cm⁴ ; Wel = {(Fmt.n(W / 1000, 2))} cm³"), new Step(label: "Contrainte", formula: "σ = MEd / Wel", substituted: $"σ = {(Fmt.n(Med * 1e6, 0))} / {(Fmt.n(W, 0))}", result: $"σ = {(Fmt.n(sigma, 0))} MPa"), new Step(label: "Flèche en tête", formula: "f = F H³ / (3 E I)", substituted: $"f = {(Fmt.n(F * 1000, 0))} × {(Fmt.n(H, 0))}³ / (3 × 210 000 × {(Fmt.n(I, 0))})", result: $"f = {(Fmt.n(fl, 1))} mm"), ];
            r.notes = [$"Efforts à reprendre par la fixation (ELU) : V = {(Fmt.n(1.5 * F, 2))} kN, M = {(Fmt.n(Med, 2))} kN·m.", "Vides entre éléments : ≤ 0,11 m (barreaudage vertical) selon NF P 01-012."];
            return r;
        }
    }
    public sealed class BoisClasse {
        public string id;
        public double fmk;
        public double fvk;
        public double e0;
        public double rhok;
        public double rhom;
        public bool lamelle;
        public BoisClasse(string id, double fmk, double fvk, double e0, double rhok, double rhom, bool lamelle) {
            this.id = id;
            this.fmk = fmk;
            this.fvk = fvk;
            this.e0 = e0;
            this.rhok = rhok;
            this.rhom = rhom;
            this.lamelle = lamelle;
        }
    }
    public static readonly List<BoisClasse> boisClasses = [new BoisClasse(id: "C18", fmk: 18, fvk: 3.4, e0: 9000, rhok: 320, rhom: 380, lamelle: false), new BoisClasse(id: "C24", fmk: 24, fvk: 4.0, e0: 11000, rhok: 350, rhom: 420, lamelle: false), new BoisClasse(id: "C30", fmk: 30, fvk: 4.0, e0: 12000, rhok: 380, rhom: 460, lamelle: false), new BoisClasse(id: "GL24h", fmk: 24, fvk: 3.5, e0: 11500, rhok: 385, rhom: 420, lamelle: true), new BoisClasse(id: "GL28h", fmk: 28, fvk: 3.5, e0: 12600, rhok: 425, rhom: 460, lamelle: true), new BoisClasse(id: "GL32h", fmk: 32, fvk: 3.5, e0: 14200, rhok: 440, rhom: 490, lamelle: true), ];
    public static readonly List<Choice> choixBois = boisClasses.map(a0 => new Choice(a0.id, a0.id));
    public static BoisClasse bois(string id) {
        return boisClasses.first(a0 => a0.id == id) ?? boisClasses [1];
    }
    public static readonly Dictionary<int, List<double>> kmodTable = new() { [1] = [0.6, 0.7, 0.8, 0.9, 1.1], [2] = [0.6, 0.7, 0.8, 0.9, 1.1], [3] = [0.5, 0.55, 0.65, 0.7, 0.9] };
    public static readonly Dictionary<int, double> kdefTable = new() { [1] = 0.6, [2] = 0.8, [3] = 2.0 };
    public static readonly List<Choice> choixCS = [new Choice("1", "Classe 1 — intérieur chauffé"), new Choice("2", "Classe 2 — abrité, non chauffé"), new Choice("3", "Classe 3 — extérieur")];
    public sealed class VerifBois {
        public double sigma = 0.0, fmd = 0.0, tau = 0.0, fvd = 0.0, wInst = 0.0, wFin = 0.0, limInst = 0.0, limFin = 0.0;
        public double kmod = 0.0, kh = 1.0; public string combo = ""; public double qG = 0.0, qV = 0.0, med = 0.0, ved = 0.0;
        public double tauxMax => max(sigma / fmd, tau / fvd, wInst / limInst, wFin / limFin);
        public VerifBois() {
        }
    }
    public static VerifBois verifierBois(BoisClasse c, double b, double h, double L, double gk, double vk, int cs, int dureeV, double psi2, double limInst, double limFin) {
        var v = new VerifBois();
        var km = kmodTable.get(cs) ?? [0.6, 0.7, 0.8, 0.9, 1.1];
        var gM = c.lamelle ? 1.25 : 1.3;
        v.kh = c.lamelle ? min(pow(600 / h, 0.1), 1.1) : (h < 150 ? min(pow(150 / h, 0.2), 1.3) : 1);
        if (h >= 600 && c.lamelle) {
            v.kh = 1;
        }
        var q1 = 1.35 * gk;
        var q2 = 1.35 * gk + 1.5 * vk;
        var r1 = q1 / km [0];
        var r2 = q2 / km [dureeV];
        var (qd, kmod, combo) = r1 >= r2 ? (q1, km [0], "1,35 G (permanent)") : (q2, km [dureeV], "1,35 G + 1,5 V");
        v.kmod = kmod;
        v.combo = combo;
        v.qG = gk;
        v.qV = vk;
        var W = b * h * h / 6;
        v.med = qd * L * L / 8;
        v.ved = qd * L / 2;
        v.sigma = v.med * 1e6 / W;
        v.fmd = kmod * v.kh * c.fmk / gM;
        v.tau = 1.5 * v.ved * 1000 / (0.67 * b * h);
        v.fvd = kmod * c.fvk / gM;
        var I = b * pow(h, 3) / 12;
        var Lmm = L * 1000;
        var wG = 5 * gk * pow(Lmm, 4) / (384 * c.e0 * I);
        var wV = 5 * vk * pow(Lmm, 4) / (384 * c.e0 * I);
        var kdef = kdefTable.getV(cs) ?? 0.6;
        v.wInst = wV;
        v.wFin = wG * (1 + kdef) + wV * (1 + psi2 * kdef);
        v.limInst = Lmm / limInst;
        v.limFin = Lmm / limFin;
        return v;
    }
    public static List<Check> checksBois(VerifBois v, string instLabel, string finLabel) {
        return [checkLE("Flexion σm,d ≤ fm,d", v.sigma, v.fmd, unit: "MPa", decimals: 2), checkLE("Cisaillement τd ≤ fv,d (kcr = 0,67)", v.tau, v.fvd, unit: "MPa", decimals: 2), checkLE($"Flèche instantanée sous V ≤ {(instLabel)}", v.wInst, v.limInst, unit: "mm", decimals: 1), checkLE($"Flèche finale ≤ {(finLabel)}", v.wFin, v.limFin, unit: "mm", decimals: 1)];
    }
    public static List<Step> stepsBois(VerifBois v, BoisClasse c, double b, double h, double L, int cs) {
        var gM = c.lamelle ? 1.25 : 1.3;
        return [new Step(label: $"Combinaison déterminante : {(v.combo)}", formula: "qd ; MEd = qd L² / 8 ; VEd = qd L / 2", substituted: $"gk = {(Fmt.n(v.qG, 3))} kN/m ; vk = {(Fmt.n(v.qV, 3))} kN/m ; L = {(Fmt.n(L))} m", result: $"MEd = {(Fmt.n(v.med, 2))} kN·m ; VEd = {(Fmt.n(v.ved, 2))} kN"), new Step(label: "Résistance de calcul en flexion", formula: "fm,d = kmod × kh × fm,k / γM", substituted: $"fm,d = {(Fmt.n(v.kmod, 2))} × {(Fmt.n(v.kh, 3))} × {(Fmt.n(c.fmk, 0))} / {(Fmt.n(gM, 2))}", result: $"fm,d = {(Fmt.n(v.fmd, 2))} MPa"), new Step(label: "Contrainte de flexion", formula: "σm,d = 6 MEd / (b h²)", substituted: $"σm,d = 6 × {(Fmt.n(v.med * 1e6, 0))} / ({(Fmt.n(b, 0))} × {(Fmt.n(h, 0))}²)", result: $"σm,d = {(Fmt.n(v.sigma, 2))} MPa"), new Step(label: "Cisaillement", formula: "τd = 1,5 VEd / (kcr b h) ; fv,d = kmod fv,k / γM", substituted: $"τd = 1,5 × {(Fmt.n(v.ved * 1000, 0))} / (0,67 × {(Fmt.n(b, 0))} × {(Fmt.n(h, 0))})", result: $"τd = {(Fmt.n(v.tau, 2))} MPa ; fv,d = {(Fmt.n(v.fvd, 2))} MPa"), new Step(label: $"Flèches (classe de service {(cs)}, kdef = {(Fmt.n(kdefTable.getV(cs) ?? 0.6, 1))})", formula: "winst = 5 q L⁴ / (384 E0,mean I) ; wfin = wG (1 + kdef) + wV (1 + ψ2 kdef)", substituted: $"E0,mean = {(Fmt.n(c.e0, 0))} MPa ; I = {(Fmt.n(b * pow(h, 3) / 12 / 1e4, 0))} cm⁴", result: $"winst,V = {(Fmt.n(v.wInst, 1))} mm ; wfin = {(Fmt.n(v.wFin, 1))} mm"), ];
    }
    public sealed class PanneBois : Calculator {
        public override string id => "ab.panne-chevron";
        public override string title => "Panne et chevron bois";
        public override Category category => Cat.acierBois;
        public override string summary => "Vérification d'une panne ou d'un chevron de toiture en bois massif ou lamellé-collé sous poids propre, couverture et neige.";
        public override List<string> references => ["NF EN 1995-1-1 et AN France : § 6.1.6 (flexion), § 6.1.7 (cisaillement, kcr = 0,67), § 7.2 (flèches)", "NF EN 1991-1-3 et AN France (neige : régions, altitude, μ1)", "NF EN 338 (bois massif) et NF EN 14080 (lamellé-collé)"];
        public override List<string> limits => ["Pièce sur deux appuis, charge répartie ; panne posée d'aplomb (flexion selon l'axe fort uniquement)", "Neige : durée court terme (altitude ≤ 1 000 m), ψ2 = 0 ; vent et charges d'entretien non pris en compte", "Déversement et flexion déviée non vérifiés (panne déversée : étudier la flexion bi-axiale)", "Flèches limitées à L/300 (instantanée sous neige) et L/200 (finale)"];
        public override List<Field> fields => [Field.choice("type", "Élément", [new Choice("panne", "Panne (horizontale)"), new Choice("chevron", "Chevron (suit la pente)")], "panne", group: "Élément"), Field.choice("classe", "Classe de résistance", choixBois, "C24", group: "Élément"), Field.number("b", "Largeur b", unit: "mm", 75, min: 20, step: 5, group: "Élément"), Field.number("h", "Hauteur h", unit: "mm", 200, min: 20, step: 5, group: "Élément"), Field.number("L", "Portée entre appuis", unit: "m", 4, min: 0.3, step: 0.1, group: "Élément", help: "Chevron : longueur mesurée suivant la pente"), Field.number("e", "Entraxe (largeur reprise)", unit: "m", 1.5, min: 0.1, step: 0.05, group: "Élément", help: "Panne : mesuré suivant la pente"), Field.choice("cs", "Classe de service", choixCS, "2", group: "Élément"), Field.number("pente", "Pente de la toiture", unit: "°", 30, min: 0, max: 75, step: 1, group: "Charges"), Field.number("g", "Couverture + liteaux + isolant", unit: "kN/m²", 0.6, min: 0, step: 0.05, group: "Charges", help: "Tuiles mécaniques ≈ 0,45 ; ardoises ≈ 0,30 ; bac acier ≈ 0,10 kN/m² de rampant"), Field.choice("neige", "Région de neige", choixNeige, "A2", group: "Charges"), Field.number("alt", "Altitude", unit: "m", 150, min: 0, max: 1000, step: 50, group: "Charges"), ];
        public override CalcResult compute(Inputs i) {
            var c = bois(i.str("classe"));
            var b = i.num("b");
            var h = i.num("h");
            var L = i.num("L");
            var e = i.num("e");
            var g = i.num("g");
            var pente = min(max(i.num("pente"), 0), 75);
            var cs = Int(i.str("cs")) ?? 2;
            if (!((b > 0) && (h > 0) && (L > 0) && (e > 0) && (g >= 0))) {
                return CalcResult.failure("Dimensions et charges doivent être positives.");
            }
            var cosA = cos(pente * Math.PI / 180);
            var skv = sk(i.str("neige"), alt: i.num("alt"));
            var s = mu1(pente) * skv;
            var pp = c.rhom * 9.81 * b * h / 1e9;
            var chevron = i.str("type") == "chevron";
            var gk = g * e + pp;
            var vk = s * e * cosA;
            if (chevron) {
                gk *= cosA;
                vk *= cosA;
            }
            var v = verifierBois(c, b: b, h: h, L: L, gk: gk, vk: vk, cs: cs, dureeV: 3, psi2: 0, limInst: 300, limFin: 200);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Taux de travail maximal", value: Fmt.n(v.tauxMax * 100, 0), unit: "%", highlight: true), new KeyResult(label: "Taux en flexion", value: Fmt.n(v.sigma / v.fmd * 100, 0), unit: "%"), new KeyResult(label: "Charge de neige s", value: Fmt.n(s, 2), unit: "kN/m²"), new KeyResult(label: "Flèche finale", value: Fmt.n(v.wFin, 1), unit: "mm"), new KeyResult(label: "Réaction d'appui ELU", value: Fmt.n(v.ved, 2), unit: "kN"), new KeyResult(label: "Volume de bois", value: Fmt.n(b * h * L / 1e6 * 1000, 1), unit: "dm³"), ];
            r.checks = checksBois(v, instLabel: "L/300", finLabel: "L/200");
            r.steps = [new Step(label: "Neige sur la toiture", formula: "s = μ1 × (sk,200 + Δs,alt)", substituted: $"μ1 = {(Fmt.n(mu1(pente), 2))} (pente {(Fmt.n(pente, 0))}°) ; sk = {(Fmt.n(skv, 3))} kN/m²", result: $"s = {(Fmt.n(s, 3))} kN/m²"), new Step(label: "Charges linéiques" + (chevron ? " (× cos α, perpendiculaires au chevron)" : ""), formula: chevron ? "gk = (G e + pp) cos α ; vk = s e cos² α" : "gk = G e + pp ; vk = s e cos α", substituted: $"G = {(Fmt.n(g, 2))} ; e = {(Fmt.n(e, 2))} m ; pp = {(Fmt.n(pp, 3))} kN/m", result: $"gk = {(Fmt.n(gk, 3))} kN/m ; vk = {(Fmt.n(vk, 3))} kN/m"), .. stepsBois(v, c: c, b: b, h: h, L: L, cs: cs)];
            r.notes = [$"kmod retenu = {(Fmt.n(v.kmod, 2))} ; γM = {(c.lamelle ? "1,25 (lamellé-collé)" : "1,30 (bois massif)")}.", "Vérifier aussi les appuis (compression transversale) et les assemblages."];
            return r;
        }
    }
    public sealed class SolivageBois : Calculator {
        public override string id => "ab.solivage";
        public override string title => "Solivage de plancher bois";
        public override Category category => Cat.acierBois;
        public override string summary => "Vérification d'un solivage de plancher : résistance, flèches et fréquence propre (confort vibratoire).";
        public override List<string> references => ["NF EN 1995-1-1 et AN France : § 6.1 (résistance), § 7.2 (flèches), § 7.3 (vibrations, f1 ≥ 8 Hz)", "NF EN 1991-1-1 et AN France (exploitation : logement 1,5 kN/m², bureaux 2,5 kN/m²)"];
        public override List<string> limits => ["Solive sur deux appuis, charge répartie ; charge d'exploitation de durée moyen terme", "Fréquence propre selon EC5 éq. (7.5) avec la masse permanente seule ; critère de flèche sous 1 kN non vérifié", "Flèches limitées à L/300 (instantanée sous Q) et L/250 (finale), valeurs courantes des planchers"];
        public override List<Field> fields => [Field.choice("classe", "Classe de résistance", choixBois, "C24", group: "Solives"), Field.number("b", "Largeur b", unit: "mm", 63, min: 20, step: 1, group: "Solives"), Field.number("h", "Hauteur h", unit: "mm", 225, min: 40, step: 5, group: "Solives"), Field.number("e", "Entraxe des solives", unit: "m", 0.4, min: 0.1, step: 0.05, group: "Solives"), Field.number("L", "Portée", unit: "m", 4, min: 0.5, step: 0.1, group: "Solives"), Field.choice("cs", "Classe de service", choixCS, "1", group: "Solives"), Field.number("g", "Charges permanentes (plancher, cloisons)", unit: "kN/m²", 0.5, min: 0, step: 0.05, group: "Charges", help: "Panneau 22 mm + parquet ≈ 0,25 ; + plafond plâtre ≈ 0,40"), Field.choice("usage", "Exploitation", [new Choice("A", "Logement — 1,5 kN/m²"), new Choice("B", "Bureaux — 2,5 kN/m²"), new Choice("grenier", "Combles non aménageables — 1,0 kN/m²")], "A", group: "Charges"), ];
        public override CalcResult compute(Inputs i) {
            var c = bois(i.str("classe"));
            var b = i.num("b");
            var h = i.num("h");
            var L = i.num("L");
            var e = i.num("e");
            var g = i.num("g");
            var cs = Int(i.str("cs")) ?? 1;
            if (!((b > 0) && (h > 0) && (L > 0) && (e > 0) && (g >= 0))) {
                return CalcResult.failure("Dimensions et charges doivent être positives.");
            }
            Dictionary<string, double> usages = new() { ["A"] = 1.5, ["B"] = 2.5, ["grenier"] = 1.0 };
            double qk = usages.getV(i.str("usage")) ?? 1.5;
            double psi2 = i.str("usage") == "grenier" ? 0 : 0.3;
            var pp = c.rhom * 9.81 * b * h / 1e9;
            var gk = g * e + pp;
            var vk = qk * e;
            var v = verifierBois(c, b: b, h: h, L: L, gk: gk, vk: vk, cs: cs, dureeV: 2, psi2: psi2, limInst: 300, limFin: 250);
            var EIm = c.e0 * 1e6 * (b * pow(h, 3) / 12 * 1e-12) / e;
            var m = gk / e * 1000 / 9.81;
            var f1 = Math.PI / (2 * L * L) * (EIm / m).squareRoot();
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Taux de travail maximal", value: Fmt.n(v.tauxMax * 100, 0), unit: "%", highlight: true), new KeyResult(label: "Fréquence propre f1", value: Fmt.n(f1, 1), unit: "Hz"), new KeyResult(label: "Flèche finale", value: Fmt.n(v.wFin, 1), unit: "mm"), new KeyResult(label: "Taux en flexion", value: Fmt.n(v.sigma / v.fmd * 100, 0), unit: "%"), new KeyResult(label: "Solives pour 1 m de plancher", value: Fmt.n(1 / e, 2), unit: "u/m"), ];
            r.checks = [.. checksBois(v, instLabel: "L/300", finLabel: "L/250"), checkGE("Fréquence propre f1 ≥ 8 Hz (EC5 § 7.3.3)", f1, 8, unit: "Hz", decimals: 1)];
            r.steps = [new Step(label: "Charges linéiques par solive", formula: "gk = G e + pp ; qk = Q e", substituted: $"G = {(Fmt.n(g, 2))} ; Q = {(Fmt.n(qk, 1))} ; e = {(Fmt.n(e, 2))} m ; pp = {(Fmt.n(pp, 3))} kN/m", result: $"gk = {(Fmt.n(gk, 3))} kN/m ; qk = {(Fmt.n(vk, 3))} kN/m"), .. stepsBois(v, c: c, b: b, h: h, L: L, cs: cs), new Step(label: "Fréquence propre", formula: "f1 = π / (2 L²) × √((EI)l / m)", substituted: $"(EI)l = {(Fmt.n(EIm / 1000, 1))} kN·m²/m ; m = {(Fmt.n(m, 1))} kg/m²", result: $"f1 = {(Fmt.n(f1, 1))} Hz")];
            r.notes = [$"ψ2 = {(Fmt.n(psi2, 1))} pour la charge d'exploitation (flèche finale).", "Entretoiser les solives tous les 2 m environ au-delà de 3 m de portée."];
            return r;
        }
    }
    public sealed class TerrasseBois : Calculator {
        public override string id => "ab.terrasse-bois";
        public override string title => "Terrasse en bois sur lambourdes";
        public override Category category => Cat.acierBois;
        public override string summary => "Entraxe des lambourdes, portée entre plots et quantités d'une terrasse en lames de bois.";
        public override List<string> references => ["NF DTU 51.4 (platelages extérieurs en bois)", "NF EN 1995-1-1 et AN France (vérification des lambourdes, classe de service 3)", "NF EN 1991-1-1 et AN France (charges d'exploitation)"];
        public override List<string> limits => ["Entraxe des lambourdes pris à 20 fois l'épaisseur des lames, plafonné à 60 cm : règle courante à confronter à l'avis technique des lames", "Lambourde continue sur appuis vérifiée comme une travée isostatique (conservatif)", "Quantités sans chutes ; prévoir 5 à 10 % de plus"];
        public override List<Field> fields => [Field.number("lg", "Longueur de la terrasse (sens des lames)", unit: "m", 5, min: 0.5, step: 0.1, group: "Terrasse"), Field.number("la", "Largeur (sens des lambourdes)", unit: "m", 4, min: 0.5, step: 0.1, group: "Terrasse"), Field.choice("usage", "Exploitation", [new Choice("1.5", "Terrasse privée de plain-pied — 1,5 kN/m²"), new Choice("3.5", "Balcon, terrasse en étage — 3,5 kN/m²"), new Choice("5", "Terrasse recevant du public — 5,0 kN/m²")], "1.5", group: "Terrasse"), Field.number("ep", "Épaisseur des lames", unit: "mm", 27, min: 15, step: 1, group: "Lames"), Field.number("lar", "Largeur des lames", unit: "mm", 145, min: 50, step: 5, group: "Lames"), Field.number("joint", "Joint entre lames", unit: "mm", 5, min: 2, max: 15, step: 1, group: "Lames"), Field.choice("classe", "Classe des lambourdes", choixBois, "C24", group: "Lambourdes"), Field.number("bl", "Largeur des lambourdes", unit: "mm", 45, min: 20, step: 5, group: "Lambourdes"), Field.number("hl", "Hauteur des lambourdes", unit: "mm", 70, min: 20, step: 5, group: "Lambourdes"), Field.number("lpose", "Écartement maxi des plots (guide de pose)", unit: "cm", 60, min: 20, max: 300, step: 5, group: "Lambourdes", help: "Valeur du fabricant des lames ou lambourdes ; le calcul EC5 peut donner davantage"), ];
        public override CalcResult compute(Inputs i) {
            var lg = i.num("lg");
            var la = i.num("la");
            var ep = i.num("ep");
            var lar = i.num("lar");
            var joint = i.num("joint");
            var bl = i.num("bl");
            var hl = i.num("hl");
            var qk = Double(i.str("usage")) ?? 1.5;
            var c = bois(i.str("classe"));
            if (!((lg > 0) && (la > 0) && (ep > 0) && (lar > 0) && (bl > 0) && (hl > 0))) {
                return CalcResult.failure("Dimensions positives requises.");
            }
            var eMax = min(20 * ep, 600) / 1000;
            var nLamb = (lg / eMax).rounded(FloatingPointRoundingRule.up) + 1;
            var eReel = lg / (nLamb - 1);
            var gLames = 0.25;
            var pp = c.rhom * 9.81 * bl * hl / 1e9;
            var gk = gLames * eReel + pp;
            var vk = qk * eReel;
            VerifBois ok(double L) {
                return verifierBois(c, b: bl, h: hl, L: L, gk: gk, vk: vk, cs: 3, dureeV: 2, psi2: 0.3, limInst: 300, limFin: 200);
            }
            var Lmax = 0.0;
            var L = 0.10;
            while (L <= 3.0 + 1e-9) {
                if (ok(L).tauxMax <= 1) {
                    Lmax = L;
                } else {
                    break;
                }
                L += 0.05;
            }
            if (!(Lmax >= 0.2)) {
                return CalcResult.failure("Lambourdes trop faibles pour cet entraxe : augmenter leur hauteur.");
            }
            var lPose = i.num("lpose") / 100;
            var Lret = lPose > 0 ? min(Lmax, lPose) : Lmax;
            var travées = (la / Lret).rounded(FloatingPointRoundingRule.up);
            var plotsParLamb = travées + 1;
            var plots = plotsParLamb * nLamb;
            var nLames = (la * 1000 / (lar + joint)).rounded(FloatingPointRoundingRule.up);
            var mlLames = nLames * lg;
            var v = ok(la / travées);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Entraxe des lambourdes", value: Fmt.n(eReel * 100, 1), unit: $"cm (max {(Fmt.n(eMax * 100, 0))} cm)", highlight: true), new KeyResult(label: "Écartement retenu entre plots", value: Fmt.n(la / travées * 100, 0), unit: $"cm (calcul EC5 : {(Fmt.n(Lmax * 100, 0))} cm)", highlight: true), new KeyResult(label: "Lambourdes", value: $"{(Fmt.n(nLamb, 0))} × {(Fmt.n(la, 2))} m", unit: $"= {(Fmt.n(nLamb * la, 1))} ml"), new KeyResult(label: "Plots", value: Fmt.n(plots, 0), unit: $"u ({(Fmt.n(plotsParLamb, 0))} par lambourde)"), new KeyResult(label: "Lames", value: $"{(Fmt.n(nLames, 0))} × {(Fmt.n(lg, 2))} m", unit: $"= {(Fmt.n(mlLames, 0))} ml"), new KeyResult(label: "Surface", value: Fmt.n(lg * la, 1), unit: "m²"), ];
            r.checks = [.. checksBois(v, instLabel: "L/300", finLabel: "L/200"), checkLE("Entraxe des lambourdes ≤ 20 × épaisseur", eReel * 1000, eMax * 1000, unit: "mm", decimals: 0)];
            r.steps = [new Step(label: "Entraxe maximal des lambourdes", formula: "e ≤ min(20 × ép. ; 600 mm)", substituted: $"e ≤ min(20 × {(Fmt.n(ep, 0))} ; 600)", result: $"e max = {(Fmt.n(eMax * 1000, 0))} mm → {(Fmt.n(nLamb, 0))} lambourdes, e = {(Fmt.n(eReel * 1000, 0))} mm"), new Step(label: "Charges par lambourde", formula: "gk = g lames × e + pp ; qk = Q × e", substituted: $"g lames = 0,25 kN/m² ; Q = {(Fmt.n(qk, 1))} kN/m²", result: $"gk = {(Fmt.n(gk, 3))} kN/m ; qk = {(Fmt.n(vk, 3))} kN/m"), new Step(label: "Portée maximale (recherche par pas de 5 cm, classe de service 3)", formula: "max L tel que flexion, cisaillement et flèches ≤ 100 %", substituted: "", result: $"L max = {(Fmt.n(Lmax * 100, 0))} cm ; guide de pose {(Fmt.n(lPose * 100, 0))} cm → {(Fmt.n(travées, 0))} travées de {(Fmt.n(la / travées * 100, 0))} cm"), .. stepsBois(v, c: c, b: bl, h: hl, L: la / travées, cs: 3)];
            r.figures = [Fig.deckPlan(lg: lg, la: la, nLamb: Int(nLamb), plotsPerLamb: Int(plotsParLamb))];
            r.notes = ["Pente des lames ≥ 1 % dans le sens de la longueur pour l'écoulement de l'eau.", "Lambourdes en bois de classe d'emploi 4 (contact avec l'humidité) ; vide d'air sous lambourdes ventilé."];
            return r;
        }
    }
    public sealed class FlexionBois : Calculator {
        public override string id => "ab.flexion-bois";
        public override string title => "Flexion d'une poutre bois";
        public override Category category => Cat.acierBois;
        public override string summary => "Contrainte et flèche d'une poutre bois rectangulaire sur deux appuis, sous charge répartie ou ponctuelle.";
        public override List<string> references => ["Résistance des matériaux : σ = M / W, flèche de la poutre bi-appuyée", "NF EN 338 et NF EN 14080 (propriétés des classes de résistance)", "NF EN 1995-1-1 § 2.4 et 3.1 (kmod, γM)"];
        public override List<string> limits => ["Calcul élastique en charges caractéristiques ×1,5 pour l'ELU (charge variable unique, kmod moyen terme)", "Flèche instantanée seulement (fluage : voir les calculateurs panne ou solivage)"];
        public override List<Field> fields => [Field.choice("classe", "Classe de résistance", choixBois, "C24", group: "Poutre"), Field.number("b", "Largeur b", unit: "mm", 100, min: 10, step: 5, group: "Poutre"), Field.number("h", "Hauteur h", unit: "mm", 200, min: 10, step: 5, group: "Poutre"), Field.number("L", "Portée", unit: "m", 3, min: 0.1, step: 0.1, group: "Poutre"), Field.choice("charge", "Type de charge", [new Choice("rep", "Répartie q"), new Choice("ponct", "Ponctuelle P à mi-portée")], "rep", group: "Charge"), Field.number("q", "Charge répartie q", unit: "kN/m", 2, min: 0, step: 0.1, group: "Charge"), Field.number("p", "Charge ponctuelle P", unit: "kN", 3, min: 0, step: 0.1, group: "Charge"), Field.number("lim", "Flèche limite L/…", unit: "", 300, min: 50, step: 50, group: "Charge"), ];
        public override CalcResult compute(Inputs i) {
            var c = bois(i.str("classe"));
            var b = i.num("b");
            var h = i.num("h");
            var L = i.num("L");
            var lim = i.num("lim");
            if (!((b > 0) && (h > 0) && (L > 0) && (lim > 0))) {
                return CalcResult.failure("Dimensions positives requises.");
            }
            var rep = i.str("charge") == "rep";
            var q = i.num("q");
            var P = i.num("p");
            if (!((rep ? q : P) > 0)) {
                return CalcResult.failure("La charge doit être positive.");
            }
            var I = b * pow(h, 3) / 12;
            var W = b * h * h / 6;
            var Lmm = L * 1000;
            var M = rep ? q * L * L / 8 : P * L / 4;
            var V = rep ? q * L / 2 : P / 2;
            var w = rep ? 5 * q * pow(Lmm, 4) / (384 * c.e0 * I) : P * 1000 * pow(Lmm, 3) / (48 * c.e0 * I);
            var sigma = M * 1e6 / W;
            var gM = c.lamelle ? 1.25 : 1.3;
            var fmd = 0.8 * c.fmk / gM;
            var sigmaD = 1.5 * sigma;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Flèche instantanée", value: Fmt.n(w, 1), unit: "mm", highlight: true), new KeyResult(label: "Contrainte de flexion (caractéristique)", value: Fmt.n(sigma, 2), unit: "MPa"), new KeyResult(label: "Moment maximal", value: Fmt.n(M, 2), unit: "kN·m"), new KeyResult(label: "Effort tranchant / réaction", value: Fmt.n(V, 2), unit: "kN"), new KeyResult(label: "Inertie I", value: Fmt.n(I / 1e4, 0), unit: "cm⁴"), ];
            r.checks = [checkLE($"Flèche ≤ L/{(Fmt.n(lim, 0))}", w, Lmm / lim, unit: "mm", decimals: 1), checkLE("σm,d = 1,5 σ ≤ fm,d (kmod 0,8)", sigmaD, fmd, unit: "MPa", decimals: 2), ];
            r.steps = [new Step(label: "Caractéristiques de section", formula: "I = b h³ / 12 ; W = b h² / 6", substituted: $"b = {(Fmt.n(b, 0))} mm ; h = {(Fmt.n(h, 0))} mm", result: $"I = {(Fmt.n(I / 1e4, 0))} cm⁴ ; W = {(Fmt.n(W / 1e3, 0))} cm³"), new Step(label: "Moment maximal", formula: rep ? "M = q L² / 8" : "M = P L / 4", substituted: rep ? $"M = {(Fmt.n(q))} × {(Fmt.n(L))}² / 8" : $"M = {(Fmt.n(P))} × {(Fmt.n(L))} / 4", result: $"M = {(Fmt.n(M, 2))} kN·m"), new Step(label: "Contrainte", formula: "σ = M / W", substituted: $"σ = {(Fmt.n(M * 1e6, 0))} / {(Fmt.n(W, 0))}", result: $"σ = {(Fmt.n(sigma, 2))} MPa"), new Step(label: "Flèche", formula: rep ? "w = 5 q L⁴ / (384 E I)" : "w = P L³ / (48 E I)", substituted: $"E0,mean = {(Fmt.n(c.e0, 0))} MPa", result: $"w = {(Fmt.n(w, 1))} mm"), ];
            return r;
        }
    }
}
