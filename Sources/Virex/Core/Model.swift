import Foundation

// MARK: - Champs de saisie

/// Type d'un champ de saisie d'un calculateur.
enum FieldKind: Codable, Hashable {
    /// Valeur numérique avec unité, bornes optionnelles.
    case number(unit: String, min: Double? = nil, max: Double? = nil, step: Double? = nil)
    /// Liste de choix (identifiant interne → libellé affiché).
    case choice([Choice])
    /// Case à cocher.
    case toggle
    /// Texte libre.
    case text
}

struct Choice: Codable, Hashable, Identifiable {
    var id: String
    var label: String
    init(_ id: String, _ label: String) { self.id = id; self.label = label }
}

struct Field: Identifiable, Hashable {
    let id: String
    let label: String
    let kind: FieldKind
    let defaultValue: Value
    var help: String? = nil
    /// Regroupement visuel dans le formulaire (« Géométrie », « Charges »…).
    var group: String = "Données"

    static func number(_ id: String, _ label: String, unit: String, _ def: Double,
                       min: Double? = nil, max: Double? = nil, step: Double? = nil,
                       group: String = "Données", help: String? = nil) -> Field {
        Field(id: id, label: label, kind: .number(unit: unit, min: min, max: max, step: step),
              defaultValue: .number(def), help: help, group: group)
    }
    static func choice(_ id: String, _ label: String, _ choices: [Choice], _ def: String,
                       group: String = "Données", help: String? = nil) -> Field {
        Field(id: id, label: label, kind: .choice(choices), defaultValue: .text(def), help: help, group: group)
    }
    static func toggle(_ id: String, _ label: String, _ def: Bool,
                       group: String = "Données", help: String? = nil) -> Field {
        Field(id: id, label: label, kind: .toggle, defaultValue: .bool(def), help: help, group: group)
    }
    static func text(_ id: String, _ label: String, _ def: String,
                     group: String = "Données", help: String? = nil) -> Field {
        Field(id: id, label: label, kind: .text, defaultValue: .text(def), help: help, group: group)
    }
}

enum Value: Codable, Hashable {
    case number(Double)
    case text(String)
    case bool(Bool)

    var number: Double {
        switch self {
        case .number(let d): return d
        case .text(let s): return Double(s.replacingOccurrences(of: ",", with: ".")) ?? 0
        case .bool(let b): return b ? 1 : 0
        }
    }
    var text: String {
        switch self {
        case .number(let d): return Fmt.n(d)
        case .text(let s): return s
        case .bool(let b): return b ? "oui" : "non"
        }
    }
    var bool: Bool {
        switch self {
        case .bool(let b): return b
        case .number(let d): return d != 0
        case .text(let s): return s == "true" || s == "oui"
        }
    }
}

/// Valeurs saisies, accessibles par identifiant de champ.
struct Inputs {
    var values: [String: Value]
    let fields: [Field]

    func num(_ id: String) -> Double { (values[id] ?? field(id)?.defaultValue ?? .number(0)).number }
    func str(_ id: String) -> String { (values[id] ?? field(id)?.defaultValue ?? .text("")).text }
    func bool(_ id: String) -> Bool { (values[id] ?? field(id)?.defaultValue ?? .bool(false)).bool }
    func field(_ id: String) -> Field? { fields.first { $0.id == id } }

    /// Libellé du choix sélectionné (pour la note de calcul).
    func choiceLabel(_ id: String) -> String {
        guard let f = field(id), case .choice(let cs) = f.kind else { return str(id) }
        return cs.first { $0.id == str(id) }?.label ?? str(id)
    }
}

// MARK: - Résultats

enum Status: String, Codable {
    case ok, warning, fail, info
    var label: String {
        switch self {
        case .ok: return "Conforme"
        case .warning: return "À vérifier"
        case .fail: return "Non conforme"
        case .info: return "Info"
        }
    }
}

/// Résultat principal mis en avant.
struct KeyResult: Hashable {
    var label: String
    var value: String
    var unit: String = ""
    var highlight: Bool = false
}

/// Vérification : valeur calculée comparée à une limite.
struct Check: Hashable {
    var label: String
    var computed: String
    var limit: String
    var status: Status
}

/// Étape de justification : formule littérale puis valeurs substituées.
struct Step: Hashable {
    var label: String
    var formula: String
    var substituted: String = ""
    var result: String = ""
}

