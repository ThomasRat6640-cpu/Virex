import Foundation

enum VentilationModules {
    static let all: [any Calculator] = [
        VentClimatisation(), VentBatterieChaude(), VentBatterieFroide(), VentVMC(), VentPiscine(), VentPsychro(), VentEvolutions(),
        VentConduit(), VentEchangeur(), VentDebitAir(), VentChambreFroide(), VentMasseConduit(),
    ]
}

// MARK: - Outils psychrométriques (ASHRAE Fundamentals 2017, chap. 1)

/// Pression atmosphérique standard selon l'altitude (ASHRAE éq. 3), en Pa.
private func pAtm(_ z: Double) -> Double { 101_325 * pow(max(1e-6, 1 - 2.25577e-5 * z), 5.2559) }

/// Pression de vapeur saturante (Pa) — formule de Magnus (Alduchov & Eskridge 1996), sur eau (T ≥ 0) ou glace (T < 0).
private func pSat(_ t: Double) -> Double {
    t >= 0 ? 610.94 * exp(17.625 * t / (t + 243.04)) : 611.21 * exp(22.587 * t / (t + 273.86))
}

/// Point de rosée (°C) par inversion de Magnus (pv en Pa).
private func tRosee(_ pv: Double) -> Double {
    guard pv > 0 else { return -.infinity }
    let a = log(pv / 610.94)
    let td = 243.04 * a / (17.625 - a)
    if td >= 0 { return td }
    let b = log(pv / 611.21)
    return 273.86 * b / (22.587 - b)
}

/// Humidité absolue (kg/kg air sec) d'après pv et p (Pa).
private func humAbs(pv: Double, p: Double) -> Double { 0.621945 * pv / max(1, p - pv) }

/// Enthalpie de l'air humide (kJ/kg air sec).
private func enthalpie(_ t: Double, _ w: Double) -> Double { 1.006 * t + w * (2501 + 1.86 * t) }

/// Volume spécifique (m³/kg air sec), p en Pa.
private func volSpec(_ t: Double, _ w: Double, _ p: Double) -> Double {
    0.287042 * (t + 273.15) * (1 + 1.607858 * w) / (p / 1000)
}

/// Température humide (°C) par dichotomie sur l'équation ASHRAE (35)/(37).
private func tHumide(_ t: Double, _ w: Double, _ p: Double) -> Double {
    func wCalc(_ tw: Double) -> Double {
        let ws = humAbs(pv: pSat(tw), p: p)
        if tw >= 0 { return ((2501 - 2.326 * tw) * ws - 1.006 * (t - tw)) / (2501 + 1.86 * t - 4.186 * tw) }
        return ((2830 - 0.24 * tw) * ws - 1.006 * (t - tw)) / (2830 + 1.86 * t - 2.1 * tw)
    }
    var lo = -60.0, hi = t
    for _ in 0..<80 {
        let mid = (lo + hi) / 2
        if wCalc(mid) > w { hi = mid } else { lo = mid }
    }
    return (lo + hi) / 2
}

/// État complet d'un air humide.
private struct EtatAir {
    let t, hr, p, pvs, pv, w, h, v, td, tw: Double
    var rho: Double { (1 + w) / v }
    init(t: Double, hr: Double, p: Double) {
        self.t = t; self.hr = hr; self.p = p
        pvs = pSat(t); pv = hr / 100 * pvs
        w = humAbs(pv: pv, p: p); h = enthalpie(t, w); v = volSpec(t, w, p)
        td = tRosee(pv); tw = tHumide(t, w, p)
    }
}

// Sections normalisées de conduits circulaires (NF EN 1506, série préférentielle), mm
private let diametresEN1506: [Double] = [80, 100, 125, 160, 200, 250, 315, 355, 400, 450, 500, 560, 630, 710, 800, 900, 1000, 1120, 1250]

// MARK: - Diagramme de l'air humide

struct VentPsychro: Calculator {
    let id = "vent.air-humide"
    let title = "Diagramme de l'air humide (état ponctuel)"
    let category = Cat.ventilation
    let summary = "Propriétés d'un air humide à partir de la température sèche, de l'humidité relative et de l'altitude : humidité absolue, enthalpie, rosée, température humide, volume spécifique."
    let references = ["ASHRAE Handbook — Fundamentals 2017, chap. 1 « Psychrometrics » (éq. 3, 22, 32, 35, 37)",
                      "Formule de Magnus — Alduchov & Eskridge (1996), J. Appl. Meteor. 35",
                      "NF EN ISO 7726 (grandeurs physiques de l'ambiance)"]
    let limits = ["Pression de saturation par Magnus : écart < 0,1 % de −40 à +50 °C, < 0,5 % jusqu'à 80 °C",
                  "Air assimilé à un mélange de gaz parfaits (facteurs d'augmentation négligés)",
                  "Pression atmosphérique standard déduite de l'altitude (sauf saisie directe)"]

    var fields: [Field] {[
        .number("t", "Température sèche", unit: "°C", 20, min: -40, max: 80, step: 0.5, group: "État de l'air"),
        .number("hr", "Humidité relative", unit: "%", 50, min: 0, max: 100, step: 1, group: "État de l'air"),
        .choice("pmode", "Pression", [Choice("alt", "Déduite de l'altitude"), Choice("p", "Saisie directe")], "alt", group: "Pression"),
        .number("z", "Altitude", unit: "m", 0, min: -400, max: 5000, step: 50, group: "Pression"),
        .number("p", "Pression atmosphérique", unit: "hPa", 1013.25, min: 500, max: 1100, group: "Pression"),
        .number("qv", "Débit d'air (facultatif)", unit: "m³/h", 0, min: 0, step: 100, group: "Débit",
                help: "Pour obtenir le débit massique et la quantité d'eau transportée"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let t = i.num("t"), hr = i.num("hr")
        guard t >= -40, t <= 80 else { return .failure("Température hors domaine (−40 à 80 °C).") }
        guard hr >= 0, hr <= 100 else { return .failure("L'humidité relative doit être comprise entre 0 et 100 %.") }
        let p = i.str("pmode") == "p" ? i.num("p") * 100 : pAtm(i.num("z"))
        guard p > 30_000 else { return .failure("Pression atmosphérique invalide.") }
        let e = EtatAir(t: t, hr: hr, p: p)
        guard e.pv < p else { return .failure("Pression de vapeur supérieure à la pression totale : état impossible.") }

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Humidité absolue", value: Fmt.n(e.w * 1000, 2), unit: "g/kg as", highlight: true),
            KeyResult(label: "Enthalpie", value: Fmt.n(e.h, 2), unit: "kJ/kg as", highlight: true),
            KeyResult(label: "Point de rosée", value: hr > 0 ? Fmt.n(e.td, 1) : "—", unit: "°C"),
            KeyResult(label: "Température humide", value: Fmt.n(e.tw, 1), unit: "°C"),
            KeyResult(label: "Volume spécifique", value: Fmt.n(e.v, 4), unit: "m³/kg as"),
            KeyResult(label: "Masse volumique air humide", value: Fmt.n(e.rho, 3), unit: "kg/m³"),
        ]
        r.steps = [
            Step(label: "Pression atmosphérique", formula: i.str("pmode") == "p" ? "p saisie" : "p = 101 325 × (1 − 2,25577·10⁻⁵ × z)^5,2559",
                 substituted: i.str("pmode") == "p" ? "" : "p = 101 325 × (1 − 2,25577·10⁻⁵ × \(Fmt.n(i.num("z"), 0)))^5,2559",
                 result: "p = \(Fmt.n(p, 0)) Pa"),
            Step(label: "Pression de vapeur saturante (Magnus)", formula: t >= 0 ? "pvs = 610,94 × exp(17,625 T / (T + 243,04))" : "pvs = 611,21 × exp(22,587 T / (T + 273,86))",
                 substituted: "T = \(Fmt.n(t, 1)) °C", result: "pvs = \(Fmt.n(e.pvs, 1)) Pa"),
            Step(label: "Pression partielle de vapeur", formula: "pv = HR × pvs",
                 substituted: "pv = \(Fmt.n(hr / 100, 3)) × \(Fmt.n(e.pvs, 1))", result: "pv = \(Fmt.n(e.pv, 1)) Pa"),
            Step(label: "Humidité absolue", formula: "W = 0,621945 × pv / (p − pv)",
                 substituted: "W = 0,621945 × \(Fmt.n(e.pv, 1)) / (\(Fmt.n(p, 0)) − \(Fmt.n(e.pv, 1)))",
                 result: "W = \(Fmt.n(e.w, 5)) kg/kg = \(Fmt.n(e.w * 1000, 2)) g/kg"),
            Step(label: "Enthalpie", formula: "h = 1,006 T + W (2501 + 1,86 T)",
                 substituted: "h = 1,006 × \(Fmt.n(t, 1)) + \(Fmt.n(e.w, 5)) × (2501 + 1,86 × \(Fmt.n(t, 1)))",
                 result: "h = \(Fmt.n(e.h, 2)) kJ/kg as"),
            Step(label: "Volume spécifique", formula: "v = 0,287042 × (T + 273,15) × (1 + 1,607858 W) / p[kPa]",
                 substituted: "v = 0,287042 × \(Fmt.n(t + 273.15, 2)) × (1 + 1,607858 × \(Fmt.n(e.w, 5))) / \(Fmt.n(p / 1000, 3))",
                 result: "v = \(Fmt.n(e.v, 4)) m³/kg as"),
            Step(label: "Point de rosée (Magnus inversée)", formula: "Td = 243,04 × ln(pv/610,94) / (17,625 − ln(pv/610,94))",
                 substituted: "pv = \(Fmt.n(e.pv, 1)) Pa", result: hr > 0 ? "Td = \(Fmt.n(e.td, 2)) °C" : "Air sec : pas de rosée"),
            Step(label: "Température humide (résolution itérative ASHRAE éq. 35)",
                 formula: "W = [(2501 − 2,326 Tw) Ws(Tw) − 1,006 (T − Tw)] / (2501 + 1,86 T − 4,186 Tw)",
                 substituted: "résolue par dichotomie", result: "Tw = \(Fmt.n(e.tw, 2)) °C"),
        ]
        let qv = i.num("qv")
        if qv > 0 {
            let qm = qv / e.v
            r.keyResults.append(KeyResult(label: "Débit massique d'air sec", value: Fmt.n(qm, 0), unit: "kg/h"))
            r.keyResults.append(KeyResult(label: "Eau transportée", value: Fmt.n(qm * e.w, 2), unit: "kg/h"))
            r.steps.append(Step(label: "Débit massique d'air sec", formula: "qm = qv / v",
                                substituted: "qm = \(Fmt.n(qv)) / \(Fmt.n(e.v, 4))", result: "qm = \(Fmt.n(qm, 0)) kg/h"))
        }
        // Table de sensibilité à l'humidité relative
        var rows: [[String]] = []
        var hl: Int?
        for (k, h) in stride(from: 10.0, through: 100.0, by: 10.0).enumerated() {
            let s = EtatAir(t: t, hr: h, p: p)
            if abs(h - hr) < 5 { hl = k }
            rows.append([Fmt.pct(h, 0), Fmt.n(s.w * 1000, 2), Fmt.n(s.h, 1), Fmt.n(s.td, 1), Fmt.n(s.tw, 1)])
        }
        r.tables = [ResultTable(title: "Air à \(Fmt.n(t, 1)) °C selon l'humidité relative",
                                headers: ["HR", "W (g/kg)", "h (kJ/kg)", "Td (°C)", "Tw (°C)"], rows: rows, highlightRow: hl)]
        var pts = [PsychroPoint("A", t: t, w: e.w * 1000)]
        var segs: [PsychroSegment] = []
        if hr > 0 && e.td > -30 {
            pts.append(PsychroPoint("Rosée", t: e.td, w: e.w * 1000))
            segs.append(PsychroSegment(from: 0, to: 1, dashed: true))
        }
        r.charts = [PsychroChart(title: "Diagramme de l'air humide — point A", points: pts, segments: segs, pressure: p, comfort: true)]
        r.notes = ["as = air sec. Grandeurs rapportées au kilogramme d'air sec, comme sur le diagramme de Carrier/Mollier.",
                   "Risque de condensation sur toute paroi dont la température de surface est inférieure à \(Fmt.n(e.td, 1)) °C."]
        return r
    }
}

// MARK: - Débit d'air

struct VentDebitAir: Calculator {
    let id = "vent.debit-air"
    let title = "Débit d'air"
    let category = Cat.ventilation
    let summary = "Débit d'air à partir d'une puissance et d'un écart de température, d'une vitesse et d'une section, ou par conversion d'unités (m³/h, L/s, m³/s, vol/h)."
    let references = ["ASHRAE Handbook — Fundamentals 2017, chap. 1 et 21",
                      "NF EN 16798-3 (ventilation des bâtiments non résidentiels)",
                      "Coefficient 0,34 Wh/(m³·K) = ρ·cp/3600 avec ρ = 1,2 kg/m³ et cp = 1006 J/(kg·K)"]
    let limits = ["Air à 20 °C environ et pression normale (ρ = 1,2 kg/m³)",
                  "Vitesse débitante moyenne supposée uniforme sur la section"]

