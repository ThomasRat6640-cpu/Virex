import Foundation
import AppKit

/// Pont vers le cœur de calcul commun (C# .NET compilé en bibliothèque native `libCalculLibreCore.dylib`).
/// Règle d'or : un calcul se corrige dans `core/`, jamais ici.
enum CoreBridge {
    private typealias CallFn = @convention(c) (UnsafePointer<CChar>) -> UnsafeMutablePointer<CChar>?
    private typealias FreeFn = @convention(c) (UnsafeMutableRawPointer?) -> Void
    private static let fns: (CallFn, FreeFn)? = load()
    private static let lock = NSLock()

    /// Emplacements essayés : app (Contents/Frameworks).
    /// En développement (build debug) seulement : variable CALCULLIBRE_CORE, puis dossier core/out du dépôt.
    /// La version publiée ne charge que le cœur embarqué : pas de chemin du dépôt écrit dans le binaire,
    /// pas de bibliothèque de remplacement par variable d'environnement.
    static var candidates: [String] {
        var c: [String] = []
        if let fw = Bundle.main.privateFrameworksPath { c.append(fw + "/libCalculLibreCore.dylib") }
        #if DEBUG
        if let env = ProcessInfo.processInfo.environment["CALCULLIBRE_CORE"] { c.append(env) }
        let repo = URL(fileURLWithPath: #filePath).deletingLastPathComponent().deletingLastPathComponent()
            .deletingLastPathComponent().deletingLastPathComponent()
        c.append(repo.appendingPathComponent("core/out/libCalculLibreCore.dylib").path)
        #endif
        return c
    }

    private static func load() -> (CallFn, FreeFn)? {
        for path in candidates where FileManager.default.fileExists(atPath: path) {
            guard let h = dlopen(path, RTLD_NOW), let c = dlsym(h, "cl_call"), let f = dlsym(h, "cl_free") else { continue }
            return (unsafeBitCast(c, to: CallFn.self), unsafeBitCast(f, to: FreeFn.self))
        }
        FileHandle.standardError.write("CalculLibre : cœur de calcul introuvable (\(candidates.joined(separator: ", ")))\n".data(using: .utf8)!)
        return nil
    }

    static var available: Bool { fns != nil }

    /// Requête JSON → réponse JSON (objet).
    static func call(_ request: [String: Any]) -> [String: Any]? { callAny(request) as? [String: Any] }

    /// Requête JSON → réponse JSON quelconque (objet, tableau, texte).
    static func callAny(_ request: [String: Any]) -> Any? { appel(request, verrou: true) }

    /// Même chose sans attendre les autres appels : pour l'IA, dont une réponse peut prendre une minute
    /// (sinon tous les calculateurs resteraient bloqués pendant ce temps). Le cœur protège lui-même le moteur de l'IA.
    static func callSansVerrou(_ request: [String: Any]) -> Any? { appel(request, verrou: false) }

    private static func appel(_ request: [String: Any], verrou: Bool) -> Any? {
        guard let (callFn, freeFn) = fns,
              let data = try? JSONSerialization.data(withJSONObject: request),
              let s = String(data: data, encoding: .utf8) else { return nil }
        if verrou { lock.lock() }
        defer { if verrou { lock.unlock() } }
        guard let out = s.withCString({ callFn($0) }) else { return nil }
        defer { freeFn(out) }
        let txt = String(cString: out)
        guard let obj = try? JSONSerialization.jsonObject(with: Data(txt.utf8), options: .fragmentsAllowed) else { return nil }
        if let e = (obj as? [String: Any])?["exception"] as? String { FileHandle.standardError.write("Cœur : \(e)\n".data(using: .utf8)!); return nil }
        return obj
    }
}

// MARK: - Conversion JSON ⇄ modèle Swift

enum CoreJSON {
    static func value(_ v: Value) -> [String: Any] {
        switch v { case .number(let d): return ["n": d]; case .text(let s): return ["s": s]; case .bool(let b): return ["b": b] }
    }
    static func value(_ o: Any?) -> Value {
        guard let d = o as? [String: Any] else { return .number(0) }
        if let n = d["n"] as? Double { return .number(n) }
        if let s = d["s"] as? String { return .text(s) }
        if let b = d["b"] as? Bool { return .bool(b) }
        return .number(0)
    }
    static func opt(_ o: Any?) -> Double? { o as? Double }

    static func field(_ d: [String: Any]) -> Field {
        let kind: FieldKind
        switch d["kind"] as? String ?? "" {
        case "number": kind = .number(unit: d["unit"] as? String ?? "", min: opt(d["min"]), max: opt(d["max"]), step: opt(d["step"]))
        case "choice": kind = .choice(((d["choices"] as? [[String: Any]]) ?? []).map { Choice($0["id"] as? String ?? "", $0["label"] as? String ?? "") })
        case "toggle": kind = .toggle
        default: kind = .text
        }
        return Field(id: d["id"] as? String ?? "", label: d["label"] as? String ?? "", kind: kind, defaultValue: value(d["default"]),
                     help: d["help"] as? String, group: d["group"] as? String ?? "Données")
    }

