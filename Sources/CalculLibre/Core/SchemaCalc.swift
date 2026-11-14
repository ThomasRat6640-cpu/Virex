import Foundation

// MARK: - Tubes

struct TubeDN { let nom: String; let di: Double }   // di en mm

enum Tubes {
    static let materiaux: [(id: String, nom: String, rugosite: Double)] = [
        ("cuivre", "Cuivre", 0.0015), ("acier", "Acier noir (NF EN 10255)", 0.045), ("multicouche", "Multicouche", 0.007),
        ("per", "PER", 0.007), ("inox", "Inox annelé", 0.15), ("pehd", "PEHD (réseau enterré)", 0.007),
    ]
    static let liste: [String: [TubeDN]] = [
        "cuivre": [("10 × 1", 8), ("12 × 1", 10), ("14 × 1", 12), ("16 × 1", 14), ("18 × 1", 16), ("22 × 1", 20), ("28 × 1", 26), ("35 × 1", 33), ("42 × 1,2", 39.6), ("54 × 1,5", 51), ("64 × 2", 60), ("76,1 × 2", 72.1), ("88,9 × 2", 84.9), ("108 × 2,5", 103)].map { TubeDN(nom: $0.0, di: $0.1) },
        "acier": [("DN 10 (3/8\")", 12.5), ("DN 15 (1/2\")", 16.0), ("DN 20 (3/4\")", 21.6), ("DN 25 (1\")", 27.2), ("DN 32 (1\"1/4)", 35.9), ("DN 40 (1\"1/2)", 41.8), ("DN 50 (2\")", 53.0), ("DN 65", 68.8), ("DN 80", 80.8), ("DN 100", 105.3), ("DN 125", 130.0), ("DN 150", 155.4)].map { TubeDN(nom: $0.0, di: $0.1) },
        "multicouche": [("16 × 2", 12), ("20 × 2", 16), ("26 × 3", 20), ("32 × 3", 26), ("40 × 3,5", 33), ("50 × 4", 42), ("63 × 4,5", 54)].map { TubeDN(nom: $0.0, di: $0.1) },
        "per": [("12 × 1,1", 9.8), ("16 × 1,5", 13), ("20 × 1,9", 16.2), ("25 × 2,3", 20.4), ("32 × 2,9", 26.2)].map { TubeDN(nom: $0.0, di: $0.1) },
        "inox": [("DN 12", 12), ("DN 16", 16), ("DN 20", 20), ("DN 25", 25), ("DN 32", 32), ("DN 40", 40), ("DN 50", 50)].map { TubeDN(nom: $0.0, di: $0.1) },
        "pehd": [("25 × 2,3", 20.4), ("32 × 2,9", 26.2), ("40 × 3,7", 32.6), ("50 × 4,6", 40.8), ("63 × 5,8", 51.4), ("75 × 6,8", 61.4), ("90 × 8,2", 73.6), ("110 × 10", 90)].map { TubeDN(nom: $0.0, di: $0.1) },
    ]
    static func dn(_ mat: String, _ nom: String) -> TubeDN? { liste[mat]?.first { $0.nom == nom } }
    static func rugosite(_ mat: String) -> Double { (materiaux.first { $0.id == mat }?.rugosite ?? 0.0015) / 1000 }
}

// MARK: - Fluides

struct FluideProps { let rho, nu, cp: Double }   // kg/m³, m²/s, kJ/(kg·K)

enum Fluides {
    static let hydrauliques: [(id: String, nom: String)] = [("eau", "Eau"), ("mpg30", "Eau + propylène glycol 30 %"), ("mpg40", "Eau + propylène glycol 40 %"), ("meg30", "Eau + éthylène glycol 30 %")]
    static let frigorigenes: [(id: String, nom: String)] = [("r32", "R32"), ("r410a", "R410A"), ("r134a", "R134a"), ("r290", "R290 (propane)"), ("r744", "R744 (CO2, sous-critique)"), ("r1234ze", "R1234ze")]

    static func eau(_ id: String, t: Double) -> FluideProps {
        let tt = min(max(t, 0), 95)
        let rhoW = 1000.2 - 0.0094 * tt - 0.0052 * tt * tt + 0.0000146 * pow(tt, 3)
        let nuW = 1.792e-6 / (1 + 0.0337 * tt + 0.000221 * tt * tt)
        switch id {
        case "mpg30": return FluideProps(rho: rhoW + 25, nu: nuW * 2.4, cp: 3.85)
        case "mpg40": return FluideProps(rho: rhoW + 35, nu: nuW * 3.3, cp: 3.70)
        case "meg30": return FluideProps(rho: rhoW + 40, nu: nuW * 1.9, cp: 3.65)
        default: return FluideProps(rho: rhoW, nu: nuW, cp: 4.186)
        }
    }