    var fields: [Field] {[
        .choice("mode", "Je connais", [Choice("p", "Puissance et écart de température"),
                                        Choice("v", "Vitesse et section"),
                                        Choice("q", "Un débit à convertir")], "p", group: "Méthode"),
        .number("p", "Puissance thermique P", unit: "W", 3000, min: 0, step: 100, group: "Puissance"),
        .number("dt", "Écart de température ΔT", unit: "K", 10, min: 0.1, step: 0.5, group: "Puissance"),
        .number("v", "Vitesse d'air", unit: "m/s", 3, min: 0, step: 0.1, group: "Vitesse et section"),
        .choice("forme", "Section", [Choice("circ", "Circulaire"), Choice("rect", "Rectangulaire")], "circ", group: "Vitesse et section"),
        .number("d", "Diamètre", unit: "mm", 250, min: 10, group: "Vitesse et section"),
        .number("a", "Largeur a", unit: "mm", 400, min: 10, group: "Vitesse et section"),
        .number("b", "Hauteur b", unit: "mm", 200, min: 10, group: "Vitesse et section"),
        .number("q", "Débit", unit: "", 1000, min: 0, group: "Conversion"),
        .choice("unite", "Unité du débit", [Choice("m3h", "m³/h"), Choice("ls", "L/s"), Choice("m3s", "m³/s"), Choice("cfm", "cfm (ft³/min)")], "m3h", group: "Conversion"),
        .number("vol", "Volume du local (facultatif)", unit: "m³", 0, min: 0, group: "Local",
                help: "Pour exprimer le débit en volumes renouvelés par heure"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        var r = CalcResult()
        var qv = 0.0 // m³/h
        switch i.str("mode") {
        case "p":
            let p = i.num("p"), dt = i.num("dt")
            guard dt > 0 else { return .failure("L'écart de température doit être strictement positif.") }
            guard p > 0 else { return .failure("La puissance doit être strictement positive.") }
            qv = p / (0.34 * dt)
            r.steps.append(Step(label: "Débit d'air transportant la puissance", formula: "qv = P / (0,34 × ΔT)",
                                substituted: "qv = \(Fmt.n(p)) / (0,34 × \(Fmt.n(dt)))", result: "qv = \(Fmt.n(qv, 0)) m³/h"))
        case "v":
            let v = i.num("v")
            let s: Double
            if i.str("forme") == "rect" {
                let a = i.num("a") / 1000, b = i.num("b") / 1000
                guard a > 0, b > 0 else { return .failure("Dimensions de section invalides.") }
                s = a * b
                r.steps.append(Step(label: "Section rectangulaire", formula: "S = a × b",
                                    substituted: "S = \(Fmt.n(a, 3)) × \(Fmt.n(b, 3))", result: "S = \(Fmt.n(s, 4)) m²"))
            } else {
                let d = i.num("d") / 1000
                guard d > 0 else { return .failure("Diamètre invalide.") }
                s = Double.pi * d * d / 4
                r.steps.append(Step(label: "Section circulaire", formula: "S = π D² / 4",
                                    substituted: "S = π × \(Fmt.n(d, 3))² / 4", result: "S = \(Fmt.n(s, 4)) m²"))
            }
            guard v > 0 else { return .failure("La vitesse doit être strictement positive.") }
            qv = v * s * 3600
            r.steps.append(Step(label: "Débit volumique", formula: "qv = v × S × 3600",
                                substituted: "qv = \(Fmt.n(v)) × \(Fmt.n(s, 4)) × 3600", result: "qv = \(Fmt.n(qv, 0)) m³/h"))
        default:
            let q = i.num("q")
            guard q > 0 else { return .failure("Le débit doit être strictement positif.") }
            let f: Double
            switch i.str("unite") { case "ls": f = 3.6; case "m3s": f = 3600; case "cfm": f = 1.699011; default: f = 1 }
            qv = q * f
            r.steps.append(Step(label: "Conversion en m³/h", formula: "qv = q × facteur (L/s : 3,6 ; m³/s : 3600 ; cfm : 1,699)",
                                substituted: "qv = \(Fmt.n(q)) × \(Fmt.n(f, 4))", result: "qv = \(Fmt.n(qv, 1)) m³/h"))
        }
        r.keyResults = [
            KeyResult(label: "Débit d'air", value: Fmt.n(qv, 0), unit: "m³/h", highlight: true),
            KeyResult(label: "Débit", value: Fmt.n(qv / 3.6, 1), unit: "L/s"),
            KeyResult(label: "Débit", value: Fmt.n(qv / 3600, 4), unit: "m³/s"),
            KeyResult(label: "Débit", value: Fmt.n(qv / 1.699011, 0), unit: "cfm"),
            KeyResult(label: "Débit massique (ρ = 1,2)", value: Fmt.n(qv * 1.2, 0), unit: "kg/h"),
            KeyResult(label: "Puissance transportée par kelvin", value: Fmt.n(0.34 * qv, 0), unit: "W/K"),
        ]
        let vol = i.num("vol")
        if vol > 0 {
            r.keyResults.append(KeyResult(label: "Taux de renouvellement", value: Fmt.n(qv / vol, 2), unit: "vol/h"))
            r.steps.append(Step(label: "Taux de renouvellement", formula: "n = qv / V",
                                substituted: "n = \(Fmt.n(qv, 0)) / \(Fmt.n(vol))", result: "n = \(Fmt.n(qv / vol, 2)) vol/h"))
        }
        // Vitesses dans les diamètres normalisés
        var rows: [[String]] = []
        for d in diametresEN1506 {
            let v = qv / 3600 / (Double.pi * pow(d / 1000, 2) / 4)
            if v < 0.5 || v > 15 { continue }
            rows.append([Fmt.u(d, "mm", 0), Fmt.u(v, "m/s", 2)])
        }
        if !rows.isEmpty {
            r.tables = [ResultTable(title: "Vitesse correspondante en conduit circulaire (NF EN 1506)", headers: ["Diamètre", "Vitesse"], rows: rows)]
        }
        r.notes = ["0,34 Wh/(m³·K) = 1,2 kg/m³ × 1006 J/(kg·K) / 3600 : capacité thermique volumique de l'air à 20 °C."]
        return r
    }
}

// MARK: - Batterie chaude électrique

struct VentBatterieChaude: Calculator {
    let id = "vent.batterie-chaude"
    let title = "Batterie chaude électrique (gaine / CTA)"
    let category = Cat.ventilation
    let summary = "Puissance d'une batterie de réchauffage d'air P = 0,34 × qv × ΔT, courant absorbé, protection et section de câble indicative."
    let references = ["ASHRAE Handbook — Fundamentals 2017, chap. 1 (capacité thermique de l'air)",
                      "NF C 15-100 § 433 et § 523, tableau 52H (courants admissibles, méthode B, PVC)",
                      "NF C 15-100 § 424 (protection contre les effets thermiques — appareils de chauffage)",
                      "NF EN 60335-2-30 / NF EN 60335-1 (appareils de chauffage électriques)"]
    let limits = ["Section indicative : cuivre, PVC, méthode de référence B, 30 °C, sans facteur de groupement ni vérification de chute de tension",
                  "Rendement de la batterie pris égal à 1 (effet Joule)",
                  "ρ·cp de l'air pris à 0,34 Wh/(m³·K)"]

    var fields: [Field] {[
        .number("qv", "Débit d'air qv", unit: "m³/h", 1000, min: 1, step: 50, group: "Air"),
        .number("te", "Température d'entrée", unit: "°C", 5, min: -30, max: 60, step: 0.5, group: "Air"),
        .number("hre", "Humidité relative d'entrée", unit: "%", 80, min: 1, max: 100, step: 5, group: "Air",
                help: "Sert uniquement au tracé sur le diagramme de l'air humide"),
        .number("ts", "Température de soufflage visée", unit: "°C", 20, min: -20, max: 80, step: 0.5, group: "Air"),
        .number("marge", "Marge de sélection", unit: "%", 0, min: 0, max: 50, step: 5, group: "Air"),
        .choice("reseau", "Réseau", [Choice("mono", "Monophasé 230 V"), Choice("tri", "Triphasé 400 V")], "mono", group: "Alimentation"),
    ]}

    // Iz cuivre PVC méthode B (NF C 15-100 tableau 52H) : (section, 2 cond. chargés, 3 cond. chargés)
    private static let izB: [(Double, Double, Double)] = [(1.5, 17.5, 15.5), (2.5, 24, 21), (4, 32, 28), (6, 41, 36), (10, 57, 50),
                                                         (16, 76, 68), (25, 101, 89), (35, 125, 110), (50, 151, 134), (70, 192, 171), (95, 232, 207)]
    private static let calibres: [Double] = [10, 16, 20, 25, 32, 40, 50, 63, 80, 100, 125, 160, 200]

    func compute(_ i: Inputs) -> CalcResult {
        let qv = i.num("qv"), te = i.num("te"), ts = i.num("ts")
        let marge = max(0, i.num("marge")) / 100
        guard qv > 0 else { return .failure("Le débit d'air doit être strictement positif.") }
        let dt = ts - te
        guard dt > 0 else { return .failure("La température de soufflage doit être supérieure à la température d'entrée.") }
        let tri = i.str("reseau") == "tri"
        let p = 0.34 * qv * dt
        let pSel = p * (1 + marge)
        let ib = tri ? pSel / (3.0.squareRoot() * 400) : pSel / 230
        guard let inom = Self.calibres.first(where: { $0 >= ib }) else {
            return .failure("Courant > 200 A : fractionner la batterie en plusieurs étages.")
        }
        guard let cable = Self.izB.first(where: { (tri ? $0.2 : $0.1) >= inom }) else {
            return .failure("Section hors du tableau (> 95 mm²) : étude spécifique nécessaire.")
        }
        let iz = tri ? cable.2 : cable.1

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Puissance de la batterie", value: Fmt.n(pSel / 1000, 2), unit: "kW", highlight: true),
            KeyResult(label: "Courant absorbé IB", value: Fmt.n(ib, 1), unit: "A"),
            KeyResult(label: "Calibre de protection In", value: Fmt.n(inom, 0), unit: "A"),
            KeyResult(label: "Section cuivre indicative", value: Fmt.n(cable.0), unit: "mm²"),
            KeyResult(label: "Écart de température", value: Fmt.n(dt, 1), unit: "K"),
        ]
        r.checks = [
            checkLE("Courant d'emploi IB ≤ In", ib, inom, unit: "A", decimals: 1),
            checkGE("Courant admissible Iz ≥ In (méthode B)", iz, inom, unit: "A", decimals: 1),
        ]
        if ts > 50 {
            r.checks.append(Check(label: "Température de soufflage", computed: Fmt.u(ts, "°C", 1), limit: "≤ 50 °C usuel", status: .warning))
        }
        r.steps = [
            Step(label: "Puissance thermique", formula: "P = 0,34 × qv × (Ts − Te)",
                 substituted: "P = 0,34 × \(Fmt.n(qv)) × (\(Fmt.n(ts, 1)) − \(Fmt.n(te, 1)))", result: "P = \(Fmt.n(p, 0)) W"),
            Step(label: "Puissance retenue avec marge", formula: "P' = P × (1 + m)",
                 substituted: "P' = \(Fmt.n(p, 0)) × (1 + \(Fmt.n(marge, 2)))", result: "P' = \(Fmt.n(pSel, 0)) W"),
            Step(label: "Courant d'emploi", formula: tri ? "IB = P' / (√3 × 400)" : "IB = P' / 230",
                 substituted: tri ? "IB = \(Fmt.n(pSel, 0)) / 692,8" : "IB = \(Fmt.n(pSel, 0)) / 230", result: "IB = \(Fmt.n(ib, 2)) A"),
            Step(label: "Protection et câble (NF C 15-100 § 433)", formula: "IB ≤ In ≤ Iz",
                 substituted: "\(Fmt.n(ib, 1)) ≤ \(Fmt.n(inom, 0)) ≤ \(Fmt.n(iz, 1))", result: "S = \(Fmt.n(cable.0)) mm² Cu"),
        ]
        var rows: [[String]] = []
        for k in stride(from: 5.0, through: 30.0, by: 5.0) {
            let pp = 0.34 * qv * k * (1 + marge)
            rows.append([Fmt.u(k, "K", 0), Fmt.u(pp / 1000, "kW", 2), Fmt.u(tri ? pp / 692.82 : pp / 230, "A", 1)])
        }
        r.tables = [ResultTable(title: "Puissance selon l'écart de température (qv = \(Fmt.n(qv, 0)) m³/h)", headers: ["ΔT", "P", "IB"], rows: rows)]
        r.notes = ["Prévoir un thermostat de sécurité à réarmement manuel, l'asservissement au fonctionnement du ventilateur et une post-ventilation à l'arrêt.",
                   "Vitesse frontale usuelle sur batterie électrique : ≥ 1,5 m/s pour éviter les surchauffes (données constructeur).",
                   "Vérifier la chute de tension et les facteurs de correction avec le calculateur « Section de câble »."]
        let wE = Psy.w(t: te, hr: i.num("hre")) * 1000
        r.charts = [PsychroChart(title: "Diagramme de l'air humide — chauffage à humidité constante", points: [
            PsychroPoint("Entrée", t: te, w: wE), PsychroPoint("Soufflage", t: ts, w: wE)],
            segments: [PsychroSegment(from: 0, to: 1, label: "chauffage")])]
        return r
    }
}

// MARK: - VMC pièce par pièce (arrêté du 24 mars 1982 modifié)

struct VentVMC: Calculator {
    let id = "vent.vmc-logement"
    let title = "VMC d'un logement (arrêté du 24/03/1982)"
    let category = Cat.ventilation
    let summary = "Débits d'extraction réglementaires pièce par pièce d'un logement, débit de pointe et débit minimal total en position réduite."
    let references = ["Arrêté du 24 mars 1982 relatif à l'aération des logements, modifié par l'arrêté du 28 octobre 1983, art. 3 et 4",
                      "NF DTU 68.3 (installations de ventilation mécanique)",
                      "Cahier CSTB 3615 / Avis techniques des systèmes hygroréglables"]
    let limits = ["Ventilation générale et permanente par extraction mécanique simple flux (art. 3 et 4)",
                  "Hygroréglable : débits réels fixés par l'Avis technique du système, seuls les débits réglementaires de référence sont donnés ici",
                  "Ne traite pas les dispositions de l'art. 5 (logements de plus de 7 pièces ou dérogations)"]

