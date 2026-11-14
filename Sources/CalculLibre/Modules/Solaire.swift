import Foundation
import AppKit

enum SolaireModules {
    static let all: [any Calculator] = [SolCESI(), SolCircuitPrimaire(), SolVaseExpansion()]
}

// MARK: - Données climatiques (moyennes mensuelles approchées)

/// Irradiation globale horizontale (kWh/m²/j) et température extérieure moyenne (°C), janvier → décembre.
/// Ordres de grandeur issus des moyennes PVGIS / Météo-France : pour un projet, reprendre les valeurs de la commune.
private struct SiteSol { let id, nom: String; let lat: Double; let h: [Double]; let ta: [Double] }
private let sitesSol: [SiteSol] = [
    SiteSol(id: "lille", nom: "Lille — Nord", lat: 50.6, h: [0.8, 1.5, 2.5, 3.9, 4.8, 5.1, 5.1, 4.4, 3.1, 1.8, 0.9, 0.6], ta: [3.5, 4, 7, 10, 13.5, 16.5, 18.5, 18.5, 15.5, 11.5, 7, 4]),
    SiteSol(id: "paris", nom: "Paris — Île-de-France, Centre", lat: 48.8, h: [0.95, 1.7, 2.8, 4.1, 5.0, 5.5, 5.5, 4.7, 3.4, 2.0, 1.1, 0.75], ta: [4.5, 5.5, 9, 11.5, 15.5, 18.5, 20.5, 20.5, 17, 13, 8, 5]),
    SiteSol(id: "strasbourg", nom: "Strasbourg — Grand Est", lat: 48.6, h: [0.9, 1.7, 2.8, 4.1, 5.1, 5.6, 5.7, 4.9, 3.5, 2.0, 1.0, 0.7], ta: [1.5, 3, 7, 11, 15, 18.5, 20.5, 20, 16, 11, 5.5, 2.5]),
    SiteSol(id: "rennes", nom: "Rennes, Brest — Bretagne", lat: 48.1, h: [1.0, 1.8, 2.9, 4.3, 5.2, 5.6, 5.6, 4.8, 3.6, 2.1, 1.2, 0.8], ta: [6, 6.5, 8.5, 10.5, 13.5, 16.5, 18, 18, 16, 12.5, 9, 6.5]),
    SiteSol(id: "lyon", nom: "Lyon — Rhône-Alpes", lat: 45.7, h: [1.2, 2.1, 3.4, 4.5, 5.4, 6.1, 6.4, 5.5, 4.1, 2.5, 1.4, 1.0], ta: [3.5, 5, 9, 12, 16, 20, 22.5, 22, 18, 13.5, 8, 4.5]),
    SiteSol(id: "bordeaux", nom: "Bordeaux — Nouvelle-Aquitaine", lat: 44.8, h: [1.4, 2.3, 3.5, 4.6, 5.5, 6.1, 6.3, 5.5, 4.3, 2.7, 1.6, 1.2], ta: [6.5, 7.5, 10.5, 13, 16.5, 20, 22, 22, 19, 15, 10, 7]),
    SiteSol(id: "toulouse", nom: "Toulouse — Occitanie ouest", lat: 43.6, h: [1.6, 2.5, 3.8, 4.8, 5.6, 6.3, 6.6, 5.7, 4.5, 2.9, 1.8, 1.4], ta: [6, 7.5, 10.5, 13, 16.5, 20.5, 23, 23, 19.5, 15.5, 10, 7]),
    SiteSol(id: "marseille", nom: "Marseille, Nice — Méditerranée", lat: 43.3, h: [2.0, 2.9, 4.3, 5.6, 6.6, 7.3, 7.4, 6.4, 4.9, 3.3, 2.2, 1.7], ta: [7.5, 8.5, 11.5, 14, 18, 22, 25, 24.5, 21, 16.5, 11.5, 8]),
    SiteSol(id: "montagne", nom: "Altitude (1 000 m, Alpes)", lat: 45.5, h: [1.6, 2.6, 3.9, 4.9, 5.6, 6.2, 6.5, 5.6, 4.4, 2.9, 1.8, 1.3], ta: [-1, 0, 3.5, 7, 11, 14.5, 17, 16.5, 13, 9, 3.5, 0]),
]
private let joursMois: [Double] = [31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31]
private let nomsMois = ["janv.", "févr.", "mars", "avr.", "mai", "juin", "juil.", "août", "sept.", "oct.", "nov.", "déc."]

/// Facteur de passage horizontal → plan incliné, mois moyen (Liu et Jordan, ciel isotrope ; fraction diffuse de Collares-Pereira et Rabl).
private func facteurIncline(mois m: Int, lat: Double, h: Double, pente: Double, azimut: Double, albedo: Double = 0.2) -> Double {
    let rad = Double.pi / 180
    let jour = [17, 47, 75, 105, 135, 162, 198, 228, 258, 288, 318, 344][m]
    let d = 23.45 * sin(rad * 360 * Double(284 + jour) / 365) * rad
    let phi = lat * rad, b = pente * rad
    let ws = acos(max(-1, min(1, -tan(phi) * tan(d))))
    let h0 = 24 / Double.pi * 1.367 * (1 + 0.033 * cos(rad * 360 * Double(jour) / 365)) * (cos(phi) * cos(d) * sin(ws) + ws * sin(phi) * sin(d))
    guard h0 > 0, h > 0 else { return 1 }
    let kt = min(0.8, h / h0)
    let fd = max(0.1, min(1, 1.391 - 3.560 * kt + 4.189 * kt * kt - 2.137 * pow(kt, 3)))
    let wsp = min(ws, acos(max(-1, min(1, -tan(phi - b) * tan(d)))))
    let rb = (cos(phi - b) * cos(d) * sin(wsp) + wsp * sin(phi - b) * sin(d)) / (cos(phi) * cos(d) * sin(ws) + ws * sin(phi) * sin(d))
    let r = (1 - fd) * max(0, rb) + fd * (1 + cos(b)) / 2 + albedo * (1 - cos(b)) / 2
    // Écart à l'orientation sud : correction approchée (perte croissante avec la pente).
    let corrAz = 1 - 0.18 * (1 - cos(azimut * rad)) * min(1, pente / 45)
    return r * corrAz
}