    /// Propriétés frigorifiques approchées (évaporation 0 °C, condensation 40 °C) :
    /// Δh à l'évaporateur (kJ/kg), masse volumique vapeur aspiration, vapeur refoulement, liquide (kg/m³), viscosité dynamique vapeur / liquide (Pa·s).
    static func frigo(_ id: String) -> (dh: Double, rhoAsp: Double, rhoRef: Double, rhoLiq: Double, muV: Double, muL: Double) {
        switch id {
        case "r410a": return (165, 30.5, 105, 1010, 1.25e-5, 1.15e-4)
        case "r134a": return (148, 14.4, 50, 1145, 1.10e-5, 1.60e-4)
        case "r290": return (275, 10.3, 33, 470, 0.85e-5, 0.95e-4)
        case "r744": return (230, 97, 270, 920, 1.5e-5, 0.80e-4)
        case "r1234ze": return (150, 11.7, 39, 1110, 1.15e-5, 1.75e-4)
        default: return (245, 22.4, 74, 930, 1.25e-5, 1.15e-4)          // R32
        }
    }
}

// MARK: - Coefficients de pertes singulières (valeurs usuelles des guides de chauffage)

enum Zeta {
    static let coude = 0.7, tePassage = 0.5, teDerivation = 1.5, vanne = 0.3
}

// MARK: - Résultat d'un tronçon

struct PipeResult {
    var debit = 0.0          // L/h
    var masse = 0.0          // kg/h (frigo)
    var vitesse = 0.0        // m/s
    var reynolds = 0.0
    var r = 0.0              // Pa/m
    var dpLin = 0.0          // kPa
    var zeta = 0.0
    var dpSing = 0.0         // kPa
    var dpEquip = 0.0        // kPa (organes portés par le tronçon)
    var puissance = 0.0      // kW
    var vMin = 0.0, vMax = 0.0
    var dpTotal: Double { dpLin + dpSing + dpEquip }
    var ok: Bool { vitesse >= vMin && vitesse <= vMax }
}

struct TAResult { let item: SchemaItem; let debit: Double; let kvNecessaire: Double; let modele: String; let kvs: Double; let ouverture: Double; let dpVanne: Double }

struct SchemaResults {
    var pipes: [UUID: PipeResult] = [:]
    var equip: [(item: SchemaItem, debit: Double, dp: Double)] = []
    var hmt = 0.0                 // mCE
    var dpIndice = 0.0            // kPa
    var debitPompe = 0.0          // L/h
    var ta: [TAResult] = []
    var alertes: [String] = []
}

enum SchemaCalc {
    /// Gamme de vannes d'équilibrage (type STAD) : Kvs (m³/h).
    static let gammeTA: [(String, Double)] = [("DN 10", 1.47), ("DN 15", 2.52), ("DN 20", 5.70), ("DN 25", 8.70), ("DN 32", 14.2), ("DN 40", 19.2), ("DN 50", 33.0), ("DN 65", 85.0), ("DN 80", 120.0)]

    static func lambda(re: Double, eps: Double, d: Double) -> Double {
        if re < 2300 { return 64 / max(re, 1) }
        var l = 0.02
        for _ in 0..<40 { l = pow(-2 * log10(eps / (3.7 * d) + 2.51 / (re * l.squareRoot())), -2) }
        return l
    }

