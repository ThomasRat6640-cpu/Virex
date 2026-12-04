// Échange d'une affaire avec Virex Mac (L03) : conversion du magasin Windows vers le format commun du cœur (Echange) et retour.
// Code sans interface (compilable hors Windows, essai --essai-donnees). Mêmes règles que l'app Mac :
// - export : chaque note émise part avec son PDF archivé, vérifié par son empreinte ; une archive manquante ou altérée bloque l'export ;
// - import : refusé avant toute écriture si l'affaire (ou un de ses calculs ou plans) existe déjà, corbeilles comprises ;
//   les PDF sont réarchivés sans rien écraser, puis donnees.json est écrit une seule fois ; en cas d'échec, rien ne reste.
using Virex.Core;

namespace Virex.Windows;

static partial class Store
{
    static Echange.Valeur VersEchange(StoredValue v) => new() { N = v.N, S = v.S, B = v.B };
    static StoredValue DepuisEchange(Echange.Valeur v) => new() { N = v.N, S = v.S, B = v.B };
    /// Valeur d'un identifiant (Mac écrit en majuscules, Windows en minuscules) ; un ancien identifiant qui n'est pas un UUID reste un texte.
    static object Cle(string id) => Guid.TryParse(id, out var g) ? g : id;
    /// Deux identifiants désignent la même chose si leur UUID est le même.
    static bool Meme(string a, string b) => Cle(a).Equals(Cle(b));
    static DateTimeOffset Instant(DateTime d) => new(d.Kind == DateTimeKind.Utc ? d.ToLocalTime() : DateTime.SpecifyKind(d, DateTimeKind.Local));

    /// Fichier d'échange d'une affaire (texte JSON), ou l'erreur qui l'empêche.
    public static (string? Texte, string? Erreur) ExporterAffaire(string projetId)
    {
        var p = Project(projetId);
        if (p == null) return (null, "l'affaire n'est plus dans la liste");
        var calculs = new List<Echange.Calcul>();
        foreach (var c in p.Calcs)
        {
            var emissions = new List<Echange.Emission>();
            foreach (var e in c.Emissions ?? [])
            {
                var pdf = Dossier.ArchiveIntacte(e, dossier);
                if (pdf == null)
                    return (null, $"la note émise du calcul « {(c.Title.Length > 0 ? c.Title : c.CalculatorId)} » (ind. {e.Indice}, {e.Date:dd/MM/yyyy}) est introuvable ou altérée : export impossible");
                emissions.Add(new Echange.Emission
                {
                    Date = Instant(e.Date), Indice = e.Indice, Objet = e.Objet, Statut = e.Statut, Version = e.Version, Empreinte = e.Empreinte, Pdf = pdf,
                    Resultats = e.Resultats.Select(r => new Echange.Resultat { Libelle = r.Label, Valeur = r.Value, Unite = r.Unit, Principal = r.Principal }).ToList(),
                    Saisies = e.Saisies?.ToDictionary(x => x.Key, x => VersEchange(x.Value)), Commentaire = e.Commentaire,
                });
            }
            calculs.Add(new Echange.Calcul
            {
                Id = c.Id, Calculateur = c.CalculatorId, Titre = c.Title, Indice = c.Indice, Date = Instant(c.Date), Observations = c.Comment,
                Valeurs = c.Values.ToDictionary(x => x.Key, x => VersEchange(x.Value)), Emissions = emissions,
            });
        }
        var affaire = new Echange.Affaire
        {
            Projet = new Echange.Projet
            {
                Id = p.Id, Nom = p.Name, Nature = p.Kind, Site = p.Site, Client = p.Client, Societe = p.ClientCompany,
                ContactNom = p.ContactName, ContactFonction = p.ContactRole, ContactTelephone = p.ContactPhone, ContactEmail = p.ContactEmail,
                Bien = p.Property, Cree = Instant(p.Created), Logo = p.Logo,
                Lieu = p.Lieu is { } l ? new Echange.Lieu { Libelle = l.Libelle, Lon = l.Lon, Lat = l.Lat, Pays = l.Pays, Departement = l.Departement } : null,
            },
            Calculs = calculs,
            Plans = p.Schemas.Select(s => new Echange.Plan { Id = s.Id, Titre = s.Titre, Texte = s.Texte, Pid = s.Json, Cartouche = s.Cartouche, Date = Instant(s.Date) }).ToList(),
            Application = "Virex Windows " + (typeof(Store).Assembly.GetName().Version?.ToString() ?? "développement"),
            ExporteLe = DateTimeOffset.Now,
        };
        // Relu par le cœur avant d'être proposé : jamais un fichier que Virex (Mac ou Windows) refuserait à l'import
        var texte = Echange.Ecrire(affaire);
        var (_, refus) = Echange.Lire(texte);
        return refus == null ? (texte, null) : (null, $"export impossible : {refus}");
    }

