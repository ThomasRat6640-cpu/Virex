using System.Text.Json;

namespace Virex.Session;

public sealed record OptionsTache(string Depot, string? Sujet)
{
    public bool Prendre { get; init; }
    public string? Auteur { get; init; }        // thomas, enzo ou ethan ; sinon déduit de la branche courante
    public string? Branche { get; init; }       // sinon <auteur>/<sujet>
    public string? Distinct { get; init; }      // ce qui distingue ma partie d'un travail proche déjà visible
    public int? Rendre { get; init; }           // fermer ma prise
    public string Remote { get; init; } = "origin";
    public string Principale { get; init; } = "main";
    public IForge? Forge { get; init; }
    public string? DossierEtat { get; init; }
    public TimeSpan DelaiReseau { get; init; } = TimeSpan.FromSeconds(30);
}

public sealed class RapportTache
{
    public List<string> Lignes = [];
    public int Code;            // 0 libre ou pris · 1 usage · 4 état des autres inconnu · 7 déjà pris · 8 travail proche à examiner
    public int? Prise;          // numéro de MA prise
    public bool Inconnu;
    public List<string> Proches = [];
    public List<string> Voisins = [];   // un seul mot en commun : à lire, sans bloquer
    public string Texte => string.Join(Environment.NewLine, Lignes);
}

/// <summary>
/// Avant toute nouvelle tâche (collab/PROTOCOLE.md § 3) : chercher ce qui existe, puis réserver le sujet par une issue.
/// Deux prises simultanées : le plus petit numéro d'issue l'emporte, l'autre est refermée aussitôt.
/// </summary>
public static class Tache
{
    static readonly string[] Prenoms = ["thomas", "enzo", "ethan"];