    static func compute(_ s: Schema) -> SchemaResults {
        var res = SchemaResults()
        let hydro = s.kind == .hydraulique
        let fl = Fluides.eau(s.fluide, t: s.temperature)
        let fr = Fluides.frigo(s.fluide)
        for pp in s.pipes where pp.role != .signal {
            var r = PipeResult()
            guard let dn = Tubes.dn(pp.materiau, pp.dn) else { continue }
            let d = dn.di / 1000, A = Double.pi * d * d / 4
            let eps = Tubes.rugosite(pp.materiau)
            var rho = fl.rho, nu = fl.nu
            if hydro {
                r.debit = pp.debitManuel > 0 ? pp.debitManuel : (pp.deltaT > 0 ? pp.puissance * 3600 / (fl.rho / 1000 * fl.cp * pp.deltaT) : 0)
                r.puissance = r.debit / 3600 * fl.rho / 1000 * fl.cp * pp.deltaT
                r.vMin = pp.role == .ecs || pp.role == .ef ? 0.2 : 0.3
                r.vMax = pp.role == .ecs || pp.role == .ef ? 2.0 : (dn.di < 30 ? 1.0 : 1.5)
            } else {
                let m = pp.puissance / fr.dh                              // kg/s
                r.masse = m * 3600
                r.puissance = pp.puissance
                switch pp.role {
                case .aspiration: rho = fr.rhoAsp; nu = fr.muV / rho; r.vMin = 6; r.vMax = 15
                case .refoulement: rho = fr.rhoRef; nu = fr.muV / rho; r.vMin = 8; r.vMax = 18
                default: rho = fr.rhoLiq; nu = fr.muL / rho; r.vMin = 0.4; r.vMax = 1.5
                }
                r.debit = m / rho * 3.6e6                                  // L/h
            }
            if r.debit <= 0 { r.vMin = 0 }
            r.vitesse = r.debit / 3.6e6 / A
            r.reynolds = r.vitesse * d / max(nu, 1e-9)
            let lam = lambda(re: r.reynolds, eps: eps, d: d)
            r.r = lam / d * rho * r.vitesse * r.vitesse / 2
            r.dpLin = r.r * pp.longueur / 1000
            r.zeta = Double(pp.coudes) * Zeta.coude + Double(pp.tesPassage) * Zeta.tePassage + Double(pp.tesDerivation) * Zeta.teDerivation + Double(pp.vannes) * Zeta.vanne + pp.zetaAutre
            r.dpSing = r.zeta * rho * r.vitesse * r.vitesse / 2 / 1000
            res.pipes[pp.id] = r
            if !r.ok {
                res.alertes.append("\(pp.label) : vitesse \(Fmt.n(r.vitesse, 2)) m/s hors de la plage \(Fmt.n(r.vMin, 1)) à \(Fmt.n(r.vMax, 1)) m/s (\(r.vitesse > r.vMax ? "tube trop petit : bruit, érosion" : "tube trop gros\(hydro ? "" : " : mauvais retour d'huile")").")
            }
        }
        // Organes : débit = plus grand débit des tronçons raccordés ; ΔP propre ou par Kvs.
        var vus = Set<UUID>()
        var dpEquipIndice = 0.0
        for it in s.items {
            let lies = s.pipes.filter { ($0.from == it.id || $0.to == it.id) && $0.role != .signal }
            guard let qMax = lies.compactMap({ res.pipes[$0.id]?.debit }).max(), qMax > 0 else { continue }
            var dp = it.dp
            if let kvs = it.kvs, kvs > 0, it.kind != .vanneTA { dp = pow(qMax / 1000 / kvs, 2) * 100 }
            if it.kind == .vanneTA {
                // Vanne d'équilibrage : ΔP minimale de mesure 3 kPa
                let kv = qMax / 1000 / (0.03).squareRoot()
                let modele = gammeTA.first { $0.1 >= kv * 1.05 } ?? gammeTA.last!
                let dpV = pow(qMax / 1000 / min(kv, modele.1), 2) * 100
                res.ta.append(TAResult(item: it, debit: qMax, kvNecessaire: kv, modele: modele.0, kvs: modele.1, ouverture: min(100, kv / modele.1 * 100), dpVanne: dpV))
                dp = dpV
            }
            guard dp > 0 else { continue }
            res.equip.append((it, qMax, dp))
            if lies.contains(where: \.indice), !vus.contains(it.id) { dpEquipIndice += dp; vus.insert(it.id) }
        }
        // Circuit indice
        let indice = s.pipes.filter { $0.indice && $0.role != .signal }
        res.dpIndice = indice.reduce(0) { $0 + (res.pipes[$1.id]?.dpLin ?? 0) + (res.pipes[$1.id]?.dpSing ?? 0) } + dpEquipIndice
        res.hmt = res.dpIndice * 1000 / (fl.rho * 9.81)
        if let pompe = s.items.first(where: { $0.kind == .pompe }) {
            res.debitPompe = s.pipes.filter { $0.from == pompe.id || $0.to == pompe.id }.compactMap { res.pipes[$0.id]?.debit }.max() ?? 0
        } else {
            res.debitPompe = indice.compactMap { res.pipes[$0.id]?.debit }.max() ?? 0
        }
        // Report des ΔP d'organes sur le premier tronçon raccordé (affichage)
        for e in res.equip {
            if let pp = s.pipes.first(where: { ($0.from == e.item.id || $0.to == e.item.id) && $0.role != .signal }) { res.pipes[pp.id]?.dpEquip += e.dp }
        }
        return res
    }

