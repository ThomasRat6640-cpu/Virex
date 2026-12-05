using System.Text;
using System.Text.Json;

namespace Virex.Session;

public sealed record Ticket(int Numero, string Titre, string Auteur, string Corps, string MajLe);
public sealed record DemandePr(int Numero, string Titre, string Auteur, string Branche, string Base, string Corps, string MajLe);

/// <summary>Ce que l'équipe voit sur GitHub (remplaçable dans les tests). Toute panne lève une exception : une liste vide veut dire « rien ».</summary>
public interface IForge
{
    List<Ticket> Tickets();            // issues ouvertes
    List<DemandePr> Prs();             // PR ouvertes
    int Creer(string titre, string corps);
    void Fermer(int numero, string commentaire);
}

public sealed class GhForge(string depot, TimeSpan? delai = null) : IForge
{
    const int Limite = 200;
    string Gh(params string[] a)
    {
        var s = Commande.Lancer("gh", a, depot, delai ?? TimeSpan.FromSeconds(20));
        if (!s.Ok) throw new InvalidOperationException(s.Erreur.Split('\n')[0]);
        return s.Texte;
    }
    static string T(JsonElement e, string n) => e.GetProperty(n).GetString() ?? "";
    static string Login(JsonElement e) => e.GetProperty("author").GetProperty("login").GetString() ?? "?";

    List<JsonElement> Liste(string quoi, string champs)
    {
        var l = JsonDocument.Parse(Gh(quoi, "list", "--state", "open", "--limit", Limite.ToString(), "--json", champs)).RootElement.EnumerateArray().ToList();
        if (l.Count >= Limite) throw new InvalidOperationException($"plus de {Limite} éléments : liste incomplète");
        return l;
    }
    public List<Ticket> Tickets() => Liste("issue", "number,title,author,body,updatedAt")
        .Select(e => new Ticket(e.GetProperty("number").GetInt32(), T(e, "title"), Login(e), T(e, "body"), T(e, "updatedAt"))).ToList();
    public List<DemandePr> Prs() => Liste("pr", "number,title,author,headRefName,baseRefName,body,updatedAt")
        .Select(e => new DemandePr(e.GetProperty("number").GetInt32(), T(e, "title"), Login(e), T(e, "headRefName"), T(e, "baseRefName"), T(e, "body"), T(e, "updatedAt"))).ToList();
    public int Creer(string titre, string corps)
    {
        var url = Gh("issue", "create", "--title", titre, "--body", corps, "--assignee", "@me").Trim();
        return int.Parse(url[(url.LastIndexOf('/') + 1)..]);
    }
    public void Fermer(int numero, string commentaire) => Gh("issue", "close", numero.ToString(), "--comment", commentaire);
}

/// <summary>Une prise de sujet : une issue « [prise] sujet · prénom · branche ».</summary>
public sealed record Prise(int Numero, string Sujet, string Qui, string Branche, string MajLe)
{
    public const string Marque = "[prise]";
    public string Cle => Texte.Cle(Sujet);
    public static string Titre(string sujet, string qui, string branche) => $"{Marque} {sujet.Replace('·', '-')} · {qui} · {branche}";
    public static Prise? Lire(Ticket t)
    {
        if (!t.Titre.StartsWith(Marque, StringComparison.OrdinalIgnoreCase)) return null;
        var p = t.Titre[Marque.Length..].Split('·', StringSplitOptions.TrimEntries);
        return new Prise(t.Numero, p[0], p.Length > 1 ? p[1] : t.Auteur, p.Length > 2 ? p[2] : "branche non dite", t.MajLe);
    }
}

/// <summary>Comparaison de sujets écrits par des personnes différentes : sans accents, sans petits mots, sans pluriels.</summary>
public static class Texte
{
    static readonly HashSet<string> Vides = ["avec", "pour", "dans", "des", "les", "une", "sur", "par", "aux", "ajout", "ajouter", "faire", "nouveau", "nouvelle", "fonction", "virex", "app", "mac", "windows", "essai", "test", "fictif"];

