import Foundation

/// Assistant P&ID : comprend la description d'une installation (vocabulaire de chauffagiste) et dessine le schéma
/// en appliquant la doctrine de Thomas (boucles fermées, découplage, panoplies, accessoires d'exploitation).
enum SchemaGenerator {

    // MARK: - Compréhension

    enum Production: String { case chaudiere = "chaudière", pac = "pompe à chaleur", reseau = "réseau de chaleur (échangeur)", groupeFroid = "groupe froid" }

    struct Emetteur { var nom: String; var kW: Double }

    struct Comprehension {
        var frigo = false
        var production: Production? = nil
        var combustible = ""
        var puissance: Double? = nil                 // kW
        var radiateurs: [Emetteur] = []
        var planchers: [Emetteur] = []               // un par circuit
        var batteries: [Emetteur] = []
        var etages = 1
        var v3v = false
        var decouplage: SymbolKind? = nil            // bouteille ou ballon tampon
        var echangeur = false
        var ecs = false
        var ballonL: Double = 200
        var bouclageECS = false
        var solaire = false
        var surfaceSolaire = 4.6
        var regimeDepart = 70.0, regimeRetour = 55.0
        var lignes: [String] = []                    // ce qui a été compris
        var hypotheses: [String] = []                // ce que l'assistant a choisi faute d'information
        var questions: [String] = []                 // ce qu'il faudrait préciser
    }

    private static let chiffres: [String: Int] = ["un": 1, "une": 1, "deux": 2, "trois": 3, "quatre": 4, "cinq": 5, "six": 6, "sept": 7, "huit": 8, "neuf": 9, "dix": 10, "douze": 12]
    private static let pieces = ["sejour", "salon", "salle a manger", "cuisine", "chambre", "ch", "sdb", "salle de bain", "salle d eau", "wc", "bureau", "entree", "couloir", "palier", "dressing", "buanderie", "cellier", "garage", "veranda", "mezzanine", "atelier"]

