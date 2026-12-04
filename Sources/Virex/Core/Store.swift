import Foundation
import SwiftUI
import CryptoKit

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
    /// Émissions de la note (V-09) : ce qui a été remis, figé ; facultatif (anciens calculs : aucune émission).
    var emissions: [Emission]? = nil

    /// Variante : nouvel identifiant, « (variante) », datée d'aujourd'hui, sans historique d'émissions (jamais émise ;
    /// sinon le dossier joindrait la note de l'original, issue 78).
    func variante() -> SavedCalc {
        var d = self; d.id = UUID(); d.title += " (variante)"; d.date = Date(); d.emissions = nil
        return d
    }
}

/// Un résultat clé tel qu'il a été émis.
struct ResultatFige: Codable, Equatable {
    var label: String
    var value: String
    var unit: String
    var principal: Bool? = nil
}

/// Une note émise : figée, archivée une fois pour toutes, jamais recalculée (V-09).
struct Emission: Codable, Equatable {
    var date: Date
    var indice: String
    var objet: String
    var resultats: [ResultatFige]
    var statut: String
    var version: String
    /// Empreinte SHA-256 du PDF émis.
    var empreinte: String
    /// Chemin de l'archive, relatif au dossier des données (emissions/…).
    var archive: String
    /// Saisies et observations de la note émise (pour voir un écart qui ne change pas les résultats).
    var saisies: [String: Value]? = nil
    var commentaire: String? = nil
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
    /// Logo propre à l'affaire (PNG ou JPEG), facultatif ; transporté par l'échange d'affaire (L03), pas encore utilisé dans les notes.
    var logoPNG: Data? = nil

    init(name: String) { self.name = name }

    enum CodingKeys: String, CodingKey { case id, name, client, site, calcs, created, kind, clientCompany, contactName, contactRole, contactPhone, contactEmail, property, lieu, logoPNG }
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
        logoPNG = try? c.decodeIfPresent(Data.self, forKey: .logoPNG)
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
    /// Affaires retirées (V-20) : gardées entières, restaurables avec leurs identifiants, jusqu'à la suppression définitive.
    @Published var corbeille: [ProjetSupprime] = [] { didSet { save() } }
    /// Plans retirés (issue 69) : gardés entiers, lien d'affaire compris, jusqu'à la suppression définitive confirmée.
    @Published var corbeillePlans: [PlanSupprime] = [] { didSet { save() } }
    /// Plans électriques retirés (issue 69) : gardés entiers jusqu'à la suppression définitive confirmée.
    @Published var corbeillePlansElec: [PlanElecSupprime] = [] { didSet { save() } }
    /// Calculs retirés (issue 78) : gardés entiers (historique d'émissions compris) avec leur affaire, jusqu'à la suppression définitive.
    @Published var corbeilleCalculs: [CalculSupprime] = [] { didSet { save() } }

    /// Société imprimée en tête des notes : l'entreprise si renseignée, sinon la personne.
    var header: Company {
        var c = profile.hasCompany ? company : Company(name: profile.fullName)
        if c.name.trimmingCharacters(in: .whitespaces).isEmpty || c.name == "Mon entreprise" { c.name = profile.fullName }
        c.author = [profile.fullName, profile.jobTitle].filter { !$0.isEmpty }.joined(separator: ", ")
        if !profile.hasCompany { c.email = profile.email; c.phone = profile.phone }
        return c
    }

    /// Fichier des données ; injectable pour les essais (`--essai-donnees`).
    let url: URL
    static var urlParDefaut: URL {
        #if DEBUG
        // Essais visuels (développement seulement) : `--dossier-donnees <dossier>` place les données du Store (donnees.json,
        // émissions PDF, logo) dans un profil fictif. Limite : le cache du calculateur DJU (ClimatView) reste dans le vrai profil.
        let args = CommandLine.arguments
        if let k = args.firstIndex(of: "--dossier-donnees") {
            // Chemin absent ou pris sur une autre option : arrêt net plutôt que d'ouvrir le vrai profil
            guard k + 1 < args.count, !args[k + 1].hasPrefix("--"), !args[k + 1].isEmpty else {
                fatalError("--dossier-donnees attend un dossier")
            }
            let dir = URL(fileURLWithPath: args[k + 1], isDirectory: true)
            try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
            return dir.appendingPathComponent("donnees.json")
        }
        #endif
        let dir = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("Virex", isDirectory: true)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        return dir.appendingPathComponent("donnees.json")
    }
    /// Dernière copie validée : écrite seulement après une lecture complète, sans aucun élément illisible.
    var urlCopieValidee: URL { url.deletingLastPathComponent().appendingPathComponent("donnees-copie.json") }

