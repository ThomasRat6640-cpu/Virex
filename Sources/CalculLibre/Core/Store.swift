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

    private let url: URL = {
        let dir = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("CalculLibre", isDirectory: true)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        return dir.appendingPathComponent("donnees.json")
    }()

    private struct Snapshot: Codable { var company: Company; var projects: [Project] }
    private var loading = false

    init() {
        loading = true
        if let d = try? Data(contentsOf: url), let s = try? JSONDecoder().decode(Snapshot.self, from: d) {
            company = s.company
            projects = s.projects
        }
        loading = false
    }

    private func save() {
        guard !loading else { return }
        let enc = JSONEncoder()
        enc.outputFormatting = .prettyPrinted
        if let d = try? enc.encode(Snapshot(company: company, projects: projects)) {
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
}