    public static RapportTache Executer(OptionsTache o)
    {
        var r = new RapportTache();
        void L(string s) => r.Lignes.Add(s);
        var i = Inspection.Lire(o.Depot, o.Remote);
        if (i == null) { r.Code = 1; L($"Pas un dépôt Git : {o.Depot}"); return r; }
        var forge = o.Forge ?? new GhForge(i.Racine);
        var auteur = o.Auteur?.ToLowerInvariant() ?? Prenoms.FirstOrDefault(p => i.Branche.StartsWith(p + "/"));

        if (o.Rendre is { } n) return Rendre(r, forge, n, auteur);

        var mots = Texte.Mots(o.Sujet ?? "");
        if (mots.Count == 0) { r.Code = 1; L("Dire le sujet en quelques mots : session tache \"rotation des ombrières\" [--prendre --auteur ethan]"); return r; }
        if (o.Prendre && (auteur == null || !Prenoms.Contains(auteur))) { r.Code = 1; L("Qui prend le sujet ? Ajouter --auteur thomas|enzo|ethan."); return r; }
        var cle = Texte.Cle(o.Sujet!);
        L($"Sujet : « {o.Sujet} » (mots cherchés : {string.Join(", ", mots)})");

        // Toujours relever à nouveau : une séance ouverte depuis ce matin doit voir ce qui est arrivé depuis
        var fetch = Commande.Git(i.Racine, o.DelaiReseau, "-c", $"remote.{o.Remote}.mirror=false", "fetch", "--no-write-fetch-head", "--no-prune", "--quiet", "--refmap=",
                                 o.Remote, $"+refs/heads/*:refs/remotes/{o.Remote}/*");
        if (fetch.Ok)
        {
            var dossier = Etat.DossierDepot(Etat.DossierRacine(o.DossierEtat), i.GitCommun);
            using var verrou = Verrou.Prendre(dossier, i.Racine, out _);   // occupé : la séance en cours tient l'état, on n'écrit pas
            if (verrou != null) { var etat = Etat.Lire(dossier); etat.DernierReleveReussi = Etat.Maintenant(); etat.Ecrire(dossier); }
        }
        List<Ticket>? tickets = null; List<DemandePr>? prs = null; string? panne = fetch.Ok ? null : "relevé Git impossible";
        try { tickets = forge.Tickets(); prs = forge.Prs(); }
        catch (Exception e) { panne = e.Message; }
        r.Inconnu = panne != null;
        if (r.Inconnu) L($"ÉTAT DES AUTRES POSTES INCONNU ({panne}). La recherche ci-dessous ne vaut que pour ce qui est déjà sur ce poste.");

        var prises = (tickets ?? []).Select(Session.Prise.Lire).OfType<Session.Prise>().OrderBy(p => p.Numero).ToList();
        var exacte = prises.FirstOrDefault(p => p.Cle == cle);
        void Proche(string s) => r.Proches.Add(s);
        foreach (var p in prises.Where(p => p != exacte && Texte.Parle(mots, p.Sujet)))
            Proche($"sujet pris #{p.Numero} par {p.Qui} : « {p.Sujet} » · branche {p.Branche}");
        foreach (var p in (prs ?? []).Where(p => Texte.Parle(mots, p.Titre + " " + p.Branche) || p.Corps.Split('\n').Any(l => Texte.Parle(mots, l))))
            Proche($"PR #{p.Numero} de {p.Auteur} : {p.Titre} · branche {p.Branche} (essayer : gh pr checkout {p.Numero}, dans une copie à part)");
        foreach (var t in (tickets ?? []).Where(t => Session.Prise.Lire(t) == null && (Texte.Parle(mots, t.Titre) || t.Corps.Split('\n').Any(l => Texte.Parle(mots, l)))))
            Proche($"issue #{t.Numero} de {t.Auteur} : {t.Titre}");
        Local(i, o, mots, Proche);
        if (mots.Count > 1) Voisinage(i, o, mots, prises, prs ?? [], r);

        if (exacte != null)
        {
            var anterieure = exacte.Qui != auteur || !o.Prendre || !string.IsNullOrWhiteSpace(o.Distinct) ? null
                : prises.FirstOrDefault(p => p.Numero < exacte.Numero && p.Qui != auteur && Proches(mots, o.Sujet!, p)
                                             && !(tickets!.First(t => t.Numero == exacte.Numero).Corps.Contains("Partie distincte")));
            if (anterieure != null) { r.Code = 8; L($"Ma prise #{exacte.Numero} existe, mais #{anterieure.Numero} ({anterieure.Qui}), proche, est antérieure. La rendre (--rendre {exacte.Numero}) ou dire la partie distincte (--distinct)."); }
            else if (exacte.Qui == auteur) { r.Prise = exacte.Numero; L($"Ce sujet est déjà à toi : prise #{exacte.Numero}, branche {exacte.Branche}."); }
            else { r.Code = 7; Occupe(L, exacte); }
        }
        if (r.Proches.Count > 0)
        {
            L($"Travail proche déjà visible : {r.Proches.Count}");
            foreach (var p in r.Proches.Take(15)) L("  " + p);
            if (r.Proches.Count > 15) L($"  … et {r.Proches.Count - 15} autre(s)");
            L("Avant de coder : tester ou relire ce travail, ou prendre une partie distincte (--distinct \"ce que je fais et qu'il ne fait pas\").");
        }
        else if (exacte == null && !r.Inconnu && r.Voisins.Count == 0) L("Rien de proche trouvé. La recherche porte sur les mots : un même besoin dit autrement peut échapper, relire la liste « session start ».");
        if (r.Voisins.Count > 0)
        {
            L("Un seul mot en commun (à lire avant de coder, ne bloque pas) :");
            foreach (var v in r.Voisins.Take(10)) L("  " + v);
            if (r.Voisins.Count > 10) L($"  … et {r.Voisins.Count - 10} autre(s)");
        }
        if (o.Prendre && !r.Inconnu)   // une prise restée ouverte en double (relecture ratée) est refermée
            foreach (var d in prises.Where(p => p != exacte && p.Cle == cle && p.Qui == auteur))
                try { forge.Fermer(d.Numero, $"Doublon de #{exacte!.Numero}."); L($"Ma prise en double #{d.Numero} est refermée."); }
                catch (Exception e) { L($"À FERMER À LA MAIN : ma prise en double #{d.Numero} ({e.Message})."); }
        if (exacte != null) { if (r.Inconnu && r.Code == 0) r.Code = 4; return r; }

        if (r.Inconnu)
        {
            r.Code = 4;
            if (o.Prendre) L("Sujet NON réservé. Le travail local reste possible ; relancer la prise dès que GitHub répond, avant de partager.");
            return r;
        }
        if (!o.Prendre)
        {
            r.Code = r.Proches.Count > 0 ? 8 : 0;
            L($"Sujet non réservé. Pour le prendre : session tache \"{o.Sujet}\" --prendre --auteur {auteur ?? "<prénom>"}");
            return r;
        }
        if (r.Proches.Count > 0 && string.IsNullOrWhiteSpace(o.Distinct)) { r.Code = 8; L("Sujet NON réservé : dire d'abord la partie distincte (--distinct)."); return r; }

        var branche = o.Branche ?? $"{auteur}/{string.Join('-', mots.Take(4))}";
        var corps = $"Sujet réservé avant de coder (collab/PROTOCOLE.md § 3).\n\n- Qui : {auteur}\n- Branche : `{branche}`\n- Base commune : {Base(i, o)}\n"
                    + (string.IsNullOrWhiteSpace(o.Distinct) ? "" : $"- Partie distincte : {o.Distinct}\n")
                    + "\nFermer cette issue quand la PR est ouverte ou le sujet abandonné : `session tache --rendre <numéro>`.";
        int numero;
        try { numero = forge.Creer(Session.Prise.Titre(o.Sujet!, auteur!, branche), corps); }
        catch (Exception e) { r.Code = 4; r.Inconnu = true; L($"Prise non confirmée ({e.Message}). Vérifier sur GitHub avant de relancer : l'issue a pu être créée."); return r; }

        // Relire juste après : si quelqu'un a pris le même sujet en même temps, le plus ancien numéro le garde
        try
        {
            // Même sujet, ou sujet proche apparu depuis ma recherche (je ne l'ai donc pas examiné)
            var vues = prises.Select(p => p.Numero).ToHashSet();
            var gagnant = forge.Tickets().Select(Session.Prise.Lire).OfType<Session.Prise>()
                .Where(p => p.Numero < numero && (p.Cle == cle || (!vues.Contains(p.Numero) && p.Qui != auteur && Proches(mots, o.Sujet!, p))))
                .OrderBy(p => p.Numero).FirstOrDefault();
            if (gagnant != null)
            {
                r.Code = 7;
                try { forge.Fermer(numero, $"Prise simultanée : #{gagnant.Numero} est antérieure et garde le sujet."); L($"Ma prise #{numero} est refermée."); }
                catch (Exception e) { L($"À FERMER À LA MAIN : ma prise #{numero} ({e.Message})."); }
                Occupe(L, gagnant);
                return r;
            }
        }
        catch (Exception e) { r.Code = 4; r.Inconnu = true; r.Prise = numero; L($"Issue #{numero} créée mais non relue ({e.Message}) : relancer la même commande avant de coder."); return r; }
        r.Prise = numero;
        L($"Sujet réservé : #{numero} · {auteur} · branche {branche}. Les autres le voient dès maintenant.");
        return r;
    }

