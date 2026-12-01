import SwiftUI
import MapKit
import AppKit
import simd

// Vue en 3D de l'installation photovoltaïque (travail d'Enzo et d'Ethan, d'abord sous Windows : Installation3D.cs) :
// une maison type dont le toit a l'inclinaison des panneaux, ou l'ombrière du parking avec ses voitures, tournées selon
// l'orientation choisie, les panneaux du calcul posés dessus, l'ombre portée et la course du soleil.
// C'est une illustration, pas un plan. Le nombre de panneaux vient du calcul (cœur), la position du soleil aussi
// (« solaire.soleil ») ; ici on ne fait que dessiner. Sans internet : ni photo satellite, ni bâtiment réel à une adresse.

/// Ce que la page donne à la vue 3D (repris du calcul).
struct Parametres3D: Equatable {
    var parking = false
    var orientation = "s"
    var inclinaison = 30.0
    var panneaux = 8
    var surfacePanneau = 1.95
    var lieu = ""
    var latitude = 46.5
    // Ombrière : places par rangée, rangées, hauteur du poteau, console, entraxe des portiques
    var places = 20, files = 1
    var hp = 3.0, lc = 5.0, e = 5.0
    /// Adresse tapée sous la carte (bâtiment réel) et lieu du parking posé sur la carte (photo satellite) : options avec internet.
    var adresse: AdresseChoisie?
    var lieuParking: CGPoint?
    /// Modules posés : « panneau » (photovoltaïque), « capteur » (thermique plan vitré) ou « tubes » (tubes sous vide).
    var module = "panneau"
    /// Écart d'orientation saisi en degrés (solaire thermique, vers l'est) ; nil = orientation s / seso / eo.
    var azimut: Double?
    var nomModule: String { module == "panneau" ? "panneaux" : "capteurs" }
}

/// Rotation de la scène (rad) et azimut du pan exposé (° depuis le sud, négatif à l'est).
private func rotationDe(_ p: Parametres3D) -> Double { p.azimut.map { $0 * .pi / 180 } ?? rotationDe(p.orientation) }
private func azimutDe(_ p: Parametres3D) -> Double { p.azimut.map { -$0 } ?? azimutDe(p.orientation) }
/// Largeur et hauteur d'un module : panneau photovoltaïque ou capteur plan en portrait (≈ 1,13 m de large), tubes sous vide ≈ 2 m de haut.
private func dimensions(_ p: Parametres3D) -> (Double, Double) {
    if p.module == "tubes" { let h = 2.0; return (p.surfacePanneau / h, h) }
    let l = p.module == "capteur" ? 1.15 : 1.13
    return (l, p.surfacePanneau / l)
}

/// État de la vue (partagé entre la page et le plein écran).
final class Vue3DModele: ObservableObject {
    /// Relief LiDAR de l'IGN du lieu en cours (clé : lieu et modules), et son état.
    @Published var lidar: ReliefLidar?
    @Published var lidarCle = ""
    @Published var lidarEtat = ""
    /// Dernier relevé laser terminé (réussi ou non) : la maquette attend ce relevé avant d'être construite.
    @Published var lidarTermine = ""
    /// Maquette simple du bâtiment (cœur : « maquette.simple ») et sa clé ; parking réel (OpenStreetMap) ; photo lue par l'IA.
    @Published var modele: [String: Any]?
    @Published var modeleCle = ""
    @Published var parkingOSM: [String: Any]?
    @Published var photoLecture: NSImage?
    var photoLectureDemi = 20.0
    var lectureLancee = ""
    /// Bâtiments autour du parking (BD TOPO), en mètres autour de l'épingle.
    var voisinsParking: [(contour: [SIMD2<Double>], haut: Double)] = []
    /// Scène et faces mises en cache (la grille LiDAR donne des dizaines de milliers de faces).
    var cacheScene: (String, Scene3DCache)?

    @Published var lacet = -35.0
    @Published var tangage = 40.0
    @Published var zoom = 1.0
    @Published var decalX = 0.0
    @Published var decalY = 0.0
    @Published var mois = 6
    @Published var heure = 12.0
    @Published var pans = [true, false]
    @Published var anime = false
    /// Faîtage tourné de 90° (bouton « Inverser le sens du toit »).
    @Published var faitageTourne = false
    /// Compteur des vues toutes faites (chaque appui replace la caméra).
    @Published var vueN = 0
    /// Lecture du toit par l'IA (adresse en cours), et son état.
    @Published var lecture: LectureToitIA?
    @Published var lectureEtat = ""
    @Published var lectureEnCours = false
    var minuterie: Timer?
    func recentrer() { lacet = -35; tangage = 40; vueN += 1 }
    func vue(_ l: Double, _ t: Double = 28) { lacet = l; tangage = t; vueN += 1 }
}

private struct V3 {
    var x, y, z: Double
    static func + (a: V3, b: V3) -> V3 { V3(x: a.x + b.x, y: a.y + b.y, z: a.z + b.z) }
    static func - (a: V3, b: V3) -> V3 { V3(x: a.x - b.x, y: a.y - b.y, z: a.z - b.z) }
    static func * (a: V3, k: Double) -> V3 { V3(x: a.x * k, y: a.y * k, z: a.z * k) }
    func dot(_ b: V3) -> Double { x * b.x + y * b.y + z * b.z }
    func cross(_ b: V3) -> V3 { V3(x: y * b.z - z * b.y, y: z * b.x - x * b.z, z: x * b.y - y * b.x) }
    var unit: V3 { let l = dot(self).squareRoot(); return l > 0 ? self * (1 / l) : self }
}
private func v(_ x: Double, _ y: Double, _ z: Double) -> V3 { V3(x: x, y: y, z: z) }

private struct Coul: Equatable { var r, g, b: Double; init(_ r: Double, _ g: Double, _ b: Double) { self.r = r; self.g = g; self.b = b } }
private let bleuPanneau = Coul(32, 52, 110)

/// Une face à peindre. `support` : face sur laquelle elle est posée (dessinée juste après, si le support est vu de face) ;
/// `toiture` : dessinée après les murs ; `sol` : morceau du sol, dessiné en premier.
private struct Face {
    var pts: [V3]; var couleur: Coul; var ombree = true; var trait: Coul? = nil; var epaisseur = 0.6
    var support = -1; var toiture = false; var sol = false; var photo = false
    /// Trait sur les arêtes : nil = selon la matière.
    var arete: Bool? = nil
}

/// Enveloppe de cache (la scène est privée à ce fichier).
struct Scene3DCache { fileprivate let sc: Scene3D; fileprivate let rendu: [FaceRendu] }

/// Scène calculée : faces, panneaux posés, place disponible, cadrage.
fileprivate struct Scene3D {
    var faces: [Face] = []
    var poses = 0, capacite = 0
    var pente = 0.0
    var centreZ = 2.5, recul = 34.0, rayon = 7.5
    /// Photo aérienne plaquée au sol (internet) : adresse de l'image et demi-côté couvert (m).
    var photo: String?; var photoDemi = 0.0
    var forme = ""; var adressePos: V3?
}

private let W = 620.0, H = 380.0
private let Longueur = 11.0, Profondeur = 8.0, Murs = 3.0
private let LargeurPlace = 2.5   // AcierBoisModules.OmbrierePV.LargeurPlace (cœur)
private let nomsMois = ["janvier", "février", "mars", "avril", "mai", "juin", "juillet", "août", "septembre", "octobre", "novembre", "décembre"]

private func rotationDe(_ o: String) -> Double { (o == "seso" ? 45 : o == "eo" ? 90 : 0) * .pi / 180 }
private func azimutDe(_ o: String) -> Double { o == "seso" ? -45 : o == "eo" ? -90 : 0 }
private func normaliser(_ a: Double) -> Double { var a = a; while a > 180 { a -= 360 }; while a < -180 { a += 360 }; return a }
private func nomAzimut(_ az: Double) -> String {
    let noms = ["sud", "sud-ouest", "ouest", "nord-ouest", "nord", "nord-est", "est", "sud-est"]
    return noms[((Int((az / 45).rounded()) % 8) + 8) % 8]
}

// MARK: Scènes

private func sceneMaison(_ p: Parametres3D, pans: [Bool]) -> Scene3D {
    var sc = Scene3D()
    let pente = min(max(p.inclinaison, 0), 60); sc.pente = pente
    let t = tan(pente * .pi / 180), demi = Profondeur / 2, faitage = Murs + demi * t
    let rot = rotationDe(p)
    func R(_ x: Double, _ y: Double, _ z: Double) -> V3 { v(x * cos(rot) - y * sin(rot), x * sin(rot) + y * cos(rot), z) }
    let L = Longueur / 2
    var f: [Face] = [Face(pts: [v(-11, -11, -0.01), v(11, -11, -0.01), v(11, 11, -0.01), v(-11, 11, -0.01)], couleur: Coul(150, 190, 120), ombree: false, trait: Coul(150, 190, 120))]
    let mur = Coul(238, 228, 210), toit = Coul(176, 92, 70)
    f.append(Face(pts: [R(-L, -demi, 0), R(L, -demi, 0), R(L, -demi, Murs), R(-L, -demi, Murs)], couleur: mur))
    f.append(Face(pts: [R(-L, demi, 0), R(L, demi, 0), R(L, demi, Murs), R(-L, demi, Murs)], couleur: mur))
    f.append(Face(pts: [R(-L, -demi, 0), R(-L, demi, 0), R(-L, demi, Murs), R(-L, 0, faitage), R(-L, -demi, Murs)], couleur: mur))
    f.append(Face(pts: [R(L, -demi, 0), R(L, demi, 0), R(L, demi, Murs), R(L, 0, faitage), R(L, -demi, Murs)], couleur: mur))
    let panExpose = f.count, facade = 1
    // Toit avec débords (0,35 m en bas de pente et sur les pignons), plus net qu'un toit au ras des murs
    let o = 0.35, zb = Murs - o * t
    f.append(Face(pts: [R(-L - o, -demi - o, zb), R(L + o, -demi - o, zb), R(L + o, 0, faitage), R(-L - o, 0, faitage)], couleur: toit))
    f.append(Face(pts: [R(-L - o, demi + o, zb), R(L + o, demi + o, zb), R(L + o, 0, faitage), R(-L - o, 0, faitage)], couleur: toit))
    // Porte et fenêtre sur la façade exposée, pour lire l'échelle
    f.append(Face(pts: [R(-3.2, -demi - 0.02, 0), R(-2.2, -demi - 0.02, 0), R(-2.2, -demi - 0.02, 2.1), R(-3.2, -demi - 0.02, 2.1)], couleur: Coul(120, 84, 60), support: facade))
    f.append(Face(pts: [R(0.5, -demi - 0.02, 1), R(2.0, -demi - 0.02, 1), R(2.0, -demi - 0.02, 2.2), R(0.5, -demi - 0.02, 2.2)], couleur: Coul(170, 205, 230), support: facade))
    // Panneaux en portrait (1,13 m de large), rangées du bas du pan vers le faîtage ; pan exposé d'abord, puis l'autre s'il est coché
    let (l, h) = dimensions(p); let marge = 0.4, jeu = 0.03
    let cp = cos(pente * .pi / 180), sp = sin(pente * .pi / 180), rampant = demi / cp
    let colonnes = max(0, Int((Longueur - 2 * marge + jeu) / (l + jeu))), rangees = max(0, Int((rampant - 2 * marge + jeu) / (h + jeu)))
    let cotes = [1.0, -1.0].enumerated().filter { pans[$0.offset] }.map(\.element)
    sc.capacite = colonnes * rangees * cotes.count
    sc.poses = min(p.panneaux, sc.capacite)
    var restants = sc.poses
    for s in cotes {
        let ici = min(restants, colonnes * rangees); restants -= ici
        let u = v(1, 0, 0), vv = v(0, s * cp, sp), nrm = v(0, -s * sp, cp)
        let origine = v(-L, -s * demi, Murs) + nrm * 0.08
        let support = s == 1 ? panExpose : panExpose + 1
        for k in 0..<ici {
            let r = k / max(1, colonnes), c = k % max(1, colonnes)
            let dansRangee = min(colonnes, ici - r * colonnes)
            let debut = (Longueur - Double(dansRangee) * (l + jeu) + jeu) / 2
            let p0 = origine + u * (debut + Double(c) * (l + jeu)) + vv * (marge + Double(r) * (h + jeu))
            let q = [p0, p0 + u * l, p0 + u * l + vv * h, p0 + vv * h].map { R($0.x, $0.y, $0.z) }
            f.append(Face(pts: q, couleur: bleuPanneau, trait: Coul(200, 210, 225), epaisseur: 0.8, support: support))
        }
    }
    sc.faces = f
    return sc
}

