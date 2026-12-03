import SwiftUI
import AppKit
import PDFKit
import UniformTypeIdentifiers

// MARK: - Page d'un calculateur

struct CalculatorView: View {
    @EnvironmentObject var store: Store
    let calculator: any Calculator
    let saved: SavedCalc?
    let projectID: UUID?
    /// Affaire où le calcul a été enregistré pendant cette ouverture (V-11) ; sinon celle d'où il vient.
    @State private var affaireEnregistree: UUID?
    private var affaireCourante: UUID? { CalculatorView.affaireCourante(origine: projectID, enregistree: affaireEnregistree) }
    /// Règle V-11 : l'affaire où le calcul vient d'être enregistré l'emporte sur celle d'où il a été ouvert (aucune depuis l'accueil).
    static func affaireCourante(origine: UUID?, enregistree: UUID?) -> UUID? { enregistree ?? origine }

    @State private var values: [String: Value] = [:]
    @State private var objet = ""
    @State private var indice = "A"
    @State private var comment = ""
    @State private var showNote = false
    @State private var showSave = false
    @State private var savedID: UUID?
    @State private var collapsed: Set<String> = []
    @State private var loaded = false

    /// Photovoltaïque et ombrière de parking : carte de l'ensoleillement et encadré prix et matériel.
    private var estPV: Bool { calculator.id == "ecl.photovoltaique" || calculator.id == "ab.ombriere-pv" }
    private var estOmbriere: Bool { calculator.id == "ab.ombriere-pv" }
    /// Solaire thermique (chauffe-eau solaire, simulation) : plan 3D du lieu et maquette avec les capteurs.
    private var estThermique: Bool { calculator.id == "sol.cesi" || calculator.id == "sol.simulation" }

    /// Page du photovoltaïque, de l'ombrière et du solaire thermique, disposée comme sous Windows (travail d'Ethan) :
    /// en haut, la carte (3/5 de la largeur) et la maquette 3D avec le prix (2/5) ; en dessous, la saisie (2/5) et les résultats (3/5).
    /// Toute la page défile.
    @ViewBuilder private func pageSolaire(_ inp: Inputs, _ result: CalcResult) -> some View {
        GeometryReader { geo in
            let w = max(900, geo.size.width) - 56, ecart = 20.0
            ScrollView {
                VStack(alignment: .leading, spacing: 20) {
                    HStack(alignment: .top, spacing: ecart) {
                        Group {
                            if estThermique {
                                CarteSolaireView(values: $values, adresse: $adresse, thermique: true)
                            } else {
                                CarteSolaireView(values: $values, parking: estOmbriere ? $lieuParking : nil, adresse: $adresse,
                                                 ombriere: estOmbriere ? (Int(values["places"]?.number ?? 20), Int(values["rangees"]?.number ?? 1), values["lc"]?.number ?? 5) : nil)
                            }
                        }
                        .frame(width: (w - ecart) * 0.6)
                        VStack(alignment: .leading, spacing: 14) {
                            if estThermique {
                                Installation3DView(p: parametres3D(result), appliquerPan: { pente, azimut, _ in
                                    values["pente"] = .number((pente / 5).rounded() * 5); values["azimut"] = .number(min(90, (abs(azimut) / 5).rounded() * 5))
                                })
                            } else {
                                Installation3DView(p: parametres3D(result), orientationDuToit: { o in values["orient"] = .text(o) }, appliquerPan: estOmbriere ? nil : { pente, _, o in
                                    values["tilt"] = .number((pente / 5).rounded() * 5); values["orient"] = .text(o)
                                }, limiter: estOmbriere ? nil : { n in
                                    // Toit plein : puissance visée ramenée à ce qui tient (arrondie vers le bas au centième de kWc)
                                    values["pvise"] = .number((Double(n) * (values["pu"]?.number ?? 425) / 10).rounded(.down) / 100)
                                })
                                TarifsPVCard(result: result, puissance: values["pu"]?.number ?? 0)
                            }
                        }
                        .frame(width: (w - ecart) * 0.4)
                    }
                    HStack(alignment: .top, spacing: ecart) {
                        InputColumn(calculator: calculator, inputs: inp, values: $values, collapsed: $collapsed, affaire: store.project(affaireCourante)?.name)
                            .frame(width: (w - ecart) * 0.4)
                        ResultColumn(calculator: calculator, result: result)
                            .frame(width: (w - ecart) * 0.6, alignment: .leading)
                    }
                }
                .padding(.horizontal, 28).padding(.vertical, 20)
            }
        }
    }
    @State private var lieuParking: CGPoint?
    @State private var adresse: AdresseChoisie?

