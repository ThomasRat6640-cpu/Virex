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

    void Montrer(CalcResult r) => ResultsView.Fill(resultats, r, calc.references, calc.limits);
}