    static bool Proches(List<string> mots, string sujet, Session.Prise p) => Texte.Parle(mots, p.Sujet) || Texte.Parle(Texte.Mots(p.Sujet), sujet);

    static RapportTache Rendre(RapportTache r, IForge forge, int numero, string? auteur)
    {
        try
        {
            var p = forge.Tickets().Select(Session.Prise.Lire).OfType<Session.Prise>().FirstOrDefault(p => p.Numero == numero);
            if (p == null) { r.Code = 1; r.Lignes.Add($"#{numero} n'est pas une prise ouverte."); }
            else if (p.Qui != auteur) { r.Code = 7; r.Lignes.Add($"#{numero} est à {p.Qui} : on ne ferme pas la prise d'un autre (--auteur pour dire qui tu es)."); }
            else { forge.Fermer(numero, $"Sujet rendu par {auteur}."); r.Lignes.Add($"Prise #{numero} rendue."); }
        }
        catch (Exception e) { r.Code = 4; r.Inconnu = true; r.Lignes.Add($"Prise non rendue ({e.Message})."); }
        return r;
    }

    static void Occupe(Action<string> L, Prise p)
    {
        L($"DÉJÀ PRIS par {p.Qui} : #{p.Numero} « {p.Sujet} » · son travail : branche {p.Branche}.");
        L("Ne pas refaire la même chose. Proposer en commentaire de l'issue : tester, relire, ou prendre une partie distincte (autre sujet).");
    }

