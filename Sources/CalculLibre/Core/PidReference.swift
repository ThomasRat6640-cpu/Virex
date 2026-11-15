import Foundation

/// `CalculLibre --pid-reference <fichier.json>` : bibliothèque de symboles + schémas générés depuis plusieurs descriptions,
/// avec leurs calculs, tableaux, note et DXF. Référence des tests du moteur P&ID du cœur C#.
enum PidReference {
    static let textes = [
        "chaudière gaz 24 kW 70/50, maison sur 2 étages, séjour 2500 W, cuisine 1600 W, chambre 1 1200 W, chambre 2 1000 W, sdb 1500 W, bureau 1600 W, ballon ECS 200 L",
        "PAC air eau 12 kW 35/30, ballon tampon, plancher chauffant rez 6 kW, plancher étage 4 kW, ballon ECS 250 L",
        "groupe froid 60 kW eau glacée, CTA bureaux 30 kW, CTA atelier 25 kW",
        "chaudière gaz 20 kW, 4 radiateurs, ballon solaire 300 L, 4 m2 capteurs",
        "chambre froide R290 5 kW",
        "compresseur r410a 12 kw détente directe",
        "sous-station réseau de chaleur 80 kW, 3 circuits radiateurs, ballon ECS 500 L avec bouclage",
        "chaudière fioul 30 kW, bouteille de découplage, 6 radiateurs, 1 circuit plancher, vanne 3 voies",
        "chaudière granulés, trois radiateurs, ECS",
        "chaudière gaz 24 kW, 2 circuits radiateurs, 1 circuit plancher, ballon ECS solaire 4 m2",
        "ballon eau chaude sanitaire solaire 6.9 m2 collectif",
        "",
        "maison 15 kW, salon 2000 W et chambre 900 W, eau chaude 150 L",
        "géothermie 9 kW, deux planchers, ECS 200 L",
        "un chiller avec 4 ballon et une distribution a des batterie",
        "Chauffe-eau solaire 4 m2 avec ballon et appoint électrique",
        "chaudierre gaz 30 kW avec 3 radiatuers, un plancher chaufant et un balon ecs de 300 L",
    ]

    static func pt(_ p: CGPoint) -> [Double] { [Double(p.x), Double(p.y)] }
    static func prim(_ p: Prim) -> [String: Any] {
        switch p {
        case .line(let a, let b): return ["t": "line", "a": pt(a), "b": pt(b)]
        case .poly(let pts, let closed, let filled): return ["t": "poly", "pts": pts.map(pt), "closed": closed, "filled": filled]
        case .circle(let c, let r, let filled): return ["t": "circle", "c": pt(c), "r": Double(r), "filled": filled]
        case .arc(let c, let r, let a0, let a1): return ["t": "arc", "c": pt(c), "r": Double(r), "a0": Double(a0), "a1": Double(a1)]
        case .text(let s, let at, let size): return ["t": "text", "s": s, "at": pt(at), "size": Double(size)]
        case .dashed(let a, let b): return ["t": "dashed", "a": pt(a), "b": pt(b)]
        }
    }
    static func symbols() -> [[String: Any]] {
        SymbolKind.allCases.map { k in
            ["kind": k.rawValue, "nom": k.nom, "prefixe": k.prefixe, "famille": k.famille.rawValue,
             "half": [Double(k.half.width), Double(k.half.height)], "ports": k.ports.map(pt),
             "dpDefaut": k.dpDefaut, "kvsDefaut": k.kvsDefaut as Any, "primitives": k.primitives.map(prim)]
        }
    }
    static func roles() -> [[String: Any]] {
        PipeRole.allCases.map { r in
            let c = r.color.usingColorSpace(.deviceRGB) ?? r.color
            return ["id": "\(r)", "nom": r.rawValue, "dxfColor": r.dxfColor,
                    "rgb": [Double(c.redComponent), Double(c.greenComponent), Double(c.blueComponent)]]
        }
    }