    // Art. 3 — débits extraits (m³/h) : pièces principales → (cuisine, SdB/douche, autre salle d'eau, WC unique, WC multiple)
    private static let art3: [Int: (Double, Double, Double, Double, Double)] = [
        1: (75, 15, 15, 15, 15), 2: (90, 15, 15, 15, 15), 3: (105, 30, 15, 15, 15),
        4: (120, 30, 15, 30, 15), 5: (135, 30, 15, 30, 15)]
    // Art. 4 — débit total minimal et débit réduit minimal en cuisine (m³/h)
    private static let art4: [Int: (Double, Double)] = [
        1: (35, 20), 2: (60, 30), 3: (75, 45), 4: (90, 45), 5: (105, 45), 6: (120, 45), 7: (135, 45)]

    var fields: [Field] {[
        .choice("type", "Type de logement", (1...7).map { Choice("\($0)", $0 == 7 ? "T7 et plus" : "T\($0) (\($0) pièce\($0 > 1 ? "s" : "") principale\($0 > 1 ? "s" : ""))") }, "3", group: "Logement"),
        .number("sdb", "Salles de bains ou douches (avec ou sans WC)", unit: "", 1, min: 0, max: 6, step: 1, group: "Pièces de service"),
        .number("se", "Autres salles d'eau (buanderie, cellier humide…)", unit: "", 0, min: 0, max: 6, step: 1, group: "Pièces de service"),
        .number("wc", "Cabinets d'aisances séparés (WC)", unit: "", 1, min: 0, max: 6, step: 1, group: "Pièces de service"),
        .choice("sys", "Système", [Choice("auto", "Autoréglable"), Choice("hygroA", "Hygroréglable A"), Choice("hygroB", "Hygroréglable B")], "auto", group: "Système"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let n = Int(i.str("type")) ?? 3
        guard (1...7).contains(n) else { return .failure("Type de logement invalide.") }
        let nSdb = max(0, i.num("sdb").rounded()), nSe = max(0, i.num("se").rounded()), nWc = max(0, i.num("wc").rounded())
        guard let t3 = Self.art3[min(n, 5)], let t4 = Self.art4[n] else { return .failure("Table réglementaire introuvable.") }
        let qWc = nWc <= 1 ? t3.3 : t3.4
        let qCuisP = t3.0
        let autres = nSdb * t3.1 + nSe * t3.2 + nWc * qWc
        let pointe = qCuisP + autres
        let cuisBase = max(t4.1, t4.0 - autres)
        let base = cuisBase + autres

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Débit de pointe (cuisine en grand débit)", value: Fmt.n(pointe, 0), unit: "m³/h", highlight: true),
            KeyResult(label: "Débit de base (position réduite)", value: Fmt.n(base, 0), unit: "m³/h"),
            KeyResult(label: "Débit total minimal réglementaire", value: Fmt.n(t4.0, 0), unit: "m³/h"),
            KeyResult(label: "Cuisine pointe / base", value: "\(Fmt.n(qCuisP, 0)) / \(Fmt.n(cuisBase, 0))", unit: "m³/h"),
        ]
        r.checks = [
            checkGE("Débit total en position réduite ≥ minimum art. 4", base, t4.0, unit: "m³/h", decimals: 0),
            checkGE("Débit réduit cuisine ≥ minimum art. 4", cuisBase, t4.1, unit: "m³/h", decimals: 0),
        ]
        var rows: [[String]] = [["Cuisine", "1", Fmt.u(qCuisP, "m³/h", 0), Fmt.u(cuisBase, "m³/h", 0)]]
        if nSdb > 0 { rows.append(["Salle de bains / douche", Fmt.n(nSdb, 0), Fmt.u(t3.1, "m³/h", 0), Fmt.u(nSdb * t3.1, "m³/h", 0)]) }
        if nSe > 0 { rows.append(["Autre salle d'eau", Fmt.n(nSe, 0), Fmt.u(t3.2, "m³/h", 0), Fmt.u(nSe * t3.2, "m³/h", 0)]) }
        if nWc > 0 { rows.append([nWc <= 1 ? "WC unique" : "WC multiples", Fmt.n(nWc, 0), Fmt.u(qWc, "m³/h", 0), Fmt.u(nWc * qWc, "m³/h", 0)]) }
        rows.append(["Total", "", Fmt.u(pointe, "m³/h", 0), Fmt.u(base, "m³/h", 0)])
        r.tables = [ResultTable(title: "Débits extraits par pièce (art. 3) — T\(n)\(n == 7 ? "+" : "")",
                                headers: ["Pièce", "Nombre", "Débit unitaire de pointe", "Débit retenu en base"], rows: rows, highlightRow: rows.count - 1)]
        r.steps = [
            Step(label: "Débit de pointe (art. 3)", formula: "Qmax = Qcuisine + n_SdB × Q_SdB + n_SE × Q_SE + n_WC × Q_WC",
                 substituted: "Qmax = \(Fmt.n(qCuisP, 0)) + \(Fmt.n(nSdb, 0)) × \(Fmt.n(t3.1, 0)) + \(Fmt.n(nSe, 0)) × \(Fmt.n(t3.2, 0)) + \(Fmt.n(nWc, 0)) × \(Fmt.n(qWc, 0))",
                 result: "Qmax = \(Fmt.n(pointe, 0)) m³/h"),
            Step(label: "Débit réduit en cuisine (art. 4)", formula: "Qcuis,réd = max(Qcuis,min ; Qtot,min − Σ autres pièces)",
                 substituted: "Qcuis,réd = max(\(Fmt.n(t4.1, 0)) ; \(Fmt.n(t4.0, 0)) − \(Fmt.n(autres, 0)))", result: "Qcuis,réd = \(Fmt.n(cuisBase, 0)) m³/h"),
            Step(label: "Débit de base", formula: "Qbase = Qcuis,réd + Σ autres pièces",
                 substituted: "Qbase = \(Fmt.n(cuisBase, 0)) + \(Fmt.n(autres, 0))", result: "Qbase = \(Fmt.n(base, 0)) m³/h"),
        ]
        r.notes = ["Les pièces principales doivent comporter des entrées d'air ; les portes intérieures assurent le transit (détalonnage ≈ 1 cm, ou 2 cm pour la cuisine).",
                   "Le débit de pointe en cuisine peut être temporisé (retour automatique au débit réduit, art. 4)."]
        if i.str("sys") != "auto" {
            r.notes.insert("Hygroréglable \(i.str("sys") == "hygroA" ? "A (entrées d'air fixes, bouches hygro)" : "B (entrées d'air et bouches hygro)") : les débits de base et de pointe réels, ainsi que le débit total minimal, sont ceux de l'Avis technique du système retenu ; ils peuvent être inférieurs aux valeurs ci-dessus.", at: 0)
        }
        return r
    }
}

// MARK: - Conduit aéraulique

/// Coefficient de frottement de Darcy par Colebrook-White (itération de point fixe).
private func colebrook(re: Double, rel: Double) -> Double {
    if re < 2300 { return 64 / max(re, 1) }
    var f = 0.02
    for _ in 0..<50 {
        let x = -2 * log10(rel / 3.7 + 2.51 / (re * f.squareRoot()))
        f = 1 / (x * x)
    }
    return f
}

struct VentConduit: Calculator {
    let id = "vent.conduit"
    let title = "Dimensionnement de conduit aéraulique"
    let category = Cat.ventilation
    let summary = "Section circulaire ou rectangulaire selon le débit et la vitesse, diamètre équivalent de Huebscher, vitesse réelle et perte de charge linéique (Darcy–Colebrook)."
    let references = ["ASHRAE Handbook — Fundamentals 2017, chap. 21 « Duct Design » (Darcy, Colebrook, diamètre équivalent de Huebscher)",
                      "NF EN 1505 (conduits rectangulaires — dimensions) et NF EN 1506 (conduits circulaires — dimensions)",
                      "NF EN 12237 et NF EN 1507 (résistance et étanchéité des conduits)",
                      "NF DTU 68.3 (installations de ventilation mécanique)"]
    let limits = ["Air standard à 20 °C : ρ = 1,204 kg/m³, ν = 1,516·10⁻⁵ m²/s",
                  "Rugosité absolue à saisir (tôle galvanisée ≈ 0,09 à 0,15 mm)",
                  "Pertes singulières (coudes, tés, registres) non comptées",
                  "Rectangulaire : largeur arrondie au multiple de 50 mm supérieur, perte calculée sur le diamètre hydraulique"]

