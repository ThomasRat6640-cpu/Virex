import Foundation

enum IsolationModules {
    static let all: [any Calculator] = [IsoParoiRU(), IsoPlaco(), IsoGlaser(), IsoPontsThermiques()]
}

// MARK: - Bibliothèque de matériaux

/// Matériau : conductivité λ (W/(m·K)) et facteur de résistance à la diffusion de vapeur μ (–).
/// Sources : NF EN ISO 10456:2008 tableaux 3 et 4 (valeurs de calcul, μ « sec ») ;
/// règles Th-Bât / Th-U fascicule 2 (matériaux) pour les maçonneries creuses (λ équivalent) ;
/// isolants : valeurs certifiées ACERMI usuelles du marché.
private struct IsoMat {
    let id: String
    let label: String
    let lambda: Double
    let mu: Double
}

private let isoMateriaux: [IsoMat] = [
    IsoMat(id: "aucun", label: "— (couche inutilisée)", lambda: 0, mu: 0),
    IsoMat(id: "beton_arme", label: "Béton armé (λ 2,3)", lambda: 2.3, mu: 130),
    IsoMat(id: "beton", label: "Béton plein (λ 2,0)", lambda: 2.0, mu: 130),
    IsoMat(id: "parpaing", label: "Parpaing creux béton (λ éq. 0,87 ; R 0,23 pour 20 cm)", lambda: 0.87, mu: 10),
    IsoMat(id: "brique_creuse", label: "Brique creuse terre cuite (λ éq. 0,51)", lambda: 0.51, mu: 10),
    IsoMat(id: "brique_pleine", label: "Brique pleine (λ 0,84)", lambda: 0.84, mu: 10),
    IsoMat(id: "beton_cell", label: "Béton cellulaire (λ 0,11)", lambda: 0.11, mu: 6),
    IsoMat(id: "pierre", label: "Pierre calcaire ferme (λ 1,7)", lambda: 1.7, mu: 40),
    IsoMat(id: "enduit_ciment", label: "Enduit / mortier ciment (λ 1,0)", lambda: 1.0, mu: 10),
    IsoMat(id: "enduit_platre", label: "Enduit plâtre (λ 0,40)", lambda: 0.40, mu: 10),
    IsoMat(id: "ba13", label: "Plaque de plâtre BA13 (λ 0,25)", lambda: 0.25, mu: 10),
    IsoMat(id: "ldv", label: "Laine de verre (λ 0,032)", lambda: 0.032, mu: 1),
    IsoMat(id: "ldv35", label: "Laine de verre standard (λ 0,035)", lambda: 0.035, mu: 1),
    IsoMat(id: "ldr", label: "Laine de roche (λ 0,035)", lambda: 0.035, mu: 1),
    IsoMat(id: "pse", label: "Polystyrène expansé PSE (λ 0,038)", lambda: 0.038, mu: 60),
    IsoMat(id: "pse_g", label: "PSE graphité (λ 0,032)", lambda: 0.032, mu: 60),
    IsoMat(id: "xps", label: "Polystyrène extrudé XPS (λ 0,034)", lambda: 0.034, mu: 150),
    IsoMat(id: "pu", label: "Polyuréthane PU/PIR (λ 0,022)", lambda: 0.022, mu: 60),
    IsoMat(id: "fibre_bois", label: "Fibre de bois (λ 0,038)", lambda: 0.038, mu: 5),
    IsoMat(id: "ouate", label: "Ouate de cellulose (λ 0,040)", lambda: 0.040, mu: 2),
    IsoMat(id: "chanvre", label: "Laine de chanvre (λ 0,040)", lambda: 0.040, mu: 2),
    IsoMat(id: "liege", label: "Liège expansé (λ 0,040)", lambda: 0.040, mu: 10),
    IsoMat(id: "bois_res", label: "Bois résineux (λ 0,13)", lambda: 0.13, mu: 50),
    IsoMat(id: "bois_feu", label: "Bois feuillu (λ 0,18)", lambda: 0.18, mu: 50),
    IsoMat(id: "osb", label: "Panneau OSB (λ 0,13)", lambda: 0.13, mu: 50),
    IsoMat(id: "pv", label: "Pare-vapeur polyéthylène (λ 0,33 ; μ 100 000)", lambda: 0.33, mu: 100_000),
    IsoMat(id: "frein", label: "Frein-vapeur (Sd ≈ 2 m pour 0,2 mm)", lambda: 0.33, mu: 10_000),
    IsoMat(id: "autre", label: "Autre (λ et μ saisis)", lambda: 0, mu: 0),
]

private func isoMat(_ id: String) -> IsoMat? { isoMateriaux.first { $0.id == id } }
private var isoMatChoices: [Choice] { isoMateriaux.map { Choice($0.id, $0.label) } }

/// Couche saisie (de l'intérieur vers l'extérieur).
private struct IsoCouche {
    let nom: String
    let e: Double       // m
    let lambda: Double
    let mu: Double
    var R: Double { e / lambda }
    var sd: Double { e * mu }
}

/// Lecture des couches 1…6 ; renvoie nil + message si une couche est invalide.
private func isoLireCouches(_ i: Inputs, avecMu: Bool) -> (couches: [IsoCouche], erreur: String?) {
    var res: [IsoCouche] = []
    for k in 1...6 {
        let id = i.str("mat\(k)")
        guard id != "aucun", let m = isoMat(id) else { continue }
        let e = i.num("ep\(k)") / 1000
        if e <= 0 { return ([], "Couche \(k) : l'épaisseur doit être positive.") }
        let lam = id == "autre" ? i.num("lam\(k)") : m.lambda
        let mu = id == "autre" ? i.num("mu\(k)") : m.mu
        if lam <= 0 { return ([], "Couche \(k) : la conductivité λ doit être positive.") }
        if avecMu && mu <= 0 { return ([], "Couche \(k) : le facteur μ doit être positif (μ ≥ 1).") }
        let nom = id == "autre" ? "Matériau saisi (λ \(Fmt.n(lam, 3)))" : m.label
        res.append(IsoCouche(nom: nom, e: e, lambda: lam, mu: mu))
    }
    if res.isEmpty { return ([], "Aucune couche définie : choisir au moins un matériau.") }
    return (res, nil)
}

