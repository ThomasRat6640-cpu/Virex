using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Virex.Session;

/// <summary>État d'un poste pour un dépôt, gardé hors du dépôt : relevés, dernier SHA validé, journal, verrou.</summary>
public sealed class Etat
{
    public string? DernierReleveTente { get; set; }
    public string? DernierReleveReussi { get; set; }
    public string? DernierShaValide { get; set; }
    public string? DernierShaValideDate { get; set; }
    public string? DerniereSeance { get; set; }

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    /// <summary>Dossier racine de l'état : VIREX_SESSION_DIR, sinon le dossier d'application du système.</summary>
    public static string DossierRacine(string? force = null)
    {
        if (!string.IsNullOrEmpty(force)) return force;
        var env = Environment.GetEnvironmentVariable("VIREX_SESSION_DIR");
        if (!string.IsNullOrEmpty(env)) return env;
        if (OperatingSystem.IsWindows())
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Virex-session");
        if (OperatingSystem.IsMacOS())
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "Virex-session");
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "state", "virex-session");
    }

    /// <summary>Un dossier par dépôt (commun à tous ses worktrees), nommé d'après son dossier .git.</summary>
    public static string DossierDepot(string racine, string gitCommun)
    {
        var cle = OperatingSystem.IsWindows() ? gitCommun.ToLowerInvariant() : gitCommun;
        var h = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(cle)))[..12].ToLowerInvariant();
        var nom = new DirectoryInfo(Path.GetDirectoryName(gitCommun.TrimEnd(Path.DirectorySeparatorChar)) ?? "depot").Name;
        return Path.Combine(racine, $"{nom}-{h}");
    }

    public static Etat Lire(string dossier)
    {
        var f = Path.Combine(dossier, "etat.json");
        try { return File.Exists(f) ? JsonSerializer.Deserialize<Etat>(File.ReadAllText(f)) ?? new() : new(); }
        catch (JsonException) { return new(); }
    }

    /// <summary>Écriture atomique : fichier temporaire puis remplacement.</summary>
    public void Ecrire(string dossier)
    {
        Directory.CreateDirectory(dossier);
        var f = Path.Combine(dossier, "etat.json");
        var tmp = f + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
        File.Move(tmp, f, overwrite: true);
    }

    public static void Journal(string dossier, string ligne)
    {
        Directory.CreateDirectory(dossier);
        File.AppendAllText(Path.Combine(dossier, "journal.log"), $"{Maintenant()} {ligne}{Environment.NewLine}");
    }

    public static string Maintenant() => DateTimeOffset.Now.ToString("yyyy-MM-ddTHH:mm:sszzz");
}

public sealed record InfoVerrou(int Pid, string Poste, string Worktree, string Debut);

/// <summary>Verrou de séance : un seul start à la fois par dépôt et par poste. Un verrou orphelin n'est jamais levé en silence.</summary>
public sealed class Verrou : IDisposable
{
    public string Fichier { get; }
    Verrou(string fichier) { Fichier = fichier; }

    public static string Chemin(string dossierDepot) => Path.Combine(dossierDepot, "seance.lock");

    public static InfoVerrou? LireInfo(string dossierDepot)
    {
        try { return JsonSerializer.Deserialize<InfoVerrou>(File.ReadAllText(Chemin(dossierDepot))); }
        catch { return File.Exists(Chemin(dossierDepot)) ? new InfoVerrou(0, "?", "?", "?") : null; }
    }

    /// <summary>Le processus du verrou est mort (ou le verrou illisible) sur ce poste.</summary>
    public static bool Orphelin(InfoVerrou v) =>
        v.Pid <= 0 || (v.Poste == Environment.MachineName && !Commande.ProcessusVivant(v.Pid));

    /// <summary>Prend le verrou, ou rend null avec l'occupant actuel.</summary>
    public static Verrou? Prendre(string dossierDepot, string worktree, out InfoVerrou? occupant)
    {
        Directory.CreateDirectory(dossierDepot);
        var f = Chemin(dossierDepot);
        try
        {
            using (var s = new FileStream(f, FileMode.CreateNew, FileAccess.Write))
            {
                var info = new InfoVerrou(Environment.ProcessId, Environment.MachineName, worktree, Etat.Maintenant());
                s.Write(JsonSerializer.SerializeToUtf8Bytes(info));
            }
            occupant = null;
            return new Verrou(f);
        }
        catch (IOException)
        {
            occupant = LireInfo(dossierDepot);
            return null;
        }
    }

    public void Dispose() { try { File.Delete(Fichier); } catch { } }
}