    var fields: [Field] {[
        .number("qv", "Débit d'air", unit: "m³/h", 2000, min: 1, step: 50, group: "Débit"),
        .number("v", "Vitesse visée", unit: "m/s", 4, min: 0.5, max: 25, step: 0.5, group: "Débit",
                help: "Usuel : 2 à 3 m/s en logement, 4 à 6 m/s en réseau tertiaire basse vitesse"),
        .choice("forme", "Forme", [Choice("circ", "Circulaire (diamètres NF EN 1506)"), Choice("rect", "Rectangulaire (hauteur imposée)")], "circ", group: "Conduit"),
        .number("b", "Hauteur imposée b (rectangulaire)", unit: "mm", 300, min: 50, step: 50, group: "Conduit"),
        .number("eps", "Rugosité absolue ε", unit: "mm", 0.15, min: 0, max: 5, step: 0.01, group: "Conduit"),
        .number("l", "Longueur droite", unit: "m", 20, min: 0, step: 1, group: "Conduit"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let qv = i.num("qv"), vCible = i.num("v"), eps = max(0, i.num("eps")) / 1000, L = max(0, i.num("l"))
        guard qv > 0, vCible > 0 else { return .failure("Débit et vitesse doivent être strictement positifs.") }
        let q = qv / 3600
        let sTh = q / vCible
        let rho = 1.204, nu = 1.516e-5
        var r = CalcResult()
        r.steps.append(Step(label: "Section théorique", formula: "S = qv / (3600 × v)",
                            substituted: "S = \(Fmt.n(qv)) / (3600 × \(Fmt.n(vCible)))", result: "S = \(Fmt.n(sTh, 4)) m²"))
        var s = 0.0, dh = 0.0, de = 0.0, dimTxt = ""
        if i.str("forme") == "rect" {
            let b = i.num("b") / 1000
            guard b > 0 else { return .failure("Hauteur invalide.") }
            let aTh = sTh / b
            let a = max(0.1, (aTh * 1000 / 50).rounded(.up) * 50 / 1000)
            s = a * b
            dh = 2 * a * b / (a + b)
            de = 1.30 * pow(a * b, 0.625) / pow(a + b, 0.25)
            dimTxt = "\(Fmt.n(a * 1000, 0)) × \(Fmt.n(b * 1000, 0)) mm"
            r.steps.append(Step(label: "Largeur (arrondie au 50 mm supérieur)", formula: "a = S / b",
                                substituted: "a = \(Fmt.n(sTh, 4)) / \(Fmt.n(b, 3)) = \(Fmt.n(aTh * 1000, 0)) mm", result: "a = \(Fmt.n(a * 1000, 0)) mm"))
            r.steps.append(Step(label: "Diamètre équivalent de Huebscher (même débit, même perte)", formula: "De = 1,30 × (a b)^0,625 / (a + b)^0,25",
                                substituted: "De = 1,30 × (\(Fmt.n(a, 3)) × \(Fmt.n(b, 3)))^0,625 / (\(Fmt.n(a, 3)) + \(Fmt.n(b, 3)))^0,25",
                                result: "De = \(Fmt.n(de * 1000, 0)) mm"))
            r.steps.append(Step(label: "Diamètre hydraulique", formula: "Dh = 2 a b / (a + b)",
                                substituted: "Dh = 2 × \(Fmt.n(a, 3)) × \(Fmt.n(b, 3)) / (\(Fmt.n(a, 3)) + \(Fmt.n(b, 3)))", result: "Dh = \(Fmt.n(dh * 1000, 0)) mm"))
            if a / b > 4 { r.checks.append(Check(label: "Rapport d'aspect a/b", computed: Fmt.n(a / b, 2), limit: "≤ 4 recommandé", status: .warning)) }
        } else {
            let dTh = (4 * sTh / Double.pi).squareRoot()
            let d = (diametresEN1506.first { $0 / 1000 >= dTh } ?? (dTh * 1000).rounded(.up)) / 1000
            s = Double.pi * d * d / 4
            dh = d; de = d
            dimTxt = "Ø \(Fmt.n(d * 1000, 0)) mm"
            r.steps.append(Step(label: "Diamètre théorique puis normalisé (NF EN 1506)", formula: "D = √(4 S / π)",
                                substituted: "D = √(4 × \(Fmt.n(sTh, 4)) / π) = \(Fmt.n(dTh * 1000, 0)) mm", result: "D = \(Fmt.n(d * 1000, 0)) mm"))
        }
        let v = q / s
        let re = v * dh / nu
        let f = colebrook(re: re, rel: eps / dh)
        let j = f / dh * rho * v * v / 2
        r.steps += [
            Step(label: "Vitesse réelle", formula: "v = qv / (3600 × S)", substituted: "v = \(Fmt.n(qv)) / (3600 × \(Fmt.n(s, 4)))", result: "v = \(Fmt.n(v, 2)) m/s"),
            Step(label: "Nombre de Reynolds", formula: "Re = v × Dh / ν", substituted: "Re = \(Fmt.n(v, 2)) × \(Fmt.n(dh, 3)) / 1,516·10⁻⁵", result: "Re = \(Fmt.n(re, 0))"),
            Step(label: "Coefficient de frottement (Colebrook-White)", formula: "1/√f = −2 log(ε/(3,7 Dh) + 2,51/(Re √f))",
                 substituted: "ε/Dh = \(Fmt.n(eps / dh, 5))", result: "f = \(Fmt.n(f, 4))"),
            Step(label: "Perte de charge linéique (Darcy-Weisbach)", formula: "j = f / Dh × ρ v² / 2",
                 substituted: "j = \(Fmt.n(f, 4)) / \(Fmt.n(dh, 3)) × 1,204 × \(Fmt.n(v, 2))² / 2", result: "j = \(Fmt.n(j, 3)) Pa/m"),
        ]
        r.keyResults = [
            KeyResult(label: "Conduit retenu", value: dimTxt, unit: "", highlight: true),
            KeyResult(label: "Vitesse réelle", value: Fmt.n(v, 2), unit: "m/s"),
            KeyResult(label: "Perte de charge linéique", value: Fmt.n(j, 3), unit: "Pa/m", highlight: true),
            KeyResult(label: "Perte sur la longueur droite", value: Fmt.n(j * L, 1), unit: "Pa"),
            KeyResult(label: "Diamètre équivalent (Huebscher)", value: Fmt.n(de * 1000, 0), unit: "mm"),
            KeyResult(label: "Pression dynamique", value: Fmt.n(rho * v * v / 2, 1), unit: "Pa"),
        ]
        r.checks.append(checkLE("Perte de charge linéique (critère usuel basse vitesse)", j, 1.0, unit: "Pa/m", decimals: 2, warnAbove: 0.8))
        r.checks.append(checkLE("Vitesse (réseau basse vitesse)", v, 8, unit: "m/s", decimals: 2))
        var rows: [[String]] = []
        var hl: Int?
        for d in diametresEN1506 {
            let sd = Double.pi * pow(d / 1000, 2) / 4, vd = q / sd
            if vd < 0.5 || vd > 15 { continue }
            let fd = colebrook(re: vd * d / 1000 / nu, rel: eps / (d / 1000))
            if i.str("forme") == "circ" && abs(d / 1000 - dh) < 1e-6 { hl = rows.count }
            rows.append([Fmt.u(d, "mm", 0), Fmt.u(vd, "m/s", 2), Fmt.u(fd / (d / 1000) * rho * vd * vd / 2, "Pa/m", 3)])
        }
        r.tables = [ResultTable(title: "Conduits circulaires possibles pour \(Fmt.n(qv, 0)) m³/h", headers: ["Diamètre", "Vitesse", "j"], rows: rows, highlightRow: hl)]
        r.notes = ["Critères usuels : 0,8 à 1 Pa/m en réseau basse vitesse tertiaire, vitesses ≤ 3 m/s dans les réseaux terminaux de logement (acoustique).",
                   "Pertes singulières : ΔP = ζ × ρ v²/2 avec ζ issus des tables ASHRAE / constructeurs."]
        return r
    }
}

// MARK: - Échangeur thermique

private let fluides: [Choice] = [Choice("eau", "Eau (ρ 1000, cp 4186)"), Choice("glycol", "Eau glycolée 30 % (ρ 1040, cp 3700)"),
                                 Choice("air", "Air (ρ 1,2, cp 1006)")]
private func propsFluide(_ id: String) -> (rho: Double, cp: Double) {
    switch id { case "glycol": return (1040, 3700); case "air": return (1.2, 1006); default: return (1000, 4186) }
}

struct VentEchangeur: Calculator {
    let id = "vent.echangeur"
    let title = "Échangeur thermique (DTLM, efficacité)"
    let category = Cat.ventilation
    let summary = "Températures de sortie d'un échangeur à partir de la puissance et des débits, DTLM, efficacité, NUT et coefficient UA, en contre-courant ou co-courant."
    let references = ["Incropera & DeWitt, Fundamentals of Heat and Mass Transfer, chap. 11 (méthodes DTLM et ε-NUT)",
                      "VDI Heat Atlas, 2e éd., chap. C1",
                      "NF EN 308 (échangeurs air/air — efficacité de récupération)"]
    let limits = ["Capacités thermiques constantes, pas de changement de phase",
                  "Pertes vers l'ambiance négligées",
                  "Échangeur purement contre-courant ou co-courant (pas de facteur de correction F pour les configurations croisées ou multipasses)"]

    var fields: [Field] {[
        .number("p", "Puissance échangée P", unit: "kW", 50, min: 0.01, group: "Échange"),
        .choice("config", "Écoulement", [Choice("contre", "Contre-courant"), Choice("co", "Co-courant")], "contre", group: "Échange"),
        .choice("fc", "Fluide chaud", fluides, "eau", group: "Fluide chaud (primaire)"),
        .number("qc", "Débit fluide chaud", unit: "m³/h", 2, min: 0.001, group: "Fluide chaud (primaire)"),
        .number("tce", "Température d'entrée chaude", unit: "°C", 80, group: "Fluide chaud (primaire)"),
        .choice("ff", "Fluide froid", fluides, "eau", group: "Fluide froid (secondaire)"),
        .number("qf", "Débit fluide froid", unit: "m³/h", 3, min: 0.001, group: "Fluide froid (secondaire)"),
        .number("tfe", "Température d'entrée froide", unit: "°C", 10, group: "Fluide froid (secondaire)"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let P = i.num("p") * 1000
        let pc = propsFluide(i.str("fc")), pf = propsFluide(i.str("ff"))
        let qc = i.num("qc"), qf = i.num("qf"), tce = i.num("tce"), tfe = i.num("tfe")
        guard P > 0, qc > 0, qf > 0 else { return .failure("Puissance et débits doivent être strictement positifs.") }
        guard tce > tfe else { return .failure("La température d'entrée chaude doit dépasser la température d'entrée froide.") }
        let Cc = qc / 3600 * pc.rho * pc.cp, Cf = qf / 3600 * pf.rho * pf.cp
        let tcs = tce - P / Cc, tfs = tfe + P / Cf
        let cmin = min(Cc, Cf), cmax = max(Cc, Cf), cr = cmin / cmax
        let pmax = cmin * (tce - tfe)
        let contre = i.str("config") == "contre"
        guard P < pmax else { return .failure("Puissance demandée ≥ puissance maximale théorique Cmin × (Tce − Tfe) = \(Fmt.n(pmax / 1000, 1)) kW : impossible.") }
        let eps = P / pmax
        let d1 = contre ? tce - tfs : tce - tfe
        let d2 = contre ? tcs - tfe : tcs - tfs
        guard d1 > 0, d2 > 0 else {
            return .failure(contre ? "Croisement de températures impossible en contre-courant : diminuer la puissance ou augmenter les débits."
                                   : "En co-courant, la sortie froide ne peut dépasser la sortie chaude : puissance trop élevée pour ces débits (passer en contre-courant).")
        }
        let dtlm = abs(d1 - d2) < 1e-9 ? d1 : (d1 - d2) / log(d1 / d2)
        let ua = P / dtlm
        let ntu = ua / cmin
        let epsMax = contre ? 1.0 : 1 / (1 + cr)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Sortie fluide chaud", value: Fmt.n(tcs, 1), unit: "°C", highlight: true),
            KeyResult(label: "Sortie fluide froid", value: Fmt.n(tfs, 1), unit: "°C", highlight: true),
            KeyResult(label: "DTLM", value: Fmt.n(dtlm, 2), unit: "K"),
            KeyResult(label: "Efficacité ε", value: Fmt.n(eps * 100, 1), unit: "%"),
            KeyResult(label: "Coefficient global UA", value: Fmt.n(ua / 1000, 3), unit: "kW/K"),
            KeyResult(label: "NUT", value: Fmt.n(ntu, 2), unit: ""),
        ]
        r.checks = [checkLE("Efficacité ε ≤ efficacité limite de la configuration", eps, epsMax, decimals: 3, warnAbove: 0.9)]
        r.steps = [
            Step(label: "Capacité thermique fluide chaud", formula: "Cc = qc × ρ × cp / 3600",
                 substituted: "Cc = \(Fmt.n(qc)) × \(Fmt.n(pc.rho)) × \(Fmt.n(pc.cp, 0)) / 3600", result: "Cc = \(Fmt.n(Cc, 1)) W/K"),
            Step(label: "Capacité thermique fluide froid", formula: "Cf = qf × ρ × cp / 3600",
                 substituted: "Cf = \(Fmt.n(qf)) × \(Fmt.n(pf.rho)) × \(Fmt.n(pf.cp, 0)) / 3600", result: "Cf = \(Fmt.n(Cf, 1)) W/K"),
            Step(label: "Sortie chaude", formula: "Tcs = Tce − P / Cc", substituted: "Tcs = \(Fmt.n(tce)) − \(Fmt.n(P, 0)) / \(Fmt.n(Cc, 1))", result: "Tcs = \(Fmt.n(tcs, 2)) °C"),
            Step(label: "Sortie froide", formula: "Tfs = Tfe + P / Cf", substituted: "Tfs = \(Fmt.n(tfe)) + \(Fmt.n(P, 0)) / \(Fmt.n(Cf, 1))", result: "Tfs = \(Fmt.n(tfs, 2)) °C"),
            Step(label: "Écarts aux extrémités (\(contre ? "contre-courant" : "co-courant"))",
                 formula: contre ? "ΔT1 = Tce − Tfs ; ΔT2 = Tcs − Tfe" : "ΔT1 = Tce − Tfe ; ΔT2 = Tcs − Tfs",
                 substituted: "", result: "ΔT1 = \(Fmt.n(d1, 2)) K ; ΔT2 = \(Fmt.n(d2, 2)) K"),
            Step(label: "Différence de température logarithmique moyenne", formula: "DTLM = (ΔT1 − ΔT2) / ln(ΔT1 / ΔT2)",
                 substituted: "DTLM = (\(Fmt.n(d1, 2)) − \(Fmt.n(d2, 2))) / ln(\(Fmt.n(d1, 2)) / \(Fmt.n(d2, 2)))", result: "DTLM = \(Fmt.n(dtlm, 2)) K"),
            Step(label: "Efficacité", formula: "ε = P / [Cmin × (Tce − Tfe)]",
                 substituted: "ε = \(Fmt.n(P, 0)) / [\(Fmt.n(cmin, 1)) × \(Fmt.n(tce - tfe, 1))]", result: "ε = \(Fmt.n(eps, 3))"),
            Step(label: "Coefficient global et NUT", formula: "UA = P / DTLM ; NUT = UA / Cmin",
                 substituted: "UA = \(Fmt.n(P, 0)) / \(Fmt.n(dtlm, 2))", result: "UA = \(Fmt.n(ua, 0)) W/K ; NUT = \(Fmt.n(ntu, 2))"),
        ]
        r.notes = ["Rapport des capacités Cr = Cmin/Cmax = \(Fmt.n(cr, 3)).",
                   "Surface d'échange : A = UA / U, avec U ≈ 3000 à 6000 W/(m²·K) pour un échangeur à plaques eau/eau, 20 à 60 W/(m²·K) pour air/eau à ailettes (ordre de grandeur)."]
        return r
    }
}

// MARK: - Masse des conduits

struct VentMasseConduit: Calculator {
    let id = "vent.masse-conduit"
    let title = "Masse de conduits en tôle galvanisée"
    let category = Cat.ventilation
    let summary = "Surface développée et masse d'un réseau de conduits circulaires ou rectangulaires en acier galvanisé selon les dimensions et l'épaisseur de tôle."
    let references = ["NF EN 1505 (conduits rectangulaires — dimensions) et NF EN 1506 (conduits circulaires — dimensions)",
                      "NF EN 1507 et NF EN 12237 (résistance et étanchéité)",
                      "NF EN 10346 (tôles galvanisées en continu — revêtement Z275)",
                      "NF DTU 68.3"]
    let limits = ["Épaisseurs automatiques : valeurs usuelles de la profession (NF EN 1505/1506 fixent les dimensions, pas les épaisseurs) — vérifier la classe de pression et le fabricant",
                  "Masse volumique de l'acier 7850 kg/m³ ; revêtement Z275 compté à 0,275 kg/m² de tôle",
                  "Agrafages, recouvrements, brides et raccords couverts par un pourcentage forfaitaire"]

    var fields: [Field] {[
        .choice("forme", "Forme", [Choice("circ", "Circulaire"), Choice("rect", "Rectangulaire")], "rect", group: "Conduit"),
        .number("d", "Diamètre", unit: "mm", 315, min: 50, group: "Conduit"),
        .number("a", "Largeur a", unit: "mm", 600, min: 50, group: "Conduit"),
        .number("b", "Hauteur b", unit: "mm", 400, min: 50, group: "Conduit"),
        .number("l", "Longueur", unit: "m", 25, min: 0.1, group: "Conduit"),
        .toggle("eauto", "Épaisseur usuelle automatique", true, group: "Tôle"),
        .number("e", "Épaisseur imposée", unit: "mm", 0.8, min: 0.3, max: 3, step: 0.1, group: "Tôle"),
        .number("maj", "Majoration agrafages / raccords", unit: "%", 10, min: 0, max: 50, step: 1, group: "Tôle"),
    ]}

    /// Épaisseurs usuelles (mm) : circulaire spiralé selon Ø, rectangulaire selon le grand côté.
    private func epaisseurUsuelle(circ: Bool, dim: Double) -> Double {
        if circ { return dim <= 200 ? 0.5 : dim <= 500 ? 0.6 : dim <= 800 ? 0.8 : dim <= 1250 ? 1.0 : 1.2 }
        return dim <= 500 ? 0.6 : dim <= 1000 ? 0.8 : dim <= 2000 ? 1.0 : 1.2
    }

    func compute(_ i: Inputs) -> CalcResult {
        let circ = i.str("forme") == "circ"
        let L = i.num("l"), maj = max(0, i.num("maj")) / 100
        guard L > 0 else { return .failure("La longueur doit être strictement positive.") }
        let per: Double, dimMax: Double, dimTxt: String
        if circ {
            let d = i.num("d"); guard d > 0 else { return .failure("Diamètre invalide.") }
            per = Double.pi * d / 1000; dimMax = d; dimTxt = "Ø \(Fmt.n(d, 0)) mm"
        } else {
            let a = i.num("a"), b = i.num("b"); guard a > 0, b > 0 else { return .failure("Dimensions invalides.") }
            per = 2 * (a + b) / 1000; dimMax = max(a, b); dimTxt = "\(Fmt.n(a, 0)) × \(Fmt.n(b, 0)) mm"
        }
        let e = i.bool("eauto") ? epaisseurUsuelle(circ: circ, dim: dimMax) : i.num("e")
        guard e > 0 else { return .failure("Épaisseur invalide.") }
        let surf = per * L
        let mS = e / 1000 * 7850 + 0.275
        let m = surf * mS * (1 + maj)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Masse totale", value: Fmt.n(m, 1), unit: "kg", highlight: true),
            KeyResult(label: "Masse linéique", value: Fmt.n(m / L, 2), unit: "kg/m"),
            KeyResult(label: "Surface de tôle développée", value: Fmt.n(surf, 2), unit: "m²"),
            KeyResult(label: "Épaisseur retenue", value: Fmt.n(e, 2), unit: "mm"),
            KeyResult(label: "Masse surfacique", value: Fmt.n(mS, 2), unit: "kg/m²"),
        ]
        if !i.bool("eauto") {
            let eu = epaisseurUsuelle(circ: circ, dim: dimMax)
            r.checks.append(Check(label: "Épaisseur vs épaisseur usuelle", computed: Fmt.u(e, "mm", 2), limit: "≥ " + Fmt.u(eu, "mm", 2),
                                  status: e >= eu ? .ok : .warning))
        }
        r.steps = [
            Step(label: "Périmètre (\(dimTxt))", formula: circ ? "Pé = π × D" : "Pé = 2 × (a + b)", substituted: "", result: "Pé = \(Fmt.n(per, 3)) m"),
            Step(label: "Surface développée", formula: "S = Pé × L", substituted: "S = \(Fmt.n(per, 3)) × \(Fmt.n(L))", result: "S = \(Fmt.n(surf, 2)) m²"),
            Step(label: "Masse surfacique tôle Z275", formula: "ms = e × 7850 + 0,275", substituted: "ms = \(Fmt.n(e / 1000, 4)) × 7850 + 0,275", result: "ms = \(Fmt.n(mS, 2)) kg/m²"),
            Step(label: "Masse totale", formula: "M = S × ms × (1 + maj)", substituted: "M = \(Fmt.n(surf, 2)) × \(Fmt.n(mS, 2)) × (1 + \(Fmt.n(maj, 2)))", result: "M = \(Fmt.n(m, 1)) kg"),
        ]
        r.tables = [ResultTable(title: "Épaisseurs usuelles retenues (tôle galvanisée)", headers: ["Conduit", "Dimension", "Épaisseur"], rows: [
            ["Circulaire spiralé", "Ø ≤ 200 mm", "0,5 mm"], ["Circulaire spiralé", "200 < Ø ≤ 500 mm", "0,6 mm"],
            ["Circulaire spiralé", "500 < Ø ≤ 800 mm", "0,8 mm"], ["Circulaire spiralé", "800 < Ø ≤ 1250 mm", "1,0 mm"],
            ["Circulaire spiralé", "Ø > 1250 mm", "1,2 mm"],
            ["Rectangulaire", "grand côté ≤ 500 mm", "0,6 mm"], ["Rectangulaire", "500 < côté ≤ 1000 mm", "0,8 mm"],
            ["Rectangulaire", "1000 < côté ≤ 2000 mm", "1,0 mm"], ["Rectangulaire", "côté > 2000 mm", "1,2 mm"]])]
        r.notes = ["Ajouter le calorifuge et les supports pour le dimensionnement des suspentes."]
        return r
    }
}

// MARK: - Puissance de climatisation (bilan simplifié)

// Apports solaires maximaux à travers un simple vitrage ordinaire (g ≈ 0,87), 40° N, 23 juillet, en W/m²
// Carrier, « System Design Manual — Part 1 : Load Estimating », table 6 (kcal/h·m² × 1,163)
private let solaireMax: [(id: String, nom: String, i: Double)] = [
    ("n", "Nord", 44), ("ne", "Nord-Est", 435), ("e", "Est", 516), ("se", "Sud-Est", 334),
    ("s", "Sud", 157), ("so", "Sud-Ouest", 334), ("o", "Ouest", 516), ("no", "Nord-Ouest", 435), ("h", "Horizontal (lanterneau)", 754)]

struct VentClimatisation: Calculator {
    let id = "vent.climatisation"
    let title = "Puissance de climatisation (bilan simplifié)"
    let category = Cat.ventilation
    let summary = "Bilan frigorifique d'été d'un local : apports par les parois, les vitrages ensoleillés selon l'orientation, les occupants, l'éclairage, les équipements et l'air neuf (sensible et latent)."
    let references = ["Carrier — System Design Manual, Part 1 « Load Estimating », table 6 (apports solaires par vitrage)",
                      "ASHRAE Handbook — Fundamentals 2017, chap. 18, tableau 1 (dégagements des occupants)",
                      "NF EN ISO 52016-1 (méthode de référence — calcul des besoins de froid)",
                      "NF EN 16798-1 (conditions intérieures de conception)"]
    let limits = ["Méthode simplifiée de pointe : apports solaires maximaux de chaque orientation additionnés (non-simultanéité ignorée, résultat conservatif)",
                  "Inertie et déphasage des parois non modélisés : l'ensoleillement des parois opaques est représenté par une majoration forfaitaire de ΔT",
                  "Rayonnement de référence : 40° N, juillet ; à adapter pour les latitudes françaises (43 à 51° N)",
                  "Pour un dimensionnement contractuel, utiliser une simulation horaire (NF EN ISO 52016-1 ou ASHRAE RTS)"]

    var fields: [Field] {
        var f: [Field] = [
            .number("te", "Température extérieure de base", unit: "°C", 32, min: 15, max: 50, group: "Conditions"),
            .number("hre", "Humidité relative extérieure", unit: "%", 40, min: 5, max: 100, group: "Conditions"),
            .number("ti", "Température intérieure de consigne", unit: "°C", 26, min: 16, max: 30, group: "Conditions"),
            .number("hri", "Humidité relative intérieure", unit: "%", 50, min: 20, max: 80, group: "Conditions"),
            .number("sol", "Surface au sol", unit: "m²", 30, min: 1, group: "Local"),
            .number("am", "Murs extérieurs opaques (hors vitrages)", unit: "m²", 25, min: 0, group: "Parois opaques"),
            .number("um", "U des murs", unit: "W/(m²·K)", 0.4, min: 0.05, max: 5, step: 0.05, group: "Parois opaques"),
            .number("at", "Toiture / plafond sur extérieur", unit: "m²", 0, min: 0, group: "Parois opaques"),
            .number("ut", "U de la toiture", unit: "W/(m²·K)", 0.25, min: 0.05, max: 5, step: 0.05, group: "Parois opaques"),
            .number("dts", "Majoration d'ensoleillement des parois opaques", unit: "K", 5, min: 0, max: 25, group: "Parois opaques",
                    help: "Écart équivalent ajouté pour l'ensoleillement : 3 à 8 K murs, 10 à 20 K toitures sombres"),
            .number("uv", "U des vitrages", unit: "W/(m²·K)", 1.4, min: 0.5, max: 6, step: 0.1, group: "Vitrages"),
            .number("g", "Facteur solaire du vitrage g", unit: "", 0.6, min: 0.05, max: 0.9, step: 0.05, group: "Vitrages"),
            .number("fp", "Coefficient de protection solaire", unit: "", 1, min: 0.1, max: 1, step: 0.05, group: "Vitrages",
                    help: "1 = sans protection ; ≈ 0,6 store intérieur clair ; ≈ 0,2 store extérieur / brise-soleil"),
        ]
        for o in solaireMax {
            f.append(.number("v_" + o.id, "Vitrage \(o.nom)", unit: "m²", o.id == "s" ? 4 : (o.id == "o" ? 3 : 0), min: 0, group: "Vitrages"))
        }
        f += [
            .number("nocc", "Nombre d'occupants", unit: "", 3, min: 0, step: 1, group: "Apports internes"),
            .choice("act", "Activité", [Choice("repos", "Assis au repos (60 / 40 W)"), Choice("bureau", "Travail de bureau (75 / 55 W)"),
                                        Choice("leger", "Debout, activité légère (90 / 95 W)"), Choice("physique", "Travail physique (110 / 185 W)")], "bureau", group: "Apports internes"),
            .number("ecl", "Éclairage", unit: "W/m²", 8, min: 0, group: "Apports internes"),
            .number("equ", "Équipements (informatique, appareils)", unit: "W", 600, min: 0, step: 50, group: "Apports internes"),
            .number("qv", "Débit d'air neuf (ou infiltrations)", unit: "m³/h", 75, min: 0, step: 5, group: "Air neuf"),
            .number("eff", "Efficacité de récupération sur l'air neuf", unit: "%", 0, min: 0, max: 95, group: "Air neuf"),
            .number("marge", "Marge de sécurité", unit: "%", 10, min: 0, max: 50, group: "Résultat"),
        ]
        return f
    }

    func compute(_ i: Inputs) -> CalcResult {
        let te = i.num("te"), ti = i.num("ti")
        guard te > ti else { return .failure("La température extérieure doit être supérieure à la consigne intérieure en été.") }
        let dt = te - ti
        let hre = min(max(i.num("hre"), 0), 100), hri = min(max(i.num("hri"), 0), 100)
        let p = 101_325.0
        let ext = EtatAir(t: te, hr: hre, p: p), int = EtatAir(t: ti, hr: hri, p: p)
        let g = i.num("g"), fp = i.num("fp")
        guard g > 0, fp > 0 else { return .failure("Facteur solaire et coefficient de protection doivent être positifs.") }

        let qMur = i.num("am") * i.num("um") * (dt + i.num("dts"))
        let qToit = i.num("at") * i.num("ut") * (dt + 2 * i.num("dts"))
        var aVit = 0.0, qSol = 0.0
        var rowsV: [[String]] = []
        for o in solaireMax {
            let a = max(0, i.num("v_" + o.id))
            guard a > 0 else { continue }
            let q = a * o.i * g / 0.87 * fp
            aVit += a; qSol += q
            rowsV.append([o.nom, Fmt.u(a, "m²"), Fmt.u(o.i, "W/m²", 0), Fmt.u(q, "W", 0)])
        }
        let qVitCond = aVit * i.num("uv") * dt
        let occ: (Double, Double)
        switch i.str("act") { case "repos": occ = (60, 40); case "leger": occ = (90, 95); case "physique": occ = (110, 185); default: occ = (75, 55) }
        let n = max(0, i.num("nocc"))
        let qOccS = n * occ.0, qOccL = n * occ.1
        let qEcl = i.num("ecl") * i.num("sol"), qEqu = i.num("equ")
        let qv = max(0, i.num("qv")) * (1 - min(0.95, max(0, i.num("eff")) / 100))
        let qAirS = 0.34 * qv * dt
        let dw = max(0, ext.w - int.w) * 1000
        let qAirL = 0.834 * qv * dw
        let sens = qMur + qToit + qVitCond + qSol + qOccS + qEcl + qEqu + qAirS
        let lat = qOccL + qAirL
        let marge = max(0, i.num("marge")) / 100
        let tot = (sens + lat) * (1 + marge)
        let shr = sens / max(1, sens + lat)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Puissance frigorifique à installer", value: Fmt.n(tot / 1000, 2), unit: "kW", highlight: true),
            KeyResult(label: "Charge sensible", value: Fmt.n(sens / 1000, 2), unit: "kW"),
            KeyResult(label: "Charge latente", value: Fmt.n(lat / 1000, 2), unit: "kW"),
            KeyResult(label: "Facteur de chaleur sensible", value: Fmt.n(shr, 2), unit: ""),
            KeyResult(label: "Ratio surfacique", value: Fmt.n(tot / max(1, i.num("sol")), 0), unit: "W/m²"),
            KeyResult(label: "Équivalent", value: Fmt.n(tot / 293.07, 0), unit: "kBTU/h"),
        ]
        let rows: [[String]] = [
            ["Murs opaques", Fmt.u(qMur, "W", 0), "—"], ["Toiture", Fmt.u(qToit, "W", 0), "—"],
            ["Vitrages — conduction", Fmt.u(qVitCond, "W", 0), "—"], ["Vitrages — rayonnement solaire", Fmt.u(qSol, "W", 0), "—"],
            ["Occupants", Fmt.u(qOccS, "W", 0), Fmt.u(qOccL, "W", 0)], ["Éclairage", Fmt.u(qEcl, "W", 0), "—"],
            ["Équipements", Fmt.u(qEqu, "W", 0), "—"], ["Air neuf / infiltrations", Fmt.u(qAirS, "W", 0), Fmt.u(qAirL, "W", 0)],
            ["Total (hors marge)", Fmt.u(sens, "W", 0), Fmt.u(lat, "W", 0)]]
        r.tables = [ResultTable(title: "Décomposition des apports", headers: ["Poste", "Sensible", "Latent"], rows: rows, highlightRow: rows.count - 1)]
        if !rowsV.isEmpty {
            r.tables.append(ResultTable(title: "Apports solaires par orientation (g = \(Fmt.n(g, 2)), protection \(Fmt.n(fp, 2)))",
                                        headers: ["Orientation", "Surface", "I max (simple vitrage)", "Apport"], rows: rowsV))
        }
        r.steps = [
            Step(label: "Parois opaques", formula: "Qmur = A × U × (Te − Ti + ΔTs) ; Qtoit = A × U × (Te − Ti + 2 ΔTs)",
                 substituted: "Qmur = \(Fmt.n(i.num("am"))) × \(Fmt.n(i.num("um"))) × (\(Fmt.n(dt)) + \(Fmt.n(i.num("dts"))))",
                 result: "Qmur = \(Fmt.n(qMur, 0)) W ; Qtoit = \(Fmt.n(qToit, 0)) W"),
            Step(label: "Vitrages — conduction", formula: "Qv = ΣAv × Uv × (Te − Ti)",
                 substituted: "Qv = \(Fmt.n(aVit)) × \(Fmt.n(i.num("uv"))) × \(Fmt.n(dt))", result: "Qv = \(Fmt.n(qVitCond, 0)) W"),
            Step(label: "Vitrages — rayonnement", formula: "Qsol = Σ Av × Imax × g / 0,87 × Fp",
                 substituted: "g = \(Fmt.n(g, 2)) ; Fp = \(Fmt.n(fp, 2))", result: "Qsol = \(Fmt.n(qSol, 0)) W"),
            Step(label: "Occupants (ASHRAE)", formula: "Qocc = n × (qs ; ql)",
                 substituted: "Qocc = \(Fmt.n(n, 0)) × (\(Fmt.n(occ.0, 0)) ; \(Fmt.n(occ.1, 0)))", result: "\(Fmt.n(qOccS, 0)) W sensible ; \(Fmt.n(qOccL, 0)) W latent"),
            Step(label: "Éclairage et équipements", formula: "Qecl = pecl × Ssol ; Qéqu saisi",
                 substituted: "Qecl = \(Fmt.n(i.num("ecl"))) × \(Fmt.n(i.num("sol")))", result: "Qecl = \(Fmt.n(qEcl, 0)) W ; Qéqu = \(Fmt.n(qEqu, 0)) W"),
            Step(label: "Air neuf — sensible", formula: "Qas = 0,34 × qv,eff × (Te − Ti)",
                 substituted: "Qas = 0,34 × \(Fmt.n(qv, 1)) × \(Fmt.n(dt))", result: "Qas = \(Fmt.n(qAirS, 0)) W"),
            Step(label: "Air neuf — latent", formula: "Qal = 0,834 × qv,eff × (We − Wi) [g/kg]  (0,834 = 1,2 × 2501 / 3600)",
                 substituted: "Qal = 0,834 × \(Fmt.n(qv, 1)) × (\(Fmt.n(ext.w * 1000, 2)) − \(Fmt.n(int.w * 1000, 2)))", result: "Qal = \(Fmt.n(qAirL, 0)) W"),
            Step(label: "Puissance à installer", formula: "P = (Qsensible + Qlatent) × (1 + marge)",
                 substituted: "P = (\(Fmt.n(sens, 0)) + \(Fmt.n(lat, 0))) × (1 + \(Fmt.n(marge, 2)))", result: "P = \(Fmt.n(tot, 0)) W"),
        ]
        r.notes = ["Humidité absolue extérieure \(Fmt.n(ext.w * 1000, 2)) g/kg, intérieure \(Fmt.n(int.w * 1000, 2)) g/kg (formules ASHRAE).",
                   "Ordres de grandeur : 60 à 100 W/m² en logement, 80 à 150 W/m² en bureau fortement vitré."]
        r.charts = [PsychroChart(title: "Diagramme de l'air humide — conditions de base", points: [
            PsychroPoint("Extérieur", t: te, w: ext.w * 1000), PsychroPoint("Intérieur", t: ti, w: int.w * 1000)],
            segments: [PsychroSegment(from: 0, to: 1, label: "air neuf à traiter")], comfort: true)]
        return r
    }
}

// MARK: - Déshumidification de piscine (VDI 2089)

struct VentPiscine: Calculator {
    let id = "vent.piscine"
    let title = "Déshumidification de piscine couverte"
    let category = Cat.ventilation
    let summary = "Débit d'eau évaporée d'un bassin couvert selon VDI 2089 et débit d'air neuf nécessaire pour maintenir l'humidité de la halle."
    let references = ["VDI 2089 Blatt 1 (2010) « Technique du bâtiment des piscines couvertes », § 6 (évaporation, coefficients β)",
                      "ASHRAE Handbook — HVAC Applications 2019, chap. 6 « Natatoriums »",
                      "Arrêté du 7 avril 1981 modifié (piscines recevant du public — hygiène)"]
    let limits = ["Formule d'évaporation VDI 2089 : mD = β / (RD × T) × (ps − pa) × A, T = moyenne eau/air en K",
                  "Coefficient β tabulé selon l'usage (VDI 2089 tableau 3)",
                  "Débit d'air neuf calculé sur l'humidité absolue extérieure de dimensionnement (VDI : 9 g/kg en été)",
                  "Hors condensation sur parois froides et hors apport des plages mouillées"]