private func isoChampsCouches(_ defs: [(String, Double)], avecMu: Bool) -> [Field] {
    var f: [Field] = []
    for k in 1...6 {
        let d = k <= defs.count ? defs[k - 1] : ("aucun", 0)
        let g = "Couche \(k)" + (k == 1 ? " (côté intérieur)" : "")
        f.append(.choice("mat\(k)", "Matériau", isoMatChoices, d.0, group: g))
        f.append(.number("ep\(k)", "Épaisseur", unit: "mm", d.1, min: 0, step: 1, group: g))
        f.append(.number("lam\(k)", "λ si « Autre »", unit: "W/(m·K)", 0.04, min: 0.001, step: 0.001, group: g))
        if avecMu {
            f.append(.number("mu\(k)", "μ si « Autre »", unit: "", 1, min: 1, step: 1, group: g))
        }
    }
    return f
}

/// Résistances superficielles NF EN ISO 6946 § 6.8 tableau 7.
private func isoRs(_ flux: String) -> (rsi: Double, rse: Double, label: String) {
    switch flux {
    case "montant": return (0.10, 0.04, "flux ascendant (toiture, plafond)")
    case "descendant": return (0.17, 0.04, "flux descendant (plancher bas)")
    default: return (0.13, 0.04, "flux horizontal (mur)")
    }
}

// MARK: - Résistance thermique et U d'une paroi

struct IsoParoiRU: Calculator {
    let id = "iso.paroi-r-u"
    let title = "Résistance thermique R et coefficient U d'une paroi"
    let category = Cat.isolation
    let summary = "R total et U d'une paroi multicouche (jusqu'à 6 couches) selon NF EN ISO 6946, comparés aux exigences réglementaires et aux seuils des aides."
    let references = ["NF EN ISO 6946:2017 § 6 (résistance thermique des parois, Rsi/Rse tableau 7)",
                      "NF EN ISO 10456:2008 (valeurs thermiques de calcul des matériaux)",
                      "Règles Th-Bât, fascicule Matériaux (λ utiles)",
                      "Arrêté du 3 mai 2007 modifié par l'arrêté du 22 mars 2017 (RT existant élément par élément, art. 3)",
                      "Arrêté du 13 avril 2022 / fiches CEE BAR-EN (R minimal de l'isolant pour les aides MaPrimeRénov' / CEE)"]
    let limits = ["Couches homogènes uniquement : les couches hétérogènes (ossature, chevrons) nécessitent la méthode des limites haute et basse de l'ISO 6946 § 6.7",
                  "Lames d'air, ponts thermiques intégrés et fixations mécaniques non pris en compte (ΔU = 0)",
                  "Maçonneries creuses : λ équivalent issu de la résistance Th-U du bloc, valable pour l'épaisseur courante (20 cm)",
                  "Les aides portent sur la résistance de l'isolant seul (couches de λ ≤ 0,065 W/(m·K))"]

    var fields: [Field] {
        [
            .choice("paroi", "Type de paroi", [
                Choice("mur", "Mur donnant sur l'extérieur"),
                Choice("combles", "Plancher de combles perdus"),
                Choice("rampants", "Rampants de toiture / plafond sous toiture"),
                Choice("terrasse", "Toiture-terrasse"),
                Choice("plancher", "Plancher bas sur local non chauffé / vide sanitaire")], "mur", group: "Paroi"),
            .choice("flux", "Sens du flux thermique", [
                Choice("horizontal", "Horizontal (Rsi 0,13 / Rse 0,04)"),
                Choice("montant", "Ascendant (Rsi 0,10 / Rse 0,04)"),
                Choice("descendant", "Descendant (Rsi 0,17 / Rse 0,04)")], "horizontal", group: "Paroi"),
        ] + isoChampsCouches([("ba13", 12.5), ("ldv", 120), ("parpaing", 200), ("enduit_ciment", 15)], avecMu: false)
    }

