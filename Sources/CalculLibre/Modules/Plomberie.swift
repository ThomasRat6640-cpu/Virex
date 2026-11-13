import Foundation

enum PlomberieModules {
    static let all: [any Calculator] = [
        AlimentationEau(),
        BouclageECS(),
        EvacuationEU(),
        VentilationChute(),
        EauxPluviales(),
        PerteChargeTroncon(),
        PenteEvacuation(),
        PertesSingulieres(),
        CuveEauPluie(),
        SurpresseurCollectif(),
        PompeRelevage(),
        ProductionECS(),
        Adoucisseur(),
    ]
}

// MARK: - Données communes

/// Diamètres intérieurs usuels (mm) par matériau.
/// Cuivre : NF EN 1057 (ø ext × ép.) ; PER : NF EN ISO 15875 ; multicouche : NF EN ISO 21003.
private struct Tube { let label: String; let di: Double }

private let tubesCuivre: [Tube] = [
    Tube(label: "12 × 1", di: 10), Tube(label: "14 × 1", di: 12), Tube(label: "16 × 1", di: 14),
    Tube(label: "18 × 1", di: 16), Tube(label: "22 × 1", di: 20), Tube(label: "28 × 1", di: 26),
    Tube(label: "35 × 1,2", di: 32.6), Tube(label: "42 × 1,5", di: 39), Tube(label: "54 × 2", di: 50),
]
private let tubesPER: [Tube] = [
    Tube(label: "12 × 1,1", di: 9.8), Tube(label: "16 × 1,5", di: 13), Tube(label: "20 × 1,9", di: 16.2),
    Tube(label: "25 × 2,3", di: 20.4), Tube(label: "32 × 2,9", di: 26.2),
]
private let tubesMulti: [Tube] = [
    Tube(label: "14 × 2", di: 10), Tube(label: "16 × 2", di: 12), Tube(label: "20 × 2", di: 16),
    Tube(label: "26 × 3", di: 20), Tube(label: "32 × 3", di: 26), Tube(label: "40 × 3,5", di: 33),
    Tube(label: "50 × 4", di: 42), Tube(label: "63 × 4,5", di: 54),
]
private func serie(_ materiau: String) -> [Tube] {
    switch materiau {
    case "per": return tubesPER
    case "multi": return tubesMulti
    default: return tubesCuivre
    }
}
private let champMateriau = Field.choice("materiau", "Matériau du tube", [
    Choice("cuivre", "Cuivre (NF EN 1057)"),
    Choice("per", "PER (NF EN ISO 15875)"),
    Choice("multi", "Multicouche (NF EN ISO 21003)")], "cuivre", group: "Réseau")

/// Rugosité absolue usuelle (m) : tubes lisses neufs.
private let rugositeLisse = 0.01e-3

/// Coefficient de frottement de Darcy par Colebrook-White (itération de point fixe).
private func darcyF(re: Double, relRough: Double) -> Double {
    if re <= 0 { return 0 }
    if re < 2300 { return 64 / re }
    var f = 0.02
    for _ in 0..<60 {
        let rhs = -2 * log10(relRough / 3.7 + 2.51 / (re * f.squareRoot()))
        guard rhs.isFinite, rhs != 0 else { break }
        let fn = 1 / (rhs * rhs)
        if abs(fn - f) < 1e-10 { f = fn; break }
        f = fn
    }
    return f
}

/// Hydraulique d'un tronçon en charge. q en m³/s, diamètre intérieur en mm.
/// Retourne vitesse (m/s), Reynolds, f et perte de charge linéique en mCE/m.
private func enCharge(q: Double, diMm: Double, k: Double = rugositeLisse, nu: Double = 1.3e-6)
-> (v: Double, re: Double, f: Double, j: Double) {
    let d = diMm / 1000
    guard d > 0 else { return (0, 0, 0, 0) }
    let a = Double.pi * d * d / 4
    let v = q / a
    let re = abs(v) * d / nu
    let f = darcyF(re: re, relRough: k / d)
    let j = f * v * v / (2 * 9.81 * d)   // mCE par mètre
    return (v, re, f, j)
}

/// Formule de Flamant : J (mCE/m) = 4 b V^1,75 / D^1,25 (V en m/s, D en m).
/// b = 0,000140 cuivre/PVC lisse, 0,000185 plomb, 0,000230 acier/fonte.
private func flamant(v: Double, diMm: Double, b: Double) -> Double {
    let d = diMm / 1000
    guard d > 0, v > 0 else { return 0 }
    return 4 * b * pow(v, 1.75) / pow(d, 1.25)
}

/// Capacité maximale d'une chute (L/s), NF EN 12056-2 tableau 11 (système I, raccordements en T à 87,5°),
/// ventilation primaire seule / avec ventilation secondaire. Clé : ø extérieur PVC (NF EN 1329).
/// Correspondance DN par le diamètre intérieur minimal (tableau 1).
private let chutesEN: [(ext: Double, dn: String, primaire: Double, secondaire: Double)] = [
    (63, "DN 60", 0.5, 0.7), (75, "DN 70", 1.5, 2.0), (90, "DN 80", 2.0, 2.6),
    (100, "DN 100", 4.0, 5.6), (110, "DN 100", 4.0, 5.6), (125, "DN 125", 5.8, 7.6),
    (160, "DN 150", 9.5, 12.4), (200, "DN 200", 16.0, 21.0),
]
private func capaciteChute(extMm: Double, secondaire: Bool) -> Double {
    guard let c = chutesEN.last(where: { $0.ext <= extMm + 0.1 }) else { return 0 }
    return secondaire ? c.secondaire : c.primaire
}
private func dnEN(extMm: Double) -> String { chutesEN.last(where: { $0.ext <= extMm + 0.1 })?.dn ?? "—" }

// MARK: - 1. Alimentation en eau froide / chaude

struct AlimentationEau: Calculator {
    let id = "plomb.alimentation"
    let title = "Alimentation eau froide / eau chaude"
    let category = Cat.plomberie
    let summary = "Débit probable d'une antenne ou d'une colonne par les débits de base et le coefficient de simultanéité du DTU 60.11, puis diamètre et perte de charge."
    let references = ["NF DTU 60.11 P1-1 (2013) § 4 — débits de base des appareils et coefficient de simultanéité",
                      "NF DTU 60.11 P1-1 § 5 — vitesses admissibles et calcul des diamètres",
                      "NF EN 806-3 (méthode simplifiée de dimensionnement)",
                      "Colebrook-White pour la perte de charge linéique"]
    let limits = ["Coefficient y = 0,8/√(x−1) : formule du DTU, valable pour les appareils d'usage domestique ; le DTU prévoit une majoration pour les petites installations (moins de 5 appareils) et un traitement à part des robinets de chasse et appareils à usage simultané (collectivités, douches collectives).",
                  "Le débit probable est borné au débit de base le plus élevé de l'antenne (jamais moins qu'un appareil seul).",
                  "Pertes de charge singulières prises en compte par un pourcentage forfaitaire.",
                  "Eau à 10 °C (ν = 1,3·10⁻⁶ m²/s), tubes lisses neufs (k = 0,01 mm)."]

    // Débits minimaux de base, NF DTU 60.11 P1-1 tableau 1 (L/s)
    private static let appareils: [(id: String, label: String, qEF: Double, qECS: Double)] = [
        ("evier",      "Évier",                         0.20, 0.20),
        ("lavabo",     "Lavabo",                        0.20, 0.20),
        ("lavemains",  "Lave-mains",                    0.10, 0.10),
        ("douche",     "Douche",                        0.20, 0.20),
        ("baignoire",  "Baignoire",                     0.33, 0.33),
        ("bidet",      "Bidet",                         0.20, 0.20),
        ("wc",         "WC avec réservoir",             0.12, 0.00),
        ("lavelinge",  "Lave-linge",                    0.20, 0.00),
        ("lavevais",   "Lave-vaisselle",                0.10, 0.00),
        ("urinoir",    "Urinoir avec réservoir",        0.15, 0.00),
        ("puisage",    "Robinet de puisage 1/2\"",      0.33, 0.00),
        ("posteeau",   "Poste d'eau / bac à laver",     0.33, 0.33),
    ]

    var fields: [Field] {
        var f: [Field] = [
            .choice("reseau", "Réseau calculé", [
                Choice("ef", "Eau froide (tous appareils)"),
                Choice("ecs", "Eau chaude sanitaire seule")], "ef", group: "Réseau"),
        ]
        for a in Self.appareils {
            f.append(.number("n_" + a.id, a.label, unit: "u", a.id == "evier" || a.id == "lavabo" || a.id == "douche" || a.id == "wc" ? 1 : 0,
                             min: 0, max: 200, step: 1, group: "Appareils desservis",
                             help: "Débit de base DTU : \(Fmt.n(a.qEF, 2)) L/s en EF" + (a.qECS > 0 ? ", \(Fmt.n(a.qECS, 2)) L/s en ECS" : " (pas d'ECS)")))
        }
        f += [
            champMateriau,
            .number("vmax", "Vitesse maximale admise", unit: "m/s", 1.5, min: 0.3, max: 4, step: 0.1, group: "Réseau",
                    help: "DTU 60.11 : 2 m/s en général, 1,5 m/s conseillé dans les logements et parties habitées"),
            .number("longueur", "Longueur du tronçon", unit: "m", 20, min: 0, step: 1, group: "Perte de charge"),
            .number("singulier", "Majoration pour singularités", unit: "%", 20, min: 0, max: 100, step: 5, group: "Perte de charge"),
            .number("pdispo", "Pression disponible à l'origine", unit: "bar", 3, min: 0, step: 0.1, group: "Perte de charge"),
            .number("hgeo", "Hauteur géométrique à desservir", unit: "m", 3, min: -50, step: 0.5, group: "Perte de charge"),
            .number("pres", "Pression résiduelle exigée au robinet", unit: "bar", 1, min: 0, step: 0.1, group: "Perte de charge",
                    help: "1 bar usuel ; vérifier la notice de l'appareil le plus défavorisé"),
        ]
        return f
    }

    func compute(_ i: Inputs) -> CalcResult {
        let ecs = i.str("reseau") == "ecs"
        var x = 0.0, qTotal = 0.0, qMax = 0.0
        var rows: [[String]] = []
        for a in Self.appareils {
            let n = (i.num("n_" + a.id)).rounded()
            let qu = ecs ? a.qECS : a.qEF
            guard n > 0, qu > 0 else { continue }
            x += n
            qTotal += n * qu
            qMax = max(qMax, qu)
            rows.append([a.label, Fmt.n(n, 0), Fmt.u(qu, "L/s", 2), Fmt.u(n * qu, "L/s", 2)])
        }
        guard x > 0, qTotal > 0 else { return .failure("Aucun appareil saisi pour ce réseau : indiquer au moins un appareil ayant un débit de base.") }

        let y = x >= 2 ? min(1, 0.8 / (x - 1).squareRoot()) : 1
        let qProb = max(qTotal * y, qMax)
        let q = qProb / 1000                       // m³/s
        let vmax = i.num("vmax")
        guard vmax > 0 else { return .failure("La vitesse maximale doit être positive.") }
        let dMin = 1000 * (4 * q / (Double.pi * vmax)).squareRoot()

        let tubes = serie(i.str("materiau"))
        guard let choisi = tubes.first(where: { $0.di >= dMin }) else {
            return .failure("Débit trop élevé pour la série \(i.choiceLabel("materiau")) : prévoir un tube de diamètre supérieur ou fractionner l'antenne.")
        }
        let h = enCharge(q: q, diMm: choisi.di)
        let L = i.num("longueur")
        let maj = 1 + i.num("singulier") / 100
        let dpLin = h.j * L
        let dpTot = dpLin * maj
        let pdispo = i.num("pdispo"), hgeo = i.num("hgeo"), pres = i.num("pres")
        // 1 bar = 10,2 mCE
        let dispoRestant = pdispo * 10.2 - hgeo - pres * 10.2

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Diamètre retenu", value: choisi.label + " (int. \(Fmt.n(choisi.di, 1)) mm)", highlight: true),
            KeyResult(label: "Débit probable", value: Fmt.n(qProb, 2), unit: "L/s"),
            KeyResult(label: "Débit probable", value: Fmt.n(qProb * 3600, 0), unit: "L/h"),
            KeyResult(label: "Coefficient de simultanéité y", value: Fmt.n(y, 3)),
            KeyResult(label: "Vitesse dans le tube", value: Fmt.n(h.v, 2), unit: "m/s"),
            KeyResult(label: "Perte de charge du tronçon", value: Fmt.n(dpTot, 2), unit: "mCE"),
            KeyResult(label: "Diamètre intérieur mini théorique", value: Fmt.n(dMin, 1), unit: "mm"),
        ]
        r.checks = [
            checkLE("Vitesse ≤ vitesse admise saisie", h.v, vmax, unit: "m/s", decimals: 2),
            Check(label: "Vitesse ≤ 2 m/s (DTU 60.11 P1-1)", computed: Fmt.u(h.v, "m/s", 2), limit: "≤ 2 m/s",
                  status: h.v <= 2 ? .ok : .fail),
            Check(label: "Vitesse ≤ 1,5 m/s (conseillé en logement, bruit)", computed: Fmt.u(h.v, "m/s", 2), limit: "≤ 1,5 m/s",
                  status: h.v <= 1.5 ? .ok : .warning),
            checkLE("Perte de charge ≤ pression utile disponible", dpTot, max(dispoRestant, 0), unit: "mCE", decimals: 2, warnAbove: 0.85),
        ]
        r.steps = [
            Step(label: "Débit total des appareils", formula: "ΣQb = Σ (n × débit de base)",
                 substituted: "x = \(Fmt.n(x, 0)) appareils",
                 result: "ΣQb = \(Fmt.n(qTotal, 2)) L/s"),
            Step(label: "Coefficient de simultanéité (DTU 60.11 P1-1)", formula: "y = 0,8 / √(x − 1)",
                 substituted: "y = 0,8 / √(\(Fmt.n(x, 0)) − 1)",
                 result: "y = \(Fmt.n(y, 3))"),
            Step(label: "Débit probable", formula: "Qp = ΣQb × y  (minoré au débit d'un appareil seul)",
                 substituted: "Qp = \(Fmt.n(qTotal, 2)) × \(Fmt.n(y, 3))",
                 result: "Qp = \(Fmt.n(qProb, 2)) L/s = \(Fmt.n(qProb * 3600, 0)) L/h"),
            Step(label: "Diamètre intérieur mini", formula: "D = √(4 Qp / (π × Vmax))",
                 substituted: "D = √(4 × \(Fmt.n(qProb / 1000, 5)) / (π × \(Fmt.n(vmax, 2))))",
                 result: "D ≥ \(Fmt.n(dMin, 1)) mm → \(choisi.label)"),
            Step(label: "Perte de charge linéique (Colebrook-White)", formula: "j = f × V² / (2 g D)",
                 substituted: "Re = \(Fmt.n(h.re, 0)) ; f = \(Fmt.n(h.f, 4)) ; V = \(Fmt.n(h.v, 2)) m/s",
                 result: "j = \(Fmt.n(h.j * 1000, 1)) mmCE/m"),
            Step(label: "Perte de charge du tronçon", formula: "ΔP = j × L × (1 + majoration singularités)",
                 substituted: "ΔP = \(Fmt.n(h.j * 1000, 1)) × \(Fmt.n(L, 1)) / 1000 × \(Fmt.n(maj, 2))",
                 result: "ΔP = \(Fmt.n(dpTot, 2)) mCE = \(Fmt.n(dpTot / 10.2, 3)) bar"),
            Step(label: "Pression utile disponible", formula: "Pu = Pdispo − Hgéo − Prés",
                 substituted: "Pu = \(Fmt.n(pdispo * 10.2, 1)) − \(Fmt.n(hgeo, 1)) − \(Fmt.n(pres * 10.2, 1))",
                 result: "Pu = \(Fmt.n(dispoRestant, 2)) mCE"),
        ]
        rows.append(["Total", Fmt.n(x, 0), "—", Fmt.u(qTotal, "L/s", 2)])
        r.tables = [ResultTable(title: "Appareils desservis (débits de base DTU 60.11 P1-1)",
                                headers: ["Appareil", "Nombre", "Débit de base", "Débit cumulé"], rows: rows,
                                highlightRow: rows.count - 1)]
        var cand: [[String]] = []
        var hl: Int?
        for (k, t) in tubes.enumerated() {
            let hh = enCharge(q: q, diMm: t.di)
            if t.di == choisi.di { hl = k }
            cand.append([t.label, Fmt.n(t.di, 1), Fmt.n(hh.v, 2), Fmt.n(hh.j * 1000, 1),
                         hh.v <= vmax ? "OK" : "Vitesse excessive"])
        }
        r.tables.append(ResultTable(title: "Série \(i.choiceLabel("materiau")) au débit probable",
                                    headers: ["Tube", "ø int. (mm)", "V (m/s)", "j (mmCE/m)", "Statut"],
                                    rows: cand, highlightRow: hl))
        if x < 5 {
            r.notes.append("Moins de 5 appareils : la formule de simultanéité devient très pénalisante, le DTU 60.11 P1-1 admet de majorer y (jusqu'à y = 1 pour 2 appareils fortement sollicités). Vérifier avec le débit cumulé brut de \(Fmt.n(qTotal, 2)) L/s.")
        }
        if dispoRestant <= 0 {
            r.notes.append("La pression disponible ne couvre pas la hauteur géométrique et la pression résiduelle : un surpresseur est nécessaire (voir « Surpresseur collectif »).")
        }
        r.notes.append("Diamètres minimaux d'alimentation du DTU 60.11 P1-1 à respecter en complément : 10/12 mm pour un lavabo, lave-mains, WC, bidet, lave-linge ou lave-vaisselle ; 12/14 mm pour un évier, une douche ou une baignoire ; 20 mm pour une colonne de logement.")
        return r
    }
}

