import Foundation
import AppKit
import CoreGraphics

/// Génère une note de calcul A4 imprimable (PDF) à partir d'un calcul et de ses résultats.
enum NotePDF {

    struct Context {
        var company: Company
        var affaire: String
        var indice: String
        var objet: String
        var comment: String
        var date: Date = Date()
    }

    // Géométrie A4 en points (72 dpi)
    private static let pageW: CGFloat = 595.28
    private static let pageH: CGFloat = 841.89
    private static let margin: CGFloat = 46
    private static var contentW: CGFloat { pageW - 2 * margin }

    // Palette
    private static let ink      = NSColor(calibratedWhite: 0.11, alpha: 1)
    private static let inkSoft  = NSColor(calibratedWhite: 0.42, alpha: 1)
    private static let rule     = NSColor(calibratedWhite: 0.80, alpha: 1)
    private static let band     = NSColor(calibratedWhite: 0.955, alpha: 1)
    private static let accent   = NSColor(calibratedRed: 0.09, green: 0.35, blue: 0.62, alpha: 1)
    private static let okColor  = NSColor(calibratedRed: 0.05, green: 0.45, blue: 0.25, alpha: 1)
    private static let warnColor = NSColor(calibratedRed: 0.70, green: 0.45, blue: 0.00, alpha: 1)
    private static let failColor = NSColor(calibratedRed: 0.70, green: 0.13, blue: 0.13, alpha: 1)

    // Polices
    private static func f(_ size: CGFloat, _ w: NSFont.Weight = .regular) -> NSFont {
        .systemFont(ofSize: size, weight: w)
    }
    private static func mono(_ size: CGFloat, _ w: NSFont.Weight = .regular) -> NSFont {
        .monospacedSystemFont(ofSize: size, weight: w)
    }

    // MARK: - Point d'entrée

    static func data(calculator: any Calculator, inputs: Inputs, result: CalcResult, ctx: Context) -> Data {
        let out = NSMutableData()
        guard let consumer = CGDataConsumer(data: out) else { return Data() }
        var mediaBox = CGRect(x: 0, y: 0, width: pageW, height: pageH)
        guard let pdf = CGContext(consumer: consumer, mediaBox: &mediaBox, nil) else { return Data() }

        var r = Renderer(pdf: pdf, ctx: ctx, title: calculator.title)
        r.beginPage()

        // En-tête société + cartouche
        r.drawLetterhead()
        r.drawTitleBlock(objet: ctx.objet.isEmpty ? calculator.title : ctx.objet)

        // 1 — Hypothèses
        r.section("1", "Hypothèses et données d'entrée")
        if let sn = calculator as? SchemaNote, !sn.hypotheses.isEmpty { r.keyValueTable(sn.hypotheses) }   // un schéma n'a pas de formulaire : ses données viennent du plan
        let groups = orderedGroups(inputs.fields)
        for g in groups {
            let rows = inputs.fields.filter { $0.group == g && calculator.isVisible($0, inputs) }.map { fld -> [String] in
                [fld.label, displayValue(fld, inputs)]
            }
            if rows.isEmpty { continue }
            if groups.count > 1 { r.subTitle(g) }
            r.keyValueTable(rows)
        }

        // 2 — Résultats et vérifications
        r.section("2", "Résultats et vérifications")
        if let err = result.error {
            r.calloutBox(title: "Calcul impossible", body: err, color: failColor)
        } else {
            if !result.keyResults.isEmpty { r.keyResultsBlock(result.keyResults) }
            if !result.checks.isEmpty {
                r.checksTable(result.checks)
                r.conformityBadge(result.globalStatus)
            }
            for t in result.tables { r.dataTable(t) }
            for fg in result.figures { r.figure(fg) }
            for c in result.charts { r.psychroChart(c) }
        }

        // 3 — Justification
        if !result.steps.isEmpty {
            r.section("3", "Justification du calcul")
            r.stepsBlock(result.steps)
        }

        // 4 — Références et limites
        let n = result.steps.isEmpty ? "3" : "4"
        r.section(n, "Références normatives et limites de validité")
        if !calculator.references.isEmpty {
            r.subTitle("Références")
            r.bulletList(calculator.references)
        }
        if !calculator.limits.isEmpty {
            r.subTitle("Limites de validité")
            r.bulletList(calculator.limits)
        }
        if !result.notes.isEmpty {
            r.subTitle("Remarques")
            r.bulletList(result.notes)
        }
        if !ctx.comment.isEmpty {
            r.subTitle("Observations du rédacteur")
            r.paragraph(ctx.comment)
        }

        r.drawDisclaimerAndSignature()
        r.endPage()
        pdf.closePDF()
        return out as Data
    }

