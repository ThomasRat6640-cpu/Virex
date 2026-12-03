using Virex.Session;
using Xunit;

namespace Virex.Session.Tests;

/// <summary>
/// Un banc : un dépôt « GitHub » nu, le clone du poste (a) et le clone d'un collègue (b) qui publie sur main.
/// Chaque test tourne dans son propre dossier temporaire, avec son propre état de poste.
/// </summary>
public sealed class Banc : IDisposable
{
    public readonly string Racine, Origine, A, B, EtatPoste;

    public Banc()
    {
        Racine = Path.Combine(Path.GetTempPath(), "virex-session-" + Guid.NewGuid().ToString("N")[..8]);
        Origine = Path.Combine(Racine, "Virex.git"); A = Path.Combine(Racine, "a"); B = Path.Combine(Racine, "b");
        EtatPoste = Path.Combine(Racine, "etat");
        Directory.CreateDirectory(Racine);
        G(Racine, "init", "-q", "--bare", "-b", "main", Origine);
        foreach (var c in new[] { A, B })
        {
            G(Racine, "clone", "-q", Origine, c);
            G(c, "config", "user.name", "Essai"); G(c, "config", "user.email", "essai@exemple.invalid");
            G(c, "config", "commit.gpgsign", "false");
        }
        Ecrire(A, "lisez-moi.txt", "départ\n");
        G(A, "add", "."); G(A, "commit", "-q", "-m", "départ"); G(A, "push", "-q", "origin", "main");
        G(B, "pull", "-q", "origin", "main");
    }

    public static string G(string dossier, params string[] args)
    {
        var s = Commande.Git(dossier, args);
        Assert.True(s.Ok, $"git {string.Join(' ', args)} : {s.Erreur}");
        return s.Texte;
    }

    public static void Ecrire(string depot, string fichier, string texte) => File.WriteAllText(Path.Combine(depot, fichier), texte);

    /// <summary>Le collègue publie un commit sur main.</summary>
    public string ColleguePublie(string fichier = "nouveau.txt")
    {
        Ecrire(B, fichier, Guid.NewGuid().ToString());
        G(B, "add", "."); G(B, "commit", "-q", "-m", "travail du collègue"); G(B, "push", "-q", "origin", "main");
        return G(B, "rev-parse", "HEAD");
    }

    public RapportStart Start(bool actualiser = false, bool court = false) =>
        Session.Start.Executer(new OptionsStart(A) { DossierEtat = EtatPoste, AvecGh = false, Actualiser = actualiser, Court = court, DelaiReseau = TimeSpan.FromSeconds(20) });

    public string DossierDepot => Etat.DossierDepot(EtatPoste, Path.GetFullPath(G(A, "rev-parse", "--path-format=absolute", "--git-common-dir")));
    public string Head(string depot) => G(depot, "rev-parse", "HEAD");
    public string OrigineMain => G(A, "rev-parse", "origin/main");

