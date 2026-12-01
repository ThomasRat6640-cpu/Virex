import AppKit
import Vision

// Tableau électrique « tel que réalisé » (travail d'Ethan, d'abord sous Windows) : appareils posés rangée par rangée,
// schéma unifilaire, étiquettes de repères à l'échelle 1, lecture d'une photo. Calculs dans le cœur (core/TableauRealise.cs,
// API tableau.*) ; dessins traduits ligne à ligne de windows/Virex.Windows/TableauDraw.cs.

struct TableauFamilleR: Identifiable, Hashable { var id, nom, prefixe, groupe: String; var poles: [String]; var calibre, courbe, differentiel, amont: Bool }

enum TableauJSON {
    static let familles: [TableauFamilleR] = (CoreBridge.callAny(["op": "tableau.familles"]) as? [[String: Any]] ?? []).map { f in
        TableauFamilleR(id: f["id"] as? String ?? "", nom: f["nom"] as? String ?? "", prefixe: f["prefixe"] as? String ?? "", groupe: f["groupe"] as? String ?? "",
                        poles: f["poles"] as? [String] ?? [], calibre: f["calibre"] as? Bool ?? false, courbe: f["courbe"] as? Bool ?? false,
                        differentiel: f["differentiel"] as? Bool ?? false, amont: f["amont"] as? Bool ?? false)
    }
    static func famille(_ id: String) -> TableauFamilleR? { familles.first { $0.id == id } }
}

/// Un appareil du tableau, modifiable à l'écran (mêmes champs que TableauAppareil du cœur).
struct TableauAppareilR: Identifiable, Hashable {
    var id = UUID()
    var famille = "disjoncteur", repere = "", circuit = "", poles = "", courbe = "", typeDiff = "", amont = "", reference = "", section = ""
    var calibre: Double = 0, sensibilite: Double = 0
    var rangee = 1

    init(_ d: [String: Any]) {
        famille = d["famille"] as? String ?? "disjoncteur"; repere = d["repere"] as? String ?? ""; circuit = d["circuit"] as? String ?? ""
        poles = d["poles"] as? String ?? ""; courbe = d["courbe"] as? String ?? ""; typeDiff = d["type"] as? String ?? ""; amont = d["amont"] as? String ?? ""
        reference = d["reference"] as? String ?? ""; section = d["section"] as? String ?? ""
        calibre = d["calibre"] as? Double ?? 0; sensibilite = d["sensibilite"] as? Double ?? 0
        rangee = (d["rangee"] as? Int) ?? Int(d["rangee"] as? Double ?? 1)
    }
    var json: [String: Any] {
        ["famille": famille, "repere": repere, "circuit": circuit, "poles": poles, "calibre": calibre, "courbe": courbe, "sensibilite": sensibilite,
         "type": typeDiff, "amont": amont, "reference": reference, "section": section, "rangee": rangee]
    }
}

struct TableauDepartR { var repere, circuit, famille, nomFamille, prefixe, caracteristiques, section: String; var differentiel: Bool
    init(_ d: [String: Any]) {
        repere = d["repere"] as? String ?? ""; circuit = d["circuit"] as? String ?? ""; famille = d["famille"] as? String ?? ""; nomFamille = d["nomFamille"] as? String ?? ""
        prefixe = d["prefixe"] as? String ?? ""; caracteristiques = d["caracteristiques"] as? String ?? ""; section = d["section"] as? String ?? ""; differentiel = d["differentiel"] as? Bool ?? false
    }
}
struct TableauEtiquetteR { var rangee: Int; var debut, largeur: Double; var repere, texte, caracteristiques: String }

/// Le tableau et ce que le cœur en tire.
struct TableauReelR {
    var nom = "Tableau électrique"
    var tri = false
    var modulesParRangee = 13
    var appareils: [TableauAppareilR] = []
    // Résultats
    var colonnes: [(tete: TableauDepartR?, aval: [TableauDepartR])] = []
    var etiquettes: [TableauEtiquetteR] = []
    var alertes: [String] = []
    var nonCompris: [String] = []
    var resume = ""
    var note: ElecNote?
    /// Plan mis en page par le cœur (arbre d'amont vérifié).
    var plan: [String: Any] = [:]