// MARK: - 2. Bouclage ECS

struct BouclageECS: Calculator {
    let id = "plomb.bouclage-ecs"
    let title = "Bouclage ECS (maintien en température)"
    let category = Cat.plomberie
    let summary = "Débit de bouclage d'une boucle d'eau chaude sanitaire d'après les pertes thermiques linéiques, le ΔT admis, puis HMT et puissance du circulateur."
    let references = ["NF DTU 60.11 P1-1 (2013) § 5.3 — réseaux bouclés d'eau chaude sanitaire",
                      "Arrêté du 30 novembre 2005 — ECS ≥ 50 °C aux points de puisage, ≥ 55 °C en tout point de la boucle",
                      "Guide technique CSTB — maîtrise du risque légionelles dans les réseaux d'ECS",
                      "NF EN 806-2 (conception des réseaux d'eau destinée à la consommation humaine)"]
    let limits = ["Les pertes linéiques sont à saisir : 10 à 15 W/m pour une canalisation calorifugée (≈ 20 mm d'isolant), 25 à 40 W/m non calorifugée.",
                  "Calcul en régime permanent, sans tenir compte des puisages.",
                  "La perte de charge de la boucle est estimée par Colebrook-White sur la longueur totale aller + retour, majorée des singularités."]

    var fields: [Field] {[
        .number("laller", "Longueur aller (départ)", unit: "m", 60, min: 0.1, step: 1, group: "Boucle"),
        .number("lretour", "Longueur retour", unit: "m", 60, min: 0, step: 1, group: "Boucle"),
        .number("pertelin", "Pertes thermiques linéiques", unit: "W/m", 12, min: 1, max: 100, step: 1, group: "Boucle",
                help: "Canalisation calorifugée : 10 à 15 W/m"),
        .number("dt", "Écart de température admis ΔT", unit: "K", 5, min: 1, max: 15, step: 0.5, group: "Boucle",
                help: "DTU : ΔT ≤ 5 K entre le départ et le retour de boucle"),
        .number("tdepart", "Température de départ", unit: "°C", 60, min: 40, max: 90, step: 1, group: "Boucle"),
        champMateriau,
        .number("vmaxb", "Vitesse maximale en boucle", unit: "m/s", 0.5, min: 0.1, max: 2, step: 0.1, group: "Retour de boucle",
                help: "0,2 à 0,5 m/s usuel au retour de boucle (érosion-corrosion du cuivre)"),
        .number("singulier", "Majoration pour singularités", unit: "%", 30, min: 0, max: 150, step: 5, group: "Retour de boucle"),
        .number("rendement", "Rendement du circulateur", unit: "%", 35, min: 5, max: 90, step: 5, group: "Retour de boucle"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let L = i.num("laller") + i.num("lretour")
        let p = i.num("pertelin")
        let dt = i.num("dt")
        guard L > 0, p > 0, dt > 0 else { return .failure("Longueurs, pertes linéiques et ΔT doivent être positifs.") }
        let P = p * L                                   // W
        // Q (L/h) = 0,86 × P(W) / ΔT(K)   (ρ c = 1,163 Wh/(L·K))
        let qLh = P / (1.163 * dt)
        let q = qLh / 3.6e6                             // m³/s
        let vmax = i.num("vmaxb")
        let dMin = 1000 * (4 * q / (Double.pi * vmax)).squareRoot()
        let tubes = serie(i.str("materiau"))
        guard let t = tubes.first(where: { $0.di >= dMin }) else {
            return .failure("Débit de bouclage trop élevé pour la série choisie : scinder la boucle.")
        }
        let h = enCharge(q: q, diMm: t.di, nu: 0.47e-6)  // eau à 60 °C
        let maj = 1 + i.num("singulier") / 100
        let hmt = h.j * L * maj
        let eta = i.num("rendement") / 100
        let pElec = 1000 * 9.81 * q * hmt / max(eta, 0.01)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Débit de bouclage", value: Fmt.n(qLh, 0), unit: "L/h", highlight: true),
            KeyResult(label: "Débit de bouclage", value: Fmt.n(qLh / 3600, 3), unit: "L/s"),
            KeyResult(label: "Pertes thermiques de la boucle", value: Fmt.n(P, 0), unit: "W"),
            KeyResult(label: "Diamètre du retour de boucle", value: t.label + " (int. \(Fmt.n(t.di, 1)) mm)"),
            KeyResult(label: "Vitesse au retour", value: Fmt.n(h.v, 2), unit: "m/s"),
            KeyResult(label: "HMT du circulateur", value: Fmt.n(hmt, 2), unit: "mCE"),
            KeyResult(label: "Puissance absorbée estimée", value: Fmt.n(pElec, 0), unit: "W"),
            KeyResult(label: "Énergie perdue par la boucle", value: Fmt.n(P * 8760 / 1000, 0), unit: "kWh/an"),
        ]
        r.checks = [
            checkLE("Écart départ / retour ΔT", dt, 5, unit: "K", decimals: 1),
            checkGE("Température de départ (arrêté du 30/11/2005)", i.num("tdepart"), 55, unit: "°C", decimals: 0),
            checkGE("Température mini en boucle (départ − ΔT)", i.num("tdepart") - dt, 50, unit: "°C", decimals: 0),
            checkLE("Vitesse au retour de boucle", h.v, vmax, unit: "m/s", decimals: 2, warnAbove: 0.9),
        ]
        r.steps = [
            Step(label: "Pertes thermiques de la boucle", formula: "P = pertes linéiques × longueur totale (aller + retour)",
                 substituted: "P = \(Fmt.n(p, 0)) × \(Fmt.n(L, 1))",
                 result: "P = \(Fmt.n(P, 0)) W"),
            Step(label: "Débit de bouclage", formula: "Qb = P / (ρ·c × ΔT) = 0,86 × P / ΔT   (L/h)",
                 substituted: "Qb = 0,86 × \(Fmt.n(P, 0)) / \(Fmt.n(dt, 1))",
                 result: "Qb = \(Fmt.n(qLh, 0)) L/h"),
            Step(label: "Diamètre du retour", formula: "D = √(4 Qb / (π Vmax))",
                 substituted: "D = √(4 × \(Fmt.n(q, 6)) / (π × \(Fmt.n(vmax, 2))))",
                 result: "D ≥ \(Fmt.n(dMin, 1)) mm → \(t.label)"),
            Step(label: "HMT du circulateur", formula: "HMT = j × L × (1 + singularités)",
                 substituted: "HMT = \(Fmt.n(h.j * 1000, 1)) mmCE/m × \(Fmt.n(L, 1)) m × \(Fmt.n(maj, 2))",
                 result: "HMT = \(Fmt.n(hmt, 2)) mCE"),
            Step(label: "Puissance hydraulique / absorbée", formula: "Pélec = ρ g Q HMT / η",
                 substituted: "Pélec = 1000 × 9,81 × \(Fmt.n(q, 6)) × \(Fmt.n(hmt, 2)) / \(Fmt.n(eta, 2))",
                 result: "Pélec ≈ \(Fmt.n(pElec, 0)) W"),
        ]
        var rows: [[String]] = []
        var hl: Int?
        for (k, tt) in tubes.enumerated() {
            let hh = enCharge(q: q, diMm: tt.di, nu: 0.47e-6)
            if tt.di == t.di { hl = k }
            rows.append([tt.label, Fmt.n(tt.di, 1), Fmt.n(hh.v, 2), Fmt.n(hh.j * 1000, 1)])
        }
        r.tables = [ResultTable(title: "Retour de boucle — série \(i.choiceLabel("materiau"))",
                                headers: ["Tube", "ø int. (mm)", "V (m/s)", "j (mmCE/m)"], rows: rows, highlightRow: hl)]
        r.notes = [
            "Le calorifugeage de l'aller et du retour est la première économie : passer de 25 à 12 W/m divise par deux le débit de bouclage et les pertes annuelles.",
            "Équilibrer chaque colonne par un organe de réglage (vanne d'équilibrage ou té de réglage) : sans équilibrage le ΔT de 5 K n'est pas tenu sur les colonnes éloignées.",
            "Les antennes terminales non bouclées sont limitées à 3 L de volume entre la boucle et le point de puisage (risque légionelles).",
        ]
        return r
    }
}

// MARK: - 3. Évacuation des eaux usées

struct EvacuationEU: Calculator {
    let id = "plomb.evacuation-eu"
    let title = "Évacuation eaux usées — diamètres et collecteur"
    let category = Cat.plomberie
    let summary = "Diamètres minimaux par appareil, débit d'eaux usées probable et choix du DN de chute et de collecteur selon le taux de remplissage et la pente."
    let references = ["NF DTU 60.11 P2 (2013) — évacuation des eaux usées et des eaux vannes : diamètres minimaux par appareil",
                      "NF EN 12056-2 — débits d'eaux usées : Qww = K √ΣDU",
                      "Manning-Strickler pour l'écoulement à surface libre du collecteur"]
    let limits = ["Le débit probable est calculé avec la méthode NF EN 12056-2 (K = 0,5 habitat, 0,7 collectif/hôtel, 1,0 usage intensif).",
                  "Collecteur dimensionné par Manning-Strickler (K = 100 m^(1/3)/s pour PVC et fonte lisse) au taux de remplissage choisi (h/D = 0,5 usuel, 0,7 maxi).",
                  "Chute : capacités maximales du tableau 11 de la NF EN 12056-2 (système I, culottes à 87,5°) ; correspondance ø PVC → DN par le diamètre intérieur minimal.",
                  "Ne traite pas les siphons, hauteurs de garde d'eau ni les postes de relevage (voir « Pompe de relevage »)."]

    // NF DTU 60.11 P2 : diamètres intérieurs minimaux des raccordements d'appareils (mm)
    // DU : charges d'évacuation NF EN 12056-2 tableau 2 (système I, L/s)
    private static let appareils: [(id: String, label: String, dnMin: Double, du: Double)] = [
        ("lavabo",    "Lavabo / lave-mains",        30, 0.5),
        ("bidet",     "Bidet",                      30, 0.5),
        ("douche",    "Douche",                     40, 0.6),
        ("baignoire", "Baignoire",                  33, 0.8),
        ("evier",     "Évier (1 ou 2 bacs)",        33, 0.8),
        ("lavelinge", "Lave-linge",                 33, 0.8),
        ("lavevais",  "Lave-vaisselle",             33, 0.8),
        ("urinoir",   "Urinoir avec réservoir",     33, 0.5),
        ("siphon",    "Siphon de sol DN 50",        40, 0.8),
        ("wc",        "WC avec réservoir (6 L)",    80, 2.0),
    ]

    // DN courants (PVC NF EN 1329/1401) : ø ext ; ø int approché
    private static let dnEvac: [(ext: Double, int: Double)] = [
        (32, 29), (40, 36), (50, 46), (63, 58), (75, 69), (90, 84), (100, 96), (110, 103), (125, 118), (160, 152), (200, 190),
    ]

    var fields: [Field] {
        var f: [Field] = []
        for a in Self.appareils {
            let def: Double = (a.id == "wc" || a.id == "evier" || a.id == "lavabo" || a.id == "douche") ? 1 : 0
            f.append(.number("n_" + a.id, a.label, unit: "u", def, min: 0, max: 500, step: 1, group: "Appareils raccordés",
                             help: "ø mini DTU : \(Fmt.n(a.dnMin, 0)) mm — charge DU : \(Fmt.n(a.du, 1)) L/s"))
        }
        f += [
            .choice("usage", "Fréquence d'usage (K, NF EN 12056-2)", [
                Choice("k05", "Logement, bureau — K = 0,5"),
                Choice("k07", "Hôtel, hôpital, restaurant — K = 0,7"),
                Choice("k10", "Usage intensif (vestiaires, douches collectives) — K = 1,0")], "k05", group: "Hypothèses"),
            .number("pente", "Pente du collecteur", unit: "%", 2, min: 0.2, max: 10, step: 0.1, group: "Collecteur"),
            .number("remplissage", "Taux de remplissage h/D visé", unit: "", 0.5, min: 0.2, max: 0.8, step: 0.05, group: "Collecteur"),
            .number("strickler", "Coefficient de Strickler K", unit: "m^(1/3)/s", 100, min: 50, max: 120, step: 5, group: "Collecteur",
                    help: "100 pour PVC, PP et fonte lisse ; 70 à 80 pour grès ou béton"),
        ]
        return f
    }

    /// Débit à surface libre (Manning-Strickler) d'une conduite circulaire partiellement remplie.
    /// Retourne (débit L/s, vitesse m/s).
    static func manning(diMm: Double, pentePct: Double, hSurD: Double, ks: Double) -> (q: Double, v: Double) {
        let d = diMm / 1000
        let p = pentePct / 100
        let f = min(max(hSurD, 0.01), 0.99)
        guard d > 0, p > 0 else { return (0, 0) }
        let theta = 2 * acos(1 - 2 * f)                       // angle mouillé (rad)
        let a = d * d / 8 * (theta - sin(theta))              // section mouillée
        let pm = d * theta / 2                                // périmètre mouillé
        guard a > 0, pm > 0 else { return (0, 0) }
        let rh = a / pm
        let v = ks * pow(rh, 2.0 / 3.0) * p.squareRoot()
        return (v * a * 1000, v)
    }


