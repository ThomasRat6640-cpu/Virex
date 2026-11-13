import SwiftUI
import AppKit
import PDFKit
import UniformTypeIdentifiers

@main
struct CalculLibreApp: App {
    @StateObject private var store = Store()

    init() {
        SelfTest.runIfRequested()
        // Lancé hors bundle (swift run) : forcer une app au premier plan avec menu.
        NSApplication.shared.setActivationPolicy(.regular)
    }

    var body: some Scene {
        WindowGroup("CalculLibre") {
            RootView()
                .environmentObject(store)
                .frame(minWidth: 1100, minHeight: 700)
        }
        .windowToolbarStyle(.unified)
        .commands {
            CommandGroup(replacing: .newItem) {}
        }

        Settings {
            CompanySettingsView()
                .environmentObject(store)
                .frame(width: 520)
        }
    }
}

// MARK: - Navigation

enum SidebarItem: Hashable {
    case home
    case category(String)
    case project(UUID)
}

struct RootView: View {
    @EnvironmentObject var store: Store
    @State private var sidebar: SidebarItem? = .home
    @State private var selectedCalc: String?
    @State private var openedSaved: SavedCalc?
    @State private var openedProject: UUID?
    @State private var search = ""
    @State private var newProjectName = ""
    @State private var askingProject = false

    var body: some View {
        NavigationSplitView {
            List(selection: $sidebar) {
                Label("Tous les calculateurs", systemImage: "square.grid.2x2").tag(SidebarItem.home)
                ForEach(poles, id: \.self) { pole in
                    Section(pole) {
                        ForEach(Cat.all.filter { $0.pole == pole }) { c in
                            let n = Catalog.inCategory(c).count
                            if n > 0 {
                                Label(c.name, systemImage: c.symbol)
                                    .badge(n)
                                    .tag(SidebarItem.category(c.id))
                            }
                        }
                    }
                }
                Section("Projets") {
                    ForEach(store.projects) { p in
                        Label(p.name, systemImage: "folder").tag(SidebarItem.project(p.id))
                            .contextMenu {
                                Button("Supprimer le projet", role: .destructive) {
                                    store.projects.removeAll { $0.id == p.id }
                                }
                            }
                    }
                    Button { askingProject = true } label: { Label("Nouveau projet", systemImage: "plus") }
                        .buttonStyle(.plain).foregroundStyle(.secondary)
                }
            }
            .navigationSplitViewColumnWidth(min: 220, ideal: 250)
        } content: {
            contentColumn
                .navigationSplitViewColumnWidth(min: 260, ideal: 300)
        } detail: {
            if let id = selectedCalc, let calc = Catalog.calculator(id) {
                CalculatorView(calculator: calc, saved: openedSaved, projectID: openedProject)
                    .id(id + (openedSaved?.id.uuidString ?? ""))
            } else {
                WelcomeView()
            }
        }
        .searchable(text: $search, placement: .sidebar, prompt: "Rechercher un calcul")
        .alert("Nouveau projet", isPresented: $askingProject) {
            TextField("Nom de l'affaire", text: $newProjectName)
            Button("Créer") {
                let n = newProjectName.trimmingCharacters(in: .whitespaces)
                if !n.isEmpty { let p = store.addProject(n); sidebar = .project(p.id) }
                newProjectName = ""
            }
            Button("Annuler", role: .cancel) { newProjectName = "" }
        }
    }

    private var poles: [String] {
        var seen: [String] = []
        for c in Cat.all where !seen.contains(c.pole) { seen.append(c.pole) }
        return seen
    }

    @ViewBuilder private var contentColumn: some View {
        switch sidebar {
        case .project(let pid):
            if let p = store.project(pid) {
                ProjectView(project: p) { saved in
                    openedSaved = saved
                    openedProject = pid
                    selectedCalc = saved.calculatorID
                }
            }
        case .category(let cid):
            calcList(Catalog.all.filter { $0.category.id == cid })
        default:
            calcList(Catalog.all)
        }
    }

    private func calcList(_ calcs: [any Calculator]) -> some View {
        let q = search.lowercased()
        let filtered = q.isEmpty ? calcs : Catalog.all.filter {
            $0.title.lowercased().contains(q) || $0.summary.lowercased().contains(q)
                || $0.references.joined().lowercased().contains(q)
        }
        return List(selection: Binding(get: { selectedCalc }, set: { v in
            openedSaved = nil; openedProject = nil; selectedCalc = v
        })) {
            ForEach(filtered, id: \.id) { c in
                VStack(alignment: .leading, spacing: 3) {
                    Text(c.title).font(.headline)
                    Text(c.summary).font(.caption).foregroundStyle(.secondary).lineLimit(2)
                    if let r = c.references.first {
                        Text(r).font(.caption2).foregroundStyle(.tint).lineLimit(1)
                    }
                }
                .padding(.vertical, 3)
                .tag(c.id)
            }
        }
        .overlay { if filtered.isEmpty { ContentUnavailableView.search(text: search) } }
    }
}