/// Température d'eau froide du réseau (°C) : moyenne 12 °C, amplitude 4 K, maximum fin août.
private func eauFroide(_ m: Int) -> Double { 12 + 4 * cos(2 * Double.pi * (Double(m) - 7.5) / 12) }

// MARK: - Capteurs

private struct Capteur { let id, nom: String; let eta0, a1, a2, surface, contenance: Double; let ancien: Bool }
/// Coefficients de rendement (NF EN ISO 9806, rapportés à la surface d'entrée) : valeurs typiques du marché.
private let capteurs: [Capteur] = [
    Capteur(id: "plan", nom: "Plan vitré sélectif (actuel)", eta0: 0.78, a1: 3.6, a2: 0.014, surface: 2.3, contenance: 1.7, ancien: false),
    Capteur(id: "plan_hp", nom: "Plan vitré haute performance (double vitrage AR)", eta0: 0.80, a1: 2.9, a2: 0.012, surface: 2.5, contenance: 1.9, ancien: false),
    Capteur(id: "tsv_dir", nom: "Tubes sous vide, flux direct", eta0: 0.72, a1: 1.4, a2: 0.006, surface: 2.0, contenance: 1.4, ancien: false),
    Capteur(id: "tsv_calo", nom: "Tubes sous vide à caloduc", eta0: 0.64, a1: 1.2, a2: 0.008, surface: 2.0, contenance: 0.9, ancien: false),
    Capteur(id: "plan_ancien", nom: "Plan vitré non sélectif (ancienne génération)", eta0: 0.75, a1: 6.0, a2: 0.025, surface: 2.0, contenance: 1.6, ancien: true),
    Capteur(id: "moquette", nom: "Non vitré, moquette (piscine d'été)", eta0: 0.85, a1: 15, a2: 0.0, surface: 2.0, contenance: 3.0, ancien: false),
    Capteur(id: "autre", nom: "Autre (coefficients saisis)", eta0: 0.78, a1: 3.6, a2: 0.014, surface: 2.0, contenance: 1.5, ancien: false),
]

// MARK: - Chauffe-eau solaire (méthode f-chart)

struct SolCESI: Calculator {
    let id = "sol.cesi"
    let title = "Chauffe-eau solaire — production et couverture"
    let category = Cat.solaire
    let summary = "Production solaire mois par mois d'un chauffe-eau solaire individuel ou collectif, taux de couverture des besoins, surface de capteurs et volume de ballon."
    let references = ["Méthode f-chart (Klein, Beckman, Duffie) : dimensionnement mensuel des installations solaires à eau",
                      "NF EN ISO 9806 (caractérisation des capteurs : η0, a1, a2) ; NF EN 12976 et 12977 (systèmes solaires)",
                      "NF DTU 65.12 (installations solaires thermiques avec capteurs vitrés)",
                      "Guide SOCOL et Solar Keymark (pratiques actuelles : ratios de stockage, débits)"]
    let limits = ["Climat : moyennes mensuelles approchées par grande zone ; pour un projet, reprendre PVGIS ou les données Météo-France de la commune",
                  "Méthode f-chart mensuelle (le logiciel d'origine utilisait une simulation horaire) : écart usuel ±5 points sur la couverture annuelle",
                  "Masques et ombrages non pris en compte ; orientation hors sud corrigée de façon approchée",
                  "Pertes de stockage et de distribution forfaitaires (saisies en %)"]

    var fields: [Field] {[
        .choice("type", "Installation", [Choice("cesi", "Individuelle (CESI)"), Choice("cesc", "Collective (CESC)")], "cesi", group: "Besoins d'eau chaude"),
        .number("npers", "Nombre de personnes (ou de logements × occupants)", unit: "pers.", 4, min: 1, step: 1, group: "Besoins d'eau chaude"),
        .number("lpers", "Consommation par personne", unit: "L/j", 50, min: 5, max: 200, step: 5, group: "Besoins d'eau chaude",
                help: "Usuel : 40 à 60 L/j à 55–60 °C par personne"),
        .number("tecs", "Température de l'eau chaude", unit: "°C", 55, min: 40, max: 70, step: 5, group: "Besoins d'eau chaude"),
        .number("pertes", "Pertes de stockage et de distribution", unit: "%", 10, min: 0, max: 60, step: 5, group: "Besoins d'eau chaude",
                help: "CESI : 5 à 15 % ; collectif avec bouclage : 20 à 40 %"),
        .choice("site", "Site", sitesSol.map { Choice($0.id, $0.nom) }, "lyon", group: "Site et orientation"),
        .number("pente", "Inclinaison des capteurs", unit: "°", 45, min: 0, max: 90, step: 5, group: "Site et orientation",
                help: "Optimum ECS annuel ≈ latitude ; 45 à 60° favorise l'hiver"),
        .number("azimut", "Écart d'orientation par rapport au sud", unit: "°", 0, min: 0, max: 90, step: 5, group: "Site et orientation"),
        .choice("capteur", "Type de capteur", capteurs.map { Choice($0.id, $0.nom) }, "plan", group: "Capteurs"),
        .number("eta0", "η0 si « Autre »", unit: "", 0.78, min: 0.3, max: 0.95, step: 0.01, group: "Capteurs"),
        .number("a1", "a1 si « Autre »", unit: "W/(m²·K)", 3.6, min: 0.5, max: 20, step: 0.1, group: "Capteurs"),
        .number("a2", "a2 si « Autre »", unit: "W/(m²·K²)", 0.014, min: 0, max: 0.1, step: 0.001, group: "Capteurs"),
        .number("surface", "Surface de capteurs installée", unit: "m²", 4.6, min: 0.5, step: 0.1, group: "Capteurs"),
        .number("ballon", "Volume du ballon solaire", unit: "L", 300, min: 50, step: 50, group: "Stockage"),
        .choice("pratique", "Pratique de dimensionnement", [Choice("actuelle", "Actuelle : 1,2 à 2 fois la consommation journalière"),
                                                             Choice("ancienne", "Ancienne : 50 à 75 L par m² de capteur")], "actuelle", group: "Stockage"),
    ]}

