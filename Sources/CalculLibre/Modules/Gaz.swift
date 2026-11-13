import Foundation

enum GazModules {
    static let all: [any Calculator] = [GazTuyauterie(), GazCapaciteTampon(), GazConversionGPL(), GazConvertisseurDebit()]
}

// MARK: - Données des gaz (NF EN 437:2021, gaz d'essai, 15 °C et 1013,25 mbar, sec)

private struct GazType {
    let id, nom: String
    let pcs: Double      // MJ/m³ (15 °C, 1013,25 mbar)
    let pci: Double      // MJ/m³
    let d: Double        // densité relative à l'air sec
    /// Masse volumique (kg/m³) à 15 °C, 1013,25 mbar — air sec : 1,2255 kg/m³
    var rho: Double { d * 1.2255 }
    var pcsMasse: Double { pcs / rho }   // MJ/kg
    var pciMasse: Double { pci / rho }
    /// Indice de Wobbe supérieur et inférieur (MJ/m³)
    var ws: Double { pcs / d.squareRoot() }
    var wi: Double { pci / d.squareRoot() }
}

private let gazTypes: [GazType] = [
    GazType(id: "g20", nom: "G20 — gaz naturel type H (méthane)", pcs: 37.78, pci: 34.02, d: 0.555),
    GazType(id: "g25", nom: "G25 — gaz naturel type L (86 % CH₄ / 14 % N₂)", pcs: 32.49, pci: 29.25, d: 0.612),
    GazType(id: "g31", nom: "G31 — propane", pcs: 95.65, pci: 88.00, d: 1.550),
    GazType(id: "g30", nom: "G30 — butane", pcs: 125.81, pci: 116.09, d: 2.075),
]

private func gaz(_ id: String) -> GazType { gazTypes.first { $0.id == id } ?? gazTypes[0] }
private let choixGaz: [Choice] = gazTypes.map { Choice($0.id, $0.nom) }

/// Facteur de passage des conditions 15 °C aux conditions normales 0 °C (volume plus petit à 0 °C).
private let f15vers0 = 273.15 / 288.15   // ≈ 0,9479

// MARK: - Tuyauterie gaz (Renouard)

/// Tubes disponibles : (famille, désignation, diamètre intérieur mm)
private struct Tube { let fam, nom: String; let di: Double }
private let tubes: [Tube] = [
    // Cuivre écroui NF EN 1057 (ext × épaisseur)
    Tube(fam: "cuivre", nom: "Cu 10 × 1", di: 8), Tube(fam: "cuivre", nom: "Cu 12 × 1", di: 10),
    Tube(fam: "cuivre", nom: "Cu 14 × 1", di: 12), Tube(fam: "cuivre", nom: "Cu 16 × 1", di: 14),
    Tube(fam: "cuivre", nom: "Cu 18 × 1", di: 16), Tube(fam: "cuivre", nom: "Cu 22 × 1", di: 20),
    Tube(fam: "cuivre", nom: "Cu 28 × 1", di: 26), Tube(fam: "cuivre", nom: "Cu 35 × 1,5", di: 32),
    Tube(fam: "cuivre", nom: "Cu 42 × 1,5", di: 39), Tube(fam: "cuivre", nom: "Cu 54 × 2", di: 50),
    // Acier soudable/filetable NF EN 10255 série M
    Tube(fam: "acier", nom: "Acier DN 15 (21,3 × 2,6)", di: 16.1), Tube(fam: "acier", nom: "Acier DN 20 (26,9 × 2,6)", di: 21.7),
    Tube(fam: "acier", nom: "Acier DN 25 (33,7 × 3,2)", di: 27.3), Tube(fam: "acier", nom: "Acier DN 32 (42,4 × 3,2)", di: 36.0),
    Tube(fam: "acier", nom: "Acier DN 40 (48,3 × 3,2)", di: 41.9), Tube(fam: "acier", nom: "Acier DN 50 (60,3 × 3,6)", di: 53.1),
    Tube(fam: "acier", nom: "Acier DN 65 (76,1 × 3,6)", di: 68.9), Tube(fam: "acier", nom: "Acier DN 80 (88,9 × 4,0)", di: 80.9),
    // Polyéthylène NF EN 1555, SDR 11 (enterré)
    Tube(fam: "pe", nom: "PE 20 × 2 (SDR 11)", di: 16), Tube(fam: "pe", nom: "PE 25 × 2,3 (SDR 11)", di: 20.4),
    Tube(fam: "pe", nom: "PE 32 × 3 (SDR 11)", di: 26), Tube(fam: "pe", nom: "PE 40 × 3,7 (SDR 11)", di: 32.6),
    Tube(fam: "pe", nom: "PE 50 × 4,6 (SDR 11)", di: 40.8), Tube(fam: "pe", nom: "PE 63 × 5,8 (SDR 11)", di: 51.4),
]