struct WelcomeView: View {
    var body: some View {
        VStack(spacing: 14) {
            Image(systemName: "function").font(.system(size: 54)).foregroundStyle(.tint)
            Text("CalculLibre").font(.largeTitle.bold())
            Text("\(Catalog.all.count) calculateurs du bâtiment — CVC, plomberie, électricité, structure, enveloppe.\nNotes de calcul PDF imprimables, gratuites et sans abonnement.")
                .multilineTextAlignment(.center).foregroundStyle(.secondary)
            Text("Choisissez un calculateur dans la liste. Renseignez votre entreprise dans Réglages (⌘,) pour l'en-tête des notes.")
                .font(.callout).foregroundStyle(.tertiary).multilineTextAlignment(.center)
        }
        .padding(40)
        .frame(maxWidth: 560)
    }
}

// MARK: - Projets

struct ProjectView: View {
    @EnvironmentObject var store: Store
    let project: Project
    var open: (SavedCalc) -> Void

    var body: some View {
        List {
            Section {
                TextField("Client", text: binding(\.client))
                TextField("Adresse du chantier", text: binding(\.site))
            } header: { Text(project.name).font(.title3.bold()) }
            Section("Calculs (\(project.calcs.count))") {
                if project.calcs.isEmpty {
                    Text("Aucun calcul. Ouvrez un calculateur puis « Enregistrer dans un projet ».")
                        .font(.callout).foregroundStyle(.secondary)
                }
                ForEach(project.calcs) { c in
                    Button { open(c) } label: {
                        VStack(alignment: .leading, spacing: 2) {
                            Text(c.title).font(.headline)
                            Text("\(Catalog.calculator(c.calculatorID)?.title ?? c.calculatorID) · indice \(c.indice) · \(c.date.formatted(date: .abbreviated, time: .omitted))")
                                .font(.caption).foregroundStyle(.secondary)
                        }
                    }.buttonStyle(.plain)
                    .contextMenu {
                        Button("Dupliquer (variante)") { duplicate(c) }
                        Button("Supprimer", role: .destructive) { delete(c) }
                    }
                }
            }
        }
    }

    private func binding(_ kp: WritableKeyPath<Project, String>) -> Binding<String> {
        Binding(get: { store.project(project.id)?[keyPath: kp] ?? "" }, set: { v in
            if let i = store.projects.firstIndex(where: { $0.id == project.id }) { store.projects[i][keyPath: kp] = v }
        })
    }
    private func duplicate(_ c: SavedCalc) {
        var d = c; d.id = UUID(); d.title += " (variante)"; d.date = Date()
        store.save(calc: d, in: project.id)
    }
    private func delete(_ c: SavedCalc) {
        if let i = store.projects.firstIndex(where: { $0.id == project.id }) {
            store.projects[i].calcs.removeAll { $0.id == c.id }
        }
    }
}

// MARK: - Réglages entreprise

struct CompanySettingsView: View {
    @EnvironmentObject var store: Store

    var body: some View {
        Form {
            Section("En-tête des notes de calcul") {
                TextField("Raison sociale", text: $store.company.name)
                TextField("Métier · département", text: $store.company.trade)
                TextField("Adresse", text: $store.company.address)
                TextField("Téléphone", text: $store.company.phone)
                TextField("E-mail", text: $store.company.email)
                TextField("SIRET", text: $store.company.siret)
                TextField("Rédacteur", text: $store.company.author)
            }
            Section("Logo") {
                HStack {
                    if let d = store.company.logoPNG, let img = NSImage(data: d) {
                        Image(nsImage: img).resizable().scaledToFit().frame(height: 54)
                    } else {
                        Text("Aucun logo").foregroundStyle(.secondary)
                    }
                    Spacer()
                    Button("Choisir…") { pickLogo() }
                    if store.company.logoPNG != nil {
                        Button("Retirer") { store.company.logoPNG = nil }
                    }
                }
            }
        }
        .formStyle(.grouped)
        .padding()
    }

    private func pickLogo() {
        let p = NSOpenPanel()
        p.allowedContentTypes = [.image]
        guard p.runModal() == .OK, let url = p.url, let img = NSImage(contentsOf: url),
              let tiff = img.tiffRepresentation, let rep = NSBitmapImageRep(data: tiff),
              let png = rep.representation(using: .png, properties: [:]) else { return }
        store.company.logoPNG = png
    }
}
