import Foundation

enum RenovationModules {
    static let all: [any Calculator] = [RenoBeton(), RenoRagreage(), RenoOpusRomain(), RenoFauxPlafondDalles(),
                                        RenoPlafondPlaco(), RenoPlafondAutoportant(), RenoPeinture()]
}

private func renoCeil(_ v: Double) -> Double { ceil(v - 1e-9) }

// MARK: - Dosage du béton

struct RenoBeton: Calculator {
    let id = "reno.beton-dosage"
    let title = "Dosage et quantité de béton"
    let category = Cat.renovation
    let summary = "Volume de béton d'un ouvrage et quantités de ciment, sable, gravier et eau selon le dosage, avec le nombre de sacs."
    let references = ["NF EN 206/CN (béton : spécification, performances), dosage minimal en liant selon la classe d'exposition (tableau NA.F.1)",
                      "NF DTU 21 (exécution des ouvrages en béton)",
                      "Dosages de chantier usuels (méthode « 1 sac / 2 seaux de sable / 3 seaux de gravier » pour 350 kg/m³)"]
    let limits = ["Dosages volumiques de chantier, à titre indicatif : un béton de structure doit être un BPE ou faire l'objet d'une étude de formulation",
                  "Granulats secs ; l'eau d'apport doit être diminuée si le sable est humide",
                  "Masses volumiques apparentes : sable 1 600 kg/m³, gravier 1 500 kg/m³"]

    // Formules de chantier pour 1 m³ de béton en place (ciment kg ; sable L ; gravier L ; eau L).
    // Source : tables usuelles de dosage (Ciments Calcia, Vicat – « dosages courants »).
    private static let dosages: [String: (ciment: Double, sable: Double, gravier: Double, eau: Double, usage: String)] = [
        "250": (250, 450, 850, 150, "béton de propreté, calage, fondation non armée"),
        "300": (300, 420, 830, 160, "dallage léger, fondation faiblement armée"),
        "350": (350, 400, 800, 175, "béton armé courant (poteaux, poutres, dalles)"),
    ]

