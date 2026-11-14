import Foundation

/// Tous les calculateurs viennent du cœur commun C# (core/). Règle d'or : un calcul se corrige dans core/, jamais ici.
enum Catalog {
    static let all: [any Calculator] = CoreCatalog.all

    static func calculator(_ id: String) -> (any Calculator)? { all.first { $0.id == id } }
    static func inCategory(_ c: Category) -> [any Calculator] { all.filter { $0.category.id == c.id } }
}
