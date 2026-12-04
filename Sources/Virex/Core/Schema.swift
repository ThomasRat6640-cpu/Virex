import AppKit

// MARK: - Primitives vectorielles des symboles (repère local, unité = pixel de conception, y vers le haut)

enum Prim {
    case line(CGPoint, CGPoint)
    case poly([CGPoint], closed: Bool, filled: Bool)
    case circle(CGPoint, CGFloat, filled: Bool)
    case arc(CGPoint, CGFloat, CGFloat, CGFloat)          // centre, rayon, angle début, angle fin (degrés)
    case text(String, CGPoint, CGFloat)                    // texte centré, hauteur
    case dashed(CGPoint, CGPoint)
}

private func p(_ x: CGFloat, _ y: CGFloat) -> CGPoint { CGPoint(x: x, y: y) }

/// Familles de symboles.
enum SymbolFamily: String, CaseIterable, Codable {
    case robinetterie = "Robinetterie"
    case securite = "Sécurité et mesure"
    case production = "Production et émission"
    case frigo = "Froid"
    case regulation = "Régulation"
    case raccord = "Raccords"
    case vapeur = "Vapeur"
}

/// Symboles normalisés (NF E 04-051, ISO 14617, pratiques des schémas de chauffage et de froid).
enum SymbolKind: String, Codable, CaseIterable, Identifiable {
    case vanne, vanneTA, vanne3V, vanne2VMot, clapet, filtre, detendeurPression
    case soupape, vase, purgeur, manometre, thermometre, sonde, debitmetre, groupeSecu, disconnecteur
    case pompe, chaudiere, pac, ballon, echangeur, radiateur, plancher, capteurSolaire, bouteilleMelange, mitigeur, puisage, eauFroide
    case compresseur, condenseur, evaporateur, detendeurFrigo, deshydrateur, voyant, reservoirLiquide, pressostat, electrovanne, separateurHuile
    case regulateur, aquastat
    case vanneNF, robinetThermo, teReglage, soupapeDiff, desembouer, compteurCalo
    case nourrice, ballonTampon, batterieChaude, batterieFroide, groupeFroid
    case vannePapillon, manchette, compteurEau, sondePression, flowSwitch
    case noeud
    case pompeDouble, chaudiereBois, chaudiereVapeur, bache, detendeurVapeur, purgeurVapeur, potPurge, pompeRelevage, soupapeThermique, egout
    case caissonCTA
    case detendeurThermo, detendeurElec, evaporateurPlafonnier, evaporateurDoubleFlux, enceinte, resistance, soupapeEquilibrage, alarmePersonne, rechauffageSol
    case bouteilleBP, condenseurEvaporatif, purgeurIncondensables, doubleSoupape, detecteurGaz, extracteur, arretUrgence, salleMachines, regulateurPression, vanneFlotteur, equipementProcess, analyseurGaz, groupeMaintien

    var id: String { rawValue }

    // nom, prefixe, famille, half, ports, dpDefaut, kvsDefaut, primitives : fournis par le cœur (PidBridge.swift)
}

// MARK: - Schéma

enum SchemaKind: String, Codable, CaseIterable { case hydraulique = "Hydraulique", frigorifique = "Frigorifique" }

enum PipeRole: String, Codable, CaseIterable {
    case aller = "Départ chauffage", retour = "Retour chauffage", ecs = "Eau chaude sanitaire", ef = "Eau froide"
    case egAller = "Eau glacée aller", egRetour = "Eau glacée retour"
    case aspiration = "Aspiration (BP vapeur)", refoulement = "Refoulement (HP vapeur)", liquide = "Ligne liquide"
    case signal = "Liaison électrique, sonde"
    case recup = "Récupération de chaleur", vapeur = "Vapeur", condensats = "Condensats"
    case huile = "Huile"

    var color: NSColor {
        switch self {
        // Couleurs de la charte de Thomas : départ rouge, retour chaud orange, EG violet / bleu foncé, eau froide verte
        case .aller, .refoulement: return NSColor(calibratedRed: 0.86, green: 0.12, blue: 0.10, alpha: 1)
        case .retour: return NSColor(calibratedRed: 0.95, green: 0.55, blue: 0.08, alpha: 1)
        case .aspiration: return NSColor(calibratedRed: 0.12, green: 0.42, blue: 0.85, alpha: 1)
        case .ecs: return NSColor(calibratedRed: 0.72, green: 0.10, blue: 0.40, alpha: 1)
        case .ef: return NSColor(calibratedRed: 0.10, green: 0.58, blue: 0.25, alpha: 1)
        case .egAller: return NSColor(calibratedRed: 0.52, green: 0.20, blue: 0.78, alpha: 1)
        case .egRetour: return NSColor(calibratedRed: 0.10, green: 0.20, blue: 0.60, alpha: 1)
        case .liquide: return NSColor(calibratedRed: 0.93, green: 0.50, blue: 0.10, alpha: 1)
        case .signal: return NSColor(calibratedWhite: 0.45, alpha: 1)
        case .recup: return NSColor(calibratedRed: 0.18, green: 0.55, blue: 0.18, alpha: 1)
        case .vapeur: return NSColor(calibratedRed: 0.55, green: 0.06, blue: 0.06, alpha: 1)
        case .condensats: return NSColor(calibratedRed: 0.55, green: 0.36, blue: 0.16, alpha: 1)
        case .huile: return NSColor(calibratedRed: 0.85, green: 0.72, blue: 0.05, alpha: 1)
        }
    }
    var dxfColor: Int {
        switch self { case .aller, .refoulement: return 1; case .retour: return 30; case .aspiration: return 5; case .ecs: return 6; case .ef: return 3; case .egAller: return 202; case .egRetour: return 174; case .liquide: return 30; case .signal: return 8; case .recup: return 94; case .vapeur: return 14; case .condensats: return 34; case .huile: return 2 }
    }
    static func pour(_ k: SchemaKind) -> [PipeRole] {
        k == .hydraulique ? [.aller, .retour, .egAller, .egRetour, .ecs, .ef, .recup, .vapeur, .condensats, .signal] : [.aspiration, .refoulement, .liquide, .signal]
    }
}

