import SwiftUI
import AppKit

// MARK: - Colonne de résultats

struct ResultColumn: View {
    let calculator: any Calculator
    let result: CalcResult

    var body: some View {
        let tint = calculator.category.tint
        VStack(alignment: .leading, spacing: 16) {
            if let e = result.error {
                HStack(alignment: .top, spacing: 12) {
                    Image(systemName: "exclamationmark.octagon.fill").font(.title2).foregroundStyle(Theme.fail)
                    VStack(alignment: .leading, spacing: 3) {
                        Text("Calcul impossible").font(.headline)
                        Text(e).font(.callout).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
                    }
                    Spacer(minLength: 0)
                }
                .padding(16)
                .background(Theme.fail.opacity(0.10), in: RoundedRectangle(cornerRadius: 14, style: .continuous))
                .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).strokeBorder(Theme.fail.opacity(0.35)))
            } else {
                HeroCard(result: result, tint: tint)
                let others = result.keyResults.filter { !$0.highlight }
                if !others.isEmpty {
                    LazyVGrid(columns: [GridItem(.adaptive(minimum: 190, maximum: 400), spacing: 10)], spacing: 10) {
                        ForEach(Array(others.enumerated()), id: \.offset) { _, k in KeyResultCard(k: k) }
                    }
                }
                if !result.checks.isEmpty { ChecksCard(checks: result.checks) }
                ForEach(Array(result.figures.enumerated()), id: \.offset) { _, f in FigureCard(figure: f) }
                ForEach(Array(result.charts.enumerated()), id: \.offset) { _, c in ChartCard(chart: c) }
                ForEach(Array(result.tables.enumerated()), id: \.offset) { _, t in TableCard(table: t, tint: tint) }
                if !result.steps.isEmpty { StepsCard(steps: result.steps, tint: tint) }
                if !result.notes.isEmpty { NotesCard(notes: result.notes) }
            }
            ReferencesCard(calculator: calculator)
        }
    }
}

/// Résultat principal, en grand, avec le statut.
struct HeroCard: View {
    let result: CalcResult
    let tint: Color

    var body: some View {
        let heroes = result.keyResults.filter(\.highlight).isEmpty ? Array(result.keyResults.prefix(1)) : result.keyResults.filter(\.highlight)
        VStack(alignment: .leading, spacing: 12) {
            HStack(alignment: .top) {
                Text("RÉSULTAT").font(.caption.weight(.bold)).foregroundStyle(tint).kerning(0.8)
                Spacer()
                if !result.checks.isEmpty { StatusBadge(status: result.globalStatus, large: true) }
            }
            ForEach(Array(heroes.enumerated()), id: \.offset) { _, k in
                VStack(alignment: .leading, spacing: 1) {
                    Text(k.label).font(.callout).foregroundStyle(.secondary)
                    HStack(alignment: .firstTextBaseline, spacing: 7) {
                        Text(k.value)
                            .font(.system(size: k.value.count > 12 ? 26 : 40, weight: .bold, design: .rounded))
                            .monospacedDigit()
                            .foregroundStyle(tint)
                            .minimumScaleFactor(0.6).lineLimit(2)
                        if !k.unit.isEmpty {
                            Text(k.unit).font(.system(size: 17, weight: .semibold, design: .rounded)).foregroundStyle(.secondary).lineLimit(2)
                        }
                    }
                    .textSelection(.enabled)
                }
            }
        }
        .padding(18)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(Theme.card, in: RoundedRectangle(cornerRadius: 16, style: .continuous))
        .background(alignment: .leading) {
            RoundedRectangle(cornerRadius: 16, style: .continuous).fill(tint.opacity(0.10))
        }
        .overlay(RoundedRectangle(cornerRadius: 16, style: .continuous).strokeBorder(tint.opacity(0.35), lineWidth: 1.2))
        .shadow(color: tint.opacity(0.12), radius: 8, y: 3)
    }
}

struct KeyResultCard: View {
    let k: KeyResult
    var body: some View {
        VStack(alignment: .leading, spacing: 3) {
            Text(k.label).font(.caption).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
            HStack(alignment: .firstTextBaseline, spacing: 4) {
                Text(k.value).font(.system(size: 19, weight: .semibold, design: .rounded)).monospacedDigit()
                if !k.unit.isEmpty { Text(k.unit).font(.callout).foregroundStyle(.secondary) }
            }
            .lineLimit(2).minimumScaleFactor(0.7)
            .textSelection(.enabled)
        }
        .frame(maxWidth: .infinity, minHeight: 44, alignment: .topLeading)
        .card(padding: 12, radius: 12)
    }
}

