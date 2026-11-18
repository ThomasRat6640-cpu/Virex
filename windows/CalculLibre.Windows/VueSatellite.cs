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
        cadre.PointerReleased += (_, e) => { if (!glisse) return; glisse = false; cadre.ReleasePointerCapture(e.Pointer); image.RenderTransform = null; Charger(); };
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
        corps.Children.Add(etat);
        Content = corps;
        Visibility = Visibility.Collapsed;   // affichée dès qu'une adresse est choisie
    }

    /// Nouvelle adresse (null : on cache la vue). Le bâtiment peut arriver après l'adresse (deuxième appel).
    public void Mettre(AdresseTrouvee? adresse, Batiment? batiment)
    {
        bool nouvelle = adresse != this.adresse;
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

    void Charger()
    {
        if (adresse == null) return;
        int n = ++demande;
        var (lon, lat) = Centre();
        var bitmap = new BitmapImage();
        bitmap.ImageOpened += (_, _) => { if (n == demande) etat.Text = AdresseSolaire.sourcePhoto + "."; };
        bitmap.ImageFailed += (_, _) => { if (n == demande) etat.Text = "Photo aérienne indisponible (pas de connexion, ou service de l'IGN injoignable)."; };
        etat.Text = "Chargement de la photo aérienne…";
        bitmap.UriSource = new Uri(AdresseSolaire.urlPhoto(lon, lat, niveaux[niveau], Pixels));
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
        // Les points sont en mètres autour de l'adresse ; la photo est centrée sur l'adresse décalée
        (double, double) P(double x, double y) => AdresseSolaire.versPhoto(x - decX, y - decY, demi, Pixels);
        if (batiment != null)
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
