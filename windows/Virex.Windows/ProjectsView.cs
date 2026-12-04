// Projets (affaires) : liste, fiche d'un projet et calculs enregistrés.
using Virex.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Virex.Windows;

sealed class ProjectsView : UserControl
{
    readonly MainWindow fenetre;
    readonly StackPanel page = new() { Spacing = 10, Padding = new Thickness(32, 28, 32, 32), MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left };

    /// `ouvert` : projet à montrer directement ; `creer` : ouvre tout de suite la création (genre conseillé).
    public ProjectsView(MainWindow fenetre, Project? ouvert = null, string? creer = null)
    {
        this.fenetre = fenetre;
        Content = new ScrollViewer { Content = page };
        if (ouvert != null) Fiche(ouvert); else Liste();
        if (creer != null) Loaded += async (_, _) => await Nouveau(creer);
    }

    async Task Nouveau(string genre)
    {
        var p = await Dialogues.Projet(XamlRoot, null, genre);
        if (p != null) Fiche(p);
    }

    void Liste()
    {
        page.Children.Clear();
        page.Children.Add(Ui.Text("Projets", 28, bold: true));
        page.Children.Add(Ui.Text("Un projet regroupe les calculs d'une affaire : client, site, responsable. Un calcul enregistré se rouvre avec ses valeurs.", 14, color: Ui.Secondaire));
        var nouveau = new Button { Content = "Nouveau projet", Style = (Style)Application.Current.Resources["AccentButtonStyle"], Margin = new Thickness(0, 6, 0, 8) };
        nouveau.Click += async (_, _) => await Nouveau("");
        // Échange avec Virex Mac (L03) : une affaire exportée sur l'autre app, notes émises comprises
        var importer = new Button { Content = "Importer une affaire…", Margin = new Thickness(0, 6, 0, 8) };
        var retourImport = new StackPanel();
        importer.Click += async (_, _) =>
        {
            var chemin = await Fichiers.Choisir(fenetre, [".json"]);
            if (chemin == null) return;
            retourImport.Children.Clear();
            string texte;
            try { texte = await File.ReadAllTextAsync(chemin); }
            catch (Exception e) { retourImport.Children.Add(Ui.Info(false, "Import impossible", e.Message)); return; }
            var (projet, erreur) = Store.ImporterAffaire(texte);
            if (projet == null) { retourImport.Children.Add(Ui.Info(false, "Import refusé", erreur ?? "")); return; }
            Fiche(projet);
        };
        var boutons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        boutons.Children.Add(nouveau); boutons.Children.Add(importer);
        page.Children.Add(boutons);
        page.Children.Add(retourImport);

        if (Store.D.Projects.Count == 0)
            page.Children.Add(Ui.Card(Ui.Text("Aucun projet pour l'instant. Crée-en un, ou enregistre un calcul depuis sa page avec « Enregistrer dans un projet ».", 14, color: Ui.Secondaire)));
        foreach (var p in Store.D.Projects.OrderByDescending(x => x.Created))
        {
            var texte = new StackPanel { Spacing = 3 };
            var t1 = Ui.Text($"{p.KindEmoji}  {p.Name}", 15, bold: true);
            string detail = string.Join("  ·  ", new[] { p.KindLabel, p.ClientLine, p.Calcs.Count == 1 ? "1 calcul" : $"{p.Calcs.Count} calculs", p.Schemas.Count == 1 ? "1 schéma" : $"{p.Schemas.Count} schémas" }.Where(s => s.Length > 0));
            var t2 = Ui.Text(detail, 13, color: Ui.Secondaire);
            t1.IsTextSelectionEnabled = t2.IsTextSelectionEnabled = false;
            texte.Children.Add(t1); texte.Children.Add(t2);
            var b = new Button { Content = texte, Padding = new Thickness(16, 12, 16, 12), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
            b.Click += (_, _) => Fiche(p);
            page.Children.Add(b);
        }
        Corbeille();
    }

    /// Projets retirés (V-20) : Restaurer tel quel, ou Supprimer définitivement après une confirmation qui donne le nom et les pièces.
    void Corbeille()
    {
        if (Store.D.Corbeille.Count == 0 && Store.D.CorbeillePlans.Count == 0 && Store.D.CorbeilleCalculs.Count == 0) return;
        page.Children.Add(Ui.Text($"Corbeille ({Store.D.Corbeille.Count + Store.D.CorbeillePlans.Count + Store.D.CorbeilleCalculs.Count})", 18, bold: true));
        CorbeilleCalculs();
        CorbeillePlans();
        foreach (var r in Store.D.Corbeille.OrderByDescending(x => x.RetireLe))
        {
            var ligne = new Grid { ColumnSpacing = 8 };
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var texte = new StackPanel { Spacing = 2 };
            texte.Children.Add(Ui.Text($"{r.Projet.KindEmoji}  {r.Projet.Name}", 15, bold: true));
            texte.Children.Add(Ui.Text($"{r.Projet.Calcs.Count} calcul(s) · {r.Projet.Schemas.Count} schéma(s) · retiré le {r.RetireLe:dd/MM/yyyy HH:mm}", 13, color: Ui.Secondaire));
            var restaurer = new Button { Content = "Restaurer", VerticalAlignment = VerticalAlignment.Center };
            var id = r.Projet.Id;
            restaurer.Click += (_, _) => { Store.Restaurer(id); Liste(); };
            var effacer = new Button { Content = "Supprimer définitivement…", VerticalAlignment = VerticalAlignment.Center };
            effacer.Click += async (_, _) =>
            {
                if (!await Dialogues.Confirmer(XamlRoot, "Supprimer définitivement ?", Store.ResumeSuppression(id) ?? "", "Supprimer définitivement")) return;   // Annuler : il reste dans la corbeille
                Store.SupprimerDefinitivement(id);
                Liste();
            };
            Grid.SetColumn(restaurer, 1); Grid.SetColumn(effacer, 2);
            ligne.Children.Add(texte); ligne.Children.Add(restaurer); ligne.Children.Add(effacer);
            page.Children.Add(Ui.Card(ligne));
        }
    }

    /// Calculs retirés (issue 78) : Restaurer dans leur projet (historique d'émissions compris), ou Supprimer définitivement après
    /// une confirmation qui dit que les notes émises restent.
    void CorbeilleCalculs()
    {
        foreach (var r in Store.D.CorbeilleCalculs.OrderByDescending(x => x.RetireLe))
        {
            var ligne = new Grid { ColumnSpacing = 8 };
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var texte = new StackPanel { Spacing = 2 };
            texte.Children.Add(Ui.Text($"Calcul · {r.Calcul.Title}", 15, bold: true));
            int n = r.Calcul.Emissions?.Count ?? 0;
            texte.Children.Add(Ui.Text($"Projet « {Store.ProjetDuCalculRetire(r)} » · indice {r.Calcul.Indice}{(n == 0 ? "" : $" · {n} note(s) émise(s)")} · retiré le {r.RetireLe:dd/MM/yyyy HH:mm}", 13, color: Ui.Secondaire));
            var messages = new StackPanel();
            texte.Children.Add(messages);
            var id = r.Calcul.Id;
            var restaurer = new Button { Content = "Restaurer", VerticalAlignment = VerticalAlignment.Center };
            restaurer.Click += (_, _) =>
            {
                if (Store.RestaurerCalcul(id) is { } pourquoi) { messages.Children.Clear(); messages.Children.Add(Ui.Info(false, "Restauration impossible", pourquoi)); }
                else Liste();
            };
            var effacer = new Button { Content = "Supprimer définitivement…", VerticalAlignment = VerticalAlignment.Center };
            effacer.Click += async (_, _) =>
            {
                if (!await Dialogues.Confirmer(XamlRoot, "Supprimer définitivement ce calcul ?", Store.ResumeSuppressionCalcul(id) ?? "", "Supprimer définitivement")) return;   // Annuler : il reste dans la corbeille
                Store.SupprimerCalculDefinitivement(id);
                Liste();
            };
            Grid.SetColumn(restaurer, 1); Grid.SetColumn(effacer, 2);
            ligne.Children.Add(texte); ligne.Children.Add(restaurer); ligne.Children.Add(effacer);
            page.Children.Add(Ui.Card(ligne));
        }
    }

    /// Plans retirés (issue 69) : Restaurer dans leur projet, ou Supprimer définitivement après une confirmation qui donne leur nom.
    void CorbeillePlans()
    {
        foreach (var r in Store.D.CorbeillePlans.OrderByDescending(x => x.RetireLe))
        {
            var ligne = new Grid { ColumnSpacing = 8 };
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var texte = new StackPanel { Spacing = 2 };
            texte.Children.Add(Ui.Text($"Plan · {r.Plan.Titre}", 15, bold: true));
            var projet = Store.Project(r.ProjetId)?.Name ?? Store.D.Corbeille.FirstOrDefault(x => x.Projet.Id == r.ProjetId)?.Projet.Name ?? "projet supprimé";
            texte.Children.Add(Ui.Text($"Projet « {projet} » · retiré le {r.RetireLe:dd/MM/yyyy HH:mm}", 13, color: Ui.Secondaire));
            var messages = new StackPanel();
            texte.Children.Add(messages);
            var id = r.Plan.Id;
            var restaurer = new Button { Content = "Restaurer", VerticalAlignment = VerticalAlignment.Center };
            restaurer.Click += (_, _) =>
            {
                if (Store.RestaurerPlan(id) is { } pourquoi) { messages.Children.Clear(); messages.Children.Add(Ui.Info(false, "Restauration impossible", pourquoi)); }
                else Liste();
            };
            var effacer = new Button { Content = "Supprimer définitivement…", VerticalAlignment = VerticalAlignment.Center };
            effacer.Click += async (_, _) =>
            {
                if (!await Dialogues.Confirmer(XamlRoot, "Supprimer définitivement ce plan ?", Store.ResumeSuppressionPlan(id) ?? "", "Supprimer définitivement")) return;   // Annuler : il reste dans la corbeille
                Store.SupprimerPlanDefinitivement(id);
                Liste();
            };
            Grid.SetColumn(restaurer, 1); Grid.SetColumn(effacer, 2);
            ligne.Children.Add(texte); ligne.Children.Add(restaurer); ligne.Children.Add(effacer);
            page.Children.Add(Ui.Card(ligne));
        }
    }

    void Fiche(Project p)
    {
        page.Children.Clear();
        var retour = new HyperlinkButton { Content = "← Tous les projets", Padding = new Thickness(0) };
        retour.Click += (_, _) => Liste();
        page.Children.Add(retour);
        page.Children.Add(Ui.Text($"{p.KindEmoji}  {p.Name}", 28, bold: true));

        var infos = new StackPanel { Spacing = 3 };
        void Info(string nom, string valeur) { if (valeur.Length > 0) infos.Children.Add(Ui.Text($"{nom} : {valeur}", 13)); }
        Info("Type", p.KindLabel);
        Info("Client", p.ClientLine);
        Info("Téléphone", p.ContactPhone);
        Info("E-mail", p.ContactEmail);
        Info("Site", p.Site);
        Info("Créé le", p.Created.ToString("dd/MM/yyyy"));
        page.Children.Add(Ui.Card(infos));

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var modifier = new Button { Content = "Modifier le projet" };
        modifier.Click += async (_, _) => { if (await Dialogues.Projet(XamlRoot, p) != null) Fiche(p); };
        var supprimer = new Button { Content = "Mettre à la corbeille" };
        supprimer.Click += (_, _) =>
        {
            Store.MettreALaCorbeille(p.Id);   // rien n'est effacé : restaurable depuis la corbeille, en bas de la liste des projets
            Liste();
        };
        // Copie complète du projet, avec ses calculs et ses schémas (nouvelle affaire semblable)
        var copier = new Button { Content = "Dupliquer le projet" };
        copier.Click += (_, _) =>
        {
            var copie = Store.CopieProjet(p);   // calculs sans historique d'émissions : la copie n'a rien émis
            Store.D.Projects.Add(copie);
            Store.Save();
            Fiche(copie);
        };
        // Un seul PDF pour tout le projet : page de garde, sommaire, puis chaque calcul et chaque schéma
        var messages = new StackPanel { Spacing = 6 };
        var noteProjet = new Button { Content = "Note de projet PDF", Style = (Style)Application.Current.Resources["AccentButtonStyle"] };
        noteProjet.Click += async (_, _) => await NoteProjet(p, messages);
        actions.Children.Add(noteProjet);
        var excel = new Button { Content = "Export Excel" };
        excel.Click += async (_, _) =>
        {
            var chemin = await Fichiers.Enregistrer(fenetre, p.Name + " - calculs", "Classeur Excel", ".xlsx");
            if (chemin == null) return;
            messages.Children.Clear();
            try { ExcelProjet(p).Enregistrer(chemin); messages.Children.Add(Ui.Info(true, "Classeur Excel enregistré", chemin, chemin)); }
            catch (Exception e) { messages.Children.Add(Ui.Info(false, "Export impossible", e.Message)); }
        };
        actions.Children.Add(excel);
        // Fichier d'échange de l'affaire, lisible par Virex Mac (L03) : calculs, indices, notes émises (PDF), plans
        var exporter = new Button { Content = "Exporter l'affaire…" };
        exporter.Click += async (_, _) =>
        {
            messages.Children.Clear();
            var (texte, erreur) = Store.ExporterAffaire(p.Id);
            if (texte == null) { messages.Children.Add(Ui.Info(false, "Export impossible", erreur ?? "")); return; }
            var chemin = await Fichiers.Enregistrer(fenetre, p.Name + ".virex-affaire", "Affaire Virex", ".json");
            if (chemin == null) return;
            try { await File.WriteAllTextAsync(chemin, texte, new System.Text.UTF8Encoding(false)); messages.Children.Add(Ui.Info(true, "Affaire exportée", chemin, chemin)); }
            catch (Exception e) { messages.Children.Add(Ui.Info(false, "Export impossible", e.Message)); }
        };
        actions.Children.Add(exporter);
        actions.Children.Add(modifier); actions.Children.Add(copier); actions.Children.Add(supprimer);
        page.Children.Add(actions);
        page.Children.Add(messages);

        // Schémas P&ID enregistrés
        var titreSchemas = Ui.Text("Schémas enregistrés", 18, bold: true);
        titreSchemas.Margin = new Thickness(0, 14, 0, 0);
        page.Children.Add(titreSchemas);
        if (p.Schemas.Count == 0)
            page.Children.Add(Ui.Card(Ui.Text("Aucun schéma dans ce projet. Dessine un schéma dans « Schémas P&ID », puis clique sur « Enregistrer dans un projet ».", 14, color: Ui.Secondaire)));
        foreach (var sc in p.Schemas.OrderByDescending(x => x.Date))
        {
            var ligne = new Grid { ColumnSpacing = 8 };
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var texte = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            texte.Children.Add(Ui.Text("🧩  " + sc.Titre, 14, bold: true));
            texte.Children.Add(Ui.Text(string.Join("  ·  ", new[] { sc.Texte.Length > 90 ? sc.Texte[..90] + "…" : sc.Texte, sc.Date.ToString("dd/MM/yyyy") }.Where(x => x.Length > 0)), 12, color: Ui.Secondaire));
            ligne.Children.Add(texte);
            var ouvrir = new Button { Content = "Ouvrir" };
            ouvrir.Click += (_, _) => fenetre.MontrerSchemas(projet: p, enregistre: sc);
            var dupliquer = new Button { Content = "Dupliquer" };
            dupliquer.Click += (_, _) =>
            {
                var copie = Store.Copie(sc);
                copie.Id = Guid.NewGuid().ToString(); copie.Titre += " (copie)"; copie.Date = DateTime.Now;
                Store.SaveSchema(copie, p.Id);
                Fiche(p);
            };
            var gauche = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            gauche.Children.Add(ouvrir); gauche.Children.Add(dupliquer);
            Grid.SetColumn(gauche, 1);
            ligne.Children.Add(gauche);
            var retirer = new Button { Content = "Mettre à la corbeille" };
            retirer.Click += (_, _) =>
            {
                Store.MettrePlanALaCorbeille(p.Id, sc.Id);   // rien n'est effacé : restaurable depuis la corbeille, en bas de la liste des projets
                Fiche(p);
            };
            Grid.SetColumn(retirer, 2);
            ligne.Children.Add(retirer);
            page.Children.Add(Ui.Card(ligne, 12));
        }

        var titre = Ui.Text("Calculs enregistrés", 18, bold: true);
        titre.Margin = new Thickness(0, 14, 0, 0);
        page.Children.Add(titre);
        if (p.Calcs.Count == 0)
        {
            page.Children.Add(Ui.Card(Ui.Text("Aucun calcul dans ce projet. Ouvre un calcul, puis clique sur « Enregistrer dans un projet ».", 14, color: Ui.Secondaire)));
            return;
        }
        foreach (var c in p.Calcs.OrderByDescending(x => x.Date))
        {
            var calc = Catalog.calculator(c.CalculatorId);
            var ligne = new Grid { ColumnSpacing = 8 };
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var texte = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            texte.Children.Add(Ui.Text(c.Title, 14, bold: true));
            texte.Children.Add(Ui.Text(string.Join("  ·  ", new[] { calc?.title ?? "calcul inconnu", "indice " + c.Indice, c.Date.ToString("dd/MM/yyyy") }), 12, color: Ui.Secondaire));
            ligne.Children.Add(texte);
            var ouvrir = new Button { Content = "Ouvrir", IsEnabled = calc != null };
            ouvrir.Click += (_, _) => { if (calc != null) fenetre.MontrerCalculateur(calc, p, c); };
            // Variante : même calcul, mêmes valeurs, à modifier sans toucher à l'original
            var dupliquer = new Button { Content = "Dupliquer (variante)" };
            dupliquer.Click += (_, _) =>
            {
                Store.SaveCalc(Store.Variante(c), p.Id);   // sans historique d'émissions : la variante n'a jamais été émise
                Fiche(p);
            };
            // Comparaison avec un autre calcul du même type dans ce projet (variantes)
            var autres = p.Calcs.Where(x => x.Id != c.Id && x.CalculatorId == c.CalculatorId).OrderBy(x => x.Date).ToList();
            var comparer = new Button { Content = "Comparer…", IsEnabled = calc != null && autres.Count > 0 };
            ToolTipService.SetToolTip(comparer, autres.Count > 0 ? "Comparer avec une autre variante de ce calcul" : "Aucune autre variante de ce calcul dans le projet");
            comparer.Click += async (_, _) =>
            {
                if (calc == null) return;
                int? k = autres.Count == 1 ? 0 : await Dialogues.Choisir(XamlRoot, "Comparer avec…", "Autre variante de ce calcul",
                                                                          autres.Select(x => $"{x.Title} (indice {x.Indice}, {x.Date:dd/MM/yyyy})").ToList(), "Comparer");
                if (k is int i) fenetre.MontrerComparaison(calc, p, c, autres[i]);
            };
            var gauche = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            gauche.Children.Add(ouvrir); gauche.Children.Add(dupliquer); gauche.Children.Add(comparer);
            Grid.SetColumn(gauche, 1);
            ligne.Children.Add(gauche);
            var retirer = new Button { Content = "Mettre à la corbeille" };
            retirer.Click += (_, _) =>
            {
                Store.MettreCalculALaCorbeille(p.Id, c.Id);   // rien n'est effacé : restaurable (notes émises comprises) depuis la corbeille
                Fiche(p);
            };
            Grid.SetColumn(retirer, 2);
            ligne.Children.Add(retirer);
            page.Children.Add(Ui.Card(ligne, 12));
        }
    }

    /// Note de projet : schémas puis calculs, du plus ancien au plus récent. Chaque calcul garde son indice et ses observations.
    async Task NoteProjet(Project p, StackPanel messages)
    {
        var ctx = await Dialogues.Note(XamlRoot, p.Name, "A", p.ClientLine, "");
        if (ctx == null) return;
        var chemin = await Fichiers.Enregistrer(fenetre, p.Name + " - note de projet", "Document PDF", ".pdf");
        if (chemin == null) return;
        messages.Children.Clear();
        try
        {
            var (entrees, erreurs) = Entrees(p, ctx);
            foreach (var (titre, msg) in erreurs) messages.Children.Add(Ui.Info(false, titre, msg));
            string detail = string.Join("  ·  ", new[] { p.KindLabel, p.ClientLine, p.Site }.Where(s => s.Length > 0));
            NotePdf.WriteProjet(chemin, p.Name, detail, ctx, Store.Header, entrees);
            messages.Children.Insert(0, Ui.Info(true, "Note de projet enregistrée", chemin, chemin));
        }
        catch (Exception e) { messages.Children.Insert(0, Ui.Info(false, "PDF impossible", e.Message)); }
    }

    /// Pages de la note de projet, prêtes à imprimer (aussi utilisé par --snapshot). `erreurs` : éléments ignorés.
    public static (List<NotePdf.Entree> entrees, List<(string titre, string msg)> erreurs) Entrees(Project p, NoteContext ctx)
    {
        var entrees = new List<NotePdf.Entree>();
        var erreurs = new List<(string, string)>();
        {
            foreach (var sc in p.Schemas.OrderBy(x => x.Date))
            {
                try
                {
                    var s = Pid.fromJson((System.Text.Json.Nodes.JsonObject)System.Text.Json.Nodes.JsonNode.Parse(sc.Json)!);
                    var perso = Store.D.Cartouches.FirstOrDefault(x => x.Id == sc.Cartouche);
                    var modele = perso != null ? perso.VersCoeur() : (sc.Cartouche == "aucun" ? Cartouche.Aucun : Cartouche.Standard);
                    var note = new PidCalc.SchemaNote(s);
                    var rs = note.compute(new Inputs([], []));
                    var ks = rs.keyResults.FirstOrDefault(k => k.highlight) ?? rs.keyResults.FirstOrDefault();
                    entrees.Add(new(sc.Titre.Length > 0 ? sc.Titre : s.name, "Schémas P&ID", note.summary, [], rs,
                                    note.references, note.limits, ctx with { Comment = "" },
                                    PidDraw.Plan(s, PidCalc.SchemaCalc.compute(s), modele, logo: Store.Header.Logo),
                                    Numero: entrees.Count + 1, Reference: Debut(sc.Id), Principal: ks == null ? "" : $"{ks.label} : {ks.value} {ks.unit}".TrimEnd()));
                }
                catch (Exception e)
                {
                    // Pièce gardée (V-09) : sa page dit pourquoi elle ne peut pas être dessinée
                    erreurs.Add(($"Schéma « {sc.Titre} » impossible à dessiner", e.Message));
                    entrees.Add(new(sc.Titre.Length > 0 ? sc.Titre : "Schéma", "Schémas P&ID", "", [], CalcResult.failure("schéma illisible : " + e.Message),
                                    [], [], ctx with { Comment = "" }, Numero: entrees.Count + 1, Reference: Debut(sc.Id), Principal: "impossible : schéma illisible"));
                }
            }
            entrees.AddRange(NotePdf.EntreesCalculs(p, ctx, Store.DossierDonnees, entrees.Count + 1, erreurs));
        }
        return (entrees, erreurs);
    }

    static string Debut(string id) => id.Length >= 8 ? id[..8] : id;

    /// Classeur Excel du projet : une feuille de synthèse, puis une feuille par calcul (saisies, résultats, vérifications, tableaux).
    public static Classeur ExcelProjet(Project p)
    {
        var fr = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
        var x = new Classeur();
        var synthese = x.Ajouter("Projet");
        synthese.Ligne(true, "Projet", p.Name);
        foreach (var (nom, val) in new[] { ("Type", p.KindLabel), ("Client", p.ClientLine), ("Site", p.Site), ("Créé le", p.Created.ToString("dd/MM/yyyy")) })
            if (val.Length > 0) synthese.Ligne(false, nom, val);
        synthese.Vide();
        // Mêmes numéros que le bordereau de la note de projet (les schémas viennent avant) ; aucune pièce sautée (V-09)
        synthese.Ligne(true, "N°", "Titre", "Calcul", "Catégorie", "Indice", "Réf.", "Date", "Résultat principal", "Valeur", "Unité", "Statut", "Dernière émission");
        int n = 0;
        foreach (var pc in Dossier.Pieces(p, Store.DossierDonnees, premier: p.Schemas.Count + 1))
        {
            n++;
            var c = pc.Calcul;
            var k = pc.PrincipalJoint;
            synthese.Ligne(false, $"{pc.Numero}", c.Title, pc.Calculateur?.title ?? c.CalculatorId, pc.Calculateur?.category.name ?? "", pc.IndiceJoint, pc.Reference,
                           c.Date.ToString("dd/MM/yyyy"), k?.Label ?? "", k?.Value ?? "", k?.Unit ?? "", pc.StatutJoint, pc.EtatEmission?.Texte ?? "");

            var f = x.Ajouter($"{pc.Numero} {c.Title}");
            f.Ligne(true, c.Title);
            if (pc.Calculateur is not { } calc || pc.Valeurs is not { } values || pc.Resultat is not { } r)
            {
                f.Ligne(false, "Impossible à émettre avec cette version : " + (pc.Motif ?? ""));
                f.Ligne(false, "Calcul " + c.CalculatorId + " · réf. " + pc.Reference + " · indice " + c.Indice + " · " + c.Date.ToString("dd/MM/yyyy"));
                f.Vide();
                f.Ligne(true, "Valeurs enregistrées");
                foreach (var kv in c.Values.OrderBy(kv => kv.Key)) f.Ligne(false, kv.Key, kv.Value.ToValue().asText);
                continue;
            }
            f.Ligne(false, calc.title + " - " + calc.category.name);
            f.Ligne(false, "Indice " + c.Indice + " · réf. " + pc.Reference + " · " + c.Date.ToString("dd/MM/yyyy"));
            if (pc.EtatEmission is { } em)
                f.Ligne(em.Alerte, "Dernière émission : " + em.Texte + (pc.Archive != null ? $" ; la note émise donne {pc.PrincipalTexte}. Ci-dessous : le calcul d'aujourd'hui." : ""));
            if (c.Comment.Trim().Length > 0) f.Ligne(false, "Observations : " + c.Comment.Trim());
            f.Vide();
            f.Ligne(true, "Saisies");
            f.Ligne(true, "Groupe", "Donnée", "Valeur", "Unité");
            var saisie = new Inputs(values, calc.fields);
            foreach (var champ in calc.fields.Where(champ => calc.isVisible(champ, saisie)))
            {
                if (champ.kind == FieldKind.number) f.Ligne(false, champ.group, champ.label, saisie.num(champ.id).ToString("0.######", fr), champ.unit);
                else f.Ligne(false, champ.group, champ.label, NotePdf.Hypotheses(calc, values).FirstOrDefault(h => h.Libelle == champ.label)?.Valeur ?? "", "");
            }
            f.Vide();
            f.Ligne(true, "Résultats");
            if (r.error != null) f.Ligne(false, r.error);
            foreach (var kr in r.keyResults) f.Ligne(kr.highlight, kr.label, kr.value, kr.unit);
            if (r.checks.Count > 0)
            {
                f.Vide();
                f.Ligne(true, "Vérification", "Calculé", "Limite", "Statut");
                foreach (var ch in r.checks) f.Ligne(false, ch.label, ch.computed, ch.limit, ch.status.label());
            }
            foreach (var t in r.tables)
            {
                f.Vide();
                f.Ligne(true, t.title);
                f.Ligne(true, t.headers.ToArray());
                foreach (var ligne in t.rows) f.Ligne(false, ligne.ToArray());
            }
        }
        if (n == 0) synthese.Ligne(false, "Aucun calcul dans ce projet.");
        return x;
    }
}