    func compute(_ i: Inputs) -> CalcResult {
        let K: Double = i.str("usage") == "k10" ? 1.0 : (i.str("usage") == "k07" ? 0.7 : 0.5)
        var sumDU = 0.0, dnAppareilMax = 0.0, nTot = 0.0
        var rows: [[String]] = []
        for a in Self.appareils {
            let n = i.num("n_" + a.id).rounded()
            guard n > 0 else { continue }
            sumDU += n * a.du
            nTot += n
            dnAppareilMax = max(dnAppareilMax, a.dnMin)
            rows.append([a.label, Fmt.n(n, 0), Fmt.u(a.dnMin, "mm", 0), Fmt.u(a.du, "L/s", 1), Fmt.u(n * a.du, "L/s", 1)])
        }
        guard sumDU > 0 else { return .failure("Aucun appareil saisi : indiquer au moins un appareil raccordé.") }

        let qww = K * sumDU.squareRoot()
        // Débit retenu : au moins le DU du plus gros appareil (un WC seul fait 2 L/s)
        let duMax = Self.appareils.filter { i.num("n_" + $0.id) >= 1 }.map(\.du).max() ?? 0
        let q = max(qww, duMax)

        let pente = i.num("pente"), f = i.num("remplissage"), ks = i.num("strickler")
        // Choix du collecteur (DTU 60.11 P2 : ø 100 mini dès qu'un WC est raccordé)
        let wc = i.num("n_wc") >= 1
        func okMin(_ dn: (ext: Double, int: Double)) -> Bool { dn.int >= dnAppareilMax && (!wc || dn.ext >= 100) }
        var collecteur: (ext: Double, int: Double)?
        var vColl = 0.0, qColl = 0.0
        var rowsColl: [[String]] = []
        var hlColl: Int?
        for (k, dn) in Self.dnEvac.enumerated() {
            let m = Self.manning(diMm: dn.int, pentePct: pente, hSurD: f, ks: ks)
            if collecteur == nil, m.q >= q, okMin(dn) {
                collecteur = dn; vColl = m.v; qColl = m.q; hlColl = k
            }
            rowsColl.append([Fmt.n(dn.ext, 0), Fmt.n(dn.int, 0), Fmt.n(m.q, 2), Fmt.n(m.v, 2),
                             m.q >= q && okMin(dn) ? "Convient" : "Insuffisant"])
        }
        guard let coll = collecteur else {
            return .failure("Aucun DN jusqu'à 200 mm ne passe ce débit à cette pente : augmenter la pente ou dédoubler le collecteur.")
        }
        // Chute : ø 100 mini si WC, capacité NF EN 12056-2
        var chuteDN: (ext: Double, int: Double)?
        var qChute = 0.0
        var rowsChute: [[String]] = []
        var hlChute: Int?
        for dn in Self.dnEvac where dn.ext >= 63 {
            let cap = capaciteChute(extMm: dn.ext, secondaire: false)
            let okDN = wc ? dn.ext >= 100 : dn.int >= dnAppareilMax
            if chuteDN == nil, cap >= q, okDN { chuteDN = dn; qChute = cap; hlChute = rowsChute.count }
            rowsChute.append([Fmt.n(dn.ext, 0), Fmt.n(dn.int, 0), dnEN(extMm: dn.ext), Fmt.n(cap, 1),
                              cap >= q && okDN ? "Convient" : "Insuffisant"])
        }
        guard let ch = chuteDN else { return .failure("Aucune chute jusqu'à DN 200 ne passe ce débit.") }

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Collecteur retenu", value: "DN \(Fmt.n(coll.ext, 0)) (int. \(Fmt.n(coll.int, 0)) mm)", highlight: true),
            KeyResult(label: "Chute retenue", value: "DN \(Fmt.n(ch.ext, 0))"),
            KeyResult(label: "Débit d'eaux usées probable Qww", value: Fmt.n(q, 2), unit: "L/s"),
            KeyResult(label: "Somme des charges ΣDU", value: Fmt.n(sumDU, 1), unit: "L/s"),
            KeyResult(label: "Capacité du collecteur à h/D = \(Fmt.n(f, 2))", value: Fmt.n(qColl, 2), unit: "L/s"),
            KeyResult(label: "Vitesse d'auto-curage dans le collecteur", value: Fmt.n(vColl, 2), unit: "m/s"),
            KeyResult(label: "Capacité de la chute (ventilation primaire)", value: Fmt.n(qChute, 2), unit: "L/s"),
            KeyResult(label: "ø mini imposé par les appareils", value: Fmt.n(dnAppareilMax, 0), unit: "mm"),
        ]
        r.checks = [
            checkGE("Capacité du collecteur ≥ débit probable", qColl, q, unit: "L/s", decimals: 2),
            checkGE("Vitesse ≥ 0,7 m/s (auto-curage)", vColl, 0.7, unit: "m/s", decimals: 2),
            checkLE("Vitesse ≤ 4 m/s (érosion, bruit)", vColl, 4, unit: "m/s", decimals: 2),
            Check(label: "Pente du collecteur (DTU 60.11 P2 : 1 à 3 %)", computed: Fmt.pct(pente),
                  limit: "1 % ≤ p ≤ 3 %", status: pente >= 1 && pente <= 3 ? .ok : (pente >= 0.5 && pente <= 5 ? .warning : .fail)),
            checkGE("Capacité de la chute ≥ débit probable", qChute, q, unit: "L/s", decimals: 2),
        ]
        r.steps = [
            Step(label: "Somme des charges d'évacuation", formula: "ΣDU = Σ (n × DU appareil)",
                 substituted: "\(Fmt.n(nTot, 0)) appareils",
                 result: "ΣDU = \(Fmt.n(sumDU, 1)) L/s"),
            Step(label: "Débit probable (NF EN 12056-2)", formula: "Qww = K × √ΣDU",
                 substituted: "Qww = \(Fmt.n(K, 1)) × √\(Fmt.n(sumDU, 1))",
                 result: "Qww = \(Fmt.n(qww, 2)) L/s → retenu \(Fmt.n(q, 2)) L/s (mini : plus gros appareil = \(Fmt.n(duMax, 1)) L/s)"),
            Step(label: "Capacité du collecteur (Manning-Strickler)", formula: "Q = K × A × Rh^(2/3) × √p",
                 substituted: "DN \(Fmt.n(coll.ext, 0)) ; h/D = \(Fmt.n(f, 2)) ; p = \(Fmt.pct(pente)) ; K = \(Fmt.n(ks, 0))",
                 result: "Q = \(Fmt.n(qColl, 2)) L/s ; V = \(Fmt.n(vColl, 2)) m/s"),
            Step(label: "Capacité de la chute (NF EN 12056-2 tableau 11)", formula: "Qmax chute ≥ Qww",
                 substituted: "ø \(Fmt.n(ch.ext, 0)) → \(dnEN(extMm: ch.ext)), ventilation primaire",
                 result: "Qmax = \(Fmt.n(qChute, 1)) L/s ≥ \(Fmt.n(q, 2)) L/s"),
        ]
        r.tables = [
            ResultTable(title: "Appareils et diamètres minimaux (NF DTU 60.11 P2)",
                        headers: ["Appareil", "Nombre", "ø mini", "DU", "DU cumulé"], rows: rows),
            ResultTable(title: "Collecteur à \(Fmt.pct(pente)) et h/D = \(Fmt.n(f, 2))",
                        headers: ["DN ext.", "ø int.", "Q (L/s)", "V (m/s)", "Statut"], rows: rowsColl, highlightRow: hlColl),
            ResultTable(title: "Chute à ventilation primaire (NF EN 12056-2 tableau 11)",
                        headers: ["ø ext.", "ø int.", "DN EN", "Qmax (L/s)", "Statut"], rows: rowsChute, highlightRow: hlChute),
        ]
        r.notes = [
            "Règle du DTU 60.11 P2 : une chute recevant des eaux vannes (WC) est au minimum en DN 100 et n'est jamais réduite de section sur sa hauteur.",
            "Le collecteur reçoit les WC : son diamètre ne peut pas être inférieur au plus grand diamètre d'appareil raccordé (\(Fmt.n(dnAppareilMax, 0)) mm ici).",
            "Prévoir un regard ou un tampon de visite à chaque changement de direction et au pied de chute, et respecter une pente régulière de 1 à 3 %.",
            "La ventilation de la chute est à vérifier séparément (voir « Ventilation de chute EU »).",
        ]
        return r
    }
}

// MARK: - 4. Ventilation de chute

struct VentilationChute: Calculator {
    let id = "plomb.ventilation-chute"
    let title = "Ventilation de chute EU/EV"
    let category = Cat.plomberie
    let summary = "Choix entre ventilation primaire, ventilation secondaire et clapet équilibreur de pression, avec diamètres de l'évent selon le DTU 60.11 P2."
    let references = ["NF DTU 60.11 P1-2 / P2 (2013) — ventilation primaire et secondaire des chutes",
                      "NF EN 12056-2 § 6 — systèmes de ventilation des chutes, capacités",
                      "NF EN 12380 — clapets équilibreurs de pression (aérateurs à membrane)",
                      "Règlement sanitaire départemental type, art. 42 et 44 (prolongement des chutes en toiture)"]
    let limits = ["Les capacités de chute proviennent du tableau 11 de la NF EN 12056-2 (système I, culottes à 87,5°).",
                  "Le clapet équilibreur ne remplace jamais la ventilation primaire en tête du réseau : la chute principale doit rester ventilée en toiture (une seule chute d'un bâtiment ne peut pas être équipée d'un seul clapet sans évent).",
                  "Ne traite pas le dimensionnement d'un collecteur ventilé ni les chutes uniques d'eaux pluviales."]

    var fields: [Field] {[
        .number("qww", "Débit d'eaux usées de la chute", unit: "L/s", 2.5, min: 0.1, step: 0.1, group: "Chute",
                help: "Résultat du calculateur « Évacuation eaux usées »"),
        .number("extchute", "Diamètre extérieur de la chute", unit: "mm", 100, min: 50, max: 200, step: 10, group: "Chute"),
        .number("hauteur", "Hauteur développée de la chute", unit: "m", 12, min: 0.5, step: 1, group: "Chute"),
        .number("etages", "Nombre de niveaux raccordés", unit: "", 4, min: 1, max: 40, step: 1, group: "Chute"),
        .choice("type", "Système de ventilation envisagé", [
            Choice("primaire", "Ventilation primaire (prolongement en toiture)"),
            Choice("secondaire", "Ventilation secondaire (évent parallèle)"),
            Choice("clapet", "Clapet équilibreur de pression (NF EN 12380)")], "primaire", group: "Ventilation"),
        .toggle("deviation", "Déviation de la chute supérieure à 2 m à moins de 45°", false, group: "Ventilation"),
        .toggle("toiture", "Prolongement possible en toiture hors zone habitée", true, group: "Ventilation",
                help: "Sortie à 0,40 m au-dessus de la couverture et à plus de 8 m de toute prise d'air ou fenêtre"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let q = i.num("qww")
        let ext = i.num("extchute")
        let h = i.num("hauteur")
        let n = i.num("etages").rounded()
        guard q > 0, ext >= 50, h > 0 else { return .failure("Débit, diamètre et hauteur de chute doivent être positifs.") }
        let type = i.str("type")
        let capPrim = capaciteChute(extMm: ext, secondaire: false)
        let capSec = capaciteChute(extMm: ext, secondaire: true)
        guard capPrim > 0 else { return .failure("Diamètre de chute hors du tableau 11 (ø 63 à 200 mm).") }
        let cap = type == "secondaire" ? capSec : capPrim

        // Ventilation primaire : évent de même diamètre que la chute (DTU 60.11 P2).
        // Ventilation secondaire : évent au moins égal à la moitié du ø de la chute, mini ø 50.
        let dEventPrim = ext
        let dEventSec = max(50, (ext / 2 / 10).rounded(.up) * 10)

        var r = CalcResult()
        var recommande = type
        if q > capPrim && type == "primaire" { recommande = "secondaire" }
        if !i.bool("toiture") && type == "primaire" { recommande = "clapet" }
        let libelles = ["primaire": "ventilation primaire", "secondaire": "ventilation secondaire",
                        "clapet": "clapet équilibreur NF EN 12380"]

        r.keyResults = [
            KeyResult(label: "Système retenu", value: libelles[recommande] ?? recommande, highlight: true),
            KeyResult(label: "Capacité de la chute en ventilation primaire", value: Fmt.n(capPrim, 1), unit: "L/s"),
            KeyResult(label: "Capacité avec ventilation secondaire", value: Fmt.n(capSec, 1), unit: "L/s"),
            KeyResult(label: "Taux d'utilisation de la chute", value: Fmt.pct(100 * q / cap)),
            KeyResult(label: "Diamètre de l'évent primaire", value: Fmt.n(dEventPrim, 0), unit: "mm"),
            KeyResult(label: "Diamètre de l'évent secondaire", value: Fmt.n(dEventSec, 0), unit: "mm"),
        ]
        r.checks = [
            checkLE("Débit ≤ capacité de la chute (système \(libelles[type] ?? type))", q, cap, unit: "L/s", decimals: 2, warnAbove: 0.9),
            Check(label: "Prolongement de la chute en toiture (ventilation primaire)",
                  computed: i.bool("toiture") ? "possible" : "impossible",
                  limit: "exigé pour la chute principale",
                  status: i.bool("toiture") ? .ok : .fail),
            Check(label: "Déviation de chute (> 2 m à moins de 45°)",
                  computed: i.bool("deviation") ? "oui" : "non",
                  limit: "ventilation secondaire exigée en cas de déviation",
                  status: i.bool("deviation") ? (recommande == "secondaire" ? .ok : .fail) : .ok),
            Check(label: "Clapet équilibreur : hauteur de chute desservie",
                  computed: Fmt.u(h, "m", 1),
                  limit: type == "clapet" ? "usage limité aux antennes et chutes secondaires" : "sans objet",
                  status: type == "clapet" ? (n <= 2 ? .warning : .fail) : .info),
        ]
        r.steps = [
            Step(label: "Capacité de la chute (NF EN 12056-2 tableau 11)",
                 formula: "Qmax = f(ø chute, type de ventilation)",
                 substituted: "ø \(Fmt.n(ext, 0)) mm → \(dnEN(extMm: ext))",
                 result: "primaire : \(Fmt.n(capPrim, 1)) L/s — secondaire : \(Fmt.n(capSec, 1)) L/s"),
            Step(label: "Vérification du débit", formula: "Qww ≤ Qmax",
                 substituted: "\(Fmt.n(q, 2)) L/s ≤ \(Fmt.n(cap, 1)) L/s",
                 result: q <= cap ? "chute suffisante" : "chute insuffisante : augmenter le ø ou ventiler en secondaire"),
            Step(label: "Évent de ventilation secondaire (DTU 60.11 P2)",
                 formula: "ø évent ≥ ø chute / 2, minimum 50 mm",
                 substituted: "\(Fmt.n(ext, 0)) / 2 = \(Fmt.n(ext / 2, 0)) mm",
                 result: "ø évent ≥ \(Fmt.n(dEventSec, 0)) mm"),
        ]
        var rows: [[String]] = []
        var hl: Int?
        for (k, c) in chutesEN.enumerated() {
            if abs(c.ext - ext) < 0.5 { hl = k }
            rows.append([Fmt.n(c.ext, 0), c.dn, Fmt.n(c.primaire, 1), Fmt.n(c.secondaire, 1)])
        }
        r.tables = [ResultTable(title: "Capacités des chutes (NF EN 12056-2 tableau 11, système I)",
                                headers: ["ø ext. PVC", "DN", "Vent. primaire (L/s)", "Vent. secondaire (L/s)"],
                                rows: rows, highlightRow: hl)]
        r.notes = [
            "Ventilation primaire : la chute est prolongée hors toiture, en conservant son diamètre, sortie à 0,40 m au moins au-dessus de la couverture et éloignée des ouvrants et prises d'air (≥ 8 m).",
            "Ventilation secondaire : évent parallèle raccordé en pied et en tête de chute, et sur les niveaux où les raccordements sont nombreux ; obligatoire pour une chute déviée de plus de 2 m ou au-delà de \(Fmt.n(capPrim, 1)) L/s pour ce diamètre.",
            "Clapet équilibreur (NF EN 12380) : admet l'air mais ne permet pas la décompression ; réservé aux antennes et chutes secondaires, interdit en point haut unique de l'installation et à proscrire en local non accessible pour l'entretien.",
            "Une chute non ventilée désiphonne les appareils : la garde d'eau des siphons (50 mm mini) ne doit pas descendre sous 25 mm.",
        ]
        return r
    }
}

// MARK: - 5. Eaux pluviales

struct EauxPluviales: Calculator {
    let id = "plomb.eaux-pluviales"
    let title = "Eaux pluviales — descentes et gouttières"
    let category = Cat.plomberie
    let summary = "Surface en plan recueillie, débit pluvial, section des descentes et développé de gouttière selon le NF DTU 60.11 P3."
    let references = ["NF DTU 60.11 P3 (2013) — dimensionnement des évacuations d'eaux pluviales : base 3 L/min/m² de surface en plan",
                      "NF DTU 60.11 P3 § 5 — section intérieure minimale des descentes : 1 cm² par m² de surface en plan desservie (majorée de 10 % pour les descentes rectangulaires)",
                      "NF DTU 60.11 P3 — majoration pour surfaces verticales attenantes (50 % de la surface verticale la plus grande)",
                      "NF EN 12056-3 — évacuation des eaux de toiture"]
    let limits = ["Pluviométrie de base du DTU : 3 L/min/m² (soit 180 mm/h, période de retour usuelle). Les régions à forte pluviométrie ou les toitures sans trop-plein imposent une intensité plus élevée (saisie possible).",
                  "Règle de section du DTU : 1 cm² par m² de surface en plan à 3 L/min/m², proportionnée ici à l'intensité saisie si elle diffère.",
                  "Gouttière pendante : capacités par développé = valeurs usuelles de fabricants (zinc, PVC) à 3 L/min/m² et pente ≥ 5 mm/m, indicatives ; un chéneau encaissé se calcule à part.",
                  "Ne traite ni les toitures-terrasses à évacuation siphoïde, ni les noues, ni les rétentions de toiture."]

    var fields: [Field] {[
        .number("surface", "Surface de toiture en plan", unit: "m²", 80, min: 0.5, step: 1, group: "Surface recueillie",
                help: "Projection horizontale de la toiture, pas la surface rampante"),
        .number("surfvert", "Surface verticale attenante la plus grande", unit: "m²", 0, min: 0, step: 1, group: "Surface recueillie",
                help: "Mur ou pignon dominant la toiture : 50 % de cette surface s'ajoute (DTU 60.11 P3)"),
        .number("intensite", "Intensité pluviale", unit: "L/min/m²", 3, min: 0.5, max: 10, step: 0.5, group: "Surface recueillie",
                help: "3 L/min/m² = valeur de base du DTU 60.11 P3"),
        .number("ndescentes", "Nombre de descentes", unit: "", 2, min: 1, max: 50, step: 1, group: "Descentes"),
        .choice("forme", "Forme des descentes", [
            Choice("ronde", "Circulaire"),
            Choice("carre", "Rectangulaire / carrée")], "ronde", group: "Descentes"),
        .number("longgout", "Longueur de gouttière par descente", unit: "m", 10, min: 0.5, step: 1, group: "Gouttière"),
    ]}

    // Sections de descentes circulaires courantes (ø ext. zinc/PVC, mm → section utile cm²)
    private static let descentes: [(d: Double, s: Double)] = [
        (50, 19.6), (60, 28.3), (63, 31.2), (80, 50.3), (90, 63.6), (100, 78.5), (110, 95.0), (125, 122.7), (150, 176.7),
    ]
    // Gouttières pendantes demi-rondes : développé (mm) → surface en plan desservie (m²), valeurs usuelles fabricants (indicatif)
    private static let gouttieres: [(dev: Double, s: Double)] = [
        (250, 21), (333, 40), (400, 63), (500, 100), (600, 150),
    ]

    func compute(_ i: Inputs) -> CalcResult {
        let sPlan = i.num("surface")
        let sVert = i.num("surfvert")
        let int = i.num("intensite")
        let nd = max(1, i.num("ndescentes").rounded())
        guard sPlan > 0, int > 0 else { return .failure("Surface et intensité pluviale doivent être positives.") }

        let sTotale = sPlan + 0.5 * sVert
        let qTot = sTotale * int / 60           // L/s
        let qDesc = qTot / nd
        let sParDesc = sTotale / nd
        // DTU 60.11 P3 : 1 cm² de section par m² en plan à 3 L/min/m² (proportionnel à l'intensité)
        let rect = i.str("forme") == "carre"
        let sectionMini = sParDesc * (int / 3) * (rect ? 1.1 : 1.0)
        let sectionRonde = sParDesc * (int / 3)
        let dMini = (4 * sectionRonde / Double.pi).squareRoot() * 10   // cm² → mm

        var choisie: (d: Double, s: Double)?
        var rows: [[String]] = []
        var hl: Int?
        for (k, dd) in Self.descentes.enumerated() {
            if choisie == nil, dd.s >= sectionRonde { choisie = dd; hl = k }
            rows.append([Fmt.n(dd.d, 0), Fmt.n(dd.s, 1), Fmt.n(dd.s * (3 / int), 0),
                         dd.s >= sectionRonde ? "Convient" : "Insuffisant"])
        }
        guard let desc = choisie else {
            return .failure("Surface par descente trop importante (section requise \(Fmt.n(sectionMini, 1)) cm²) : augmenter le nombre de descentes.")
        }
        let gout = Self.gouttieres.first { $0.s >= sParDesc * (int / 3) }

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: i.str("forme") == "ronde" ? "Descente circulaire" : "Section de descente",
                      value: i.str("forme") == "ronde" ? "ø \(Fmt.n(desc.d, 0)) mm" : "\(Fmt.n(sectionMini, 1)) cm² mini",
                      highlight: true),
            KeyResult(label: "Surface recueillie équivalente", value: Fmt.n(sTotale, 1), unit: "m²"),
            KeyResult(label: "Débit pluvial total", value: Fmt.n(qTot, 2), unit: "L/s"),
            KeyResult(label: "Débit par descente", value: Fmt.n(qDesc, 2), unit: "L/s"),
            KeyResult(label: "Surface par descente", value: Fmt.n(sParDesc, 1), unit: "m²"),
            KeyResult(label: "Section minimale par descente", value: Fmt.n(sectionMini, 1), unit: "cm²"),
            KeyResult(label: "Section réelle de la descente retenue", value: Fmt.n(desc.s, 1), unit: "cm²"),
            KeyResult(label: "Gouttière demi-ronde", value: gout == nil ? "> 600 mm de développé" : "développé \(Fmt.n(gout!.dev, 0)) mm"),
        ]
        r.checks = [
            rect
                ? Check(label: "Section rectangulaire ≥ 1,1 × section requise", computed: Fmt.u(sectionMini, "cm²", 1),
                        limit: "section intérieure à choisir ≥ cette valeur", status: .info)
                : checkGE("Section de descente ≥ section requise", desc.s, sectionRonde, unit: "cm²", decimals: 1),
            Check(label: "Surface desservie par descente (usage courant ≤ 100 m²)",
                  computed: Fmt.u(sParDesc, "m²", 1), limit: "≤ 100 m² conseillé",
                  status: sParDesc <= 100 ? .ok : .warning),
            Check(label: "Gouttière : capacité de la section retenue",
                  computed: Fmt.u(sParDesc * (int / 3), "m² équivalents", 1),
                  limit: gout == nil ? "> 150 m² : chéneau à calculer" : "≤ \(Fmt.n(gout!.s, 0)) m² (développé \(Fmt.n(gout!.dev, 0)) mm)",
                  status: gout == nil ? .warning : .ok),
            Check(label: "Intensité pluviale retenue", computed: Fmt.u(int, "L/min/m²", 1),
                  limit: "3 L/min/m² = base DTU 60.11 P3",
                  status: int >= 3 ? .ok : .warning),
        ]
        r.steps = [
            Step(label: "Surface recueillie (DTU 60.11 P3)",
                 formula: "S = S plan + 0,5 × S verticale attenante",
                 substituted: "S = \(Fmt.n(sPlan, 1)) + 0,5 × \(Fmt.n(sVert, 1))",
                 result: "S = \(Fmt.n(sTotale, 1)) m²"),
            Step(label: "Débit pluvial", formula: "Q = S × i / 60   (i en L/min/m², Q en L/s)",
                 substituted: "Q = \(Fmt.n(sTotale, 1)) × \(Fmt.n(int, 1)) / 60",
                 result: "Q = \(Fmt.n(qTot, 2)) L/s, soit \(Fmt.n(qDesc, 2)) L/s par descente"),
            Step(label: "Section de descente (DTU 60.11 P3 : 1 cm² par m² en plan)",
                 formula: "s = (S / n) × (i / 3)" + (rect ? " × 1,1 (rectangulaire)" : ""),
                 substituted: "s = (\(Fmt.n(sTotale, 1)) / \(Fmt.n(nd, 0))) × (\(Fmt.n(int, 1)) / 3)" + (rect ? " × 1,1" : ""),
                 result: "s ≥ \(Fmt.n(sectionMini, 1)) cm² → ø \(Fmt.n(dMini, 0)) mm théorique, ø \(Fmt.n(desc.d, 0)) mm retenu"),
        ]
        r.tables = [
            ResultTable(title: "Descentes circulaires — section et surface desservie",
                        headers: ["ø (mm)", "Section (cm²)", "Surface max (m²)", "Statut"], rows: rows, highlightRow: hl),
            ResultTable(title: "Gouttières pendantes demi-rondes (valeurs usuelles, 3 L/min/m²)",
                        headers: ["Développé (mm)", "Surface en plan desservie (m²)"],
                        rows: Self.gouttieres.map { [Fmt.n($0.dev, 0), Fmt.n($0.s, 0)] },
                        highlightRow: gout == nil ? nil : Self.gouttieres.firstIndex { $0.dev == gout!.dev }),
        ]
        r.notes = [
            "Pente de gouttière : 5 mm/m minimum vers la descente, 2 mm/m toléré pour les grands développés avec trop-plein.",
            "Prévoir un trop-plein ou un dauphin de sécurité dès que la toiture ne peut pas déborder librement, et une crapaudine sur chaque entrée d'eau.",
            "Collecteur enterré d'eaux pluviales : à dimensionner comme un collecteur à surface libre (voir « Évacuation eaux usées », Manning-Strickler) avec le débit de \(Fmt.n(qTot, 2)) L/s.",
            "En zone à forte pluviométrie (Méditerranée, outre-mer) ou pour une toiture-terrasse sans exutoire de secours, retenir une intensité supérieure à 3 L/min/m².",
        ]
        return r
    }
}