    var fields: [Field] {[
        .number("a", "Surface du plan d'eau", unit: "m²", 50, min: 1, group: "Bassin"),
        .choice("usage", "Usage (coefficient β, VDI 2089)", [
            Choice("couvert", "Bassin couvert par une bâche (β = 0,7 m/h)"),
            Choice("repos", "Bassin au repos, inoccupé (β = 7 m/h)"),
            Choice("prive", "Bassin privé / hôtel (β = 21 m/h)"),
            Choice("public", "Bassin public, profondeur > 1,35 m (β = 28 m/h)"),
            Choice("loisir", "Bassin de loisirs, faible profondeur (β = 40 m/h)"),
            Choice("vagues", "Bassin à vagues / jeux d'eau (β = 50 m/h)")], "prive", group: "Bassin"),
        .number("tw", "Température de l'eau", unit: "°C", 28, min: 10, max: 40, group: "Bassin"),
        .number("ta", "Température de l'air de la halle", unit: "°C", 30, min: 10, max: 40, group: "Halle"),
        .number("hr", "Humidité relative de la halle", unit: "%", 50, min: 20, max: 90, group: "Halle"),
        .number("tx", "Température extérieure de dimensionnement", unit: "°C", 26, min: -20, max: 40, group: "Air extérieur"),
        .number("hrx", "Humidité relative extérieure", unit: "%", 43, min: 5, max: 100, group: "Air extérieur",
                help: "26 °C / 43 % ≈ 9 g/kg : valeur de dimensionnement d'été retenue par VDI 2089"),
    ]}

