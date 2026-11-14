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
                  "Protection par disjoncteur (k2 = 1,45) ; pour un fusible gG utiliser le calculateur « Section de câble en industrie »",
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
    let title = "Section de câble en industrie"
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

// MARK: - Courant de court-circuit (méthode des impédances)

struct CourantCourtCircuit: Calculator {
    let id = "elec.icc"
    let title = "Courant de court-circuit en bout de ligne"
    let category = Cat.electricite
    let summary = "Icc triphasé maximal et Icc minimal phase-neutre en bout de câble par la méthode des impédances, vérification du pouvoir de coupure et de la longueur protégée."
    let references = ["UTE C 15-105 annexe D (méthode des impédances, facteurs m = 1,05, cmax = 1,05, cmin = 0,95)",
                      "NF EN 60909-0 (calcul des courants de court-circuit)",
                      "NF C 15-100 § 434 (protection contre les courts-circuits) et § 411.4 (schéma TN, coupure automatique)",
                      "NF EN 60898-1 (courbes B, C, D des disjoncteurs)"]
    let limits = ["Réseau 230/400 V, transformateur HTA/BT ou Icc amont connu au point d'origine du câble",
                  "Rapport Rt / Xt du transformateur pris à 0,31 ; Ra = 0,1 Xa pour le réseau HTA",
                  "Impédances des jeux de barres et appareillages négligées (sécurité pour Icc max, défavorable pour Icc min faible)",
                  "Icc max calculé avec ρ0 (20 °C), Icc min et longueur protégée avec ρ1 = 1,25 ρ0",
                  "Longueur protégée : méthode conventionnelle (0,8 U0) du schéma TN"]

