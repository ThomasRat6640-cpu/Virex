import SwiftUI
import AppKit

// MARK: - Accueil

struct HomeView: View {
    @EnvironmentObject var store: Store
    var openCategory: (String) -> Void
    var open: (String) -> Void

    private let columns = [GridItem(.adaptive(minimum: 250, maximum: 420), spacing: 14)]

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 28) {
                hero
                if store.company.name == "Mon entreprise" || store.company.name.isEmpty { companyHint }
                let recents = store.recents.compactMap { Catalog.calculator($0) }
                if !recents.isEmpty {
                    VStack(alignment: .leading, spacing: 12) {
                        SectionTitle(text: "Repris récemment", symbol: "clock.arrow.circlepath")
                        LazyVGrid(columns: [GridItem(.adaptive(minimum: 260, maximum: 420), spacing: 12)], spacing: 12) {
                            ForEach(recents.prefix(6), id: \.id) { c in RecentCard(calculator: c) { open(c.id) } }
                        }
                    }
                }
                ForEach(Theme.poles, id: \.self) { pole in
                    let cats = Cat.all.filter { $0.pole == pole && !Catalog.inCategory($0).isEmpty }
                    if !cats.isEmpty {
                        VStack(alignment: .leading, spacing: 12) {
                            SectionTitle(text: pole)
                            LazyVGrid(columns: columns, spacing: 14) {
                                ForEach(cats) { c in CategoryCard(category: c) { openCategory(c.id) } }
                            }
                        }
                    }
                }
                footer
            }
            .padding(.horizontal, 30).padding(.vertical, 26)
            .frame(maxWidth: 1240, alignment: .leading)
            .frame(maxWidth: .infinity)
        }
        .background(Theme.page)
        .navigationTitle("Accueil")
    }

    private var hero: some View {
        HStack(alignment: .center, spacing: 20) {
            IconTile(symbol: "function", tint: Theme.brand, size: 76)
            VStack(alignment: .leading, spacing: 6) {
                Text("CalculLibre").font(.system(size: 36, weight: .bold, design: .rounded))
                Text("Les calculs du bâtiment, avec une note de calcul prête à imprimer.")
                    .font(.title3).foregroundStyle(.secondary)
                HStack(spacing: 8) {
                    Chip(text: "\(Catalog.all.count) calculateurs", symbol: "square.grid.2x2")
                    Chip(text: "Gratuit, sans compte", symbol: "gift")
                    Chip(text: "Calculs faits sur ce Mac", symbol: "lock")
                }
                .padding(.top, 4)
            }
            Spacer(minLength: 0)
        }
        .padding(24)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(
            LinearGradient(colors: [Theme.brand.opacity(0.16), Theme.brand.opacity(0.04)], startPoint: .topLeading, endPoint: .bottomTrailing),
            in: RoundedRectangle(cornerRadius: 20, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 20, style: .continuous).strokeBorder(Theme.brand.opacity(0.18)))
    }

    private var companyHint: some View {
        HStack(spacing: 14) {
            Image(systemName: "building.2.crop.circle").font(.system(size: 28)).foregroundStyle(Theme.brand)
            VStack(alignment: .leading, spacing: 2) {
                Text("Ajoutez le nom et le logo de votre entreprise").font(.headline)
                Text("Ils apparaîtront en tête de toutes vos notes de calcul.").font(.callout).foregroundStyle(.secondary)
            }
            Spacer()
            SettingsLink { Text("Renseigner") }.controlSize(.large)
        }
        .card()
    }

    private var footer: some View {
        Text("Les résultats sont des aides au dimensionnement. Ils restent sous la responsabilité de la personne qui les utilise. Pour un calcul réglementaire opposable, faites valider par un bureau d'études.")
            .font(.caption).foregroundStyle(.tertiary)
            .frame(maxWidth: 760, alignment: .leading)
            .padding(.top, 4)
    }
}

struct CategoryCard: View {
    let category: Category
    let action: () -> Void

