using Virex.Session;
using Xunit;

namespace Virex.Session.Tests;

/// <summary>Faux GitHub partagé par les deux postes d'essai : un seul compteur de numéros, comme les issues réelles.</summary>
public sealed class FausseForge : IForge
{
    public readonly List<Ticket> Ouverts = [];
    public readonly List<DemandePr> Demandes = [];
    public readonly List<int> Fermes = [];
    public bool Injoignable, PrsEnPanne;
    public Action? AvantCreation;      // simule l'autre poste qui écrit entre ma recherche et ma prise
    int _n = 200;
    void Joindre() { if (Injoignable) throw new InvalidOperationException("réseau absent (simulé)"); }
    public List<Ticket> Tickets() { Joindre(); return [.. Ouverts]; }
    public List<DemandePr> Prs() { Joindre(); if (PrsEnPanne) throw new InvalidOperationException("PR illisibles (simulé)"); return [.. Demandes]; }
    public int Creer(string titre, string corps)
    {
        Joindre();
        var a = AvantCreation; AvantCreation = null; a?.Invoke();
        Ouverts.Add(new Ticket(++_n, titre, "essai", corps, "2000-01-01T00:00:00Z"));
        return _n;
    }
    public void Fermer(int numero, string commentaire) { Joindre(); Ouverts.RemoveAll(t => t.Numero == numero); Fermes.Add(numero); }
}

public class EquipeTests
{
    const string Sujet = "Rotation des ombrières";

    static RapportTache Tache_(string depot, IForge forge, string qui, string sujet = Sujet, bool prendre = true, string? distinct = null) =>
        Tache.Executer(new OptionsTache(depot, sujet) { DossierEtat = depot + ".etat", Forge = forge, Auteur = qui, Prendre = prendre, Distinct = distinct });

    [Fact]
    public void Tache_deja_prise_dite_avec_la_branche()
    {
        using var b = new Banc(); var g = new FausseForge();
        var premier = Tache_(b.A, g, "thomas");
        Assert.Equal(0, premier.Code);
        var second = Tache_(b.B, g, "ethan", "ombrière : rotation", distinct: "autre chose");
        Assert.Equal(7, second.Code);
        Assert.Null(second.Prise);
        Assert.Contains(second.Lignes, l => l.Contains("DÉJÀ PRIS par thomas") && l.Contains("thomas/rotation"));
        Assert.Single(g.Ouverts);
    }

    [Fact]
    public void Relancer_sa_propre_prise_ne_cree_rien()
    {
        using var b = new Banc(); var g = new FausseForge();
        var p = Tache_(b.A, g, "thomas").Prise;
        var r = Tache_(b.A, g, "thomas");
        Assert.Equal(0, r.Code); Assert.Equal(p, r.Prise); Assert.Single(g.Ouverts);
    }

    [Fact]
    public void Prise_simultanee_le_plus_petit_numero_garde_le_sujet()
    {
        using var b = new Banc(); var g = new FausseForge();
        RapportTache? thomas = null;
        // Ethan a cherché (rien), Thomas prend pendant qu'Ethan crée son issue
        g.AvantCreation = () => thomas = Tache_(b.A, g, "thomas");
        var ethan = Tache_(b.B, g, "ethan");
        Assert.Equal(0, thomas!.Code);
        Assert.Equal(7, ethan.Code);
        Assert.Null(ethan.Prise);
        Assert.Equal(thomas.Prise, Assert.Single(g.Ouverts).Numero);
        Assert.Single(g.Fermes);
    }

    [Fact]
    public void Travail_proche_deja_dans_une_pr_demande_une_partie_distincte()
    {
        using var b = new Banc(); var g = new FausseForge();
        g.Demandes.Add(new DemandePr(61, "Ombrières : rotation à la souris", "autre", "thomas/ombrieres", "main", "", "2000-01-01"));
        var r = Tache_(b.B, g, "ethan");
        Assert.Equal(8, r.Code);
        Assert.Contains(r.Proches, p => p.Contains("PR #61") && p.Contains("thomas/ombrieres"));
        Assert.Empty(g.Ouverts);
        var distinct = Tache_(b.B, g, "ethan", distinct: "rendu des ombres seulement");
        Assert.Equal(0, distinct.Code);
        Assert.Contains("rendu des ombres seulement", Assert.Single(g.Ouverts).Corps);
    }

