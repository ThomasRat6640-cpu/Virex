import Foundation

enum FroidModules {
    static let all: [any Calculator] = [FroidChambreRapide(), FroidChambreDetail()]
}

// MARK: - Air humide (corrélations du tableur de cours, pression 1 000 hPa)

private enum AirF {
    static let p = 100_000.0
    /// Pression de vapeur saturante (Pa).
    static func psat(_ t: Double) -> Double {
        if t >= -0.1 { return 611 * exp(0.07257 * t - 0.0002937 * t * t + 9.81e-7 * pow(t, 3) - 1.901e-9 * pow(t, 4)) }
        if t > -10.1 { return 614.97 * exp(0.086 * t) }
        return 261.42 * exp(0.0927 * (t + 10))
    }
}

/// État d'un air humide : teneur en eau (kg/kg), enthalpie (kJ/kg as), masse volumique (kg/m³).
private struct EtatF {
    let t, hr, w, h, rho: Double
    /// `tableur` : reproduit la conversion kcal du tableur (h × 860 × 4,18 / 3 600).
    init(_ t: Double, _ hr: Double, tableur: Bool = false) {
        self.t = t; self.hr = hr
        let pv = min(max(hr, 0), 100) / 100 * AirF.psat(t)
        w = 0.622 * pv / (AirF.p - pv)
        h = (1.006 * t + w * (2501 + 1.83 * t)) * (tableur ? 860 * 4.18 / 3600 : 1)
        rho = w <= 0 ? 1.293 * 273 / (273 + t) : (AirF.p / 287 - 132 * w / (0.622 + w)) / (273 + t)
    }
}

/// Apport de chaleur par ouverture de porte (W).
/// Formule du « Formulaire du froid » : Q = [8 + 0,067 ΔT] × τ × ρi × l × h × √(h (1 − ρe/ρi)) × (he − hi) × C,
/// τ en min/h. Le tableur de cours divise en plus par 3,6 et place C sous la racine.
private func apportPorte(ext: EtatF, int: EtatF, largeur: Double, hauteur: Double, secondesParHeure: Double,
                         c: Double, tableur: Bool) -> Double {
    let dRho = 1 - ext.rho / int.rho
    guard dRho > 0, ext.h > int.h, largeur > 0, hauteur > 0, secondesParHeure > 0 else { return 0 }
    let base = (8 + 0.067 * (ext.t - int.t)) * secondesParHeure / 60 * int.rho * largeur * hauteur
    if tableur { return base * (hauteur * dRho * c).squareRoot() / 3600 * (ext.h - int.h) * 1000 }
    return base * (hauteur * dRho).squareRoot() * (ext.h - int.h) * c
}

private let dispositifsPorte: [(id: String, nom: String, c: Double)] = [
    ("aucun", "Aucun dispositif", 1), ("souple", "Rideau souple à lanières (peu efficace)", 0.5), ("air", "Rideau d'air (très efficace)", 0.25),
]

// MARK: - Chambre froide : estimation rapide

struct FroidChambreRapide: Calculator {
    let id = "froid.chambre-rapide"
    let title = "Chambre froide — estimation rapide"
    let category = Cat.froid
    let summary = "Puissance frigorifique estimée d'après le volume de la chambre, avec l'apport par ouverture de porte."
    let references = ["Méthode de pré-dimensionnement par ratio au volume : P = a × V^b (tableur de cours « Détermination de la puissance frigorifique », feuille « Calcul rapide »)",
                      "Apport par ouverture de porte : formule du Formulaire du froid (P. Rapin, P. Jacquard)"]
    let limits = ["Estimation d'avant-projet : elle ne tient pas compte de l'isolation réelle, des denrées ni de l'occupation",
                  "Pour un chiffrage, utiliser le bilan détaillé par parois",
                  "Apport de porte calculé en W avec le temps d'ouverture en min/h ; le tableur de cours divise ce terme par 3,6"]

    private static let types: [(id: String, nom: String, a: Double, b: Double)] = [
        ("pos", "Chambre froide positive", 300, 0.66),
        ("neg", "Chambre froide négative", 185, 0.73),
        ("loc", "Local réfrigéré", 350, 0.70),
    ]

