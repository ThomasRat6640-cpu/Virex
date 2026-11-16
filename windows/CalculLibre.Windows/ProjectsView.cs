// Projets (affaires) : liste, fiche d'un projet et calculs enregistrés.
using CalculLibre.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CalculLibre.Windows;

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
        page.Children.Add(nouveau);

        if (Store.D.Projects.Count == 0)
        {
            page.Children.Add(Ui.Card(Ui.Text("Aucun projet pour l'instant. Crée-en un, ou enregistre un calcul depuis sa page avec « Enregistrer dans un projet ».", 14, color: Ui.Secondaire)));
            return;
        }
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
        var supprimer = new Button { Content = "Supprimer le projet" };
        supprimer.Click += async (_, _) =>
        {
            string msg = p.Calcs.Count + p.Schemas.Count > 0 ? $"Le projet « {p.Name} », ses {p.Calcs.Count} calcul(s) et ses {p.Schemas.Count} schéma(s) enregistrés seront supprimés. Cette action est définitive."
                                           : $"Le projet « {p.Name} » sera supprimé. Cette action est définitive.";
            if (!await Dialogues.Confirmer(XamlRoot, "Supprimer le projet ?", msg, "Supprimer")) return;
            Store.D.Projects.RemoveAll(x => x.Id == p.Id);
            Store.Save();
            Liste();
        };
        // Copie complète du projet, avec ses calculs et ses schémas (nouvelle affaire semblable)
        var copier = new Button { Content = "Dupliquer le projet" };
        copier.Click += (_, _) =>
        {
            var copie = Store.Copie(p);
            copie.Id = Guid.NewGuid().ToString(); copie.Name += " (copie)"; copie.Created = DateTime.Now;
            foreach (var x in copie.Calcs) x.Id = Guid.NewGuid().ToString();
            foreach (var x in copie.Schemas) x.Id = Guid.NewGuid().ToString();
            Store.D.Projects.Add(copie);
            Store.Save();
            Fiche(copie);
        };
        actions.Children.Add(modifier); actions.Children.Add(copier); actions.Children.Add(supprimer);
        page.Children.Add(actions);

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
            var retirer = new Button { Content = "Supprimer" };
            retirer.Click += async (_, _) =>
            {
                if (!await Dialogues.Confirmer(XamlRoot, "Supprimer ce schéma ?", $"« {sc.Titre} » sera retiré du projet. Cette action est définitive.", "Supprimer")) return;
                p.Schemas.RemoveAll(x => x.Id == sc.Id);
                Store.Save();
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
                var copie = Store.Copie(c);
                copie.Id = Guid.NewGuid().ToString(); copie.Title += " (variante)"; copie.Date = DateTime.Now;
                Store.SaveCalc(copie, p.Id);
                Fiche(p);
            };
            var gauche = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            gauche.Children.Add(ouvrir); gauche.Children.Add(dupliquer);
            Grid.SetColumn(gauche, 1);
            ligne.Children.Add(gauche);
            var retirer = new Button { Content = "Supprimer" };
            retirer.Click += async (_, _) =>
            {
                if (!await Dialogues.Confirmer(XamlRoot, "Supprimer ce calcul ?", $"« {c.Title} » sera retiré du projet. Cette action est définitive.", "Supprimer")) return;
                p.Calcs.RemoveAll(x => x.Id == c.Id);
                Store.Save();
                Fiche(p);
            };
            Grid.SetColumn(retirer, 2);
            ligne.Children.Add(retirer);
            page.Children.Add(Ui.Card(ligne, 12));
        }
    }
}
