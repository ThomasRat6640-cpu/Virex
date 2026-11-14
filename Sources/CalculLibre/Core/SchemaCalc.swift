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


// MARK: - Résultats

struct PipeResult {
    var debit = 0.0          // L/h
    var masse = 0.0          // kg/h (frigo)
    var vitesse = 0.0        // m/s
    var reynolds = 0.0
    var r = 0.0              // Pa/m
    var dpLin = 0.0          // kPa
    var zeta = 0.0
    var dpSing = 0.0         // kPa
    var dpEquip = 0.0        // kPa (organes portés par le tronçon, affichage)
    var puissance = 0.0      // kW
    var vMin = 0.0, vMax = 0.0
    /// Sens de l'écoulement : true = de `from` vers `to` ; nil = inconnu.
    var sens: Bool? = nil
    var dpTuyau: Double { dpLin + dpSing }
    var dpTotal: Double { dpLin + dpSing + dpEquip }
    var ok: Bool { debit <= 0 || (vitesse >= vMin && vitesse <= vMax) }
}

struct TAResult { let item: SchemaItem; let debit: Double; let kvNecessaire: Double; let modele: String; let kvs: Double; let ouverture: Double; let dpVanne: Double }

/// Chemin parcouru par l'eau pour un terminal : de la pompe au terminal, et retour.
struct Chemin {
    let terminal: SchemaItem
    let pompe: SchemaItem
    let debit: Double                 // L/h
    let pipes: [UUID]
    let items: [UUID]
    var longueur = 0.0
    var coudes = 0
    var dpTuyaux = 0.0
    var dpOrganes = 0.0
    var dpTotal: Double { dpTuyaux + dpOrganes }
    var ecart = 0.0                   // à dissiper dans la vanne d'équilibrage (kPa)
    var ta: SchemaItem? = nil
    var kvReglage: Double? = nil
}

struct PompeResult { let pompe: SchemaItem; let debit: Double; let hmt: Double; let dp: Double; let indice: String }

struct SchemaResults {
    var pipes: [UUID: PipeResult] = [:]
    var equip: [(item: SchemaItem, debit: Double, dp: Double)] = []
    var chemins: [Chemin] = []
    var pompes: [PompeResult] = []
    var hmt = 0.0                 // mCE (pompe la plus sollicitée)
    var dpIndice = 0.0            // kPa
    var debitPompe = 0.0          // L/h
    var ta: [TAResult] = []
    var alertes: [String] = []
}

// MARK: - Graphe hydraulique

/// Comment l'eau traverse un symbole : groupes de raccords reliés entre eux à l'intérieur.
private func groupes(_ k: SymbolKind) -> [[Int]] {
    switch k {
    case .noeud: return [[0]]
    // Vanne 3 voies au dimensionnement : ouverte en grand sur la voie directe (0 → 1), bipasse (2) fermé
    case .vanne3V: return [[0, 1], [2]]
    case .mitigeur, .groupeSecu: return [[0, 1, 2]]
    case .ballon: return [[0, 1], [4, 5], [2, 3, 6]]
    case .ballonTampon, .bouteilleMelange, .nourrice: return [Array(0..<k.ports.count)]
    case .echangeur, .condenseur, .evaporateur: return [[0, 1], [2, 3]]
    case .soupape, .soupapeDiff, .vase, .purgeur, .manometre, .thermometre, .sonde, .aquastat, .puisage, .eauFroide, .regulateur, .pressostat, .vanneNF:
        return []                                       // pas de passage en fonctionnement normal
    default: return k.ports.count >= 2 ? [[0, 1]] : []
    }
}

private struct Sommet: Hashable { let item: UUID; let g: Int }

private struct Graphe {
    var adj: [Sommet: [(pipe: UUID, vers: Sommet)]] = [:]
    var sommetDe: [String: Sommet] = [:]       // "item:port" → sommet