struct GazTuyauterie: Calculator {
    let id = "gaz.tuyauterie"
    let title = "Tuyauterie gaz (formule de Renouard)"
    let category = Cat.gaz
    let summary = "Diamètre d'une canalisation de gaz selon le débit, la longueur et la perte de pression admissible, par la formule de Renouard linéaire (basse pression) ou quadratique (moyenne pression)."
    let references = ["NF DTU 61.1 P4 (installations de gaz — calcul des diamètres, formule de Renouard)",
                      "Arrêté du 23 février 2018 relatif aux règles techniques et de sécurité applicables aux installations de gaz combustible",
                      "NF EN 1057 (cuivre), NF EN 10255 (acier), NF EN 1555 (polyéthylène)",
                      "NF EN 437 (gaz d'essai : densités relatives)"]
    let limits = ["Formule de Renouard valable pour Q/D ≤ 150 (régime turbulent lisse, exposant 1,82)",
                  "Longueur à saisir en longueur équivalente : ajouter l'équivalent des coudes, tés et robinets (usuellement +10 à +20 %)",
                  "Renouard linéaire : pressions de service jusqu'à 400 mbar avec une perte faible ; au-delà, forme quadratique obligatoire",
                  "Tube droit sans compteur ni détendeur : leurs pertes propres sont à retrancher de la perte admissible"]

    var fields: [Field] {[
        .choice("gaz", "Gaz distribué", choixGaz, "g20", group: "Gaz"),
        .choice("mode", "Je connais", [Choice("q", "Le débit en m³/h"), Choice("p", "La puissance en kW")], "p", group: "Gaz"),
        .number("q", "Débit", unit: "m³/h", 3, min: 0.01, group: "Gaz"),
        .number("pkw", "Puissance utile des appareils", unit: "kW", 30, min: 0.1, group: "Gaz"),
        .number("sim", "Coefficient de simultanéité", unit: "", 1, min: 0.3, max: 1, step: 0.05, group: "Gaz"),
        .number("l", "Longueur équivalente", unit: "m", 15, min: 0.1, group: "Canalisation"),
        .choice("fam", "Nature du tube", [Choice("cuivre", "Cuivre (NF EN 1057)"), Choice("acier", "Acier (NF EN 10255)"), Choice("pe", "Polyéthylène SDR 11 (NF EN 1555)")], "cuivre", group: "Canalisation"),
        .choice("regime", "Régime de calcul", [Choice("bp", "Renouard linéaire (basse pression)"), Choice("mp", "Renouard quadratique (moyenne pression)")], "bp", group: "Pression"),
        .number("pserv", "Pression de service", unit: "mbar", 21, min: 1, max: 4000, group: "Pression",
                help: "21 mbar gaz naturel BP, 37 mbar propane, 300 mbar réseau MPB"),
        .number("dpadm", "Perte de pression admissible", unit: "mbar", 1, min: 0.05, group: "Pression",
                help: "NF DTU 61.1 : 1 mbar en gaz naturel 21 mbar, usuellement 1,5 à 2 mbar en propane 37 mbar"),
    ]}

    /// Renouard linéaire : ΔP [mbar] = 23 200 × s × L[m] × Q^1,82 / D[mm]^4,82
    private func renouardBP(s: Double, l: Double, q: Double, d: Double) -> Double {
        23_200 * s * l * pow(q, 1.82) / pow(d, 4.82)
    }
    /// Renouard quadratique : P1² − P2² [bar²] = 51,8 × s × L[m] × Q^1,82 / D[mm]^4,82
    private func renouardMP(s: Double, l: Double, q: Double, d: Double) -> Double {
        51.8 * s * l * pow(q, 1.82) / pow(d, 4.82)
    }

