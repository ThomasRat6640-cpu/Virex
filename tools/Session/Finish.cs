using System.Text.Json;

namespace Virex.Session;

/// <summary>Accès à GitHub pour les PR (remplaçable dans les tests).</summary>
public interface IGitHub
{
    /// <summary>PR ouverte dont la tête est cette branche : (numéro, base, url), null s'il n'y en a pas ; exception si gh est injoignable.</summary>
    (int Numero, string Base, string Url)? PrOuverte(string depot, string branche);
    string CreerPrBrouillon(string depot, string branche, string base_, string titre, string corps);
}

public sealed class GhCli : IGitHub
{
    public (int, string, string)? PrOuverte(string depot, string branche)
    {
        var s = Commande.Lancer("gh", ["pr", "list", "--state", "open", "--head", branche, "--json", "number,baseRefName,url"], depot, TimeSpan.FromSeconds(30));
        if (!s.Ok) throw new InvalidOperationException("gh pr list : " + s.Erreur);
        var prs = JsonDocument.Parse(s.Texte).RootElement.EnumerateArray().ToList();
        if (prs.Count == 0) return null;
        return (prs[0].GetProperty("number").GetInt32(), prs[0].GetProperty("baseRefName").GetString() ?? "", prs[0].GetProperty("url").GetString() ?? "");
    }

    public string CreerPrBrouillon(string depot, string branche, string base_, string titre, string corps)
    {
        var s = Commande.Lancer("gh", ["pr", "create", "--draft", "--base", base_, "--head", branche, "--title", titre, "--body", corps], depot, TimeSpan.FromSeconds(60));
        if (!s.Ok) throw new InvalidOperationException("gh pr create : " + s.Erreur);
        return s.Texte.Trim();
    }
}

public sealed record Controle(string Nom, string Os, string[] Commande);   // Os : tous, mac, windows

public sealed record OptionsFinish(string Depot)
{
    public string? DossierEtat { get; init; }
    public string? Base { get; init; }               // base de la PR ; obligatoire pour publier
    public bool Controler { get; init; }             // lancer les contrôles faisables sur ce poste
    public string? Noter { get; init; }              // résumé de la séance : écrit dans TABLEAU et CONVERSATIONS (commit ciblé)
    public string? Auteur { get; init; }             // thomas, enzo ou ethan ; sinon déduit du nom de la branche
    public bool Publier { get; init; }
    public string Remote { get; init; } = "origin";
    public IGitHub GitHub { get; init; } = new GhCli();
    public Func<Controle, string, Sortie>? LancerControle { get; init; }   // (contrôle, dossier du dépôt) ; pour les tests
    public TimeSpan DelaiReseau { get; init; } = TimeSpan.FromSeconds(60);
}

public sealed class RapportFinish
{
    public List<string> Lignes = [];
    public int Code;   // 0 fait · 1 pas un dépôt · 4 publication refusée ou en attente · 5 contrôle en échec · 6 notes non commitées
    public Dictionary<string, List<string>> Zones = [];
    public List<string> HorsPerimetre = [], NonSuivis = [], Interdits = [];
    public List<Controle> AFaire = [];
    public List<(Controle Controle, bool Reussi)> Faits = [];
    public bool NotesEcrites, Pousse, PrCreee, PrReutilisee, PartageEnAttente, ShaValide;
    public string? Pr;
    public string Texte => string.Join(Environment.NewLine, Lignes);
}

/// <summary>Fin de séance (collab/PROTOCOLE.md § 3). Ne publie rien sans --publier ; ne force jamais un push.</summary>
public static class Finish
{
    static readonly string[] Prenoms = ["thomas", "enzo", "ethan"];