    /// Ce qui s'écrit dans donnees.json. La lecture se fait à part (`Store.lire`), élément par élément.
    private struct Snapshot: Encodable {
        var company: Company
        var projects: [Project]
        var favorites: [String]?
        var recents: [String]?
        var profile: Profile?
        var schemas: [Schema]?
        var lieuMaison: LieuMaison?
        var plansElec: [PlanElecSauve]?
        var corbeille: [ProjetSupprime]?
        var corbeillePlans: [PlanSupprime]?
        var corbeillePlansElec: [PlanElecSupprime]?
        var corbeilleCalculs: [CalculSupprime]?
        var illisibles: [DonneeIllisible]?
    }

    /// Résultat de la lecture du fichier : ce qui a été lu, les éléments rejetés à cette lecture, et ceux déjà gardés de côté.
    struct Lecture {
        var company: Company?
        var projects: [Project]?
        var favorites: [String]?
        var recents: [String]?
        var profile: Profile?
        var schemas: [Schema]?
        var lieuMaison: LieuMaison?
        var plansElec: [PlanElecSauve]?
        var corbeille: [ProjetSupprime]?
        var corbeillePlans: [PlanSupprime]?
        var corbeillePlansElec: [PlanElecSupprime]?
        var corbeilleCalculs: [CalculSupprime]?
        var rejets: [DonneeIllisible] = []
        var gardes: [DonneeIllisible] = []
    }

    /// Lecture tolérante, élément par élément : un élément illisible (identifiant abîmé, ancien format incompatible…) est
    /// gardé tel quel, avec sa collection et sa position, sans faire perdre les autres. nil : ce n'est pas un objet JSON.
    nonisolated static func lire(_ data: Data) -> Lecture? {
        // Un fichier de données a toujours la liste des affaires (écrite même vide) : sans elle (« {} », autre fichier),
        // ce n'est pas un fichier de données, il ne doit ni ouvrir un magasin vide ni remplacer la copie validée.
        guard let racine = (try? JSONSerialization.jsonObject(with: data, options: [.fragmentsAllowed])) as? [String: Any],
              racine["projects"] is [Any] else { return nil }
        var l = Lecture()
        func brut(_ v: Any) -> String {
            (try? JSONSerialization.data(withJSONObject: v, options: [.fragmentsAllowed, .sortedKeys])).flatMap { String(data: $0, encoding: .utf8) } ?? ""
        }
        func rejet(_ cle: String, _ k: Int, _ v: Any, _ e: Error) {
            l.rejets.append(DonneeIllisible(collection: cle, position: k, json: brut(v), erreur: String(String(describing: e).prefix(300))))
        }
        func decoder<T: Decodable>(_ v: Any) throws -> T {
            try JSONDecoder().decode(T.self, from: JSONSerialization.data(withJSONObject: v, options: [.fragmentsAllowed]))
        }
        func un<T: Decodable>(_ cle: String) -> T? {
            guard let v = racine[cle], !(v is NSNull) else { return nil }   // champ absent (ancien format) : valeur par défaut
            do { return try decoder(v) as T } catch { rejet(cle, -1, v, error); return nil }
        }
        func liste<T: Decodable>(_ cle: String) -> [T]? {
            guard let v = racine[cle], !(v is NSNull) else { return nil }
            guard let tab = v as? [Any] else { rejet(cle, -1, v, DecodingError.typeMismatch([Any].self, .init(codingPath: [], debugDescription: "liste attendue"))); return nil }
            var ok: [T] = []
            for (k, e) in tab.enumerated() { do { ok.append(try decoder(e)) } catch { rejet(cle, k, e, error) } }
            return ok
        }
        l.gardes = liste("illisibles") ?? []
        l.company = un("company"); l.projects = liste("projects"); l.favorites = liste("favorites"); l.recents = liste("recents")
        l.profile = un("profile"); l.schemas = liste("schemas"); l.lieuMaison = un("lieuMaison"); l.plansElec = liste("plansElec")
        l.corbeille = liste("corbeille"); l.corbeillePlans = liste("corbeillePlans")
        l.corbeillePlansElec = liste("corbeillePlansElec")
        l.corbeilleCalculs = liste("corbeilleCalculs")
        return l
    }

