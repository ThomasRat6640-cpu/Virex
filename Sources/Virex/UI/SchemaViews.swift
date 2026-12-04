import SwiftUI
import AppKit
import UniformTypeIdentifiers

// MARK: - Accueil des schémas

struct SchemasHome: View {
    @EnvironmentObject var store: Store
    /// Rubrique de la page : plans hydrauliques ou plans frigo.
    var rubrique: SchemaKind = .hydraulique
    var open: (UUID) -> Void
    /// Filtre de la rubrique Hydraulique : tous, eau chaude, eau glacée (un plan mixte est sous les deux).
    @State private var filtre = "tous"
    @State private var texte = ""
    @State private var apercu: SchemaGenerator.Comprehension?
    // Lecture d'un plan papier, ou reformulation du texte, par l'IA locale
    @State private var lecture = false
    @State private var reformulation = false
    @State private var composition = false
    @State private var iaLocale = false
    @State private var aVerifier: [String] = []
    @State private var erreurPlan: String?

    /// Exemples, aide et textes propres à chaque rubrique : les plans hydrauliques et les plans frigo ne se mélangent pas.
    private var exemples: [String] {
        rubrique == .frigorifique ? [
            "Chambre froide positive 6 kW au R32",
            "Chambre froide négative 4 kW avec détendeur électronique",
            "Centrale froid au R744 pour 3 meubles positifs et 2 chambres négatives",
            "Groupe de condensation 10 kW au R290 pour 2 chambres froides positives",
        ] : [
            "Chaudière gaz 24 kW, 2 circuits radiateurs, 1 circuit plancher chauffant, ballon ECS",
            "Pompe à chaleur 12 kW, plancher chauffant, bouteille de découplage, ballon ECS",
            "Chauffe-eau solaire 4 m2 avec ballon et appoint électrique",
            "Groupe froid 50 kW, 2 CTA bureaux, eau glacée",
        ]
    }
    private var aideSaisie: String { rubrique == .frigorifique ? "Ex. : chambre froide positive 6 kW au R32" : "Ex. : chaudière gaz, 2 circuits radiateurs, ballon ECS solaire" }
    private var sousTitre: String {
        rubrique == .frigorifique ? "Décrivez l'installation frigorifique : l'assistant dessine le schéma (compresseurs, détendeurs, évaporateurs), puis calcule les tuyauteries."
            : "Décrivez l'installation de chauffage ou d'eau glacée : l'assistant dessine le schéma, puis calcule les pertes de charge et la pompe."
    }

