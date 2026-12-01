import Foundation
import AppKit

// Moteur P&ID : tout est calculé par le cœur C# (core/Pid*.cs). Ici, seulement la conversion vers les types de l'interface.
// Règle d'or : un calcul ou un symbole se corrige dans core/, jamais ici.

enum PidJSON {
    static func encode(_ s: Schema) -> Any {
        let enc = JSONEncoder()
        guard let d = try? enc.encode(s), let o = try? JSONSerialization.jsonObject(with: d) else { return [:] }
        return o
    }
    static func decode(_ o: Any?) -> Schema? {
        guard let o, let d = try? JSONSerialization.data(withJSONObject: o) else { return nil }
        return try? JSONDecoder().decode(Schema.self, from: d)
    }
    static func call(_ op: String, _ s: Schema? = nil, _ extra: [String: Any] = [:]) -> Any? {
        var q: [String: Any] = ["op": op]
        if let s { q["schema"] = encode(s) }
        for (k, v) in extra { q[k] = v }
        return CoreBridge.callAny(q)
    }
}

// MARK: - Bibliothèque des symboles (fournie par le cœur)

struct SymbolDef {
    let nom, prefixe: String
    let famille: SymbolFamily
    let half: CGSize
    let ports: [CGPoint]
    let dpDefaut: Double
    let kvsDefaut: Double?
    let primitives: [Prim]
}

enum PidLibrary {
    static let defs: [String: SymbolDef] = {
        guard let r = PidJSON.call("pid.symbols") as? [String: Any], let ss = r["symbols"] as? [[String: Any]] else { return [:] }
        func pt(_ o: Any?) -> CGPoint { let a = o as? [Double] ?? [0, 0]; return CGPoint(x: a.first ?? 0, y: a.count > 1 ? a[1] : 0) }
        func prim(_ p: [String: Any]) -> Prim? {
            switch p["t"] as? String {
            case "line": return .line(pt(p["a"]), pt(p["b"]))
            case "dashed": return .dashed(pt(p["a"]), pt(p["b"]))
            case "poly": return .poly(((p["pts"] as? [Any]) ?? []).map(pt), closed: p["closed"] as? Bool ?? false, filled: p["filled"] as? Bool ?? false)
            case "circle": return .circle(pt(p["c"]), CGFloat(p["r"] as? Double ?? 0), filled: p["filled"] as? Bool ?? false)
            case "arc": return .arc(pt(p["c"]), CGFloat(p["r"] as? Double ?? 0), CGFloat(p["a0"] as? Double ?? 0), CGFloat(p["a1"] as? Double ?? 0))
            case "text": return .text(p["s"] as? String ?? "", pt(p["at"]), CGFloat(p["size"] as? Double ?? 7))
            default: return nil
            }
        }
        var out: [String: SymbolDef] = [:]
        for s in ss {
            let h = s["half"] as? [Double] ?? [10, 10]
            out[s["kind"] as? String ?? ""] = SymbolDef(nom: s["nom"] as? String ?? "", prefixe: s["prefixe"] as? String ?? "",
                famille: SymbolFamily(rawValue: s["famille"] as? String ?? "") ?? .raccord, half: CGSize(width: h[0], height: h[1]),
                ports: ((s["ports"] as? [Any]) ?? []).map(pt), dpDefaut: s["dpDefaut"] as? Double ?? 0, kvsDefaut: s["kvsDefaut"] as? Double,
                primitives: ((s["primitives"] as? [[String: Any]]) ?? []).compactMap(prim))
        }
        return out
    }()
    static func def(_ k: SymbolKind) -> SymbolDef {
        defs[k.rawValue] ?? SymbolDef(nom: k.rawValue, prefixe: "X", famille: .raccord, half: CGSize(width: 10, height: 10), ports: [.zero], dpDefaut: 0, kvsDefaut: nil, primitives: [])
    }
}

extension SymbolKind {
    var nom: String { PidLibrary.def(self).nom }
    var prefixe: String { PidLibrary.def(self).prefixe }
    var famille: SymbolFamily { PidLibrary.def(self).famille }
    var half: CGSize { PidLibrary.def(self).half }
    var ports: [CGPoint] { PidLibrary.def(self).ports }
    var dpDefaut: Double { PidLibrary.def(self).dpDefaut }
    var kvsDefaut: Double? { PidLibrary.def(self).kvsDefaut }
    var primitives: [Prim] { PidLibrary.def(self).primitives }
}

// MARK: - Tubes et fluides (listes du cœur)

struct TubeDN { let nom: String; let di: Double }

enum Tubes {
    private static let data = PidJSON.call("pid.data") as? [String: Any] ?? [:]
    static let materiaux: [(id: String, nom: String, rugosite: Double)] = ((data["materiaux"] as? [[String: Any]]) ?? []).map {
        ($0["id"] as? String ?? "", $0["nom"] as? String ?? "", $0["rugosite"] as? Double ?? 0)
    }
    static let liste: [String: [TubeDN]] = ((data["tubes"] as? [String: [[String: Any]]]) ?? [:]).mapValues { $0.map { TubeDN(nom: $0["nom"] as? String ?? "", di: $0["di"] as? Double ?? 0) } }
    fileprivate static var fluides: [String: Any] { data }
}