// MARK: - 6. Pertes de charge d'un tronçon

struct PerteChargeTroncon: Calculator {
    let id = "plomb.perte-charge"
    let title = "Perte de charge d'un tronçon"
    let category = Cat.plomberie
    let summary = "Perte de charge linéique d'une canalisation en charge par Colebrook-White et par Flamant, avec majoration des singularités."
    let references = ["NF DTU 60.11 P1-1 (2013) § 5 — pertes de charge et vitesses admissibles",
                      "Formule de Colebrook-White (régime turbulent, rugosité)",
                      "Formule de Flamant : J = 4 b V^1,75 / D^1,25 (eau froide, tubes lisses)",
                      "NF EN 806-3 (méthode simplifiée de dimensionnement)"]
    let limits = ["Colebrook-White résolu par itérations ; en régime laminaire (Re < 2300) f = 64/Re.",
                  "Flamant est une formule empirique valable pour l'eau froide en tube lisse de 10 à 100 mm environ.",
                  "Les singularités sont prises en compte par un pourcentage forfaitaire ; pour un détail par coefficient K, utiliser « Pertes de charge singulières »."]

    var fields: [Field] {[
        .choice("mode", "Donnée connue", [
            Choice("debit", "Débit"), Choice("vitesse", "Vitesse")], "debit", group: "Écoulement"),
        .number("debit", "Débit", unit: "L/s", 0.4, min: 0, step: 0.05, group: "Écoulement"),
        .number("vitesse", "Vitesse", unit: "m/s", 1.5, min: 0, step: 0.1, group: "Écoulement"),
        .number("di", "Diamètre intérieur", unit: "mm", 20, min: 2, max: 500, step: 1, group: "Canalisation"),
        .number("longueur", "Longueur développée", unit: "m", 25, min: 0, step: 1, group: "Canalisation"),
        .choice("materiautube", "Nature du tube", [
            Choice("lisse", "Cuivre, PER, PVC, multicouche (lisse)"),
            Choice("acier", "Acier galvanisé"),
            Choice("fonte", "Fonte, acier ancien / entartré")], "lisse", group: "Canalisation"),
        .number("temperature", "Température de l'eau", unit: "°C", 10, min: 2, max: 90, step: 5, group: "Canalisation"),
        .number("singulier", "Majoration pour singularités", unit: "%", 20, min: 0, max: 150, step: 5, group: "Canalisation"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let di = i.num("di")
        let L = i.num("longueur")
        guard di > 0 else { return .failure("Le diamètre intérieur doit être positif.") }
        let a = Double.pi * pow(di / 1000, 2) / 4
        var q = i.num("debit") / 1000     // m³/s
        var v = i.num("vitesse")
        if i.str("mode") == "debit" { v = q / a } else { q = v * a }
        guard q > 0, v > 0 else { return .failure("Le débit (ou la vitesse) doit être positif.") }

        // Rugosités absolues (mm) et coefficients b de Flamant
        let nature = i.str("materiautube")
        let kAbs: Double = nature == "fonte" ? 1.0e-3 : (nature == "acier" ? 0.15e-3 : rugositeLisse)
        let bFla: Double = nature == "fonte" ? 0.000230 : (nature == "acier" ? 0.000185 : 0.000140)
        // Viscosité cinématique de l'eau (m²/s) interpolée : 1,79e-6 à 0 °C … 0,29e-6 à 90 °C
        let t = i.num("temperature")
        let nu = max(0.28e-6, 1.79e-6 / (1 + 0.0337 * t + 0.000221 * t * t))

        let h = enCharge(q: q, diMm: di, k: kAbs, nu: nu)
        let jFla = flamant(v: v, diMm: di, b: bFla)
        let maj = 1 + i.num("singulier") / 100
        let dp = h.j * L * maj
        let dpFla = jFla * L * maj

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Perte de charge du tronçon (Colebrook)", value: Fmt.n(dp, 3), unit: "mCE", highlight: true),
            KeyResult(label: "Perte de charge (Flamant)", value: Fmt.n(dpFla, 3), unit: "mCE"),
            KeyResult(label: "En bar", value: Fmt.n(dp / 10.2, 3), unit: "bar"),
            KeyResult(label: "Perte linéique j", value: Fmt.n(h.j * 1000, 2), unit: "mmCE/m"),
            KeyResult(label: "Vitesse", value: Fmt.n(v, 2), unit: "m/s"),
            KeyResult(label: "Débit", value: Fmt.n(q * 1000, 3), unit: "L/s"),
            KeyResult(label: "Nombre de Reynolds", value: Fmt.n(h.re, 0)),
            KeyResult(label: "Coefficient de frottement f", value: Fmt.n(h.f, 4)),
        ]
        r.checks = [
            Check(label: "Vitesse (DTU 60.11 : ≤ 2 m/s, 1,5 m/s conseillé en logement)",
                  computed: Fmt.u(v, "m/s", 2), limit: "≤ 2 m/s",
                  status: v <= 1.5 ? .ok : (v <= 2 ? .warning : .fail)),
            Check(label: "Perte linéique (usage courant ≤ 100 mmCE/m)",
                  computed: Fmt.u(h.j * 1000, "mmCE/m", 1), limit: "≤ 100 mmCE/m",
                  status: h.j * 1000 <= 100 ? .ok : .warning),
            Check(label: "Régime d'écoulement", computed: h.re < 2300 ? "laminaire" : (h.re < 4000 ? "transitoire" : "turbulent"),
                  limit: "turbulent attendu", status: h.re >= 4000 ? .ok : .info),
        ]
        r.steps = [
            Step(label: "Vitesse", formula: "V = Q / A,  A = π D² / 4",
                 substituted: "A = π × \(Fmt.n(di / 1000, 4))² / 4 = \(Fmt.n(a * 10000, 3)) cm²",
                 result: "V = \(Fmt.n(v, 2)) m/s"),
            Step(label: "Nombre de Reynolds", formula: "Re = V D / ν",
                 substituted: "Re = \(Fmt.n(v, 2)) × \(Fmt.n(di / 1000, 4)) / \(Fmt.n(nu * 1e6, 2))·10⁻⁶",
                 result: "Re = \(Fmt.n(h.re, 0))"),
            Step(label: "Coefficient de frottement (Colebrook-White)",
                 formula: "1/√f = −2 log₁₀(k/(3,7 D) + 2,51/(Re √f))",
                 substituted: "k = \(Fmt.n(kAbs * 1000, 3)) mm ; k/D = \(Fmt.n(kAbs / (di / 1000), 6))",
                 result: "f = \(Fmt.n(h.f, 4))"),
            Step(label: "Perte de charge linéique", formula: "j = f × V² / (2 g D)",
                 substituted: "j = \(Fmt.n(h.f, 4)) × \(Fmt.n(v, 2))² / (2 × 9,81 × \(Fmt.n(di / 1000, 4)))",
                 result: "j = \(Fmt.n(h.j * 1000, 2)) mmCE/m"),
            Step(label: "Vérification par Flamant", formula: "J = 4 b V^1,75 / D^1,25   (b = \(Fmt.n(bFla, 6)))",
                 substituted: "J = 4 × \(Fmt.n(bFla, 6)) × \(Fmt.n(v, 2))^1,75 / \(Fmt.n(di / 1000, 4))^1,25",
                 result: "J = \(Fmt.n(jFla * 1000, 2)) mmCE/m"),
            Step(label: "Perte de charge totale", formula: "ΔP = j × L × (1 + singularités)",
                 substituted: "ΔP = \(Fmt.n(h.j * 1000, 2))/1000 × \(Fmt.n(L, 1)) × \(Fmt.n(maj, 2))",
                 result: "ΔP = \(Fmt.n(dp, 3)) mCE = \(Fmt.n(dp / 10.2, 3)) bar"),
        ]
        var rows: [[String]] = []
        for vv in [0.5, 0.75, 1.0, 1.25, 1.5, 2.0, 2.5] {
            let hh = enCharge(q: vv * a, diMm: di, k: kAbs, nu: nu)
            rows.append([Fmt.n(vv, 2), Fmt.n(vv * a * 1000, 3), Fmt.n(hh.j * 1000, 2),
                         Fmt.n(flamant(v: vv, diMm: di, b: bFla) * 1000, 2)])
        }
        r.tables = [ResultTable(title: "Perte linéique selon la vitesse (ø int. \(Fmt.n(di, 1)) mm)",
                                headers: ["V (m/s)", "Q (L/s)", "j Colebrook (mmCE/m)", "J Flamant (mmCE/m)"], rows: rows)]
        r.notes = [
            "1 bar = 10,2 mCE = 10 197 mmCE ; 1 mCE ≈ 0,098 bar.",
            "Flamant et Colebrook s'écartent peu en tube lisse aux vitesses usuelles ; l'écart grandit pour les tubes rugueux et les gros diamètres.",
            "La majoration forfaitaire de \(Fmt.pct(i.num("singulier"), 0)) remplace le détail des coudes, tés et robinetteries : 10 à 15 % pour un tronçon droit, 30 à 40 % pour une distribution très accidentée.",
        ]
        return r
    }
}

// MARK: - 7. Pente d'évacuation

struct PenteEvacuation: Calculator {
    let id = "plomb.pente"
    let title = "Pente d'évacuation"
    let category = Cat.plomberie
    let summary = "Conversion pente en %, mm/m et dénivelé total d'une canalisation d'évacuation, avec vérification de la plage 1 à 3 % du DTU et de la vitesse d'auto-curage."
    let references = ["NF DTU 60.11 P2 (2013) — pente des canalisations d'évacuation : 1 à 3 % recommandé, 1 % minimum pour les collecteurs",
                      "NF EN 12056-2 § 7 — pentes et vitesses d'écoulement (0,5 à 4 m/s)",
                      "NF DTU 60.1 — mise en œuvre des canalisations d'évacuation"]
    let limits = ["La vitesse est estimée par Manning-Strickler au taux de remplissage saisi (écoulement uniforme établi).",
                  "Les pentes inférieures à 1 % sont réservées aux grands diamètres avec contrôle de l'auto-curage ; au-delà de 3 % le liquide se sépare des solides (risque d'engravement).",
                  "Ne traite pas les contre-pentes ni les tolérances de pose."]

