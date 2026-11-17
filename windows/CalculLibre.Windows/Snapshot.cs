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
                // Note de calcul PDF de chaque calculateur
                try
                {
                    Directory.CreateDirectory(Path.Combine(dossier, "pdf"));
                    NotePdf.Write(Path.Combine(dossier, "pdf", c.id + ".pdf"), c.title, c.category.name, c.summary, NotePdf.Hypotheses(c, c.defaults), r,
                                  c.references, c.limits, new NoteContext("Affaire d'essai", "A", "Client d'essai"), new Company { Name = "Entreprise d'essai", Author = "Rédacteur d'essai" });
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
                    await Enregistrer(PidDraw.Vue(PidDraw.Plan(s, res, perso.VersCoeur())), hote, Path.Combine(dossier, $"pid-plan{k + 1}.png"), journal);
                    Directory.CreateDirectory(Path.Combine(dossier, "pdf"));
                    string planPdf = Path.Combine(dossier, "pdf", $"pid-plan{k + 1}.pdf");
                    NotePdf.WritePlan(planPdf, s.name, PidDraw.Plan(s, res, perso.VersCoeur(), format: "A3", designWidth: 1150, hauteur: 800));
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
            // Schémas électriques types : dessin à l'écran (PNG), schéma PDF A3 et note de calcul
            for (int k = 0; k < ElecView.exemples.Length && "elec-schema".StartsWith(prefixe.Length > 11 ? prefixe[..11] : prefixe); k++)
            {
                try
                {
                    var (t, _) = Elec.generer(ElecView.exemples[k]);
                    await Enregistrer(PidDraw.Vue(ElecDraw.Sketch(t, Elec.compute(t))), hote, Path.Combine(dossier, $"elec-schema{k + 1}.png"), journal);
                    Directory.CreateDirectory(Path.Combine(dossier, "pdf"));
                    string plan = Path.Combine(dossier, "pdf", $"elec-schema{k + 1}-plan.pdf"), pdf = Path.Combine(dossier, "pdf", $"elec-schema{k + 1}.pdf");
                    NotePdf.WritePlan(plan, t.name, ElecDraw.Sketch(t, Elec.compute(t)));
                    NotePdf.Write(pdf, t.name, "Schémas électriques", Elec.summary, [], Elec.note(t), Elec.references, Elec.limits,
                                  new NoteContext("Affaire d'essai"), new Company { Name = "Entreprise d'essai", Author = "Rédacteur d'essai" },
                                  schema: ElecDraw.Sketch(t, Elec.compute(t)));
                    if (prefixe.Length > 0) { await PagesEnPng(plan, journal); await PagesEnPng(pdf, journal); }
                }
                catch (Exception e) { journal.Add($"PLANTAGE elec {k + 1} : {e.Message}"); }
            }
            // Câblages de chaufferie types, déduits des schémas P&ID
            for (int k = 0; k < CablageView.exemples.Length && "elec-cablage".StartsWith(prefixe.Length > 12 ? prefixe[..12] : prefixe); k++)
            {
                try
                {
                    var (s, _) = PidGen.SchemaGenerator.generer(CablageView.exemples[k]);
                    string titre = "Câblage électrique — " + s.name;
                    await Enregistrer(PidDraw.Vue(CablageDraw.Sketch(titre, Cablage.compute(s))), hote, Path.Combine(dossier, $"elec-cablage{k + 1}.png"), journal);
                    Directory.CreateDirectory(Path.Combine(dossier, "pdf"));
                    string pdf = Path.Combine(dossier, "pdf", $"elec-cablage{k + 1}.pdf");
                    NotePdf.Write(pdf, titre, "Schémas électriques", Cablage.summary, [], Cablage.note(s), Cablage.references, Cablage.limits,
                                  new NoteContext("Affaire d'essai"), new Company { Name = "Entreprise d'essai", Author = "Rédacteur d'essai" },
                                  schema: CablageDraw.Sketch(titre, Cablage.compute(s)));
                    if (prefixe.Length > 0) await PagesEnPng(pdf, journal);
                }
                catch (Exception e) { journal.Add($"PLANTAGE câblage {k + 1} : {e.Message}"); }
            }
            // Banc d'essai de la lecture par l'IA locale (demandé seulement par le préfixe « elec-ia », car c'est long) :
            // chaque plan P&ID type est écrit en PDF puis relu ; on compare à la liste exacte connue du cœur.
            if (prefixe == "elec-ia" || prefixe == "elec-reperes")
            {
                bool sansIA = prefixe == "elec-reperes";   // « elec-reperes » : seulement la lecture du texte du PDF, immédiate
                var modeles = sansIA ? null : await PlanLocal.Modeles();
                string modele = modeles?.FirstOrDefault(m => m == Store.D.ModeleOllama) ?? modeles?.FirstOrDefault() ?? "";
                journal.Add(modele.Length == 0 ? "IA locale : Ollama absent ou sans modèle" : $"IA locale : modèle {modele}");
                for (int k = 0; k < CablageView.exemples.Length && (modele.Length > 0 || sansIA); k++)
                {
                    try
                    {
                        var (s, _) = PidGen.SchemaGenerator.generer(CablageView.exemples[k]);
                        var attendu = Cablage.depuisSchema(s);
                        string pdf = Path.Combine(dossier, $"elec-ia-plan{k + 1}.pdf");
                        NotePdf.WritePlan(pdf, s.name, PidDraw.Plan(s, PidCalc.SchemaCalc.compute(s), Cartouche.Standard, format: "A3", designWidth: 1150, hauteur: 800));
                        string Detail(CablageInstallation i) => string.Join(", ", i.appareils.GroupBy(a => a.type).Select(g => $"{g.Count()} {g.Key}"));
                        journal.Add($"plan {k + 1} « {CablageView.exemples[k]} » — attendu ({attendu.appareils.Count}) : {Detail(attendu)}");
                        var chrono = System.Diagnostics.Stopwatch.StartNew();
                        {
                            var etiquettes = PlanTexte.Etiquettes(pdf);
                            var lu = Cablage.depuisReperes(etiquettes);
                            var c = Cablage.comparer(attendu, lu);
                            journal.Add($"  lecture des repères du PDF (sans IA) {chrono.Elapsed.TotalMilliseconds:0} ms : trouvés {c.trouves}, manqués {c.manques}, en trop {c.enTrop} — {Detail(lu)} — {etiquettes.Count} étiquettes — reconnus : {string.Join(" | ", lu.appareils.Select(a => a.repere))}");
                        }
                        if (sansIA) continue;
                        chrono.Restart();
                        try
                        {
                            var ancienne = await PlanLocal.Lire(pdf, modele);
                            var lu = Cablage.depuisSchema(PidGen.SchemaGenerator.generer(ancienne.Description).Item1);
                            var c = Cablage.comparer(attendu, lu);
                            journal.Add($"  ancienne lecture (description) {chrono.Elapsed.TotalSeconds:0} s : trouvés {c.trouves}, manqués {c.manques}, en trop {c.enTrop} — {Detail(lu)} — « {ancienne.Description} »");
                        }
                        catch (Exception e) { journal.Add($"  ancienne lecture : échec — {e.Message}"); }
                        chrono.Restart();
                        try
                        {
                            var (lu, verif) = await PlanLocal.LireAppareils(pdf, modele);
                            var c = Cablage.comparer(attendu, lu);
                            journal.Add($"  nouvelle lecture (liste d'appareils) {chrono.Elapsed.TotalSeconds:0} s : trouvés {c.trouves}, manqués {c.manques}, en trop {c.enTrop} — {Detail(lu)} — à vérifier : {string.Join(" ; ", verif)}");
                        }
                        catch (Exception e) { journal.Add($"  nouvelle lecture : échec — {e.Message}"); }
                    }
                    catch (Exception e) { journal.Add($"PLANTAGE banc IA {k + 1} : {e.Message}"); }
                }
            }

            // Lecture d'une photo de tableau par la reconnaissance de texte de Windows : fichier donné par CALCUL_PHOTO
            if (prefixe == "elec-photo" && Environment.GetEnvironmentVariable("CALCUL_PHOTO") is { Length: > 0 } image)
            {
                var rangees = await PhotoTableau.Rangees(image);
                for (int k = 0; k < rangees.Count; k++) journal.Add($"rangée {k + 1} : " + string.Join(" | ", rangees[k]));
                var (lu, reste) = Tableau.depuisMarquages(rangees);
                journal.Add($"appareils reconnus ({lu.appareils.Count}) : " + string.Join(", ", lu.appareils.Select(x => $"{x.repere} {Tableau.caracteristiques(x)} (rangée {x.rangee}, amont {x.amont})")));
                journal.Add("non compris : " + string.Join(" ; ", reste));
            }
            // La page Tableau réalisé : ajouts successifs, schéma unifilaire, étiquettes PDF à l'échelle
            if ("elec-tableau".StartsWith(prefixe.Length > 12 ? prefixe[..12] : prefixe) && fenetre is MainWindow fen)
            {
                try
                {
                    var vue = new TableauReelView(fen);
                    hote.Children.Clear(); hote.Children.Add(vue); await Task.Delay(200);
                    foreach (var (fam, reference) in new[] { ("parafoudre", ""), ("interDiff", "ha.CDC742F"), ("disjoncteur", "ha.MFN716"), ("disjoncteur", "ha.MFN716"), ("disjoncteur", "ha.MFN710"),
                                                             ("interDiff", "ha.CDA743F"), ("disjoncteur", "ha.MFN732"), ("disjoncteur", "ha.MFN720"), ("contacteur", "") })
                    { vue.AjouterPourCapture(fam, reference); await Task.Delay(120); }
                    journal.Add("tableau réalisé : 9 ajouts sans plantage");
                    await Enregistrer(vue, hote, Path.Combine(dossier, "elec-tableau.png"), journal, vue.Page);
                    var t = new TableauReel { name = "Tableau d'essai" };
                    foreach (var (fam, reference, circuit) in new[] { ("parafoudre", "", ""), ("interDiff", "ha.CDC742F", ""), ("disjoncteur", "ha.MFN716", "Prises cuisine"), ("disjoncteur", "ha.MFN710", "Éclairage séjour"),
                                                                       ("interDiff", "ha.CDA743F", ""), ("disjoncteur", "ha.MFN732", "Plaque de cuisson"), ("disjoncteur", "ha.MFN720", "Lave-linge") })
                        Tableau.ajouter(t, fam, reference).circuit = circuit;
                    await Enregistrer(PidDraw.Vue(TableauDraw.Unifilaire(t, Tableau.compute(t))), hote, Path.Combine(dossier, "elec-tableau-unifilaire.png"), journal);
                    await Enregistrer(PidDraw.Vue(TableauDraw.Apercu(t, Tableau.etiquettes(t))), hote, Path.Combine(dossier, "elec-tableau-etiquettes.png"), journal);
                    Directory.CreateDirectory(Path.Combine(dossier, "pdf"));
                    string pdf = Path.Combine(dossier, "pdf", "elec-tableau-etiquettes.pdf");
                    TableauDraw.EtiquettesPdf(pdf, t, Tableau.etiquettes(t), 18);
                    if (prefixe.Length > 0) await PagesEnPng(pdf, journal);
                }
                catch (Exception e) { journal.Add($"PLANTAGE tableau réalisé : {e}"); }
            }
            // La page Câblage de chaufferie elle-même, vide puis remplie : pour relire l'écran à l'œil
            if ("elec-page".StartsWith(prefixe.Length > 9 ? prefixe[..9] : prefixe) && fenetre is MainWindow principale)
            {
                try
                {
                    var vide = new CablageView(principale);
                    await Enregistrer(vide, hote, Path.Combine(dossier, "elec-page-vide.png"), journal, vide.Page);
                    var remplie = new CablageView(principale, CablageView.exemples[0]);
                    await Enregistrer(remplie, hote, Path.Combine(dossier, "elec-page-remplie.png"), journal, remplie.Page);
                    // Plusieurs articles du catalogue ajoutés à la suite, dont deux fois le même
                    var ajouts = new CablageView(principale);
                    hote.Children.Clear(); hote.Children.Add(ajouts); await Task.Delay(200);
                    foreach (var (type, reference) in new[] { ("pompe", "gr.99411175"), ("pompe", "gr.99411175"), ("vanne3V", "th.SME130"), ("sonde", "si.QAD22"), ("sondeExt", "sa.EGT301F102") })
                    {
                        ajouts.AjouterPourCapture(type, reference);
                        await Task.Delay(150);
                    }
                    journal.Add("ajouts successifs : 5 appareils sans plantage");
                    await Enregistrer(ajouts, hote, Path.Combine(dossier, "elec-page-ajouts.png"), journal, ajouts.Page);
                }
                catch (Exception e) { journal.Add($"PLANTAGE page câblage : {e.Message}"); }
            }
            // Câblage saisi à la main : deux chaudières en cascade, références variées du catalogue chaufferie
            if ("elec-cablage".StartsWith(prefixe.Length > 12 ? prefixe[..12] : prefixe))
            {
                try
                {
                    var inst = new CablageInstallation { name = "Cascade de deux chaudières" };
                    foreach (var (type, reference) in new[] { ("sondeExt", ""), ("sonde", "g.sonde.pt1000"), ("thermostat", ""), ("pompe", "g.pompe.pwm"), ("pompe", ""),
                                                              ("vanne3V", "g.vanne3V.010"), ("chaudiere", ""), ("chaudiere", "g.chaudiere.bus"), ("alarme", "") })
                        inst.appareils.Add(new CablageAppareil { type = type, repere = Cablage.repereSuivant(inst, type), reference = reference });
                    await Enregistrer(PidDraw.Vue(CablageDraw.Sketch("Câblage électrique — " + inst.name, Cablage.compute(inst))), hote, Path.Combine(dossier, "elec-cablage-main.png"), journal);
                }
                catch (Exception e) { journal.Add($"PLANTAGE câblage à la main : {e.Message}"); }
            }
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

    /// `cible` : partie de la vue à enregistrer (par défaut la vue entière).
    static async Task Enregistrer(FrameworkElement vue, Grid hote, string chemin, List<string> journal, FrameworkElement? cible = null)
    {
        try
        {
            hote.Children.Clear();
            hote.Children.Add(vue);
            await Task.Delay(cible != null ? 400 : 40);   // laisse la mise en page se faire
            var image = new RenderTargetBitmap();
            await image.RenderAsync(cible ?? vue);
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