    static func analyser(_ texte: String) -> Comprehension {
        let t = Assistant.norm(texte).replacingOccurrences(of: ",", with: " , ").replacingOccurrences(of: ";", with: " ; ")
        let w = t.split(separator: " ").map { String($0).trimmingCharacters(in: CharacterSet(charactersIn: ".:!?()")) }.filter { !$0.isEmpty }
        var c = Comprehension()
        func has(_ k: String...) -> Bool { k.contains { t.contains($0) } }
        func nombre(_ s: String) -> Double? { Double(s.replacingOccurrences(of: ",", with: ".")) ?? chiffres[s].map(Double.init) }
        func nombreAvant(_ mots: [String]) -> Int? {
            for (k, mot) in w.enumerated() where mots.contains(where: { mot.hasPrefix($0) }) {
                for j in stride(from: k - 1, through: max(0, k - 3), by: -1) { if let n = nombre(w[j]) { return Int(n) } }
            }
            return nil
        }
        func valeur(_ unites: [String]) -> Double? {
            for (k, mot) in w.enumerated() {
                for u in unites {
                    if mot == u, k > 0, let v = Double(w[k - 1].replacingOccurrences(of: ",", with: ".")) { return v }
                    if mot.hasSuffix(u), let v = Double(mot.dropLast(u.count)) { return v }
                }
            }
            return nil
        }

        // Frigorifique (détente directe)
        if has("chambre froide", "frigorifique", "detente directe", "compresseur", "r32", "r410", "r134", "r290", "r744") && !has("eau glacee") {
            c.frigo = true
            c.puissance = valeur(["kw"]) ?? 5
            c.lignes = ["Circuit frigorifique de \(Fmt.n(c.puissance ?? 5, 1)) kW : compresseur, pressostat HP, séparateur d'huile, condenseur, réservoir, déshydrateur, voyant, électrovanne, détendeur, évaporateur, pressostat BP, sonde de surchauffe"]
            return c
        }
        // Production
        if has("groupe froid", "eau glacee", "refroidisseur", "batterie froide") { c.production = .groupeFroid; c.regimeDepart = 7; c.regimeRetour = 12 }
        else if has("pompe a chaleur", "pac", "aerothermie", "geothermie") { c.production = .pac; c.regimeDepart = 45; c.regimeRetour = 38 }
        else if has("reseau de chaleur", "sous station", "sous-station") { c.production = .reseau; c.echangeur = true }
        else if has("chaudiere", "gaz", "fioul", "granule", "bois", "condensation") { c.production = .chaudiere }
        if has("gaz") { c.combustible = "gaz" } else if has("fioul") { c.combustible = "fioul" } else if has("granule", "bois") { c.combustible = "granulés" }
        // Régime « 70/50 »
        if let r = w.first(where: { $0.contains("/") && $0.split(separator: "/").count == 2 }) {
            let p = r.split(separator: "/").compactMap { Double($0) }
            if p.count == 2, p[0] > p[1], p[0] <= 95 { c.regimeDepart = p[0]; c.regimeRetour = p[1] }
        }
        // Émetteurs : chaque morceau de phrase est lu à part (« séjour 2500 W », « plancher étage 4 kW », « CTA bureaux 30 kW »)
        let unitesW = ["w", "watt", "watts"], unitesKW = ["kw", "kilowatt", "kilowatts"]
        func puissanceSeg(_ m: [String]) -> Double? {
            for (k, mot) in m.enumerated() {
                if let v = Double(mot.replacingOccurrences(of: ",", with: ".")), k + 1 < m.count {
                    if unitesKW.contains(m[k + 1]) { return v }
                    if unitesW.contains(m[k + 1]), v >= 50 { return v / 1000 }
                }
                if mot.hasSuffix("kw"), let v = Double(mot.dropLast(2)) { return v }
                if mot.hasSuffix("w"), let v = Double(mot.dropLast(1)), v >= 50 { return v / 1000 }
            }
            return nil
        }
        func nomSeg(_ m: [String], sans: [String]) -> String {
            var out: [String] = []
            for (k, mot) in m.enumerated() {
                if unitesW.contains(mot) || unitesKW.contains(mot) || sans.contains(mot) { continue }
                if Double(mot) != nil, k + 1 < m.count, unitesW.contains(m[k + 1]) || unitesKW.contains(m[k + 1]) { continue }
                if (mot.hasSuffix("kw") && Double(mot.dropLast(2)) != nil) || (mot.hasSuffix("w") && Double(mot.dropLast(1)) != nil) { continue }
                if mot.contains("/") || mot.hasSuffix("l") && Double(mot.dropLast(1)) != nil { continue }
                out.append(mot)
            }
            return out.prefix(4).joined(separator: " ").capitalized
        }
        let motsProd = ["chaudiere", "pac", "pompe a chaleur", "groupe froid", "refroidisseur", "reseau", "sous station", "sous-station", "gaz", "fioul",
                        "granule", "aerothermie", "geothermie", "maison", "batiment", "appartement", "besoin", "deperdition", "puissance", "total"]
        var pProd: Double?
        let segments = t.components(separatedBy: CharacterSet(charactersIn: ",;")).flatMap { $0.components(separatedBy: " et ") }
        for sg in segments {
            let m = sg.split(separator: " ").map { String($0).trimmingCharacters(in: CharacterSet(charactersIn: ".:!?()")) }.filter { !$0.isEmpty }
            guard let kw = puissanceSeg(m) else { continue }
            let estPlancher = sg.contains("plancher") || sg.contains("sol chauffant") || sg.contains("boucle")
            let estBatterie = sg.contains("batterie") || sg.contains("cta") || sg.contains("ventilo") || sg.contains("aerotherme")
            if !estPlancher && !estBatterie && motsProd.contains(where: { sg.contains($0) }) { if pProd == nil { pProd = kw }; continue }
            if sg.contains("ballon") || sg.contains("ecs") || sg.contains("solaire") { continue }
            if estPlancher {
                let n = nomSeg(m, sans: ["plancher", "chauffant", "sol", "boucle", "circuit", "de", "du", "en"])
                c.planchers.append(Emetteur(nom: "Plancher" + (n.isEmpty ? " \(c.planchers.count + 1)" : " " + n), kW: kw))
            } else if estBatterie {
                let n = nomSeg(m, sans: ["batterie", "chaude", "froide", "de", "du", "la", "le"])
                c.batteries.append(Emetteur(nom: n.isEmpty ? "Batterie \(c.batteries.count + 1)" : n, kW: kw))
            } else {
                let n = nomSeg(m, sans: ["radiateur", "radiateurs", "rad", "de", "du", "la", "le", "dans"])
                c.radiateurs.append(Emetteur(nom: n.isEmpty ? "R\(c.radiateurs.count + 1)" : n, kW: kw))
            }
        }
        c.puissance = pProd
        let nRad = nombreAvant(["radiateur"]), nPC = nombreAvant(["plancher", "boucle"]), nCirc = nombreAvant(["circuit"])
        let nBat = nombreAvant(["batterie", "cta"])
        if has("radiateur") && c.radiateurs.isEmpty {
            let n = nRad ?? (has("plancher") ? 1 : (nCirc ?? 6))
            c.radiateurs = (1...max(1, min(n, 30))).map { Emetteur(nom: "R\($0)", kW: 0) }
        }
        if has("plancher") && c.planchers.isEmpty {
            let n = nCirc != nil && !has("radiateur") ? nCirc! : (nPC.map { $0 > 6 ? 1 : $0 } ?? 1)
            c.planchers = (1...max(1, min(n, 6))).map { Emetteur(nom: "Plancher \($0)", kW: 0) }
        }
        if (c.production == .groupeFroid || has("batterie") || has("cta")) && c.batteries.isEmpty {
            c.batteries = (1...max(1, min(nBat ?? 2, 8))).map { Emetteur(nom: "Batterie \($0)", kW: 0) }
        }
        // « sur 2 étages / 2 niveaux » = 2 niveaux ; « 2 étages » seul = RDC + 2
        let nEt = nombreAvant(["etage"]), nNiv = nombreAvant(["niveau"])
        let surEt = t.contains("sur \(nEt ?? -1) etage")
        c.etages = min(3, max(1, nNiv ?? (nEt.map { surEt ? $0 : $0 + 1 }) ?? (has("etage", "r+1") ? 2 : (c.radiateurs.count > 5 ? 2 : 1))))
        c.v3v = has("vanne 3 voies", "v3v", "trois voies", "melange")
        if has("bouteille", "decouplage", "casse pression") { c.decouplage = .bouteilleMelange }
        if has("ballon tampon", "tampon") { c.decouplage = .ballonTampon }
        c.echangeur = c.echangeur || has("echangeur")
        c.ecs = has("ballon", "ecs", "eau chaude sanitaire", "sanitaire", "chauffe eau", "preparateur") && !(has("ballon tampon") && !has("ecs", "sanitaire"))
        if let v = valeur(["l", "litres"]), v >= 50 { c.ballonL = v }
        c.bouclageECS = has("bouclage")
        c.solaire = has("solaire", "capteur")
        if c.solaire { c.ecs = true }
        if let a = valeur(["m2", "m²"]) { c.surfaceSolaire = a }
        if c.production == nil && (c.radiateurs.count + c.planchers.count > 0 || (c.ecs && !c.solaire)) {
            c.production = .chaudiere; c.hypotheses.append("Production non précisée : chaudière.")
        }

        // Découplage : obligatoire dès qu'il y a plusieurs pompes en série possibles (PAC, plancher + radiateurs, vanne 3 voies)
        if c.decouplage == nil && c.production != .groupeFroid {
            if c.production == .pac { c.decouplage = .ballonTampon; c.hypotheses.append("Pompe à chaleur : ballon tampon 4 piquages pour garantir le débit minimal et découpler.") }
            else if !c.planchers.isEmpty || c.v3v { c.decouplage = .bouteilleMelange; c.hypotheses.append("Circuits à températures différentes : bouteille de découplage, une pompe par circuit.") }
        }
        if c.production == .groupeFroid && c.decouplage == nil { c.decouplage = .ballonTampon }

        // Puissances par défaut
        let nTerm = c.radiateurs.count + c.planchers.count + c.batteries.count
        let pTot = c.puissance ?? max(Double(max(nTerm, 1)) * 1.5 + (c.ecs ? 6 : 0), 10)
        if c.puissance == nil, c.production != nil { c.hypotheses.append("Puissance de production non précisée : \(Fmt.n(pTot, 0)) kW.") }
        c.puissance = pTot
        let sansP = c.radiateurs.filter { $0.kW == 0 }.count
        if sansP > 0 {
            let reste = max(0, pTot - (c.ecs && c.production != .pac ? 0 : 0) - c.radiateurs.reduce(0) { $0 + $1.kW })
            let partRad = c.planchers.isEmpty ? reste : reste * 0.5
            let v = max(0.5, min(2.5, partRad / Double(sansP)))
            for i in c.radiateurs.indices where c.radiateurs[i].kW == 0 { c.radiateurs[i].kW = v }
            c.hypotheses.append("Puissance des radiateurs non précisée : \(Fmt.n(v * 1000, 0)) W chacun (écrire « séjour 2500 W, chambre 1200 W… » pour des valeurs réelles).")
        }
        let pcSansP = c.planchers.filter { $0.kW == 0 }.count
        if pcSansP > 0 {
            let reste = pTot - c.radiateurs.reduce(0) { $0 + $1.kW } - c.planchers.reduce(0) { $0 + $1.kW }
            let v = max(1, reste / Double(pcSansP) * 0.9)
            for i in c.planchers.indices where c.planchers[i].kW == 0 { c.planchers[i].kW = v }
            c.hypotheses.append("Puissance des planchers non précisée : \(Fmt.n(v, 1)) kW par circuit.")
        }
        let batSansP = c.batteries.filter { $0.kW == 0 }.count
        if batSansP > 0 {
            let reste = max(pTot * 0.3, pTot - c.batteries.reduce(0) { $0 + $1.kW })
            for i in c.batteries.indices where c.batteries[i].kW == 0 { c.batteries[i].kW = reste / Double(batSansP) }
            c.hypotheses.append("Puissance des batteries non précisée : réparties sur la puissance de production.")
        }

        // Ce qui a été compris
        if let p = c.production {
            c.lignes.append("Production : \(p.rawValue)\(c.combustible.isEmpty ? "" : " \(c.combustible)") de \(Fmt.n(pTot, 0)) kW, régime \(Fmt.n(c.regimeDepart, 0))/\(Fmt.n(c.regimeRetour, 0)) °C")
        }
        if let d = c.decouplage { c.lignes.append("Découplage : \(d.nom.lowercased())") }
        if !c.radiateurs.isEmpty {
            c.lignes.append("\(c.radiateurs.count) radiateur\(c.radiateurs.count > 1 ? "s" : "") (\(Fmt.n(c.radiateurs.reduce(0) { $0 + $1.kW } * 1000, 0)) W) en colonnes bitube sur \(c.etages) niveau\(c.etages > 1 ? "x" : "") : robinet thermostatique et té de réglage sur chaque radiateur, vanne d'équilibrage au pied de chaque colonne")
        }
        if !c.planchers.isEmpty { c.lignes.append("\(c.planchers.count) circuit\(c.planchers.count > 1 ? "s" : "") plancher chauffant : pompe, clapet, vanne 3 voies, sonde de départ, aquastat de sécurité") }
        if !c.batteries.isEmpty { c.lignes.append("\(c.batteries.count) batterie\(c.batteries.count > 1 ? "s" : "") : vanne + vanne d'équilibrage à l'aller, vanne 2 voies motorisée + thermomètre + vanne au retour") }
        if c.ecs { c.lignes.append("Ballon ECS de \(Fmt.n(c.ballonL, 0)) L : groupe de sécurité 7 bar, réducteur de pression, mitigeur thermostatique en sortie\(c.bouclageECS ? ", bouclage" : "")") }
        if c.solaire { c.lignes.append("Boucle solaire de \(Fmt.n(c.surfaceSolaire, 1)) m² : station (vanne, circulateur, clapet, débitmètre, vase, soupape 6 bar, manomètre), purgeur en point haut, régulateur différentiel avec sondes capteur et ballon") }
        if c.ecs { c.questions.append("Logique ECS dessinée selon la pratique courante (priorité par pompe de charge) : à valider avant chantier.") }
        if c.lignes.isEmpty { c.lignes.append("Rien de reconnu : décrivez la production, les émetteurs, l'eau chaude sanitaire…") }
        return c
    }

