import SwiftUI
import AppKit

// MARK: - Couleurs et styles communs

enum Theme {
    private static func dynamic(light: NSColor, dark: NSColor) -> Color {
        Color(nsColor: NSColor(name: nil) { ap in
            ap.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua ? dark : light
        })
    }

    /// Fond des pages.
    // Charte Virex : brun du logo (#4A382B), crème (#F5EFE6), accent cuivre (#B07A4A).
    static let page = dynamic(light: NSColor(calibratedRed: 0.965, green: 0.945, blue: 0.918, alpha: 1),
                              dark: NSColor(calibratedRed: 0.105, green: 0.090, blue: 0.078, alpha: 1))
    /// Fond des cartes.
    static let card = dynamic(light: .white, dark: NSColor(calibratedRed: 0.165, green: 0.145, blue: 0.128, alpha: 1))
    /// Fond des champs de saisie.
    static let field = dynamic(light: NSColor(calibratedRed: 0.950, green: 0.928, blue: 0.898, alpha: 1),
                               dark: NSColor(calibratedRed: 0.225, green: 0.200, blue: 0.178, alpha: 1))
    /// Filets et contours.
    static let stroke = dynamic(light: NSColor(calibratedRed: 0.29, green: 0.22, blue: 0.17, alpha: 0.12), dark: NSColor(calibratedWhite: 1, alpha: 0.11))
    /// Bandes alternées des tableaux.
    static let zebra = dynamic(light: NSColor(calibratedWhite: 0, alpha: 0.028), dark: NSColor(calibratedWhite: 1, alpha: 0.04))

    static let ok = Color(red: 0.13, green: 0.62, blue: 0.36)
    static let warn = Color(red: 0.90, green: 0.55, blue: 0.05)
    static let fail = Color(red: 0.84, green: 0.22, blue: 0.20)
    /// Couleur principale : brun du logo, éclairci en mode sombre pour rester lisible.
    /// Logo Virex : dans l'app (Contents/Resources/virex-logo.png), sinon celui du dépôt (développement).
    static let logo: NSImage? = {
        if let u = Bundle.main.url(forResource: "virex-logo", withExtension: "png"), let i = NSImage(contentsOf: u) { return i }
        #if DEBUG
        let repo = URL(fileURLWithPath: #filePath).deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent()
        return NSImage(contentsOf: repo.appendingPathComponent("Resources/logo/virex-icon-1024.png"))
        #else
        return nil
        #endif
    }()
    static let slogan = "La première IA de dimensionnement énergétique et fluidique 100 % coupée d'internet"

    static let brand = dynamic(light: NSColor(calibratedRed: 0.290, green: 0.220, blue: 0.169, alpha: 1),
                               dark: NSColor(calibratedRed: 0.788, green: 0.635, blue: 0.478, alpha: 1))
    /// Accent cuivre, tiré du logo.
    static let accent = Color(red: 0.690, green: 0.478, blue: 0.290)
    /// Crème du logo (texte sur fond brun).
    static let cream = Color(red: 0.961, green: 0.937, blue: 0.902)

    static func status(_ s: Status) -> Color {
        switch s { case .ok: return ok; case .warning: return warn; case .fail: return fail; case .info: return .secondary }
    }
    static func statusIcon(_ s: Status) -> String {
        switch s {
        case .ok: return "checkmark.circle.fill"
        case .warning: return "exclamationmark.triangle.fill"
        case .fail: return "xmark.octagon.fill"
        case .info: return "info.circle.fill"
        }
    }

    /// Couleur d'un domaine.
    static func tint(_ categoryID: String) -> Color {
        switch categoryID {
        case "chauffage": return Color(red: 0.91, green: 0.33, blue: 0.17)
        case "ventilation": return Color(red: 0.05, green: 0.60, blue: 0.62)
        case "solaire": return Color(red: 0.97, green: 0.62, blue: 0.05)
        case "froid": return Color(red: 0.14, green: 0.53, blue: 0.93)
        case "gaz": return Color(red: 0.93, green: 0.53, blue: 0.08)
        case "plomberie": return Color(red: 0.12, green: 0.43, blue: 0.86)
        case "electricite": return Color(red: 0.90, green: 0.63, blue: 0.02)
        case "eclairage": return Color(red: 0.95, green: 0.47, blue: 0.13)
        case "beton": return Color(red: 0.40, green: 0.45, blue: 0.54)
        case "acierbois": return Color(red: 0.62, green: 0.42, blue: 0.24)
        case "mecanique": return Color(red: 0.36, green: 0.38, blue: 0.82)
        case "escaliers": return Color(red: 0.58, green: 0.36, blue: 0.80)
        case "isolation": return Color(red: 0.16, green: 0.62, blue: 0.38)
        case "acoustique": return Color(red: 0.86, green: 0.29, blue: 0.53)
        case "renovation": return Color(red: 0.78, green: 0.42, blue: 0.24)
        default: return Color(red: 0.33, green: 0.48, blue: 0.62)
        }
    }

    static var poles: [String] {
        var seen: [String] = []
        for c in Cat.all where !seen.contains(c.pole) { seen.append(c.pole) }
        return seen
    }
}

extension Category {
    var tint: Color { Theme.tint(id) }
}

// MARK: - Composants

/// Pastille carrée colorée avec un symbole.
struct IconTile: View {
    let symbol: String
    let tint: Color
    var size: CGFloat = 40

