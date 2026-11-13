import Foundation

enum ChauffageModules {
    static let all: [any Calculator] = [
        ChaufPuissancePiece(), ChaufDeperditionsParois(), ChaufDebit(), ChaufDiametre(), ChaufDebitMax(), ChaufKvVanne(),
        ChaufBouteille(), ChaufRadiateur(), ChaufPertesSingulieres(), ChaufVaseExpansion(),
        ChaufDilatation(), ChaufLyre(), ChaufPAC(),
    ]
}

// MARK: - Données communes

/// Départements de métropole : température extérieure de base au niveau de la mer (°C) et DJU base 18 (normales).
/// T base : d'après NF P 52-612/CN (zones climatiques de base, valeurs départementales usuelles).
/// DJU : valeurs indicatives arrondies (station représentative du département, normales trentenaires).
private let departements: [(code: String, nom: String, tb: Double, dju: Double)] = [
    ("01", "Ain", -10, 2900), ("02", "Aisne", -7, 2700), ("03", "Allier", -8, 2700),
    ("04", "Alpes-de-Haute-Provence", -8, 2600), ("05", "Hautes-Alpes", -10, 3200), ("06", "Alpes-Maritimes", -5, 1400),
    ("07", "Ardèche", -6, 2300), ("08", "Ardennes", -10, 3000), ("09", "Ariège", -5, 2400),
    ("10", "Aube", -10, 2800), ("11", "Aude", -5, 1900), ("12", "Aveyron", -8, 2700),
    ("13", "Bouches-du-Rhône", -5, 1700), ("14", "Calvados", -7, 2600), ("15", "Cantal", -8, 3100),
    ("16", "Charente", -5, 2200), ("17", "Charente-Maritime", -5, 2100), ("18", "Cher", -7, 2600),
    ("19", "Corrèze", -8, 2700), ("2A", "Corse-du-Sud", -2, 1500), ("2B", "Haute-Corse", -2, 1600),
    ("21", "Côte-d'Or", -10, 2900), ("22", "Côtes-d'Armor", -4, 2400), ("23", "Creuse", -8, 2900),
    ("24", "Dordogne", -5, 2300), ("25", "Doubs", -12, 3100), ("26", "Drôme", -6, 2300),
    ("27", "Eure", -7, 2700), ("28", "Eure-et-Loir", -7, 2600), ("29", "Finistère", -4, 2300),
    ("30", "Gard", -5, 1800), ("31", "Haute-Garonne", -5, 2100), ("32", "Gers", -5, 2200),
    ("33", "Gironde", -5, 2000), ("34", "Hérault", -5, 1700), ("35", "Ille-et-Vilaine", -4, 2400),
    ("36", "Indre", -7, 2500), ("37", "Indre-et-Loire", -7, 2400), ("38", "Isère", -10, 2700),
    ("39", "Jura", -10, 3100), ("40", "Landes", -5, 2000), ("41", "Loir-et-Cher", -7, 2500),
    ("42", "Loire", -10, 2800), ("43", "Haute-Loire", -8, 3100), ("44", "Loire-Atlantique", -5, 2200),
    ("45", "Loiret", -7, 2600), ("46", "Lot", -6, 2400), ("47", "Lot-et-Garonne", -5, 2100),
    ("48", "Lozère", -8, 3200), ("49", "Maine-et-Loire", -7, 2300), ("50", "Manche", -4, 2500),
    ("51", "Marne", -10, 2900), ("52", "Haute-Marne", -12, 3100), ("53", "Mayenne", -7, 2500),
    ("54", "Meurthe-et-Moselle", -15, 3100), ("55", "Meuse", -12, 3000), ("56", "Morbihan", -4, 2300),
    ("57", "Moselle", -15, 3100), ("58", "Nièvre", -10, 2700), ("59", "Nord", -9, 2800),
    ("60", "Oise", -7, 2700), ("61", "Orne", -7, 2700), ("62", "Pas-de-Calais", -9, 2800),
    ("63", "Puy-de-Dôme", -8, 2800), ("64", "Pyrénées-Atlantiques", -5, 1900), ("65", "Hautes-Pyrénées", -5, 2400),
    ("66", "Pyrénées-Orientales", -5, 1600), ("67", "Bas-Rhin", -15, 3100), ("68", "Haut-Rhin", -15, 3000),
    ("69", "Rhône", -10, 2600), ("70", "Haute-Saône", -12, 3100), ("71", "Saône-et-Loire", -10, 2800),
    ("72", "Sarthe", -7, 2500), ("73", "Savoie", -10, 2900), ("74", "Haute-Savoie", -10, 3000),
    ("75", "Paris", -7, 2400), ("76", "Seine-Maritime", -7, 2700), ("77", "Seine-et-Marne", -7, 2600),
    ("78", "Yvelines", -7, 2600), ("79", "Deux-Sèvres", -7, 2300), ("80", "Somme", -9, 2800),
    ("81", "Tarn", -5, 2300), ("82", "Tarn-et-Garonne", -5, 2100), ("83", "Var", -5, 1600),
    ("84", "Vaucluse", -6, 1900), ("85", "Vendée", -5, 2200), ("86", "Vienne", -7, 2400),
    ("87", "Haute-Vienne", -8, 2700), ("88", "Vosges", -15, 3300), ("89", "Yonne", -10, 2800),
    ("90", "Territoire de Belfort", -15, 3200), ("91", "Essonne", -7, 2500), ("92", "Hauts-de-Seine", -7, 2400),
    ("93", "Seine-Saint-Denis", -7, 2400), ("94", "Val-de-Marne", -7, 2400), ("95", "Val-d'Oise", -7, 2500),
]
private let choixDepartements: [Choice] = departements.map { Choice($0.code, "\($0.code) — \($0.nom)") }

/// Masse volumique de l'eau (kg/m³) en fonction de la température (°C) — tables usuelles (IAPWS, 1 atm).
private let rhoEauTable: [(Double, Double)] = [
    (0, 999.84), (10, 999.70), (20, 998.21), (30, 995.65), (40, 992.22), (50, 988.03), (60, 983.20),
    (70, 977.76), (80, 971.79), (90, 965.31), (100, 958.35), (110, 950.95), (120, 943.11),
]
/// Viscosité cinématique de l'eau (10⁻⁶ m²/s) — tables usuelles.
private let nuEauTable: [(Double, Double)] = [
    (0, 1.792), (10, 1.306), (20, 1.004), (30, 0.801), (40, 0.658), (50, 0.553), (60, 0.474),
    (70, 0.413), (80, 0.365), (90, 0.326), (100, 0.295), (110, 0.272), (120, 0.252),
]
private func interp(_ t: [(Double, Double)], _ x: Double) -> Double {
    guard let first = t.first, let last = t.last else { return 0 }
    if x <= first.0 { return first.1 }
    if x >= last.0 { return last.1 }
    for k in 1..<t.count where x <= t[k].0 {
        let (x0, y0) = t[k - 1], (x1, y1) = t[k]
        return y0 + (y1 - y0) * (x - x0) / (x1 - x0)
    }
    return last.1
}
private func rhoEau(_ t: Double) -> Double { interp(rhoEauTable, t) }

/// Fluides caloporteurs : eau, monoéthylène glycol 30 %, monopropylène glycol 30 %.
/// Propriétés des mélanges glycolés : valeurs moyennes indicatives (fiches fabricants, ASHRAE Fundamentals ch. 31).
private let choixFluides = [Choice("eau", "Eau"), Choice("meg30", "Eau + MEG 30 %"), Choice("mpg30", "Eau + MPG 30 %")]
private struct Fluide { let rho: Double; let cp: Double; let nu: Double }
private func fluide(_ id: String, _ t: Double) -> Fluide {
    let rw = rhoEau(t), nw = interp(nuEauTable, t) * 1e-6
    switch id {
    case "meg30": return Fluide(rho: rw * 1.040, cp: 3.70, nu: nw * 1.9)
    case "mpg30": return Fluide(rho: rw * 1.025, cp: 3.85, nu: nw * 2.6)
    default:      return Fluide(rho: rw, cp: 4.19, nu: nw)
    }
}

// MARK: - 1. Puissance de chauffage d'une pièce

struct ChaufPuissancePiece: Calculator {
    let id = "chauf.puissance-piece"
    let title = "Puissance de chauffage d'une pièce"
    let category = Cat.chauffage
    let summary = "Déperditions par transmission et renouvellement d'air d'une pièce, puissance à installer, Gv et consommation annuelle estimée (DJU)."
    let references = ["NF EN 12831-1:2017 (méthode de calcul de la charge thermique de conception)",
                      "NF P 52-612/CN (complément national : températures extérieures de base)",
                      "NF EN ISO 6946 (résistances superficielles Rsi/Rse)",
                      "Règles Th-U (valeurs forfaitaires de U)"]
    let limits = ["Méthode simplifiée : U forfaitaires, ponts thermiques par majoration ΔUtb, pas de déperditions vers locaux voisins chauffés",
                  "T base et DJU départementaux arrondis ; correction d'altitude simple (−0,5 K et +70 DJU par 100 m)",
                  "Consommation = besoins bruts Gv × DJU × 24 (sans apports gratuits ni intermittence), divisée par le rendement saisi",
                  "Relance forfaitaire +20 % (EN 12831 : ΦRH selon le temps de relance)"]

    private static let uMurs = [Choice("nonisole", "Non isolé (U = 2,0)"), Choice("faible", "Faible, avant 1990 (U = 0,80)"),
                                Choice("moyen", "Moyen, RT 2000/2005 (U = 0,40)"), Choice("bon", "Bon, RT 2012 (U = 0,25)"),
                                Choice("tresbon", "Très bon, BBC rénovation (U = 0,17)"), Choice("perso", "R personnalisé")]
    private static let uToit = [Choice("aucun", "Aucun (local chauffé au-dessus)"), Choice("nonisole", "Non isolé (U = 2,5)"),
                                Choice("faible", "Faible (U = 0,60)"), Choice("moyen", "Moyen (U = 0,30)"),
                                Choice("bon", "Bon (U = 0,18)"), Choice("tresbon", "Très bon (U = 0,12)"), Choice("perso", "R personnalisé")]
    private static let uSol = [Choice("aucun", "Aucun (local chauffé en dessous)"), Choice("nonisole", "Non isolé (U = 1,6)"),
                               Choice("faible", "Faible (U = 0,80)"), Choice("moyen", "Moyen (U = 0,40)"),
                               Choice("bon", "Bon (U = 0,27)"), Choice("tresbon", "Très bon (U = 0,20)"), Choice("perso", "R personnalisé")]
    // U forfaitaires (W/m²·K)
    private static let uMursVal: [String: Double] = ["nonisole": 2.0, "faible": 0.80, "moyen": 0.40, "bon": 0.25, "tresbon": 0.17]
    private static let uToitVal: [String: Double] = ["nonisole": 2.5, "faible": 0.60, "moyen": 0.30, "bon": 0.18, "tresbon": 0.12]
    private static let uSolVal: [String: Double] = ["nonisole": 1.6, "faible": 0.80, "moyen": 0.40, "bon": 0.27, "tresbon": 0.20]
    private static let uMen: [String: Double] = ["simple": 5.0, "double-ancien": 2.9, "double": 1.6, "double-itr": 1.3, "triple": 0.9]
    // Taux de renouvellement d'air (vol/h)
    private static let nVent: [String: Double] = ["naturelle": 0.8, "autoreglable": 0.6, "hygroB": 0.4, "doubleflux": 0.1]