    /// Ce que la vue 3D dessine : panneaux du calcul (cœur), orientation, inclinaison, lieu choisi sur la carte.
    private func parametres3D(_ r: CalcResult) -> Parametres3D {
        func nombre(_ label: String) -> Int { Int(r.keyResults.first { $0.label == label }?.value.filter(\.isNumber) ?? "") ?? 0 }
        func num(_ id: String, _ d: Double) -> Double { values[id]?.number ?? calculator.defaults[id]?.number ?? d }
        func txt(_ id: String) -> String { if case .text(let t) = values[id] ?? calculator.defaults[id] ?? .text("") { return t }; return "" }
        var p = Parametres3D()
        if estThermique {
            // Nombre et type de capteurs : cœur (surface saisie / surface d'un capteur du type choisi)
            var q: [String: Any] = ["op": "solaire.thermique", "surface": num("surface", 4.6), "capteur": txt("capteur"), "site": txt("site")]
            if let a = adresse { q["lon"] = a.lon; q["lat"] = a.lat }
            let r = CoreBridge.call(q) ?? [:]
            p.module = r["tubes"] as? Bool == true ? "tubes" : "capteur"
            p.panneaux = (r["nombre"] as? NSNumber)?.intValue ?? 2
            p.surfacePanneau = r["surfaceUnitaire"] as? Double ?? 2.3
            p.inclinaison = num("pente", 45); p.azimut = num("azimut", 0)
            p.adresse = adresse
            p.latitude = adresse?.lat ?? r["latSite"] as? Double ?? 46.5
            p.lieu = adresse == nil ? (r["nomSite"] as? String ?? "") : ""
            return p
        }
        p.parking = estOmbriere
        p.orientation = txt("orient").isEmpty ? "s" : txt("orient")
        p.inclinaison = estOmbriere ? num("pente", 7) : num("tilt", 30)
        p.panneaux = nombre("Nombre de panneaux")
        p.surfacePanneau = num("su", 1.95)
        let lieu = CoreBridge.call(["op": "solaire.carte", "orient": p.orientation, "tilt": p.inclinaison]).flatMap { r -> (String, Double)? in
            let code = txt("dep")
            guard let d = (r["departements"] as? [[String: Any]])?.first(where: { $0["code"] as? String == code }) else { return nil }
            return ("\(d["nom"] as? String ?? "") (\(code))", d["lat"] as? Double ?? 46.5)
        }
        p.lieu = lieu?.0 ?? ""; p.latitude = lieuParking.map { Double($0.y) } ?? adresse?.lat ?? lieu?.1 ?? 46.5
        p.adresse = adresse; p.lieuParking = lieuParking
        if let lp = lieuParking { p.lieu = "Parking à \(Fmt.n(lp.y, 2))° N" + (lieu.map { ", " + $0.0 } ?? "") }
        p.places = Int(num("places", 20)); p.files = Int(num("rangees", 1))
        p.hp = num("hp", 3); p.lc = num("lc", 5); p.e = num("e", 5)
        return p
    }

    private var inputs: Inputs { Inputs(values: values, fields: calculator.fields) }

