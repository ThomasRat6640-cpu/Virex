import SwiftUI
import AppKit

// MARK: - Accueil : barre de l'assistant

struct AssistantHome: View {
    @EnvironmentObject var store: Store
    var perform: (Assistant.Action) -> Void
    @State private var query = ""
    @State private var selected = 0
    @FocusState private var focused: Bool
    // IA locale : réponse à la demande tapée
    @State private var iaLocale = false
    @State private var iaEnCours = false
    @State private var iaReponse: ReponseIA?
    /// Conversation en cours avec l'IA : on peut répondre, demander des précisions, comme avec une IA classique.
    @State private var fil: [MessageIA] = []
    @State private var iaErreur: String?

    var body: some View {
        let sugg = Assistant.suggestions(for: query) + (iaReponse?.suggestions ?? []).filter { s in !Assistant.suggestions(for: query).contains { $0.action == s.action } }
        ScrollView {
            VStack(spacing: 26) {
                Spacer(minLength: query.isEmpty ? 70 : 30)
                VStack(spacing: 8) {
                    if let logo = Theme.logo { Image(nsImage: logo).resizable().interpolation(.high).frame(width: 76, height: 76) }
                    Text(greeting).font(.system(size: 30, weight: .bold, design: .rounded))
                    Text(Theme.slogan).font(.callout.weight(.semibold)).foregroundStyle(Theme.brand)
                    Text("Que voulez-vous calculer ?").font(.title3).foregroundStyle(.secondary)
                }
                if !fil.isEmpty { conversation }
                searchBar(sugg)
                if query.isEmpty && fil.isEmpty {
                    examples
                    if !store.recents.isEmpty { recents }
                } else if !query.isEmpty {
                    if sugg.isEmpty && fil.isEmpty && !iaEnCours {
                        Text(iaLocale ? "Je n'ai rien trouvé avec ces mots. Appuyez sur Entrée pour demander à l'IA."
                                      : "Je n'ai rien trouvé. Essayez avec d'autres mots, ou parcourez les outils dans le menu.")
                            .foregroundStyle(.secondary)
                    }
                    VStack(spacing: 6) {
                        ForEach(Array(sugg.enumerated()), id: \.element.id) { k, s in
                            SuggestionRow(s: s, active: k == selected) { perform(s.action) }
                        }
                    }
                    if iaLocale && !iaEnCours {
                        Button { demanderIA() } label: { Label(fil.isEmpty ? "Demander à l'IA" : "Répondre à l'IA", systemImage: "sparkles") }
                    }
                }
                if iaEnCours {
                    HStack(spacing: 8) { ProgressView().controlSize(.small); Text("L'IA réfléchit… (quelques secondes, un peu plus la première fois)").font(.callout).foregroundStyle(.secondary) }
                }
                if let e = iaErreur { Label(e, systemImage: "exclamationmark.triangle").font(.callout).foregroundStyle(.red) }
                Spacer(minLength: 20)
                CreditsFooter()
            }
            .frame(maxWidth: 720)
            .padding(.horizontal, 30)
            .frame(maxWidth: .infinity)
        }
        .background(Theme.page)
        .navigationTitle("Accueil")
        .onAppear { focused = true }
        .onChange(of: query) { selected = 0; iaReponse = nil; iaErreur = nil }
        .onAppear { iaLocale = MoteurIA.disponible }
    }

    /// Envoie la question à l'IA avec la conversation en cours ; sa réponse s'ajoute au fil.
    private func demanderIA() {
        let q = query.trimmingCharacters(in: .whitespaces)
        guard iaLocale, !iaEnCours, q.count > 1 else { return }
        let avant = fil
        fil.append(MessageIA(texte: q, deLIA: false))
        query = ""; iaEnCours = true; iaErreur = nil
        Task {
            do { fil.append(try await Assistant.discuter(avant, q)) }
            catch { iaErreur = error.localizedDescription }
            iaEnCours = false
        }
    }