    private func beta(_ u: String) -> Double {
        switch u { case "couvert": return 0.7; case "repos": return 7; case "public": return 28; case "loisir": return 40; case "vagues": return 50; default: return 21 }
    }

    func compute(_ i: Inputs) -> CalcResult {
        let A = i.num("a"), tw = i.num("tw"), ta = i.num("ta"), hr = i.num("hr")
        guard A > 0 else { return .failure("La surface du plan d'eau doit être strictement positive.") }
        guard hr > 0, hr <= 100 else { return .failure("Humidité relative invalide.") }
        let p = 101_325.0
        let b = beta(i.str("usage"))
        let ps = pSat(tw)
        let air = EtatAir(t: ta, hr: hr, p: p)
        let ext = EtatAir(t: i.num("tx"), hr: min(100, max(1, i.num("hrx"))), p: p)
        let T = (tw + ta) / 2 + 273.15
        let dp = ps - air.pv
        guard dp > 0 else { return .failure("Pression de vapeur de l'air ≥ pression saturante à la surface de l'eau : pas d'évaporation (condensation sur le plan d'eau).") }
        let md = b / (461.52 * T) * dp * A   // kg/h (β en m/h, p en Pa)
        let dw = air.w - ext.w
        guard dw > 0.0002 else { return .failure("L'air extérieur est aussi humide que la halle : la déshumidification par air neuf est impossible, prévoir un déshumidificateur thermodynamique.") }
        let qm = md / dw
        let qv = qm * ext.v
        let pLat = md * 2430 / 3600   // kW, chaleur latente d'évaporation à ~28 °C ≈ 2430 kJ/kg

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Eau évaporée", value: Fmt.n(md, 2), unit: "kg/h", highlight: true),
            KeyResult(label: "Débit d'air neuf nécessaire", value: Fmt.n(qv, 0), unit: "m³/h", highlight: true),
            KeyResult(label: "Débit massique d'air sec", value: Fmt.n(qm, 0), unit: "kg/h"),
            KeyResult(label: "Taux d'évaporation", value: Fmt.n(md / A * 1000, 0), unit: "g/(h·m²)"),
            KeyResult(label: "Puissance latente d'évaporation", value: Fmt.n(pLat, 2), unit: "kW"),
            KeyResult(label: "Humidité absolue halle / extérieur", value: "\(Fmt.n(air.w * 1000, 2)) / \(Fmt.n(ext.w * 1000, 2))", unit: "g/kg"),
        ]
        r.checks = [
            checkLE("Humidité absolue de la halle (limite de lourdeur VDI 2089)", air.w * 1000, 14.3, unit: "g/kg", decimals: 2),
            checkGE("Air plus chaud que l'eau (Ta − Tw ≥ 2 K recommandé)", ta - tw, 2, unit: "K", decimals: 1),
            checkLE("Humidité relative de la halle", hr, 64, unit: "%", decimals: 0),
        ]
        r.steps = [
            Step(label: "Pression de vapeur saturante à la température de l'eau", formula: "ps = 610,94 × exp(17,625 Tw / (Tw + 243,04))",
                 substituted: "Tw = \(Fmt.n(tw, 1)) °C", result: "ps = \(Fmt.n(ps, 0)) Pa"),
            Step(label: "Pression partielle de vapeur dans la halle", formula: "pa = HR × pvs(Ta)",
                 substituted: "pa = \(Fmt.n(hr / 100, 2)) × \(Fmt.n(air.pvs, 0))", result: "pa = \(Fmt.n(air.pv, 0)) Pa"),
            Step(label: "Évaporation (VDI 2089)", formula: "mD = β / (RD × T) × (ps − pa) × A,  RD = 461,52 J/(kg·K)",
                 substituted: "mD = \(Fmt.n(b)) / (461,52 × \(Fmt.n(T, 2))) × (\(Fmt.n(ps, 0)) − \(Fmt.n(air.pv, 0))) × \(Fmt.n(A))",
                 result: "mD = \(Fmt.n(md, 2)) kg/h"),
            Step(label: "Débit d'air sec à renouveler", formula: "qm = mD / (Wi − We)",
                 substituted: "qm = \(Fmt.n(md, 2)) / (\(Fmt.n(air.w, 5)) − \(Fmt.n(ext.w, 5)))", result: "qm = \(Fmt.n(qm, 0)) kg/h"),
            Step(label: "Débit volumique d'air neuf", formula: "qv = qm × v_ext",
                 substituted: "qv = \(Fmt.n(qm, 0)) × \(Fmt.n(ext.v, 4))", result: "qv = \(Fmt.n(qv, 0)) m³/h"),
        ]
        r.notes = ["Point de rosée de la halle : \(Fmt.n(air.td, 1)) °C — les parois et vitrages doivent rester au-dessus (soufflage le long des baies).",
                   "Pendant les heures de fermeture, une bâche réduit l'évaporation d'environ 90 % (β = 0,7 au lieu de 7 m/h)."]
        r.charts = [PsychroChart(title: "Diagramme de l'air humide — halle de piscine", points: [
            PsychroPoint("Extérieur", t: ext.t, w: ext.w * 1000), PsychroPoint("Halle", t: air.t, w: air.w * 1000),
            PsychroPoint("Surface d'eau", t: tw, w: Psy.wSat(tw) * 1000)],
            segments: [PsychroSegment(from: 0, to: 1, label: "air neuf"), PsychroSegment(from: 2, to: 1, label: "évaporation", dashed: true)])]
        return r
    }
}

// MARK: - Chambre froide

private struct Denree { let id, nom: String; let cp1, cp2, lf, tc: Double }
// Propriétés thermiques moyennes (ASHRAE Handbook — Refrigeration 2018, chap. 19, tableau 3) :
// cp au-dessus / au-dessous de la congélation (kJ/(kg·K)), chaleur latente de congélation (kJ/kg), T de congélation commençante (°C)
private let denrees: [Denree] = [
    Denree(id: "boeuf", nom: "Viande de bœuf", cp1: 3.08, cp2: 1.67, lf: 233, tc: -1.7),
    Denree(id: "porc", nom: "Viande de porc", cp1: 2.85, cp2: 1.59, lf: 210, tc: -2.2),
    Denree(id: "volaille", nom: "Volaille", cp1: 3.32, cp2: 1.77, lf: 247, tc: -2.8),
    Denree(id: "poisson", nom: "Poisson", cp1: 3.60, cp2: 1.89, lf: 266, tc: -2.2),
    Denree(id: "legumes", nom: "Fruits et légumes", cp1: 3.85, cp2: 1.95, lf: 300, tc: -1.0),
    Denree(id: "lait", nom: "Produits laitiers (lait)", cp1: 3.93, cp2: 2.02, lf: 290, tc: -0.6),
    Denree(id: "boissons", nom: "Boissons", cp1: 4.00, cp2: 2.00, lf: 315, tc: -1.0)]

struct VentChambreFroide: Calculator {
    let id = "vent.chambre-froide"
    let title = "Puissance frigorifique d'une chambre froide"
    let category = Cat.ventilation
    let summary = "Bilan journalier d'une chambre froide positive ou négative : parois, refroidissement et congélation des denrées, renouvellement d'air, éclairage, personnel, puis puissance selon le temps de marche."
    let references = ["ASHRAE Handbook — Refrigeration 2018, chap. 24 « Refrigerated-Facility Loads » (éq. 1 à 9, tableau 1)",
                      "ASHRAE Handbook — Refrigeration 2018, chap. 19 (propriétés thermiques des denrées)",
                      "NF EN 378-1 à 4 (systèmes frigorifiques — sécurité)",
                      "Règlement (CE) 853/2004 (températures de conservation des denrées d'origine animale)"]
    let limits = ["Chaleur de respiration des fruits et légumes, dégivrage et moteurs des ventilateurs d'évaporateur couverts par la marge",
                  "Renouvellement d'air saisi en nombre de volumes par jour (ouvertures de porte, ASHRAE tableau 1 pour un usage moyen)",
                  "Dégagement des personnes : q = 272 − 6 × Ti (W), ASHRAE chap. 24 éq. 9"]