    private static func orderedGroups(_ fields: [Field]) -> [String] {
        var seen: [String] = []
        for f in fields where !seen.contains(f.group) { seen.append(f.group) }
        return seen
    }

    private static func displayValue(_ f: Field, _ i: Inputs) -> String {
        switch f.kind {
        case .number(let unit, _, _, _): return Fmt.u(i.num(f.id), unit)
        case .choice: return i.choiceLabel(f.id)
        case .toggle: return i.bool(f.id) ? "Oui" : "Non"
        case .text: return i.str(f.id)
        }
    }

    // MARK: - Moteur de rendu paginé

    private struct Renderer {
        let pdf: CGContext
        let ctx: Context
        let title: String
        var y: CGFloat = 0
        var page = 0

        var nsCtx: NSGraphicsContext { NSGraphicsContext(cgContext: pdf, flipped: false) }

        mutating func beginPage() {
            page += 1
            pdf.beginPDFPage(nil)
            NSGraphicsContext.saveGraphicsState()
            NSGraphicsContext.current = nsCtx
            y = pageH - margin
            if page > 1 { drawRunningHeader() }
            drawFooter()
        }

        mutating func endPage() {
            NSGraphicsContext.restoreGraphicsState()
            pdf.endPDFPage()
        }

        /// Passe à la page suivante si la hauteur demandée ne tient plus.
        mutating func ensure(_ h: CGFloat) {
            if y - h < margin + 34 {
                endPage()
                beginPage()
            }
        }

        // MARK: Primitives

        func draw(_ s: String, at p: CGPoint, font: NSFont, color: NSColor = ink) {
            (s as NSString).draw(at: p, withAttributes: [.font: font, .foregroundColor: color])
        }

        /// Dessine un texte dans une largeur donnée et retourne la hauteur occupée.
        @discardableResult
        func drawWrapped(_ s: String, x: CGFloat, y top: CGFloat, width: CGFloat,
                         font: NSFont, color: NSColor = ink, align: NSTextAlignment = .left) -> CGFloat {
            let p = NSMutableParagraphStyle()
            p.alignment = align
            p.lineSpacing = 1.4
            let attrs: [NSAttributedString.Key: Any] = [.font: font, .foregroundColor: color, .paragraphStyle: p]
            let h = height(s, width: width, font: font)
            (s as NSString).draw(in: CGRect(x: x, y: top - h, width: width, height: h), withAttributes: attrs)
            return h
        }

        func height(_ s: String, width: CGFloat, font: NSFont) -> CGFloat {
            let p = NSMutableParagraphStyle()
            p.lineSpacing = 1.4
            let r = (s as NSString).boundingRect(
                with: CGSize(width: width, height: 10000),
                options: [.usesLineFragmentOrigin, .usesFontLeading],
                attributes: [.font: font, .paragraphStyle: p])
            return ceil(r.height) + 2
        }

        func fill(_ r: CGRect, _ c: NSColor) { c.setFill(); NSBezierPath(rect: r).fill() }

        func line(from a: CGPoint, to b: CGPoint, _ c: NSColor = rule, w: CGFloat = 0.6) {
            c.setStroke()
            let p = NSBezierPath()
            p.move(to: a); p.line(to: b); p.lineWidth = w; p.stroke()
        }

        // MARK: En-têtes

