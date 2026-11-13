import Foundation

enum DonneesModules {
    static let all: [any Calculator] = [DonEau(), DonAirHumide(), DonGlycol(), DonRosee(), DonConvPression(), DonConvUnites(), DonCoutConstruction()]
}

/// Interpolation linéaire dans une table (x croissants). Renvoie nil hors plage.
private func donInterp(_ xs: [Double], _ ys: [Double], _ x: Double) -> Double? {
    guard xs.count == ys.count, let first = xs.first, let last = xs.last, x >= first - 1e-9, x <= last + 1e-9 else { return nil }
    for k in 1..<xs.count where x <= xs[k] + 1e-12 {
        let t = (x - xs[k - 1]) / (xs[k] - xs[k - 1])
        return ys[k - 1] + t * (ys[k] - ys[k - 1])
    }
    return ys.last
}

/// Pression de vapeur saturante (Pa) — formule de Magnus (Alduchov & Eskridge 1996, coefficients sur l'eau et la glace).
private func donPsatMagnus(_ t: Double) -> Double {
    t >= 0 ? 610.94 * exp(17.625 * t / (t + 243.04)) : 611.21 * exp(22.587 * t / (t + 273.86))
}

// MARK: - Propriétés de l'eau

struct DonEau: Calculator {
    let id = "don.eau"
    let title = "Propriétés de l'eau liquide (0 à 100 °C)"
    let category = Cat.donnees
    let summary = "Masse volumique, chaleur massique, conductivité, viscosités, nombre de Prandtl et pression de vapeur saturante de l'eau à une température donnée."
    let references = ["IAPWS-IF97 / IAPWS-95 (propriétés thermodynamiques de l'eau) — valeurs à pression de saturation, ou 1 atm en dessous de 100 °C",
                      "IAPWS 2008 (viscosité) et IAPWS 2011 (conductivité thermique)",
                      "VDI-Wärmeatlas, 11e éd., partie D2.1 (tables eau)"]
    let limits = ["Table embarquée tous les 10 °C, interpolation linéaire (écart < 0,5 % sur ρ, cp, λ ; < 2 % sur μ)",
                  "Eau pure sous 1 atm (100 °C : pression de saturation 1,014 bar)"]

    // Table : T (°C), ρ (kg/m³), cp (kJ/(kg·K)), λ (W/(m·K)), μ (mPa·s), psat (kPa)
    private static let T: [Double]    = [0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100]
    private static let rho: [Double]  = [999.84, 999.70, 998.21, 995.65, 992.22, 988.03, 983.20, 977.76, 971.79, 965.31, 958.35]
    private static let cp: [Double]   = [4.2176, 4.1921, 4.1818, 4.1784, 4.1785, 4.1806, 4.1843, 4.1895, 4.1963, 4.2050, 4.2159]
    private static let lam: [Double]  = [0.5610, 0.5800, 0.5984, 0.6154, 0.6305, 0.6435, 0.6543, 0.6631, 0.6700, 0.6753, 0.6791]
    private static let mu: [Double]   = [1.7914, 1.3060, 1.0016, 0.7972, 0.6527, 0.5465, 0.4660, 0.4035, 0.3540, 0.3142, 0.2816]
    private static let psat: [Double] = [0.6112, 1.2282, 2.3393, 4.2470, 7.3849, 12.352, 19.946, 31.201, 47.414, 70.182, 101.42]