    func isVisible(_ f: Field, _ i: Inputs) -> Bool {
        if ["eta0", "a1", "a2"].contains(f.id) { return i.str("capteur") == "autre" }
        return true
    }

    func compute(_ i: Inputs) -> CalcResult {
        let n = i.num("npers"), lp = i.num("lpers"), tecs = i.num("tecs"), A = i.num("surface"), V = i.num("ballon")
        let pertes = i.num("pertes") / 100
        guard n > 0, lp > 0, A > 0, V > 0 else { return .failure("Besoins, surface et volume doivent être positifs.") }
        guard let site = sitesSol.first(where: { $0.id == i.str("site") }) ?? sitesSol.first else { return .failure("Site inconnu.") }
        let c = capteurs.first { $0.id == i.str("capteur") } ?? capteurs[0]
        let eta0 = c.id == "autre" ? i.num("eta0") : c.eta0
        let a1 = c.id == "autre" ? i.num("a1") : c.a1, a2 = c.id == "autre" ? i.num("a2") : c.a2
        let vj = n * lp                              // L/j
        // Paramètres f-chart : FR(τα) ≈ η0 × 0,94 (incidence moyenne) × 0,97 (échangeur) ; FR·UL ≈ (a1 + 40 a2) × 0,97.
        let frta = eta0 * 0.94 * 0.97
        let frul = (a1 + 40 * a2) * 0.97
        let M = V / A                                 // L/m²
        let corrStock = pow(max(M, 20) / 75, -0.25)

        var rows: [[String]] = []
        var besoinAn = 0.0, solaireAn = 0.0, irrAn = 0.0
        var mois: [(String, Double, Double)] = []
        for m in 0..<12 {
            let N = joursMois[m]
            let tef = eauFroide(m), ta = site.ta[m]
            let besoin = vj * N * 4.186 * (tecs - tef) / 3600 * (1 + pertes)        // kWh/mois
            let ht = site.h[m] * facteurIncline(mois: m, lat: site.lat, h: site.h[m], pente: i.num("pente"), azimut: i.num("azimut"))
            let L = besoin * 3.6e6                                                     // J
            var X = A * frul * (100 - ta) * N * 86400 / L
            X *= corrStock * (11.6 + 1.18 * tecs + 3.86 * tef - 2.32 * ta) / (100 - ta)
            let Y = A * frta * ht * 3.6e6 * N / L
            var f = 1.029 * Y - 0.065 * X - 0.245 * Y * Y + 0.0018 * X * X + 0.0215 * pow(Y, 3)
            f = min(1, max(0, f))
            let sol = f * besoin
            besoinAn += besoin; solaireAn += sol; irrAn += ht * N
            mois.append((nomsMois[m], besoin, sol))
            rows.append([nomsMois[m], Fmt.n(ht, 2), Fmt.n(tef, 1), Fmt.n(besoin, 0), Fmt.n(sol, 0), Fmt.pct(f * 100, 0)])
        }
        let fAn = besoinAn > 0 ? solaireAn / besoinAn : 0
        let productivite = solaireAn / A
        let vReco = i.str("pratique") == "ancienne" ? (50 * A...75 * A) : (1.2 * vj...2.0 * vj)
        let aReco = vj / (i.str("type") == "cesc" ? 60 : 50)     // ordre de grandeur m² pour f ≈ 50–60 %
        let nbCapteurs = (A / c.surface).rounded(.up)
        let cible: ClosedRange<Double> = i.str("type") == "cesc" ? 0.40...0.60 : 0.50...0.70

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Taux de couverture solaire annuel", value: Fmt.n(fAn * 100, 0), unit: "%", highlight: true),
            KeyResult(label: "Énergie solaire utile", value: Fmt.n(solaireAn, 0), unit: "kWh/an"),
            KeyResult(label: "Besoins annuels (pertes incluses)", value: Fmt.n(besoinAn, 0), unit: "kWh/an"),
            KeyResult(label: "Productivité des capteurs", value: Fmt.n(productivite, 0), unit: "kWh/m²/an"),
            KeyResult(label: "Appoint annuel", value: Fmt.n(besoinAn - solaireAn, 0), unit: "kWh/an"),
            KeyResult(label: "Capteurs", value: "\(Fmt.n(nbCapteurs, 0)) × \(Fmt.n(c.surface, 1)) m²", unit: c.nom),
        ]
        r.checks = [
            Check(label: "Taux de couverture (\(i.str("type") == "cesc" ? "collectif : 40 à 60 %" : "individuel : 50 à 70 %"))",
                  computed: Fmt.pct(fAn * 100, 0), limit: "\(Fmt.n(cible.lowerBound * 100, 0)) à \(Fmt.n(cible.upperBound * 100, 0)) %",
                  status: cible.contains(fAn) ? .ok : .warning),
            Check(label: "Volume du ballon (pratique \(i.str("pratique")))", computed: Fmt.u(V, "L", 0),
                  limit: "\(Fmt.n(vReco.lowerBound, 0)) à \(Fmt.n(vReco.upperBound, 0)) L", status: vReco.contains(V) ? .ok : .warning),
            Check(label: "Surchauffe estivale : couverture en juillet", computed: Fmt.pct((mois[6].2 / max(mois[6].1, 1)) * 100, 0),
                  limit: "< 100 %", status: mois[6].2 < mois[6].1 * 0.999 ? .ok : .warning),
        ]
        if c.ancien {
            r.notes.append("Capteur d'ancienne génération : encore conforme, mais un capteur sélectif actuel produit environ 20 à 30 % de plus à surface égale.")
        }
        r.steps = [
            Step(label: "Besoin journalier", formula: "V = personnes × litres par personne", substituted: "V = \(Fmt.n(n, 0)) × \(Fmt.n(lp, 0))", result: "V = \(Fmt.n(vj, 0)) L/j"),
            Step(label: "Besoin mensuel", formula: "B = V × N × 4,186 × (T ecs − T ef) / 3 600 × (1 + pertes)",
                 substituted: "T ecs = \(Fmt.n(tecs, 0)) °C ; T ef de \(Fmt.n(eauFroide(1), 1)) à \(Fmt.n(eauFroide(7), 1)) °C", result: "B annuel = \(Fmt.n(besoinAn, 0)) kWh"),
            Step(label: "Paramètres du capteur", formula: "FR(τα) ≈ η0 × 0,94 × 0,97 ; FR·UL ≈ (a1 + 40 a2) × 0,97",
                 substituted: "η0 = \(Fmt.n(eta0, 2)) ; a1 = \(Fmt.n(a1, 2)) ; a2 = \(Fmt.n(a2, 3))", result: "FR(τα) = \(Fmt.n(frta, 3)) ; FR·UL = \(Fmt.n(frul, 2)) W/(m²·K)"),
            Step(label: "Variables f-chart (chaque mois)", formula: "X = A FR UL (100 − Ta) Δt / L × corrections ; Y = A FR(τα) Ht N / L",
                 substituted: "A = \(Fmt.n(A, 1)) m² ; stockage \(Fmt.n(M, 0)) L/m² (correction \(Fmt.n(corrStock, 3)))", result: "voir le tableau mensuel"),
            Step(label: "Couverture mensuelle", formula: "f = 1,029 Y − 0,065 X − 0,245 Y² + 0,0018 X² + 0,0215 Y³",
                 substituted: "", result: "f annuel = Σ f B / Σ B = \(Fmt.n(fAn * 100, 1)) %"),
        ]
        r.tables = [ResultTable(title: "Bilan mois par mois", headers: ["Mois", "Ht (kWh/m²/j)", "T eau froide", "Besoins (kWh)", "Solaire (kWh)", "Couverture"],
                                rows: rows + [["Année", Fmt.n(irrAn / 365, 2), "—", Fmt.n(besoinAn, 0), Fmt.n(solaireAn, 0), Fmt.pct(fAn * 100, 0)]], highlightRow: 12)]
        r.figures = [Fig.monthly(title: "Besoins et apport solaire par mois", months: mois.map(\.0), needs: mois.map(\.1), solar: mois.map(\.2)),
                     Fig.solarSchema(collectors: Int(nbCapteurs), tank: V, collective: i.str("type") == "cesc")]
        r.notes += ["Pour viser 50 à 60 % de couverture, l'ordre de grandeur est d'environ \(Fmt.n(aReco, 1)) m² de capteurs plans pour \(Fmt.n(vj, 0)) L/j.",
                    "Irradiation annuelle sur le plan des capteurs : \(Fmt.n(irrAn, 0)) kWh/m²."]
        return r
    }
}

