// Données de l'utilisateur : profil, entreprise, projets et calculs enregistrés.
// Mêmes notions que Store.swift côté Mac. Fichier : %AppData%\Virex\donnees.json.
using System.Text;
using System.Text.Json;
using Virex.Core;
using Virex.Core.Magasin;

namespace Virex.Windows;

/// Informations de l'entreprise imprimées en en-tête de chaque note.
sealed class Company
{
    public string Name { get; set; } = "Mon entreprise";
    public string Trade { get; set; } = "";
    public string Address { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Siret { get; set; } = "";
    public string Author { get; set; } = "";
    /// Logo (PNG ou JPEG), encodé en base 64 par le JSON.
    public byte[]? Logo { get; set; }
}

sealed class Profile
{
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string JobTitle { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public bool HasCompany { get; set; }
    public bool IsComplete => new[] { FirstName, LastName, Email }.All(s => s.Trim().Length > 0);
    public string FullName => $"{FirstName} {LastName}".Trim();
}

/// Valeur saisie d'un champ (nombre, texte ou case).
sealed class StoredValue
{
    public double? N { get; set; }
    public string? S { get; set; }
    public bool? B { get; set; }
    public static StoredValue From(Value v) => v.kind switch
    {
        ValueKind.number => new StoredValue { N = v.d },
        ValueKind.text => new StoredValue { S = v.s },
        _ => new StoredValue { B = v.b },
    };
    public Value ToValue() => N != null ? Value.number(N.Value) : S != null ? Value.text(S) : Value.@bool(B ?? false);
}

/// Un calcul enregistré dans un projet.
sealed class SavedCalc
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string CalculatorId { get; set; } = "";
    public string Title { get; set; } = "";
    public Dictionary<string, StoredValue> Values { get; set; } = new();
    public string Indice { get; set; } = "A";
    public DateTime Date { get; set; } = DateTime.Now;
    public string Comment { get; set; } = "";
    /// Émissions de la note (V-09) : ce qui a été remis, figé ; null pour les anciens calculs (aucune émission).
    public List<Emission>? Emissions { get; set; }
}

/// Un résultat clé tel qu'il a été émis (V-09).
sealed class ResultatFige
{
    public string Label { get; set; } = "";
    public string Value { get; set; } = "";
    public string Unit { get; set; } = "";
    /// Absent dans un ancien résultat Mac : gardé absent (null) pour que l'aller-retour reste fidèle.
    public bool? Principal { get; set; }
}

/// Une note émise : figée, archivée une fois pour toutes, jamais recalculée (V-09). Mêmes champs que Store.swift.
sealed class Emission
{
    public DateTime Date { get; set; }
    public string Indice { get; set; } = "";
    public string Objet { get; set; } = "";
    public List<ResultatFige> Resultats { get; set; } = [];
    public string Statut { get; set; } = "";
    public string Version { get; set; } = "";
    /// Empreinte SHA-256 du PDF émis (hexadécimal).
    public string Empreinte { get; set; } = "";
    /// Chemin de l'archive, relatif au dossier des données (emissions/…).
    public string Archive { get; set; } = "";
    /// Saisies et observations de la note émise (pour voir un écart qui ne change pas les résultats).
    public Dictionary<string, StoredValue>? Saisies { get; set; }
    public string? Commentaire { get; set; }
}

/// Un schéma P&ID enregistré dans un projet : gardé tel quel (JSON du cœur), avec le texte qui l'a produit.
sealed class SavedSchema
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Titre { get; set; } = "";
    /// Description saisie (ou lue sur un plan papier).
    public string Texte { get; set; } = "";
    /// Schéma au format du cœur (Pid.toJson).
    public string Json { get; set; } = "";
    /// Cartouche choisi pour ce plan : "" standard, "aucun", ou l'identifiant d'un modèle.
    public string Cartouche { get; set; } = "";
    public DateTime Date { get; set; } = DateTime.Now;
}

sealed class Project
{
    public List<SavedSchema> Schemas { get; set; } = [];
    public static readonly (string id, string label, string emoji)[] Kinds =
        [("industriel", "Site industriel", "🏭"), ("commercial", "Commerce, tertiaire", "🏬"), ("particulier", "Particulier", "🏠")];

    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "industriel";
    public string Site { get; set; } = "";
    /// Entreprise cliente (industriel / commercial).
    public string ClientCompany { get; set; } = "";
    /// Responsable côté client, ou nom du particulier.
    public string ContactName { get; set; } = "";
    public string ContactRole { get; set; } = "";
    public string ContactPhone { get; set; } = "";
    public string ContactEmail { get; set; } = "";
    /// Bien concerné (maison, appartement…) pour un particulier.
    public string Property { get; set; } = "";
    public DateTime Created { get; set; } = DateTime.Now;
    public List<SavedCalc> Calcs { get; set; } = [];
    /// Client (champ libre de l'app Mac), gardé pour l'échange d'affaire (L03).
    public string Client { get; set; } = "";
    /// Maison du projet (climat), comme `lieu` sur Mac ; transportée par l'échange d'affaire.
    public LieuMaison? Lieu { get; set; }
    /// Logo propre à l'affaire (PNG ou JPEG), facultatif ; transporté par l'échange, pas encore utilisé dans les notes.
    public byte[]? Logo { get; set; }

