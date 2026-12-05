namespace Virex.Session;

public sealed record OptionsStart(string Depot)
{
    public string? DossierEtat { get; init; }
    public bool Court { get; init; }              // lecture locale seulement : ni réseau, ni verrou, ni écriture
    public bool Actualiser { get; init; }         // avance rapide de main, seulement si toutes les conditions sont réunies
    public bool AvecGh { get; init; } = true;
    public IForge? Forge { get; init; }           // GitHub ; pour les tests
    public bool Ouverture { get; init; }          // ouverture de séance (hook) : délais courts, contrôle du dernier état intégré
    public bool Verifier { get; init; } = true;   // à l'ouverture, lancer en fond le contrôle s'il manque
    public Func<string, bool>? LancerVerification { get; init; }   // (sha) ; pour les tests
    public string Remote { get; init; } = "origin";
    public string Principale { get; init; } = "main";
    public TimeSpan DelaiReseau { get; init; } = TimeSpan.FromSeconds(60);
    /// <summary>Pour les tests : appelé juste après le relevé (simule une action de l'utilisateur pendant le réseau).</summary>
    public Action? ApresReleve { get; init; }
}

public sealed class RapportStart
{
    public List<string> Lignes = [];
    public int Code;                 // 0 fait, 1 pas un dépôt, 3 verrou occupé ou orphelin
    public Inspection? Inspection;
    public bool ReleveFait, HorsLigne, Verrouille, VerrouOrphelin, MainAvancee;
    public string? PointDeComparaison, DernierReleve;
    public int NouveauxCommits;
    public bool BranchesIntactes = true, VerificationLancee;
    public string Texte => string.Join(Environment.NewLine, Lignes);
}

