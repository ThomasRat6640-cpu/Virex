// Porté depuis Sources/Virex/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace Virex.Core;

public static partial class VentilationModules
{
    public static List<Calculator> all => [new VentClimatisation(), new VentBatterieChaude(), new VentBatterieFroide(), new VentVMC(), new VentPiscine(), new VentPsychro(), new VentEvolutions(), new VentConduit(), new VentEchangeur(), new VentDebitAir(), new VentChambreFroide(), new VentMasseConduit(), ];
    public static double pAtm(double z) {
        return 101325 * pow(max(1e-6, 1 - 2.25577e-5 * z), 5.2559);
    }
    public static double pSat(double t) {
        return t >= 0 ? 610.94 * exp(17.625 * t / (t + 243.04)) : 611.21 * exp(22.587 * t / (t + 273.86));
    }
    public static double tRosee(double pv) {
        if (!(pv > 0)) {
            return - double.PositiveInfinity;
        }
        var a = log(pv / 610.94);
        var td = 243.04 * a / (17.625 - a);
        if (td >= 0) {
            return td;
        }
        var b = log(pv / 611.21);
        return 273.86 * b / (22.587 - b);
    }
    public static double humAbs(double pv, double p) {
        return 0.621945 * pv / max(1, p - pv);
    }
    public static double enthalpie(double t, double w) {
        return 1.006 * t + w * (2501 + 1.86 * t);
    }
    public static double volSpec(double t, double w, double p) {
        return 0.287042 * (t + 273.15) * (1 + 1.607858 * w) / (p / 1000);
    }
    public static double tHumide(double t, double w, double p) {
        double wCalc(double tw) {
            var ws = humAbs(pv: pSat(tw), p: p);
            if (tw >= 0) {
                return ((2501 - 2.326 * tw) * ws - 1.006 * (t - tw)) / (2501 + 1.86 * t - 4.186 * tw);
            }
            return ((2830 - 0.24 * tw) * ws - 1.006 * (t - tw)) / (2830 + 1.86 * t - 2.1 * tw);
        }
        var lo = - 60.0;
        var hi = t;
        for (int _k = 0; _k < 80; _k++) {
            var mid = (lo + hi) / 2;
            if (wCalc(mid) > w) {
                hi = mid;
            } else {
                lo = mid;
            }
        }
        return (lo + hi) / 2;
    }
    public sealed class EtatAir {
        public double t;
        public double hr;
        public double p;
        public double pvs;
        public double pv;
        public double w;
        public double h;
        public double v;
        public double td;
        public double tw;
        public double rho => (1 + w) / v;
        public EtatAir(double t, double hr, double p) {
            this.t = t;
            this.hr = hr;
            this.p = p;
            pvs = pSat(t);
            pv = hr / 100 * pvs;
            w = humAbs(pv: pv, p: p);
            h = enthalpie(t, w);
            v = volSpec(t, w, p);
            td = tRosee(pv);
            tw = tHumide(t, w, p);
        }
    }
    public static readonly List<double> diametresEN1506 = [80, 100, 125, 160, 200, 250, 315, 355, 400, 450, 500, 560, 630, 710, 800, 900, 1000, 1120, 1250];
    public sealed class VentPsychro : Calculator {
        public override string id => "vent.air-humide";
        public override string title => "Diagramme de l'air humide (état ponctuel)";
        public override Category category => Cat.ventilation;
        public override string summary => "Propriétés d'un air humide à partir de la température sèche, de l'humidité relative et de l'altitude : humidité absolue, enthalpie, rosée, température humide, volume spécifique.";
        public override List<string> references => ["ASHRAE Handbook - Fundamentals 2017, chap. 1 « Psychrometrics » (éq. 3, 22, 32, 35, 37)", "Formule de Magnus - Alduchov & Eskridge (1996), J. Appl. Meteor. 35", "NF EN ISO 7726 (grandeurs physiques de l'ambiance)"];
        public override List<string> limits => ["Pression de saturation par Magnus : écart < 0,1 % de −40 à +50 °C, < 0,5 % jusqu'à 80 °C", "Air assimilé à un mélange de gaz parfaits (facteurs d'augmentation négligés)", "Pression atmosphérique standard déduite de l'altitude (sauf saisie directe)"];
        public override List<Field> fields => [Field.number("t", "Température sèche", unit: "°C", 20, min: - 40, max: 80, step: 0.5, group: "État de l'air"), Field.number("hr", "Humidité relative", unit: "%", 50, min: 0, max: 100, step: 1, group: "État de l'air"), Field.choice("pmode", "Pression", [new Choice("alt", "Déduite de l'altitude"), new Choice("p", "Saisie directe")], "alt", group: "Pression"), Field.number("z", "Altitude", unit: "m", 0, min: - 400, max: 5000, step: 50, group: "Pression"), Field.number("p", "Pression atmosphérique", unit: "hPa", 1013.25, min: 500, max: 1100, group: "Pression"), Field.number("qv", "Débit d'air (facultatif)", unit: "m³/h", 0, min: 0, step: 100, group: "Débit", help: "Pour obtenir le débit massique et la quantité d'eau transportée"), ];
        public override CalcResult compute(Inputs i) {
            var t = i.num("t");
            var hr = i.num("hr");
            if (!((t >= - 40) && (t <= 80))) {
                return CalcResult.failure("Température hors domaine (−40 à 80 °C).");
            }
            if (!((hr >= 0) && (hr <= 100))) {
                return CalcResult.failure("L'humidité relative doit être comprise entre 0 et 100 %.");
            }
            var p = i.str("pmode") == "p" ? i.num("p") * 100 : pAtm(i.num("z"));
            if (!(p > 30000)) {
                return CalcResult.failure("Pression atmosphérique invalide.");
            }
            var e = new EtatAir(t: t, hr: hr, p: p);
            if (!(e.pv < p)) {
                return CalcResult.failure("Pression de vapeur supérieure à la pression totale : état impossible.");
            }
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Humidité absolue", value: HumiditeAbsolue.Texte(e.w), unit: HumiditeAbsolue.Unite, highlight: true), new KeyResult(label: "Enthalpie", value: Fmt.n(e.h, 2), unit: "kJ/kg as", highlight: true), new KeyResult(label: "Point de rosée", value: hr > 0 ? Fmt.n(e.td, 1) : "-", unit: "°C"), new KeyResult(label: "Température humide", value: Fmt.n(e.tw, 1), unit: "°C"), new KeyResult(label: "Volume spécifique", value: Fmt.n(e.v, 4), unit: "m³/kg as"), new KeyResult(label: "Masse volumique air humide", value: Fmt.n(e.rho, 3), unit: "kg/m³"), ];
            r.steps = [new Step(label: "Pression atmosphérique", formula: i.str("pmode") == "p" ? "p saisie" : "p = 101 325 × (1 − 2,25577·10⁻⁵ × z)^5,2559", substituted: i.str("pmode") == "p" ? "" : $"p = 101 325 × (1 − 2,25577·10⁻⁵ × {(Fmt.n(i.num("z"), 0))})^5,2559", result: $"p = {(Fmt.n(p, 0))} Pa"), new Step(label: "Pression de vapeur saturante (Magnus)", formula: t >= 0 ? "pvs = 610,94 × exp(17,625 T / (T + 243,04))" : "pvs = 611,21 × exp(22,587 T / (T + 273,86))", substituted: $"T = {(Fmt.n(t, 1))} °C", result: $"pvs = {(Fmt.n(e.pvs, 1))} Pa"), new Step(label: "Pression partielle de vapeur", formula: "pv = HR × pvs", substituted: $"pv = {(Fmt.n(hr / 100, 3))} × {(Fmt.n(e.pvs, 1))}", result: $"pv = {(Fmt.n(e.pv, 1))} Pa"), new Step(label: "Humidité absolue", formula: "W = 0,621945 × pv / (p − pv)", substituted: $"W = 0,621945 × {(Fmt.n(e.pv, 1))} / ({(Fmt.n(p, 0))} − {(Fmt.n(e.pv, 1))})", result: $"W = {(Fmt.n(e.w, 5))} {HumiditeAbsolue.UniteMoteur} = {HumiditeAbsolue.AvecUnite(e.w)}"), new Step(label: "Enthalpie", formula: $"h = 1,006 T + W (2501 + 1,86 T), W en {HumiditeAbsolue.UniteMoteur}", substituted: $"h = 1,006 × {(Fmt.n(t, 1))} + {(Fmt.n(e.w, 5))} × (2501 + 1,86 × {(Fmt.n(t, 1))})", result: $"h = {(Fmt.n(e.h, 2))} kJ/kg as"), new Step(label: "Volume spécifique", formula: $"v = 0,287042 × (T + 273,15) × (1 + 1,607858 W) / p[kPa], W en {HumiditeAbsolue.UniteMoteur}", substituted: $"v = 0,287042 × {(Fmt.n(t + 273.15, 2))} × (1 + 1,607858 × {(Fmt.n(e.w, 5))}) / {(Fmt.n(p / 1000, 3))}", result: $"v = {(Fmt.n(e.v, 4))} m³/kg as"), new Step(label: "Point de rosée (Magnus inversée)", formula: "Td = 243,04 × ln(pv/610,94) / (17,625 − ln(pv/610,94))", substituted: $"pv = {(Fmt.n(e.pv, 1))} Pa", result: hr > 0 ? $"Td = {(Fmt.n(e.td, 2))} °C" : "Air sec : pas de rosée"), new Step(label: "Température humide (résolution itérative ASHRAE éq. 35)", formula: "W = [(2501 − 2,326 Tw) Ws(Tw) − 1,006 (T − Tw)] / (2501 + 1,86 T − 4,186 Tw)", substituted: "résolue par dichotomie", result: $"Tw = {(Fmt.n(e.tw, 2))} °C"), ];
            var qv = i.num("qv");
            if (qv > 0) {
                var qm = qv / e.v;
                r.keyResults.append(new KeyResult(label: "Débit massique d'air sec", value: Fmt.n(qm, 0), unit: "kg/h"));
                r.keyResults.append(new KeyResult(label: "Eau transportée", value: Fmt.n(qm * e.w, 2), unit: "kg/h"));
                r.steps.append(new Step(label: "Débit massique d'air sec", formula: "qm = qv / v", substituted: $"qm = {(Fmt.n(qv))} / {(Fmt.n(e.v, 4))}", result: $"qm = {(Fmt.n(qm, 0))} kg/h"));
            }
            List<List<string>> rows = [];
            int? hl = default;
            foreach (var (k, h) in strideThrough(10.0, 100.0, 10.0).enumerated()) {
                var s = new EtatAir(t: t, hr: h, p: p);
                if (abs(h - hr) < 5) {
                    hl = k;
                }
                rows.append([Fmt.pct(h, 0), HumiditeAbsolue.Texte(s.w), Fmt.n(s.h, 1), Fmt.n(s.td, 1), Fmt.n(s.tw, 1)]);
            }
            r.tables = [new ResultTable(title: $"Air à {(Fmt.n(t, 1))} °C selon l'humidité relative", headers: ["HR", $"W ({HumiditeAbsolue.Unite})", "h (kJ/kg)", "Td (°C)", "Tw (°C)"], rows: rows, highlightRow: hl)];
            var pts = new[] { new PsychroPoint("A", t: t, w: e.w * 1000) }.ToList();
            List<PsychroSegment> segs = [];
            if (hr > 0 && e.td > - 30) {
                pts.append(new PsychroPoint("Rosée", t: e.td, w: e.w * 1000));
                segs.append(new PsychroSegment(0, 1, dashed: true));
            }
            r.charts = [new PsychroChart(title: "Diagramme de l'air humide - point A", points: pts, segments: segs, pressure: p, comfort: true)];
            r.notes = ["as = air sec. Grandeurs rapportées au kilogramme d'air sec, comme sur le diagramme de Carrier/Mollier.", $"Risque de condensation sur toute paroi dont la température de surface est inférieure à {(Fmt.n(e.td, 1))} °C."];
            return r;
        }
    }
    public sealed class VentDebitAir : Calculator {
        public override string id => "vent.debit-air";
        public override string title => "Débit d'air";
        public override Category category => Cat.ventilation;
        public override string summary => "Débit d'air à partir d'une puissance et d'un écart de température, d'une vitesse et d'une section, ou par conversion d'unités (m³/h, L/s, m³/s, vol/h).";
        public override List<string> references => ["ASHRAE Handbook - Fundamentals 2017, chap. 1 et 21", "NF EN 16798-3 (ventilation des bâtiments non résidentiels)", "Coefficient 0,34 Wh/(m³·K) = ρ·cp/3600 avec ρ = 1,2 kg/m³ et cp = 1006 J/(kg·K)"];
        public override List<string> limits => ["Air à 20 °C environ et pression normale (ρ = 1,2 kg/m³)", "Vitesse débitante moyenne supposée uniforme sur la section"];
        public override List<Field> fields => [Field.choice("mode", "Je connais", [new Choice("p", "Puissance et écart de température"), new Choice("v", "Vitesse et section"), new Choice("q", "Un débit à convertir")], "p", group: "Méthode"), Field.number("p", "Puissance thermique P", unit: "W", 3000, min: 0, step: 100, group: "Puissance"), Field.number("dt", "Écart de température ΔT", unit: "K", 10, min: 0.1, step: 0.5, group: "Puissance"), Field.number("v", "Vitesse d'air", unit: "m/s", 3, min: 0, step: 0.1, group: "Vitesse et section"), Field.choice("forme", "Section", [new Choice("circ", "Circulaire"), new Choice("rect", "Rectangulaire")], "circ", group: "Vitesse et section"), Field.number("d", "Diamètre", unit: "mm", 250, min: 10, group: "Vitesse et section"), Field.number("a", "Largeur a", unit: "mm", 400, min: 10, group: "Vitesse et section"), Field.number("b", "Hauteur b", unit: "mm", 200, min: 10, group: "Vitesse et section"), Field.number("q", "Débit", unit: "", 1000, min: 0, group: "Conversion"), Field.choice("unite", "Unité du débit", [new Choice("m3h", "m³/h"), new Choice("ls", "L/s"), new Choice("m3s", "m³/s"), new Choice("cfm", "cfm (ft³/min)")], "m3h", group: "Conversion"), Field.number("vol", "Volume du local (facultatif)", unit: "m³", 0, min: 0, group: "Local", help: "Pour exprimer le débit en volumes renouvelés par heure"), ];
        public override CalcResult compute(Inputs i) {
            var r = new CalcResult();
            var qv = 0.0;
            switch (i.str("mode")) {
              case "p":
                var p = i.num("p");
                var dt = i.num("dt");
                if (!(dt > 0)) {
                    return CalcResult.failure("L'écart de température doit être strictement positif.");
                }
                if (!(p > 0)) {
                    return CalcResult.failure("La puissance doit être strictement positive.");
                }
                qv = p / (0.34 * dt);
                r.steps.append(new Step(label: "Débit d'air transportant la puissance", formula: "qv = P / (0,34 × ΔT)", substituted: $"qv = {(Fmt.n(p))} / (0,34 × {(Fmt.n(dt))})", result: $"qv = {(Fmt.n(qv, 0))} m³/h"));
                break;
              case "v":
                var v = i.num("v");
                double s = default;
                if (i.str("forme") == "rect") {
                    var a = i.num("a") / 1000;
                    var b = i.num("b") / 1000;
                    if (!((a > 0) && (b > 0))) {
                        return CalcResult.failure("Dimensions de section invalides.");
                    }
                    s = a * b;
                    r.steps.append(new Step(label: "Section rectangulaire", formula: "S = a × b", substituted: $"S = {(Fmt.n(a, 3))} × {(Fmt.n(b, 3))}", result: $"S = {(Fmt.n(s, 4))} m²"));
                } else {
                    var d = i.num("d") / 1000;
                    if (!(d > 0)) {
                        return CalcResult.failure("Diamètre invalide.");
                    }
                    s = Math.PI * d * d / 4;
                    r.steps.append(new Step(label: "Section circulaire", formula: "S = π D² / 4", substituted: $"S = π × {(Fmt.n(d, 3))}² / 4", result: $"S = {(Fmt.n(s, 4))} m²"));
                }
                if (!(v > 0)) {
                    return CalcResult.failure("La vitesse doit être strictement positive.");
                }
                qv = v * s * 3600;
                r.steps.append(new Step(label: "Débit volumique", formula: "qv = v × S × 3600", substituted: $"qv = {(Fmt.n(v))} × {(Fmt.n(s, 4))} × 3600", result: $"qv = {(Fmt.n(qv, 0))} m³/h"));
                break;
              default:
                var q = i.num("q");
                if (!(q > 0)) {
                    return CalcResult.failure("Le débit doit être strictement positif.");
                }
                double f = default;
                switch (i.str("unite")) {
                  case "ls":
                    f = 3.6; break;
                  case "m3s" : f = 3600; break;
                  case "cfm" : f = 1.699011; break;
                    default : f = 1;
                    break;
                }
                qv = q * f;
                r.steps.append(new Step(label: "Conversion en m³/h", formula: "qv = q × facteur (L/s : 3,6 ; m³/s : 3600 ; cfm : 1,699)", substituted: $"qv = {(Fmt.n(q))} × {(Fmt.n(f, 4))}", result: $"qv = {(Fmt.n(qv, 1))} m³/h"));
                break;
            }
            r.keyResults = [new KeyResult(label: "Débit d'air", value: Fmt.n(qv, 0), unit: "m³/h", highlight: true), new KeyResult(label: "Débit", value: Fmt.n(qv / 3.6, 1), unit: "L/s"), new KeyResult(label: "Débit", value: Fmt.n(qv / 3600, 4), unit: "m³/s"), new KeyResult(label: "Débit", value: Fmt.n(qv / 1.699011, 0), unit: "cfm"), new KeyResult(label: "Débit massique (ρ = 1,2)", value: Fmt.n(qv * 1.2, 0), unit: "kg/h"), new KeyResult(label: "Puissance transportée par kelvin", value: Fmt.n(0.34 * qv, 0), unit: "W/K"), ];
            var vol = i.num("vol");
            if (vol > 0) {
                r.keyResults.append(new KeyResult(label: "Taux de renouvellement", value: Fmt.n(qv / vol, 2), unit: "vol/h"));
                r.steps.append(new Step(label: "Taux de renouvellement", formula: "n = qv / V", substituted: $"n = {(Fmt.n(qv, 0))} / {(Fmt.n(vol))}", result: $"n = {(Fmt.n(qv / vol, 2))} vol/h"));
            }
            List<List<string>> rows = [];
            foreach (var d in diametresEN1506) {
                var v = qv / 3600 / (Math.PI * pow(d / 1000, 2) / 4);
                if (v < 0.5 || v > 15) {
                    continue;
                }
                rows.append([Fmt.u(d, "mm", 0), Fmt.u(v, "m/s", 2)]);
            }
            if (!rows.isEmpty()) {
                r.tables = [new ResultTable(title: "Vitesse correspondante en conduit circulaire (NF EN 1506)", headers: ["Diamètre", "Vitesse"], rows: rows)];
            }
            r.notes = ["0,34 Wh/(m³·K) = 1,2 kg/m³ × 1006 J/(kg·K) / 3600 : capacité thermique volumique de l'air à 20 °C."];
            return r;
        }
    }
    public sealed class VentBatterieChaude : Calculator {
        public override string id => "vent.batterie-chaude";
        public override string title => "Batterie chaude électrique (gaine / CTA)";
        public override Category category => Cat.ventilation;
        public override string summary => "Puissance d'une batterie de réchauffage d'air P = 0,34 × qv × ΔT, courant absorbé, protection et section de câble indicative.";
        public override List<string> references => ["ASHRAE Handbook - Fundamentals 2017, chap. 1 (capacité thermique de l'air)", "NF C 15-100 § 433 et § 523, tableau 52H (courants admissibles, méthode B, PVC)", "NF C 15-100 § 424 (protection contre les effets thermiques - appareils de chauffage)", "NF EN 60335-2-30 / NF EN 60335-1 (appareils de chauffage électriques)"];
        public override List<string> limits => ["Section indicative : cuivre, PVC, méthode de référence B, 30 °C, sans facteur de groupement ni vérification de chute de tension", "Rendement de la batterie pris égal à 1 (effet Joule)", "ρ·cp de l'air pris à 0,34 Wh/(m³·K)"];
        public override List<Field> fields => [Field.number("qv", "Débit d'air qv", unit: "m³/h", 1000, min: 1, step: 50, group: "Air"), Field.number("te", "Température d'entrée", unit: "°C", 5, min: - 30, max: 60, step: 0.5, group: "Air"), Field.number("hre", "Humidité relative d'entrée", unit: "%", 80, min: 1, max: 100, step: 5, group: "Air", help: "Sert uniquement au tracé sur le diagramme de l'air humide"), Field.number("ts", "Température de soufflage visée", unit: "°C", 20, min: - 20, max: 80, step: 0.5, group: "Air"), Field.number("marge", "Marge de sélection", unit: "%", 0, min: 0, max: 50, step: 5, group: "Air"), Field.choice("reseau", "Réseau", [new Choice("mono", "Monophasé 230 V"), new Choice("tri", "Triphasé 400 V")], "mono", group: "Alimentation"), ];
        public static readonly List<(double, double, double)> izB = [(1.5, 17.5, 15.5), (2.5, 24, 21), (4, 32, 28), (6, 41, 36), (10, 57, 50), (16, 76, 68), (25, 101, 89), (35, 125, 110), (50, 151, 134), (70, 192, 171), (95, 232, 207)];
        public static readonly List<double> calibres = [10, 16, 20, 25, 32, 40, 50, 63, 80, 100, 125, 160, 200];
        public override CalcResult compute(Inputs i) {
            var qv = i.num("qv");
            var te = i.num("te");
            var ts = i.num("ts");
            var marge = max(0, i.num("marge")) / 100;
            if (!(qv > 0)) {
                return CalcResult.failure("Le débit d'air doit être strictement positif.");
            }
            var dt = ts - te;
            if (!(dt > 0)) {
                return CalcResult.failure("La température de soufflage doit être supérieure à la température d'entrée.");
            }
            var tri = i.str("reseau") == "tri";
            var p = 0.34 * qv * dt;
            var pSel = p * (1 + marge);
            var ib = tri ? pSel / (3.0.squareRoot() * 400) : pSel / 230;
            if (!((calibres.firstV(a0 => a0 >= ib)) is {} inom)) {
                return CalcResult.failure("Courant > 200 A : fractionner la batterie en plusieurs étages.");
            }
            if (!((izB.firstV(a0 => (tri ? a0.Item3 : a0.Item2) >= inom)) is {} cable)) {
                return CalcResult.failure("Section hors du tableau (> 95 mm²) : étude spécifique nécessaire.");
            }
            var iz = tri ? cable.Item3 : cable.Item2;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Puissance de la batterie", value: Fmt.n(pSel / 1000, 2), unit: "kW", highlight: true), new KeyResult(label: "Courant absorbé IB", value: Fmt.n(ib, 1), unit: "A"), new KeyResult(label: "Calibre de protection In", value: Fmt.n(inom, 0), unit: "A"), new KeyResult(label: "Section cuivre indicative", value: Fmt.n(cable.Item1), unit: "mm²"), new KeyResult(label: "Écart de température", value: Fmt.n(dt, 1), unit: "K"), ];
            r.checks = [checkLE("Courant d'emploi IB ≤ In", ib, inom, unit: "A", decimals: 1), checkGE("Courant admissible Iz ≥ In (méthode B)", iz, inom, unit: "A", decimals: 1), ];
            if (ts > 50) {
                r.checks.append(new Check(label: "Température de soufflage", computed: Fmt.u(ts, "°C", 1), limit: "≤ 50 °C usuel", status: Status.warning));
            }
            r.steps = [new Step(label: "Puissance thermique", formula: "P = 0,34 × qv × (Ts − Te)", substituted: $"P = 0,34 × {(Fmt.n(qv))} × ({(Fmt.n(ts, 1))} − {(Fmt.n(te, 1))})", result: $"P = {(Fmt.n(p, 0))} W"), new Step(label: "Puissance retenue avec marge", formula: "P' = P × (1 + m)", substituted: $"P' = {(Fmt.n(p, 0))} × (1 + {(Fmt.n(marge, 2))})", result: $"P' = {(Fmt.n(pSel, 0))} W"), new Step(label: "Courant d'emploi", formula: tri ? "IB = P' / (√3 × 400)" : "IB = P' / 230", substituted: tri ? $"IB = {(Fmt.n(pSel, 0))} / 692,8" : $"IB = {(Fmt.n(pSel, 0))} / 230", result: $"IB = {(Fmt.n(ib, 2))} A"), new Step(label: "Protection et câble (NF C 15-100 § 433)", formula: "IB ≤ In ≤ Iz", substituted: $"{(Fmt.n(ib, 1))} ≤ {(Fmt.n(inom, 0))} ≤ {(Fmt.n(iz, 1))}", result: $"S = {(Fmt.n(cable.Item1))} mm² Cu"), ];
            List<List<string>> rows = [];
            foreach (var k in strideThrough(5.0, 30.0, 5.0)) {
                var pp = 0.34 * qv * k * (1 + marge);
                rows.append([Fmt.u(k, "K", 0), Fmt.u(pp / 1000, "kW", 2), Fmt.u(tri ? pp / 692.82 : pp / 230, "A", 1)]);
            }
            r.tables = [new ResultTable(title: $"Puissance selon l'écart de température (qv = {(Fmt.n(qv, 0))} m³/h)", headers: ["ΔT", "P", "IB"], rows: rows)];
            r.notes = ["Prévoir un thermostat de sécurité à réarmement manuel, l'asservissement au fonctionnement du ventilateur et une post-ventilation à l'arrêt.", "Vitesse frontale usuelle sur batterie électrique : ≥ 1,5 m/s pour éviter les surchauffes (données constructeur).", "Vérifier la chute de tension et les facteurs de correction avec le calculateur « Section de câble »."];
            var wE = Psy.w(t: te, hr: i.num("hre")) * 1000;
            r.charts = [new PsychroChart(title: "Diagramme de l'air humide - chauffage à humidité constante", points: [new PsychroPoint("Entrée", t: te, w: wE), new PsychroPoint("Soufflage", t: ts, w: wE)], segments: [new PsychroSegment(0, 1, label: "chauffage")])];
            return r;
        }
    }
    public sealed class VentVMC : Calculator {
        public override string id => "vent.vmc-logement";
        public override string title => "VMC d'un logement";
        public override Category category => Cat.ventilation;
        public override string summary => "Débits d'extraction réglementaires pièce par pièce d'un logement, débit de pointe et débit minimal total en position réduite.";
        public override List<string> references => ["Arrêté du 24 mars 1982 relatif à l'aération des logements, modifié par l'arrêté du 28 octobre 1983, art. 3 et 4", "NF DTU 68.3 (installations de ventilation mécanique)", "Cahier CSTB 3615 / Avis techniques des systèmes hygroréglables"];
        public override List<string> limits => ["Ventilation générale et permanente par extraction mécanique simple flux (art. 3 et 4)", "Hygroréglable : débits réels fixés par l'Avis technique du système, seuls les débits réglementaires de référence sont donnés ici", "Ne traite pas les dispositions de l'art. 5 (logements de plus de 7 pièces ou dérogations)"];
        public static readonly Dictionary<int, (double, double, double, double, double)> art3 = new() { [1] = (75, 15, 15, 15, 15), [2] = (90, 15, 15, 15, 15), [3] = (105, 30, 15, 15, 15), [4] = (120, 30, 15, 30, 15), [5] = (135, 30, 15, 30, 15) };
        public static readonly Dictionary<int, (double, double)> art4 = new() { [1] = (35, 20), [2] = (60, 30), [3] = (75, 45), [4] = (90, 45), [5] = (105, 45), [6] = (120, 45), [7] = (135, 45) };
        public override List<Field> fields => [Field.choice("type", "Type de logement", (rangeC(1, 7)).map(a0 => new Choice($"{(a0)}", a0 == 7 ? "T7 et plus" : $"T{(a0)} ({(a0)} pièce{(a0 > 1 ? "s" : "")} principale{(a0 > 1 ? "s" : "")})")), "3", group: "Logement"), Field.number("sdb", "Salles de bains ou douches (avec ou sans WC)", unit: "", 1, min: 0, max: 6, step: 1, group: "Pièces de service"), Field.number("se", "Autres salles d'eau (buanderie, cellier humide…)", unit: "", 0, min: 0, max: 6, step: 1, group: "Pièces de service"), Field.number("wc", "Cabinets d'aisances séparés (WC)", unit: "", 1, min: 0, max: 6, step: 1, group: "Pièces de service"), Field.choice("sys", "Système", [new Choice("auto", "Autoréglable"), new Choice("hygroA", "Hygroréglable A"), new Choice("hygroB", "Hygroréglable B")], "auto", group: "Système"), ];
        public override CalcResult compute(Inputs i) {
            var n = Int(i.str("type")) ?? 3;
            if (!((rangeC(1, 7)).contains(n))) {
                return CalcResult.failure("Type de logement invalide.");
            }
            var nSdb = max(0, i.num("sdb").rounded());
            var nSe = max(0, i.num("se").rounded());
            var nWc = max(0, i.num("wc").rounded());
            if (!(((art3.getV(min(n, 5))) is {} t3) && ((art4.getV(n)) is {} t4))) {
                return CalcResult.failure("Table réglementaire introuvable.");
            }
            var qWc = nWc <= 1 ? t3.Item4 : t3.Item5;
            var qCuisP = t3.Item1;
            var autres = nSdb * t3.Item2 + nSe * t3.Item3 + nWc * qWc;
            var pointe = qCuisP + autres;
            var cuisBase = max(t4.Item2, t4.Item1 - autres);
            var @base = cuisBase + autres;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Débit de pointe (cuisine en grand débit)", value: Fmt.n(pointe, 0), unit: "m³/h", highlight: true), new KeyResult(label: "Débit de base (position réduite)", value: Fmt.n(@base, 0), unit: "m³/h"), new KeyResult(label: "Débit total minimal réglementaire", value: Fmt.n(t4.Item1, 0), unit: "m³/h"), new KeyResult(label: "Cuisine pointe / base", value: $"{(Fmt.n(qCuisP, 0))} / {(Fmt.n(cuisBase, 0))}", unit: "m³/h"), ];
            r.checks = [checkGE("Débit total en position réduite ≥ minimum art. 4", @base, t4.Item1, unit: "m³/h", decimals: 0), checkGE("Débit réduit cuisine ≥ minimum art. 4", cuisBase, t4.Item2, unit: "m³/h", decimals: 0), ];
            List<List<string>> rows = [["Cuisine", "1", Fmt.u(qCuisP, "m³/h", 0), Fmt.u(cuisBase, "m³/h", 0)]];
            if (nSdb > 0) {
                rows.append(["Salle de bains / douche", Fmt.n(nSdb, 0), Fmt.u(t3.Item2, "m³/h", 0), Fmt.u(nSdb * t3.Item2, "m³/h", 0)]);
            }
            if (nSe > 0) {
                rows.append(["Autre salle d'eau", Fmt.n(nSe, 0), Fmt.u(t3.Item3, "m³/h", 0), Fmt.u(nSe * t3.Item3, "m³/h", 0)]);
            }
            if (nWc > 0) {
                rows.append([nWc <= 1 ? "WC unique" : "WC multiples", Fmt.n(nWc, 0), Fmt.u(qWc, "m³/h", 0), Fmt.u(nWc * qWc, "m³/h", 0)]);
            }
            rows.append(["Total", "", Fmt.u(pointe, "m³/h", 0), Fmt.u(@base, "m³/h", 0)]);
            r.tables = [new ResultTable(title: $"Débits extraits par pièce (art. 3) - T{(n)}{(n == 7 ? "+" : "")}", headers: ["Pièce", "Nombre", "Débit unitaire de pointe", "Débit retenu en base"], rows: rows, highlightRow: rows.count() - 1)];
            r.steps = [new Step(label: "Débit de pointe (art. 3)", formula: "Qmax = Qcuisine + n_SdB × Q_SdB + n_SE × Q_SE + n_WC × Q_WC", substituted: $"Qmax = {(Fmt.n(qCuisP, 0))} + {(Fmt.n(nSdb, 0))} × {(Fmt.n(t3.Item2, 0))} + {(Fmt.n(nSe, 0))} × {(Fmt.n(t3.Item3, 0))} + {(Fmt.n(nWc, 0))} × {(Fmt.n(qWc, 0))}", result: $"Qmax = {(Fmt.n(pointe, 0))} m³/h"), new Step(label: "Débit réduit en cuisine (art. 4)", formula: "Qcuis,réd = max(Qcuis,min ; Qtot,min − Σ autres pièces)", substituted: $"Qcuis,réd = max({(Fmt.n(t4.Item2, 0))} ; {(Fmt.n(t4.Item1, 0))} − {(Fmt.n(autres, 0))})", result: $"Qcuis,réd = {(Fmt.n(cuisBase, 0))} m³/h"), new Step(label: "Débit de base", formula: "Qbase = Qcuis,réd + Σ autres pièces", substituted: $"Qbase = {(Fmt.n(cuisBase, 0))} + {(Fmt.n(autres, 0))}", result: $"Qbase = {(Fmt.n(@base, 0))} m³/h"), ];
            r.notes = ["Les pièces principales doivent comporter des entrées d'air ; les portes intérieures assurent le transit (détalonnage ≈ 1 cm, ou 2 cm pour la cuisine).", "Le débit de pointe en cuisine peut être temporisé (retour automatique au débit réduit, art. 4)."];
            if (i.str("sys") != "auto") {
                r.notes.insert($"Hygroréglable {(i.str("sys") == "hygroA" ? "A (entrées d'air fixes, bouches hygro)" : "B (entrées d'air et bouches hygro)")} : les débits de base et de pointe réels, ainsi que le débit total minimal, sont ceux de l'Avis technique du système retenu ; ils peuvent être inférieurs aux valeurs ci-dessus.", at: 0);
            }
            return r;
        }
    }
    public static double colebrook(double re, double rel) {
        if (re < 2300) {
            return 64 / max(re, 1);
        }
        var f = 0.02;
        for (int _k = 0; _k < 50; _k++) {
            var x = - 2 * log10(rel / 3.7 + 2.51 / (re * f.squareRoot()));
            f = 1 / (x * x);
        }
        return f;
    }
    public sealed class VentConduit : Calculator {
        public override string id => "vent.conduit";
        public override string title => "Dimensionnement de conduit aéraulique";
        public override Category category => Cat.ventilation;
        public override string summary => "Section circulaire ou rectangulaire selon le débit et la vitesse, diamètre équivalent de Huebscher, vitesse réelle et perte de charge linéique (Darcy–Colebrook).";
        public override List<string> references => ["ASHRAE Handbook - Fundamentals 2017, chap. 21 « Duct Design » (Darcy, Colebrook, diamètre équivalent de Huebscher)", "NF EN 1505 (conduits rectangulaires - dimensions) et NF EN 1506 (conduits circulaires - dimensions)", "NF EN 12237 et NF EN 1507 (résistance et étanchéité des conduits)", "NF DTU 68.3 (installations de ventilation mécanique)"];
        public override List<string> limits => ["Air standard à 20 °C : ρ = 1,204 kg/m³, ν = 1,516·10⁻⁵ m²/s", "Rugosité absolue à saisir (tôle galvanisée ≈ 0,09 à 0,15 mm)", "Pertes singulières (coudes, tés, registres) non comptées", "Rectangulaire : largeur arrondie au multiple de 50 mm supérieur, perte calculée sur le diamètre hydraulique"];
        public override List<Field> fields => [Field.number("qv", "Débit d'air", unit: "m³/h", 2000, min: 1, step: 50, group: "Débit"), Field.number("v", "Vitesse visée", unit: "m/s", 4, min: 0.5, max: 25, step: 0.5, group: "Débit", help: "Usuel : 2 à 3 m/s en logement, 4 à 6 m/s en réseau tertiaire basse vitesse"), Field.choice("forme", "Forme", [new Choice("circ", "Circulaire (diamètres NF EN 1506)"), new Choice("rect", "Rectangulaire (hauteur imposée)")], "circ", group: "Conduit"), Field.number("b", "Hauteur imposée b (rectangulaire)", unit: "mm", 300, min: 50, step: 50, group: "Conduit"), Field.number("eps", "Rugosité absolue ε", unit: "mm", 0.15, min: 0, max: 5, step: 0.01, group: "Conduit"), Field.number("l", "Longueur droite", unit: "m", 20, min: 0, step: 1, group: "Conduit"), ];
        public override CalcResult compute(Inputs i) {
            var qv = i.num("qv");
            var vCible = i.num("v");
            var eps = max(0, i.num("eps")) / 1000;
            var L = max(0, i.num("l"));
            if (!((qv > 0) && (vCible > 0))) {
                return CalcResult.failure("Débit et vitesse doivent être strictement positifs.");
            }
            var q = qv / 3600;
            var sTh = q / vCible;
            var rho = 1.204;
            var nu = 1.516e-5;
            var r = new CalcResult();
            r.steps.append(new Step(label: "Section théorique", formula: "S = qv / (3600 × v)", substituted: $"S = {(Fmt.n(qv))} / (3600 × {(Fmt.n(vCible))})", result: $"S = {(Fmt.n(sTh, 4))} m²"));
            var s = 0.0;
            var dh = 0.0;
            var de = 0.0;
            var dimTxt = "";
            if (i.str("forme") == "rect") {
                var b = i.num("b") / 1000;
                if (!(b > 0)) {
                    return CalcResult.failure("Hauteur invalide.");
                }
                var aTh = sTh / b;
                var a = max(0.1, (aTh * 1000.0 / 50).rounded(FloatingPointRoundingRule.up) * 50.0 / 1000);
                s = a * b;
                dh = 2 * a * b / (a + b);
                de = 1.30 * pow(a * b, 0.625) / pow(a + b, 0.25);
                dimTxt = $"{(Fmt.n(a * 1000, 0))} × {(Fmt.n(b * 1000, 0))} mm";
                r.steps.append(new Step(label: "Largeur (arrondie au 50 mm supérieur)", formula: "a = S / b", substituted: $"a = {(Fmt.n(sTh, 4))} / {(Fmt.n(b, 3))} = {(Fmt.n(aTh * 1000, 0))} mm", result: $"a = {(Fmt.n(a * 1000, 0))} mm"));
                r.steps.append(new Step(label: "Diamètre équivalent de Huebscher (même débit, même perte)", formula: "De = 1,30 × (a b)^0,625 / (a + b)^0,25", substituted: $"De = 1,30 × ({(Fmt.n(a, 3))} × {(Fmt.n(b, 3))})^0,625 / ({(Fmt.n(a, 3))} + {(Fmt.n(b, 3))})^0,25", result: $"De = {(Fmt.n(de * 1000, 0))} mm"));
                r.steps.append(new Step(label: "Diamètre hydraulique", formula: "Dh = 2 a b / (a + b)", substituted: $"Dh = 2 × {(Fmt.n(a, 3))} × {(Fmt.n(b, 3))} / ({(Fmt.n(a, 3))} + {(Fmt.n(b, 3))})", result: $"Dh = {(Fmt.n(dh * 1000, 0))} mm"));
                if (a / b > 4) {
                    r.checks.append(new Check(label: "Rapport d'aspect a/b", computed: Fmt.n(a / b, 2), limit: "≤ 4 recommandé", status: Status.warning));
                }
            } else {
                var dTh = (4 * sTh / Math.PI).squareRoot();
                var d = (diametresEN1506.firstV(a0 => a0 / 1000 >= dTh) ?? (dTh * 1000).rounded(FloatingPointRoundingRule.up)) / 1000;
                s = Math.PI * d * d / 4;
                dh = d;
                de = d;
                dimTxt = $"Ø {(Fmt.n(d * 1000, 0))} mm";
                r.steps.append(new Step(label: "Diamètre théorique puis normalisé (NF EN 1506)", formula: "D = √(4 S / π)", substituted: $"D = √(4 × {(Fmt.n(sTh, 4))} / π) = {(Fmt.n(dTh * 1000, 0))} mm", result: $"D = {(Fmt.n(d * 1000, 0))} mm"));
            }
            var v = q / s;
            var re = v * dh / nu;
            var f = colebrook(re: re, rel: eps / dh);
            var j = f / dh * rho * v * v / 2;
            r.steps.AddRange([new Step(label: "Vitesse réelle", formula: "v = qv / (3600 × S)", substituted: $"v = {(Fmt.n(qv))} / (3600 × {(Fmt.n(s, 4))})", result: $"v = {(Fmt.n(v, 2))} m/s"), new Step(label: "Nombre de Reynolds", formula: "Re = v × Dh / ν", substituted: $"Re = {(Fmt.n(v, 2))} × {(Fmt.n(dh, 3))} / 1,516·10⁻⁵", result: $"Re = {(Fmt.n(re, 0))}"), new Step(label: "Coefficient de frottement (Colebrook-White)", formula: "1/√f = −2 log(ε/(3,7 Dh) + 2,51/(Re √f))", substituted: $"ε/Dh = {(Fmt.n(eps / dh, 5))}", result: $"f = {(Fmt.n(f, 4))}"), new Step(label: "Perte de charge linéique (Darcy-Weisbach)", formula: "j = f / Dh × ρ v² / 2", substituted: $"j = {(Fmt.n(f, 4))} / {(Fmt.n(dh, 3))} × 1,204 × {(Fmt.n(v, 2))}² / 2", result: $"j = {(Fmt.n(j, 3))} Pa/m"), ]);
            r.keyResults = [new KeyResult(label: "Conduit retenu", value: dimTxt, unit: "", highlight: true), new KeyResult(label: "Vitesse réelle", value: Fmt.n(v, 2), unit: "m/s"), new KeyResult(label: "Perte de charge linéique", value: Fmt.n(j, 3), unit: "Pa/m", highlight: true), new KeyResult(label: "Perte sur la longueur droite", value: Fmt.n(j * L, 1), unit: "Pa"), new KeyResult(label: "Diamètre équivalent (Huebscher)", value: Fmt.n(de * 1000, 0), unit: "mm"), new KeyResult(label: "Pression dynamique", value: Fmt.n(rho * v * v / 2, 1), unit: "Pa"), ];
            r.checks.append(checkLE("Perte de charge linéique (critère usuel basse vitesse)", j, 1.0, unit: "Pa/m", decimals: 2, warnAbove: 0.8));
            r.checks.append(checkLE("Vitesse (réseau basse vitesse)", v, 8, unit: "m/s", decimals: 2));
            List<List<string>> rows = [];
            int? hl = default;
            foreach (var d in diametresEN1506) {
                var sd = Math.PI * pow(d / 1000, 2) / 4;
                var vd = q / sd;
                if (vd < 0.5 || vd > 15) {
                    continue;
                }
                var fd = colebrook(re: vd * d / 1000 / nu, rel: eps / (d / 1000));
                if (i.str("forme") == "circ" && abs(d / 1000 - dh) < 1e-6) {
                    hl = rows.count();
                }
                rows.append([Fmt.u(d, "mm", 0), Fmt.u(vd, "m/s", 2), Fmt.u(fd / (d / 1000) * rho * vd * vd / 2, "Pa/m", 3)]);
            }
            r.tables = [new ResultTable(title: $"Conduits circulaires possibles pour {(Fmt.n(qv, 0))} m³/h", headers: ["Diamètre", "Vitesse", "j"], rows: rows, highlightRow: hl)];
            r.notes = ["Critères usuels : 0,8 à 1 Pa/m en réseau basse vitesse tertiaire, vitesses ≤ 3 m/s dans les réseaux terminaux de logement (acoustique).", "Pertes singulières : ΔP = ζ × ρ v²/2 avec ζ issus des tables ASHRAE / constructeurs."];
            return r;
        }
    }
    public static readonly List<Choice> fluides = [new Choice("eau", "Eau (ρ 1000, cp 4186)"), new Choice("glycol", "Eau glycolée 30 % (ρ 1040, cp 3700)"), new Choice("air", "Air (ρ 1,2, cp 1006)")];
    public static (double rho, double cp) propsFluide(string id) {
        switch (id) {
          case "glycol":
            return (1040, 3700);
          case "air" : return(1.2, 1006);
            default : return(1000, 4186);
            break;
        }
    }
    public sealed class VentEchangeur : Calculator {
        public override string id => "vent.echangeur";
        public override string title => "Échangeur thermique";
        public override Category category => Cat.ventilation;
        public override string summary => "Températures de sortie d'un échangeur à partir de la puissance et des débits, DTLM, efficacité, NUT et coefficient UA, en contre-courant ou co-courant.";
        public override List<string> references => ["Incropera & DeWitt, Fundamentals of Heat and Mass Transfer, chap. 11 (méthodes DTLM et ε-NUT)", "VDI Heat Atlas, 2e éd., chap. C1", "NF EN 308 (échangeurs air/air - efficacité de récupération)"];
        public override List<string> limits => ["Capacités thermiques constantes, pas de changement de phase", "Pertes vers l'ambiance négligées", "Échangeur purement contre-courant ou co-courant (pas de facteur de correction F pour les configurations croisées ou multipasses)"];
        public override List<Field> fields => [Field.number("p", "Puissance échangée P", unit: "kW", 50, min: 0.01, group: "Échange"), Field.choice("config", "Écoulement", [new Choice("contre", "Contre-courant"), new Choice("co", "Co-courant")], "contre", group: "Échange"), Field.choice("fc", "Fluide chaud", fluides, "eau", group: "Fluide chaud (primaire)"), Field.number("qc", "Débit fluide chaud", unit: "m³/h", 2, min: 0.001, group: "Fluide chaud (primaire)"), Field.number("tce", "Température d'entrée chaude", unit: "°C", 80, group: "Fluide chaud (primaire)"), Field.choice("ff", "Fluide froid", fluides, "eau", group: "Fluide froid (secondaire)"), Field.number("qf", "Débit fluide froid", unit: "m³/h", 3, min: 0.001, group: "Fluide froid (secondaire)"), Field.number("tfe", "Température d'entrée froide", unit: "°C", 10, group: "Fluide froid (secondaire)"), ];
        public override CalcResult compute(Inputs i) {
            var P = i.num("p") * 1000;
            var pc = propsFluide(i.str("fc"));
            var pf = propsFluide(i.str("ff"));
            var qc = i.num("qc");
            var qf = i.num("qf");
            var tce = i.num("tce");
            var tfe = i.num("tfe");
            if (!((P > 0) && (qc > 0) && (qf > 0))) {
                return CalcResult.failure("Puissance et débits doivent être strictement positifs.");
            }
            if (!(tce > tfe)) {
                return CalcResult.failure("La température d'entrée chaude doit dépasser la température d'entrée froide.");
            }
            var Cc = qc / 3600 * pc.rho * pc.cp;
            var Cf = qf / 3600 * pf.rho * pf.cp;
            var tcs = tce - P / Cc;
            var tfs = tfe + P / Cf;
            var cmin = min(Cc, Cf);
            var cmax = max(Cc, Cf);
            var cr = cmin / cmax;
            var pmax = cmin * (tce - tfe);
            var contre = i.str("config") == "contre";
            if (!(P < pmax)) {
                return CalcResult.failure($"Puissance demandée ≥ puissance maximale théorique Cmin × (Tce − Tfe) = {(Fmt.n(pmax / 1000, 1))} kW : impossible.");
            }
            var eps = P / pmax;
            var d1 = contre ? tce - tfs : tce - tfe;
            var d2 = contre ? tcs - tfe : tcs - tfs;
            if (!((d1 > 0) && (d2 > 0))) {
                return CalcResult.failure(contre ? "Croisement de températures impossible en contre-courant : diminuer la puissance ou augmenter les débits." : "En co-courant, la sortie froide ne peut dépasser la sortie chaude : puissance trop élevée pour ces débits (passer en contre-courant).");
            }
            var dtlm = abs(d1 - d2) < 1e-9 ? d1 : (d1 - d2) / log(d1 / d2);
            var ua = P / dtlm;
            var ntu = ua / cmin;
            var epsMax = contre ? 1.0 : 1 / (1 + cr);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Sortie fluide chaud", value: Fmt.n(tcs, 1), unit: "°C", highlight: true), new KeyResult(label: "Sortie fluide froid", value: Fmt.n(tfs, 1), unit: "°C", highlight: true), new KeyResult(label: "DTLM", value: Fmt.n(dtlm, 2), unit: "K"), new KeyResult(label: "Efficacité ε", value: Fmt.n(eps * 100, 1), unit: "%"), new KeyResult(label: "Coefficient global UA", value: Fmt.n(ua / 1000, 3), unit: "kW/K"), new KeyResult(label: "NUT", value: Fmt.n(ntu, 2), unit: ""), ];
            r.checks = [checkLE("Efficacité ε ≤ efficacité limite de la configuration", eps, epsMax, decimals: 3, warnAbove: 0.9)];
            r.steps = [new Step(label: "Capacité thermique fluide chaud", formula: "Cc = qc × ρ × cp / 3600", substituted: $"Cc = {(Fmt.n(qc))} × {(Fmt.n(pc.rho))} × {(Fmt.n(pc.cp, 0))} / 3600", result: $"Cc = {(Fmt.n(Cc, 1))} W/K"), new Step(label: "Capacité thermique fluide froid", formula: "Cf = qf × ρ × cp / 3600", substituted: $"Cf = {(Fmt.n(qf))} × {(Fmt.n(pf.rho))} × {(Fmt.n(pf.cp, 0))} / 3600", result: $"Cf = {(Fmt.n(Cf, 1))} W/K"), new Step(label: "Sortie chaude", formula: "Tcs = Tce − P / Cc", substituted: $"Tcs = {(Fmt.n(tce))} − {(Fmt.n(P, 0))} / {(Fmt.n(Cc, 1))}", result: $"Tcs = {(Fmt.n(tcs, 2))} °C"), new Step(label: "Sortie froide", formula: "Tfs = Tfe + P / Cf", substituted: $"Tfs = {(Fmt.n(tfe))} + {(Fmt.n(P, 0))} / {(Fmt.n(Cf, 1))}", result: $"Tfs = {(Fmt.n(tfs, 2))} °C"), new Step(label: $"Écarts aux extrémités ({(contre ? "contre-courant" : "co-courant")})", formula: contre ? "ΔT1 = Tce − Tfs ; ΔT2 = Tcs − Tfe" : "ΔT1 = Tce − Tfe ; ΔT2 = Tcs − Tfs", substituted: "", result: $"ΔT1 = {(Fmt.n(d1, 2))} K ; ΔT2 = {(Fmt.n(d2, 2))} K"), new Step(label: "Différence de température logarithmique moyenne", formula: "DTLM = (ΔT1 − ΔT2) / ln(ΔT1 / ΔT2)", substituted: $"DTLM = ({(Fmt.n(d1, 2))} − {(Fmt.n(d2, 2))}) / ln({(Fmt.n(d1, 2))} / {(Fmt.n(d2, 2))})", result: $"DTLM = {(Fmt.n(dtlm, 2))} K"), new Step(label: "Efficacité", formula: "ε = P / [Cmin × (Tce − Tfe)]", substituted: $"ε = {(Fmt.n(P, 0))} / [{(Fmt.n(cmin, 1))} × {(Fmt.n(tce - tfe, 1))}]", result: $"ε = {(Fmt.n(eps, 3))}"), new Step(label: "Coefficient global et NUT", formula: "UA = P / DTLM ; NUT = UA / Cmin", substituted: $"UA = {(Fmt.n(P, 0))} / {(Fmt.n(dtlm, 2))}", result: $"UA = {(Fmt.n(ua, 0))} W/K ; NUT = {(Fmt.n(ntu, 2))}"), ];
            r.notes = [$"Rapport des capacités Cr = Cmin/Cmax = {(Fmt.n(cr, 3))}.", "Surface d'échange : A = UA / U, avec U ≈ 3000 à 6000 W/(m²·K) pour un échangeur à plaques eau/eau, 20 à 60 W/(m²·K) pour air/eau à ailettes (ordre de grandeur)."];
            return r;
        }
    }
    public sealed class VentMasseConduit : Calculator {
        public override string id => "vent.masse-conduit";
        public override string title => "Masse de conduits en tôle galvanisée";
        public override Category category => Cat.ventilation;
        public override string summary => "Surface développée et masse d'un réseau de conduits circulaires ou rectangulaires en acier galvanisé selon les dimensions et l'épaisseur de tôle.";
        public override List<string> references => ["NF EN 1505 (conduits rectangulaires - dimensions) et NF EN 1506 (conduits circulaires - dimensions)", "NF EN 1507 et NF EN 12237 (résistance et étanchéité)", "NF EN 10346 (tôles galvanisées en continu - revêtement Z275)", "NF DTU 68.3"];
        public override List<string> limits => ["Épaisseurs automatiques : valeurs usuelles de la profession (NF EN 1505/1506 fixent les dimensions, pas les épaisseurs) - vérifier la classe de pression et le fabricant", "Masse volumique de l'acier 7850 kg/m³ ; revêtement Z275 compté à 0,275 kg/m² de tôle", "Agrafages, recouvrements, brides et raccords couverts par un pourcentage forfaitaire"];
        public override List<Field> fields => [Field.choice("forme", "Forme", [new Choice("circ", "Circulaire"), new Choice("rect", "Rectangulaire")], "rect", group: "Conduit"), Field.number("d", "Diamètre", unit: "mm", 315, min: 50, group: "Conduit"), Field.number("a", "Largeur a", unit: "mm", 600, min: 50, group: "Conduit"), Field.number("b", "Hauteur b", unit: "mm", 400, min: 50, group: "Conduit"), Field.number("l", "Longueur", unit: "m", 25, min: 0.1, group: "Conduit"), Field.toggle("eauto", "Épaisseur usuelle automatique", true, group: "Tôle"), Field.number("e", "Épaisseur imposée", unit: "mm", 0.8, min: 0.3, max: 3, step: 0.1, group: "Tôle"), Field.number("maj", "Majoration agrafages / raccords", unit: "%", 10, min: 0, max: 50, step: 1, group: "Tôle"), ];
        public double epaisseurUsuelle(bool circ, double dim) {
            if (circ) {
                return dim <= 200 ? 0.5 : dim <= 500 ? 0.6 : dim <= 800 ? 0.8 : dim <= 1250 ? 1.0 : 1.2;
            }
            return dim <= 500 ? 0.6 : dim <= 1000 ? 0.8 : dim <= 2000 ? 1.0 : 1.2;
        }
        public override CalcResult compute(Inputs i) {
            var circ = i.str("forme") == "circ";
            var L = i.num("l");
            var maj = max(0, i.num("maj")) / 100;
            if (!(L > 0)) {
                return CalcResult.failure("La longueur doit être strictement positive.");
            }
            double per = default;
            double dimMax = default;
            string dimTxt = default;
            if (circ) {
                var d = i.num("d");
                if (!(d > 0)) {
                    return CalcResult.failure("Diamètre invalide.");
                }
                per = Math.PI * d / 1000;
                dimMax = d;
                dimTxt = $"Ø {(Fmt.n(d, 0))} mm";
            } else {
                var a = i.num("a");
                var b = i.num("b");
                if (!((a > 0) && (b > 0))) {
                    return CalcResult.failure("Dimensions invalides.");
                }
                per = 2 * (a + b) / 1000;
                dimMax = max(a, b);
                dimTxt = $"{(Fmt.n(a, 0))} × {(Fmt.n(b, 0))} mm";
            }
            var e = i.@bool("eauto") ? epaisseurUsuelle(circ: circ, dim: dimMax) : i.num("e");
            if (!(e > 0)) {
                return CalcResult.failure("Épaisseur invalide.");
            }
            var surf = per * L;
            var mS = e / 1000 * 7850 + 0.275;
            var m = surf * mS * (1 + maj);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Masse totale", value: Fmt.n(m, 1), unit: "kg", highlight: true), new KeyResult(label: "Masse linéique", value: Fmt.n(m / L, 2), unit: "kg/m"), new KeyResult(label: "Surface de tôle développée", value: Fmt.n(surf, 2), unit: "m²"), new KeyResult(label: "Épaisseur retenue", value: Fmt.n(e, 2), unit: "mm"), new KeyResult(label: "Masse surfacique", value: Fmt.n(mS, 2), unit: "kg/m²"), ];
            if (!i.@bool("eauto")) {
                var eu = epaisseurUsuelle(circ: circ, dim: dimMax);
                r.checks.append(new Check(label: "Épaisseur vs épaisseur usuelle", computed: Fmt.u(e, "mm", 2), limit: "≥ " + Fmt.u(eu, "mm", 2), status: e >= eu ? Status.ok : Status.warning));
            }
            r.steps = [new Step(label: $"Périmètre ({(dimTxt)})", formula: circ ? "Pé = π × D" : "Pé = 2 × (a + b)", substituted: "", result: $"Pé = {(Fmt.n(per, 3))} m"), new Step(label: "Surface développée", formula: "S = Pé × L", substituted: $"S = {(Fmt.n(per, 3))} × {(Fmt.n(L))}", result: $"S = {(Fmt.n(surf, 2))} m²"), new Step(label: "Masse surfacique tôle Z275", formula: "ms = e × 7850 + 0,275", substituted: $"ms = {(Fmt.n(e / 1000, 4))} × 7850 + 0,275", result: $"ms = {(Fmt.n(mS, 2))} kg/m²"), new Step(label: "Masse totale", formula: "M = S × ms × (1 + maj)", substituted: $"M = {(Fmt.n(surf, 2))} × {(Fmt.n(mS, 2))} × (1 + {(Fmt.n(maj, 2))})", result: $"M = {(Fmt.n(m, 1))} kg"), ];
            r.tables = [new ResultTable(title: "Épaisseurs usuelles retenues (tôle galvanisée)", headers: ["Conduit", "Dimension", "Épaisseur"], rows: [["Circulaire spiralé", "Ø ≤ 200 mm", "0,5 mm"], ["Circulaire spiralé", "200 < Ø ≤ 500 mm", "0,6 mm"], ["Circulaire spiralé", "500 < Ø ≤ 800 mm", "0,8 mm"], ["Circulaire spiralé", "800 < Ø ≤ 1250 mm", "1,0 mm"], ["Circulaire spiralé", "Ø > 1250 mm", "1,2 mm"], ["Rectangulaire", "grand côté ≤ 500 mm", "0,6 mm"], ["Rectangulaire", "500 < côté ≤ 1000 mm", "0,8 mm"], ["Rectangulaire", "1000 < côté ≤ 2000 mm", "1,0 mm"], ["Rectangulaire", "côté > 2000 mm", "1,2 mm"]])];
            r.notes = ["Ajouter le calorifuge et les supports pour le dimensionnement des suspentes."];
            return r;
        }
    }
    public static readonly List<(string id, string nom, double i)> solaireMax = [("n", "Nord", 44), ("ne", "Nord-Est", 435), ("e", "Est", 516), ("se", "Sud-Est", 334), ("s", "Sud", 157), ("so", "Sud-Ouest", 334), ("o", "Ouest", 516), ("no", "Nord-Ouest", 435), ("h", "Horizontal (lanterneau)", 754)];
    public sealed class VentClimatisation : Calculator {
        public override string id => "vent.climatisation";
        public override string title => "Puissance de climatisation (bilan simplifié)";
        public override Category category => Cat.ventilation;
        public override string summary => "Bilan frigorifique d'été d'un local : apports par les parois, les vitrages ensoleillés selon l'orientation, les occupants, l'éclairage, les équipements et l'air neuf (sensible et latent).";
        public override List<string> references => ["Carrier - System Design Manual, Part 1 « Load Estimating », table 6 (apports solaires par vitrage)", "ASHRAE Handbook - Fundamentals 2017, chap. 18, tableau 1 (dégagements des occupants)", "NF EN ISO 52016-1 (méthode de référence - calcul des besoins de froid)", "NF EN 16798-1 (conditions intérieures de conception)"];
        public override List<string> limits => ["Méthode simplifiée de pointe : apports solaires maximaux de chaque orientation additionnés (non-simultanéité ignorée, résultat conservatif)", "Inertie et déphasage des parois non modélisés : l'ensoleillement des parois opaques est représenté par une majoration forfaitaire de ΔT", "Rayonnement de référence : 40° N, juillet ; à adapter pour les latitudes françaises (43 à 51° N)", "Pour un dimensionnement contractuel, utiliser une simulation horaire (NF EN ISO 52016-1 ou ASHRAE RTS)"];
        public override List<Field> fields { get {
                List<Field> f = [Field.number("te", "Température extérieure de base", unit: "°C", 32, min: 15, max: 50, group: "Conditions"), Field.number("hre", "Humidité relative extérieure", unit: "%", 40, min: 5, max: 100, group: "Conditions"), Field.number("ti", "Température intérieure de consigne", unit: "°C", 26, min: 16, max: 30, group: "Conditions"), Field.number("hri", "Humidité relative intérieure", unit: "%", 50, min: 20, max: 80, group: "Conditions"), Field.number("sol", "Surface au sol", unit: "m²", 30, min: 1, group: "Local"), Field.number("am", "Murs extérieurs opaques (hors vitrages)", unit: "m²", 25, min: 0, group: "Parois opaques"), Field.number("um", "U des murs", unit: "W/(m²·K)", 0.4, min: 0.05, max: 5, step: 0.05, group: "Parois opaques"), Field.number("at", "Toiture / plafond sur extérieur", unit: "m²", 0, min: 0, group: "Parois opaques"), Field.number("ut", "U de la toiture", unit: "W/(m²·K)", 0.25, min: 0.05, max: 5, step: 0.05, group: "Parois opaques"), Field.number("dts", "Majoration d'ensoleillement des parois opaques", unit: "K", 5, min: 0, max: 25, group: "Parois opaques", help: "Écart équivalent ajouté pour l'ensoleillement : 3 à 8 K murs, 10 à 20 K toitures sombres"), Field.number("uv", "U des vitrages", unit: "W/(m²·K)", 1.4, min: 0.5, max: 6, step: 0.1, group: "Vitrages"), Field.number("g", "Facteur solaire du vitrage g", unit: "", 0.6, min: 0.05, max: 0.9, step: 0.05, group: "Vitrages"), Field.number("fp", "Coefficient de protection solaire", unit: "", 1, min: 0.1, max: 1, step: 0.05, group: "Vitrages", help: "1 = sans protection ; ≈ 0,6 store intérieur clair ; ≈ 0,2 store extérieur / brise-soleil"), ];
                foreach (var o in solaireMax) {
                    f.append(Field.number("v_" + o.id, $"Vitrage {(o.nom)}", unit: "m²", o.id == "s" ? 4 : (o.id == "o" ? 3 : 0), min: 0, group: "Vitrages"));
                }
                f.AddRange([Field.number("nocc", "Nombre d'occupants", unit: "", 3, min: 0, step: 1, group: "Apports internes"), Field.choice("act", "Activité", [new Choice("repos", "Assis au repos (60 / 40 W)"), new Choice("bureau", "Travail de bureau (75 / 55 W)"), new Choice("leger", "Debout, activité légère (90 / 95 W)"), new Choice("physique", "Travail physique (110 / 185 W)")], "bureau", group: "Apports internes"), Field.number("ecl", "Éclairage", unit: "W/m²", 8, min: 0, group: "Apports internes"), Field.number("equ", "Équipements (informatique, appareils)", unit: "W", 600, min: 0, step: 50, group: "Apports internes"), Field.number("qv", "Débit d'air neuf (ou infiltrations)", unit: "m³/h", 75, min: 0, step: 5, group: "Air neuf"), Field.number("eff", "Efficacité de récupération sur l'air neuf", unit: "%", 0, min: 0, max: 95, group: "Air neuf"), Field.number("marge", "Marge de sécurité", unit: "%", 10, min: 0, max: 50, group: "Résultat"), ]);
                return f;
        } }
        public override CalcResult compute(Inputs i) {
            var te = i.num("te");
            var ti = i.num("ti");
            if (!(te > ti)) {
                return CalcResult.failure("La température extérieure doit être supérieure à la consigne intérieure en été.");
            }
            var dt = te - ti;
            var hre = min(max(i.num("hre"), 0), 100);
            var hri = min(max(i.num("hri"), 0), 100);
            var p = 101325.0;
            var ext = new EtatAir(t: te, hr: hre, p: p);
            var @int = new EtatAir(t: ti, hr: hri, p: p);
            var g = i.num("g");
            var fp = i.num("fp");
            if (!((g > 0) && (fp > 0))) {
                return CalcResult.failure("Facteur solaire et coefficient de protection doivent être positifs.");
            }
            var qMur = i.num("am") * i.num("um") * (dt + i.num("dts"));
            var qToit = i.num("at") * i.num("ut") * (dt + 2 * i.num("dts"));
            var aVit = 0.0;
            var qSol = 0.0;
            List<List<string>> rowsV = [];
            foreach (var o in solaireMax) {
                var a = max(0, i.num("v_" + o.id));
                if (!(a > 0)) {
                    continue;
                }
                var q = a * o.i * g / 0.87 * fp;
                aVit += a;
                qSol += q;
                rowsV.append([o.nom, Fmt.u(a, "m²"), Fmt.u(o.i, "W/m²", 0), Fmt.u(q, "W", 0)]);
            }
            var qVitCond = aVit * i.num("uv") * dt;
            (double, double) occ = default;
            switch (i.str("act")) {
              case "repos":
                occ = (60, 40); break;
              case "leger" : occ = (90, 95); break;
              case "physique" : occ = (110, 185); break;
                default : occ = (75, 55);
                break;
            }
            var n = max(0, i.num("nocc"));
            var qOccS = n * occ.Item1;
            var qOccL = n * occ.Item2;
            var qEcl = i.num("ecl") * i.num("sol");
            var qEqu = i.num("equ");
            var qv = max(0, i.num("qv")) * (1 - min(0.95, max(0, i.num("eff")) / 100));
            var qAirS = 0.34 * qv * dt;
            var dw = max(0, ext.w - @int.w) * 1000;
            var qAirL = 0.834 * qv * dw;
            var sens = qMur + qToit + qVitCond + qSol + qOccS + qEcl + qEqu + qAirS;
            var lat = qOccL + qAirL;
            var marge = max(0, i.num("marge")) / 100;
            var tot = (sens + lat) * (1 + marge);
            var shr = sens / max(1, sens + lat);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Puissance frigorifique à installer", value: Fmt.n(tot / 1000, 2), unit: "kW", highlight: true), new KeyResult(label: "Charge sensible", value: Fmt.n(sens / 1000, 2), unit: "kW"), new KeyResult(label: "Charge latente", value: Fmt.n(lat / 1000, 2), unit: "kW"), new KeyResult(label: "Facteur de chaleur sensible", value: Fmt.n(shr, 2), unit: ""), new KeyResult(label: "Ratio surfacique", value: Fmt.n(tot / max(1, i.num("sol")), 0), unit: "W/m²"), new KeyResult(label: "Équivalent", value: Fmt.n(tot / 293.07, 0), unit: "kBTU/h"), ];
            List<List<string>> rows = [["Murs opaques", Fmt.u(qMur, "W", 0), "-"], ["Toiture", Fmt.u(qToit, "W", 0), "-"], ["Vitrages - conduction", Fmt.u(qVitCond, "W", 0), "-"], ["Vitrages - rayonnement solaire", Fmt.u(qSol, "W", 0), "-"], ["Occupants", Fmt.u(qOccS, "W", 0), Fmt.u(qOccL, "W", 0)], ["Éclairage", Fmt.u(qEcl, "W", 0), "-"], ["Équipements", Fmt.u(qEqu, "W", 0), "-"], ["Air neuf / infiltrations", Fmt.u(qAirS, "W", 0), Fmt.u(qAirL, "W", 0)], ["Total (hors marge)", Fmt.u(sens, "W", 0), Fmt.u(lat, "W", 0)]];
            r.tables = [new ResultTable(title: "Décomposition des apports", headers: ["Poste", "Sensible", "Latent"], rows: rows, highlightRow: rows.count() - 1)];
            if (!rowsV.isEmpty()) {
                r.tables.append(new ResultTable(title: $"Apports solaires par orientation (g = {(Fmt.n(g, 2))}, protection {(Fmt.n(fp, 2))})", headers: ["Orientation", "Surface", "I max (simple vitrage)", "Apport"], rows: rowsV));
            }
            r.steps = [new Step(label: "Parois opaques", formula: "Qmur = A × U × (Te − Ti + ΔTs) ; Qtoit = A × U × (Te − Ti + 2 ΔTs)", substituted: $"Qmur = {(Fmt.n(i.num("am")))} × {(Fmt.n(i.num("um")))} × ({(Fmt.n(dt))} + {(Fmt.n(i.num("dts")))})", result: $"Qmur = {(Fmt.n(qMur, 0))} W ; Qtoit = {(Fmt.n(qToit, 0))} W"), new Step(label: "Vitrages - conduction", formula: "Qv = ΣAv × Uv × (Te − Ti)", substituted: $"Qv = {(Fmt.n(aVit))} × {(Fmt.n(i.num("uv")))} × {(Fmt.n(dt))}", result: $"Qv = {(Fmt.n(qVitCond, 0))} W"), new Step(label: "Vitrages - rayonnement", formula: "Qsol = Σ Av × Imax × g / 0,87 × Fp", substituted: $"g = {(Fmt.n(g, 2))} ; Fp = {(Fmt.n(fp, 2))}", result: $"Qsol = {(Fmt.n(qSol, 0))} W"), new Step(label: "Occupants (ASHRAE)", formula: "Qocc = n × (qs ; ql)", substituted: $"Qocc = {(Fmt.n(n, 0))} × ({(Fmt.n(occ.Item1, 0))} ; {(Fmt.n(occ.Item2, 0))})", result: $"{(Fmt.n(qOccS, 0))} W sensible ; {(Fmt.n(qOccL, 0))} W latent"), new Step(label: "Éclairage et équipements", formula: "Qecl = pecl × Ssol ; Qéqu saisi", substituted: $"Qecl = {(Fmt.n(i.num("ecl")))} × {(Fmt.n(i.num("sol")))}", result: $"Qecl = {(Fmt.n(qEcl, 0))} W ; Qéqu = {(Fmt.n(qEqu, 0))} W"), new Step(label: "Air neuf - sensible", formula: "Qas = 0,34 × qv,eff × (Te − Ti)", substituted: $"Qas = 0,34 × {(Fmt.n(qv, 1))} × {(Fmt.n(dt))}", result: $"Qas = {(Fmt.n(qAirS, 0))} W"), new Step(label: "Air neuf - latent", formula: $"Qal = 0,834 × qv,eff × (We − Wi), W en {HumiditeAbsolue.Unite}  (0,834 = 1,2 × 2 501 / 3 600)", substituted: $"Qal = 0,834 × {(Fmt.n(qv, 1))} × ({HumiditeAbsolue.Texte(ext.w)} − {HumiditeAbsolue.Texte(@int.w)})", result: $"Qal = {(Fmt.n(qAirL, 0))} W"), new Step(label: "Puissance à installer", formula: "P = (Qsensible + Qlatent) × (1 + marge)", substituted: $"P = ({(Fmt.n(sens, 0))} + {(Fmt.n(lat, 0))}) × (1 + {(Fmt.n(marge, 2))})", result: $"P = {(Fmt.n(tot, 0))} W"), ];
            r.notes = [$"Humidité absolue extérieure {HumiditeAbsolue.AvecUnite(ext.w)}, intérieure {HumiditeAbsolue.AvecUnite(@int.w)} (formules ASHRAE).", "Ordres de grandeur : 60 à 100 W/m² en logement, 80 à 150 W/m² en bureau fortement vitré."];
            r.charts = [new PsychroChart(title: "Diagramme de l'air humide - conditions de base", points: [new PsychroPoint("Extérieur", t: te, w: ext.w * 1000), new PsychroPoint("Intérieur", t: ti, w: @int.w * 1000)], segments: [new PsychroSegment(0, 1, label: "air neuf à traiter")], comfort: true)];
            return r;
        }
    }
    public sealed class VentPiscine : Calculator {
        public override string id => "vent.piscine";
        public override string title => "Déshumidification de piscine couverte";
        public override Category category => Cat.ventilation;
        public override string summary => "Débit d'eau évaporée d'un bassin couvert selon VDI 2089 et débit d'air neuf nécessaire pour maintenir l'humidité de la halle.";
        public override List<string> references => ["VDI 2089 Blatt 1 (2010) « Technique du bâtiment des piscines couvertes », § 6 (évaporation, coefficients β)", "ASHRAE Handbook - HVAC Applications 2019, chap. 6 « Natatoriums »", "Arrêté du 7 avril 1981 modifié (piscines recevant du public - hygiène)"];
        public override List<string> limits => ["Formule d'évaporation VDI 2089 : mD = β / (RD × T) × (ps − pa) × A, T = moyenne eau/air en K", "Coefficient β tabulé selon l'usage (VDI 2089 tableau 3)", "Débit d'air neuf calculé sur l'humidité absolue extérieure de dimensionnement (VDI : 9 g d'eau/kg d'air sec en été)", "Hors condensation sur parois froides et hors apport des plages mouillées"];
        public override List<Field> fields => [Field.number("a", "Surface du plan d'eau", unit: "m²", 50, min: 1, group: "Bassin"), Field.choice("usage", "Usage (coefficient β, VDI 2089)", [new Choice("couvert", "Bassin couvert par une bâche (β = 0,7 m/h)"), new Choice("repos", "Bassin au repos, inoccupé (β = 7 m/h)"), new Choice("prive", "Bassin privé / hôtel (β = 21 m/h)"), new Choice("public", "Bassin public, profondeur > 1,35 m (β = 28 m/h)"), new Choice("loisir", "Bassin de loisirs, faible profondeur (β = 40 m/h)"), new Choice("vagues", "Bassin à vagues / jeux d'eau (β = 50 m/h)")], "prive", group: "Bassin"), Field.number("tw", "Température de l'eau", unit: "°C", 28, min: 10, max: 40, group: "Bassin"), Field.number("ta", "Température de l'air de la halle", unit: "°C", 30, min: 10, max: 40, group: "Halle"), Field.number("hr", "Humidité relative de la halle", unit: "%", 50, min: 20, max: 90, group: "Halle"), Field.number("tx", "Température extérieure de dimensionnement", unit: "°C", 26, min: - 20, max: 40, group: "Air extérieur"), Field.number("hrx", "Humidité relative extérieure", unit: "%", 43, min: 5, max: 100, group: "Air extérieur", help: "26 °C / 43 % ≈ 9 g d'eau/kg d'air sec : valeur de dimensionnement d'été retenue par VDI 2089"), ];
        public double beta(string u) {
            switch (u) {
              case "couvert":
                return 0.7;
              case "repos" : return 7;
              case "public" : return 28;
              case "loisir" : return 40;
              case "vagues" : return 50;
                default : return 21;
                break;
            }
        }
        public override CalcResult compute(Inputs i) {
            var A = i.num("a");
            var tw = i.num("tw");
            var ta = i.num("ta");
            var hr = i.num("hr");
            if (!(A > 0)) {
                return CalcResult.failure("La surface du plan d'eau doit être strictement positive.");
            }
            if (!((hr > 0) && (hr <= 100))) {
                return CalcResult.failure("Humidité relative invalide.");
            }
            var p = 101325.0;
            var b = beta(i.str("usage"));
            var ps = pSat(tw);
            var air = new EtatAir(t: ta, hr: hr, p: p);
            var ext = new EtatAir(t: i.num("tx"), hr: min(100, max(1, i.num("hrx"))), p: p);
            var T = (tw + ta) / 2 + 273.15;
            var dp = ps - air.pv;
            if (!(dp > 0)) {
                return CalcResult.failure("Pression de vapeur de l'air ≥ pression saturante à la surface de l'eau : pas d'évaporation (condensation sur le plan d'eau).");
            }
            var md = b / (461.52 * T) * dp * A;
            var dw = air.w - ext.w;
            if (!(dw > 0.0002)) {
                return CalcResult.failure("L'air extérieur est aussi humide que la halle : la déshumidification par air neuf est impossible, prévoir un déshumidificateur thermodynamique.");
            }
            var qm = md / dw;
            var qv = qm * ext.v;
            var pLat = md * 2430.0 / 3600;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Eau évaporée", value: Fmt.n(md, 2), unit: "kg/h", highlight: true), new KeyResult(label: "Débit d'air neuf nécessaire", value: Fmt.n(qv, 0), unit: "m³/h", highlight: true), new KeyResult(label: "Débit massique d'air sec", value: Fmt.n(qm, 0), unit: "kg/h"), new KeyResult(label: "Taux d'évaporation", value: Fmt.n(md / A * 1000, 0), unit: "g/(h·m²)"), new KeyResult(label: "Puissance latente d'évaporation", value: Fmt.n(pLat, 2), unit: "kW"), new KeyResult(label: "Humidité absolue halle / extérieur", value: $"{HumiditeAbsolue.Texte(air.w)} / {HumiditeAbsolue.Texte(ext.w)}", unit: HumiditeAbsolue.Unite), ];
            r.checks = [checkLE("Humidité absolue de la halle (limite de lourdeur VDI 2089)", HumiditeAbsolue.EnGrammes(air.w), 14.3, unit: HumiditeAbsolue.Unite, decimals: 1), checkGE("Air plus chaud que l'eau (Ta − Tw ≥ 2 K recommandé)", ta - tw, 2, unit: "K", decimals: 1), checkLE("Humidité relative de la halle", hr, 64, unit: "%", decimals: 0), ];
            r.steps = [new Step(label: "Pression de vapeur saturante à la température de l'eau", formula: "ps = 610,94 × exp(17,625 Tw / (Tw + 243,04))", substituted: $"Tw = {(Fmt.n(tw, 1))} °C", result: $"ps = {(Fmt.n(ps, 0))} Pa"), new Step(label: "Pression partielle de vapeur dans la halle", formula: "pa = HR × pvs(Ta)", substituted: $"pa = {(Fmt.n(hr / 100, 2))} × {(Fmt.n(air.pvs, 0))}", result: $"pa = {(Fmt.n(air.pv, 0))} Pa"), new Step(label: "Évaporation (VDI 2089)", formula: "mD = β / (RD × T) × (ps − pa) × A,  RD = 461,52 J/(kg·K)", substituted: $"mD = {(Fmt.n(b))} / (461,52 × {(Fmt.n(T, 2))}) × ({(Fmt.n(ps, 0))} − {(Fmt.n(air.pv, 0))}) × {(Fmt.n(A))}", result: $"mD = {(Fmt.n(md, 2))} kg/h"), new Step(label: "Débit d'air sec à renouveler", formula: $"qm = mD / (Wi − We), Wi et We en {HumiditeAbsolue.UniteMoteur}", substituted: $"qm = {(Fmt.n(md, 2))} / ({(Fmt.n(air.w, 5))} − {(Fmt.n(ext.w, 5))})", result: $"qm = {(Fmt.n(qm, 0))} kg/h"), new Step(label: "Débit volumique d'air neuf", formula: "qv = qm × v_ext", substituted: $"qv = {(Fmt.n(qm, 0))} × {(Fmt.n(ext.v, 4))}", result: $"qv = {(Fmt.n(qv, 0))} m³/h"), ];
            r.notes = [$"Point de rosée de la halle : {(Fmt.n(air.td, 1))} °C - les parois et vitrages doivent rester au-dessus (soufflage le long des baies).", "Pendant les heures de fermeture, une bâche réduit l'évaporation d'environ 90 % (β = 0,7 au lieu de 7 m/h)."];
            r.charts = [new PsychroChart(title: "Diagramme de l'air humide - halle de piscine", points: [new PsychroPoint("Extérieur", t: ext.t, w: ext.w * 1000), new PsychroPoint("Halle", t: air.t, w: air.w * 1000), new PsychroPoint("Surface d'eau", t: tw, w: Psy.wSat(tw) * 1000)], segments: [new PsychroSegment(0, 1, label: "air neuf"), new PsychroSegment(2, 1, label: "évaporation", dashed: true)])];
            return r;
        }
    }
    public sealed class Denree {
        public string id;
        public string nom;
        public double cp1;
        public double cp2;
        public double lf;
        public double tc;
        public Denree(string id, string nom, double cp1, double cp2, double lf, double tc) {
            this.id = id;
            this.nom = nom;
            this.cp1 = cp1;
            this.cp2 = cp2;
            this.lf = lf;
            this.tc = tc;
        }
    }
    public static readonly List<Denree> denrees = [new Denree(id: "boeuf", nom: "Viande de bœuf", cp1: 3.08, cp2: 1.67, lf: 233, tc: - 1.7), new Denree(id: "porc", nom: "Viande de porc", cp1: 2.85, cp2: 1.59, lf: 210, tc: - 2.2), new Denree(id: "volaille", nom: "Volaille", cp1: 3.32, cp2: 1.77, lf: 247, tc: - 2.8), new Denree(id: "poisson", nom: "Poisson", cp1: 3.60, cp2: 1.89, lf: 266, tc: - 2.2), new Denree(id: "legumes", nom: "Fruits et légumes", cp1: 3.85, cp2: 1.95, lf: 300, tc: - 1.0), new Denree(id: "lait", nom: "Produits laitiers (lait)", cp1: 3.93, cp2: 2.02, lf: 290, tc: - 0.6), new Denree(id: "boissons", nom: "Boissons", cp1: 4.00, cp2: 2.00, lf: 315, tc: - 1.0)];
    public sealed class VentChambreFroide : Calculator {
        public override string id => "vent.chambre-froide";
        public override string title => "Chambre froide - bilan simplifié (U unique)";
        public override Category category => Cat.froid;
        public override string summary => "Bilan journalier d'une chambre froide positive ou négative : parois, refroidissement et congélation des denrées, renouvellement d'air, éclairage, personnel, puis puissance selon le temps de marche.";
        public override List<string> references => ["ASHRAE Handbook - Refrigeration 2018, chap. 24 « Refrigerated-Facility Loads » (éq. 1 à 9, tableau 1)", "ASHRAE Handbook - Refrigeration 2018, chap. 19 (propriétés thermiques des denrées)", "NF EN 378-1 à 4 (systèmes frigorifiques - sécurité)", "Règlement (CE) 853/2004 (températures de conservation des denrées d'origine animale)"];
        public override List<string> limits => ["Chaleur de respiration des fruits et légumes, dégivrage et moteurs des ventilateurs d'évaporateur couverts par la marge", "Renouvellement d'air saisi en nombre de volumes par jour (ouvertures de porte, ASHRAE tableau 1 pour un usage moyen)", "Dégagement des personnes : q = 272 − 6 × Ti (W), ASHRAE chap. 24 éq. 9"];
        public override List<Field> fields => [Field.number("l", "Longueur intérieure", unit: "m", 3, min: 0.5, group: "Chambre"), Field.number("w", "Largeur intérieure", unit: "m", 3, min: 0.5, group: "Chambre"), Field.number("h", "Hauteur intérieure", unit: "m", 2.5, min: 1, group: "Chambre"), Field.number("u", "U des panneaux (murs, plafond, sol)", unit: "W/(m²·K)", 0.35, min: 0.05, max: 3, step: 0.01, group: "Chambre", help: "Panneau PU 60 mm ≈ 0,37 ; 80 mm ≈ 0,28 ; 100 mm ≈ 0,22 ; 150 mm ≈ 0,15"), Field.number("ti", "Température de la chambre", unit: "°C", 2, min: - 40, max: 15, group: "Températures"), Field.number("hri", "Humidité relative intérieure", unit: "%", 90, min: 30, max: 100, group: "Températures"), Field.number("te", "Température ambiante autour de la chambre", unit: "°C", 25, min: - 10, max: 50, group: "Températures"), Field.number("hre", "Humidité relative ambiante", unit: "%", 60, min: 10, max: 100, group: "Températures"), Field.choice("prod", "Denrée", denrees.map(a0 => new Choice(a0.id, a0.nom)), "boeuf", group: "Denrées"), Field.number("m", "Masse entrante par jour", unit: "kg/j", 500, min: 0, group: "Denrées"), Field.number("tp", "Température d'entrée des denrées", unit: "°C", 10, min: - 40, max: 60, group: "Denrées"), Field.number("tref", "Durée de refroidissement", unit: "h", 24, min: 1, max: 48, group: "Denrées"), Field.number("n", "Renouvellements d'air", unit: "vol/j", 20, min: 0, max: 200, group: "Exploitation", help: "ASHRAE : ≈ 23 vol/j pour 20 m³, 13 pour 50 m³, 9 pour 100 m³ (chambres positives, usage moyen)"), Field.number("pecl", "Éclairage", unit: "W", 100, min: 0, group: "Exploitation"), Field.number("hecl", "Durée d'éclairage", unit: "h/j", 4, min: 0, max: 24, group: "Exploitation"), Field.number("np", "Personnes", unit: "", 1, min: 0, step: 1, group: "Exploitation"), Field.number("hp", "Présence par personne", unit: "h/j", 2, min: 0, max: 24, group: "Exploitation"), Field.number("marche", "Temps de marche du groupe", unit: "h/j", 16, min: 4, max: 24, group: "Résultat", help: "Usuel : 16 h en positif (dégivrage naturel), 18 à 20 h en négatif"), Field.number("marge", "Marge (dégivrage, ventilateurs, respiration)", unit: "%", 10, min: 0, max: 50, group: "Résultat"), ];
        public override CalcResult compute(Inputs i) {
            var L = i.num("l");
            var W = i.num("w");
            var H = i.num("h");
            if (!((L > 0) && (W > 0) && (H > 0))) {
                return CalcResult.failure("Dimensions de la chambre invalides.");
            }
            var ti = i.num("ti");
            var te = i.num("te");
            if (!(te > ti)) {
                return CalcResult.failure("La température ambiante doit être supérieure à celle de la chambre.");
            }
            var marche = i.num("marche");
            var tref = i.num("tref");
            if (!((marche > 0) && (tref > 0))) {
                return CalcResult.failure("Temps de marche et durée de refroidissement doivent être positifs.");
            }
            if (!((denrees.first(a0 => a0.id == i.str("prod")) ?? denrees.first()) is {} d)) {
                return CalcResult.failure("Denrée inconnue.");
            }
            var V = L * W * H;
            var S = 2 * (L * W + L * H + W * H);
            var qPar = i.num("u") * S * (te - ti) * 24.0 / 1000;
            var m = max(0, i.num("m"));
            var tp = i.num("tp");
            var qProdKJ = 0.0;
            var txtProd = "";
            if (tp <= ti) {
                qProdKJ = 0;
                txtProd = "Denrées entrant à la température de stockage : pas de charge";
            } else if (ti >= d.tc) {
                qProdKJ = m * d.cp1 * (tp - ti);
                txtProd = $"Q = m × cp1 × (Tp − Ti) = {(Fmt.n(m))} × {(Fmt.n(d.cp1))} × {(Fmt.n(tp - ti))}";
            } else {
                var part1 = tp > d.tc ? m * d.cp1 * (tp - d.tc) : 0;
                var part2 = tp > d.tc ? m * d.lf : 0;
                var part3 = m * d.cp2 * (min(tp, d.tc) - ti);
                qProdKJ = part1 + part2 + part3;
                txtProd = $"Q = m × [cp1 (Tp − Tc) + Lf + cp2 (Tc − Ti)] = {(Fmt.n(m))} × [{(Fmt.n(d.cp1))} × {(Fmt.n(max(0, tp - d.tc)))} + {(Fmt.n(tp > d.tc ? d.lf : 0, 0))} + {(Fmt.n(d.cp2))} × {(Fmt.n(min(tp, d.tc) - ti))}]";
            }
            var qProd = qProdKJ / 3600 * 24 / tref;
            var p = 101325.0;
            var ext = new EtatAir(t: te, hr: min(100, max(1, i.num("hre"))), p: p);
            var @int = new EtatAir(t: ti, hr: min(100, max(1, i.num("hri"))), p: p);
            var dh = max(0, ext.h - @int.h);
            var qAir = V * max(0, i.num("n")) * @int.rho * dh / 3600;
            var qEcl = i.num("pecl") * i.num("hecl") / 1000;
            var qPers1 = 272 - 6 * ti;
            var qPers = max(0, i.num("np")) * qPers1 * i.num("hp") / 1000;
            var total = qPar + qProd + qAir + qEcl + qPers;
            var marge = max(0, i.num("marge")) / 100;
            var totM = total * (1 + marge);
            var P = totM / marche;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Puissance frigorifique à installer", value: Fmt.n(P, 2), unit: "kW", highlight: true), new KeyResult(label: "Besoin journalier (marge comprise)", value: Fmt.n(totM, 1), unit: "kWh/j"), new KeyResult(label: "Volume de la chambre", value: Fmt.n(V, 1), unit: "m³"), new KeyResult(label: "Surface des parois", value: Fmt.n(S, 1), unit: "m²"), new KeyResult(label: "Ratio volumique", value: Fmt.n(P * 1000 / V, 0), unit: "W/m³"), ];
            List<List<string>> rows = [["Parois", Fmt.u(qPar, "kWh/j", 2), Fmt.pct(100 * qPar / max(total, 1e-9))], [$"Denrées ({(d.nom)})", Fmt.u(qProd, "kWh/j", 2), Fmt.pct(100 * qProd / max(total, 1e-9))], ["Renouvellement d'air", Fmt.u(qAir, "kWh/j", 2), Fmt.pct(100 * qAir / max(total, 1e-9))], ["Éclairage", Fmt.u(qEcl, "kWh/j", 2), Fmt.pct(100 * qEcl / max(total, 1e-9))], ["Personnel", Fmt.u(qPers, "kWh/j", 2), Fmt.pct(100 * qPers / max(total, 1e-9))], ["Total hors marge", Fmt.u(total, "kWh/j", 2), "100 %"]];
            r.tables = [new ResultTable(title: "Bilan journalier", headers: ["Poste", "Énergie", "Part"], rows: rows, highlightRow: rows.count() - 1)];
            r.steps = [new Step(label: "Parois", formula: "Qp = U × S × (Te − Ti) × 24", substituted: $"Qp = {(Fmt.n(i.num("u")))} × {(Fmt.n(S, 1))} × {(Fmt.n(te - ti))} × 24 / 1000", result: $"Qp = {(Fmt.n(qPar, 2))} kWh/j"), new Step(label: $"Denrées ({(d.nom)} : cp1 {(Fmt.n(d.cp1))}, cp2 {(Fmt.n(d.cp2))} kJ/(kg·K), Lf {(Fmt.n(d.lf, 0))} kJ/kg, Tc {(Fmt.n(d.tc, 1))} °C)", formula: "Qd = Q / 3600 × 24 / t_refroidissement", substituted: txtProd + $" = {(Fmt.n(qProdKJ, 0))} kJ", result: $"Qd = {(Fmt.n(qProd, 2))} kWh/j"), new Step(label: "Renouvellement d'air", formula: "Qa = V × n × ρi × (he − hi) / 3600", substituted: $"Qa = {(Fmt.n(V, 1))} × {(Fmt.n(i.num("n")))} × {(Fmt.n(@int.rho, 3))} × ({(Fmt.n(ext.h, 1))} − {(Fmt.n(@int.h, 1))}) / 3600", result: $"Qa = {(Fmt.n(qAir, 2))} kWh/j"), new Step(label: "Éclairage", formula: "Qe = P × t", substituted: $"Qe = {(Fmt.n(i.num("pecl")))} × {(Fmt.n(i.num("hecl")))} / 1000", result: $"Qe = {(Fmt.n(qEcl, 2))} kWh/j"), new Step(label: "Personnel (ASHRAE)", formula: "Qpers = n × (272 − 6 Ti) × t", substituted: $"Qpers = {(Fmt.n(i.num("np"), 0))} × {(Fmt.n(qPers1, 0))} × {(Fmt.n(i.num("hp")))} / 1000", result: $"Qpers = {(Fmt.n(qPers, 2))} kWh/j"), new Step(label: "Puissance selon le temps de marche", formula: "P = ΣQ × (1 + marge) / t_marche", substituted: $"P = {(Fmt.n(total, 2))} × (1 + {(Fmt.n(marge, 2))}) / {(Fmt.n(marche))}", result: $"P = {(Fmt.n(P, 2))} kW"), ];
            if (ti < 0 && marche > 20) {
                r.checks.append(new Check(label: "Temps de marche en froid négatif", computed: Fmt.u(marche, "h/j", 0), limit: "≤ 20 h/j (dégivrage)", status: Status.warning));
            }
            if (ti >= 0 && marche > 18) {
                r.checks.append(new Check(label: "Temps de marche en froid positif", computed: Fmt.u(marche, "h/j", 0), limit: "≤ 18 h/j (dégivrage naturel)", status: Status.warning));
            }
            r.notes = [$"Enthalpie de l'air ambiant {(Fmt.n(ext.h, 1))} kJ/kg, de la chambre {(Fmt.n(@int.h, 1))} kJ/kg (formules ASHRAE).", "Températures réglementaires usuelles : viandes ≤ +7 °C (carcasses), volailles ≤ +4 °C, produits surgelés ≤ −18 °C."];
            return r;
        }
    }
    public sealed class VentBatterieFroide : Calculator {
        public override string id => "vent.batterie-froide";
        public override string title => "Batterie froide (puissance frigorifique)";
        public override Category category => Cat.ventilation;
        public override string summary => "Puissance frigorifique d'une batterie froide de CTA par bilan enthalpique, part sensible et latente, condensats, par la méthode ADP / facteur de bypass.";
        public override List<string> references => ["ASHRAE Handbook - Fundamentals, chap. 1 « Psychrometrics » (enthalpie de l'air humide)", "ASHRAE Handbook - HVAC Systems and Equipment, chap. « Air-Cooling and Dehumidifying Coils » (ADP, bypass factor)"];
        public override List<string> limits => ["Sortie de batterie sur la droite entrée → ADP (point de rosée apparent de la batterie) : modèle simplifié", "Facteur de bypass usuel 0,05 à 0,20 selon le nombre de rangs ; ADP usuel 7 à 12 °C en eau glacée 6/12 °C", "Si l'ADP dépasse le point de rosée de l'air entrant, la batterie travaille en régime sec (pas de condensats)"];
        public override List<Field> fields => [Field.number("qv", "Débit d'air", unit: "m³/h", 1000, min: 1, step: 100, group: "Air entrant"), Field.number("t1", "Température d'entrée", unit: "°C", 32, min: 0, max: 60, step: 0.5, group: "Air entrant"), Field.number("hr1", "Humidité relative d'entrée", unit: "%", 40, min: 1, max: 100, step: 1, group: "Air entrant"), Field.number("adp", "Point de rosée apparent ADP", unit: "°C", 10, min: - 5, max: 25, step: 0.5, group: "Batterie"), Field.number("bf", "Facteur de bypass BF", unit: "", 0.15, min: 0, max: 0.9, step: 0.01, group: "Batterie"), Field.number("z", "Altitude", unit: "m", 0, min: - 400, max: 4000, step: 50, group: "Batterie"), ];
        public override CalcResult compute(Inputs i) {
            var qv = i.num("qv");
            var t1 = i.num("t1");
            var hr1 = i.num("hr1");
            var adp = i.num("adp");
            var bf = i.num("bf");
            var p = pAtm(i.num("z"));
            if (!((qv > 0) && (hr1 > 0) && (hr1 <= 100) && (bf >= 0) && (bf < 1))) {
                return CalcResult.failure("Débit positif, HR entre 1 et 100 % et BF entre 0 et 1.");
            }
            if (!(adp < t1)) {
                return CalcResult.failure("L'ADP doit être inférieur à la température d'entrée.");
            }
            var w1 = Psy.w(t: t1, hr: hr1, p: p);
            var wAdp = Psy.wSat(adp, p: p);
            var sec = wAdp >= w1;
            var t2 = adp + bf * (t1 - adp);
            var w2 = sec ? w1 : wAdp + bf * (w1 - wAdp);
            var h1 = Psy.h(t: t1, w: w1);
            var h2 = Psy.h(t: t2, w: w2);
            var hX = Psy.h(t: t1, w: w2);
            var qm = qv / Psy.v(t: t1, w: w1, p: p);
            var P = qm * (h1 - h2) / 3600;
            var Ps = qm * (hX - h2) / 3600;
            var Pl = P - Ps;
            var cond = qm * (w1 - w2);
            var hr2 = Psy.hr(t: t2, w: w2, p: p);
            var td1 = Psy.tRosee(w: w1, p: p);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Puissance frigorifique totale", value: Fmt.n(P, 2), unit: "kW", highlight: true), new KeyResult(label: "Puissance sensible", value: Fmt.n(Ps, 2), unit: "kW"), new KeyResult(label: "Puissance latente", value: Fmt.n(Pl, 2), unit: "kW"), new KeyResult(label: "Température de soufflage", value: Fmt.n(t2, 1), unit: "°C"), new KeyResult(label: "HR au soufflage", value: Fmt.n(hr2, 0), unit: "%"), new KeyResult(label: "Débit de condensats", value: Fmt.n(cond, 2), unit: "kg/h"), new KeyResult(label: "Facteur de chaleur sensible SHR", value: Fmt.n(P > 0 ? Ps / P : 1, 2)), ];
            r.checks = [new Check(label: "Régime de la batterie", computed: sec ? "sec" : "humide (déshumidification)", limit: $"ADP < rosée entrée ({(Fmt.n(td1, 1))} °C)", status: sec ? Status.warning : Status.ok), checkLE("HR au soufflage (risque de gouttelettes)", hr2, 95, unit: "%", decimals: 0), ];
            r.steps = [new Step(label: "État d'entrée", formula: $"W1 = 0,621945 pv / (p − pv) ; h1 = 1,006 T + W (2501 + 1,86 T), W en {HumiditeAbsolue.UniteMoteur} dans ces formules", substituted: $"T1 = {(Fmt.n(t1, 1))} °C ; HR1 = {(Fmt.n(hr1, 0))} %", result: $"W1 = {HumiditeAbsolue.AvecUnite(w1)} ; h1 = {(Fmt.n(h1, 2))} kJ/kg"), new Step(label: "Sortie de batterie", formula: "T2 = ADP + BF (T1 − ADP) ; W2 = WADP + BF (W1 − WADP)", substituted: $"ADP = {(Fmt.n(adp, 1))} °C (WADP = {HumiditeAbsolue.AvecUnite(wAdp)}) ; BF = {(Fmt.n(bf, 2))}", result: $"T2 = {(Fmt.n(t2, 2))} °C ; W2 = {HumiditeAbsolue.AvecUnite(w2)} ; h2 = {(Fmt.n(h2, 2))} kJ/kg"), new Step(label: "Débit massique d'air sec", formula: "qm = qv / v1", substituted: $"v1 = {(Fmt.n(Psy.v(t: t1, w: w1, p: p), 4))} m³/kg", result: $"qm = {(Fmt.n(qm, 0))} kg/h"), new Step(label: "Puissance frigorifique", formula: "P = qm (h1 − h2) / 3 600", substituted: $"P = {(Fmt.n(qm, 0))} × ({(Fmt.n(h1, 2))} − {(Fmt.n(h2, 2))}) / 3 600", result: $"P = {(Fmt.n(P, 2))} kW"), new Step(label: "Condensats", formula: $"qcond = qm (W1 − W2), W1 et W2 en {HumiditeAbsolue.UniteMoteur}", substituted: "", result: $"qcond = {(Fmt.n(cond, 2))} kg/h"), ];
            r.charts = [new PsychroChart(title: "Diagramme de l'air humide - refroidissement et déshumidification", points: [new PsychroPoint("Entrée", t: t1, w: w1 * 1000), new PsychroPoint("Soufflage", t: t2, w: w2 * 1000), new PsychroPoint("ADP", t: adp, w: wAdp * 1000)], segments: [new PsychroSegment(0, 1, label: "batterie froide"), new PsychroSegment(1, 2, dashed: true)], pressure: p)];
            r.notes = ["Évacuer les condensats par un siphon adapté à la dépression du caisson.", "Puissance à majorer de 5 à 10 % pour l'encrassement et l'échauffement du ventilateur placé après la batterie."];
            return r;
        }
    }
    public sealed class VentEvolutions : Calculator {
        public override string id => "vent.evolutions-air";
        public override string title => "Évolutions de l'air humide (traitement d'air)";
        public override Category category => Cat.ventilation;
        public override string summary => "Enchaîne jusqu'à trois traitements d'air (mélange, chauffage, refroidissement, humidification adiabatique ou vapeur) et les trace sur le diagramme de l'air humide, avec la puissance de chaque étape.";
        public override List<string> references => ["ASHRAE Handbook - Fundamentals, chap. 1 « Psychrometrics » (mélange adiabatique, humidification, refroidissement)", "Diagramme de Carrier (température sèche / humidité absolue)"];
        public override List<string> limits => ["Humidification adiabatique à enthalpie constante ; humidification vapeur à température constante (vapeur saturée à 100 °C)", "Refroidissement sur la droite vers l'ADP (régime sec si l'ADP dépasse le point de rosée)", "Pertes et apports des ventilateurs non pris en compte", "Débit massique d'air sec constant : un mélange à x % remplace x % du débit amont par de l'air B (fractions en masse d'air sec)", "Pression fixe de 101 325 Pa (niveau de la mer)"];
        public static readonly List<Choice> types = [new Choice("aucun", "Aucune"), new Choice("melange", "Mélange avec l'air B (part de B en %)"), new Choice("chauffage", "Chauffage jusqu'à T (°C)"), new Choice("refroid", "Refroidissement jusqu'à T (°C), vers l'ADP"), new Choice("adiab", "Humidification adiabatique jusqu'à HR (%)"), new Choice("vapeur", "Humidification vapeur jusqu'à HR (%)")];
        public static readonly List<(string, double)> defs = [("melange", 60), ("chauffage", 25), ("adiab", 40)];
        public override List<Field> fields { get {
                List<Field> f = [Field.number("qv", "Débit d'air", unit: "m³/h", 2000, min: 1, step: 100, group: "Air de départ A", help: "Débit total traité, volume compté à l'état A ; le débit massique d'air sec qui s'en déduit reste le même tout au long des évolutions"), Field.number("ta", "Température sèche", unit: "°C", 5, min: - 30, max: 60, step: 0.5, group: "Air de départ A"), Field.number("hra", "Humidité relative", unit: "%", 80, min: 1, max: 100, step: 1, group: "Air de départ A"), Field.number("tb", "Température de l'air B (repris)", unit: "°C", 20, min: - 30, max: 60, step: 0.5, group: "Air B (pour un mélange)"), Field.number("hrb", "Humidité relative de l'air B", unit: "%", 50, min: 1, max: 100, step: 1, group: "Air B (pour un mélange)"), Field.number("adp", "ADP de la batterie froide", unit: "°C", 10, min: - 5, max: 25, step: 0.5, group: "Air B (pour un mélange)"), ];
                for (int k = 1; k <= 3; k++) {
                    f.append(Field.choice($"type{(k)}", $"Évolution {(k)}", types, defs [k - 1].Item1, group: $"Évolution {(k)}"));
                    f.append(Field.number($"val{(k)}", $"Valeur cible {(k)}", unit: "", defs [k - 1].Item2, step: 1, group: $"Évolution {(k)}", help: "Mélange : % d'air B ; chauffage / refroidissement : °C ; humidification : HR en %"));
                }
                return f;
        } }
        public override CalcResult compute(Inputs i) {
            var p = 101325.0;
            var qv = i.num("qv");
            if (!(qv > 0)) {
                return CalcResult.failure("Le débit d'air doit être positif.");
            }
            var t = i.num("ta");
            var w = Psy.w(t: t, hr: i.num("hra"), p: p);
            var qm = qv / Psy.v(t: t, w: w, p: p);
            var pts = new[] { new PsychroPoint("A", t: t, w: w * 1000) }.ToList();
            List<PsychroSegment> segs = [];
            List<Step> steps = [];
            List<List<string>> rows = [];
            int letter = 66;
            var wB = Psy.w(t: i.num("tb"), hr: i.num("hrb"), p: p);
            var tB = i.num("tb");
            var bAjoute = false;
            var pChaud = 0.0;
            var pFroid = 0.0;
            var eauInj = 0.0;
            var cond = 0.0;
            var eauEntree = qm * w;
            List<List<string>> bilan = [["Air A entrant", "entrée", Fmt.n(qm * w, 3)]];
            var sorties = 0.0;
            for (int k = 1; k <= 3; k++) {
                var type = i.str($"type{(k)}");
                var v = i.num($"val{(k)}");
                if (type == "aucun") {
                    continue;
                }
                var h0 = Psy.h(t: t, w: w);
                var w0 = w;
                var nom = "";
                switch (type) {
                  case "melange":
                    if (!((v >= 0) && (v <= 100))) {
                        return CalcResult.failure($"Évolution {(k)} : la part d'air B doit être comprise entre 0 et 100 %.");
                    }
                    var x = v / 100;
                    var hB = Psy.h(t: tB, w: wB);
                    w = (1 - x) * w + x * wB;
                    t = Psy.tFromH(h: (1 - x) * h0 + x * hB, w: w);
                    nom = $"Mélange avec {(Fmt.n(v, 0))} % d'air B";
                    if (!bAjoute) {
                        pts.append(new PsychroPoint("B", t: tB, w: wB * 1000));
                        bAjoute = true;
                    }
                    break;
                  case "chauffage":
                    if (!(v > t)) {
                        return CalcResult.failure($"Évolution {(k)} : la température de chauffage doit dépasser {(Fmt.n(t, 1))} °C.");
                    }
                    t = v;
                    nom = $"Chauffage à {(Fmt.n(v, 1))} °C";
                    break;
                  case "refroid":
                    var adp = i.num("adp");
                    var wA = Psy.wSat(adp, p: p);
                    if (!((v < t) && (v > adp))) {
                        return CalcResult.failure($"Évolution {(k)} : la température visée doit être comprise entre l'ADP ({(Fmt.n(adp, 1))} °C) et {(Fmt.n(t, 1))} °C.");
                    }
                    var s = (t - v) / (t - adp);
                    if (wA < w) {
                        w -= s * (w - wA);
                    }
                    t = v;
                    nom = $"Refroidissement à {(Fmt.n(v, 1))} °C (ADP {(Fmt.n(adp, 1))} °C)";
                    break;
                  case "adiab":
                    var hrNow = Psy.hr(t: t, w: w, p: p);
                    if (!((v > hrNow) && (v <= 100))) {
                        return CalcResult.failure($"Évolution {(k)} : l'HR visée doit être comprise entre {(Fmt.n(hrNow, 0))} et 100 %.");
                    }
                    var lo = Psy.tSatH(h0, p: p);
                    var hi = t;
                    for (int _k = 0; _k < 60; _k++) {
                        var m = (lo + hi) / 2;
                        var wm = (h0 - 1.006 * m) / (2501 + 1.86 * m);
                        if (Psy.hr(t: m, w: wm, p: p) > v) {
                            lo = m;
                        } else {
                            hi = m;
                        }
                    }
                    t = (lo + hi) / 2;
                    w = (h0 - 1.006 * t) / (2501 + 1.86 * t);
                    nom = $"Humidification adiabatique à {(Fmt.n(v, 0))} % HR";
                    break;
                  case "vapeur":
                    var hrNow2 = Psy.hr(t: t, w: w, p: p);
                    if (!((v > hrNow2) && (v <= 100))) {
                        return CalcResult.failure($"Évolution {(k)} : l'HR visée doit être comprise entre {(Fmt.n(hrNow2, 0))} et 100 %.");
                    }
                    w = Psy.w(t: t, hr: v, p: p);
                    nom = $"Humidification vapeur à {(Fmt.n(v, 0))} % HR";
                    break;
                  default:
                    continue;
                }
                var h1 = type == "vapeur" ? h0 + (w - w0) * 2676 : Psy.h(t: t, w: w);
                var P = type == "melange" ? 0 : qm * (h1 - h0) / 3600;
                string court = new Dictionary<string, string> { ["melange"] = $"Mélange {(Fmt.n(v, 0))} % B", ["chauffage"] = "Chauffage", ["refroid"] = "Refroidissement", ["adiab"] = "Humid. adiabatique", ["vapeur"] = "Humid. vapeur" }.get(type) ?? type;
                if (type == "chauffage" || type == "vapeur") {
                    pChaud += P;
                }
                if (type == "refroid") {
                    pFroid += - P;
                }
                // V-03 : eau d'équipement (injectée, condensats) séparée de l'eau transportée par les flux
                if (type == "adiab" || type == "vapeur") {
                    eauInj += qm * (w - w0);
                    bilan.append([$"{(k)}. Eau injectée", "entrée", Fmt.n(qm * (w - w0), 3)]);
                } else if (type == "refroid" && w < w0) {
                    cond += qm * (w0 - w);
                    bilan.append([$"{(k)}. Condensats", "sortie", Fmt.n(qm * (w0 - w), 3)]);
                } else if (type == "melange") {
                    var x = v / 100;
                    eauEntree += qm * x * wB;
                    sorties += qm * x * w0;
                    bilan.append([$"{(k)}. Air B entrant ({(Fmt.n(v, 0))} %)", "entrée", Fmt.n(qm * x * wB, 3)]);
                    bilan.append([$"{(k)}. Air amont écarté ({(Fmt.n(v, 0))} %)", "sortie", Fmt.n(qm * x * w0, 3)]);
                }
                letter += 1;
                var lab = ((char)letter).ToString();
                var from = pts.count() - 1 - (type == "melange" && bAjoute && pts.last()?.label == "B" ? 1 : 0);
                pts.append(new PsychroPoint(lab, t: t, w: w * 1000));
                segs.append(new PsychroSegment(from, pts.count() - 1, label: $"{(k)}"));
                if (type == "melange") {
                    segs.append(new PsychroSegment(pts.firstIndex(a0 => a0.label == "B") ?? 0, pts.count() - 1, dashed: true));
                }
                steps.append(new Step(label: $"Évolution {(k)} : {(nom)}", formula: type == "melange" ? "W = (1 − x) WA + x WB ; h = (1 − x) hA + x hB" : "P = qm × Δh / 3 600", substituted: $"h : {(Fmt.n(h0, 2))} → {(Fmt.n(h1, 2))} kJ/kg ; W : {HumiditeAbsolue.Texte(w0)} → {HumiditeAbsolue.AvecUnite(w)}", result: $"{(lab)} : {(Fmt.n(t, 1))} °C, {(Fmt.n(Psy.hr(t: t, w: w, p: p), 0))} % HR ; P = {(Fmt.n(P, 2))} kW"));
                rows.append([$"{(k)}. {(court)}", $"{(lab)} : {(Fmt.n(t, 1))} °C / {(Fmt.n(Psy.hr(t: t, w: w, p: p), 0))} %", HumiditeAbsolue.Texte(w), Fmt.u(P, "kW", 2)]);
            }
            if (!(!rows.isEmpty())) {
                return CalcResult.failure("Choisir au moins une évolution.");
            }
            var hrF = Psy.hr(t: t, w: w, p: p);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "État final", value: $"{(Fmt.n(t, 1))} °C / {(Fmt.n(min(hrF, 100), 0))} %", highlight: true), new KeyResult(label: "Puissance de chauffage", value: Fmt.n(pChaud, 2), unit: "kW"), new KeyResult(label: "Puissance frigorifique", value: Fmt.n(pFroid, 2), unit: "kW"), new KeyResult(label: "Eau injectée (humidification)", value: Fmt.n(eauInj, 2), unit: "kg/h"), new KeyResult(label: "Condensats", value: Fmt.n(cond, 2), unit: "kg/h"), new KeyResult(label: "Débit massique d'air sec", value: Fmt.n(qm, 0), unit: "kg/h"), ];
            // Bilan d'eau global : entrées (A, B, injectée) = sorties (air soufflé, air écarté, condensats)
            var eauSortie = qm * w;
            var ecartBilan = (eauEntree + eauInj) - (eauSortie + sorties + cond);
            bilan.append(["Air soufflé", "sortie", Fmt.n(eauSortie, 3)]);
            r.checks = [checkLE("HR finale (pas de brouillard)", hrF, 100, unit: "%", decimals: 0, warnAbove: 0.95), new Check(label: "Bilan d'eau fermé (entrées − sorties)", computed: Fmt.u(ecartBilan, "kg/h", 6), limit: "|écart| < 1e-6 kg/h", status: Math.Abs(ecartBilan) < 1e-6 ? Status.ok : Status.fail)];
            r.steps = steps;
            r.tables = [new ResultTable(title: "Enchaînement des évolutions", headers: ["Évolution", "Point obtenu", $"W ({HumiditeAbsolue.Unite})", "Puissance"], rows: rows), new ResultTable(title: "Bilan d'eau", headers: ["Flux", "Sens", "Eau (kg/h)"], rows: bilan)];
            r.charts = [new PsychroChart(title: "Diagramme de l'air humide - évolutions", points: pts, segments: segs, pressure: p, comfort: true)];
            return r;
        }
    }
}