    // MARK: - Construction

    private enum Dir { case droite, gauche, haut, bas
        var rot: Int { switch self { case .droite: 0; case .haut: 90; case .gauche: 180; case .bas: 270 } }
        var v: (Double, Double) { switch self { case .droite: (1, 0); case .gauche: (-1, 0); case .haut: (0, 1); case .bas: (0, -1) } }
    }
    private struct Ref { let id: UUID; let port: Int }
    private enum Org {
        case o(SymbolKind, String? = nil, Double? = nil)        // organe en ligne, repère, Kvs
        case pique(SymbolKind, String = "")                      // instrument ou sécurité sur piquage, indication
        case espace(Double)
    }

    private final class B {
        var s: Schema
        var piquageVase: UUID?          // nœud du piquage du vase (remplissage raccordé ici)
        init(_ s: Schema) { self.s = s }

        @discardableResult
        func put(_ k: SymbolKind, _ x: Double, _ y: Double, rot: Int = 0, label: String? = nil, kW: Double = 0, dT: Double = 0, info: String = "", kvs: Double? = nil) -> UUID {
            var it = SchemaItem(kind: k, x: x, y: y, rotation: rot, label: label ?? (k == .noeud ? "" : s.nextLabel(k)), dp: k.dpDefaut, kvs: kvs ?? k.kvsDefaut)
            it.puissance = kW; it.deltaT = dT; it.info = info
            s.items.append(it); return it.id
        }
        func noeud(_ x: Double, _ y: Double) -> UUID { put(.noeud, x, y) }

        @discardableResult
        func link(_ a: Ref, _ b: Ref, _ role: PipeRole, bend: Double? = nil) -> UUID {
            var pp = SchemaPipe(from: a.id, fromPort: a.port, to: b.id, toPort: b.port, label: role == .signal ? "" : s.nextPipeLabel(), role: role)
            pp.bendX = bend; pp.indice = false; pp.puissance = 0
            let pts = SchemaGeo.route(s, pp)
            var len: CGFloat = 0
            for k in 0..<max(0, pts.count - 1) { len += hypot(pts[k + 1].x - pts[k].x, pts[k + 1].y - pts[k].y) }
            pp.longueur = max(0.5, (Double(len) / 25).rounded() / 2 * 2 / 2)
            pp.coudes = max(0, pts.count - 2)
            s.pipes.append(pp); return pp.id
        }

