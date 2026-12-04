import SwiftUI
import UniformTypeIdentifiers
import AppKit

struct CategoryCard: View {
    let category: Category
    let action: () -> Void

    var body: some View {
        let calcs = Catalog.inCategory(category)
        HoverCard(tint: category.tint, action: action) {
            VStack(alignment: .leading, spacing: 12) {
                HStack(spacing: 12) {
                    IconTile(symbol: category.symbol, tint: category.tint, size: 44)
                    VStack(alignment: .leading, spacing: 1) {
                        Text(category.name).font(.headline)
                        Text("\(calcs.count) calculateur\(calcs.count > 1 ? "s" : "")").font(.subheadline).foregroundStyle(.secondary)
                    }
                    Spacer(minLength: 0)
                    Image(systemName: "chevron.right").font(.footnote.weight(.semibold)).foregroundStyle(.tertiary)
                }
                VStack(alignment: .leading, spacing: 3) {
                    ForEach(calcs.prefix(3), id: \.id) { c in
                        Text("· " + c.title).font(.callout).foregroundStyle(.secondary).lineLimit(1)
                    }
                    if calcs.count > 3 { Text("et \(calcs.count - 3) de plus").font(.callout).foregroundStyle(.tertiary) }
                }
            }
        }
    }
}

struct RecentCard: View {
    let calculator: any Calculator
    let action: () -> Void
    var body: some View {
        HoverCard(tint: calculator.category.tint, action: action) {
            HStack(spacing: 12) {
                IconTile(symbol: calculator.category.symbol, tint: calculator.category.tint, size: 34)
                VStack(alignment: .leading, spacing: 1) {
                    Text(calculator.title).font(.callout.weight(.semibold)).lineLimit(1)
                    Text(calculator.category.name).font(.caption).foregroundStyle(.secondary)
                }
                Spacer(minLength: 0)
            }
        }
    }
}

// MARK: - Liste de calculateurs (domaine, recherche, favoris)

struct CalculatorGridPage: View {
    let title: String
    let subtitle: String?
    let symbol: String
    let tint: Color
    let calculators: [any Calculator]
    let showCategory: Bool
    let emptyText: String
    var open: (String) -> Void
    /// Chauffage : le calculateur DJU, qui a sa propre page (adresse et carte).
    var dju: (() -> Void)? = nil

    private var nombre: Int { calculators.count + (dju == nil ? 0 : 1) }

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                HStack(spacing: 16) {
                    IconTile(symbol: symbol, tint: tint, size: 58)
                    VStack(alignment: .leading, spacing: 2) {
                        if let subtitle { Text(subtitle.uppercased()).font(.caption.weight(.semibold)).foregroundStyle(.secondary).kerning(0.6) }
                        Text(title).font(.system(size: 28, weight: .bold, design: .rounded))
                        Text("\(nombre) calculateur\(nombre > 1 ? "s" : "")").font(.callout).foregroundStyle(.secondary)
                    }
                }
                if calculators.isEmpty {
                    Text(emptyText).font(.title3).foregroundStyle(.secondary).padding(.top, 20)
                } else {
                    LazyVGrid(columns: [GridItem(.adaptive(minimum: 300, maximum: 520), spacing: 14)], spacing: 14) {
                        if let dju { carteDju(dju) }
                        ForEach(calculators, id: \.id) { c in
                            CalculatorCard(calculator: c, showCategory: showCategory) { open(c.id) }
                        }
                    }
                }
            }
            .padding(.horizontal, 30).padding(.vertical, 26)
            .frame(maxWidth: 1240, alignment: .leading)
            .frame(maxWidth: .infinity)
        }
        .background(Theme.page)
        .navigationTitle(title)
    }

    private func carteDju(_ action: @escaping () -> Void) -> some View {
        HoverCard(tint: tint, action: action) {
            VStack(alignment: .leading, spacing: 8) {
                Text("Calculateur DJU").font(.headline)
                Text("Tapez l'adresse d'une maison, voyez-la sur la carte : degrés-jours détaillés par mois, jour et année, besoin annuel et température de base.")
                    .font(.callout).foregroundStyle(.secondary).lineLimit(3).multilineTextAlignment(.leading)
                    .frame(maxWidth: .infinity, minHeight: 50, alignment: .topLeading)
                HStack {
                    Chip(text: "ERA5-Land", symbol: "map")
                    Spacer(minLength: 0)
                    Text("Ouvrir").font(.callout.weight(.semibold)).foregroundStyle(tint)
                    Image(systemName: "arrow.right").font(.footnote.weight(.semibold)).foregroundStyle(tint)
                }
            }
        }
    }
}

struct CalculatorCard: View {
    @EnvironmentObject var store: Store
    let calculator: any Calculator
    let showCategory: Bool
    let action: () -> Void

