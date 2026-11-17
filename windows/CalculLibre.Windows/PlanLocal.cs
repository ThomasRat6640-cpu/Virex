// Lecture d'un plan ou d'un schéma par une IA locale : Ollama, installé sur le PC (http://localhost:11434).
// Gratuit, sans clé, et le fichier ne quitte pas l'ordinateur. Même consigne et même réponse attendue que la
// lecture en ligne (PlanPapier) : une description dans les mots du générateur, puis des lignes « à vérifier ».
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CalculLibre.Core;
using global::Windows.Graphics.Imaging;
using global::Windows.Storage.Streams;

namespace CalculLibre.Windows;

static class PlanLocal
{
    public const string Adresse = "http://localhost:11434";
    /// Une IA locale est lente sans carte graphique : on lui laisse du temps.
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromMinutes(20) };
    static readonly HttpClient rapide = new() { Timeout = TimeSpan.FromSeconds(4) };

    /// Modèles installés dans Ollama ; null si Ollama ne répond pas (pas installé ou pas lancé).
    public static async Task<List<string>?> Modeles()
    {
        try
        {
            var rep = JsonNode.Parse(await rapide.GetStringAsync(Adresse + "/api/tags"));
            return (rep?["models"] as JsonArray ?? []).Select(m => m?["name"]?.GetValue<string>() ?? "").Where(n => n.Length > 0).ToList();
        }
        catch (Exception) { return null; }
    }

    /// Image envoyée au modèle : première page du PDF, ou photo réduite à 1 600 points de côté (JPEG).
    static async Task<byte[]> Image(string fichier, int cote = 1600)
    {
        try
        {
            IRandomAccessStream flux;
            if (Path.GetExtension(fichier).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                var doc = await global::Windows.Data.Pdf.PdfDocument.LoadFromFileAsync(await global::Windows.Storage.StorageFile.GetFileFromPathAsync(fichier));
                if (doc.PageCount == 0) throw new PlanPapier.Erreur("Ce PDF est vide.");
                using var page = doc.GetPage(0);
                var rendu = new InMemoryRandomAccessStream();
                await page.RenderToStreamAsync(rendu, new global::Windows.Data.Pdf.PdfPageRenderOptions { DestinationWidth = (uint)cote });
                rendu.Seek(0);
                flux = rendu;
            }
            else flux = File.OpenRead(fichier).AsRandomAccessStream();
            using var source = flux;
            var decodeur = await BitmapDecoder.CreateAsync(source);
            double k = Math.Min(1, (double)cote / Math.Max(decodeur.OrientedPixelWidth, decodeur.OrientedPixelHeight));
            var transfo = new BitmapTransform
            {
                ScaledWidth = (uint)Math.Max(1, Math.Round(decodeur.PixelWidth * k)),
                ScaledHeight = (uint)Math.Max(1, Math.Round(decodeur.PixelHeight * k)),
                InterpolationMode = BitmapInterpolationMode.Fant,
            };
            var pixels = await decodeur.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, transfo,
                                                          ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage);
            bool tourne = decodeur.OrientedPixelWidth != decodeur.PixelWidth;
            uint w = tourne ? transfo.ScaledHeight : transfo.ScaledWidth, h = tourne ? transfo.ScaledWidth : transfo.ScaledHeight;
            using var sortie = new InMemoryRandomAccessStream();
            var encodeur = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, sortie);
            encodeur.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, w, h, 96, 96, pixels.DetachPixelData());
            await encodeur.FlushAsync();
            var jpeg = new byte[sortie.Size];
            sortie.Seek(0);
            await sortie.AsStreamForRead().ReadExactlyAsync(jpeg);
            return jpeg;
        }
        catch (PlanPapier.Erreur) { throw; }
        catch (Exception) { throw new PlanPapier.Erreur("Impossible de lire ce fichier. Choisis un PDF ou une photo (JPEG, PNG)."); }
    }

    /// Fait lire le plan par le modèle local et rend la description à donner au générateur.
    public static async Task<PlanPapier.Lecture> Lire(string fichier, string modele)
        => Analyser(await Demander(fichier, modele, PidGen.SchemaGenerator.consigneLecturePlan, "Voici le plan. Décris l'installation comme demandé.", null));

    /// Fait relever par le modèle local la liste des appareils à câbler (consigne et forme de réponse du cœur : Cablage.consigneLecture).
    public static async Task<(CablageInstallation installation, List<string> aVerifier)> LireAppareils(string fichier, string modele)
        => Cablage.depuisLecture(await Demander(fichier, modele, Cablage.consigneLecture, "Voici le schéma hydraulique. Relève les appareils à câbler.", Cablage.schemaLecture()));

    /// Envoie l'image du plan et une consigne au modèle local, et rend son texte. `format` : schéma JSON imposé à la réponse.
    internal static async Task<string> Demander(string fichier, string modele, string consigne, string question, JsonObject? format, int cote = 1600)
    {
        string image = Convert.ToBase64String(await Image(fichier, cote));
        var demande = new JsonObject
        {
            ["model"] = modele, ["stream"] = false, ["options"] = new JsonObject { ["temperature"] = 0 },
            ["messages"] = new JsonArray(
                new JsonObject { ["role"] = "system", ["content"] = consigne },
                new JsonObject { ["role"] = "user", ["content"] = question, ["images"] = new JsonArray(image) }),
        };
        if (format != null) demande["format"] = format;
        string corps;
        try
        {
            using var rep = await http.PostAsync(Adresse + "/api/chat", new StringContent(demande.ToJsonString(), Encoding.UTF8, "application/json"));
            corps = await rep.Content.ReadAsStringAsync();
            if (!rep.IsSuccessStatusCode)
            {
                string detail = "";
                try { detail = JsonNode.Parse(corps)?["error"]?.GetValue<string>() ?? ""; } catch (Exception) { }
                throw new PlanPapier.Erreur($"Ollama a refusé la demande ({(int)rep.StatusCode}). {detail} Vérifie que le modèle « {modele} » est installé et qu'il sait lire les images.");
            }
        }
        catch (PlanPapier.Erreur) { throw; }
        catch (HttpRequestException) { throw new PlanPapier.Erreur("Ollama ne répond pas. Lance-le (icône Ollama dans la barre des tâches), puis réessaie."); }
        catch (TaskCanceledException) { throw new PlanPapier.Erreur("Le modèle local a mis trop de temps. Essaie un modèle plus petit ou un PC avec carte graphique."); }

        string texte;
        try { texte = JsonNode.Parse(corps)?["message"]?["content"]?.GetValue<string>() ?? ""; }
        catch (Exception) { throw new PlanPapier.Erreur("Réponse d'Ollama illisible."); }
        return texte;
    }

    /// Sépare la description des lignes « à vérifier » (même règle que la lecture en ligne).
    internal static PlanPapier.Lecture Analyser(string texte)
    {
        texte = Regex.Replace(texte, @"<think>.*?</think>", "", RegexOptions.Singleline);   // certains modèles écrivent leur réflexion
        var lignes = texte.Split('\n').Select(l => l.Trim().TrimStart('-', '*', '•', ' ').Trim('`', '"', '«', '»', ' ')).Where(l => l.Length > 0).ToList();
        string? premiere = lignes.FirstOrDefault(l => !l.StartsWith("à vérifier", StringComparison.OrdinalIgnoreCase));
        if (premiere == null) throw new PlanPapier.Erreur("L'IA locale n'a rien reconnu sur ce plan.");
        var verifs = lignes.Where(l => l.StartsWith("à vérifier", StringComparison.OrdinalIgnoreCase))
                           .Select(l => l.Contains(':') ? l[(l.IndexOf(':') + 1)..].Trim() : l).ToList();
        return new PlanPapier.Lecture(premiere, verifs);
    }
}
