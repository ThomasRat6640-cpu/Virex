import AppKit
import UniformTypeIdentifiers

// Schémas électriques (travail d'Ethan, d'abord sous Windows) : unifilaire d'un tableau et câblage d'une chaufferie.
// Les calculs viennent du cœur (core/Elec.cs, core/ElecCablage.cs, API elec.*). Ici : appel du cœur et dessin, ligne à ligne
// comme windows/Virex.Windows/ElecDraw.cs et CablageDraw.cs (même repère : origine en bas à gauche).

enum ElecJSON {
    static func call(_ op: String, _ extra: [String: Any] = [:]) -> [String: Any] {
        var q = extra; q["op"] = op
        return CoreBridge.call(q) ?? [:]
    }
}

// MARK: - Unifilaire de tableau

struct ElecLigneR { var repere, nom, courbe, cable, phase: String; var calibre: Double; var sectionAugmentee: Bool }
struct ElecGroupeR { var repere: String; var typeA, tetra: Bool; var calibre: Double; var lignes: [ElecLigneR] }

/// Tableau électrique décrit, calculé par le cœur : de quoi dessiner l'unifilaire et faire la note.
struct ElecTableauR {
    var tableau: [String: Any]          // JSON du tableau (circuits), à renvoyer au cœur
    var nom: String
    var abonnement: Double
    var tri: Bool
    var branchement: Double
    var groupes: [ElecGroupeR]
    var alertes: [String]
    var compris: SchemaGenerator.Comprehension
    var note: ElecNote
    /// Plan mis en page par le cœur (elec.plan).
    var plan: [String: Any] = [:]

    /// Description en français → tableau, puis calcul.
    static func generer(_ texte: String) -> ElecTableauR {
        let g = ElecJSON.call("elec.generate", ["texte": texte])
        let c = g["comprehension"] as? [String: Any] ?? [:]
        let compris = SchemaGenerator.Comprehension(lignes: c["lignes"] as? [String] ?? [], hypotheses: c["hypotheses"] as? [String] ?? [], questions: c["questions"] as? [String] ?? [])
        return calculer(g["tableau"] as? [String: Any] ?? [:], compris: compris)
    }

    static func calculer(_ t: [String: Any], compris: SchemaGenerator.Comprehension) -> ElecTableauR {
        let r = ElecJSON.call("elec.compute", ["tableau": t])
        let res = r["results"] as? [String: Any] ?? [:]
        let groupes = (res["groupes"] as? [[String: Any]] ?? []).map { g in
            ElecGroupeR(repere: g["repere"] as? String ?? "", typeA: g["typeA"] as? Bool ?? false, tetra: g["tetra"] as? Bool ?? false, calibre: g["calibre"] as? Double ?? 0,
                        lignes: (g["lignes"] as? [[String: Any]] ?? []).map { l in
                            ElecLigneR(repere: l["repere"] as? String ?? "", nom: l["nom"] as? String ?? "", courbe: l["courbe"] as? String ?? "", cable: l["cable"] as? String ?? "",
                                       phase: l["phase"] as? String ?? "", calibre: l["calibre"] as? Double ?? 0, sectionAugmentee: l["sectionAugmentee"] as? Bool ?? false) })
        }
        let nom = t["name"] as? String ?? "Tableau électrique"
        return ElecTableauR(tableau: t, nom: nom, abonnement: t["abonnement"] as? Double ?? 9, tri: res["tri"] as? Bool ?? false,
                            branchement: res["branchement"] as? Double ?? 0, groupes: groupes, alertes: res["alertes"] as? [String] ?? [], compris: compris,
                            note: ElecNote(id: "elec." + nom, title: nom, reponse: r), plan: r["plan"] as? [String: Any] ?? [:])
    }

    /// Le schéma unifilaire : le plan du cœur (mêmes folios que sous Windows et dans le DXF).
    var figure: Figure { PlanDessin.figure(plan, titre: "Schéma unifilaire — \(nom)") }
}

/// Note de calcul d'un schéma électrique, présentée comme un calculateur (affichage et PDF communs).
struct ElecNote: Calculator {
    let id: String
    let title: String
    var category: Category { Cat.electricite }
    let reponse: [String: Any]
    var summary: String { reponse["summary"] as? String ?? "" }
    var references: [String] { reponse["references"] as? [String] ?? [] }
    var limits: [String] { reponse["limits"] as? [String] ?? [] }
    var fields: [Field] { [] }
    func compute(_ i: Inputs) -> CalcResult { CoreJSON.result(reponse["note"] as? [String: Any] ?? [:]) }
}

// MARK: - Câblage de chaufferie

struct CablageLiaisonR { var repere, appareil, nom, reference, cable, bornes: String; var puissance: Bool }
struct CablageRegulateurR { var label: String; var sondes, contacts, relais, analogiques: Int; var liaisons: [CablageLiaisonR] }
struct CablageAlimR { var cable, protection: String }

