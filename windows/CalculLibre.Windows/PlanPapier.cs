// Lecture d'un plan papier (photo, scan, PDF) par une IA en ligne : l'API Claude d'Anthropic.
// L'IA rend une description dans les mots du générateur ; le dessin reste fait par le cœur.
// Même principe que Sources/CalculLibre/Core/PlanPapier.swift côté Mac. Service payant à l'usage :
// chacun utilise sa propre clé d'accès, rangée dans le coffre d'identifiants de Windows (jamais dans un fichier).
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta;
using Anthropic.Models.Beta.Messages;
using CalculLibre.Core;
using global::Windows.Graphics.Imaging;
using global::Windows.Security.Credentials;
using global::Windows.Storage.Streams;

namespace CalculLibre.Windows;

/// Clé d'accès à l'API, gardée dans le gestionnaire d'identifiants de Windows.
static class CleIA
{
    const string Service = "CalculLibre", Compte = "cle-api-anthropic";

    public static string? Valeur
    {
        get
        {
            try
            {
                var c = new PasswordVault().Retrieve(Service, Compte);
                c.RetrievePassword();
                return string.IsNullOrWhiteSpace(c.Password) ? null : c.Password;
            }
            catch (Exception) { return null; }
        }
    }

    public static bool Presente => Valeur != null;

    /// Enregistre la clé ; une clé vide l'efface.
    public static void Enregistrer(string cle)
    {
        var coffre = new PasswordVault();
        try { coffre.Remove(coffre.Retrieve(Service, Compte)); } catch (Exception) { }
        cle = cle.Trim();
        if (cle.Length > 0) coffre.Add(new PasswordCredential(Service, Compte, cle));
    }
}

static class PlanPapier
{
    public sealed record Lecture(string Description, List<string> AVerifier);
    public sealed class Erreur(string message) : Exception(message);

    public const string Modele = "claude-opus-5-5";

    /// Bloc de contenu pour l'API : image réduite en JPEG, ou PDF tel quel.
    static async Task<BetaContentBlockParam> Bloc(string fichier)
    {
        if (Path.GetExtension(fichier).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            var octets = await File.ReadAllBytesAsync(fichier);
            if (octets.Length >= 30_000_000) throw new Erreur("Ce PDF est trop lourd (30 Mo au plus). Envoie seulement la page du schéma.");
            return new BetaRequestDocumentBlock { Source = new BetaBase64PdfSource { Data = Convert.ToBase64String(octets) } };
        }
        try
        {
            // Une photo de téléphone est réduite à 2 400 points de côté : assez pour lire un plan, plus léger à envoyer.
            using var entree = File.OpenRead(fichier);
            var decodeur = await BitmapDecoder.CreateAsync(entree.AsRandomAccessStream());
            double k = Math.Min(1, 2400.0 / Math.Max(decodeur.OrientedPixelWidth, decodeur.OrientedPixelHeight));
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
            return new BetaImageBlockParam { Source = new BetaBase64ImageSource { Data = Convert.ToBase64String(jpeg), MediaType = MediaType.ImageJpeg } };
        }
        catch (Erreur) { throw; }
        catch (Exception) { throw new Erreur("Impossible de lire ce fichier. Choisis une photo (JPEG, PNG) ou un PDF."); }
    }

    /// Envoie le plan à l'IA et rend la description à donner au générateur.
    public static async Task<Lecture> Lire(string fichier)
        => Analyser(await Demander(fichier, PidGen.SchemaGenerator.consigneLecturePlan, "Voici le plan. Décris l'installation comme demandé."));

    /// Envoie le fichier à l'IA avec une consigne, et rend son texte. Sert aussi à lire la photo d'un tableau électrique (Tableau.consigneLecture).
    public static async Task<string> Demander(string fichier, string consigne, string question)
    {
        var cle = CleIA.Valeur ?? throw new Erreur("Aucune clé d'accès enregistrée. Ajoute-la dans « Mon profil ».");
        var bloc = await Bloc(fichier);
        var client = new AnthropicClient { ApiKey = cle };
        BetaMessage reponse;
        try
        {
            reponse = await client.Beta.Messages.Create(new MessageCreateParams
            {
                Model = Modele,
                MaxTokens = 16000,
                OutputConfig = new BetaOutputConfig { Effort = Effort.Medium },
                // Si le modèle décline la demande, l'API la rejoue sur un modèle de secours.
                Betas = [AnthropicBeta.ServerSideFallback2026_07_01],
                Fallbacks = new([new("claude-opus-4-8")]),
                System = consigne,
                Messages =
                [
                    new BetaUserMessageParam
                    {
                        Content = new List<BetaContentBlockParam> { bloc, new BetaTextBlockParam { Text = question } },
                    },
                ],
            });
        }
        catch (AnthropicUnauthorizedException) { throw new Erreur("Clé d'accès refusée. Vérifie-la dans « Mon profil »."); }
        catch (AnthropicForbiddenException) { throw new Erreur("Clé d'accès refusée. Vérifie-la dans « Mon profil »."); }
        catch (AnthropicRateLimitException) { throw new Erreur("Trop de demandes ou crédit épuisé. Réessaie dans un moment."); }
        catch (Anthropic5xxException) { throw new Erreur("Le service est indisponible pour l'instant. Réessaie."); }
        catch (AnthropicApiException e) { throw new Erreur("Demande refusée par le service. " + e.Message); }
        catch (HttpRequestException e) { throw new Erreur("Pas de réponse du service (connexion internet ?). " + e.Message); }
        catch (TaskCanceledException) { throw new Erreur("Le service a mis trop de temps à répondre. Réessaie."); }

        if (reponse.StopReason == "refusal") throw new Erreur("L'IA n'a pas voulu lire ce document.");
        string texte = string.Join("\n", reponse.Content.Select(b => b.Value).OfType<BetaTextBlock>().Select(t => t.Text));
        return texte;
    }

    /// Sépare la description des lignes « à vérifier ».
    static Lecture Analyser(string texte)
    {
        var lignes = texte.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        string? premiere = lignes.FirstOrDefault(l => !l.StartsWith("à vérifier", StringComparison.OrdinalIgnoreCase));
        if (premiere == null) throw new Erreur("L'IA n'a rien reconnu sur ce plan.");
        var verifs = lignes.Where(l => l.StartsWith("à vérifier", StringComparison.OrdinalIgnoreCase))
                           .Select(l => l.Contains(':') ? l[(l.IndexOf(':') + 1)..].Trim() : l).ToList();
        return new Lecture(premiere, verifs);
    }
}