    private var loading = false
    let persistent: Bool
    /// Plusieurs changements regroupés : une seule écriture à la fin (jamais d'état intermédiaire sur le disque).
    /// Vrai pendant une opération qui change plusieurs listes puis écrit une seule fois (pas d'écriture à chaque didSet).
    var regroupement = false
    /// Nombre d'écritures du fichier tentées (essais).
    private(set) var ecrituresTentees = 0
    /// Copie exacte du fichier lu, pour la sauvegarde horodatée avant d'enregistrer une récupération.
    private var original: Data?
    /// Copie horodatée déjà faite pendant cette séance (une seule, même si l'enregistrement doit être retenté).
    private var copieRecuperation: URL?
    /// Éléments illisibles : réécrits à l'identique à chaque enregistrement (rien n'est perdu).
    private(set) var illisibles: [DonneeIllisible] = []
    /// Lecture partielle non encore validée par l'utilisateur.
    @Published private(set) var enRecuperation = false
    /// Aucune écriture automatique : récupération en attente, ou fichier illisible laissé intact.
    @Published private(set) var ecritureBloquee = false
    @Published private(set) var modificationsNonEnregistrees = false
    /// Message affiché dans la fenêtre principale tant que le problème n'est pas résolu.
    @Published private(set) var alerteDonnees: AlerteDonnees?

    /// `inMemory` : aucune lecture ni écriture sur disque (captures d'écran, tests). `url` : autre fichier (essais).
    init(inMemory: Bool = false, url: URL? = nil) {
        persistent = !inMemory
        self.url = url ?? (inMemory ? URL(fileURLWithPath: "/dev/null") : Store.urlParDefaut)
        guard persistent else { return }
        loading = true
        defer { loading = false }
        guard FileManager.default.fileExists(atPath: self.url.path) else { return }   // première ouverture
        let data: Data
        do { data = try Data(contentsOf: self.url) }
        catch {
            ecritureBloquee = true
            alerteDonnees = AlerteDonnees(genre: .illisible, message: "Le fichier des données n'a pas pu être ouvert (\(error.localizedDescription)). Il est laissé intact et rien ne sera enregistré.")
            return
        }
        original = data
        guard let l = Store.lire(data) else {
            ecritureBloquee = true
            alerteDonnees = AlerteDonnees(genre: .illisible, message: "Le fichier des données n'est pas lisible. Il est laissé intact et rien ne sera enregistré ; la dernière copie validée est donnees-copie.json, dans le même dossier.")
            return
        }
        company = l.company ?? Company()
        projects = l.projects ?? []
        favorites = l.favorites ?? []
        recents = l.recents ?? []
        profile = l.profile ?? Profile()
        schemas = l.schemas ?? []
        lieuMaison = l.lieuMaison
        plansElec = l.plansElec ?? []
        corbeille = l.corbeille ?? []
        corbeillePlans = l.corbeillePlans ?? []
        corbeillePlansElec = l.corbeillePlansElec ?? []
        corbeilleCalculs = l.corbeilleCalculs ?? []
        illisibles = l.gardes + l.rejets
        if !l.rejets.isEmpty {
            enRecuperation = true; ecritureBloquee = true
            let quoi = Dictionary(grouping: l.rejets, by: \.collection).map { "\($0.value.count) dans \($0.key)" }.sorted().joined(separator: ", ")
            alerteDonnees = AlerteDonnees(genre: .recuperation, message: "Des éléments des données sont illisibles (\(quoi)). Le reste est ouvert. Rien n'est enregistré tant que la récupération n'est pas validée ; les éléments illisibles seront gardés tels quels.")
        } else if illisibles.isEmpty {
            do { try data.write(to: urlCopieValidee, options: .atomic) }
            catch { alerteDonnees = AlerteDonnees(genre: .ecriture, message: "La copie de secours n'a pas pu être écrite (\(error.localizedDescription)).") }
        }
    }