/// Parking : enrobé, places marquées, voitures, portiques (poteau et console) et panneaux sur chaque console.
/// Une ombrière par rangée, rangées séparées par une allée de 6 m ; poteaux côté bas (sud), console vers le nord.
private func sceneParking(_ p: Parametres3D) -> Scene3D {
    var sc = Scene3D()
    let pente = min(max(p.inclinaison, 0), 30); sc.pente = pente
    let places = min(max(p.places, 1), 2000), files = min(max(p.files, 1), 100)
    let hpP = max(1, p.hp), D = max(0.5, p.lc), eP = max(0.5, p.e)
    let t = tan(pente * .pi / 180), L = Double(places) * LargeurPlace, demiL = L / 2
    let allee = 6.0, pasFile = D + allee, profondeur = Double(files) * D + Double(files - 1) * allee
    let rot = rotationDe(p)
    func R(_ x: Double, _ y: Double, _ z: Double) -> V3 { v(x * cos(rot) - y * sin(rot), x * sin(rot) + y * cos(rot), z) }
    let sol = max(demiL, profondeur / 2) + 25
    var f: [Face] = [Face(pts: [v(-sol, -sol, -0.01), v(sol, -sol, -0.01), v(sol, sol, -0.01), v(-sol, sol, -0.01)], couleur: Coul(222, 224, 219), ombree: false, trait: Coul(222, 224, 219))]
    if let lp = p.lieuParking {   // lieu posé sur la carte : photo satellite sous le parking, sol en 8 × 8 carreaux
        // Photo aérienne du pays (IGN en France, source nationale ou mosaïque Copernicus ailleurs), comme pour un bâtiment
        let u = CoreBridge.call(["op": "adresse.urlsBatiment", "lon": Double(lp.x), "lat": Double(lp.y), "pays": p.adresse?.pays ?? "FR", "demi": sol, "pixels": 1024]) ?? [:]
        sc.photo = u["photo"] as? String; sc.photoDemi = sol
        f += carreauxPhoto(sol)
    }
    let enrobe = Coul(92, 96, 102), blanc = Coul(235, 235, 235)
    f.append(Face(pts: [R(-demiL - 1.5, -profondeur / 2 - allee, 0), R(demiL + 1.5, -profondeur / 2 - allee, 0), R(demiL + 1.5, profondeur / 2 + 1, 0), R(-demiL - 1.5, profondeur / 2 + 1, 0)], couleur: enrobe, ombree: false, sol: true))
    let voitures = places * files <= 400          // au-delà, trop de détails : structure et panneaux seulement
    let pasVoiture = max(1, Int((Double(places * files) * 0.75 / 90).rounded(.up)))   // au plus 90 voitures
    let teintes = [Coul(178, 34, 34), Coul(30, 64, 140), Coul(228, 228, 232), Coul(35, 35, 40), Coul(125, 135, 145), Coul(20, 95, 70), Coul(200, 150, 40)]
    let acier = Coul(170, 175, 182), vitre = Coul(58, 78, 98), pneu = Coul(25, 25, 28), jante = Coul(190, 194, 200), noirMat = Coul(40, 42, 46)
    let (l, h) = dimensions(p); let jeu = 0.02, cp = cos(pente * .pi / 180), sp = sin(pente * .pi / 180)
    let rampant = D / cp
    let colonnes = max(0, Int(((L + jeu) / (l + jeu)).rounded(.down))), rangees = max(0, Int(((rampant + jeu) / (h + jeu)).rounded(.down)))
    let parOmbriere = colonnes * rangees
    sc.capacite = parOmbriere * files
    sc.poses = min(p.panneaux, sc.capacite)
    var restants = sc.poses
    let portiques = Int((L / eP).rounded(.up)) + 1
    let pas = L / Double(max(1, portiques - 1))

    func quad(_ a: V3, _ b: V3, _ c: V3, _ d: V3, _ col: Coul, _ ombree: Bool = true) { f.append(Face(pts: [a, b, c, d], couleur: col, ombree: ombree)) }
    func boite(_ x0: Double, _ x1: Double, _ y0: Double, _ y1: Double, _ z0: Double, _ z1: Double, _ c: Coul) {
        quad(R(x0, y0, z1), R(x1, y0, z1), R(x1, y1, z1), R(x0, y1, z1), c)
        quad(R(x0, y0, z0), R(x1, y0, z0), R(x1, y0, z1), R(x0, y0, z1), c)
        quad(R(x0, y1, z0), R(x1, y1, z0), R(x1, y1, z1), R(x0, y1, z1), c)
        quad(R(x0, y0, z0), R(x0, y1, z0), R(x0, y1, z1), R(x0, y0, z1), c)
        quad(R(x1, y0, z0), R(x1, y1, z0), R(x1, y1, z1), R(x1, y0, z1), c)
    }
    func extruder(_ pr: [(Double, Double)], _ xa: Double, _ xb: Double, _ yo: Double, _ cote: Coul, _ dessus: (Int) -> Coul) {
        f.append(Face(pts: pr.map { R(xa, yo + $0.0, $0.1) }, couleur: cote))
        f.append(Face(pts: pr.map { R(xb, yo + $0.0, $0.1) }, couleur: cote))
        for i in 0..<pr.count {
            let a = pr[i], b = pr[(i + 1) % pr.count]
            quad(R(xa, yo + a.0, a.1), R(xb, yo + a.0, a.1), R(xb, yo + b.0, b.1), R(xa, yo + b.0, b.1), dessus(i))
        }
    }
    func roue(_ xa: Double, _ xb: Double, _ yc: Double, _ ext: Double) {
        let rr = 0.33, nb = 8
        let pr = (0..<nb).map { i in (yc + rr * cos(2 * .pi * Double(i) / Double(nb)), rr + rr * sin(2 * .pi * Double(i) / Double(nb))) }
        extruder(pr, xa, xb, 0, pneu) { _ in pneu }
        f.append(Face(pts: (0..<nb).map { i in R(ext, yc + 0.2 * cos(2 * .pi * Double(i) / Double(nb)), rr + 0.2 * sin(2 * .pi * Double(i) / Double(nb))) }, couleur: jante))
    }
    // Voiture garée, nez vers le fond de la place (+y) : caisse galbée, habitacle vitré, roues, pare-chocs, rétroviseurs, phares et feux
    func voiture(_ xc: Double, _ y0: Double, _ c: Coul) {
        let la = 1.8, x0 = xc - la / 2, x1 = xc + la / 2
        for yr in [0.85, 3.45] { roue(x0 + 0.04, x0 + 0.26, y0 + yr, x0 + 0.035); roue(x1 - 0.26, x1 - 0.04, y0 + yr, x1 - 0.035) }
        var caisse: [(Double, Double)] = [(0.05, 0.34), (0.0, 0.55), (0.02, 0.72), (0.12, 0.84), (0.4, 0.9), (1.0, 0.93), (1.3, 0.97), (3.0, 0.97), (3.5, 0.92), (3.95, 0.84), (4.22, 0.74), (4.3, 0.6), (4.28, 0.42), (4.2, 0.34)]
        let basDebut = caisse.count - 1
        for yc in [3.45, 0.85] { for a in stride(from: 0, through: 180, by: 30) { caisse.append((yc + 0.42 * cos(Double(a) * .pi / 180), 0.33 + 0.42 * sin(Double(a) * .pi / 180))) } }
        extruder(caisse, x0, x1, y0, c) { $0 >= basDebut ? noirMat : c }
        let cabine: [(Double, Double)] = [(1.05, 0.95), (1.55, 1.38), (1.8, 1.45), (2.7, 1.45), (3.05, 0.97)]
        extruder(cabine, x0 + 0.1, x1 - 0.1, y0, vitre) { $0 == 0 || $0 == 3 ? vitre : c }
        let montants: [[(Double, Double)]] = [[(3.05, 0.97), (2.9, 0.97), (2.6, 1.45), (2.7, 1.45)], [(2.18, 0.97), (2.3, 0.97), (2.3, 1.45), (2.18, 1.45)], [(1.05, 0.95), (1.4, 0.95), (1.8, 1.45), (1.55, 1.38)]]
        for xm in [x0 + 0.096, x1 - 0.096] { for m in montants { f.append(Face(pts: m.map { R(xm, y0 + $0.0, $0.1) }, couleur: c)) } }
        boite(x0 + 0.12, x1 - 0.12, y0 + 1.78, y0 + 2.72, 1.45, 1.48, c)
        quad(R(x0 + 0.55, y0 + 4.305, 0.42), R(x1 - 0.55, y0 + 4.305, 0.42), R(x1 - 0.55, y0 + 4.305, 0.6), R(x0 + 0.55, y0 + 4.305, 0.6), noirMat, false)
        boite(x0 + 0.02, x1 - 0.02, y0 - 0.05, y0 + 0.12, 0.3, 0.5, noirMat)
        boite(x0 + 0.02, x1 - 0.02, y0 + 4.18, y0 + 4.35, 0.3, 0.5, noirMat)
        boite(x0 - 0.16, x0, y0 + 2.95, y0 + 3.08, 0.98, 1.1, c)
        boite(x1, x1 + 0.16, y0 + 2.95, y0 + 3.08, 0.98, 1.1, c)
        for xf in [x0 + 0.12, x1 - 0.52] {
            quad(R(xf, y0 + 4.23, 0.62), R(xf + 0.4, y0 + 4.23, 0.62), R(xf + 0.4, y0 + 4.18, 0.75), R(xf, y0 + 4.18, 0.75), Coul(250, 246, 220), false)
            quad(R(xf, y0 - 0.005, 0.66), R(xf + 0.4, y0 - 0.005, 0.66), R(xf + 0.4, y0 + 0.03, 0.8), R(xf, y0 + 0.03, 0.8), Coul(210, 25, 25), false)
        }
    }

    for fi in 0..<files {
        let yA = -profondeur / 2 + Double(fi) * pasFile
        func Z(_ y: Double) -> Double { hpP + (y - yA) * t }
        for k in 0...places {
            let x = -demiL + Double(k) * LargeurPlace
            f.append(Face(pts: [R(x - 0.06, yA, 0.005), R(x + 0.06, yA, 0.005), R(x + 0.06, yA + D, 0.005), R(x - 0.06, yA + D, 0.005)], couleur: blanc, ombree: false, sol: true))
        }
        if voitures {
            for k in 0..<places where !((k + 2 * fi) % 4 == 3 || (k + fi) % pasVoiture != 0) {
                voiture(-demiL + (Double(k) + 0.5) * LargeurPlace, yA + max(0.3, (D - 4.3) / 2), teintes[(k * 5 + fi * 3 + 2) % teintes.count])
            }
        }
        for k in 0..<portiques {
            let x = -demiL + Double(k) * pas, y = yA + 0.2
            boite(x - 0.15, x + 0.15, y - 0.15, y + 0.15, 0, Z(y) - 0.25, acier)
            quad(R(x - 0.1, yA, Z(yA) - 0.25), R(x + 0.1, yA, Z(yA) - 0.25), R(x + 0.1, yA + D, Z(yA + D) - 0.25), R(x - 0.1, yA + D, Z(yA + D) - 0.25), acier)
        }
        let ici = min(restants, parOmbriere); restants -= ici
        let u = v(1, 0, 0), vv = v(0, cp, sp), origine = v(-demiL, yA, Z(yA) + 0.05)
        let debut = (L - Double(colonnes) * (l + jeu) + jeu) / 2, marge = (rampant - Double(rangees) * (h + jeu) + jeu) / 2
        for k in 0..<ici {
            let r = k / max(1, colonnes), c = k % max(1, colonnes)
            let p0 = origine + u * (debut + Double(c) * (l + jeu)) + vv * (marge + Double(r) * (h + jeu))
            let q = [p0, p0 + u * l, p0 + u * l + vv * h, p0 + vv * h].map { R($0.x, $0.y, $0.z) }
            f.append(Face(pts: q, couleur: bleuPanneau, trait: Coul(200, 210, 225), epaisseur: 0.8, toiture: true))   // au-dessus des voitures
        }
    }
    sc.rayon = max(7.5, (demiL * demiL + profondeur * profondeur / 4).squareRoot())
    sc.centreZ = hpP / 2
    sc.recul = 34 * sc.rayon / 7.5
    sc.faces = f
    return sc
}

/// Sol découpé en 8 × 8 carreaux recouverts de la photo aérienne (chaque carreau suit bien la perspective).
private func carreauxPhoto(_ sol: Double) -> [Face] {
    var f: [Face] = []
    for i in 0..<8 { for j in 0..<8 {
        let xa = -sol + sol * Double(i) / 4, xb = -sol + sol * Double(i + 1) / 4, ya = -sol + sol * Double(j) / 4, yb = -sol + sol * Double(j + 1) / 4
        f.append(Face(pts: [v(xa, ya, -0.005), v(xb, ya, -0.005), v(xb, yb, -0.005), v(xa, yb, -0.005)], couleur: Coul(150, 190, 120), ombree: false, epaisseur: 0, sol: true, photo: true))
    } }
    return f
}

private func contient(_ c: [CGPoint], _ x: Double, _ y: Double) -> Bool {
    var d = false; var j = c.count - 1
    for i in 0..<c.count { if (c[i].y > y) != (c[j].y > y) && x < (c[j].x - c[i].x) * (y - c[i].y) / (c[j].y - c[i].y) + c[i].x { d.toggle() }; j = i }
    return d
}
private func distanceBord(_ c: [CGPoint], _ x: Double, _ y: Double) -> Double {
    var d = Double.greatestFiniteMagnitude; var j = c.count - 1
    for i in 0..<c.count {
        let dx = c[i].x - c[j].x, dy = c[i].y - c[j].y, l2 = dx * dx + dy * dy
        let k = l2 > 0 ? min(max(((x - c[j].x) * dx + (y - c[j].y) * dy) / l2, 0), 1) : 0
        d = min(d, hypot(c[j].x + k * dx - x, c[j].y + k * dy - y)); j = i
    }
    return d
}

/// Scène du bâtiment réel (BD TOPO ou OpenStreetMap) : murs sur l'emprise, hauteur réelle, façades types ;
/// bâtiment bas : toit à deux pans (pente = inclinaison saisie), panneaux sur les pans cochés ;
/// bâtiment haut ou grand : toit-terrasse, rangées inclinées tournées selon l'orientation saisie.
/// Lecture du toit par l'IA embarquée (cœur : LectureToit), en mètres autour du centre du bâtiment.
struct LectureToitIA: Equatable {
    struct Obstacle: Equatable { var type: String; var x, y, rayon: Double }
    var forme = "", faitage: Double?, azimut: Double?, orientation: String?
    var obstacles: [Obstacle] = []
    var ombres: [String] = []
    var confiance = "faible", remarque = ""
    init(_ r: [String: Any]) {
        forme = r["forme"] as? String ?? ""; faitage = r["faitage"] as? Double; azimut = r["azimut"] as? Double; orientation = r["orientation"] as? String
        obstacles = (r["obstacles"] as? [[String: Any]] ?? []).map { Obstacle(type: $0["type"] as? String ?? "autre", x: $0["x"] as? Double ?? 0, y: $0["y"] as? Double ?? 0, rayon: $0["rayon"] as? Double ?? 0.6) }
        ombres = r["ombres"] as? [String] ?? []; confiance = r["confiance"] as? String ?? "faible"; remarque = r["remarque"] as? String ?? ""
    }
}

