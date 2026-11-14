// Porté depuis Sources/CalculLibre/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace CalculLibre.Core;

public static partial class ElectriciteModules
{
    public static List<Calculator> all => [new ChuteTension(), new SectionCable(), new PuissanceTri(), new LongueurMaxResidentiel(), new SectionIndustrie(), new CourantCourtCircuit(), new SelectiviteDifferentiels(), new TableauElectrique(), new BusDALI(), new MoteurElectrique(), new BatterieSolaire()];
    public static double rho1(string materiau) {
        return materiau == "alu" ? 0.036 : 0.0225;
    }
    public static readonly List<double> sectionsNormalisees = [1.5, 2.5, 4, 6, 10, 16, 25, 35, 50, 70, 95, 120, 150, 185, 240, 300];
    public static readonly List<double> calibresNormalises = [1, 2, 3, 6, 10, 13, 16, 20, 25, 32, 40, 50, 63, 80, 100, 125, 160, 200, 250, 320, 400, 500, 630, 800, 1000, 1250];
    public static double? calibreSuperieur(double i) {
        return calibresNormalises.firstV(a0 => a0 >= i - 1e-9);
    }
    public static double interp(double x, List<double> xs, List<double> ys) {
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
    public static readonly Dictionary<double, List<double>> iz52HCu = new() { [1.5] = [15.5, 17.5, 18.5, 19.5, 22, 23, 24, 26, 0], [2.5] = [21, 24, 25, 27, 30, 31, 33, 36, 0], [4] = [28, 32, 34, 36, 40, 42, 45, 49, 0], [6] = [36, 41, 43, 46, 51, 54, 58, 63, 0], [10] = [50, 57, 60, 63, 70, 75, 80, 86, 0], [16] = [68, 76, 80, 85, 94, 100, 107, 115, 0], [25] = [89, 96, 101, 112, 119, 127, 138, 149, 161], [35] = [110, 119, 126, 138, 147, 158, 169, 185, 200], [50] = [134, 144, 153, 168, 179, 192, 207, 225, 242], [70] = [171, 184, 196, 213, 229, 246, 268, 289, 310], [95] = [207, 223, 238, 258, 278, 298, 328, 352, 377], [120] = [239, 259, 276, 299, 322, 346, 382, 410, 437], [150] = [0, 299, 319, 344, 371, 395, 441, 473, 504], [185] = [0, 341, 364, 392, 424, 450, 506, 542, 575], [240] = [0, 403, 430, 461, 500, 538, 599, 641, 679], [300] = [0, 464, 497, 530, 576, 621, 693, 741, 783] };
    public static readonly Dictionary<double, List<double>> iz52HAl = new() { [10] = [39, 44, 46, 49, 54, 58, 62, 67, 0], [16] = [53, 59, 61, 66, 73, 77, 84, 91, 0], [25] = [70, 73, 78, 83, 90, 97, 101, 108, 121], [35] = [86, 90, 96, 103, 112, 120, 126, 135, 150], [50] = [104, 110, 117, 125, 136, 146, 154, 164, 184], [70] = [133, 140, 150, 160, 174, 187, 198, 211, 237], [95] = [161, 170, 183, 195, 211, 227, 241, 257, 289], [120] = [186, 197, 212, 226, 245, 263, 280, 300, 337], [150] = [0, 227, 245, 261, 283, 304, 324, 346, 389], [185] = [0, 259, 280, 298, 323, 347, 371, 397, 447], [240] = [0, 305, 330, 352, 382, 409, 439, 470, 530], [300] = [0, 351, 381, 406, 440, 471, 508, 543, 613] };
    public static readonly Dictionary<string, List<int>> col52H = new() { ["B"] = [0, 1, 3, 5], ["C"] = [1, 3, 4, 6], ["E"] = [2, 4, 5, 7], ["F"] = [3, 5, 6, 8] };
    public static double? iz52H(bool alu, string lettre, bool pr, bool troisCharges, double section) {
        if (!(((col52H.get(lettre)) is {} cols) && (((alu ? iz52HAl : iz52HCu).get(section)) is {} row))) {
            return null;
        }
        var c = cols [(pr ? 2 : 0) + (troisCharges ? 0 : 1)];
        if (!((c < row.count()) && (row [c] > 0))) {
            return null;
        }
        return row [c];
    }
    public sealed class ChuteTension : Calculator {
        public override string id => "elec.chute-tension";
        public override string title => "Chute de tension";
        public override Category category => Cat.electricite;
        public override string summary => "Chute de tension en ligne d'un circuit BT mono ou triphasé, comparée aux limites NF C 15-100 § 525.";
        public override List<string> references => ["NF C 15-100 § 525 (chutes de tension admissibles)", "UTE C 15-105 § C.5 (méthode de calcul)"];
        public override List<string> limits => ["Réactance linéique prise à λ = 0,08 mΩ/m", "Température de conducteur en service normal (ρ1 = 1,25 ρ0)", "Majoration au-delà de 100 m non appliquée (calcul conservateur)"];
        public override List<Field> fields => [Field.choice("reseau", "Réseau", [new Choice("mono", "Monophasé 230 V"), new Choice("tri", "Triphasé 400 V")], "mono", group: "Circuit"), Field.choice("usage", "Usage", [new Choice("eclairage", "Éclairage"), new Choice("autre", "Autres usages")], "autre", group: "Circuit"), Field.choice("alim", "Alimentation", [new Choice("bt", "Réseau BT public (3 % / 5 %)"), new Choice("poste", "Poste privé HT/BT (6 % / 8 %)")], "bt", group: "Circuit"), Field.number("courant", "Courant d'emploi IB", unit: "A", 32, min: 0.1, step: 1, group: "Circuit"), Field.number("cosphi", "Facteur de puissance cos φ", unit: "", 1, min: 0.1, max: 1, step: 0.05, group: "Circuit"), Field.choice("materiau", "Âme", [new Choice("cuivre", "Cuivre"), new Choice("alu", "Aluminium")], "cuivre", group: "Câble"), Field.number("section", "Section S", unit: "mm²", 6, min: 0.5, group: "Câble"), Field.number("longueur", "Longueur L", unit: "m", 15, min: 0.1, step: 1, group: "Câble"), Field.number("amont", "Chute en amont", unit: "%", 0, min: 0, step: 0.5, group: "Câble", help: "Chute déjà consommée entre l'origine de l'installation et le tableau"), ];
        public override CalcResult compute(Inputs i) {
            var tri = i.str("reseau") == "tri";
            var U = tri ? 400.0 : 230.0;
            var b = tri ? 1.0 : 2.0;
            var rho = rho1(i.str("materiau"));
            var L = i.num("longueur");
            var S = i.num("section");
            var IB = i.num("courant");
            var cos = min(max(i.num("cosphi"), 0), 1);
            var sin = (1 - cos * cos).squareRoot();
            var lambda = 0.08e-3;
            if (!((S > 0) && (L > 0) && (IB > 0))) {
                return CalcResult.failure("Section, longueur et courant doivent être positifs.");
            }
            var Uref = tri ? U / 3.0.squareRoot() : U;
            var u = b * (rho * L / S * cos + lambda * L * sin) * IB;
            var dU = 100 * u / Uref;
            var total = dU + i.num("amont");
            var eclairage = i.str("usage") == "eclairage";
            var poste = i.str("alim") == "poste";
            double lim = poste ? (eclairage ? 6 : 8) : (eclairage ? 3 : 5);
            var Lmax = (lim - i.num("amont")) / 100 * Uref / (b * (rho / S * cos + lambda * sin) * IB);
            var pj = (tri ? 3.0 : 2.0) * rho * L / S * IB * IB;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Chute de tension totale", value: Fmt.n(total, 2), unit: "%", highlight: true), new KeyResult(label: "Chute en volts", value: Fmt.n(u, 2), unit: "V"), new KeyResult(label: "Tension à l'arrivée", value: Fmt.n(U - (tri ? u * 3.0.squareRoot() : u), 1), unit: "V"), new KeyResult(label: "Longueur max pour cette section", value: Fmt.n(max(0, Lmax), 0), unit: "m"), new KeyResult(label: "Pertes Joule", value: Fmt.n(pj, 0), unit: "W"), ];
            r.checks = [checkLE("Chute de tension ΔU (amont inclus)", total, lim, unit: "%", decimals: 2, warnAbove: 0.9)];
            r.steps = [new Step(label: "Résistivité de calcul (UTE C 15-105)", formula: "ρ1 = 1,25 × ρ0", substituted: "", result: $"ρ1 = {(Fmt.n(rho, 4))} Ω·mm²/m"), new Step(label: "Chute de tension en volts", formula: "u = b × (ρ1 × L / S × cos φ + λ × L × sin φ) × IB", substituted: $"u = {(Fmt.n(b, 0))} × ({(Fmt.n(rho, 4))} × {(Fmt.n(L))} / {(Fmt.n(S))} × {(Fmt.n(cos, 2))} + 0,00008 × {(Fmt.n(L))} × {(Fmt.n(sin, 2))}) × {(Fmt.n(IB))}", result: $"u = {(Fmt.n(u, 2))} V"), new Step(label: "Chute relative", formula: "ΔU = 100 × u / U0" + (tri ? "  (U0 = 400/√3 = 230,9 V)" : ""), substituted: $"ΔU = 100 × {(Fmt.n(u, 2))} / {(Fmt.n(Uref, 1))}", result: $"ΔU = {(Fmt.n(dU, 2))} %  →  total avec amont = {(Fmt.n(total, 2))} %"), ];
            List<List<string>> rows = [];
            int? hl = default;
            foreach (var (k, s) in sectionsNormalisees.prefix(12).enumerated()) {
                var uu = b * (rho * L / s * cos + lambda * L * sin) * IB;
                var d = 100 * uu / Uref + i.num("amont");
                if (abs(s - S) < 0.01) {
                    hl = k;
                }
                rows.append([Fmt.u(s, "mm²"), Fmt.u(uu, "V", 2), Fmt.pct(d, 2), d <= lim ? "Conforme" : "Non conforme"]);
            }
            r.tables = [new ResultTable(title: "Comparaison selon la section", headers: ["Section", "u", "ΔU total", "Statut"], rows: rows, highlightRow: hl)];
            r.notes = [$"Limite retenue : {(Fmt.n(lim, 0))} % ({(eclairage ? "éclairage" : "autres usages")}, {(poste ? "poste privé" : "réseau BT public")}).", "La section doit aussi vérifier le courant admissible Iz et la protection (calculateur « Section de câble »)."];
            return r;
        }
    }
    public sealed class SectionCable : Calculator {
        public override string id => "elec.section-cable";
        public override string title => "Section de câble";
        public override Category category => Cat.electricite;
        public override string summary => "Section minimale d'un circuit selon le calibre de protection, le courant admissible et la chute de tension.";
        public override List<string> references => ["NF C 15-100 § 523 (courants admissibles) — valeurs IEC 60364-5-52 tableaux B.52.2 à B.52.5", "NF C 15-100 § 433 (protection contre les surcharges, In ≤ Iz)", "NF C 15-100 § 525 (chute de tension)", "UTE C 15-105 (méthodes de calcul)"];
        public override List<string> limits => ["Courants admissibles : méthode de référence choisie, PVC 2 conducteurs chargés (mono) ou 3 (tri), 30 °C", "Facteurs de correction de groupement et de température à appliquer en saisie (k global)", "Protection par disjoncteur (k2 = 1,45) ; pour un fusible gG utiliser le calculateur « Section de câble en industrie »", "Aluminium : Iz pris égal à 0,78 × Iz cuivre (approximation), sections ≥ 10 mm²", "Chute de tension calculée au calibre In (majorant)"];
        public override List<Field> fields => [Field.choice("reseau", "Réseau", [new Choice("mono", "Monophasé 230 V"), new Choice("tri", "Triphasé 400 V")], "mono", group: "Circuit"), Field.number("in", "Calibre de protection In", unit: "A", 16, min: 1, step: 1, group: "Circuit"), Field.choice("usage", "Usage", [new Choice("eclairage", "Éclairage (3 %)"), new Choice("autre", "Autres usages (5 %)")], "autre", group: "Circuit"), Field.number("longueur", "Longueur", unit: "m", 25, min: 0.1, step: 1, group: "Circuit"), Field.number("cosphi", "cos φ", unit: "", 1, min: 0.1, max: 1, step: 0.05, group: "Circuit"), Field.choice("materiau", "Âme", [new Choice("cuivre", "Cuivre"), new Choice("alu", "Aluminium")], "cuivre", group: "Pose"), Field.choice("pose", "Méthode de référence", [new Choice("B", "B — conduit en apparent ou encastré maçonnerie"), new Choice("A1", "A1 — conduit dans paroi isolante"), new Choice("C", "C — fixé sur paroi"), new Choice("E", "E — chemin de câbles perforé")], "B", group: "Pose"), Field.number("k", "Facteur de correction global k", unit: "", 1, min: 0.3, max: 1.2, step: 0.05, group: "Pose", help: "Produit des facteurs température × groupement"), ];
        public static readonly Dictionary<string, List<(double, double, double)>> izCu = new() { ["A1"] = [(1.5, 14.5, 13.5), (2.5, 19.5, 18), (4, 26, 24), (6, 34, 31), (10, 46, 42), (16, 61, 56), (25, 80, 73), (35, 99, 89), (50, 119, 108), (70, 151, 136), (95, 182, 164), (120, 210, 188), (150, 240, 216), (185, 273, 245), (240, 321, 286), (300, 367, 328)], ["B"] = [(1.5, 17.5, 15.5), (2.5, 24, 21), (4, 32, 28), (6, 41, 36), (10, 57, 50), (16, 76, 68), (25, 101, 89), (35, 125, 110), (50, 151, 134), (70, 192, 171), (95, 232, 207), (120, 269, 239), (150, 300, 262), (185, 341, 296), (240, 400, 346), (300, 458, 394)], ["C"] = [(1.5, 19.5, 17.5), (2.5, 27, 24), (4, 36, 32), (6, 46, 41), (10, 63, 57), (16, 85, 76), (25, 112, 96), (35, 138, 119), (50, 168, 144), (70, 213, 184), (95, 258, 223), (120, 299, 259), (150, 344, 299), (185, 392, 341), (240, 461, 403), (300, 530, 464)], ["E"] = [(1.5, 22, 18.5), (2.5, 30, 25), (4, 40, 34), (6, 51, 43), (10, 70, 60), (16, 94, 80), (25, 119, 101), (35, 148, 126), (50, 180, 153), (70, 232, 196), (95, 282, 238), (120, 328, 276), (150, 379, 319), (185, 434, 364), (240, 514, 430), (300, 593, 497)] };
        public override CalcResult compute(Inputs i) {
            var tri = i.str("reseau") == "tri";
            var alu = i.str("materiau") == "alu";
            var In = i.num("in");
            var L = i.num("longueur");
            var k = max(0.1, i.num("k"));
            var cos = min(max(i.num("cosphi"), 0.05), 1);
            var sin = (1 - cos * cos).squareRoot();
            var rho = rho1(i.str("materiau"));
            var b = tri ? 1.0 : 2.0;
            var U0 = 230.0;
            var lim = i.str("usage") == "eclairage" ? 3.0 : 5.0;
            if (!((In > 0) && (L > 0))) {
                return CalcResult.failure("Calibre et longueur doivent être positifs.");
            }
            var pose = izCu.get(i.str("pose")) != null ? i.str("pose") : "B";
            var table = izCu.get(pose) ?? [];
            var ka = alu ? 0.78 : 1.0;
            double iz((double, double, double) row) {
                return (tri ? row.Item3 : row.Item2) * ka * k;
            }
            double du(double s) {
                return 100 * b * (rho * L / s * cos + 0.08e-3 * L * sin) * In / U0;
            }
            List<List<string>> rows = [];
            (double, double, double)? chosen = default;
            int? hl = default;
            foreach (var row in table) {
                if (alu && row.Item1 < 10) {
                    continue;
                }
                var okIz = iz(row) >= In;
                var okDu = du(row.Item1) <= lim;
                if (chosen == null && okIz && okDu) {
                    chosen = row;
                    hl = rows.count();
                }
                rows.append([Fmt.u(row.Item1, "mm²"), Fmt.u(iz(row), "A", 1), Fmt.pct(du(row.Item1), 2), okIz && okDu ? "OK" : (!okIz ? "Iz insuffisant" : "ΔU trop forte")]);
            }
            if (!((chosen) is {} s)) {
                return CalcResult.failure("Aucune section jusqu'à 300 mm² ne convient : réduire la longueur ou fractionner le circuit.");
            }
            var sIz = table.firstV(a0 => (!alu || a0.Item1 >= 10) && iz(a0) >= In)?.Item1 ?? s.Item1;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Section retenue", value: Fmt.n(s.Item1), unit: "mm²", highlight: true), new KeyResult(label: "Courant admissible Iz corrigé", value: Fmt.n(iz(s), 1), unit: "A"), new KeyResult(label: "Chute de tension à In", value: Fmt.n(du(s.Item1), 2), unit: "%"), new KeyResult(label: "Section mini thermique", value: Fmt.n(sIz), unit: "mm²"), ];
            r.checks = [checkGE("Courant admissible Iz ≥ In", iz(s), In, unit: "A", decimals: 1), checkLE("Chute de tension ΔU", du(s.Item1), lim, unit: "%", decimals: 2), ];
            r.steps = [new Step(label: "Condition de protection contre les surcharges (disjoncteur)", formula: "In ≤ Iz × k", substituted: $"{(Fmt.n(In))} A ≤ {(Fmt.n(tri ? s.Item3 : s.Item2, 1))}{(alu ? " × 0,78" : "")} × {(Fmt.n(k, 2))}", result: $"Iz' = {(Fmt.n(iz(s), 1))} A"), new Step(label: "Chute de tension à In", formula: "ΔU = 100 × b × (ρ1 L/S cos φ + λ L sin φ) × In / U0", substituted: $"ΔU = 100 × {(Fmt.n(b, 0))} × ({(Fmt.n(rho, 4))} × {(Fmt.n(L))} / {(Fmt.n(s.Item1))} × {(Fmt.n(cos, 2))} + …) × {(Fmt.n(In))} / 230", result: $"ΔU = {(Fmt.n(du(s.Item1), 2))} %"), ];
            r.tables = [new ResultTable(title: $"Sections candidates (méthode {(pose)})", headers: ["Section", "Iz corrigé", "ΔU", "Statut"], rows: rows, highlightRow: hl)];
            if (!tri && In <= 32) {
                r.notes = ["Rappel NF C 15-100 § 771 (logement) : 1,5 mm² → disjoncteur 16 A, 2,5 mm² → disjoncteur 20 A, 6 mm² → disjoncteur 32 A ; vérifier la section minimale du circuit type (calculateur « Longueur maximale — circuits du logement »)."];
            }
            return r;
        }
    }
    public sealed class PuissanceTri : Calculator {
        public override string id => "elec.puissance";
        public override string title => "Puissance et intensité";
        public override Category category => Cat.electricite;
        public override string summary => "Conversion puissance ↔ intensité en mono ou triphasé, puissances active, réactive et apparente.";
        public override List<string> references => ["Relations électrotechniques usuelles (P = √3 U I cos φ)"];
        public override List<Field> fields => [Field.choice("reseau", "Réseau", [new Choice("mono", "Monophasé"), new Choice("tri", "Triphasé")], "tri"), Field.number("u", "Tension U (entre phases en tri)", unit: "V", 400, min: 1), Field.choice("mode", "Je connais", [new Choice("p", "La puissance active P"), new Choice("i", "L'intensité I")], "p"), Field.number("p", "Puissance active P", unit: "kW", 10, min: 0), Field.number("i", "Intensité I", unit: "A", 16, min: 0), Field.number("cosphi", "cos φ", unit: "", 0.9, min: 0.05, max: 1, step: 0.05), Field.number("rendement", "Rendement η (moteur)", unit: "%", 100, min: 1, max: 100), ];
        public override CalcResult compute(Inputs i) {
            var tri = i.str("reseau") == "tri";
            var U = i.num("u");
            var cos = min(i.num("cosphi"), 1);
            var eta = min(i.num("rendement"), 100) / 100;
            var kk = tri ? 3.0.squareRoot() : 1.0;
            if (!((U > 0) && (cos > 0) && (eta > 0))) {
                return CalcResult.failure("Tension, cos φ et rendement doivent être positifs.");
            }
            var P = i.num("p") * 1000;
            var I = i.num("i");
            if (i.str("mode") == "p") {
                I = P / (kk * U * cos * eta);
            } else {
                P = kk * U * I * cos * eta;
            }
            var S = kk * U * I;
            var Q = S * (1 - cos * cos).squareRoot();
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Intensité I", value: Fmt.n(I, 2), unit: "A", highlight: i.str("mode") == "p"), new KeyResult(label: "Puissance utile P", value: Fmt.n(P / 1000, 2), unit: "kW", highlight: i.str("mode") == "i"), new KeyResult(label: "Puissance apparente S", value: Fmt.n(S / 1000, 2), unit: "kVA"), new KeyResult(label: "Puissance réactive Q", value: Fmt.n(Q / 1000, 2), unit: "kvar"), ];
            r.steps = [new Step(label: "Relation puissance / intensité", formula: tri ? "P = √3 × U × I × cos φ × η" : "P = U × I × cos φ × η", substituted: $"{(Fmt.n(P / 1000, 2))} kW = {(tri ? "1,732 × " : "")}{(Fmt.n(U))} × {(Fmt.n(I, 2))} × {(Fmt.n(cos, 2))} × {(Fmt.n(eta, 2))}", result: $"I = {(Fmt.n(I, 2))} A")];
            if (eta < 1) {
                r.notes = [$"Avec η < 100 %, P est la puissance utile (mécanique) ; la puissance absorbée vaut P / η = {(Fmt.n(P / eta / 1000, 2))} kW."];
            }
            return r;
        }
    }
    public sealed class CircuitType {
        public string id;
        public string label;
        public double section;
        public double inMax;
        public string ddr;
        public CircuitType(string id, string label, double section, double inMax, string ddr) {
            this.id = id;
            this.label = label;
            this.section = section;
            this.inMax = inMax;
            this.ddr = ddr;
        }
    }
    public static readonly List<CircuitType> circuitsTypes = [new CircuitType(id: "eclairage", label: "Éclairage (8 points max)", section: 1.5, inMax: 16, ddr: "30 mA type AC (A conseillé)"), new CircuitType(id: "prises15", label: "Prises 16 A (8 socles max)", section: 1.5, inMax: 16, ddr: "30 mA type AC (A conseillé)"), new CircuitType(id: "prises25", label: "Prises 16 A (12 socles max)", section: 2.5, inMax: 20, ddr: "30 mA type AC (A conseillé)"), new CircuitType(id: "commandees", label: "Prises commandées", section: 1.5, inMax: 16, ddr: "30 mA type AC (A conseillé)"), new CircuitType(id: "volets", label: "Volets roulants", section: 1.5, inMax: 16, ddr: "30 mA type AC (A conseillé)"), new CircuitType(id: "plaque", label: "Plaque de cuisson / cuisinière mono", section: 6, inMax: 32, ddr: "30 mA type A"), new CircuitType(id: "cuisinetri", label: "Cuisinière / plaque triphasée", section: 2.5, inMax: 20, ddr: "30 mA type A"), new CircuitType(id: "four", label: "Four (circuit spécialisé)", section: 2.5, inMax: 20, ddr: "30 mA type AC (A conseillé)"), new CircuitType(id: "lavelinge", label: "Lave-linge", section: 2.5, inMax: 20, ddr: "30 mA type A"), new CircuitType(id: "lavevaisselle", label: "Lave-vaisselle", section: 2.5, inMax: 20, ddr: "30 mA type AC (A conseillé)"), new CircuitType(id: "sechelinge", label: "Sèche-linge", section: 2.5, inMax: 20, ddr: "30 mA type AC (A conseillé)"), new CircuitType(id: "congel", label: "Congélateur (prise dédiée)", section: 2.5, inMax: 20, ddr: "30 mA (type Hpi/Si conseillé)"), new CircuitType(id: "ce", label: "Chauffe-eau électrique", section: 2.5, inMax: 20, ddr: "30 mA type AC (A conseillé)"), new CircuitType(id: "chauf35", label: "Chauffage ≤ 3 500 W (230 V)", section: 1.5, inMax: 16, ddr: "30 mA type AC (A conseillé)"), new CircuitType(id: "chauf45", label: "Chauffage ≤ 4 500 W (230 V)", section: 2.5, inMax: 20, ddr: "30 mA type AC (A conseillé)"), new CircuitType(id: "vmc", label: "VMC", section: 1.5, inMax: 2, ddr: "30 mA type AC (A conseillé)"), new CircuitType(id: "ve", label: "Borne de recharge VE 7,4 kW (32 A)", section: 10, inMax: 40, ddr: "30 mA type A-EV ou B (7-722)"), ];
    public sealed class LongueurMaxResidentiel : Calculator {
        public override string id => "elec.longueur-max";
        public override string title => "Longueur maximale — circuits du logement";
        public override Category category => Cat.electricite;
        public override string summary => "Longueur maximale d'un circuit résidentiel pour respecter la chute de tension, avec rappel des 17 circuits types NF C 15-100.";
        public override List<string> references => ["NF C 15-100 § 525 (chutes de tension : 3 % éclairage, 5 % autres usages)", "NF C 15-100 partie 7-771 (locaux d'habitation, sections et protections des circuits)", "NF C 15-100 partie 7-722 (alimentation des véhicules électriques)", "UTE C 15-105 § C.5 (ρ1 = 1,25 ρ0)"];
        public override List<string> limits => ["Formule simplifiée sans réactance (cos φ = 1), valable pour les sections domestiques ≤ 16 mm²", "Longueur aller du circuit (le facteur k tient compte du retour en monophasé)", "Les sections et calibres du tableau sont les minima / maxima usuels ; une note de calcul spécifique peut imposer davantage"];
        public override List<Field> fields { get {
                var cs = circuitsTypes.map(a0 => new Choice(a0.id, $"{(a0.label)} — {(Fmt.n(a0.section))} mm² / {(Fmt.n(a0.inMax))} A"));
                cs.append(new Choice("autre", "Autre circuit (sans vérification de circuit type)"));
                return [Field.choice("circuit", "Circuit type", cs, "eclairage", group: "Circuit"), Field.choice("reseau", "Réseau", [new Choice("mono", "Monophasé 230 V"), new Choice("tri", "Triphasé 400 V")], "mono", group: "Circuit"), Field.number("in", "Calibre du disjoncteur In", unit: "A", 16, min: 1, step: 1, group: "Circuit"), Field.number("ib", "Courant de calcul I", unit: "A", 10, min: 0.1, step: 1, group: "Circuit", help: "Courant d'emploi réellement appelé (IB). Saisir In pour un calcul majorant."), Field.choice("limite", "Chute admissible", [new Choice("3", "3 % — éclairage (réseau BT public)"), new Choice("5", "5 % — autres usages (réseau BT public)"), new Choice("6", "6 % — éclairage (poste privé)"), new Choice("8", "8 % — autres usages (poste privé)")], "3", group: "Circuit"), Field.number("amont", "Chute en amont", unit: "%", 0, min: 0, step: 0.5, group: "Circuit"), Field.choice("materiau", "Âme", [new Choice("cuivre", "Cuivre (ρ1 = 0,0225)"), new Choice("alu", "Aluminium (ρ1 = 0,036)")], "cuivre", group: "Câble"), Field.choice("section", "Section S", sectionsNormalisees.prefix(9).map(a0 => new Choice(Str(a0), $"{(Fmt.n(a0))} mm²")), "1.5", group: "Câble"), Field.number("longueur", "Longueur prévue (0 = non vérifiée)", unit: "m", 0, min: 0, step: 1, group: "Câble"), ];
        } }
        public override CalcResult compute(Inputs i) {
            var tri = i.str("reseau") == "tri";
            var k = tri ? 3.0.squareRoot() : 2.0;
            var U = tri ? 400.0 : 230.0;
            var rho = rho1(i.str("materiau"));
            var S = Double(i.str("section")) ?? 0;
            var I = i.num("ib");
            var In = i.num("in");
            var lim = Double(i.str("limite")) ?? 3;
            var amont = i.num("amont");
            if (!((S > 0) && (I > 0) && (In > 0))) {
                return CalcResult.failure("Section, courant et calibre doivent être positifs.");
            }
            if (!(lim > amont)) {
                return CalcResult.failure("La chute en amont consomme déjà toute la chute admissible.");
            }
            var u = (lim - amont) / 100 * U;
            double lmax(double s, double cur) {
                return u * s / (k * rho * cur);
            }
            var L = lmax(S, I);
            var LIn = lmax(S, In);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Longueur maximale", value: Fmt.n(L, 0), unit: "m", highlight: true), new KeyResult(label: "Chute admissible u", value: Fmt.n(u, 2), unit: "V"), new KeyResult(label: "Longueur max au calibre In", value: Fmt.n(LIn, 0), unit: "m"), ];
            var ct = circuitsTypes.first(a0 => a0.id == i.str("circuit"));
            if (ct != null) {
                r.checks.append(checkGE($"Section ≥ section mini du circuit « {(ct.label)} »", S, ct.section, unit: "mm²"));
                r.checks.append(checkLE("Calibre In ≤ calibre maxi du circuit", In, ct.inMax, unit: "A"));
            }
            r.checks.append(checkLE("Courant de calcul I ≤ In", I, In, unit: "A"));
            var Lp = i.num("longueur");
            if (Lp > 0) {
                r.checks.append(checkLE("Longueur prévue ≤ Lmax", Lp, L, unit: "m", decimals: 0, warnAbove: 0.9));
            }
            if (i.str("materiau") == "alu" && S < 10) {
                r.checks.append(new Check(label: "Aluminium : section ≥ 10 mm²", computed: Fmt.u(S, "mm²"), limit: "≥ 10 mm²", status: Status.fail));
            }
            r.steps = [new Step(label: "Chute de tension disponible", formula: "u = (ΔU% − ΔU amont) / 100 × U", substituted: $"u = ({(Fmt.n(lim))} − {(Fmt.n(amont))}) / 100 × {(Fmt.n(U))}", result: $"u = {(Fmt.n(u, 2))} V"), new Step(label: "Longueur maximale (k = 2 en mono, √3 en tri)", formula: "Lmax = u × S / (k × ρ1 × I)", substituted: $"Lmax = {(Fmt.n(u, 2))} × {(Fmt.n(S))} / ({(Fmt.n(k, 3))} × {(Fmt.n(rho, 4))} × {(Fmt.n(I))})", result: $"Lmax = {(Fmt.n(L, 1))} m"), ];
            List<List<string>> rows = [];
            int? hl = default;
            foreach (var s in sectionsNormalisees.prefix(9)) {
                if (abs(s - S) < 0.01) {
                    hl = rows.count();
                }
                rows.append([Fmt.u(s, "mm²"), Fmt.u(lmax(s, I), "m", 0), Fmt.u(lmax(s, In), "m", 0)]);
            }
            r.tables = [new ResultTable(title: $"Longueurs maximales par section ({(Fmt.n(lim))} %, {(tri ? "tri 400 V" : "mono 230 V")})", headers: ["Section", $"Lmax à I = {(Fmt.n(I))} A", $"Lmax à In = {(Fmt.n(In))} A"], rows: rows, highlightRow: hl), new ResultTable(title: "Circuits types NF C 15-100 (logement, cuivre)", headers: ["Circuit", "Section mini", "Disjoncteur maxi", "Protection différentielle"], rows: circuitsTypes.map(a0 => new[] { a0.label, Fmt.u(a0.section, "mm²"), Fmt.u(a0.inMax, "A"), a0.ddr }.ToList()), highlightRow: circuitsTypes.firstIndex(a0 => a0.id == i.str("circuit"))), ];
            r.notes = ["Chauffage : 4 mm² / 25 A jusqu'à 5 750 W et 6 mm² / 32 A jusqu'à 7 250 W en 230 V.", "Borne VE 7,4 kW (32 A) : circuit dédié 10 mm² protégé par disjoncteur 40 A, DDR 30 mA type A-EV ou B (NF C 15-100 7-722) ; prise renforcée 16 A : 2,5 mm² / 20 A.", "Types de DDR selon NF C 15-100 amendement A5 : type A obligatoire pour plaque de cuisson et lave-linge ; la révision 2024 de la norme généralise le type A — vérifier la version applicable au chantier.", ];
            return r;
        }
    }
    public sealed class SectionIndustrie : Calculator {
        public override string id => "elec.section-industrie";
        public override string title => "Section de câble en industrie";
        public override Category category => Cat.electricite;
        public override string summary => "Détermination complète d'une canalisation : lettre de sélection, facteurs K1, K2, K3, courant admissible Iz et chute de tension.";
        public override List<string> references => ["NF C 15-100 § 523, tableau 52H (courants admissibles, lettres B, C, E, F)", "NF C 15-100 § 433 (In ≤ Iz pour disjoncteur, Iz ≥ k3 × In pour fusible gG)", "IEC 60364-5-52 tableaux B.52.14 (température), B.52.17 et B.52.20 (groupement, couches), annexe E (harmoniques)", "UTE C 15-105 § B et C (méthode de détermination des sections)", "NF C 15-100 § 525 (chute de tension)"];
        public override List<string> limits => ["Câbles posés à l'air (lettres B, C, E, F) ; pose enterrée (lettre D, tableau 52J) non traitée", "Facteurs K2 pour câbles jointifs ; au-delà de 9 circuits en couche simple, pas de réduction supplémentaire", "Harmoniques : taux d'harmonique 3 limité à 33 % (au-delà, dimensionner sur le courant de neutre)", "Contraintes thermiques de court-circuit et longueur protégée à vérifier séparément (calculateur Icc)"];
        public override List<Field> fields => [Field.choice("reseau", "Réseau", [new Choice("mono", "Monophasé 230 V (2 conducteurs chargés)"), new Choice("tri", "Triphasé 400 V (3 conducteurs chargés)")], "tri", group: "Circuit"), Field.number("ib", "Courant d'emploi IB", unit: "A", 100, min: 0.1, step: 1, group: "Circuit"), Field.number("cosphi", "cos φ", unit: "", 0.85, min: 0.1, max: 1, step: 0.05, group: "Circuit"), Field.number("longueur", "Longueur L", unit: "m", 80, min: 0.1, step: 1, group: "Circuit"), Field.choice("limite", "Chute admissible", [new Choice("3", "3 % (éclairage, BT public)"), new Choice("5", "5 % (autres, BT public)"), new Choice("6", "6 % (éclairage, poste privé)"), new Choice("8", "8 % (autres, poste privé)")], "5", group: "Circuit"), Field.number("amont", "Chute en amont", unit: "%", 0, min: 0, step: 0.5, group: "Circuit"), Field.choice("protection", "Protection", [new Choice("disj", "Disjoncteur"), new Choice("fus", "Fusible gG")], "disj", group: "Protection"), Field.number("in", "Calibre In (0 = calibre normalisé ≥ IB)", unit: "A", 0, min: 0, step: 1, group: "Protection"), Field.choice("materiau", "Âme", [new Choice("cuivre", "Cuivre"), new Choice("alu", "Aluminium")], "cuivre", group: "Câble"), Field.choice("isolant", "Isolant", [new Choice("pvc", "PVC (70 °C)"), new Choice("pr", "PR / EPR (90 °C)")], "pr", group: "Câble"), Field.choice("lettre", "Lettre de sélection (mode de pose)", [new Choice("B", "B — sous conduit, goulotte, vide de construction"), new Choice("C", "C — fixé sur paroi, câble multiconducteur"), new Choice("E", "E — câble multiconducteur sur chemin perforé, échelle, à l'air libre"), new Choice("F", "F — câbles monoconducteurs sur chemin perforé, à l'air libre")], "E", group: "Pose"), Field.number("temp", "Température ambiante", unit: "°C", 40, min: 10, max: 80, step: 5, group: "Pose"), Field.choice("dispo", "Disposition des circuits groupés", [new Choice("faisceau", "Enfermés, en faisceau, noyés"), new Choice("paroi", "Simple couche sur mur ou plancher"), new Choice("plafond", "Simple couche au plafond"), new Choice("perfore", "Simple couche sur chemin perforé"), new Choice("echelle", "Simple couche sur échelle à câbles, corbeaux")], "perfore", group: "Pose"), Field.number("ncircuits", "Nombre de circuits jointifs", unit: "", 3, min: 1, max: 20, step: 1, group: "Pose"), Field.choice("couches", "Nombre de couches (chemins de câbles)", [new Choice("1", "1"), new Choice("2", "2"), new Choice("3", "3"), new Choice("4", "4 ou 5"), new Choice("6", "6 à 8"), new Choice("9", "9 et plus")], "1", group: "Pose"), Field.choice("harmo", "Taux d'harmonique 3 (tri + neutre)", [new Choice("0", "0 à 15 %"), new Choice("15", "15 à 33 % (facteur 0,86)")], "0", group: "Pose"), Field.number("kplus", "Facteur complémentaire", unit: "", 1, min: 0.3, max: 1, step: 0.05, group: "Pose", help: "Autre réduction éventuelle (rayonnement solaire, conduit dans paroi isolante…)"), ];
        public static readonly List<double> tK = [10, 15, 20, 25, 30, 35, 40, 45, 50, 55, 60, 65, 70, 75, 80];
        public static readonly List<double> k1PVC = [1.22, 1.17, 1.12, 1.06, 1.00, 0.94, 0.87, 0.79, 0.71, 0.61, 0.50];
        public static readonly List<double> k1PR = [1.15, 1.12, 1.08, 1.04, 1.00, 0.96, 0.91, 0.87, 0.82, 0.76, 0.71, 0.65, 0.58, 0.50, 0.41];
        public static readonly List<double> nK2 = [1, 2, 3, 4, 5, 6, 7, 8, 9, 12, 16, 20];
        public static readonly Dictionary<string, List<double>> k2 = new() { ["faisceau"] = [1.00, 0.80, 0.70, 0.65, 0.60, 0.57, 0.54, 0.52, 0.50, 0.45, 0.41, 0.38], ["paroi"] = [1.00, 0.85, 0.79, 0.75, 0.73, 0.72, 0.72, 0.71, 0.70], ["plafond"] = [0.95, 0.81, 0.72, 0.68, 0.66, 0.64, 0.63, 0.62, 0.61], ["perfore"] = [1.00, 0.88, 0.82, 0.77, 0.75, 0.73, 0.73, 0.72, 0.72], ["echelle"] = [1.00, 0.87, 0.82, 0.80, 0.80, 0.79, 0.79, 0.78, 0.78] };
        public static readonly Dictionary<string, double> kCouches = new() { ["1"] = 1.00, ["2"] = 0.80, ["3"] = 0.73, ["4"] = 0.70, ["6"] = 0.68, ["9"] = 0.66 };
        public override CalcResult compute(Inputs i) {
            var tri = i.str("reseau") == "tri";
            var alu = i.str("materiau") == "alu";
            var pr = i.str("isolant") == "pr";
            var lettre = col52H.get(i.str("lettre")) != null ? i.str("lettre") : "E";
            var IB = i.num("ib");
            var L = i.num("longueur");
            var cos = min(max(i.num("cosphi"), 0.05), 1);
            var sin = (1 - cos * cos).squareRoot();
            var theta = i.num("temp");
            var lim = Double(i.str("limite")) ?? 5;
            var amont = i.num("amont");
            if (!((IB > 0) && (L > 0))) {
                return CalcResult.failure("Courant d'emploi et longueur doivent être positifs.");
            }
            var thetaMax = pr ? 80.0 : 60.0;
            if (!((theta >= 10) && (theta <= thetaMax))) {
                return CalcResult.failure($"Température ambiante hors du tableau (10 à {(Fmt.n(thetaMax))} °C pour l'isolant choisi).");
            }
            var In = i.num("in");
            if (In <= 0) {
                if (!((calibreSuperieur(IB)) is {} c_)) {
                    return CalcResult.failure("Courant d'emploi supérieur au plus grand calibre tabulé (1 250 A).");
                }
                In = c_;
            }
            var fusible = i.str("protection") == "fus";
            double k3f = fusible ? (In <= 10 ? 1.31 : (In <= 25 ? 1.21 : 1.10)) : 1.0;
            var Iz0 = k3f * In;
            var K1 = interp(theta, toList(tK.prefix((pr ? k1PR : k1PVC).count())), pr ? k1PR : k1PVC);
            var k2row = k2.get(i.str("dispo")) ?? k2.get("perfore") ?? [1];
            var n = max(1, i.num("ncircuits").rounded(FloatingPointRoundingRule.up));
            var K2 = k2row.lastV() ?? 1;
            foreach (var (idx, nn) in nK2.enumerated()) {
                if (!(idx < k2row.count() && n <= nn)) continue;
                K2 = k2row [idx];
                break;
            }
            var surChemin = lettre == "E" || lettre == "F";
            var kc = surChemin ? (kCouches.getV(i.str("couches")) ?? 1) : 1;
            var kh = (tri && i.str("harmo") == "15") ? 0.86 : 1.0;
            var kplus = min(max(i.num("kplus"), 0.1), 1);
            var K3 = kc * kh * kplus;
            var K = K1 * K2 * K3;
            if (!(K > 0)) {
                return CalcResult.failure("Facteur de correction nul.");
            }
            var IzReq = Iz0 / K;
            var rho = rho1(i.str("materiau"));
            var b = tri ? 1.0 : 2.0;
            var U0 = 230.0;
            double du(double s) {
                return 100 * b * (rho * L / s * cos + 0.08e-3 * L * sin) * IB / U0 + amont;
            }
            List<List<string>> rows = [];
            (double s, double iz)? chosen = default;
            int? hl = default;
            double? sTherm = default;
            foreach (var s in sectionsNormalisees) {
                if (!((iz52H(alu: alu, lettre: lettre, pr: pr, troisCharges: tri, section: s)) is {} iz)) {
                    continue;
                }
                var okIz = iz >= IzReq;
                var okDu = du(s) <= lim;
                if (sTherm == null && okIz) {
                    sTherm = s;
                }
                if (chosen == null && okIz && okDu) {
                    chosen = (s, iz);
                    hl = rows.count();
                }
                rows.append([Fmt.u(s, "mm²"), Fmt.u(iz, "A", 1), Fmt.u(iz * K, "A", 1), Fmt.pct(du(s), 2), okIz && okDu ? "OK" : (!okIz ? "Iz insuffisant" : "ΔU trop forte")]);
            }
            if (!((chosen) is {} c)) {
                return CalcResult.failure($"Aucune section tabulée ne convient (Iz requis {(Fmt.n(IzReq, 0))} A) : mettre des câbles en parallèle, changer le mode de pose ou réduire la longueur.");
            }
            var IzCorr = c.iz * K;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Section retenue", value: Fmt.n(c.s), unit: "mm²", highlight: true), new KeyResult(label: "Calibre de protection In", value: Fmt.n(In), unit: "A"), new KeyResult(label: "Facteur global K = K1·K2·K3", value: Fmt.n(K, 3)), new KeyResult(label: "Courant admissible fictif I'z requis", value: Fmt.n(IzReq, 1), unit: "A"), new KeyResult(label: "Iz corrigé de la section", value: Fmt.n(IzCorr, 1), unit: "A"), new KeyResult(label: "Chute de tension (amont inclus)", value: Fmt.n(du(c.s), 2), unit: "%"), new KeyResult(label: "Section mini thermique", value: Fmt.n(sTherm ?? c.s), unit: "mm²"), ];
            r.checks = [checkLE("IB ≤ In", IB, In, unit: "A"), checkGE(fusible ? "Iz corrigé ≥ k3 × In (fusible gG)" : "Iz corrigé ≥ In (disjoncteur)", IzCorr, Iz0, unit: "A", decimals: 1), checkLE("Chute de tension ΔU", du(c.s), lim, unit: "%", decimals: 2, warnAbove: 0.9), ];
            var col = (pr ? "PR" : "PVC") + (tri ? "3" : "2");
            r.steps = [new Step(label: "Calibre de la protection", formula: "IB ≤ In" + (fusible ? " ; fusible gG : Iz ≥ k3 × In" : " ; disjoncteur : Iz ≥ In"), substituted: $"IB = {(Fmt.n(IB))} A → In = {(Fmt.n(In))} A" + (fusible ? $" ; k3 = {(Fmt.n(k3f, 2))}" : ""), result: $"Iz mini = {(Fmt.n(Iz0, 1))} A"), new Step(label: $"K1 — température ambiante {(Fmt.n(theta))} °C, isolant {(pr ? "PR" : "PVC")}", formula: "K1 (tableau 52K)", result: $"K1 = {(Fmt.n(K1, 3))}"), new Step(label: $"K2 — groupement de {(Fmt.n(n, 0))} circuit(s)", formula: $"K2 (tableau 52N, {(i.choiceLabel("dispo"))})", result: $"K2 = {(Fmt.n(K2, 2))}"), new Step(label: "K3 — facteurs complémentaires", formula: "K3 = k couches × k harmoniques × k complémentaire", substituted: $"K3 = {(Fmt.n(kc, 2))} × {(Fmt.n(kh, 2))} × {(Fmt.n(kplus, 2))}", result: $"K3 = {(Fmt.n(K3, 3))}"), new Step(label: "Courant admissible fictif", formula: "I'z = Iz mini / (K1 × K2 × K3)", substituted: $"I'z = {(Fmt.n(Iz0, 1))} / ({(Fmt.n(K1, 3))} × {(Fmt.n(K2, 2))} × {(Fmt.n(K3, 3))})", result: $"I'z = {(Fmt.n(IzReq, 1))} A → tableau 52H lettre {(lettre)}, colonne {(col)}"), new Step(label: "Chute de tension à IB", formula: "ΔU = 100 × b × (ρ1 L/S cos φ + λ L sin φ) × IB / U0 + ΔU amont", substituted: $"ΔU = 100 × {(Fmt.n(b, 0))} × ({(Fmt.n(rho, 4))} × {(Fmt.n(L))} / {(Fmt.n(c.s))} × {(Fmt.n(cos, 2))} + 0,00008 × {(Fmt.n(L))} × {(Fmt.n(sin, 2))}) × {(Fmt.n(IB))} / 230 + {(Fmt.n(amont))}", result: $"ΔU = {(Fmt.n(du(c.s), 2))} %"), ];
            r.tables = [new ResultTable(title: $"Sections candidates — lettre {(lettre)}, {(col)}, {(alu ? "aluminium" : "cuivre")}", headers: ["Section", "Iz tableau", "Iz corrigé", "ΔU", "Statut"], rows: rows, highlightRow: hl)];
            r.notes = ["Section du neutre : égale à la section des phases si taux d'harmonique 3 > 15 % ou S ≤ 16 mm² Cu (NF C 15-100 § 524.2).", "Vérifier ensuite la tenue au court-circuit et la longueur maximale protégée (calculateur « Courant de court-circuit »)."];
            if (alu) {
                r.notes.append("Aluminium : section minimale 10 mm² retenue (tableau 52H aluminium).");
            }
            return r;
        }
    }
    public sealed class CourantCourtCircuit : Calculator {
        public override string id => "elec.icc";
        public override string title => "Courant de court-circuit en bout de ligne";
        public override Category category => Cat.electricite;
        public override string summary => "Icc triphasé maximal et Icc minimal phase-neutre en bout de câble par la méthode des impédances, vérification du pouvoir de coupure et de la longueur protégée.";
        public override List<string> references => ["UTE C 15-105 annexe D (méthode des impédances, facteurs m = 1,05, cmax = 1,05, cmin = 0,95)", "NF EN 60909-0 (calcul des courants de court-circuit)", "NF C 15-100 § 434 (protection contre les courts-circuits) et § 411.4 (schéma TN, coupure automatique)", "NF EN 60898-1 (courbes B, C, D des disjoncteurs)"];
        public override List<string> limits => ["Réseau 230/400 V, transformateur HTA/BT ou Icc amont connu au point d'origine du câble", "Rapport Rt / Xt du transformateur pris à 0,31 ; Ra = 0,1 Xa pour le réseau HTA", "Impédances des jeux de barres et appareillages négligées (sécurité pour Icc max, défavorable pour Icc min faible)", "Icc max calculé avec ρ0 (20 °C), Icc min et longueur protégée avec ρ1 = 1,25 ρ0", "Longueur protégée : méthode conventionnelle (0,8 U0) du schéma TN"];
        public override List<Field> fields => [Field.choice("amont", "Source amont", [new Choice("transfo", "Transformateur HTA/BT"), new Choice("icc", "Icc connu à l'origine du câble")], "transfo", group: "Source"), Field.number("sn", "Puissance du transformateur Sn", unit: "kVA", 630, min: 25, step: 50, group: "Source"), Field.number("ucc", "Tension de court-circuit ucc", unit: "%", 4, min: 1, max: 10, step: 0.5, group: "Source"), Field.number("scc", "Puissance de court-circuit HTA", unit: "MVA", 500, min: 10, step: 50, group: "Source"), Field.number("iccamont", "Icc triphasé à l'origine (si connu)", unit: "kA", 10, min: 0.1, step: 1, group: "Source"), Field.choice("materiau", "Âme", [new Choice("cuivre", "Cuivre"), new Choice("alu", "Aluminium")], "cuivre", group: "Câble"), Field.number("sph", "Section des phases Sph", unit: "mm²", 95, min: 1.5, group: "Câble"), Field.number("sn2", "Section du neutre SN", unit: "mm²", 95, min: 1.5, group: "Câble"), Field.number("spe", "Section du conducteur PE", unit: "mm²", 50, min: 1.5, group: "Câble"), Field.number("longueur", "Longueur L", unit: "m", 50, min: 0.1, step: 1, group: "Câble"), Field.number("in", "Calibre du disjoncteur In", unit: "A", 160, min: 1, step: 1, group: "Protection"), Field.choice("courbe", "Déclencheur magnétique", [new Choice("B", "Courbe B (3 à 5 In)"), new Choice("C", "Courbe C (5 à 10 In)"), new Choice("D", "Courbe D (10 à 20 In)"), new Choice("reg", "Réglable (Im saisi)")], "reg", group: "Protection"), Field.number("imreg", "Seuil magnétique Im (si réglable)", unit: "× In", 10, min: 1.5, max: 20, step: 0.5, group: "Protection"), Field.number("pdc", "Pouvoir de coupure Icu", unit: "kA", 36, min: 1, step: 1, group: "Protection"), ];
        public override CalcResult compute(Inputs i) {
            var m = 1.05;
            var cmax = 1.05;
            var cmin = 0.95;
            var Un = 400.0;
            var U0 = 230.0;
            var rho0 = i.str("materiau") == "alu" ? 0.036 / 1.25 : 0.0225 / 1.25;
            var rhoMin = rho1(i.str("materiau"));
            var L = i.num("longueur");
            var Sph = i.num("sph");
            var SN = i.num("sn2");
            var Spe = i.num("spe");
            var In = i.num("in");
            if (!((L > 0) && (Sph > 0) && (SN > 0) && (Spe > 0) && (In > 0))) {
                return CalcResult.failure("Longueur, sections et calibre doivent être positifs.");
            }
            var Ra = 0.0;
            var Xa = 0.0;
            List<Step> stepsAmont = [];
            if (i.str("amont") == "transfo") {
                var Sn = i.num("sn") * 1000;
                var ucc = i.num("ucc");
                var Scc = i.num("scc") * 1e6;
                if (!((Sn > 0) && (ucc > 0) && (Scc > 0))) {
                    return CalcResult.failure("Puissance, ucc et Scc doivent être positifs.");
                }
                var Zq = (m * Un) * (m * Un) / Scc * 1000;
                var Xq = 0.995 * Zq;
                var Rq = 0.1 * Xq;
                var Zt = (m * Un) * (m * Un) / Sn * ucc / 100 * 1000;
                var Xt = Zt / (1 + 0.31 * 0.31).squareRoot();
                var Rt = 0.31 * Xt;
                Ra = Rq + Rt;
                Xa = Xq + Xt;
                stepsAmont = [new Step(label: "Réseau HTA ramené au secondaire", formula: "Zq = (m × Un)² / Scc ; Xq = 0,995 Zq ; Rq = 0,1 Xq", substituted: $"Zq = (1,05 × 400)² / {(Fmt.n(Scc / 1e6))} MVA", result: $"Rq = {(Fmt.n(Rq, 3))} mΩ ; Xq = {(Fmt.n(Xq, 3))} mΩ"), new Step(label: "Transformateur", formula: "Zt = (m × Un)² / Sn × ucc / 100 ; Rt = 0,31 Xt", substituted: $"Zt = (1,05 × 400)² / {(Fmt.n(Sn / 1000))} kVA × {(Fmt.n(ucc))} / 100", result: $"Zt = {(Fmt.n(Zt, 2))} mΩ ; Rt = {(Fmt.n(Rt, 2))} mΩ ; Xt = {(Fmt.n(Xt, 2))} mΩ"), ];
            } else {
                var Icc0a = i.num("iccamont") * 1000;
                if (!(Icc0a > 0)) {
                    return CalcResult.failure("Icc amont doit être positif.");
                }
                var Za0 = cmax * m * U0 / Icc0a * 1000;
                Xa = 0.95 * Za0;
                Ra = 0.31 * Za0;
                stepsAmont = [new Step(label: "Impédance amont déduite de l'Icc à l'origine", formula: "Za = cmax × m × U0 / Icc ; Xa ≈ 0,95 Za ; Ra ≈ 0,31 Za", substituted: $"Za = 1,05 × 1,05 × 230 / {(Fmt.n(Icc0a))}", result: $"Za = {(Fmt.n(Za0, 2))} mΩ")];
            }
            var Za = (Ra * Ra + Xa * Xa).squareRoot();
            var Icc0 = cmax * m * U0 / Za;
            var lam = 0.08;
            var Rc = rho0 * L / Sph * 1000;
            var Xc = lam * L;
            var R3 = Ra + Rc;
            var X3 = Xa + Xc;
            var Ik3 = cmax * m * U0 / (R3 * R3 + X3 * X3).squareRoot();
            var RphMin = rhoMin * L / Sph * 1000;
            var RnMin = rhoMin * L / SN * 1000;
            var R1 = Ra + RphMin + RnMin;
            var X1 = Xa + 2 * Xc;
            var Ik1 = cmin * m * U0 / (R1 * R1 + X1 * X1).squareRoot();
            double kIm = default;
            switch (i.str("courbe")) {
              case "B":
                kIm = 5;
                break;
              case "C":
                kIm = 10;
                break;
              case "D":
                kIm = 20;
                break;
              default:
                kIm = max(1, i.num("imreg"));
                break;
            }
            var Im = kIm * In;
            var mPE = Sph / Spe;
            var LmaxTN = 0.8 * U0 * Sph / (rhoMin * (1 + mPE) * Im);
            var LmaxCC = 0.8 * U0 * Sph / (rhoMin * (1 + Sph / SN) * Im);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Icc triphasé max en bout de ligne", value: Fmt.n(Ik3, 2), unit: "kA", highlight: true), new KeyResult(label: "Icc triphasé à l'origine du câble", value: Fmt.n(Icc0, 2), unit: "kA"), new KeyResult(label: "Icc mini phase-neutre en bout", value: Fmt.n(Ik1, 2), unit: "kA"), new KeyResult(label: "Seuil magnétique Im", value: Fmt.n(Im, 0), unit: "A"), new KeyResult(label: "Longueur max protégée (Ph-N)", value: Fmt.n(LmaxCC, 0), unit: "m"), new KeyResult(label: "Longueur max contacts indirects TN (Ph-PE)", value: Fmt.n(LmaxTN, 0), unit: "m"), ];
            r.checks = [checkGE("Pouvoir de coupure Icu ≥ Icc à l'origine", i.num("pdc"), Icc0, unit: "kA", decimals: 1), checkGE("Icc mini en bout ≥ seuil magnétique Im", Ik1 * 1000, Im, unit: "A", decimals: 0), checkLE("Longueur ≤ longueur protégée (court-circuit Ph-N)", L, LmaxCC, unit: "m", decimals: 0), checkLE("Longueur ≤ longueur max schéma TN (défaut Ph-PE)", L, LmaxTN, unit: "m", decimals: 0), ];
            r.steps = [.. stepsAmont, new Step(label: $"Câble (Icc max, ρ0 = {(Fmt.n(rho0, 4))} Ω·mm²/m)", formula: "Rc = ρ0 × L / Sph ; Xc = 0,08 mΩ/m × L", substituted: $"Rc = {(Fmt.n(rho0, 4))} × {(Fmt.n(L))} / {(Fmt.n(Sph))} × 1000", result: $"Rc = {(Fmt.n(Rc, 2))} mΩ ; Xc = {(Fmt.n(Xc, 2))} mΩ"), new Step(label: "Icc triphasé maximal en bout de ligne", formula: "Ik3 = cmax × m × U0 / √(ΣR² + ΣX²)", substituted: $"Ik3 = 1,05 × 1,05 × 230 / √({(Fmt.n(R3, 2))}² + {(Fmt.n(X3, 2))}²)", result: $"Ik3 = {(Fmt.n(Ik3, 2))} kA"), new Step(label: $"Icc minimal phase-neutre (ρ1 = {(Fmt.n(rhoMin, 4))})", formula: "Ik1 = cmin × m × U0 / √((Ra + Rph + RN)² + (Xa + 2 Xc)²)", substituted: $"Ik1 = 0,95 × 1,05 × 230 / √({(Fmt.n(R1, 2))}² + {(Fmt.n(X1, 2))}²)", result: $"Ik1 = {(Fmt.n(Ik1, 2))} kA"), new Step(label: "Longueur maximale protégée (méthode conventionnelle)", formula: "Lmax = 0,8 × U0 × Sph / (ρ1 × (1 + m) × Im), m = Sph / SPE (ou Sph / SN)", substituted: $"Lmax = 0,8 × 230 × {(Fmt.n(Sph))} / ({(Fmt.n(rhoMin, 4))} × (1 + {(Fmt.n(mPE, 2))}) × {(Fmt.n(Im, 0))})", result: $"Lmax TN = {(Fmt.n(LmaxTN, 0))} m ; Lmax Ph-N = {(Fmt.n(LmaxCC, 0))} m"), ];
            List<List<string>> rows = [];
            foreach (var l in new[] { 5.0, 10, 20, 50, 100, 150, 200, 300 }.ToList()) {
                var rc = rho0 * l / Sph * 1000;
                var xc = lam * l;
                var ik3 = cmax * m * U0 / ((Ra + rc) * (Ra + rc) + (Xa + xc) * (Xa + xc)).squareRoot();
                var r1 = Ra + rhoMin * l * 1000 * (1 / Sph + 1 / SN);
                var x1 = Xa + 2 * xc;
                var ik1 = cmin * m * U0 / (r1 * r1 + x1 * x1).squareRoot();
                rows.append([Fmt.u(l, "m"), Fmt.u(ik3, "kA", 2), Fmt.u(ik1, "kA", 2)]);
            }
            r.tables = [new ResultTable(title: $"Icc selon la longueur (section {(Fmt.n(Sph))} mm²)", headers: ["Longueur", "Ik3 max", "Ik1 min Ph-N"], rows: rows)];
            r.notes = ["Seuil magnétique pris à la borne haute de la plage normalisée (cas le plus défavorable pour la longueur protégée).", "La contrainte thermique du câble (I²t ≤ k²S², NF C 15-100 § 434.5.2) reste à vérifier pour les protections lentes."];
            return r;
        }
    }
    public sealed class SelectiviteDifferentiels : Calculator {
        public override string id => "elec.selectivite-ddr";
        public override string title => "Sélectivité des différentiels";
        public override Category category => Cat.electricite;
        public override string summary => "Vérifie la sélectivité totale entre deux dispositifs différentiels en série : seuils (ampèremétrique) et temps (chronométrique).";
        public override List<string> references => ["NF C 15-100 § 535.3 (sélectivité entre dispositifs différentiels)", "NF EN 61008-1 / NF EN 61009-1 tableau 1 (temps de fonctionnement type général et type S)", "NF EN 60947-2 annexe B (différentiels temporisés)"];
        public override List<string> limits => ["Temps des types G et S : valeurs maximales de coupure et minimales de non-fonctionnement des normes produit", "Relais temporisés : temps propre de coupure de l'appareil associé pris forfaitairement à 50 ms", "Ne traite pas la sélectivité des protections de surintensité"];
        public static readonly List<Choice> types = [new Choice("G", "Type général (instantané)"), new Choice("S", "Type S (sélectif)"), new Choice("R", "Retardé (temporisation réglable)")];
        public override List<Field> fields => [Field.number("idnA", "Sensibilité amont IΔn", unit: "mA", 300, min: 6, step: 10, group: "Différentiel amont"), Field.choice("typeA", "Type amont", types, "S", group: "Différentiel amont"), Field.number("tA", "Temporisation amont (si retardé)", unit: "ms", 150, min: 0, step: 10, group: "Différentiel amont"), Field.number("idnB", "Sensibilité aval IΔn", unit: "mA", 30, min: 6, step: 10, group: "Différentiel aval"), Field.choice("typeB", "Type aval", types, "G", group: "Différentiel aval"), Field.number("tB", "Temporisation aval (si retardé)", unit: "ms", 0, min: 0, step: 10, group: "Différentiel aval"), ];
        public double tNonFonct(string t, double tr) {
            return t == "S" ? 60 : (t == "R" ? tr : 0);
        }
        public double tCoupure(string t, double tr) {
            return t == "S" ? 200 : (t == "R" ? tr + 50 : 150);
        }
        public override CalcResult compute(Inputs i) {
            var a = i.num("idnA");
            var b = i.num("idnB");
            if (!((a > 0) && (b > 0))) {
                return CalcResult.failure("Les sensibilités doivent être positives.");
            }
            var tA = i.str("typeA");
            var tB = i.str("typeB");
            var ratio = a / b;
            var tnf = tNonFonct(tA, i.num("tA"));
            var tc = tCoupure(tB, i.num("tB"));
            var chronoOK = tnf > tc || (tA == "S" && tB == "G");
            var r = new CalcResult();
            var total = ratio >= 2 && chronoOK;
            r.keyResults = [new KeyResult(label: "Sélectivité", value: total ? "Totale" : (ratio >= 2 || chronoOK ? "Partielle" : "Aucune"), highlight: true), new KeyResult(label: "Rapport des seuils IΔn amont / IΔn aval", value: Fmt.n(ratio, 2)), new KeyResult(label: "Non-fonctionnement amont (2 IΔn)", value: Fmt.n(tnf, 0), unit: "ms"), new KeyResult(label: "Coupure max aval (2 IΔn)", value: Fmt.n(tc, 0), unit: "ms"), ];
            var cAmp = checkGE("Sélectivité ampèremétrique IΔn amont ≥ 2 × IΔn aval", ratio, 2, decimals: 2);
            if (ratio >= 2 && ratio < 3) {
                cAmp.status = Status.warning;
                cAmp.limit = "≥ 2 (3 conseillé)";
            }
            r.checks = [cAmp, new Check(label: "Sélectivité chronométrique (amont temporisé)", computed: $"{(Fmt.n(tnf, 0))} ms > {(Fmt.n(tc, 0))} ms", limit: "t non-fonct. amont > t coupure aval", status: chronoOK ? Status.ok : Status.fail)];
            if ((tA == "R" || tB == "R") && ((tA == "R" ? i.num("tA") : 0) > 1000)) {
                r.checks.append(new Check(label: "Temporisation amont ≤ 1 s (contacts indirects, circuits de distribution TT)", computed: Fmt.u(i.num("tA"), "ms", 0), limit: "≤ 1 000 ms", status: Status.fail));
            }
            if (b > 30 && tB != "G") {
                r.notes.append("Un dispositif aval temporisé n'assure pas la protection complémentaire 30 mA (NF C 15-100 § 415.1).");
            }
            r.steps = [new Step(label: "Condition ampèremétrique", formula: "IΔn amont ≥ 2 × IΔn aval", substituted: $"{(Fmt.n(a))} mA ≥ 2 × {(Fmt.n(b))} mA = {(Fmt.n(2 * b))} mA", result: $"rapport = {(Fmt.n(ratio, 2))}"), new Step(label: "Condition chronométrique", formula: "tnf amont > tc max aval", substituted: $"{(Fmt.n(tnf, 0))} ms > {(Fmt.n(tc, 0))} ms", result: chronoOK ? "vérifiée" : "non vérifiée"), ];
            r.tables = [new ResultTable(title: "Temps normalisés NF EN 61008-1 (ms)", headers: ["Type", "IΔn", "2 IΔn", "5 IΔn", "Rôle"], rows: [["G — coupure max", "300", "150", "40", "Aval"], ["S — coupure max", "500", "200", "150", "Amont / aval"], ["S — non-fonctionnement min", "130", "60", "50", "Amont"]])];
            r.notes.append("Règle pratique : seuil amont 2 à 3 fois le seuil aval et amont de type S ou retardé ; un type S amont est sélectif avec un type G aval par construction (NF EN 61008-1).");
            r.notes.append("Disjoncteur de branchement 500 mA type S : sélectif avec les interrupteurs différentiels 30 mA du tableau.");
            return r;
        }
    }
    public sealed class TableauElectrique : Calculator {
        public override string id => "elec.tableau";
        public override string title => "Tableau électrique — modules et rangées";
        public override Category category => Cat.electricite;
        public override string summary => "Nombre d'interrupteurs différentiels 30 mA, de modules et de rangées d'un tableau de logement selon NF C 15-100.";
        public override List<string> references => ["NF C 15-100 partie 7-771 § 771.531.2.3.2 (nombre et type des interrupteurs différentiels 30 mA)", "NF C 15-100 § 771.558 (réserve d'au moins 20 % dans le tableau)", "NF C 15-100 § 771.314 (8 circuits maximum en aval d'un DDR)"];
        public override List<string> limits => ["Largeur d'un module : 17,5 / 18 mm ; disjoncteur Ph+N 1 module, ID bipolaire 2 modules, tétrapolaire 4 modules", "Règles A5 (2015) pour le nombre d'ID ; la révision 2024 généralise le type A — vérifier la version contractuelle", "Ne dimensionne pas le tableau de communication (GTL)"];
        public override List<Field> fields => [Field.number("surface", "Surface habitable", unit: "m²", 90, min: 10, step: 5, group: "Logement"), Field.number("cEcl", "Circuits éclairage", unit: "", 3, min: 0, step: 1, group: "Circuits monophasés"), Field.number("cPc", "Circuits prises de courant", unit: "", 4, min: 0, step: 1, group: "Circuits monophasés"), Field.number("cSpe", "Circuits spécialisés (lave-linge, four, VMC…)", unit: "", 5, min: 0, step: 1, group: "Circuits monophasés"), Field.number("cChauf", "Circuits chauffage / chauffe-eau", unit: "", 3, min: 0, step: 1, group: "Circuits monophasés"), Field.number("cTypeA", "Dont circuits à placer sous ID type A (plaque, lave-linge)", unit: "", 2, min: 0, step: 1, group: "Circuits monophasés"), Field.number("cTri", "Circuits triphasés (disjoncteurs 4 modules)", unit: "", 0, min: 0, step: 1, group: "Circuits triphasés"), Field.toggle("triphase", "Installation triphasée (ID tétrapolaires)", false, group: "Circuits triphasés"), Field.toggle("contacteur", "Contacteur heures creuses", true, group: "Équipements"), Field.toggle("parafoudre", "Parafoudre (+ sa protection)", true, group: "Équipements"), Field.number("autres", "Autres modules (télérupteurs, minuteries…)", unit: "modules", 2, min: 0, step: 1, group: "Équipements"), Field.choice("rangee", "Modules par rangée", [new Choice("13", "13 modules"), new Choice("18", "18 modules")], "13", group: "Coffret"), ];
        public override CalcResult compute(Inputs i) {
            var S = i.num("surface");
            var mono = new[] { i.num("cEcl"), i.num("cPc"), i.num("cSpe"), i.num("cChauf") }.ToList().map(a0 => max(0, a0.rounded()));
            var nMono = mono.reduce(0.0, (x_, y_) => x_ + y_);
            var nTri = max(0, i.num("cTri").rounded());
            var nCirc = nMono + nTri;
            var nA = max(0, i.num("cTypeA").rounded());
            if (!((S > 0) && (nCirc > 0))) {
                return CalcResult.failure("Indiquer la surface et au moins un circuit.");
            }
            if (!(nA <= nCirc)) {
                return CalcResult.failure("Le nombre de circuits sous ID type A dépasse le nombre total de circuits.");
            }
            double minAC = S <= 35 ? 1 : (S <= 100 ? 2 : 3);
            double minA = 1;
            var needA = max(minA, (nA / 8).rounded(FloatingPointRoundingRule.up));
            var needAC = max(minAC, ((nCirc - nA) / 8).rounded(FloatingPointRoundingRule.up));
            var nID = needA + needAC;
            var tri = i.@bool("triphase");
            var modID = tri ? 4.0 : 2.0;
            var modCirc = nMono * 1 + nTri * 4;
            var modEquip = (i.@bool("contacteur") ? 1.0 : 0) + (i.@bool("parafoudre") ? 3.0 : 0) + max(0, i.num("autres"));
            var modUtiles = modCirc + nID * modID + modEquip;
            var modTotal = (modUtiles * 1.2).rounded(FloatingPointRoundingRule.up);
            var parRangee = Double(i.str("rangee")) ?? 13;
            var rangees = (modTotal / parRangee).rounded(FloatingPointRoundingRule.up);
            var reserve = rangees * parRangee - modUtiles;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Nombre de rangées", value: Fmt.n(rangees, 0), unit: $"× {(Fmt.n(parRangee, 0))} modules", highlight: true), new KeyResult(label: "Interrupteurs différentiels 30 mA", value: $"{(Fmt.n(nID, 0))} ({(Fmt.n(needAC, 0))} type AC + {(Fmt.n(needA, 0))} type A)"), new KeyResult(label: "Modules occupés", value: Fmt.n(modUtiles, 0), unit: "modules"), new KeyResult(label: "Modules avec réserve 20 %", value: Fmt.n(modTotal, 0), unit: "modules"), new KeyResult(label: "Modules libres", value: Fmt.n(reserve, 0), unit: "modules"), ];
            r.checks = [checkLE("Circuits par ID (moyenne)", nCirc / nID, 8, decimals: 1), checkGE("Réserve disponible", reserve / max(modUtiles, 1) * 100, 20, unit: "%", decimals: 0), checkGE("Nombre d'ID 30 mA type AC ≥ minimum surface", needAC, minAC, decimals: 0), ];
            r.steps = [new Step(label: "Interrupteurs différentiels", formula: "nID = max(minimum surface ; ⌈circuits / 8⌉) par type", substituted: $"type A : max(1 ; ⌈{(Fmt.n(nA, 0))}/8⌉) ; type AC : max({(Fmt.n(minAC, 0))} ; ⌈{(Fmt.n(nCirc - nA, 0))}/8⌉)", result: $"nID = {(Fmt.n(nID, 0))}"), new Step(label: "Modules occupés", formula: $"circuits mono × 1 + circuits tri × 4 + ID × {(Fmt.n(modID, 0))} + équipements", substituted: $"{(Fmt.n(nMono, 0))} + {(Fmt.n(nTri, 0))} × 4 + {(Fmt.n(nID, 0))} × {(Fmt.n(modID, 0))} + {(Fmt.n(modEquip, 0))}", result: $"{(Fmt.n(modUtiles, 0))} modules"), new Step(label: "Réserve et rangées", formula: "N = ⌈1,2 × modules⌉ ; rangées = ⌈N / modules par rangée⌉", substituted: $"N = ⌈1,2 × {(Fmt.n(modUtiles, 0))}⌉ = {(Fmt.n(modTotal, 0))} ; ⌈{(Fmt.n(modTotal, 0))} / {(Fmt.n(parRangee, 0))}⌉", result: $"{(Fmt.n(rangees, 0))} rangée(s)"), ];
            r.tables = [new ResultTable(title: "Nombre minimal d'ID 30 mA (NF C 15-100 A5)", headers: ["Surface", "Type AC", "Type A"], rows: [["≤ 35 m²", "1 × 25 A", "1 × 40 A"], ["35 à 100 m²", "2 × 40 A", "1 × 40 A"], ["> 100 m²", "3 × 40 A", "1 × 40 A"]], highlightRow: S <= 35 ? 0 : (S <= 100 ? 1 : 2))];
            r.notes = ["Calibre des ID à vérifier selon la somme des circuits en aval (coefficients de foisonnement) ; 63 A conseillé si chauffage électrique.", "Répartir les circuits d'éclairage et de prises d'une même pièce sur des ID différents (continuité de service)."];
            return r;
        }
    }
    public sealed class BusDALI : Calculator {
        public override string id => "elec.bus-dali";
        public override string title => "Câble de bus DALI";
        public override Category category => Cat.electricite;
        public override string summary => "Longueur maximale d'une ligne de bus DALI selon la section, la chute de tension admissible et le nombre d'appareils.";
        public override List<string> references => ["IEC 62386-101 (DALI) : chute de tension ≤ 2 V sur la ligne, alimentation de bus ≤ 250 mA, 64 adresses courtes", "IEC 62386-102 (appareillages de commande : consommation ≤ 2 mA par appareil)"];
        public override List<string> limits => ["Résistivité retenue 0,020 Ω·mm²/m (cuivre échauffé), aller + retour", "Longueur plafonnée à 300 m quelle que soit la section (recommandation IEC 62386-101)", "Consommation des appareils prise à 2 mA (valeur maximale normative) sauf saisie différente"];
        public override List<Field> fields => [Field.number("section", "Section des conducteurs DALI", unit: "mm²", 1.5, min: 0.5, step: 0.25, group: "Câble"), Field.number("longueur", "Longueur de la ligne la plus longue", unit: "m", 180, min: 1, step: 10, group: "Câble"), Field.number("appareils", "Nombre d'appareils (ballasts, drivers, capteurs)", unit: "", 40, min: 1, step: 1, group: "Bus"), Field.number("iapp", "Consommation par appareil", unit: "mA", 2, min: 0, step: 0.5, group: "Bus"), Field.number("ialim", "Courant de l'alimentation de bus", unit: "mA", 250, min: 1, max: 250, step: 10, group: "Bus"), Field.number("du", "Chute de tension admissible", unit: "V", 2, min: 0.5, max: 2, step: 0.1, group: "Bus"), ];
        public override CalcResult compute(Inputs i) {
            var S = i.num("section");
            var L = i.num("longueur");
            var n = i.num("appareils").rounded();
            var iApp = i.num("iapp");
            var iAlim = i.num("ialim") / 1000;
            var du = i.num("du");
            var rho = 0.020;
            if (!((S > 0) && (L > 0) && (iAlim > 0) && (du > 0) && (n >= 1))) {
                return CalcResult.failure("Section, longueur, courant et chute de tension doivent être positifs.");
            }
            var iConso = n * iApp / 1000;
            var lCalc = du * S / (2 * rho * iAlim);
            var lMax = min(lCalc, 300);
            var duReel = 2 * rho * L / S * iAlim;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Longueur maximale admissible", value: Fmt.n(lMax, 0), unit: "m", highlight: true), new KeyResult(label: "Chute de tension sur la ligne", value: Fmt.n(duReel, 2), unit: "V"), new KeyResult(label: "Consommation des appareils", value: Fmt.n(iConso * 1000, 0), unit: "mA"), ];
            r.checks = [checkLE("Longueur de ligne", L, lMax, unit: "m", decimals: 0, warnAbove: 0.9), checkLE("Nombre d'adresses courtes", n, 64, decimals: 0), checkLE("Consommation ≤ courant d'alimentation", iConso * 1000, iAlim * 1000, unit: "mA", decimals: 0), ];
            r.steps = [new Step(label: "Longueur maximale pour ΔU admissible", formula: "Lmax = ΔU × S / (2 × ρ × Ialim)", substituted: $"Lmax = {(Fmt.n(du))} × {(Fmt.n(S))} / (2 × 0,020 × {(Fmt.n(iAlim, 3))})", result: $"Lmax = {(Fmt.n(lCalc, 0))} m → retenu {(Fmt.n(lMax, 0))} m (plafond 300 m)"), new Step(label: "Chute de tension de la ligne", formula: "ΔU = 2 × ρ × L / S × Ialim", substituted: $"ΔU = 2 × 0,020 × {(Fmt.n(L))} / {(Fmt.n(S))} × {(Fmt.n(iAlim, 3))}", result: $"ΔU = {(Fmt.n(duReel, 2))} V"), new Step(label: "Consommation du bus", formula: "I = n × i appareil", substituted: $"I = {(Fmt.n(n, 0))} × {(Fmt.n(iApp))} mA", result: $"I = {(Fmt.n(iConso * 1000, 0))} mA"), ];
            r.tables = [new ResultTable(title: $"Longueur maximale selon la section (ΔU = {(Fmt.n(du))} V, {(Fmt.n(iAlim * 1000, 0))} mA)", headers: ["Section", "Lmax calculée", "Lmax retenue"], rows: new[] { 0.5, 0.75, 1, 1.5, 2.5 }.ToList().map(s => { var l = du * s / (2 * rho * iAlim); return new[] { Fmt.u(s, "mm²"), Fmt.u(l, "m", 0), Fmt.u(min(l, 300), "m", 0) }.ToList(); }), highlightRow: new[] { 0.5, 0.75, 1, 1.5, 2.5 }.ToList().firstIndex(a0 => abs(a0 - S) < 0.01))];
            r.notes = ["Les conducteurs DALI peuvent cheminer dans le même câble que l'alimentation 230 V (isolation principale requise).", "Au-delà de 64 appareils, créer une seconde ligne DALI avec sa propre alimentation de bus."];
            return r;
        }
    }
    public sealed class MoteurElectrique : Calculator {
        public override string id => "elec.moteur";
        public override string title => "Moteur électrique asynchrone";
        public override Category category => Cat.electricite;
        public override string summary => "Intensité nominale, puissance absorbée, courant et couple de démarrage, calibre de protection d'un moteur asynchrone.";
        public override List<string> references => ["NF EN 60034-1 (machines électriques tournantes — caractéristiques assignées)", "NF EN 60947-4-1 (contacteurs et démarreurs de moteurs)", "NF C 15-100 § 552 (circuits de moteurs)"];
        public override List<string> limits => ["Rapport Id/In à reprendre de la plaque ou du catalogue du moteur (5 à 8 en démarrage direct)", "Démarreur progressif et variateur : courant de démarrage pris à 3 × In et 1,5 × In (valeurs usuelles)", "Calibre de protection = calibre normalisé immédiatement supérieur à In ; réglage du relais thermique à In"];
        public override List<Field> fields => [Field.choice("reseau", "Réseau", [new Choice("mono", "Monophasé"), new Choice("tri", "Triphasé")], "tri", group: "Alimentation"), Field.number("u", "Tension (entre phases en tri)", unit: "V", 400, min: 1, group: "Alimentation"), Field.number("p", "Puissance utile Pn (plaque)", unit: "kW", 7.5, min: 0.01, step: 0.5, group: "Moteur"), Field.number("eta", "Rendement η", unit: "%", 88, min: 10, max: 100, group: "Moteur"), Field.number("cosphi", "cos φ", unit: "", 0.84, min: 0.1, max: 1, step: 0.01, group: "Moteur"), Field.number("n", "Vitesse nominale", unit: "tr/min", 1450, min: 1, step: 10, group: "Moteur"), Field.choice("demarrage", "Mode de démarrage", [new Choice("direct", "Direct"), new Choice("yd", "Étoile-triangle"), new Choice("soft", "Démarreur progressif"), new Choice("vf", "Variateur de fréquence")], "direct", group: "Démarrage"), Field.number("kd", "Rapport Id/In en direct", unit: "", 7, min: 1, max: 12, step: 0.5, group: "Démarrage"), ];
        public override CalcResult compute(Inputs i) {
            var tri = i.str("reseau") == "tri";
            var U = i.num("u");
            var P = i.num("p") * 1000;
            var eta = i.num("eta") / 100;
            var cos = i.num("cosphi");
            var n = i.num("n");
            var kd = i.num("kd");
            if (!((U > 0) && (P > 0) && (eta > 0) && (eta <= 1) && (cos > 0) && (cos <= 1) && (n > 0) && (kd > 0))) {
                return CalcResult.failure("Toutes les données doivent être positives (η et cos φ ≤ 1).");
            }
            var k = tri ? 3.0.squareRoot() : 1.0;
            var Pabs = P / eta;
            var In = Pabs / (k * U * cos);
            var mode = i.str("demarrage");
            (double fI, double fC, string lib) = iife<(double, double, string)>(() => { switch (mode) { case "yd": return (kd / 3, 1.0 / 3, "étoile-triangle : courant et couple divisés par 3"); case "soft": return (3, 0.3, "démarreur progressif : Id ≈ 3 × In"); case "vf": return (1.5, 1.5, "variateur : Id ≈ 1,5 × In, couple nominal disponible dès l'arrêt"); default: return (kd, 1, $"direct : Id = {(Fmt.n(kd))} × In"); } });
            var Id = mode == "yd" ? kd * In / 3 : fI * In;
            var Cn = 9550 * (P / 1000) / n;
            var calibre = calibreSuperieur(In) ?? In;
            var Q = Pabs * (1 - cos * cos).squareRoot() / cos;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Intensité nominale In", value: Fmt.n(In, 1), unit: "A", highlight: true), new KeyResult(label: "Puissance absorbée", value: Fmt.n(Pabs / 1000, 2), unit: "kW"), new KeyResult(label: "Courant de démarrage Id", value: Fmt.n(Id, 0), unit: "A"), new KeyResult(label: "Couple nominal Cn", value: Fmt.n(Cn, 1), unit: "N·m"), new KeyResult(label: "Calibre de protection", value: Fmt.n(calibre, 0), unit: "A"), new KeyResult(label: "Puissance réactive", value: Fmt.n(Q / 1000, 2), unit: "kvar"), ];
            if (!tri && mode == "yd") {
                return CalcResult.failure("Le démarrage étoile-triangle n'existe qu'en triphasé.");
            }
            r.checks = [new Check(label: "Disjoncteur courbe D : seuil magnétique 10 × calibre ≥ Id", computed: Fmt.u(Id, "A", 0), limit: "≤ " + Fmt.u(10 * calibre, "A", 0), status: Id <= 10 * calibre ? Status.ok : Status.warning), ];
            r.steps = [new Step(label: "Puissance absorbée", formula: "Pa = Pn / η", substituted: $"Pa = {(Fmt.n(P / 1000, 2))} / {(Fmt.n(eta, 2))}", result: $"Pa = {(Fmt.n(Pabs / 1000, 2))} kW"), new Step(label: "Intensité nominale", formula: tri ? "In = Pa / (√3 × U × cos φ)" : "In = Pa / (U × cos φ)", substituted: $"In = {(Fmt.n(Pabs, 0))} / ({(tri ? "1,732 × " : "")}{(Fmt.n(U))} × {(Fmt.n(cos, 2))})", result: $"In = {(Fmt.n(In, 2))} A"), new Step(label: "Courant de démarrage", formula: "Id = k × In", substituted: lib, result: $"Id = {(Fmt.n(Id, 0))} A"), new Step(label: "Couple nominal", formula: "Cn = 9 550 × Pn / n", substituted: $"Cn = 9 550 × {(Fmt.n(P / 1000, 2))} / {(Fmt.n(n, 0))}", result: $"Cn = {(Fmt.n(Cn, 1))} N·m"), ];
            r.notes = [$"Couple de démarrage relatif au couple en direct : × {(Fmt.n(fC, 2))}.", $"Le relais thermique (ou le disjoncteur moteur) se règle à In = {(Fmt.n(In, 1))} A.", "Section du câble : utiliser le calculateur « Section de câble en industrie » avec IB = In et vérifier la chute de tension au démarrage (≤ 15 %)."];
            return r;
        }
    }
    public sealed class BatterieSolaire : Calculator {
        public override string id => "elec.batterie-solaire";
        public override string title => "Parc de batteries solaires";
        public override Category category => Cat.electricite;
        public override string summary => "Capacité d'un parc de batteries pour site isolé ou stockage, et nombre de batteries en série et en parallèle.";
        public override List<string> references => ["NF C 15-712-2 (installations photovoltaïques autonomes non raccordées au réseau)", "IEC 62509 / IEC 61427-1 (batteries pour systèmes photovoltaïques)"];
        public override List<string> limits => ["Profondeur de décharge à reprendre de la fiche technique (plomb 50 %, lithium LFP 80 à 90 %)", "Effet de la température sur la capacité non pris en compte (prévoir une majoration au-dessous de 10 °C)", "Ne dimensionne pas le champ photovoltaïque ni le régulateur"];
        public override List<Field> fields => [Field.number("conso", "Consommation journalière", unit: "Wh/j", 2000, min: 1, step: 100, group: "Besoin"), Field.number("autonomie", "Autonomie sans soleil", unit: "jours", 2, min: 0.5, step: 0.5, group: "Besoin"), Field.choice("u", "Tension du système", [new Choice("12", "12 V"), new Choice("24", "24 V"), new Choice("48", "48 V")], "24", group: "Système"), Field.number("dod", "Profondeur de décharge DoD", unit: "%", 80, min: 10, max: 100, group: "Système"), Field.number("eta", "Rendement batterie + onduleur", unit: "%", 90, min: 30, max: 100, group: "Système"), Field.number("ubat", "Tension d'une batterie", unit: "V", 12, min: 1, step: 1, group: "Batterie choisie"), Field.number("cbat", "Capacité d'une batterie", unit: "Ah", 100, min: 1, step: 10, group: "Batterie choisie"), ];
        public override CalcResult compute(Inputs i) {
            var E = i.num("conso");
            var N = i.num("autonomie");
            var U = Double(i.str("u")) ?? 24;
            var dod = i.num("dod") / 100;
            var eta = i.num("eta") / 100;
            var ub = i.num("ubat");
            var cb = i.num("cbat");
            if (!((E > 0) && (N > 0) && (dod > 0) && (eta > 0) && (ub > 0) && (cb > 0))) {
                return CalcResult.failure("Toutes les données doivent être positives.");
            }
            if (!(ub <= U)) {
                return CalcResult.failure("La tension d'une batterie dépasse la tension du système.");
            }
            var C = E * N / (U * dod * eta);
            var serie = (U / ub).rounded(FloatingPointRoundingRule.up);
            var para = (C / cb).rounded(FloatingPointRoundingRule.up);
            var total = serie * para;
            var Cinst = para * cb;
            var Einst = Cinst * U / 1000;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Capacité nécessaire", value: Fmt.n(C, 0), unit: $"Ah sous {(Fmt.n(U, 0))} V", highlight: true), new KeyResult(label: "Nombre de batteries", value: $"{(Fmt.n(total, 0))} ({(Fmt.n(serie, 0))} en série × {(Fmt.n(para, 0))} en parallèle)"), new KeyResult(label: "Capacité installée", value: Fmt.n(Cinst, 0), unit: "Ah"), new KeyResult(label: "Énergie stockée", value: Fmt.n(Einst, 2), unit: "kWh"), new KeyResult(label: "Énergie utilisable", value: Fmt.n(Einst * dod, 2), unit: "kWh"), ];
            r.checks = [checkGE("Capacité installée ≥ besoin", Cinst, C, unit: "Ah", decimals: 0), new Check(label: "Nombre de branches en parallèle (≤ 4 conseillé)", computed: Fmt.n(para, 0), limit: "≤ 4", status: para <= 4 ? Status.ok : Status.warning), ];
            if (abs(U / ub - serie) > 1e-6) {
                r.checks.append(new Check(label: "Tension système multiple de la tension batterie", computed: $"{(Fmt.n(U / ub, 2))}", limit: "entier", status: Status.warning));
            }
            r.steps = [new Step(label: "Capacité nécessaire", formula: "C = E × N / (U × DoD × η)", substituted: $"C = {(Fmt.n(E, 0))} × {(Fmt.n(N))} / ({(Fmt.n(U, 0))} × {(Fmt.n(dod, 2))} × {(Fmt.n(eta, 2))})", result: $"C = {(Fmt.n(C, 0))} Ah"), new Step(label: "Batteries en série", formula: "ns = U système / U batterie", substituted: $"ns = {(Fmt.n(U, 0))} / {(Fmt.n(ub))}", result: $"ns = {(Fmt.n(serie, 0))}"), new Step(label: "Branches en parallèle", formula: "np = ⌈C / C batterie⌉", substituted: $"np = ⌈{(Fmt.n(C, 0))} / {(Fmt.n(cb, 0))}⌉", result: $"np = {(Fmt.n(para, 0))}"), ];
            r.notes = ["Plus de 3 à 4 branches en parallèle déséquilibrent la charge : préférer des batteries de plus forte capacité.", "Protéger chaque branche par un fusible ou un disjoncteur DC adapté au courant de court-circuit des batteries."];
            return r;
        }
    }
}
