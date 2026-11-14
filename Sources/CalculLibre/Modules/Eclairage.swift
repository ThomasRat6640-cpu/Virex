import Foundation

enum EclairageModules {
    static let all: [any Calculator] = [EclairageInterieur(), ProductionPV(), MatEclairage()]
}

/// Interpolation linéaire bornée (x croissants).
private func eclInterp(_ x: Double, _ xs: [Double], _ ys: [Double]) -> Double {
    guard !xs.isEmpty, xs.count == ys.count else { return 0 }
    if x <= xs[0] { return ys[0] }
    for k in 1..<xs.count where x <= xs[k] {
        let t = (x - xs[k - 1]) / (xs[k] - xs[k - 1])
        return ys[k - 1] + t * (ys[k] - ys[k - 1])
    }
    return ys[ys.count - 1]
}

// MARK: - Éclairage intérieur (méthode du facteur d'utilisation)

/// Exigences par type de local (NF EN 12464-1) : Em (lx), U0, UGR limite, Ra.
private let eclLocaux: [(id: String, label: String, em: Double, u0: Double, ugr: Double, ra: Double)] = [
    ("bureau", "Bureau — écriture, lecture, informatique", 500, 0.60, 19, 80),
    ("reunion", "Salle de réunion", 500, 0.60, 19, 80),
    ("classe", "Salle de classe", 300, 0.60, 19, 80),
    ("atelier", "Atelier — travaux moyens", 300, 0.60, 22, 80),
    ("vente", "Commerce — zone de vente", 300, 0.40, 22, 80),
    ("sanitaires", "Sanitaires, vestiaires", 200, 0.40, 25, 80),
    ("couloir", "Circulations, couloirs", 100, 0.40, 28, 40),
    ("stockage", "Entrepôt, stockage", 100, 0.40, 25, 60),
    ("parking", "Parc de stationnement intérieur (voies)", 75, 0.40, 25, 40),
    ("libre", "Valeur saisie", 0, 0.40, 0, 0),
]

/// Facteur d'utilisation générique d'un luminaire à distribution directe (type dalle LED),
/// selon l'indice du local K et les facteurs de réflexion plafond / murs / sol.
/// Table indicative établie à partir de tables de fabricants (méthode CIE 52 / « méthode des rendements »).
private let eclK: [Double] = [0.6, 0.8, 1.0, 1.25, 1.5, 2.0, 2.5, 3.0, 4.0, 5.0]
private let eclFU: [String: [Double]] = [
    "752": [0.45, 0.53, 0.59, 0.65, 0.69, 0.75, 0.79, 0.82, 0.86, 0.88],
    "531": [0.38, 0.46, 0.52, 0.58, 0.62, 0.69, 0.73, 0.76, 0.81, 0.84],
    "311": [0.34, 0.42, 0.48, 0.54, 0.58, 0.65, 0.69, 0.72, 0.77, 0.80],
]

struct EclairageInterieur: Calculator {
    let id = "ecl.interieur"
    let title = "Éclairage intérieur"
    let category = Cat.eclairage
    let summary = "Nombre de luminaires pour atteindre l'éclairement moyen exigé dans un local, par la méthode du facteur d'utilisation."
    let references = ["NF EN 12464-1 (éclairage des lieux de travail intérieurs) : Em, U0, UGR, Ra",
                      "Méthode du facteur d'utilisation (CIE 52) : E = N × Φ × FU × MF / A",
                      "Code du travail art. R. 4223-4 (valeurs minimales d'éclairement)"]
    let limits = ["Facteur d'utilisation tiré d'une table générique (luminaire direct type dalle LED) : utiliser la valeur du fabricant si elle est connue",
                  "Éclairement moyen uniquement : l'uniformité U0 et l'éblouissement UGR se vérifient par une étude photométrique (logiciel type DIALux)",
                  "Exigences par local indicatives : vérifier la version de la norme applicable au marché (révision 2021)"]

