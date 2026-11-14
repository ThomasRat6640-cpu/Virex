import Foundation

enum AcierBoisModules {
    static let all: [any Calculator] = [PoutreAcier(), OmbrierePV(), GardeCorps(), PanneBois(), SolivageBois(),
                                        TerrasseBois(), FlexionBois()]
}

// MARK: - Données communes

private let abE = 210_000.0          // MPa, module d'Young de l'acier
private let abG = 81_000.0           // MPa, module de cisaillement de l'acier
private let abGammaM0 = 1.0, abGammaM1 = 1.0   // NF EN 1993-1-1 AN France

private func abInterp(_ x: Double, _ xs: [Double], _ ys: [Double]) -> Double {
    guard !xs.isEmpty, xs.count == ys.count else { return 0 }
    if x <= xs[0] { return ys[0] }
    for k in 1..<xs.count where x <= xs[k] {
        let t = (x - xs[k - 1]) / (xs[k] - xs[k - 1])
        return ys[k - 1] + t * (ys[k] - ys[k - 1])
    }
    return ys[ys.count - 1]
}

/// Profilé laminé en I. Unités : mm, cm², kg/m, cm⁴, cm³, cm⁶.
private struct Profil {
    let nom: String
    let h, b, tw, tf, r: Double
    let A, G, Iy, Wel, Wpl, Iz, It, Iw: Double
}

// Valeurs catalogue (dimensions EN 10365 / EN 19-57 pour IPE, EN 53-62 pour HEA ; caractéristiques des tables ArcelorMittal).
private let profilsIPE: [Profil] = [
    Profil(nom: "IPE 80", h: 80, b: 46, tw: 3.8, tf: 5.2, r: 5, A: 7.64, G: 6.0, Iy: 80.1, Wel: 20.0, Wpl: 23.2, Iz: 8.49, It: 0.70, Iw: 118),
    Profil(nom: "IPE 100", h: 100, b: 55, tw: 4.1, tf: 5.7, r: 7, A: 10.3, G: 8.1, Iy: 171, Wel: 34.2, Wpl: 39.4, Iz: 15.9, It: 1.20, Iw: 351),
    Profil(nom: "IPE 120", h: 120, b: 64, tw: 4.4, tf: 6.3, r: 7, A: 13.2, G: 10.4, Iy: 318, Wel: 53.0, Wpl: 60.7, Iz: 27.7, It: 1.74, Iw: 890),
    Profil(nom: "IPE 140", h: 140, b: 73, tw: 4.7, tf: 6.9, r: 7, A: 16.4, G: 12.9, Iy: 541, Wel: 77.3, Wpl: 88.3, Iz: 44.9, It: 2.45, Iw: 1980),
    Profil(nom: "IPE 160", h: 160, b: 82, tw: 5.0, tf: 7.4, r: 9, A: 20.1, G: 15.8, Iy: 869, Wel: 109, Wpl: 124, Iz: 68.3, It: 3.60, Iw: 3960),
    Profil(nom: "IPE 180", h: 180, b: 91, tw: 5.3, tf: 8.0, r: 9, A: 23.9, G: 18.8, Iy: 1317, Wel: 146, Wpl: 166, Iz: 101, It: 4.79, Iw: 7430),
    Profil(nom: "IPE 200", h: 200, b: 100, tw: 5.6, tf: 8.5, r: 12, A: 28.5, G: 22.4, Iy: 1943, Wel: 194, Wpl: 221, Iz: 142, It: 6.98, Iw: 12990),
    Profil(nom: "IPE 220", h: 220, b: 110, tw: 5.9, tf: 9.2, r: 12, A: 33.4, G: 26.2, Iy: 2772, Wel: 252, Wpl: 285, Iz: 205, It: 9.07, Iw: 22670),
    Profil(nom: "IPE 240", h: 240, b: 120, tw: 6.2, tf: 9.8, r: 15, A: 39.1, G: 30.7, Iy: 3892, Wel: 324, Wpl: 367, Iz: 284, It: 12.9, Iw: 37390),
    Profil(nom: "IPE 270", h: 270, b: 135, tw: 6.6, tf: 10.2, r: 15, A: 45.9, G: 36.1, Iy: 5790, Wel: 429, Wpl: 484, Iz: 420, It: 15.9, Iw: 70580),
    Profil(nom: "IPE 300", h: 300, b: 150, tw: 7.1, tf: 10.7, r: 15, A: 53.8, G: 42.2, Iy: 8356, Wel: 557, Wpl: 628, Iz: 604, It: 20.1, Iw: 125900),
    Profil(nom: "IPE 330", h: 330, b: 160, tw: 7.5, tf: 11.5, r: 18, A: 62.6, G: 49.1, Iy: 11770, Wel: 713, Wpl: 804, Iz: 788, It: 28.2, Iw: 199100),
    Profil(nom: "IPE 360", h: 360, b: 170, tw: 8.0, tf: 12.7, r: 18, A: 72.7, G: 57.1, Iy: 16270, Wel: 904, Wpl: 1019, Iz: 1043, It: 37.3, Iw: 313600),
    Profil(nom: "IPE 400", h: 400, b: 180, tw: 8.6, tf: 13.5, r: 21, A: 84.5, G: 66.3, Iy: 23130, Wel: 1156, Wpl: 1307, Iz: 1318, It: 51.1, Iw: 490000),
    Profil(nom: "IPE 450", h: 450, b: 190, tw: 9.4, tf: 14.6, r: 21, A: 98.8, G: 77.6, Iy: 33740, Wel: 1500, Wpl: 1702, Iz: 1676, It: 66.9, Iw: 791000),
    Profil(nom: "IPE 500", h: 500, b: 200, tw: 10.2, tf: 16.0, r: 21, A: 116, G: 90.7, Iy: 48200, Wel: 1928, Wpl: 2194, Iz: 2142, It: 89.3, Iw: 1249000),
    Profil(nom: "IPE 550", h: 550, b: 210, tw: 11.1, tf: 17.2, r: 24, A: 134, G: 106, Iy: 67120, Wel: 2441, Wpl: 2787, Iz: 2668, It: 123, Iw: 1884000),
    Profil(nom: "IPE 600", h: 600, b: 220, tw: 12.0, tf: 19.0, r: 24, A: 156, G: 122, Iy: 92080, Wel: 3069, Wpl: 3512, Iz: 3387, It: 165, Iw: 2846000),
]
private let profilsHEA: [Profil] = [
    Profil(nom: "HEA 100", h: 96, b: 100, tw: 5, tf: 8, r: 12, A: 21.2, G: 16.7, Iy: 349, Wel: 72.8, Wpl: 83.0, Iz: 134, It: 5.24, Iw: 2580),
    Profil(nom: "HEA 120", h: 114, b: 120, tw: 5, tf: 8, r: 12, A: 25.3, G: 19.9, Iy: 606, Wel: 106, Wpl: 119, Iz: 231, It: 5.99, Iw: 6470),
    Profil(nom: "HEA 140", h: 133, b: 140, tw: 5.5, tf: 8.5, r: 12, A: 31.4, G: 24.7, Iy: 1033, Wel: 155, Wpl: 173, Iz: 389, It: 8.13, Iw: 15060),
    Profil(nom: "HEA 160", h: 152, b: 160, tw: 6, tf: 9, r: 15, A: 38.8, G: 30.4, Iy: 1673, Wel: 220, Wpl: 245, Iz: 616, It: 12.2, Iw: 31410),
    Profil(nom: "HEA 180", h: 171, b: 180, tw: 6, tf: 9.5, r: 15, A: 45.3, G: 35.5, Iy: 2510, Wel: 294, Wpl: 325, Iz: 925, It: 14.8, Iw: 60210),
    Profil(nom: "HEA 200", h: 190, b: 200, tw: 6.5, tf: 10, r: 18, A: 53.8, G: 42.3, Iy: 3692, Wel: 389, Wpl: 430, Iz: 1336, It: 21.0, Iw: 108000),
    Profil(nom: "HEA 220", h: 210, b: 220, tw: 7, tf: 11, r: 18, A: 64.3, G: 50.5, Iy: 5410, Wel: 515, Wpl: 568, Iz: 1955, It: 28.5, Iw: 193300),
    Profil(nom: "HEA 240", h: 230, b: 240, tw: 7.5, tf: 12, r: 21, A: 76.8, G: 60.3, Iy: 7763, Wel: 675, Wpl: 745, Iz: 2769, It: 41.6, Iw: 328500),
    Profil(nom: "HEA 260", h: 250, b: 260, tw: 7.5, tf: 12.5, r: 24, A: 86.8, G: 68.2, Iy: 10450, Wel: 836, Wpl: 920, Iz: 3668, It: 52.4, Iw: 516400),
    Profil(nom: "HEA 280", h: 270, b: 280, tw: 8, tf: 13, r: 24, A: 97.3, G: 76.4, Iy: 13670, Wel: 1013, Wpl: 1112, Iz: 4763, It: 62.1, Iw: 785400),
    Profil(nom: "HEA 300", h: 290, b: 300, tw: 8.5, tf: 14, r: 27, A: 112.5, G: 88.3, Iy: 18260, Wel: 1260, Wpl: 1383, Iz: 6310, It: 85.2, Iw: 1200000),
    Profil(nom: "HEA 320", h: 310, b: 300, tw: 9, tf: 15.5, r: 27, A: 124.4, G: 97.6, Iy: 22930, Wel: 1479, Wpl: 1628, Iz: 6985, It: 108, Iw: 1512000),
    Profil(nom: "HEA 340", h: 330, b: 300, tw: 9.5, tf: 16.5, r: 27, A: 133.5, G: 105, Iy: 27690, Wel: 1678, Wpl: 1850, Iz: 7436, It: 127, Iw: 1824000),
    Profil(nom: "HEA 360", h: 350, b: 300, tw: 10, tf: 17.5, r: 27, A: 142.8, G: 112, Iy: 33090, Wel: 1891, Wpl: 2088, Iz: 7887, It: 149, Iw: 2177000),
    Profil(nom: "HEA 400", h: 390, b: 300, tw: 11, tf: 19, r: 27, A: 159.0, G: 125, Iy: 45070, Wel: 2311, Wpl: 2562, Iz: 8564, It: 189, Iw: 2942000),
    Profil(nom: "HEA 450", h: 440, b: 300, tw: 11.5, tf: 21, r: 27, A: 178.0, G: 140, Iy: 63720, Wel: 2896, Wpl: 3216, Iz: 9465, It: 244, Iw: 4148000),
    Profil(nom: "HEA 500", h: 490, b: 300, tw: 12, tf: 23, r: 27, A: 197.5, G: 155, Iy: 86970, Wel: 3550, Wpl: 3949, Iz: 10370, It: 309, Iw: 5643000),
]
private let tousProfils = profilsIPE + profilsHEA
private let choixNuances = [Choice("235", "S235"), Choice("275", "S275"), Choice("355", "S355")]