    init(_ s: Schema) {
        for it in s.items {
            for (g, ports) in groupes(it.kind).enumerated() { for p in ports { sommetDe["\(it.id):\(p)"] = Sommet(item: it.id, g: g) } }
        }
        for pp in s.pipes where pp.role != .signal {
            guard let a = sommetDe["\(pp.from):\(pp.fromPort)"], let b = sommetDe["\(pp.to):\(pp.toPort)"] else { continue }
            adj[a, default: []].append((pp.id, b)); adj[b, default: []].append((pp.id, a))
        }
    }
    func sommet(_ it: UUID, _ port: Int) -> Sommet? { sommetDe["\(it):\(port)"] }

    /// Plus court chemin (longueur de tuyau) en évitant des sommets ; départ par un tuyau donné possible.
    func chemin(de a: Sommet, vers b: Sommet, interdits: Set<Sommet>, departPipes: Set<UUID>?, arriveePipes: Set<UUID>?, longueurs: [UUID: Double]) -> [(pipe: UUID, de: Sommet, vers: Sommet)]? {
        var dist: [Sommet: Double] = [a: 0]
        var prev: [Sommet: (UUID, Sommet)] = [:]
        var file: [Sommet] = [a]
        var vus = Set<Sommet>()
        while !file.isEmpty {
            file.sort { (dist[$0] ?? .infinity) < (dist[$1] ?? .infinity) }
            let u = file.removeFirst()
            if vus.contains(u) { continue }
            vus.insert(u)
            if u == b { break }
            for (pipe, v) in adj[u] ?? [] {
                if u == a, let dp = departPipes, !dp.contains(pipe) { continue }
                if v == b, let ap = arriveePipes, !ap.contains(pipe) { continue }
                if v != b && interdits.contains(v) { continue }
                let nd = (dist[u] ?? 0) + (longueurs[pipe] ?? 1) + 0.001
                if nd < (dist[v] ?? .infinity) { dist[v] = nd; prev[v] = (pipe, u); file.append(v) }
            }
        }
        guard dist[b] != nil, a != b else { return nil }
        var out: [(UUID, Sommet, Sommet)] = []
        var cur = b
        while cur != a { guard let (pipe, p) = prev[cur] else { return nil }; out.append((pipe, p, cur)); cur = p }
        return out.reversed()
    }
}

// MARK: - Calcul

enum SchemaCalc {
    /// Gamme de vannes d'équilibrage (type STAD) : Kvs (m³/h).
    static let gammeTA: [(String, Double)] = [("DN 10", 1.47), ("DN 15", 2.52), ("DN 20", 5.70), ("DN 25", 8.70), ("DN 32", 14.2), ("DN 40", 19.2), ("DN 50", 33.0), ("DN 65", 85.0), ("DN 80", 120.0)]

    static func lambda(re: Double, eps: Double, d: Double) -> Double {
        if re < 2300 { return 64 / max(re, 1) }
        var l = 0.02
        for _ in 0..<40 { l = pow(-2 * log10(eps / (3.7 * d) + 2.51 / (re * l.squareRoot())), -2) }
        return l
    }

    /// Débit d'un terminal (L/h) d'après sa puissance et son écart de température.
    static func debitTerminal(_ it: SchemaItem, _ fl: FluideProps) -> Double {
        let dT = it.deltaT > 0 ? it.deltaT : 10
        return it.puissance * 3600 / (fl.rho / 1000 * fl.cp * dT)
    }

    /// Perte de charge d'un organe (kPa) au débit q (L/h).
    static func dpOrgane(_ it: SchemaItem, q: Double) -> Double {
        if let kvs = it.kvs, kvs > 0 { return pow(q / 1000 / kvs, 2) * 100 }
        return it.dp
    }

