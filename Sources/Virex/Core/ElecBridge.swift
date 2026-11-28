import AppKit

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
                            note: ElecNote(id: "elec." + nom, title: nom, reponse: r))
    }

    /// Le schéma unifilaire, dessiné comme sous Windows (ElecDraw).
    var figure: Figure {
        let col: CGFloat = 40, marge: CGFloat = 30, ecart: CGFloat = 26, largeurMin: CGFloat = 130, haut: CGFloat = 410
        let largeurs = groupes.map { max(largeurMin, CGFloat($0.lignes.count) * col) }
        let largeur = max(560, 2 * marge + largeurs.reduce(0, +) + ecart * CGFloat(max(0, largeurs.count - 1)))
        let me = self
        return Figure(title: "Schéma unifilaire - \(nom)", aspect: largeur / haut) { r in
            let k = r.width / largeur
            NSGraphicsContext.saveGraphicsState()
            let t = NSAffineTransform(); t.translateX(by: r.minX, yBy: r.minY); t.scale(by: k); t.concat()
            ElecDessin.unifilaire(me, largeurs: largeurs, largeur: largeur)
            NSGraphicsContext.restoreGraphicsState()
        }
    }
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
        let titre = "Câblage électrique - " + s.name
        return CablageR(titre: titre, regulateurs: regs, alimentations: alims, texteTableau: r["tableau"] as? String ?? "",
                        note: ElecNote(id: "cablage." + s.id.uuidString, title: titre, reponse: r))
    }

    var figure: Figure {
        let col: CGFloat = 78, marge: CGFloat = 30, ecart: CGFloat = 40, largeurMin: CGFloat = 230, haut: CGFloat = 500
        let largeurs = regulateurs.map { max(largeurMin, CGFloat($0.liaisons.count) * col) }
        let largeur = max(560, 2 * marge + largeurs.reduce(0, +) + ecart * CGFloat(max(0, largeurs.count - 1)))
        let me = self
        return Figure(title: titre, aspect: largeur / haut) { r in
            let k = r.width / largeur
            NSGraphicsContext.saveGraphicsState()
            let t = NSAffineTransform(); t.translateX(by: r.minX, yBy: r.minY); t.scale(by: k); t.concat()
            ElecDessin.cablage(me, largeurs: largeurs, largeur: largeur)
            NSGraphicsContext.restoreGraphicsState()
        }
    }
}

// MARK: - Dessins (traduction de ElecDraw.cs et CablageDraw.cs)