    /// Tableaux de résultats (écran et note).
    static func tables(_ s: Schema, _ r: SchemaResults) -> [ResultTable] {
        let hydro = s.kind == .hydraulique
        var rows: [[String]] = []
        for pp in s.pipes where pp.role != .signal {
            guard let x = r.pipes[pp.id] else { continue }
            rows.append([pp.label + (pp.indice ? " ★" : ""), "\(pp.dn)", Fmt.u(pp.longueur, "m", 1),
                         hydro ? Fmt.n(x.debit, 0) : Fmt.n(x.masse, 0), Fmt.n(x.vitesse, 2) + (x.ok ? "" : " ⚠"), Fmt.n(x.r, 0),
                         Fmt.n(x.dpLin, 2), Fmt.n(x.zeta, 1), Fmt.n(x.dpSing, 2), Fmt.n(x.dpEquip, 2), Fmt.n(x.dpTotal, 2), Fmt.n(x.puissance, 2)])
        }
        var t = [ResultTable(title: "Pertes de charge par tronçon (★ = circuit indice)",
                             headers: ["Tronçon", "Tube", "L", hydro ? "Débit L/h" : "Débit kg/h", "v m/s", "R Pa/m", "ΔP lin kPa", "Σζ", "ΔP sing kPa", "ΔP organes kPa", "ΔP total kPa", "P kW"],
                             rows: rows)]
        if !r.equip.isEmpty {
            t.append(ResultTable(title: "Organes et équipements", headers: ["Repère", "Organe", "Débit L/h", "ΔP kPa", "Mode"],
                                 rows: r.equip.map { e in [e.item.label, e.item.kind.nom, Fmt.n(e.debit, 0), Fmt.n(e.dp, 2), e.item.kvs != nil ? "Kvs \(Fmt.n(e.item.kvs ?? 0, 1))" : "ΔP saisie"] }))
        }
        if !r.ta.isEmpty {
            t.append(ResultTable(title: "Vannes d'équilibrage (ΔP de mesure 3 kPa)", headers: ["Repère", "Débit L/h", "Kv nécessaire", "Modèle", "Kvs", "Ouverture"],
                                 rows: r.ta.map { [$0.item.label, Fmt.n($0.debit, 0), Fmt.n($0.kvNecessaire, 2), $0.modele, Fmt.n($0.kvs, 2), Fmt.pct($0.ouverture, 0)] }))
        }
        return t
    }
}

// MARK: - Note de calcul d'un schéma (réutilise le moteur PDF)

struct SchemaNote: Calculator {
    let schema: Schema
    var id: String { "schema." + schema.id.uuidString }
    var title: String { schema.name }
    var category: Category { schema.kind == .hydraulique ? Cat.chauffage : Cat.froid }
    var summary: String { "Schéma \(schema.kind.rawValue.lowercased()) et calcul des tronçons." }
    let references = ["Symboles : NF E 04-051 et ISO 14617 (schémas de tuyauteries)",
                      "Pertes de charge linéaires : Darcy-Weisbach, Colebrook-White",
                      "Pertes singulières : coefficients ζ usuels (coude 0,7 ; té passage 0,5 ; té dérivation 1,5 ; vanne 0,3)",
                      "HMT = somme des pertes de charge du circuit indice (circuit fermé)"]
    let limits = ["Débits des tronçons calculés à partir des puissances et écarts de température saisis, ou saisis directement",
                  "Organes : perte de charge saisie, ou calculée par le Kvs au débit du tronçon raccordé",
                  "Froid : propriétés des fluides approchées (évaporation 0 °C, condensation 40 °C)"]
    var fields: [Field] { [] }

    func compute(_ i: Inputs) -> CalcResult {
        let r = SchemaCalc.compute(schema)
        var c = CalcResult()
        if schema.kind == .hydraulique {
            c.keyResults = [KeyResult(label: "HMT de la pompe (circuit indice)", value: Fmt.n(r.hmt, 2), unit: "mCE", highlight: true),
                            KeyResult(label: "Débit de la pompe", value: Fmt.n(r.debitPompe, 0), unit: "L/h"),
                            KeyResult(label: "Pertes du circuit indice", value: Fmt.n(r.dpIndice, 1), unit: "kPa"),
                            KeyResult(label: "Fluide", value: Fluides.hydrauliques.first { $0.id == schema.fluide }?.nom ?? schema.fluide, unit: "à \(Fmt.n(schema.temperature, 0)) °C")]
        } else {
            c.keyResults = [KeyResult(label: "Pertes de charge totales (lignes)", value: Fmt.n(r.dpIndice, 1), unit: "kPa", highlight: true),
                            KeyResult(label: "Fluide frigorigène", value: Fluides.frigorigenes.first { $0.id == schema.fluide }?.nom ?? schema.fluide)]
        }
        c.checks = schema.pipes.filter { $0.role != .signal }.compactMap { pp in
            guard let x = r.pipes[pp.id], x.debit > 0 else { return nil }
            return Check(label: "Vitesse \(pp.label) (\(pp.role.rawValue.lowercased()))", computed: Fmt.u(x.vitesse, "m/s", 2),
                         limit: "\(Fmt.n(x.vMin, 1)) à \(Fmt.n(x.vMax, 1)) m/s", status: x.ok ? .ok : .warning)
        }
        c.figures = [SchemaRenderer.figure(schema, results: r.pipes)]
        c.tables = SchemaCalc.tables(schema, r)
        c.notes = r.alertes
        return c
    }
}
