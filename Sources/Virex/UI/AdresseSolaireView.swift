import SwiftUI
import AppKit

// Adresse précise du projet photovoltaïque (travail d'Enzo et d'Ethan, d'abord sous Windows) : recherche d'adresse
// (France : Base Adresse Nationale de l'IGN ; ailleurs : OpenStreetMap), bâtiment réel à l'adresse (BD TOPO, sinon
// OpenStreetMap), photo aérienne et fond satellite. Il faut internet pour ces options ; tout le reste de Virex marche sans.
// Le cœur donne les adresses des services et lit leurs réponses (« adresse.* ») ; ici on ne fait que les appels réseau.

/// Bâtiment réel à l'adresse, en mètres autour du point de l'adresse (x est, y nord).
struct Batiment3D: Equatable {
    struct Toit: Equatable { var faitage = 0.0, azimut = 0.0, orientation = "s" }
    var emprise: [CGPoint] = []
    var hauteur = 6.0, etages = 0
    /// Hauteur du point le plus haut du toit (BD TOPO, m ; 0 si inconnue).
    var faitage = 0.0
    var usage = "", dedans = true, surface = 0.0, deuxPans = true
    /// Réponses brutes de l'IGN (bâtiments, parcelles), gardées pour changer de bâtiment d'un clic sur le plan.
    var brut = "", parcellesBrut = ""
    var toit = Toit(), toitTourne = Toit()
    /// Bâtiments voisins (BD TOPO) : contour (m autour de l'adresse) et hauteur.
    var voisins: [(emprise: [CGPoint], hauteur: Double, faitage: Double)] = []
    static func == (a: Batiment3D, b: Batiment3D) -> Bool { a.emprise == b.emprise && a.hauteur == b.hauteur && a.voisins.count == b.voisins.count }

    init?(_ r: [String: Any]) {
        guard r["aucun"] == nil, let e = r["emprise"] as? [[Double]] else { return nil }
        emprise = e.compactMap { $0.count == 2 ? CGPoint(x: $0[0], y: $0[1]) : nil }
        hauteur = r["hauteur"] as? Double ?? 6; etages = (r["etages"] as? NSNumber)?.intValue ?? 0; faitage = r["faitage"] as? Double ?? 0
        usage = r["usage"] as? String ?? ""; dedans = r["dedans"] as? Bool ?? true
        surface = r["surface"] as? Double ?? 0; deuxPans = r["deuxPans"] as? Bool ?? true
        func t(_ o: Any?) -> Toit { let d = o as? [String: Any] ?? [:]; return Toit(faitage: d["faitage"] as? Double ?? 0, azimut: d["azimut"] as? Double ?? 0, orientation: d["orientation"] as? String ?? "s") }
        toit = t(r["toit"]); toitTourne = t(r["toitTourne"])
        voisins = (r["voisins"] as? [[String: Any]] ?? []).map { v in
            ((v["emprise"] as? [[Double]] ?? []).compactMap { $0.count == 2 ? CGPoint(x: $0[0], y: $0[1]) : nil }, v["hauteur"] as? Double ?? 6, v["faitage"] as? Double ?? 0)
        }
        if emprise.count < 3 { return nil }
    }
}

/// Adresse choisie sous la carte.
struct AdresseChoisie: Equatable {
    var libelle = "", lon = 0.0, lat = 0.0, pays = "FR", departement = "", region = ""
    var enFrance: Bool { pays == "FR" }
    var batiment: Batiment3D?
    init(_ d: [String: Any]) {
        libelle = d["libelle"] as? String ?? ""; lon = d["lon"] as? Double ?? 0; lat = d["lat"] as? Double ?? 0
        pays = d["pays"] as? String ?? "FR"; departement = d["departement"] as? String ?? ""; region = d["region"] as? String ?? ""
    }
}

/// Appels réseau (seulement pour les options d'adresse et de satellite).
enum Reseau {
    static let session: URLSession = {
        let c = URLSessionConfiguration.default
        c.timeoutIntervalForRequest = 20
        // Nom d'application demandé par OpenStreetMap ; aucune donnée personnelle
        c.httpAdditionalHeaders = ["User-Agent": "Virex/1.0 (application gratuite de calcul du batiment)"]
        c.urlCache = URLCache(memoryCapacity: 64 << 20, diskCapacity: 256 << 20)
        return URLSession(configuration: c)
    }()
    static func texte(_ url: String, delai: Double = 20) async -> String? {
        guard let u = URL(string: url) else { return nil }
        var r = URLRequest(url: u); r.timeoutInterval = delai
        guard let (d, rep) = try? await session.data(for: r), (rep as? HTTPURLResponse)?.statusCode ?? 0 < 400 else { return nil }
        return String(data: d, encoding: .utf8)
    }
    static func poster(_ url: String, data: String, delai: Double = 12) async -> String? {
        guard let u = URL(string: url) else { return nil }
        var r = URLRequest(url: u); r.httpMethod = "POST"; r.timeoutInterval = delai
        r.setValue("application/x-www-form-urlencoded", forHTTPHeaderField: "Content-Type")
        var cs = CharacterSet.alphanumerics; cs.insert(charactersIn: "-._~")
        r.httpBody = ("data=" + (data.addingPercentEncoding(withAllowedCharacters: cs) ?? "")).data(using: .utf8)
        guard let (d, rep) = try? await session.data(for: r), (rep as? HTTPURLResponse)?.statusCode ?? 0 < 400 else { return nil }
        return String(data: d, encoding: .utf8)
    }
    static func image(_ url: String) async -> NSImage? {
        guard let u = URL(string: url), let (d, _) = try? await session.data(from: u) else { return nil }
        return NSImage(data: d)
    }

