import SwiftUI
import AppKit

// Relief LiDAR HD de l'IGN autour du projet (données libres, sans clé ; internet nécessaire) : le cœur en tire la forme
// réelle du toit (pans, obstacles), les alentours et la pose des modules (« toit.lidar »). Ici : téléchargement et
// construction des faces de la maquette à partir de la grille rendue par le cœur.

struct ReliefLidar {
    struct Pan: Identifiable { let id: Int; let a, b, c, pente, azimut, surface: Double; let orientation: String }
    let n: Int, pas: Double, sol: Double, hauteurBatiment: Double, capacite: Int
    let hauteurs: [Float]
    let classes: [Int]
    let pans: [Pan]
    let modules: [[SIMD3<Double>]]
    let demi: Double
    /// Contours nets des pans, obstacles du toit, bâtiments voisins et arbres (cœur : ToitLidar).
    var contours: [Int: [SIMD2<Double>]] = [:]
    var obstacles: [(x: Double, y: Double, dx: Double, dy: Double, bas: Double, haut: Double)] = []
    var voisins: [(contour: [SIMD2<Double>], haut: Double)] = []
    var arbres: [(x: Double, y: Double, r: Double, haut: Double)] = []
    /// Grilles brutes (base64), reprises pour la maquette simple (« maquette.simple »).
    var grilles: [String: Any] = [:]

    init?(_ r: [String: Any], demi: Double) {
        guard r["erreur"] == nil, let n = (r["n"] as? NSNumber)?.intValue, let b64 = r["hauteurs"] as? String, let d = Data(base64Encoded: b64) else { return nil }
        self.n = n; self.demi = demi
        pas = r["pas"] as? Double ?? 0.5; sol = r["sol"] as? Double ?? 0
        hauteurBatiment = r["hauteurBatiment"] as? Double ?? 0; capacite = (r["capacite"] as? NSNumber)?.intValue ?? 0
        hauteurs = d.withUnsafeBytes { Array($0.bindMemory(to: Float.self)) }
        classes = (r["classes"] as? [NSNumber] ?? []).map(\.intValue)
        pans = (r["pans"] as? [[String: Any]] ?? []).map {
            Pan(id: ($0["id"] as? NSNumber)?.intValue ?? 0, a: $0["a"] as? Double ?? 0, b: $0["b"] as? Double ?? 0, c: $0["c"] as? Double ?? 0,
                pente: $0["pente"] as? Double ?? 0, azimut: $0["azimut"] as? Double ?? 0, surface: $0["surface"] as? Double ?? 0, orientation: $0["orientation"] as? String ?? "s")
        }
        modules = (r["modules"] as? [[String: Any]] ?? []).map { m in (m["coins"] as? [[Double]] ?? []).map { SIMD3($0[0], $0[1], $0[2]) } }
        if hauteurs.count != n * n || classes.count != n * n { return nil }
        func pts(_ o: Any?) -> [SIMD2<Double>] { (o as? [[Double]] ?? []).compactMap { $0.count == 2 ? SIMD2($0[0], $0[1]) : nil } }
        for (k, v) in r["contours"] as? [String: Any] ?? [:] { if let id = Int(k) { contours[id] = pts(v) } }
        obstacles = (r["obstacles"] as? [[String: Any]] ?? []).map { ($0["x"] as? Double ?? 0, $0["y"] as? Double ?? 0, $0["dx"] as? Double ?? 0.3, $0["dy"] as? Double ?? 0.3, $0["bas"] as? Double ?? 0, $0["haut"] as? Double ?? 0) }
        voisins = (r["voisins"] as? [[String: Any]] ?? []).map { (pts($0["contour"]), $0["haut"] as? Double ?? 6) }
        arbres = (r["arbres"] as? [[String: Any]] ?? []).map { ($0["x"] as? Double ?? 0, $0["y"] as? Double ?? 0, $0["r"] as? Double ?? 2, $0["haut"] as? Double ?? 6) }
    }

    /// Télécharge les grilles MNS et MNT (IGN) et demande l'analyse au cœur (hors du fil de l'interface).
    static func charger(lon: Double, lat: Double, demi: Double, emprise: [CGPoint], module: (Double, Double), nombre: Int) async -> (ReliefLidar?, String) {
        let n = min(200, max(64, Int(2 * demi / 0.4)))
        let u = CoreBridge.call(["op": "toit.urls", "lon": lon, "lat": lat, "demi": demi, "n": n]) ?? [:]
        async let mns = donnees(u["mns"] as? String ?? "")
        async let mnt = donnees(u["mnt"] as? String ?? "")
        async let cls = donnees(u["classes"] as? String ?? "")
        guard let a = await mns, let b = await mnt, a.count == n * n * 4, b.count == n * n * 4 else { return (nil, "Relief LiDAR de l'IGN indisponible ici (connexion, ou zone pas encore couverte).") }
        let rgba = await cls.flatMap { pixels($0, n) } ?? Data()
        let q: [String: Any] = ["op": "toit.lidar", "mns": a.base64EncodedString(), "mnt": b.base64EncodedString(), "classes": rgba.base64EncodedString(), "n": n, "demi": demi,
                                "emprise": emprise.map { [Double($0.x), Double($0.y)] }, "largeur": module.0, "hauteur": module.1, "nombre": nombre]
        let r = await Task.detached(priority: .userInitiated) { CoreBridge.callSansVerrou(q) as? [String: Any] }.value ?? [:]
        if let e = r["erreur"] as? String { return (nil, e) }
        var rl = ReliefLidar(r, demi: demi)
        rl?.grilles = ["mns": q["mns"] ?? "", "mnt": q["mnt"] ?? "", "classes": q["classes"] ?? "", "n": n, "demi": demi]
        return (rl, "")
    }
    /// Pixels RGBA (n × n) d'une image PNG.
    private static func pixels(_ png: Data, _ n: Int) -> Data? {
        guard let src = NSBitmapImageRep(data: png)?.cgImage else { return nil }
        var buf = Data(count: n * n * 4)
        let ok = buf.withUnsafeMutableBytes { p -> Bool in
            guard let ctx = CGContext(data: p.baseAddress, width: n, height: n, bitsPerComponent: 8, bytesPerRow: n * 4, space: CGColorSpaceCreateDeviceRGB(),
                                      bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { return false }
            ctx.interpolationQuality = .none
            ctx.draw(src, in: CGRect(x: 0, y: 0, width: n, height: n))
            return true
        }
        return ok ? buf : nil
    }
    private static func donnees(_ url: String) async -> Data? {
        guard let u = URL(string: url), let (d, rep) = try? await Reseau.session.data(from: u), (rep as? HTTPURLResponse)?.statusCode == 200 else { return nil }
        return d
    }

    // MARK: Géométrie

    func centre(_ i: Int, _ j: Int) -> SIMD2<Double> { SIMD2(-demi + (Double(j) + 0.5) * pas, demi - (Double(i) + 0.5) * pas) }
    func classe(_ i: Int, _ j: Int) -> Int { i < 0 || j < 0 || i >= n || j >= n ? -1 : classes[i * n + j] }
    func h(_ i: Int, _ j: Int) -> Double { i < 0 || j < 0 || i >= n || j >= n ? 0 : Double(hauteurs[i * n + j]) }
    func batiment(_ c: Int) -> Bool { c >= 0 || c == -3 }
}