    /// Valide une lecture partielle : copie horodatée de l'original (jamais écrasée), puis enregistrement avec les éléments
    /// illisibles gardés tels quels. Si la copie échoue, rien n'est enregistré.
    @discardableResult
    func enregistrerRecuperation() -> Bool {
        guard enRecuperation, let original else { return false }
        if copieRecuperation == nil {
            let f = DateFormatter(); f.locale = Locale(identifier: "en_US_POSIX"); f.dateFormat = "yyyyMMdd-HHmmss"
            let copie = url.deletingLastPathComponent().appendingPathComponent("donnees-avant-recuperation-\(f.string(from: Date())).json")
            do { try original.write(to: copie, options: .withoutOverwriting); copieRecuperation = copie }
            catch {
                alerteDonnees = AlerteDonnees(genre: .recuperation, message: "La copie de l'original n'a pas pu être faite (\(error.localizedDescription)) : rien n'est enregistré.")
                return false
            }
        }
        // La récupération n'est validée qu'une fois l'enregistrement réussi ; sinon le bouton reste pour réessayer
        if let e = ecrire() {
            alerteDonnees = AlerteDonnees(genre: .recuperation, message: "L'original est copié (\(copieRecuperation?.lastPathComponent ?? "")), mais l'enregistrement a échoué (\(e.localizedDescription)). Rien d'autre n'est écrit ; réessayer.")
            return false
        }
        enRecuperation = false; ecritureBloquee = false; modificationsNonEnregistrees = false; alerteDonnees = nil
        return true
    }

    /// Écrit le fichier (atomique). nil si c'est fait, sinon l'erreur.
    func ecrire() -> Error? {
        ecrituresTentees += 1
        let enc = JSONEncoder()
        enc.outputFormatting = .prettyPrinted
        do {
            let d = try enc.encode(Snapshot(company: company, projects: projects, favorites: favorites, recents: recents, profile: profile,
                                            schemas: schemas, lieuMaison: lieuMaison, plansElec: plansElec, corbeille: corbeille.isEmpty ? nil : corbeille,
                                            corbeillePlans: corbeillePlans.isEmpty ? nil : corbeillePlans,
                                            corbeillePlansElec: corbeillePlansElec.isEmpty ? nil : corbeillePlansElec,
                                            corbeilleCalculs: corbeilleCalculs.isEmpty ? nil : corbeilleCalculs,
                                            illisibles: illisibles.isEmpty ? nil : illisibles))
            try d.write(to: url, options: .atomic)
            return nil
        } catch { return error }
    }

    private func save() {
        guard !loading, persistent, !regroupement else { return }
        if ecritureBloquee { modificationsNonEnregistrees = true; return }
        if let e = ecrire() {
            alerteDonnees = AlerteDonnees(genre: .ecriture, message: "Les modifications n'ont pas pu être enregistrées (\(e.localizedDescription)). Elles restent ouvertes dans l'app.")
        } else if alerteDonnees?.genre == .ecriture { alerteDonnees = nil }
    }

    func addProject(_ name: String) -> Project {
        let p = Project(name: name)
        projects.append(p)
        return p
    }

    func save(calc: SavedCalc, in projectID: UUID) {
        guard let i = projects.firstIndex(where: { $0.id == projectID }) else { return }
        if let j = projects[i].calcs.firstIndex(where: { $0.id == calc.id }) {
            var c = calc
            if c.emissions == nil { c.emissions = projects[i].calcs[j].emissions }   // un calcul modifié garde ses émissions (V-09)
            projects[i].calcs[j] = c
        } else {
            projects[i].calcs.append(calc)
        }
    }

    func project(_ id: UUID?) -> Project? { projects.first { $0.id == id } }
    func savedCalc(_ id: UUID?, in projet: UUID) -> SavedCalc? { project(projet)?.calcs.first { $0.id == id } }

    // MARK: Émissions des notes (V-09)

    /// Dossier des données (donnees.json, copies, archives des émissions).
    var dossierDonnees: URL { url.deletingLastPathComponent() }

    nonisolated static func empreinte(_ d: Data) -> String { SHA256.hash(data: d).map { String(format: "%02x", $0) }.joined() }

    enum ErreurEmission: LocalizedError {
        case calculIntrouvable, ecritureBloquee, enregistrement(String)
        var errorDescription: String? {
            switch self {
            case .calculIntrouvable: return "le calcul n'est plus dans l'affaire"
            case .ecritureBloquee: return "les données sont en récupération ou illisibles : rien n'est enregistré"
            case .enregistrement(let m): return m
            }
        }
    }