/// <summary>Début de séance (collab/PROTOCOLE.md § 2). Ne modifie aucune branche sans --actualiser ; n'avance jamais le dernier SHA validé.</summary>
public static class Start
{
    public static RapportStart Executer(OptionsStart o)
    {
        var r = new RapportStart();
        void L(string s) => r.Lignes.Add(s);
        var i = Inspection.Lire(o.Depot, o.Remote);
        if (i == null) { r.Code = 1; L($"Pas un dépôt Git : {o.Depot}"); return r; }
        r.Inspection = i;
        var branchesAvant = Branches(i.Racine);

        L($"Virex · début de séance ({(o.Court ? "lecture locale" : "complet")}) · {Etat.Maintenant()}");
        L($"Dépôt : {i.Racine}");
        L($"Branche : {i.Branche} · HEAD {Inspection.Court(i.Head)}" + (i.Amont != null ? $" · suit {i.Amont} (+{i.Avance} / -{i.Retard})" : " · pas de branche suivie"));
        L(i.Remote == null ? $"Remote {o.Remote} : absent" : $"Remote {o.Remote} : {i.Remote}" + (i.RemoteAttendu ? "" : "  ← ce n'est pas le dépôt Virex attendu"));
        L($"Travail local : {i.Indexes} indexé(s), {i.Modifies} modifié(s), {i.NonSuivis} non suivi(s)" + (i.Conflits > 0 ? $", {i.Conflits} en conflit" : ""));
        if (i.EtatIntermediaire != null) L($"Attention : {i.EtatIntermediaire}. Ce worktree est laissé tel quel à son auteur.");
        if (i.Worktrees.Count > 1)
        {
            L($"Worktrees : {i.Worktrees.Count}");
            foreach (var w in i.Worktrees) L($"  {w.Branche,-40} {Inspection.Court(w.Head)}  {w.Chemin}");
        }

        var dossier = Etat.DossierDepot(Etat.DossierRacine(o.DossierEtat), i.GitCommun);
        var etat = Etat.Lire(dossier);
        if (o.Court)
        {
            Comparer(i, etat, o, r, L);
            L("Lecture locale seulement. Pour relever GitHub : session start ; pour avancer main : session start --actualiser.");
            return r;
        }

        using var verrou = Verrou.Prendre(dossier, i.Racine, out var occupant);
        if (verrou == null)
        {
            r.Code = 3; r.Verrouille = true;
            r.VerrouOrphelin = occupant != null && Verrou.Orphelin(occupant, dossier);
            L(r.VerrouOrphelin
                ? $"Verrou orphelin (processus {occupant!.Pid} du {occupant.Debut}, absent). Rien n'est relevé. Pour le lever : session doctor --lever-verrou"
                : $"Une autre séance tient le verrou (processus {occupant?.Pid} sur {occupant?.Poste}, depuis {occupant?.Debut}, {occupant?.Worktree}). Rien n'est relevé.");
            Comparer(i, etat, o, r, L);
            return r;
        }

        // Relever GitHub, sans jamais supprimer de référence
        etat.DernierReleveTente = Etat.Maintenant();
        // Relevé explicite : seulement refs/heads/* du remote vers refs/remotes/<remote>/*, quelle que soit la configuration locale
        // (--refmap= ignore les règles « fetch » du dépôt, mirror=false empêche un remote miroir de réécrire les branches locales).
        foreach (var regle in Commande.Git(i.Racine, "config", "--get-all", $"remote.{o.Remote}.fetch").Texte.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            if (!regle.Contains($":refs/remotes/{o.Remote}/")) L($"Attention : règle de relevé inhabituelle « {regle} » ignorée par session (elle pourrait réécrire des branches locales).");
        var fetch = Commande.Git(i.Racine, o.DelaiReseau, "-c", $"remote.{o.Remote}.mirror=false", "fetch", "--no-write-fetch-head", "--no-prune", "--quiet", "--refmap=",
                                 o.Remote, $"+refs/heads/*:refs/remotes/{o.Remote}/*");
        o.ApresReleve?.Invoke();
        if (fetch.Ok) { r.ReleveFait = true; etat.DernierReleveReussi = etat.DernierReleveTente; L($"Relevé de {o.Remote} : fait."); }
        else
        {
            r.HorsLigne = true;
            var dernier = etat.DernierReleveReussi ?? DateFetchHead(i);
            L($"Relevé de {o.Remote} impossible (réseau absent ou remote injoignable) : {Premiere(fetch.Erreur)}");
            L($"On continue avec le dernier relevé réussi : {dernier ?? "inconnu"}.");
            r.DernierReleve = dernier;
        }

        BaseCommune(i, o, L);
        Comparer(i, etat, o, r, L);
        var forge = o.Forge ?? (o.AvecGh ? new GhForge(i.Racine, TimeSpan.FromSeconds(o.Ouverture ? 12 : 20)) : null);
        if (!r.ReleveFait)
        {
            L($"ÉTAT DES AUTRES POSTES INCONNU (GitHub non relevé). Ce qui suit date du dernier relevé réussi : {r.DernierReleve ?? "inconnu"}.");
            Equipe.Branches(i, o.Remote, L);
        }
        else if (forge != null) Equipe.Montrer(i, o.Remote, forge, L);
        else { L("Prises et PR non demandées (--sans-gh)."); Equipe.Branches(i, o.Remote, L); }
        if (o.Ouverture) Controle(i, dossier, o, r, L);

        if (o.Actualiser) Actualiser(i, o, r, L);
        else L($"Aucune branche modifiée (pour avancer {o.Principale} en avance rapide : session start --actualiser).");

        var apres = Commande.Git(i.Racine, "rev-parse", "HEAD").Texte;
        etat.DerniereSeance = $"{Etat.Maintenant()} · {i.Branche} · {Inspection.Court(i.Head)} → {Inspection.Court(apres)} · {i.Racine}";
        r.BranchesIntactes = Branches(i.Racine) == branchesAvant;
        L(r.BranchesIntactes
            ? $"Travail local intact : aucune branche locale déplacée ; {i.Indexes} indexé(s), {i.Modifies} modifié(s), {i.NonSuivis} non suivi(s) non touchés."
            : "Branches locales différentes d'avant" + (r.MainAvancee ? $" : avance rapide de {o.Principale} demandée." : " : à vérifier (une autre séance a pu écrire)."));
        L("Avant toute nouvelle tâche, même plus tard dans cette séance : session tache \"<sujet>\".");
        etat.Ecrire(dossier);
        Etat.Journal(dossier, $"start · {i.Branche} · {Inspection.Court(i.Head)}→{Inspection.Court(apres)} · relevé {(r.ReleveFait ? "fait" : "impossible")}"
                              + $" · avance rapide {(r.MainAvancee ? "faite" : "non")} · {i.Racine}");
        L($"Dernier SHA validé de ce poste : {(etat.DernierShaValide is { } v ? Inspection.Court(v) + " (" + etat.DernierShaValideDate + ")" : "aucun")} (inchangé par start).");
        return r;
    }

    static void Comparer(Inspection i, Etat etat, OptionsStart o, RapportStart r, Action<string> L)
    {
        var distante = $"{o.Remote}/{o.Principale}";
        if (!Commande.Git(i.Racine, "rev-parse", "--verify", "-q", distante).Ok) { L($"{distante} : introuvable dans les références locales."); return; }
        string? base_ = null;
        if (etat.DernierShaValide is { } v && Commande.Git(i.Racine, "cat-file", "-e", v + "^{commit}").Ok)
        { base_ = v; L($"Comparaison avec le dernier SHA validé de ce poste : {Inspection.Court(v)}."); }
        else if (Commande.Git(i.Racine, "rev-parse", "--verify", "-q", o.Principale).Ok)
        { base_ = o.Principale; L($"Pas encore de SHA validé sur ce poste : comparaison avec {o.Principale} local."); }
        if (base_ == null) return;
        r.PointDeComparaison = base_;
        var n = Commande.Git(i.Racine, "rev-list", "--count", $"{base_}..{distante}");
        r.NouveauxCommits = n.Ok ? int.Parse(n.Texte) : 0;
        if (r.NouveauxCommits == 0) { L($"{distante} n'a rien de nouveau."); return; }
        L($"{distante} : {r.NouveauxCommits} commit(s) nouveau(x) :");
        foreach (var c in Commande.Git(i.Racine, "log", "--no-decorate", "--format=  %h %an · %s", "-n", "15", $"{base_}..{distante}").Texte.Split('\n'))
            L(c.Length > 110 ? c[..110] + "…" : c);
        var zones = Commande.Git(i.Racine, "diff", "--name-only", base_, distante).Texte.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .GroupBy(Inspection.Zone).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}");
        L("Fichiers touchés par zone : " + string.Join(", ", zones));
    }

