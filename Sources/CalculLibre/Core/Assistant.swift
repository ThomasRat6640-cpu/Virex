import Foundation

/// Assistant local : comprend une demande écrite en français et propose des actions.
/// Fonctionne sans connexion : mots-clés, synonymes et tolérance aux fautes de frappe.
enum Assistant {
    enum Action: Hashable {
        case open(String)
        case newProject(ProjectKind?)
        case category(String)
        case profile
        case schema(String)
        case schemas
    }

    struct Suggestion: Hashable, Identifiable {
        var id: String { title }
        let title: String
        let detail: String
        let symbol: String
        let categoryID: String
        let action: Action
    }

    /// Exemples affichés sous la barre.
    static let examples: [(text: String, symbol: String)] = [
        ("Dimensionner une chambre froide", "snowflake"),
        ("Tracer l'évolution de l'air sur le diagramme de l'air humide", "chart.xyaxis.line"),
("Créer un projet", "folder.badge.plus"),
        ("Dessine le schéma : chaudière gaz, 2 circuits radiateurs, ballon ECS", "point.3.connected.trianglepath.dotted"),
        ("Section de câble pour 32 A", "bolt"),
        ("Vase d'expansion", "flame"),
    ]

    /// Intentions reconnues : mots déclencheurs → calculateurs.
    private static let intents: [(keys: [String], ids: [String])] = [
        (["chambre froide", "chambre frigo", "frigorifique", "congel", "froid positif", "froid negatif", "bilan frigo"],
         ["froid.chambre-detail", "froid.chambre-rapide", "vent.chambre-froide"]),
        (["air humide", "diagramme", "psychro", "carrier", "mollier", "evolution de l air", "traitement d air", "humidification", "melange d air"],
         ["vent.evolutions-air", "vent.air-humide", "vent.batterie-froide"]),
        (["batterie froide", "deshumidif", "adp", "bypass"], ["vent.batterie-froide"]),
        (["batterie chaude"], ["vent.batterie-chaude"]),
        (["clim", "climatisation", "rafraich"], ["vent.climatisation", "vent.batterie-froide"]),
        (["rosee", "condensation"], ["don.point-rosee", "iso.condensation-glaser"]),
        (["cable", "section", "fil electrique"], ["elec.section-cable", "elec.longueur-max", "elec.section-industrie"]),
        (["chute de tension"], ["elec.chute-tension"]),
        (["court circuit", "icc"], ["elec.icc"]),
        (["moteur"], ["elec.moteur"]),
        (["tableau electrique", "differentiel"], ["elec.tableau", "elec.selectivite-ddr"]),
        (["vase", "expansion"], ["chauf.vase-expansion"]),
        (["deperdition", "puissance chauffage", "chauffer une piece"], ["chauf.puissance-piece", "chauf.deperditions-parois"]),
        (["radiateur"], ["chauf.radiateur", "chauf.debit"]),
        (["pompe a chaleur", "pac"], ["chauf.pac"]),
        (["isolation", "isolant", "mur", "paroi", "valeur u", "resistance thermique"], ["iso.paroi-r-u", "iso.condensation-glaser"]),
        (["vmc", "ventilation"], ["vent.vmc-logement", "vent.conduit", "vent.debit-air"]),
        (["gaine", "conduit"], ["vent.conduit"]),
        (["piscine"], ["vent.piscine"]),
        (["escalier", "marche", "blondel"], ["esc.droit", "esc.quart-tournant", "esc.helicoidal"]),
        (["poutre", "ipe", "hea", "acier"], ["ab.poutre-acier"]),
        (["bois", "panne", "chevron", "solive"], ["ab.panne-chevron", "ab.solivage", "ab.flexion-bois"]),
        (["terrasse"], ["ab.terrasse-bois"]),
        (["beton", "ferraillage", "dalle", "semelle"], ["beton.poutre-flexion", "beton.dalle", "beton.semelle"]),
        (["eclairage", "lumiere", "luminaire", "lux"], ["ecl.interieur"]),
        (["solaire", "photovolt", "panneau"], ["ecl.photovoltaique", "elec.batterie-solaire"]),
        (["eau chaude", "ecs", "ballon"], ["plomb.production-ecs", "plomb.bouclage-ecs"]),
        (["evacuation", "eaux usees", "pluvial", "gouttiere"], ["plomb.evacuation-eu", "plomb.eaux-pluviales"]),
        (["gaz"], ["gaz.tuyauterie", "gaz.conversion-gpl"]),
        (["pmr", "rampe", "handicap"], ["esc.rampe-pmr"]),
    ]

    static func norm(_ s: String) -> String {
        s.folding(options: [.diacriticInsensitive, .caseInsensitive], locale: Locale(identifier: "fr_FR"))
            .replacingOccurrences(of: "'", with: " ").replacingOccurrences(of: "’", with: " ").replacingOccurrences(of: "-", with: " ")
    }