    var fields: [Field] {[
        .number("t", "Température", unit: "°C", 20, min: 0, max: 100, step: 1),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let t = i.num("t")
        guard let r0 = donInterp(Self.T, Self.rho, t), let c0 = donInterp(Self.T, Self.cp, t),
              let l0 = donInterp(Self.T, Self.lam, t), let m0 = donInterp(Self.T, Self.mu, t),
              let p0 = donInterp(Self.T, Self.psat, t) else { return .failure("Température hors de la plage 0–100 °C.") }
        let nu = m0 * 1e-3 / r0          // m²/s
        let pr = c0 * 1000 * m0 * 1e-3 / l0
        let a = l0 / (r0 * c0 * 1000)    // diffusivité m²/s
        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Masse volumique ρ", value: Fmt.n(r0, 2), unit: "kg/m³", highlight: true),
            KeyResult(label: "Chaleur massique cp", value: Fmt.n(c0, 4), unit: "kJ/(kg·K)"),
            KeyResult(label: "Conductivité thermique λ", value: Fmt.n(l0, 4), unit: "W/(m·K)"),
            KeyResult(label: "Viscosité dynamique μ", value: Fmt.n(m0, 4), unit: "mPa·s"),
            KeyResult(label: "Viscosité cinématique ν", value: Fmt.n(nu * 1e6, 4), unit: "mm²/s"),
            KeyResult(label: "Nombre de Prandtl Pr", value: Fmt.n(pr, 2), unit: ""),
            KeyResult(label: "Diffusivité thermique a", value: Fmt.n(a * 1e7, 3), unit: "×10⁻⁷ m²/s"),
            KeyResult(label: "Pression de vapeur saturante", value: Fmt.n(p0, 3), unit: "kPa"),
            KeyResult(label: "Capacité volumique ρ·cp", value: Fmt.n(r0 * c0 / 3600, 4), unit: "kWh/(m³·K)"),
        ]
        r.steps = [
            Step(label: "Interpolation linéaire entre deux lignes de la table", formula: "y = y1 + (T − T1)/(T2 − T1) × (y2 − y1)",
                 substituted: "T = \(Fmt.n(t, 1)) °C", result: "ρ = \(Fmt.n(r0, 2)) kg/m³ ; cp = \(Fmt.n(c0, 4)) kJ/(kg·K)"),
            Step(label: "Viscosité cinématique", formula: "ν = μ / ρ", substituted: "ν = \(Fmt.n(m0, 4))×10⁻³ / \(Fmt.n(r0, 2))", result: "ν = \(Fmt.n(nu * 1e6, 4)) mm²/s"),
            Step(label: "Nombre de Prandtl", formula: "Pr = cp × μ / λ", substituted: "Pr = \(Fmt.n(c0 * 1000, 0)) × \(Fmt.n(m0 * 1e-3, 6)) / \(Fmt.n(l0, 4))", result: "Pr = \(Fmt.n(pr, 2))"),
        ]
        r.tables = [ResultTable(title: "Table embarquée (eau sous 1 atm)", headers: ["T (°C)", "ρ (kg/m³)", "cp (kJ/(kg·K))", "λ (W/(m·K))", "μ (mPa·s)", "psat (kPa)"],
                                rows: Self.T.indices.map { k in [Fmt.n(Self.T[k], 0), Fmt.n(Self.rho[k], 2), Fmt.n(Self.cp[k], 4), Fmt.n(Self.lam[k], 4), Fmt.n(Self.mu[k], 4), Fmt.n(Self.psat[k], 3)] },
                                highlightRow: Self.T.firstIndex { abs($0 - t) < 0.01 })]
        return r
    }
}

// MARK: - Air humide

struct DonAirHumide: Calculator {
    let id = "don.air-humide"
    let title = "Propriétés de l'air humide"
    let category = Cat.donnees
    let summary = "Humidité absolue, enthalpie, masse volumique, point de rosée et température humide de l'air à partir de T, HR et de la pression."
    let references = ["ASHRAE Handbook — Fundamentals 2021, chapitre 1 « Psychrometrics » (relations des gaz parfaits)",
                      "NF EN ISO 13788 annexe E (pression de vapeur saturante)",
                      "Pression atmosphérique selon l'altitude : atmosphère normalisée ISO 2533"]
    let limits = ["Air humide assimilé à un mélange de gaz parfaits ; −40 à +60 °C",
                  "Température humide obtenue par itération sur l'équation psychrométrique (thermomètre ventilé)"]