// MARK: - Circuit primaire solaire

private let tubesCuivre: [(nom: String, di: Double)] = [("12 × 1", 10), ("14 × 1", 12), ("16 × 1", 14), ("18 × 1", 16), ("22 × 1", 20), ("28 × 1", 26), ("35 × 1", 33), ("42 × 1,2", 39.6), ("54 × 1,5", 51)]
private let tubesInox: [(nom: String, di: Double)] = [("DN 12 annelé", 12), ("DN 16 annelé", 16), ("DN 20 annelé", 20), ("DN 25 annelé", 25), ("DN 32 annelé", 32)]

struct SolCircuitPrimaire: Calculator {
    let id = "sol.circuit-primaire"
    let title = "Circuit primaire solaire et circulateur"
    let category = Cat.solaire
    let summary = "Débit du champ de capteurs, diamètre des tuyauteries, pertes de charge et hauteur manométrique du circulateur d'une installation solaire."
    let references = ["NF DTU 65.12 (circuits primaires solaires)",
                      "Pertes de charge linéaires : Darcy-Weisbach et Colebrook-White",
                      "Aide-mémoire de robinetterie : HMT = pertes linéaires + singulières + différence de hauteur (circuit fermé : hauteur nulle)"]
    let limits = ["Fluide : eau glycolée (propylène glycol) à 50 °C ; viscosité tabulée approchée",
                  "Pertes singulières forfaitaires en % des pertes linéaires (coudes, tés, vannes, clapet)",
                  "Débit « high-flow » : ancienne pratique encore conforme ; « low-flow » : pratique actuelle des grands champs et des ballons stratifiés"]