    /// Un plan va dans la rubrique de sa nature : une demande de froid sur la page hydraulique (ou l'inverse) est renvoyée vers la bonne page.
    private func dansRubrique(_ s: Schema) -> Bool {
        // Rien de reconnu (ex. « chambre froide co2 » : montage au CO2 seul non dessiné) : pas de plan vide, la raison est dite
        if s.items.isEmpty {
            erreurPlan = s.kind == .frigorifique || rubrique == .frigorifique
                ? "Montage de froid non reconnu : précisez-le (ex. « chambre froide positive 6 kW au R744 », « CO2 transcritique booster pour 3 meubles »)."
                : "Rien de reconnu à dessiner : précisez la production et les circuits (ex. « chaudière gaz 24 kW, 2 circuits radiateurs »)."
            return false
        }
        guard s.kind != rubrique else { return true }
        erreurPlan = s.kind == .frigorifique ? "Cette description est un plan frigo : créez-le depuis « Plans frigo »."
                                             : "Cette description est un plan hydraulique : créez-le depuis « Plans hydrauliques »."
        return false
    }

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                HStack(spacing: 16) {
                    IconTile(symbol: rubrique == .frigorifique ? "snowflake" : "drop", tint: Theme.brand, size: 58)
                    VStack(alignment: .leading, spacing: 2) {
                        Text(rubrique == .frigorifique ? "Plans frigo" : "Plans hydrauliques").font(.system(size: 28, weight: .bold, design: .rounded))
                        Text(sousTitre)
                            .font(.callout).foregroundStyle(.secondary)
                    }
                }
                VStack(alignment: .leading, spacing: 10) {
                    HStack(spacing: 12) {
                        Image(systemName: "sparkles").font(.title2).foregroundStyle(Theme.brand)
                        TextField(aideSaisie, text: $texte, axis: .vertical)
                            .textFieldStyle(.plain).font(.title3).lineLimit(1...4)
                            .onSubmit(creer)
                            .onChange(of: texte) { apercu = texte.count > 3 ? SchemaGenerator.analyser(texte) : nil }
                        Button("Dessiner", action: creer).buttonStyle(.borderedProminent).controlSize(.large).disabled(texte.trimmingCharacters(in: .whitespaces).isEmpty)
                    }
                    .padding(.horizontal, 18).padding(.vertical, 14)
                    .background(Theme.card, in: RoundedRectangle(cornerRadius: 22, style: .continuous))
                    .overlay(RoundedRectangle(cornerRadius: 22, style: .continuous).strokeBorder(Theme.brand.opacity(0.4), lineWidth: 1.5))
                    if let a = apercu {
                        VStack(alignment: .leading, spacing: 4) {
                            Text("J'ai compris :").font(.callout.weight(.semibold))
                            ForEach(a.lignes, id: \.self) { Label($0, systemImage: "checkmark").font(.callout).foregroundStyle(.secondary) }
                        }
                        .padding(.horizontal, 6)
                    }
                    HStack(spacing: 10) {
                        Button { choisirPlan() } label: { Label("Depuis un plan papier…", systemImage: "doc.viewfinder") }.disabled(lecture || reformulation)
                        if iaLocale {
                            Button { composer() } label: { Label("Composer avec l'IA", systemImage: "wand.and.stars") }
                                .buttonStyle(.borderedProminent)
                                .disabled(lecture || reformulation || composition || texte.trimmingCharacters(in: .whitespaces).count < 4)
                                .help("L'IA range votre description en générateurs, découplage, circuits et organes ; l'app compose le schéma pièce par pièce.")
                            Button { reformuler() } label: { Label("Reformuler", systemImage: "text.badge.checkmark") }
                                .disabled(lecture || reformulation || composition || texte.trimmingCharacters(in: .whitespaces).count < 4)
                        }
                        if lecture { ProgressView().controlSize(.small); Text("L'IA lit le plan et compose le schéma… (1 à 2 minutes)").font(.callout).foregroundStyle(.secondary) }
                        if reformulation { ProgressView().controlSize(.small); Text("L'IA reformule…").font(.callout).foregroundStyle(.secondary) }
                        if composition { ProgressView().controlSize(.small); Text("L'IA compose le schéma… (jusqu'à 1 minute)").font(.callout).foregroundStyle(.secondary) }
                    }
                    Text(iaLocale
                         ? "Photo, scan ou PDF d'un croquis. L'IA de l'app lit le plan, compte les générateurs et les départs, puis compose le schéma : sans clé, sans internet, le plan ne sort pas de ce Mac. Vérifiez toujours le résultat."
                         : "L'IA n'est pas installée sur cet ordinateur : décrivez l'installation par écrit. (Développement : lancer tools/telecharger_ia.sh.)")
                        .font(.caption).foregroundStyle(.secondary)
                    if let e = erreurPlan { Label(e, systemImage: "exclamationmark.triangle").font(.callout).foregroundStyle(.red) }
                    if !aVerifier.isEmpty {
                        VStack(alignment: .leading, spacing: 4) {
                            Text("À vérifier ou à ajouter à la main :").font(.callout.weight(.semibold))
                            ForEach(aVerifier, id: \.self) { Label($0, systemImage: "questionmark.circle").font(.callout).foregroundStyle(.secondary) }
                        }.padding(.horizontal, 6)
                    }
                    FlowLayout(spacing: 8) {
                        ForEach(exemples, id: \.self) { e in
                            Button { texte = e } label: {
                                Text(e).font(.callout).padding(.horizontal, 12).padding(.vertical, 7)
                                    .background(Theme.card, in: Capsule()).overlay(Capsule().strokeBorder(Theme.stroke))
                            }.buttonStyle(.plain)
                        }
                    }
                }
                HStack {
                    Text("Mes plans").font(.title3.weight(.semibold))
                    if rubrique == .hydraulique {
                        Picker("", selection: $filtre) { Text("Tous").tag("tous"); Text("Eau chaude").tag("eauChaude"); Text("Eau glacée").tag("eauGlacee") }
                            .pickerStyle(.segmented).labelsHidden().frame(maxWidth: 320)
                    }
                    Spacer()
                    Button { var s = Schema(name: "Schéma vierge \(store.schemas.count + 1)"); s.kind = rubrique; if rubrique == .frigorifique { s.fluide = "" /* aucun fluide par défaut (FR-FLUIDE-DIT) */ }; store.schemas.append(s); open(s.id) } label: { Label("Schéma vierge", systemImage: "plus") }
                }
                let mes = store.schemas.filter { s in
                    guard s.kind == rubrique else { return false }
                    if rubrique == .frigorifique || filtre == "tous" { return true }
                    let r = (CoreBridge.callAny(["op": "pid.rubrique", "schema": PidJSON.encode(s)]) as? String) ?? "eauChaude"
                    return r == filtre || r == "mixte"
                }
                if mes.isEmpty {
                    Text("Aucun plan pour l'instant.").foregroundStyle(.secondary)
                } else {
                    LazyVGrid(columns: [GridItem(.adaptive(minimum: 280, maximum: 420), spacing: 14)], spacing: 14) {
                        ForEach(mes) { s in
                            HoverCard(tint: Theme.brand, action: { open(s.id) }) {
                                VStack(alignment: .leading, spacing: 8) {
                                    Image(nsImage: SchemaRenderer.image(s, size: CGSize(width: 360, height: 200)))
                                        .resizable().aspectRatio(1.8, contentMode: .fit)
                                        .clipShape(RoundedRectangle(cornerRadius: 8)).overlay(RoundedRectangle(cornerRadius: 8).strokeBorder(Theme.stroke))
                                    Text(s.name).font(.headline).lineLimit(1)
                                    Label(store.libelleAffaire(s.affaire), systemImage: s.affaire == nil ? "tray" : "folder")
                                        .font(.caption).foregroundStyle(.secondary).lineLimit(1)
                                    Text("\(s.kind.rawValue) · \(s.items.count) symboles · \(s.pipes.filter { $0.role != .signal }.count) tronçons").font(.caption).foregroundStyle(.secondary)
                                }
                            }
                            .contextMenu {
                                Button("Dupliquer") { var d = s; d.id = UUID(); d.name += " (copie)"; store.schemas.append(d) }
                                Button("Mettre à la corbeille") { store.mettrePlanALaCorbeille(s.id) }   // rien n'est effacé : restaurable depuis la corbeille
                            }
                        }
                    }
                }
                CreditsFooter()
            }
            .padding(30).frame(maxWidth: 1100, alignment: .leading).frame(maxWidth: .infinity)
        }
        .background(Theme.page)
        .navigationTitle("Schémas P&ID")
        .onAppear { iaLocale = MoteurIA.disponible }
    }

    /// Choix du fichier, puis lecture par l'IA : la description arrive dans le champ, à relire avant « Dessiner ».
    private func choisirPlan() {
        guard iaLocale else { erreurPlan = "L'IA n'est pas installée sur cet ordinateur."; return }
        let p = NSOpenPanel()
        p.allowedContentTypes = [.image, .pdf]; p.allowsMultipleSelection = false
        p.message = "Choisissez la photo, le scan ou le PDF du plan"
        guard p.runModal() == .OK, let url = p.url else { return }
        lecture = true; erreurPlan = nil; aVerifier = []
        Task {
            do {
                if iaLocale {
                    // L'IA de l'app lit le plan, remplit la fiche, et le cœur compose le schéma : l'éditeur s'ouvre dessus.
                    let (s, _) = try await PlanPapier.composerPlan(url)
                    lecture = false
                    guard dansRubrique(s) else { return }
                    store.schemas.append(s)
                    open(s.id); return
                }
                let l = try await PlanPapier.lire(url)
                texte = l.description; aVerifier = l.aVerifier
                apercu = SchemaGenerator.analyser(texte)
            } catch { erreurPlan = error.localizedDescription }
            lecture = false
        }
    }

    /// L'IA range la description dans une fiche, le cœur compose le schéma pièce par pièce, puis l'éditeur s'ouvre.
    private func composer() {
        let t = texte.trimmingCharacters(in: .whitespaces)
        composition = true; erreurPlan = nil; aVerifier = []
        Task {
            do {
                let (s, _) = try await PlanPapier.composer(t)
                guard dansRubrique(s) else { composition = false; return }
                store.schemas.append(s)
                texte = ""; apercu = nil
                open(s.id)
            } catch { erreurPlan = error.localizedDescription }
            composition = false
        }
    }

    /// L'IA locale réécrit le texte libre dans les mots du générateur ; on relit avant « Dessiner ».
    private func reformuler() {
        let t = texte
        reformulation = true; erreurPlan = nil; aVerifier = []
        Task {
            do {
                let l = try await PlanPapier.reformuler(t)
                texte = l.description; aVerifier = l.aVerifier
                apercu = SchemaGenerator.analyser(texte)
            } catch { erreurPlan = error.localizedDescription }
            reformulation = false
        }
    }

    private func creer() {
        let t = texte.trimmingCharacters(in: .whitespaces)
        guard !t.isEmpty else { return }
        var (s, _) = SchemaGenerator.generer(t, nom: String(t.prefix(60)))
        s.fil = FilPlan(texte: t)
        guard dansRubrique(s) else { return }
        store.schemas.append(s)
        texte = ""; apercu = nil
        open(s.id)
    }
}

// MARK: - Éditeur

enum EditTool: String, CaseIterable { case selection = "Sélection", tuyau = "Tuyau" }

struct SchemaEditorView: View {
    @EnvironmentObject var store: Store
    let schemaID: UUID
    @State private var selected: UUID?
    @State private var placing: SymbolKind?
    @State private var tool: EditTool = .selection
    @State private var role: PipeRole = .aller
    @State private var pipeStart: (UUID, Int)?
    /// Numéros de tronçons sur le plan de travail (non par défaut ; toujours sur le plan PDF et DXF).
    @AppStorage("afficherTroncons") private var afficherTroncons = false
    @State private var zoom: CGFloat = 0.9
    @State private var drag: (id: UUID, dx: Double, dy: Double, isBend: Bool)?
    @State private var showNote = false
    @State private var showTable = false
    @State private var regen = ""
    @State private var regenEnCours = false
    @State private var regenErreur: String?
    /// Question de l'IA quand la demande est floue (le plan n'a pas changé).
    @State private var questionIA: String?
    /// Aperçu du plan sur sa feuille A3 (cadre et cartouche du cœur).
    @State private var apercuA3 = false
    /// Cadre et cartouche dessinés autour du schéma dans l'éditeur.
    @State private var afficherCartouche = true

