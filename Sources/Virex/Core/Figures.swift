import AppKit

private func P(_ x: CGFloat, _ y: CGFloat) -> CGPoint { CGPoint(x: x, y: y) }

/// Schémas réutilisables par les calculateurs.
enum Fig {

    // MARK: - Chambre froide : vue en plan

    struct Side {
        var name: String
        var t: Double
        /// Chaleur entrante (W) ; nil = pas de flèche.
        var q: Double? = nil
        var spec: [String: Any] { ["name": name, "t": t, "q": q as Any] }
    }

    /// `sides` : murs A (haut), B (droite), C (bas), D (gauche, avec la porte).
    static func coldRoomPlan(L: Double, l: Double, H: Double, ti: Double, hri: Double, sides: [Side],
                             plafond: Side? = nil, sol: Side? = nil, doorW: Double, doorH: Double) -> Figure {
        let withFlux = sides.contains { $0.q != nil }
        return Figure(title: "Vue en plan de la chambre froide", aspect: 1.75,
               legend: withFlux ? ["Flèches rouges : chaleur qui entre par chaque paroi (W). La porte est sur le mur D."] : []) { r in
            guard sides.count == 4, L > 0, l > 0 else { return }
            let box = CGRect(x: r.minX + 112, y: r.minY + 60, width: r.width - 224, height: r.height - 60 - 46)
            let s = min(box.width / CGFloat(L), box.height / CGFloat(l))
            let rw = CGFloat(L) * s, rh = CGFloat(l) * s
            let room = CGRect(x: box.midX - rw / 2, y: box.midY - rh / 2, width: rw, height: rh)
            let wt: CGFloat = 7
            let outer = room.insetBy(dx: -wt, dy: -wt)
            Sk.rect(outer, fill: NSColor(calibratedWhite: 0.80, alpha: 1), stroke: nil)
            Sk.hatch(outer, spacing: 4, NSColor(calibratedWhite: 0.52, alpha: 1))
            Sk.rect(room, fill: Sk.coldFill, stroke: Sk.ink, w: 0.6)
            Sk.rect(outer, fill: nil, stroke: Sk.ink, w: 0.9)

            // Porte (mur D)
            let dw = min(CGFloat(doorW) * s, rh * 0.7)
            let dy = dw < rh * 0.45 ? room.minY + rh * 0.28 : room.midY
            let gap = CGRect(x: outer.minX - 1, y: dy - dw / 2, width: wt + 2, height: dw)
            Sk.rect(gap, fill: .white, stroke: nil)
            for y in [gap.minY, gap.maxY] { Sk.line(P(outer.minX, y), P(room.minX, y), Sk.ink, w: 0.8) }
            let rad = min(dw, 46)
            let hinge = P(outer.minX, gap.minY)
            Sk.line(hinge, P(hinge.x - rad, hinge.y), Sk.ink, w: 1.3)
            let arc = NSBezierPath()
            arc.appendArc(withCenter: hinge, radius: rad, startAngle: 90, endAngle: 180)
            arc.lineWidth = 0.5; arc.setLineDash([2, 2], count: 2, phase: 0)
            Sk.soft.setStroke(); arc.stroke()
            Sk.text("Porte \(Fmt.n(doorW, 2)) × \(Fmt.n(doorH, 2)) m", P(outer.minX - 4, gap.minY - 3), size: 7, color: Sk.soft, h: .right, v: .top)

            // Cotes
            Sk.dimH(room.minX, room.maxX, y: outer.minY - 11, "\(Fmt.n(L, 2)) m", below: true)
            Sk.dimV(room.minY, room.maxY, x: outer.maxX + 11, "\(Fmt.n(l, 2)) m", left: false)

            // Libellés des ambiances et flux
            func flux(_ q: Double?) -> String { q.map { "\(Fmt.n($0, 0)) W" } ?? "" }
            func amb(_ sd: Side) -> String { "\(sd.name) · \(Fmt.n(sd.t, 1)) °C" }
            let a = sides[0], b = sides[1], c = sides[2], d = sides[3]
            // A (haut)
            Sk.text(amb(a), P(room.midX, outer.maxY + 21), size: 8.5, bold: true, h: .center)
            if a.q != nil { Sk.arrow(P(room.midX, outer.maxY + 18), P(room.midX, room.maxY - 13), Sk.red, w: 1.4) }
            Sk.text(flux(a.q), P(room.midX + 6, room.maxY - 9), size: 8, color: Sk.red, bold: true, v: .top)
            // C (bas)
            let xc = room.minX + rw * 0.76
            Sk.text(amb(c), P(xc, outer.minY - 44), size: 8.5, bold: true, h: .center)
            if c.q != nil { Sk.arrow(P(xc, outer.minY - 31), P(xc, room.minY + 13), Sk.red, w: 1.4) }
            Sk.text(flux(c.q), P(xc - 6, room.minY + 8), size: 8, color: Sk.red, bold: true, h: .right)
            // B (droite)
            let yb = room.maxY - rh * 0.28
            Sk.text(amb(b), P(outer.maxX + 30, yb), size: 8.5, bold: true, v: .middle)
            if b.q != nil { Sk.arrow(P(outer.maxX + 26, yb), P(room.maxX - 13, yb), Sk.red, w: 1.4) }
            Sk.text(flux(b.q), P(room.maxX - 16, yb + 3), size: 8, color: Sk.red, bold: true, h: .right)
            // D (gauche)
            Sk.text(amb(d), P(outer.minX - 30, yb), size: 8.5, bold: true, h: .right, v: .middle)
            if d.q != nil { Sk.arrow(P(outer.minX - 26, yb), P(room.minX + 13, yb), Sk.red, w: 1.4) }
            Sk.text(flux(d.q), P(room.minX + 16, yb + 3), size: 8, color: Sk.red, bold: true)

            // Centre
            let cy = room.midY - (rh > 90 ? 4 : 0)
            if rw > 105 { Sk.text("CHAMBRE FROIDE", P(room.midX, cy + 12), size: 7.5, color: Sk.soft, bold: true, h: .center) }
            Sk.text("\(Fmt.n(ti, 1)) °C · \(Fmt.n(hri, 0)) %", P(room.midX, cy), size: rw > 105 ? 12 : 9, color: Sk.blue, bold: true, h: .center, v: .middle)
            if rw > 105 {
                Sk.text("H = \(Fmt.n(H, 2)) m · V = \(Fmt.n(L * l * H, 1)) m³", P(room.midX, cy - 10), size: 7.5, color: Sk.soft, h: .center, v: .top)
            }
            // Plafond et sol
            if let plafond {
                Sk.text("Plafond \(Fmt.n(plafond.t, 1)) °C", P(r.minX + 10, r.minY + 20), size: 7.5, bold: true)
                Sk.text("→ \(flux(plafond.q))", P(r.minX + 78, r.minY + 20), size: 7.5, color: Sk.red, bold: true)
            }
            if let sol {
                Sk.text("Sol \(Fmt.n(sol.t, 1)) °C", P(r.minX + 10, r.minY + 8), size: 7.5, bold: true)
                Sk.text("→ \(flux(sol.q))", P(r.minX + 78, r.minY + 8), size: 7.5, color: Sk.red, bold: true)
            }
        }.spec("coldRoomPlan", ["L": L, "l": l, "H": H, "ti": ti, "hri": hri, "sides": sides.map(\.spec), "plafond": plafond?.spec as Any, "sol": sol?.spec as Any, "doorW": doorW, "doorH": doorH])
    }

