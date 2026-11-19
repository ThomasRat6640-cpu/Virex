import Foundation
import AppKit

// IA embarquée de CalculLibre : un petit modèle (Qwen3.5 4B) qui tourne DANS l'app, sans clé d'accès et sans internet.
// L'app contient le moteur (llama.cpp, programme `llama-server`) et les fichiers du modèle, dans Contents/Resources/ia.
// À la première demande, l'app lance le moteur sur une adresse locale (127.0.0.1) : rien ne sort de la machine.
// L'IA ne calcule rien : elle comprend une demande et rend un texte, que le cœur (core/) traite ensuite.
// En développement, le dossier ia/ du dépôt est rempli par tools/telecharger_ia.sh (trop lourd pour GitHub).

enum MoteurIA {
    struct Erreur: LocalizedError { var errorDescription: String? }
    private static let port = 47811
    private static let adresse = "http://127.0.0.1:\(port)"
    private static var processus: Process?
    private static let verrou = NSLock()

    /// Dossier de l'IA : dans l'app installée, sinon le dossier ia/ du dépôt (lancement depuis le projet).
    private static let dossier: URL? = {
        var pistes: [URL] = []
        if let r = Bundle.main.resourceURL { pistes.append(r.appendingPathComponent("ia")) }
        pistes.append(URL(fileURLWithPath: FileManager.default.currentDirectoryPath).appendingPathComponent("ia"))
        return pistes.first { FileManager.default.fileExists(atPath: $0.appendingPathComponent("modele.gguf").path) && FileManager.default.isExecutableFile(atPath: binaire($0).path) }
    }()
    private static func binaire(_ d: URL) -> URL {
        #if arch(arm64)
        return d.appendingPathComponent("moteur-arm64/llama-server")
        #else
        return d.appendingPathComponent("moteur-x64/llama-server")
        #endif
    }

    /// L'IA est-elle livrée avec cette app ? (réponse immédiate, sans lancer le moteur)
    static var disponible: Bool { dossier != nil }

    private static func repond() async -> Bool {
        var req = URLRequest(url: URL(string: adresse + "/health")!); req.timeoutInterval = 2
        guard let (_, rep) = try? await URLSession.shared.data(for: req) else { return false }
        return (rep as? HTTPURLResponse)?.statusCode == 200
    }

    /// Lance le moteur s'il ne tourne pas encore, et attend que le modèle soit chargé (quelques secondes).
    @discardableResult static func demarrer() async -> Bool {
        guard let d = dossier else { return false }
        if await repond() { return true }
        let dejaLance: Bool = verrou.withLock {
            if let p = processus, p.isRunning { return true }
            let p = Process()
            p.executableURL = binaire(d)
            var args = ["-m", d.appendingPathComponent("modele.gguf").path, "--host", "127.0.0.1", "--port", String(port),
                        "-c", "8192", "--parallel", "1", "--jinja", "--reasoning", "off", "--no-webui"]
            let vision = d.appendingPathComponent("vision.gguf")
            if FileManager.default.fileExists(atPath: vision.path) { args += ["--mmproj", vision.path] }
            p.arguments = args
            p.standardOutput = FileHandle.nullDevice; p.standardError = FileHandle.nullDevice
            guard (try? p.run()) != nil else { return false }
            processus = p
            // Le moteur s'arrête avec l'app.
            NotificationCenter.default.addObserver(forName: NSApplication.willTerminateNotification, object: nil, queue: nil) { _ in arreter() }
            return true
        }
        guard dejaLance else { return false }
        for _ in 0..<240 {   // jusqu'à 2 minutes sur un Mac lent
            try? await Task.sleep(nanoseconds: 500_000_000)
            if await repond() { return true }
            if !(verrou.withLock { processus?.isRunning ?? false }) { return false }
        }
        return false
    }

    static func arreter() { verrou.withLock { processus?.terminate(); processus = nil } }