    var fields: [Field] {[
        .choice("amont", "Source amont", [Choice("transfo", "Transformateur HTA/BT"), Choice("icc", "Icc connu à l'origine du câble")], "transfo", group: "Source"),
        .number("sn", "Puissance du transformateur Sn", unit: "kVA", 630, min: 25, step: 50, group: "Source"),
        .number("ucc", "Tension de court-circuit ucc", unit: "%", 4, min: 1, max: 10, step: 0.5, group: "Source"),
        .number("scc", "Puissance de court-circuit HTA", unit: "MVA", 500, min: 10, step: 50, group: "Source"),
        .number("iccamont", "Icc triphasé à l'origine (si connu)", unit: "kA", 10, min: 0.1, step: 1, group: "Source"),
        .choice("materiau", "Âme", [Choice("cuivre", "Cuivre"), Choice("alu", "Aluminium")], "cuivre", group: "Câble"),
        .number("sph", "Section des phases Sph", unit: "mm²", 95, min: 1.5, group: "Câble"),
        .number("sn2", "Section du neutre SN", unit: "mm²", 95, min: 1.5, group: "Câble"),
        .number("spe", "Section du conducteur PE", unit: "mm²", 50, min: 1.5, group: "Câble"),
        .number("longueur", "Longueur L", unit: "m", 50, min: 0.1, step: 1, group: "Câble"),
        .number("in", "Calibre du disjoncteur In", unit: "A", 160, min: 1, step: 1, group: "Protection"),
        .choice("courbe", "Déclencheur magnétique", [Choice("B", "Courbe B (3 à 5 In)"), Choice("C", "Courbe C (5 à 10 In)"),
                                                    Choice("D", "Courbe D (10 à 20 In)"), Choice("reg", "Réglable (Im saisi)")], "reg", group: "Protection"),
        .number("imreg", "Seuil magnétique Im (si réglable)", unit: "× In", 10, min: 1.5, max: 20, step: 0.5, group: "Protection"),
        .number("pdc", "Pouvoir de coupure Icu", unit: "kA", 36, min: 1, step: 1, group: "Protection"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let m = 1.05, cmax = 1.05, cmin = 0.95
        let Un = 400.0, U0 = 230.0
        let rho0 = i.str("materiau") == "alu" ? 0.036 / 1.25 : 0.0225 / 1.25   // Ω·mm²/m à 20 °C
        let rhoMin = rho1(i.str("materiau"))
        let L = i.num("longueur"), Sph = i.num("sph"), SN = i.num("sn2"), Spe = i.num("spe")
        let In = i.num("in")
        guard L > 0, Sph > 0, SN > 0, Spe > 0, In > 0 else { return .failure("Longueur, sections et calibre doivent être positifs.") }

        // Impédances amont (mΩ)
        var Ra = 0.0, Xa = 0.0
        var stepsAmont: [Step] = []
        if i.str("amont") == "transfo" {
            let Sn = i.num("sn") * 1000, ucc = i.num("ucc"), Scc = i.num("scc") * 1e6
            guard Sn > 0, ucc > 0, Scc > 0 else { return .failure("Puissance, ucc et Scc doivent être positifs.") }
            let Zq = (m * Un) * (m * Un) / Scc * 1000
            let Xq = 0.995 * Zq, Rq = 0.1 * Xq
            let Zt = (m * Un) * (m * Un) / Sn * ucc / 100 * 1000
            let Xt = Zt / (1 + 0.31 * 0.31).squareRoot(), Rt = 0.31 * Xt
            Ra = Rq + Rt; Xa = Xq + Xt
            stepsAmont = [
                Step(label: "Réseau HTA ramené au secondaire", formula: "Zq = (m × Un)² / Scc ; Xq = 0,995 Zq ; Rq = 0,1 Xq",
                     substituted: "Zq = (1,05 × 400)² / \(Fmt.n(Scc / 1e6)) MVA", result: "Rq = \(Fmt.n(Rq, 3)) mΩ ; Xq = \(Fmt.n(Xq, 3)) mΩ"),
                Step(label: "Transformateur", formula: "Zt = (m × Un)² / Sn × ucc / 100 ; Rt = 0,31 Xt",
                     substituted: "Zt = (1,05 × 400)² / \(Fmt.n(Sn / 1000)) kVA × \(Fmt.n(ucc)) / 100", result: "Zt = \(Fmt.n(Zt, 2)) mΩ ; Rt = \(Fmt.n(Rt, 2)) mΩ ; Xt = \(Fmt.n(Xt, 2)) mΩ"),
            ]
        } else {
            let Icc0 = i.num("iccamont") * 1000
            guard Icc0 > 0 else { return .failure("Icc amont doit être positif.") }
            let Za = cmax * m * U0 / Icc0 * 1000
            Xa = 0.95 * Za; Ra = 0.31 * Za
            stepsAmont = [Step(label: "Impédance amont déduite de l'Icc à l'origine", formula: "Za = cmax × m × U0 / Icc ; Xa ≈ 0,95 Za ; Ra ≈ 0,31 Za",
                               substituted: "Za = 1,05 × 1,05 × 230 / \(Fmt.n(Icc0))", result: "Za = \(Fmt.n(Za, 2)) mΩ")]
        }
        let Za = (Ra * Ra + Xa * Xa).squareRoot()
        let Icc0 = cmax * m * U0 / Za   // kA (mΩ)

        // Câble (mΩ)
        let lam = 0.08   // mΩ/m
        let Rc = rho0 * L / Sph * 1000, Xc = lam * L
        let R3 = Ra + Rc, X3 = Xa + Xc
        let Ik3 = cmax * m * U0 / (R3 * R3 + X3 * X3).squareRoot()   // kA
        let RphMin = rhoMin * L / Sph * 1000, RnMin = rhoMin * L / SN * 1000
        let R1 = Ra + RphMin + RnMin, X1 = Xa + 2 * Xc
        let Ik1 = cmin * m * U0 / (R1 * R1 + X1 * X1).squareRoot()     // kA

        // Seuil magnétique (borne haute de la plage, valeur défavorable)
        let kIm: Double
        switch i.str("courbe") {
        case "B": kIm = 5
        case "C": kIm = 10
        case "D": kIm = 20
        default: kIm = max(1, i.num("imreg"))
        }
        let Im = kIm * In
        let mPE = Sph / Spe
        let LmaxTN = 0.8 * U0 * Sph / (rhoMin * (1 + mPE) * Im)
        let LmaxCC = 0.8 * U0 * Sph / (rhoMin * (1 + Sph / SN) * Im)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Icc triphasé max en bout de ligne", value: Fmt.n(Ik3, 2), unit: "kA", highlight: true),
            KeyResult(label: "Icc triphasé à l'origine du câble", value: Fmt.n(Icc0, 2), unit: "kA"),
            KeyResult(label: "Icc mini phase-neutre en bout", value: Fmt.n(Ik1, 2), unit: "kA"),
            KeyResult(label: "Seuil magnétique Im", value: Fmt.n(Im, 0), unit: "A"),
            KeyResult(label: "Longueur max protégée (Ph-N)", value: Fmt.n(LmaxCC, 0), unit: "m"),
            KeyResult(label: "Longueur max contacts indirects TN (Ph-PE)", value: Fmt.n(LmaxTN, 0), unit: "m"),
        ]
        r.checks = [
            checkGE("Pouvoir de coupure Icu ≥ Icc à l'origine", i.num("pdc"), Icc0, unit: "kA", decimals: 1),
            checkGE("Icc mini en bout ≥ seuil magnétique Im", Ik1 * 1000, Im, unit: "A", decimals: 0),
            checkLE("Longueur ≤ longueur protégée (court-circuit Ph-N)", L, LmaxCC, unit: "m", decimals: 0),
            checkLE("Longueur ≤ longueur max schéma TN (défaut Ph-PE)", L, LmaxTN, unit: "m", decimals: 0),
        ]
        r.steps = stepsAmont + [
            Step(label: "Câble (Icc max, ρ0 = \(Fmt.n(rho0, 4)) Ω·mm²/m)", formula: "Rc = ρ0 × L / Sph ; Xc = 0,08 mΩ/m × L",
                 substituted: "Rc = \(Fmt.n(rho0, 4)) × \(Fmt.n(L)) / \(Fmt.n(Sph)) × 1000", result: "Rc = \(Fmt.n(Rc, 2)) mΩ ; Xc = \(Fmt.n(Xc, 2)) mΩ"),
            Step(label: "Icc triphasé maximal en bout de ligne", formula: "Ik3 = cmax × m × U0 / √(ΣR² + ΣX²)",
                 substituted: "Ik3 = 1,05 × 1,05 × 230 / √(\(Fmt.n(R3, 2))² + \(Fmt.n(X3, 2))²)", result: "Ik3 = \(Fmt.n(Ik3, 2)) kA"),
            Step(label: "Icc minimal phase-neutre (ρ1 = \(Fmt.n(rhoMin, 4)))", formula: "Ik1 = cmin × m × U0 / √((Ra + Rph + RN)² + (Xa + 2 Xc)²)",
                 substituted: "Ik1 = 0,95 × 1,05 × 230 / √(\(Fmt.n(R1, 2))² + \(Fmt.n(X1, 2))²)", result: "Ik1 = \(Fmt.n(Ik1, 2)) kA"),
            Step(label: "Longueur maximale protégée (méthode conventionnelle)", formula: "Lmax = 0,8 × U0 × Sph / (ρ1 × (1 + m) × Im), m = Sph / SPE (ou Sph / SN)",
                 substituted: "Lmax = 0,8 × 230 × \(Fmt.n(Sph)) / (\(Fmt.n(rhoMin, 4)) × (1 + \(Fmt.n(mPE, 2))) × \(Fmt.n(Im, 0)))",
                 result: "Lmax TN = \(Fmt.n(LmaxTN, 0)) m ; Lmax Ph-N = \(Fmt.n(LmaxCC, 0)) m"),
        ]
        var rows: [[String]] = []
        for l in [5.0, 10, 20, 50, 100, 150, 200, 300] {
            let rc = rho0 * l / Sph * 1000, xc = lam * l
            let ik3 = cmax * m * U0 / ((Ra + rc) * (Ra + rc) + (Xa + xc) * (Xa + xc)).squareRoot()
            let r1 = Ra + rhoMin * l * 1000 * (1 / Sph + 1 / SN), x1 = Xa + 2 * xc
            let ik1 = cmin * m * U0 / (r1 * r1 + x1 * x1).squareRoot()
            rows.append([Fmt.u(l, "m"), Fmt.u(ik3, "kA", 2), Fmt.u(ik1, "kA", 2)])
        }
        r.tables = [ResultTable(title: "Icc selon la longueur (section \(Fmt.n(Sph)) mm²)", headers: ["Longueur", "Ik3 max", "Ik1 min Ph-N"], rows: rows)]
        r.notes = ["Seuil magnétique pris à la borne haute de la plage normalisée (cas le plus défavorable pour la longueur protégée).",
                   "La contrainte thermique du câble (I²t ≤ k²S², NF C 15-100 § 434.5.2) reste à vérifier pour les protections lentes."]
        return r
    }
}

// MARK: - Sélectivité des dispositifs différentiels

struct SelectiviteDifferentiels: Calculator {
    let id = "elec.selectivite-ddr"
    let title = "Sélectivité des différentiels"
    let category = Cat.electricite
    let summary = "Vérifie la sélectivité totale entre deux dispositifs différentiels en série : seuils (ampèremétrique) et temps (chronométrique)."
    let references = ["NF C 15-100 § 535.3 (sélectivité entre dispositifs différentiels)",
                      "NF EN 61008-1 / NF EN 61009-1 tableau 1 (temps de fonctionnement type général et type S)",
                      "NF EN 60947-2 annexe B (différentiels temporisés)"]
    let limits = ["Temps des types G et S : valeurs maximales de coupure et minimales de non-fonctionnement des normes produit",
                  "Relais temporisés : temps propre de coupure de l'appareil associé pris forfaitairement à 50 ms",
                  "Ne traite pas la sélectivité des protections de surintensité"]

