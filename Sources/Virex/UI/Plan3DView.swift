import SwiftUI
import MapKit

// Plan en 3D du lieu (Apple Plans) : photo satellite avec le relief et les bâtiments en volume, vue penchée que l'on peut
// tourner. On y pose l'épingle du projet, l'emprise du bâtiment trouvé à l'adresse, et l'ombrière (rangées de panneaux)
// à l'échelle. Il faut internet (comme le fond satellite) ; sans connexion, la carte de l'ensoleillement reste disponible.

struct Plan3DView: View {
    @Binding var values: [String: Value]
    var adresse: AdresseChoisie?
    var parking: Binding<CGPoint?>?
    /// Ombrière : places par rangée, rangées, console (m) ; nil hors ombrière.
    var ombriere: (places: Int, rangees: Int, lc: Double)?
    var orientation: String = "s"
    /// Lieu choisi sur la carte de l'ensoleillement (département) quand il n'y a pas d'adresse.
    var lieuDepartement: CLLocationCoordinate2D?
    /// Changer de bâtiment d'un clic (adresse mal placée par le service postal) : point cliqué.
    var choisirBatiment: ((CLLocationCoordinate2D) -> Bool)?
    @State private var aide = ""

    @State private var position: MapCameraPosition = .automatic
    @State private var cap = 0.0   // nord en haut, comme la maquette
    @State private var vueDessus = false

    private var point: CLLocationCoordinate2D? {
        if let p = parking?.wrappedValue { return CLLocationCoordinate2D(latitude: p.y, longitude: p.x) }
        if let a = adresse { return CLLocationCoordinate2D(latitude: a.lat, longitude: a.lon) }
        return nil
    }

    /// Point à `x` m vers l'est et `y` m vers le nord d'un point donné.
    private func decale(_ c: CLLocationCoordinate2D, _ x: Double, _ y: Double) -> CLLocationCoordinate2D {
        CLLocationCoordinate2D(latitude: c.latitude + y / 110_574, longitude: c.longitude + x / (111_320 * cos(c.latitude * .pi / 180)))
    }

    /// Rangées de l'ombrière (une par rangée de places), tournées selon l'orientation, centrées sur l'épingle.
    private func rangees(_ c: CLLocationCoordinate2D) -> [[CLLocationCoordinate2D]] {
        guard let o = ombriere else { return [] }
        let L = Double(max(1, o.places)) * 2.5, D = max(0.5, o.lc), allee = 6.0, files = max(1, o.rangees)
        let profondeur = Double(files) * D + Double(files - 1) * allee
        let rot = (orientation == "seso" ? 45.0 : orientation == "eo" ? 90 : 0) * .pi / 180
        func R(_ x: Double, _ y: Double) -> CLLocationCoordinate2D { decale(c, x * cos(rot) - y * sin(rot), x * sin(rot) + y * cos(rot)) }
        return (0..<files).map { f in
            let yA = -profondeur / 2 + Double(f) * (D + allee)
            return [R(-L / 2, yA), R(L / 2, yA), R(L / 2, yA + D), R(-L / 2, yA + D)]
        }
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            MapReader { proxy in
                Map(position: $position, interactionModes: .all) {
                    if let c = point {
                        Marker(adresse?.libelle ?? "Projet", systemImage: ombriere != nil ? "car.fill" : "house.fill", coordinate: c).tint(Theme.accent)
                        if let b = adresse?.batiment, ombriere == nil, let a = adresse {
                            let base = CLLocationCoordinate2D(latitude: a.lat, longitude: a.lon)
                            MapPolygon(coordinates: b.emprise.map { decale(base, $0.x, $0.y) })
                                .foregroundStyle(Theme.accent.opacity(0.45)).stroke(Theme.accent, lineWidth: 2)
                                .mapOverlayLevel(level: .aboveLabels)
                        }
                        ForEach(Array(rangees(c).enumerated()), id: \.offset) { _, r in
                            MapPolygon(coordinates: r).foregroundStyle(Color(red: 0.13, green: 0.22, blue: 0.48).opacity(0.8)).stroke(.white, lineWidth: 1)
                                .mapOverlayLevel(level: .aboveLabels)
                        }
                    }
                }
                .mapStyle(.hybrid(elevation: .realistic, pointsOfInterest: .excludingAll))
                .mapControls { MapCompass(); MapPitchToggle(); MapZoomStepper(); MapScaleView() }
                .onTapGesture { pt in
                    guard let c = proxy.convert(pt, from: .local) else { return }
                    // Bâtiment : un clic sur un autre bâtiment le prend pour le projet
                    if parking == nil, let choisirBatiment {
                        aide = choisirBatiment(c) ? "Bâtiment changé : la maquette se refait." : "Aucun bâtiment de l'IGN à cet endroit."
                        return
                    }
                    // Ombrière : un clic sur le plan pose l'épingle du parking et choisit son département
                    guard let parking else { return }
                    parking.wrappedValue = CGPoint(x: c.longitude, y: c.latitude)
                    let r = CoreBridge.call(["op": "solaire.lieu", "lon": c.longitude, "lat": c.latitude]) ?? [:]
                    if let d = r["dep"] as? String, !d.isEmpty { values["dep"] = .text(d); values["region"] = .text("") }
                }
            }
            .frame(height: 380)
            .clipShape(RoundedRectangle(cornerRadius: 12, style: .continuous))
            .overlay(alignment: .bottomLeading) {
                if point != nil && parking == nil && choisirBatiment != nil {
                    Label(aide.isEmpty ? "Pas le bon bâtiment ? Clique sur le bon." : aide, systemImage: "hand.point.up.left")
                        .font(.caption.weight(.medium)).padding(.horizontal, 10).padding(.vertical, 5)
                        .background(.ultraThinMaterial, in: Capsule()).padding(10)
                }
            }
            .overlay(alignment: .topLeading) {
                if point == nil {
                    Label(ombriere != nil ? "Clique sur le plan à l'endroit du parking, ou tape son adresse" : "Tape l'adresse du projet pour voir le bâtiment en 3D", systemImage: "hand.tap")
                        .font(.callout.weight(.medium)).padding(.horizontal, 10).padding(.vertical, 6)
                        .background(.ultraThinMaterial, in: Capsule()).padding(10)
                }
            }
            HStack(spacing: 8) {
                Picker("", selection: $vueDessus) { Label("Vue 3D", systemImage: "view.3d").tag(false); Label("Vue de dessus", systemImage: "map").tag(true) }
                    .pickerStyle(.segmented).labelsHidden().frame(width: 230)
                Button { cap -= 45; cadrer() } label: { Image(systemName: "rotate.left") }.help("Tourner à gauche")
                Button { cap += 45; cadrer() } label: { Image(systemName: "rotate.right") }.help("Tourner à droite")
                Button { cadrer() } label: { Label("Recentrer", systemImage: "scope") }
                Spacer()
            }
            Text("Plan Apple : relief et bâtiments en volume. Glisser pour se déplacer, ⌥ + glisser pour tourner et pencher. Internet nécessaire.")
                .font(.caption).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
        }
        .onAppear(perform: cadrer)
        .onChange(of: vueDessus) { cadrer() }
        .onChange(of: point?.latitude) { cadrer() }
        .onChange(of: point?.longitude) { cadrer() }
    }

    private func cadrer() {
        let distance: Double
        let centre: CLLocationCoordinate2D
        if let c = point {
            centre = c
            var taille = 20.0
            if let o = ombriere { taille = Double(o.places) * 2.5 + Double(o.rangees) * 11 }
            else if let b = adresse?.batiment { taille = b.surface.squareRoot() }
            distance = max(220, taille * 6)
        } else if let d = lieuDepartement { centre = d; distance = 90_000 }
        else { centre = CLLocationCoordinate2D(latitude: 46.6, longitude: 2.4); distance = 1_600_000 }
        withAnimation(.easeInOut(duration: 0.8)) {
            position = .camera(MapCamera(centerCoordinate: centre, distance: distance, heading: cap, pitch: vueDessus || point == nil ? 0 : 62))
        }
    }
}

