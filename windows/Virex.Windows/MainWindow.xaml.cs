using Virex.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Virex.Windows;

public sealed partial class MainWindow : Window
{
    /// Proposition de la barre de recherche (le texte affiché est le titre du calculateur).
    sealed record Trouve(Calculator calc)
    {
        public override string ToString() => calc.title;
    }

    readonly NavigationViewItem accueil, schemas, froid, electriques, climat, projets, profil, terrain;
    /// Redessine la page en cours (après un changement d'affichage).
    Action? rafraichir;
    NavigationViewItem? itemCourant;
    readonly Dictionary<string, NavigationViewItem> itemsCategorie = new();
    /// Page vers laquelle revient la flèche « retour » depuis un calcul.
    Action? retour;
    bool silencieux;

    /// Fenêtre ouverte : sert aux sélecteurs de fichiers appelés hors d'une page (export des dessins).
    public static MainWindow? Courante { get; private set; }

    public MainWindow()
    {
        Courante = this;
        InitializeComponent();
        // Bandeau des données (V-01) : visible tant que Store.Alerte n'est pas résolue
        Store.AlerteChangee += () => DispatcherQueue.TryEnqueue(MettreAJourBandeau);
        _ = Store.D;   // lecture des données maintenant, pour afficher le bandeau dès l'ouverture
        MettreAJourBandeau();
        SystemBackdrop = new MicaBackdrop();
        AppWindow.Resize(new global::Windows.Graphics.SizeInt32(1320, 860));
        // Icône de la fenêtre (titre et barre des tâches).
        var icone = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "Virex.ico");
        if (File.Exists(icone)) AppWindow.SetIcon(icone);

        // Menu : accueil, schémas, projets, puis les catégories du cœur regroupées par pôle (même ordre que l'app Mac).
        accueil = new NavigationViewItem { Content = "Accueil", Icon = new SymbolIcon(Symbol.Home) };
        // Trois rubriques de plans : hydraulique (eau chaude, eau glacée), frigo, électricité
        schemas = new NavigationViewItem { Content = "Plans hydrauliques", Icon = new SymbolIcon(Symbol.Edit) };
        froid = new NavigationViewItem { Content = "Plans frigo", Icon = new FontIcon { Glyph = "❄", FontFamily = new FontFamily("Segoe UI Emoji") } };
        electriques = new NavigationViewItem { Content = "Plans électriques", Icon = new FontIcon { Glyph = "⚡", FontFamily = new FontFamily("Segoe UI Emoji") } };
        // Calculateur DJU : sa propre page (adresse, photo), juste après les plans comme sur Mac
        climat = new NavigationViewItem { Content = "Calculateur DJU", Icon = new FontIcon { Glyph = "🌡", FontFamily = new FontFamily("Segoe UI Emoji") } };
        projets = new NavigationViewItem { Content = "Projets", Icon = new SymbolIcon(Symbol.Folder) };
        profil = new NavigationViewItem { Content = "Mon profil", Icon = new SymbolIcon(Symbol.Contact) };
        Nav.MenuItems.Add(accueil);
        Nav.MenuItems.Add(schemas);
        Nav.MenuItems.Add(froid);
        Nav.MenuItems.Add(electriques);
        Nav.MenuItems.Add(climat);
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
        terrain = new NavigationViewItem { Icon = new FontIcon { Glyph = "\uE706" }, SelectsOnInvoked = false };
        Nav.FooterMenuItems.Add(terrain);
        Nav.FooterMenuItems.Add(profil);
        Nav.ItemInvoked += (_, e) =>
        {
            if (e.InvokedItemContainer == terrain) BasculerModeTerrain();
            // Entrée déjà sélectionnée (ex. « Projets » depuis un calcul du projet) : pas de SelectionChanged, on y va quand même
            else if (e.InvokedItemContainer is NavigationViewItem item && item == Nav.SelectedItem) Aller(item);
        };
        LibelleTerrain();
        Ui.AppliquerModeTerrain(Nav);

        Nav.SelectionChanged += (_, e) =>
        {
            if (silencieux) return;
            var item = e.SelectedItem as NavigationViewItem;
            // Le bouton du mode terrain n'est pas une page : il bascule le mode et la page en cours reste affichée.
            if (item == null && itemCourant != null) { silencieux = true; Nav.SelectedItem = itemCourant; silencieux = false; return; }
            if (item == terrain)
            {
                silencieux = true; Nav.SelectedItem = itemCourant; silencieux = false;
                BasculerModeTerrain();
                return;
            }
            Aller(item);
        };
        Nav.BackRequested += (_, _) => { if (retour != null) retour(); else MontrerAccueil(); };

