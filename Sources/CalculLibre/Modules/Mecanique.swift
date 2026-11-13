import Foundation

enum MecaniqueModules {
    static let all: [any Calculator] = [DebitOrifice(), AjustementISO(), Circlips(), FlambageEuler(), ClavetteParallele()]
}

// MARK: - Débit d'orifice

struct DebitOrifice: Calculator {
    let id = "meca.debit-orifice"
    let title = "Débit d'un orifice"
    let category = Cat.mecanique
    let summary = "Débit volumique et massique traversant un orifice ou un diaphragme sous une différence de pression donnée."
    let references = [
        "Relation de Bernoulli avec coefficient de décharge : Q = Cd · A · √(2 ΔP / ρ)",
        "NF EN ISO 5167-2 (diaphragmes : coefficient de décharge, facteur d'approche 1/√(1 − β⁴))",
    ]
    let limits = [
        "Fluide incompressible (liquides, ou gaz avec ΔP/P < 5 %)",
        "Cd constant saisi : 0,61 pour un orifice en mince paroi à arête vive, 0,8 à 0,98 pour un ajutage ou une tuyère",
        "Écoulement turbulent établi (Re > 10 000) ; pas de cavitation",
    ]

    var fields: [Field] {[
        .number("d", "Diamètre de l'orifice d", unit: "mm", 10, min: 0.1, max: 2000, step: 0.5, group: "Orifice"),
        .number("cd", "Coefficient de décharge Cd", unit: "", 0.61, min: 0.1, max: 1, step: 0.01, group: "Orifice",
                help: "0,61 arête vive ; 0,82 ajutage cylindrique ; 0,95 à 0,98 tuyère profilée"),
        .number("D", "Diamètre de la conduite amont (0 = réservoir)", unit: "mm", 0, min: 0, max: 5000, step: 1, group: "Orifice"),
        .number("dp", "Différence de pression ΔP", unit: "bar", 1, min: 0.0001, max: 1000, step: 0.1, group: "Fluide"),
        .number("rho", "Masse volumique ρ", unit: "kg/m³", 1000, min: 0.01, max: 20000, step: 1, group: "Fluide",
                help: "Eau 1000 ; fioul 850 ; air à 20 °C 1,2"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let d = i.num("d") / 1000, D = i.num("D") / 1000
        let cd = i.num("cd"), dp = i.num("dp") * 1e5, rho = i.num("rho")
        guard d > 0, cd > 0, dp > 0, rho > 0 else { return .failure("Diamètre, Cd, ΔP et masse volumique doivent être positifs.") }
        if D > 0 && D <= d { return .failure("Le diamètre de conduite doit être supérieur à celui de l'orifice.") }
        let A = .pi * d * d / 4
        let beta = D > 0 ? d / D : 0
        let E = 1 / (1 - pow(beta, 4)).squareRoot()
        let vth = (2 * dp / rho).squareRoot()
        let Q = cd * E * A * vth
        let m = Q * rho

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Débit volumique Q", value: Fmt.n(Q * 3600, 3), unit: "m³/h", highlight: true),
            KeyResult(label: "Débit", value: Fmt.n(Q * 1000 * 60, 2), unit: "L/min"),
            KeyResult(label: "Débit massique", value: Fmt.n(m * 3600, 1), unit: "kg/h"),
            KeyResult(label: "Vitesse théorique au col", value: Fmt.n(vth, 2), unit: "m/s"),
            KeyResult(label: "Section de l'orifice", value: Fmt.n(A * 1e6, 2), unit: "mm²"),
        ]
        if D > 0 {
            r.keyResults.append(KeyResult(label: "Rapport β = d/D", value: Fmt.n(beta, 3), unit: ""))
            r.checks = [checkLE("Rapport des diamètres β (domaine ISO 5167-2)", beta, 0.75, unit: "", decimals: 3)]
        }
        r.steps = [
            Step(label: "Section de l'orifice", formula: "A = π d² / 4",
                 substituted: "A = π × \(Fmt.n(d, 4))² / 4", result: "A = \(Fmt.n(A * 1e6, 2)) mm²"),
            Step(label: "Vitesse théorique (Bernoulli)", formula: "v = √(2 ΔP / ρ)",
                 substituted: "v = √(2 × \(Fmt.n(dp, 0)) / \(Fmt.n(rho)))", result: "v = \(Fmt.n(vth, 2)) m/s"),
            Step(label: "Facteur de vitesse d'approche", formula: "E = 1 / √(1 − β⁴)",
                 substituted: D > 0 ? "E = 1 / √(1 − \(Fmt.n(beta, 3))⁴)" : "réservoir : β = 0",
                 result: "E = \(Fmt.n(E, 4))"),
            Step(label: "Débit", formula: "Q = Cd × E × A × v",
                 substituted: "Q = \(Fmt.n(cd, 2)) × \(Fmt.n(E, 4)) × \(Fmt.n(A, 8)) × \(Fmt.n(vth, 2))",
                 result: "Q = \(Fmt.n(Q * 1000, 3)) L/s = \(Fmt.n(Q * 3600, 3)) m³/h"),
        ]
        r.tables = [ResultTable(title: "Débit selon ΔP (même orifice)", headers: ["ΔP", "Q (m³/h)", "Q (L/min)"],
                                rows: [0.1, 0.25, 0.5, 1, 2, 3, 5, 10].map { b in
                                    let q = cd * E * A * (2 * b * 1e5 / rho).squareRoot()
                                    return [Fmt.u(b, "bar"), Fmt.n(q * 3600, 3), Fmt.n(q * 60000, 1)]
                                }, highlightRow: nil)]
        r.notes = ["Le débit varie comme la racine carrée de ΔP : doubler la pression ne multiplie le débit que par 1,41.",
                   "Pour un gaz avec une forte détente, appliquer le facteur de détente ε de l'ISO 5167-2 (non pris en compte)."]
        return r
    }
}

// MARK: - Ajustements ISO 286

/// Paliers de diamètres nominaux ISO 286-1 (sous-paliers nécessaires pour l'écart s au-delà de 50 mm).
/// Colonnes : borne sup (mm), IT6, IT7, IT8, IT9 (µm), es(f), es(g), ei(k), ei(m), ei(n), ei(p), ei(s) (µm)
/// Source : ISO 286-1:2010 tableaux 1 (IT), 2 et 3 (écarts fondamentaux) ; ei(k) valable pour IT4 à IT7.
private struct PalierISO {
    let lo: Double, hi: Double
    let it6: Double, it7: Double, it8: Double, it9: Double
    let f: Double, g: Double, k: Double, m: Double, n: Double, p: Double, s: Double
}

private let paliersISO: [PalierISO] = [
    PalierISO(lo: 0,   hi: 3,   it6: 6,  it7: 10, it8: 14, it9: 25,  f: -6,  g: -2,  k: 0, m: 2,  n: 4,  p: 6,  s: 14),
    PalierISO(lo: 3,   hi: 6,   it6: 8,  it7: 12, it8: 18, it9: 30,  f: -10, g: -4,  k: 1, m: 4,  n: 8,  p: 12, s: 19),
    PalierISO(lo: 6,   hi: 10,  it6: 9,  it7: 15, it8: 22, it9: 36,  f: -13, g: -5,  k: 1, m: 6,  n: 10, p: 15, s: 23),
    PalierISO(lo: 10,  hi: 18,  it6: 11, it7: 18, it8: 27, it9: 43,  f: -16, g: -6,  k: 1, m: 7,  n: 12, p: 18, s: 28),
    PalierISO(lo: 18,  hi: 30,  it6: 13, it7: 21, it8: 33, it9: 52,  f: -20, g: -7,  k: 2, m: 8,  n: 15, p: 22, s: 35),
    PalierISO(lo: 30,  hi: 50,  it6: 16, it7: 25, it8: 39, it9: 62,  f: -25, g: -9,  k: 2, m: 9,  n: 17, p: 26, s: 43),
    PalierISO(lo: 50,  hi: 65,  it6: 19, it7: 30, it8: 46, it9: 74,  f: -30, g: -10, k: 2, m: 11, n: 20, p: 32, s: 53),
    PalierISO(lo: 65,  hi: 80,  it6: 19, it7: 30, it8: 46, it9: 74,  f: -30, g: -10, k: 2, m: 11, n: 20, p: 32, s: 59),
    PalierISO(lo: 80,  hi: 100, it6: 22, it7: 35, it8: 54, it9: 87,  f: -36, g: -12, k: 3, m: 13, n: 23, p: 37, s: 71),
    PalierISO(lo: 100, hi: 120, it6: 22, it7: 35, it8: 54, it9: 87,  f: -36, g: -12, k: 3, m: 13, n: 23, p: 37, s: 79),
    PalierISO(lo: 120, hi: 140, it6: 25, it7: 40, it8: 63, it9: 100, f: -43, g: -14, k: 3, m: 15, n: 27, p: 43, s: 92),
    PalierISO(lo: 140, hi: 160, it6: 25, it7: 40, it8: 63, it9: 100, f: -43, g: -14, k: 3, m: 15, n: 27, p: 43, s: 100),
    PalierISO(lo: 160, hi: 180, it6: 25, it7: 40, it8: 63, it9: 100, f: -43, g: -14, k: 3, m: 15, n: 27, p: 43, s: 108),
    PalierISO(lo: 180, hi: 200, it6: 29, it7: 46, it8: 72, it9: 115, f: -50, g: -15, k: 4, m: 17, n: 31, p: 50, s: 122),
    PalierISO(lo: 200, hi: 225, it6: 29, it7: 46, it8: 72, it9: 115, f: -50, g: -15, k: 4, m: 17, n: 31, p: 50, s: 130),
    PalierISO(lo: 225, hi: 250, it6: 29, it7: 46, it8: 72, it9: 115, f: -50, g: -15, k: 4, m: 17, n: 31, p: 50, s: 140),
    PalierISO(lo: 250, hi: 280, it6: 32, it7: 52, it8: 81, it9: 130, f: -56, g: -17, k: 4, m: 20, n: 34, p: 56, s: 158),
    PalierISO(lo: 280, hi: 315, it6: 32, it7: 52, it8: 81, it9: 130, f: -56, g: -17, k: 4, m: 20, n: 34, p: 56, s: 170),
    PalierISO(lo: 315, hi: 355, it6: 36, it7: 57, it8: 89, it9: 140, f: -62, g: -18, k: 4, m: 21, n: 37, p: 62, s: 190),
    PalierISO(lo: 355, hi: 400, it6: 36, it7: 57, it8: 89, it9: 140, f: -62, g: -18, k: 4, m: 21, n: 37, p: 62, s: 208),
    PalierISO(lo: 400, hi: 450, it6: 40, it7: 63, it8: 97, it9: 155, f: -68, g: -20, k: 5, m: 23, n: 40, p: 68, s: 232),
    PalierISO(lo: 450, hi: 500, it6: 40, it7: 63, it8: 97, it9: 155, f: -68, g: -20, k: 5, m: 23, n: 40, p: 68, s: 252),
]

struct AjustementISO: Calculator {
    let id = "meca.ajustement-iso"
    let title = "Ajustements ISO 286"
    let category = Cat.mecanique
    let summary = "Écarts d'un alésage H et d'un arbre normalisés, jeu ou serrage mini et maxi, et nature de l'ajustement."
    let references = [
        "NF EN ISO 286-1:2010 (système de codification des tolérances, tableaux IT et écarts fondamentaux)",
        "NF EN ISO 286-2:2010 (tableaux des classes de tolérance normalisées)",
    ]
    let limits = [
        "Système de l'alésage normal : alésages H7, H8, H9 ; arbres f7, g6, h6, js6, k6, m6, n6, p6, s6",
        "Diamètres nominaux de 1 à 500 mm ; un diamètre égal à une borne appartient au palier inférieur",
        "Température de référence 20 °C ; dilatations différentielles non prises en compte",
    ]

