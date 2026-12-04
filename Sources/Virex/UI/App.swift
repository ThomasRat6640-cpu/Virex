import SwiftUI
import AppKit
import UniformTypeIdentifiers

@main
struct VirexApp: App {
    @StateObject private var store = Store()

    init() {
        Reference.runIfRequested()
        PidReference.runIfRequested()
        PlanPapier.runIfRequested()
        Assistant.runIfRequested()
        SelfTest.runIfRequested()
        Snapshot.runIfRequested()
        MaquetteEssai.runIfRequested()
        EssaiDonnees.runIfRequested()
        NSApplication.shared.setActivationPolicy(.regular)
        // Le moteur de l'IA (lancé par le cœur) s'arrête avec l'app.
        NotificationCenter.default.addObserver(forName: NSApplication.willTerminateNotification, object: nil, queue: nil) { _ in MoteurIA.arreter() }
    }

    var body: some Scene {
        WindowGroup("Virex") {
            RootView()
                .environmentObject(store)
                .tint(Theme.brand)
                .frame(minWidth: 1100, minHeight: 680)
        }
        .defaultSize(width: 1380, height: 860)
        .windowToolbarStyle(.unified(showsTitle: false))
        .commands { CommandGroup(replacing: .newItem) {} }
    }
}

// MARK: - Navigation

enum SidebarItem: Hashable {
    case home
    case projects
    case project(UUID)
    case category(String)
    case favorites
    case profile
    case schemas
    /// Plans frigo (même page que les plans hydrauliques, autre rubrique).
    case schemasFroid
    case schema(UUID)
    case electriques
    /// Climat du lieu (DJU, température de base) ; nil = hors projet.
    case climat(UUID?)
    /// Affaires retirées, restaurables (V-20).
    case corbeille
}

struct CalcRoute: Hashable {
    var calcID: String
    var savedID: UUID? = nil
    var projectID: UUID? = nil

    /// Nouveau calcul ouvert depuis une affaire : il garde cette affaire jusqu'à l'enregistrement (V-24).
    static func ajout(_ calcID: String, dansAffaire projet: UUID?) -> CalcRoute { CalcRoute(calcID: calcID, projectID: projet) }
}

struct RootView: View {
    @EnvironmentObject var store: Store
    @State private var sidebar: SidebarItem?
    @State private var path: [CalcRoute]
    @State private var newProject: ProjectKind?? = nil
    @State private var toolsOpen = true
    @State private var projectsOpen = true
    @State private var refusImport: String?

    init(initialSidebar: SidebarItem = .home, initialPath: [CalcRoute] = []) {
        _sidebar = State(initialValue: initialSidebar)
        _path = State(initialValue: initialPath)
    }

    var body: some View {
        NavigationSplitView {
            sidebarList.navigationSplitViewColumnWidth(min: 230, ideal: 250, max: 320)
        } detail: {
            NavigationStack(path: $path) {
                rootContent
                    .navigationDestination(for: CalcRoute.self) { rt in
                        if let c = Catalog.calculator(rt.calcID) {
                            CalculatorView(calculator: c, saved: store.savedCalc(rt.savedID, in: rt.projectID), projectID: rt.projectID).id(rt)
                        }
                    }
            }
        }
        .safeAreaInset(edge: .top, spacing: 0) {
            if let a = store.alerteDonnees { BandeauDonnees(alerte: a) }
        }
        .onChange(of: sidebar) { path = [] }
        .sheet(item: Binding(get: { newProject.map { NewProjectRequest(kind: $0) } }, set: { newProject = $0.map { $0.kind } })) { req in
            NewProjectSheet(initialKind: req.kind) { p in sidebar = .project(p.id) }
        }
        .sheet(isPresented: Binding(get: { !store.profile.isComplete && !Snapshot.active }, set: { _ in })) {
            ProfileForm(onboarding: true).frame(width: 560, height: 640).interactiveDismissDisabled()
        }
        .alert("Import refusé", isPresented: Binding(get: { refusImport != nil }, set: { if !$0 { refusImport = nil } })) {
            Button("OK", role: .cancel) { refusImport = nil }
        } message: { Text(refusImport ?? "") }
    }