struct SchemaItem: Codable, Identifiable, Equatable {
    var id = UUID()
    var kind: SymbolKind
    var x: Double
    var y: Double
    var rotation: Int = 0            // 0, 90, 180, 270 (sens trigonométrique)
    var label: String
    var dp: Double                   // kPa (perte propre au débit nominal)
    var kvs: Double?                 // m³/h
    var mirror: Bool = false
    /// Émetteur, batterie, échangeur : puissance (kW) et écart aller / retour (K). Les débits en découlent.
    var puissance: Double = 0
    var deltaT: Double = 0
    /// Indication écrite près du symbole : tarage, volume, réglage.
    var info: String = ""
    /// Rénovation : pressions relevées avant et après la pompe en marche (bar). 0 et 0 = pas de relevé.
    var pAmont: Double = 0
    var pAval: Double = 0
    /// Abaque de réglage du fabricant : « position=Kv ; position=Kv… ».
    var reglages: String = ""
    /// Repère posé par le cœur (Reperes.placer) : centre du texte par rapport au symbole, texte court, détail renvoyé en nomenclature.
    var repereX: Double? = nil
    var repereY: Double? = nil
    var repere: String? = nil
    var nomenclature: Bool = false
    /// Batterie dans un caisson de CTA : la flèche d'air est celle du caisson.
    var sansFleche: Bool = false

    init(kind: SymbolKind, x: Double, y: Double, rotation: Int = 0, label: String, dp: Double, kvs: Double?, mirror: Bool = false, puissance: Double = 0, deltaT: Double = 0, info: String = "") {
        self.kind = kind; self.x = x; self.y = y; self.rotation = rotation; self.label = label; self.dp = dp; self.kvs = kvs
        self.mirror = mirror; self.puissance = puissance; self.deltaT = deltaT; self.info = info
    }
    enum CodingKeys: String, CodingKey { case id, kind, x, y, rotation, label, dp, kvs, mirror, puissance, deltaT, info, pAmont, pAval, reglages, repereX, repereY, repere, nomenclature, sansFleche }
    init(from d: Decoder) throws {
        let c = try d.container(keyedBy: CodingKeys.self)
        id = try c.decode(UUID.self, forKey: .id); kind = try c.decode(SymbolKind.self, forKey: .kind)
        x = try c.decode(Double.self, forKey: .x); y = try c.decode(Double.self, forKey: .y)
        rotation = try c.decodeIfPresent(Int.self, forKey: .rotation) ?? 0
        label = try c.decodeIfPresent(String.self, forKey: .label) ?? ""
        dp = try c.decodeIfPresent(Double.self, forKey: .dp) ?? 0
        kvs = try c.decodeIfPresent(Double.self, forKey: .kvs)
        mirror = try c.decodeIfPresent(Bool.self, forKey: .mirror) ?? false
        puissance = try c.decodeIfPresent(Double.self, forKey: .puissance) ?? 0
        deltaT = try c.decodeIfPresent(Double.self, forKey: .deltaT) ?? 0
        info = try c.decodeIfPresent(String.self, forKey: .info) ?? ""
        pAmont = try c.decodeIfPresent(Double.self, forKey: .pAmont) ?? 0
        pAval = try c.decodeIfPresent(Double.self, forKey: .pAval) ?? 0
        reglages = try c.decodeIfPresent(String.self, forKey: .reglages) ?? ""
        repereX = try c.decodeIfPresent(Double.self, forKey: .repereX)
        repereY = try c.decodeIfPresent(Double.self, forKey: .repereY)
        repere = try c.decodeIfPresent(String.self, forKey: .repere)
        nomenclature = try c.decodeIfPresent(Bool.self, forKey: .nomenclature) ?? false
        sansFleche = try c.decodeIfPresent(Bool.self, forKey: .sansFleche) ?? false
    }

    /// Terminal : reçoit un débit fixé par sa puissance.
    var estTerminal: Bool { [.radiateur, .plancher, .batterieChaude, .batterieFroide, .ballon, .echangeur, .evaporateur, .condenseur].contains(kind) && puissance > 0 }
}