    [Fact]
    public void Commit_pousse_sans_pr_est_trouve()
    {
        using var b = new Banc();
        Banc.G(b.B, "switch", "-q", "-c", "thomas/essai");
        Banc.Ecrire(b.B, "o.txt", "x"); Banc.G(b.B, "add", "."); Banc.G(b.B, "commit", "-q", "-m", "Rotation des ombrières, premier jet");
        Banc.G(b.B, "push", "-q", "origin", "thomas/essai");
        var r = Tache_(b.A, new FausseForge(), "ethan", prendre: false);
        Assert.Equal(8, r.Code);
        Assert.Contains(r.Proches, p => p.Contains("hors de main") && p.Contains("origin/thomas/essai"));
    }

    [Fact]
    public void Un_seul_mot_en_commun_est_signale_sans_bloquer()
    {
        using var b = new Banc(); var g = new FausseForge();
        g.Demandes.Add(new DemandePr(48, "PV : ombrières et tarifs", "autre", "ethan/pv", "main", "", "2000-01-01"));
        var r = Tache_(b.A, g, "thomas");
        Assert.Equal(0, r.Code);
        Assert.Contains(r.Voisins, v => v.Contains("PR #48") && v.Contains("ethan/pv"));
    }

    [Fact]
    public void Prises_proches_simultanees_une_seule_reste()
    {
        using var b = new Banc(); var g = new FausseForge();
        g.AvantCreation = () => Tache_(b.A, g, "thomas", "rotation des ombrières");
        var r = Tache_(b.B, g, "ethan", "rotation des ombrières à la souris");
        Assert.Equal(7, r.Code);
        Assert.Contains("thomas", Assert.Single(g.Ouverts).Titre);
    }

    [Fact]
    public void Panne_partielle_n_est_pas_un_succes_et_un_doublon_se_referme()
    {
        using var b = new Banc(); var g = new FausseForge();
        var n = Tache_(b.A, g, "thomas").Prise!.Value;
        g.PrsEnPanne = true;
        Assert.Equal(4, Tache_(b.A, g, "thomas").Code);
        g.PrsEnPanne = false;
        var double_ = g.Creer(Prise.Titre(Sujet, "thomas", "thomas/x"), "");
        Assert.Equal(n, Tache_(b.A, g, "thomas").Prise);
        Assert.Contains(double_, g.Fermes);
    }

    [Fact]
    public void Relancer_apres_relecture_ratee_ne_confirme_pas_un_doublon_proche()
    {
        using var b = new Banc(); var g = new FausseForge();
        g.Creer(Prise.Titre("rotation des ombrières", "thomas", "thomas/x"), "");
        g.Creer(Prise.Titre("rotation des ombrières à la souris", "ethan", "ethan/x"), "");   // ma prise, jamais relue
        var r = Tache_(b.B, g, "ethan", "rotation des ombrières à la souris");
        Assert.Equal(8, r.Code); Assert.Null(r.Prise);
    }

    [Fact]
    public void Releve_ne_remplace_pas_FETCH_HEAD()
    {
        using var b = new Banc();
        var f = Path.Combine(b.A, ".git", "FETCH_HEAD");
        File.WriteAllText(f, "repère de l'utilisateur\n");
        b.ColleguePublie(); b.Start(); Tache_(b.A, new FausseForge(), "thomas");
        Assert.Equal("repère de l'utilisateur\n", File.ReadAllText(f));
    }

    [Fact]
    public void Nouvelle_prise_vue_dans_une_seance_deja_ouverte()
    {
        using var b = new Banc(); var g = new FausseForge();
        Assert.Equal(0, Tache_(b.A, g, "thomas", prendre: false).Code);          // séance ouverte : sujet libre
        Tache_(b.B, g, "ethan");                                                 // Ethan le prend ensuite
        var r = Tache_(b.A, g, "thomas", prendre: false);                        // même séance, nouvelle question
        Assert.Equal(7, r.Code);
    }