    public string KindLabel => Kinds.FirstOrDefault(k => k.id == Kind).label ?? "Projet";
    public string KindEmoji => Kinds.FirstOrDefault(k => k.id == Kind).emoji ?? "📁";

    /// Libellé client pour la note de calcul.
    public string ClientLine
    {
        get
        {
            if (Kind == "particulier") return string.Join(" - ", new[] { ContactName, Property }.Where(s => s.Length > 0));
            string s = ClientCompany;
            if (ContactName.Length > 0) s += (s.Length == 0 ? "" : " - ") + ContactName + (ContactRole.Length == 0 ? "" : $" ({ContactRole})");
            return s;
        }
    }
}

/// Une case d'un cartouche : son libellé et sa valeur.
sealed class CaseCartouche
{
    public string Titre { get; set; } = "";
    public string Valeur { get; set; } = "";
}

/// Modèle de cartouche créé par l'utilisateur, à choisir sur chaque plan. Le contenu est mis en forme par le cœur (CartoucheModele).
sealed class Cartouche
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    /// Nom du modèle dans la liste (« Mon entreprise », « Chantier X »…).
    public string Nom { get; set; } = "";
    /// Titre écrit en haut du cartouche ; vide = titre standard du schéma.
    public string Titre { get; set; } = "";
    /// 8 cases, 2 rangées de 4. Une valeur peut contenir {fluide}, {temperature}, {format}, {date}, {objet}.
    public List<CaseCartouche> Cases { get; set; } = [];

    /// Les 8 cases du cartouche standard, comme point de départ d'un nouveau modèle.
    public static List<CaseCartouche> CasesStandard(string auteur) =>
    [
        new() { Titre = "Fluide", Valeur = "{fluide}" }, new() { Titre = "Température / type", Valeur = "{temperature}" },
        new() { Titre = "Format", Valeur = "{format}" }, new() { Titre = "Échelle", Valeur = "Sans (schéma)" },
        new() { Titre = "Date", Valeur = "{date}" }, new() { Titre = "Dessiné par", Valeur = auteur.Length > 0 ? auteur : "Virex" },
        new() { Titre = "N° de plan", Valeur = "PID-01" }, new() { Titre = "Indice / Folio", Valeur = "A - 1/1" },
    ];

    public CartoucheModele VersCoeur() => new(Titre, Cases.Select(c => (c.Titre, c.Valeur)).ToList()) { mention = false };

    /// Cartouche standard du cœur, sans la mention « à valider par un professionnel ».
    public static CartoucheModele Standard => new() { mention = false };
    /// Plan sans cartouche.
    public static CartoucheModele Aucun => new() { visible = false, mention = false };
}

/// Cas type : une saisie gardée par l'utilisateur pour un calculateur, à recharger en un clic.
sealed class CasType
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string CalculatorId { get; set; } = "";
    public string Nom { get; set; } = "";
    public Dictionary<string, StoredValue> Values { get; set; } = new();
}

sealed class Donnees
{
    /// Identifiants des calculateurs mis en favoris, dans l'ordre d'ajout.
    /// Bloc « Méthode et hypothèses » ouvert en haut des résultats.
    public bool MethodeOuverte { get; set; } = true;
    /// Mode terrain : textes agrandis et thème clair forcé (lisible en plein jour, sur tablette).
    public bool ModeTerrain { get; set; }
    public List<string> Favoris { get; set; } = [];
    public List<CasType> CasTypes { get; set; } = [];
    public List<Cartouche> Cartouches { get; set; } = [];
    /// Identifiant du cartouche choisi la dernière fois ("" = cartouche standard, "aucun" = sans cartouche).
    public string CartoucheChoisi { get; set; } = "";
    /// Identifiant du cartouche choisi la dernière fois pour une note de calcul ("" = cartouche standard).
    public string CartoucheNote { get; set; } = "";
    public Company Company { get; set; } = new();
    public Profile Profile { get; set; } = new();
    public List<Project> Projects { get; set; } = [];
    public List<string> Recents { get; set; } = [];
    /// Catalogue chaufferie : les références de matériel ajoutées par l'utilisateur (câblage de chaufferie).
    public List<RefChaufferie> CatalogueChaufferie { get; set; } = [];
    /// Largeur d'un module de tableau électrique pour les étiquettes, en mm (17,5 ou 18).
    public double PasModule { get; set; } = 18;
    /// Adresse de la maison du calculateur DJU (comme store.lieuMaison sur Mac) ; nulle tant qu'aucune n'est choisie.
    public LieuMaison? Lieu { get; set; }
    /// Projets retirés (V-20) : gardés entiers, restaurables avec leurs identifiants, jusqu'à la suppression définitive.
    public List<ProjetSupprime> Corbeille { get; set; } = [];
    /// Plans retirés (issue 69) : gardés entiers avec leur projet d'origine, jusqu'à la suppression définitive confirmée.
    public List<PlanSupprime> CorbeillePlans { get; set; } = [];
    /// Calculs retirés (issue 78) : gardés entiers (historique d'émissions compris) avec leur projet, jusqu'à la suppression définitive.
    public List<CalculSupprime> CorbeilleCalculs { get; set; } = [];
}