    var fields: [Field] {[
        .number("l", "Longueur intérieure", unit: "m", 3, min: 0.5, group: "Chambre"),
        .number("w", "Largeur intérieure", unit: "m", 3, min: 0.5, group: "Chambre"),
        .number("h", "Hauteur intérieure", unit: "m", 2.5, min: 1, group: "Chambre"),
        .number("u", "U des panneaux (murs, plafond, sol)", unit: "W/(m²·K)", 0.35, min: 0.05, max: 3, step: 0.01, group: "Chambre",
                help: "Panneau PU 60 mm ≈ 0,37 ; 80 mm ≈ 0,28 ; 100 mm ≈ 0,22 ; 150 mm ≈ 0,15"),
        .number("ti", "Température de la chambre", unit: "°C", 2, min: -40, max: 15, group: "Températures"),
        .number("hri", "Humidité relative intérieure", unit: "%", 90, min: 30, max: 100, group: "Températures"),
        .number("te", "Température ambiante autour de la chambre", unit: "°C", 25, min: -10, max: 50, group: "Températures"),
        .number("hre", "Humidité relative ambiante", unit: "%", 60, min: 10, max: 100, group: "Températures"),
        .choice("prod", "Denrée", denrees.map { Choice($0.id, $0.nom) }, "boeuf", group: "Denrées"),
        .number("m", "Masse entrante par jour", unit: "kg/j", 500, min: 0, group: "Denrées"),
        .number("tp", "Température d'entrée des denrées", unit: "°C", 10, min: -40, max: 60, group: "Denrées"),
        .number("tref", "Durée de refroidissement", unit: "h", 24, min: 1, max: 48, group: "Denrées"),
        .number("n", "Renouvellements d'air", unit: "vol/j", 20, min: 0, max: 200, group: "Exploitation",
                help: "ASHRAE : ≈ 23 vol/j pour 20 m³, 13 pour 50 m³, 9 pour 100 m³ (chambres positives, usage moyen)"),
        .number("pecl", "Éclairage", unit: "W", 100, min: 0, group: "Exploitation"),
        .number("hecl", "Durée d'éclairage", unit: "h/j", 4, min: 0, max: 24, group: "Exploitation"),
        .number("np", "Personnes", unit: "", 1, min: 0, step: 1, group: "Exploitation"),
        .number("hp", "Présence par personne", unit: "h/j", 2, min: 0, max: 24, group: "Exploitation"),
        .number("marche", "Temps de marche du groupe", unit: "h/j", 16, min: 4, max: 24, group: "Résultat",
                help: "Usuel : 16 h en positif (dégivrage naturel), 18 à 20 h en négatif"),
        .number("marge", "Marge (dégivrage, ventilateurs, respiration)", unit: "%", 10, min: 0, max: 50, group: "Résultat"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let L = i.num("l"), W = i.num("w"), H = i.num("h")
        guard L > 0, W > 0, H > 0 else { return .failure("Dimensions de la chambre invalides.") }
        let ti = i.num("ti"), te = i.num("te")
        guard te > ti else { return .failure("La température ambiante doit être supérieure à celle de la chambre.") }
        let marche = i.num("marche"), tref = i.num("tref")
        guard marche > 0, tref > 0 else { return .failure("Temps de marche et durée de refroidissement doivent être positifs.") }
        guard let d = denrees.first(where: { $0.id == i.str("prod") }) ?? denrees.first else { return .failure("Denrée inconnue.") }
        let V = L * W * H
        let S = 2 * (L * W + L * H + W * H)
        // 1. Parois (kWh/j)
        let qPar = i.num("u") * S * (te - ti) * 24 / 1000
        // 2. Denrées (kJ/j)
        let m = max(0, i.num("m")), tp = i.num("tp")
        var qProdKJ = 0.0, txtProd = ""
        if tp <= ti {
            qProdKJ = 0; txtProd = "Denrées entrant à la température de stockage : pas de charge"
        } else if ti >= d.tc {
            qProdKJ = m * d.cp1 * (tp - ti)
            txtProd = "Q = m × cp1 × (Tp − Ti) = \(Fmt.n(m)) × \(Fmt.n(d.cp1)) × \(Fmt.n(tp - ti))"
        } else {
            let part1 = tp > d.tc ? m * d.cp1 * (tp - d.tc) : 0
            let part2 = tp > d.tc ? m * d.lf : 0
            let part3 = m * d.cp2 * (min(tp, d.tc) - ti)
            qProdKJ = part1 + part2 + part3
            txtProd = "Q = m × [cp1 (Tp − Tc) + Lf + cp2 (Tc − Ti)] = \(Fmt.n(m)) × [\(Fmt.n(d.cp1)) × \(Fmt.n(max(0, tp - d.tc))) + \(Fmt.n(tp > d.tc ? d.lf : 0, 0)) + \(Fmt.n(d.cp2)) × \(Fmt.n(min(tp, d.tc) - ti))]"
        }
        let qProd = qProdKJ / 3600 * 24 / tref   // kWh/j ramené à 24 h si refroidissement plus court
        // 3. Renouvellement d'air
        let p = 101_325.0
        let ext = EtatAir(t: te, hr: min(100, max(1, i.num("hre"))), p: p)
        let int = EtatAir(t: ti, hr: min(100, max(1, i.num("hri"))), p: p)
        let dh = max(0, ext.h - int.h)
        let qAir = V * max(0, i.num("n")) * int.rho * dh / 3600
        // 4. Éclairage, personnes
        let qEcl = i.num("pecl") * i.num("hecl") / 1000
        let qPers1 = 272 - 6 * ti
        let qPers = max(0, i.num("np")) * qPers1 * i.num("hp") / 1000
        let total = qPar + qProd + qAir + qEcl + qPers
        let marge = max(0, i.num("marge")) / 100
        let totM = total * (1 + marge)
        let P = totM / marche

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Puissance frigorifique à installer", value: Fmt.n(P, 2), unit: "kW", highlight: true),
            KeyResult(label: "Besoin journalier (marge comprise)", value: Fmt.n(totM, 1), unit: "kWh/j"),
            KeyResult(label: "Volume de la chambre", value: Fmt.n(V, 1), unit: "m³"),
            KeyResult(label: "Surface des parois", value: Fmt.n(S, 1), unit: "m²"),
            KeyResult(label: "Ratio volumique", value: Fmt.n(P * 1000 / V, 0), unit: "W/m³"),
        ]
        let rows: [[String]] = [["Parois", Fmt.u(qPar, "kWh/j", 2), Fmt.pct(100 * qPar / max(total, 1e-9))],
                                ["Denrées (\(d.nom))", Fmt.u(qProd, "kWh/j", 2), Fmt.pct(100 * qProd / max(total, 1e-9))],
                                ["Renouvellement d'air", Fmt.u(qAir, "kWh/j", 2), Fmt.pct(100 * qAir / max(total, 1e-9))],
                                ["Éclairage", Fmt.u(qEcl, "kWh/j", 2), Fmt.pct(100 * qEcl / max(total, 1e-9))],
                                ["Personnel", Fmt.u(qPers, "kWh/j", 2), Fmt.pct(100 * qPers / max(total, 1e-9))],
                                ["Total hors marge", Fmt.u(total, "kWh/j", 2), "100 %"]]
        r.tables = [ResultTable(title: "Bilan journalier", headers: ["Poste", "Énergie", "Part"], rows: rows, highlightRow: rows.count - 1)]
        r.steps = [
            Step(label: "Parois", formula: "Qp = U × S × (Te − Ti) × 24",
                 substituted: "Qp = \(Fmt.n(i.num("u"))) × \(Fmt.n(S, 1)) × \(Fmt.n(te - ti)) × 24 / 1000", result: "Qp = \(Fmt.n(qPar, 2)) kWh/j"),
            Step(label: "Denrées (\(d.nom) : cp1 \(Fmt.n(d.cp1)), cp2 \(Fmt.n(d.cp2)) kJ/(kg·K), Lf \(Fmt.n(d.lf, 0)) kJ/kg, Tc \(Fmt.n(d.tc, 1)) °C)",
                 formula: "Qd = Q / 3600 × 24 / t_refroidissement", substituted: txtProd + " = \(Fmt.n(qProdKJ, 0)) kJ",
                 result: "Qd = \(Fmt.n(qProd, 2)) kWh/j"),
            Step(label: "Renouvellement d'air", formula: "Qa = V × n × ρi × (he − hi) / 3600",
                 substituted: "Qa = \(Fmt.n(V, 1)) × \(Fmt.n(i.num("n"))) × \(Fmt.n(int.rho, 3)) × (\(Fmt.n(ext.h, 1)) − \(Fmt.n(int.h, 1))) / 3600",
                 result: "Qa = \(Fmt.n(qAir, 2)) kWh/j"),
            Step(label: "Éclairage", formula: "Qe = P × t", substituted: "Qe = \(Fmt.n(i.num("pecl"))) × \(Fmt.n(i.num("hecl"))) / 1000", result: "Qe = \(Fmt.n(qEcl, 2)) kWh/j"),
            Step(label: "Personnel (ASHRAE)", formula: "Qpers = n × (272 − 6 Ti) × t",
                 substituted: "Qpers = \(Fmt.n(i.num("np"), 0)) × \(Fmt.n(qPers1, 0)) × \(Fmt.n(i.num("hp"))) / 1000", result: "Qpers = \(Fmt.n(qPers, 2)) kWh/j"),
            Step(label: "Puissance selon le temps de marche", formula: "P = ΣQ × (1 + marge) / t_marche",
                 substituted: "P = \(Fmt.n(total, 2)) × (1 + \(Fmt.n(marge, 2))) / \(Fmt.n(marche))", result: "P = \(Fmt.n(P, 2)) kW"),
        ]
        if ti < 0 && marche > 20 {
            r.checks.append(Check(label: "Temps de marche en froid négatif", computed: Fmt.u(marche, "h/j", 0), limit: "≤ 20 h/j (dégivrage)", status: .warning))
        }
        if ti >= 0 && marche > 18 {
            r.checks.append(Check(label: "Temps de marche en froid positif", computed: Fmt.u(marche, "h/j", 0), limit: "≤ 18 h/j (dégivrage naturel)", status: .warning))
        }
        r.notes = ["Enthalpie de l'air ambiant \(Fmt.n(ext.h, 1)) kJ/kg, de la chambre \(Fmt.n(int.h, 1)) kJ/kg (formules ASHRAE).",
                   "Températures réglementaires usuelles : viandes ≤ +7 °C (carcasses), volailles ≤ +4 °C, produits surgelés ≤ −18 °C."]
        return r
    }
}

// MARK: - Batterie froide (méthode ADP / facteur de bypass)

struct VentBatterieFroide: Calculator {
    let id = "vent.batterie-froide"
    let title = "Batterie froide (puissance frigorifique)"
    let category = Cat.ventilation
    let summary = "Puissance frigorifique d'une batterie froide de CTA par bilan enthalpique, part sensible et latente, condensats, par la méthode ADP / facteur de bypass."
    let references = ["ASHRAE Handbook — Fundamentals, chap. 1 « Psychrometrics » (enthalpie de l'air humide)",
                      "ASHRAE Handbook — HVAC Systems and Equipment, chap. « Air-Cooling and Dehumidifying Coils » (ADP, bypass factor)"]
    let limits = ["Sortie de batterie sur la droite entrée → ADP (point de rosée apparent de la batterie) : modèle simplifié",
                  "Facteur de bypass usuel 0,05 à 0,20 selon le nombre de rangs ; ADP usuel 7 à 12 °C en eau glacée 6/12 °C",
                  "Si l'ADP dépasse le point de rosée de l'air entrant, la batterie travaille en régime sec (pas de condensats)"]

