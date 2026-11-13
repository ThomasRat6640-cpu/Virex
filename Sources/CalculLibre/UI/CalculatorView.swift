import SwiftUI
import AppKit
import PDFKit
import UniformTypeIdentifiers

struct CalculatorView: View {
    @EnvironmentObject var store: Store
    let calculator: any Calculator
    let saved: SavedCalc?
    let projectID: UUID?

    @State private var values: [String: Value] = [:]
    @State private var objet = ""
    @State private var indice = "A"
    @State private var comment = ""
    @State private var showPreview = false
    @State private var showSave = false
    @State private var savedID: UUID?

    private var inputs: Inputs { Inputs(values: values, fields: calculator.fields) }
    private var result: CalcResult { calculator.compute(inputs) }

    var body: some View {
        HSplitView {
            form
                .frame(minWidth: 340, idealWidth: 400, maxWidth: 520)
            ScrollView { ResultView(calculator: calculator, result: result).padding(20) }
                .frame(minWidth: 380, maxWidth: .infinity)
                .background(Color(nsColor: .textBackgroundColor))
        }
        .navigationTitle(calculator.title)
        .navigationSubtitle(calculator.category.name)
        .toolbar {
            ToolbarItemGroup {
                Button { values = calculator.defaults } label: { Label("Réinitialiser", systemImage: "arrow.counterclockwise") }
                    .help("Revenir aux valeurs par défaut")
                Button { showSave = true } label: { Label("Enregistrer", systemImage: "folder.badge.plus") }
                    .help("Enregistrer dans un projet")
                Button { showPreview = true } label: { Label("Note de calcul", systemImage: "doc.richtext") }
                    .help("Aperçu de la note de calcul PDF")
                Button { NotePrinting.print(pdfData()) } label: { Label("Imprimer", systemImage: "printer") }
                    .keyboardShortcut("p")
                Button { exportPDF() } label: { Label("Exporter PDF", systemImage: "square.and.arrow.up") }
                    .keyboardShortcut("e")
            }
        }
        .sheet(isPresented: $showPreview) {
            PDFPreviewSheet(data: pdfData(), suggestedName: fileName,
                            onPrint: { NotePrinting.print(pdfData()) })
        }
        .sheet(isPresented: $showSave) { SaveSheet(onSave: saveTo) }
        .onAppear {
            if let s = saved {
                values = calculator.defaults.merging(s.values) { _, n in n }
                objet = s.title; indice = s.indice; comment = s.comment; savedID = s.id
            } else {
                values = calculator.defaults
            }
        }
    }

    // MARK: Formulaire

    private var form: some View {
        Form {
            Section {
                Text(calculator.summary).font(.callout).foregroundStyle(.secondary)
            }
            ForEach(groups, id: \.self) { g in
                Section(g) {
                    ForEach(calculator.fields.filter { $0.group == g }) { f in
                        FieldRow(field: f, value: binding(f))
                    }
                }
            }
            Section("Note de calcul") {
                TextField("Objet", text: $objet, prompt: Text(calculator.title))
                TextField("Indice", text: $indice)
                TextField("Observations", text: $comment, axis: .vertical).lineLimit(2...5)
                if let pid = projectID, let p = store.project(pid) {
                    LabeledContent("Affaire", value: p.name)
                }
            }
        }
        .formStyle(.grouped)
    }

    private var groups: [String] {
        var seen: [String] = []
        for f in calculator.fields where !seen.contains(f.group) { seen.append(f.group) }
        return seen
    }

    private func binding(_ f: Field) -> Binding<Value> {
        Binding(get: { values[f.id] ?? f.defaultValue }, set: { values[f.id] = $0 })
    }

    // MARK: PDF

    private var currentProject: Project? { store.project(projectID) }

    private func pdfData() -> Data {
        var affaire = currentProject?.name ?? ""
        if let c = currentProject?.client, !c.isEmpty { affaire += " — " + c }
        let ctx = NotePDF.Context(company: store.company, affaire: affaire, indice: indice,
                                  objet: objet, comment: comment)
        return NotePDF.data(calculator: calculator, inputs: inputs, result: result, ctx: ctx)
    }

    private var fileName: String {
        let base = (objet.isEmpty ? calculator.title : objet)
            .replacingOccurrences(of: "/", with: "-")
        return "Note de calcul - \(base) - ind \(indice).pdf"
    }

    private func exportPDF() {
        let p = NSSavePanel()
        p.allowedContentTypes = [.pdf]
        p.nameFieldStringValue = fileName
        if p.runModal() == .OK, let url = p.url { try? pdfData().write(to: url) }
    }