    func compute(_ i: Inputs) -> CalcResult {
        let lu = isoLireCouches(i, avecMu: false)
        if let e = lu.erreur { return .failure(e) }
        let couches = lu.couches
        let rs = isoRs(i.str("flux"))
        let Rc = couches.reduce(0) { $0 + $1.R }
        let Rt = rs.rsi + Rc + rs.rse
        guard Rt > 0 else { return .failure("Résistance totale nulle.") }
        let U = 1 / Rt
        let Riso = couches.filter { $0.lambda <= 0.065 }.reduce(0) { $0 + $1.R }
        let ep = couches.reduce(0) { $0 + $1.e }

        // Seuils : (RT existant arrêté 22/03/2017, aides MaPrimeRénov'/CEE)
        let paroi = i.str("paroi")
        let seuils: (rt: Double, aide: Double, nom: String) = {
            switch paroi {
            case "combles": return (4.8, 7.0, "plancher de combles perdus")
            case "rampants": return (4.4, 6.0, "rampants / plafond de toiture")
            case "terrasse": return (3.3, 4.5, "toiture-terrasse")
            case "plancher": return (2.7, 3.0, "plancher bas")
            default: return (2.9, 3.7, "mur extérieur")
            }
        }()

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Coefficient de transmission U", value: Fmt.n(U, 3), unit: "W/(m²·K)", highlight: true),
            KeyResult(label: "Résistance totale RT (avec Rsi + Rse)", value: Fmt.n(Rt, 2), unit: "m²·K/W"),
            KeyResult(label: "Résistance des couches R", value: Fmt.n(Rc, 2), unit: "m²·K/W"),
            KeyResult(label: "Résistance de l'isolant seul", value: Fmt.n(Riso, 2), unit: "m²·K/W"),
            KeyResult(label: "Épaisseur totale", value: Fmt.n(ep * 100, 1), unit: "cm"),
        ]
        r.checks = [
            checkGE("RT existant élément par élément (\(seuils.nom)) : R paroi", Rc, seuils.rt, unit: "m²·K/W", decimals: 2),
            checkGE("Aides MaPrimeRénov' / CEE (\(seuils.nom)) : R isolant", Riso, seuils.aide, unit: "m²·K/W", decimals: 2),
        ]
        var rows: [[String]] = [["Rsi", "—", "—", Fmt.n(rs.rsi, 2)]]
        for (k, c) in couches.enumerated() {
            rows.append(["\(k + 1). \(c.nom)", Fmt.n(c.e * 1000, 1), Fmt.n(c.lambda, 3), Fmt.n(c.R, 3)])
        }
        rows.append(["Rse", "—", "—", Fmt.n(rs.rse, 2)])
        rows.append(["Total", Fmt.n(ep * 1000, 1), "—", Fmt.n(Rt, 3)])
        r.tables = [ResultTable(title: "Composition de la paroi (intérieur → extérieur)",
                                headers: ["Couche", "e (mm)", "λ (W/(m·K))", "R (m²·K/W)"], rows: rows, highlightRow: rows.count - 1)]
        r.steps = [
            Step(label: "Résistance d'une couche homogène (ISO 6946 § 6.7.1)", formula: "Rj = ej / λj",
                 substituted: couches.map { "\(Fmt.n($0.e, 4))/\(Fmt.n($0.lambda, 3))" }.joined(separator: " ; "),
                 result: couches.map { Fmt.n($0.R, 3) }.joined(separator: " ; ") + " m²·K/W"),
            Step(label: "Résistances superficielles (tableau 7, \(rs.label))", formula: "Rsi ; Rse",
                 substituted: "", result: "Rsi = \(Fmt.n(rs.rsi, 2)) ; Rse = \(Fmt.n(rs.rse, 2)) m²·K/W"),
            Step(label: "Résistance totale", formula: "RT = Rsi + Σ Rj + Rse",
                 substituted: "RT = \(Fmt.n(rs.rsi, 2)) + \(Fmt.n(Rc, 3)) + \(Fmt.n(rs.rse, 2))",
                 result: "RT = \(Fmt.n(Rt, 3)) m²·K/W"),
            Step(label: "Coefficient de transmission surfacique", formula: "U = 1 / RT",
                 substituted: "U = 1 / \(Fmt.n(Rt, 3))", result: "U = \(Fmt.n(U, 3)) W/(m²·K)"),
        ]
        r.figures = [Fig.wallProfile(title: "Coupe de la paroi (profil indicatif pour 20 °C dedans, 0 °C dehors)", layers: couches.map { Fig.Layer(name: $0.nom, e: $0.e, r: $0.R) }, rsi: rs.rsi, rse: rs.rse, ti: 20, te: 0)]
        r.notes = ["Seuils RT existant : murs 2,9 ; toiture-terrasse 3,3 ; rampants 4,4 ; combles perdus 4,8 ; planchers bas 2,7 m²·K/W (arrêté du 22 mars 2017).",
                   "Seuils des aides (R de l'isolant) : murs 3,7 ; rampants 6 ; combles perdus 7 ; planchers bas 3 ; toiture-terrasse 4,5 m²·K/W.",
                   "En construction neuve, la RE2020 n'impose pas de R par paroi : l'exigence porte sur le Bbio et le ratio de ponts thermiques ; U ≈ 0,20 à 0,25 W/(m²·K) pour un mur est un ordre de grandeur courant."]
        return r
    }
}

// MARK: - Placo et calepinage

struct IsoPlaco: Calculator {
    let id = "iso.placo"
    let title = "Cloison et doublage en plaques de plâtre : quantités"
    let category = Cat.isolation
    let summary = "Nombre de plaques, rails, montants, vis, bandes et enduit pour une cloison ou un doublage sur ossature métallique."
    let references = ["NF DTU 25.41 (ouvrages en plaques de plâtre) : entraxe des montants 0,60 m ou 0,40 m, vissage tous les 0,30 m au plus en paroi verticale",
                      "NF EN 520 (plaques de plâtre), NF EN 14195 (profilés métalliques)",
                      "Documentations Placo / Knauf (consommations de bandes et d'enduit)"]
    let limits = ["Hauteur limitée à la hauteur maximale de l'ossature choisie (voir tableaux de hauteurs limites des avis techniques)",
                  "Ouvertures déduites en surface ; renforts d'huisserie comptés à 2 montants par ouverture",
                  "Consommations de bandes et d'enduit : ratios moyens de fabricants (+10 % de pertes)"]

