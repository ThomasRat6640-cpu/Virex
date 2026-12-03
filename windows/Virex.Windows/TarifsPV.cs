// Fenêtre « Tarifs et matériel » du calculateur photovoltaïque : liste du matériel indispensable selon le nombre
// de panneaux du calcul, avec une fourchette de prix. Tout le chiffrage vient du cœur (MaterielPV) ; ici on n'affiche que.
using Virex.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Virex.Windows;

static class TarifsPV
{
    static Window? fenetre;
    static ScrollViewer? hote;
    static int panneaux, portiquesO; static double puissance;

    /// Ouvre la fenêtre (ou la ramène devant) avec le nombre de panneaux et la puissance d'un panneau du calcul.
    public static void Ouvrir(int nb, double puissancePanneau, int portiques = 0)
    {
        panneaux = nb; puissance = puissancePanneau; portiquesO = portiques;
        if (fenetre == null)
        {
            hote = new ScrollViewer { Padding = new Thickness(24) };
            var w = new Window { Title = "Virex — Tarifs et matériel photovoltaïque", Content = new Grid { Background = Ui.Res("SolidBackgroundFillColorBaseBrush"), Children = { hote } } };
            w.AppWindow.Resize(new global::Windows.Graphics.SizeInt32(980, 820));
            w.Closed += (_, _) => { fenetre = null; hote = null; };
            fenetre = w;
        }
        Remplir();
        fenetre.Activate();
    }

    /// Le calcul a changé : si la fenêtre est ouverte, elle suit.
    public static void Suivre(int nb, double puissancePanneau, int portiques = 0)
    {
        if (fenetre == null || (nb == panneaux && puissancePanneau == puissance && portiques == portiquesO)) return;
        panneaux = nb; puissance = puissancePanneau; portiquesO = portiques; Remplir();
    }

    internal static FrameworkElement Contenu(int nb, double puissancePanneau, int portiques = 0)
    {
        var e = MaterielPV.estimer(nb, puissancePanneau, portiques);
        var pile = new StackPanel { Spacing = 12, MaxWidth = 920, HorizontalAlignment = HorizontalAlignment.Left };
        pile.Children.Add(Ui.Text("Tarifs et matériel", 24, bold: true));
        pile.Children.Add(Ui.Text($"{e.Panneaux} panneau(x) de {Fmt.n(puissancePanneau, 0)} Wc, soit {Fmt.n(e.PuissanceKWc, 2)} kWc (nombre de panneaux du calcul).", 14));
        // Total
        var total = new StackPanel { Spacing = 4 };
        total.Children.Add(Ui.Text("Approximation du prix total (hors taxes)", 13, color: Ui.Secondaire));
        total.Children.Add(Ui.Text(e.Lignes.Count == 0 ? "—" : $"{Euros(e.TotalBas)} à {Euros(e.TotalHaut)}", 26, bold: true));
        if (e.Lignes.Count > 0) total.Children.Add(Ui.Text($"soit {Fmt.n(e.ParWcBas, 2)} à {Fmt.n(e.ParWcHaut, 2)} € HT par Wc", 13, color: Ui.Secondaire));
        pile.Children.Add(Ui.Card(total));

        // Liste du matériel, rangée par poste
        var grille = new Grid { ColumnSpacing = 14, RowSpacing = 6 };
        foreach (var largeur in new[] { 1.0, 4.2, 1.1, 2.2 }) grille.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(largeur, GridUnitType.Star) });
        int ligne = 0;
        void Case(UIElement el, int col) { Grid.SetRow((FrameworkElement)el, ligne); Grid.SetColumn((FrameworkElement)el, col); grille.Children.Add(el); }
        grille.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Case(Ui.Text("Poste", 13, bold: true), 0); Case(Ui.Text("Matériel", 13, bold: true), 1); Case(Ui.Text("Quantité", 13, bold: true), 2); Case(Ui.Text("Prix (€ HT)", 13, bold: true), 3);
        string? poste = null;
        foreach (var l in e.Lignes)
        {
            ligne++; grille.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Case(Ui.Text(l.Poste == poste ? "" : l.Poste, 13, color: Ui.Secondaire), 0); poste = l.Poste;
            var d = Ui.Text(l.Designation + (l.Remarque.Length > 0 ? $" ({l.Remarque})" : ""), 13); d.TextWrapping = TextWrapping.Wrap;
            Case(d, 1);
            Case(Ui.Text($"{Fmt.n(l.Quantite, l.Quantite % 1 == 0 ? 0 : 2)} {l.Unite}", 13), 2);
            Case(Ui.Text(l.PrixHaut <= 0 ? "—" : $"{Euros(l.PrixBas)} à {Euros(l.PrixHaut)}", 13), 3);
        }
        pile.Children.Add(Ui.Text("Matériel indispensable", 16, bold: true));
        pile.Children.Add(Ui.Card(grille));
        foreach (var n in e.Notes) { var t = Ui.Text("• " + n, 12, color: Ui.Secondaire); t.TextWrapping = TextWrapping.Wrap; pile.Children.Add(t); }
        return pile;
    }

    /// Encadré bien visible de la page : prix approximatif en grand, principaux matériels, bouton vers la liste complète.
    internal static FrameworkElement Resume(int nb, double puissancePanneau, Action ouvrir, int portiques = 0)
    {
        var e = MaterielPV.estimer(nb, puissancePanneau, portiques);
        var cuivre = new SolidColorBrush(global::Windows.UI.Color.FromArgb(255, 176, 122, 74));
        var pile = new StackPanel { Spacing = 8 };
        pile.Children.Add(Ui.Text("💶 Prix approximatif et matériel indispensable", 18, bold: true));
        pile.Children.Add(Ui.Text(e.Lignes.Count == 0 ? "Aucun panneau dans le calcul." : $"{Euros(e.TotalBas)} à {Euros(e.TotalHaut)} HT", 30, bold: true, color: cuivre));
        if (e.Lignes.Count > 0)
        {
            pile.Children.Add(Ui.Text($"{e.Panneaux} panneau(x), {Fmt.n(e.PuissanceKWc, 2)} kWc — {Fmt.n(e.ParWcBas, 2)} à {Fmt.n(e.ParWcHaut, 2)} € HT par Wc, matériel et pose. Indicatif, à vérifier sur devis.", 13));
            var liste = new StackPanel { Spacing = 3 };
            foreach (var l in e.Lignes.Where(x => x.Poste is not ("Pose" or "Démarches")).Take(8))
                liste.Children.Add(Ui.Text($"• {Fmt.n(l.Quantite, l.Quantite % 1 == 0 ? 0 : 2)} {l.Unite} — {l.Designation}", 14));
            pile.Children.Add(liste);
        }
        var bouton = new Button { Content = "📋 Voir la liste complète et le détail des prix", Style = (Style)Application.Current.Resources["AccentButtonStyle"], FontSize = 15, Padding = new Thickness(16, 8, 16, 8) };
        bouton.Click += (_, _) => ouvrir();
        pile.Children.Add(bouton);
        return new Border { Child = pile, Padding = new Thickness(18), CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(2), BorderBrush = cuivre,
                            Background = new SolidColorBrush(global::Windows.UI.Color.FromArgb(40, 176, 122, 74)) };
    }

    static void Remplir() { if (hote != null) hote.Content = Contenu(panneaux, puissance, portiquesO); }

    static string Euros(double v) => Fmt.n(v < 100 ? Math.Round(v) : Math.Round(v / 10) * 10, 0) + " €";
}