struct ChecksCard: View {
    let checks: [Check]
    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            CardTitle(text: "Vérifications", symbol: "checklist")
            VStack(spacing: 6) {
                ForEach(Array(checks.enumerated()), id: \.offset) { _, c in
                    HStack(alignment: .center, spacing: 10) {
                        Image(systemName: Theme.statusIcon(c.status)).font(.body).foregroundStyle(Theme.status(c.status))
                        Text(c.label).font(.callout).fixedSize(horizontal: false, vertical: true)
                        Spacer(minLength: 8)
                        VStack(alignment: .trailing, spacing: 0) {
                            Text(c.computed).font(.callout.weight(.semibold)).monospacedDigit()
                            Text(c.limit).font(.caption).foregroundStyle(.secondary).monospacedDigit()
                        }
                        .multilineTextAlignment(.trailing)
                    }
                    .padding(.horizontal, 10).padding(.vertical, 7)
                    .background(c.status == .ok || c.status == .info ? Theme.zebra : Theme.status(c.status).opacity(0.12),
                                in: RoundedRectangle(cornerRadius: 8, style: .continuous))
                }
            }
        }
        .card()
    }
}

struct CardTitle: View {
    let text: String
    var symbol: String? = nil
    var body: some View {
        HStack(spacing: 7) {
            if let symbol { Image(systemName: symbol).foregroundStyle(.secondary) }
            Text(text).font(.headline)
        }
    }
}

struct FigureCard: View {
    let figure: Figure
    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            CardTitle(text: figure.title, symbol: "pencil.and.ruler")
            Image(nsImage: figure.image())
                .resizable()
                .aspectRatio(figure.aspect, contentMode: .fit)
                .clipShape(RoundedRectangle(cornerRadius: 8, style: .continuous))
                .overlay(RoundedRectangle(cornerRadius: 8, style: .continuous).strokeBorder(Theme.stroke))
            ForEach(figure.legend, id: \.self) { l in
                Text(l).font(.caption).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
            }
        }
        .card()
    }
}

struct ChartCard: View {
    let chart: PsychroChart
    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            CardTitle(text: chart.title, symbol: "chart.xyaxis.line")
            Image(nsImage: PsychroRenderer.image(chart))
                .resizable()
                .aspectRatio(PsychroRenderer.imageSize.width / PsychroRenderer.imageSize.height, contentMode: .fit)
                .clipShape(RoundedRectangle(cornerRadius: 8, style: .continuous))
                .overlay(RoundedRectangle(cornerRadius: 8, style: .continuous).strokeBorder(Theme.stroke))
            VStack(alignment: .leading, spacing: 3) {
                ForEach(Array(PsychroRenderer.legend(chart).enumerated()), id: \.offset) { k, l in
                    HStack(alignment: .firstTextBaseline, spacing: 6) {
                        Circle().fill(Color(nsColor: PsychroRenderer.color(k))).frame(width: 8, height: 8)
                        Text(l).font(.callout.monospacedDigit()).fixedSize(horizontal: false, vertical: true)
                    }
                }
            }
            .textSelection(.enabled)
        }
        .card()
    }
}

struct TableCard: View {
    let table: ResultTable
    let tint: Color

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            if !table.title.isEmpty { CardTitle(text: table.title, symbol: "tablecells") }
            ViewThatFits(in: .horizontal) {
                grid
                ScrollView(.horizontal) { grid.fixedSize(horizontal: true, vertical: false) }
            }
        }
        .card()
    }

    private var grid: some View {
        Grid(alignment: .leading, horizontalSpacing: 0, verticalSpacing: 0) {
            GridRow {
                ForEach(Array(table.headers.enumerated()), id: \.offset) { _, h in
                    Text(h).font(.caption.weight(.semibold)).foregroundStyle(.secondary)
                        .lineLimit(2).fixedSize(horizontal: false, vertical: true)   // libellé complet (unité longue) sur deux lignes
                        .padding(.horizontal, 9).padding(.vertical, 6)
                        .frame(maxWidth: .infinity, alignment: .leading)
                }
            }
            Divider().gridCellUnsizedAxes(.horizontal)
            ForEach(Array(table.rows.enumerated()), id: \.offset) { i, row in
                let hl = table.highlightRow == i
                GridRow {
                    ForEach(Array(table.headers.indices), id: \.self) { ci in
                        Text(ci < row.count ? row[ci] : "")
                            .font(.callout.monospacedDigit())
                            .fontWeight(hl ? .semibold : .regular)
                            .foregroundStyle(hl ? AnyShapeStyle(tint) : AnyShapeStyle(.primary))
                            .padding(.horizontal, 9).padding(.vertical, 5.5)
                            .frame(maxWidth: .infinity, alignment: .leading)
                            .background(hl ? tint.opacity(0.11) : (i % 2 == 1 ? Theme.zebra : Color.clear))
                    }
                }
            }
        }
        .textSelection(.enabled)
        .clipShape(RoundedRectangle(cornerRadius: 8, style: .continuous))
    }
}

