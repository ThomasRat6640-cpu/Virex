import SwiftUI
import SceneKit
import Metal
import AppKit

// Rendu de la maquette 3D avec SceneKit (moteur 3D de macOS) : vraie profondeur, lumière du soleil avec ombres portées
// douces, matières (tuiles, cellules des panneaux, vitrages, carrosserie), ciel qui suit l'heure, caméra qui tourne
// autour de la scène. Les faces viennent des scènes de Installation3DView (maison, bâtiment réel, ombrière) ;
// ici on ne fait que les dessiner. Repère de la scène : x est, y nord, z haut ; SceneKit : y haut, donc (x, z, -y).

/// Une face prête à dessiner : sommets (repère de la scène), matière, coordonnées de texture éventuelles.
struct FaceRendu {
    var pts: [SIMD3<Double>]
    var matiere: String
    var couleur: (Double, Double, Double)
    var uv: [CGPoint]? = nil
    /// Arête tracée en trait fin (volumes bâtis) : rendu net de maquette d'architecte.
    var arete = false
}

/// Ce qui change sans reconstruire la scène : le soleil.
struct SoleilRendu: Equatable { var hauteur = 45.0, azimut = 0.0, arc: [SIMD2<Double>] = [], heures: [SIMD3<Double>] = [] }

struct Maquette3DRendu: NSViewRepresentable {
    let faces: [FaceRendu]
    let cle: String
    let centreZ: Double
    let rayon: Double
    let soleil: SoleilRendu
    var photo: NSImage?
    var photoDemi = 0.0
    /// Demande de vue toute faite : (lacet, tangage, compteur) ; le compteur change à chaque appui.
    var vue: (lacet: Double, tangage: Double, n: Int)

    func makeCoordinator() -> Coord { Coord() }

    func makeNSView(context: Context) -> SCNView {
        let v = SCNView()
        v.antialiasingMode = .multisampling4X
        v.allowsCameraControl = true
        v.defaultCameraController.interactionMode = .orbitTurntable
        v.defaultCameraController.inertiaEnabled = true
        v.backgroundColor = .clear
        v.wantsLayer = true
        v.layer?.cornerRadius = 12
        v.layer?.masksToBounds = true
        return v
    }

    func updateNSView(_ v: SCNView, context: Context) {
        let c = context.coordinator
        let cleComplete = cle + (photo != nil ? "+photo" : "")
        if c.cle != cleComplete {
            let premiere = c.cle.isEmpty
            c.cle = cleComplete
            // Position de la caméra en cours (déplacée à la souris) : gardée d'une scène à l'autre
            let ancienne = v.pointOfView?.transform
            let scene = construire(c)
            v.scene = scene
            if premiere || ancienne == nil || abs(c.rayon - rayon) > 0.5 { c.rayon = rayon; placerCamera(v, c, lacet: vue.lacet, tangage: vue.tangage) }
            else if let t = ancienne, let nc = c.camera { nc.transform = t; v.pointOfView = nc; v.defaultCameraController.target = c.centre }
        }
        if c.vueN != vue.n { c.vueN = vue.n; placerCamera(v, c, lacet: vue.lacet, tangage: vue.tangage, anime: true) }
        if c.soleil != soleil { c.soleil = soleil; poserSoleil(c) }
    }

    final class Coord {
        var cle = ""; var vueN = -1; var rayon = 0.0
        var soleil = SoleilRendu(hauteur: -99)
        var lumiere: SCNNode?; var ambiante: SCNLight?; var astre: SCNNode?; var course: SCNNode?
        var camera: SCNNode?; var scene: SCNScene?
        var centre = SCNVector3Zero
    }

    // MARK: Scène

    private func versSCN(_ p: SIMD3<Double>) -> SCNVector3 { SCNVector3(p.x, p.z, -p.y) }