    var fields: [Field] {[
        .number("surface", "Surface au sol", unit: "m²", 20, min: 1, group: "Pièce"),
        .number("hauteur", "Hauteur sous plafond", unit: "m", 2.5, min: 1.8, max: 10, step: 0.1, group: "Pièce"),
        .number("perimetre", "Périmètre de murs extérieurs", unit: "m", 9, min: 0, group: "Pièce",
                help: "Longueur cumulée des murs donnant sur l'extérieur"),
        .number("tint", "Température intérieure de consigne", unit: "°C", 20, min: 10, max: 30, group: "Pièce"),
        .choice("modeVit", "Menuiseries saisies en", [Choice("pct", "% de la surface des murs extérieurs"), Choice("surf", "Surface (m²)")], "pct", group: "Menuiseries"),
        .number("pctVit", "Part de menuiseries", unit: "%", 15, min: 0, max: 90, group: "Menuiseries"),
        .number("surfVit", "Surface de menuiseries", unit: "m²", 3.4, min: 0, group: "Menuiseries"),
        .choice("menuiserie", "Type de menuiserie", [Choice("simple", "Simple vitrage (Uw = 5,0)"), Choice("double-ancien", "Double vitrage ancien (Uw = 2,9)"),
                                                     Choice("double", "Double vitrage 4/16/4 (Uw = 1,6)"), Choice("double-itr", "Double vitrage ITR argon (Uw = 1,3)"),
                                                     Choice("triple", "Triple vitrage (Uw = 0,9)")], "double", group: "Menuiseries"),
        .choice("murs", "Isolation des murs", Self.uMurs, "moyen", group: "Isolation"),
        .number("rMurs", "R murs (si personnalisé)", unit: "m²·K/W", 3, min: 0, group: "Isolation"),
        .choice("toit", "Plafond / toiture", Self.uToit, "moyen", group: "Isolation"),
        .number("rToit", "R plafond (si personnalisé)", unit: "m²·K/W", 7, min: 0, group: "Isolation"),
        .choice("sol", "Plancher bas", Self.uSol, "aucun", group: "Isolation"),
        .choice("bSol", "Plancher bas sur", [Choice("vs", "Vide sanitaire (b = 0,8)"), Choice("tp", "Terre-plein (b = 0,5)"),
                                             Choice("lnc", "Local non chauffé (b = 0,6)"), Choice("ext", "Extérieur (b = 1)")], "vs", group: "Isolation"),
        .number("rSol", "R plancher (si personnalisé)", unit: "m²·K/W", 3, min: 0, group: "Isolation"),
        .number("dUtb", "Majoration ponts thermiques ΔUtb", unit: "W/m²·K", 0.05, min: 0, max: 0.3, step: 0.01, group: "Isolation",
                help: "Forfait EN 12831 / EN ISO 13789 : 0,05 (bien traité) à 0,15 (non traité), appliqué aux parois verticales"),
        .choice("dept", "Département", choixDepartements, "75", group: "Climat"),
        .toggle("altOn", "Corriger selon l'altitude", false, group: "Climat"),
        .number("altitude", "Altitude du site", unit: "m", 0, min: 0, max: 2500, step: 50, group: "Climat"),
        .choice("ventil", "Ventilation", [Choice("naturelle", "Naturelle (0,8 vol/h)"), Choice("autoreglable", "VMC autoréglable (0,6 vol/h)"),
                                          Choice("hygroB", "VMC hygro B (0,4 vol/h)"), Choice("doubleflux", "VMC double flux (0,1 vol/h équivalent)")], "autoreglable", group: "Ventilation"),
        .number("prix", "Prix de l'énergie", unit: "€/kWh", 0.25, min: 0, step: 0.01, group: "Coût"),
        .number("rendement", "Rendement global de l'installation", unit: "%", 100, min: 10, max: 500, group: "Coût",
                help: "100 % pour l'effet Joule ; COP saisonnier × 100 pour une PAC"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let S = i.num("surface"), h = i.num("hauteur"), P = i.num("perimetre"), ti = i.num("tint")
        guard S > 0, h > 0, P >= 0 else { return .failure("Surface et hauteur doivent être positives.") }
        guard let d = departements.first(where: { $0.code == i.str("dept") }) else { return .failure("Département inconnu.") }
        let alt = i.bool("altOn") ? max(0, i.num("altitude")) : 0
        let tb = d.tb - 0.5 * alt / 100
        let dju = d.dju + 70 * alt / 100
        let dT = ti - tb
        guard dT > 0 else { return .failure("La température intérieure doit dépasser la température de base (\(Fmt.n(tb, 1)) °C).") }

        let aMurBrut = P * h
        let aVit = i.str("modeVit") == "pct" ? aMurBrut * min(max(i.num("pctVit"), 0), 90) / 100 : max(0, i.num("surfVit"))
        guard aVit <= aMurBrut + 1e-9 else { return .failure("La surface de menuiseries dépasse la surface des murs extérieurs (\(Fmt.n(aMurBrut, 1)) m²).") }
        let aMur = aMurBrut - aVit

        func uParoi(_ choix: String, _ table: [String: Double], _ r: Double, _ rs: Double) -> Double? {
            if choix == "aucun" { return 0 }
            if choix == "perso" { return r >= 0 ? 1 / (r + rs) : nil }
            return table[choix]
        }
        guard let uM = uParoi(i.str("murs"), Self.uMursVal, i.num("rMurs"), 0.17),
              let uT = uParoi(i.str("toit"), Self.uToitVal, i.num("rToit"), 0.14),
              let uS = uParoi(i.str("sol"), Self.uSolVal, i.num("rSol"), 0.21) else { return .failure("Résistance thermique invalide.") }
        let uW = Self.uMen[i.str("menuiserie")] ?? 1.6
        let bS: Double = ["vs": 0.8, "tp": 0.5, "lnc": 0.6, "ext": 1.0][i.str("bSol")] ?? 0.8
        let dUtb = max(0, i.num("dUtb"))
        let aT = i.str("toit") == "aucun" ? 0 : S
        let aS = i.str("sol") == "aucun" ? 0 : S

        let hMur = (uM + dUtb) * aMur, hVit = (uW + dUtb) * aVit, hToit = uT * aT, hSol = uS * aS * bS
        let hT = hMur + hVit + hToit + hSol
        let V = S * h
        let n = Self.nVent[i.str("ventil")] ?? 0.6
        let hV = 0.34 * n * V
        let phiT = hT * dT, phiV = hV * dT
        let phi = phiT + phiV
        let pInst = phi * 1.20
        let Gv = hT + hV
        let G = Gv / V
        let C = Gv * dju * 24 / 1000
        let eta = max(0.1, i.num("rendement") / 100)
        let Cf = C / eta
        let cout = Cf * max(0, i.num("prix"))

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Puissance à installer (relance incluse)", value: Fmt.n(pInst, 0), unit: "W", highlight: true),
            KeyResult(label: "Déperditions de base Φ", value: Fmt.n(phi, 0), unit: "W"),
            KeyResult(label: "Ratio surfacique", value: Fmt.n(pInst / S, 0), unit: "W/m²"),
            KeyResult(label: "Gv (déperditions par degré)", value: Fmt.n(Gv, 1), unit: "W/K"),
            KeyResult(label: "Coefficient G", value: Fmt.n(G, 2), unit: "W/m³·K"),
            KeyResult(label: "Consommation annuelle estimée", value: Fmt.n(Cf, 0), unit: "kWh/an"),
            KeyResult(label: "Coût annuel estimé", value: Fmt.n(cout, 0), unit: "€/an"),
        ]
        r.checks = [Check(label: "Ratio surfacique de la puissance installée", computed: Fmt.u(pInst / S, "W/m²", 0),
                          limit: "repère 40–120 W/m²", status: (pInst / S) > 150 ? .warning : .info)]
        r.steps = [
            Step(label: "Conditions de base (\(d.code) \(d.nom)\(alt > 0 ? ", altitude \(Fmt.n(alt, 0)) m" : ""))",
                 formula: "θe = θe,mer − 0,5 × alt/100 ; DJU = DJUmer + 70 × alt/100",
                 substituted: "θe = \(Fmt.n(d.tb, 0)) − 0,5 × \(Fmt.n(alt / 100, 2)) ; DJU = \(Fmt.n(d.dju, 0)) + 70 × \(Fmt.n(alt / 100, 2))",
                 result: "θe = \(Fmt.n(tb, 1)) °C ; ΔT = \(Fmt.n(dT, 1)) K ; DJU = \(Fmt.n(dju, 0))"),
            Step(label: "Surfaces", formula: "Amur = P × h − Amen ; V = S × h",
                 substituted: "Amur = \(Fmt.n(P)) × \(Fmt.n(h)) − \(Fmt.n(aVit, 2)) ; V = \(Fmt.n(S)) × \(Fmt.n(h))",
                 result: "Amur = \(Fmt.n(aMur, 2)) m² ; Amen = \(Fmt.n(aVit, 2)) m² ; V = \(Fmt.n(V, 1)) m³"),
            Step(label: "Coefficient de transmission", formula: "HT = Σ (U + ΔUtb) × A × b",
                 substituted: "HT = (\(Fmt.n(uM, 2)) + \(Fmt.n(dUtb, 2))) × \(Fmt.n(aMur, 2)) + (\(Fmt.n(uW, 2)) + \(Fmt.n(dUtb, 2))) × \(Fmt.n(aVit, 2)) + \(Fmt.n(uT, 2)) × \(Fmt.n(aT)) + \(Fmt.n(uS, 2)) × \(Fmt.n(aS)) × \(Fmt.n(bS, 1))",
                 result: "HT = \(Fmt.n(hT, 2)) W/K"),
            Step(label: "Déperditions par transmission", formula: "ΦT = HT × (θi − θe)",
                 substituted: "ΦT = \(Fmt.n(hT, 2)) × \(Fmt.n(dT, 1))", result: "ΦT = \(Fmt.n(phiT, 0)) W"),
            Step(label: "Déperditions par renouvellement d'air", formula: "ΦV = 0,34 × n × V × (θi − θe)",
                 substituted: "ΦV = 0,34 × \(Fmt.n(n, 1)) × \(Fmt.n(V, 1)) × \(Fmt.n(dT, 1))", result: "ΦV = \(Fmt.n(phiV, 0)) W"),
            Step(label: "Puissance à installer", formula: "P = 1,20 × (ΦT + ΦV)",
                 substituted: "P = 1,20 × (\(Fmt.n(phiT, 0)) + \(Fmt.n(phiV, 0)))", result: "P = \(Fmt.n(pInst, 0)) W"),
            Step(label: "Déperditions spécifiques", formula: "Gv = HT + 0,34 × n × V ; G = Gv / V",
                 substituted: "Gv = \(Fmt.n(hT, 2)) + \(Fmt.n(hV, 2)) ; G = \(Fmt.n(Gv, 2)) / \(Fmt.n(V, 1))",
                 result: "Gv = \(Fmt.n(Gv, 1)) W/K ; G = \(Fmt.n(G, 2)) W/m³·K"),
            Step(label: "Consommation et coût annuels", formula: "C = Gv × DJU × 24 / 1000 / η ; coût = C × prix",
                 substituted: "C = \(Fmt.n(Gv, 1)) × \(Fmt.n(dju, 0)) × 24 / 1000 / \(Fmt.n(eta, 2)) ; coût = \(Fmt.n(Cf, 0)) × \(Fmt.n(i.num("prix"), 3))",
                 result: "C = \(Fmt.n(Cf, 0)) kWh/an ; coût = \(Fmt.n(cout, 0)) €/an"),
        ]
        r.tables = [ResultTable(title: "Détail des déperditions", headers: ["Poste", "A (m²)", "U·b (W/m²·K)", "H (W/K)", "Φ (W)"], rows: [
            ["Murs extérieurs", Fmt.n(aMur, 2), Fmt.n(uM + dUtb, 2), Fmt.n(hMur, 2), Fmt.n(hMur * dT, 0)],
            ["Menuiseries", Fmt.n(aVit, 2), Fmt.n(uW + dUtb, 2), Fmt.n(hVit, 2), Fmt.n(hVit * dT, 0)],
            ["Plafond / toiture", Fmt.n(aT, 2), Fmt.n(uT, 2), Fmt.n(hToit, 2), Fmt.n(hToit * dT, 0)],
            ["Plancher bas", Fmt.n(aS, 2), Fmt.n(uS * bS, 2), Fmt.n(hSol, 2), Fmt.n(hSol * dT, 0)],
            ["Renouvellement d'air", "—", "—", Fmt.n(hV, 2), Fmt.n(phiV, 0)],
            ["Total", "—", "—", Fmt.n(Gv, 2), Fmt.n(phi, 0)],
        ], highlightRow: 5)]
        r.notes = ["T base de \(d.nom) au niveau de la mer : \(Fmt.n(d.tb, 0)) °C ; DJU base 18 : \(Fmt.n(d.dju, 0)).",
                   "Pour un dimensionnement réglementaire, utiliser les U réels (Th-U) et le calculateur « Déperditions par parois »."]
        return r
    }
}

// MARK: - 2. Déperditions par parois

struct ChaufDeperditionsParois: Calculator {
    let id = "chauf.deperditions-parois"
    let title = "Déperditions thermiques par parois"
    let category = Cat.chauffage
    let summary = "Charge thermique d'un local par la méthode EN 12831 : jusqu'à 6 parois (U, A, b), ponts thermiques forfaitaires et ventilation."
    let references = ["NF EN 12831-1:2017 § 6.3.2 (transmission), § 6.3.3 (renouvellement d'air), § 6.3.4 (relance)",
                      "NF EN ISO 13789 (facteur b de réduction de température)",
                      "NF P 52-612/CN (températures extérieures de base)"]
    let limits = ["Ponts thermiques pris forfaitairement par ΔUtb appliqué à toutes les parois saisies",
                  "Facteur b à saisir : 1 vers l'extérieur, 0 à 1 vers un local non chauffé ou le sol",
                  "Débit d'air pris constant (pas de calcul d'infiltration n50)"]

    private static let defaults: [(String, Double, Double, Double)] = [
        ("Murs extérieurs", 0.36, 30, 1), ("Fenêtres", 1.6, 6, 1), ("Plafond sur combles", 0.20, 40, 0.9),
        ("Plancher sur vide sanitaire", 0.30, 40, 0.8), ("Paroi 5", 0, 0, 1), ("Paroi 6", 0, 0, 1),
    ]

