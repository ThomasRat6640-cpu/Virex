import Foundation

/// Génère un P&ID à partir d'une description en français (assistant local, sans connexion).
enum SchemaGenerator {

    struct Comprehension {
        var frigo = false
        var production: SymbolKind? = nil        // chaudière ou PAC
        var radiateurs = 0
        var planchers = 0
        var v3vPartout = false
        var ecs = false
        var solaire = false
        var bouteille = false
        var echangeur = false
        var puissance = 20.0                     // kW
        var surfaceSolaire = 4.6                 // m²
        var appointElectrique = false
        var collectif = false
        var lignes: [String] = []                // ce qui a été compris
    }

    // MARK: Analyse du texte

    static func analyser(_ texte: String) -> Comprehension {
        let t = Assistant.norm(texte)
        var c = Comprehension()
        func has(_ k: String...) -> Bool { k.contains { t.contains($0) } }
        func nombreAvant(_ mots: [String]) -> Int? {
            let w = t.split(separator: " ").map { String($0).trimmingCharacters(in: CharacterSet(charactersIn: ".,;:!?()")) }
            let chiffres = ["un": 1, "une": 1, "deux": 2, "trois": 3, "quatre": 4, "cinq": 5, "six": 6]
            for (k, mot) in w.enumerated() where mots.contains(where: { mot.hasPrefix($0) }) {
                for j in stride(from: k - 1, through: max(0, k - 3), by: -1) {
                    if let n = Int(w[j]) { return n }
                    if let n = chiffres[w[j]] { return n }
                }
            }
            return nil
        }
        func valeurAvant(_ unite: [String]) -> Double? {
            let w = t.replacingOccurrences(of: ",", with: ".").split(separator: " ").map { String($0).trimmingCharacters(in: CharacterSet(charactersIn: ".;:!?()")) }
            for (k, mot) in w.enumerated() {
                for u in unite {
                    if mot == u, k > 0, let v = Double(w[k - 1]) { return v }
                    if mot.hasSuffix(u), let v = Double(mot.dropLast(u.count)) { return v }
                }
            }
            return nil
        }
        if has("chambre froide", "frigo", "frigorifique", "compresseur", "evaporateur", "condenseur", "detendeur", "r32", "r410", "r134", "r290", "groupe froid") {
            c.frigo = true
            c.puissance = valeurAvant(["kw"]) ?? 5
            c.lignes = ["Circuit frigorifique : compresseur, séparateur d'huile, condenseur, réservoir, déshydrateur, voyant, électrovanne, détendeur, évaporateur",
                        "Sécurités : pressostats HP et BP", "Puissance frigorifique : \(Fmt.n(c.puissance, 1)) kW"]
            return c
        }
        if has("pompe a chaleur", "pac ", " pac", "pac,", "thermodynamique") || t.hasPrefix("pac") { c.production = .pac }
        if has("chaudiere", "gaz", "fioul", "granule", "bois") { c.production = .chaudiere }
        c.solaire = has("solaire", "capteur")
        c.ecs = c.solaire || has("ballon", "ecs", "eau chaude sanitaire", "chauffe eau", "chauffe-eau", "preparateur", "sanitaire")
        c.collectif = has("collectif", "immeuble", "logements")
        let nbCircuits = nombreAvant(["circuit"])
        let nRad = nombreAvant(["radiateur"]), nPC = nombreAvant(["plancher"])
        if has("radiateur") { c.radiateurs = nRad ?? 1 }
        if has("plancher") { c.planchers = nPC ?? 1 }
        if let n = nbCircuits, c.radiateurs + c.planchers == 0 { c.radiateurs = n }
        if let n = nbCircuits, c.radiateurs + c.planchers == 1, n > 1 {
            if c.planchers == 1 { c.planchers = n } else { c.radiateurs = n }
        }
        c.radiateurs = min(c.radiateurs, 5); c.planchers = min(c.planchers, 5)
        if c.production == nil && (c.radiateurs + c.planchers > 0) { c.production = .chaudiere }
        if c.production == nil && c.ecs && !c.solaire { c.production = .chaudiere }
        c.appointElectrique = c.production == nil && c.ecs
        c.v3vPartout = has("vanne 3 voies", "v3v", "vanne trois voies", "melange")
        c.bouteille = has("bouteille", "decouplage") || (c.production == .pac && c.radiateurs + c.planchers > 1)
        c.echangeur = has("echangeur")
        if let p = valeurAvant(["kw"]) { c.puissance = p }
        if let a = valeurAvant(["m2", "m²"]) { c.surfaceSolaire = a }

        if let p = c.production { c.lignes.append("Production : \(p.nom.lowercased()) de \(Fmt.n(c.puissance, 0)) kW, avec soupape, vase d'expansion, filtre et vannes d'isolement") }
        if c.bouteille { c.lignes.append("Bouteille de découplage entre la production et les circuits") }
        if c.echangeur { c.lignes.append("Échangeur à plaques de séparation") }
        if c.radiateurs > 0 { c.lignes.append("\(c.radiateurs) circuit\(c.radiateurs > 1 ? "s" : "") radiateurs\(c.v3vPartout ? " avec vanne 3 voies" : " directs") : circulateur, clapet, vanne d'équilibrage TA") }
        if c.planchers > 0 { c.lignes.append("\(c.planchers) circuit\(c.planchers > 1 ? "s" : "") plancher chauffant avec vanne 3 voies motorisée, sonde de départ, vanne TA") }
        if c.ecs { c.lignes.append("Ballon d'eau chaude sanitaire : groupe de sécurité sur l'eau froide, mitigeur thermostatique (vanne 3 voies) pour limiter la température distribuée") }
        if c.solaire { c.lignes.append("Boucle solaire de \(Fmt.n(c.surfaceSolaire, 1)) m² : circulateur, clapet, débitmètre, vase, soupape, purgeur, sondes capteur et ballon, régulateur différentiel") }
        if c.appointElectrique { c.lignes.append("Appoint électrique dans le ballon") }
        if c.lignes.isEmpty { c.lignes.append("Aucun équipement reconnu : circuit de chauffage par défaut") ; c.production = .chaudiere; c.radiateurs = 1 }
        return c
    }