struct SchemaPipe: Codable, Identifiable, Equatable {
    var id = UUID()
    var from: UUID
    var fromPort: Int
    var to: UUID
    var toPort: Int
    var label: String
    var role: PipeRole
    var materiau: String = "cuivre"
    var dn: String = "22 × 1"
    var longueur: Double = 5
    var puissance: Double = 10       // kW (chaleur transportée, ou puissance frigorifique)
    var deltaT: Double = 10          // K
    var debitManuel: Double = 0      // L/h (0 = calculé)
    var coudes: Int = 2
    var tesPassage: Int = 0
    var tesDerivation: Int = 0
    var vannes: Int = 0
    var zetaAutre: Double = 0
    var indice: Bool = true
    /// Pli horizontal : x du segment vertical (nil = milieu).
    var bendX: Double? = nil
    /// Étiquette posée par le cœur (Reperes.placerTroncons) : centre et texte ; nil = pas de place, pas d'étiquette.
    var etiquetteX: Double? = nil
    var etiquetteY: Double? = nil
    var etiquette: String? = nil
}

struct Schema: Codable, Identifiable, Equatable {
    var id = UUID()
    var name: String
    var kind: SchemaKind = .hydraulique
    var items: [SchemaItem] = []
    var pipes: [SchemaPipe] = []
    var fluide: String = "eau"           // eau, mpg30, mpg40 ; frigo : r32, r410a, r134a, r290, r744
    var temperature: Double = 60
    var created = Date()
    /// Lignes de la nomenclature, regroupées par le cœur (Reperes.nomenclature).
    var nomenclature: [String] = []
    /// Fil du plan : description de départ, fiche rangée par l'IA, et chaque demande de modification (core/Fil.cs).
    var fil: FilPlan? = nil
    /// Affaire du plan (V-11) : lien facultatif par identifiant ; nil = plan hors affaire (tous les plans d'avant).
    var affaire: UUID? = nil
    /// Plan venu d'une autre app par l'échange d'affaire (L03) : texte, cartouche et date tels qu'elle les avait, rendus à l'export ;
    /// nil pour un plan fait sur ce Mac. Jamais dans le schéma exporté (propre au magasin Mac, comme `affaire`).
    var echange: PlanEchange? = nil

    func item(_ id: UUID) -> SchemaItem? { items.first { $0.id == id } }

    func nextLabel(_ k: SymbolKind) -> String {
        let n = items.filter { $0.kind == k }.count + 1
        return "\(k.prefixe)\(n)"
    }
    func nextPipeLabel() -> String { "T\(pipes.count + 1)" }
}

// MARK: - Géométrie

enum SchemaGeo {
    static func rotate(_ q: CGPoint, _ deg: Int, mirror: Bool = false) -> CGPoint {
        let m = mirror ? CGPoint(x: -q.x, y: q.y) : q
        switch ((deg % 360) + 360) % 360 {
        case 90: return CGPoint(x: -m.y, y: m.x)
        case 180: return CGPoint(x: -m.x, y: -m.y)
        case 270: return CGPoint(x: m.y, y: -m.x)
        default: return m
        }
    }
    static func port(_ it: SchemaItem, _ k: Int) -> CGPoint {
        let ps = it.kind.ports
        let q = ps[min(max(0, k), ps.count - 1)]
        let r = rotate(q, it.rotation, mirror: it.mirror)
        return CGPoint(x: it.x + r.x, y: it.y + r.y)
    }
    /// Port le plus proche d'un point.
    static func nearestPort(_ it: SchemaItem, to pt: CGPoint) -> Int {
        var best = 0, d = CGFloat.infinity
        for k in it.kind.ports.indices {
            let q = port(it, k), dd = hypot(q.x - pt.x, q.y - pt.y)
            if dd < d { d = dd; best = k }
        }
        return best
    }
    /// Tracé orthogonal d'un tuyau.
    static func route(_ s: Schema, _ pp: SchemaPipe) -> [CGPoint] {
        guard let a = s.item(pp.from), let b = s.item(pp.to) else { return [] }
        let pa = port(a, pp.fromPort), pb = port(b, pp.toPort)
        if abs(pa.x - pb.x) < 1 || abs(pa.y - pb.y) < 1 { return [pa, pb] }
        let mx = pp.bendX.map { CGFloat($0) } ?? (pa.x + pb.x) / 2
        return [pa, CGPoint(x: mx, y: pa.y), CGPoint(x: mx, y: pb.y), pb]
    }
    /// Demi-encombrement du symbole une fois tourné.
    static func extent(_ it: SchemaItem) -> CGSize {
        let h = it.kind.half
        return it.rotation % 180 == 0 ? h : CGSize(width: h.height, height: h.width)
    }
    /// Repère à droite : organes posés sur un tuyau vertical et instruments.
    static func labelADroite(_ it: SchemaItem) -> Bool {
        if [.sonde, .aquastat, .manometre, .thermometre, .purgeur, .soupape, .vase, .pressostat].contains(it.kind) { return it.rotation % 180 != 0 }
        if [.chaudiere, .pac, .ballon, .ballonTampon, .radiateur, .plancher, .regulateur, .bouteilleMelange, .echangeur, .capteurSolaire, .groupeFroid, .nourrice].contains(it.kind) { return false }
        return it.rotation % 180 != 0
    }
    /// Nomenclature de la planche (détails renvoyés par le cœur) : colonne à droite du dessin.
    static func nomenclature(_ s: Schema) -> (lignes: [String], cadre: CGRect)? {
        let l = !s.nomenclature.isEmpty ? s.nomenclature : s.items.filter { $0.nomenclature && $0.kind != .noeud }.map { "\($0.label) : \($0.info)" }.sorted { $0.localizedStandardCompare($1) == .orderedAscending }
        guard !l.isEmpty else { return nil }
        let d = dessin(s), w = CGFloat(l.map(\.count).max() ?? 10) * 4.2 + 12, h = CGFloat(l.count + 1) * 11 + 8
        return (l, CGRect(x: d.maxX + 30, y: d.maxY - h, width: w, height: h))
    }
    static func bounds(_ s: Schema) -> CGRect {
        var r = dessin(s)
        if let n = nomenclature(s) { r = r.union(n.cadre) }
        return r
    }
    static func dessin(_ s: Schema) -> CGRect {
        var r = CGRect.null
        for it in s.items {
            let h = it.kind.half
            r = r.union(CGRect(x: it.x - h.width - 30, y: it.y - h.height - 20, width: 2 * h.width + 60, height: 2 * h.height + 40))
            // place des libellés
            if let rx = it.repereX, let ry = it.repereY, let txt = it.repere {
                let lw = CGFloat(txt.count) * 5.0
                r = r.union(CGRect(x: it.x + rx - lw / 2 - 2, y: it.y + ry - 7, width: lw + 4, height: 14)); continue
            }
            let lw = CGFloat(max(it.label.count, Int(Double(it.info.count) * 0.85))) * 5.2, e = extent(it)
            if labelADroite(it) { r = r.union(CGRect(x: it.x, y: it.y - 10, width: e.width + 8 + lw, height: 20)) }
            else { r = r.union(CGRect(x: it.x - lw / 2, y: it.y, width: lw, height: e.height + 24)) }
        }
        for pp in s.pipes { for q in route(s, pp) { r = r.union(CGRect(x: q.x - 10, y: q.y - 10, width: 20, height: 20)) } }
        return r.isNull ? CGRect(x: 0, y: 0, width: 400, height: 300) : r
    }
}

