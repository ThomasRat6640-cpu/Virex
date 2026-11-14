import SwiftUI
import AppKit
import UniformTypeIdentifiers

@main
struct CalculLibreApp: App {
    @StateObject private var store = Store()

    init() {
        SelfTest.runIfRequested()
        Snapshot.runIfRequested()
        // Lancé hors bundle (swift run) : forcer une app au premier plan avec menu.
        NSApplication.shared.setActivationPolicy(.regular)
    }

    var body: some Scene {
        WindowGroup("CalculLibre") {
            RootView()
                .environmentObject(store)
                .frame(minWidth: 1120, minHeight: 700)
        }
        .defaultSize(width: 1400, height: 880)
        .windowToolbarStyle(.unified)
        .commands {
            CommandGroup(replacing: .newItem) {}
        }

        Settings {
            CompanySettingsView()
                .environmentObject(store)
                .frame(width: 540)
        }
    }
}

// MARK: - Navigation

enum SidebarItem: Hashable {
    case home
    case favorites
    case category(String)
    case project(UUID)
}

/// Ouverture d'un calculateur (vierge ou enregistré dans un projet).
struct CalcRoute: Hashable {
    var calcID: String
    var savedID: UUID? = nil
    var projectID: UUID? = nil
}

struct RootView: View {
    @EnvironmentObject var store: Store
    @State private var sidebar: SidebarItem?
    @State private var path: [CalcRoute]
    @State private var search = ""
    @State private var newProjectName = ""
    @State private var askingProject = false

    init(initialSidebar: SidebarItem = .home, initialPath: [CalcRoute] = []) {
        _sidebar = State(initialValue: initialSidebar)
        _path = State(initialValue: initialPath)
    }

    var body: some View {
        NavigationSplitView {
            sidebarList
                .navigationSplitViewColumnWidth(min: 225, ideal: 245, max: 320)
        } detail: {
            NavigationStack(path: $path) {
                rootContent
                    .navigationDestination(for: CalcRoute.self) { rt in
                        if let c = Catalog.calculator(rt.calcID) {
                            CalculatorView(calculator: c, saved: store.savedCalc(rt.savedID, in: rt.projectID), projectID: rt.projectID)
                                .id(rt)
                        } else {
                            ContentUnavailableView("Calculateur introuvable", systemImage: "questionmark.circle")
                        }
                    }
            }
        }
        .searchable(text: $search, placement: .sidebar, prompt: "Rechercher un calcul")
        .onChange(of: sidebar) { path = [] }
        .onChange(of: search) { if !search.isEmpty { path = [] } }
        .alert("Nouveau projet", isPresented: $askingProject) {
            TextField("Nom de l'affaire", text: $newProjectName)
            Button("Créer") {
                let n = newProjectName.trimmingCharacters(in: .whitespaces)
                if !n.isEmpty { let p = store.addProject(n); sidebar = .project(p.id) }
                newProjectName = ""
            }
            Button("Annuler", role: .cancel) { newProjectName = "" }
        } message: {
            Text("Un projet regroupe les calculs d'une même affaire.")
        }
    }

    private func open(_ id: String) {
        store.touchRecent(id)
        path.append(CalcRoute(calcID: id))
    }

    // MARK: Barre latérale

