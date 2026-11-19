import Foundation
import AppKit

// IA embarquée de Virex, côté Mac. Tout le travail est dans le cœur commun (core/Ia.cs), comme pour Windows :
// lancement du moteur llama.cpp, consignes, lecture des réponses, composition des schémas.
// Le Mac ne fait que donner au cœur le dossier « ia » livré dans l'app (Contents/Resources/ia), et afficher.
// En développement, le dossier ia/ du dépôt est rempli par tools/telecharger_ia.sh (trop lourd pour GitHub).

enum MoteurIA {
    struct Erreur: LocalizedError { var errorDescription: String? }

    /// Dossier de l'IA : dans l'app installée, sinon le dossier ia/ du dépôt (lancement depuis le projet).
    static let dossier: String? = {
        var pistes: [String] = []
        if let r = Bundle.main.resourceURL { pistes.append(r.appendingPathComponent("ia").path) }
        pistes.append(FileManager.default.currentDirectoryPath + "/ia")
        #if DEBUG   // développement : dossier ia/ du dépôt ; la version publiée n'écrit aucun chemin du dépôt
        let repo = URL(fileURLWithPath: #filePath).deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent()
        pistes.append(repo.appendingPathComponent("ia").path)
        #endif
        return pistes.first { FileManager.default.fileExists(atPath: $0 + "/modele.gguf") }
    }()

    /// L'IA est-elle livrée avec cette app ? (réponse immédiate, sans lancer le moteur)
    static var disponible: Bool {
        guard let dossier else { return false }
        return (CoreBridge.call(["op": "ia.etat", "dossier": dossier])?["disponible"] as? Bool) ?? false
    }

    /// Appel d'une opération IA du cœur, hors du fil principal (une réponse prend de 5 secondes à 2 minutes).
    static func appeler(_ op: String, _ extra: [String: Any]) async throws -> [String: Any] {
        var q = extra; q["op"] = op; q["dossier"] = dossier ?? ""
        let req = q
        let r = await Task.detached(priority: .userInitiated) { CoreBridge.callSansVerrou(req) as? [String: Any] }.value
        guard let r else { throw Erreur(errorDescription: "L'IA n'a pas répondu (cœur de calcul indisponible).") }
        if let e = r["erreur"] as? String { throw Erreur(errorDescription: e) }
        return r
    }

    static func arreter() { _ = CoreBridge.call(["op": "ia.arreter"]) }
}

// MARK: - Assistant de l'accueil

/// Un message de la conversation avec l'IA (accueil).
struct MessageIA: Identifiable {
    let id = UUID()
    var texte: String
    var deLIA: Bool
    var suggestions: [Assistant.Suggestion] = []
}

/// Réponse de l'IA à une demande tapée dans la barre d'accueil.
struct ReponseIA {
    var texte: String
    var suggestions: [Assistant.Suggestion]
}

extension Assistant {
    /// Demande à l'IA : une courte réponse et les calculateurs à ouvrir (consigne et lecture faites par le cœur).
    static func demanderIA(_ question: String) async throws -> ReponseIA {
        let r = try await MoteurIA.appeler("ia.assistant", ["question": question])
        var out: [Suggestion] = []
        let desc = (r["schema"] as? String ?? "").trimmingCharacters(in: .whitespacesAndNewlines)
        if desc.count > 3 {
            out.append(Suggestion(title: "Dessiner le P&ID : " + desc, detail: "L'assistant dessine le schéma, puis calcule les tronçons",
                                  symbol: "point.3.connected.trianglepath.dotted", categoryID: "", action: .schema(desc)))
        }
        for id in r["calculateurs"] as? [String] ?? [] {
            guard let c = Catalog.calculator(id) else { continue }
            out.append(Suggestion(title: c.title, detail: c.summary, symbol: c.category.symbol, categoryID: c.category.id, action: .open(c.id)))
        }
        return ReponseIA(texte: r["reponse"] as? String ?? "", suggestions: out)
    }

    /// Conversation : la question, avec les échanges précédents (le cœur garde les 12 derniers).
    static func discuter(_ fil: [MessageIA], _ question: String) async throws -> MessageIA {
        let h = fil.map { ["role": $0.deLIA ? "assistant" : "user", "texte": $0.texte] }
        let r = try await MoteurIA.appeler("ia.discuter", ["historique": h, "question": question])
        var out: [Suggestion] = []
        let desc = (r["schema"] as? String ?? "").trimmingCharacters(in: .whitespacesAndNewlines)
        if desc.count > 3 {
            out.append(Suggestion(title: "Dessiner le P&ID : " + desc, detail: "L'assistant dessine le schéma, puis calcule les tronçons",
                                  symbol: "point.3.connected.trianglepath.dotted", categoryID: "", action: .schema(desc)))
        }
        for id in r["calculateurs"] as? [String] ?? [] {
            guard let c = Catalog.calculator(id) else { continue }
            out.append(Suggestion(title: c.title, detail: c.summary, symbol: c.category.symbol, categoryID: c.category.id, action: .open(c.id)))
        }
        return MessageIA(texte: r["reponse"] as? String ?? "", deLIA: true, suggestions: out)
    }

    /// Essai en ligne de commande : `Virex --ia "<demande>"`.
    static func runIfRequested() {
        let args = CommandLine.arguments
        // --discuter "question 1" "question 2"… : une conversation suivie
        if let k = args.firstIndex(of: "--discuter"), k + 1 < args.count {
            let sem = DispatchSemaphore(value: 0)
            Task.detached {
                var fil: [MessageIA] = []
                for q in args[(k + 1)...] {
                    print("» " + q)
                    do { let r = try await discuter(fil, q); fil += [MessageIA(texte: q, deLIA: false), r]; print(r.texte); r.suggestions.forEach { print("→ " + $0.title) } }
                    catch { print("Échec : \(error.localizedDescription)"); break }
                }
                MoteurIA.arreter(); sem.signal()
            }
            sem.wait(); exit(0)
        }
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