    var fields: [Field] {[
        .choice("forme", "Forme de l'ouvrage", [
            Choice("dalle", "Dalle / radier (L × l × e)"),
            Choice("semelle", "Semelle filante (L × b × h)"),
            Choice("poteau", "Poteau rectangulaire (a × b × h × n)"),
            Choice("volume", "Volume saisi")], "dalle", group: "Ouvrage"),
        .number("a", "Longueur", unit: "m", 4, min: 0, step: 0.1, group: "Ouvrage"),
        .number("b", "Largeur", unit: "m", 3, min: 0, step: 0.05, group: "Ouvrage"),
        .number("c", "Épaisseur / hauteur", unit: "m", 0.12, min: 0, step: 0.01, group: "Ouvrage"),
        .number("n", "Nombre d'éléments identiques", unit: "", 1, min: 1, step: 1, group: "Ouvrage"),
        .number("v", "Volume saisi", unit: "m³", 1, min: 0, step: 0.1, group: "Ouvrage"),
        .choice("dosage", "Dosage en ciment", [
            Choice("250", "250 kg/m³"), Choice("300", "300 kg/m³"), Choice("350", "350 kg/m³")], "350", group: "Béton"),
        .number("pertes", "Majoration pour pertes", unit: "%", 5, min: 0, max: 30, step: 1, group: "Béton"),
        .number("sac", "Poids d'un sac de ciment", unit: "kg", 35, min: 1, step: 1, group: "Béton"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let a = i.num("a"), b = i.num("b"), c = i.num("c"), n = max(1, i.num("n").rounded())
        let V0: Double
        let form: String
        switch i.str("forme") {
        case "volume": V0 = i.num("v"); form = "V saisi"
        case "poteau": V0 = a * b * c * n; form = "V = a × b × h × n = \(Fmt.n(a)) × \(Fmt.n(b)) × \(Fmt.n(c)) × \(Fmt.n(n, 0))"
        default: V0 = a * b * c * n; form = "V = L × l × e × n = \(Fmt.n(a)) × \(Fmt.n(b)) × \(Fmt.n(c)) × \(Fmt.n(n, 0))"
        }
        guard V0 > 0 else { return .failure("Le volume doit être positif : vérifier les dimensions.") }
        let sac = i.num("sac")
        guard sac > 0 else { return .failure("Le poids du sac doit être positif.") }
        let pertes = max(0, i.num("pertes")) / 100
        let V = V0 * (1 + pertes)
        guard let d = Self.dosages[i.str("dosage")] else { return .failure("Dosage inconnu.") }
        let ciment = d.ciment * V
        let sacs = renoCeil(ciment / sac)
        let sableL = d.sable * V, gravierL = d.gravier * V, eauL = d.eau * V
        let sableKg = sableL * 1.6, gravierKg = gravierL * 1.5
        let ec = d.eau / d.ciment
        let seau = 10.0 // seau de maçon de 10 L
        let parSac = (sable: d.sable * sac / d.ciment / seau, gravier: d.gravier * sac / d.ciment / seau, eau: d.eau * sac / d.ciment)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Volume de béton à commander (pertes incluses)", value: Fmt.n(V, 3), unit: "m³", highlight: true),
            KeyResult(label: "Ciment", value: Fmt.n(ciment, 0), unit: "kg"),
            KeyResult(label: "Sacs de ciment de \(Fmt.n(sac, 0)) kg", value: Fmt.n(sacs, 0), unit: "sacs"),
            KeyResult(label: "Sable 0/4", value: "\(Fmt.n(sableL, 0)) L (\(Fmt.n(sableKg / 1000, 2)) t)", unit: ""),
            KeyResult(label: "Gravier 4/20", value: "\(Fmt.n(gravierL, 0)) L (\(Fmt.n(gravierKg / 1000, 2)) t)", unit: ""),
            KeyResult(label: "Eau", value: Fmt.n(eauL, 0), unit: "L"),
            KeyResult(label: "Rapport E/C", value: Fmt.n(ec, 2), unit: ""),
        ]
        r.checks = [checkLE("Rapport eau/ciment (béton armé courant, XC1 à XC4 : E/C ≤ 0,60 à 0,65)", ec, 0.60, decimals: 2)]
        if i.str("dosage") == "250" {
            r.checks.append(Check(label: "Dosage 250 kg/m³ : insuffisant pour du béton armé (NF EN 206/CN, ciment ≥ 260 kg/m³ en XC1)",
                                  computed: "250 kg/m³", limit: "≥ 260 kg/m³ si armé", status: .warning))
        }
        r.steps = [
            Step(label: "Volume géométrique", formula: form, substituted: "", result: "V0 = \(Fmt.n(V0, 3)) m³"),
            Step(label: "Volume avec pertes", formula: "V = V0 × (1 + pertes)",
                 substituted: "V = \(Fmt.n(V0, 3)) × \(Fmt.n(1 + pertes, 2))", result: "V = \(Fmt.n(V, 3)) m³"),
            Step(label: "Ciment", formula: "C = dosage × V ; sacs = ⌈C / poids sac⌉",
                 substituted: "C = \(Fmt.n(d.ciment, 0)) × \(Fmt.n(V, 3)) ; ⌈\(Fmt.n(ciment, 1)) / \(Fmt.n(sac, 0))⌉",
                 result: "C = \(Fmt.n(ciment, 0)) kg → \(Fmt.n(sacs, 0)) sacs"),
            Step(label: "Granulats et eau (formule pour 1 m³)", formula: "sable \(Fmt.n(d.sable, 0)) L ; gravier \(Fmt.n(d.gravier, 0)) L ; eau \(Fmt.n(d.eau, 0)) L par m³",
                 substituted: "× \(Fmt.n(V, 3)) m³",
                 result: "sable \(Fmt.n(sableL, 0)) L ; gravier \(Fmt.n(gravierL, 0)) L ; eau \(Fmt.n(eauL, 0)) L"),
        ]
        r.notes = ["Usage du dosage choisi : \(d.usage).",
                   "Gâchée pour un sac de \(Fmt.n(sac, 0)) kg : \(Fmt.n(parSac.sable, 1)) seaux de sable, \(Fmt.n(parSac.gravier, 1)) seaux de gravier (seaux de 10 L), \(Fmt.n(parSac.eau, 0)) L d'eau.",
                   "Au-delà de 1 m³ environ, le béton prêt à l'emploi (BPE) est généralement plus économique et de qualité garantie."]
        r.tables = [ResultTable(title: "Formules de chantier pour 1 m³", headers: ["Dosage", "Ciment (kg)", "Sable (L)", "Gravier (L)", "Eau (L)"],
                                rows: ["250", "300", "350"].compactMap { k in
                                    Self.dosages[k].map { [k + " kg/m³", Fmt.n($0.ciment, 0), Fmt.n($0.sable, 0), Fmt.n($0.gravier, 0), Fmt.n($0.eau, 0)] }
                                }, highlightRow: ["250", "300", "350"].firstIndex(of: i.str("dosage")))]
        return r
    }
}

// MARK: - Ragréage

struct RenoRagreage: Calculator {
    let id = "reno.ragreage"
    let title = "Quantité de ragréage"
    let category = Cat.renovation
    let summary = "Masse d'enduit de lissage ou de ragréage autolissant et nombre de sacs pour une surface et une épaisseur données."
    let references = ["NF DTU 26.2 (chapes et dalles à base de liants hydrauliques) et NF DTU 52.10 (sous-couches)",
                      "Cahier du CSTB 3634 (enduits de sol : classement P2/P3/P4S, épaisseurs d'emploi)",
                      "Fiches techniques fabricants : consommation 1,5 à 1,8 kg/m²/mm"]
    let limits = ["Consommation théorique sur support plan ; ajouter une marge pour les défauts de planéité",
                  "Épaisseur limitée par le produit (souvent 1 à 10 mm en une passe, jusqu'à 30 mm pour les ragréages fibrés)"]