    public static string SansAccents(string s)
    {
        var b = new StringBuilder(s.Length);
        foreach (var c in s.ToLowerInvariant())
            b.Append(c switch { 'à' or 'â' or 'ä' => 'a', 'é' or 'è' or 'ê' or 'ë' => 'e', 'î' or 'ï' => 'i', 'ô' or 'ö' => 'o', 'ù' or 'û' or 'ü' => 'u', 'ç' => 'c', _ => c });
        return b.ToString();
    }

    public static List<string> Mots(string s) =>
        new string(SansAccents(s).Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(m => m.Length >= 3 && !Vides.Contains(m))
            .Select(m => m.Length > 3 && (m.EndsWith('s') || m.EndsWith('x')) ? m[..^1] : m)
            .Distinct().ToList();

    public static string Cle(string sujet) => string.Join('-', Mots(sujet).Order(StringComparer.Ordinal));

    /// <summary>Deux mots du sujet suffisent (un seul si le sujet n'en a qu'un). Les débuts de mots comptent : « rotation » et « rotations ».</summary>
    public static bool Parle(IReadOnlyCollection<string> sujet, string texte)
    {
        if (sujet.Count == 0) return false;
        var t = Mots(texte);
        var communs = sujet.Count(m => t.Any(x => x == m || (m.Length >= 5 && x.Length >= 5 && x[..5] == m[..5])));
        return communs >= Math.Min(2, sujet.Count);
    }
}

public static class Equipe
{
    static readonly string[] Prenoms = ["thomas", "enzo", "ethan"];

    /// <summary>Qui travaille sur quoi : prises, PR ouvertes et branches récentes des trois développeurs.</summary>
    public static void Montrer(Inspection i, string remote, IForge forge, Action<string> L)
    {
        L("— Qui travaille sur quoi —");
        try
        {
            var tickets = forge.Tickets();
            var prises = tickets.Select(Prise.Lire).OfType<Prise>().OrderBy(p => p.Numero).ToList();
            L($"Sujets pris : {prises.Count}");
            foreach (var p in prises) L($"  #{p.Numero} {p.Qui} · {Coupe(p.Sujet)} · {p.Branche} · vu le {Jour(p.MajLe)}");
        }
        catch (Exception e) { L($"Sujets pris et issues : INCONNUS (GitHub non lu : {e.Message})."); }
        try
        {
            var prs = forge.Prs();
            L($"PR ouvertes : {prs.Count}");
            foreach (var g in prs.GroupBy(p => Qui(p.Branche, p.Auteur)).OrderBy(g => g.Key))
            {
                L($"  {g.Key} : {g.Count()}");
                foreach (var p in g.OrderByDescending(p => p.MajLe).Take(6))
                    L($"    #{p.Numero} {p.Branche} → {p.Base} · {Coupe(p.Titre)} · {Jour(p.MajLe)}");
                if (g.Count() > 6) L($"    … et {g.Count() - 6} plus anciennes (gh pr list)");
            }
        }
        catch (Exception e) { L($"PR ouvertes : INCONNUES (GitHub non lu : {e.Message})."); }
        Branches(i, remote, L);
    }

    /// <summary>Dernières branches des développeurs, d'après les références locales (à jour seulement après un relevé réussi).</summary>
    public static void Branches(Inspection i, string remote, Action<string> L)
    {
        var s = Commande.Git(i.Racine, "for-each-ref", "--sort=-committerdate", "--format=%(refname:lstrip=3)%09%(objectname:short)%09%(committerdate:short)%09%(authorname)", $"refs/remotes/{remote}");
        var parQui = s.Texte.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split('\t'))
            .Where(c => c.Length == 4 && Prenoms.Contains(c[0].Split('/')[0])).GroupBy(c => c[0].Split('/')[0]).ToList();
        if (parQui.Count == 0) return;
        L("Dernières branches poussées :");
        foreach (var g in parQui.OrderBy(g => g.Key))
            foreach (var c in g.Take(3)) L($"  {c[0],-40} {c[1]}  {c[2]}  {c[3]}");
    }

    static string Qui(string branche, string login) => Prenoms.FirstOrDefault(p => branche.StartsWith(p + "/")) ?? login;
    static string Coupe(string s) => s.Length > 70 ? s[..70] + "…" : s;
    static string Jour(string iso) => iso.Length >= 10 ? iso[..10] : iso;
}