    static string Base(Inspection i, OptionsTache o)
    {
        var mb = Commande.Git(i.Racine, "merge-base", "HEAD", $"{o.Remote}/{o.Principale}");
        return mb.Ok ? Inspection.Court(mb.Texte) : "inconnue";
    }

    static void Voisinage(Inspection i, OptionsTache o, List<string> mots, List<Session.Prise> prises, List<DemandePr> prs, RapportTache r)
    {
        bool Un(string texte) => !Texte.Parle(mots, texte) && mots.Any(m => m.Length >= 5 && Texte.Parle([m], texte));
        bool DejaCite(string repere) => r.Proches.Any(p => p.Contains(repere));
        foreach (var p in prises.Where(p => Un(p.Sujet) && !DejaCite($"#{p.Numero} "))) r.Voisins.Add($"sujet pris #{p.Numero} par {p.Qui} : « {p.Sujet} » · {p.Branche}");
        foreach (var p in prs.Where(p => !DejaCite($"PR #{p.Numero} ") && (Un(p.Titre) || p.Corps.Split('\n').Any(Un)))) r.Voisins.Add($"PR #{p.Numero} : {p.Titre} · {p.Branche}");
        var log = Commande.Git(i.Racine, "log", "--source", $"--remotes={o.Remote}", "--branches", "--format=%h%x09%S%x09%an%x09%s", "-n", "2000");
        foreach (var c in log.Texte.Split('\n').Select(l => l.Split('\t')).Where(c => c.Length == 4 && Un(c[3]) && !DejaCite(c[0])).Take(5))
            r.Voisins.Add($"commit {c[0]} {c[2]} · {c[3]} · {c[1].Replace("refs/remotes/", "").Replace("refs/heads/", "")}");
    }

    /// <summary>Ce que le dépôt local sait déjà : registre des fonctions, tableau, commits hors de main.</summary>
    static void Local(Inspection i, OptionsTache o, List<string> mots, Action<string> proche)
    {
        var registre = Path.Combine(i.Racine, "collab", "fonctions.json");
        if (File.Exists(registre))
            try
            {
                foreach (var f in JsonDocument.Parse(File.ReadAllText(registre)).RootElement.GetProperty("fonctions").EnumerateArray())
                    if (Texte.Parle(mots, f.GetRawText()))
                        proche($"registre des fonctions : {f.GetProperty("id").GetString()} (main : {(f.TryGetProperty("main", out var m) ? m.GetString() : "?")})");
            }
            catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { proche("registre collab/fonctions.json illisible : à lire à la main"); }
        var tableau = Path.Combine(i.Racine, "collab", "TABLEAU.md");
        if (File.Exists(tableau))
            foreach (var l in File.ReadAllLines(tableau).Where(l => l.StartsWith('|') && Texte.Parle(mots, l)).Take(5))
                proche("tableau : " + (l.Length > 140 ? l[..140] + "…" : l));
        var main = $"{o.Remote}/{o.Principale}";
        if (!Commande.Git(i.Racine, "rev-parse", "--verify", "-q", main).Ok) return;
        // Chaque commit avec la référence par laquelle on l'atteint (%S), pour dire où trouver le travail
        var log = Commande.Git(i.Racine, "log", "--source", $"--remotes={o.Remote}", "--branches", "--format=%h%x09%S%x09%an%x09%s", "-n", "2000");
        var vus = new HashSet<string>();
        foreach (var c in log.Texte.Split('\n').Select(l => l.Split('\t')).Where(c => c.Length == 4 && Texte.Parle(mots, c[3])))
        {
            var integre = Commande.Git(i.Racine, "merge-base", "--is-ancestor", c[0], main).Ok;
            if (vus.Add(integre ? "main" : c[1]))
                proche(integre ? $"déjà dans {main} : {c[0]} {c[2]} · {c[3]}" : $"commit hors de main : {c[0]} {c[2]} · {c[3]} · sur {c[1].Replace("refs/remotes/", "").Replace("refs/heads/", "")}");
            if (vus.Count >= 8) break;
        }
    }
}
