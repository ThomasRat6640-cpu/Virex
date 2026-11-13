import Foundation

enum ElectriciteModules {
    static let all: [any Calculator] = [ChuteTension(), SectionCable(), PuissanceTri(),
                                        LongueurMaxResidentiel(), SectionIndustrie(), CourantCourtCircuit(),
                                        SelectiviteDifferentiels(), TableauElectrique(), BusDALI(),
                                        MoteurElectrique(), BatterieSolaire()]
}

// Résistivités à prendre en compte en service normal (UTE C 15-105 : ρ1 = 1,25 ρ0 à 20 °C)
private func rho1(_ materiau: String) -> Double { materiau == "alu" ? 0.036 : 0.0225 }
private let sectionsNormalisees: [Double] = [1.5, 2.5, 4, 6, 10, 16, 25, 35, 50, 70, 95, 120, 150, 185, 240, 300]
/// Calibres normalisés usuels des dispositifs de protection (A)
private let calibresNormalises: [Double] = [1, 2, 3, 6, 10, 13, 16, 20, 25, 32, 40, 50, 63, 80, 100, 125, 160, 200, 250, 320, 400, 500, 630, 800, 1000, 1250]
private func calibreSuperieur(_ i: Double) -> Double? { calibresNormalises.first { $0 >= i - 1e-9 } }

/// Interpolation linéaire dans une table (x croissants), bornée aux extrémités.
private func interp(_ x: Double, _ xs: [Double], _ ys: [Double]) -> Double {
    guard !xs.isEmpty, xs.count == ys.count else { return 0 }
    if x <= xs[0] { return ys[0] }
    for k in 1..<xs.count where x <= xs[k] {
        let t = (x - xs[k - 1]) / (xs[k] - xs[k - 1])
        return ys[k - 1] + t * (ys[k] - ys[k - 1])
    }
    return ys[ys.count - 1]
}

// MARK: - Tableau 52H NF C 15-100 (courants admissibles Iz en A, ambiance 30 °C, PVC 70 °C / PR 90 °C)
// Présentation en 9 colonnes décalées selon la lettre de sélection (NF C 15-100 tableau 52H,
// repris dans le Guide de l'installation électrique Schneider Electric, fig. G21a).
// Lettre B : PVC3=c1 PVC2=c2 PR3=c4 PR2=c6 ; C : PVC3=c2 PVC2=c4 PR3=c5 PR2=c7 ;
// E : PVC3=c3 PVC2=c5 PR3=c6 PR2=c8 ; F : PVC3=c4 PVC2=c6 PR3=c7 PR2=c9. 0 = non tabulé.
private let iz52HCu: [Double: [Double]] = [
    1.5: [15.5, 17.5, 18.5, 19.5, 22, 23, 24, 26, 0],
    2.5: [21, 24, 25, 27, 30, 31, 33, 36, 0],
    4:   [28, 32, 34, 36, 40, 42, 45, 49, 0],
    6:   [36, 41, 43, 46, 51, 54, 58, 63, 0],
    10:  [50, 57, 60, 63, 70, 75, 80, 86, 0],
    16:  [68, 76, 80, 85, 94, 100, 107, 115, 0],
    25:  [89, 96, 101, 112, 119, 127, 138, 149, 161],
    35:  [110, 119, 126, 138, 147, 158, 169, 185, 200],
    50:  [134, 144, 153, 168, 179, 192, 207, 225, 242],
    70:  [171, 184, 196, 213, 229, 246, 268, 289, 310],
    95:  [207, 223, 238, 258, 278, 298, 328, 352, 377],
    120: [239, 259, 276, 299, 322, 346, 382, 410, 437],
    150: [0, 299, 319, 344, 371, 395, 441, 473, 504],
    185: [0, 341, 364, 392, 424, 450, 506, 542, 575],
    240: [0, 403, 430, 461, 500, 538, 599, 641, 679],
    300: [0, 464, 497, 530, 576, 621, 693, 741, 783],
]
private let iz52HAl: [Double: [Double]] = [
    10:  [39, 44, 46, 49, 54, 58, 62, 67, 0],
    16:  [53, 59, 61, 66, 73, 77, 84, 91, 0],
    25:  [70, 73, 78, 83, 90, 97, 101, 108, 121],
    35:  [86, 90, 96, 103, 112, 120, 126, 135, 150],
    50:  [104, 110, 117, 125, 136, 146, 154, 164, 184],
    70:  [133, 140, 150, 160, 174, 187, 198, 211, 237],
    95:  [161, 170, 183, 195, 211, 227, 241, 257, 289],
    120: [186, 197, 212, 226, 245, 263, 280, 300, 337],
    150: [0, 227, 245, 261, 283, 304, 324, 346, 389],
    185: [0, 259, 280, 298, 323, 347, 371, 397, 447],
    240: [0, 305, 330, 352, 382, 409, 439, 470, 530],
    300: [0, 351, 381, 406, 440, 471, 508, 543, 613],
]
/// Colonne (0-based) du tableau 52H : [lettre: [PVC3, PVC2, PR3, PR2]]
private let col52H: [String: [Int]] = ["B": [0, 1, 3, 5], "C": [1, 3, 4, 6], "E": [2, 4, 5, 7], "F": [3, 5, 6, 8]]

/// Courant admissible Iz (A) du tableau 52H, nil si non tabulé.
private func iz52H(alu: Bool, lettre: String, pr: Bool, troisCharges: Bool, section: Double) -> Double? {
    guard let cols = col52H[lettre], let row = (alu ? iz52HAl : iz52HCu)[section] else { return nil }
    let c = cols[(pr ? 2 : 0) + (troisCharges ? 0 : 1)]
    guard c < row.count, row[c] > 0 else { return nil }
    return row[c]
}

// MARK: - Chute de tension

struct ChuteTension: Calculator {
    let id = "elec.chute-tension"
    let title = "Chute de tension"
    let category = Cat.electricite
    let summary = "Chute de tension en ligne d'un circuit BT mono ou triphasé, comparée aux limites NF C 15-100 § 525."
    let references = ["NF C 15-100 § 525 (chutes de tension admissibles)",
                      "UTE C 15-105 § C.5 (méthode de calcul)"]
    let limits = ["Réactance linéique prise à λ = 0,08 mΩ/m",
                  "Température de conducteur en service normal (ρ1 = 1,25 ρ0)",
                  "Majoration au-delà de 100 m non appliquée (calcul conservateur)"]