        /// Organes posés en ligne droite à partir d'un point, dans le sens de l'eau. Renvoie la sortie du dernier.
        func chaine(_ depuis: Ref, _ x0: Double, _ y0: Double, _ d: Dir, _ orgs: [Org], _ role: PipeRole, pas: Double = 42) -> (Ref, Double, Double) {
            var prev = depuis, x = x0, y = y0
            for o in orgs {
                switch o {
                case .espace(let e): x += d.v.0 * e; y += d.v.1 * e; continue
                default: x += d.v.0 * pas; y += d.v.1 * pas
                }
                switch o {
                case .o(let k, let lab, let kv):
                    let id = put(k, x, y, rot: d.rot, label: lab, kvs: kv)
                    link(prev, Ref(id: id, port: 0), role); prev = Ref(id: id, port: 1)
                case .pique(let k, let info):
                    let n = noeud(x, y)
                    link(prev, Ref(id: n, port: 0), role); prev = Ref(id: n, port: 0)
                    let horiz = d == .droite || d == .gauche
                    var depart = Ref(id: n, port: 0), dec = 0.0
                    if k == .vase {
                        // Vase sur piquage avec vanne à verrouillage (cadenassée ouverte)
                        piquageVase = n
                        let v = put(.vanne, horiz ? x : x + 30, horiz ? y + 30 : y, rot: horiz ? 90 : 0)
                        link(depart, Ref(id: v, port: 0), role); depart = Ref(id: v, port: 1); dec = 50
                    }
                    let h = Double(k == .soupape ? 20 : k.half.height) + dec
                    let (ix, iy, r) = horiz ? (x, y + h, 0) : (x + h, y, 270)
                    let id = put(k, ix, iy, rot: r, info: k == .vase ? info + ", vanne cadenassée" : info)
                    link(depart, Ref(id: id, port: 0), role)
                case .espace: break
                }
            }
            return (prev, x, y)
        }
        func port(_ r: Ref) -> CGPoint { SchemaGeo.port(s.item(r.id)!, r.port) }
    }

    static func generer(_ texte: String, nom: String? = nil) -> (Schema, Comprehension) {
        let c = analyser(texte)
        let b = B(Schema(name: nom ?? String(texte.prefix(60))))
        if c.frigo {
            b.s.kind = .frigorifique
            let tt = Assistant.norm(texte)
            b.s.fluide = tt.contains("r410") ? "r410a" : (tt.contains("r134") ? "r134a" : (tt.contains("r290") ? "r290" : (tt.contains("r744") ? "r744" : "r32")))
            frigo(b, c)
        } else if c.production == .groupeFroid {
            b.s.fluide = "mpg30"; b.s.temperature = 9
            eauGlacee(b, c)
        } else {
            b.s.temperature = (c.regimeDepart + c.regimeRetour) / 2
            chauffage(b, c)
        }
        autoTes(&b.s)
        autoDN(&b.s)
        autoKvs(&b.s)
        return (b.s, c)
    }

    // MARK: - Chauffage