private extension Profil {
    /// Classe de section en flexion simple (semelle comprimée en console, âme fléchie), NF EN 1993-1-1 tableau 5.2.
    func classe(fy: Double) -> Int {
        let eps = (235 / fy).squareRoot()
        let cf = (b - tw - 2 * r) / 2 / tf
        let cw = (h - 2 * tf - 2 * r) / tw
        let clF = cf <= 9 * eps ? 1 : (cf <= 10 * eps ? 2 : (cf <= 14 * eps ? 3 : 4))
        let clW = cw <= 72 * eps ? 1 : (cw <= 83 * eps ? 2 : (cw <= 124 * eps ? 3 : 4))
        return max(clF, clW)
    }
    /// Module de flexion utilisable (cm³) : plastique en classe 1-2, élastique en classe 3.
    func w(fy: Double) -> Double { classe(fy: fy) <= 2 ? Wpl : Wel }
    /// Aire de cisaillement Av (cm²), § 6.2.6 (3) a), η = 1.
    var av: Double { max(A * 100 - 2 * b * tf + (tw + 2 * r) * tf, (h - 2 * tf) * tw) / 100 }
    /// Moment critique de déversement (kN·m), poutre bi-appuyée, charge répartie (C1 = 1,13 ; C2 = 0,45),
    /// charge appliquée sur la semelle supérieure (zg = h/2), k = kw = 1.
    func mcr(L: Double) -> Double {   // L en m
        let Lm = L * 1000
        let EIz = abE * Iz * 1e4, GIt = abG * It * 1e4
        let zg = h / 2, c1 = 1.13, c2 = 0.45
        let p = Double.pi * Double.pi * EIz / (Lm * Lm)
        let racine = (Iw * 1e6 / (Iz * 1e4) + GIt / p + pow(c2 * zg, 2)).squareRoot()
        return c1 * p * (racine - c2 * zg) / 1e6
    }
    /// Coefficient de réduction χLT, méthode générale § 6.3.2.2 (courbe a si h/b ≤ 2, b sinon).
    func chiLT(L: Double, fy: Double) -> (chi: Double, lambda: Double, mcr: Double, courbe: String) {
        let m = mcr(L: L)
        let lam = (w(fy: fy) * fy / 1000 / max(m, 1e-9)).squareRoot()
        let (alpha, courbe) = h / b <= 2 ? (0.21, "a") : (0.34, "b")
        let phi = 0.5 * (1 + alpha * (lam - 0.2) + lam * lam)
        let chi = min(1, 1 / (phi + (max(phi * phi - lam * lam, 0)).squareRoot()))
        return (lam <= 0.2 ? 1 : chi, lam, m, courbe)
    }
}

// MARK: - Poutre acier EC3

struct PoutreAcier: Calculator {
    let id = "ab.poutre-acier"
    let title = "Poutre acier IPE / HEA"
    let category = Cat.acierBois
    let summary = "Poutre acier isostatique sous charge répartie : flexion, cisaillement, déversement et flèches, avec choix automatique du profil."
    let references = ["NF EN 1993-1-1 et AN France : § 6.2.5 (flexion), § 6.2.6 (cisaillement), § 6.3.2 (déversement), § 7.2 (flèches)",
                      "NF EN 1990 : combinaisons ELU 1,35 G + 1,5 Q et ELS caractéristiques",
                      "Profilés : EN 10365, caractéristiques des catalogues de producteurs"]
    let limits = ["Poutre bi-appuyée de section constante, charge uniformément répartie",
                  "Déversement : moment critique avec C1 = 1,13 et charge sur la semelle supérieure (méthode générale, courbe a ou b)",
                  "Flèches limitées à L/250 (totale) et L/300 (variable), planchers courants — à adapter (toitures L/200)",
                  "Interaction flexion-cisaillement non prise en compte (valable si VEd ≤ 0,5 Vpl,Rd, vérifié)"]