/// Un calcul retiré, gardé entier (historique d'émissions compris) avec l'identifiant de son projet (issue 78).
sealed class CalculSupprime
{
    public SavedCalc Calcul { get; set; } = new();
    public string ProjetId { get; set; } = "";
    public DateTime RetireLe { get; set; } = DateTime.Now;
}

/// Un plan retiré, gardé entier dans la corbeille avec l'identifiant de son projet (issue 69).
sealed class PlanSupprime
{
    public SavedSchema Plan { get; set; } = new();
    public string ProjetId { get; set; } = "";
    public DateTime RetireLe { get; set; } = DateTime.Now;
}

/// Un projet retiré, gardé entier dans la corbeille.
sealed class ProjetSupprime
{
    public Project Projet { get; set; } = new();
    public DateTime RetireLe { get; set; } = DateTime.Now;
}

/// Lieu d'une maison : libellé de l'adresse, coordonnées, pays et département (pour la température de base normative).
sealed class LieuMaison
{
    public string Libelle { get; set; } = "";
    public double Lon { get; set; }
    public double Lat { get; set; }
    public string Pays { get; set; } = "FR";
    public string Departement { get; set; } = "";
}

/// Une référence du catalogue chaufferie saisie par l'utilisateur. `Type` : identifiant de Cablage.types.
sealed class RefChaufferie
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Type { get; set; } = "pompe";
    public string Marque { get; set; } = "";
    public string Reference { get; set; } = "";
    /// Câble de cette référence ; vide = le câble habituel du type.
    public string Cable { get; set; } = "";
}

static partial class Store
{
    static readonly JsonSerializerOptions options = new() { WriteIndented = true };
    /// `Virex.exe --donnees <dossier>` : l'app travaille dans ce dossier au lieu de %AppData%Virex (recette sur des données
    /// d'essai : Windows ignore la variable APPDATA pour ce chemin). Sans l'option, rien ne change.
    public static readonly string? DossierDemande = Demande();
    static string? Demande()
    {
        var args = Environment.GetCommandLineArgs();
        int k = Array.IndexOf(args, "--donnees");
        if (k < 0) return null;
        // Chemin absent, vide ou pris sur une autre option : arrêt net plutôt que d'ouvrir le vrai profil (même règle que le Mac)
        if (k + 1 >= args.Length || string.IsNullOrWhiteSpace(args[k + 1]) || args[k + 1].StartsWith("--"))
        {
            Console.Error.WriteLine("--donnees attend un dossier : Virex s'arrête sans ouvrir le vrai profil.");
            Environment.Exit(2);
        }
        return Path.GetFullPath(args[k + 1]);
    }
    static string dossier = DossierDemande ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Virex");
    static string fichier = Path.Combine(dossier, "donnees.json");

    // État de la lecture (anomalie V-01) : déclaré sans valeur initiale, il n'est jamais remis à zéro après Charger().
    static Donnees? d;
    static Lecture<Donnees>? lecture;        // pour réécrire les champs inconnus d'une version plus récente
    static byte[]? original;                 // octets du fichier lu, archivés tels quels avant d'enregistrer une récupération
    static string? copieRecuperation;        // une seule copie horodatée par séance, même si l'enregistrement est retenté
    static bool alerteEcriture;
    /// Nombre d'écritures de donnees.json tentées (essais).
    public static int EcrituresTentees { get; private set; }