    private static let types = [Choice("G", "Type général (instantané)"), Choice("S", "Type S (sélectif)"), Choice("R", "Retardé (temporisation réglable)")]

    var fields: [Field] {[
        .number("idnA", "Sensibilité amont IΔn", unit: "mA", 300, min: 6, step: 10, group: "Différentiel amont"),
        .choice("typeA", "Type amont", Self.types, "S", group: "Différentiel amont"),
        .number("tA", "Temporisation amont (si retardé)", unit: "ms", 150, min: 0, step: 10, group: "Différentiel amont"),
        .number("idnB", "Sensibilité aval IΔn", unit: "mA", 30, min: 6, step: 10, group: "Différentiel aval"),
        .choice("typeB", "Type aval", Self.types, "G", group: "Différentiel aval"),
        .number("tB", "Temporisation aval (si retardé)", unit: "ms", 0, min: 0, step: 10, group: "Différentiel aval"),
    ]}

    /// Temps minimal de non-fonctionnement (ms) à 2 IΔn, NF EN 61008-1 tableau 1.
    private func tNonFonct(_ t: String, _ tr: Double) -> Double { t == "S" ? 60 : (t == "R" ? tr : 0) }
    /// Temps maximal de coupure (ms) à 2 IΔn.
    private func tCoupure(_ t: String, _ tr: Double) -> Double { t == "S" ? 200 : (t == "R" ? tr + 50 : 150) }

