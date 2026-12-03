namespace Virex.Session;

public sealed record Worktree(string Chemin, string Branche, string Head);

/// <summary>Ce que l'on constate du dépôt, sans rien modifier.</summary>
public sealed class Inspection
{
    public string Racine = "", GitCommun = "", GitDir = "", Branche = "", Head = "";
    public string? Remote;
    public bool RemoteAttendu;
    public int Indexes, Modifies, NonSuivis, Conflits;
    public int? Avance, Retard;
    public string? Amont;
    public string? EtatIntermediaire;
    public List<Worktree> Worktrees = [];

    public bool Propre => Indexes == 0 && Modifies == 0 && Conflits == 0 && EtatIntermediaire == null;

    /// <summary>null si le dossier n'est pas un dépôt Git.</summary>
    public static Inspection? Lire(string dossier, string remote = "origin")
    {
        var racine = Commande.Git(dossier, "rev-parse", "--show-toplevel");
        if (!racine.Ok) return null;
        var i = new Inspection { Racine = Path.GetFullPath(racine.Texte) };
        // --path-format=absolute demande git 2.31 ; sinon le chemin relatif est résolu depuis la racine
        var commun = Commande.Git(i.Racine, "rev-parse", "--path-format=absolute", "--git-common-dir");
        if (!commun.Ok) commun = Commande.Git(i.Racine, "rev-parse", "--git-common-dir");
        var gitDir = Commande.Git(i.Racine, "rev-parse", "--absolute-git-dir");
        if (!commun.Ok || !gitDir.Ok) return null;
        i.GitCommun = Path.GetFullPath(commun.Texte, i.Racine);
        i.GitDir = Path.GetFullPath(gitDir.Texte, i.Racine);
        var head = Commande.Git(i.Racine, "rev-parse", "HEAD");
        i.Head = head.Ok ? head.Texte : "";
        var branche = Commande.Git(i.Racine, "symbolic-ref", "--short", "-q", "HEAD");
        i.Branche = branche.Ok ? branche.Texte : "(HEAD détachée)";
        var url = Commande.Git(i.Racine, "remote", "get-url", remote);
        i.Remote = url.Ok ? url.Texte : null;
        i.RemoteAttendu = i.Remote != null && i.Remote.TrimEnd('/').EndsWith("/Virex.git", StringComparison.OrdinalIgnoreCase)
                          || i.Remote != null && i.Remote.TrimEnd('/').EndsWith("/Virex", StringComparison.OrdinalIgnoreCase);

        foreach (var l in Commande.Git(i.Racine, "status", "--porcelain=v2", "--branch", "--untracked-files=all").Texte.Split('\n'))
        {
            if (l.StartsWith("# branch.upstream ")) i.Amont = l[18..];
            else if (l.StartsWith("# branch.ab "))
            {
                var p = l[12..].Split(' ');
                i.Avance = int.Parse(p[0].TrimStart('+')); i.Retard = int.Parse(p[1].TrimStart('-'));
            }
            else if (l.StartsWith("1 ") || l.StartsWith("2 "))
            {
                if (l[2] != '.') i.Indexes++;
                if (l[3] != '.') i.Modifies++;
            }
            else if (l.StartsWith("u ")) i.Conflits++;
            else if (l.StartsWith("? ")) i.NonSuivis++;
        }

        string Dans(string nom) => Path.Combine(i.GitDir, nom);
        if (File.Exists(Dans("MERGE_HEAD"))) i.EtatIntermediaire = "fusion en cours";
        else if (Directory.Exists(Dans("rebase-merge")) || Directory.Exists(Dans("rebase-apply"))) i.EtatIntermediaire = "rebase en cours";
        else if (File.Exists(Dans("CHERRY_PICK_HEAD"))) i.EtatIntermediaire = "cherry-pick en cours";
        else if (File.Exists(Dans("REVERT_HEAD"))) i.EtatIntermediaire = "revert en cours";
        else if (File.Exists(Dans("BISECT_LOG"))) i.EtatIntermediaire = "bisect en cours";

        string chemin = "", br = "", hd = "";
        foreach (var l in (Commande.Git(i.Racine, "worktree", "list", "--porcelain").Texte + "\n\n").Split('\n'))
        {
            if (l.StartsWith("worktree ")) chemin = l[9..];
            else if (l.StartsWith("HEAD ")) hd = l[5..];
            else if (l.StartsWith("branch ")) br = l[7..].Replace("refs/heads/", "");
            else if (l.StartsWith("detached")) br = "(détachée)";
            else if (l.Length == 0 && chemin.Length > 0) { i.Worktrees.Add(new Worktree(chemin, br, hd)); chemin = br = hd = ""; }
        }
        return i;
    }

    public static string Court(string sha) => sha.Length >= 7 ? sha[..7] : sha;

    /// <summary>Zone d'un fichier du dépôt, pour dire qui doit vérifier quoi.</summary>
    public static string Zone(string fichier) => fichier switch
    {
        _ when fichier.StartsWith("core/") || fichier.StartsWith("core.tests/") => "cœur",
        _ when fichier.StartsWith("windows/") => "Windows",
        _ when fichier.StartsWith("Sources/") || fichier.StartsWith("Resources/") || fichier == "Package.swift"
               || (!fichier.Contains('/') && fichier.EndsWith(".sh")) => "Mac",
        _ when fichier.StartsWith("collab/") => "collab",
        _ when fichier.StartsWith("tools/") || fichier.StartsWith(".github/") || fichier.StartsWith(".claude/") => "outils",
        _ => "autres",
    };
}