        mutating func drawLetterhead() {
            let co = ctx.company
            let logoSide: CGFloat = 54
            var textX = margin

            if let d = co.logoPNG, let img = NSImage(data: d) {
                let box = CGRect(x: margin, y: y - logoSide, width: logoSide, height: logoSide)
                img.draw(in: fitted(img.size, in: box), from: .zero, operation: .sourceOver, fraction: 1)
                textX = margin + logoSide + 14
            }

            var ly = y - 2
            draw(co.name, at: CGPoint(x: textX, y: ly - 15), font: f(15, .bold))
            ly -= 18
            let sub = [co.trade, co.address].filter { !$0.isEmpty }.joined(separator: " · ")
            if !sub.isEmpty { draw(sub, at: CGPoint(x: textX, y: ly - 11), font: f(9), color: inkSoft); ly -= 13 }
            let contact = [co.phone, co.email, co.siret.isEmpty ? "" : "SIRET " + co.siret]
                .filter { !$0.isEmpty }.joined(separator: " · ")
            if !contact.isEmpty { draw(contact, at: CGPoint(x: textX, y: ly - 11), font: f(9), color: inkSoft); ly -= 13 }

            draw("Établi avec Virex", at: CGPoint(x: pageW - margin - 150, y: y - 13),
                 font: f(8.5), color: inkSoft)
            draw("logiciel libre et gratuit", at: CGPoint(x: pageW - margin - 150, y: y - 25),
                 font: f(8.5), color: inkSoft)

            y = min(ly, y - logoSide) - 10
            line(from: CGPoint(x: margin, y: y), to: CGPoint(x: pageW - margin, y: y), ink, w: 1.1)
            y -= 22
        }

        func fitted(_ size: CGSize, in box: CGRect) -> CGRect {
            guard size.width > 0, size.height > 0 else { return box }
            let s = min(box.width / size.width, box.height / size.height)
            let w = size.width * s, h = size.height * s
            return CGRect(x: box.minX + (box.width - w) / 2, y: box.minY + (box.height - h) / 2, width: w, height: h)
        }

        mutating func drawTitleBlock(objet: String) {
            draw("NOTE DE CALCUL", at: CGPoint(x: margin, y: y - 18), font: f(19, .heavy), color: accent)
            y -= 24
            let h = drawWrapped(objet, x: margin, y: y, width: contentW, font: f(12.5, .medium), color: ink)
            y -= h + 14

            // Cartouche : Affaire / Indice / Rédacteur / Date
            let rowH: CGFloat = 32
            let box = CGRect(x: margin, y: y - rowH, width: contentW, height: rowH)
            fill(box, band)
            rule.setStroke()
            let bp = NSBezierPath(rect: box); bp.lineWidth = 0.6; bp.stroke()

            let df = DateFormatter()
            df.locale = Locale(identifier: "fr_FR")
            df.dateStyle = .medium
            let cells: [(String, String)] = [
                ("Affaire", ctx.affaire.isEmpty ? "-" : ctx.affaire),
                ("Indice", ctx.indice),
                ("Rédacteur", ctx.company.author.isEmpty ? "-" : ctx.company.author),
                ("Date", df.string(from: ctx.date))
            ]
            let w = contentW / CGFloat(cells.count)
            for (k, c) in cells.enumerated() {
                let x = margin + CGFloat(k) * w
                if k > 0 { line(from: CGPoint(x: x, y: box.minY), to: CGPoint(x: x, y: box.maxY)) }
                draw(c.0.uppercased(), at: CGPoint(x: x + 8, y: box.maxY - 13), font: f(7, .semibold), color: inkSoft)
                draw(c.1, at: CGPoint(x: x + 8, y: box.minY + 7), font: f(9.5, .medium))
            }
            y = box.minY - 24
        }

        func drawRunningHeader() {
            draw(ctx.company.name, at: CGPoint(x: margin, y: pageH - margin + 6), font: f(8.5, .semibold), color: inkSoft)
            let t = "Note de calcul - " + title
            let w = (t as NSString).size(withAttributes: [.font: f(8.5)]).width
            draw(t, at: CGPoint(x: pageW - margin - w, y: pageH - margin + 6), font: f(8.5), color: inkSoft)
            line(from: CGPoint(x: margin, y: pageH - margin + 1), to: CGPoint(x: pageW - margin, y: pageH - margin + 1))
        }

        func drawFooter() {
            let yy = margin - 14
            line(from: CGPoint(x: margin, y: yy + 12), to: CGPoint(x: pageW - margin, y: yy + 12))
            draw("Virex - logiciel gratuit créé par Thomas RAT, Enzo DEMAILLY et Ethan DILLY", at: CGPoint(x: margin, y: yy), font: f(7.5), color: inkSoft)
            let p = "Page \(page)"
            let w = (p as NSString).size(withAttributes: [.font: f(7.5)]).width
            draw(p, at: CGPoint(x: pageW - margin - w, y: yy), font: f(7.5), color: inkSoft)
        }