    /// Affaire exportée par Virex Windows (ou un autre Mac) : refusée avant toute écriture si elle est déjà là.
    private func importerAffaire() {
        let p = NSOpenPanel()
        p.allowedContentTypes = [.json]; p.allowsMultipleSelection = false
        guard p.runModal() == .OK, let u = p.url else { return }
        guard let texte = try? String(contentsOf: u, encoding: .utf8) else { refusImport = "Le fichier n'a pas pu être lu."; return }
        switch store.importerAffaire(texte) {
        case .success(let id): sidebar = .project(id)
        case .failure(let e): refusImport = e.localizedDescription
        }
    }

    private func perform(_ a: Assistant.Action) {
        switch a {
        case .open(let id): store.touchRecent(id); path.append(CalcRoute(calcID: id))
        case .newProject(let k): newProject = .some(k)
        case .category(let c): sidebar = .category(c)
        case .profile: sidebar = .profile
        case .schema(let texte):
            let (s, _) = SchemaGenerator.generer(texte, nom: String(texte.prefix(60)))
            store.schemas.append(s); sidebar = .schema(s.id)
        case .schemas: sidebar = .schemas
        }
    }

    // MARK: Menu latéral

    private var sidebarList: some View {
        List(selection: $sidebar) {
            Label("Accueil", systemImage: "sparkle.magnifyingglass").tag(SidebarItem.home)
            Button { newProject = .some(nil) } label: {
                Label("Création de projet complet", systemImage: "folder.badge.plus")
            }
            .buttonStyle(.plain)
            if !store.favorites.isEmpty {
                Label("Favoris", systemImage: "star").badge(store.favorites.count).tag(SidebarItem.favorites)
            }
            Label("Plans hydrauliques", systemImage: "drop").badge(store.schemas.filter { $0.kind == .hydraulique }.count).tag(SidebarItem.schemas)
            Label("Plans frigo", systemImage: "snowflake").badge(store.schemas.filter { $0.kind == .frigorifique }.count).tag(SidebarItem.schemasFroid)
            Label("Plans électriques", systemImage: "bolt.horizontal.circle").badge(store.plansElec.count).tag(SidebarItem.electriques)
            Label("Calculateur DJU", systemImage: "thermometer.snowflake").tag(SidebarItem.climat(nil))
            Section(isExpanded: $projectsOpen) {
                if store.projects.isEmpty {
                    Text("Aucun projet").font(.callout).foregroundStyle(.tertiary)
                }
                ForEach(store.projects) { p in
                    Label(p.name, systemImage: p.kind.symbol).tag(SidebarItem.project(p.id))
                        .contextMenu {
                            Button("Mettre à la corbeille") {
                                if sidebar == .project(p.id) { sidebar = .home }
                                store.mettreALaCorbeille(p.id)   // rien n'est effacé : restaurable depuis la corbeille
                            }
                        }
                }
                // Échange avec Virex Windows (L03) : une affaire exportée sur l'autre app, notes émises comprises
                Button { importerAffaire() } label: { Label("Importer une affaire…", systemImage: "square.and.arrow.down") }
                    .buttonStyle(.plain).foregroundStyle(.secondary)
                if !store.corbeille.isEmpty || !store.corbeillePlans.isEmpty || !store.corbeillePlansElec.isEmpty || !store.corbeilleCalculs.isEmpty {
                    Label("Corbeille", systemImage: "trash").badge(store.corbeille.count + store.corbeillePlans.count + store.corbeillePlansElec.count + store.corbeilleCalculs.count).tag(SidebarItem.corbeille)
                }
            } header: { Text("Mes projets") }
            Section(isExpanded: $toolsOpen) {
                ForEach(Cat.all.filter { !Catalog.inCategory($0).isEmpty }) { c in
                    Label { Text(c.name) } icon: { Image(systemName: c.symbol).foregroundStyle(c.tint) }
                        .tag(SidebarItem.category(c.id))
                }
            } header: { Text("Outils de calcul") }
        }
        .listStyle(.sidebar)
        .safeAreaInset(edge: .bottom) { profileButton }
    }