    func compute(_ i: Inputs) -> CalcResult {
        let g = gaz(i.str("gaz"))
        let L = i.num("l"), dpAdm = i.num("dpadm"), pServ = i.num("pserv")
        guard L > 0, dpAdm > 0, pServ > 0 else { return .failure("Longueur, perte admissible et pression de service doivent être positives.") }
        let q: Double
        if i.str("mode") == "p" {
            let pkw = i.num("pkw") * min(1, max(0.1, i.num("sim")))
            guard pkw > 0 else { return .failure("Puissance invalide.") }
            q = pkw * 3.6 / g.pci      // kW → m³/h sur PCI (15 °C)
        } else {
            q = i.num("q") * min(1, max(0.1, i.num("sim")))
        }
        guard q > 0 else { return .failure("Débit invalide.") }
        let mp = i.str("regime") == "mp"
        let pAbs1 = pServ / 1000 + 1.01325      // bar absolus
        guard dpAdm / 1000 < pAbs1 else { return .failure("Perte admissible supérieure à la pression absolue de service.") }
        let pAbs2 = pAbs1 - dpAdm / 1000
        let cible = mp ? pAbs1 * pAbs1 - pAbs2 * pAbs2 : dpAdm

        func perte(_ d: Double) -> Double { mp ? renouardMP(s: g.d, l: L, q: q, d: d) : renouardBP(s: g.d, l: L, q: q, d: d) }
        func dpMbar(_ d: Double) -> Double {
            if !mp { return perte(d) }
            let p2c = pAbs1 * pAbs1 - perte(d)
            return p2c <= 0 ? .infinity : (pAbs1 - p2c.squareRoot()) * 1000
        }

        let dispo = tubes.filter { $0.fam == i.str("fam") }
        guard !dispo.isEmpty else { return .failure("Famille de tube inconnue.") }
        // Diamètre théorique (inversion de Renouard)
        let dTh = pow(23_200 * g.d * L * pow(q, 1.82) / (mp ? cible / 51.8 * 23_200 : cible), 1 / 4.82)
        var rows: [[String]] = []
        var choisi: Tube?
        var hl: Int?
        for t in dispo {
            let dp = dpMbar(t.di)
            let v = q / 3600 / (Double.pi * pow(t.di / 1000, 2) / 4)
            let qd = q / t.di
            let ok = dp <= dpAdm && qd <= 150
            if choisi == nil && ok { choisi = t; hl = rows.count }
            rows.append([t.nom, Fmt.u(t.di, "mm", 1), dp.isFinite ? Fmt.u(dp, "mbar", 3) : "—", Fmt.u(v, "m/s", 1), Fmt.n(qd, 1),
                         ok ? "OK" : (qd > 150 ? "Q/D > 150" : "ΔP trop forte")])
        }
        guard let t = choisi else { return .failure("Aucun tube de cette famille ne convient : augmenter la perte admissible, fractionner le réseau ou passer en moyenne pression.") }
        let dp = dpMbar(t.di)
        let v = q / 3600 / (Double.pi * pow(t.di / 1000, 2) / 4)
        let vLim = pServ > 100 ? 20.0 : 6.0

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Tube retenu", value: t.nom, unit: "", highlight: true),
            KeyResult(label: "Diamètre intérieur", value: Fmt.n(t.di, 1), unit: "mm"),
            KeyResult(label: "Perte de pression", value: Fmt.n(dp, 3), unit: "mbar", highlight: true),
            KeyResult(label: "Débit de calcul", value: Fmt.n(q, 2), unit: "m³/h"),
            KeyResult(label: "Puissance correspondante (PCI)", value: Fmt.n(q * g.pci / 3.6, 1), unit: "kW"),
            KeyResult(label: "Vitesse du gaz", value: Fmt.n(v, 1), unit: "m/s"),
            KeyResult(label: "Diamètre intérieur théorique", value: Fmt.n(dTh, 1), unit: "mm"),
        ]
        r.checks = [
            checkLE("Perte de pression ΔP", dp, dpAdm, unit: "mbar", decimals: 3, warnAbove: 0.9),
            checkLE("Domaine de validité de Renouard (Q/D)", q / t.di, 150, decimals: 2),
            checkLE("Vitesse du gaz (critère usuel)", v, vLim, unit: "m/s", decimals: 1),
        ]
        r.steps = [
            Step(label: "Débit de calcul", formula: i.str("mode") == "p" ? "Q = P × 3,6 / PCI × ks" : "Q = Q_appareils × ks",
                 substituted: i.str("mode") == "p" ? "Q = \(Fmt.n(i.num("pkw"))) × 3,6 / \(Fmt.n(g.pci)) × \(Fmt.n(i.num("sim"), 2))" : "Q = \(Fmt.n(i.num("q"))) × \(Fmt.n(i.num("sim"), 2))",
                 result: "Q = \(Fmt.n(q, 2)) m³/h"),
            Step(label: mp ? "Renouard quadratique (moyenne pression)" : "Renouard linéaire (basse pression)",
                 formula: mp ? "P1² − P2² = 51,8 × s × L × Q^1,82 / D^4,82   (P en bar abs, L en m, Q en m³/h, D en mm)"
                             : "ΔP = 23 200 × s × L × Q^1,82 / D^4,82   (ΔP en mbar, L en m, Q en m³/h, D en mm)",
                 substituted: mp ? "P1² − P2² = 51,8 × \(Fmt.n(g.d, 3)) × \(Fmt.n(L)) × \(Fmt.n(q, 2))^1,82 / \(Fmt.n(t.di, 1))^4,82"
                                 : "ΔP = 23 200 × \(Fmt.n(g.d, 3)) × \(Fmt.n(L)) × \(Fmt.n(q, 2))^1,82 / \(Fmt.n(t.di, 1))^4,82",
                 result: "ΔP = \(Fmt.n(dp, 3)) mbar"),
            Step(label: "Diamètre intérieur minimal", formula: "D = [23 200 × s × L × Q^1,82 / ΔP_adm]^(1/4,82)",
                 substituted: "ΔP_adm = \(Fmt.n(dpAdm, 2)) mbar", result: "D ≥ \(Fmt.n(dTh, 1)) mm → \(t.nom)"),
            Step(label: "Vitesse du gaz", formula: "v = Q / (3600 × π D² / 4)",
                 substituted: "v = \(Fmt.n(q, 2)) / (3600 × π × \(Fmt.n(t.di / 1000, 4))² / 4)", result: "v = \(Fmt.n(v, 1)) m/s"),
            Step(label: "Domaine de validité", formula: "Q / D ≤ 150",
                 substituted: "\(Fmt.n(q, 2)) / \(Fmt.n(t.di, 1))", result: Fmt.n(q / t.di, 2)),
        ]
        r.tables = [ResultTable(title: "Tubes de la famille retenue (L = \(Fmt.n(L)) m, Q = \(Fmt.n(q, 2)) m³/h)",
                                headers: ["Tube", "D intérieur", "ΔP", "Vitesse", "Q/D", "Statut"], rows: rows, highlightRow: hl)]
        r.notes = ["Gaz : \(g.nom), densité relative s = \(Fmt.n(g.d, 3)), PCI = \(Fmt.n(g.pci)) MJ/m³ (15 °C, 1013,25 mbar).",
                   "Longueur équivalente : compter environ 0,5 à 1 m par coude et 1 à 2 m par robinet de dimension courante, ou majorer la longueur développée de 10 à 20 %.",
                   "Vitesses usuelles : ≤ 6 m/s en basse pression (bruit), jusqu'à 20 m/s en moyenne pression."]
        if i.str("fam") == "pe" { r.notes.append("Le polyéthylène n'est admis qu'en partie enterrée extérieure, avec transition acier avant pénétration dans le bâtiment (arrêté du 23 février 2018).") }
        return r
    }
}

