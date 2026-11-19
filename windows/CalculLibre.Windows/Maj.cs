// Mise à jour de l'application : cherche la dernière version publiée, télécharge son fichier d'installation
// avec une barre de progression, vérifie son empreinte, puis lance l'installation.
// Aucune donnée de l'utilisateur n'est envoyée : une simple lecture de la page des versions.
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace CalculLibre.Windows;

static class Maj
{
    /// Adresse des versions publiées (GitHub Releases). Le fichier Windows doit s'appeler CalculLibre-Setup-<version>.exe.
    /// Tant que le dépôt est privé, cette adresse répond « introuvable » : les mises à jour ne sont alors pas proposées.
    const string Versions = "https://api.github.com/repos/ThomasRat6640-cpu/CalculLibre/releases?per_page=20";
    /// Un fichier d'installation n'est accepté que s'il vient de cette adresse.
    const string Origine = "https://github.com/ThomasRat6640-cpu/CalculLibre/releases/download/";

    public sealed record Nouvelle(Version Version, string Adresse, string? Empreinte, long Taille, string Notes);

    public static Version Courante => Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
    public static string CouranteTexte => $"{Courante.Major}.{Courante.Minor}.{Math.Max(0, Courante.Build)}";

    static HttpClient Client()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("CalculLibre-Windows");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    static Version? Lire(string texte)
    {
        var chiffres = new string(texte.SkipWhile(ch => !char.IsDigit(ch)).TakeWhile(ch => char.IsDigit(ch) || ch == '.').ToArray()).Trim('.');
        if (chiffres.Length == 0) return null;
        if (!chiffres.Contains('.')) chiffres += ".0";
        return Version.TryParse(chiffres, out var v) ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : null;
    }

    /// Cherche une version plus récente qui contient un fichier d'installation Windows. Null s'il n'y en a pas
    /// (ou si la page des versions n'est pas joignable).
    public static async Task<Nouvelle?> Chercher()
    {
        try
        {
            using var client = Client();
            using var rep = await client.GetAsync(Versions);
            if (!rep.IsSuccessStatusCode) return null;
            using var doc = JsonDocument.Parse(await rep.Content.ReadAsStringAsync());
            Nouvelle? meilleure = null;
            var ici = new Version(Courante.Major, Courante.Minor, Math.Max(0, Courante.Build));
            foreach (var version in doc.RootElement.EnumerateArray())
            {
                if (version.TryGetProperty("draft", out var d) && d.GetBoolean()) continue;
                if (version.TryGetProperty("prerelease", out var p) && p.GetBoolean()) continue;
                if (!version.TryGetProperty("assets", out var fichiers)) continue;
                foreach (var f in fichiers.EnumerateArray())
                {
                    string nom = f.GetProperty("name").GetString() ?? "";
                    if (!nom.StartsWith("CalculLibre-Setup", StringComparison.OrdinalIgnoreCase) || !nom.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                    string adresse = f.GetProperty("browser_download_url").GetString() ?? "";
                    var v = Lire(nom["CalculLibre-Setup".Length..]) ?? Lire(version.GetProperty("tag_name").GetString() ?? "");
                    if (v == null || v <= ici || !adresse.StartsWith(Origine, StringComparison.Ordinal)) continue;
                    if (meilleure != null && v <= meilleure.Version) continue;
                    string? empreinte = f.TryGetProperty("digest", out var dg) && dg.ValueKind == JsonValueKind.String && dg.GetString()!.StartsWith("sha256:")
                        ? dg.GetString()!["sha256:".Length..] : null;
                    string notes = version.TryGetProperty("body", out var b) && b.ValueKind == JsonValueKind.String ? b.GetString()! : "";
                    meilleure = new Nouvelle(v, adresse, empreinte, f.TryGetProperty("size", out var s) ? s.GetInt64() : 0, notes);
                }
            }
            return meilleure;
        }
        catch (Exception) { return null; }
    }

    /// Télécharge le fichier d'installation (progression de 0 à 1), le vérifie, puis le lance. L'application doit ensuite se fermer.
    public static async Task Installer(Nouvelle n, IProgress<double> progression)
    {
        string dossier = Path.Combine(Path.GetTempPath(), "CalculLibre-maj");
        Directory.CreateDirectory(dossier);
        string fichier = Path.Combine(dossier, $"CalculLibre-Setup-{n.Version}.exe");
        using (var client = Client())
        {
            client.Timeout = TimeSpan.FromMinutes(30);
            using var rep = await client.GetAsync(n.Adresse, HttpCompletionOption.ResponseHeadersRead);
            rep.EnsureSuccessStatusCode();
            long total = rep.Content.Headers.ContentLength ?? n.Taille;
            await using var entree = await rep.Content.ReadAsStreamAsync();
            await using var sortie = File.Create(fichier);
            var tampon = new byte[81920];
            long lu = 0; int k;
            while ((k = await entree.ReadAsync(tampon)) > 0)
            {
                await sortie.WriteAsync(tampon.AsMemory(0, k));
                lu += k;
                if (total > 0) progression.Report(Math.Min(1, (double)lu / total));
            }
        }
        if (n.Empreinte != null)
        {
            await using var f = File.OpenRead(fichier);
            string calculee = Convert.ToHexString(await SHA256.HashDataAsync(f));
            if (!calculee.Equals(n.Empreinte, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(fichier); } catch (Exception) { }
                throw new InvalidOperationException("Le fichier téléchargé ne correspond pas à la version publiée. Mise à jour annulée.");
            }
        }
        progression.Report(1);
        // L'installateur affiche sa propre barre, ferme l'application, la remplace et la relance.
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(fichier, "/SILENT /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS") { UseShellExecute = true });
    }