    public void Dispose()
    {
        try
        {
            foreach (var f in Directory.EnumerateFiles(Racine, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
            Directory.Delete(Racine, true);
        }
        catch { }
    }
}

public class StartTests
{
    [Fact]
    public void Releve_sans_modifier_de_branche_par_defaut()
    {
        using var b = new Banc();
        var avant = b.Head(b.A);
        var publie = b.ColleguePublie();
        var r = b.Start();
        Assert.Equal(0, r.Code);
        Assert.True(r.ReleveFait);
        Assert.Equal(publie, b.OrigineMain);       // la référence distante est à jour
        Assert.Equal(avant, b.Head(b.A));          // main local n'a pas bougé
        Assert.False(r.MainAvancee);
        Assert.Equal(1, r.NouveauxCommits);
        Assert.Contains(r.Lignes, l => l.Contains("travail du collègue"));
    }

    [Fact]
    public void Releve_sans_supprimer_de_reference()
    {
        using var b = new Banc();
        Banc.G(b.B, "push", "-q", "origin", "main:enzo/essai");
        b.Start();
        Assert.True(Commande.Git(b.A, "rev-parse", "--verify", "-q", "origin/enzo/essai").Ok);
        Banc.G(b.B, "push", "-q", "origin", "--delete", "enzo/essai");   // la branche disparaît de « GitHub »
        b.Start();
        Assert.True(Commande.Git(b.A, "rev-parse", "--verify", "-q", "origin/enzo/essai").Ok);   // le poste la garde
    }

    [Fact]
    public void Fichier_non_suivi_signale_et_garde()
    {
        using var b = new Banc();
        Banc.Ecrire(b.A, "brouillon.txt", "à moi");
        b.ColleguePublie();
        var r = b.Start(actualiser: true);
        Assert.Equal(1, r.Inspection!.NonSuivis);
        Assert.Equal("à moi", File.ReadAllText(Path.Combine(b.A, "brouillon.txt")));
        Assert.True(r.MainAvancee);                // un fichier non suivi sans conflit n'empêche pas l'avance rapide
        Assert.True(File.Exists(Path.Combine(b.A, "nouveau.txt")));
    }

    [Fact]
    public void Main_propre_en_retard_avance_seulement_avec_actualiser()
    {
        using var b = new Banc();
        var publie = b.ColleguePublie();
        b.Start();
        Assert.NotEqual(publie, b.Head(b.A));
        var r = b.Start(actualiser: true);
        Assert.True(r.MainAvancee);
        Assert.Equal(publie, b.Head(b.A));
    }

    [Fact]
    public void Main_modifie_ne_bouge_pas()
    {
        using var b = new Banc();
        b.ColleguePublie();
        Banc.Ecrire(b.A, "lisez-moi.txt", "modifié sur le poste\n");
        var avant = b.Head(b.A);
        var r = b.Start(actualiser: true);
        Assert.False(r.MainAvancee);
        Assert.Equal(avant, b.Head(b.A));
        Assert.Equal("modifié sur le poste\n", File.ReadAllText(Path.Combine(b.A, "lisez-moi.txt")));
        Assert.Contains(r.Lignes, l => l.Contains("Avance rapide non faite") && l.Contains("modifié"));
    }

    [Fact]
    public void Branche_divergente_ne_bouge_pas()
    {
        using var b = new Banc();
        b.ColleguePublie();
        Banc.Ecrire(b.A, "local.txt", "commit local non publié");
        Banc.G(b.A, "add", "."); Banc.G(b.A, "commit", "-q", "-m", "local");
        var avant = b.Head(b.A);
        var r = b.Start(actualiser: true);
        Assert.False(r.MainAvancee);
        Assert.Equal(avant, b.Head(b.A));
        Assert.Contains(r.Lignes, l => l.Contains("divergence"));
    }

    [Fact]
    public void Branche_de_sujet_ne_bouge_pas()
    {
        using var b = new Banc();
        Banc.G(b.A, "switch", "-q", "-c", "thomas/sujet");
        b.ColleguePublie();
        var avant = b.Head(b.A);
        var r = b.Start(actualiser: true);
        Assert.False(r.MainAvancee);
        Assert.Equal(avant, b.Head(b.A));
        Assert.Contains(r.Lignes, l => l.Contains("pas main"));
    }

    [Fact]
    public void Reseau_absent_on_continue_sans_rien_perdre()
    {
        using var b = new Banc();
        b.Start();                                             // un relevé réussi
        var reussi = Etat.Lire(b.DossierDepot).DernierReleveReussi;
        Assert.NotNull(reussi);
        Banc.G(b.A, "remote", "set-url", "origin", Path.Combine(b.Racine, "absent.git"));
        Banc.Ecrire(b.A, "brouillon.txt", "à moi");
        var avant = b.Head(b.A);
        var r = b.Start(actualiser: true);
        Assert.Equal(0, r.Code);
        Assert.True(r.HorsLigne);
        Assert.False(r.ReleveFait);
        Assert.False(r.MainAvancee);
        Assert.Equal(avant, b.Head(b.A));
        Assert.True(File.Exists(Path.Combine(b.A, "brouillon.txt")));
        var etat = Etat.Lire(b.DossierDepot);
        Assert.Equal(reussi, etat.DernierReleveReussi);        // la date du dernier relevé réussi est gardée et dite
        Assert.NotNull(etat.DernierReleveTente);
        Assert.Contains(r.Lignes, l => l.Contains(etat.DernierReleveReussi!));
    }

    [Fact]
    public void Deux_demarrages_le_second_ne_releve_rien()
    {
        using var b = new Banc();
        var publie = b.ColleguePublie();
        using var premier = Verrou.Prendre(b.DossierDepot, b.A, out _);   // une séance tient le verrou (ce processus, vivant)
        Assert.NotNull(premier);
        var r = b.Start(actualiser: true);
        Assert.Equal(3, r.Code);
        Assert.True(r.Verrouille);
        Assert.False(r.VerrouOrphelin);
        Assert.NotEqual(publie, b.OrigineMain);                // aucun relevé fait
        Assert.False(r.MainAvancee);
    }

    [Fact]
    public void Verrou_orphelin_jamais_leve_en_silence()
    {
        using var b = new Banc();
        var pidMort = System.Diagnostics.Process.Start(   // un processus terminé : son numéro ne vit plus
            new System.Diagnostics.ProcessStartInfo("git", "--version") { RedirectStandardOutput = true })!;
        pidMort.WaitForExit();
        Directory.CreateDirectory(b.DossierDepot);
        File.WriteAllText(Verrou.Chemin(b.DossierDepot),
            System.Text.Json.JsonSerializer.Serialize(new InfoVerrou(pidMort.Id, Environment.MachineName, b.A, "hier")));
        var r = b.Start();
        Assert.Equal(3, r.Code);
        Assert.True(r.VerrouOrphelin);
        Assert.True(File.Exists(Verrou.Chemin(b.DossierDepot)));   // toujours là
        var d = Doctor.Executer(new OptionsDoctor(b.A) { DossierEtat = b.EtatPoste, SansIa = true });
        Assert.Contains(d.Lignes, l => l.Contains("verrou orphelin"));
        Assert.True(File.Exists(Verrou.Chemin(b.DossierDepot)));
        d = Doctor.Executer(new OptionsDoctor(b.A) { DossierEtat = b.EtatPoste, SansIa = true, LeverVerrou = true });
        Assert.True(d.VerrouLeve);
        Assert.False(File.Exists(Verrou.Chemin(b.DossierDepot)));
        Assert.Equal(0, b.Start().Code);
    }

    [Fact]
    public void Fusion_en_cours_laissee_a_son_auteur()
    {
        using var b = new Banc();
        Banc.G(b.A, "switch", "-q", "-c", "sujet");
        Banc.Ecrire(b.A, "lisez-moi.txt", "version du sujet\n");
        Banc.G(b.A, "commit", "-q", "-am", "sujet");
        Banc.G(b.A, "switch", "-q", "main");
        Banc.Ecrire(b.A, "lisez-moi.txt", "version de main\n");
        Banc.G(b.A, "commit", "-q", "-am", "main");
        Assert.False(Commande.Git(b.A, "merge", "sujet").Ok);      // conflit : MERGE_HEAD posé
        b.ColleguePublie();
        var head = b.Head(b.A);
        var r = b.Start(actualiser: true);
        Assert.Equal("fusion en cours", r.Inspection!.EtatIntermediaire);
        Assert.False(r.MainAvancee);
        Assert.Equal(head, b.Head(b.A));
        Assert.True(File.Exists(Path.Combine(r.Inspection.GitDir, "MERGE_HEAD")));   // la fusion est toujours là
        Assert.Contains("<<<<<<<", File.ReadAllText(Path.Combine(b.A, "lisez-moi.txt")));
    }

    [Fact]
    public void Lecture_courte_n_ecrit_rien_et_ne_releve_rien()
    {
        using var b = new Banc();
        var publie = b.ColleguePublie();
        var r = b.Start(court: true);
        Assert.Equal(0, r.Code);
        Assert.False(r.ReleveFait);
        Assert.NotEqual(publie, b.OrigineMain);
        Assert.False(Directory.Exists(b.EtatPoste));               // aucun état, aucun verrou, aucun journal
    }

    [Fact]
    public void Le_dernier_sha_valide_ne_bouge_jamais_avec_start()
    {
        using var b = new Banc();
        var valide = b.Head(b.A);
        new Etat { DernierShaValide = valide, DernierShaValideDate = "avant" }.Ecrire(b.DossierDepot);
        b.ColleguePublie();
        var r = b.Start(actualiser: true);
        Assert.True(r.MainAvancee);
        Assert.Equal(valide, r.PointDeComparaison);
        var etat = Etat.Lire(b.DossierDepot);
        Assert.Equal(valide, etat.DernierShaValide);
        Assert.Equal("avant", etat.DernierShaValideDate);
    }

    [Fact]
    public void Pas_un_depot()
    {
        var d = Path.Combine(Path.GetTempPath(), "virex-pas-depot-" + Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(d);
        try { Assert.Equal(1, Start.Executer(new OptionsStart(d) { AvecGh = false }).Code); }
        finally { Directory.Delete(d, true); }
    }
}

public class DoctorTests
{
    [Fact]
    public void Empreintes_lues_dans_les_deux_scripts_du_depot()
    {
        var racine = AppContext.BaseDirectory;
        while (racine != null && !File.Exists(Path.Combine(racine, "tools", "telecharger_ia.sh"))) racine = Path.GetDirectoryName(racine);
        Assert.NotNull(racine);
        var mac = Doctor.EmpreintesAttendues(racine!, windows: false);
        var win = Doctor.EmpreintesAttendues(racine!, windows: true);
        Assert.Contains(mac, e => e.Fichier == "ia/modele.gguf");
        Assert.Contains(win, e => e.Fichier == "ia/modele.gguf");
        Assert.Equal(mac.First(e => e.Fichier == "ia/modele.gguf").Sha, win.First(e => e.Fichier == "ia/modele.gguf").Sha);
        Assert.All(mac.Concat(win), e => Assert.Equal(64, e.Sha.Length));
    }

    [Fact]
    public void Ia_absente_et_empreinte_fausse_distinguees()
    {
        using var b = new Banc();
        Directory.CreateDirectory(Path.Combine(b.A, "tools")); Directory.CreateDirectory(Path.Combine(b.A, "ia"));
        var vrai = new string('a', 64);
        var script = $"prendre $X/a.gguf ia/present.gguf {Convert.ToHexString(System.Security.Cryptography.SHA256.HashData("bon"u8)).ToLowerInvariant()}\n"
                   + $"prendre $X/b.gguf ia/faux.gguf {vrai}\nprendre $X/c.gguf ia/absent.gguf {vrai}\n";
        File.WriteAllText(Path.Combine(b.A, "tools", "telecharger_ia.sh"), script);
        File.WriteAllText(Path.Combine(b.A, "ia", "present.gguf"), "bon");
        File.WriteAllText(Path.Combine(b.A, "ia", "faux.gguf"), "tronqué");
        var d = Doctor.Executer(new OptionsDoctor(b.A) { DossierEtat = b.EtatPoste, ScriptWindows = false });
        Assert.Equal("ok", d.Ia.Single(f => f.Chemin == "ia/present.gguf").Etat);
        Assert.Equal("empreinte fausse", d.Ia.Single(f => f.Chemin == "ia/faux.gguf").Etat);
        Assert.Equal("absent", d.Ia.Single(f => f.Chemin == "ia/absent.gguf").Etat);
    }
}
