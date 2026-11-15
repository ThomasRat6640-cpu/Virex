// Porté depuis Sources/CalculLibre/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace CalculLibre.Core;

public static partial class DonneesModules
{
    public static List<Calculator> all => [new DonEau(), new DonAirHumide(), new DonGlycol(), new DonRosee(), new DonConvPression(), new DonConvUnites(), new DonCoutConstruction()];
    public static double? donInterp(List<double> xs, List<double> ys, double x) {
        if (!((xs.count() == ys.count()) && ((xs.firstV()) is {} first) && ((xs.lastV()) is {} last) && (x >= first - 1e-9) && (x <= last + 1e-9))) {
            return null;
        }
        for (int k = 1; k < xs.count(); k++) {
            if (!(x <= xs [k] + 1e-12)) continue;
            var t = (x - xs [k - 1]) / (xs [k] - xs [k - 1]);
            return ys [k - 1] + t * (ys [k] - ys [k - 1]);
        }
        return ys.lastV();
    }
    public static double donPsatMagnus(double t) {
        return t >= 0 ? 610.94 * exp(17.625 * t / (t + 243.04)) : 611.21 * exp(22.587 * t / (t + 273.86));
    }
    public sealed class DonEau : Calculator {
        public override string id => "don.eau";
        public override string title => "Propriétés de l'eau liquide (0 à 100 °C)";
        public override Category category => Cat.donnees;
        public override string summary => "Masse volumique, chaleur massique, conductivité, viscosités, nombre de Prandtl et pression de vapeur saturante de l'eau à une température donnée.";
        public override List<string> references => ["IAPWS-IF97 / IAPWS-95 (propriétés thermodynamiques de l'eau) — valeurs à pression de saturation, ou 1 atm en dessous de 100 °C", "IAPWS 2008 (viscosité) et IAPWS 2011 (conductivité thermique)", "VDI-Wärmeatlas, 11e éd., partie D2.1 (tables eau)"];
        public override List<string> limits => ["Table embarquée tous les 10 °C, interpolation linéaire (écart < 0,5 % sur ρ, cp, λ ; < 2 % sur μ)", "Eau pure sous 1 atm (100 °C : pression de saturation 1,014 bar)"];
        public static readonly List<double> T = [0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100];
        public static readonly List<double> rho = [999.84, 999.70, 998.21, 995.65, 992.22, 988.03, 983.20, 977.76, 971.79, 965.31, 958.35];
        public static readonly List<double> cp = [4.2176, 4.1921, 4.1818, 4.1784, 4.1785, 4.1806, 4.1843, 4.1895, 4.1963, 4.2050, 4.2159];
        public static readonly List<double> lam = [0.5610, 0.5800, 0.5984, 0.6154, 0.6305, 0.6435, 0.6543, 0.6631, 0.6700, 0.6753, 0.6791];
        public static readonly List<double> mu = [1.7914, 1.3060, 1.0016, 0.7972, 0.6527, 0.5465, 0.4660, 0.4035, 0.3540, 0.3142, 0.2816];
        public static readonly List<double> psat = [0.6112, 1.2282, 2.3393, 4.2470, 7.3849, 12.352, 19.946, 31.201, 47.414, 70.182, 101.42];
        public override List<Field> fields => [Field.number("t", "Température", unit: "°C", 20, min: 0, max: 100, step: 1), ];
        public override CalcResult compute(Inputs i) {
            var t = i.num("t");
            if (!(((donInterp(T, rho, t)) is {} r0) && ((donInterp(T, cp, t)) is {} c0) && ((donInterp(T, lam, t)) is {} l0) && ((donInterp(T, mu, t)) is {} m0) && ((donInterp(T, psat, t)) is {} p0))) {
                return CalcResult.failure("Température hors de la plage 0–100 °C.");
            }
            var nu = m0 * 1e-3 / r0;
            var pr = c0 * 1000 * m0 * 1e-3 / l0;
            var a = l0 / (r0 * c0 * 1000);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Masse volumique ρ", value: Fmt.n(r0, 2), unit: "kg/m³", highlight: true), new KeyResult(label: "Chaleur massique cp", value: Fmt.n(c0, 4), unit: "kJ/(kg·K)"), new KeyResult(label: "Conductivité thermique λ", value: Fmt.n(l0, 4), unit: "W/(m·K)"), new KeyResult(label: "Viscosité dynamique μ", value: Fmt.n(m0, 4), unit: "mPa·s"), new KeyResult(label: "Viscosité cinématique ν", value: Fmt.n(nu * 1e6, 4), unit: "mm²/s"), new KeyResult(label: "Nombre de Prandtl Pr", value: Fmt.n(pr, 2), unit: ""), new KeyResult(label: "Diffusivité thermique a", value: Fmt.n(a * 1e7, 3), unit: "×10⁻⁷ m²/s"), new KeyResult(label: "Pression de vapeur saturante", value: Fmt.n(p0, 3), unit: "kPa"), new KeyResult(label: "Capacité volumique ρ·cp", value: Fmt.n(r0 * c0 / 3600, 4), unit: "kWh/(m³·K)"), ];
            r.steps = [new Step(label: "Interpolation linéaire entre deux lignes de la table", formula: "y = y1 + (T − T1)/(T2 − T1) × (y2 − y1)", substituted: $"T = {(Fmt.n(t, 1))} °C", result: $"ρ = {(Fmt.n(r0, 2))} kg/m³ ; cp = {(Fmt.n(c0, 4))} kJ/(kg·K)"), new Step(label: "Viscosité cinématique", formula: "ν = μ / ρ", substituted: $"ν = {(Fmt.n(m0, 4))}×10⁻³ / {(Fmt.n(r0, 2))}", result: $"ν = {(Fmt.n(nu * 1e6, 4))} mm²/s"), new Step(label: "Nombre de Prandtl", formula: "Pr = cp × μ / λ", substituted: $"Pr = {(Fmt.n(c0 * 1000, 0))} × {(Fmt.n(m0 * 1e-3, 6))} / {(Fmt.n(l0, 4))}", result: $"Pr = {(Fmt.n(pr, 2))}"), ];
            r.tables = [new ResultTable(title: "Table embarquée (eau sous 1 atm)", headers: ["T (°C)", "ρ (kg/m³)", "cp (kJ/(kg·K))", "λ (W/(m·K))", "μ (mPa·s)", "psat (kPa)"], rows: T.indices().map(k => new[] { Fmt.n(T [k], 0), Fmt.n(rho [k], 2), Fmt.n(cp [k], 4), Fmt.n(lam [k], 4), Fmt.n(mu [k], 4), Fmt.n(psat [k], 3) }.ToList()), highlightRow: T.firstIndex(a0 => abs(a0 - t) < 0.01))];
            return r;
        }
    }
    public sealed class DonAirHumide : Calculator {
        public override string id => "don.air-humide";
        public override string title => "Propriétés de l'air humide";
        public override Category category => Cat.donnees;
        public override string summary => "Humidité absolue, enthalpie, masse volumique, point de rosée et température humide de l'air à partir de T, HR et de la pression.";
        public override List<string> references => ["ASHRAE Handbook — Fundamentals 2021, chapitre 1 « Psychrometrics » (relations des gaz parfaits)", "NF EN ISO 13788 annexe E (pression de vapeur saturante)", "Pression atmosphérique selon l'altitude : atmosphère normalisée ISO 2533"];
        public override List<string> limits => ["Air humide assimilé à un mélange de gaz parfaits ; −40 à +60 °C", "Température humide obtenue par itération sur l'équation psychrométrique (thermomètre ventilé)"];
        public override List<Field> fields => [Field.number("t", "Température sèche", unit: "°C", 20, min: - 40, max: 60, step: 0.5), Field.number("hr", "Humidité relative", unit: "%", 50, min: 0.1, max: 100, step: 1), Field.choice("pmode", "Pression", [new Choice("alt", "Calculée selon l'altitude"), new Choice("p", "Saisie")], "alt"), Field.number("alt", "Altitude", unit: "m", 0, min: - 400, max: 5000, step: 10), Field.number("p", "Pression atmosphérique", unit: "hPa", 1013.25, min: 500, max: 1100, step: 1), ];
        public override CalcResult compute(Inputs i) {
            var t = i.num("t");
            var hr = i.num("hr") / 100;
            if (!((t >= - 40) && (t <= 60))) {
                return CalcResult.failure("Température hors plage (−40 à 60 °C).");
            }
            if (!((hr > 0) && (hr <= 1))) {
                return CalcResult.failure("L'humidité relative doit être comprise entre 0 et 100 %.");
            }
            var P = i.str("pmode") == "p" ? i.num("p") * 100 : 101325 * pow(1 - 2.25577e-5 * i.num("alt"), 5.2559);
            if (!(P > 10000)) {
                return CalcResult.failure("Pression atmosphérique invalide.");
            }
            var ps = donPsatMagnus(t);
            var pv = hr * ps;
            if (!(pv < P)) {
                return CalcResult.failure("Pression de vapeur supérieure à la pression totale.");
            }
            var x = 0.621945 * pv / (P - pv);
            var h = 1.006 * t + x * (2501 + 1.86 * t);
            var rhoAs = (P - pv) / (287.055 * (t + 273.15));
            var rho = rhoAs * (1 + x);
            var v = 1 / rhoAs;
            var lnr = log(pv / 610.94);
            var td = 243.04 * lnr / (17.625 - lnr);
            var lo = - 40.0;
            var hi = t;
            for (int _k = 0; _k < 60; _k++) {
                var th = (lo + hi) / 2;
                var pss = donPsatMagnus(th);
                var xs = 0.621945 * pss / (P - pss);
                var xc = ((2501 - 2.326 * th) * xs - 1.006 * (t - th)) / (2501 + 1.86 * t - 4.186 * th);
                if (xc > x) {
                    hi = th;
                } else {
                    lo = th;
                }
            }
            var tw = (lo + hi) / 2;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Humidité absolue x", value: Fmt.n(x * 1000, 2), unit: "g/kg as", highlight: true), new KeyResult(label: "Enthalpie h", value: Fmt.n(h, 2), unit: "kJ/kg as"), new KeyResult(label: "Point de rosée", value: Fmt.n(td, 1), unit: "°C"), new KeyResult(label: "Température humide", value: Fmt.n(tw, 1), unit: "°C"), new KeyResult(label: "Masse volumique de l'air humide", value: Fmt.n(rho, 4), unit: "kg/m³"), new KeyResult(label: "Volume massique", value: Fmt.n(v, 4), unit: "m³/kg as"), new KeyResult(label: "Pression de vapeur pv / psat", value: $"{(Fmt.n(pv, 0))} / {(Fmt.n(ps, 0))}", unit: "Pa"), new KeyResult(label: "Pression totale", value: Fmt.n(P / 100, 1), unit: "hPa"), ];
            r.steps = [new Step(label: "Pression de vapeur saturante (Magnus)", formula: "psat = 610,94 × exp(17,625 t / (t + 243,04))", substituted: $"psat = 610,94 × exp(17,625 × {(Fmt.n(t, 1))} / ({(Fmt.n(t, 1))} + 243,04))", result: $"psat = {(Fmt.n(ps, 1))} Pa"), new Step(label: "Humidité absolue", formula: "x = 0,622 × pv / (P − pv), pv = HR × psat", substituted: $"x = 0,622 × {(Fmt.n(pv, 1))} / ({(Fmt.n(P, 0))} − {(Fmt.n(pv, 1))})", result: $"x = {(Fmt.n(x * 1000, 3))} g/kg"), new Step(label: "Enthalpie", formula: "h = 1,006 t + x (2501 + 1,86 t)", substituted: $"h = 1,006 × {(Fmt.n(t, 1))} + {(Fmt.n(x, 5))} × (2501 + 1,86 × {(Fmt.n(t, 1))})", result: $"h = {(Fmt.n(h, 2))} kJ/kg as"), new Step(label: "Masse volumique", formula: "ρ = (P − pv) / (Ra T) × (1 + x), Ra = 287,055 J/(kg·K)", substituted: $"ρ = ({(Fmt.n(P, 0))} − {(Fmt.n(pv, 0))}) / (287,055 × {(Fmt.n(t + 273.15, 2))}) × {(Fmt.n(1 + x, 4))}", result: $"ρ = {(Fmt.n(rho, 4))} kg/m³"), ];
            r.notes = ["Exemple de contrôle (ASHRAE) : 20 °C, 50 %, 101 325 Pa → x ≈ 7,3 g/kg, h ≈ 38,6 kJ/kg, rosée ≈ 9,3 °C, humide ≈ 13,8 °C."];
            r.charts = [new PsychroChart(title: "Diagramme de l'air humide", points: [new PsychroPoint("A", t: t, w: x * 1000), .. (td > - 30 ? new List<PsychroPoint> { new PsychroPoint("Rosée", t: td, w: x * 1000) } : new List<PsychroPoint>())], segments: td > - 30 ? [new PsychroSegment(0, 1, dashed: true)] : [], pressure: P, comfort: true)];
            return r;
        }
    }
    public sealed class DonGlycol : Calculator {
        public override string id => "don.glycol";
        public override string title => "Propriétés des eaux glycolées (MEG / MPG)";
        public override Category category => Cat.donnees;
        public override string summary => "Point de congélation, masse volumique, chaleur massique et viscosité de solutions de monoéthylène et monopropylène glycol à 30, 35 et 40 %.";
        public override List<string> references => ["ASHRAE Handbook — Fundamentals 2021, chapitre 31 « Physical properties of secondary coolants », tableaux 4 à 7 (éthylène et propylène glycol)", "Dow Chemical, « Engineering and Operating Guide for DOWTHERM SR-1 and DOWFROST » (tables de propriétés)", "Concentrations exprimées en % massique"];
        public override List<string> limits => ["Valeurs tabulées représentatives à −10, 0, 20, 40 et 60 °C ; interpolation linéaire (écart typique < 3 %, < 10 % sur la viscosité à froid)", "Fluides neufs non inhibés : les fluides du commerce (inhibiteurs) peuvent différer de quelques pour cent", "En dessous de −10 °C (ou du point de congélation), utiliser les données du fabricant"];
        public static readonly List<double> Tt = [- 10, 0, 20, 40, 60];
        public static readonly Dictionary<string, (double tf, List<double> rho, List<double> cp, List<double> mu)> data = new() { ["meg30"] = (- 15.0, [1048, 1046, 1040, 1031, 1020], [3.65, 3.67, 3.72, 3.77, 3.82], [6.2, 4.0, 2.1, 1.3, 0.85]), ["meg35"] = (- 19.0, [1056, 1054, 1047, 1038, 1027], [3.54, 3.57, 3.63, 3.68, 3.74], [7.6, 4.8, 2.4, 1.45, 0.95]), ["meg40"] = (- 24.0, [1064, 1061, 1054, 1044, 1033], [3.43, 3.46, 3.53, 3.59, 3.65], [9.4, 5.7, 2.8, 1.65, 1.05]), ["mpg30"] = (- 12.0, [1033, 1031, 1024, 1015, 1004], [3.83, 3.85, 3.89, 3.93, 3.97], [9.5, 5.5, 2.5, 1.4, 0.88]), ["mpg35"] = (- 16.0, [1038, 1035, 1028, 1018, 1007], [3.76, 3.78, 3.83, 3.88, 3.92], [12.5, 7.0, 3.0, 1.6, 1.0]), ["mpg40"] = (- 21.0, [1042, 1040, 1032, 1021, 1010], [3.67, 3.70, 3.76, 3.82, 3.87], [17.0, 9.0, 3.7, 1.9, 1.15]) };
        public override List<Field> fields => [Field.choice("fluide", "Fluide", [new Choice("meg30", "MEG 30 % (éthylène glycol)"), new Choice("meg35", "MEG 35 %"), new Choice("meg40", "MEG 40 %"), new Choice("mpg30", "MPG 30 % (propylène glycol)"), new Choice("mpg35", "MPG 35 %"), new Choice("mpg40", "MPG 40 %")], "meg30"), Field.number("t", "Température du fluide", unit: "°C", 0, min: - 10, max: 60, step: 1), Field.number("tmin", "Température minimale à protéger", unit: "°C", - 12, min: - 40, max: 10, step: 1, help: "Température extérieure de base ou point le plus froid du circuit"), ];
        public override CalcResult compute(Inputs i) {
            if (!((data.getV(i.str("fluide"))) is {} d)) {
                return CalcResult.failure("Fluide inconnu.");
            }
            var t = i.num("t");
            if (!(((donInterp(Tt, d.rho, t)) is {} rho) && ((donInterp(Tt, d.cp, t)) is {} cp) && ((donInterp(Tt, d.mu.map(a0 => log(a0)), t)) is {} muLog))) {
                return CalcResult.failure("Température hors plage tabulée (−10 à 60 °C).");
            }
            var mu = exp(muLog);
            if (!(t > d.tf)) {
                return CalcResult.failure($"La température saisie est inférieure au point de congélation du fluide ({(Fmt.n(d.tf, 0))} °C).");
            }
            var nu = mu / rho;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Point de congélation", value: Fmt.n(d.tf, 0), unit: "°C", highlight: true), new KeyResult(label: "Masse volumique ρ", value: Fmt.n(rho, 0), unit: "kg/m³"), new KeyResult(label: "Chaleur massique cp", value: Fmt.n(cp, 2), unit: "kJ/(kg·K)"), new KeyResult(label: "Viscosité dynamique μ", value: Fmt.n(mu, 2), unit: "mPa·s"), new KeyResult(label: "Viscosité cinématique ν", value: Fmt.n(nu * 1000, 2), unit: "mm²/s"), new KeyResult(label: "Capacité volumique ρ·cp", value: Fmt.n(rho * cp / 3600, 3), unit: "kWh/(m³·K)"), new KeyResult(label: "Débit pour 1 kW à ΔT = 5 K", value: Fmt.n(3600 / (rho * cp * 5) * 1000, 0), unit: "L/h"), ];
            r.checks = [checkLE("Protection antigel (point de congélation ≤ T mini − 3 K de marge)", d.tf, i.num("tmin") - 3, unit: "°C", decimals: 0)];
            r.steps = [new Step(label: "Interpolation linéaire (ρ, cp) et logarithmique (μ)", formula: "y = y1 + (T − T1)/(T2 − T1) × (y2 − y1) ; ln μ interpolé", substituted: $"T = {(Fmt.n(t, 1))} °C", result: $"ρ = {(Fmt.n(rho, 0))} kg/m³ ; cp = {(Fmt.n(cp, 2))} ; μ = {(Fmt.n(mu, 2))} mPa·s"), new Step(label: "Viscosité cinématique", formula: "ν = μ / ρ", substituted: $"ν = {(Fmt.n(mu, 2))}×10⁻³ / {(Fmt.n(rho, 0))}", result: $"ν = {(Fmt.n(nu * 1000, 2))} mm²/s"), ];
            r.tables = [new ResultTable(title: $"Table embarquée — {(i.choiceLabel("fluide"))}", headers: ["T (°C)", "ρ (kg/m³)", "cp (kJ/(kg·K))", "μ (mPa·s)"], rows: Tt.indices().map(a0 => new[] { Fmt.n(Tt [a0], 0), Fmt.n(d.rho [a0], 0), Fmt.n(d.cp [a0], 2), Fmt.n(d.mu [a0], 2) }.ToList()))];
            r.notes = ["Par rapport à l'eau, un MEG 30 % réduit la capacité thermique d'environ 10 % et augmente les pertes de charge (viscosité 2 à 4 fois plus élevée à froid).", "Le MPG (propylène glycol, non toxique) est requis pour les circuits en contact possible avec l'eau sanitaire ou alimentaire."];
            return r;
        }
    }
    public sealed class DonRosee : Calculator {
        public override string id => "don.point-rosee";
        public override string title => "Point de rosée";
        public override Category category => Cat.donnees;
        public override string summary => "Température de rosée de l'air à partir de la température et de l'humidité relative, et risque de condensation sur une surface.";
        public override List<string> references => ["Formule de Magnus, coefficients d'Alduchov et Eskridge (1996) : a = 17,625 ; b = 243,04 °C", "NF EN ISO 13788:2013 (température superficielle et condensation)"];
        public override List<string> limits => ["Précision ±0,35 °C entre −40 et +50 °C", "Au-dessous de 0 °C, la valeur calculée sur l'eau est le point de rosée (le point de givre est légèrement plus élevé)"];
        public override List<Field> fields => [Field.number("t", "Température de l'air", unit: "°C", 20, min: - 40, max: 60, step: 0.5), Field.number("hr", "Humidité relative", unit: "%", 60, min: 0.1, max: 100, step: 1), Field.number("ts", "Température de la surface à vérifier", unit: "°C", 16, min: - 40, max: 60, step: 0.5, help: "Par exemple surface intérieure d'un vitrage ou d'une canalisation d'eau froide"), ];
        public override CalcResult compute(Inputs i) {
            var t = i.num("t");
            var hr = i.num("hr") / 100;
            var ts = i.num("ts");
            if (!((hr > 0) && (hr <= 1))) {
                return CalcResult.failure("L'humidité relative doit être comprise entre 0 et 100 %.");
            }
            if (!(t > - 243)) {
                return CalcResult.failure("Température invalide.");
            }
            var a = 17.625;
            var b = 243.04;
            var g = log(hr) + a * t / (b + t);
            var td = b * g / (a - g);
            var hrSurf = 100 * donPsatMagnus(td) / donPsatMagnus(ts);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Point de rosée Td", value: Fmt.n(td, 1), unit: "°C", highlight: true), new KeyResult(label: "Écart T − Td", value: Fmt.n(t - td, 1), unit: "K"), new KeyResult(label: "HR au contact de la surface", value: Fmt.pct(min(100, hrSurf), 0), unit: ""), ];
            r.checks = [new Check(label: "Surface au-dessus du point de rosée (pas de condensation superficielle)", computed: Fmt.u(ts, "°C", 1), limit: "> " + Fmt.u(td, "°C", 1), status: ts > td ? (ts - td < 1 ? Status.warning : Status.ok) : Status.fail), checkLE("HR de surface (seuil de moisissure 80 %, ISO 13788 § 5)", min(100, hrSurf), 80, unit: "%", decimals: 0), ];
            r.steps = [new Step(label: "Paramètre intermédiaire", formula: "γ = ln(HR) + a t / (b + t)", substituted: $"γ = ln({(Fmt.n(hr, 3))}) + 17,625 × {(Fmt.n(t, 1))} / (243,04 + {(Fmt.n(t, 1))})", result: $"γ = {(Fmt.n(g, 4))}"), new Step(label: "Point de rosée", formula: "Td = b γ / (a − γ)", substituted: $"Td = 243,04 × {(Fmt.n(g, 4))} / (17,625 − {(Fmt.n(g, 4))})", result: $"Td = {(Fmt.n(td, 2))} °C"), ];
            List<List<string>> rows = [];
            foreach (var h in strideThrough(30.0, 90.0, 10.0)) {
                var gg = log(h / 100) + a * t / (b + t);
                rows.append([Fmt.pct(h, 0), Fmt.u(b * gg / (a - gg), "°C", 1)]);
            }
            r.tables = [new ResultTable(title: $"Point de rosée à {(Fmt.n(t, 1))} °C selon l'humidité", headers: ["HR", "Td"], rows: rows)];
            r.notes = ["Exemple de contrôle : 20 °C et 60 % → Td ≈ 12,0 °C."];
            var wA = Psy.w(t: t, hr: hr * 100) * 1000;
            var surf = ts >= td ? new PsychroPoint("Surface", t: ts, w: wA) : new PsychroPoint("Surface (condensation)", t: ts, w: Psy.wSat(ts) * 1000);
            r.charts = [new PsychroChart(title: "Diagramme de l'air humide — rosée et surface", points: [new PsychroPoint("A", t: t, w: wA), new PsychroPoint("Rosée", t: td, w: wA), surf], segments: [new PsychroSegment(0, 1, dashed: true), new PsychroSegment(0, 2, label: "refroidissement au contact")])];
            return r;
        }
    }
    public sealed class DonConvPression : Calculator {
        public override string id => "don.conv-pression";
        public override string title => "Convertisseur de pression";
        public override Category category => Cat.donnees;
        public override string summary => "Conversion d'une pression entre Pa, kPa, MPa, bar, mbar, mCE, mmCE, psi, atm et mmHg.";
        public override List<string> references => ["Système international d'unités (BIPM, brochure SI 9e éd.)", "NIST Special Publication 811 (facteurs de conversion) : 1 psi = 6 894,757 Pa ; 1 atm = 101 325 Pa ; 1 mmHg = 133,322 Pa", "mCE : colonne d'eau à 4 °C sous g = 9,806 65 m/s² (1 mCE = 9 806,65 Pa)"];
        public static readonly List<(string id, string label, double pa)> unites = [("pa", "Pa", 1), ("kpa", "kPa", 1000), ("mpa", "MPa", 1e6), ("bar", "bar", 1e5), ("mbar", "mbar (hPa)", 100), ("mce", "mCE", 9806.65), ("mmce", "mmCE", 9.80665), ("psi", "psi", 6894.757), ("atm", "atm", 101325), ("mmhg", "mmHg (Torr)", 133.322), ];
        public override List<Field> fields => [Field.number("v", "Valeur", unit: "", 1.5), Field.choice("u", "Unité de départ", unites.map(a0 => new Choice(a0.id, a0.label)), "bar"), ];
        public override CalcResult compute(Inputs i) {
            if (!((unites.firstV(a0 => a0.id == i.str("u"))) is {} u)) {
                return CalcResult.failure("Unité inconnue.");
            }
            var v = i.num("v");
            var pa = v * u.pa;
            var r = new CalcResult();
            r.keyResults = unites.map(a0 => new KeyResult(label: a0.label, value: Fmt.n(pa / a0.pa, 4), unit: "", highlight: a0.id == "kpa"));
            r.steps = [new Step(label: "Passage par le pascal", formula: "p (Pa) = v × facteur(unité)", substituted: $"p = {(Fmt.n(v))} × {(Fmt.n(u.pa, 4))}", result: $"p = {(Fmt.n(pa, 2))} Pa")];
            r.tables = [new ResultTable(title: "Facteurs de conversion", headers: ["Unité", "Valeur en Pa"], rows: unites.map(a0 => new[] { a0.label, Fmt.n(a0.pa, 3) }.ToList()))];
            r.notes = ["Exemple : 1,5 bar = 150 kPa = 15,3 mCE = 21,76 psi."];
            return r;
        }
    }
    public sealed class DonConvUnites : Calculator {
        public override string id => "don.conv-unites";
        public override string title => "Convertisseur d'unités techniques";
        public override Category category => Cat.donnees;
        public override string summary => "Conversion de puissances (W, kW, kcal/h, BTU/h, ch, TR), d'énergies (J, kWh, kcal, BTU, thermie, tep) et de débits (m³/h, L/s, L/min, m³/s, gpm).";
        public override List<string> references => ["NIST Special Publication 811 (facteurs de conversion)", "Calorie internationale (IT) : 1 kcal = 4 186,8 J ; BTU (IT) = 1 055,056 J ; TR = 12 000 BTU/h = 3,516 85 kW", "Cheval-vapeur métrique : 1 ch = 735,499 W ; tep = 41,868 GJ (convention AIE)"];
        public static readonly Dictionary<string, List<(string id, string label, double si)>> familles = new() { ["puissance"] = [("w", "W", 1), ("kw", "kW", 1000), ("mw", "MW", 1e6), ("kcalh", "kcal/h", 1.163), ("thh", "th/h (Mcal/h)", 1163), ("btuh", "BTU/h", 0.293071), ("ch", "ch (cheval-vapeur)", 735.499), ("hp", "hp (horsepower)", 745.7), ("tr", "TR (tonne de réfrigération)", 3516.85)], ["energie"] = [("j", "J", 1), ("kj", "kJ", 1000), ("mj", "MJ", 1e6), ("wh", "Wh", 3600), ("kwh", "kWh", 3.6e6), ("mwh", "MWh", 3.6e9), ("kcal", "kcal", 4186.8), ("th", "thermie", 4.1868e6), ("btu", "BTU", 1055.056), ("tep", "tep", 4.1868e10)], ["debit"] = [("m3h", "m³/h", 1.0 / 3600), ("m3s", "m³/s", 1), ("ls", "L/s", 1e-3), ("lmin", "L/min", 1e-3 / 60), ("lh", "L/h", 1e-3 / 3600), ("gpm", "gpm (US)", 6.30902e-5), ("cfm", "cfm (ft³/min)", 4.71947e-4)] };
        public override List<Field> fields => [Field.choice("fam", "Grandeur", [new Choice("puissance", "Puissance"), new Choice("energie", "Énergie"), new Choice("debit", "Débit volumique")], "puissance"), Field.number("v", "Valeur", unit: "", 10), Field.choice("up", "Unité (puissance)", (familles.get("puissance") ?? []).map(a0 => new Choice(a0.id, a0.label)), "kw"), Field.choice("ue", "Unité (énergie)", (familles.get("energie") ?? []).map(a0 => new Choice(a0.id, a0.label)), "kwh"), Field.choice("ud", "Unité (débit)", (familles.get("debit") ?? []).map(a0 => new Choice(a0.id, a0.label)), "m3h"), ];
        public override CalcResult compute(Inputs i) {
            var fam = i.str("fam");
            if (!((familles.get(fam)) is {} liste)) {
                return CalcResult.failure("Grandeur inconnue.");
            }
            var cle = fam == "puissance" ? "up" : (fam == "energie" ? "ue" : "ud");
            if (!((liste.firstV(a0 => a0.id == i.str(cle))) is {} u)) {
                return CalcResult.failure("Unité inconnue pour cette grandeur.");
            }
            var v = i.num("v");
            var si = v * u.si;
            var uniteSI = fam == "puissance" ? "W" : (fam == "energie" ? "J" : "m³/s");
            var r = new CalcResult();
            r.keyResults = liste.map(a0 => new KeyResult(label: a0.label, value: Fmt.n(si / a0.si, 4), unit: "", highlight: a0.id == u.id));
            r.steps = [new Step(label: $"Passage par l'unité SI ({(uniteSI)})", formula: $"x ({(uniteSI)}) = v × facteur", substituted: $"x = {(Fmt.n(v))} × {(Fmt.n(u.si, 6))}", result: $"x = {(Fmt.n(si, 4))} {(uniteSI)}")];
            r.tables = [new ResultTable(title: $"Facteurs vers l'unité SI ({(uniteSI)})", headers: ["Unité", $"Valeur en {(uniteSI)}"], rows: liste.map(a0 => new[] { a0.label, Fmt.n(a0.si, 6) }.ToList()))];
            r.notes = ["Exemple : 10 kW = 8 598 kcal/h = 34 121 BTU/h = 2,84 TR."];
            return r;
        }
    }
    public sealed class DonCoutConstruction : Calculator {
        public override string id => "don.cout-construction";
        public override string title => "Estimation du coût de construction au m²";
        public override Category category => Cat.donnees;
        public override string summary => "Ordre de grandeur du coût de construction d'un bâtiment : surface × prix de base selon le type et la gamme × coefficient régional.";
        public override List<string> references => ["Ratios indicatifs de coût de construction en France métropolitaine (base 2024–2025, travaux HT hors terrain, VRD et honoraires), d'après les observatoires de prix publiés (FFB, indices BT01, retours de maîtrise d'œuvre)", "Indice BT01 (INSEE) pour l'actualisation des prix du bâtiment"];
        public override List<string> limits => ["Estimation de faisabilité uniquement (précision ± 25 %) : ne remplace ni un chiffrage d'économiste ni des devis", "Hors terrain, viabilisation, VRD, fondations spéciales, honoraires, taxes (TA, RAP) et assurance dommages-ouvrage", "Coefficients régionaux moyens ; les écarts locaux peuvent être plus importants"];
        public static readonly Dictionary<string, (string label, double eco, double std, double haut)> prix = new() { ["maison"] = ("Maison individuelle", 1500, 1900, 2700), ["collectif"] = ("Logement collectif", 1700, 2100, 2800), ["extension"] = ("Extension / surélévation", 1800, 2300, 3200), ["bureaux"] = ("Bureaux", 1600, 2000, 2700), ["commerce"] = ("Commerce", 1200, 1600, 2200), ["entrepot"] = ("Bâtiment industriel / entrepôt", 600, 850, 1200), ["renovation"] = ("Rénovation lourde", 900, 1300, 2000) };
        public static readonly List<(string id, string label, double k)> regions = [("idf", "Île-de-France", 1.20), ("paca", "Provence-Alpes-Côte d'Azur", 1.10), ("aura", "Auvergne-Rhône-Alpes", 1.05), ("occ", "Occitanie", 1.00), ("naq", "Nouvelle-Aquitaine", 0.98), ("bre", "Bretagne / Pays de la Loire", 0.97), ("ge", "Grand Est / Hauts-de-France", 0.95), ("centre", "Centre-Val de Loire / Bourgogne-Franche-Comté / Normandie", 0.93), ("corse", "Corse", 1.15), ("dom", "Outre-mer", 1.30), ("moy", "Moyenne nationale", 1.00), ];
        public override List<Field> fields => [Field.choice("type", "Type d'ouvrage", new[] { "maison", "collectif", "extension", "bureaux", "commerce", "entrepot", "renovation" }.ToList().compactMap(k => prix.getV(k).map(a0 => new Choice(k, a0.label))), "maison", group: "Projet"), Field.choice("gamme", "Gamme", [new Choice("eco", "Économique"), new Choice("std", "Standard"), new Choice("haut", "Haut de gamme")], "std", group: "Projet"), Field.number("s", "Surface de plancher", unit: "m²", 120, min: 1, step: 1, group: "Projet"), Field.choice("region", "Région", regions.map(a0 => new Choice(a0.id, a0.label)), "moy", group: "Localisation"), Field.number("tva", "TVA", unit: "%", 20, min: 0, max: 25, step: 0.5, group: "Localisation"), Field.number("aleas", "Provision pour aléas", unit: "%", 5, min: 0, max: 30, step: 1, group: "Localisation"), ];
        public override CalcResult compute(Inputs i) {
            if (!(((prix.getV(i.str("type"))) is {} p) && ((regions.firstV(a0 => a0.id == i.str("region"))) is {} reg))) {
                return CalcResult.failure("Type ou région inconnus.");
            }
            var S = i.num("s");
            if (!(S > 0)) {
                return CalcResult.failure("La surface doit être positive.");
            }
            double @base = default;
            switch (i.str("gamme")) {
              case "eco":
                @base = p.eco; break;
              case "haut" : @base = p.haut; break;
                default : @base = p.std;
                break;
            }
            var aleas = max(0, i.num("aleas")) / 100;
            var tva = max(0, i.num("tva")) / 100;
            var ht = S * @base * reg.k * (1 + aleas);
            var ttc = ht * (1 + tva);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Coût estimé TTC", value: Fmt.n((ttc / 1000).rounded(), 0), unit: "k€", highlight: true), new KeyResult(label: "Coût estimé HT", value: Fmt.n((ht / 1000).rounded(), 0), unit: "k€"), new KeyResult(label: "Prix au m² HT (région, aléas inclus)", value: Fmt.n(@base * reg.k * (1 + aleas), 0), unit: "€/m²"), new KeyResult(label: "Fourchette HT (± 25 %)", value: $"{(Fmt.n((ht * 0.75 / 1000).rounded(), 0))} – {(Fmt.n((ht * 1.25 / 1000).rounded(), 0))}", unit: "k€"), ];
            r.steps = [new Step(label: "Estimation", formula: "C HT = S × prix de base × k région × (1 + aléas)", substituted: $"C = {(Fmt.n(S, 0))} × {(Fmt.n(@base, 0))} × {(Fmt.n(reg.k, 2))} × {(Fmt.n(1 + aleas, 2))}", result: $"C HT = {(Fmt.n(ht, 0))} € ; TTC = {(Fmt.n(ttc, 0))} €")];
            r.tables = [new ResultTable(title: "Prix de base HT (€/m², moyenne nationale)", headers: ["Type", "Économique", "Standard", "Haut de gamme"], rows: new[] { "maison", "collectif", "extension", "bureaux", "commerce", "entrepot", "renovation" }.ToList().compactMap(k => prix.getV(k).map(a0 => new[] { a0.label, Fmt.n(a0.eco, 0), Fmt.n(a0.std, 0), Fmt.n(a0.haut, 0) }.ToList())), highlightRow: new[] { "maison", "collectif", "extension", "bureaux", "commerce", "entrepot", "renovation" }.ToList().firstIndex(i.str("type")))];
            r.notes = ["Valeurs indicatives : à actualiser avec l'indice BT01 et à confronter aux prix locaux.", "TVA à 20 % en construction neuve ; 10 % ou 5,5 % possibles en rénovation de logements de plus de 2 ans."];
            return r;
        }
    }
}
