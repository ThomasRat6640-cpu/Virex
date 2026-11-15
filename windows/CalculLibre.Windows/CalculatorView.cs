// Page d'un calculateur : formulaire construit à partir de Calculator.fields, résultats à partir de CalcResult.
// Aucun calcul ici : la page appelle calc.compute() du cœur à chaque changement de saisie.
using CalculLibre.Core;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace CalculLibre.Windows;

sealed class CalculatorView : UserControl
{
    readonly Calculator calc;
    readonly Dictionary<string, Value> values;
    readonly Dictionary<string, FrameworkElement> lignes = new();
    readonly List<(Expander groupe, List<Field> champs)> groupes = [];
    readonly StackPanel resultats = new() { Spacing = 14, Padding = new Thickness(8, 0, 28, 32) };
    readonly Grid racine = new();
    readonly ScrollViewer zoneFormulaire, zoneResultats;
    bool pret;

    public CalculatorView(Calculator calc)
    {
        this.calc = calc;
        values = calc.defaults;

        // En-tête
        var entete = new StackPanel { Spacing = 4, Padding = new Thickness(28, 22, 28, 14) };
        entete.Children.Add(Ui.Text($"{Ui.Emoji(calc.category)}  {calc.category.name}", 13, color: Ui.Secondaire));
        entete.Children.Add(Ui.Text(calc.title, 26, bold: true));
        entete.Children.Add(Ui.Text(calc.summary, 14, color: Ui.Secondaire));

        // Formulaire : un bloc repliable par groupe, dans l'ordre des champs
        var formulaire = new StackPanel { Spacing = 10, Padding = new Thickness(28, 0, 12, 32) };
        foreach (var nom in calc.fields.Select(f => f.group).Distinct())
        {
            var champs = calc.fields.Where(f => f.group == nom).ToList();
            var contenu = new StackPanel { Spacing = 12 };
            foreach (var f in champs)
            {
                var ligne = Champ(f);
                lignes[f.id] = ligne;
                contenu.Children.Add(ligne);
            }
            var groupe = new Expander
            {
                Header = nom,
                Content = contenu,
                IsExpanded = !calc.collapsedGroups.Contains(nom),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            groupes.Add((groupe, champs));
            formulaire.Children.Add(groupe);
        }
        var reinit = new Button { Content = "Valeurs par défaut" };
        reinit.Click += (_, _) => Reinitialiser();
        formulaire.Children.Add(reinit);

        zoneFormulaire = new ScrollViewer { Content = formulaire };
        zoneResultats = new ScrollViewer { Content = resultats };
        racine.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        racine.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        racine.RowDefinitions.Add(new RowDefinition { Height = new GridLength(0) });
        racine.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        racine.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
        Grid.SetColumnSpan(entete, 2);
        racine.Children.Add(entete);
        racine.Children.Add(zoneFormulaire);
        racine.Children.Add(zoneResultats);
        Disposer(large: true);
        SizeChanged += (_, e) => Disposer(e.NewSize.Width >= 900);
        Content = racine;

        pret = true;
        Recalculer();
    }

    /// Deux colonnes sur un écran large, formulaire au-dessus des résultats sinon.
    void Disposer(bool large)
    {
        Grid.SetRow(zoneFormulaire, 1); Grid.SetColumn(zoneFormulaire, 0);
        Grid.SetColumnSpan(zoneFormulaire, large ? 1 : 2);
        Grid.SetRow(zoneResultats, large ? 1 : 2); Grid.SetColumn(zoneResultats, large ? 1 : 0);
        Grid.SetColumnSpan(zoneResultats, large ? 1 : 2);
        racine.RowDefinitions[2].Height = large ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        resultats.Padding = large ? new Thickness(8, 0, 28, 32) : new Thickness(28, 12, 28, 32);
    }

    // MARK: Formulaire

    FrameworkElement Champ(Field f)
    {
        FrameworkElement controle;
        switch (f.kind)
        {
            case FieldKind.number:
                var nb = new NumberBox
                {
                    Header = f.unit.Length > 0 ? $"{f.label} ({f.unit})" : f.label,
                    Value = f.defaultValue.asNumber,
                    SmallChange = f.step ?? 1,
                    LargeChange = (f.step ?? 1) * 10,
                    SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                };
                nb.ValueChanged += (_, e) =>
                {
                    values[f.id] = Value.number(double.IsNaN(e.NewValue) ? f.defaultValue.asNumber : e.NewValue);
                    Recalculer();
                };
                controle = nb;
                break;
            case FieldKind.choice:
                var cb = new ComboBox
                {
                    Header = f.label,
                    ItemsSource = f.choices.Select(c => c.label).ToList(),
                    SelectedIndex = Math.Max(0, f.choices.FindIndex(c => c.id == f.defaultValue.asText)),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                };
                cb.SelectionChanged += (_, _) =>
                {
                    if (cb.SelectedIndex < 0 || cb.SelectedIndex >= f.choices.Count) return;
                    values[f.id] = Value.text(f.choices[cb.SelectedIndex].id);
                    Recalculer();
                };
                controle = cb;
                break;
            case FieldKind.toggle:
                var ts = new ToggleSwitch { Header = f.label, IsOn = f.defaultValue.asBool, OnContent = "Oui", OffContent = "Non" };
                ts.Toggled += (_, _) => { values[f.id] = Value.@bool(ts.IsOn); Recalculer(); };
                controle = ts;
                break;
            default:
                var tb = new TextBox { Header = f.label, Text = f.defaultValue.asText, HorizontalAlignment = HorizontalAlignment.Stretch };
                tb.TextChanged += (_, _) => { values[f.id] = Value.text(tb.Text); Recalculer(); };
                controle = tb;
                break;
        }
        if (string.IsNullOrEmpty(f.help)) return controle;
        var bloc = new StackPanel { Spacing = 3 };
        bloc.Children.Add(controle);
        bloc.Children.Add(Ui.Text(f.help, 12, color: Ui.Secondaire));
        return bloc;
    }

    void Reinitialiser()
    {
        pret = false;
        foreach (var f in calc.fields)
        {
            values[f.id] = f.defaultValue;
            var c = lignes[f.id] is StackPanel sp ? (FrameworkElement)sp.Children[0] : lignes[f.id];
            switch (c)
            {
                case NumberBox nb: nb.Value = f.defaultValue.asNumber; break;
                case ComboBox cb: cb.SelectedIndex = Math.Max(0, f.choices.FindIndex(x => x.id == f.defaultValue.asText)); break;
                case ToggleSwitch ts: ts.IsOn = f.defaultValue.asBool; break;
                case TextBox tb: tb.Text = f.defaultValue.asText; break;
            }
        }
        pret = true;
        Recalculer();
    }

    // MARK: Calcul et résultats

    void Recalculer()
    {
        if (!pret) return;
        var saisie = new Inputs(values, calc.fields);
        foreach (var (groupe, champs) in groupes)
        {
            bool unVisible = false;
            foreach (var f in champs)
            {
                bool v = calc.isVisible(f, saisie);
                lignes[f.id].Visibility = v ? Visibility.Visible : Visibility.Collapsed;
                unVisible |= v;
            }
            groupe.Visibility = unVisible ? Visibility.Visible : Visibility.Collapsed;
        }
        CalcResult r;
        try { r = calc.compute(saisie); }
        catch (Exception e) { r = CalcResult.failure("Erreur de calcul : " + e.Message); }
        Montrer(r);
    }

    void Montrer(CalcResult r)
    {
        resultats.Children.Clear();
        if (r.error != null)
        {
            resultats.Children.Add(new InfoBar { IsOpen = true, IsClosable = false, Severity = InfoBarSeverity.Error, Title = "Calcul impossible", Message = r.error });
            return;
        }

        // Résultats clés : les principaux en grand, les autres en liste
        foreach (var k in r.keyResults.Where(k => k.highlight))
        {
            var bloc = new StackPanel { Spacing = 2 };
            bloc.Children.Add(Ui.Text(k.label, 13, color: Ui.Secondaire));
            var valeur = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            valeur.Children.Add(Ui.Text(k.value, k.value.Length > 14 ? 26 : 38, bold: true));
            if (k.unit.Length > 0)
            {
                var unite = Ui.Text(k.unit, 17, color: Ui.Secondaire);
                unite.VerticalAlignment = VerticalAlignment.Bottom;
                unite.Margin = new Thickness(0, 0, 0, 6);
                valeur.Children.Add(unite);
            }
            bloc.Children.Add(valeur);
            if (r.checks.Count > 0)
            {
                var badge = Ui.Badge(r.globalStatus);
                badge.Margin = new Thickness(0, 6, 0, 0);
                bloc.Children.Add(badge);
            }
            resultats.Children.Add(Ui.Card(bloc, 18));
        }
        var autres = r.keyResults.Where(k => !k.highlight).ToList();
        if (autres.Count > 0)
        {
            var g = Grille(2);
            foreach (var k in autres)
                Ligne(g, [Ui.Text(k.label, 13, color: Ui.Secondaire), Ui.Text(k.unit.Length > 0 ? $"{k.value} {k.unit}" : k.value, 14, bold: true)]);
            resultats.Children.Add(Ui.Card(g));
        }

        if (r.checks.Count > 0)
        {
            resultats.Children.Add(Titre("Vérifications"));
            var g = Grille(4, [3, 2, 2, 0]);
            Ligne(g, [Ui.Text("Vérification", 12, color: Ui.Secondaire), Ui.Text("Calculé", 12, color: Ui.Secondaire), Ui.Text("Limite", 12, color: Ui.Secondaire), Ui.Text("Statut", 12, color: Ui.Secondaire)]);
            foreach (var c in r.checks)
                Ligne(g, [Ui.Text(c.label, 13), Ui.Text(c.computed, 13, bold: true), Ui.Text(c.limit, 13), Ui.Badge(c.status)]);
            resultats.Children.Add(Ui.Card(g));
        }

        foreach (var c in r.charts)
        {
            resultats.Children.Add(Titre(c.title));
            var bloc = new StackPanel { Spacing = 4 };
            foreach (var p in c.points)
            {
                double w = p.w / 1000, hr = Math.Min(100, Psy.hr(p.t, w, c.pressure));
                bloc.Children.Add(Ui.Text($"{p.label} : {Fmt.n(p.t, 1)} °C — HR {Fmt.n(hr, 0)} % — W {Fmt.n(p.w, 2)} g/kg — h {Fmt.n(Psy.h(p.t, w), 1)} kJ/kg", 13));
            }
            bloc.Children.Add(Ui.Text("Le tracé du diagramme de l'air humide n'est pas encore disponible sur Windows.", 12, color: Ui.Secondaire));
            resultats.Children.Add(Ui.Card(bloc));
        }
        foreach (var f in r.figures)
        {
            resultats.Children.Add(Titre(f.title));
            var bloc = new StackPanel { Spacing = 4 };
            foreach (var l in f.legend) bloc.Children.Add(Ui.Text(l, 13));
            bloc.Children.Add(Ui.Text("Le dessin de ce schéma n'est pas encore disponible sur Windows.", 12, color: Ui.Secondaire));
            resultats.Children.Add(Ui.Card(bloc));
        }

        foreach (var t in r.tables)
        {
            resultats.Children.Add(Titre(t.title));
            int n = Math.Max(t.headers.Count, t.rows.Count > 0 ? t.rows.Max(x => x.Count) : 0);
            if (n == 0) continue;
            var g = Grille(n);
            Ligne(g, t.headers.Select(h => (FrameworkElement)Ui.Text(h, 12, bold: true, color: Ui.Secondaire)).ToList());
            for (int k = 0; k < t.rows.Count; k++)
                Ligne(g, t.rows[k].Select(x => (FrameworkElement)Ui.Text(x, 13, bold: k == t.highlightRow)).ToList(), surligne: k == t.highlightRow);
            resultats.Children.Add(Ui.Card(g, 10));
        }

        if (r.steps.Count > 0)
        {
            resultats.Children.Add(Titre("Justification"));
            var bloc = new StackPanel { Spacing = 14 };
            foreach (var s in r.steps)
            {
                var etape = new StackPanel { Spacing = 2 };
                etape.Children.Add(Ui.Text(s.label, 13, bold: true));
                if (s.formula.Length > 0) etape.Children.Add(Ui.Text(s.formula, 13, mono: true));
                if (s.substituted.Length > 0) etape.Children.Add(Ui.Text(s.substituted, 13, color: Ui.Secondaire, mono: true));
                if (s.result.Length > 0) etape.Children.Add(Ui.Text("→ " + s.result, 13, bold: true, mono: true));
                bloc.Children.Add(etape);
            }
            resultats.Children.Add(Ui.Card(bloc));
        }

        if (r.notes.Count > 0) resultats.Children.Add(Liste("Remarques", r.notes));
        if (calc.references.Count > 0) resultats.Children.Add(Liste("Références", calc.references));
        if (calc.limits.Count > 0) resultats.Children.Add(Liste("Limites de validité", calc.limits));
        resultats.Children.Add(Ui.Text("Aide au dimensionnement, sous la responsabilité de l'utilisateur. " + Credits.line + ".", 11, color: Ui.Secondaire));
    }

    static TextBlock Titre(string s)
    {
        var t = Ui.Text(s, 17, bold: true);
        t.Margin = new Thickness(2, 8, 0, -4);
        return t;
    }

    static FrameworkElement Liste(string titre, List<string> lignes)
    {
        var bloc = new StackPanel { Spacing = 6 };
        bloc.Children.Add(Ui.Text(titre, 14, bold: true));
        foreach (var l in lignes) bloc.Children.Add(Ui.Text("• " + l, 13, color: Ui.Secondaire));
        return Ui.Card(bloc);
    }

    /// Grille de n colonnes ; `poids` : largeur relative de chaque colonne (0 = largeur du contenu).
    static Grid Grille(int n, double[]? poids = null)
    {
        var g = new Grid { ColumnSpacing = 12 };
        for (int k = 0; k < n; k++)
        {
            double p = poids != null && k < poids.Length ? poids[k] : 1;
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = p == 0 ? GridLength.Auto : new GridLength(p, GridUnitType.Star) });
        }
        return g;
    }

    static void Ligne(Grid g, List<FrameworkElement> cellules, bool surligne = false)
    {
        int row = g.RowDefinitions.Count;
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        if (surligne)
        {
            var fond = new Border { Background = new SolidColorBrush(ColorHelper.FromArgb(46, 0, 120, 212)), CornerRadius = new CornerRadius(4), Margin = new Thickness(-6, 0, -6, 0) };
            Grid.SetRow(fond, row);
            Grid.SetColumnSpan(fond, Math.Max(1, g.ColumnDefinitions.Count));
            g.Children.Add(fond);
        }
        for (int k = 0; k < cellules.Count && k < g.ColumnDefinitions.Count; k++)
        {
            var c = cellules[k];
            c.Margin = new Thickness(0, 5, 0, 5);
            c.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetRow(c, row);
            Grid.SetColumn(c, k);
            g.Children.Add(c);
        }
    }
}