    /// Pertes d'un tronçon à un débit donné.
    static func tuyau(_ pp: SchemaPipe, debit: Double, _ s: Schema, fl: FluideProps) -> PipeResult {
        var r = PipeResult()
        guard let dn = Tubes.dn(pp.materiau, pp.dn) else { return r }
        let d = dn.di / 1000, A = Double.pi * d * d / 4, eps = Tubes.rugosite(pp.materiau)
        var rho = fl.rho, nu = fl.nu
        if s.kind == .hydraulique {
            r.debit = debit
            r.puissance = debit / 3600 * fl.rho / 1000 * fl.cp * max(pp.deltaT, 0)
            r.vMin = 0.1
            r.vMax = pp.role == .ecs || pp.role == .ef ? 2.0 : (dn.di < 21 ? 0.8 : (dn.di < 40 ? 1.0 : 1.5))
        } else {
            let fr = Fluides.frigo(s.fluide)
            let m = pp.puissance / fr.dh
            r.masse = m * 3600; r.puissance = pp.puissance
            switch pp.role {
            case .aspiration: rho = fr.rhoAsp; nu = fr.muV / rho; r.vMin = 6; r.vMax = 15
            case .refoulement: rho = fr.rhoRef; nu = fr.muV / rho; r.vMin = 8; r.vMax = 18
            default: rho = fr.rhoLiq; nu = fr.muL / rho; r.vMin = 0.4; r.vMax = 1.5
            }
            r.debit = m / rho * 3.6e6
        }
        r.vitesse = r.debit / 3.6e6 / A
        r.reynolds = r.vitesse * d / max(nu, 1e-9)
        let lam = lambda(re: r.reynolds, eps: eps, d: d)
        r.r = lam / d * rho * r.vitesse * r.vitesse / 2
        r.dpLin = r.r * pp.longueur / 1000
        r.zeta = Double(pp.coudes) * Zeta.coude + Double(pp.tesPassage) * Zeta.tePassage + Double(pp.tesDerivation) * Zeta.teDerivation + Double(pp.vannes) * Zeta.vanne + pp.zetaAutre
        r.dpSing = r.zeta * rho * r.vitesse * r.vitesse / 2 / 1000
        return r
    }

