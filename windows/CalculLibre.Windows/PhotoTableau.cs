// Lecture d'une photo de tableau électrique par la reconnaissance de texte de Windows (hors ligne, gratuite) :
// on relève les marquages imprimés sur les appareils (« C16 », « 40A 30mA », « Type A ») et les textes des étiquettes,
// rangés par rangée et de gauche à droite. Le cœur (Tableau.depuisMarquages) en fait la liste des appareils.
// C'est une aide : sur une photo floue, de biais ou mal éclairée, des appareils manqueront.
using global::Windows.Graphics.Imaging;
using global::Windows.Media.Ocr;
using global::Windows.Storage.Streams;

namespace CalculLibre.Windows;

static class PhotoTableau
{
    /// Textes lus sur la photo, regroupés en rangées (de haut en bas), chaque rangée de gauche à droite.
    /// Liste vide si la reconnaissance de texte n'est pas disponible ou si rien n'est lu.
    public static async Task<List<List<string>>> Rangees(string fichier)
    {
        var moteur = OcrEngine.TryCreateFromLanguage(new global::Windows.Globalization.Language("fr")) ?? OcrEngine.TryCreateFromUserProfileLanguages();
        if (moteur == null) return [];
        var image = await Charger(fichier);
        if (image == null) return [];
        var lu = await moteur.RecognizeAsync(image);
        // Chaque mot avec sa position ; les mots proches sur une même ligne forment un marquage
        var mots = lu.Lines.SelectMany(l => l.Words).Select(w => (w.Text, r: w.BoundingRect)).ToList();
        if (mots.Count == 0) return [];
        double hauteurMot = mots.Select(m => m.r.Height).OrderBy(h => h).ElementAt(mots.Count / 2);
        var rangees = new List<List<(string texte, double x, double y)>>();
        foreach (var ligne in lu.Lines.OrderBy(l => l.Words[0].BoundingRect.Y))
        {
            // Morceaux d'une ligne séparés par un grand blanc : deux appareils voisins
            var morceaux = new List<(string texte, double x, double y)>();
            var courant = new List<string>(); double fin = double.NaN, x0 = 0, y0 = 0;
            foreach (var w in ligne.Words.OrderBy(w => w.BoundingRect.X))
            {
                var r = w.BoundingRect;
                if (courant.Count > 0 && r.X - fin > hauteurMot * 1.2) { morceaux.Add((string.Join(" ", courant), x0, y0)); courant.Clear(); }
                if (courant.Count == 0) { x0 = r.X; y0 = r.Y + r.Height / 2; }
                courant.Add(w.Text); fin = r.X + r.Width;
            }
            if (courant.Count > 0) morceaux.Add((string.Join(" ", courant), x0, y0));
            foreach (var m in morceaux)
            {
                // Même rangée de tableau : centres à moins de quatre hauteurs de texte (marquage et étiquette d'un même appareil)
                var rangee = rangees.FirstOrDefault(rg => Math.Abs(rg.Average(x => x.y) - m.y) < hauteurMot * 4);
                if (rangee == null) rangees.Add(rangee = []);
                rangee.Add(m);
            }
        }
        return rangees.OrderBy(rg => rg.Average(x => x.y)).Select(rg => rg.OrderBy(x => x.x).Select(x => x.texte).ToList()).ToList();
    }

    /// Image prête pour la reconnaissance : photo (JPEG, PNG) ou première page d'un PDF, réduite à la taille admise.
    static async Task<SoftwareBitmap?> Charger(string fichier)
    {
        try
        {
            IRandomAccessStream flux;
            if (Path.GetExtension(fichier).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                var doc = await global::Windows.Data.Pdf.PdfDocument.LoadFromFileAsync(await global::Windows.Storage.StorageFile.GetFileFromPathAsync(fichier));
                if (doc.PageCount == 0) return null;
                using var page = doc.GetPage(0);
                var rendu = new InMemoryRandomAccessStream();
                await page.RenderToStreamAsync(rendu, new global::Windows.Data.Pdf.PdfPageRenderOptions { DestinationWidth = 3000 });
                rendu.Seek(0);
                flux = rendu;
            }
            else flux = File.OpenRead(fichier).AsRandomAccessStream();
            using var source = flux;
            var decodeur = await BitmapDecoder.CreateAsync(source);
            double k = Math.Min(1, OcrEngine.MaxImageDimension / (double)Math.Max(decodeur.OrientedPixelWidth, decodeur.OrientedPixelHeight));
            var transfo = new BitmapTransform { ScaledWidth = (uint)Math.Max(1, decodeur.PixelWidth * k), ScaledHeight = (uint)Math.Max(1, decodeur.PixelHeight * k), InterpolationMode = BitmapInterpolationMode.Fant };
            return await decodeur.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transfo, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage);
        }
        catch (Exception) { return null; }
    }
}