        // MARK: Blocs de contenu

        mutating func section(_ num: String, _ titleText: String) {
            ensure(46)
            y -= 6
            let barH: CGFloat = 22
            let box = CGRect(x: margin, y: y - barH, width: contentW, height: barH)
            fill(box, accent.withAlphaComponent(0.10))
            fill(CGRect(x: margin, y: y - barH, width: 3, height: barH), accent)
            draw("\(num).  \(titleText.uppercased())", at: CGPoint(x: margin + 12, y: box.minY + 6.5),
                 font: f(10, .bold), color: accent)
            y = box.minY - 14
        }

        mutating func subTitle(_ s: String) {
            ensure(22)
            draw(s, at: CGPoint(x: margin, y: y - 11), font: f(9.5, .semibold), color: ink)
            y -= 18
        }

        mutating func paragraph(_ s: String) {
            let h = height(s, width: contentW, font: f(9.5))
            ensure(h + 8)
            drawWrapped(s, x: margin, y: y, width: contentW, font: f(9.5), color: ink)
            y -= h + 8
        }

        mutating func bulletList(_ items: [String]) {
            for it in items {
                let w = contentW - 14
                let h = height(it, width: w, font: f(9))
                ensure(h + 5)
                draw("•", at: CGPoint(x: margin + 2, y: y - 11), font: f(9), color: inkSoft)
                drawWrapped(it, x: margin + 14, y: y, width: w, font: f(9), color: ink)
                y -= h + 4
            }
            y -= 6
        }

        /// Tableau à deux colonnes libellé / valeur, en deux colonnes de page.
        mutating func keyValueTable(_ rows: [[String]]) {
            let colGap: CGFloat = 16
            let colW = (contentW - colGap) / 2
            let rowH: CGFloat = 17
            let perCol = Int(ceil(Double(rows.count) / 2.0))
            ensure(CGFloat(perCol) * rowH + 6)
            let top = y
            for (i, r) in rows.enumerated() {
                let col = i / perCol
                let idx = i % perCol
                let x = margin + CGFloat(col) * (colW + colGap)
                let ry = top - CGFloat(idx + 1) * rowH
                if idx % 2 == 0 { fill(CGRect(x: x, y: ry, width: colW, height: rowH), band) }
                draw(r[0], at: CGPoint(x: x + 6, y: ry + 4.5), font: f(8.7), color: inkSoft)
                let vw = (r[1] as NSString).size(withAttributes: [.font: f(8.7, .semibold)]).width
                draw(r[1], at: CGPoint(x: x + colW - 6 - vw, y: ry + 4.5), font: f(8.7, .semibold), color: ink)
            }
            y = top - CGFloat(perCol) * rowH - 12
        }

        mutating func keyResultsBlock(_ rs: [KeyResult]) {
            let cols = min(3, max(1, rs.count))
            let gap: CGFloat = 10
            let w = (contentW - gap * CGFloat(cols - 1)) / CGFloat(cols)
            let h: CGFloat = 52
            var i = 0
            while i < rs.count {
                let slice = Array(rs[i..<min(i + cols, rs.count)])
                ensure(h + 10)
                for (k, r) in slice.enumerated() {
                    let x = margin + CGFloat(k) * (w + gap)
                    let box = CGRect(x: x, y: y - h, width: w, height: h)
                    fill(box, r.highlight ? accent.withAlphaComponent(0.09) : band)
                    (r.highlight ? accent.withAlphaComponent(0.5) : rule).setStroke()
                    let p = NSBezierPath(rect: box); p.lineWidth = r.highlight ? 1.0 : 0.6; p.stroke()
                    drawWrapped(r.label, x: box.minX + 8, y: box.maxY - 6, width: box.width - 16,
                                font: f(7.6, .semibold), color: inkSoft)
                    // La valeur et son unité tiennent toujours dans le cadre (unités longues, ex. « g d'eau/kg d'air sec ») :
                    // même taille si possible, sinon unité plus petite à côté, sinon les deux réduites jusqu'à tenir.
                    let dispo = box.width - 16
                    func larg(_ t: String, _ fo: NSFont) -> CGFloat { (t as NSString).size(withAttributes: [.font: fo]).width }
                    var taille: CGFloat = r.highlight ? 17 : 14
                    let couleur = r.highlight ? accent : ink
                    if r.unit.isEmpty || larg("\(r.value) \(r.unit)", f(taille, .bold)) <= dispo {
                        draw(r.unit.isEmpty ? r.value : "\(r.value) \(r.unit)", at: CGPoint(x: box.minX + 8, y: box.minY + 9), font: f(taille, .bold), color: couleur)
                    } else {
                        var tailleUnite = max(7.5, taille * 0.55)
                        while taille > 9, larg(r.value + " ", f(taille, .bold)) + larg(r.unit, f(tailleUnite, .semibold)) > dispo {
                            taille -= 0.5; tailleUnite = max(6.5, min(tailleUnite, taille * 0.55))
                        }
                        let fv = f(taille, .bold)
                        draw(r.value, at: CGPoint(x: box.minX + 8, y: box.minY + 9), font: fv, color: couleur)
                        draw(r.unit, at: CGPoint(x: box.minX + 8 + larg(r.value + " ", fv), y: box.minY + 9), font: f(tailleUnite, .semibold), color: couleur)
                    }
                }
                y -= h + 10
                i += cols
            }
        }