    var fields: [Field] {
        var f: [Field] = [
            .number("ti", "Température intérieure θint", unit: "°C", 20, min: 5, max: 35, group: "Températures"),
            .number("te", "Température extérieure de base θe", unit: "°C", -7, min: -40, max: 20, group: "Températures"),
        ]
        for (k, d) in Self.defaults.enumerated() {
            let g = "Paroi \(k + 1)"
            f.append(.text("nom\(k)", "Désignation", d.0, group: g))
            f.append(.number("u\(k)", "U", unit: "W/m²·K", d.1, min: 0, step: 0.01, group: g))
            f.append(.number("a\(k)", "Surface A", unit: "m²", d.2, min: 0, group: g))
            f.append(.number("b\(k)", "Facteur b", unit: "", d.3, min: 0, max: 1, step: 0.1, group: g))
        }
        f += [
            .choice("ptb", "Ponts thermiques forfaitaires ΔUtb", [Choice("0", "Aucun / déjà inclus dans U (0)"), Choice("0.05", "Bien traités (0,05 W/m²·K)"),
                                                                Choice("0.1", "Moyens (0,10 W/m²·K)"), Choice("0.15", "Non traités (0,15 W/m²·K)")], "0.05", group: "Ponts thermiques"),
            .number("volume", "Volume du local", unit: "m³", 100, min: 0, group: "Ventilation"),
            .number("n", "Taux de renouvellement d'air n", unit: "vol/h", 0.5, min: 0, max: 10, step: 0.1, group: "Ventilation"),
            .number("eta", "Efficacité de récupération (double flux)", unit: "%", 0, min: 0, max: 95, group: "Ventilation"),
            .number("frh", "Facteur de relance fRH", unit: "W/m²", 0, min: 0, max: 30, group: "Relance",
                    help: "EN 12831 annexe : 0 sans intermittence, 11 à 22 W/m² selon le temps de relance"),
            .number("sRelance", "Surface au sol pour la relance", unit: "m²", 40, min: 0, group: "Relance"),
        ]
        return f
    }

    func compute(_ i: Inputs) -> CalcResult {
        let dT = i.num("ti") - i.num("te")
        guard dT > 0 else { return .failure("θint doit être supérieure à θe.") }
        let dUtb = Double(i.str("ptb")) ?? 0
        var rows: [[String]] = []
        var hT = 0.0, aTot = 0.0
        var detail: [String] = []
        for k in 0..<6 {
            let u = i.num("u\(k)"), a = i.num("a\(k)"), b = i.num("b\(k)")
            guard u >= 0, a >= 0, b >= 0, b <= 1 else { return .failure("Paroi \(k + 1) : U, A ≥ 0 et 0 ≤ b ≤ 1.") }
            guard a > 0 else { continue }
            let h = (u + dUtb) * a * b
            hT += h; aTot += a
            let nom = i.str("nom\(k)").isEmpty ? "Paroi \(k + 1)" : i.str("nom\(k)")
            rows.append([nom, Fmt.n(u, 2), Fmt.n(a, 2), Fmt.n(b, 2), Fmt.n(h, 2), Fmt.n(h * dT, 0)])
            detail.append("(\(Fmt.n(u, 2)) + \(Fmt.n(dUtb, 2))) × \(Fmt.n(a, 1)) × \(Fmt.n(b, 2))")
        }
        guard !rows.isEmpty else { return .failure("Saisir au moins une paroi de surface non nulle.") }
        let V = i.num("volume"), n = i.num("n"), eta = min(max(i.num("eta"), 0), 95) / 100
        let hV = 0.34 * n * V * (1 - eta)
        let phiT = hT * dT, phiV = hV * dT
        let phiRH = max(0, i.num("frh")) * max(0, i.num("sRelance"))
        let phi = phiT + phiV + phiRH

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Charge thermique de conception ΦHL", value: Fmt.n(phi, 0), unit: "W", highlight: true),
            KeyResult(label: "Déperditions par transmission ΦT", value: Fmt.n(phiT, 0), unit: "W"),
            KeyResult(label: "Déperditions par ventilation ΦV", value: Fmt.n(phiV, 0), unit: "W"),
            KeyResult(label: "Surpuissance de relance ΦRH", value: Fmt.n(phiRH, 0), unit: "W"),
            KeyResult(label: "Coefficient global HT + HV", value: Fmt.n(hT + hV, 1), unit: "W/K"),
        ]
        r.steps = [
            Step(label: "Coefficient de transmission", formula: "HT = Σ (Uk + ΔUtb) × Ak × bk",
                 substituted: "HT = " + detail.joined(separator: " + "), result: "HT = \(Fmt.n(hT, 2)) W/K"),
            Step(label: "Déperditions par transmission", formula: "ΦT = HT × (θint − θe)",
                 substituted: "ΦT = \(Fmt.n(hT, 2)) × \(Fmt.n(dT, 1))", result: "ΦT = \(Fmt.n(phiT, 0)) W"),
            Step(label: "Déperditions par renouvellement d'air", formula: "ΦV = 0,34 × n × V × (1 − ηrec) × (θint − θe)",
                 substituted: "ΦV = 0,34 × \(Fmt.n(n, 2)) × \(Fmt.n(V, 1)) × \(Fmt.n(1 - eta, 2)) × \(Fmt.n(dT, 1))", result: "ΦV = \(Fmt.n(phiV, 0)) W"),
            Step(label: "Relance", formula: "ΦRH = fRH × Asol", substituted: "ΦRH = \(Fmt.n(i.num("frh"))) × \(Fmt.n(i.num("sRelance")))",
                 result: "ΦRH = \(Fmt.n(phiRH, 0)) W"),
            Step(label: "Charge thermique totale", formula: "ΦHL = ΦT + ΦV + ΦRH",
                 substituted: "ΦHL = \(Fmt.n(phiT, 0)) + \(Fmt.n(phiV, 0)) + \(Fmt.n(phiRH, 0))", result: "ΦHL = \(Fmt.n(phi, 0)) W"),
        ]
        rows.append(["Renouvellement d'air", "—", "—", "—", Fmt.n(hV, 2), Fmt.n(phiV, 0)])
        rows.append(["Total", "—", Fmt.n(aTot, 1), "—", Fmt.n(hT + hV, 2), Fmt.n(phiT + phiV, 0)])
        r.tables = [ResultTable(title: "Détail par paroi", headers: ["Paroi", "U", "A (m²)", "b", "H (W/K)", "Φ (W)"], rows: rows, highlightRow: rows.count - 1)]
        if eta > 0 { r.notes.append("Le rendement de récupération réduit le débit équivalent : n_eq = n × (1 − η) = \(Fmt.n(n * (1 - eta), 2)) vol/h.") }
        return r
    }
}

// MARK: - Tubes : diamètres intérieurs et rugosités

/// Diamètres intérieurs (mm) des séries usuelles.
/// Acier : NF EN 10255 série moyenne (M). Cuivre : NF EN 1057 (épaisseurs courantes chauffage).
/// PER : NF EN ISO 15875 (série S 3,2 / 5). Multicouche : dimensions courantes fabricants (PE-Xb/Al/PE-Xb).
private let tubes: [String: [(nom: String, di: Double)]] = [
    "acier": [("DN 10 (3/8\")", 12.5), ("DN 15 (1/2\")", 16.1), ("DN 20 (3/4\")", 21.7), ("DN 25 (1\")", 27.3),
              ("DN 32 (1\"1/4)", 36.0), ("DN 40 (1\"1/2)", 41.9), ("DN 50 (2\")", 53.1), ("DN 65 (2\"1/2)", 68.9),
              ("DN 80 (3\")", 80.9), ("DN 100 (4\")", 105.3), ("DN 125 (5\")", 129.7), ("DN 150 (6\")", 155.4)],
    "cuivre": [("10 × 1", 8), ("12 × 1", 10), ("14 × 1", 12), ("16 × 1", 14), ("18 × 1", 16), ("22 × 1", 20),
               ("28 × 1", 26), ("35 × 1,2", 32.6), ("42 × 1,2", 39.6), ("54 × 1,5", 51), ("64 × 2", 60),
               ("76,1 × 2", 72.1), ("88,9 × 2", 84.9), ("108 × 2,5", 103)],
    "per": [("12 × 1,1", 9.8), ("16 × 1,5", 13), ("20 × 1,9", 16.2), ("25 × 2,3", 20.4), ("32 × 2,9", 26.2),
            ("40 × 3,7", 32.6), ("50 × 4,6", 40.8), ("63 × 5,8", 51.4)],
    "multicouche": [("14 × 2", 10), ("16 × 2", 12), ("20 × 2", 16), ("26 × 3", 20), ("32 × 3", 26),
                    ("40 × 3,5", 33), ("50 × 4", 42), ("63 × 4,5", 54), ("75 × 5", 65)],
]
/// Rugosité absolue (mm) : valeurs usuelles (Idel'cik, guides AICVF).
private let rugosites: [String: Double] = ["acier": 0.045, "cuivre": 0.0015, "per": 0.007, "multicouche": 0.007]
private let choixMateriauxTube = [Choice("acier", "Acier noir (NF EN 10255)"), Choice("cuivre", "Cuivre (NF EN 1057)"),
                                  Choice("per", "PER (NF EN ISO 15875)"), Choice("multicouche", "Multicouche")]

/// Coefficient de frottement : Colebrook-White (itératif) ou Blasius ; laminaire 64/Re.
private func lambdaFrottement(re: Double, rugRel: Double, colebrook: Bool) -> Double {
    guard re > 0 else { return 0 }
    if re < 2300 { return 64 / re }
    if !colebrook { return 0.3164 / pow(re, 0.25) }
    var l = 0.02
    for _ in 0..<50 {
        let x = -2 * log10(rugRel / 3.7 + 2.51 / (re * l.squareRoot()))
        guard x > 0 else { break }
        l = 1 / (x * x)
    }
    return l
}

/// Hydraulique d'un tube : vitesse (m/s), Re, λ, perte de charge linéique R (Pa/m).
private func hydro(qM3s: Double, diMm: Double, f: Fluide, rugMm: Double, colebrook: Bool) -> (v: Double, re: Double, lam: Double, r: Double) {
    let d = diMm / 1000
    guard d > 0 else { return (0, 0, 0, 0) }
    let v = qM3s / (Double.pi * d * d / 4)
    let re = v * d / f.nu
    let lam = lambdaFrottement(re: re, rugRel: rugMm / diMm, colebrook: colebrook)
    return (v, re, lam, lam / d * f.rho * v * v / 2)
}

// MARK: - 3. Débit de chauffage

struct ChaufDebit: Calculator {
    let id = "chauf.debit"
    let title = "Débit de chauffage et de radiateur"
    let category = Cat.chauffage
    let summary = "Débit d'eau (ou d'eau glycolée) nécessaire pour transporter une puissance avec un écart départ/retour donné."
    let references = ["NF EN 12828 (conception des installations de chauffage à eau)",
                      "Bilan énergétique Φ = qm × cp × ΔT (thermodynamique)"]
    let limits = ["Propriétés du fluide prises à la température moyenne départ/retour",
                  "Mélanges glycolés : propriétés moyennes indicatives (vérifier la fiche du fabricant)"]