    var fields: [Field] {[
        .number("t", "Température sèche", unit: "°C", 20, min: -40, max: 60, step: 0.5),
        .number("hr", "Humidité relative", unit: "%", 50, min: 0.1, max: 100, step: 1),
        .choice("pmode", "Pression", [Choice("alt", "Calculée selon l'altitude"), Choice("p", "Saisie")], "alt"),
        .number("alt", "Altitude", unit: "m", 0, min: -400, max: 5000, step: 10),
        .number("p", "Pression atmosphérique", unit: "hPa", 1013.25, min: 500, max: 1100, step: 1),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let t = i.num("t"), hr = i.num("hr") / 100
        guard t >= -40, t <= 60 else { return .failure("Température hors plage (−40 à 60 °C).") }
        guard hr > 0, hr <= 1 else { return .failure("L'humidité relative doit être comprise entre 0 et 100 %.") }
        let P = i.str("pmode") == "p" ? i.num("p") * 100 : 101325 * pow(1 - 2.25577e-5 * i.num("alt"), 5.2559)
        guard P > 10000 else { return .failure("Pression atmosphérique invalide.") }
        let ps = donPsatMagnus(t)
        let pv = hr * ps
        guard pv < P else { return .failure("Pression de vapeur supérieure à la pression totale.") }
        let x = 0.621945 * pv / (P - pv)                          // kg/kg air sec
        let h = 1.006 * t + x * (2501 + 1.86 * t)                 // kJ/kg air sec
        let rhoAs = (P - pv) / (287.055 * (t + 273.15))
        let rho = rhoAs * (1 + x)                                  // kg d'air humide / m³
        let v = 1 / rhoAs                                          // m³/kg air sec
        // Point de rosée (inversion de Magnus)
        let lnr = log(pv / 610.94)
        let td = 243.04 * lnr / (17.625 - lnr)
        // Température humide : résolution de x = ((2501 − 2,326 th) xs* − 1,006 (t − th)) / (2501 + 1,86 t − 4,186 th)
        var lo = -40.0, hi = t
        for _ in 0..<60 {
            let th = (lo + hi) / 2
            let pss = donPsatMagnus(th)
            let xs = 0.621945 * pss / (P - pss)
            let xc = ((2501 - 2.326 * th) * xs - 1.006 * (t - th)) / (2501 + 1.86 * t - 4.186 * th)
            if xc > x { hi = th } else { lo = th }
        }
        let tw = (lo + hi) / 2

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Humidité absolue x", value: Fmt.n(x * 1000, 2), unit: "g/kg as", highlight: true),
            KeyResult(label: "Enthalpie h", value: Fmt.n(h, 2), unit: "kJ/kg as"),
            KeyResult(label: "Point de rosée", value: Fmt.n(td, 1), unit: "°C"),
            KeyResult(label: "Température humide", value: Fmt.n(tw, 1), unit: "°C"),
            KeyResult(label: "Masse volumique de l'air humide", value: Fmt.n(rho, 4), unit: "kg/m³"),
            KeyResult(label: "Volume massique", value: Fmt.n(v, 4), unit: "m³/kg as"),
            KeyResult(label: "Pression de vapeur pv / psat", value: "\(Fmt.n(pv, 0)) / \(Fmt.n(ps, 0))", unit: "Pa"),
            KeyResult(label: "Pression totale", value: Fmt.n(P / 100, 1), unit: "hPa"),
        ]
        r.steps = [
            Step(label: "Pression de vapeur saturante (Magnus)", formula: "psat = 610,94 × exp(17,625 t / (t + 243,04))",
                 substituted: "psat = 610,94 × exp(17,625 × \(Fmt.n(t, 1)) / (\(Fmt.n(t, 1)) + 243,04))", result: "psat = \(Fmt.n(ps, 1)) Pa"),
            Step(label: "Humidité absolue", formula: "x = 0,622 × pv / (P − pv), pv = HR × psat",
                 substituted: "x = 0,622 × \(Fmt.n(pv, 1)) / (\(Fmt.n(P, 0)) − \(Fmt.n(pv, 1)))", result: "x = \(Fmt.n(x * 1000, 3)) g/kg"),
            Step(label: "Enthalpie", formula: "h = 1,006 t + x (2501 + 1,86 t)",
                 substituted: "h = 1,006 × \(Fmt.n(t, 1)) + \(Fmt.n(x, 5)) × (2501 + 1,86 × \(Fmt.n(t, 1)))", result: "h = \(Fmt.n(h, 2)) kJ/kg as"),
            Step(label: "Masse volumique", formula: "ρ = (P − pv) / (Ra T) × (1 + x), Ra = 287,055 J/(kg·K)",
                 substituted: "ρ = (\(Fmt.n(P, 0)) − \(Fmt.n(pv, 0))) / (287,055 × \(Fmt.n(t + 273.15, 2))) × \(Fmt.n(1 + x, 4))", result: "ρ = \(Fmt.n(rho, 4)) kg/m³"),
        ]
        r.notes = ["Exemple de contrôle (ASHRAE) : 20 °C, 50 %, 101 325 Pa → x ≈ 7,3 g/kg, h ≈ 38,6 kJ/kg, rosée ≈ 9,3 °C, humide ≈ 13,8 °C."]
        r.charts = [PsychroChart(title: "Diagramme de l'air humide", points: [PsychroPoint("A", t: t, w: x * 1000)] + (td > -30 ? [PsychroPoint("Rosée", t: td, w: x * 1000)] : []),
                                 segments: td > -30 ? [PsychroSegment(from: 0, to: 1, dashed: true)] : [], pressure: P, comfort: true)]
        return r
    }
}

// MARK: - Fluides glycolés

struct DonGlycol: Calculator {
    let id = "don.glycol"
    let title = "Propriétés des eaux glycolées (MEG / MPG)"
    let category = Cat.donnees
    let summary = "Point de congélation, masse volumique, chaleur massique et viscosité de solutions de monoéthylène et monopropylène glycol à 30, 35 et 40 %."
    let references = ["ASHRAE Handbook — Fundamentals 2021, chapitre 31 « Physical properties of secondary coolants », tableaux 4 à 7 (éthylène et propylène glycol)",
                      "Dow Chemical, « Engineering and Operating Guide for DOWTHERM SR-1 and DOWFROST » (tables de propriétés)",
                      "Concentrations exprimées en % massique"]
    let limits = ["Valeurs tabulées représentatives à −10, 0, 20, 40 et 60 °C ; interpolation linéaire (écart typique < 3 %, < 10 % sur la viscosité à froid)",
                  "Fluides neufs non inhibés : les fluides du commerce (inhibiteurs) peuvent différer de quelques pour cent",
                  "En dessous de −10 °C (ou du point de congélation), utiliser les données du fabricant"]

