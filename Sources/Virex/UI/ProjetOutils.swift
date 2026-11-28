import SwiftUI
import AppKit
import PDFKit

// Outils de projet repris de l'app Windows (travail d'Enzo) : note de projet en un seul PDF, export pour tableur,
// comparaison de deux variantes d'un même calcul. Chaque calcul est refait par le cœur ; rien n'est calculé ici.

enum ProjetOutils {
    /// Valeurs enregistrées complétées par les valeurs par défaut, puis calcul.
    static func calculer(_ c: SavedCalc) -> (any Calculator, Inputs, CalcResult)? {
        guard let calc = Catalog.calculator(c.calculatorID) else { return nil }
        var v = calc.defaults
        for (k, x) in c.values { v[k] = x }
        let inp = Inputs(values: v, fields: calc.fields)
        return (calc, inp, calc.compute(inp))
    }

    /// Note de projet : une page de synthèse, puis la note de calcul de chaque calcul enregistré, dans l'ordre des dates.
    static func notePDF(_ p: Project, company: Company) -> Data {
        let doc = PDFDocument()
        // Page de synthèse (A4)
        let couverture = NSMutableData()
        var boite = CGRect(x: 0, y: 0, width: 595, height: 842)
        if let consumer = CGDataConsumer(data: couverture as CFMutableData), let ctx = CGContext(consumer: consumer, mediaBox: &boite, nil) {
            ctx.beginPDFPage(nil)
            NSGraphicsContext.saveGraphicsState()
            NSGraphicsContext.current = NSGraphicsContext(cgContext: ctx, flipped: false)
            var y: CGFloat = 790
            Sk.text("Note de projet", CGPoint(x: 50, y: y), size: 22, bold: true); y -= 30
            Sk.text(p.name, CGPoint(x: 50, y: y), size: 15, bold: true); y -= 22
            for (k, v) in [("Client", p.client.isEmpty ? p.contactName : p.client), ("Site", p.site), ("Établie par", company.author.isEmpty ? company.name : company.author),
                           ("Date", Date().formatted(date: .long, time: .omitted))] where !v.isEmpty {
                Sk.text(k, CGPoint(x: 50, y: y), size: 10, color: Sk.soft); Sk.text(v, CGPoint(x: 150, y: y), size: 10); y -= 16
            }
            y -= 14
            Sk.text("Calculs du projet", CGPoint(x: 50, y: y), size: 12, bold: true); y -= 20
            for (n, c) in p.calcs.sorted(by: { $0.date < $1.date }).enumerated() {
                guard let (_, _, r) = calculer(c), y > 60 else { continue }
                let principal = r.keyResults.first(where: \.highlight) ?? r.keyResults.first
                Sk.text("\(n + 1).", CGPoint(x: 50, y: y), size: 9.5, bold: true)
                Sk.text(Sk.fitted(c.title, maxWidth: 250, size: 9.5), CGPoint(x: 70, y: y), size: 9.5)
                Sk.text(principal.map { "\($0.label) : \($0.value) \($0.unit)" }.map { Sk.fitted($0, maxWidth: 170, size: 8.5) } ?? "", CGPoint(x: 330, y: y), size: 8.5, color: Sk.soft)
                Sk.text(r.error != nil ? "impossible" : r.globalStatus.label, CGPoint(x: 545, y: y), size: 8.5, color: r.globalStatus == .fail ? Sk.red : (r.globalStatus == .warning ? Sk.orange : Sk.green), h: .right)
                y -= 15
            }
            Sk.text("Virex - chaque note qui suit est complète et signée de son indice.", CGPoint(x: 50, y: 40), size: 8, color: Sk.soft)
            NSGraphicsContext.restoreGraphicsState()
            ctx.endPDFPage(); ctx.closePDF()
        }
        if let d = PDFDocument(data: couverture as Data) { for k in 0..<d.pageCount { if let pg = d.page(at: k) { doc.insert(pg, at: doc.pageCount) } } }
        for c in p.calcs.sorted(by: { $0.date < $1.date }) {
            guard let (calc, inp, r) = calculer(c) else { continue }
            let data = NotePDF.data(calculator: calc, inputs: inp, result: r,
                                    ctx: .init(company: company, affaire: p.name, indice: c.indice, objet: c.title, comment: c.comment))
            if let d = PDFDocument(data: data) { for k in 0..<d.pageCount { if let pg = d.page(at: k) { doc.insert(pg, at: doc.pageCount) } } }
        }
        return doc.dataRepresentation() ?? Data()
    }