    var fields: [Field] {[
        .choice("mode", "Donnée connue", [
            Choice("pct", "Pente en %"),
            Choice("mmm", "Pente en mm/m"),
            Choice("deniv", "Dénivelé total et longueur")], "pct", group: "Pente"),
        .number("pentepct", "Pente", unit: "%", 2, min: 0, max: 20, step: 0.1, group: "Pente"),
        .number("pentemmm", "Pente", unit: "mm/m", 20, min: 0, max: 200, step: 1, group: "Pente"),
        .number("deniveleSaisi", "Dénivelé total", unit: "mm", 200, min: 0, step: 10, group: "Pente"),
        .number("longueur", "Longueur de la canalisation", unit: "m", 10, min: 0.1, step: 0.5, group: "Pente"),
        .number("di", "Diamètre intérieur", unit: "mm", 96, min: 20, max: 400, step: 1, group: "Canalisation"),
        .number("remplissage", "Taux de remplissage h/D", unit: "", 0.5, min: 0.1, max: 0.9, step: 0.05, group: "Canalisation"),
        .number("strickler", "Coefficient de Strickler K", unit: "m^(1/3)/s", 100, min: 50, max: 120, step: 5, group: "Canalisation"),
        .number("altdepart", "Altitude (fil d'eau) au départ", unit: "m", 0, min: -50, step: 0.05, group: "Implantation"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let L = i.num("longueur")
        guard L > 0 else { return .failure("La longueur doit être positive.") }
        var pct = 0.0
        switch i.str("mode") {
        case "mmm":  pct = i.num("pentemmm") / 10
        case "deniv": pct = 100 * (i.num("deniveleSaisi") / 1000) / L
        default:     pct = i.num("pentepct")
        }
        guard pct > 0 else { return .failure("La pente doit être strictement positive (une évacuation gravitaire ne peut pas être horizontale).") }
        let mmm = pct * 10
        let deniv = pct / 100 * L                     // m
        let di = i.num("di"), f = i.num("remplissage"), ks = i.num("strickler")
        let m = EvacuationEU.manning(diMm: di, pentePct: pct, hSurD: f, ks: ks)
        let altFin = i.num("altdepart") - deniv

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Pente", value: Fmt.n(pct, 2), unit: "%", highlight: true),
            KeyResult(label: "Pente", value: Fmt.n(mmm, 1), unit: "mm/m"),
            KeyResult(label: "Pente", value: "1/" + Fmt.n(100 / pct, 0)),
            KeyResult(label: "Dénivelé total sur \(Fmt.n(L, 1)) m", value: Fmt.n(deniv * 1000, 0), unit: "mm"),
            KeyResult(label: "Fil d'eau à l'arrivée", value: Fmt.n(altFin, 3), unit: "m"),
            KeyResult(label: "Vitesse d'écoulement à h/D = \(Fmt.n(f, 2))", value: Fmt.n(m.v, 2), unit: "m/s"),
            KeyResult(label: "Débit capable", value: Fmt.n(m.q, 2), unit: "L/s"),
        ]
        r.checks = [
            Check(label: "Pente dans la plage recommandée (DTU 60.11 P2)", computed: Fmt.pct(pct, 2),
                  limit: "1 % ≤ p ≤ 3 %",
                  status: pct >= 1 && pct <= 3 ? .ok : (pct >= 0.5 && pct <= 5 ? .warning : .fail)),
            checkGE("Vitesse ≥ 0,7 m/s (auto-curage)", m.v, 0.7, unit: "m/s", decimals: 2),
            checkLE("Vitesse ≤ 4 m/s (NF EN 12056-2)", m.v, 4, unit: "m/s", decimals: 2),
        ]
        r.steps = [
            Step(label: "Conversion de pente", formula: "p (%) = 100 × dénivelé / longueur = pente (mm/m) / 10",
                 substituted: "p = \(Fmt.n(mmm, 1)) mm/m / 10",
                 result: "p = \(Fmt.n(pct, 2)) % (soit 1/\(Fmt.n(100 / pct, 0)))"),
            Step(label: "Dénivelé total", formula: "Δh = p × L",
                 substituted: "Δh = \(Fmt.n(pct, 2)) % × \(Fmt.n(L, 1)) m",
                 result: "Δh = \(Fmt.n(deniv * 1000, 0)) mm = \(Fmt.n(deniv, 3)) m"),
            Step(label: "Vitesse d'écoulement (Manning-Strickler)", formula: "V = K × Rh^(2/3) × √p",
                 substituted: "ø \(Fmt.n(di, 0)) mm ; h/D = \(Fmt.n(f, 2)) ; K = \(Fmt.n(ks, 0)) ; p = \(Fmt.n(pct / 100, 4))",
                 result: "V = \(Fmt.n(m.v, 2)) m/s ; Q = \(Fmt.n(m.q, 2)) L/s"),
        ]
        var rows: [[String]] = []
        var hl: Int?
        let pentes: [Double] = [0.5, 1, 1.5, 2, 2.5, 3, 4, 5]
        for (k, p) in pentes.enumerated() {
            let mm = EvacuationEU.manning(diMm: di, pentePct: p, hSurD: f, ks: ks)
            if abs(p - pct) < 0.26 && hl == nil { hl = k }
            rows.append([Fmt.pct(p, 1), Fmt.n(p * 10, 0), Fmt.n(p / 100 * L * 1000, 0), Fmt.n(mm.v, 2), Fmt.n(mm.q, 2)])
        }
        r.tables = [ResultTable(title: "Pentes usuelles (ø \(Fmt.n(di, 0)) mm, L = \(Fmt.n(L, 1)) m)",
                                headers: ["Pente", "mm/m", "Dénivelé (mm)", "V (m/s)", "Q (L/s)"], rows: rows, highlightRow: hl)]
        r.notes = [
            "Pentes usuelles : 1 à 3 % pour les collecteurs intérieurs, 2 à 3 % pour les branchements d'appareils, 1 % mini pour un collecteur enterré en ø 100 et plus.",
            "Vérifier la compatibilité du dénivelé avec la hauteur disponible sous dalle ou sous plancher : \(Fmt.n(deniv * 1000, 0)) mm pour ce tronçon, hors épaisseur de la canalisation et des supports.",
            "Une pente excessive (> 5 %) laisse les solides en arrière du flux liquide et finit par engraver la canalisation.",
        ]
        return r
    }
}

// MARK: - 8. Pertes de charge singulières

struct PertesSingulieres: Calculator {
    let id = "plomb.pertes-singulieres"
    let title = "Pertes de charge singulières"
    let category = Cat.plomberie
    let summary = "Somme des coefficients K des accidents d'un tronçon, perte de charge correspondante et longueur droite équivalente."
    let references = ["NF DTU 60.11 P1-1 (2013) § 5 — prise en compte des pertes de charge singulières",
                      "NF EN 806-3 annexe A (longueurs équivalentes)",
                      "Idelchik / Memento des pertes de charge — coefficients K usuels de robinetterie et raccords"]
    let limits = ["Les coefficients K sont des valeurs moyennes de la littérature ; se référer aux valeurs du fabricant pour les robinetteries (Kv, Zeta) quand elles existent.",
                  "ΔH = K × V²/2g : valable en régime turbulent établi, V calculée sur le diamètre intérieur saisi.",
                  "La longueur équivalente dépend du coefficient de frottement f, calculé ici par Colebrook-White."]

    // Coefficients K usuels (valeurs moyennes de la littérature hydraulique)
    private static let acc: [(id: String, label: String, k: Double)] = [
        ("coude90",   "Coude à 90° (rayon court)",         1.0),
        ("coude90l",  "Coude à 90° (grand rayon)",         0.4),
        ("coude45",   "Coude à 45°",                       0.4),
        ("te_pass",   "Té — passage direct",               0.3),
        ("te_der",    "Té — dérivation / piquage",         1.3),
        ("vanne_op",  "Vanne à opercule ouverte",          0.2),
        ("vanne_bo",  "Vanne à boisseau sphérique",        0.1),
        ("robinet",   "Robinet d'équerre / arrêt droit",   4.0),
        ("clapet",    "Clapet anti-retour",                2.5),
        ("compteur",  "Compteur d'eau (volumétrique)",     8.0),
        ("filtre",    "Filtre à tamis",                    3.0),
        ("retrecis",  "Rétrécissement brusque",            0.5),
        ("elargis",   "Élargissement brusque",             1.0),
        ("entree",    "Entrée de canalisation",            0.5),
        ("sortie",    "Sortie dans un réservoir",          1.0),
    ]

    var fields: [Field] {
        var f: [Field] = [
            .number("debit", "Débit du tronçon", unit: "L/s", 0.4, min: 0.001, step: 0.05, group: "Écoulement"),
            .number("di", "Diamètre intérieur", unit: "mm", 20, min: 2, max: 500, step: 1, group: "Écoulement"),
        ]
        for a in Self.acc {
            let def: Double = (a.id == "coude90" ? 4 : (a.id == "te_pass" ? 2 : (a.id == "vanne_bo" ? 2 : 0)))
            f.append(.number("n_" + a.id, a.label, unit: "u", def, min: 0, max: 200, step: 1,
                             group: "Accidents du tronçon", help: "K = \(Fmt.n(a.k, 2))"))
        }
        f.append(.number("ksup", "Coefficient K supplémentaire (fabricant)", unit: "", 0, min: 0, max: 100, step: 0.5, group: "Accidents du tronçon"))
        return f
    }

    func compute(_ i: Inputs) -> CalcResult {
        let di = i.num("di")
        let q = i.num("debit") / 1000
        guard di > 0, q > 0 else { return .failure("Diamètre et débit doivent être positifs.") }
        let h = enCharge(q: q, diMm: di)
        var sumK = i.num("ksup")
        var rows: [[String]] = []
        if i.num("ksup") > 0 {
            rows.append(["Coefficient supplémentaire", "1", Fmt.n(i.num("ksup"), 2), Fmt.n(i.num("ksup"), 2)])
        }
        for a in Self.acc {
            let n = i.num("n_" + a.id).rounded()
            guard n > 0 else { continue }
            sumK += n * a.k
            rows.append([a.label, Fmt.n(n, 0), Fmt.n(a.k, 2), Fmt.n(n * a.k, 2)])
        }
        guard sumK > 0 else { return .failure("Aucun accident saisi : indiquer au moins un coude, té, vanne ou coefficient K.") }

        let dh = sumK * h.v * h.v / (2 * 9.81)         // mCE
        let leq = h.f > 0 ? sumK * (di / 1000) / h.f : 0
        rows.append(["Total ΣK", "—", "—", Fmt.n(sumK, 2)])

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Perte de charge singulière", value: Fmt.n(dh, 3), unit: "mCE", highlight: true),
            KeyResult(label: "En bar", value: Fmt.n(dh / 10.2, 4), unit: "bar"),
            KeyResult(label: "Somme des coefficients ΣK", value: Fmt.n(sumK, 2)),
            KeyResult(label: "Longueur droite équivalente", value: Fmt.n(leq, 2), unit: "m"),
            KeyResult(label: "Vitesse", value: Fmt.n(h.v, 2), unit: "m/s"),
            KeyResult(label: "Pression dynamique V²/2g", value: Fmt.n(h.v * h.v / (2 * 9.81) * 1000, 1), unit: "mmCE"),
        ]
        r.checks = [
            Check(label: "Vitesse (DTU 60.11 : ≤ 2 m/s)", computed: Fmt.u(h.v, "m/s", 2), limit: "≤ 2 m/s",
                  status: h.v <= 1.5 ? .ok : (h.v <= 2 ? .warning : .fail)),
            Check(label: "Part des singularités dans un tronçon de \(Fmt.n(leq, 1)) m",
                  computed: Fmt.u(dh, "mCE", 3), limit: "à ajouter aux pertes linéiques", status: .info),
        ]
        r.steps = [
            Step(label: "Vitesse dans le tronçon", formula: "V = Q / (π D² / 4)",
                 substituted: "V = \(Fmt.n(q * 1000, 3)) L/s dans ø \(Fmt.n(di, 1)) mm",
                 result: "V = \(Fmt.n(h.v, 2)) m/s"),
            Step(label: "Somme des coefficients", formula: "ΣK = Σ (n × K accident)",
                 substituted: "\(rows.count - 1) types d'accidents",
                 result: "ΣK = \(Fmt.n(sumK, 2))"),
            Step(label: "Perte de charge singulière", formula: "ΔH = ΣK × V² / (2 g)",
                 substituted: "ΔH = \(Fmt.n(sumK, 2)) × \(Fmt.n(h.v, 2))² / (2 × 9,81)",
                 result: "ΔH = \(Fmt.n(dh, 3)) mCE = \(Fmt.n(dh / 10.2, 4)) bar"),
            Step(label: "Longueur droite équivalente", formula: "Leq = ΣK × D / f",
                 substituted: "Leq = \(Fmt.n(sumK, 2)) × \(Fmt.n(di / 1000, 4)) / \(Fmt.n(h.f, 4))",
                 result: "Leq = \(Fmt.n(leq, 2)) m"),
        ]
        r.tables = [ResultTable(title: "Détail des accidents", headers: ["Accident", "Nombre", "K unitaire", "ΣK"],
                                rows: rows, highlightRow: rows.count - 1)]
        r.notes = [
            "Le compteur général, le filtre et le réducteur de pression pèsent souvent plus lourd que toute la tuyauterie : relever la perte de charge réelle sur leur fiche technique au débit de calcul.",
            "Méthode rapide du DTU : majorer la perte linéique de 10 à 15 % (tronçon droit) à 30 ou 40 % (distribution très accidentée) au lieu de détailler les K.",
            "Un robinet d'équerre ou un robinet thermostatique de puisage peut dépasser K = 10 : préférer les valeurs du fabricant (Kv ou Zeta).",
        ]
        return r
    }
}

// MARK: - 9. Cuve de récupération d'eau de pluie

struct CuveEauPluie: Calculator {
    let id = "plomb.cuve-pluie"
    let title = "Cuve de récupération d'eau de pluie"
    let category = Cat.plomberie
    let summary = "Volume de cuve par la méthode simplifiée NF EN 16941-1 : apport annuel, besoins et jours de réserve."
    let references = ["NF EN 16941-1 (2018) — systèmes d'utilisation d'eau non potable in situ : eau de pluie, § 6 dimensionnement",
                      "Arrêté du 21 août 2008 — usages autorisés de l'eau de pluie à l'intérieur des bâtiments",
                      "NF DTU 60.11 P3 — collecte des eaux pluviales de toiture",
                      "Coefficients de perte par filtration et de ruissellement : NF EN 16941-1 tableau 1"]
    let limits = ["Méthode simplifiée : volume = min(apport journalier moyen, besoin journalier) × nombre de jours de réserve. Elle ne remplace pas une simulation au pas de temps journalier pour les gros systèmes.",
                  "Pluviométrie annuelle à saisir selon la station météo locale (650 à 1 100 mm en France métropolitaine).",
                  "L'arrêté du 21 août 2008 limite les usages intérieurs aux WC, au lavage des sols et, sous conditions déclaratives, au lavage du linge ; l'eau de pluie est interdite pour la boisson, la cuisine, l'hygiène corporelle et la vaisselle.",
                  "Ne traite pas la disconnexion du réseau potable, le comptage ni la signalisation obligatoire (à prévoir en tout état de cause)."]

