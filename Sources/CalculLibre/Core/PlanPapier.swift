import AppKit
import Security

// Lecture d'un plan papier (photo, scan, PDF) par une IA en ligne : l'API Claude d'Anthropic.
// L'IA rend une description dans les mots du générateur ; le dessin reste fait par le cœur.
// Service payant à l'usage : chacun utilise sa propre clé d'accès, rangée dans le trousseau du Mac.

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
        guard let img = NSImage(contentsOf: fichier), let cg = img.cgImage(forProposedRect: nil, context: nil, hints: nil) else {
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
        return ["type": "image", "source": ["type": "base64", "media_type": "image/jpeg", "data": jpeg.base64EncodedString()]]
    }

    /// Envoie le plan à l'IA et rend la description à donner au générateur.
    static func lire(_ fichier: URL) async throws -> Lecture {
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
        let lignes = texte.split(separator: "\n").map { $0.trimmingCharacters(in: .whitespaces) }.filter { !$0.isEmpty }
        guard let premiere = lignes.first(where: { !$0.lowercased().hasPrefix("à vérifier") }) else { throw Erreur(errorDescription: "L'IA n'a rien reconnu sur ce plan.") }
        let verifs = lignes.filter { $0.lowercased().hasPrefix("à vérifier") }.map { $0.drop(while: { $0 != ":" }).dropFirst().trimmingCharacters(in: .whitespaces) }
        return Lecture(description: premiere, aVerifier: verifs)
    }

    /// Essai en ligne de commande : `CalculLibre --plan <fichier>` affiche ce que l'IA a lu.
    static func runIfRequested() {
        let args = CommandLine.arguments
        guard let k = args.firstIndex(of: "--plan"), k + 1 < args.count else { return }
        let sem = DispatchSemaphore(value: 0)
        Task.detached {
            do { let l = try await lire(URL(fileURLWithPath: args[k + 1])); print(l.description); l.aVerifier.forEach { print("À vérifier : " + $0) } }
            catch { print("Échec : \(error.localizedDescription)") }
            sem.signal()
        }
        sem.wait(); exit(0)
    }
}