    var body: some View {
        let inp = inputs
        let result = calculator.compute(inp)
        Group {
            if estPV || estThermique {
                pageSolaire(inp, result)
            } else {
                HStack(spacing: 0) {
                    ScrollView {
                        InputColumn(calculator: calculator, inputs: inp, values: $values, collapsed: $collapsed, affaire: store.project(affaireCourante)?.name)
                            .padding(.leading, 20).padding(.trailing, 14).padding(.vertical, 20)
                    }
                    .frame(width: 430)
                    ScrollView {
                        ResultColumn(calculator: calculator, result: result)
                            .padding(.leading, 10).padding(.trailing, 24).padding(.vertical, 20)
                            .frame(maxWidth: 900, alignment: .leading)
                            .frame(maxWidth: .infinity, alignment: .leading)
                    }
                }
            }
        }
        .background(Theme.page)
        .onChange(of: values["dep"]) { _, nv in
            if let a = adresse, !a.departement.isEmpty, case .text(let d) = nv ?? .text(""), d != a.departement { adresse = nil }
        }
        // L'adresse choisie sous la carte est la maison : le climat la reprend sans nouvelle saisie.
        .onChange(of: adresse) {
            guard let a = adresse, !estOmbriere else { return }
            let lieu = LieuMaison(libelle: a.libelle, lon: a.lon, lat: a.lat, pays: a.pays, departement: a.departement)
            store.lieuMaison = lieu
            if let i = store.projects.firstIndex(where: { $0.id == projectID }) { store.projects[i].lieu = lieu }
        }
        .navigationTitle(calculator.title)
        .navigationSubtitle(calculator.category.name)
        .toolbar {
            ToolbarItemGroup(placement: .primaryAction) {
                Button { values = calculator.defaults } label: { Label("Réinitialiser", systemImage: "arrow.counterclockwise") }
                    .help("Revenir aux valeurs par défaut")
                Button { store.toggleFavorite(calculator.id) } label: {
                    Label("Favori", systemImage: store.isFavorite(calculator.id) ? "star.fill" : "star")
                }
                .help(store.isFavorite(calculator.id) ? "Retirer des favoris" : "Ajouter aux favoris")
                Button { showSave = true } label: { Label("Enregistrer", systemImage: "folder.badge.plus") }
                    .help("Enregistrer ce calcul dans un projet")
                Button { NotePrinting.print(pdfData()) } label: { Label("Imprimer", systemImage: "printer") }
                    .keyboardShortcut("p").help("Imprimer la note de calcul (⌘P)")
                Button { exportPDF() } label: { Label("Exporter", systemImage: "square.and.arrow.up") }
                    .keyboardShortcut("e").help("Exporter la note de calcul en PDF (⌘E)")
                Button { showNote = true } label: { Label("Note de calcul", systemImage: "doc.richtext").labelStyle(.titleAndIcon) }
                    .help("Aperçu de la note de calcul")
            }
        }
        .sheet(isPresented: $showNote) {
            NoteSheet(objet: $objet, indice: $indice, comment: $comment, placeholder: calculator.title,
                      projectName: store.project(affaireCourante)?.name, suggestedName: fileName,
                      makePDF: { pdfData() }, exporter: { exportPDF() })
        }
        .sheet(isPresented: $showSave) { SaveSheet(defaultProject: affaireCourante, onSave: saveTo) }
        .onAppear {
            guard !loaded else { return }
            loaded = true
            collapsed = Set(calculator.collapsedGroups)
            if let s = saved {
                values = calculator.defaults.merging(s.values) { _, n in n }
                objet = s.title; indice = s.indice; comment = s.comment; savedID = s.id
            } else {
                values = calculator.defaults
            }
        }
    }

    // MARK: PDF