    private static func chauffage(_ b: B, _ c: Comprehension) {
        let yA = 300.0, yR = 160.0
        let dT = max(5, c.regimeDepart - c.regimeRetour)
        var departProd: Ref, retourProd: Ref
        var xCollecteur = 320.0

        // 1. Production
        if c.production == .reseau || c.echangeur {
            let e = b.put(.echangeur, 60, 230, label: "Échangeur")
            departProd = Ref(id: e, port: 2); retourProd = Ref(id: e, port: 3)
            let ea = b.put(.vanne, -40, 248, rot: 180, label: nil); b.link(Ref(id: ea, port: 1), Ref(id: e, port: 0), .aller)
            let er = b.put(.vanne, -40, 212, rot: 180); b.link(Ref(id: e, port: 1), Ref(id: er, port: 0), .retour)
        } else {
            let k: SymbolKind = c.production == .pac ? .pac : .chaudiere
            let g = b.put(k, 40, yA - 12, rot: 90, label: c.production == .pac ? "PAC \(Fmt.n(c.puissance ?? 0, 0)) kW" : "Chaudière \(Fmt.n(c.puissance ?? 0, 0)) kW")
            departProd = Ref(id: g, port: 1); retourProd = Ref(id: g, port: 0)
        }
        let p0 = b.port(departProd)
        // Départ : soupape tarée collée au générateur, vanne, (pompe primaire + clapet si découplage)
        var orgsDep: [Org] = [.pique(.soupape, "3 bar"), .o(.vanne), .pique(.manometre), .pique(.purgeur)]
        if c.decouplage != nil { orgsDep += [.o(.pompe, "P prim"), .o(.clapet), .o(.vanne)] }
        else { orgsDep += [.o(.pompe, "P1"), .o(.clapet), .o(.vanne)] }
        let (finDep, xd, _) = b.chaine(departProd, p0.x, yA, .droite, orgsDep, .aller, pas: 38)
        xCollecteur = xd + 60

        // 2. Découplage
        var collA = finDep, collR: Ref
        var retourDebut: (Ref, Double)
        if let d = c.decouplage {
            let bx = xd + 80
            let dec = b.put(d, bx, (yA + yR) / 2, label: d == .ballonTampon ? "Tampon" : "Bouteille")
            b.link(finDep, Ref(id: dec, port: 0), .aller)
            collA = Ref(id: dec, port: 2); collR = Ref(id: dec, port: 3)
            retourDebut = (Ref(id: dec, port: 1), bx - 40)
            if d == .ballonTampon {
                let pv = b.put(.vanne, bx, (yA + yR) / 2 + 82, rot: 90); b.link(Ref(id: dec, port: 4), Ref(id: pv, port: 0), .aller)
                let pu = b.put(.purgeur, bx, (yA + yR) / 2 + 122); b.link(Ref(id: pv, port: 1), Ref(id: pu, port: 0), .aller)
                let vd = b.put(.vanneNF, bx, (yA + yR) / 2 - 82, rot: 270, label: "Vidange"); b.link(Ref(id: dec, port: 5), Ref(id: vd, port: 0), .retour)
            }
            xCollecteur = bx + 90
        } else {
            collR = Ref(id: UUID(), port: 0)   // remplacé plus bas
            retourDebut = (finDep, 0)
        }

        // 3. Bipasse à soupape différentielle (installation directe à robinets thermostatiques)
        var aNoeuds: [UUID] = [], rNoeuds: [UUID] = []
        var x = xCollecteur
        let nA0 = b.noeud(x, yA); b.link(collA, Ref(id: nA0, port: 0), .aller)
        let nR0 = b.noeud(x, yR)
        aNoeuds.append(nA0); rNoeuds.append(nR0)
        if c.decouplage == nil && !c.radiateurs.isEmpty {
            let sd = b.put(.soupapeDiff, x, (yA + yR) / 2 + 20, rot: 270, label: "SD", info: "réglée au ΔP nominal")
            b.link(Ref(id: nA0, port: 0), Ref(id: sd, port: 0), .aller); b.link(Ref(id: sd, port: 1), Ref(id: nR0, port: 0), .retour)
        }
        x += 60

        // 4. Colonnes de radiateurs
        let largeur = 170.0, pasEtage = 100.0
        let colonnes = c.radiateurs.isEmpty ? [] : stride(from: 0, to: c.radiateurs.count, by: c.etages).map { Array(c.radiateurs[$0..<min($0 + c.etages, c.radiateurs.count)]) }
        let pompeParCircuit = c.decouplage != nil
        for (k, col) in colonnes.enumerated() {
            let cx = x
            let nA = b.noeud(cx, yA); b.link(Ref(id: aNoeuds.last!, port: 0), Ref(id: nA, port: 0), .aller); aNoeuds.append(nA)
            var orgs: [Org] = [.o(.vanne)]
            if pompeParCircuit && k == 0 { orgs = [.o(.vanne), .o(.pompe, "P rad"), .o(.clapet)] }
            let (bas, _, yb) = b.chaine(Ref(id: nA, port: 0), cx, yA, .haut, orgs, .aller, pas: 40)
            var prevA = bas
            var nRet: [UUID] = []
            for (f, r) in col.enumerated() {
                let yF = yb + 60 + Double(f) * pasEtage
                let na = b.noeud(cx, yF + 10); b.link(prevA, Ref(id: na, port: 0), .aller); prevA = Ref(id: na, port: 0)
                let rt = b.put(.robinetThermo, cx + 22, yF + 10)
                b.link(Ref(id: na, port: 0), Ref(id: rt, port: 0), .aller)
                let rad = b.put(.radiateur, cx + largeur / 2, yF, label: r.nom, kW: r.kW, dT: dT, info: "\(Fmt.n(r.kW * 1000, 0)) W")
                b.link(Ref(id: rt, port: 1), Ref(id: rad, port: 0), .aller)
                let tr = b.put(.teReglage, cx + largeur - 22, yF - 10)
                b.link(Ref(id: rad, port: 1), Ref(id: tr, port: 0), .retour)
                let nr = b.noeud(cx + largeur, yF - 10); b.link(Ref(id: tr, port: 1), Ref(id: nr, port: 0), .retour)
                nRet.append(nr)
            }
            // Retour de colonne : du dernier niveau vers le bas, vanne d'équilibrage puis vanne au pied
            for i in stride(from: nRet.count - 1, to: 0, by: -1) { b.link(Ref(id: nRet[i], port: 0), Ref(id: nRet[i - 1], port: 0), .retour) }
            // Les organes du pied de colonne se posent sous le collecteur aller (le retour le franchit par un pont)
            let (pied, _, _) = b.chaine(Ref(id: nRet[0], port: 0), cx + largeur, yA - 4, .bas, [.o(.vanneTA), .o(.vanne)], .retour, pas: 42)
            let nR = b.noeud(cx + largeur, yR); b.link(pied, Ref(id: nR, port: 0), .retour)
            rNoeuds.append(nR)
            x += largeur + 40
        }

        // 5. Circuits plancher chauffant (pompe, clapet, vanne 3 voies, sonde, aquastat)
        for (k, pc) in c.planchers.enumerated() {
            let cx = x
            let nA = b.noeud(cx, yA); b.link(Ref(id: aNoeuds.last!, port: 0), Ref(id: nA, port: 0), .aller); aNoeuds.append(nA)
            let (v3Out, _, yv) = b.chaine(Ref(id: nA, port: 0), cx, yA, .haut, [.o(.vanne), .o(.vanne3V, "V3V \(k + 1)")], .aller, pas: 42)
            let v3 = v3Out.id
            let (sortie, _, ys) = b.chaine(v3Out, cx, yv, .haut, [.o(.pompe, "P PC\(k + 1)"), .o(.clapet), .pique(.sonde), .pique(.aquastat, "55 °C"), .o(.vanne)], .aller, pas: 40)
            let pl = b.put(.plancher, cx + 24, ys + 40 + 18, label: pc.nom, kW: pc.kW, dT: 5, info: "\(Fmt.n(pc.kW, 1)) kW")
            b.link(sortie, Ref(id: pl, port: 0), .aller)
            // retour : vanne d'équilibrage, piquage du bipasse de la V3V, vanne
            let xr = cx + 48
            let ta = b.put(.vanneTA, xr, ys, rot: 270); b.link(Ref(id: pl, port: 1), Ref(id: ta, port: 0), .retour)
            let nb = b.noeud(xr, yv); b.link(Ref(id: ta, port: 1), Ref(id: nb, port: 0), .retour)
            b.link(Ref(id: nb, port: 0), Ref(id: v3, port: 2), .retour)
            let vr = b.put(.vanne, xr, yv - 50, rot: 270); b.link(Ref(id: nb, port: 0), Ref(id: vr, port: 0), .retour)
            let nR = b.noeud(xr, yR); b.link(Ref(id: vr, port: 1), Ref(id: nR, port: 0), .retour)
            rNoeuds.append(nR)
            x += 130
        }

        // 6. Eau chaude sanitaire (ballon à serpentin, pompe de charge)
        var ballon: UUID?
        if c.ecs {
            let cx = x
            let nA = b.noeud(cx, yA); b.link(Ref(id: aNoeuds.last!, port: 0), Ref(id: nA, port: 0), .aller); aNoeuds.append(nA)
            // Avec découplage : pompe de charge dédiée. Sans découplage : vanne de priorité ECS (jamais deux pompes en série).
            let orgsECS: [Org] = c.decouplage != nil ? [.o(.vanne), .o(.pompe, "P ECS"), .o(.clapet)] : [.o(.vanne), .o(.vanne2VMot, "Priorité ECS"), .o(.clapet)]
            let (fin, xf, _) = b.chaine(Ref(id: nA, port: 0), cx, yA, .droite, orgsECS, .aller, pas: 40)
            let bx = xf + 70
            let bal = b.put(.ballon, bx, yA - 32, label: "ECS \(Fmt.n(c.ballonL, 0)) L", kW: min(c.puissance ?? 20, 20) * 0.8, dT: 15, info: "\(Fmt.n(c.ballonL, 0)) L")
            ballon = bal
            b.link(fin, Ref(id: bal, port: 0), .aller)
            let pr = b.port(Ref(id: bal, port: 1))
            let nh = b.noeud(xf - 10, pr.y); b.link(Ref(id: bal, port: 1), Ref(id: nh, port: 0), .retour)
            let (pied, _, _) = b.chaine(Ref(id: nh, port: 0), xf - 10, pr.y, .bas, [.o(.vanneTA), .o(.vanne)], .retour, pas: 34)
            let nR = b.noeud(xf - 10, yR); b.link(pied, Ref(id: nR, port: 0), .retour)
            rNoeuds.append(nR)
            sanitaire(b, bal, bx, c)
            x = bx + 300
        }
        if c.solaire, let bal = ballon { solaire(b, bal, c) }

        // 7. Collecteur retour : du plus éloigné vers la production
        for i in stride(from: rNoeuds.count - 1, to: 0, by: -1) {
            let a = b.s.item(rNoeuds[i])!, bb = b.s.item(rNoeuds[i - 1])!
            if a.x != bb.x { b.link(Ref(id: rNoeuds[i], port: 0), Ref(id: rNoeuds[i - 1], port: 0), .retour) }
            else { b.link(Ref(id: rNoeuds[i], port: 0), Ref(id: rNoeuds[i - 1], port: 0), .retour) }
        }
        // Retour vers la production (ou le découpleur)
        let retourOrgs: [Org] = [.o(.vanne), .o(.desembouer), .pique(.vase, "\(Fmt.n(max(8, (c.puissance ?? 20) * 0.6).rounded(), 0)) L"), .pique(.manometre), .o(.vanne)]
        if c.decouplage != nil {
            b.link(Ref(id: nR0, port: 0), collR, .retour)
            let (finR, _, _) = b.chaine(retourDebut.0, retourDebut.1 + 40, yR, .gauche, retourOrgs, .retour, pas: 38)
            b.link(finR, retourProd, .retour)
        } else {
            let (finR, _, _) = b.chaine(Ref(id: nR0, port: 0), xCollecteur, yR, .gauche, retourOrgs, .retour, pas: 38)
            b.link(finR, retourProd, .retour)
        }
        // Remplissage : eau froide → disconnecteur → vanne NF, raccordé sur le piquage du vase d'expansion
        if let pv = b.piquageVase, let nv = b.s.item(pv) {
            let ef = b.put(.eauFroide, nv.x - 150, yR - 70, label: "EF")
            let (fr, _, _) = b.chaine(Ref(id: ef, port: 0), nv.x - 130, yR - 70, .droite, [.o(.disconnecteur), .o(.vanneNF, "Remplissage")], .ef, pas: 42)
            b.link(fr, Ref(id: nv.id, port: 0), .ef)
        }
        // Régulation : sonde extérieure
        cablerRegulation(b, x: xCollecteur + 60, y: yR - 120)
    }

