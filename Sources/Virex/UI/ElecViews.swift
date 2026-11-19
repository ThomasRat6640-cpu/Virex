import SwiftUI
import AppKit
import UniformTypeIdentifiers

// Page « Schémas électriques » de l'app Mac : même contenu que sous Windows (travail d'Ethan).
// Unifilaire d'un tableau décrit en français, et câblage d'une chaufferie déduit d'un schéma P&ID. Calculs dans le cœur.

struct ElecHome: View {
    @EnvironmentObject var store: Store
    enum Onglet: String, CaseIterable { case unifilaire = "Unifilaire de tableau", cablage = "Câblage de chaufferie" }
    @State private var onglet: Onglet = .unifilaire
    // Unifilaire
    @State private var texte = ""
    @State private var tableau: ElecTableauR?
    // Câblage
    @State private var description = ""
    @State private var schemaChoisi: UUID?
    @State private var cablage: CablageR?
    @State private var note: ElecNote?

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
                        Text("Schémas électriques").font(.system(size: 28, weight: .bold, design: .rounded))
                        Text("Unifilaire d'un tableau décrit en quelques mots, ou câblage d'une chaufferie déduit de son schéma P&ID. Schémas de principe, à faire valider par un électricien qualifié.")
                            .font(.callout).foregroundStyle(.secondary)
                    }
                }
                Picker("", selection: $onglet) { ForEach(Onglet.allCases, id: \.self) { Text($0.rawValue).tag($0) } }
                    .pickerStyle(.segmented).labelsHidden().frame(maxWidth: 520)
                switch onglet {
                case .unifilaire: unifilaire
                case .cablage: chaufferie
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
        .onChange(of: onglet) { note = onglet == .unifilaire ? tableau?.note : cablage?.note }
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
                dessin(t.figure)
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
                    dessin(c.figure)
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

    private func dessin(_ f: Figure) -> some View {
        VStack(alignment: .leading, spacing: 8) {
            Image(nsImage: f.image()).resizable().aspectRatio(f.aspect, contentMode: .fit)
                .background(Color.white).clipShape(RoundedRectangle(cornerRadius: 8)).overlay(RoundedRectangle(cornerRadius: 8).strokeBorder(Theme.stroke))
            HStack {
                Spacer()
                Button { exporterDessin(f) } label: { Label("Schéma en PDF…", systemImage: "square.and.arrow.down") }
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