// MARK: - Rendu AppKit (repère non retourné)

enum SchemaRenderer {
    /// Dessine le schéma ; `world → écran` = translation puis échelle.
    static func draw(_ s: Schema, in rect: CGRect, origin: CGPoint, scale: CGFloat, selected: UUID? = nil, grid: Bool = false, results: [UUID: PipeResult] = [:], troncons: Bool = false) {
        NSColor.white.setFill(); rect.fill()
        func T(_ q: CGPoint) -> CGPoint { CGPoint(x: rect.minX + (q.x - origin.x) * scale, y: rect.minY + (q.y - origin.y) * scale) }
        if grid {
            let step: CGFloat = 20 * scale
            var x = rect.minX - ((origin.x * scale).truncatingRemainder(dividingBy: step))
            while x < rect.maxX { Sk.line(CGPoint(x: x, y: rect.minY), CGPoint(x: x, y: rect.maxY), NSColor(calibratedWhite: 0.93, alpha: 1), w: 0.5); x += step }
            var y = rect.minY - ((origin.y * scale).truncatingRemainder(dividingBy: step))
            while y < rect.maxY { Sk.line(CGPoint(x: rect.minX, y: y), CGPoint(x: rect.maxX, y: y), NSColor(calibratedWhite: 0.93, alpha: 1), w: 0.5); y += step }
        }
        // Tuyaux : ponts aux croisements, flèche de sens sur chaque branche (doctrine)
        let routes = s.pipes.map { (pp: $0, pts: SchemaGeo.route(s, $0).map(T)) }
        var verticales: [(UUID, CGFloat, CGFloat, CGFloat)] = []          // pipe, x, yMin, yMax
        for r in routes where r.pp.role != .signal && r.pts.count >= 2 {
            for k in 0..<(r.pts.count - 1) where abs(r.pts[k].x - r.pts[k + 1].x) < 0.5 {
                verticales.append((r.pp.id, r.pts[k].x, min(r.pts[k].y, r.pts[k + 1].y), max(r.pts[k].y, r.pts[k + 1].y)))
            }
        }
        let rPont = 3.5 * max(scale, 0.6)
        for (pp, pts) in routes {
            guard pts.count >= 2 else { continue }
            let w = (pp.role == .signal ? 0.8 : 1.6) * max(scale, 0.6)
            if pp.id == selected { Sk.path(pts, stroke: NSColor.systemYellow.withAlphaComponent(0.6), w: 7 * max(scale, 0.6)) }
            if pp.role == .signal { Sk.path(pts, stroke: pp.role.color, w: w, dash: [4, 3]); continue }
            pp.role.color.setStroke()
            let path = NSBezierPath(); path.lineWidth = w; path.lineJoinStyle = .round
            path.move(to: pts[0])
            for k in 0..<(pts.count - 1) {
                let a = pts[k], b = pts[k + 1]
                if abs(a.y - b.y) < 0.5 && abs(a.x - b.x) > 4 * rPont {
                    let sens: CGFloat = b.x > a.x ? 1 : -1
                    let xs = verticales.filter { $0.0 != pp.id && $0.1 > min(a.x, b.x) + rPont * 1.5 && $0.1 < max(a.x, b.x) - rPont * 1.5 && $0.2 < a.y - 1 && $0.3 > a.y + 1 }
                        .map(\.1).sorted { sens > 0 ? $0 < $1 : $0 > $1 }
                    for xc in xs {
                        path.line(to: CGPoint(x: xc - sens * rPont, y: a.y))
                        path.appendArc(withCenter: CGPoint(x: xc, y: a.y), radius: rPont, startAngle: sens > 0 ? 180 : 0, endAngle: sens > 0 ? 0 : 180, clockwise: sens > 0)
                    }
                }
                path.line(to: b)
            }
            path.stroke()
            // Flèche et libellé sur le plus long segment
            var best = 0; var len: CGFloat = 0
            for k in 0..<(pts.count - 1) { let l = hypot(pts[k + 1].x - pts[k].x, pts[k + 1].y - pts[k].y); if l > len { len = l; best = k } }
            let a = pts[best], b = pts[best + 1]
            let versB = results[pp.id]?.sens ?? true
            let (p1, p2) = versB ? (a, b) : (b, a)
            let mid = CGPoint(x: (a.x + b.x) / 2, y: (a.y + b.y) / 2)
            if len > 56 * scale && (results[pp.id]?.debit ?? 1) > 0 {
                let ang = atan2(p2.y - p1.y, p2.x - p1.x), hd = 6 * max(scale, 0.6)
                let tip = CGPoint(x: mid.x + cos(ang) * hd * 0.6, y: mid.y + sin(ang) * hd * 0.6)
                Sk.path([tip, CGPoint(x: tip.x - hd * cos(ang - 0.4), y: tip.y - hd * sin(ang - 0.4)), CGPoint(x: tip.x - hd * cos(ang + 0.4), y: tip.y - hd * sin(ang + 0.4))], close: true, fill: pp.role.color, stroke: nil)
            }
            // Étiquette du tronçon : là où le cœur l'a posée (place libre), seulement si l'option est demandée
            if troncons, let ex = pp.etiquetteX, let ey = pp.etiquetteY, let txt = pp.etiquette {
                Sk.text(txt, T(CGPoint(x: ex, y: ey)), size: 6 * max(scale, 0.7), color: Sk.ink, h: .center, v: .middle, bg: NSColor(calibratedWhite: 1, alpha: 0.85))
            }
        }
        // Symboles
        for it in s.items {
            let sel = it.id == selected
            let c = T(CGPoint(x: it.x, y: it.y))
            if sel {
                let h = it.kind.half
                Sk.rect(CGRect(x: c.x - (h.width + 6) * scale, y: c.y - (h.height + 6) * scale, width: (2 * h.width + 12) * scale, height: (2 * h.height + 12) * scale),
                        fill: NSColor.systemYellow.withAlphaComponent(0.18), stroke: NSColor.systemOrange, w: 1, radius: 4)
            }
            drawSymbol(it.kind, at: c, rotation: it.rotation, mirror: it.mirror, scale: scale, fill: NSColor.white, sansDernieres: it.sansFleche ? 2 : 0)
            if it.kind != .noeud, let rx = it.repereX, let ry = it.repereY, let txt = it.repere {
                // Repère posé par le cœur, à une place libre ; trait de rappel fin s'il est loin du symbole
                let e = SchemaGeo.extent(it)
                let at = T(CGPoint(x: it.x + rx, y: it.y + ry))
                if abs(ry) > e.height + 50 { Sk.line(T(CGPoint(x: it.x, y: it.y + (ry > 0 ? e.height : -e.height))), CGPoint(x: at.x, y: at.y - (ry > 0 ? 6 : -6) * scale), Sk.soft, w: 0.5) }
                Sk.text(txt, at, size: 7.5 * max(scale, 0.7), color: Sk.ink, bold: true, h: .center, v: .middle, bg: NSColor.white)
            } else if it.kind != .noeud {
                // Repère centré au-dessus pour un organe horizontal, à droite pour un organe vertical
                let e = SchemaGeo.extent(it)
                let fs = 7.5 * max(scale, 0.7), fi = 6.5 * max(scale, 0.7)
                if SchemaGeo.labelADroite(it) {
                    let at = CGPoint(x: c.x + (e.width + 4) * scale, y: c.y)
                    Sk.text(it.label, at, size: fs, color: Sk.ink, bold: true, v: it.info.isEmpty ? .middle : .bottom, bg: NSColor.white)
                    if !it.info.isEmpty { Sk.text(it.info, at, size: fi, color: Sk.soft, v: .top) }
                } else {
                    var at = CGPoint(x: c.x, y: c.y + (e.height + 3) * scale)
                    if !it.info.isEmpty { Sk.text(it.info, at, size: fi, color: Sk.soft, h: .center); at.y += fi * 1.25 }
                    Sk.text(it.label, at, size: fs, color: Sk.ink, bold: true, h: .center, bg: NSColor.white)
                }
            }
        }
        drawNomenclature(s, T, scale: scale)
    }

