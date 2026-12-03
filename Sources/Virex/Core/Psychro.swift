import AppKit

// MARK: - Diagramme de l'air humide (Carrier) : modèle

/// Point d'état sur le diagramme : température sèche (°C) et humidité absolue (g/kg as).
struct PsychroPoint: Hashable {
    var label: String
    var t: Double
    var w: Double
    init(_ label: String, t: Double, w: Double) { self.label = label; self.t = t; self.w = w }
    /// Point défini par température et humidité relative.
    init(_ label: String, t: Double, hr: Double, p: Double = 101_325) {
        self.init(label, t: t, w: Psy.w(t: t, hr: hr, p: p) * 1000)
    }
}

/// Évolution entre deux points (indices dans `points`).
struct PsychroSegment: Hashable {
    var from: Int
    var to: Int
    var label: String = ""
    /// Tracé pointillé (droite de construction, ADP…).
    var dashed: Bool = false
}

struct PsychroChart: Hashable {
    var title: String = "Diagramme de l'air humide"
    var points: [PsychroPoint]
    var segments: [PsychroSegment] = []
    var pressure: Double = 101_325
    /// Zone de confort (20–26 °C, 40–60 % HR) en fond.
    var comfort: Bool = false
}

// MARK: - Relations psychrométriques (ASHRAE Handbook — Fundamentals, chap. 1)

enum Psy {
    /// Pression de vapeur saturante (Pa), Hyland et Wexler (1983), ASHRAE éq. 5 et 6.
    static func psat(_ t: Double) -> Double {
        let T = t + 273.15
        if t < 0 {
            return exp(-5.6745359e3 / T + 6.3925247 - 9.677843e-3 * T + 6.2215701e-7 * T * T
                       + 2.0747825e-9 * pow(T, 3) - 9.484024e-13 * pow(T, 4) + 4.1635019 * log(T))
        }
        return exp(-5.8002206e3 / T + 1.3914993 - 4.8640239e-2 * T + 4.1764768e-5 * T * T
                   - 1.4452093e-8 * pow(T, 3) + 6.5459673 * log(T))
    }
    /// Humidité absolue (kg/kg as).
    static func w(t: Double, hr: Double, p: Double = 101_325) -> Double {
        let pv = min(max(hr, 0), 100) / 100 * psat(t)
        return 0.621945 * pv / max(1, p - pv)
    }
    static func wSat(_ t: Double, p: Double = 101_325) -> Double { w(t: t, hr: 100, p: p) }
    /// Humidité relative (%) d'un air (t, w en kg/kg).
    static func hr(t: Double, w: Double, p: Double = 101_325) -> Double {
        let pv = p * w / (0.621945 + w)
        return pv / psat(t) * 100
    }
    /// Enthalpie (kJ/kg as), w en kg/kg.
    static func h(t: Double, w: Double) -> Double { 1.006 * t + w * (2501 + 1.86 * t) }
    /// Température sèche pour une enthalpie et une humidité données.
    static func t(h: Double, w: Double) -> Double { (h - 2501 * w) / (1.006 + 1.86 * w) }
    /// Volume spécifique (m³/kg as).
    static func v(t: Double, w: Double, p: Double = 101_325) -> Double { 0.287042 * (t + 273.15) * (1 + 1.607858 * w) / (p / 1000) }
    /// Point de rosée (°C) d'un air d'humidité w (kg/kg), par dichotomie sur psat.
    static func tRosee(w: Double, p: Double = 101_325) -> Double {
        let pv = p * w / (0.621945 + w)
        guard pv > 1 else { return -60 }
        var lo = -60.0, hi = 100.0
        for _ in 0..<60 { let m = (lo + hi) / 2; if psat(m) < pv { lo = m } else { hi = m } }
        return (lo + hi) / 2
    }
    /// Température de saturation à enthalpie donnée (intersection d'une isenthalpe et de la courbe de saturation).
    static func tSatH(_ h: Double, p: Double = 101_325) -> Double {
        var lo = -60.0, hi = 100.0
        for _ in 0..<60 { let m = (lo + hi) / 2; if Psy.h(t: m, w: wSat(m, p: p)) < h { lo = m } else { hi = m } }
        return (lo + hi) / 2
    }
}

// MARK: - Rendu (AppKit, repère non retourné : origine en bas à gauche)