    var fields: [Field] {[
        .choice("reseau", "Réseau", [Choice("mono", "Monophasé 230 V"), Choice("tri", "Triphasé 400 V")], "mono", group: "Circuit"),
        .choice("usage", "Usage", [Choice("eclairage", "Éclairage"), Choice("autre", "Autres usages")], "autre", group: "Circuit"),
        .choice("alim", "Alimentation", [Choice("bt", "Réseau BT public (3 % / 5 %)"), Choice("poste", "Poste privé HT/BT (6 % / 8 %)")], "bt", group: "Circuit"),
        .number("courant", "Courant d'emploi IB", unit: "A", 32, min: 0.1, step: 1, group: "Circuit"),
        .number("cosphi", "Facteur de puissance cos φ", unit: "", 1, min: 0.1, max: 1, step: 0.05, group: "Circuit"),
        .choice("materiau", "Âme", [Choice("cuivre", "Cuivre"), Choice("alu", "Aluminium")], "cuivre", group: "Câble"),
        .number("section", "Section S", unit: "mm²", 6, min: 0.5, group: "Câble"),
        .number("longueur", "Longueur L", unit: "m", 15, min: 0.1, step: 1, group: "Câble"),
        .number("amont", "Chute en amont", unit: "%", 0, min: 0, step: 0.5, group: "Câble",
                help: "Chute déjà consommée entre l'origine de l'installation et le tableau"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let tri = i.str("reseau") == "tri"
        let U = tri ? 400.0 : 230.0
        let b = tri ? 1.0 : 2.0
        let rho = rho1(i.str("materiau"))
        let L = i.num("longueur"), S = i.num("section"), IB = i.num("courant")
        let cos = min(max(i.num("cosphi"), 0), 1), sin = (1 - cos * cos).squareRoot()
        let lambda = 0.08e-3 // Ω/m
        guard S > 0, L > 0, IB > 0 else { return .failure("Section, longueur et courant doivent être positifs.") }

        let Uref = tri ? U / 3.0.squareRoot() : U   // tension simple en tri pour b = 1
        let u = b * (rho * L / S * cos + lambda * L * sin) * IB
        let dU = 100 * u / Uref
        let total = dU + i.num("amont")
        let eclairage = i.str("usage") == "eclairage"
        let poste = i.str("alim") == "poste"
        let lim: Double = poste ? (eclairage ? 6 : 8) : (eclairage ? 3 : 5)
        let Lmax = (lim - i.num("amont")) / 100 * Uref / (b * (rho / S * cos + lambda * sin) * IB)
        let pj = (tri ? 3.0 : 2.0) * rho * L / S * IB * IB

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Chute de tension totale", value: Fmt.n(total, 2), unit: "%", highlight: true),
            KeyResult(label: "Chute en volts", value: Fmt.n(u, 2), unit: "V"),
            KeyResult(label: "Tension à l'arrivée", value: Fmt.n(U - (tri ? u * 3.0.squareRoot() : u), 1), unit: "V"),
            KeyResult(label: "Longueur max pour cette section", value: Fmt.n(max(0, Lmax), 0), unit: "m"),
            KeyResult(label: "Pertes Joule", value: Fmt.n(pj, 0), unit: "W"),
        ]
        r.checks = [checkLE("Chute de tension ΔU (amont inclus)", total, lim, unit: "%", decimals: 2, warnAbove: 0.9)]
        r.steps = [
            Step(label: "Résistivité de calcul (UTE C 15-105)", formula: "ρ1 = 1,25 × ρ0",
                 substituted: "", result: "ρ1 = \(Fmt.n(rho, 4)) Ω·mm²/m"),
            Step(label: "Chute de tension en volts",
                 formula: "u = b × (ρ1 × L / S × cos φ + λ × L × sin φ) × IB",
                 substituted: "u = \(Fmt.n(b,0)) × (\(Fmt.n(rho,4)) × \(Fmt.n(L)) / \(Fmt.n(S)) × \(Fmt.n(cos,2)) + 0,00008 × \(Fmt.n(L)) × \(Fmt.n(sin,2))) × \(Fmt.n(IB))",
                 result: "u = \(Fmt.n(u, 2)) V"),
            Step(label: "Chute relative", formula: "ΔU = 100 × u / U0" + (tri ? "  (U0 = 400/√3 = 230,9 V)" : ""),
                 substituted: "ΔU = 100 × \(Fmt.n(u,2)) / \(Fmt.n(Uref,1))",
                 result: "ΔU = \(Fmt.n(dU, 2)) %  →  total avec amont = \(Fmt.n(total, 2)) %"),
        ]
        // Comparaison par section
        var rows: [[String]] = []
        var hl: Int?
        for (k, s) in sectionsNormalisees.prefix(12).enumerated() {
            let uu = b * (rho * L / s * cos + lambda * L * sin) * IB
            let d = 100 * uu / Uref + i.num("amont")
            if abs(s - S) < 0.01 { hl = k }
            rows.append([Fmt.u(s, "mm²"), Fmt.u(uu, "V", 2), Fmt.pct(d, 2), d <= lim ? "Conforme" : "Non conforme"])
        }
        r.tables = [ResultTable(title: "Comparaison selon la section", headers: ["Section", "u", "ΔU total", "Statut"], rows: rows, highlightRow: hl)]
        r.notes = ["Limite retenue : \(Fmt.n(lim,0)) % (\(eclairage ? "éclairage" : "autres usages"), \(poste ? "poste privé" : "réseau BT public")).",
                   "La section doit aussi vérifier le courant admissible Iz et la protection (calculateur « Section de câble »)."]
        return r
    }
}

// MARK: - Section de câble

struct SectionCable: Calculator {
    let id = "elec.section-cable"
    let title = "Section de câble"
    let category = Cat.electricite
    let summary = "Section minimale d'un circuit selon le calibre de protection, le courant admissible et la chute de tension."
    let references = ["NF C 15-100 § 523 (courants admissibles) — valeurs IEC 60364-5-52 tableaux B.52.2 à B.52.5",
                      "NF C 15-100 § 433 (protection contre les surcharges, In ≤ Iz)",
                      "NF C 15-100 § 525 (chute de tension)",
                      "UTE C 15-105 (méthodes de calcul)"]
    let limits = ["Courants admissibles : méthode de référence choisie, PVC 2 conducteurs chargés (mono) ou 3 (tri), 30 °C",
                  "Facteurs de correction de groupement et de température à appliquer en saisie (k global)",
                  "Protection par disjoncteur (k2 = 1,45) ; pour un fusible gG utiliser le calculateur « Section câble industrie »",
                  "Aluminium : Iz pris égal à 0,78 × Iz cuivre (approximation), sections ≥ 10 mm²",
                  "Chute de tension calculée au calibre In (majorant)"]