    var fields: [Field] {[
        .choice("type", "Ouvrage", [
            Choice("cloison", "Cloison (2 parements)"),
            Choice("doublage", "Doublage sur ossature (1 parement)")], "cloison", group: "Ouvrage"),
        .number("longueur", "Longueur", unit: "m", 5, min: 0.1, step: 0.1, group: "Ouvrage"),
        .number("hauteur", "Hauteur", unit: "m", 2.5, min: 0.5, step: 0.05, group: "Ouvrage"),
        .number("nbOuv", "Nombre d'ouvertures (portes)", unit: "", 1, min: 0, step: 1, group: "Ouvrage"),
        .number("surfOuv", "Surface totale des ouvertures", unit: "m²", 1.6, min: 0, step: 0.1, group: "Ouvrage"),
        .choice("plis", "Plaques par parement", [Choice("1", "1 plaque (BA13)"), Choice("2", "2 plaques (2 × BA13)")], "1", group: "Ossature et plaques"),
        .choice("entraxe", "Entraxe des montants", [Choice("0.6", "0,60 m"), Choice("0.4", "0,40 m")], "0.6", group: "Ossature et plaques"),
        .choice("hp", "Hauteur des plaques (largeur 1,20 m)", [
            Choice("2.5", "2,50 m"), Choice("2.6", "2,60 m"), Choice("2.7", "2,70 m"), Choice("2.8", "2,80 m"), Choice("3", "3,00 m")], "2.5", group: "Ossature et plaques"),
        .number("lRail", "Longueur des rails", unit: "m", 3, min: 1, step: 0.5, group: "Ossature et plaques"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let L = i.num("longueur"), H = i.num("hauteur")
        let faces = i.str("type") == "doublage" ? 1.0 : 2.0
        let plis = i.str("plis") == "2" ? 2.0 : 1.0
        let e = i.str("entraxe") == "0.4" ? 0.4 : 0.6
        let hp = Double(i.str("hp")) ?? 2.5
        let nOuv = max(0, i.num("nbOuv").rounded()), Sov = max(0, i.num("surfOuv"))
        let lRail = i.num("lRail")
        guard L > 0, H > 0, lRail > 0, hp > 0 else { return .failure("Longueur, hauteur et longueurs de profilés doivent être positives.") }
        let Sface = L * H - Sov
        guard Sface > 0 else { return .failure("La surface des ouvertures dépasse la surface de l'ouvrage.") }

        // Calepinage d'un pli : colonnes de 1,20 m × rangs de hauteur hp
        let nCol = ceil(L / 1.2 - 1e-9)
        let nRang = ceil(H / hp - 1e-9)
        let deduc = floor(Sov / (1.2 * hp))
        let plaquesPli = max(1, nCol * nRang - deduc)
        let nPlaques = plaquesPli * faces * plis

        // Ossature
        let nRails = ceil(2 * L / lRail - 1e-9)
        let nMontants = ceil(L / e - 1e-9) + 1 + 2 * nOuv
        let fixRails = ceil(2 * L / 0.6 - 1e-9) + 2
        // Vis TTPC : pli extérieur tous les 0,30 m, pli intérieur (2 plis) tous les 0,60 m, sur chaque montant croisé
        let montantsParPlaque = 1.2 / e + 1
        let visExt = montantsParPlaque * (hp / 0.30 + 1) / (1.2 * hp)       // vis/m²
        let visInt = montantsParPlaque * (hp / 0.60 + 1) / (1.2 * hp)
        let nVis = ceil((visExt + (plis == 2 ? visInt : 0)) * Sface * faces * 1.10)
        // Joints du pli de parement : verticaux + horizontaux
        let jointsFace = (nCol - 1) * H + (nRang - 1) * L
        let bande = jointsFace * faces * 1.10
        let enduit = (0.35 * Sface * faces + (plis == 2 ? 0.15 * Sface * faces : 0)) * 1.10
        let isolantM2 = L * H - Sov

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Plaques 1,20 × \(Fmt.n(hp, 2)) m", value: Fmt.n(nPlaques, 0), unit: "u", highlight: true),
            KeyResult(label: "Montants (renforts inclus)", value: Fmt.n(nMontants, 0), unit: "u"),
            KeyResult(label: "Rails de \(Fmt.n(lRail, 2)) m", value: Fmt.n(nRails, 0), unit: "u"),
            KeyResult(label: "Vis TTPC", value: Fmt.n(nVis, 0), unit: "u"),
            KeyResult(label: "Bande à joint", value: Fmt.n(ceil(bande), 0), unit: "m"),
            KeyResult(label: "Enduit à joint", value: Fmt.n(enduit, 1), unit: "kg"),
            KeyResult(label: "Fixations de rails (chevilles)", value: Fmt.n(fixRails, 0), unit: "u"),
            KeyResult(label: "Isolant (si cavité garnie)", value: Fmt.n(isolantM2, 1), unit: "m²"),
        ]
        if H > hp {
            r.checks.append(Check(label: "Hauteur supérieure à la plaque : joints horizontaux à décaler et à traiter",
                                  computed: Fmt.u(H, "m"), limit: "≤ " + Fmt.u(hp, "m"), status: .warning))
        }
        if faces == 2 && e == 0.6 {
            r.checks.append(checkLE("Hauteur de l'ouvrage (cloison 72/48 ou 98/48, entraxe 0,60)", H,
                                    plis == 2 ? 3.15 : 2.60, unit: "m", decimals: 2))
        }
        r.steps = [
            Step(label: "Calepinage d'un pli", formula: "n = ⌈L / 1,20⌉ × ⌈H / hp⌉ − ⌊S ouv / (1,20 × hp)⌋",
                 substituted: "n = \(Fmt.n(nCol, 0)) × \(Fmt.n(nRang, 0)) − \(Fmt.n(deduc, 0))",
                 result: "\(Fmt.n(plaquesPli, 0)) plaques par pli"),
            Step(label: "Total des plaques", formula: "N = n × parements × plis",
                 substituted: "N = \(Fmt.n(plaquesPli, 0)) × \(Fmt.n(faces, 0)) × \(Fmt.n(plis, 0))", result: "N = \(Fmt.n(nPlaques, 0))"),
            Step(label: "Montants", formula: "Nm = ⌈L / e⌉ + 1 + 2 × n ouv",
                 substituted: "Nm = ⌈\(Fmt.n(L)) / \(Fmt.n(e, 2))⌉ + 1 + 2 × \(Fmt.n(nOuv, 0))", result: "Nm = \(Fmt.n(nMontants, 0))"),
            Step(label: "Rails (haut et bas)", formula: "Nr = ⌈2 L / l rail⌉",
                 substituted: "Nr = ⌈2 × \(Fmt.n(L)) / \(Fmt.n(lRail))⌉", result: "Nr = \(Fmt.n(nRails, 0))"),
            Step(label: "Vis (pas 0,30 m pli de parement, 0,60 m pli intérieur, +10 %)",
                 formula: "Nv = (1,2/e + 1)(hp/0,30 + 1)/(1,2 hp) × S × parements × 1,10",
                 substituted: "\(Fmt.n(visExt, 1)) vis/m²\(plis == 2 ? " + \(Fmt.n(visInt, 1)) vis/m²" : "") × \(Fmt.n(Sface, 2)) m² × \(Fmt.n(faces, 0)) × 1,10",
                 result: "Nv = \(Fmt.n(nVis, 0))"),
            Step(label: "Bande et enduit (+10 %)", formula: "bande = [(nc − 1) H + (nr − 1) L] × parements ; enduit = 0,35 kg/m² par parement (+0,15 kg/m² pli intérieur)",
                 substituted: "bande = [\(Fmt.n(nCol - 1, 0)) × \(Fmt.n(H)) + \(Fmt.n(nRang - 1, 0)) × \(Fmt.n(L))] × \(Fmt.n(faces, 0)) × 1,10",
                 result: "\(Fmt.n(bande, 1)) m ; \(Fmt.n(enduit, 1)) kg"),
        ]
        r.notes = ["Joints du pli intérieur (2 plis) remplis d'enduit sans bande, décalés par rapport à ceux du parement.",
                   "Bande : rouleaux usuels de 23, 75 ou 150 m ; enduit en seaux de 20 à 25 kg.",
                   "Vérifier la hauteur limite selon le type de montant (M48, M70, M90), l'entraxe et le nombre de plaques dans l'avis technique du système."]
        return r
    }
}

// MARK: - Risque de condensation (méthode de Glaser)

/// Pression de vapeur saturante, NF EN ISO 13788 annexe E.
private func isoPsat(_ t: Double) -> Double {
    t >= 0 ? 610.5 * exp(17.269 * t / (237.3 + t))
           : 610.5 * exp(21.875 * t / (265.5 + t))
}

struct IsoGlaser: Calculator {
    let id = "iso.condensation-glaser"
    let title = "Risque de condensation dans une paroi (Glaser)"
    let category = Cat.isolation
    let summary = "Profil de température et de pression de vapeur dans une paroi multicouche, et détection de condensation interstitielle par la méthode de Glaser."
    let references = ["NF EN ISO 13788:2013 § 6 et annexe A (méthode de Glaser, condensation interstitielle)",
                      "NF EN ISO 13788 annexe E (pression de vapeur saturante)",
                      "NF EN ISO 10456:2008 (facteurs de résistance à la diffusion de vapeur μ)",
                      "NF EN ISO 6946:2017 (résistances thermiques, Rsi/Rse)"]
    let limits = ["Méthode de Glaser : régime permanent, diffusion unidirectionnelle, pas de transport capillaire ni d'eau liquide, pas d'hygroscopicité des matériaux",
                  "Résultat à interpréter mois par mois : un calcul ponctuel ne remplace pas le bilan annuel de l'ISO 13788 (évaporation estivale)",
                  "Résistances superficielles à la diffusion négligées (ISO 13788 § 6.2)",
                  "Pour les parois à forte capacité hygroscopique (bois, ouate), préférer une simulation hygrothermique (EN 15026)"]