    private func construire(_ c: Coord) -> SCNScene {
        let scene = SCNScene()
        c.scene = scene
        // Faces regroupées par matière : une géométrie par matière, faces dessinées des deux côtés
        // Faces regroupées par matière : une géométrie par matière, faces dessinées des deux côtés (tampons partagés, sans recopie)
        final class Groupe { let mat: SCNMaterial; var sommets: [SCNVector3] = []; var normales: [SCNVector3] = []; var uvs: [CGPoint] = []; var indices: [Int32] = []
                             init(_ m: SCNMaterial) { mat = m } }
        var groupes: [String: Groupe] = [:]
        for f in faces where f.pts.count >= 3 {
            let tri = f.pts.count == 4 ? [(0, 1, 2), (0, 2, 3)] : trianguler(f.pts)
            if tri.isEmpty { continue }
            var n = normale(f.pts)
            let cle = f.matiere.isEmpty ? String(format: "c%.0f-%.0f-%.0f", f.couleur.0, f.couleur.1, f.couleur.2) : f.matiere
            let g: Groupe
            if let x = groupes[cle] { g = x } else { g = Groupe(matiere(f)); groupes[cle] = g }
            for cote in 0..<2 {
                let base = Int32(g.sommets.count)
                for (k, p) in f.pts.enumerated() {
                    g.sommets.append(versSCN(p))
                    g.normales.append(SCNVector3(n.x, n.z, -n.y))
                    g.uvs.append(f.uv?[k] ?? uvMonde(p, f.matiere))
                }
                for t in tri { g.indices += cote == 0 ? [base + Int32(t.0), base + Int32(t.1), base + Int32(t.2)] : [base + Int32(t.0), base + Int32(t.2), base + Int32(t.1)] }
                n = -n
            }
        }
        let racine = SCNNode()
        for (_, g) in groupes {
            let geo = SCNGeometry(sources: [SCNGeometrySource(vertices: g.sommets), SCNGeometrySource(normals: g.normales), SCNGeometrySource(textureCoordinates: g.uvs)],
                                  elements: [SCNGeometryElement(indices: g.indices, primitiveType: .triangles)])
            geo.materials = [g.mat]
            let nd = SCNNode(geometry: geo)
            nd.castsShadow = g.mat.name != "photo" && g.mat.name != "herbe" && g.mat.name != "sol"
            racine.addChildNode(nd)
        }
        scene.rootNode.addChildNode(racine)
        // Arêtes : un trait fin gris foncé sur le contour de chaque face bâtie (une seule géométrie de lignes)
        var lignes: [SCNVector3] = []; var li: [Int32] = []
        for f in faces where f.arete && f.pts.count >= 3 {
            let base = Int32(lignes.count)
            lignes += f.pts.map(versSCN)
            for k in 0..<f.pts.count { li += [base + Int32(k), base + Int32((k + 1) % f.pts.count)] }
        }
        if !lignes.isEmpty {
            let g = SCNGeometry(sources: [SCNGeometrySource(vertices: lignes)], elements: [SCNGeometryElement(indices: li, primitiveType: .line)])
            let m = SCNMaterial(); m.diffuse.contents = NSColor(white: 0.25, alpha: 0.7); m.lightingModel = .constant
            g.materials = [m]
            let n = SCNNode(geometry: g); n.castsShadow = false; n.renderingOrder = 10
            scene.rootNode.addChildNode(n)
        }
        // Grand sol d'herbe autour, pour que la scène ne flotte pas
        // Grand sol clair autour (plan de 4 km), pour que la scène ne flotte pas
        let sol = SCNPlane(width: 4000, height: 4000)
        let ms = SCNMaterial(); ms.diffuse.contents = NSColor(red: 0.88, green: 0.89, blue: 0.86, alpha: 1); ms.lightingModel = .lambert; ms.name = "herbe"
        sol.materials = [ms]
        let nsol = SCNNode(geometry: sol); nsol.eulerAngles = SCNVector3(-Double.pi / 2, 0, 0); nsol.position = SCNVector3(0, -0.03, 0); nsol.castsShadow = false
        scene.rootNode.addChildNode(nsol)
        // Lumières : soleil (ombres douces) et lumière du ciel
        let soleilL = SCNLight(); soleilL.type = .directional; soleilL.castsShadow = true
        soleilL.shadowMapSize = CGSize(width: 4096, height: 4096); soleilL.shadowSampleCount = 16; soleilL.shadowRadius = 2.5
        soleilL.shadowMode = .deferred; soleilL.shadowColor = NSColor(white: 0, alpha: 0.32); soleilL.shadowBias = 6
        soleilL.orthographicScale = rayon * 2.6; soleilL.zNear = 1; soleilL.zFar = rayon * 20 + 200
        let nl = SCNNode(); nl.light = soleilL; scene.rootNode.addChildNode(nl); c.lumiere = nl
        let amb = SCNLight(); amb.type = .ambient; let na = SCNNode(); na.light = amb; scene.rootNode.addChildNode(na); c.ambiante = amb
        // Soleil visible et sa course
        let astre = SCNNode(geometry: SCNSphere(radius: rayon * 0.05))
        let ma = SCNMaterial(); ma.emission.contents = NSColor(red: 1, green: 0.85, blue: 0.35, alpha: 1); ma.diffuse.contents = NSColor.black; ma.lightingModel = .constant
        astre.geometry?.materials = [ma]; astre.castsShadow = false
        scene.rootNode.addChildNode(astre); c.astre = astre
        let course = SCNNode(); scene.rootNode.addChildNode(course); c.course = course
        boussole(scene)
        // Caméra
        let cam = SCNCamera(); cam.fieldOfView = 38; cam.zNear = 0.3; cam.zFar = rayon * 40 + 500
        cam.wantsHDR = false
        cam.exposureOffset = 0.15; cam.minimumExposure = -1; cam.maximumExposure = 1; cam.wantsExposureAdaptation = false
        // Occlusion ambiante : les angles et les dessous s'assombrissent doucement (rendu de maquette d'architecte)
        cam.screenSpaceAmbientOcclusionIntensity = 0; cam.screenSpaceAmbientOcclusionRadius = 0.6
        cam.screenSpaceAmbientOcclusionNormalThreshold = 0.3; cam.screenSpaceAmbientOcclusionDepthThreshold = 0.25
        cam.vignettingIntensity = 0.25; cam.vignettingPower = 0.6
        let nc = SCNNode(); nc.camera = cam; scene.rootNode.addChildNode(nc); c.camera = nc
        c.centre = SCNVector3(0, centreZ, 0)
        c.soleil = SoleilRendu(hauteur: -99)
        poserSoleil(c)
        return scene
    }