    /// Données de l'utilisateur, lues au premier accès.
    public static Donnees D => d ??= Charger();
    /// Faux en mode contrôle (--snapshot) : rien n'est écrit sur le disque, dès la première lecture des données.
    public static bool Persistant = !Environment.GetCommandLineArgs().Contains("--snapshot");
    public static string Fichier => fichier;
    public static string CopieValidee => Path.Combine(dossier, "donnees-copie.json");
    /// Lecture partielle non encore validée : écritures bloquées jusqu'à EnregistrerRecuperation().
    public static bool EnRecuperation { get; private set; }
    /// Aucune écriture automatique (récupération en attente, ou fichier illisible laissé intact).
    public static bool EcritureBloquee { get; private set; }
    public static bool ModificationsNonEnregistrees { get; private set; }
    /// Problème de données à afficher tant qu'il n'est pas résolu (bandeau de la fenêtre principale).
    public static string? Alerte { get; private set; }
    public static event Action? AlerteChangee;
    public static IReadOnlyList<Rejet> Rejets => lecture?.Rejets ?? [];

    static void Signaler() => AlerteChangee?.Invoke();

    /// Essais (`Virex.exe --essai-donnees`) : lit un autre dossier, jamais le profil réel.
    public static void ChargerDepuis(string autreDossier)
    {
        dossier = autreDossier;
        fichier = Path.Combine(dossier, "donnees.json");
        Persistant = true;
        d = Charger(reprendre: false);   // jamais de reprise des anciennes données réelles (%AppData%\CalculLibre) dans un essai
    }

    static Donnees Charger(bool reprendre = true)
    {
        EnRecuperation = EcritureBloquee = ModificationsNonEnregistrees = alerteEcriture = false;
        Alerte = null; lecture = null; original = null; copieRecuperation = null;
        if (reprendre) Reprendre();
        if (!File.Exists(fichier)) return new Donnees();
        try { original = File.ReadAllBytes(fichier); }
        catch (Exception e)
        {
            EcritureBloquee = true;
            Alerte = $"Le fichier des données n'a pas pu être ouvert ({e.Message}). Il est laissé intact et rien ne sera enregistré.";
            return new Donnees();
        }
        string texte;
        using (var r = new StreamReader(new MemoryStream(original), Encoding.UTF8, detectEncodingFromByteOrderMarks: true)) texte = r.ReadToEnd();
        var l = LectureTolerante.Lire<Donnees>(texte, options, nameof(Donnees.Projects));
        if (l == null)
        {
            // Pas un fichier de données (JSON invalide, ou sans liste d'affaires) : laissé intact, rien n'est écrit
            EcritureBloquee = true;
            Alerte = "Le fichier des données n'est pas lisible. Il est laissé intact et rien ne sera enregistré ; la dernière copie validée est donnees-copie.json, dans le même dossier.";
            return new Donnees();
        }
        lecture = l;
        if (!l.Complete)
        {
            EnRecuperation = EcritureBloquee = true;
            var quoi = string.Join(", ", l.Rejets.GroupBy(x => x.Collection).OrderBy(g => g.Key).Select(g => $"{g.Count()} dans {g.Key}"));
            Alerte = $"Des éléments des données sont illisibles ({quoi}). Le reste est ouvert. Rien n'est enregistré tant que la récupération n'est pas validée ; l'original et les éléments illisibles seront archivés à part.";
        }
        else if (Persistant)
        {
            // Lecture complète : dernière copie validée, en une seule opération (jamais en mode capture)
            try { EcrireAtomique(CopieValidee, original); }
            catch (Exception e) { Alerte = $"La copie de secours n'a pas pu être écrite ({e.Message})."; alerteEcriture = true; }
        }
        return l.Valeur;
    }

    /// Passage à Virex : au premier lancement, les données de l'ancienne appli (%AppData%\CalculLibre : profil, projets,
    /// cartouches…) sont copiées dans %AppData%\Virex. L'ancien dossier n'est pas touché (rien n'est perdu si on revient en arrière).
    static void Reprendre()
    {
        if (DossierDemande != null) return;   // dossier d'essai (--donnees) : jamais de reprise des anciennes données réelles
        try
        {
            var ancien = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CalculLibre");
            if (File.Exists(fichier) || !File.Exists(Path.Combine(ancien, "donnees.json"))) return;
            foreach (var source in Directory.EnumerateFiles(ancien, "*", SearchOption.AllDirectories))
            {
                var cible = Path.Combine(dossier, Path.GetRelativePath(ancien, source));
                Directory.CreateDirectory(Path.GetDirectoryName(cible)!);
                if (!File.Exists(cible)) File.Copy(source, cible);
            }
        }
        catch { }   // copie impossible : l'appli démarre avec des données neuves, l'ancien dossier reste intact
    }

