// Opérations « climat.* » : préparer le cache d'un projet, télécharger par tranches, puis calculer hors ligne.
// Seules « climat.preparer » (altitude, la première fois) et « climat.telecharger » utilisent le réseau.
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

namespace Virex.Core.Climat;

public sealed record OptionsClimat(MethodeDju methode = MethodeDju.minMax, double baseChaud = 18, double baseFroid = 18,
                                   double niveau = 99.6, double H = 0, double thetaI = 20);

public static class ClimatApi
{
    public static IFournisseurClimat fournisseur = new OpenMeteo();

    [ModuleInitializer]
    internal static void Register()
    {
        Api.Extensions["climat.preparer"] = q => Proteger(() => Preparer(q));
        Api.Extensions["climat.telecharger"] = q => Proteger(() => Telecharger(q));
        Api.Extensions["climat.calculer"] = q => Proteger(() =>
        {
            var chemin = Chemin(q);
            if (!File.Exists(chemin)) return new JsonObject { ["vide"] = true };
            double D(string k, double d) => q[k]?.GetValue<double>() ?? d;
            var m = Enum.TryParse<MethodeDju>(q["methode"]?.GetValue<string>(), out var x) ? x : MethodeDju.minMax;
            var serie = SerieClimat.Lire(File.ReadAllText(chemin));
            if (q["lat"] is { } la && q["lon"] is { } lo && !serie.MemeLieu(la.GetValue<double>(), lo.GetValue<double>()))
                return new JsonObject { ["autreLieu"] = true };
            var options = new OptionsClimat(m, D("baseChaud", 18), D("baseFroid", 18), D("niveau", 99.6), D("H", 0), D("thetaI", 20));
            var resultats = Resultats(serie, options);
            DetailDju.Ajouter(resultats, serie, m, m == MethodeDju.eurostat ? 18 : options.baseChaud, (int)D("annee", 0), (int)D("mois", 0));
            return resultats;
        });
    }

    static JsonNode Proteger(Func<JsonNode> f)
    {
        try { return f(); }
        catch (AttenteFournisseur a) { return new JsonObject { ["attendre"] = a.secondes, ["erreur"] = a.Message }; }
        catch (Exception e) { return new JsonObject { ["erreur"] = e.Message }; }
    }

    static string Chemin(JsonObject q) => q["fichier"]?.GetValue<string>() is { Length: > 0 } c ? c : throw new Exception("fichier de cache non donné");

    static JsonObject Etat(SerieClimat s) => new()
    {
        ["altitude"] = s.lieu.altitude, ["libelle"] = s.lieu.libelle, ["lat"] = s.lieu.lat, ["lon"] = s.lieu.lon,
        ["jusqua"] = s.DernierJour()?.ToString("yyyy-MM-dd") ?? "",
        ["fini"] = s.Prochaine(DateOnly.FromDateTime(DateTime.Today)) == null,
    };

    /// { fichier, lat, lon, pays, departement, libelle } : le cache est gardé s'il est au même lieu.
    static JsonObject Preparer(JsonObject q)
    {
        var chemin = Chemin(q);
        double lat = q["lat"]!.GetValue<double>(), lon = q["lon"]!.GetValue<double>();
        if (File.Exists(chemin))
        {
            var ancien = SerieClimat.Lire(File.ReadAllText(chemin));
            if (ancien.MemeLieu(lat, lon)) return Etat(ancien);
        }
        var (alt, sourceAlt) = fournisseur.Altitude(lat, lon);
        var s = new SerieClimat(new LieuClimat(lat, lon, alt, q["pays"]?.GetValue<string>() ?? "", q["departement"]?.GetValue<string>() ?? "", q["libelle"]?.GetValue<string>() ?? ""))
        {
            fournisseur = fournisseur.id, source = fournisseur.source, version = fournisseur.version, maille = fournisseur.maille,
            attribution = fournisseur.attribution, sourceAltitude = sourceAlt,
        };
        s.Enregistrer(chemin);
        return Etat(s);
    }