    private func saveTo(_ pid: UUID) {
        let s = SavedCalc(id: savedID ?? UUID(), calculatorID: calculator.id,
                          title: objet.isEmpty ? calculator.title : objet,
                          values: values, indice: indice, comment: comment)
        savedID = s.id
        store.save(calc: s, in: pid)
    }
}

// MARK: - Ligne de saisie

struct FieldRow: View {
    let field: Field
    @Binding var value: Value

    var body: some View {
        switch field.kind {
        case .number(let unit, let mn, let mx, let step):
            LabeledContent {
                HStack(spacing: 6) {
                    TextField("", value: Binding(get: { value.number }, set: { value = .number($0) }),
                              format: .number.locale(Locale(identifier: "fr_FR")).grouping(.never))
                        .multilineTextAlignment(.trailing)
                        .frame(width: 90)
                    if let step {
                        Stepper("", value: Binding(get: { value.number }, set: { value = .number(clamp($0, mn, mx)) }),
                                step: step).labelsHidden()
                    }
                    Text(unit).foregroundStyle(.secondary).frame(minWidth: 44, alignment: .leading)
                }
            } label: { label }
        case .choice(let cs):
            Picker(selection: Binding(get: { value.text }, set: { value = .text($0) })) {
                ForEach(cs) { c in Text(c.label).tag(c.id) }
            } label: { label }
        case .toggle:
            Toggle(isOn: Binding(get: { value.bool }, set: { value = .bool($0) })) { label }
        case .text:
            TextField(text: Binding(get: { value.text }, set: { value = .text($0) })) { label }
        }
    }

    private var label: some View {
        Text(field.label).help(field.help ?? "")
    }

    private func clamp(_ v: Double, _ a: Double?, _ b: Double?) -> Double {
        var r = v
        if let a { r = max(a, r) }
        if let b { r = min(b, r) }
        return r
    }
}

// MARK: - Résultats à l'écran

struct ResultView: View {
    let calculator: any Calculator
    let result: CalcResult

    var body: some View {
        VStack(alignment: .leading, spacing: 18) {
            if let e = result.error {
                Label(e, systemImage: "exclamationmark.octagon.fill")
                    .foregroundStyle(.red).font(.headline)
                    .padding().frame(maxWidth: .infinity, alignment: .leading)
                    .background(.red.opacity(0.08), in: RoundedRectangle(cornerRadius: 8))
            }
            if !result.keyResults.isEmpty {
                LazyVGrid(columns: [GridItem(.adaptive(minimum: 170), spacing: 10)], spacing: 10) {
                    ForEach(result.keyResults, id: \.self) { k in
                        VStack(alignment: .leading, spacing: 4) {
                            Text(k.label).font(.caption).foregroundStyle(.secondary)
                            Text(k.unit.isEmpty ? k.value : "\(k.value) \(k.unit)")
                                .font(k.highlight ? .title.bold() : .title3.bold())
                                .foregroundStyle(k.highlight ? AnyShapeStyle(.tint) : AnyShapeStyle(.primary))
                                .textSelection(.enabled)
                        }
                        .padding(12)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .background(k.highlight ? AnyShapeStyle(.tint.opacity(0.1)) : AnyShapeStyle(.quaternary.opacity(0.5)),
                                    in: RoundedRectangle(cornerRadius: 8))
                    }
                }
            }
            if !result.checks.isEmpty {
                VStack(alignment: .leading, spacing: 6) {
                    HStack {
                        Text("Vérifications").font(.headline)
                        Spacer()
                        StatusBadge(status: result.globalStatus)
                    }
                    ForEach(result.checks, id: \.self) { c in
                        HStack {
                            Image(systemName: icon(c.status)).foregroundStyle(color(c.status))
                            Text(c.label)
                            Spacer()
                            Text(c.computed).bold().monospacedDigit()
                            Text(c.limit).foregroundStyle(.secondary).monospacedDigit()
                        }
                        .font(.callout)
                        Divider()
                    }
                }
            }
            ForEach(result.tables, id: \.self) { t in
                VStack(alignment: .leading, spacing: 6) {
                    Text(t.title).font(.headline)
                    Grid(alignment: .leading, horizontalSpacing: 14, verticalSpacing: 4) {
                        GridRow { ForEach(t.headers, id: \.self) { Text($0).font(.caption.bold()).foregroundStyle(.secondary) } }
                        Divider()
                        ForEach(Array(t.rows.enumerated()), id: \.offset) { i, row in
                            GridRow {
                                ForEach(Array(row.enumerated()), id: \.offset) { _, c in
                                    Text(c).font(.callout.monospacedDigit())
                                        .fontWeight(t.highlightRow == i ? .bold : .regular)
                                        .foregroundStyle(t.highlightRow == i ? AnyShapeStyle(.tint) : AnyShapeStyle(.primary))
                                }
                            }
                        }
                    }
                }
            }
            ForEach(result.charts, id: \.self) { c in
                VStack(alignment: .leading, spacing: 6) {
                    Text(c.title).font(.headline)
                    Image(nsImage: PsychroRenderer.image(c))
                        .resizable().aspectRatio(820.0 / 520.0, contentMode: .fit)
                        .frame(maxWidth: 900)
                        .clipShape(RoundedRectangle(cornerRadius: 8))
                        .overlay(RoundedRectangle(cornerRadius: 8).stroke(.quaternary))
                    ForEach(Array(PsychroRenderer.legend(c).enumerated()), id: \.offset) { k, l in
                        Text(l).font(.callout.monospacedDigit()).foregroundStyle(Color(nsColor: PsychroRenderer.color(k))).textSelection(.enabled)
                    }
                }
            }
            if !result.steps.isEmpty {
                DisclosureGroup("Justification (\(result.steps.count) étapes)") {
                    VStack(alignment: .leading, spacing: 10) {
                        ForEach(result.steps, id: \.self) { s in
                            VStack(alignment: .leading, spacing: 2) {
                                Text(s.label).font(.callout.bold())
                                Text(s.formula).font(.callout.monospaced()).foregroundStyle(.secondary)
                                if !s.substituted.isEmpty { Text(s.substituted).font(.callout.monospaced()) }
                                if !s.result.isEmpty { Text(s.result).font(.callout.monospaced().bold()) }
                            }
                            .textSelection(.enabled)
                        }
                    }.padding(.top, 6)
                }
                .font(.headline)
            }
            if !result.notes.isEmpty {
                VStack(alignment: .leading, spacing: 4) {
                    ForEach(result.notes, id: \.self) { Label($0, systemImage: "info.circle").font(.callout) }
                }.foregroundStyle(.secondary)
            }
            if !calculator.references.isEmpty || !calculator.limits.isEmpty {
                VStack(alignment: .leading, spacing: 4) {
                    if !calculator.references.isEmpty {
                        Text("Références : " + calculator.references.joined(separator: " · "))
                    }
                    ForEach(calculator.limits, id: \.self) { Text("Limite : " + $0) }
                }
                .font(.caption).foregroundStyle(.tertiary)
            }
        }
    }