    var fields: [Field] {[
        .number("p", "Puissance à transporter", unit: "kW", 10, min: 0.01, group: "Besoin"),
        .number("tdep", "Température de départ", unit: "°C", 70, min: 5, max: 110, group: "Régime"),
        .number("tret", "Température de retour", unit: "°C", 50, min: 0, max: 110, group: "Régime"),
        .choice("fluide", "Fluide caloporteur", choixFluides, "eau", group: "Régime"),
        .number("nb", "Nombre d'émetteurs identiques", unit: "", 1, min: 1, step: 1, group: "Besoin",
                help: "Le débit par émetteur est le débit total divisé par ce nombre"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let P = i.num("p") * 1000, td = i.num("tdep"), tr = i.num("tret")
        let dT = td - tr
        guard P > 0 else { return .failure("La puissance doit être positive.") }
        guard dT > 0 else { return .failure("Le départ doit être plus chaud que le retour (ΔT > 0).") }
        let nb = max(1, i.num("nb").rounded())
        let tm = (td + tr) / 2
        let f = fluide(i.str("fluide"), tm)
        let qm = P / (f.cp * 1000 * dT)          // kg/s
        let qv = qm / f.rho                         // m³/s
        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Débit volumique", value: Fmt.n(qv * 3600, 3), unit: "m³/h", highlight: true),
            KeyResult(label: "Débit volumique", value: Fmt.n(qv * 1000, 3), unit: "L/s"),
            KeyResult(label: "Débit massique", value: Fmt.n(qm * 3600, 1), unit: "kg/h"),
            KeyResult(label: "Débit par émetteur", value: Fmt.n(qv * 3_600_000 / nb, 1), unit: "L/h"),
        ]
        r.steps = [
            Step(label: "Propriétés du fluide à θm = (θd + θr)/2", formula: "θm = (\(Fmt.n(td)) + \(Fmt.n(tr))) / 2",
                 substituted: "\(i.choiceLabel("fluide")) : ρ = \(Fmt.n(f.rho, 1)) kg/m³ ; cp = \(Fmt.n(f.cp, 2)) kJ/kg·K",
                 result: "θm = \(Fmt.n(tm, 1)) °C"),
            Step(label: "Débit massique", formula: "qm = Φ / (cp × ΔT)",
                 substituted: "qm = \(Fmt.n(P, 0)) / (\(Fmt.n(f.cp * 1000, 0)) × \(Fmt.n(dT, 1)))", result: "qm = \(Fmt.n(qm, 4)) kg/s"),
            Step(label: "Débit volumique", formula: "qv = qm / ρ",
                 substituted: "qv = \(Fmt.n(qm, 4)) / \(Fmt.n(f.rho, 1))",
                 result: "qv = \(Fmt.n(qv * 3600, 3)) m³/h = \(Fmt.n(qv * 1000, 3)) L/s"),
        ]
        var rows: [[String]] = []
        var hl: Int?
        for (k, d) in [5.0, 7, 10, 15, 20, 25, 30].enumerated() {
            let ff = fluide(i.str("fluide"), td - d / 2)
            let q = P / (ff.cp * 1000 * d) / ff.rho
            if abs(d - dT) < 0.01 { hl = k }
            rows.append([Fmt.u(d, "K", 0), Fmt.n(q * 3600, 3), Fmt.n(q * 1000, 3)])
        }
        r.tables = [ResultTable(title: "Débit selon l'écart de température (même départ)", headers: ["ΔT", "m³/h", "L/s"], rows: rows, highlightRow: hl)]
        r.notes = ["Repère : 1 kW avec ΔT = 20 K ≈ 43 L/h d'eau ; plancher chauffant ΔT 5 à 7 K, radiateurs BT 10 K, radiateurs HT 15 à 20 K."]
        return r
    }
}

// MARK: - 4. Diamètre de tuyauterie

struct ChaufDiametre: Calculator {
    let id = "chauf.diametre"
    let title = "Diamètre de tuyauterie"
    let category = Cat.chauffage
    let summary = "Choix du diamètre d'une canalisation de chauffage selon la vitesse maximale et la perte de charge linéique admissible."
    let references = ["NF EN 12828 (conception des installations de chauffage à eau)",
                      "Équation de Darcy-Weisbach, Colebrook-White / Blasius",
                      "NF EN 10255, NF EN 1057, NF EN ISO 15875 (dimensions des tubes)"]
    let limits = ["Écoulement isotherme, fluide à la température moyenne saisie",
                  "Rugosités de tubes neufs ; prévoir une marge pour l'encrassement des réseaux acier",
                  "Pertes de charge singulières non incluses (calculateur « Pertes singulières »)"]

    var fields: [Field] {[
        .number("q", "Débit", unit: "m³/h", 0.86, min: 0.001, step: 0.01, group: "Débit"),
        .number("t", "Température moyenne du fluide", unit: "°C", 60, min: 0, max: 110, group: "Débit"),
        .choice("fluide", "Fluide", choixFluides, "eau", group: "Débit"),
        .choice("mat", "Matériau", choixMateriauxTube, "cuivre", group: "Tube"),
        .number("vmax", "Vitesse maximale", unit: "m/s", 1.0, min: 0.1, max: 3, step: 0.1, group: "Critères",
                help: "Repères : 0,5 m/s en terminal (bruit), 1 m/s en distribution, 1,5–2 m/s en chaufferie"),
        .number("rmax", "Perte de charge linéique maximale", unit: "Pa/m", 200, min: 10, step: 10, group: "Critères",
                help: "Usuel 100 à 200 Pa/m (1 à 2 mmCE/m)"),
        .choice("loi", "Loi de frottement", [Choice("colebrook", "Colebrook-White"), Choice("blasius", "Blasius (tube lisse)")], "colebrook", group: "Critères"),
        .number("longueur", "Longueur du tronçon", unit: "m", 20, min: 0, group: "Critères"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let q = i.num("q") / 3600, vmax = i.num("vmax"), rmax = i.num("rmax"), L = max(0, i.num("longueur"))
        guard q > 0, vmax > 0, rmax > 0 else { return .failure("Débit, vitesse et perte de charge maximales doivent être positifs.") }
        let mat = i.str("mat")
        guard let serie = tubes[mat], let rug = rugosites[mat] else { return .failure("Matériau inconnu.") }
        let f = fluide(i.str("fluide"), i.num("t"))
        let cole = i.str("loi") == "colebrook"
        var rows: [[String]] = []
        var hl: Int?
        var choisi: (nom: String, di: Double, h: (v: Double, re: Double, lam: Double, r: Double))?
        for t in serie {
            let h = hydro(qM3s: q, diMm: t.di, f: f, rugMm: rug, colebrook: cole)
            let ok = h.v <= vmax && h.r <= rmax
            if ok && choisi == nil { choisi = (t.nom, t.di, h); hl = rows.count }
            rows.append([t.nom, Fmt.n(t.di, 1), Fmt.n(h.v, 2), Fmt.n(h.re, 0), Fmt.n(h.r, 0), ok ? "OK" : (h.v > vmax ? "Vitesse" : "R trop fort")])
        }
        guard let c = choisi else { return .failure("Aucun diamètre de la série ne convient : débit trop élevé pour ce matériau.") }
        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Diamètre retenu", value: c.nom, unit: "", highlight: true),
            KeyResult(label: "Diamètre intérieur", value: Fmt.n(c.di, 1), unit: "mm"),
            KeyResult(label: "Vitesse", value: Fmt.n(c.h.v, 2), unit: "m/s"),
            KeyResult(label: "Perte de charge linéique R", value: Fmt.n(c.h.r, 0), unit: "Pa/m"),
            KeyResult(label: "Perte de charge du tronçon", value: Fmt.n(c.h.r * L / 1000, 2), unit: "kPa"),
        ]
        r.checks = [checkLE("Vitesse d'écoulement", c.h.v, vmax, unit: "m/s", decimals: 2),
                    checkLE("Perte de charge linéique", c.h.r, rmax, unit: "Pa/m", decimals: 0)]
        let d = c.di / 1000
        r.steps = [
            Step(label: "Vitesse", formula: "v = 4 qv / (π d²)",
                 substituted: "v = 4 × \(Fmt.n(q, 6)) / (π × \(Fmt.n(d, 4))²)", result: "v = \(Fmt.n(c.h.v, 3)) m/s"),
            Step(label: "Nombre de Reynolds", formula: "Re = v × d / ν",
                 substituted: "Re = \(Fmt.n(c.h.v, 3)) × \(Fmt.n(d, 4)) / \(Fmt.n(f.nu * 1e6, 3))·10⁻⁶", result: "Re = \(Fmt.n(c.h.re, 0))"),
            Step(label: "Coefficient de frottement", formula: c.h.re < 2300 ? "λ = 64 / Re (laminaire)" : (cole ? "1/√λ = −2 log(ε/(3,7 d) + 2,51/(Re √λ))" : "λ = 0,3164 / Re^0,25"),
                 substituted: cole ? "ε = \(Fmt.n(rug, 4)) mm ; ε/d = \(Fmt.n(rug / c.di, 6))" : "", result: "λ = \(Fmt.n(c.h.lam, 4))"),
            Step(label: "Perte de charge linéique (Darcy-Weisbach)", formula: "R = λ / d × ρ v² / 2",
                 substituted: "R = \(Fmt.n(c.h.lam, 4)) / \(Fmt.n(d, 4)) × \(Fmt.n(f.rho, 1)) × \(Fmt.n(c.h.v, 3))² / 2",
                 result: "R = \(Fmt.n(c.h.r, 1)) Pa/m ; ΔP = R × L = \(Fmt.n(c.h.r * L, 0)) Pa"),
        ]
        r.tables = [ResultTable(title: "Diamètres candidats — \(i.choiceLabel("mat"))", headers: ["Tube", "di (mm)", "v (m/s)", "Re", "R (Pa/m)", "Statut"], rows: rows, highlightRow: hl)]
        return r
    }
}

// MARK: - 5. Débit maximal par diamètre

struct ChaufDebitMax: Calculator {
    let id = "chauf.debit-max"
    let title = "Débit maximal par diamètre"
    let category = Cat.chauffage
    let summary = "Débit et puissance transportables par chaque diamètre d'une série de tubes pour une vitesse et une perte de charge limites."
    let references = ["NF EN 12828", "Équation de Darcy-Weisbach, Colebrook-White",
                      "NF EN 10255, NF EN 1057, NF EN ISO 15875 (dimensions des tubes)"]
    let limits = ["Fluide : eau ou glycol à la température moyenne saisie ; tubes neufs",
                  "Le débit maximal est le plus petit des deux critères (vitesse, perte de charge linéique)"]

    var fields: [Field] {[
        .choice("mat", "Matériau", choixMateriauxTube, "cuivre", group: "Tube"),
        .number("vmax", "Vitesse maximale", unit: "m/s", 1.0, min: 0.1, max: 3, step: 0.1, group: "Critères"),
        .number("rmax", "Perte de charge linéique maximale", unit: "Pa/m", 200, min: 10, step: 10, group: "Critères"),
        .number("t", "Température moyenne", unit: "°C", 60, min: 0, max: 110, group: "Fluide"),
        .choice("fluide", "Fluide", choixFluides, "eau", group: "Fluide"),
        .number("dt", "Écart départ/retour (pour la puissance)", unit: "K", 20, min: 1, max: 60, group: "Fluide"),
        .number("di", "Diamètre intérieur à évaluer", unit: "mm", 20, min: 3, max: 400, group: "Tube",
                help: "Résultat principal pour ce diamètre (ex. cuivre 22 × 1 → 20 mm)"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let vmax = i.num("vmax"), rmax = i.num("rmax"), dt = i.num("dt")
        guard vmax > 0, rmax > 0, dt > 0 else { return .failure("Vitesse, perte de charge et écart de température doivent être positifs.") }
        let mat = i.str("mat")
        guard let serie = tubes[mat], let rug = rugosites[mat] else { return .failure("Matériau inconnu.") }
        let f = fluide(i.str("fluide"), i.num("t"))

        /// Débit max (m³/s) : par vitesse, puis réduit par dichotomie si R > Rmax.
        func qmax(_ di: Double) -> (q: Double, crit: String) {
            let d = di / 1000
            let qv = vmax * Double.pi * d * d / 4
            if hydro(qM3s: qv, diMm: di, f: f, rugMm: rug, colebrook: true).r <= rmax { return (qv, "vitesse") }
            var lo = 0.0, hi = qv
            for _ in 0..<60 {
                let mid = (lo + hi) / 2
                if hydro(qM3s: mid, diMm: di, f: f, rugMm: rug, colebrook: true).r <= rmax { lo = mid } else { hi = mid }
            }
            return (lo, "perte de charge")
        }
        var rows: [[String]] = []
        var hl: Int?
        for t in serie {
            let m = qmax(t.di)
            if abs(t.di - i.num("di")) < 0.05 { hl = rows.count }
            rows.append([t.nom, Fmt.n(t.di, 1), Fmt.n(m.q * 3600, 3), Fmt.n(m.q * 1000, 3),
                         Fmt.n(m.q * f.rho * f.cp * dt, 1), m.crit])
        }
        let di = i.num("di")
        guard di > 0 else { return .failure("Diamètre intérieur invalide.") }
        let m = qmax(di)
        let h = hydro(qM3s: m.q, diMm: di, f: f, rugMm: rug, colebrook: true)
        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Débit maximal (di = \(Fmt.n(di, 1)) mm)", value: Fmt.n(m.q * 3600, 3), unit: "m³/h", highlight: true),
            KeyResult(label: "Débit maximal", value: Fmt.n(m.q * 1000, 3), unit: "L/s"),
            KeyResult(label: "Puissance transportable (ΔT \(Fmt.n(dt, 0)) K)", value: Fmt.n(m.q * f.rho * f.cp * dt, 1), unit: "kW"),
            KeyResult(label: "Critère dimensionnant", value: m.crit, unit: ""),
        ]
        r.steps = [
            Step(label: "Débit limité par la vitesse", formula: "qv = vmax × π d² / 4",
                 substituted: "qv = \(Fmt.n(vmax, 2)) × π × \(Fmt.n(di / 1000, 4))² / 4", result: "qv = \(Fmt.n(vmax * Double.pi * pow(di / 1000, 2) / 4 * 3600, 3)) m³/h"),
            Step(label: "Vérification de la perte de charge (Darcy-Weisbach / Colebrook)", formula: "R = λ / d × ρ v² / 2 ≤ Rmax",
                 substituted: "v = \(Fmt.n(h.v, 3)) m/s ; λ = \(Fmt.n(h.lam, 4))", result: "R = \(Fmt.n(h.r, 0)) Pa/m (Rmax = \(Fmt.n(rmax, 0)))"),
            Step(label: "Puissance transportable", formula: "Φ = qv × ρ × cp × ΔT",
                 substituted: "Φ = \(Fmt.n(m.q, 6)) × \(Fmt.n(f.rho, 1)) × \(Fmt.n(f.cp, 2)) × \(Fmt.n(dt, 0))", result: "Φ = \(Fmt.n(m.q * f.rho * f.cp * dt, 2)) kW"),
        ]
        r.tables = [ResultTable(title: "Débits maximaux — \(i.choiceLabel("mat"))", headers: ["Tube", "di (mm)", "m³/h", "L/s", "kW", "Critère"], rows: rows, highlightRow: hl)]
        return r
    }
}

// MARK: - 6. Kv de vanne

private let serieKvs: [Double] = [0.63, 1, 1.6, 2.5, 4, 6.3, 10, 16, 25, 40]   // série Renard R5 (CEI 60534 / NF EN 60534-2-3)

struct ChaufKvVanne: Calculator {
    let id = "chauf.kv-vanne"
    let title = "Kv de vanne et autorité"
    let category = Cat.chauffage
    let summary = "Coefficient Kv d'une vanne de régulation, choix du Kvs normalisé et autorité de la vanne sur son circuit."
    let references = ["NF EN 60534-2-3 (vannes de régulation — coefficient de débit)",
                      "NF EN 60534-1 (définitions Kv / Kvs)",
                      "Guide AICVF / CIBSE : autorité de vanne a ≥ 0,5"]
    let limits = ["Liquide incompressible, écoulement non cavitant, Kv = Q √(ρ/ρ0 / ΔP)",
                  "Kvs choisi dans la série R5 (0,63 à 40 m³/h) au plus proche en échelle logarithmique"]