    var fields: [Field] {[
        .number("surface", "Surface de capteurs", unit: "m²", 4.6, min: 0.5, step: 0.1, group: "Champ de capteurs"),
        .choice("regime", "Débit spécifique", [Choice("high", "High-flow : 40 L/h par m² (pratique ancienne)"), Choice("match", "Matched-flow : 25 L/h par m²"),
                                                Choice("low", "Low-flow : 15 L/h par m² (pratique actuelle, stratification)"), Choice("libre", "Valeur saisie")], "match", group: "Champ de capteurs"),
        .number("qspec", "Débit spécifique saisi", unit: "L/(h·m²)", 30, min: 5, max: 100, step: 1, group: "Champ de capteurs"),
        .number("dpcapt", "Perte de charge des capteurs (catalogue)", unit: "kPa", 3, min: 0, step: 0.5, group: "Champ de capteurs"),
        .choice("glycol", "Antigel", [Choice("0", "Eau seule (hors gel)"), Choice("30", "Propylène glycol 30 % (−14 °C)"), Choice("40", "Propylène glycol 40 % (−21 °C)")], "40", group: "Fluide"),
        .choice("tube", "Tuyauterie", [Choice("cuivre", "Cuivre (pratique classique)"), Choice("inox", "Inox annelé pré-isolé (pratique actuelle)")], "cuivre", group: "Réseau"),
        .number("longueur", "Longueur aller + retour", unit: "m", 25, min: 1, step: 1, group: "Réseau"),
        .number("sing", "Pertes singulières", unit: "% des linéaires", 50, min: 0, max: 200, step: 10, group: "Réseau"),
        .number("dpech", "Perte de charge de l'échangeur (serpentin ou plaques)", unit: "kPa", 2, min: 0, step: 0.5, group: "Réseau"),
    ]}

    func isVisible(_ f: Field, _ i: Inputs) -> Bool { f.id == "qspec" ? i.str("regime") == "libre" : true }

    func compute(_ i: Inputs) -> CalcResult {
        let A = i.num("surface"), L = i.num("longueur")
        guard A > 0, L > 0 else { return .failure("Surface et longueur doivent être positives.") }
        let qs: Double = ["high": 40, "match": 25, "low": 15][i.str("regime")] ?? i.num("qspec")
        let q = qs * A                                         // L/h
        let gl = i.str("glycol")
        let (rho, nu, cp): (Double, Double, Double) = gl == "40" ? (1035, 2.6e-6, 3.7) : (gl == "30" ? (1028, 1.9e-6, 3.8) : (988, 0.56e-6, 4.18))
        let tubes = i.str("tube") == "inox" ? tubesInox : tubesCuivre
        let eps = i.str("tube") == "inox" ? 0.15e-3 : 0.0015e-3
        func perte(_ di: Double) -> (v: Double, j: Double, re: Double) {
            let d = di / 1000, v = q / 3.6e6 / (Double.pi * d * d / 4)
            let re = v * d / nu
            var lam = 0.02
            if re < 2300 { lam = 64 / max(re, 1) } else {
                for _ in 0..<30 { lam = pow(-2 * log10(eps / (3.7 * d) + 2.51 / (re * lam.squareRoot())), -2) }
            }
            return (v, lam / d * rho * v * v / 2, re)          // Pa/m
        }
        // Choix : plus petit tube avec v ≤ 1 m/s et j ≤ 250 Pa/m
        guard let tube = tubes.first(where: { let p = perte($0.di); return p.v <= 1.0 && p.j <= 250 }) ?? tubes.last else { return .failure("Aucun tube.") }
        let p = perte(tube.di)
        let dpLin = p.j * L / 1000, dpSing = dpLin * i.num("sing") / 100
        let dpTot = dpLin + dpSing + i.num("dpcapt") + i.num("dpech")       // kPa
        let hmt = dpTot * 1000 / (rho * 9.81)

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Débit du circuit primaire", value: Fmt.n(q, 0), unit: "L/h", highlight: true),
            KeyResult(label: "Tuyauterie retenue", value: tube.nom, unit: i.str("tube") == "inox" ? "inox" : "cuivre", highlight: true),
            KeyResult(label: "Hauteur manométrique (HMT)", value: Fmt.n(hmt, 2), unit: "mCE"),
            KeyResult(label: "Pertes de charge totales", value: Fmt.n(dpTot, 1), unit: "kPa"),
            KeyResult(label: "Vitesse dans le tube", value: Fmt.n(p.v, 2), unit: "m/s"),
            KeyResult(label: "Puissance transportée (ΔT 10 K)", value: Fmt.n(q / 3600 * rho / 1000 * cp * 10, 2), unit: "kW"),
        ]
        r.checks = [
            Check(label: "Vitesse (0,2 à 1 m/s : pas de bruit, entraînement de l'air vers le purgeur)", computed: Fmt.u(p.v, "m/s", 2), limit: "0,2 à 1 m/s",
                  status: (0.2...1.0).contains(p.v) ? .ok : .warning),
            checkLE("Perte de charge linéaire", p.j, 250, unit: "Pa/m", decimals: 0),
        ]
        r.steps = [
            Step(label: "Débit", formula: "q = débit spécifique × surface", substituted: "q = \(Fmt.n(qs, 0)) × \(Fmt.n(A, 1))", result: "q = \(Fmt.n(q, 0)) L/h"),
            Step(label: "Vitesse et Reynolds (\(tube.nom), di = \(Fmt.n(tube.di, 1)) mm)", formula: "v = q / (π d² / 4) ; Re = v d / ν",
                 substituted: "ν = \(Fmt.n(nu * 1e6, 2)) mm²/s", result: "v = \(Fmt.n(p.v, 2)) m/s ; Re = \(Fmt.n(p.re, 0))"),
            Step(label: "Pertes linéaires (Colebrook)", formula: "j = λ / d × ρ v² / 2", substituted: "L = \(Fmt.n(L, 0)) m", result: "j = \(Fmt.n(p.j, 0)) Pa/m → \(Fmt.n(dpLin, 2)) kPa"),
            Step(label: "HMT du circulateur", formula: "HMT = (Δp lin + Δp sing + Δp capteurs + Δp échangeur) / (ρ g)",
                 substituted: "\(Fmt.n(dpLin, 2)) + \(Fmt.n(dpSing, 2)) + \(Fmt.n(i.num("dpcapt"), 1)) + \(Fmt.n(i.num("dpech"), 1)) kPa", result: "HMT = \(Fmt.n(hmt, 2)) mCE"),
        ]
        r.tables = [ResultTable(title: "Comparaison des diamètres", headers: ["Tube", "di (mm)", "Vitesse", "j (Pa/m)", "Δp réseau"],
                                rows: tubes.map { t in let x = perte(t.di); return [t.nom, Fmt.n(t.di, 1), Fmt.u(x.v, "m/s", 2), Fmt.n(x.j, 0), Fmt.u(x.j * L / 1000 * (1 + i.num("sing") / 100), "kPa", 1)] },
                                highlightRow: tubes.firstIndex { $0.nom == tube.nom })]
        r.notes = ["Puissance transportée à 10 K d'écart : \(Fmt.n(q / 3600 * rho / 1000 * cp * 10, 2)) kW.",
                   "Point de fonctionnement à choisir sur la courbe du circulateur solaire : \(Fmt.n(q / 1000, 2)) m³/h sous \(Fmt.n(hmt, 1)) mCE ; prévoir un débitmètre de réglage."]
        return r
    }
}