    var fields: [Field] {[
        .number("surface", "Surface de toiture en plan", unit: "m²", 100, min: 1, step: 1, group: "Apport"),
        .number("pluvio", "Pluviométrie annuelle", unit: "mm/an", 750, min: 100, max: 3000, step: 10, group: "Apport"),
        .choice("couverture", "Nature de la couverture", [
            Choice("tuile", "Tuile, ardoise, bac acier — Cr = 0,9"),
            Choice("etanch", "Toiture-terrasse étanchée — Cr = 0,8"),
            Choice("gravier", "Terrasse gravillonnée — Cr = 0,6"),
            Choice("vegetal", "Toiture végétalisée — Cr = 0,3")], "tuile", group: "Apport"),
        .number("filtration", "Rendement du filtre", unit: "", 0.9, min: 0.5, max: 1, step: 0.05, group: "Apport",
                help: "0,9 pour un filtre autonettoyant (NF EN 16941-1)"),
        .number("occupants", "Nombre d'occupants", unit: "", 4, min: 0, max: 500, step: 1, group: "Besoins"),
        .number("chasses", "Volume de chasse WC", unit: "L", 6, min: 2, max: 12, step: 0.5, group: "Besoins"),
        .number("nbchasses", "Chasses par personne et par jour", unit: "", 4, min: 0, max: 15, step: 0.5, group: "Besoins"),
        .toggle("linge", "Lave-linge alimenté en eau de pluie", false, group: "Besoins",
                help: "Soumis à déclaration ; 25 L/pers/jour retenu"),
        .number("menage", "Lavage des sols", unit: "L/j", 10, min: 0, step: 1, group: "Besoins"),
        .number("jardin", "Arrosage et usages extérieurs", unit: "L/j", 50, min: 0, step: 5, group: "Besoins",
                help: "Moyenne annuelle ; un arrosage estival de 3 L/m²/j sur 100 m² représente 300 L/j en saison"),
        .number("reserve", "Jours de réserve", unit: "j", 21, min: 3, max: 60, step: 1, group: "Dimensionnement",
                help: "NF EN 16941-1 : 18 à 21 jours usuels en climat tempéré"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let s = i.num("surface"), pluvio = i.num("pluvio")
        let cr: Double = {
            switch i.str("couverture") {
            case "etanch": return 0.8
            case "gravier": return 0.6
            case "vegetal": return 0.3
            default: return 0.9
            }
        }()
        let ff = i.num("filtration")
        guard s > 0, pluvio > 0, ff > 0 else { return .failure("Surface, pluviométrie et rendement du filtre doivent être positifs.") }
        let apportAn = s * pluvio * cr * ff / 1000     // m³/an
        let apportJour = apportAn * 1000 / 365         // L/j

        let occ = i.num("occupants")
        let bWC = occ * i.num("chasses") * i.num("nbchasses")
        let bLinge = i.bool("linge") ? occ * 25 : 0
        let bMenage = i.num("menage")
        let bJardin = i.num("jardin")
        let besoinJour = bWC + bLinge + bMenage + bJardin
        guard besoinJour > 0 else { return .failure("Aucun besoin saisi : indiquer au moins un usage (WC, ménage, arrosage…).") }
        let besoinAn = besoinJour * 365 / 1000         // m³/an

        let jours = i.num("reserve")
        let vol = min(apportJour, besoinJour) * jours / 1000   // m³
        let couverture = min(1, apportAn / besoinAn)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Volume de cuve", value: Fmt.n(vol, 2), unit: "m³", highlight: true),
            KeyResult(label: "Volume de cuve", value: Fmt.n(vol * 1000, 0), unit: "L"),
            KeyResult(label: "Apport annuel récupérable", value: Fmt.n(apportAn, 1), unit: "m³/an"),
            KeyResult(label: "Besoin annuel", value: Fmt.n(besoinAn, 1), unit: "m³/an"),
            KeyResult(label: "Apport journalier moyen", value: Fmt.n(apportJour, 0), unit: "L/j"),
            KeyResult(label: "Besoin journalier", value: Fmt.n(besoinJour, 0), unit: "L/j"),
            KeyResult(label: "Taux de couverture des besoins", value: Fmt.pct(100 * couverture)),
            KeyResult(label: "Économie d'eau potable estimée", value: Fmt.n(min(apportAn, besoinAn), 1), unit: "m³/an"),
        ]
        r.checks = [
            Check(label: "Dimensionnant (NF EN 16941-1 : le plus faible de l'apport et du besoin)",
                  computed: apportJour < besoinJour ? "apport (\(Fmt.n(apportJour, 0)) L/j)" : "besoin (\(Fmt.n(besoinJour, 0)) L/j)",
                  limit: "volume = min(apport, besoin) × jours de réserve", status: .info),
            Check(label: "Jours de réserve retenus", computed: Fmt.u(jours, "j", 0),
                  limit: "18 à 21 j usuels", status: jours >= 15 && jours <= 30 ? .ok : .warning),
            Check(label: "Équilibre apport / besoin", computed: Fmt.pct(100 * couverture),
                  limit: "cuve efficace entre 40 % et 100 %",
                  status: couverture >= 0.4 ? .ok : .warning),
            Check(label: "Volume par m² de toiture (ordre de grandeur)",
                  computed: Fmt.u(vol * 1000 / s, "L/m²", 1), limit: "20 à 60 L/m² usuel",
                  status: vol * 1000 / s >= 10 && vol * 1000 / s <= 80 ? .ok : .warning),
        ]
        r.steps = [
            Step(label: "Apport annuel récupérable", formula: "Va = S × P × Cr × ηfiltre",
                 substituted: "Va = \(Fmt.n(s, 1)) × \(Fmt.n(pluvio, 0))/1000 × \(Fmt.n(cr, 2)) × \(Fmt.n(ff, 2))",
                 result: "Va = \(Fmt.n(apportAn, 1)) m³/an, soit \(Fmt.n(apportJour, 0)) L/j"),
            Step(label: "Besoin journalier", formula: "Bj = WC + linge + ménage + extérieur",
                 substituted: "Bj = \(Fmt.n(bWC, 0)) + \(Fmt.n(bLinge, 0)) + \(Fmt.n(bMenage, 0)) + \(Fmt.n(bJardin, 0))",
                 result: "Bj = \(Fmt.n(besoinJour, 0)) L/j, soit \(Fmt.n(besoinAn, 1)) m³/an"),
            Step(label: "Volume de cuve (méthode simplifiée NF EN 16941-1)",
                 formula: "V = min(apport journalier ; besoin journalier) × n jours de réserve",
                 substituted: "V = min(\(Fmt.n(apportJour, 0)) ; \(Fmt.n(besoinJour, 0))) × \(Fmt.n(jours, 0)) / 1000",
                 result: "V = \(Fmt.n(vol, 2)) m³ → cuve normalisée immédiatement supérieure"),
        ]
        let volumes: [Double] = [1, 1.5, 2, 3, 4, 5, 6, 7.5, 10, 15, 20]
        let retenu = volumes.first { $0 >= vol }
        r.tables = [
            ResultTable(title: "Répartition des besoins",
                        headers: ["Usage", "L/j", "m³/an", "Part"],
                        rows: [["WC", Fmt.n(bWC, 0), Fmt.n(bWC * 0.365, 1), Fmt.pct(100 * bWC / besoinJour)],
                               ["Lave-linge", Fmt.n(bLinge, 0), Fmt.n(bLinge * 0.365, 1), Fmt.pct(100 * bLinge / besoinJour)],
                               ["Lavage des sols", Fmt.n(bMenage, 0), Fmt.n(bMenage * 0.365, 1), Fmt.pct(100 * bMenage / besoinJour)],
                               ["Extérieur", Fmt.n(bJardin, 0), Fmt.n(bJardin * 0.365, 1), Fmt.pct(100 * bJardin / besoinJour)],
                               ["Total", Fmt.n(besoinJour, 0), Fmt.n(besoinAn, 1), "100 %"]],
                        highlightRow: 4),
            ResultTable(title: "Cuves du commerce",
                        headers: ["Volume (m³)", "Jours d'autonomie au besoin saisi"],
                        rows: volumes.map { [Fmt.n($0, 1), Fmt.n($0 * 1000 / besoinJour, 0)] },
                        highlightRow: retenu == nil ? nil : volumes.firstIndex { $0 == retenu! }),
        ]
        r.notes = [
            "Cuve normalisée conseillée : \(retenu == nil ? "supérieure à 20 m³ — à étudier spécifiquement" : Fmt.n(retenu!, 1) + " m³") (autonomie \(retenu == nil ? "—" : Fmt.n(retenu! * 1000 / besoinJour, 0)) jours).",
            "Obligations de l'arrêté du 21 août 2008 : réseau d'eau de pluie entièrement séparé et repéré, robinets de puisage verrouillables avec plaque de signalisation « eau non potable », pas de retour possible vers le réseau public (disconnexion par surverse totale), carnet d'entretien et déclaration en mairie si rejet à l'égout.",
            "Prévoir une surverse dimensionnée comme la descente d'alimentation, un trop-plein siphoïde, un filtre amont autonettoyant et une arrivée tranquillisée au fond de cuve.",
            "Une cuve enterrée maintient l'eau sous 20 °C et limite le développement bactérien ; une cuve aérienne doit être opaque et protégée du gel.",
        ]
        return r
    }
}

// MARK: - 10. Surpresseur collectif

struct SurpresseurCollectif: Calculator {
    let id = "plomb.surpresseur"
    let title = "Surpresseur collectif"
    let category = Cat.plomberie
    let summary = "Débit de pointe, hauteur manométrique totale et volume du réservoir à vessie d'un surpresseur d'immeuble."
    let references = ["NF DTU 60.11 P1-1 (2013) § 5 — débits probables et pressions de service",
                      "NF EN 806-2 § 6 — pression minimale aux points de puisage (100 kPa usuel) et pression maximale 500 kPa",
                      "NF EN 12845 / règles de l'art pour le dimensionnement des réservoirs à vessie (loi de Boyle-Mariotte)",
                      "Arrêté du 30 novembre 2005 (pression maximale de 3 bar aux points de puisage recommandée en logement)"]
    let limits = ["Le débit de pointe est à saisir : il provient du calcul de simultanéité (voir « Alimentation eau froide / chaude »).",
                  "Volume du réservoir à vessie par la formule classique V = Q/(4·Z) × (Pmax+1)(Pmin+1) / [(Pmax−Pmin)(P0+1)] (Boyle-Mariotte, Z démarrages horaires, pressions relatives en bar, P0 = pré-gonflage = Pmin − 0,3 bar).",
                  "La pression d'enclenchement doit couvrir la hauteur géométrique et les pertes de charge ; vérifier la NPSH et la pression amont admissible de la pompe.",
                  "Ne traite pas les surpresseurs à vitesse variable sans réservoir (volume tampon réduit à la valeur constructeur)."]