/// Câblage électrique d'une chaufferie, déduit d'un schéma P&ID par le cœur.
struct CablageR {
    var titre: String
    var regulateurs: [CablageRegulateurR]
    var alimentations: [CablageAlimR]
    var texteTableau: String
    var note: ElecNote
    var plan: [String: Any] = [:]
    /// Schéma P&ID d'origine (pour l'export DXF par le cœur).
    var schema: [String: Any] = [:]

    static func depuis(_ s: Schema) -> CablageR {
        let r = ElecJSON.call("elec.cablage", ["schema": PidJSON.encode(s)])
        let res = r["results"] as? [String: Any] ?? [:]
        func i(_ d: [String: Any], _ k: String) -> Int { (d[k] as? Int) ?? Int(d[k] as? Double ?? 0) }
        let regs = (res["regulateurs"] as? [[String: Any]] ?? []).map { g in
            CablageRegulateurR(label: g["label"] as? String ?? "", sondes: i(g, "entreesSonde"), contacts: i(g, "entreesContact"), relais: i(g, "sortiesRelais"), analogiques: i(g, "sortiesAnalogiques"),
                               liaisons: (g["liaisons"] as? [[String: Any]] ?? []).map { l in
                                   CablageLiaisonR(repere: l["repere"] as? String ?? "", appareil: l["appareil"] as? String ?? "", nom: l["nom"] as? String ?? "",
                                                   reference: l["reference"] as? String ?? "", cable: l["cable"] as? String ?? "", bornes: l["bornes"] as? String ?? "",
                                                   puissance: l["puissance"] as? Bool ?? false) })
        }
        let alims = (res["alimentations"] as? [[String: Any]] ?? []).map { CablageAlimR(cable: $0["cable"] as? String ?? "", protection: $0["protection"] as? String ?? "") }
        let titre = "Câblage électrique — " + s.name
        return CablageR(titre: titre, regulateurs: regs, alimentations: alims, texteTableau: r["tableau"] as? String ?? "",
                        note: ElecNote(id: "cablage." + s.id.uuidString, title: titre, reponse: r), plan: r["plan"] as? [String: Any] ?? [:], schema: PidJSON.encode(s) as? [String: Any] ?? [:])
    }

    var figure: Figure { PlanDessin.figure(plan, titre: titre) }
}

// MARK: - Plan mis en page par le cœur (core/Elec/Plan.cs) : folios, traits, textes, symboles et attributs

/// Dessin d'un plan électrique (JSON de elec.plan) : aucune position n'est calculée ici, comme windows/Virex.Windows/PlanDraw.cs.
enum PlanDessin {
    static func figure(_ plan: [String: Any], titre: String) -> Figure {
        let folios = plan["folios"] as? [[String: Any]] ?? []
        let n = CGFloat(max(1, folios.count))
        let symboles = plan["symboles"] as? [String: [[String: Any]]] ?? [:]
        return Figure(title: titre, aspect: 420 / (297 * n)) { r in
            let k = r.width / 420
            NSGraphicsContext.saveGraphicsState()
            let t = NSAffineTransform(); t.translateX(by: r.minX, yBy: r.minY); t.concat()
            for (i, f) in folios.enumerated() { dessiner(f, oy: (n - 1 - CGFloat(i)) * 297 * k, k: k, symboles: symboles) }
            NSGraphicsContext.restoreGraphicsState()
        }
    }

    private static func d(_ o: [String: Any], _ c: String) -> CGFloat { CGFloat((o[c] as? Double) ?? Double(o[c] as? Int ?? 0)) }
    private static func couleur(_ calque: String) -> NSColor {
        switch calque { case "ELEC-TERRE": return Sk.green; case "ELEC-230V": return Sk.red; case "ELEC-TBT": return Sk.blue; default: return Sk.ink }
    }
    private static func texte(_ s: String, _ p: CGPoint, h: CGFloat, align: Int, angle: CGFloat, gras: Bool, k: CGFloat, c: NSColor) {
        Sk.text(s, p, size: h * k / 0.7, color: c, bold: gras, h: align == 1 ? .center : align == 2 ? .right : .left, v: .bottom, angle: angle)
    }

