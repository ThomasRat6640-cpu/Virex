import AppKit
import PDFKit

// Lecture d'un plan papier (photo, scan, PDF) par l'IA embarquée de l'app : sans clé, sans internet, le plan ne sort pas du Mac.
// Tout le travail est fait par le cœur commun (core/Ia.cs) ; ici on prépare seulement l'image.

enum PlanPapier {
    struct Lecture { var description: String; var aVerifier: [String] }
    struct Erreur: LocalizedError { var errorDescription: String? }

    /// Image JPEG du plan, réduite. Pour un PDF : sa première page.
    static func jpeg(_ fichier: URL) throws -> Data {
        let img: NSImage?
        if fichier.pathExtension.lowercased() == "pdf" {
            let doc = PDFDocument(url: fichier)             // gardé en vie pendant le dessin de la page
            img = withExtendedLifetime(doc) { doc?.page(at: 0).map { $0.thumbnail(of: CGSize(width: 2400, height: 2400), for: .mediaBox) } }
        } else { img = NSImage(contentsOf: fichier) }
        guard let img, let cg = img.cgImage(forProposedRect: nil, context: nil, hints: nil) else {
            throw Erreur(errorDescription: "Impossible de lire ce fichier. Choisissez une photo (JPEG, PNG, HEIC) ou un PDF.")
        }
        // Une photo de téléphone est réduite à 2 400 points de côté : assez pour lire un plan, plus léger à envoyer.
        let k = min(1, 2400 / CGFloat(max(cg.width, cg.height)))
        let w = Int(CGFloat(cg.width) * k), h = Int(CGFloat(cg.height) * k)
        guard let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: w, pixelsHigh: h, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
                                         colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0), let ctx = NSGraphicsContext(bitmapImageRep: rep) else {
            throw Erreur(errorDescription: "Impossible de préparer l'image.")
        }
        ctx.cgContext.setFillColor(NSColor.white.cgColor); ctx.cgContext.fill(CGRect(x: 0, y: 0, width: w, height: h))
        ctx.cgContext.interpolationQuality = .high
        ctx.cgContext.draw(cg, in: CGRect(x: 0, y: 0, width: w, height: h))
        guard let jpeg = rep.representation(using: .jpeg, properties: [.compressionFactor: 0.85]) else { throw Erreur(errorDescription: "Impossible de préparer l'image.") }
        return jpeg
    }

    /// Sépare une réponse en mots (description + « À vérifier ») : fait par le cœur (core/Ia.cs).
    static func decouper(_ texte: String) throws -> Lecture {
        let r = CoreBridge.call(["op": "ia.decouper", "texte": texte]) ?? [:]
        if let e = r["erreur"] as? String { throw Erreur(errorDescription: e) }
        return lecture(r)
    }

    private static func lecture(_ r: [String: Any]) -> Lecture { Lecture(description: r["description"] as? String ?? "", aVerifier: r["aVerifier"] as? [String] ?? []) }
    private static func schema(_ r: [String: Any]) -> (Schema, SchemaGenerator.Comprehension) {
        let c = r["comprehension"] as? [String: Any] ?? [:]
        return (PidJSON.decode(r["schema"]) ?? Schema(name: "Schéma"),
                SchemaGenerator.Comprehension(lignes: c["lignes"] as? [String] ?? [], hypotheses: c["hypotheses"] as? [String] ?? [], questions: c["questions"] as? [String] ?? []))
    }

    /// L'IA range la description dans une fiche (générateurs, découplage, circuits, eau chaude) ; le cœur compose et trace le schéma.
    static func composer(_ description: String) async throws -> (Schema, SchemaGenerator.Comprehension) {
        let r = try await MoteurIA.appeler("ia.composer", ["texte": description, "nom": String(description.prefix(60))])
        var (s, c) = schema(r)
        s.fil = FilPlan(texte: description, ficheInitiale: texteJSON(r["fiche"]))
        return (s, c)
    }

    /// Fil du plan : la fiche actuelle et la demande → le plan modifié par le cœur, seulement ce que la demande dit.
    /// Réponse de l'IA à une demande du fil : le plan modifié, ou une question quand la demande est floue (le plan ne change pas).
    enum ReponseFil { case modifie(Schema, [String], String?); case question(String) }

    /// Plan sans fiche (dessiné avant le fil, ou sans l'IA) : l'IA range d'abord la description de départ, puis applique la demande.
    static func modifier(fiche: String?, texte: String, avant: [String], demande: String, nom: String) async throws -> ReponseFil {
        var q: [String: Any] = ["demande": demande, "nom": nom, "avant": avant, "texte": texte]
        if let fiche, let f = try? JSONSerialization.jsonObject(with: Data(fiche.utf8)) { q["fiche"] = f }
        let r = try await MoteurIA.appeler("ia.modifier", q)
        if let question = r["question"] as? String { return .question(question) }
        return .modifie(schema(r).0, r["changements"] as? [String] ?? [], texteJSON(r["fiche"]))
    }

    /// Sans fiche : la description et les demandes mises bout à bout (froid, plan dessiné sans l'IA).
    static func parTexte(_ textes: [String], nom: String, ancien: Schema? = nil) throws -> (Schema, [String]) {
        var q: [String: Any] = ["op": "pid.filTexte", "textes": textes, "nom": nom]
        if let ancien { q["schema"] = PidJSON.encode(ancien) }
        let r = CoreBridge.call(q) ?? [:]
        if let e = r["erreur"] as? String { throw MoteurIA.Erreur(errorDescription: e) }
        return (schema(r).0, r["changements"] as? [String] ?? [])
    }

    /// Plan recomposé depuis une fiche gardée dans le fil (« Revenir ici »).
    static func depuisFiche(_ fiche: String, nom: String) -> Schema? {
        guard let f = try? JSONSerialization.jsonObject(with: Data(fiche.utf8)) as? [String: Any] else { return nil }
        return SchemaGenerator.composer(f, nom: nom).0
    }

    static func texteJSON(_ o: Any?) -> String? {
        guard let o, !(o is NSNull), let d = try? JSONSerialization.data(withJSONObject: o) else { return nil }
        return String(data: d, encoding: .utf8)
    }

    /// Même chose depuis un plan (photo, scan, PDF) : l'IA regarde le plan, compte les générateurs et les départs, et remplit la fiche.
    static func composerPlan(_ fichier: URL) async throws -> (Schema, SchemaGenerator.Comprehension) {
        schema(try await MoteurIA.appeler("ia.composer", ["image": try jpeg(fichier).base64EncodedString(), "nom": fichier.deletingPathExtension().lastPathComponent]))
    }

    /// Lit le plan en mots, avec l'IA embarquée.
    static func lire(_ fichier: URL) async throws -> Lecture {
        lecture(try await MoteurIA.appeler("ia.lirePlan", ["image": try jpeg(fichier).base64EncodedString()]))
    }

    /// Réécrit une description libre dans les mots du générateur, avec l'IA embarquée.
    static func reformuler(_ description: String) async throws -> Lecture {
        lecture(try await MoteurIA.appeler("ia.reformuler", ["texte": description]))
    }

    /// Essai en ligne de commande : `Virex --plan <fichier>` affiche ce que l'IA a lu.
    static func runIfRequested() {
        let args = CommandLine.arguments
        guard let k = args.firstIndex(of: "--plan"), k + 1 < args.count else { return }
        let sem = DispatchSemaphore(value: 0)
        Task.detached {
            do {
                let cible = args[k + 1]
                let l = FileManager.default.fileExists(atPath: cible) ? try await lire(URL(fileURLWithPath: cible)) : try await reformuler(cible)   // un texte au lieu d'un fichier : reformulation
                print(l.description); l.aVerifier.forEach { print("À vérifier : " + $0) }
            }
            catch { print("Échec : \(error.localizedDescription)") }
            MoteurIA.arreter()
            sem.signal()
        }
        sem.wait(); exit(0)
    }
}
