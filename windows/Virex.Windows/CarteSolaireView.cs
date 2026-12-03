// Carte de France de l'ensoleillement, par département, pour le calculateur photovoltaïque.
// Chaque département est coloré selon l'irradiation reçue par les panneaux (orientation et inclinaison choisies) et porte
// son inclinaison optimale ; un clic sur un département, ou sur le bouton d'une ville, le choisit pour le calcul.
// Les valeurs viennent du cœur (CarteSolaire : PVGIS au centre du département). Aucun calcul ici.
using Virex.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Color = global::Windows.UI.Color;

namespace Virex.Windows;

sealed class CarteSolaireView : UserControl
{
    // Carte de l'Europe (cadre du fond de carte, cœur) ; vue de départ zoomée sur la France
    const double Largeur = 900, VueHauteur = 640, ZoomFrance = 2.1;
    static readonly double LonMin = CarteSolaire.cadre.lonMin, LonMax = CarteSolaire.cadre.lonMax, LatMin = CarteSolaire.cadre.latMin, LatMax = CarteSolaire.cadre.latMax;
    static readonly double kx = Math.Cos((LatMin + LatMax) / 2 * Math.PI / 180);
    static readonly double echelle = Largeur / ((LonMax - LonMin) * kx);
    static readonly double Hauteur = (LatMax - LatMin) * echelle;

    readonly Canvas canvas = new() { Width = Largeur, Height = Hauteur };
    readonly Dictionary<string, List<Polygon>> parDep = new();
    readonly Dictionary<string, TextBlock> pentes = new();
    readonly Dictionary<string, Button> boutons = new();
    readonly StackPanel legende = new() { Spacing = 4 };
    readonly TextBlock info = new() { FontSize = 13, TextWrapping = TextWrapping.Wrap };

    static global::Windows.Foundation.Point Projeter(double lon, double lat) => new((lon - LonMin) * kx * echelle, (LatMax - lat) * echelle);

