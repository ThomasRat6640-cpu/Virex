import SwiftUI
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
    var minuterie: Timer?
    func recentrer() { zoom = 1; decalX = 0; decalY = 0; tangage = 28 }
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
    var support = -1; var toiture = false; var sol = false
}

/// Scène calculée : faces, panneaux posés, place disponible, cadrage.
private struct Scene3D {
    var faces: [Face] = []
    var poses = 0, capacite = 0
    var pente = 0.0
    var centreZ = 2.5, recul = 34.0, rayon = 7.5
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
    let rot = rotationDe(p.orientation)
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
    let l = 1.13, h = p.surfacePanneau / l, marge = 0.4, jeu = 0.03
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
    let rot = rotationDe(p.orientation)
    func R(_ x: Double, _ y: Double, _ z: Double) -> V3 { v(x * cos(rot) - y * sin(rot), x * sin(rot) + y * cos(rot), z) }
    let sol = max(demiL, profondeur / 2) + 25
    var f: [Face] = [Face(pts: [v(-sol, -sol, -0.01), v(sol, -sol, -0.01), v(sol, sol, -0.01), v(-sol, sol, -0.01)], couleur: Coul(150, 190, 120), ombree: false, trait: Coul(150, 190, 120))]
    let enrobe = Coul(92, 96, 102), blanc = Coul(235, 235, 235)
    f.append(Face(pts: [R(-demiL - 1.5, -profondeur / 2 - allee, 0), R(demiL + 1.5, -profondeur / 2 - allee, 0), R(demiL + 1.5, profondeur / 2 + 1, 0), R(-demiL - 1.5, profondeur / 2 + 1, 0)], couleur: enrobe, ombree: false, sol: true))
    let voitures = places * files <= 400          // au-delà, trop de détails : structure et panneaux seulement
    let pasVoiture = max(1, Int((Double(places * files) * 0.75 / 90).rounded(.up)))   // au plus 90 voitures
    let teintes = [Coul(178, 34, 34), Coul(30, 64, 140), Coul(228, 228, 232), Coul(35, 35, 40), Coul(125, 135, 145), Coul(20, 95, 70), Coul(200, 150, 40)]
    let acier = Coul(170, 175, 182), vitre = Coul(58, 78, 98), pneu = Coul(25, 25, 28), jante = Coul(190, 194, 200), noirMat = Coul(40, 42, 46)
    let l = 1.13, h = p.surfacePanneau / l, jeu = 0.02, cp = cos(pente * .pi / 180), sp = sin(pente * .pi / 180)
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

// MARK: Dessin

private struct Dessin3D: View {
    let p: Parametres3D
    @ObservedObject var m: Vue3DModele
    let sc: Scene3D
    let course: Course

    var body: some View {
        Canvas { ctx, size in
            let k0 = min(size.width / W, size.height / H)
            ctx.scaleBy(x: k0, y: k0)
            ctx.clip(to: Path(CGRect(x: 0, y: 0, width: W, height: H)))
            dessiner(&ctx)
        }
        .aspectRatio(W / H, contentMode: .fit)
        .background(Color(red: 214 / 255, green: 233 / 255, blue: 248 / 255), in: RoundedRectangle(cornerRadius: 8))
        .clipShape(RoundedRectangle(cornerRadius: 8))
    }

    private func col(_ c: Coul, _ a: Double = 1) -> Color { Color(red: c.r / 255, green: c.g / 255, blue: c.b / 255, opacity: a) }

