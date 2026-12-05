using System.Diagnostics;
using System.Formats.Tar;
using System.Text.Json;

namespace Virex.Session;

public sealed record Resultat(string Sha, string Environnement, bool Reussi, string Detail, string Date, string Journal);

public sealed record OptionsVerification(string Depot)
{
    public string? DossierEtat { get; init; }
    public string Reference { get; init; } = "origin/main";
    public bool Refaire { get; init; }
    public Func<string, string, Sortie>? Controle { get; init; }   // (dossier des sources, journal) ; pour les tests
}

/// <summary>
/// Contrôle du dernier état intégré : copie des sources de la référence HORS du dépôt (git archive, aucun worktree, aucune
/// branche touchée), tests du cœur, résultat gardé par SHA et environnement. Un résultat valide n'est pas refait.
/// </summary>
public static class Verification
{
    public static string Environnement() =>
        $"{(OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "mac" : "linux")}-{System.Runtime.InteropServices.RuntimeInformation.OSArchitecture}-net{System.Environment.Version}".ToLowerInvariant();

    public static string Dossier(string dossierDepot) => Path.Combine(dossierDepot, "verifications");
    static string Fichier(string dossierDepot, string sha) => Path.Combine(Dossier(dossierDepot), $"{sha}-{Environnement()}.json");
    static string Marque(string dossierDepot, string sha) => Path.Combine(Dossier(dossierDepot), $"{sha}-{Environnement()}.encours");

    public static Resultat? Lire(string dossierDepot, string sha)
    {
        try { return JsonSerializer.Deserialize<Resultat>(File.ReadAllText(Fichier(dossierDepot, sha))); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Verrou tenu par le système tant que le contrôle tourne, rendu même s'il meurt. Le fichier n'est jamais supprimé.</summary>
    static FileStream? Reserver(string marque)
    {
        try { return new FileStream(marque, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) when (File.Exists(marque)) { return null; }   // tenu par un autre ; un refus d'accès remonte, ce n'est pas « en cours »
    }

    public static bool Tourne(string dossierDepot, string sha)
    {
        if (!File.Exists(Marque(dossierDepot, sha))) return false;
        try { using var f = Reserver(Marque(dossierDepot, sha)); return f == null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>Une réussite se garde. Un échec peut venir du réseau ou d'un délai : il est retenté après une heure.</summary>
    public static bool AJour(Resultat r) => r.Reussi || (DateTimeOffset.TryParse(r.Date, out var d) && DateTimeOffset.Now - d < TimeSpan.FromHours(1));

    /// <summary>0 réussi · 1 impossible · 5 en échec · 3 déjà en cours.</summary>
    public static (int Code, string Message) Executer(OptionsVerification o)
    {
        var i = Inspection.Lire(o.Depot);
        if (i == null) return (1, $"Pas un dépôt Git : {o.Depot}");
        var s = Commande.Git(i.Racine, "rev-parse", "--verify", "-q", o.Reference + "^{commit}");
        if (!s.Ok) return (1, $"Référence introuvable : {o.Reference}");
        var sha = s.Texte;
        var depot = Etat.DossierDepot(Etat.DossierRacine(o.DossierEtat), i.GitCommun);
        if (!o.Refaire && Lire(depot, sha) is { } deja && AJour(deja)) return (deja.Reussi ? 0 : 5, Phrase(deja) + " (résultat gardé)");
        Directory.CreateDirectory(Dossier(depot));
        FileStream? tenu;
        try { tenu = Reserver(Marque(depot, sha)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return (1, "Contrôle impossible : " + e.Message); }
        using var reservation = tenu;
        if (reservation == null) return (3, $"Contrôle de {Inspection.Court(sha)} déjà en cours.");
        if (!o.Refaire && Lire(depot, sha) is { } entre && AJour(entre)) return (entre.Reussi ? 0 : 5, Phrase(entre) + " (résultat gardé)");

        var journal = Path.Combine(Dossier(depot), $"{Inspection.Court(sha)}-{Environnement()}.log");
        var sources = Path.Combine(depot, "reference", Inspection.Court(sha));
        try
        {
            if (Directory.Exists(sources)) Directory.Delete(sources, true);
            Directory.CreateDirectory(sources);
            var tar = sources + ".tar";
            var a = Commande.Git(i.Racine, TimeSpan.FromMinutes(2), "archive", "--format=tar", "-o", tar, sha);
            if (!a.Ok) return (1, "Copie des sources impossible : " + a.Erreur.Split('\n')[0]);
            TarFile.ExtractToDirectory(tar, sources, overwriteFiles: false);
            File.Delete(tar);
            var c = (o.Controle ?? Tests)(sources, journal);
            File.WriteAllText(journal, c.Texte + "\n" + c.Erreur);
            var resume = c.Texte.Split('\n').LastOrDefault(l => l.Contains("Passed!") || l.Contains("Failed!") || l.Contains("Réussi") || l.Contains("Échec"))?.Trim()
                         ?? (c.DelaiDepasse ? "délai dépassé" : $"code {c.Code}");
            var res = new Resultat(sha, Environnement(), c.Ok, "tests du cœur : " + resume, Etat.Maintenant(), journal);
            File.WriteAllText(Fichier(depot, sha), JsonSerializer.Serialize(res));
            Etat.Journal(depot, $"verification · {Inspection.Court(sha)} · {(res.Reussi ? "réussie" : "en échec")} · {res.Environnement}");
            if (res.Reussi && Directory.Exists(sources)) Directory.Delete(sources, true);
            return (res.Reussi ? 0 : 5, Phrase(res));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return (1, "Contrôle impossible : " + e.Message); }
    }

    public static string Phrase(Resultat r) =>
        $"Contrôle de {Inspection.Court(r.Sha)} {(r.Reussi ? "réussi" : "EN ÉCHEC")} le {r.Date} · {r.Detail}" + (r.Reussi ? "" : $" · journal : {r.Journal}");

    static Sortie Tests(string sources, string journal)
    {
        var dotnet = Commande.TrouverDotnet();
        return dotnet == null ? new Sortie(127, "", "SDK .NET introuvable", false)
                              : Commande.Lancer(dotnet, ["test", "core.tests", "-c", "Release", "--nologo"], sources, TimeSpan.FromMinutes(20));
    }

    /// <summary>Lance le contrôle dans un processus à part, pour ne pas faire attendre l'ouverture de la séance.</summary>
    public static bool LancerEnFond(string depot, string? dossierEtat, string sha)
    {
        var hote = System.Environment.ProcessPath;
        var dll = Path.Combine(AppContext.BaseDirectory, "Virex.Session.dll");
        if (hote == null || !File.Exists(dll)) return false;
        var info = new ProcessStartInfo(hote) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = depot };
        if (Path.GetFileNameWithoutExtension(hote).Equals("dotnet", StringComparison.OrdinalIgnoreCase)) info.ArgumentList.Add(dll);
        foreach (var a in new[] { "verifier", "--fond", "--depot", depot, "--reference", sha }) info.ArgumentList.Add(a);
        if (dossierEtat != null) { info.ArgumentList.Add("--etat"); info.ArgumentList.Add(dossierEtat); }
        try
        {
            var p = Process.Start(info)!;
            p.StandardInput.Close(); p.StandardOutput.Close(); p.StandardError.Close();   // rien ne retient la séance
            return true;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or InvalidOperationException) { return false; }
    }
}
