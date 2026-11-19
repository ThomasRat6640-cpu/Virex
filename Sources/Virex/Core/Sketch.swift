import AppKit

// MARK: - Schéma vectoriel

/// Schéma affiché à l'écran et imprimé dans la note de calcul.
struct Figure {
    var title: String
    /// Rapport largeur / hauteur du cadre.
    var aspect: CGFloat = 1.7
    /// Lignes de légende placées sous le schéma.
    var legend: [String] = []
    /// Dessin dans le rectangle fourni (repère AppKit : origine en bas à gauche).
    var draw: (CGRect) -> Void
    /// Description du schéma (type + paramètres) : c'est ce que fournit le cœur de calcul.
    var kind: String = ""
    var args: [String: Any] = [:]
    func spec(_ k: String, _ a: [String: Any]) -> Figure { var f = self; f.kind = k; f.args = a; return f }

    /// Largeur de conception : les tailles de texte sont pensées pour cette largeur.
    static let designWidth: CGFloat = 500

    var designSize: CGSize { CGSize(width: Self.designWidth, height: (Self.designWidth / aspect).rounded()) }

    /// Image vectorielle (redessinée à la résolution d'affichage).
    func image() -> NSImage {
        let d = draw
        return NSImage(size: designSize, flipped: false) { r in
            NSColor.white.setFill(); r.fill()
            d(r)
            return true
        }
    }
}

// MARK: - Primitives de dessin

enum Sk {
    enum HAlign { case left, center, right }
    enum VAlign { case bottom, middle, top }

    static let ink = NSColor(calibratedWhite: 0.13, alpha: 1)
    static let soft = NSColor(calibratedWhite: 0.42, alpha: 1)
    static let faint = NSColor(calibratedWhite: 0.80, alpha: 1)
    static let blue = NSColor(calibratedRed: 0.10, green: 0.40, blue: 0.78, alpha: 1)
    static let red = NSColor(calibratedRed: 0.80, green: 0.18, blue: 0.16, alpha: 1)
    static let green = NSColor(calibratedRed: 0.10, green: 0.55, blue: 0.32, alpha: 1)
    static let orange = NSColor(calibratedRed: 0.88, green: 0.48, blue: 0.08, alpha: 1)
    static let coldFill = NSColor(calibratedRed: 0.87, green: 0.94, blue: 1.0, alpha: 1)
    static let warmFill = NSColor(calibratedRed: 1.0, green: 0.95, blue: 0.90, alpha: 1)

    static func line(_ a: CGPoint, _ b: CGPoint, _ c: NSColor = ink, w: CGFloat = 0.8, dash: [CGFloat] = []) {
        let p = NSBezierPath()
        p.move(to: a); p.line(to: b); p.lineWidth = w
        if !dash.isEmpty { p.setLineDash(dash, count: dash.count, phase: 0) }
        c.setStroke(); p.stroke()
    }

    static func path(_ pts: [CGPoint], close: Bool = false, fill: NSColor? = nil, stroke: NSColor? = ink,
                     w: CGFloat = 0.8, dash: [CGFloat] = []) {
        guard pts.count > 1 else { return }
        let p = NSBezierPath()
        p.move(to: pts[0]); pts.dropFirst().forEach { p.line(to: $0) }
        if close { p.close() }
        p.lineWidth = w; p.lineJoinStyle = .round
        if !dash.isEmpty { p.setLineDash(dash, count: dash.count, phase: 0) }
        if let fill { fill.setFill(); p.fill() }
        if let stroke { stroke.setStroke(); p.stroke() }
    }

    static func rect(_ r: CGRect, fill: NSColor? = nil, stroke: NSColor? = ink, w: CGFloat = 0.8, radius: CGFloat = 0) {
        let p = radius > 0 ? NSBezierPath(roundedRect: r, xRadius: radius, yRadius: radius) : NSBezierPath(rect: r)
        p.lineWidth = w
        if let fill { fill.setFill(); p.fill() }
        if let stroke { stroke.setStroke(); p.stroke() }
    }