    /// Annuler (30 niveaux). Les changements rapprochés (glisser, frappe) comptent pour une seule étape.
    @State private var historique: [Schema] = []
    @State private var dernierChangement = Date.distantPast
    @State private var retourEnCours = false

    @State private var world = CGRect(x: -200, y: -150, width: 1600, height: 1000)

    /// Zone de travail : le schéma plus une marge (ne rétrécit jamais pendant l'édition).
    private func ajusterMonde(_ s: Schema) {
        let b = SchemaGeo.bounds(s).insetBy(dx: -260, dy: -180)
        let r = world.union(b)
        if r != world { world = r }
    }

    private var idx: Int? { store.schemas.firstIndex { $0.id == schemaID } }

    var body: some View {
        if let i = idx {
            let s = store.schemas[i]
            let res = SchemaCalc.compute(s)
            HStack(spacing: 0) {
                palette(s).frame(width: 210)
                Divider()
                VStack(spacing: 0) {
                    toolbarRow(i)
                    Divider()
                    canvas(i, s, res)
                    Divider()
                    bottomBar(s, res)
                    if s.kind == .hydraulique { ControleHydro(schema: s) }
                }
                Divider()
                ScrollView { inspector(i, s, res).padding(14) }.frame(width: 300).background(Theme.page)
            }
            .navigationTitle(s.name)
            .toolbar {
                ToolbarItemGroup(placement: .primaryAction) {
                    Button { apercuA3 = true } label: { Label("Aperçu A3", systemImage: "rectangle.portrait.on.rectangle.portrait") }.help("Le plan sur sa feuille A3, avec cadre et cartouche")
                    Button { PlanExport.pdf(SchemaRenderer.figure(s, title: s.name, results: res.pipes, paysage: true), nom: s.name) } label: { Label("Plan PDF", systemImage: "doc") }.help("Le plan seul, en PDF A3 avec son cartouche")
                    Button { exportDXF(s) } label: { Label("Plan AutoCAD (DXF)", systemImage: "square.and.arrow.down") }.help("Le plan au format DXF (AutoCAD)")
                    Button { showTable = true } label: { Label("Tableau", systemImage: "tablecells") }.help("Tableau des pertes de charge")
                    Button { showNote = true } label: { Label("Note de calcul", systemImage: "doc.richtext").labelStyle(.titleAndIcon) }
                }
            }
            .onAppear { let b = SchemaGeo.bounds(s).insetBy(dx: -260, dy: -260); world = CGRect(x: b.minX, y: b.minY, width: max(b.width, 1200), height: max(b.height, 800)) }
            .onChange(of: s) { ancien, nouveau in
                ajusterMonde(nouveau)
                if retourEnCours { retourEnCours = false; return }
                if Date().timeIntervalSince(dernierChangement) > 0.8 {
                    historique.append(ancien)
                    if historique.count > 30 { historique.removeFirst() }
                }
                dernierChangement = Date()
            }
            .sheet(isPresented: $showNote) { SchemaNoteSheet(schema: s) }
            .sheet(isPresented: $apercuA3) {
                let f = SchemaRenderer.figure(s, title: s.name, results: res.pipes, paysage: true)
                VStack(spacing: 10) {
                    Image(nsImage: f.image()).resizable().aspectRatio(f.aspect, contentMode: .fit)
                        .background(Color.white).frame(minWidth: 900, minHeight: 640)
                    HStack {
                        Button("Plan PDF…") { PlanExport.pdf(f, nom: s.name) }
                        Spacer()
                        Button("Fermer") { apercuA3 = false }.keyboardShortcut(.cancelAction)
                    }
                }.padding(16)
            }
            .sheet(isPresented: $showTable) { SchemaTableSheet(schemaID: s.id).environmentObject(store) }
            .onDeleteCommand { deleteSelected(i) }
        } else {
            ContentUnavailableView("Schéma introuvable", systemImage: "questionmark")
        }
    }

    // MARK: Palette

