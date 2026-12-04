import SwiftUI
import AppKit
import UniformTypeIdentifiers

// Page « Schémas électriques » de l'app Mac : même contenu que sous Windows (travail d'Ethan).
// Unifilaire d'un tableau décrit en français, et câblage d'une chaufferie déduit d'un schéma P&ID. Calculs dans le cœur.

struct ElecHome: View {
    @EnvironmentObject var store: Store
    enum Onglet: String, CaseIterable { case unifilaire = "Unifilaire de tableau", cablage = "Câblage de chaufferie", reel = "Tableau réalisé" }
    @State private var onglet: Onglet = .unifilaire
    // Unifilaire
    @State private var texte = ""
    @State private var tableau: ElecTableauR?
    // Câblage
    @State private var description = ""
    @State private var schemaChoisi: UUID?
    @State private var cablage: CablageR?
    @State private var note: ElecNote?
    // Tableau réalisé
    @State private var reel = TableauReelR().calcule()
    @State private var lecturePhoto = false
    @State private var messagePhoto: String?
    // Folios puissance et commande (schéma développé), pour l'onglet affiché
    @State private var developpe: [String: Any]?
    @State private var requeteDeveloppe: [String: Any] = [:]
    /// Plan rouvert dans chaque vue : « Enregistrer » le met à jour lui, sans écraser un plan homonyme (issue 69).
    @State private var ouverts: [String: PlanElecOuvert] = [:]