    // MARK: - Compositions de parois (petites coupes côte à côte)

    struct Wall {
        var name: String
        var layers: [(name: String, e: Double)]   // de l'intérieur vers l'extérieur, e en m
        var u: Double
        var note: String = ""
    }

    static func wallCompositions(_ walls: [Wall], title: String = "Composition des parois") -> Figure {
        let cols = walls.count <= 1 ? 1 : 2
        let rows = max(1, Int((Double(walls.count) / Double(cols)).rounded(.up)))
        let h = CGFloat(rows) * 84 + 12
        return Figure(title: title, aspect: Figure.designWidth / h,
                      legend: ["Coupes de l'intérieur (à gauche) vers l'extérieur (à droite). Les couches très minces sont grossies pour rester visibles."]) { r in
            let cw = (r.width - 12) / CGFloat(cols), ch = (r.height - 12) / CGFloat(rows)
            for (k, wl) in walls.enumerated() {
                let cell = CGRect(x: r.minX + 6 + CGFloat(k % cols) * cw, y: r.maxY - 6 - CGFloat(k / cols + 1) * ch,
                                  width: cw, height: ch).insetBy(dx: 6, dy: 5)
                Sk.text(wl.name, P(cell.minX, cell.maxY), size: 9, bold: true, v: .top)
                Sk.text("U = \(Fmt.n(wl.u, 3)) W/(m²·K)", P(cell.maxX, cell.maxY), size: 8, color: Sk.blue, bold: true, h: .right, v: .top)
                let sec = CGRect(x: cell.minX, y: cell.minY + 2, width: 56, height: cell.height - 24)
                let ws = Sk.layerWidths(wl.layers.map(\.e), total: sec.width, minShare: 0.06)
                var x = sec.minX
                for (j, ly) in wl.layers.enumerated() {
                    Sk.material(.from(ly.name), in: CGRect(x: x, y: sec.minY, width: ws[j], height: sec.height))
                    x += ws[j]
                }
                Sk.rect(sec, fill: nil, stroke: Sk.ink, w: 0.8)
                let tx = sec.maxX + 9
                var y = sec.maxY
                for (j, ly) in wl.layers.enumerated() {
                    let ep = ly.e >= 0.01 ? "\(Fmt.n(ly.e * 100, 1)) cm" : "\(Fmt.n(ly.e * 1000, 1)) mm"
                    Sk.text(Sk.fitted("\(j + 1). \(ly.name)", maxWidth: cell.maxX - tx - 38, size: 7), P(tx, y), size: 7, v: .top)
                    Sk.text(ep, P(cell.maxX, y), size: 7, color: Sk.soft, h: .right, v: .top)
                    y -= 10.5
                }
                if !wl.note.isEmpty && wl.layers.count <= 4 {
                    Sk.text(Sk.fitted(wl.note, maxWidth: cell.maxX - tx, size: 6.5), P(tx, sec.minY), size: 6.5, color: Sk.soft)
                }
            }
        }.spec("wallCompositions", ["title": title, "walls": walls.map { ["name": $0.name, "layers": $0.layers.map { ["name": $0.name, "e": $0.e] }, "u": $0.u, "note": $0.note] }])
    }

    // MARK: - Coupe de paroi avec profil de température

    struct Layer {
        var name: String
        var e: Double      // m
        var r: Double      // m²·K/W
    }