    var fields: [Field] {[
        .number("L", "Portée L", unit: "m", 6, min: 0.5, step: 0.25, group: "Poutre"),
        .choice("nuance", "Nuance d'acier", choixNuances, "275", group: "Poutre"),
        .choice("famille", "Famille (choix automatique)", [Choice("IPE", "IPE"), Choice("HEA", "HEA")], "IPE", group: "Poutre"),
        .choice("profil", "Profil", [Choice("auto", "Automatique : le plus léger conforme")] + tousProfils.map { Choice($0.nom, $0.nom) }, "auto", group: "Poutre"),
        .number("g", "Charge permanente G (hors poids propre)", unit: "kN/m", 3, min: 0, step: 0.5, group: "Charges"),
        .number("q", "Charge d'exploitation Q", unit: "kN/m", 5, min: 0, step: 0.5, group: "Charges"),
        .toggle("maintenue", "Semelle comprimée maintenue (pas de déversement)", true, group: "Stabilité"),
        .number("lLT", "Longueur entre maintiens latéraux", unit: "m", 6, min: 0.1, step: 0.25, group: "Stabilité"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let L = i.num("L"), G = i.num("g"), Q = i.num("q"), fy = Double(i.str("nuance")) ?? 275
        let maint = i.bool("maintenue"), lLT = min(i.num("lLT"), L)
        guard L > 0, G >= 0, Q >= 0, G + Q > 0, lLT > 0 else { return .failure("Portée et charges doivent être positives.") }
        let limTot = L * 1000 / 250, limQ = L * 1000 / 300

        func verifier(_ p: Profil) -> (med: Double, ved: Double, mrd: Double, vrd: Double, chi: Double, lam: Double, mcr: Double,
                                        wTot: Double, wQ: Double, cl: Int, courbe: String, gTot: Double) {
            let gTot = G + p.G * 9.81 / 1000
            let qu = 1.35 * gTot + 1.5 * Q
            let med = qu * L * L / 8, ved = qu * L / 2
            let cl = p.classe(fy: fy)
            var mrd = p.w(fy: fy) * fy / abGammaM0 / 1000
            var chi = 1.0, lam = 0.0, mcr = 0.0, courbe = "-"
            if !maint { (chi, lam, mcr, courbe) = p.chiLT(L: lLT, fy: fy); mrd = chi * p.w(fy: fy) * fy / abGammaM1 / 1000 }
            let vrd = p.av * 100 * fy / 3.0.squareRoot() / abGammaM0 / 1000
            let EI = abE * p.Iy * 1e4  // N·mm²
            let Lmm = L * 1000
            let wTot = 5 * (gTot + Q) * pow(Lmm, 4) / (384 * EI)
            let wQ = 5 * Q * pow(Lmm, 4) / (384 * EI)
            return (med, ved, mrd, vrd, chi, lam, mcr, wTot, wQ, cl, courbe, gTot)
        }
        func conforme(_ p: Profil) -> Bool {
            let v = verifier(p)
            return v.cl <= 3 && v.med <= v.mrd && v.ved <= 0.5 * v.vrd && v.wTot <= limTot && v.wQ <= limQ
        }

        let famille = i.str("famille") == "HEA" ? profilsHEA : profilsIPE
        let auto = i.str("profil") == "auto"
        guard let p = auto ? famille.first(where: conforme) : tousProfils.first(where: { $0.nom == i.str("profil") }) else {
            return .failure("Aucun profil \(i.str("famille")) du catalogue ne convient : changer de famille, de nuance ou ajouter des appuis.")
        }
        let v = verifier(p)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Profil", value: p.nom, unit: "\(i.choiceLabel("nuance")) — \(Fmt.n(p.G, 1)) kg/m", highlight: true),
            KeyResult(label: "Taux de travail en flexion", value: Fmt.n(v.med / v.mrd * 100, 0), unit: "%"),
            KeyResult(label: "Moment ELU MEd", value: Fmt.n(v.med, 1), unit: "kN·m"),
            KeyResult(label: "Effort tranchant ELU VEd", value: Fmt.n(v.ved, 1), unit: "kN"),
            KeyResult(label: "Flèche totale", value: Fmt.n(v.wTot, 1), unit: "mm"),
            KeyResult(label: "Réaction d'appui ELS / ELU", value: "\(Fmt.n((v.gTot + Q) * L / 2, 1)) / \(Fmt.n(v.ved, 1))", unit: "kN"),
        ]
        r.checks = [
            checkLE(maint ? "Flexion MEd ≤ Mc,Rd" : "Flexion avec déversement MEd ≤ Mb,Rd", v.med, v.mrd, unit: "kN·m", decimals: 1),
            checkLE("Cisaillement VEd ≤ Vpl,Rd", v.ved, v.vrd, unit: "kN", decimals: 1),
            checkLE("Interaction M-V négligeable : VEd ≤ 0,5 Vpl,Rd", v.ved, 0.5 * v.vrd, unit: "kN", decimals: 1),
            checkLE("Flèche totale ≤ L/250", v.wTot, limTot, unit: "mm", decimals: 1),
            checkLE("Flèche sous Q ≤ L/300", v.wQ, limQ, unit: "mm", decimals: 1),
            Check(label: "Classe de section", computed: "Classe \(v.cl)", limit: "≤ 3", status: v.cl <= 3 ? .ok : .fail),
        ]
        r.steps = [
            Step(label: "Charge ELU", formula: "qu = 1,35 (G + pp) + 1,5 Q",
                 substituted: "qu = 1,35 × (\(Fmt.n(G)) + \(Fmt.n(p.G * 9.81 / 1000, 2))) + 1,5 × \(Fmt.n(Q))", result: "qu = \(Fmt.n(1.35 * v.gTot + 1.5 * Q, 2)) kN/m"),
            Step(label: "Sollicitations", formula: "MEd = qu L² / 8 ; VEd = qu L / 2",
                 substituted: "L = \(Fmt.n(L)) m", result: "MEd = \(Fmt.n(v.med, 1)) kN·m ; VEd = \(Fmt.n(v.ved, 1)) kN"),
            Step(label: "Résistance en flexion (classe \(v.cl))", formula: maint ? "Mc,Rd = W × fy / γM0" : "Mb,Rd = χLT × W × fy / γM1",
                 substituted: "W = \(Fmt.n(p.w(fy: fy), 0)) cm³ ; fy = \(Fmt.n(fy, 0)) MPa" + (maint ? "" : " ; χLT = \(Fmt.n(v.chi, 3))"),
                 result: "\(Fmt.n(v.mrd, 1)) kN·m"),
            Step(label: "Résistance au cisaillement", formula: "Vpl,Rd = Av × fy / (√3 × γM0)",
                 substituted: "Av = \(Fmt.n(p.av, 2)) cm²", result: "Vpl,Rd = \(Fmt.n(v.vrd, 1)) kN"),
            Step(label: "Flèche", formula: "w = 5 q L⁴ / (384 E Iy)",
                 substituted: "q = \(Fmt.n(v.gTot + Q, 2)) kN/m ; Iy = \(Fmt.n(p.Iy, 0)) cm⁴", result: "w = \(Fmt.n(v.wTot, 1)) mm (sous Q : \(Fmt.n(v.wQ, 1)) mm)"),
        ]
        if !maint {
            r.steps.insert(Step(label: "Déversement (courbe \(v.courbe))", formula: "Mcr = C1 π²EIz/L² [√(Iw/Iz + L²GIt/(π²EIz) + (C2 zg)²) − C2 zg] ; λLT = √(W fy / Mcr)",
                                substituted: "L = \(Fmt.n(lLT)) m ; Mcr = \(Fmt.n(v.mcr, 1)) kN·m", result: "λLT = \(Fmt.n(v.lam, 3)) → χLT = \(Fmt.n(v.chi, 3))"), at: 2)
        }
        let tableProfils = famille
        var hl: Int?
        r.tables = [ResultTable(title: "Profils \(i.str("famille")) — taux de travail", headers: ["Profil", "kg/m", "Flexion", "Flèche / limite", "Statut"],
                                rows: tableProfils.enumerated().compactMap { k, q in
                                    let w = verifier(q)
                                    if q.nom == p.nom { hl = k }
                                    return [q.nom, Fmt.n(q.G, 1), Fmt.pct(w.med / w.mrd * 100, 0), Fmt.pct(w.wTot / limTot * 100, 0), conforme(q) ? "Conforme" : "Non conforme"]
                                }, highlightRow: nil)]
        r.tables[0].highlightRow = hl
        r.figures = [Fig.beam(span: "L = \(Fmt.n(L)) m", load: "qu = \(Fmt.n(1.35 * v.gTot + 1.5 * Q, 2)) kN/m (ELU)", moment: "MEd = \(Fmt.n(v.med, 1)) kN·m", shear: "VEd = \(Fmt.n(v.ved, 1)) kN", deflection: "flèche \(Fmt.n(v.wTot, 1)) mm", section: .i(name: p.nom, h: p.h, b: p.b, tw: p.tw, tf: p.tf))]
        r.notes = ["Poids propre du profil inclus dans G.", "Vérifier aussi les appuis (écrasement de l'âme) et les assemblages."]
        return r
    }
}

// MARK: - Neige et vent (communs ombrière)

/// Charge de neige caractéristique au sol sk (kN/m²) à 200 m, NF EN 1991-1-3 AN France.
private let neigeRegions: [(id: String, sk: Double, lettre: String)] = [
    ("A1", 0.45, "A"), ("A2", 0.45, "A"), ("B1", 0.55, "B"), ("B2", 0.55, "B"),
    ("C1", 0.65, "C"), ("C2", 0.65, "C"), ("D", 0.90, "D"), ("E", 1.40, "E"),
]
/// Majoration d'altitude Δs (kN/m²), AN France § 5.2 (régions A à D, et E).
private func deltaNeige(_ alt: Double, regionE: Bool) -> Double {
    if alt <= 200 { return 0 }
    if regionE {
        if alt <= 500 { return 0.15 * alt / 100 - 0.30 }
        if alt <= 1000 { return 0.35 * alt / 100 - 1.30 }
        return 0.70 * min(alt, 2000) / 100 - 4.80
    }
    if alt <= 500 { return alt / 1000 - 0.20 }
    if alt <= 1000 { return 1.5 * alt / 1000 - 0.45 }
    return 3.5 * min(alt, 2000) / 1000 - 2.45
}
private func sk(_ region: String, alt: Double) -> Double {
    let r = neigeRegions.first { $0.id == region } ?? neigeRegions[1]
    return r.sk + deltaNeige(alt, regionE: r.lettre == "E")
}
/// Coefficient de forme μ1 (toiture à un versant), NF EN 1991-1-3 tableau 5.2.
private func mu1(_ pente: Double) -> Double {
    if pente <= 30 { return 0.8 }
    if pente < 60 { return 0.8 * (60 - pente) / 30 }
    return 0
}
private let choixNeige = neigeRegions.map { Choice($0.id, "Région \($0.id) — sk = \(Fmt.n($0.sk, 2)) kN/m²") }

private let abTerrains: [(id: String, label: String, z0: Double, zmin: Double)] = [
    ("0", "0 — mer, lac", 0.005, 1), ("II", "II — rase campagne", 0.05, 2),
    ("IIIa", "IIIa — bocage, campagne avec haies", 0.2, 5), ("IIIb", "IIIb — zone industrielle, urbaine dispersée", 0.5, 9),
    ("IV", "IV — zone urbaine dense", 1.0, 15),
]
private func abQp(z: Double, vb: Double, terrain: String) -> Double {
    let t = abTerrains.first { $0.id == terrain } ?? abTerrains[2]
    let ze = max(z, t.zmin)
    let kr = 0.19 * pow(t.z0 / 0.05, 0.07)
    let vm = kr * log(ze / t.z0) * vb
    let iv = 1 / log(ze / t.z0)
    return (1 + 7 * iv) * 0.5 * 1.225 * vm * vm / 1000   // kN/m²
}

// MARK: - Ombrière photovoltaïque

struct OmbrierePV: Calculator {
    let id = "ab.ombriere-pv"
    let title = "Ombrière photovoltaïque de parking"
    let category = Cat.acierBois
    let summary = "Prédimensionnement d'un portique d'ombrière à poteau unique et poutre en console, sous neige et vent."
    let references = ["NF EN 1991-1-3 et AN France (neige : régions, altitude, μ1)",
                      "NF EN 1991-1-4 et AN France § 7.3 (toitures isolées à un versant, coefficients de force cf, φ = 0)",
                      "NF EN 1993-1-1 (résistance des sections, flambement § 6.3.1)",
                      "NF EN 1990 (combinaisons ELU)"]
    let limits = ["Prédimensionnement : poteau encastré en pied, console encastrée en tête, efforts par portique selon l'entraxe",
                  "Ombrière vide en dessous (φ = 0) ; véhicules stationnés → majoration à étudier",
                  "Interaction N-M simplifiée N/(χ Npl) + M/Mpl ≤ 1, sans déversement ; assemblages, platine et fondations non vérifiés",
                  "Flèche en bout de console limitée à L/150 (indicatif)"]