    var fields: [Field] {[
        .number("q", "Débit nominal Q", unit: "m³/h", 1.5, min: 0.001, step: 0.1, group: "Circuit"),
        .number("dpv", "Perte de charge visée dans la vanne ΔPv", unit: "bar", 0.25, min: 0.001, step: 0.05, group: "Circuit"),
        .number("dpc", "Perte de charge du circuit à débit variable ΔPc", unit: "bar", 0.15, min: 0, step: 0.05, group: "Circuit",
                help: "Partie du circuit dont le débit varie avec l'ouverture de la vanne (hors vanne)"),
        .number("rho", "Masse volumique du fluide", unit: "kg/m³", 1000, min: 500, max: 1500, group: "Fluide"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let Q = i.num("q"), dpv = i.num("dpv"), dpc = max(0, i.num("dpc")), rho = i.num("rho")
        guard Q > 0, dpv > 0, rho > 0 else { return .failure("Débit, ΔP vanne et masse volumique doivent être positifs.") }
        let sg = rho / 1000
        let kv = Q * (sg / dpv).squareRoot()
        let kvs = serieKvs.min { abs(log($0 / kv)) < abs(log($1 / kv)) } ?? kv
        let dpReel = sg * pow(Q / kvs, 2)
        let a = dpReel / (dpReel + dpc)
        let aTh = dpv / (dpv + dpc)
        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Kvs normalisé retenu", value: Fmt.n(kvs, 2), unit: "m³/h", highlight: true),
            KeyResult(label: "Kv calculé", value: Fmt.n(kv, 2), unit: "m³/h"),
            KeyResult(label: "ΔP réelle dans la vanne (Kvs)", value: Fmt.n(dpReel, 3), unit: "bar"),
            KeyResult(label: "Autorité réelle a", value: Fmt.n(a, 2), unit: ""),
        ]
        let st: Status = a >= 0.5 ? .ok : (a >= 0.25 ? .warning : .fail)
        r.checks = [Check(label: "Autorité de la vanne", computed: Fmt.n(a, 2), limit: "≥ 0,50 (0,25 mini)", status: st)]
        if kv > (serieKvs.last ?? 40) * 1.3 || kv < (serieKvs.first ?? 0.63) / 1.3 {
            r.checks.append(Check(label: "Kv dans la plage de la série R5", computed: Fmt.n(kv, 2), limit: "0,63 à 40 m³/h", status: .warning))
        }
        r.steps = [
            Step(label: "Coefficient de débit", formula: "Kv = Q × √(ρ/ρ0 / ΔPv)",
                 substituted: "Kv = \(Fmt.n(Q, 3)) × √(\(Fmt.n(sg, 3)) / \(Fmt.n(dpv, 3)))", result: "Kv = \(Fmt.n(kv, 3)) m³/h"),
            Step(label: "Choix du Kvs normalisé (série R5)", formula: "Kvs ≈ Kv", substituted: "", result: "Kvs = \(Fmt.n(kvs, 2)) m³/h"),
            Step(label: "Perte de charge réelle", formula: "ΔPv = ρ/ρ0 × (Q / Kvs)²",
                 substituted: "ΔPv = \(Fmt.n(sg, 3)) × (\(Fmt.n(Q, 3)) / \(Fmt.n(kvs, 2)))²", result: "ΔPv = \(Fmt.n(dpReel, 3)) bar"),
            Step(label: "Autorité", formula: "a = ΔPv / (ΔPv + ΔPc)",
                 substituted: "a = \(Fmt.n(dpReel, 3)) / (\(Fmt.n(dpReel, 3)) + \(Fmt.n(dpc, 3)))",
                 result: "a = \(Fmt.n(a, 2)) (visée : \(Fmt.n(aTh, 2)))"),
        ]
        var rows: [[String]] = []
        var hl: Int?
        for (k, s) in serieKvs.enumerated() {
            let dp = sg * pow(Q / s, 2)
            if s == kvs { hl = k }
            rows.append([Fmt.n(s, 2), Fmt.n(dp, 3), Fmt.n(dp * 100, 1), Fmt.n(dp / (dp + dpc), 2)])
        }
        r.tables = [ResultTable(title: "Série de Kvs", headers: ["Kvs (m³/h)", "ΔPv (bar)", "ΔPv (kPa)", "Autorité"], rows: rows, highlightRow: hl)]
        r.notes = ["En pratique on choisit souvent le Kvs immédiatement inférieur au Kv calculé pour garantir l'autorité, au prix d'une ΔP plus élevée."]
        return r
    }
}

// MARK: - 7. Bouteille de découplage

struct ChaufBouteille: Calculator {
    let id = "chauf.bouteille-decouplage"
    let title = "Bouteille de découplage"
    let category = Cat.chauffage
    let summary = "Diamètre et hauteur d'une bouteille de découplage hydraulique (vitesse 0,1 m/s et règle des 3d), 1 à 4 circuits secondaires."
    let references = ["Règles de l'art (guides AICVF, Recknagel) : vitesse ≤ 0,1–0,2 m/s, règle des 3d",
                      "NF EN 12828 (conception des installations de chauffage à eau)"]
    let limits = ["Dimensionnement de pré-étude : vérifier avec la documentation du fabricant",
                  "Règle des 3d : D = 3 × d (d = diamètre intérieur du plus gros piquage), piquages espacés d'au moins 3d en hauteur selon la pratique courante",
                  "Diamètre des piquages estimé à 1 m/s s'il n'est pas saisi"]

    var fields: [Field] {[
        .number("qp", "Débit primaire (générateurs)", unit: "m³/h", 3.5, min: 0, step: 0.1, group: "Primaire"),
        .number("nc", "Nombre de circuits secondaires", unit: "", 2, min: 1, max: 4, step: 1, group: "Secondaires"),
        .number("q1", "Débit circuit 1", unit: "m³/h", 2.0, min: 0, step: 0.1, group: "Secondaires"),
        .number("q2", "Débit circuit 2", unit: "m³/h", 1.5, min: 0, step: 0.1, group: "Secondaires"),
        .number("q3", "Débit circuit 3", unit: "m³/h", 0, min: 0, step: 0.1, group: "Secondaires"),
        .number("q4", "Débit circuit 4", unit: "m³/h", 0, min: 0, step: 0.1, group: "Secondaires"),
        .number("v", "Vitesse verticale admissible", unit: "m/s", 0.1, min: 0.02, max: 0.5, step: 0.01, group: "Critères"),
        .number("dpiq", "Diamètre intérieur du plus gros piquage (0 = calculé)", unit: "mm", 0, min: 0, group: "Critères"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let nc = Int(min(max(i.num("nc").rounded(), 1), 4))
        let qs = (1...nc).map { max(0, i.num("q\($0)")) }
        let qsec = qs.reduce(0, +), qp = max(0, i.num("qp")), v = i.num("v")
        let qmax = max(qp, qsec), qPiq = max(qp, qs.max() ?? 0)
        guard qmax > 0, v > 0 else { return .failure("Saisir des débits et une vitesse positifs.") }
        let dV = (4 * qmax / 3600 / (Double.pi * v)).squareRoot() * 1000
        let dPiqCalc = (4 * qPiq / 3600 / (Double.pi * 1.0)).squareRoot() * 1000
        let dPiq = i.num("dpiq") > 0 ? i.num("dpiq") : dPiqCalc
        let d3 = 3 * dPiq
        let D = max(dV, d3)
        // DN commerciaux de tube acier (diamètres intérieurs NF EN 10255 / EN 10216)
        let dns: [(String, Double)] = [("DN 50", 53.1), ("DN 65", 68.9), ("DN 80", 80.9), ("DN 100", 105.3), ("DN 125", 129.7),
                                       ("DN 150", 155.4), ("DN 200", 206.5), ("DN 250", 260.4), ("DN 300", 309.7), ("DN 350", 339.6), ("DN 400", 388.8)]
        let dn = dns.first { $0.1 >= D }
        let Dr = dn?.1 ?? D
        let vReel = qmax / 3600 / (Double.pi * pow(Dr / 1000, 2) / 4)
        let nPiq = max(2, nc) // piquages par côté (secondaires d'un côté, primaire de l'autre)
        let H = Double(nPiq - 1) * 3 * dPiq + 2 * Dr
        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Diamètre de bouteille retenu", value: dn?.0 ?? "Ø \(Fmt.n(D, 0)) mm (hors série)", unit: "", highlight: true),
            KeyResult(label: "Diamètre intérieur minimal", value: Fmt.n(D, 0), unit: "mm"),
            KeyResult(label: "Débit dimensionnant", value: Fmt.n(qmax, 2), unit: "m³/h"),
            KeyResult(label: "Vitesse réelle dans la bouteille", value: Fmt.n(vReel, 3), unit: "m/s"),
            KeyResult(label: "Hauteur indicative", value: Fmt.n(H, 0), unit: "mm"),
        ]
        r.checks = [checkLE("Vitesse verticale", vReel, v, unit: "m/s", decimals: 3)]
        if qp < qsec {
            r.checks.append(Check(label: "Débit primaire ≥ Σ débits secondaires", computed: Fmt.u(qp, "m³/h", 2), limit: "≥ \(Fmt.u(qsec, "m³/h", 2))", status: .warning))
        }
        r.steps = [
            Step(label: "Débit dimensionnant", formula: "Qmax = max(Qprim ; Σ Qsec)",
                 substituted: "Qmax = max(\(Fmt.n(qp, 2)) ; " + qs.map { Fmt.n($0, 2) }.joined(separator: " + ") + ")", result: "Qmax = \(Fmt.n(qmax, 2)) m³/h"),
            Step(label: "Critère de vitesse", formula: "D = √(4 Qmax / (π v))",
                 substituted: "D = √(4 × \(Fmt.n(qmax / 3600, 5)) / (π × \(Fmt.n(v, 2))))", result: "D = \(Fmt.n(dV, 0)) mm"),
            Step(label: "Diamètre du plus gros piquage", formula: i.num("dpiq") > 0 ? "d saisi" : "d = √(4 Q / (π × 1 m/s))",
                 substituted: i.num("dpiq") > 0 ? "" : "d = √(4 × \(Fmt.n(qPiq / 3600, 5)) / π)", result: "d = \(Fmt.n(dPiq, 1)) mm"),
            Step(label: "Règle des 3d", formula: "D ≥ 3 × d", substituted: "D ≥ 3 × \(Fmt.n(dPiq, 1))", result: "D ≥ \(Fmt.n(d3, 0)) mm"),
            Step(label: "Hauteur indicative", formula: "H = (n − 1) × 3d + 2 D (n = piquages du côté le plus chargé)",
                 substituted: "H = \(nPiq - 1) × 3 × \(Fmt.n(dPiq, 1)) + 2 × \(Fmt.n(Dr, 1))", result: "H ≈ \(Fmt.n(H, 0)) mm"),
        ]
        r.notes = ["Prévoir purgeur en partie haute et vidange / pot à boues en partie basse.",
                   "Raccorder les départs en partie haute et les retours en partie basse ; décaler les piquages primaire/secondaire d'au moins 3d."]
        return r
    }
}

// MARK: - 8. Puissance réelle d'un radiateur

struct ChaufRadiateur: Calculator {
    let id = "chauf.radiateur"
    let title = "Puissance réelle d'un radiateur"
    let category = Cat.chauffage
    let summary = "Puissance émise par un radiateur hors des conditions nominales EN 442 (75/65/20, ΔT 50 K) selon le régime d'eau réel."
    let references = ["NF EN 442-2 (radiateurs et convecteurs — méthodes d'essai et d'évaluation), Φ = Φ50 × (ΔT/50)^n",
                      "NF EN 442-2 § 5 : ΔT logarithmique, arithmétique admis si (θr − θi)/(θd − θi) ≥ 0,7"]
    let limits = ["Exposant n à prendre sur la fiche du fabricant (1,25 à 1,35 pour les radiateurs, 1,4 à 1,5 pour les convecteurs)",
                  "Conditions nominales EN 442 : 75/65/20 °C"]