    private static let Tt: [Double] = [-10, 0, 20, 40, 60]
    // (point de congélation °C, ρ kg/m³, cp kJ/(kg·K), μ mPa·s) aux températures Tt.
    // Valeurs extraites/arrondies d'ASHRAE Fundamentals ch. 31 (tableaux EG et PG).
    private static let data: [String: (tf: Double, rho: [Double], cp: [Double], mu: [Double])] = [
        "meg30": (-15.0, [1048, 1046, 1040, 1031, 1020], [3.65, 3.67, 3.72, 3.77, 3.82], [6.2, 4.0, 2.1, 1.3, 0.85]),
        "meg35": (-19.0, [1056, 1054, 1047, 1038, 1027], [3.54, 3.57, 3.63, 3.68, 3.74], [7.6, 4.8, 2.4, 1.45, 0.95]),
        "meg40": (-24.0, [1064, 1061, 1054, 1044, 1033], [3.43, 3.46, 3.53, 3.59, 3.65], [9.4, 5.7, 2.8, 1.65, 1.05]),
        "mpg30": (-12.0, [1033, 1031, 1024, 1015, 1004], [3.83, 3.85, 3.89, 3.93, 3.97], [9.5, 5.5, 2.5, 1.4, 0.88]),
        "mpg35": (-16.0, [1038, 1035, 1028, 1018, 1007], [3.76, 3.78, 3.83, 3.88, 3.92], [12.5, 7.0, 3.0, 1.6, 1.0]),
        "mpg40": (-21.0, [1042, 1040, 1032, 1021, 1010], [3.67, 3.70, 3.76, 3.82, 3.87], [17.0, 9.0, 3.7, 1.9, 1.15]),
    ]

    var fields: [Field] {[
        .choice("fluide", "Fluide", [
            Choice("meg30", "MEG 30 % (éthylène glycol)"), Choice("meg35", "MEG 35 %"), Choice("meg40", "MEG 40 %"),
            Choice("mpg30", "MPG 30 % (propylène glycol)"), Choice("mpg35", "MPG 35 %"), Choice("mpg40", "MPG 40 %")], "meg30"),
        .number("t", "Température du fluide", unit: "°C", 0, min: -10, max: 60, step: 1),
        .number("tmin", "Température minimale à protéger", unit: "°C", -12, min: -40, max: 10, step: 1,
                help: "Température extérieure de base ou point le plus froid du circuit"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        guard let d = Self.data[i.str("fluide")] else { return .failure("Fluide inconnu.") }
        let t = i.num("t")
        guard let rho = donInterp(Self.Tt, d.rho, t), let cp = donInterp(Self.Tt, d.cp, t),
              let muLog = donInterp(Self.Tt, d.mu.map { log($0) }, t) else { return .failure("Température hors plage tabulée (−10 à 60 °C).") }
        let mu = exp(muLog)
        guard t > d.tf else { return .failure("La température saisie est inférieure au point de congélation du fluide (\(Fmt.n(d.tf, 0)) °C).") }
        let nu = mu / rho // ν (mm²/s) = 1000 × μ (mPa·s) / ρ
        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Point de congélation", value: Fmt.n(d.tf, 0), unit: "°C", highlight: true),
            KeyResult(label: "Masse volumique ρ", value: Fmt.n(rho, 0), unit: "kg/m³"),
            KeyResult(label: "Chaleur massique cp", value: Fmt.n(cp, 2), unit: "kJ/(kg·K)"),
            KeyResult(label: "Viscosité dynamique μ", value: Fmt.n(mu, 2), unit: "mPa·s"),
            KeyResult(label: "Viscosité cinématique ν", value: Fmt.n(nu * 1000, 2), unit: "mm²/s"),
            KeyResult(label: "Capacité volumique ρ·cp", value: Fmt.n(rho * cp / 3600, 3), unit: "kWh/(m³·K)"),
            KeyResult(label: "Débit pour 1 kW à ΔT = 5 K", value: Fmt.n(3600 / (rho * cp * 5) * 1000, 0), unit: "L/h"),
        ]
        r.checks = [checkLE("Protection antigel (point de congélation ≤ T mini − 3 K de marge)", d.tf, i.num("tmin") - 3, unit: "°C", decimals: 0)]
        r.steps = [
            Step(label: "Interpolation linéaire (ρ, cp) et logarithmique (μ)", formula: "y = y1 + (T − T1)/(T2 − T1) × (y2 − y1) ; ln μ interpolé",
                 substituted: "T = \(Fmt.n(t, 1)) °C", result: "ρ = \(Fmt.n(rho, 0)) kg/m³ ; cp = \(Fmt.n(cp, 2)) ; μ = \(Fmt.n(mu, 2)) mPa·s"),
            Step(label: "Viscosité cinématique", formula: "ν = μ / ρ", substituted: "ν = \(Fmt.n(mu, 2))×10⁻³ / \(Fmt.n(rho, 0))", result: "ν = \(Fmt.n(nu * 1000, 2)) mm²/s"),
        ]
        r.tables = [ResultTable(title: "Table embarquée — \(i.choiceLabel("fluide"))", headers: ["T (°C)", "ρ (kg/m³)", "cp (kJ/(kg·K))", "μ (mPa·s)"],
                                rows: Self.Tt.indices.map { [Fmt.n(Self.Tt[$0], 0), Fmt.n(d.rho[$0], 0), Fmt.n(d.cp[$0], 2), Fmt.n(d.mu[$0], 2)] })]
        r.notes = ["Par rapport à l'eau, un MEG 30 % réduit la capacité thermique d'environ 10 % et augmente les pertes de charge (viscosité 2 à 4 fois plus élevée à froid).",
                   "Le MPG (propylène glycol, non toxique) est requis pour les circuits en contact possible avec l'eau sanitaire ou alimentaire."]
        return r
    }
}

// MARK: - Point de rosée

struct DonRosee: Calculator {
    let id = "don.point-rosee"
    let title = "Point de rosée (formule de Magnus)"
    let category = Cat.donnees
    let summary = "Température de rosée de l'air à partir de la température et de l'humidité relative, et risque de condensation sur une surface."
    let references = ["Formule de Magnus, coefficients d'Alduchov et Eskridge (1996) : a = 17,625 ; b = 243,04 °C",
                      "NF EN ISO 13788:2013 (température superficielle et condensation)"]
    let limits = ["Précision ±0,35 °C entre −40 et +50 °C", "Au-dessous de 0 °C, la valeur calculée sur l'eau est le point de rosée (le point de givre est légèrement plus élevé)"]