    /// Image de la maquette rendue hors écran (essai en ligne de commande).
    func image(_ taille: CGSize) -> NSImage? {
        let c = Coord()
        let scene = construire(c)
        guard let nc = c.camera else { return nil }
        let a = vue.lacet * .pi / 180, b = vue.tangage * .pi / 180, d = rayon * 3.4 + 8
        nc.position = versSCN(SIMD3(sin(a) * cos(b) * d, -cos(a) * cos(b) * d, centreZ + sin(b) * d))
        nc.look(at: c.centre, up: SCNVector3(0, 1, 0), localFront: SCNVector3(0, 0, -1))
        let r = SCNRenderer(device: MTLCreateSystemDefaultDevice(), options: nil)
        r.scene = scene; r.pointOfView = nc
        return r.snapshot(atTime: 0, with: taille, antialiasingMode: .multisampling4X)
    }

    private func placerCamera(_ v: SCNView, _ c: Coord, lacet: Double, tangage: Double, anime: Bool = false) {
        guard let nc = c.camera else { return }
        let a = lacet * .pi / 180, b = tangage * .pi / 180, d = rayon * 3.4 + 8
        // Œil : au sud de la scène pour lacet 0, tourné de `lacet` autour de la verticale
        let oeil = SIMD3<Double>(sin(a) * cos(b) * d, -cos(a) * cos(b) * d, centreZ + sin(b) * d)
        SCNTransaction.begin(); SCNTransaction.animationDuration = anime ? 0.6 : 0
        nc.position = versSCN(oeil)
        nc.look(at: c.centre, up: SCNVector3(0, 1, 0), localFront: SCNVector3(0, 0, -1))
        SCNTransaction.commit()
        v.pointOfView = nc
        v.defaultCameraController.target = c.centre
    }