    var fields: [Field] {
        [
            .choice("flux", "Sens du flux", [
                Choice("horizontal", "Horizontal — mur (Rsi 0,13 / Rse 0,04)"),
                Choice("montant", "Ascendant — toiture (Rsi 0,10 / Rse 0,04)"),
                Choice("descendant", "Descendant — plancher (Rsi 0,17 / Rse 0,04)")], "horizontal", group: "Ambiances"),
            .number("tint", "Température intérieure", unit: "°C", 20, min: -20, max: 60, step: 0.5, group: "Ambiances"),
            .number("hrint", "Humidité relative intérieure", unit: "%", 60, min: 1, max: 100, step: 1, group: "Ambiances",
                    help: "Logement : 50 à 65 % (classe d'hygrométrie 3 de l'ISO 13788 pour un logement courant)"),
            .number("text", "Température extérieure", unit: "°C", 0, min: -40, max: 50, step: 0.5, group: "Ambiances"),
            .number("hrext", "Humidité relative extérieure", unit: "%", 80, min: 1, max: 100, step: 1, group: "Ambiances"),
        ] + isoChampsCouches([("ba13", 12.5), ("pv", 0.2), ("ldv", 120), ("parpaing", 200), ("enduit_ciment", 15)], avecMu: true)
    }