    static func circle(_ c: CGPoint, r: CGFloat, fill: NSColor? = nil, stroke: NSColor? = ink, w: CGFloat = 0.8) {
        let p = NSBezierPath(ovalIn: CGRect(x: c.x - r, y: c.y - r, width: 2 * r, height: 2 * r))
        p.lineWidth = w
        if let fill { fill.setFill(); p.fill() }
        if let stroke { stroke.setStroke(); p.stroke() }
    }

    static func textSize(_ s: String, size: CGFloat = 8, bold: Bool = false) -> CGSize {
        let font = NSFont.systemFont(ofSize: size, weight: bold ? .semibold : .regular)
        return (s as NSString).size(withAttributes: [.font: font])
    }

    /// Texte ancré en `p`. `angle` en degrés (rotation autour du point d'ancrage).
    static func text(_ s: String, _ p: CGPoint, size: CGFloat = 8, color: NSColor = ink, bold: Bool = false,
                     h: HAlign = .left, v: VAlign = .bottom, angle: CGFloat = 0, bg: NSColor? = nil) {
        let font = NSFont.systemFont(ofSize: size, weight: bold ? .semibold : .regular)
        let attrs: [NSAttributedString.Key: Any] = [.font: font, .foregroundColor: color]
        let sz = (s as NSString).size(withAttributes: attrs)
        var o = CGPoint.zero
        switch h { case .center: o.x = -sz.width / 2; case .right: o.x = -sz.width; case .left: break }
        switch v { case .middle: o.y = -sz.height / 2; case .top: o.y = -sz.height; case .bottom: break }
        NSGraphicsContext.saveGraphicsState()
        let t = NSAffineTransform()
        t.translateX(by: p.x, yBy: p.y)
        if angle != 0 { t.rotate(byDegrees: angle) }
        t.concat()
        if let bg {
            bg.setFill()
            NSBezierPath(roundedRect: CGRect(origin: o, size: sz).insetBy(dx: -2, dy: -0.5), xRadius: 2, yRadius: 2).fill()
        }
        (s as NSString).draw(at: o, withAttributes: attrs)
        NSGraphicsContext.restoreGraphicsState()
    }

    /// Texte tronqué par « … » pour tenir dans `maxWidth`.
    static func fitted(_ s: String, maxWidth: CGFloat, size: CGFloat = 8, bold: Bool = false) -> String {
        if textSize(s, size: size, bold: bold).width <= maxWidth { return s }
        var t = s
        while t.count > 3 && textSize(t + "…", size: size, bold: bold).width > maxWidth { t.removeLast() }
        return t.trimmingCharacters(in: .whitespaces) + "…"
    }

    /// Flèche de `a` vers `b` (pointe en `b`).
    static func arrow(_ a: CGPoint, _ b: CGPoint, _ c: NSColor = ink, w: CGFloat = 1, head: CGFloat = 5.5) {
        let ang = atan2(b.y - a.y, b.x - a.x)
        let base = CGPoint(x: b.x - head * 0.8 * cos(ang), y: b.y - head * 0.8 * sin(ang))
        line(a, base, c, w: w)
        path([b, CGPoint(x: b.x - head * cos(ang - 0.38), y: b.y - head * sin(ang - 0.38)),
              CGPoint(x: b.x - head * cos(ang + 0.38), y: b.y - head * sin(ang + 0.38))], close: true, fill: c, stroke: nil)
    }