    var fields: [Field] {[
        .number("a", "Longueur du local a", unit: "m", 8, min: 0.5, step: 0.5, group: "Local"),
        .number("b", "Largeur du local b", unit: "m", 6, min: 0.5, step: 0.5, group: "Local"),
        .number("hsp", "Hauteur sous plafond", unit: "m", 2.7, min: 1.5, step: 0.1, group: "Local"),
        .number("hpu", "Hauteur du plan utile", unit: "m", 0.8, min: 0, step: 0.05, group: "Local", help: "0,80 m pour un bureau, 0 m pour une circulation"),
        .number("susp", "Suspension des luminaires", unit: "m", 0, min: 0, step: 0.1, group: "Local"),
        .choice("refl", "Réflexions plafond / murs / sol", [Choice("752", "70 / 50 / 20 % (clair)"), Choice("531", "50 / 30 / 10 % (moyen)"),
                                                           Choice("311", "30 / 10 / 10 % (sombre)")], "752", group: "Local"),
        .choice("local", "Type de local", eclLocaux.map { Choice($0.id, $0.label) }, "bureau", group: "Exigence"),
        .number("emLibre", "Éclairement visé (si « valeur saisie »)", unit: "lx", 300, min: 1, step: 50, group: "Exigence"),
        .number("flux", "Flux lumineux d'un luminaire Φ", unit: "lm", 3600, min: 1, step: 100, group: "Luminaire"),
        .number("puissance", "Puissance d'un luminaire", unit: "W", 30, min: 0.1, step: 1, group: "Luminaire"),
        .number("mf", "Facteur de maintenance MF", unit: "", 0.8, min: 0.3, max: 1, step: 0.05, group: "Luminaire", help: "0,80 local propre, LED ; 0,67 local poussiéreux"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let a = i.num("a"), b = i.num("b")
        let h = i.num("hsp") - i.num("hpu") - i.num("susp")
        let phi = i.num("flux"), P = i.num("puissance"), mf = i.num("mf")
        guard a > 0, b > 0, phi > 0, P > 0, mf > 0 else { return .failure("Dimensions, flux, puissance et facteur de maintenance doivent être positifs.") }
        guard h > 0.2 else { return .failure("La hauteur utile (plafond − plan utile − suspension) doit dépasser 0,20 m.") }
        let loc = eclLocaux.first { $0.id == i.str("local") } ?? eclLocaux[0]
        let em = loc.id == "libre" ? i.num("emLibre") : loc.em
        guard em > 0 else { return .failure("L'éclairement visé doit être positif.") }
        let A = a * b
        let K = a * b / (h * (a + b))
        let fu = eclInterp(K, eclK, eclFU[i.str("refl")] ?? eclFU["752"] ?? [])
        let nCalc = em * A / (phi * fu * mf)
        guard nCalc.isFinite, nCalc <= 2000 else { return .failure("Plus de 2 000 luminaires nécessaires : vérifier le flux lumineux et les dimensions du local.") }
        let N = max(1, nCalc.rounded(.up))
        let E = N * phi * fu * mf / A
        let pS = N * P / A
        let pS100 = pS / E * 100
        let efficacite = phi / P

        // Implantation : nx × ny proche du rapport a/b
        var best = (nx: N, ny: 1.0, total: N)
        var ecart = Double.infinity
        for ny in 1...Int(N) {
            let nx = (N / Double(ny)).rounded(.up)
            let tot = nx * Double(ny)
            let e = abs(nx / Double(ny) - a / b) + (tot - N) * 0.5
            if e < ecart { ecart = e; best = (nx, Double(ny), tot) }
        }

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Nombre de luminaires", value: Fmt.n(N, 0), unit: "u", highlight: true),
            KeyResult(label: "Éclairement moyen obtenu", value: Fmt.n(E, 0), unit: "lx"),
            KeyResult(label: "Implantation suggérée", value: "\(Fmt.n(best.nx, 0)) × \(Fmt.n(best.ny, 0)) = \(Fmt.n(best.total, 0))",
                      unit: "(entraxes \(Fmt.n(a / best.nx, 2)) × \(Fmt.n(b / best.ny, 2)) m)"),
            KeyResult(label: "Indice du local K", value: Fmt.n(K, 2)),
            KeyResult(label: "Facteur d'utilisation FU", value: Fmt.n(fu, 2)),
            KeyResult(label: "Puissance surfacique", value: Fmt.n(pS, 1), unit: "W/m²"),
        ]
        r.checks = [
            checkGE("Éclairement moyen à maintenir Em", E, em, unit: "lx", decimals: 0),
            Check(label: "Puissance surfacique normalisée (repère ≤ 2,5 W/m²/100 lx)", computed: Fmt.u(pS100, "W/m²/100 lx", 2),
                  limit: "≤ 2,5 W/m²/100 lx", status: pS100 <= 2.5 ? .ok : .warning),
        ]
        r.steps = [
            Step(label: "Hauteur utile", formula: "h = HSP − plan utile − suspension",
                 substituted: "h = \(Fmt.n(i.num("hsp"))) − \(Fmt.n(i.num("hpu"))) − \(Fmt.n(i.num("susp")))", result: "h = \(Fmt.n(h, 2)) m"),
            Step(label: "Indice du local", formula: "K = a × b / (h × (a + b))",
                 substituted: "K = \(Fmt.n(a)) × \(Fmt.n(b)) / (\(Fmt.n(h, 2)) × (\(Fmt.n(a)) + \(Fmt.n(b))))", result: "K = \(Fmt.n(K, 2)) → FU = \(Fmt.n(fu, 2))"),
            Step(label: "Nombre de luminaires", formula: "N = Em × A / (Φ × FU × MF)",
                 substituted: "N = \(Fmt.n(em, 0)) × \(Fmt.n(A, 1)) / (\(Fmt.n(phi, 0)) × \(Fmt.n(fu, 2)) × \(Fmt.n(mf, 2)))",
                 result: "N = \(Fmt.n(nCalc, 2)) → \(Fmt.n(N, 0)) luminaires"),
            Step(label: "Éclairement obtenu", formula: "E = N × Φ × FU × MF / A",
                 substituted: "E = \(Fmt.n(N, 0)) × \(Fmt.n(phi, 0)) × \(Fmt.n(fu, 2)) × \(Fmt.n(mf, 2)) / \(Fmt.n(A, 1))", result: "E = \(Fmt.n(E, 0)) lx"),
        ]
        if loc.id != "libre" {
            r.tables = [ResultTable(title: "Exigences NF EN 12464-1 du local", headers: ["Em", "U0", "UGR max", "Ra min"],
                                    rows: [[Fmt.u(loc.em, "lx", 0), Fmt.n(loc.u0, 2), Fmt.n(loc.ugr, 0), Fmt.n(loc.ra, 0)]])]
        }
        r.figures = [Fig.gridPlan(title: "Implantation des luminaires", a: a, b: b, nx: Int(best.nx), ny: Int(best.ny), itemLabel: "luminaires")]
        r.notes = ["Efficacité lumineuse du luminaire : \(Fmt.n(efficacite, 0)) lm/W.",
                   "Distance des luminaires aux murs : environ la moitié de l'entraxe."]
        return r
    }
}

// MARK: - Production photovoltaïque

/// Irradiation annuelle sur plan incliné optimal (kWh/m²/an), valeurs moyennes arrondies par grande zone (ordre de grandeur PVGIS).
private let pvZones: [(id: String, label: String, h: Double)] = [
    ("nord", "Nord, Hauts-de-France, Normandie (Lille, Rouen)", 1150),
    ("idf", "Île-de-France, Centre, Grand Est (Paris, Orléans, Strasbourg)", 1250),
    ("ouest", "Bretagne, Pays de la Loire (Rennes, Nantes)", 1300),
    ("centre-est", "Bourgogne, Auvergne-Rhône-Alpes (Dijon, Lyon)", 1400),
    ("so", "Nouvelle-Aquitaine, Occitanie ouest (Bordeaux, Toulouse)", 1450),
    ("sud", "Provence, Languedoc, Côte d'Azur (Marseille, Montpellier, Nice)", 1700),
    ("corse", "Corse", 1700),
]
/// Facteur d'orientation / inclinaison relatif à l'optimum (sud, 30–35°), France métropolitaine.
private let pvTilts: [Double] = [0, 15, 30, 45, 60, 90]
private let pvOrient: [(id: String, label: String, f: [Double])] = [
    ("s", "Sud", [0.88, 0.96, 1.00, 0.99, 0.94, 0.70]),
    ("seso", "Sud-Est / Sud-Ouest", [0.88, 0.93, 0.95, 0.92, 0.87, 0.65]),
    ("eo", "Est / Ouest", [0.88, 0.86, 0.83, 0.78, 0.72, 0.53]),
]

struct ProductionPV: Calculator {
    let id = "ecl.photovoltaique"
    let title = "Panneaux solaires photovoltaïques"
    let category = Cat.eclairage
    let summary = "Nombre de panneaux, surface et production annuelle estimée d'une installation photovoltaïque."
    let references = ["NF EN IEC 61724-1 (performance des systèmes PV, ratio de performance PR)",
                      "Guide UTE C 15-712-1 (installations PV raccordées au réseau)",
                      "Irradiation : ordre de grandeur PVGIS (Commission européenne, JRC)"]
    let limits = ["Irradiation moyenne par grande zone : pour un projet, reprendre la valeur PVGIS de la commune",
                  "Facteur d'orientation / inclinaison tiré d'une table simplifiée ; masques lointains et ombrages non pris en compte",
                  "PR global (pertes câbles, onduleur, température, salissures) à saisir : 0,75 à 0,85 usuel"]