    /// Températures aux interfaces : air intérieur, surface intérieure, interfaces, surface extérieure, air extérieur.
    static func wallTemperatures(layers: [Layer], rsi: Double, rse: Double, ti: Double, te: Double) -> [Double] {
        let rt = rsi + layers.reduce(0) { $0 + $1.r } + rse
        guard rt > 0 else { return [ti, te] }
        var t = [ti], acc = rsi
        t.append(ti - (ti - te) * acc / rt)
        for l in layers { acc += l.r; t.append(ti - (ti - te) * acc / rt) }
        t.append(te)
        return t
    }

    static func wallProfile(title: String = "Coupe de la paroi et profil de température", layers: [Layer],
                            rsi: Double, rse: Double, ti: Double, te: Double,
                            dewPoint: Double? = nil) -> Figure {
        var legend = layers.enumerated().map { k, l in
            "\(k + 1). \(l.name) - \(Fmt.n(l.e * 1000, 1)) mm - R = \(Fmt.n(l.r, 3)) m²·K/W"
        }
        if dewPoint != nil { legend.append("Trait bleu pointillé : point de rosée de l'air intérieur. Sous ce trait, la vapeur peut condenser.") }
        return Figure(title: title, aspect: 1.9, legend: legend) { r in
            guard !layers.isEmpty else { return }
            let temps = wallTemperatures(layers: layers, rsi: rsi, rse: rse, ti: ti, te: te)
            let film: CGFloat = 20
            let sec = CGRect(x: r.minX + 96, y: r.minY + 34, width: r.width - 192, height: r.height - 60)
            // Ambiances
            let warm = ti >= te
            Sk.rect(CGRect(x: r.minX + 6, y: sec.minY, width: sec.minX - r.minX - 6, height: sec.height), fill: warm ? Sk.warmFill : Sk.coldFill, stroke: nil)
            Sk.rect(CGRect(x: sec.maxX, y: sec.minY, width: r.maxX - 6 - sec.maxX, height: sec.height), fill: warm ? Sk.coldFill : Sk.warmFill, stroke: nil)
            // Couches
            let ws = Sk.layerWidths(layers.map(\.e), total: sec.width)
            var xs: [CGFloat] = [sec.minX]
            for (k, l) in layers.enumerated() {
                Sk.material(.from(l.name), in: CGRect(x: xs[k], y: sec.minY, width: ws[k], height: sec.height))
                xs.append(xs[k] + ws[k])
            }
            Sk.rect(sec, fill: NSColor(calibratedWhite: 1, alpha: 0.45), stroke: Sk.ink, w: 0.9)
            for (k, _) in layers.enumerated() where ws[k] >= 11 {
                let c = P(xs[k] + ws[k] / 2, sec.minY - 10)
                Sk.circle(c, r: 5.5, fill: .white, stroke: Sk.soft, w: 0.6)
                Sk.text("\(k + 1)", c, size: 7, bold: true, h: .center, v: .middle)
            }
            Sk.dimH(sec.minX, sec.maxX, y: sec.minY - 22, "épaisseur \(Fmt.n(layers.reduce(0) { $0 + $1.e } * 100, 1)) cm", below: true)

            // Échelle des températures
            let lo = min(ti, te, dewPoint ?? ti), hi = max(ti, te)
            let span = max(1, hi - lo)
            func Y(_ t: Double) -> CGFloat { sec.minY + 14 + CGFloat((t - lo) / span) * (sec.height - 34) }
            if lo < 0 && hi > 0 {
                Sk.line(P(r.minX + 6, Y(0)), P(r.maxX - 6, Y(0)), Sk.faint, w: 0.5, dash: [3, 2])
                Sk.text("0 °C", P(r.maxX - 8, Y(0) + 1.5), size: 6.5, color: Sk.soft, h: .right)
            }
            if let td = dewPoint {
                Sk.line(P(sec.minX - film, Y(td)), P(sec.maxX + film, Y(td)), Sk.blue, w: 0.7, dash: [3, 2])
                Sk.text("rosée \(Fmt.n(td, 1)) °C", P(sec.maxX + film + 3, Y(td)), size: 6.5, color: Sk.blue, v: .middle)
            }
            // Profil
            var pts: [CGPoint] = [P(r.minX + 10, Y(temps[0])), P(sec.minX - film, Y(temps[0]))]
            for (k, x) in xs.enumerated() { pts.append(P(x, Y(temps[k + 1]))) }
            pts.append(P(sec.maxX + film, Y(temps[temps.count - 1])))
            pts.append(P(r.maxX - 10, Y(temps[temps.count - 1])))
            Sk.path(pts, stroke: Sk.red, w: 1.6)
            for (k, x) in xs.enumerated() {
                let y = Y(temps[k + 1])
                Sk.circle(P(x, y), r: 2.2, fill: Sk.red, stroke: .white, w: 0.6)
                let first = k == 0, last = k == xs.count - 1
                if first || last || (ws[k - 1] >= 30 && ws[k] >= 30) {
                    let up = warm ? !last : last
                    Sk.text("\(Fmt.n(temps[k + 1], 1)) °C", P(x + (first ? -3 : 3), y + (up ? 4 : -4)), size: 7, color: Sk.red, bold: true,
                            h: first ? .right : .left, v: up ? .bottom : .top, bg: NSColor(calibratedWhite: 1, alpha: 0.8))
                }
            }
            // Titres des ambiances
            Sk.text("INTÉRIEUR", P(r.minX + 12, sec.maxY - 4), size: 7.5, color: Sk.soft, bold: true, v: .top)
            Sk.text("\(Fmt.n(ti, 1)) °C", P(r.minX + 12, sec.maxY - 15), size: 11, bold: true, v: .top)
            Sk.text("EXTÉRIEUR", P(r.maxX - 12, sec.maxY - 4), size: 7.5, color: Sk.soft, bold: true, h: .right, v: .top)
            Sk.text("\(Fmt.n(te, 1)) °C", P(r.maxX - 12, sec.maxY - 15), size: 11, bold: true, h: .right, v: .top)
        }.spec("wallProfile", ["title": title, "layers": layers.map { ["name": $0.name, "e": $0.e, "r": $0.r] }, "rsi": rsi, "rse": rse, "ti": ti, "te": te, "dewPoint": dewPoint as Any])
    }