    static func result(_ d: [String: Any]) -> CalcResult {
        var r = CalcResult()
        func arr(_ k: String) -> [[String: Any]] { d[k] as? [[String: Any]] ?? [] }
        r.keyResults = arr("keyResults").map { KeyResult(label: $0["label"] as? String ?? "", value: $0["value"] as? String ?? "", unit: $0["unit"] as? String ?? "", highlight: $0["highlight"] as? Bool ?? false) }
        r.checks = arr("checks").map { Check(label: $0["label"] as? String ?? "", computed: $0["computed"] as? String ?? "", limit: $0["limit"] as? String ?? "", status: Status(rawValue: $0["status"] as? String ?? "") ?? .info) }
        r.steps = arr("steps").map { Step(label: $0["label"] as? String ?? "", formula: $0["formula"] as? String ?? "", substituted: $0["substituted"] as? String ?? "", result: $0["result"] as? String ?? "") }
        r.tables = arr("tables").map { ResultTable(title: $0["title"] as? String ?? "", headers: $0["headers"] as? [String] ?? [], rows: $0["rows"] as? [[String]] ?? [], highlightRow: $0["highlightRow"] as? Int) }
        r.notes = d["notes"] as? [String] ?? []
        r.charts = arr("charts").map { c in
            PsychroChart(title: c["title"] as? String ?? "", points: ((c["points"] as? [[String: Any]]) ?? []).map { PsychroPoint($0["label"] as? String ?? "", t: $0["t"] as? Double ?? 0, w: $0["w"] as? Double ?? 0) },
                         segments: ((c["segments"] as? [[String: Any]]) ?? []).map { PsychroSegment(from: $0["from"] as? Int ?? 0, to: $0["to"] as? Int ?? 0, label: $0["label"] as? String ?? "", dashed: $0["dashed"] as? Bool ?? false) },
                         pressure: c["pressure"] as? Double ?? 101_325, comfort: c["comfort"] as? Bool ?? false)
        }
        r.figures = arr("figures").compactMap { Fig.fromSpec(kind: $0["kind"] as? String ?? "", args: $0["args"] as? [String: Any] ?? [:]) }
        r.error = d["error"] as? String
        return r
    }
}

// MARK: - Calculateur fourni par le cœur

struct CoreCalculator: Calculator {
    let id: String
    let module: String
    let title: String
    let category: Category
    let summary: String
    let references: [String]
    let limits: [String]
    let fields: [Field]
    let collapsedGroups: [String]

    init(_ d: [String: Any]) {
        id = d["id"] as? String ?? ""
        module = d["module"] as? String ?? ""
        title = d["title"] as? String ?? ""
        let cid = d["category"] as? String ?? ""
        category = Cat.all.first { $0.id == cid } ?? Cat.donnees
        summary = d["summary"] as? String ?? ""
        references = d["references"] as? [String] ?? []
        limits = d["limits"] as? [String] ?? []
        fields = ((d["fields"] as? [[String: Any]]) ?? []).map(CoreJSON.field)
        collapsedGroups = d["collapsedGroups"] as? [String] ?? []
    }

    /// Dernier calcul (résultat + champs visibles), pour ne pas recalculer à chaque champ.
    private static var cache: [String: (CalcResult, Set<String>)] = [:]
    private static let cacheLock = NSLock()