    private func poserSoleil(_ c: Coord) {
        let h = soleil.hauteur * .pi / 180, az = soleil.azimut * .pi / 180
        let dir = SIMD3<Double>(-cos(h) * sin(az), -cos(h) * cos(az), sin(h))   // vers le soleil
        let jour = soleil.hauteur > 0
        let rs = rayon * 1.9
        if let nl = c.lumiere {
            nl.position = versSCN(dir * (rayon * 8))
            nl.look(at: SCNVector3(0, 0, 0), up: SCNVector3(0, 1, 0), localFront: SCNVector3(0, 0, -1))
            let doux = min(1, max(0, soleil.hauteur / 25))
            nl.light?.intensity = jour ? 250 + 650 * doux : 0
            nl.light?.color = NSColor(red: 1, green: 0.80 + 0.17 * doux, blue: 0.62 + 0.33 * doux, alpha: 1)
        }
        c.ambiante?.intensity = jour ? 330 : 160
        c.ambiante?.color = jour ? NSColor(red: 0.80, green: 0.86, blue: 1, alpha: 1) : NSColor(red: 0.35, green: 0.42, blue: 0.65, alpha: 1)
        c.astre?.isHidden = !jour
        c.astre?.position = versSCN(dir * rs + SIMD3(0, 0, 0))
        c.scene?.background.contents = Textures.ciel(hauteur: soleil.hauteur)
        // Course du soleil : petites perles du lever au coucher, heures paires écrites
        c.course?.childNodes.forEach { $0.removeFromParentNode() }
        let perle = SCNSphere(radius: rayon * 0.012)
        let mp = SCNMaterial(); mp.emission.contents = NSColor(red: 0.95, green: 0.6, blue: 0.1, alpha: 1); mp.lightingModel = .constant; perle.materials = [mp]
        for p in soleil.arc {
            let d = SIMD3<Double>(-cos(p.x * .pi / 180) * sin(p.y * .pi / 180), -cos(p.x * .pi / 180) * cos(p.y * .pi / 180), sin(p.x * .pi / 180))
            if d.z < -0.02 { continue }
            let n = SCNNode(geometry: perle); n.position = versSCN(d * rs); n.castsShadow = false; c.course?.addChildNode(n)
        }
        for p in soleil.heures {
            let d = SIMD3<Double>(-cos(p.y * .pi / 180) * sin(p.z * .pi / 180), -cos(p.y * .pi / 180) * cos(p.z * .pi / 180), sin(p.y * .pi / 180))
            let t = SCNText(string: "\(Int(p.x)) h", extrusionDepth: 0); t.font = NSFont.systemFont(ofSize: 1, weight: .semibold); t.flatness = 0.05
            let mt = SCNMaterial(); mt.diffuse.contents = NSColor(red: 0.62, green: 0.42, blue: 0.18, alpha: 0.85); mt.lightingModel = .constant; t.materials = [mt]
            let n = SCNNode(geometry: t); let k = rayon * 0.032
            n.scale = SCNVector3(k, k, k); n.position = versSCN(d * rs + SIMD3(0, 0, rayon * 0.05)); n.castsShadow = false
            n.constraints = [SCNBillboardConstraint()]
            c.course?.addChildNode(n)
        }
    }