    var fields: [Field] {[
        .number("hp", "Hauteur du poteau", unit: "m", 3, min: 1, step: 0.1, group: "Géométrie"),
        .number("lc", "Porte-à-faux de la console", unit: "m", 5, min: 0.5, step: 0.25, group: "Géométrie"),
        .number("e", "Entraxe des portiques", unit: "m", 5, min: 0.5, step: 0.25, group: "Géométrie"),
        .number("pente", "Pente des panneaux", unit: "°", 7, min: 0, max: 30, step: 1, group: "Géométrie"),
        .number("g", "Poids panneaux + pannes", unit: "kN/m²", 0.2, min: 0, step: 0.05, group: "Charges"),
        .choice("neige", "Région de neige", choixNeige, "A2", group: "Charges"),
        .number("alt", "Altitude", unit: "m", 100, min: 0, max: 2000, step: 50, group: "Charges"),
        .choice("vent", "Région de vent", [Choice("1", "Région 1 — 22 m/s"), Choice("2", "Région 2 — 24 m/s"),
                                           Choice("3", "Région 3 — 26 m/s"), Choice("4", "Région 4 — 28 m/s")], "2", group: "Charges"),
        .choice("terrain", "Catégorie de terrain", abTerrains.map { Choice($0.id, $0.label) }, "IIIa", group: "Charges"),
        .choice("nuance", "Nuance d'acier", choixNuances, "275", group: "Acier"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let hp = i.num("hp"), lc = i.num("lc"), e = i.num("e"), pente = i.num("pente"), g = i.num("g")
        let fy = Double(i.str("nuance")) ?? 275
        guard hp > 0, lc > 0, e > 0, g >= 0 else { return .failure("Dimensions et charges doivent être positives.") }
        let vents: [String: Double] = ["1": 22, "2": 24, "3": 26, "4": 28]
        let vb: Double = vents[i.str("vent")] ?? 24
        let skv = sk(i.str("neige"), alt: i.num("alt"))
        let s = mu1(pente) * skv
        let ztop = hp + lc * sin(pente * .pi / 180)
        let qp = abQp(z: ztop, vb: vb, terrain: i.str("terrain"))
        let alphas: [Double] = [0, 5, 10, 15, 20, 25, 30]
        let cfPlus = abInterp(pente, alphas, [0.2, 0.4, 0.5, 0.7, 0.8, 1.0, 1.2])
        let cfMoins = abInterp(pente, alphas, [-0.5, -0.7, -0.9, -1.0, -1.1, -1.3, -1.4])
        let wPlus = cfPlus * qp, wMoins = cfMoins * qp
        let cosA = cos(pente * .pi / 180)
        // Charges verticales par m de console (projection horizontale), poids propre de la poutre ajouté ensuite.
        let pDown = max(1.35 * g + 1.5 * s + 1.5 * 0.6 * wPlus, 1.35 * g + 1.5 * wPlus + 1.5 * 0.5 * s)
        let pUp = 1.0 * g + 1.5 * wMoins     // négatif = soulèvement
        let pDownS = g + s
        func momentConsole(_ p: Double, pp: Double, f: Double) -> Double { (p * e + f * pp) * lc * lc / 2 }

        // Poutre console : profil IPE le plus léger
        func verifPoutre(_ pr: Profil) -> (med: Double, mrd: Double, fl: Double, ok: Bool) {
            let pp = pr.G * 9.81 / 1000
            let med = max(momentConsole(pDown, pp: pp, f: 1.35), abs(momentConsole(pUp, pp: pp, f: 1.0)))
            let mrd = pr.w(fy: fy) * fy / abGammaM0 / 1000
            let q = (pDownS * e + pp) / cosA
            let fl = q * pow(lc * 1000, 4) / (8 * abE * pr.Iy * 1e4)
            return (med, mrd, fl, med <= mrd && fl <= lc * 1000 / 150 && pr.classe(fy: fy) <= 3)
        }
        guard let poutre = profilsIPE.first(where: { verifPoutre($0).ok }) else { return .failure("Aucun IPE ne convient pour la console : réduire le porte-à-faux ou l'entraxe.") }
        let vp = verifPoutre(poutre)
        let ppPoutre = poutre.G * 9.81 / 1000

        // Poteau : HEA le plus léger. Moment = moment d'encastrement de la console ; effort normal = charge verticale totale.
        let ned = 1.35 * g * e * lc + 1.5 * s * e * lc + 1.35 * ppPoutre * lc
        let medPot = vp.med
        func verifPoteau(_ pr: Profil) -> (taux: Double, chi: Double, ok: Bool) {
            let npl = pr.A * 100 * fy / 1000
            let lcr = 2 * hp * 1000
            let iy = (pr.Iy / pr.A).squareRoot() * 10
            let lam = lcr / iy / (93.9 * (235 / fy).squareRoot())
            let alpha = pr.h / pr.b > 1.2 ? 0.21 : 0.34    // flambement autour de y-y, laminés en I (tableau 6.2)
            let phi = 0.5 * (1 + alpha * (lam - 0.2) + lam * lam)
            let chi = min(1, 1 / (phi + max(phi * phi - lam * lam, 0).squareRoot()))
            let mrd = pr.w(fy: fy) * fy / 1000
            let taux = ned / (chi * npl) + medPot / mrd
            return (taux, chi, taux <= 1 && pr.classe(fy: fy) <= 3)
        }
        guard let poteau = profilsHEA.first(where: { verifPoteau($0).ok }) else { return .failure("Aucun HEA du catalogue ne convient pour le poteau.") }
        let vpo = verifPoteau(poteau)
        let surface = e * lc

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Poteau", value: poteau.nom, unit: "\(i.choiceLabel("nuance")) — taux \(Fmt.n(vpo.taux * 100, 0)) %", highlight: true),
            KeyResult(label: "Poutre console", value: poutre.nom, unit: "taux \(Fmt.n(vp.med / vp.mrd * 100, 0)) %", highlight: true),
            KeyResult(label: "Charge de neige s", value: Fmt.n(s, 2), unit: "kN/m²"),
            KeyResult(label: "Pression de pointe qp", value: Fmt.n(qp, 2), unit: "kN/m²"),
            KeyResult(label: "Moment d'encastrement ELU", value: Fmt.n(vp.med, 1), unit: "kN·m"),
            KeyResult(label: "Surface couverte par portique", value: Fmt.n(surface, 1), unit: "m²"),
        ]
        r.checks = [
            checkLE("Console : MEd ≤ Mc,Rd", vp.med, vp.mrd, unit: "kN·m", decimals: 1),
            checkLE("Console : flèche ≤ L/150", vp.fl, lc * 1000 / 150, unit: "mm", decimals: 0),
            checkLE("Poteau : N/(χ Npl) + M/Mpl", vpo.taux, 1, decimals: 2),
        ]
        if pUp < 0 {
            r.notes.append("Soulèvement au vent : charge nette \(Fmt.n(pUp, 2)) kN/m² ; le massif doit reprendre un moment de \(Fmt.n(abs(momentConsole(pUp, pp: ppPoutre, f: 1)), 1)) kN·m vers le haut.")
        }
        r.steps = [
            Step(label: "Neige", formula: "s = μ1 × (sk + Δs)", substituted: "s = \(Fmt.n(mu1(pente), 2)) × \(Fmt.n(skv, 2))", result: "s = \(Fmt.n(s, 2)) kN/m²"),
            Step(label: "Vent", formula: "w = cf × qp(z)", substituted: "z = \(Fmt.n(ztop, 2)) m ; qp = \(Fmt.n(qp, 3)) kN/m² ; cf = +\(Fmt.n(cfPlus, 2)) / \(Fmt.n(cfMoins, 2))",
                 result: "w = +\(Fmt.n(wPlus, 2)) / \(Fmt.n(wMoins, 2)) kN/m²"),
            Step(label: "Charge ELU descendante", formula: "max(1,35G + 1,5S + 0,9W+ ; 1,35G + 1,5W+ + 0,75S)",
                 substituted: "G = \(Fmt.n(g, 2)) ; S = \(Fmt.n(s, 2)) ; W+ = \(Fmt.n(wPlus, 2))", result: "p = \(Fmt.n(pDown, 2)) kN/m² ; soulèvement G + 1,5W− = \(Fmt.n(pUp, 2)) kN/m²"),
            Step(label: "Moment d'encastrement de la console", formula: "MEd = (p × e + 1,35 pp) × Lc² / 2",
                 substituted: "MEd = (\(Fmt.n(pDown, 2)) × \(Fmt.n(e)) + 1,35 × \(Fmt.n(ppPoutre, 2))) × \(Fmt.n(lc))² / 2", result: "MEd = \(Fmt.n(vp.med, 1)) kN·m"),
            Step(label: "Poteau (Lcr = 2 H, χ = \(Fmt.n(vpo.chi, 3)))", formula: "NEd / (χ Npl,Rd) + MEd / Mpl,Rd ≤ 1",
                 substituted: "NEd = \(Fmt.n(ned, 1)) kN ; MEd = \(Fmt.n(medPot, 1)) kN·m", result: "\(Fmt.n(vpo.taux, 2))"),
        ]
        r.notes.append("Puissance PV indicative par portique : \(Fmt.n(surface * 0.21, 1)) kWc (≈ 210 Wc/m²).")
        return r
    }
}

// MARK: - Garde-corps métallique

private let gcCharges: [(id: String, label: String, q: Double)] = [
    ("A", "Logement (cat. A) — 0,6 kN/m", 0.6),
    ("B", "Bureaux, ERP, locaux publics (cat. B, C1–C4, D) — 1,0 kN/m", 1.0),
    ("C5", "Lieux de foule (cat. C5) — 3,0 kN/m", 3.0),
]

struct GardeCorps: Calculator {
    let id = "ab.garde-corps"
    let title = "Garde-corps métallique"
    let category = Cat.acierBois
    let summary = "Vérification d'un montant de garde-corps encastré en pied sous l'effort horizontal réglementaire sur la main courante."
    let references = ["NF EN 1991-1-1 et AN France tableau 6.12(F) (charges horizontales sur garde-corps)",
                      "NF P 01-012 (dimensions des garde-corps : hauteur ≥ 1,00 m, 0,80 m si épaisseur ≥ 0,50 m)",
                      "NF P 01-013 (essais des garde-corps)",
                      "NF EN 1993-1-1 (résistance élastique des sections)"]
    let limits = ["Montant console encastré en pied, effort appliqué en tête (hauteur de la main courante)",
                  "Flèche en tête limitée à H/50 sous charge de service : critère indicatif, les essais NF P 01-013 restent la référence",
                  "Fixations et support (dalle, nez de dalle) non vérifiés : effort et moment fournis pour leur dimensionnement"]