    private let exemplesTableau = [
        "Tableau mono 9 kVA, chaudière gaz, 2 circulateurs, VMC, 8 prises, éclairage",
        "Tableau mono 12 kVA, pompe à chaleur 3 kW à 20 m, chauffe-eau 3 kW, plaque de cuisson, four, lave-linge, 20 prises, 12 points lumineux",
        "Tableau tri 18 kVA, pompe 3 kW tri à 30 m, ventilateur 1,5 kW tri, régulation, éclairage, 6 prises",
    ]
    private let exemplesChaufferie = [
        "Chaudière gaz 24 kW, 2 circuits radiateurs, 1 circuit plancher chauffant, ballon ECS",
        "Pompe à chaleur 12 kW, plancher chauffant, bouteille de découplage, ballon ECS",
        "Chauffe-eau solaire 4 m2 avec ballon et appoint électrique",
    ]

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 20) {
                HStack(spacing: 16) {
                    IconTile(symbol: "bolt.horizontal.circle", tint: Theme.brand, size: 58)
                    VStack(alignment: .leading, spacing: 2) {
                        Text("Plans électriques").font(.system(size: 28, weight: .bold, design: .rounded))
                        Text("Unifilaire d'un tableau décrit en quelques mots, ou câblage d'une chaufferie déduit de son schéma P&ID. Schémas de principe, à faire valider par un électricien qualifié.")
                            .font(.callout).foregroundStyle(.secondary)
                    }
                }
                Picker("", selection: $onglet) { ForEach(Onglet.allCases, id: \.self) { Text($0.rawValue).tag($0) } }
                    .pickerStyle(.segmented).labelsHidden().frame(maxWidth: 680)
                mesPlans
                switch onglet {
                case .unifilaire: unifilaire
                case .cablage: chaufferie
                case .reel: tableauReel
                }
                if let n = note {
                    Divider()
                    HStack {
                        Text("Note de calcul").font(.title3.weight(.semibold))
                        Spacer()
                        Button { exporterPDF(n) } label: { Label("Note PDF…", systemImage: "doc.richtext") }
                    }
                    let inp = Inputs(values: [:], fields: [])
                    ResultColumn(calculator: n, result: n.compute(inp))
                }
                CreditsFooter()
            }
            .padding(30).frame(maxWidth: 1200, alignment: .leading).frame(maxWidth: .infinity)
        }
        .background(Theme.page)
        .navigationTitle("Schémas électriques")
        .onChange(of: onglet) { developpe = nil; note = onglet == .unifilaire ? tableau?.note : (onglet == .cablage ? cablage?.note : reel.note) }
    }

    // MARK: Unifilaire

    private var unifilaire: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack(spacing: 12) {
                TextField("Ex. : tableau mono 9 kVA, chaudière gaz, 2 circulateurs, VMC, 8 prises, éclairage", text: $texte, axis: .vertical)
                    .textFieldStyle(.roundedBorder).lineLimit(1...4).onSubmit(dessinerTableau)
                Button("Dessiner", action: dessinerTableau).buttonStyle(.borderedProminent).disabled(texte.trimmingCharacters(in: .whitespaces).isEmpty)
            }
            exemples(exemplesTableau) { texte = $0; dessinerTableau() }
            if let t = tableau {
                compris(t.compris, alertes: t.alertes)
                dessin(t.figure, pdf: { PlanExport.pdf(plan: t.plan, nom: t.nom) })
                HStack {
                    Button { PlanDessin.exporterDXF(["vue": "unifilaire", "tableau": t.tableau], nom: t.nom) } label: { Label("Plan AutoCAD (DXF)…", systemImage: "square.and.arrow.down.on.square") }
                    Button { enregistrer(t.nom, "unifilaire", texte) } label: { Label("Enregistrer dans mes plans", systemImage: "tray.and.arrow.down") }
                    Button { montrerDeveloppe(["vue": "developpe", "tableau": t.tableau]) } label: { Label("Folios puissance et commande", systemImage: "rectangle.split.3x1") }
                }
                folios(nom: t.nom)
            }
        }
    }

    private func dessinerTableau() {
        let t = texte.trimmingCharacters(in: .whitespaces)
        guard !t.isEmpty else { return }
        let r = ElecTableauR.generer(t)
        tableau = r; note = r.note
    }

    // MARK: Câblage de chaufferie

    private var chaufferie: some View {
        VStack(alignment: .leading, spacing: 12) {
            if !store.schemas.isEmpty {
                HStack {
                    Picker("Depuis un schéma P&ID enregistré", selection: $schemaChoisi) {
                        Text("Choisir…").tag(UUID?.none)
                        ForEach(store.schemas) { Text($0.name).tag(UUID?.some($0.id)) }
                    }.frame(maxWidth: 520)
                    Button("Câbler") { if let id = schemaChoisi, let s = store.schemas.first(where: { $0.id == id }) { cabler(s) } }.disabled(schemaChoisi == nil)
                }
            }
            HStack(spacing: 12) {
                TextField("Ou décrire la chaufferie : chaudière gaz 24 kW, 2 circuits radiateurs, ballon ECS", text: $description, axis: .vertical)
                    .textFieldStyle(.roundedBorder).lineLimit(1...4).onSubmit(cablerDescription)
                Button("Câbler", action: cablerDescription).buttonStyle(.borderedProminent).disabled(description.trimmingCharacters(in: .whitespaces).isEmpty)
            }
            exemples(exemplesChaufferie) { description = $0; cablerDescription() }
            if let c = cablage {
                if c.regulateurs.isEmpty { Text("Aucun appareil à câbler n'a été trouvé dans ce schéma.").foregroundStyle(.secondary) }
                else {
                    dessin(c.figure, pdf: { PlanExport.pdf(plan: c.plan, nom: c.titre) })
                    HStack {
                        Button { PlanDessin.exporterDXF(["vue": "cablage", "schema": c.schema], nom: c.titre) } label: { Label("Plan AutoCAD (DXF)…", systemImage: "square.and.arrow.down.on.square") }
                        if !description.isEmpty { Button { enregistrer(c.titre, "cablage", description) } label: { Label("Enregistrer dans mes plans", systemImage: "tray.and.arrow.down") } }
                        Button { montrerDeveloppe(["vue": "developpe", "schema": c.schema]) } label: { Label("Folios puissance et commande", systemImage: "rectangle.split.3x1") }
                    }
                    folios(nom: c.titre)
                    if !c.texteTableau.isEmpty {
                        HStack {
                            Text("Tableau électrique qui alimente cette chaufferie : « \(c.texteTableau) »").font(.callout).foregroundStyle(.secondary)
                            Button("Dessiner son unifilaire") { texte = c.texteTableau; onglet = .unifilaire; dessinerTableau() }
                        }
                    }
                }
            }
        }
    }

    private func cablerDescription() {
        let t = description.trimmingCharacters(in: .whitespaces)
        guard !t.isEmpty else { return }
        cabler(SchemaGenerator.generer(t, nom: String(t.prefix(60))).0)
    }

    private func cabler(_ s: Schema) {
        let c = CablageR.depuis(s)
        cablage = c; note = c.note
    }

    // MARK: Tableau réalisé

    private var tableauReel: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text("La liste des appareils réellement posés, rangée par rangée. Le schéma unifilaire et les étiquettes de repères en sont tirés. Une photo du tableau peut pré-remplir la liste : relis toujours chaque ligne.")
                .font(.callout).foregroundStyle(.secondary)
            HStack(spacing: 10) {
                TextField("Nom du tableau", text: $reel.nom).textFieldStyle(.roundedBorder).frame(maxWidth: 280)
                Toggle("Triphasé", isOn: $reel.tri)
                Stepper("\(reel.modulesParRangee) modules par rangée", value: $reel.modulesParRangee, in: 8...24)
            }
            HStack(spacing: 10) {
                Menu {
                    ForEach(Array(Set(TableauJSON.familles.map(\.groupe))).sorted(), id: \.self) { g in
                        Section(g) { ForEach(TableauJSON.familles.filter { $0.groupe == g }) { f in Button(f.nom) { reel = reel.ajout(f.id); note = reel.note } } }
                    }
                } label: { Label("Ajouter un appareil", systemImage: "plus") }.fixedSize()
                Button { lirePhoto() } label: { Label("Lire une photo du tableau…", systemImage: "camera.viewfinder") }.disabled(lecturePhoto)
                if lecturePhoto { ProgressView().controlSize(.small) }
                Spacer()
                Button { exporterEtiquettes() } label: { Label("Étiquettes à l'échelle 1 (PDF)…", systemImage: "tag") }.disabled(reel.etiquettes.isEmpty)
            }
            if let m = messagePhoto { Label(m, systemImage: "info.circle").font(.callout).foregroundStyle(.secondary) }
            ForEach(reel.nonCompris, id: \.self) { Label("Non compris sur la photo : " + $0, systemImage: "questionmark.circle").font(.callout).foregroundStyle(.secondary) }
            ForEach($reel.appareils) { $a in ligneAppareil($a) }
            if !reel.appareils.isEmpty {
                Text(reel.resume).font(.callout).foregroundStyle(.secondary)
                ForEach(reel.alertes, id: \.self) { Label($0, systemImage: "exclamationmark.triangle").font(.callout).foregroundStyle(Theme.warn) }
                dessin(reel.unifilaire, pdf: { PlanExport.pdf(plan: reel.plan, nom: reel.nom) })
                HStack {
                    Button { PlanDessin.exporterDXF(["vue": "tableau", "tableau": reel.json], nom: reel.nom) } label: { Label("Plan AutoCAD (DXF)…", systemImage: "square.and.arrow.down.on.square") }
                    Button {
                        if let d = try? JSONSerialization.data(withJSONObject: reel.json), let j = String(data: d, encoding: .utf8) { enregistrer(reel.nom, "tableau", j) }
                    } label: { Label("Enregistrer dans mes plans", systemImage: "tray.and.arrow.down") }
                }
                dessin(reel.apercuEtiquettes)
            }
        }
        .onChange(of: reel.appareils) { recalculer() }
        .onChange(of: reel.tri) { recalculer() }
        .onChange(of: reel.modulesParRangee) { recalculer() }
    }

    private func recalculer() { let r = reel.calcule(); if r.appareils == reel.appareils { reel.colonnes = r.colonnes; reel.etiquettes = r.etiquettes; reel.alertes = r.alertes; reel.resume = r.resume; reel.note = r.note; reel.plan = r.plan; note = r.note } }

    private func ligneAppareil(_ a: Binding<TableauAppareilR>) -> some View {
        let f = TableauJSON.famille(a.wrappedValue.famille)
        let amonts = reel.appareils.filter { TableauJSON.famille($0.famille)?.amont == true && $0.repere != a.wrappedValue.repere }.map(\.repere)
        return HStack(spacing: 8) {
            Stepper("R\(a.wrappedValue.rangee)", value: a.rangee, in: 1...12).fixedSize()
            TextField("Repère", text: a.repere).textFieldStyle(.roundedBorder).frame(width: 60)
            Text(f?.nom ?? a.wrappedValue.famille).font(.callout).frame(width: 150, alignment: .leading).lineLimit(1)
            TextField("Circuit (ex. prises cuisine)", text: a.circuit).textFieldStyle(.roundedBorder)
            if let f, !f.poles.isEmpty {
                Picker("", selection: a.poles) { ForEach(f.poles, id: \.self) { Text($0).tag($0) } }.labelsHidden().frame(width: 80)
            }
            if f?.calibre == true { NumberField(value: a.calibre, unit: "A", tint: Theme.brand).frame(width: 80) }
            if f?.courbe == true { TextField("Courbe", text: a.courbe).textFieldStyle(.roundedBorder).frame(width: 50) }
            if f?.differentiel == true {
                NumberField(value: a.sensibilite, unit: "mA", tint: Theme.brand).frame(width: 84)
                TextField("Type", text: a.typeDiff).textFieldStyle(.roundedBorder).frame(width: 50)
            }
            Picker("", selection: a.amont) {
                Text("Arrivée").tag("")
                ForEach(amonts, id: \.self) { Text("sous " + $0).tag($0) }
            }.labelsHidden().frame(width: 100)
            Button(role: .destructive) { reel.appareils.removeAll { $0.id == a.wrappedValue.id } } label: { Image(systemName: "trash") }.buttonStyle(.borderless)
        }
    }

    private func lirePhoto() {
        let p = NSOpenPanel()
        p.allowedContentTypes = [.image, .pdf]; p.message = "Choisissez la photo du tableau électrique"
        guard p.runModal() == .OK, let url = p.url else { return }
        lecturePhoto = true; messagePhoto = nil
        Task {
            do { let (t, m) = try await TableauReelR.depuisPhoto(url); reel = t; messagePhoto = m; note = t.note }
            catch { messagePhoto = error.localizedDescription }
            lecturePhoto = false
        }
    }

    private func exporterEtiquettes() {
        let p = NSSavePanel()
        p.allowedContentTypes = [.pdf]; p.nameFieldStringValue = "Étiquettes - \(reel.nom.replacingOccurrences(of: "/", with: "-")).pdf"
        guard p.runModal() == .OK, let u = p.url else { return }
        reel.etiquettesPDF(u)
    }

    // MARK: Folios puissance et commande

    private func montrerDeveloppe(_ q: [String: Any]) {
        var r = q; r["op"] = "elec.plan"
        requeteDeveloppe = q; developpe = CoreBridge.call(r)
    }

    @ViewBuilder private func folios(nom: String) -> some View {
        if let p = developpe {
            ForEach(p["alertes"] as? [String] ?? [], id: \.self) { Label($0, systemImage: "exclamationmark.triangle").font(.callout).foregroundStyle(Theme.warn) }
            if !((p["folios"] as? [Any]) ?? []).isEmpty {
                dessin(PlanDessin.figure(p, titre: "Puissance et commande — \(nom)"), pdf: { PlanExport.pdf(plan: p, nom: nom + " - puissance et commande") })
                Button { PlanDessin.exporterDXF(requeteDeveloppe, nom: nom + " - puissance et commande") } label: { Label("Folios en AutoCAD (DXF)…", systemImage: "square.and.arrow.down.on.square") }
            }
        }
    }

    // MARK: Mes plans électriques

    @ViewBuilder private var mesPlans: some View {
        if !store.plansElec.isEmpty {
            VStack(alignment: .leading, spacing: 6) {
                Text("Mes plans électriques").font(.callout.weight(.semibold))
                FlowLayout(spacing: 8) {
                    ForEach(store.plansElec) { p in
                        Button { ouvrir(p) } label: {
                            Label(p.nom, systemImage: p.vue == "tableau" ? "square.grid.3x2" : p.vue == "cablage" ? "cable.connector" : "bolt.horizontal")
                                .font(.callout).padding(.horizontal, 12).padding(.vertical, 7)
                                .background(Theme.card, in: Capsule()).overlay(Capsule().strokeBorder(Theme.stroke))
                        }.buttonStyle(.plain)
                        .contextMenu { Button("Mettre à la corbeille") { store.mettrePlanElecALaCorbeille(p.id) } }   // restaurable depuis la corbeille
                    }
                }
            }
        }
    }

    private func enregistrer(_ nom: String, _ vue: String, _ entree: String) {
        let id = store.enregistrerPlanElec(nom: nom, vue: vue, entree: entree, ouvert: ouverts[vue])
        ouverts[vue] = PlanElecOuvert(id: id, nomCoeur: nom)
    }

    private func ouvrir(_ p: PlanElecSauve) {
        switch p.vue {
        case "cablage": onglet = .cablage; description = p.entree; cablerDescription()
        case "tableau":
            onglet = .reel
            if let d = p.entree.data(using: .utf8), let j = try? JSONSerialization.jsonObject(with: d) as? [String: Any] {
                reel = TableauReelR.depuis(CoreBridge.call(["op": "tableau.compute", "tableau": j]) ?? [:]); note = reel.note
            }
        default: onglet = .unifilaire; texte = p.entree; dessinerTableau()
        }
        // Nom que le cœur donne au plan rouvert : tant qu'il ne change pas, « Enregistrer » met à jour ce plan-ci
        let nomCoeur = p.vue == "cablage" ? cablage?.titre : p.vue == "tableau" ? reel.nom : tableau?.nom
        ouverts[p.vue] = nomCoeur.map { PlanElecOuvert(id: p.id, nomCoeur: $0) }
    }

    // MARK: Éléments communs

    private func exemples(_ liste: [String], _ choisir: @escaping (String) -> Void) -> some View {
        FlowLayout(spacing: 8) {
            ForEach(liste, id: \.self) { e in
                Button { choisir(e) } label: {
                    Text(e).font(.callout).padding(.horizontal, 12).padding(.vertical, 7)
                        .background(Theme.card, in: Capsule()).overlay(Capsule().strokeBorder(Theme.stroke))
                }.buttonStyle(.plain)
            }
        }
    }

    private func compris(_ c: SchemaGenerator.Comprehension, alertes: [String]) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            if !c.lignes.isEmpty { Text("J'ai compris :").font(.callout.weight(.semibold)) }
            ForEach(c.lignes, id: \.self) { Label($0, systemImage: "checkmark").font(.callout).foregroundStyle(.secondary) }
            ForEach(c.hypotheses + c.questions, id: \.self) { Label($0, systemImage: "questionmark.circle").font(.callout).foregroundStyle(.secondary) }
            ForEach(alertes, id: \.self) { Label($0, systemImage: "exclamationmark.triangle").font(.callout).foregroundStyle(Theme.warn) }
        }
    }

    private func dessin(_ f: Figure, pdf: (() -> Void)? = nil) -> some View {
        VStack(alignment: .leading, spacing: 8) {
            Image(nsImage: f.image()).resizable().aspectRatio(f.aspect, contentMode: .fit)
                .background(Color.white).clipShape(RoundedRectangle(cornerRadius: 8)).overlay(RoundedRectangle(cornerRadius: 8).strokeBorder(Theme.stroke))
            HStack {
                Spacer()
                Button { if let pdf { pdf() } else { exporterDessin(f) } } label: { Label("Plan PDF…", systemImage: "doc") }
            }
        }
    }

    /// Le schéma seul, sur une page PDF à son format.
    private func exporterDessin(_ f: Figure) {
        let p = NSSavePanel()
        p.allowedContentTypes = [.pdf]; p.nameFieldStringValue = f.title.replacingOccurrences(of: "/", with: "-") + ".pdf"
        guard p.runModal() == .OK, let u = p.url else { return }
        let largeur: CGFloat = 1190, hauteur = largeur / f.aspect
        var boite = CGRect(x: 0, y: 0, width: largeur, height: hauteur)
        guard let ctx = CGContext(u as CFURL, mediaBox: &boite, nil) else { return }
        ctx.beginPDFPage(nil)
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current = NSGraphicsContext(cgContext: ctx, flipped: false)
        NSColor.white.setFill(); boite.fill()
        f.draw(boite)
        NSGraphicsContext.restoreGraphicsState()
        ctx.endPDFPage(); ctx.closePDF()
    }

    private func exporterPDF(_ n: ElecNote) {
        let p = NSSavePanel()
        p.allowedContentTypes = [.pdf]; p.nameFieldStringValue = "Note - \(n.title.replacingOccurrences(of: "/", with: "-")).pdf"
        guard p.runModal() == .OK, let u = p.url else { return }
        let inp = Inputs(values: [:], fields: [])
        try? NotePDF.data(calculator: n, inputs: inp, result: n.compute(inp),
                          ctx: .init(company: store.header, affaire: "", indice: "A", objet: n.title, comment: "")).write(to: u)
    }
}