    func compute(_ i: Inputs) -> CalcResult {
        let a = i.num("idnA"), b = i.num("idnB")
        guard a > 0, b > 0 else { return .failure("Les sensibilités doivent être positives.") }
        let tA = i.str("typeA"), tB = i.str("typeB")
        let ratio = a / b
        let tnf = tNonFonct(tA, i.num("tA")), tc = tCoupure(tB, i.num("tB"))
        let chronoOK = tnf > tc || (tA == "S" && tB == "G")

        var r = CalcResult()
        let total = ratio >= 2 && chronoOK
        r.keyResults = [
            KeyResult(label: "Sélectivité", value: total ? "Totale" : (ratio >= 2 || chronoOK ? "Partielle" : "Aucune"), highlight: true),
            KeyResult(label: "Rapport des seuils IΔn amont / IΔn aval", value: Fmt.n(ratio, 2)),
            KeyResult(label: "Non-fonctionnement amont (2 IΔn)", value: Fmt.n(tnf, 0), unit: "ms"),
            KeyResult(label: "Coupure max aval (2 IΔn)", value: Fmt.n(tc, 0), unit: "ms"),
        ]
        var cAmp = checkGE("Sélectivité ampèremétrique IΔn amont ≥ 2 × IΔn aval", ratio, 2, decimals: 2)
        if ratio >= 2 && ratio < 3 { cAmp.status = .warning; cAmp.limit = "≥ 2 (3 conseillé)" }
        r.checks = [cAmp,
                    Check(label: "Sélectivité chronométrique (amont temporisé)", computed: "\(Fmt.n(tnf, 0)) ms > \(Fmt.n(tc, 0)) ms",
                          limit: "t non-fonct. amont > t coupure aval", status: chronoOK ? .ok : .fail)]
        if tA == "R" || tB == "R", (tA == "R" ? i.num("tA") : 0) > 1000 {
            r.checks.append(Check(label: "Temporisation amont ≤ 1 s (contacts indirects, circuits de distribution TT)", computed: Fmt.u(i.num("tA"), "ms", 0), limit: "≤ 1 000 ms", status: .fail))
        }
        if b > 30 && tB != "G" {
            r.notes.append("Un dispositif aval temporisé n'assure pas la protection complémentaire 30 mA (NF C 15-100 § 415.1).")
        }
        r.steps = [
            Step(label: "Condition ampèremétrique", formula: "IΔn amont ≥ 2 × IΔn aval",
                 substituted: "\(Fmt.n(a)) mA ≥ 2 × \(Fmt.n(b)) mA = \(Fmt.n(2 * b)) mA", result: "rapport = \(Fmt.n(ratio, 2))"),
            Step(label: "Condition chronométrique", formula: "tnf amont > tc max aval",
                 substituted: "\(Fmt.n(tnf, 0)) ms > \(Fmt.n(tc, 0)) ms", result: chronoOK ? "vérifiée" : "non vérifiée"),
        ]
        r.tables = [ResultTable(title: "Temps normalisés NF EN 61008-1 (ms)",
                                headers: ["Type", "IΔn", "2 IΔn", "5 IΔn", "Rôle"],
                                rows: [["G — coupure max", "300", "150", "40", "Aval"],
                                       ["S — coupure max", "500", "200", "150", "Amont / aval"],
                                       ["S — non-fonctionnement min", "130", "60", "50", "Amont"]])]
        r.notes.append("Règle pratique : seuil amont 2 à 3 fois le seuil aval et amont de type S ou retardé ; un type S amont est sélectif avec un type G aval par construction (NF EN 61008-1).")
        r.notes.append("Disjoncteur de branchement 500 mA type S : sélectif avec les interrupteurs différentiels 30 mA du tableau.")
        return r
    }
}

// MARK: - Tableau électrique (logement)

struct TableauElectrique: Calculator {
    let id = "elec.tableau"
    let title = "Tableau électrique — modules et rangées"
    let category = Cat.electricite
    let summary = "Nombre d'interrupteurs différentiels 30 mA, de modules et de rangées d'un tableau de logement selon NF C 15-100."
    let references = ["NF C 15-100 partie 7-771 § 771.531.2.3.2 (nombre et type des interrupteurs différentiels 30 mA)",
                      "NF C 15-100 § 771.558 (réserve d'au moins 20 % dans le tableau)",
                      "NF C 15-100 § 771.314 (8 circuits maximum en aval d'un DDR)"]
    let limits = ["Largeur d'un module : 17,5 / 18 mm ; disjoncteur Ph+N 1 module, ID bipolaire 2 modules, tétrapolaire 4 modules",
                  "Règles A5 (2015) pour le nombre d'ID ; la révision 2024 généralise le type A — vérifier la version contractuelle",
                  "Ne dimensionne pas le tableau de communication (GTL)"]

