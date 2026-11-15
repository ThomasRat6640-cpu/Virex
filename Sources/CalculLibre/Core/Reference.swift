import Foundation

/// `CalculLibre --reference <fichier.json>` : écrit, pour chaque calculateur, ses métadonnées et les résultats
/// de plusieurs jeux d'entrées (défauts, chaque choix, chaque case inversée, nombres ×0,8 et ×1,3).
/// Ce fichier sert de référence aux tests du cœur C# (core.tests).
enum Reference {
    static func value(_ v: Value) -> [String: Any] {
        switch v { case .number(let d): return ["n": d]; case .text(let s): return ["s": s]; case .bool(let b): return ["b": b] }
    }
    static func field(_ f: Field) -> [String: Any] {
        var d: [String: Any] = ["id": f.id, "label": f.label, "group": f.group, "default": value(f.defaultValue), "help": f.help as Any]
        switch f.kind {
        case .number(let u, let mn, let mx, let st): d["kind"] = "number"; d["unit"] = u; d["min"] = mn as Any; d["max"] = mx as Any; d["step"] = st as Any
        case .choice(let cs): d["kind"] = "choice"; d["choices"] = cs.map { ["id": $0.id, "label": $0.label] }
        case .toggle: d["kind"] = "toggle"
        case .text: d["kind"] = "text"
        }
        return d
    }
    static func result(_ r: CalcResult) -> [String: Any] {
        [
            "keyResults": r.keyResults.map { ["label": $0.label, "value": $0.value, "unit": $0.unit, "highlight": $0.highlight] },
            "checks": r.checks.map { ["label": $0.label, "computed": $0.computed, "limit": $0.limit, "status": $0.status.rawValue] },
            "steps": r.steps.map { ["label": $0.label, "formula": $0.formula, "substituted": $0.substituted, "result": $0.result] },
            "tables": r.tables.map { ["title": $0.title, "headers": $0.headers, "rows": $0.rows, "highlightRow": $0.highlightRow as Any] },
            "notes": r.notes,
            "charts": r.charts.map { c in ["title": c.title, "pressure": c.pressure, "comfort": c.comfort,
                                            "points": c.points.map { ["label": $0.label, "t": $0.t, "w": $0.w] },
                                            "segments": c.segments.map { ["from": $0.from, "to": $0.to, "label": $0.label, "dashed": $0.dashed] }] },
            "figures": r.figures.map { ["title": $0.title, "aspect": Double($0.aspect), "legend": $0.legend, "kind": $0.kind, "args": $0.args] },
            "error": r.error as Any,
        ]
    }

    /// Jeux d'entrées testés pour un calculateur.
    static func cas(_ c: any Calculator) -> [(String, [String: Value])] {
        let d = c.defaults
        var out: [(String, [String: Value])] = [("defaut", d)]
        for f in c.fields {
            switch f.kind {
            case .choice(let cs):
                for ch in cs where ch.id != f.defaultValue.text { var v = d; v[f.id] = .text(ch.id); out.append(("\(f.id)=\(ch.id)", v)) }
            case .toggle:
                var v = d; v[f.id] = .bool(!f.defaultValue.bool); out.append(("\(f.id)=\(!f.defaultValue.bool)", v))
            default: break
            }
        }
        for k in [0.8, 1.3] {
            var v = d
            for f in c.fields { if case .number = f.kind { v[f.id] = .number(f.defaultValue.number * k) } }
            out.append(("nombres×\(k)", v))
        }
        return out
    }

    static func runIfRequested() {
        let args = CommandLine.arguments
        guard let k = args.firstIndex(of: "--reference"), k + 1 < args.count else { return }
        var calcs: [[String: Any]] = []
        for c in Catalog.all {
            let cases = cas(c).map { (nom, vals) -> [String: Any] in
                let inp = Inputs(values: vals, fields: c.fields)
                return ["name": nom, "values": vals.mapValues(value),
                        "visible": c.fields.filter { c.isVisible($0, inp) }.map(\.id),
                        "result": result(c.compute(inp))]
            }
            calcs.append(["id": c.id, "title": c.title, "category": c.category.id, "summary": c.summary,
                          "references": c.references, "limits": c.limits, "collapsedGroups": c.collapsedGroups,
                          "fields": c.fields.map(field), "cases": cases])
        }
        let data = try! JSONSerialization.data(withJSONObject: ["calculators": calcs], options: [.prettyPrinted, .sortedKeys])
        try! data.write(to: URL(fileURLWithPath: args[k + 1]))
        print("Référence : \(calcs.count) calculateurs, \(calcs.reduce(0) { $0 + (($1["cases"] as? [Any])?.count ?? 0) }) cas → \(args[k + 1])")
        exit(0)
    }
}