    var fields: [Field] {[
        .number("h", "Hauteur de la main courante", unit: "m", 1.0, min: 0.5, step: 0.05, group: "Géométrie"),
        .number("e", "Entraxe des montants", unit: "m", 1.0, min: 0.1, step: 0.05, group: "Géométrie"),
        .choice("usage", "Usage", gcCharges.map { Choice($0.id, $0.label) }, "A", group: "Charges"),
        .choice("section", "Section du montant", [Choice("carre", "Tube carré"), Choice("rond", "Tube rond"), Choice("plat", "Plat (fléchi sur l'épaisseur)")], "carre", group: "Montant"),
        .number("a", "Côté / diamètre / largeur", unit: "mm", 40, min: 5, step: 1, group: "Montant"),
        .number("t", "Épaisseur", unit: "mm", 3, min: 0.5, step: 0.5, group: "Montant"),
        .choice("nuance", "Nuance d'acier", choixNuances, "235", group: "Montant"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let H = i.num("h") * 1000, e = i.num("e"), a = i.num("a"), t = i.num("t")
        let fy = Double(i.str("nuance")) ?? 235
        let ch = gcCharges.first { $0.id == i.str("usage") } ?? gcCharges[0]
        guard H > 0, e > 0, a > 0, t > 0 else { return .failure("Dimensions positives requises.") }
        let I: Double, W: Double, desc: String
        switch i.str("section") {
        case "rond":
            guard 2 * t < a else { return .failure("L'épaisseur doit être inférieure au rayon.") }
            I = Double.pi * (pow(a, 4) - pow(a - 2 * t, 4)) / 64; W = I / (a / 2); desc = "tube Ø \(Fmt.n(a)) × \(Fmt.n(t))"
        case "plat":
            I = a * pow(t, 3) / 12; W = a * t * t / 6; desc = "plat \(Fmt.n(a)) × \(Fmt.n(t))"
        default:
            guard 2 * t < a else { return .failure("L'épaisseur doit être inférieure au demi-côté.") }
            I = (pow(a, 4) - pow(a - 2 * t, 4)) / 12; W = I / (a / 2); desc = "tube □ \(Fmt.n(a)) × \(Fmt.n(t))"
        }
        let F = ch.q * e                    // kN par montant
        let Mser = F * H / 1000             // kN·m
        let Med = 1.5 * Mser
        let sigma = Med * 1e6 / W
        let fl = F * 1000 * pow(H, 3) / (3 * abE * I)
        let flLim = H / 50
        let hOK = H >= 1000

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Taux de travail du montant", value: Fmt.n(sigma / fy * 100, 0), unit: "%", highlight: true),
            KeyResult(label: "Effort horizontal par montant", value: Fmt.n(F, 2), unit: "kN"),
            KeyResult(label: "Moment en pied ELU", value: Fmt.n(Med, 2), unit: "kN·m"),
            KeyResult(label: "Contrainte σ", value: Fmt.n(sigma, 0), unit: "MPa"),
            KeyResult(label: "Flèche en tête (service)", value: Fmt.n(fl, 1), unit: "mm"),
        ]
        r.checks = [
            checkLE("Contrainte σ ≤ fy / γM0", sigma, fy, unit: "MPa", decimals: 0, warnAbove: 0.9),
            checkLE("Flèche en tête ≤ H/50 (indicatif)", fl, flLim, unit: "mm", decimals: 1),
            Check(label: "Hauteur de protection (NF P 01-012)", computed: Fmt.u(H / 1000, "m", 2), limit: "≥ 1,00 m (0,80 m si allège ≥ 0,50 m d'épaisseur)",
                  status: hOK ? .ok : .warning),
        ]
        r.steps = [
            Step(label: "Effort par montant", formula: "F = q × e", substituted: "F = \(Fmt.n(ch.q, 1)) × \(Fmt.n(e))", result: "F = \(Fmt.n(F, 2)) kN"),
            Step(label: "Moment ELU en pied", formula: "MEd = 1,5 × F × H", substituted: "MEd = 1,5 × \(Fmt.n(F, 2)) × \(Fmt.n(H / 1000, 2))", result: "MEd = \(Fmt.n(Med, 3)) kN·m"),
            Step(label: "Caractéristiques (\(desc))", formula: "I ; Wel = I / v", substituted: "", result: "I = \(Fmt.n(I / 1e4, 2)) cm⁴ ; Wel = \(Fmt.n(W / 1000, 2)) cm³"),
            Step(label: "Contrainte", formula: "σ = MEd / Wel", substituted: "σ = \(Fmt.n(Med * 1e6, 0)) / \(Fmt.n(W, 0))", result: "σ = \(Fmt.n(sigma, 0)) MPa"),
            Step(label: "Flèche en tête", formula: "f = F H³ / (3 E I)", substituted: "f = \(Fmt.n(F * 1000, 0)) × \(Fmt.n(H, 0))³ / (3 × 210 000 × \(Fmt.n(I, 0)))", result: "f = \(Fmt.n(fl, 1)) mm"),
        ]
        r.notes = ["Efforts à reprendre par la fixation (ELU) : V = \(Fmt.n(1.5 * F, 2)) kN, M = \(Fmt.n(Med, 2)) kN·m.",
                   "Vides entre éléments : ≤ 0,11 m (barreaudage vertical) selon NF P 01-012."]
        return r
    }
}

// MARK: - Bois : données EC5

/// Classes de résistance : NF EN 338 (bois massif résineux) et NF EN 14080 (lamellé-collé).
private struct BoisClasse { let id: String; let fmk, fvk, e0, rhok, rhom: Double; let lamelle: Bool }
private let boisClasses: [BoisClasse] = [
    BoisClasse(id: "C18", fmk: 18, fvk: 3.4, e0: 9000, rhok: 320, rhom: 380, lamelle: false),
    BoisClasse(id: "C24", fmk: 24, fvk: 4.0, e0: 11000, rhok: 350, rhom: 420, lamelle: false),
    BoisClasse(id: "C30", fmk: 30, fvk: 4.0, e0: 12000, rhok: 380, rhom: 460, lamelle: false),
    BoisClasse(id: "GL24h", fmk: 24, fvk: 3.5, e0: 11500, rhok: 385, rhom: 420, lamelle: true),
    BoisClasse(id: "GL28h", fmk: 28, fvk: 3.5, e0: 12600, rhok: 425, rhom: 460, lamelle: true),
    BoisClasse(id: "GL32h", fmk: 32, fvk: 3.5, e0: 14200, rhok: 440, rhom: 490, lamelle: true),
]
private let choixBois = boisClasses.map { Choice($0.id, $0.id) }
private func bois(_ id: String) -> BoisClasse { boisClasses.first { $0.id == id } ?? boisClasses[1] }
/// kmod (NF EN 1995-1-1 tableau 3.1) : [classe de service][durée] ; durées : permanent, long, moyen, court, instantané.
private let kmodTable: [Int: [Double]] = [1: [0.6, 0.7, 0.8, 0.9, 1.1], 2: [0.6, 0.7, 0.8, 0.9, 1.1], 3: [0.5, 0.55, 0.65, 0.7, 0.9]]
private let kdefTable: [Int: Double] = [1: 0.6, 2: 0.8, 3: 2.0]   // tableau 3.2, bois massif et lamellé-collé
private let choixCS = [Choice("1", "Classe 1 — intérieur chauffé"), Choice("2", "Classe 2 — abrité, non chauffé"), Choice("3", "Classe 3 — extérieur")]

/// Résultat d'une vérification de poutre bois bi-appuyée sous charge répartie.
private struct VerifBois {
    var sigma = 0.0, fmd = 0.0, tau = 0.0, fvd = 0.0, wInst = 0.0, wFin = 0.0, limInst = 0.0, limFin = 0.0
    var kmod = 0.0, kh = 1.0, combo = "", qG = 0.0, qV = 0.0, med = 0.0, ved = 0.0
    var tauxMax: Double { max(sigma / fmd, tau / fvd, wInst / limInst, wFin / limFin) }
}

/// - Parameters: gk, vk en kN/m (perpendiculaires à la pièce, poids propre inclus dans gk), L en m, b et h en mm.
///   dureeV : index de durée de la charge variable ; psi2 : coefficient quasi permanent de la charge variable.
private func verifierBois(_ c: BoisClasse, b: Double, h: Double, L: Double, gk: Double, vk: Double,
                          cs: Int, dureeV: Int, psi2: Double, limInst: Double, limFin: Double) -> VerifBois {
    var v = VerifBois()
    let km = kmodTable[cs] ?? [0.6, 0.7, 0.8, 0.9, 1.1]
    let gM = c.lamelle ? 1.25 : 1.3
    v.kh = c.lamelle ? min(pow(600 / h, 0.1), 1.1) : (h < 150 ? min(pow(150 / h, 0.2), 1.3) : 1)
    if h >= 600 && c.lamelle { v.kh = 1 }
    // Deux combinaisons : G seul (permanent) et G + V (durée de V) ; on retient la plus défavorable rapportée à kmod.
    let q1 = 1.35 * gk, q2 = 1.35 * gk + 1.5 * vk
    let r1 = q1 / km[0], r2 = q2 / km[dureeV]
    let (qd, kmod, combo) = r1 >= r2 ? (q1, km[0], "1,35 G (permanent)") : (q2, km[dureeV], "1,35 G + 1,5 V")
    v.kmod = kmod; v.combo = combo; v.qG = gk; v.qV = vk
    let W = b * h * h / 6
    v.med = qd * L * L / 8; v.ved = qd * L / 2
    v.sigma = v.med * 1e6 / W
    v.fmd = kmod * v.kh * c.fmk / gM
    v.tau = 1.5 * v.ved * 1000 / (0.67 * b * h)
    v.fvd = kmod * c.fvk / gM
    let I = b * pow(h, 3) / 12
    let Lmm = L * 1000
    let wG = 5 * gk * pow(Lmm, 4) / (384 * c.e0 * I)
    let wV = 5 * vk * pow(Lmm, 4) / (384 * c.e0 * I)
    let kdef = kdefTable[cs] ?? 0.6
    v.wInst = wV
    v.wFin = wG * (1 + kdef) + wV * (1 + psi2 * kdef)
    v.limInst = Lmm / limInst; v.limFin = Lmm / limFin
    return v
}

private func checksBois(_ v: VerifBois, instLabel: String, finLabel: String) -> [Check] {
    [checkLE("Flexion σm,d ≤ fm,d", v.sigma, v.fmd, unit: "MPa", decimals: 2),
     checkLE("Cisaillement τd ≤ fv,d (kcr = 0,67)", v.tau, v.fvd, unit: "MPa", decimals: 2),
     checkLE("Flèche instantanée sous V ≤ \(instLabel)", v.wInst, v.limInst, unit: "mm", decimals: 1),
     checkLE("Flèche finale ≤ \(finLabel)", v.wFin, v.limFin, unit: "mm", decimals: 1)]
}

private func stepsBois(_ v: VerifBois, c: BoisClasse, b: Double, h: Double, L: Double, cs: Int) -> [Step] {
    let gM = c.lamelle ? 1.25 : 1.3
    return [
        Step(label: "Combinaison déterminante : \(v.combo)", formula: "qd ; MEd = qd L² / 8 ; VEd = qd L / 2",
             substituted: "gk = \(Fmt.n(v.qG, 3)) kN/m ; vk = \(Fmt.n(v.qV, 3)) kN/m ; L = \(Fmt.n(L)) m",
             result: "MEd = \(Fmt.n(v.med, 2)) kN·m ; VEd = \(Fmt.n(v.ved, 2)) kN"),
        Step(label: "Résistance de calcul en flexion", formula: "fm,d = kmod × kh × fm,k / γM",
             substituted: "fm,d = \(Fmt.n(v.kmod, 2)) × \(Fmt.n(v.kh, 3)) × \(Fmt.n(c.fmk, 0)) / \(Fmt.n(gM, 2))", result: "fm,d = \(Fmt.n(v.fmd, 2)) MPa"),
        Step(label: "Contrainte de flexion", formula: "σm,d = 6 MEd / (b h²)",
             substituted: "σm,d = 6 × \(Fmt.n(v.med * 1e6, 0)) / (\(Fmt.n(b, 0)) × \(Fmt.n(h, 0))²)", result: "σm,d = \(Fmt.n(v.sigma, 2)) MPa"),
        Step(label: "Cisaillement", formula: "τd = 1,5 VEd / (kcr b h) ; fv,d = kmod fv,k / γM",
             substituted: "τd = 1,5 × \(Fmt.n(v.ved * 1000, 0)) / (0,67 × \(Fmt.n(b, 0)) × \(Fmt.n(h, 0)))",
             result: "τd = \(Fmt.n(v.tau, 2)) MPa ; fv,d = \(Fmt.n(v.fvd, 2)) MPa"),
        Step(label: "Flèches (classe de service \(cs), kdef = \(Fmt.n(kdefTable[cs] ?? 0.6, 1)))",
             formula: "winst = 5 q L⁴ / (384 E0,mean I) ; wfin = wG (1 + kdef) + wV (1 + ψ2 kdef)",
             substituted: "E0,mean = \(Fmt.n(c.e0, 0)) MPa ; I = \(Fmt.n(b * pow(h, 3) / 12 / 1e4, 0)) cm⁴",
             result: "winst,V = \(Fmt.n(v.wInst, 1)) mm ; wfin = \(Fmt.n(v.wFin, 1)) mm"),
    ]
}

// MARK: - Panne et chevron bois

struct PanneBois: Calculator {
    let id = "ab.panne-chevron"
    let title = "Panne et chevron bois (EC5)"
    let category = Cat.acierBois
    let summary = "Vérification d'une panne ou d'un chevron de toiture en bois massif ou lamellé-collé sous poids propre, couverture et neige."
    let references = ["NF EN 1995-1-1 et AN France : § 6.1.6 (flexion), § 6.1.7 (cisaillement, kcr = 0,67), § 7.2 (flèches)",
                      "NF EN 1991-1-3 et AN France (neige : régions, altitude, μ1)",
                      "NF EN 338 (bois massif) et NF EN 14080 (lamellé-collé)"]
    let limits = ["Pièce sur deux appuis, charge répartie ; panne posée d'aplomb (flexion selon l'axe fort uniquement)",
                  "Neige : durée court terme (altitude ≤ 1 000 m), ψ2 = 0 ; vent et charges d'entretien non pris en compte",
                  "Déversement et flexion déviée non vérifiés (panne déversée : étudier la flexion bi-axiale)",
                  "Flèches limitées à L/300 (instantanée sous neige) et L/200 (finale)"]