    var fields: [Field] {[
        .choice("reseau", "Réseau", [Choice("mono", "Monophasé 230 V"), Choice("tri", "Triphasé 400 V")], "mono", group: "Circuit"),
        .number("in", "Calibre de protection In", unit: "A", 16, min: 1, step: 1, group: "Circuit"),
        .choice("usage", "Usage", [Choice("eclairage", "Éclairage (3 %)"), Choice("autre", "Autres usages (5 %)")], "autre", group: "Circuit"),
        .number("longueur", "Longueur", unit: "m", 25, min: 0.1, step: 1, group: "Circuit"),
        .number("cosphi", "cos φ", unit: "", 1, min: 0.1, max: 1, step: 0.05, group: "Circuit"),
        .choice("materiau", "Âme", [Choice("cuivre", "Cuivre"), Choice("alu", "Aluminium")], "cuivre", group: "Pose"),
        .choice("pose", "Méthode de référence", [
            Choice("B", "B — conduit en apparent ou encastré maçonnerie"),
            Choice("A1", "A1 — conduit dans paroi isolante"),
            Choice("C", "C — fixé sur paroi"),
            Choice("E", "E — chemin de câbles perforé")], "B", group: "Pose"),
        .number("k", "Facteur de correction global k", unit: "", 1, min: 0.3, max: 1.2, step: 0.05, group: "Pose",
                help: "Produit des facteurs température × groupement"),
    ]}

    // Iz cuivre PVC (2 cond. chargés / 3 cond. chargés), IEC 60364-5-52 tableaux B.52.2 (A1), B.52.4 (2 chargés) et B.52.5 (3 chargés).
    // B = méthode B1, E = câble multiconducteur sur chemin perforé.
    // Correction : valeurs B de 150 à 300 mm² rectifiées (300/341/400/458 et 262/296/346/394 A selon B.52.4/B.52.5).
    private static let izCu: [String: [(Double, Double, Double)]] = [
        "A1": [(1.5,14.5,13.5),(2.5,19.5,18),(4,26,24),(6,34,31),(10,46,42),(16,61,56),(25,80,73),(35,99,89),(50,119,108),(70,151,136),(95,182,164),(120,210,188),(150,240,216),(185,273,245),(240,321,286),(300,367,328)],
        "B":  [(1.5,17.5,15.5),(2.5,24,21),(4,32,28),(6,41,36),(10,57,50),(16,76,68),(25,101,89),(35,125,110),(50,151,134),(70,192,171),(95,232,207),(120,269,239),(150,300,262),(185,341,296),(240,400,346),(300,458,394)],
        "C":  [(1.5,19.5,17.5),(2.5,27,24),(4,36,32),(6,46,41),(10,63,57),(16,85,76),(25,112,96),(35,138,119),(50,168,144),(70,213,184),(95,258,223),(120,299,259),(150,344,299),(185,392,341),(240,461,403),(300,530,464)],
        "E":  [(1.5,22,18.5),(2.5,30,25),(4,40,34),(6,51,43),(10,70,60),(16,94,80),(25,119,101),(35,148,126),(50,180,153),(70,232,196),(95,282,238),(120,328,276),(150,379,319),(185,434,364),(240,514,430),(300,593,497)],
    ]

    func compute(_ i: Inputs) -> CalcResult {
        let tri = i.str("reseau") == "tri"
        let alu = i.str("materiau") == "alu"
        let In = i.num("in"), L = i.num("longueur"), k = max(0.1, i.num("k"))
        let cos = min(max(i.num("cosphi"), 0.05), 1), sin = (1 - cos * cos).squareRoot()
        let rho = rho1(i.str("materiau"))
        let b = tri ? 1.0 : 2.0
        let U0 = 230.0
        let lim = i.str("usage") == "eclairage" ? 3.0 : 5.0
        guard In > 0, L > 0 else { return .failure("Calibre et longueur doivent être positifs.") }
        let pose = Self.izCu[i.str("pose")] != nil ? i.str("pose") : "B"
        let table = Self.izCu[pose] ?? []
        // Disjoncteur : condition In ≤ Iz' (k2 = 1,45 → In ≤ Iz). Alu ≈ 0,78 × cuivre.
        let ka = alu ? 0.78 : 1.0

        func iz(_ row: (Double, Double, Double)) -> Double { (tri ? row.2 : row.1) * ka * k }
        func du(_ s: Double) -> Double { 100 * b * (rho * L / s * cos + 0.08e-3 * L * sin) * In / U0 }

        var rows: [[String]] = []
        var chosen: (Double, Double, Double)?
        var hl: Int?
        for row in table {
            if alu && row.0 < 10 { continue }
            let okIz = iz(row) >= In
            let okDu = du(row.0) <= lim
            if chosen == nil && okIz && okDu { chosen = row; hl = rows.count }
            rows.append([Fmt.u(row.0, "mm²"), Fmt.u(iz(row), "A", 1), Fmt.pct(du(row.0), 2),
                         okIz && okDu ? "OK" : (!okIz ? "Iz insuffisant" : "ΔU trop forte")])
        }
        guard let s = chosen else { return .failure("Aucune section jusqu'à 300 mm² ne convient : réduire la longueur ou fractionner le circuit.") }

        let sIz = table.first { (!alu || $0.0 >= 10) && iz($0) >= In }?.0 ?? s.0
        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Section retenue", value: Fmt.n(s.0), unit: "mm²", highlight: true),
            KeyResult(label: "Courant admissible Iz corrigé", value: Fmt.n(iz(s), 1), unit: "A"),
            KeyResult(label: "Chute de tension à In", value: Fmt.n(du(s.0), 2), unit: "%"),
            KeyResult(label: "Section mini thermique", value: Fmt.n(sIz), unit: "mm²"),
        ]
        r.checks = [
            checkGE("Courant admissible Iz ≥ In", iz(s), In, unit: "A", decimals: 1),
            checkLE("Chute de tension ΔU", du(s.0), lim, unit: "%", decimals: 2),
        ]
        r.steps = [
            Step(label: "Condition de protection contre les surcharges (disjoncteur)", formula: "In ≤ Iz × k",
                 substituted: "\(Fmt.n(In)) A ≤ \(Fmt.n(tri ? s.2 : s.1, 1))\(alu ? " × 0,78" : "") × \(Fmt.n(k, 2))",
                 result: "Iz' = \(Fmt.n(iz(s), 1)) A"),
            Step(label: "Chute de tension à In", formula: "ΔU = 100 × b × (ρ1 L/S cos φ + λ L sin φ) × In / U0",
                 substituted: "ΔU = 100 × \(Fmt.n(b,0)) × (\(Fmt.n(rho,4)) × \(Fmt.n(L)) / \(Fmt.n(s.0)) × \(Fmt.n(cos,2)) + …) × \(Fmt.n(In)) / 230",
                 result: "ΔU = \(Fmt.n(du(s.0), 2)) %"),
        ]
        r.tables = [ResultTable(title: "Sections candidates (méthode \(pose))", headers: ["Section", "Iz corrigé", "ΔU", "Statut"], rows: rows, highlightRow: hl)]
        if !tri && In <= 32 {
            r.notes = ["Rappel NF C 15-100 § 771 (logement) : 1,5 mm² → disjoncteur 16 A, 2,5 mm² → disjoncteur 20 A, 6 mm² → disjoncteur 32 A ; vérifier la section minimale du circuit type (calculateur « Longueur maximale — circuits du logement »)."]
        }
        return r
    }
}

