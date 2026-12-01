import SwiftUI
import MapKit
import Charts

// Calculateur DJU : on tape l'adresse d'une maison, on la voit sur la carte, puis le détail de ses degrés-jours
// (mois, jours, années) et sa température de base. L'adresse est la maison, partagée avec le module solaire.
// Tout est calculé par le cœur (« climat.* ») ; internet ne sert qu'à l'adresse, la carte et au téléchargement
// des données ; ensuite le calcul marche hors ligne avec le cache.

private struct MoisDju: Identifiable { let id: Int; let mois: String; let serie: String; let valeur: Double }
private struct TableauDju { let id: String; let titre: String; let entetes: [String]; let lignes: [[String]] }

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
    @State private var saisie = ""
    @State private var propositions: [AdresseChoisie] = []
    @State private var demande = 0
    @State private var position: MapCameraPosition = .automatic
    @State private var satellite = true
    @State private var resume: [(titre: String, valeur: String, detail: String)] = []
    @State private var barres: [MoisDju] = []
    @State private var tableaux: [TableauDju] = []
    /// Mois détaillé jour par jour (0 = dernier mois connu).
    @State private var annee = 0
    @State private var mois = 0
    @State private var dernierAnnee = 0

    private var lieu: LieuMaison? { store.project(projectID)?.lieu ?? store.lieuMaison }

    /// Un fichier de cache par projet et par adresse.
    private var fichier: String {
        if let f = fichierEssai { return f }
        let cle = String(format: "%.3f_%.3f", lieu?.lat ?? 0, lieu?.lon ?? 0)
        return FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("Virex/climat/\(projectID?.uuidString ?? "hors-projet")-\(cle).json").path
    }

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 14) {
                Text("Calculateur DJU").font(.system(size: 28, weight: .bold, design: .rounded))
                Text("Degrés-jours d'une maison, pour tous les besoins de chauffage.").foregroundStyle(.secondary)
                recherche
                if let lieu {
                    carteMaison(lieu)
                    reglages
                    if !resume.isEmpty { chiffres; graphique }
                    ForEach(tableaux.filter { $0.id == "mensuel" }, id: \.id) { t in bloc(t) }
                    if !tableaux.isEmpty { jourParJour }
                    ForEach(tableaux.filter { $0.id == "annuel" }, id: \.id) { t in
                        DisclosureGroup("Année par année, de 1991 à aujourd'hui") { bloc(t) }.font(.headline)
                    }
                    ForEach(Array(sections.enumerated()), id: \.offset) { _, s in
                        if s.titre == "Traçabilité" { DisclosureGroup("Traçabilité : source, méthode, données") { carte(s) }.font(.headline) }
                        else { carte(s) }
                    }
                } else {
                    Text("Tapez l'adresse de la maison ci-dessus.").foregroundStyle(.secondary)
                }
                Text(attribution.isEmpty ? "Contains modified Copernicus Climate Change Service information" : attribution)
                    .font(.caption).foregroundStyle(.secondary).textSelection(.enabled)
            }
            .padding(24)
            .frame(maxWidth: 980, alignment: .leading)
            .frame(maxWidth: .infinity, alignment: .leading)
        }
        .background(Theme.page)
        .navigationTitle("Calculateur DJU")
        .onAppear { if hEssai > 0 { h = hEssai }; saisie = lieu?.libelle ?? ""; centrer(); calculer() }
        .onChange(of: [methode, "\(baseChaud)", "\(baseFroid)", "\(niveau)", "\(h)", "\(thetaI)", "\(annee)", "\(mois)"]) { calculer() }
        .onDisappear { tache?.cancel(); tache = nil }
    }

    // MARK: Adresse et carte

    private var recherche: some View {
        VStack(alignment: .leading, spacing: 6) {
            HStack {
                Image(systemName: "magnifyingglass").foregroundStyle(Theme.accent)
                TextField("Adresse de la maison (ex. 12 rue des Lilas 63000 Clermont-Ferrand, ou Plaza Mayor Madrid)", text: $saisie)
                    .textFieldStyle(.roundedBorder).font(.title3)
                    .onChange(of: saisie) { proposer() }
                    .onSubmit { valider() }
                Button("Chercher") { valider() }.buttonStyle(.borderedProminent)
            }
            ForEach(Array(propositions.enumerated()), id: \.offset) { _, a in
                Button { retenir(a) } label: { Label(a.libelle, systemImage: "mappin.and.ellipse").lineLimit(1) }.buttonStyle(.borderless)
            }
        }
        .card()
    }

    private func carteMaison(_ lieu: LieuMaison) -> some View {
        let point = CLLocationCoordinate2D(latitude: lieu.lat, longitude: lieu.lon)
        return VStack(alignment: .leading, spacing: 8) {
            HStack {
                Label(lieu.libelle.isEmpty ? "\(lieu.lat), \(lieu.lon)" : lieu.libelle, systemImage: "house.fill").font(.headline).lineLimit(2)
                Spacer()
                Picker("", selection: $satellite) { Text("Satellite").tag(true); Text("Plan").tag(false) }.pickerStyle(.segmented).labelsHidden().frame(width: 170)
            }
            Map(position: $position, interactionModes: .all) {
                Marker(lieu.libelle, systemImage: "house.fill", coordinate: point).tint(Theme.accent)
            }
            .mapStyle(satellite ? .hybrid : .standard)
            .frame(height: 340)
            .clipShape(RoundedRectangle(cornerRadius: 10))
            HStack {
                if tache == nil {
                    Button(resume.isEmpty ? "Calculer les DJU" : "Actualiser les données") { telecharger(lieu) }.buttonStyle(.borderedProminent)
                } else {
                    ProgressView().controlSize(.small)
                    Button("Arrêter") { tache?.cancel(); tache = nil; etat = "Téléchargement arrêté ; il reprendra où il en est."; calculer() }
                }
                Text(etat).font(.callout).foregroundStyle(.secondary)
            }
            Text("L'adresse part au service d'adresses, les coordonnées à Open-Meteo (gratuit, usage non commercial) ; la carte est Apple Plans.")
                .font(.caption).foregroundStyle(.secondary)
        }
        .card()
    }

    private func centrer() {
        guard let lieu else { return }
        position = .region(MKCoordinateRegion(center: CLLocationCoordinate2D(latitude: lieu.lat, longitude: lieu.lon), latitudinalMeters: 350, longitudinalMeters: 350))
    }

    /// France (Base Adresse Nationale) d'abord, puis le reste de l'Europe (OpenStreetMap).
    private func chercher(_ t: String) async -> [AdresseChoisie] {
        async let fr = Reseau.chercher(t, mode: "fr")
        async let monde = Reseau.chercher(t, mode: "photon")
        let (a, b) = await (fr, monde)
        return Array(a.prefix(3)) + Array(b.filter { !$0.enFrance }.prefix(3))
    }

    private func proposer() {
        let t = saisie
        demande += 1; let n = demande
        guard t.trimmingCharacters(in: .whitespaces).count >= 4, t != lieu?.libelle else { propositions = []; return }
        Task {
            try? await Task.sleep(nanoseconds: 350_000_000)   // fin de la frappe
            guard n == demande else { return }
            let l = await chercher(t)
            if n == demande { propositions = l }
        }
    }

    private func valider() {
        if let a = propositions.first { retenir(a); return }
        let t = saisie
        guard !t.trimmingCharacters(in: .whitespaces).isEmpty else { return }
        etat = "Recherche de l'adresse…"
        demande += 1; let n = demande
        Task {
            let l = await chercher(t)
            guard n == demande else { return }
            if l.isEmpty { etat = "Adresse introuvable (vérifiez l'orthographe, ajoutez la ville, ou la connexion internet)." }
            // Plusieurs réponses : l'utilisateur choisit la bonne maison.
            else if l.count == 1 { retenir(l[0]) } else { propositions = l; etat = "" }
        }
    }

    /// Adresse choisie : elle devient la maison, la carte s'y place et le calcul part.
    private func retenir(_ a: AdresseChoisie) {
        tache?.cancel(); tache = nil
        demande += 1; propositions = []
        let nouveau = LieuMaison(libelle: a.libelle, lon: a.lon, lat: a.lat, pays: a.pays, departement: a.departement)
        if let i = store.projects.firstIndex(where: { $0.id == projectID }) { store.projects[i].lieu = nouveau } else { store.lieuMaison = nouveau }
        saisie = a.libelle; annee = 0; mois = 0; etat = ""; vider()
        // Le lieu enregistré est relu au tour suivant de l'interface.
        DispatchQueue.main.async { centrer(); telecharger(nouveau) }
    }

    // MARK: Résultats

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
        .frame(maxWidth: 580, alignment: .leading)
        .card()
    }

    private var chiffres: some View {
        HStack(alignment: .top, spacing: 12) {
            ForEach(resume, id: \.titre) { c in
                VStack(alignment: .leading, spacing: 3) {
                    Text(c.titre).font(.callout).foregroundStyle(.secondary)
                    Text("\(c.valeur) DJU").font(.system(size: 28, weight: .bold, design: .rounded))
                    Text(c.detail).font(.caption).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
                }
                .frame(maxWidth: .infinity, alignment: .leading)
                .card()
            }
        }
    }

    private var graphique: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text("DJU de chauffage par mois").font(.headline)
            Chart(barres) { b in
                BarMark(x: .value("Mois", b.mois), y: .value("DJU", b.valeur))
                    .foregroundStyle(by: .value("Période", b.serie))
                    .position(by: .value("Période", b.serie))
            }
            .chartForegroundStyleScale(["Normale 1991-2020": Theme.brand, "10 dernières années": Theme.accent])
            .frame(height: 240)
        }
        .card()
    }

    private var jourParJour: some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack {
                Picker("Mois détaillé", selection: $mois) {
                    ForEach(1...12, id: \.self) { m in Text(Calendar.current.standaloneMonthSymbols[m - 1].capitalized).tag(m) }
                }.frame(width: 260)
                Picker("Année", selection: $annee) {
                    ForEach(Array(stride(from: max(1991, dernierAnnee), through: 1991, by: -1)), id: \.self) { a in Text(String(a)).tag(a) }
                }.frame(width: 160)
            }
            ForEach(tableaux.filter { $0.id == "jours" }, id: \.id) { t in bloc(t) }
        }
    }

    private func bloc(_ t: TableauDju) -> some View {
        VStack(alignment: .leading, spacing: 8) {
            Text(t.titre).font(.headline)
            Grid(alignment: .leading, horizontalSpacing: 18, verticalSpacing: 5) {
                GridRow { ForEach(Array(t.entetes.enumerated()), id: \.offset) { _, e in Text(e).font(.caption.weight(.semibold)).foregroundStyle(.secondary) } }
                Divider()
                ForEach(Array(t.lignes.enumerated()), id: \.offset) { _, l in
                    GridRow { ForEach(Array(l.enumerated()), id: \.offset) { _, c in Text(c).font(.callout.monospacedDigit()).fontWeight(l.first == "Total" ? .bold : .regular).textSelection(.enabled) } }
                }
            }
            if t.lignes.isEmpty { Text("Pas de donnée pour ce mois.").foregroundStyle(.secondary) }
        }
        .font(.body)
        .frame(maxWidth: .infinity, alignment: .leading)
        .card()
    }

    private func vider() { sections = []; resume = []; barres = []; tableaux = [] }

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
        guard let lieu, FileManager.default.fileExists(atPath: fichier) else { vider(); return }
        let r = CoreBridge.call(["op": "climat.calculer", "fichier": fichier, "lat": lieu.lat, "lon": lieu.lon, "methode": methode, "baseChaud": baseChaud,
                                 "baseFroid": baseFroid, "niveau": niveau, "H": max(0, h), "thetaI": thetaI, "annee": annee, "mois": mois]) ?? [:]
        if r["autreLieu"] as? Bool == true { vider(); etat = "Les données gardées sont celles d'une autre adresse : récupérez-les à nouveau."; return }
        sections = (r["sections"] as? [[String: Any]] ?? []).map { s in
            (s["titre"] as? String ?? "", (s["lignes"] as? [[String]] ?? []).compactMap { $0.count == 2 ? ($0[0], $0[1]) : nil })
        }
        attribution = r["attribution"] as? String ?? ""
        resume = (r["resume"] as? [[String: Any]] ?? []).map { ($0["titre"] as? String ?? "", $0["valeur"] as? String ?? "", $0["detail"] as? String ?? "") }
        barres = (r["graphique"] as? [[String: Any]] ?? []).enumerated().flatMap { i, g in
            [MoisDju(id: 2 * i, mois: g["mois"] as? String ?? "", serie: "Normale 1991-2020", valeur: (g["normale"] as? NSNumber)?.doubleValue ?? 0),
             MoisDju(id: 2 * i + 1, mois: g["mois"] as? String ?? "", serie: "10 dernières années", valeur: (g["recent"] as? NSNumber)?.doubleValue ?? 0)]
        }
        tableaux = (r["tableaux"] as? [[String: Any]] ?? []).map {
            TableauDju(id: $0["id"] as? String ?? "", titre: $0["titre"] as? String ?? "", entetes: $0["entetes"] as? [String] ?? [], lignes: $0["lignes"] as? [[String]] ?? [])
        }
        if let m = r["mois"] as? [String: Any] {
            dernierAnnee = (m["dernierAnnee"] as? NSNumber)?.intValue ?? 0
            // Les listes montrent le mois affiché (au premier calcul : le dernier connu).
            if annee == 0 { annee = (m["annee"] as? NSNumber)?.intValue ?? 0 }
            if mois == 0 { mois = (m["mois"] as? NSNumber)?.intValue ?? 0 }
        }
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