    var fields: [Field] {[
        .choice("type", "Type d'installation", Self.types.map { Choice($0.id, $0.nom) }, "pos", group: "Installation"),
        .number("L", "Longueur", unit: "m", 10, min: 0.5, step: 0.5, group: "Dimensions de la pièce"),
        .number("l", "Largeur", unit: "m", 5, min: 0.5, step: 0.5, group: "Dimensions de la pièce"),
        .number("H", "Hauteur", unit: "m", 4, min: 0.5, step: 0.1, group: "Dimensions de la pièce"),
        .number("ti", "Température intérieure", unit: "°C", 4, min: -40, max: 20, step: 1, group: "Intérieur de la pièce"),
        .number("hri", "Hygrométrie intérieure", unit: "%", 20, min: 1, max: 100, step: 5, group: "Intérieur de la pièce"),
        .number("te", "Température extérieure", unit: "°C", 16, min: -20, max: 50, step: 1, group: "Extérieur de la pièce"),
        .number("hre", "Hygrométrie extérieure", unit: "%", 50, min: 1, max: 100, step: 5, group: "Extérieur de la pièce"),
        .number("dh", "Hauteur de la porte", unit: "m", 3, min: 0.5, step: 0.1, group: "Porte"),
        .number("dl", "Largeur de la porte", unit: "m", 1.5, min: 0.3, step: 0.1, group: "Porte"),
        .number("dt", "Temps d'ouverture de la porte", unit: "s/h", 5, min: 0, max: 3600, step: 5, group: "Porte",
                help: "Durée cumulée d'ouverture pendant une heure"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let L = i.num("L"), l = i.num("l"), H = i.num("H"), ti = i.num("ti"), te = i.num("te")
        guard L > 0, l > 0, H > 0 else { return .failure("Les dimensions de la pièce doivent être positives.") }
        guard te >= ti else { return .failure("La température extérieure doit être supérieure à la température intérieure.") }
        let V = L * l * H
        let ty = Self.types.first { $0.id == i.str("type") } ?? Self.types[0]
        let ext = EtatF(te, i.num("hre")), int = EtatF(ti, i.num("hri"))
        let pVol = ty.a * pow(V, ty.b)
        let pPorte = apportPorte(ext: ext, int: int, largeur: i.num("dl"), hauteur: i.num("dh"),
                                 secondesParHeure: i.num("dt"), c: 1, tableur: false)
        let P = (pVol + pPorte) / 1000

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Puissance frigorifique", value: Fmt.n(P, 2), unit: "kW", highlight: true),
            KeyResult(label: "Dont ouverture de porte", value: Fmt.n(pPorte, 0), unit: "W"),
            KeyResult(label: "Volume de la pièce", value: Fmt.n(V, 1), unit: "m³"),
            KeyResult(label: "Ratio", value: Fmt.n(P * 1000 / V, 0), unit: "W/m³"),
        ]
        r.steps = [
            Step(label: "Puissance selon le volume (\(ty.nom.lowercased()))", formula: "P = \(Fmt.n(ty.a, 0)) × V^\(Fmt.n(ty.b, 2))",
                 substituted: "P = \(Fmt.n(ty.a, 0)) × \(Fmt.n(V, 1))^\(Fmt.n(ty.b, 2))", result: "P = \(Fmt.n(pVol, 0)) W"),
            Step(label: "Air extérieur et intérieur", formula: "W = 0,622 pv / (p − pv) ; h = 1,006 T + W (2501 + 1,83 T)",
                 substituted: "ext. \(Fmt.n(te, 1)) °C / \(Fmt.n(ext.hr, 0)) % ; int. \(Fmt.n(ti, 1)) °C / \(Fmt.n(int.hr, 0)) %",
                 result: "he = \(Fmt.n(ext.h, 1)) kJ/kg, ρe = \(Fmt.n(ext.rho, 3)) kg/m³ ; hi = \(Fmt.n(int.h, 1)) kJ/kg, ρi = \(Fmt.n(int.rho, 3)) kg/m³"),
            Step(label: "Ouverture de la porte", formula: "Q = [8 + 0,067 ΔT] × τ × ρi × l × h × √(h (1 − ρe/ρi)) × (he − hi)",
                 substituted: "ΔT = \(Fmt.n(te - ti, 1)) K ; τ = \(Fmt.n(i.num("dt") / 60, 3)) min/h ; porte \(Fmt.n(i.num("dl"), 2)) × \(Fmt.n(i.num("dh"), 2)) m",
                 result: "Q = \(Fmt.n(pPorte, 0)) W"),
            Step(label: "Puissance frigorifique", formula: "P totale = P volume + Q porte",
                 substituted: "\(Fmt.n(pVol, 0)) + \(Fmt.n(pPorte, 0))", result: "P = \(Fmt.n(P, 2)) kW"),
        ]
        r.tables = [ResultTable(title: "Comparaison des types d'installation pour \(Fmt.n(V, 1)) m³",
                                headers: ["Type", "Formule", "Puissance", "Ratio"],
                                rows: Self.types.map { t in
                                    let p = t.a * pow(V, t.b) + pPorte
                                    return [t.nom, "\(Fmt.n(t.a, 0)) × V^\(Fmt.n(t.b, 2))", Fmt.u(p / 1000, "kW", 2), Fmt.u(p / V, "W/m³", 0)]
                                }, highlightRow: Self.types.firstIndex { $0.id == ty.id })]
        let amb = Fig.Side(name: "Ext.", t: te)
        r.figures = [Fig.coldRoomPlan(L: L, l: l, H: H, ti: ti, hri: int.hr,
                                      sides: [Fig.Side(name: "Extérieur", t: te), amb, amb, amb],
                                      doorW: i.num("dl"), doorH: i.num("dh"))]
        r.notes = ["Ordre de grandeur usuel : 40 à 80 W/m³ en chambre positive, 60 à 120 W/m³ en négative, selon le volume."]
        return r
    }
}

// MARK: - Chambre froide : bilan détaillé

private struct MatF {
    let id: String, nom: String, lambda: Double
}
/// Conductivités du tableur de cours (W/(m·K)). « PU/PIR récent » est ajouté (valeur usuelle des panneaux sandwich actuels).
private let materiauxF: [MatF] = [
    MatF(id: "alu", nom: "Aluminium", lambda: 230),
    MatF(id: "acier", nom: "Acier", lambda: 50),
    MatF(id: "pu", nom: "Mousse de polyuréthane", lambda: 0.029),
    MatF(id: "pir", nom: "Mousse PU/PIR récente", lambda: 0.023),
    MatF(id: "pse", nom: "Polystyrène expansé", lambda: 0.043),
    MatF(id: "xps", nom: "Polystyrène extrudé", lambda: 0.032),
    MatF(id: "pvc", nom: "Mousse de PVC", lambda: 0.032),
    MatF(id: "beton", nom: "Béton plein", lambda: 1.5),
    MatF(id: "dalle", nom: "Dalle béton", lambda: 1.279),
    MatF(id: "predalle", nom: "Pré-dalle béton", lambda: 1.279),
    MatF(id: "chape", nom: "Chape", lambda: 1.924),
    MatF(id: "pavage", nom: "Pavage", lambda: 1.05),
    MatF(id: "bitume", nom: "Bitume", lambda: 0.16),
    MatF(id: "platre", nom: "Plâtre", lambda: 0.35),
    MatF(id: "bois_r", nom: "Bois résineux", lambda: 0.15),
    MatF(id: "bois_f", nom: "Bois feuillu", lambda: 0.23),
    MatF(id: "granite", nom: "Granite", lambda: 3.5),
    MatF(id: "verre", nom: "Verre", lambda: 1.15),
]
private let choixMateriauxF: [Choice] = [Choice("none", "— (pas de couche)")]
    + materiauxF.map { Choice($0.id, "\($0.nom) (λ \(Fmt.n($0.lambda, 3)))") }

private struct ParoiDef {
    let key: String, nom: String, groupe: String
    let sol: Bool
    let ext: String
    let couches: [(String, Double)]   // matériau, épaisseur en mm (de la chambre vers l'extérieur)
}
private let sandwichPSE: [(String, Double)] = [("alu", 0.3), ("pse", 100), ("alu", 0.3)]
private let paroisF: [ParoiDef] = [
    ParoiDef(key: "a", nom: "Mur A", groupe: "Mur A — composition", sol: false, ext: "air", couches: [("alu", 0.3), ("pu", 100), ("alu", 0.3)]),
    ParoiDef(key: "b", nom: "Mur B", groupe: "Mur B — composition", sol: false, ext: "air", couches: sandwichPSE),
    ParoiDef(key: "c", nom: "Mur C", groupe: "Mur C — composition", sol: false, ext: "air", couches: sandwichPSE),
    ParoiDef(key: "d", nom: "Mur D", groupe: "Mur D (porte) — composition", sol: false, ext: "air", couches: sandwichPSE),
    ParoiDef(key: "p", nom: "Plafond", groupe: "Plafond — composition", sol: false, ext: "local", couches: sandwichPSE),
    ParoiDef(key: "s", nom: "Plancher", groupe: "Plancher — composition", sol: true, ext: "sol",
             couches: [("chape", 50), ("dalle", 100), ("xps", 100), ("bitume", 15), ("predalle", 150)]),
]

/// Denrées du tableur de cours : température de congélation (°C), cp avant congélation (kJ/(kg·K)),
/// chaleur latente (kJ/kg), cp après congélation (kJ/(kg·K)).
private struct DenreeF {
    let id: String, nom: String, tc: Double, cp1: Double, lf: Double, cp2: Double
}
private let denreesF: [DenreeF] = [
    DenreeF(id: "agneau", nom: "Agneau", tc: -1.5, cp1: 3.0, lf: 215, cp2: 1.8),
    DenreeF(id: "bananes", nom: "Bananes", tc: -1, cp1: 3.47, lf: 251, cp2: 1.76),
    DenreeF(id: "beurre", nom: "Beurre", tc: 15.5, cp1: 2.3, lf: 197, cp2: 1.42),
    DenreeF(id: "boeuf", nom: "Bœuf", tc: -1.5, cp1: 3.25, lf: 225, cp2: 1.7),
    DenreeF(id: "carottes", nom: "Carottes", tc: -1.4, cp1: 3.77, lf: 276, cp2: 1.93),
    DenreeF(id: "chouxfleurs", nom: "Choux-fleurs", tc: -1.06, cp1: 3.89, lf: 307, cp2: 1.97),
    DenreeF(id: "epinards", nom: "Épinards", tc: -0.75, cp1: 3.94, lf: 307, cp2: 2.01),
    DenreeF(id: "lait", nom: "Lait", tc: -0.56, cp1: 3.85, lf: 293, cp2: 1.93),
    DenreeF(id: "oeufs", nom: "Œufs", tc: -1, cp1: 3.18, lf: 226, cp2: 1.67),
    DenreeF(id: "pommes", nom: "Pommes", tc: -2, cp1: 3.85, lf: 281, cp2: 1.88),
    DenreeF(id: "porc", nom: "Porc", tc: -1.5, cp1: 2.15, lf: 123, cp2: 1.32),
    DenreeF(id: "tomates", nom: "Tomates", tc: -0.56, cp1: 3.98, lf: 311, cp2: 2.01),
    DenreeF(id: "veau", nom: "Veau", tc: -1.5, cp1: 3.08, lf: 222, cp2: 1.68),
    DenreeF(id: "volaille", nom: "Volaille", tc: -2.8, cp1: 3.15, lf: 247, cp2: 1.71),
]

struct FroidChambreDetail: Calculator {
    let id = "froid.chambre-detail"
    let title = "Chambre froide — bilan détaillé par parois"
    let category = Cat.froid
    let summary = "Bilan thermique complet d'une chambre froide : six parois multicouches, renouvellement d'air, porte, éclairage, personnel, machines et denrées. Donne l'énergie sur 24 h et la puissance frigorifique à installer."
    let references = ["Tableur de cours « Détermination de la puissance frigorifique d'une chambre froide », feuille « Calcul précis »",
                      "Formulaire du froid (P. Rapin, P. Jacquard) : bilan frigorifique, apport par ouverture de porte",
                      "Transmission par les parois : k = 1 / (1/hi + Σ e/λ + 1/he)",
                      "Règle usuelle d'isolation : flux ≤ 8 W/m² en chambre positive, ≤ 6 W/m² en chambre négative"]
    let limits = ["Conductivités et propriétés des denrées reprises du tableur de cours : à confronter aux fiches des fabricants et aux tables ASHRAE pour un dossier réel",
                  "Chaleur de respiration des fruits et légumes, dégivrage et ventilateurs d'évaporateur non détaillés : ils sont couverts par la marge",
                  "Calcul corrigé : trois écarts avec le tableur de cours (denrées, porte, temps de marche), listés dans les remarques",
                  "Air humide à la pression de 1 000 hPa"]

