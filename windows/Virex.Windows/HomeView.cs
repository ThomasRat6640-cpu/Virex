// Accueil et liste des calculateurs d'une catégorie.
using Virex.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Virex.Windows;

/// Accueil : mini IA, calculs récents, puis les catégories du cœur regroupées par pôle.
sealed class HomeView : UserControl
{
    readonly MainWindow fenetre;
    readonly StackPanel propositions = new() { Spacing = 6 };

    public HomeView(MainWindow fenetre)
    {
        this.fenetre = fenetre;
        var page = new StackPanel { Spacing = 8, Padding = new Thickness(32, 28, 32, 32), MaxWidth = 1100, HorizontalAlignment = HorizontalAlignment.Left };
        var profil = Store.D.Profile;
        var entete = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
        var logo = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "virex-logo.png");
        if (File.Exists(logo)) entete.Children.Add(new Image { Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(logo)), Width = 64, Height = 64 });
        var titres = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        titres.Children.Add(Ui.Text(profil.FirstName.Length > 0 ? $"Bonjour {profil.FirstName}" : "Virex", 32, bold: true));
        titres.Children.Add(Ui.Text("La première IA de dimensionnement énergétique et fluidique 100 % coupée d'internet", 15, bold: true, color: Ui.Res("VirexCuivre")));
        entete.Children.Add(titres);
        page.Children.Add(entete);
        page.Children.Add(Ui.Text($"{Catalog.all.Count} calculs pour les professionnels de l'énergie, avec leur justification. Dis ce que tu veux faire, ou choisis une catégorie.", 15, color: Ui.Secondaire));

        // Mini IA : une demande en français → des actions proposées
        var demande = new TextBox { PlaceholderText = "Que veux-tu faire ? Exemple : dimensionner une chambre froide", FontSize = 16, Margin = new Thickness(0, 12, 0, 0), MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Stretch };
        demande.TextChanged += (_, _) => Proposer(demande.Text);
        demande.KeyDown += (_, e) =>
        {
            if (e.Key != global::Windows.System.VirtualKey.Enter) return;
            var premiere = MiniIA.Suggestions(demande.Text).FirstOrDefault();
            if (premiere != null) fenetre.Agir(premiere);
            else _ = DemanderIA(demande.Text);
        };
        var maj = new StackPanel();
        page.Children.Add(maj);
        Loaded += async (_, _) =>
        {
            if (!Store.Persistant) return;
            var n = await Maj.Chercher();
            if (n != null) maj.Children.Add(Maj.Bandeau(n, fenetre));
        };
        page.Children.Add(demande);
        page.Children.Add(propositions);
        var liens = new StackPanel { Spacing = 0 };
        foreach (var ex in MiniIA.Exemples)
        {
            var lien = new HyperlinkButton { Content = ex, Padding = new Thickness(0, 2, 0, 2), FontSize = 13 };
            lien.Click += (_, _) => { demande.Text = ex; demande.Focus(FocusState.Programmatic); };
            liens.Children.Add(lien);
        }
        page.Children.Add(liens);

        if (!profil.IsComplete)
        {
            var info = new InfoBar { IsOpen = true, IsClosable = false, Severity = InfoBarSeverity.Informational, Title = "Complète ton profil",
                                     Message = "Ton nom (et ton entreprise si tu en as une) figureront en en-tête des notes de calcul PDF.", Margin = new Thickness(0, 10, 0, 0), MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left };
            var aller = new Button { Content = "Ouvrir mon profil" };
            aller.Click += (_, _) => fenetre.MontrerProfil();
            info.ActionButton = aller;
            page.Children.Add(info);
        }

        // Favoris
        var favoris = Store.D.Favoris.Select(Catalog.calculator).Where(c => c != null).ToList();
        if (favoris.Count > 0)
        {
            var t = Ui.Text("★ Favoris", 18, bold: true);
            t.Margin = new Thickness(0, 18, 0, 4);
            page.Children.Add(t);
            var grille = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 250, ItemHeight = 56 };
            foreach (var c in favoris)
            {
                var nom = Ui.Text($"{Ui.Emoji(c!.category)}  {c.title}", 13, bold: true);
                nom.IsTextSelectionEnabled = false;
                nom.TextWrapping = TextWrapping.NoWrap;
                nom.TextTrimming = TextTrimming.CharacterEllipsis;
                var b = new Button { Content = nom, Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(12, 6, 12, 6), HorizontalAlignment = HorizontalAlignment.Stretch,
                                     VerticalAlignment = VerticalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
                b.Click += (_, _) => fenetre.MontrerCalculateur(c);
                grille.Children.Add(b);
            }
            page.Children.Add(grille);
        }

        // Calculs récents
        var recents = Store.D.Recents.Select(Catalog.calculator).Where(c => c != null).Take(6).ToList();
        if (recents.Count > 0)
        {
            var t = Ui.Text("Récents", 18, bold: true);
            t.Margin = new Thickness(0, 18, 0, 4);
            page.Children.Add(t);
            var grille = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 250, ItemHeight = 56 };
            foreach (var c in recents)
            {
                var nom = Ui.Text($"{Ui.Emoji(c!.category)}  {c.title}", 13, bold: true);
                nom.IsTextSelectionEnabled = false;
                nom.TextWrapping = TextWrapping.NoWrap;
                nom.TextTrimming = TextTrimming.CharacterEllipsis;
                var b = new Button { Content = nom, Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(12, 6, 12, 6), HorizontalAlignment = HorizontalAlignment.Stretch,
                                     VerticalAlignment = VerticalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
                b.Click += (_, _) => fenetre.MontrerCalculateur(c);
                grille.Children.Add(b);
            }
            page.Children.Add(grille);
        }

        foreach (var pole in Cat.all.Select(c => c.pole).Distinct())
        {
            var titre = Ui.Text(pole, 18, bold: true);
            titre.Margin = new Thickness(0, 20, 0, 4);
            page.Children.Add(titre);
            var grille = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 250, ItemHeight = 84 };
            foreach (var cat in Cat.all.Where(c => c.pole == pole))
            {
                var texte = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
                texte.Children.Add(Ui.Text(cat.name, 14, bold: true));
                int n = Catalog.inCategory(cat).Count;
                texte.Children.Add(Ui.Text(n > 1 ? $"{n} calculs" : $"{n} calcul", 12, color: Ui.Secondaire));
                var ligne = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
                ligne.Children.Add(new TextBlock { Text = Ui.Emoji(cat), FontSize = 26, VerticalAlignment = VerticalAlignment.Center });
                ligne.Children.Add(texte);
                var bouton = new Button
                {
                    Content = ligne,
                    Margin = new Thickness(0, 0, 8, 8),
                    Padding = new Thickness(14, 8, 14, 8),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                };
                foreach (var t in texte.Children.OfType<TextBlock>()) t.IsTextSelectionEnabled = false;
                bouton.Click += (_, _) => fenetre.MontrerCategorie(cat);
                grille.Children.Add(bouton);
            }
            page.Children.Add(grille);
        }

        var credits = Ui.Text(Credits.line, 12, color: Ui.Secondaire);
        credits.Margin = new Thickness(0, 24, 0, 0);
        page.Children.Add(credits);
        Content = new ScrollViewer { Content = page };
    }

    /// Les mots-clés n'ont rien trouvé : l'IA de Virex répond en quelques phrases et propose les calculateurs utiles (sans internet).
    async Task DemanderIA(string question)
    {
        if (!PlanPapier.Disponible || question.Trim().Length < 3) return;
        propositions.Children.Clear();
        var attente = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        attente.Children.Add(new ProgressRing { IsActive = true, Width = 20, Height = 20 });
        attente.Children.Add(Ui.Text("L'IA réfléchit… (quelques secondes, un peu plus la première fois)", 13, color: Ui.Secondaire));
        propositions.Children.Add(attente);
        try
        {
            var r = await Task.Run(() => Ia.assistant(question));
            propositions.Children.Clear();
            if (r.texte.Length > 0)
            {
                var bloc = new StackPanel { Spacing = 4 };
                bloc.Children.Add(Ui.Text("Réponse de l'IA de Virex", 13, bold: true, color: Ui.Res("VirexCuivre")));
                bloc.Children.Add(Ui.Text(r.texte, 14));
                bloc.Children.Add(Ui.Text("Faite sur ce PC, sans internet. Une IA peut se tromper : le résultat qui compte est celui du calculateur.", 12, color: Ui.Secondaire));
                propositions.Children.Add(Ui.Card(bloc, 12));
            }
            var actions = r.calculateurs.Select(id => Catalog.calculator(id)).Where(c => c != null)
                .Select(c => new Suggestion(c!.title, c.summary, Ui.Emoji(c.category), ActionIA.ouvrir, c.id)).ToList();
            if (r.schema.Length > 3) actions.Insert(0, new Suggestion("Dessiner le P&ID : " + r.schema, "L'IA compose le schéma, puis l'app calcule les tronçons", "🧩", ActionIA.schema, r.schema));
            foreach (var s in actions)
            {
                var b = new Button { Content = Ui.Text($"{s.Emoji}  {s.Titre}", 14, bold: true), Padding = new Thickness(14, 8, 14, 8), MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
                b.Click += (_, _) => fenetre.Agir(s);
                propositions.Children.Add(b);
            }
        }
        catch (Exception e) { propositions.Children.Clear(); propositions.Children.Add(Ui.Info(false, "L'IA n'a pas pu répondre", e.Message)); }
    }

    void Proposer(string texte)
    {
        propositions.Children.Clear();
        foreach (var s in MiniIA.Suggestions(texte))
        {
            var bloc = new StackPanel { Spacing = 2 };
            var t1 = Ui.Text($"{s.Emoji}  {s.Titre}", 14, bold: true);
            var t2 = Ui.Text(s.Detail, 12, color: Ui.Secondaire);
            t1.IsTextSelectionEnabled = t2.IsTextSelectionEnabled = false;
            bloc.Children.Add(t1); bloc.Children.Add(t2);
            var b = new Button { Content = bloc, Padding = new Thickness(14, 8, 14, 8), MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
            b.Click += (_, _) => fenetre.Agir(s);
            propositions.Children.Add(b);
        }
    }
}

/// Liste des calculateurs d'une catégorie.
sealed class CategoryView : UserControl
{
    public CategoryView(Category cat, Action<Calculator> ouvrir)
    {
        var page = new StackPanel { Spacing = 8, Padding = new Thickness(32, 28, 32, 32), MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left };
        page.Children.Add(Ui.Text($"{Ui.Emoji(cat)}  {cat.name}", 28, bold: true));
        var pole = Ui.Text(cat.pole, 14, color: Ui.Secondaire);
        pole.Margin = new Thickness(0, 0, 0, 12);
        page.Children.Add(pole);

        foreach (var calc in Catalog.inCategory(cat))
        {
            var texte = new StackPanel { Spacing = 3 };
            var titre = Ui.Text(calc.title, 15, bold: true);
            var resume = Ui.Text(calc.summary, 13, color: Ui.Secondaire);
            titre.IsTextSelectionEnabled = false;
            resume.IsTextSelectionEnabled = false;
            texte.Children.Add(titre);
            texte.Children.Add(resume);
            var bouton = new Button
            {
                Content = texte,
                Padding = new Thickness(16, 12, 16, 12),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
            };
            bouton.Click += (_, _) => ouvrir(calc);
            page.Children.Add(bouton);
        }
        Content = new ScrollViewer { Content = page };
    }
}
