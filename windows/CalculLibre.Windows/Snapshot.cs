// Contrôle des dessins : `CalculLibre.exe --snapshot <dossier> [préfixe]` calcule chaque calculateur avec ses
// valeurs par défaut et enregistre ses diagrammes et schémas en PNG (équivalent du --snapshot de l'app Mac).
using System.Runtime.InteropServices.WindowsRuntime;
using CalculLibre.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using global::Windows.Graphics.Imaging;

namespace CalculLibre.Windows;

static class Snapshot
{
    /// Dossier demandé sur la ligne de commande, ou null en usage normal.
    public static (string dossier, string prefixe)? Demande()
    {
        var args = Environment.GetCommandLineArgs();
        int k = Array.IndexOf(args, "--snapshot");
        if (k < 0 || k + 1 >= args.Length) return null;
        return (args[k + 1], k + 2 < args.Length ? args[k + 2] : "");
    }

    public static async Task Run(Window fenetre, Grid hote, string dossier, string prefixe)
    {
        var journal = new List<string>();
        try
        {
            Directory.CreateDirectory(dossier);
            foreach (var c in Catalog.all.Where(c => c.id.StartsWith(prefixe)))
            {
                CalcResult r;
                try { r = c.compute(new Inputs(c.defaults, c.fields)); }
                catch (Exception e) { journal.Add($"PLANTAGE {c.id} : {e.Message}"); continue; }
                for (int k = 0; k < r.charts.Count; k++)
                    await Enregistrer(FigureDraw.View(r.charts[k]), hote, Path.Combine(dossier, $"{c.id}-diagramme{k + 1}.png"), journal);
                for (int k = 0; k < r.figures.Count; k++)
                {
                    var f = r.figures[k];
                    if (!FigureDraw.Sait(f.kind)) { journal.Add($"non dessiné : {c.id} ({f.kind})"); continue; }
                    await Enregistrer(FigureDraw.View(f), hote, Path.Combine(dossier, $"{c.id}-{f.kind}{k + 1}.png"), journal);
                }
            }
            // Schémas P&ID types, avec leurs calculs (flèches de sens, diamètres)
            string[] textes =
            [
                "Chaudière gaz 24 kW, 2 circuits radiateurs, 1 circuit plancher chauffant, ballon ECS",
                "Pompe à chaleur 12 kW, plancher chauffant, bouteille de découplage, ballon ECS",
                "Chauffe-eau solaire 4 m2 avec ballon et appoint électrique",
                "Chambre froide positive 6 kW au R32",
            ];
            for (int k = 0; k < textes.Length && "pid".StartsWith(prefixe.Length > 3 ? prefixe[..3] : prefixe); k++)
            {
                try
                {
                    var (s, _) = PidGen.SchemaGenerator.generer(textes[k]);
                    await Enregistrer(PidDraw.View(s, PidCalc.SchemaCalc.compute(s)), hote, Path.Combine(dossier, $"pid-schema{k + 1}.png"), journal);
                }
                catch (Exception e) { journal.Add($"PLANTAGE pid {k + 1} : {e.Message}"); }
            }
        }
        catch (Exception e) { journal.Add("ERREUR : " + e); }
        try { File.WriteAllLines(Path.Combine(dossier, "snapshot.txt"), journal); } catch { }
        fenetre.Close();
    }

    static async Task Enregistrer(FrameworkElement vue, Grid hote, string chemin, List<string> journal)
    {
        try
        {
            hote.Children.Clear();
            hote.Children.Add(vue);
            await Task.Delay(40);   // laisse la mise en page se faire
            var image = new RenderTargetBitmap();
            await image.RenderAsync(vue);
            var pixels = (await image.GetPixelsAsync()).ToArray();
            using var fichier = File.Create(chemin);
            using var flux = fichier.AsRandomAccessStream();
            var png = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, flux);
            png.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)image.PixelWidth, (uint)image.PixelHeight, 96, 96, pixels);
            await png.FlushAsync();
            journal.Add($"ok : {Path.GetFileName(chemin)} ({image.PixelWidth} × {image.PixelHeight})");
        }
        catch (Exception e) { journal.Add($"ÉCHEC {Path.GetFileName(chemin)} : {e.Message}"); }
    }
}