    // MARK: Construction

    private struct B {
        var s: Schema
        mutating func add(_ k: SymbolKind, _ x: Double, _ y: Double, rot: Int = 0, label: String? = nil, dp: Double? = nil) -> UUID {
            let it = SchemaItem(kind: k, x: x, y: y, rotation: rot, label: label ?? s.nextLabel(k), dp: dp ?? k.dpDefaut, kvs: k.kvsDefaut)
            s.items.append(it); return it.id
        }
        @discardableResult
        mutating func pipe(_ a: UUID, _ pa: Int, _ b: UUID, _ pb: Int, _ role: PipeRole, P: Double = 0, dT: Double = 10, indice: Bool = false, bendX: Double? = nil) -> UUID {
            var pp = SchemaPipe(from: a, fromPort: pa, to: b, toPort: pb, label: role == .signal ? "" : s.nextPipeLabel(), role: role)
            pp.puissance = P; pp.deltaT = dT; pp.indice = indice; pp.bendX = bendX
            let pts = SchemaGeo.route(s, pp)
            var len: CGFloat = 0
            for k in 0..<max(0, pts.count - 1) { len += hypot(pts[k + 1].x - pts[k].x, pts[k + 1].y - pts[k].y) }
            pp.longueur = max(0.5, (Double(len) / 30 * 2).rounded() / 2)
            pp.coudes = max(0, pts.count - 2)
            s.pipes.append(pp); return pp.id
        }
    }

    static func generer(_ texte: String, nom: String? = nil) -> (Schema, Comprehension) {
        let c = analyser(texte)
        var b = B(s: Schema(name: nom ?? "Schéma — " + String(texte.prefix(40))))
        if c.frigo {
            b.s.kind = .frigorifique; b.s.fluide = Assistant.norm(texte).contains("r410") ? "r410a" : (Assistant.norm(texte).contains("r134") ? "r134a" : (Assistant.norm(texte).contains("r290") ? "r290" : "r32"))
            frigo(&b, c)
        } else {
            hydraulique(&b, c)
        }
        autoDN(&b.s)
        return (b.s, c)
    }

