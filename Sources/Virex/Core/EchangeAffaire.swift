import Foundation

// Échange d'une affaire avec Virex Windows (L03). Le format, sa lecture, sa validation et l'écriture du fichier sont dans le cœur
// (core/Echange.cs, API echange.ecrire et echange.lire) ; ici, seulement la conversion du magasin Mac. Mêmes règles que Windows :
// - export : chaque note émise part avec son PDF archivé, vérifié par son empreinte ; une archive manquante ou altérée bloque l'export ;
// - import : refusé avant toute écriture si l'affaire (ou un de ses calculs ou plans) existe déjà, corbeilles comprises ;
//   les PDF sont réarchivés sans rien écraser, puis donnees.json est écrit une seule fois ; en cas d'échec, rien ne reste.

enum EchangeAffaire {
    /// Extension proposée pour le fichier (Echange.Extension dans le cœur).
    static let extensionFichier = ".virex-affaire.json"

    /// Date au format du fichier : ISO 8601 en UTC, à la milliseconde (tronquée, comme le cœur).
    static func texte(_ d: Date) -> String {
        let ms = (d.timeIntervalSince1970 * 1000).rounded(.down)
        let secondes = (ms / 1000).rounded(.down)
        let f = DateFormatter(); f.locale = Locale(identifier: "en_US_POSIX"); f.timeZone = TimeZone(identifier: "UTC")
        f.dateFormat = "yyyy-MM-dd'T'HH:mm:ss"
        return f.string(from: Date(timeIntervalSince1970: secondes)) + String(format: ".%03d", Int(ms - secondes * 1000)) + "Z"
    }

    static func date(_ o: Any?) -> Date? {
        guard let s = o as? String else { return nil }
        let f = ISO8601DateFormatter(); f.formatOptions = [.withInternetDateTime, .withFractionalSeconds]
        if let d = f.date(from: s) { return d }
        f.formatOptions = [.withInternetDateTime]
        return f.date(from: s)
    }

    static func valeur(_ v: Value) -> [String: Any] {
        switch v { case .number(let d): return ["n": d]; case .text(let s): return ["s": s]; case .bool(let b): return ["b": b] }
    }

    static func valeur(_ o: Any?) -> Value? {
        guard let o = o as? [String: Any] else { return nil }
        // JSONSerialization rend un NSNumber pour un nombre comme pour un booléen : le cœur a déjà vérifié le type de chaque champ
        if let b = o["b"] as? NSNumber { return .bool(b.boolValue) }
        if let n = o["n"] as? NSNumber { return .number(n.doubleValue) }
        if let s = o["s"] as? String { return .text(s) }
        return nil
    }

    static func valeurs(_ o: Any?) -> [String: Value] {
        (o as? [String: Any] ?? [:]).reduce(into: [:]) { r, kv in if let v = valeur(kv.value) { r[kv.key] = v } }
    }

    /// Identifiant tel qu'il voyage : en minuscules, comme l'écrit Windows (les deux apps le relisent dans les deux casses).
    static func id(_ u: UUID) -> String { u.uuidString.lowercased() }

    /// Plan lu depuis le texte de son schéma, avec l'identifiant et l'affaire que le magasin Mac lui donne.
    static func schema(_ texte: String, id: UUID, affaire: UUID) -> Schema? {
        guard var s = try? JSONDecoder().decode(Schema.self, from: Data(texte.utf8)) else { return nil }
        s.id = id; s.affaire = affaire
        return s
    }

    /// JSON d'un plan tel qu'il voyage : le schéma du cœur, sans son lien d'affaire (propre au magasin Mac), clés triées.
    /// Un plan importé et pas modifié depuis repart avec le texte exact de son schéma (sinon l'autre app recevrait un plan réécrit).
    static func pid(_ s: Schema) -> String {
        if let e = s.echange, let t = e.pid, let affaire = s.affaire, var lu = schema(t, id: s.id, affaire: affaire) {
            lu.name = e.nom ?? lu.name; lu.echange = s.echange   // renommé depuis l'import : lu ≠ s, le schéma est réécrit avec le nouveau nom
            if lu == s { return t }
        }
        var x = s; x.affaire = nil; x.echange = nil
        let enc = JSONEncoder(); enc.outputFormatting = [.sortedKeys]
        guard let d = try? enc.encode(x) else { return "" }
        return String(decoding: d, as: UTF8.self)
    }
}