    /// Schéma avec les liaisons repérées par index (les UUID sont aléatoires).
    static func schema(_ s: Schema) -> [String: Any] {
        let idx = Dictionary(uniqueKeysWithValues: s.items.enumerated().map { ($1.id, $0) })
        return ["name": s.name, "kind": s.kind.rawValue, "fluide": s.fluide, "temperature": s.temperature,
                "items": s.items.map { ["kind": $0.kind.rawValue, "x": $0.x, "y": $0.y, "rotation": $0.rotation, "label": $0.label, "dp": $0.dp,
                                        "kvs": $0.kvs as Any, "mirror": $0.mirror, "puissance": $0.puissance, "deltaT": $0.deltaT, "info": $0.info] },
                "pipes": s.pipes.map { ["from": idx[$0.from] ?? -1, "fromPort": $0.fromPort, "to": idx[$0.to] ?? -1, "toPort": $0.toPort, "label": $0.label,
                                        "role": "\($0.role)", "materiau": $0.materiau, "dn": $0.dn, "longueur": $0.longueur, "puissance": $0.puissance,
                                        "deltaT": $0.deltaT, "debitManuel": $0.debitManuel, "coudes": $0.coudes, "tesPassage": $0.tesPassage,
                                        "tesDerivation": $0.tesDerivation, "vannes": $0.vannes, "zetaAutre": $0.zetaAutre, "indice": $0.indice,
                                        "bendX": $0.bendX as Any] }]
    }
    static func results(_ s: Schema, _ r: SchemaResults) -> [String: Any] {
        let ii = Dictionary(uniqueKeysWithValues: s.items.enumerated().map { ($1.id, $0) })
        let pi = Dictionary(uniqueKeysWithValues: s.pipes.enumerated().map { ($1.id, $0) })
        return [
            "pipes": s.pipes.map { pp -> Any in
                guard let x = r.pipes[pp.id] else { return NSNull() }
                return ["debit": x.debit, "masse": x.masse, "vitesse": x.vitesse, "reynolds": x.reynolds, "r": x.r, "dpLin": x.dpLin, "zeta": x.zeta,
                        "dpSing": x.dpSing, "dpEquip": x.dpEquip, "puissance": x.puissance, "vMin": x.vMin, "vMax": x.vMax, "sens": x.sens as Any]
            },
            "equip": r.equip.map { ["item": ii[$0.item.id] ?? -1, "debit": $0.debit, "dp": $0.dp] },
            "chemins": r.chemins.map { c in ["terminal": ii[c.terminal.id] ?? -1, "pompe": ii[c.pompe.id] ?? -1, "debit": c.debit,
                                             "pipes": c.pipes.map { pi[$0] ?? -1 }, "items": c.items.map { ii[$0] ?? -1 },
                                             "longueur": c.longueur, "coudes": c.coudes, "dpTuyaux": c.dpTuyaux, "dpOrganes": c.dpOrganes,
                                             "ecart": c.ecart, "ta": c.ta.map { ii[$0.id] ?? -1 } as Any, "kvReglage": c.kvReglage as Any] },
            "pompes": r.pompes.map { ["pompe": ii[$0.pompe.id] ?? -1, "label": $0.pompe.label, "debit": $0.debit, "hmt": $0.hmt, "dp": $0.dp, "indice": $0.indice] },
            "ta": r.ta.map { ["item": ii[$0.item.id] ?? -1, "debit": $0.debit, "kvNecessaire": $0.kvNecessaire, "modele": $0.modele, "kvs": $0.kvs,
                              "ouverture": $0.ouverture, "dpVanne": $0.dpVanne] },
            "hmt": r.hmt, "dpIndice": r.dpIndice, "debitPompe": r.debitPompe, "alertes": r.alertes,
        ]
    }

    static func runIfRequested() {
        let args = CommandLine.arguments
        guard let k = args.firstIndex(of: "--pid-reference"), k + 1 < args.count else { return }
        var cases: [[String: Any]] = []
        for t in textes {
            let (s, c) = SchemaGenerator.generer(t)
            let r = SchemaCalc.compute(s)
            let note = SchemaNote(schema: s).compute(Inputs(values: [:], fields: []))
            var daté = s; daté.created = Date(timeIntervalSinceReferenceDate: 0)   // date fixe dans le cartouche (01/01/2001)
            var dxf = String(decoding: DXFExport.data(daté), as: UTF8.self)
            for (n, it) in s.items.enumerated() { dxf = dxf.replacingOccurrences(of: it.id.uuidString, with: "ITEM\(n)") }
            cases.append(["texte": t,
                          "comprehension": ["lignes": c.lignes, "hypotheses": c.hypotheses, "questions": c.questions],
                          "schema": schema(s), "results": results(s, r),
                          "note": Reference.result(note), "dxf": dxf,
                          "bounds": { let b = SchemaGeo.bounds(s); return [Double(b.minX), Double(b.minY), Double(b.width), Double(b.height)] }()])
        }
        let out: [String: Any] = ["symbols": symbols(), "roles": roles(), "cases": cases]
        let data = try! JSONSerialization.data(withJSONObject: out, options: [.prettyPrinted, .sortedKeys])
        try! data.write(to: URL(fileURLWithPath: args[k + 1]))
        print("Référence P&ID : \(SymbolKind.allCases.count) symboles, \(cases.count) schémas → \(args[k + 1])")
        exit(0)
    }
}