private func sceneBatiment(_ p: Parametres3D, _ b: Batiment3D, _ a: AdresseChoisie, pans: [Bool], tourne: Bool, lecture: LectureToitIA? = nil) -> Scene3D {
    var sc = Scene3D()
    let cx = b.emprise.map(\.x).reduce(0, +) / Double(b.emprise.count), cy = b.emprise.map(\.y).reduce(0, +) / Double(b.emprise.count)
    let plan = b.emprise.map { CGPoint(x: $0.x - cx, y: $0.y - cy) }
    sc.adressePos = v(-cx, -cy, 0)
    sc.rayon = max(7.5, plan.map { hypot($0.x, $0.y) }.max() ?? 7.5)
    let murs = max(2.5, b.hauteur)
    let pente = min(max(p.inclinaison, 0), 60); sc.pente = pente
    let t = tan(pente * .pi / 180)
    let mur = Coul(238, 228, 210), toit = Coul(176, 92, 70), terrasse = Coul(170, 170, 165), cadre = Coul(200, 210, 225)
    let sol = sc.rayon * 1.5
    // Photo aérienne du pays, centrée sur le centre du bâtiment
    let kx = 111_320 * cos(a.lat * .pi / 180), ky = 110_574.0
    let u0 = CoreBridge.call(["op": "adresse.urlsBatiment", "lon": a.lon + cx / kx, "lat": a.lat + cy / ky, "pays": a.pays, "demi": sol, "pixels": 1024]) ?? [:]
    sc.photo = u0["photo"] as? String; sc.photoDemi = sol
    var f: [Face] = [Face(pts: [v(-sol, -sol, -0.01), v(sol, -sol, -0.01), v(sol, sol, -0.01), v(-sol, sol, -0.01)], couleur: Coul(150, 190, 120), ombree: false, trait: Coul(150, 190, 120))]
    f += carreauxPhoto(sol)
    let (l, h) = dimensions(p); let marge = 0.4, jeu = 0.03
    func libre(_ q: CGPoint) -> Bool { contient(plan, q.x, q.y) && distanceBord(plan, q.x, q.y) >= marge }
    // Obstacles lus par l'IA : aucun module à moins de leur place libre (cœur : LectureToit.rayonLibre)
    let obstacles = lecture?.obstacles ?? []
    func horsObstacles(_ coins: [CGPoint]) -> Bool {
        obstacles.allSatisfy { o in !contient(coins, o.x, o.y) && distanceBord(coins, o.x, o.y) >= o.rayon }
    }
    func objet(_ o: LectureToitIA.Obstacle, z: Double) {
        let (c, d, haut): (Coul, Double, Double) = o.type == "cheminée" ? (Coul(150, 82, 62), 0.30, 1.0) : o.type == "fenêtre de toit" ? (Coul(58, 78, 98), 0.40, 0.06)
            : o.type == "lucarne" ? (Coul(238, 228, 210), 0.60, 0.9) : (Coul(120, 122, 128), 0.25, 0.5)
        let x0 = o.x - d, x1 = o.x + d, y0 = o.y - d, y1 = o.y + d, z0 = z - 0.3, z1 = z + haut
        f.append(Face(pts: [v(x0, y0, z1), v(x1, y0, z1), v(x1, y1, z1), v(x0, y1, z1)], couleur: c))
        for (pa, pb) in [((x0, y0), (x1, y0)), ((x1, y0), (x1, y1)), ((x1, y1), (x0, y1)), ((x0, y1), (x0, y0))] {
            f.append(Face(pts: [v(pa.0, pa.1, z0), v(pb.0, pb.1, z0), v(pb.0, pb.1, z1), v(pa.0, pa.1, z1)], couleur: c))
        }
    }
    var porteFaite = false
    // Façade type d'un mur (a → c) : fenêtres à chaque niveau, porte sur le mur long tourné vers le sud
    func facade(_ a: CGPoint, _ c: CGPoint) {
        let support = f.count - 1
        let dx = c.x - a.x, dy = c.y - a.y, lg = hypot(dx, dy)
        if lg < 2.2 { return }
        let u = v(dx / lg, dy / lg, 0), dehors = v(u.y, -u.x, 0) * 0.04
        let niveaux = b.etages > 0 ? b.etages : max(1, Int((murs / 2.8).rounded()))
        let hn = murs / Double(niveaux), nb = max(1, Int((lg - 1.2) / 3)), pas = lg / Double(nb)
        func pt(_ s: Double, _ z: Double) -> V3 { v(a.x, a.y, 0) + u * s + v(0, 0, z) + dehors }
        for j in 0..<niveaux {
            let z0 = Double(j) * hn + min(0.9, hn * 0.32), hf = min(1.35, hn * 0.48)
            if z0 + hf > murs - 0.2 { continue }
            for i in 0..<nb {
                let s = (Double(i) + 0.5) * pas, lf = min(1.15, pas * 0.45)
                f.append(Face(pts: [pt(s - lf / 2, z0), pt(s + lf / 2, z0), pt(s + lf / 2, z0 + hf), pt(s - lf / 2, z0 + hf)], couleur: Coul(96, 128, 150), trait: Coul(245, 245, 240), epaisseur: 1.1, support: support))
            }
        }
        if lg >= 5 && u.x > 0.7 && !porteFaite {
            porteFaite = true
            let s = lg * 0.3, z = min(2.15, hn * 0.8)
            f.append(Face(pts: [pt(s - 0.5, 0), pt(s + 0.5, 0), pt(s + 0.5, z), pt(s - 0.5, z)], couleur: Coul(110, 78, 56), trait: Coul(70, 50, 36), epaisseur: 0.8, support: support))
        }
    }
    if b.deuxPans {
        sc.forme = "toit à deux pans"
        let ang = (lecture?.faitage.map { ($0 + (tourne ? 90 : 0)).truncatingRemainder(dividingBy: 180) } ?? (tourne ? b.toitTourne : b.toit).faitage) * .pi / 180
        let u = CGPoint(x: cos(ang), y: sin(ang)), n = CGPoint(x: -sin(ang), y: cos(ang))
        func S(_ q: CGPoint) -> Double { q.x * n.x + q.y * n.y }
        func A(_ q: CGPoint) -> Double { q.x * u.x + q.y * u.y }
        let smin = plan.map(S).min()!, smax = plan.map(S).max()!, sr = (smin + smax) / 2, D = (smax - smin) / 2
        func Z(_ q: CGPoint) -> Double { murs + t * max(0, D - abs(S(q) - sr)) }
        var pts: [CGPoint] = []
        for i in 0..<plan.count {
            let a = plan[i], c = plan[(i + 1) % plan.count]
            pts.append(a)
            let da = S(a) - sr, dc = S(c) - sr
            if da * dc < 0 { let k = da / (da - dc); pts.append(CGPoint(x: a.x + k * (c.x - a.x), y: a.y + k * (c.y - a.y))) }
        }
        for i in 0..<pts.count {
            let a = pts[i], c = pts[(i + 1) % pts.count]
            f.append(Face(pts: [v(a.x, a.y, 0), v(c.x, c.y, 0), v(c.x, c.y, Z(c)), v(a.x, a.y, Z(a))], couleur: mur))
            facade(a, c)
        }
        var sens = n.y < 0 ? 1.0 : -1.0
        if abs(n.y) < 1e-6 { sens = n.x < 0 ? 1 : -1 }
        var indicePan = [-1, -1]
        for (cote, i) in [(sens, 0), (-sens, 1)] {
            let pan = pts.filter { cote * (S($0) - sr) >= -1e-6 }.map { v($0.x, $0.y, Z($0)) }
            if pan.count < 3 { continue }
            indicePan[i] = f.count
            f.append(Face(pts: pan, couleur: toit, toiture: true))
        }
        let cosp = cos(pente * .pi / 180), sinp = sin(pente * .pi / 180)
        let amin = plan.map(A).min()!, amax = plan.map(A).max()!, rampant = D / max(cosp, 0.05)
        var places: [([V3], Int)] = []
        for (cote, i) in [(sens, 0), (-sens, 1)] where pans[i] && indicePan[i] >= 0 {
            func P(_ a: Double, _ m: Double) -> CGPoint { let s = sr + cote * (D - m * cosp); return CGPoint(x: a * u.x + s * n.x, y: a * u.y + s * n.y) }
            func Sur(_ a: Double, _ m: Double) -> V3 { let q = P(a, m); return v(q.x, q.y, murs + m * sinp + 0.08) }
            var m = marge
            while m + h <= rampant - marge + 1e-6 {
                var a = amin + marge
                while a + l <= amax - marge + 1e-6 {
                    let coins = [P(a, m), P(a + l, m), P(a + l, m + h), P(a, m + h)]
                    if coins.allSatisfy(libre) && horsObstacles(coins) { places.append(([Sur(a, m), Sur(a + l, m), Sur(a + l, m + h), Sur(a, m + h)], indicePan[i])) }
                    a += l + jeu
                }
                m += h + jeu
            }
        }
        sc.capacite = places.count; sc.poses = min(p.panneaux, sc.capacite)
        for (coins, support) in places.prefix(sc.poses) { f.append(Face(pts: coins, couleur: bleuPanneau, trait: cadre, epaisseur: 0.8, support: support)) }
        for o in obstacles where contient(plan, o.x, o.y) { objet(o, z: Z(CGPoint(x: o.x, y: o.y))) }
        sc.centreZ = (murs + t * D) / 2
    } else {
        sc.forme = "toit-terrasse"
        for i in 0..<plan.count {
            let a = plan[i], c = plan[(i + 1) % plan.count]
            f.append(Face(pts: [v(a.x, a.y, 0), v(c.x, c.y, 0), v(c.x, c.y, murs), v(a.x, a.y, murs)], couleur: mur))
            facade(a, c)
        }
        let dessus = f.count
        f.append(Face(pts: plan.map { v($0.x, $0.y, murs) }, couleur: terrasse, toiture: true))
        let rot = rotationDe(p)
        func R(_ x: Double, _ y: Double) -> CGPoint { CGPoint(x: x * cos(rot) - y * sin(rot), y: x * sin(rot) + y * cos(rot)) }
        let sinp = sin(pente * .pi / 180), cosp = cos(pente * .pi / 180), pas = h * cosp + 2 * h * sinp + 0.3
        var places: [(Double, Double)] = []
        var y = -sc.rayon
        while y <= sc.rayon {
            var x = -sc.rayon
            while x <= sc.rayon { let coins = [R(x, y), R(x + l, y), R(x + l, y + h * cosp), R(x, y + h * cosp)]; if coins.allSatisfy(libre) && horsObstacles(coins) { places.append((x, y)) }; x += l + jeu }
            y += pas
        }
        sc.capacite = places.count; sc.poses = min(p.panneaux, sc.capacite)
        func P3(_ x: Double, _ y: Double, _ z: Double) -> V3 { let q = R(x, y); return v(q.x, q.y, z) }
        for (x, y) in places.prefix(sc.poses) {
            f.append(Face(pts: [P3(x, y, murs + 0.15), P3(x + l, y, murs + 0.15), P3(x + l, y + h * cosp, murs + 0.15 + h * sinp), P3(x, y + h * cosp, murs + 0.15 + h * sinp)], couleur: bleuPanneau, trait: cadre, epaisseur: 0.8, support: dessus))
        }
        for o in obstacles where contient(plan, o.x, o.y) { objet(o, z: murs + 0.3) }
        sc.centreZ = murs / 2
    }
    sc.recul = 34 * sc.rayon / 7.5 + max(0, sc.centreZ - 2.5) * 1.5
    sc.faces = f
    return sc
}

/// Scène tirée du relief LiDAR de l'IGN : le vrai toit (pans lissés, obstacles), les murs suivant l'emprise relevée,
/// les volumes voisins (bâtiments, arbres) en blanc, la photo aérienne au sol et les modules posés par le cœur sur les vrais pans.
/// `parking` : ombrière (pas de bâtiment ; les alentours seulement, hors de l'emprise du parking).
private func sceneLidar(_ r: ReliefLidar, photo: String?, emprise: [CGPoint] = [], parking: (demiL: Double, demiP: Double, rot: Double, dx: Double, dy: Double)? = nil,
                        voisinsBdTopo: [(contour: [SIMD2<Double>], haut: Double)]? = nil) -> [Face] {
    var f: [Face] = []
    let toit = Coul(176, 92, 70), terrasse = Coul(170, 170, 165), mur = Coul(238, 228, 210), voisin = Coul(236, 236, 231), obstacle = Coul(205, 200, 194)
    let feuillage = Coul(110, 150, 92), tronc = Coul(120, 90, 66)
    func dansParking(_ x: Double, _ y: Double) -> Bool {
        guard let pk = parking else { return false }
        let x = x - pk.dx, y = y - pk.dy
        let u = x * cos(-pk.rot) - y * sin(-pk.rot), w = x * sin(-pk.rot) + y * cos(-pk.rot)
        return abs(u) < pk.demiL + 3 && abs(w) < pk.demiP + 9
    }
    func prisme(_ contour: [SIMD2<Double>], bas: Double, haut: Double, dessus: Coul, cote: Coul) {
        guard contour.count >= 3 else { return }
        f.append(Face(pts: contour.map { v($0.x, $0.y, haut) }, couleur: dessus, toiture: true))
        let bord = r.demi - r.pas * 0.6
        for k in 0..<contour.count {
            let a = contour[k], b = contour[(k + 1) % contour.count]
            // Pas de mur factice là où le bâtiment est coupé par le bord de la zone relevée
            if (abs(a.x) > bord && abs(b.x) > bord && abs(a.x - b.x) < 0.01) || (abs(a.y) > bord && abs(b.y) > bord && abs(a.y - b.y) < 0.01) { continue }
            f.append(Face(pts: [v(a.x, a.y, bas), v(b.x, b.y, bas), v(b.x, b.y, haut), v(a.x, a.y, haut)], couleur: cote))
        }
    }
    // Hauteur du toit en un point : plan du pan dessous, sinon la grille lissée
    func hauteurToit(_ x: Double, _ y: Double) -> Double {
        let j = Int(((x + r.demi) / r.pas).rounded(.down)), i = Int(((r.demi - y) / r.pas).rounded(.down))
        let c = r.classe(i, j)
        if c >= 0 { let p = r.pans[c]; return p.a * x + p.b * y + p.c }
        let z = r.h(i, j); return z > 1 ? z : r.hauteurBatiment
    }
    // Toit : un polygone net par pan, posé sur son plan. Les sommets proches du contour du bâtiment y sont collés,
    // et les sommets voisins de deux pans sont fusionnés : ni fente entre les pans, ni bord en dents de scie.
    let pansVus = r.pans.filter { $0.pente <= 60 && $0.surface >= 1.5 && (r.contours[$0.id]?.count ?? 0) >= 3 }
    func versEmprise(_ q: SIMD2<Double>) -> SIMD2<Double> {
        guard emprise.count >= 3 else { return q }
        var best = q, dmin = 0.8
        for k in 0..<emprise.count {
            let a = SIMD2(Double(emprise[k].x), Double(emprise[k].y)), b = SIMD2(Double(emprise[(k + 1) % emprise.count].x), Double(emprise[(k + 1) % emprise.count].y))
            let ab = b - a, l2 = (ab * ab).sum(); if l2 < 1e-6 { continue }
            let t = min(1, max(0, ((q - a) * ab).sum() / l2)), pr = a + ab * t, d = ((q - pr) * (q - pr)).sum().squareRoot()
            if d < dmin { dmin = d; best = pr }
        }
        for e in emprise { let ee = SIMD2(Double(e.x), Double(e.y)); if ((ee - best) * (ee - best)).sum() < 0.36 { return ee } }
        return best
    }
    var sommets: [[SIMD2<Double>]] = pansVus.map { pan in r.contours[pan.id]!.map(versEmprise) }
    var tous: [(Int, Int)] = []; for (pi, c) in sommets.enumerated() { for k in c.indices { tous.append((pi, k)) } }
    for (n1, (p1, k1)) in tous.enumerated() {
        var groupe = [(p1, k1)], somme = sommets[p1][k1]
        for (p2, k2) in tous[(n1 + 1)...] where p2 != p1 {
            let d = sommets[p1][k1] - sommets[p2][k2]
            if (d * d).sum() < 0.2 { groupe.append((p2, k2)); somme += sommets[p2][k2] }
        }
        if groupe.count > 1 { let m = somme / Double(groupe.count); for (pp, kk) in groupe { sommets[pp][kk] = m } }
    }
    // Grand toit plat (plus de la moitié de l'emprise) : le contour réel du bâtiment, à la hauteur du plan, sans marches
    let aireEmprise: Double = {
        guard emprise.count >= 3 else { return 0 }
        var a2 = 0.0; for k in 0..<emprise.count { let p = emprise[k], q = emprise[(k + 1) % emprise.count]; a2 += Double(p.x * q.y - q.x * p.y) }
        return abs(a2) / 2
    }()
    // Pans plats à la même hauteur (à 0,8 m près du plus grand) couvrant ensemble plus de la moitié de l'emprise : un seul toit-terrasse
    var fondus = Set<Int>()
    if aireEmprise > 0, let grand = pansVus.filter({ $0.pente < 6 }).max(by: { $0.surface < $1.surface }) {
        let zg = grand.c
        let memes = pansVus.filter { $0.pente < 6 && abs($0.c - zg) < 0.8 }
        let total = memes.reduce(0) { $0 + $1.surface }
        if total >= 0.5 * aireEmprise {
            let z = memes.reduce(0) { $0 + $1.c * $1.surface } / total
            f.append(Face(pts: emprise.map { v($0.x, $0.y, z) }, couleur: terrasse, toiture: true))
            fondus = Set(memes.map(\.id))
        }
    }
    for (pi, pan) in pansVus.enumerated() {
        if fondus.contains(pan.id) { continue }
        // Les autres pans, posés juste au-dessus (ni scintillement avec le grand toit plat, ni trou)
        f.append(Face(pts: sommets[pi].map { v($0.x, $0.y, pan.a * $0.x + pan.b * $0.y + pan.c + 0.03) }, couleur: pan.pente < 6 ? terrasse : toit, toiture: true))
    }
    // Sous-toit sombre à la hauteur de la plus basse rive : les joints entre pans se lisent comme des ombres, pas comme des trous
    if emprise.count >= 3, !pansVus.isEmpty {
        let zmin = pansVus.enumerated().map { pi, pan in sommets[pi].map { pan.a * $0.x + pan.b * $0.y + pan.c }.min() ?? 3 }.min() ?? 3
        var dessous = Face(pts: emprise.map { v($0.x, $0.y, max(1.5, zmin - 0.15)) }, couleur: Coul(92, 70, 60), toiture: true); dessous.arete = false
        f.append(dessous)
    }
    // Hauteur du bord du toit en un point du contour : plan du pan le plus proche (pas la grille brute, qui donne des pointes)
    func hauteurBord(_ q: CGPoint) -> Double {
        var best: ReliefLidar.Pan?, dmin = 2.5
        let qq = SIMD2(Double(q.x), Double(q.y))
        for (pi, pan) in pansVus.enumerated() {
            let c = sommets[pi]
            for k in c.indices {
                let a = c[k], b = c[(k + 1) % c.count], ab = b - a, l2 = (ab * ab).sum(); if l2 < 1e-6 { continue }
                let t = min(1, max(0, ((qq - a) * ab).sum() / l2)), pr = a + ab * t
                let d = ((qq - pr) * (qq - pr)).sum().squareRoot()
                if d < dmin { dmin = d; best = pan }
            }
        }
        if let p = best { return max(2, p.a * qq.x + p.b * qq.y + p.c) }
        return max(2, hauteurToit(qq.x, qq.y))
    }
    // Murs : le long du contour relevé du bâtiment, jusqu'au bord du toit ; un trait aux coins seulement
    if emprise.count >= 3 {
        for k in 0..<emprise.count {
            let a = emprise[k], b = emprise[(k + 1) % emprise.count]
            let lg = hypot(b.x - a.x, b.y - a.y), m = max(1, Int((lg / 0.6).rounded(.up)))
            for s in 0..<m {
                let t0 = Double(s) / Double(m), t1 = Double(s + 1) / Double(m)
                let p0 = CGPoint(x: a.x + (b.x - a.x) * t0, y: a.y + (b.y - a.y) * t0), p1 = CGPoint(x: a.x + (b.x - a.x) * t1, y: a.y + (b.y - a.y) * t1)
                var mf = Face(pts: [v(p0.x, p0.y, 0), v(p1.x, p1.y, 0), v(p1.x, p1.y, hauteurBord(p1)), v(p0.x, p0.y, hauteurBord(p0))], couleur: mur)
                mf.arete = false
                f.append(mf)
            }
            var coin = Face(pts: [v(a.x, a.y, 0), v(a.x, a.y, hauteurBord(a)), v(a.x + 0.001, a.y, hauteurBord(a))], couleur: mur); coin.arete = true
            f.append(coin)
        }
    }
    // Obstacles du toit : cheminées, édicules
    // Seuls les obstacles nets (≥ 0,5 m de haut, ≥ 0,25 m²), les 12 plus gros : un toit lisible
    for o in r.obstacles.filter({ $0.haut - $0.bas >= 0.6 && 4 * $0.dx * $0.dy >= 0.25 }).sorted(by: { $0.dx * $0.dy > $1.dx * $1.dy }).prefix(12) {
        prisme([SIMD2(o.x - o.dx, o.y - o.dy), SIMD2(o.x + o.dx, o.y - o.dy), SIMD2(o.x + o.dx, o.y + o.dy), SIMD2(o.x - o.dx, o.y + o.dy)], bas: o.bas, haut: o.haut, dessus: obstacle, cote: obstacle)
    }
    // Alentours : bâtiments voisins en blocs blancs (BD TOPO si connue, sinon relief LiDAR), arbres en couronnes
    for vz in (voisinsBdTopo ?? r.voisins) where !vz.contour.isEmpty {
        let cx = vz.contour.map(\.x).reduce(0, +) / Double(vz.contour.count), cy = vz.contour.map(\.y).reduce(0, +) / Double(vz.contour.count)
        if dansParking(cx, cy) { continue }
        prisme(vz.contour, bas: 0, haut: vz.haut, dessus: voisin, cote: voisin)
    }
    for a in r.arbres where !dansParking(a.x, a.y) {
        // Couronne proportionnée à la hauteur (un arbre, pas une sucette)
        let rc = min(4.0, max(1.4, a.haut * 0.32)), zc = max(rc * 0.9 + 0.8, a.haut - rc * 0.85), seg = 12
        let tr = 0.18
        prisme([SIMD2(a.x - tr, a.y - tr), SIMD2(a.x + tr, a.y - tr), SIMD2(a.x + tr, a.y + tr), SIMD2(a.x - tr, a.y + tr)], bas: 0, haut: zc, dessus: tronc, cote: tronc)
        // Couronne arrondie : trois anneaux (bas, milieu, haut) entre un dessous et un sommet
        func anneau(_ z: Double, _ rr: Double) -> [V3] { (0..<seg).map { k in let t = Double(k) / Double(seg) * 2 * .pi; return v(a.x + rr * cos(t), a.y + rr * sin(t), z) } }
        let couches = [anneau(zc - rc * 0.55, rc * 0.8), anneau(zc, rc), anneau(zc + rc * 0.55, rc * 0.8)]
        let dessous = v(a.x, a.y, zc - rc * 0.8), sommet = v(a.x, a.y, zc + rc * 0.85)
        for k in 0..<seg {
            let k2 = (k + 1) % seg
            f.append(Face(pts: [couches[0][k2], couches[0][k], dessous], couleur: feuillage))
            for c in 0..<2 { f.append(Face(pts: [couches[c][k], couches[c][k2], couches[c + 1][k2], couches[c + 1][k]], couleur: feuillage)) }
            f.append(Face(pts: [couches[2][k], couches[2][k2], sommet], couleur: feuillage))
        }
    }
    for m in r.modules where m.count == 4 {
        f.append(Face(pts: m.map { v($0.x, $0.y, $0.z) }, couleur: bleuPanneau, trait: Coul(200, 210, 225), epaisseur: 0.8, toiture: true))
    }
    return f
}