    private static func hydraulique(_ b: inout B, _ c: Comprehension) {
        let yA = 220.0, yR = 120.0
        let circuits: [(SymbolKind, Bool)] = Array(repeating: (.radiateur, c.v3vPartout), count: c.radiateurs) + Array(repeating: (.plancher, true), count: c.planchers)
        let nCirc = circuits.count + (c.ecs && c.production != nil ? 1 : 0)
        let pCirc = nCirc > 0 ? c.puissance / Double(nCirc) : c.puissance
        var hubA: UUID? = nil, hubR: UUID? = nil
        var portA = 0, portR = 0
        var x0 = 300.0
        var regulateurs: [UUID] = []
        if let prod = c.production {
            let P = b.add(prod, 60, 330)
            let nSS = b.add(.noeud, 130, yA); _ = b.add(.soupape, 130, yA + 20, label: "SS1")
            b.pipe(P, 1, nSS, 0, .aller, P: c.puissance, dT: 15, indice: true)
            let va = b.add(.vanne, 180, yA); b.pipe(nSS, 0, va, 0, .aller, P: c.puissance, dT: 15, indice: true)
            let nR = b.add(.noeud, 130, yR); _ = b.add(.vase, 130, yR + 22)
            let vr = b.add(.vanne, 180, yR)
            let fi = b.add(.filtre, 240, yR, rot: 180)
            b.pipe(vr, 0, nR, 0, .retour, P: c.puissance, dT: 15, indice: true)
            b.pipe(nR, 0, P, 0, .retour, P: c.puissance, dT: 15, indice: true)
            b.pipe(fi, 1, vr, 1, .retour, P: c.puissance, dT: 15, indice: true)
            if c.bouteille || c.echangeur {
                let pp = b.add(.pompe, 250, yA); b.pipe(va, 1, pp, 0, .aller, P: c.puissance, dT: 15, indice: true)
                let k: SymbolKind = c.echangeur ? .echangeur : .bouteilleMelange
                let bd = b.add(k, 340, 170)
                b.pipe(pp, 1, bd, 0, .aller, P: c.puissance, dT: 15, indice: true)
                b.pipe(bd, 1, fi, 0, .retour, P: c.puissance, dT: 15, indice: true)
                hubA = bd; portA = 2; hubR = bd; portR = 3; x0 = 430
            } else {
                hubA = va; portA = 1; hubR = fi; portR = 0; x0 = 290
            }
        }
        // Régulateur et sonde extérieure
        let rg = b.add(.regulateur, x0 + 60, 620, label: "RG1")
        regulateurs.append(rg)
        if circuits.count > 0 { let se = b.add(.sonde, x0 - 40, 650, label: "S ext"); b.pipe(se, 0, rg, 1, .signal) }
        var prevA = hubA, prevAPort = portA, prevR = hubR, prevRPort = portR
        // Circuits de chauffage
        for (k, circ) in circuits.enumerated() {
            let cx = x0 + Double(k) * 230
            let dT: Double = circ.0 == .plancher ? 5 : 15
            let nA = b.add(.noeud, cx, yA), nRk = b.add(.noeud, cx + 50, yR)
            if let pa = prevA { b.pipe(pa, prevAPort, nA, 0, .aller, P: pCirc * Double(circuits.count - k), dT: 15, indice: true) }
            if let pr = prevR { b.pipe(nRk, 0, pr, prevRPort, .retour, P: pCirc * Double(circuits.count - k), dT: 15, indice: true) }
            prevA = nA; prevAPort = 0; prevR = nRk; prevRPort = 0
            let ind = k == circuits.count - 1
            var bas = nA, basPort = 0
            var v3v: UUID? = nil
            if circ.1 {
                let v = b.add(.vanne3V, cx, yA + 70, rot: 90); b.pipe(bas, basPort, v, 0, .aller, P: pCirc, dT: dT, indice: ind); bas = v; basPort = 1; v3v = v
                b.pipe(rg, 0, v, 2, .signal)
            }
            let pmp = b.add(.pompe, cx, yA + 140, rot: 90); b.pipe(bas, basPort, pmp, 0, .aller, P: pCirc, dT: dT, indice: ind)
            let cl = b.add(.clapet, cx, yA + 200, rot: 90); b.pipe(pmp, 1, cl, 0, .aller, P: pCirc, dT: dT, indice: ind)
            let ns = b.add(.noeud, cx, yA + 240)
            b.pipe(cl, 1, ns, 0, .aller, P: pCirc, dT: dT, indice: ind)
            if circ.1 { let sd = b.add(.sonde, cx - 30, yA + 256); b.pipe(ns, 0, sd, 0, .aller, P: 0, dT: dT); b.pipe(sd, 0, rg, 3, .signal) }
            let em = b.add(circ.0, cx + 25, yA + 300)
            b.pipe(ns, 0, em, 0, .aller, P: pCirc, dT: dT, indice: ind)
            let ta = b.add(.vanneTA, cx + 50, yA + 180, rot: 270)
            b.pipe(em, 1, ta, 0, .retour, P: pCirc, dT: dT, indice: ind)
            let nb = b.add(.noeud, cx + 50, yA + 70)
            b.pipe(ta, 1, nb, 0, .retour, P: pCirc, dT: dT, indice: ind)
            b.pipe(nb, 0, nRk, 0, .retour, P: pCirc, dT: dT, indice: ind)
            if let v = v3v { b.pipe(nb, 0, v, 2, .retour, P: pCirc * 0.3, dT: dT) }
        }
        // Purgeur en bout de collecteur aller
        if circuits.count > 0, let pa = prevA {
            let pu = b.add(.purgeur, (b.s.item(pa)?.x ?? x0) + 40, yA + 22)
            b.pipe(pa, 0, pu, 0, .aller, P: 0)
        }
        // Eau chaude sanitaire
        guard c.ecs else { return }
        let cx = x0 + Double(circuits.count) * 230 + (circuits.isEmpty ? 0 : 20) + (c.solaire ? 330 : 0)
        let bx = cx + 70, by = 470.0
        let bal = b.add(.ballon, bx, by)
        if c.production != nil, let pa = prevA, let pr = prevR {
            let nA = b.add(.noeud, cx, yA), nRk = b.add(.noeud, cx + 40, yR)
            b.pipe(pa, prevAPort, nA, 0, .aller, P: pCirc, dT: 15, indice: circuits.isEmpty)
            b.pipe(nRk, 0, pr, prevRPort, .retour, P: pCirc, dT: 15, indice: circuits.isEmpty)
            let pc = b.add(.pompe, cx, yA + 90, rot: 90, label: "P ECS"); b.pipe(nA, 0, pc, 0, .aller, P: pCirc, dT: 15, indice: circuits.isEmpty)
            let cl = b.add(.clapet, cx, yA + 150, rot: 90); b.pipe(pc, 1, cl, 0, .aller, P: pCirc, dT: 15, indice: circuits.isEmpty)
            b.pipe(cl, 1, bal, 0, .aller, P: pCirc, dT: 15, indice: circuits.isEmpty)
            b.pipe(bal, 1, nRk, 0, .retour, P: pCirc, dT: 15, indice: circuits.isEmpty, bendX: cx + 40)
        }
        // Côté sanitaire
        let ef = b.add(.eauFroide, bx + 70, by - 150)
        let gs = b.add(.groupeSecu, bx + 130, by - 150, rot: 180)
        b.pipe(ef, 0, gs, 1, .ef, P: 0)
        let nef = b.add(.noeud, bx + 190, by - 150)
        b.pipe(gs, 0, nef, 0, .ef, P: 0)
        b.pipe(nef, 0, bal, 3, .ef, P: 0)
        let mt = b.add(.mitigeur, bx + 190, by + 60)
        b.pipe(bal, 2, mt, 0, .ecs, P: 0)
        b.pipe(nef, 0, mt, 2, .ef, P: 0)
        let pu = b.add(.puisage, bx + 270, by + 60)
        b.pipe(mt, 1, pu, 0, .ecs, P: 0)
        let sb = b.add(.sonde, bx + 48, by - 4, label: "S ballon")
        b.pipe(bal, 6, sb, 0, .ecs, P: 0)
        // Boucle solaire
        if c.solaire {
            let Ps = c.surfaceSolaire * 0.5
            let ys = by - 32
            let ps = b.add(.pompe, bx - 100, ys, rot: 180, label: "P sol")
            b.pipe(bal, 5, ps, 0, .retour, P: Ps, dT: 10, indice: false)
            let cl = b.add(.clapet, bx - 155, ys, rot: 180); b.pipe(ps, 1, cl, 0, .retour, P: Ps, dT: 10)
            let dm = b.add(.debitmetre, bx - 210, ys, rot: 180); b.pipe(cl, 1, dm, 0, .retour, P: Ps, dT: 10)
            let nv = b.add(.noeud, bx - 255, ys); _ = b.add(.vase, bx - 255, ys + 22, label: "VE sol")
            b.pipe(dm, 1, nv, 0, .retour, P: Ps, dT: 10)
            let nsv = b.add(.noeud, bx - 295, ys); _ = b.add(.soupape, bx - 295, ys + 20, label: "SS sol")
            b.pipe(nv, 0, nsv, 0, .retour, P: Ps, dT: 10)
            let cs = b.add(.capteurSolaire, bx - 300, by + 180, label: "Capteurs \(Fmt.n(c.surfaceSolaire, 1)) m²")
            b.pipe(nsv, 0, cs, 0, .retour, P: Ps, dT: 10)
            let np = b.add(.noeud, bx - 160, by + 202); _ = b.add(.purgeur, bx - 160, by + 224, label: "PA sol")
            b.pipe(cs, 1, np, 0, .aller, P: Ps, dT: 10)
            b.pipe(np, 0, bal, 4, .aller, P: Ps, dT: 10)
            let s1 = b.add(.sonde, bx - 245, by + 210, label: "S1 capteur")
            let rs = b.add(.regulateur, bx - 150, by - 110, label: "RG sol")
            b.pipe(s1, 0, rs, 3, .signal)
            b.pipe(sb, 0, rs, 2, .signal)
            b.pipe(rs, 1, ps, 1, .signal)
            if c.production == nil { b.s.items.removeAll { $0.id == rg } ; b.s.pipes.removeAll { $0.from == rg || $0.to == rg } }
        } else if c.production == nil {
            b.s.items.removeAll { $0.id == rg }; b.s.pipes.removeAll { $0.from == rg || $0.to == rg }
        }
    }