    /// Télécharge une tranche (un an au plus) : l'interface rappelle tant que « fini » est faux.
    static JsonObject Telecharger(JsonObject q)
    {
        var chemin = Chemin(q);
        var s = SerieClimat.Lire(File.ReadAllText(chemin));
        var aujourdhui = DateOnly.FromDateTime(DateTime.Today);
        if (s.Prochaine(aujourdhui) is { } t)
        {
            if (s.fournisseur != fournisseur.id) throw new Exception("le cache vient d'un autre fournisseur de données");
            s.Ajouter(fournisseur.Heures(s.lieu, t.debut, t.fin), aujourdhui);
            s.Enregistrer(chemin);
        }
        return Etat(s);
    }

    // MARK: Résultats

    static string N(double v, int d = 0) => double.IsNaN(v) ? "non calculable" : Fmt.n(v, d);
    static string Date(DateOnly d) => d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    static JsonObject Section(string titre, IEnumerable<(string, string)> lignes) => new()
    {
        ["titre"] = titre,
        ["lignes"] = new JsonArray(lignes.Select(l => (JsonNode)new JsonArray(JsonValue.Create(l.Item1), JsonValue.Create(l.Item2))).ToArray()),
    };

    public static JsonObject Resultats(SerieClimat s, OptionsClimat o)
    {
        var sections = new JsonArray();
        var dernier = s.DernierJour();
        if (dernier == null) return new JsonObject { ["vide"] = true };
        bool eurostat = o.methode == MethodeDju.eurostat;
        double bc = eurostat ? 18 : o.baseChaud, bf = eurostat ? 21 : o.baseFroid;
        var (d10, f10) = Dju.DixDernieres(dernier.Value);
        var besoins = new List<(string, string)>();

        foreach (var froid in new[] { false, true })
        {
            double baseT = froid ? bf : bc;
            var normale = Dju.Moyenne(s, 1991, 2020, o.methode, baseT, froid);
            var dix = Dju.Moyenne(s, d10, f10, o.methode, baseT, froid);
            var cours = Dju.EnCours(s, dernier.Value.Year, o.methode, baseT, froid);
            var l = new List<(string, string)>();
            string Periode(MoyenneDju m) => $"{N(m.valeur)} DJU ({m.anneesRetenues} années sur {m.fin - m.debut + 1}, {m.manquants} jours manquants)"
                                          + (m.complete ? "" : " : période incomplète");
            l.Add(("Normale 1991-2020", Periode(normale)));
            l.Add(($"Moyenne des 10 dernières années ({d10}-{f10})", Periode(dix)));
            if (cours != null && cours.coupure < new DateOnly(cours.annee, 12, 31))
            {
                l.Add(($"{cours.annee} : réalisé jusqu'au {Date(cours.coupure)} (date de coupure)", $"{N(cours.realise)} DJU ({cours.manquants} jours manquants)"));
                l.Add(("Reste de l'année : climatologie 1991-2020", $"{N(cours.reste)} DJU"));
                l.Add(($"Année {cours.annee} projetée", $"{N(cours.total)} DJU"));
            }
            sections.Add((JsonNode)Section($"DJU {(froid ? "froid" : "chauffage")}, base {Fmt.n(baseT, 1)} °C", l));
            if (o.H > 0 && !froid)
            {
                if (!double.IsNaN(normale.valeur)) besoins.Add(("Avec la normale 1991-2020", $"{N(Dju.BesoinAnnuel(o.H, normale.valeur))} kWh/an"));
                if (!double.IsNaN(dix.valeur)) besoins.Add(($"Avec la moyenne {d10}-{f10}", $"{N(Dju.BesoinAnnuel(o.H, dix.valeur))} kWh/an"));
            }
        }
        if (besoins.Count > 0)
        {
            besoins.Insert(0, ("Formule", $"B = H × DJU × 24 / 1000, avec H = {N(o.H, 1)} W/K"));
            besoins.Add(("Portée", "besoin brut de chauffage, sans apports gratuits, intermittence ni rendement ; il ne dimensionne pas la puissance"));
            sections.Add((JsonNode)Section("Besoin annuel de chauffage (énergie)", besoins));
        }

        // Température de base : la valeur normative passe avant l'estimation.
        var estimation = TemperatureBase.Percentile(s, o.niveau);
        var (normative, raison) = TemperatureBase.Normative(s.lieu);
        var tb = new List<(string, string)>();
        double? retenue = normative?.valeur ?? estimation?.valeur;
        if (normative != null)
        {
            tb.Add(($"Valeur normative : {normative.norme}", $"{N(normative.valeur, 1)} °C"));
            tb.Add(("Détail", normative.detail));
            tb.Add(("Réserve", normative.reserve));
        }
        else tb.Add(("Valeur normative", raison));
        tb.Add((TemperatureBase.libelle(o.niveau), estimation == null ? "non calculable (série 1991-2020 incomplète)"
                : $"{N(estimation.valeur, 1)} °C ({N(estimation.heures)} heures, {N(estimation.manquantes)} manquantes)"));
        sections.Add((JsonNode)Section("Température extérieure de base", tb));

        if (o.H > 0 && retenue is { } te)
            sections.Add((JsonNode)Section("Dimensionnement de puissance (déperditions)", [
                ("Température de base retenue", $"{N(te, 1)} °C, " + (normative != null ? $"valeur normative : {normative.norme}" : "estimation ERA5-Land")),
                ("Formule", $"P = H × (θi − θe,base) = {N(o.H, 1)} × ({N(o.thetaI, 1)} − ({N(te, 1)}))"),
                ("Puissance de déperdition", $"{N(TemperatureBase.Puissance(o.H, o.thetaI, te), 2)} kW (sans relance ni marge ; indépendante du besoin annuel)"),
            ]));

        var jours = s.Jours();
        int attendus = dernier.Value.DayNumber - new DateOnly(1991, 1, 1).DayNumber + 1;
        int presents = jours.Keys.Count(d => d.Year >= 1991);
        var inv = CultureInfo.InvariantCulture;
        sections.Add((JsonNode)Section("Traçabilité", [
            ("Source", s.source), ("Version", s.version), ("Maille", s.maille),
            ("Point de grille annoncé", double.IsNaN(s.mailleLat) ? "non communiqué" : $"{s.mailleLat.ToString("0.####", inv)}° ; {s.mailleLon.ToString("0.####", inv)}°"),
            ("Coordonnées de la maison", $"{s.lieu.lat.ToString("0.#####", inv)}° ; {s.lieu.lon.ToString("0.#####", inv)}°" + (s.lieu.libelle.Length > 0 ? $" ({s.lieu.libelle})" : "")),
            ("Altitude", $"{N(s.lieu.altitude)} m, {s.sourceAltitude}"),
            ("Méthode DJU", Dju.nom(o.methode)),
            ("Bases", $"chauffage {Fmt.n(bc, 1)} °C ; froid {Fmt.n(bf, 1)} °C"),
            ("Découpage des jours", $"heure locale fixe UTC{(s.decalage >= 0 ? "+" : "−")}{Math.Abs(s.decalage)}, sans heure d'été ; un jour compte s'il a ses 24 heures"),
            ("Période en cache", $"01/01/1991 au {Date(dernier.Value)}"),
            ("Années de référence", $"normale 1991-2020 ; récentes {d10}-{f10}"),
            ("Jours manquants", $"{attendus - presents} sur {attendus} ; une année est écartée sous 95 % de jours, sinon sa somme est ramenée à l'année entière"),
            ("Date de récupération", DateOnly.TryParse(s.recupere, inv, out var r) ? Date(r) : s.recupere),
        ]));
        return new JsonObject { ["sections"] = sections, ["attribution"] = s.attribution };
    }
}