    var fields: [Field] {[
        .choice("zone", "Zone géographique", pvZones.map { Choice($0.id, $0.label) }, "idf", group: "Site"),
        .choice("orient", "Orientation", pvOrient.map { Choice($0.id, $0.label) }, "s", group: "Site"),
        .number("tilt", "Inclinaison des panneaux", unit: "°", 30, min: 0, max: 90, step: 5, group: "Site"),
        .number("pvise", "Puissance crête visée", unit: "kWc", 3, min: 0.1, step: 0.5, group: "Installation"),
        .number("pu", "Puissance d'un panneau", unit: "Wc", 425, min: 10, step: 5, group: "Installation"),
        .number("su", "Surface d'un panneau", unit: "m²", 1.95, min: 0.1, step: 0.05, group: "Installation"),
        .number("pr", "Ratio de performance PR", unit: "", 0.8, min: 0.4, max: 1, step: 0.01, group: "Installation"),
        .number("conso", "Consommation annuelle du site", unit: "kWh/an", 4500, min: 0, step: 100, group: "Consommation", help: "0 si inconnue"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let pv = i.num("pvise") * 1000, pu = i.num("pu"), su = i.num("su"), pr = i.num("pr")
        guard pv > 0, pu > 0, su > 0, pr > 0 else { return .failure("Puissances, surface et PR doivent être positifs.") }
        let z = pvZones.first { $0.id == i.str("zone") } ?? pvZones[1]
        let o = pvOrient.first { $0.id == i.str("orient") } ?? pvOrient[0]
        let tilt = min(max(i.num("tilt"), 0), 90)
        let f = eclInterp(tilt, pvTilts, o.f)
        let n = (pv / pu).rounded(.up)
        let pc = n * pu / 1000
        let S = n * su
        let prod = pc * z.h * f * pr
        let specif = prod / pc
        let conso = i.num("conso")

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Production annuelle estimée", value: Fmt.n(prod, 0), unit: "kWh/an", highlight: true),
            KeyResult(label: "Nombre de panneaux", value: Fmt.n(n, 0), unit: "u"),
            KeyResult(label: "Puissance crête installée", value: Fmt.n(pc, 2), unit: "kWc"),
            KeyResult(label: "Surface de capteurs", value: Fmt.n(S, 1), unit: "m²"),
            KeyResult(label: "Productible spécifique", value: Fmt.n(specif, 0), unit: "kWh/kWc/an"),
            KeyResult(label: "Production moyenne journalière", value: Fmt.n(prod / 365, 1), unit: "kWh/j"),
        ]
        if conso > 0 {
            r.keyResults.append(KeyResult(label: "Production / consommation", value: Fmt.n(prod / conso * 100, 0), unit: "%"))
        }
        r.checks = [
            Check(label: "Facteur d'orientation / inclinaison", computed: Fmt.n(f, 2), limit: "≥ 0,90 conseillé", status: f >= 0.9 ? .ok : .warning),
        ]
        r.steps = [
            Step(label: "Nombre de panneaux", formula: "n = ⌈P visée / P panneau⌉", substituted: "n = ⌈\(Fmt.n(pv, 0)) / \(Fmt.n(pu, 0))⌉", result: "n = \(Fmt.n(n, 0)) → Pc = \(Fmt.n(pc, 2)) kWc"),
            Step(label: "Facteur d'orientation", formula: "f = table(orientation ; inclinaison)", substituted: "\(o.label), \(Fmt.n(tilt, 0))°", result: "f = \(Fmt.n(f, 2))"),
            Step(label: "Production annuelle", formula: "E = Pc × H opt × f × PR",
                 substituted: "E = \(Fmt.n(pc, 2)) × \(Fmt.n(z.h, 0)) × \(Fmt.n(f, 2)) × \(Fmt.n(pr, 2))", result: "E = \(Fmt.n(prod, 0)) kWh/an"),
        ]
        r.tables = [ResultTable(title: "Facteur d'orientation et d'inclinaison", headers: ["Orientation"] + pvTilts.map { Fmt.u($0, "°", 0) },
                                rows: pvOrient.map { [$0.label] + $0.f.map { Fmt.n($0, 2) } },
                                highlightRow: pvOrient.firstIndex { $0.id == o.id })]
        r.notes = ["Répartition mensuelle indicative : environ 70 % de la production d'avril à septembre."]
        return r
    }
}

// MARK: - Mât d'éclairage au vent

/// Catégories de terrain EC1-1-4 : z0 (m), zmin (m).
private let eclTerrains: [(id: String, label: String, z0: Double, zmin: Double)] = [
    ("0", "0 — mer, lac", 0.005, 1),
    ("II", "II — rase campagne", 0.05, 2),
    ("IIIa", "IIIa — campagne avec haies, bocage", 0.2, 5),
    ("IIIb", "IIIb — zone industrielle, urbaine dispersée", 0.5, 9),
    ("IV", "IV — zone urbaine dense", 1.0, 15),
]

/// Pression dynamique de pointe qp(z) en Pa, NF EN 1991-1-4 § 4.5 (c0 = 1, kI = 1).
private func eclQp(z: Double, vb: Double, z0: Double, zmin: Double) -> (qp: Double, vm: Double, iv: Double) {
    let ze = max(z, zmin)
    let kr = 0.19 * pow(z0 / 0.05, 0.07)
    let cr = kr * log(ze / z0)
    let vm = cr * vb
    let iv = 1 / log(ze / z0)
    return ((1 + 7 * iv) * 0.5 * 1.225 * vm * vm, vm, iv)
}

struct MatEclairage: Calculator {
    let id = "ecl.mat"
    let title = "Mât d'éclairage au vent"
    let category = Cat.eclairage
    let summary = "Vérification simplifiée d'un mât tubulaire en acier encastré en pied, soumis au vent sur le fût et la lanterne."
    let references = ["NF EN 40-3-1 et NF EN 40-3-3 (candélabres : charges et vérification)",
                      "NF EN 1991-1-4 et son Annexe nationale (vent : vb,0 par région, catégories de terrain)",
                      "NF EN 1993-1-1 (résistance des sections acier, γM0 = 1,0)"]
    let limits = ["Fût cylindrique de section constante (pour un mât conique, saisir le diamètre moyen et vérifier le pied séparément)",
                  "Pression de pointe calculée en tête et appliquée sur toute la hauteur (conservatif) ; cs·cd = 1",
                  "Pas de vérification dynamique (détachement tourbillonnaire), ni de la platine, des tiges d'ancrage et du massif",
                  "Flèche limitée à 4 % de la hauteur : critère indicatif, la classe de déformation EN 40-3-3 est à fixer au marché"]