    var fields: [Field] {[
        .number("pnom", "Puissance nominale Φ50 (75/65/20)", unit: "W", 1500, min: 1, group: "Radiateur"),
        .number("n", "Exposant n", unit: "", 1.3, min: 1, max: 2, step: 0.01, group: "Radiateur"),
        .number("td", "Température de départ", unit: "°C", 55, min: 20, max: 110, group: "Régime réel"),
        .number("tr", "Température de retour", unit: "°C", 45, min: 15, max: 110, group: "Régime réel"),
        .number("ti", "Température ambiante", unit: "°C", 20, min: 5, max: 30, group: "Régime réel"),
        .choice("methode", "Écart de température", [Choice("log", "Logarithmique (EN 442)"), Choice("arith", "Arithmétique")], "log", group: "Régime réel"),
        .number("besoin", "Besoin de la pièce (0 = non vérifié)", unit: "W", 0, min: 0, group: "Vérification"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let pn = i.num("pnom"), n = i.num("n"), td = i.num("td"), tr = i.num("tr"), ti = i.num("ti")
        guard pn > 0, n > 0 else { return .failure("Puissance nominale et exposant doivent être positifs.") }
        guard td >= tr, tr > ti else { return .failure("Il faut θdépart ≥ θretour > θambiante.") }
        let dtA = (td + tr) / 2 - ti
        let dtL = td == tr ? td - ti : (td - tr) / log((td - ti) / (tr - ti))
        let logm = i.str("methode") == "log"
        let dt = logm ? dtL : dtA
        let f = pow(dt / 50, n)
        let p = pn * f
        let ratio = (tr - ti) / (td - ti)
        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Puissance réelle émise", value: Fmt.n(p, 0), unit: "W", highlight: true),
            KeyResult(label: "Facteur de correction", value: Fmt.n(f, 3), unit: ""),
            KeyResult(label: "ΔT retenu", value: Fmt.n(dt, 2), unit: "K"),
            KeyResult(label: "ΔT log / arithmétique", value: "\(Fmt.n(dtL, 2)) / \(Fmt.n(dtA, 2))", unit: "K"),
            KeyResult(label: "Débit d'eau correspondant", value: Fmt.n(td > tr ? p / (4190 * (td - tr)) * 3600 : 0, 1), unit: "kg/h"),
        ]
        if !logm && ratio < 0.7 {
            r.checks.append(Check(label: "Validité de l'écart arithmétique", computed: Fmt.n(ratio, 2), limit: "≥ 0,70 (sinon ΔT log)", status: .warning))
        }
        if i.num("besoin") > 0 {
            r.checks.append(checkGE("Puissance émise ≥ besoin", p, i.num("besoin"), unit: "W", decimals: 0))
            r.keyResults.append(KeyResult(label: "Φ50 nécessaire pour le besoin", value: Fmt.n(i.num("besoin") / f, 0), unit: "W"))
        }
        r.steps = [
            Step(label: "Écart logarithmique", formula: "ΔTlog = (θd − θr) / ln((θd − θi)/(θr − θi))",
                 substituted: "ΔTlog = (\(Fmt.n(td)) − \(Fmt.n(tr))) / ln(\(Fmt.n(td - ti)) / \(Fmt.n(tr - ti)))", result: "ΔTlog = \(Fmt.n(dtL, 2)) K"),
            Step(label: "Écart arithmétique", formula: "ΔTar = (θd + θr)/2 − θi",
                 substituted: "ΔTar = (\(Fmt.n(td)) + \(Fmt.n(tr)))/2 − \(Fmt.n(ti))", result: "ΔTar = \(Fmt.n(dtA, 2)) K"),
            Step(label: "Puissance réelle", formula: "Φ = Φ50 × (ΔT / 50)^n",
                 substituted: "Φ = \(Fmt.n(pn, 0)) × (\(Fmt.n(dt, 2)) / 50)^\(Fmt.n(n, 2))", result: "Φ = \(Fmt.n(p, 0)) W"),
        ]
        var rows: [[String]] = []
        for (d, rr) in [(90.0, 70.0), (80, 60), (75, 65), (70, 50), (60, 40), (55, 45), (50, 40), (45, 35), (40, 30), (35, 30)] where rr > ti {
            let l = (d - rr) / log((d - ti) / (rr - ti))
            let dd = logm ? l : (d + rr) / 2 - ti
            rows.append(["\(Fmt.n(d, 0))/\(Fmt.n(rr, 0))/\(Fmt.n(ti, 0))", Fmt.n(dd, 1), Fmt.n(pow(dd / 50, n), 3), Fmt.n(pn * pow(dd / 50, n), 0)])
        }
        r.tables = [ResultTable(title: "Puissance selon le régime", headers: ["Régime", "ΔT (K)", "Facteur", "Φ (W)"], rows: rows)]
        return r
    }
}

// MARK: - 9. Pertes de charge singulières

struct ChaufPertesSingulieres: Calculator {
    let id = "chauf.pertes-singulieres"
    let title = "Pertes de charge singulières"
    let category = Cat.chauffage
    let summary = "Somme des pertes de charge des accessoires d'un tronçon : ΔP = ΣK × ρv²/2."
    let references = ["Idel'cik, Mémento des pertes de charge (coefficients K)",
                      "Recknagel, Manuel pratique du génie climatique (valeurs ζ usuelles)"]
    let limits = ["Coefficients K moyens, indicatifs : utiliser les valeurs du fabricant (Kv) pour les robinetteries",
                  "Vitesse de référence : celle du tube du tronçon"]

    // Coefficients ζ usuels (Recknagel / Idel'cik)
    private static let accessoires: [(id: String, nom: String, k: Double, def: Double)] = [
        ("coude90", "Coude 90° standard (r/d ≈ 1)", 1.0, 6), ("coude90gr", "Coude 90° grand rayon (r/d ≥ 2)", 0.5, 0),
        ("coude45", "Coude 45°", 0.4, 0), ("teDir", "Té, passage direct", 0.5, 2), ("teDeriv", "Té, dérivation", 1.5, 1),
        ("vanneBoisseau", "Vanne à boisseau sphérique ouverte", 0.2, 2), ("robArret", "Robinet d'arrêt à soupape droit", 4.0, 0),
        ("clapet", "Clapet anti-retour", 2.5, 0), ("robRadiateur", "Robinet de radiateur", 4.0, 1),
        ("reduction", "Réduction / élargissement", 0.5, 0), ("chaudiere", "Traversée de chaudière / échangeur", 2.5, 0),
        ("radiateur", "Radiateur", 2.5, 1),
    ]

    var fields: [Field] {
        var f: [Field] = [
            .number("q", "Débit", unit: "m³/h", 0.5, min: 0.001, step: 0.05, group: "Tronçon"),
            .number("di", "Diamètre intérieur", unit: "mm", 16, min: 3, group: "Tronçon"),
            .number("rho", "Masse volumique", unit: "kg/m³", 983, min: 500, max: 1500, group: "Tronçon"),
        ]
        for a in Self.accessoires {
            f.append(.number("n_\(a.id)", "\(a.nom) (K = \(Fmt.n(a.k, 1)))", unit: "u", a.def, min: 0, step: 1, group: "Accessoires"))
        }
        f.append(.number("kAutre", "Autres ΣK", unit: "", 0, min: 0, step: 0.1, group: "Accessoires"))
        return f
    }

    func compute(_ i: Inputs) -> CalcResult {
        let q = i.num("q") / 3600, d = i.num("di") / 1000, rho = i.num("rho")
        guard q > 0, d > 0, rho > 0 else { return .failure("Débit, diamètre et masse volumique doivent être positifs.") }
        let v = q / (Double.pi * d * d / 4)
        let pd = rho * v * v / 2
        var rows: [[String]] = []
        var sk = 0.0
        for a in Self.accessoires {
            let n = max(0, i.num("n_\(a.id)").rounded())
            guard n > 0 else { continue }
            sk += n * a.k
            rows.append([a.nom, Fmt.n(n, 0), Fmt.n(a.k, 2), Fmt.n(n * a.k, 2), Fmt.n(n * a.k * pd, 0)])
        }
        let ka = max(0, i.num("kAutre"))
        if ka > 0 { sk += ka; rows.append(["Autres", "—", "—", Fmt.n(ka, 2), Fmt.n(ka * pd, 0)]) }
        let dp = sk * pd
        rows.append(["Total", "—", "—", Fmt.n(sk, 2), Fmt.n(dp, 0)])
        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Pertes de charge singulières", value: Fmt.n(dp / 1000, 2), unit: "kPa", highlight: true),
            KeyResult(label: "Soit", value: Fmt.n(dp / 9806.65 * 1000, 0), unit: "mmCE"),
            KeyResult(label: "Somme des coefficients ΣK", value: Fmt.n(sk, 2), unit: ""),
            KeyResult(label: "Vitesse", value: Fmt.n(v, 2), unit: "m/s"),
            KeyResult(label: "Pression dynamique ρv²/2", value: Fmt.n(pd, 0), unit: "Pa"),
        ]
        r.steps = [
            Step(label: "Vitesse", formula: "v = 4 qv / (π d²)", substituted: "v = 4 × \(Fmt.n(q, 6)) / (π × \(Fmt.n(d, 4))²)", result: "v = \(Fmt.n(v, 3)) m/s"),
            Step(label: "Pression dynamique", formula: "pd = ρ v² / 2", substituted: "pd = \(Fmt.n(rho, 0)) × \(Fmt.n(v, 3))² / 2", result: "pd = \(Fmt.n(pd, 1)) Pa"),
            Step(label: "Pertes singulières", formula: "ΔP = ΣK × pd", substituted: "ΔP = \(Fmt.n(sk, 2)) × \(Fmt.n(pd, 1))", result: "ΔP = \(Fmt.n(dp, 0)) Pa"),
        ]
        r.tables = [ResultTable(title: "Détail des accessoires", headers: ["Accessoire", "Qté", "K", "n × K", "ΔP (Pa)"], rows: rows, highlightRow: rows.count - 1)]
        return r
    }
}

// MARK: - 10. Vase d'expansion

/// Coefficient de dilatation de l'eau de 10 °C à θ : e = ρ(10)/ρ(θ) − 1 (EN 12828 annexe D, table de ρ ci-dessus).
/// Calage sur e(90 °C) = 3,56 % (eau, EN 12828 annexe D), 4,57 % (MEG 30 %) et 4,89 % (MPG 30 %, données fabricants) ; forme de la courbe selon la table ρ(θ) de l'eau.
private func coefDilatation(_ fl: String, _ tmax: Double) -> Double {
    let eW = rhoEau(10) / rhoEau(tmax) - 1
    let eW90 = rhoEau(10) / rhoEau(90) - 1
    switch fl {
    case "meg30": return eW * 0.0457 / eW90
    case "mpg30": return eW * 0.0489 / eW90
    default: return eW * 0.0356 / eW90
    }
}
private let taillesVases: [Double] = [8, 12, 18, 25, 35, 50, 80, 100, 140, 200, 250, 300, 400, 500, 600, 800, 1000, 1500]

struct ChaufVaseExpansion: Calculator {
    let id = "chauf.vase-expansion"
    let title = "Vase d'expansion (NF EN 12828)"
    let category = Cat.chauffage
    let summary = "Volume nominal d'un vase d'expansion à membrane, pression de gonflage et pression de remplissage à froid d'une installation de chauffage fermée."
    let references = ["NF EN 12828+A1 § 4.6 et annexe D (vases d'expansion à membrane)",
                      "NF EN 13831 (vases d'expansion fermés à membrane incorporée)",
                      "DTU 65.11 (dispositifs de sécurité des installations de chauffage central)"]
    let limits = ["Vase placé côté aspiration du circulateur, pression atmosphérique 1 bar",
                  "Réserve d'eau mini VWR = max(0,5 % V ; 3 L) ; marge soupape max(0,5 bar ; 10 % psv)",
                  "Coefficients de dilatation glycolés indicatifs (fiche fabricant à privilégier)",
                  "Estimation du volume d'eau : ratios forfaitaires 11 L/kW (radiateurs) et 15 L/kW (plancher chauffant)"]