// MARK: - Puissance triphasée

struct PuissanceTri: Calculator {
    let id = "elec.puissance"
    let title = "Puissance et intensité"
    let category = Cat.electricite
    let summary = "Conversion puissance ↔ intensité en mono ou triphasé, puissances active, réactive et apparente."
    let references = ["Relations électrotechniques usuelles (P = √3 U I cos φ)"]

    var fields: [Field] {[
        .choice("reseau", "Réseau", [Choice("mono", "Monophasé"), Choice("tri", "Triphasé")], "tri"),
        .number("u", "Tension U (entre phases en tri)", unit: "V", 400, min: 1),
        .choice("mode", "Je connais", [Choice("p", "La puissance active P"), Choice("i", "L'intensité I")], "p"),
        .number("p", "Puissance active P", unit: "kW", 10, min: 0),
        .number("i", "Intensité I", unit: "A", 16, min: 0),
        .number("cosphi", "cos φ", unit: "", 0.9, min: 0.05, max: 1, step: 0.05),
        .number("rendement", "Rendement η (moteur)", unit: "%", 100, min: 1, max: 100),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let tri = i.str("reseau") == "tri"
        let U = i.num("u"), cos = min(i.num("cosphi"), 1), eta = min(i.num("rendement"), 100) / 100
        let kk = tri ? 3.0.squareRoot() : 1.0
        guard U > 0, cos > 0, eta > 0 else { return .failure("Tension, cos φ et rendement doivent être positifs.") }
        var P = i.num("p") * 1000, I = i.num("i")
        if i.str("mode") == "p" { I = P / (kk * U * cos * eta) } else { P = kk * U * I * cos * eta }
        let S = kk * U * I, Q = S * (1 - cos * cos).squareRoot()
        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Intensité I", value: Fmt.n(I, 2), unit: "A", highlight: i.str("mode") == "p"),
            KeyResult(label: "Puissance utile P", value: Fmt.n(P / 1000, 2), unit: "kW", highlight: i.str("mode") == "i"),
            KeyResult(label: "Puissance apparente S", value: Fmt.n(S / 1000, 2), unit: "kVA"),
            KeyResult(label: "Puissance réactive Q", value: Fmt.n(Q / 1000, 2), unit: "kvar"),
        ]
        r.steps = [Step(label: "Relation puissance / intensité",
                        formula: tri ? "P = √3 × U × I × cos φ × η" : "P = U × I × cos φ × η",
                        substituted: "\(Fmt.n(P/1000,2)) kW = \(tri ? "1,732 × " : "")\(Fmt.n(U)) × \(Fmt.n(I,2)) × \(Fmt.n(cos,2)) × \(Fmt.n(eta,2))",
                        result: "I = \(Fmt.n(I, 2)) A")]
        if eta < 1 { r.notes = ["Avec η < 100 %, P est la puissance utile (mécanique) ; la puissance absorbée vaut P / η = \(Fmt.n(P / eta / 1000, 2)) kW."] }
        return r
    }
}

// MARK: - Longueur maximale — circuits du logement