// MARK: - Vase d'expansion solaire

struct SolVaseExpansion: Calculator {
    let id = "sol.vase"
    let title = "Vase d'expansion solaire"
    let category = Cat.solaire
    let summary = "Volume du vase d'expansion d'un circuit solaire, avec ou sans prise en compte de la vaporisation dans les capteurs à l'arrêt."
    let references = ["NF DTU 65.12 (installations solaires thermiques : vase dimensionné pour la vaporisation des capteurs)",
                      "VDI 6002-1 (dimensionnement des vases solaires, volume de vapeur)",
                      "NF EN 12828 (vase d'expansion : pression de gonflage et volume utile)"]
    let limits = ["Coefficient de dilatation de l'eau glycolée pris à 0,09 entre −20 et 120 °C (propylène glycol 40 %)",
                  "Vapeur dans les tuyauteries proches des capteurs non comptée (ajouter leur contenance au volume des capteurs si le champ se vide par le haut)",
                  "Ancienne pratique (dilatation seule) : encore rencontrée sur les petits CESI, mais le vase ne protège pas d'une vaporisation"]

    var fields: [Field] {[
        .choice("methode", "Méthode", [Choice("actuelle", "Actuelle : dilatation + vaporisation des capteurs"), Choice("ancienne", "Ancienne : dilatation seule")], "actuelle", group: "Méthode"),
        .number("vcapt", "Contenance des capteurs", unit: "L", 3.4, min: 0, step: 0.1, group: "Volumes"),
        .number("vtube", "Contenance des tuyauteries", unit: "L", 6, min: 0, step: 0.5, group: "Volumes", help: "Cuivre 22 × 1 : 0,31 L/m ; 18 × 1 : 0,20 L/m"),
        .number("vech", "Contenance de l'échangeur", unit: "L", 8, min: 0, step: 0.5, group: "Volumes"),
        .number("hstat", "Hauteur entre le vase et le point haut des capteurs", unit: "m", 8, min: 0, step: 0.5, group: "Pressions"),
        .number("psoup", "Pression de tarage de la soupape", unit: "bar", 6, min: 2, max: 10, step: 0.5, group: "Pressions"),
    ]}