    private func palette(_ s: Schema) -> some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 12) {
                Text("Symboles").font(.headline)
                Text(placing == nil ? "Cliquez sur un symbole puis sur le plan pour le poser." : "Cliquez sur le plan pour poser : \(placing!.nom.lowercased()).")
                    .font(.caption).foregroundStyle(.secondary)
                ForEach(ordreFamilles(s.kind), id: \.self) { fam in
                    let kinds = symbolesPalette(fam, s.kind)
                    if !kinds.isEmpty {
                        Text(fam.rawValue.uppercased()).font(.caption2.weight(.bold)).foregroundStyle(.secondary).padding(.top, 4)
                        LazyVGrid(columns: [GridItem(.adaptive(minimum: 78), spacing: 6)], spacing: 6) {
                            ForEach(kinds) { k in
                                Button { placing = placing == k ? nil : k; tool = .selection } label: {
                                    VStack(spacing: 2) {
                                        Image(nsImage: symbolImage(k)).resizable().frame(width: 64, height: 48)
                                        Text(k.nom).font(.system(size: 10)).lineLimit(2).multilineTextAlignment(.center).frame(height: 26)
                                    }
                                    .padding(4).frame(maxWidth: .infinity)
                                    .background(placing == k ? Theme.brand.opacity(0.16) : Theme.card, in: RoundedRectangle(cornerRadius: 8))
                                    .overlay(RoundedRectangle(cornerRadius: 8).strokeBorder(placing == k ? Theme.brand : Theme.stroke))
                                }
                                .buttonStyle(.plain).help(k.nom)
                            }
                        }
                    }
                }
            }
            .padding(12)
        }
        .background(Theme.page)
    }

    /// Familles de la palette : en froid, le froid d'abord.
    private func ordreFamilles(_ k: SchemaKind) -> [SymbolFamily] {
        guard k == .frigorifique else { return SymbolFamily.allCases }
        return [.frigo] + SymbolFamily.allCases.filter { $0 != .frigo }
    }

    /// Symboles d'une famille pour ce plan (rubrique séparée : pas de chaudière ni de robinetterie de chauffage en froid).
    private func symbolesPalette(_ fam: SymbolFamily, _ k: SchemaKind) -> [SymbolKind] {
        let familles: [SymbolFamily] = k == .frigorifique ? [.frigo, .robinetterie, .securite, .regulation, .raccord] : SymbolFamily.allCases.filter { $0 != .frigo }
        guard familles.contains(fam) else { return [] }
        let horsFroid: Set<SymbolKind> = [.robinetThermo, .teReglage, .desembouer, .vanne3V, .vanneNF]
        return SymbolKind.allCases.filter { $0.famille == fam && !(k == .frigorifique && horsFroid.contains($0)) }
    }

    /// Vignette d'un symbole : dessiné en noir sur fond blanc (lisible aussi en mode sombre), à la plus grande taille qui tient.
    private func symbolImage(_ k: SymbolKind) -> NSImage {
        NSImage(size: CGSize(width: 96, height: 72), flipped: false) { r in
            NSColor.white.setFill(); NSBezierPath(roundedRect: r, xRadius: 8, yRadius: 8).fill()
            let h = k.half
            let sc = min(2.2, min((r.width - 14) / (2 * max(h.width, 8)), (r.height - 14) / (2 * max(h.height, 8))))
            SchemaRenderer.drawSymbol(k, at: CGPoint(x: r.midX, y: r.midY), scale: sc, fill: .white)
            return true
        }
    }

    // MARK: Barre d'outils

    private func toolbarRow(_ i: Int) -> some View {
        HStack(spacing: 6) {
            Picker("", selection: $tool) { ForEach(EditTool.allCases, id: \.self) { Text($0.rawValue).tag($0) } }
                .pickerStyle(.segmented).frame(width: 160).labelsHidden()
                .onChange(of: tool) { pipeStart = nil; if tool == .tuyau { placing = nil } }
            Toggle("Cadre et cartouche", isOn: $afficherCartouche).toggleStyle(.checkbox)
            Toggle("N° tronçons", isOn: $afficherTroncons).toggleStyle(.checkbox).fixedSize().help("Afficher les numéros de tronçons")
            if tool == .tuyau {
                Picker("Type", selection: $role) { ForEach(PipeRole.pour(store.schemas[i].kind), id: \.self) { Text($0.rawValue).tag($0) } }.frame(width: 230)
                Text(pipeStart == nil ? "Cliquez sur le premier élément" : "Cliquez sur le second élément").font(.callout).foregroundStyle(.secondary)
            }
            Spacer()
            Button { annuler(i) } label: { Image(systemName: "arrow.uturn.backward") }.help("Annuler (⌘Z)").keyboardShortcut("z").disabled(historique.isEmpty)
            Button { duplicateSelected(i) } label: { Image(systemName: "plus.square.on.square") }.help("Dupliquer (⌘D)").keyboardShortcut("d").disabled(selectedItem(i) == nil)
            Button { rotateSelected(i) } label: { Image(systemName: "rotate.right") }.help("Tourner de 90° (R)").keyboardShortcut("r", modifiers: [])
                .disabled(selectedItem(i) == nil)
            Button { if let k = selectedItemIndex(i) { store.schemas[i].items[k].mirror.toggle(); replacer(i) } } label: { Image(systemName: "arrow.left.and.right.righttriangle.left.righttriangle.right") }
                .help("Retourner (miroir)").disabled(selectedItem(i) == nil)
            Button { deleteSelected(i) } label: { Image(systemName: "trash") }.help("Supprimer (⌫)").disabled(selected == nil)
            Divider().frame(height: 18)
            Button { zoom = max(0.4, zoom - 0.1) } label: { Image(systemName: "minus.magnifyingglass") }
            Text("\(Int(zoom * 100)) %").font(.callout.monospacedDigit()).frame(width: 44)
            Button { zoom = min(2.0, zoom + 0.1) } label: { Image(systemName: "plus.magnifyingglass") }
        }
        .padding(.horizontal, 12).padding(.vertical, 8)
    }

    private func bottomBar(_ s: Schema, _ r: SchemaResults) -> some View {
        HStack(spacing: 18) {
            if s.kind == .hydraulique {
                Label("HMT pompe : \(Fmt.n(r.hmt, 2)) mCE", systemImage: "gauge.with.dots.needle.67percent").font(.callout.weight(.semibold))
                Text("Débit : \(Fmt.n(r.debitPompe, 0)) L/h").font(.callout)
                Text("Circuit indice : \(Fmt.n(r.dpIndice, 1)) kPa").font(.callout).foregroundStyle(.secondary)
            } else {
                Label("Pertes des lignes : \(Fmt.n(r.dpIndice, 1)) kPa", systemImage: "snowflake").font(.callout.weight(.semibold))
            }
            Spacer()
            if !r.alertes.isEmpty {
                Label("\(r.alertes.count) alerte\(r.alertes.count > 1 ? "s" : "") de vitesse", systemImage: "exclamationmark.triangle.fill").foregroundStyle(Theme.warn).font(.callout)
                    .help(r.alertes.joined(separator: "\n"))
            }
        }
        .padding(.horizontal, 14).padding(.vertical, 9)
        .background(Theme.card)
    }

    // MARK: Plan de travail

    private func canvas(_ i: Int, _ s: Schema, _ res: SchemaResults) -> some View {
        let size = CGSize(width: world.width * zoom, height: world.height * zoom)
        let img = NSImage(size: size, flipped: false) { r in
            SchemaRenderer.draw(s, in: r, origin: world.origin, scale: zoom, selected: selected, grid: true, results: res.pipes, troncons: afficherTroncons)
            // Feuille du plan : cadre et cartouche autour du schéma, comme sur le plan PDF et le DXF (et sous Windows)
            if afficherCartouche && !s.items.isEmpty {
                let b = SchemaGeo.bounds(s), m: CGFloat = 50, bande: CGFloat = 80 / zoom
                let page = CGRect(x: b.minX - m, y: b.minY - m - bande, width: b.width + 2 * m, height: b.height + 2 * m + bande)
                let vue = CGRect(x: (page.minX - world.minX) * zoom, y: (page.minY - world.minY) * zoom, width: page.width * zoom, height: page.height * zoom)
                _ = SchemaRenderer.drawCartouche(s, in: vue)
            }
            if let (id, port) = pipeStart, let it = s.item(id) {
                let q = SchemaGeo.port(it, port)
                Sk.circle(CGPoint(x: (q.x - world.minX) * zoom, y: (q.y - world.minY) * zoom), r: 6, fill: NSColor.systemGreen.withAlphaComponent(0.5), stroke: .systemGreen)
            }
            return true
        }
        return ScrollView([.horizontal, .vertical]) {
            Image(nsImage: img)
                .frame(width: size.width, height: size.height)
                .gesture(DragGesture(minimumDistance: 0).onChanged { g in dragChanged(i, g, size) }.onEnded { g in dragEnded(i, g, size) })
        }
        .background(Color.white)
    }

    private func toWorld(_ p: CGPoint, _ size: CGSize) -> CGPoint {
        CGPoint(x: p.x / zoom + world.minX, y: (size.height - p.y) / zoom + world.minY)
    }
    private func snap(_ v: Double) -> Double { (v / 10).rounded() * 10 }

    private func hitItem(_ s: Schema, _ w: CGPoint) -> SchemaItem? {
        s.items.reversed().first { it in
            let h = it.kind.half, rot = it.rotation % 180 != 0
            let hw = (rot ? h.height : h.width) + 4, hh = (rot ? h.width : h.height) + 4
            return abs(w.x - it.x) <= hw && abs(w.y - it.y) <= hh
        }
    }
    private func hitPipe(_ s: Schema, _ w: CGPoint) -> (SchemaPipe, Int)? {
        for pp in s.pipes.reversed() {
            let pts = SchemaGeo.route(s, pp)
            for k in 0..<max(0, pts.count - 1) {
                let a = pts[k], b = pts[k + 1]
                let minX = min(a.x, b.x) - 5, maxX = max(a.x, b.x) + 5, minY = min(a.y, b.y) - 5, maxY = max(a.y, b.y) + 5
                if w.x >= minX && w.x <= maxX && w.y >= minY && w.y <= maxY { return (pp, k) }
            }
        }
        return nil
    }

    private func dragChanged(_ i: Int, _ g: DragGesture.Value, _ size: CGSize) {
        guard tool == .selection, placing == nil else { return }
        let w0 = toWorld(g.startLocation, size), w = toWorld(g.location, size)
        let s = store.schemas[i]
        if drag == nil {
            if let it = hitItem(s, w0) { drag = (it.id, it.x - w0.x, it.y - w0.y, false); selected = it.id }
            else if let (pp, seg) = hitPipe(s, w0), seg == 1, SchemaGeo.route(s, pp).count == 4 { drag = (pp.id, 0, 0, true); selected = pp.id }
            else { return }
        }
        guard let d = drag, hypot(g.translation.width, g.translation.height) > 3 else { return }
        if d.isBend {
            if let k = store.schemas[i].pipes.firstIndex(where: { $0.id == d.id }) { store.schemas[i].pipes[k].bendX = snap(w.x) }
        } else if let k = store.schemas[i].items.firstIndex(where: { $0.id == d.id }) {
            store.schemas[i].items[k].x = snap(w.x + d.dx); store.schemas[i].items[k].y = snap(w.y + d.dy)
        }
    }

    private func dragEnded(_ i: Int, _ g: DragGesture.Value, _ size: CGSize) {
        let deplace = drag != nil
        defer { drag = nil }
        let moved = hypot(g.translation.width, g.translation.height) > 3
        guard !moved else { if deplace { replacer(i) }; return }
        let w = toWorld(g.location, size)
        let s = store.schemas[i]
        if let k = placing {
            var it = SchemaItem(kind: k, x: snap(w.x), y: snap(w.y), label: s.nextLabel(k), dp: k.dpDefaut, kvs: k.kvsDefaut)
            if k == .noeud { it.label = "" }
            store.schemas[i].items.append(it); selected = it.id; replacer(i)
            return
        }
        if tool == .tuyau {
            guard let it = hitItem(s, w) else { pipeStart = nil; return }
            let port = SchemaGeo.nearestPort(it, to: w)
            if let (a, pa) = pipeStart, a != it.id {
                var pp = SchemaPipe(from: a, fromPort: pa, to: it.id, toPort: port, label: role == .signal ? "" : s.nextPipeLabel(), role: role)
                if s.kind == .frigorifique { pp.puissance = 5 }
                store.schemas[i].pipes.append(pp)
                SchemaGenerator.autoDN(&store.schemas[i]); replacer(i)
                selected = pp.id; pipeStart = nil
            } else {
                pipeStart = (it.id, port)
            }
            return
        }
        if let it = hitItem(s, w) { selected = it.id }
        else if let (pp, _) = hitPipe(s, w) { selected = pp.id }
        else { selected = nil }
    }

    private func selectedItemIndex(_ i: Int) -> Int? { store.schemas[i].items.firstIndex { $0.id == selected } }
    private func selectedItem(_ i: Int) -> SchemaItem? { selectedItemIndex(i).map { store.schemas[i].items[$0] } }
    private func replacer(_ i: Int) { SchemaGenerator.replacer(&store.schemas[i]) }
    private func annuler(_ i: Int) {
        guard let avant = historique.popLast() else { return }
        retourEnCours = true; store.schemas[i] = avant; selected = nil; pipeStart = nil
    }
    private func duplicateSelected(_ i: Int) {
        guard let it = selectedItem(i) else { return }
        var c = it; c.id = UUID(); c.x += 30; c.y -= 30; c.label = store.schemas[i].nextLabel(it.kind); c.repereX = nil; c.repereY = nil; c.repere = nil
        store.schemas[i].items.append(c); selected = c.id; replacer(i)
    }
    private func rotateSelected(_ i: Int) { if let k = selectedItemIndex(i) { store.schemas[i].items[k].rotation = (store.schemas[i].items[k].rotation + 90) % 360; replacer(i) } }
    private func deleteSelected(_ i: Int) {
        guard let id = selected else { return }
        store.schemas[i].items.removeAll { $0.id == id }
        store.schemas[i].pipes.removeAll { $0.id == id || $0.from == id || $0.to == id }
        selected = nil
        replacer(i)
    }

    // MARK: Inspecteur

    @ViewBuilder private func inspector(_ i: Int, _ s: Schema, _ res: SchemaResults) -> some View {
        if let k = selectedItemIndex(i) {
            let it = s.items[k]
            VStack(alignment: .leading, spacing: 12) {
                HStack {
                    Image(nsImage: symbolImage(it.kind)).resizable().frame(width: 44, height: 34)
                    VStack(alignment: .leading) { Text(it.kind.nom).font(.headline); Text(it.kind.famille.rawValue).font(.caption).foregroundStyle(.secondary) }
                }
                LabeledContent("Repère") { TextField("", text: $store.schemas[i].items[k].label).textFieldStyle(.roundedBorder).onSubmit { replacer(i) } }
                LabeledContent("Information") { TextField("Marque, DN, réglage…", text: $store.schemas[i].items[k].info).textFieldStyle(.roundedBorder).onSubmit { replacer(i) } }
                LabeledContent("Rotation") {
                    Picker("", selection: $store.schemas[i].items[k].rotation) { ForEach([0, 90, 180, 270], id: \.self) { Text("\($0)°").tag($0) } }.pickerStyle(.segmented).labelsHidden()
                }
                if it.kind.kvsDefaut != nil {
                    LabeledContent("Kvs (m³/h)") { NumberField(value: Binding(get: { store.schemas[i].items[k].kvs ?? 0 }, set: { store.schemas[i].items[k].kvs = $0 }), unit: "m³/h", tint: Theme.brand).frame(width: 130) }
                } else if it.kind != .noeud {
                    LabeledContent("Perte de charge") { NumberField(value: $store.schemas[i].items[k].dp, unit: "kPa", tint: Theme.brand).frame(width: 130) }
                }
                if [.radiateur, .plancher, .batterieChaude, .batterieFroide, .ballon, .echangeur, .capteurSolaire].contains(it.kind) {
                    Divider()
                    Text("Puissance de cet émetteur").font(.callout.weight(.semibold))
                    Text("D'après les déperditions de la pièce ou le besoin. Le débit et la puissance à installer en découlent.").font(.caption).foregroundStyle(.secondary)
                    LabeledContent("Puissance") { NumberField(value: $store.schemas[i].items[k].puissance, unit: "kW", tint: Theme.brand).frame(width: 130) }
                    LabeledContent("Écart aller / retour") { NumberField(value: $store.schemas[i].items[k].deltaT, unit: "K", tint: Theme.brand).frame(width: 130) }
                }
                if it.kind == .pompe {
                    Divider()
                    Text("Rénovation : pressions relevées").font(.callout.weight(.semibold))
                    Text("Pompe en marche. La différence donne la HMT réelle, sans calcul.").font(.caption).foregroundStyle(.secondary)
                    LabeledContent("Avant la pompe") { NumberField(value: $store.schemas[i].items[k].pAmont, unit: "bar", tint: Theme.brand).frame(width: 130) }
                    LabeledContent("Après la pompe") { NumberField(value: $store.schemas[i].items[k].pAval, unit: "bar", tint: Theme.brand).frame(width: 130) }
                    if it.pAval > it.pAmont {
                        Text("HMT relevée ≈ \(Fmt.n((it.pAval - it.pAmont) * 10.2, 1)) mCE (eau)").font(.callout.weight(.semibold)).foregroundStyle(Theme.brand)
                    }
                }
                if it.kind == .vanneTA || it.kind == .teReglage {
                    Divider()
                    Text("Abaque du fabricant").font(.callout.weight(.semibold))
                    Text("Recopiez la documentation : position=Kv, séparés par « ; ». Exemple : 1=0,35 ; 2=0,8 ; 3=1,6").font(.caption).foregroundStyle(.secondary)
                    TextField("1=0,35 ; 2=0,8 ; 3=1,6", text: $store.schemas[i].items[k].reglages, axis: .vertical).textFieldStyle(.roundedBorder).lineLimit(1...4)
                    Text("Le réglage calculé s'affiche dans le tableau.").font(.caption).foregroundStyle(.secondary)
                }
                if let e = res.equip.first(where: { $0.item.id == it.id }) {
                    Divider()
                    Text("Au débit de \(Fmt.n(e.debit, 0)) L/h : ΔP = \(Fmt.n(e.dp, 2)) kPa").font(.callout)
                }
                if let ta = res.ta.first(where: { $0.item.id == it.id }) {
                    VStack(alignment: .leading, spacing: 3) {
                        Text("Vanne d'équilibrage proposée").font(.callout.weight(.semibold))
                        Text("\(ta.modele) - Kvs \(Fmt.n(ta.kvs, 2)) ; Kv nécessaire \(Fmt.n(ta.kvNecessaire, 2)) ; ouverture ≈ \(Fmt.pct(ta.ouverture, 0))").font(.callout).foregroundStyle(.secondary)
                    }
                }
            }
        } else if let k = s.pipes.firstIndex(where: { $0.id == selected }) {
            let pp = s.pipes[k]
            VStack(alignment: .leading, spacing: 10) {
                Text("Tronçon \(pp.label)").font(.headline)
                LabeledContent("Repère") { TextField("", text: $store.schemas[i].pipes[k].label).textFieldStyle(.roundedBorder) }
                Picker("Type", selection: $store.schemas[i].pipes[k].role) { ForEach(PipeRole.pour(s.kind), id: \.self) { Text($0.rawValue).tag($0) } }
                if pp.role != .signal {
                    Picker("Matériau", selection: Binding(get: { store.schemas[i].pipes[k].materiau }, set: { v in
                        store.schemas[i].pipes[k].materiau = v; store.schemas[i].pipes[k].dn = Tubes.liste[v]?[3].nom ?? "" })) {
                        ForEach(Tubes.materiaux, id: \.id) { Text($0.nom).tag($0.id) }
                    }
                    Picker("Diamètre", selection: $store.schemas[i].pipes[k].dn) { ForEach(Tubes.liste[pp.materiau] ?? [], id: \.nom) { Text($0.nom).tag($0.nom) } }
                    Button("Diamètre automatique") { SchemaGenerator.autoDN(&store.schemas[i]) }.font(.callout)
                    LabeledContent("Longueur") { NumberField(value: $store.schemas[i].pipes[k].longueur, unit: "m", tint: Theme.brand).frame(width: 120) }
                    LabeledContent(s.kind == .hydraulique ? "Puissance transportée" : "Puissance frigorifique") { NumberField(value: $store.schemas[i].pipes[k].puissance, unit: "kW", tint: Theme.brand).frame(width: 120) }
                    if s.kind == .hydraulique {
                        LabeledContent("Écart de température") { NumberField(value: $store.schemas[i].pipes[k].deltaT, unit: "K", tint: Theme.brand).frame(width: 120) }
                        LabeledContent("Débit imposé (0 = calculé)") { NumberField(value: $store.schemas[i].pipes[k].debitManuel, unit: "L/h", tint: Theme.brand).frame(width: 120) }
                    }
                    Text("Accidents de parcours").font(.callout.weight(.semibold)).padding(.top, 4)
                    Stepper("Coudes 90° : \(pp.coudes)", value: $store.schemas[i].pipes[k].coudes, in: 0...60)
                    Stepper("Tés passage direct : \(pp.tesPassage)", value: $store.schemas[i].pipes[k].tesPassage, in: 0...30)
                    Stepper("Tés en dérivation : \(pp.tesDerivation)", value: $store.schemas[i].pipes[k].tesDerivation, in: 0...30)
                    Stepper("Vannes non dessinées : \(pp.vannes)", value: $store.schemas[i].pipes[k].vannes, in: 0...20)
                    LabeledContent("Autres ζ") { NumberField(value: $store.schemas[i].pipes[k].zetaAutre, unit: "", tint: Theme.brand).frame(width: 120) }
                    Toggle("Fait partie du circuit indice", isOn: $store.schemas[i].pipes[k].indice)
                    if let r = res.pipes[pp.id] {
                        Divider()
                        VStack(alignment: .leading, spacing: 3) {
                            Text("Résultats").font(.callout.weight(.semibold))
                            Text("Débit \(Fmt.n(r.debit, 0)) L/h\(s.kind == .frigorifique ? " (\(Fmt.n(r.masse, 0)) kg/h)" : "")")
                            Text("Vitesse \(Fmt.n(r.vitesse, 2)) m/s").foregroundStyle(r.ok ? Color.primary : Theme.warn)
                            Text("R = \(Fmt.n(r.r, 0)) Pa/m ; Σζ = \(Fmt.n(r.zeta, 1))")
                            Text("ΔP = \(Fmt.n(r.dpLin, 2)) + \(Fmt.n(r.dpSing, 2)) + organes \(Fmt.n(r.dpEquip, 2)) = \(Fmt.n(r.dpTotal, 2)) kPa").bold()
                        }.font(.callout)
                    }
                }
            }
        } else {
            VStack(alignment: .leading, spacing: 10) {
                Text("Schéma").font(.headline)
                TextField("Nom", text: $store.schemas[i].name).textFieldStyle(.roundedBorder)
                Picker("Type", selection: $store.schemas[i].kind) { ForEach(SchemaKind.allCases, id: \.self) { Text($0.rawValue).tag($0) } }
                // Affaire du plan (V-11) : homonymes distingués par le client et la date ; lien gardé si l'affaire est dans la corbeille
                Picker("Affaire", selection: $store.schemas[i].affaire) {
                    Text("Hors affaire").tag(UUID?.none)
                    ForEach(store.projects) { p in Text(store.nomDistinct(p)).tag(Optional(p.id)) }
                    if let a = s.affaire, store.project(a) == nil { Text(store.libelleAffaire(a)).tag(Optional(a)) }
                }
                Picker("Fluide", selection: $store.schemas[i].fluide) {
                    if s.kind == .frigorifique { Text("Fluide à préciser").tag("") }
                    ForEach(s.kind == .hydraulique ? Fluides.hydrauliques : Fluides.frigorigenes, id: \.id) { Text($0.nom).tag($0.id) }
                }
                if s.kind == .hydraulique {
                    LabeledContent("Température moyenne") { NumberField(value: $store.schemas[i].temperature, unit: "°C", tint: Theme.brand).frame(width: 110) }
                }
                Divider()
                Text("Fil du plan").font(.callout.weight(.semibold))
                Text("Chaque demande ne change que ce qu'elle dit ; le reste du plan est gardé.").font(.caption).foregroundStyle(.secondary)
                if let fil = s.fil {
                    VStack(alignment: .leading, spacing: 6) {
                        etapeFil(numero: 0, titre: fil.texte.isEmpty ? "Plan de départ" : fil.texte, details: [], courante: fil.etapes.isEmpty, i: i)
                        ForEach(Array(fil.etapes.enumerated()), id: \.element.id) { k, e in
                            etapeFil(numero: k + 1, titre: e.demande, details: e.changements, courante: k == fil.etapes.count - 1, i: i)
                        }
                    }
                } else {
                    Text("Ce plan n'a pas encore de fil : la première demande le commence.").font(.caption).foregroundStyle(.secondary)
                }
                TextField("Ex. : ajoute 3 radiateurs dans les combles", text: $regen, axis: .vertical).textFieldStyle(.roundedBorder).lineLimit(2...4)
                HStack(spacing: 8) {
                    Button("Modifier le plan") { modifierFil(i) }
                        .buttonStyle(.borderedProminent).disabled(regenEnCours || regen.trimmingCharacters(in: .whitespaces).isEmpty)
                    if regenEnCours { ProgressView().controlSize(.small) }
                }
                if regenEnCours { Text("L'IA applique la modification… (10 à 30 secondes)").font(.caption).foregroundStyle(.secondary) }
                if let e = regenErreur { Text(e).font(.caption).foregroundStyle(.red).fixedSize(horizontal: false, vertical: true) }
                if let q = questionIA {
                    Label(q, systemImage: "bubble.left").font(.callout).padding(8)
                        .background(Theme.brand.opacity(0.10), in: RoundedRectangle(cornerRadius: 8)).fixedSize(horizontal: false, vertical: true)
                    Text("Réponds dans le champ, en précisant ta demande ; le plan n'a pas changé.").font(.caption).foregroundStyle(.secondary)
                }
                Divider()
                Text("Astuces").font(.callout.weight(.semibold))
                Text("· Glissez un élément pour le déplacer.\n· ⌘Z : annuler ; ⌘D : dupliquer.\n· Glissez le segment vertical d'un tuyau pour le décaler.\n· R : tourner ; ⌫ : supprimer.\n· Les tronçons du circuit indice (★) donnent la HMT de la pompe.")
                    .font(.callout).foregroundStyle(.secondary)
            }
        }
    }

    // MARK: Fil du plan

    @ViewBuilder private func etapeFil(numero: Int, titre: String, details: [String], courante: Bool, i: Int) -> some View {
        VStack(alignment: .leading, spacing: 2) {
            HStack(alignment: .top) {
                Text("\(numero).").font(.caption.monospacedDigit()).foregroundStyle(.secondary)
                Text(titre).font(.callout.weight(courante ? .semibold : .regular)).fixedSize(horizontal: false, vertical: true)
                Spacer()
                if !courante { Button("Revenir ici") { revenirFil(i, a: numero) }.buttonStyle(.borderless).font(.caption) }
            }
            ForEach(details, id: \.self) { Text("· " + $0).font(.caption).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true) }
        }
        .padding(6).background(courante ? Theme.brand.opacity(0.08) : Color.clear, in: RoundedRectangle(cornerRadius: 6))
    }

    /// Pose le plan recomposé à la place de l'ancien (même identité, même nom).
    private func poserFil(_ id: UUID, _ n: Schema, fil: FilPlan) {
        guard let k = store.schemas.firstIndex(where: { $0.id == id }) else { return }
        store.schemas[k].items = n.items; store.schemas[k].pipes = n.pipes; store.schemas[k].kind = n.kind
        store.schemas[k].fluide = n.fluide; store.schemas[k].temperature = n.temperature; store.schemas[k].nomenclature = n.nomenclature
        store.schemas[k].fil = fil
        selected = nil
    }

    /// Une demande du fil : avec une fiche et l'IA, seul le changement est appliqué ; sinon le texte s'accumule.
    private func modifierFil(_ i: Int) {
        let s = store.schemas[i], id = s.id, nom = s.name, demande = regen.trimmingCharacters(in: .whitespacesAndNewlines)
        var fil = s.fil ?? FilPlan(texte: "")
        regenErreur = nil
        if MoteurIA.disponible && s.kind == .hydraulique {
            // L'IA connaît le plan (sa fiche, ou sa description de départ) et les demandes déjà faites ; elle change seulement ce qui est demandé
            // Réponse à une question de l'IA : la question accompagne la demande, pour qu'elle sache de quoi on parle
            let envoi = questionIA.map { "\(demande) (réponse à ta question : « \($0) »)" } ?? demande
            regenEnCours = true; questionIA = nil
            let texte = fil.texte.isEmpty ? nom : fil.texte
            if fil.texte.isEmpty { fil.texte = texte }
            Task {
                do {
                    switch try await PlanPapier.modifier(fiche: fil.fiche, texte: texte, avant: fil.etapes.map(\.demande), demande: envoi, nom: nom) {
                    case .question(let q): questionIA = q
                    case .modifie(let n, let changements, let nouvelle):
                        fil.etapes.append(.init(demande: demande, changements: changements, fiche: nouvelle))
                        poserFil(id, n, fil: fil); regen = ""
                    }
                } catch { regenErreur = error.localizedDescription }
                regenEnCours = false
            }
        } else {
            do {
                let (n, changements) = try PlanPapier.parTexte([fil.texte.isEmpty ? nom : fil.texte] + fil.etapes.map(\.demande) + [demande], nom: nom, ancien: s)
                fil.etapes.append(.init(demande: demande, changements: changements, fiche: nil))
                poserFil(id, n, fil: fil); regen = ""
            } catch { regenErreur = error.localizedDescription }
        }
    }

    /// Revenir à une étape du fil : le plan est recomposé tel qu'il était, les étapes suivantes sont retirées.
    private func revenirFil(_ i: Int, a numero: Int) {
        let s = store.schemas[i]
        guard var fil = s.fil else { return }
        fil.etapes = Array(fil.etapes.prefix(numero))
        if let fiche = fil.fiche, let n = PlanPapier.depuisFiche(fiche, nom: s.name) { poserFil(s.id, n, fil: fil); return }
        if let (n, _) = try? PlanPapier.parTexte([fil.texte] + fil.etapes.map(\.demande), nom: s.name) { poserFil(s.id, n, fil: fil) }
    }

    private func exportDXF(_ s: Schema) {
        let p = NSSavePanel()
        p.allowedContentTypes = [UTType(filenameExtension: "dxf") ?? .data]
        p.nameFieldStringValue = s.name.replacingOccurrences(of: "/", with: "-") + ".dxf"
        if p.runModal() == .OK, let u = p.url { try? DXFExport.data(s).write(to: u) }
    }
}