    var collapsedGroups: [String] { paroisF.dropFirst().map(\.groupe) }

    var fields: [Field] {
        var f: [Field] = [
            .number("L", "Longueur", unit: "m", 10, min: 0.5, step: 0.5, group: "Chambre froide", help: "Côté des murs A et C"),
            .number("l", "Largeur", unit: "m", 5, min: 0.5, step: 0.5, group: "Chambre froide", help: "Côté des murs B et D"),
            .number("H", "Hauteur", unit: "m", 4, min: 0.5, step: 0.1, group: "Chambre froide"),
            .number("ti", "Température de la chambre", unit: "°C", 6, min: -40, max: 20, step: 1, group: "Chambre froide"),
            .number("hri", "Hygrométrie de la chambre", unit: "%", 80, min: 1, max: 100, step: 5, group: "Chambre froide"),
            .number("ta", "Température côté mur A", unit: "°C", 25, min: -30, max: 60, step: 1, group: "Ambiances autour de la chambre"),
            .number("tb", "Température côté mur B", unit: "°C", 21, min: -30, max: 60, step: 1, group: "Ambiances autour de la chambre"),
            .number("tc", "Température côté mur C", unit: "°C", 20, min: -30, max: 60, step: 1, group: "Ambiances autour de la chambre"),
            .number("td", "Température côté mur D (porte)", unit: "°C", 20, min: -30, max: 60, step: 1, group: "Ambiances autour de la chambre"),
            .number("hrd", "Hygrométrie côté porte", unit: "%", 70, min: 1, max: 100, step: 5, group: "Ambiances autour de la chambre"),
            .number("tp", "Température au-dessus du plafond", unit: "°C", 16, min: -30, max: 70, step: 1, group: "Ambiances autour de la chambre"),
            .number("ts", "Température du sol", unit: "°C", 15, min: -10, max: 30, step: 1, group: "Ambiances autour de la chambre"),
        ]
        for p in paroisF {
            if !p.sol {
                f.append(.choice("ext_\(p.key)", "Côté extérieur", [Choice("air", "Au contact de l'air extérieur (h = 30)"),
                                                                     Choice("local", "Au contact d'un autre local (h = 8)")], p.ext, group: p.groupe))
            }
            f.append(.choice("int_\(p.key)", "Côté chambre", [Choice("nat", "Convection naturelle (h = 8)"),
                                                               Choice("meca", "Ventilation mécanique (h = 17)")], "nat", group: p.groupe))
            for k in 1...5 {
                let d = k <= p.couches.count ? p.couches[k - 1] : ("none", 0)
                f.append(.choice("m_\(p.key)\(k)", "Couche \(k)" + (k == 1 ? " (côté chambre)" : ""), choixMateriauxF, d.0, group: p.groupe))
                f.append(.number("e_\(p.key)\(k)", "Épaisseur couche \(k)", unit: "mm", d.1, min: 0, step: 1, group: p.groupe))
            }
        }
        f += [
            .number("tan", "Température de l'air neuf", unit: "°C", 16, min: -30, max: 50, step: 1, group: "Renouvellement d'air"),
            .number("hran", "Hygrométrie de l'air neuf", unit: "%", 70, min: 1, max: 100, step: 5, group: "Renouvellement d'air"),
            .number("nvol", "Renouvellements par jour (0 = automatique)", unit: "vol/j", 0, min: 0, max: 300, step: 1, group: "Renouvellement d'air",
                    help: "Automatique : n = 70 / √V"),
            .number("dl", "Largeur de la porte", unit: "m", 1.5, min: 0.3, step: 0.1, group: "Porte"),
            .number("dh", "Hauteur de la porte", unit: "m", 3, min: 0.5, step: 0.1, group: "Porte"),
            .number("dt", "Temps d'ouverture", unit: "s/h", 5, min: 0, max: 3600, step: 5, group: "Porte", help: "Durée cumulée d'ouverture pendant une heure"),
            .choice("disp", "Dispositif contre les pertes", dispositifsPorte.map { Choice($0.id, $0.nom) }, "aucun", group: "Porte"),
            .number("en", "Éclairage normal", unit: "W/m²", 6, min: 0, step: 0.5, group: "Éclairage"),
            .number("hn", "Durée de l'éclairage normal", unit: "h/j", 10, min: 0, max: 24, step: 1, group: "Éclairage"),
            .number("er", "Éclairage réduit", unit: "W/m²", 0.6, min: 0, step: 0.1, group: "Éclairage"),
            .number("hrd2", "Durée de l'éclairage réduit", unit: "h/j", 14, min: 0, max: 24, step: 1, group: "Éclairage"),
            .number("np", "Nombre de personnes", unit: "", 3, min: 0, step: 1, group: "Personnel et matériel"),
            .number("hp", "Présence du personnel", unit: "h/j", 10, min: 0, max: 24, step: 1, group: "Personnel et matériel"),
            .number("pm", "Puissance dégagée par les machines", unit: "W", 500, min: 0, step: 50, group: "Personnel et matériel",
                    help: "Chariots, moteurs, appareils dans la chambre"),
            .number("hm", "Fonctionnement des machines", unit: "h/j", 10, min: 0, max: 24, step: 1, group: "Personnel et matériel"),
        ]
        let defs: [(String, Double, Double)] = [("beurre", 200, 10), ("carottes", 100, 4), ("tomates", 150, 3), ("none", 0, 10), ("none", 0, 10)]
        for k in 1...5 {
            f.append(.choice("pn\(k)", "Produit \(k)", [Choice("none", "— (aucun)")] + denreesF.map { Choice($0.id, $0.nom) }, defs[k - 1].0, group: "Produits entrants"))
            f.append(.number("pq\(k)", "Quantité produit \(k)", unit: "kg/j", defs[k - 1].1, min: 0, step: 10, group: "Produits entrants"))
            f.append(.number("pt\(k)", "Température d'entrée produit \(k)", unit: "°C", defs[k - 1].2, min: -40, max: 80, step: 1, group: "Produits entrants"))
        }
        f += [
            .choice("methode", "Méthode de calcul", [Choice("physique", "Calcul corrigé (recommandé)"),
                                                     Choice("tableur", "Identique au tableur de cours")], "physique", group: "Groupe frigorifique"),
            .number("marche", "Temps de marche du compresseur", unit: "h/j", 18, min: 4, max: 24, step: 1, group: "Groupe frigorifique",
                    help: "Usuel : 16 à 18 h en chambre positive, 18 à 20 h en négative"),
            .number("marge", "Marge (dégivrage, ventilateurs)", unit: "%", 10, min: 0, max: 50, step: 5, group: "Groupe frigorifique"),
        ]
        return f
    }