    private static func dessiner(_ f: [String: Any], oy: CGFloat, k: CGFloat, symboles: [String: [[String: Any]]]) {
        func P(_ x: CGFloat, _ y: CGFloat) -> CGPoint { CGPoint(x: x * k, y: y * k + oy) }
        for t in f["traits"] as? [[String: Any]] ?? [] {
            let c = couleur(t["calque"] as? String ?? "")
            Sk.line(P(d(t, "x1"), d(t, "y1")), P(d(t, "x2"), d(t, "y2")), c, w: max(0.5, d(t, "epaisseur") * k), dash: (t["pointille"] as? Bool ?? false) ? [4, 3] : [])
        }
        for t in f["textes"] as? [[String: Any]] ?? [] {
            texte(t["t"] as? String ?? "", P(d(t, "x"), d(t, "y")), h: d(t, "h"), align: t["align"] as? Int ?? 0, angle: d(t, "angle"), gras: t["gras"] as? Bool ?? false, k: k, c: couleur(t["calque"] as? String ?? ""))
        }
        for o in f["objets"] as? [[String: Any]] ?? [] {
            let x = d(o, "x"), y = d(o, "y"), c = couleur(o["calque"] as? String ?? "")
            for pr in symboles[o["symbole"] as? String ?? ""] ?? [] {
                let q = (pr["p"] as? [Double] ?? []).map { CGFloat($0) }
                switch pr["type"] as? String ?? "" {
                case "line": Sk.line(P(x + q[0], y + q[1]), P(x + q[2], y + q[3]), c, w: 1.1)
                case "dash": Sk.path(stride(from: 0, to: q.count - 1, by: 2).map { P(x + q[$0], y + q[$0 + 1]) }, stroke: c, w: 0.7, dash: [2, 1.5])
                case "circle": Sk.circle(P(x + q[0], y + q[1]), r: d(pr, "r") * k, fill: nil, stroke: c, w: 1)
                case "solid": Sk.path([P(x + q[0], y + q[1]), P(x + q[2], y + q[3]), P(x + q[4], y + q[5])], close: true, fill: c, stroke: nil)
                case "text": texte(pr["t"] as? String ?? "", P(x + q[0], y + q[1]), h: d(pr, "r"), align: 1, angle: 0, gras: false, k: k, c: c)
                case "rect": let a = P(x + q[0], y + q[1]); Sk.rect(CGRect(x: a.x, y: a.y, width: q[2] * k, height: q[3] * k), fill: .white, stroke: c, w: 1)
                default: break
                }
            }
            for e in o["etiquettes"] as? [[String: Any]] ?? [] {
                texte(e["texte"] as? String ?? "", P(x + d(e, "dx"), y + d(e, "dy")), h: d(e, "h"), align: e["align"] as? Int ?? 0, angle: d(e, "angle"), gras: e["gras"] as? Bool ?? false, k: k, c: Sk.ink)
            }
        }
    }

    /// Export AutoCAD : un DXF par folio (elec.dxf du cœur). Le folio 1 au nom choisi, les suivants « -2 », « -3 »…
    static func exporterDXF(_ requete: [String: Any], nom: String) {
        let p = NSSavePanel()
        p.allowedContentTypes = [UTType(filenameExtension: "dxf") ?? .data]; p.nameFieldStringValue = nom.replacingOccurrences(of: "/", with: "-") + " - plan.dxf"
        guard p.runModal() == .OK, let u = p.url else { return }
        var q = requete; q["op"] = "elec.dxf"
        let folios = (CoreBridge.callAny(q) as? [String]) ?? []
        for (i, dxf) in folios.enumerated() {
            let cible = i == 0 ? u : u.deletingLastPathComponent().appendingPathComponent(u.deletingPathExtension().lastPathComponent + "-\(i + 1).dxf")
            try? dxf.write(to: cible, atomically: true, encoding: .ascii)
        }
    }
}

// MARK: - Deux téléchargements pour chaque plan : PDF et AutoCAD

enum PlanExport {
    /// Une figure seule (schéma P&ID), sur une page A3 en paysage.
    static func pdf(_ f: Figure, nom: String) { pages([f], nom: nom) }

    /// Un plan électrique : une page A3 par folio (même mise en page que le DXF).
    static func pdf(plan: [String: Any], nom: String) {
        let folios = plan["folios"] as? [[String: Any]] ?? []
        let figures = folios.map { f -> Figure in var p = plan; p["folios"] = [f]; return PlanDessin.figure(p, titre: nom) }
        pages(figures.isEmpty ? [PlanDessin.figure(plan, titre: nom)] : figures, nom: nom)
    }

    private static func pages(_ figures: [Figure], nom: String) {
        let p = NSSavePanel()
        p.allowedContentTypes = [.pdf]; p.nameFieldStringValue = nom.replacingOccurrences(of: "/", with: "-") + " - plan.pdf"
        guard p.runModal() == .OK, let u = p.url else { return }
        let largeur: CGFloat = 1190.55, hauteur: CGFloat = 841.89   // A3 paysage, en points
        var boite = CGRect(x: 0, y: 0, width: largeur, height: hauteur)
        guard let ctx = CGContext(u as CFURL, mediaBox: &boite, nil) else { return }
        for f in figures {
            ctx.beginPDFPage(nil)
            NSGraphicsContext.saveGraphicsState()
            NSGraphicsContext.current = NSGraphicsContext(cgContext: ctx, flipped: false)
            NSColor.white.setFill(); boite.fill()
            let marge: CGFloat = 20, w = largeur - 2 * marge, h = hauteur - 2 * marge
            let lw = min(w, h * f.aspect), lh = lw / f.aspect
            f.draw(CGRect(x: (largeur - lw) / 2, y: (hauteur - lh) / 2, width: lw, height: lh))
            NSGraphicsContext.restoreGraphicsState()
            ctx.endPDFPage()
        }
        ctx.closePDF()
    }
}