    public static RapportFinish Executer(OptionsFinish o)
    {
        var r = new RapportFinish();
        void L(string s) => r.Lignes.Add(s);
        var i = Inspection.Lire(o.Depot, o.Remote);
        if (i == null) { r.Code = 1; L($"Pas un dépôt Git : {o.Depot}"); return r; }
        var auteur = o.Auteur ?? (i.Branche.Contains('/') && Prenoms.Contains(i.Branche.Split('/')[0]) ? i.Branche.Split('/')[0] : null);
        var distanteBase = o.Base == null ? $"{o.Remote}/main" : (o.Base.Contains('/') && o.Base.StartsWith(o.Remote + "/") ? o.Base : $"{o.Remote}/{o.Base}");
        var head = i.Head;
        L($"Virex · fin de séance · {Etat.Maintenant()}");
        L($"Branche : {i.Branche} · HEAD {Inspection.Court(head)} · auteur : {auteur ?? "inconnu (--auteur thomas|enzo|ethan)"}");
        if (i.EtatIntermediaire != null) L($"Attention : {i.EtatIntermediaire}. Rien ne sera noté ni publié.");

        // 1. Constater : commits depuis la base, index, fichiers modifiés et non suivis, rangés par zone
        var mb = Commande.Git(i.Racine, "merge-base", "HEAD", distanteBase);
        var depuis = mb.Ok ? mb.Texte : null;
        L(depuis == null ? $"Base {distanteBase} introuvable : seuls les changements non commités sont regardés."
                         : $"Base : {distanteBase} (point commun {Inspection.Court(depuis)}){(o.Base == null ? " · par défaut, --base pour la changer" : "")}");
        var fichiers = new SortedSet<string>(StringComparer.Ordinal);
        string[] Noms(params string[] a) => Commande.Git(i.Racine, ["-c", "core.quotePath=false", .. a]).Texte.Split('\0', StringSplitOptions.RemoveEmptyEntries);
        if (depuis != null) foreach (var f in Noms("diff", "-z", "--name-only", depuis, "HEAD")) fichiers.Add(f);
        foreach (var f in Noms("diff", "-z", "--name-only", "--cached")) fichiers.Add(f);
        foreach (var f in Noms("diff", "-z", "--name-only")) fichiers.Add(f);
        r.NonSuivis = Noms("ls-files", "-z", "--others", "--exclude-standard").ToList();
        foreach (var f in fichiers)
        {
            var z = Inspection.Zone(f);
            if (!r.Zones.TryGetValue(z, out var liste)) r.Zones[z] = liste = [];
            liste.Add(f);
            if (f.StartsWith("collab/") && f.Split('/') is [_, var p, ..] && Prenoms.Contains(p) && p != auteur) r.HorsPerimetre.Add(f);
            if (Interdit(f)) r.Interdits.Add(f);
        }
        L(fichiers.Count == 0 ? "Aucun changement depuis la base." : $"{fichiers.Count} fichier(s) changé(s) : " + string.Join(", ", r.Zones.OrderBy(z => z.Key).Select(z => $"{z.Key} {z.Value.Count}")));
        foreach (var z in r.Zones.OrderBy(z => z.Key))
            L($"  {z.Key} : {string.Join(", ", z.Value.Take(12))}{(z.Value.Count > 12 ? $" … et {z.Value.Count - 12} autre(s)" : "")}");
        foreach (var f in r.HorsPerimetre) L($"  Hors périmètre (espace d'un autre) : {f}");
        foreach (var f in r.Interdits) L($"  À ne pas publier (secret, modèle ou gros fichier) : {f}");
        if (r.NonSuivis.Count > 0) L($"Non suivis, hors du lot : {string.Join(", ", r.NonSuivis.Take(8))}{(r.NonSuivis.Count > 8 ? "…" : "")}");
        if (i.Indexes + i.Modifies > 0) L($"Non commités : {i.Indexes} indexé(s), {i.Modifies} modifié(s) (les contrôles portent sur l'état du dossier, pas sur un commit).");

        // 2. Contrôles selon l'impact
        var controles = ControlesPour(r.Zones.Keys);
        var ici = OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "mac" : "linux";
        foreach (var c in controles)
        {
            var faisableIci = c.Os == "tous";   // les builds natifs sont longs : toujours listés, jamais lancés tout seuls
            if (o.Controler && faisableIci && i.EtatIntermediaire == null)
            {
                var s = (o.LancerControle ?? LancerParDefaut)(c, i.Racine);   // toujours dans le dépôt visé, jamais le dossier courant
                r.Faits.Add((c, s.Ok));
                L($"Contrôle {(s.Ok ? "réussi" : "EN ÉCHEC")} : {c.Nom} ({string.Join(' ', c.Commande)}) sur {ici}, {Inspection.Court(head)}{(i.Propre ? "" : " + changements non commités")}");
                Etat.Journal(Etat.DossierDepot(Etat.DossierRacine(o.DossierEtat), i.GitCommun),
                             $"finish · contrôle {c.Nom} · {(s.Ok ? "réussi" : "échec")} · {ici} · {Inspection.Court(head)}{(i.Propre ? "" : "+local")}");
            }
            else r.AFaire.Add(c);
        }
        foreach (var c in r.AFaire)
            L($"Contrôle à faire{(c.Os == "tous" || c.Os == ici ? "" : $" (sur {(c.Os == "mac" ? "Mac" : "Windows")})")} : {c.Nom} · {string.Join(' ', c.Commande)}");
        if (r.Faits.Any(f => !f.Reussi)) r.Code = 5;

        // Le dernier SHA validé n'avance que si tous les contrôles lancés ont réussi, sur un commit exact (dossier propre)
        var dossierEtat = Etat.DossierDepot(Etat.DossierRacine(o.DossierEtat), i.GitCommun);
        // Un fichier non suivi dans une zone compilée changerait ce qui est testé : alors le commit n'est pas validé
        var nonSuivisCompiles = r.NonSuivis.Where(f => Inspection.Zone(f) is "cœur" or "outils" or "Mac" or "Windows").ToList();
        if (r.Faits.Count > 0 && r.Faits.All(f => f.Reussi) && i.Propre && nonSuivisCompiles.Count == 0)
        {
            using var verrou = Verrou.Prendre(dossierEtat, i.Racine, out _);   // start et tache écrivent le même état
            if (verrou == null) L("Dernier SHA validé non enregistré : une autre séance tient le verrou. Relancer finish --controler.");
            else
            {
                var etat = Etat.Lire(dossierEtat);
                etat.DernierShaValide = head; etat.DernierShaValideDate = Etat.Maintenant();
                etat.Ecrire(dossierEtat); r.ShaValide = true;
                L($"Dernier SHA validé de ce poste : {Inspection.Court(head)}.");
            }
        }

        // 3. Noter la séance (seulement avec --noter) : commit ciblé des deux fichiers, sans doublon
        if (o.Noter != null)
        {
            if (auteur == null) L("Notes non écrites : auteur inconnu (--auteur thomas|enzo|ethan).");
            else if (i.EtatIntermediaire != null) L("Notes non écrites : opération Git en cours.");
            else Noter(i, auteur, o.Noter, r, L);
        }

        // 4. Publier (seulement avec --publier)
        if (o.Publier) Publier(o, auteur, r, L);
        else L("Rien n'est publié (pour pousser la branche et créer ou mettre à jour la PR : session finish --publier --base <branche>).");
        return r;
    }