    var fields: [Field] {[
        .choice("type", "Élément", [Choice("panne", "Panne (horizontale)"), Choice("chevron", "Chevron (suit la pente)")], "panne", group: "Élément"),
        .choice("classe", "Classe de résistance", choixBois, "C24", group: "Élément"),
        .number("b", "Largeur b", unit: "mm", 75, min: 20, step: 5, group: "Élément"),
        .number("h", "Hauteur h", unit: "mm", 200, min: 20, step: 5, group: "Élément"),
        .number("L", "Portée entre appuis", unit: "m", 4, min: 0.3, step: 0.1, group: "Élément", help: "Chevron : longueur mesurée suivant la pente"),
        .number("e", "Entraxe (largeur reprise)", unit: "m", 1.5, min: 0.1, step: 0.05, group: "Élément", help: "Panne : mesuré suivant la pente"),
        .choice("cs", "Classe de service", choixCS, "2", group: "Élément"),
        .number("pente", "Pente de la toiture", unit: "°", 30, min: 0, max: 75, step: 1, group: "Charges"),
        .number("g", "Couverture + liteaux + isolant", unit: "kN/m²", 0.6, min: 0, step: 0.05, group: "Charges", help: "Tuiles mécaniques ≈ 0,45 ; ardoises ≈ 0,30 ; bac acier ≈ 0,10 kN/m² de rampant"),
        .choice("neige", "Région de neige", choixNeige, "A2", group: "Charges"),
        .number("alt", "Altitude", unit: "m", 150, min: 0, max: 1000, step: 50, group: "Charges"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let c = bois(i.str("classe"))
        let b = i.num("b"), h = i.num("h"), L = i.num("L"), e = i.num("e"), g = i.num("g")
        let pente = min(max(i.num("pente"), 0), 75), cs = Int(i.str("cs")) ?? 2
        guard b > 0, h > 0, L > 0, e > 0, g >= 0 else { return .failure("Dimensions et charges doivent être positives.") }
        let cosA = cos(pente * .pi / 180)
        let skv = sk(i.str("neige"), alt: i.num("alt"))
        let s = mu1(pente) * skv
        let pp = c.rhom * 9.81 * b * h / 1e9      // kN/m
        let chevron = i.str("type") == "chevron"
        // Charges verticales par m de pièce : G sur le rampant (e), neige sur la projection horizontale (e cos α).
        var gk = g * e + pp, vk = s * e * cosA
        if chevron { gk *= cosA; vk *= cosA }     // composante perpendiculaire au chevron
        let v = verifierBois(c, b: b, h: h, L: L, gk: gk, vk: vk, cs: cs, dureeV: 3, psi2: 0, limInst: 300, limFin: 200)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Taux de travail maximal", value: Fmt.n(v.tauxMax * 100, 0), unit: "%", highlight: true),
            KeyResult(label: "Taux en flexion", value: Fmt.n(v.sigma / v.fmd * 100, 0), unit: "%"),
            KeyResult(label: "Charge de neige s", value: Fmt.n(s, 2), unit: "kN/m²"),
            KeyResult(label: "Flèche finale", value: Fmt.n(v.wFin, 1), unit: "mm"),
            KeyResult(label: "Réaction d'appui ELU", value: Fmt.n(v.ved, 2), unit: "kN"),
            KeyResult(label: "Volume de bois", value: Fmt.n(b * h * L / 1e6 * 1000, 1), unit: "dm³"),
        ]
        r.checks = checksBois(v, instLabel: "L/300", finLabel: "L/200")
        r.steps = [
            Step(label: "Neige sur la toiture", formula: "s = μ1 × (sk,200 + Δs,alt)",
                 substituted: "μ1 = \(Fmt.n(mu1(pente), 2)) (pente \(Fmt.n(pente, 0))°) ; sk = \(Fmt.n(skv, 3)) kN/m²", result: "s = \(Fmt.n(s, 3)) kN/m²"),
            Step(label: "Charges linéiques" + (chevron ? " (× cos α, perpendiculaires au chevron)" : ""),
                 formula: chevron ? "gk = (G e + pp) cos α ; vk = s e cos² α" : "gk = G e + pp ; vk = s e cos α",
                 substituted: "G = \(Fmt.n(g, 2)) ; e = \(Fmt.n(e, 2)) m ; pp = \(Fmt.n(pp, 3)) kN/m",
                 result: "gk = \(Fmt.n(gk, 3)) kN/m ; vk = \(Fmt.n(vk, 3)) kN/m"),
        ] + stepsBois(v, c: c, b: b, h: h, L: L, cs: cs)
        r.notes = ["kmod retenu = \(Fmt.n(v.kmod, 2)) ; γM = \(c.lamelle ? "1,25 (lamellé-collé)" : "1,30 (bois massif)").",
                   "Vérifier aussi les appuis (compression transversale) et les assemblages."]
        return r
    }
}

// MARK: - Solivage de plancher bois

struct SolivageBois: Calculator {
    let id = "ab.solivage"
    let title = "Solivage de plancher bois (EC5)"
    let category = Cat.acierBois
    let summary = "Vérification d'un solivage de plancher : résistance, flèches et fréquence propre (confort vibratoire)."
    let references = ["NF EN 1995-1-1 et AN France : § 6.1 (résistance), § 7.2 (flèches), § 7.3 (vibrations, f1 ≥ 8 Hz)",
                      "NF EN 1991-1-1 et AN France (exploitation : logement 1,5 kN/m², bureaux 2,5 kN/m²)"]
    let limits = ["Solive sur deux appuis, charge répartie ; charge d'exploitation de durée moyen terme",
                  "Fréquence propre selon EC5 éq. (7.5) avec la masse permanente seule ; critère de flèche sous 1 kN non vérifié",
                  "Flèches limitées à L/300 (instantanée sous Q) et L/250 (finale), valeurs courantes des planchers"]