    private static let arbres = ["f7", "g6", "h6", "js6", "k6", "m6", "n6", "p6", "s6"]

    var fields: [Field] {[
        .number("d", "Diamètre nominal", unit: "mm", 25, min: 1, max: 500, step: 1, group: "Ajustement"),
        .choice("alesage", "Alésage", [Choice("H7", "H7"), Choice("H8", "H8"), Choice("H9", "H9")], "H7", group: "Ajustement"),
        .choice("arbre", "Arbre", Self.arbres.map { Choice($0, $0) }, "g6", group: "Ajustement"),
    ]}

    private func palier(_ d: Double) -> PalierISO? { paliersISO.first { d > $0.lo && d <= $0.hi } }

    /// Écarts supérieur / inférieur (µm) d'un arbre.
    private func ecartsArbre(_ code: String, _ p: PalierISO) -> (es: Double, ei: Double) {
        switch code {
        case "f7": return (p.f, p.f - p.it7)
        case "g6": return (p.g, p.g - p.it6)
        case "h6": return (0, -p.it6)
        case "js6": return (p.it6 / 2, -p.it6 / 2)
        case "k6": return (p.k + p.it6, p.k)
        case "m6": return (p.m + p.it6, p.m)
        case "n6": return (p.n + p.it6, p.n)
        case "p6": return (p.p + p.it6, p.p)
        default:   return (p.s + p.it6, p.s)      // s6
        }
    }