    private func pdfData() -> Data {
        let ctx = NotePDF.Context(company: store.header, affaire: store.affaireDeNote(affaireCourante), indice: indice, objet: objet, comment: comment)
        let inp = inputs
        return NotePDF.data(calculator: calculator, inputs: inp, result: calculator.compute(inp), ctx: ctx)
    }

    private var fileName: String {
        let base = (objet.isEmpty ? calculator.title : objet).replacingOccurrences(of: "/", with: "-")
        return "Note de calcul - \(base) - ind \(indice).pdf"
    }

    /// Émission d'une note (V-09) : le PDF est produit une seule fois ; après l'export choisi par l'utilisateur, les mêmes octets
    /// sont archivés et l'émission est ajoutée à l'historique du calcul (seulement s'il est enregistré dans une affaire).
    private func exportPDF() {
        let p = NSSavePanel()
        p.allowedContentTypes = [.pdf]
        p.nameFieldStringValue = fileName
        let url = p.runModal() == .OK ? p.url : nil
        ProjetOutils.exporterEtEmettre(vers: url, pdf: pdfData(), resultat: calculator.compute(inputs), objet: objet.isEmpty ? calculator.title : objet,
                                       indice: indice, saisies: values, commentaire: comment, calcul: savedID, dans: affaireCourante, store: store)
    }

    private func saveTo(_ pid: UUID) {
        let s = SavedCalc(id: savedID ?? UUID(), calculatorID: calculator.id,
                          title: objet.isEmpty ? calculator.title : objet,
                          values: values, indice: indice, comment: comment)   // ses émissions sont gardées par le magasin (V-09)
        savedID = s.id
        store.save(calc: s, in: pid)
        affaireEnregistree = pid   // V-11 : l'étiquette, la note et le prochain enregistrement reprennent cette affaire
        if let a = adresse, !estOmbriere, let i = store.projects.firstIndex(where: { $0.id == pid }) {
            store.projects[i].lieu = LieuMaison(libelle: a.libelle, lon: a.lon, lat: a.lat, pays: a.pays, departement: a.departement)
        }
    }
}

// MARK: - Colonne de saisie

struct InputColumn: View {
    let calculator: any Calculator
    let inputs: Inputs
    @Binding var values: [String: Value]
    @Binding var collapsed: Set<String>
    /// Nom de l'affaire d'où vient le calcul (nil : calcul ouvert hors affaire).
    var affaire: String? = nil

    var body: some View {
        let tint = calculator.category.tint
        VStack(alignment: .leading, spacing: 14) {
            HStack(alignment: .top, spacing: 14) {
                IconTile(symbol: calculator.category.symbol, tint: tint, size: 48)
                VStack(alignment: .leading, spacing: 4) {
                    Text(calculator.category.name.uppercased()).font(.caption.weight(.semibold)).foregroundStyle(tint).kerning(0.5)
                    Text(calculator.title).font(.system(size: 21, weight: .bold, design: .rounded))
                        .fixedSize(horizontal: false, vertical: true)
                    // L'affaire est visible dès la saisie, et reprise à l'enregistrement et dans la note (V-24)
                    if let affaire {
                        Label("Affaire : \(affaire)", systemImage: "folder").font(.callout.weight(.semibold)).foregroundStyle(.secondary)
                    }
                }
            }
            Text(calculator.summary).font(.callout).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
                .padding(.bottom, 2)

            ForEach(groups, id: \.self) { g in
                let fs = calculator.fields.filter { $0.group == g && calculator.isVisible($0, inputs) }
                if !fs.isEmpty {
                    GroupCard(title: g, tint: tint, isCollapsed: collapsed.contains(g), toggle: {
                        if collapsed.contains(g) { collapsed.remove(g) } else { collapsed.insert(g) }
                    }) {
                        ForEach(Array(fs.enumerated()), id: \.element.id) { k, f in
                            if k > 0 { Divider().opacity(0.6) }
                            FieldRow(field: f, tint: tint, value: Binding(get: { values[f.id] ?? f.defaultValue }, set: { values[f.id] = $0 }))
                        }
                    }
                }
            }
        }
    }