    var body: some View {
        let tint = calculator.category.tint
        HoverCard(tint: tint, action: action) {
            VStack(alignment: .leading, spacing: 8) {
                HStack(alignment: .top, spacing: 10) {
                    if showCategory { IconTile(symbol: calculator.category.symbol, tint: tint, size: 30) }
                    Text(calculator.title).font(.headline).multilineTextAlignment(.leading)
                    Spacer(minLength: 0)
                    if store.isFavorite(calculator.id) { Image(systemName: "star.fill").font(.footnote).foregroundStyle(Theme.warn) }
                }
                Text(calculator.summary).font(.callout).foregroundStyle(.secondary)
                    .lineLimit(3).multilineTextAlignment(.leading)
                    .frame(maxWidth: .infinity, minHeight: 50, alignment: .topLeading)
                HStack {
                    if let ref = calculator.references.first { Chip(text: shortRef(ref), symbol: "book.closed") }
                    Spacer(minLength: 0)
                    Text("Ouvrir").font(.callout.weight(.semibold)).foregroundStyle(tint)
                    Image(systemName: "arrow.right").font(.footnote.weight(.semibold)).foregroundStyle(tint)
                }
            }
        }
    }

    /// Début de la référence (avant le premier détail entre parenthèses ou les deux-points).
    private func shortRef(_ s: String) -> String {
        var t = s
        for sep in [" (", " :", " §", " -", " - "] { if let r = t.range(of: sep) { t = String(t[..<r.lowerBound]) } }
        return t.count > 38 ? String(t.prefix(36)) + "…" : t
    }
}

// MARK: - Projet