    var fields: [Field] {[
        .number("t", "Température de l'air", unit: "°C", 20, min: -40, max: 60, step: 0.5),
        .number("hr", "Humidité relative", unit: "%", 60, min: 0.1, max: 100, step: 1),
        .number("ts", "Température de la surface à vérifier", unit: "°C", 16, min: -40, max: 60, step: 0.5,
                help: "Par exemple surface intérieure d'un vitrage ou d'une canalisation d'eau froide"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let t = i.num("t"), hr = i.num("hr") / 100, ts = i.num("ts")
        guard hr > 0, hr <= 1 else { return .failure("L'humidité relative doit être comprise entre 0 et 100 %.") }
        guard t > -243 else { return .failure("Température invalide.") }
        let a = 17.625, b = 243.04
        let g = log(hr) + a * t / (b + t)
        let td = b * g / (a - g)
        let hrSurf = 100 * donPsatMagnus(td) / donPsatMagnus(ts)
        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Point de rosée Td", value: Fmt.n(td, 1), unit: "°C", highlight: true),
            KeyResult(label: "Écart T − Td", value: Fmt.n(t - td, 1), unit: "K"),
            KeyResult(label: "HR au contact de la surface", value: Fmt.pct(min(100, hrSurf), 0), unit: ""),
        ]
        r.checks = [
            Check(label: "Surface au-dessus du point de rosée (pas de condensation superficielle)",
                  computed: Fmt.u(ts, "°C", 1), limit: "> " + Fmt.u(td, "°C", 1), status: ts > td ? (ts - td < 1 ? .warning : .ok) : .fail),
            checkLE("HR de surface (seuil de moisissure 80 %, ISO 13788 § 5)", min(100, hrSurf), 80, unit: "%", decimals: 0),
        ]
        r.steps = [
            Step(label: "Paramètre intermédiaire", formula: "γ = ln(HR) + a t / (b + t)",
                 substituted: "γ = ln(\(Fmt.n(hr, 3))) + 17,625 × \(Fmt.n(t, 1)) / (243,04 + \(Fmt.n(t, 1)))", result: "γ = \(Fmt.n(g, 4))"),
            Step(label: "Point de rosée", formula: "Td = b γ / (a − γ)",
                 substituted: "Td = 243,04 × \(Fmt.n(g, 4)) / (17,625 − \(Fmt.n(g, 4)))", result: "Td = \(Fmt.n(td, 2)) °C"),
        ]
        var rows: [[String]] = []
        for h in stride(from: 30.0, through: 90.0, by: 10.0) {
            let gg = log(h / 100) + a * t / (b + t)
            rows.append([Fmt.pct(h, 0), Fmt.u(b * gg / (a - gg), "°C", 1)])
        }
        r.tables = [ResultTable(title: "Point de rosée à \(Fmt.n(t, 1)) °C selon l'humidité", headers: ["HR", "Td"], rows: rows)]
        r.notes = ["Exemple de contrôle : 20 °C et 60 % → Td ≈ 12,0 °C."]
        let wA = Psy.w(t: t, hr: hr * 100) * 1000
        let surf = ts >= td ? PsychroPoint("Surface", t: ts, w: wA) : PsychroPoint("Surface (condensation)", t: ts, w: Psy.wSat(ts) * 1000)
        r.charts = [PsychroChart(title: "Diagramme de l'air humide — rosée et surface", points: [
            PsychroPoint("A", t: t, w: wA), PsychroPoint("Rosée", t: td, w: wA), surf],
            segments: [PsychroSegment(from: 0, to: 1, dashed: true), PsychroSegment(from: 0, to: 2, label: "refroidissement au contact")])]
        return r
    }
}

// MARK: - Convertisseur de pression

struct DonConvPression: Calculator {
    let id = "don.conv-pression"
    let title = "Convertisseur de pression"
    let category = Cat.donnees
    let summary = "Conversion d'une pression entre Pa, kPa, MPa, bar, mbar, mCE, mmCE, psi, atm et mmHg."
    let references = ["Système international d'unités (BIPM, brochure SI 9e éd.)",
                      "NIST Special Publication 811 (facteurs de conversion) : 1 psi = 6 894,757 Pa ; 1 atm = 101 325 Pa ; 1 mmHg = 133,322 Pa",
                      "mCE : colonne d'eau à 4 °C sous g = 9,806 65 m/s² (1 mCE = 9 806,65 Pa)"]