    var fields: [Field] {[
        .number("surface", "Surface habitable", unit: "m²", 90, min: 10, step: 5, group: "Logement"),
        .number("cEcl", "Circuits éclairage", unit: "", 3, min: 0, step: 1, group: "Circuits monophasés"),
        .number("cPc", "Circuits prises de courant", unit: "", 4, min: 0, step: 1, group: "Circuits monophasés"),
        .number("cSpe", "Circuits spécialisés (lave-linge, four, VMC…)", unit: "", 5, min: 0, step: 1, group: "Circuits monophasés"),
        .number("cChauf", "Circuits chauffage / chauffe-eau", unit: "", 3, min: 0, step: 1, group: "Circuits monophasés"),
        .number("cTypeA", "Dont circuits à placer sous ID type A (plaque, lave-linge)", unit: "", 2, min: 0, step: 1, group: "Circuits monophasés"),
        .number("cTri", "Circuits triphasés (disjoncteurs 4 modules)", unit: "", 0, min: 0, step: 1, group: "Circuits triphasés"),
        .toggle("triphase", "Installation triphasée (ID tétrapolaires)", false, group: "Circuits triphasés"),
        .toggle("contacteur", "Contacteur heures creuses", true, group: "Équipements"),
        .toggle("parafoudre", "Parafoudre (+ sa protection)", true, group: "Équipements"),
        .number("autres", "Autres modules (télérupteurs, minuteries…)", unit: "modules", 2, min: 0, step: 1, group: "Équipements"),
        .choice("rangee", "Modules par rangée", [Choice("13", "13 modules"), Choice("18", "18 modules")], "13", group: "Coffret"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let S = i.num("surface")
        let mono = [i.num("cEcl"), i.num("cPc"), i.num("cSpe"), i.num("cChauf")].map { max(0, $0.rounded()) }
        let nMono = mono.reduce(0, +), nTri = max(0, i.num("cTri").rounded())
        let nCirc = nMono + nTri
        let nA = max(0, i.num("cTypeA").rounded())
        guard S > 0, nCirc > 0 else { return .failure("Indiquer la surface et au moins un circuit.") }
        guard nA <= nCirc else { return .failure("Le nombre de circuits sous ID type A dépasse le nombre total de circuits.") }

        // Minimum normatif (NF C 15-100 A5) : ≤ 35 m² : 1 ID 25 A AC + 1 ID 40 A A ; ≤ 100 m² : 2 AC + 1 A ; > 100 m² : 3 AC + 1 A
        let minAC: Double = S <= 35 ? 1 : (S <= 100 ? 2 : 3)
        let minA: Double = 1
        let needA = max(minA, (nA / 8).rounded(.up))
        let needAC = max(minAC, ((nCirc - nA) / 8).rounded(.up))
        let nID = needA + needAC
        let tri = i.bool("triphase")
        let modID = tri ? 4.0 : 2.0
        let modCirc = nMono * 1 + nTri * 4
        let modEquip = (i.bool("contacteur") ? 1.0 : 0) + (i.bool("parafoudre") ? 3.0 : 0) + max(0, i.num("autres"))
        let modUtiles = modCirc + nID * modID + modEquip
        let modTotal = (modUtiles * 1.2).rounded(.up)
        let parRangee = Double(i.str("rangee")) ?? 13
        let rangees = (modTotal / parRangee).rounded(.up)
        let reserve = rangees * parRangee - modUtiles

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Nombre de rangées", value: Fmt.n(rangees, 0), unit: "× \(Fmt.n(parRangee, 0)) modules", highlight: true),
            KeyResult(label: "Interrupteurs différentiels 30 mA", value: "\(Fmt.n(nID, 0)) (\(Fmt.n(needAC, 0)) type AC + \(Fmt.n(needA, 0)) type A)"),
            KeyResult(label: "Modules occupés", value: Fmt.n(modUtiles, 0), unit: "modules"),
            KeyResult(label: "Modules avec réserve 20 %", value: Fmt.n(modTotal, 0), unit: "modules"),
            KeyResult(label: "Modules libres", value: Fmt.n(reserve, 0), unit: "modules"),
        ]
        r.checks = [
            checkLE("Circuits par ID (moyenne)", nCirc / nID, 8, decimals: 1),
            checkGE("Réserve disponible", reserve / max(modUtiles, 1) * 100, 20, unit: "%", decimals: 0),
            checkGE("Nombre d'ID 30 mA type AC ≥ minimum surface", needAC, minAC, decimals: 0),
        ]
        r.steps = [
            Step(label: "Interrupteurs différentiels", formula: "nID = max(minimum surface ; ⌈circuits / 8⌉) par type",
                 substituted: "type A : max(1 ; ⌈\(Fmt.n(nA, 0))/8⌉) ; type AC : max(\(Fmt.n(minAC, 0)) ; ⌈\(Fmt.n(nCirc - nA, 0))/8⌉)",
                 result: "nID = \(Fmt.n(nID, 0))"),
            Step(label: "Modules occupés", formula: "circuits mono × 1 + circuits tri × 4 + ID × \(Fmt.n(modID, 0)) + équipements",
                 substituted: "\(Fmt.n(nMono, 0)) + \(Fmt.n(nTri, 0)) × 4 + \(Fmt.n(nID, 0)) × \(Fmt.n(modID, 0)) + \(Fmt.n(modEquip, 0))",
                 result: "\(Fmt.n(modUtiles, 0)) modules"),
            Step(label: "Réserve et rangées", formula: "N = ⌈1,2 × modules⌉ ; rangées = ⌈N / modules par rangée⌉",
                 substituted: "N = ⌈1,2 × \(Fmt.n(modUtiles, 0))⌉ = \(Fmt.n(modTotal, 0)) ; ⌈\(Fmt.n(modTotal, 0)) / \(Fmt.n(parRangee, 0))⌉",
                 result: "\(Fmt.n(rangees, 0)) rangée(s)"),
        ]
        r.tables = [ResultTable(title: "Nombre minimal d'ID 30 mA (NF C 15-100 A5)", headers: ["Surface", "Type AC", "Type A"],
                                rows: [["≤ 35 m²", "1 × 25 A", "1 × 40 A"], ["35 à 100 m²", "2 × 40 A", "1 × 40 A"], ["> 100 m²", "3 × 40 A", "1 × 40 A"]],
                                highlightRow: S <= 35 ? 0 : (S <= 100 ? 1 : 2))]
        r.notes = ["Calibre des ID à vérifier selon la somme des circuits en aval (coefficients de foisonnement) ; 63 A conseillé si chauffage électrique.",
                   "Répartir les circuits d'éclairage et de prises d'une même pièce sur des ID différents (continuité de service)."]
        return r
    }
}

// MARK: - Bus DALI

struct BusDALI: Calculator {
    let id = "elec.bus-dali"
    let title = "Câble de bus DALI"
    let category = Cat.electricite
    let summary = "Longueur maximale d'une ligne de bus DALI selon la section, la chute de tension admissible et le nombre d'appareils."
    let references = ["IEC 62386-101 (DALI) : chute de tension ≤ 2 V sur la ligne, alimentation de bus ≤ 250 mA, 64 adresses courtes",
                      "IEC 62386-102 (appareillages de commande : consommation ≤ 2 mA par appareil)"]
    let limits = ["Résistivité retenue 0,020 Ω·mm²/m (cuivre échauffé), aller + retour",
                  "Longueur plafonnée à 300 m quelle que soit la section (recommandation IEC 62386-101)",
                  "Consommation des appareils prise à 2 mA (valeur maximale normative) sauf saisie différente"]

