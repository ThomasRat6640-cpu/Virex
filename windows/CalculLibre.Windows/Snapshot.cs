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
        Store.Persistant = false;
        try
        {
            Directory.CreateDirectory(dossier);
            foreach (var c in Catalog.all.Where(c => c.id.StartsWith(prefixe)))
            {
                CalcResult r;
                try { r = c.compute(new Inputs(c.defaults, c.fields)); }
                catch (Exception e) { journal.Add($"PLANTAGE {c.id} : {e.Message}"); continue; }
                // Jauges : le taux lu sur les textes doit être d'accord avec le statut donné par le cœur
                foreach (var ck in r.checks)
                {
                    if (Taux.De(ck) is not double t) { journal.Add($"jauge absente : {c.id} | {ck.label} | {ck.computed} | {ck.limit}"); continue; }
                    bool incoherent = (ck.status == Status.ok && t > 1.0005) || (ck.status == Status.fail && t < 0.9995);
                    journal.Add($"{(incoherent ? "JAUGE INCOHÉRENTE" : "jauge")} : {c.id} | {ck.label} | {ck.computed} | {ck.limit} | {t * 100:0.#} % | {ck.status}");
                }
                // Note de calcul PDF de chaque calculateur
                try
                {
                    Directory.CreateDirectory(Path.Combine(dossier, "pdf"));
                    NotePdf.Write(Path.Combine(dossier, "pdf", c.id + ".pdf"), c.title, c.category.name, c.summary, NotePdf.Hypotheses(c, c.defaults), r,
                                  c.references, c.limits,
                                  new NoteContext("Affaire d'essai", "A", "Client d'essai",
                                                  Cartouche: prefixe.Length > 0 ? new Cartouche { Nom = "Essai", Titre = "NOTE D'EXÉCUTION — ESSAI", Cases = Cartouche.CasesStandard("Rédacteur d'essai") } : null),
                                  new Company { Name = "Entreprise d'essai", Author = "Rédacteur d'essai" });
                }
                catch (Exception e) { journal.Add($"ÉCHEC PDF {c.id} : {e.Message}"); }
                // Avec un préfixe : chaque page du PDF est aussi rendue en PNG, pour la relire à l'œil
                if (prefixe.Length > 0) await PagesEnPng(Path.Combine(dossier, "pdf", c.id + ".pdf"), journal);
                for (int k = 0; k < r.charts.Count; k++)
                    await Enregistrer(FigureDraw.View(r.charts[k]), hote, Path.Combine(dossier, $"{c.id}-diagramme{k + 1}.png"), journal);
                for (int k = 0; k < r.figures.Count; k++)
                {
                    var f = r.figures[k];
                    if (!FigureDraw.Sait(f.kind)) { journal.Add($"non dessiné : {c.id} ({f.kind})"); continue; }
                    await Enregistrer(FigureDraw.View(f), hote, Path.Combine(dossier, $"{c.id}-{f.kind}{k + 1}.png"), journal);
                    Directory.CreateDirectory(Path.Combine(dossier, "dxf"));
                    File.WriteAllText(Path.Combine(dossier, "dxf", $"{c.id}-{f.kind}{k + 1}.dxf"), FigureDraw.Sketch(f).Dxf());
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
                    // Plan avec un cartouche personnalisé : écran (PNG), plan PDF A3 et export AutoCAD
                    var perso = new Cartouche { Nom = "Essai", Titre = "PLAN D'EXÉCUTION — ESSAI", Cases = Cartouche.CasesStandard("Rédacteur d'essai") };
                    perso.Cases[6].Valeur = $"ESSAI-{k + 1:00}";
                    perso.Cases[3].Valeur = "1/50";
                    var res = PidCalc.SchemaCalc.compute(s);
                    var logo = LogoEssai();
                    await Enregistrer(PidDraw.Vue(PidDraw.Plan(s, res, perso.VersCoeur(), logo: logo)), hote, Path.Combine(dossier, $"pid-plan{k + 1}.png"), journal);
                    Directory.CreateDirectory(Path.Combine(dossier, "pdf"));
                    string planPdf = Path.Combine(dossier, "pdf", $"pid-plan{k + 1}.pdf");
                    NotePdf.WritePlan(planPdf, s.name, PidDraw.Plan(s, res, perso.VersCoeur(), format: "A3", designWidth: 1150, hauteur: 800, logo: logo));
                    if (prefixe.Length > 0) await PagesEnPng(planPdf, journal);
                    string dxf = DXFExport.data(s, modele: perso.VersCoeur());
                    File.WriteAllText(Path.Combine(dossier, $"pid-plan{k + 1}.dxf"), dxf);
                    journal.Add($"dxf : pid-plan{k + 1}.dxf, cartouche personnalisé présent : {dxf.Contains($"ESSAI-{k + 1:00}") && dxf.Contains("1/50") && !dxf.Contains("PID-01")}");
                    // Sans cartouche : schéma seul à l'écran, DXF sans cartouche ni mention
                    await Enregistrer(PidDraw.Vue(PidDraw.Plan(s, res, Cartouche.Aucun)), hote, Path.Combine(dossier, $"pid-sans{k + 1}.png"), journal);
                    string nu = DXFExport.data(s, modele: Cartouche.Aucun), std = DXFExport.data(s, modele: Cartouche.Standard);
                    journal.Add($"dxf sans cartouche : pas de PID-01 {!nu.Contains("PID-01")}, pas de mention {!nu.Contains("valider par un professionnel")} ; "
                              + $"standard : PID-01 {std.Contains("PID-01")}, pas de mention {!std.Contains("valider par un professionnel")}");
                    var note = new PidCalc.SchemaNote(s);
                    string pdf = Path.Combine(dossier, "pdf", $"pid-schema{k + 1}.pdf");
                    Directory.CreateDirectory(Path.Combine(dossier, "pdf"));
                    NotePdf.Write(pdf, s.name, "Schémas P&ID", note.summary, [], note.compute(new Inputs([], [])), note.references, note.limits,
                                  new NoteContext("Affaire d'essai"), new Company { Name = "Entreprise d'essai", Author = "Rédacteur d'essai" },
                                  schema: PidDraw.Sketch(s, PidCalc.SchemaCalc.compute(s)));
                    if (prefixe.Length > 0) await PagesEnPng(pdf, journal);
                }
                catch (Exception e) { journal.Add($"PLANTAGE pid {k + 1} : {e.Message}"); }
            }

            // Note de projet d'essai : un schéma et deux calculs (valeurs par défaut), pages rendues en PNG
            try
            {
                var (s0, _) = PidGen.SchemaGenerator.generer(textes[0]);
                var projet = new Project { Name = "Projet d'essai", Site = "Site d'essai" };
                projet.Schemas.Add(new SavedSchema { Titre = "Chaufferie", Json = Pid.toJson(s0).ToJsonString() });
                foreach (var c in Catalog.all.Take(2))
                    projet.Calcs.Add(new SavedCalc { CalculatorId = c.id, Title = c.title, Indice = "B", Comment = "Observation d'essai",
                                                     Values = c.defaults.ToDictionary(kv => kv.Key, kv => StoredValue.From(kv.Value)) });
                var ctx = new NoteContext("Affaire d'essai", "A", "Client d'essai");
                var (entrees, erreurs) = ProjectsView.Entrees(projet, ctx);
                string pdf = Path.Combine(dossier, "pdf", "note-projet.pdf");
                Directory.CreateDirectory(Path.Combine(dossier, "pdf"));
                NotePdf.WriteProjet(pdf, projet.Name, "Site d'essai", ctx, new Company { Name = "Entreprise d'essai", Author = "Rédacteur d'essai" }, entrees);
                journal.Add($"note de projet : {entrees.Count} entrées, {erreurs.Count} ignorées");
                ProjectsView.ExcelProjet(projet).Enregistrer(Path.Combine(dossier, "projet.xlsx"));
                await PagesEnPng(pdf, journal);
            }
            catch (Exception e) { journal.Add($"PLANTAGE note de projet : {e.Message}"); }
        }
        catch (Exception e) { journal.Add("ERREUR : " + e); }
        try { File.WriteAllLines(Path.Combine(dossier, "snapshot.txt"), journal); } catch { }
        fenetre.Close();
    }

    /// Rend les pages d'un PDF en PNG avec le lecteur PDF de Windows.
    public static async Task PagesEnPng(string pdf, List<string> journal)
    {
        try
        {
            var fichier = await global::Windows.Storage.StorageFile.GetFileFromPathAsync(pdf);
            var doc = await global::Windows.Data.Pdf.PdfDocument.LoadFromFileAsync(fichier);
            for (uint k = 0; k < doc.PageCount && k < 8; k++)
            {
                using var page = doc.GetPage(k);
                using var sortie = File.Create(Path.ChangeExtension(pdf, null) + $"-page{k + 1}.png");
                using var flux = sortie.AsRandomAccessStream();
                await page.RenderToStreamAsync(flux, new global::Windows.Data.Pdf.PdfPageRenderOptions { DestinationWidth = 1000 });
            }
            journal.Add($"pages : {Path.GetFileName(pdf)} ({doc.PageCount})");
        }
        catch (Exception e) { journal.Add($"ÉCHEC pages {Path.GetFileName(pdf)} : {e.Message}"); }
    }

    /// Logo d'essai pour les plans : la plus grande image PNG de l'icône de l'appli. Nul si l'icône manque.
    static byte[]? LogoEssai()
    {
        var ico = Path.Combine(AppContext.BaseDirectory, "Assets", "CalculLibre.ico");
        if (!File.Exists(ico)) return null;
        var b = File.ReadAllBytes(ico);
        int n = BitConverter.ToUInt16(b, 4), meilleur = -1, taille = 0;
        for (int k = 0; k < n; k++) { int t = BitConverter.ToInt32(b, 6 + 16 * k + 8); if (t > taille) { taille = t; meilleur = k; } }
        if (meilleur < 0) return null;
        int debut = BitConverter.ToInt32(b, 6 + 16 * meilleur + 12);
        return b[debut..(debut + taille)];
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