    var json: [String: Any] { ["name": nom, "tri": tri, "modulesParRangee": modulesParRangee, "appareils": appareils.map(\.json)] }

    /// Reprend tout ce que rend le cœur (tableau, colonnes du schéma, étiquettes, note).
    static func depuis(_ r: [String: Any]) -> TableauReelR {
        var t = TableauReelR()
        let tab = r["tableau"] as? [String: Any] ?? [:]
        t.nom = tab["name"] as? String ?? "Tableau électrique"; t.tri = tab["tri"] as? Bool ?? false
        t.modulesParRangee = (tab["modulesParRangee"] as? Int) ?? Int(tab["modulesParRangee"] as? Double ?? 13)
        t.appareils = (tab["appareils"] as? [[String: Any]] ?? []).map(TableauAppareilR.init)
        t.plan = r["plan"] as? [String: Any] ?? [:]
        t.colonnes = (r["colonnes"] as? [[String: Any]] ?? []).map { c in ((c["tete"] as? [String: Any]).map(TableauDepartR.init), (c["aval"] as? [[String: Any]] ?? []).map(TableauDepartR.init)) }
        t.etiquettes = (r["etiquettes"] as? [[String: Any]] ?? []).map { e in
            TableauEtiquetteR(rangee: (e["rangee"] as? Int) ?? Int(e["rangee"] as? Double ?? 1), debut: e["debut"] as? Double ?? 0, largeur: e["largeur"] as? Double ?? 1,
                              repere: e["repere"] as? String ?? "", texte: e["texte"] as? String ?? "", caracteristiques: e["caracteristiques"] as? String ?? "")
        }
        t.alertes = r["alertes"] as? [String] ?? []
        t.nonCompris = r["nonCompris"] as? [String] ?? []
        t.resume = "\(Fmt.n(r["modules"] as? Double ?? 0, 0)) modules sur \(Fmt.n(r["rangees"] as? Double ?? Double(r["rangees"] as? Int ?? 0), 0)) rangée(s), \(Fmt.n(r["modulesLibres"] as? Double ?? 0, 0)) libres"
        t.note = ElecNote(id: "tableau." + t.nom, title: "Tableau réalisé - " + t.nom, reponse: r)
        return t
    }

    func calcule() -> TableauReelR {
        var r = Self.depuis(CoreBridge.call(["op": "tableau.compute", "tableau": json]) ?? [:])
        r.nonCompris = nonCompris
        return r
    }
    func ajout(_ famille: String) -> TableauReelR {
        var t = self
        let tab = CoreBridge.call(["op": "tableau.ajouter", "tableau": json, "famille": famille]) ?? [:]
        t.appareils = (tab["appareils"] as? [[String: Any]] ?? []).map(TableauAppareilR.init)
        return t.calcule()
    }

    // MARK: Dessins

    var unifilaire: Figure { PlanDessin.figure(plan, titre: "Schéma unifilaire - \(nom)") }