    static string Branches(string racine) => Commande.Git(racine, "for-each-ref", "--format=%(refname) %(objectname)", "refs/heads").Texte;

    static void BaseCommune(Inspection i, OptionsStart o, Action<string> L)
    {
        var distante = $"{o.Remote}/{o.Principale}";
        var tete = Commande.Git(i.Racine, "rev-parse", "--verify", "-q", distante);
        if (!tete.Ok) return;
        var mb = Commande.Git(i.Racine, "merge-base", "HEAD", distante);
        if (!mb.Ok) { L($"Base commune avec {distante} : introuvable."); return; }
        var n = Commande.Git(i.Racine, "rev-list", "--left-right", "--count", $"HEAD...{distante}").Texte.Split('\t');
        L($"Base commune : {Inspection.Court(mb.Texte)} · {distante} est à {Inspection.Court(tete.Texte)}" + (n.Length == 2 ? $" · ici {n[0]} commit(s) en plus, {n[1]} en moins" : ""));
    }

    /// <summary>Résultat du contrôle du dernier état intégré ; lancé en fond s'il manque (jamais deux fois pour le même SHA).</summary>
    static void Controle(Inspection i, string dossier, OptionsStart o, RapportStart r, Action<string> L)
    {
        L("— Contrôle de démarrage —");
        var s = Commande.Git(i.Racine, "rev-parse", "--verify", "-q", $"{o.Remote}/{o.Principale}^{{commit}}");
        if (!s.Ok) { L("Aucun état intégré connu à contrôler."); return; }
        var sha = s.Texte;
        if (Verification.Lire(dossier, sha) is { } res) { L(Verification.Phrase(res)); if (Verification.AJour(res)) return; }
        if (Verification.Tourne(dossier, sha)) { L($"Contrôle de {Inspection.Court(sha)} en cours. Résultat : relancer session start."); return; }
        if (!o.Verifier) { L($"{Inspection.Court(sha)} pas encore contrôlé sur ce poste (session verifier)."); return; }
        r.VerificationLancee = (o.LancerVerification ?? (x => Verification.LancerEnFond(i.Racine, o.DossierEtat, x)))(sha);
        L(r.VerificationLancee ? $"Contrôle de {Inspection.Court(sha)} lancé en fond (tests du cœur, hors du dépôt). Résultat : relancer session start."
                               : $"Contrôle de {Inspection.Court(sha)} non lancé : faire session verifier.");
        var dernier = Directory.Exists(Verification.Dossier(dossier))
            ? Directory.GetFiles(Verification.Dossier(dossier), "*.json").Select(f => Verification.Lire(dossier, Path.GetFileName(f)[..40])).OfType<Resultat>()
                       .Where(x => x.Reussi).OrderByDescending(x => x.Date).FirstOrDefault() : null;
        L($"Dernier état contrôlé réussi sur ce poste : {(dernier == null ? "aucun" : Inspection.Court(dernier.Sha) + " (" + dernier.Date + ")")}.");
    }