    func isVisible(_ field: Field, _ i: Inputs) -> Bool {
        let id = field.id
        if id.hasPrefix("m_") || id.hasPrefix("e_") {
            let rest = id.dropFirst(2)
            guard let key = rest.first, let k = Int(String(rest.dropFirst())) else { return true }
            func choisi(_ j: Int) -> Bool { i.str("m_\(key)\(j)") != "none" }
            let visible = k == 1 || (1..<k).allSatisfy(choisi)
            return id.hasPrefix("m_") ? visible : visible && choisi(k)
        }
        if id.hasPrefix("pn") || id.hasPrefix("pq") || id.hasPrefix("pt"), let k = Int(String(id.dropFirst(2))) {
            func choisi(_ j: Int) -> Bool { i.str("pn\(j)") != "none" }
            let visible = k == 1 || (1..<k).allSatisfy(choisi)
            return id.hasPrefix("pn") ? visible : visible && choisi(k)
        }
        if id == "marche" || id == "marge" { return i.str("methode") != "tableur" }
        return true
    }

    private struct Paroi {
        let nom: String
        let aire, tExt, k: Double
        let couches: [(nom: String, e: Double, lambda: Double)]
        let hint: Double, hext: Double?
        let extNom: String
        var q: Double
    }

    func compute(_ i: Inputs) -> CalcResult {
        let L = i.num("L"), l = i.num("l"), H = i.num("H"), ti = i.num("ti")
        guard L > 0, l > 0, H > 0 else { return .failure("Les dimensions de la chambre doivent être positives.") }
        let tableur = i.str("methode") == "tableur"
        let V = L * l * H
        let aires: [String: Double] = ["a": L * H, "b": l * H, "c": L * H, "d": l * H, "p": L * l, "s": L * l]
        let temps: [String: Double] = ["a": i.num("ta"), "b": i.num("tb"), "c": i.num("tc"), "d": i.num("td"), "p": i.num("tp"), "s": i.num("ts")]

        // 1. Parois
        var parois: [Paroi] = []
        for p in paroisF {
            var couches: [(nom: String, e: Double, lambda: Double)] = []
            for k in 1...5 {
                let mid = i.str("m_\(p.key)\(k)")
                guard mid != "none", let m = materiauxF.first(where: { $0.id == mid }) else { break }
                let e = i.num("e_\(p.key)\(k)") / 1000
                guard e > 0 else { return .failure("\(p.nom), couche \(k) : l'épaisseur doit être positive.") }
                couches.append((m.nom, e, m.lambda))
            }
            guard !couches.isEmpty else { return .failure("\(p.nom) : choisir au moins une couche.") }
            let hint = i.str("int_\(p.key)") == "meca" ? 17.0 : 8.0
            let extId = i.str("ext_\(p.key)")
            let hext: Double? = p.sol ? nil : (extId == "local" ? 8.0 : 30.0)
            let R = 1 / hint + (hext.map { 1 / $0 } ?? 0) + couches.reduce(0) { $0 + $1.e / $1.lambda }
            let k = 1 / R
            let aire = aires[p.key] ?? 0, tExt = temps[p.key] ?? ti
            parois.append(Paroi(nom: p.nom, aire: aire, tExt: tExt, k: k, couches: couches, hint: hint, hext: hext,
                                extNom: p.sol ? "contact avec le sol" : (extId == "local" ? "autre local" : "air extérieur"),
                                q: k * aire * (tExt - ti)))
        }
        let qParois = parois.reduce(0) { $0 + $1.q }

        // 2. Renouvellement d'air
        let int = EtatF(ti, i.num("hri"), tableur: tableur)
        let neuf = EtatF(i.num("tan"), i.num("hran"), tableur: tableur)
        let nUser = i.num("nvol")
        let nVol = nUser > 0 ? nUser : 70 / V.squareRoot()
        let debit = nVol * V                                  // m³/j
        var qAir = debit / 86400 * neuf.rho * (neuf.h - int.h) * 1000
        if !tableur { qAir = max(0, qAir) }

        // 3. Porte
        let porteExt = EtatF(i.num("td"), i.num("hrd"), tableur: tableur)
        let disp = dispositifsPorte.first { $0.id == i.str("disp") } ?? dispositifsPorte[0]
        let qPorte = apportPorte(ext: porteExt, int: int, largeur: i.num("dl"), hauteur: i.num("dh"),
                                 secondesParHeure: i.num("dt"), c: disp.c, tableur: tableur)

        // 4. Éclairage
        let sol = L * l
        let pEclN = max(0, i.num("en")) * sol, pEclR = max(0, i.num("er")) * sol
        let eEcl = (pEclN * i.num("hn") + pEclR * i.num("hrd2")) / 1000          // kWh/j

        // 5. Personnel et machines
        let parPers = max(0, 270 - 6 * ti)
        let pPers = max(0, i.num("np")) * parPers, pMach = max(0, i.num("pm"))
        let ePers = (pPers * i.num("hp") + pMach * i.num("hm")) / 1000            // kWh/j

        // 6. Denrées
        var qProd = 0.0
        var rowsProd: [[String]] = []
        var stepsProd: [Step] = []
        for k in 1...5 {
            let pid = i.str("pn\(k)")
            guard pid != "none", let d = denreesF.first(where: { $0.id == pid }) else { break }
            let m = max(0, i.num("pq\(k)")), tin = i.num("pt\(k)")
            var q = 0.0          // kJ/kg
            var txt = ""
            if tableur {
                if tin < d.tc { q = d.cp2 * (tin - ti); txt = "cp congelé × (Te − Ti)" }
                else if tin == d.tc { q = d.lf + d.cp2 * (d.tc - ti); txt = "L + cp congelé × (Tc − Ti)" }
                else { q = d.cp1 * (tin - d.tc) + d.lf + d.cp2 * (d.tc - ti); txt = "cp × (Te − Tc) + L + cp congelé × (Tc − Ti)" }
            } else if tin <= ti {
                q = 0; txt = "produit déjà à la température de la chambre : aucun apport"
            } else if ti >= d.tc {
                if tin <= d.tc { q = d.cp2 * (tin - ti); txt = "cp congelé × (Te − Ti)" }
                else { q = d.cp1 * (tin - ti); txt = "cp × (Te − Ti), sans congélation" }
            } else {
                if tin > d.tc { q = d.cp1 * (tin - d.tc) + d.lf + d.cp2 * (d.tc - ti); txt = "cp × (Te − Tc) + L + cp congelé × (Tc − Ti)" }
                else { q = d.cp2 * (tin - ti); txt = "cp congelé × (Te − Ti)" }
            }
            let pw = m / 86400 * q * 1000
            qProd += pw
            rowsProd.append([d.nom, Fmt.u(m, "kg/j", 0), Fmt.u(tin, "°C", 1), Fmt.u(d.tc, "°C", 1), Fmt.u(q, "kJ/kg", 1), Fmt.u(pw, "W", 0)])
            stepsProd.append(Step(label: "Denrée \(k) : \(d.nom)", formula: "q = \(txt) ; P = m × q / 86 400",
                                  substituted: "m = \(Fmt.n(m, 0)) kg/j ; Te = \(Fmt.n(tin, 1)) °C ; Tc = \(Fmt.n(d.tc, 1)) °C ; q = \(Fmt.n(q, 1)) kJ/kg",
                                  result: "P = \(Fmt.n(pw, 0)) W"))
        }

        // Bilan sur 24 h
        let postes: [(nom: String, w: Double, kwh: Double)] = [
            ("Transmission par les parois", qParois, qParois * 24 / 1000),
            ("Renouvellement d'air", qAir, qAir * 24 / 1000),
            ("Ouverture de la porte", qPorte, qPorte * 24 / 1000),
            ("Éclairage", pEclN + pEclR, eEcl),
            ("Personnel et machines", pPers + pMach, ePers),
            ("Denrées", qProd, qProd * 24 / 1000),
        ]
        let E = postes.reduce(0) { $0 + $1.kwh }
        let p24 = E / 24
        let marche = tableur ? 24 : i.num("marche"), marge = tableur ? 0 : i.num("marge") / 100
        guard marche > 0 else { return .failure("Le temps de marche du compresseur doit être positif.") }
        let pInst = E / marche * (1 + marge)
        let fluxMax = parois.map { $0.aire > 0 ? abs($0.q) / $0.aire : 0 }.max() ?? 0
        let limFlux = ti >= 0 ? 8.0 : 6.0

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Puissance frigorifique à installer", value: Fmt.n(pInst, 2), unit: "kW", highlight: true),
            KeyResult(label: "Charge moyenne sur 24 h", value: Fmt.n(p24, 2), unit: "kW"),
            KeyResult(label: "Énergie à évacuer par jour", value: Fmt.n(E, 1), unit: "kWh/j"),
            KeyResult(label: "Ratio au volume", value: Fmt.n(pInst * 1000 / V, 0), unit: "W/m³"),
            KeyResult(label: "Volume de la chambre", value: Fmt.n(V, 1), unit: "m³"),
            KeyResult(label: "Renouvellement d'air", value: Fmt.n(nVol, 1), unit: "vol/j"),
        ]
        r.checks = [
            Check(label: "Flux le plus fort à travers une paroi (isolation)", computed: Fmt.u(fluxMax, "W/m²", 1),
                  limit: "≤ " + Fmt.u(limFlux, "W/m²", 0), status: fluxMax <= limFlux ? .ok : .warning),
        ]
        r.tables = [
            ResultTable(title: "Bilan sur 24 h", headers: ["Poste", "Puissance", "Énergie", "Part"],
                        rows: postes.map { [$0.nom, Fmt.u($0.w, "W", 0), Fmt.u($0.kwh, "kWh/j", 2), E > 0 ? Fmt.pct($0.kwh / E * 100, 0) : "—"] }
                            + [["Total", "—", Fmt.u(E, "kWh/j", 2), "100 %"]], highlightRow: postes.count),
            ResultTable(title: "Transmission par les parois", headers: ["Paroi", "Surface", "k (W/m²·K)", "ΔT", "Flux", "Apport"],
                        rows: parois.map { [$0.nom, Fmt.u($0.aire, "m²", 1), Fmt.n($0.k, 3), Fmt.u($0.tExt - ti, "K", 1),
                                            Fmt.u($0.aire > 0 ? $0.q / $0.aire : 0, "W/m²", 1), Fmt.u($0.q, "W", 0)] }
                            + [["Total", "—", "—", "—", "—", Fmt.u(qParois, "W", 0)]], highlightRow: parois.count),
        ]
        if !rowsProd.isEmpty {
            r.tables.append(ResultTable(title: "Denrées entrantes", headers: ["Produit", "Quantité", "T entrée", "T congél.", "Chaleur", "Apport"], rows: rowsProd))
        }
        let pA = parois[0]
        r.steps = [
            Step(label: "Coefficient de transmission d'une paroi (exemple : \(pA.nom))", formula: "k = 1 / (1/hi + Σ e/λ + 1/he)",
                 substituted: "k = 1 / (1/\(Fmt.n(pA.hint, 0)) + " + pA.couches.map { "\(Fmt.n($0.e, 4))/\(Fmt.n($0.lambda, 3))" }.joined(separator: " + ")
                    + (pA.hext.map { " + 1/\(Fmt.n($0, 0))" } ?? "") + ")",
                 result: "k = \(Fmt.n(pA.k, 3)) W/(m²·K)"),
            Step(label: "Apport par une paroi (exemple : \(pA.nom))", formula: "Q = k × S × (Text − Tint)",
                 substituted: "Q = \(Fmt.n(pA.k, 3)) × \(Fmt.n(pA.aire, 1)) × (\(Fmt.n(pA.tExt, 1)) − \(Fmt.n(ti, 1)))",
                 result: "Q = \(Fmt.n(pA.q, 0)) W ; total des six parois = \(Fmt.n(qParois, 0)) W"),
            Step(label: "Renouvellement d'air", formula: "débit = n × V, n = 70 / √V ; Q = débit / 86 400 × ρ air neuf × (h neuf − h chambre)",
                 substituted: "n = \(Fmt.n(nVol, 2)) vol/j ; débit = \(Fmt.n(debit, 0)) m³/j ; ρ = \(Fmt.n(neuf.rho, 3)) kg/m³ ; h = \(Fmt.n(neuf.h, 1)) et \(Fmt.n(int.h, 1)) kJ/kg",
                 result: "Q = \(Fmt.n(qAir, 0)) W"),
            Step(label: "Ouverture de la porte (\(disp.nom.lowercased()), C = \(Fmt.n(disp.c, 2)))",
                 formula: tableur ? "Q = [8 + 0,067 ΔT] × τ × ρi × l × h × √(h (1 − ρe/ρi) C) × (he − hi) / 3,6"
                                  : "Q = [8 + 0,067 ΔT] × τ × ρi × l × h × √(h (1 − ρe/ρi)) × (he − hi) × C",
                 substituted: "ΔT = \(Fmt.n(porteExt.t - ti, 1)) K ; τ = \(Fmt.n(i.num("dt") / 60, 3)) min/h ; ρe = \(Fmt.n(porteExt.rho, 3)), ρi = \(Fmt.n(int.rho, 3)) kg/m³ ; he − hi = \(Fmt.n(porteExt.h - int.h, 1)) kJ/kg",
                 result: "Q = \(Fmt.n(qPorte, 0)) W"),
            Step(label: "Éclairage", formula: "E = (p normal × h normal + p réduit × h réduit) × surface au sol",
                 substituted: "E = (\(Fmt.n(i.num("en"), 1)) × \(Fmt.n(i.num("hn"), 0)) + \(Fmt.n(i.num("er"), 1)) × \(Fmt.n(i.num("hrd2"), 0))) × \(Fmt.n(sol, 1)) / 1 000",
                 result: "E = \(Fmt.n(eEcl, 2)) kWh/j"),
            Step(label: "Personnel et machines", formula: "P personne = 270 − 6 × Tint ; E = (n × P × h + P machines × h machines) / 1 000",
                 substituted: "P personne = \(Fmt.n(parPers, 0)) W ; E = (\(Fmt.n(pPers, 0)) × \(Fmt.n(i.num("hp"), 0)) + \(Fmt.n(pMach, 0)) × \(Fmt.n(i.num("hm"), 0))) / 1 000",
                 result: "E = \(Fmt.n(ePers, 2)) kWh/j"),
        ] + stepsProd + [
            Step(label: "Puissance frigorifique à installer", formula: "P = E 24 h / temps de marche × (1 + marge)",
                 substituted: "P = \(Fmt.n(E, 2)) / \(Fmt.n(marche, 0)) × \(Fmt.n(1 + marge, 2))", result: "P = \(Fmt.n(pInst, 2)) kW"),
        ]
        func side(_ k: Int) -> Fig.Side { Fig.Side(name: parois[k].nom, t: parois[k].tExt, q: parois[k].q) }
        r.figures = [
            Fig.coldRoomPlan(L: L, l: l, H: H, ti: ti, hri: int.hr, sides: [side(0), side(1), side(2), side(3)],
                             plafond: side(4), sol: side(5), doorW: i.num("dl"), doorH: i.num("dh")),
            Fig.bars(title: "Répartition de l'énergie sur 24 h", items: postes.map { ($0.nom, $0.kwh) }, unit: "kWh", decimals: 1),
            Fig.wallCompositions(parois.map { p in
                Fig.Wall(name: p.nom, layers: p.couches.map { ($0.nom, $0.e) }, u: p.k, note: "Extérieur : \(p.extNom)")
            }),
        ]
        r.charts = [PsychroChart(title: "Diagramme de l'air humide — airs en présence", points: [
            PsychroPoint("Chambre", t: ti, w: int.w * 1000), PsychroPoint("Air neuf", t: neuf.t, w: neuf.w * 1000),
            PsychroPoint("Côté porte", t: porteExt.t, w: porteExt.w * 1000)],
            segments: [PsychroSegment(from: 1, to: 0, label: "air neuf"), PsychroSegment(from: 2, to: 0, dashed: true)], pressure: AirF.p)]
        if tableur {
            r.notes = ["Mode « identique au tableur » : il sert à comparer avec le fichier de cours. Le compresseur est supposé tourner 24 h sur 24, sans marge.",
                       "Dans ce mode, toute denrée est comptée comme congelée, même en chambre positive, et l'apport de la porte est divisé par 3,6."]
        } else {
            r.notes = ["Écart 1 avec le tableur de cours : la chaleur de congélation des denrées n'est comptée que si la chambre est plus froide que leur point de congélation. Une denrée qui entre plus froide que la chambre n'apporte rien.",
                       "Écart 2 : l'apport par la porte suit la formule publiée (résultat en W, coefficient du dispositif hors de la racine). Le tableur le divise par 3,6.",
                       "Écart 3 : la puissance à installer tient compte du temps de marche du compresseur et d'une marge. Le tableur divise l'énergie par 24 h.",
                       "Flux visé à travers les parois : 8 W/m² au plus en chambre positive, 6 W/m² en négative. Au-delà, augmenter l'épaisseur d'isolant."]
        }
        return r
    }
}