    /// Importe une affaire depuis un fichier d'échange. Rend l'affaire ajoutée, ou l'erreur (alors rien n'est écrit ni gardé).
    public static (Project? Projet, string? Erreur) ImporterAffaire(string texte)
    {
        if (!Persistant || EcritureBloquee) return (null, "les données sont en récupération ou illisibles : rien n'est importé");
        var (a, err) = Echange.Lire(texte);
        if (a == null) return (null, err);
        // Refus avant toute écriture : affaire, calcul ou plan déjà présent (liste ou corbeilles)
        var projets = D.Projects.Concat(D.Corbeille.Select(r => r.Projet)).ToList();
        if (projets.FirstOrDefault(x => Meme(x.Id, a.Projet.Id)) is { } deja)
            return (null, $"cette affaire est déjà dans Virex{(D.Corbeille.Any(r => Meme(r.Projet.Id, deja.Id)) ? " (dans la corbeille)" : "")} : « {NomDistinct(deja)} ». Rien n'est importé.");
        var calcIds = projets.SelectMany(x => x.Calcs).Select(c => c.Id).Concat(D.CorbeilleCalculs.Select(r => r.Calcul.Id)).Select(Cle).ToHashSet();
        if (a.Calculs.FirstOrDefault(c => calcIds.Contains(Cle(c.Id))) is { } cd)
            return (null, $"le calcul « {cd.Titre} » de ce fichier est déjà dans une autre affaire de Virex. Rien n'est importé.");
        var planIds = projets.SelectMany(x => x.Schemas).Select(s => s.Id).Concat(D.CorbeillePlans.Select(r => r.Plan.Id)).Select(Cle).ToHashSet();
        if (a.Plans.FirstOrDefault(s => planIds.Contains(Cle(s.Id))) is { } pd)
            return (null, $"le plan « {pd.Titre} » de ce fichier est déjà dans une autre affaire de Virex. Rien n'est importé.");

        var ecrits = new List<string>();
        void Defaire() { foreach (var f in ecrits) try { File.Delete(Path.Combine(dossier, f)); } catch { } }
        var p = new Project
        {
            Id = a.Projet.Id, Name = a.Projet.Nom, Kind = a.Projet.Nature, Site = a.Projet.Site, Client = a.Projet.Client, ClientCompany = a.Projet.Societe,
            ContactName = a.Projet.ContactNom, ContactRole = a.Projet.ContactFonction, ContactPhone = a.Projet.ContactTelephone,
            ContactEmail = a.Projet.ContactEmail, Property = a.Projet.Bien, Created = a.Projet.Cree.LocalDateTime, Logo = a.Projet.Logo,
            Lieu = a.Projet.Lieu is { } l ? new LieuMaison { Libelle = l.Libelle, Lon = l.Lon, Lat = l.Lat, Pays = l.Pays, Departement = l.Departement } : null,
            Schemas = a.Plans.Select(s => new SavedSchema { Id = s.Id, Titre = s.Titre, Texte = s.Texte, Json = s.Pid, Cartouche = s.Cartouche, Date = s.Date.LocalDateTime }).ToList(),
        };
        try
        {
            foreach (var c in a.Calculs)
            {
                var emissions = new List<Emission>();
                foreach (var e in c.Emissions)
                {
                    var date = e.Date.LocalDateTime;
                    var relatif = ArchiverPdf(e.Pdf, p.Id, c.Id, e.Indice, date);
                    ecrits.Add(relatif);
                    emissions.Add(new Emission
                    {
                        Date = date, Indice = e.Indice, Objet = e.Objet, Statut = e.Statut, Version = e.Version, Empreinte = e.Empreinte, Archive = relatif,
                        Resultats = e.Resultats.Select(r => new ResultatFige { Label = r.Libelle, Value = r.Valeur, Unit = r.Unite, Principal = r.Principal ?? false }).ToList(),
                        Saisies = e.Saisies?.ToDictionary(x => x.Key, x => DepuisEchange(x.Value)), Commentaire = e.Commentaire,
                    });
                }
                p.Calcs.Add(new SavedCalc
                {
                    Id = c.Id, CalculatorId = c.Calculateur, Title = c.Titre, Indice = c.Indice, Date = c.Date.LocalDateTime, Comment = c.Observations,
                    Values = c.Valeurs.ToDictionary(x => x.Key, x => DepuisEchange(x.Value)), Emissions = emissions.Count == 0 ? null : emissions,
                });
            }
        }
        catch (Exception e) { Defaire(); return (null, $"archive des notes émises impossible : {e.Message}. Rien n'est importé."); }

        D.Projects.Add(p);
        var ecriture = Ecrire();
        if (ecriture != null)
        {
            D.Projects.Remove(p); Defaire();
            return (null, $"l'enregistrement a échoué ({ecriture.Message}). Rien n'est importé.");
        }
        Signaler();
        return (p, null);
    }
}
