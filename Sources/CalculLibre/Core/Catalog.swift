import Foundation

enum Catalog {
    static let all: [any Calculator] =
        ChauffageModules.all + SolaireModules.all + VentilationModules.all + FroidModules.all + GazModules.all + PlomberieModules.all +
        CoreCatalog.module("electricite") + EclairageModules.all + BetonModules.all + AcierBoisModules.all +
        MecaniqueModules.all + EscaliersModules.all + IsolationModules.all + AcoustiqueModules.all +
        RenovationModules.all + DonneesModules.all

    static func calculator(_ id: String) -> (any Calculator)? { all.first { $0.id == id } }
    static func inCategory(_ c: Category) -> [any Calculator] { all.filter { $0.category.id == c.id } }
}