enum Fluides {
    static let hydrauliques: [(id: String, nom: String)] = ((Tubes.fluides["hydrauliques"] as? [[String: Any]]) ?? []).map { ($0["id"] as? String ?? "", $0["nom"] as? String ?? "") }
    static let frigorigenes: [(id: String, nom: String)] = ((Tubes.fluides["frigorigenes"] as? [[String: Any]]) ?? []).map { ($0["id"] as? String ?? "", $0["nom"] as? String ?? "") }
}

// MARK: - Résultats

struct PipeResult {
    var debit = 0.0, masse = 0.0, vitesse = 0.0, reynolds = 0.0, r = 0.0, dpLin = 0.0, zeta = 0.0, dpSing = 0.0, dpEquip = 0.0, puissance = 0.0
    var vMin = 0.0, vMax = 0.0
    var sens: Bool? = nil
    var dpTuyau: Double { dpLin + dpSing }
    var dpTotal: Double { dpLin + dpSing + dpEquip }
    var ok: Bool { debit <= 0 || (vitesse >= vMin && vitesse <= vMax) }
}
struct TAResult { let item: SchemaItem; let debit: Double; let kvNecessaire: Double; let modele: String; let kvs: Double; let ouverture: Double; let dpVanne: Double }
struct Chemin {
    let terminal: SchemaItem; let pompe: SchemaItem; let debit: Double; let pipes: [UUID]; let items: [UUID]
    var longueur = 0.0, coudes = 0, dpTuyaux = 0.0, dpOrganes = 0.0, ecart = 0.0
    var ta: SchemaItem? = nil
    var kvReglage: Double? = nil
    var dpTotal: Double { dpTuyaux + dpOrganes }
}
struct PompeResult { let pompe: SchemaItem; let debit: Double; let hmt: Double; let dp: Double; let indice: String }
struct SchemaResults {
    var pipes: [UUID: PipeResult] = [:]
    var equip: [(item: SchemaItem, debit: Double, dp: Double)] = []
    var chemins: [Chemin] = []
    var pompes: [PompeResult] = []
    var hmt = 0.0, dpIndice = 0.0, debitPompe = 0.0
    var ta: [TAResult] = []
    var alertes: [String] = []
    var tables: [ResultTable] = []
}

enum SchemaCalc {
    static func compute(_ s: Schema) -> SchemaResults {
        var res = SchemaResults()
        guard let o = PidJSON.call("pid.compute", s) as? [String: Any], let r = o["results"] as? [String: Any] else {
            res.alertes = ["Cœur de calcul indisponible."]; return res
        }
        let items = Dictionary(s.items.map { ($0.id.uuidString, $0) }, uniquingKeysWith: { a, _ in a })
        func item(_ v: Any?) -> SchemaItem? { (v as? String).flatMap { items[$0] } }
        func d(_ o: [String: Any], _ k: String) -> Double { o[k] as? Double ?? 0 }
        for (k, v) in (r["pipes"] as? [String: [String: Any]]) ?? [:] {
            guard let id = UUID(uuidString: k) else { continue }
            res.pipes[id] = PipeResult(debit: d(v, "debit"), masse: d(v, "masse"), vitesse: d(v, "vitesse"), reynolds: d(v, "reynolds"), r: d(v, "r"),
                                       dpLin: d(v, "dpLin"), zeta: d(v, "zeta"), dpSing: d(v, "dpSing"), dpEquip: d(v, "dpEquip"), puissance: d(v, "puissance"),
                                       vMin: d(v, "vMin"), vMax: d(v, "vMax"), sens: v["sens"] as? Bool)
        }
        res.equip = ((r["equip"] as? [[String: Any]]) ?? []).compactMap { e in item(e["item"]).map { ($0, d(e, "debit"), d(e, "dp")) } }
        res.chemins = ((r["chemins"] as? [[String: Any]]) ?? []).compactMap { c in
            guard let t = item(c["terminal"]), let p = item(c["pompe"]) else { return nil }
            var ch = Chemin(terminal: t, pompe: p, debit: d(c, "debit"), pipes: ((c["pipes"] as? [String]) ?? []).compactMap(UUID.init(uuidString:)),
                            items: ((c["items"] as? [String]) ?? []).compactMap(UUID.init(uuidString:)))
            ch.longueur = d(c, "longueur"); ch.coudes = c["coudes"] as? Int ?? 0; ch.dpTuyaux = d(c, "dpTuyaux"); ch.dpOrganes = d(c, "dpOrganes")
            ch.ecart = d(c, "ecart"); ch.ta = item(c["ta"]); ch.kvReglage = c["kvReglage"] as? Double
            return ch
        }
        res.pompes = ((r["pompes"] as? [[String: Any]]) ?? []).compactMap { p in
            guard var it = item(p["pompe"]) else { return nil }
            it.label = p["label"] as? String ?? it.label
            return PompeResult(pompe: it, debit: d(p, "debit"), hmt: d(p, "hmt"), dp: d(p, "dp"), indice: p["indice"] as? String ?? "")
        }
        res.ta = ((r["ta"] as? [[String: Any]]) ?? []).compactMap { t in
            item(t["item"]).map { TAResult(item: $0, debit: d(t, "debit"), kvNecessaire: d(t, "kvNecessaire"), modele: t["modele"] as? String ?? "",
                                           kvs: d(t, "kvs"), ouverture: d(t, "ouverture"), dpVanne: d(t, "dpVanne")) }
        }
        res.hmt = d(r, "hmt"); res.dpIndice = d(r, "dpIndice"); res.debitPompe = d(r, "debitPompe")
        res.alertes = r["alertes"] as? [String] ?? []
        res.tables = ((o["tables"] as? [[String: Any]]) ?? []).map { ResultTable(title: $0["title"] as? String ?? "", headers: $0["headers"] as? [String] ?? [],
                                                                                   rows: $0["rows"] as? [[String]] ?? [], highlightRow: $0["highlightRow"] as? Int) }
        return res
    }
    static func tables(_ s: Schema, _ r: SchemaResults) -> [ResultTable] { r.tables }
}