/// Circuits types NF C 15-100 partie 7-771 (logement) et 7-722 (IRVE).
private struct CircuitType {
    let id: String, label: String, section: Double, inMax: Double, ddr: String
}
private let circuitsTypes: [CircuitType] = [
    CircuitType(id: "eclairage", label: "Éclairage (8 points max)", section: 1.5, inMax: 16, ddr: "30 mA type AC (A conseillé)"),
    CircuitType(id: "prises15", label: "Prises 16 A (8 socles max)", section: 1.5, inMax: 16, ddr: "30 mA type AC (A conseillé)"),
    CircuitType(id: "prises25", label: "Prises 16 A (12 socles max)", section: 2.5, inMax: 20, ddr: "30 mA type AC (A conseillé)"),
    CircuitType(id: "commandees", label: "Prises commandées", section: 1.5, inMax: 16, ddr: "30 mA type AC (A conseillé)"),
    CircuitType(id: "volets", label: "Volets roulants", section: 1.5, inMax: 16, ddr: "30 mA type AC (A conseillé)"),
    CircuitType(id: "plaque", label: "Plaque de cuisson / cuisinière mono", section: 6, inMax: 32, ddr: "30 mA type A"),
    CircuitType(id: "cuisinetri", label: "Cuisinière / plaque triphasée", section: 2.5, inMax: 20, ddr: "30 mA type A"),
    CircuitType(id: "four", label: "Four (circuit spécialisé)", section: 2.5, inMax: 20, ddr: "30 mA type AC (A conseillé)"),
    CircuitType(id: "lavelinge", label: "Lave-linge", section: 2.5, inMax: 20, ddr: "30 mA type A"),
    CircuitType(id: "lavevaisselle", label: "Lave-vaisselle", section: 2.5, inMax: 20, ddr: "30 mA type AC (A conseillé)"),
    CircuitType(id: "sechelinge", label: "Sèche-linge", section: 2.5, inMax: 20, ddr: "30 mA type AC (A conseillé)"),
    CircuitType(id: "congel", label: "Congélateur (prise dédiée)", section: 2.5, inMax: 20, ddr: "30 mA (type Hpi/Si conseillé)"),
    CircuitType(id: "ce", label: "Chauffe-eau électrique", section: 2.5, inMax: 20, ddr: "30 mA type AC (A conseillé)"),
    CircuitType(id: "chauf35", label: "Chauffage ≤ 3 500 W (230 V)", section: 1.5, inMax: 16, ddr: "30 mA type AC (A conseillé)"),
    CircuitType(id: "chauf45", label: "Chauffage ≤ 4 500 W (230 V)", section: 2.5, inMax: 20, ddr: "30 mA type AC (A conseillé)"),
    CircuitType(id: "vmc", label: "VMC", section: 1.5, inMax: 2, ddr: "30 mA type AC (A conseillé)"),
    CircuitType(id: "ve", label: "Borne de recharge VE 7,4 kW (32 A)", section: 10, inMax: 40, ddr: "30 mA type A-EV ou B (7-722)"),
]

struct LongueurMaxResidentiel: Calculator {
    let id = "elec.longueur-max"
    let title = "Longueur maximale — circuits du logement"
    let category = Cat.electricite
    let summary = "Longueur maximale d'un circuit résidentiel pour respecter la chute de tension, avec rappel des 17 circuits types NF C 15-100."
    let references = ["NF C 15-100 § 525 (chutes de tension : 3 % éclairage, 5 % autres usages)",
                      "NF C 15-100 partie 7-771 (locaux d'habitation, sections et protections des circuits)",
                      "NF C 15-100 partie 7-722 (alimentation des véhicules électriques)",
                      "UTE C 15-105 § C.5 (ρ1 = 1,25 ρ0)"]
    let limits = ["Formule simplifiée sans réactance (cos φ = 1), valable pour les sections domestiques ≤ 16 mm²",
                  "Longueur aller du circuit (le facteur k tient compte du retour en monophasé)",
                  "Les sections et calibres du tableau sont les minima / maxima usuels ; une note de calcul spécifique peut imposer davantage"]

    var fields: [Field] {
        var cs = circuitsTypes.map { Choice($0.id, "\($0.label) — \(Fmt.n($0.section)) mm² / \(Fmt.n($0.inMax)) A") }
        cs.append(Choice("autre", "Autre circuit (sans vérification de circuit type)"))
        return [
            .choice("circuit", "Circuit type", cs, "eclairage", group: "Circuit"),
            .choice("reseau", "Réseau", [Choice("mono", "Monophasé 230 V"), Choice("tri", "Triphasé 400 V")], "mono", group: "Circuit"),
            .number("in", "Calibre du disjoncteur In", unit: "A", 16, min: 1, step: 1, group: "Circuit"),
            .number("ib", "Courant de calcul I", unit: "A", 10, min: 0.1, step: 1, group: "Circuit",
                    help: "Courant d'emploi réellement appelé (IB). Saisir In pour un calcul majorant."),
            .choice("limite", "Chute admissible", [Choice("3", "3 % — éclairage (réseau BT public)"), Choice("5", "5 % — autres usages (réseau BT public)"),
                                                   Choice("6", "6 % — éclairage (poste privé)"), Choice("8", "8 % — autres usages (poste privé)")], "3", group: "Circuit"),
            .number("amont", "Chute en amont", unit: "%", 0, min: 0, step: 0.5, group: "Circuit"),
            .choice("materiau", "Âme", [Choice("cuivre", "Cuivre (ρ1 = 0,0225)"), Choice("alu", "Aluminium (ρ1 = 0,036)")], "cuivre", group: "Câble"),
            .choice("section", "Section S", sectionsNormalisees.prefix(9).map { Choice(String($0), "\(Fmt.n($0)) mm²") }, "1.5", group: "Câble"),
            .number("longueur", "Longueur prévue (0 = non vérifiée)", unit: "m", 0, min: 0, step: 1, group: "Câble"),
        ]
    }

    func compute(_ i: Inputs) -> CalcResult {
        let tri = i.str("reseau") == "tri"
        let k = tri ? 3.0.squareRoot() : 2.0
        let U = tri ? 400.0 : 230.0
        let rho = rho1(i.str("materiau"))
        let S = Double(i.str("section")) ?? 0
        let I = i.num("ib"), In = i.num("in")
        let lim = Double(i.str("limite")) ?? 3
        let amont = i.num("amont")
        guard S > 0, I > 0, In > 0 else { return .failure("Section, courant et calibre doivent être positifs.") }
        guard lim > amont else { return .failure("La chute en amont consomme déjà toute la chute admissible.") }
        let u = (lim - amont) / 100 * U
        func lmax(_ s: Double, _ cur: Double) -> Double { u * s / (k * rho * cur) }
        let L = lmax(S, I), LIn = lmax(S, In)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Longueur maximale", value: Fmt.n(L, 0), unit: "m", highlight: true),
            KeyResult(label: "Chute admissible u", value: Fmt.n(u, 2), unit: "V"),
            KeyResult(label: "Longueur max au calibre In", value: Fmt.n(LIn, 0), unit: "m"),
        ]
        let ct = circuitsTypes.first { $0.id == i.str("circuit") }
        if let ct {
            r.checks.append(checkGE("Section ≥ section mini du circuit « \(ct.label) »", S, ct.section, unit: "mm²"))
            r.checks.append(checkLE("Calibre In ≤ calibre maxi du circuit", In, ct.inMax, unit: "A"))
        }
        r.checks.append(checkLE("Courant de calcul I ≤ In", I, In, unit: "A"))
        let Lp = i.num("longueur")
        if Lp > 0 { r.checks.append(checkLE("Longueur prévue ≤ Lmax", Lp, L, unit: "m", decimals: 0, warnAbove: 0.9)) }
        if i.str("materiau") == "alu" && S < 10 {
            r.checks.append(Check(label: "Aluminium : section ≥ 10 mm²", computed: Fmt.u(S, "mm²"), limit: "≥ 10 mm²", status: .fail))
        }