    var fields: [Field] {[
        .number("s", "Surface", unit: "m²", 20, min: 0, step: 0.5, group: "Support"),
        .number("e", "Épaisseur moyenne", unit: "mm", 5, min: 0.5, step: 0.5, group: "Support"),
        .number("dens", "Consommation du produit", unit: "kg/m²/mm", 1.7, min: 1, max: 2.2, step: 0.05, group: "Produit",
                help: "1,5 à 1,8 kg/m²/mm selon fiche technique"),
        .number("sac", "Poids d'un sac", unit: "kg", 25, min: 1, step: 1, group: "Produit"),
        .number("epmax", "Épaisseur maximale du produit en une passe", unit: "mm", 10, min: 1, step: 1, group: "Produit"),
        .number("marge", "Marge", unit: "%", 10, min: 0, max: 50, step: 1, group: "Produit"),
        .number("eau", "Eau de gâchage par sac", unit: "L", 5.5, min: 0, step: 0.25, group: "Produit"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let S = i.num("s"), e = i.num("e"), k = i.num("dens"), sac = i.num("sac")
        guard S > 0, e > 0, k > 0, sac > 0 else { return .failure("Surface, épaisseur, consommation et poids du sac doivent être positifs.") }
        let marge = max(0, i.num("marge")) / 100
        let M0 = S * e * k
        let M = M0 * (1 + marge)
        let sacs = renoCeil(M / sac)
        let passes = renoCeil(e / max(0.1, i.num("epmax")))
        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Nombre de sacs de \(Fmt.n(sac, 0)) kg", value: Fmt.n(sacs, 0), unit: "sacs", highlight: true),
            KeyResult(label: "Masse de produit (marge incluse)", value: Fmt.n(M, 1), unit: "kg"),
            KeyResult(label: "Masse théorique", value: Fmt.n(M0, 1), unit: "kg"),
            KeyResult(label: "Eau de gâchage", value: Fmt.n(sacs * i.num("eau"), 1), unit: "L"),
            KeyResult(label: "Nombre de passes", value: Fmt.n(passes, 0), unit: ""),
        ]
        r.checks = [checkLE("Épaisseur par rapport au maximum du produit en une passe", e, i.num("epmax"), unit: "mm", decimals: 1)]
        r.steps = [
            Step(label: "Masse théorique", formula: "M0 = S × e × k", substituted: "M0 = \(Fmt.n(S)) × \(Fmt.n(e)) × \(Fmt.n(k))", result: "M0 = \(Fmt.n(M0, 1)) kg"),
            Step(label: "Avec marge et conditionnement", formula: "N = ⌈M0 × (1 + marge) / sac⌉",
                 substituted: "N = ⌈\(Fmt.n(M0, 1)) × \(Fmt.n(1 + marge, 2)) / \(Fmt.n(sac, 0))⌉", result: "N = \(Fmt.n(sacs, 0)) sacs"),
        ]
        r.notes = ["Primaire d'accrochage obligatoire avant ragréage (consommation 0,1 à 0,2 L/m² selon support).",
                   "Délai de recouvrement usuel : 24 h par tranche de 3 mm (voir fiche produit)."]
        return r
    }
}

// MARK: - Opus romain

struct RenoOpusRomain: Calculator {
    let id = "reno.opus-romain"
    let title = "Calepinage opus romain (4 formats)"
    let category = Cat.renovation
    let summary = "Nombre de dalles de chaque format pour un dallage en opus romain à 4 formats, selon les proportions en surface et les chutes."
    let references = ["NF DTU 52.1 (revêtements de sol scellés) et NF DTU 52.2 (pose collée)",
                      "Calepinage opus romain usuel (module 4 formats : 1 grand, 2 moyens, 1 petit carré)"]
    let limits = ["Répartition par proportion de surface ; le calepinage réel dépend de la trame (module) choisie par le fabricant",
                  "Joints négligés dans le calcul de surface (influence < 2 % pour des joints de 3 à 5 mm sur grands formats)"]

