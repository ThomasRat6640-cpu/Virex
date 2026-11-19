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
    /// Valeurs saisies en ce moment (copie).
    public Dictionary<string, Value> Valeurs => new(values);
    readonly Dictionary<string, FrameworkElement> lignes = new();
    readonly List<(Expander groupe, List<Field> champs)> groupes = [];
    readonly StackPanel resultats = new() { Spacing = 14, Padding = new Thickness(8, 0, 28, 32) };
    readonly Grid racine = new();
    readonly ScrollViewer zoneFormulaire, zoneResultats;
    bool pret;
    readonly MainWindow fenetre;
    Project? projet;
    SavedCalc? enregistre;
    readonly StackPanel messages = new() { Spacing = 6 };
    readonly Button boutonEnregistrer = new();
    readonly Button boutonDupliquer = new() { Content = "Dupliquer (variante)" };

    /// `projet` et `enregistre` : calcul rouvert depuis un projet, avec ses valeurs.
    /// `depart` : valeurs à remettre dans les champs (page redessinée après un changement d'affichage).
    public CalculatorView(Calculator calc, MainWindow fenetre, Project? projet = null, SavedCalc? enregistre = null, Dictionary<string, Value>? depart = null)
    {
        this.calc = calc;
        this.fenetre = fenetre;
        this.projet = projet;
        this.enregistre = enregistre;
        values = calc.defaults;

        // En-tête
        var entete = new StackPanel { Spacing = 4, Padding = new Thickness(28, 22, 28, 14) };
        entete.Children.Add(Ui.Text($"{Ui.Emoji(calc.category)}  {calc.category.name}", 13, color: Ui.Secondaire));
        entete.Children.Add(Ui.Text(calc.title, 26, bold: true));
        entete.Children.Add(Ui.Text(calc.summary, 14, color: Ui.Secondaire));
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };
        var pdf = new Button { Content = "Note de calcul PDF" };
        pdf.Click += async (_, _) => await NotePDF();
        Ui.Raccourci(pdf, global::Windows.System.VirtualKey.P);
        Ui.Raccourci(boutonEnregistrer, global::Windows.System.VirtualKey.S);
        boutonEnregistrer.Content = enregistre != null ? "Mettre à jour dans le projet" : "Enregistrer dans un projet";
        boutonEnregistrer.Click += async (_, _) => await Enregistrer();
        var etoile = new Button { Content = Store.EstFavori(calc.id) ? "★ Favori" : "☆ Mettre en favori" };
        etoile.Click += (_, _) => etoile.Content = Store.BasculerFavori(calc.id) ? "★ Favori" : "☆ Mettre en favori";
        actions.Children.Add(pdf);
        actions.Children.Add(boutonEnregistrer);
        actions.Children.Add(etoile);
        // Variante : copie du calcul (avec les valeurs à l'écran) dans le même projet, puis ouverture de la copie.
        // Visible dès que le calcul est enregistré dans un projet.
        boutonDupliquer.Visibility = projet != null && enregistre != null ? Visibility.Visible : Visibility.Collapsed;
        Ui.Raccourci(boutonDupliquer, global::Windows.System.VirtualKey.D);
        boutonDupliquer.Click += (_, _) =>
        {
            if (projet == null || enregistre == null) return;
            var copie = Store.Copie(enregistre);
            copie.Id = Guid.NewGuid().ToString(); copie.Title += " (variante)"; copie.Date = DateTime.Now;
            copie.Values = values.ToDictionary(kv => kv.Key, kv => StoredValue.From(kv.Value));
            Store.SaveCalc(copie, projet.Id);
            fenetre.MontrerCalculateur(calc, projet, copie);
        };
        actions.Children.Add(boutonDupliquer);
        if (projet != null && enregistre != null)
        {
            var ou = Ui.Text($"📁 {projet.Name} — {enregistre.Title} (indice {enregistre.Indice})", 12, color: Ui.Secondaire);
            ou.VerticalAlignment = VerticalAlignment.Center;
            actions.Children.Add(ou);
        }
        entete.Children.Add(actions);
        entete.Children.Add(messages);

        // Formulaire : un bloc repliable par groupe, dans l'ordre des champs
        var formulaire = new StackPanel { Spacing = 10, Padding = new Thickness(28, 0, 12, 32) };
        formulaire.Children.Add(blocCasTypes);
        ListerCasTypes();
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
        Ui.Raccourci(reinit, global::Windows.System.VirtualKey.R);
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
        if (depart != null) Appliquer(f => depart.TryGetValue(f.id, out var v) ? v : f.defaultValue);
        else if (enregistre != null) Appliquer(f => enregistre.Values.TryGetValue(f.id, out var v) ? v.ToValue() : f.defaultValue);
        else Recalculer();
        Store.TouchRecent(calc.id);
    }

    async Task NotePDF()
    {
        var ctx = await Dialogues.Note(XamlRoot, projet?.Name ?? "", enregistre?.Indice ?? "A", projet?.ClientLine ?? "", enregistre?.Comment ?? "");
        if (ctx == null) return;
        var chemin = await Fichiers.Enregistrer(fenetre, enregistre?.Title ?? calc.title, "Document PDF", ".pdf");
        if (chemin == null) return;
        messages.Children.Clear();
        try
        {
            CalcResult r;
            try { r = calc.compute(new Inputs(values, calc.fields)); }
            catch (Exception e) { r = CalcResult.failure("Erreur de calcul : " + e.Message); }
            NotePdf.Write(chemin, enregistre?.Title ?? calc.title, calc.category.name, calc.summary, NotePdf.Hypotheses(calc, values), r, calc.references, calc.limits, ctx, Store.Header);
            messages.Children.Add(Ui.Info(true, "Note de calcul enregistrée", chemin, chemin));
        }
        catch (Exception e) { messages.Children.Add(Ui.Info(false, "PDF impossible", e.Message)); }
    }

    async Task Enregistrer()
    {
        var res = await Dialogues.EnregistrerCalcul(XamlRoot, calc.title, calc.id, projet, enregistre);
        if (res == null) return;
        (projet, enregistre) = res.Value;
        enregistre.Values = values.ToDictionary(kv => kv.Key, kv => StoredValue.From(kv.Value));
        Store.SaveCalc(enregistre, projet.Id);
        boutonEnregistrer.Content = "Mettre à jour dans le projet";
        boutonDupliquer.Visibility = Visibility.Visible;
        messages.Children.Clear();
        messages.Children.Add(Ui.Info(true, "Calcul enregistré", $"« {enregistre.Title} » dans le projet « {projet.Name} »."));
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
        TextBlock? alerte = null;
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
                // Hors des bornes prévues par le cœur : on prévient sans bloquer (comme sur le Mac, la saisie reste libre).
                if (f.min != null || f.max != null)
                {
                    alerte = Ui.Text("", 12, color: Ui.StatusBrush(Status.warning));
                    alerte.Visibility = Visibility.Collapsed;
                }
                var avis = alerte;
                void Prendre(double v)
                {
                    if (avis != null)
                    {
                        bool bas = f.min != null && v < f.min, haut = f.max != null && v > f.max;
                        avis.Text = bas ? $"Valeur sous le minimum prévu ({Fmt.u(f.min!.Value, f.unit)})." : haut ? $"Valeur au-dessus du maximum prévu ({Fmt.u(f.max!.Value, f.unit)})." : "";
                        avis.Visibility = bas || haut ? Visibility.Visible : Visibility.Collapsed;
                    }
                    if (values.TryGetValue(f.id, out var avant) && avant.kind == ValueKind.number && avant.d == v) return;
                    values[f.id] = Value.number(v);
                    Recalculer();
                }
                nb.ValueChanged += (_, e) => Prendre(double.IsNaN(e.NewValue) ? f.defaultValue.asNumber : e.NewValue);
                // Recalcul à chaque touche : on écoute la zone de texte interne du champ, sans attendre Entrée.
                nb.Loaded += (_, _) =>
                {
                    if (Descendant<TextBox>(nb) is not { } zone || zone.Tag as string == "suivi") return;
                    zone.Tag = "suivi";
                    zone.TextChanged += (_, _) =>
                    {
                        string t = zone.Text.Replace(" ", "").Replace("\u00A0", "").Replace("\u202F", "").Replace(',', '.');
                        if (double.TryParse(t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) && double.IsFinite(v)) Prendre(v);
                    };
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
        if (string.IsNullOrEmpty(f.help) && alerte == null) return controle;
        var bloc = new StackPanel { Spacing = 3 };
        bloc.Children.Add(controle);
        if (!string.IsNullOrEmpty(f.help)) bloc.Children.Add(Ui.Text(f.help, 12, color: Ui.Secondaire));
        if (alerte != null) bloc.Children.Add(alerte);
        return bloc;
    }

    /// Premier élément du type voulu à l'intérieur d'un contrôle.
    static T? Descendant<T>(DependencyObject racine) where T : DependencyObject
    {
        for (int k = 0; k < VisualTreeHelper.GetChildrenCount(racine); k++)
        {
            var enfant = VisualTreeHelper.GetChild(racine, k);
            if (enfant is T trouve) return trouve;
            if (Descendant<T>(enfant) is { } plus) return plus;
        }
        return null;
    }

    void Reinitialiser() => Appliquer(f => f.defaultValue);

    // MARK: Cas types (saisies gardées par l'utilisateur pour ce calculateur)

    readonly StackPanel blocCasTypes = new() { Spacing = 6 };

    void ListerCasTypes()
    {
        blocCasTypes.Children.Clear();
        var miens = Store.D.CasTypes.Where(c => c.CalculatorId == calc.id).ToList();
        var ligne = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (miens.Count > 0)
        {
            var liste = new ComboBox { PlaceholderText = "Charger un cas type…", ItemsSource = miens.Select(c => c.Nom).ToList(), MinWidth = 200 };
            var retirer = new Button { Content = "Supprimer", IsEnabled = false };
            liste.SelectionChanged += (_, _) =>
            {
                if (liste.SelectedIndex < 0 || liste.SelectedIndex >= miens.Count) return;
                var cas = miens[liste.SelectedIndex];
                Appliquer(f => cas.Values.TryGetValue(f.id, out var v) ? v.ToValue() : f.defaultValue);
                retirer.IsEnabled = true;
            };
            retirer.Click += async (_, _) =>
            {
                if (liste.SelectedIndex < 0 || liste.SelectedIndex >= miens.Count) return;
                var cas = miens[liste.SelectedIndex];
                if (!await Dialogues.Confirmer(XamlRoot, "Supprimer ce cas type ?", $"« {cas.Nom} » sera supprimé. Cette action est définitive.", "Supprimer")) return;
                Store.D.CasTypes.RemoveAll(c => c.Id == cas.Id);
                Store.Save();
                ListerCasTypes();
            };
            ligne.Children.Add(liste);
            ligne.Children.Add(retirer);
        }
        var garder = new Button { Content = "Garder comme cas type" };
        garder.Click += async (_, _) =>
        {
            var nom = await Dialogues.Nom(XamlRoot, "Nouveau cas type", "Nom du cas type (exemple : maison 100 m², radiateurs)");
            if (nom == null) return;
            // Un cas du même nom est remplacé
            Store.D.CasTypes.RemoveAll(c => c.CalculatorId == calc.id && c.Nom == nom);
            Store.D.CasTypes.Add(new CasType { CalculatorId = calc.id, Nom = nom, Values = values.ToDictionary(kv => kv.Key, kv => StoredValue.From(kv.Value)) });
            Store.Save();
            ListerCasTypes();
        };
        ligne.Children.Add(garder);
        blocCasTypes.Children.Add(ligne);
    }

    /// Met une valeur dans chaque champ (valeurs par défaut, ou valeurs d'un calcul enregistré), puis recalcule.
    void Appliquer(Func<Field, Value> valeur)
    {
        pret = false;
        foreach (var f in calc.fields)
        {
            var v = valeur(f);
            values[f.id] = v;
            var c = lignes[f.id] is StackPanel sp ? (FrameworkElement)sp.Children[0] : lignes[f.id];
            switch (c)
            {
                case NumberBox nb: nb.Value = v.asNumber; break;
                case ComboBox cb: cb.SelectedIndex = Math.Max(0, f.choices.FindIndex(x => x.id == v.asText)); break;
                case ToggleSwitch ts: ts.IsOn = v.asBool; break;
                case TextBox tb: tb.Text = v.asText; break;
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

    void Montrer(CalcResult r) => ResultsView.Fill(resultats, r, calc.references, calc.limits, methodeEnHaut: true);
}