/// Centre du bâtiment (m autour de l'adresse) et rayon de son emprise.
private func centreDuBatiment(_ b: Batiment3D) -> (CGPoint, Double) {
    let cx = b.emprise.map(\.x).reduce(0, +) / Double(b.emprise.count), cy = b.emprise.map(\.y).reduce(0, +) / Double(b.emprise.count)
    return (CGPoint(x: cx, y: cy), max(7.5, b.emprise.map { hypot($0.x - cx, $0.y - cy) }.max() ?? 7.5))
}

/// Scène du bâtiment réel tirée du LiDAR, avec sol photo et cadrage.
private func sceneDuBatimentLidar(_ b: Batiment3D, _ a: AdresseChoisie, _ r: ReliefLidar) -> Scene3D {
    var s = Scene3D()
    let (c, ray) = centreDuBatiment(b)
    s.adressePos = v(-c.x, -c.y, 0)
    s.rayon = ray; s.centreZ = max(2, r.hauteurBatiment / 2); s.recul = 34 * ray / 7.5
    let latc = a.lat + c.y / 110_574, lonc = a.lon + c.x / (111_320 * cos(a.lat * .pi / 180))
    let u = CoreBridge.call(["op": "adresse.urlsBatiment", "lon": lonc, "lat": latc, "pays": a.pays, "demi": r.demi, "pixels": 1024]) ?? [:]
    s.photo = u["photo"] as? String; s.photoDemi = r.demi
    s.faces = [Face(pts: [v(-0.01, -0.01, -0.05), v(0.01, -0.01, -0.05), v(0.01, 0.01, -0.05)], couleur: Coul(225, 227, 222), ombree: false)]   // fond quasi nul : la photo fondue suffit
    s.faces += carreauxPhoto(r.demi)
    let voisins = b.voisins.isEmpty ? nil : b.voisins.map { v in (contour: v.emprise.map { SIMD2(Double($0.x - c.x), Double($0.y - c.y)) }, haut: v.hauteur) }
        .filter { v in v.contour.allSatisfy { abs($0.x) < r.demi && abs($0.y) < r.demi } }
    s.faces += sceneLidar(r, photo: s.photo, emprise: b.emprise.map { CGPoint(x: $0.x - c.x, y: $0.y - c.y) }, voisinsBdTopo: voisins)
    s.capacite = r.capacite; s.poses = r.modules.count
    let exposes = r.pans.filter { $0.surface >= 4 && abs($0.azimut) <= 100 }.sorted { abs($0.azimut) < abs($1.azimut) }
    s.pente = exposes.first?.pente ?? 0
    s.forme = r.pans.contains { $0.pente >= 6 && $0.surface >= 4 } ? "toit en pente relevé au LiDAR" : "toit-terrasse relevé au LiDAR"
    return s
}

/// Faces de la scène avec leur matière (repérée par la couleur de la scène) et, pour les modules et la photo, leurs coordonnées de texture.
private func facesDeRendu(_ sc: Scene3D, module: String) -> [FaceRendu] {
    func cle(_ c: Coul) -> String { "\(Int(c.r))-\(Int(c.g))-\(Int(c.b))" }
    let matieres: [String: String] = ["176-92-70": "tuiles", "238-228-210": "mur", "170-170-165": "terrasse", "92-96-102": "enrobe",
        "96-128-150": "vitre", "110-150-92": "arbre", "236-236-231": "maquette", "214-211-206": "maquette", "205-200-194": "obstacle", "170-205-230": "vitre", "58-78-98": "vitre", "170-175-182": "acier", "25-25-28": "pneu", "150-190-120": "herbe",
        "178-34-34": "carrosserie", "30-64-140": "carrosserie", "228-228-232": "carrosserie", "35-35-40": "carrosserie", "125-135-145": "carrosserie",
        "20-95-70": "carrosserie", "200-150-40": "carrosserie"]
    return sc.faces.map { f -> [FaceRendu] in
        let pts = f.pts.map { SIMD3($0.x, $0.y, $0.z) }
        var r = FaceRendu(pts: pts, matiere: matieres[cle(f.couleur)] ?? "", couleur: (f.couleur.r, f.couleur.g, f.couleur.b))
        r.arete = f.arete ?? ["mur", "tuiles", "terrasse", "maquette", "obstacle"].contains(r.matiere)
        if f.photo {
            r.matiere = "photo"; let d = max(1, sc.photoDemi)
            r.uv = f.pts.map { CGPoint(x: 0.5 + $0.x / (2 * d), y: 0.5 - $0.y / (2 * d)) }
        } else if f.couleur == bleuPanneau {
            r.matiere = module
            if f.pts.count == 4 { r.uv = [CGPoint(x: 0, y: 1), CGPoint(x: 1, y: 1), CGPoint(x: 1, y: 0), CGPoint(x: 0, y: 0)] }
        }
        return [r]
    }.flatMap { $0 } + epaisseurs(sc)
}

/// Épaisseur des modules (4 cm) : chants en aluminium, pour un rendu net.
private func epaisseurs(_ sc: Scene3D) -> [FaceRendu] {
    var res: [FaceRendu] = []
    for f in sc.faces where f.couleur == bleuPanneau && f.pts.count == 4 {
        let q: [SIMD3<Double>] = f.pts.map { SIMD3<Double>($0.x, $0.y, $0.z) }
        var n: SIMD3<Double> = simd_cross(q[1] - q[0], q[3] - q[0]); let l = (n * n).sum().squareRoot(); if l > 0 { n /= l }; if n.z < 0 { n = -n }
        let b = q.map { $0 - n * 0.045 }
        for i in 0..<4 { let j = (i + 1) % 4; res.append(FaceRendu(pts: [q[i], q[j], b[j], b[i]], matiere: "cadre", couleur: (200, 203, 208))) }
        res.append(FaceRendu(pts: b, matiere: "cadre", couleur: (200, 203, 208)))
    }
    return res
}


/// Maquette simple du bâtiment, demandée au cœur hors du fil de l'interface. `c` : centre du bâtiment (m autour de l'adresse).
func demanderModele(_ b: Batiment3D, centre c: CGPoint, lidar: ReliefLidar?, ia: LectureToitIA?, p: Parametres3D) async -> [String: Any]? {
    let (l, h) = dimensions(p)
    var q: [String: Any] = ["op": "maquette.simple", "emprise": b.emprise.map { [Double($0.x - c.x), Double($0.y - c.y)] }, "egout": b.hauteur, "faitage": b.faitage,
                            "largeur": l, "hauteur": h, "nombre": p.panneaux, "penteModules": p.inclinaison, "azimutModules": azimutDe(p)]
    if let g = lidar?.grilles, !g.isEmpty { for (k, v) in g { q[k] = v } }
    // Voisins BD TOPO : reconstruits simplement par le cœur (mitoyenneté comprise)
    q["voisins"] = b.voisins.filter { vz in vz.emprise.contains { hypot($0.x - c.x, $0.y - c.y) < 60 } }
        .map { vz in ["emprise": vz.emprise.map { [Double($0.x - c.x), Double($0.y - c.y)] }, "hauteur": vz.hauteur, "faitage": vz.faitage] as [String: Any] }
    if let ia {
        q["ia"] = ["forme": ia.forme, "faitage": ia.faitage as Any, "confiance": ia.confiance,
                   "obstacles": ia.obstacles.map { ["type": $0.type, "x": $0.x, "y": $0.y, "rayon": $0.rayon] }]
    }
    let req = q
    let r = await Task.detached(priority: .userInitiated) { CoreBridge.callSansVerrou(req) as? [String: Any] }.value
    return r?["erreur"] == nil ? r : nil
}

/// Ombrière centrée sur le parking réel : lieu déplacé au centre du parking, rangées le long de sa grande longueur, panneaux vers le sud.
/// Rend les paramètres et le décalage du parking par rapport à l'épingle (m).
func ombriereSurParking(_ p: Parametres3D, _ pk: [String: Any]?, batiments: [(contour: [SIMD2<Double>], haut: Double)] = []) -> (Parametres3D, Double, Double) {
    guard let pk, let lp = p.lieuParking else { return (p, 0, 0) }
    var p2 = p
    var dx = pk["cx"] as? Double ?? 0, dy = pk["cy"] as? Double ?? 0
    // Place libre : l'emprise de l'ombrière dans le parking, hors des bâtiments (cœur : Parkings.placer)
    let L = Double(max(1, p.places)) * 2.5, D = Double(max(1, p.files)) * max(0.5, p.lc) + Double(max(1, p.files) - 1) * 6
    let r = CoreBridge.call(["op": "parking.placer", "contour": pk["contour"] ?? [], "batiments": batiments.map { $0.contour.map { [$0.x, $0.y] } },
                             "longueur": L + 1, "profondeur": D + 1, "angle": pk["angle"] as? Double ?? 0]) ?? [:]
    if let x = r["x"] as? Double, let y = r["y"] as? Double { dx = x; dy = y }
    var ang = pk["angle"] as? Double ?? 0
    if ang > 90 { ang += 180 }   // la console monte vers le nord : panneaux tournés vers le sud
    p2.azimut = ang
    p2.lieuParking = CGPoint(x: lp.x + dx / (111_320 * cos(lp.y * .pi / 180)), y: lp.y + dy / 110_574)
    return (p2, dx, dy)
}

