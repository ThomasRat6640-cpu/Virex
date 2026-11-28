import SwiftUI

// Prix approximatif et matériel indispensable du photovoltaïque et de l'ombrière (travail d'Ethan, d'abord sous Windows).
// Tout le chiffrage vient du cœur (MaterielPV) ; ici on ne fait qu'afficher.

private struct EstimationPV {
    struct Ligne: Identifiable { let id: Int; let poste, designation, quantite, prix: String }
    let panneaux: Int
    let kwc, bas, haut, parWcBas, parWcHaut: Double
    let lignes: [Ligne]
    let notes: [String]

    static func euros(_ v: Double) -> String { Fmt.n(v < 100 ? v.rounded() : (v / 10).rounded() * 10, 0) + " €" }

    init?(panneaux nb: Int, puissance: Double, portiques: Int) {
        guard let r = CoreBridge.call(["op": "solaire.materiel", "panneaux": nb, "puissance": puissance, "portiques": portiques]) else { return nil }
        func d(_ o: [String: Any], _ k: String) -> Double { o[k] as? Double ?? 0 }
        panneaux = Int(d(r, "panneaux")); kwc = d(r, "kwc"); bas = d(r, "bas"); haut = d(r, "haut"); parWcBas = d(r, "parWcBas"); parWcHaut = d(r, "parWcHaut")
        lignes = ((r["lignes"] as? [[String: Any]]) ?? []).enumerated().map { k, l in
            let q = d(l, "quantite"), note = l["remarque"] as? String ?? ""
            return Ligne(id: k, poste: l["poste"] as? String ?? "",
                         designation: (l["designation"] as? String ?? "") + (note.isEmpty ? "" : " (\(note))"),
                         quantite: "\(Fmt.n(q, q == q.rounded() ? 0 : 2)) \(l["unite"] as? String ?? "")",
                         prix: d(l, "haut") <= 0 ? "-" : "\(Self.euros(d(l, "bas"))) à \(Self.euros(d(l, "haut")))")
        }
        notes = r["notes"] as? [String] ?? []
    }
}

struct TarifsPVCard: View {
    let result: CalcResult
    let puissance: Double
    @State private var liste = false

    private func entier(_ label: String) -> Int {
        Int((result.keyResults.first { $0.label == label }?.value ?? "").filter(\.isNumber)) ?? 0
    }

    var body: some View {
        if let e = EstimationPV(panneaux: entier("Nombre de panneaux"), puissance: puissance, portiques: entier("Nombre de portiques")), !e.lignes.isEmpty {
            VStack(alignment: .leading, spacing: 8) {
                Text("Prix approximatif et matériel indispensable").font(.headline)
                Text("\(EstimationPV.euros(e.bas)) à \(EstimationPV.euros(e.haut)) HT").font(.system(size: 26, weight: .bold, design: .rounded)).foregroundStyle(Theme.brand)
                Text("\(e.panneaux) panneau(x), \(Fmt.n(e.kwc, 2)) kWc - \(Fmt.n(e.parWcBas, 2)) à \(Fmt.n(e.parWcHaut, 2)) € HT par Wc, matériel et pose. Indicatif, à vérifier sur devis.")
                    .font(.callout).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
                Button { liste = true } label: { Label("Voir la liste complète et le détail des prix", systemImage: "list.bullet.rectangle") }
                    .buttonStyle(.borderedProminent).tint(Theme.brand)
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            .card(padding: 14)
            .sheet(isPresented: $liste) { TarifsPVSheet(e: e) }
        }
    }
}

private struct TarifsPVSheet: View {
    @Environment(\.dismiss) private var dismiss
    let e: EstimationPV

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text("Tarifs et matériel").font(.title2.bold())
            Text("Approximation du prix total : \(EstimationPV.euros(e.bas)) à \(EstimationPV.euros(e.haut)) hors taxes (\(e.panneaux) panneaux, \(Fmt.n(e.kwc, 2)) kWc).")
            ScrollView {
                Grid(alignment: .topLeading, horizontalSpacing: 14, verticalSpacing: 7) {
                    GridRow { Text("Poste"); Text("Matériel"); Text("Quantité"); Text("Prix (€ HT)") }.font(.callout.bold())
                    Divider()
                    ForEach(e.lignes) { l in
                        GridRow {
                            Text(l.id > 0 && e.lignes[l.id - 1].poste == l.poste ? "" : l.poste).foregroundStyle(.secondary)
                            Text(l.designation).fixedSize(horizontal: false, vertical: true)
                            Text(l.quantite)
                            Text(l.prix)
                        }.font(.callout)
                    }
                }
                .textSelection(.enabled)
                VStack(alignment: .leading, spacing: 4) {
                    ForEach(e.notes, id: \.self) { Text("• " + $0).font(.caption).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true) }
                }.frame(maxWidth: .infinity, alignment: .leading).padding(.top, 10)
            }
            HStack { Spacer(); Button("Fermer") { dismiss() }.keyboardShortcut(.cancelAction) }
        }
        .padding(22)
        .frame(width: 880, height: 640)
    }
}