    /// Pose une question au modèle. `images` : JPEG. `json` : la réponse est un objet JSON.
    static func demander(consigne: String, texte: String, images: [Data] = [], json: Bool = false, jetons: Int = 500) async throws -> String {
        guard disponible else { throw Erreur(errorDescription: "L'IA n'est pas livrée avec cette version de l'app (dossier ia absent).") }
        guard await demarrer() else { throw Erreur(errorDescription: "Le moteur de l'IA n'a pas pu démarrer sur ce Mac.") }
        var contenu: [[String: Any]] = images.map { ["type": "image_url", "image_url": ["url": "data:image/jpeg;base64," + $0.base64EncodedString()]] }
        contenu.append(["type": "text", "text": texte])
        var corps: [String: Any] = [
            "temperature": 0, "max_tokens": jetons, "cache_prompt": true,
            "chat_template_kwargs": ["enable_thinking": false],
            "messages": [["role": "system", "content": consigne], ["role": "user", "content": contenu]],
        ]
        if json { corps["response_format"] = ["type": "json_object"] }
        var req = URLRequest(url: URL(string: adresse + "/v1/chat/completions")!)
        req.httpMethod = "POST"; req.timeoutInterval = 300
        req.setValue("application/json", forHTTPHeaderField: "content-type")
        req.httpBody = try JSONSerialization.data(withJSONObject: corps)
        let (data, rep): (Data, URLResponse)
        do { (data, rep) = try await URLSession.shared.data(for: req) }
        catch { throw Erreur(errorDescription: "L'IA n'a pas répondu. \(error.localizedDescription)") }
        let obj = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any] ?? [:]
        let message = ((obj["choices"] as? [[String: Any]])?.first?["message"] as? [String: Any])?["content"] as? String
        guard (rep as? HTTPURLResponse)?.statusCode == 200, let message else {
            throw Erreur(errorDescription: "L'IA a rendu une erreur. \((obj["error"] as? [String: Any])?["message"] as? String ?? "")")
        }
        return message.trimmingCharacters(in: .whitespacesAndNewlines)
    }
}

// MARK: - Assistant de l'accueil

/// Réponse de l'IA à une demande tapée dans la barre d'accueil.
struct ReponseIA {
    var texte: String
    var suggestions: [Assistant.Suggestion]
}

extension Assistant {
    private static var consigneIA: String {
        let liste = Catalog.all.map { "\($0.id) | \($0.title)" }.joined(separator: "\n")
        return """
        Tu es l'assistant de CalculLibre, une application de calculs du génie climatique et du bâtiment. Tu réponds en français simple.
        L'utilisateur écrit une demande. Tu rends UNIQUEMENT un objet JSON avec trois clés :
        - "reponse" : 1 à 3 phrases courtes qui expliquent la notion ou disent quel calcul faire. Ne donne AUCUN résultat chiffré de dimensionnement : un résultat se calcule avec un calculateur.
        - "calculateurs" : de 0 à 4 identifiants pris dans la liste ci-dessous, les plus utiles d'abord. Recopie l'identifiant exact. Liste vide si aucun ne convient.
        - "schema" : si l'utilisateur veut dessiner un schéma hydraulique ou frigorifique, la description de l'installation en une ligne, avec des mots simples séparés par des virgules (exemple : « pompe à chaleur, 2 circuits plancher chauffant, ballon ECS ») ; sinon une chaîne vide.
        Liste des calculateurs (identifiant | titre) :
        \(liste)
        """
    }

    /// Demande à l'IA embarquée : une courte réponse et les calculateurs à ouvrir.
    static func demanderIA(_ question: String) async throws -> ReponseIA {
        let brut = try await MoteurIA.demander(consigne: consigneIA, texte: question, json: true, jetons: 400)
        guard let d = (try? JSONSerialization.jsonObject(with: Data(brut.utf8))) as? [String: Any] else {
            throw MoteurIA.Erreur(errorDescription: "L'IA n'a pas rendu une réponse lisible. Reformulez la demande.")
        }
        var out: [Suggestion] = []
        let desc = (d["schema"] as? String ?? "").trimmingCharacters(in: .whitespacesAndNewlines)
        if desc.count > 3 {
            out.append(Suggestion(title: "Dessiner le P&ID : " + desc, detail: "L'assistant dessine le schéma, puis calcule les tronçons",
                                  symbol: "point.3.connected.trianglepath.dotted", categoryID: "", action: .schema(desc)))
        }
        for id in (d["calculateurs"] as? [String] ?? []).prefix(4) {
            guard let c = Catalog.calculator(id.trimmingCharacters(in: .whitespaces)), !out.contains(where: { $0.action == .open(c.id) }) else { continue }
            out.append(Suggestion(title: c.title, detail: c.summary, symbol: c.category.symbol, categoryID: c.category.id, action: .open(c.id)))
        }
        return ReponseIA(texte: (d["reponse"] as? String ?? "").trimmingCharacters(in: .whitespacesAndNewlines), suggestions: out)
    }

    /// Essai en ligne de commande : `CalculLibre --ia "<demande>"`.
    static func runIfRequested() {
        let args = CommandLine.arguments
        guard let k = args.firstIndex(of: "--ia"), k + 1 < args.count else { return }
        let sem = DispatchSemaphore(value: 0)
        Task.detached {
            do {
                let r = try await demanderIA(args[k + 1])
                print(r.texte); r.suggestions.forEach { print("→ " + $0.title) }
            } catch { print("Échec : \(error.localizedDescription)") }
            MoteurIA.arreter()
            sem.signal()
        }
        sem.wait(); exit(0)
    }
}
