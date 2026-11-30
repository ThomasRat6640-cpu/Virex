import SwiftUI
import MapKit
import AppKit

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
    @Published var lacet = -35.0
    @Published var tangage = 28.0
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
    var minuterie: Timer?
    func recentrer() { lacet = -35; tangage = 28; vueN += 1 }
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
}

/// Scène calculée : faces, panneaux posés, place disponible, cadrage.
private struct Scene3D {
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
    f.append(Face(pts: [R(-L, -demi, Murs), R(L, -demi, Murs), R(L, 0, faitage), R(-L, 0, faitage)], couleur: toit))
    f.append(Face(pts: [R(-L, demi, Murs), R(L, demi, Murs), R(L, 0, faitage), R(-L, 0, faitage)], couleur: toit))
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
    var f: [Face] = [Face(pts: [v(-sol, -sol, -0.01), v(sol, -sol, -0.01), v(sol, sol, -0.01), v(-sol, sol, -0.01)], couleur: Coul(150, 190, 120), ombree: false, trait: Coul(150, 190, 120))]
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
private func sceneBatiment(_ p: Parametres3D, _ b: Batiment3D, _ a: AdresseChoisie, pans: [Bool], tourne: Bool) -> Scene3D {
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
        let ang = (tourne ? b.toitTourne : b.toit).faitage * .pi / 180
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
                    if [P(a, m), P(a + l, m), P(a + l, m + h), P(a, m + h)].allSatisfy(libre) { places.append(([Sur(a, m), Sur(a + l, m), Sur(a + l, m + h), Sur(a, m + h)], indicePan[i])) }
                    a += l + jeu
                }
                m += h + jeu
            }
        }
        sc.capacite = places.count; sc.poses = min(p.panneaux, sc.capacite)
        for (coins, support) in places.prefix(sc.poses) { f.append(Face(pts: coins, couleur: bleuPanneau, trait: cadre, epaisseur: 0.8, support: support)) }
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
            while x <= sc.rayon { if [R(x, y), R(x + l, y), R(x + l, y + h * cosp), R(x, y + h * cosp)].allSatisfy(libre) { places.append((x, y)) }; x += l + jeu }
            y += pas
        }
        sc.capacite = places.count; sc.poses = min(p.panneaux, sc.capacite)
        func P3(_ x: Double, _ y: Double, _ z: Double) -> V3 { let q = R(x, y); return v(q.x, q.y, z) }
        for (x, y) in places.prefix(sc.poses) {
            f.append(Face(pts: [P3(x, y, murs + 0.15), P3(x + l, y, murs + 0.15), P3(x + l, y + h * cosp, murs + 0.15 + h * sinp), P3(x, y + h * cosp, murs + 0.15 + h * sinp)], couleur: bleuPanneau, trait: cadre, epaisseur: 0.8, support: dessus))
        }
        sc.centreZ = murs / 2
    }
    sc.recul = 34 * sc.rayon / 7.5 + max(0, sc.centreZ - 2.5) * 1.5
    sc.faces = f
    return sc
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
    var limiter: ((Int) -> Void)?
    @StateObject private var m = Vue3DModele()
    @State private var pleinEcran = false
    /// Vue réelle (plan Apple) quand le lieu est connu ; sinon la maquette dessinée.
    @AppStorage("maquetteVueReelle") private var vueReelle = true
    @ObservedObject private var images = ImagesReseau.partage
    @State private var depart: (lacet: Double, tangage: Double, dx: Double, dy: Double, deplace: Bool)?
    @State private var zoomDepart: Double?

    private var batiment: Batiment3D? { p.parking ? nil : p.adresse?.batiment }
    private var sc: Scene3D {
        if p.parking { return sceneParking(p) }
        if let b = batiment, let a = p.adresse { return sceneBatiment(p, b, a, pans: m.pans, tourne: m.faitageTourne) }
        return sceneMaison(p, pans: m.pans)
    }
    private var toitReel: Batiment3D.Toit? { batiment.map { m.faitageTourne ? $0.toitTourne : $0.toit } }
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
                .font(.callout).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
            Group {
                if vueReelle, let o = origine(sc) {
                    PlanReel3D(modules: modulesGeo(sc, o), emprise: empriseGeo(o), centre: geo(o, sc.adressePos.map { SIMD2($0.x, $0.y) } ?? .zero),
                               taille: sc.rayon * 2, libelle: p.adresse?.libelle ?? "Projet",
                               couleurModule: p.module == "panneau" ? Color(red: 0.10, green: 0.18, blue: 0.45) : Color(red: 0.05, green: 0.06, blue: 0.10),
                               cap: m.lacet, dessus: m.tangage > 70)
                        .frame(height: 400).clipShape(RoundedRectangle(cornerRadius: 12, style: .continuous))
                } else {
                    vue(sc, course).overlay(alignment: .topTrailing) { boutonsVue.padding(8) }
                }
            }
                .overlay(alignment: .bottom) { barreSoleil(course).padding(8) }
            // Vues toutes faites
            HStack(spacing: 6) {
                ForEach([("Vue du sud", 0.0), ("Trois quarts", -35.0), ("De côté", -90.0), ("De l'ouest", 60.0)], id: \.0) { nom, a in
                    Button(nom) { m.vue(a) }.buttonStyle(.bordered).controlSize(.small)
                }
                Spacer()
                Text("Glisser pour tourner, pincer ou molette pour zoomer").font(.caption2).foregroundStyle(.secondary)
            }
            Label(flux(course, sc: sc, azPans: azPans), systemImage: course.hauteur > 0 ? "sun.max.fill" : "moon.stars.fill")
                .font(.callout).foregroundStyle(.primary).fixedSize(horizontal: false, vertical: true)
                .padding(10).frame(maxWidth: .infinity, alignment: .leading)
                .background(Color.yellow.opacity(course.hauteur > 0 ? 0.10 : 0.0), in: RoundedRectangle(cornerRadius: 10, style: .continuous))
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
        .onChange(of: p.adresse?.libelle) { m.faitageTourne = false; m.pans = [true, false] }
        .onDisappear { arreterAnimation() }
    }

    private func vue(_ sc: Scene3D, _ course: Course) -> some View {
        Maquette3DRendu(faces: facesRendu(sc), cle: "\(p)|\(m.pans)|\(m.faitageTourne)", centreZ: sc.centreZ, rayon: sc.rayon,
                        soleil: soleilRendu(course), photo: sc.photo.flatMap { images.image($0) }, photoDemi: sc.photoDemi,
                        vue: (m.lacet, m.tangage, m.vueN))
            .aspectRatio(W / H, contentMode: .fit)
            .background(Color.black.opacity(0.05), in: RoundedRectangle(cornerRadius: 12, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 12, style: .continuous).strokeBorder(Theme.stroke))
    }

    /// Faces de la scène avec leur matière (repérée par la couleur de la scène) et, pour les modules et la photo, leurs coordonnées de texture.
    private func facesRendu(_ sc: Scene3D) -> [FaceRendu] {
        func cle(_ c: Coul) -> String { "\(Int(c.r))-\(Int(c.g))-\(Int(c.b))" }
        let matieres: [String: String] = ["176-92-70": "tuiles", "238-228-210": "mur", "170-170-165": "terrasse", "92-96-102": "enrobe",
            "96-128-150": "vitre", "170-205-230": "vitre", "58-78-98": "vitre", "170-175-182": "acier", "25-25-28": "pneu", "150-190-120": "herbe",
            "178-34-34": "carrosserie", "30-64-140": "carrosserie", "228-228-232": "carrosserie", "35-35-40": "carrosserie", "125-135-145": "carrosserie",
            "20-95-70": "carrosserie", "200-150-40": "carrosserie"]
        return sc.faces.map { f in
            let pts = f.pts.map { SIMD3($0.x, $0.y, $0.z) }
            var r = FaceRendu(pts: pts, matiere: matieres[cle(f.couleur)] ?? "", couleur: (f.couleur.r, f.couleur.g, f.couleur.b))
            if f.photo {
                r.matiere = "photo"; let d = max(1, sc.photoDemi)
                r.uv = f.pts.map { CGPoint(x: 0.5 + $0.x / (2 * d), y: 0.5 - $0.y / (2 * d)) }
            } else if f.couleur == bleuPanneau {
                r.matiere = p.module
                if f.pts.count == 4 { r.uv = [CGPoint(x: 0, y: 1), CGPoint(x: 1, y: 1), CGPoint(x: 1, y: 0), CGPoint(x: 0, y: 0)] }
            }
            return r
        }
    }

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
