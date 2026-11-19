import AppKit
import PDFKit
import Security

// Lecture d'un plan papier (photo, scan, PDF) par une IA.
// D'abord l'IA embarquée dans l'app (MoteurIA) : sans clé, sans internet, le plan ne sort pas du Mac.
// En secours seulement, si l'IA n'est pas livrée avec l'app et qu'une clé est enregistrée : l'API Claude d'Anthropic, en ligne.
// L'IA rend une description dans les mots du générateur ; le dessin reste fait par le cœur.

/// Clé d'accès à l'API, gardée dans le trousseau (jamais dans un fichier du projet).
enum CleIA {
    private static let base: [String: Any] = [kSecClass as String: kSecClassGenericPassword, kSecAttrService as String: "CalculLibre", kSecAttrAccount as String: "cle-api-anthropic"]
    static var valeur: String? {
        var q = base; q[kSecReturnData as String] = true; q[kSecMatchLimit as String] = kSecMatchLimitOne
        var out: AnyObject?
        guard SecItemCopyMatching(q as CFDictionary, &out) == errSecSuccess, let d = out as? Data else { return nil }
        return String(data: d, encoding: .utf8)
    }
    static func enregistrer(_ cle: String) {
        SecItemDelete(base as CFDictionary)
        let c = cle.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !c.isEmpty else { return }
        var q = base; q[kSecValueData as String] = Data(c.utf8)
        SecItemAdd(q as CFDictionary, nil)
    }
}

enum PlanPapier {
    struct Lecture { var description: String; var aVerifier: [String] }
    struct Erreur: LocalizedError { var errorDescription: String? }

    static let modele = "claude-opus-5-5"

    /// Bloc de contenu pour l'API : image réduite en JPEG, ou PDF tel quel.
    private static func bloc(_ fichier: URL) throws -> [String: Any] {
        if fichier.pathExtension.lowercased() == "pdf" {
            let d = try Data(contentsOf: fichier)
            guard d.count < 30_000_000 else { throw Erreur(errorDescription: "Ce PDF est trop lourd (30 Mo au plus). Envoyez seulement la page du schéma.") }
            return ["type": "document", "source": ["type": "base64", "media_type": "application/pdf", "data": d.base64EncodedString()]]
        }
        return ["type": "image", "source": ["type": "base64", "media_type": "image/jpeg", "data": try jpeg(fichier).base64EncodedString()]]
    }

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

    /// Sépare la réponse de l'IA : la ligne de description, puis les lignes « À vérifier ».
    static func decouper(_ texte: String) throws -> Lecture {
        // Un petit modèle met parfois « À vérifier » sur la même ligne : on coupe sur ces mots, où qu'ils soient.
        let morceaux = texte.replacingOccurrences(of: "à vérifier", with: "À vérifier", options: .caseInsensitive).components(separatedBy: "À vérifier")
        let rognure = CharacterSet(charactersIn: " :;,.-–\n\t")
        var premiere = (morceaux.first ?? "").split(separator: "\n").map { $0.trimmingCharacters(in: .whitespaces) }.first(where: { !$0.isEmpty }) ?? ""
        // Il recopie aussi les titres de la consigne (« production : ») et les guillemets : on les retire.
        for titre in ["production", "découplage", "émetteurs", "eau chaude", "régime de température", "froid à détente directe"] {
            premiere = premiere.replacingOccurrences(of: titre + " :", with: "", options: .caseInsensitive)
        }
        premiere = premiere.replacingOccurrences(of: "«", with: "").replacingOccurrences(of: "»", with: "").replacingOccurrences(of: ";", with: ",")
        premiere = premiere.split(separator: ",").map { $0.trimmingCharacters(in: .whitespaces) }.filter { !$0.isEmpty }.joined(separator: ", ").trimmingCharacters(in: rognure)
        guard !premiere.isEmpty else { throw Erreur(errorDescription: "L'IA n'a rien reconnu sur ce plan.") }
        let verifs = morceaux.dropFirst().map { $0.trimmingCharacters(in: rognure) }.filter { !$0.isEmpty }
        return Lecture(description: premiere, aVerifier: verifs)
    }

    /// L'IA range la description dans une fiche (générateurs, découplage, circuits, eau chaude) ; le cœur compose et trace le schéma.
    static func composer(_ description: String) async throws -> (Schema, SchemaGenerator.Comprehension) {
        try await composer(texte: description, images: [], nom: String(description.prefix(60)), aide: "Reformulez la description.")
    }

    /// Même chose depuis un plan (photo, scan, PDF) : l'IA regarde le plan, compte les générateurs et les départs, et remplit la fiche.
    static func composerPlan(_ fichier: URL) async throws -> (Schema, SchemaGenerator.Comprehension) {
        try await composer(texte: "Voici le plan. Remplis la fiche d'après ce que tu vois : compte d'abord les générateurs (zone production), puis chaque départ avec son nom et son nombre d'émetteurs.",
                           images: [try jpeg(fichier)], nom: fichier.deletingPathExtension().lastPathComponent, aide: "Essayez avec une photo plus nette, ou décrivez l'installation par écrit.")
    }

