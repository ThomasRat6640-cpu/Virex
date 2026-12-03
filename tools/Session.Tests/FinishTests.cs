using Virex.Session;
using Xunit;

namespace Virex.Session.Tests;

/// <summary>Faux GitHub : garde les PR créées, pour vérifier qu'aucune n'est créée deux fois.</summary>
public sealed class FauxGitHub : IGitHub
{
    public readonly List<(string Branche, string Base)> Creees = [];
    public bool Injoignable;
    public (int, string, string)? PrOuverte(string depot, string branche)
    {
        if (Injoignable) throw new InvalidOperationException("gh injoignable");
        var k = Creees.FindIndex(c => c.Branche == branche);
        return k < 0 ? null : (100 + k, Creees[k].Base, $"https://exemple.invalid/pull/{100 + k}");
    }
    public string CreerPrBrouillon(string depot, string branche, string base_, string titre, string corps)
    {
        if (Injoignable) throw new InvalidOperationException("gh injoignable");
        Creees.Add((branche, base_));
        return $"https://exemple.invalid/pull/{100 + Creees.Count - 1}";
    }
}

public class FinishTests
{
    static void Fichier(string depot, string chemin, string texte)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(depot, chemin))!);
        File.WriteAllText(Path.Combine(depot, chemin), texte);
    }

    /// <summary>Banc avec collab/TABLEAU.md sur main et une branche thomas/sujet qui touche le cœur.</summary>
    static Banc BancAvecSujet()
    {
        var b = new Banc();
        Fichier(b.A, "collab/TABLEAU.md", "# Qui fait quoi\n\n| Qui | Sujet | Branche / issue | État |\n|---|---|---|---|\n");
        Banc.G(b.A, "add", "."); Banc.G(b.A, "commit", "-q", "-m", "tableau"); Banc.G(b.A, "push", "-q", "origin", "main");
        Banc.G(b.A, "switch", "-q", "-c", "thomas/sujet");
        Fichier(b.A, "core/Calcul.cs", "// calcul\n");
        Banc.G(b.A, "add", "."); Banc.G(b.A, "commit", "-q", "-m", "Cœur : un calcul");
        return b;
    }

    static RapportFinish Finir(Banc b, FauxGitHub gh, bool publier = false, string? base_ = "main", bool controler = false, string? noter = null,
                               Func<Controle, string, Sortie>? lancer = null) =>
        Finish.Executer(new OptionsFinish(b.A)
        {
            DossierEtat = b.EtatPoste, GitHub = gh, Publier = publier, Base = base_, Controler = controler, Noter = noter,
            LancerControle = lancer ?? ((_, _) => new Sortie(0, "ok", "", false)), DelaiReseau = TimeSpan.FromSeconds(20),
        });

    [Fact]
    public void Diff_range_par_zone_avec_hors_perimetre_et_non_suivis()
    {
        using var b = BancAvecSujet();
        Fichier(b.A, "collab/enzo/CONVERSATIONS.md", "écrit par erreur dans l'espace d'Enzo");
        Fichier(b.A, "windows/Vue.cs", "// vue");
        Banc.G(b.A, "add", "collab", "windows");
        Fichier(b.A, "brouillon.txt", "à moi");
        var r = Finir(b, new FauxGitHub());
        Assert.Equal(0, r.Code);
        Assert.Contains("core/Calcul.cs", r.Zones["cœur"]);
        Assert.Contains("windows/Vue.cs", r.Zones["Windows"]);
        Assert.Equal(["collab/enzo/CONVERSATIONS.md"], r.HorsPerimetre);
        Assert.Equal(["brouillon.txt"], r.NonSuivis);
        Assert.Contains(r.AFaire, c => c.Nom == "Tests du cœur");                  // sans --controler : listé, pas lancé
        Assert.Contains(r.AFaire, c => c.Os == "windows");
        Assert.Contains(r.AFaire, c => c.Os == "mac");
        Assert.Empty(r.Faits);
    }

    [Fact]
    public void Controles_lances_selon_l_impact_et_sha_valide_seulement_si_tout_reussit()
    {
        using var b = BancAvecSujet();
        var lances = new List<string>();
        var r = Finir(b, new FauxGitHub(), controler: true, lancer: (c, dossier) => { lances.Add(c.Nom); Assert.Equal(Banc.G(b.A, "rev-parse", "--show-toplevel"), Path.GetFullPath(dossier)); return new Sortie(0, "", "", false); });
        Assert.Equal(["Tests du cœur"], lances);                                   // les builds natifs ne sont jamais lancés seuls
        Assert.True(r.ShaValide);
        Assert.Equal(b.Head(b.A), Etat.Lire(b.DossierDepot).DernierShaValide);

        Fichier(b.A, "core/Calcul.cs", "// cassé\n");
        Banc.G(b.A, "commit", "-q", "-am", "casse");
        var r2 = Finir(b, new FauxGitHub(), controler: true, lancer: (_, _) => new Sortie(1, "", "échec", false));
        Assert.Equal(5, r2.Code);
        Assert.False(r2.ShaValide);
        Assert.NotEqual(b.Head(b.A), Etat.Lire(b.DossierDepot).DernierShaValide);   // le marqueur n'avance pas après un échec
    }

    [Fact]
    public void Publier_exige_une_base_explicite()
    {
        using var b = BancAvecSujet();
        var gh = new FauxGitHub();
        var r = Finir(b, gh, publier: true, base_: null);
        Assert.Equal(4, r.Code);
        Assert.False(r.Pousse);
        Assert.Contains(r.Lignes, l => l.Contains("--base <branche> est obligatoire"));
        Assert.False(Commande.Git(b.A, "rev-parse", "--verify", "-q", "refs/remotes/origin/thomas/sujet").Ok);
        Assert.Empty(gh.Creees);
    }

    [Fact]
    public void Publier_refuse_main_et_les_changements_non_commites()
    {
        using var b = BancAvecSujet();
        var gh = new FauxGitHub();
        Fichier(b.A, "core/Calcul.cs", "// pas commité\n");
        Assert.False(Finir(b, gh, publier: true).Pousse);
        Banc.G(b.A, "checkout", "-q", "--", "core/Calcul.cs");
        Banc.G(b.A, "switch", "-q", "main");
        Assert.False(Finir(b, gh, publier: true).Pousse);
        Assert.Empty(gh.Creees);
    }

    [Fact]
    public void Publier_deux_fois_ne_cree_qu_une_pr()
    {
        using var b = BancAvecSujet();
        var gh = new FauxGitHub();
        var r = Finir(b, gh, publier: true);
        Assert.Equal(0, r.Code);
        Assert.True(r.Pousse);
        Assert.True(r.PrCreee);
        Assert.Equal(b.Head(b.A), Banc.G(b.B, "ls-remote", "origin", "refs/heads/thomas/sujet").Split('\t')[0]);
        var r2 = Finir(b, gh, publier: true);
        Assert.True(r2.PrReutilisee);
        Assert.False(r2.PrCreee);
        Assert.Single(gh.Creees);
        Assert.Equal(("thomas/sujet", "main"), gh.Creees[0]);
    }

    [Fact]
    public void Branche_distante_divergente_jamais_forcee()
    {
        using var b = BancAvecSujet();
        var gh = new FauxGitHub();
        Finir(b, gh, publier: true);
        // Un collègue ajoute un commit sur la même branche distante
        Banc.G(b.B, "fetch", "-q", "origin");
        Banc.G(b.B, "switch", "-q", "-c", "thomas/sujet", "origin/thomas/sujet");
        Fichier(b.B, "core/Autre.cs", "// collègue");
        Banc.G(b.B, "add", "."); Banc.G(b.B, "commit", "-q", "-m", "collègue"); Banc.G(b.B, "push", "-q", "origin", "thomas/sujet");
        var distant = Banc.G(b.B, "rev-parse", "HEAD");
        Fichier(b.A, "core/Moi.cs", "// moi");
        Banc.G(b.A, "add", "."); Banc.G(b.A, "commit", "-q", "-m", "moi");
        var r = Finir(b, gh, publier: true);
        Assert.Equal(4, r.Code);
        Assert.Contains(r.Lignes, l => l.Contains("divergence"));
        Assert.Equal(distant, Banc.G(b.B, "ls-remote", "origin", "refs/heads/thomas/sujet").Split('\t')[0]);   // le travail du collègue est intact
    }

    [Fact]
    public void Hors_ligne_le_partage_reste_en_attente()
    {
        using var b = BancAvecSujet();
        var gh = new FauxGitHub();
        Banc.G(b.A, "remote", "set-url", "origin", Path.Combine(b.Racine, "absent.git"));
        var head = b.Head(b.A);
        var r = Finir(b, gh, publier: true);
        Assert.Equal(4, r.Code);
        Assert.True(r.PartageEnAttente);
        Assert.Equal(head, b.Head(b.A));
        Assert.Empty(gh.Creees);
        Assert.Contains("partage en attente", File.ReadAllText(Path.Combine(b.DossierDepot, "journal.log")));
    }

    [Fact]
    public void Gh_injoignable_branche_poussee_pr_en_attente()
    {
        using var b = BancAvecSujet();
        var r = Finir(b, new FauxGitHub { Injoignable = true }, publier: true);
        Assert.True(r.Pousse);
        Assert.True(r.PartageEnAttente);
        Assert.Equal(4, r.Code);
    }

    [Fact]
    public void Fichier_interdit_jamais_publie()
    {
        using var b = BancAvecSujet();
        Fichier(b.A, ".env", "JETON=secret");
        Banc.G(b.A, "add", "-f", ".env"); Banc.G(b.A, "commit", "-q", "-m", "oups");
        var gh = new FauxGitHub();
        var r = Finir(b, gh, publier: true);
        Assert.False(r.Pousse);
        Assert.Contains(".env", r.Interdits);
    }

    [Fact]
    public void Controle_lance_dans_le_depot_vise_pas_dans_le_dossier_courant()
    {
        using var b = BancAvecSujet();
        Fichier(b.A, "core.tests/core.tests.csproj", "<Project/>");   // dotnet test échouera vite ici : seul le dossier compte
        Banc.G(b.A, "add", "."); Banc.G(b.A, "commit", "-q", "-m", "projet d'essai");
        var vu = "";
        Finish.Executer(new OptionsFinish(b.A) { DossierEtat = b.EtatPoste, GitHub = new FauxGitHub(), Controler = true,
                                                 LancerControle = (c, d) => { vu = d; return new Sortie(0, "", "", false); } });
        Assert.Equal(Banc.G(b.A, "rev-parse", "--show-toplevel"), Path.GetFullPath(vu));   // chemin réel (sur Mac, /var est un lien vers /private/var)
        Assert.NotEqual(Path.GetFullPath(Environment.CurrentDirectory), Path.GetFullPath(vu));
    }

    [Fact]
    public void Commit_des_notes_en_echec_signale_puis_repris()
    {
        using var b = BancAvecSujet();
        var crochets = Path.Combine(b.Racine, "crochets");
        Directory.CreateDirectory(crochets);
        var refus = Path.Combine(crochets, "pre-commit");
        File.WriteAllText(refus, "#!/bin/sh\nexit 1\n");
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(refus, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Banc.G(b.A, "config", "core.hooksPath", crochets);
        var head = b.Head(b.A);
        var r = Finir(b, new FauxGitHub(), noter: "Séance d'essai");
        Assert.False(r.NotesEcrites);
        Assert.Equal(6, r.Code);
        Assert.Equal(head, b.Head(b.A));
        Banc.G(b.A, "config", "--unset", "core.hooksPath");
        var r2 = Finir(b, new FauxGitHub(), noter: "Séance d'essai");
        Assert.True(r2.NotesEcrites);
        Assert.Equal(0, r2.Code);
        Assert.Contains("collab/thomas/CONVERSATIONS.md", Banc.G(b.A, "show", "--name-only", "--format=", "HEAD"));
        Assert.Equal("", Banc.G(b.A, "status", "--porcelain", "--", "collab"));
    }

    [Fact]
    public void Fichier_interdit_vu_meme_si_la_base_manque_en_local()
    {
        using var b = BancAvecSujet();
        Fichier(b.A, ".env", "JETON=secret");
        Banc.G(b.A, "add", "-f", ".env"); Banc.G(b.A, "commit", "-q", "-m", "oups");
        Banc.G(b.A, "update-ref", "-d", "refs/remotes/origin/main");   // la base n'est pas dans les références locales
        var r = Finir(b, new FauxGitHub(), publier: true);
        Assert.False(r.Pousse);
        Assert.Contains(".env", r.Interdits);
        Assert.False(Commande.Git(b.B, "ls-remote", "--exit-code", "origin", "refs/heads/thomas/sujet").Ok);   // rien n'est parti
    }

    [Fact]
    public void Git_en_echec_sur_ce_qui_va_partir_bloque_la_publication()
    {
        using var b = BancAvecSujet();
        // Un objet manquant : git log --name-only ne peut plus lire l'arbre du commit à publier
        var arbre = Banc.G(b.A, "rev-parse", "HEAD^{tree}");
        var gitDir = Banc.G(b.A, "rev-parse", "--absolute-git-dir");
        var objet = Path.Combine(gitDir, "objects", arbre[..2], arbre[2..]);
        Assert.True(File.Exists(objet));
        File.SetAttributes(objet, FileAttributes.Normal);
        File.Delete(objet);
        var gh = new FauxGitHub();
        var r = Finir(b, gh, publier: true);
        Assert.False(r.Pousse);
        Assert.Contains(r.Lignes, l => l.Contains("impossible de lister ce qui va partir"));
        Assert.Empty(gh.Creees);
    }

    [Fact]
    public void Notes_ecrites_une_seule_fois_et_commitees_seules()
    {
        using var b = BancAvecSujet();
        Fichier(b.A, "core/EnCours.cs", "// travail indexé, pas à commiter avec les notes");
        Banc.G(b.A, "add", "core/EnCours.cs");
        var r = Finir(b, new FauxGitHub(), noter: "Calcul ajouté au cœur");
        Assert.True(r.NotesEcrites);
        var conv = File.ReadAllText(Path.Combine(b.A, "collab", "thomas", "CONVERSATIONS.md"));
        Assert.Contains("Calcul ajouté au cœur", conv);
        Assert.Contains("| thomas/sujet |", File.ReadAllText(Path.Combine(b.A, "collab", "TABLEAU.md")));
        var dernier = Banc.G(b.A, "show", "--name-only", "--format=", "HEAD").Split('\n').OrderBy(x => x).ToArray();
        Assert.Equal(["collab/TABLEAU.md", "collab/thomas/CONVERSATIONS.md"], dernier);   // le travail indexé n'est pas parti avec
        Assert.Contains("A  core/EnCours.cs", Banc.G(b.A, "status", "--short"));        // toujours indexé

        var head = b.Head(b.A);
        var r2 = Finir(b, new FauxGitHub(), noter: "Calcul ajouté au cœur");
        Assert.False(r2.NotesEcrites);
        Assert.Equal(head, b.Head(b.A));                                                 // aucun nouveau commit
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(Path.Combine(b.A, "collab", "thomas", "CONVERSATIONS.md")), "Calcul ajouté au cœur"));
        Assert.Single(File.ReadAllLines(Path.Combine(b.A, "collab", "TABLEAU.md")), l => l.Contains("| thomas/sujet |"));
    }
}