// MARK: - Feuilles

/// Tableau de calcul : saisie des tronçons comme dans un tableur (en haut), résultats recalculés à chaque frappe (en dessous).
/// Contrôle hydraulique sous le schéma : les constats du vérificateur du cœur, bloquants d'abord, avec leur source.
struct ControleHydro: View {
    let schema: Schema
    var body: some View {
        let v = Verificateur.verifier(schema)
        let nb = v.filter { $0.gravite == "bloquant" }.count, na = v.filter { $0.gravite == "avertissement" }.count
        let ni = v.filter { $0.gravite == "impossible" }.count, nc = v.count - nb - na - ni
        let titre = schema.kind == .frigorifique ? "Contrôle frigorifique" : "Contrôle hydraulique"
        VStack(alignment: .leading, spacing: 4) {
            HStack(spacing: 8) {
                Image(systemName: nb > 0 ? "xmark.octagon.fill" : (na > 0 ? "exclamationmark.triangle.fill" : "checkmark.seal.fill"))
                    .foregroundStyle(nb > 0 ? Color.red : (na > 0 ? Theme.warn : Color.green))
                Text(nb + na == 0 ? "\(titre) : rien à corriger" : "\(titre) : \(nb) bloquant\(nb > 1 ? "s" : ""), \(na) avertissement\(na > 1 ? "s" : "")")
                    .font(.callout.weight(.semibold))
                // Froid : un contrôle impossible n'est pas « rien à corriger » ; la donnée qui manque est dans le message
                if ni > 0 { Text("\(ni) contrôle\(ni > 1 ? "s" : "") impossible\(ni > 1 ? "s" : "") (donnée manquante)").font(.callout).foregroundStyle(Color.blue) }
                if nc > 0 { Text("\(nc) conseil\(nc > 1 ? "s" : "")").font(.callout).foregroundStyle(.secondary) }
                Spacer()
                Text("Schéma de principe proposé, à valider avant exécution").font(.caption).foregroundStyle(.secondary)
            }
            if !v.isEmpty {
                ScrollView {
                    VStack(alignment: .leading, spacing: 2) {
                        ForEach(v, id: \.self) { c in
                            HStack(alignment: .firstTextBaseline, spacing: 6) {
                                Circle().fill(c.gravite == "bloquant" ? Color.red : (c.gravite == "avertissement" ? Theme.warn : (c.gravite == "impossible" ? Color.blue : Color.secondary))).frame(width: 7, height: 7)
                                Text(c.message).font(.caption)
                                Text(c.source).font(.caption2).foregroundStyle(.secondary).lineLimit(1)
                            }.help("\(c.regle) - \(c.source)")
                        }
                    }
                }.frame(maxHeight: 96)
            }
        }
        .padding(.horizontal, 14).padding(.vertical, 7)
        .background(Theme.card)
    }
}

