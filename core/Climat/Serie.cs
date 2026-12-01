// Série climatique d'un lieu et son cache sur disque (un fichier par projet) : températures horaires et Tmin / Tmax
// journalières, pour tout recalculer hors ligne avec une autre base, méthode ou période.
using System.IO.Compression;
using System.Text.Json.Nodes;

namespace Virex.Core.Climat;

/// Un jour complet (24 heures connues), en heure locale fixe.
public sealed record Jour(DateOnly date, double tmin, double tmax, float[] heures)
{
    public double moyenneMinMax => (tmin + tmax) / 2;
}

public sealed class SerieClimat
{
    /// Premier jour demandé : le 31/12/1990 sert à compléter le 01/01/1991 quand l'heure locale avance sur l'UTC.
    public static readonly DateOnly origine = new(1990, 12, 31);

    public LieuClimat lieu;
    public string fournisseur = "", source = "", version = "", maille = "", attribution = "", sourceAltitude = "";
    public double mailleLat = double.NaN, mailleLon = double.NaN;
    public string recupere = "";
    public bool complet;
    /// Heures UTC consécutives depuis `origine` à 0 h.
    public List<float> heures = new();
    public SerieClimat(LieuClimat lieu) => this.lieu = lieu;

    /// Décalage fixe (heures) qui découpe les jours : heure solaire du fuseau le plus proche de la longitude, sans heure d'été.
    public int decalage => (int)Math.Round(lieu.lon / 15, MidpointRounding.AwayFromZero);

    Dictionary<DateOnly, Jour>? jours;
    public Dictionary<DateOnly, Jour> Jours()
    {
        if (jours != null) return jours;
        var r = new Dictionary<DateOnly, Jour>();
        int total = heures.Count / 24 + 1;
        for (int n = 0; n < total; n++)
        {
            int k0 = n * 24 - decalage;
            if (k0 < 0 || k0 + 24 > heures.Count) continue;
            var h = new float[24]; double min = double.MaxValue, max = double.MinValue; bool entier = true;
            for (int i = 0; i < 24 && entier; i++)
            {
                h[i] = heures[k0 + i];
                if (float.IsNaN(h[i])) entier = false;
                else { min = Math.Min(min, h[i]); max = Math.Max(max, h[i]); }
            }
            var date = origine.AddDays(n);
            if (entier) r[date] = new Jour(date, Math.Round(min, 1), Math.Round(max, 1), h);
        }
        return jours = r;
    }

    public DateOnly? DernierJour() => Jours().Count == 0 ? null : Jours().Keys.Max();

    /// Prochaine tranche à demander (une année au plus), ou null si la série est à jour jusqu'à `aujourdhui` − 1 jour.
    public (DateOnly debut, DateOnly fin)? Prochaine(DateOnly aujourdhui)
    {
        var debut = origine.AddDays(heures.Count / 24);
        var limite = aujourdhui.AddDays(-1);
        if (debut > limite || (complet && recupere == aujourdhui.ToString("yyyy-MM-dd"))) return null;
        var fin = new DateOnly(debut == origine ? 1991 : debut.Year, 12, 31);
        return (debut, fin < limite ? fin : limite);
    }

    public void Ajouter(BlocHoraire b, DateOnly aujourdhui)
    {
        int depart = (b.debut.DayNumber - origine.DayNumber) * 24;
        if (depart < 0 || depart > heures.Count) throw new Exception("tranche de données non contiguë");
        if (depart < heures.Count) heures.RemoveRange(depart, heures.Count - depart);
        var fin = b.debut.AddDays(b.heures.Length / 24 - 1);
        bool recent = fin >= aujourdhui.AddDays(-15);
        int n = b.heures.Length;
        // Les derniers jours ne sont pas encore publiés : on les retire (par jours entiers) pour les redemander plus tard.
        if (recent) while (n >= 24 && b.heures.Skip(n - 24).Take(24).Any(float.IsNaN)) n -= 24;
        heures.AddRange(b.heures.Take(n));
        if (!double.IsNaN(b.mailleLat)) { mailleLat = b.mailleLat; mailleLon = b.mailleLon; }
        complet = fin >= aujourdhui.AddDays(-1);
        recupere = aujourdhui.ToString("yyyy-MM-dd");
        jours = null;
    }