    private var profileButton: some View {
        Button { sidebar = .profile } label: {
            HStack(spacing: 10) {
                Text(store.profile.initials.isEmpty ? "?" : store.profile.initials)
                    .font(.callout.weight(.bold)).foregroundStyle(.white)
                    .frame(width: 34, height: 34).background(Theme.brand.gradient, in: Circle())
                VStack(alignment: .leading, spacing: 1) {
                    Text(store.profile.fullName.isEmpty ? "Mon profil" : store.profile.fullName).font(.callout.weight(.semibold)).lineLimit(1)
                    Text(store.profile.hasCompany && !store.company.name.isEmpty ? store.company.name : (store.profile.jobTitle.isEmpty ? "Profil" : store.profile.jobTitle))
                        .font(.caption).foregroundStyle(.secondary).lineLimit(1)
                }
                Spacer(minLength: 0)
                Image(systemName: "gearshape").foregroundStyle(.secondary)
            }
            .padding(10)
            .background(sidebar == .profile ? Theme.brand.opacity(0.14) : Color.clear, in: RoundedRectangle(cornerRadius: 10))
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .padding(.horizontal, 10).padding(.bottom, 10)
    }

    // MARK: Contenu

    @ViewBuilder private var rootContent: some View {
        switch sidebar {
        case .category(let cid):
            if let c = Cat.all.first(where: { $0.id == cid }) {
                CalculatorGridPage(title: c.name, subtitle: nil, symbol: c.symbol, tint: c.tint,
                                   calculators: Catalog.inCategory(c), showCategory: false, emptyText: "", open: { perform(.open($0)) },
                                   dju: cid == "chauffage" ? { sidebar = .climat(nil) } : nil)
            }
        case .favorites:
            CalculatorGridPage(title: "Favoris", subtitle: nil, symbol: "star.fill", tint: Theme.warn,
                               calculators: store.favorites.compactMap { Catalog.calculator($0) }, showCategory: true,
                               emptyText: "Aucun favori.") { perform(.open($0)) }
        case .project(let pid):
            if let p = store.project(pid) {
                // « Ajouter un calcul » depuis l'affaire : le calculateur s'ouvre DANS cette affaire (V-24)
                ProjectView(project: p, openCalc: { id in store.touchRecent(id); path.append(CalcRoute.ajout(id, dansAffaire: pid)) }, openSaved: { s in
                    path.append(CalcRoute(calcID: s.calculatorID, savedID: s.id, projectID: pid))
                }, openClimat: { sidebar = .climat(pid) }, openSchema: { sidebar = .schema($0) })
            }
        case .schemas:
            SchemasHome(rubrique: .hydraulique) { sidebar = .schema($0) }
        case .schemasFroid:
            SchemasHome(rubrique: .frigorifique) { sidebar = .schema($0) }
        case .schema(let id):
            SchemaEditorView(schemaID: id).id(id)
        case .climat(let pid):
            ClimatView(projectID: pid).id(pid)
        case .electriques:
            ElecHome()
        case .corbeille:
            CorbeilleView()
        case .profile:
            ScrollView { ProfileForm(onboarding: false).frame(maxWidth: 680).padding(30).frame(maxWidth: .infinity) }
                .background(Theme.page).navigationTitle("Mon profil")
        default:
            AssistantHome(perform: perform)
        }
    }
}

private struct NewProjectRequest: Identifiable { let kind: ProjectKind?; var id: String { kind?.rawValue ?? "any" } }

extension Catalog {
    static func search(_ query: String) -> [any Calculator] {
        Assistant.suggestions(for: query).compactMap { if case .open(let id) = $0.action { return calculator(id) } else { return nil } }
    }
}


/// Problème de données (lecture partielle, fichier illisible, écriture impossible) : visible tant qu'il n'est pas résolu.
struct BandeauDonnees: View {
    @EnvironmentObject var store: Store
    let alerte: AlerteDonnees