    func compute(_ i: Inputs) -> CalcResult {
        let lu = isoLireCouches(i, avecMu: true)
        if let e = lu.erreur { return .failure(e) }
        let c = lu.couches
        let rs = isoRs(i.str("flux"))
        let Ti = i.num("tint"), Te = i.num("text")
        let hri = min(max(i.num("hrint"), 1), 100) / 100, hre = min(max(i.num("hrext"), 1), 100) / 100
        let Rt = rs.rsi + c.reduce(0) { $0 + $1.R } + rs.rse
        let sdT = c.reduce(0) { $0 + $1.sd }
        guard Rt > 0, sdT > 0 else { return .failure("Résistances ou épaisseurs de diffusion nulles.") }
        if abs(Ti - Te) < 0.1 { return .failure("Les températures intérieure et extérieure doivent différer d'au moins 0,1 K.") }
        let pi = hri * isoPsat(Ti), pe = hre * isoPsat(Te)

        // Températures aux interfaces : 0 = surface intérieure, n = surface extérieure
        var T: [Double] = [], P: [Double] = [], Psat: [Double] = []
        var Rcum = rs.rsi, sdCum = 0.0
        func temp(_ R: Double) -> Double { Ti - (R / Rt) * (Ti - Te) }
        T.append(temp(Rcum)); P.append(pi - 0 * (pi - pe)); Psat.append(isoPsat(T[0]))
        for k in c.indices {
            Rcum += c[k].R
            sdCum += c[k].sd
            let t = temp(Rcum)
            T.append(t)
            P.append(pi - (sdCum / sdT) * (pi - pe))
            Psat.append(isoPsat(t))
        }
        let U = 1 / Rt
        // Condensation : p > psat sur une interface interne (indices 0…n)
        var condenseIdx: [Int] = []
        for k in P.indices where P[k] > Psat[k] + 1e-6 { condenseIdx.append(k) }
        let margeMin = zip(Psat, P).map { $0 - $1 }.min() ?? 0
        let hrSurf = Psat[0] > 0 ? pi / Psat[0] : 0
        // Facteur de température de la surface intérieure (ISO 13788 § 5) : risque de moisissure si HR surface > 80 %
        let fRsi = (Ti - Te) != 0 ? (T[0] - Te) / (Ti - Te) : 0
        let tsiMoisi = Ti - (1 - fRsi) * (Ti - Te)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Condensation interstitielle", value: condenseIdx.isEmpty ? "Non" : "Oui (\(condenseIdx.count) interface(s))",
                      unit: "", highlight: true),
            KeyResult(label: "Marge minimale psat − p", value: Fmt.n(margeMin, 0), unit: "Pa"),
            KeyResult(label: "Sd total de la paroi", value: Fmt.n(sdT, 2), unit: "m"),
            KeyResult(label: "Coefficient U", value: Fmt.n(U, 3), unit: "W/(m²·K)"),
            KeyResult(label: "Température de surface intérieure", value: Fmt.n(T[0], 1), unit: "°C"),
            KeyResult(label: "HR à la surface intérieure", value: Fmt.pct(hrSurf * 100, 0), unit: ""),
        ]
        r.checks = [
            Check(label: "Absence de condensation interstitielle (p ≤ psat à chaque interface)",
                  computed: condenseIdx.isEmpty ? "p < psat partout" : "p > psat aux interfaces \(condenseIdx.map { String($0) }.joined(separator: ", "))",
                  limit: "p ≤ psat", status: condenseIdx.isEmpty ? (margeMin < 150 ? .warning : .ok) : .fail),
            checkLE("HR à la surface intérieure (risque de moisissure ISO 13788 § 5)", hrSurf * 100, 80, unit: "%", decimals: 0, warnAbove: 0.9),
        ]
        var rows: [[String]] = []
        rows.append(["Surface int.", Fmt.n(T[0], 1), Fmt.n(Psat[0], 0), Fmt.n(P[0], 0), "0", P[0] > Psat[0] ? "Condensation" : "Sec"])
        for k in c.indices {
            rows.append(["Après \(k + 1). \(c[k].nom)", Fmt.n(T[k + 1], 1), Fmt.n(Psat[k + 1], 0), Fmt.n(P[k + 1], 0),
                          Fmt.n(c[k].sd, 2), P[k + 1] > Psat[k + 1] ? "Condensation" : "Sec"])
        }
        r.tables = [
            ResultTable(title: "Profil de Glaser (de l'intérieur vers l'extérieur)",
                        headers: ["Interface", "θ (°C)", "psat (Pa)", "p (Pa)", "Sd couche (m)", "État"],
                        rows: rows, highlightRow: condenseIdx.first),
        ]
        r.steps = [
            Step(label: "Résistance totale et flux (ISO 6946)", formula: "RT = Rsi + Σ ej/λj + Rse",
                 substituted: "RT = \(Fmt.n(rs.rsi, 2)) + \(Fmt.n(Rt - rs.rsi - rs.rse, 3)) + \(Fmt.n(rs.rse, 2))",
                 result: "RT = \(Fmt.n(Rt, 3)) m²·K/W  →  U = \(Fmt.n(U, 3)) W/(m²·K)"),
            Step(label: "Température à une interface", formula: "θj = θi − (ΣR de θi à j / RT) × (θi − θe)",
                 substituted: "θ1 = \(Fmt.n(Ti, 1)) − (\(Fmt.n(rs.rsi, 2)) / \(Fmt.n(Rt, 3))) × (\(Fmt.n(Ti, 1)) − \(Fmt.n(Te, 1)))",
                 result: "θ surface int. = \(Fmt.n(T[0], 1)) °C"),
            Step(label: "Pressions de vapeur des ambiances", formula: "p = HR × psat(θ) ; psat = 610,5 exp(17,269 θ/(237,3+θ))",
                 substituted: "pi = \(Fmt.pct(hri * 100, 0)) × \(Fmt.n(isoPsat(Ti), 0)) ; pe = \(Fmt.pct(hre * 100, 0)) × \(Fmt.n(isoPsat(Te), 0))",
                 result: "pi = \(Fmt.n(pi, 0)) Pa ; pe = \(Fmt.n(pe, 0)) Pa"),
            Step(label: "Épaisseur d'air équivalente", formula: "Sd = Σ μj × ej",
                 substituted: c.map { "\(Fmt.n($0.mu, 0))×\(Fmt.n($0.e, 4))" }.joined(separator: " + "),
                 result: "Sd = \(Fmt.n(sdT, 2)) m"),
            Step(label: "Pression partielle à une interface (linéaire en Sd)", formula: "pj = pi − (ΣSd de i à j / Sd total) × (pi − pe)",
                 substituted: "profil tabulé ci-dessus", result: condenseIdx.isEmpty ? "p < psat sur toutes les interfaces" : "p > psat : condensation"),
        ]
        var notes = ["Facteur de température de la surface intérieure fRsi = \(Fmt.n(fRsi, 2)) (θsi = \(Fmt.n(tsiMoisi, 1)) °C).",
                     "Un pare-vapeur se place du côté chaud (intérieur) : règle usuelle Sd intérieur ≥ 5 × Sd extérieur pour les parois à ossature.",
                     "Le calcul est fait pour un seul couple de conditions : refaire le calcul pour le mois le plus froid."]
        if !condenseIdx.isEmpty {
            notes.insert("Condensation prévue : renforcer le frein-vapeur côté intérieur, réduire l'humidité intérieure (ventilation) ou augmenter la perméance des couches extérieures.", at: 0)
        }
        r.notes = notes
        return r
    }
}