    /// Nomenclature : repère et détail, une ligne chacun, dans un cadre à droite du dessin.
    static func drawNomenclature(_ s: Schema, _ T: (CGPoint) -> CGPoint, scale: CGFloat) {
        guard let n = SchemaGeo.nomenclature(s) else { return }
        let a = T(CGPoint(x: n.cadre.minX, y: n.cadre.minY)), b = T(CGPoint(x: n.cadre.maxX, y: n.cadre.maxY))
        Sk.rect(CGRect(x: a.x, y: a.y, width: b.x - a.x, height: b.y - a.y), fill: NSColor.white, stroke: Sk.ink, w: 0.6)
        var y = n.cadre.maxY - 10
        Sk.text("NOMENCLATURE", T(CGPoint(x: n.cadre.minX + 6, y: y)), size: 6.5 * max(scale, 0.7), color: Sk.ink, bold: true, v: .middle)
        for l in n.lignes { y -= 11; Sk.text(l, T(CGPoint(x: n.cadre.minX + 6, y: y)), size: 6 * max(scale, 0.7), color: Sk.ink, v: .middle) }
    }

    static func drawSymbol(_ k: SymbolKind, at c: CGPoint, rotation: Int = 0, mirror: Bool = false, scale: CGFloat, fill: NSColor? = nil, sansDernieres: Int = 0) {
        func T(_ q: CGPoint) -> CGPoint { let r = SchemaGeo.rotate(q, rotation, mirror: mirror); return CGPoint(x: c.x + r.x * scale, y: c.y + r.y * scale) }
        let w = 1.1 * max(scale, 0.5)
        if let fill, k != .noeud {
            let h = k.half
            // fond blanc pour masquer les tuyaux sous les grands symboles
            if [.chaudiere, .pac, .ballon, .echangeur, .radiateur, .regulateur, .condenseur, .evaporateur, .bouteilleMelange, .vase].contains(k) {
                let corners = [CGPoint(x: -h.width, y: -h.height), CGPoint(x: h.width, y: -h.height), CGPoint(x: h.width, y: h.height), CGPoint(x: -h.width, y: h.height)].map(T)
                Sk.path(corners, close: true, fill: fill, stroke: nil)
            }
        }
        for pr in k.primitives.dropLast(sansDernieres) {   // batterie dans un caisson : sans sa flèche d'air
            switch pr {
            case .line(let a, let b): Sk.line(T(a), T(b), Sk.ink, w: w)
            case .dashed(let a, let b): Sk.line(T(a), T(b), Sk.ink, w: w * 0.8, dash: [2, 2])
            case .poly(let pts, let closed, let filled): Sk.path(pts.map(T), close: closed, fill: filled ? Sk.ink : (closed ? NSColor.white : nil), stroke: Sk.ink, w: w)
            case .circle(let ctr, let r, let filled): Sk.circle(T(ctr), r: r * scale, fill: filled ? Sk.ink : NSColor.white, stroke: Sk.ink, w: w)
            case .arc(let ctr, let r, let a0, let a1):
                let path = NSBezierPath()
                let rot = CGFloat(rotation)
                var s0 = a0, s1 = a1
                if mirror { s0 = 180 - a1; s1 = 180 - a0 }
                path.appendArc(withCenter: T(ctr), radius: r * scale, startAngle: s0 + rot, endAngle: s1 + rot)
                path.lineWidth = w; Sk.ink.setStroke(); path.stroke()
            case .text(let s, let at, let size): Sk.text(s, T(at), size: size * max(scale, 0.6), color: Sk.ink, bold: true, h: .center, v: .middle)
            }
        }
    }