    private func itAlesage(_ code: String, _ p: PalierISO) -> Double {
        code == "H9" ? p.it9 : (code == "H8" ? p.it8 : p.it7)
    }

    private func signe(_ v: Double) -> String { v > 0 ? "+" + Fmt.n(v, 1) : Fmt.n(v, 1) }

    func compute(_ i: Inputs) -> CalcResult {
        let d = i.num("d")
        guard d >= 1, d <= 500, let p = palier(d) else { return .failure("Le diamètre nominal doit être compris entre 1 et 500 mm.") }
        let hole = i.str("alesage"), shaft = i.str("arbre")
        let ES = itAlesage(hole, p), EI = 0.0
        let (es, ei) = ecartsArbre(shaft, p)
        let jeuMax = ES - ei          // µm (positif = jeu)
        let jeuMin = EI - es          // µm (négatif = serrage)
        let nature: String
        if jeuMin >= 0 { nature = "Ajustement avec jeu" }
        else if jeuMax <= 0 { nature = "Ajustement avec serrage" }
        else { nature = "Ajustement incertain" }

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Nature", value: nature, unit: "", highlight: true),
            KeyResult(label: "Alésage Ø\(Fmt.n(d)) \(hole)", value: "\(signe(ES)) / \(signe(EI))", unit: "µm"),
            KeyResult(label: "Arbre Ø\(Fmt.n(d)) \(shaft)", value: "\(signe(es)) / \(signe(ei))", unit: "µm"),
            KeyResult(label: jeuMax >= 0 ? "Jeu maxi" : "Serrage mini", value: Fmt.n(abs(jeuMax), 1), unit: "µm"),
            KeyResult(label: jeuMin >= 0 ? "Jeu mini" : "Serrage maxi", value: Fmt.n(abs(jeuMin), 1), unit: "µm"),
            KeyResult(label: "Alésage : cotes limites", value: "\(Fmt.n(d + EI / 1000, 3)) à \(Fmt.n(d + ES / 1000, 3))", unit: "mm"),
            KeyResult(label: "Arbre : cotes limites", value: "\(Fmt.n(d + ei / 1000, 3)) à \(Fmt.n(d + es / 1000, 3))", unit: "mm"),
        ]
        let itH = itAlesage(hole, p)
        let itA = shaft == "f7" ? p.it7 : p.it6
        r.steps = [
            Step(label: "Palier de diamètre", formula: "ISO 286-1 tableau 1",
                 substituted: "\(Fmt.n(p.lo, 0)) < d ≤ \(Fmt.n(p.hi, 0)) mm",
                 result: "IT\(hole.dropFirst()) = \(Fmt.n(itH, 0)) µm ; IT\(shaft.last.map(String.init) ?? "") = \(Fmt.n(itA, 0)) µm"),
            Step(label: "Alésage \(hole)", formula: "EI = 0 ; ES = EI + IT",
                 substituted: "ES = 0 + \(Fmt.n(itH, 0))", result: "ES = \(signe(ES)) µm, EI = 0"),
            Step(label: "Arbre \(shaft)",
                 formula: ["f7", "g6", "h6"].contains(shaft) ? "es = écart fondamental ; ei = es − IT"
                        : (shaft == "js6" ? "es = +IT/2 ; ei = −IT/2" : "ei = écart fondamental ; es = ei + IT"),
                 substituted: "IT = \(Fmt.n(itA, 0)) µm", result: "es = \(signe(es)) µm, ei = \(signe(ei)) µm"),
            Step(label: "Jeux limites", formula: "J_max = ES − ei ; J_min = EI − es  (négatif = serrage)",
                 substituted: "J_max = \(signe(ES)) − (\(signe(ei))) ; J_min = 0 − (\(signe(es)))",
                 result: "J_max = \(signe(jeuMax)) µm ; J_min = \(signe(jeuMin)) µm"),
        ]
        // Tableau comparatif de tous les arbres avec l'alésage choisi
        var rows: [[String]] = []
        var hl: Int?
        for (k, a) in Self.arbres.enumerated() {
            let (e1, e2) = ecartsArbre(a, p)
            let jM = ES - e2, jm = -e1
            let nat = jm >= 0 ? "Jeu" : (jM <= 0 ? "Serrage" : "Incertain")
            if a == shaft { hl = k }
            rows.append(["\(hole)/\(a)", "\(signe(e1)) / \(signe(e2))", signe(jm), signe(jM), nat])
        }
        r.tables = [ResultTable(title: "Ajustements Ø\(Fmt.n(d)) \(hole) avec les arbres normalisés",
                                headers: ["Ajustement", "Arbre es / ei (µm)", "Jeu mini (µm)", "Jeu maxi (µm)", "Nature"],
                                rows: rows, highlightRow: hl)]
        r.notes = [
            "Usages courants : H7/f7 tournant (paliers lisses), H7/g6 glissant précis, H7/h6 glissant juste, H7/js6 et H7/k6 incertain (roulements, moyeux), H7/m6 et H7/n6 serré au maillet ou à la presse, H7/p6 et H7/s6 frettage.",
            "Un jeu négatif indique un serrage. Les valeurs sont celles de l'ISO 286-2 pour le palier \(Fmt.n(p.lo, 0))–\(Fmt.n(p.hi, 0)) mm.",
        ]
        return r
    }
}