    // MARK: - Poutre sur deux appuis + section

    enum Section {
        /// Profilé en I (mm).
        case i(name: String, h: Double, b: Double, tw: Double, tf: Double)
        /// Section rectangulaire pleine (mm), bois.
        case rect(b: Double, h: Double, caption: String)
        /// Section béton armé (mm) : enrobage, nombre et diamètre des barres tendues.
        case rc(b: Double, h: Double, cover: Double, bars: Int, phi: Double, caption: String)
        var spec: [String: Any] {
            switch self {
            case .i(let name, let h, let b, let tw, let tf): return ["type": "i", "name": name, "h": h, "b": b, "tw": tw, "tf": tf]
            case .rect(let b, let h, let caption): return ["type": "rect", "b": b, "h": h, "caption": caption]
            case .rc(let b, let h, let cover, let bars, let phi, let caption): return ["type": "rc", "b": b, "h": h, "cover": cover, "bars": bars, "phi": phi, "caption": caption]
            }
        }
    }

    static func beam(title: String = "Schéma statique", span: String, load: String, moment: String, shear: String,
                     deflection: String = "", section: Section? = nil) -> Figure {
        Figure(title: title, aspect: 2.1) { r in
            let x1 = r.minX + 40
            let x2 = section == nil ? r.maxX - 40 : r.minX + r.width * 0.60
            let yb = r.maxY - 62
            // Charge répartie
            let top = yb + 26
            Sk.line(P(x1, top), P(x2, top), Sk.blue, w: 1)
            let n = 12
            for k in 0...n {
                let x = x1 + (x2 - x1) * CGFloat(k) / CGFloat(n)
                Sk.arrow(P(x, top), P(x, yb + 4.5), Sk.blue, w: 0.8, head: 4.5)
            }
            Sk.text(load, P((x1 + x2) / 2, top + 4), size: 8.5, color: Sk.blue, bold: true, h: .center)
            // Poutre et appuis
            Sk.rect(CGRect(x: x1 - 7, y: yb - 3.5, width: x2 - x1 + 14, height: 7), fill: NSColor(calibratedWhite: 0.30, alpha: 1), stroke: Sk.ink, w: 0.6)
            for (k, x) in [x1, x2].enumerated() {
                Sk.path([P(x, yb - 3.5), P(x - 7.5, yb - 15), P(x + 7.5, yb - 15)], close: true, fill: .white, stroke: Sk.ink, w: 0.9)
                let gy = k == 0 ? yb - 15 : yb - 20
                if k == 1 { for dx in [-4.0, 4.0] { Sk.circle(P(x + CGFloat(dx), yb - 17.5), r: 2.3, fill: .white, stroke: Sk.ink, w: 0.8) } }
                Sk.line(P(x - 12, gy), P(x + 12, gy), Sk.ink, w: 0.9)
                Sk.hatch(CGRect(x: x - 12, y: gy - 4, width: 24, height: 4), spacing: 3.5, Sk.soft, w: 0.5)
            }
            Sk.dimH(x1, x2, y: yb - 32, span, below: true)
            // Diagramme des moments
            let ym = yb - 66, depth: CGFloat = 36
            var pts: [CGPoint] = []
            for k in 0...40 {
                let t = CGFloat(k) / 40
                pts.append(P(x1 + (x2 - x1) * t, ym - depth * 4 * t * (1 - t)))
            }
            Sk.path(pts, close: true, fill: Sk.red.withAlphaComponent(0.12), stroke: nil)
            Sk.path(pts, stroke: Sk.red, w: 1.2)
            Sk.line(P(x1, ym), P(x2, ym), Sk.ink, w: 0.6)
            Sk.text(moment, P((x1 + x2) / 2, ym - depth - 4), size: 8.5, color: Sk.red, bold: true, h: .center, v: .top)
            Sk.text(shear, P(x1, ym + 3), size: 7, color: Sk.soft)
            if !deflection.isEmpty { Sk.text(deflection, P(x2, ym + 3), size: 7, color: Sk.soft, h: .right) }
            // Section
            if let section {
                let box = CGRect(x: r.minX + r.width * 0.68, y: r.minY + 40, width: r.width * 0.32 - 34, height: r.height - 78)
                drawSection(section, in: box)
            }
        }.spec("beam", ["title": title, "span": span, "load": load, "moment": moment, "shear": shear, "deflection": deflection, "section": section?.spec as Any])
    }