    private var groups: [String] {
        var seen: [String] = []
        for f in calculator.fields where !seen.contains(f.group) { seen.append(f.group) }
        return seen
    }
}

struct GroupCard<Content: View>: View {
    let title: String
    let tint: Color
    let isCollapsed: Bool
    let toggle: () -> Void
    @ViewBuilder var content: () -> Content

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            Button(action: toggle) {
                HStack(spacing: 8) {
                    RoundedRectangle(cornerRadius: 2).fill(tint).frame(width: 4, height: 15)
                    Text(title).font(.subheadline.weight(.semibold))
                    Spacer()
                    Image(systemName: "chevron.down").font(.caption.weight(.bold)).foregroundStyle(.tertiary)
                        .rotationEffect(.degrees(isCollapsed ? -90 : 0))
                }
                .contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .help(isCollapsed ? "Afficher ce groupe" : "Replier ce groupe")
            if !isCollapsed {
                VStack(alignment: .leading, spacing: 9) { content() }.padding(.top, 12)
            }
        }
        .card(padding: 14)
    }
}

// MARK: - Ligne de saisie

struct FieldRow: View {
    let field: Field
    let tint: Color
    @Binding var value: Value

    var body: some View {
        switch field.kind {
        case .number(let unit, let mn, let mx, let step):
            HStack(alignment: .center, spacing: 8) {
                label
                Spacer(minLength: 6)
                NumberField(value: Binding(get: { value.number }, set: { value = .number($0) }), unit: unit, tint: tint)
                    .frame(width: unit.count > 6 ? 168 : 138)
                if let step {
                    Stepper("", onIncrement: { bump(step, mn, mx) }, onDecrement: { bump(-step, mn, mx) })
                        .labelsHidden().controlSize(.small)
                }
            }
        case .choice(let cs):
            VStack(alignment: .leading, spacing: 5) {
                label
                Picker("", selection: Binding(get: { value.text }, set: { value = .text($0) })) {
                    ForEach(cs) { c in Text(c.label).tag(c.id) }
                }
                .labelsHidden()
                .frame(maxWidth: .infinity, alignment: .leading)
            }
        case .toggle:
            Toggle(isOn: Binding(get: { value.bool }, set: { value = .bool($0) })) { label }
                .toggleStyle(.switch).controlSize(.small).tint(tint)
                .frame(maxWidth: .infinity, alignment: .leading)
        case .text:
            VStack(alignment: .leading, spacing: 5) {
                label
                TextField("", text: Binding(get: { value.text }, set: { value = .text($0) })).textFieldStyle(.roundedBorder)
            }
        }
    }

    private var label: some View {
        VStack(alignment: .leading, spacing: 2) {
            Text(field.label).font(.callout).fixedSize(horizontal: false, vertical: true)
            if let h = field.help, !h.isEmpty {
                Text(h).font(.caption).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
            }
        }
    }

    private func bump(_ d: Double, _ mn: Double?, _ mx: Double?) {
        var v = ((value.number + d) * 1e6).rounded() / 1e6
        if let mn { v = max(mn, v) }
        if let mx { v = min(mx, v) }
        value = .number(v)
    }
}

/// Champ numérique : mise à jour à chaque frappe, virgule ou point acceptés, unité affichée dans le champ.
struct NumberField: View {
    @Binding var value: Double
    let unit: String
    let tint: Color
    @State private var text = ""
    @FocusState private var focused: Bool