    var fields: [Field] {[
        .choice("modeV", "Volume d'eau de l'installation", [Choice("saisi", "Saisi"), Choice("estime", "Estimé selon la puissance")], "saisi", group: "Installation"),
        .number("v", "Volume d'eau V", unit: "L", 150, min: 1, group: "Installation"),
        .number("pkw", "Puissance installée (estimation)", unit: "kW", 15, min: 0.1, group: "Installation"),
        .choice("emetteur", "Émetteurs (estimation)", [Choice("rad", "Radiateurs (11 L/kW)"), Choice("pc", "Plancher chauffant (15 L/kW)")], "rad", group: "Installation"),
        .choice("fluide", "Fluide", choixFluides, "eau", group: "Installation"),
        .number("tmax", "Température maximale de fonctionnement", unit: "°C", 90, min: 20, max: 110, group: "Installation"),
        .number("psv", "Pression de tarage de la soupape psv", unit: "bar", 3, min: 1, max: 10, step: 0.5, group: "Pressions"),
        .number("hst", "Hauteur statique Hst (vase → point haut)", unit: "m", 6, min: 0, max: 100, group: "Pressions"),
        .number("dh", "Dénivelé soupape au-dessus du vase Δh", unit: "m", 0, min: -20, max: 20, group: "Pressions",
                help: "Positif si la soupape est plus haute que le vase (la pression au vase est alors supérieure)"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let estime = i.str("modeV") == "estime"
        let ratio = i.str("emetteur") == "pc" ? 15.0 : 11.0
        let V = estime ? i.num("pkw") * ratio : i.num("v")
        let tmax = i.num("tmax"), psv = i.num("psv"), hst = max(0, i.num("hst")), dh = i.num("dh")
        guard V > 0 else { return .failure("Le volume d'eau doit être positif.") }
        guard tmax > 10 else { return .failure("La température maximale doit dépasser 10 °C.") }
        let e = coefDilatation(i.str("fluide"), tmax)
        let Vexp = V * e
        let Vwr = max(0.005 * V, 3)            // réserve d'eau mini (EN 12828 annexe D)
        let Ve = Vexp + Vwr
        let p0 = max(0.5, 0.3 + hst / 10)        // pression de gonflage : statique + 0,3 bar (vaporisation/NPSH)
        let marge = max(0.5, 0.1 * psv)
        let pf = psv - marge + 0.098 * dh
        guard pf > p0 else { return .failure("Pression finale (\(Fmt.n(pf, 2)) bar) ≤ pression de gonflage (\(Fmt.n(p0, 2)) bar) : augmenter la soupape ou réduire Hst.") }
        let EU = (pf - p0) / (pf + 1)
        let vmin = Ve / EU
        guard let vn = taillesVases.first(where: { $0 >= vmin - 1e-9 }) else {
            return .failure("Volume minimal \(Fmt.n(vmin, 0)) L supérieur à 1500 L : prévoir plusieurs vases ou un maintien de pression.")
        }
        // Pression de remplissage : le vase choisi atteint pf exactement à θmax.
        let gazChaud = vn * (p0 + 1) / (pf + 1)
        let eauFroid = vn - gazChaud - Vexp           // réserve d'eau réelle à froid
        let pi = (p0 + 1) * vn / (vn - eauFroid) - 1
        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Volume nominal du vase", value: Fmt.n(vn, 0), unit: "L", highlight: true),
            KeyResult(label: "Volume minimal calculé", value: Fmt.n(vmin, 1), unit: "L"),
            KeyResult(label: "Pression de gonflage p0", value: Fmt.n(p0, 2), unit: "bar"),
            KeyResult(label: "Pression de remplissage à froid", value: Fmt.n(pi, 2), unit: "bar"),
            KeyResult(label: "Pression finale pe", value: Fmt.n(pf, 2), unit: "bar"),
            KeyResult(label: "Volume d'expansion Ve", value: Fmt.n(Ve, 2), unit: "L"),
            KeyResult(label: "Coefficient d'utilisation EU", value: Fmt.n(EU, 3), unit: ""),
        ]
        r.checks = [
            checkGE("Réserve d'eau à froid VWR", eauFroid, Vwr, unit: "L", decimals: 2),
            checkGE("Remplissage ≥ p0 + 0,2 bar", pi, p0 + 0.2, unit: "bar", decimals: 2),
            checkGE("Volume nominal ≥ volume minimal", vn, vmin, unit: "L", decimals: 1),
        ]
        var steps: [Step] = []
        if estime {
            steps.append(Step(label: "Volume d'eau estimé", formula: "V = P × ratio", substituted: "V = \(Fmt.n(i.num("pkw"))) × \(Fmt.n(ratio, 0))", result: "V = \(Fmt.n(V, 0)) L"))
        }
        steps += [
            Step(label: "Coefficient de dilatation (10 °C → θmax)", formula: "e = ρ(10 °C) / ρ(θmax) − 1",
                 substituted: "\(i.choiceLabel("fluide")), θmax = \(Fmt.n(tmax, 0)) °C", result: "e = \(Fmt.pct(e * 100, 2))"),
            Step(label: "Volume d'expansion", formula: "Ve = V × e + max(0,005 V ; 3 L)",
                 substituted: "Ve = \(Fmt.n(V, 1)) × \(Fmt.n(e, 4)) + \(Fmt.n(Vwr, 2))", result: "Ve = \(Fmt.n(Ve, 2)) L"),
            Step(label: "Pression de gonflage", formula: "p0 = max(0,5 ; 0,3 + Hst/10)",
                 substituted: "p0 = max(0,5 ; 0,3 + \(Fmt.n(hst, 1))/10)", result: "p0 = \(Fmt.n(p0, 2)) bar"),
            Step(label: "Pression finale au vase", formula: "pe = psv − max(0,5 ; 0,1 psv) + 0,098 × Δh",
                 substituted: "pe = \(Fmt.n(psv, 2)) − \(Fmt.n(marge, 2)) + 0,098 × \(Fmt.n(dh, 1))", result: "pe = \(Fmt.n(pf, 2)) bar"),
            Step(label: "Coefficient d'utilisation", formula: "EU = (pe − p0) / (pe + 1)",
                 substituted: "EU = (\(Fmt.n(pf, 2)) − \(Fmt.n(p0, 2))) / (\(Fmt.n(pf, 2)) + 1)", result: "EU = \(Fmt.n(EU, 3))"),
            Step(label: "Volume nominal", formula: "Vn ≥ Ve / EU",
                 substituted: "Vn ≥ \(Fmt.n(Ve, 2)) / \(Fmt.n(EU, 3)) = \(Fmt.n(vmin, 1)) L", result: "Vn = \(Fmt.n(vn, 0)) L (taille commerciale)"),
            Step(label: "Pression de remplissage à froid", formula: "pi = (p0 + 1) × Vn / (Vn − VWR) − 1 avec VWR = Vn (1 − (p0+1)/(pe+1)) − V e",
                 substituted: "VWR = \(Fmt.n(vn, 0)) × (1 − \(Fmt.n(p0 + 1, 2))/\(Fmt.n(pf + 1, 2))) − \(Fmt.n(Vexp, 2)) = \(Fmt.n(eauFroid, 2)) L ; pi = \(Fmt.n(p0 + 1, 2)) × \(Fmt.n(vn, 0)) / \(Fmt.n(vn - eauFroid, 2)) − 1",
                 result: "pi = \(Fmt.n(pi, 2)) bar"),
        ]
        r.steps = steps
        var rows: [[String]] = []
        var hl: Int?
        for t in [50.0, 60, 70, 80, 90, 100, 110] {
            let ee = coefDilatation(i.str("fluide"), t)
            let vm = (V * ee + Vwr) / EU
            if abs(t - tmax) < 0.01 { hl = rows.count }
            rows.append([Fmt.u(t, "°C", 0), Fmt.pct(ee * 100, 2), Fmt.n(V * ee + Vwr, 2), Fmt.n(vm, 1), Fmt.n(taillesVases.first { $0 >= vm } ?? 0, 0)])
        }
        r.tables = [ResultTable(title: "Influence de la température maximale", headers: ["θmax", "e", "Ve (L)", "Vmin (L)", "Vn (L)"], rows: rows, highlightRow: hl)]
        r.notes = ["Régler la pression de gonflage du vase à \(Fmt.n(p0, 2)) bar AVANT remplissage (vase isolé et vidé côté eau).",
                   "Remplir l'installation à froid (~10 °C) jusqu'à \(Fmt.n(pi, 2)) bar lus au niveau du vase."]
        return r
    }
}

// MARK: - 11. Dilatation thermique

/// Coefficients de dilatation linéique α (mm/m·K) — valeurs usuelles fabricants / NF EN 806-4 et DTU 60.1.
private let alphas: [(id: String, nom: String, a: Double)] = [
    ("acier", "Acier", 0.012), ("cuivre", "Cuivre", 0.017), ("inox", "Inox austénitique", 0.016),
    ("per", "PER", 0.19), ("pvc", "PVC", 0.08), ("multicouche", "Multicouche", 0.026),
]
private let choixAlphas = alphas.map { Choice($0.id, "\($0.nom) (α = \(Fmt.n($0.a, 3)) mm/m·K)") }

struct ChaufDilatation: Calculator {
    let id = "chauf.dilatation"
    let title = "Dilatation thermique des tuyauteries"
    let category = Cat.chauffage
    let summary = "Allongement d'une canalisation sous l'effet de l'écart entre température de pose et température de service : ΔL = α × L × ΔT."
    let references = ["NF DTU 60.1 et NF DTU 65.10 (canalisations : dilatation et points fixes)",
                      "NF EN 806-4 (installation des canalisations d'eau)"]
    let limits = ["Coefficients α moyens indicatifs ; multicouche selon fabricant (0,023 à 0,030 mm/m·K)",
                  "Dilatation libre, sans prise en compte des contraintes en cas de blocage"]

    var fields: [Field] {[
        .choice("mat", "Matériau", choixAlphas, "cuivre", group: "Tube"),
        .number("l", "Longueur entre points fixes L", unit: "m", 20, min: 0.01, group: "Tube"),
        .number("tpose", "Température de pose", unit: "°C", 10, min: -20, max: 40, group: "Températures"),
        .number("tserv", "Température maximale de service", unit: "°C", 80, min: -20, max: 150, group: "Températures"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        guard let m = alphas.first(where: { $0.id == i.str("mat") }) else { return .failure("Matériau inconnu.") }
        let L = i.num("l"), dT = i.num("tserv") - i.num("tpose")
        guard L > 0 else { return .failure("La longueur doit être positive.") }
        let dL = m.a * L * dT
        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Variation de longueur ΔL", value: Fmt.n(dL, 1), unit: "mm", highlight: true),
            KeyResult(label: "Écart de température ΔT", value: Fmt.n(dT, 1), unit: "K"),
            KeyResult(label: "Allongement par mètre", value: Fmt.n(m.a * dT, 2), unit: "mm/m"),
        ]
        r.steps = [Step(label: "Dilatation linéique", formula: "ΔL = α × L × ΔT",
                        substituted: "ΔL = \(Fmt.n(m.a, 3)) × \(Fmt.n(L)) × \(Fmt.n(dT, 1))", result: "ΔL = \(Fmt.n(dL, 2)) mm")]
        r.tables = [ResultTable(title: "Comparaison des matériaux (L = \(Fmt.n(L)) m, ΔT = \(Fmt.n(dT, 0)) K)", headers: ["Matériau", "α (mm/m·K)", "ΔL (mm)"],
                                rows: alphas.map { [$0.nom, Fmt.n($0.a, 3), Fmt.n($0.a * L * dT, 1)] },
                                highlightRow: alphas.firstIndex { $0.id == m.id })]
        r.notes = [abs(dL) > 10 ? "Prévoir une compensation (bras de dilatation, lyre ou compensateur) : voir « Lyre de dilatation »." :
                   "Dilatation faible : la souplesse des changements de direction suffit généralement."]
        if dT < 0 { r.notes.append("ΔT négatif : la canalisation se rétracte.") }
        return r
    }
}

// MARK: - 12. Lyre / bras de dilatation

struct ChaufLyre: Calculator {
    let id = "chauf.lyre"
    let title = "Lyre et bras de dilatation"
    let category = Cat.chauffage
    let summary = "Longueur du bras de dilatation (coude en L ou Z) et dimensions d'une lyre en U pour absorber l'allongement d'une canalisation : L = C × √(D × ΔL)."
    let references = ["Formule empirique des fabricants (Geberit, Uponor, KME…) : LB = C × √(De × ΔL)",
                      "NF DTU 60.1 / NF DTU 65.10 (compensation des dilatations)"]
    let limits = ["Constantes C indicatives par matériau (prendre celle du fabricant du tube)",
                  "Lyre en U symétrique : bras total réparti en 2 jambes de hauteur H et un fond de largeur H/2",
                  "Points fixes et guidages à placer selon les prescriptions du fabricant"]

    // Constante C du matériau (LB et De en mm) — valeurs usuelles des documentations fabricants
    private static let cMat: [String: Double] = ["acier": 45, "cuivre": 61, "inox": 45, "per": 12, "pvc": 34, "multicouche": 33]