enum PsychroRenderer {
    private static let ink = NSColor(calibratedWhite: 0.15, alpha: 1)
    private static let grid = NSColor(calibratedWhite: 0.86, alpha: 1)
    private static let rhColor = NSColor(calibratedRed: 0.20, green: 0.45, blue: 0.75, alpha: 1)
    private static let hColor = NSColor(calibratedRed: 0.78, green: 0.45, blue: 0.15, alpha: 1)
    private static let vColor = NSColor(calibratedRed: 0.35, green: 0.62, blue: 0.40, alpha: 1)
    private static let pointColors: [NSColor] = [
        NSColor(calibratedRed: 0.82, green: 0.16, blue: 0.20, alpha: 1), NSColor(calibratedRed: 0.10, green: 0.45, blue: 0.85, alpha: 1),
        NSColor(calibratedRed: 0.10, green: 0.60, blue: 0.35, alpha: 1), NSColor(calibratedRed: 0.55, green: 0.25, blue: 0.75, alpha: 1),
        NSColor(calibratedRed: 0.90, green: 0.50, blue: 0.05, alpha: 1), NSColor(calibratedRed: 0.10, green: 0.60, blue: 0.65, alpha: 1),
    ]
    static func color(_ k: Int) -> NSColor { pointColors[k % pointColors.count] }

    /// Bornes du diagramme adaptées aux points tracés.
    static func bounds(_ c: PsychroChart) -> (t0: Double, t1: Double, wMax: Double) {
        let ts = c.points.map(\.t), ws = c.points.map(\.w)
        let t0 = min(-10, (((ts.min() ?? 0) - 5) / 5).rounded(.down) * 5)
        let t1 = max(45, (((ts.max() ?? 0) + 5) / 5).rounded(.up) * 5)
        let wMax = max(25, (((ws.max() ?? 0) + 3) / 5).rounded(.up) * 5)
        return (max(t0, -30), min(t1, 80), min(wMax, 80))
    }

    private static func text(_ s: String, at p: CGPoint, size: CGFloat = 7, color: NSColor = ink, bold: Bool = false, align: NSTextAlignment = .left) {
        let font = NSFont.systemFont(ofSize: size, weight: bold ? .semibold : .regular)
        let attrs: [NSAttributedString.Key: Any] = [.font: font, .foregroundColor: color]
        let sz = (s as NSString).size(withAttributes: attrs)
        let x = align == .center ? p.x - sz.width / 2 : (align == .right ? p.x - sz.width : p.x)
        (s as NSString).draw(at: CGPoint(x: x, y: p.y), withAttributes: attrs)
    }

    private static func stroke(_ pts: [CGPoint], _ c: NSColor, _ w: CGFloat, dash: [CGFloat] = []) {
        guard pts.count > 1 else { return }
        let path = NSBezierPath()
        path.move(to: pts[0]); pts.dropFirst().forEach { path.line(to: $0) }
        path.lineWidth = w
        if !dash.isEmpty { path.setLineDash(dash, count: dash.count, phase: 0) }
        c.setStroke(); path.stroke()
    }

