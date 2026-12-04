import SwiftUI
import AppKit

/// `Virex --snapshot <dossier> [--dark] [id de calculateur…]` : rend les écrans de l'app en PNG, hors écran.
/// Sert à contrôler le rendu sans ouvrir l'app. Aucune donnée de l'utilisateur n'est lue ni modifiée.
enum Snapshot {
    @MainActor static var active = false
    private final class OffscreenWindow: NSWindow {
        override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect { frameRect }
    }

    @MainActor static func runIfRequested() {
        let args = CommandLine.arguments
        guard let k = args.firstIndex(of: "--snapshot"), k + 1 < args.count else { return }
        active = true
        let dir = URL(fileURLWithPath: args[k + 1])
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        let dark = args.contains("--dark")
        let ids = args.dropFirst(k + 2).filter { !$0.hasPrefix("--") }
        let app = NSApplication.shared
        app.setActivationPolicy(.accessory)
        let store = Store(inMemory: true)
        store.recents = ["froid.chambre-detail", "chauf.vase-expansion", "elec.chute-tension"]
        store.favorites = ["froid.chambre-detail"]
        store.profile = Profile(firstName: "Thomas", lastName: "Rat", jobTitle: "Technicien de maintenance", email: "t.fr", phone: "", hasCompany: true)
        store.company.name = "Engie Solutions"
        var pr = Project(name: "Chambre froide atelier 3"); pr.clientCompany = "Tatoin Industrie"; pr.contactName = "Enzo Demailli"; pr.contactRole = "responsable maintenance"
        store.projects = [pr]
        let appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
        let suffix = dark ? "-sombre" : ""

        func shoot<V: View>(_ name: String, size: CGSize?, _ view: V) {
            let host = NSHostingView(rootView: view.environmentObject(store))
            host.appearance = appearance
            let sz = size ?? host.fittingSize
            let win = OffscreenWindow(contentRect: NSRect(x: -30000, y: -30000, width: sz.width, height: sz.height),
                                      styleMask: size == nil ? [.borderless] : [.titled, .closable, .resizable, .fullSizeContentView],
                                      backing: .buffered, defer: false)
            win.appearance = appearance
            win.contentView = host
            win.setFrame(NSRect(x: -30000, y: -30000, width: sz.width, height: sz.height), display: true)
            win.orderFrontRegardless()
            RunLoop.main.run(until: Date().addingTimeInterval(1.0))
            let target: NSView = win.contentView?.superview ?? host
            target.layoutSubtreeIfNeeded()
            if let rep = target.bitmapImageRepForCachingDisplay(in: target.bounds) {
                target.cacheDisplay(in: target.bounds, to: rep)
                if let png = rep.representation(using: .png, properties: [:]) {
                    try? png.write(to: dir.appendingPathComponent(name + suffix + ".png"))
                    print("écrit \(name + suffix).png (\(Int(target.bounds.width))×\(Int(target.bounds.height)))")
                }
            }
            win.orderOut(nil)
        }

        let window = CGSize(width: 1400, height: 880)
        // --corbeille : page Corbeille avec une affaire retirée (V-20), affaire fictive
        if args.contains("--corbeille") {
            var retiree = Project(name: "Chaufferie école (essai)")
            retiree.calcs = ["A", "B", "C"].map { SavedCalc(calculatorID: "chauf.vase-expansion", title: "Vase d'expansion", values: [:], indice: $0) }
            store.projects.append(retiree)
            store.mettreALaCorbeille(retiree.id)
            // Un plan retiré, lié à une affaire fictive (issue 69)
            var affaire = Project(name: "Chaufferie collège (essai)"); affaire.clientCompany = "Client d'essai"
            store.projects.append(affaire)
            var plan = Schema(name: "Plan chaufferie"); plan.affaire = affaire.id
            store.schemas.append(plan)
            store.mettrePlanALaCorbeille(plan.id)
            // Un plan électrique retiré (issue 69), entrée fictive
            let pe = PlanElecSauve(nom: "TGBT chaufferie (essai)", vue: "unifilaire", entree: "TGBT 3P 63 A")
            store.plansElec.append(pe)
            store.mettrePlanElecALaCorbeille(pe.id)
            // Un calcul retiré de l'affaire fictive (issue 78)
            let vc = SavedCalc(calculatorID: "chauf.vase-expansion", title: "Vase d'expansion chaufferie", values: [:], indice: "B")
            store.save(calc: vc, in: affaire.id)
            store.mettreCalculALaCorbeille(vc.id, de: affaire.id)
            shoot("corbeille", size: CGSize(width: 900, height: 620), NavigationStack { CorbeilleView() })
            exit(0)
        }
        // --climat <cache.json> : écran « Calculateur DJU » avec un cache déjà téléchargé (lieu public lu dans le cache)
        if let kc = args.firstIndex(of: "--climat"), kc + 1 < args.count {
            let l = ((try? JSONSerialization.jsonObject(with: Data(contentsOf: URL(fileURLWithPath: args[kc + 1])))) as? [String: Any])?["lieu"] as? [String: Any] ?? [:]
            store.lieuMaison = LieuMaison(libelle: l["libelle"] as? String ?? "", lon: l["lon"] as? Double ?? 0, lat: l["lat"] as? Double ?? 0, pays: l["pays"] as? String ?? "", departement: "")
            shoot("climat", size: CGSize(width: 1000, height: 3600), ClimatView(projectID: nil, fichierEssai: args[kc + 1], hEssai: 200))
            exit(0)
        }
        // --elec "<tableau>" : unifilaire ; --cablage "<chaufferie>" : câblage déduit du schéma P&ID (images et notes PDF)
        // --projet : note de projet PDF et export tableur d'un projet d'essai (deux calculs, valeurs par défaut)
        if args.contains("--projet") {
            var p = Project(name: "Projet d'essai"); p.site = "Site d'essai"
            for id in ["chauf.vase-expansion", "elec.section-cable"] { if let c = Catalog.calculator(id) { p.calcs.append(SavedCalc(calculatorID: id, title: c.title, values: c.defaults)) } }
            try? ProjetOutils.notePDF(p, company: Company(name: "Entreprise Test", trade: "CVC", author: "T. Test")).write(to: dir.appendingPathComponent("note-projet.pdf"))
            try? ProjetOutils.tableur(p).write(to: dir.appendingPathComponent("projet.csv"))
            print("écrit note-projet.pdf et projet.csv"); exit(0)
        }
        // --tableau "C16,C20;40A 30mA,C10" : tableau réalisé depuis des marquages (rangées séparées par « ; »)
        if let kt = args.firstIndex(of: "--tableau"), kt + 1 < args.count {
            let rangees = args[kt + 1].split(separator: ";").map { $0.split(separator: ",").map { String($0).trimmingCharacters(in: .whitespaces) } }
            let t = TableauReelR.depuis(CoreBridge.call(["op": "tableau.marquages", "rangees": rangees]) ?? [:])
            print("\(t.appareils.count) appareils, \(t.colonnes.count) colonnes, \(t.etiquettes.count) étiquettes - \(t.resume)"); t.alertes.forEach { print("! " + $0) }
            for (nom, fig) in [("tableau.png", t.unifilaire), ("etiquettes.png", t.apercuEtiquettes)] {
                let img = NSImage(size: CGSize(width: 1600, height: 1600 / fig.aspect), flipped: false) { r in NSColor.white.setFill(); r.fill(); fig.draw(r); return true }
                if let d = img.tiffRepresentation, let rep = NSBitmapImageRep(data: d), let png = rep.representation(using: .png, properties: [:]) { try? png.write(to: dir.appendingPathComponent(nom)) }
            }
            t.etiquettesPDF(dir.appendingPathComponent("etiquettes.pdf"))
            print("écrit tableau.png, etiquettes.png, etiquettes.pdf"); exit(0)
        }
        if let ke = args.firstIndex(where: { $0 == "--elec" || $0 == "--cablage" }), ke + 1 < args.count {
            let (fig, n): (Figure, ElecNote)
            if args[ke] == "--elec" { let t = ElecTableauR.generer(args[ke + 1]); fig = t.figure; n = t.note; t.alertes.forEach { print("! " + $0) } }
            else { let c = CablageR.depuis(SchemaGenerator.generer(args[ke + 1]).0); fig = c.figure; n = c.note; print("régulateurs : \(c.regulateurs.count), liaisons : \(c.regulateurs.map(\.liaisons.count).reduce(0, +)), tableau : \(c.texteTableau)") }
            let img = NSImage(size: CGSize(width: 1600, height: 1600 / fig.aspect), flipped: false) { r in NSColor.white.setFill(); r.fill(); fig.draw(r); return true }
            if let t = img.tiffRepresentation, let rep = NSBitmapImageRep(data: t), let png = rep.representation(using: .png, properties: [:]) { try? png.write(to: dir.appendingPathComponent("elec.png")) }
            let vide = Inputs(values: [:], fields: [])
            try? NotePDF.data(calculator: n, inputs: vide, result: n.compute(vide), ctx: .init(company: Company(name: "Entreprise Test", trade: "CVC", author: "T. Test"), affaire: "", indice: "A", objet: n.title, comment: ""))
                .write(to: dir.appendingPathComponent("elec-note.pdf"))
            print("écrit elec.png et elec-note.pdf"); exit(0)
        }
        if let kp = args.firstIndex(where: { $0 == "--pid" || $0 == "--fiche" }), kp + 1 < args.count {
            // --pid "<texte>" : générateur par mots. --fiche '<json>' : schéma composé depuis une fiche. --fiche "<texte>" : l'IA remplit la fiche.
            var sch = Schema(name: ""); var comp = SchemaGenerator.Comprehension()
            if args[kp] == "--pid" { (sch, comp) = SchemaGenerator.generer(args[kp + 1]) }
            else if let f = (try? JSONSerialization.jsonObject(with: Data(args[kp + 1].utf8))) as? [String: Any] { (sch, comp) = SchemaGenerator.composer(f, nom: "Schéma composé") }
            else {
                let sem = DispatchSemaphore(value: 0); let boite = Boite()
                Task.detached {
                    do { boite.v = FileManager.default.fileExists(atPath: args[kp + 1]) ? try await PlanPapier.composerPlan(URL(fileURLWithPath: args[kp + 1])) : try await PlanPapier.composer(args[kp + 1]) } catch { print("Échec : \(error.localizedDescription)") }
                    MoteurIA.arreter(); sem.signal()
                }
                sem.wait()
                guard let v = boite.v else { exit(1) }
                (sch, comp) = v
            }
            comp.questions.forEach { print("! " + $0) }
            comp.lignes.forEach { print("· " + $0) }
            comp.hypotheses.forEach { print("? " + $0) }
            let res = SchemaCalc.compute(sch)
            for p in res.pompes { print("POMPE \(p.pompe.label) : \(Fmt.n(p.debit / 1000, 2)) m³/h, HMT \(Fmt.n(p.hmt, 2)) mCE, indice \(p.indice)") }
            for c in res.chemins { print("  chemin \(c.terminal.label) par \(c.pompe.label) : q \(Fmt.n(c.debit, 0)) L/h, L \(Fmt.n(c.longueur, 1)) m, ΔP \(Fmt.n(c.dpTotal, 2)) kPa, à dissiper \(Fmt.n(c.ecart, 2)), Kv \(c.kvReglage.map { Fmt.n($0, 2) } ?? "—")") }
            print("HMT \(Fmt.n(res.hmt, 2)) mCE, débit pompe \(Fmt.n(res.debitPompe, 0)) L/h, \(sch.items.count) symboles, \(sch.pipes.count) liaisons")
            res.alertes.forEach { print("! " + $0) }
            let bb = SchemaGeo.bounds(sch)
            let img = SchemaRenderer.image(sch, size: CGSize(width: (bb.width + 20) * 1.6, height: (bb.height + 20) * 1.6), results: res.pipes)
            if let t = img.tiffRepresentation, let rep = NSBitmapImageRep(data: t), let png = rep.representation(using: .png, properties: [:]) { try? png.write(to: dir.appendingPathComponent("pid.png")) }
            // Figure imprimée (celle de la note de calcul), avec cadre et cartouche
            let fig = SchemaRenderer.figure(sch, results: res.pipes)
            let page = NSImage(size: CGSize(width: 1040, height: 1040 / fig.aspect), flipped: false) { r in fig.draw(r); return true }
            if let t = page.tiffRepresentation, let rep = NSBitmapImageRep(data: t), let png = rep.representation(using: .png, properties: [:]) { try? png.write(to: dir.appendingPathComponent("pid-note.png")) }
            try? DXFExport.data(sch).write(to: dir.appendingPathComponent("pid.dxf"))
            // Note de calcul complète du schéma, comme le bouton « Note de calcul »
            let noteCalc = SchemaNote(schema: sch); let vide = Inputs(values: [:], fields: [])
            try? NotePDF.data(calculator: noteCalc, inputs: vide, result: noteCalc.compute(vide),
                              ctx: .init(company: Company(name: "Entreprise Test", trade: "CVC", author: "T. Test"), affaire: "", indice: "A", objet: sch.name, comment: ""))
                .write(to: dir.appendingPathComponent("pid-note.pdf"))
            exit(0)
        }
        if ids.isEmpty {
            shoot("accueil", size: window, RootView(initialSidebar: .home))
            shoot("domaine", size: window, RootView(initialSidebar: .category("froid")))
            shoot("projet", size: window, RootView(initialSidebar: .project(pr.id)))
            shoot("profil", size: window, RootView(initialSidebar: .profile))
            let (sch, _) = SchemaGenerator.generer("chaudière gaz 24 kW, 2 circuits radiateurs, 1 circuit plancher, ballon ECS solaire 4 m2", nom: "Maison Dupont")
            store.schemas = [sch]
            shoot("schemas", size: window, RootView(initialSidebar: .schemas))
            shoot("editeur", size: CGSize(width: 1600, height: 950), RootView(initialSidebar: .schema(sch.id)))
            shoot("assistant", size: nil, AssistantPreview().frame(width: 900, height: 700))
        }
        for id in ids.isEmpty ? ["froid.chambre-detail"] : Array(ids) {
            guard let c = Catalog.calculator(id) else { print("inconnu : \(id)"); continue }
            shoot("calc-" + id, size: window, RootView(initialSidebar: .category(c.category.id), initialPath: [CalcRoute(calcID: id)]))
            let inp = Inputs(values: c.defaults, fields: c.fields)
            shoot("resultats-" + id, size: nil,
                  ResultColumn(calculator: c, result: c.compute(inp)).padding(20).frame(width: 760).background(Theme.page))
            shoot("saisie-" + id, size: nil,
                  InputColumn(calculator: c, inputs: inp, values: .constant(c.defaults), collapsed: .constant(Set(c.collapsedGroups)),
                              affaire: args.contains("--affaire") ? pr.name : nil)   // --affaire : calcul ouvert dans une affaire (V-24)
                    .padding(20).frame(width: 430).background(Theme.page))
        }
        exit(0)
    }
}

/// Résultat rendu par une tâche de fond à un essai en ligne de commande.
final class Boite: @unchecked Sendable { var v: (Schema, SchemaGenerator.Comprehension)? }