    static let unites: [(id: String, label: String, pa: Double)] = [
        ("pa", "Pa", 1), ("kpa", "kPa", 1000), ("mpa", "MPa", 1e6), ("bar", "bar", 1e5), ("mbar", "mbar (hPa)", 100),
        ("mce", "mCE", 9806.65), ("mmce", "mmCE", 9.80665), ("psi", "psi", 6894.757), ("atm", "atm", 101325), ("mmhg", "mmHg (Torr)", 133.322),
    ]

    var fields: [Field] {[
        .number("v", "Valeur", unit: "", 1.5),
        .choice("u", "Unité de départ", Self.unites.map { Choice($0.id, $0.label) }, "bar"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        guard let u = Self.unites.first(where: { $0.id == i.str("u") }) else { return .failure("Unité inconnue.") }
        let v = i.num("v")
        let pa = v * u.pa
        var r = CalcResult()
        r.keyResults = Self.unites.map { KeyResult(label: $0.label, value: Fmt.n(pa / $0.pa, 4), unit: "", highlight: $0.id == "kpa") }
        r.steps = [Step(label: "Passage par le pascal", formula: "p (Pa) = v × facteur(unité)",
                        substituted: "p = \(Fmt.n(v)) × \(Fmt.n(u.pa, 4))", result: "p = \(Fmt.n(pa, 2)) Pa")]
        r.tables = [ResultTable(title: "Facteurs de conversion", headers: ["Unité", "Valeur en Pa"], rows: Self.unites.map { [$0.label, Fmt.n($0.pa, 3)] })]
        r.notes = ["Exemple : 1,5 bar = 150 kPa = 15,3 mCE = 21,76 psi."]
        return r
    }
}

// MARK: - Convertisseur d'unités techniques

struct DonConvUnites: Calculator {
    let id = "don.conv-unites"
    let title = "Convertisseur d'unités techniques"
    let category = Cat.donnees
    let summary = "Conversion de puissances (W, kW, kcal/h, BTU/h, ch, TR), d'énergies (J, kWh, kcal, BTU, thermie, tep) et de débits (m³/h, L/s, L/min, m³/s, gpm)."
    let references = ["NIST Special Publication 811 (facteurs de conversion)",
                      "Calorie internationale (IT) : 1 kcal = 4 186,8 J ; BTU (IT) = 1 055,056 J ; TR = 12 000 BTU/h = 3,516 85 kW",
                      "Cheval-vapeur métrique : 1 ch = 735,499 W ; tep = 41,868 GJ (convention AIE)"]

    private static let familles: [String: [(id: String, label: String, si: Double)]] = [
        "puissance": [("w", "W", 1), ("kw", "kW", 1000), ("mw", "MW", 1e6), ("kcalh", "kcal/h", 1.163), ("thh", "th/h (Mcal/h)", 1163),
                      ("btuh", "BTU/h", 0.293071), ("ch", "ch (cheval-vapeur)", 735.499), ("hp", "hp (horsepower)", 745.7), ("tr", "TR (tonne de réfrigération)", 3516.85)],
        "energie": [("j", "J", 1), ("kj", "kJ", 1000), ("mj", "MJ", 1e6), ("wh", "Wh", 3600), ("kwh", "kWh", 3.6e6), ("mwh", "MWh", 3.6e9),
                    ("kcal", "kcal", 4186.8), ("th", "thermie", 4.1868e6), ("btu", "BTU", 1055.056), ("tep", "tep", 4.1868e10)],
        "debit": [("m3h", "m³/h", 1 / 3600), ("m3s", "m³/s", 1), ("ls", "L/s", 1e-3), ("lmin", "L/min", 1e-3 / 60), ("lh", "L/h", 1e-3 / 3600),
                  ("gpm", "gpm (US)", 6.30902e-5), ("cfm", "cfm (ft³/min)", 4.71947e-4)],
    ]

    var fields: [Field] {[
        .choice("fam", "Grandeur", [Choice("puissance", "Puissance"), Choice("energie", "Énergie"), Choice("debit", "Débit volumique")], "puissance"),
        .number("v", "Valeur", unit: "", 10),
        .choice("up", "Unité (puissance)", (Self.familles["puissance"] ?? []).map { Choice($0.id, $0.label) }, "kw"),
        .choice("ue", "Unité (énergie)", (Self.familles["energie"] ?? []).map { Choice($0.id, $0.label) }, "kwh"),
        .choice("ud", "Unité (débit)", (Self.familles["debit"] ?? []).map { Choice($0.id, $0.label) }, "m3h"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let fam = i.str("fam")
        guard let liste = Self.familles[fam] else { return .failure("Grandeur inconnue.") }
        let cle = fam == "puissance" ? "up" : (fam == "energie" ? "ue" : "ud")
        guard let u = liste.first(where: { $0.id == i.str(cle) }) else { return .failure("Unité inconnue pour cette grandeur.") }
        let v = i.num("v")
        let si = v * u.si
        let uniteSI = fam == "puissance" ? "W" : (fam == "energie" ? "J" : "m³/s")
        var r = CalcResult()
        r.keyResults = liste.map { KeyResult(label: $0.label, value: Fmt.n(si / $0.si, 4), unit: "", highlight: $0.id == u.id) }
        r.steps = [Step(label: "Passage par l'unité SI (\(uniteSI))", formula: "x (\(uniteSI)) = v × facteur",
                        substituted: "x = \(Fmt.n(v)) × \(Fmt.n(u.si, 6))", result: "x = \(Fmt.n(si, 4)) \(uniteSI)")]
        r.tables = [ResultTable(title: "Facteurs vers l'unité SI (\(uniteSI))", headers: ["Unité", "Valeur en \(uniteSI)"], rows: liste.map { [$0.label, Fmt.n($0.si, 6)] })]
        r.notes = ["Exemple : 10 kW = 8 598 kcal/h = 34 121 BTU/h = 2,84 TR."]
        return r
    }
}

// MARK: - Coût de construction

struct DonCoutConstruction: Calculator {
    let id = "don.cout-construction"
    let title = "Estimation du coût de construction au m²"
    let category = Cat.donnees
    let summary = "Ordre de grandeur du coût de construction d'un bâtiment : surface × prix de base selon le type et la gamme × coefficient régional."
    let references = ["Ratios indicatifs de coût de construction en France métropolitaine (base 2024–2025, travaux HT hors terrain, VRD et honoraires), d'après les observatoires de prix publiés (FFB, indices BT01, retours de maîtrise d'œuvre)",
                      "Indice BT01 (INSEE) pour l'actualisation des prix du bâtiment"]
    let limits = ["Estimation de faisabilité uniquement (précision ± 25 %) : ne remplace ni un chiffrage d'économiste ni des devis",
                  "Hors terrain, viabilisation, VRD, fondations spéciales, honoraires, taxes (TA, RAP) et assurance dommages-ouvrage",
                  "Coefficients régionaux moyens ; les écarts locaux peuvent être plus importants"]

    // Prix de base HT €/m² de surface de plancher (économique, standard, haut de gamme).
    private static let prix: [String: (label: String, eco: Double, std: Double, haut: Double)] = [
        "maison": ("Maison individuelle", 1500, 1900, 2700),
        "collectif": ("Logement collectif", 1700, 2100, 2800),
        "extension": ("Extension / surélévation", 1800, 2300, 3200),
        "bureaux": ("Bureaux", 1600, 2000, 2700),
        "commerce": ("Commerce", 1200, 1600, 2200),
        "entrepot": ("Bâtiment industriel / entrepôt", 600, 850, 1200),
        "renovation": ("Rénovation lourde", 900, 1300, 2000),
    ]
    private static let regions: [(id: String, label: String, k: Double)] = [
        ("idf", "Île-de-France", 1.20), ("paca", "Provence-Alpes-Côte d'Azur", 1.10), ("aura", "Auvergne-Rhône-Alpes", 1.05),
        ("occ", "Occitanie", 1.00), ("naq", "Nouvelle-Aquitaine", 0.98), ("bre", "Bretagne / Pays de la Loire", 0.97),
        ("ge", "Grand Est / Hauts-de-France", 0.95), ("centre", "Centre-Val de Loire / Bourgogne-Franche-Comté / Normandie", 0.93),
        ("corse", "Corse", 1.15), ("dom", "Outre-mer", 1.30), ("moy", "Moyenne nationale", 1.00),
    ]

    var fields: [Field] {[
        .choice("type", "Type d'ouvrage", ["maison", "collectif", "extension", "bureaux", "commerce", "entrepot", "renovation"].compactMap { k in
            Self.prix[k].map { Choice(k, $0.label) } }, "maison", group: "Projet"),
        .choice("gamme", "Gamme", [Choice("eco", "Économique"), Choice("std", "Standard"), Choice("haut", "Haut de gamme")], "std", group: "Projet"),
        .number("s", "Surface de plancher", unit: "m²", 120, min: 1, step: 1, group: "Projet"),
        .choice("region", "Région", Self.regions.map { Choice($0.id, $0.label) }, "moy", group: "Localisation"),
        .number("tva", "TVA", unit: "%", 20, min: 0, max: 25, step: 0.5, group: "Localisation"),
        .number("aleas", "Provision pour aléas", unit: "%", 5, min: 0, max: 30, step: 1, group: "Localisation"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        guard let p = Self.prix[i.str("type")], let reg = Self.regions.first(where: { $0.id == i.str("region") }) else {
            return .failure("Type ou région inconnus.")
        }
        let S = i.num("s")
        guard S > 0 else { return .failure("La surface doit être positive.") }
        let base: Double
        switch i.str("gamme") { case "eco": base = p.eco; case "haut": base = p.haut; default: base = p.std }
        let aleas = max(0, i.num("aleas")) / 100, tva = max(0, i.num("tva")) / 100
        let ht = S * base * reg.k * (1 + aleas)
        let ttc = ht * (1 + tva)
        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Coût estimé TTC", value: Fmt.n((ttc / 1000).rounded(), 0), unit: "k€", highlight: true),
            KeyResult(label: "Coût estimé HT", value: Fmt.n((ht / 1000).rounded(), 0), unit: "k€"),
            KeyResult(label: "Prix au m² HT (région, aléas inclus)", value: Fmt.n(base * reg.k * (1 + aleas), 0), unit: "€/m²"),
            KeyResult(label: "Fourchette HT (± 25 %)", value: "\(Fmt.n((ht * 0.75 / 1000).rounded(), 0)) – \(Fmt.n((ht * 1.25 / 1000).rounded(), 0))", unit: "k€"),
        ]
        r.steps = [Step(label: "Estimation", formula: "C HT = S × prix de base × k région × (1 + aléas)",
                        substituted: "C = \(Fmt.n(S, 0)) × \(Fmt.n(base, 0)) × \(Fmt.n(reg.k, 2)) × \(Fmt.n(1 + aleas, 2))",
                        result: "C HT = \(Fmt.n(ht, 0)) € ; TTC = \(Fmt.n(ttc, 0)) €")]
        r.tables = [ResultTable(title: "Prix de base HT (€/m², moyenne nationale)", headers: ["Type", "Économique", "Standard", "Haut de gamme"],
                                rows: ["maison", "collectif", "extension", "bureaux", "commerce", "entrepot", "renovation"].compactMap { k in
                                    Self.prix[k].map { [$0.label, Fmt.n($0.eco, 0), Fmt.n($0.std, 0), Fmt.n($0.haut, 0)] } },
                                highlightRow: ["maison", "collectif", "extension", "bureaux", "commerce", "entrepot", "renovation"].firstIndex(of: i.str("type")))]
        r.notes = ["Valeurs indicatives : à actualiser avec l'indice BT01 et à confronter aux prix locaux.",
                   "TVA à 20 % en construction neuve ; 10 % ou 5,5 % possibles en rénovation de logements de plus de 2 ans."]
        return r
    }
}