    // MARK: Cache

    public JsonObject Json()
    {
        var octets = new byte[heures.Count * 2];
        for (int i = 0; i < heures.Count; i++)
            BitConverter.TryWriteBytes(octets.AsSpan(2 * i), float.IsNaN(heures[i]) ? short.MinValue : (short)Math.Round(heures[i] * 10));
        using var m = new MemoryStream();
        using (var z = new GZipStream(m, CompressionLevel.Optimal, true)) z.Write(octets);
        var dates = new JsonArray(); var tmin = new JsonArray(); var tmax = new JsonArray();
        foreach (var j in Jours().Values.OrderBy(j => j.date))
        {
            dates.Add((JsonNode)JsonValue.Create(j.date.ToString("yyyy-MM-dd"))); tmin.Add((JsonNode)JsonValue.Create(j.tmin)); tmax.Add((JsonNode)JsonValue.Create(j.tmax));
        }
        return new JsonObject
        {
            ["format"] = 1,
            ["lieu"] = new JsonObject { ["lat"] = lieu.lat, ["lon"] = lieu.lon, ["altitude"] = lieu.altitude, ["pays"] = lieu.pays, ["departement"] = lieu.departement, ["libelle"] = lieu.libelle },
            ["fournisseur"] = fournisseur, ["source"] = source, ["version"] = version, ["maille"] = maille, ["attribution"] = attribution,
            ["sourceAltitude"] = sourceAltitude,
            ["mailleLat"] = double.IsNaN(mailleLat) ? null : (JsonNode)mailleLat, ["mailleLon"] = double.IsNaN(mailleLon) ? null : (JsonNode)mailleLon,
            ["recupere"] = recupere, ["complet"] = complet,
            ["jours"] = new JsonObject { ["date"] = dates, ["tmin"] = tmin, ["tmax"] = tmax },
            ["heuresUtc"] = Convert.ToBase64String(m.ToArray()),
        };
    }

    public static SerieClimat Lire(string json)
    {
        var r = JsonNode.Parse(json)!.AsObject();
        var l = r["lieu"]!;
        string S(JsonNode? n) => n?.GetValue<string>() ?? "";
        var s = new SerieClimat(new LieuClimat(l["lat"]!.GetValue<double>(), l["lon"]!.GetValue<double>(), l["altitude"]!.GetValue<double>(),
                                               S(l["pays"]), S(l["departement"]), S(l["libelle"])))
        {
            fournisseur = S(r["fournisseur"]), source = S(r["source"]), version = S(r["version"]), maille = S(r["maille"]),
            attribution = S(r["attribution"]), sourceAltitude = S(r["sourceAltitude"]),
            mailleLat = r["mailleLat"]?.GetValue<double>() ?? double.NaN, mailleLon = r["mailleLon"]?.GetValue<double>() ?? double.NaN,
            recupere = S(r["recupere"]), complet = r["complet"]?.GetValue<bool>() ?? false,
        };
        using var m = new MemoryStream(Convert.FromBase64String(S(r["heuresUtc"])));
        using var z = new GZipStream(m, CompressionMode.Decompress);
        using var o = new MemoryStream(); z.CopyTo(o);
        var b = o.ToArray();
        for (int i = 0; i + 1 < b.Length; i += 2) { short v = BitConverter.ToInt16(b, i); s.heures.Add(v == short.MinValue ? float.NaN : v / 10f); }
        return s;
    }

    public void Enregistrer(string chemin)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(chemin))!);
        File.WriteAllText(chemin + ".tmp", Json().ToJsonString());
        File.Move(chemin + ".tmp", chemin, true);
    }

    /// Même emplacement : à 100 m près environ. Au-delà, les données gardées ne sont plus celles de la maison.
    public bool MemeLieu(double lat, double lon) => Math.Abs(lat - lieu.lat) < 0.001 && Math.Abs(lon - lieu.lon) < 0.0015;
}