    private func run(_ i: Inputs) -> (CalcResult, Set<String>) {
        let vals = i.values.mapValues(CoreJSON.value)
        let key = id + ((try? JSONSerialization.data(withJSONObject: vals, options: .sortedKeys)).map { String(decoding: $0, as: UTF8.self) } ?? "")
        Self.cacheLock.lock()
        if let c = Self.cache[key] { Self.cacheLock.unlock(); return c }
        Self.cacheLock.unlock()
        guard let res = CoreBridge.call(["op": "compute", "id": id, "values": vals]),
              let r = res["result"] as? [String: Any] else { return (.failure("Cœur de calcul indisponible."), Set(fields.map(\.id))) }
        let out = (CoreJSON.result(r), Set(res["visible"] as? [String] ?? fields.map(\.id)))
        Self.cacheLock.lock(); if Self.cache.count > 200 { Self.cache.removeAll() }; Self.cache[key] = out; Self.cacheLock.unlock()
        return out
    }
    func compute(_ i: Inputs) -> CalcResult { run(i).0 }
    func isVisible(_ field: Field, _ i: Inputs) -> Bool { run(i).1.contains(field.id) }
}

enum CoreCatalog {
    static let all: [CoreCalculator] = {
        guard let r = CoreBridge.call(["op": "catalog"]), let cs = r["calculators"] as? [[String: Any]] else { return [] }
        return cs.map(CoreCalculator.init)
    }()
    static func module(_ m: String) -> [any Calculator] { all.filter { $0.module == m } }
}

// MARK: - Schémas décrits par le cœur → dessin

extension Fig {
    static func fromSpec(kind: String, args a: [String: Any]) -> Figure? {
        func d(_ k: String) -> Double { a[k] as? Double ?? 0 }
        func i(_ k: String) -> Int { a[k] as? Int ?? Int(d(k)) }
        func s(_ k: String) -> String { a[k] as? String ?? "" }
        func ds(_ k: String) -> [Double] { a[k] as? [Double] ?? [] }
        func ss(_ k: String) -> [String] { a[k] as? [String] ?? [] }
        func objs(_ k: String) -> [[String: Any]] { a[k] as? [[String: Any]] ?? [] }
        func side(_ o: Any?) -> Side? {
            guard let o = o as? [String: Any] else { return nil }
            return Side(name: o["name"] as? String ?? "", t: o["t"] as? Double ?? 0, q: o["q"] as? Double)
        }
        func section(_ o: Any?) -> Section? {
            guard let o = o as? [String: Any] else { return nil }
            func g(_ k: String) -> Double { o[k] as? Double ?? 0 }
            switch o["type"] as? String {
            case "i": return .i(name: o["name"] as? String ?? "", h: g("h"), b: g("b"), tw: g("tw"), tf: g("tf"))
            case "rect": return .rect(b: g("b"), h: g("h"), caption: o["caption"] as? String ?? "")
            case "rc": return .rc(b: g("b"), h: g("h"), cover: g("cover"), bars: o["bars"] as? Int ?? Int(g("bars")), phi: g("phi"), caption: o["caption"] as? String ?? "")
            default: return nil
            }
        }
        switch kind {
        case "coldRoomPlan":
            return coldRoomPlan(L: d("L"), l: d("l"), H: d("H"), ti: d("ti"), hri: d("hri"), sides: (a["sides"] as? [Any] ?? []).compactMap(side),
                                plafond: side(a["plafond"]), sol: side(a["sol"]), doorW: d("doorW"), doorH: d("doorH"))
        case "wallCompositions":
            return wallCompositions(objs("walls").map { w in
                Wall(name: w["name"] as? String ?? "", layers: ((w["layers"] as? [[String: Any]]) ?? []).map { ($0["name"] as? String ?? "", $0["e"] as? Double ?? 0) },
                     u: w["u"] as? Double ?? 0, note: w["note"] as? String ?? "")
            }, title: s("title"))
        case "wallProfile":
            return wallProfile(title: s("title"), layers: objs("layers").map { Layer(name: $0["name"] as? String ?? "", e: $0["e"] as? Double ?? 0, r: $0["r"] as? Double ?? 0) },
                               rsi: d("rsi"), rse: d("rse"), ti: d("ti"), te: d("te"), dewPoint: a["dewPoint"] as? Double)
        case "beam":
            return beam(title: s("title"), span: s("span"), load: s("load"), moment: s("moment"), shear: s("shear"), deflection: s("deflection"), section: section(a["section"]))
        case "section":
            return section(a["section"]).map { sectionFigure(title: s("title"), $0) }
        case "stairProfile": return stairProfile(n: i("n"), h: d("h"), g: d("g"), thickness: d("thickness"), infos: ss("infos"))
        case "gridPlan": return gridPlan(title: s("title"), a: d("a"), b: d("b"), nx: i("nx"), ny: i("ny"), itemLabel: s("itemLabel"))
        case "deckPlan": return deckPlan(lg: d("lg"), la: d("la"), nLamb: i("nLamb"), plotsPerLamb: i("plotsPerLamb"))
        case "glaser": return glaser(sd: ds("sd"), pv: ds("pv"), psat: ds("psat"), names: ss("names"))
        case "bars": return bars(title: s("title"), items: objs("items").map { ($0["label"] as? String ?? "", $0["value"] as? Double ?? 0) }, unit: s("unit"), decimals: i("decimals"))
        case "monthly": return monthly(title: s("title"), months: ss("months"), needs: ds("needs"), solar: ds("solar"))
        case "typicalDays":
            func days(_ k: String) -> [(g: Double, haut: Double, bas: Double)] { objs(k).map { ($0["g"] as? Double ?? 0, $0["haut"] as? Double ?? 0, $0["bas"] as? Double ?? 0) } }
            return typicalDays(winter: days("winter"), summer: days("summer"), consigne: d("consigne"))
        case "pid":
            guard let o = a["schema"], let data = try? JSONSerialization.data(withJSONObject: o),
                  let sch = try? JSONDecoder().decode(Schema.self, from: data) else { return nil }
            return SchemaRenderer.figure(sch, results: SchemaCalc.compute(sch).pipes, cartouche: a["plan"] as? Bool ?? false)
        case "solarSchema": return solarSchema(collectors: i("collectors"), tank: d("tank"), collective: a["collective"] as? Bool ?? false)
        default: return nil
        }
    }
}
