// Vue satellite de l'adresse du calculateur photovoltaïque : photo aérienne de l'IGN centrée sur l'adresse,
// contour du bâtiment trouvé (BD TOPO) en jaune et épingle rouge sur le point exact.
// Zoom : boutons + / −, molette de la souris ; glisser l'image la déplace. Aucun calcul ici (cœur : AdresseSolaire).
using CalculLibre.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Color = global::Windows.UI.Color;

namespace CalculLibre.Windows;

sealed class VueSatellite : UserControl
{
    const int Pixels = 640;
    /// Demi-côté de la photo (m) à chaque niveau de zoom, du plus près au plus loin.
    static readonly double[] niveaux = [15, 30, 60, 120, 250, 500, 1000, 2500];

    readonly Image photo = new() { Width = Pixels, Height = Pixels, Stretch = Stretch.Fill };
    readonly Canvas dessus = new() { Width = Pixels, Height = Pixels, IsHitTestVisible = false };
    readonly TextBlock etat = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap };
    readonly TextBlock echelle = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
    readonly Button plus = new() { Content = "+", MinWidth = 36 }, moins = new() { Content = "−", MinWidth = 36 }, recentrer = new() { Content = "Recentrer sur l'adresse" };
    AdresseTrouvee? adresse; Batiment? batiment;
    int niveau = 2;
    /// Décalage du centre de la photo par rapport à l'adresse (m, x est, y nord), après un glisser.
    double decX, decY;
    bool glisse; double xDepart, yDepart, decXDepart, decYDepart;
    int demande;
    // Dessin du bâtiment à la main : clics sur la photo (points en mètres autour de l'adresse)
    bool dessin;
    readonly List<(double x, double y)> points = new();
    readonly Button dessiner = new() { Content = "Dessiner le bâtiment sur la photo" }, terminer = new() { Content = "Terminer le bâtiment" },
                    annuler = new() { Content = "Annuler" }, retirer = new() { Content = "Retirer le dernier point" };
    readonly NumberBox hauteurMurs = new() { Header = "Hauteur des murs (m)", Value = 6, Minimum = 2, Maximum = 60, SmallChange = 0.5, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact, Width = 170 };
    readonly TextBlock aideDessin = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap };
    readonly StackPanel outilsDessin = new() { Spacing = 6, Visibility = Visibility.Collapsed };
    /// Appelé avec le bâtiment dessiné à la main (Terminer).
    public Action<Batiment>? BatimentDessine;

    public VueSatellite()
    {
        AutomationProperties.SetName(plus, "Zoomer la vue satellite");
        AutomationProperties.SetName(moins, "Dézoomer la vue satellite");
        var image = new Grid { Width = Pixels, Height = Pixels, Background = new SolidColorBrush(Color.FromArgb(255, 60, 70, 60)) };
        image.Children.Add(photo);
        image.Children.Add(dessus);
        var cadre = new Border { CornerRadius = new CornerRadius(8), Child = image, HorizontalAlignment = HorizontalAlignment.Left };
        cadre.PointerWheelChanged += (_, e) => { Zoomer(e.GetCurrentPoint(cadre).Properties.MouseWheelDelta > 0 ? -1 : 1); e.Handled = true; };
        cadre.PointerPressed += (_, e) => { glisse = true; var p = e.GetCurrentPoint(cadre).Position; xDepart = p.X; yDepart = p.Y; decXDepart = decX; decYDepart = decY; cadre.CapturePointer(e.Pointer); };
        cadre.PointerMoved += (_, e) =>
        {
            if (!glisse) return;
            var p = e.GetCurrentPoint(cadre).Position;
            // Pendant le glisser, on fait glisser l'image elle-même ; la nouvelle photo vient au relâchement
            image.RenderTransform = new TranslateTransform { X = p.X - xDepart, Y = p.Y - yDepart };
            double m = 2 * niveaux[niveau] / Pixels;
            decX = decXDepart - (p.X - xDepart) * m; decY = decYDepart + (p.Y - yDepart) * m;
        };
        cadre.PointerReleased += (_, e) =>
        {
            if (!glisse) return;
            glisse = false; cadre.ReleasePointerCapture(e.Pointer); image.RenderTransform = null;
            var p = e.GetCurrentPoint(cadre).Position;
            if (Math.Abs(p.X - xDepart) + Math.Abs(p.Y - yDepart) < 4)
            {
                // Simple clic : pas de déplacement ; en mode dessin, un point du contour
                decX = decXDepart; decY = decYDepart;
                if (dessin) { var (x, y) = AdresseSolaire.depuisPhoto(p.X, p.Y, niveaux[niveau], Pixels); points.Add((x + decX, y + decY)); Dessiner(); }
                return;
            }
            Charger();
        };
        plus.Click += (_, _) => Zoomer(-1);
        moins.Click += (_, _) => Zoomer(1);
        recentrer.Click += (_, _) => { decX = decY = 0; Charger(); };

        var corps = new StackPanel { Spacing = 8 };
        corps.Children.Add(Ui.Text("Vue satellite", 14, bold: true));
        corps.Children.Add(Ui.Text("Photo aérienne de l'adresse : le bâtiment trouvé est entouré en jaune, l'épingle rouge marque l'adresse. Zoome avec + / − ou la molette, fais glisser la photo pour te déplacer.", 12, color: Ui.Secondaire));
        corps.Children.Add(new Viewbox { Child = cadre, Stretch = Stretch.Uniform, MaxWidth = Pixels, HorizontalAlignment = HorizontalAlignment.Left });
        var boutons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        boutons.Children.Add(moins); boutons.Children.Add(plus); boutons.Children.Add(echelle); boutons.Children.Add(recentrer);
        corps.Children.Add(boutons);
        dessiner.Click += (_, _) => { dessin = true; points.Clear(); Dessiner(); };
        annuler.Click += (_, _) => { dessin = false; points.Clear(); Dessiner(); };
        retirer.Click += (_, _) => { if (points.Count > 0) points.RemoveAt(points.Count - 1); Dessiner(); };
        terminer.Click += (_, _) =>
        {
            var b = AdresseSolaire.batimentDessine(points, double.IsNaN(hauteurMurs.Value) ? 6 : hauteurMurs.Value);
            if (b == null) { aideDessin.Text = "Il faut au moins 3 points autour du toit."; return; }
            dessin = false; points.Clear();
            BatimentDessine?.Invoke(b);
        };
        corps.Children.Add(dessiner);
        var ligneDessin = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        ligneDessin.Children.Add(terminer); ligneDessin.Children.Add(retirer); ligneDessin.Children.Add(annuler);
        outilsDessin.Children.Add(aideDessin); outilsDessin.Children.Add(hauteurMurs); outilsDessin.Children.Add(ligneDessin);
        corps.Children.Add(outilsDessin);
        corps.Children.Add(etat);
        Content = corps;
        Visibility = Visibility.Collapsed;   // affichée dès qu'une adresse est choisie
    }

    /// Nouvelle adresse (null : on cache la vue). Le bâtiment peut arriver après l'adresse (deuxième appel).
    public void Mettre(AdresseTrouvee? adresse, Batiment? batiment)
    {
        bool nouvelle = adresse != this.adresse;
        if (nouvelle) { dessin = false; points.Clear(); }
        this.adresse = adresse; this.batiment = batiment;
        Visibility = adresse != null ? Visibility.Visible : Visibility.Collapsed;
        if (adresse == null) return;
        if (nouvelle)
        {
            decX = decY = 0;
            Charger();
        }
        else Dessiner();   // même photo, on ajoute seulement le contour du bâtiment
        // Cadre adapté au bâtiment : assez large pour le voir en entier, avec ses abords
        if (batiment != null && nouvelle == false)
        {
            double r = batiment.emprise.Max(p => Math.Max(Math.Abs(p.x), Math.Abs(p.y)));
            int n = Array.FindIndex(niveaux, v => v >= r * 1.6);
            if (n >= 0 && n != niveau && decX == 0 && decY == 0) { niveau = n; Charger(); }
        }
    }

    void Zoomer(int sens)
    {
        int n = Math.Clamp(niveau + sens, 0, niveaux.Length - 1);
        if (n == niveau) return;
        niveau = n;
        Charger();
    }

    /// Lieu (degrés) du centre de la photo : l'adresse décalée du glisser.
    (double lon, double lat) Centre()
    {
        var a = adresse!;
        return (a.lon + decX / (111_320 * Math.Cos(a.lat * Math.PI / 180)), a.lat + decY / 110_574);
    }

    /// Pas de la grille (m) : environ huit carreaux sur la largeur de la vue.
    double PasGrille() { double c = 2 * niveaux[niveau] / 8; foreach (var p in new[] { 2.0, 5, 10, 20, 50, 100, 200, 500 }) if (p >= c) return p; return 1000; }

    void Charger()
    {
        if (adresse == null) return;
        int n = ++demande;
        var (lon, lat) = Centre();
        double coteGrille = 2 * niveaux[niveau];
        if (false)   // (ancienne grille hors de France : les photos couvrent maintenant toute l'Europe)
        {
            // Hors de France : pas de photo aérienne libre ; une grille à l'échelle sert à situer et dessiner le bâtiment
            photo.Source = null;
            etat.Text = "Photo aérienne disponible en France seulement : la grille (un carreau = " + Fmt.u(PasGrille(), "m", 0) + ") sert à dessiner le bâtiment à l'échelle. " + AdresseSolaire.sourceOsm + ".";
            plus.IsEnabled = niveau > 0; moins.IsEnabled = niveau < niveaux.Length - 1;
            recentrer.Visibility = decX != 0 || decY != 0 ? Visibility.Visible : Visibility.Collapsed;
            echelle.Text = $"Largeur de la vue : {Fmt.n(coteGrille, 0)} m";
            Dessiner();
            return;
        }
        // Photo demandée en double définition (1280 px) pour rester nette une fois agrandie à l'écran
        var (url, source) = AdresseSolaire.photoPays(adresse.pays, lon, lat, niveaux[niveau], 2 * Pixels);
        var bitmap = new BitmapImage();
        bitmap.ImageOpened += (_, _) => { if (n == demande) etat.Text = source + "."; };
        bitmap.ImageFailed += (_, _) => { if (n == demande) etat.Text = "Photo aérienne indisponible (pas de connexion, ou service de photos injoignable)."; };
        etat.Text = "Chargement de la photo aérienne…";
        bitmap.UriSource = new Uri(url);
        photo.Source = bitmap;
        plus.IsEnabled = niveau > 0; moins.IsEnabled = niveau < niveaux.Length - 1;
        recentrer.Visibility = decX != 0 || decY != 0 ? Visibility.Visible : Visibility.Collapsed;
        double cote = 2 * niveaux[niveau];
        echelle.Text = cote >= 1000 ? $"Largeur de la photo : {Fmt.n(cote / 1000, 1)} km" : $"Largeur de la photo : {Fmt.n(cote, 0)} m";
        Dessiner();
    }

    /// Contour du bâtiment et épingle, par-dessus la photo.
    void Dessiner()
    {
        dessus.Children.Clear();
        if (adresse == null) return;
        double demi = niveaux[niveau];
        if (false)
        {
            // Grille métrique (hors de France), lignes toutes les PasGrille() mètres
            double pas = PasGrille() / (2 * demi) * Pixels;
            var trait = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255));
            for (double x = Pixels / 2.0 % pas; x < Pixels; x += pas) dessus.Children.Add(new Line { X1 = x, Y1 = 0, X2 = x, Y2 = Pixels, Stroke = trait, StrokeThickness = 1 });
            for (double y = Pixels / 2.0 % pas; y < Pixels; y += pas) dessus.Children.Add(new Line { X1 = 0, Y1 = y, X2 = Pixels, Y2 = y, Stroke = trait, StrokeThickness = 1 });
        }
        // Les points sont en mètres autour de l'adresse ; la photo est centrée sur l'adresse décalée
        (double, double) P(double x, double y) => AdresseSolaire.versPhoto(x - decX, y - decY, demi, Pixels);
        // Mode dessin : boutons, aide, contour en cours (cyan) avec ses points
        dessiner.Visibility = dessin ? Visibility.Collapsed : Visibility.Visible;
        string ou = "la photo";
        dessiner.Content = batiment == null ? $"Dessiner le bâtiment sur {ou}" : $"Redessiner le bâtiment sur {ou}";
        outilsDessin.Visibility = dessin ? Visibility.Visible : Visibility.Collapsed;
        terminer.IsEnabled = points.Count >= 3; retirer.IsEnabled = points.Count > 0;
        aideDessin.Text = $"Clique sur chaque coin du toit, l'un après l'autre ({points.Count} point(s)). Zoome si besoin. Puis saisis la hauteur des murs et « Terminer le bâtiment ».";
        if (dessin)
        {
            var cyan = new SolidColorBrush(Color.FromArgb(255, 0, 230, 255));
            var ligne = new PointCollection();
            foreach (var q in points) { var (px, py) = P(q.x, q.y); ligne.Add(new(px, py)); }
            if (points.Count >= 3) dessus.Children.Add(new Polygon { Points = ligne, Stroke = cyan, StrokeThickness = 2.5, Fill = new SolidColorBrush(Color.FromArgb(50, 0, 230, 255)) });
            else if (points.Count == 2) dessus.Children.Add(new Polyline { Points = ligne, Stroke = cyan, StrokeThickness = 2.5 });
            foreach (var q in ligne)
            {
                var rond = new Ellipse { Width = 10, Height = 10, Fill = cyan, Stroke = new SolidColorBrush(Color.FromArgb(255, 0, 0, 0)), StrokeThickness = 1 };
                Canvas.SetLeft(rond, q.X - 5); Canvas.SetTop(rond, q.Y - 5);
                dessus.Children.Add(rond);
            }
        }
        else if (batiment != null)
        {
            var pts = new PointCollection();
            foreach (var q in batiment.emprise) { var (px, py) = P(q.x, q.y); pts.Add(new(px, py)); }
            dessus.Children.Add(new Polygon { Points = pts, Stroke = new SolidColorBrush(Color.FromArgb(255, 255, 214, 0)), StrokeThickness = 2.5,
                                              Fill = new SolidColorBrush(Color.FromArgb(40, 255, 214, 0)) });
        }
        var (ex, ey) = P(0, 0);
        var epingle = new Polygon { Points = CarteSolaireView.Goutte(2), Fill = new SolidColorBrush(Color.FromArgb(255, 214, 40, 40)),
                                    Stroke = new SolidColorBrush(Color.FromArgb(255, 255, 255, 255)), StrokeThickness = 2 };
        Canvas.SetLeft(epingle, ex); Canvas.SetTop(epingle, ey);
        dessus.Children.Add(epingle);
    }
}