extension Store {
    /// Fichier d'échange d'une affaire (texte JSON écrit par le cœur), ou l'erreur qui l'empêche.
    func exporterAffaire(_ id: UUID) -> Result<String, Error> {
        guard let p = project(id) else { return .failure(ErreurEmission.enregistrement("l'affaire n'est plus dans la liste")) }
        var calculs: [[String: Any]] = []
        for c in p.calcs {
            var emissions: [[String: Any]] = []
            for e in c.emissions ?? [] {
                guard let pdf = ProjetOutils.archiveIntacte(e, dans: dossierDonnees) else {
                    let titre = c.title.isEmpty ? c.calculatorID : c.title
                    return .failure(ErreurEmission.enregistrement("la note émise du calcul « \(titre) » (ind. \(e.indice), \(e.date.formatted(date: .numeric, time: .omitted))) est introuvable ou altérée : export impossible"))
                }
                var o: [String: Any] = [
                    "date": EchangeAffaire.texte(e.date), "indice": e.indice, "objet": e.objet, "statut": e.statut, "version": e.version,
                    "empreinte": e.empreinte, "pdf": pdf.base64EncodedString(),
                    "resultats": e.resultats.map { r -> [String: Any] in
                        var x: [String: Any] = ["libelle": r.label, "valeur": r.value, "unite": r.unit]
                        if let b = r.principal { x["principal"] = b }
                        return x
                    },
                ]
                if let s = e.saisies { o["saisies"] = s.mapValues(EchangeAffaire.valeur) }
                if let t = e.commentaire { o["commentaire"] = t }
                emissions.append(o)
            }
            calculs.append([
                "id": EchangeAffaire.id(c.id), "calculateur": c.calculatorID, "titre": c.title, "valeurs": c.values.mapValues(EchangeAffaire.valeur),
                "indice": c.indice, "date": EchangeAffaire.texte(c.date), "observations": c.comment, "emissions": emissions,
            ])
        }
        var projet: [String: Any] = [
            "id": EchangeAffaire.id(p.id), "nom": p.name, "nature": p.kind.rawValue, "site": p.site, "client": p.client, "societe": p.clientCompany,
            "contactNom": p.contactName, "contactFonction": p.contactRole, "contactTelephone": p.contactPhone, "contactEmail": p.contactEmail,
            "bien": p.property, "cree": EchangeAffaire.texte(p.created),
        ]
        if let l = p.lieu { projet["lieu"] = ["libelle": l.libelle, "lon": l.lon, "lat": l.lat, "pays": l.pays, "departement": l.departement] }
        if let logo = p.logoPNG, !logo.isEmpty { projet["logo"] = logo.base64EncodedString() }
        let plans: [[String: Any]] = plans(deLAffaire: id).map {
            ["id": EchangeAffaire.id($0.id), "titre": $0.name, "texte": $0.echange?.texte ?? $0.fil?.texte ?? "", "pid": EchangeAffaire.pid($0),
             "cartouche": $0.echange?.cartouche ?? "", "date": $0.echange?.date ?? EchangeAffaire.texte($0.created)]
        }
        let version = Bundle.main.infoDictionary?["CFBundleShortVersionString"] as? String ?? "développement"
        let affaire: [String: Any] = ["format": "virex-affaire", "version": 1, "application": "Virex Mac \(version)", "exporteLe": EchangeAffaire.texte(Date()),
                                      "projet": projet, "calculs": calculs, "plans": plans]
        guard let r = CoreBridge.call(["op": "echange.ecrire", "affaire": affaire]) else { return .failure(ErreurEmission.enregistrement("le cœur de calcul ne répond pas")) }
        if let t = r["texte"] as? String { return .success(t) }
        return .failure(ErreurEmission.enregistrement(r["erreur"] as? String ?? "export impossible"))
    }