    /// Aperçu des étiquettes : chaque rangée en bande de modules, une étiquette par appareil.
    var apercuEtiquettes: Figure {
        let module: CGFloat = 24, hauteur: CGFloat = 46, marge: CGFloat = 16
        let rangees = etiquettes.map(\.rangee).max() ?? 1
        let large = max(CGFloat(modulesParRangee), CGFloat(etiquettes.map { $0.debut + $0.largeur }.max() ?? 0)) * module
        let W = large + 2 * marge + 60, H = CGFloat(rangees) * (hauteur + 18) + 2 * marge
        let me = self
        return Figure(title: "Étiquettes - \(nom)", aspect: W / H) { r in
            NSGraphicsContext.saveGraphicsState()
            let t = NSAffineTransform(); t.translateX(by: r.minX, yBy: r.minY); t.scale(by: r.width / W); t.concat()
            for n in 1...max(1, rangees) {
                let y = H - marge - CGFloat(n) * (hauteur + 18) + 18
                Sk.text("Rangée \(n)", CGPoint(x: marge, y: y + hauteur / 2), size: 8, color: Sk.soft, v: .middle)
                Sk.rect(CGRect(x: marge + 60, y: y, width: CGFloat(me.modulesParRangee) * module, height: hauteur), fill: NSColor(calibratedWhite: 0.97, alpha: 1), stroke: Sk.faint, w: 0.6)
                for e in me.etiquettes where e.rangee == n {
                    let b = CGRect(x: marge + 60 + CGFloat(e.debut) * module, y: y, width: CGFloat(e.largeur) * module, height: hauteur)
                    Sk.rect(b, fill: .white, stroke: Sk.ink, w: 0.9)
                    Sk.text(Sk.fitted(e.repere, maxWidth: b.width - 4, size: 9, bold: true), CGPoint(x: b.midX, y: b.maxY - 9), size: 9, bold: true, h: .center, v: .middle)
                    Sk.text(Sk.fitted(e.texte, maxWidth: b.width - 4, size: 6.5), CGPoint(x: b.midX, y: b.midY - 2), size: 6.5, h: .center, v: .middle)
                    Sk.text(Sk.fitted(e.caracteristiques, maxWidth: b.width - 4, size: 6), CGPoint(x: b.midX, y: b.minY + 7), size: 6, color: Sk.soft, h: .center, v: .middle)
                }
            }
            NSGraphicsContext.restoreGraphicsState()
        }
    }

    /// PDF des étiquettes à l'échelle 1 (A4 paysage) : chaque étiquette aussi large que son appareil (modules × `pas` mm),
    /// avec une ligne de contrôle de 100 mm. Même mise en page que sous Windows.
    func etiquettesPDF(_ url: URL, pas: Double = 17.5, hauteur: Double = 14) {
        func mm(_ v: Double) -> CGFloat { CGFloat(v * 72 / 25.4) }
        var page = CGRect(x: 0, y: 0, width: mm(297), height: mm(210))
        guard let ctx = CGContext(url as CFURL, mediaBox: &page, nil) else { return }
        let gc = NSGraphicsContext(cgContext: ctx, flipped: false)
        var y = 10.0   // en mm depuis le haut
        let largeurUtile = 297.0 - 20
        func Y(_ v: Double) -> CGFloat { page.height - mm(v) }
        func nouvellePage() {
            ctx.beginPDFPage(nil); NSGraphicsContext.current = gc
            y = 10
            Sk.text("Étiquettes de repères - \(nom) - pas de \(Fmt.n(pas, 1)) mm par module", CGPoint(x: mm(10), y: Y(y + 4)), size: 9, bold: true, v: .middle)
            y += 9
        }
        NSGraphicsContext.saveGraphicsState()
        nouvellePage()
        for n in Set(etiquettes.map(\.rangee)).sorted() {
            var bandes: [[TableauEtiquetteR]] = [[]]; var depuis = 0.0
            for e in etiquettes where e.rangee == n {
                if (e.debut + e.largeur - depuis) * pas > largeurUtile && !bandes[bandes.count - 1].isEmpty { bandes.append([]); depuis = e.debut }
                bandes[bandes.count - 1].append(e)
            }
            for bande in bandes where !bande.isEmpty {
                if y + hauteur + 12 > 210 - 22 { ctx.endPDFPage(); nouvellePage() }
                Sk.text("Rangée \(n)", CGPoint(x: mm(10), y: Y(y + 2)), size: 7, color: Sk.soft, v: .middle)
                y += 4
                let origine = bande[0].debut
                for e in bande {
                    let b = CGRect(x: mm(10 + (e.debut - origine) * pas), y: Y(y + hauteur), width: mm(e.largeur * pas), height: mm(hauteur))
                    Sk.rect(b, fill: nil, stroke: .black, w: 0.5)
                    Sk.text(Sk.fitted(e.repere, maxWidth: b.width - 2, size: 9, bold: true), CGPoint(x: b.midX, y: b.maxY - mm(3)), size: 9, color: .black, bold: true, h: .center, v: .middle)
                    Sk.text(Sk.fitted(e.texte, maxWidth: b.width - 2, size: 6.5), CGPoint(x: b.midX, y: b.midY - mm(0.8)), size: 6.5, color: .black, h: .center, v: .middle)
                    Sk.text(Sk.fitted(e.caracteristiques, maxWidth: b.width - 2, size: 6), CGPoint(x: b.midX, y: b.minY + mm(2.2)), size: 6, color: Sk.soft, h: .center, v: .middle)
                }
                y += hauteur + 6
            }
        }
        let yc = 210.0 - 14
        Sk.line(CGPoint(x: mm(10), y: Y(yc)), CGPoint(x: mm(110), y: Y(yc)), .black, w: 0.8)
        Sk.line(CGPoint(x: mm(10), y: Y(yc - 2)), CGPoint(x: mm(10), y: Y(yc + 2)), .black, w: 0.5)
        Sk.line(CGPoint(x: mm(110), y: Y(yc - 2)), CGPoint(x: mm(110), y: Y(yc + 2)), .black, w: 0.5)
        Sk.text("Cette ligne doit mesurer 100 mm. Sinon, réimprimer à 100 % (taille réelle), sans « ajuster à la page ».", CGPoint(x: mm(114), y: Y(yc)), size: 7, color: Sk.soft, v: .middle)
        NSGraphicsContext.restoreGraphicsState()
        ctx.endPDFPage(); ctx.closePDF()
    }