    var fields: [Field] {[
        .choice("mat", "Matériau", choixAlphas, "cuivre", group: "Tube"),
        .number("de", "Diamètre extérieur De", unit: "mm", 28, min: 6, max: 600, group: "Tube"),
        .choice("modeDL", "Allongement", [Choice("saisi", "Saisi"), Choice("calcule", "Calculé (α L ΔT)")], "calcule", group: "Dilatation"),
        .number("dl", "Allongement ΔL", unit: "mm", 24, min: 0.1, group: "Dilatation"),
        .number("l", "Longueur entre points fixes", unit: "m", 20, min: 0.1, group: "Dilatation"),
        .number("dt", "Écart de température ΔT", unit: "K", 70, min: 1, max: 200, group: "Dilatation"),
        .number("c", "Constante C (0 = valeur du matériau)", unit: "", 0, min: 0, max: 200, group: "Dilatation"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        guard let m = alphas.first(where: { $0.id == i.str("mat") }) else { return .failure("Matériau inconnu.") }
        let de = i.num("de")
        let dL = i.str("modeDL") == "calcule" ? m.a * i.num("l") * i.num("dt") : i.num("dl")
        let C = i.num("c") > 0 ? i.num("c") : (Self.cMat[m.id] ?? 45)
        guard de > 0, dL > 0 else { return .failure("Diamètre et allongement doivent être positifs.") }
        let lb = C * (de * dL).squareRoot()        // mm
        // Lyre en U placée au milieu : chaque moitié n'absorbe que ΔL/2 → bras équivalent C √(De ΔL/2), réparti sur les 2 jambes
        let lbU = C * (de * dL / 2).squareRoot()
        let H = lbU / 2   // hauteur d'une jambe
        let largeur = max(H / 2, 6 * de)
        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Longueur du bras de dilatation LB", value: Fmt.n(lb / 1000, 2), unit: "m", highlight: true),
            KeyResult(label: "Allongement à absorber ΔL", value: Fmt.n(dL, 1), unit: "mm"),
            KeyResult(label: "Lyre en U : hauteur des jambes H", value: Fmt.n(H / 1000, 2), unit: "m"),
            KeyResult(label: "Lyre en U : largeur du fond", value: Fmt.n(largeur / 1000, 2), unit: "m"),
        ]
        var st: [Step] = []
        if i.str("modeDL") == "calcule" {
            st.append(Step(label: "Allongement", formula: "ΔL = α × L × ΔT", substituted: "ΔL = \(Fmt.n(m.a, 3)) × \(Fmt.n(i.num("l"))) × \(Fmt.n(i.num("dt")))", result: "ΔL = \(Fmt.n(dL, 1)) mm"))
        }
        st += [
            Step(label: "Bras de dilatation (coude en L / Z)", formula: "LB = C × √(De × ΔL)",
                 substituted: "LB = \(Fmt.n(C, 0)) × √(\(Fmt.n(de)) × \(Fmt.n(dL, 1)))", result: "LB = \(Fmt.n(lb, 0)) mm"),
            Step(label: "Lyre en U au milieu de la longueur", formula: "LU = C × √(De × ΔL/2) ; H = LU / 2 ; fond ≈ max(H/2 ; 6 De)",
                 substituted: "LU = \(Fmt.n(C, 0)) × √(\(Fmt.n(de)) × \(Fmt.n(dL / 2, 1)))",
                 result: "LU = \(Fmt.n(lbU, 0)) mm ; H = \(Fmt.n(H, 0)) mm ; fond = \(Fmt.n(largeur, 0)) mm"),
        ]
        r.steps = st
        var rows: [[String]] = []
        for k in [0.5, 1, 1.5, 2, 3] {
            let d = dL * k
            rows.append([Fmt.n(d, 1), Fmt.n(C * (de * d).squareRoot() / 1000, 2), Fmt.n(C * (de * d / 2).squareRoot() / 2000, 2)])
        }
        r.tables = [ResultTable(title: "Sensibilité à l'allongement (De = \(Fmt.n(de)) mm, C = \(Fmt.n(C, 0)))", headers: ["ΔL (mm)", "LB (m)", "H lyre (m)"], rows: rows, highlightRow: 1)]
        r.notes = ["La lyre peut être précontrainte de ΔL/2 au montage (pose à froid tirée), ce qui réduit encore ses dimensions."]
        return r
    }
}

// MARK: - 13. Pompe à chaleur air/eau

struct ChaufPAC: Calculator {
    let id = "chauf.pac"
    let title = "Dimensionnement d'une PAC air/eau"
    let category = Cat.chauffage
    let summary = "Besoin à la température de base, puissance de la PAC en fonction de la température extérieure, point de bivalence et taux de couverture annuel."
    let references = ["NF EN 12831-1 (charge thermique de conception)",
                      "NF EN 14825 (performances saisonnières, point de bivalence, courbe de charge linéaire)",
                      "NF EN 14511 (puissances calorifiques des PAC, points A7/W35 et A−7/W35)",
                      "NF P 52-612/CN (températures de base)"]
    let limits = ["Besoin supposé linéaire entre θbase et la température de non-chauffage",
                  "Puissance PAC linéaire entre deux points catalogue (A7 et A−7 au régime d'eau choisi)",
                  "Couverture estimée en énergie avec une distribution des températures extérieures simplifiée (triangulaire entre θbase et θnc)"]

    var fields: [Field] {[
        .number("besoin", "Déperditions à la température de base", unit: "kW", 8, min: 0.1, group: "Bâtiment"),
        .choice("dept", "Département", choixDepartements, "75", group: "Bâtiment"),
        .number("tb", "Température de base (0 = celle du département)", unit: "°C", 0, min: -30, max: 10, group: "Bâtiment"),
        .number("ti", "Température intérieure", unit: "°C", 20, min: 15, max: 25, group: "Bâtiment"),
        .number("tnc", "Température de non-chauffage", unit: "°C", 16, min: 10, max: 20, group: "Bâtiment"),
        .number("p7", "Puissance PAC à +7 °C extérieur", unit: "kW", 8, min: 0.1, group: "PAC (catalogue, régime d'eau retenu)"),
        .number("pm7", "Puissance PAC à −7 °C extérieur", unit: "kW", 5.8, min: 0, group: "PAC (catalogue, régime d'eau retenu)"),
        .number("tmin", "Température extérieure minimale de fonctionnement", unit: "°C", -20, min: -35, max: 0, group: "PAC (catalogue, régime d'eau retenu)"),
        .number("taux", "Taux de couverture de puissance visé à θbase", unit: "%", 70, min: 30, max: 120, group: "Objectif",
                help: "Usuel 60–80 % en relève (appoint), 100 % en monovalent"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        guard let d = departements.first(where: { $0.code == i.str("dept") }) else { return .failure("Département inconnu.") }
        let tb = i.num("tb") != 0 ? i.num("tb") : d.tb
        let ti = i.num("ti"), tnc = i.num("tnc"), B = i.num("besoin")
        let p7 = i.num("p7"), pm7 = i.num("pm7"), tmin = i.num("tmin")
        guard B > 0, p7 > 0, pm7 >= 0 else { return .failure("Besoin et puissances PAC doivent être positifs.") }
        guard tnc > tb, ti > tb, tnc <= ti else { return .failure("Il faut θbase < θnon-chauffage ≤ θintérieure.") }
        // Besoin : linéaire, B à tb, 0 à tnc (EN 14825 : courbe de charge partielle)
        func besoin(_ t: Double) -> Double { max(0, B * (tnc - t) / (tnc - tb)) }
        // PAC : droite passant par (−7 ; pm7) et (7 ; p7), nulle sous tmin
        let pente = (p7 - pm7) / 14
        func pac(_ t: Double) -> Double { t < tmin ? 0 : max(0, pm7 + pente * (t + 7)) }
        // Bivalence : besoin(t) = pac(t)
        let denom = pente + B / (tnc - tb)
        var tbiv = denom != 0 ? (B * tnc / (tnc - tb) - pm7 - 7 * pente) / denom : tb
        if pac(tb) >= besoin(tb) { tbiv = tb }
        tbiv = min(max(tbiv, tb), tnc)
        let tbivEff = max(tbiv, tmin)
        let pBase = pac(tb)
        let couvP = pBase / B
        let appoint = max(0, B - pBase)
        // Couverture énergétique : distribution des heures triangulaire (densité croissante de tb à tnc, max en tnc)
        var eTot = 0.0, ePac = 0.0
        let n = 400
        for k in 0..<n {
            let t = tb + (Double(k) + 0.5) / Double(n) * (tnc - tb)
            let w = (t - tb) / (tnc - tb)      // poids des heures (froid extrême rare)
            let b = besoin(t)
            eTot += w * b
            ePac += w * min(b, pac(t))
        }
        let couvE = eTot > 0 ? ePac / eTot : 0
        let pReco = B * i.num("taux") / 100
        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Taux de couverture énergétique estimé", value: Fmt.n(couvE * 100, 0), unit: "%", highlight: true),
            KeyResult(label: "Température de bivalence", value: Fmt.n(tbivEff, 1), unit: "°C"),
            KeyResult(label: "Puissance PAC à θbase (\(Fmt.n(tb, 0)) °C)", value: Fmt.n(pBase, 2), unit: "kW"),
            KeyResult(label: "Taux de couverture de puissance à θbase", value: Fmt.n(couvP * 100, 0), unit: "%"),
            KeyResult(label: "Appoint nécessaire à θbase", value: Fmt.n(appoint, 2), unit: "kW"),
            KeyResult(label: "Puissance PAC visée à θbase", value: Fmt.n(pReco, 2), unit: "kW"),
        ]
        r.checks = [
            checkGE("Couverture de puissance à θbase", couvP * 100, i.num("taux"), unit: "%", decimals: 0),
            Check(label: "Surdimensionnement à +7 °C (cycles courts)", computed: Fmt.u(p7 / max(besoin(7), 0.01), "", 2) + " × besoin",
                  limit: "≤ 3 (repère PAC inverter)", status: p7 / max(besoin(7), 0.01) > 3 ? .warning : .ok),
        ]
        if tmin > tb {
            r.checks.append(Check(label: "Fonctionnement PAC à θbase", computed: "arrêt sous \(Fmt.n(tmin, 0)) °C", limit: "θmin ≤ \(Fmt.n(tb, 0)) °C", status: .warning))
        }
        r.steps = [
            Step(label: "Température de base", formula: i.num("tb") != 0 ? "θbase saisie" : "θbase du département \(d.code)", substituted: "", result: "θbase = \(Fmt.n(tb, 1)) °C"),
            Step(label: "Courbe de besoin (EN 14825)", formula: "Φ(θ) = Φbase × (θnc − θ) / (θnc − θbase)",
                 substituted: "Φ(θ) = \(Fmt.n(B, 2)) × (\(Fmt.n(tnc)) − θ) / \(Fmt.n(tnc - tb, 1))", result: "Φ(7 °C) = \(Fmt.n(besoin(7), 2)) kW"),
            Step(label: "Courbe de puissance PAC", formula: "P(θ) = P−7 + (P7 − P−7) × (θ + 7) / 14",
                 substituted: "P(θ) = \(Fmt.n(pm7, 2)) + \(Fmt.n(pente, 4)) × (θ + 7)", result: "P(θbase) = \(Fmt.n(pBase, 2)) kW"),
            Step(label: "Point de bivalence", formula: "Φ(θbiv) = P(θbiv)",
                 substituted: "θbiv = (Φbase θnc/(θnc − θbase) − P−7 − 7 pente) / (pente + Φbase/(θnc − θbase))", result: "θbiv = \(Fmt.n(tbivEff, 1)) °C"),
            Step(label: "Couverture de puissance", formula: "τP = P(θbase) / Φbase", substituted: "τP = \(Fmt.n(pBase, 2)) / \(Fmt.n(B, 2))", result: "τP = \(Fmt.pct(couvP * 100, 0))"),
            Step(label: "Couverture énergétique", formula: "τE = ∫ min(Φ ; P) h(θ) dθ / ∫ Φ h(θ) dθ", substituted: "h(θ) triangulaire entre θbase et θnc", result: "τE = \(Fmt.pct(couvE * 100, 0))"),
        ]
        var rows: [[String]] = []
        var t = (tb / 2).rounded(.down) * 2
        while t <= 16 {
            let b = besoin(t), p = pac(t)
            rows.append([Fmt.u(t, "°C", 0), Fmt.n(b, 2), Fmt.n(p, 2), Fmt.n(max(0, b - p), 2)])
            t += 2
        }
        r.tables = [ResultTable(title: "Besoin et puissance PAC selon la température extérieure", headers: ["θext", "Besoin (kW)", "PAC (kW)", "Appoint (kW)"], rows: rows)]
        r.notes = ["Saisir les puissances catalogue au régime d'eau réel (ex. W35 plancher, W45–W55 radiateurs) ; elles chutent fortement avec la température d'eau.",
                   "Repère : bivalence vers −2 à −5 °C et couverture énergétique ≥ 90–95 % pour une PAC en relève bien dimensionnée."]
        return r
    }
}