    static void Actualiser(Inspection avant, OptionsStart o, RapportStart r, Action<string> L)
    {
        var distante = $"{o.Remote}/{o.Principale}";
        if (!r.ReleveFait) { L("Avance rapide non faite : le relevé n'a pas réussi."); return; }
        // L'utilisateur a pu changer de branche ou de fichiers pendant le relevé : on regarde de nouveau, maintenant
        var i = Inspection.Lire(avant.Racine, o.Remote);
        if (i == null) { L("Avance rapide non faite : dépôt illisible."); return; }
        string? refus =
            i.Branche != o.Principale ? $"la branche courante est {i.Branche}, pas {o.Principale}" :
            i.EtatIntermediaire != null ? i.EtatIntermediaire :
            !i.Propre ? "il y a du travail indexé, modifié ou en conflit" :
            !Commande.Git(i.Racine, "merge-base", "--is-ancestor", o.Principale, distante).Ok ? $"{o.Principale} a des commits absents de {distante} (divergence)" :
            Commande.Git(i.Racine, "rev-parse", o.Principale).Texte == Commande.Git(i.Racine, "rev-parse", distante).Texte ? $"{o.Principale} est déjà à jour" :
            null;
        if (refus != null) { L($"Avance rapide non faite : {refus}."); return; }

        // git écrase sans prévenir un fichier ignoré qui devient suivi : on refuse si un fichier à créer existe déjà sur le poste
        // -z : noms bruts, sans guillemets ni échappement (accents, espaces)
        var aCreer = Commande.Git(i.Racine, "-c", "core.quotePath=false", "diff", "-z", "--name-only", "--no-renames", "--diff-filter=A", "HEAD", distante).Texte
            .Split('\0', StringSplitOptions.RemoveEmptyEntries);
        var presents = aCreer.Where(f => File.Exists(Path.Combine(i.Racine, f)) || Directory.Exists(Path.Combine(i.Racine, f))).ToList();
        if (presents.Count > 0)
        {
            L($"Avance rapide non faite : {presents.Count} fichier(s) du poste seraient remplacés (non suivis ou ignorés) : {string.Join(", ", presents.Take(5))}.");
            return;
        }

        // Dernier contrôle, juste avant d'écrire : même branche, même commit qu'à l'examen
        if (Commande.Git(i.Racine, "symbolic-ref", "-q", "HEAD").Texte != $"refs/heads/{o.Principale}" || Commande.Git(i.Racine, "rev-parse", "HEAD").Texte != i.Head)
        { L("Avance rapide non faite : le dépôt a changé pendant l'examen."); return; }
        var m = Commande.Git(i.Racine, "merge", "--ff-only", "--no-overwrite-ignore", "--quiet", distante);   // double sécurité pour les fichiers ignorés
        if (m.Ok) { r.MainAvancee = true; L($"{o.Principale} avancé en avance rapide jusqu'à {Inspection.Court(Commande.Git(i.Racine, "rev-parse", "HEAD").Texte)}."); }
        else L($"Avance rapide refusée par git : {Premiere(m.Erreur)}");
    }

    static string? DateFetchHead(Inspection i)
    {
        var f = Path.Combine(i.GitCommun, "FETCH_HEAD");
        // un relevé raté laisse un fichier vide : sa date ne vaut rien
        return File.Exists(f) && new FileInfo(f).Length > 0 ? new DateTimeOffset(File.GetLastWriteTime(f)).ToString("yyyy-MM-ddTHH:mm:sszzz") + " (date de FETCH_HEAD)" : null;
    }

    static string Premiere(string s) => s.Split('\n').FirstOrDefault(x => x.Trim().Length > 0)?.Trim() ?? "";
}