        mutating func checksTable(_ cs: [Check]) {
            let rowH: CGFloat = 19
            let cols: [CGFloat] = [contentW * 0.46, contentW * 0.19, contentW * 0.19, contentW * 0.16]
            ensure(rowH * CGFloat(cs.count + 1) + 10)

            let head = CGRect(x: margin, y: y - rowH, width: contentW, height: rowH)
            fill(head, ink)
            var x = margin
            for (i, t) in ["Vérification", "Calculé", "Limite", "Statut"].enumerated() {
                draw(t, at: CGPoint(x: x + 6, y: head.minY + 5.5), font: f(8, .semibold), color: .white)
                x += cols[i]
            }
            y = head.minY

            for (i, c) in cs.enumerated() {
                let box = CGRect(x: margin, y: y - rowH, width: contentW, height: rowH)
                if i % 2 == 0 { fill(box, band) }
                var x = margin
                let col = color(for: c.status)
                let cells = [c.label, c.computed, c.limit, c.status.label]
                for (k, t) in cells.enumerated() {
                    let fnt = k == 0 ? f(8.5) : f(8.5, .medium)
                    draw(t, at: CGPoint(x: x + 6, y: box.minY + 5.5), font: fnt, color: k == 3 ? col : ink)
                    x += cols[k]
                }
                line(from: CGPoint(x: margin, y: box.minY), to: CGPoint(x: pageW - margin, y: box.minY))
                y = box.minY
            }
            y -= 12
        }

        func color(for s: Status) -> NSColor {
            switch s {
            case .ok: return okColor
            case .warning: return warnColor
            case .fail: return failColor
            case .info: return inkSoft
            }
        }

        mutating func conformityBadge(_ s: Status) {
            ensure(30)
            let text: String
            switch s {
            case .ok: text = "CONCLUSION : dimensionnement conforme aux vérifications ci-dessus"
            case .warning: text = "CONCLUSION : conforme, mais taux d'utilisation élevé - à vérifier"
            case .fail: text = "CONCLUSION : NON CONFORME - redimensionnement nécessaire"
            case .info: text = "CONCLUSION : résultats indicatifs, sans vérification normative"
            }
            let c = color(for: s)
            let h: CGFloat = 24
            let box = CGRect(x: margin, y: y - h, width: contentW, height: h)
            fill(box, c.withAlphaComponent(0.10))
            fill(CGRect(x: margin, y: y - h, width: 3, height: h), c)
            draw(text, at: CGPoint(x: margin + 12, y: box.minY + 7.5), font: f(9, .bold), color: c)
            y = box.minY - 16
        }

