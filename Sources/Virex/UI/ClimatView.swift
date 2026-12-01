import SwiftUI

// Climat du lieu : degrés-jours et température extérieure de base de la maison. Le lieu est celui de l'adresse du
// module solaire (aucune saisie ici). Tout est calculé par le cœur (« climat.* ») ; internet ne sert qu'au
// téléchargement des données, sur demande ; ensuite le calcul marche hors ligne avec le cache du projet.

/// Lieu de la maison retenu par le module solaire.
struct LieuMaison: Codable, Equatable {
    var libelle = "", lon = 0.0, lat = 0.0, pays = "FR", departement = ""
}

struct ClimatView: View {
    @EnvironmentObject var store: Store
    /// Projet dont on lit le lieu et le cache ; nil = dernière adresse du module solaire, hors projet.
    let projectID: UUID?
    /// Cache et H d'essai (captures d'écran).
    var fichierEssai: String? = nil
    var hEssai = 0.0

    @State private var methode = "minMax"
    @State private var baseChaud = 18.0
    @State private var baseFroid = 18.0
    @State private var niveau = 99.6
    @State private var h = 0.0
    @State private var thetaI = 20.0
    @State private var sections: [(titre: String, lignes: [(String, String)])] = []
    @State private var attribution = ""
    @State private var etat = ""
    @State private var tache: Task<Void, Never>?

    private var lieu: LieuMaison? { store.project(projectID)?.lieu ?? store.lieuMaison }