    private func dessiner(_ ctx: inout GraphicsContext) {
        let faces = sc.faces
        let a = m.lacet * .pi / 180, b = m.tangage * .pi / 180
        let oeil = v(sin(a) * cos(b), -cos(a) * cos(b), sin(b))
        let droite = v(cos(a), sin(a), 0)
        let haut = oeil.cross(droite).unit
        let focale = 820.0, distance = sc.recul, centreZ = sc.centreZ, zoom = m.zoom, dx = m.decalX, dy = m.decalY
        func proj(_ p: V3) -> CGPoint {
            let q = p - v(0, 0, centreZ)
            let k = focale * zoom / max(distance - q.dot(oeil), 1)
            return CGPoint(x: W / 2 + dx + q.dot(droite) * k, y: H * 0.64 + dy - q.dot(haut) * k)
        }
        func chemin(_ pts: [CGPoint], ferme: Bool = true) -> Path { var pa = Path(); if let f = pts.first { pa.move(to: f); pts.dropFirst().forEach { pa.addLine(to: $0) }; if ferme { pa.closeSubpath() } }; return pa }

        let soleil = Course.direction(course.hauteur, course.azimut)
        let jour = soleil.z > 0
        let lumiere = jour ? soleil : v(0, 0, 1)
        let centreScene = v(0, 0, centreZ)
        func centre(_ f: Face) -> V3 { let n = Double(f.pts.count); return f.pts.reduce(v(0, 0, 0), +) * (1 / n) }
        func vueDeFace(_ f: Face) -> Bool {
            var n = (f.pts[1] - f.pts[0]).cross(f.pts[2] - f.pts[0])
            if n.dot(centre(f) - centreScene) < 0 { n = n * -1 }
            return n.dot(oeil) > 0
        }
        // Ordre du peintre : sol, puis le reste du plus loin au plus proche, toitures après les murs ; chaque face posée suit son support
        var surSupport: [Int: [Face]] = [:]
        for f in faces where f.support >= 0 { surSupport[f.support, default: []].append(f) }
        let libres = faces.enumerated().filter { $0.element.support < 0 }
        let tries = libres.sorted { x, y in
            func cle(_ e: (offset: Int, element: Face)) -> Int { e.offset == 0 ? -1 : e.element.sol ? 0 : e.element.toiture ? 2 : 1 }
            let cx = cle(x), cy = cle(y)
            if cx != cy { return cx < cy }
            return centre(x.element).dot(oeil) < centre(y.element).dot(oeil)
        }
        var ordre: [(Face, Bool)] = []   // (face, est le fond)
        for (k, f) in tries {
            ordre.append((f, k == 0))
            if vueDeFace(f) { ordre += (surSupport[k] ?? []).map { ($0, false) } }
        }
        // Ombre portée : sommets projetés au sol selon les rayons du soleil, puis leur enveloppe
        var ombreFaite = false
        func ombre(_ ctx: inout GraphicsContext) {
            ombreFaite = true
            guard jour, soleil.z >= 0.03 else { return }
            let pts = faces.enumerated().filter { $0.offset > 0 && !$0.element.sol && $0.element.support < 0 }.flatMap { $0.element.pts }
                .map { p -> (Double, Double) in let q = p.z > 0.01 ? p - soleil * (p.z / soleil.z) : p; return (q.x, q.y) }
            let env = enveloppe(pts)
            if env.count >= 3 {
                let alpha = min(max(120 * soleil.z + 50, 50), 120) / 255
                ctx.fill(chemin(env.map { proj(v($0.0, $0.1, 0.01)) }), with: .color(Color(red: 10 / 255, green: 20 / 255, blue: 40 / 255, opacity: alpha)))
            }
        }
        for (f, fond) in ordre {
            if !ombreFaite && !fond && !f.sol { ombre(&ctx) }
            var n = (f.pts[1] - f.pts[0]).cross(f.pts[2] - f.pts[0]).unit
            if n.dot(oeil) < 0 { n = n * -1 }
            let lum = f.ombree ? (jour ? 0.5 + 0.5 * max(0, n.dot(lumiere)) : 0.45) : 1
            var c = Coul(f.couleur.r * lum, f.couleur.g * lum, f.couleur.b * lum)
            if jour && f.couleur == bleuPanneau {   // reflet bleu clair quand le soleil frappe le panneau de face
                let r = pow(max(0, n.dot(soleil)), 3) * 0.55
                c = Coul(c.r + (150 - c.r) * r, c.g + (185 - c.g) * r, c.b + (240 - c.b) * r)
            }
            let pa = chemin(f.pts.map(proj))
            ctx.fill(pa, with: .color(col(c)))
            ctx.stroke(pa, with: .color(col(f.trait ?? Coul(60, 60, 60))), lineWidth: f.epaisseur)
        }
        // Rose des vents au sol
        let e = sc.rayon / 7.5
        let c0 = v(sc.rayon * 0.73 + 3.5 * e, -sc.rayon * 0.53 - 4 * e, 0)
        ctx.stroke(chemin([proj(c0 + v(0, -1.2, 0) * e), proj(c0 + v(0, 1.2, 0) * e)], ferme: false), with: .color(.gray), lineWidth: 0.8)
        ctx.stroke(chemin([proj(c0 + v(-1.2, 0, 0) * e), proj(c0 + v(1.2, 0, 0) * e)], ferme: false), with: .color(.gray), lineWidth: 0.8)
        for (lettre, d) in [("N", v(0, 1.6, 0)), ("S", v(0, -1.6, 0)), ("E", v(1.6, 0, 0)), ("O", v(-1.6, 0, 0))] {
            ctx.draw(Text(lettre).font(.system(size: lettre == "S" ? 11 : 9, weight: lettre == "S" ? .bold : .regular)).foregroundColor(lettre == "S" ? .red : .black), at: proj(c0 + d * e))
        }
        // Course du soleil : arc pointillé, heures paires, soleil à l'heure choisie
        let rs = 9.5 * e, orange = Color(red: 240 / 255, green: 150 / 255, blue: 20 / 255)
        let arc = course.arc.map { proj(Course.direction($0.h, $0.az) * rs) }
        if arc.count > 1 { ctx.stroke(chemin(arc, ferme: false), with: .color(orange), style: StrokeStyle(lineWidth: 1.4, dash: [5, 4])) }
        var tt = course.lever.rounded(.up)
        while tt <= course.coucher {
            if Int(tt) % 2 == 0, let (hh, az) = course.position(tt) {
                let pt = proj(Course.direction(hh, az) * rs)
                ctx.fill(Path(ellipseIn: CGRect(x: pt.x - 2.2, y: pt.y - 2.2, width: 4.4, height: 4.4)), with: .color(orange))
                ctx.draw(Text("\(Int(tt)) h").font(.system(size: 9)).foregroundColor(Color(red: 150 / 255, green: 80 / 255, blue: 0)), at: CGPoint(x: pt.x, y: pt.y - 9))
            }
            tt += 1
        }
        if jour {
            let spt = proj(soleil * rs)
            // Rayons parallèles du ciel vers les panneaux, plus lumineux à l'impact et quand ils arrivent de face
            let aPanneaux = faces.contains { $0.couleur == bleuPanneau }
            var impacts: [(V3, Double)] = []
            for pf in faces where pf.couleur == bleuPanneau || (pf.toiture && !aPanneaux) {
                var nf = (pf.pts[1] - pf.pts[0]).cross(pf.pts[2] - pf.pts[0]).unit
                if nf.z < 0 { nf = nf * -1 }
                let cosI = nf.dot(soleil)
                if cosI > 0.02 { impacts.append((centre(pf), cosI)) }
            }
            let saut = max(1, impacts.count / 16), lr = rs * 1.1
            for i in stride(from: 0, to: impacts.count, by: saut) {
                let (cible, cosI) = impacts[i]
                for t in 0..<4 {
                    let p0 = cible + soleil * (lr * (1 - Double(t) / 4)), p1 = cible + soleil * (lr * (1 - Double(t + 1) / 4))
                    let alpha = (40 + 50 * Double(t) * (0.4 + 0.6 * cosI)) / 255
                    ctx.stroke(chemin([proj(p0), proj(p1)], ferme: false), with: .color(Color(red: 1, green: 214 / 255, blue: 110 / 255, opacity: alpha)), lineWidth: 0.9 + 0.5 * Double(t))
                }
                let pi = proj(cible), r = 1.5 + 3 * cosI
                ctx.fill(Path(ellipseIn: CGRect(x: pi.x - r, y: pi.y - r, width: 2 * r, height: 2 * r)), with: .color(Color(red: 1, green: 236 / 255, blue: 160 / 255, opacity: (60 + 110 * cosI) / 255)))
            }
            for (rh, ah) in [(34.0, 30.0), (24.0, 50.0), (17.0, 80.0)] {
                ctx.fill(Path(ellipseIn: CGRect(x: spt.x - rh, y: spt.y - rh, width: 2 * rh, height: 2 * rh)), with: .color(Color(red: 1, green: 220 / 255, blue: 90 / 255, opacity: ah / 255)))
            }
            let disque = Path(ellipseIn: CGRect(x: spt.x - 12, y: spt.y - 12, width: 24, height: 24))
            ctx.fill(disque, with: .color(Color(red: 1, green: 226 / 255, blue: 90 / 255)))
            ctx.stroke(disque, with: .color(Color(red: 245 / 255, green: 170 / 255, blue: 30 / 255)), lineWidth: 1.4)
        }
        // Compteur : panneaux posés / panneaux du calcul (rouge si plus de place)
        let plein = p.panneaux > sc.capacite
        let texte = Text("\(sc.poses) / \(p.panneaux) panneaux").font(.system(size: 13, weight: .bold))
            .foregroundColor(plein ? Color(red: 0.78, green: 0.12, blue: 0.12) : Color(red: 0.08, green: 0.35, blue: 0.16))
        let r = ctx.resolve(texte), t = r.measure(in: CGSize(width: 400, height: 40))
        ctx.fill(Path(roundedRect: CGRect(x: 8, y: 6, width: t.width + 8, height: t.height + 4), cornerRadius: 3), with: .color(.white.opacity(0.88)))
        ctx.draw(r, at: CGPoint(x: 12, y: 8), anchor: .topLeading)
    }
}

// MARK: Vue complète

struct Installation3DView: View {
    let p: Parametres3D
    /// Bouton « Limiter le calcul » (toit plein) : nombre de panneaux qui tiennent.
    var limiter: ((Int) -> Void)?
    @StateObject private var m = Vue3DModele()
    @State private var pleinEcran = false
    @State private var depart: (lacet: Double, tangage: Double, dx: Double, dy: Double, deplace: Bool)?
    @State private var zoomDepart: Double?