    var body: some View {
        HStack(alignment: .top, spacing: 10) {
            Image(systemName: alerte.genre == .ecriture ? "exclamationmark.triangle.fill" : "externaldrive.badge.exclamationmark")
                .foregroundStyle(Theme.warn)
            VStack(alignment: .leading, spacing: 4) {
                Text(alerte.message).font(.callout).fixedSize(horizontal: false, vertical: true)
                if store.modificationsNonEnregistrees {
                    Text("Des modifications faites depuis l'ouverture ne sont pas enregistrées.").font(.caption).foregroundStyle(.secondary)
                }
            }
            Spacer()
            if alerte.genre == .recuperation && store.enRecuperation {
                Button("Enregistrer la récupération") { store.enregistrerRecuperation() }
                    .help("Copie d'abord le fichier d'origine à côté (donnees-avant-recuperation-…), puis enregistre en gardant les éléments illisibles tels quels")
            }
            Button("Afficher le dossier") { NSWorkspace.shared.activateFileViewerSelecting([store.url]) }
        }
        .padding(.horizontal, 14).padding(.vertical, 10)
        .background(Theme.warn.opacity(0.12))
        .overlay(alignment: .bottom) { Divider() }
    }
}


/// Affaires retirées : restaurer telles quelles, ou effacer définitivement après confirmation (V-20).
struct CorbeilleView: View {
    @EnvironmentObject var store: Store
    @State private var aEffacer: UUID?
    @State private var planAEffacer: UUID?
    @State private var planElecAEffacer: UUID?
    @State private var calculAEffacer: UUID?
    @State private var refusRestauration: String?

