// Contrôle des dessins : `Virex.exe --snapshot <dossier> [préfixe]` calcule chaque calculateur avec ses
// valeurs par défaut et enregistre ses diagrammes et schémas en PNG (équivalent du --snapshot de l'app Mac).
using System.Runtime.InteropServices.WindowsRuntime;
using Virex.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using global::Windows.Graphics.Imaging;

namespace Virex.Windows;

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
            // Accueil : ce que fait la touche Entrée (MiniIA.Entree, la même décision que HomeView)
            if ("accueil".StartsWith(prefixe.Length > 7 ? prefixe[..7] : prefixe))
                foreach (var q in new[] { "Bonjour, qui es-tu ?", "tu peux m'expliquer une bouteille de découplage ?", "comment ça marche une PAC ?",
                                          "à quoi sert un vase d'expansion", "pompe qui fuit",
                                          "diamètre de tuyauterie", "dimensionner un vase d'expansion", "combien de radiateurs pour 20 m² ?",
                                          "calcul de la puissance d'une PAC ?", "dessine le schéma : chaudière gaz 24 kW, 4 radiateurs", "créer un projet maison" })
                {
                    var premiere = MiniIA.Entree(q);
                    journal.Add($"accueil « {q} » → {(premiere == null ? "question envoyée à l'IA" : premiere.Titre)}");
                }
            // Calculateur DJU (comme --climat sur Mac) : cache de températures artificielles, sans réseau, maison fictive
            if ("climat".StartsWith(prefixe.Length > 6 ? prefixe[..6] : prefixe))
            {
                try
                {
                    var fichierClimat = Path.Combine(dossier, "climat-essai.json");
                    var serie = new Virex.Core.Climat.SerieClimat(new Virex.Core.Climat.LieuClimat(45.7772, 3.0870, 400, "FR", "63", "Maison d'essai, Clermont-Ferrand"))
                    { source = "Températures artificielles (contrôle en image)", version = "essai", maille = "aucune" };
                    var hier = DateOnly.FromDateTime(DateTime.Today).AddDays(-1);
                    var origine = Virex.Core.Climat.SerieClimat.origine;
                    var heures = new float[(hier.DayNumber - origine.DayNumber + 1) * 24];
                    var hasard = new Random(7);
                    for (int i = 0; i < heures.Length; i++)
                    {
                        var jour = origine.AddDays(i / 24);
                        double saison = 11 - 9.5 * Math.Cos(2 * Math.PI * (jour.DayOfYear - 18) / 365.25), cycle = 4.5 * Math.Sin(2 * Math.PI * (i % 24 - 9) / 24);
                        heures[i] = (float)(saison + cycle + (hasard.NextDouble() - 0.5) * 6);
                    }
                    serie.Ajouter(new Virex.Core.Climat.BlocHoraire(origine, heures, 45.8, 3.1), hier.AddDays(1));
                    serie.Enregistrer(fichierClimat);
                    // WinUI ne dessine que ce qui tient dans la fenêtre : la page est photographiée en 5 morceaux, en la faisant défiler
                    var climat = new ClimatView(fichierClimat, hEssai: 200);
                    var vue = new Border { Background = Ui.Res("VirexPage"), Width = 1100, Height = 760, Child = climat };
                    await Enregistrer(vue, hote, Path.Combine(dossier, "climat-dju-1.png"), journal);
                    for (int k = 1; k < 5; k++)
                    {
                        climat.Defiler(k * 700);
                        await Enregistrer(vue, hote, Path.Combine(dossier, $"climat-dju-{k + 1}.png"), journal, deja: true);
                    }
                }
                catch (Exception e) { journal.Add($"PLANTAGE climat : {e.Message}"); }
            }
            // Pages entières sur le fond de la fenêtre (charte de couleurs, comme sur Mac) : accueil et un calculateur
            if ("pages".StartsWith(prefixe.Length > 5 ? prefixe[..5] : prefixe) && fenetre is MainWindow mw)
            {
                // Thème de Windows, puis thème clair forcé (fond crème du Mac)
                foreach (var (theme, suffixe) in new[] { (ElementTheme.Default, ""), (ElementTheme.Light, "-clair") })
                {
                    FrameworkElement Page(FrameworkElement v)
                    {
                        var b = new Border { Width = 1150, Height = 1000, Child = v, RequestedTheme = theme };
                        b.SetValue(Border.BackgroundProperty, theme == ElementTheme.Light ? new Microsoft.UI.Xaml.Media.SolidColorBrush(global::Windows.UI.Color.FromArgb(255, 0xF6, 0xF1, 0xEA)) : Ui.Res("VirexPage"));
                        return b;
                    }
                    await Enregistrer(Page(new HomeView(mw)), hote, Path.Combine(dossier, $"page-accueil{suffixe}.png"), journal);
                    if (Catalog.calculator("chauf.radiateur") is { } calcRad)
                        await Enregistrer(Page(new CalculatorView(calcRad, mw)), hote, Path.Combine(dossier, $"page-calcul{suffixe}.png"), journal);
                }
            }
            foreach (var c in Catalog.all.Where(c => c.id.StartsWith(prefixe)))
            {
                CalcResult r;
                try { r = c.calculer(new Inputs(c.defaults, c.fields)); }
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
                                                  Cartouche: prefixe.Length > 0 ? new Cartouche { Nom = "Essai", Titre = "NOTE D'EXÉCUTION - ESSAI", Cases = Cartouche.CasesStandard("Rédacteur d'essai") } : null),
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
            // Carte de l'ensoleillement du calculateur photovoltaïque
            // Vue 3D de l'installation photovoltaïque, sous trois angles et trois orientations
            if (prefixe == "ecl-soleil")
            {
                // Course du soleil : maison type le 21 juin à 8 h, 12 h et 17 h, puis zoom ×2
                foreach (var (nom, h, zoom) in new[] { ("8h", 8.0, 1.0), ("12h", 12.0, 1.0), ("17h", 17.0, 1.0), ("zoom", 15.0, 2.0) })
                {
                    var vue = new Installation3D();
                    vue.Mettre("s", 30, 10, 1.95, "Département d'essai", 45.8);
                    vue.Moment(6, h, zoom);
                    await Enregistrer(new Border { Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White), Padding = new Thickness(12), Child = vue, Width = 680 },
                                      hote, Path.Combine(dossier, $"ecl-soleil-{nom}.png"), journal);
                }
            }
            if (prefixe == "ecl-maison")
            {
                // Bâtiments réels (formes écrites à la main, sans réseau) : maison en L tournée, puis grand bâtiment à toit-terrasse
                static List<(double x, double y)> Tourne(IEnumerable<(double x, double y)> pts, double deg)
                    => pts.Select(p => (p.x * Math.Cos(deg * Math.PI / 180) - p.y * Math.Sin(deg * Math.PI / 180), p.x * Math.Sin(deg * Math.PI / 180) + p.y * Math.Cos(deg * Math.PI / 180))).ToList();
                var essais = new[]
                {
                    ("l", new Batiment(Tourne([(-7, -4), (7, -4), (7, 4), (1, 4), (1, 10), (-7, 10)], 25), 5.8, 2, "Résidentiel", true), 30.0, 10, -35.0),
                    ("l-dessus", new Batiment(Tourne([(-7, -4), (7, -4), (7, 4), (1, 4), (1, 10), (-7, 10)], 25), 5.8, 2, "Résidentiel", true), 30.0, 10, 0.0),
                    ("terrasse", new Batiment(Tourne([(-15, -10), (15, -10), (15, 10), (-15, 10)], -10), 12, 4, "Résidentiel", true), 30.0, 40, -35.0),
                };
                foreach (var (nom, b, tilt, nb, angle) in essais)
                {
                    var vue = new Installation3D();
                    vue.Mettre("s", tilt, nb, 1.95, "Département d'essai", 45.8);
                    vue.MettreBatiment(new AdresseTrouvee("1 rue d'essai 63000 Ville d'essai", 3.08, 45.77, "63"), b);
                    vue.Angle(angle, nom.EndsWith("dessus") ? 80 : null);
                    await Enregistrer(new Border { Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White), Padding = new Thickness(12), Child = vue, Width = 680 },
                                      hote, Path.Combine(dossier, $"ecl-maison-{nom}.png"), journal);
                }
                // Bâtiment réel lu en direct (mairie de Clermont-Ferrand, adresse publique) avec la photo aérienne : il faut Internet
                try
                {
                    using var http = new System.Net.Http.HttpClient();
                    var a = AdresseSolaire.lireAdresses(await http.GetStringAsync(AdresseSolaire.urlRecherche("10 rue Philippe Marcombes Clermont-Ferrand"))).First();
                    var reel = AdresseSolaire.lireBatiment(await http.GetStringAsync(AdresseSolaire.urlBatiments(a.lon, a.lat)), a.lon, a.lat);
                    var vue = new Installation3D();
                    vue.Mettre("s", 30, 12, 1.95);
                    vue.MettreBatiment(a, reel);
                    vue.Angle(-35);
                    var cadre = new Border { Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White), Padding = new Thickness(12), Child = vue, Width = 680 };
                    hote.Children.Clear(); hote.Children.Add(cadre);
                    await Task.Delay(5000);   // le temps de recevoir la photo aérienne
                    await Enregistrer(cadre, hote, Path.Combine(dossier, "ecl-maison-reel.png"), journal);
                    // Bâtiment dessiné à la main au même endroit (maison de 12 × 9 m)
                    var dessine = AdresseSolaire.batimentDessine([(-6, -4.5), (6, -4.5), (6, 4.5), (-6, 4.5)], 5.5);
                    vue.MettreBatiment(a, dessine);
                    await Task.Delay(5000);
                    await Enregistrer(cadre, hote, Path.Combine(dossier, "ecl-maison-dessinee.png"), journal);
                    vue.InverserToit();
                    await Enregistrer(cadre, hote, Path.Combine(dossier, "ecl-maison-dessinee-inverse.png"), journal);
                }
                catch (Exception e) { journal.Add($"PLANTAGE bâtiment réel : {e.Message}"); }
            }
            if (prefixe == "ecl-3d")
            {
                foreach (var (nom, orient, tilt, nb, angle) in new[] { ("sud", "s", 30.0, 8, -35.0), ("est", "eo", 15.0, 12, 30.0), ("cote", "s", 45.0, 20, -90.0) })
                {
                    var vue = new Installation3D();
                    vue.Mettre(orient, tilt, nb, 1.95);
                    vue.Angle(angle);
                    await Enregistrer(new Border { Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White), Padding = new Thickness(12), Child = vue, Width = 680 },
                                      hote, Path.Combine(dossier, $"ecl-3d-{nom}.png"), journal);
                }
                // 20 panneaux sur une maison type : toit plein sur un pan, puis les deux pans cochés
                {
                    var vue = new Installation3D();
                    vue.Mettre("s", 30, 20, 1.95);
                    vue.Pans(true, true);
                    vue.Angle(-150);
                    await Enregistrer(new Border { Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White), Padding = new Thickness(12), Child = vue, Width = 680 },
                                      hote, Path.Combine(dossier, "ecl-3d-deux-pans.png"), journal);
                }
            }            if (prefixe == "ecl-carte")
            {
                var carte = new CarteSolaireView(_ => { }, (_, _) => { });
                carte.Mettre("13", "s", 30);
                var cadreCarte = new Border { Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White), Padding = new Thickness(12), Child = carte, Width = 520 };
                await Enregistrer(cadreCarte, hote, Path.Combine(dossier, "ecl-carte.png"), journal);
                // Même carte zoomée sur Clermont-Ferrand (une vue n'a qu'un parent : on la garde dans le même cadre)
                carte.ZoomerSur(3.08, 45.77, 6);
                await Enregistrer(cadreCarte, hote, Path.Combine(dossier, "ecl-carte-zoom.png"), journal);
                // Ombrière de parking : 20 places, puis le matériel avec portiques
                var ombriere = new Installation3D();
                ombriere.MettreParking(12, 3, 3, 5, 5, 7, "s", 150, 1.95, "Puy-de-Dôme (63)", 45.7, (3.09, 45.78));
                ombriere.Moment(6, 14);
                await Task.Delay(5000);   // photo satellite du sol (tuiles téléchargées)
                await Enregistrer(new Border { Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White), Padding = new Thickness(12), Child = ombriere, Width = 680 },
                                  hote, Path.Combine(dossier, "ecl-ombriere-3d.png"), journal);
                ombriere.Moment(6, 14, 3.5);
                (ombriere.Parent as Border)!.Child = null;
                await Enregistrer(new Border { Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White), Padding = new Thickness(12), Child = ombriere, Width = 680 },
                                  hote, Path.Combine(dossier, "ecl-ombriere-voitures.png"), journal);
                await Enregistrer(new Border { Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White), Padding = new Thickness(16), Child = TarifsPV.Contenu(86, 425, 11), Width = 900, RequestedTheme = ElementTheme.Light },
                                  hote, Path.Combine(dossier, "ecl-ombriere-tarifs.png"), journal);
                // Fenêtre « Tarifs et matériel » : petite installation (micro-onduleurs) et grande (onduleurs de chaîne)
                await Enregistrer(new Border { Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White), Padding = new Thickness(16), Child = TarifsPV.Resume(30, 425, () => { }), Width = 680, RequestedTheme = ElementTheme.Light }, hote, Path.Combine(dossier, "ecl-tarifs-resume.png"), journal);
                foreach (var (nb, nom) in new[] { (8, "ecl-tarifs-8.png"), (2000, "ecl-tarifs-2000.png") })
                    await Enregistrer(new Border { Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White), Padding = new Thickness(16), Child = TarifsPV.Contenu(nb, 425), Width = 900, RequestedTheme = ElementTheme.Light },
                                      hote, Path.Combine(dossier, nom), journal);
            }            // Schémas P&ID types, avec leurs calculs (flèches de sens, diamètres)
            string[] textes =
            [
                "Chaudière gaz 24 kW, 2 circuits radiateurs, 1 circuit plancher chauffant, ballon ECS",
                "Pompe à chaleur 12 kW, plancher chauffant, bouteille de découplage, ballon ECS",
                "Chauffe-eau solaire 4 m2 avec ballon et appoint électrique",
                "Chambre froide positive 6 kW au R32",
            ];
            // Froid (annonce du 20/11) : deux fiches de core.tests/fiches-froid (f08 ammoniac pompé, f12 CO2 transcritique),
            // plan avec repères et nomenclature du cœur, puis le bloc « Contrôle frigorifique » (thème clair pour l'image)
            string[] froids =
            [
                "Tunnel de surgélation -35 °C, 120 kW, ammoniac pompé : bouteille BP, pompes de recirculation, deux évaporateurs, dégivrage par gaz chauds avec vidange du liquide et ouverture lente de l'aspiration.",
                "Supermarché au CO2 transcritique booster : étage MT 80 kW (meubles positifs), étage BT 25 kW (meubles négatifs), gas cooler, vanne HP, réservoir flash avec vanne flash gas, compression parallèle, récupération de chaleur sur l'eau chaude.",
            ];
            for (int k = 0; k < froids.Length && "froid".StartsWith(prefixe.Length > 5 ? prefixe[..5] : prefixe); k++)
            {
                try
                {
                    var (s, _) = PidGen.SchemaGenerator.generer(froids[k]);
                    await Enregistrer(PidDraw.Vue(PidDraw.Plan(s, PidCalc.SchemaCalc.compute(s), Cartouche.Standard, format: "A3", designWidth: 1150, hauteur: 800)), hote, Path.Combine(dossier, $"froid-plan{k + 1}.png"), journal);
                    await Enregistrer(new Border { Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White), Padding = new Thickness(12), Width = 760,
                                                   RequestedTheme = ElementTheme.Light, Child = PidView.ControleHydro(s) },
                                      hote, Path.Combine(dossier, $"froid-controle{k + 1}.png"), journal);
                    var v = Virex.Core.Froid.VerificateurFroid.verifier(s);
                    journal.Add($"froid {k + 1} : {s.kind.rawValue()}, {s.items.Count} organes, {s.pipes.Count} tuyaux, rôles {string.Join("/", s.pipes.Select(p => p.role.rawValue).Distinct())}, "
                              + $"constats {v.Count} (erreurs {v.Count(c => c.Niveau == Virex.Core.Froid.Niveau.ErreurCertaine)}, impossibles {v.Count(c => c.Niveau == Virex.Core.Froid.Niveau.ControleImpossible)}), "
                              + $"repères posés {s.items.Count(i => i.repereX != null)}, nomenclature {Reperes.nomenclature(s).Count}");
                }
                catch (Exception e) { journal.Add($"PLANTAGE froid {k + 1} : {e.Message}"); }
            }

            for (int k = 0; k < textes.Length && "pid".StartsWith(prefixe.Length > 3 ? prefixe[..3] : prefixe); k++)
            {
                try
                {
                    var (s, _) = PidGen.SchemaGenerator.generer(textes[k]);
                    await Enregistrer(PidDraw.View(s, PidCalc.SchemaCalc.compute(s)), hote, Path.Combine(dossier, $"pid-schema{k + 1}.png"), journal);
                    // Éditeur de schéma : construit sur le schéma, premier organe sélectionné par défaut
                    await Enregistrer(new Border { Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White), Padding = new Thickness(12), Width = 1000, Child = new PidEditeur(s, () => { }) },
                                      hote, Path.Combine(dossier, $"pid-editeur{k + 1}.png"), journal);
                    // Bloc « Contrôle hydraulique » (vérificateur du cœur) tel qu'affiché sous le plan
                    await Enregistrer(new Border { Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White), Padding = new Thickness(12), Width = 760, Child = PidView.ControleHydro(s) },
                                      hote, Path.Combine(dossier, $"pid-controle{k + 1}.png"), journal);
                    // Plan avec un cartouche personnalisé : écran (PNG), plan PDF A3 et export AutoCAD
                    var perso = new Cartouche { Nom = "Essai", Titre = "PLAN D'EXÉCUTION - ESSAI", Cases = Cartouche.CasesStandard("Rédacteur d'essai") };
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
                    string titre = "Câblage électrique - " + s.name;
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
                bool ia = !sansIA && PlanPapier.Disponible;
                journal.Add(sansIA ? "lecture sans IA" : ia ? "IA de Virex : installée" : "IA de Virex : absente (" + PlanPapier.Absente + ")");
                for (int k = 0; k < CablageView.exemples.Length && (ia || sansIA); k++)
                {
                    try
                    {
                        var (s, _) = PidGen.SchemaGenerator.generer(CablageView.exemples[k]);
                        var attendu = Cablage.depuisSchema(s);
                        string pdf = Path.Combine(dossier, $"elec-ia-plan{k + 1}.pdf");
                        NotePdf.WritePlan(pdf, s.name, PidDraw.Plan(s, PidCalc.SchemaCalc.compute(s), Cartouche.Standard, format: "A3", designWidth: 1150, hauteur: 800));
                        string Detail(CablageInstallation i) => string.Join(", ", i.appareils.GroupBy(a => a.type).Select(g => $"{g.Count()} {g.Key}"));
                        journal.Add($"plan {k + 1} « {CablageView.exemples[k]} » - attendu ({attendu.appareils.Count}) : {Detail(attendu)}");
                        var chrono = System.Diagnostics.Stopwatch.StartNew();
                        {
                            var etiquettes = PlanTexte.Etiquettes(pdf);
                            var lu = Cablage.depuisReperes(etiquettes);
                            var c = Cablage.comparer(attendu, lu);
                            journal.Add($"  lecture des repères du PDF (sans IA) {chrono.Elapsed.TotalMilliseconds:0} ms : trouvés {c.trouves}, manqués {c.manques}, en trop {c.enTrop} - {Detail(lu)} - {etiquettes.Count} étiquettes - reconnus : {string.Join(" | ", lu.appareils.Select(a => a.repere))}");
                        }
                        if (sansIA) continue;
                        chrono.Restart();
                        try
                        {
                            var ancienne = await PlanPapier.Lire(pdf);
                            var lu = Cablage.depuisSchema(PidGen.SchemaGenerator.generer(ancienne.Description).Item1);
                            var c = Cablage.comparer(attendu, lu);
                            journal.Add($"  ancienne lecture (description) {chrono.Elapsed.TotalSeconds:0} s : trouvés {c.trouves}, manqués {c.manques}, en trop {c.enTrop} - {Detail(lu)} - « {ancienne.Description} »");
                        }
                        catch (Exception e) { journal.Add($"  ancienne lecture : échec - {e.Message}"); }
                        chrono.Restart();
                        try
                        {
                            var (lu, verif) = await PlanPapier.LireAppareils(pdf);
                            var c = Cablage.comparer(attendu, lu);
                            journal.Add($"  nouvelle lecture (liste d'appareils) {chrono.Elapsed.TotalSeconds:0} s : trouvés {c.trouves}, manqués {c.manques}, en trop {c.enTrop} - {Detail(lu)} - à vérifier : {string.Join(" ; ", verif)}");
                        }
                        catch (Exception e) { journal.Add($"  nouvelle lecture : échec - {e.Message}"); }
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
                    await Enregistrer(PidDraw.Vue(CablageDraw.Sketch("Câblage électrique - " + inst.name, Cablage.compute(inst))), hote, Path.Combine(dossier, "elec-cablage-main.png"), journal);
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

    /// Logo d'essai pour les plans : la plus grande image PNG de l'icône de l'appli. Nul si l'icône manque.
    static byte[]? LogoEssai()
    {
        var ico = Path.Combine(AppContext.BaseDirectory, "Assets", "Virex.ico");
        if (!File.Exists(ico)) return null;
        var b = File.ReadAllBytes(ico);
        int n = BitConverter.ToUInt16(b, 4), meilleur = -1, taille = 0;
        for (int k = 0; k < n; k++) { int t = BitConverter.ToInt32(b, 6 + 16 * k + 8); if (t > taille) { taille = t; meilleur = k; } }
        if (meilleur < 0) return null;
        int debut = BitConverter.ToInt32(b, 6 + 16 * meilleur + 12);
        return b[debut..(debut + taille)];
    }

    /// `cible` : partie de la vue à enregistrer (par défaut la vue entière).
    /// `deja` : la vue est déjà affichée (photo suivante d'une page qu'on fait défiler) ; on ne la remet pas.
    static async Task Enregistrer(FrameworkElement vue, Grid hote, string chemin, List<string> journal, FrameworkElement? cible = null, bool deja = false)
    {
        try
        {
            if (!deja) { hote.Children.Clear(); hote.Children.Add(vue); }
            await Task.Delay(cible != null || deja ? 400 : 40);   // laisse la mise en page se faire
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