    private static func composer(texte: String, images: [Data], nom: String, aide: String) async throws -> (Schema, SchemaGenerator.Comprehension) {
        let consigne = PidJSON.call("pid.fichePrompt") as? String ?? ""
        let brut = try await MoteurIA.demander(consigne: consigne, texte: texte, images: images, json: true, jetons: 1500)
        guard let fiche = (try? JSONSerialization.jsonObject(with: Data(brut.utf8))) as? [String: Any] else {
            throw Erreur(errorDescription: "L'IA n'a pas rendu une fiche lisible. " + aide)
        }
        let (s, c) = SchemaGenerator.composer(fiche, nom: nom)
        guard !s.items.isEmpty else { throw Erreur(errorDescription: "L'IA n'a rien reconnu à dessiner. " + aide) }
        return (s, c)
    }

    /// Rappel de forme pour le petit modèle local, ajouté à la demande.
    private static let forme = " Forme attendue, à titre d'exemple seulement : « pompe à chaleur 12 kW, 6 radiateurs, ballon ECS 300 L ». Écris le nombre en chiffre (« 6 radiateurs »), jamais la lettre N. Pas de titre devant les mots, pas de guillemets. Chaque « À vérifier : » sur sa propre ligne."

    /// Lit le plan : IA embarquée d'abord, service en ligne en secours si une clé est enregistrée.
    static func lire(_ fichier: URL) async throws -> Lecture {
        let consigne = PidJSON.call("pid.planPrompt") as? String ?? ""
        if MoteurIA.disponible {
            return try decouper(try await MoteurIA.demander(consigne: consigne, texte: "Voici le plan. Décris l'installation comme demandé." + forme, images: [try jpeg(fichier)], jetons: 700))
        }
        guard CleIA.valeur != nil else { throw Erreur(errorDescription: "L'IA n'est pas livrée avec cette version de l'app.") }
        return try await lireEnLigne(fichier)
    }

    /// Réécrit une description libre dans les mots du générateur, avec l'IA embarquée.
    static func reformuler(_ description: String) async throws -> Lecture {
        let consigne = PidJSON.call("pid.planPrompt") as? String ?? ""
        let texte = "Il n'y a pas de plan. Voici la description écrite par l'utilisateur :\n« \(description) »\nRéécris-la comme demandé. Garde toutes les valeurs écrites, n'en ajoute aucune." + forme
        return try decouper(try await MoteurIA.demander(consigne: consigne, texte: texte, jetons: 500))
    }

    /// Secours en ligne : envoie le plan à l'API Claude et rend la description à donner au générateur.
    private static func lireEnLigne(_ fichier: URL) async throws -> Lecture {
        guard let cle = CleIA.valeur else { throw Erreur(errorDescription: "Aucune clé d'accès enregistrée.") }
        let consigne = PidJSON.call("pid.planPrompt") as? String ?? ""
        let corps: [String: Any] = [
            "model": modele, "max_tokens": 16000,
            "output_config": ["effort": "medium"],
            "fallbacks": "default",                       // si le modèle décline la demande, l'API la rejoue sur un modèle de secours
            "system": consigne,
            "messages": [["role": "user", "content": [try bloc(fichier), ["type": "text", "text": "Voici le plan. Décris l'installation comme demandé."]]]],
        ]
        var req = URLRequest(url: URL(string: "https://api.anthropic.com/v1/messages")!)
        req.httpMethod = "POST"; req.timeoutInterval = 300
        req.setValue("application/json", forHTTPHeaderField: "content-type")
        req.setValue(cle, forHTTPHeaderField: "x-api-key")
        req.setValue("2026-10-21", forHTTPHeaderField: "anthropic-version")
        req.setValue("server-side-fallback-2026-07-01", forHTTPHeaderField: "anthropic-beta")
        req.httpBody = try JSONSerialization.data(withJSONObject: corps)
        let (data, rep): (Data, URLResponse)
        do { (data, rep) = try await URLSession.shared.data(for: req) }
        catch { throw Erreur(errorDescription: "Pas de réponse du service (connexion internet ?). \(error.localizedDescription)") }
        let json = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any] ?? [:]
        let code = (rep as? HTTPURLResponse)?.statusCode ?? 0
        guard code == 200 else {
            let detail = (json["error"] as? [String: Any])?["message"] as? String ?? ""
            switch code {
            case 401, 403: throw Erreur(errorDescription: "Clé d'accès refusée. Vérifiez-la dans « Clé d'accès IA ».")
            case 413: throw Erreur(errorDescription: "Fichier trop lourd pour le service.")
            case 429: throw Erreur(errorDescription: "Trop de demandes ou crédit épuisé. Réessayez dans un moment.")
            case 500...: throw Erreur(errorDescription: "Le service est indisponible pour l'instant (erreur \(code)). Réessayez.")
            default: throw Erreur(errorDescription: "Demande refusée par le service (erreur \(code)). \(detail)")
            }
        }
        if json["stop_reason"] as? String == "refusal" { throw Erreur(errorDescription: "L'IA n'a pas voulu lire ce document.") }
        let texte = ((json["content"] as? [[String: Any]]) ?? []).filter { $0["type"] as? String == "text" }.compactMap { $0["text"] as? String }.joined(separator: "\n")
        return try decouper(texte)
    }

    /// Essai en ligne de commande : `CalculLibre --plan <fichier>` affiche ce que l'IA a lu.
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