struct SchemaTableSheet: View {
    @EnvironmentObject var store: Store
    let schemaID: UUID
    @Environment(\.dismiss) private var dismiss

    private func saisie(_ i: Int) -> some View {
        let s = store.schemas[i]
        let cols = ["Repère", "Tube", "DN", "L (m)", "Coudes", "Tés passage", "Tés dériv.", "Vannes", "Autres ζ"]
        return VStack(alignment: .leading, spacing: 6) {
            Text("Saisie des tronçons").font(.headline)
            Text("Relevez chaque tronçon sur place : tube, diamètre, longueur, coudes, tés, vannes. Le calcul se met à jour tout seul.").font(.caption).foregroundStyle(.secondary)
            Grid(alignment: .leading, horizontalSpacing: 8, verticalSpacing: 4) {
                GridRow { ForEach(cols, id: \.self) { Text($0).font(.caption.weight(.semibold)).foregroundStyle(.secondary) } }
                ForEach(s.pipes.indices, id: \.self) { k in
                    if s.pipes[k].role != .signal {
                        GridRow {
                            TextField("", text: $store.schemas[i].pipes[k].label).frame(width: 70)
                            Picker("", selection: Binding(get: { s.pipes[k].materiau }, set: { v in
                                store.schemas[i].pipes[k].materiau = v
                                if !(Tubes.liste[v] ?? []).contains(where: { $0.nom == store.schemas[i].pipes[k].dn }) { store.schemas[i].pipes[k].dn = Tubes.liste[v]?.first?.nom ?? "" }
                            })) { ForEach(Tubes.materiaux, id: \.id) { Text($0.nom).tag($0.id) } }.labelsHidden().frame(width: 190)
                            Picker("", selection: $store.schemas[i].pipes[k].dn) { ForEach(Tubes.liste[s.pipes[k].materiau] ?? [], id: \.nom) { Text($0.nom).tag($0.nom) } }.labelsHidden().frame(width: 120)
                            TextField("", value: $store.schemas[i].pipes[k].longueur, format: .number).frame(width: 60)
                            TextField("", value: $store.schemas[i].pipes[k].coudes, format: .number).frame(width: 50)
                            TextField("", value: $store.schemas[i].pipes[k].tesPassage, format: .number).frame(width: 50)
                            TextField("", value: $store.schemas[i].pipes[k].tesDerivation, format: .number).frame(width: 50)
                            TextField("", value: $store.schemas[i].pipes[k].vannes, format: .number).frame(width: 50)
                            TextField("", value: $store.schemas[i].pipes[k].zetaAutre, format: .number).frame(width: 60)
                        }
                    }
                }
            }.textFieldStyle(.roundedBorder)
        }
        .padding(14).background(RoundedRectangle(cornerRadius: 10).fill(Color.white))
    }

