import SwiftUI
import AppKit

// Carte de l'ensoleillement pour le calculateur photovoltaïque (travail d'Ethan, d'abord sous Windows) : départements de
// France et pays d'Europe colorés selon l'irradiation reçue par les panneaux ; un clic choisit le lieu du calcul (champ « dep »).
// Les valeurs viennent du cœur (CarteSolaire, PVGIS) : rien n'est calculé ici, et rien ne passe par internet.

struct CarteZone: Identifiable { let id: String; let nom: String; let h: Double; let calculable: Bool; let contours: [[CGPoint]]; let lon, lat: Double; let pays: Bool }

struct CarteSolaireView: View {
    @Binding var values: [String: Value]
    @State private var zones: [CarteZone] = []
    @State private var cadre: (Double, Double, Double, Double) = (-11, 30, 35, 61)
    @State private var survol: String?
    @State private var zoomFrance = true

    private var choix: String { if case .text(let s) = values["dep"] ?? .text("") { return s }; return "" }
    private var orient: String { if case .text(let s) = values["orient"] ?? .text("s") { return s }; return "s" }
    private var tilt: Double { if case .number(let d) = values["tilt"] ?? values["pente"] ?? .number(30) { return d }; return 30 }

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            HStack {
                Text("Carte de l'ensoleillement").font(.callout.weight(.semibold))
                Spacer()
                Picker("", selection: $zoomFrance) { Text("France").tag(true); Text("Europe").tag(false) }.pickerStyle(.segmented).labelsHidden().frame(width: 160)
            }
            GeometryReader { geo in
                let vue = vueCadre
                let kx = cos((vue.2 + vue.3) / 2 * .pi / 180)
                let sx = geo.size.width / ((vue.1 - vue.0) * kx), sy = geo.size.height / (vue.3 - vue.2), s = min(sx, sy)
                let proj: (Double, Double) -> CGPoint = { lon, lat in CGPoint(x: (lon - vue.0) * kx * s, y: (vue.3 - lat) * s) }
                let (hMin, hMax) = bornes
                Canvas { ctx, _ in
                    for z in zones {
                        var p = Path()
                        for c in z.contours where c.count > 2 { p.move(to: proj(c[0].x, c[0].y)); c.dropFirst().forEach { p.addLine(to: proj($0.x, $0.y)) }; p.closeSubpath() }
                        let couleur: Color = z.calculable ? teinte((z.h - hMin) / max(1, hMax - hMin)) : Color(white: 0.92)
                        ctx.fill(p, with: .color(z.id == choix ? Color(red: 0.69, green: 0.48, blue: 0.29) : (z.id == survol ? couleur.opacity(0.75) : couleur)))
                        ctx.stroke(p, with: .color(.white), lineWidth: z.pays ? 0.8 : 0.4)
                    }
                }
                .contentShape(Rectangle())
                .onContinuousHover { phase in
                    if case .active(let pt) = phase { survol = zoneEn(pt, s: s, kx: kx, vue: vue)?.id } else { survol = nil }
                }
                .gesture(SpatialTapGesture().onEnded { e in
                    if let z = zoneEn(e.location, s: s, kx: kx, vue: vue), z.calculable { values["dep"] = .text(z.id); values["region"] = .text("") }
                })
            }
            .aspectRatio(zoomFrance ? 1.05 : 1.25, contentMode: .fit)
            .background(Color(red: 0.93, green: 0.96, blue: 0.99), in: RoundedRectangle(cornerRadius: 8))
            .clipShape(RoundedRectangle(cornerRadius: 8))
            let z = zones.first { $0.id == (survol ?? choix) }
            Text(z.map { "\($0.nom) : \(Fmt.n($0.h, 0)) kWh/m²/an sur les panneaux (orientation et inclinaison choisies)\($0.id == choix ? " — choisi pour le calcul" : " — cliquer pour le choisir")" }
                 ?? "Cliquer sur un département ou un pays pour le choisir. Couleurs : plus c'est chaud, plus il y a de soleil.")
                .font(.caption).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
        }
        .onAppear(perform: charger)
        .onChange(of: orient) { charger() }
        .onChange(of: tilt) { charger() }
    }

    private var vueCadre: (Double, Double, Double, Double) { zoomFrance ? (-5.5, 10.0, 41.2, 51.4) : cadre }
    private var bornes: (Double, Double) {
        let hs = zones.filter { $0.calculable && (!zoomFrance || !$0.pays) }.map(\.h)
        return (hs.min() ?? 900, hs.max() ?? 1600)
    }
    private func teinte(_ t: Double) -> Color {
        let u = min(1, max(0, t))
        return Color(red: 0.98, green: 0.92 - 0.55 * u, blue: 0.55 - 0.45 * u)
    }

    private func zoneEn(_ pt: CGPoint, s: Double, kx: Double, vue: (Double, Double, Double, Double)) -> CarteZone? {
        let lon = pt.x / s / kx + vue.0, lat = vue.3 - pt.y / s
        func dedans(_ c: [CGPoint]) -> Bool {
            var d = false; var j = c.count - 1
            for i in 0..<c.count { if (c[i].y > lat) != (c[j].y > lat) && lon < (c[j].x - c[i].x) * (lat - c[i].y) / (c[j].y - c[i].y) + c[i].x { d.toggle() }; j = i }
            return d
        }
        // Les départements d'abord (ils sont dans la France, dessinée aussi comme pays)
        return zones.filter { !$0.pays }.first { $0.contours.contains(where: dedans) } ?? zones.filter(\.pays).first { $0.contours.contains(where: dedans) }
    }

    private func charger() {
        let r = CoreBridge.call(["op": "solaire.carte", "orient": orient, "tilt": tilt]) ?? [:]
        func cont(_ o: Any?) -> [[CGPoint]] { (o as? [[[Double]]] ?? []).map { $0.compactMap { $0.count == 2 ? CGPoint(x: $0[0], y: $0[1]) : nil } } }
        if let c = r["cadre"] as? [Double], c.count == 4 { cadre = (c[0], c[1], c[2], c[3]) }
        let pays = (r["pays"] as? [[String: Any]] ?? []).map { p in
            CarteZone(id: p["choix"] as? String ?? "", nom: p["nom"] as? String ?? "", h: p["h"] as? Double ?? 0, calculable: p["calculable"] as? Bool ?? false,
                      contours: cont(p["contours"]), lon: p["lon"] as? Double ?? 0, lat: p["lat"] as? Double ?? 0, pays: true)
        }
        let deps = (r["departements"] as? [[String: Any]] ?? []).map { d in
            CarteZone(id: d["code"] as? String ?? "", nom: "\(d["code"] as? String ?? "") - \(d["nom"] as? String ?? "")", h: d["h"] as? Double ?? 0, calculable: (d["h"] as? Double ?? 0) > 0,
                      contours: cont(d["contours"]), lon: d["lon"] as? Double ?? 0, lat: d["lat"] as? Double ?? 0, pays: false)
        }
        zones = pays + deps
    }
}