        r.steps = [
            Step(label: "Chute de tension disponible", formula: "u = (ΔU% − ΔU amont) / 100 × U",
                 substituted: "u = (\(Fmt.n(lim)) − \(Fmt.n(amont))) / 100 × \(Fmt.n(U))", result: "u = \(Fmt.n(u, 2)) V"),
            Step(label: "Longueur maximale (k = 2 en mono, √3 en tri)", formula: "Lmax = u × S / (k × ρ1 × I)",
                 substituted: "Lmax = \(Fmt.n(u, 2)) × \(Fmt.n(S)) / (\(Fmt.n(k, 3)) × \(Fmt.n(rho, 4)) × \(Fmt.n(I)))",
                 result: "Lmax = \(Fmt.n(L, 1)) m"),
        ]
        var rows: [[String]] = []
        var hl: Int?
        for s in sectionsNormalisees.prefix(9) {
            if abs(s - S) < 0.01 { hl = rows.count }
            rows.append([Fmt.u(s, "mm²"), Fmt.u(lmax(s, I), "m", 0), Fmt.u(lmax(s, In), "m", 0)])
        }
        r.tables = [
            ResultTable(title: "Longueurs maximales par section (\(Fmt.n(lim)) %, \(tri ? "tri 400 V" : "mono 230 V"))",
                        headers: ["Section", "Lmax à I = \(Fmt.n(I)) A", "Lmax à In = \(Fmt.n(In)) A"], rows: rows, highlightRow: hl),
            ResultTable(title: "Circuits types NF C 15-100 (logement, cuivre)",
                        headers: ["Circuit", "Section mini", "Disjoncteur maxi", "Protection différentielle"],
                        rows: circuitsTypes.map { [$0.label, Fmt.u($0.section, "mm²"), Fmt.u($0.inMax, "A"), $0.ddr] },
                        highlightRow: circuitsTypes.firstIndex { $0.id == i.str("circuit") }),
        ]
        r.notes = [
            "Chauffage : 4 mm² / 25 A jusqu'à 5 750 W et 6 mm² / 32 A jusqu'à 7 250 W en 230 V.",
            "Borne VE 7,4 kW (32 A) : circuit dédié 10 mm² protégé par disjoncteur 40 A, DDR 30 mA type A-EV ou B (NF C 15-100 7-722) ; prise renforcée 16 A : 2,5 mm² / 20 A.",
            "Types de DDR selon NF C 15-100 amendement A5 : type A obligatoire pour plaque de cuisson et lave-linge ; la révision 2024 de la norme généralise le type A — vérifier la version applicable au chantier.",
        ]
        return r
    }
}

// MARK: - Section de câble industrie (UTE C 15-105)

struct SectionIndustrie: Calculator {
    let id = "elec.section-industrie"
    let title = "Section câble industrie (UTE C 15-105)"
    let category = Cat.electricite
    let summary = "Détermination complète d'une canalisation : lettre de sélection, facteurs K1, K2, K3, courant admissible Iz et chute de tension."
    let references = ["NF C 15-100 § 523, tableau 52H (courants admissibles, lettres B, C, E, F)",
                      "NF C 15-100 § 433 (In ≤ Iz pour disjoncteur, Iz ≥ k3 × In pour fusible gG)",
                      "IEC 60364-5-52 tableaux B.52.14 (température), B.52.17 et B.52.20 (groupement, couches), annexe E (harmoniques)",
                      "UTE C 15-105 § B et C (méthode de détermination des sections)",
                      "NF C 15-100 § 525 (chute de tension)"]
    let limits = ["Câbles posés à l'air (lettres B, C, E, F) ; pose enterrée (lettre D, tableau 52J) non traitée",
                  "Facteurs K2 pour câbles jointifs ; au-delà de 9 circuits en couche simple, pas de réduction supplémentaire",
                  "Harmoniques : taux d'harmonique 3 limité à 33 % (au-delà, dimensionner sur le courant de neutre)",
                  "Contraintes thermiques de court-circuit et longueur protégée à vérifier séparément (calculateur Icc)"]