        mutating func stepsBlock(_ steps: [Step]) {
            for s in steps {
                let labelH = height(s.label, width: contentW, font: f(9, .semibold))
                let fw = contentW - 16
                let fH = height(s.formula, width: fw, font: mono(8.6))
                let subH: CGFloat = s.substituted.isEmpty ? 0 : height(s.substituted, width: fw, font: mono(8.6))
                let resH: CGFloat = s.result.isEmpty ? 0 : height(s.result, width: fw, font: mono(9.2, .bold))
                let boxH = fH + subH + resH + (s.substituted.isEmpty ? 0 : 4) + (s.result.isEmpty ? 0 : 4) + 10
                ensure(labelH + 3 + boxH + 11)

                drawWrapped(s.label, x: margin, y: y, width: contentW, font: f(9, .semibold), color: accent)
                y -= labelH + 3

                let boxTop = y
                fill(CGRect(x: margin, y: boxTop - boxH, width: contentW, height: boxH), band)
                fill(CGRect(x: margin, y: boxTop - boxH, width: 2, height: boxH), rule)
                y -= 5
                drawWrapped(s.formula, x: margin + 10, y: y, width: fw, font: mono(8.6), color: inkSoft)
                y -= fH + 4
                if !s.substituted.isEmpty {
                    drawWrapped(s.substituted, x: margin + 10, y: y, width: fw, font: mono(8.6), color: ink)
                    y -= subH + 4
                }
                if !s.result.isEmpty {
                    drawWrapped(s.result, x: margin + 10, y: y, width: fw, font: mono(9.2, .bold), color: ink)
                    y -= resH + 4
                }
                y = boxTop - boxH - 11
            }
        }

        mutating func dataTable(_ t: ResultTable) {
            if !t.title.isEmpty { subTitle(t.title) }
            let n = max(1, t.headers.count)
            let rowH: CGFloat = 17
            // Largeur de chaque colonne selon son contenu ; si le tableau est trop large, l'écriture rétrécit et les textes trop longs sont coupés.
            func larg(_ s: String, _ font: NSFont) -> CGFloat { (s as NSString).size(withAttributes: [.font: font]).width }
            // En-tête long (libellé et unité) : sur deux lignes, coupé avant la parenthèse de l'unité
            func lignesEntete(_ h: String) -> [String] {
                guard let k = h.range(of: " (", options: .backwards), larg(h, f(7.8, .semibold)) > 70 else { return [h] }
                return [String(h[..<k.lowerBound]), String(h[k.upperBound...]).isEmpty ? h : "(" + String(h[k.upperBound...])]
            }
            let entetes = t.headers.map(lignesEntete)
            let hauteurEntete: CGFloat = entetes.contains { $0.count > 1 } ? rowH * 1.75 : rowH
            var natur = (0..<n).map { i in (entetes[i].map { larg($0, f(7.8, .semibold)) }.max() ?? 0) + 12 }
            for row in t.rows { for (ci, c) in row.enumerated() where ci < n { natur[ci] = max(natur[ci], min(larg(c, f(8.2, .regular)) + 12, contentW * 0.42)) } }
            let total = natur.reduce(0, +)
            let ech = min(1, max(0.72, contentW / total))                       // réduction de l'écriture
            let cols = natur.map { $0 * contentW / total }
            var xs: [CGFloat] = [margin]; for w in cols { xs.append(xs.last! + w) }
            func coupe(_ s: String, _ font: NSFont, _ w: CGFloat) -> String {
                if larg(s, font) <= w - 8 { return s }
                var c = s; while c.count > 1 && larg(c + "…", font) > w - 8 { c.removeLast() }
                return c + "…"
            }
            ensure(rowH * 2 + hauteurEntete)

            func drawHeader(_ r: inout Renderer) {
                let head = CGRect(x: margin, y: r.y - hauteurEntete, width: contentW, height: hauteurEntete)
                r.fill(head, ink)
                for (i, lignes) in entetes.enumerated() {
                    let fh = f(7.8 * ech, .semibold)
                    for (l, texte) in lignes.enumerated() {
                        r.draw(coupe(texte, fh, cols[i]), at: CGPoint(x: xs[i] + 5, y: head.maxY - 12.5 - CGFloat(l) * 10), font: fh, color: .white)
                    }
                }
                r.y = head.minY
            }
            drawHeader(&self)

            for (ri, row) in t.rows.enumerated() {
                if y - rowH < margin + 34 {
                    endPage()
                    beginPage()
                    drawHeader(&self)
                }
                let box = CGRect(x: margin, y: y - rowH, width: contentW, height: rowH)
                let isHL = t.highlightRow == ri
                if isHL { fill(box, accent.withAlphaComponent(0.14)) }
                else if ri % 2 == 0 { fill(box, band) }
                for (ci, c) in row.enumerated() where ci < n {
                    let fc = f(8.2 * ech, isHL ? .bold : .regular)
                    draw(coupe(c, fc, cols[ci]), at: CGPoint(x: xs[ci] + 5, y: box.minY + 4.5), font: fc, color: isHL ? accent : ink)
                }
                line(from: CGPoint(x: margin, y: box.minY), to: CGPoint(x: pageW - margin, y: box.minY))
                y = box.minY
            }
            y -= 14
        }