    var body: some View {
        let calcs = Catalog.inCategory(category)
        HoverCard(tint: category.tint, action: action) {
            VStack(alignment: .leading, spacing: 12) {
                HStack(spacing: 12) {
                    IconTile(symbol: category.symbol, tint: category.tint, size: 44)
                    VStack(alignment: .leading, spacing: 1) {
                        Text(category.name).font(.headline)
                        Text("\(calcs.count) calculateur\(calcs.count > 1 ? "s" : "")").font(.subheadline).foregroundStyle(.secondary)
                    }
                    Spacer(minLength: 0)
                    Image(systemName: "chevron.right").font(.footnote.weight(.semibold)).foregroundStyle(.tertiary)
                }
                VStack(alignment: .leading, spacing: 3) {
                    ForEach(calcs.prefix(3), id: \.id) { c in
                        Text("· " + c.title).font(.callout).foregroundStyle(.secondary).lineLimit(1)
                    }
                    if calcs.count > 3 { Text("et \(calcs.count - 3) de plus").font(.callout).foregroundStyle(.tertiary) }
                }
            }
        }
    }
}

struct RecentCard: View {
    let calculator: any Calculator
    let action: () -> Void
    var body: some View {
        HoverCard(tint: calculator.category.tint, action: action) {
            HStack(spacing: 12) {
                IconTile(symbol: calculator.category.symbol, tint: calculator.category.tint, size: 34)
                VStack(alignment: .leading, spacing: 1) {
                    Text(calculator.title).font(.callout.weight(.semibold)).lineLimit(1)
                    Text(calculator.category.name).font(.caption).foregroundStyle(.secondary)
                }
                Spacer(minLength: 0)
            }
        }
    }
}

// MARK: - Liste de calculateurs (domaine, recherche, favoris)

struct CalculatorGridPage: View {
    let title: String
    let subtitle: String?
    let symbol: String
    let tint: Color
    let calculators: [any Calculator]
    let showCategory: Bool
    let emptyText: String
    var open: (String) -> Void

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                HStack(spacing: 16) {
                    IconTile(symbol: symbol, tint: tint, size: 58)
                    VStack(alignment: .leading, spacing: 2) {
                        if let subtitle { Text(subtitle.uppercased()).font(.caption.weight(.semibold)).foregroundStyle(.secondary).kerning(0.6) }
                        Text(title).font(.system(size: 28, weight: .bold, design: .rounded))
                        Text("\(calculators.count) calculateur\(calculators.count > 1 ? "s" : "")").font(.callout).foregroundStyle(.secondary)
                    }
                }
                if calculators.isEmpty {
                    Text(emptyText).font(.title3).foregroundStyle(.secondary).padding(.top, 20)
                } else {
                    LazyVGrid(columns: [GridItem(.adaptive(minimum: 300, maximum: 520), spacing: 14)], spacing: 14) {
                        ForEach(calculators, id: \.id) { c in
                            CalculatorCard(calculator: c, showCategory: showCategory) { open(c.id) }
                        }
                    }
                }
            }
            .padding(.horizontal, 30).padding(.vertical, 26)
            .frame(maxWidth: 1240, alignment: .leading)
            .frame(maxWidth: .infinity)
        }
        .background(Theme.page)
        .navigationTitle(title)
    }
}

struct CalculatorCard: View {
    @EnvironmentObject var store: Store
    let calculator: any Calculator
    let showCategory: Bool
    let action: () -> Void

    var body: some View {
        let tint = calculator.category.tint
        HoverCard(tint: tint, action: action) {
            VStack(alignment: .leading, spacing: 8) {
                HStack(alignment: .top, spacing: 10) {
                    if showCategory { IconTile(symbol: calculator.category.symbol, tint: tint, size: 30) }
                    Text(calculator.title).font(.headline).multilineTextAlignment(.leading)
                    Spacer(minLength: 0)
                    if store.isFavorite(calculator.id) { Image(systemName: "star.fill").font(.footnote).foregroundStyle(Theme.warn) }
                }
                Text(calculator.summary).font(.callout).foregroundStyle(.secondary)
                    .lineLimit(3).multilineTextAlignment(.leading)
                    .frame(maxWidth: .infinity, minHeight: 50, alignment: .topLeading)
                HStack {
                    if let ref = calculator.references.first { Chip(text: shortRef(ref), symbol: "book.closed") }
                    Spacer(minLength: 0)
                    Text("Ouvrir").font(.callout.weight(.semibold)).foregroundStyle(tint)
                    Image(systemName: "arrow.right").font(.footnote.weight(.semibold)).foregroundStyle(tint)
                }
            }
        }
    }