    var fields: [Field] {[
        .choice("reseau", "Réseau", [Choice("mono", "Monophasé 230 V (2 conducteurs chargés)"), Choice("tri", "Triphasé 400 V (3 conducteurs chargés)")], "tri", group: "Circuit"),
        .number("ib", "Courant d'emploi IB", unit: "A", 100, min: 0.1, step: 1, group: "Circuit"),
        .number("cosphi", "cos φ", unit: "", 0.85, min: 0.1, max: 1, step: 0.05, group: "Circuit"),
        .number("longueur", "Longueur L", unit: "m", 80, min: 0.1, step: 1, group: "Circuit"),
        .choice("limite", "Chute admissible", [Choice("3", "3 % (éclairage, BT public)"), Choice("5", "5 % (autres, BT public)"),
                                               Choice("6", "6 % (éclairage, poste privé)"), Choice("8", "8 % (autres, poste privé)")], "5", group: "Circuit"),
        .number("amont", "Chute en amont", unit: "%", 0, min: 0, step: 0.5, group: "Circuit"),
        .choice("protection", "Protection", [Choice("disj", "Disjoncteur"), Choice("fus", "Fusible gG")], "disj", group: "Protection"),
        .number("in", "Calibre In (0 = calibre normalisé ≥ IB)", unit: "A", 0, min: 0, step: 1, group: "Protection"),
        .choice("materiau", "Âme", [Choice("cuivre", "Cuivre"), Choice("alu", "Aluminium")], "cuivre", group: "Câble"),
        .choice("isolant", "Isolant", [Choice("pvc", "PVC (70 °C)"), Choice("pr", "PR / EPR (90 °C)")], "pr", group: "Câble"),
        .choice("lettre", "Lettre de sélection (mode de pose)", [
            Choice("B", "B — sous conduit, goulotte, vide de construction"),
            Choice("C", "C — fixé sur paroi, câble multiconducteur"),
            Choice("E", "E — câble multiconducteur sur chemin perforé, échelle, à l'air libre"),
            Choice("F", "F — câbles monoconducteurs sur chemin perforé, à l'air libre")], "E", group: "Pose"),
        .number("temp", "Température ambiante", unit: "°C", 40, min: 10, max: 80, step: 5, group: "Pose"),
        .choice("dispo", "Disposition des circuits groupés", [
            Choice("faisceau", "Enfermés, en faisceau, noyés"),
            Choice("paroi", "Simple couche sur mur ou plancher"),
            Choice("plafond", "Simple couche au plafond"),
            Choice("perfore", "Simple couche sur chemin perforé"),
            Choice("echelle", "Simple couche sur échelle à câbles, corbeaux")], "perfore", group: "Pose"),
        .number("ncircuits", "Nombre de circuits jointifs", unit: "", 3, min: 1, max: 20, step: 1, group: "Pose"),
        .choice("couches", "Nombre de couches (chemins de câbles)", [Choice("1", "1"), Choice("2", "2"), Choice("3", "3"),
                                                                     Choice("4", "4 ou 5"), Choice("6", "6 à 8"), Choice("9", "9 et plus")], "1", group: "Pose"),
        .choice("harmo", "Taux d'harmonique 3 (tri + neutre)", [Choice("0", "0 à 15 %"), Choice("15", "15 à 33 % (facteur 0,86)")], "0", group: "Pose"),
        .number("kplus", "Facteur complémentaire", unit: "", 1, min: 0.3, max: 1, step: 0.05, group: "Pose",
                help: "Autre réduction éventuelle (rayonnement solaire, conduit dans paroi isolante…)"),
    ]}

    // K1 : température ambiante (IEC 60364-5-52 tableau B.52.14 / NF C 15-100 tableau 52K)
    private static let tK: [Double] = [10, 15, 20, 25, 30, 35, 40, 45, 50, 55, 60, 65, 70, 75, 80]
    private static let k1PVC: [Double] = [1.22, 1.17, 1.12, 1.06, 1.00, 0.94, 0.87, 0.79, 0.71, 0.61, 0.50]
    private static let k1PR: [Double] = [1.15, 1.12, 1.08, 1.04, 1.00, 0.96, 0.91, 0.87, 0.82, 0.76, 0.71, 0.65, 0.58, 0.50, 0.41]
    // K2 : groupement, n = 1…9, 12, 16, 20 circuits (IEC 60364-5-52 tableau B.52.17 / NF C 15-100 tableau 52N)
    private static let nK2: [Double] = [1, 2, 3, 4, 5, 6, 7, 8, 9, 12, 16, 20]
    private static let k2: [String: [Double]] = [
        "faisceau": [1.00, 0.80, 0.70, 0.65, 0.60, 0.57, 0.54, 0.52, 0.50, 0.45, 0.41, 0.38],
        "paroi":    [1.00, 0.85, 0.79, 0.75, 0.73, 0.72, 0.72, 0.71, 0.70],
        "plafond":  [0.95, 0.81, 0.72, 0.68, 0.66, 0.64, 0.63, 0.62, 0.61],
        "perfore":  [1.00, 0.88, 0.82, 0.77, 0.75, 0.73, 0.73, 0.72, 0.72],
        "echelle":  [1.00, 0.87, 0.82, 0.80, 0.80, 0.79, 0.79, 0.78, 0.78],
    ]
    // Facteur nombre de couches (NF C 15-100 tableau 52O, guide UTE C 15-105)
    private static let kCouches: [String: Double] = ["1": 1.00, "2": 0.80, "3": 0.73, "4": 0.70, "6": 0.68, "9": 0.66]