    var fields: [Field] {[
        .choice("classe", "Classe de résistance", choixBois, "C24", group: "Solives"),
        .number("b", "Largeur b", unit: "mm", 63, min: 20, step: 1, group: "Solives"),
        .number("h", "Hauteur h", unit: "mm", 225, min: 40, step: 5, group: "Solives"),
        .number("e", "Entraxe des solives", unit: "m", 0.4, min: 0.1, step: 0.05, group: "Solives"),
        .number("L", "Portée", unit: "m", 4, min: 0.5, step: 0.1, group: "Solives"),
        .choice("cs", "Classe de service", choixCS, "1", group: "Solives"),
        .number("g", "Charges permanentes (plancher, cloisons)", unit: "kN/m²", 0.5, min: 0, step: 0.05, group: "Charges", help: "Panneau 22 mm + parquet ≈ 0,25 ; + plafond plâtre ≈ 0,40"),
        .choice("usage", "Exploitation", [Choice("A", "Logement — 1,5 kN/m²"), Choice("B", "Bureaux — 2,5 kN/m²"), Choice("grenier", "Combles non aménageables — 1,0 kN/m²")], "A", group: "Charges"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let c = bois(i.str("classe"))
        let b = i.num("b"), h = i.num("h"), L = i.num("L"), e = i.num("e"), g = i.num("g"), cs = Int(i.str("cs")) ?? 1
        guard b > 0, h > 0, L > 0, e > 0, g >= 0 else { return .failure("Dimensions et charges doivent être positives.") }
        let usages: [String: Double] = ["A": 1.5, "B": 2.5, "grenier": 1.0]
        let qk: Double = usages[i.str("usage")] ?? 1.5
        let psi2: Double = i.str("usage") == "grenier" ? 0 : 0.3
        let pp = c.rhom * 9.81 * b * h / 1e9
        let gk = g * e + pp, vk = qk * e
        let v = verifierBois(c, b: b, h: h, L: L, gk: gk, vk: vk, cs: cs, dureeV: 2, psi2: psi2, limInst: 300, limFin: 250)
        // Fréquence propre : f1 = π / (2 L²) × √(EI / m), EI par mètre de largeur (N·m²/m), m en kg/m².
        let EIm = c.e0 * 1e6 * (b * pow(h, 3) / 12 * 1e-12) / e
        let m = gk / e * 1000 / 9.81
        let f1 = Double.pi / (2 * L * L) * (EIm / m).squareRoot()

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Taux de travail maximal", value: Fmt.n(v.tauxMax * 100, 0), unit: "%", highlight: true),
            KeyResult(label: "Fréquence propre f1", value: Fmt.n(f1, 1), unit: "Hz"),
            KeyResult(label: "Flèche finale", value: Fmt.n(v.wFin, 1), unit: "mm"),
            KeyResult(label: "Taux en flexion", value: Fmt.n(v.sigma / v.fmd * 100, 0), unit: "%"),
            KeyResult(label: "Solives pour 1 m de plancher", value: Fmt.n(1 / e, 2), unit: "u/m"),
        ]
        r.checks = checksBois(v, instLabel: "L/300", finLabel: "L/250") + [checkGE("Fréquence propre f1 ≥ 8 Hz (EC5 § 7.3.3)", f1, 8, unit: "Hz", decimals: 1)]
        r.steps = [
            Step(label: "Charges linéiques par solive", formula: "gk = G e + pp ; qk = Q e",
                 substituted: "G = \(Fmt.n(g, 2)) ; Q = \(Fmt.n(qk, 1)) ; e = \(Fmt.n(e, 2)) m ; pp = \(Fmt.n(pp, 3)) kN/m",
                 result: "gk = \(Fmt.n(gk, 3)) kN/m ; qk = \(Fmt.n(vk, 3)) kN/m"),
        ] + stepsBois(v, c: c, b: b, h: h, L: L, cs: cs) + [
            Step(label: "Fréquence propre", formula: "f1 = π / (2 L²) × √((EI)l / m)",
                 substituted: "(EI)l = \(Fmt.n(EIm / 1000, 1)) kN·m²/m ; m = \(Fmt.n(m, 1)) kg/m²", result: "f1 = \(Fmt.n(f1, 1)) Hz"),
        ]
        r.notes = ["ψ2 = \(Fmt.n(psi2, 1)) pour la charge d'exploitation (flèche finale).",
                   "Entretoiser les solives tous les 2 m environ au-delà de 3 m de portée."]
        return r
    }
}

// MARK: - Terrasse bois

struct TerrasseBois: Calculator {
    let id = "ab.terrasse-bois"
    let title = "Terrasse en bois sur lambourdes"
    let category = Cat.acierBois
    let summary = "Entraxe des lambourdes, portée entre plots et quantités d'une terrasse en lames de bois."
    let references = ["NF DTU 51.4 (platelages extérieurs en bois)",
                      "NF EN 1995-1-1 et AN France (vérification des lambourdes, classe de service 3)",
                      "NF EN 1991-1-1 et AN France (charges d'exploitation)"]
    let limits = ["Entraxe des lambourdes pris à 20 fois l'épaisseur des lames, plafonné à 60 cm : règle courante à confronter à l'avis technique des lames",
                  "Lambourde continue sur appuis vérifiée comme une travée isostatique (conservatif)",
                  "Quantités sans chutes ; prévoir 5 à 10 % de plus"]

