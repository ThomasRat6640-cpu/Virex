using CalculLibre.Core;
using Microsoft.UI.Xaml;

namespace CalculLibre.Windows;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        // Les calculateurs, leurs champs et leurs résultats viennent du cœur commun (identiques à l'app Mac).
        Titre.Text = $"CalculLibre — {Catalog.all.Count} calculateurs";
        Liste.ItemsSource = Catalog.all.Select(c => $"{c.category.name} · {c.title}").ToList();
    }
}