    func compute(_ i: Inputs) -> CalcResult {
        let tri = i.str("reseau") == "tri"
        let alu = i.str("materiau") == "alu"
        let pr = i.str("isolant") == "pr"
        let lettre = col52H[i.str("lettre")] != nil ? i.str("lettre") : "E"
        let IB = i.num("ib"), L = i.num("longueur")
        let cos = min(max(i.num("cosphi"), 0.05), 1), sin = (1 - cos * cos).squareRoot()
        let theta = i.num("temp")
        let lim = Double(i.str("limite")) ?? 5, amont = i.num("amont")
        guard IB > 0, L > 0 else { return .failure("Courant d'emploi et longueur doivent être positifs.") }
        let thetaMax = pr ? 80.0 : 60.0
        guard theta >= 10, theta <= thetaMax else { return .failure("Température ambiante hors du tableau (10 à \(Fmt.n(thetaMax)) °C pour l'isolant choisi).") }

        // Calibre
        var In = i.num("in")
        if In <= 0 {
            guard let c = calibreSuperieur(IB) else { return .failure("Courant d'emploi supérieur au plus grand calibre tabulé (1 250 A).") }
            In = c
        }
        let fusible = i.str("protection") == "fus"
        let k3f: Double = fusible ? (In <= 10 ? 1.31 : (In <= 25 ? 1.21 : 1.10)) : 1.0
        let Iz0 = k3f * In   // courant admissible requis avant correction

        // Facteurs de correction
        let K1 = interp(theta, Array(Self.tK.prefix((pr ? Self.k1PR : Self.k1PVC).count)), pr ? Self.k1PR : Self.k1PVC)
        let k2row = Self.k2[i.str("dispo")] ?? Self.k2["perfore"] ?? [1]
        let n = max(1, i.num("ncircuits").rounded(.up))
        var K2 = k2row.last ?? 1
        for (idx, nn) in Self.nK2.enumerated() where idx < k2row.count && n <= nn { K2 = k2row[idx]; break }
        let surChemin = lettre == "E" || lettre == "F"
        let kc = surChemin ? (Self.kCouches[i.str("couches")] ?? 1) : 1
        let kh = (tri && i.str("harmo") == "15") ? 0.86 : 1.0
        let kplus = min(max(i.num("kplus"), 0.1), 1)
        let K3 = kc * kh * kplus
        let K = K1 * K2 * K3
        guard K > 0 else { return .failure("Facteur de correction nul.") }
        let IzReq = Iz0 / K

        let rho = rho1(i.str("materiau"))
        let b = tri ? 1.0 : 2.0
        let U0 = 230.0
        func du(_ s: Double) -> Double { 100 * b * (rho * L / s * cos + 0.08e-3 * L * sin) * IB / U0 + amont }

        var rows: [[String]] = []
        var chosen: (s: Double, iz: Double)?
        var hl: Int?
        var sTherm: Double?
        for s in sectionsNormalisees {
            guard let iz = iz52H(alu: alu, lettre: lettre, pr: pr, troisCharges: tri, section: s) else { continue }
            let okIz = iz >= IzReq, okDu = du(s) <= lim
            if sTherm == nil && okIz { sTherm = s }
            if chosen == nil && okIz && okDu { chosen = (s, iz); hl = rows.count }
            rows.append([Fmt.u(s, "mm²"), Fmt.u(iz, "A", 1), Fmt.u(iz * K, "A", 1), Fmt.pct(du(s), 2),
                         okIz && okDu ? "OK" : (!okIz ? "Iz insuffisant" : "ΔU trop forte")])
        }
        guard let c = chosen else {
            return .failure("Aucune section tabulée ne convient (Iz requis \(Fmt.n(IzReq, 0)) A) : mettre des câbles en parallèle, changer le mode de pose ou réduire la longueur.")
        }
        let IzCorr = c.iz * K

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Section retenue", value: Fmt.n(c.s), unit: "mm²", highlight: true),
            KeyResult(label: "Calibre de protection In", value: Fmt.n(In), unit: "A"),
            KeyResult(label: "Facteur global K = K1·K2·K3", value: Fmt.n(K, 3)),
            KeyResult(label: "Courant admissible fictif I'z requis", value: Fmt.n(IzReq, 1), unit: "A"),
            KeyResult(label: "Iz corrigé de la section", value: Fmt.n(IzCorr, 1), unit: "A"),
            KeyResult(label: "Chute de tension (amont inclus)", value: Fmt.n(du(c.s), 2), unit: "%"),
            KeyResult(label: "Section mini thermique", value: Fmt.n(sTherm ?? c.s), unit: "mm²"),
        ]
        r.checks = [
            checkLE("IB ≤ In", IB, In, unit: "A"),
            checkGE(fusible ? "Iz corrigé ≥ k3 × In (fusible gG)" : "Iz corrigé ≥ In (disjoncteur)", IzCorr, Iz0, unit: "A", decimals: 1),
            checkLE("Chute de tension ΔU", du(c.s), lim, unit: "%", decimals: 2, warnAbove: 0.9),
        ]
        let col = (pr ? "PR" : "PVC") + (tri ? "3" : "2")
        r.steps = [
            Step(label: "Calibre de la protection", formula: "IB ≤ In" + (fusible ? " ; fusible gG : Iz ≥ k3 × In" : " ; disjoncteur : Iz ≥ In"),
                 substituted: "IB = \(Fmt.n(IB)) A → In = \(Fmt.n(In)) A" + (fusible ? " ; k3 = \(Fmt.n(k3f, 2))" : ""),
                 result: "Iz mini = \(Fmt.n(Iz0, 1)) A"),
            Step(label: "K1 — température ambiante \(Fmt.n(theta)) °C, isolant \(pr ? "PR" : "PVC")", formula: "K1 (tableau 52K)", result: "K1 = \(Fmt.n(K1, 3))"),
            Step(label: "K2 — groupement de \(Fmt.n(n, 0)) circuit(s)", formula: "K2 (tableau 52N, \(i.choiceLabel("dispo")))", result: "K2 = \(Fmt.n(K2, 2))"),
            Step(label: "K3 — facteurs complémentaires", formula: "K3 = k couches × k harmoniques × k complémentaire",
                 substituted: "K3 = \(Fmt.n(kc, 2)) × \(Fmt.n(kh, 2)) × \(Fmt.n(kplus, 2))", result: "K3 = \(Fmt.n(K3, 3))"),
            Step(label: "Courant admissible fictif", formula: "I'z = Iz mini / (K1 × K2 × K3)",
                 substituted: "I'z = \(Fmt.n(Iz0, 1)) / (\(Fmt.n(K1, 3)) × \(Fmt.n(K2, 2)) × \(Fmt.n(K3, 3)))",
                 result: "I'z = \(Fmt.n(IzReq, 1)) A → tableau 52H lettre \(lettre), colonne \(col)"),
            Step(label: "Chute de tension à IB", formula: "ΔU = 100 × b × (ρ1 L/S cos φ + λ L sin φ) × IB / U0 + ΔU amont",
                 substituted: "ΔU = 100 × \(Fmt.n(b, 0)) × (\(Fmt.n(rho, 4)) × \(Fmt.n(L)) / \(Fmt.n(c.s)) × \(Fmt.n(cos, 2)) + 0,00008 × \(Fmt.n(L)) × \(Fmt.n(sin, 2))) × \(Fmt.n(IB)) / 230 + \(Fmt.n(amont))",
                 result: "ΔU = \(Fmt.n(du(c.s), 2)) %"),
        ]
        r.tables = [ResultTable(title: "Sections candidates — lettre \(lettre), \(col), \(alu ? "aluminium" : "cuivre")",
                                headers: ["Section", "Iz tableau", "Iz corrigé", "ΔU", "Statut"], rows: rows, highlightRow: hl)]
        r.notes = ["Section du neutre : égale à la section des phases si taux d'harmonique 3 > 15 % ou S ≤ 16 mm² Cu (NF C 15-100 § 524.2).",
                   "Vérifier ensuite la tenue au court-circuit et la longueur maximale protégée (calculateur « Courant de court-circuit »)."]
        if alu { r.notes.append("Aluminium : section minimale 10 mm² retenue (tableau 52H aluminium).") }
        return r
    }
}
