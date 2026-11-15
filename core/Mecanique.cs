// Porté depuis Sources/CalculLibre/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace CalculLibre.Core;

public static partial class MecaniqueModules
{
    public static List<Calculator> all => [new DebitOrifice(), new AjustementISO(), new Circlips(), new FlambageEuler(), new ClavetteParallele()];
    public sealed class DebitOrifice : Calculator {
        public override string id => "meca.debit-orifice";
        public override string title => "Débit d'un orifice";
        public override Category category => Cat.mecanique;
        public override string summary => "Débit volumique et massique traversant un orifice ou un diaphragme sous une différence de pression donnée.";
        public override List<string> references => ["Relation de Bernoulli avec coefficient de décharge : Q = Cd · A · √(2 ΔP / ρ)", "NF EN ISO 5167-2 (diaphragmes : coefficient de décharge, facteur d'approche 1/√(1 − β⁴))", ];
        public override List<string> limits => ["Fluide incompressible (liquides, ou gaz avec ΔP/P < 5 %)", "Cd constant saisi : 0,61 pour un orifice en mince paroi à arête vive, 0,8 à 0,98 pour un ajutage ou une tuyère", "Écoulement turbulent établi (Re > 10 000) ; pas de cavitation", ];
        public override List<Field> fields => [Field.number("d", "Diamètre de l'orifice d", unit: "mm", 10, min: 0.1, max: 2000, step: 0.5, group: "Orifice"), Field.number("cd", "Coefficient de décharge Cd", unit: "", 0.61, min: 0.1, max: 1, step: 0.01, group: "Orifice", help: "0,61 arête vive ; 0,82 ajutage cylindrique ; 0,95 à 0,98 tuyère profilée"), Field.number("D", "Diamètre de la conduite amont (0 = réservoir)", unit: "mm", 0, min: 0, max: 5000, step: 1, group: "Orifice"), Field.number("dp", "Différence de pression ΔP", unit: "bar", 1, min: 0.0001, max: 1000, step: 0.1, group: "Fluide"), Field.number("rho", "Masse volumique ρ", unit: "kg/m³", 1000, min: 0.01, max: 20000, step: 1, group: "Fluide", help: "Eau 1000 ; fioul 850 ; air à 20 °C 1,2"), ];
        public override CalcResult compute(Inputs i) {
            var d = i.num("d") / 1000;
            var D = i.num("D") / 1000;
            var cd = i.num("cd");
            var dp = i.num("dp") * 1e5;
            var rho = i.num("rho");
            if (!((d > 0) && (cd > 0) && (dp > 0) && (rho > 0))) {
                return CalcResult.failure("Diamètre, Cd, ΔP et masse volumique doivent être positifs.");
            }
            if (D > 0 && D <= d) {
                return CalcResult.failure("Le diamètre de conduite doit être supérieur à celui de l'orifice.");
            }
            var A = Math.PI * d * d / 4;
            var beta = D > 0 ? d / D : 0;
            var E = 1 / (1 - pow(beta, 4)).squareRoot();
            var vth = (2 * dp / rho).squareRoot();
            var Q = cd * E * A * vth;
            var m = Q * rho;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Débit volumique Q", value: Fmt.n(Q * 3600, 3), unit: "m³/h", highlight: true), new KeyResult(label: "Débit", value: Fmt.n(Q * 1000 * 60, 2), unit: "L/min"), new KeyResult(label: "Débit massique", value: Fmt.n(m * 3600, 1), unit: "kg/h"), new KeyResult(label: "Vitesse théorique au col", value: Fmt.n(vth, 2), unit: "m/s"), new KeyResult(label: "Section de l'orifice", value: Fmt.n(A * 1e6, 2), unit: "mm²"), ];
            if (D > 0) {
                r.keyResults.append(new KeyResult(label: "Rapport β = d/D", value: Fmt.n(beta, 3), unit: ""));
                r.checks = [checkLE("Rapport des diamètres β (domaine ISO 5167-2)", beta, 0.75, unit: "", decimals: 3)];
            }
            r.steps = [new Step(label: "Section de l'orifice", formula: "A = π d² / 4", substituted: $"A = π × {(Fmt.n(d, 4))}² / 4", result: $"A = {(Fmt.n(A * 1e6, 2))} mm²"), new Step(label: "Vitesse théorique (Bernoulli)", formula: "v = √(2 ΔP / ρ)", substituted: $"v = √(2 × {(Fmt.n(dp, 0))} / {(Fmt.n(rho))})", result: $"v = {(Fmt.n(vth, 2))} m/s"), new Step(label: "Facteur de vitesse d'approche", formula: "E = 1 / √(1 − β⁴)", substituted: D > 0 ? $"E = 1 / √(1 − {(Fmt.n(beta, 3))}⁴)" : "réservoir : β = 0", result: $"E = {(Fmt.n(E, 4))}"), new Step(label: "Débit", formula: "Q = Cd × E × A × v", substituted: $"Q = {(Fmt.n(cd, 2))} × {(Fmt.n(E, 4))} × {(Fmt.n(A, 8))} × {(Fmt.n(vth, 2))}", result: $"Q = {(Fmt.n(Q * 1000, 3))} L/s = {(Fmt.n(Q * 3600, 3))} m³/h"), ];
            r.tables = [new ResultTable(title: "Débit selon ΔP (même orifice)", headers: ["ΔP", "Q (m³/h)", "Q (L/min)"], rows: new[] { 0.1, 0.25, 0.5, 1, 2, 3, 5, 10 }.ToList().map(b => { var q = cd * E * A * (2 * b * 1e5 / rho).squareRoot(); return new[] { Fmt.u(b, "bar"), Fmt.n(q * 3600, 3), Fmt.n(q * 60000, 1) }.ToList(); }), highlightRow: null)];
            r.notes = ["Le débit varie comme la racine carrée de ΔP : doubler la pression ne multiplie le débit que par 1,41.", "Pour un gaz avec une forte détente, appliquer le facteur de détente ε de l'ISO 5167-2 (non pris en compte)."];
            return r;
        }
    }
    public sealed class PalierISO {
        public double lo;
        public double hi;
        public double it6;
        public double it7;
        public double it8;
        public double it9;
        public double f;
        public double g;
        public double k;
        public double m;
        public double n;
        public double p;
        public double s;
        public PalierISO(double lo, double hi, double it6, double it7, double it8, double it9, double f, double g, double k, double m, double n, double p, double s) {
            this.lo = lo;
            this.hi = hi;
            this.it6 = it6;
            this.it7 = it7;
            this.it8 = it8;
            this.it9 = it9;
            this.f = f;
            this.g = g;
            this.k = k;
            this.m = m;
            this.n = n;
            this.p = p;
            this.s = s;
        }
    }
    public static readonly List<PalierISO> paliersISO = [new PalierISO(lo: 0, hi: 3, it6: 6, it7: 10, it8: 14, it9: 25, f: - 6, g: - 2, k: 0, m: 2, n: 4, p: 6, s: 14), new PalierISO(lo: 3, hi: 6, it6: 8, it7: 12, it8: 18, it9: 30, f: - 10, g: - 4, k: 1, m: 4, n: 8, p: 12, s: 19), new PalierISO(lo: 6, hi: 10, it6: 9, it7: 15, it8: 22, it9: 36, f: - 13, g: - 5, k: 1, m: 6, n: 10, p: 15, s: 23), new PalierISO(lo: 10, hi: 18, it6: 11, it7: 18, it8: 27, it9: 43, f: - 16, g: - 6, k: 1, m: 7, n: 12, p: 18, s: 28), new PalierISO(lo: 18, hi: 30, it6: 13, it7: 21, it8: 33, it9: 52, f: - 20, g: - 7, k: 2, m: 8, n: 15, p: 22, s: 35), new PalierISO(lo: 30, hi: 50, it6: 16, it7: 25, it8: 39, it9: 62, f: - 25, g: - 9, k: 2, m: 9, n: 17, p: 26, s: 43), new PalierISO(lo: 50, hi: 65, it6: 19, it7: 30, it8: 46, it9: 74, f: - 30, g: - 10, k: 2, m: 11, n: 20, p: 32, s: 53), new PalierISO(lo: 65, hi: 80, it6: 19, it7: 30, it8: 46, it9: 74, f: - 30, g: - 10, k: 2, m: 11, n: 20, p: 32, s: 59), new PalierISO(lo: 80, hi: 100, it6: 22, it7: 35, it8: 54, it9: 87, f: - 36, g: - 12, k: 3, m: 13, n: 23, p: 37, s: 71), new PalierISO(lo: 100, hi: 120, it6: 22, it7: 35, it8: 54, it9: 87, f: - 36, g: - 12, k: 3, m: 13, n: 23, p: 37, s: 79), new PalierISO(lo: 120, hi: 140, it6: 25, it7: 40, it8: 63, it9: 100, f: - 43, g: - 14, k: 3, m: 15, n: 27, p: 43, s: 92), new PalierISO(lo: 140, hi: 160, it6: 25, it7: 40, it8: 63, it9: 100, f: - 43, g: - 14, k: 3, m: 15, n: 27, p: 43, s: 100), new PalierISO(lo: 160, hi: 180, it6: 25, it7: 40, it8: 63, it9: 100, f: - 43, g: - 14, k: 3, m: 15, n: 27, p: 43, s: 108), new PalierISO(lo: 180, hi: 200, it6: 29, it7: 46, it8: 72, it9: 115, f: - 50, g: - 15, k: 4, m: 17, n: 31, p: 50, s: 122), new PalierISO(lo: 200, hi: 225, it6: 29, it7: 46, it8: 72, it9: 115, f: - 50, g: - 15, k: 4, m: 17, n: 31, p: 50, s: 130), new PalierISO(lo: 225, hi: 250, it6: 29, it7: 46, it8: 72, it9: 115, f: - 50, g: - 15, k: 4, m: 17, n: 31, p: 50, s: 140), new PalierISO(lo: 250, hi: 280, it6: 32, it7: 52, it8: 81, it9: 130, f: - 56, g: - 17, k: 4, m: 20, n: 34, p: 56, s: 158), new PalierISO(lo: 280, hi: 315, it6: 32, it7: 52, it8: 81, it9: 130, f: - 56, g: - 17, k: 4, m: 20, n: 34, p: 56, s: 170), new PalierISO(lo: 315, hi: 355, it6: 36, it7: 57, it8: 89, it9: 140, f: - 62, g: - 18, k: 4, m: 21, n: 37, p: 62, s: 190), new PalierISO(lo: 355, hi: 400, it6: 36, it7: 57, it8: 89, it9: 140, f: - 62, g: - 18, k: 4, m: 21, n: 37, p: 62, s: 208), new PalierISO(lo: 400, hi: 450, it6: 40, it7: 63, it8: 97, it9: 155, f: - 68, g: - 20, k: 5, m: 23, n: 40, p: 68, s: 232), new PalierISO(lo: 450, hi: 500, it6: 40, it7: 63, it8: 97, it9: 155, f: - 68, g: - 20, k: 5, m: 23, n: 40, p: 68, s: 252), ];
    public sealed class AjustementISO : Calculator {
        public override string id => "meca.ajustement-iso";
        public override string title => "Ajustements ISO 286";
        public override Category category => Cat.mecanique;
        public override string summary => "Écarts d'un alésage H et d'un arbre normalisés, jeu ou serrage mini et maxi, et nature de l'ajustement.";
        public override List<string> references => ["NF EN ISO 286-1:2010 (système de codification des tolérances, tableaux IT et écarts fondamentaux)", "NF EN ISO 286-2:2010 (tableaux des classes de tolérance normalisées)", ];
        public override List<string> limits => ["Système de l'alésage normal : alésages H7, H8, H9 ; arbres f7, g6, h6, js6, k6, m6, n6, p6, s6", "Diamètres nominaux de 1 à 500 mm ; un diamètre égal à une borne appartient au palier inférieur", "Température de référence 20 °C ; dilatations différentielles non prises en compte", ];
        public static readonly List<string> arbres = ["f7", "g6", "h6", "js6", "k6", "m6", "n6", "p6", "s6"];
        public override List<Field> fields => [Field.number("d", "Diamètre nominal", unit: "mm", 25, min: 1, max: 500, step: 1, group: "Ajustement"), Field.choice("alesage", "Alésage", [new Choice("H7", "H7"), new Choice("H8", "H8"), new Choice("H9", "H9")], "H7", group: "Ajustement"), Field.choice("arbre", "Arbre", arbres.map(a0 => new Choice(a0, a0)), "g6", group: "Ajustement"), ];
        public PalierISO? palier(double d) {
            return paliersISO.first(a0 => d > a0.lo && d <= a0.hi);
        }
        public (double es, double ei) ecartsArbre(string code, PalierISO p) {
            switch (code) {
              case "f7":
                return (p.f, p.f - p.it7);
              case "g6":
                return (p.g, p.g - p.it6);
              case "h6":
                return (0, - p.it6);
              case "js6":
                return (p.it6 / 2, - p.it6 / 2);
              case "k6":
                return (p.k + p.it6, p.k);
              case "m6":
                return (p.m + p.it6, p.m);
              case "n6":
                return (p.n + p.it6, p.n);
              case "p6":
                return (p.p + p.it6, p.p);
              default:
                return (p.s + p.it6, p.s);
            }
        }
        public double itAlesage(string code, PalierISO p) {
            return code == "H9" ? p.it9 : (code == "H8" ? p.it8 : p.it7);
        }
        public string signe(double v) {
            return v > 0 ? "+" + Fmt.n(v, 1) : Fmt.n(v, 1);
        }
        public override CalcResult compute(Inputs i) {
            var d = i.num("d");
            if (!((d >= 1) && (d <= 500) && ((palier(d)) is {} p))) {
                return CalcResult.failure("Le diamètre nominal doit être compris entre 1 et 500 mm.");
            }
            var hole = i.str("alesage");
            var shaft = i.str("arbre");
            var ES = itAlesage(hole, p);
            var EI = 0.0;
            var (es, ei) = ecartsArbre(shaft, p);
            var jeuMax = ES - ei;
            var jeuMin = EI - es;
            string nature = default;
            if (jeuMin >= 0) {
                nature = "Ajustement avec jeu";
            } else if (jeuMax <= 0) {
                nature = "Ajustement avec serrage";
            } else {
                nature = "Ajustement incertain";
            }
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Nature", value: nature, unit: "", highlight: true), new KeyResult(label: $"Alésage Ø{(Fmt.n(d))} {(hole)}", value: $"{(signe(ES))} / {(signe(EI))}", unit: "µm"), new KeyResult(label: $"Arbre Ø{(Fmt.n(d))} {(shaft)}", value: $"{(signe(es))} / {(signe(ei))}", unit: "µm"), new KeyResult(label: jeuMax >= 0 ? "Jeu maxi" : "Serrage mini", value: Fmt.n(abs(jeuMax), 1), unit: "µm"), new KeyResult(label: jeuMin >= 0 ? "Jeu mini" : "Serrage maxi", value: Fmt.n(abs(jeuMin), 1), unit: "µm"), new KeyResult(label: "Alésage : cotes limites", value: $"{(Fmt.n(d + EI / 1000, 3))} à {(Fmt.n(d + ES / 1000, 3))}", unit: "mm"), new KeyResult(label: "Arbre : cotes limites", value: $"{(Fmt.n(d + ei / 1000, 3))} à {(Fmt.n(d + es / 1000, 3))}", unit: "mm"), ];
            var itH = itAlesage(hole, p);
            var itA = shaft == "f7" ? p.it7 : p.it6;
            r.steps = [new Step(label: "Palier de diamètre", formula: "ISO 286-1 tableau 1", substituted: $"{(Fmt.n(p.lo, 0))} < d ≤ {(Fmt.n(p.hi, 0))} mm", result: $"IT{(hole.dropFirst())} = {(Fmt.n(itH, 0))} µm ; IT{((shaft.Length > 0 ? shaft[^1].ToString() : ""))} = {(Fmt.n(itA, 0))} µm"), new Step(label: $"Alésage {(hole)}", formula: "EI = 0 ; ES = EI + IT", substituted: $"ES = 0 + {(Fmt.n(itH, 0))}", result: $"ES = {(signe(ES))} µm, EI = 0"), new Step(label: $"Arbre {(shaft)}", formula: new[] { "f7", "g6", "h6" }.ToList().contains(shaft) ? "es = écart fondamental ; ei = es − IT" : (shaft == "js6" ? "es = +IT/2 ; ei = −IT/2" : "ei = écart fondamental ; es = ei + IT"), substituted: $"IT = {(Fmt.n(itA, 0))} µm", result: $"es = {(signe(es))} µm, ei = {(signe(ei))} µm"), new Step(label: "Jeux limites", formula: "J_max = ES − ei ; J_min = EI − es  (négatif = serrage)", substituted: $"J_max = {(signe(ES))} − ({(signe(ei))}) ; J_min = 0 − ({(signe(es))})", result: $"J_max = {(signe(jeuMax))} µm ; J_min = {(signe(jeuMin))} µm"), ];
            List<List<string>> rows = [];
            int? hl = default;
            foreach (var (k, a) in arbres.enumerated()) {
                var (e1, e2) = ecartsArbre(a, p);
                var jM = ES - e2;
                var jm = - e1;
                var nat = jm >= 0 ? "Jeu" : (jM <= 0 ? "Serrage" : "Incertain");
                if (a == shaft) {
                    hl = k;
                }
                rows.append([$"{(hole)}/{(a)}", $"{(signe(e1))} / {(signe(e2))}", signe(jm), signe(jM), nat]);
            }
            r.tables = [new ResultTable(title: $"Ajustements Ø{(Fmt.n(d))} {(hole)} avec les arbres normalisés", headers: ["Ajustement", "Arbre es / ei (µm)", "Jeu mini (µm)", "Jeu maxi (µm)", "Nature"], rows: rows, highlightRow: hl)];
            r.notes = ["Usages courants : H7/f7 tournant (paliers lisses), H7/g6 glissant précis, H7/h6 glissant juste, H7/js6 et H7/k6 incertain (roulements, moyeux), H7/m6 et H7/n6 serré au maillet ou à la presse, H7/p6 et H7/s6 frettage.", $"Un jeu négatif indique un serrage. Les valeurs sont celles de l'ISO 286-2 pour le palier {(Fmt.n(p.lo, 0))}–{(Fmt.n(p.hi, 0))} mm.", ];
            return r;
        }
    }
    public static readonly List<(double, double, double)> circlipsArbre = [(10, 1.0, 9.6), (12, 1.0, 11.5), (14, 1.0, 13.4), (15, 1.0, 14.3), (16, 1.0, 15.2), (17, 1.0, 16.2), (18, 1.2, 17.0), (20, 1.2, 19.0), (22, 1.2, 21.0), (24, 1.2, 22.9), (25, 1.2, 23.9), (28, 1.5, 26.6), (30, 1.5, 28.6), (32, 1.5, 30.3), (35, 1.5, 33.0), (40, 1.75, 37.5), (45, 1.75, 42.5), (50, 2.0, 47.0), (55, 2.0, 52.0), (60, 2.0, 57.0), (65, 2.5, 62.0), (70, 2.5, 67.0), (75, 2.5, 72.0), (80, 2.5, 76.5), (85, 3.0, 81.5), (90, 3.0, 86.5), (95, 3.0, 91.5), (100, 3.0, 96.5), ];
    public static readonly List<(double, double, double)> circlipsAlesage = [(10, 1.0, 10.4), (12, 1.0, 12.5), (14, 1.0, 14.6), (15, 1.0, 15.7), (16, 1.0, 16.8), (17, 1.0, 17.8), (18, 1.0, 19.0), (20, 1.0, 21.0), (22, 1.0, 23.0), (24, 1.2, 25.2), (25, 1.2, 26.2), (28, 1.2, 29.4), (30, 1.2, 31.4), (32, 1.2, 33.7), (35, 1.5, 37.0), (40, 1.75, 42.5), (45, 1.75, 47.5), (50, 2.0, 53.0), (55, 2.0, 58.0), (60, 2.0, 63.0), (65, 2.5, 68.0), (70, 2.5, 73.0), (75, 2.5, 78.0), (80, 2.5, 83.5), (85, 3.0, 88.5), (90, 3.0, 93.5), (95, 3.0, 98.5), (100, 3.0, 103.5), ];
    public static double largeurGorge(double s) {
        switch (s) {
          case < 1.05:
            return 1.1;
          case < 1.25:
            return 1.3;
          case < 1.55:
            return 1.6;
          case < 1.80:
            return 1.85;
          case < 2.05:
            return 2.15;
          case < 2.55:
            return 2.65;
          default:
            return 3.15;
        }
    }
    public sealed class Circlips : Calculator {
        public override string id => "meca.circlips";
        public override string title => "Circlips DIN 471 / 472";
        public override Category category => Cat.mecanique;
        public override string summary => "Épaisseur du circlip, diamètre, largeur et profondeur de gorge pour un arbre ou un alésage de 10 à 100 mm.";
        public override List<string> references => ["DIN 471:2011 (anneaux d'arrêt pour arbres, série normale)", "DIN 472:2011 (anneaux d'arrêt pour alésages, série normale)", "NF E 22-163 / NF E 22-165 (équivalents français)", ];
        public override List<string> limits => ["Série normale uniquement, diamètres nominaux tabulés de 10 à 100 mm", "Diamètre non tabulé : la taille normalisée la plus proche est proposée à titre indicatif (prévoir un diamètre normalisé)", "Capacité de charge axiale non calculée (voir catalogue fabricant)", ];
        public override List<Field> fields => [Field.choice("type", "Montage", [new Choice("arbre", "Sur arbre — DIN 471"), new Choice("alesage", "Dans alésage — DIN 472")], "arbre", group: "Circlip"), Field.number("d", "Diamètre de l'arbre / de l'alésage", unit: "mm", 30, min: 10, max: 100, step: 1, group: "Circlip"), ];
        public override CalcResult compute(Inputs i) {
            var arbre = i.str("type") == "arbre";
            var d = i.num("d");
            var table = arbre ? circlipsArbre : circlipsAlesage;
            if (!((d >= 10) && (d <= 100))) {
                return CalcResult.failure("Diamètre hors table (10 à 100 mm).");
            }
            var exact = table.firstIndex(a0 => abs(a0.Item1 - d) < 0.01);
            var idx = exact ?? (table.indices().min((a0, a1) => abs(table [a0].Item1 - d) < abs(table [a1].Item1 - d)) ?? 0);
            var row = table [idx];
            var s = row.Item2;
            var d2 = row.Item3;
            var m = largeurGorge(s);
            var t = abs(row.Item1 - d2) / 2;
            var n = 1.5 * t;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Circlip", value: $"{(arbre ? "DIN 471" : "DIN 472")} – {(Fmt.n(row.Item1, 0))} × {(Fmt.n(s, 2))}", unit: "", highlight: true), new KeyResult(label: "Épaisseur s", value: Fmt.n(s, 2), unit: "mm"), new KeyResult(label: "Diamètre de gorge d2", value: Fmt.n(d2, 2), unit: "mm"), new KeyResult(label: "Largeur de gorge m (H13)", value: Fmt.n(m, 2), unit: "mm"), new KeyResult(label: "Profondeur de gorge t", value: Fmt.n(t, 2), unit: "mm"), new KeyResult(label: "Distance mini gorge / extrémité n", value: Fmt.n(n, 1), unit: "mm"), ];
            r.checks = [new Check(label: "Diamètre tabulé", computed: Fmt.u(d, "mm"), limit: exact != null ? "taille normalisée" : $"taille la plus proche : {(Fmt.n(row.Item1, 0))} mm", status: exact != null ? Status.ok : Status.warning)];
            r.steps = [new Step(label: $"Lecture de la table {(arbre ? "DIN 471" : "DIN 472")}", formula: "d1 → s, d2", substituted: $"d1 = {(Fmt.n(row.Item1, 0))} mm", result: $"s = {(Fmt.n(s, 2))} mm ; d2 = {(Fmt.n(d2, 2))} mm"), new Step(label: "Profondeur de gorge", formula: arbre ? "t = (d1 − d2) / 2" : "t = (d2 − d1) / 2", substituted: arbre ? $"t = ({(Fmt.n(row.Item1, 0))} − {(Fmt.n(d2, 2))}) / 2" : $"t = ({(Fmt.n(d2, 2))} − {(Fmt.n(row.Item1, 0))}) / 2", result: $"t = {(Fmt.n(t, 2))} mm"), new Step(label: "Largeur de gorge", formula: "m = s + jeu (DIN 471/472, tolérance H13)", substituted: $"s = {(Fmt.n(s, 2))} mm", result: $"m = {(Fmt.n(m, 2))} mm"), ];
            var lo = max(0, idx - 3);
            var hi = min(table.count() - 1, idx + 3);
            r.tables = [new ResultTable(title: $"Extrait de la table {(arbre ? "DIN 471 (arbres)" : "DIN 472 (alésages)")}", headers: ["d1 (mm)", "s (mm)", "d2 gorge (mm)", "m (mm)"], rows: (rangeC(lo, hi)).map(k => { var x = table [k]; return new[] { Fmt.n(x.Item1, 0), Fmt.n(x.Item2, 2), Fmt.n(x.Item3, 2), Fmt.n(largeurGorge(x.Item2), 2) }.ToList(); }), highlightRow: idx - lo)];
            r.notes = ["Tolérances de gorge usuelles : d2 h11 (arbre) / H11 (alésage), m H13.", "Valeurs de catalogue usuelles : confirmer avec la fiche du fabricant pour les pièces critiques."];
            return r;
        }
    }
    public sealed class FlambageEuler : Calculator {
        public override string id => "meca.flambage-euler";
        public override string title => "Flambage d'Euler";
        public override Category category => Cat.mecanique;
        public override string summary => "Charge critique d'Euler, contrainte critique et élancement d'une barre comprimée selon ses conditions d'appui.";
        public override List<string> references => ["Formule d'Euler : Ncr = π² E I / (K L)²", "NF EN 1993-1-1 § 6.3.1 (élancement réduit λ̄ = √(A fy / Ncr), pour la vérification réglementaire acier)", ];
        public override List<string> limits => ["Barre droite, homogène, élastique, charge centrée : la charge d'Euler est une borne supérieure théorique", "Valable pour une barre élancée (λ > λlim) ; en dessous, la ruine se fait par plastification", "Ne remplace pas la vérification EC3 avec courbes de flambement et imperfections", ];
        public override List<Field> fields => [Field.choice("appuis", "Conditions d'appui", [new Choice("2.0", "Encastré – libre (K = 2)"), new Choice("1.0", "Articulé – articulé (K = 1)"), new Choice("0.7", "Encastré – articulé (K = 0,7)"), new Choice("0.5", "Encastré – encastré (K = 0,5)")], "1.0", group: "Barre"), Field.number("L", "Longueur L", unit: "m", 3, min: 0.01, max: 100, step: 0.1, group: "Barre"), Field.choice("section", "Section", [new Choice("rond", "Rond plein"), new Choice("tube", "Tube rond"), new Choice("rect", "Rectangle plein"), new Choice("libre", "I et A saisis")], "tube", group: "Section"), Field.number("D", "Diamètre extérieur / largeur b", unit: "mm", 60.3, min: 1, max: 2000, step: 0.1, group: "Section"), Field.number("e", "Épaisseur (tube) / hauteur h (rectangle)", unit: "mm", 4, min: 0.1, max: 2000, step: 0.1, group: "Section"), Field.number("I", "Inertie minimale I (saisie libre)", unit: "cm⁴", 100, min: 0.001, group: "Section"), Field.number("A", "Aire A (saisie libre)", unit: "cm²", 10, min: 0.001, group: "Section"), Field.number("E", "Module d'Young E", unit: "MPa", 210000, min: 1000, max: 500000, step: 1000, group: "Matériau", help: "Acier 210 000 ; aluminium 70 000 ; bois C24 11 000"), Field.number("fy", "Limite élastique fy", unit: "MPa", 235, min: 1, max: 2000, step: 5, group: "Matériau"), Field.number("N", "Effort de compression appliqué", unit: "kN", 20, min: 0, max: 100000, step: 1, group: "Charge"), ];
        public override CalcResult compute(Inputs i) {
            var K = Double(i.str("appuis")) ?? 1;
            var L = i.num("L") * 1000;
            var E = i.num("E");
            var fy = i.num("fy");
            var N = i.num("N") * 1000;
            var D = i.num("D");
            var e = i.num("e");
            var I = 0.0;
            var A = 0.0;
            switch (i.str("section")) {
              case "rond":
                I = Math.PI * pow(D, 4) / 64;
                A = Math.PI * D * D / 4;
                break;
              case "tube":
                if (!(2 * e < D)) {
                    return CalcResult.failure("L'épaisseur du tube doit être inférieure au rayon.");
                }
                var di = D - 2 * e;
                I = Math.PI * (pow(D, 4) - pow(di, 4)) / 64;
                A = Math.PI * (D * D - di * di) / 4;
                break;
              case "rect":
                I = min(D * pow(e, 3), e * pow(D, 3)) / 12;
                A = D * e;
                break;
              default:
                I = i.num("I") * 1e4;
                A = i.num("A") * 100;
                break;
            }
            if (!((L > 0) && (E > 0) && (fy > 0) && (I > 0) && (A > 0))) {
                return CalcResult.failure("Longueur, section et caractéristiques matériau doivent être positives.");
            }
            var Lf = K * L;
            var Ncr = pow(Math.PI, 2) * E * I / (Lf * Lf);
            var iRay = (I / A).squareRoot();
            var lambda = Lf / iRay;
            var sigmaCr = Ncr / A;
            var lambdaLim = Math.PI * (E / fy).squareRoot();
            var lambdaRed = (A * fy / Ncr).squareRoot();
            var securite = N > 0 ? Ncr / N : double.PositiveInfinity;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Charge critique d'Euler Ncr", value: Fmt.n(Ncr / 1000, 1), unit: "kN", highlight: true), new KeyResult(label: "Longueur de flambement Lf", value: Fmt.n(Lf / 1000, 2), unit: "m"), new KeyResult(label: "Contrainte critique σcr", value: Fmt.n(sigmaCr, 1), unit: "MPa"), new KeyResult(label: "Élancement λ", value: Fmt.n(lambda, 1), unit: ""), new KeyResult(label: "Élancement limite λlim = π√(E/fy)", value: Fmt.n(lambdaLim, 1), unit: ""), new KeyResult(label: "Élancement réduit λ̄", value: Fmt.n(lambdaRed, 3), unit: ""), new KeyResult(label: "Rayon de giration i", value: Fmt.n(iRay, 2), unit: "mm"), new KeyResult(label: "Coefficient Ncr / N", value: N > 0 ? Fmt.n(securite, 2) : "—", unit: ""), ];
            r.checks = [checkGE("Domaine d'Euler : λ ≥ λlim", lambda, lambdaLim, unit: "", decimals: 1), ];
            if (N > 0) {
                r.checks.append(checkGE("Coefficient de sécurité au flambement Ncr / N", securite, 3, unit: "", decimals: 2));
            }
            r.checks.append(checkLE("Contrainte de compression N/A ≤ fy", N / A, fy, unit: "MPa", decimals: 1));
            r.steps = [new Step(label: "Caractéristiques de la section", formula: "I, A ; i = √(I / A)", substituted: $"I = {(Fmt.n(I / 1e4, 2))} cm⁴ ; A = {(Fmt.n(A / 100, 2))} cm²", result: $"i = {(Fmt.n(iRay, 2))} mm"), new Step(label: "Longueur de flambement", formula: "Lf = K × L", substituted: $"Lf = {(Fmt.n(K, 1))} × {(Fmt.n(L, 0))}", result: $"Lf = {(Fmt.n(Lf, 0))} mm"), new Step(label: "Charge critique d'Euler", formula: "Ncr = π² E I / Lf²", substituted: $"Ncr = 9,8696 × {(Fmt.n(E, 0))} × {(Fmt.n(I, 0))} / {(Fmt.n(Lf, 0))}²", result: $"Ncr = {(Fmt.n(Ncr / 1000, 1))} kN"), new Step(label: "Élancement", formula: "λ = Lf / i ; σcr = Ncr / A = π² E / λ²", substituted: $"λ = {(Fmt.n(Lf, 0))} / {(Fmt.n(iRay, 2))}", result: $"λ = {(Fmt.n(lambda, 1))} ; σcr = {(Fmt.n(sigmaCr, 1))} MPa"), new Step(label: "Élancement réduit (EC3)", formula: "λ̄ = √(A fy / Ncr)", substituted: $"λ̄ = √({(Fmt.n(A, 0))} × {(Fmt.n(fy, 0))} / {(Fmt.n(Ncr, 0))})", result: $"λ̄ = {(Fmt.n(lambdaRed, 3))}"), ];
            r.tables = [new ResultTable(title: "Influence des conditions d'appui", headers: ["Appuis", "K", "Lf (m)", "Ncr (kN)"], rows: new[] { ("Encastré – libre", 2.0), ("Articulé – articulé", 1.0), ("Encastré – articulé", 0.7), ("Encastré – encastré", 0.5) }.ToList().map(a => new[] { a.Item1, Fmt.n(a.Item2, 1), Fmt.n(a.Item2 * L / 1000, 2), Fmt.n(pow(Math.PI, 2) * E * I / pow(a.Item2 * L, 2) / 1000, 1) }.ToList()), highlightRow: new[] { 2.0, 1.0, 0.7, 0.5 }.ToList().firstIndex(K))];
            r.notes = [lambda < lambdaLim ? "λ < λlim : la barre est peu élancée, la formule d'Euler surestime la résistance. Utiliser une vérification EC3 (χ selon courbe de flambement)." : "Barre élancée : la charge d'Euler est pertinente, mais l'EC3 impose un coefficient de réduction χ tenant compte des imperfections.", "K = 0,7 et 0,5 supposent des encastrements parfaits, rarement atteints en pratique."];
            return r;
        }
    }
    public static readonly List<(double, double, double, double, double)> clavettes = [(6, 8, 2, 2, 1.2), (8, 10, 3, 3, 1.8), (10, 12, 4, 4, 2.5), (12, 17, 5, 5, 3.0), (17, 22, 6, 6, 3.5), (22, 30, 8, 7, 4.0), (30, 38, 10, 8, 5.0), (38, 44, 12, 8, 5.0), (44, 50, 14, 9, 5.5), (50, 58, 16, 10, 6.0), (58, 65, 18, 11, 7.0), (65, 75, 20, 12, 7.5), (75, 85, 22, 14, 9.0), (85, 95, 25, 14, 9.0), (95, 110, 28, 16, 10.0), (110, 130, 32, 18, 11.0), (130, 150, 36, 20, 12.0), (150, 170, 40, 22, 13.0), ];
    public static readonly List<double> longueursClavette = [6, 8, 10, 12, 14, 16, 18, 20, 22, 25, 28, 32, 36, 40, 45, 50, 56, 63, 70, 80, 90, 100, 110, 125, 140, 160, 180, 200, 220, 250, 280, 320, 360, 400];
    public sealed class ClavetteParallele : Calculator {
        public override string id => "meca.clavette";
        public override string title => "Clavette parallèle";
        public override Category category => Cat.mecanique;
        public override string summary => "Section b × h d'une clavette parallèle selon le diamètre d'arbre, et longueur minimale par la pression de matage.";
        public override List<string> references => ["DIN 6885-1:1968 / ISO 773:1969 / NF E 22-177 (clavettes parallèles, dimensions)", "DIN 6892:2012 méthode C (pression de matage simplifiée p = 2T / (d · k · l_eff))", ];
        public override List<string> limits => ["Diamètres d'arbre de 6 à 170 mm", "Pression supposée uniforme sur la hauteur portante côté moyeu k = h − t1", "Le cisaillement de la clavette, rarement dimensionnant, est vérifié avec τadm = 0,6 × padm", ];
        public override List<Field> fields => [Field.number("d", "Diamètre de l'arbre", unit: "mm", 40, min: 6.01, max: 170, step: 1, group: "Assemblage"), Field.number("T", "Couple transmis", unit: "N·m", 250, min: 0.1, max: 1e6, step: 10, group: "Assemblage"), Field.choice("forme", "Forme", [new Choice("A", "Forme A (bouts ronds)"), new Choice("B", "Forme B (bouts droits)")], "A", group: "Assemblage"), Field.number("padm", "Pression de matage admissible", unit: "MPa", 100, min: 10, max: 400, step: 5, group: "Matériaux", help: "Moyeu fonte : 50 à 70 ; acier, couple variable : 90 à 100 ; acier, couple constant : 100 à 150"), Field.number("lMoyeu", "Longueur du moyeu (0 = non limitée)", unit: "mm", 60, min: 0, max: 1000, step: 1, group: "Matériaux"), ];
        public override CalcResult compute(Inputs i) {
            var d = i.num("d");
            var T = i.num("T") * 1000;
            var p = i.num("padm");
            var lm = i.num("lMoyeu");
            if (!((d > 0) && (T > 0) && (p > 0))) {
                return CalcResult.failure("Diamètre, couple et pression admissible doivent être positifs.");
            }
            if (!((clavettes.firstV(a0 => d > a0.Item1 && d <= a0.Item2)) is {} row)) {
                return CalcResult.failure("Diamètre hors du domaine de la table (6 à 170 mm).");
            }
            var (b, h, t1) = (row.Item3, row.Item4, row.Item5);
            var k = h - t1;
            var F = 2 * T / d;
            var lEff = F / (k * p);
            var formeA = i.str("forme") == "A";
            var lMin = lEff + (formeA ? b : 0);
            var lStd = longueursClavette.firstV(a0 => a0 >= lMin && a0 >= 2 * b) ?? (longueursClavette.lastV() ?? lMin);
            var lEffStd = lStd - (formeA ? b : 0);
            var pReel = lEffStd > 0 ? F / (k * lEffStd) : double.PositiveInfinity;
            var tau = lEffStd > 0 ? F / (b * lEffStd) : double.PositiveInfinity;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Clavette", value: $"{(formeA ? "A" : "B")} {(Fmt.n(b, 0))} × {(Fmt.n(h, 0))} × {(Fmt.n(lStd, 0))}", unit: "", highlight: true), new KeyResult(label: "Longueur minimale calculée", value: Fmt.n(lMin, 1), unit: "mm"), new KeyResult(label: "Effort tangentiel F", value: Fmt.n(F / 1000, 2), unit: "kN"), new KeyResult(label: "Pression de matage avec l normalisée", value: Fmt.n(pReel, 1), unit: "MPa"), new KeyResult(label: "Profondeur dans l'arbre t1", value: Fmt.n(t1, 1), unit: "mm"), new KeyResult(label: "Hauteur portante côté moyeu", value: Fmt.n(k, 1), unit: "mm"), ];
            r.checks = [checkLE("Pression de matage", pReel, p, unit: "MPa", decimals: 1), checkLE("Cisaillement de la clavette", tau, 0.6 * p, unit: "MPa", decimals: 1), ];
            if (lm > 0) {
                r.checks.append(checkLE("Longueur de clavette ≤ longueur du moyeu", lStd, lm, unit: "mm", decimals: 0));
            }
            if (lStd > 1.6 * d) {
                r.notes.append("Longueur supérieure à 1,6 d : la répartition de pression devient très inégale, préférer deux clavettes à 180° ou un cannelé.");
            }
            r.steps = [new Step(label: "Section normalisée", formula: $"DIN 6885-1 : {(Fmt.n(row.Item1, 0))} < d ≤ {(Fmt.n(row.Item2, 0))} mm", substituted: $"d = {(Fmt.n(d))} mm", result: $"b × h = {(Fmt.n(b, 0))} × {(Fmt.n(h, 0))} mm, t1 = {(Fmt.n(t1, 1))} mm"), new Step(label: "Effort tangentiel", formula: "F = 2 T / d", substituted: $"F = 2 × {(Fmt.n(T, 0))} / {(Fmt.n(d))}", result: $"F = {(Fmt.n(F, 0))} N"), new Step(label: "Longueur portante minimale", formula: "l_eff = F / ((h − t1) × p_adm)", substituted: $"l_eff = {(Fmt.n(F, 0))} / ({(Fmt.n(k, 1))} × {(Fmt.n(p, 0))})", result: $"l_eff = {(Fmt.n(lEff, 1))} mm"), new Step(label: "Longueur totale", formula: formeA ? "l = l_eff + b (bouts ronds)" : "l = l_eff", substituted: formeA ? $"l = {(Fmt.n(lEff, 1))} + {(Fmt.n(b, 0))}" : $"l = {(Fmt.n(lEff, 1))}", result: $"l_min = {(Fmt.n(lMin, 1))} mm → longueur normalisée {(Fmt.n(lStd, 0))} mm"), new Step(label: "Contrôle", formula: "p = F / ((h − t1) × l_eff) ; τ = F / (b × l_eff)", substituted: $"l_eff = {(Fmt.n(lEffStd, 0))} mm", result: $"p = {(Fmt.n(pReel, 1))} MPa ; τ = {(Fmt.n(tau, 1))} MPa"), ];
            r.notes.append("Ajustements usuels de la rainure : clavette libre H9/D10, normale N9/JS9, serrée P9/P9.");
            return r;
        }
    }
}
