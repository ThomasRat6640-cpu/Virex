using CalculLibre.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace CalculLibre.Windows;

public sealed partial class MainWindow : Window
{
    /// Proposition de la barre de recherche (le texte affiché est le titre du calculateur).
    sealed record Trouve(Calculator calc)
    {
        public override string ToString() => calc.title;
    }

    readonly NavigationViewItem accueil, schemas, electriques, projets, profil;
    readonly Dictionary<string, NavigationViewItem> itemsCategorie = new();
    /// Page vers laquelle revient la flèche « retour » depuis un calcul.
    Action? retour;
    bool silencieux;

    public MainWindow()
    {
        InitializeComponent();
        SystemBackdrop = new MicaBackdrop();
        AppWindow.Resize(new global::Windows.Graphics.SizeInt32(1320, 860));

        // Menu : accueil, schémas, projets, puis les catégories du cœur regroupées par pôle (même ordre que l'app Mac).
        accueil = new NavigationViewItem { Content = "Accueil", Icon = new SymbolIcon(Symbol.Home) };
        schemas = new NavigationViewItem { Content = "Schémas P&ID", Icon = new SymbolIcon(Symbol.Edit) };
        electriques = new NavigationViewItem { Content = "Schémas électriques", Icon = new FontIcon { Glyph = "⚡", FontFamily = new FontFamily("Segoe UI Emoji") } };
        projets = new NavigationViewItem { Content = "Projets", Icon = new SymbolIcon(Symbol.Folder) };
        profil = new NavigationViewItem { Content = "Mon profil", Icon = new SymbolIcon(Symbol.Contact) };
        Nav.MenuItems.Add(accueil);
        Nav.MenuItems.Add(schemas);
        Nav.MenuItems.Add(electriques);
        Nav.MenuItems.Add(projets);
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
        Nav.FooterMenuItems.Add(profil);

        Nav.SelectionChanged += (_, e) =>
        {
            if (silencieux) return;
            var item = e.SelectedItem as NavigationViewItem;
            if (item?.Tag is Category cat) MontrerCategorie(cat);
            else if (item == schemas) MontrerSchemas();
            else if (item == electriques) MontrerSchemasElectriques();
            else if (item == projets) MontrerProjets();
            else if (item == profil) MontrerProfil();
            else MontrerAccueil();
        };
        Nav.BackRequested += (_, _) => { if (retour != null) retour(); else MontrerAccueil(); };

        Recherche.TextChanged += (box, e) =>
        {
            if (e.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
            box.ItemsSource = Chercher(box.Text).Select(c => new Trouve(c)).ToList();
        };
        Recherche.SuggestionChosen += (_, e) => { if (e.SelectedItem is Trouve s) MontrerCalculateur(s.calc); };
        Recherche.QuerySubmitted += (box, e) =>
        {
            if (e.ChosenSuggestion is Trouve s) { MontrerCalculateur(s.calc); return; }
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

    void Afficher(UIElement vue, NavigationViewItem item, Action? retourVers = null)
    {
        silencieux = true;
        Nav.SelectedItem = item;
        silencieux = false;
        Contenu.Children.Clear();
        Contenu.Children.Add(vue);
        retour = retourVers;
        Nav.IsBackEnabled = retourVers != null;
    }

    internal void MontrerAccueil() => Afficher(new HomeView(this), accueil);
    internal void MontrerCategorie(Category cat) => Afficher(new CategoryView(cat, c => MontrerCalculateur(c)), itemsCategorie[cat.id]);
    /// Page des schémas ; depuis un projet, avec le schéma enregistré.
    internal void MontrerSchemas(string? description = null, Project? projet = null, SavedSchema? enregistre = null)
        => Afficher(new PidView(this, description, projet, enregistre), projet != null ? projets : schemas, projet != null ? () => MontrerProjets(projet) : null);
    /// Page des schémas électriques : unifilaire d'un tableau, ou câblage d'une chaufferie.
    internal void MontrerSchemasElectriques(string? description = null, bool cablage = false, bool tableau = false)
        => Afficher(tableau ? new TableauReelView(this) : cablage ? new CablageView(this, description) : new ElecView(this, description), electriques);
    internal void MontrerProjets(Project? ouvert = null, string? creer = null) => Afficher(new ProjectsView(this, ouvert, creer), projets);
    internal void MontrerProfil() => Afficher(new ProfilView(this), profil);

    /// Ouvre un calculateur ; depuis un projet, avec les valeurs du calcul enregistré.
    internal void MontrerCalculateur(Calculator calc, Project? projet = null, SavedCalc? enregistre = null)
    {
        Action vers = projet != null ? () => MontrerProjets(projet) : () => MontrerCategorie(calc.category);
        Afficher(new CalculatorView(calc, this, projet, enregistre), projet != null ? projets : itemsCategorie[calc.category.id], vers);
    }

    /// Exécute une proposition de la mini IA.
    internal void Agir(Suggestion s)
    {
        switch (s.Action)
        {
            case ActionIA.ouvrir: if (Catalog.calculator(s.Arg) is { } c) MontrerCalculateur(c); break;
            case ActionIA.categorie: if (Cat.all.FirstOrDefault(x => x.id == s.Arg) is { } cat) MontrerCategorie(cat); break;
            case ActionIA.nouveauProjet: MontrerProjets(creer: s.Arg); break;
            case ActionIA.profil: MontrerProfil(); break;
            case ActionIA.schema: MontrerSchemas(s.Arg); break;
            case ActionIA.schemas: MontrerSchemas(); break;
        }
    }
}