    static func compute(_ s: Schema) -> SchemaResults {
        var res = SchemaResults()
        let fl = Fluides.eau(s.fluide, t: s.temperature)
        let itemsById = Dictionary(uniqueKeysWithValues: s.items.map { ($0.id, $0) })
        let pipesById = Dictionary(uniqueKeysWithValues: s.pipes.map { ($0.id, $0) })
        var debit: [UUID: Double] = [:]               // débit des tronçons
        var debitItem: [UUID: Double] = [:]
        var sens: [UUID: Bool] = [:]

        if s.kind == .hydraulique {
            let g = Graphe(s)
            let longueurs = Dictionary(uniqueKeysWithValues: s.pipes.map { ($0.id, $0.longueur) })
            let pompes = s.items.filter { $0.kind == .pompe }
            var terminaux = s.items.filter(\.estTerminal)
            var bloques = Set<Sommet>()
            for it in s.items where it.kind == .pompe || it.estTerminal {
                for gi in groupes(it.kind).indices { bloques.insert(Sommet(item: it.id, g: gi)) }
            }
            // Recherche du cycle pompe → terminal → pompe
            func cycle(_ p: SchemaItem, _ t: SchemaItem, tGroupe: [Int]) -> (pipes: [(UUID, Bool)], items: [UUID], L: Double)? {
                guard let pOut = g.sommet(p.id, 1), let pIn = g.sommet(p.id, 0), tGroupe.count >= 2,
                      let tS = g.sommet(t.id, tGroupe[0]) else { return nil }
                let outPipes = Set(s.pipes.filter { ($0.from == p.id && $0.fromPort == 1) || ($0.to == p.id && $0.toPort == 1) }.map(\.id))
                let inPipes = Set(s.pipes.filter { ($0.from == p.id && $0.fromPort == 0) || ($0.to == p.id && $0.toPort == 0) }.map(\.id))
                var meilleur: (pipes: [(UUID, Bool)], items: [UUID], L: Double)?
                for (a, b) in [(tGroupe[0], tGroupe[1]), (tGroupe[1], tGroupe[0])] {
                    let pa = Set(s.pipes.filter { ($0.from == t.id && $0.fromPort == a) || ($0.to == t.id && $0.toPort == a) }.map(\.id))
                    let pb = Set(s.pipes.filter { ($0.from == t.id && $0.fromPort == b) || ($0.to == t.id && $0.toPort == b) }.map(\.id))
                    guard !pa.isEmpty, !pb.isEmpty else { continue }
                    var interdits = bloques.subtracting([pOut, pIn, tS])
                    guard let c1 = g.chemin(de: pOut, vers: tS, interdits: interdits, departPipes: outPipes, arriveePipes: pa, longueurs: longueurs) else { continue }
                    for e in c1 { interdits.insert(e.de); interdits.insert(e.vers) }
                    interdits.remove(tS); interdits.remove(pIn)
                    guard let c2 = g.chemin(de: tS, vers: pIn, interdits: interdits.subtracting([pOut]).union([pOut]), departPipes: pb, arriveePipes: inPipes, longueurs: longueurs) else { continue }
                    let tout = c1 + c2
                    let L = tout.reduce(0) { $0 + (longueurs[$1.pipe] ?? 0) }
                    if meilleur == nil || L < meilleur!.L {
                        let pipes = tout.map { e -> (UUID, Bool) in
                            let pp = pipesById[e.pipe]
                            let deFrom = pp.flatMap { g.sommet($0.from, $0.fromPort) } == e.de
                            return (e.pipe, deFrom)
                        }
                        var its: [UUID] = []
                        for e in tout { for v in [e.de, e.vers] where !its.contains(v.item) { its.append(v.item) } }
                        meilleur = (pipes, its, L)
                    }
                }
                return meilleur
            }
            var cycles: [(t: SchemaItem, p: SchemaItem, q: Double, pipes: [(UUID, Bool)], items: [UUID])] = []
            func affecter(_ t: SchemaItem, q: Double) {
                let grp = groupes(t.kind).first { $0.count >= 2 && $0.allSatisfy { p in s.pipes.contains { ($0.from == t.id && $0.fromPort == p) || ($0.to == t.id && $0.toPort == p) } } }
                    ?? groupes(t.kind).first { $0.count >= 2 } ?? []
                var best: (SchemaItem, (pipes: [(UUID, Bool)], items: [UUID], L: Double))?
                for p in pompes { if let c = cycle(p, t, tGroupe: Array(grp.prefix(2))), best == nil || c.L < best!.1.L { best = (p, c) } }
                if let (p, c) = best { cycles.append((t, p, q, c.pipes, c.items)) }
                else { res.alertes.append("\(t.label) : aucune boucle fermée vers une pompe (vérifier les raccordements).") }
            }
            for t in terminaux { affecter(t, q: debitTerminal(t, fl)) }
            // Découpleurs (bouteille, ballon tampon) : terminal du primaire, débit = 1,15 × secondaires
            for d in s.items where [.bouteilleMelange, .ballonTampon].contains(d.kind) {
                let qSec = cycles.filter { $0.items.contains(d.id) }.reduce(0) { $0 + $1.q }
                guard qSec > 0 else { continue }
                var dd = d; dd.puissance = 1
                let grp = groupes(d.kind)[0]
                // entrée / sortie primaire : raccords côté opposé aux secondaires (0 et 1 par convention)
                var best: (SchemaItem, (pipes: [(UUID, Bool)], items: [UUID], L: Double))?
                for p in pompes where !cycles.contains(where: { $0.p.id == p.id }) {
                    if let c = cycle(p, dd, tGroupe: [grp[0], grp[1]]), best == nil || c.L < best!.1.L { best = (p, c) }
                }
                if let (p, c) = best { cycles.append((d, p, qSec * 1.15, c.pipes, c.items)); terminaux.append(d) }
            }
            // Deux cas de fonctionnement : chauffage, et production ECS prioritaire (vanne de priorité) : jamais simultanés.
            func prioritaire(_ items: [UUID]) -> Bool {
                items.contains { id in itemsById[id].map { $0.kind == .vanne2VMot && Assistant.norm($0.label).contains("priorit") } ?? false }
            }
            var dA: [UUID: Double] = [:], dP: [UUID: Double] = [:], iA: [UUID: Double] = [:], iP: [UUID: Double] = [:]
            for c in cycles {
                let p = prioritaire(c.items)
                for (pid, dir) in c.pipes { if p { dP[pid, default: 0] += c.q } else { dA[pid, default: 0] += c.q }; sens[pid] = dir }
                for iid in c.items { if p { iP[iid, default: 0] += c.q } else { iA[iid, default: 0] += c.q } }
            }
            for k in Set(dA.keys).union(dP.keys) { debit[k] = max(dA[k] ?? 0, dP[k] ?? 0) }
            for k in Set(iA.keys).union(iP.keys) { debitItem[k] = max(iA[k] ?? 0, iP[k] ?? 0) }
            // Pertes de chaque tronçon
            for pp in s.pipes where pp.role != .signal {
                let q = debit[pp.id] ?? (pp.debitManuel > 0 ? pp.debitManuel : (pp.puissance > 0 && pp.deltaT > 0 ? pp.puissance * 3600 / (fl.rho / 1000 * fl.cp * pp.deltaT) : 0))
                var r = tuyau(pp, debit: q, s, fl: fl)
                r.sens = sens[pp.id]
                res.pipes[pp.id] = r
            }
            // Chemins
            for c in cycles {
                guard c.p.kind == .pompe else { continue }
                var ch = Chemin(terminal: c.t, pompe: c.p, debit: c.q, pipes: c.pipes.map(\.0), items: c.items)
                for (pid, _) in c.pipes {
                    ch.longueur += pipesById[pid]?.longueur ?? 0; ch.coudes += pipesById[pid]?.coudes ?? 0
                    ch.dpTuyaux += res.pipes[pid]?.dpTuyau ?? 0
                }
                for iid in c.items {
                    guard let it = itemsById[iid], it.kind != .pompe else { continue }
                    let q = it.id == c.t.id ? c.q : (debitItem[iid] ?? c.q)
                    if it.kind == .vanneTA { ch.ta = it; ch.dpOrganes += dpOrgane(it, q: q) } else { ch.dpOrganes += dpOrgane(it, q: q) }
                }
                res.chemins.append(ch)
            }
            // Pompes, indice, vannes d'équilibrage
            let estPrio: (Chemin) -> Bool = { c in c.items.contains { id in itemsById[id].map { $0.kind == .vanne2VMot && Assistant.norm($0.label).contains("priorit") } ?? false } }
            for p in pompes { for cas in [false, true] {
                let cs = res.chemins.filter { $0.pompe.id == p.id && estPrio($0) == cas }
                guard let ind = cs.max(by: { $0.dpTotal < $1.dpTotal }) else { continue }
                let q = cs.reduce(0) { $0 + $1.debit }
                var pv = p; if cas { pv.label += " (ECS prioritaire)" } else if res.chemins.contains(where: { $0.pompe.id == p.id && estPrio($0) }) { pv.label += " (chauffage)" }
                res.pompes.append(PompeResult(pompe: pv, debit: q, hmt: ind.dpTotal * 1000 / (fl.rho * 9.81), dp: ind.dpTotal, indice: ind.terminal.label))
                for k in res.chemins.indices where res.chemins[k].pompe.id == p.id && estPrio(res.chemins[k]) == cas {
                    res.chemins[k].ecart = ind.dpTotal - res.chemins[k].dpTotal
                    if let ta = res.chemins[k].ta {
                        let q = res.chemins[k].debit
                        let dpOuvert = dpOrgane(ta, q: q)
                        let dpVoulu = max(3, dpOuvert + res.chemins[k].ecart)
                        let kv = q / 1000 / (dpVoulu / 100).squareRoot()
                        res.chemins[k].kvReglage = kv
                    }
                }
            } }
            if let top = res.pompes.max(by: { $0.hmt < $1.hmt }) { res.hmt = top.hmt; res.dpIndice = top.dp; res.debitPompe = top.debit }
            // Une seule vanne d'équilibrage par chemin indice : ΔP mini 3 kPa (mesure) → la branche indice sert de référence
            var vusTA = Set<UUID>()
            for ch in res.chemins {
                guard let ta = ch.ta, !vusTA.contains(ta.id), let kv = ch.kvReglage else { continue }
                vusTA.insert(ta.id)
                let modele = gammeTA.first { $0.1 >= kv * 1.1 } ?? gammeTA.last!
                res.ta.append(TAResult(item: ta, debit: ch.debit, kvNecessaire: kv, modele: modele.0, kvs: modele.1,
                                       ouverture: min(100, kv / modele.1 * 100), dpVanne: pow(ch.debit / 1000 / kv, 2) * 100))
            }
            // Organes
            for it in s.items where it.kind != .noeud && it.kind != .pompe {
                guard let q = debitItem[it.id], q > 0 else { continue }
                let dp = dpOrgane(it, q: q)
                if dp > 0 { res.equip.append((it, q, dp)) }
            }
        } else {
            for pp in s.pipes where pp.role != .signal { res.pipes[pp.id] = tuyau(pp, debit: 0, s, fl: fl) }
            res.dpIndice = s.pipes.filter { $0.indice }.reduce(0) { $0 + (res.pipes[$1.id]?.dpTuyau ?? 0) }
        }
        for pp in s.pipes where pp.role != .signal {
            if let r = res.pipes[pp.id], r.debit > 0, !r.ok {
                res.alertes.append("\(pp.label) : vitesse \(Fmt.n(r.vitesse, 2)) m/s hors de la plage \(Fmt.n(r.vMin, 1)) à \(Fmt.n(r.vMax, 1)) m/s (\(r.vitesse > r.vMax ? "tube trop petit : bruit, érosion" : "tube trop gros"))")
            }
        }
        return res
    }