    /// Distance d'édition bornée (tolérance aux fautes de frappe).
    private static func close(_ a: Substring, _ b: Substring) -> Bool {
        if a == b { return true }
        guard a.count >= 4, b.count >= 4, abs(a.count - b.count) <= 2 else { return false }
        let x = Array(a), y = Array(b)
        var prev = Array(0...y.count)
        for i in 1...x.count {
            var cur = [i] + Array(repeating: 0, count: y.count)
            for j in 1...y.count { cur[j] = min(prev[j] + 1, cur[j - 1] + 1, prev[j - 1] + (x[i - 1] == y[j - 1] ? 0 : 1)) }
            prev = cur
        }
        return prev[y.count] <= (a.count >= 7 ? 2 : 1)
    }

    /// La phrase contient-elle la clé (mot à mot, avec tolérance) ?
    private static func contains(_ q: [Substring], _ key: String) -> Bool {
        let k = norm(key).split(separator: " ")
        guard !k.isEmpty, q.count >= k.count else { return false }
        for start in 0...(q.count - k.count) {
            if zip(q[start..<start + k.count], k).allSatisfy({ $0.hasPrefix($1) || close($0, $1) }) { return true }
        }
        return false
    }

    static func suggestions(for query: String) -> [Suggestion] {
        let q = norm(query).split(separator: " ")
        guard !q.isEmpty else { return [] }
        var out: [Suggestion] = []
        func add(_ s: Suggestion) { if !out.contains(where: { $0.action == s.action }) { out.append(s) } }

        // Schéma P&ID
        if q.contains(where: { close($0, "schema") || $0.hasPrefix("p&id") || $0 == "pid" || $0.hasPrefix("dessin") || $0.hasPrefix("synoptique") }) {
            let desc = query.replacingOccurrences(of: "dessine le schéma", with: "", options: .caseInsensitive).trimmingCharacters(in: CharacterSet(charactersIn: " :"))
            add(Suggestion(title: "Dessiner le P&ID" + (desc.count > 3 ? " : " + desc : ""), detail: "L'assistant dessine le schéma complet, avec sécurité et régulation, puis calcule les tronçons",
                           symbol: "point.3.connected.trianglepath.dotted", categoryID: "", action: desc.count > 3 ? .schema(desc) : .schemas))
        }
        // Créer un projet
        if q.contains(where: { close($0, "projet") || close($0, "project") || $0.hasPrefix("affaire") || $0.hasPrefix("client") }) {
            let kind: ProjectKind? = contains(q, "particulier") || contains(q, "maison") ? .particulier
                : (contains(q, "commerc") || contains(q, "magasin") ? .commercial : (contains(q, "industri") || contains(q, "usine") ? .industriel : nil))
            add(Suggestion(title: "Créer un projet" + (kind.map { " — \($0.label.lowercased())" } ?? ""),
                           detail: "Client, site, responsable : tous vos calculs d'une affaire au même endroit",
                           symbol: "folder.badge.plus", categoryID: "", action: .newProject(kind)))
        }
        if contains(q, "profil") || contains(q, "mes infos") {
            add(Suggestion(title: "Modifier mon profil", detail: "Nom, fonction, entreprise", symbol: "person.crop.circle", categoryID: "", action: .profile))
        }
        // Intentions
        for it in intents where it.keys.contains(where: { contains(q, $0) }) {
            for id in it.ids { if let c = Catalog.calculator(id) { add(sugg(c)) } }
        }
        // Domaine nommé
        for c in Cat.all where contains(q, c.name.components(separatedBy: " ").first ?? c.name) && out.count < 3 {
            add(Suggestion(title: "Voir tous les calculs : \(c.name)", detail: "\(Catalog.inCategory(c).count) calculateurs", symbol: c.symbol, categoryID: c.id, action: .category(c.id)))
        }
        // Recherche plein texte
        let stop: Set<String> = ["un", "une", "le", "la", "les", "de", "des", "du", "d", "l", "sur", "pour", "en", "a", "au", "et", "je", "veux", "faire", "calculer", "dimensionner", "dimentionner", "tracer", "calcul"]
        let words = q.filter { !stop.contains(String($0)) && $0.count > 1 }
        let intentHit = out.contains { if case .open = $0.action { return true } else { return false } }
        if !words.isEmpty && !intentHit {
            let scored = Catalog.all.map { c -> (Int, any Calculator) in
                let hay = norm(c.title + " " + c.summary + " " + c.category.name).split(separator: " ")
                let title = norm(c.title).split(separator: " ")
                let s = words.reduce(0) { acc, w in
                    acc + (title.contains { $0.hasPrefix(w) || close($0, w) } ? 3 : (hay.contains { $0.hasPrefix(w) || close($0, w) } ? 1 : 0))
                }
                return (s, c)
            }.filter { $0.0 > 0 }.sorted { $0.0 > $1.0 }
            for (_, c) in scored.prefix(6) { add(sugg(c)) }
        }
        return Array(out.prefix(7))
    }

    private static func sugg(_ c: any Calculator) -> Suggestion {
        Suggestion(title: c.title, detail: c.summary, symbol: c.category.symbol, categoryID: c.category.id, action: .open(c.id))
    }
}
