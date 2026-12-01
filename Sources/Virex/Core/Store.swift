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

enum ProjectKind: String, Codable, CaseIterable, Identifiable {
    case industriel, commercial, particulier
    var id: String { rawValue }
    var label: String { switch self { case .industriel: "Site industriel"; case .commercial: "Commerce, tertiaire"; case .particulier: "Particulier" } }
    var symbol: String { switch self { case .industriel: "building.2"; case .commercial: "storefront"; case .particulier: "house" } }
}

struct Project: Codable, Identifiable, Equatable {
    var id = UUID()
    var name: String
    var client: String = ""
    var site: String = ""
    var calcs: [SavedCalc] = []
    var created = Date()
    var kind: ProjectKind = .industriel
    /// Entreprise cliente (industriel / commercial).
    var clientCompany: String = ""
    /// Responsable côté client, ou nom du particulier.
    var contactName: String = ""
    var contactRole: String = ""
    var contactPhone: String = ""
    var contactEmail: String = ""
    /// Bien concerné (maison, appartement…) pour un particulier.
    var property: String = ""
    /// Maison du projet : l'adresse choisie dans le module solaire (climat : DJU, température de base).
    var lieu: LieuMaison? = nil

    init(name: String) { self.name = name }

    enum CodingKeys: String, CodingKey { case id, name, client, site, calcs, created, kind, clientCompany, contactName, contactRole, contactPhone, contactEmail, property, lieu }
    init(from d: Decoder) throws {
        let c = try d.container(keyedBy: CodingKeys.self)
        id = try c.decode(UUID.self, forKey: .id); name = try c.decode(String.self, forKey: .name)
        client = try c.decodeIfPresent(String.self, forKey: .client) ?? ""
        site = try c.decodeIfPresent(String.self, forKey: .site) ?? ""
        calcs = try c.decodeIfPresent([SavedCalc].self, forKey: .calcs) ?? []
        created = try c.decodeIfPresent(Date.self, forKey: .created) ?? Date()
        kind = try c.decodeIfPresent(ProjectKind.self, forKey: .kind) ?? .industriel
        clientCompany = try c.decodeIfPresent(String.self, forKey: .clientCompany) ?? ""
        contactName = try c.decodeIfPresent(String.self, forKey: .contactName) ?? ""
        contactRole = try c.decodeIfPresent(String.self, forKey: .contactRole) ?? ""
        contactPhone = try c.decodeIfPresent(String.self, forKey: .contactPhone) ?? ""
        contactEmail = try c.decodeIfPresent(String.self, forKey: .contactEmail) ?? ""
        property = try c.decodeIfPresent(String.self, forKey: .property) ?? ""
        lieu = try? c.decodeIfPresent(LieuMaison.self, forKey: .lieu)
    }

    /// Libellé client pour la note de calcul.
    var clientLine: String {
        switch kind {
        case .particulier: return [contactName, property].filter { !$0.isEmpty }.joined(separator: " - ")
        default:
            var s = clientCompany.isEmpty ? client : clientCompany
            if !contactName.isEmpty { s += (s.isEmpty ? "" : " - ") + contactName + (contactRole.isEmpty ? "" : " (\(contactRole))") }
            return s
        }
    }
}

/// Profil de l'utilisateur. Identité obligatoire, entreprise facultative.
struct Profile: Codable, Equatable {
    var firstName = ""
    var lastName = ""
    var jobTitle = ""
    var email = ""
    var phone = ""
    var hasCompany = false
    var isComplete: Bool { ![firstName, lastName, email].contains { $0.trimmingCharacters(in: .whitespaces).isEmpty } }
    var fullName: String { "\(firstName) \(lastName)".trimmingCharacters(in: .whitespaces) }
    var initials: String { String(firstName.prefix(1) + lastName.prefix(1)).uppercased() }
}

@MainActor
final class Store: ObservableObject {
    @Published var company = Company() { didSet { save() } }
    @Published var projects: [Project] = [] { didSet { save() } }
    /// Identifiants des calculateurs favoris et récemment ouverts.
    @Published var favorites: [String] = [] { didSet { save() } }
    @Published var recents: [String] = [] { didSet { save() } }
    @Published var profile = Profile() { didSet { save() } }
    @Published var schemas: [Schema] = [] { didSet { save() } }
    /// Dernière adresse choisie dans le module solaire.
    @Published var lieuMaison: LieuMaison? { didSet { save() } }
    /// Plans électriques enregistrés (unifilaire, câblage, tableau réalisé) : leur entrée, recalculée par le cœur à l'ouverture.
    @Published var plansElec: [PlanElecSauve] = [] { didSet { save() } }

