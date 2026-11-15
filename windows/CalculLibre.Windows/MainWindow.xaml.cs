using CalculLibre.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace CalculLibre.Windows;

public sealed partial class MainWindow : Window
{
    /// Proposition de la barre de recherche (le texte affiché est le titre du calculateur).
    sealed record Suggestion(Calculator calc)
    {
        public override string ToString() => calc.title;
    }

    readonly NavigationViewItem accueil;
    readonly Dictionary<string, NavigationViewItem> itemsCategorie = new();
    Category? categorieCourante;
    bool silencieux;

    public MainWindow()
    {
        InitializeComponent();
        SystemBackdrop = new MicaBackdrop();
        AppWindow.Resize(new global::Windows.Graphics.SizeInt32(1320, 860));

        // Menu : accueil, puis les catégories du cœur regroupées par pôle (même ordre que l'app Mac).
        accueil = new NavigationViewItem { Content = "Accueil", Icon = new SymbolIcon(Symbol.Home) };
        Nav.MenuItems.Add(accueil);
        Nav.MenuItems.Add(new NavigationViewItem { Content = "Schémas P&ID", Icon = new SymbolIcon(Symbol.Edit), Tag = "pid" });
        foreach (var pole in Cat.all.Select(c => c.pole).Distinct())
        {
            Nav.MenuItems.Add(new NavigationViewItemHeader { Content = pole });
            foreach (var cat in Cat.all.Where(c => c.pole == pole))
            {
                var item = new NavigationViewItem { Content = cat.name, Icon = Ui.Icone(cat), Tag = cat };
                itemsCategorie[cat.id] = item;
                Nav.MenuItems.Add(item);
            }
        }

        Nav.SelectionChanged += (_, e) =>
        {
            if (silencieux) return;
            if (e.SelectedItem is NavigationViewItem { Tag: Category cat }) MontrerCategorie(cat);
            else if (e.SelectedItem is NavigationViewItem { Tag: "pid" }) { categorieCourante = null; Afficher(new PidView(this), retour: false); }
            else MontrerAccueil();
        };
        Nav.BackRequested += (_, _) =>
        {
            if (categorieCourante != null) MontrerCategorie(categorieCourante); else MontrerAccueil();
        };

        Recherche.TextChanged += (box, e) =>
        {
            if (e.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
            box.ItemsSource = Chercher(box.Text).Select(c => new Suggestion(c)).ToList();
        };
        Recherche.SuggestionChosen += (_, e) => { if (e.SelectedItem is Suggestion s) MontrerCalculateur(s.calc); };
        Recherche.QuerySubmitted += (box, e) =>
        {
            if (e.ChosenSuggestion is Suggestion s) { MontrerCalculateur(s.calc); return; }
            var premier = Chercher(e.QueryText).FirstOrDefault();
            if (premier != null) MontrerCalculateur(premier);
        };

        // Mode contrôle des dessins (ligne de commande) : pas d'interface, on enregistre les schémas puis on ferme.
        if (Snapshot.Demande() is var (dossier, prefixe))
        {
            Contenu.Loaded += async (_, _) => await Snapshot.Run(this, Contenu, dossier, prefixe);
            return;
        }
        Nav.SelectedItem = accueil;
    }

    /// Recherche sans accents ni majuscules : tous les mots doivent se trouver dans le titre, le résumé ou la catégorie.
    static List<Calculator> Chercher(string texte)
    {
        var mots = Assistant.norm(texte).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (mots.Length == 0) return [];
        return Catalog.all
            .Where(c =>
            {
                var cible = Assistant.norm($"{c.title} {c.summary} {c.category.name}");
                return mots.All(m => cible.Contains(m));
            })
            .Take(12).ToList();
    }

    void Afficher(UIElement vue, bool retour)
    {
        Contenu.Children.Clear();
        Contenu.Children.Add(vue);
        Nav.IsBackEnabled = retour;
    }

    void Selectionner(NavigationViewItem item)
    {
        silencieux = true;
        Nav.SelectedItem = item;
        silencieux = false;
    }

    void MontrerAccueil()
    {
        categorieCourante = null;
        Selectionner(accueil);
        Afficher(new HomeView(cat => MontrerCategorie(cat)), retour: false);
    }

    void MontrerCategorie(Category cat)
    {
        categorieCourante = cat;
        Selectionner(itemsCategorie[cat.id]);
        Afficher(new CategoryView(cat, MontrerCalculateur), retour: false);
    }

    void MontrerCalculateur(Calculator calc)
    {
        categorieCourante = calc.category;
        Selectionner(itemsCategorie[calc.category.id]);
        Afficher(new CalculatorView(calc), retour: true);
    }
}
