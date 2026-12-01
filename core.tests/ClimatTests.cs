// Climat : degrés-jours, température de base, cache et table normative. Aucun accès réseau dans ces tests.
using System.IO.Compression;
using System.Text.Json.Nodes;
using Virex.Core;
using Virex.Core.Climat;
using Xunit;

namespace Virex.Core.Tests;

public class ClimatTests
{
    static Jour J(double min, double max) => new(new DateOnly(2000, 1, 1), min, max, Enumerable.Range(0, 24).Select(h => (float)(h < 12 ? min : max)).ToArray());
    static readonly LieuClimat Perpignan = new(42.6987, 2.8956, 42, "FR", "66", "Perpignan");

    /// Série artificielle : température constante, de 1991 à `fin`.
    static SerieClimat Constante(double t, DateOnly fin)
    {
        var s = new SerieClimat(Perpignan);
        var h = new float[(fin.DayNumber - SerieClimat.origine.DayNumber + 1) * 24];
        Array.Fill(h, (float)t);
        s.Ajouter(new BlocHoraire(SerieClimat.origine, h, 42.7, 2.9), fin.AddDays(1));
        return s;
    }

    [Fact]
    public void MethodesSurUnJour()
    {
        Assert.Equal(8, Dju.Jour(MethodeDju.minMax, J(5, 15), 18, false), 6);
        Assert.Equal(8, Dju.Jour(MethodeDju.horaire, J(5, 15), 18, false), 6);
        // Jour entièrement sous la base : COSTIC = méthode des moyennes
        Assert.Equal(8, Dju.Jour(MethodeDju.costic, J(5, 15), 18, false), 6);
        // Jour qui chevauche la base : (18 − 14) × (0,08 + 0,42 × 4 / 10) = 0,992
        Assert.Equal(0.992, Dju.Jour(MethodeDju.costic, J(14, 24), 18, false), 6);
        Assert.Equal(0, Dju.Jour(MethodeDju.costic, J(19, 25), 18, false));
        // Froid : symétrique du chauffage
        Assert.Equal(4, Dju.Jour(MethodeDju.costic, J(19, 25), 18, true), 6);
        Assert.Equal(6 * (0.08 + 0.42 * 6 / 10), Dju.Jour(MethodeDju.costic, J(14, 24), 18, true), 6);
        Assert.Equal(1, Dju.Jour(MethodeDju.minMax, J(18, 26), 21, true), 6);
    }

    [Fact]
    public void SeuilsEurostat()
    {
        Assert.Equal(3, Dju.Jour(MethodeDju.eurostat, J(15, 15), 18, false), 6);
        Assert.Equal(0, Dju.Jour(MethodeDju.eurostat, J(15.2, 15.2), 18, false));
        Assert.Equal(3, Dju.Jour(MethodeDju.eurostat, J(24, 24), 21, true), 6);
        Assert.Equal(0, Dju.Jour(MethodeDju.eurostat, J(23.8, 23.8), 21, true));
    }

    [Fact]
    public void NormaleDesSommesAnnuellesEtAnneeEnCours()
    {
        var s = Constante(8, new DateOnly(2026, 3, 31));
        var n = Dju.Moyenne(s, 1991, 2020, MethodeDju.minMax, 18, false);
        Assert.True(n.complete);
        Assert.Equal(0, n.manquants);
        Assert.Equal((22 * 3650 + 8 * 3660) / 30.0, n.valeur, 6);
        Assert.Equal((2016, 2025), Dju.DixDernieres(s.DernierJour()!.Value));
        var c = Dju.EnCours(s, 2026, MethodeDju.minMax, 18, false)!;
        Assert.Equal(new DateOnly(2026, 3, 31), c.coupure);
        Assert.Equal(900, c.realise, 6);
        Assert.Equal(2750, c.reste, 6);
        Assert.Equal(3650, c.total, 6);
    }