/// Parking réel le plus proche (OpenStreetMap, serveurs Overpass essayés l'un après l'autre), en mètres autour du point.
func parkingReel(lon: Double, lat: Double) async -> [String: Any]? {
    let u = CoreBridge.call(["op": "parking.requete", "lon": lon, "lat": lat]) ?? [:]
    for serveur in u["serveurs"] as? [String] ?? [] {
        guard let t = await Reseau.poster(serveur, data: u["requete"] as? String ?? ""), t.trimmingCharacters(in: .whitespaces).hasPrefix("{") else { continue }
        let r = CoreBridge.call(["op": "parking.lire", "json": t, "lon": lon, "lat": lat]) ?? [:]
        return r["aucun"] == nil ? r : nil
    }
    return nil
}

/// Lecture du toit par l'IA, lancée d'office dès que le bâtiment est connu : photo IGN centrée sur le bâtiment, contour en jaune.
@MainActor func lireToitAutomatique(_ m: Vue3DModele, batiment: Batiment3D, adresse: AdresseChoisie, centre: CLLocationCoordinate2D, rayon: Double, adressePos: CGPoint) async {
    guard (CoreBridge.call(["op": "ia.etat"])?["disponible"] as? Bool) == true else { m.lectureEtat = "IA non livrée avec cette version : maquette construite sans sa lecture."; return }
    m.lectureEnCours = true; m.lectureEtat = "L'IA regarde la photo du toit…"
    defer { m.lectureEnCours = false }
    let d = max(12, rayon * 1.25)
    let u = CoreBridge.call(["op": "adresse.urlsBatiment", "lon": centre.longitude, "lat": centre.latitude, "pays": adresse.pays, "demi": d, "pixels": 1024]) ?? [:]
    guard let url = u["photo"] as? String, let img = await Reseau.image(url) else { m.lectureEtat = "Photo aérienne indisponible : maquette construite sans la lecture de l'IA."; return }
    let n = 1024.0
    let marquee = NSImage(size: NSSize(width: n, height: n), flipped: false) { r in
        img.draw(in: r)
        let chemin = NSBezierPath()
        for (k, q) in batiment.emprise.enumerated() {
            let pt = NSPoint(x: n / 2 + (q.x + adressePos.x) / (2 * d) * n, y: n / 2 + (q.y + adressePos.y) / (2 * d) * n)
            if k == 0 { chemin.move(to: pt) } else { chemin.line(to: pt) }
        }
        chemin.close(); chemin.lineWidth = 5; NSColor.systemYellow.setStroke(); chemin.stroke()
        return true
    }
    m.photoLecture = marquee; m.photoLectureDemi = d
    guard let tiff = marquee.tiffRepresentation, let rep = NSBitmapImageRep(data: tiff), let jpeg = rep.representation(using: .jpeg, properties: [.compressionFactor: 0.85]) else { return }
    do {
        let r = try await MoteurIA.appeler("ia.lireToit", ["image": jpeg.base64EncodedString(), "demi": d])
        m.lecture = LectureToitIA(r)
        m.lectureEtat = m.lecture?.remarque.isEmpty == false ? "Remarque de l'IA : \(m.lecture!.remarque)" : ""
    } catch { m.lectureEtat = error.localizedDescription }
}

/// Scène du bâtiment reconstruit simplement (volumes nets du cœur), avec la photo au sol, les voisins BD TOPO et les arbres LiDAR.
private func sceneBatimentSimple(_ b: Batiment3D, _ a: AdresseChoisie, _ mo: [String: Any], lidar: ReliefLidar?) -> Scene3D {
    var s = Scene3D()
    let (c, ray) = centreDuBatiment(b)
    s.adressePos = v(-c.x, -c.y, 0)
    s.rayon = ray
    let demi = lidar?.demi ?? min(45, max(22, ray * 2.2))
    let latc = a.lat + c.y / 110_574, lonc = a.lon + c.x / (111_320 * cos(a.lat * .pi / 180))
    let u = CoreBridge.call(["op": "adresse.urlsBatiment", "lon": lonc, "lat": latc, "pays": a.pays, "demi": demi, "pixels": 1024]) ?? [:]
    s.photo = u["photo"] as? String; s.photoDemi = demi
    s.faces = [Face(pts: [v(-0.01, -0.01, -0.05), v(0.01, -0.01, -0.05), v(0.01, 0.01, -0.05)], couleur: Coul(225, 227, 222), ombree: false)]
    s.faces += carreauxPhoto(demi)
    func pts(_ o: Any?) -> [V3] { (o as? [[Double]] ?? []).compactMap { $0.count == 3 ? v($0[0], $0[1], $0[2]) : nil } }
    let couleurs: [String: Coul] = ["mur": Coul(238, 228, 210), "toit": Coul(176, 92, 70), "terrasse": Coul(170, 170, 165), "acrotere": Coul(238, 228, 210)]
    for f in mo["faces"] as? [[String: Any]] ?? [] {
        let q = pts(f["pts"]); if q.count < 3 { continue }
        let nature = f["nature"] as? String ?? "mur"
        s.faces.append(Face(pts: q, couleur: couleurs[nature] ?? Coul(238, 228, 210), toiture: nature != "mur"))
    }
    for o in mo["obstacles"] as? [[String: Any]] ?? [] {
        let x = o["x"] as? Double ?? 0, y = o["y"] as? Double ?? 0, dx = o["dx"] as? Double ?? 0.3, dy = o["dy"] as? Double ?? 0.3, bas = o["bas"] as? Double ?? 0, haut = o["haut"] as? Double ?? 1
        let c4 = [v(x - dx, y - dy, haut), v(x + dx, y - dy, haut), v(x + dx, y + dy, haut), v(x - dx, y + dy, haut)]
        let brique = (mo["forme"] as? String) == "plat" ? Coul(196, 194, 190) : Coul(186, 120, 96)   // édicules gris sur toit plat, cheminées en brique
        s.faces.append(Face(pts: c4, couleur: brique))
        for k in 0..<4 { let p0 = c4[k], p1 = c4[(k + 1) % 4]; s.faces.append(Face(pts: [v(p0.x, p0.y, bas), v(p1.x, p1.y, bas), p1, p0], couleur: brique)) }
    }
    for m in mo["modules"] as? [[[Double]]] ?? [] where m.count == 4 {
        s.faces.append(Face(pts: m.map { v($0[0], $0[1], $0[2]) }, couleur: bleuPanneau, trait: Coul(200, 210, 225), epaisseur: 0.8, toiture: true))
    }
    // Alentours : voisins reconstruits par le cœur (murs blancs, toits gris clair : maquette d'architecte) et arbres du LiDAR
    for f in mo["voisins"] as? [[String: Any]] ?? [] {
        let q = pts(f["pts"]); if q.count < 3 { continue }
        let nature = f["nature"] as? String ?? "mur"
        s.faces.append(Face(pts: q, couleur: nature == "mur" ? Coul(236, 236, 231) : Coul(214, 211, 206), toiture: nature != "mur"))
    }
    if let r = lidar { s.faces += arbresLidar(r, exclure: { _, _ in false }) }
    s.capacite = (mo["capacite"] as? NSNumber)?.intValue ?? 0
    s.poses = (mo["modules"] as? [Any])?.count ?? 0
    s.pente = mo["pente"] as? Double ?? 30
    s.centreZ = max(2, (mo["faitage"] as? Double ?? 6) / 2)
    s.recul = 34 * ray / 7.5
    s.forme = mo["forme"] as? String ?? ""
    return s
}

/// Scène d'attente : la photo aérienne du lieu, centrée sur le bâtiment, sans volume.
private func sceneAttente(_ b: Batiment3D, _ a: AdresseChoisie) -> Scene3D {
    var s = Scene3D()
    let (c, ray) = centreDuBatiment(b)
    s.adressePos = v(-c.x, -c.y, 0); s.rayon = ray; s.centreZ = 3; s.recul = 34 * ray / 7.5
    let demi = min(45, max(22, ray * 2.2))
    let latc = a.lat + c.y / 110_574, lonc = a.lon + c.x / (111_320 * cos(a.lat * .pi / 180))
    let u = CoreBridge.call(["op": "adresse.urlsBatiment", "lon": lonc, "lat": latc, "pays": a.pays, "demi": demi, "pixels": 1024]) ?? [:]
    s.photo = u["photo"] as? String; s.photoDemi = demi
    s.faces = [Face(pts: [v(-0.01, -0.01, -0.05), v(0.01, -0.01, -0.05), v(0.01, 0.01, -0.05)], couleur: Coul(225, 227, 222), ombree: false)] + carreauxPhoto(demi)
    return s
}

/// Arbres du relief LiDAR : tronc et couronne arrondie proportionnée à la hauteur.
private func arbresLidar(_ r: ReliefLidar, exclure: (Double, Double) -> Bool) -> [Face] {
    var f: [Face] = []
    let feuillage = Coul(110, 150, 92), tronc = Coul(120, 90, 66)
    for a in r.arbres where !exclure(a.x, a.y) {
        let rc = min(4.0, max(1.4, a.haut * 0.32)), zc = max(rc * 0.9 + 0.8, a.haut - rc * 0.85), seg = 12, tr = 0.18
        let base = [v(a.x - tr, a.y - tr, 0), v(a.x + tr, a.y - tr, 0), v(a.x + tr, a.y + tr, 0), v(a.x - tr, a.y + tr, 0)]
        for k in 0..<4 { let p0 = base[k], p1 = base[(k + 1) % 4]; f.append(Face(pts: [p0, p1, v(p1.x, p1.y, zc), v(p0.x, p0.y, zc)], couleur: tronc)) }
        func anneau(_ z: Double, _ rr: Double) -> [V3] { (0..<seg).map { k in let t = Double(k) / Double(seg) * 2 * .pi; return v(a.x + rr * cos(t), a.y + rr * sin(t), z) } }
        let couches = [anneau(zc - rc * 0.55, rc * 0.8), anneau(zc, rc), anneau(zc + rc * 0.55, rc * 0.8)]
        let dessous = v(a.x, a.y, zc - rc * 0.8), sommet = v(a.x, a.y, zc + rc * 0.85)
        for k in 0..<seg {
            let k2 = (k + 1) % seg
            f.append(Face(pts: [couches[0][k2], couches[0][k], dessous], couleur: feuillage))
            for cc in 0..<2 { f.append(Face(pts: [couches[cc][k], couches[cc][k2], couches[cc + 1][k2], couches[cc + 1][k]], couleur: feuillage)) }
            f.append(Face(pts: [couches[2][k], couches[2][k2], sommet], couleur: feuillage))
        }
    }
    return f
}

/// Bâtiments (BD TOPO de l'IGN) autour d'un point : contours en mètres autour du point, hauteurs ; ceux qui sortent du carré relevé sont écartés.
func batimentsAutour(lon: Double, lat: Double, demi: Double) async -> [(contour: [SIMD2<Double>], haut: Double)] {
    var a = AdresseChoisie(["libelle": "", "lon": lon, "lat": lat, "pays": "FR"]); a.pays = "FR"
    let (b, _, _) = await Reseau.batiment(a)
    guard let b else { return [] }
    return ([(b.emprise, b.hauteur)] + b.voisins.map { ($0.emprise, $0.hauteur) }).map { v in (contour: v.0.map { SIMD2(Double($0.x), Double($0.y)) }, haut: v.1) }
        .filter { v in v.contour.contains { abs($0.x) < demi && abs($0.y) < demi } }
}

/// Enveloppe convexe (chaîne monotone).
private func enveloppe(_ pts: [(Double, Double)]) -> [(Double, Double)] {
    var vus = Set<String>(); var p: [(Double, Double)] = []
    for q in pts { let k = "\(q.0),\(q.1)"; if vus.insert(k).inserted { p.append(q) } }
    p.sort { $0.0 != $1.0 ? $0.0 < $1.0 : $0.1 < $1.1 }
    if p.count < 3 { return p }
    func croix(_ o: (Double, Double), _ a: (Double, Double), _ b: (Double, Double)) -> Double { (a.0 - o.0) * (b.1 - o.1) - (a.1 - o.1) * (b.0 - o.0) }
    var h: [(Double, Double)] = []
    for q in p { while h.count >= 2 && croix(h[h.count - 2], h[h.count - 1], q) <= 0 { h.removeLast() }; h.append(q) }
    let bas = h.count + 1
    for q in p.dropLast().reversed() { while h.count >= bas && croix(h[h.count - 2], h[h.count - 1], q) <= 0 { h.removeLast() }; h.append(q) }
    h.removeLast()
    return h
}

/// Course du soleil lue dans le cœur.
private struct Course {
    var lever = 6.0, coucher = 18.0, hauteur = 0.0, azimut = 0.0
    var arc: [(t: Double, h: Double, az: Double)] = []
    var eclairement: [Double] = []
    var heureTexte = "", leverTexte = "", coucherTexte = ""

    init(latitude: Double, mois: Int, heure: Double, pente: Double, azimuts: [Double]) {
        let r = CoreBridge.call(["op": "solaire.soleil", "lat": latitude, "mois": mois, "heure": heure, "pente": pente, "az": azimuts]) ?? [:]
        lever = r["lever"] as? Double ?? 6; coucher = r["coucher"] as? Double ?? 18
        hauteur = r["hauteur"] as? Double ?? 0; azimut = r["azimut"] as? Double ?? 0
        arc = (r["arc"] as? [[Double]] ?? []).compactMap { $0.count == 3 ? ($0[0], $0[1], $0[2]) : nil }
        eclairement = r["eclairement"] as? [Double] ?? []
        heureTexte = r["heureTexte"] as? String ?? ""; leverTexte = r["leverTexte"] as? String ?? ""; coucherTexte = r["coucherTexte"] as? String ?? ""
    }
    /// Position à une heure de l'arc (interpolée entre deux pas de 15 min).
    func position(_ t: Double) -> (Double, Double)? {
        guard let i = arc.lastIndex(where: { $0.t <= t + 1e-9 }) else { return nil }
        if i + 1 >= arc.count { return (arc[i].h, arc[i].az) }
        let a = arc[i], b = arc[i + 1], k = (t - a.t) / max(1e-9, b.t - a.t)
        return (a.h + (b.h - a.h) * k, a.az + (b.az - a.az) * k)
    }
    /// Direction vers le soleil (sud = −y, ouest = −x).
    static func direction(_ h: Double, _ az: Double) -> V3 {
        let hr = h * .pi / 180, ar = az * .pi / 180
        return v(-cos(hr) * sin(ar), -cos(hr) * cos(ar), sin(hr))
    }
}

// MARK: Vue complète