    /// Importe une affaire depuis un fichier d'échange. Rend l'identifiant de l'affaire ajoutée, ou l'erreur (alors rien n'est écrit ni gardé).
    func importerAffaire(_ texte: String) -> Result<UUID, Error> {
        func refus(_ m: String) -> Result<UUID, Error> { .failure(ErreurEmission.enregistrement(m)) }
        guard persistent, !ecritureBloquee else { return refus("les données sont en récupération ou illisibles : rien n'est importé") }
        guard let r = CoreBridge.call(["op": "echange.lire", "texte": texte]) else { return refus("le cœur de calcul ne répond pas") }
        guard let a = r["affaire"] as? [String: Any] else { return refus(r["erreur"] as? String ?? "fichier illisible") }
        let po = a["projet"] as? [String: Any] ?? [:]
        let calculs = a["calculs"] as? [[String: Any]] ?? [], plansLus = a["plans"] as? [[String: Any]] ?? []
        // Le cœur a déjà vérifié chaque UUID ; comparés ici par leur valeur (la casse ne compte pas)
        guard let pid = UUID(uuidString: po["id"] as? String ?? "") else { return refus("identifiant d'affaire invalide") }
        let projetsTous = projects + corbeille.map(\.projet)
        if let deja = projetsTous.first(where: { $0.id == pid }) {
            let dans = corbeille.contains { $0.id == pid } ? " (dans la corbeille)" : ""
            return refus("cette affaire est déjà dans Virex\(dans) : « \(nomDistinct(deja)) ». Rien n'est importé.")
        }
        let calcIds = Set(projetsTous.flatMap { $0.calcs.map(\.id) } + corbeilleCalculs.map(\.id))
        if let c = calculs.first(where: { UUID(uuidString: $0["id"] as? String ?? "").map(calcIds.contains) ?? false }) {
            return refus("le calcul « \(c["titre"] as? String ?? "") » de ce fichier est déjà dans une autre affaire de Virex. Rien n'est importé.")
        }
        let planIds = Set(schemas.map(\.id) + corbeillePlans.map(\.id))
        if let x = plansLus.first(where: { UUID(uuidString: $0["id"] as? String ?? "").map(planIds.contains) ?? false }) {
            return refus("le plan « \(x["titre"] as? String ?? "") » de ce fichier est déjà dans une autre affaire de Virex. Rien n'est importé.")
        }
        // Plans : chacun doit se lire comme un schéma de l'app (le cœur l'a déjà validé comme schéma du cœur)
        var plans: [Schema] = []
        for x in plansLus {
            let texteSchema = x["pid"] as? String ?? ""
            guard let id = UUID(uuidString: x["id"] as? String ?? ""), var s = EchangeAffaire.schema(texteSchema, id: id, affaire: pid) else {
                return refus("le plan « \(x["titre"] as? String ?? "") » ne se lit pas dans cette version de Virex. Rien n'est importé.")
            }
            if let t = x["titre"] as? String, !t.isEmpty { s.name = t }
            // Texte, cartouche, date et schéma tels que l'autre app les avait : rendus au prochain export (tant que le plan n'est pas modifié)
            s.echange = PlanEchange(texte: x["texte"] as? String ?? "", cartouche: x["cartouche"] as? String ?? "", date: x["date"] as? String ?? "",
                                    pid: texteSchema, nom: s.name)
            plans.append(s)
        }
        var p = Project(name: po["nom"] as? String ?? "")
        p.id = pid; p.kind = ProjectKind(rawValue: po["nature"] as? String ?? "") ?? .industriel
        p.site = po["site"] as? String ?? ""; p.client = po["client"] as? String ?? ""; p.clientCompany = po["societe"] as? String ?? ""
        p.contactName = po["contactNom"] as? String ?? ""; p.contactRole = po["contactFonction"] as? String ?? ""
        p.contactPhone = po["contactTelephone"] as? String ?? ""; p.contactEmail = po["contactEmail"] as? String ?? ""
        p.property = po["bien"] as? String ?? ""; p.created = EchangeAffaire.date(po["cree"]) ?? Date()
        if let l = po["lieu"] as? [String: Any] {
            p.lieu = LieuMaison(libelle: l["libelle"] as? String ?? "", lon: (l["lon"] as? NSNumber)?.doubleValue ?? 0, lat: (l["lat"] as? NSNumber)?.doubleValue ?? 0,
                                pays: l["pays"] as? String ?? "", departement: l["departement"] as? String ?? "")
        }
        p.logoPNG = (po["logo"] as? String).flatMap { Data(base64Encoded: $0) }
        // Chaque calcul doit avoir un identifiant lisible avant qu'un seul PDF soit archivé (le cœur l'a déjà vérifié : jamais un calcul perdu)
        if let c = calculs.first(where: { UUID(uuidString: $0["id"] as? String ?? "") == nil }) {
            return refus("le calcul « \(c["titre"] as? String ?? "") » a un identifiant illisible. Rien n'est importé.")
        }
        var ecrits: [String] = []
        func defaire() { for f in ecrits { try? FileManager.default.removeItem(at: dossierDonnees.appendingPathComponent(f)) } }
        do {
            for c in calculs {
                guard let cid = UUID(uuidString: c["id"] as? String ?? "") else { continue }   // impossible : vérifié avant la boucle
                var emissions: [Emission] = []
                for e in c["emissions"] as? [[String: Any]] ?? [] {
                    let date = EchangeAffaire.date(e["date"]) ?? Date(), indice = e["indice"] as? String ?? ""
                    let pdf = Data(base64Encoded: e["pdf"] as? String ?? "") ?? Data()
                    let relatif = try archiverPDF(pdf, projet: pid, calcul: cid, indice: indice, date: date)
                    ecrits.append(relatif)
                    emissions.append(Emission(
                        date: date, indice: indice, objet: e["objet"] as? String ?? "",
                        resultats: (e["resultats"] as? [[String: Any]] ?? []).map {
                            ResultatFige(label: $0["libelle"] as? String ?? "", value: $0["valeur"] as? String ?? "", unit: $0["unite"] as? String ?? "", principal: $0["principal"] as? Bool)
                        },
                        statut: e["statut"] as? String ?? "", version: e["version"] as? String ?? "", empreinte: e["empreinte"] as? String ?? "", archive: relatif,
                        saisies: e["saisies"] == nil ? nil : EchangeAffaire.valeurs(e["saisies"]), commentaire: e["commentaire"] as? String))
                }
                var s = SavedCalc(calculatorID: c["calculateur"] as? String ?? "", title: c["titre"] as? String ?? "", values: EchangeAffaire.valeurs(c["valeurs"]))
                s.id = cid; s.indice = c["indice"] as? String ?? "A"; s.date = EchangeAffaire.date(c["date"]) ?? Date()
                s.comment = c["observations"] as? String ?? ""; s.emissions = emissions.isEmpty ? nil : emissions
                p.calcs.append(s)
            }
        } catch { defaire(); return refus("archive des notes émises impossible : \(error.localizedDescription). Rien n'est importé.") }
        let avantProjets = projects, avantSchemas = schemas
        regroupement = true
        projects.append(p); schemas.append(contentsOf: plans)
        regroupement = false
        if let err = ecrire() {
            regroupement = true; projects = avantProjets; schemas = avantSchemas; regroupement = false
            defaire()
            return refus("l'enregistrement a échoué (\(err.localizedDescription)). Rien n'est importé.")
        }
        return .success(pid)
    }
}