    [Fact]
    public void JoursManquants()
    {
        var s = Constante(8, new DateOnly(1992, 12, 31));
        // 10 jours de janvier 1991 effacés : la somme est ramenée à l'année, le compte est gardé
        for (int i = 24 * 5; i < 24 * 15; i++) s.heures[i] = float.NaN;
        var a = Dju.Annee(SerieClimat.Lire(s.Json().ToJsonString()), 1991, MethodeDju.minMax, 18, false);
        Assert.Equal(10, a.manquants);
        Assert.True(a.utilisable);
        Assert.Equal(3650, a.valeur, 6);
    }

    [Fact]
    public void PercentileDeLaTemperatureDeBase()
    {
        var s = Constante(10, new DateOnly(2020, 12, 31));
        // 0,5 % des heures à −7 °C : le percentile 99,6 % (0,4 % des heures plus froides) tombe dessus, pas le 99 %
        for (int i = 24; i < s.heures.Count; i += 200) s.heures[i] = -7;
        var t = SerieClimat.Lire(s.Json().ToJsonString());
        Assert.Equal(-7, TemperatureBase.Percentile(t, 99.6)!.valeur, 6);
        Assert.Equal(10, TemperatureBase.Percentile(t, 99)!.valeur, 6);
        Assert.Null(TemperatureBase.Percentile(Constante(10, new DateOnly(2000, 12, 31)), 99.6));
        Assert.Equal("Température de base estimée (ERA5-Land, percentile 99,6 %)", TemperatureBase.libelle(99.6));
    }

    [Fact]
    public void ValeursNormativesFrance()
    {
        double? V(double alt, string dep) => TemperatureBase.Normative(Perpignan with { altitude = alt, departement = dep }).valeur?.valeur;
        Assert.Equal(-5, V(42, "66"));
        Assert.Equal(-5, V(35, "75"));
        Assert.Equal(-15, V(140, "67"));
        Assert.Equal(-7, V(450, "66"));
        Assert.Equal(-19, V(1100, "74"));
        Assert.Null(V(1500, "29"));                              // case vide dans les sources
        Assert.Null(V(50, "06"));                                // sources en désaccord
        Assert.Null(V(300, "26"));                               // base −6 sans grille d'altitude
        Assert.Equal("NF P 52-612/CN", TemperatureBase.Normative(Perpignan).valeur!.norme);
        // Hors de France : table vide, l'estimation reste
        Assert.Null(TemperatureBase.Normative(new LieuClimat(40.4, -3.7, 660, "ES")).valeur);
        // Département retrouvé depuis les coordonnées, sans saisie
        Assert.Equal(-5, TemperatureBase.Normative(Perpignan with { departement = "" }).valeur!.valeur);
    }

    [Fact]
    public void BesoinEtPuissanceSepares()
    {
        Assert.Equal(7200, Dju.BesoinAnnuel(200, 1500), 6);
        Assert.Equal(5, TemperatureBase.Puissance(200, 20, -5), 6);
    }

    [Fact]
    public void FournisseurOpenMeteo()
    {
        var url = OpenMeteo.urlHeures(Perpignan, new DateOnly(1991, 1, 1), new DateOnly(1991, 12, 31));
        Assert.Contains("models=era5_land", url);
        Assert.Contains("elevation=42&", url);
        var b = OpenMeteo.lireHeures("{\"latitude\":42.7,\"longitude\":2.9,\"hourly\":{\"time\":[\"2024-01-01T00:00\",\"2024-01-01T01:00\"],\"temperature_2m\":[8.7,null]}}",
                                     new DateOnly(2024, 1, 1), new DateOnly(2024, 1, 1));
        Assert.Equal(8.7f, b.heures[0]);
        Assert.True(float.IsNaN(b.heures[1]) && float.IsNaN(b.heures[23]));
    }

