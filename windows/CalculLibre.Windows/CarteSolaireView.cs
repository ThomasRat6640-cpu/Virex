// Carte de France de l'ensoleillement, à la place de la liste « Zone géographique » du calculateur photovoltaïque.
// Chaque département est coloré selon l'irradiation reçue par les panneaux (zone, orientation, inclinaison choisies) ;
// un clic sur un département ou sur le bouton d'une ville choisit la zone. Les valeurs viennent du cœur (CarteSolaire).
using CalculLibre.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Color = global::Windows.UI.Color;

namespace CalculLibre.Windows;

sealed class CarteSolaireView : UserControl
{
    const double Largeur = 440, LonMin = -5.3, LonMax = 9.7, LatMin = 41.3, LatMax = 51.15;
    static readonly double kx = Math.Cos(46.3 * Math.PI / 180);
    static readonly double echelle = Largeur / ((LonMax - LonMin) * kx);
    static readonly double Hauteur = (LatMax - LatMin) * echelle;

    readonly Action<string> choisir;
    readonly Canvas canvas = new() { Width = Largeur, Height = Hauteur };
    readonly Dictionary<string, List<Polygon>> parZone = new();
    readonly Dictionary<string, Button> boutons = new();
    readonly StackPanel legende = new() { Spacing = 3 };
    readonly TextBlock info = new() { FontSize = 13, TextWrapping = TextWrapping.Wrap };
    string zone = "", orientation = "s";
    double inclinaison = 30;

    static global::Windows.Foundation.Point Projeter(double lon, double lat) => new((lon - LonMin) * kx * echelle, (LatMax - lat) * echelle);

    public CarteSolaireView(Action<string> choisir)
    {
        this.choisir = choisir;
        foreach (var d in CarteSolaire.departements)
            foreach (var c in d.contours)
            {
                var pts = new PointCollection();
                foreach (var (lon, lat) in c) pts.Add(Projeter(lon, lat));
                var p = new Polygon { Points = pts, Stroke = new SolidColorBrush(Color.FromArgb(255, 255, 255, 255)), StrokeThickness = 0.6 };
                ToolTipService.SetToolTip(p, $"{d.nom} ({d.code})");
                p.Tapped += (_, _) => choisir(d.zone);
                if (!parZone.TryGetValue(d.zone, out var l)) parZone[d.zone] = l = [];
                l.Add(p);
                canvas.Children.Add(p);
            }
        // Un bouton par zone, posé sur sa ville de repère : on peut aussi choisir au clavier
        foreach (var (id, v) in CarteSolaire.villes)
        {
            var b = new Button { Content = v.ville, FontSize = 11, Padding = new Thickness(6, 1, 6, 2), MinWidth = 0, MinHeight = 0,
                            Background = new SolidColorBrush(Color.FromArgb(235, 255, 255, 255)), Foreground = new SolidColorBrush(Color.FromArgb(255, 30, 30, 30)) };
            AutomationProperties.SetName(b, "Zone " + v.ville);
            b.Click += (_, _) => choisir(id);
            var pos = Projeter(v.lon, v.lat);
            Canvas.SetLeft(b, pos.X - 24); Canvas.SetTop(b, pos.Y - 12);
            boutons[id] = b;
            canvas.Children.Add(b);
        }
        var fond = new Border { Background = new SolidColorBrush(Color.FromArgb(255, 234, 242, 250)), CornerRadius = new CornerRadius(8), Padding = new Thickness(10), Child = canvas,
                                HorizontalAlignment = HorizontalAlignment.Left };
        var corps = new StackPanel { Spacing = 8 };
        corps.Children.Add(Ui.Text("Lieu de l'installation", 14, bold: true));
        corps.Children.Add(Ui.Text("Clique sur ton département ou sur la ville la plus proche. Les couleurs donnent l'irradiation reçue par les panneaux, avec l'orientation et l'inclinaison choisies plus bas.", 12, color: Ui.Secondaire));
        corps.Children.Add(new Viewbox { Child = fond, Stretch = Stretch.Uniform, MaxWidth = Largeur + 20, HorizontalAlignment = HorizontalAlignment.Left });
        corps.Children.Add(info);
        corps.Children.Add(legende);
        corps.Children.Add(Ui.Text("Valeurs moyennes par grande zone, celles du calcul : pour un projet, reprendre la valeur PVGIS de la commune. Contours : " + CarteSolaire.source + ".", 11, color: Ui.Secondaire));
        Content = corps;
    }

    /// Couleur d'une irradiation, du jaune pâle (faible) au rouge orangé (forte), entre `min` et `max`.
    static Color Teinte(double v, double min, double max)
    {
        double t = max > min ? Math.Clamp((v - min) / (max - min), 0, 1) : 0.5;
        byte r = (byte)(255 - 20 * t), g = (byte)(232 - 150 * t), b = (byte)(140 - 110 * t);
        return Color.FromArgb(255, r, g, b);
    }

    /// Met la carte à jour : zone choisie, orientation et inclinaison saisies dans le formulaire.
    public void Mettre(string zone, string orientation, double inclinaison)
    {
        this.zone = zone; this.orientation = orientation; this.inclinaison = inclinaison;
        var valeurs = CarteSolaire.zones.ToDictionary(z => z.id, z => CarteSolaire.irradiationPlan(z.id, orientation, inclinaison));
        double min = valeurs.Values.Min(), max = valeurs.Values.Max();
        foreach (var (id, polys) in parZone)
        {
            var coul = new SolidColorBrush(Teinte(valeurs[id], min, max));
            bool choisie = id == zone;
            foreach (var p in polys)
            {
                p.Fill = coul;
                p.Stroke = new SolidColorBrush(choisie ? Color.FromArgb(255, 30, 30, 30) : Color.FromArgb(255, 255, 255, 255));
                p.StrokeThickness = choisie ? 1.4 : 0.6;
            }
        }
        foreach (var (id, b) in boutons)
        {
            // Fond clair imposé : la carte est claire, quel que soit le thème de Windows
            b.Background = new SolidColorBrush(id == zone ? Color.FromArgb(255, 30, 30, 30) : Color.FromArgb(235, 255, 255, 255));
            b.Foreground = new SolidColorBrush(id == zone ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(255, 30, 30, 30));
        }

        var z = CarteSolaire.zones.FirstOrDefault(x => x.id == zone);
        double f = CarteSolaire.facteur(orientation, inclinaison);
        info.Text = z.label == null ? "Aucune zone choisie." :
            $"{z.label} : {Fmt.n(valeurs[zone], 0)} kWh/m²/an sur les panneaux ({Fmt.n(z.h, 0)} kWh/m²/an à l'inclinaison optimale × facteur {Fmt.n(f, 2)} pour {Fmt.n(inclinaison, 0)}°).";

        legende.Children.Clear();
        foreach (var x in CarteSolaire.zones.OrderByDescending(x => valeurs[x.id]))
        {
            var l = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            l.Children.Add(new Rectangle { Width = 22, Height = 12, Fill = new SolidColorBrush(Teinte(valeurs[x.id], min, max)), RadiusX = 2, RadiusY = 2 });
            var t = Ui.Text($"{Fmt.n(valeurs[x.id], 0)} kWh/m²/an — {x.label}", 12, bold: x.id == zone);
            l.Children.Add(t);
            legende.Children.Add(l);
        }
    }
}
