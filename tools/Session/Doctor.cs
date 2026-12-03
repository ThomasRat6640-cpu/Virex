using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Virex.Session;

public sealed record OptionsDoctor(string Depot)
{
    public string? DossierEtat { get; init; }
    public bool LeverVerrou { get; init; }
    public bool SansIa { get; init; }
    public bool? ScriptWindows { get; init; }   // null : le script de cet OS
}

public sealed record FichierIa(string Chemin, string Attendu, string Etat);   // Etat : ok, absent, empreinte fausse

public sealed class RapportDoctor
{
    public List<string> Lignes = [];
    public int Problemes;
    public List<FichierIa> Ia = [];
    public bool VerrouLeve;
    public string Texte => string.Join(Environment.NewLine, Lignes);
}

/// <summary>Diagnostic du poste (collab/PROTOCOLE.md § 6). Seule écriture possible : lever un verrou orphelin, sur demande.</summary>
public static partial class Doctor
{
    public static RapportDoctor Executer(OptionsDoctor o)
    {
        var r = new RapportDoctor();
        void Ok(string s) => r.Lignes.Add("  ok    " + s);
        void Ko(string s) { r.Lignes.Add("  À FAIRE " + s); r.Problemes++; }
        r.Lignes.Add($"Virex · diagnostic du poste {Environment.MachineName} · {Etat.Maintenant()}");

        r.Lignes.Add("Outils");
        var git = Commande.Lancer("git", ["--version"]);
        if (git.Ok) Ok(git.Texte); else Ko("git introuvable");
        var gh = Commande.Lancer("gh", ["--version"]);
        if (gh.Ok)
        {
            Ok(gh.Texte.Split('\n')[0]);
            var auth = Commande.Lancer("gh", ["auth", "status", "--hostname", "github.com"], delai: TimeSpan.FromSeconds(20));
            if (auth.Ok) Ok("gh connecté à github.com"); else Ko("gh non connecté (gh auth login --hostname github.com --web)");
        }
        else Ko("gh introuvable (nécessaire pour lister et créer les PR)");
        var dotnet = Commande.TrouverDotnet();
        if (dotnet == null) Ko("SDK .NET introuvable (ni dans le PATH, ni dans ~/.dotnet)");
        else
        {
            var sdks = Commande.Lancer(dotnet, ["--list-sdks"]);
            if (sdks.Ok && sdks.Texte.Split('\n').Any(l => l.StartsWith("8."))) Ok($"SDK .NET 8 ({dotnet})");
            else Ko($"SDK .NET 8 absent ({dotnet})");
        }
        var claude = Commande.Lancer("claude", ["--version"], delai: TimeSpan.FromSeconds(20));
        if (claude.Ok) Ok("Claude Code " + claude.Texte.Split('\n')[0]); else r.Lignes.Add("  info  Claude Code non trouvé dans le PATH");

        var i = Inspection.Lire(o.Depot);
        r.Lignes.Add("Dépôt");
        if (i == null) { Ko($"pas un dépôt Git : {o.Depot}"); return r; }
        Ok(i.Racine);
        if (i.RemoteAttendu) Ok($"remote origin : {i.Remote}"); else Ko($"remote origin inattendu : {i.Remote ?? "absent"} (attendu …/Virex.git)");
        if (i.EtatIntermediaire != null) Ko($"{i.EtatIntermediaire} dans ce worktree");

        var dossier = Etat.DossierDepot(Etat.DossierRacine(o.DossierEtat), i.GitCommun);
        var etat = Etat.Lire(dossier);
        r.Lignes.Add("Séances");
        r.Lignes.Add($"  info  état du poste : {dossier}");
        r.Lignes.Add($"  info  dernier relevé réussi : {etat.DernierReleveReussi ?? "aucun"} · dernier SHA validé : {etat.DernierShaValide ?? "aucun"}");
        var fichierVerrou = Verrou.Chemin(dossier);
        string? texteVerrou = null;
        try { texteVerrou = File.ReadAllText(fichierVerrou); } catch { }
        var v = Verrou.LireInfo(dossier);
        if (v == null) Ok("aucun verrou");
        else if (!Verrou.Orphelin(v, dossier))
            r.Lignes.Add(v.Pid > 0 ? $"  info  séance en cours : processus {v.Pid} sur {v.Poste} depuis {v.Debut}" : "  info  verrou en cours d'écriture (moins d'une minute)");
        else if (!o.LeverVerrou) Ko($"verrou orphelin (processus {v.Pid} du {v.Debut}) : session doctor --lever-verrou");
        else if (File.Exists(Path.Combine(dossier, "levee.lock")))
            Ko($"un autre diagnostic lève le verrou, ou un diagnostic a été interrompu : si aucun ne tourne, supprimer à la main {Path.Combine(dossier, "levee.lock")}");
        else if (texteVerrou == null || !LeverSousExclusion(dossier, fichierVerrou, texteVerrou))
            Ko("verrou modifié pendant le diagnostic, ou autre diagnostic en cours : relancer session doctor");
        else
        {
            r.VerrouLeve = true;
            Etat.Journal(dossier, $"doctor · verrou orphelin levé (processus {v.Pid} du {v.Debut})");
            Ok($"verrou orphelin levé (processus {v.Pid} du {v.Debut})");
        }

        r.Lignes.Add("IA embarquée");
        if (o.SansIa) r.Lignes.Add("  info  contrôle des empreintes non demandé (--sans-ia)");
        else VerifierIa(i.Racine, o.ScriptWindows ?? OperatingSystem.IsWindows(), r, Ok, Ko);

        r.Lignes.Add(r.Problemes == 0 ? "Tout est en ordre." : $"{r.Problemes} point(s) à faire.");
        return r;
    }