    static func sectionFigure(title: String = "Section", _ s: Section) -> Figure {
        Figure(title: title, aspect: 2.4) { r in
            drawSection(s, in: CGRect(x: r.midX - 90, y: r.minY + 38, width: 180, height: r.height - 62))
        }.spec("section", ["title": title, "section": s.spec])
    }

    private static func drawSection(_ sct: Section, in box: CGRect) {
        switch sct {
        case .i(let name, let h, let b, let tw, let tf):
            guard h > 0, b > 0 else { return }
            let s = min((box.width - 24) / CGFloat(b), box.height / CGFloat(h))
            let w = CGFloat(b) * s, ht = CGFloat(h) * s
            let x0 = box.midX - w / 2 + 8, y0 = box.midY - ht / 2
            let f = max(1.5, CGFloat(tf) * s), wb = max(1.2, CGFloat(tw) * s)
            let cx = x0 + w / 2
            Sk.path([P(x0, y0), P(x0 + w, y0), P(x0 + w, y0 + f), P(cx + wb / 2, y0 + f), P(cx + wb / 2, y0 + ht - f),
                     P(x0 + w, y0 + ht - f), P(x0 + w, y0 + ht), P(x0, y0 + ht), P(x0, y0 + ht - f), P(cx - wb / 2, y0 + ht - f),
                     P(cx - wb / 2, y0 + f), P(x0, y0 + f)], close: true, fill: NSColor(calibratedWhite: 0.72, alpha: 1), stroke: Sk.ink, w: 0.9)
            Sk.dimV(y0, y0 + ht, x: x0 - 9, "h = \(Fmt.n(h, 0))")
            Sk.dimH(x0, x0 + w, y: y0 + ht + 8, "b = \(Fmt.n(b, 0))")
            Sk.text(name, P(cx, y0 - 8), size: 9.5, bold: true, h: .center, v: .top)
            Sk.text("âme \(Fmt.n(tw, 1)) · semelle \(Fmt.n(tf, 1)) mm", P(cx, y0 - 20), size: 6.8, color: Sk.soft, h: .center, v: .top)
        case .rect(let b, let h, let caption):
            guard h > 0, b > 0 else { return }
            let s = min((box.width - 24) / CGFloat(b), box.height / CGFloat(h))
            let rc = CGRect(x: box.midX - CGFloat(b) * s / 2 + 8, y: box.midY - CGFloat(h) * s / 2, width: CGFloat(b) * s, height: CGFloat(h) * s)
            Sk.material(.wood, in: rc)
            Sk.rect(rc, fill: nil, stroke: Sk.ink, w: 0.9)
            Sk.dimV(rc.minY, rc.maxY, x: rc.minX - 9, "h = \(Fmt.n(h, 0))")
            Sk.dimH(rc.minX, rc.maxX, y: rc.maxY + 8, "b = \(Fmt.n(b, 0))")
            Sk.text(caption, P(rc.midX, rc.minY - 8), size: 9, bold: true, h: .center, v: .top)
        case .rc(let b, let h, let cover, let bars, let phi, let caption):
            guard h > 0, b > 0 else { return }
            let s = min((box.width - 24) / CGFloat(b), box.height / CGFloat(h))
            let rc = CGRect(x: box.midX - CGFloat(b) * s / 2 + 8, y: box.midY - CGFloat(h) * s / 2, width: CGFloat(b) * s, height: CGFloat(h) * s)
            Sk.rect(rc, fill: NSColor(calibratedWhite: 0.88, alpha: 1), stroke: Sk.ink, w: 0.9)
            let c = CGFloat(cover) * s
            Sk.rect(rc.insetBy(dx: c, dy: c), fill: nil, stroke: Sk.ink, w: 0.8, radius: 3)
            let rad = max(2, CGFloat(phi) * s / 2)
            let inset = c + 2 + rad
            let avail = rc.width - 2 * inset
            let perRow = max(2, Int(avail / (rad * 3.2)) + 1)
            var left = max(0, bars), row = 0
            while left > 0 {
                let nrow = min(left, perRow)
                let y = rc.minY + inset + CGFloat(row) * rad * 3
                for k in 0..<nrow {
                    let x = nrow == 1 ? rc.midX : rc.minX + inset + avail * CGFloat(k) / CGFloat(nrow - 1)
                    Sk.circle(P(x, y), r: rad, fill: Sk.red, stroke: Sk.ink, w: 0.5)
                }
                left -= nrow; row += 1
            }
            for x in [rc.minX + c + 4, rc.maxX - c - 4] { Sk.circle(P(x, rc.maxY - c - 4), r: 1.8, fill: Sk.ink, stroke: nil) }
            Sk.dimV(rc.minY, rc.maxY, x: rc.minX - 9, "h = \(Fmt.n(h / 10, 1)) cm")
            Sk.dimH(rc.minX, rc.maxX, y: rc.maxY + 8, "b = \(Fmt.n(b / 10, 1)) cm")
            Sk.text(caption, P(rc.midX, rc.minY - 8), size: 9, color: Sk.red, bold: true, h: .center, v: .top)
        }
    }

    // MARK: - Escalier : profil