    static bool Interdit(string f)
    {
        var n = Path.GetFileName(f).ToLowerInvariant();
        return n == ".env" || n.StartsWith(".env.") || n.EndsWith(".pem") || n.EndsWith(".key") || n.EndsWith(".p12") || n.Contains("credentials")
               || n.EndsWith(".gguf") || f.StartsWith("ia/") || n == "settings.local.json";
    }

    public static List<Controle> ControlesPour(IEnumerable<string> zones)
    {
        var z = zones.ToHashSet();
        var l = new List<Controle>();
        if (z.Contains("cœur")) l.Add(new("Tests du cœur", "tous", ["dotnet", "test", "core.tests", "-c", "Release"]));
        if (z.Contains("outils")) l.Add(new("Tests de l'outil de séance", "tous", ["dotnet", "test", "tools/Session.Tests", "-c", "Release"]));
        if (z.Contains("cœur") || z.Contains("Mac"))
            l.Add(new("App Mac : build et selftest", "mac", ["core/build_native.sh", "&&", "swift", "build", "&&", "Virex", "--selftest", "<dossier>"]));
        if (z.Contains("cœur") || z.Contains("Windows"))
            l.Add(new("App Windows : build et capture", "windows", ["dotnet", "build", "windows/Virex.Windows/Virex.Windows.csproj", "-c", "Release", "-r", "win-x64", "&&", "Virex.exe", "--snapshot", "<dossier>"]));
        return l;
    }

    static Sortie LancerParDefaut(Controle c, string depot)
    {
        var prog = c.Commande[0] == "dotnet" ? Commande.TrouverDotnet() ?? "dotnet" : c.Commande[0];
        return Commande.Lancer(prog, c.Commande.Skip(1), depot, TimeSpan.FromMinutes(20));
    }