    var fields: [Field] {[
        .number("s", "Surface à daller", unit: "m²", 25, min: 0, step: 0.5, group: "Surface"),
        .number("chutes", "Chutes et casse", unit: "%", 10, min: 0, max: 40, step: 1, group: "Surface"),
        .number("l1", "Format 1 : longueur", unit: "cm", 60, min: 1, group: "Format 1"),
        .number("w1", "Format 1 : largeur", unit: "cm", 60, min: 1, group: "Format 1"),
        .number("p1", "Format 1 : part de surface", unit: "%", 44.4, min: 0, max: 100, step: 0.1, group: "Format 1"),
        .number("l2", "Format 2 : longueur", unit: "cm", 60, min: 1, group: "Format 2"),
        .number("w2", "Format 2 : largeur", unit: "cm", 40, min: 1, group: "Format 2"),
        .number("p2", "Format 2 : part de surface", unit: "%", 29.6, min: 0, max: 100, step: 0.1, group: "Format 2"),
        .number("l3", "Format 3 : longueur", unit: "cm", 40, min: 1, group: "Format 3"),
        .number("w3", "Format 3 : largeur", unit: "cm", 40, min: 1, group: "Format 3"),
        .number("p3", "Format 3 : part de surface", unit: "%", 19.8, min: 0, max: 100, step: 0.1, group: "Format 3"),
        .number("l4", "Format 4 : longueur", unit: "cm", 40, min: 1, group: "Format 4"),
        .number("w4", "Format 4 : largeur", unit: "cm", 20, min: 1, group: "Format 4"),
        .number("p4", "Format 4 : part de surface", unit: "%", 6.2, min: 0, max: 100, step: 0.1, group: "Format 4"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let S = i.num("s")
        guard S > 0 else { return .failure("La surface doit être positive.") }
        let ch = max(0, i.num("chutes")) / 100
        var fmts: [(l: Double, w: Double, p: Double)] = []
        for k in 1...4 {
            let l = i.num("l\(k)"), w = i.num("w\(k)"), p = i.num("p\(k)")
            guard l > 0, w > 0 else { return .failure("Format \(k) : dimensions positives requises.") }
            guard p >= 0 else { return .failure("Format \(k) : la part de surface ne peut pas être négative.") }
            fmts.append((l, w, p))
        }
        let somme = fmts.reduce(0) { $0 + $1.p }
        guard somme > 0 else { return .failure("La somme des parts de surface doit être positive.") }
        let Sc = S * (1 + ch)
        var rows: [[String]] = []
        var total = 0.0, sTot = 0.0
        for (k, f) in fmts.enumerated() {
            let a = f.l * f.w / 10000
            let part = f.p / somme
            let n = renoCeil(Sc * part / a)
            total += n
            sTot += n * a
            rows.append(["Format \(k + 1) — \(Fmt.n(f.l, 0)) × \(Fmt.n(f.w, 0)) cm", Fmt.pct(part * 100, 1), Fmt.n(a, 3), Fmt.n(Sc * part, 2), Fmt.n(n, 0)])
        }
        rows.append(["Total", "100 %", "—", Fmt.n(Sc, 2), Fmt.n(total, 0)])

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Nombre total de dalles", value: Fmt.n(total, 0), unit: "u", highlight: true),
            KeyResult(label: "Surface à commander (chutes incluses)", value: Fmt.n(Sc, 2), unit: "m²"),
            KeyResult(label: "Surface réellement livrée", value: Fmt.n(sTot, 2), unit: "m²"),
        ]
        for (k, row) in rows.prefix(4).enumerated() {
            r.keyResults.append(KeyResult(label: "Format \(k + 1) (\(Fmt.n(fmts[k].l, 0)) × \(Fmt.n(fmts[k].w, 0)))", value: row[4], unit: "u"))
        }
        if abs(somme - 100) > 0.5 {
            r.checks.append(Check(label: "Somme des proportions (normalisée à 100 %)", computed: Fmt.pct(somme, 1), limit: "= 100 %", status: .warning))
        }
        r.tables = [ResultTable(title: "Répartition par format", headers: ["Format", "Part", "Aire (m²)", "Surface (m²)", "Nombre"], rows: rows, highlightRow: rows.count - 1)]
        r.steps = [
            Step(label: "Surface avec chutes", formula: "Sc = S × (1 + chutes)", substituted: "Sc = \(Fmt.n(S)) × \(Fmt.n(1 + ch, 2))", result: "Sc = \(Fmt.n(Sc, 2)) m²"),
            Step(label: "Nombre de dalles par format", formula: "nk = ⌈Sc × pk / (lk × wk)⌉",
                 substituted: fmts.map { "⌈\(Fmt.n(Sc, 2))×\(Fmt.n($0.p / somme, 3))/\(Fmt.n($0.l * $0.w / 10000, 3))⌉" }.joined(separator: " ; "),
                 result: "N = \(Fmt.n(total, 0)) dalles"),
        ]
        r.notes = ["Proportions par défaut : module courant 60×60 / 60×40 / 40×40 / 40×20 cm en nombre 1 : 1 : 1 : 1 → parts de surface 44,4 / 29,6 / 19,8 / 6,2 %.",
                   "Mélanger les dalles de plusieurs cartons pour homogénéiser la teinte (pierre naturelle)."]
        return r
    }
}

// MARK: - Faux plafond en dalles 600 × 600

struct RenoFauxPlafondDalles: Calculator {
    let id = "reno.faux-plafond-dalles"
    let title = "Faux plafond démontable en dalles 600 × 600"
    let category = Cat.renovation
    let summary = "Nombre de dalles 600 × 600, porteurs, entretoises, cornières de rive et suspentes d'un faux plafond sur ossature apparente."
    let references = ["NF DTU 58.1 (plafonds suspendus : suspentes, entraxes, cornières de rive)",
                      "NF EN 13964 (plafonds suspendus : exigences et méthodes d'essai)",
                      "Trame 600 × 600 : porteurs de 3,60 m à 1,20 m d'entraxe, entretoises 1,20 m et 0,60 m"]
    let limits = ["Pièce rectangulaire, porteurs parallèles à la longueur",
                  "Suspentes à 1,20 m maxi le long des porteurs (charge ≤ 10 kg/m² ; à réduire pour luminaires lourds)",
                  "Chutes : dalles de rive coupées comptées comme dalles entières"]