    static func stairProfile(n: Int, h: Double, g: Double, thickness: Double = 0.15, infos: [String]) -> Figure {
        Figure(title: "Profil de l'escalier", aspect: 1.6) { r in
            guard n >= 2, h > 0, g > 0 else { return }
            let run = Double(n - 1) * g, rise = Double(n) * h
            let pal = 0.7   // palier dessiné de part et d'autre (m)
            let area = CGRect(x: r.minX + 18, y: r.minY + 36, width: r.width - 18 - 50, height: r.height - 36 - 16)
            let s = min(area.width / CGFloat(run + 2 * pal), area.height / CGFloat(rise + 0.3))
            let ox = area.minX + CGFloat(pal) * s, oy = area.minY + 0.25 * s
            func X(_ x: Double) -> CGFloat { ox + CGFloat(x) * s }
            func Y(_ y: Double) -> CGFloat { oy + CGFloat(y) * s }
            // Contour du béton / de la volée
            var prof: [CGPoint] = [P(X(0), Y(0))]
            for k in 0..<n {
                prof.append(P(X(Double(k) * g), Y(Double(k + 1) * h)))
                if k < n - 1 { prof.append(P(X(Double(k + 1) * g), Y(Double(k + 1) * h))) }
            }
            let theta = atan2(h, g)
            let dv = thickness / cos(theta)        // décalage vertical de la sous-face
            let slab = 0.20
            let xTop = min(run, (rise - slab + dv) * g / h)
            let xFoot = min(run, dv * g / h)
            var poly = prof
            poly.append(P(X(run + pal), Y(rise)))
            poly.append(P(X(run + pal), Y(rise - slab)))
            poly.append(P(X(xTop), Y(rise - slab)))
            poly.append(P(X(xFoot), Y(0)))
            Sk.path(poly, close: true, fill: NSColor(calibratedWhite: 0.86, alpha: 1), stroke: nil)
            Sk.hatch(in: poly, spacing: 6, NSColor(calibratedWhite: 0.58, alpha: 1))
            Sk.path(poly, close: true, fill: nil, stroke: Sk.ink, w: 1.0)
            // Sol bas
            Sk.line(P(X(-pal), Y(0)), P(X(xFoot), Y(0)), Sk.ink, w: 1.2)
            Sk.hatch(CGRect(x: X(-pal), y: Y(0) - 5, width: X(run + pal) - X(-pal), height: 5), spacing: 4, Sk.soft, w: 0.4)
            Sk.line(P(X(xFoot), Y(0)), P(X(run + pal), Y(0)), Sk.soft, w: 0.6)
            // Ligne de pente
            Sk.line(P(X(0), Y(h)), P(X(run), Y(rise)), Sk.blue, w: 0.6, dash: [4, 3])
            // Cotes
            Sk.dimH(X(0), X(run), y: Y(0) - 16, "Reculement \(Fmt.n(run, 2)) m", below: true)
            Sk.dimV(Y(0), Y(rise), x: X(run + pal) + 12, "Hauteur à monter \(Fmt.n(rise, 2)) m", left: false)
            // Détail d'une marche
            let dW: CGFloat = 62, dH = dW * CGFloat(h / g)
            let dx = r.minX + 44, dyTop = r.maxY - 26
            let p0 = P(dx, dyTop - dH), p1 = P(dx, dyTop), p2 = P(dx + dW, dyTop), p3 = P(dx + dW, dyTop + min(16, dH * 0.5))
            Sk.path([P(dx - 14, dyTop - dH), p0, p1, p2, p3], stroke: Sk.ink, w: 1.4)
            Sk.dimV(p0.y, p1.y, x: dx - 9, "h = \(Fmt.n(h * 100, 1)) cm", c: Sk.red)
            Sk.dimH(p1.x, p2.x, y: dyTop + 8, "g = \(Fmt.n(g * 100, 1)) cm", c: Sk.red)
            var ty = dyTop - dH - 12
            for line in infos {
                Sk.text(line, P(r.minX + 18, ty), size: 7.5, color: Sk.ink, v: .top)
                ty -= 10.5
            }
        }.spec("stairProfile", ["n": n, "h": h, "g": g, "thickness": thickness, "infos": infos])
    }

    // MARK: - Implantation en quadrillage (luminaires)

    static func gridPlan(title: String, a: Double, b: Double, nx: Int, ny: Int, itemLabel: String) -> Figure {
        Figure(title: title, aspect: 1.9) { r in
            guard a > 0, b > 0, nx > 0, ny > 0 else { return }
            let box = CGRect(x: r.minX + 46, y: r.minY + 34, width: r.width - 92, height: r.height - 62)
            let s = min(box.width / CGFloat(a), box.height / CGFloat(b))
            let room = CGRect(x: box.midX - CGFloat(a) * s / 2, y: box.midY - CGFloat(b) * s / 2, width: CGFloat(a) * s, height: CGFloat(b) * s)
            Sk.rect(room, fill: NSColor(calibratedWhite: 0.97, alpha: 1), stroke: Sk.ink, w: 1.6)
            let ex = room.width / CGFloat(nx), ey = room.height / CGFloat(ny)
            let side = max(4, min(13, min(ex, ey) * 0.38))
            for i in 0..<nx { Sk.line(P(room.minX + ex * (CGFloat(i) + 0.5), room.minY), P(room.minX + ex * (CGFloat(i) + 0.5), room.maxY), Sk.faint, w: 0.4, dash: [3, 3]) }
            for j in 0..<ny { Sk.line(P(room.minX, room.minY + ey * (CGFloat(j) + 0.5)), P(room.maxX, room.minY + ey * (CGFloat(j) + 0.5)), Sk.faint, w: 0.4, dash: [3, 3]) }
            for i in 0..<nx { for j in 0..<ny {
                let c = P(room.minX + ex * (CGFloat(i) + 0.5), room.minY + ey * (CGFloat(j) + 0.5))
                Sk.rect(CGRect(x: c.x - side / 2, y: c.y - side / 2, width: side, height: side),
                        fill: NSColor(calibratedRed: 1.0, green: 0.84, blue: 0.25, alpha: 1), stroke: Sk.ink, w: 0.6, radius: 1.5)
            } }
            Sk.dimH(room.minX, room.maxX, y: room.minY - 12, "\(Fmt.n(a, 2)) m", below: true)
            Sk.dimV(room.minY, room.maxY, x: room.minX - 12, "\(Fmt.n(b, 2)) m")
            if nx > 1 {
                Sk.dimH(room.minX + ex * 0.5, room.minX + ex * 1.5, y: room.maxY + 8, "\(Fmt.n(a / Double(nx), 2)) m", c: Sk.blue)
            }
            if ny > 1 {
                Sk.dimV(room.minY + ey * 0.5, room.minY + ey * 1.5, x: room.maxX + 10, "\(Fmt.n(b / Double(ny), 2)) m", c: Sk.blue, left: false)
            }
            Sk.text("\(nx) × \(ny) = \(nx * ny) \(itemLabel)", P(r.maxX - 10, r.maxY - 6), size: 8, bold: true, h: .right, v: .top)
        }.spec("gridPlan", ["title": title, "a": a, "b": b, "nx": nx, "ny": ny, "itemLabel": itemLabel])
    }