    var fields: [Field] {[
        .number("qv", "Débit d'air", unit: "m³/h", 1000, min: 1, step: 100, group: "Air entrant"),
        .number("t1", "Température d'entrée", unit: "°C", 32, min: 0, max: 60, step: 0.5, group: "Air entrant"),
        .number("hr1", "Humidité relative d'entrée", unit: "%", 40, min: 1, max: 100, step: 1, group: "Air entrant"),
        .number("adp", "Point de rosée apparent ADP", unit: "°C", 10, min: -5, max: 25, step: 0.5, group: "Batterie"),
        .number("bf", "Facteur de bypass BF", unit: "", 0.15, min: 0, max: 0.9, step: 0.01, group: "Batterie"),
        .number("z", "Altitude", unit: "m", 0, min: -400, max: 4000, step: 50, group: "Batterie"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let qv = i.num("qv"), t1 = i.num("t1"), hr1 = i.num("hr1"), adp = i.num("adp"), bf = i.num("bf")
        let p = pAtm(i.num("z"))
        guard qv > 0, hr1 > 0, hr1 <= 100, bf >= 0, bf < 1 else { return .failure("Débit positif, HR entre 1 et 100 % et BF entre 0 et 1.") }
        guard adp < t1 else { return .failure("L'ADP doit être inférieur à la température d'entrée.") }
        let w1 = Psy.w(t: t1, hr: hr1, p: p), wAdp = Psy.wSat(adp, p: p)
        let sec = wAdp >= w1
        let t2 = adp + bf * (t1 - adp)
        let w2 = sec ? w1 : wAdp + bf * (w1 - wAdp)
        let h1 = Psy.h(t: t1, w: w1), h2 = Psy.h(t: t2, w: w2), hX = Psy.h(t: t1, w: w2)
        let qm = qv / Psy.v(t: t1, w: w1, p: p)          // kg as / h
        let P = qm * (h1 - h2) / 3600, Ps = qm * (hX - h2) / 3600, Pl = P - Ps
        let cond = qm * (w1 - w2)
        let hr2 = Psy.hr(t: t2, w: w2, p: p)
        let td1 = Psy.tRosee(w: w1, p: p)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Puissance frigorifique totale", value: Fmt.n(P, 2), unit: "kW", highlight: true),
            KeyResult(label: "Puissance sensible", value: Fmt.n(Ps, 2), unit: "kW"),
            KeyResult(label: "Puissance latente", value: Fmt.n(Pl, 2), unit: "kW"),
            KeyResult(label: "Température de soufflage", value: Fmt.n(t2, 1), unit: "°C"),
            KeyResult(label: "HR au soufflage", value: Fmt.n(hr2, 0), unit: "%"),
            KeyResult(label: "Débit de condensats", value: Fmt.n(cond, 2), unit: "kg/h"),
            KeyResult(label: "Facteur de chaleur sensible SHR", value: Fmt.n(P > 0 ? Ps / P : 1, 2)),
        ]
        r.checks = [
            Check(label: "Régime de la batterie", computed: sec ? "sec" : "humide (déshumidification)",
                  limit: "ADP < rosée entrée (\(Fmt.n(td1, 1)) °C)", status: sec ? .warning : .ok),
            checkLE("HR au soufflage (risque de gouttelettes)", hr2, 95, unit: "%", decimals: 0),
        ]
        r.steps = [
            Step(label: "État d'entrée", formula: "W1 = 0,621945 pv / (p − pv) ; h1 = 1,006 T + W (2501 + 1,86 T)",
                 substituted: "T1 = \(Fmt.n(t1, 1)) °C ; HR1 = \(Fmt.n(hr1, 0)) %", result: "W1 = \(Fmt.n(w1 * 1000, 2)) g/kg ; h1 = \(Fmt.n(h1, 2)) kJ/kg"),
            Step(label: "Sortie de batterie", formula: "T2 = ADP + BF (T1 − ADP) ; W2 = WADP + BF (W1 − WADP)",
                 substituted: "ADP = \(Fmt.n(adp, 1)) °C (WADP = \(Fmt.n(wAdp * 1000, 2)) g/kg) ; BF = \(Fmt.n(bf, 2))",
                 result: "T2 = \(Fmt.n(t2, 2)) °C ; W2 = \(Fmt.n(w2 * 1000, 2)) g/kg ; h2 = \(Fmt.n(h2, 2)) kJ/kg"),
            Step(label: "Débit massique d'air sec", formula: "qm = qv / v1", substituted: "v1 = \(Fmt.n(Psy.v(t: t1, w: w1, p: p), 4)) m³/kg", result: "qm = \(Fmt.n(qm, 0)) kg/h"),
            Step(label: "Puissance frigorifique", formula: "P = qm (h1 − h2) / 3 600",
                 substituted: "P = \(Fmt.n(qm, 0)) × (\(Fmt.n(h1, 2)) − \(Fmt.n(h2, 2))) / 3 600", result: "P = \(Fmt.n(P, 2)) kW"),
            Step(label: "Condensats", formula: "qcond = qm (W1 − W2)", substituted: "", result: "qcond = \(Fmt.n(cond, 2)) kg/h"),
        ]
        r.charts = [PsychroChart(title: "Diagramme de l'air humide — refroidissement et déshumidification", points: [
            PsychroPoint("Entrée", t: t1, w: w1 * 1000), PsychroPoint("Soufflage", t: t2, w: w2 * 1000), PsychroPoint("ADP", t: adp, w: wAdp * 1000)],
            segments: [PsychroSegment(from: 0, to: 1, label: "batterie froide"), PsychroSegment(from: 1, to: 2, dashed: true)], pressure: p)]
        r.notes = ["Évacuer les condensats par un siphon adapté à la dépression du caisson.",
                   "Puissance à majorer de 5 à 10 % pour l'encrassement et l'échauffement du ventilateur placé après la batterie."]
        return r
    }
}

// MARK: - Évolutions de l'air humide (traitements enchaînés)

struct VentEvolutions: Calculator {
    let id = "vent.evolutions-air"
    let title = "Évolutions de l'air humide (traitement d'air)"
    let category = Cat.ventilation
    let summary = "Enchaîne jusqu'à trois traitements d'air (mélange, chauffage, refroidissement, humidification adiabatique ou vapeur) et les trace sur le diagramme de l'air humide, avec la puissance de chaque étape."
    let references = ["ASHRAE Handbook — Fundamentals, chap. 1 « Psychrometrics » (mélange adiabatique, humidification, refroidissement)",
                      "Diagramme de Carrier (température sèche / humidité absolue)"]
    let limits = ["Humidification adiabatique à enthalpie constante ; humidification vapeur à température constante (vapeur saturée à 100 °C)",
                  "Refroidissement sur la droite vers l'ADP (régime sec si l'ADP dépasse le point de rosée)",
                  "Pertes et apports des ventilateurs non pris en compte"]

    private static let types = [Choice("aucun", "Aucune"), Choice("melange", "Mélange avec l'air B (part de B en %)"),
                                Choice("chauffage", "Chauffage jusqu'à T (°C)"), Choice("refroid", "Refroidissement jusqu'à T (°C), vers l'ADP"),
                                Choice("adiab", "Humidification adiabatique jusqu'à HR (%)"), Choice("vapeur", "Humidification vapeur jusqu'à HR (%)")]
    private static let defs: [(String, Double)] = [("melange", 60), ("chauffage", 25), ("adiab", 40)]

    var fields: [Field] {
        var f: [Field] = [
            .number("qv", "Débit d'air", unit: "m³/h", 2000, min: 1, step: 100, group: "Air de départ A"),
            .number("ta", "Température sèche", unit: "°C", 5, min: -30, max: 60, step: 0.5, group: "Air de départ A"),
            .number("hra", "Humidité relative", unit: "%", 80, min: 1, max: 100, step: 1, group: "Air de départ A"),
            .number("tb", "Température de l'air B (repris)", unit: "°C", 20, min: -30, max: 60, step: 0.5, group: "Air B (pour un mélange)"),
            .number("hrb", "Humidité relative de l'air B", unit: "%", 50, min: 1, max: 100, step: 1, group: "Air B (pour un mélange)"),
            .number("adp", "ADP de la batterie froide", unit: "°C", 10, min: -5, max: 25, step: 0.5, group: "Air B (pour un mélange)"),
        ]
        for k in 1...3 {
            f.append(.choice("type\(k)", "Évolution \(k)", Self.types, Self.defs[k - 1].0, group: "Évolution \(k)"))
            f.append(.number("val\(k)", "Valeur cible \(k)", unit: "", Self.defs[k - 1].1, step: 1, group: "Évolution \(k)",
                             help: "Mélange : % d'air B ; chauffage / refroidissement : °C ; humidification : HR en %"))
        }
        return f
    }

    func compute(_ i: Inputs) -> CalcResult {
        let p = 101_325.0
        let qv = i.num("qv")
        guard qv > 0 else { return .failure("Le débit d'air doit être positif.") }
        var t = i.num("ta"), w = Psy.w(t: t, hr: i.num("hra"), p: p)
        let qm = qv / Psy.v(t: t, w: w, p: p)
        var pts = [PsychroPoint("A", t: t, w: w * 1000)]
        var segs: [PsychroSegment] = []
        var steps: [Step] = [], rows: [[String]] = []
        var letter: UInt8 = 66   // « B » est l'air de mélange ; points suivants : C, D, E
        let wB = Psy.w(t: i.num("tb"), hr: i.num("hrb"), p: p), tB = i.num("tb")
        var bAjoute = false
        var pChaud = 0.0, pFroid = 0.0, eau = 0.0

        for k in 1...3 {
            let type = i.str("type\(k)"), v = i.num("val\(k)")
            if type == "aucun" { continue }
            let h0 = Psy.h(t: t, w: w), w0 = w
            var nom = ""
            switch type {
            case "melange":
                guard v >= 0, v <= 100 else { return .failure("Évolution \(k) : la part d'air B doit être comprise entre 0 et 100 %.") }
                let x = v / 100, hB = Psy.h(t: tB, w: wB)
                w = (1 - x) * w + x * wB
                t = Psy.t(h: (1 - x) * h0 + x * hB, w: w)
                nom = "Mélange avec \(Fmt.n(v, 0)) % d'air B"
                if !bAjoute { pts.append(PsychroPoint("B", t: tB, w: wB * 1000)); bAjoute = true }
            case "chauffage":
                guard v > t else { return .failure("Évolution \(k) : la température de chauffage doit dépasser \(Fmt.n(t, 1)) °C.") }
                t = v; nom = "Chauffage à \(Fmt.n(v, 1)) °C"
            case "refroid":
                let adp = i.num("adp"), wA = Psy.wSat(adp, p: p)
                guard v < t, v > adp else { return .failure("Évolution \(k) : la température visée doit être comprise entre l'ADP (\(Fmt.n(adp, 1)) °C) et \(Fmt.n(t, 1)) °C.") }
                let s = (t - v) / (t - adp)
                if wA < w { w -= s * (w - wA) }
                t = v; nom = "Refroidissement à \(Fmt.n(v, 1)) °C (ADP \(Fmt.n(adp, 1)) °C)"
            case "adiab":
                let hrNow = Psy.hr(t: t, w: w, p: p)
                guard v > hrNow, v <= 100 else { return .failure("Évolution \(k) : l'HR visée doit être comprise entre \(Fmt.n(hrNow, 0)) et 100 %.") }
                var lo = Psy.tSatH(h0, p: p), hi = t
                for _ in 0..<60 {
                    let m = (lo + hi) / 2
                    let wm = (h0 - 1.006 * m) / (2501 + 1.86 * m)
                    if Psy.hr(t: m, w: wm, p: p) > v { lo = m } else { hi = m }
                }
                t = (lo + hi) / 2; w = (h0 - 1.006 * t) / (2501 + 1.86 * t)
                nom = "Humidification adiabatique à \(Fmt.n(v, 0)) % HR"
            case "vapeur":
                let hrNow = Psy.hr(t: t, w: w, p: p)
                guard v > hrNow, v <= 100 else { return .failure("Évolution \(k) : l'HR visée doit être comprise entre \(Fmt.n(hrNow, 0)) et 100 %.") }
                w = Psy.w(t: t, hr: v, p: p); nom = "Humidification vapeur à \(Fmt.n(v, 0)) % HR"
            default: continue
            }
            let h1 = type == "vapeur" ? h0 + (w - w0) * 2676 : Psy.h(t: t, w: w)
            let P = type == "melange" ? 0 : qm * (h1 - h0) / 3600
            let court: String = ["melange": "Mélange \(Fmt.n(v, 0)) % B", "chauffage": "Chauffage", "refroid": "Refroidissement",
                                 "adiab": "Humid. adiabatique", "vapeur": "Humid. vapeur"][type] ?? type
            if type == "chauffage" || type == "vapeur" { pChaud += P }
            if type == "refroid" { pFroid += -P }
            eau += qm * (w - w0)
            letter += 1
            let lab = String(UnicodeScalar(letter))
            let from = pts.count - 1 - (type == "melange" && bAjoute && pts.last?.label == "B" ? 1 : 0)
            pts.append(PsychroPoint(lab, t: t, w: w * 1000))
            segs.append(PsychroSegment(from: from, to: pts.count - 1, label: "\(k)"))
            if type == "melange" { segs.append(PsychroSegment(from: pts.firstIndex { $0.label == "B" } ?? 0, to: pts.count - 1, dashed: true)) }
            steps.append(Step(label: "Évolution \(k) : \(nom)", formula: type == "melange" ? "W = (1 − x) WA + x WB ; h = (1 − x) hA + x hB" : "P = qm × Δh / 3 600",
                              substituted: "h : \(Fmt.n(h0, 2)) → \(Fmt.n(h1, 2)) kJ/kg ; W : \(Fmt.n(w0 * 1000, 2)) → \(Fmt.n(w * 1000, 2)) g/kg",
                              result: "\(lab) : \(Fmt.n(t, 1)) °C, \(Fmt.n(Psy.hr(t: t, w: w, p: p), 0)) % HR ; P = \(Fmt.n(P, 2)) kW"))
            rows.append(["\(k). \(court)", "\(lab) : \(Fmt.n(t, 1)) °C / \(Fmt.n(Psy.hr(t: t, w: w, p: p), 0)) %", Fmt.n(w * 1000, 2), Fmt.u(P, "kW", 2)])
        }
        guard !rows.isEmpty else { return .failure("Choisir au moins une évolution.") }
        let hrF = Psy.hr(t: t, w: w, p: p)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "État final", value: "\(Fmt.n(t, 1)) °C / \(Fmt.n(min(hrF, 100), 0)) %", highlight: true),
            KeyResult(label: "Puissance de chauffage", value: Fmt.n(pChaud, 2), unit: "kW"),
            KeyResult(label: "Puissance frigorifique", value: Fmt.n(pFroid, 2), unit: "kW"),
            KeyResult(label: "Eau ajoutée (+) / condensée (−)", value: Fmt.n(eau, 2), unit: "kg/h"),
            KeyResult(label: "Débit massique d'air sec", value: Fmt.n(qm, 0), unit: "kg/h"),
        ]
        r.checks = [checkLE("HR finale (pas de brouillard)", hrF, 100, unit: "%", decimals: 0, warnAbove: 0.95)]
        r.steps = steps
        r.tables = [ResultTable(title: "Enchaînement des évolutions", headers: ["Évolution", "Point obtenu", "W (g/kg)", "Puissance"], rows: rows)]
        r.charts = [PsychroChart(title: "Diagramme de l'air humide — évolutions", points: pts, segments: segs, pressure: p, comfort: true)]
        return r
    }
}