// MARK: - Capacité tampon

struct GazCapaciteTampon: Calculator {
    let id = "gaz.capacite-tampon"
    let title = "Capacité tampon d'un réseau gaz"
    let category = Cat.gaz
    let summary = "Volume de capacité tampon à interposer entre la détente et les appareils : 1/500 du débit horaire jusqu'à 50 mbar, 1/1000 de 50 à 400 mbar, comparé au volume propre de la tuyauterie."
    let references = ["NF DTU 61.1 P1 et P4 (installations de gaz dans les bâtiments d'habitation)",
                      "Arrêté du 23 février 2018 (installations de gaz combustible — organes de détente et de régulation)",
                      "Règle professionnelle : volume tampon ≥ Q/500 (P ≤ 50 mbar) et ≥ Q/1000 (50 < P ≤ 400 mbar)"]
    let limits = ["Règle de proportion interprétée comme : V[m³] ≥ Q[m³/h] / 500 (ou / 1000), c'est-à-dire 2 L (ou 1 L) de volume par m³/h de débit horaire",
                  "La règle visant la stabilisation de la détente, le volume propre des tuyauteries situées en aval du détendeur est comptabilisé",
                  "Ne remplace pas les prescriptions du constructeur du détendeur ni les exigences propres aux appareils à brûleur modulant",
                  "Au-delà de 400 mbar, dimensionnement spécifique hors du champ de cette règle"]