    /// Régulateur : sonde extérieure, commande du générateur, sondes de départ et de ballon, moteurs des vannes.
    private static func cablerRegulation(_ b: B, x: Double, y: Double) {
        let dejaCables = Set(b.s.pipes.filter { $0.role == .signal }.flatMap { [$0.from, $0.to] })
        let cibles = b.s.items.filter { !dejaCables.contains($0.id) }.compactMap { it -> Ref? in
            switch it.kind {
            case .chaudiere, .pac, .groupeFroid: return it.kind.ports.count > 2 ? Ref(id: it.id, port: 2) : nil
            case .sonde: return Ref(id: it.id, port: 1)
            case .vanne3V: return Ref(id: it.id, port: 3)
            case .vanne2VMot: return Ref(id: it.id, port: 2)
            default: return nil
            }
        }
        guard !cibles.isEmpty else { return }
        let rg = b.put(.regulateur, x, y, label: "Régulation")
        let se = b.put(.sonde, x - 80, y + 60, rot: 180, label: "S ext", info: "façade nord")
        b.link(Ref(id: rg, port: 3), Ref(id: se, port: 1), .signal, bend: x)
        for c in cibles {
            let q = b.port(c)
            let aGauche = q.x < x
            b.link(Ref(id: rg, port: aGauche ? 1 : 2), c, .signal, bend: q.x + (aGauche ? -16 : 16))
        }
    }

    /// Côté sanitaire du ballon : EF → vanne → réducteur → groupe de sécurité → ballon ; sortie → mitigeur → distribution.
    private static func sanitaire(_ b: B, _ bal: UUID, _ bx: Double, _ c: Comprehension) {
        let pEF = b.port(Ref(id: bal, port: 3)), pECS = b.port(Ref(id: bal, port: 2))
        let ef = b.put(.eauFroide, bx + 250, pEF.y, rot: 180, label: "EF réseau")
        let (fin, _, _) = b.chaine(Ref(id: ef, port: 0), bx + 230, pEF.y, .gauche, [.o(.vanne), .o(.detendeurPression, "RP 3 bar"), .pique(.manometre), .espace(4)], .ef, pas: 38)
        let nMit = b.noeud(bx + 100, pEF.y); b.link(fin, Ref(id: nMit, port: 0), .ef)
        let gs = b.put(.groupeSecu, bx + 60, pEF.y, rot: 180, label: "GS 7 bar"); b.link(Ref(id: nMit, port: 0), Ref(id: gs, port: 0), .ef)
        b.link(Ref(id: gs, port: 1), Ref(id: bal, port: 3), .ef)
        let mt = b.put(.mitigeur, bx + 100, pECS.y + 50, label: "Mitigeur", info: "50 °C")
        b.link(Ref(id: bal, port: 2), Ref(id: mt, port: 0), .ecs)
        b.link(Ref(id: nMit, port: 0), Ref(id: mt, port: 2), .ef)
        let pu = b.put(.puisage, bx + 190, pECS.y + 50, label: "Vers les points de puisage")
        b.link(Ref(id: mt, port: 1), Ref(id: pu, port: 0), .ecs)
        let sb = b.put(.sonde, bx + 24 + 16, b.port(Ref(id: bal, port: 6)).y, rot: 270, label: "S ballon")
        b.link(Ref(id: bal, port: 6), Ref(id: sb, port: 0), .ecs)
    }