    [Fact]
    public void Hors_ligne_etat_inconnu_et_rien_reserve()
    {
        using var b = new Banc(); var g = new FausseForge { Injoignable = true };
        Directory.Move(b.Origine, b.Origine + ".absent");
        var r = Tache_(b.A, g, "thomas");
        Assert.Equal(4, r.Code); Assert.True(r.Inconnu); Assert.Null(r.Prise);
        Assert.Contains(r.Lignes, l => l.Contains("ÉTAT DES AUTRES POSTES INCONNU"));
        var s = Session.Start.Executer(new OptionsStart(b.A) { DossierEtat = b.EtatPoste, Forge = g, DelaiReseau = TimeSpan.FromSeconds(20) });
        Assert.True(s.HorsLigne);
        Assert.Contains(s.Lignes, l => l.Contains("ÉTAT DES AUTRES POSTES INCONNU"));
    }

    [Fact]
    public void Github_muet_ne_vaut_pas_aucune_tache()
    {
        using var b = new Banc();
        var s = Session.Start.Executer(new OptionsStart(b.A) { DossierEtat = b.EtatPoste, Forge = new FausseForge { Injoignable = true } });
        Assert.Contains(s.Lignes, l => l.Contains("INCONNUES"));
        Assert.DoesNotContain(s.Lignes, l => l.StartsWith("PR ouvertes : 0"));
    }

    [Fact]
    public void On_ne_rend_pas_la_prise_d_un_autre()
    {
        using var b = new Banc(); var g = new FausseForge();
        var n = Tache_(b.A, g, "thomas").Prise!.Value;
        RapportTache Rendre(string qui) => Tache.Executer(new OptionsTache(b.A, null) { Forge = g, Auteur = qui, Rendre = n });
        Assert.Equal(7, Rendre("ethan").Code); Assert.Single(g.Ouverts);
        Assert.Equal(0, Rendre("thomas").Code); Assert.Empty(g.Ouverts);
    }

    [Fact]
    public void Ouverture_garde_le_travail_local_et_montre_l_equipe()
    {
        using var b = new Banc(); var g = new FausseForge();
        Tache_(b.B, g, "ethan");
        b.ColleguePublie();
        Banc.Ecrire(b.A, "lisez-moi.txt", "modification non commitée\n");
        Banc.Ecrire(b.A, "brouillon.txt", "non suivi\n");
        var avant = b.Head(b.A);
        var lances = new List<string>();
        var r = Session.Start.Executer(new OptionsStart(b.A) { DossierEtat = b.EtatPoste, Forge = g, Ouverture = true, LancerVerification = s => { lances.Add(s); return true; } });
        Assert.Equal(0, r.Code);
        Assert.True(r.BranchesIntactes);
        Assert.Equal(avant, b.Head(b.A));
        Assert.Equal("modification non commitée\n", File.ReadAllText(Path.Combine(b.A, "lisez-moi.txt")));
        Assert.True(File.Exists(Path.Combine(b.A, "brouillon.txt")));
        Assert.Contains(r.Lignes, l => l.StartsWith("Base commune"));
        Assert.Contains(r.Lignes, l => l.Contains("ethan · Rotation des ombrières"));
        Assert.Contains(r.Lignes, l => l.StartsWith("Travail local intact") && l.Contains("1 modifié(s), 1 non suivi(s)"));
        Assert.Equal(b.OrigineMain, Assert.Single(lances));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 5)]
    public void Controle_hors_du_depot_garde_par_sha(bool reussi, int code)
    {
        using var b = new Banc();
        Banc.Ecrire(b.A, "lisez-moi.txt", "local non commité\n");
        var appels = 0; string? vu = null;
        var o = new OptionsVerification(b.A)
        {
            DossierEtat = b.EtatPoste,
            Controle = (sources, _) => { appels++; vu = File.ReadAllText(Path.Combine(sources, "lisez-moi.txt")); Assert.DoesNotContain(b.A, sources); return new Sortie(reussi ? 0 : 1, "", "", false); },
        };
        Assert.Equal(code, Verification.Executer(o).Code);
        Assert.Equal(code, Verification.Executer(o).Code);
        Assert.Equal(1, appels);                       // même SHA, même environnement : résultat gardé
        Assert.Equal("départ\n", vu);                  // la référence, pas le travail local
        var s = Session.Start.Executer(new OptionsStart(b.A) { DossierEtat = b.EtatPoste, AvecGh = false, Ouverture = true, LancerVerification = _ => throw new InvalidOperationException("ne doit pas relancer") });
        Assert.Contains(s.Lignes, l => l.StartsWith("Contrôle de") && l.Contains(reussi ? "réussi" : "EN ÉCHEC"));
    }
}