enum ElecDessin {
    static func unifilaire(_ t: ElecTableauR, largeurs: [CGFloat], largeur: CGFloat) {
        let col: CGFloat = 40, marge: CGFloat = 30, ecart: CGFloat = 26, haut: CGFloat = 410
        let nArrivee: CGFloat = 34, nBus: CGFloat = 96, nDiff: CGFloat = 124, nSousBus: CGFloat = 156, nDisj: CGFloat = 182, nDepart: CGFloat = 214, nTexte: CGFloat = 222
        func Y(_ h: CGFloat) -> CGFloat { haut - h }
        func P(_ x: CGFloat, _ y: CGFloat) -> CGPoint { CGPoint(x: x, y: y) }
        func fil(_ x: CGFloat, _ h0: CGFloat, _ h1: CGFloat) { Sk.line(P(x, Y(h0)), P(x, Y(h1)), Sk.ink, w: 1.1) }

        let xa = marge + col / 2
        Sk.text(t.nom, P(marge, Y(14)), size: 11, bold: true, v: .middle)
        Sk.arrow(P(xa, Y(nArrivee - 8)), P(xa, Y(nArrivee + 6)), Sk.ink, w: 1.1, head: 5)
        fil(xa, nArrivee, nArrivee + 16)
        disjoncteur(P(xa, Y(nArrivee + 31)))
        fil(xa, nArrivee + 46, nBus)
        Sk.text("Disjoncteur de branchement", P(xa + 14, Y(nArrivee + 25)), size: 8, bold: true, v: .middle)
        Sk.text("Réglage \(Fmt.n(t.branchement, 0)) A · \(t.tri ? "triphasé 400 V" : "monophasé 230 V") · abonnement \(Fmt.n(t.abonnement, 0)) kVA",
                P(xa + 14, Y(nArrivee + 37)), size: 7.5, color: Sk.soft, v: .middle)

        var x0 = marge, xDernier = xa
        var departs: [(CGFloat, ElecGroupeR)] = []
        for (k, g) in t.groupes.enumerated() { departs.append((x0, g)); xDernier = x0 + col / 2; x0 += largeurs[k] + ecart }
        Sk.line(P(xa, Y(nBus)), P(xDernier, Y(nBus)), Sk.ink, w: 1.8)

        for (gx, g) in departs {
            let xi = gx + col / 2
            fil(xi, nBus, nDiff - 15)
            Sk.circle(P(xi, Y(nBus)), r: 1.8, fill: Sk.ink, stroke: nil)
            differentiel(P(xi, Y(nDiff)))
            fil(xi, nDiff + 15, nSousBus)
            Sk.text("\(g.repere) · \(Fmt.n(g.calibre, 0)) A", P(xi + 12, Y(nDiff - 6)), size: 8, bold: true, v: .middle)
            Sk.text("30 mA · type \(g.typeA ? "A" : "AC")\(g.tetra ? " · 4 pôles" : "")", P(xi + 12, Y(nDiff + 6)), size: 7.5, color: Sk.soft, v: .middle)
            Sk.line(P(xi, Y(nSousBus)), P(gx + col * (CGFloat(g.lignes.count) - 0.5), Y(nSousBus)), Sk.ink, w: 1.8)
            for (k, l) in g.lignes.enumerated() {
                let x = gx + col * (CGFloat(k) + 0.5)
                Sk.circle(P(x, Y(nSousBus)), r: 1.8, fill: Sk.ink, stroke: nil)
                fil(x, nSousBus, nDisj - 15)
                disjoncteur(P(x, Y(nDisj)))
                fil(x, nDisj + 15, nDepart)
                Sk.path([P(x - 3, Y(nDepart - 4)), P(x, Y(nDepart + 1)), P(x + 3, Y(nDepart - 4))], close: true, fill: Sk.ink, stroke: nil)
                Sk.text(Sk.fitted("\(l.repere)  \(l.nom)", maxWidth: haut - nTexte - 22, size: 8, bold: true), P(x - 7, Y(nTexte)), size: 8, bold: true, h: .right, v: .middle, angle: 90)
                let detail = "\(Fmt.n(l.calibre, 0)) A \(l.courbe) · \(l.cable)" + (t.tri ? " · " + l.phase : "")
                Sk.text(detail, P(x + 7, Y(nTexte)), size: 7.5, color: l.sectionAugmentee ? Sk.orange : Sk.soft, h: .right, v: .middle, angle: 90)
            }
        }
        Sk.text("Schéma de principe - à faire valider par un électricien qualifié", P(largeur - marge, Y(haut - 10)), size: 7, color: Sk.soft, h: .right, v: .middle)
    }

    static func disjoncteur(_ c: CGPoint) {
        func P(_ x: CGFloat, _ y: CGFloat) -> CGPoint { CGPoint(x: x, y: y) }
        Sk.line(P(c.x, c.y + 15), P(c.x, c.y + 7), Sk.ink, w: 1.1)
        Sk.line(P(c.x - 2.6, c.y + 9.6), P(c.x + 2.6, c.y + 4.4), Sk.ink, w: 1.1)
        Sk.line(P(c.x - 2.6, c.y + 4.4), P(c.x + 2.6, c.y + 9.6), Sk.ink, w: 1.1)
        Sk.line(P(c.x, c.y - 7), P(c.x - 7.5, c.y + 6), Sk.ink, w: 1.1)
        Sk.line(P(c.x, c.y - 7), P(c.x, c.y - 15), Sk.ink, w: 1.1)
    }

    static func differentiel(_ c: CGPoint) {
        func P(_ x: CGFloat, _ y: CGFloat) -> CGPoint { CGPoint(x: x, y: y) }
        Sk.line(P(c.x, c.y + 15), P(c.x, c.y + 7), Sk.ink, w: 1.1)
        Sk.line(P(c.x, c.y - 5), P(c.x - 7.5, c.y + 7), Sk.ink, w: 1.1)
        Sk.line(P(c.x, c.y - 5), P(c.x, c.y - 15), Sk.ink, w: 1.1)
        Sk.circle(P(c.x, c.y - 10.5), r: 3.4, fill: nil, stroke: Sk.ink, w: 1)
        Sk.path([P(c.x - 3.4, c.y - 10.5), P(c.x - 10, c.y - 10.5), P(c.x - 10, c.y + 1), P(c.x - 3.75, c.y + 1)], stroke: Sk.ink, w: 0.7, dash: [2, 1.5])
    }