    // MARK: - Terrasse bois : plan de structure

    static func deckPlan(lg: Double, la: Double, nLamb: Int, plotsPerLamb: Int) -> Figure {
        Figure(title: "Plan de la terrasse", aspect: 1.8,
               legend: ["À gauche : les lames posées. À droite : la structure visible (lambourdes en brun, plots en gris)."]) { r in
            guard lg > 0, la > 0, nLamb >= 2, plotsPerLamb >= 2 else { return }
            let box = CGRect(x: r.minX + 44, y: r.minY + 34, width: r.width - 92, height: r.height - 64)
            let s = min(box.width / CGFloat(lg), box.height / CGFloat(la))
            let deck = CGRect(x: box.midX - CGFloat(lg) * s / 2, y: box.midY - CGFloat(la) * s / 2, width: CGFloat(lg) * s, height: CGFloat(la) * s)
            Sk.rect(deck, fill: NSColor(calibratedWhite: 0.96, alpha: 1), stroke: nil)
            let brown = NSColor(calibratedRed: 0.50, green: 0.32, blue: 0.14, alpha: 1)
            let ex = deck.width / CGFloat(nLamb - 1), ey = deck.height / CGFloat(plotsPerLamb - 1)
            for i in 0..<nLamb {
                let x = deck.minX + ex * CGFloat(i)
                Sk.rect(CGRect(x: x - 1.6, y: deck.minY, width: 3.2, height: deck.height), fill: brown, stroke: nil)
                for j in 0..<plotsPerLamb {
                    Sk.circle(P(x, deck.minY + ey * CGFloat(j)), r: 3.2, fill: NSColor(calibratedWhite: 0.55, alpha: 1), stroke: Sk.ink, w: 0.5)
                }
            }
            // Lames posées sur la partie gauche
            let cover = CGRect(x: deck.minX, y: deck.minY, width: deck.width * 0.42, height: deck.height)
            Sk.rect(cover, fill: NSColor(calibratedRed: 0.87, green: 0.72, blue: 0.50, alpha: 1), stroke: nil)
            let nb = max(4, min(40, Int(deck.height / 5)))
            for k in 1..<nb { Sk.line(P(cover.minX, cover.minY + cover.height * CGFloat(k) / CGFloat(nb)), P(cover.maxX, cover.minY + cover.height * CGFloat(k) / CGFloat(nb)), brown, w: 0.4) }
            Sk.line(P(cover.maxX, deck.minY), P(cover.maxX, deck.maxY), Sk.ink, w: 0.6, dash: [4, 2])
            Sk.rect(deck, fill: nil, stroke: Sk.ink, w: 1.2)
            Sk.dimH(deck.minX, deck.maxX, y: deck.minY - 12, "\(Fmt.n(lg, 2)) m (sens des lames)", below: true)
            Sk.dimV(deck.minY, deck.maxY, x: deck.minX - 12, "\(Fmt.n(la, 2)) m")
            Sk.dimH(deck.maxX - ex, deck.maxX, y: deck.maxY + 8, "\(Fmt.n(lg / Double(nLamb - 1) * 100, 0)) cm", c: Sk.blue)
            Sk.dimV(deck.maxY - ey, deck.maxY, x: deck.maxX + 10, "\(Fmt.n(la / Double(plotsPerLamb - 1) * 100, 0)) cm", c: Sk.blue, left: false)
        }.spec("deckPlan", ["lg": lg, "la": la, "nLamb": nLamb, "plotsPerLamb": plotsPerLamb])
    }

    // MARK: - Diagramme de Glaser (pressions de vapeur)