    /// Archive les octets d'un PDF émis sous emissions/…, sans jamais écraser (nom pris → -2, -3…). Rend le chemin relatif.
    func archiverPDF(_ pdf: Data, projet: UUID, calcul id: UUID, indice: String, date: Date) throws -> String {
        let f = DateFormatter(); f.locale = Locale(identifier: "en_US_POSIX"); f.dateFormat = "yyyyMMdd-HHmmss-SSS"
        let indiceFichier = indice.filter { $0.isLetter || $0.isNumber }
        let base = "emissions/\(projet.uuidString.prefix(8))/\(id.uuidString.prefix(8))-ind\(indiceFichier.isEmpty ? "X" : indiceFichier)-\(f.string(from: date))"
        try FileManager.default.createDirectory(at: dossierDonnees.appendingPathComponent(base).deletingLastPathComponent(), withIntermediateDirectories: true)
        var n = 1
        while true {
            let relatif = base + (n == 1 ? "" : "-\(n)") + ".pdf"
            do { try pdf.write(to: dossierDonnees.appendingPathComponent(relatif), options: .withoutOverwriting); return relatif }
            catch CocoaError.fileWriteFileExists where n < 50 { n += 1 }
        }
    }

    /// Enregistre une émission : archive les octets du PDF remis (sans jamais écraser), puis l'ajoute à l'historique du calcul,
    /// en une écriture. Si l'archive ou l'écriture échoue, aucune émission n'est enregistrée et l'archive est retirée.
    @discardableResult
    func emettre(pdf: Data, resultats: [ResultatFige], statut: String, objet: String, indice: String,
                 saisies: [String: Value]? = nil, commentaire: String? = nil,
                 calcul id: UUID, dans projet: UUID, le date: Date = Date()) -> Result<Emission, Error> {
        guard persistent, !ecritureBloquee else { return .failure(ErreurEmission.ecritureBloquee) }
        guard let i = projects.firstIndex(where: { $0.id == projet }), let j = projects[i].calcs.firstIndex(where: { $0.id == id }) else {
            return .failure(ErreurEmission.calculIntrouvable)
        }
        let relatif: String, fichier: URL
        do { relatif = try archiverPDF(pdf, projet: projet, calcul: id, indice: indice, date: date); fichier = dossierDonnees.appendingPathComponent(relatif) }
        catch { return .failure(ErreurEmission.enregistrement("archive impossible : \(error.localizedDescription)")) }
        let version = Bundle.main.infoDictionary?["CFBundleShortVersionString"] as? String ?? "développement"
        let e = Emission(date: date, indice: indice, objet: objet, resultats: resultats, statut: statut, version: version,
                         empreinte: Store.empreinte(pdf), archive: relatif, saisies: saisies, commentaire: commentaire)
        let avant = projects
        regroupement = true
        projects[i].calcs[j].emissions = (projects[i].calcs[j].emissions ?? []) + [e]
        regroupement = false
        if let err = ecrire() {
            regroupement = true; projects = avant; regroupement = false   // rien n'est enregistré : l'historique revient à l'état d'avant
            try? FileManager.default.removeItem(at: fichier)
            alerteDonnees = AlerteDonnees(genre: .ecriture, message: "La note est exportée, mais son émission n'a pas pu être enregistrée (\(err.localizedDescription)).")
            return .failure(ErreurEmission.enregistrement(err.localizedDescription))
        }
        if alerteDonnees?.genre == .ecriture { alerteDonnees = nil }
        return .success(e)
    }

    // MARK: Affaire d'un calcul ou d'un plan (V-11)

    /// Nom d'une affaire qui la distingue de ses homonymes : nom, client, date de création ; si tout coïncide avec une autre
    /// affaire (liste ou corbeille), une courte référence tirée de son identifiant est ajoutée.
    func nomDistinct(_ p: Project) -> String {
        func base(_ x: Project) -> String {
            var s = x.name
            let client = x.clientLine
            if !client.isEmpty { s += " — " + client }
            return s + " — créée le " + x.created.formatted(date: .numeric, time: .omitted)
        }
        let b = base(p)
        let toutes = projects + corbeille.map(\.projet)
        let ambigu = toutes.contains { $0.id != p.id && base($0) == b }
        return ambigu ? b + " — réf. " + String(p.id.uuidString.replacingOccurrences(of: "-", with: "").prefix(8)) : b
    }

