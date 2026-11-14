import SwiftUI
import AppKit

/// `CalculLibre --snapshot <dossier> [--dark] [id de calculateur…]` : rend les écrans de l'app en PNG, hors écran.
/// Sert à contrôler le rendu sans ouvrir l'app. Aucune donnée de l'utilisateur n'est lue ni modifiée.
enum Snapshot {
    @MainActor static var active = false
    private final class OffscreenWindow: NSWindow {
        override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect { frameRect }
    }

    @MainActor static func runIfRequested() {
        let args = CommandLine.arguments
        guard let k = args.firstIndex(of: "--snapshot"), k + 1 < args.count else { return }
        active = true
        let dir = URL(fileURLWithPath: args[k + 1])
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        let dark = args.contains("--dark")
        let ids = args.dropFirst(k + 2).filter { !$0.hasPrefix("--") }
        let app = NSApplication.shared
        app.setActivationPolicy(.accessory)
        let store = Store(inMemory: true)
        store.recents = ["froid.chambre-detail", "chauf.vase-expansion", "elec.chute-tension"]
        store.favorites = ["froid.chambre-detail"]
        store.profile = Profile(firstName: "Thomas", lastName: "Rat", jobTitle: "Technicien de maintenance", email: "t.fr", phone: "", hasCompany: true)
        store.company.name = "Engie Solutions"
        var pr = Project(name: "Chambre froide atelier 3"); pr.clientCompany = "Tatoin Industrie"; pr.contactName = "Enzo Demailli"; pr.contactRole = "responsable maintenance"
        store.projects = [pr]
        let appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
        let suffix = dark ? "-sombre" : ""

        func shoot<V: View>(_ name: String, size: CGSize?, _ view: V) {
            let host = NSHostingView(rootView: view.environmentObject(store))
            host.appearance = appearance
            let sz = size ?? host.fittingSize
            let win = OffscreenWindow(contentRect: NSRect(x: -30000, y: -30000, width: sz.width, height: sz.height),
                                      styleMask: size == nil ? [.borderless] : [.titled, .closable, .resizable, .fullSizeContentView],
                                      backing: .buffered, defer: false)
            win.appearance = appearance
            win.contentView = host
            win.setFrame(NSRect(x: -30000, y: -30000, width: sz.width, height: sz.height), display: true)
            win.orderFrontRegardless()
            RunLoop.main.run(until: Date().addingTimeInterval(1.0))
            let target: NSView = win.contentView?.superview ?? host
            target.layoutSubtreeIfNeeded()
            if let rep = target.bitmapImageRepForCachingDisplay(in: target.bounds) {
                target.cacheDisplay(in: target.bounds, to: rep)
                if let png = rep.representation(using: .png, properties: [:]) {
                    try? png.write(to: dir.appendingPathComponent(name + suffix + ".png"))
                    print("écrit \(name + suffix).png (\(Int(target.bounds.width))×\(Int(target.bounds.height)))")
                }
            }
            win.orderOut(nil)
        }

        let window = CGSize(width: 1400, height: 880)
        if ids.isEmpty {
            shoot("accueil", size: window, RootView(initialSidebar: .home))
            shoot("domaine", size: window, RootView(initialSidebar: .category("froid")))
            shoot("projet", size: window, RootView(initialSidebar: .project(pr.id)))
            shoot("profil", size: window, RootView(initialSidebar: .profile))
            shoot("assistant", size: nil, AssistantPreview().frame(width: 900, height: 700))
        }
        for id in ids.isEmpty ? ["froid.chambre-detail"] : Array(ids) {
            guard let c = Catalog.calculator(id) else { print("inconnu : \(id)"); continue }
            shoot("calc-" + id, size: window, RootView(initialSidebar: .category(c.category.id), initialPath: [CalcRoute(calcID: id)]))
            let inp = Inputs(values: c.defaults, fields: c.fields)
            shoot("resultats-" + id, size: nil,
                  ResultColumn(calculator: c, result: c.compute(inp)).padding(20).frame(width: 760).background(Theme.page))
            shoot("saisie-" + id, size: nil,
                  InputColumn(calculator: c, inputs: inp, values: .constant(c.defaults), collapsed: .constant(Set(c.collapsedGroups)))
                    .padding(20).frame(width: 430).background(Theme.page))
        }
        exit(0)
    }
}