    private var sidebarList: some View {
        List(selection: $sidebar) {
            Section {
                Label("Accueil", systemImage: "house").tag(SidebarItem.home)
                Label("Favoris", systemImage: "star").badge(store.favorites.count).tag(SidebarItem.favorites)
            }
            ForEach(Theme.poles, id: \.self) { pole in
                Section(pole) {
                    ForEach(Cat.all.filter { $0.pole == pole && !Catalog.inCategory($0).isEmpty }) { c in
                        Label { Text(c.name) } icon: { Image(systemName: c.symbol).foregroundStyle(c.tint) }
                            .badge(Catalog.inCategory(c).count)
                            .tag(SidebarItem.category(c.id))
                    }
                }
            }
            Section("Projets") {
                ForEach(store.projects) { p in
                    Label(p.name, systemImage: "folder").badge(p.calcs.count).tag(SidebarItem.project(p.id))
                        .contextMenu {
                            Button("Supprimer le projet", role: .destructive) {
                                if sidebar == .project(p.id) { sidebar = .home }
                                store.projects.removeAll { $0.id == p.id }
                            }
                        }
                }
                Button { askingProject = true } label: { Label("Nouveau projet", systemImage: "plus.circle") }
                    .buttonStyle(.plain).foregroundStyle(.secondary)
            }
        }
        .listStyle(.sidebar)
        .safeAreaInset(edge: .bottom) {
            SettingsLink {
                Label("Mon entreprise", systemImage: "building.2")
                    .frame(maxWidth: .infinity, alignment: .leading)
            }
            .buttonStyle(.plain)
            .foregroundStyle(.secondary)
            .padding(.horizontal, 16).padding(.vertical, 10)
        }
    }

    // MARK: Contenu

    @ViewBuilder private var rootContent: some View {
        let q = search.trimmingCharacters(in: .whitespaces)
        if !q.isEmpty {
            CalculatorGridPage(title: "Résultats pour « \(q) »", subtitle: nil, symbol: "magnifyingglass", tint: Theme.brand,
                               calculators: Catalog.search(q), showCategory: true, emptyText: "Aucun calculateur ne correspond à cette recherche.", open: open)
        } else {
            switch sidebar {
            case .category(let cid):
                if let c = Cat.all.first(where: { $0.id == cid }) {
                    CalculatorGridPage(title: c.name, subtitle: c.pole, symbol: c.symbol, tint: c.tint,
                                       calculators: Catalog.inCategory(c), showCategory: false, emptyText: "", open: open)
                }
            case .favorites:
                CalculatorGridPage(title: "Favoris", subtitle: nil, symbol: "star.fill", tint: Theme.warn,
                                   calculators: store.favorites.compactMap { Catalog.calculator($0) }, showCategory: true,
                                   emptyText: "Aucun favori pour l'instant. Ouvrez un calculateur, puis cliquez sur l'étoile dans la barre d'outils.", open: open)
            case .project(let pid):
                if let p = store.project(pid) {
                    ProjectView(project: p) { saved in
                        path.append(CalcRoute(calcID: saved.calculatorID, savedID: saved.id, projectID: pid))
                    }
                }
            default:
                HomeView(openCategory: { sidebar = .category($0) }, open: open)
            }
        }
    }
}

extension Catalog {
    /// Recherche sans tenir compte des accents ni de la casse.
    static func search(_ query: String) -> [any Calculator] {
        func norm(_ s: String) -> String { s.folding(options: [.diacriticInsensitive, .caseInsensitive], locale: Locale(identifier: "fr_FR")) }
        let words = norm(query).split(separator: " ").map(String.init)
        guard !words.isEmpty else { return [] }
        return all.filter { c in
            let hay = norm(c.title + " " + c.summary + " " + c.category.name + " " + c.references.joined(separator: " "))
            return words.allSatisfy { hay.contains($0) }
        }
    }
}

// MARK: - Réglages entreprise

struct CompanySettingsView: View {
    @EnvironmentObject var store: Store

    var body: some View {
        Form {
            Section {
                TextField("Raison sociale", text: $store.company.name)
                TextField("Métier · département", text: $store.company.trade)
                TextField("Adresse", text: $store.company.address)
                TextField("Téléphone", text: $store.company.phone)
                TextField("E-mail", text: $store.company.email)
                TextField("SIRET", text: $store.company.siret)
                TextField("Rédacteur", text: $store.company.author)
            } header: {
                Text("En-tête des notes de calcul")
            } footer: {
                Text("Ces informations sont imprimées en haut de chaque note de calcul. Elles restent sur ce Mac.")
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