struct ResultTable: Hashable {
    var title: String
    var headers: [String]
    var rows: [[String]]
    /// Index de ligne à surligner (ligne retenue).
    var highlightRow: Int? = nil
}

struct CalcResult {
    var keyResults: [KeyResult] = []
    var checks: [Check] = []
    var steps: [Step] = []
    var tables: [ResultTable] = []
    var notes: [String] = []
    /// Diagrammes de l'air humide (Carrier) affichés et imprimés.
    var charts: [PsychroChart] = []
    /// Schémas (plans, coupes, schémas statiques) affichés et imprimés.
    var figures: [Figure] = []
    var error: String? = nil

    var globalStatus: Status {
        if error != nil { return .fail }
        if checks.contains(where: { $0.status == .fail }) { return .fail }
        if checks.contains(where: { $0.status == .warning }) { return .warning }
        if checks.isEmpty { return .info }
        return .ok
    }

    static func failure(_ msg: String) -> CalcResult { var r = CalcResult(); r.error = msg; return r }
}

// MARK: - Calculateur

struct Category: Hashable, Identifiable {
    let id: String
    let name: String
    let symbol: String   // SF Symbol
    let pole: String
}

protocol Calculator {
    var id: String { get }
    var title: String { get }
    var category: Category { get }
    var summary: String { get }
    /// Normes de référence citées dans la note.
    var references: [String] { get }
    /// Limites de validité affichées et imprimées.
    var limits: [String] { get }
    var fields: [Field] { get }
    func compute(_ i: Inputs) -> CalcResult
    /// Champ utile pour la saisie en cours ? Un champ masqué n'est ni affiché ni imprimé.
    func isVisible(_ field: Field, _ i: Inputs) -> Bool
    /// Groupes de champs repliés à l'ouverture.
    var collapsedGroups: [String] { get }
}

extension Calculator {
    var limits: [String] { [] }
    func isVisible(_ field: Field, _ i: Inputs) -> Bool { true }
    var collapsedGroups: [String] { [] }
    var defaults: [String: Value] { Dictionary(uniqueKeysWithValues: fields.map { ($0.id, $0.defaultValue) }) }
}

// MARK: - Formatage

enum Fmt {
    private static let fr: Locale = Locale(identifier: "fr_FR")

    /// Nombre au format français avec un nombre de décimales choisi (par défaut adaptatif).
    static func n(_ v: Double, _ decimals: Int? = nil) -> String {
        guard v.isFinite else { return "-" }
        let d: Int
        if let decimals { d = decimals } else {
            let a = abs(v)
            d = a == 0 ? 0 : a >= 100 ? 1 : a >= 10 ? 2 : a >= 1 ? 2 : 3
        }
        let f = NumberFormatter()
        f.locale = fr
        f.numberStyle = .decimal
        f.minimumFractionDigits = 0
        f.maximumFractionDigits = d
        f.usesGroupingSeparator = abs(v) >= 10000
        return f.string(from: NSNumber(value: v)) ?? "\(v)"
    }
    /// Nombre + unité.
    static func u(_ v: Double, _ unit: String, _ decimals: Int? = nil) -> String {
        unit.isEmpty ? n(v, decimals) : "\(n(v, decimals)) \(unit)"
    }
    static func pct(_ v: Double, _ decimals: Int = 1) -> String { "\(n(v, decimals)) %" }
}

/// Raccourci de vérification « calculé ≤ limite ».
func checkLE(_ label: String, _ v: Double, _ limit: Double, unit: String = "", decimals: Int? = nil,
             warnAbove ratio: Double? = nil) -> Check {
    let st: Status = v <= limit ? ((ratio != nil && v > limit * ratio!) ? .warning : .ok) : .fail
    return Check(label: label, computed: Fmt.u(v, unit, decimals), limit: "≤ " + Fmt.u(limit, unit, decimals), status: st)
}

/// Raccourci de vérification « calculé ≥ limite ».
func checkGE(_ label: String, _ v: Double, _ limit: Double, unit: String = "", decimals: Int? = nil) -> Check {
    Check(label: label, computed: Fmt.u(v, unit, decimals), limit: "≥ " + Fmt.u(limit, unit, decimals),
          status: v >= limit ? .ok : .fail)
}

/// Auteurs de l'application.
enum Credits {
    static let authors = "Thomas RAT, Enzo DEMAILLY et Ethan DILLY"
    static let school = "Étudiants en Licence Pro TEFER"
    static let line = "Application créée par \(authors), \(school.prefix(1).lowercased() + school.dropFirst())"
}