// MARK: - Ponts thermiques

/// Valeurs Ψ par défaut (W/(m·K)) : Th-U fascicule 5 « Ponts thermiques » — valeurs par défaut
/// par type de liaison, pour une isolation intérieure (ITI) et une isolation extérieure (ITE) courantes.
private let isoPontsTypes: [(id: String, label: String, iti: Double, ite: Double)] = [
    ("plancher_inter", "Plancher intermédiaire / mur (refend de dalle)", 0.75, 0.10),
    ("plancher_bas", "Plancher bas / mur (dalle sur terre-plein ou vide sanitaire)", 0.55, 0.15),
    ("plancher_haut", "Plancher haut / mur (toiture-terrasse ou plafond)", 0.60, 0.10),
    ("mur_refend", "Mur de refend / mur extérieur", 0.45, 0.05),
    ("angle_sortant", "Angle sortant de deux murs extérieurs", 0.10, -0.05),
    ("menuiserie_tableau", "Liaison menuiserie / tableau de baie", 0.25, 0.10),
    ("menuiserie_appui", "Liaison menuiserie / appui de baie", 0.35, 0.12),
    ("menuiserie_linteau", "Liaison menuiserie / linteau (coffre de volet)", 0.40, 0.15),
    ("balcon", "Balcon ou loggia en console (dalle traversante)", 0.90, 0.60),
    ("acrotere", "Acrotère de toiture-terrasse", 0.70, 0.30),
    ("autre", "Autre liaison (Ψ saisi)", 0, 0),
]

private var isoPontsChoices: [Choice] { isoPontsTypes.map { Choice($0.id, $0.label) } }

struct IsoPontsThermiques: Calculator {
    let id = "iso.ponts-thermiques"
    let title = "Ponts thermiques linéiques Ψ et ratio moyen"
    let category = Cat.isolation
    let summary = "Déperditions par ponts thermiques linéiques (jusqu'à 6 liaisons) et ratio de transmission thermique linéique moyen comparé à l'exigence RE2020."
    let references = ["Règles Th-Bât, fascicule 5 « Ponts thermiques » (valeurs par défaut de Ψ)",
                      "Arrêté du 4 août 2021 (RE2020), exigences de moyens : ratio de transmission thermique linéique moyen global ratio_Ψ ≤ 0,33 W/(m²SRT·K) et Ψ9 moyen des liaisons plancher intermédiaire / mur ≤ 0,6 W/(m·K)",
                      "NF EN ISO 10211:2017 (calcul numérique des ponts thermiques)",
                      "NF EN ISO 14683:2017 (valeurs par défaut de Ψ)"]
    let limits = ["Les Ψ par défaut sont majorants : un calcul ISO 10211 (ou un justificatif de système) donne des valeurs plus favorables",
                  "Ponts thermiques ponctuels (χ) non comptés : négligeables si leur densité reste faible (ISO 14683)",
                  "Ratio RE2020 calculé sur la surface de référence saisie (SRT) ; l'exigence réglementaire se vérifie sur la SRT du permis de construire"]

    var fields: [Field] {
        var f: [Field] = [
            .choice("iso", "Position de l'isolant", [
                Choice("iti", "Isolation par l'intérieur (ITI)"),
                Choice("ite", "Isolation par l'extérieur (ITE) ou répartie")], "ite", group: "Projet"),
            .number("srt", "Surface de référence SRT (ou surface habitable)", unit: "m²", 100, min: 1, step: 1, group: "Projet"),
            .number("dtbase", "Écart de température de base Δθ", unit: "K", 24, min: 1, step: 1, group: "Projet",
                    help: "Par exemple 19 °C intérieur − (−5 °C) extérieur = 24 K"),
        ]
        let defs: [(String, Double, Double)] = [
            ("plancher_inter", 30, 0.75), ("plancher_bas", 36, 0.55), ("plancher_haut", 36, 0.60),
            ("menuiserie_tableau", 24, 0.25), ("autre", 0, 0.10), ("autre", 0, 0.10),
        ]
        for k in 1...6 {
            let g = "Liaison \(k)"
            let d = defs[k - 1]
            f.append(.choice("type\(k)", "Type de liaison", isoPontsChoices, d.0, group: g))
            f.append(.number("lg\(k)", "Longueur", unit: "m", d.1, min: 0, step: 0.5, group: g))
            f.append(.number("psi\(k)", "Ψ si « Autre »", unit: "W/(m·K)", d.2, min: 0, step: 0.01, group: g))
        }
        return f
    }