    static func image(_ s: Schema, size: CGSize, results: [UUID: PipeResult] = [:]) -> NSImage {
        NSImage(size: size, flipped: false) { r in
            let b = SchemaGeo.bounds(s).insetBy(dx: -10, dy: -10)
            let sc = min(r.width / b.width, r.height / b.height, 1.6)
            let ox = b.midX - r.width / 2 / sc, oy = b.midY - r.height / 2 / sc
            draw(s, in: r, origin: CGPoint(x: ox, y: oy), scale: sc, results: results)
            return true
        }
    }

    /// Figure imprimable.
    /// Cadre et cartouche du plan (contenu fourni par le cœur). Renvoie la zone laissée au dessin.
    static func drawCartouche(_ s: Schema, in r: CGRect) -> CGRect {
        guard let c = PidJSON.call("pid.cartouche", s) as? [String: Any], let cases = c["cases"] as? [[String: Any]], cases.count == 8 else { return r }
        let titre = c["titre"] as? String ?? "", objet = c["objet"] as? [String] ?? []
        let u = max(0.6, min(1.4, r.width / 520))                       // taille des écritures selon la largeur de la figure
        let w = min(r.width, 300 * u), rang = 14 * u, h = 4 * rang
        let box = CGRect(x: r.maxX - w, y: r.minY, width: w, height: h)
        Sk.rect(r, fill: nil, stroke: Sk.ink, w: 0.8)
        Sk.rect(box, fill: NSColor.white, stroke: Sk.ink, w: 0.8)
        Sk.line(CGPoint(x: r.minX, y: box.maxY), CGPoint(x: box.minX, y: box.maxY), Sk.ink, w: 0.8)
        for k in 1...3 { Sk.line(CGPoint(x: box.minX, y: box.minY + CGFloat(k) * rang), CGPoint(x: box.maxX, y: box.minY + CGFloat(k) * rang), Sk.ink, w: 0.5) }
        Sk.text(titre, CGPoint(x: box.midX, y: box.maxY - rang / 2), size: 7 * u, color: Sk.ink, bold: true, h: .center, v: .middle)
        Sk.text(objet.joined(separator: " "), CGPoint(x: box.midX, y: box.maxY - 1.5 * rang), size: (objet.count > 1 ? 4.6 : 6) * u, color: Sk.ink, h: .center, v: .middle)
        let cw = w / 4
        for (k, cs) in cases.enumerated() {
            let x = box.minX + CGFloat(k % 4) * cw, y = box.minY + (k < 4 ? rang : 0)
            if k % 4 > 0 { Sk.line(CGPoint(x: x, y: y), CGPoint(x: x, y: y + rang), Sk.ink, w: 0.5) }
            Sk.text(cs["titre"] as? String ?? "", CGPoint(x: x + 2 * u, y: y + rang - 0.8 * u), size: 3.2 * u, color: Sk.soft, v: .top)
            let v = cs["valeur"] as? String ?? ""
            Sk.text(v, CGPoint(x: x + 2 * u, y: y + 0.8 * u), size: (v.count > 16 ? 4 : 5.2) * u, color: Sk.ink, bold: true)
        }
        Sk.text("Schéma de principe proposé, à valider par un professionnel avant exécution.", CGPoint(x: r.minX + 4 * u, y: r.minY + 3 * u), size: 4 * u, color: Sk.soft)
        return CGRect(x: r.minX + 4, y: box.maxY + 4, width: r.width - 8, height: r.height - h - 8)
    }