    func compute(_ i: Inputs) -> CalcResult {
        let vc = i.num("vcapt"), vt = i.num("vtube"), ve = i.num("vech"), h = i.num("hstat"), ps = i.num("psoup")
        let vinst = vc + vt + ve
        guard vinst > 0 else { return .failure("Le volume de l'installation doit être positif.") }
        let e = 0.09
        let pi = h / 10 + 1.5                   // pression de gonflage : statique + 1,5 bar en tête de capteurs (pratique actuelle)
        let pf = ps * 0.9                       // pression finale : 90 % du tarage
        guard pf > pi + 0.3 else { return .failure("Pression de soupape trop faible pour cette hauteur : augmenter le tarage ou réduire la hauteur.") }
        let actuelle = i.str("methode") == "actuelle"
        let vres = max(3, 0.005 * vinst)
        let vdil = e * vinst
        let vutile = vdil + vres + (actuelle ? vc * 1.1 : 0)
        let vn = vutile * (pf + 1) / (pf - pi)
        let tailles: [Double] = [8, 12, 18, 25, 35, 50, 80, 100, 140, 200, 300]
        let choisi = tailles.first { $0 >= vn } ?? (vn / 50).rounded(.up) * 50
        let pRemp = pi + 0.3

        var r = CalcResult()
        r.keyResults = [
            KeyResult(label: "Volume nominal du vase", value: Fmt.n(choisi, 0), unit: "L", highlight: true),
            KeyResult(label: "Volume calculé", value: Fmt.n(vn, 1), unit: "L"),
            KeyResult(label: "Pression de gonflage", value: Fmt.n(pi, 1), unit: "bar"),
            KeyResult(label: "Pression de remplissage à froid", value: Fmt.n(pRemp, 1), unit: "bar"),
            KeyResult(label: "Volume de l'installation", value: Fmt.n(vinst, 1), unit: "L"),
        ]
        r.checks = [Check(label: "Méthode", computed: actuelle ? "vaporisation prise en compte" : "dilatation seule",
                          limit: "vaporisation prise en compte", status: actuelle ? .ok : .warning)]
        r.steps = [
            Step(label: "Volume de dilatation", formula: "Vdil = e × V installation", substituted: "Vdil = 0,09 × \(Fmt.n(vinst, 1))", result: "Vdil = \(Fmt.n(vdil, 2)) L"),
            Step(label: "Réserve de fluide", formula: "Vrés = max(3 L ; 0,5 % V installation)", substituted: "", result: "Vrés = \(Fmt.n(vres, 1)) L"),
            Step(label: "Volume utile", formula: actuelle ? "Vu = Vdil + Vrés + 1,1 × V capteurs" : "Vu = Vdil + Vrés",
                 substituted: actuelle ? "Vu = \(Fmt.n(vdil, 2)) + \(Fmt.n(vres, 1)) + 1,1 × \(Fmt.n(vc, 1))" : "", result: "Vu = \(Fmt.n(vutile, 2)) L"),
            Step(label: "Pressions", formula: "Pi = H / 10 + 1,5 ; Pf = 0,9 × P soupape", substituted: "H = \(Fmt.n(h, 1)) m ; P soupape = \(Fmt.n(ps, 1)) bar",
                 result: "Pi = \(Fmt.n(pi, 2)) bar ; Pf = \(Fmt.n(pf, 2)) bar"),
            Step(label: "Volume nominal", formula: "Vn = Vu × (Pf + 1) / (Pf − Pi)",
                 substituted: "Vn = \(Fmt.n(vutile, 2)) × \(Fmt.n(pf + 1, 2)) / \(Fmt.n(pf - pi, 2))", result: "Vn = \(Fmt.n(vn, 1)) L → vase de \(Fmt.n(choisi, 0)) L"),
        ]
        r.notes = ["Monter le vase sur le retour froid, avec un vase tampon si la température au point de raccordement peut dépasser 70 °C.",
                   "Régler la pression de gonflage à vide, avant raccordement : \(Fmt.n(pi, 1)) bar."]
        return r
    }
}

// MARK: - Schémas solaires

extension Fig {
    /// Barres mensuelles groupées : besoins et apport solaire.
    static func monthly(title: String, months: [String], needs: [Double], solar: [Double]) -> Figure {
        Figure(title: title, aspect: 2.2, legend: ["Gris : besoins d'eau chaude. Orange : part couverte par le soleil."]) { r in
            guard months.count == 12, needs.count == 12, solar.count == 12 else { return }
            let plot = CGRect(x: r.minX + 44, y: r.minY + 26, width: r.width - 60, height: r.height - 44)
            let vmax = max(needs.max() ?? 1, solar.max() ?? 1) * 1.1
            let step = vmax > 1500 ? 500.0 : (vmax > 600 ? 200.0 : (vmax > 250 ? 100.0 : 50.0))
            var v = 0.0
            while v <= vmax {
                let y = plot.minY + CGFloat(v / vmax) * plot.height
                Sk.line(CGPoint(x: plot.minX, y: y), CGPoint(x: plot.maxX, y: y), Sk.faint, w: 0.4)
                Sk.text(Fmt.n(v, 0), CGPoint(x: plot.minX - 5, y: y), size: 7, color: Sk.soft, h: .right, v: .middle)
                v += step
            }
            let bw = plot.width / 12
            for k in 0..<12 {
                let x = plot.minX + bw * CGFloat(k)
                let hN = CGFloat(needs[k] / vmax) * plot.height, hS = CGFloat(solar[k] / vmax) * plot.height
                Sk.rect(CGRect(x: x + bw * 0.14, y: plot.minY, width: bw * 0.36, height: hN), fill: NSColor(calibratedWhite: 0.78, alpha: 1), stroke: nil, radius: 1.5)
                Sk.rect(CGRect(x: x + bw * 0.50, y: plot.minY, width: bw * 0.36, height: hS), fill: Sk.orange, stroke: nil, radius: 1.5)
                Sk.text(months[k], CGPoint(x: x + bw / 2, y: plot.minY - 5), size: 7, color: Sk.soft, h: .center, v: .top)
            }
            Sk.line(CGPoint(x: plot.minX, y: plot.minY), CGPoint(x: plot.maxX, y: plot.minY), Sk.ink, w: 0.7)
            Sk.text("kWh", CGPoint(x: r.minX + 8, y: plot.maxY + 14), size: 7.5, color: Sk.soft, bold: true, v: .top)
        }
    }