struct ProjectView: View {
    @EnvironmentObject var store: Store
    let project: Project
    var openCalc: (String) -> Void
    var openSaved: (SavedCalc) -> Void
    var openClimat: () -> Void = {}
    /// Ouvre un plan lié à l'affaire (V-11).
    var openSchema: (UUID) -> Void = { _ in }
    @State private var editing = false
    @State private var comparaison: (SavedCalc, SavedCalc)?
    @State private var refusEchange: String?

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 20) {
                HStack(spacing: 16) {
                    IconTile(symbol: project.kind.symbol, tint: Theme.brand, size: 56)
                    VStack(alignment: .leading, spacing: 2) {
                        Text(project.kind.label.uppercased()).font(.caption.weight(.semibold)).foregroundStyle(.secondary).kerning(0.6)
                        Text(project.name).font(.system(size: 28, weight: .bold, design: .rounded))
                    }
                    Spacer()
                    if !project.calcs.isEmpty {
                        Button { enregistrer(ProjetOutils.notePDF(project, company: store.header, archives: store.dossierDonnees), "Note de projet - \(project.name).pdf", .pdf) } label: { Label("Note de projet PDF…", systemImage: "doc.richtext") }
                        Button { enregistrer(ProjetOutils.tableur(project, archives: store.dossierDonnees), "\(project.name).csv", .commaSeparatedText) } label: { Label("Exporter pour tableur…", systemImage: "tablecells") }
                    }
                    Button { exporterAffaire() } label: { Label("Exporter l'affaire…", systemImage: "square.and.arrow.up") }
                        .help("Fichier lisible par Virex Windows : calculs, indices, notes émises (PDF) et plans de l'affaire")
                    Button(action: openClimat) { Label("Calculateur DJU", systemImage: "thermometer.snowflake") }
                    Button { editing = true } label: { Label("Modifier", systemImage: "pencil") }
                }
                clientCard
                VStack(alignment: .leading, spacing: 10) {
                    Text("Ajouter un calcul").font(.headline)
                    FlowLayout(spacing: 8) {
                        ForEach(["froid.chambre-detail", "vent.evolutions-air", "chauf.puissance-piece", "elec.section-cable", "iso.paroi-r-u"], id: \.self) { id in
                            if let c = Catalog.calculator(id) {
                                Button { openCalc(id) } label: {
                                    Label(c.title, systemImage: c.category.symbol).font(.callout)
                                        .padding(.horizontal, 12).padding(.vertical, 7)
                                        .background(Theme.card, in: Capsule()).overlay(Capsule().strokeBorder(Theme.stroke))
                                }.buttonStyle(.plain)
                            }
                        }
                    }
                    Text("Ouvrez un calcul puis cliquez sur « Enregistrer » pour le ranger ici.").font(.caption).foregroundStyle(.secondary)
                }
                let plans = store.plans(deLAffaire: project.id)
                if !plans.isEmpty {
                    Text("Plans de l'affaire (\(plans.count))").font(.headline)
                    VStack(spacing: 8) {
                        ForEach(plans) { s in
                            Button { openSchema(s.id) } label: {
                                Label("\(s.name) · \(s.kind.rawValue) · \(s.items.count) symboles", systemImage: s.kind == .frigorifique ? "snowflake" : "drop")
                                    .frame(maxWidth: .infinity, alignment: .leading).padding(10)
                                    .background(Theme.card, in: RoundedRectangle(cornerRadius: 8))
                            }.buttonStyle(.plain)
                        }
                    }
                }
                if !project.calcs.isEmpty {
                    Text("Calculs du projet (\(project.calcs.count))").font(.headline)
                    VStack(spacing: 8) {
                        ForEach(project.calcs) { c in
                            let calc = Catalog.calculator(c.calculatorID)
                            SuggestionRow(s: .init(title: c.title, detail: "\(calc?.title ?? "") · indice \(c.indice) · \(c.date.formatted(date: .abbreviated, time: .omitted))",
                                                   symbol: calc?.category.symbol ?? "function", categoryID: calc?.category.id ?? "", action: .open(c.calculatorID)), active: false) { openSaved(c) }
                                .contextMenu {
                                    Button("Dupliquer (variante)") { store.save(calc: c.variante(), in: project.id) }
                                    let autres = project.calcs.filter { $0.calculatorID == c.calculatorID && $0.id != c.id }
                                    if !autres.isEmpty {
                                        Menu("Comparer avec") { ForEach(autres) { o in Button(o.title) { comparaison = (c, o) } } }
                                    }
                                    Button("Mettre à la corbeille") { store.mettreCalculALaCorbeille(c.id, de: project.id) }   // restaurable, notes émises comprises
                                }
                        }
                    }
                }
            }
            .padding(30)
            .frame(maxWidth: 900, alignment: .leading)
            .frame(maxWidth: .infinity)
        }
        .background(Theme.page)
        .navigationTitle(project.name)
        .sheet(isPresented: $editing) { EditProjectSheet(projectID: project.id) }
        .sheet(isPresented: Binding(get: { comparaison != nil }, set: { if !$0 { comparaison = nil } })) {
            if let (a, b) = comparaison { ComparaisonSheet(a: a, b: b) }
        }
        .alert("Export impossible", isPresented: Binding(get: { refusEchange != nil }, set: { if !$0 { refusEchange = nil } })) {
            Button("OK", role: .cancel) { refusEchange = nil }
        } message: { Text(refusEchange ?? "") }
    }

    /// Échange avec Virex Windows (L03) : le fichier est écrit et relu par le cœur avant d'être proposé.
    private func exporterAffaire() {
        switch store.exporterAffaire(project.id) {
        case .failure(let e): refusEchange = e.localizedDescription
        case .success(let texte):
            let p = NSSavePanel()
            p.allowedContentTypes = [.json]; p.nameFieldStringValue = project.name.replacingOccurrences(of: "/", with: "-") + EchangeAffaire.extensionFichier
            if p.runModal() == .OK, let u = p.url {
                do { try Data(texte.utf8).write(to: u, options: .atomic) } catch { refusEchange = error.localizedDescription }
            }
        }
    }

    private func enregistrer(_ data: Data, _ nom: String, _ type: UTType) {
        let p = NSSavePanel()
        p.allowedContentTypes = [type]; p.nameFieldStringValue = nom.replacingOccurrences(of: "/", with: "-")
        if p.runModal() == .OK, let u = p.url { try? data.write(to: u) }
    }

    private var clientCard: some View {
        let rows: [(String, String)] = (project.kind == .particulier
            ? [("Client", project.contactName), ("Bien", project.property), ("Adresse", project.site)]
            : [("Entreprise", project.clientCompany), ("Site", project.site), ("Responsable", [project.contactName, project.contactRole].filter { !$0.isEmpty }.joined(separator: ", "))])
            + [("Téléphone", project.contactPhone), ("E-mail", project.contactEmail)]
        let filled = rows.filter { !$0.1.isEmpty }
        return VStack(alignment: .leading, spacing: 8) {
            if filled.isEmpty {
                Text("Aucune information client. Cliquez sur « Modifier » pour les ajouter.").foregroundStyle(.secondary)
            }
            ForEach(filled, id: \.0) { r in
                HStack(alignment: .firstTextBaseline) {
                    Text(r.0).foregroundStyle(.secondary).frame(width: 110, alignment: .leading)
                    Text(r.1).textSelection(.enabled)
                }.font(.callout)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .card()
    }
}

struct EditProjectSheet: View {
    @EnvironmentObject var store: Store
    @Environment(\.dismiss) private var dismiss
    let projectID: UUID

    var body: some View {
        if let i = store.projects.firstIndex(where: { $0.id == projectID }) {
            VStack(spacing: 0) {
                Form {
                    Picker("Type de client", selection: $store.projects[i].kind) {
                        ForEach(ProjectKind.allCases) { Text($0.label).tag($0) }
                    }.pickerStyle(.segmented)
                    TextField("Nom du projet", text: $store.projects[i].name)
                    if store.projects[i].kind == .particulier {
                        TextField("Nom du client", text: $store.projects[i].contactName)
                        TextField("Bien concerné", text: $store.projects[i].property)
                    } else {
                        TextField("Entreprise cliente", text: $store.projects[i].clientCompany)
                        TextField("Responsable", text: $store.projects[i].contactName)
                        TextField("Fonction du responsable", text: $store.projects[i].contactRole)
                    }
                    TextField("Adresse", text: $store.projects[i].site)
                    TextField("Téléphone", text: $store.projects[i].contactPhone)
                    TextField("E-mail", text: $store.projects[i].contactEmail)
                }.formStyle(.grouped)
                HStack { Spacer(); Button("Terminé") { dismiss() }.buttonStyle(.borderedProminent).keyboardShortcut(.defaultAction) }.padding(14)
            }.frame(width: 520, height: 520)
        }
    }
}
