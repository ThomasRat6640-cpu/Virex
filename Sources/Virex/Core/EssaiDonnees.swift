import Foundation
import PDFKit

/// `Virex --essai-donnees <dossier>` : rejoue la récupération des données (anomalie V-01) dans des dossiers d'essai.
/// Ne touche jamais aux vraies données ; le fichier réel est seulement LU (comptes affichés, aucun contenu).
/// Code de sortie 1 au moindre échec.
@MainActor
enum EssaiDonnees {
    static func runIfRequested() {
        let args = CommandLine.arguments
        guard let k = args.firstIndex(of: "--essai-donnees"), k + 1 < args.count else { return }
        // Jamais de suppression : un sous-dossier neuf est créé dans le dossier demandé (un mauvais chemin ne peut rien effacer)
        let f = DateFormatter(); f.locale = Locale(identifier: "en_US_POSIX"); f.dateFormat = "yyyyMMdd-HHmmss"
        let racine = URL(fileURLWithPath: args[k + 1], isDirectory: true)
            .appendingPathComponent("essai-donnees-\(f.string(from: Date()))-\(UUID().uuidString.prefix(6))", isDirectory: true)
        try? FileManager.default.createDirectory(at: racine, withIntermediateDirectories: true)
        print("Dossier de l'essai : \(racine.path)")
        var echecs = 0
        func verifier(_ ok: Bool, _ texte: String) { print("  \(ok ? "ok    " : "ÉCHEC ") \(texte)"); if !ok { echecs += 1 } }
        func lireOctets(_ u: URL) -> Data? { try? Data(contentsOf: u) }
        let temoinCopie = Data("COPIE-VALIDEE-TEMOIN".utf8)

        // A. Un élément abîmé dans chaque collection : le reste survit, rien n'est écrit avant validation
        print("A · éléments illisibles dans projects, schemas et plansElec")
        do {
            let dir = racine.appendingPathComponent("a-recuperation"); try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
            let f = dir.appendingPathComponent("donnees.json")
            let s0 = Store(url: f)
            let saine = s0.addProject("Affaire saine"); let abimee = s0.addProject("Affaire abîmée")
            s0.save(calc: SavedCalc(calculatorID: "chauf.vase-expansion", title: "Vase", values: ["v": .number(120)], indice: "A"), in: saine.id)
            s0.save(calc: SavedCalc(calculatorID: "chauf.vase-expansion", title: "Vase", values: ["v": .number(150)], indice: "B"), in: saine.id)
            s0.save(calc: SavedCalc(calculatorID: "chauf.vase-expansion", title: "Vase", values: ["v": .number(80)]), in: abimee.id)
            s0.schemas = [Schema(name: "Schéma sain"), Schema(name: "Schéma abîmé")]
            s0.plansElec = [PlanElecSauve(nom: "Plan sain", vue: "unifilaire", entree: "x"), PlanElecSauve(nom: "Plan abîmé", vue: "unifilaire", entree: "y")]
            // Abîmer le 2e élément de chaque collection (identifiant illisible)
            var j = (try? JSONSerialization.jsonObject(with: lireOctets(f) ?? Data())) as? [String: Any] ?? [:]
            for cle in ["projects", "schemas", "plansElec"] {
                var t = j[cle] as? [[String: Any]] ?? []
                if t.count > 1 { t[1]["id"] = "pas-un-uuid" }
                j[cle] = t
            }
            let original = (try? JSONSerialization.data(withJSONObject: j, options: [.prettyPrinted])) ?? Data()
            try? original.write(to: f)
            try? temoinCopie.write(to: dir.appendingPathComponent("donnees-copie.json"))

            let s1 = Store(url: f)
            verifier(s1.projects.map(\.name) == ["Affaire saine"] && s1.projects.first?.calcs.count == 2, "l'affaire saine et ses 2 variantes sont ouvertes")
            verifier(s1.schemas.map(\.name) == ["Schéma sain"] && s1.plansElec.map(\.nom) == ["Plan sain"], "le schéma et le plan sains sont ouverts")
            verifier(s1.illisibles.count == 3 && Set(s1.illisibles.map(\.collection)) == ["projects", "schemas", "plansElec"]
                     && s1.illisibles.allSatisfy { $0.position == 1 }, "3 éléments illisibles gardés avec leur collection et leur position")
            verifier(s1.enRecuperation && s1.ecritureBloquee && s1.alerteDonnees?.genre == .recuperation, "récupération en attente, alerte visible")
            s1.touchRecent("chauf.vase-expansion")
            verifier(lireOctets(f) == original, "touchRecent n'écrit rien avant validation (fichier source intact)")
            verifier(s1.modificationsNonEnregistrees, "les modifications non enregistrées sont signalées")
            for n in 1...2 {
                let s = Store(url: f)
                verifier(s.projects.first?.calcs.count == 2 && s.illisibles.count == 3 && lireOctets(f) == original, "redémarrage \(n) : tout est encore là, fichier intact")
            }
            let s3 = Store(url: f)
            verifier(s3.enregistrerRecuperation(), "récupération enregistrée sur action explicite")
            let copies = (try? FileManager.default.contentsOfDirectory(at: dir, includingPropertiesForKeys: nil))?.filter { $0.lastPathComponent.hasPrefix("donnees-avant-recuperation-") } ?? []
            verifier(copies.count == 1 && lireOctets(copies[0]) == original, "copie horodatée identique à l'original")
            let s4 = Store(url: f)
            verifier(s4.projects.first?.calcs.count == 2 && s4.illisibles.count == 3 && s4.illisibles.contains { $0.json.contains("Affaire abîmée") },
                     "après validation : affaire saine ouverte, éléments illisibles toujours gardés (dont « Affaire abîmée »)")
            verifier(!s4.enRecuperation && !s4.ecritureBloquee && s4.alerteDonnees == nil, "plus de récupération en attente")
            let avant = lireOctets(f)
            s4.touchRecent("elec.section-cable")
            verifier(lireOctets(f) != avant, "les enregistrements reprennent normalement")
            verifier(lireOctets(dir.appendingPathComponent("donnees-copie.json")) == temoinCopie, "la dernière copie validée est intacte (éléments illisibles présents)")
        }

        // B. Ancien format : champs absents = valeurs par défaut, aucun rejet, copie validée écrite
        print("B · ancien format")
        do {
            let dir = racine.appendingPathComponent("b-ancien"); try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
            let f = dir.appendingPathComponent("donnees.json")
            let ancien = Data("{\"projects\":[{\"id\":\"\(UUID().uuidString)\",\"name\":\"Ancienne affaire\"}]}".utf8)
            try? ancien.write(to: f)
            let s = Store(url: f)
            verifier(s.projects.map(\.name) == ["Ancienne affaire"] && s.illisibles.isEmpty && s.alerteDonnees == nil && !s.ecritureBloquee, "ancien fichier lu sans rejet ni alerte")
            verifier(lireOctets(dir.appendingPathComponent("donnees-copie.json")) == ancien, "copie validée écrite après une lecture complète")
        }

        // C. Dossier non inscriptible : refus réel du système, alerte, aucun plantage, fichier intact
        print("C · dossier non inscriptible")
        do {
            let dir = racine.appendingPathComponent("c-lecture-seule"); try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
            let f = dir.appendingPathComponent("donnees.json")
            let s0 = Store(url: f); _ = s0.addProject("Affaire")
            let avant = lireOctets(f)
            try? FileManager.default.setAttributes([.posixPermissions: 0o555], ofItemAtPath: dir.path)
            let refuse = !FileManager.default.createFile(atPath: dir.appendingPathComponent("essai").path, contents: Data())
            verifier(refuse, "le système refuse vraiment l'écriture dans ce dossier")
            let s = Store(url: f)
            s.touchRecent("chauf.vase-expansion")
            verifier(s.alerteDonnees?.genre == .ecriture, "l'échec d'enregistrement est affiché")
            verifier(lireOctets(f) == avant && s.projects.map(\.name) == ["Affaire"], "fichier intact, affaire toujours ouverte")
            try? FileManager.default.setAttributes([.posixPermissions: 0o755], ofItemAtPath: dir.path)
        }

        // D. Fichier entièrement illisible : laissé intact, écritures bloquées, copie validée intacte
        print("D · fichier illisible")
        do {
            let dir = racine.appendingPathComponent("d-illisible"); try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
            let f = dir.appendingPathComponent("donnees.json")
            let casse = Data("{ ceci n'est pas du JSON".utf8)
            try? casse.write(to: f); try? temoinCopie.write(to: dir.appendingPathComponent("donnees-copie.json"))
            let s = Store(url: f)
            verifier(s.ecritureBloquee && s.alerteDonnees?.genre == .illisible, "écritures bloquées, alerte visible")
            _ = s.addProject("Nouvelle"); s.touchRecent("x")
            verifier(lireOctets(f) == casse, "le fichier illisible est laissé intact")
            verifier(!s.enregistrerRecuperation(), "pas d'enregistrement de « récupération » sur un fichier illisible")
            verifier(lireOctets(dir.appendingPathComponent("donnees-copie.json")) == temoinCopie, "la dernière copie validée est intacte")
        }

        // F. Fichier « {} » (ou sans liste d'affaires) : pas un fichier de données, laissé intact avec la copie validée
        print("F · fichier sans liste d'affaires")
        do {
            let dir = racine.appendingPathComponent("f-vide"); try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
            let f = dir.appendingPathComponent("donnees.json")
            let vide = Data("{}".utf8)
            try? vide.write(to: f); try? temoinCopie.write(to: dir.appendingPathComponent("donnees-copie.json"))
            let s = Store(url: f)
            verifier(s.ecritureBloquee && s.alerteDonnees?.genre == .illisible, "« {} » n'ouvre pas un magasin vide : écritures bloquées, alerte")
            _ = s.addProject("Nouvelle")
            verifier(lireOctets(f) == vide && lireOctets(dir.appendingPathComponent("donnees-copie.json")) == temoinCopie, "fichier et dernière copie validée intacts")
        }

        // G. Copie horodatée faite mais enregistrement impossible : la récupération reste à valider, sans seconde copie
        print("G · enregistrement de la récupération en échec puis repris")
        do {
            let dir = racine.appendingPathComponent("g-reprise"); try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
            let f = dir.appendingPathComponent("donnees.json")
            let s0 = Store(url: f); _ = s0.addProject("Saine"); _ = s0.addProject("Abîmée")
            var j = (try? JSONSerialization.jsonObject(with: lireOctets(f) ?? Data())) as? [String: Any] ?? [:]
            var t = j["projects"] as? [[String: Any]] ?? []; t[1]["id"] = "pas-un-uuid"; j["projects"] = t
            let original = (try? JSONSerialization.data(withJSONObject: j)) ?? Data(); try? original.write(to: f)
            let s = Store(url: f)
            try? FileManager.default.setAttributes([.immutable: true], ofItemAtPath: f.path)   // le remplacement du fichier sera refusé
            verifier(!s.enregistrerRecuperation(), "enregistrement refusé par le système")
            verifier(s.enRecuperation && s.ecritureBloquee && s.alerteDonnees?.genre == .recuperation, "la récupération reste à valider (bouton toujours là)")
            try? FileManager.default.setAttributes([.immutable: false], ofItemAtPath: f.path)
            verifier(lireOctets(f) == original, "fichier source intact")
            verifier(s.enregistrerRecuperation(), "nouvel essai réussi sans autre modification")
            let copies = (try? FileManager.default.contentsOfDirectory(at: dir, includingPropertiesForKeys: nil))?.filter { $0.lastPathComponent.hasPrefix("donnees-avant-recuperation-") } ?? []
            verifier(copies.count == 1 && lireOctets(copies[0]) == original, "une seule copie horodatée, identique à l'original")
            verifier(Store(url: f).projects.map(\.name) == ["Saine"] && Store(url: f).illisibles.count == 1, "après reprise : l'affaire saine et l'élément illisible gardé")
        }

        // H. V-20 : corbeille des affaires (deux affaires homonymes, variantes, redémarrages)
        print("H · corbeille des affaires (V-20)")
        do {
            let dir = racine.appendingPathComponent("h-corbeille"); try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
            let f = dir.appendingPathComponent("donnees.json")
            let s0 = Store(url: f)
            let a = s0.addProject("Chaufferie"); let b = s0.addProject("Chaufferie")   // homonymes
            for (k, ind) in ["A", "B", "C"].enumerated() {
                s0.save(calc: SavedCalc(calculatorID: "chauf.vase-expansion", title: "Vase", values: ["v": .number(Double(100 + k))], indice: ind), in: a.id)
            }
            s0.save(calc: SavedCalc(calculatorID: "elec.section-cable", title: "Câble", values: ["i": .number(16)]), in: b.id)
            let avantA = s0.project(a.id)!, avantB = s0.project(b.id)!
            s0.mettreALaCorbeille(a.id)
            verifier(s0.projects.map(\.id) == [b.id] && s0.corbeille.map(\.id) == [a.id], "l'affaire retirée va dans la corbeille, l'homonyme reste")
            let s1 = Store(url: f)
            verifier(s1.corbeille.first?.projet == avantA && s1.project(b.id) == avantB, "après redémarrage : affaire entière dans la corbeille (3 variantes), l'autre intacte")
            verifier(s1.resumeSuppression(a.id)?.contains("« Chaufferie » et ses 3 calculs") == true, "la confirmation donne le nom et le nombre de calculs")
            // « Annuler » dans la confirmation : aucun appel, l'affaire reste dans la corbeille
            verifier(Store(url: f).corbeille.map(\.id) == [a.id], "sans confirmation, rien n'est effacé")
            s1.restaurer(a.id)
            let s2 = Store(url: f)
            verifier(s2.project(a.id) == avantA && s2.project(b.id) == avantB && s2.corbeille.isEmpty, "après restauration et redémarrage : même identifiant, mêmes calculs et variantes")
            let n0 = s2.ecrituresTentees
            s2.mettreALaCorbeille(a.id)
            verifier(s2.ecrituresTentees == n0 + 1, "mise à la corbeille : une seule écriture (les deux listes ensemble)")
            let n1 = s2.ecrituresTentees
            s2.restaurer(a.id)
            verifier(s2.ecrituresTentees == n1 + 1, "restauration : une seule écriture")
            // Écriture refusée pendant la mise à la corbeille, puis redémarrage : l'affaire n'est ni dédoublée ni perdue
            try? FileManager.default.setAttributes([.immutable: true], ofItemAtPath: f.path)
            s2.mettreALaCorbeille(a.id)
            verifier(s2.alerteDonnees?.genre == .ecriture, "écriture refusée : alerte visible")
            try? FileManager.default.setAttributes([.immutable: false], ofItemAtPath: f.path)
            let s2b = Store(url: f)
            verifier(s2b.projects.filter { $0.id == a.id }.count + s2b.corbeille.filter { $0.id == a.id }.count == 1 && s2b.project(a.id) == avantA,
                     "après redémarrage : l'affaire est à un seul endroit, intacte")
            s2b.mettreALaCorbeille(b.id); s2b.supprimerDefinitivement(b.id)   // depuis le magasin relu (celui d'avant garde son état en mémoire)
            let s3 = Store(url: f)
            verifier(s3.project(b.id) == nil && s3.corbeille.isEmpty && s3.project(a.id) == avantA, "suppression définitive seulement depuis la corbeille, l'autre affaire intacte")
        }

        // I. V-24 : depuis l'affaire A, un nouveau calcul se range dans A, même si B a été créée après
        print("I · destination d'un calcul ajouté depuis une affaire (V-24)")
        do {
            let dir = racine.appendingPathComponent("i-destination"); try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
            let f = dir.appendingPathComponent("donnees.json")
            let s0 = Store(url: f)
            let a = s0.addProject("Client A"); let b = s0.addProject("Client B")   // B créée en dernier
            let route = CalcRoute.ajout("chauf.vase-expansion", dansAffaire: a.id)
            verifier(route.projectID == a.id && route.savedID == nil, "« Ajouter un calcul » depuis A ouvre le calculateur dans A")
            let proposee = SaveSheet.destinationInitiale(route.projectID, parmi: s0.projects)
            verifier(proposee == a.id, "la destination proposée est A, pas la dernière affaire créée (B)")
            verifier(SaveSheet.destinationInitiale(nil, parmi: s0.projects) == nil, "depuis l'accueil : aucune affaire proposée d'office")
            verifier(SaveSheet.destinationInitiale(UUID(), parmi: s0.projects) == nil, "affaire disparue : aucune proposition")
            if let pid = proposee { s0.save(calc: SavedCalc(calculatorID: route.calcID, title: "Vase", values: [:]), in: pid) }   // l'utilisateur accepte la destination
            let s1 = Store(url: f)
            verifier(s1.project(a.id)?.calcs.count == 1 && s1.project(b.id)?.calcs.isEmpty == true, "après redémarrage : la pièce est dans A seulement")
        }

        // J. V-11 : plans liés à leur affaire, homonymes distingués, plan hors affaire, ancien plan, corbeille, note en indice B
        print("J · plans et affaires (V-11)")
        do {
            let dir = racine.appendingPathComponent("j-plans"); try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
            let f = dir.appendingPathComponent("donnees.json")
            let s0 = Store(url: f)
            var pa = Project(name: "Chaufferie"); pa.clientCompany = "Client Nord"
            var pb = Project(name: "Chaufferie"); pb.clientCompany = "Client Sud"
            s0.projects = [pa, pb]
            var p1 = Schema(name: "Plan chaufferie"); p1.affaire = pa.id
            var p2 = Schema(name: "Plan chaufferie"); p2.affaire = pb.id
            let p3 = Schema(name: "Plan hors affaire")
            s0.schemas = [p1, p2, p3]
            // Ancien plan, écrit sans la clé « affaire »
            var j = (try? JSONSerialization.jsonObject(with: lireOctets(f) ?? Data())) as? [String: Any] ?? [:]
            var t = j["schemas"] as? [[String: Any]] ?? []
            var ancien = t[2]; ancien.removeValue(forKey: "affaire"); ancien["id"] = UUID().uuidString; ancien["name"] = "Ancien plan"; t.append(ancien)
            j["schemas"] = t; try? JSONSerialization.data(withJSONObject: j).write(to: f)
            let s1 = Store(url: f)
            verifier(s1.plans(deLAffaire: pa.id).map(\.id) == [p1.id] && s1.plans(deLAffaire: pb.id).map(\.id) == [p2.id], "après redémarrage : chaque plan dans son affaire")
            verifier(s1.libelleAffaire(pa.id) != s1.libelleAffaire(pb.id) && s1.libelleAffaire(pa.id).contains("Client Nord"), "affaires homonymes distinguées (client, date)")
            verifier(s1.schemas.first { $0.id == p3.id }?.affaire == nil && s1.libelleAffaire(nil) == "Hors affaire", "le plan hors affaire reste hors affaire")
            verifier(s1.schemas.first { $0.name == "Ancien plan" }?.affaire == nil && s1.illisibles.isEmpty, "un plan ancien (sans lien) est lu, hors affaire")
            let pdf = SchemaNoteSheet.pdf(s1.schemas.first { $0.id == p1.id }!, store: s1, objet: "Plan chaufferie", indice: "B", comment: "")
            let texte = PDFDocument(data: pdf)?.string ?? ""
            verifier(texte.contains("Chaufferie") && texte.contains("Client Nord") && !texte.contains("Client Sud"), "la note du plan (indice B) porte son affaire et son client")
            // Calcul ouvert depuis l'accueil puis enregistré dans l'affaire Nord : étiquette, note et prochain enregistrement la reprennent
            let apres = CalculatorView.affaireCourante(origine: nil, enregistree: pa.id)
            verifier(apres == pa.id && s1.affaireDeNote(apres) == "Chaufferie - Client Nord" && SaveSheet.destinationInitiale(apres, parmi: s1.projects) == pa.id,
                     "calcul enregistré depuis l'accueil : l'affaire choisie est reprise (note, prochain enregistrement)")
            verifier(CalculatorView.affaireCourante(origine: pb.id, enregistree: nil) == pb.id, "calcul ouvert depuis une affaire : cette affaire tant qu'il n'est pas enregistré ailleurs")
            // Deux affaires qui coïncident en tout (nom, client, date) : encore distinguées dans les sélecteurs, choix suivi jusqu'au PDF
            var jumelle = Project(name: "Chaufferie"); jumelle.clientCompany = "Client Nord"; jumelle.created = s1.project(pa.id)!.created
            s1.projects.append(jumelle)
            verifier(s1.nomDistinct(jumelle) != s1.nomDistinct(s1.project(pa.id)!) && s1.nomDistinct(jumelle).contains("réf."), "affaires identiques en tout : distinguées par une référence")
            let calc = Catalog.calculator("chauf.vase-expansion")!
            let noteJumelle = NotePDF.data(calculator: calc, inputs: Inputs(values: calc.defaults, fields: calc.fields), result: calc.compute(Inputs(values: calc.defaults, fields: calc.fields)),
                                           ctx: .init(company: s1.header, affaire: s1.affaireDeNote(CalculatorView.affaireCourante(origine: nil, enregistree: pb.id)), indice: "A", objet: "Vase", comment: ""))
            let texteCalc = PDFDocument(data: noteJumelle)?.string ?? ""
            verifier(texteCalc.contains("Client Sud") && !texteCalc.contains("Client Nord"), "note d'un calcul enregistré dans l'affaire Sud : elle porte Sud, pas l'homonyme")
            s1.projects.removeAll { $0.id == jumelle.id }
            s1.mettreALaCorbeille(pa.id)
            verifier(s1.schemas.first { $0.id == p1.id }?.affaire == pa.id && s1.libelleAffaire(pa.id).hasPrefix("Affaire indisponible"), "affaire à la corbeille : le plan garde son lien, « Affaire indisponible »")
            s1.restaurer(pa.id)
            verifier(Store(url: f).plans(deLAffaire: pa.id).map(\.id) == [p1.id] && s1.libelleAffaire(pa.id).contains("Client Nord"), "affaire restaurée : le lien est rétabli")
        }

        // K. V-09 : le dossier exporté (note de projet + tableur) contient toutes les pièces, conformes au bordereau
        print("K · dossier exporté d'une affaire (V-09)")
        do {
            let dir = racine.appendingPathComponent("k-export"); try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
            let f = dir.appendingPathComponent("donnees.json")
            let s0 = Store(url: f)
            var p = Project(name: "Chaufferie école (fictive)"); p.clientCompany = "Client d'essai"
            let t0 = Date(timeIntervalSince1970: 1_780_000_000)
            let a = SavedCalc(calculatorID: "chauf.vase-expansion", title: "Vase indice A", values: ["v": .number(120)], indice: "A", date: t0)
            let b = SavedCalc(calculatorID: "chauf.vase-expansion", title: "Vase indice B", values: ["v": .number(300)], indice: "B", date: t0.addingTimeInterval(60))
            let inconnu = SavedCalc(calculatorID: "ancien.calcul-retire", title: "Calcul d'une ancienne version", values: ["x": .number(1)], indice: "A", date: t0.addingTimeInterval(120))
            let serie = (1...45).map { SavedCalc(calculatorID: "chauf.vase-expansion", title: String(format: "Série %02d", $0), values: ["v": .number(Double(100 + $0))], indice: "A", date: t0.addingTimeInterval(Double(200 + $0))) }
            p.calcs = [a, b, inconnu] + serie
            s0.projects = [p]
            let s1 = Store(url: f)   // affaire fermée puis rouverte
            guard let rp = s1.project(p.id) else { verifier(false, "affaire rouverte"); throw CocoaError(.fileReadUnknown) }
            let pdf = ProjetOutils.notePDF(rp, company: Company(name: "Entreprise d'essai", author: "Rédacteur d'essai"))
            let csv = ProjetOutils.tableur(rp)
            try? pdf.write(to: dir.appendingPathComponent("dossier.pdf")); try? csv.write(to: dir.appendingPathComponent("dossier.csv"))
            let doc = PDFDocument(data: pdf)
            let texte = doc?.string ?? ""
            // Pages du bordereau : celles qui portent son titre (avant correction : « Calculs du projet », une seule page)
            let bordereau = (0..<(doc?.pageCount ?? 0)).compactMap { doc?.page(at: $0)?.string }.filter { $0.contains("Calculs du projet") || $0.contains("Bordereau des pièces") }.joined(separator: "\n")
            let titresAuBordereau = rp.calcs.filter { bordereau.contains($0.title) }.count
            verifier(titresAuBordereau == rp.calcs.count, "bordereau : \(titresAuBordereau) pièce(s) listée(s) sur \(rp.calcs.count)")
            let refs = rp.calcs.map { String($0.id.uuidString.prefix(8)) }
            verifier(refs.allSatisfy { bordereau.contains($0) } && refs.allSatisfy { r in String(data: csv, encoding: .utf8)?.contains(r) == true },
                     "chaque pièce a sa référence au bordereau et au tableur")
            let lignes = (String(data: csv, encoding: .utf8) ?? "").components(separatedBy: "\r\n").filter { $0.hasPrefix("\"") && $0.contains(";\"") }.dropFirst(2)   // en-têtes retirés
            let attendu = rp.calcs.count
            verifier(lignes.count == attendu, "tableur : \(lignes.count) pièce(s) sur \(attendu)")
            // Pages de notes seules (hors bordereau) : chaque pièce y a sa propre note ou sa page « impossible » (réserve de Codex)
            let notes = (0..<(doc?.pageCount ?? 0)).compactMap { doc?.page(at: $0)?.string }.filter { !($0.contains("Calculs du projet") || $0.contains("Bordereau des pièces")) }.joined(separator: "\n")
            let titresEnNotes = rp.calcs.filter { notes.contains($0.title) }.count
            verifier(titresEnNotes == attendu, "notes (pages hors bordereau) : \(titresEnNotes) pièce(s) sur \(attendu)")
            _ = texte
            verifier(texte.contains("Calcul d'une ancienne version") && texte.contains("ancien.calcul-retire"), "la pièce au calculateur retiré figure avec son identifiant et son motif")
            let valeurA = ProjetOutils.calculer(a)?.2.keyResults.first(where: \.highlight)?.value ?? "?"
            let valeurB = ProjetOutils.calculer(b)?.2.keyResults.first(where: \.highlight)?.value ?? "?"
            let ligneA = lignes.first { $0.contains("Vase indice A") } ?? "", ligneB = lignes.first { $0.contains("Vase indice B") } ?? ""
            verifier(valeurA != valeurB && ligneA.contains("\"A\"") && ligneA.contains(valeurA) && ligneB.contains("\"B\"") && ligneB.contains(valeurB),
                     "indice A garde ses valeurs (\(valeurA)) après la création de B (\(valeurB))")
            print("  info   dossier écrit : \(dir.path)/dossier.pdf et dossier.csv")
        } catch {}

        // L. Humidité absolue (décision de Thomas) : ancienne affaire rouverte, 0,008 kg/kg affiché 8 g d'eau/kg d'air sec partout
        print("L · humidité absolue en g d'eau/kg d'air sec")
        do {
            let dir = racine.appendingPathComponent("l-humidite"); try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
            let f = dir.appendingPathComponent("donnees.json")
            // Air à 20 °C, 101 325 Pa, dont l'humidité absolue vaut 0,008 kg/kg, avec les constantes du cœur (imprimées dans les étapes) :
            // pvs = 610,94 exp(17,625 T / (T + 243,04)) ; W = 0,621945 pv / (p − pv)
            let pvs = 610.94 * exp(17.625 * 20 / (20 + 243.04)), pv = 0.008 * 101_325 / (0.621945 + 0.008)
            let hr = pv / pvs * 100
            // Ancienne affaire, écrite à la main comme avant (calcul enregistré : seulement ses saisies)
            let ancien = "{\"company\":{\"name\":\"Entreprise d'essai\",\"trade\":\"\",\"address\":\"\",\"phone\":\"\",\"email\":\"\",\"siret\":\"\",\"author\":\"\"},"
                + "\"projects\":[{\"id\":\"\(UUID().uuidString)\",\"name\":\"Ancienne affaire (fictive)\",\"calcs\":[{\"id\":\"\(UUID().uuidString)\","
                + "\"calculatorID\":\"vent.air-humide\",\"title\":\"Air de la salle\",\"values\":{\"t\":{\"number\":{\"_0\":20}},\"hr\":{\"number\":{\"_0\":\(hr)}}},"
                + "\"indice\":\"A\",\"date\":700000000,\"comment\":\"\"}]}]}"
            try? Data(ancien.utf8).write(to: f)
            let s = Store(url: f)
            verifier(s.illisibles.isEmpty && s.projects.first?.calcs.count == 1, "ancienne affaire rouverte sans rejet")
            if let p = s.projects.first, let c = p.calcs.first, let (_, _, r) = ProjetOutils.calculer(c) {
                let k = r.keyResults.first { $0.label == "Humidité absolue" }
                verifier(k?.value == "8" && k?.unit == "g d'eau/kg d'air sec", "écran : \(k?.value ?? "?") \(k?.unit ?? "?") (témoin 0,008 kg/kg)")
                let texte = PDFDocument(data: ProjetOutils.notePDF(p, company: s.company))?.string ?? ""
                verifier(texte.contains("8 g d'eau/kg d'air sec") && !texte.contains("kge"), "note : 8 g d'eau/kg d'air sec, plus de kge/kgas")
                let csv = String(data: ProjetOutils.tableur(p), encoding: .utf8) ?? ""
                verifier(csv.contains("\"8\";\"g d'eau/kg d'air sec\""), "tableur : 8 g d'eau/kg d'air sec")
            } else { verifier(false, "calcul d'air humide relu") }
        }

        // M. V-09 : instantané à l'émission. La note remise est archivée telle quelle ; le dossier la reprend, même si le calcul change
        print("M · émission des notes : archive, réémission, écart, annulation, échec (V-09)")
        do {
            let dir = racine.appendingPathComponent("m-emission"); try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
            let f = dir.appendingPathComponent("donnees.json")
            let s0 = Store(url: f)
            var p = Project(name: "Chaufferie collège (fictive)"); p.clientCompany = "Client d'essai"
            let t0 = Date(timeIntervalSince1970: 1_780_000_000)
            let a = SavedCalc(calculatorID: "chauf.vase-expansion", title: "Vase indice A", values: ["v": .number(120)], indice: "A", date: t0)
            p.calcs = [a]; s0.projects = [p]
            let calc = Catalog.calculator("chauf.vase-expansion")!
            func note(_ c: SavedCalc, _ s: Store) -> (Data, CalcResult) {
                let (_, inp, r) = ProjetOutils.calculer(c)!
                return (NotePDF.data(calculator: calc, inputs: inp, result: r, ctx: .init(company: s.header, affaire: s.affaireDeNote(p.id), indice: c.indice, objet: c.title, comment: "")), r)
            }
            func emettre(_ c: SavedCalc, _ s: Store, le d: Date, vers u: URL?) -> Emission? {
                let (pdf, r) = note(c, s)
                return ProjetOutils.exporterEtEmettre(vers: u, pdf: pdf, resultat: r, objet: c.title, indice: c.indice, saisies: c.values, commentaire: c.comment,
                                                      calcul: c.id, dans: p.id, store: s, le: d)
            }
            // Annulation : rien d'exporté, rien d'émis
            verifier(emettre(a, s0, le: t0, vers: nil) == nil && s0.savedCalc(a.id, in: p.id)?.emissions == nil
                     && !FileManager.default.fileExists(atPath: dir.appendingPathComponent("emissions").path), "export annulé : aucune émission, aucune archive")
            // Export impossible (dossier choisi absent) : aucune émission
            verifier(emettre(a, s0, le: t0, vers: dir.appendingPathComponent("absent/note.pdf")) == nil && s0.savedCalc(a.id, in: p.id)?.emissions == nil,
                     "export en échec : aucune émission enregistrée")
            // 1re émission de A
            let e1 = emettre(a, s0, le: t0.addingTimeInterval(10), vers: dir.appendingPathComponent("A-1.pdf"))
            let octets1 = lireOctets(dir.appendingPathComponent("A-1.pdf"))
            verifier(e1 != nil && octets1 != nil && lireOctets(dir.appendingPathComponent(e1?.archive ?? "x")) == octets1,
                     "1re émission de A : les octets exportés sont ceux archivés (\(e1?.archive ?? "?"))")
            let valeurA = e1?.resultats.first(where: { $0.principal == true })?.value ?? "?"
            // B est créé, puis A est réémis au même indice
            let b = SavedCalc(calculatorID: "chauf.vase-expansion", title: "Vase indice B", values: ["v": .number(300)], indice: "B", date: t0.addingTimeInterval(60))
            s0.save(calc: b, in: p.id)
            let e2 = emettre(a, s0, le: t0.addingTimeInterval(120), vers: dir.appendingPathComponent("A-2.pdf"))
            verifier(e2 != nil && e2?.archive != e1?.archive && e2?.indice == "A", "A réémis au même indice : deuxième archive, sans écraser la première")
            // Nom d'archive déjà pris (même instant) : un autre nom, le fichier présent n'est pas touché
            let tPris = t0.addingTimeInterval(180)
            let fPris = DateFormatter(); fPris.locale = Locale(identifier: "en_US_POSIX"); fPris.dateFormat = "yyyyMMdd-HHmmss-SSS"
            let pris = dir.appendingPathComponent("emissions/\(p.id.uuidString.prefix(8))/\(b.id.uuidString.prefix(8))-indB-\(fPris.string(from: tPris)).pdf")
            try? Data("DÉJÀ-LÀ".utf8).write(to: pris)
            let eB = emettre(b, s0, le: tPris, vers: dir.appendingPathComponent("B-0.pdf"))
            verifier(eB?.archive.hasSuffix("-2.pdf") == true && lireOctets(pris) == Data("DÉJÀ-LÀ".utf8), "nom d'archive déjà pris : nouveau nom (-2), l'existant intact")
            if var c = s0.project(p.id)?.calcs.first(where: { $0.id == b.id }) { c.emissions = nil; s0.save(calc: c, in: p.id) }   // l'écran réenregistre sans historique
            verifier(s0.savedCalc(b.id, in: p.id)?.emissions?.count == 1, "réenregistrer un calcul (sans historique, comme l'écran) garde ses émissions")
            // Redémarrage
            let s1 = Store(url: f)
            let hist = s1.savedCalc(a.id, in: p.id)?.emissions ?? []
            verifier(hist.count == 2 && hist.map(\.archive) == [e1?.archive, e2?.archive].compactMap { $0 }, "après redémarrage : deux émissions de A dans l'historique")
            let archives1 = hist.map { lireOctets(dir.appendingPathComponent($0.archive)) }
            verifier(zip(hist, archives1).allSatisfy { e, d in d.map { Store.empreinte($0) == e.empreinte } == true }, "les deux archives ont leur empreinte SHA-256")
            verifier(archives1.first.flatMap { $0 } == octets1, "le premier PDF de A est intact, octet pour octet")
            verifier(s1.savedCalc(b.id, in: p.id)?.emissions?.count == 1, "B : son émission seule, A les siennes")
            // Calcul modifié après l'émission (comme une formule qui change), réenregistré comme le fait l'écran (sans historique) :
            // le dossier reprend la note émise, le bordereau dit l'écart
            var a2 = SavedCalc(calculatorID: a.calculatorID, title: a.title, values: a.values, indice: a.indice, date: a.date); a2.id = a.id; a2.values["v"] = .number(200)
            s1.save(calc: a2, in: p.id)
            let s2 = Store(url: f)
            verifier(s2.savedCalc(a.id, in: p.id)?.emissions?.count == 2, "calcul modifié : l'historique des émissions est gardé")
            let rp = s2.project(p.id)!
            let valeurActuelle = ProjetOutils.calculer(a2)?.2.keyResults.first(where: \.highlight)?.value ?? "?"
            let dossier = ProjetOutils.notePDF(rp, company: s2.company, archives: s2.dossierDonnees)
            try? dossier.write(to: dir.appendingPathComponent("dossier.pdf"))
            let csv = String(data: ProjetOutils.tableur(rp, archives: s2.dossierDonnees), encoding: .utf8) ?? ""
            try? Data(csv.utf8).write(to: dir.appendingPathComponent("dossier.csv"))
            let doc = PDFDocument(data: dossier)
            let pages = (0..<(doc?.pageCount ?? 0)).compactMap { doc?.page(at: $0)?.string }
            let bord = pages.filter { $0.contains("Bordereau des pièces") }.joined(separator: "\n")
            let emise = PDFDocument(data: archives1.last.flatMap { $0 } ?? Data())
            let texteEmis = (0..<(emise?.pageCount ?? 0)).compactMap { emise?.page(at: $0)?.string }.joined(separator: "\n")
            // A est la pièce 1 : ses pages suivent le bordereau, autant que la note émise en compte
            let nbBord = pages.filter { $0.contains("Bordereau des pièces") }.count
            let notesA = pages.dropFirst(nbBord).prefix(emise?.pageCount ?? 0).joined(separator: "\n")
            verifier(valeurA != valeurActuelle && !texteEmis.isEmpty && notesA == texteEmis,
                     "le dossier reprend la dernière note émise de A (\(valeurA)), pas le calcul d'aujourd'hui (\(valeurActuelle))")
            verifier(bord.contains("diffère de l'émission du") && bord.contains("(ind. A)") && bord.contains(valeurA), "bordereau : date, indice de la dernière émission et écart signalé")
            let ligneA = csv.components(separatedBy: "\r\n").first { $0.contains("Vase indice A") } ?? ""
            verifier(ligneA.contains("\"\(valeurA)\"") && ligneA.contains("diffère de l'émission du"), "tableur : valeur émise et écart")
            // Tous les écarts à la fois : la ligne d'émission du bordereau passe sur plusieurs lignes, rien n'est coupé (revue de Codex)
            var aTout = a2; aTout.title = "Vase indice A, objet renommé pour une ligne d'émission bien plus longue que la largeur de la page"
            aTout.comment = "Observation ajoutée"; aTout.indice = "C révision du 4 décembre après la visite de chantier du lot chauffage"
            s2.save(calc: aTout, in: p.id)
            let docTout = PDFDocument(data: ProjetOutils.notePDF(s2.project(p.id)!, company: s2.company, archives: s2.dossierDonnees))
            let bordTout = (0..<(docTout?.pageCount ?? 0)).compactMap { docTout?.page(at: $0)?.string }.filter { $0.contains("Bordereau des pièces") }.joined(separator: " ")
                .replacingOccurrences(of: "\n", with: " ")
            verifier(["résultats", "saisies", "objet", "observations", "visite de chantier du lot chauffage non émis", "note émise jointe"].allSatisfy { bordTout.contains($0) },
                     "tous les écarts à la fois : la ligne d'émission est entière au bordereau, sur plusieurs lignes")
            s2.save(calc: a2, in: p.id)
            // Échec d'écriture du fichier des données : aucune émission enregistrée, l'archive est retirée
            let compte = (try? FileManager.default.contentsOfDirectory(atPath: dir.appendingPathComponent("emissions/\(p.id.uuidString.prefix(8))").path).count) ?? -1
            try? FileManager.default.moveItem(at: f, to: dir.appendingPathComponent("donnees-de-cote.json"))
            try? FileManager.default.createDirectory(at: f.appendingPathComponent("bloque"), withIntermediateDirectories: true)   // donnees.json devient un dossier : l'écriture échoue
            let e3 = emettre(b, s2, le: t0.addingTimeInterval(300), vers: dir.appendingPathComponent("B-1.pdf"))
            let compteApres = (try? FileManager.default.contentsOfDirectory(atPath: dir.appendingPathComponent("emissions/\(p.id.uuidString.prefix(8))").path).count) ?? -1
            verifier(e3 == nil && s2.savedCalc(b.id, in: p.id)?.emissions?.count == 1 && compte == compteApres && s2.alerteDonnees?.genre == .ecriture,
                     "écriture des données en échec : aucune émission, archive retirée, alerte affichée")
            try? FileManager.default.removeItem(at: f)
            try? FileManager.default.moveItem(at: dir.appendingPathComponent("donnees-de-cote.json"), to: f)
            verifier(Store(url: f).savedCalc(b.id, in: p.id)?.emissions?.count == 1, "après redémarrage : toujours une seule émission de B")
            // Écarts qui ne changent pas les résultats (revue de Codex) : observations, saisies, objet. Ligne de B trouvée par sa référence
            let s4 = Store(url: f)
            let refB = String(b.id.uuidString.prefix(8))
            func ligneB() -> String {
                let t = String(data: ProjetOutils.tableur(s4.project(p.id)!, archives: s4.dossierDonnees), encoding: .utf8) ?? ""
                return t.components(separatedBy: "\r\n").first { $0.contains(refB) } ?? ""
            }
            var bDefauts = b; bDefauts.values = calc.defaults.merging(b.values) { _, n in n }   // saisies complétées comme à l'écran : pas un écart
            s4.save(calc: bDefauts, in: p.id)
            verifier(ligneB().contains("émise le") && !ligneB().contains("diffère"), "B inchangé (saisies complétées par les défauts) : émise, sans écart")
            var bObs = b; bObs.comment = "Observation ajoutée après l'émission"; s4.save(calc: bObs, in: p.id)
            verifier(ligneB().contains("diffère de l'émission du") && ligneB().contains("observations") && !ligneB().contains("résultats"), "observations changées, résultats identiques : écart signalé")
            var bSaisie = b; bSaisie.values["champ-sans-effet"] = .number(1); s4.save(calc: bSaisie, in: p.id)
            verifier(ligneB().contains("saisies") && !ligneB().contains("résultats"), "saisie changée sans effet sur les résultats : écart signalé")
            var bObjet = b; bObjet.title = "Vase B renommé"; s4.save(calc: bObjet, in: p.id)
            verifier(ligneB().contains("objet") && !ligneB().contains("saisies"), "objet changé : écart signalé")
            s4.save(calc: b, in: p.id)
            // Données en récupération : émission refusée
            var j = (try? JSONSerialization.jsonObject(with: lireOctets(f) ?? Data())) as? [String: Any] ?? [:]
            j["schemas"] = [["id": "pas-un-uuid"]]; try? JSONSerialization.data(withJSONObject: j).write(to: f)
            let s3 = Store(url: f)
            verifier(s3.enRecuperation && emettre(b, s3, le: t0.addingTimeInterval(400), vers: dir.appendingPathComponent("B-2.pdf")) == nil,
                     "données en récupération : émission refusée")
            // Archive altérée : rien d'altéré n'est joint, le bordereau le dit
            if let dernier = hist.last { try? Data("altéré".utf8).write(to: dir.appendingPathComponent(dernier.archive)) }
            let texteAltere = PDFDocument(data: ProjetOutils.notePDF(s2.project(p.id)!, company: s2.company, archives: s2.dossierDonnees))?.string ?? ""
            verifier(texteAltere.contains("archive introuvable ou altérée"), "archive altérée : signalée au bordereau, note recalculée")
            print("  info   dossier écrit : \(dir.path)/dossier.pdf et dossier.csv")
        }

        // N. Fil d'un plan (issue 68) : description, fiche et demandes gardées après redémarrage
        print("N · fil d'un plan (demandes à l'IA) gardé au redémarrage")
        do {
            let dir = racine.appendingPathComponent("n-fil"); try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
            let f = dir.appendingPathComponent("donnees.json")
            let s0 = Store(url: f)
            var plan = Schema(name: "Chaufferie avec fil (fictive)")
            plan.fil = FilPlan(texte: "chaudière gaz 24 kW, 4 radiateurs", ficheInitiale: "{\"generateurs\":1}",
                               etapes: [FilPlan.Etape(demande: "ajoute un ballon ECS 200 L", changements: ["ballon ECS ajouté"], fiche: "{\"ecs\":200}"),
                                        FilPlan.Etape(demande: "passe à 6 radiateurs", changements: ["6 radiateurs"], fiche: "{\"radiateurs\":6}")])
            s0.schemas = [plan, Schema(name: "Plan sans fil")]
            let s1 = Store(url: f)
            let relu = s1.schemas.first { $0.id == plan.id }
            verifier(relu?.fil == plan.fil && relu?.fil?.etapes.map(\.demande) == ["ajoute un ballon ECS 200 L", "passe à 6 radiateurs"],
                     "après redémarrage : le fil et ses deux étapes sont là")
            verifier(relu?.fil?.fiche == "{\"radiateurs\":6}", "« Revenir ici » possible : la fiche de chaque étape est relue")
            // Plan d'avant (sans champ fil) : lu sans fil, sans rejet
            var j = (try? JSONSerialization.jsonObject(with: lireOctets(f) ?? Data())) as? [String: Any] ?? [:]
            var t = j["schemas"] as? [[String: Any]] ?? []
            var ancien = t[0]; ancien.removeValue(forKey: "fil"); ancien["id"] = UUID().uuidString; ancien["name"] = "Plan ancien"; t.append(ancien)
            var abime = t[0]; abime["fil"] = ["texte": 12]; abime["id"] = UUID().uuidString; abime["name"] = "Plan au fil abîmé"; t.append(abime)
            j["schemas"] = t; try? JSONSerialization.data(withJSONObject: j).write(to: f)
            let s2 = Store(url: f)
            verifier(s2.schemas.first { $0.name == "Plan ancien" }.map { $0.fil == nil } == true, "plan d'avant : lu, sans fil")
            verifier(s2.schemas.first { $0.name == "Plan au fil abîmé" } == nil && s2.illisibles.contains { $0.collection == "schemas" && $0.json.contains("Plan au fil abîmé") },
                     "fil illisible : le plan est gardé de côté tel quel, rien n'est perdu")
        }

        // O. Corbeille des plans (issue 69) : un plan retiré n'est pas perdu ; restauré avec son affaire et son fil
        print("O · corbeille des plans (issue 69)")
        do {
            let dir = racine.appendingPathComponent("o-corbeille-plans"); try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
            let f = dir.appendingPathComponent("donnees.json")
            let s0 = Store(url: f)
            var pa = Project(name: "Chaufferie (fictive)"); pa.clientCompany = "Client d'essai"
            s0.projects = [pa]
            var plan = Schema(name: "Plan chaufferie"); plan.affaire = pa.id
            plan.fil = FilPlan(texte: "chaudière gaz 24 kW", ficheInitiale: nil, etapes: [FilPlan.Etape(demande: "ajoute un ballon", changements: ["ballon"], fiche: nil)])
            s0.schemas = [plan, Schema(name: "Autre plan")]
            let avantEcritures = s0.ecrituresTentees
            s0.mettrePlanALaCorbeille(plan.id)
            verifier(s0.ecrituresTentees == avantEcritures + 1, "mise à la corbeille : une seule écriture")
            let s1 = Store(url: f)
            verifier(s1.schemas.map(\.name) == ["Autre plan"] && s1.corbeillePlans.map(\.plan.id) == [plan.id], "après redémarrage : le plan est dans la corbeille, plus dans la liste")
            verifier(s1.corbeillePlans.first?.plan == plan, "dans la corbeille, le plan est entier (affaire, fil)")
            verifier(s1.resumeSuppressionPlan(plan.id)?.contains("Plan chaufferie") == true && s1.resumeSuppressionPlan(plan.id)?.contains("Client d'essai") == true,
                     "la confirmation donne le nom du plan et son affaire")
            s1.restaurerPlan(plan.id)
            let s2 = Store(url: f)
            verifier(s2.schemas.first { $0.id == plan.id } == plan && s2.corbeillePlans.isEmpty && s2.plans(deLAffaire: pa.id).map(\.id) == [plan.id],
                     "restauré : même identifiant, même affaire, même fil ; corbeille vide")
            s2.mettrePlanALaCorbeille(plan.id); s2.supprimerPlanDefinitivement(plan.id)
            let s3 = Store(url: f)
            verifier(s3.corbeillePlans.isEmpty && !s3.schemas.contains { $0.id == plan.id } && s3.schemas.count == 1, "suppression définitive (après confirmation) : le plan seul est effacé")
            // Ancien fichier sans corbeille des plans : lu sans rejet
            var j = (try? JSONSerialization.jsonObject(with: lireOctets(f) ?? Data())) as? [String: Any] ?? [:]
            j.removeValue(forKey: "corbeillePlans"); try? JSONSerialization.data(withJSONObject: j).write(to: f)
            let s4 = Store(url: f)
            verifier(s4.illisibles.isEmpty && s4.corbeillePlans.isEmpty && s4.schemas.count == 1, "ancien fichier (sans corbeille des plans) : lu sans rejet")
        }

        // P. Corbeille des plans électriques (issue 69) : même règle que les plans P&ID
        print("P · corbeille des plans électriques (issue 69)")
        do {
            let dir = racine.appendingPathComponent("p-corbeille-elec"); try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
            let f = dir.appendingPathComponent("donnees.json")
            let s0 = Store(url: f)
            let pe = PlanElecSauve(nom: "TGBT chaufferie", vue: "unifilaire", entree: "TGBT 3P 63 A (fictif)")
            let autre = PlanElecSauve(nom: "Câblage pompes", vue: "cablage", entree: "2 pompes (fictif)")
            s0.plansElec = [pe, autre]
            let avantEcritures = s0.ecrituresTentees
            s0.mettrePlanElecALaCorbeille(pe.id)
            verifier(s0.ecrituresTentees == avantEcritures + 1, "mise à la corbeille : une seule écriture")
            let s1 = Store(url: f)
            verifier(s1.plansElec.map(\.id) == [autre.id] && s1.corbeillePlansElec.map(\.plan) == [pe], "après redémarrage : le plan électrique est entier dans la corbeille, plus dans la liste")
            verifier(s1.resumeSuppressionPlanElec(pe.id)?.contains("TGBT chaufferie") == true && s1.resumeSuppressionPlanElec(pe.id)?.contains("unifilaire") == true,
                     "la confirmation donne le nom du plan et sa vue")
            s1.restaurerPlanElec(pe.id)
            let s2 = Store(url: f)
            verifier(s2.plansElec.first { $0.id == pe.id } == pe && s2.corbeillePlansElec.isEmpty, "restauré : même identifiant, même nom, même entrée ; corbeille vide")
            // Un plan de même nom et même vue enregistré entre-temps : le restauré ne doit pas se confondre avec lui
            s2.mettrePlanElecALaCorbeille(pe.id)
            let nouveau = PlanElecSauve(nom: "TGBT chaufferie", vue: "unifilaire", entree: "TGBT 3P 40 A (fictif)")
            s2.plansElec.append(nouveau)
            s2.restaurerPlanElec(pe.id)
            let s3 = Store(url: f)
            let restaure = s3.plansElec.first { $0.id == pe.id }
            verifier(restaure?.nom == "TGBT chaufferie (restauré)" && restaure?.entree == pe.entree && s3.plansElec.first { $0.id == nouveau.id } == nouveau,
                     "nom déjà pris : le restauré devient « TGBT chaufferie (restauré) », le nouveau reste intact")
            // Réouverture du restauré puis « Enregistrer » : le cœur redonne « TGBT chaufferie » ; c'est le restauré qui est mis à jour
            let avantMaj = s3.ecrituresTentees
            let id = s3.enregistrerPlanElec(nom: "TGBT chaufferie", vue: "unifilaire", entree: "TGBT 3P 80 A (fictif)",
                                            ouvert: PlanElecOuvert(id: pe.id, nomCoeur: "TGBT chaufferie"))
            verifier(s3.ecrituresTentees == avantMaj + 1, "mise à jour d'un plan électrique : une seule écriture")
            let s3b = Store(url: f)
            verifier(id == pe.id && s3b.plansElec.first { $0.id == pe.id }?.entree == "TGBT 3P 80 A (fictif)"
                     && s3b.plansElec.first { $0.id == pe.id }?.nom == "TGBT chaufferie (restauré)" && s3b.plansElec.first { $0.id == nouveau.id } == nouveau
                     && s3b.plansElec.count == 3,
                     "restauré rouvert puis réenregistré : il est mis à jour (nom gardé), le plan homonyme reste intact")
            // Le contenu rouvert donne un autre nom (autre tableau) : nouveau plan, le rouvert n'est pas écrasé
            let id2 = s3b.enregistrerPlanElec(nom: "TD atelier", vue: "unifilaire", entree: "TD 1P 32 A (fictif)",
                                              ouvert: PlanElecOuvert(id: pe.id, nomCoeur: "TGBT chaufferie"))
            verifier(id2 != pe.id && s3b.plansElec.first { $0.id == pe.id }?.entree == "TGBT 3P 80 A (fictif)" && s3b.plansElec.count == 4,
                     "autre nom donné par le cœur : nouveau plan, le plan rouvert n'est pas écrasé")
            s3b.mettrePlanElecALaCorbeille(id2); s3b.supprimerPlanElecDefinitivement(id2)
            s3b.mettrePlanElecALaCorbeille(autre.id); s3b.mettrePlanElecALaCorbeille(nouveau.id); s3b.supprimerPlanElecDefinitivement(nouveau.id)
            let s4 = Store(url: f)
            verifier(s4.corbeillePlansElec.map(\.plan) == [autre] && !s4.plansElec.contains { $0.id == nouveau.id } && s4.plansElec.count == 1,
                     "suppression définitive (après confirmation) : ce plan seul est effacé, l'autre reste dans la corbeille")
            s4.restaurerPlanElec(autre.id)
            var j = (try? JSONSerialization.jsonObject(with: lireOctets(f) ?? Data())) as? [String: Any] ?? [:]
            j.removeValue(forKey: "corbeillePlansElec"); try? JSONSerialization.data(withJSONObject: j).write(to: f)
            let s5 = Store(url: f)
            verifier(s5.illisibles.isEmpty && s5.corbeillePlansElec.isEmpty && s5.plansElec.count == 2, "ancien fichier (sans corbeille des plans électriques) : lu sans rejet")
        }

        // Q. Corbeille des calculs (issue 78) : restauré avec ses valeurs, ses indices A et B et les PDF d'origine ;
        //    les PDF émis ne sont jamais effacés (règle validée par Codex)
        print("Q · corbeille des calculs (issue 78)")
        do {
            let dir = racine.appendingPathComponent("q-corbeille-calculs"); try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
            let f = dir.appendingPathComponent("donnees.json")
            let s0 = Store(url: f)
            var p = Project(name: "Chaufferie lycée (fictive)"); p.clientCompany = "Client d'essai"
            let t0 = Date(timeIntervalSince1970: 1_780_100_000)
            var c = SavedCalc(calculatorID: "chauf.vase-expansion", title: "Vase chaufferie", values: ["v": .number(150)], indice: "A", date: t0, comment: "essai")
            p.calcs = [c]; s0.projects = [Project(name: "Autre affaire (fictive)"), p]   // une autre affaire : le calcul ne doit jamais y atterrir
            let calc = Catalog.calculator("chauf.vase-expansion")!
            func emettre(_ c: SavedCalc, le d: Date, vers nom: String) -> Emission? {
                let (_, inp, r) = ProjetOutils.calculer(c)!
                let pdf = NotePDF.data(calculator: calc, inputs: inp, result: r, ctx: .init(company: s0.header, affaire: s0.affaireDeNote(p.id), indice: c.indice, objet: c.title, comment: c.comment))
                return ProjetOutils.exporterEtEmettre(vers: dir.appendingPathComponent(nom), pdf: pdf, resultat: r, objet: c.title, indice: c.indice, saisies: c.values,
                                                      commentaire: c.comment, calcul: c.id, dans: p.id, store: s0, le: d)
            }
            let eA = emettre(c, le: t0.addingTimeInterval(10), vers: "A.pdf")
            c.indice = "B"; c.values["v"] = .number(220); s0.save(calc: c, in: p.id)
            let eB = emettre(c, le: t0.addingTimeInterval(20), vers: "B.pdf")
            let avant = s0.savedCalc(c.id, in: p.id)
            let octets = [eA, eB].map { $0.flatMap { lireOctets(dir.appendingPathComponent($0.archive)) } }
            verifier(eA != nil && eB != nil && avant?.emissions?.map(\.indice) == ["A", "B"] && octets.allSatisfy { $0 != nil }, "calcul fictif émis aux indices A puis B : deux PDF archivés")
            func pdfIntacts() -> Bool {
                zip([eA, eB], octets).allSatisfy { e, d in e.flatMap { lireOctets(dir.appendingPathComponent($0.archive)) } == d && d.map { Store.empreinte($0) } == e?.empreinte }
            }
            let n0 = s0.ecrituresTentees
            s0.mettreCalculALaCorbeille(c.id, de: p.id)
            verifier(s0.ecrituresTentees == n0 + 1, "mise à la corbeille : une seule écriture")
            let s1 = Store(url: f)
            verifier(avant != nil && s1.project(p.id)?.calcs.isEmpty == true && s1.corbeilleCalculs.map(\.calcul) == [avant].compactMap { $0 } && s1.corbeilleCalculs.first?.projet == p.id,
                     "après redémarrage : le calcul est entier dans la corbeille (valeurs, indice B, historique A et B), plus dans l'affaire")
            verifier(pdfIntacts(), "à la corbeille : les deux PDF émis sont intacts")
            let resume = s1.resumeSuppressionCalcul(c.id) ?? ""
            verifier(resume.contains("Vase chaufferie") && resume.contains("Chaufferie lycée") && resume.contains("Les 2 notes émises (PDF) restent dans le dossier des émissions"),
                     "la confirmation donne le titre, l'affaire et dit que les 2 notes émises restent")
            // Affaire à la corbeille : restauration refusée, rien ne change
            s1.mettreALaCorbeille(p.id)
            let refus = s1.restaurerCalcul(c.id)
            verifier(refus?.contains("restaurez d'abord l'affaire") == true && s1.corbeilleCalculs.count == 1 && s1.corbeille.count == 1,
                     "affaire dans la corbeille : restauration refusée (« \(refus ?? "") »), rien ne change")
            s1.restaurer(p.id)
            verifier(s1.restaurerCalcul(c.id) == nil, "affaire restaurée : le calcul se restaure")
            let s2 = Store(url: f)
            let rc = s2.savedCalc(c.id, in: p.id)
            verifier(rc == avant && s2.corbeilleCalculs.isEmpty && s2.projects.allSatisfy { $0.id == p.id || $0.calcs.isEmpty }, "restauré : même identifiant, mêmes valeurs, indice B, historique A et B ; corbeille vide")
            let piece = s2.project(p.id).flatMap { ProjetOutils.pieces($0, archives: s2.dossierDonnees).first }
            verifier(piece?.archive == octets[1] && piece?.etatEmission?.alerte == false && pdfIntacts(),
                     "restauré : le dossier joint le PDF d'origine de l'indice B, sans écart (« \(piece?.etatEmission?.texte ?? "") »)")
            // Confirmation de suppression d'une affaire : elle dit aussi que les notes émises restent
            s2.mettreALaCorbeille(p.id)
            verifier(s2.resumeSuppression(p.id)?.contains("Les 2 notes émises (PDF) restent") == true, "confirmation de suppression de l'affaire : les 2 notes émises restent")
            s2.restaurer(p.id)
            // Variante : jamais émise, donc sans historique
            let v = (rc ?? c).variante()
            s2.save(calc: v, in: p.id)
            let pv = s2.project(p.id).flatMap { ProjetOutils.pieces($0, archives: s2.dossierDonnees).first { $0.calcul.id == v.id } }
            verifier(v.id != c.id && v.emissions == nil && s2.savedCalc(v.id, in: p.id)?.emissions == nil && pv?.archive == nil && pv?.etatEmission == nil,
                     "variante : nouvel identifiant, aucun historique d'émissions, aucune note de l'original jointe")
            // Suppression définitive : le calcul est effacé, les PDF émis restent
            s2.mettreCalculALaCorbeille(c.id, de: p.id); s2.mettreCalculALaCorbeille(v.id, de: p.id); s2.supprimerCalculDefinitivement(c.id)
            let s3 = Store(url: f)
            verifier(s3.corbeilleCalculs.map(\.id) == [v.id] && s3.savedCalc(c.id, in: p.id) == nil && pdfIntacts(),
                     "suppression définitive : ce calcul seul est effacé, les deux PDF émis restent intacts")
            // Affaire supprimée définitivement : son calcul retiré reste, restauration refusée, suppression possible
            s3.mettreALaCorbeille(p.id); s3.supprimerDefinitivement(p.id)
            let refus2 = s3.restaurerCalcul(v.id)
            verifier(refus2?.contains("supprimée définitivement") == true && s3.corbeilleCalculs.count == 1 && s3.corbeilleCalculs.first.map(s3.affaireDuCalculRetire) == "affaire supprimée",
                     "affaire supprimée définitivement : le calcul reste dans la corbeille, restauration refusée")
            s3.supprimerCalculDefinitivement(v.id)
            verifier(s3.corbeilleCalculs.isEmpty && pdfIntacts(), "puis supprimé définitivement ; les PDF émis toujours là")
            // Ancien fichier sans corbeille des calculs
            s3.projects = [Project(name: "Autre (fictive)")]
            var j = (try? JSONSerialization.jsonObject(with: lireOctets(f) ?? Data())) as? [String: Any] ?? [:]
            j.removeValue(forKey: "corbeilleCalculs"); try? JSONSerialization.data(withJSONObject: j).write(to: f)
            let s4 = Store(url: f)
            verifier(s4.illisibles.isEmpty && s4.corbeilleCalculs.isEmpty && s4.projects.map(\.name) == ["Autre (fictive)"], "ancien fichier (sans corbeille des calculs) : lu sans rejet")
        }

        // E. Fichier réel du poste : seulement lu, pour vérifier qu'il ne passerait pas en récupération
        print("R · échange d'affaire avec Virex Windows (L03)")
        do {
            func dossier(_ nom: String) -> URL { let d = racine.appendingPathComponent(nom); try? FileManager.default.createDirectory(at: d, withIntermediateDirectories: true); return d }
            func nbPdf(_ d: URL) -> Int {   // fichiers PDF seulement (un dossier nommé « .pdf » ne compte pas)
                let e = d.appendingPathComponent("emissions")
                return (FileManager.default.enumerator(atPath: e.path)?.allObjects as? [String] ?? []).filter { n in
                    var dossier: ObjCBool = false
                    return n.hasSuffix(".pdf") && FileManager.default.fileExists(atPath: e.appendingPathComponent(n).path, isDirectory: &dossier) && !dossier.boolValue
                }.count
            }
            // Affaire fictive déterministe (identifiants et dates fixes) : le même fichier sert à l'aller-retour avec Windows
            let src = dossier("r-echange-source"), fs = src.appendingPathComponent("donnees.json")
            let s0 = Store(url: fs)
            let t0 = Date(timeIntervalSince1970: 1_780_400_000)
            var p = Project(name: "Réseau de chaleur essai (fictif)")
            p.id = UUID(uuidString: "A1B2C3D4-0000-4000-8000-000000000001")!; p.kind = .commercial; p.site = "Zone test"; p.client = "Client test"
            p.clientCompany = "Société fictive"; p.contactName = "Contact fictif"; p.contactRole = "Chargé d'affaires"; p.created = t0
            p.lieu = LieuMaison(libelle: "1 rue de l'Essai, Ville fictive", lon: 2.35, lat: 48.85, pays: "FR", departement: "75")
            p.logoPNG = Data("LOGO-PNG-TEMOIN".utf8)
            var c = SavedCalc(calculatorID: "chauf.vase-expansion", title: "Vase réseau", values: ["v": .number(300), "case-essai": .bool(true), "note-essai": .text("texte")],
                              indice: "A", date: t0, comment: "essai R")
            c.id = UUID(uuidString: "A1B2C3D4-0000-4000-8000-000000000002")!
            var v = SavedCalc(calculatorID: "chauf.vase-expansion", title: "Vase réseau (variante)", values: ["v": .number(450)], indice: "A", date: t0.addingTimeInterval(60))
            v.id = UUID(uuidString: "A1B2C3D4-0000-4000-8000-000000000003")!
            p.calcs = [c, v]
            var plan = Schema(name: "Plan essai"); plan.id = UUID(uuidString: "A1B2C3D4-0000-4000-8000-000000000004")!; plan.created = t0.addingTimeInterval(120); plan.affaire = p.id
            if let g = PidJSON.decode(PidJSON.call("pid.generate", nil, ["texte": "chaudière gaz 24 kW, 2 radiateurs"]).flatMap { ($0 as? [String: Any])?["schema"] }) {
                plan.items = g.items; plan.pipes = g.pipes; plan.nomenclature = g.nomenclature
            }
            plan.fil = FilPlan(texte: "chaudière gaz 24 kW, 2 radiateurs")
            s0.projects = [p]; s0.schemas = [Schema(name: "Plan hors affaire (fictif)"), plan]
            func emettre(_ x: SavedCalc, _ temoin: String, le d: Date) -> Emission? {
                let (_, _, r) = ProjetOutils.calculer(x)!
                let figes = r.keyResults.map { ResultatFige(label: $0.label, value: $0.value, unit: $0.unit, principal: $0.highlight) }
                if case .success(let e) = s0.emettre(pdf: Data(temoin.utf8), resultats: figes, statut: r.error != nil ? "impossible" : r.globalStatus.label, objet: x.title,
                                                     indice: x.indice, saisies: x.values, commentaire: x.comment, calcul: x.id, dans: p.id, le: d) { return e }
                return nil
            }
            let eA = emettre(c, "%PDF témoin R : indice A", le: t0.addingTimeInterval(10))
            c.indice = "B"; c.values["v"] = .number(350); s0.save(calc: c, in: p.id)
            let eB = emettre(c, "%PDF témoin R : indice B", le: t0.addingTimeInterval(20))
            c.indice = "C"; s0.save(calc: c, in: p.id)   // C n'est pas émis : B reste la dernière émission
            let texte = (try? s0.exporterAffaire(p.id).get()) ?? ""
            verifier(eA != nil && eB != nil && !texte.isEmpty && !plan.items.isEmpty, "export de l'affaire fictive (2 calculs, 2 notes émises, 1 plan dessiné)")
            let planExporte = ((try? JSONSerialization.jsonObject(with: Data(texte.utf8))) as? [String: Any])?["plans"] as? [[String: Any]]
            let pidExporte = (planExporte?.first?["pid"] as? String).flatMap { try? JSONSerialization.jsonObject(with: Data($0.utf8)) } as? [String: Any]
            verifier(pidExporte != nil && pidExporte?["affaire"] == nil && (pidExporte?["items"] as? [Any])?.isEmpty == false,
                     "le plan voyage sans son lien d'affaire propre au Mac (le schéma du cœur seulement)")
            try? texte.write(to: racine.appendingPathComponent("r-affaire-mac" + EchangeAffaire.extensionFichier), atomically: true, encoding: .utf8)
            /// Affaire comparable : tout sauf le chemin des archives (propre à chaque poste) ; plans de l'affaire compris.
            func fige(_ s: Store, _ id: UUID) -> Data? {
                guard var q = s.project(id) else { return nil }
                for i in q.calcs.indices { q.calcs[i].emissions = q.calcs[i].emissions?.map { var e = $0; e.archive = ""; return e } }
                let enc = JSONEncoder(); enc.outputFormatting = [.sortedKeys]
                // `echange` (ce qu'un plan importé gardait pour le prochain export) n'est pas le plan : l'égalité des fichiers le vérifie à part
                return try? enc.encode(["projet": try enc.encode(q), "plans": try enc.encode(s.plans(deLAffaire: id).map { var x = $0; x.echange = nil; return x })])
            }
            let avant = fige(s0, p.id)
            let pdfB = ProjetOutils.pieces(s0.project(p.id)!, archives: s0.dossierDonnees).first { $0.calcul.id == c.id }?.archive
            func sansExport(_ t: String) -> String {
                var o = (try? JSONSerialization.jsonObject(with: Data(t.utf8))) as? [String: Any] ?? [:]
                o["exporteLe"] = nil; o["application"] = nil
                return (try? JSONSerialization.data(withJSONObject: o, options: [.sortedKeys])).map { String(decoding: $0, as: UTF8.self) } ?? ""
            }

            let dst = dossier("r-echange-destination"), fd = dst.appendingPathComponent("donnees.json")
            let s1 = Store(url: fd); _ = s1.addProject("Affaire déjà là (fictive)")
            var n0 = s1.ecrituresTentees
            let r1 = s1.importerAffaire(texte)
            verifier((try? r1.get()) == p.id && s1.ecrituresTentees == n0 + 1 && nbPdf(dst) == 2, "import : une seule écriture, 2 PDF réarchivés \((try? r1.get()) == nil ? "\(r1)" : "")")
            let s2 = Store(url: fd)
            verifier(avant != nil && fige(s2, p.id) == avant, "après redémarrage : affaire identique (identifiants, valeurs, indices, dates, lieu, logo, émissions, plan)")
            let pc = s2.project(p.id).map { ProjetOutils.pieces($0, archives: s2.dossierDonnees) }?.first { $0.calcul.id == c.id }
            let pv = s2.project(p.id).map { ProjetOutils.pieces($0, archives: s2.dossierDonnees) }?.first { $0.calcul.id == v.id }
            verifier(pc?.archive != nil && pc?.archive == pdfB && pc?.emission?.indice == "B" && pc?.calcul.indice == "C",
                     "calcul importé : joint le PDF émis B à l'octet près ; l'indice C reste non émis")
            verifier(pv != nil && pv?.archive == nil && pv?.emission == nil, "variante importée : aucune note émise, aucune note de l'original jointe")
            verifier(s2.projects.count == 2 && s2.projects.contains { $0.name == "Affaire déjà là (fictive)" }, "l'affaire déjà présente est intacte")
            func refus(_ r: Result<UUID, Error>) -> String { if case .failure(let e) = r { return e.localizedDescription }; return "" }
            var octetsF = lireOctets(fd); n0 = s2.ecrituresTentees
            let rDeja = refus(s2.importerAffaire(texte))
            verifier(rDeja.contains("déjà dans Virex") && rDeja.contains("Réseau de chaleur essai") && s2.ecrituresTentees == n0 && lireOctets(fd) == octetsF && nbPdf(dst) == 2,
                     "même affaire réimportée : refusée sans rien écrire (« \(rDeja) »)")
            verifier(texte.contains(p.id.uuidString.lowercased()) && !texte.contains(p.id.uuidString), "identifiants exportés en minuscules (comme sous Windows)")
            let majus = texte.replacingOccurrences(of: p.id.uuidString.lowercased(), with: p.id.uuidString)
            let rMaj = refus(s2.importerAffaire(majus))
            verifier(majus != texte && rMaj.contains("déjà dans Virex") && lireOctets(fd) == octetsF, "même affaire, identifiant écrit en majuscules : refusée")
            s2.mettreALaCorbeille(p.id); octetsF = lireOctets(fd); n0 = s2.ecrituresTentees
            let rCorb = refus(s2.importerAffaire(texte))
            verifier(rCorb.contains("dans la corbeille") && s2.ecrituresTentees == n0 && lireOctets(fd) == octetsF && nbPdf(dst) == 2, "affaire dans la corbeille : import refusé sans rien écrire")
            s2.restaurer(p.id); octetsF = lireOctets(fd); n0 = s2.ecrituresTentees
            func modifie(_ f: (inout [String: Any]) -> Void) -> String {
                var o = (try? JSONSerialization.jsonObject(with: Data(texte.utf8))) as? [String: Any] ?? [:]; f(&o)
                return (try? JSONSerialization.data(withJSONObject: o)).map { String(decoding: $0, as: UTF8.self) } ?? ""
            }
            func nouvelId(_ o: inout [String: Any], calculs: Bool = false) {
                var po = o["projet"] as? [String: Any] ?? [:]; po["id"] = UUID().uuidString; o["projet"] = po
                if calculs { o["calculs"] = (o["calculs"] as? [[String: Any]] ?? []).map { var x = $0; x["id"] = UUID().uuidString; return x } }
            }
            let rCalc = refus(s2.importerAffaire(modifie { nouvelId(&$0) }))
            verifier(rCalc.contains("le calcul « Vase réseau »") && s2.ecrituresTentees == n0 && lireOctets(fd) == octetsF, "calcul déjà présent sous une autre affaire : refusé sans rien écrire (« \(rCalc) »)")
            let rPlan = refus(s2.importerAffaire(modifie { nouvelId(&$0, calculs: true) }))
            verifier(rPlan.contains("le plan « Plan essai »") && s2.ecrituresTentees == n0 && lireOctets(fd) == octetsF, "plan déjà présent sous une autre affaire : refusé sans rien écrire (« \(rPlan) »)")
            let rFutur = refus(s2.importerAffaire(modifie { $0["version"] = 2 }))
            let rAltere = refus(s2.importerAffaire(modifie { o in
                nouvelId(&o, calculs: true)
                var cs = o["calculs"] as? [[String: Any]] ?? []
                guard var es = cs.first?["emissions"] as? [[String: Any]], !es.isEmpty else { return }
                es[0]["pdf"] = Data("%PDF modifié".utf8).base64EncodedString(); cs[0]["emissions"] = es; o["calculs"] = cs
            }))
            verifier(rFutur.contains("version plus récente") && rAltere.contains("altéré") && lireOctets(fd) == octetsF && nbPdf(dst) == 2,
                     "version future et PDF altéré : refusés sans rien écrire (« \(rFutur) » ; « \(rAltere) »)")
            // Écriture refusée : rien ne reste
            let neuf = dossier("r-echange-ecriture-refusee"), fn = neuf.appendingPathComponent("donnees.json")
            let s3 = Store(url: fn); _ = s3.addProject("Témoin (fictif)")
            try? FileManager.default.removeItem(at: fn)   // donnees.json devient un dossier : l'écriture échoue
            try? FileManager.default.createDirectory(at: fn.appendingPathComponent("bloque"), withIntermediateDirectories: true)
            let rEcr = refus(s3.importerAffaire(texte))
            let pdfsNeuf = nbPdf(neuf)
            verifier(rEcr.contains("Rien n'est importé") && pdfsNeuf == 0 && s3.project(p.id) == nil && !s3.schemas.contains { $0.id == plan.id },
                     "écriture refusée : import annulé, aucun PDF laissé, affaire et plan absents (« \(rEcr) »)")
            // Archivage impossible pour la 2e note : la 1re est retirée
            let arch = dossier("r-echange-archive-refusee"), fa = arch.appendingPathComponent("donnees.json")
            let s4 = Store(url: fa); _ = s4.addProject("Témoin (fictif)")
            let fmt = DateFormatter(); fmt.locale = Locale(identifier: "en_US_POSIX"); fmt.dateFormat = "yyyyMMdd-HHmmss-SSS"
            // Les 50 noms possibles de la note B sont pris par des dossiers : son archivage échoue après celui de la note A
            let baseB = "emissions/\(p.id.uuidString.prefix(8))/\(c.id.uuidString.prefix(8))-indB-\(fmt.string(from: t0.addingTimeInterval(20)))"
            for n in 1...50 { try? FileManager.default.createDirectory(at: arch.appendingPathComponent(baseB + (n == 1 ? "" : "-\(n)") + ".pdf"), withIntermediateDirectories: true) }
            let rArch = refus(s4.importerAffaire(texte))
            verifier(rArch.contains("archive des notes émises impossible") && nbPdf(arch) == 0 && Store(url: fa).project(p.id) == nil,
                     "archivage refusé au milieu : la note déjà archivée est retirée, affaire absente (« \(rArch) »)")
            // Données en récupération : import refusé
            let rec = dossier("r-echange-recuperation"), fr = rec.appendingPathComponent("donnees.json")
            try? Data(#"{"company":{},"projects":[{"id":"pas-un-uuid","name":"Abîmée"}]}"#.utf8).write(to: fr)
            let s5 = Store(url: fr); let octetsR = lireOctets(fr)
            let rRec = refus(s5.importerAffaire(texte))
            verifier(s5.enRecuperation && rRec.contains("récupération") && lireOctets(fr) == octetsR && nbPdf(rec) == 0, "données en récupération : import refusé, rien d'écrit (« \(rRec) »)")
            // Réexport après import : même fichier (hors date d'export)
            let texte2 = (try? Store(url: fd).exporterAffaire(p.id).get()) ?? ""
            verifier(!texte2.isEmpty && sansExport(texte2) == sansExport(texte), "réexport après import : fichier identique à l'original (hors date d'export)")
            // Archive émise manquante : export refusé
            if let a = eA { try? FileManager.default.removeItem(at: src.appendingPathComponent(a.archive)) }
            let rManque: String = { if case .failure(let e) = s0.exporterAffaire(p.id) { return e.localizedDescription }; return "" }()
            verifier(rManque.contains("introuvable ou altérée"), "note émise introuvable : export refusé (« \(rManque) »)")
            // Retour d'un fichier exporté par Windows après import du fichier Mac (aller-retour Mac → Windows → Mac). Les deux fichiers sont fournis :
            // VIREX_ALLER_MAC (le fichier envoyé, r-affaire-mac.virex-affaire.json d'un essai Mac) et VIREX_RETOUR_WINDOWS (celui que Windows rend).
            let env = ProcessInfo.processInfo.environment
            if let ca = env["VIREX_ALLER_MAC"], let cr = env["VIREX_RETOUR_WINDOWS"],
               let aller = try? String(contentsOfFile: ca, encoding: .utf8), let retour = try? String(contentsOfFile: cr, encoding: .utf8) {
                let da = dossier("r-echange-aller"), dw = dossier("r-echange-retour-windows")
                let sa = Store(url: da.appendingPathComponent("donnees.json")), sw = Store(url: dw.appendingPathComponent("donnees.json"))
                let ra = sa.importerAffaire(aller), rw = sw.importerAffaire(retour)
                let ida = try? ra.get(), idw = try? rw.get()
                verifier(ida != nil && ida == idw && fige(sa, ida!) == fige(sw, idw!) && nbPdf(dw) == 2,
                         "retour de Windows : affaire identique à l'aller (indices A, B, C non émis, variante, plan, lieu, logo) \(idw == nil ? "\(rw)" : "")")
                let pieces = { (s: Store, id: UUID?) in s.project(id).map { ProjetOutils.pieces($0, archives: s.dossierDonnees) } ?? [] }
                let pdfAller = pieces(sa, ida).compactMap(\.archive), pdfRetour = pieces(sw, idw).compactMap(\.archive)
                verifier(!pdfAller.isEmpty && pdfAller == pdfRetour && sansExport(retour) == sansExport(aller),
                         "retour de Windows : notes émises à l'octet près, fichier identique à l'aller (hors date et application)")
            } else { print("  info   aller-retour Windows : VIREX_ALLER_MAC et VIREX_RETOUR_WINDOWS non fournis") }
            // Trajet inverse : fichier exporté par Windows (VIREX_ALLER_WINDOWS) importé ici puis réexporté dans retour-mac.virex-affaire.json
            if let cw = env["VIREX_ALLER_WINDOWS"], let allerW = try? String(contentsOfFile: cw, encoding: .utf8) {
                let dw = dossier("r-echange-depuis-windows"), sw = Store(url: dw.appendingPathComponent("donnees.json"))
                let rw = sw.importerAffaire(allerW)
                let idw = try? rw.get()
                let sw2 = Store(url: dw.appendingPathComponent("donnees.json"))   // après redémarrage
                let planW = idw.flatMap { sw2.plans(deLAffaire: $0).first }
                verifier(idw != nil && planW?.echange?.cartouche == "aucun" && planW?.echange?.texte.contains("texte Windows") == true && planW?.echange?.date.hasSuffix(".123Z") == true
                         && !(planW?.items.isEmpty ?? true),
                         "fichier de Windows importé : plan dessiné, texte, cartouche et date gardés \(idw == nil ? "\(rw)" : "")")
                let retourM = idw.flatMap { try? sw2.exporterAffaire($0).get() } ?? ""
                try? retourM.write(to: racine.appendingPathComponent("retour-mac" + EchangeAffaire.extensionFichier), atomically: true, encoding: .utf8)
                verifier(!retourM.isEmpty && sansExport(retourM) == sansExport(allerW), "réexport vers Windows : identique au fichier de Windows (hors date et application)")
                // Plan seulement renommé sur ce Mac : le schéma exporté porte le nouveau nom
                func pidExporte(_ t: String) -> String? { (((try? JSONSerialization.jsonObject(with: Data(t.utf8))) as? [String: Any])?["plans"] as? [[String: Any]])?.first?["pid"] as? String }
                if let pl = planW, let k = sw2.schemas.firstIndex(where: { $0.id == pl.id }) {
                    sw2.schemas[k].name = "Plan renommé sur Mac"
                    let renomme = idw.flatMap { try? sw2.exporterAffaire($0).get() } ?? ""
                    let nomPid = pidExporte(renomme).flatMap { try? JSONSerialization.jsonObject(with: Data($0.utf8)) } as? [String: Any]
                    let titre = (((try? JSONSerialization.jsonObject(with: Data(renomme.utf8))) as? [String: Any])?["plans"] as? [[String: Any]])?.first?["titre"] as? String
                    verifier(nomPid?["name"] as? String == "Plan renommé sur Mac" && titre == "Plan renommé sur Mac", "plan seulement renommé sur le Mac : le schéma exporté porte le nouveau nom")
                } else { verifier(false, "plan renommé sur le Mac : plan introuvable") }
                // Plan modifié sur ce Mac après l'import : il repart réécrit (avec la modification), plus avec le texte d'origine
                if let pl = planW, let k = sw2.schemas.firstIndex(where: { $0.id == pl.id }), !sw2.schemas[k].items.isEmpty {
                    sw2.schemas[k].items[0].x += 40
                    let x0 = sw2.schemas[k].items[0].x
                    let apres = idw.flatMap { try? sw2.exporterAffaire($0).get() } ?? ""
                    let pidApres = (((try? JSONSerialization.jsonObject(with: Data(apres.utf8))) as? [String: Any])?["plans"] as? [[String: Any]])?.first?["pid"] as? String
                    let lu = pidApres.flatMap { EchangeAffaire.schema($0, id: pl.id, affaire: idw!) }
                    let pidAvant = (((try? JSONSerialization.jsonObject(with: Data(allerW.utf8))) as? [String: Any])?["plans"] as? [[String: Any]])?.first?["pid"] as? String
                    verifier(pidApres != nil && pidApres != pidAvant && lu?.items.first?.x == x0, "plan modifié sur le Mac : il repart réécrit, avec la modification")
                } else { verifier(false, "plan modifié sur le Mac : plan introuvable") }
            } else { print("  info   aller-retour Windows → Mac : VIREX_ALLER_WINDOWS non fourni") }
        }

        // S. V-17 dans une affaire importée : une longueur négative garde la pièce et son motif, avec ou sans note émise jointe
        print("S · longueur négative dans une affaire importée (V-17)")
        do {
            func dossierS(_ nom: String) -> URL { let d = racine.appendingPathComponent(nom); try? FileManager.default.createDirectory(at: d, withIntermediateDirectories: true); return d }
            let s0 = Store(url: dossierS("s-v17-source").appendingPathComponent("donnees.json"))
            let p = s0.addProject("Réseau essai V-17 (fictif)")
            var c = SavedCalc(calculatorID: "plomb.perte-charge", title: "Tronçon essai", values: ["longueur": .number(25)], indice: "A", date: Date())
            s0.save(calc: c, in: p.id)
            let (_, _, r) = ProjetOutils.calculer(c)!
            let figes = r.keyResults.map { ResultatFige(label: $0.label, value: $0.value, unit: $0.unit, principal: $0.highlight) }
            let e = try? s0.emettre(pdf: Data("%PDF témoin : tronçon à 25 m".utf8), resultats: figes, statut: r.globalStatus.label, objet: c.title,
                                    indice: c.indice, saisies: c.values, commentaire: c.comment, calcul: c.id, dans: p.id, le: Date()).get()
            let texte = (try? s0.exporterAffaire(p.id).get()) ?? ""
            let s1 = Store(url: dossierS("s-v17-destination").appendingPathComponent("donnees.json"))
            let importe = (try? s1.importerAffaire(texte).get()) != nil
            c = s1.project(p.id)?.calcs.first ?? c
            c.values["longueur"] = .number(-1); s1.save(calc: c, in: p.id)
            let avec = s1.project(p.id).map { ProjetOutils.pieces($0, archives: s1.dossierDonnees) }?.first
            verifier(e != nil && importe && avec?.archive != nil && avec?.principalTexte.contains("3,364") == true
                     && avec?.etatEmission?.texte.contains("aujourd'hui, calcul impossible : La longueur développée doit être positive ou nulle.") == true,
                     "note émise jointe : résultat émis gardé (\(avec?.principalTexte ?? "")), motif dans l'écart (\(avec?.etatEmission?.texte ?? ""))")
            if let em = avec?.emission { try? FileManager.default.removeItem(at: s1.dossierDonnees.appendingPathComponent(em.archive)) }
            let sans = s1.project(p.id).map { ProjetOutils.pieces($0, archives: s1.dossierDonnees) }?.first
            verifier(sans != nil && sans?.archive == nil && sans?.motif == "calcul impossible : La longueur développée doit être positive ou nulle.",
                     "sans archive : la pièce reste, avec son motif (\(sans?.motif ?? ""))")
        }

        // T. V-03 : note émise avant le bilan d'eau (ancienne clé « Eau ajoutée ») importée et jointe ; l'écart est signalé, l'ancien chiffre reste
        print("T · note émise avant V-03, importée (bilan d'eau)")
        do {
            func dossierT(_ nom: String) -> URL { let d = racine.appendingPathComponent(nom); try? FileManager.default.createDirectory(at: d, withIntermediateDirectories: true); return d }
            let s0 = Store(url: dossierT("t-v03-source").appendingPathComponent("donnees.json"))
            let p = s0.addProject("CTA essai V-03 (fictive)")
            let c = SavedCalc(calculatorID: "vent.evolutions-air", title: "CTA essai", values: [:], indice: "A", date: Date())
            s0.save(calc: c, in: p.id)
            let (_, _, r) = ProjetOutils.calculer(c)!
            var anciens = r.keyResults.filter { !$0.label.hasPrefix("Eau injectée") && $0.label != "Condensats" }
                .map { ResultatFige(label: $0.label, value: $0.value, unit: $0.unit, principal: $0.highlight) }
            anciens.insert(ResultatFige(label: "Eau ajoutée (+) / condensée (−)", value: "6,59", unit: "kg/h", principal: false), at: 3)
            let octets = Data("%PDF témoin : note CTA d'avant V-03".utf8)
            let e = try? s0.emettre(pdf: octets, resultats: anciens, statut: r.globalStatus.label, objet: c.title, indice: c.indice, saisies: c.values,
                                    commentaire: c.comment, calcul: c.id, dans: p.id, le: Date()).get()
            let texte = (try? s0.exporterAffaire(p.id).get()) ?? ""
            let s1 = Store(url: dossierT("t-v03-destination").appendingPathComponent("donnees.json"))
            _ = s1.importerAffaire(texte)
            let pc = s1.project(p.id).map { ProjetOutils.pieces($0, archives: s1.dossierDonnees) }?.first
            verifier(e != nil && pc?.archive == octets && pc?.emission?.resultats.contains { $0.label == "Eau ajoutée (+) / condensée (−)" && $0.value == "6,59" } == true
                     && pc?.etatEmission?.alerte == true && pc?.etatEmission?.texte.contains("diffère de l'émission") == true && pc?.etatEmission?.texte.contains("résultats") == true,
                     "note d'avant V-03 : PDF joint à l'octet près, ancien résultat d'eau gardé, écart signalé (\(pc?.etatEmission?.texte ?? ""))")
        }

        print("E · fichier réel (lecture seule)")
        if let d = try? Data(contentsOf: Store.urlParDefaut) {
            if let l = Store.lire(d) {
                print("  info   \(l.projects?.count ?? 0) affaire(s), \(l.schemas?.count ?? 0) schéma(s), \(l.plansElec?.count ?? 0) plan(s) électrique(s), \(l.gardes.count) élément(s) déjà gardé(s) de côté")
                verifier(l.rejets.isEmpty, l.rejets.isEmpty ? "aucun élément rejeté" : "éléments rejetés : " + l.rejets.map { "\($0.collection)[\($0.position)]" }.joined(separator: ", "))
            } else { verifier(false, "le fichier réel n'est pas un objet JSON") }
        } else { print("  info   pas de fichier réel sur ce poste") }

        print(echecs == 0 ? "Essai des données : tout est conforme." : "Essai des données : \(echecs) échec(s).")
        exit(echecs == 0 ? 0 : 1)
    }
}