    private var sc: Scene3D { p.parking ? sceneParking(p) : sceneMaison(p, pans: m.pans) }
    private var azPan: Double { azimutDe(p.orientation) }

    var body: some View {
        let sc = self.sc
        let azPans = [azPan, normaliser(azPan + 180)]
        let course = Course(latitude: p.latitude, mois: m.mois, heure: m.heure, pente: sc.pente, azimuts: azPans)
        VStack(alignment: .leading, spacing: 8) {
            Text("Installation en 3D").font(.callout.weight(.semibold))
            Text(p.parking ? "L'ombrière du parking avec les panneaux du calcul, orientée et inclinée comme saisi. Fais glisser l'image ou utilise le curseur pour tourner autour."
                           : "Une maison simple avec les panneaux du calcul, orientée et inclinée comme saisi. Fais glisser l'image ou utilise le curseur pour tourner autour.")
                .font(.caption).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
            vue(sc, course)
            HStack(spacing: 8) {
                Button("Plein écran") { pleinEcran = true }
                Button { m.zoom = max(0.4, m.zoom / 1.3) } label: { Image(systemName: "minus.magnifyingglass") }.help("Dézoomer la vue 3D")
                Button { m.zoom = min(8, m.zoom * 1.3) } label: { Image(systemName: "plus.magnifyingglass") }.help("Zoomer la vue 3D")
                Button("Recentrer la vue") { m.recentrer() }
            }
            Text("Glisser : tourner et monter / descendre. Maj + glisser : se déplacer. Pincer le pavé tactile : zoom.").font(.caption).foregroundStyle(.secondary)
            legende
            if !p.parking { choixPans(azPans) }
            alerte(sc)
            soleilCommandes(course)
            Text(flux(course, sc: sc, azPans: azPans)).font(.callout.weight(.semibold)).fixedSize(horizontal: false, vertical: true)
            VStack(alignment: .leading, spacing: 4) {
                HStack { Text("Tourner la vue").font(.caption); Slider(value: $m.lacet, in: -180...180).frame(width: 240) }
                HStack(spacing: 8) {
                    Button("Vue du sud") { m.lacet = 0 }
                    Button("Vue de trois quarts") { m.lacet = -35 }
                    Button("Vue de côté") { m.lacet = -90 }
                }
            }
            Text(info(sc)).font(.caption).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
        }
        .sheet(isPresented: $pleinEcran) { pleinEcranVue }
        .onDisappear { arreterAnimation() }
    }