    func compute(_ i: Inputs) -> CalcResult {
        let ite = i.str("iso") == "ite"
        let srt = i.num("srt"), dt = i.num("dtbase")
        guard srt > 0 else { return .failure("La surface de référence doit être positive.") }
        guard dt > 0 else { return .failure("L'écart de température doit être positif.") }

        struct Ligne { let label: String; let L: Double; let psi: Double; var H: Double { L * psi } }
        var lignes: [Ligne] = []
        var psiPlancherInter = 0.0
        for k in 1...6 {
            let id = i.str("type\(k)")
            guard let t = isoPontsTypes.first(where: { $0.id == id }) else { continue }
            let L = i.num("lg\(k)")
            if L <= 0 { continue }
            let psi = id == "autre" ? i.num("psi\(k)") : (ite ? t.ite : t.iti)
            if psi < -1 || psi > 3 { return .failure("Liaison \(k) : valeur de Ψ hors plage plausible (−1 à 3 W/(m·K)).") }
            if id == "plancher_inter" { psiPlancherInter = max(psiPlancherInter, psi) }
            lignes.append(Ligne(label: t.label, L: L, psi: psi))
        }
        if lignes.isEmpty { return .failure("Aucune liaison saisie : renseigner au moins une longueur positive.") }

        let Hpt = lignes.reduce(0) { $0 + $1.H }
        let ratio = Hpt / srt
        let longTot = lignes.reduce(0) { $0 + $1.L }
        let psiMoyen = longTot > 0 ? Hpt / longTot : 0
        let deperdition = Hpt * dt
        let kwhAn = deperdition * 2400 / 1000 // ≈ 2400 h de degrés-heures équivalents pleine charge (ordre de grandeur)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Ratio de ponts thermiques", value: Fmt.n(ratio, 3), unit: "W/(m²·K)", highlight: true),
            KeyResult(label: "Déperdition linéique HΨ", value: Fmt.n(Hpt, 2), unit: "W/K"),
            KeyResult(label: "Déperdition au Δθ de base", value: Fmt.n(deperdition, 0), unit: "W"),
            KeyResult(label: "Ψ moyen pondéré", value: Fmt.n(psiMoyen, 3), unit: "W/(m·K)"),
            KeyResult(label: "Longueur totale de liaisons", value: Fmt.n(longTot, 1), unit: "m"),
            KeyResult(label: "Ordre de grandeur annuel", value: Fmt.n(kwhAn, 0), unit: "kWh/an"),
        ]
        r.checks = [
            checkLE("Ratio linéique moyen global ratio_Ψ (RE2020)", ratio, 0.33, unit: "W/(m²·K)", decimals: 3, warnAbove: 0.85),
        ]
        if psiPlancherInter > 0 {
            r.checks.append(checkLE("Ψ9 liaison plancher intermédiaire / mur (RE2020)", psiPlancherInter, 0.60, unit: "W/(m·K)", decimals: 2, warnAbove: 0.85))
        }
        var rows: [[String]] = []
        for l in lignes {
            rows.append([l.label, Fmt.n(l.L, 1), Fmt.n(l.psi, 3), Fmt.n(l.H, 2), Fmt.pct(Hpt > 0 ? 100 * l.H / Hpt : 0, 0)])
        }
        rows.append(["Total", Fmt.n(longTot, 1), "—", Fmt.n(Hpt, 2), "100 %"])
        r.tables = [ResultTable(title: "Détail des liaisons (\(ite ? "ITE / isolation répartie" : "ITI"))",
                                headers: ["Liaison", "L (m)", "Ψ (W/(m·K))", "L·Ψ (W/K)", "Part"],
                                rows: rows, highlightRow: rows.count - 1)]
        r.steps = [
            Step(label: "Déperdition d'un pont thermique linéique", formula: "Hψ,j = Lj × Ψj",
                 substituted: lignes.map { "\(Fmt.n($0.L, 1))×\(Fmt.n($0.psi, 3))" }.joined(separator: " + "),
                 result: "HΨ = \(Fmt.n(Hpt, 2)) W/K"),
            Step(label: "Ratio de transmission thermique linéique moyen", formula: "ratioΨ = Σ (Lj × Ψj) / SRT",
                 substituted: "ratioΨ = \(Fmt.n(Hpt, 2)) / \(Fmt.n(srt, 1))",
                 result: "ratioΨ = \(Fmt.n(ratio, 3)) W/(m²·K)"),
            Step(label: "Déperdition au régime de base", formula: "Φ = HΨ × Δθ",
                 substituted: "Φ = \(Fmt.n(Hpt, 2)) × \(Fmt.n(dt, 0))", result: "Φ = \(Fmt.n(deperdition, 0)) W"),
        ]
        r.notes = ["Pour mémoire, exigence RT2012 : ratio_Ψ ≤ 0,28 W/(m²SRT·K). Valeurs par défaut Th-U fascicule 5 ; en ITE les Ψ chutent fortement (plancher intermédiaire 0,75 → 0,10 W/(m·K)).",
                   "Les ponts thermiques représentent couramment 20 à 30 % des déperditions de l'enveloppe d'un bâtiment isolé par l'intérieur.",
                   "L'estimation annuelle (2 400 h équivalentes pleine charge) n'est qu'un ordre de grandeur, non une méthode réglementaire."]
        return r
    }
}