// MARK: - Circlips DIN 471 / 472

/// (diamètre nominal, épaisseur s, diamètre de gorge d2) — DIN 471 (arbres) et DIN 472 (alésages), série normale.
/// Valeurs de catalogue usuelles (DIN 471/472 éd. 2011) ; vérifier auprès du fabricant pour les tolérances.
private let circlipsArbre: [(Double, Double, Double)] = [
    (10, 1.0, 9.6), (12, 1.0, 11.5), (14, 1.0, 13.4), (15, 1.0, 14.3), (16, 1.0, 15.2), (17, 1.0, 16.2),
    (18, 1.2, 17.0), (20, 1.2, 19.0), (22, 1.2, 21.0), (24, 1.2, 22.9), (25, 1.2, 23.9), (28, 1.5, 26.6),
    (30, 1.5, 28.6), (32, 1.5, 30.3), (35, 1.5, 33.0), (40, 1.75, 37.5), (45, 1.75, 42.5), (50, 2.0, 47.0),
    (55, 2.0, 52.0), (60, 2.0, 57.0), (65, 2.5, 62.0), (70, 2.5, 67.0), (75, 2.5, 72.0), (80, 2.5, 76.5),
    (85, 3.0, 81.5), (90, 3.0, 86.5), (95, 3.0, 91.5), (100, 3.0, 96.5),
]
private let circlipsAlesage: [(Double, Double, Double)] = [
    (10, 1.0, 10.4), (12, 1.0, 12.5), (14, 1.0, 14.6), (15, 1.0, 15.7), (16, 1.0, 16.8), (17, 1.0, 17.8),
    (18, 1.0, 19.0), (20, 1.0, 21.0), (22, 1.0, 23.0), (24, 1.2, 25.2), (25, 1.2, 26.2), (28, 1.2, 29.4),
    (30, 1.2, 31.4), (32, 1.2, 33.7), (35, 1.5, 37.0), (40, 1.75, 42.5), (45, 1.75, 47.5), (50, 2.0, 53.0),
    (55, 2.0, 58.0), (60, 2.0, 63.0), (65, 2.5, 68.0), (70, 2.5, 73.0), (75, 2.5, 78.0), (80, 2.5, 83.5),
    (85, 3.0, 88.5), (90, 3.0, 93.5), (95, 3.0, 98.5), (100, 3.0, 103.5),
]
/// Largeur de gorge m (H13) selon l'épaisseur s du circlip (DIN 471/472).
private func largeurGorge(_ s: Double) -> Double {
    switch s {
    case ..<1.05: return 1.1
    case ..<1.25: return 1.3
    case ..<1.55: return 1.6
    case ..<1.80: return 1.85
    case ..<2.05: return 2.15
    case ..<2.55: return 2.65
    default: return 3.15
    }
}

