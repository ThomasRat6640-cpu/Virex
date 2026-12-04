// Photos du catalogue chaufferie. Rien n'est copié dans l'application : la photo d'un produit est affichée depuis
// la page de son distributeur, comme le ferait un navigateur. On retient seulement l'adresse de l'image (pas l'image),
// dans un petit fichier du PC, pour ne pas reconsulter la page à chaque fois. Sans internet : pictogramme.
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using Virex.Core;

namespace Virex.Windows;

static class ImagesCatalogue
{
    static readonly HttpClient http = Client();
    static readonly string fichier = Store.DossierDemande is { } d ? Path.Combine(d, "images-catalogue.json") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Virex", "images-catalogue.json");
    /// Page source → adresse de la photo ("" : la page n'en donne pas).
    static readonly Dictionary<string, string> connues = Charger();
    static readonly Dictionary<string, Task<string>> enCours = [];

    static HttpClient Client()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) Virex");
        return c;
    }

    static Dictionary<string, string> Charger()
    {
        try { return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(fichier)) ?? []; }
        catch (Exception) { return []; }
    }

    /// Adresse de la photo d'une référence, ou null : celle du catalogue si elle est donnée, sinon celle que publie sa page source.
    public static async Task<string?> Adresse(CablageReference r)
    {
        if (r.image.StartsWith("https://")) return r.image;
        string page = r.source;
        if (!page.StartsWith("https://") || page.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) return null;
        if (connues.TryGetValue(page, out var deja)) return deja.Length > 0 ? deja : null;
        if (!enCours.TryGetValue(page, out var tache)) enCours[page] = tache = Trouver(page);
        string trouvee = await tache;
        return trouvee.Length > 0 ? trouvee : null;
    }

    /// Lit la page et relève l'image qu'elle déclare (balise og:image). "" si elle n'en donne pas ; rien n'est retenu si la page est injoignable.
    static async Task<string> Trouver(string page)
    {
        try
        {
            using var rep = await http.GetAsync(page);
            if (!rep.IsSuccessStatusCode || rep.Content.Headers.ContentType?.MediaType != "text/html") return "";
            string html = await rep.Content.ReadAsStringAsync();
            var m = Regex.Match(html, "<meta[^>]+property=\"og:image\"[^>]+content=\"(https://[^\"]+)\"", RegexOptions.Singleline);
            string image = m.Success ? m.Groups[1].Value : "";
            connues[page] = image;
            if (Store.Persistant)
                try { Directory.CreateDirectory(Path.GetDirectoryName(fichier)!); File.WriteAllText(fichier, JsonSerializer.Serialize(connues)); } catch (Exception) { }
            return image;
        }
        catch (Exception) { return ""; }
        finally { enCours.Remove(page); }
    }
}