// MARK: - Mini IA : description → schéma

enum SchemaGenerator {
    struct Comprehension { var lignes: [String] = []; var hypotheses: [String] = []; var questions: [String] = [] }
    private static func comp(_ o: Any?) -> Comprehension {
        let d = o as? [String: Any] ?? [:]
        return Comprehension(lignes: d["lignes"] as? [String] ?? [], hypotheses: d["hypotheses"] as? [String] ?? [], questions: d["questions"] as? [String] ?? [])
    }
    static func analyser(_ texte: String) -> Comprehension { comp(PidJSON.call("pid.analyse", nil, ["texte": texte])) }
    static func generer(_ texte: String, nom: String? = nil) -> (Schema, Comprehension) {
        var extra: [String: Any] = ["texte": texte]
        if let nom { extra["nom"] = nom }
        let r = PidJSON.call("pid.generate", nil, extra) as? [String: Any]
        return (PidJSON.decode(r?["schema"]) ?? Schema(name: nom ?? "Schéma"), comp(r?["comprehension"]))
    }
    /// Schéma composé pièce par pièce depuis une fiche (générateurs, découplage, circuits, ECS) : tracé fait par le cœur.
    static func composer(_ fiche: [String: Any], nom: String? = nil) -> (Schema, Comprehension) {
        var extra: [String: Any] = ["fiche": fiche]
        if let nom { extra["nom"] = nom }
        let r = PidJSON.call("pid.compose", nil, extra) as? [String: Any]
        return (PidJSON.decode(r?["schema"]) ?? Schema(name: nom ?? "Schéma"), comp(r?["comprehension"]))
    }
    /// Repères et étiquettes renumérotés et replacés par le cœur, après une modification à la main.
    static func replacer(_ s: inout Schema) {
        if let n = PidJSON.decode(PidJSON.call("pid.replacer", s)) { s.items = n.items; s.pipes = n.pipes; s.nomenclature = n.nomenclature }
    }
    static func autoDN(_ s: inout Schema) {
        if let n = PidJSON.decode(PidJSON.call("pid.autoDN", s)) { s.pipes = n.pipes }
    }
}

// MARK: - Vérificateur hydraulique (règles du cœur, core/Hydro)

enum Verificateur {
    struct Constat: Hashable { let regle, gravite, organe, message, source: String }
    /// Constats du cœur, bloquants d'abord : règle, gravité (bloquant, avertissement, conseil), organe, message, source.
    static func verifier(_ s: Schema) -> [Constat] {
        ((PidJSON.call("pid.verifier", s) as? [[String: Any]]) ?? []).map {
            Constat(regle: $0["regle"] as? String ?? "", gravite: $0["gravite"] as? String ?? "", organe: $0["organe"] as? String ?? "",
                    message: $0["message"] as? String ?? "", source: $0["source"] as? String ?? "")
        }
    }
}

// MARK: - Note de calcul du schéma

struct SchemaNote: Calculator {
    let schema: Schema
    var id: String { "schema." + schema.id.uuidString }
    var title: String { schema.name }
    var category: Category { schema.kind == .hydraulique ? Cat.chauffage : Cat.froid }
    private let note: [String: Any]
    init(schema: Schema) { self.schema = schema; note = PidJSON.call("pid.note", schema) as? [String: Any] ?? [:] }
    var summary: String { note["summary"] as? String ?? "" }
    /// Données d'entrée du schéma (libellé, valeur), fournies par le cœur.
    var hypotheses: [[String]] { note["hypotheses"] as? [[String]] ?? [] }
    var references: [String] { note["references"] as? [String] ?? [] }
    var limits: [String] { note["limits"] as? [String] ?? [] }
    var fields: [Field] { [] }
    func compute(_ i: Inputs) -> CalcResult { CoreJSON.result(note["result"] as? [String: Any] ?? [:]) }
}

// MARK: - Export DXF

enum DXFExport {
    static func data(_ s: Schema) -> Data { Data(((PidJSON.call("pid.dxf", s) as? String) ?? "").utf8) }
}