    /// `paysage` : feuille A3 couchée (plan PDF et aperçu), cartouche en bas à droite.
    static func figure(_ s: Schema, title: String = "Schéma de principe", results: [UUID: PipeResult] = [:], cartouche: Bool = true, paysage: Bool = false) -> Figure {
        let b = SchemaGeo.bounds(s).insetBy(dx: -10, dy: -10)
        // Un schéma large est couché sur une pleine page (bas du plan à droite), comme un plan dans un dossier : il reste lisible.
        let couche = !paysage && cartouche && b.width / max(b.height, 1) > 1.5
        let aspect = paysage ? 420.0 / 297.0 : couche ? 0.78 : max(1.1, min(2.4, b.width / max(b.height, 1)))
        var legend: [String] = []
        let roles = Set(s.pipes.map(\.role))
        let couleurs = PipeRole.allCases.filter { roles.contains($0) }.map { r -> String in
            let n: String
            switch r { case .aller, .refoulement: n = "rouge"; case .retour: n = "orange"; case .aspiration: n = "bleu"; case .ecs: n = "rose"; case .ef: n = "vert"; case .egAller: n = "violet"; case .egRetour: n = "bleu foncé"; case .liquide: n = "orange"; case .signal: n = "pointillé gris"; case .recup: n = "vert foncé"; case .vapeur: n = "rouge sombre"; case .condensats: n = "brun"; case .huile: n = "jaune" }
            return "\(n) : \(r.rawValue.lowercased())"
        }
        if !couleurs.isEmpty { legend.append("Traits - " + couleurs.joined(separator: " ; ") + ".") }
        return Figure(title: title, aspect: aspect, legend: legend) { cadre in
            NSColor.white.setFill(); cadre.fill()
            var page = cadre
            if couche {
                NSGraphicsContext.saveGraphicsState()
                let tr = NSAffineTransform(); tr.translateX(by: cadre.maxX, yBy: cadre.minY); tr.rotate(byDegrees: 90); tr.concat()
                page = CGRect(x: 0, y: 0, width: cadre.height, height: cadre.width)
            }
            defer { if couche { NSGraphicsContext.restoreGraphicsState() } }
            let r = cartouche ? drawCartouche(s, in: page) : page
            let sc = min(r.width / b.width, r.height / b.height)
            draw(s, in: r, origin: CGPoint(x: b.midX - r.width / 2 / sc, y: b.midY - r.height / 2 / sc), scale: sc, results: results, troncons: true)
        }
    }
}

// Export DXF : fait par le cœur (PidBridge.swift → core/Pid.cs)

// MARK: - Lecture tolérante (anciens schémas enregistrés)