    /// Libellé de l'affaire liée : son nom distinct, « Hors affaire », ou « Affaire indisponible » si elle est dans la corbeille
    /// ou introuvable (le lien est gardé : restaurer l'affaire le rétablit).
    func libelleAffaire(_ id: UUID?) -> String {
        guard let id else { return "Hors affaire" }
        if let p = project(id) { return nomDistinct(p) }
        if let r = corbeille.first(where: { $0.id == id }) { return "Affaire indisponible (« \(r.projet.name) » est dans la corbeille)" }
        return "Affaire indisponible"
    }

    /// Ce que la note imprime pour l'affaire : nom et client, ou vide hors affaire.
    func affaireDeNote(_ id: UUID?) -> String {
        guard let p = project(id) else { return "" }
        let c = p.clientLine
        return c.isEmpty ? p.name : p.name + " - " + c
    }

    /// Plans liés à une affaire.
    func plans(deLAffaire id: UUID) -> [Schema] { schemas.filter { $0.affaire == id } }

    // MARK: Corbeille des affaires (V-20)

    /// Retire une affaire de la liste sans rien effacer : elle va dans la corbeille, entière (identifiant, calculs, variantes).
    func mettreALaCorbeille(_ id: UUID) {
        guard let p = projects.first(where: { $0.id == id }) else { return }
        enUneEcriture {   // les deux listes changent ensemble sur le disque : jamais l'affaire à deux endroits, ni nulle part
            corbeille.append(ProjetSupprime(projet: p, retireLe: Date()))
            projects.removeAll { $0.id == id }
        }
    }

    /// Applique plusieurs changements puis enregistre une seule fois (écriture atomique).
    private func enUneEcriture(_ changements: () -> Void) {
        regroupement = true
        changements()
        regroupement = false
        save()
    }

    /// Remet l'affaire dans la liste, telle qu'elle était (même identifiant).
    func restaurer(_ id: UUID) {
        guard let k = corbeille.firstIndex(where: { $0.id == id }) else { return }
        let p = corbeille[k].projet
        enUneEcriture {
            if !projects.contains(where: { $0.id == id }) { projects.append(p) }
            corbeille.removeAll { $0.id == id }
        }
    }

    /// Texte de la confirmation avant la suppression définitive : nom et nombre de calculs concernés.
    func resumeSuppression(_ id: UUID) -> String? {
        guard let p = corbeille.first(where: { $0.id == id })?.projet else { return nil }
        let n = p.calcs.count
        return "« \(p.name) » et \(n == 0 ? "aucun calcul" : n == 1 ? "son calcul" : "ses \(n) calculs") seront effacés définitivement."
            + Store.phraseNotesEmises(p.calcs.reduce(0) { $0 + ($1.emissions?.count ?? 0) }) + " Cette action ne peut pas être annulée."
    }

    /// Les PDF émis ne sont jamais effacés (issue 78, règle validée par Codex) : la confirmation le dit.
    nonisolated static func phraseNotesEmises(_ n: Int) -> String {
        n == 0 ? "" : n == 1 ? " Sa note émise (PDF) reste dans le dossier des émissions." : " Les \(n) notes émises (PDF) restent dans le dossier des émissions."
    }

    // MARK: Corbeille des calculs (issue 78)

    /// Retire un calcul de son affaire sans rien effacer : il va dans la corbeille, entier (historique d'émissions compris).
    /// Les PDF archivés ne bougent pas.
    func mettreCalculALaCorbeille(_ id: UUID, de projet: UUID) {
        guard let i = projects.firstIndex(where: { $0.id == projet }), let c = projects[i].calcs.first(where: { $0.id == id }) else { return }
        enUneEcriture {   // une seule écriture : jamais le calcul à deux endroits, ni nulle part
            corbeilleCalculs.append(CalculSupprime(calcul: c, projet: projet, retireLe: Date()))
            projects[i].calcs.removeAll { $0.id == id }
        }
    }