    /// Début de la référence (avant le premier détail entre parenthèses ou les deux-points).
    private func shortRef(_ s: String) -> String {
        var t = s
        for sep in [" (", " :", " §", " —"] { if let r = t.range(of: sep) { t = String(t[..<r.lowerBound]) } }
        return t.count > 38 ? String(t.prefix(36)) + "…" : t
    }
}

// MARK: - Projet

struct ProjectView: View {
    @EnvironmentObject var store: Store
    let project: Project
    var open: (SavedCalc) -> Void

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 20) {
                HStack(spacing: 16) {
                    IconTile(symbol: "folder.fill", tint: Theme.brand, size: 58)
                    VStack(alignment: .leading, spacing: 2) {
                        Text("PROJET").font(.caption.weight(.semibold)).foregroundStyle(.secondary).kerning(0.6)
                        Text(project.name).font(.system(size: 28, weight: .bold, design: .rounded))
                        Text("\(project.calcs.count) calcul\(project.calcs.count > 1 ? "s" : "") enregistré\(project.calcs.count > 1 ? "s" : "")")
                            .font(.callout).foregroundStyle(.secondary)
                    }
                }
                VStack(alignment: .leading, spacing: 10) {
                    Text("Affaire").font(.headline)
                    LabeledContent("Client") { TextField("Nom du client", text: binding(\.client)).textFieldStyle(.roundedBorder) }
                    LabeledContent("Chantier") { TextField("Adresse du chantier", text: binding(\.site)).textFieldStyle(.roundedBorder) }
                }
                .card()
                if project.calcs.isEmpty {
                    Text("Aucun calcul pour l'instant. Ouvrez un calculateur, puis cliquez sur « Enregistrer » dans la barre d'outils.")
                        .font(.title3).foregroundStyle(.secondary)
                } else {
                    LazyVGrid(columns: [GridItem(.adaptive(minimum: 300, maximum: 520), spacing: 14)], spacing: 14) {
                        ForEach(project.calcs) { c in
                            let calc = Catalog.calculator(c.calculatorID)
                            HoverCard(tint: calc?.category.tint ?? Theme.brand, action: { open(c) }) {
                                HStack(spacing: 12) {
                                    IconTile(symbol: calc?.category.symbol ?? "function", tint: calc?.category.tint ?? Theme.brand, size: 38)
                                    VStack(alignment: .leading, spacing: 2) {
                                        Text(c.title).font(.headline).lineLimit(1)
                                        Text(calc?.title ?? c.calculatorID).font(.callout).foregroundStyle(.secondary).lineLimit(1)
                                        Text("Indice \(c.indice) · \(c.date.formatted(date: .abbreviated, time: .omitted))")
                                            .font(.caption).foregroundStyle(.tertiary)
                                    }
                                    Spacer(minLength: 0)
                                }
                            }
                            .contextMenu {
                                Button("Dupliquer (variante)") { duplicate(c) }
                                Button("Supprimer", role: .destructive) { delete(c) }
                            }
                        }
                    }
                    Text("Clic droit sur un calcul pour le dupliquer ou le supprimer.").font(.caption).foregroundStyle(.tertiary)
                }
            }
            .padding(.horizontal, 30).padding(.vertical, 26)
            .frame(maxWidth: 1240, alignment: .leading)
            .frame(maxWidth: .infinity)
        }
        .background(Theme.page)
        .navigationTitle(project.name)
    }

    private func binding(_ kp: WritableKeyPath<Project, String>) -> Binding<String> {
        Binding(get: { store.project(project.id)?[keyPath: kp] ?? "" }, set: { v in
            if let i = store.projects.firstIndex(where: { $0.id == project.id }) { store.projects[i][keyPath: kp] = v }
        })
    }
    private func duplicate(_ c: SavedCalc) {
        var d = c; d.id = UUID(); d.title += " (variante)"; d.date = Date()
        store.save(calc: d, in: project.id)
    }
    private func delete(_ c: SavedCalc) {
        if let i = store.projects.firstIndex(where: { $0.id == project.id }) {
            store.projects[i].calcs.removeAll { $0.id == c.id }
        }
    }
}