    /// Boucle solaire sur le serpentin bas du ballon.
    private static func solaire(_ b: B, _ bal: UUID, _ c: Comprehension) {
        let pIn = b.port(Ref(id: bal, port: 4)), pOut = b.port(Ref(id: bal, port: 5))
        let ps = c.surfaceSolaire * 0.55
        let (fin, xf, _) = b.chaine(Ref(id: bal, port: 5), pOut.x, pOut.y, .gauche,
                                    [.o(.vanne), .o(.pompe, "P sol"), .o(.clapet), .o(.debitmetre), .pique(.vase, "18 L"), .pique(.soupape, "6 bar"), .pique(.manometre)], .retour, pas: 36)
        let cs = b.put(.capteurSolaire, xf - 60, pOut.y + 260, label: "Capteurs \(Fmt.n(c.surfaceSolaire, 1)) m²", kW: ps, dT: 10)
        b.link(fin, Ref(id: cs, port: 0), .retour)
        let top = b.port(Ref(id: cs, port: 1))
        let np = b.noeud(top.x + 40, top.y); b.link(Ref(id: cs, port: 1), Ref(id: np, port: 0), .aller)
        let pu = b.put(.purgeur, top.x + 40, top.y + 22); b.link(Ref(id: np, port: 0), Ref(id: pu, port: 0), .aller)
        b.link(Ref(id: np, port: 0), Ref(id: bal, port: 4), .aller, bend: Double(pIn.x - 30))
        let s1 = b.put(.sonde, top.x + 10, top.y + 30, label: "S1 capteur")
        let rs = b.put(.regulateur, xf - 140, pOut.y - 60, label: "Régul. solaire")
        b.link(Ref(id: rs, port: 2), Ref(id: s1, port: 1), .signal, bend: Double(b.port(Ref(id: s1, port: 1)).x) + 16)
        if let sb = b.s.items.first(where: { $0.label == "S ballon" }) { b.link(Ref(id: rs, port: 2), Ref(id: sb.id, port: 1), .signal, bend: Double(b.port(Ref(id: sb.id, port: 1)).x) + 16) }
        if let p = b.s.items.first(where: { $0.label == "P sol" }) { b.link(Ref(id: rs, port: 1), Ref(id: p.id, port: 2), .signal, bend: Double(b.port(Ref(id: p.id, port: 2)).x)) }
    }

    // MARK: - Eau glacée (groupe froid, ballon tampon, batteries)

    private static func eauGlacee(_ b: B, _ c: Comprehension) {
        let yBas = 160.0, yHaut = 300.0
        let gf = b.put(.groupeFroid, 80, 460, label: "Groupe froid \(Fmt.n(c.puissance ?? 0, 0)) kW")
        let tx = 460.0, ty = (yBas + yHaut) / 2
        let tp = b.put(.ballonTampon, tx, ty, label: "Tampon EG")
        // Primaire : départ froid du groupe → bas gauche du tampon
        let (d1, _, _) = b.chaine(Ref(id: gf, port: 1), 96, 434, .bas, [.o(.vanne), .pique(.thermometre)], .egAller, pas: 46)
        let n1 = b.noeud(96, ty - 34); b.link(d1, Ref(id: n1, port: 0), .egAller)
        b.link(Ref(id: n1, port: 0), Ref(id: tp, port: 1), .egAller)
        // Primaire retour : haut gauche du tampon → panoplie de pompe → groupe
        let (r1, _, _) = b.chaine(Ref(id: tp, port: 0), tx - 24, ty + 34, .gauche,
                                  [.o(.vanne), .pique(.manometre), .o(.filtre), .o(.pompe, "P prim"), .o(.clapet), .pique(.manometre), .o(.vanne)], .egRetour, pas: 36)
        b.link(r1, Ref(id: gf, port: 0), .egRetour)
        // Secondaire : bas droite → panoplie → couloir aller
        let (s1, xs, _) = b.chaine(Ref(id: tp, port: 3), tx + 24, ty - 34, .droite,
                                   [.o(.vanne), .pique(.manometre), .o(.filtre), .o(.pompe, "P sec"), .o(.clapet), .pique(.manometre), .o(.vanne)], .egAller, pas: 36)
        var prevA = s1
        var rNodes: [UUID] = []
        var x = xs + 60
        for bat in c.batteries {
            let nA = b.noeud(x, ty - 34); b.link(prevA, Ref(id: nA, port: 0), .egAller); prevA = Ref(id: nA, port: 0)
            let (h, _, yh) = b.chaine(Ref(id: nA, port: 0), x, ty - 34, .haut, [.espace(120), .o(.vanne), .o(.vanneTA)], .egAller, pas: 40)
            let bt = b.put(.batterieFroide, x + 40, yh + 70, label: bat.nom, kW: bat.kW, dT: 5, info: "\(Fmt.n(bat.kW, 0)) kW")
            b.link(h, Ref(id: bt, port: 0), .egAller)
            let (r, _, _) = b.chaine(Ref(id: bt, port: 1), x + 80, yh + 30, .bas, [.o(.vanne), .o(.vanne2VMot), .pique(.thermometre), .o(.vanne)], .egRetour, pas: 34)
            let nR = b.noeud(x + 80, ty + 34); b.link(r, Ref(id: nR, port: 0), .egRetour)
            rNodes.append(nR)
            x += 190
        }
        for i in stride(from: rNodes.count - 1, to: 0, by: -1) { b.link(Ref(id: rNodes[i], port: 0), Ref(id: rNodes[i - 1], port: 0), .egRetour) }
        if let f = rNodes.first { b.link(Ref(id: f, port: 0), Ref(id: tp, port: 2), .egRetour) }
        // Ensemble d'expansion et purge sur le tampon
        let pv = b.put(.vanne, tx, ty + 84, rot: 90); b.link(Ref(id: tp, port: 4), Ref(id: pv, port: 0), .egRetour)
        let nE = b.noeud(tx, ty + 120); b.link(Ref(id: pv, port: 1), Ref(id: nE, port: 0), .egRetour)
        let pu = b.put(.purgeur, tx, ty + 142); b.link(Ref(id: nE, port: 0), Ref(id: pu, port: 0), .egRetour)
        let ve = b.put(.vase, tx + 50, ty + 142, info: "50 L"); b.link(Ref(id: nE, port: 0), Ref(id: ve, port: 0), .egRetour)
        let vd = b.put(.vanneNF, tx, ty - 84, rot: 270, label: "Vidange"); b.link(Ref(id: tp, port: 5), Ref(id: vd, port: 0), .egAller)
    }