    var fields: [Field] {[
        .choice("gaz", "Gaz distribué", choixGaz, "g20", group: "Installation"),
        .choice("mode", "Je connais", [Choice("q", "Le débit horaire en m³/h"), Choice("p", "La puissance en kW")], "p", group: "Installation"),
        .number("q", "Débit horaire", unit: "m³/h", 5, min: 0.01, group: "Installation"),
        .number("pkw", "Puissance utile installée", unit: "kW", 50, min: 0.1, group: "Installation"),
        .number("pserv", "Pression en aval de la détente", unit: "mbar", 21, min: 1, max: 400, group: "Installation"),
        .number("l", "Longueur de tuyauterie en aval", unit: "m", 25, min: 0, group: "Tuyauterie existante"),
        .number("di", "Diamètre intérieur de cette tuyauterie", unit: "mm", 26, min: 4, group: "Tuyauterie existante"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let g = gaz(i.str("gaz"))
        let pServ = i.num("pserv")
        guard pServ > 0, pServ <= 400 else { return .failure("La règle du 1/500 — 1/1000 s'applique jusqu'à 400 mbar.") }
        let q: Double
        if i.str("mode") == "p" {
            let pkw = i.num("pkw")
            guard pkw > 0 else { return .failure("Puissance invalide.") }
            q = pkw * 3.6 / g.pci
        } else { q = i.num("q") }
        guard q > 0 else { return .failure("Débit invalide.") }
        let ratio: Double = pServ <= 50 ? 500 : 1000
        let vMini = q / ratio                                  // m³
        let di = i.num("di") / 1000, L = max(0, i.num("l"))
        guard di > 0 else { return .failure("Diamètre intérieur invalide.") }
        let vTuy = Double.pi * di * di / 4 * L                 // m³
        let manque = max(0, vMini - vTuy)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Volume tampon minimal", value: Fmt.n(vMini * 1000, 1), unit: "L", highlight: true),
            KeyResult(label: "Règle appliquée", value: pServ <= 50 ? "1/500" : "1/1000", unit: ""),
            KeyResult(label: "Débit horaire de calcul", value: Fmt.n(q, 2), unit: "m³/h"),
            KeyResult(label: "Volume propre de la tuyauterie", value: Fmt.n(vTuy * 1000, 1), unit: "L"),
            KeyResult(label: "Volume complémentaire à prévoir", value: Fmt.n(manque * 1000, 1), unit: "L", highlight: manque > 0),
        ]
        r.checks = [checkGE("Volume disponible en aval ≥ volume tampon minimal", vTuy * 1000, vMini * 1000, unit: "L", decimals: 1)]
        r.steps = [
            Step(label: "Débit horaire", formula: i.str("mode") == "p" ? "Q = P × 3,6 / PCI" : "Q saisi",
                 substituted: i.str("mode") == "p" ? "Q = \(Fmt.n(i.num("pkw"))) × 3,6 / \(Fmt.n(g.pci))" : "", result: "Q = \(Fmt.n(q, 2)) m³/h"),
            Step(label: "Volume tampon minimal", formula: pServ <= 50 ? "V ≥ Q / 500   (P ≤ 50 mbar)" : "V ≥ Q / 1000   (50 < P ≤ 400 mbar)",
                 substituted: "V ≥ \(Fmt.n(q, 2)) / \(Fmt.n(ratio, 0))", result: "V ≥ \(Fmt.n(vMini, 5)) m³ = \(Fmt.n(vMini * 1000, 1)) L"),
            Step(label: "Volume propre de la tuyauterie aval", formula: "Vt = π D² / 4 × L",
                 substituted: "Vt = π × \(Fmt.n(di, 4))² / 4 × \(Fmt.n(L))", result: "Vt = \(Fmt.n(vTuy * 1000, 1)) L"),
            Step(label: "Complément", formula: "Vc = max(0 ; V − Vt)",
                 substituted: "Vc = \(Fmt.n(vMini * 1000, 1)) − \(Fmt.n(vTuy * 1000, 1))", result: "Vc = \(Fmt.n(manque * 1000, 1)) L"),
        ]
        // Longueurs de tube équivalentes au volume manquant
        if manque > 0 {
            var rows: [[String]] = []
            for t in tubes where ["cuivre", "acier"].contains(t.fam) {
                let sec = Double.pi * pow(t.di / 1000, 2) / 4
                guard sec > 0 else { continue }
                rows.append([t.nom, Fmt.u(sec * 1000 * 1000, "L/m", 3), Fmt.u(manque / sec, "m", 1)])
            }
            r.tables = [ResultTable(title: "Longueur de tube équivalente au volume complémentaire", headers: ["Tube", "Volume linéique", "Longueur"], rows: rows)]
        }
        var rows2: [[String]] = []
        for qq in [1.0, 2, 5, 10, 20, 50, 100] {
            rows2.append([Fmt.u(qq, "m³/h", 0), Fmt.u(qq / 500 * 1000, "L", 1), Fmt.u(qq / 1000 * 1000, "L", 1)])
        }
        r.tables.append(ResultTable(title: "Volume tampon selon le débit", headers: ["Débit horaire", "≤ 50 mbar (1/500)", "50 à 400 mbar (1/1000)"], rows: rows2))
        r.notes = ["Interprétation retenue : la capacité tampon exprimée en m³ vaut au minimum le débit horaire en m³/h divisé par 500 (jusqu'à 50 mbar) ou par 1000 (de 50 à 400 mbar), soit 2 L ou 1 L par m³/h.",
                   "Le volume peut être constitué par la tuyauterie elle-même (tronçon de diamètre supérieur) ou par une capacité dédiée placée immédiatement en aval du détendeur.",
                   "Gaz : \(g.nom), PCI = \(Fmt.n(g.pci)) MJ/m³."]
        return r
    }
}

// MARK: - Conversion GPL / gaz naturel

struct GazConversionGPL: Calculator {
    let id = "gaz.conversion-gpl"
    let title = "Conversion GPL / gaz naturel"
    let category = Cat.gaz
    let summary = "Équivalences entre gaz naturel, propane et butane : PCS, PCI, débits volumiques et massiques à puissance égale, indices de Wobbe et interchangeabilité."
    let references = ["NF EN 437:2021 (gaz d'essai — pouvoirs calorifiques, densités, indices de Wobbe)",
                      "NF EN 16726 / NF EN 589 et NF EN 437 (familles et groupes de gaz)",
                      "Arrêté du 23 février 2018 (installations de gaz combustible)",
                      "NF EN 203-1 (appareils de cuisson : adaptation au gaz et aux pressions de raccordement)"]
    let limits = ["Valeurs des gaz de référence NF EN 437 à 15 °C et 1013,25 mbar, gaz sec : un gaz distribué réel s'en écarte de quelques pour cent",
                  "Équivalence de débit établie à puissance utile identique (même rendement d'appareil)",
                  "L'interchangeabilité par l'indice de Wobbe suppose la même pression d'alimentation et le même injecteur : le changement de famille de gaz exige le kit constructeur"]