    var body: some View {
        HStack(spacing: 5) {
            TextField("", text: $text)
                .textFieldStyle(.plain)
                .multilineTextAlignment(.trailing)
                .font(.body.monospacedDigit().weight(.medium))
                .focused($focused)
            if !unit.isEmpty { Text(unit).font(.callout).foregroundStyle(.secondary).lineLimit(1).fixedSize() }
        }
        .padding(.horizontal, 9)
        .frame(height: 29)
        .background(Theme.field, in: RoundedRectangle(cornerRadius: 7, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 7, style: .continuous)
            .strokeBorder(focused ? tint : (valid ? Theme.stroke : Theme.fail), lineWidth: focused ? 1.6 : 1))
        .onAppear { text = Self.format(value) }
        .onChange(of: text) { if let v = Self.parse(text), v != value { value = v } }
        .onChange(of: value) { if Self.parse(text) != value { text = Self.format(value) } }
        .onChange(of: focused) { if !focused { text = Self.format(value) } }
    }

    private var valid: Bool { Self.parse(text) != nil }

    static func parse(_ s: String) -> Double? {
        let t = s.replacingOccurrences(of: ",", with: ".").replacingOccurrences(of: "−", with: "-")
            .replacingOccurrences(of: " ", with: "").replacingOccurrences(of: "\u{202F}", with: "").replacingOccurrences(of: "\u{00A0}", with: "")
        guard let v = Double(t), v.isFinite else { return nil }
        return v
    }

    static func format(_ v: Double) -> String {
        let f = NumberFormatter()
        f.locale = Locale(identifier: "fr_FR")
        f.numberStyle = .decimal
        f.usesGroupingSeparator = false
        f.maximumFractionDigits = 6
        return f.string(from: NSNumber(value: v)) ?? "\(v)"
    }
}

// MARK: - Aperçu de la note, impression, enregistrement

struct NoteSheet: View {
    @EnvironmentObject var store: Store
    @Environment(\.dismiss) private var dismiss
    @Binding var objet: String
    @Binding var indice: String
    @Binding var comment: String
    let placeholder: String
    let projectName: String?
    let suggestedName: String
    var makePDF: () -> Data
    /// Export propre à l'écran appelant (calculateur : enregistre l'émission, V-09) ; sinon simple export du PDF.
    var exporter: (() -> Void)? = nil

    var body: some View {
        HStack(spacing: 0) {
            VStack(alignment: .leading, spacing: 14) {
                Text("Note de calcul").font(.title2.bold())
                VStack(alignment: .leading, spacing: 5) {
                    Text("Objet").font(.callout.weight(.medium))
                    TextField(placeholder, text: $objet).textFieldStyle(.roundedBorder)
                }
                VStack(alignment: .leading, spacing: 5) {
                    Text("Indice").font(.callout.weight(.medium))
                    TextField("A", text: $indice).textFieldStyle(.roundedBorder).frame(width: 70)
                }
                VStack(alignment: .leading, spacing: 5) {
                    Text("Observations").font(.callout.weight(.medium))
                    TextField("Remarques imprimées en fin de note", text: $comment, axis: .vertical)
                        .lineLimit(4...8).textFieldStyle(.roundedBorder)
                }
                VStack(alignment: .leading, spacing: 3) {
                    Text("Affaire").font(.callout.weight(.medium))
                    Text(projectName ?? "Calcul non rattaché à un projet").font(.callout).foregroundStyle(.secondary)
                }
                VStack(alignment: .leading, spacing: 3) {
                    Text("En-tête").font(.callout.weight(.medium))
                    Text(store.header.name).font(.callout).foregroundStyle(.secondary)
                }
                Spacer()
                Button { NotePrinting.print(makePDF()) } label: { Label("Imprimer…", systemImage: "printer").frame(maxWidth: .infinity) }
                    .controlSize(.large).buttonStyle(.borderedProminent).keyboardShortcut(.defaultAction)
                Button {
                    if let exporter { exporter(); return }
                    let p = NSSavePanel()
                    p.allowedContentTypes = [.pdf]
                    p.nameFieldStringValue = suggestedName
                    if p.runModal() == .OK, let u = p.url { try? makePDF().write(to: u) }
                } label: { Label("Exporter en PDF…", systemImage: "square.and.arrow.up").frame(maxWidth: .infinity) }
                    .controlSize(.large)
                Button { dismiss() } label: { Text("Fermer").frame(maxWidth: .infinity) }
                    .controlSize(.large).keyboardShortcut(.cancelAction)
            }
            .padding(20)
            .frame(width: 290)
            Divider()
            PDFKitView(data: makePDF())
        }
        .frame(width: 1020, height: 800)
    }
}

