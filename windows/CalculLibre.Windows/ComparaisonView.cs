// Comparaison de deux variantes d'un même calcul : saisies, résultats et vérifications côte à côte, écarts surlignés.
// Aucun calcul ici : chaque variante est calculée par le cœur (calc.compute).
using CalculLibre.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace CalculLibre.Windows;

sealed class ComparaisonView : UserControl
{
    public ComparaisonView(MainWindow fenetre, Calculator calc, Project projet, SavedCalc a, SavedCalc b)
    {
        var page = new StackPanel { Spacing = 10, Padding = new Thickness(32, 28, 32, 32), MaxWidth = 1100, HorizontalAlignment = HorizontalAlignment.Left };
        var retour = new HyperlinkButton { Content = "← " + projet.Name, Padding = new Thickness(0) };
        retour.Click += (_, _) => fenetre.MontrerProjets(projet);
        page.Children.Add(retour);
        page.Children.Add(Ui.Text("Comparaison de variantes", 28, bold: true));
        page.Children.Add(Ui.Text($"{calc.title} — les lignes surlignées diffèrent d'une variante à l'autre.", 14, color: Ui.Secondaire));

        var (va, ra) = Calculer(calc, a);
        var (vb, rb) = Calculer(calc, b);
        var ha = NotePdf.Hypotheses(calc, va).ToDictionary(h => h.Libelle, h => h.Valeur);
        var hb = NotePdf.Hypotheses(calc, vb).ToDictionary(h => h.Libelle, h => h.Valeur);

        // Saisies (champs visibles dans l'une ou l'autre variante, dans l'ordre du formulaire)
        var saisies = calc.fields.Where(f => ha.ContainsKey(f.label) || hb.ContainsKey(f.label))
                                 .Select(f => (f.label, ha.GetValueOrDefault(f.label, "—"), hb.GetValueOrDefault(f.label, "—"))).ToList();
        page.Children.Add(Tableau("Saisies", a.Title, b.Title, saisies));

        // Résultats : mêmes libellés des deux côtés
        var libelles = ra.keyResults.Select(k => k.label).Concat(rb.keyResults.Select(k => k.label)).Distinct();
        string Res(CalcResult r, string l) => r.keyResults.FirstOrDefault(k => k.label == l) is { } k ? (k.unit.Length > 0 ? $"{k.value} {k.unit}" : k.value) : "—";
        var resultats = libelles.Select(l => (l, Res(ra, l), Res(rb, l))).ToList();
        if (ra.error != null || rb.error != null) resultats.Insert(0, ("Calcul", ra.error ?? "possible", rb.error ?? "possible"));
        page.Children.Add(Tableau("Résultats", a.Title, b.Title, resultats));

        // Vérifications : valeur calculée et statut
        var checks = ra.checks.Select(c => c.label).Concat(rb.checks.Select(c => c.label)).Distinct();
        string Ver(CalcResult r, string l) => r.checks.FirstOrDefault(c => c.label == l) is { } c ? $"{c.computed} — {c.status.label()}" : "—";
        var verifs = checks.Select(l => (l, Ver(ra, l), Ver(rb, l))).ToList();
        string Global(CalcResult r) => r.error != null ? "calcul impossible" : r.globalStatus switch { Status.ok => "conforme", Status.warning => "à vérifier", Status.fail => "non conforme", _ => "indicatif" };
        verifs.Add(("Conclusion", Global(ra), Global(rb)));
        page.Children.Add(Tableau("Vérifications", a.Title, b.Title, verifs));

        Content = new ScrollViewer { Content = page };
    }

    static (Dictionary<string, Value> values, CalcResult r) Calculer(Calculator calc, SavedCalc s)
    {
        var values = calc.fields.ToDictionary(f => f.id, f => s.Values.TryGetValue(f.id, out var v) ? v.ToValue() : f.defaultValue);
        try { return (values, calc.compute(new Inputs(values, calc.fields))); }
        catch (Exception e) { return (values, CalcResult.failure("Erreur de calcul : " + e.Message)); }
    }

    /// Tableau à trois colonnes (libellé, variante A, variante B) ; une ligne dont les valeurs diffèrent est surlignée.
    static FrameworkElement Tableau(string titre, string nomA, string nomB, List<(string libelle, string a, string b)> lignes)
    {
        var bloc = new StackPanel { Spacing = 6 };
        bloc.Children.Add(Ui.Text(titre, 17, bold: true));
        var g = new Grid { ColumnSpacing = 12, RowSpacing = 2 };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
        void Ligne(int r, string l, string x, string y, bool entete, bool ecart)
        {
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            if (ecart)
            {
                var fond = new Border { Background = Ui.Res("CardBackgroundFillColorDefaultBrush"), BorderBrush = new SolidColorBrush(Sk.orange), BorderThickness = new Thickness(3, 0, 0, 0), CornerRadius = new CornerRadius(3) };
                Grid.SetRow(fond, r); Grid.SetColumnSpan(fond, 3);
                g.Children.Add(fond);
            }
            var cellules = new[] { l, x, y };
            for (int c = 0; c < 3; c++)
            {
                var t = Ui.Text(cellules[c], entete ? 13 : 14, bold: entete || (ecart && c > 0), color: entete ? Ui.Secondaire : null);
                t.TextWrapping = TextWrapping.Wrap;
                t.Margin = new Thickness(8, 4, 4, 4);
                Grid.SetRow(t, r); Grid.SetColumn(t, c);
                g.Children.Add(t);
            }
        }
        Ligne(0, "", nomA, nomB, true, false);
        for (int k = 0; k < lignes.Count; k++) Ligne(k + 1, lignes[k].libelle, lignes[k].a, lignes[k].b, false, lignes[k].a != lignes[k].b);
        int ecarts = lignes.Count(x => x.a != x.b);
        bloc.Children.Add(g);
        bloc.Children.Add(Ui.Text(ecarts == 0 ? "Aucun écart." : ecarts == 1 ? "1 ligne diffère." : $"{ecarts} lignes diffèrent.", 12, color: Ui.Secondaire));
        return Ui.Card(bloc);
    }
}