    var fields: [Field] {[
        .choice("source", "Gaz de départ", choixGaz, "g20", group: "Conversion"),
        .choice("cible", "Gaz d'arrivée", choixGaz, "g31", group: "Conversion"),
        .choice("base", "Base de calcul", [Choice("pci", "PCI (pouvoir calorifique inférieur)"), Choice("pcs", "PCS (pouvoir calorifique supérieur)")], "pci", group: "Conversion"),
        .choice("ref", "Conditions de référence", [Choice("t15", "15 °C, 1013,25 mbar (NF EN 437)"), Choice("t0", "0 °C, 1013,25 mbar (normal)")], "t15", group: "Conversion"),
        .choice("mode", "Donnée connue", [Choice("q", "Débit du gaz de départ (m³/h)"), Choice("p", "Puissance (kW)")], "q", group: "Quantité"),
        .number("q", "Débit du gaz de départ", unit: "m³/h", 3, min: 0.001, group: "Quantité"),
        .number("pkw", "Puissance", unit: "kW", 25, min: 0.01, group: "Quantité"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let a = gaz(i.str("source")), b = gaz(i.str("cible"))
        let pcs = i.str("base") == "pcs"
        let fRef = i.str("ref") == "t0" ? f15vers0 : 1.0   // volume à 0 °C plus petit → PCV plus élevé
        // Pouvoir calorifique volumique dans les conditions choisies (MJ/m³) : H(0 °C) = H(15 °C) / f
        let ha = (pcs ? a.pcs : a.pci) / fRef, hb = (pcs ? b.pcs : b.pci) / fRef
        let rhoA = a.rho / fRef, rhoB = b.rho / fRef
        guard ha > 0, hb > 0 else { return .failure("Pouvoir calorifique nul : gaz invalide.") }
        let P: Double, qa: Double
        if i.str("mode") == "p" {
            P = i.num("pkw"); guard P > 0 else { return .failure("Puissance invalide.") }
            qa = P * 3.6 / ha
        } else {
            qa = i.num("q"); guard qa > 0 else { return .failure("Débit invalide.") }
            P = qa * ha / 3.6
        }
        let qb = P * 3.6 / hb
        let ma = qa * rhoA, mb = qb * rhoB

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Débit équivalent en \(b.id.uppercased())", value: Fmt.n(qb, 3), unit: "m³/h", highlight: true),
            KeyResult(label: "Rapport des débits volumiques", value: Fmt.n(qb / qa, 3), unit: "", highlight: true),
            KeyResult(label: "Puissance", value: Fmt.n(P, 2), unit: "kW"),
            KeyResult(label: "Débit massique gaz de départ", value: Fmt.n(ma, 3), unit: "kg/h"),
            KeyResult(label: "Débit massique gaz d'arrivée", value: Fmt.n(mb, 3), unit: "kg/h"),
            KeyResult(label: "Indices de Wobbe (sup.) départ / arrivée", value: "\(Fmt.n(a.ws, 2)) / \(Fmt.n(b.ws, 2))", unit: "MJ/m³"),
        ]
        let ecart = 100 * (b.ws - a.ws) / a.ws
        r.checks = [Check(label: "Écart d'indice de Wobbe (interchangeabilité sans réglage)",
                          computed: Fmt.pct(ecart, 1), limit: "|écart| ≤ 5 % (sinon injecteurs et réglages à changer)",
                          status: abs(ecart) <= 5 ? .ok : .warning)]
        r.steps = [
            Step(label: "Pouvoir calorifique volumique", formula: pcs ? "PCS du gaz (NF EN 437)" : "PCI du gaz (NF EN 437)",
                 substituted: "\(a.id.uppercased()) : \(Fmt.n(ha, 2)) MJ/m³ — \(b.id.uppercased()) : \(Fmt.n(hb, 2)) MJ/m³",
                 result: "soit \(Fmt.n(ha / 3.6, 3)) et \(Fmt.n(hb / 3.6, 3)) kWh/m³"),
            Step(label: "Puissance", formula: "P = Q × H / 3,6",
                 substituted: "P = \(Fmt.n(qa, 3)) × \(Fmt.n(ha, 2)) / 3,6", result: "P = \(Fmt.n(P, 2)) kW"),
            Step(label: "Débit équivalent à puissance égale", formula: "Q₂ = Q₁ × H₁ / H₂",
                 substituted: "Q₂ = \(Fmt.n(qa, 3)) × \(Fmt.n(ha, 2)) / \(Fmt.n(hb, 2))", result: "Q₂ = \(Fmt.n(qb, 3)) m³/h"),
            Step(label: "Débits massiques", formula: "qm = Q × ρ",
                 substituted: "ρ(\(a.id.uppercased())) = \(Fmt.n(rhoA, 4)) kg/m³ ; ρ(\(b.id.uppercased())) = \(Fmt.n(rhoB, 4)) kg/m³",
                 result: "\(Fmt.n(ma, 3)) kg/h → \(Fmt.n(mb, 3)) kg/h"),
            Step(label: "Indice de Wobbe", formula: "W = PCS / √d",
                 substituted: "W(\(a.id.uppercased())) = \(Fmt.n(a.pcs, 2)) / √\(Fmt.n(a.d, 3)) ; W(\(b.id.uppercased())) = \(Fmt.n(b.pcs, 2)) / √\(Fmt.n(b.d, 3))",
                 result: "\(Fmt.n(a.ws, 2)) → \(Fmt.n(b.ws, 2)) MJ/m³ (écart \(Fmt.pct(ecart, 1)))"),
        ]
        var rows: [[String]] = []
        var hl: Int?
        for (k, g) in gazTypes.enumerated() {
            let hv = (pcs ? g.pcs : g.pci) / fRef
            if g.id == b.id { hl = k }
            rows.append([g.nom, Fmt.u(g.pcs, "MJ/m³"), Fmt.u(g.pci, "MJ/m³"), Fmt.u(g.pcsMasse, "MJ/kg"),
                         Fmt.n(g.d, 3), Fmt.u(g.rho / fRef, "kg/m³", 3), Fmt.u(g.ws, "MJ/m³"), Fmt.u(P * 3.6 / hv, "m³/h", 3)])
        }
        r.tables = [ResultTable(title: "Caractéristiques des gaz de référence NF EN 437 et débit pour \(Fmt.n(P, 2)) kW",
                                headers: ["Gaz", "PCS vol.", "PCI vol.", "PCS mass.", "d", "ρ", "Wobbe sup.", "Débit"], rows: rows, highlightRow: hl)]
        r.notes = ["Conditions de référence : \(i.str("ref") == "t0" ? "0 °C" : "15 °C"), 1013,25 mbar — le passage de 15 °C à 0 °C majore les valeurs volumiques de 5,5 %.",
                   "Pressions de raccordement usuelles : 20 à 25 mbar en gaz naturel, 37 mbar en propane, 28 à 30 mbar en butane (NF EN 437).",
                   "1 kg de propane ≈ \(Fmt.n(1 / gaz("g31").rho, 3)) m³ de gaz à 15 °C ; 1 kg de butane ≈ \(Fmt.n(1 / gaz("g30").rho, 3)) m³."]
        return r
    }
}

// MARK: - Convertisseur de débits de gaz

struct GazConvertisseurDebit: Calculator {
    let id = "gaz.convertisseur-debit"
    let title = "Convertisseur de débits de gaz"
    let category = Cat.gaz
    let summary = "Passage entre puissance (kW), débit volumique (m³/h) et débit massique (kg/h) pour G20, G25, propane et butane, sur PCI ou PCS."
    let references = ["NF EN 437:2021 (gaz d'essai — pouvoirs calorifiques et densités de référence)",
                      "NF EN 12405-1 (conversion de volume de gaz)",
                      "Arrêté du 23 février 2018 (installations de gaz combustible)"]
    let limits = ["Valeurs de référence des gaz d'essai NF EN 437 à 15 °C, 1013,25 mbar, gaz sec",
                  "Conversion de volume limitée au passage 15 °C ↔ 0 °C (facteur 273,15/288,15) : pas de correction de pression ni de compressibilité",
                  "Puissance = puissance thermique du gaz consommé (avant rendement de l'appareil)"]