    static func cablage(_ c: CablageR, largeurs: [CGFloat], largeur: CGFloat) {
        let col: CGFloat = 78, marge: CGFloat = 30, ecart: CGFloat = 40, largeurMin: CGFloat = 230, haut: CGFloat = 500
        let nAlim: CGFloat = 40, nRegHaut: CGFloat = 50, nRegBas: CGFloat = 104, nBoiteHaut: CGFloat = 296, nBoiteBas: CGFloat = 330
        func Y(_ h: CGFloat) -> CGFloat { haut - h }
        func P(_ x: CGFloat, _ y: CGFloat) -> CGPoint { CGPoint(x: x, y: y) }
        Sk.text(c.titre, P(marge, Y(14)), size: 11, bold: true, v: .middle)
        var x0 = marge
        for (n, g) in c.regulateurs.enumerated() {
            let large = CGFloat(g.liaisons.count) * col
            if n < c.alimentations.count {
                let a = c.alimentations[n]
                Sk.text("Alimentation 230 V · \(a.cable) · \(a.protection.replacingOccurrences(of: "Disjoncteur", with: "disjoncteur"))", P(x0, Y(nAlim)), size: 7, color: Sk.soft, v: .middle)
            }
            Sk.rect(CGRect(x: x0, y: Y(nRegBas), width: max(large, largeurMin), height: nRegBas - nRegHaut), fill: NSColor(calibratedWhite: 0.96, alpha: 1), stroke: Sk.ink, w: 1.1, radius: 4)
            Sk.text(g.label, P(x0 + 8, Y(nRegHaut + 12)), size: 9, bold: true, v: .middle)
            Sk.text("\(g.sondes) entrée(s) sonde · \(g.contacts) entrée(s) tout ou rien · \(g.relais) sortie(s) relais\(g.analogiques > 0 ? " · \(g.analogiques) sortie(s) analogique(s)" : "")",
                    P(x0 + 8, Y(nRegHaut + 25)), size: 7, color: Sk.soft, v: .middle)
            for (k, l) in g.liaisons.enumerated() {
                let x = x0 + col * (CGFloat(k) + 0.5)
                let couleur = l.puissance ? Sk.red : Sk.blue
                Sk.text(Sk.fitted(l.bornes, maxWidth: col - 4, size: 6), P(x, Y(nRegBas - 9)), size: 6, h: .center, v: .middle)
                Sk.rect(CGRect(x: x - 3, y: Y(nRegBas) - 3, width: 6, height: 6), fill: .white, stroke: Sk.ink, w: 0.8)
                Sk.line(P(x, Y(nRegBas + 3)), P(x, Y(nBoiteHaut)), couleur, w: l.puissance ? 1.4 : 1.1, dash: l.puissance ? [] : [4, 3])
                Sk.text("\(l.repere) · \(l.cable)", P(x - 7, Y(nRegBas + 14)), size: 7, h: .right, v: .middle, angle: 90)
                Sk.rect(CGRect(x: x - (col - 10) / 2, y: Y(nBoiteBas), width: col - 10, height: nBoiteBas - nBoiteHaut), fill: .white, stroke: Sk.ink, w: 1, radius: 3)
                Sk.text(Sk.fitted(l.appareil, maxWidth: col - 14, size: 7.5, bold: true), P(x, Y(nBoiteHaut + 11)), size: 7.5, bold: true, h: .center, v: .middle)
                Sk.text(Sk.fitted(l.nom, maxWidth: col - 14, size: 6), P(x, Y(nBoiteHaut + 24)), size: 6, color: Sk.soft, h: .center, v: .middle)
                let ref = l.reference.hasPrefix("Générique - ") ? String(l.reference.dropFirst("Générique - ".count)) : l.reference
                Sk.text(Sk.fitted(ref, maxWidth: haut - nBoiteBas - 50, size: 6.5), P(x, Y(nBoiteBas + 6)), size: 6.5, color: Sk.soft, h: .right, v: .middle, angle: 90)
            }
            x0 += largeurs[n] + ecart
        }
        let yl = Y(haut - 22)
        Sk.line(P(marge, yl), P(marge + 26, yl), Sk.red, w: 1.4)
        Sk.text("230 V", P(marge + 32, yl), size: 7, color: Sk.soft, v: .middle)
        Sk.line(P(marge + 70, yl), P(marge + 96, yl), Sk.blue, w: 1.1, dash: [4, 3])
        Sk.text("Très basse tension : sondes, contacts, bus (à séparer du 230 V)", P(marge + 102, yl), size: 7, color: Sk.soft, v: .middle)
        Sk.text("Schéma de principe - à faire valider par un électricien qualifié", P(largeur - marge, Y(haut - 10)), size: 7, color: Sk.soft, h: .right, v: .middle)
    }
}