    var fields: [Field] {[
        .number("L", "Longueur de la pièce", unit: "m", 6, min: 0.6, step: 0.1, group: "Pièce"),
        .number("l", "Largeur de la pièce", unit: "m", 4.8, min: 0.6, step: 0.1, group: "Pièce"),
        .number("pl", "Plénum (hauteur de suspente)", unit: "m", 0.4, min: 0.05, step: 0.05, group: "Pièce"),
        .number("esp", "Espacement des suspentes", unit: "m", 1.2, min: 0.3, max: 1.5, step: 0.1, group: "Ossature"),
        .number("lp", "Longueur des porteurs", unit: "m", 3.6, min: 1, step: 0.1, group: "Ossature"),
        .number("lc", "Longueur des cornières", unit: "m", 3, min: 1, step: 0.1, group: "Ossature"),
        .number("chutes", "Majoration dalles (casse)", unit: "%", 5, min: 0, max: 30, step: 1, group: "Ossature"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let L = i.num("L"), l = i.num("l"), esp = i.num("esp"), lp = i.num("lp"), lc = i.num("lc")
        guard L > 0, l > 0, esp > 0, lp > 0, lc > 0 else { return .failure("Dimensions et longueurs de profilés positives requises.") }
        let ch = max(0, i.num("chutes")) / 100
        let S = L * l
        let nx = renoCeil(L / 0.6), ny = renoCeil(l / 0.6)
        let dalles = renoCeil(nx * ny * (1 + ch))
        // Porteurs : lignes à 1,20 m d'entraxe parallèles à L
        let lignesP = max(1, renoCeil(l / 1.2 - 1))
        let mlPorteurs = lignesP * L
        let nPorteurs = renoCeil(mlPorteurs / lp * 1.05)
        // Entretoises 1,20 m entre porteurs tous les 0,60 m ; entretoises 0,60 m au milieu des carreaux 1,20 × 1,20
        let nEnt120 = renoCeil((lignesP + 1) * (L / 0.6 + 1))
        let nEnt60 = renoCeil((lignesP + 1) * (L / 1.2 + 1))
        let perimetre = 2 * (L + l)
        let nCorn = renoCeil(perimetre / lc * 1.05)
        let suspParLigne = renoCeil(L / esp) + 1
        let nSusp = lignesP * suspParLigne
        let poidsMax = 10.0

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Dalles 600 × 600", value: Fmt.n(dalles, 0), unit: "u", highlight: true),
            KeyResult(label: "Porteurs de \(Fmt.n(lp, 2)) m", value: Fmt.n(nPorteurs, 0), unit: "u"),
            KeyResult(label: "Entretoises 1,20 m", value: Fmt.n(nEnt120, 0), unit: "u"),
            KeyResult(label: "Entretoises 0,60 m", value: Fmt.n(nEnt60, 0), unit: "u"),
            KeyResult(label: "Cornières de rive de \(Fmt.n(lc, 2)) m", value: Fmt.n(nCorn, 0), unit: "u"),
            KeyResult(label: "Suspentes (h = \(Fmt.n(i.num("pl"), 2)) m)", value: Fmt.n(nSusp, 0), unit: "u"),
            KeyResult(label: "Surface", value: Fmt.n(S, 2), unit: "m²"),
        ]
        r.checks = [checkLE("Espacement des suspentes le long des porteurs (NF DTU 58.1)", esp, 1.2, unit: "m", decimals: 2)]
        r.steps = [
            Step(label: "Dalles", formula: "N = ⌈L / 0,6⌉ × ⌈l / 0,6⌉ × (1 + casse)",
                 substituted: "N = \(Fmt.n(nx, 0)) × \(Fmt.n(ny, 0)) × \(Fmt.n(1 + ch, 2))", result: "N = \(Fmt.n(dalles, 0))"),
            Step(label: "Lignes de porteurs (entraxe 1,20 m)", formula: "np = ⌈l / 1,2 − 1⌉ ; ml = np × L",
                 substituted: "np = ⌈\(Fmt.n(l)) / 1,2 − 1⌉ ; ml = \(Fmt.n(lignesP, 0)) × \(Fmt.n(L))",
                 result: "\(Fmt.n(mlPorteurs, 1)) ml → \(Fmt.n(nPorteurs, 0)) porteurs (+5 % de raccords)"),
            Step(label: "Entretoises", formula: "E1,20 = (np + 1)(L/0,6 + 1) ; E0,60 = (np + 1)(L/1,2 + 1)",
                 substituted: "(\(Fmt.n(lignesP, 0)) + 1) × …", result: "\(Fmt.n(nEnt120, 0)) × 1,20 m ; \(Fmt.n(nEnt60, 0)) × 0,60 m"),
            Step(label: "Cornières de rive", formula: "Nc = ⌈2 (L + l) / lc × 1,05⌉",
                 substituted: "Nc = ⌈\(Fmt.n(perimetre, 2)) / \(Fmt.n(lc)) × 1,05⌉", result: "Nc = \(Fmt.n(nCorn, 0))"),
            Step(label: "Suspentes", formula: "Ns = np × (⌈L / e⌉ + 1)",
                 substituted: "Ns = \(Fmt.n(lignesP, 0)) × (⌈\(Fmt.n(L)) / \(Fmt.n(esp))⌉ + 1)", result: "Ns = \(Fmt.n(nSusp, 0))"),
        ]
        r.notes = ["Première suspente à 0,60 m maxi du mur ; suspente supplémentaire au droit de chaque luminaire ou équipement > 3 kg.",
                   "Charge admissible usuelle de l'ossature apparente : ≈ \(Fmt.n(poidsMax, 0)) kg/m² (dalle + isolant éventuel)."]
        return r
    }
}

// MARK: - Plafond en plaques de plâtre sur ossature

struct RenoPlafondPlaco: Calculator {
    let id = "reno.plafond-placo"
    let title = "Plafond en plaques de plâtre sur ossature"
    let category = Cat.renovation
    let summary = "Quantités pour un plafond suspendu en plaques de plâtre : fourrures F530 ou F47, suspentes, cornières, plaques et vis."
    let references = ["NF DTU 25.41 P1-1 § 6.5 (plafonds en plaques de plâtre : entraxe des fourrures 0,50 m ou 0,60 m selon plaque, suspentes)",
                      "NF EN 14195 (profilés métalliques) — fourrures F530 et F47",
                      "Documentations Placo / Knauf (portées entre suspentes, vis tous les 0,30 m)"]
    let limits = ["Pièce rectangulaire, fourrures parallèles à la longueur",
                  "Entraxe des suspentes : 1,20 m (F530) ou 1,20 m réduit à 1,00 m pour charges lourdes / 2 plaques (voir avis technique)",
                  "BA13 standard : entraxe 0,50 m ; 0,60 m admis en pose perpendiculaire (vérifier le DTU / AT selon la plaque)"]

