import AppKit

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
        }.spec("monthly", ["title": title, "months": months, "needs": needs, "solar": solar])
    }

    /// Schéma de principe d'un chauffe-eau solaire.
    static func solarSchema(collectors: Int, tank vol: Double, collective: Bool) -> Figure {
        let (s, _) = SchemaGenerator.generer("ballon eau chaude sanitaire solaire \(Fmt.n(Double(collectors) * 2.3, 1).replacingOccurrences(of: ",", with: ".")) m2" + (collective ? " collectif" : ""))
        return SchemaRenderer.figure(s, title: "Schéma de principe (ballon \(Fmt.n(vol, 0)) L, appoint électrique)", cartouche: false)
            .spec("solarSchema", ["collectors": collectors, "tank": vol, "collective": collective])
    }
}


extension Fig {
    /// Courbes d'une journée d'hiver et d'une journée d'été : rayonnement et températures du ballon.
    static func typicalDays(winter: [(g: Double, haut: Double, bas: Double)], summer: [(g: Double, haut: Double, bas: Double)], consigne: Double) -> Figure {
        Figure(title: "Journées types : 17 janvier et 16 juillet", aspect: 2.0,
               legend: ["Orange : rayonnement sur les capteurs (échelle de droite). Rouge : haut du ballon. Bleu : bas du ballon. Pointillé : consigne d'appoint."]) { r in
            guard winter.count == 24, summer.count == 24 else { return }
            let half = (r.width - 30) / 2
            for (k, (titre, data)) in [("Hiver", winter), ("Été", summer)].enumerated() {
                let plot = CGRect(x: r.minX + 34 + CGFloat(k) * (half + 4), y: r.minY + 26, width: half - 44, height: r.height - 50)
                Sk.text(titre, CGPoint(x: plot.midX, y: plot.maxY + 6), size: 9, bold: true, h: .center)
                let tmax = 100.0, gmax = 1100.0
                for t in stride(from: 0.0, through: tmax, by: 20) {
                    let y = plot.minY + CGFloat(t / tmax) * plot.height
                    Sk.line(CGPoint(x: plot.minX, y: y), CGPoint(x: plot.maxX, y: y), Sk.faint, w: 0.4)
                    Sk.text("\(Int(t))°", CGPoint(x: plot.minX - 4, y: y), size: 6.5, color: Sk.soft, h: .right, v: .middle)
                    Sk.text("\(Int(t / tmax * gmax))", CGPoint(x: plot.maxX + 3, y: y), size: 6, color: Sk.orange, v: .middle)
                }
                func X(_ h: Int) -> CGFloat { plot.minX + CGFloat(h) / 23 * plot.width }
                let yc = plot.minY + CGFloat(consigne / tmax) * plot.height
                Sk.line(CGPoint(x: plot.minX, y: yc), CGPoint(x: plot.maxX, y: yc), Sk.soft, w: 0.6, dash: [3, 2])
                var g: [CGPoint] = [CGPoint(x: X(0), y: plot.minY)]
                for h in 0..<24 { g.append(CGPoint(x: X(h), y: plot.minY + CGFloat(min(data[h].g, gmax) / gmax) * plot.height)) }
                g.append(CGPoint(x: X(23), y: plot.minY))
                Sk.path(g, close: true, fill: Sk.orange.withAlphaComponent(0.22), stroke: Sk.orange, w: 1)
                Sk.path((0..<24).map { CGPoint(x: X($0), y: plot.minY + CGFloat(min(data[$0].haut, tmax) / tmax) * plot.height) }, stroke: Sk.red, w: 1.6)
                Sk.path((0..<24).map { CGPoint(x: X($0), y: plot.minY + CGFloat(min(data[$0].bas, tmax) / tmax) * plot.height) }, stroke: Sk.blue, w: 1.6)
                Sk.rect(plot, fill: nil, stroke: Sk.ink, w: 0.6)
                for h in stride(from: 0, through: 24, by: 6) { Sk.text("\(h) h", CGPoint(x: plot.minX + CGFloat(h) / 23 * plot.width, y: plot.minY - 4), size: 6.5, color: Sk.soft, h: .center, v: .top) }
            }
        }.spec("typicalDays", ["winter": winter.map { ["g": $0.g, "haut": $0.haut, "bas": $0.bas] }, "summer": summer.map { ["g": $0.g, "haut": $0.haut, "bas": $0.bas] }, "consigne": consigne])
    }
}