    /// Remet le calcul dans son affaire, tel qu'il était (même identifiant, même historique). nil si c'est fait ; sinon le motif
    /// du refus, et rien ne change.
    @discardableResult
    func restaurerCalcul(_ id: UUID) -> String? {
        guard let r = corbeilleCalculs.first(where: { $0.id == id }) else { return "calcul introuvable dans la corbeille" }
        guard let i = projects.firstIndex(where: { $0.id == r.projet }) else {
            return corbeille.contains { $0.id == r.projet } ? "son affaire est dans la corbeille : restaurez d'abord l'affaire"
                                                             : "son affaire a été supprimée définitivement"
        }
        enUneEcriture {
            if !projects[i].calcs.contains(where: { $0.id == id }) { projects[i].calcs.append(r.calcul) }
            corbeilleCalculs.removeAll { $0.id == id }
        }
        return nil
    }

    /// Nom de l'affaire d'un calcul retiré, même si elle est à la corbeille ou supprimée.
    func affaireDuCalculRetire(_ r: CalculSupprime) -> String {
        project(r.projet)?.name ?? corbeille.first { $0.id == r.projet }.map { $0.projet.name + " (dans la corbeille)" } ?? "affaire supprimée"
    }

    /// Texte de la confirmation avant la suppression définitive d'un calcul : titre, affaire, sort des notes émises.
    func resumeSuppressionCalcul(_ id: UUID) -> String? {
        guard let r = corbeilleCalculs.first(where: { $0.id == id }) else { return nil }
        return "« \(r.calcul.title) » (\(affaireDuCalculRetire(r))) et son historique seront effacés définitivement."
            + Store.phraseNotesEmises(r.calcul.emissions?.count ?? 0) + " Cette action ne peut pas être annulée."
    }

    /// Efface définitivement un calcul de la corbeille (après confirmation). Ses PDF émis restent sur le disque.
    func supprimerCalculDefinitivement(_ id: UUID) { corbeilleCalculs.removeAll { $0.id == id } }

    /// Efface définitivement une affaire de la corbeille (après confirmation de l'utilisateur).
    func supprimerDefinitivement(_ id: UUID) { corbeille.removeAll { $0.id == id } }

    // MARK: Corbeille des plans (issue 69)

    /// Retire un plan de la liste sans rien effacer : il va dans la corbeille, entier (fil et lien d'affaire compris).
    func mettrePlanALaCorbeille(_ id: UUID) {
        guard let s = schemas.first(where: { $0.id == id }) else { return }
        enUneEcriture {   // une seule écriture : jamais le plan à deux endroits, ni nulle part
            corbeillePlans.append(PlanSupprime(plan: s, retireLe: Date()))
            schemas.removeAll { $0.id == id }
        }
    }

    /// Remet le plan dans la liste, tel qu'il était (même identifiant, même affaire).
    func restaurerPlan(_ id: UUID) {
        guard let s = corbeillePlans.first(where: { $0.id == id })?.plan else { return }
        enUneEcriture {
            if !schemas.contains(where: { $0.id == id }) { schemas.append(s) }
            corbeillePlans.removeAll { $0.id == id }
        }
    }

    /// Texte de la confirmation avant la suppression définitive d'un plan : son nom et son affaire.
    func resumeSuppressionPlan(_ id: UUID) -> String? {
        guard let s = corbeillePlans.first(where: { $0.id == id })?.plan else { return nil }
        return "Le plan « \(s.name) » (\(libelleAffaire(s.affaire))) sera effacé définitivement. Cette action ne peut pas être annulée."
    }

    /// Efface définitivement un plan de la corbeille (après confirmation de l'utilisateur).
    func supprimerPlanDefinitivement(_ id: UUID) { corbeillePlans.removeAll { $0.id == id } }

    // MARK: Corbeille des plans électriques (issue 69)

    /// Retire un plan électrique de la liste sans rien effacer : il va dans la corbeille, entier.
    func mettrePlanElecALaCorbeille(_ id: UUID) {
        guard let p = plansElec.first(where: { $0.id == id }) else { return }
        enUneEcriture {   // une seule écriture : jamais le plan à deux endroits, ni nulle part
            corbeillePlansElec.append(PlanElecSupprime(plan: p, retireLe: Date()))
            plansElec.removeAll { $0.id == id }
        }
    }

