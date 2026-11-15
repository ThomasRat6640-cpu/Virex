// Accueil et liste des calculateurs d'une catégorie.
using CalculLibre.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CalculLibre.Windows;

/// Accueil : les catégories du cœur, regroupées par pôle.
sealed class HomeView : UserControl
{
    public HomeView(Action<Category> ouvrir)
    {
        var page = new StackPanel { Spacing = 8, Padding = new Thickness(32, 28, 32, 32), MaxWidth = 1100, HorizontalAlignment = HorizontalAlignment.Left };
        page.Children.Add(Ui.Text("CalculLibre", 32, bold: true));
        page.Children.Add(Ui.Text($"{Catalog.all.Count} calculs techniques du bâtiment, avec leur justification. Choisis une catégorie ou utilise la recherche.", 15, color: Ui.Secondaire));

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
                bouton.Click += (_, _) => ouvrir(cat);
                grille.Children.Add(bouton);
            }
            page.Children.Add(grille);
        }

        var credits = Ui.Text(Credits.line, 12, color: Ui.Secondaire);
        credits.Margin = new Thickness(0, 24, 0, 0);
        page.Children.Add(credits);
        Content = new ScrollViewer { Content = page };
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