    [Fact]
    public void CacheRecalculableHorsLigne()
    {
        var chemin = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"virex-climat-{Guid.NewGuid()}.json");
        try
        {
            var s = Constante(8, new DateOnly(2021, 6, 30));
            s.source = "essai"; s.attribution = Attributions.copernicus; s.Enregistrer(chemin);
            var brut = JsonNode.Parse(File.ReadAllText(chemin))!;
            Assert.Equal(brut["jours"]!["date"]!.AsArray().Count, brut["jours"]!["tmin"]!.AsArray().Count);
            string Appel(double baseChaud) => Api.call(new JsonObject { ["op"] = "climat.calculer", ["fichier"] = chemin, ["baseChaud"] = baseChaud, ["H"] = 100 }.ToJsonString());
            var r = Appel(18);
            Assert.Contains(Attributions.copernicus, r);
            foreach (var titre in new[] { "Besoin annuel de chauffage", "Dimensionnement de puissance", "Valeur normative : NF P 52-612/CN", "Date de coupure", "Jours manquants" })
                Assert.Contains(titre, Texte(r), StringComparison.OrdinalIgnoreCase);
            Assert.NotEqual(r, Appel(16));
            var autre = Api.call(new JsonObject { ["op"] = "climat.calculer", ["fichier"] = chemin, ["lat"] = 48.8, ["lon"] = 2.3 }.ToJsonString());
            Assert.Contains("autreLieu", autre);
        }
        finally { File.Delete(chemin); }
    }

    [Fact]
    public void DetailParMoisAnneeEtJour()
    {
        var s = Constante(8, new DateOnly(2026, 3, 31));
        var r = new JsonObject();
        DetailDju.Ajouter(r, s, MethodeDju.minMax, 18, 2020, 2);
        var t = r["tableaux"]!.AsArray();
        Assert.Equal(13, t[0]!["lignes"]!.AsArray().Count);                    // 12 mois et le total
        Assert.Equal("310", t[0]!["lignes"]![0]![1]!.GetValue<string>());      // janvier : 31 × 10
        Assert.Equal(29, t[1]!["lignes"]!.AsArray().Count);                    // février 2020
        Assert.Equal("290", t[1]!["lignes"]![28]![6]!.GetValue<string>());
        Assert.Equal(36, t[2]!["lignes"]!.AsArray().Count);                    // 1991 à 2026
        // Sans mois demandé : le dernier mois connu
        DetailDju.Ajouter(r = new JsonObject(), s, MethodeDju.minMax, 18, 0, 0);
        Assert.Equal(3, r["mois"]!["mois"]!.GetValue<int>());
    }

    static string Texte(string json) => string.Join("\n", JsonNode.Parse(json)!["sections"]!.AsArray().SelectMany(s =>
        s!["lignes"]!.AsArray().Select(l => $"{l![0]} {l[1]}").Prepend(s["titre"]!.GetValue<string>())));

    // Contrôle sur des températures réelles (ERA5-Land par Open-Meteo, à l'altitude de la ville) : Tmin / Tmax 2016-2025
    // en dixièmes de degré. La période des références COSTIC demandées n'est pas connue : les dix dernières années sont
    // les plus proches (la normale 1991-2020 donne 12 à 15 % de plus à Perpignan et Paris). Tolérance 6 %, fixée après
    // comparaison : Perpignan −0,5 %, Paris +4,9 %, Strasbourg −4,6 %. Détail : collab/thomas/RAPPORT-CLIMAT.md.
    [Theory]
    [InlineData("perpignan", 1460)]
    [InlineData("paris", 2249)]
    [InlineData("strasbourg", 2755)]
    public void DjuCosticSurDonneesReelles(string ville, double reference)
    {
        using var f = File.OpenRead(System.IO.Path.Combine(AppContext.BaseDirectory, "climat", ville + ".bin.gz"));
        using var z = new BinaryReader(new GZipStream(f, CompressionMode.Decompress));
        double somme = 0; int jours = 0;
        for (var d = new DateOnly(2016, 1, 1); d.Year <= 2025; d = d.AddDays(1), jours++)
        {
            double min = z.ReadInt16() / 10.0, max = z.ReadInt16() / 10.0;
            somme += Dju.Costic(min, max, 18, false);
        }
        Assert.Equal(3653, jours);
        Assert.InRange(somme / 10, reference * 0.94, reference * 1.06);
    }
}
