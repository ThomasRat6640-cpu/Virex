// Lecture d'un plan papier (photo, scan, PDF) ou d'une photo de tableau par l'IA embarquée de Virex :
// sans clé, sans internet, le fichier ne quitte pas l'ordinateur. Tout le travail est dans le cœur commun (core/Ia.cs),
// le même que sur Mac ; ici on prépare seulement l'image et on appelle le cœur hors du fil de l'interface.
using System.Text.Json.Nodes;
using CalculLibre.Core;
using global::Windows.Graphics.Imaging;
using global::Windows.Storage.Streams;

namespace CalculLibre.Windows;

static class PlanPapier
{
    public sealed record Lecture(string Description, List<string> AVerifier);
    public sealed class Erreur(string message) : Exception(message);

    /// L'IA est-elle livrée avec cette installation ? (dossier ia à côté de l'application)
    public static bool Disponible => MoteurIA.disponible();
    public const string Absente = "L'IA de Virex n'est pas installée sur ce PC. Lance une fois tools\\telecharger_ia.ps1 puis recompile ou réinstalle l'application.";

    /// Image envoyée au modèle : première page du PDF, ou photo réduite à 1 600 points de côté (JPEG).
    internal static async Task<byte[]> Image(string fichier, int cote = 1600)
    {
        try
        {
            IRandomAccessStream flux;
            if (Path.GetExtension(fichier).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                var doc = await global::Windows.Data.Pdf.PdfDocument.LoadFromFileAsync(await global::Windows.Storage.StorageFile.GetFileFromPathAsync(fichier));
                if (doc.PageCount == 0) throw new Erreur("Ce PDF est vide.");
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
        catch (Erreur) { throw; }
        catch (Exception) { throw new Erreur("Impossible de lire ce fichier. Choisis un PDF ou une photo (JPEG, PNG)."); }
    }

    /// Appel du cœur hors du fil de l'interface ; une erreur prévue revient en clair.
    static async Task<T> Ia<T>(Func<T> f)
    {
        if (!Disponible) throw new Erreur(Absente);
        try { return await Task.Run(f); }
        catch (MoteurIA.Erreur e) { throw new Erreur(e.Message); }
        catch (System.Text.Json.JsonException) { throw new Erreur("L'IA n'a pas rendu une réponse lisible. Réessaie, ou décris l'installation par écrit."); }
    }

    /// Lit le plan et rend la description à donner au générateur par mots.
    public static async Task<Lecture> Lire(string fichier)
    {
        var image = await Image(fichier, 2400);
        var l = await Ia(() => CalculLibre.Core.Ia.lirePlan(image));
        return new Lecture(l.description, l.aVerifier);
    }

    /// Lit le plan, remplit la fiche (générateurs, départs, émetteurs) et compose le schéma pièce par pièce.
    public static async Task<(Schema schema, PidGen.SchemaGenerator.Comprehension comprehension)> Composer(string fichier)
    {
        var image = await Image(fichier, 2400);
        return await Ia(() => CalculLibre.Core.Ia.composer(null, image, Path.GetFileNameWithoutExtension(fichier)));
    }

    /// Range une description écrite dans une fiche et compose le schéma pièce par pièce.
    public static Task<(Schema schema, PidGen.SchemaGenerator.Comprehension comprehension)> ComposerTexte(string description)
        => Ia(() => CalculLibre.Core.Ia.composer(description));

    /// Relève les appareils à câbler sur un schéma hydraulique (consigne du cœur : Cablage.consigneLecture).
    public static async Task<(CablageInstallation installation, List<string> aVerifier)> LireAppareils(string fichier)
        => Cablage.depuisLecture(await Demander(fichier, Cablage.consigneLecture + "\n\n" + SavoirHydro.lecture, "Voici le schéma hydraulique. Relève les appareils à câbler.", Cablage.schemaLecture()));

    /// Envoie l'image et une consigne à l'IA, et rend son texte. `format` : schéma JSON imposé à la réponse.
    public static async Task<string> Demander(string fichier, string consigne, string question, JsonObject? format = null, int cote = 1600)
    {
        var image = await Image(fichier, cote);
        return await Ia(() => MoteurIA.demander(consigne, question, [image], json: format != null, jetons: 2500, schema: format));
    }
}