    /// Le fil de la conversation : questions à droite, réponses de l'IA à gauche avec les calculateurs proposés.
    private var conversation: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack {
                Label("Conversation avec l'IA de Virex", systemImage: "sparkles").font(.subheadline.weight(.semibold)).foregroundStyle(Theme.brand)
                Spacer()
                Button { fil = []; iaErreur = nil } label: { Label("Nouvelle conversation", systemImage: "square.and.pencil") }.buttonStyle(.borderless).disabled(iaEnCours)
            }
            ForEach(fil) { m in
                if m.deLIA {
                    VStack(alignment: .leading, spacing: 6) {
                        Text(m.texte).fixedSize(horizontal: false, vertical: true).textSelection(.enabled)
                        ForEach(m.suggestions) { s in SuggestionRow(s: s, active: false) { perform(s.action) } }
                    }
                    .padding(12).frame(maxWidth: .infinity, alignment: .leading)
                    .background(Theme.brand.opacity(0.07), in: RoundedRectangle(cornerRadius: 12, style: .continuous))
                } else {
                    HStack { Spacer(minLength: 80); Text(m.texte).padding(10).background(Theme.card, in: RoundedRectangle(cornerRadius: 12, style: .continuous))
                        .overlay(RoundedRectangle(cornerRadius: 12, style: .continuous).strokeBorder(Theme.stroke)).textSelection(.enabled) }
                }
            }
            Text("Faite sur ce Mac, sans internet. Une IA peut se tromper : le résultat qui compte est celui du calculateur. Tapez votre réponse dans la barre ci-dessous.")
                .font(.caption).foregroundStyle(.secondary)
        }
    }

    private func carteIA(_ texte: String) -> some View {
        VStack(alignment: .leading, spacing: 6) {
            Label("Réponse de l'IA", systemImage: "sparkles").font(.subheadline.weight(.semibold)).foregroundStyle(Theme.brand)
            Text(texte).font(.body).fixedSize(horizontal: false, vertical: true).textSelection(.enabled)
            Text("Faite sur ce Mac, sans internet. Une IA peut se tromper : le résultat qui compte est celui du calculateur.")
                .font(.caption).foregroundStyle(.secondary)
        }
        .padding(14).frame(maxWidth: .infinity, alignment: .leading)
        .background(Theme.brand.opacity(0.07), in: RoundedRectangle(cornerRadius: 12, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 12, style: .continuous).strokeBorder(Theme.brand.opacity(0.3)))
    }

    private var greeting: String {
        let h = Calendar.current.component(.hour, from: Date())
        let n = store.profile.firstName
        return (h < 18 ? "Bonjour" : "Bonsoir") + (n.isEmpty ? "" : " \(n)")
    }

    private func searchBar(_ sugg: [Assistant.Suggestion]) -> some View {
        HStack(spacing: 12) {
            Image(systemName: "sparkles").font(.title2).foregroundStyle(Theme.brand)
            TextField(fil.isEmpty ? "Ex. : dimensionner une chambre froide" : "Répondre à l'IA, demander une précision…", text: $query)
                .textFieldStyle(.plain).font(.title3)
                .focused($focused)
                .onSubmit { if !fil.isEmpty { demanderIA() } else if sugg.indices.contains(selected) { perform(sugg[selected].action) } else { demanderIA() } }
                .onKeyPress(.downArrow) { selected = min(selected + 1, max(0, sugg.count - 1)); return .handled }
                .onKeyPress(.upArrow) { selected = max(selected - 1, 0); return .handled }
            if !query.isEmpty {
                Button { query = "" } label: { Image(systemName: "xmark.circle.fill").foregroundStyle(.tertiary) }.buttonStyle(.plain)
            }
        }
        .padding(.horizontal, 20).frame(height: 60)
        .background(Theme.card, in: RoundedRectangle(cornerRadius: 30, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 30, style: .continuous).strokeBorder(focused ? Theme.brand.opacity(0.6) : Theme.stroke, lineWidth: focused ? 2 : 1))
        .shadow(color: .black.opacity(0.07), radius: 14, y: 5)
    }

    private var examples: some View {
        VStack(alignment: .leading, spacing: 10) {
            Text("Essayez").font(.subheadline.weight(.semibold)).foregroundStyle(.secondary)
            FlowLayout(spacing: 8) {
                ForEach(Assistant.examples, id: \.text) { e in
                    Button { query = e.text } label: {
                        Label(e.text, systemImage: e.symbol).font(.callout)
                            .padding(.horizontal, 13).padding(.vertical, 8)
                            .background(Theme.card, in: Capsule())
                            .overlay(Capsule().strokeBorder(Theme.stroke))
                    }
                    .buttonStyle(.plain)
                }
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
    }

    private var recents: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text("Repris récemment").font(.subheadline.weight(.semibold)).foregroundStyle(.secondary)
            ForEach(store.recents.prefix(4).compactMap { Catalog.calculator($0) }, id: \.id) { c in
                SuggestionRow(s: .init(title: c.title, detail: c.category.name, symbol: c.category.symbol, categoryID: c.category.id, action: .open(c.id)), active: false) {
                    perform(.open(c.id))
                }
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(.top, 8)
    }
}

struct SuggestionRow: View {
    let s: Assistant.Suggestion
    let active: Bool
    let action: () -> Void
    @State private var hover = false

    var body: some View {
        let tint = s.categoryID.isEmpty ? Theme.brand : Theme.tint(s.categoryID)
        Button(action: action) {
            HStack(spacing: 13) {
                IconTile(symbol: s.symbol, tint: tint, size: 36)
                VStack(alignment: .leading, spacing: 2) {
                    Text(s.title).font(.body.weight(.semibold)).foregroundStyle(.primary)
                    Text(s.detail).font(.callout).foregroundStyle(.secondary).lineLimit(1)
                }
                Spacer(minLength: 0)
                Image(systemName: active ? "return" : "chevron.right").font(.callout).foregroundStyle(.tertiary)
            }
            .padding(.horizontal, 14).padding(.vertical, 10)
            .background((active || hover) ? tint.opacity(0.10) : Theme.card, in: RoundedRectangle(cornerRadius: 12, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 12, style: .continuous).strokeBorder(active ? tint.opacity(0.45) : Theme.stroke))
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .onHover { hover = $0 }
    }
}

/// Disposition en lignes qui passent à la ligne.
struct FlowLayout: Layout {
    var spacing: CGFloat = 8
    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let w = proposal.width ?? 600
        var x: CGFloat = 0, y: CGFloat = 0, row: CGFloat = 0
        for v in subviews {
            let s = v.sizeThatFits(.unspecified)
            if x + s.width > w, x > 0 { x = 0; y += row + spacing; row = 0 }
            x += s.width + spacing; row = max(row, s.height)
        }
        return CGSize(width: w, height: y + row)
    }
    func placeSubviews(in b: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        var x = b.minX, y = b.minY, row: CGFloat = 0
        for v in subviews {
            let s = v.sizeThatFits(.unspecified)
            if x + s.width > b.maxX, x > b.minX { x = b.minX; y += row + spacing; row = 0 }
            v.place(at: CGPoint(x: x, y: y), proposal: .unspecified)
            x += s.width + spacing; row = max(row, s.height)
        }
    }
}

// MARK: - Profil

struct ProfileForm: View {
    @EnvironmentObject var store: Store
    let onboarding: Bool
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        Form {
            if onboarding {
                Section {
                    VStack(alignment: .leading, spacing: 6) {
                        Text("Bienvenue dans Virex").font(.title2.bold())
                        Text("Renseignez votre identité : elle signe vos notes de calcul. L'entreprise est facultative. Tout reste sur ce Mac.")
                            .foregroundStyle(.secondary)
                    }.padding(.vertical, 4)
                }
            }
            Section("Vous (obligatoire)") {
                TextField("Prénom *", text: $store.profile.firstName)
                TextField("Nom *", text: $store.profile.lastName)
                TextField("E-mail *", text: $store.profile.email)
                TextField("Fonction", text: $store.profile.jobTitle, prompt: Text("Ex. : technicien de maintenance"))
                TextField("Téléphone", text: $store.profile.phone)
            }
            Section {
                Toggle("Je travaille pour une entreprise", isOn: $store.profile.hasCompany)
                if store.profile.hasCompany {
                    TextField("Raison sociale", text: $store.company.name, prompt: Text("Ex. : Engie Solutions"))
                    TextField("Métier · agence", text: $store.company.trade)
                    TextField("Adresse", text: $store.company.address)
                    TextField("SIRET", text: $store.company.siret)
                    TextField("Téléphone de l'entreprise", text: $store.company.phone)
                    TextField("E-mail de l'entreprise", text: $store.company.email)
                    HStack {
                        if let d = store.company.logoPNG, let img = NSImage(data: d) {
                            Image(nsImage: img).resizable().scaledToFit().frame(height: 40)
                        } else { Text("Logo").foregroundStyle(.secondary) }
                        Spacer()
                        Button("Choisir…") { pickLogo() }
                        if store.company.logoPNG != nil { Button("Retirer") { store.company.logoPNG = nil } }
                    }
                }
            } header: { Text("Entreprise (facultatif)") } footer: {
                Text(store.profile.hasCompany ? "Le nom et le logo de l'entreprise apparaissent en tête des notes." : "Sans entreprise, vos notes sont signées à votre nom.")
            }
            if onboarding {
                Section {
                    Button { dismiss() } label: { Text("Commencer").frame(maxWidth: .infinity) }
                        .buttonStyle(.borderedProminent).controlSize(.large)
                        .disabled(!store.profile.isComplete)
                }
            }
        }
        .safeAreaInset(edge: .bottom) { if !onboarding { CreditsFooter().padding(.bottom, 12) } }
        .formStyle(.grouped)
        .onAppear { if store.company.name == "Mon entreprise" { store.company.name = "" } }
    }

    private func pickLogo() {
        let p = NSOpenPanel()
        p.allowedContentTypes = [.image]
        guard p.runModal() == .OK, let url = p.url, let img = NSImage(contentsOf: url),
              let tiff = img.tiffRepresentation, let rep = NSBitmapImageRep(data: tiff),
              let png = rep.representation(using: .png, properties: [:]) else { return }
        store.company.logoPNG = png
    }
}

