// Données de l'utilisateur : profil, entreprise, projets et calculs enregistrés.
// Mêmes notions que Store.swift côté Mac. Fichier : %AppData%\Virex\donnees.json.
using System.Text.Json;
using Virex.Core;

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

static class Store
{
    static readonly JsonSerializerOptions options = new() { WriteIndented = true };
    static readonly string dossier = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Virex");
    static readonly string fichier = Path.Combine(dossier, "donnees.json");

    public static Donnees D { get; private set; } = Charger();
    /// Faux en mode contrôle (--snapshot) : rien n'est écrit sur le disque.
    public static bool Persistant = true;
    public static string Fichier => fichier;

    static Donnees Charger()
    {
        Reprendre();
        try
        {
            if (File.Exists(fichier)) return JsonSerializer.Deserialize<Donnees>(File.ReadAllText(fichier), options) ?? new Donnees();
        }
        catch (Exception)
        {
            // Fichier illisible : on le garde de côté plutôt que de l'écraser.
            try { File.Copy(fichier, Path.Combine(dossier, "donnees-illisible.json"), overwrite: true); } catch { }
        }
        return new Donnees();
    }

    /// Passage à Virex : au premier lancement, les données de l'ancienne appli (%AppData%\CalculLibre : profil, projets,
    /// cartouches…) sont copiées dans %AppData%\Virex. L'ancien dossier n'est pas touché (rien n'est perdu si on revient en arrière).
    static void Reprendre()
    {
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

    public static void Save()
    {
        if (!Persistant) return;
        try
        {
            Directory.CreateDirectory(dossier);
            string tmp = fichier + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(D, options));
            File.Move(tmp, fichier, overwrite: true);
        }
        catch (Exception) { }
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
        if (k >= 0) p.Calcs[k] = calc; else p.Calcs.Add(calc);
        Save();
    }
}