    /// Adresses trouvées : `monde` = hors de France (Photon pour les propositions, Nominatim à la validation).
    static func chercher(_ t: String, mode: String) async -> [AdresseChoisie] {
        let urls = CoreBridge.call(["op": "adresse.urls", "texte": t]) ?? [:]
        let url = urls[mode == "fr" ? "france" : mode == "photon" ? "suggestions" : "monde"] as? String ?? ""
        guard let j = await texte(url) else { return [] }
        let r = CoreBridge.callSansVerrou(["op": "adresse.lire", "mode": mode, "json": j]) as? [String: Any] ?? [:]
        return (r["adresses"] as? [[String: Any]] ?? []).map(AdresseChoisie.init)
    }

    /// Bâtiment à l'adresse : BD TOPO en France, sinon (ou si elle n'a rien) OpenStreetMap. Rend le bâtiment, la source, l'erreur.
    static func batiment(_ a: AdresseChoisie) async -> (Batiment3D?, String, String) {
        let u = CoreBridge.call(["op": "adresse.urlsBatiment", "lon": a.lon, "lat": a.lat, "pays": a.pays]) ?? [:]
        func lire(_ mode: String, _ t: String) -> Batiment3D? {
            Batiment3D(CoreBridge.callSansVerrou(["op": "adresse.batiment", "mode": mode, "texte": t, "lon": a.lon, "lat": a.lat]) as? [String: Any] ?? [:])
        }
        var erreur = ""
        if a.enFrance {
            // Bâtiments et parcelles cadastrales : le bâtiment retenu est celui de la parcelle de l'adresse (le point est souvent au portail)
            async let tb = texte(u["ign"] as? String ?? "")
            async let tp = texte(u["parcelles"] as? String ?? "")
            let (bat, par) = await (tb, tp)
            if let t = bat {
                let r = CoreBridge.callSansVerrou(["op": "adresse.batiment", "mode": "ign", "texte": t, "parcelles": par ?? "", "lon": a.lon, "lat": a.lat]) as? [String: Any] ?? [:]
                if var b = Batiment3D(r) { b.brut = t; b.parcellesBrut = par ?? ""; return (b, u["source"] as? String ?? "", "") }
            } else { erreur = "service de l'IGN injoignable" }
        }
        if let t = await texte(u["osmApi"] as? String ?? "", delai: 12), let b = lire("osmxml", t) { return (b, u["sourceOsm"] as? String ?? "", "") }
        for s in u["overpass"] as? [String] ?? [] {
            if let t = await poster(s, data: u["requeteOverpass"] as? String ?? ""), t.trimmingCharacters(in: .whitespaces).hasPrefix("{") {
                return (lire("osm", t), u["sourceOsm"] as? String ?? "", "")
            }
            erreur = "serveurs OpenStreetMap saturés, réessaie dans un moment"
        }
        return (nil, "", erreur)
    }
}

/// Autre bâtiment de la même réponse IGN, choisi d'un clic : `x`, `y` en mètres autour de l'adresse. Nil si rien à cet endroit.
func batimentAuPoint(_ a: AdresseChoisie, x: Double, y: Double) -> Batiment3D? {
    guard let ancien = a.batiment, !ancien.brut.isEmpty else { return nil }
    let r = CoreBridge.call(["op": "adresse.batiment", "mode": "ign", "texte": ancien.brut, "parcelles": ancien.parcellesBrut, "lon": a.lon, "lat": a.lat, "point": [x, y]]) ?? [:]
    guard var b = Batiment3D(r), AdressePoint.contient(b.emprise, x, y) else { return nil }
    b.brut = ancien.brut; b.parcellesBrut = ancien.parcellesBrut
    return b
}

enum AdressePoint {
    static func contient(_ c: [CGPoint], _ x: Double, _ y: Double) -> Bool {
        var d = false; var j = c.count - 1
        for i in 0..<c.count { if (c[i].y > y) != (c[j].y > y) && x < (c[j].x - c[i].x) * (y - c[i].y) / (c[j].y - c[i].y) + c[i].x { d.toggle() }; j = i }
        return d
    }
}

/// Images chargées depuis internet (tuiles satellite, photos aériennes), gardées en mémoire.
@MainActor final class ImagesReseau: ObservableObject {
    static let partage = ImagesReseau()
    @Published private(set) var images: [String: NSImage] = [:]
    private var enCours: Set<String> = []
    func image(_ url: String) -> NSImage? {
        if let i = images[url] { return i }
        if !enCours.contains(url) {
            enCours.insert(url)
            Task { if let i = await Reseau.image(url) { images[url] = i }; enCours.remove(url) }
        }
        return nil
    }
}