struct Installation3DView: View {
    let p: Parametres3D
    /// Bouton « Limiter le calcul » (toit plein) : nombre de panneaux qui tiennent.
    /// Bouton « Prendre l'orientation de ce toit » (bâtiment réel) : orientation du calculateur (s, seso, eo).
    var orientationDuToit: ((String) -> Void)?
    /// Bouton « Prendre le meilleur pan » (relief LiDAR) : pente (°), azimut (° depuis le sud), orientation du calculateur.
    var appliquerPan: ((Double, Double, String) -> Void)?
    var limiter: ((Int) -> Void)?
    @StateObject private var m = Vue3DModele()
    @State private var pleinEcran = false
    /// Vue réelle (plan Apple) quand le lieu est connu ; sinon la maquette dessinée.
    @AppStorage("maquetteVueReelle") private var vueReelle = true
    @ObservedObject private var images = ImagesReseau.partage
    @State private var depart: (lacet: Double, tangage: Double, dx: Double, dy: Double, deplace: Bool)?
    @State private var zoomDepart: Double?

    private var batiment: Batiment3D? { p.parking ? nil : p.adresse?.batiment }
    /// Clé de la scène : tout ce qui change sa géométrie.
    private var cleScene: String { "\(p)|\(m.pans)|\(m.faitageTourne)|\(String(describing: m.lecture))|\(m.lidarCle)|\(m.lidar != nil)|\(m.modeleCle)|\(m.modele != nil)|\(m.parkingOSM != nil)" }
    /// Ce qui demande une nouvelle maquette simple : le lieu, les modules, le relief chargé, la lecture de l'IA.
    private var cleModele: String { "\(cleLidar)|\(m.lidarTermine == cleLidar)|\(m.lidarCle == cleLidar && m.lidar != nil)|\(String(describing: m.lecture))|\(p.inclinaison)|\(p.orientation)|\(p.azimut ?? -999)" }
    private func calculerModele() async {
        guard !p.parking, let b = batiment else { m.modele = nil; m.modeleCle = ""; return }
        guard m.lidarTermine == cleLidar else { return }   // on attend le relevé laser : pas de toit deviné à l'écran
        let k = cleModele
        let (c, _) = centreBatiment(b)
        let r = await demanderModele(b, centre: c, lidar: m.lidarCle == cleLidar ? m.lidar : nil, ia: m.lecture, p: p)
        guard k == cleModele else { return }
        m.modele = r; m.modeleCle = k
    }
    /// Scène et faces à dessiner, calculées une fois par clé (la grille LiDAR donne des dizaines de milliers de faces).
    private var cache: Scene3DCache {
        let k = cleScene
        if let (c, v) = m.cacheScene, c == k { return v }
        let s = construireScene()
        let v = Scene3DCache(sc: s, rendu: facesRendu(s))
        m.cacheScene = (k, v)
        return v
    }
    private var sc: Scene3D { cache.sc }
    private func construireScene() -> Scene3D {
        if p.parking {
            // Ombrière posée sur le vrai parking (OpenStreetMap) : centrée, rangées le long de sa grande longueur, panneaux vers le sud
            let (p2, dx, dy) = ombriereSurParking(p, m.parkingOSM, batiments: m.voisinsParking)
            var s = sceneParking(p2)
            if let r = m.lidar, m.lidarCle == cleLidar {
                let L = Double(max(1, p.places)) * 2.5, prof = Double(max(1, p.files)) * max(0.5, p.lc) + Double(max(1, p.files) - 1) * 6
                var autour = sceneLidar(r, photo: s.photo, parking: (L / 2, prof / 2, rotationDe(p2), dx, dy), voisinsBdTopo: m.voisinsParking.isEmpty ? nil : m.voisinsParking)
                for k in autour.indices { autour[k].pts = autour[k].pts.map { v($0.x - dx, $0.y - dy, $0.z) } }   // repère centré sur le parking
                s.faces += autour
            }
            return s
        }
        if let b = batiment, let a = p.adresse {
            if let mo = m.modele, m.modeleCle == cleModele { return sceneBatimentSimple(b, a, mo, lidar: m.lidarCle == cleLidar ? m.lidar : nil) }
            // En attendant le relevé laser et la maquette : la photo du lieu seule (aucun toit deviné)
            return sceneAttente(b, a)
            return sceneBatiment(p, b, a, pans: m.pans, tourne: m.faitageTourne, lecture: m.lecture)
        }
        return sceneMaison(p, pans: m.pans)
    }

    private func centreBatiment(_ b: Batiment3D) -> (CGPoint, Double) { centreDuBatiment(b) }
    /// Lieu, modules et nombre : ce qui demande un nouveau relief LiDAR.
    private var cleLidar: String {
        let (l, h) = dimensions(p)
        if p.parking, let lp = p.lieuParking { return String(format: "pk %.6f %.6f %d %d %.1f", lp.x, lp.y, p.places, p.files, p.lc) }
        guard let a = p.adresse, let b = a.batiment else { return "" }
        let (c, _) = centreBatiment(b)   // le bâtiment lui-même (il peut changer d'un clic, à la même adresse)
        return String(format: "bt %.6f %.6f %.1f %.1f %d %.2f %.2f %d", a.lon, a.lat, c.x, c.y, b.emprise.count, l, h, p.panneaux)
    }
    private func chargerLidar() async {
        let k = cleLidar
        guard !k.isEmpty else { m.lidar = nil; m.lidarCle = ""; m.lidarEtat = ""; return }
        if k == m.lidarCle && m.lidar != nil { return }
        m.lidarEtat = "Relevé du relief LiDAR de l'IGN…"
        var lon = 0.0, lat = 0.0, demi = 30.0, emprise: [CGPoint] = []
        if p.parking, let lp = p.lieuParking {
            lon = lp.x; lat = lp.y
            demi = min(70, max(40, Double(p.places) * 1.25 + 30))
        } else if let a = p.adresse, let b = a.batiment {
            let (c, ray) = centreBatiment(b)
            lat = a.lat + c.y / 110_574; lon = a.lon + c.x / (111_320 * cos(a.lat * .pi / 180))
            demi = min(45, max(22, ray * 2.2))
            emprise = b.emprise.map { CGPoint(x: $0.x - c.x, y: $0.y - c.y) }
        }
        if p.parking {
            m.voisinsParking = await batimentsAutour(lon: lon, lat: lat, demi: demi)
            m.parkingOSM = await parkingReel(lon: lon, lat: lat)
        }
        let (r, erreur) = await ReliefLidar.charger(lon: lon, lat: lat, demi: demi, emprise: emprise, module: dimensions(p), nombre: p.parking ? 0 : p.panneaux)
        guard k == cleLidar else { return }
        m.lidar = r; m.lidarCle = k; m.lidarTermine = k
        m.lidarEtat = r == nil ? erreur : ""
    }

    private func sceneBatimentLidar(_ b: Batiment3D, _ a: AdresseChoisie, _ r: ReliefLidar) -> Scene3D { sceneDuBatimentLidar(b, a, r) }
    private var toitReel: Batiment3D.Toit? {
        if let l = m.lecture, let f = l.faitage, batiment != nil {
            let ff = (f + (m.faitageTourne ? 90 : 0)).truncatingRemainder(dividingBy: 180)
            let r = CoreBridge.call(["op": "solaire.toit", "faitage": ff]) ?? [:]
            return Batiment3D.Toit(faitage: ff, azimut: r["azimut"] as? Double ?? 0, orientation: r["orientation"] as? String ?? "s")
        }
        return batiment.map { m.faitageTourne ? $0.toitTourne : $0.toit }
    }
    private var azPan: Double { if let t = toitReel, batiment?.deuxPans == true { return t.azimut }; return azimutDe(p) }

    var body: some View {
        let sc = self.sc
        let azPans = [azPan, normaliser(azPan + 180)]
        let course = Course(latitude: p.latitude, mois: m.mois, heure: m.heure, pente: sc.pente, azimuts: azPans)
        VStack(alignment: .leading, spacing: 12) {
            HStack(spacing: 8) {
                Image(systemName: p.parking ? "car.side.fill" : "house.fill").foregroundStyle(Theme.accent)
                Text("Maquette en 3D").font(.headline)
                Spacer()
                compteur(sc)
            }
            if origine(sc) != nil {
                Picker("", selection: $vueReelle) {
                    Label("Vue réelle (Plans)", systemImage: "globe.europe.africa.fill").tag(true)
                    Label("Maquette", systemImage: "cube.fill").tag(false)
                }.pickerStyle(.segmented).labelsHidden()
            }
            Text(p.module != "panneau" ? "Les capteurs solaires du calcul (\(p.module == "tubes" ? "tubes sous vide" : "plans vitrés")), inclinés et orientés comme saisi." : batiment != nil ? "Le bâtiment réel de l'adresse, avec les panneaux du calcul." : p.parking ? "L'ombrière du parking et les panneaux du calcul, orientés et inclinés comme saisi."
                           : "Une maison type avec les panneaux du calcul, orientés et inclinés comme saisi.")
                .font(.caption).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
            Group {
                if vueReelle, let o = origine(sc) {
                    PlanReel3D(modules: modulesGeo(sc, o), emprise: empriseGeo(o), centre: geo(o, sc.adressePos.map { SIMD2($0.x, $0.y) } ?? .zero),
                               taille: sc.rayon * 2, libelle: p.adresse?.libelle ?? "Projet",
                               couleurModule: p.module == "panneau" ? Color(red: 0.10, green: 0.18, blue: 0.45) : Color(red: 0.05, green: 0.06, blue: 0.10),
                               cap: m.lacet, dessus: m.tangage > 70)
                        .frame(height: 400).clipShape(RoundedRectangle(cornerRadius: 12, style: .continuous))
                } else {
                    vue(sc, course).overlay(alignment: .topTrailing) { boutonsVue.padding(8) }
                        .overlay {
                            if batiment != nil && !p.parking && !(m.modele != nil && m.modeleCle == cleModele) {
                                Label(m.lidarTermine == cleLidar ? "Construction de la maquette…" : "Relevé laser de l'IGN en cours…", systemImage: "cube.transparent")
                                    .font(.callout.weight(.medium)).padding(.horizontal, 12).padding(.vertical, 7).background(.regularMaterial, in: Capsule())
                            }
                        }
                }
            }
                .overlay(alignment: .bottom) { if !(vueReelle && origine(sc) != nil) { barreSoleil(course).padding(8) } }
            // Vues toutes faites
            HStack(spacing: 6) {
                ForEach([("Vue du sud", 0.0), ("Trois quarts", -35.0), ("De côté", -90.0), ("De l'ouest", 60.0)], id: \.0) { nom, a in
                    Button(nom) { m.vue(a) }.buttonStyle(.bordered).controlSize(.small)
                }
                Spacer()
                Text("Glisser pour tourner, pincer ou molette pour zoomer").font(.caption2).foregroundStyle(.secondary)
            }
            Label(flux(course, sc: sc, azPans: azPans), systemImage: course.hauteur > 0 ? "sun.max.fill" : "moon.stars.fill")
                .font(.caption).foregroundStyle(.primary).fixedSize(horizontal: false, vertical: true)
                .padding(10).frame(maxWidth: .infinity, alignment: .leading)
                .background(Theme.field.opacity(0.6), in: RoundedRectangle(cornerRadius: 10, style: .continuous))
            if !p.parking, let mo = m.modele, m.modeleCle == cleModele { carteModele(mo) }
            if !m.lidarEtat.isEmpty { Label(m.lidarEtat, systemImage: "info.circle").font(.caption).foregroundStyle(.secondary) }
            if let b = batiment, let a = p.adresse, let o = origine(sc) {
                LectureToitCarte(m: m, batiment: b, adresse: a, centre: o, rayon: sc.rayon, adressePos: sc.adressePos.map { CGPoint(x: $0.x, y: $0.y) } ?? .zero,
                                 prendreOrientation: orientationDuToit)
            }
            alerte(sc)
            if !p.parking && (batiment == nil || batiment?.deuxPans == true) { choixPans(azPans) }
            if let b = batiment, b.deuxPans, let t = toitReel {
                HStack(spacing: 8) {
                    if t.orientation != p.orientation, let orientationDuToit {
                        Button { orientationDuToit(t.orientation) } label: { Label("Prendre l'orientation de ce toit", systemImage: "location.north.line") }.buttonStyle(.borderedProminent).tint(Theme.brand)
                    }
                    Button { m.faitageTourne.toggle() } label: { Label("Inverser le sens du toit", systemImage: "arrow.left.arrow.right") }
                }
            }
            DisclosureGroup("Légende et détails") {
                VStack(alignment: .leading, spacing: 8) {
                    legende
                    Text(info(sc)).font(.caption).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
                    Text("Glisser : tourner et pencher. Maj + glisser : se déplacer. Pincer le pavé tactile : zoom.").font(.caption).foregroundStyle(.secondary)
                }.padding(.top, 6)
            }
            .font(.callout)
        }
        .card(padding: 14)
        .sheet(isPresented: $pleinEcran) { pleinEcranVue }
        .onChange(of: p.adresse?.libelle) { m.faitageTourne = false; m.pans = [true, false]; m.lecture = nil; m.lectureEtat = "" }
        .onDisappear { arreterAnimation() }
        .task(id: cleLidar) {
            await chargerLidar()
            // L'IA lit le toit d'office, une fois par bâtiment (sans bouton)
            if !p.parking, let b = batiment, let a = p.adresse, m.lectureLancee != cleLidar, let o = origine(sc) {
                m.lectureLancee = cleLidar
                await lireToitAutomatique(m, batiment: b, adresse: a, centre: o, rayon: sc.rayon, adressePos: sc.adressePos.map { CGPoint(x: $0.x, y: $0.y) } ?? .zero)
            }
        }
        .task(id: cleModele) { await calculerModele() }
    }

    private func vue(_ sc: Scene3D, _ course: Course) -> some View {
        Maquette3DRendu(faces: cache.rendu, cle: cleScene, centreZ: sc.centreZ, rayon: sc.rayon,
                        soleil: soleilRendu(course), photo: sc.photo.flatMap { images.image($0) }, photoDemi: sc.photoDemi,
                        vue: (m.lacet, m.tangage, m.vueN))
            .aspectRatio(W / H, contentMode: .fit)
            .background(Color.black.opacity(0.05), in: RoundedRectangle(cornerRadius: 12, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 12, style: .continuous).strokeBorder(Theme.stroke))
    }

    private func facesRendu(_ sc: Scene3D) -> [FaceRendu] { facesDeRendu(sc, module: p.module) }

    private func soleilRendu(_ c: Course) -> SoleilRendu {
        var heures: [SIMD3<Double>] = []
        var t = c.lever.rounded(.up)
        while t <= c.coucher { if Int(t) % 2 == 0, let (h, az) = c.position(t) { heures.append(SIMD3(t, h, az)) }; t += 1 }
        return SoleilRendu(hauteur: c.hauteur, azimut: c.azimut, arc: c.arc.map { SIMD2($0.h, $0.az) }, heures: heures)
    }