    /// <summary>
    /// Un seul diagnostic à la fois peut lever un verrou (fichier levee.lock créé en exclusif) : sinon deux diagnostics
    /// pourraient juger le même orphelin et le second supprimer le verrou neuf d'une séance. start ne peut pas créer son
    /// verrou tant que l'orphelin existe (création exclusive) : comparer puis supprimer sous cette exclusion est sûr.
    /// levee.lock n'est jamais supprimé automatiquement, même ancien (sinon la même course revient) : s'il reste après un
    /// diagnostic interrompu, on le supprime à la main.
    /// </summary>
    static bool LeverSousExclusion(string dossier, string fichierVerrou, string texte)
    {
        var levee = Path.Combine(dossier, "levee.lock");
        try
        {
            using var exclusif = new FileStream(levee, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            return SupprimerSiInchange(fichierVerrou, texte);
        }
        catch (IOException) { return false; }
    }

    /// <summary>Supprime le verrou seulement si son contenu est exactement celui qui a été jugé orphelin.</summary>
    static bool SupprimerSiInchange(string fichier, string texte)
    {
        try
        {
            if (File.ReadAllText(fichier) != texte) return false;
            File.Delete(fichier);
            return true;
        }
        catch { return false; }
    }

    [GeneratedRegex(@"^\s*[Pp]rendre\s+(?:""[^""]*""|\S+)\s+""?(ia[\\/][^""\s]+)""?\s+""?([0-9a-f]{64})""?", RegexOptions.Multiline)]
    private static partial Regex LignePrendre();

    /// <summary>Lit les empreintes attendues dans le script de téléchargement de cet OS.</summary>
    public static List<(string Fichier, string Sha)> EmpreintesAttendues(string racine, bool windows)
    {
        var script = Path.Combine(racine, "tools", windows ? "telecharger_ia.ps1" : "telecharger_ia.sh");
        if (!File.Exists(script)) return [];
        return LignePrendre().Matches(File.ReadAllText(script))
            .Select(m => (m.Groups[1].Value.Replace('\\', '/'), m.Groups[2].Value)).ToList();
    }

    static void VerifierIa(string racine, bool windows, RapportDoctor r, Action<string> Ok, Action<string> Ko)
    {
        var attendues = EmpreintesAttendues(racine, windows);
        if (attendues.Count == 0) { Ko("empreintes de l'IA introuvables dans tools/telecharger_ia.*"); return; }
        foreach (var (fichier, sha) in attendues)
        {
            var chemin = Path.Combine(racine, fichier.Replace('/', Path.DirectorySeparatorChar));
            string etatF;
            if (!File.Exists(chemin)) { etatF = "absent"; r.Lignes.Add($"  info  {fichier} absent (l'app se construit sans IA ; tools/telecharger_ia.* pour l'ajouter)"); }
            else
            {
                using var s = File.OpenRead(chemin);
                var h = Convert.ToHexString(SHA256.HashData(s)).ToLowerInvariant();
                etatF = h == sha ? "ok" : "empreinte fausse";
                if (h == sha) Ok($"{fichier} : empreinte conforme"); else Ko($"{fichier} : empreinte fausse ({h[..12]}… au lieu de {sha[..12]}…), fichier incomplet ou corrompu");
            }
            r.Ia.Add(new FichierIa(fichier, sha, etatF));
        }
    }
}