    var fields: [Field] {[
        .number("section", "Section des conducteurs DALI", unit: "mm²", 1.5, min: 0.5, step: 0.25, group: "Câble"),
        .number("longueur", "Longueur de la ligne la plus longue", unit: "m", 180, min: 1, step: 10, group: "Câble"),
        .number("appareils", "Nombre d'appareils (ballasts, drivers, capteurs)", unit: "", 40, min: 1, step: 1, group: "Bus"),
        .number("iapp", "Consommation par appareil", unit: "mA", 2, min: 0, step: 0.5, group: "Bus"),
        .number("ialim", "Courant de l'alimentation de bus", unit: "mA", 250, min: 1, max: 250, step: 10, group: "Bus"),
        .number("du", "Chute de tension admissible", unit: "V", 2, min: 0.5, max: 2, step: 0.1, group: "Bus"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let S = i.num("section"), L = i.num("longueur"), n = i.num("appareils").rounded()
        let iApp = i.num("iapp"), iAlim = i.num("ialim") / 1000, du = i.num("du")
        let rho = 0.020
        guard S > 0, L > 0, iAlim > 0, du > 0, n >= 1 else { return .failure("Section, longueur, courant et chute de tension doivent être positifs.") }
        let iConso = n * iApp / 1000
        // On dimensionne au courant maximal que peut débiter l'alimentation (cas le plus défavorable).
        let lCalc = du * S / (2 * rho * iAlim)
        let lMax = min(lCalc, 300)
        let duReel = 2 * rho * L / S * iAlim

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Longueur maximale admissible", value: Fmt.n(lMax, 0), unit: "m", highlight: true),
            KeyResult(label: "Chute de tension sur la ligne", value: Fmt.n(duReel, 2), unit: "V"),
            KeyResult(label: "Consommation des appareils", value: Fmt.n(iConso * 1000, 0), unit: "mA"),
        ]
        r.checks = [
            checkLE("Longueur de ligne", L, lMax, unit: "m", decimals: 0, warnAbove: 0.9),
            checkLE("Nombre d'adresses courtes", n, 64, decimals: 0),
            checkLE("Consommation ≤ courant d'alimentation", iConso * 1000, iAlim * 1000, unit: "mA", decimals: 0),
        ]
        r.steps = [
            Step(label: "Longueur maximale pour ΔU admissible", formula: "Lmax = ΔU × S / (2 × ρ × Ialim)",
                 substituted: "Lmax = \(Fmt.n(du)) × \(Fmt.n(S)) / (2 × 0,020 × \(Fmt.n(iAlim, 3)))",
                 result: "Lmax = \(Fmt.n(lCalc, 0)) m → retenu \(Fmt.n(lMax, 0)) m (plafond 300 m)"),
            Step(label: "Chute de tension de la ligne", formula: "ΔU = 2 × ρ × L / S × Ialim",
                 substituted: "ΔU = 2 × 0,020 × \(Fmt.n(L)) / \(Fmt.n(S)) × \(Fmt.n(iAlim, 3))",
                 result: "ΔU = \(Fmt.n(duReel, 2)) V"),
            Step(label: "Consommation du bus", formula: "I = n × i appareil",
                 substituted: "I = \(Fmt.n(n, 0)) × \(Fmt.n(iApp)) mA", result: "I = \(Fmt.n(iConso * 1000, 0)) mA"),
        ]
        r.tables = [ResultTable(title: "Longueur maximale selon la section (ΔU = \(Fmt.n(du)) V, \(Fmt.n(iAlim * 1000, 0)) mA)",
                                headers: ["Section", "Lmax calculée", "Lmax retenue"],
                                rows: [0.5, 0.75, 1, 1.5, 2.5].map { s in
                                    let l = du * s / (2 * rho * iAlim)
                                    return [Fmt.u(s, "mm²"), Fmt.u(l, "m", 0), Fmt.u(min(l, 300), "m", 0)]
                                }, highlightRow: [0.5, 0.75, 1, 1.5, 2.5].firstIndex { abs($0 - S) < 0.01 })]
        r.notes = ["Les conducteurs DALI peuvent cheminer dans le même câble que l'alimentation 230 V (isolation principale requise).",
                   "Au-delà de 64 appareils, créer une seconde ligne DALI avec sa propre alimentation de bus."]
        return r
    }
}

// MARK: - Moteur électrique

struct MoteurElectrique: Calculator {
    let id = "elec.moteur"
    let title = "Moteur électrique asynchrone"
    let category = Cat.electricite
    let summary = "Intensité nominale, puissance absorbée, courant et couple de démarrage, calibre de protection d'un moteur asynchrone."
    let references = ["NF EN 60034-1 (machines électriques tournantes — caractéristiques assignées)",
                      "NF EN 60947-4-1 (contacteurs et démarreurs de moteurs)",
                      "NF C 15-100 § 552 (circuits de moteurs)"]
    let limits = ["Rapport Id/In à reprendre de la plaque ou du catalogue du moteur (5 à 8 en démarrage direct)",
                  "Démarreur progressif et variateur : courant de démarrage pris à 3 × In et 1,5 × In (valeurs usuelles)",
                  "Calibre de protection = calibre normalisé immédiatement supérieur à In ; réglage du relais thermique à In"]