    /// Origine géographique de la scène : l'épingle du parking, ou l'adresse décalée du centre du bâtiment réel.
    private func origine(_ sc: Scene3D) -> CLLocationCoordinate2D? {
        if p.parking, let lp = p.lieuParking { return CLLocationCoordinate2D(latitude: lp.y, longitude: lp.x) }
        if let a = p.adresse, a.batiment != nil, let ap = sc.adressePos {
            return geo(CLLocationCoordinate2D(latitude: a.lat, longitude: a.lon), SIMD2(-ap.x, -ap.y))
        }
        return nil
    }
    /// Point à (x est, y nord) mètres d'une origine.
    private func geo(_ o: CLLocationCoordinate2D, _ d: SIMD2<Double>) -> CLLocationCoordinate2D {
        CLLocationCoordinate2D(latitude: o.latitude + d.y / 110_574, longitude: o.longitude + d.x / (111_320 * cos(o.latitude * .pi / 180)))
    }
    private func modulesGeo(_ sc: Scene3D, _ o: CLLocationCoordinate2D) -> [[CLLocationCoordinate2D]] {
        sc.faces.filter { $0.couleur == bleuPanneau }.map { f in f.pts.map { geo(o, SIMD2($0.x, $0.y)) } }
    }
    private func empriseGeo(_ o: CLLocationCoordinate2D) -> [CLLocationCoordinate2D]? {
        guard let a = p.adresse, let b = a.batiment, !p.parking else { return nil }
        return b.emprise.map { geo(CLLocationCoordinate2D(latitude: a.lat, longitude: a.lon), SIMD2($0.x, $0.y)) }
    }

    /// Maquette reconstruite : forme du toit, pente, sens, hauteurs et d'où viennent ces valeurs ; le meilleur pan peut être pris pour le calcul.
    private func carteModele(_ mo: [String: Any]) -> some View {
        let pansM = (mo["pans"] as? [[String: Any]] ?? []).map { (pente: $0["pente"] as? Double ?? 0, azimut: $0["azimut"] as? Double ?? 0, surface: $0["surface"] as? Double ?? 0, orientation: $0["orientation"] as? String ?? "s") }
        let meilleur = pansM.filter { $0.pente >= 1 && abs($0.azimut) <= 100 }.min { abs($0.azimut) < abs($1.azimut) }
        return VStack(alignment: .leading, spacing: 8) {
            HStack(spacing: 8) {
                Image(systemName: "cube.transparent").foregroundStyle(Theme.accent)
                Text("Maquette reconstruite").font(.subheadline.weight(.semibold))
                Spacer()
                if m.lectureEnCours { ProgressView().controlSize(.small); Text("L'IA lit le toit").font(.caption).foregroundStyle(.secondary) }
            }
            Text(mo["resume"] as? String ?? "").font(.callout).fixedSize(horizontal: false, vertical: true)
            if let pan = meilleur, let appliquerPan {
                Button { appliquerPan(pan.pente, pan.azimut, pan.orientation) } label: {
                    Label("Prendre ce toit pour le calcul (\(nomAzimut(pan.azimut)), \(Fmt.n(pan.pente, 0))°)", systemImage: "arrow.down.doc")
                }.buttonStyle(.borderedProminent).tint(Theme.brand).controlSize(.small)
            }
            Text("Volumes simplifiés à partir du contour et des hauteurs de l'IGN, du relief laser et de la lecture de la photo par l'IA. À vérifier sur place.")
                .font(.caption2).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
        }
        .padding(12)
        .background(Theme.field.opacity(0.6), in: RoundedRectangle(cornerRadius: 12, style: .continuous))
    }

    /// Pans du toit relevés au LiDAR : pente, orientation, surface ; le meilleur peut être pris pour le calcul.
    private func pansLidar(_ r: ReliefLidar) -> some View {
        let grands = r.pans.filter { $0.surface >= 4 }.sorted { $0.surface > $1.surface }.prefix(6)
        let meilleur = r.pans.filter { $0.surface >= 4 && abs($0.azimut) <= 100 && $0.pente <= 60 }.min { abs($0.azimut) + abs($0.pente - 30) * 0.3 < abs($1.azimut) + abs($1.pente - 30) * 0.3 }
        return VStack(alignment: .leading, spacing: 8) {
            HStack(spacing: 8) {
                Image(systemName: "ruler").foregroundStyle(Theme.accent)
                Text("Toit relevé au LiDAR de l'IGN").font(.subheadline.weight(.semibold))
                Spacer()
                Text("\(Fmt.n(r.hauteurBatiment, 1)) m de haut").font(.caption).foregroundStyle(.secondary)
            }
            LazyVGrid(columns: [GridItem(.flexible(), alignment: .leading), GridItem(.flexible(), alignment: .leading)], alignment: .leading, spacing: 6) {
                ForEach(Array(grands)) { pan in
                    HStack(spacing: 6) {
                        Image(systemName: pan.pente < 6 ? "square" : "triangle").font(.caption2).foregroundStyle(pan.id == meilleur?.id ? Theme.accent : .secondary)
                        Text(pan.pente < 6 ? "Toit plat · \(Fmt.n(pan.surface, 0)) m²" : "\(nomAzimut(pan.azimut).capitalized) · \(Fmt.n(pan.pente, 0))° · \(Fmt.n(pan.surface, 0)) m²")
                            .font(.caption.weight(pan.id == meilleur?.id ? .semibold : .regular))
                    }
                }
            }
            if let pan = meilleur, let appliquerPan {
                Button { appliquerPan(pan.pente, pan.azimut, pan.orientation) } label: {
                    Label("Prendre le meilleur pan pour le calcul (\(nomAzimut(pan.azimut)), \(Fmt.n(pan.pente, 0))°)", systemImage: "arrow.down.doc")
                }.buttonStyle(.borderedProminent).tint(Theme.brand).controlSize(.small)
            }
            Text("Mesure laser de l'IGN (précision de l'ordre de 50 cm) : les modules sont posés sur les vrais pans, sans toucher les cheminées et édicules relevés.")
                .font(.caption2).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
        }
        .padding(12)
        .background(Theme.field.opacity(0.6), in: RoundedRectangle(cornerRadius: 12, style: .continuous))
    }

    /// Compteur des panneaux posés, en pastille (rouge si tout ne tient pas).
    private func compteur(_ sc: Scene3D) -> some View {
        let plein = p.panneaux > sc.capacite
        return Label("\(sc.poses) / \(p.panneaux) \(p.nomModule)", systemImage: plein ? "exclamationmark.triangle.fill" : "checkmark.circle.fill")
            .font(.caption.weight(.semibold)).foregroundStyle(plein ? Theme.fail : Theme.ok)
            .padding(.horizontal, 8).padding(.vertical, 4).background((plein ? Theme.fail : Theme.ok).opacity(0.12), in: Capsule())
    }

    /// Boutons posés sur la maquette : zoom, recentrer, plein écran.
    private var boutonsVue: some View {
        HStack(spacing: 2) {
            Button { m.vue(-35, 75) } label: { Image(systemName: "square.dashed").frame(width: 22, height: 20) }.help("Vue de dessus")
            Button { m.recentrer() } label: { Image(systemName: "scope").frame(width: 22, height: 20) }.help("Recentrer la vue")
            Button { pleinEcran = true } label: { Image(systemName: "arrow.up.left.and.arrow.down.right").frame(width: 22, height: 20) }.help("Plein écran")
        }
        .buttonStyle(.borderless)
        .padding(4).background(.regularMaterial, in: RoundedRectangle(cornerRadius: 9, style: .continuous))
    }

    /// Barre du soleil posée en bas de la maquette : jour, heure, animation.
    private func barreSoleil(_ course: Course) -> some View {
        HStack(spacing: 8) {
            Button { basculerAnimation(course) } label: { Image(systemName: m.anime ? "pause.fill" : "play.fill").frame(width: 18) }
                .buttonStyle(.borderless).help(m.anime ? "Pause" : "Animer la journée")
            Picker("", selection: $m.mois) { ForEach(1...12, id: \.self) { Text("21 \(nomsMois[$0 - 1])").tag($0) } }.labelsHidden().frame(width: 120)
            Image(systemName: "sunrise.fill").foregroundStyle(.orange).font(.caption)
            Slider(value: $m.heure, in: 4...20, step: 0.25)
            Image(systemName: "sunset.fill").foregroundStyle(.orange).font(.caption)
            Text(course.heureTexte).font(.caption.monospacedDigit().weight(.semibold)).frame(width: 52, alignment: .trailing)
        }
        .controlSize(.small)
        .padding(.horizontal, 10).padding(.vertical, 6)
        .background(.regularMaterial, in: Capsule())
    }

    private var legende: some View {
        let items: [(String, Color)] = (p.parking
            ? [("Enrobé du parking", Color(red: 92 / 255, green: 96 / 255, blue: 102 / 255)), ("Portiques acier", Color(red: 170 / 255, green: 175 / 255, blue: 182 / 255))]
            : [("Toit en tuiles", Color(red: 176 / 255, green: 92 / 255, blue: 70 / 255)), ("Murs et façades", Color(red: 238 / 255, green: 228 / 255, blue: 210 / 255))])
            + [("Panneaux solaires", Color(red: 32 / 255, green: 52 / 255, blue: 110 / 255)), ("Ombre portée", Color(red: 70 / 255, green: 80 / 255, blue: 95 / 255)),
               ("Rayons du soleil", Color(red: 1, green: 214 / 255, blue: 110 / 255)), ("Course du soleil", Color(red: 240 / 255, green: 150 / 255, blue: 20 / 255))]
        return LazyVGrid(columns: [GridItem(.adaptive(minimum: 150), alignment: .leading)], alignment: .leading, spacing: 4) {
            ForEach(items, id: \.0) { nom, c in
                HStack(spacing: 6) {
                    RoundedRectangle(cornerRadius: 2).fill(c).frame(width: 16, height: 12).overlay(RoundedRectangle(cornerRadius: 2).stroke(.black.opacity(0.4), lineWidth: 0.5))
                    Text(nom).font(.caption)
                }
            }
        }
    }

    private func choixPans(_ azPans: [Double]) -> some View {
        VStack(alignment: .leading, spacing: 2) {
            Text("Pans du toit équipés de panneaux").font(.caption.weight(.semibold))
            ForEach(0..<2, id: \.self) { i in
                Toggle(isOn: Binding(get: { m.pans[i] }, set: { nv in
                    var p2 = m.pans; p2[i] = nv
                    if p2.contains(true) { m.pans = p2 }   // au moins un pan
                })) {
                    let az = azPans[i]
                    Text("Panneaux sur le pan \(nomAzimut(az)) (\(abs(az) < 0.5 ? "plein sud" : "\(Fmt.n(abs(az), 0))° \(az < 0 ? "est" : "ouest") depuis le sud"))").font(.caption)
                }.toggleStyle(.checkbox)
            }
            Text("Le calcul garde l'orientation saisie : des panneaux sur un pan moins bien exposé produiront moins que prévu.").font(.caption2).foregroundStyle(.secondary)
        }
    }

    @ViewBuilder private func alerte(_ sc: Scene3D) -> some View {
        let plein = p.panneaux > sc.capacite
        Text(plein ? "\(p.parking ? "Ombrière pleine" : "Toit plein") : le calcul demande \(p.panneaux) \(p.nomModule), seuls \(sc.capacite) tiennent. Les \(p.panneaux - sc.capacite) autres ne sont pas posés : réduis la puissance visée."
                   : "\(p.panneaux) \(p.module == "panneau" ? "panneau(x)" : "capteur(s)") du calcul posé(s) \(p.parking ? "sur l'ombrière" : "sur le toit") ; place restante pour \(sc.capacite - p.panneaux) panneau(x) de plus (\(sc.capacite) au maximum).")
            .font(.callout).foregroundStyle(plein ? Theme.fail : .secondary).fixedSize(horizontal: false, vertical: true)
        if plein && sc.capacite > 0, let limiter {
            Button { limiter(sc.capacite) } label: { Label("Limiter le calcul à \(sc.capacite) panneaux", systemImage: "arrow.down.right.circle") }.buttonStyle(.borderedProminent).tint(Theme.fail)
        }
    }

    private func soleilCommandes(_ course: Course) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            Text("Course du soleil").font(.callout.weight(.semibold))
            HStack(spacing: 10) {
                Picker("Jour", selection: $m.mois) { ForEach(1...12, id: \.self) { Text("21 \(nomsMois[$0 - 1])").tag($0) } }.frame(width: 170)
                Text("Heure solaire").font(.caption)
                Slider(value: $m.heure, in: 4...20, step: 0.25).frame(width: 200)
                Button(m.anime ? "Pause" : "Animer la journée") { basculerAnimation(course) }
            }
        }
    }

    private func basculerAnimation(_ course: Course) {
        if m.anime { arreterAnimation(); return }
        if m.heure >= course.coucher - 0.1 { m.heure = max(4, (course.lever * 4).rounded(.down) / 4) }
        m.anime = true
        let modele = m, lat = p.latitude
        m.minuterie = Timer.scheduledTimer(withTimeInterval: 0.07, repeats: true) { _ in
            let c = Course(latitude: lat, mois: modele.mois, heure: modele.heure, pente: 0, azimuts: [0])
            if modele.heure + 0.1 > min(c.coucher, 20) { modele.minuterie?.invalidate(); modele.anime = false; return }
            modele.heure += 0.1
        }
    }
    private func arreterAnimation() { m.minuterie?.invalidate(); m.minuterie = nil; m.anime = false }

    private func flux(_ c: Course, sc: Scene3D, azPans: [Double]) -> String {
        let jour = c.hauteur > 0
        let e = c.eclairement
        let parPan: String
        if !p.parking && m.pans[0] && m.pans[1] && e.count == 2 {
            parPan = "pan \(nomAzimut(azPans[0])) \(Fmt.n(e[0], 0)) W/m², pan \(nomAzimut(azPans[1])) \(Fmt.n(e[1], 0)) W/m²"
        } else {
            let i = !p.parking && !m.pans[0] ? 1 : 0
            parPan = "\(Fmt.n(e.count > i ? e[i] : 0, 0)) W/m²"
        }
        let ou = abs(c.azimut) < 2 ? "plein sud" : "\(Fmt.n(abs(c.azimut), 0))° vers l'\(c.azimut < 0 ? "est" : "ouest") depuis le sud"
        return "21 \(nomsMois[m.mois - 1]), \(c.heureTexte) (heure solaire) - lever \(c.leverTexte), coucher \(c.coucherTexte). "
            + (jour ? "Soleil à \(Fmt.n(c.hauteur, 0))° de hauteur, \(ou). Éclairement par ciel clair sur les panneaux : \(parPan)."
                    : "Nuit : le soleil est sous l'horizon, les panneaux ne produisent pas.")
    }

    private func info(_ sc: Scene3D) -> String {
        let nomOrient = p.orientation == "seso" ? "sud-est / sud-ouest" : p.orientation == "eo" ? "est / ouest" : "sud"
        let ou = p.lieu.isEmpty ? "Aucun lieu choisi : soleil d'une latitude moyenne de France. " : "\(p.lieu) (latitude \(Fmt.n(p.latitude, 1))°). "
        if let b = batiment, let a = p.adresse {
            let t = toitReel ?? Batiment3D.Toit()
            let nomProche = t.orientation == "seso" ? "sud-est / sud-ouest" : t.orientation == "eo" ? "est / ouest" : "sud"
            let sens = abs(t.azimut) < 0.5 ? "plein sud" : "\(Fmt.n(abs(t.azimut), 0))° vers l'\(t.azimut < 0 ? "est" : "ouest") depuis le sud"
            return "\(a.libelle). Bâtiment réel : \(Fmt.n(b.surface, 0)) m² au sol, \(Fmt.n(b.hauteur, 1)) m de haut, \(sc.forme). "
                + (b.deuxPans ? "Pan le mieux exposé tourné \(sens) (orientation du calcul la plus proche : \(nomProche)). " : "")
                + "\(sc.poses) panneau(x) dessiné(s) sur \(p.panneaux)" + (sc.poses < p.panneaux ? " : ils ne tiennent pas tous sur ce toit." : ".")
                + " Forme au sol réelle ; pente du toit = inclinaison saisie (la vraie pente n'est pas connue). Ombre portée : celle du bâtiment seul. Photo aérienne : IGN en France, source nationale ou Copernicus ailleurs."
        }
        if p.parking {
            let files = max(1, p.files), places = max(1, p.places)
            return ou + "\(files > 1 ? "\(files) ombrières de \(places) places" : "Ombrière de \(places) places") (\(Fmt.n(Double(places) * LargeurPlace, 1)) m), poteaux de \(Fmt.n(p.hp, 1)) m, console de \(Fmt.n(p.lc, 2)) m, panneaux inclinés à \(Fmt.n(sc.pente, 0))° vers le \(nomOrient). \(sc.poses) panneau(x) dessiné(s) sur \(p.panneaux). Illustration seulement : places de 2,5 × 5 m, ombre portée de l'ombrière."
        }
        return ou + "Toit incliné à \(Fmt.n(sc.pente, 0))°, pan exposé au \(nomOrient). \(sc.poses) panneau(x) dessiné(s) sur \(p.panneaux)"
            + (sc.poses < p.panneaux ? " : ils ne tiennent pas tous sur ce toit de démonstration." : ".")
            + (p.inclinaison > 60 ? " Inclinaison limitée à 60° pour le dessin du toit." : "")
            + " Illustration seulement : maison de 11 × 8 m, ombre portée de la maison seule."
    }

    private var pleinEcranVue: some View {
        let sc = self.sc
        let azPans = [azPan, normaliser(azPan + 180)]
        let course = Course(latitude: p.latitude, mois: m.mois, heure: m.heure, pente: sc.pente, azimuts: azPans)
        return VStack(alignment: .leading, spacing: 10) {
            HStack(spacing: 12) {
                soleilCommandes(course)
                Button("Recentrer") { m.recentrer() }
                Spacer()
                Button("Fermer") { pleinEcran = false }.keyboardShortcut(.cancelAction)
            }
            vue(sc, course).frame(maxWidth: .infinity, maxHeight: .infinity)
            Text(flux(course, sc: sc, azPans: azPans)).font(.title3.weight(.semibold))
        }
        .padding(20)
        .frame(minWidth: 1100, minHeight: 760)
    }
}