    // MARK: - Frigorifique

    private static func frigo(_ b: B, _ c: Comprehension) {
        let P = c.puissance ?? 5
        let cp = b.put(.compresseur, 120, 300)
        let (r1, _, _) = b.chaine(Ref(id: cp, port: 1), 140, 300, .droite, [.pique(.pressostat, "HP"), .o(.separateurHuile)], .refoulement, pas: 50)
        let cd = b.put(.condenseur, 360, 262); b.link(r1, Ref(id: cd, port: 0), .refoulement)
        let (l1, _, _) = b.chaine(Ref(id: cd, port: 1), 338, 140, .gauche, [.o(.reservoirLiquide), .o(.deshydrateur), .o(.voyant), .o(.electrovanne), .o(.detendeurFrigo)], .liquide, pas: 52)
        let ev = b.put(.evaporateur, -40, 222); b.link(l1, Ref(id: ev, port: 3), .liquide)
        let (a1, _, _) = b.chaine(Ref(id: ev, port: 2), -18, 300, .droite, [.pique(.sonde), .pique(.pressostat, "BP")], .aspiration, pas: 44)
        b.link(a1, Ref(id: cp, port: 0), .aspiration)
        for k in b.s.pipes.indices { b.s.pipes[k].puissance = P; b.s.pipes[k].indice = true }
    }

    // MARK: - Accidents de parcours et diamètres

    /// Tés : sur chaque tronçon qui part d'un piquage à 3 branches ou plus (passage direct si aligné avec une autre branche).
    static func autoTes(_ s: inout Schema) {
        for k in s.pipes.indices where s.pipes[k].role != .signal {
            let pp = s.pipes[k]
            guard let n = s.item(pp.from), n.kind == .noeud else { continue }
            let autres = s.pipes.filter { ($0.from == n.id || $0.to == n.id) && $0.role != .signal && $0.id != pp.id }
            guard autres.count >= 2 else { continue }
            func direction(_ q: SchemaPipe) -> CGPoint {
                let pts = SchemaGeo.route(s, q)
                guard pts.count >= 2 else { return .zero }
                let (a, b) = q.from == n.id ? (pts[0], pts[1]) : (pts[pts.count - 1], pts[pts.count - 2])
                let l = max(hypot(b.x - a.x, b.y - a.y), 0.001)
                return CGPoint(x: (b.x - a.x) / l, y: (b.y - a.y) / l)
            }
            let d = direction(pp)
            let aligne = autres.contains { let o = direction($0); return abs(o.x + d.x) < 0.1 && abs(o.y + d.y) < 0.1 }
            if aligne { s.pipes[k].tesPassage = 1 } else { s.pipes[k].tesDerivation = 1 }
        }
    }

    /// Diamètre de chaque tronçon : le plus petit qui respecte la vitesse maximale à son débit calculé.
    /// Kvs des vannes motorisées : plus petit Kvs normalisé donnant ΔP ≤ 25 kPa au débit nominal (bonne autorité).
    static func autoKvs(_ s: inout Schema) {
        guard s.kind == .hydraulique else { return }
        let serie = [0.25, 0.4, 0.63, 1, 1.6, 2.5, 4, 6.3, 10, 16, 25, 40, 63, 100, 160]
        let res = SchemaCalc.compute(s)
        for k in s.items.indices where [.vanne2VMot, .vanne3V, .vanneTA].contains(s.items[k].kind) {
            let id = s.items[k].id
            let cs = res.chemins.filter { $0.items.contains(id) }
            let q = max(cs.filter { !$0.terminal.label.isEmpty }.reduce(0) { $0 + $1.debit }, 0) / 1000   // m³/h
            guard q > 0 else { continue }
            let lim = s.items[k].kind == .vanneTA ? 8.0 : 25.0   // vanne d'équilibrage : ΔP ouverte ≤ 8 kPa
            s.items[k].kvs = serie.first { pow(q / $0, 2) * 100 <= lim } ?? 160
        }
    }

    static func autoDN(_ s: inout Schema) {
        let res = SchemaCalc.compute(s)
        let fl = Fluides.eau(s.fluide, t: s.temperature)
        for k in s.pipes.indices where s.pipes[k].role != .signal {
            let hydro = s.kind == .hydraulique
            let q = res.pipes[s.pipes[k].id]?.debit ?? 0
            let mat = hydro ? (q > 4000 ? "acier" : "cuivre") : "cuivre"
            s.pipes[k].materiau = mat
            guard let liste = Tubes.liste[mat] else { continue }
            var choix = liste.last?.nom ?? s.pipes[k].dn
            for t in liste {
                var pp = s.pipes[k]; pp.dn = t.nom; pp.materiau = mat
                let r = SchemaCalc.tuyau(pp, debit: q, s, fl: fl)
                let cible = hydro ? r.vMax : (r.vMin + r.vMax) / 2
                // Critères de bureau d'études : vitesse maxi et perte linéaire ≤ 150 Pa/m en hydraulique
                if (hydro && q <= 0) || (r.vitesse <= cible && (!hydro || r.r <= 150)) { choix = t.nom; break }
            }
            s.pipes[k].dn = choix
        }
    }
}