    private func boussole(_ scene: SCNScene) {
        let e = rayon / 7.5
        let centre = SIMD3<Double>(rayon * 0.9 + 3 * e, -rayon * 0.7 - 3 * e, 0.05)
        for (l, d, rouge) in [("N", SIMD3<Double>(0, 1.6, 0), false), ("S", SIMD3(0, -1.6, 0), true), ("E", SIMD3(1.6, 0, 0), false), ("O", SIMD3(-1.6, 0, 0), false)] {
            let t = SCNText(string: l, extrusionDepth: 0); t.font = NSFont.systemFont(ofSize: 1, weight: .bold); t.flatness = 0.05
            let m = SCNMaterial(); m.diffuse.contents = rouge ? NSColor.systemRed : NSColor(white: 0.12, alpha: 1); m.lightingModel = .constant; t.materials = [m]
            let n = SCNNode(geometry: t); let k = e * 0.9; n.scale = SCNVector3(k, k, k)
            n.position = versSCN(centre + d * e - SIMD3(0.3 * k, 0.35 * k, 0)); n.eulerAngles = SCNVector3(-Double.pi / 2, 0, 0)
            scene.rootNode.addChildNode(n)
        }
        let croix = SCNBox(width: 2.4 * e, height: 0.01, length: 0.06 * e, chamferRadius: 0)
        let m = SCNMaterial(); m.diffuse.contents = NSColor(white: 0.25, alpha: 0.8); m.lightingModel = .constant; croix.materials = [m]
        for r in [0.0, Double.pi / 2] { let n = SCNNode(geometry: croix); n.position = versSCN(centre); n.eulerAngles = SCNVector3(0, r, 0); scene.rootNode.addChildNode(n) }
    }

    // MARK: Matières

    private func matiere(_ f: FaceRendu) -> SCNMaterial {
        let m = SCNMaterial()
        m.lightingModel = .physicallyBased
        m.name = f.matiere
        let couleur = NSColor(red: f.couleur.0 / 255, green: f.couleur.1 / 255, blue: f.couleur.2 / 255, alpha: 1)
        m.diffuse.contents = couleur; m.roughness.contents = 0.85; m.metalness.contents = 0.0
        func repeter(_ img: NSImage) { m.diffuse.contents = img; m.diffuse.wrapS = .repeat; m.diffuse.wrapT = .repeat }
        switch f.matiere {
        case "panneau": m.diffuse.contents = Textures.panneau; m.roughness.contents = 0.25; m.metalness.contents = 0.2
        case "capteur": m.diffuse.contents = Textures.capteurPlan; m.roughness.contents = 0.18; m.metalness.contents = 0.15
        case "tubes": m.diffuse.contents = Textures.capteurTubes; m.roughness.contents = 0.2; m.metalness.contents = 0.2
        case "photo": m.diffuse.contents = photo.map(Textures.fondu) ?? couleur; m.lightingModel = .lambert; m.transparencyMode = .aOne; m.writesToDepthBuffer = false
        case "tuiles": repeter(Textures.tuiles); m.roughness.contents = 0.7
        case "mur": m.diffuse.contents = NSColor(red: 0.95, green: 0.93, blue: 0.89, alpha: 1); m.roughness.contents = 0.9; m.lightingModel = .lambert
        case "cadre": m.diffuse.contents = NSColor(red: 0.78, green: 0.80, blue: 0.83, alpha: 1); m.roughness.contents = 0.35; m.metalness.contents = 0.9
        case "terrasse": repeter(Textures.gravier)
        case "enrobe": repeter(Textures.enrobe); m.roughness.contents = 0.95
        case "herbe", "sol": m.diffuse.contents = NSColor(red: 0.80, green: 0.84, blue: 0.76, alpha: 1); m.lightingModel = .lambert
        case "vitre": m.diffuse.contents = NSColor(red: 0.30, green: 0.42, blue: 0.52, alpha: 1); m.roughness.contents = 0.08; m.metalness.contents = 0.4
        case "carrosserie": m.roughness.contents = 0.22; m.metalness.contents = 0.55
        case "acier": m.roughness.contents = 0.4; m.metalness.contents = 0.8
        case "maquette": m.diffuse.contents = NSColor(red: 0.84, green: 0.85, blue: 0.86, alpha: 1); m.roughness.contents = 0.95; m.lightingModel = .lambert
        case "obstacle": m.diffuse.contents = NSColor(red: 0.78, green: 0.76, blue: 0.73, alpha: 1); m.lightingModel = .lambert
        case "arbre": m.roughness.contents = 0.95
        case "pneu": m.roughness.contents = 0.9
        default: break
        }
        return m
    }