    private func icon(_ s: Status) -> String {
        switch s { case .ok: "checkmark.circle.fill"; case .warning: "exclamationmark.triangle.fill"
        case .fail: "xmark.octagon.fill"; case .info: "info.circle" }
    }
    private func color(_ s: Status) -> Color {
        switch s { case .ok: .green; case .warning: .orange; case .fail: .red; case .info: .secondary }
    }
}

struct StatusBadge: View {
    let status: Status
    var body: some View {
        Text(status.label.uppercased())
            .font(.caption.bold())
            .padding(.horizontal, 8).padding(.vertical, 3)
            .foregroundStyle(.white)
            .background(bg, in: Capsule())
    }
    private var bg: Color {
        switch status { case .ok: .green; case .warning: .orange; case .fail: .red; case .info: .gray }
    }
}

// MARK: - Aperçu, impression, enregistrement

struct PDFPreviewSheet: View {
    let data: Data
    let suggestedName: String
    var onPrint: () -> Void
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        VStack(spacing: 0) {
            PDFKitView(data: data)
            Divider()
            HStack {
                Button("Fermer") { dismiss() }.keyboardShortcut(.cancelAction)
                Spacer()
                Button("Exporter PDF…") {
                    let p = NSSavePanel()
                    p.allowedContentTypes = [.pdf]
                    p.nameFieldStringValue = suggestedName
                    if p.runModal() == .OK, let u = p.url { try? data.write(to: u) }
                }
                Button("Imprimer…") { onPrint() }.keyboardShortcut(.defaultAction)
            }.padding(12)
        }
        .frame(width: 720, height: 860)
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
    func updateNSView(_ v: PDFView, context: Context) { v.document = PDFDocument(data: data) }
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
    @EnvironmentObject var store: Store
    @Environment(\.dismiss) private var dismiss
    var onSave: (UUID) -> Void
    @State private var selection: UUID?
    @State private var newName = ""

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text("Enregistrer dans un projet").font(.headline)
            if !store.projects.isEmpty {
                Picker("Projet", selection: $selection) {
                    Text("—").tag(UUID?.none)
                    ForEach(store.projects) { Text($0.name).tag(Optional($0.id)) }
                }
            }
            TextField("…ou nouveau projet", text: $newName)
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
        .padding(20)
        .frame(width: 380)
        .onAppear { selection = store.projects.last?.id }
    }
}