    static void Noter(Inspection i, string auteur, string resume, RapportFinish r, Action<string> L)
    {
        var date = DateTime.Now.ToString("dd/MM/yyyy");
        // Repère tiré du résumé (pas du commit : le commit des notes change lui-même HEAD) : relancer ne duplique rien
        var empreinte = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(i.Branche + "\n" + resume)))[..10].ToLowerInvariant();
        var marque = $"<!-- session {i.Branche} {empreinte} -->";
        var conv = Path.Combine(i.Racine, "collab", auteur, "CONVERSATIONS.md");
        var tableau = Path.Combine(i.Racine, "collab", "TABLEAU.md");
        var changes = new List<string>();
        Directory.CreateDirectory(Path.GetDirectoryName(conv)!);
        var texteConv = File.Exists(conv) ? File.ReadAllText(conv) : $"# Conversations de {char.ToUpper(auteur[0])}{auteur[1..]} avec son Claude\n";
        if (!texteConv.Contains(marque))
        {
            var bloc = $"\n### {date} — {i.Branche} ({Inspection.Court(i.Head)})\n{marque}\n- {resume}\n"
                     + (r.Faits.Count > 0 ? "- Contrôles : " + string.Join(" ; ", r.Faits.Select(f => $"{f.Controle.Nom} {(f.Reussi ? "réussi" : "en échec")}")) + "\n" : "")
                     + (r.AFaire.Count > 0 ? "- À faire : " + string.Join(" ; ", r.AFaire.Select(c => c.Nom)) + "\n" : "");
            File.WriteAllText(conv, texteConv.TrimEnd('\n') + "\n" + bloc);
            changes.Add(conv);
        }
        if (File.Exists(tableau))
        {
            var lignes = File.ReadAllLines(tableau).ToList();
            var etat = r.Faits.Any(f => !f.Reussi) ? "contrôle en échec" : r.AFaire.Count > 0 ? "à vérifier : " + string.Join(", ", r.AFaire.Select(c => c.Nom)) : "fait";
            var nouvelle = $"| {char.ToUpper(auteur[0])}{auteur[1..]} | {resume.Replace('|', '/')} | {i.Branche} | {etat} ({date}) |";   // sans SHA : le commit des notes le change
            var k = lignes.FindIndex(l => l.StartsWith('|') && l.Split('|') is { Length: > 4 } c && c[3].Trim() == i.Branche);
            if (k >= 0) { if (lignes[k] != nouvelle) { lignes[k] = nouvelle; changes.Add(tableau); } }
            else { lignes.Add(nouvelle); changes.Add(tableau); }
            if (changes.Contains(tableau)) File.WriteAllLines(tableau, lignes);
        }
        // Un bloc déjà écrit mais resté non commité (commit précédent en échec) est commité maintenant
        foreach (var f in new[] { conv, tableau })
            if (!changes.Contains(f) && File.Exists(f) && Commande.Git(i.Racine, "status", "--porcelain", "--", f).Texte.Length > 0
                && Commande.Git(i.Racine, "diff", "HEAD", "--", f).Texte.Contains(f == conv ? marque : $"| {i.Branche} |"))
                changes.Add(f);
        if (changes.Count == 0) { L("Notes déjà à jour et commitées."); return; }
        var rel = changes.Select(c => Path.GetRelativePath(i.Racine, c).Replace('\\', '/')).ToArray();
        // Commit ciblé : seulement ces deux fichiers, le reste de l'index n'est pas touché
        var ajout = Commande.Git(i.Racine, ["add", "--", .. rel]);
        var commit = ajout.Ok ? Commande.Git(i.Racine, ["commit", "-q", "-m", $"Collab : séance du {date} ({i.Branche})", "--", .. rel]) : ajout;
        r.NotesEcrites = commit.Ok;
        if (!commit.Ok) r.Code = r.Code == 0 ? 6 : r.Code;
        L(commit.Ok ? $"Notes écrites et commitées : {string.Join(", ", rel)}." : $"Notes écrites mais PAS commitées ({(commit.Erreur + commit.Texte).Split('\n')[0]}) : relancer session finish --noter pour les commiter.");
    }

    static void Publier(OptionsFinish o, string? auteur, RapportFinish r, Action<string> L)
    {
        void Refus(string pourquoi) { r.Code = r.Code == 0 ? 4 : r.Code; L($"Publication refusée : {pourquoi}."); }
        var i = Inspection.Lire(o.Depot, o.Remote)!;   // relu : les notes ont pu ajouter un commit
        if (o.Base == null) { Refus("--base <branche> est obligatoire (base de la PR, par exemple main)"); return; }
        if (i.Branche == "(HEAD détachée)" || i.Branche == "main" || i.Branche == o.Base) { Refus($"on ne publie que depuis une branche de sujet, pas {i.Branche}"); return; }
        if (i.EtatIntermediaire != null) { Refus(i.EtatIntermediaire); return; }
        if (!i.Propre) { Refus("des changements ne sont pas commités (commiter d'abord ce qui doit partir)"); return; }
        if (r.Interdits.Count > 0) { Refus("fichiers à ne pas publier dans le lot : " + string.Join(", ", r.Interdits)); return; }
        if (r.Code == 5) { Refus("un contrôle est en échec"); return; }

        var fetch = Commande.Git(i.Racine, o.DelaiReseau, "-c", $"remote.{o.Remote}.mirror=false", "fetch", "--no-write-fetch-head", "--no-prune", "--quiet", "--refmap=",
                                 o.Remote, $"+refs/heads/*:refs/remotes/{o.Remote}/*");
        if (!fetch.Ok) { EnAttente(o, i, r, L, "réseau absent ou remote injoignable"); return; }
        var distante = $"{o.Remote}/{i.Branche}";
        if (Commande.Git(i.Racine, "rev-parse", "--verify", "-q", distante).Ok && !Commande.Git(i.Racine, "merge-base", "--is-ancestor", distante, "HEAD").Ok)
        { Refus($"{distante} a des commits absents d'ici (divergence) : récupérer et intégrer d'abord, jamais de push forcé"); return; }
        if (!Commande.Git(i.Racine, "rev-parse", "--verify", "-q", $"{o.Remote}/{o.Base}").Ok) { Refus($"la base {o.Remote}/{o.Base} n'existe pas"); return; }
        // Après le relevé : tout ce qui va partir (commits absents du remote, et diff depuis la base fraîche) est revu.
        // Si git ne peut pas donner ces listes, on ne publie pas (une liste vide ne prouve rien).
        var mbFrais = Commande.Git(i.Racine, "merge-base", "HEAD", $"{o.Remote}/{o.Base}");
        var log = Commande.Git(i.Racine, "-c", "core.quotePath=false", "log", "-z", "--name-only", "--format=", "HEAD", "--not", $"--remotes={o.Remote}");
        var diff = mbFrais.Ok ? Commande.Git(i.Racine, "-c", "core.quotePath=false", "diff", "-z", "--name-only", mbFrais.Texte, "HEAD") : mbFrais;
        if (!log.Ok || !diff.Ok)
        { Refus("impossible de lister ce qui va partir (" + ((!log.Ok ? log.Erreur : diff.Erreur).Split('\n')[0]) + ")"); return; }
        static IEnumerable<string> Liste(string t) => t.Split('\0', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim('\n')).Where(x => x.Length > 0);
        var interdits = Liste(log.Texte).Concat(Liste(diff.Texte)).Where(Interdit).Distinct().ToList();
        if (interdits.Count > 0) { r.Interdits = r.Interdits.Union(interdits).ToList(); Refus("fichiers à ne pas publier dans ce qui va partir : " + string.Join(", ", interdits)); return; }

        var push = Commande.Git(i.Racine, o.DelaiReseau, "push", "--quiet", "--set-upstream", o.Remote, $"HEAD:refs/heads/{i.Branche}");
        if (!push.Ok) { EnAttente(o, i, r, L, "push impossible : " + push.Erreur.Split('\n')[0]); return; }
        r.Pousse = true;
        L($"Branche poussée : {i.Branche} ({Inspection.Court(i.Head)}), sans forcer.");

        try
        {
            var pr = o.GitHub.PrOuverte(i.Racine, i.Branche);
            if (pr is { } p)
            {
                r.PrReutilisee = true; r.Pr = p.Url;
                L($"PR existante réutilisée : #{p.Numero} {p.Url}" + (p.Base != o.Base ? $" · sa base est {p.Base}, pas {o.Base} : à changer à la main si voulu" : ""));
            }
            else
            {
                var titre = Commande.Git(i.Racine, "log", "-1", "--format=%s").Texte;
                var corps = string.Join("\n", r.Lignes.Where(l => l.StartsWith("Contrôle") || l.Contains("fichier(s) changé(s)")))
                            + "\n\nPR créée par session finish (collab/PROTOCOLE.md). Recette par l'autre OS si l'interface, le format ou le paquet changent.";
                r.Pr = o.GitHub.CreerPrBrouillon(i.Racine, i.Branche, o.Base, $"[{auteur ?? "?"}] {titre}", corps);
                r.PrCreee = true;
                L($"PR brouillon créée vers {o.Base} : {r.Pr}");
            }
        }
        catch (Exception e) { EnAttente(o, i, r, L, "PR non relevée ou non créée (" + e.Message.Split('\n')[0] + ") ; la branche est poussée"); }
    }

    static void EnAttente(OptionsFinish o, Inspection i, RapportFinish r, Action<string> L, string pourquoi)
    {
        r.PartageEnAttente = true; r.Code = r.Code == 0 ? 4 : r.Code;
        var dossier = Etat.DossierDepot(Etat.DossierRacine(o.DossierEtat), i.GitCommun);
        Etat.Journal(dossier, $"finish · partage en attente · {i.Branche} · {Inspection.Court(i.Head)} · {pourquoi}");
        L($"Partage en attente : {pourquoi}. Rien n'est perdu ; relancer session finish --publier plus tard.");
    }
}
