// Porté depuis Sources/CalculLibre/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace CalculLibre.Core;

public static partial class AcoustiqueModules
{
    public static List<Calculator> all => [new AcLoiMasse(), new AcDoubleParoi(), new AcSalle()];
    public static readonly double acC0 = 343.0;
    public static readonly List<double> acTiers = [100, 125, 160, 200, 250, 315, 400, 500, 630, 800, 1000, 1250, 1600, 2000, 2500, 3150, 4000, 5000];
    public static readonly List<(string id, string label, double rho, double E, double nu)> acMateriaux = [("beton", "Béton plein", 2300, 30e9, 0.20), ("parpaing", "Parpaing plein / bloc béton dense", 2000, 20e9, 0.20), ("brique", "Brique pleine", 1800, 16e9, 0.20), ("beton_cell", "Béton cellulaire", 550, 1.7e9, 0.20), ("platre", "Plaque de plâtre", 750, 2.5e9, 0.30), ("verre", "Verre", 2500, 70e9, 0.23), ("bois", "Bois / panneau dérivé", 600, 10e9, 0.30), ("acier", "Tôle d'acier", 7850, 210e9, 0.30), ];
    public static List<Choice> acMatChoices => acMateriaux.map(a0 => new Choice(a0.id, a0.label));
    public static double acFc(double rho, double E, double nu, double h) {
        var m = rho * h;
        var B = E * h * h * h / (12 * (1 - nu * nu));
        if (!(B > 0)) {
            return double.NaN;
        }
        return acC0 * acC0 / (2 * Math.PI) * (m / B).squareRoot();
    }
    public sealed class AcLoiMasse : Calculator {
        public override string id => "acou.loi-masse";
        public override string title => "Affaiblissement acoustique d'une paroi simple";
        public override Category category => Cat.acoustique;
        public override string summary => "Indice d'affaiblissement Rw d'une paroi homogène selon la loi de masse empirique et spectre R(f) par tiers d'octave.";
        public override List<string> references => ["NF EN 12354-1:2017 annexe B (indice Rw des éléments homogènes : Rw = 37,5 log m' − 42 pour m' ≥ 150 kg/m²)", "Loi de masse théorique en champ diffus : R(f) = 20 log(m'·f) − 47 dB", "NF EN ISO 717-1:2013 (indices uniques Rw, C, Ctr)", "Arrêté du 30 juin 1999 (exigences acoustiques des logements : DnT,A ≥ 53 dB entre logements)"];
        public override List<string> limits => ["Paroi simple homogène, sans doublage ni défaut d'étanchéité", "Formule Rw = 37,5 log m' − 42 valable pour 150 ≤ m' ≤ 800 kg/m² environ ; en dessous, estimation par la loi de masse à 500 Hz", "La chute au voisinage de la fréquence critique (coïncidence) n'est indiquée qu'à titre qualitatif", "Rw est un indice de laboratoire : l'isolement in situ DnT,A dépend des transmissions latérales (NF EN 12354-1)"];
        public override List<Field> fields => [Field.choice("mode", "Saisie de la masse", [new Choice("mat", "Matériau et épaisseur"), new Choice("m", "Masse surfacique directe")], "mat", group: "Paroi"), Field.choice("mat", "Matériau", acMatChoices, "beton", group: "Paroi"), Field.number("ep", "Épaisseur", unit: "mm", 200, min: 1, step: 5, group: "Paroi"), Field.number("m", "Masse surfacique m'", unit: "kg/m²", 460, min: 1, step: 5, group: "Paroi"), Field.number("f", "Fréquence d'étude", unit: "Hz", 500, min: 20, max: 10000, step: 10, group: "Paroi"), Field.number("exig", "Indice visé Rw", unit: "dB", 58, min: 0, max: 90, step: 1, group: "Objectif", help: "Ordre de grandeur pour atteindre DnT,A ≥ 53 dB entre logements avec transmissions latérales courantes : Rw + C ≈ 58 dB"), ];
        public override CalcResult compute(Inputs i) {
            var mat = acMateriaux.firstV(a0 => a0.id == i.str("mat")) ?? acMateriaux [0];
            var h = i.num("ep") / 1000;
            var parMat = i.str("mode") == "mat";
            var m = parMat ? mat.rho * h : i.num("m");
            var f = i.num("f");
            if (!(m > 0)) {
                return CalcResult.failure("La masse surfacique doit être positive.");
            }
            if (!(f > 0)) {
                return CalcResult.failure("La fréquence doit être positive.");
            }
            double Rw = default;
            string methode = default;
            if (m >= 150) {
                Rw = 37.5 * log10(m) - 42;
                methode = "Rw = 37,5 log m' − 42 (EN 12354-1 annexe B)";
            } else {
                Rw = 20 * log10(m * 500) - 47;
                methode = "m' < 150 kg/m² : Rw ≈ R(500 Hz) = 20 log(m' × 500) − 47";
            }
            var Rf = 20 * log10(m * f) - 47;
            var fc = parMat ? acFc(rho: mat.rho, E: mat.E, nu: mat.nu, h: h) : double.NaN;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Indice d'affaiblissement Rw", value: Fmt.n(Rw, 0), unit: "dB", highlight: true), new KeyResult(label: "Masse surfacique m'", value: Fmt.n(m, 0), unit: "kg/m²"), new KeyResult(label: $"R(f) loi de masse à {(Fmt.n(f, 0))} Hz", value: Fmt.n(Rf, 1), unit: "dB"), ];
            if (fc.isFinite()) {
                r.keyResults.append(new KeyResult(label: "Fréquence critique fc", value: Fmt.n(fc, 0), unit: "Hz"));
            }
            r.checks = [checkGE("Indice Rw visé (Rw arrondi au dB, ISO 717-1)", Rw.rounded(), i.num("exig"), unit: "dB", decimals: 0)];
            if (fc.isFinite() && fc >= 200 && fc <= 2500) {
                r.checks.append(new Check(label: "Fréquence critique dans la plage 200–2 500 Hz (creux de coïncidence audible)", computed: Fmt.u(fc, "Hz", 0), limit: "< 200 ou > 2 500 Hz", status: Status.warning));
            }
            List<List<string>> rows = [];
            int? hl = default;
            foreach (var (k, ft) in acTiers.enumerated()) {
                if (abs(ft - f) < 1) {
                    hl = k;
                }
                var rr = 20 * log10(m * ft) - 47;
                var zone = fc.isFinite() ? (ft < fc / 1.26 ? "Masse" : (ft <= fc * 1.26 ? "Coïncidence" : "Au-delà de fc")) : "Masse";
                rows.append([Fmt.n(ft, 0), Fmt.n(rr, 1), zone]);
            }
            r.tables = [new ResultTable(title: "Loi de masse par tiers d'octave (champ diffus)", headers: ["f (Hz)", "R (dB)", "Zone"], rows: rows, highlightRow: hl)];
            r.steps = [];
            if (parMat) {
                r.steps.append(new Step(label: "Masse surfacique", formula: "m' = ρ × h", substituted: $"m' = {(Fmt.n(mat.rho, 0))} × {(Fmt.n(h, 3))}", result: $"m' = {(Fmt.n(m, 1))} kg/m²"));
            }
            r.steps.append(new Step(label: "Indice unique", formula: methode, substituted: m >= 150 ? $"Rw = 37,5 × log({(Fmt.n(m, 1))}) − 42" : $"Rw = 20 × log({(Fmt.n(m, 1))} × 500) − 47", result: $"Rw = {(Fmt.n(Rw, 1))} dB"));
            r.steps.append(new Step(label: "Loi de masse à la fréquence d'étude", formula: "R(f) = 20 log(m' × f) − 47", substituted: $"R = 20 × log({(Fmt.n(m, 1))} × {(Fmt.n(f, 0))}) − 47", result: $"R = {(Fmt.n(Rf, 1))} dB"));
            if (fc.isFinite()) {
                r.steps.append(new Step(label: "Fréquence critique", formula: "fc = c² / (2π) × √(m' / B) ; B = E h³ / (12 (1 − ν²))", substituted: $"fc = 343² / (2π) × √({(Fmt.n(m, 1))} / {(Fmt.n(mat.E * h * h * h / (12 * (1 - mat.nu * mat.nu)), 0))})", result: $"fc = {(Fmt.n(fc, 0))} Hz"));
            }
            r.notes = ["Doubler la masse surfacique fait gagner environ 6 dB en théorie (loi de masse) et 11 dB environ selon la loi empirique Rw = 37,5 log m' − 42.", "Exemple de contrôle : voile béton 16 cm (368 kg/m²) → Rw ≈ 54 dB ; 20 cm (460 kg/m²) → Rw ≈ 58 dB."];
            return r;
        }
    }
    public sealed class AcDoubleParoi : Calculator {
        public override string id => "acou.double-paroi";
        public override string title => "Double paroi : fréquences critique et de résonance";
        public override Category category => Cat.acoustique;
        public override string summary => "Fréquence de résonance masse-ressort-masse f0 d'une double paroi et fréquences critiques des deux parements.";
        public override List<string> references => ["Fréquence de résonance d'une double paroi à lame d'air : f0 = 60 √((1/m1 + 1/m2) / d) (d en m)", "Parois symétriques : f0 = 84 / √(m' × d)", "NF EN 12354-1:2017 annexe D (doublages, fréquence de résonance)", "Fréquence critique d'une plaque : fc = c² / (2π) × √(m'/B)"];
        public override List<string> limits => ["Lame d'air ou isolant fibreux souple (raideur dynamique de l'air), parements non reliés rigidement", "Le coefficient 60 suppose une cavité amortie (isolant fibreux) ; sans absorbant, la résonance est plus marquée", "Liaisons mécaniques (montants, attaches) non prises en compte : elles réduisent l'efficacité au-dessus de f0"];
        public override List<Field> fields => [Field.choice("mat1", "Parement 1 : matériau", acMatChoices, "platre", group: "Parement 1"), Field.number("ep1", "Parement 1 : épaisseur totale", unit: "mm", 25, min: 0.5, step: 0.5, group: "Parement 1"), Field.choice("mat2", "Parement 2 : matériau", acMatChoices, "platre", group: "Parement 2"), Field.number("ep2", "Parement 2 : épaisseur totale", unit: "mm", 25, min: 0.5, step: 0.5, group: "Parement 2"), Field.number("d", "Épaisseur de la lame (air ou laine)", unit: "mm", 70, min: 1, step: 1, group: "Cavité"), Field.number("fmax", "f0 cible maximale", unit: "Hz", 100, min: 20, max: 500, step: 5, group: "Cavité", help: "Bonne pratique : f0 ≤ 80 à 100 Hz, en dessous des bandes de 100 Hz de l'ISO 717"), ];
        public override CalcResult compute(Inputs i) {
            if (!(((acMateriaux.firstV(a0 => a0.id == i.str("mat1"))) is {} m1d) && ((acMateriaux.firstV(a0 => a0.id == i.str("mat2"))) is {} m2d))) {
                return CalcResult.failure("Matériau inconnu.");
            }
            var h1 = i.num("ep1") / 1000;
            var h2 = i.num("ep2") / 1000;
            var d = i.num("d") / 1000;
            if (!((h1 > 0) && (h2 > 0) && (d > 0))) {
                return CalcResult.failure("Épaisseurs des parements et de la lame doivent être positives.");
            }
            var m1 = m1d.rho * h1;
            var m2 = m2d.rho * h2;
            var f0 = 60 * ((1 / m1 + 1 / m2) / d).squareRoot();
            var sym = abs(m1 - m2) / max(m1, m2) < 0.05;
            var f0sym = 84 / (((m1 + m2) / 2) * d).squareRoot();
            var fc1 = acFc(rho: m1d.rho, E: m1d.E, nu: m1d.nu, h: h1);
            var fc2 = acFc(rho: m2d.rho, E: m2d.E, nu: m2d.nu, h: h2);
            var fmax = i.num("fmax");
            var fd = acC0 / (2 * d);
            var dMin = 3600 * (1 / m1 + 1 / m2) / (fmax * fmax);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Fréquence de résonance f0", value: Fmt.n(f0, 0), unit: "Hz", highlight: true), new KeyResult(label: "Masses surfaciques m1 / m2", value: $"{(Fmt.n(m1, 1))} / {(Fmt.n(m2, 1))}", unit: "kg/m²"), new KeyResult(label: "Fréquence critique parement 1", value: Fmt.n(fc1, 0), unit: "Hz"), new KeyResult(label: "Fréquence critique parement 2", value: Fmt.n(fc2, 0), unit: "Hz"), new KeyResult(label: $"Lame mini pour f0 ≤ {(Fmt.n(fmax, 0))} Hz", value: Fmt.n(dMin * 1000, 0), unit: "mm"), new KeyResult(label: "Résonance de lame c/(2d)", value: Fmt.n(fd, 0), unit: "Hz"), ];
            r.checks = [checkLE("Fréquence de résonance masse-ressort-masse", f0, fmax, unit: "Hz", decimals: 0)];
            if (sym) {
                r.checks.append(new Check(label: "Parements identiques : fréquences critiques confondues (creux de coïncidence renforcé)", computed: Fmt.u(fc1, "Hz", 0), limit: "fc1 ≠ fc2 conseillé", status: Status.warning));
            }
            r.steps = [new Step(label: "Masses surfaciques", formula: "m' = ρ × h", substituted: $"m1 = {(Fmt.n(m1d.rho, 0))} × {(Fmt.n(h1, 4))} ; m2 = {(Fmt.n(m2d.rho, 0))} × {(Fmt.n(h2, 4))}", result: $"m1 = {(Fmt.n(m1, 2))} ; m2 = {(Fmt.n(m2, 2))} kg/m²"), new Step(label: "Résonance masse-ressort-masse", formula: "f0 = 60 × √((1/m1 + 1/m2) / d)", substituted: $"f0 = 60 × √((1/{(Fmt.n(m1, 2))} + 1/{(Fmt.n(m2, 2))}) / {(Fmt.n(d, 3))})", result: $"f0 = {(Fmt.n(f0, 1))} Hz"), new Step(label: "Contrôle forme symétrique", formula: "f0 = 84 / √(m × d)  (m moyen)", substituted: $"f0 = 84 / √({(Fmt.n((m1 + m2) / 2, 2))} × {(Fmt.n(d, 3))})", result: $"f0 = {(Fmt.n(f0sym, 1))} Hz"), new Step(label: "Fréquences critiques", formula: "fc = c² / (2π) × √(m'/B), B = E h³ / (12 (1 − ν²))", substituted: "c = 343 m/s", result: $"fc1 = {(Fmt.n(fc1, 0))} Hz ; fc2 = {(Fmt.n(fc2, 0))} Hz"), ];
            r.notes = ["Plage d'efficacité de la double paroi : entre f0 et les fréquences critiques ; au-dessus de f0 le gain croît d'environ 18 dB/octave.", "Exemples de contrôle : 1 BA13 par face (9,4 kg/m²), lame 48 mm → f0 ≈ 126 Hz ; 2 BA13 par face (18,75 kg/m²), lame 70 mm → f0 ≈ 74 Hz.", "Pour abaisser f0 : augmenter les masses (2 plaques par face) ou l'épaisseur de lame ; dissymétriser les parements décale les coïncidences."];
            return r;
        }
    }
    public static readonly List<(string id, string label, double a)> acAbsorbants = [("beton", "Béton / plâtre lisse peint", 0.02), ("enduit", "Enduit sur maçonnerie", 0.03), ("placo", "Plaque de plâtre sur ossature", 0.05), ("carrelage", "Carrelage", 0.01), ("parquet", "Parquet sur lambourdes", 0.10), ("lino", "Sol souple (PVC, lino)", 0.03), ("moquette", "Moquette sur thibaude", 0.30), ("vitrage", "Vitrage", 0.04), ("bois", "Lambris bois", 0.10), ("rideau", "Rideau lourd plissé", 0.50), ("plaf_acou", "Faux plafond acoustique (laine minérale)", 0.80), ("plaf_perf", "Plaque de plâtre perforée + laine", 0.70), ("panneau", "Panneau mural absorbant 40 mm", 0.85), ("autre", "Autre (α saisi)", 0), ];
    public static List<Choice> acAbsChoices => acAbsorbants.map(a0 => new Choice(a0.id, a0.label));
    public sealed class AcSalle : Calculator {
        public override string id => "acou.salle";
        public override string title => "Temps de réverbération et modes propres d'une pièce";
        public override Category category => Cat.acoustique;
        public override string summary => "Durée de réverbération Sabine à 500 Hz d'une pièce parallélépipédique et modes axiaux jusqu'à 200 Hz.";
        public override List<string> references => ["Formule de Sabine : T = 0,16 V / A (A = Σ αi Si)", "NF EN ISO 3382-2 (mesure de la durée de réverbération)", "NF EN 12354-6:2004 (absorption dans les espaces clos)", "Arrêté du 25 avril 2003 (établissements d'enseignement : Tr 0,4–0,8 s en salle de classe ≤ 250 m³)", "NF S 31-080 (bureaux et espaces associés)"];
        public override List<string> limits => ["Pièce parallélépipédique, champ diffus, absorption répartie (Sabine surestime T si ᾱ > 0,3 : utiliser Eyring)", "Absorption de l'air et du mobilier non prise en compte (mobilier saisissable en « surface additionnelle »)", "Modes axiaux seulement (les modes tangentiels et obliques ne sont pas listés)"];
        public override List<Field> fields { get {
                List<Field> f = [Field.number("L", "Longueur", unit: "m", 6, min: 1, step: 0.1, group: "Géométrie"), Field.number("l", "Largeur", unit: "m", 4, min: 1, step: 0.1, group: "Géométrie"), Field.number("h", "Hauteur", unit: "m", 2.5, min: 1, step: 0.05, group: "Géométrie"), Field.number("tcible", "Durée de réverbération visée", unit: "s", 0.6, min: 0.1, max: 5, step: 0.05, group: "Géométrie", help: "Séjour 0,5–0,6 s ; salle de classe 0,4–0,8 s ; bureau 0,5–0,8 s"), Field.choice("sol", "Sol", acAbsChoices, "parquet", group: "Surfaces"), Field.choice("plafond", "Plafond", acAbsChoices, "plaf_perf", group: "Surfaces"), Field.choice("murs", "Murs", acAbsChoices, "enduit", group: "Surfaces"), Field.number("svitre", "Surface vitrée (déduite des murs)", unit: "m²", 4, min: 0, step: 0.5, group: "Surfaces"), Field.choice("add", "Surface additionnelle (traitement)", acAbsChoices, "rideau", group: "Traitement"), Field.number("sadd", "Surface additionnelle (déduite des murs)", unit: "m²", 4, min: 0, step: 0.5, group: "Traitement"), Field.number("aAutre", "α si « Autre »", unit: "", 0.5, min: 0, max: 1.2, step: 0.05, group: "Traitement"), ];
                _ = f;
                f = f.map(a0 => a0);
                return f;
        } }
        public override CalcResult compute(Inputs i) {
            var L = i.num("L");
            var l = i.num("l");
            var h = i.num("h");
            if (!((L > 0) && (l > 0) && (h > 0))) {
                return CalcResult.failure("Les dimensions doivent être positives.");
            }
            double alpha(string k) {
                var id = i.str(k);
                if (id == "autre") {
                    return min(max(i.num("aAutre"), 0), 1.2);
                }
                return acAbsorbants.firstV(a0 => a0.id == id)?.a ?? 0.05;
            }
            var V = L * l * h;
            var Ssol = L * l;
            var Splaf = L * l;
            var Smurs0 = 2 * (L + l) * h;
            var Sv = max(0, i.num("svitre"));
            var Sa = max(0, i.num("sadd"));
            var Smurs = Smurs0 - Sv - Sa;
            if (!(Smurs >= 0)) {
                return CalcResult.failure("Les surfaces vitrées et additionnelles dépassent la surface des murs.");
            }
            var aVitre = acAbsorbants.firstV(a0 => a0.id == "vitrage")?.a ?? 0.04;
            List<(string, double, double)> parts = [("Sol — " + i.choiceLabel("sol"), Ssol, alpha("sol")), ("Plafond — " + i.choiceLabel("plafond"), Splaf, alpha("plafond")), ("Murs — " + i.choiceLabel("murs"), Smurs, alpha("murs")), ("Vitrages", Sv, aVitre), ("Additionnel — " + i.choiceLabel("add"), Sa, alpha("add")), ];
            var A = parts.reduce(0.0, (a0, a1) => a0 + a1.Item2 * a1.Item3);
            var Stot = parts.reduce(0.0, (a0, a1) => a0 + a1.Item2);
            if (!((A > 0) && (Stot > 0))) {
                return CalcResult.failure("Aire d'absorption nulle : vérifier les coefficients α.");
            }
            var T = 0.16 * V / A;
            var aMoy = A / Stot;
            var Teyring = aMoy < 1 ? 0.16 * V / (- Stot * log(1 - aMoy)) : 0;
            var Tcible = i.num("tcible");
            var Areq = Tcible > 0 ? 0.16 * V / Tcible : 0;
            var manque = max(0, Areq - A);
            List<(double, string)> modes = [];
            foreach (var (dim, nom) in new[] { (L, "L"), (l, "l"), (h, "h") }.ToList()) {
                var n = 1;
                while (true) {
                    var fm = acC0 * Double(n) / (2 * dim);
                    if (fm > 200 || n > 200) {
                        break;
                    }
                    modes.append((fm, $"({(nom)}) n = {(n)}"));
                    n += 1;
                }
            }
            modes.sort((a0, a1) => a0.Item1 < a1.Item1);
            var proches = 0;
            for (int k = 1; k < max(1, modes.count()); k++) {
                if (!(modes [k].Item1 - modes [k - 1].Item1 < 5)) continue;
                proches += 1;
            }
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Durée de réverbération T (Sabine, 500 Hz)", value: Fmt.n(T, 2), unit: "s", highlight: true), new KeyResult(label: "Durée de réverbération (Eyring)", value: Fmt.n(Teyring, 2), unit: "s"), new KeyResult(label: "Volume V", value: Fmt.n(V, 1), unit: "m³"), new KeyResult(label: "Aire d'absorption équivalente A", value: Fmt.n(A, 2), unit: "m²"), new KeyResult(label: "Absorption moyenne ᾱ", value: Fmt.n(aMoy, 3), unit: ""), new KeyResult(label: "Absorption à ajouter pour T visé", value: Fmt.n(manque, 1), unit: "m²"), new KeyResult(label: "Premier mode axial", value: Fmt.n(modes.firstV()?.Item1 ?? 0, 1), unit: "Hz"), ];
            r.checks = [checkLE("Durée de réverbération", T, Tcible, unit: "s", decimals: 2, warnAbove: 0.9)];
            if (proches > 0) {
                r.checks.append(new Check(label: "Modes axiaux espacés de moins de 5 Hz (coloration possible)", computed: $"{(proches)} paire(s)", limit: "0", status: Status.warning));
            }
            var ratios = new[] { L, l, h }.ToList().sorted();
            r.notes = [$"Proportions de la pièce h : l : L = 1 : {(Fmt.n(ratios [1] / ratios [0], 2))} : {(Fmt.n(ratios [2] / ratios [0], 2))} (Bolt / Louden recommandent environ 1 : 1,4 : 1,9).", "Sabine reste fiable pour ᾱ < 0,2–0,3 ; au-delà, retenir la valeur d'Eyring.", $"Fréquence de Schroeder fs ≈ 2000 √(T/V) = {(Fmt.n(2000 * (T / V).squareRoot(), 0))} Hz : en dessous, le comportement modal domine."];
            r.tables = [new ResultTable(title: "Absorption à 500 Hz", headers: ["Surface", "S (m²)", "α", "A = α·S (m²)"], rows: [.. parts.map(a0 => new[] { a0.Item1, Fmt.n(a0.Item2, 2), Fmt.n(a0.Item3, 2), Fmt.n(a0.Item2 * a0.Item3, 2) }.ToList()), ["Total", Fmt.n(Stot, 2), Fmt.n(aMoy, 3), Fmt.n(A, 2)]], highlightRow: parts.count()), new ResultTable(title: "Modes axiaux jusqu'à 200 Hz", headers: ["f (Hz)", "Dimension / ordre"], rows: modes.map(a0 => new[] { Fmt.n(a0.Item1, 1), a0.Item2 }.ToList())), ];
            r.steps = [new Step(label: "Volume", formula: "V = L × l × h", substituted: $"V = {(Fmt.n(L))} × {(Fmt.n(l))} × {(Fmt.n(h))}", result: $"V = {(Fmt.n(V, 2))} m³"), new Step(label: "Aire d'absorption équivalente", formula: "A = Σ αi × Si", substituted: parts.map(a0 => $"{(Fmt.n(a0.Item3, 2))}×{(Fmt.n(a0.Item2, 1))}").joined(" + "), result: $"A = {(Fmt.n(A, 2))} m²"), new Step(label: "Formule de Sabine", formula: "T = 0,16 × V / A", substituted: $"T = 0,16 × {(Fmt.n(V, 2))} / {(Fmt.n(A, 2))}", result: $"T = {(Fmt.n(T, 2))} s"), new Step(label: "Modes axiaux", formula: "f = c × n / (2 × Ld), c = 343 m/s", substituted: $"f1 = 343 / (2 × {(Fmt.n(L))}) ; 343 / (2 × {(Fmt.n(l))}) ; 343 / (2 × {(Fmt.n(h))})", result: $"{(Fmt.n(acC0 / (2 * L), 1))} ; {(Fmt.n(acC0 / (2 * l), 1))} ; {(Fmt.n(acC0 / (2 * h), 1))} Hz"), ];
            return r;
        }
    }
}