    private static func frigo(_ b: inout B, _ c: Comprehension) {
        let P = c.puissance
        let cp = b.add(.compresseur, 120, 300)
        let n1 = b.add(.noeud, 170, 300); _ = b.add(.pressostat, 170, 316, label: "HP")
        b.pipe(cp, 1, n1, 0, .refoulement, P: P, indice: true)
        let sh = b.add(.separateurHuile, 240, 300); b.pipe(n1, 0, sh, 0, .refoulement, P: P, indice: true)
        let cd = b.add(.condenseur, 360, 260); b.pipe(sh, 1, cd, 0, .refoulement, P: P, indice: true)
        let rl = b.add(.reservoirLiquide, 330, 140, rot: 180); b.pipe(cd, 1, rl, 0, .liquide, P: P, indice: true)
        let fd = b.add(.deshydrateur, 255, 140, rot: 180); b.pipe(rl, 1, fd, 0, .liquide, P: P, indice: true)
        let vl = b.add(.voyant, 205, 140, rot: 180); b.pipe(fd, 1, vl, 0, .liquide, P: P, indice: true)
        let ev = b.add(.electrovanne, 155, 140, rot: 180); b.pipe(vl, 1, ev, 0, .liquide, P: P, indice: true)
        let dt = b.add(.detendeurFrigo, 105, 140, rot: 180); b.pipe(ev, 1, dt, 0, .liquide, P: P, indice: true)
        let evap = b.add(.evaporateur, 0, 220); b.pipe(dt, 1, evap, 3, .liquide, P: P, indice: true)
        let n2 = b.add(.noeud, 60, 300); _ = b.add(.pressostat, 60, 316, label: "BP")
        b.pipe(evap, 2, n2, 0, .aspiration, P: P, indice: true)
        b.pipe(n2, 0, cp, 0, .aspiration, P: P, indice: true)
        let sd = b.add(.sonde, 30, 260, label: "S surchauffe"); b.pipe(n2, 0, sd, 0, .aspiration, P: 0)
    }

    /// Choix automatique du diamètre de chaque tronçon.
    static func autoDN(_ s: inout Schema) {
        for k in s.pipes.indices where s.pipes[k].role != .signal {
            let hydro = s.kind == .hydraulique
            let mat = hydro ? (s.pipes[k].puissance > 60 ? "acier" : "cuivre") : "cuivre"
            s.pipes[k].materiau = mat
            guard let liste = Tubes.liste[mat] else { continue }
            var choix = liste.last?.nom ?? s.pipes[k].dn
            for t in liste {
                var test = s; test.pipes[k].dn = t.nom; test.pipes[k].materiau = mat
                if let r = SchemaCalc.compute(test).pipes[test.pipes[k].id] {
                    let cible = hydro ? r.vMax : (r.vMin + r.vMax) / 2
                    if r.vitesse <= cible { choix = t.nom; break }
                }
            }
            s.pipes[k].dn = choix
        }
    }
}