struct Circlips: Calculator {
    let id = "meca.circlips"
    let title = "Circlips DIN 471 / 472"
    let category = Cat.mecanique
    let summary = "Épaisseur du circlip, diamètre, largeur et profondeur de gorge pour un arbre ou un alésage de 10 à 100 mm."
    let references = [
        "DIN 471:2011 (anneaux d'arrêt pour arbres, série normale)",
        "DIN 472:2011 (anneaux d'arrêt pour alésages, série normale)",
        "NF E 22-163 / NF E 22-165 (équivalents français)",
    ]
    let limits = [
        "Série normale uniquement, diamètres nominaux tabulés de 10 à 100 mm",
        "Diamètre non tabulé : la taille normalisée la plus proche est proposée à titre indicatif (prévoir un diamètre normalisé)",
        "Capacité de charge axiale non calculée (voir catalogue fabricant)",
    ]

    var fields: [Field] {[
        .choice("type", "Montage", [Choice("arbre", "Sur arbre — DIN 471"), Choice("alesage", "Dans alésage — DIN 472")], "arbre", group: "Circlip"),
        .number("d", "Diamètre de l'arbre / de l'alésage", unit: "mm", 30, min: 10, max: 100, step: 1, group: "Circlip"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let arbre = i.str("type") == "arbre"
        let d = i.num("d")
        let table = arbre ? circlipsArbre : circlipsAlesage
        guard d >= 10, d <= 100 else { return .failure("Diamètre hors table (10 à 100 mm).") }
        let exact = table.firstIndex { abs($0.0 - d) < 0.01 }
        let idx = exact ?? (table.indices.min { abs(table[$0].0 - d) < abs(table[$1].0 - d) } ?? 0)
        let row = table[idx]
        let s = row.1, d2 = row.2
        let m = largeurGorge(s)
        let t = abs(row.0 - d2) / 2
        let n = 1.5 * t   // distance mini gorge / bord recommandée (n ≈ 1,5 t)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Circlip", value: "\(arbre ? "DIN 471" : "DIN 472") – \(Fmt.n(row.0, 0)) × \(Fmt.n(s, 2))", unit: "", highlight: true),
            KeyResult(label: "Épaisseur s", value: Fmt.n(s, 2), unit: "mm"),
            KeyResult(label: "Diamètre de gorge d2", value: Fmt.n(d2, 2), unit: "mm"),
            KeyResult(label: "Largeur de gorge m (H13)", value: Fmt.n(m, 2), unit: "mm"),
            KeyResult(label: "Profondeur de gorge t", value: Fmt.n(t, 2), unit: "mm"),
            KeyResult(label: "Distance mini gorge / extrémité n", value: Fmt.n(n, 1), unit: "mm"),
        ]
        r.checks = [Check(label: "Diamètre tabulé", computed: Fmt.u(d, "mm"),
                          limit: exact != nil ? "taille normalisée" : "taille la plus proche : \(Fmt.n(row.0, 0)) mm",
                          status: exact != nil ? .ok : .warning)]
        r.steps = [
            Step(label: "Lecture de la table \(arbre ? "DIN 471" : "DIN 472")", formula: "d1 → s, d2",
                 substituted: "d1 = \(Fmt.n(row.0, 0)) mm", result: "s = \(Fmt.n(s, 2)) mm ; d2 = \(Fmt.n(d2, 2)) mm"),
            Step(label: "Profondeur de gorge", formula: arbre ? "t = (d1 − d2) / 2" : "t = (d2 − d1) / 2",
                 substituted: arbre ? "t = (\(Fmt.n(row.0, 0)) − \(Fmt.n(d2, 2))) / 2" : "t = (\(Fmt.n(d2, 2)) − \(Fmt.n(row.0, 0))) / 2",
                 result: "t = \(Fmt.n(t, 2)) mm"),
            Step(label: "Largeur de gorge", formula: "m = s + jeu (DIN 471/472, tolérance H13)",
                 substituted: "s = \(Fmt.n(s, 2)) mm", result: "m = \(Fmt.n(m, 2)) mm"),
        ]
        let lo = max(0, idx - 3), hi = min(table.count - 1, idx + 3)
        r.tables = [ResultTable(title: "Extrait de la table \(arbre ? "DIN 471 (arbres)" : "DIN 472 (alésages)")",
                                headers: ["d1 (mm)", "s (mm)", "d2 gorge (mm)", "m (mm)"],
                                rows: (lo...hi).map { k in
                                    let x = table[k]
                                    return [Fmt.n(x.0, 0), Fmt.n(x.1, 2), Fmt.n(x.2, 2), Fmt.n(largeurGorge(x.1), 2)]
                                }, highlightRow: idx - lo)]
        r.notes = ["Tolérances de gorge usuelles : d2 h11 (arbre) / H11 (alésage), m H13.",
                   "Valeurs de catalogue usuelles : confirmer avec la fiche du fabricant pour les pièces critiques."]
        return r
    }
}

// MARK: - Flambage d'Euler

struct FlambageEuler: Calculator {
    let id = "meca.flambage-euler"
    let title = "Flambage d'Euler"
    let category = Cat.mecanique
    let summary = "Charge critique d'Euler, contrainte critique et élancement d'une barre comprimée selon ses conditions d'appui."
    let references = [
        "Formule d'Euler : Ncr = π² E I / (K L)²",
        "NF EN 1993-1-1 § 6.3.1 (élancement réduit λ̄ = √(A fy / Ncr), pour la vérification réglementaire acier)",
    ]
    let limits = [
        "Barre droite, homogène, élastique, charge centrée : la charge d'Euler est une borne supérieure théorique",
        "Valable pour une barre élancée (λ > λlim) ; en dessous, la ruine se fait par plastification",
        "Ne remplace pas la vérification EC3 avec courbes de flambement et imperfections",
    ]

