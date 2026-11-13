import Foundation

/// `CalculLibre --selftest <dossier>` : calcule chaque module avec ses valeurs par défaut,
/// écrit une note PDF par module et affiche un résumé. Code retour 1 si un module plante ou renvoie une erreur.
enum SelfTest {
    @MainActor static func runIfRequested() {
        let args = CommandLine.arguments
        guard let k = args.firstIndex(of: "--selftest") else { return }
        let dir = URL(fileURLWithPath: k + 1 < args.count ? args[k + 1] : NSTemporaryDirectory() + "calcullibre-test")
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        let filter = k + 2 < args.count ? args[k + 2] : nil
        var failures = 0
        var ids = Set<String>()
        for c in Catalog.all where filter == nil || c.id.hasPrefix(filter!) {
            if !ids.insert(c.id).inserted { print("DOUBLON id \(c.id)"); failures += 1 }
            let inp = Inputs(values: c.defaults, fields: c.fields)
            let r = c.compute(inp)
            let main = r.keyResults.first.map { "\($0.label) = \($0.value) \($0.unit)" } ?? "-"
            print("[\(r.error == nil ? r.globalStatus.label : "ERREUR")] \(c.id) — \(main)\(r.error.map { " — " + $0 } ?? "")")
            for kr in r.keyResults.dropFirst() { print("      \(kr.label) = \(kr.value) \(kr.unit)") }
            if r.error != nil { failures += 1 }
            let pdf = NotePDF.data(calculator: c, inputs: inp, result: r,
                                   ctx: .init(company: Company(name: "Entreprise Test", trade: "CVC · 69", author: "T. Test"),
                                              affaire: "Maison T4", indice: "A", objet: c.title, comment: ""))
            try? pdf.write(to: dir.appendingPathComponent(c.id + ".pdf"))
        }
        print("\(Catalog.all.count) calculateurs, \(failures) en échec. PDF dans \(dir.path)")
        exit(failures == 0 ? 0 : 1)
    }
}