    /// Société imprimée en tête des notes : l'entreprise si renseignée, sinon la personne.
    var header: Company {
        var c = profile.hasCompany ? company : Company(name: profile.fullName)
        if c.name.trimmingCharacters(in: .whitespaces).isEmpty || c.name == "Mon entreprise" { c.name = profile.fullName }
        c.author = [profile.fullName, profile.jobTitle].filter { !$0.isEmpty }.joined(separator: ", ")
        if !profile.hasCompany { c.email = profile.email; c.phone = profile.phone }
        return c
    }

    private let url: URL = {
        let dir = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("Virex", isDirectory: true)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        return dir.appendingPathComponent("donnees.json")
    }()

    private struct Snapshot: Codable {
        var company: Company
        var projects: [Project]
        var favorites: [String]?
        var recents: [String]?
        var profile: Profile?
        var schemas: [Schema]?
        var lieuMaison: LieuMaison?
        var plansElec: [PlanElecSauve]?
        init(company: Company, projects: [Project], favorites: [String]?, recents: [String]?, profile: Profile?, schemas: [Schema]?, lieuMaison: LieuMaison?, plansElec: [PlanElecSauve]? = nil) {
            self.lieuMaison = lieuMaison
            self.company = company; self.projects = projects; self.favorites = favorites; self.recents = recents; self.profile = profile; self.schemas = schemas; self.plansElec = plansElec
        }
        /// Lecture tolérante : une partie illisible (ancien format) ne fait jamais perdre les autres.
        init(from d: Decoder) throws {
            let c = try d.container(keyedBy: CodingKeys.self)
            company = (try? c.decode(Company.self, forKey: .company)) ?? Company()
            projects = (try? c.decode([Project].self, forKey: .projects)) ?? []
            favorites = try? c.decodeIfPresent([String].self, forKey: .favorites)
            recents = try? c.decodeIfPresent([String].self, forKey: .recents)
            profile = try? c.decodeIfPresent(Profile.self, forKey: .profile)
            schemas = try? c.decodeIfPresent([Schema].self, forKey: .schemas)
            lieuMaison = try? c.decodeIfPresent(LieuMaison.self, forKey: .lieuMaison)
            plansElec = try? c.decodeIfPresent([PlanElecSauve].self, forKey: .plansElec)
        }
    }
    private var loading = false
    private let persistent: Bool

    /// `inMemory` : aucune lecture ni écriture sur disque (captures d'écran, tests).
    init(inMemory: Bool = false) {
        persistent = !inMemory
        guard persistent else { return }
        loading = true
        if let d = try? Data(contentsOf: url) {
            // Copie de sécurité du fichier avant toute réécriture.
            let bak = url.deletingLastPathComponent().appendingPathComponent("donnees-copie.json")
            try? FileManager.default.removeItem(at: bak); try? d.write(to: bak)
        }
        if let d = try? Data(contentsOf: url), let s = try? JSONDecoder().decode(Snapshot.self, from: d) {
            company = s.company
            projects = s.projects
            favorites = s.favorites ?? []
            recents = s.recents ?? []
            profile = s.profile ?? Profile()
            schemas = s.schemas ?? []
            lieuMaison = s.lieuMaison
            plansElec = s.plansElec ?? []
        }
        loading = false
    }

    private func save() {
        guard !loading, persistent else { return }
        let enc = JSONEncoder()
        enc.outputFormatting = .prettyPrinted
        if let d = try? enc.encode(Snapshot(company: company, projects: projects, favorites: favorites, recents: recents, profile: profile, schemas: schemas, lieuMaison: lieuMaison, plansElec: plansElec)) {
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

/// Un plan électrique enregistré : sa vue et son entrée (JSON du cœur), recalculée à l'ouverture.
struct PlanElecSauve: Codable, Identifiable, Equatable {
    var id = UUID()
    var nom: String
    /// « unifilaire », « cablage » ou « tableau ».
    var vue: String
    /// Entrée de la vue : texte décrit (unifilaire, câblage) ou tableau JSON (tableau réalisé).
    var entree: String
    var date = Date()
}