/// Vue réelle de la maquette : le plan Apple en 3D du lieu (relief, bâtiments en volume), avec les panneaux ou capteurs
/// du calcul posés à leur place (contours tracés sur le plan) et l'emprise du bâtiment. Internet nécessaire.
struct PlanReel3D: View {
    /// Contours des modules (panneaux, capteurs) et de l'emprise, en degrés.
    let modules: [[CLLocationCoordinate2D]]
    let emprise: [CLLocationCoordinate2D]?
    let centre: CLLocationCoordinate2D
    let taille: Double
    let libelle: String
    var couleurModule = Color(red: 0.10, green: 0.18, blue: 0.45)
    /// Cap de la caméra (°) et vue de dessus, pilotés par la page.
    var cap: Double = -35
    var dessus = false
    @State private var position: MapCameraPosition = .automatic
    /// Vue de dessus à plat : les panneaux se voient sur le toit (en relief 3D, Apple pose les tracés au sol, sous les bâtiments).
    @State private var aPlat = true

    var body: some View {
        Map(position: $position, interactionModes: .all) {
            if let e = emprise, e.count > 2 {
                MapPolygon(coordinates: e).foregroundStyle(Theme.accent.opacity(0.18)).stroke(Theme.accent, lineWidth: 2).mapOverlayLevel(level: .aboveLabels)
            }
            ForEach(Array(modules.enumerated()), id: \.offset) { _, m in
                MapPolygon(coordinates: m).foregroundStyle(couleurModule.opacity(0.92)).stroke(.white.opacity(0.85), lineWidth: 0.6).mapOverlayLevel(level: .aboveLabels)
            }
            Marker(libelle, systemImage: "sun.max.fill", coordinate: centre).tint(Theme.accent)
        }
        .mapStyle(aPlat ? .imagery(elevation: .flat) : .hybrid(elevation: .realistic, pointsOfInterest: .excludingAll))
        .mapControls { MapCompass(); MapZoomStepper() }
        .overlay(alignment: .topLeading) {
            Picker("", selection: $aPlat) {
                Label("Panneaux sur le toit", systemImage: "square.grid.3x3.square").tag(true)
                Label("Relief 3D", systemImage: "building.2").tag(false)
            }
            .pickerStyle(.segmented).labelsHidden().frame(width: 280).controlSize(.small)
            .padding(6).background(.regularMaterial, in: RoundedRectangle(cornerRadius: 9, style: .continuous)).padding(8)
        }
        .onAppear(perform: cadrer)
        .onChange(of: aPlat) { cadrer() }
        .onChange(of: cap) { cadrer() }
        .onChange(of: dessus) { cadrer() }
        .onChange(of: centre.latitude) { cadrer() }
        .onChange(of: centre.longitude) { cadrer() }
    }

    private func cadrer() {
        withAnimation(.easeInOut(duration: 0.7)) {
            position = .camera(MapCamera(centerCoordinate: centre, distance: aPlat ? max(60, taille * 2.6) : max(120, taille * 4.5), heading: aPlat ? 0 : cap, pitch: aPlat || dessus ? 0 : 55))
        }
    }
}
