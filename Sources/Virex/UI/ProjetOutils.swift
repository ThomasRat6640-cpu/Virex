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

    /// Une pièce du dossier (V-09) : numérotée une seule fois pour le bordereau, les notes et le tableur ; une pièce qu'on ne
    /// peut plus calculer reste dans le dossier, avec son motif (avant : elle était sautée en silence).
    struct Piece {
        let numero: Int
        let calcul: SavedCalc
        let calculateur: (any Calculator)?
        let inputs: Inputs?
        let resultat: CalcResult?
        /// Dernière émission de la pièce, et ses octets archivés quand l'empreinte est intacte.
        var emission: Emission? = nil
        var archive: Data? = nil
        var reference: String { String(calcul.id.uuidString.prefix(8)) }
        var motif: String? {
            if calculateur == nil { return "calculateur « \(calcul.calculatorID) » inconnu de cette version de Virex" }
            if let e = resultat?.error { return "calcul impossible : \(e)" }
            return nil
        }
        var principal: KeyResult? { resultat.flatMap { r in r.keyResults.first(where: \.highlight) ?? r.keyResults.first } }
        var libelleCalcul: String { calculateur?.title ?? calcul.calculatorID }

        /// Ligne d'émission du bordereau : date et indice de la dernière émission, et l'écart avec le calcul d'aujourd'hui.
        var etatEmission: (texte: String, alerte: Bool)? {
            guard let e = emission else { return nil }
            let date = e.date.formatted(date: .numeric, time: .omitted)
            if archive == nil {
                return ("émise le \(date) (ind. \(e.indice)) : archive introuvable ou altérée, note recalculée", true)
            }
            var ecarts: [String] = []
            if let r = resultat, motif == nil {
                let actuels = r.keyResults.map { ResultatFige(label: $0.label, value: $0.value, unit: $0.unit, principal: $0.highlight) }
                if actuels.map({ [$0.label, $0.value, $0.unit] }) != e.resultats.map({ [$0.label, $0.value, $0.unit] }) {
                    ecarts.append(principal.map { "résultats (aujourd'hui : \($0.value) \($0.unit))" } ?? "résultats")
                }
                if r.globalStatus.label != e.statut { ecarts.append("statut") }
            } else if e.statut != "impossible" { ecarts.append(motif.map { "aujourd'hui, \($0)" } ?? "calcul impossible aujourd'hui") }
            // Saisies comparées une fois complétées par les valeurs par défaut (l'écran les complète aussi)
            let defauts = calculateur?.defaults ?? [:]
            if let s = e.saisies, defauts.merging(s, uniquingKeysWith: { _, n in n }) != defauts.merging(calcul.values, uniquingKeysWith: { _, n in n }) { ecarts.append("saisies") }
            if e.objet != calcul.title { ecarts.append("objet") }
            if let c = e.commentaire, c != calcul.comment { ecarts.append("observations") }
            if calcul.indice != e.indice { ecarts.append("indice \(calcul.indice) non émis") }
            if ecarts.isEmpty { return ("émise le \(date) (ind. \(e.indice)), note émise jointe", false) }
            return ("diffère de l'émission du \(date) (ind. \(e.indice)) : \(ecarts.joined(separator: ", ")) ; note émise jointe", true)
        }
        /// Résultat principal tel qu'il figure dans la note jointe (l'émis si l'archive est jointe).
        var principalJoint: ResultatFige? {
            if archive != nil, let e = emission { return e.resultats.first(where: { $0.principal == true }) ?? e.resultats.first }
            return principal.map { ResultatFige(label: $0.label, value: $0.value, unit: $0.unit) }
        }
        var principalTexte: String { principalJoint.map { "\($0.label) : \($0.value) \($0.unit)" } ?? "" }
        var statutJoint: String {
            if archive != nil, let e = emission { return e.statut == "impossible" ? "impossible" : e.statut }
            return motif.map { "impossible : " + $0 } ?? (resultat?.globalStatus.label ?? "")
        }
        var indiceJoint: String { archive != nil ? (emission?.indice ?? calcul.indice) : calcul.indice }
    }

    /// Export d'une note puis enregistrement de son émission (V-09). `url` nil : export annulé, rien n'est émis. Les octets
    /// exportés sont ceux archivés ; l'émission n'est enregistrée qu'après l'export réussi, et seulement pour un calcul
    /// enregistré dans une affaire. Rend l'émission enregistrée, ou nil.
    @MainActor @discardableResult
    static func exporterEtEmettre(vers url: URL?, pdf: Data, resultat r: CalcResult, objet: String, indice: String,
                                  saisies: [String: Value], commentaire: String,
                                  calcul: UUID?, dans projet: UUID?, store: Store, le date: Date = Date()) -> Emission? {
        guard let url else { return nil }
        do { try pdf.write(to: url) } catch { return nil }
        guard let calcul, let projet else { return nil }
        let figes = r.keyResults.map { ResultatFige(label: $0.label, value: $0.value, unit: $0.unit, principal: $0.highlight) }
        if case .success(let e) = store.emettre(pdf: pdf, resultats: figes, statut: r.error != nil ? "impossible" : r.globalStatus.label,
                                                 objet: objet, indice: indice, saisies: saisies, commentaire: commentaire,
                                                 calcul: calcul, dans: projet, le: date) { return e }
        return nil
    }

    /// Octets de l'archive d'une émission, seulement si leur empreinte est celle enregistrée (sinon nil : on ne joint rien d'altéré).
    static func archiveIntacte(_ e: Emission, dans dossier: URL) -> Data? {
        guard !e.archive.contains(".."), let d = try? Data(contentsOf: dossier.appendingPathComponent(e.archive)), Store.empreinte(d) == e.empreinte else { return nil }
        return d
    }

    /// Toutes les pièces de l'affaire, dans l'ordre des dates, sans en sauter aucune.
    /// `archives` : dossier des données ; une pièce déjà émise reprend alors le PDF archivé de sa dernière émission.
    static func pieces(_ p: Project, archives: URL? = nil) -> [Piece] {
        p.calcs.sorted { $0.date < $1.date }.enumerated().map { n, c in
            let r = calculer(c)
            let e = archives == nil ? nil : c.emissions?.last
            return Piece(numero: n + 1, calcul: c, calculateur: r?.0, inputs: r?.1, resultat: r?.2,
                         emission: e, archive: e.flatMap { archiveIntacte($0, dans: archives!) })
        }
    }

    /// Dessine une page A4 et la rend en PDF.
    private static func pageA4(_ dessin: () -> Void) -> PDFDocument? {
        let donnees = NSMutableData()
        var boite = CGRect(x: 0, y: 0, width: 595, height: 842)
        guard let consumer = CGDataConsumer(data: donnees as CFMutableData), let ctx = CGContext(consumer: consumer, mediaBox: &boite, nil) else { return nil }
        ctx.beginPDFPage(nil)
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current = NSGraphicsContext(cgContext: ctx, flipped: false)
        dessin()
        NSGraphicsContext.restoreGraphicsState()
        ctx.endPDFPage(); ctx.closePDF()
        return PDFDocument(data: donnees as Data)
    }

    private static func ajouter(_ d: PDFDocument?, a doc: PDFDocument) {
        guard let d else { return }
        for k in 0..<d.pageCount { if let pg = d.page(at: k) { doc.insert(pg, at: doc.pageCount) } }
    }

    /// Note de projet : le bordereau des pièces (sur autant de pages que nécessaire), puis chaque pièce dans le même ordre.
    /// Une pièce déjà émise (V-09) : sa note est le PDF archivé de la dernière émission, jamais recalculé ; le bordereau dit
    /// la date et l'indice de cette émission, et si le calcul d'aujourd'hui en diffère.
    static func notePDF(_ p: Project, company: Company, archives: URL? = nil) -> Data {
        let doc = PDFDocument()
        let liste = pieces(p, archives: archives)
        // Pagination à la hauteur : la ligne d'émission prend autant de lignes qu'il faut (aucun écart ne doit disparaître)
        func lignesEmission(_ pc: Piece) -> [String] { pc.etatEmission.map { lignes($0.texte, largeur: 473, taille: 7) } ?? [] }
        func hauteur(_ pc: Piece) -> CGFloat { 15 + 10 * CGFloat(lignesEmission(pc).count) }
        let utile1: CGFloat = 38 * 15, utileSuite: CGFloat = 46 * 15
        var tranches: [[Piece]] = [[]]
        var reste = utile1
        for pc in liste {
            if hauteur(pc) > reste { tranches.append([]); reste = utileSuite }
            tranches[tranches.count - 1].append(pc); reste -= hauteur(pc)
        }
        for (k, tranche) in tranches.enumerated() {
            ajouter(pageA4 {
                var y: CGFloat = 790
                if k == 0 {
                    Sk.text("Note de projet", CGPoint(x: 50, y: y), size: 22, bold: true); y -= 30
                    Sk.text(p.name, CGPoint(x: 50, y: y), size: 15, bold: true); y -= 22
                    for (cle, v) in [("Client", p.client.isEmpty ? (p.clientCompany.isEmpty ? p.contactName : p.clientCompany) : p.client), ("Site", p.site),
                                     ("Établie par", company.author.isEmpty ? company.name : company.author), ("Date", Date().formatted(date: .long, time: .omitted))] where !v.isEmpty {
                        Sk.text(cle, CGPoint(x: 50, y: y), size: 10, color: Sk.soft); Sk.text(v, CGPoint(x: 150, y: y), size: 10); y -= 16
                    }
                    y -= 14
                }
                Sk.text(k == 0 ? "Bordereau des pièces (\(liste.count))" : "Bordereau des pièces (suite)", CGPoint(x: 50, y: y), size: 12, bold: true); y -= 18
                for (titre, x) in [("N°", 50.0), ("Pièce", 72.0), ("Ind.", 300.0), ("Réf.", 325.0), ("Résultat principal ou motif", 378.0)] {
                    Sk.text(titre, CGPoint(x: x, y: y), size: 7.5, color: Sk.soft, bold: true)
                }
                y -= 13
                for pc in tranche {
                    Sk.text("\(pc.numero).", CGPoint(x: 50, y: y), size: 8.5, bold: true)
                    Sk.text(Sk.fitted(pc.calcul.title, maxWidth: 222, size: 8.5), CGPoint(x: 72, y: y), size: 8.5)
                    Sk.text(pc.indiceJoint, CGPoint(x: 300, y: y), size: 8.5)
                    Sk.text(pc.reference, CGPoint(x: 325, y: y), size: 7.5, color: Sk.soft)
                    // Note émise jointe : sa colonne garde le résultat émis ; le motif d'aujourd'hui va dans la ligne d'écart
                    if let m = pc.motif, pc.archive == nil {
                        Sk.text(Sk.fitted("impossible : " + m, maxWidth: 167, size: 7.5), CGPoint(x: 378, y: y), size: 7.5, color: Sk.red)
                    } else {
                        Sk.text(Sk.fitted(pc.principalTexte, maxWidth: 167, size: 7.5), CGPoint(x: 378, y: y), size: 7.5, color: Sk.soft)
                    }
                    if let alerte = pc.etatEmission?.alerte {
                        for (i, l) in lignesEmission(pc).enumerated() {
                            Sk.text(l, CGPoint(x: 72, y: y - 10 - 10 * CGFloat(i)), size: 7, color: alerte ? Sk.red : Sk.soft)
                        }
                    }
                    y -= hauteur(pc)
                }
                Sk.text("Virex - bordereau page \(k + 1)/\(tranches.count) · \(liste.count) pièce(s) ; chaque note qui suit porte son indice.", CGPoint(x: 50, y: 40), size: 8, color: Sk.soft)
            }, a: doc)
        }
        for pc in liste {
            if let d = pc.archive, let emise = PDFDocument(data: d) {
                ajouter(emise, a: doc)   // la note remise, telle quelle
            } else if let calc = pc.calculateur, let inp = pc.inputs, let r = pc.resultat, pc.motif == nil {
                ajouter(PDFDocument(data: NotePDF.data(calculator: calc, inputs: inp, result: r,
                                                       ctx: .init(company: company, affaire: p.name, indice: pc.calcul.indice, objet: pc.calcul.title, comment: pc.calcul.comment))), a: doc)
            } else {
                // Pièce impossible : une page à son numéro, avec le motif et les valeurs enregistrées (rien n'est perdu ni deviné)
                ajouter(pageA4 {
                    var y: CGFloat = 790
                    Sk.text("Pièce \(pc.numero) : \(pc.calcul.title)", CGPoint(x: 50, y: y), size: 16, bold: true); y -= 24
                    Sk.text("Impossible à émettre avec cette version : \(pc.motif ?? "")", CGPoint(x: 50, y: y), size: 10, color: Sk.red); y -= 20
                    for (cle, v) in [("Affaire", p.name), ("Indice", pc.calcul.indice), ("Référence", pc.reference), ("Calcul", pc.calcul.calculatorID),
                                     ("Date", pc.calcul.date.formatted(date: .numeric, time: .omitted))] {
                        Sk.text(cle, CGPoint(x: 50, y: y), size: 10, color: Sk.soft); Sk.text(v, CGPoint(x: 150, y: y), size: 10); y -= 16
                    }
                    y -= 10
                    Sk.text("Valeurs enregistrées", CGPoint(x: 50, y: y), size: 11, bold: true); y -= 16
                    for (cle, v) in pc.calcul.values.sorted(by: { $0.key < $1.key }) where y > 60 {
                        Sk.text(cle, CGPoint(x: 50, y: y), size: 9, color: Sk.soft); Sk.text(texteValeur(v), CGPoint(x: 200, y: y), size: 9); y -= 14
                    }
                }, a: doc)
            }
        }
        return doc.dataRepresentation() ?? Data()
    }

    /// Coupe un texte en lignes qui tiennent dans `largeur` points.
    static func lignes(_ s: String, largeur: CGFloat, taille: CGFloat) -> [String] {
        var res: [String] = [], cur = ""
        for mot in s.split(separator: " ").map(String.init) {
            let essai = cur.isEmpty ? mot : cur + " " + mot
            if cur.isEmpty || Sk.textSize(essai, size: taille).width <= largeur { cur = essai } else { res.append(cur); cur = mot }
        }
        if !cur.isEmpty { res.append(cur) }
        return res
    }

    private static func texteValeur(_ v: Value) -> String {
        switch v {
        case .number(let x): return Fmt.n(x, 4)
        case .text(let t): return t
        case .bool(let b): return b ? "oui" : "non"
        }
    }

    /// Export pour tableur (CSV en UTF-8, séparateur « ; », s'ouvre dans Excel ou Numbers) : une ligne par pièce, mêmes
    /// numéros que le bordereau ; une pièce impossible a sa ligne, avec son motif.
    static func tableur(_ p: Project, archives: URL? = nil) -> Data {
        func champ(_ s: String) -> String { "\"" + s.replacingOccurrences(of: "\"", with: "\"\"") + "\"" }
        var lignes = [["Projet", p.name].map(champ).joined(separator: ";"), ""]
        lignes.append(["N°", "Titre", "Calcul", "Catégorie", "Indice", "Réf.", "Date", "Résultat principal", "Valeur", "Unité", "Statut", "Dernière émission"].map(champ).joined(separator: ";"))
        for pc in pieces(p, archives: archives) {
            let k = pc.principalJoint
            lignes.append([String(pc.numero), pc.calcul.title, pc.libelleCalcul, pc.calculateur?.category.name ?? "", pc.indiceJoint, pc.reference,
                           pc.calcul.date.formatted(date: .numeric, time: .omitted), k?.label ?? "", k?.value ?? "", k?.unit ?? "", pc.statutJoint,
                           pc.etatEmission?.texte ?? ""].map(champ).joined(separator: ";"))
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
