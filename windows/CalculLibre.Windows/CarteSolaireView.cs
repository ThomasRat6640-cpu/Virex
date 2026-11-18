// Carte de France de l'ensoleillement, par département, pour le calculateur photovoltaïque.
// Chaque département est coloré selon l'irradiation reçue par les panneaux (orientation et inclinaison choisies) et porte
// son inclinaison optimale ; un clic sur un département, ou sur le bouton d'une ville, le choisit pour le calcul.
// Les valeurs viennent du cœur (CarteSolaire : PVGIS au centre du département). Aucun calcul ici.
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
    const double Largeur = 520, LonMin = -5.3, LonMax = 9.7, LatMin = 41.3, LatMax = 51.15;
    static readonly double kx = Math.Cos(46.3 * Math.PI / 180);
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
    static readonly HttpClient client = new() { Timeout = TimeSpan.FromSeconds(15) };
    readonly AutoSuggestBox champAdresse = new() { PlaceholderText = "Ex. 12 rue des Lilas 63000 Clermont-Ferrand", QueryIcon = new SymbolIcon(Symbol.Find), MaxWidth = 520, HorizontalAlignment = HorizontalAlignment.Stretch };
    readonly TextBlock etatAdresse = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap };
    readonly Polygon epingle = new()
    {
        Points = Goutte(),
        Fill = new SolidColorBrush(Color.FromArgb(255, 214, 40, 40)), Stroke = new SolidColorBrush(Color.FromArgb(255, 255, 255, 255)), StrokeThickness = 1.2,
        Visibility = Visibility.Collapsed, IsHitTestVisible = false,
    };
    readonly Action<AdresseTrouvee?, Batiment?> adresseChoisie;
    AdresseTrouvee? adresse;
    int demande;   // numéro de la dernière recherche : une réponse en retard ne remplace pas une plus récente

    /// Proposition d'adresse dans la liste du champ (classe, pas record : la liste compare les objets).
    sealed class Proposition(AdresseTrouvee a)
    {
        public AdresseTrouvee adresse = a;
        public override string ToString() => adresse.libelle;
    }

    public CarteSolaireView(Action<string> choisir, Action<AdresseTrouvee?, Batiment?> adresseChoisie)
    {
        this.adresseChoisie = adresseChoisie;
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
            Canvas.SetLeft(t, pos.X - 7); Canvas.SetTop(t, pos.Y - 5);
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
            Canvas.SetLeft(b, pos.X + 6); Canvas.SetTop(b, pos.Y - 18);
            boutons[dep.code] = b;
            canvas.Children.Add(b);
        }
        canvas.Children.Add(epingle);
        var fond = new Border { Background = new SolidColorBrush(Color.FromArgb(255, 234, 242, 250)), CornerRadius = new CornerRadius(8), Padding = new Thickness(10), Child = canvas,
                                HorizontalAlignment = HorizontalAlignment.Left };
        var corps = new StackPanel { Spacing = 8 };
        corps.Children.Add(Ui.Text("Lieu de l'installation", 14, bold: true));
        corps.Children.Add(Ui.Text("Clique sur ton département. Couleur : énergie reçue par les panneaux avec l'orientation et l'inclinaison saisies plus bas. Le nombre écrit sur chaque département est son inclinaison optimale (plein sud).", 12, color: Ui.Secondaire));
        corps.Children.Add(new Viewbox { Child = fond, Stretch = Stretch.Uniform, MaxWidth = Largeur + 20, HorizontalAlignment = HorizontalAlignment.Left });
        corps.Children.Add(info);
        corps.Children.Add(legende);
        corps.Children.Add(Ui.Text("Adresse précise", 14, bold: true));
        corps.Children.Add(Ui.Text("Tape l'adresse du projet : une épingle se pose sur la carte, le département est choisi et la vue 3D dessine le bâtiment réel (forme au sol et hauteur de la BD TOPO de l'IGN). L'adresse est envoyée aux services publics de l'IGN ; il faut Internet.", 12, color: Ui.Secondaire));
        AutomationProperties.SetName(champAdresse, "Adresse du projet");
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
        champAdresse.QuerySubmitted += async (box, e) =>
        {
            int n = ++demande;
            AdresseTrouvee? a = (e.ChosenSuggestion as Proposition)?.adresse;
            if (a == null && e.QueryText.Trim().Length > 0)
            {
                etatAdresse.Text = "Recherche de l'adresse…";
                a = (await Chercher(e.QueryText)).FirstOrDefault();
            }
            if (n != demande) return;
            if (a == null) { etatAdresse.Text = "Adresse introuvable (vérifie l'orthographe, ou la connexion Internet)."; return; }
            await Placer(a, choisir, n);
        };
        var ligneAdresse = new StackPanel { Spacing = 6 };   // champ puis bouton dessous : le formulaire est étroit
        ligneAdresse.Children.Add(champAdresse);
        var effacer = new Button { Content = "Effacer l'adresse" };
        effacer.Click += (_, _) => { ++demande; champAdresse.Text = ""; Retirer(); };
        ligneAdresse.Children.Add(effacer);
        corps.Children.Add(ligneAdresse);
        corps.Children.Add(etatAdresse);
        corps.Children.Add(Ui.Text("Ensoleillement PVGIS au centre de chaque département, sans masque de relief : pour un projet, reprendre la valeur PVGIS de l'adresse exacte. " + CarteSolaire.source + ".", 11, color: Ui.Secondaire));
        Content = corps;
    }

    /// Forme de l'épingle : une goutte dont la pointe (0, 0) est sur l'adresse.
    static PointCollection Goutte()
    {
        var p = new PointCollection { new(0, 0) };
        for (int k = -60; k <= 240; k += 15) { double a = k * Math.PI / 180; p.Add(new(6 * Math.Cos(a), -11 - 6 * Math.Sin(a))); }
        return p;
    }

    static async Task<List<AdresseTrouvee>> Chercher(string texte)
    {
        try { return AdresseSolaire.lireAdresses(await client.GetStringAsync(AdresseSolaire.urlRecherche(texte))); }
        catch { return []; }
    }

    /// Pose l'épingle, choisit le département, puis cherche le bâtiment à l'adresse.
    async Task Placer(AdresseTrouvee a, Action<string> choisir, int n)
    {
        adresse = a;
        champAdresse.Text = a.libelle;
        var pos = Projeter(a.lon, a.lat);
        Canvas.SetLeft(epingle, pos.X); Canvas.SetTop(epingle, pos.Y);
        bool metropole = CarteSolaire.departements.Any(d => d.code == a.departement);
        epingle.Visibility = metropole ? Visibility.Visible : Visibility.Collapsed;
        if (metropole) choisir(a.departement);
        etatAdresse.Text = $"{a.libelle} : recherche du bâtiment…";
        adresseChoisie(a, null);
        Batiment? b = null;
        string erreur = "";
        try { b = AdresseSolaire.lireBatiment(await client.GetStringAsync(AdresseSolaire.urlBatiments(a.lon, a.lat)), a.lon, a.lat); }
        catch (Exception e) { erreur = e.Message; }
        if (n != demande || adresse != a) return;
        string dep = metropole ? "" : " Ce département n'est pas sur la carte (outre-mer) : le calcul garde la zone choisie.";
        etatAdresse.Text = b == null
            ? $"{a.libelle} : " + (erreur.Length > 0 ? $"service des bâtiments injoignable ({erreur})" : "aucun bâtiment trouvé à moins de 30 m") + $" ; la vue 3D garde la maison type.{dep}"
            : $"{a.libelle} : bâtiment de {Fmt.n(b.surface, 0)} m² au sol, {Fmt.n(b.hauteur, 1)} m de haut"
              + (b.etages > 0 ? $", {b.etages} niveau(x)" : "") + (b.dedans ? "" : " (le plus proche de l'adresse)") + $". {AdresseSolaire.source}.{dep}";
        adresseChoisie(a, b);
    }

    void Retirer()
    {
        adresse = null;
        epingle.Visibility = Visibility.Collapsed;
        etatAdresse.Text = "";
        adresseChoisie(null, null);
    }

    /// Couleur d'une irradiation, du jaune pâle (faible) au rouge orangé (forte), entre `min` et `max`.
    static Color Teinte(double v, double min, double max)
    {
        double t = max > min ? Math.Clamp((v - min) / (max - min), 0, 1) : 0.5;
        return Color.FromArgb(255, (byte)(255 - 25 * t), (byte)(236 - 160 * t), (byte)(150 - 120 * t));
    }

    /// Met la carte à jour : département choisi (code, "" = aucun), orientation et inclinaison saisies.
    public void Mettre(string departement, string orientation, double inclinaison)
    {
        // Un autre département choisi à la main : l'adresse n'est plus celle du calcul
        if (adresse != null && CarteSolaire.departements.Any(d => d.code == adresse.departement) && adresse.departement != departement)
        {
            ++demande; champAdresse.Text = ""; Retirer();
        }
        var valeurs = CarteSolaire.departements.ToDictionary(d => d.code, d => CarteSolaire.irradiationDepartement(d.code, orientation, inclinaison));
        double min = valeurs.Values.Min(), max = valeurs.Values.Max();
        foreach (var (code, polys) in parDep)
        {
            bool choisi = code == departement;
            var fill = new SolidColorBrush(Teinte(valeurs[code], min, max));
            foreach (var p in polys)
            {
                p.Fill = fill;
                p.Stroke = new SolidColorBrush(choisi ? Color.FromArgb(255, 20, 20, 20) : Color.FromArgb(255, 255, 255, 255));
                p.StrokeThickness = choisi ? 1.6 : 0.5;
            }
            if (pentes.TryGetValue(code, out var t)) t.FontWeight = choisi ? Microsoft.UI.Text.FontWeights.Bold : Microsoft.UI.Text.FontWeights.Normal;
        }
        // Le département choisi est dessiné par-dessus ses voisins, pour que son contour se voie en entier
        if (parDep.TryGetValue(departement, out var dessus)) foreach (var p in dessus) { canvas.Children.Remove(p); canvas.Children.Insert(parDep.Values.Sum(l => l.Count) - 1, p); }
        foreach (var (code, b) in boutons)
        {
            b.Background = new SolidColorBrush(code == departement ? Color.FromArgb(255, 30, 30, 30) : Color.FromArgb(235, 255, 255, 255));
            b.Foreground = new SolidColorBrush(code == departement ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(255, 30, 30, 30));
        }

        var d = CarteSolaire.departements.FirstOrDefault(x => x.code == departement);
        info.Text = d == null
            ? "Aucun département choisi : le calcul utilise la grande zone (liste « Zone géographique »). Clique sur un département."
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