// MARK: Lecture du toit par l'IA

/// Carte « Lecture du toit » : photo aérienne de l'IGN centrée sur le bâtiment, contour en jaune, lue par l'IA embarquée.
/// Les obstacles trouvés sont marqués sur la photo, gardés libres dans la maquette, et le faîtage lu donne le pan exposé.
private struct LectureToitCarte: View {
    @ObservedObject var m: Vue3DModele
    let batiment: Batiment3D
    let adresse: AdresseChoisie
    let centre: CLLocationCoordinate2D
    let rayon: Double
    let adressePos: CGPoint
    var prendreOrientation: ((String) -> Void)?
    private var photo: NSImage? { m.photoLecture }
    private var demi: Double { m.photoLectureDemi }

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(spacing: 8) {
                Image(systemName: "sparkle.magnifyingglass").foregroundStyle(Theme.accent)
                Text("Lecture du toit par l'IA").font(.subheadline.weight(.semibold))
                Spacer()
                if m.lectureEnCours { ProgressView().controlSize(.small) }
                Button { Task { await lireToitAutomatique(m, batiment: batiment, adresse: adresse, centre: centre, rayon: rayon, adressePos: adressePos) } } label: { Label("Relire", systemImage: "arrow.clockwise") }
                    .buttonStyle(.bordered).controlSize(.small).disabled(m.lectureEnCours)
            }
            if let photo {
                HStack(alignment: .top, spacing: 12) {
                    Image(nsImage: photo).resizable().aspectRatio(1, contentMode: .fit).frame(width: 150)
                        .overlay { marques }
                        .clipShape(RoundedRectangle(cornerRadius: 8, style: .continuous))
                    resultat
                }
            } else {
                Text(m.lectureEnCours ? "L'IA regarde la photo aérienne du bâtiment (5 secondes à 2 minutes)…" : "L'IA lit d'office la photo aérienne du bâtiment : forme du toit, sens du faîtage, cheminées, fenêtres de toit. La maquette en tient compte.")
                    .font(.caption).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
            }
            if !m.lectureEtat.isEmpty { Text(m.lectureEtat).font(.caption).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true) }
        }
        .padding(12)
        .background(Theme.field.opacity(0.6), in: RoundedRectangle(cornerRadius: 12, style: .continuous))
    }

    /// Obstacles lus, marqués sur la photo (cercle de la place laissée libre).
    private var marques: some View {
        GeometryReader { g in
            let k = g.size.width / (2 * demi)
            let liste: [LectureToitIA.Obstacle] = m.lecture?.obstacles ?? []
            ForEach(0..<liste.count, id: \.self) { i in marque(liste[i], k: k, taille: g.size) }
        }
    }

    private func marque(_ o: LectureToitIA.Obstacle, k: Double, taille: CGSize) -> some View {
        let d: Double = max(8, o.rayon * 2 * k)
        let x: Double = taille.width / 2 + o.x * k, y: Double = taille.height / 2 - o.y * k
        return Circle().strokeBorder(Color.red, lineWidth: 1.5).background(Circle().fill(Color.red.opacity(0.18))).frame(width: d, height: d).position(x: x, y: y)
    }

    @ViewBuilder private var resultat: some View {
        if let l = m.lecture {
            VStack(alignment: .leading, spacing: 5) {
                ligne("house", "Toit \(l.forme)" + (l.faitage != nil ? ", faîtage \(nomFaitage(l.faitage!))" : ""))
                if let az = l.azimut {
                    ligne("location.north.line", "Pan le mieux exposé : " + (abs(az) < 1 ? "plein sud" : "\(Fmt.n(abs(az), 0))° vers l'\(az < 0 ? "est" : "ouest")"))
                }
                ligne("exclamationmark.triangle", l.obstacles.isEmpty ? "Aucun obstacle vu" : resumeObstacles(l.obstacles))
                if !l.ombres.isEmpty { ligne("cloud.sun", l.ombres.joined(separator: ", ").prefix(1).uppercased() + l.ombres.joined(separator: ", ").dropFirst()) }
                ligne("checkmark.seal", "Confiance \(l.confiance) - à vérifier sur place")
                if let o = l.orientation, let prendreOrientation {
                    Button("Prendre cette orientation pour le calcul") { prendreOrientation(o) }.controlSize(.small)
                }
            }
            .font(.caption)
        } else {
            Text("Photo prête. L'analyse prend de 5 secondes à 2 minutes.").font(.caption).foregroundStyle(.secondary)
        }
    }

    private func ligne(_ icone: String, _ texte: String) -> some View {
        Label { Text(texte).fixedSize(horizontal: false, vertical: true) } icon: { Image(systemName: icone).foregroundStyle(Theme.accent).frame(width: 14) }
    }
    private func nomFaitage(_ f: Double) -> String { f < 22.5 || f >= 157.5 ? "est-ouest" : f < 67.5 ? "nord-est / sud-ouest" : f < 112.5 ? "nord-sud" : "nord-ouest / sud-est" }
    private func resumeObstacles(_ o: [LectureToitIA.Obstacle]) -> String {
        let pluriel = ["cheminée": "cheminées", "fenêtre de toit": "fenêtres de toit", "lucarne": "lucarnes", "antenne": "antennes",
                       "climatiseur": "climatiseurs", "ventilation": "sorties de ventilation", "autre": "autres obstacles"]
        return Dictionary(grouping: o, by: \.type).map { "\($0.value.count) \($0.value.count > 1 ? pluriel[$0.key] ?? $0.key : $0.key == "autre" ? "autre obstacle" : $0.key)" }.sorted().joined(separator: ", ")
    }

}


// MARK: Essai en ligne de commande

/// `Virex --maquette <dossier> "<adresse>" ["parking:<adresse>"]…` : rend la maquette 3D (relief LiDAR de l'IGN) en PNG, hors écran,
/// pour contrôler le rendu sans ouvrir l'app. Internet nécessaire (adresse, bâtiments, relief et photo de l'IGN).
enum MaquetteEssai {
    static func runIfRequested() {
        let args = CommandLine.arguments
        guard let k = args.firstIndex(of: "--maquette"), k + 2 < args.count else { return }
        let dossier = URL(fileURLWithPath: args[k + 1])
        try? FileManager.default.createDirectory(at: dossier, withIntermediateDirectories: true)
        // Le fil principal reste libre (le rendu SceneKit y passe) : on fait tourner sa boucle jusqu'à la fin
        final class Fin: @unchecked Sendable { var faite = false }
        let fin = Fin()
        Task.detached {
            for (n, brut) in args[(k + 2)...].enumerated() where !brut.hasPrefix("--") {
                let parking = brut.hasPrefix("parking:")
                let texte = parking ? String(brut.dropFirst(8)) : brut
                guard var a = await Reseau.chercher(texte, mode: "fr").first else { print("\(texte) : adresse introuvable"); continue }
                var p = Parametres3D(); p.panneaux = 14; p.inclinaison = parking ? 7 : 30; p.surfacePanneau = 1.95
                var sc: Scene3D
                var lidar: ReliefLidar?
                if parking {
                    p.parking = true; p.lieuParking = CGPoint(x: a.lon, y: a.lat); p.places = 20; p.files = 1; p.panneaux = 86
                    let voisins = await batimentsAutour(lon: a.lon, lat: a.lat, demi: 55)
                    let pk = await parkingReel(lon: a.lon, lat: a.lat)
                    let (p2, dx, dy) = ombriereSurParking(p, pk, batiments: voisins)
                    sc = sceneParking(p2)
                    let (r, e) = await ReliefLidar.charger(lon: a.lon, lat: a.lat, demi: 55, emprise: [], module: dimensions(p), nombre: 0)
                    if let r {
                        var autour = sceneLidar(r, photo: sc.photo, parking: (25, 2.5, rotationDe(p2), dx, dy), voisinsBdTopo: voisins.isEmpty ? nil : voisins)
                        for k in autour.indices { autour[k].pts = autour[k].pts.map { v($0.x - dx, $0.y - dy, $0.z) } }
                        sc.faces += autour; lidar = r
                    } else { print(e) }
                    print("\(a.libelle) (parking) : \(voisins.count) bâtiments BD TOPO autour, parking OpenStreetMap " + (pk.map { "\($0["longueur"] ?? "?") × \($0["largeur"] ?? "?") m, axe \($0["angle"] ?? "?")°" } ?? "non trouvé"))
                } else {
                    let (b, _, _) = await Reseau.batiment(a)
                    guard let b else { print("\(texte) : aucun bâtiment"); continue }
                    a.batiment = b; p.adresse = a
                    let (c, ray) = centreDuBatiment(b)
                    let lat = a.lat + c.y / 110_574, lon = a.lon + c.x / (111_320 * cos(a.lat * .pi / 180))
                    let (r, _) = await ReliefLidar.charger(lon: lon, lat: lat, demi: min(45, max(22, ray * 2.2)), emprise: b.emprise.map { CGPoint(x: $0.x - c.x, y: $0.y - c.y) },
                                                           module: dimensions(p), nombre: p.panneaux)
                    lidar = r
                    guard let mo = await demanderModele(b, centre: c, lidar: r, ia: nil, p: p) else { print("\(texte) : maquette impossible"); continue }
                    sc = sceneBatimentSimple(b, a, mo, lidar: r)
                    print("\(a.libelle) : \(mo["resume"] as? String ?? "") \(sc.poses)/\(sc.capacite) modules.")
                    if let r { print("   pans LiDAR : " + r.pans.filter { $0.surface >= 3 }.sorted { $0.surface > $1.surface }.prefix(6).map { "az \(Int($0.azimut))° pente \(Int($0.pente))° \(Int($0.surface)) m²" }.joined(separator: " | ")) }
                    // Contrôle : photo aérienne du bâtiment, contour BD TOPO en jaune, arêtes du toit de la maquette en rouge
                    let dctl = min(40, max(14, ray * 1.6))
                    let uctl = CoreBridge.call(["op": "adresse.urlsBatiment", "lon": lon, "lat": lat, "pays": a.pays, "demi": dctl, "pixels": 800]) ?? [:]
                    if let url = uctl["photo"] as? String, let img = await Reseau.image(url) {
                        let nn = 800.0
                        func px(_ x: Double, _ y: Double) -> NSPoint { NSPoint(x: nn / 2 + x / (2 * dctl) * nn, y: nn / 2 + y / (2 * dctl) * nn) }
                        let ctl = NSImage(size: NSSize(width: nn, height: nn), flipped: false) { rr in
                            img.draw(in: rr)
                            let e = NSBezierPath(); for (k, q) in b.emprise.enumerated() { let pt = px(q.x - c.x, q.y - c.y); if k == 0 { e.move(to: pt) } else { e.line(to: pt) } }
                            e.close(); e.lineWidth = 2; NSColor.systemYellow.setStroke(); e.stroke()
                            for f in mo["faces"] as? [[String: Any]] ?? [] where (f["nature"] as? String) == "toit" || (f["nature"] as? String) == "terrasse" {
                                let q = (f["pts"] as? [[Double]] ?? []); guard q.count >= 3 else { continue }
                                let t = NSBezierPath(); for (k, w) in q.enumerated() { let pt = px(w[0], w[1]); if k == 0 { t.move(to: pt) } else { t.line(to: pt) } }
                                t.close(); t.lineWidth = 2.5; NSColor.systemRed.setStroke(); t.stroke()
                            }
                            return true
                        }
                        if let tiff = ctl.tiffRepresentation, let rep = NSBitmapImageRep(data: tiff), let png = rep.representation(using: .png, properties: [:]) {
                            let f = dossier.appendingPathComponent("controle-\(n + 1).png"); try? png.write(to: f); print("→ " + f.path)
                        }
                    }
                }
                let photo = await sc.photo.asyncMap { await Reseau.image($0) } ?? nil
                let course = SoleilRendu(hauteur: 55, azimut: -35)
                for (i, (lacet, tangage)) in [(-35.0, 40.0), (20.0, 60.0), (0.0, 89.0)].enumerated() {
                    let faces = facesDeRendu(sc, module: p.module), cz = sc.centreZ, ray = sc.rayon, pd = sc.photoDemi
                    let img = await MainActor.run {
                        Maquette3DRendu(faces: faces, cle: "essai", centreZ: cz, rayon: ray, soleil: course, photo: photo, photoDemi: pd, vue: (lacet, tangage, 0))
                            .image(CGSize(width: 1400, height: 860))
                    }
                    if let img, let tiff = img.tiffRepresentation, let rep = NSBitmapImageRep(data: tiff),
                       let png = rep.representation(using: .png, properties: [:]) {
                        let f = dossier.appendingPathComponent("maquette-\(n + 1)-\(i + 1).png"); try? png.write(to: f); print("→ " + f.path)
                    }
                }
                _ = lidar
            }
            fin.faite = true
        }
        while !fin.faite { RunLoop.main.run(until: Date().addingTimeInterval(0.05)) }
        exit(0)
    }
}

extension Optional {
    func asyncMap<T>(_ f: (Wrapped) async -> T) async -> T? { if let w = self { return await f(w) }; return nil }
}