    /// Cote horizontale entre x1 et x2.
    static func dimH(_ x1: CGFloat, _ x2: CGFloat, y: CGFloat, _ label: String, c: NSColor = soft, size: CGFloat = 7.5, below: Bool = false) {
        line(CGPoint(x: x1, y: y), CGPoint(x: x2, y: y), c, w: 0.5)
        for x in [x1, x2] {
            line(CGPoint(x: x, y: y - 3.5), CGPoint(x: x, y: y + 3.5), c, w: 0.5)
            line(CGPoint(x: x - 2, y: y - 2), CGPoint(x: x + 2, y: y + 2), c, w: 0.9)
        }
        text(label, CGPoint(x: (x1 + x2) / 2, y: below ? y - 2.5 : y + 2), size: size, color: c, h: .center, v: below ? .top : .bottom)
    }

    /// Cote verticale entre y1 et y2. Le libellé est écrit verticalement.
    static func dimV(_ y1: CGFloat, _ y2: CGFloat, x: CGFloat, _ label: String, c: NSColor = soft, size: CGFloat = 7.5, left: Bool = true) {
        line(CGPoint(x: x, y: y1), CGPoint(x: x, y: y2), c, w: 0.5)
        for y in [y1, y2] {
            line(CGPoint(x: x - 3.5, y: y), CGPoint(x: x + 3.5, y: y), c, w: 0.5)
            line(CGPoint(x: x - 2, y: y - 2), CGPoint(x: x + 2, y: y + 2), c, w: 0.9)
        }
        text(label, CGPoint(x: left ? x - 2.5 : x + 2.5 + size, y: (y1 + y2) / 2), size: size, color: c, h: .center, v: .bottom, angle: 90)
    }

    /// Hachures à 45° limitées au rectangle.
    static func hatch(_ r: CGRect, spacing: CGFloat = 5, _ c: NSColor = soft, w: CGFloat = 0.35, rising: Bool = true) {
        NSGraphicsContext.saveGraphicsState()
        NSBezierPath(rect: r).addClip()
        var x = r.minX - r.height
        while x < r.maxX {
            if rising { line(CGPoint(x: x, y: r.minY), CGPoint(x: x + r.height, y: r.maxY), c, w: w) }
            else { line(CGPoint(x: x, y: r.maxY), CGPoint(x: x + r.height, y: r.minY), c, w: w) }
            x += spacing
        }
        NSGraphicsContext.restoreGraphicsState()
    }

    /// Hachures limitées à un contour quelconque.
    static func hatch(in pts: [CGPoint], spacing: CGFloat = 5, _ c: NSColor = soft, w: CGFloat = 0.35) {
        guard pts.count > 2 else { return }
        let p = NSBezierPath()
        p.move(to: pts[0]); pts.dropFirst().forEach { p.line(to: $0) }; p.close()
        NSGraphicsContext.saveGraphicsState()
        p.addClip()
        let b = p.bounds
        var x = b.minX - b.height
        while x < b.maxX {
            line(CGPoint(x: x, y: b.minY), CGPoint(x: x + b.height, y: b.maxY), c, w: w)
            x += spacing
        }
        NSGraphicsContext.restoreGraphicsState()
    }

    // MARK: Matériaux (coupes de parois)

    enum Mat {
        case insulation, metal, concrete, masonry, wood, plaster, bitumen, glass, membrane, generic

        static func from(_ name: String) -> Mat {
            let n = name.lowercased()
            func has(_ keys: [String]) -> Bool { keys.contains { n.contains($0) } }
            if has(["pare-vapeur", "frein-vapeur"]) { return .membrane }
            if has(["laine", "polyst", "pse", "xps", "polyur", "mousse", "ouate", "chanvre", "liège", "liege", "fibre de bois", "pu/pir", "isolant"]) { return .insulation }
            if has(["alu", "acier", "tôle", "tole", "métal", "metal"]) { return .metal }
            if has(["bitume"]) { return .bitumen }
            if has(["brique", "parpaing", "pierre", "granite", "pavage", "cellulaire"]) { return .masonry }
            if has(["béton", "beton", "dalle", "chape", "chappe", "mortier", "ciment"]) { return .concrete }
            if has(["bois", "osb"]) { return .wood }
            if has(["plâtre", "platre", "ba13", "enduit"]) { return .plaster }
            if has(["verre"]) { return .glass }
            return .generic
        }