    var fields: [Field] {[
        .choice("appuis", "Conditions d'appui", [
            Choice("2.0", "Encastré – libre (K = 2)"),
            Choice("1.0", "Articulé – articulé (K = 1)"),
            Choice("0.7", "Encastré – articulé (K = 0,7)"),
            Choice("0.5", "Encastré – encastré (K = 0,5)")], "1.0", group: "Barre"),
        .number("L", "Longueur L", unit: "m", 3, min: 0.01, max: 100, step: 0.1, group: "Barre"),
        .choice("section", "Section", [
            Choice("rond", "Rond plein"),
            Choice("tube", "Tube rond"),
            Choice("rect", "Rectangle plein"),
            Choice("libre", "I et A saisis")], "tube", group: "Section"),
        .number("D", "Diamètre extérieur / largeur b", unit: "mm", 60.3, min: 1, max: 2000, step: 0.1, group: "Section"),
        .number("e", "Épaisseur (tube) / hauteur h (rectangle)", unit: "mm", 4, min: 0.1, max: 2000, step: 0.1, group: "Section"),
        .number("I", "Inertie minimale I (saisie libre)", unit: "cm⁴", 100, min: 0.001, group: "Section"),
        .number("A", "Aire A (saisie libre)", unit: "cm²", 10, min: 0.001, group: "Section"),
        .number("E", "Module d'Young E", unit: "MPa", 210000, min: 1000, max: 500000, step: 1000, group: "Matériau",
                help: "Acier 210 000 ; aluminium 70 000 ; bois C24 11 000"),
        .number("fy", "Limite élastique fy", unit: "MPa", 235, min: 1, max: 2000, step: 5, group: "Matériau"),
        .number("N", "Effort de compression appliqué", unit: "kN", 50, min: 0, max: 100000, step: 1, group: "Charge"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let K = Double(i.str("appuis")) ?? 1
        let L = i.num("L") * 1000                       // mm
        let E = i.num("E"), fy = i.num("fy"), N = i.num("N") * 1000
        let D = i.num("D"), e = i.num("e")
        var I = 0.0, A = 0.0                            // mm⁴, mm²
        switch i.str("section") {
        case "rond":
            I = .pi * pow(D, 4) / 64; A = .pi * D * D / 4
        case "tube":
            guard 2 * e < D else { return .failure("L'épaisseur du tube doit être inférieure au rayon.") }
            let di = D - 2 * e
            I = .pi * (pow(D, 4) - pow(di, 4)) / 64; A = .pi * (D * D - di * di) / 4
        case "rect":
            I = min(D * pow(e, 3), e * pow(D, 3)) / 12; A = D * e
        default:
            I = i.num("I") * 1e4; A = i.num("A") * 100
        }
        guard L > 0, E > 0, fy > 0, I > 0, A > 0 else { return .failure("Longueur, section et caractéristiques matériau doivent être positives.") }
        let Lf = K * L
        let Ncr = pow(.pi, 2) * E * I / (Lf * Lf)       // N
        let iRay = (I / A).squareRoot()
        let lambda = Lf / iRay
        let sigmaCr = Ncr / A
        let lambdaLim = .pi * (E / fy).squareRoot()
        let lambdaRed = (A * fy / Ncr).squareRoot()
        let securite = N > 0 ? Ncr / N : .infinity

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Charge critique d'Euler Ncr", value: Fmt.n(Ncr / 1000, 1), unit: "kN", highlight: true),
            KeyResult(label: "Longueur de flambement Lf", value: Fmt.n(Lf / 1000, 2), unit: "m"),
            KeyResult(label: "Contrainte critique σcr", value: Fmt.n(sigmaCr, 1), unit: "MPa"),
            KeyResult(label: "Élancement λ", value: Fmt.n(lambda, 1), unit: ""),
            KeyResult(label: "Élancement limite λlim = π√(E/fy)", value: Fmt.n(lambdaLim, 1), unit: ""),
            KeyResult(label: "Élancement réduit λ̄", value: Fmt.n(lambdaRed, 3), unit: ""),
            KeyResult(label: "Rayon de giration i", value: Fmt.n(iRay, 2), unit: "mm"),
            KeyResult(label: "Coefficient Ncr / N", value: N > 0 ? Fmt.n(securite, 2) : "—", unit: ""),
        ]
        r.checks = [
            checkGE("Domaine d'Euler : λ ≥ λlim", lambda, lambdaLim, unit: "", decimals: 1),
        ]
        if N > 0 { r.checks.append(checkGE("Coefficient de sécurité au flambement Ncr / N", securite, 3, unit: "", decimals: 2)) }
        r.checks.append(checkLE("Contrainte de compression N/A ≤ fy", N / A, fy, unit: "MPa", decimals: 1))
        r.steps = [
            Step(label: "Caractéristiques de la section", formula: "I, A ; i = √(I / A)",
                 substituted: "I = \(Fmt.n(I / 1e4, 2)) cm⁴ ; A = \(Fmt.n(A / 100, 2)) cm²", result: "i = \(Fmt.n(iRay, 2)) mm"),
            Step(label: "Longueur de flambement", formula: "Lf = K × L",
                 substituted: "Lf = \(Fmt.n(K, 1)) × \(Fmt.n(L, 0))", result: "Lf = \(Fmt.n(Lf, 0)) mm"),
            Step(label: "Charge critique d'Euler", formula: "Ncr = π² E I / Lf²",
                 substituted: "Ncr = 9,8696 × \(Fmt.n(E, 0)) × \(Fmt.n(I, 0)) / \(Fmt.n(Lf, 0))²",
                 result: "Ncr = \(Fmt.n(Ncr / 1000, 1)) kN"),
            Step(label: "Élancement", formula: "λ = Lf / i ; σcr = Ncr / A = π² E / λ²",
                 substituted: "λ = \(Fmt.n(Lf, 0)) / \(Fmt.n(iRay, 2))", result: "λ = \(Fmt.n(lambda, 1)) ; σcr = \(Fmt.n(sigmaCr, 1)) MPa"),
            Step(label: "Élancement réduit (EC3)", formula: "λ̄ = √(A fy / Ncr)",
                 substituted: "λ̄ = √(\(Fmt.n(A, 0)) × \(Fmt.n(fy, 0)) / \(Fmt.n(Ncr, 0)))", result: "λ̄ = \(Fmt.n(lambdaRed, 3))"),
        ]
        r.tables = [ResultTable(title: "Influence des conditions d'appui", headers: ["Appuis", "K", "Lf (m)", "Ncr (kN)"],
                                rows: [("Encastré – libre", 2.0), ("Articulé – articulé", 1.0), ("Encastré – articulé", 0.7), ("Encastré – encastré", 0.5)].map { a in
                                    [a.0, Fmt.n(a.1, 1), Fmt.n(a.1 * L / 1000, 2), Fmt.n(pow(.pi, 2) * E * I / pow(a.1 * L, 2) / 1000, 1)]
                                }, highlightRow: [2.0, 1.0, 0.7, 0.5].firstIndex(of: K))]
        r.notes = [lambda < lambdaLim
                   ? "λ < λlim : la barre est peu élancée, la formule d'Euler surestime la résistance. Utiliser une vérification EC3 (χ selon courbe de flambement)."
                   : "Barre élancée : la charge d'Euler est pertinente, mais l'EC3 impose un coefficient de réduction χ tenant compte des imperfections.",
                   "K = 0,7 et 0,5 supposent des encastrements parfaits, rarement atteints en pratique."]
        return r
    }
}

// MARK: - Clavettes parallèles

/// DIN 6885-1 / ISO 773 / NF E 22-177 : (d mini exclu, d maxi inclus, b, h, t1 profondeur dans l'arbre) en mm.
private let clavettes: [(Double, Double, Double, Double, Double)] = [
    (6, 8, 2, 2, 1.2), (8, 10, 3, 3, 1.8), (10, 12, 4, 4, 2.5), (12, 17, 5, 5, 3.0), (17, 22, 6, 6, 3.5),
    (22, 30, 8, 7, 4.0), (30, 38, 10, 8, 5.0), (38, 44, 12, 8, 5.0), (44, 50, 14, 9, 5.5), (50, 58, 16, 10, 6.0),
    (58, 65, 18, 11, 7.0), (65, 75, 20, 12, 7.5), (75, 85, 22, 14, 9.0), (85, 95, 25, 14, 9.0), (95, 110, 28, 16, 10.0),
    (110, 130, 32, 18, 11.0), (130, 150, 36, 20, 12.0), (150, 170, 40, 22, 13.0),
]
/// Longueurs normalisées (ISO 773).
private let longueursClavette: [Double] = [6, 8, 10, 12, 14, 16, 18, 20, 22, 25, 28, 32, 36, 40, 45, 50, 56, 63, 70, 80,
                                           90, 100, 110, 125, 140, 160, 180, 200, 220, 250, 280, 320, 360, 400]

struct ClavetteParallele: Calculator {
    let id = "meca.clavette"
    let title = "Clavette parallèle"
    let category = Cat.mecanique
    let summary = "Section b × h d'une clavette parallèle selon le diamètre d'arbre, et longueur minimale par la pression de matage."
    let references = [
        "DIN 6885-1:1968 / ISO 773:1969 / NF E 22-177 (clavettes parallèles, dimensions)",
        "DIN 6892:2012 méthode C (pression de matage simplifiée p = 2T / (d · k · l_eff))",
    ]
    let limits = [
        "Diamètres d'arbre de 6 à 170 mm",
        "Pression supposée uniforme sur la hauteur portante côté moyeu k = h − t1",
        "Le cisaillement de la clavette, rarement dimensionnant, est vérifié avec τadm = 0,6 × padm",
    ]

