using System.Diagnostics;

namespace Virex.Session;

/// <summary>Résultat d'une commande externe.</summary>
public sealed record Sortie(int Code, string Texte, string Erreur, bool DelaiDepasse)
{
    public bool Ok => Code == 0 && !DelaiDepasse;
}

/// <summary>Lance git, gh, dotnet ou claude sans jamais demander quoi que ce soit à l'utilisateur.</summary>
public static class Commande
{
    public static Sortie Lancer(string programme, IEnumerable<string> arguments, string? dossier = null, TimeSpan? delai = null)
    {
        var info = new ProcessStartInfo(programme)
        {
            RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
            UseShellExecute = false, CreateNoWindow = true,
            WorkingDirectory = dossier ?? Environment.CurrentDirectory,
        };
        foreach (var a in arguments) info.ArgumentList.Add(a);
        info.Environment["GIT_TERMINAL_PROMPT"] = "0";   // jamais de demande de mot de passe
        info.Environment["GIT_OPTIONAL_LOCKS"] = "0";    // git status n'écrit pas l'index
        info.Environment["GH_PROMPT_DISABLED"] = "1";
        info.Environment["GH_NO_UPDATE_NOTIFIER"] = "1";
        Process p;
        try { p = Process.Start(info)!; }
        catch (Exception e) { return new Sortie(127, "", e.Message, false); }
        p.StandardInput.Close();
        var texte = p.StandardOutput.ReadToEndAsync();
        var erreur = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit((int)(delai ?? TimeSpan.FromSeconds(60)).TotalMilliseconds))
        {
            try { p.Kill(entireProcessTree: true); } catch { }
            return new Sortie(-1, "", "délai dépassé", true);
        }
        p.WaitForExit();
        return new Sortie(p.ExitCode, texte.Result.TrimEnd(), erreur.Result.TrimEnd(), false);
    }

    public static Sortie Git(string dossier, params string[] arguments) => Lancer("git", arguments, dossier);
    public static Sortie Git(string dossier, TimeSpan delai, params string[] arguments) => Lancer("git", arguments, dossier, delai);

    /// <summary>dotnet dans le PATH, sinon ~/.dotnet (installation de Thomas sur Mac).</summary>
    public static string? TrouverDotnet()
    {
        var nom = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";
        foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            if (d.Length > 0 && File.Exists(Path.Combine(d, nom))) return Path.Combine(d, nom);
        var local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".dotnet", nom);
        return File.Exists(local) ? local : null;
    }

    public static bool ProcessusVivant(int pid)
    {
        try { using var p = Process.GetProcessById(pid); return !p.HasExited; }
        catch { return false; }
    }
}