    /// Coordonnées de texture prises au sol ou sur le mur (motif répété au mètre).
    private func uvMonde(_ p: SIMD3<Double>, _ matiere: String) -> CGPoint {
        switch matiere {
        case "mur": return CGPoint(x: (p.x + p.y) / 3, y: -p.z / 3)
        case "tuiles": return CGPoint(x: p.x / 2, y: (p.y + p.z) / 2)
        default: return CGPoint(x: p.x / 4, y: p.y / 4)
        }
    }

    // MARK: Géométrie

    private func normale(_ p: [SIMD3<Double>]) -> SIMD3<Double> {
        var n = SIMD3<Double>(0, 0, 0)
        for i in 0..<p.count { let a = p[i], b = p[(i + 1) % p.count]; n += SIMD3((a.y - b.y) * (a.z + b.z), (a.z - b.z) * (a.x + b.x), (a.x - b.x) * (a.y + b.y)) }
        let l = (n * n).sum().squareRoot()
        return l > 0 ? n / l : SIMD3(0, 0, 1)
    }

    /// Triangulation par oreilles (polygones concaves des bâtiments réels compris), dans le plan dominant de la face.
    private func trianguler(_ p: [SIMD3<Double>]) -> [(Int, Int, Int)] {
        if p.count == 3 { return [(0, 1, 2)] }
        let n = normale(p)
        let ax = abs(n.x), ay = abs(n.y), az = abs(n.z)
        let q: [CGPoint] = p.map { az >= ax && az >= ay ? CGPoint(x: $0.x, y: $0.y) : ax >= ay ? CGPoint(x: $0.y, y: $0.z) : CGPoint(x: $0.x, y: $0.z) }
        var aire = 0.0
        for i in 0..<q.count { let a = q[i], b = q[(i + 1) % q.count]; aire += a.x * b.y - b.x * a.y }
        var idx = Array(0..<q.count); if aire < 0 { idx.reverse() }
        var res: [(Int, Int, Int)] = []
        func croix(_ a: CGPoint, _ b: CGPoint, _ c: CGPoint) -> Double { (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) }
        var garde = 0
        while idx.count > 3 && garde < 2000 {
            garde += 1
            var coupe = false
            for i in 0..<idx.count {
                let i0 = idx[(i + idx.count - 1) % idx.count], i1 = idx[i], i2 = idx[(i + 1) % idx.count]
                let a = q[i0], b = q[i1], c = q[i2]
                if croix(a, b, c) <= 1e-12 { continue }
                let dedans = idx.contains { j in
                    j != i0 && j != i1 && j != i2 && croix(a, b, q[j]) > 0 && croix(b, c, q[j]) > 0 && croix(c, a, q[j]) > 0
                }
                if dedans { continue }
                res.append((i0, i1, i2)); idx.remove(at: i); coupe = true; break
            }
            if !coupe { break }
        }
        if idx.count == 3 { res.append((idx[0], idx[1], idx[2])) }
        if res.isEmpty { for i in 1..<(p.count - 1) { res.append((0, i, i + 1)) } }
        return res
    }
}

// MARK: Textures dessinées (aucune image externe)

enum Textures {
    private static func image(_ w: Int, _ h: Int, _ dessin: @escaping (CGContext, CGRect) -> Void) -> NSImage {
        NSImage(size: NSSize(width: w, height: h), flipped: false) { r in
            if let c = NSGraphicsContext.current?.cgContext { dessin(c, r) }
            return true
        }
    }
    private static func cg(_ r: Double, _ g: Double, _ b: Double, _ a: Double = 1) -> CGColor { CGColor(red: r, green: g, blue: b, alpha: a) }