    /// Bandeau « mise à jour disponible » avec son bouton et sa barre de progression.
    public static Microsoft.UI.Xaml.FrameworkElement Bandeau(Nouvelle n, Microsoft.UI.Xaml.Window fenetre)
    {
        var barre = new Microsoft.UI.Xaml.Controls.ProgressBar { Minimum = 0, Maximum = 1, Value = 0, Visibility = Microsoft.UI.Xaml.Visibility.Collapsed, MinWidth = 260 };
        var etat = Ui.Text("", 12, color: Ui.Secondaire);
        var bouton = new Microsoft.UI.Xaml.Controls.Button { Content = "Mettre à jour" };
        var info = new Microsoft.UI.Xaml.Controls.InfoBar
        {
            IsOpen = true, IsClosable = true, Severity = Microsoft.UI.Xaml.Controls.InfoBarSeverity.Informational,
            Title = $"Mise à jour disponible : version {n.Version}",
            Message = $"Tu as la version {CouranteTexte}." + (n.Taille > 0 ? $" Téléchargement : {n.Taille / 1048576.0:0} Mo." : ""),
            ActionButton = bouton, MaxWidth = 760, HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Left,
        };
        var suivi = new Microsoft.UI.Xaml.Controls.StackPanel { Spacing = 4 };
        suivi.Children.Add(barre);
        suivi.Children.Add(etat);
        info.Content = suivi;
        bouton.Click += async (_, _) =>
        {
            bouton.IsEnabled = false;
            barre.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
            etat.Text = "Téléchargement…";
            try
            {
                await Installer(n, new Progress<double>(v => { barre.Value = v; etat.Text = $"Téléchargement… {v * 100:0} %"; }));
                etat.Text = "Installation en cours. L'application va se fermer puis se relancer.";
                await Task.Delay(1500);
                fenetre.Close();
            }
            catch (Exception e)
            {
                etat.Text = "Mise à jour impossible : " + e.Message;
                bouton.IsEnabled = true;
            }
        };
        return info;
    }
}