    var body: some View {
        guard let i = store.schemas.firstIndex(where: { $0.id == schemaID }) else { return AnyView(Text("Schéma introuvable")) }
        let schema = store.schemas[i]
        let results = SchemaCalc.compute(schema)
        return AnyView(VStack(alignment: .leading, spacing: 0) {
            HStack { Text("Calcul des tronçons - \(schema.name)").font(.title3.bold()); Spacer(); Button("Fermer") { dismiss() }.keyboardShortcut(.cancelAction) }.padding(16)
            ScrollView {
                VStack(alignment: .leading, spacing: 14) {
                    saisie(i)
                    ForEach(Array(SchemaCalc.tables(schema, results).enumerated()), id: \.offset) { _, t in TableCard(table: t, tint: Theme.brand) }
                    if !results.alertes.isEmpty { NotesCard(notes: results.alertes) }
                }.padding(16)
            }
        }
        .frame(width: 1180, height: 760).background(Theme.page))
    }
}

struct SchemaNoteSheet: View {
    @EnvironmentObject var store: Store
    let schema: Schema

    /// Note du plan : elle reprend l'affaire liée et son client (V-11) ; l'indice reste un réglage d'émission.
    @MainActor static func pdf(_ schema: Schema, store: Store, objet: String, indice: String, comment: String) -> Data {
        let note = SchemaNote(schema: schema)
        let inp = Inputs(values: [:], fields: [])
        return NotePDF.data(calculator: note, inputs: inp, result: note.compute(inp),
                            ctx: .init(company: store.header, affaire: store.affaireDeNote(schema.affaire), indice: indice, objet: objet, comment: comment))
    }
    @State private var objet = ""
    @State private var indice = "A"
    @State private var comment = ""
    var body: some View {
        let note = SchemaNote(schema: schema)
        NoteSheet(objet: $objet, indice: $indice, comment: $comment, placeholder: schema.name, projectName: store.project(schema.affaire)?.name,
                  suggestedName: "Note - \(schema.name).pdf") {
            SchemaNoteSheet.pdf(schema, store: store, objet: objet, indice: indice, comment: comment)
        }
    }
}
