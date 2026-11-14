import Foundation
import SwiftUI

/// Informations de l'entreprise imprimées en en-tête de chaque note.
struct Company: Codable, Equatable {
    var name: String = "Mon entreprise"
    var trade: String = ""
    var address: String = ""
    var phone: String = ""
    var email: String = ""
    var siret: String = ""
    var author: String = ""
    var logoPNG: Data? = nil
}

/// Un calcul enregistré dans un projet.
struct SavedCalc: Codable, Identifiable, Equatable {
    var id = UUID()
    var calculatorID: String
    var title: String
    var values: [String: Value]
    var indice: String = "A"
    var date = Date()
    var comment: String = ""
}

struct Project: Codable, Identifiable, Equatable {
    var id = UUID()
    var name: String
    var client: String = ""
    var site: String = ""
    var calcs: [SavedCalc] = []
    var created = Date()
}

@MainActor
final class Store: ObservableObject {
    @Published var company = Company() { didSet { save() } }
    @Published var projects: [Project] = [] { didSet { save() } }
    /// Identifiants des calculateurs favoris et récemment ouverts.
    @Published var favorites: [String] = [] { didSet { save() } }
    @Published var recents: [String] = [] { didSet { save() } }

    private let url: URL = {
        let dir = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("CalculLibre", isDirectory: true)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        return dir.appendingPathComponent("donnees.json")
    }()

    private struct Snapshot: Codable {
        var company: Company
        var projects: [Project]
        var favorites: [String]?
        var recents: [String]?
    }
    private var loading = false
    private let persistent: Bool

    /// `inMemory` : aucune lecture ni écriture sur disque (captures d'écran, tests).
    init(inMemory: Bool = false) {
        persistent = !inMemory
        guard persistent else { return }
        loading = true
        if let d = try? Data(contentsOf: url), let s = try? JSONDecoder().decode(Snapshot.self, from: d) {
            company = s.company
            projects = s.projects
            favorites = s.favorites ?? []
            recents = s.recents ?? []
        }
        loading = false
    }

    private func save() {
        guard !loading, persistent else { return }
        let enc = JSONEncoder()
        enc.outputFormatting = .prettyPrinted
        if let d = try? enc.encode(Snapshot(company: company, projects: projects, favorites: favorites, recents: recents)) {
            try? d.write(to: url, options: .atomic)
        }
    }

    func addProject(_ name: String) -> Project {
        let p = Project(name: name)
        projects.append(p)
        return p
    }

    func save(calc: SavedCalc, in projectID: UUID) {
        guard let i = projects.firstIndex(where: { $0.id == projectID }) else { return }
        if let j = projects[i].calcs.firstIndex(where: { $0.id == calc.id }) {
            projects[i].calcs[j] = calc
        } else {
            projects[i].calcs.append(calc)
        }
    }

    func project(_ id: UUID?) -> Project? { projects.first { $0.id == id } }

    func savedCalc(_ id: UUID?, in projectID: UUID?) -> SavedCalc? {
        guard let id else { return nil }
        return project(projectID)?.calcs.first { $0.id == id }
    }

    func isFavorite(_ id: String) -> Bool { favorites.contains(id) }

    func toggleFavorite(_ id: String) {
        if favorites.contains(id) { favorites.removeAll { $0 == id } } else { favorites.append(id) }
    }

    func touchRecent(_ id: String) {
        var r = recents.filter { $0 != id }
        r.insert(id, at: 0)
        recents = Array(r.prefix(6))
    }
}