        // Ctrl+F : va dans la recherche, depuis n'importe quelle page
        var chercher = new Microsoft.UI.Xaml.Input.KeyboardAccelerator { Key = global::Windows.System.VirtualKey.F, Modifiers = global::Windows.System.VirtualKeyModifiers.Control };
        chercher.Invoked += (_, e) => { Recherche.Focus(FocusState.Keyboard); e.Handled = true; };
        Nav.KeyboardAccelerators.Add(chercher);
        // Sans ça, l'infobulle « Ctrl+F » s'affiche dès que la souris s'arrête sur n'importe quel endroit de la fenêtre
        Nav.KeyboardAcceleratorPlacementMode = Microsoft.UI.Xaml.Input.KeyboardAcceleratorPlacementMode.Hidden;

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
        itemCourant = item;
        silencieux = false;
        Contenu.Children.Clear();
        Contenu.Children.Add(vue);
        retour = retourVers;
        Nav.IsBackEnabled = retourVers != null;
    }

    /// Bandeau des données : message du magasin, et bouton « Enregistrer la récupération » si une lecture partielle attend.
    void MettreAJourBandeau()
    {
        var alerte = Store.Alerte;
        BandeauDonnees.IsOpen = alerte != null;
        BandeauDonnees.Message = (alerte ?? "") + (Store.ModificationsNonEnregistrees ? " Des modifications faites depuis l'ouverture ne sont pas enregistrées." : "");
        BandeauDonnees.Severity = Store.EcritureBloquee ? InfoBarSeverity.Warning : InfoBarSeverity.Error;
        if (Store.EnRecuperation)
        {
            var bouton = new Button { Content = "Enregistrer la récupération" };   // un bouton neuf à chaque fois (un seul parent)
            ToolTipService.SetToolTip(bouton, "Archive d'abord le fichier d'origine et les éléments illisibles à côté, puis enregistre");
            bouton.Click += (_, _) => { Store.EnregistrerRecuperation(); MettreAJourBandeau(); };
            BandeauDonnees.ActionButton = bouton;
        }
        else BandeauDonnees.ActionButton = null;
    }

    void LibelleTerrain() => terrain.Content = Store.D.ModeTerrain ? "Mode terrain : activé" : "Mode terrain";

    /// Active ou coupe le mode terrain, puis redessine la page en cours avec le nouvel affichage.
    internal void BasculerModeTerrain()
    {
        Store.D.ModeTerrain = !Store.D.ModeTerrain;
        Store.Save();
        Ui.AppliquerModeTerrain(Nav);
        LibelleTerrain();
        rafraichir?.Invoke();
    }

    internal void MontrerAccueil() { rafraichir = MontrerAccueil; Afficher(new HomeView(this), accueil); }
    internal void MontrerCategorie(Category cat) => AfficherPage(() => MontrerCategorie(cat), () => Afficher(new CategoryView(cat, c => MontrerCalculateur(c)), itemsCategorie[cat.id]));
    /// Page des schémas ; depuis un projet, avec le schéma enregistré.
    /// `reprise` : schéma déjà dessiné, remis tel quel quand la page est reconstruite (mode terrain).
    internal void MontrerSchemas(string? description = null, Project? projet = null, SavedSchema? enregistre = null, PidView.EtatPid? reprise = null, bool frigo = false)
    {
        PidView? vue = null;
        AfficherPage(() => MontrerSchemas(description, projet, enregistre, vue?.Etat(), frigo),
                     () => { vue = new PidView(this, description, projet, enregistre, reprise, frigo); Afficher(vue, projet != null ? projets : frigo ? froid : schemas, projet != null ? () => MontrerProjets(projet) : null); });
    }
    internal void MontrerProjets(Project? ouvert = null, string? creer = null) => AfficherPage(() => MontrerProjets(ouvert), () => Afficher(new ProjectsView(this, ouvert, creer), projets));
    internal void MontrerProfil() => AfficherPage(MontrerProfil, () => Afficher(new ProfilView(this), profil));
    /// Calculateur DJU : degrés-jours et température de base d'une maison.
    internal void MontrerClimat() => AfficherPage(MontrerClimat, () => Afficher(new ClimatView(), climat));
    /// Page des schémas électriques : unifilaire d'un tableau, ou câblage d'une chaufferie.
    internal void MontrerSchemasElectriques(string? description = null, bool cablage = false, bool tableau = false)
        => AfficherPage(() => MontrerSchemasElectriques(description, cablage, tableau),
                        () => Afficher(tableau ? new TableauReelView(this) : cablage ? new CablageView(this, description) : new ElecView(this, description), electriques));

    void AfficherPage(Action refaire, Action afficher) { rafraichir = refaire; afficher(); }

    /// Ouvre un calculateur ; depuis un projet, avec les valeurs du calcul enregistré.
    internal void MontrerCalculateur(Calculator calc, Project? projet = null, SavedCalc? enregistre = null, Dictionary<string, Value>? depart = null)
    {
        Action vers = projet != null ? () => MontrerProjets(projet) : () => MontrerCategorie(calc.category);
        var vue = new CalculatorView(calc, this, projet, enregistre, depart);
        // Redessiner garde les valeurs saisies
        rafraichir = () => MontrerCalculateur(calc, projet, enregistre, vue.Valeurs);
        Afficher(vue, projet != null ? projets : itemsCategorie[calc.category.id], vers);
    }

    /// Page d'une entrée du menu.
    void Aller(NavigationViewItem? item)
    {
        if (item?.Tag is Category cat) MontrerCategorie(cat);
        else if (item == schemas) MontrerSchemas();
        else if (item == froid) MontrerSchemas(frigo: true);
        else if (item == electriques) MontrerSchemasElectriques();
        else if (item == climat) MontrerClimat();
        else if (item == projets) MontrerProjets();
        else if (item == profil) MontrerProfil();
        else MontrerAccueil();
    }

    /// Deux variantes d'un même calcul côte à côte (depuis un projet).
    internal void MontrerComparaison(Calculator calc, Project projet, SavedCalc a, SavedCalc b)
        => AfficherPage(() => MontrerComparaison(calc, projet, a, b),
                        () => Afficher(new ComparaisonView(this, calc, projet, a, b), projets, () => MontrerProjets(projet)));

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
