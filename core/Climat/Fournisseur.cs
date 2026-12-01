// Données climatiques : le fournisseur de températures horaires, séparé du calcul. Le prototype lit ERA5-Land par
// Open-Meteo ; un fournisseur Copernicus CDS (version commerciale) n'aura qu'à réaliser la même interface.
using System.Globalization;
using System.Text.Json.Nodes;

namespace Virex.Core.Climat;

/// Lieu de la maison : celui du module solaire (latitude, longitude, pays, département) et son altitude (m).
public sealed record LieuClimat(double lat, double lon, double altitude, string pays = "FR", string departement = "", string libelle = "");

/// Températures horaires reçues : heures UTC consécutives à partir de `debut` à 0 h (NaN : valeur manquante).
/// `mailleLat`, `mailleLon` : point de la grille annoncé par le fournisseur.
public sealed record BlocHoraire(DateOnly debut, float[] heures, double mailleLat, double mailleLon);

/// Le fournisseur demande de patienter (limite de débit du service).
public sealed class AttenteFournisseur(int secondes, string message) : Exception(message)
{
    public int secondes { get; } = secondes;
}

public interface IFournisseurClimat
{
    string id { get; }
    /// Nom de la donnée, du service et sa version, gardés avec chaque résultat.
    string source { get; }
    string version { get; }
    string maille { get; }
    string attribution { get; }
    /// Altitude (m) d'un point, pour la maison dont le module solaire ne donne que la latitude et la longitude.
    (double altitude, string source) Altitude(double lat, double lon);
    /// Températures de l'air à 2 m, ramenées à l'altitude du lieu par le fournisseur (aucune autre correction ensuite).
    BlocHoraire Heures(LieuClimat lieu, DateOnly debut, DateOnly fin);
}

public static class Attributions
{
    public const string copernicus = "Contains modified Copernicus Climate Change Service information";
}

public sealed class OpenMeteo : IFournisseurClimat
{
    public string id => "open-meteo";
    public string source => "ERA5-Land (Copernicus C3S), servi par Open-Meteo, models=era5_land";
    public string version => "Open-Meteo Archive API v1 ; ERA5-Land";
    public string maille => "ERA5-Land, 0,1° (environ 9 km), température ajustée par Open-Meteo à l'altitude demandée";
    public string attribution => Attributions.copernicus + ". Weather data by Open-Meteo.com (CC BY 4.0).";

    static readonly HttpClient client = new() { Timeout = TimeSpan.FromSeconds(90) };

    static string N(double d) => d.ToString("0.####", CultureInfo.InvariantCulture);

    public static string urlHeures(LieuClimat l, DateOnly debut, DateOnly fin)
        => $"https://archive-api.open-meteo.com/v1/archive?latitude={N(l.lat)}&longitude={N(l.lon)}&elevation={N(Math.Round(l.altitude))}"
         + $"&start_date={debut:yyyy-MM-dd}&end_date={fin:yyyy-MM-dd}&hourly=temperature_2m&models=era5_land&timezone=GMT";

    public static string urlAltitude(double lat, double lon) => $"https://api.open-meteo.com/v1/elevation?latitude={N(lat)}&longitude={N(lon)}";

    public static double lireAltitude(string json)
        => JsonNode.Parse(json)?["elevation"]?[0]?.GetValue<double>() ?? throw new Exception("altitude illisible");

    public static BlocHoraire lireHeures(string json, DateOnly debut, DateOnly fin)
    {
        var r = JsonNode.Parse(json) as JsonObject ?? throw new Exception("réponse illisible");
        var t = r["hourly"]?["time"] as JsonArray; var v = r["hourly"]?["temperature_2m"] as JsonArray;
        if (t == null || v == null || t.Count != v.Count) throw new Exception("réponse sans températures horaires");
        var heures = new float[(fin.DayNumber - debut.DayNumber + 1) * 24];
        Array.Fill(heures, float.NaN);
        var zero = debut.ToDateTime(TimeOnly.MinValue);
        for (int i = 0; i < t.Count; i++)
        {
            if (v[i] == null) continue;
            var d = DateTime.ParseExact(t[i]!.GetValue<string>(), "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture);
            int k = (int)(d - zero).TotalHours;
            if (k >= 0 && k < heures.Length) heures[k] = (float)v[i]!.GetValue<double>();
        }
        return new BlocHoraire(debut, heures, r["latitude"]?.GetValue<double>() ?? double.NaN, r["longitude"]?.GetValue<double>() ?? double.NaN);
    }

    static string Demander(string url)
    {
        using var rep = client.GetAsync(url).GetAwaiter().GetResult();
        var texte = rep.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        if ((int)rep.StatusCode == 429)
        {
            // Le service dit quelle limite est atteinte : minute, heure ou jour
            int s = texte.Contains("Daily", StringComparison.OrdinalIgnoreCase) ? 86_400 : texte.Contains("Hourly", StringComparison.OrdinalIgnoreCase) ? 3600 : 65;
            throw new AttenteFournisseur(s, "limite de débit d'Open-Meteo atteinte");
        }
        if (!rep.IsSuccessStatusCode) throw new Exception($"Open-Meteo a répondu {(int)rep.StatusCode}");
        return texte;
    }

    public (double altitude, string source) Altitude(double lat, double lon)
        => (lireAltitude(Demander(urlAltitude(lat, lon))), "modèle de terrain Copernicus DEM (environ 90 m), service Open-Meteo");

    public BlocHoraire Heures(LieuClimat lieu, DateOnly debut, DateOnly fin) => lireHeures(Demander(urlHeures(lieu, debut, fin)), debut, fin);
}