    static void EcrireAtomique(string chemin, byte[] octets)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(chemin)!);
        var tmp = chemin + ".tmp";
        try { File.WriteAllBytes(tmp, octets); File.Move(tmp, chemin, overwrite: true); }
        catch { try { File.Delete(tmp); } catch { } throw; }
    }

    /// Écrit donnees.json (une seule opération). null si c'est fait, sinon l'erreur.
    static Exception? Ecrire()
    {
        EcrituresTentees++;
        try { EcrireAtomique(fichier, new UTF8Encoding(false).GetBytes(LectureTolerante.Ecrire(D, lecture, options))); return null; }
        catch (Exception e) { return e; }
    }

    public static void Save()
    {
        if (!Persistant) return;
        if (EcritureBloquee) { ModificationsNonEnregistrees = true; Signaler(); return; }
        var e = Ecrire();
        if (e != null) { Alerte = $"Les modifications n'ont pas pu être enregistrées ({e.Message}). Elles restent ouvertes dans l'app."; alerteEcriture = true; }
        else if (alerteEcriture) { Alerte = null; alerteEcriture = false; }
        Signaler();
    }

    /// Valide une lecture partielle : archive l'original à l'octet près et les éléments illisibles (jamais d'écrasement),
    /// puis remplace donnees.json en une seule opération. Si une étape échoue, l'original et le blocage restent.
    public static bool EnregistrerRecuperation()
    {
        if (!EnRecuperation || original == null || lecture == null) return false;
        if (copieRecuperation == null)
        {
            var horodatage = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var copie = Path.Combine(dossier, $"donnees-avant-recuperation-{horodatage}.json");
            try
            {
                using (var f = new FileStream(copie, FileMode.CreateNew, FileAccess.Write)) f.Write(original);
                using (var f = new FileStream(Path.Combine(dossier, $"donnees-rejets-{horodatage}.json"), FileMode.CreateNew, FileAccess.Write))
                    f.Write(JsonSerializer.SerializeToUtf8Bytes(lecture.Rejets, options));
                copieRecuperation = copie;
            }
            catch (Exception e)
            {
                Alerte = $"La copie de l'original n'a pas pu être faite ({e.Message}) : rien n'est enregistré."; Signaler();
                return false;
            }
        }
        var err = Ecrire();
        if (err != null)
        {
            Alerte = $"L'original est copié ({Path.GetFileName(copieRecuperation)}), mais l'enregistrement a échoué ({err.Message}). Rien d'autre n'est écrit ; réessayer.";
            Signaler();
            return false;
        }
        EnRecuperation = EcritureBloquee = ModificationsNonEnregistrees = false; Alerte = null; Signaler();
        return true;
    }

    /// En-tête des notes : l'entreprise si elle est renseignée, sinon le nom de la personne.
    public static Company Header
    {
        get
        {
            var p = D.Profile;
            if (p.HasCompany)
            {
                var c = D.Company;
                return new Company { Name = c.Name, Trade = c.Trade, Address = c.Address, Phone = c.Phone, Email = c.Email, Siret = c.Siret, Logo = c.Logo,
                                     Author = c.Author.Length > 0 ? c.Author : p.FullName };
            }
            return new Company { Name = p.FullName.Length > 0 ? p.FullName : "Virex", Trade = p.JobTitle, Phone = p.Phone, Email = p.Email, Author = p.FullName };
        }
    }

    public static void TouchRecent(string calculatorId)
    {
        D.Recents.Remove(calculatorId);
        D.Recents.Insert(0, calculatorId);
        if (D.Recents.Count > 8) D.Recents.RemoveRange(8, D.Recents.Count - 8);
        Save();
    }

    public static bool EstFavori(string calculatorId) => D.Favoris.Contains(calculatorId);

    /// Ajoute ou retire un calculateur des favoris. Rend le nouvel état.
    public static bool BasculerFavori(string calculatorId)
    {
        bool ajoute = !D.Favoris.Remove(calculatorId);
        if (ajoute) D.Favoris.Add(calculatorId);
        Save();
        return ajoute;
    }

    public static Project? Project(string? id) => D.Projects.FirstOrDefault(p => p.Id == id);

    /// Nom d'un projet qui le distingue de ses homonymes (V-11) : nom, client, date de création ; si tout coïncide avec un autre
    /// projet (liste ou corbeille), une courte référence tirée de son identifiant est ajoutée.
    public static string NomDistinct(Project p)
    {
        static string Base(Project x) => string.Join(" — ", new[] { x.Name, x.ClientLine, $"créé le {x.Created:dd/MM/yyyy}" }.Where(t => t.Length > 0));
        var b = Base(p);
        bool ambigu = D.Projects.Concat(D.Corbeille.Select(r => r.Projet)).Any(x => x.Id != p.Id && Base(x) == b);
        return ambigu ? $"{b} — réf. {p.Id.Replace("-", "")[..Math.Min(8, p.Id.Replace("-", "").Length)]}" : b;
    }

    /// Ce que la note d'un plan ou d'un calcul reprend de son projet (V-11) : nom de l'affaire et client ; vides hors projet.
    public static (string Affaire, string Client) ContexteNote(Project? p) => p == null ? ("", "") : (p.Name, p.ClientLine);

    /// Projet proposé à l'enregistrement d'un calcul (V-24) : l'affaire d'origine si elle existe encore ; « Nouveau projet »
    /// (index = nombre de projets) s'il n'y en a aucun ; sinon aucun (-1) : l'utilisateur choisit (avant : le premier de la liste).
    public static int IndexDestinationInitiale(Project? origine, List<Project> projets)
    {
        if (origine != null) { int k = projets.FindIndex(x => x.Id == origine.Id); if (k >= 0) return k; }
        return projets.Count == 0 ? 0 : -1;
    }

    // Corbeille des projets (V-20) : chaque opération change les deux listes puis enregistre une seule fois.

    /// Retire un projet sans rien effacer : il va dans la corbeille, entier (identifiant, calculs, schémas, variantes).
    public static void MettreALaCorbeille(string id)
    {
        var p = Project(id);
        if (p == null) return;
        D.Corbeille.Add(new ProjetSupprime { Projet = p, RetireLe = DateTime.Now });
        D.Projects.RemoveAll(x => x.Id == id);
        Save();
    }

    /// Remet le projet dans la liste, tel qu'il était (même identifiant).
    public static void Restaurer(string id)
    {
        var r = D.Corbeille.FirstOrDefault(x => x.Projet.Id == id);
        if (r == null) return;
        if (Project(id) == null) D.Projects.Add(r.Projet);
        D.Corbeille.RemoveAll(x => x.Projet.Id == id);
        Save();
    }

    /// Texte de la confirmation avant la suppression définitive : nom et nombre de pièces concernées.
    public static string? ResumeSuppression(string id)
    {
        var p = D.Corbeille.FirstOrDefault(x => x.Projet.Id == id)?.Projet;
        if (p == null) return null;
        string Compte(int n, string un, string plusieurs) => n == 0 ? "" : n == 1 ? $"1 {un}" : $"{n} {plusieurs}";
        var pieces = string.Join(" et ", new[] { Compte(p.Calcs.Count, "calcul", "calculs"), Compte(p.Schemas.Count, "schéma", "schémas") }.Where(x => x.Length > 0));
        return $"« {p.Name} »{(pieces.Length > 0 ? $" et ses {pieces}" : "")} seront effacés définitivement."
               + PhraseNotesEmises(p.Calcs.Sum(c => c.Emissions?.Count ?? 0)) + " Cette action ne peut pas être annulée.";
    }

    /// Les PDF émis ne sont jamais effacés (issue 78, règle validée par Codex) : la confirmation le dit.
    public static string PhraseNotesEmises(int n) =>
        n == 0 ? "" : n == 1 ? " Sa note émise (PDF) reste dans le dossier des émissions." : $" Les {n} notes émises (PDF) restent dans le dossier des émissions.";

    /// Variante d'un calcul : copie indépendante, nouvel identifiant, « (variante) », datée d'aujourd'hui, sans historique
    /// d'émissions (jamais émise ; sinon le dossier joindrait la note de l'original, issue 78).
    public static SavedCalc Variante(SavedCalc c)
    {
        var d = Copie(c);
        d.Id = Guid.NewGuid().ToString(); d.Title += " (variante)"; d.Date = DateTime.Now; d.Emissions = null;
        return d;
    }

    /// Copie complète d'un projet (« Dupliquer le projet ») : nouveaux identifiants, « (copie) », calculs sans historique
    /// d'émissions (la copie n'a rien émis ; sinon son dossier joindrait les notes de l'original, issue 78).
    public static Project CopieProjet(Project p)
    {
        var copie = Copie(p);
        copie.Id = Guid.NewGuid().ToString(); copie.Name += " (copie)"; copie.Created = DateTime.Now;
        foreach (var x in copie.Calcs) { x.Id = Guid.NewGuid().ToString(); x.Emissions = null; }
        foreach (var x in copie.Schemas) x.Id = Guid.NewGuid().ToString();
        return copie;
    }

    // Corbeille des calculs (issue 78) : chaque opération change les deux listes puis enregistre une seule fois.

    /// Retire un calcul de son projet sans rien effacer : il va dans la corbeille, entier, avec son projet. Les PDF archivés ne bougent pas.
    public static void MettreCalculALaCorbeille(string projetId, string calcId)
    {
        var p = Project(projetId);
        var c = p?.Calcs.FirstOrDefault(x => x.Id == calcId);
        if (p == null || c == null) return;
        D.CorbeilleCalculs.Add(new CalculSupprime { Calcul = c, ProjetId = projetId, RetireLe = DateTime.Now });
        p.Calcs.RemoveAll(x => x.Id == calcId);
        Save();
    }

    /// Remet le calcul dans son projet, tel qu'il était (même identifiant, même historique). null si c'est fait ; sinon pourquoi
    /// ce n'est pas possible (rien ne change).
    public static string? RestaurerCalcul(string calcId)
    {
        var r = D.CorbeilleCalculs.FirstOrDefault(x => x.Calcul.Id == calcId);
        if (r == null) return "ce calcul n'est plus dans la corbeille";
        var p = Project(r.ProjetId);
        if (p == null)
            return D.Corbeille.Any(x => x.Projet.Id == r.ProjetId)
                ? "son projet est dans la corbeille : restaurez d'abord le projet"
                : "son projet a été supprimé définitivement";
        if (!p.Calcs.Any(x => x.Id == calcId)) p.Calcs.Add(r.Calcul);
        D.CorbeilleCalculs.RemoveAll(x => x.Calcul.Id == calcId);
        Save();
        return null;
    }

    /// Nom du projet d'un calcul retiré, même s'il est à la corbeille ou supprimé.
    public static string ProjetDuCalculRetire(CalculSupprime r) =>
        Project(r.ProjetId)?.Name ?? (D.Corbeille.FirstOrDefault(x => x.Projet.Id == r.ProjetId)?.Projet.Name is { } n ? n + " (dans la corbeille)" : "projet supprimé");

    /// Texte de la confirmation avant la suppression définitive d'un calcul : titre, projet, sort des notes émises.
    public static string? ResumeSuppressionCalcul(string calcId)
    {
        var r = D.CorbeilleCalculs.FirstOrDefault(x => x.Calcul.Id == calcId);
        if (r == null) return null;
        return $"« {r.Calcul.Title} » (projet « {ProjetDuCalculRetire(r)} ») et son historique seront effacés définitivement."
               + PhraseNotesEmises(r.Calcul.Emissions?.Count ?? 0) + " Cette action ne peut pas être annulée.";
    }

    /// Efface définitivement un calcul de la corbeille (après confirmation). Ses PDF émis restent sur le disque.
    public static void SupprimerCalculDefinitivement(string calcId)
    {
        D.CorbeilleCalculs.RemoveAll(x => x.Calcul.Id == calcId);
        Save();
    }

    /// Efface définitivement un projet de la corbeille (après confirmation de l'utilisateur).
    public static void SupprimerDefinitivement(string id)
    {
        D.Corbeille.RemoveAll(x => x.Projet.Id == id);
        Save();
    }

    // Corbeille des plans (issue 69) : chaque opération change les deux listes puis enregistre une seule fois.

    /// Retire un plan de son projet sans rien effacer : il va dans la corbeille, entier, avec son projet d'origine.
    public static void MettrePlanALaCorbeille(string projetId, string planId)
    {
        var p = Project(projetId);
        var plan = p?.Schemas.FirstOrDefault(x => x.Id == planId);
        if (p == null || plan == null) return;
        D.CorbeillePlans.Add(new PlanSupprime { Plan = plan, ProjetId = projetId, RetireLe = DateTime.Now });
        p.Schemas.RemoveAll(x => x.Id == planId);
        Save();
    }

    /// Remet le plan dans son projet, tel qu'il était. null si c'est fait ; sinon pourquoi ce n'est pas possible (rien ne change).
    public static string? RestaurerPlan(string planId)
    {
        var r = D.CorbeillePlans.FirstOrDefault(x => x.Plan.Id == planId);
        if (r == null) return "ce plan n'est plus dans la corbeille";
        var p = Project(r.ProjetId);
        if (p == null)
            return D.Corbeille.Any(x => x.Projet.Id == r.ProjetId)
                ? "son projet est dans la corbeille : restaurez d'abord le projet"
                : "son projet a été supprimé définitivement";
        if (!p.Schemas.Any(x => x.Id == planId)) p.Schemas.Add(r.Plan);
        D.CorbeillePlans.RemoveAll(x => x.Plan.Id == planId);
        Save();
        return null;
    }

    /// Texte de la confirmation avant la suppression définitive d'un plan : son nom et son projet.
    public static string? ResumeSuppressionPlan(string planId)
    {
        var r = D.CorbeillePlans.FirstOrDefault(x => x.Plan.Id == planId);
        if (r == null) return null;
        var projet = Project(r.ProjetId)?.Name ?? D.Corbeille.FirstOrDefault(x => x.Projet.Id == r.ProjetId)?.Projet.Name ?? "projet supprimé";
        return $"Le plan « {r.Plan.Titre} » (projet « {projet} ») sera effacé définitivement. Cette action ne peut pas être annulée.";
    }

    /// Efface définitivement un plan de la corbeille (après confirmation de l'utilisateur).
    public static void SupprimerPlanDefinitivement(string planId)
    {
        D.CorbeillePlans.RemoveAll(x => x.Plan.Id == planId);
        Save();
    }

    /// Copie indépendante d'un objet enregistré (calcul, schéma, projet).
    public static T Copie<T>(T original) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(original, options), options)!;

    /// Ajoute ou remplace un schéma dans un projet.
    public static void SaveSchema(SavedSchema schema, string projectId)
    {
        var p = Project(projectId);
        if (p == null) return;
        int k = p.Schemas.FindIndex(c => c.Id == schema.Id);
        if (k >= 0) p.Schemas[k] = schema; else p.Schemas.Add(schema);
        Save();
    }

    /// Ajoute ou remplace un calcul dans un projet.
    public static void SaveCalc(SavedCalc calc, string projectId)
    {
        var p = Project(projectId);
        if (p == null) return;
        int k = p.Calcs.FindIndex(c => c.Id == calc.Id);
        if (k >= 0) { calc.Emissions ??= p.Calcs[k].Emissions; p.Calcs[k] = calc; }   // un calcul modifié garde ses émissions (V-09)
        else p.Calcs.Add(calc);
        Save();
    }

    // Émissions des notes (V-09)

    /// Dossier des données (donnees.json, copies, archives des émissions).
    public static string DossierDonnees => dossier;

    public static string Empreinte(byte[] octets) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(octets)).ToLowerInvariant();

    /// Archive les octets d'un PDF émis sous emissions/…, sans jamais écraser (nom pris → -2, -3…). Rend le chemin relatif.
    static string ArchiverPdf(byte[] pdf, string projetId, string calcId, string indice, DateTime date)
    {
        static string Debut(string id) => id.Length >= 8 ? id[..8] : id;
        var indiceFichier = new string(indice.Where(char.IsLetterOrDigit).ToArray());
        var base_ = $"emissions/{Debut(projetId)}/{Debut(calcId)}-ind{(indiceFichier.Length == 0 ? "X" : indiceFichier)}-{date:yyyyMMdd-HHmmss-fff}";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(dossier, base_))!);
        for (int n = 1; ; n++)
        {
            var relatif = base_ + (n == 1 ? "" : $"-{n}") + ".pdf"; var chemin = Path.Combine(dossier, relatif);
            FileStream fs;
            try { fs = new FileStream(chemin, FileMode.CreateNew, FileAccess.Write); }
            catch (IOException) when (File.Exists(chemin) && n < 50) { continue; }
            using (fs)
            {
                try { fs.Write(pdf); }
                catch { fs.Dispose(); try { File.Delete(chemin); } catch { } throw; }
            }
            return relatif;
        }
    }

    /// Enregistre une émission : archive les octets du PDF remis (jamais d'écrasement : nom pris → -2, -3…), puis l'ajoute à
    /// l'historique du calcul, en une écriture. Si l'archive ou l'écriture échoue, aucune émission n'est enregistrée et l'archive
    /// est retirée. Rend l'émission, ou l'erreur.
    public static (Emission? Emission, string? Erreur) Emettre(byte[] pdf, List<ResultatFige> resultats, string statut, string objet, string indice,
                                                             Dictionary<string, StoredValue>? saisies, string? commentaire,
                                                             string calcId, string projetId, DateTime? quand = null)
    {
        if (!Persistant || EcritureBloquee) return (null, "les données sont en récupération ou illisibles : rien n'est enregistré");
        var c = Project(projetId)?.Calcs.FirstOrDefault(x => x.Id == calcId);
        if (c == null) return (null, "le calcul n'est plus dans l'affaire");
        var date = quand ?? DateTime.Now;
        string relatif, chemin;
        try { relatif = ArchiverPdf(pdf, projetId, calcId, indice, date); chemin = Path.Combine(dossier, relatif); }
        catch (Exception e) { return (null, $"archive impossible : {e.Message}"); }
        var emission = new Emission
        {
            Date = date, Indice = indice, Objet = objet, Resultats = resultats, Statut = statut,
            Version = typeof(Store).Assembly.GetName().Version?.ToString() ?? "développement",
            Empreinte = Empreinte(pdf), Archive = relatif, Saisies = saisies, Commentaire = commentaire,
        };
        var avant = c.Emissions;
        c.Emissions = [.. avant ?? [], emission];
        var err = Ecrire();
        if (err != null)
        {
            c.Emissions = avant;   // rien n'est enregistré : l'historique revient à l'état d'avant
            try { File.Delete(chemin); } catch { }
            Alerte = $"La note est exportée, mais son émission n'a pas pu être enregistrée ({err.Message})."; alerteEcriture = true; Signaler();
            return (null, err.Message);
        }
        if (alerteEcriture) { Alerte = null; alerteEcriture = false; }
        Signaler();
        return (emission, null);
    }
}