    var fields: [Field] {[
        .choice("reseau", "Réseau", [Choice("mono", "Monophasé"), Choice("tri", "Triphasé")], "tri", group: "Alimentation"),
        .number("u", "Tension (entre phases en tri)", unit: "V", 400, min: 1, group: "Alimentation"),
        .number("p", "Puissance utile Pn (plaque)", unit: "kW", 7.5, min: 0.01, step: 0.5, group: "Moteur"),
        .number("eta", "Rendement η", unit: "%", 88, min: 10, max: 100, group: "Moteur"),
        .number("cosphi", "cos φ", unit: "", 0.84, min: 0.1, max: 1, step: 0.01, group: "Moteur"),
        .number("n", "Vitesse nominale", unit: "tr/min", 1450, min: 1, step: 10, group: "Moteur"),
        .choice("demarrage", "Mode de démarrage", [Choice("direct", "Direct"), Choice("yd", "Étoile-triangle"),
                                                    Choice("soft", "Démarreur progressif"), Choice("vf", "Variateur de fréquence")], "direct", group: "Démarrage"),
        .number("kd", "Rapport Id/In en direct", unit: "", 7, min: 1, max: 12, step: 0.5, group: "Démarrage"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let tri = i.str("reseau") == "tri"
        let U = i.num("u"), P = i.num("p") * 1000, eta = i.num("eta") / 100, cos = i.num("cosphi"), n = i.num("n"), kd = i.num("kd")
        guard U > 0, P > 0, eta > 0, eta <= 1, cos > 0, cos <= 1, n > 0, kd > 0 else { return .failure("Toutes les données doivent être positives (η et cos φ ≤ 1).") }
        let k = tri ? 3.0.squareRoot() : 1.0
        let Pabs = P / eta
        let In = Pabs / (k * U * cos)
        let mode = i.str("demarrage")
        let (fI, fC, lib): (Double, Double, String) = {
            switch mode {
            case "yd": return (kd / 3, 1.0 / 3, "étoile-triangle : courant et couple divisés par 3")
            case "soft": return (3, 0.3, "démarreur progressif : Id ≈ 3 × In")
            case "vf": return (1.5, 1.5, "variateur : Id ≈ 1,5 × In, couple nominal disponible dès l'arrêt")
            default: return (kd, 1, "direct : Id = \(Fmt.n(kd)) × In")
            }
        }()
        let Id = mode == "yd" ? kd * In / 3 : fI * In
        let Cn = 9550 * (P / 1000) / n
        let calibre = calibreSuperieur(In) ?? In
        let Q = Pabs * (1 - cos * cos).squareRoot() / cos

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Intensité nominale In", value: Fmt.n(In, 1), unit: "A", highlight: true),
            KeyResult(label: "Puissance absorbée", value: Fmt.n(Pabs / 1000, 2), unit: "kW"),
            KeyResult(label: "Courant de démarrage Id", value: Fmt.n(Id, 0), unit: "A"),
            KeyResult(label: "Couple nominal Cn", value: Fmt.n(Cn, 1), unit: "N·m"),
            KeyResult(label: "Calibre de protection", value: Fmt.n(calibre, 0), unit: "A"),
            KeyResult(label: "Puissance réactive", value: Fmt.n(Q / 1000, 2), unit: "kvar"),
        ]
        if !tri && mode == "yd" { return .failure("Le démarrage étoile-triangle n'existe qu'en triphasé.") }
        r.checks = [
            Check(label: "Disjoncteur courbe D : seuil magnétique 10 × calibre ≥ Id",
                  computed: Fmt.u(Id, "A", 0), limit: "≤ " + Fmt.u(10 * calibre, "A", 0), status: Id <= 10 * calibre ? .ok : .warning),
        ]
        r.steps = [
            Step(label: "Puissance absorbée", formula: "Pa = Pn / η", substituted: "Pa = \(Fmt.n(P / 1000, 2)) / \(Fmt.n(eta, 2))", result: "Pa = \(Fmt.n(Pabs / 1000, 2)) kW"),
            Step(label: "Intensité nominale", formula: tri ? "In = Pa / (√3 × U × cos φ)" : "In = Pa / (U × cos φ)",
                 substituted: "In = \(Fmt.n(Pabs, 0)) / (\(tri ? "1,732 × " : "")\(Fmt.n(U)) × \(Fmt.n(cos, 2)))", result: "In = \(Fmt.n(In, 2)) A"),
            Step(label: "Courant de démarrage", formula: "Id = k × In", substituted: lib, result: "Id = \(Fmt.n(Id, 0)) A"),
            Step(label: "Couple nominal", formula: "Cn = 9 550 × Pn / n", substituted: "Cn = 9 550 × \(Fmt.n(P / 1000, 2)) / \(Fmt.n(n, 0))", result: "Cn = \(Fmt.n(Cn, 1)) N·m"),
        ]
        r.notes = ["Couple de démarrage relatif au couple en direct : × \(Fmt.n(fC, 2)).",
                   "Le relais thermique (ou le disjoncteur moteur) se règle à In = \(Fmt.n(In, 1)) A.",
                   "Section du câble : utiliser le calculateur « Section de câble en industrie » avec IB = In et vérifier la chute de tension au démarrage (≤ 15 %)."]
        return r
    }
}

// MARK: - Batterie solaire

struct BatterieSolaire: Calculator {
    let id = "elec.batterie-solaire"
    let title = "Parc de batteries solaires"
    let category = Cat.electricite
    let summary = "Capacité d'un parc de batteries pour site isolé ou stockage, et nombre de batteries en série et en parallèle."
    let references = ["NF C 15-712-2 (installations photovoltaïques autonomes non raccordées au réseau)",
                      "IEC 62509 / IEC 61427-1 (batteries pour systèmes photovoltaïques)"]
    let limits = ["Profondeur de décharge à reprendre de la fiche technique (plomb 50 %, lithium LFP 80 à 90 %)",
                  "Effet de la température sur la capacité non pris en compte (prévoir une majoration au-dessous de 10 °C)",
                  "Ne dimensionne pas le champ photovoltaïque ni le régulateur"]