    var fields: [Field] {[
        .number("qpointe", "Débit de pointe", unit: "L/s", 2.5, min: 0.05, step: 0.1, group: "Débit"),
        .number("nlogements", "Nombre de logements desservis", unit: "", 20, min: 0, max: 1000, step: 1, group: "Débit",
                help: "Pour information et contrôle du débit de pointe saisi"),
        .number("hgeo", "Hauteur géométrique (point le plus haut)", unit: "m", 18, min: 0, step: 0.5, group: "Hauteur manométrique"),
        .number("pertes", "Pertes de charge du réseau", unit: "mCE", 6, min: 0, step: 0.5, group: "Hauteur manométrique"),
        .number("presid", "Pression résiduelle au point le plus défavorisé", unit: "bar", 1, min: 0.3, max: 3, step: 0.1, group: "Hauteur manométrique"),
        .number("preseau", "Pression du réseau à l'aspiration", unit: "bar", 2.5, min: 0, max: 8, step: 0.1, group: "Hauteur manométrique"),
        .number("demarrages", "Démarrages admissibles par heure", unit: "1/h", 15, min: 4, max: 60, step: 1, group: "Réservoir"),
        .number("pmin", "Pression d'enclenchement Pmin", unit: "bar", 3.5, min: 0.5, step: 0.1, group: "Réservoir"),
        .number("pmax", "Pression de déclenchement Pmax", unit: "bar", 4.5, min: 1, step: 0.1, group: "Réservoir"),
        .number("rendement", "Rendement global du groupe", unit: "%", 55, min: 20, max: 85, step: 5, group: "Réservoir"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let qLs = i.num("qpointe")
        let q = qLs / 1000
        let hgeo = i.num("hgeo"), pertes = i.num("pertes")
        let presid = i.num("presid"), preseau = i.num("preseau")
        let pmin = i.num("pmin"), pmax = i.num("pmax")
        let z = i.num("demarrages")
        guard qLs > 0 else { return .failure("Le débit de pointe doit être positif.") }
        guard pmax > pmin else { return .failure("La pression de déclenchement doit être supérieure à la pression d'enclenchement.") }
        guard z > 0 else { return .failure("Le nombre de démarrages par heure doit être positif.") }

        let hmt = hgeo + pertes + presid * 10.2 - preseau * 10.2
        guard hmt > 0 else {
            return .failure("La pression du réseau suffit : HMT calculée négative (\(Fmt.n(hmt, 1)) mCE), un surpresseur n'est pas nécessaire.")
        }
        let eta = i.num("rendement") / 100
        let pElec = 1000 * 9.81 * q * hmt / eta       // W

        // Volume utile puisé par cycle : Q / (4 Z) en volume horaire → V utile (L)
        let vUtile = qLs * 3600 / (4 * z)             // L
        // Réservoir à vessie (Boyle-Mariotte) : V = Vu × (Pmax+1)(Pmin+1) / ((Pmax−Pmin)(P0+1)), P0 = pré-gonflage
        let pGonflage = max(0.3, pmin - 0.3)
        let vResa = vUtile * (pmax + 1) * (pmin + 1) / ((pmax - pmin) * (pGonflage + 1))
        // Pression nécessaire au refoulement du surpresseur (bar relatifs)
        let pRefoul = (hgeo + pertes) / 10.2 + presid

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Hauteur manométrique totale", value: Fmt.n(hmt, 1), unit: "mCE", highlight: true),
            KeyResult(label: "HMT en bar", value: Fmt.n(hmt / 10.2, 2), unit: "bar"),
            KeyResult(label: "Débit de pointe", value: Fmt.n(qLs, 2), unit: "L/s"),
            KeyResult(label: "Débit de pointe", value: Fmt.n(qLs * 3.6, 1), unit: "m³/h"),
            KeyResult(label: "Volume du réservoir à vessie", value: Fmt.n(vResa, 0), unit: "L"),
            KeyResult(label: "Volume utile par cycle", value: Fmt.n(vUtile, 1), unit: "L"),
            KeyResult(label: "Pression de refoulement requise", value: Fmt.n(pRefoul, 2), unit: "bar"),
            KeyResult(label: "Pression de pré-gonflage de la vessie", value: Fmt.n(pGonflage, 1), unit: "bar"),
            KeyResult(label: "Puissance électrique absorbée", value: Fmt.n(pElec / 1000, 2), unit: "kW"),
        ]
        let pointHaut = pmin - (hgeo + pertes) / 10.2
        r.checks = [
            checkGE("Pression d'enclenchement Pmin ≥ pression de refoulement requise", pmin, pRefoul, unit: "bar", decimals: 2),
            Check(label: "Pression résiduelle au point le plus défavorisé (à Pmin)",
                  computed: Fmt.u(pointHaut, "bar", 2), limit: "≥ \(Fmt.n(presid, 1)) bar",
                  status: pointHaut >= presid ? .ok : .fail),
            checkLE("Pression maximale en pied de colonne (NF EN 806-2 : 5 bar)", pmax, 5, unit: "bar", decimals: 1, warnAbove: 0.9),
            Check(label: "Différentiel Pmax − Pmin", computed: Fmt.u(pmax - pmin, "bar", 1),
                  limit: "1 à 1,5 bar usuel", status: (pmax - pmin) >= 0.8 && (pmax - pmin) <= 2 ? .ok : .warning),
            checkLE("Démarrages par heure", z, 20, unit: "1/h", decimals: 0),
        ]
        r.steps = [
            Step(label: "Hauteur manométrique totale", formula: "HMT = Hgéo + ΔP réseau + Prés − Préseau",
                 substituted: "HMT = \(Fmt.n(hgeo, 1)) + \(Fmt.n(pertes, 1)) + \(Fmt.n(presid * 10.2, 1)) − \(Fmt.n(preseau * 10.2, 1))",
                 result: "HMT = \(Fmt.n(hmt, 1)) mCE = \(Fmt.n(hmt / 10.2, 2)) bar"),
            Step(label: "Pression de refoulement requise", formula: "Pref = (Hgéo + ΔP) / 10,2 + Prés",
                 substituted: "Pref = (\(Fmt.n(hgeo, 1)) + \(Fmt.n(pertes, 1))) / 10,2 + \(Fmt.n(presid, 1))",
                 result: "Pref = \(Fmt.n(pRefoul, 2)) bar ≤ Pmin = \(Fmt.n(pmin, 1)) bar"),
            Step(label: "Puissance absorbée", formula: "P = ρ g Q HMT / η",
                 substituted: "P = 1000 × 9,81 × \(Fmt.n(q, 5)) × \(Fmt.n(hmt, 1)) / \(Fmt.n(eta, 2))",
                 result: "P ≈ \(Fmt.n(pElec / 1000, 2)) kW"),
            Step(label: "Volume utile par cycle", formula: "Vu = Q × 3600 / (4 × Z)",
                 substituted: "Vu = \(Fmt.n(qLs, 2)) × 3600 / (4 × \(Fmt.n(z, 0)))",
                 result: "Vu = \(Fmt.n(vUtile, 1)) L"),
            Step(label: "Volume du réservoir à vessie (Boyle-Mariotte)",
                 formula: "V = Vu × (Pmax+1)(Pmin+1) / [(Pmax−Pmin)(P0+1)]",
                 substituted: "V = \(Fmt.n(vUtile, 1)) × (\(Fmt.n(pmax, 1))+1)(\(Fmt.n(pmin, 1))+1) / [(\(Fmt.n(pmax - pmin, 1)))(\(Fmt.n(pGonflage, 1))+1)]",
                 result: "V = \(Fmt.n(vResa, 0)) L"),
        ]
        let std: [Double] = [8, 18, 24, 50, 80, 100, 200, 300, 500, 750, 1000]
        let retenu = std.first { $0 >= vResa }
        r.tables = [ResultTable(title: "Volumes de réservoirs normalisés",
                                headers: ["Volume (L)", "Démarrages/h résultants"],
                                rows: std.map { v in
                                    let vu = v * (pmax - pmin) * (pGonflage + 1) / ((pmax + 1) * (pmin + 1))
                                    return [Fmt.n(v, 0), vu > 0 ? Fmt.n(qLs * 3600 / (4 * vu), 0) : "—"]
                                },
                                highlightRow: retenu == nil ? nil : std.firstIndex { $0 == retenu! })]
        if i.num("nlogements") >= 1 {
            r.notes.append("Contrôle : \(Fmt.n(qLs * 3.6 / i.num("nlogements"), 2)) m³/h par logement (ordre de grandeur usuel 0,1 à 0,25 m³/h par logement en pointe).")
        }
        r.notes += [
            "Réservoir conseillé : \(retenu == nil ? "> 1 000 L, à répartir sur plusieurs ballons" : Fmt.n(retenu!, 0) + " L").",
            "Pré-gonfler la vessie à Pmin − 0,2 à 0,3 bar, soit \(Fmt.n(pGonflage, 1)) bar, et contrôler la pression de gonflage une fois par an.",
            "Deux pompes en parallèle (dont une de secours) et une permutation automatique sont la règle en habitat collectif ; un variateur de fréquence réduit le volume du réservoir et les coups de bélier.",
            "Si la pression dépasse 5 bar en pied de colonne, installer un réducteur de pression par étage ou par zone (NF EN 806-2, confort et usure des robinetteries).",
        ]
        return r
    }
}

// MARK: - 11. Pompe de relevage EU

struct PompeRelevage: Calculator {
    let id = "plomb.relevage"
    let title = "Pompe de relevage eaux usées"
    let category = Cat.plomberie
    let summary = "Débit, hauteur manométrique et volume utile de la bâche d'un poste de relevage d'eaux usées ou vannes selon NF EN 12050 et NF EN 12056-4."
    let references = ["NF EN 12056-4 (2000) — stations de relevage d'effluents : conception et calcul",
                      "NF EN 12050-1 / -2 — stations de relevage d'eaux vannes / d'eaux usées sans matières fécales",
                      "NF DTU 60.11 P2 — raccordement des postes de relevage",
                      "NF EN 12056-4 § 5 — vitesse de refoulement 0,7 à 2,3 m/s, conduite ø 80 mini (eaux vannes, broyeur excepté)"]
    let limits = ["Volume utile par la formule de cyclage V = Qp × 3600 / (4 × Z) : volume entre niveau d'arrêt et de démarrage, hors volume mort et réserve de sécurité.",
                  "Le débit de pompage est au moins égal au débit entrant de pointe et à celui qui assure la vitesse mini de 0,7 m/s dans la conduite de refoulement.",
                  "Perte de charge du refoulement par Colebrook-White (k = 0,1 mm, effluent assimilé à l'eau) majorée des singularités : clapet, vanne, coudes.",
                  "Les broyeurs-pompes individuels (NF EN 12050-3) sont hors champ : appliquer la notice du fabricant."]

    var fields: [Field] {[
        .number("qentrant", "Débit d'eaux usées entrant (pointe)", unit: "L/s", 2, min: 0.05, step: 0.1, group: "Débit",
                help: "Résultat du calculateur « Évacuation eaux usées » (Qww)"),
        .choice("effluent", "Effluent", [
            Choice("ev", "Eaux vannes (avec matières fécales) — NF EN 12050-1"),
            Choice("eu", "Eaux usées sans matières fécales — NF EN 12050-2")], "ev", group: "Débit"),
        .number("hgeo", "Hauteur géométrique de refoulement", unit: "m", 3.5, min: 0, step: 0.1, group: "Refoulement",
                help: "Du niveau d'arrêt de la pompe au point haut de la boucle anti-retour"),
        .number("longueur", "Longueur de la conduite de refoulement", unit: "m", 15, min: 0.5, step: 1, group: "Refoulement"),
        .number("di", "Diamètre intérieur du refoulement", unit: "mm", 80, min: 25, max: 300, step: 1, group: "Refoulement"),
        .number("ksing", "Somme des coefficients K singuliers", unit: "", 6, min: 0, max: 50, step: 0.5, group: "Refoulement",
                help: "Clapet à boule ≈ 2,5, vanne ≈ 0,2, coude 90° ≈ 0,5 à 1, sortie ≈ 1"),
        .number("demarrages", "Démarrages admissibles par heure", unit: "1/h", 15, min: 4, max: 60, step: 1, group: "Bâche"),
        .number("rendement", "Rendement de la pompe", unit: "%", 40, min: 15, max: 80, step: 5, group: "Bâche"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let qe = i.num("qentrant")
        let di = i.num("di")
        let L = i.num("longueur")
        let z = i.num("demarrages")
        guard qe > 0, di > 0, z > 0 else { return .failure("Débit, diamètre de refoulement et démarrages doivent être positifs.") }
        let ev = i.str("effluent") == "ev"
        let a = Double.pi * pow(di / 1000, 2) / 4
        let vCible = 0.8
        let qVmin = vCible * a * 1000                   // L/s assurant la vitesse cible (> 0,7 m/s mini)
        let qp = max(qe, qVmin)
        let q = qp / 1000
        let h = enCharge(q: q, diMm: di, k: 0.1e-3)
        let dpLin = h.j * L
        let dpSing = i.num("ksing") * h.v * h.v / (2 * 9.81)
        let hmt = i.num("hgeo") + dpLin + dpSing
        let vUtile = qp * 3600 / (4 * z)               // L
        let eta = i.num("rendement") / 100
        let pAbs = 1000 * 9.81 * q * hmt / max(eta, 0.01)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Point de fonctionnement", value: "\(Fmt.n(qp * 3.6, 1)) m³/h à \(Fmt.n(hmt, 1)) mCE", highlight: true),
            KeyResult(label: "Débit de pompage", value: Fmt.n(qp, 2), unit: "L/s"),
            KeyResult(label: "Hauteur manométrique totale", value: Fmt.n(hmt, 2), unit: "mCE"),
            KeyResult(label: "Volume utile de la bâche", value: Fmt.n(vUtile, 0), unit: "L"),
            KeyResult(label: "Vitesse dans le refoulement", value: Fmt.n(h.v, 2), unit: "m/s"),
            KeyResult(label: "Pertes de charge linéiques", value: Fmt.n(dpLin, 2), unit: "mCE"),
            KeyResult(label: "Pertes de charge singulières", value: Fmt.n(dpSing, 2), unit: "mCE"),
            KeyResult(label: "Puissance absorbée", value: Fmt.n(pAbs / 1000, 2), unit: "kW"),
        ]
        r.checks = [
            checkGE("Vitesse de refoulement ≥ 0,7 m/s (auto-curage)", h.v, 0.7, unit: "m/s", decimals: 2),
            checkLE("Vitesse de refoulement ≤ 2,3 m/s", h.v, 2.3, unit: "m/s", decimals: 2),
            Check(label: "Diamètre du refoulement (eaux vannes : ø int. ≥ 80 mm)",
                  computed: Fmt.u(di, "mm", 0), limit: ev ? "≥ 80 mm" : "≥ 32 mm",
                  status: di >= (ev ? 80 : 32) ? .ok : .fail),
            checkLE("Démarrages par heure", z, 30, unit: "1/h", decimals: 0),
            checkGE("Débit de pompage ≥ débit entrant", qp, qe, unit: "L/s", decimals: 2),
        ]
        r.steps = [
            Step(label: "Débit assurant l'auto-curage du refoulement", formula: "Qv = Vcible × π D² / 4   (Vcible = 0,8 m/s)",
                 substituted: "Qv = 0,8 × π × \(Fmt.n(di / 1000, 3))² / 4",
                 result: "Qv = \(Fmt.n(qVmin, 2)) L/s"),
            Step(label: "Débit de pompage", formula: "Qp = max(Q entrant ; Qv)",
                 substituted: "Qp = max(\(Fmt.n(qe, 2)) ; \(Fmt.n(qVmin, 2)))",
                 result: "Qp = \(Fmt.n(qp, 2)) L/s = \(Fmt.n(qp * 3.6, 1)) m³/h"),
            Step(label: "Hauteur manométrique totale", formula: "HMT = Hgéo + j × L + ΣK × V²/2g",
                 substituted: "HMT = \(Fmt.n(i.num("hgeo"), 2)) + \(Fmt.n(h.j * 1000, 1))/1000 × \(Fmt.n(L, 1)) + \(Fmt.n(i.num("ksing"), 1)) × \(Fmt.n(h.v, 2))² / 19,62",
                 result: "HMT = \(Fmt.n(hmt, 2)) mCE"),
            Step(label: "Volume utile de la bâche (cyclage)", formula: "Vu = Qp × 3600 / (4 × Z)",
                 substituted: "Vu = \(Fmt.n(qp, 2)) × 3600 / (4 × \(Fmt.n(z, 0)))",
                 result: "Vu = \(Fmt.n(vUtile, 0)) L"),
            Step(label: "Puissance absorbée", formula: "P = ρ g Q HMT / η",
                 substituted: "P = 1000 × 9,81 × \(Fmt.n(q, 5)) × \(Fmt.n(hmt, 2)) / \(Fmt.n(eta, 2))",
                 result: "P ≈ \(Fmt.n(pAbs / 1000, 2)) kW"),
        ]
        r.notes = [
            "Choisir la pompe dont la courbe passe au-dessus du point \(Fmt.n(qp * 3.6, 1)) m³/h / \(Fmt.n(hmt, 1)) mCE, avec passage libre ≥ 40 mm (eaux vannes) ou roue vortex / dilacératrice.",
            "Le refoulement s'élève au-dessus du niveau de reflux (en général la voirie) avant de redescendre vers le collecteur gravitaire : boucle anti-retour obligatoire (NF EN 12056-4).",
            "Clapet anti-retour et vanne d'isolement sur le refoulement, ventilation de la bâche hors toiture (ø 50 mini, NF EN 12050-1) ; doublement de la pompe si l'interruption du relevage n'est pas admissible.",
            "Prévoir en plus du volume utile une réserve de sécurité (temps d'intervention) au-dessus du niveau de démarrage, et une alarme de niveau haut.",
        ]
        return r
    }
}

// MARK: - 12. Production et stockage ECS

struct ProductionECS: Calculator {
    let id = "plomb.production-ecs"
    let title = "Production et stockage d'ECS"
    let category = Cat.plomberie
    let summary = "Besoins journaliers d'eau chaude à 60 °C, volume de ballon, puissance de réchauffage en accumulation ou semi-instantané et temps de chauffe."
    let references = ["NF DTU 60.11 P1-1 (2013) annexe — besoins en eau chaude sanitaire",
                      "Guide AICVF « Production d'eau chaude sanitaire » — besoins de pointe et méthode accumulation / semi-accumulation",
                      "Arrêté du 30 novembre 2005 — ECS stockée à 55 °C mini (60 °C conseillé) en sortie de production",
                      "NF EN 12897 / NF EN 60379 (ballons d'ECS)"]
    let limits = ["Besoins de référence : 50 L à 60 °C par personne et par jour en logement (40 à 60 L selon le standing), à adapter pour le tertiaire.",
                  "Accumulation : tout le besoin de la journée (ou de la pointe) est stocké et réchauffé pendant la durée de chauffe saisie.",
                  "Semi-instantané : la puissance couvre le débit de la pointe d'une durée donnée, le ballon n'amortit que le surplus.",
                  "Pertes statiques du ballon et du bouclage non incluses (à ajouter)."]