    var fields: [Field] {[
        .number("h", "Hauteur du mât", unit: "m", 6, min: 1, step: 0.5, group: "Mât"),
        .number("d", "Diamètre extérieur du fût", unit: "mm", 114.3, min: 20, step: 1, group: "Mât"),
        .number("t", "Épaisseur du tube", unit: "mm", 4, min: 1, step: 0.5, group: "Mât"),
        .choice("acier", "Nuance d'acier", [Choice("235", "S235"), Choice("275", "S275"), Choice("355", "S355")], "235", group: "Mât"),
        .number("cfm", "Coefficient de force du fût cf", unit: "", 1.0, min: 0.5, max: 2, step: 0.05, group: "Mât", help: "0,7 à 1,2 pour un cylindre selon Reynolds"),
        .number("al", "Surface au vent de la lanterne", unit: "m²", 0.15, min: 0, step: 0.01, group: "Lanterne"),
        .number("cfl", "Coefficient de force de la lanterne", unit: "", 1.0, min: 0.3, max: 2, step: 0.05, group: "Lanterne"),
        .number("ml", "Masse de la lanterne et crosse", unit: "kg", 15, min: 0, step: 1, group: "Lanterne"),
        .choice("zone", "Région de vent", [Choice("1", "Région 1 — 22 m/s"), Choice("2", "Région 2 — 24 m/s"),
                                           Choice("3", "Région 3 — 26 m/s"), Choice("4", "Région 4 — 28 m/s")], "2", group: "Vent"),
        .choice("terrain", "Catégorie de terrain", eclTerrains.map { Choice($0.id, $0.label) }, "IIIa", group: "Vent"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let H = i.num("h"), D = i.num("d") / 1000, t = i.num("t") / 1000
        let fy = Double(i.str("acier")) ?? 235
        guard H > 0, D > 0, t > 0, 2 * t < D else { return .failure("Hauteur, diamètre et épaisseur doivent être positifs (épaisseur < rayon).") }
        let vents: [String: Double] = ["1": 22, "2": 24, "3": 26, "4": 28]
        let vb: Double = vents[i.str("zone")] ?? 24
        let ter = eclTerrains.first { $0.id == i.str("terrain") } ?? eclTerrains[2]
        let (qp, vm, iv) = eclQp(z: H, vb: vb, z0: ter.z0, zmin: ter.zmin)
        let Fl = i.num("cfl") * i.num("al") * qp          // N
        let wm = i.num("cfm") * D * qp                      // N/m
        let Fm = wm * H
        let Mser = Fl * H + wm * H * H / 2                 // N·m
        let Med = 1.5 * Mser
        let di = D - 2 * t
        let I = Double.pi * (pow(D, 4) - pow(di, 4)) / 64  // m⁴
        let W = I / (D / 2)
        let A = Double.pi * (D * D - di * di) / 4
        let masse = A * 7850 * H + i.num("ml")
        let Ned = 1.35 * masse * 9.81
        let sigma = Med / W / 1e6 + Ned / A / 1e6         // MPa
        let E = 210e9
        let fl = Fl * pow(H, 3) / (3 * E * I) + wm * pow(H, 4) / (8 * E * I)
        let flLim = 0.04 * H
        let classeOK = D / t <= 70 * pow(235 / fy, 1)  // classe 3 tube : d/t ≤ 90 ε² ; 70 ε² classe 2

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Taux de travail en pied", value: Fmt.n(sigma / fy * 100, 0), unit: "%", highlight: true),
            KeyResult(label: "Moment ELU en pied MEd", value: Fmt.n(Med / 1000, 2), unit: "kN·m"),
            KeyResult(label: "Contrainte σ", value: Fmt.n(sigma, 0), unit: "MPa"),
            KeyResult(label: "Flèche en tête (ELS)", value: Fmt.n(fl * 1000, 0), unit: "mm"),
            KeyResult(label: "Pression dynamique de pointe qp(h)", value: Fmt.n(qp, 0), unit: "Pa"),
            KeyResult(label: "Masse du mât équipé", value: Fmt.n(masse, 0), unit: "kg"),
        ]
        r.checks = [
            checkLE("Contrainte en pied σ ≤ fy / γM0", sigma, fy, unit: "MPa", decimals: 0, warnAbove: 0.9),
            checkLE("Flèche en tête (indicatif 4 % H)", fl * 1000, flLim * 1000, unit: "mm", decimals: 0),
            Check(label: "Élancement de paroi d/t (classe 1-2 : ≤ 70 ε²)", computed: Fmt.n(D / t, 1), limit: "≤ " + Fmt.n(70 * 235 / fy, 1),
                  status: classeOK ? .ok : .warning),
        ]
        r.steps = [
            Step(label: "Vitesse moyenne et turbulence en tête", formula: "vm = kr × ln(z/z0) × vb ; Iv = 1 / ln(z/z0)",
                 substituted: "z = \(Fmt.n(max(H, ter.zmin))) m, z0 = \(Fmt.n(ter.z0, 3)) m, vb = \(Fmt.n(vb, 0)) m/s",
                 result: "vm = \(Fmt.n(vm, 1)) m/s ; Iv = \(Fmt.n(iv, 3))"),
            Step(label: "Pression dynamique de pointe", formula: "qp = (1 + 7 Iv) × ½ ρ vm²",
                 substituted: "qp = (1 + 7 × \(Fmt.n(iv, 3))) × 0,5 × 1,225 × \(Fmt.n(vm, 1))²", result: "qp = \(Fmt.n(qp, 0)) Pa"),
            Step(label: "Efforts de vent", formula: "Fl = cf × Al × qp ; w = cf × D × qp",
                 substituted: "Fl = \(Fmt.n(i.num("cfl"))) × \(Fmt.n(i.num("al"))) × \(Fmt.n(qp, 0)) ; w = \(Fmt.n(i.num("cfm"))) × \(Fmt.n(D, 4)) × \(Fmt.n(qp, 0))",
                 result: "Fl = \(Fmt.n(Fl, 0)) N ; w = \(Fmt.n(wm, 1)) N/m (Ffût = \(Fmt.n(Fm, 0)) N)"),
            Step(label: "Moment ELU en pied", formula: "MEd = 1,5 × (Fl × H + w × H² / 2)",
                 substituted: "MEd = 1,5 × (\(Fmt.n(Fl, 0)) × \(Fmt.n(H)) + \(Fmt.n(wm, 1)) × \(Fmt.n(H))² / 2)", result: "MEd = \(Fmt.n(Med / 1000, 2)) kN·m"),
            Step(label: "Contrainte en pied", formula: "σ = MEd / Wel + NEd / A",
                 substituted: "Wel = \(Fmt.n(W * 1e6, 1)) cm³ ; A = \(Fmt.n(A * 1e4, 2)) cm² ; NEd = \(Fmt.n(Ned / 1000, 2)) kN",
                 result: "σ = \(Fmt.n(sigma, 0)) MPa"),
            Step(label: "Flèche en tête", formula: "f = Fl H³ / (3 E I) + w H⁴ / (8 E I)",
                 substituted: "I = \(Fmt.n(I * 1e8, 1)) cm⁴", result: "f = \(Fmt.n(fl * 1000, 0)) mm"),
        ]
        r.notes = ["Moment de service à reprendre par la platine et le massif : \(Fmt.n(Mser / 1000, 2)) kN·m (ELU : \(Fmt.n(Med / 1000, 2)) kN·m)."]
        return r
    }
}