    var fields: [Field] {[
        .number("L", "Longueur de la pièce", unit: "m", 5, min: 0.5, step: 0.1, group: "Pièce"),
        .number("l", "Largeur de la pièce", unit: "m", 4, min: 0.5, step: 0.1, group: "Pièce"),
        .choice("fourrure", "Fourrure", [Choice("f530", "F530 (« Stil F530 »)"), Choice("f47", "F47 (fourrure 47 mm)")], "f530", group: "Ossature"),
        .choice("entraxe", "Entraxe des fourrures", [Choice("0.5", "0,50 m"), Choice("0.6", "0,60 m")], "0.5", group: "Ossature"),
        .number("esp", "Entraxe des suspentes", unit: "m", 1.2, min: 0.3, max: 1.5, step: 0.05, group: "Ossature"),
        .number("lf", "Longueur des fourrures", unit: "m", 4, min: 1, step: 0.5, group: "Ossature"),
        .number("lc", "Longueur des cornières / lisses de rive", unit: "m", 3, min: 1, step: 0.5, group: "Ossature"),
        .choice("plis", "Plaques", [Choice("1", "1 × BA13"), Choice("2", "2 × BA13")], "1", group: "Plaques"),
        .choice("fp", "Format des plaques (1,20 × …)", [Choice("2", "2,00 m"), Choice("2.5", "2,50 m"), Choice("3", "3,00 m")], "2.5", group: "Plaques"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let L = i.num("L"), l = i.num("l"), esp = i.num("esp"), lf = i.num("lf"), lc = i.num("lc")
        let e = i.str("entraxe") == "0.6" ? 0.6 : 0.5
        let plis = i.str("plis") == "2" ? 2.0 : 1.0
        let fp = Double(i.str("fp")) ?? 2.5
        guard L > 0, l > 0, esp > 0, lf > 0, lc > 0 else { return .failure("Dimensions et longueurs positives requises.") }
        let S = L * l
        let nLignes = renoCeil(l / e) + 1
        let ml = nLignes * L
        let nF = renoCeil(ml / lf * 1.05)
        let suspLigne = renoCeil(L / esp) + 1
        let nSusp = nLignes * suspLigne
        let nCorn = renoCeil(2 * (L + l) / lc * 1.05)
        let aP = 1.2 * fp
        let nPlaques = renoCeil(S / aP * 1.10) * plis
        let visM2 = (fp / 0.3 + 1) * (1.2 / e + 1) / aP
        let nVis = renoCeil(visM2 * S * plis * 1.1)
        let nEclisses = max(0, renoCeil(L / lf) - 1) * nLignes
        let charge = plis * 10 + 3 // kg/m² : 10 kg/m² par BA13 + ossature

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Plaques 1,20 × \(Fmt.n(fp, 2)) m", value: Fmt.n(nPlaques, 0), unit: "u", highlight: true),
            KeyResult(label: "Fourrures \(i.str("fourrure") == "f47" ? "F47" : "F530") de \(Fmt.n(lf)) m", value: Fmt.n(nF, 0), unit: "u"),
            KeyResult(label: "Suspentes", value: Fmt.n(nSusp, 0), unit: "u"),
            KeyResult(label: "Cornières / lisses de rive", value: Fmt.n(nCorn, 0), unit: "u"),
            KeyResult(label: "Éclisses de raccord", value: Fmt.n(nEclisses, 0), unit: "u"),
            KeyResult(label: "Vis TTPC", value: Fmt.n(nVis, 0), unit: "u"),
            KeyResult(label: "Bande à joint (≈ 2 m/m² par parement)", value: Fmt.n(renoCeil(2 * S * 1.1), 0), unit: "m"),
            KeyResult(label: "Enduit à joint (≈ 0,35 kg/m²)", value: Fmt.n(0.35 * S * 1.1, 1), unit: "kg"),
        ]
        r.checks = [checkLE("Entraxe des suspentes", esp, plis == 2 ? 1.0 : 1.2, unit: "m", decimals: 2)]
        if e == 0.6 && plis == 1 {
            r.checks.append(Check(label: "Entraxe 0,60 m en 1 × BA13 : pose perpendiculaire obligatoire, vérifier le DTU / l'avis technique",
                                  computed: "0,60 m", limit: "0,50 m conseillé", status: .warning))
        }
        r.steps = [
            Step(label: "Lignes de fourrures", formula: "nf = ⌈l / e⌉ + 1 ; ml = nf × L",
                 substituted: "nf = ⌈\(Fmt.n(l)) / \(Fmt.n(e, 2))⌉ + 1 ; ml = \(Fmt.n(nLignes, 0)) × \(Fmt.n(L))",
                 result: "\(Fmt.n(ml, 1)) ml → \(Fmt.n(nF, 0)) fourrures (+5 %)"),
            Step(label: "Suspentes", formula: "Ns = nf × (⌈L / es⌉ + 1)",
                 substituted: "Ns = \(Fmt.n(nLignes, 0)) × (⌈\(Fmt.n(L)) / \(Fmt.n(esp, 2))⌉ + 1)", result: "Ns = \(Fmt.n(nSusp, 0))"),
            Step(label: "Plaques", formula: "Np = ⌈S / (1,2 × lp) × 1,10⌉ × plis",
                 substituted: "Np = ⌈\(Fmt.n(S, 2)) / \(Fmt.n(aP, 2)) × 1,10⌉ × \(Fmt.n(plis, 0))", result: "Np = \(Fmt.n(nPlaques, 0))"),
            Step(label: "Vis (pas 0,30 m sur chaque fourrure)", formula: "Nv = (lp/0,3 + 1)(1,2/e + 1)/(1,2 lp) × S × plis × 1,1",
                 substituted: "\(Fmt.n(visM2, 1)) vis/m² × \(Fmt.n(S, 2)) × \(Fmt.n(plis, 0)) × 1,1", result: "Nv = \(Fmt.n(nVis, 0))"),
        ]
        r.notes = ["Charge du plafond ≈ \(Fmt.n(charge, 0)) kg/m² (hors isolant) : vérifier la charge admissible des suspentes et de leur fixation au support.",
                   "Plaques posées perpendiculairement aux fourrures, joints d'about décalés d'au moins 0,40 m."]
        return r
    }
}

// MARK: - Plafond autoportant

struct RenoPlafondAutoportant: Calculator {
    let id = "reno.plafond-autoportant"
    let title = "Plafond autoportant en plaques de plâtre"
    let category = Cat.renovation
    let summary = "Vérification de la portée d'un plafond autoportant (sans suspente) selon le type de montant, simple ou double, et l'entraxe."
    let references = ["NF DTU 25.41 (ouvrages en plaques de plâtre) : plafonds autoportants sous avis technique / documentation du fabricant",
                      "Tableaux de portées Placo « Placostil plafonds autoportants » et Knauf « Plafonds autoportants » (1 × BA13, sans isolant lourd)"]
    let limits = ["Portées indicatives (valeurs fabricants usuelles, 1 BA13, charge ≤ 15 kg/m², flèche ≤ 1/500) : se reporter à la documentation du système retenu",
                  "Isolant ≤ 5 kg/m² posé sur les plaques ; aucune charge ponctuelle (luminaire suspendu) sans renfort",
                  "Montants posés dans des rails fixés aux murs porteurs opposés"]

