// Petits outils d'affichage communs aux vues. Aucun calcul ici : tout vient du cœur (core/).
using Virex.Core;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Virex.Windows;

static class Ui
{
    /// Pinceau du thème (clair ou sombre), avec une couleur de secours si la clé manque.
    public static Brush Res(string key)
    {
        // Mode terrain : Application.Current.Resources suit le thème de Windows (souvent sombre), pas le thème clair forcé
        // sur la fenêtre. On donne donc les valeurs du thème clair de WinUI, sinon les textes gris clair sont invisibles sur fond blanc.
        if (Store.D.ModeTerrain)
        {
            var clair = key switch
            {
                // Valeurs claires de la charte (App.xaml, comme Theme.swift sur Mac)
                "TextFillColorSecondaryBrush" => global::Windows.UI.Color.FromArgb(0x9E, 0, 0, 0),
                "CardBackgroundFillColorDefaultBrush" or "VirexCarte" => global::Windows.UI.Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF),
                "CardStrokeColorDefaultBrush" or "VirexFilet" => global::Windows.UI.Color.FromArgb(0x1F, 0x4A, 0x38, 0x2B),
                "VirexPage" => global::Windows.UI.Color.FromArgb(0xFF, 0xF6, 0xF1, 0xEA),
                "VirexChamp" => global::Windows.UI.Color.FromArgb(0xFF, 0xF2, 0xED, 0xE5),
                "VirexBrun" => global::Windows.UI.Color.FromArgb(0xFF, 0x4A, 0x38, 0x2B),
                _ => (global::Windows.UI.Color?)null,
            };
            if (clair != null) return new SolidColorBrush(clair.Value);
        }
        try { if (Application.Current.Resources[key] is Brush b) return b; } catch { }
        return new SolidColorBrush(Colors.Gray);
    }
    public static Brush Secondaire => Res("TextFillColorSecondaryBrush");
    /// Brun du logo (Theme.brand sur Mac) et accent cuivre (Theme.accent).
    public static Brush Brun => Res("VirexBrun");
    public static Brush Cuivre => Res("VirexCuivre");

    /// Agrandissement des textes : 1 en temps normal, 1,3 en mode terrain.
    public static double Echelle => Store.D.ModeTerrain ? 1.3 : 1.0;

    /// Applique le mode terrain à la fenêtre : thème clair forcé et taille des textes des champs, listes et boutons.
    /// Les pages créées ensuite prennent ces réglages ; la page en cours est redessinée par la fenêtre.
    public static void AppliquerModeTerrain(FrameworkElement racine)
    {
        racine.RequestedTheme = Store.D.ModeTerrain ? ElementTheme.Light : ElementTheme.Default;
        var res = Application.Current.Resources;
        res["ControlContentThemeFontSize"] = 14 * Echelle;
        res["ContentControlFontSize"] = 14 * Echelle;
        res["TextControlThemeMinHeight"] = 32 * Echelle;
        // Menu : taille donnée à chaque élément, sinon ceux redessinés par le changement de thème gardent l'ancienne taille.
        if (racine is NavigationView nav)
        {
            foreach (var o in nav.MenuItems.Concat(nav.FooterMenuItems))
                if (o is NavigationViewItem item) item.FontSize = 14 * Echelle;
            if (nav.AutoSuggestBox is AutoSuggestBox recherche) recherche.FontSize = 14 * Echelle;
        }
    }

    /// Raccourci Ctrl + touche sur un bouton : il déclenche le clic, et l'infobulle du bouton l'affiche.
    public static void Raccourci(UIElement e, global::Windows.System.VirtualKey touche)
        => e.KeyboardAccelerators.Add(new Microsoft.UI.Xaml.Input.KeyboardAccelerator { Key = touche, Modifiers = global::Windows.System.VirtualKeyModifiers.Control });

    public static TextBlock Text(string s, double size = 14, bool bold = false, Brush? color = null, bool mono = false)
    {
        var t = new TextBlock { Text = s, FontSize = size * Echelle, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
        if (bold) t.FontWeight = FontWeights.SemiBold;
        if (color != null) t.Foreground = color;
        if (mono) t.FontFamily = new FontFamily("Cascadia Mono, Consolas");
        return t;
    }

    /// Carte : fond blanc (brun foncé en sombre), filet brun léger, coins de 14 comme le .card() du Mac.
    public static Border Card(UIElement child, double padding = 16) => new()
    {
        Child = child,
        Padding = new Thickness(padding),
        CornerRadius = new CornerRadius(14),
        Background = Res("CardBackgroundFillColorDefaultBrush"),
        BorderBrush = Res("CardStrokeColorDefaultBrush"),
        BorderThickness = new Thickness(1),
    };

    public static SolidColorBrush StatusBrush(Status s) => new(s switch
    {
        // Mêmes couleurs que Theme.ok, Theme.warn, Theme.fail sur Mac
        Status.ok => ColorHelper.FromArgb(255, 33, 158, 92),
        Status.warning => ColorHelper.FromArgb(255, 230, 140, 13),
        Status.fail => ColorHelper.FromArgb(255, 214, 56, 51),
        _ => ColorHelper.FromArgb(255, 90, 110, 140),
    });

    /// Pastille colorée « Conforme », « À vérifier »…
    public static Border Badge(Status s) => new()
    {
        Background = StatusBrush(s),
        CornerRadius = new CornerRadius(10),
        Padding = new Thickness(10, 2, 10, 3),
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Left,
        Child = new TextBlock { Text = s.label(), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Colors.White) },
    };

    /// Message de réussite ou d'erreur ; `fichier` : ajoute un bouton pour l'ouvrir.
    public static InfoBar Info(bool reussite, string titre, string message, string? fichier = null)
    {
        var barre = new InfoBar { IsOpen = true, Severity = reussite ? InfoBarSeverity.Success : InfoBarSeverity.Error, Title = titre, Message = message };
        if (fichier != null)
        {
            var ouvrir = new Button { Content = "Ouvrir" };
            ouvrir.Click += (_, _) => Fichiers.Ouvrir(fichier);
            barre.ActionButton = ouvrir;
        }
        return barre;
    }

    /// Icône d'une catégorie (les noms de symboles du cœur sont ceux du Mac).
    public static string Emoji(Category c) => c.id switch
    {
        "chauffage" => "🔥", "ventilation" => "💨", "froid" => "❄️", "solaire" => "☀️", "gaz" => "🟦",
        "plomberie" => "💧", "electricite" => "⚡", "eclairage" => "💡", "beton" => "🧱", "acierbois" => "📏",
        "mecanique" => "⚙️", "escaliers" => "🪜", "isolation" => "🌡️", "acoustique" => "🔊", "renovation" => "🖌️",
        _ => "🔢",
    };

    public static FontIcon Icone(Category c) => new() { Glyph = Emoji(c), FontFamily = new FontFamily("Segoe UI Emoji") };
}