    var fields: [Field] {[
        .number("occupants", "Nombre d'occupants", unit: "", 4, min: 1, max: 2000, step: 1, group: "Besoins"),
        .number("besoinpers", "Besoin à 60 °C par personne et par jour", unit: "L", 50, min: 10, max: 150, step: 5, group: "Besoins"),
        .number("tef", "Température d'eau froide", unit: "°C", 10, min: 2, max: 25, step: 1, group: "Besoins"),
        .number("tstock", "Température de stockage", unit: "°C", 60, min: 50, max: 85, step: 1, group: "Besoins"),
        .choice("mode", "Mode de production", [
            Choice("accu", "Accumulation (chauffe-eau, ballon)"),
            Choice("semi", "Semi-instantané (échangeur + ballon tampon)")], "accu", group: "Production"),
        .number("tchauffe", "Durée de réchauffage (accumulation)", unit: "h", 8, min: 0.5, max: 24, step: 0.5, group: "Production",
                help: "8 h en heures creuses pour un chauffe-eau électrique"),
        .number("partpointe", "Part du besoin journalier dans la pointe", unit: "%", 30, min: 5, max: 100, step: 5, group: "Production",
                help: "Semi-instantané : fraction puisée pendant l'heure de pointe (25 à 40 % en logement)"),
        .number("dureepointe", "Durée de la pointe", unit: "min", 60, min: 5, max: 240, step: 5, group: "Production"),
        .number("marge", "Coefficient d'utilisation du ballon", unit: "", 0.9, min: 0.6, max: 1, step: 0.05, group: "Production",
                help: "Volume réellement utilisable (stratification) : 0,85 à 0,95"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let n = i.num("occupants")
        let bp = i.num("besoinpers")
        let tef = i.num("tef"), ts = i.num("tstock")
        guard n > 0, bp > 0 else { return .failure("Occupants et besoin par personne doivent être positifs.") }
        guard ts > tef + 5 else { return .failure("La température de stockage doit dépasser nettement celle de l'eau froide.") }
        let cu = i.num("marge")
        guard cu > 0 else { return .failure("Le coefficient d'utilisation doit être positif.") }
        let b60 = n * bp                                   // L/j à 60 °C
        let bTs = b60 * (60 - tef) / (ts - tef)            // ramené à la température de stockage
        let eJour = 1.163 * b60 * (60 - tef) / 1000        // kWh/j
        let semi = i.str("mode") == "semi"

        var vol = 0.0, puissance = 0.0
        var steps: [Step] = [
            Step(label: "Besoin journalier à 60 °C", formula: "B60 = n × besoin par personne",
                 substituted: "B60 = \(Fmt.n(n, 0)) × \(Fmt.n(bp, 0))",
                 result: "B60 = \(Fmt.n(b60, 0)) L/j"),
            Step(label: "Énergie journalière", formula: "E = 1,163 × B60 × (60 − Tef) / 1000",
                 substituted: "E = 1,163 × \(Fmt.n(b60, 0)) × (60 − \(Fmt.n(tef, 0))) / 1000",
                 result: "E = \(Fmt.n(eJour, 2)) kWh/j"),
        ]
        let tc = i.num("tchauffe")
        if !semi {
            guard tc > 0 else { return .failure("La durée de réchauffage doit être positive.") }
            vol = bTs / cu
            puissance = 1.163 * vol * (ts - tef) / (1000 * tc)
            steps += [
                Step(label: "Volume de stockage (accumulation)", formula: "V = B60 × (60 − Tef)/(Ts − Tef) / Cu",
                     substituted: "V = \(Fmt.n(b60, 0)) × \(Fmt.n(60 - tef, 0))/\(Fmt.n(ts - tef, 0)) / \(Fmt.n(cu, 2))",
                     result: "V = \(Fmt.n(vol, 0)) L"),
                Step(label: "Puissance de réchauffage", formula: "P = 1,163 × V × (Ts − Tef) / (1000 × t)",
                     substituted: "P = 1,163 × \(Fmt.n(vol, 0)) × \(Fmt.n(ts - tef, 0)) / (1000 × \(Fmt.n(tc, 1)))",
                     result: "P = \(Fmt.n(puissance, 2)) kW"),
            ]
        } else {
            let part = i.num("partpointe") / 100
            let dp = i.num("dureepointe") / 60             // h
            guard part > 0, dp > 0 else { return .failure("Part et durée de pointe doivent être positives.") }
            let bPointe = b60 * part                        // L à 60 °C pendant la pointe
            // Puissance : couvre la pointe en (durée de pointe) ; ballon tampon = 1/3 du volume de pointe ramené à Ts
            puissance = 1.163 * bPointe * (60 - tef) / (1000 * dp)
            vol = bPointe * (60 - tef) / (ts - tef) / 3 / cu
            steps += [
                Step(label: "Volume puisé pendant la pointe", formula: "Vp = B60 × part de pointe",
                     substituted: "Vp = \(Fmt.n(b60, 0)) × \(Fmt.n(part, 2))",
                     result: "Vp = \(Fmt.n(bPointe, 0)) L à 60 °C en \(Fmt.n(dp * 60, 0)) min"),
                Step(label: "Puissance semi-instantanée", formula: "P = 1,163 × Vp × (60 − Tef) / (1000 × durée de pointe)",
                     substituted: "P = 1,163 × \(Fmt.n(bPointe, 0)) × \(Fmt.n(60 - tef, 0)) / (1000 × \(Fmt.n(dp, 2)))",
                     result: "P = \(Fmt.n(puissance, 2)) kW"),
                Step(label: "Ballon tampon", formula: "V = Vp × (60 − Tef)/(Ts − Tef) / 3 / Cu",
                     substituted: "V = \(Fmt.n(bPointe, 0)) × \(Fmt.n(60 - tef, 0))/\(Fmt.n(ts - tef, 0)) / 3 / \(Fmt.n(cu, 2))",
                     result: "V = \(Fmt.n(vol, 0)) L"),
            ]
        }
        guard puissance > 0 else { return .failure("Puissance nulle : vérifier les données.") }
        let tChauffe = 1.163 * vol * (ts - tef) / (1000 * puissance)   // h, du froid à Ts
        steps.append(Step(label: "Temps de chauffe complet du ballon", formula: "t = 1,163 × V × (Ts − Tef) / (1000 × P)",
                          substituted: "t = 1,163 × \(Fmt.n(vol, 0)) × \(Fmt.n(ts - tef, 0)) / (1000 × \(Fmt.n(puissance, 2)))",
                          result: "t = \(Fmt.n(tChauffe, 2)) h"))
        let ballons: [Double] = [50, 75, 100, 150, 200, 250, 300, 500, 750, 1000, 1500, 2000, 3000]
        let retenu = ballons.first { $0 >= vol }

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Volume de ballon", value: Fmt.n(vol, 0), unit: "L", highlight: true),
            KeyResult(label: "Ballon du commerce", value: retenu == nil ? "> 3 000 L (plusieurs ballons)" : Fmt.n(retenu!, 0) + " L"),
            KeyResult(label: "Puissance de réchauffage", value: Fmt.n(puissance, 2), unit: "kW"),
            KeyResult(label: "Besoin journalier à 60 °C", value: Fmt.n(b60, 0), unit: "L/j"),
            KeyResult(label: "Besoin ramené à \(Fmt.n(ts, 0)) °C", value: Fmt.n(bTs, 0), unit: "L/j"),
            KeyResult(label: "Énergie utile journalière", value: Fmt.n(eJour, 2), unit: "kWh/j"),
            KeyResult(label: "Énergie utile annuelle", value: Fmt.n(eJour * 365, 0), unit: "kWh/an"),
            KeyResult(label: "Temps de chauffe complet", value: Fmt.n(tChauffe, 1), unit: "h"),
        ]
        r.checks = [
            checkGE("Température de stockage (arrêté du 30/11/2005)", ts, 55, unit: "°C", decimals: 0),
            Check(label: "Temps de chauffe", computed: Fmt.u(tChauffe, "h", 1),
                  limit: semi ? "≤ 2 h conseillé en semi-instantané" : "≤ durée de chauffe disponible (\(Fmt.n(tc, 1)) h)",
                  status: semi ? (tChauffe <= 2 ? .ok : .warning) : (tChauffe <= tc + 0.01 ? .ok : .fail)),
            Check(label: "Besoin par personne", computed: Fmt.u(bp, "L/j", 0), limit: "40 à 60 L/j à 60 °C en logement",
                  status: bp >= 30 && bp <= 80 ? .ok : .warning),
        ]
        r.steps = steps
        r.tables = [ResultTable(title: "Ballons standards",
                                headers: ["Volume (L)", "Personnes couvertes à \(Fmt.n(bp, 0)) L/j", "Temps de chauffe (h)"],
                                rows: ballons.prefix(10).map { v in
                                    [Fmt.n(v, 0), Fmt.n(v * cu * (ts - tef) / (60 - tef) / bp, 1),
                                     Fmt.n(1.163 * v * (ts - tef) / (1000 * puissance), 1)]
                                },
                                highlightRow: retenu == nil ? nil : ballons.firstIndex { $0 == retenu! })]
        r.notes = [
            "Repères logement (50 L à 60 °C/pers/j) : 100 L pour 1 à 2 personnes, 150 à 200 L pour 3 à 4, 250 à 300 L pour 5 à 6.",
            "Un mitigeur thermostatique en sortie de production ou aux points de puisage limite l'eau distribuée à 50 °C dans les pièces destinées à la toilette (arrêté du 30/11/2005).",
            "Ajouter les pertes statiques du ballon (Cr ≈ 0,15 à 0,25 kWh/24 h/K selon le volume) et celles du bouclage éventuel (voir « Bouclage ECS »).",
        ]
        return r
    }
}

// MARK: - 13. Adoucisseur

struct Adoucisseur: Calculator {
    let id = "plomb.adoucisseur"
    let title = "Adoucisseur d'eau"
    let category = Cat.plomberie
    let summary = "Volume de résine, autonomie entre deux régénérations et consommation de sel d'un adoucisseur selon la dureté de l'eau et la consommation."
    let references = ["NF EN 14743 (2007) — adoucisseurs pour le traitement de l'eau à l'intérieur des bâtiments",
                      "NF DTU 60.11 P1-1 — traitement de l'eau, dureté résiduelle de 8 à 15 °f recommandée",
                      "Arrêté du 11 janvier 2007 — limites et références de qualité de l'eau distribuée",
                      "DTU 60.1 / règles de l'art : by-pass et mitigeur de dureté, interdiction d'adoucir l'eau de boisson sous 8 °f"]
    let limits = ["Capacité d'échange de la résine cationique forte : 5 à 6 °f·m³ par litre de résine selon la dose de sel (saisie).",
                  "L'eau adoucie est mélangée à l'eau brute pour obtenir la dureté résiduelle visée (vanne de mitigeage).",
                  "Consommation de sel indicative : 120 à 200 g de NaCl par litre de résine et par régénération.",
                  "Ne traite pas la déferrisation ni les eaux à fort taux de fer/manganèse (prétraitement nécessaire)."]

    var fields: [Field] {[
        .number("thin", "Dureté de l'eau brute TH", unit: "°f", 35, min: 1, max: 100, step: 1, group: "Eau"),
        .number("thout", "Dureté résiduelle visée", unit: "°f", 12, min: 0, max: 30, step: 1, group: "Eau",
                help: "8 à 15 °f recommandé ; jamais moins de 8 °f sur l'eau de boisson"),
        .number("occupants", "Nombre d'occupants", unit: "", 4, min: 1, max: 500, step: 1, group: "Consommation"),
        .number("conso", "Consommation par personne", unit: "L/j", 150, min: 20, max: 500, step: 10, group: "Consommation"),
        .number("partadoucie", "Part de l'eau traitée", unit: "%", 100, min: 10, max: 100, step: 5, group: "Consommation",
                help: "Inférieur à 100 % si l'arrosage ou un robinet d'eau brute contourne l'adoucisseur"),
        .number("autonomie", "Autonomie visée entre régénérations", unit: "j", 3, min: 1, max: 30, step: 1, group: "Résine"),
        .number("capacite", "Capacité d'échange de la résine", unit: "°f·m³/L", 5, min: 3, max: 7, step: 0.5, group: "Résine",
                help: "≈ 5 °f·m³/L à 120–150 g de sel par litre de résine"),
        .number("sel", "Dose de sel par régénération", unit: "g/L résine", 150, min: 80, max: 300, step: 10, group: "Résine"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let thin = i.num("thin"), thout = i.num("thout")
        guard thin > 0 else { return .failure("La dureté de l'eau brute doit être positive.") }
        guard thout < thin else { return .failure("La dureté résiduelle doit être inférieure à la dureté de l'eau brute.") }
        let cap = i.num("capacite")
        guard cap > 0 else { return .failure("La capacité d'échange doit être positive.") }
        let qJour = i.num("occupants") * i.num("conso") * i.num("partadoucie") / 100 / 1000   // m³/j
        guard qJour > 0 else { return .failure("La consommation journalière doit être positive.") }

        // Mitigeage : fraction x d'eau passant par la résine (sortie 0 °f) : x = (THin − THout)/THin
        let x = (thin - thout) / thin
        let qResine = qJour * x                        // m³/j réellement adoucis
        let chargeJour = qResine * thin                // °f·m³/j
        let aut = i.num("autonomie")
        let vResCalc = chargeJour * aut / cap          // L de résine
        let resines: [Double] = [8, 10, 12, 15, 20, 25, 30, 40, 50, 60, 75, 100, 125, 150, 200]
        let vRes = resines.first { $0 >= vResCalc } ?? vResCalc
        let capCycle = vRes * cap                      // °f·m³ par cycle
        let volCycle = capCycle / thin                 // m³ adoucis (sortie 0 °f) par cycle
        let volDistribue = volCycle / max(x, 1e-6)     // m³ distribués après mitigeage
        let autReelle = capCycle / max(chargeJour, 1e-9)
        let selCycle = vRes * i.num("sel") / 1000      // kg
        let selAn = selCycle * 365 / max(autReelle, 0.1)
        let eauRegen = vRes * 6 / 1000                 // ≈ 6 L d'eau par litre de résine et par régénération (m³)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Volume de résine", value: Fmt.n(vRes, 0), unit: "L", highlight: true),
            KeyResult(label: "Volume de résine calculé", value: Fmt.n(vResCalc, 1), unit: "L"),
            KeyResult(label: "Autonomie réelle", value: Fmt.n(autReelle, 1), unit: "j"),
            KeyResult(label: "Volume distribué entre régénérations", value: Fmt.n(volDistribue, 2), unit: "m³"),
            KeyResult(label: "Consommation d'eau traitée", value: Fmt.n(qJour * 1000, 0), unit: "L/j"),
            KeyResult(label: "Fraction passant par la résine", value: Fmt.pct(100 * x, 0)),
            KeyResult(label: "Sel par régénération", value: Fmt.n(selCycle, 2), unit: "kg"),
            KeyResult(label: "Consommation annuelle de sel", value: Fmt.n(selAn, 0), unit: "kg/an"),
            KeyResult(label: "Eau de régénération par cycle", value: Fmt.n(eauRegen * 1000, 0), unit: "L"),
        ]
        r.checks = [
            Check(label: "Dureté résiduelle (DTU 60.11 / bonnes pratiques)", computed: Fmt.u(thout, "°f", 0),
                  limit: "8 à 15 °f", status: thout >= 8 && thout <= 15 ? .ok : (thout < 8 ? .fail : .warning)),
            Check(label: "Intérêt de l'adoucissement", computed: Fmt.u(thin, "°f", 0),
                  limit: "> 25 °f (eau dure)", status: thin > 25 ? .ok : .info),
            checkGE("Autonomie réelle ≥ autonomie visée", autReelle, aut, unit: "j", decimals: 1),
            Check(label: "Régénérations par an", computed: Fmt.n(365 / max(autReelle, 0.1), 0),
                  limit: "≥ 1 tous les 4 jours conseillé pour l'hygiène de la résine",
                  status: autReelle <= 4 ? .ok : .warning),
        ]
        r.steps = [
            Step(label: "Consommation traitée", formula: "Q = n × conso × part traitée",
                 substituted: "Q = \(Fmt.n(i.num("occupants"), 0)) × \(Fmt.n(i.num("conso"), 0)) × \(Fmt.n(i.num("partadoucie") / 100, 2))",
                 result: "Q = \(Fmt.n(qJour * 1000, 0)) L/j"),
            Step(label: "Fraction adoucie (mitigeage)", formula: "x = (THe − THs) / THe",
                 substituted: "x = (\(Fmt.n(thin, 0)) − \(Fmt.n(thout, 0))) / \(Fmt.n(thin, 0))",
                 result: "x = \(Fmt.n(x, 3))"),
            Step(label: "Charge en dureté à fixer", formula: "C = Q × x × THe",
                 substituted: "C = \(Fmt.n(qJour, 3)) × \(Fmt.n(x, 3)) × \(Fmt.n(thin, 0))",
                 result: "C = \(Fmt.n(chargeJour, 2)) °f·m³/j"),
            Step(label: "Volume de résine", formula: "Vr = C × autonomie / capacité d'échange",
                 substituted: "Vr = \(Fmt.n(chargeJour, 2)) × \(Fmt.n(aut, 0)) / \(Fmt.n(cap, 1))",
                 result: "Vr = \(Fmt.n(vResCalc, 1)) L → \(Fmt.n(vRes, 0)) L"),
            Step(label: "Autonomie réelle", formula: "A = Vr × capacité / C",
                 substituted: "A = \(Fmt.n(vRes, 0)) × \(Fmt.n(cap, 1)) / \(Fmt.n(chargeJour, 2))",
                 result: "A = \(Fmt.n(autReelle, 1)) j"),
            Step(label: "Consommation de sel", formula: "S = Vr × dose × 365 / A",
                 substituted: "S = \(Fmt.n(vRes, 0)) × \(Fmt.n(i.num("sel") / 1000, 3)) × 365 / \(Fmt.n(autReelle, 1))",
                 result: "S = \(Fmt.n(selAn, 0)) kg/an"),
        ]
        r.notes = [
            "1 °f = 10 mg/L de CaCO₃ = 4 mg/L de Ca ; 1 °dH (allemand) = 1,79 °f.",
            "Installer un by-pass, un disconnecteur ou clapet contrôlable (NF EN 1717) et un robinet de prise d'eau brute pour la boisson si la dureté résiduelle est faible.",
            "La régénération est déclenchée au volume (vanne volumétrique) de préférence au temps : programmer \(Fmt.n(volDistribue, 2)) m³ entre deux régénérations.",
            "Une régénération au moins tous les 4 jours limite la prolifération bactérienne dans la résine (recommandation NF EN 14743).",
        ]
        return r
    }
}