    // Portées maximales (m) — d'après tableaux fabricants usuels pour 1 × BA13.
    // [montant: [entraxe: (simple, double dos à dos)]]
    private static let portees: [String: [String: (Double, Double)]] = [
        "m48": ["0.6": (1.90, 2.40), "0.4": (2.15, 2.70)],
        "m70": ["0.6": (2.50, 3.15), "0.4": (2.80, 3.55)],
        "m90": ["0.6": (3.00, 3.80), "0.4": (3.40, 4.25)],
    ]

    var fields: [Field] {[
        .number("portee", "Portée (largeur libre entre murs)", unit: "m", 2.8, min: 0.5, step: 0.05, group: "Pièce"),
        .number("L", "Longueur de la pièce (perpendiculaire aux montants)", unit: "m", 4, min: 0.5, step: 0.1, group: "Pièce"),
        .choice("montant", "Type de montant", [Choice("m48", "M48"), Choice("m70", "M70"), Choice("m90", "M90")], "m70", group: "Ossature"),
        .choice("config", "Montants", [Choice("simple", "Simples"), Choice("double", "Doublés (dos à dos)")], "double", group: "Ossature"),
        .choice("entraxe", "Entraxe", [Choice("0.6", "0,60 m"), Choice("0.4", "0,40 m")], "0.6", group: "Ossature"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let P = i.num("portee"), L = i.num("L")
        guard P > 0, L > 0 else { return .failure("Portée et longueur doivent être positives.") }
        let ent = i.str("entraxe")
        let e = ent == "0.4" ? 0.4 : 0.6
        guard let t = Self.portees[i.str("montant")]?[ent] else { return .failure("Configuration inconnue.") }
        let dbl = i.str("config") == "double"
        let Pmax = dbl ? t.1 : t.0
        let nM = (renoCeil(L / e) + 1) * (dbl ? 2 : 1)
        let nPlaques = renoCeil(P * L / (1.2 * 2.5) * 1.1)

        // Recherche de la configuration minimale qui passe
        var rows: [[String]] = []
        var hl: Int?
        var mini: String?
        for m in ["m48", "m70", "m90"] {
            for en in ["0.6", "0.4"] {
                guard let v = Self.portees[m]?[en] else { continue }
                for (cfg, pm) in [("Simples", v.0), ("Doublés", v.1)] {
                    if m == i.str("montant") && en == ent && (cfg == "Doublés") == dbl { hl = rows.count }
                    let ok = pm >= P
                    if ok && mini == nil { mini = "\(m.uppercased()) \(cfg.lowercased()) à \(en == "0.4" ? "0,40" : "0,60") m" }
                    rows.append([m.uppercased(), en == "0.4" ? "0,40 m" : "0,60 m", cfg, Fmt.u(pm, "m"), ok ? "OK" : "Insuffisant"])
                }
            }
        }
        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Portée maximale de la configuration", value: Fmt.n(Pmax, 2), unit: "m", highlight: true),
            KeyResult(label: "Taux d'utilisation", value: Fmt.pct(100 * P / Pmax, 0), unit: ""),
            KeyResult(label: "Montants de \(Fmt.n(P + 0.05, 2)) m environ", value: Fmt.n(nM, 0), unit: "u"),
            KeyResult(label: "Rails (2 rives)", value: Fmt.n(renoCeil(2 * L / 3), 0), unit: "× 3 m"),
            KeyResult(label: "Plaques BA13 1,20 × 2,50", value: Fmt.n(nPlaques, 0), unit: "u"),
            KeyResult(label: "Configuration minimale qui convient", value: mini ?? "aucune (portée trop grande)", unit: ""),
        ]
        r.checks = [checkLE("Portée par rapport au maximum du système", P, Pmax, unit: "m", decimals: 2, warnAbove: 0.95)]
        r.tables = [ResultTable(title: "Portées maximales indicatives (1 × BA13)", headers: ["Montant", "Entraxe", "Montants", "Portée max", "Statut"], rows: rows, highlightRow: hl)]
        r.steps = [
            Step(label: "Portée admissible", formula: "Pmax = f(montant, entraxe, simple/double)  (tableau fabricant)",
                 substituted: "\(i.choiceLabel("montant")), \(i.choiceLabel("config")), entraxe \(Fmt.n(e, 2)) m", result: "Pmax = \(Fmt.n(Pmax, 2)) m"),
            Step(label: "Vérification", formula: "P ≤ Pmax", substituted: "\(Fmt.n(P, 2)) ≤ \(Fmt.n(Pmax, 2))",
                 result: P <= Pmax ? "Vérifié" : "Non vérifié"),
            Step(label: "Nombre de montants", formula: "N = (⌈L / e⌉ + 1) × (2 si doublés)",
                 substituted: "N = (⌈\(Fmt.n(L)) / \(Fmt.n(e, 2))⌉ + 1) × \(dbl ? 2 : 1)", result: "N = \(Fmt.n(nM, 0))"),
        ]
        r.notes = ["Ces portées sont des ordres de grandeur : elles varient selon les gammes (épaisseur d'acier 0,6 mm, montants emboîtés ou dos à dos vissés). La documentation du fabricant fait foi.",
                   "Au-delà de la portée maximale : plafond suspendu sur fourrures (calculateur « Plafond en plaques de plâtre sur ossature »)."]
        return r
    }
}

// MARK: - Peinture

struct RenoPeinture: Calculator {
    let id = "reno.peinture"
    let title = "Quantité de peinture"
    let category = Cat.renovation
    let summary = "Surface à peindre d'une pièce (murs et plafond, ouvertures déduites), litres de peinture et nombre de pots."
    let references = ["NF DTU 59.1 (revêtements de peinture en feuil mince) : préparation, impression puis 2 couches de finition",
                      "Rendements de fiches techniques fabricants (8 à 12 m²/L par couche pour une acrylique sur support préparé)"]
    let limits = ["Rendement moyen sur support lisse : réduire de 20 à 30 % sur support poreux, crépi ou brut",
                  "Ouvertures déduites forfaitairement : porte 1,6 m² (0,80 × 2,04), fenêtre saisie en surface"]