    // MARK: Photo du tableau

    /// Textes lus sur la photo par la reconnaissance de texte du Mac, rangée par rangée (même regroupement que sous Windows).
    static func rangeesLues(_ image: CGImage) -> [[String]] {
        let req = VNRecognizeTextRequest()
        req.recognitionLanguages = ["fr-FR", "en-US"]; req.usesLanguageCorrection = false
        try? VNImageRequestHandler(cgImage: image).perform([req])
        let lignes = (req.results ?? []).compactMap { o -> (String, CGRect)? in
            guard let t = o.topCandidates(1).first?.string else { return nil }
            return (t, o.boundingBox)   // repère normalisé, origine en bas à gauche
        }
        guard !lignes.isEmpty else { return [] }
        let hauteurs = lignes.map(\.1.height).sorted()
        let hMot = hauteurs[hauteurs.count / 2]
        var rangees: [[(String, CGFloat, CGFloat)]] = []
        for (t, r) in lignes.sorted(by: { $0.1.midY > $1.1.midY }) {
            let m = (t, r.minX, r.midY)
            if let k = rangees.firstIndex(where: { rg in abs(rg.map(\.2).reduce(0, +) / CGFloat(rg.count) - m.2) < hMot * 4 }) { rangees[k].append(m) } else { rangees.append([m]) }
        }
        return rangees.map { $0.sorted { $0.1 < $1.1 }.map(\.0) }
    }

    /// Photo → tableau : d'abord les marquages lus sans IA ; s'il y en a trop peu, l'IA embarquée regarde la photo.
    static func depuisPhoto(_ url: URL) async throws -> (TableauReelR, String) {
        guard let img = NSImage(contentsOf: url), let cg = img.cgImage(forProposedRect: nil, context: nil, hints: nil) else {
            throw MoteurIA.Erreur(errorDescription: "Impossible de lire cette photo.")
        }
        let rangees = rangeesLues(cg)
        let lu = depuis(CoreBridge.call(["op": "tableau.marquages", "rangees": rangees]) ?? [:])
        if lu.appareils.count >= 2 { return (lu, "Lu par la reconnaissance de texte du Mac (marquages « C16 », « 40A 30mA »…), sans IA.") }
        guard MoteurIA.disponible else { throw MoteurIA.Erreur(errorDescription: "La photo n'a pas de marquages lisibles sans IA, et l'IA n'est pas installée sur ce Mac.") }
        let r = try await MoteurIA.appeler("tableau.lirePhoto", ["image": try PlanPapier.jpeg(url).base64EncodedString()])
        return (depuis(r), "Proposé par l'IA de Virex : une IA se trompe souvent sur une photo de tableau, compare chaque ligne avec le tableau réel.")
    }
}