    var fields: [Field] {[
        .choice("gaz", "Gaz", choixGaz, "g20", group: "Gaz"),
        .choice("base", "Base", [Choice("pci", "PCI"), Choice("pcs", "PCS")], "pci", group: "Gaz"),
        .choice("ref", "Conditions de référence du volume", [Choice("t15", "15 °C, 1013,25 mbar"), Choice("t0", "0 °C, 1013,25 mbar (normal)")], "t0", group: "Gaz"),
        .choice("mode", "Donnée connue", [Choice("kw", "Puissance (kW)"), Choice("m3h", "Débit volumique (m³/h)"), Choice("kgh", "Débit massique (kg/h)")], "kw", group: "Quantité"),
        .number("val", "Valeur", unit: "", 24, min: 0.0001, group: "Quantité"),
        .number("rend", "Rendement de l'appareil", unit: "%", 100, min: 10, max: 110, group: "Quantité",
                help: "100 % : on raisonne sur la puissance du gaz ; sinon la puissance utile en sortie est indiquée en complément"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let g = gaz(i.str("gaz"))
        let pcs = i.str("base") == "pcs"
        let fRef = i.str("ref") == "t0" ? f15vers0 : 1.0
        let hv = (pcs ? g.pcs : g.pci) / fRef          // MJ/m³ dans les conditions choisies
        let hm = pcs ? g.pcsMasse : g.pciMasse         // MJ/kg (indépendant des conditions)
        let rho = g.rho / fRef                         // kg/m³ dans les conditions choisies
        let val = i.num("val")
        guard val > 0 else { return .failure("La valeur doit être strictement positive.") }
        guard hv > 0, hm > 0, rho > 0 else { return .failure("Caractéristiques de gaz invalides.") }
        var P = 0.0, qv = 0.0, qm = 0.0
        switch i.str("mode") {
        case "m3h": qv = val; P = qv * hv / 3.6; qm = qv * rho
        case "kgh": qm = val; P = qm * hm / 3.6; qv = qm / rho
        default:    P = val; qv = P * 3.6 / hv; qm = P * 3.6 / hm
        }
        let eta = min(1.1, max(0.1, i.num("rend") / 100))

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Puissance du gaz (\(pcs ? "PCS" : "PCI"))", value: Fmt.n(P, 2), unit: "kW", highlight: i.str("mode") != "kw"),
            KeyResult(label: "Débit volumique", value: Fmt.n(qv, 3), unit: i.str("ref") == "t0" ? "m³(n)/h" : "m³/h (15 °C)", highlight: i.str("mode") == "kw"),
            KeyResult(label: "Débit massique", value: Fmt.n(qm, 3), unit: "kg/h"),
            KeyResult(label: "Consommation énergétique", value: Fmt.n(P, 2), unit: "kWh/h"),
            KeyResult(label: "Puissance utile (η = \(Fmt.pct(eta * 100, 0)))", value: Fmt.n(P * eta, 2), unit: "kW"),
            KeyResult(label: "Pouvoir calorifique retenu", value: "\(Fmt.n(hv / 3.6, 3)) kWh/m³ — \(Fmt.n(hm / 3.6, 3))", unit: "kWh/kg"),
        ]
        r.steps = [
            Step(label: "Pouvoir calorifique du gaz", formula: pcs ? "PCS volumique et massique" : "PCI volumique et massique",
                 substituted: "\(g.nom) — \(Fmt.n(pcs ? g.pcs : g.pci, 2)) MJ/m³ à 15 °C" + (i.str("ref") == "t0" ? ", ramené à 0 °C : × 288,15/273,15" : ""),
                 result: "H = \(Fmt.n(hv, 2)) MJ/m³ = \(Fmt.n(hv / 3.6, 3)) kWh/m³ ; \(Fmt.n(hm, 2)) MJ/kg = \(Fmt.n(hm / 3.6, 3)) kWh/kg"),
            Step(label: "Masse volumique", formula: "ρ = d × ρ_air",
                 substituted: "ρ = \(Fmt.n(g.d, 3)) × 1,2255" + (i.str("ref") == "t0" ? " × 288,15/273,15" : ""), result: "ρ = \(Fmt.n(rho, 4)) kg/m³"),
            Step(label: "Puissance et débits", formula: "P = Q_v × H_v / 3,6 = Q_m × H_m / 3,6 ;  Q_m = Q_v × ρ",
                 substituted: "P = \(Fmt.n(qv, 3)) × \(Fmt.n(hv, 2)) / 3,6",
                 result: "P = \(Fmt.n(P, 2)) kW ; Qv = \(Fmt.n(qv, 3)) m³/h ; Qm = \(Fmt.n(qm, 3)) kg/h"),
        ]
        var rows: [[String]] = []
        var hl: Int?
        for (k, x) in gazTypes.enumerated() {
            let h = (pcs ? x.pcs : x.pci) / fRef, hmx = pcs ? x.pcsMasse : x.pciMasse
            if x.id == g.id { hl = k }
            rows.append([x.nom, Fmt.u(h / 3.6, "kWh/m³", 3), Fmt.u(hmx / 3.6, "kWh/kg", 3), Fmt.u(x.rho / fRef, "kg/m³", 3),
                         Fmt.u(P * 3.6 / h, "m³/h", 3), Fmt.u(P * 3.6 / hmx, "kg/h", 3)])
        }
        r.tables = [ResultTable(title: "Équivalences pour \(Fmt.n(P, 2)) kW (base \(pcs ? "PCS" : "PCI"))",
                                headers: ["Gaz", "Pouvoir cal. vol.", "Pouvoir cal. mass.", "ρ", "Débit vol.", "Débit mass."], rows: rows, highlightRow: hl)]
        r.notes = ["Les compteurs de gaz naturel comptent un volume brut ; la facturation applique un coefficient de conversion (PCS du gaz distribué et correction altitude/température).",
                   "Ordres de grandeur : 1 m³ de gaz naturel ≈ 10,5 kWh PCS ; 1 kg de propane ≈ 14,0 kWh PCS ; 1 kg de butane ≈ 13,7 kWh PCS."]
        return r
    }
}