    var fields: [Field] {[
        .number("d", "Diamètre de l'arbre", unit: "mm", 40, min: 6.01, max: 170, step: 1, group: "Assemblage"),
        .number("T", "Couple transmis", unit: "N·m", 250, min: 0.1, max: 1e6, step: 10, group: "Assemblage"),
        .choice("forme", "Forme", [Choice("A", "Forme A (bouts ronds)"), Choice("B", "Forme B (bouts droits)")], "A", group: "Assemblage"),
        .number("padm", "Pression de matage admissible", unit: "MPa", 100, min: 10, max: 400, step: 5, group: "Matériaux",
                help: "Moyeu fonte : 50 à 70 ; acier, couple variable : 90 à 100 ; acier, couple constant : 100 à 150"),
        .number("lMoyeu", "Longueur du moyeu (0 = non limitée)", unit: "mm", 60, min: 0, max: 1000, step: 1, group: "Matériaux"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let d = i.num("d"), T = i.num("T") * 1000, p = i.num("padm"), lm = i.num("lMoyeu")
        guard d > 0, T > 0, p > 0 else { return .failure("Diamètre, couple et pression admissible doivent être positifs.") }
        guard let row = clavettes.first(where: { d > $0.0 && d <= $0.1 }) else {
            return .failure("Diamètre hors du domaine de la table (6 à 170 mm).")
        }
        let (b, h, t1) = (row.2, row.3, row.4)
        let k = h - t1
        let F = 2 * T / d
        let lEff = F / (k * p)
        let formeA = i.str("forme") == "A"
        let lMin = lEff + (formeA ? b : 0)
        let lStd = longueursClavette.first { $0 >= lMin && $0 >= 2 * b } ?? (longueursClavette.last ?? lMin)
        let lEffStd = lStd - (formeA ? b : 0)
        let pReel = lEffStd > 0 ? F / (k * lEffStd) : .infinity
        let tau = lEffStd > 0 ? F / (b * lEffStd) : .infinity

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Clavette", value: "\(formeA ? "A" : "B") \(Fmt.n(b, 0)) × \(Fmt.n(h, 0)) × \(Fmt.n(lStd, 0))", unit: "", highlight: true),
            KeyResult(label: "Longueur minimale calculée", value: Fmt.n(lMin, 1), unit: "mm"),
            KeyResult(label: "Effort tangentiel F", value: Fmt.n(F / 1000, 2), unit: "kN"),
            KeyResult(label: "Pression de matage avec l normalisée", value: Fmt.n(pReel, 1), unit: "MPa"),
            KeyResult(label: "Profondeur dans l'arbre t1", value: Fmt.n(t1, 1), unit: "mm"),
            KeyResult(label: "Hauteur portante côté moyeu", value: Fmt.n(k, 1), unit: "mm"),
        ]
        r.checks = [
            checkLE("Pression de matage", pReel, p, unit: "MPa", decimals: 1),
            checkLE("Cisaillement de la clavette", tau, 0.6 * p, unit: "MPa", decimals: 1),
        ]
        if lm > 0 { r.checks.append(checkLE("Longueur de clavette ≤ longueur du moyeu", lStd, lm, unit: "mm", decimals: 0)) }
        if lStd > 1.6 * d { r.notes.append("Longueur supérieure à 1,6 d : la répartition de pression devient très inégale, préférer deux clavettes à 180° ou un cannelé.") }
        r.steps = [
            Step(label: "Section normalisée", formula: "DIN 6885-1 : \(Fmt.n(row.0, 0)) < d ≤ \(Fmt.n(row.1, 0)) mm",
                 substituted: "d = \(Fmt.n(d)) mm", result: "b × h = \(Fmt.n(b, 0)) × \(Fmt.n(h, 0)) mm, t1 = \(Fmt.n(t1, 1)) mm"),
            Step(label: "Effort tangentiel", formula: "F = 2 T / d",
                 substituted: "F = 2 × \(Fmt.n(T, 0)) / \(Fmt.n(d))", result: "F = \(Fmt.n(F, 0)) N"),
            Step(label: "Longueur portante minimale", formula: "l_eff = F / ((h − t1) × p_adm)",
                 substituted: "l_eff = \(Fmt.n(F, 0)) / (\(Fmt.n(k, 1)) × \(Fmt.n(p, 0)))", result: "l_eff = \(Fmt.n(lEff, 1)) mm"),
            Step(label: "Longueur totale", formula: formeA ? "l = l_eff + b (bouts ronds)" : "l = l_eff",
                 substituted: formeA ? "l = \(Fmt.n(lEff, 1)) + \(Fmt.n(b, 0))" : "l = \(Fmt.n(lEff, 1))",
                 result: "l_min = \(Fmt.n(lMin, 1)) mm → longueur normalisée \(Fmt.n(lStd, 0)) mm"),
            Step(label: "Contrôle", formula: "p = F / ((h − t1) × l_eff) ; τ = F / (b × l_eff)",
                 substituted: "l_eff = \(Fmt.n(lEffStd, 0)) mm", result: "p = \(Fmt.n(pReel, 1)) MPa ; τ = \(Fmt.n(tau, 1)) MPa"),
        ]
        r.notes.append("Ajustements usuels de la rainure : clavette libre H9/D10, normale N9/JS9, serrée P9/P9.")
        return r
    }
}