    var body: some View {
        RoundedRectangle(cornerRadius: size * 0.27, style: .continuous)
            .fill(LinearGradient(colors: [tint.opacity(0.82), tint], startPoint: .topLeading, endPoint: .bottomTrailing))
            .frame(width: size, height: size)
            .overlay(Image(systemName: symbol).font(.system(size: size * 0.46, weight: .semibold)).foregroundStyle(.white))
            .shadow(color: tint.opacity(0.28), radius: size * 0.10, y: size * 0.05)
    }
}

/// Carte : fond blanc, coins arrondis, filet discret.
struct CardStyle: ViewModifier {
    var padding: CGFloat = 16
    var radius: CGFloat = 14
    func body(content: Content) -> some View {
        content
            .padding(padding)
            .background(Theme.card, in: RoundedRectangle(cornerRadius: radius, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: radius, style: .continuous).strokeBorder(Theme.stroke))
            .shadow(color: .black.opacity(0.045), radius: 5, y: 2)
    }
}

extension View {
    func card(padding: CGFloat = 16, radius: CGFloat = 14) -> some View { modifier(CardStyle(padding: padding, radius: radius)) }
}

/// Carte cliquable avec retour visuel au survol.
struct HoverCard<Content: View>: View {
    let tint: Color
    let action: () -> Void
    @ViewBuilder var content: () -> Content
    @State private var hover = false

    var body: some View {
        Button(action: action) {
            content()
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(16)
                .background(Theme.card, in: RoundedRectangle(cornerRadius: 14, style: .continuous))
                .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous)
                    .strokeBorder(hover ? tint.opacity(0.75) : Theme.stroke, lineWidth: hover ? 1.5 : 1))
                .shadow(color: .black.opacity(hover ? 0.10 : 0.045), radius: hover ? 10 : 5, y: hover ? 4 : 2)
                .contentShape(RoundedRectangle(cornerRadius: 14, style: .continuous))
        }
        .buttonStyle(.plain)
        .onHover { hover = $0 }
        .animation(.easeOut(duration: 0.14), value: hover)
    }
}

/// Étiquette de statut.
struct StatusBadge: View {
    let status: Status
    var large = false
    var body: some View {
        Label(status.label, systemImage: Theme.statusIcon(status))
            .font(large ? .callout.weight(.semibold) : .caption.weight(.semibold))
            .padding(.horizontal, large ? 11 : 8).padding(.vertical, large ? 5 : 3)
            .foregroundStyle(status == .info ? AnyShapeStyle(.secondary) : AnyShapeStyle(Theme.status(status)))
            .background((status == .info ? Color.secondary : Theme.status(status)).opacity(0.13), in: Capsule())
    }
}

/// Petite étiquette grise (norme, domaine).
struct Chip: View {
    let text: String
    var symbol: String? = nil
    var body: some View {
        HStack(spacing: 4) {
            if let symbol { Image(systemName: symbol) }
            Text(text).lineLimit(1)
        }
        .font(.caption)
        .foregroundStyle(.secondary)
        .padding(.horizontal, 8).padding(.vertical, 3)
        .background(Theme.field, in: Capsule())
    }
}

/// Titre de section dans une page.
struct SectionTitle: View {
    let text: String
    var symbol: String? = nil
    var body: some View {
        HStack(spacing: 7) {
            if let symbol { Image(systemName: symbol).foregroundStyle(.secondary) }
            Text(text).font(.title3.weight(.semibold))
        }
    }
}