    var fields: [Field] {[
        .number("conso", "Consommation journalière", unit: "Wh/j", 2000, min: 1, step: 100, group: "Besoin"),
        .number("autonomie", "Autonomie sans soleil", unit: "jours", 2, min: 0.5, step: 0.5, group: "Besoin"),
        .choice("u", "Tension du système", [Choice("12", "12 V"), Choice("24", "24 V"), Choice("48", "48 V")], "24", group: "Système"),
        .number("dod", "Profondeur de décharge DoD", unit: "%", 80, min: 10, max: 100, group: "Système"),
        .number("eta", "Rendement batterie + onduleur", unit: "%", 90, min: 30, max: 100, group: "Système"),
        .number("ubat", "Tension d'une batterie", unit: "V", 12, min: 1, step: 1, group: "Batterie choisie"),
        .number("cbat", "Capacité d'une batterie", unit: "Ah", 100, min: 1, step: 10, group: "Batterie choisie"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let E = i.num("conso"), N = i.num("autonomie"), U = Double(i.str("u")) ?? 24
        let dod = i.num("dod") / 100, eta = i.num("eta") / 100, ub = i.num("ubat"), cb = i.num("cbat")
        guard E > 0, N > 0, dod > 0, eta > 0, ub > 0, cb > 0 else { return .failure("Toutes les données doivent être positives.") }
        guard ub <= U else { return .failure("La tension d'une batterie dépasse la tension du système.") }
        let C = E * N / (U * dod * eta)
        let serie = (U / ub).rounded(.up)
        let para = (C / cb).rounded(.up)
        let total = serie * para
        let Cinst = para * cb
        let Einst = Cinst * U / 1000

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Capacité nécessaire", value: Fmt.n(C, 0), unit: "Ah sous \(Fmt.n(U, 0)) V", highlight: true),
            KeyResult(label: "Nombre de batteries", value: "\(Fmt.n(total, 0)) (\(Fmt.n(serie, 0)) en série × \(Fmt.n(para, 0)) en parallèle)"),
            KeyResult(label: "Capacité installée", value: Fmt.n(Cinst, 0), unit: "Ah"),
            KeyResult(label: "Énergie stockée", value: Fmt.n(Einst, 2), unit: "kWh"),
            KeyResult(label: "Énergie utilisable", value: Fmt.n(Einst * dod, 2), unit: "kWh"),
        ]
        r.checks = [
            checkGE("Capacité installée ≥ besoin", Cinst, C, unit: "Ah", decimals: 0),
            Check(label: "Nombre de branches en parallèle (≤ 4 conseillé)", computed: Fmt.n(para, 0), limit: "≤ 4", status: para <= 4 ? .ok : .warning),
        ]
        if abs(U / ub - serie) > 1e-6 {
            r.checks.append(Check(label: "Tension système multiple de la tension batterie", computed: "\(Fmt.n(U / ub, 2))", limit: "entier", status: .warning))
        }
        r.steps = [
            Step(label: "Capacité nécessaire", formula: "C = E × N / (U × DoD × η)",
                 substituted: "C = \(Fmt.n(E, 0)) × \(Fmt.n(N)) / (\(Fmt.n(U, 0)) × \(Fmt.n(dod, 2)) × \(Fmt.n(eta, 2)))",
                 result: "C = \(Fmt.n(C, 0)) Ah"),
            Step(label: "Batteries en série", formula: "ns = U système / U batterie", substituted: "ns = \(Fmt.n(U, 0)) / \(Fmt.n(ub))", result: "ns = \(Fmt.n(serie, 0))"),
            Step(label: "Branches en parallèle", formula: "np = ⌈C / C batterie⌉", substituted: "np = ⌈\(Fmt.n(C, 0)) / \(Fmt.n(cb, 0))⌉", result: "np = \(Fmt.n(para, 0))"),
        ]
        r.notes = ["Plus de 3 à 4 branches en parallèle déséquilibrent la charge : préférer des batteries de plus forte capacité.",
                   "Protéger chaque branche par un fusible ou un disjoncteur DC adapté au courant de court-circuit des batteries."]
        return r
    }
}