// MARK: - Création de projet

struct NewProjectSheet: View {
    @EnvironmentObject var store: Store
    @Environment(\.dismiss) private var dismiss
    var onCreate: (Project) -> Void
    @State private var p: Project

    init(initialKind: ProjectKind?, onCreate: @escaping (Project) -> Void) {
        var pr = Project(name: "")
        pr.kind = initialKind ?? .industriel
        _p = State(initialValue: pr)
        self.onCreate = onCreate
    }

    var body: some View {
        VStack(spacing: 0) {
            Form {
                Section {
                    Picker("Type de client", selection: $p.kind) {
                        ForEach(ProjectKind.allCases) { Label($0.label, systemImage: $0.symbol).tag($0) }
                    }
                    .pickerStyle(.segmented)
                    TextField("Nom du projet *", text: $p.name, prompt: Text(p.kind == .particulier ? "Ex. : Rénovation maison Dupont" : "Ex. : Chambre froide atelier 3"))
                } header: { Text("Nouveau projet").font(.title2.bold()).foregroundStyle(.primary).padding(.bottom, 6) }

                if p.kind == .particulier {
                    Section("Client particulier") {
                        TextField("Nom du client", text: $p.contactName, prompt: Text("Ex. : M. et Mme Dupont"))
                        TextField("Bien concerné", text: $p.property, prompt: Text("Ex. : maison de 120 m², appartement…"))
                        TextField("Adresse", text: $p.site)
                        TextField("Téléphone", text: $p.contactPhone)
                        TextField("E-mail", text: $p.contactEmail)
                    }
                } else {
                    Section(p.kind == .industriel ? "Site industriel" : "Établissement") {
                        TextField("Entreprise cliente", text: $p.clientCompany, prompt: Text("Ex. : Tatoin Industrie"))
                        TextField("Adresse du site", text: $p.site)
                    }
                    Section("Responsable côté client") {
                        TextField("Nom", text: $p.contactName, prompt: Text("Ex. : Enzo Demailli"))
                        TextField("Fonction", text: $p.contactRole, prompt: Text("Ex. : responsable maintenance"))
                        TextField("Téléphone", text: $p.contactPhone)
                        TextField("E-mail", text: $p.contactEmail)
                    }
                }
            }
            .formStyle(.grouped)
            HStack {
                Spacer()
                Button("Annuler") { dismiss() }.keyboardShortcut(.cancelAction)
                Button("Créer le projet") {
                    p.name = p.name.trimmingCharacters(in: .whitespaces)
                    p.client = p.kind == .particulier ? p.contactName : p.clientCompany
                    store.projects.append(p)
                    onCreate(p)
                    dismiss()
                }
                .buttonStyle(.borderedProminent).keyboardShortcut(.defaultAction)
                .disabled(p.name.trimmingCharacters(in: .whitespaces).isEmpty)
            }
            .padding(16)
        }
        .frame(width: 560, height: 600)
    }
}

/// Aperçu de l'accueil avec une demande déjà tapée (captures de contrôle).
struct AssistantPreview: View {
    var body: some View {
        let s = Assistant.suggestions(for: "dimentionner une chambre froide")
        VStack(spacing: 6) { ForEach(Array(s.enumerated()), id: \.element.id) { k, x in SuggestionRow(s: x, active: k == 0) {} } }
            .padding(30).background(Theme.page)
    }
}

/// Mention des auteurs, discrète, en bas des pages.
struct CreditsFooter: View {
    var body: some View {
        VStack(spacing: 3) {
            Text("Virex — " + Theme.slogan.prefix(1).lowercased() + Theme.slogan.dropFirst()).font(.caption.weight(.semibold))
            Text("Créé par \(Credits.authors) · \(Credits.school)").font(.caption)
        }
        .foregroundStyle(.secondary)
        .multilineTextAlignment(.center)
        .frame(maxWidth: .infinity)
        .padding(.top, 10)
    }
}