    var fields: [Field] {[
        .number("lg", "Longueur de la terrasse (sens des lames)", unit: "m", 5, min: 0.5, step: 0.1, group: "Terrasse"),
        .number("la", "Largeur (sens des lambourdes)", unit: "m", 4, min: 0.5, step: 0.1, group: "Terrasse"),
        .choice("usage", "Exploitation", [Choice("1.5", "Terrasse privée de plain-pied — 1,5 kN/m²"), Choice("3.5", "Balcon, terrasse en étage — 3,5 kN/m²"),
                                          Choice("5", "Terrasse recevant du public — 5,0 kN/m²")], "1.5", group: "Terrasse"),
        .number("ep", "Épaisseur des lames", unit: "mm", 27, min: 15, step: 1, group: "Lames"),
        .number("lar", "Largeur des lames", unit: "mm", 145, min: 50, step: 5, group: "Lames"),
        .number("joint", "Joint entre lames", unit: "mm", 5, min: 2, max: 15, step: 1, group: "Lames"),
        .choice("classe", "Classe des lambourdes", choixBois, "C24", group: "Lambourdes"),
        .number("bl", "Largeur des lambourdes", unit: "mm", 45, min: 20, step: 5, group: "Lambourdes"),
        .number("hl", "Hauteur des lambourdes", unit: "mm", 70, min: 20, step: 5, group: "Lambourdes"),
        .number("lpose", "Écartement maxi des plots (guide de pose)", unit: "cm", 60, min: 20, max: 300, step: 5, group: "Lambourdes",
                help: "Valeur du fabricant des lames ou lambourdes ; le calcul EC5 peut donner davantage"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let lg = i.num("lg"), la = i.num("la"), ep = i.num("ep"), lar = i.num("lar"), joint = i.num("joint")
        let bl = i.num("bl"), hl = i.num("hl"), qk = Double(i.str("usage")) ?? 1.5
        let c = bois(i.str("classe"))
        guard lg > 0, la > 0, ep > 0, lar > 0, bl > 0, hl > 0 else { return .failure("Dimensions positives requises.") }
        let eMax = min(20 * ep, 600) / 1000                 // m
        let nLamb = (lg / eMax).rounded(.up) + 1
        let eReel = lg / (nLamb - 1)
        let gLames = 0.25                                   // kN/m² (lames ~ 700 kg/m³ × 27 mm + fixations)
        let pp = c.rhom * 9.81 * bl * hl / 1e9
        let gk = gLames * eReel + pp, vk = qk * eReel
        func ok(_ L: Double) -> VerifBois { verifierBois(c, b: bl, h: hl, L: L, gk: gk, vk: vk, cs: 3, dureeV: 2, psi2: 0.3, limInst: 300, limFin: 200) }
        var Lmax = 0.0
        var L = 0.10
        while L <= 3.0 + 1e-9 { if ok(L).tauxMax <= 1 { Lmax = L } else { break }; L += 0.05 }
        guard Lmax >= 0.2 else { return .failure("Lambourdes trop faibles pour cet entraxe : augmenter leur hauteur.") }
        let lPose = i.num("lpose") / 100
        let Lret = lPose > 0 ? min(Lmax, lPose) : Lmax
        let travées = (la / Lret).rounded(.up)
        let plotsParLamb = travées + 1
        let plots = plotsParLamb * nLamb
        let nLames = (la * 1000 / (lar + joint)).rounded(.up)
        let mlLames = nLames * lg
        let v = ok(la / travées)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Entraxe des lambourdes", value: Fmt.n(eReel * 100, 1), unit: "cm (max \(Fmt.n(eMax * 100, 0)) cm)", highlight: true),
            KeyResult(label: "Écartement retenu entre plots", value: Fmt.n(la / travées * 100, 0), unit: "cm (calcul EC5 : \(Fmt.n(Lmax * 100, 0)) cm)", highlight: true),
            KeyResult(label: "Lambourdes", value: "\(Fmt.n(nLamb, 0)) × \(Fmt.n(la, 2)) m", unit: "= \(Fmt.n(nLamb * la, 1)) ml"),
            KeyResult(label: "Plots", value: Fmt.n(plots, 0), unit: "u (\(Fmt.n(plotsParLamb, 0)) par lambourde)"),
            KeyResult(label: "Lames", value: "\(Fmt.n(nLames, 0)) × \(Fmt.n(lg, 2)) m", unit: "= \(Fmt.n(mlLames, 0)) ml"),
            KeyResult(label: "Surface", value: Fmt.n(lg * la, 1), unit: "m²"),
        ]
        r.checks = checksBois(v, instLabel: "L/300", finLabel: "L/200") + [
            checkLE("Entraxe des lambourdes ≤ 20 × épaisseur", eReel * 1000, eMax * 1000, unit: "mm", decimals: 0),
        ]
        r.steps = [
            Step(label: "Entraxe maximal des lambourdes", formula: "e ≤ min(20 × ép. ; 600 mm)", substituted: "e ≤ min(20 × \(Fmt.n(ep, 0)) ; 600)", result: "e max = \(Fmt.n(eMax * 1000, 0)) mm → \(Fmt.n(nLamb, 0)) lambourdes, e = \(Fmt.n(eReel * 1000, 0)) mm"),
            Step(label: "Charges par lambourde", formula: "gk = g lames × e + pp ; qk = Q × e",
                 substituted: "g lames = 0,25 kN/m² ; Q = \(Fmt.n(qk, 1)) kN/m²", result: "gk = \(Fmt.n(gk, 3)) kN/m ; qk = \(Fmt.n(vk, 3)) kN/m"),
            Step(label: "Portée maximale (recherche par pas de 5 cm, classe de service 3)", formula: "max L tel que flexion, cisaillement et flèches ≤ 100 %",
                 substituted: "", result: "L max = \(Fmt.n(Lmax * 100, 0)) cm ; guide de pose \(Fmt.n(lPose * 100, 0)) cm → \(Fmt.n(travées, 0)) travées de \(Fmt.n(la / travées * 100, 0)) cm"),
        ] + stepsBois(v, c: c, b: bl, h: hl, L: la / travées, cs: 3)
        r.figures = [Fig.deckPlan(lg: lg, la: la, nLamb: Int(nLamb), plotsPerLamb: Int(plotsParLamb))]
        r.notes = ["Pente des lames ≥ 1 % dans le sens de la longueur pour l'écoulement de l'eau.",
                   "Lambourdes en bois de classe d'emploi 4 (contact avec l'humidité) ; vide d'air sous lambourdes ventilé."]
        return r
    }
}

// MARK: - Flexion d'une poutre bois

struct FlexionBois: Calculator {
    let id = "ab.flexion-bois"
    let title = "Flexion d'une poutre bois"
    let category = Cat.acierBois
    let summary = "Contrainte et flèche d'une poutre bois rectangulaire sur deux appuis, sous charge répartie ou ponctuelle."
    let references = ["Résistance des matériaux : σ = M / W, flèche de la poutre bi-appuyée",
                      "NF EN 338 et NF EN 14080 (propriétés des classes de résistance)",
                      "NF EN 1995-1-1 § 2.4 et 3.1 (kmod, γM)"]
    let limits = ["Calcul élastique en charges caractéristiques ×1,5 pour l'ELU (charge variable unique, kmod moyen terme)",
                  "Flèche instantanée seulement (fluage : voir les calculateurs panne ou solivage)"]

    var fields: [Field] {[
        .choice("classe", "Classe de résistance", choixBois, "C24", group: "Poutre"),
        .number("b", "Largeur b", unit: "mm", 100, min: 10, step: 5, group: "Poutre"),
        .number("h", "Hauteur h", unit: "mm", 200, min: 10, step: 5, group: "Poutre"),
        .number("L", "Portée", unit: "m", 3, min: 0.1, step: 0.1, group: "Poutre"),
        .choice("charge", "Type de charge", [Choice("rep", "Répartie q"), Choice("ponct", "Ponctuelle P à mi-portée")], "rep", group: "Charge"),
        .number("q", "Charge répartie q", unit: "kN/m", 2, min: 0, step: 0.1, group: "Charge"),
        .number("p", "Charge ponctuelle P", unit: "kN", 3, min: 0, step: 0.1, group: "Charge"),
        .number("lim", "Flèche limite L/…", unit: "", 300, min: 50, step: 50, group: "Charge"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let c = bois(i.str("classe"))
        let b = i.num("b"), h = i.num("h"), L = i.num("L"), lim = i.num("lim")
        guard b > 0, h > 0, L > 0, lim > 0 else { return .failure("Dimensions positives requises.") }
        let rep = i.str("charge") == "rep"
        let q = i.num("q"), P = i.num("p")
        guard (rep ? q : P) > 0 else { return .failure("La charge doit être positive.") }
        let I = b * pow(h, 3) / 12, W = b * h * h / 6
        let Lmm = L * 1000
        let M = rep ? q * L * L / 8 : P * L / 4          // kN·m
        let V = rep ? q * L / 2 : P / 2
        let w = rep ? 5 * q * pow(Lmm, 4) / (384 * c.e0 * I) : P * 1000 * pow(Lmm, 3) / (48 * c.e0 * I)
        let sigma = M * 1e6 / W
        let gM = c.lamelle ? 1.25 : 1.3
        let fmd = 0.8 * c.fmk / gM
        let sigmaD = 1.5 * sigma

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Flèche instantanée", value: Fmt.n(w, 1), unit: "mm", highlight: true),
            KeyResult(label: "Contrainte de flexion (caractéristique)", value: Fmt.n(sigma, 2), unit: "MPa"),
            KeyResult(label: "Moment maximal", value: Fmt.n(M, 2), unit: "kN·m"),
            KeyResult(label: "Effort tranchant / réaction", value: Fmt.n(V, 2), unit: "kN"),
            KeyResult(label: "Inertie I", value: Fmt.n(I / 1e4, 0), unit: "cm⁴"),
        ]
        r.checks = [
            checkLE("Flèche ≤ L/\(Fmt.n(lim, 0))", w, Lmm / lim, unit: "mm", decimals: 1),
            checkLE("σm,d = 1,5 σ ≤ fm,d (kmod 0,8)", sigmaD, fmd, unit: "MPa", decimals: 2),
        ]
        r.steps = [
            Step(label: "Caractéristiques de section", formula: "I = b h³ / 12 ; W = b h² / 6", substituted: "b = \(Fmt.n(b, 0)) mm ; h = \(Fmt.n(h, 0)) mm",
                 result: "I = \(Fmt.n(I / 1e4, 0)) cm⁴ ; W = \(Fmt.n(W / 1e3, 0)) cm³"),
            Step(label: "Moment maximal", formula: rep ? "M = q L² / 8" : "M = P L / 4", substituted: rep ? "M = \(Fmt.n(q)) × \(Fmt.n(L))² / 8" : "M = \(Fmt.n(P)) × \(Fmt.n(L)) / 4", result: "M = \(Fmt.n(M, 2)) kN·m"),
            Step(label: "Contrainte", formula: "σ = M / W", substituted: "σ = \(Fmt.n(M * 1e6, 0)) / \(Fmt.n(W, 0))", result: "σ = \(Fmt.n(sigma, 2)) MPa"),
            Step(label: "Flèche", formula: rep ? "w = 5 q L⁴ / (384 E I)" : "w = P L³ / (48 E I)",
                 substituted: "E0,mean = \(Fmt.n(c.e0, 0)) MPa", result: "w = \(Fmt.n(w, 1)) mm"),
        ]
        return r
    }
}