    private func vue(_ sc: Scene3D, _ course: Course) -> some View {
        Dessin3D(p: p, m: m, sc: sc, course: course)
            .gesture(DragGesture(minimumDistance: 1)
                .onChanged { g in
                    if depart == nil { depart = (m.lacet, m.tangage, m.decalX, m.decalY, NSEvent.modifierFlags.contains(.shift)) }
                    guard let d = depart else { return }
                    if d.deplace { m.decalX = d.dx + g.translation.width; m.decalY = d.dy + g.translation.height; return }
                    m.tangage = min(max(d.tangage + g.translation.height * 0.3, 8), 85)
                    m.lacet = normaliser(d.lacet + g.translation.width * 0.6)
                }
                .onEnded { _ in depart = nil })
            .simultaneousGesture(MagnifyGesture()
                .onChanged { g in if zoomDepart == nil { zoomDepart = m.zoom }; m.zoom = min(max((zoomDepart ?? 1) * g.magnification, 0.4), 8) }
                .onEnded { _ in zoomDepart = nil })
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
        Text(plein ? "\(p.parking ? "Ombrière pleine" : "Toit plein") : le calcul demande \(p.panneaux) panneaux, seuls \(sc.capacite) tiennent. Les \(p.panneaux - sc.capacite) autres ne sont pas posés : réduis la puissance visée."
                   : "\(p.panneaux) panneau(x) du calcul posé(s) \(p.parking ? "sur l'ombrière" : "sur le toit") ; place restante pour \(sc.capacite - p.panneaux) panneau(x) de plus (\(sc.capacite) au maximum).")
            .font(.callout.weight(.semibold)).foregroundStyle(plein ? Color.red : Color.green).fixedSize(horizontal: false, vertical: true)
        if plein && sc.capacite > 0, let limiter {
            Button("Limiter le calcul à \(sc.capacite) panneaux (ce qui tient sur le toit)") { limiter(sc.capacite) }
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
                Button { m.zoom = max(0.4, m.zoom / 1.3) } label: { Image(systemName: "minus.magnifyingglass") }
                Button { m.zoom = min(8, m.zoom * 1.3) } label: { Image(systemName: "plus.magnifyingglass") }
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