struct StepsCard: View {
    let steps: [Step]
    let tint: Color
    @State private var open = false

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            Button { withAnimation(.easeOut(duration: 0.15)) { open.toggle() } } label: {
                HStack {
                    CardTitle(text: "Détail du calcul", symbol: "function")
                    Text("\(steps.count) étape\(steps.count > 1 ? "s" : "")").font(.callout).foregroundStyle(.secondary)
                    Spacer()
                    Text(open ? "Masquer" : "Afficher").font(.callout).foregroundStyle(tint)
                    Image(systemName: "chevron.down").font(.caption.weight(.bold)).foregroundStyle(tint).rotationEffect(.degrees(open ? 180 : 0))
                }
                .contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            if open {
                VStack(alignment: .leading, spacing: 12) {
                    ForEach(Array(steps.enumerated()), id: \.offset) { k, s in
                        HStack(alignment: .top, spacing: 10) {
                            Text("\(k + 1)").font(.caption.weight(.bold)).foregroundStyle(.white)
                                .frame(width: 20, height: 20).background(tint, in: Circle())
                            VStack(alignment: .leading, spacing: 4) {
                                Text(s.label).font(.callout.weight(.semibold)).fixedSize(horizontal: false, vertical: true)
                                VStack(alignment: .leading, spacing: 3) {
                                    Text(s.formula).foregroundStyle(.secondary)
                                    if !s.substituted.isEmpty { Text(s.substituted) }
                                    if !s.result.isEmpty { Text(s.result).fontWeight(.bold) }
                                }
                                .font(.system(.callout, design: .monospaced))
                                .fixedSize(horizontal: false, vertical: true)
                                .padding(9)
                                .frame(maxWidth: .infinity, alignment: .leading)
                                .background(Theme.field, in: RoundedRectangle(cornerRadius: 8, style: .continuous))
                            }
                        }
                    }
                }
                .textSelection(.enabled)
                .padding(.top, 14)
            }
        }
        .card()
    }
}

struct NotesCard: View {
    let notes: [String]
    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            CardTitle(text: "À savoir", symbol: "lightbulb")
            ForEach(notes, id: \.self) { n in
                HStack(alignment: .firstTextBaseline, spacing: 8) {
                    Circle().fill(Color.secondary.opacity(0.6)).frame(width: 5, height: 5).alignmentGuide(.firstTextBaseline) { $0[.bottom] + 3 }
                    Text(n).font(.callout).fixedSize(horizontal: false, vertical: true)
                }
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .card()
    }
}

struct ReferencesCard: View {
    let calculator: any Calculator
    @State private var open = false

    var body: some View {
        if !calculator.references.isEmpty || !calculator.limits.isEmpty {
            VStack(alignment: .leading, spacing: 0) {
                Button { withAnimation(.easeOut(duration: 0.15)) { open.toggle() } } label: {
                    HStack {
                        CardTitle(text: "Normes et limites de validité", symbol: "book.closed")
                        Spacer()
                        Image(systemName: "chevron.down").font(.caption.weight(.bold)).foregroundStyle(.secondary).rotationEffect(.degrees(open ? 180 : 0))
                    }
                    .contentShape(Rectangle())
                }
                .buttonStyle(.plain)
                if open {
                    VStack(alignment: .leading, spacing: 6) {
                        if !calculator.references.isEmpty {
                            Text("Références").font(.callout.weight(.semibold)).padding(.top, 4)
                            ForEach(calculator.references, id: \.self) { Text("· " + $0).font(.callout).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true) }
                        }
                        if !calculator.limits.isEmpty {
                            Text("Limites").font(.callout.weight(.semibold)).padding(.top, 6)
                            ForEach(calculator.limits, id: \.self) { Text("· " + $0).font(.callout).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true) }
                        }
                    }
                    .textSelection(.enabled)
                    .padding(.top, 10)
                }
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            .card()
        }
    }
}