    /// Libellé « de → à » d'un tronçon.
    static func deA(_ pp: SchemaPipe, _ s: Schema, _ r: PipeResult?) -> String {
        func nom(_ id: UUID) -> String {
            guard let it = s.item(id) else { return "?" }
            return it.kind == .noeud ? "piquage" : (it.label.isEmpty ? it.kind.nom.lowercased() : it.label)
        }
        let a = nom(pp.from), b = nom(pp.to)
        return r?.sens == false ? "\(b) → \(a)" : "\(a) → \(b)"
    }

    /// Tableaux de résultats (écran et note), présentés comme un relevé de chantier.
    static func tables(_ s: Schema, _ r: SchemaResults) -> [ResultTable] {
        let hydro = s.kind == .hydraulique
        var rows: [[String]] = []
        for pp in s.pipes where pp.role != .signal {
            guard let x = r.pipes[pp.id] else { continue }
            rows.append([pp.label, [.retour, .egRetour, .aspiration].contains(pp.role) ? "Retour" : ([.aller, .egAller, .refoulement].contains(pp.role) ? "Aller" : pp.role.rawValue),
                         deA(pp, s, x), pp.dn, Fmt.n(pp.longueur, 1), "\(pp.coudes)", "\(pp.tesPassage)", "\(pp.tesDerivation)",
                         hydro ? Fmt.n(x.debit / 1000, 2) : Fmt.n(x.masse, 0), Fmt.n(x.vitesse, 2) + (x.ok ? "" : " ⚠"), Fmt.n(x.r, 0),
                         Fmt.n(x.dpLin, 2), Fmt.n(x.zeta, 1), Fmt.n(x.dpSing, 2), Fmt.n(x.dpTuyau, 2)])
        }
        var t = [ResultTable(title: "Tronçons", headers: ["Repère", "Circuit", "De → à", "DN", "L (m)", "Coudes", "Tés passage", "Tés dériv.",
                                                          hydro ? "Débit (m³/h)" : "Débit (kg/h)", "v (m/s)", "R (Pa/m)", "ΔP lin. (kPa)", "Σζ", "ΔP sing. (kPa)", "ΔP (kPa)"], rows: rows)]
        if !r.chemins.isEmpty {
            let indices = Set(r.pompes.map(\.indice))
            t.append(ResultTable(title: "Chemins par terminal (le plus défavorable fixe la HMT)",
                                 headers: ["Terminal", "Pompe", "Débit (m³/h)", "Tronçons parcourus", "L (m)", "Coudes", "ΔP tuyaux", "ΔP organes", "ΔP total (kPa)", "À dissiper (kPa)", "Kv de réglage"],
                                 rows: r.chemins.map { c in
                                     let tr = c.pipes.compactMap { id in s.pipes.first { $0.id == id }?.label }.joined(separator: "+")
                                     return [c.terminal.label + (indices.contains(c.terminal.label) ? " ★" : ""), c.pompe.label, Fmt.n(c.debit / 1000, 2), tr, Fmt.n(c.longueur, 1), "\(c.coudes)",
                                             Fmt.n(c.dpTuyaux, 2), Fmt.n(c.dpOrganes, 2), Fmt.n(c.dpTotal, 2), Fmt.n(c.ecart, 2), c.kvReglage.map { Fmt.n($0, 2) } ?? "—"]
                                 }))
        }
        if !r.pompes.isEmpty {
            t.append(ResultTable(title: "Pompes", headers: ["Repère", "Débit (m³/h)", "HMT (mCE)", "ΔP (kPa)", "Chemin indice"],
                                 rows: r.pompes.map { [$0.pompe.label, Fmt.n($0.debit / 1000, 2), Fmt.n($0.hmt, 2), Fmt.n($0.dp, 1), $0.indice] }))
        }
        if !r.equip.isEmpty {
            t.append(ResultTable(title: "Organes et équipements", headers: ["Repère", "Organe", "Débit (m³/h)", "ΔP (kPa)", "Base"],
                                 rows: r.equip.map { e in [e.item.label, e.item.kind.nom, Fmt.n(e.debit / 1000, 2), Fmt.n(e.dp, 2), e.item.kvs != nil ? "Kvs \(Fmt.n(e.item.kvs ?? 0, 2))" : "ΔP saisie"] }))
        }
        if !r.ta.isEmpty {
            t.append(ResultTable(title: "Vannes d'équilibrage", headers: ["Repère", "Débit (m³/h)", "Kv de réglage", "Taille proposée", "Kvs", "Ouverture ≈"],
                                 rows: r.ta.map { [$0.item.label, Fmt.n($0.debit / 1000, 2), Fmt.n($0.kvNecessaire, 2), $0.modele, Fmt.n($0.kvs, 2), Fmt.pct($0.ouverture, 0)] }))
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
                      "Méthode : débits des terminaux d'après puissance et écart de température, cumulés sur chaque tronçon ; HMT = chemin le plus défavorable ; réglage des vannes d'équilibrage par écart au chemin indice"]
    let limits = ["Coefficients ζ moyens : pour un calcul fin des tés soudés et des coudes à grand rayon, reprendre Idelchik ou Crane TP-41",
                  "Organes : perte saisie, ou calculée par le Kvs au débit qui les traverse ; batteries et équipements à recouper avec les données constructeur",
                  "Froid : propriétés des fluides approchées (évaporation 0 °C, condensation 40 °C)"]
    var fields: [Field] { [] }

    func compute(_ i: Inputs) -> CalcResult {
        let r = SchemaCalc.compute(schema)
        var c = CalcResult()
        if schema.kind == .hydraulique {
            c.keyResults = [KeyResult(label: "HMT de la pompe la plus sollicitée", value: Fmt.n(r.hmt, 2), unit: "mCE", highlight: true),
                            KeyResult(label: "Débit de cette pompe", value: Fmt.n(r.debitPompe / 1000, 2), unit: "m³/h"),
                            KeyResult(label: "Perte du chemin indice", value: Fmt.n(r.dpIndice, 1), unit: "kPa"),
                            KeyResult(label: "Fluide", value: Fluides.hydrauliques.first { $0.id == schema.fluide }?.nom ?? schema.fluide, unit: "à \(Fmt.n(schema.temperature, 0)) °C")]
        } else {
            c.keyResults = [KeyResult(label: "Pertes de charge des lignes", value: Fmt.n(r.dpIndice, 1), unit: "kPa", highlight: true),
                            KeyResult(label: "Fluide frigorigène", value: Fluides.frigorigenes.first { $0.id == schema.fluide }?.nom ?? schema.fluide)]
        }
        c.checks = schema.pipes.filter { $0.role != .signal }.compactMap { pp in
            guard let x = r.pipes[pp.id], x.debit > 0 else { return nil }
            return Check(label: "Vitesse \(pp.label) (\(SchemaCalc.deA(pp, schema, x)))", computed: Fmt.u(x.vitesse, "m/s", 2),
                         limit: "\(Fmt.n(x.vMin, 1)) à \(Fmt.n(x.vMax, 1)) m/s", status: x.ok ? .ok : .warning)
        }
        c.figures = [SchemaRenderer.figure(schema, results: r.pipes)]
        c.tables = SchemaCalc.tables(schema, r)
        c.notes = r.alertes
        return c
    }
}