        mutating func figure(_ fg: Figure) {
            let h = (contentW / fg.aspect).rounded()
            var lh: CGFloat = 0
            for l in fg.legend { lh += height(l, width: contentW - 8, font: f(8)) + 1 }
            ensure(h + 26 + lh)
            subTitle(fg.title)
            let box = CGRect(x: margin, y: y - h, width: contentW, height: h)
            NSGraphicsContext.saveGraphicsState()
            NSBezierPath(rect: box).addClip()
            NSColor.white.setFill(); NSBezierPath(rect: box).fill()
            let k = contentW / Figure.designWidth
            let t = NSAffineTransform()
            t.translateX(by: box.minX, yBy: box.minY)
            t.scale(by: k)
            t.concat()
            fg.draw(CGRect(origin: .zero, size: fg.designSize))
            NSGraphicsContext.restoreGraphicsState()
            rule.setStroke()
            let fr = NSBezierPath(rect: box); fr.lineWidth = 0.5; fr.stroke()
            y = box.minY - 6
            for l in fg.legend {
                let hh = drawWrapped(l, x: margin + 4, y: y, width: contentW - 8, font: f(8), color: inkSoft)
                y -= hh + 1
            }
            y -= 10
        }

        mutating func psychroChart(_ c: PsychroChart) {
            let h = (contentW * 0.64).rounded()
            let legend = PsychroRenderer.legend(c)
            ensure(h + 30 + CGFloat(legend.count) * 12)
            subTitle(c.title)
            let box = CGRect(x: margin, y: y - h, width: contentW, height: h)
            PsychroRenderer.draw(c, in: box)
            rule.setStroke()
            let fr = NSBezierPath(rect: box); fr.lineWidth = 0.5; fr.stroke()
            y = box.minY - 6
            for (k, l) in legend.enumerated() {
                let hh = drawWrapped(l, x: margin + 4, y: y, width: contentW - 8, font: f(8, .regular), color: PsychroRenderer.color(k))
                y -= hh + 1
            }
            y -= 10
        }

        mutating func calloutBox(title: String, body: String, color c: NSColor) {
            let bh = height(body, width: contentW - 24, font: f(9))
            let h = bh + 32
            ensure(h + 10)
            let box = CGRect(x: margin, y: y - h, width: contentW, height: h)
            fill(box, c.withAlphaComponent(0.08))
            fill(CGRect(x: margin, y: y - h, width: 3, height: h), c)
            draw(title, at: CGPoint(x: margin + 12, y: box.maxY - 16), font: f(9.5, .bold), color: c)
            drawWrapped(body, x: margin + 12, y: box.maxY - 22, width: contentW - 24, font: f(9), color: ink)
            y = box.minY - 16
        }

        mutating func drawDisclaimerAndSignature() {
            ensure(96)
            y -= 6
            let txt = "Cette note de calcul est établie sous la responsabilité de son rédacteur, à partir des hypothèses déclarées ci-dessus. Les résultats ne valent que pour ces hypothèses et ne dispensent pas, lorsque la réglementation l'exige, de la validation par un bureau d'études ou un ingénieur habilité. Virex est un logiciel gratuit fourni sans garantie."
            let h = height(txt, width: contentW, font: f(7.6))
            drawWrapped(txt, x: margin, y: y, width: contentW, font: f(7.6), color: inkSoft)
            y -= h + 20

            let w: CGFloat = 200
            let x = pageW - margin - w
            line(from: CGPoint(x: x, y: y), to: CGPoint(x: x + w, y: y), inkSoft)
            draw("Signature du rédacteur", at: CGPoint(x: x, y: y - 12), font: f(7.6), color: inkSoft)
            y -= 30
        }
    }
}
