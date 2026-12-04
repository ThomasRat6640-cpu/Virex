// Page d'un calculateur : formulaire construit à partir de Calculator.fields, résultats à partir de CalcResult.
// Aucun calcul ici : la page appelle calc.compute() du cœur à chaque changement de saisie.
using Virex.Core;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Virex.Windows;

sealed class CalculatorView : UserControl
{
    readonly Calculator calc;
    readonly Dictionary<string, Value> values;
    /// Valeurs saisies en ce moment (copie).
    public Dictionary<string, Value> Valeurs => new(values);
    readonly Dictionary<string, FrameworkElement> lignes = new();
    readonly List<(Expander groupe, List<Field> champs)> groupes = [];
    readonly StackPanel resultats = new() { Spacing = 14, Padding = new Thickness(8, 0, 28, 32) };
    /// Photovoltaïque : bande du haut (carte, 3D) et bas de page (saisie, résultats), dans une seule zone qui défile.
    Grid? bandePV, basPV;
    /// Bloc du champ « dep » (liste masquée, carte, 3D) : la carte et la 3D en sont retirées pour la bande du haut.
    StackPanel? blocCartePV;
    /// Photovoltaïque : remarques, références et limites, sous la saisie.
    StackPanel? notesPV;
    readonly Grid racine = new();
    readonly ScrollViewer zoneFormulaire, zoneResultats;
    bool pret;
    readonly MainWindow fenetre;
    Project? projet;
    SavedCalc? enregistre;
    readonly StackPanel messages = new() { Spacing = 6 };
    readonly Button boutonEnregistrer = new();
    readonly Button boutonDupliquer = new() { Content = "Dupliquer (variante)" };
    /// Carte de France à la place de la liste « Zone géographique » (calculateur photovoltaïque).
    CarteSolaireView? carte;
    /// Vue 3D d'une installation simple, sous la carte (calculateur photovoltaïque).
    Installation3D? vue3D;
    int panneauxPV, portiquesPV;
    /// Pages avec carte, vue 3D et prix : photovoltaïque, et ombrière de parking (même code, scène de parking).
    bool Ombriere => calc.id == "ab.ombriere-pv";
    bool EstPV => calc.id == "ecl.photovoltaique" || Ombriere;
    /// Inclinaison des panneaux : « tilt » au photovoltaïque, « pente » de l'ombrière.
    string ChampTilt => Ombriere ? "pente" : "tilt";
    ContentControl? resumeTarifs;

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
            var ou = Ui.Text($"📁 {projet.Name} - {enregistre.Title} (indice {enregistre.Indice})", 12, color: Ui.Secondaire);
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
            // Photovoltaïque : saisie en tableau (libellé, valeur, unité) ; les autres calculs gardent la présentation habituelle
            bool tableau = EstPV;
            var contenu = new StackPanel { Spacing = tableau ? 0 : 12 };
            int rang = 0;
            StackPanel? table = null;   // tableau du groupe : en-tête puis lignes, dans un cadre
            foreach (var f in champs)
            {
                var ligne = Champ(f);
                lignes[f.id] = ligne;
                if (tableau && f.id != "dep")
                {
                    ligne = LigneTableau(f, ligne, rang++);
                    lignes[f.id] = ligne;
                    if (table == null)
                    {
                        table = new StackPanel();
                        table.Children.Add(EnteteTableau());
                        contenu.Children.Add(new Border { Child = table, BorderBrush = Ui.Res("CardStrokeColorDefaultBrush"), BorderThickness = new Thickness(1),
                                                          CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 6, 0, 0) });
                    }
                    table.Children.Add(ligne);
                }
                else contenu.Children.Add(ligne);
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
        // Photovoltaïque : carte et vue 3D côte à côte en haut de la page, puis saisie et résultats ; toute la page défile
        if (carte != null && vue3D != null && blocCartePV is { } avecCarte)
        {
            avecCarte.Children.Remove(carte); avecCarte.Children.Remove(vue3D);
            if (resumeTarifs != null) avecCarte.Children.Remove(resumeTarifs);
            vue3D.Margin = new Thickness(0);
            Border Carte(UIElement contenu) => new()
            {
                Child = contenu, Padding = new Thickness(18), CornerRadius = new CornerRadius(10),
                Background = Ui.Res("CardBackgroundFillColorDefaultBrush"), BorderBrush = Ui.Res("CardStrokeColorDefaultBrush"), BorderThickness = new Thickness(1),
            };
            bandePV = new Grid { ColumnSpacing = 20, RowSpacing = 20, Padding = new Thickness(28, 4, 28, 20) };
            bandePV.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });   // carte plus large que la 3D
            bandePV.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            bandePV.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            bandePV.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            bandePV.Children.Add(Carte(carte));
            // Vue 3D puis, juste dessous, l'encadré prix et matériel
            var colonne3D = new StackPanel { Spacing = 0 }; colonne3D.Children.Add(vue3D); if (resumeTarifs != null) colonne3D.Children.Add(resumeTarifs);
            bandePV.Children.Add(Carte(colonne3D));
            zoneFormulaire.Content = null; zoneResultats.Content = null;
            basPV = new Grid { ColumnSpacing = 0 };
            basPV.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            basPV.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
            basPV.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            basPV.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            basPV.Children.Add(formulaire);
            notesPV = new StackPanel { Spacing = 14, Padding = new Thickness(28, 0, 12, 32) };
            formulaire.Padding = new Thickness(28, 0, 12, 12);
            var gauche = new StackPanel();
            basPV.Children.Remove(formulaire);
            gauche.Children.Add(formulaire); gauche.Children.Add(notesPV);
            basPV.Children.Insert(0, gauche);
            basPV.Children.Add(resultats);
            var page = new StackPanel();
            page.Children.Add(bandePV);
            page.Children.Add(basPV);
            zoneFormulaire.Content = page;
            zoneResultats.Visibility = Visibility.Collapsed;
        }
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
            var hypotheses = NotePdf.Hypotheses(calc, values);
            // Photovoltaïque : adresse tapée sous la carte, bâtiment retenu et pose sur le toit, en tête des données d'entrée
            if (carte?.Adresse is { } adresse)
            {
                var site = new List<Hypothese> { new("Site", "Adresse du projet", adresse.libelle) };
                if (carte.BatimentRetenu is { } bat)
                    site.Add(new("Site", bat.usage.StartsWith("Dessiné") ? "Bâtiment (dessiné sur la photo aérienne)" : "Bâtiment (BD TOPO de l'IGN)",
                                 $"{Fmt.n(bat.surface, 0)} m² au sol, {Fmt.n(bat.hauteur, 1)} m de haut"));
                if (vue3D?.PoseSurToit is { Length: > 0 } pose) site.Add(new("Site", "Panneaux sur le toit (vue 3D)", pose));
                hypotheses.InsertRange(0, site);
            }
            NotePdf.Write(chemin, enregistre?.Title ?? calc.title, calc.category.name, calc.summary, hypotheses, r, calc.references, calc.limits, ctx, Store.Header);
            messages.Children.Add(Ui.Info(true, "Note de calcul enregistrée", chemin, chemin));
            // Émission (V-09) : les octets exportés sont archivés et ajoutés à l'historique du calcul, s'il est enregistré dans une affaire
            if (projet != null && enregistre != null && Store.Project(projet.Id)?.Calcs.Any(c => c.Id == enregistre.Id) == true)
            {
                byte[]? octets = null; string? relecture = null;
                try { octets = File.ReadAllBytes(chemin); } catch (Exception ex) { relecture = ex.Message; }   // l'export a réussi : ne pas dire « PDF impossible »
                var (emission, erreur) = octets == null ? ((Emission?)null, $"relecture du PDF impossible : {relecture}")
                    : Store.Emettre(octets, Dossier.Figer(r), Dossier.Statut(r), enregistre.Title.Length > 0 ? enregistre.Title : calc.title,
                                    ctx.Indice, values.ToDictionary(kv => kv.Key, kv => StoredValue.From(kv.Value)), ctx.Comment, enregistre.Id, projet.Id);
                messages.Children.Add(emission != null
                    ? Ui.Info(true, "Émission enregistrée", $"Indice {emission.Indice}, le {emission.Date:dd/MM/yyyy HH:mm} : la note de projet reprendra ce PDF.")
                    : Ui.Info(false, "Émission non enregistrée", $"La note est exportée, mais son émission n'est pas enregistrée ({erreur})."));
            }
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
        if (basPV != null && bandePV != null)
        {
            // Photovoltaïque : une seule zone qui défile ; carte et 3D côte à côte si la fenêtre est large (sinon l'une sous l'autre)
            Grid.SetRow(zoneFormulaire, 1); Grid.SetColumn(zoneFormulaire, 0); Grid.SetColumnSpan(zoneFormulaire, 2);
            racine.RowDefinitions[2].Height = new GridLength(0);
            bool cote = ActualWidth == 0 || ActualWidth >= 1100;
            var (c0, c1) = (bandePV.Children[0] as FrameworkElement, bandePV.Children[1] as FrameworkElement);
            Grid.SetColumn(c0, 0); Grid.SetRow(c0, 0); Grid.SetColumnSpan(c0, cote ? 1 : 2);
            Grid.SetColumn(c1, cote ? 1 : 0); Grid.SetRow(c1, cote ? 0 : 1); Grid.SetColumnSpan(c1, cote ? 1 : 2);
            Grid.SetColumn(resultats, large ? 1 : 0); Grid.SetRow(resultats, large ? 0 : 1); Grid.SetColumnSpan(resultats, large ? 1 : 2);
            Grid.SetColumnSpan((FrameworkElement)basPV.Children[0], large ? 1 : 2);
            resultats.Padding = large ? new Thickness(8, 0, 28, 32) : new Thickness(28, 12, 28, 32);
            return;
        }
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
                if (EstPV && f.id == "dep")
                {
                    // Carte des départements à la place de la liste ; la liste reste le premier enfant (masquée) :
                    // « Valeurs par défaut » et les calculs enregistrés la remplissent comme avant
                    cb.Visibility = Visibility.Collapsed;
                    // L'adresse tapée sous la carte pose une épingle et donne le bâtiment réel à la vue 3D
                    // Un clic sur un département ou un pays remet la région à vide ; une région choisit son pays et sa région
                    carte = new CarteSolaireView(code => { values["region"] = Value.text(""); cb.SelectedIndex = Math.Max(0, f.choices.FindIndex(c => c.id == code)); Recalculer(); },
                                                 (adresse, batiment) => vue3D?.MettreBatiment(adresse, batiment),
                                                 (pays, region) => Appliquer(x => x.id == "dep" ? Value.text(pays) : x.id == "region" ? Value.text(region) : values[x.id]), parking: Ombriere);
                    carte.ParkingPose = (_, _) => Recalculer();
                    var avecCarte = new StackPanel { Spacing = 6 };
                    blocCartePV = avecCarte;
                    avecCarte.Children.Add(cb);
                    avecCarte.Children.Add(carte);
                    vue3D = new Installation3D { Margin = new Thickness(0, 10, 0, 0) };
                    // Bouton de la vue 3D : reprendre l'orientation du toit réel dans le calcul
                    vue3D.OrientationDuToit = o => Appliquer(x => x.id == "orient" ? Value.text(o) : values[x.id]);
                    // Toit plein : puissance visée ramenée à ce qui tient (arrondie vers le bas au centième de kWc, pour que le calcul trouve ce nombre)
                    if (!Ombriere) vue3D.LimiterPanneaux = n => Appliquer(x => x.id == "pvise" ? Value.number(Math.Floor(n * values["pu"].asNumber / 10) / 100) : values[x.id]);
                    avecCarte.Children.Add(vue3D);
                    // Fenêtre à part : matériel indispensable et approximation des prix, selon le nombre de panneaux du calcul
                    // Bien en vue sous la vue 3D : prix approximatif et principaux matériels, mis à jour à chaque calcul
                    resumeTarifs = new ContentControl { Margin = new Thickness(0, 12, 0, 0), HorizontalContentAlignment = HorizontalAlignment.Stretch,
                                                        HorizontalAlignment = HorizontalAlignment.Stretch };
                    avecCarte.Children.Add(resumeTarifs);
                    return avecCarte;
                }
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

    /// Saisie dans un champ du tableau (photovoltaïque) : le contrôle lui-même, la ligne étant une grille.
    readonly Dictionary<string, FrameworkElement> controles = new();

    /// En-tête du tableau de saisie : Paramètre, Valeur, Unité (mêmes colonnes que les lignes).
    static Grid EnteteTableau()
    {
        var g = new Grid { Padding = new Thickness(10, 6, 10, 6), ColumnSpacing = 10, Background = Ui.Res("SubtleFillColorTertiaryBrush") };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star), MinWidth = 120 });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 110, MaxWidth = 220 });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 28 });
        foreach (var (texte, col) in new[] { ("Paramètre", 0), ("Valeur", 1), ("Unité", 2) })
        {
            var t = Ui.Text(texte, 12, bold: true, color: Ui.Secondaire);
            Grid.SetColumn(t, col);
            g.Children.Add(t);
        }
        return g;
    }

    /// Ligne du tableau de saisie : libellé (et aide en petit) à gauche, valeur au milieu, unité à droite ; une ligne sur deux teintée.
    FrameworkElement LigneTableau(Field f, FrameworkElement element, int rang)
    {
        var controle = element;
        if (element is StackPanel bloc && bloc.Children.Count > 0 && bloc.Children[0] is FrameworkElement premier) { bloc.Children.Clear(); controle = premier; }
        switch (controle)
        {
            case NumberBox nb: nb.Header = null; break;
            case ComboBox cb: cb.Header = null; break;
            case ToggleSwitch ts: ts.Header = null; break;
            case TextBox tb: tb.Header = null; break;
        }
        controles[f.id] = controle;
        controle.HorizontalAlignment = HorizontalAlignment.Stretch;
        controle.VerticalAlignment = VerticalAlignment.Center;
        var grille = new Grid { Padding = new Thickness(10, 6, 10, 6), ColumnSpacing = 10, MinHeight = 44,
                                Background = rang % 2 == 1 ? Ui.Res("SubtleFillColorSecondaryBrush") : null, CornerRadius = new CornerRadius(4) };
        grille.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star), MinWidth = 120 });
        grille.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 110, MaxWidth = 220 });
        grille.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 28 });
        var libelle = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2 };
        libelle.Children.Add(Ui.Text(f.label, 14));
        if (!string.IsNullOrEmpty(f.help)) libelle.Children.Add(Ui.Text(f.help, 11, color: Ui.Secondaire));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(controle, f.label);
        var unite = Ui.Text(f.unit, 13, color: Ui.Secondaire);
        unite.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(controle, 1); Grid.SetColumn(unite, 2);
        grille.Children.Add(libelle); grille.Children.Add(controle); grille.Children.Add(unite);
        return grille;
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
            var c = controles.TryGetValue(f.id, out var ct) ? ct : lignes[f.id] is StackPanel sp ? (FrameworkElement)sp.Children[0] : lignes[f.id];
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
                // Photovoltaïque : pas de « Zone géographique », le lieu vient du département ou de l'adresse choisis sur la carte
                bool v = calc.isVisible(f, saisie) && !(EstPV && f.id is "zone" or "region");   // la carte les remplace
                lignes[f.id].Visibility = v ? Visibility.Visible : Visibility.Collapsed;
                unVisible |= v;
            }
            groupe.Visibility = unVisible ? Visibility.Visible : Visibility.Collapsed;
        }
        carte?.Mettre(values["dep"].asText, values["orient"].asText, values[ChampTilt].asNumber, values["region"].asText);
        CalcResult r;
        try { r = calc.compute(saisie); }
        catch (Exception e) { r = CalcResult.failure("Erreur de calcul : " + e.Message); }
        if (vue3D != null)
        {
            // Le nombre de panneaux est celui que donne le calcul (cœur)
            var nb = r.keyResults.FirstOrDefault(k => k.label == "Nombre de panneaux")?.value ?? "0";
            // Lieu : le département choisi sur la carte (sa latitude donne la hauteur du soleil)
            var dep = CarteSolaire.departements.FirstOrDefault(d => d.code == values["dep"].asText);
            panneauxPV = int.TryParse(new string(nb.Where(char.IsDigit).ToArray()), out var n) ? n : 0;
            var np = r.keyResults.FirstOrDefault(k => k.label == "Nombre de portiques")?.value ?? "0";
            portiquesPV = Ombriere && int.TryParse(new string(np.Where(char.IsDigit).ToArray()), out var npp) ? npp : 0;
            if (Ombriere)
                vue3D.MettreParking((int)values["places"].asNumber, (int)values["rangees"].asNumber, values["hp"].asNumber, values["lc"].asNumber, values["e"].asNumber, values["pente"].asNumber, values["orient"].asText,
                                    panneauxPV, values["su"].asNumber, carte?.LieuParking is { } lp ? $"Parking à {Fmt.n(lp.lat, 2)}° N" + (dep != null ? $", {dep.nom} ({dep.code})" : "") : dep != null ? $"{dep.nom} ({dep.code})" : "",
                                    carte?.LieuParking?.lat ?? dep?.lat ?? 0, carte?.LieuParking);
            else vue3D.Mettre(values["orient"].asText, values[ChampTilt].asNumber, panneauxPV, values["su"].asNumber,
                         dep != null ? $"{dep.nom} ({dep.code})" : "", dep?.lat ?? 0);
            TarifsPV.Suivre(panneauxPV, values["pu"].asNumber, portiquesPV);
            if (resumeTarifs != null) { double pu = values["pu"].asNumber; int nbP = panneauxPV, nPo = portiquesPV; resumeTarifs.Content = TarifsPV.Resume(nbP, pu, () => TarifsPV.Ouvrir(nbP, pu, nPo), nPo); }
        }
        Montrer(r);
    }

    void Montrer(CalcResult r)
    {
        ResultsView.Fill(resultats, r, calc.references, calc.limits, methodeEnHaut: true);
        if (notesPV != null) DeplacerNotes(r);
    }

    /// Photovoltaïque : Remarques, Références et Limites de validité passent sous la saisie (colonne de gauche),
    /// pour que les deux colonnes finissent à peu près à la même hauteur. Ce sont les derniers blocs avant la mention de bas de page.
    void DeplacerNotes(CalcResult r)
    {
        notesPV!.Children.Clear();
        int n = (r.notes.Count > 0 ? 1 : 0) + (calc.references.Count > 0 ? 1 : 0) + (calc.limits.Count > 0 ? 1 : 0);
        int debut = resultats.Children.Count - 1 - n;
        if (n == 0 || debut < 0) return;
        var blocs = Enumerable.Range(debut, n).Select(k => resultats.Children[k]).ToList();
        foreach (var b in blocs) { resultats.Children.Remove(b); notesPV.Children.Add(b); }
    }
}