    /// Remet le plan électrique dans la liste (même identifiant, même entrée). Si un plan de même nom et de même vue a été
    /// enregistré entre-temps, le restauré prend « (restauré) » : l'enregistrement suivant ne doit écraser ni l'un ni l'autre.
    func restaurerPlanElec(_ id: UUID) {
        guard var p = corbeillePlansElec.first(where: { $0.id == id })?.plan else { return }
        let pris = { (nom: String) in self.plansElec.contains { $0.vue == p.vue && $0.nom == nom } }
        if pris(p.nom) {
            let base = p.nom + " (restauré)"; var nom = base; var n = 2
            while pris(nom) { nom = "\(base) \(n)"; n += 1 }
            p.nom = nom
        }
        enUneEcriture {
            if !plansElec.contains(where: { $0.id == id }) { plansElec.append(p) }
            corbeillePlansElec.removeAll { $0.id == id }
        }
    }

    /// Enregistre un plan électrique et rend son identifiant. `ouvert` : le plan rouvert dans cette vue et le nom que le cœur
    /// lui donnait à l'ouverture ; tant que le cœur donne ce nom, c'est ce plan qui est mis à jour (même identifiant, son nom
    /// gardé, « (restauré) » compris) : un plan homonyme n'est jamais écrasé. Sinon : le plan de même vue et même nom, ou un nouveau.
    @discardableResult
    func enregistrerPlanElec(nom: String, vue: String, entree: String, ouvert: PlanElecOuvert? = nil) -> UUID {
        let k = ouvert.flatMap { o in o.nomCoeur == nom ? plansElec.firstIndex { $0.id == o.id && $0.vue == vue } : nil }
            ?? plansElec.firstIndex { $0.vue == vue && $0.nom == nom }
        guard let k else {
            let p = PlanElecSauve(nom: nom, vue: vue, entree: entree)
            plansElec.append(p)
            return p.id
        }
        enUneEcriture { plansElec[k].entree = entree; plansElec[k].date = Date() }
        return plansElec[k].id
    }

    /// Texte de la confirmation avant la suppression définitive d'un plan électrique : son nom et sa vue.
    func resumeSuppressionPlanElec(_ id: UUID) -> String? {
        guard let p = corbeillePlansElec.first(where: { $0.id == id })?.plan else { return nil }
        return "Le plan électrique « \(p.nom) » (\(PlanElecSauve.libelle(vue: p.vue))) sera effacé définitivement. Cette action ne peut pas être annulée."
    }

    /// Efface définitivement un plan électrique de la corbeille (après confirmation de l'utilisateur).
    func supprimerPlanElecDefinitivement(_ id: UUID) { corbeillePlansElec.removeAll { $0.id == id } }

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

/// Un plan retiré, gardé entier dans la corbeille (issue 69).
struct PlanSupprime: Codable, Identifiable, Equatable {
    var plan: Schema
    var retireLe: Date
    var id: UUID { plan.id }
}

/// Plan électrique rouvert dans une vue : son identifiant et le nom que le cœur lui donnait à l'ouverture.
struct PlanElecOuvert: Equatable {
    var id: UUID
    var nomCoeur: String
}

/// Un calcul retiré, gardé entier (historique d'émissions compris) avec l'identifiant de son affaire (issue 78).
struct CalculSupprime: Codable, Identifiable, Equatable {
    var calcul: SavedCalc
    var projet: UUID
    var retireLe: Date
    var id: UUID { calcul.id }
}

/// Un plan électrique retiré, gardé entier dans la corbeille (issue 69).
struct PlanElecSupprime: Codable, Identifiable, Equatable {
    var plan: PlanElecSauve
    var retireLe: Date
    var id: UUID { plan.id }
}

/// Une affaire retirée, gardée entière dans la corbeille.
struct ProjetSupprime: Codable, Identifiable, Equatable {
    var projet: Project
    var retireLe: Date
    var id: UUID { projet.id }
}

/// Un élément du fichier de données que l'app n'a pas su lire : gardé tel quel et réécrit à l'identique.
struct DonneeIllisible: Codable, Equatable {
    /// Clé du fichier (projects, schemas, plansElec, company…).
    var collection: String
    /// Position dans la liste ; -1 pour un champ entier.
    var position: Int
    /// JSON d'origine, à l'identique.
    var json: String
    var erreur: String
}

/// Problème de données à montrer dans la fenêtre principale.
struct AlerteDonnees: Equatable {
    enum Genre { case recuperation, illisible, ecriture }
    var genre: Genre
    var message: String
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

    /// Nom de la vue, tel qu'affiché (corbeille, confirmation).
    static func libelle(vue: String) -> String {
        switch vue { case "cablage": "câblage"; case "tableau": "tableau réalisé"; default: "unifilaire" }
    }
}