    var fields: [Field] {[
        .number("L", "Longueur de la pièce", unit: "m", 4, min: 0, step: 0.1, group: "Pièce"),
        .number("l", "Largeur de la pièce", unit: "m", 3.5, min: 0, step: 0.1, group: "Pièce"),
        .number("h", "Hauteur sous plafond", unit: "m", 2.5, min: 0, step: 0.05, group: "Pièce"),
        .toggle("plafond", "Peindre le plafond", true, group: "Pièce"),
        .number("portes", "Nombre de portes", unit: "", 1, min: 0, step: 1, group: "Ouvertures"),
        .number("sfen", "Surface des fenêtres", unit: "m²", 2.5, min: 0, step: 0.1, group: "Ouvertures"),
        .number("couches", "Nombre de couches", unit: "", 2, min: 1, max: 5, step: 1, group: "Peinture"),
        .number("rend", "Rendement par couche", unit: "m²/L", 10, min: 1, max: 20, step: 0.5, group: "Peinture"),
        .number("pot", "Contenance d'un pot", unit: "L", 2.5, min: 0.25, step: 0.25, group: "Peinture"),
        .toggle("sous", "Sous-couche d'impression (1 couche)", true, group: "Peinture"),
        .number("rendSous", "Rendement de la sous-couche", unit: "m²/L", 10, min: 1, max: 20, step: 0.5, group: "Peinture"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let L = i.num("L"), l = i.num("l"), h = i.num("h")
        let c = max(1, i.num("couches").rounded()), rend = i.num("rend"), pot = i.num("pot")
        guard L > 0, l > 0, h > 0 else { return .failure("Les dimensions de la pièce doivent être positives.") }
        guard rend > 0, pot > 0, i.num("rendSous") > 0 else { return .failure("Rendement et contenance doivent être positifs.") }
        let Smurs = 2 * (L + l) * h
        let Souv = max(0, i.num("portes").rounded()) * 1.6 + max(0, i.num("sfen"))
        let Sm = Smurs - Souv
        guard Sm >= 0 else { return .failure("Les ouvertures dépassent la surface des murs.") }
        let Sp = i.bool("plafond") ? L * l : 0
        let S = Sm + Sp
        guard S > 0 else { return .failure("Aucune surface à peindre.") }
        let V = S * c / rend
        let pots = renoCeil(V / pot)
        let Vs = i.bool("sous") ? S / i.num("rendSous") : 0
        let potsS = renoCeil(Vs / pot)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Pots de finition de \(Fmt.n(pot)) L", value: Fmt.n(pots, 0), unit: "pots", highlight: true),
            KeyResult(label: "Peinture de finition", value: Fmt.n(V, 1), unit: "L"),
            KeyResult(label: "Surface à peindre", value: Fmt.n(S, 2), unit: "m²"),
            KeyResult(label: "dont murs (ouvertures déduites)", value: Fmt.n(Sm, 2), unit: "m²"),
            KeyResult(label: "dont plafond", value: Fmt.n(Sp, 2), unit: "m²"),
        ]
        if i.bool("sous") {
            r.keyResults.append(KeyResult(label: "Sous-couche", value: "\(Fmt.n(Vs, 1)) L (\(Fmt.n(potsS, 0)) pot(s))", unit: ""))
        }
        if c < 2 {
            r.checks.append(Check(label: "Nombre de couches de finition (NF DTU 59.1 : 2 couches en finition courante)",
                                  computed: Fmt.n(c, 0), limit: "≥ 2", status: .warning))
        }
        r.steps = [
            Step(label: "Surface des murs", formula: "Sm = 2 (L + l) h − S ouvertures",
                 substituted: "Sm = 2 × (\(Fmt.n(L)) + \(Fmt.n(l))) × \(Fmt.n(h)) − \(Fmt.n(Souv, 2))", result: "Sm = \(Fmt.n(Sm, 2)) m²"),
            Step(label: "Surface totale", formula: "S = Sm + Splafond", substituted: "S = \(Fmt.n(Sm, 2)) + \(Fmt.n(Sp, 2))", result: "S = \(Fmt.n(S, 2)) m²"),
            Step(label: "Volume de peinture", formula: "V = S × n couches / rendement",
                 substituted: "V = \(Fmt.n(S, 2)) × \(Fmt.n(c, 0)) / \(Fmt.n(rend))", result: "V = \(Fmt.n(V, 2)) L"),
            Step(label: "Conditionnement", formula: "N = ⌈V / contenance⌉", substituted: "N = ⌈\(Fmt.n(V, 2)) / \(Fmt.n(pot))⌉", result: "N = \(Fmt.n(pots, 0)) pots"),
        ]
        r.notes = ["Prévoir un fond de pot pour les retouches ; acheter tous les pots du même lot de teinte."]
        return r
    }
}
