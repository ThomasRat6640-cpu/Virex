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

public sealed record InfoVerrou(int Pid, string Poste, string Worktree, string Debut, string Jeton = "", long DemarrageProcessus = 0);

/// <summary>
/// Verrou de séance : un seul start à la fois par dépôt et par poste.
/// Chaque verrou porte un jeton : on ne supprime jamais le verrou d'un autre. Un verrou orphelin n'est jamais levé en silence.
/// </summary>
public sealed class Verrou : IDisposable
{
    public string Fichier { get; }
    public string Jeton { get; }
    Verrou(string fichier, string jeton) { Fichier = fichier; Jeton = jeton; }

    public static string Chemin(string dossierDepot) => Path.Combine(dossierDepot, "seance.lock");

    /// <summary>null si aucun verrou ; Pid = 0 si le fichier existe mais est illisible (peut-être en cours d'écriture).</summary>
    public static InfoVerrou? LireInfo(string dossierDepot)
    {
        var f = Chemin(dossierDepot);
        if (!File.Exists(f)) return null;
        try { return JsonSerializer.Deserialize<InfoVerrou>(File.ReadAllText(f)) ?? new InfoVerrou(0, "?", "?", "?"); }
        catch { return File.Exists(f) ? new InfoVerrou(0, "?", "?", "?") : null; }
    }

    /// <summary>Heure de démarrage d'un processus (millisecondes UTC), 0 si inconnue.</summary>
    public static long Demarrage(int pid)
    {
        try { using var p = System.Diagnostics.Process.GetProcessById(pid); return new DateTimeOffset(p.StartTime.ToUniversalTime()).ToUnixTimeMilliseconds(); }
        catch { return 0; }
    }

    /// <summary>
    /// Orphelin : sur ce poste, le processus n'existe plus, ou son numéro a été repris par un autre processus (heure de démarrage différente).
    /// Un verrou illisible n'est orphelin que s'il a plus d'une minute (sinon il est peut-être en cours d'écriture).
    /// </summary>
    public static bool Orphelin(InfoVerrou v, string dossierDepot)
    {
        if (v.Pid <= 0)
        {
            try { return DateTime.UtcNow - File.GetLastWriteTimeUtc(Chemin(dossierDepot)) > TimeSpan.FromMinutes(1); }
            catch { return false; }
        }
        if (v.Poste != Environment.MachineName) return false;   // un autre poste : on ne juge pas
        if (!Commande.ProcessusVivant(v.Pid)) return true;
        var d = Demarrage(v.Pid);
        return v.DemarrageProcessus != 0 && d != 0 && Math.Abs(d - v.DemarrageProcessus) > 2000;
    }

    /// <summary>Prend le verrou, ou rend null avec l'occupant actuel.</summary>
    public static Verrou? Prendre(string dossierDepot, string worktree, out InfoVerrou? occupant)
    {
        Directory.CreateDirectory(dossierDepot);
        var f = Chemin(dossierDepot);
        var jeton = Guid.NewGuid().ToString("N");
        try
        {
            using (var s = new FileStream(f, FileMode.CreateNew, FileAccess.Write))
            {
                var info = new InfoVerrou(Environment.ProcessId, Environment.MachineName, worktree, Etat.Maintenant(), jeton, Demarrage(Environment.ProcessId));
                s.Write(JsonSerializer.SerializeToUtf8Bytes(info));
            }
            occupant = null;
            return new Verrou(f, jeton);
        }
        catch (IOException)
        {
            occupant = LireInfo(dossierDepot);
            return null;
        }
    }

    /// <summary>Supprime le verrou seulement s'il porte encore le jeton attendu.</summary>
    public static bool SupprimerSiJeton(string fichier, string jeton)
    {
        try
        {
            var v = JsonSerializer.Deserialize<InfoVerrou>(File.ReadAllText(fichier));
            if (v == null || v.Jeton != jeton) return false;
            File.Delete(fichier);
            return true;
        }
        catch { return false; }
    }

    public void Dispose() => SupprimerSiJeton(Fichier, Jeton);
}