extension SchemaPipe {
    enum CodingKeys: String, CodingKey { case id, from, fromPort, to, toPort, label, role, materiau, dn, longueur, puissance, deltaT, debitManuel, coudes, tesPassage, tesDerivation, vannes, zetaAutre, indice, bendX, etiquetteX, etiquetteY, etiquette }
    init(from d: Decoder) throws {
        let c = try d.container(keyedBy: CodingKeys.self)
        id = try c.decode(UUID.self, forKey: .id)
        from = try c.decode(UUID.self, forKey: .from); fromPort = try c.decodeIfPresent(Int.self, forKey: .fromPort) ?? 0
        to = try c.decode(UUID.self, forKey: .to); toPort = try c.decodeIfPresent(Int.self, forKey: .toPort) ?? 0
        label = try c.decodeIfPresent(String.self, forKey: .label) ?? ""
        role = try c.decodeIfPresent(PipeRole.self, forKey: .role) ?? .aller
        materiau = try c.decodeIfPresent(String.self, forKey: .materiau) ?? "cuivre"
        dn = try c.decodeIfPresent(String.self, forKey: .dn) ?? "22 × 1"
        longueur = try c.decodeIfPresent(Double.self, forKey: .longueur) ?? 5
        puissance = try c.decodeIfPresent(Double.self, forKey: .puissance) ?? 0
        deltaT = try c.decodeIfPresent(Double.self, forKey: .deltaT) ?? 10
        debitManuel = try c.decodeIfPresent(Double.self, forKey: .debitManuel) ?? 0
        coudes = try c.decodeIfPresent(Int.self, forKey: .coudes) ?? 0
        tesPassage = try c.decodeIfPresent(Int.self, forKey: .tesPassage) ?? 0
        tesDerivation = try c.decodeIfPresent(Int.self, forKey: .tesDerivation) ?? 0
        vannes = try c.decodeIfPresent(Int.self, forKey: .vannes) ?? 0
        zetaAutre = try c.decodeIfPresent(Double.self, forKey: .zetaAutre) ?? 0
        indice = try c.decodeIfPresent(Bool.self, forKey: .indice) ?? false
        bendX = try c.decodeIfPresent(Double.self, forKey: .bendX)
        etiquetteX = try c.decodeIfPresent(Double.self, forKey: .etiquetteX)
        etiquetteY = try c.decodeIfPresent(Double.self, forKey: .etiquetteY)
        etiquette = try c.decodeIfPresent(String.self, forKey: .etiquette)
    }
}

extension Schema {
    enum CodingKeys: String, CodingKey { case id, name, kind, items, pipes, fluide, temperature, created, nomenclature, fil, affaire, echange }
    init(from d: Decoder) throws {
        let c = try d.container(keyedBy: CodingKeys.self)
        id = try c.decode(UUID.self, forKey: .id)
        name = try c.decodeIfPresent(String.self, forKey: .name) ?? "Schéma"
        kind = try c.decodeIfPresent(SchemaKind.self, forKey: .kind) ?? .hydraulique
        items = (try? c.decodeIfPresent([SchemaItem].self, forKey: .items)) ?? []
        pipes = (try? c.decodeIfPresent([SchemaPipe].self, forKey: .pipes)) ?? []
        fluide = try c.decodeIfPresent(String.self, forKey: .fluide) ?? "eau"
        temperature = try c.decodeIfPresent(Double.self, forKey: .temperature) ?? 60
        created = try c.decodeIfPresent(Date.self, forKey: .created) ?? Date()
        nomenclature = (try? c.decodeIfPresent([String].self, forKey: .nomenclature)) ?? []
        fil = try c.decodeIfPresent(FilPlan.self, forKey: .fil)           // absent (plan d'avant le 04/12) : sans fil ; illisible : plan gardé de côté (V-01)
        affaire = try c.decodeIfPresent(UUID.self, forKey: .affaire)   // absent (plan ancien) : hors affaire ; illisible : plan gardé de côté (V-01)
        echange = try? c.decodeIfPresent(PlanEchange.self, forKey: .echange)
    }
}

/// Ce qu'un plan importé d'une autre app gardait à côté de son schéma (L03) : description, cartouche choisi, date (texte ISO du fichier)
/// et le texte exact de son schéma, rendu tel quel à l'export tant que le plan n'a pas été modifié sur ce Mac.
struct PlanEchange: Codable, Equatable {
    var texte: String
    var cartouche: String
    var date: String
    var pid: String? = nil
    /// Nom du plan juste après l'import : un renommage sur ce Mac fait réécrire le schéma (qui porte le nom).
    var nom: String? = nil
}

/// Fil d'un plan : la description de départ et chaque modification demandée, dans l'ordre. Une modification ne refait pas le plan :
/// le cœur applique seulement le changement à la fiche (core/Fil.cs). « Revenir ici » recompose le plan tel qu'il était à une étape.
struct FilPlan: Codable, Equatable {
    struct Etape: Codable, Equatable, Identifiable {
        var id = UUID()
        var demande: String
        var changements: [String]
        /// Fiche après cette étape (JSON) ; nil quand le plan se recompose depuis le texte.
        var fiche: String?
        var date = Date()
    }
    var texte: String
    /// Fiche de départ rangée par l'IA (JSON) ; nil pour un plan dessiné sans l'IA ou pour le froid.
    var ficheInitiale: String?
    var etapes: [Etape] = []
    /// Fiche actuelle : celle de la dernière étape, sinon celle de départ.
    var fiche: String? { etapes.last?.fiche ?? (etapes.isEmpty ? ficheInitiale : nil) }
}