    /// Dessine le diagramme dans `rect` du contexte graphique courant.
    static func draw(_ c: PsychroChart, in rect: CGRect) {
        let p = c.pressure
        let (t0, t1, wMax) = bounds(c)
        NSColor.white.setFill(); NSBezierPath(rect: rect).fill()
        let plot = CGRect(x: rect.minX + 30, y: rect.minY + 30, width: rect.width - 76, height: rect.height - 44)
        func X(_ t: Double) -> CGFloat { plot.minX + CGFloat((t - t0) / (t1 - t0)) * plot.width }
        func Y(_ w: Double) -> CGFloat { plot.minY + CGFloat(w / wMax) * plot.height }
        let step = 0.25

        // Zone sous la courbe de saturation (clip)
        var sat: [CGPoint] = []
        var t = t0
        while t <= t1 + 1e-9 { sat.append(CGPoint(x: X(t), y: Y(min(Psy.wSat(t, p: p) * 1000, wMax * 1.5)))); t += step }
        let region = NSBezierPath()
        region.move(to: CGPoint(x: plot.minX, y: plot.minY))
        sat.forEach { region.line(to: $0) }
        region.line(to: CGPoint(x: plot.maxX, y: plot.minY)); region.close()

        NSGraphicsContext.saveGraphicsState()
        NSBezierPath(rect: plot).addClip()
        region.addClip()
        NSColor(calibratedRed: 0.97, green: 0.98, blue: 1, alpha: 1).setFill(); region.fill()

        // Quadrillage
        let dw: Double = wMax > 40 ? 5 : 2
        for tt in stride(from: (t0 / 5).rounded(.up) * 5, through: t1, by: 5) { stroke([CGPoint(x: X(tt), y: plot.minY), CGPoint(x: X(tt), y: plot.maxY)], grid, 0.4) }
        for ww in stride(from: dw, through: wMax, by: dw) { stroke([CGPoint(x: plot.minX, y: Y(ww)), CGPoint(x: plot.maxX, y: Y(ww))], grid, 0.4) }

        // Zone de confort
        if c.comfort {
            var poly: [CGPoint] = []
            for tt in stride(from: 20.0, through: 26.0, by: 0.5) { poly.append(CGPoint(x: X(tt), y: Y(Psy.w(t: tt, hr: 40, p: p) * 1000))) }
            for tt in stride(from: 26.0, through: 20.0, by: -0.5) { poly.append(CGPoint(x: X(tt), y: Y(Psy.w(t: tt, hr: 60, p: p) * 1000))) }
            let z = NSBezierPath(); z.move(to: poly[0]); poly.dropFirst().forEach { z.line(to: $0) }; z.close()
            NSColor(calibratedRed: 0.2, green: 0.7, blue: 0.35, alpha: 0.16).setFill(); z.fill()
        }

        // Isenthalpes tous les 10 kJ/kg (droites de la saturation à W = 0)
        let hMin = Psy.h(t: t0, w: 0), hMax = Psy.h(t: t1, w: Psy.wSat(t1, p: p))
        for hh in stride(from: (hMin / 10).rounded(.up) * 10, through: hMax, by: 10) {
            let ts = Psy.tSatH(hh, p: p), ws = Psy.wSat(ts, p: p)
            stroke([CGPoint(x: X(ts), y: Y(ws * 1000)), CGPoint(x: X(Psy.t(h: hh, w: 0)), y: Y(0))], hColor.withAlphaComponent(0.55), 0.45)
        }
        // Volumes spécifiques tous les 0,05 m³/kg (pointillés)
        for vv in stride(from: 0.75, through: 1.0, by: 0.05) {
            let tA = vv * p / 1000 / 0.287042 - 273.15   // W = 0
            var pts: [CGPoint] = []
            var tt = tA
            while tt >= t0 - 1 {
                let ww = (vv * p / 1000 / (0.287042 * (tt + 273.15)) - 1) / 1.607858
                pts.append(CGPoint(x: X(tt), y: Y(ww * 1000)))
                if ww > Psy.wSat(tt, p: p) { break }
                tt -= 0.5
            }
            stroke(pts, vColor.withAlphaComponent(0.6), 0.4, dash: [2, 2])
        }
        // Courbes d'humidité relative 10 à 90 %
        for hr in stride(from: 10.0, through: 90.0, by: 10.0) {
            var pts: [CGPoint] = []
            var tt = t0
            while tt <= t1 + 1e-9 { pts.append(CGPoint(x: X(tt), y: Y(Psy.w(t: tt, hr: hr, p: p) * 1000))); tt += step }
            stroke(pts, rhColor.withAlphaComponent(0.55), 0.5)
        }
        NSGraphicsContext.restoreGraphicsState()

        // Courbe de saturation
        NSGraphicsContext.saveGraphicsState()
        NSBezierPath(rect: plot).addClip()
        stroke(sat, rhColor, 1.3)
        NSGraphicsContext.restoreGraphicsState()

        // Cadre et axes
        ink.setStroke()
        let frame = NSBezierPath(rect: plot); frame.lineWidth = 0.6; frame.stroke()
        for tt in stride(from: (t0 / 5).rounded(.up) * 5, through: t1, by: 5) {
            text(Fmt.n(tt, 0), at: CGPoint(x: X(tt), y: plot.minY - 10), size: 6.5, align: .center)
        }
        for ww in stride(from: 0, through: wMax, by: dw * (wMax > 30 ? 2 : 1)) {
            text(Fmt.n(ww, 0), at: CGPoint(x: plot.maxX + 3, y: Y(ww) - 3), size: 6.5)
        }
        text("Température sèche (°C)", at: CGPoint(x: plot.midX, y: rect.minY + 6), size: 7.5, bold: true, align: .center)
        // Libellé vertical à droite
        NSGraphicsContext.saveGraphicsState()
        let tr = NSAffineTransform()
        tr.translateX(by: rect.maxX - 8, yBy: plot.midY)
        tr.rotate(byDegrees: 90)
        tr.concat()
        text("Humidité absolue W (g d'eau/kg d'air sec)", at: CGPoint(x: 0, y: 0), size: 7.5, bold: true, align: .center)
        NSGraphicsContext.restoreGraphicsState()

        // Étiquettes HR (bord droit ou sortie par le haut), sans chevauchement en haut
        var lastTopX: CGFloat = -1000
        for hr in stride(from: 10.0, through: 100.0, by: 10.0) {
            var tt = t1
            if Psy.w(t: tt, hr: hr, p: p) * 1000 > wMax {
                var lo = t0, hi = t1
                for _ in 0..<40 { let m = (lo + hi) / 2; if Psy.w(t: m, hr: hr, p: p) * 1000 < wMax { lo = m } else { hi = m } }
                tt = lo
                guard abs(X(tt) - lastTopX) > 26 else { continue }
                lastTopX = X(tt)
                text("\(Fmt.n(hr, 0)) %", at: CGPoint(x: X(tt) - 2, y: plot.maxY + 2), size: 6, color: rhColor, align: .center)
            } else {
                text("\(Fmt.n(hr, 0)) %", at: CGPoint(x: X(tt) - 2, y: Y(Psy.w(t: tt, hr: hr, p: p) * 1000) + 1), size: 6, color: rhColor, align: .right)
            }
        }
        // Étiquettes d'enthalpie le long de la saturation (tous les 20 kJ/kg)
        for hh in stride(from: (hMin / 20).rounded(.up) * 20, through: hMax, by: 20) {
            let ts = Psy.tSatH(hh, p: p), ws = Psy.wSat(ts, p: p) * 1000
            guard ws < wMax * 0.97, ts > t0 + 1 else { continue }
            text(Fmt.n(abs(hh) < 0.5 ? 0 : hh, 0), at: CGPoint(x: X(ts) - 3, y: Y(ws) + 2), size: 6, color: hColor, align: .right)
        }
        text("h (kJ/kg)", at: CGPoint(x: plot.minX + 4, y: plot.maxY - 10), size: 6.5, color: hColor, bold: true)
        text("- HR   - h   ··· v (m³/kg)", at: CGPoint(x: plot.minX + 4, y: plot.maxY - 19), size: 6, color: NSColor(calibratedWhite: 0.4, alpha: 1))

        // Évolutions
        for s in c.segments where s.from < c.points.count && s.to < c.points.count {
            let a = c.points[s.from], b = c.points[s.to]
            let pa = CGPoint(x: X(a.t), y: Y(a.w)), pb = CGPoint(x: X(b.t), y: Y(b.w))
            let col = s.dashed ? NSColor(calibratedWhite: 0.45, alpha: 1) : ink
            stroke([pa, pb], col, s.dashed ? 0.8 : 1.6, dash: s.dashed ? [3, 2] : [])
            // Flèche
            let ang = atan2(pb.y - pa.y, pb.x - pa.x), len: CGFloat = 6
            if !s.dashed && hypot(pb.x - pa.x, pb.y - pa.y) > 12 {
                let tip = CGPoint(x: (pa.x + pb.x) / 2 + cos(ang) * 3, y: (pa.y + pb.y) / 2 + sin(ang) * 3)
                let arrow = NSBezierPath()
                arrow.move(to: tip)
                arrow.line(to: CGPoint(x: tip.x - len * cos(ang - 0.4), y: tip.y - len * sin(ang - 0.4)))
                arrow.line(to: CGPoint(x: tip.x - len * cos(ang + 0.4), y: tip.y - len * sin(ang + 0.4)))
                arrow.close(); col.setFill(); arrow.fill()
            }
            if !s.label.isEmpty {
                text(s.label, at: CGPoint(x: (pa.x + pb.x) / 2 + 4, y: (pa.y + pb.y) / 2 + 3), size: 6.5, color: col)
            }
        }
        // Points
        for (k, pt) in c.points.enumerated() {
            let pc = CGPoint(x: X(pt.t), y: Y(pt.w))
            guard plot.insetBy(dx: -2, dy: -2).contains(pc) else { continue }
            let col = color(k)
            col.setFill()
            NSBezierPath(ovalIn: CGRect(x: pc.x - 3.2, y: pc.y - 3.2, width: 6.4, height: 6.4)).fill()
            NSColor.white.setStroke()
            let ring = NSBezierPath(ovalIn: CGRect(x: pc.x - 3.2, y: pc.y - 3.2, width: 6.4, height: 6.4)); ring.lineWidth = 0.8; ring.stroke()
            text(pt.label, at: CGPoint(x: pc.x + 5, y: pc.y + 3), size: 8, color: col, bold: true)
        }
    }

    /// Légende textuelle : une ligne par point.
    static func legend(_ c: PsychroChart) -> [String] {
        c.points.map { pt in
            let w = pt.w / 1000
            let hr = min(100, Psy.hr(t: pt.t, w: w, p: c.pressure))
            let rosee = hr >= 99.5 ? "" : " - rosée \(Fmt.n(Psy.tRosee(w: w, p: c.pressure), 1)) °C"
            return "\(pt.label) : \(Fmt.n(pt.t, 1)) °C - HR \(Fmt.n(hr, 0)) % - W \(Fmt.n(pt.w, 2)) g d'eau/kg d'air sec - h \(Fmt.n(Psy.h(t: pt.t, w: w), 1)) kJ/kg\(rosee)"
        }
    }

    /// Taille de conception de l'image à l'écran (les textes sont pensés pour cette largeur).
    static let imageSize = CGSize(width: 640, height: 410)

    /// Image du diagramme (écran).
    static func image(_ c: PsychroChart) -> NSImage {
        NSImage(size: imageSize, flipped: false) { r in draw(c, in: r); return true }
    }
}