    /// Un fichier de cache par projet.
    private var fichier: String {
        fichierEssai ?? FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("Virex/climat/\(projectID?.uuidString ?? "hors-projet").json").path
    }

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 14) {
                Text("Climat du lieu : DJU et température de base").font(.title2.weight(.bold))
                if let lieu {
                    entete(lieu)
                    reglages
                    if sections.isEmpty && tache == nil {
                        Text("Aucune donnée pour ce lieu. « Récupérer les données » les télécharge une fois (1991 à aujourd'hui, quelques minutes) ; ensuite tout se calcule hors ligne.")
                            .foregroundStyle(.secondary)
                    }
                    ForEach(Array(sections.enumerated()), id: \.offset) { _, s in carte(s) }
                } else {
                    Text("Aucune maison localisée. Ouvrez un calculateur solaire (photovoltaïque ou chauffe-eau solaire) et choisissez l'adresse sous la carte : elle servira ici, sans autre saisie.")
                        .foregroundStyle(.secondary)
                }
                Text(attribution.isEmpty ? "Contains modified Copernicus Climate Change Service information" : attribution)
                    .font(.caption).foregroundStyle(.secondary).textSelection(.enabled)
            }
            .padding(24)
            .frame(maxWidth: 900, alignment: .leading)
            .frame(maxWidth: .infinity, alignment: .leading)
        }
        .background(Theme.page)
        .onAppear { if hEssai > 0 { h = hEssai }; calculer() }
        .onChange(of: [methode, "\(baseChaud)", "\(baseFroid)", "\(niveau)", "\(h)", "\(thetaI)"]) { calculer() }
        .onDisappear { tache?.cancel(); tache = nil }
    }

    private func entete(_ lieu: LieuMaison) -> some View {
        VStack(alignment: .leading, spacing: 6) {
            Label(lieu.libelle.isEmpty ? "\(lieu.lat), \(lieu.lon)" : lieu.libelle, systemImage: "mappin.and.ellipse")
            Text("Lieu repris de l'adresse du module solaire.").font(.caption).foregroundStyle(.secondary)
            HStack {
                if tache == nil {
                    Button("Récupérer les données (internet)") { telecharger(lieu) }.buttonStyle(.borderedProminent)
                } else {
                    ProgressView().controlSize(.small)
                    Button("Arrêter") { tache?.cancel(); tache = nil; etat = "Téléchargement arrêté ; il reprendra où il en est."; calculer() }
                }
                Text(etat).font(.caption).foregroundStyle(.secondary)
            }
            Text("Seules les coordonnées de la maison sont envoyées à Open-Meteo (usage gratuit réservé au non commercial).")
                .font(.caption).foregroundStyle(.secondary)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .card()
    }

    private var reglages: some View {
        Form {
            Picker("Méthode DJU", selection: $methode) {
                Text("Tmin / Tmax (Europe)").tag("minMax")
                Text("Intégration horaire").tag("horaire")
                Text("COSTIC (France)").tag("costic")
                Text("Eurostat (seuils 15 / 24 °C)").tag("eurostat")
            }
            if methode != "eurostat" {
                TextField("Base chauffage (°C)", value: $baseChaud, format: .number)
                Picker("Base froid", selection: $baseFroid) { Text("18 °C").tag(18.0); Text("21 °C").tag(21.0) }
            }
            Picker("Percentile de la température de base", selection: $niveau) { Text("99,6 %").tag(99.6); Text("99 %").tag(99.0) }
            TextField("Coefficient de déperdition H (W/K), 0 = non connu", value: $h, format: .number)
            TextField("Température intérieure θi (°C)", value: $thetaI, format: .number)
        }
        .formStyle(.columns)
        .frame(maxWidth: 560, alignment: .leading)
        .card()
    }

    private func carte(_ s: (titre: String, lignes: [(String, String)])) -> some View {
        VStack(alignment: .leading, spacing: 7) {
            Text(s.titre).font(.headline)
            ForEach(Array(s.lignes.enumerated()), id: \.offset) { _, l in
                HStack(alignment: .firstTextBaseline, spacing: 10) {
                    Text(l.0).foregroundStyle(.secondary).frame(width: 300, alignment: .leading)
                    Text(l.1).textSelection(.enabled)
                }
                .font(.callout).fixedSize(horizontal: false, vertical: true)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .card()
    }

    private func calculer() {
        guard let lieu, FileManager.default.fileExists(atPath: fichier) else { sections = []; return }
        let r = CoreBridge.call(["op": "climat.calculer", "fichier": fichier, "lat": lieu.lat, "lon": lieu.lon, "methode": methode, "baseChaud": baseChaud,
                                 "baseFroid": baseFroid, "niveau": niveau, "H": max(0, h), "thetaI": thetaI]) ?? [:]
        if r["autreLieu"] as? Bool == true { sections = []; etat = "Les données gardées sont celles d'une autre adresse : récupérez-les à nouveau."; return }
        sections = (r["sections"] as? [[String: Any]] ?? []).map { s in
            (s["titre"] as? String ?? "", (s["lignes"] as? [[String]] ?? []).compactMap { $0.count == 2 ? ($0[0], $0[1]) : nil })
        }
        attribution = r["attribution"] as? String ?? ""
        if let e = r["erreur"] as? String { etat = e }
    }

    private func telecharger(_ lieu: LieuMaison) {
        let chemin = fichier
        // Le projet garde son lieu avec son cache.
        if let i = store.projects.firstIndex(where: { $0.id == projectID }), store.projects[i].lieu == nil { store.projects[i].lieu = lieu }
        etat = "Préparation (altitude de la maison)…"
        tache = Task {
            var requete: [String: Any] = ["op": "climat.preparer", "fichier": chemin, "lat": lieu.lat, "lon": lieu.lon,
                                          "pays": lieu.pays, "departement": lieu.departement, "libelle": lieu.libelle]
            while !Task.isCancelled {
                let q = requete
                // Hors du fil de l'interface, sans bloquer les calculateurs.
                let r = await Task.detached { CoreBridge.callSansVerrou(q) as? [String: Any] ?? ["erreur": "le cœur ne répond pas"] }.value
                if Task.isCancelled { return }
                if let attente = (r["attendre"] as? NSNumber)?.intValue, attente <= 120 {
                    etat = "Limite de débit du service : reprise dans \(attente) s…"
                    try? await Task.sleep(nanoseconds: UInt64(attente) * 1_000_000_000)
                    continue
                }
                if let e = r["erreur"] as? String { etat = "Interrompu : \(e). Relancez plus tard, le téléchargement reprendra."; break }
                if requete["op"] as? String == "climat.preparer" { requete = ["op": "climat.telecharger", "fichier": chemin] }
                else if r["fini"] as? Bool == true { etat = "Données à jour."; break }
                else { let j = r["jusqua"] as? String ?? ""; etat = "Données reçues jusqu'au \(j)…" }
            }
            if !Task.isCancelled { tache = nil; calculer() }
        }
    }
}