    var body: some View {
        List {
            if store.corbeille.isEmpty && store.corbeillePlans.isEmpty && store.corbeillePlansElec.isEmpty && store.corbeilleCalculs.isEmpty {
                Text("La corbeille est vide.").foregroundStyle(.secondary)
            }
            if !store.corbeille.isEmpty { Text("Affaires").font(.headline) }
            ForEach(store.corbeille) { r in
                HStack(spacing: 12) {
                    Image(systemName: r.projet.kind.symbol).foregroundStyle(.secondary)
                    VStack(alignment: .leading, spacing: 2) {
                        Text(r.projet.name).font(.body.weight(.semibold))
                        Text("\(r.projet.calcs.count) calcul(s) · retirée le \(r.retireLe.formatted(date: .abbreviated, time: .shortened))")
                            .font(.caption).foregroundStyle(.secondary)
                    }
                    Spacer()
                    Button("Restaurer") { store.restaurer(r.id) }
                    Button("Supprimer définitivement…", role: .destructive) { aEffacer = r.id }
                }
                .padding(.vertical, 4)
            }
            if !store.corbeilleCalculs.isEmpty { Text("Calculs").font(.headline).padding(.top, 8) }
            ForEach(store.corbeilleCalculs) { r in
                HStack(spacing: 12) {
                    Image(systemName: Catalog.calculator(r.calcul.calculatorID)?.category.symbol ?? "function").foregroundStyle(.secondary)
                    VStack(alignment: .leading, spacing: 2) {
                        Text(r.calcul.title).font(.body.weight(.semibold))
                        let n = r.calcul.emissions?.count ?? 0
                        Text("\(store.affaireDuCalculRetire(r)) · indice \(r.calcul.indice)\(n == 0 ? "" : " · \(n) note(s) émise(s)") · retiré le \(r.retireLe.formatted(date: .abbreviated, time: .shortened))")
                            .font(.caption).foregroundStyle(.secondary)
                    }
                    Spacer()
                    Button("Restaurer") { refusRestauration = store.restaurerCalcul(r.id) }
                    Button("Supprimer définitivement…", role: .destructive) { calculAEffacer = r.id }
                }
                .padding(.vertical, 4)
            }
            if !store.corbeillePlans.isEmpty { Text("Plans").font(.headline).padding(.top, 8) }
            ForEach(store.corbeillePlans) { r in
                HStack(spacing: 12) {
                    Image(systemName: "point.3.connected.trianglepath.dotted").foregroundStyle(.secondary)
                    VStack(alignment: .leading, spacing: 2) {
                        Text(r.plan.name).font(.body.weight(.semibold))
                        Text("\(store.libelleAffaire(r.plan.affaire)) · retiré le \(r.retireLe.formatted(date: .abbreviated, time: .shortened))")
                            .font(.caption).foregroundStyle(.secondary)
                    }
                    Spacer()
                    Button("Restaurer") { store.restaurerPlan(r.id) }
                    Button("Supprimer définitivement…", role: .destructive) { planAEffacer = r.id }
                }
                .padding(.vertical, 4)
            }
            if !store.corbeillePlansElec.isEmpty { Text("Plans électriques").font(.headline).padding(.top, 8) }
            ForEach(store.corbeillePlansElec) { r in
                HStack(spacing: 12) {
                    Image(systemName: "bolt.horizontal.circle").foregroundStyle(.secondary)
                    VStack(alignment: .leading, spacing: 2) {
                        Text(r.plan.nom).font(.body.weight(.semibold))
                        Text("\(PlanElecSauve.libelle(vue: r.plan.vue)) · retiré le \(r.retireLe.formatted(date: .abbreviated, time: .shortened))")
                            .font(.caption).foregroundStyle(.secondary)
                    }
                    Spacer()
                    Button("Restaurer") { store.restaurerPlanElec(r.id) }
                    Button("Supprimer définitivement…", role: .destructive) { planElecAEffacer = r.id }
                }
                .padding(.vertical, 4)
            }
        }
        .navigationTitle("Corbeille")
        .alert("Restauration impossible", isPresented: Binding(get: { refusRestauration != nil }, set: { if !$0 { refusRestauration = nil } })) {
            Button("OK", role: .cancel) { refusRestauration = nil }
        } message: { Text((refusRestauration ?? "").prefix(1).uppercased() + (refusRestauration ?? "").dropFirst() + ".") }
        .confirmationDialog("Supprimer définitivement ce calcul ?", isPresented: Binding(get: { calculAEffacer != nil }, set: { if !$0 { calculAEffacer = nil } }),
                            titleVisibility: .visible) {
            Button("Supprimer définitivement", role: .destructive) {
                if let id = calculAEffacer { store.supprimerCalculDefinitivement(id) }
                calculAEffacer = nil
            }
            Button("Annuler", role: .cancel) { calculAEffacer = nil }   // le calcul reste dans la corbeille
        } message: {
            Text(calculAEffacer.flatMap { store.resumeSuppressionCalcul($0) } ?? "")
        }
        .confirmationDialog("Supprimer définitivement ce plan électrique ?", isPresented: Binding(get: { planElecAEffacer != nil }, set: { if !$0 { planElecAEffacer = nil } }),
                            titleVisibility: .visible) {
            Button("Supprimer définitivement", role: .destructive) {
                if let id = planElecAEffacer { store.supprimerPlanElecDefinitivement(id) }
                planElecAEffacer = nil
            }
            Button("Annuler", role: .cancel) { planElecAEffacer = nil }   // le plan reste dans la corbeille
        } message: {
            Text(planElecAEffacer.flatMap { store.resumeSuppressionPlanElec($0) } ?? "")
        }
        .confirmationDialog("Supprimer définitivement ce plan ?", isPresented: Binding(get: { planAEffacer != nil }, set: { if !$0 { planAEffacer = nil } }),
                            titleVisibility: .visible) {
            Button("Supprimer définitivement", role: .destructive) {
                if let id = planAEffacer { store.supprimerPlanDefinitivement(id) }
                planAEffacer = nil
            }
            Button("Annuler", role: .cancel) { planAEffacer = nil }   // le plan reste dans la corbeille
        } message: {
            Text(planAEffacer.flatMap { store.resumeSuppressionPlan($0) } ?? "")
        }
        .confirmationDialog("Supprimer définitivement ?", isPresented: Binding(get: { aEffacer != nil }, set: { if !$0 { aEffacer = nil } }),
                            titleVisibility: .visible) {
            Button("Supprimer définitivement", role: .destructive) {
                if let id = aEffacer { store.supprimerDefinitivement(id) }
                aEffacer = nil
            }
            Button("Annuler", role: .cancel) { aEffacer = nil }   // l'affaire reste dans la corbeille
        } message: {
            Text(aEffacer.flatMap { store.resumeSuppression($0) } ?? "")
        }
    }
}