    /// Panneau photovoltaïque : cadre alu, 6 × 10 cellules bleu nuit, fins filets.
    static let panneau = image(256, 420) { c, r in
        c.setFillColor(cg(0.80, 0.82, 0.85)); c.fill(r)
        let i = r.insetBy(dx: 7, dy: 7)
        c.setFillColor(cg(0.06, 0.10, 0.22)); c.fill(i)
        let cw = i.width / 6, ch = i.height / 10
        for x in 0..<6 { for y in 0..<10 {
            let cell = CGRect(x: i.minX + Double(x) * cw + 1.2, y: i.minY + Double(y) * ch + 1.2, width: cw - 2.4, height: ch - 2.4)
            let g = 0.13 + 0.03 * Double((x + y) % 2)
            c.setFillColor(cg(0.07, g, 0.36)); c.fill(cell)
            c.setStrokeColor(cg(0.55, 0.62, 0.75, 0.35)); c.setLineWidth(0.6)
            for k in 1..<3 { let yy = cell.minY + cell.height * Double(k) / 3; c.move(to: CGPoint(x: cell.minX, y: yy)); c.addLine(to: CGPoint(x: cell.maxX, y: yy)) }
            c.strokePath()
        } }
    }
    /// Capteur plan vitré : cadre alu, absorbeur noir bleuté, fines lignes verticales (tubes de l'absorbeur).
    static let capteurPlan = image(256, 440) { c, r in
        c.setFillColor(cg(0.72, 0.74, 0.77)); c.fill(r)
        let i = r.insetBy(dx: 10, dy: 10)
        c.setFillColor(cg(0.05, 0.07, 0.12)); c.fill(i)
        c.setStrokeColor(cg(0.25, 0.30, 0.40, 0.8)); c.setLineWidth(1.4)
        for k in 1..<12 { let x = i.minX + i.width * Double(k) / 12; c.move(to: CGPoint(x: x, y: i.minY + 6)); c.addLine(to: CGPoint(x: x, y: i.maxY - 6)) }
        c.strokePath()
        c.setStrokeColor(cg(0.45, 0.48, 0.52)); c.setLineWidth(4)
        c.move(to: CGPoint(x: i.minX, y: i.maxY - 8)); c.addLine(to: CGPoint(x: i.maxX, y: i.maxY - 8)); c.strokePath()
        c.setFillColor(cg(1, 1, 1, 0.07)); c.fill(CGRect(x: i.minX, y: i.midY, width: i.width, height: i.height / 2))
    }
    /// Capteur à tubes sous vide : rangée de tubes de verre sombres sur fond clair, collecteur en haut.
    static let capteurTubes = image(256, 440) { c, r in
        c.setFillColor(cg(0.86, 0.87, 0.88)); c.fill(r)
        let n = 14, w = r.width / Double(n)
        for k in 0..<n {
            let t = CGRect(x: Double(k) * w + w * 0.14, y: 8, width: w * 0.72, height: r.height - 40)
            c.setFillColor(cg(0.10, 0.12, 0.18)); c.fill(t)
            c.setFillColor(cg(0.55, 0.62, 0.72, 0.6)); c.fill(CGRect(x: t.minX + t.width * 0.18, y: t.minY, width: t.width * 0.16, height: t.height))
        }
        c.setFillColor(cg(0.62, 0.64, 0.67)); c.fill(CGRect(x: 0, y: r.height - 32, width: r.width, height: 32))
    }
    static let tuiles = image(128, 128) { c, r in
        c.setFillColor(cg(0.60, 0.36, 0.29)); c.fill(r)
        for y in 0..<4 { for x in 0..<4 {
            let dx = y % 2 == 0 ? 0.0 : 16
            let t = CGRect(x: Double(x) * 32 + dx, y: Double(y) * 32, width: 30, height: 30)
            c.setFillColor(cg(0.64 + 0.03 * Double((x * 3 + y) % 3), 0.39, 0.31)); c.fillEllipse(in: t.insetBy(dx: 1, dy: -6))
            c.setFillColor(cg(0.40, 0.18, 0.12, 0.35)); c.fill(CGRect(x: t.minX, y: t.minY, width: t.width, height: 3))
        } }
    }
    static let enduit = image(64, 64) { c, r in
        c.setFillColor(cg(0.93, 0.89, 0.82)); c.fill(r)
        for k in 0..<120 { let x = Double((k * 37) % 64), y = Double((k * 53) % 64); c.setFillColor(cg(0.85, 0.80, 0.72, 0.35)); c.fill(CGRect(x: x, y: y, width: 1.5, height: 1.5)) }
    }
    static let gravier = image(64, 64) { c, r in
        c.setFillColor(cg(0.66, 0.66, 0.63)); c.fill(r)
        for k in 0..<200 { let x = Double((k * 29) % 64), y = Double((k * 47) % 64); c.setFillColor(cg(0.5 + 0.004 * Double(k % 50), 0.5, 0.48, 0.6)); c.fillEllipse(in: CGRect(x: x, y: y, width: 2, height: 2)) }
    }
    static let enrobe = image(64, 64) { c, r in
        c.setFillColor(cg(0.30, 0.31, 0.33)); c.fill(r)
        for k in 0..<260 { let x = Double((k * 31) % 64), y = Double((k * 43) % 64); c.setFillColor(cg(0.42, 0.42, 0.44, 0.5)); c.fill(CGRect(x: x, y: y, width: 1, height: 1)) }
    }
    static let herbe = image(64, 64) { c, r in
        c.setFillColor(cg(0.44, 0.60, 0.32)); c.fill(r)
        for k in 0..<300 { let x = Double((k * 23) % 64), y = Double((k * 41) % 64); let g = 0.52 + 0.002 * Double(k % 60); c.setFillColor(cg(0.36, g, 0.27, 0.7)); c.fill(CGRect(x: x, y: y, width: 1, height: 2)) }
    }
    /// Photo du sol dont les bords se fondent dans le sol clair (pas de carré qui flotte).
    static func fondu(_ img: NSImage) -> NSImage {
        let n = 1024.0
        return NSImage(size: NSSize(width: n, height: n), flipped: false) { r in
            guard let c = NSGraphicsContext.current?.cgContext else { return false }
            img.draw(in: r)
            c.setBlendMode(.destinationIn)
            let g = CGGradient(colorsSpace: CGColorSpaceCreateDeviceRGB(), colors: [CGColor(gray: 0, alpha: 1), CGColor(gray: 0, alpha: 1), CGColor(gray: 0, alpha: 0)] as CFArray, locations: [0, 0.62, 1])!
            c.drawRadialGradient(g, startCenter: CGPoint(x: n / 2, y: n / 2), startRadius: 0, endCenter: CGPoint(x: n / 2, y: n / 2), endRadius: n / 2, options: [.drawsAfterEndLocation])
            return true
        }
    }

    /// Ciel en dégradé selon la hauteur du soleil.
    static func ciel(hauteur h: Double) -> NSImage {
        image(4, 256) { c, r in
            let haut: CGColor, bas: CGColor
            if h <= 0 { haut = cg(0.05, 0.08, 0.20); bas = cg(0.20, 0.25, 0.40) }
            else if h < 10 { haut = cg(0.35, 0.52, 0.80); bas = cg(0.99, 0.74, 0.52) }
            else { haut = cg(0.30, 0.56, 0.90); bas = cg(0.84, 0.92, 0.99) }
            let g = CGGradient(colorsSpace: CGColorSpaceCreateDeviceRGB(), colors: [bas, haut] as CFArray, locations: [0, 1])!
            c.drawLinearGradient(g, start: CGPoint(x: 0, y: 0), end: CGPoint(x: 0, y: r.height), options: [])
        }
    }
}