    /// `sd` : épaisseurs d'air équivalentes cumulées aux interfaces (m), `pv` et `psat` en Pa aux mêmes points.
    static func glaser(sd: [Double], pv: [Double], psat: [Double], names: [String]) -> Figure {
        Figure(title: "Diagramme de Glaser", aspect: 1.9,
               legend: ["Rouge : pression de vapeur saturante. Bleu : pression de vapeur réelle. Si le bleu touche le rouge, il y a condensation dans la paroi."]) { r in
            guard sd.count >= 2, sd.count == pv.count, sd.count == psat.count, let sMax = sd.last, sMax > 0 else { return }
            let plot = CGRect(x: r.minX + 52, y: r.minY + 36, width: r.width - 76, height: r.height - 58)
            let pMax = max(psat.max() ?? 1, pv.max() ?? 1) * 1.08
            // Abscisse : Sd (échelle racine pour garder visibles les couches peu résistantes à la vapeur)
            func X(_ s: Double) -> CGFloat { plot.minX + CGFloat((s / sMax).squareRoot()) * plot.width }
            func Y(_ p: Double) -> CGFloat { plot.minY + CGFloat(p / pMax) * plot.height }
            for k in 0..<(sd.count - 1) {
                let band = CGRect(x: X(sd[k]), y: plot.minY, width: X(sd[k + 1]) - X(sd[k]), height: plot.height)
                if k % 2 == 0 { Sk.rect(band, fill: NSColor(calibratedWhite: 0.955, alpha: 1), stroke: nil) }
                if band.width >= 12 && k < names.count {
                    Sk.text("\(k + 1)", P(band.midX, plot.minY - 4), size: 7, bold: true, h: .center, v: .top)
                }
                Sk.line(P(band.maxX, plot.minY), P(band.maxX, plot.maxY), Sk.faint, w: 0.4)
            }
            let step = pMax > 2400 ? 500.0 : (pMax > 1200 ? 250.0 : 100.0)
            var p = 0.0
            while p <= pMax {
                Sk.line(P(plot.minX, Y(p)), P(plot.maxX, Y(p)), Sk.faint, w: 0.35)
                Sk.text(Fmt.n(p, 0), P(plot.minX - 4, Y(p)), size: 6.8, color: Sk.soft, h: .right, v: .middle)
                p += step
            }
            Sk.rect(plot, fill: nil, stroke: Sk.ink, w: 0.7)
            Sk.path(zip(sd, psat).map { P(X($0), Y($1)) }, stroke: Sk.red, w: 1.5)
            Sk.path(zip(sd, pv).map { P(X($0), Y($1)) }, stroke: Sk.blue, w: 1.5)
            for k in 0..<sd.count {
                Sk.circle(P(X(sd[k]), Y(psat[k])), r: 2, fill: Sk.red, stroke: .white, w: 0.5)
                Sk.circle(P(X(sd[k]), Y(pv[k])), r: 2, fill: Sk.blue, stroke: .white, w: 0.5)
            }
            Sk.text("Pression (Pa)", P(r.minX + 12, plot.midY), size: 7.5, bold: true, h: .center, angle: 90)
            Sk.text("Intérieur", P(plot.minX, plot.minY - 15), size: 7.5, color: Sk.soft, bold: true, v: .top)
            Sk.text("Extérieur", P(plot.maxX, plot.minY - 15), size: 7.5, color: Sk.soft, bold: true, h: .right, v: .top)
            Sk.text("Résistance à la vapeur Sd cumulée", P(plot.midX, plot.minY - 15), size: 7.5, bold: true, h: .center, v: .top)
        }.spec("glaser", ["sd": sd, "pv": pv, "psat": psat, "names": names])
    }
}

extension Fig {
    // MARK: - Barres horizontales (répartition d'un bilan)

    static func bars(title: String, items: [(label: String, value: Double)], unit: String, decimals: Int = 0) -> Figure {
        let h = CGFloat(items.count) * 24 + 18
        return Figure(title: title, aspect: Figure.designWidth / h) { r in
            let vmax = max(items.map { abs($0.value) }.max() ?? 1, 1e-9)
            let total = items.reduce(0) { $0 + max(0, $1.value) }
            let palette: [NSColor] = [Sk.blue, Sk.orange, Sk.green, Sk.red,
                                      NSColor(calibratedRed: 0.50, green: 0.30, blue: 0.72, alpha: 1),
                                      NSColor(calibratedRed: 0.10, green: 0.58, blue: 0.62, alpha: 1)]
            let x0 = r.minX + 150, wMax = r.width - 150 - 96
            for (k, it) in items.enumerated() {
                let y = r.maxY - 12 - CGFloat(k + 1) * 24 + 5
                Sk.text(Sk.fitted(it.label, maxWidth: 136, size: 8.5), CGPoint(x: x0 - 8, y: y + 7), size: 8.5, h: .right, v: .middle)
                let w = max(1.5, CGFloat(abs(it.value) / vmax) * wMax)
                Sk.rect(CGRect(x: x0, y: y, width: wMax, height: 14), fill: NSColor(calibratedWhite: 0.95, alpha: 1), stroke: nil, radius: 3)
                Sk.rect(CGRect(x: x0, y: y, width: w, height: 14), fill: palette[k % palette.count], stroke: nil, radius: 3)
                let pct = total > 0 && it.value > 0 ? "  (\(Fmt.n(it.value / total * 100, 0)) %)" : ""
                Sk.text("\(Fmt.n(it.value, decimals)) \(unit)\(pct)", CGPoint(x: x0 + wMax + 6, y: y + 7), size: 8, bold: true, v: .middle)
            }
        }.spec("bars", ["title": title, "items": items.map { ["label": $0.label, "value": $0.value] }, "unit": unit, "decimals": decimals])
    }
}
