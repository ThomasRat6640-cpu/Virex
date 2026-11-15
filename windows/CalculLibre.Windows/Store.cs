// Données de l'utilisateur : profil, entreprise, projets et calculs enregistrés.
// Mêmes notions que Store.swift côté Mac. Fichier : %AppData%\CalculLibre\donnees.json.
using System.Text.Json;
using CalculLibre.Core;

namespace CalculLibre.Windows;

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

sealed class Project
{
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
            if (Kind == "particulier") return string.Join(" — ", new[] { ContactName, Property }.Where(s => s.Length > 0));
            string s = ClientCompany;
            if (ContactName.Length > 0) s += (s.Length == 0 ? "" : " — ") + ContactName + (ContactRole.Length == 0 ? "" : $" ({ContactRole})");
            return s;
        }
    }
}

sealed class Donnees
{
    public Company Company { get; set; } = new();
    public Profile Profile { get; set; } = new();
    public List<Project> Projects { get; set; } = [];
    public List<string> Recents { get; set; } = [];
}

static class Store
{
    static readonly JsonSerializerOptions options = new() { WriteIndented = true };
    static readonly string dossier = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CalculLibre");
    static readonly string fichier = Path.Combine(dossier, "donnees.json");

    public static Donnees D { get; private set; } = Charger();
    /// Faux en mode contrôle (--snapshot) : rien n'est écrit sur le disque.
    public static bool Persistant = true;
    public static string Fichier => fichier;

    static Donnees Charger()
    {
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
            return new Company { Name = p.FullName.Length > 0 ? p.FullName : "CalculLibre", Trade = p.JobTitle, Phone = p.Phone, Email = p.Email, Author = p.FullName };
        }
    }

    public static void TouchRecent(string calculatorId)
    {
        D.Recents.Remove(calculatorId);
        D.Recents.Insert(0, calculatorId);
        if (D.Recents.Count > 8) D.Recents.RemoveRange(8, D.Recents.Count - 8);
        Save();
    }

    public static Project? Project(string? id) => D.Projects.FirstOrDefault(p => p.Id == id);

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