    // Adresse précise : champ sous la carte, épingle sur la carte, bâtiment lu dans la BD TOPO
    // Nom d'application envoyé aux services (OpenStreetMap le demande) ; aucune donnée personnelle
    static readonly HttpClient client = Client();
    static HttpClient Client() { var c = new HttpClient { Timeout = TimeSpan.FromSeconds(25) }; c.DefaultRequestHeaders.UserAgent.ParseAdd("Virex/1.0 (application gratuite de calcul du batiment)"); return c; }
    readonly Dictionary<string, List<Polygon>> parPays = new();
    readonly Dictionary<string, List<Polygon>> parRegion = new();
    readonly List<Polygon> frontiere = new();
    /// Étiquettes posées sur un point de la carte, avec leur décalage en pixels d'écran (voir Appliquer).
    readonly Dictionary<FrameworkElement, (double dx, double dy)> decalages = new();
    void Ancrer(FrameworkElement e, global::Windows.Foundation.Point pos, double dx, double dy)
    {
        Canvas.SetLeft(e, pos.X); Canvas.SetTop(e, pos.Y); decalages[e] = (dx, dy);
        // Transformation créée une fois : au zoom, on ne change que l'échelle (plus fluide que de tout recréer)
        var echelle = new ScaleTransform();
        var g = new TransformGroup();
        g.Children.Add(new TranslateTransform { X = dx, Y = dy });
        g.Children.Add(echelle);
        e.RenderTransform = g;
        echelles.Add(echelle);
    }
    readonly List<ScaleTransform> echelles = new();
    readonly ScaleTransform echelleEpingle = new();
    double zoomApplique = -1;
    Microsoft.UI.Dispatching.DispatcherQueueTimer? minuterieZoom;
    readonly List<(FrameworkElement repere, bool toujours)> villesCarte = new();
    readonly Action<string, string>? choisirRegion;
    readonly AutoSuggestBox champAdresse = new() { PlaceholderText = "Ex. 12 rue des Lilas 63000 Clermont-Ferrand", QueryIcon = new SymbolIcon(Symbol.Find), MaxWidth = 520, HorizontalAlignment = HorizontalAlignment.Stretch };
    readonly AutoSuggestBox champEtranger = new() { PlaceholderText = "Ex. Plaza Mayor, Madrid, Espagne", QueryIcon = new SymbolIcon(Symbol.Find), MaxWidth = 520, HorizontalAlignment = HorizontalAlignment.Stretch };
    readonly TextBlock etatAdresse = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap };
    readonly Polygon epingle = new()
    {
        Points = Goutte(),
        Fill = new SolidColorBrush(Color.FromArgb(255, 214, 40, 40)), Stroke = new SolidColorBrush(Color.FromArgb(255, 255, 255, 255)), StrokeThickness = 1.2,
        Visibility = Visibility.Collapsed, IsHitTestVisible = false,
    };
    readonly Action<AdresseTrouvee?, Batiment?> adresseChoisie;
    AdresseTrouvee? adresse;
    /// Adresse choisie et bâtiment retenu (BD TOPO ou dessiné), pour la note de calcul.
    public AdresseTrouvee? Adresse => adresse;
    public Batiment? BatimentRetenu { get; private set; }
    int demande;   // numéro de la dernière recherche : une réponse en retard ne remplace pas une plus récente

    /// Proposition d'adresse dans la liste du champ (classe, pas record : la liste compare les objets).
    sealed class Proposition(AdresseTrouvee a)
    {
        public AdresseTrouvee adresse = a;
        public override string ToString() => adresse.libelle;
    }

    /// `choisirRegion` : région d'un pays européen choisie (choix « pays:XXX » et identifiant de la région).
    /// `parking` : ombrière de parking. Pas de recherche d'adresse ; un clic sur la carte pose l'épingle du parking (et choisit le département).
    public CarteSolaireView(Action<string> choisir, Action<AdresseTrouvee?, Batiment?> adresseChoisie, Action<string, string>? choisirRegion = null, bool parking = false)
    {
        this.choisirRegion = choisirRegion;
        this.adresseChoisie = adresseChoisie;
        // Fond : pays d'Europe en gris clair, avec leur nom (la France est dessinée par départements, par-dessus)
        foreach (var p in CarteSolaire.pays)
        {
            foreach (var c in p.contours)
            {
                var pts = new PointCollection();
                foreach (var (lon, lat) in c) pts.Add(Projeter(lon, lat));
                var poly = new Polygon { Points = pts, Fill = new SolidColorBrush(Color.FromArgb(255, 226, 229, 232)), Stroke = new SolidColorBrush(Color.FromArgb(255, 255, 255, 255)), StrokeThickness = 0.6 };
                // Pays européen avec une valeur PVGIS : cliquable comme un département (une valeur pour tout le pays)
                if (p.europe && p.hOptimale > 0)
                {
                    ToolTipService.SetToolTip(poly, $"{p.nom} : {Fmt.n(p.hOptimale, 0)} kWh/m²/an plein sud, inclinaison optimale {Fmt.n(p.penteOptimale, 0)}° (une valeur pour le pays)");
                    var choix = p.choix;
                    poly.Tapped += (_, _) => choisir(choix);
                    if (!parPays.TryGetValue(choix, out var liste)) parPays[choix] = liste = [];
                    liste.Add(poly);
                }
                else ToolTipService.SetToolTip(poly, p.nom + " : hors du calcul");
                bordsPays.Add(poly);
                canvas.Children.Add(poly);
            }
            if (p.lon < LonMin || p.lon > LonMax || p.lat < LatMin || p.lat > LatMax) continue;
            var t = new TextBlock { Text = p.nom, FontSize = 9, FontStyle = global::Windows.UI.Text.FontStyle.Italic, Foreground = new SolidColorBrush(Color.FromArgb(255, 130, 136, 142)), IsHitTestVisible = false };
            var pos = Projeter(p.lon, p.lat);
            Ancrer(t, pos, -4 * p.nom.Length * 0.5, -6);
            nomsPays.Add(t);
            canvas.Children.Add(t);
        }
        // Régions des pays européens (provinces, cantons, comtés…), cliquables, par-dessus leur pays
        foreach (var r in CarteSolaire.regions)
        {
            var pays = CarteSolaire.pays.FirstOrDefault(p => p.code == r.pays && p.europe && p.hOptimale > 0);
            if (pays == null || r.hOptimale <= 0) continue;
            var liste = parRegion[r.id] = [];
            foreach (var c in r.contours)
            {
                var pts = new PointCollection();
                foreach (var (lon, lat) in c) pts.Add(Projeter(lon, lat));
                var poly = new Polygon { Points = pts, StrokeThickness = 0.4, Stroke = new SolidColorBrush(Color.FromArgb(160, 255, 255, 255)) };
                ToolTipService.SetToolTip(poly, $"{r.nom} ({pays.nom}) : {Fmt.n(r.hOptimale, 0)} kWh/m²/an plein sud, inclinaison optimale {Fmt.n(r.penteOptimale, 0)}°");
                string choixPays = pays.choix, id = r.id;
                poly.Tapped += (_, _) => { if (this.choisirRegion != null) this.choisirRegion(choixPays, id); else choisir(choixPays); };
                liste.Add(poly);
                bordsPays.Add(poly);
                canvas.Children.Add(poly);
            }
        }
        // Noms des pays au-dessus des régions
        foreach (var t in nomsPays) { canvas.Children.Remove(t); canvas.Children.Add(t); }
        // Frontière de la France en noir : un trait épais sous les départements ; leurs couleurs cachent les limites intérieures,
        // seule la frontière extérieure (et les côtes) reste visible
        foreach (var d in CarteSolaire.departements)
            foreach (var c in d.contours)
            {
                var pts = new PointCollection();
                foreach (var (lon, lat) in c) pts.Add(Projeter(lon, lat));
                var bord = new Polygon { Points = pts, Stroke = new SolidColorBrush(Color.FromArgb(255, 0, 0, 0)), StrokeThickness = 3, StrokeLineJoin = PenLineJoin.Round, IsHitTestVisible = false };
                frontiere.Add(bord);
                canvas.Children.Add(bord);
            }
        foreach (var d in CarteSolaire.departements)
        {
            var l = parDep[d.code] = [];
            foreach (var c in d.contours)
            {
                var pts = new PointCollection();
                foreach (var (lon, lat) in c) pts.Add(Projeter(lon, lat));
                var p = new Polygon { Points = pts, StrokeThickness = 0.5 };
                ToolTipService.SetToolTip(p, $"{d.nom} ({d.code}) : {Fmt.n(d.hOptimale, 0)} kWh/m²/an plein sud, inclinaison optimale {Fmt.n(d.penteOptimale, 0)}°");
                p.Tapped += (_, _) => choisir(d.code);
                l.Add(p);
                canvas.Children.Add(p);
            }
        }
        // Inclinaison optimale écrite au centre de chaque département
        // (pas sur la petite couronne parisienne, trop petite à cette échelle : la bulle d'aide la donne)
        foreach (var d in CarteSolaire.departements.Where(d => d.lat != 0 && d.code is not ("92" or "93" or "94")))
        {
            var t = new TextBlock { Text = $"{Fmt.n(d.penteOptimale, 0)}°", FontSize = 7.5, Foreground = new SolidColorBrush(Color.FromArgb(255, 60, 40, 20)), IsHitTestVisible = false };
            var pos = Projeter(d.lon, d.lat);
            Ancrer(t, pos, -7, -5);
            pentes[d.code] = t;
            canvas.Children.Add(t);
        }
        // Un bouton par grande ville : choisit son département (utile au clavier)
        foreach (var (_, v) in CarteSolaire.villes)
        {
            var dep = CarteSolaire.departementEn(v.lon, v.lat);
            if (dep == null) continue;
            var b = new Button { Content = v.ville, FontSize = 10, Padding = new Thickness(5, 0, 5, 1), MinWidth = 0, MinHeight = 0 };
            AutomationProperties.SetName(b, "Département de " + v.ville);
            b.Click += (_, _) => choisir(dep.code);
            var pos = Projeter(v.lon, v.lat);
            Ancrer(b, pos, 6, -11);
            // Point noir sur la position exacte de la ville (le bouton est écrit juste à côté)
            var point = new Ellipse { Width = 6, Height = 6, Fill = new SolidColorBrush(Color.FromArgb(255, 30, 30, 30)), Stroke = new SolidColorBrush(Color.FromArgb(255, 255, 255, 255)), StrokeThickness = 1, IsHitTestVisible = false };
            Ancrer(point, pos, -3, -3);
            canvas.Children.Add(point);
            boutons[dep.code] = b;
            canvas.Children.Add(b);
        }
        // Grandes villes d'Europe à leur position réelle : point et nom ; capitales et très grandes villes toujours visibles,
        // les autres en zoomant. Un clic choisit le lieu de la ville (département, région ou pays).
        var dejaBoutons = CarteSolaire.villes.Values.Select(v => v.ville).ToHashSet();
        foreach (var v in CarteSolaire.villesEurope)
        {
            if (v.pays == "FRA" && dejaBoutons.Contains(v.nom)) continue;   // déjà un bouton de ville française
            var repere = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3 };
            repere.Children.Add(new Ellipse { Width = v.capitale ? 7 : 5, Height = v.capitale ? 7 : 5, Fill = new SolidColorBrush(Color.FromArgb(255, 30, 30, 30)),
                                              Stroke = new SolidColorBrush(Color.FromArgb(255, 255, 255, 255)), StrokeThickness = 1, VerticalAlignment = VerticalAlignment.Center });
            repere.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)), CornerRadius = new CornerRadius(2), Padding = new Thickness(2, 0, 2, 0),
                                             Child = new TextBlock { Text = v.nom, FontSize = v.capitale ? 9.5 : 8.5, FontWeight = v.capitale ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
                                                                     Foreground = new SolidColorBrush(Color.FromArgb(255, 20, 20, 20)) } });
            ToolTipService.SetToolTip(repere, $"{v.nom} ({v.population:N0} habitants)".Replace(',', ' '));
            AutomationProperties.SetName(repere, "Ville : " + v.nom);
            var pos = Projeter(v.lon, v.lat);
            // Le centre du point est exactement sur la ville (le nom est écrit à droite)
            Ancrer(repere, pos, -(v.capitale ? 3.5 : 2.5), -7);
            var ville = v;
            repere.Tapped += (_, e) =>
            {
                e.Handled = true;
                if (ville.pays == "FRA") { if (CarteSolaire.departementEn(ville.lon, ville.lat) is { } dep) choisir(dep.code); return; }
                var pays = CarteSolaire.pays.FirstOrDefault(p => p.code == ville.pays && p.europe && p.hOptimale > 0);
                if (pays == null) return;
                if (CarteSolaire.regionEn(ville.lon, ville.lat) is { } rg && rg.pays == pays.code && this.choisirRegion != null) this.choisirRegion(pays.choix, rg.id);
                else choisir(pays.choix);
            };
            villesCarte.Add((repere, v.capitale || v.population >= 1_500_000 || (v.pays == "FRA" && v.population >= 150_000)));
            canvas.Children.Add(repere);
        }
        epingle.RenderTransform = echelleEpingle;
        // Monde : photo satellite (tuiles) sous le dessin des pays et départements, épingle par-dessus ; tout zoome ensemble
        monde.Children.Add(tuiles); monde.Children.Add(canvas); monde.Children.Add(epingle);
        // Zoom de la carte : molette (autour du pointeur), boutons + / −, glisser pour se déplacer
        monde.RenderTransform = vue;
        // Fond du cadre : la mer et les lacs, en bleu (tout ce qui n'est pas une terre)
        var cadre = new Border { Width = Largeur, Height = VueHauteur, Child = monde, Background = new SolidColorBrush(Color.FromArgb(255, 158, 202, 236)),
                                 Clip = new RectangleGeometry { Rect = new global::Windows.Foundation.Rect(0, 0, Largeur, VueHauteur) } };
        // Molette de la souris : zoom par crans (multiples de 120). Pavé tactile : le pincement arrive comme une molette avec Ctrl
        // (petites valeurs, zoom progressif), le glissement à deux doigts comme une molette sans Ctrl, verticale ou horizontale (déplacement).
        cadre.PointerWheelChanged += (_, e) =>
        {
            var p = e.GetCurrentPoint(cadre);
            int delta = p.Properties.MouseWheelDelta;
            bool horizontal = p.Properties.IsHorizontalMouseWheel;
            bool ctrl = (e.KeyModifiers & global::Windows.System.VirtualKeyModifiers.Control) != 0;
            bool cran = delta % 120 == 0;
            e.Handled = true;
            if (delta == 0) return;
            if (!horizontal && (ctrl || cran))
            {
                if (cran) ZoomerAutour(p.Position, delta > 0 ? 1.4 : 1 / 1.4);
                else ZoomerSansAnimation(p.Position, Math.Pow(1.006, delta));
            }
            else
            {
                // Glissement à deux doigts : la carte suit les doigts
                FigerAnimation(); canvas.CacheMode ??= new BitmapCache();
                if (horizontal) tx -= delta; else ty += delta;
                DemanderDeplacement();
            }
        };
        // Écran tactile : pincement et glissement par les manipulations (la souris garde son propre glisser)
        cadre.ManipulationMode = Microsoft.UI.Xaml.Input.ManipulationModes.Scale | Microsoft.UI.Xaml.Input.ManipulationModes.TranslateX | Microsoft.UI.Xaml.Input.ManipulationModes.TranslateY;
        cadre.ManipulationStarted += (_, e) => { if (e.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Mouse) e.Complete(); };
        cadre.ManipulationDelta += (_, e) =>
        {
            if (e.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Mouse) return;
            e.Handled = true;
            FigerAnimation(); canvas.CacheMode ??= new BitmapCache();
            var d = e.Delta;
            if (d.Scale > 0 && Math.Abs(d.Scale - 1) > 1e-4)
            {
                double nouveau = Math.Clamp(zoom * d.Scale, 1, ZoomMax);
                tx = e.Position.X - (e.Position.X - tx) * nouveau / zoom;
                ty = e.Position.Y - (e.Position.Y - ty) * nouveau / zoom;
                zoom = nouveau;
            }
            if (!glisse) { tx += d.Translation.X; ty += d.Translation.Y; }
            DemanderDeplacement();
        };
        cadre.PointerPressed += (_, e) => { FigerAnimation(); var p = e.GetCurrentPoint(cadre).Position; appui = true; glisse = false; xDepart = p.X; yDepart = p.Y; txDepart = tx; tyDepart = ty; };
        cadre.PointerMoved += (_, e) =>
        {
            if (!appui || zoom <= 1) return;
            var p = e.GetCurrentPoint(cadre).Position;
            // On ne déplace qu'au-delà de quelques pixels : un simple clic choisit toujours le département
            if (!glisse && Math.Abs(p.X - xDepart) + Math.Abs(p.Y - yDepart) < 5) return;
            if (!glisse) { glisse = true; cadre.CapturePointer(e.Pointer); canvas.CacheMode ??= new BitmapCache(); }
            tx = txDepart + p.X - xDepart; ty = tyDepart + p.Y - yDepart;
            // Fluidité : un seul déplacement par image affichée, même si la souris envoie plus d'événements
            DemanderDeplacement();
        };
        cadre.PointerReleased += (_, e) =>
        {
            appui = false;
            if (glisse) { glisse = false; cadre.ReleasePointerCapture(e.Pointer); return; }
            // Parking : simple clic = lieu du parking (épingle) ; le département vient du clic sur sa forme
            if (parking) PoserParking(e.GetCurrentPoint(cadre).Position);
            else if (canvas.Visibility == Visibility.Collapsed)
            {
                // Zoom très proche (dessin masqué) : le clic choisit le département sous le pointeur
                var p = e.GetCurrentPoint(cadre).Position;
                double x = (p.X - tx) / zoom, y = (p.Y - ty) / zoom;
                if (CarteSolaire.departementEn(x / (kx * echelle) + LonMin, LatMax - y / echelle) is { } d) choisir(d.code);
            }
        };
        cadre.PointerCaptureLost += (_, _) => { appui = false; glisse = false; };
        var fond = new Border { Background = new SolidColorBrush(Color.FromArgb(255, 158, 202, 236)), CornerRadius = new CornerRadius(8), Padding = new Thickness(10), Child = cadre,
                                HorizontalAlignment = HorizontalAlignment.Left };
        var plus = new Button { Content = "+", MinWidth = 36 }; var moins = new Button { Content = "−", MinWidth = 36 }; var france = new Button { Content = "Toute la France" };
        AutomationProperties.SetName(plus, "Zoomer la carte"); AutomationProperties.SetName(moins, "Dézoomer la carte");
        plus.Click += (_, _) => ZoomerAutour(new(Largeur / 2, VueHauteur / 2), 1.6);
        moins.Click += (_, _) => ZoomerAutour(new(Largeur / 2, VueHauteur / 2), 1 / 1.6);
        france.Click += (_, _) => VueFrance();
        var europe = new Button { Content = "Toute l'Europe" };
        europe.Click += (_, _) => { zoom = 1; tx = 0; ty = (VueHauteur - Hauteur) / 2; Appliquer(); };
        var zoomBoutons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        zoomBoutons.Children.Add(moins); zoomBoutons.Children.Add(plus); zoomBoutons.Children.Add(france); zoomBoutons.Children.Add(europe);
        var vueSat = new ToggleButton { Content = "🛰 Satellite", IsChecked = true };
        AutomationProperties.SetName(vueSat, "Fond satellite");
        vueSat.Click += (_, _) => { satelliteActif = vueSat.IsChecked == true; MettreAEchelle(); };
        zoomBoutons.Children.Add(vueSat);
        zoomBoutons.Children.Add(Ui.Text("Molette ou pincement du pavé tactile pour zoomer ; glisser ou deux doigts pour se déplacer.", 12, color: Ui.Secondaire));
        var corps = new StackPanel { Spacing = 8 };
        corps.Children.Add(Ui.Text("Lieu de l'installation", 14, bold: true));
        corps.Children.Add(champVille);
        corps.Children.Add(Ui.Text(parking ? "Clique sur la carte à l'endroit du parking : une épingle s'y pose et son département est choisi pour le calcul (zoome pour placer plus précisément). Couleur : énergie reçue par les panneaux avec l'orientation et l'inclinaison saisies plus bas." : "Clique sur ton département. Couleur : énergie reçue par les panneaux avec l'orientation et l'inclinaison saisies plus bas. Le nombre écrit sur chaque département est son inclinaison optimale (plein sud).", 12, color: Ui.Secondaire));
        corps.Children.Add(new Viewbox { Child = fond, Stretch = Stretch.Uniform, MaxWidth = Largeur + 20, HorizontalAlignment = HorizontalAlignment.Left });
        corps.Children.Add(zoomBoutons);
        corps.Children.Add(Ui.Text("Fond satellite : Esri World Imagery (Internet nécessaire). Zoome jusqu'à voir les rues et les parkings.", 11, color: Ui.Secondaire));
        corps.Children.Add(info);
        corps.Children.Add(legende);
        int debutAdresse = corps.Children.Count;
        corps.Children.Add(Ui.Text("Adresse précise", 14, bold: true));
        corps.Children.Add(Ui.Text("Tape l'adresse du projet : une épingle se pose sur la carte, le lieu est choisi pour le calcul et la vue 3D dessine le bâtiment réel. En France : services publics de l'IGN ; hors de France : OpenStreetMap. Il faut Internet.", 12, color: Ui.Secondaire));
        AutomationProperties.SetName(champAdresse, "Adresse en France");
        AutomationProperties.SetName(champEtranger, "Adresse hors de France");
        champAdresse.TextChanged += async (box, e) =>
        {
            if (e.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
            if (box.Text.Trim().Length < 4) { box.ItemsSource = null; return; }
            int n = ++demande;
            await Task.Delay(300);   // on attend la fin de la frappe
            if (n != demande) return;
            var l = await Chercher(box.Text);
            if (n == demande) box.ItemsSource = l.Select(a => new Proposition(a)).ToList();
        };
        // France : Base Adresse Nationale (propositions pendant la frappe)
        champAdresse.QuerySubmitted += async (box, e) =>
        {
            int n = ++demande;
            AdresseTrouvee? a = (e.ChosenSuggestion as Proposition)?.adresse;
            if (a == null && e.QueryText.Trim().Length > 0) { etatAdresse.Text = "Recherche de l'adresse…"; a = (await Chercher(e.QueryText)).FirstOrDefault(); }
            if (n != demande) return;
            if (a == null) { etatAdresse.Text = "Adresse introuvable en France (vérifie l'orthographe ou la connexion ; hors de France, utilise le second champ)."; return; }
            champEtranger.Text = "";
            await Placer(a, choisir, n);
        };
        // Hors de France (Europe, Suisse et Royaume-Uni compris) : OpenStreetMap, à la validation seulement (règle du service)
        // Propositions pendant la frappe, comme en France : Photon (OpenStreetMap, fait pour la saisie au fil de l'eau)
        champEtranger.TextChanged += async (box, e) =>
        {
            if (e.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
            if (box.Text.Trim().Length < 3) { box.ItemsSource = null; return; }
            int n = ++demande;
            await Task.Delay(350);
            if (n != demande) return;
            List<AdresseTrouvee> l;
            try { l = AdresseSolaire.lireAdressesPhoton(await client.GetStringAsync(AdresseSolaire.urlSuggestionsMonde(box.Text))); } catch { l = []; }
            if (n == demande) box.ItemsSource = l.Select(a => new Proposition(a)).ToList();
        };
        champEtranger.QuerySubmitted += async (box, e) =>
        {
            if (e.QueryText.Trim().Length == 0 && e.ChosenSuggestion == null) return;
            int n = ++demande;
            etatAdresse.Text = "Recherche de l'adresse…";
            var a = (e.ChosenSuggestion as Proposition)?.adresse ?? await ChercherMonde(e.QueryText);
            if (n != demande) return;
            if (a == null) { etatAdresse.Text = "Adresse introuvable (vérifie l'orthographe, ajoute la ville et le pays, ou la connexion Internet)."; return; }
            champEtranger.Text = a.libelle; champAdresse.Text = "";
            await Placer(a, choisir, n);
        };
        // Drapeaux : France (bleu, blanc, rouge) et Europe (globe : pays de l'Union européenne ou non, comme la Suisse ou le Royaume-Uni)
        static FrameworkElement LigneAvec(FrameworkElement drapeau, string titre, FrameworkElement champ)
        {
            var g = new Grid { ColumnSpacing = 10 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var bloc = new StackPanel { Spacing = 3 };
            bloc.Children.Add(Ui.Text(titre, 12, color: Ui.Secondaire));
            bloc.Children.Add(champ);
            drapeau.VerticalAlignment = VerticalAlignment.Bottom; drapeau.Margin = new Thickness(0, 0, 0, 6);
            Grid.SetColumn(bloc, 1);
            g.Children.Add(drapeau); g.Children.Add(bloc);
            return g;
        }
        var drapeauFrance = new StackPanel { Orientation = Orientation.Horizontal, BorderBrush = new SolidColorBrush(Color.FromArgb(90, 0, 0, 0)), BorderThickness = new Thickness(0.5) };
        foreach (var c in new[] { Color.FromArgb(255, 0, 35, 149), Color.FromArgb(255, 255, 255, 255), Color.FromArgb(255, 237, 41, 57) })
            drapeauFrance.Children.Add(new Rectangle { Width = 10, Height = 20, Fill = new SolidColorBrush(c) });
        AutomationProperties.SetName(drapeauFrance, "Drapeau de la France");
        var drapeauEurope = new TextBlock { Text = "🌍", FontSize = 22, FontFamily = new FontFamily("Segoe UI Emoji") };
        AutomationProperties.SetName(drapeauEurope, "Europe");
        var ligneAdresse = new StackPanel { Spacing = 8 };
        ligneAdresse.Children.Add(LigneAvec(drapeauFrance, "Adresse en France", champAdresse));
        ligneAdresse.Children.Add(LigneAvec(drapeauEurope, "Adresse hors de France (Europe : Suisse, Royaume-Uni, Espagne…)", champEtranger));
        var effacer = new Button { Content = "Effacer l'adresse" };
        effacer.Click += (_, _) => { ++demande; champAdresse.Text = ""; champEtranger.Text = ""; Retirer(); };
        ligneAdresse.Children.Add(effacer);
        corps.Children.Add(ligneAdresse);
        corps.Children.Add(etatAdresse);
        satellite.Margin = new Thickness(0, 6, 0, 0);
        // Bâtiment dessiné à la main sur la photo : il remplace celui de la BD TOPO (ou son absence) dans la vue 3D
        satellite.BatimentDessine = b =>
        {
            if (adresse == null) return;
            etatAdresse.Text = $"{adresse.libelle} : bâtiment dessiné sur la photo, {Fmt.n(b.surface, 0)} m² au sol, {Fmt.n(b.hauteur, 1)} m de haut.";
            BatimentRetenu = b;
            adresseChoisie(adresse, b);
            satellite.Mettre(adresse, b);
        };
        corps.Children.Add(satellite);
        // Parking : pas d'adresse précise ni de photo aérienne, le lieu se choisit sur la carte
        if (parking) for (int k = debutAdresse; k < corps.Children.Count; k++) corps.Children[k].Visibility = Visibility.Collapsed;
        corps.Children.Add(lieuParking);
        lieuParking.Visibility = parking ? Visibility.Visible : Visibility.Collapsed;
        corps.Children.Add(Ui.Text("Ensoleillement PVGIS au centre de chaque département, sans masque de relief : pour un projet, reprendre la valeur PVGIS de l'adresse exacte. " + CarteSolaire.source + ".", 11, color: Ui.Secondaire));
        BrancherRechercheVille();
        Content = corps;
        VueFrance();
    }

    // Recherche d'une ville en Europe : la carte s'y centre (rien n'est choisi pour le calcul ; on clique ensuite sur la carte)
    readonly AutoSuggestBox champVille = new() { PlaceholderText = "Chercher une ville en Europe (ex. Lyon, Barcelone, Munich…)", QueryIcon = new SymbolIcon(Symbol.Find), MaxWidth = 520, HorizontalAlignment = HorizontalAlignment.Left, Width = 520 };
    int demandeVille;
    void BrancherRechercheVille()
    {
        AutomationProperties.SetName(champVille, "Chercher une ville en Europe");
        champVille.TextChanged += async (box, e) =>
        {
            if (e.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
            if (box.Text.Trim().Length < 2) { box.ItemsSource = null; return; }
            int n = ++demandeVille;
            await Task.Delay(300);
            if (n != demandeVille) return;
            List<AdresseTrouvee> l;
            try { l = AdresseSolaire.lireAdressesPhoton(await client.GetStringAsync(AdresseSolaire.urlSuggestionsMonde(box.Text))); } catch { l = []; }
            if (n == demandeVille) box.ItemsSource = l.Select(a => new Proposition(a)).ToList();
        };
        champVille.QuerySubmitted += async (box, e) =>
        {
            if (e.QueryText.Trim().Length == 0 && e.ChosenSuggestion == null) return;
            int n = ++demandeVille;
            var a = (e.ChosenSuggestion as Proposition)?.adresse ?? await ChercherMonde(e.QueryText);
            if (n != demandeVille) return;
            if (a == null) { info.Text = "Ville introuvable (vérifie l'orthographe ou la connexion Internet)."; return; }
            champVille.Text = a.libelle;
            zoom = 1; CentrerSur(Projeter(a.lon, a.lat), 350);
        };
    }

    // Zoom de la carte : échelle et décalage du dessin dans son cadre
    readonly CompositeTransform vue = new();
    readonly List<TextBlock> nomsPays = new();
    readonly List<Polygon> bordsPays = new();

    // Ombrière de parking : lieu choisi d'un clic sur la carte
    readonly TextBlock lieuParking = new() { FontSize = 13, TextWrapping = TextWrapping.Wrap, Text = "Aucun lieu de parking posé : clique sur la carte." };
    /// Lieu du parking (longitude, latitude), après un clic sur la carte.
    public (double lon, double lat)? LieuParking { get; private set; }
    /// Appelé quand le lieu du parking change (la latitude donne la course du soleil de la vue 3D).
    public Action<double, double>? ParkingPose;

    void PoserParking(global::Windows.Foundation.Point p)
    {
        // Point du cadre → point de la carte (avant zoom) → longitude, latitude
        double x = (p.X - tx) / zoom, y = (p.Y - ty) / zoom;
        double lon = x / (kx * echelle) + LonMin, lat = LatMax - y / echelle;
        LieuParking = (lon, lat);
        Canvas.SetLeft(epingle, x); Canvas.SetTop(epingle, y);
        epingle.Visibility = Visibility.Visible;
        var dep = CarteSolaire.departementEn(lon, lat);
        lieuParking.Text = $"📍 Parking posé à {Fmt.n(Math.Abs(lat), 3)}° {(lat >= 0 ? "N" : "S")}, {Fmt.n(Math.Abs(lon), 3)}° {(lon >= 0 ? "E" : "O")}"
                         + (dep != null ? $" — {dep.nom} ({dep.code})." : ".");
        ParkingPose?.Invoke(lon, lat);
    }

    /// Vue de départ : la France entière, au centre du cadre.
    void VueFrance() { zoom = ZoomFrance; var c = Projeter(2.55, 46.45); tx = Largeur / 2 - c.X * zoom; ty = VueHauteur / 2 - c.Y * zoom; Appliquer(); }
    double zoom = 1, tx, ty;
    bool appui, glisse; double xDepart, yDepart, txDepart, tyDepart;
    string departementChoisi = "";
    readonly VueSatellite satellite = new();

    /// Zoome d'un facteur en gardant fixe le point `p` du cadre (sous la souris, ou le centre).
    void ZoomerAutour(global::Windows.Foundation.Point p, double facteur)
    {
        double nouveau = Math.Clamp(zoom * facteur, 1, ZoomMax);
        tx = p.X - (p.X - tx) * nouveau / zoom;
        ty = p.Y - (p.Y - ty) * nouveau / zoom;
        zoom = nouveau;
        Appliquer(anime: true);
    }

    /// Met le point (coordonnées de la carte entière) au centre du cadre, à ce zoom.
    void CentrerSur(global::Windows.Foundation.Point p, double niveau)
    {
        zoom = Math.Max(zoom, niveau);
        tx = Largeur / 2 - p.X * zoom; ty = VueHauteur / 2 - p.Y * zoom;
        Appliquer();
    }

    /// Contrôle en image (--snapshot) : zoome sur un lieu (degrés).
    internal void ZoomerSur(double lon, double lat, double niveau) { CentrerSur(Projeter(lon, lat), niveau); MettreAEchelle(); }

    // Zoom animé : la transformation de la carte glisse vers sa nouvelle valeur (animation gérée par le moteur d'affichage),
    // la carte étant affichée comme une image le temps du geste (beaucoup plus rapide que de redessiner toutes les frontières)
    Microsoft.UI.Xaml.Media.Animation.Storyboard? animation;

    void Animer()
    {
        canvas.CacheMode ??= new BitmapCache();
        FigerAnimation();
        var sb = new Microsoft.UI.Xaml.Media.Animation.Storyboard();
        foreach (var (prop, valeur) in new[] { ("ScaleX", zoom), ("ScaleY", zoom), ("TranslateX", tx), ("TranslateY", ty) })
        {
            var a = new Microsoft.UI.Xaml.Media.Animation.DoubleAnimation
            {
                To = valeur, Duration = new Duration(TimeSpan.FromMilliseconds(180)),
                EasingFunction = new Microsoft.UI.Xaml.Media.Animation.CubicEase { EasingMode = Microsoft.UI.Xaml.Media.Animation.EasingMode.EaseOut },
            };
            Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTarget(a, vue);
            Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTargetProperty(a, prop);
            sb.Children.Add(a);
        }
        // Fin : valeurs posées directement (l'animation reste figée sur les mêmes valeurs ; on ne l'arrête pas dans son propre événement)
        sb.Completed += (_, _) => { if (animation == sb) { vue.ScaleX = vue.ScaleY = zoom; vue.TranslateX = tx; vue.TranslateY = ty; } };
        animation = sb;
        sb.Begin();
    }

    /// Arrête l'animation en cours et fixe la carte sur les valeurs visées (avant un glisser, ou en fin d'animation).
    void FigerAnimation()
    {
        if (animation == null) return;
        var sb = animation; animation = null;
        sb.Stop();
        vue.ScaleX = vue.ScaleY = zoom; vue.TranslateX = tx; vue.TranslateY = ty;
    }

    bool deplacementDemande;
    /// Un seul déplacement par image affichée, même si la souris ou le pavé envoient plus d'événements.
    void DemanderDeplacement()
    {
        if (deplacementDemande) return;
        deplacementDemande = true;
        CompositionTarget.Rendering += DeplacerAuProchainAffichage;
    }

    /// Zoom continu (pincement) : posé à l'image suivante, sans animation, en gardant fixe le point `p`.
    void ZoomerSansAnimation(global::Windows.Foundation.Point p, double facteur)
    {
        FigerAnimation(); canvas.CacheMode ??= new BitmapCache();
        double nouveau = Math.Clamp(zoom * facteur, 1, ZoomMax);
        tx = p.X - (p.X - tx) * nouveau / zoom;
        ty = p.Y - (p.Y - ty) * nouveau / zoom;
        zoom = nouveau;
        DemanderDeplacement();
    }
    void DeplacerAuProchainAffichage(object? sender, object e)
    {
        CompositionTarget.Rendering -= DeplacerAuProchainAffichage;
        deplacementDemande = false;
        Appliquer();
    }

    void Appliquer(bool anime = false)
    {
        // La carte couvre toujours le cadre : pas de vide sur les bords
        tx = Math.Clamp(tx, Largeur - Largeur * zoom, 0); ty = Math.Clamp(ty, Math.Min(0, VueHauteur - Hauteur * zoom), Math.Max(0, VueHauteur - Hauteur * zoom));
        if (anime) Animer(); else { FigerAnimation(); vue.ScaleX = vue.ScaleY = zoom; vue.TranslateX = tx; vue.TranslateY = ty; }
        // Étiquettes, traits et photo satellite remis à jour un instant après la fin du geste (zoom ou déplacement)
        if (zoomApplique < 0 || DispatcherQueue == null) { MettreAEchelle(); return; }
        if (minuterieZoom == null)
        {
            minuterieZoom = DispatcherQueue.CreateTimer();
            minuterieZoom.Interval = TimeSpan.FromMilliseconds(150);
            minuterieZoom.IsRepeating = false;
            minuterieZoom.Tick += (_, _) => { if (zoom != zoomApplique) MettreAEchelle(); else { canvas.CacheMode = null; ChargerTuiles(); } };
        }
        minuterieZoom.Stop(); minuterieZoom.Start();
    }

    // Fond satellite : tuiles d'images aériennes (Esri World Imagery, projection Web Mercator) posées dans les coordonnées
    // de la carte, sous le dessin. Le niveau des tuiles suit le zoom ; les tuiles plus grossières restent dessous en attendant.
    const double ZoomMax = 9000;   // jusqu'à environ 1 m par pixel : on voit les rues et les places de parking
    readonly Canvas monde = new() { Width = Largeur, Height = Hauteur };
    readonly Canvas tuiles = new() { Width = Largeur, Height = Hauteur, IsHitTestVisible = false };
    readonly Dictionary<(int z, int x, int y), Image> tuilesChargees = new();
    bool satelliteActif = true;

    void ChargerTuiles()
    {
        tuiles.Visibility = satelliteActif ? Visibility.Visible : Visibility.Collapsed;
        // Dessin des pays et départements : transparent sur la photo (de plus en plus en zoomant), plein sans elle
        canvas.Opacity = !satelliteActif ? 1 : zoom < 6 ? 0.55 : zoom < 40 ? 0.35 : 0.12;
        // Très près : seule la photo est affichée (les frontières de toute l'Europe à cette échelle ralentiraient tout)
        canvas.Visibility = satelliteActif && zoom >= 60 ? Visibility.Collapsed : Visibility.Visible;
        if (!satelliteActif) return;
        int z = (int)Math.Clamp(Math.Round(Math.Log2(360 * kx * echelle * zoom / 256)), 3, 19), n = 1 << z;
        double degX = 1 / (kx * echelle);
        double lonA = (-tx / zoom) * degX + LonMin, lonB = ((Largeur - tx) / zoom) * degX + LonMin;
        double latH = LatMax - (-ty / zoom) / echelle, latB = LatMax - ((VueHauteur - ty) / zoom) / echelle;
        int TX(double lon) => Math.Clamp((int)Math.Floor((lon + 180) / 360 * n), 0, n - 1);
        int TY(double lat) { double r = Math.Clamp(lat, -85, 85) * Math.PI / 180; return Math.Clamp((int)Math.Floor((1 - Math.Log(Math.Tan(r) + 1 / Math.Cos(r)) / Math.PI) / 2 * n), 0, n - 1); }
        double Lon(int x) => x * 360.0 / n - 180;
        double Lat(int y) => Math.Atan(Math.Sinh(Math.PI * (1 - 2.0 * y / n))) * 180 / Math.PI;
        var voulues = new HashSet<(int, int, int)>();
        for (int y = TY(latH); y <= TY(latB) && voulues.Count < 200; y++)
            for (int x = TX(lonA); x <= TX(lonB) && voulues.Count < 200; x++)
            {
                voulues.Add((z, x, y));
                if (tuilesChargees.ContainsKey((z, x, y))) continue;
                var p0 = Projeter(Lon(x), Lat(y)); var p1 = Projeter(Lon(x + 1), Lat(y + 1));
                var img = new Image
                {
                    Stretch = Stretch.Fill, Width = p1.X - p0.X, Height = p1.Y - p0.Y,
                    Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri($"https://server.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/{z}/{y}/{x}")),
                };
                Canvas.SetLeft(img, p0.X); Canvas.SetTop(img, p0.Y); Canvas.SetZIndex(img, z);
                tuilesChargees[(z, x, y)] = img; tuiles.Children.Add(img);
            }
        // Ménage : tuiles plus fines que le niveau actuel, trop grossières, ou hors de vue quand il y en a beaucoup
        foreach (var (cle, img) in tuilesChargees.ToList())
        {
            bool garder = cle.z <= z && cle.z >= z - 3 && (voulues.Contains(cle) || cle.z < z || tuilesChargees.Count < 300);
            if (garder) continue;
            tuiles.Children.Remove(img); tuilesChargees.Remove(cle);
        }
    }

    /// Épingle, étiquettes, traits et villes à la taille voulue pour le zoom actuel (opération plus lourde, faite après le geste).
    void MettreAEchelle()
    {
        zoomApplique = zoom;
        canvas.CacheMode = null;   // fin du geste : la carte est redessinée nette (vectorielle)
        echelleEpingle.ScaleX = echelleEpingle.ScaleY = 1 / zoom;
        foreach (var s in echelles) { s.ScaleX = s.ScaleY = 1 / zoom; }
        foreach (var p in bordsPays) p.StrokeThickness = 0.6 / zoom;
        foreach (var p in frontiere) p.StrokeThickness = 3 / zoom;
        // Villes : les moins grandes n'apparaissent qu'en zoomant
        foreach (var (repere, toujours) in villesCarte) { repere.Visibility = toujours || zoom >= 3 ? Visibility.Visible : Visibility.Collapsed; }
        foreach (var (code, polys) in parDep)
            foreach (var p in polys) p.StrokeThickness = (code == departementChoisi ? 1.6 : 0.5) / zoom;
        ChargerTuiles();
    }

    /// Forme de l'épingle : une goutte dont la pointe (0, 0) est sur l'adresse (`taille` : 1 sur la carte).
    internal static PointCollection Goutte(double taille = 1)
    {
        var p = new PointCollection { new(0, 0) };
        for (int k = -60; k <= 240; k += 15) { double a = k * Math.PI / 180; p.Add(new(taille * 6 * Math.Cos(a), taille * (-11 - 6 * Math.Sin(a)))); }
        return p;
    }

    static async Task<List<AdresseTrouvee>> Chercher(string texte)
    {
        try { return AdresseSolaire.lireAdresses(await client.GetStringAsync(AdresseSolaire.urlRecherche(texte))); }
        catch { return []; }
    }

    /// Recherche dans toute l'Europe (Nominatim d'OpenStreetMap) : première proposition, ou null.
    static async Task<AdresseTrouvee?> ChercherMonde(string texte)
    {
        try { return AdresseSolaire.lireAdressesMonde(await client.GetStringAsync(AdresseSolaire.urlRechercheMonde(texte, 1))).FirstOrDefault(); }
        catch { return null; }
    }

    /// Bâtiment OpenStreetMap à l'adresse (Overpass) : les serveurs publics sont essayés l'un après l'autre.
    static async Task<(Batiment? b, string erreur)> BatimentOsm(AdresseTrouvee a)
    {
        string erreur = "";
        // 1) API d'OpenStreetMap (petit carré autour de l'adresse) : rapide et peu chargée
        try
        {
            using var court = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            var xml = await client.GetStringAsync(AdresseSolaire.urlBatimentsOsmApi(a.lon, a.lat), court.Token);
            if (AdresseSolaire.lireBatimentOsmXml(xml, a.lon, a.lat) is { } b) return (b, "");
        }
        catch (Exception e) { erreur = e.Message; }
        // 2) Serveurs Overpass (souvent saturés), chacun limité à 12 s
        foreach (var serveur in AdresseSolaire.serveursOverpass)
        {
            try
            {
                using var corps = new FormUrlEncodedContent([new("data", AdresseSolaire.requeteBatimentsOsm(a.lon, a.lat))]);
                using var court2 = new CancellationTokenSource(TimeSpan.FromSeconds(12));
                using var rep = await client.PostAsync(serveur, corps, court2.Token);
                var texte = await rep.Content.ReadAsStringAsync();
                if (!rep.IsSuccessStatusCode || !texte.TrimStart().StartsWith("{")) { erreur = "serveurs OpenStreetMap saturés, réessaie dans un moment"; continue; }
                return (AdresseSolaire.lireBatimentOsm(texte, a.lon, a.lat), "");
            }
            catch (Exception e) { erreur = e.Message; }
        }
        return (null, erreur);
    }

    /// Pose l'épingle, choisit le département, puis cherche le bâtiment à l'adresse.
    async Task Placer(AdresseTrouvee a, Action<string> choisir, int n)
    {
        adresse = a;
        champAdresse.Text = a.libelle;
        var pos = Projeter(a.lon, a.lat);
        Canvas.SetLeft(epingle, pos.X); Canvas.SetTop(epingle, pos.Y);
        // Dans le calcul : département de métropole ou pays européen avec une valeur PVGIS
        bool calculable = a.departement.Length > 0;
        bool surCarte = a.lon >= LonMin && a.lon <= LonMax && a.lat >= LatMin && a.lat <= LatMax;
        epingle.Visibility = surCarte ? Visibility.Visible : Visibility.Collapsed;
        // À l'étranger, la région de l'adresse (province, canton…) si on la connaît, sinon le pays entier
        var regionAdresse = !a.enFrance && calculable ? CarteSolaire.regionEn(a.lon, a.lat) : null;
        if (regionAdresse != null && choisirRegion != null) choisirRegion(a.departement, regionAdresse.id);
        else if (calculable) choisir(a.departement);
        if (surCarte) CentrerSur(pos, 14);
        etatAdresse.Text = $"{a.libelle} : recherche du bâtiment…";
        adresseChoisie(a, null);
        satellite.Mettre(a, null);
        Batiment? b = null;
        string erreur = "", source = AdresseSolaire.source;
        // En France : BD TOPO de l'IGN ; à l'étranger, ou si la BD TOPO n'a rien : OpenStreetMap
        if (a.enFrance)
        {
            try { b = AdresseSolaire.lireBatiment(await client.GetStringAsync(AdresseSolaire.urlBatiments(a.lon, a.lat)), a.lon, a.lat); }
            catch (Exception e) { erreur = e.Message; }
        }
        if (b == null && n == demande)
        {
            var (osm, err) = await BatimentOsm(a);
            if (osm != null) { b = osm; source = AdresseSolaire.sourceOsm; erreur = ""; }
            else if (!a.enFrance) erreur = err;
        }
        if (n != demande || adresse != a) return;
        string dep = calculable ? "" : " Ce lieu est hors du calcul (ni la France métropolitaine, ni un pays européen de la carte) : le calcul garde la zone choisie.";
        string dessin = a.enFrance ? " ; dessine-le sur la vue satellite ci-dessous (bouton « Dessiner le bâtiment sur la photo »), la vue 3D le montrera."
                                   : " ; dessine-le sur la grille de la vue ci-dessous (bouton « Dessiner le bâtiment »), la vue 3D le montrera.";
        etatAdresse.Text = b == null
            ? $"{a.libelle} : " + (erreur.Length > 0 ? $"service des bâtiments injoignable ({erreur})" : "aucun bâtiment connu à moins de 30 m (construction récente ?)") + dessin + dep
            : $"{a.libelle} : bâtiment de {Fmt.n(b.surface, 0)} m² au sol, {Fmt.n(b.hauteur, 1)} m de haut"
              + (b.etages > 0 ? $", {b.etages} niveau(x)" : "") + (b.dedans ? "" : " (le plus proche de l'adresse)") + $". {source}.{dep}";
        BatimentRetenu = b;
        adresseChoisie(a, b);
        satellite.Mettre(a, b);
    }

    void Retirer()
    {
        adresse = null;
        epingle.Visibility = Visibility.Collapsed;
        etatAdresse.Text = "";
        BatimentRetenu = null;
        adresseChoisie(null, null);
        satellite.Mettre(null, null);
    }

    /// Couleur d'une irradiation, du jaune pâle (faible) au rouge orangé (forte), entre `min` et `max`.
    static Color Teinte(double v, double min, double max)
    {
        double t = max > min ? Math.Clamp((v - min) / (max - min), 0, 1) : 0.5;
        return Color.FromArgb(255, (byte)(255 - 25 * t), (byte)(236 - 160 * t), (byte)(150 - 120 * t));
    }

    /// Met la carte à jour : département choisi (code, "" = aucun), orientation et inclinaison saisies.
    public void Mettre(string departement, string orientation, double inclinaison, string region = "")
    {
        // Un autre département choisi à la main : l'adresse n'est plus celle du calcul
        if (adresse != null && adresse.departement.Length > 0 && adresse.departement != departement)
        {
            ++demande; champAdresse.Text = ""; Retirer();
        }
        departementChoisi = departement;
        var valeurs = CarteSolaire.departements.ToDictionary(d => d.code, d => CarteSolaire.irradiationDepartement(d.code, orientation, inclinaison));
        foreach (var choix in parPays.Keys) valeurs[choix] = CarteSolaire.irradiationDepartement(choix, orientation, inclinaison);
        // Régions européennes : leur propre valeur, sur la même échelle
        foreach (var id in parRegion.Keys) { var rg = CarteSolaire.regions.First(x => x.id == id); valeurs["r:" + id] = rg.hOptimale * CarteSolaire.facteur(orientation, inclinaison); }
        double min = valeurs.Values.Min(), max = valeurs.Values.Max();
        // Pays européens : même échelle de couleurs que les départements ; le pays choisi est cerné de noir
        foreach (var (choix, polys) in parPays)
        {
            bool choisi = choix == departement;
            var fill = new SolidColorBrush(Teinte(valeurs[choix], min, max));
            foreach (var p in polys)
            {
                p.Fill = fill;
                p.Stroke = new SolidColorBrush(choisi ? Color.FromArgb(255, 20, 20, 20) : Color.FromArgb(255, 255, 255, 255));
                p.StrokeThickness = (choisi ? 1.6 : 0.6) / zoom;
            }
        }
        foreach (var (code, polys) in parDep)
        {
            bool choisi = code == departement;
            var fill = new SolidColorBrush(Teinte(valeurs[code], min, max));
            foreach (var p in polys)
            {
                p.Fill = fill;
                p.Stroke = new SolidColorBrush(choisi ? Color.FromArgb(255, 20, 20, 20) : Color.FromArgb(255, 255, 255, 255));
                p.StrokeThickness = (choisi ? 1.6 : 0.5) / zoom;
            }
            if (pentes.TryGetValue(code, out var t)) t.FontWeight = choisi ? Microsoft.UI.Text.FontWeights.Bold : Microsoft.UI.Text.FontWeights.Normal;
        }
        // Le département choisi est dessiné par-dessus ses voisins, pour que son contour se voie en entier
        if (parDep.TryGetValue(departement, out var dessus))
            foreach (var p in dessus)
            {
                canvas.Children.Remove(p);
                int fin = parDep.Values.SelectMany(l => l).Where(x => x != p).Max(x => canvas.Children.IndexOf(x));
                canvas.Children.Insert(fin + 1, p);   // juste après le dernier département, sous les étiquettes
            }
        foreach (var (code, b) in boutons)
        {
            b.Background = new SolidColorBrush(code == departement ? Color.FromArgb(255, 30, 30, 30) : Color.FromArgb(235, 255, 255, 255));
            b.Foreground = new SolidColorBrush(code == departement ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(255, 30, 30, 30));
        }

        var d = CarteSolaire.departements.FirstOrDefault(x => x.code == departement);
        foreach (var (id, polys) in parRegion)
        {
            bool choisie = id == region;
            var fill = new SolidColorBrush(Teinte(valeurs["r:" + id], min, max));
            foreach (var p in polys) { p.Fill = fill; p.Stroke = new SolidColorBrush(choisie ? Color.FromArgb(255, 20, 20, 20) : Color.FromArgb(160, 255, 255, 255)); p.StrokeThickness = (choisie ? 1.6 : 0.4) / zoom; }
        }
        var pc = CarteSolaire.paysDuChoix(departement);
        var rc = pc != null ? CarteSolaire.regionDuCode(region, pc.code) : null;
        info.Text = rc != null && pc != null
            ? $"{rc.nom} ({pc.nom}) : {Fmt.n(rc.hOptimale, 0)} kWh/m²/an plein sud à l'inclinaison optimale de {Fmt.n(rc.penteOptimale, 0)}° (PVGIS au point de repère de la région). "
              + $"Avec {Fmt.n(inclinaison, 0)}° et l'orientation choisie : {Fmt.n(valeurs["r:" + rc.id], 0)} kWh/m²/an sur les panneaux."
            : pc != null
            ? $"{pc.nom} : {Fmt.n(pc.hOptimale, 0)} kWh/m²/an plein sud à l'inclinaison optimale de {Fmt.n(pc.penteOptimale, 0)}° (une seule valeur pour le pays, PVGIS). "
              + $"Avec {Fmt.n(inclinaison, 0)}° et l'orientation choisie : {Fmt.n(valeurs[departement], 0)} kWh/m²/an sur les panneaux."
            : d == null
            ? "Aucun département choisi : tape l'adresse du projet plus bas, ou clique sur ton département (en attendant, le calcul prend une zone moyenne)."
            : $"{d.nom} ({d.code}) : {Fmt.n(d.hOptimale, 0)} kWh/m²/an plein sud à l'inclinaison optimale de {Fmt.n(d.penteOptimale, 0)}°. "
              + $"Avec {Fmt.n(inclinaison, 0)}° et l'orientation choisie : {Fmt.n(valeurs[d.code], 0)} kWh/m²/an sur les panneaux (facteur {Fmt.n(CarteSolaire.facteur(orientation, inclinaison), 2)}).";

        legende.Children.Clear();
        var barre = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 0 };
        for (int k = 0; k <= 20; k++) barre.Children.Add(new Rectangle { Width = 12, Height = 10, Fill = new SolidColorBrush(Teinte(min + (max - min) * k / 20, min, max)) });
        var ligne = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        ligne.Children.Add(Ui.Text($"{Fmt.n(min, 0)}", 12));
        ligne.Children.Add(barre);
        ligne.Children.Add(Ui.Text($"{Fmt.n(max, 0)} kWh/m²/an sur les panneaux", 12));
        legende.Children.Add(ligne);
    }
}