        var label: String {
            switch self {
            case .insulation: return "Isolant"
            case .metal: return "Métal"
            case .concrete: return "Béton, chape"
            case .masonry: return "Maçonnerie, pierre"
            case .wood: return "Bois"
            case .plaster: return "Plâtre, enduit"
            case .bitumen: return "Bitume"
            case .glass: return "Verre"
            case .membrane: return "Membrane"
            case .generic: return "Autre"
            }
        }
    }

    /// Remplit une bande verticale avec le motif du matériau.
    static func material(_ k: Mat, in r: CGRect) {
        switch k {
        case .insulation:
            rect(r, fill: NSColor(calibratedRed: 1.0, green: 0.93, blue: 0.62, alpha: 1), stroke: nil)
            if r.width >= 5 {
                let step = max(4, min(r.width * 0.9, 9))
                var pts: [CGPoint] = []
                var y = r.minY, k = 0
                while y <= r.maxY + step {
                    pts.append(CGPoint(x: k % 2 == 0 ? r.minX + 1 : r.maxX - 1, y: min(y, r.maxY)))
                    y += step; k += 1
                }
                NSGraphicsContext.saveGraphicsState()
                NSBezierPath(rect: r).addClip()
                path(pts, stroke: NSColor(calibratedRed: 0.78, green: 0.58, blue: 0.10, alpha: 1), w: 0.5)
                NSGraphicsContext.restoreGraphicsState()
            }
        case .metal:
            rect(r, fill: NSColor(calibratedWhite: 0.32, alpha: 1), stroke: nil)
        case .concrete:
            rect(r, fill: NSColor(calibratedWhite: 0.84, alpha: 1), stroke: nil)
            hatch(r, spacing: 6, NSColor(calibratedWhite: 0.55, alpha: 1))
        case .masonry:
            rect(r, fill: NSColor(calibratedRed: 0.93, green: 0.82, blue: 0.74, alpha: 1), stroke: nil)
            hatch(r, spacing: 7, NSColor(calibratedRed: 0.62, green: 0.40, blue: 0.30, alpha: 1))
            hatch(r, spacing: 7, NSColor(calibratedRed: 0.62, green: 0.40, blue: 0.30, alpha: 1), rising: false)
        case .wood:
            rect(r, fill: NSColor(calibratedRed: 0.89, green: 0.75, blue: 0.54, alpha: 1), stroke: nil)
            hatch(r, spacing: 4, NSColor(calibratedRed: 0.60, green: 0.42, blue: 0.20, alpha: 1), rising: false)
        case .plaster:
            rect(r, fill: NSColor(calibratedWhite: 0.95, alpha: 1), stroke: nil)
        case .bitumen:
            rect(r, fill: NSColor(calibratedWhite: 0.10, alpha: 1), stroke: nil)
        case .glass:
            rect(r, fill: NSColor(calibratedRed: 0.72, green: 0.88, blue: 0.95, alpha: 1), stroke: nil)
        case .membrane:
            rect(r, fill: NSColor(calibratedRed: 0.85, green: 0.25, blue: 0.25, alpha: 1), stroke: nil)
        case .generic:
            rect(r, fill: NSColor(calibratedWhite: 0.88, alpha: 1), stroke: nil)
        }
        rect(r, fill: nil, stroke: ink, w: 0.4)
    }

    /// Largeurs d'affichage de couches : proportionnelles à l'épaisseur, avec un minimum lisible.
    static func layerWidths(_ e: [Double], total: CGFloat, minShare: Double = 0.045) -> [CGFloat] {
        let sum = e.reduce(0, +)
        guard sum > 0 else { return e.map { _ in total / CGFloat(max(1, e.count)) } }
        let raw = e.map { max($0 / sum, minShare) }
        let s = raw.reduce(0, +)
        return raw.map { CGFloat($0 / s) * total }
    }
}