    /// Export pour tableur (CSV en UTF-8, séparateur « ; », s'ouvre dans Excel ou Numbers) : une ligne par calcul.
    static func tableur(_ p: Project) -> Data {
        func champ(_ s: String) -> String { "\"" + s.replacingOccurrences(of: "\"", with: "\"\"") + "\"" }
        var lignes = [["Projet", p.name].map(champ).joined(separator: ";"), ""]
        lignes.append(["N°", "Titre", "Calcul", "Catégorie", "Indice", "Date", "Résultat principal", "Valeur", "Unité", "Statut"].map(champ).joined(separator: ";"))
        for (n, c) in p.calcs.sorted(by: { $0.date < $1.date }).enumerated() {
            guard let (calc, _, r) = calculer(c) else { continue }
            let k = r.keyResults.first(where: \.highlight) ?? r.keyResults.first
            lignes.append([String(n + 1), c.title, calc.title, calc.category.name, c.indice, c.date.formatted(date: .numeric, time: .omitted),
                           k?.label ?? "", k?.value ?? "", k?.unit ?? "", r.error != nil ? "impossible" : r.globalStatus.label].map(champ).joined(separator: ";"))
        }
        return Data(("\u{FEFF}" + lignes.joined(separator: "\r\n")).utf8)
    }
}

/// Deux variantes d'un même calcul côte à côte : saisies, résultats, vérifications ; les lignes qui diffèrent sont surlignées.
struct ComparaisonSheet: View {
    let a: SavedCalc
    let b: SavedCalc
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            ScrollView {
                VStack(alignment: .leading, spacing: 18) {
                    if let (calc, ia, ra) = ProjetOutils.calculer(a), let (_, ib, rb) = ProjetOutils.calculer(b) {
                        Text("Comparaison de variantes").font(.title2.bold())
                        Text("\(calc.title) - les lignes surlignées diffèrent d'une variante à l'autre.").foregroundStyle(.secondary)
                        tableau("Saisies", calc.fields.filter { calc.isVisible($0, ia) || calc.isVisible($0, ib) }.map { f in
                            (f.label, texte(ia.values[f.id] ?? f.defaultValue, f), texte(ib.values[f.id] ?? f.defaultValue, f)) })
                        let libelles = (ra.keyResults + rb.keyResults).map(\.label).reduce(into: [String]()) { if !$0.contains($1) { $0.append($1) } }
                        tableau("Résultats", libelles.map { l in (l, res(ra, l), res(rb, l)) })
                        let verifs = (ra.checks + rb.checks).map(\.label).reduce(into: [String]()) { if !$0.contains($1) { $0.append($1) } }
                        tableau("Vérifications", verifs.map { l in (l, ver(ra, l), ver(rb, l)) } + [("Conclusion", ra.globalStatus.label, rb.globalStatus.label)])
                    }
                }.padding(24)
            }
            HStack { Spacer(); Button("Fermer") { dismiss() }.keyboardShortcut(.defaultAction) }.padding(14)
        }.frame(width: 820, height: 640)
    }

    private func texte(_ v: Value, _ f: Field) -> String {
        switch v {
        case .number(let d):
            if case .number(let u, _, _, _) = f.kind, !u.isEmpty { return Fmt.n(d, 3) + " " + u }
            return Fmt.n(d, 3)
        case .text(let s):
            if case .choice(let cs) = f.kind { return cs.first { $0.id == s }?.label ?? s }
            return s
        case .bool(let b): return b ? "oui" : "non"
        }
    }
    private func res(_ r: CalcResult, _ l: String) -> String { r.keyResults.first { $0.label == l }.map { $0.unit.isEmpty ? $0.value : "\($0.value) \($0.unit)" } ?? "-" }
    private func ver(_ r: CalcResult, _ l: String) -> String { r.checks.first { $0.label == l }.map { "\($0.computed) - \($0.status.label)" } ?? "-" }

    private func tableau(_ titre: String, _ lignes: [(String, String, String)]) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            Text(titre).font(.headline)
            HStack { Text("").frame(width: 260, alignment: .leading); Text(a.title).bold().frame(maxWidth: .infinity, alignment: .leading); Text(b.title).bold().frame(maxWidth: .infinity, alignment: .leading) }.font(.callout)
            ForEach(Array(lignes.enumerated()), id: \.offset) { _, l in
                HStack(alignment: .top) {
                    Text(l.0).foregroundStyle(.secondary).frame(width: 260, alignment: .leading)
                    Text(l.1).frame(maxWidth: .infinity, alignment: .leading)
                    Text(l.2).frame(maxWidth: .infinity, alignment: .leading)
                }
                .font(.callout).padding(.vertical, 3).padding(.horizontal, 6)
                .background(l.1 != l.2 ? Theme.brand.opacity(0.12) : Color.clear, in: RoundedRectangle(cornerRadius: 4))
            }
        }
    }
}