struct PDFKitView: NSViewRepresentable {
    let data: Data
    func makeNSView(context: Context) -> PDFView {
        let v = PDFView()
        v.autoScales = true
        v.displayMode = .singlePageContinuous
        v.backgroundColor = .windowBackgroundColor
        v.document = PDFDocument(data: data)
        return v
    }
    func updateNSView(_ v: PDFView, context: Context) {
        if v.document?.dataRepresentation() != data { v.document = PDFDocument(data: data) }
    }
}

enum NotePrinting {
    @MainActor static func print(_ data: Data) {
        guard let doc = PDFDocument(data: data) else { return }
        let info = NSPrintInfo.shared.copy() as! NSPrintInfo
        info.paperSize = NSSize(width: 595.28, height: 841.89)
        info.topMargin = 0; info.bottomMargin = 0; info.leftMargin = 0; info.rightMargin = 0
        guard let op = doc.printOperation(for: info, scalingMode: .pageScaleToFit, autoRotate: true) else { return }
        op.showsPrintPanel = true
        op.showsProgressPanel = true
        op.run()
    }
}

struct SaveSheet: View {
    /// Destination proposée : l'affaire d'où vient le calcul, et rien d'autre. Sans affaire (calcul ouvert depuis l'accueil),
    /// aucune proposition : l'utilisateur choisit (avant : la dernière affaire créée était proposée, d'où des notes rangées chez B).
    static func destinationInitiale(_ affaire: UUID?, parmi projets: [Project]) -> UUID? {
        guard let affaire, projets.contains(where: { $0.id == affaire }) else { return nil }
        return affaire
    }

    @EnvironmentObject var store: Store
    @Environment(\.dismiss) private var dismiss
    var defaultProject: UUID?
    var onSave: (UUID) -> Void
    @State private var selection: UUID?
    @State private var newName = ""

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            HStack(spacing: 12) {
                IconTile(symbol: "folder.badge.plus", tint: Theme.brand, size: 40)
                VStack(alignment: .leading, spacing: 1) {
                    Text("Enregistrer dans un projet").font(.title3.bold())
                    Text("Vous retrouverez ce calcul avec ses valeurs.").font(.callout).foregroundStyle(.secondary)
                }
            }
            if !store.projects.isEmpty {
                Picker("Projet existant", selection: $selection) {
                    Text("-").tag(UUID?.none)
                    ForEach(store.projects) { Text(store.nomDistinct($0)).tag(Optional($0.id)) }   // homonymes distingués (V-11)
                }
            }
            TextField(store.projects.isEmpty ? "Nom du nouveau projet" : "…ou nom d'un nouveau projet", text: $newName)
                .textFieldStyle(.roundedBorder)
            HStack {
                Spacer()
                Button("Annuler") { dismiss() }.keyboardShortcut(.cancelAction)
                Button("Enregistrer") {
                    var pid = selection
                    let n = newName.trimmingCharacters(in: .whitespaces)
                    if !n.isEmpty { pid = store.addProject(n).id }
                    if let pid { onSave(pid) }
                    dismiss()
                }
                .keyboardShortcut(.defaultAction)
                .disabled(selection == nil && newName.trimmingCharacters(in: .whitespaces).isEmpty)
            }
        }
        .padding(22)
        .frame(width: 420)
        .onAppear { selection = SaveSheet.destinationInitiale(defaultProject, parmi: store.projects) }
    }
}