/// Champs d'adresse sous la carte : en France, et hors de France (adresse ou ville).
struct AdresseChamps: View {
    @Binding var adresse: AdresseChoisie?
    let parking: Bool
    /// Adresse retenue : le parent pose l'épingle, choisit le lieu du calcul et centre la carte.
    let choisir: (AdresseChoisie) -> Void
    @State private var texteFR = ""
    @State private var texteMonde = ""
    @State private var propositions: [AdresseChoisie] = []
    @State private var pourFrance = true
    @State private var etat = ""
    @State private var demande = 0

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            Text("Adresse précise").font(.callout.weight(.semibold))
            Text(parking ? "Tape l'adresse du parking : l'épingle se pose sur la carte et la vue 3D montre la photo satellite du lieu. Il faut internet."
                         : "Tape l'adresse du projet : une épingle se pose sur la carte, le lieu est choisi pour le calcul et la vue 3D dessine le bâtiment réel. En France : services de l'IGN ; ailleurs : OpenStreetMap. Il faut internet.")
                .font(.caption).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
            HStack {
                TextField("Adresse en France (ex. 12 rue des Lilas 63000 Clermont-Ferrand)", text: $texteFR)
                    .textFieldStyle(.roundedBorder)
                    .onChange(of: texteFR) { proposer(texteFR, mode: "fr", france: true) }
                    .onSubmit { valider(texteFR, mode: "fr") }
            }
            TextField("Ville ou adresse en Europe (ex. Plaza Mayor, Madrid)", text: $texteMonde)
                .textFieldStyle(.roundedBorder)
                .onChange(of: texteMonde) { proposer(texteMonde, mode: "photon", france: false) }
                .onSubmit { valider(texteMonde, mode: "monde") }
            if !propositions.isEmpty {
                VStack(alignment: .leading, spacing: 2) {
                    ForEach(Array(propositions.prefix(6).enumerated()), id: \.offset) { _, a in
                        Button { retenir(a) } label: { Label(a.libelle, systemImage: "mappin.and.ellipse").font(.caption).lineLimit(1) }.buttonStyle(.borderless)
                    }
                }
                .padding(8).background(Theme.card, in: RoundedRectangle(cornerRadius: 8))
            }
            HStack {
                if !etat.isEmpty { Text(etat).font(.caption).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true) }
                Spacer()
                if adresse != nil { Button("Effacer l'adresse") { demande += 1; adresse = nil; etat = ""; texteFR = ""; texteMonde = ""; propositions = [] } }
            }
        }
    }

    private func proposer(_ t: String, mode: String, france: Bool) {
        guard t.trimmingCharacters(in: .whitespaces).count >= 4, t != adresse?.libelle else { propositions = []; return }
        demande += 1; let n = demande
        Task {
            try? await Task.sleep(nanoseconds: 350_000_000)   // fin de la frappe
            guard n == demande else { return }
            let l = await Reseau.chercher(t, mode: mode)
            if n == demande { propositions = l; pourFrance = france }
        }
    }

    private func valider(_ t: String, mode: String) {
        if let a = propositions.first { retenir(a); return }
        guard !t.trimmingCharacters(in: .whitespaces).isEmpty else { return }
        etat = "Recherche de l'adresse…"
        demande += 1; let n = demande
        Task {
            let l = await Reseau.chercher(t, mode: mode)
            guard n == demande else { return }
            if let a = l.first { retenir(a) } else { etat = "Adresse introuvable (vérifie l'orthographe, ajoute la ville, ou la connexion internet)." }
        }
    }

    private func retenir(_ a: AdresseChoisie) {
        propositions = []
        if a.enFrance { texteFR = a.libelle; texteMonde = "" } else { texteMonde = a.libelle; texteFR = "" }
        adresse = a
        choisir(a)
        demande += 1; let n = demande
        let horsCalcul = a.departement.isEmpty ? " Ce lieu est hors du calcul (ni la France métropolitaine, ni un pays européen de la carte)." : ""
        if parking { etat = a.libelle + "." + horsCalcul; return }
        etat = "\(a.libelle) : recherche du bâtiment…"
        Task {
            let (b, source, erreur) = await Reseau.batiment(a)
            guard n == demande else { return }
            adresse?.batiment = b
            if let b {
                etat = "\(a.libelle) : bâtiment de \(Fmt.n(b.surface, 0)) m² au sol, \(Fmt.n(b.hauteur, 1)) m de haut" + (b.etages > 0 ? ", \(b.etages) niveau(x)" : "")
                    + (b.dedans ? "" : " (le plus proche de l'adresse)") + ". \(source).\(horsCalcul)"
            } else {
                etat = "\(a.libelle) : " + (erreur.isEmpty ? "aucun bâtiment connu à moins de 30 m (construction récente ?) ; la vue 3D garde la maison type." : "service des bâtiments injoignable (\(erreur)).") + horsCalcul
            }
        }
    }
}