    /// Schéma de principe d'un chauffe-eau solaire.
    static func solarSchema(collectors: Int, tank vol: Double, collective: Bool) -> Figure {
        Figure(title: "Schéma de principe", aspect: 1.9) { r in
            let P = { (x: CGFloat, y: CGFloat) in CGPoint(x: r.minX + x, y: r.minY + y) }
            // Capteurs inclinés
            let n = max(1, min(collectors, 6))
            let cw: CGFloat = 26
            let x0: CGFloat = 40, y0: CGFloat = 150
            for k in 0..<n {
                let bx = x0 + CGFloat(k) * cw
                let pts = [P(bx, y0), P(bx + cw - 2, y0), P(bx + cw - 2 + 18, y0 + 52), P(bx + 18, y0 + 52)]
                Sk.path(pts, close: true, fill: NSColor(calibratedRed: 0.20, green: 0.32, blue: 0.55, alpha: 1), stroke: Sk.ink, w: 0.6)
                for j in 1..<4 { let t = CGFloat(j) / 4; Sk.line(P(bx + 18 * t, y0 + 52 * t), P(bx + cw - 2 + 18 * t, y0 + 52 * t), NSColor(calibratedWhite: 1, alpha: 0.35), w: 0.4) }
            }
            let xr = x0 + CGFloat(n) * cw + 16
            Sk.text("\(collectors) capteur\(collectors > 1 ? "s" : "")", P(x0, y0 + 64), size: 8.5, bold: true)
            // Soleil
            Sk.circle(P(r.width - 60, r.height - 34), r: 13, fill: Sk.orange.withAlphaComponent(0.85), stroke: nil)
            for a in stride(from: 0.0, to: 360.0, by: 45.0) {
                let c = P(r.width - 60, r.height - 34), rad = a * .pi / 180
                Sk.line(CGPoint(x: c.x + 17 * cos(rad), y: c.y + 17 * sin(rad)), CGPoint(x: c.x + 24 * cos(rad), y: c.y + 24 * sin(rad)), Sk.orange, w: 1.4)
            }
            // Ballon
            let tank = CGRect(x: r.minX + 300, y: r.minY + 24, width: 72, height: 130)
            Sk.rect(tank, fill: NSColor(calibratedWhite: 0.96, alpha: 1), stroke: Sk.ink, w: 1.2, radius: 20)
            let grad = NSGradient(colors: [Sk.blue.withAlphaComponent(0.35), Sk.red.withAlphaComponent(0.35)])
            grad?.draw(in: NSBezierPath(roundedRect: tank.insetBy(dx: 2, dy: 2), xRadius: 18, yRadius: 18), angle: 90)
            // Serpentin solaire (bas)
            var coil: [CGPoint] = []
            for k in 0...6 { coil.append(CGPoint(x: tank.minX + 12 + CGFloat(k % 2) * 48, y: tank.minY + 18 + CGFloat(k) * 6)) }
            Sk.path(coil, stroke: Sk.red, w: 1.4)
            // Appoint (haut)
            Sk.rect(CGRect(x: tank.minX + 18, y: tank.maxY - 36, width: 36, height: 10), fill: Sk.orange, stroke: Sk.ink, w: 0.5, radius: 2)
            Sk.text("appoint", CGPoint(x: tank.maxX + 6, y: tank.maxY - 31), size: 7, color: Sk.soft, v: .middle)
            Sk.text("Ballon \(Fmt.n(vol, 0)) L", CGPoint(x: tank.midX, y: tank.maxY + 6), size: 8.5, bold: true, h: .center)
            // Tuyauteries aller (rouge) et retour (bleu)
            let topCapt = P(xr + 2, y0 + 50)
            Sk.path([topCapt, P(xr + 30, y0 + 50), P(xr + 30, tank.minY - r.minY + 52), CGPoint(x: tank.minX, y: tank.minY + 54)], stroke: Sk.red, w: 1.8)
            Sk.path([CGPoint(x: tank.minX, y: tank.minY + 18), P(xr + 10, tank.minY - r.minY + 18), P(xr + 10, y0 - 10), P(x0, y0 - 10), P(x0, y0)], stroke: Sk.blue, w: 1.8)
            // Station solaire : circulateur + vase
            let pump = P(xr + 10, 70)
            Sk.circle(pump, r: 8, fill: .white, stroke: Sk.ink, w: 1)
            Sk.path([CGPoint(x: pump.x - 4, y: pump.y - 5), CGPoint(x: pump.x + 6, y: pump.y), CGPoint(x: pump.x - 4, y: pump.y + 5)], close: true, fill: Sk.ink, stroke: nil)
            Sk.text("circulateur", CGPoint(x: pump.x - 12, y: pump.y), size: 7, color: Sk.soft, h: .right, v: .middle)
            let vase = CGRect(x: pump.x - 44, y: pump.y - 46, width: 22, height: 30)
            Sk.rect(vase, fill: Sk.red.withAlphaComponent(0.75), stroke: Sk.ink, w: 0.8, radius: 9)
            Sk.line(CGPoint(x: vase.maxX, y: vase.midY), CGPoint(x: pump.x, y: vase.midY), Sk.ink, w: 0.8)
            Sk.line(CGPoint(x: pump.x, y: vase.midY), CGPoint(x: pump.x, y: pump.y - 8), Sk.ink, w: 0.8)
            Sk.text("vase", CGPoint(x: vase.midX, y: vase.minY - 3), size: 7, color: Sk.soft, h: .center, v: .top)
            // Eau froide / eau chaude
            Sk.arrow(CGPoint(x: tank.maxX + 46, y: tank.minY + 10), CGPoint(x: tank.maxX, y: tank.minY + 10), Sk.blue, w: 1.4)
            Sk.text("eau froide", CGPoint(x: tank.maxX + 8, y: tank.minY + 14), size: 7.5, color: Sk.blue)
            Sk.arrow(CGPoint(x: tank.maxX, y: tank.maxY - 10), CGPoint(x: tank.maxX + 46, y: tank.maxY - 10), Sk.red, w: 1.4)
            Sk.text(collective ? "vers les logements" : "eau chaude", CGPoint(x: tank.maxX + 8, y: tank.maxY - 6), size: 7.5, color: Sk.red)
        }
    }
}
