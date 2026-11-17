// Schémas électriques, câblage de chaufferie. L'écran tient en trois gestes :
//   1. ajouter les appareils (une case de recherche, des boutons pour les plus courants, ou l'import d'un plan) ;
//   2. régler chaque ligne du tableau (repère, référence du catalogue, régulateur) ;
//   3. lire le câblage dessiné dessous, et l'exporter.
// Le catalogue complet, les références personnelles et le réglage de l'IA sont repliés en bas de page.
// Aucun calcul ici : types, catalogue, câblage et lecture des repères viennent du cœur (Cablage).
using CalculLibre.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace CalculLibre.Windows;

sealed class CablageView : UserControl
{
    internal static readonly string[] exemples =
    [
        "Chaudière gaz 24 kW, 2 circuits radiateurs, 1 circuit plancher chauffant, ballon ECS",
        "Pompe à chaleur 12 kW, plancher chauffant, bouteille de découplage, ballon ECS",
        "Chauffe-eau solaire 4 m2 avec ballon et appoint électrique",
    ];

    /// Les appareils les plus courants, proposés en boutons sous la recherche.
    static readonly string[] courants = ["sonde", "sondeExt", "pompe", "vanne3V", "chaudiere", "pac", "aquastat", "thermostat"];

    /// Proposition de la case de recherche : un type d'appareil, ou un matériel précis du catalogue.
    /// Une classe et non un record : deux propositions identiques restent deux objets distincts, sinon choisir deux fois
    /// le même article dans la liste ne déclenche pas le second ajout.
    sealed class Proposition(CablageType type, CablageReference? reference)
    {
        public CablageType type { get; } = type;
        public CablageReference? reference { get; } = reference;
        public override string ToString() => reference == null ? $"＋ {type.nom}" : $"＋ {reference.libelle}  ·  {type.nom}";
    }

    readonly MainWindow fenetre;
    readonly StackPanel liste = new() { Spacing = 4 };
    readonly StackPanel mesReferences = new() { Spacing = 6 };
    readonly StackPanel choix = new() { Spacing = 4 };
    readonly StackPanel sortie = new() { Spacing = 14 };
    readonly StackPanel etat = new() { Spacing = 6 };
    readonly Button importer = new() { Content = "📂  Importer un plan (PDF, photo)…" };
    string filtre = "", marqueChoisie = "";
    bool catalogueOuvert;
    /// Le contenu entier de la page (pour le contrôle en image, --snapshot).
    internal FrameworkElement Page { get; private set; } = null!;
    readonly CablageInstallation inst = new();
    /// Description d'où vient la liste (pour revoir le schéma hydraulique) ; vide si elle a été saisie ou lue sur un plan.
    string origine = "";
    /// Plan importé depuis les fichiers du PC (gardé tant qu'il n'est pas lu).
    string? fichierChoisi;

    public CablageView(MainWindow fenetre, string? description = null)
    {
        this.fenetre = fenetre;
        var page = new StackPanel { Spacing = 12, Padding = new Thickness(32, 28, 32, 32), MaxWidth = 1150, HorizontalAlignment = HorizontalAlignment.Left };
        Page = page;
        page.Children.Add(Ui.Text("Schémas électriques", 28, bold: true));
        page.Children.Add(ElecView.Onglets(fenetre, cablage: true));

        // 1. Ajouter : une recherche (types et catalogue), l'import d'un plan, et les appareils courants en un clic
        var ajout = new StackPanel { Spacing = 10 };
        var ligne = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var recherche = new AutoSuggestBox { PlaceholderText = "Ajouter un appareil : tape un nom, une marque ou une référence (circulateur, Grundfos, QAC22…)", Width = 620,
                                             QueryIcon = new SymbolIcon(Symbol.Add), UpdateTextOnSelect = false };
        recherche.TextChanged += (box, e) => { if (e.Reason == AutoSuggestionBoxTextChangeReason.UserInput) box.ItemsSource = Chercher(box.Text); };
        // Un seul endroit ajoute : QuerySubmitted (clic sur une proposition, ou Entrée). La case est vidée juste après,
        // une fois que le contrôle a fini d'y écrire la proposition choisie ; sinon la recherche suivante ne trouve plus rien.
        recherche.QuerySubmitted += (box, e) =>
        {
            var p = e.ChosenSuggestion as Proposition ?? Chercher(e.QueryText).FirstOrDefault();
            if (p == null) return;
            Ajouter(p.type.id, p.reference?.id ?? "");
            box.ItemsSource = null;
            DispatcherQueue.TryEnqueue(() => { box.Text = ""; box.Focus(FocusState.Programmatic); });
        };
        importer.Click += async (_, _) => await LireSchema();
        ligne.Children.Add(recherche);
        ligne.Children.Add(importer);
        ajout.Children.Add(ligne);

        var rapides = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        foreach (string id in courants)
        {
            var t = Cablage.type(id);
            var b = new Button { Content = $"{Pictogramme(t.id)}  {t.nom}", Padding = new Thickness(10, 4, 10, 5) };
            ToolTipService.SetToolTip(b, $"Ajouter : {t.fonction} — {t.cable}");
            b.Click += (_, _) => Ajouter(t.id);
            rapides.Children.Add(b);
        }
        var autres = new MenuFlyout();
        foreach (var famille in Cablage.types.Select(t => t.famille).Distinct())
        {
            var sous = new MenuFlyoutSubItem { Text = famille };
            foreach (var t in Cablage.types.Where(t => t.famille == famille))
            {
                var item = new MenuFlyoutItem { Text = $"{Pictogramme(t.id)}  {t.nom}" };
                item.Click += (_, _) => Ajouter(t.id);
                sous.Items.Add(item);
            }
            autres.Items.Add(sous);
        }
        rapides.Children.Add(new DropDownButton { Content = "Tous les types", Flyout = autres });
        ajout.Children.Add(rapides);
        ajout.Children.Add(etat);

        // 2. Le tableau des appareils, juste sous l'ajout
        ajout.Children.Add(liste);
        page.Children.Add(Ui.Card(ajout));

        // 3. Le câblage dessiné et ses tableaux
        page.Children.Add(sortie);

        // En bas, repliés : le catalogue à parcourir, les références personnelles, le réglage de l'IA
        var parcourir = new StackPanel { Spacing = 8 };
        var chercher = new TextBox { PlaceholderText = "Chercher : servomoteur, sonde extérieure, ALPHA2, 0-10 V…", Width = 420 };
        chercher.TextChanged += (_, _) => { filtre = chercher.Text; ConstruireChoix(); };
        var marques = new List<string> { "Toutes les marques" };
        marques.AddRange(Cablage.parMarque(Perso()).Select(x => x.marque));
        var marque = new ComboBox { ItemsSource = marques, SelectedIndex = 0, MinWidth = 220 };
        marque.SelectionChanged += (_, _) => { marqueChoisie = marque.SelectedIndex > 0 ? marques[marque.SelectedIndex] : ""; ConstruireChoix(); };
        var filtres = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        filtres.Children.Add(marque);
        filtres.Children.Add(chercher);
        parcourir.Children.Add(filtres);
        parcourir.Children.Add(new ScrollViewer { Content = choix, MaxHeight = 460, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        parcourir.Children.Add(Ui.Text(Cablage.releveMarques + " Les photos sont affichées depuis la page du distributeur quand elle en donne une ; sinon un pictogramme.", 12, color: Ui.Secondaire));
        var catalogue = Replie($"Parcourir le catalogue chaufferie ({Cablage.catalogue.Count} références, par marque)", parcourir);
        catalogue.Expanding += (_, _) => { catalogueOuvert = true; ConstruireChoix(); };
        catalogue.Collapsed += (_, _) => catalogueOuvert = false;
        page.Children.Add(catalogue);
        page.Children.Add(Replie("Mes références : ajouter mon propre matériel au catalogue", mesReferences));

        var ia = new StackPanel { Spacing = 8 };
        ia.Children.Add(Ui.Text("Un plan PDF est lu sans IA : l'application relève les repères écrits dessus (P1, V3V 1, S ext…). L'IA ne sert que pour une photo, un scan, ou un PDF sans texte. Elle se trompe souvent : relis toujours le tableau.", 13, color: Ui.Secondaire));
        var lecteur = new ComboBox { Header = "IA utilisée pour les photos et les scans", ItemsSource = new[] { "IA locale (Ollama), sur ce PC", "Claude en ligne (clé d'accès, payant)" },
                                     SelectedIndex = Store.D.LecturePlans == "ollama" ? 0 : 1, MinWidth = 320 };
        lecteur.SelectionChanged += (_, _) => { Store.D.LecturePlans = lecteur.SelectedIndex == 0 ? "ollama" : "claude"; Store.Save(); };
        ia.Children.Add(lecteur);
        page.Children.Add(Replie("Lecture des plans : réglage de l'IA", ia));

        Content = new ScrollViewer { Content = page };
        ConstruireMesReferences();
        ConstruireListe();
        if (!string.IsNullOrWhiteSpace(description)) RemplirDepuisDescription(description);
    }

    static Expander Replie(string titre, UIElement contenu) => new()
    { Header = titre, Content = contenu, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };

    string Titre => "Câblage électrique — " + inst.name;

    /// Références ajoutées par l'utilisateur, dans la forme du cœur (celles sans nom ne sont pas proposées).
    static List<CablageReference> Perso() => Store.D.CatalogueChaufferie.Where(x => x.Reference.Trim().Length > 0)
        .Select(x => new CablageReference(x.Id, x.Type, x.Marque.Trim(), x.Reference.Trim(), x.Cable.Trim())).ToList();

    // MARK: Pictogrammes et photos

    /// Pictogramme d'un type d'appareil, quand il n'y a pas de photo.
    static string Pictogramme(string type) => type switch
    {
        "sonde" => "🌡️", "sondeExt" => "🌤️", "sondeAmb" => "🏠", "sondePression" => "⏲️", "thermostat" => "🎚️", "flowSwitch" => "💧", "pressostat" => "⏱️",
        "manqueEau" => "🚱", "debitmetre" => "📈", "compteur" => "🔢", "aquastat" => "🛑", "pompe" => "🌀", "vanne3V" => "🔀", "vanne2V" => "⏯️",
        "electrovanne" => "🧲", "chaudiere" => "🔥", "pac" => "♻️", "groupeFroid" => "❄️", "compresseur" => "⚙️", "appoint" => "⚡", "alarme" => "🚨", _ => "🔧",
    };

    /// Vignette d'un matériel : le pictogramme de son type, remplacé par la photo du produit dès qu'elle est trouvée en ligne.
    static FrameworkElement Vignette(CablageType type, CablageReference? reference, double taille)
    {
        var cadre = new Border { Width = taille, Height = taille, CornerRadius = new CornerRadius(6), Background = Ui.Res("SubtleFillColorSecondaryBrush") };
        cadre.Child = new TextBlock { Text = Pictogramme(type.id), FontSize = taille * 0.5, FontFamily = new FontFamily("Segoe UI Emoji"),
                                      HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (reference != null && (reference.image.Length > 0 || reference.source.Length > 0)) _ = Charger(cadre, reference, taille);
        return cadre;
    }

    static async Task Charger(Border cadre, CablageReference reference, double taille)
    {
        try
        {
            string? adresse = await ImagesCatalogue.Adresse(reference);
            if (adresse == null) return;
            var image = new Image { Stretch = Stretch.Uniform, Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(adresse)) { DecodePixelWidth = (int)(taille * 2) } };
            var pictogramme = cadre.Child;
            image.ImageFailed += (_, _) => { cadre.Child = pictogramme; cadre.Background = Ui.Res("SubtleFillColorSecondaryBrush"); };
            cadre.Background = new SolidColorBrush(Microsoft.UI.Colors.White);
            cadre.Child = image;
            ToolTipService.SetToolTip(cadre, $"{reference.libelle}\nPhoto : {new Uri(adresse).Host}");
        }
        catch (Exception) { }
    }

    // MARK: Ajouter

    /// Propositions de la recherche : d'abord les types d'appareils, puis le matériel du catalogue. Tous les mots doivent s'y trouver.
    List<Proposition> Chercher(string texte)
    {
        var mots = Assistant.norm(texte).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (mots.Length == 0) return [];
        var trouves = Cablage.types.Where(t => mots.All(m => Assistant.norm($"{t.nom} {t.famille} {t.prefixe}").Contains(m))).Select(t => new Proposition(t, null)).ToList();
        foreach (var (marque, references) in Cablage.parMarque(Perso()))
            foreach (var r in references)
            {
                var t = Cablage.type(r.type);
                if (marque != "Générique" && mots.All(m => Assistant.norm($"{marque} {t.nom} {r.reference} {r.designation}").Contains(m))) trouves.Add(new Proposition(t, r));
            }
        return trouves.Take(14).ToList();
    }

    void Ajouter(string type, string reference = "")
    {
        inst.appareils.Add(new CablageAppareil { type = type, reference = reference, repere = Cablage.repereSuivant(inst, type),
                                                 regulateur = inst.appareils.LastOrDefault()?.regulateur ?? "Régulation" });
        ConstruireListe();
        Recalculer();
    }

    // MARK: Tableau des appareils

    static readonly double[] colonnes = [44, 120, 150, 430, 150];

    Grid Ligne()
    {
        var g = new Grid { ColumnSpacing = 8 };
        foreach (double largeur in colonnes) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(largeur) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        return g;
    }

    static void Case(Grid g, FrameworkElement e, int colonne)
    {
        e.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(e, colonne);
        g.Children.Add(e);
    }

    void ConstruireListe()
    {
        liste.Children.Clear();
        if (inst.appareils.Count == 0)
        {
            liste.Children.Add(Ui.Text("Aucun appareil pour l'instant. Tape un nom dans la case, clique sur un bouton, ou importe ton plan hydraulique.", 13, color: Ui.Secondaire));
            return;
        }
        var entetes = Ligne();
        entetes.Margin = new Thickness(0, 6, 0, 0);
        string[] titres = ["", "Repère", "Appareil", "Référence (catalogue chaufferie)", "Régulateur"];
        for (int k = 1; k < titres.Length; k++) Case(entetes, Ui.Text(titres[k], 12, bold: true, color: Ui.Secondaire), k);
        liste.Children.Add(entetes);

        var perso = Perso();
        foreach (var a in inst.appareils)
        {
            var type = Cablage.type(a.type);
            var refs = Cablage.referencesDe(type.id, perso);
            int choisi = Math.Max(0, refs.FindIndex(x => x.id == a.reference));
            var ligne = Ligne();
            var vignette = new ContentControl { Content = Vignette(type, refs.ElementAtOrDefault(choisi), 36) };
            // Le repère et le régulateur sont pris à la sortie de la case (ou avec Entrée), pas à chaque lettre
            var repere = new TextBox { Text = a.repere };
            repere.LostFocus += (_, _) => { if (a.repere != repere.Text.Trim()) { a.repere = repere.Text.Trim(); Recalculer(); } };
            var reference = new ComboBox { ItemsSource = refs.Select(x => x.libelle).ToList(), SelectedIndex = choisi, HorizontalAlignment = HorizontalAlignment.Stretch };
            reference.SelectionChanged += (_, _) =>
            {
                if (reference.SelectedIndex < 0) return;
                a.reference = refs[reference.SelectedIndex].id;
                vignette.Content = Vignette(type, refs[reference.SelectedIndex], 36);
                Recalculer();
            };
            var regulateur = new TextBox { Text = a.regulateur };
            regulateur.LostFocus += (_, _) => { if (a.regulateur != regulateur.Text) { a.regulateur = regulateur.Text; Recalculer(); } };
            foreach (var boite in new[] { repere, regulateur })
                boite.KeyDown += (_, e) => { if (e.Key == global::Windows.System.VirtualKey.Enter) Focus(FocusState.Programmatic); };
            var retirer = new Button { Content = "✕", Padding = new Thickness(9, 3, 9, 4) };
            ToolTipService.SetToolTip(retirer, "Retirer cet appareil");
            retirer.Click += (_, _) => { inst.appareils.Remove(a); ConstruireListe(); Recalculer(); };
            Case(ligne, vignette, 0);
            Case(ligne, repere, 1);
            Case(ligne, Ui.Text(type.nom, 13), 2);
            Case(ligne, reference, 3);
            Case(ligne, regulateur, 4);
            Case(ligne, retirer, 5);
            liste.Children.Add(ligne);
        }
        var bas = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        bas.Children.Add(Ui.Text($"{inst.appareils.Count} appareil(s)", 12, color: Ui.Secondaire));
        var vider = new HyperlinkButton { Content = "Tout retirer", Padding = new Thickness(0) };
        vider.Click += (_, _) => { inst.appareils.Clear(); origine = ""; ConstruireListe(); Recalculer(); };
        bas.Children.Add(vider);
        liste.Children.Add(bas);
    }

    /// Redessine le câblage et refait les tableaux après une modification.
    void Recalculer()
    {
        sortie.Children.Clear();
        if (inst.appareils.Count == 0) return;
        var perso = Perso();
        var note = Cablage.note(inst, perso);

        var boutons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var plan = new Button { Content = "Schéma PDF" };
        plan.Click += async (_, _) => await PlanPDF();
        var pdf = new Button { Content = "Note de calcul PDF" };
        pdf.Click += async (_, _) => await NotePDF();
        var tableau = new Button { Content = "Faire le tableau électrique" };
        tableau.Click += (_, _) => fenetre.MontrerSchemasElectriques(Cablage.texteTableau(inst));
        boutons.Children.Add(plan);
        boutons.Children.Add(pdf);
        boutons.Children.Add(tableau);
        if (origine.Length > 0)
        {
            var hydraulique = new Button { Content = "Voir le schéma hydraulique" };
            hydraulique.Click += (_, _) => fenetre.MontrerSchemas(origine);
            boutons.Children.Add(hydraulique);
        }
        sortie.Children.Add(boutons);

        // Un panneau neuf à chaque fois : un élément déjà placé dans l'ancien cadre ne peut pas être remis dans un nouveau (plantage de WinUI)
        var blocPlan = new StackPanel { Spacing = 6 };
        blocPlan.Children.Add(PidDraw.Vue(CablageDraw.Sketch(Titre, Cablage.compute(inst, perso))));
        blocPlan.Children.Add(Ui.Text("En haut : le régulateur et ses bornes. En bas : les appareils, avec leur référence. Chaque trait est un câble, avec son repère (W) et son type.", 12, color: Ui.Secondaire));
        sortie.Children.Add(Ui.Card(blocPlan, 12));

        var resultats = new StackPanel { Spacing = 14 };
        ResultsView.Fill(resultats, note, Cablage.references, Cablage.limits, figures: false);
        sortie.Children.Add(resultats);
    }

    /// Remplace la liste par celle qui vient d'être lue (plan, IA ou description).
    void Remplir(CablageInstallation lu, string depuis = "")
    {
        inst.name = lu.name;
        inst.appareils.Clear();
        inst.appareils.AddRange(lu.appareils);
        origine = depuis;
        ConstruireListe();
        Recalculer();
    }

    /// Remplit la liste depuis une description : le cœur génère le schéma hydraulique, puis en tire les appareils à câbler.
    void RemplirDepuisDescription(string description)
    {
        if (string.IsNullOrWhiteSpace(description)) return;
        try
        {
            var lu = Cablage.depuisSchema(PidGen.SchemaGenerator.generer(description).Item1);
            if (lu.appareils.Count == 0) { etat.Children.Add(Ui.Info(false, "Rien à câbler", "Ce schéma ne contient ni régulation, ni circulateur, ni sonde.")); return; }
            Remplir(lu, description);
        }
        catch (Exception e) { etat.Children.Add(Ui.Info(false, "Schéma non compris", e.Message)); }
    }

    // MARK: Catalogue à parcourir

    /// Le catalogue rangé par marque, puis par désignation (classement du cœur : Cablage.parMarque) ; un « + » par référence.
    /// Construit seulement quand le bloc est ouvert.
    void ConstruireChoix()
    {
        choix.Children.Clear();
        if (!catalogueOuvert) return;
        var mots = Assistant.norm(filtre).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int n = 0;
        foreach (var (marque, references) in Cablage.parMarque(Perso()))
        {
            if (marqueChoisie.Length > 0 && marque != marqueChoisie) continue;
            var refs = references.Where(r => mots.All(m => Assistant.norm($"{marque} {Cablage.type(r.type).nom} {r.reference} {r.designation}").Contains(m))).ToList();
            if (refs.Count == 0) continue;
            var titre = Ui.Text($"{marque} ({refs.Count})", 15, bold: true);
            titre.Margin = new Thickness(0, 10, 0, 2);
            choix.Children.Add(titre);
            foreach (var r in refs)
            {
                n++;
                var t = Cablage.type(r.type);
                var ligne = new Grid { ColumnSpacing = 10 };
                foreach (double largeur in new double[] { 44, 48, 360, 170, 140, 170 }) ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(largeur) });
                ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var plus = new Button { Content = "＋", Padding = new Thickness(10, 2, 10, 3) };
                ToolTipService.SetToolTip(plus, "Ajouter ce matériel à la chaufferie");
                plus.Click += (_, _) => Ajouter(t.id, r.id);
                Case(ligne, plus, 0);
                Case(ligne, Vignette(t, r, 44), 1);
                Case(ligne, Ui.Text(r.designation.Length > 0 ? r.designation : r.reference, 13), 2);
                Case(ligne, Ui.Text(r.designation.Length > 0 ? r.reference : "", 13, bold: true), 3);
                Case(ligne, Ui.Text(t.nom, 12, color: Ui.Secondaire), 4);
                Case(ligne, Ui.Text("câble " + (r.cable.Length > 0 ? r.cable : t.cable), 12, color: Ui.Secondaire), 5);
                if (r.source.Length > 0)
                {
                    var fiche = new HyperlinkButton { Content = "Source", Padding = new Thickness(4, 0, 4, 0) };
                    ToolTipService.SetToolTip(fiche, r.source);
                    fiche.Click += (_, _) => Fichiers.Ouvrir(r.source);
                    Case(ligne, fiche, 6);
                }
                choix.Children.Add(ligne);
            }
        }
        if (n == 0) choix.Children.Add(Ui.Text("Aucun matériel ne correspond à cette recherche.", 13, color: Ui.Secondaire));
    }

    // MARK: Mes références

    void ConstruireMesReferences()
    {
        mesReferences.Children.Clear();
        mesReferences.Children.Add(Ui.Text("Ajoute ici le matériel que tu poses : il sera proposé dans la recherche et dans la colonne « Référence ». Laisse « Câble » vide pour garder le câble habituel du type.", 13, color: Ui.Secondaire));
        var noms = Cablage.types.Select(t => t.nom).ToList();
        foreach (var r in Store.D.CatalogueChaufferie)
        {
            var ligne = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var type = new ComboBox { Header = "Type d'appareil", ItemsSource = noms, SelectedIndex = Math.Max(0, Cablage.types.FindIndex(t => t.id == r.Type)), Width = 200 };
            type.SelectionChanged += (_, _) => { r.Type = Cablage.types[Math.Max(0, type.SelectedIndex)].id; Change(); };
            // Les textes sont enregistrés à la sortie de la case, pas à chaque lettre
            var marque = new TextBox { Header = "Marque", Text = r.Marque, Width = 170 };
            marque.LostFocus += (_, _) => { if (r.Marque != marque.Text) { r.Marque = marque.Text; Change(); } };
            var reference = new TextBox { Header = "Référence ou modèle", Text = r.Reference, Width = 250 };
            reference.LostFocus += (_, _) => { if (r.Reference != reference.Text) { r.Reference = reference.Text; Change(); } };
            var cable = new TextBox { Header = "Câble (facultatif)", Text = r.Cable, PlaceholderText = "ex. 3G1,5 mm²", Width = 160 };
            cable.LostFocus += (_, _) => { if (r.Cable != cable.Text) { r.Cable = cable.Text; Change(); } };
            var supprimer = new Button { Content = "Supprimer", VerticalAlignment = VerticalAlignment.Bottom };
            supprimer.Click += (_, _) => { Store.D.CatalogueChaufferie.Remove(r); ConstruireMesReferences(); Change(); };
            foreach (var c in new FrameworkElement[] { type, marque, reference, cable, supprimer }) ligne.Children.Add(c);
            mesReferences.Children.Add(ligne);
        }
        var ajouter = new Button { Content = "＋  Ajouter une référence" };
        ajouter.Click += (_, _) => { Store.D.CatalogueChaufferie.Add(new RefChaufferie { Type = "pompe" }); Store.Save(); ConstruireMesReferences(); };
        mesReferences.Children.Add(ajouter);
    }

    /// Une référence personnelle a changé : on l'enregistre et on met à jour les listes de choix et le dessin.
    void Change()
    {
        Store.Save();
        ConstruireChoix();
        ConstruireListe();
        Recalculer();
    }

    // MARK: Plan importé

    /// Le bouton ouvre tout de suite les fichiers du PC : on choisit le plan (PDF, photo ou scan), puis il est lu.
    async Task LireSchema()
    {
        var fichier = await Fichiers.Choisir(fenetre, [".pdf", ".jpg", ".jpeg", ".png"]);
        if (fichier == null) return;
        fichierChoisi = fichier;
        await LireFichier(avecIA: false);
    }

    /// Rappel du fichier importé, avec de quoi l'ouvrir, en changer, ou le faire relire.
    void MontrerFichier(string fichier, string? relire = null, bool avecIA = false)
    {
        var ligne = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var nom = Ui.Text("📄 " + Path.GetFileName(fichier), 13, bold: true);
        nom.VerticalAlignment = VerticalAlignment.Center;
        ligne.Children.Add(nom);
        var ouvrir = new HyperlinkButton { Content = "Ouvrir" };
        ouvrir.Click += (_, _) => Fichiers.Ouvrir(fichier);
        ligne.Children.Add(ouvrir);
        var changer = new HyperlinkButton { Content = "Choisir un autre fichier" };
        changer.Click += async (_, _) => await LireSchema();
        ligne.Children.Add(changer);
        if (relire != null)
        {
            var encore = new Button { Content = relire };
            encore.Click += async (_, _) => await LireFichier(avecIA);
            ligne.Children.Add(encore);
        }
        etat.Children.Add(ligne);
    }

    void Attente(string message)
    {
        var attente = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        attente.Children.Add(new ProgressRing { IsActive = true, Width = 20, Height = 20 });
        attente.Children.Add(Ui.Text(message, 13));
        etat.Children.Add(attente);
    }

    void Bilan(string titre, string detail, List<string>? aVerifier = null)
    {
        var bloc = new StackPanel { Spacing = 4 };
        bloc.Children.Add(Ui.Text(titre, 13, bold: true));
        bloc.Children.Add(Ui.Text(detail, 13, color: Ui.Secondaire));
        if (aVerifier is { Count: > 0 })
        {
            var t = Ui.Text("À vérifier sur le plan (vu, mais pas ajouté)", 13, bold: true);
            t.Margin = new Thickness(0, 6, 0, 0);
            bloc.Children.Add(t);
            foreach (var l in aVerifier) bloc.Children.Add(Ui.Text("• " + l, 13, color: Ui.Secondaire));
        }
        etat.Children.Add(Ui.Card(bloc, 12));
    }

    /// Lit le plan importé. Un PDF est d'abord lu sans IA : on relève les repères écrits dessus (exact et immédiat).
    /// Sinon (photo, scan, PDF sans texte, ou sur demande) : par l'IA réglée en bas de page. Le fichier reste choisi s'il manque quelque chose.
    async Task LireFichier(bool avecIA)
    {
        etat.Children.Clear();
        if (fichierChoisi is not { } fichier) return;
        if (!File.Exists(fichier)) { etat.Children.Add(Ui.Info(false, "Fichier introuvable", fichier)); return; }
        string nomPlan = Path.GetFileNameWithoutExtension(fichier);

        if (!avecIA)
        {
            var lu = Cablage.depuisReperes(PlanTexte.Etiquettes(fichier), nomPlan);
            if (lu.appareils.Count >= 2)
            {
                MontrerFichier(fichier, "Relire avec l'IA", avecIA: true);
                Bilan($"{lu.appareils.Count} appareils relevés sur le plan, sans IA",
                      "L'application a lu les repères écrits dans le PDF (P1, V3V 1, S ext…). Vérifie le tableau : ajoute ce qui manque, retire ce qui est en trop.");
                Remplir(lu);
                return;
            }
        }

        if (Store.D.LecturePlans == "ollama")
        {
            var modeles = await PlanLocal.Modeles();
            if (modeles == null || modeles.Count == 0)
            {
                MontrerFichier(fichier, "Relancer la lecture", avecIA: true);
                Bilan(modeles == null ? "Ollama ne répond pas sur ce PC" : "Ollama n'a encore aucun modèle",
                      "Ce plan n'a pas de repères lisibles sans IA. Lance Ollama et télécharge un modèle qui lit les images (dans PowerShell : ollama pull gemma3:4b), "
                      + "ou choisis « Claude en ligne » dans « Lecture des plans » en bas de page. Tu peux aussi ajouter les appareils à la main : c'est le plus sûr.");
                return;
            }
            string modele = modeles.Contains(Store.D.ModeleOllama) ? Store.D.ModeleOllama : modeles[0];
            Store.D.ModeleOllama = modele;
            Store.Save();
            MontrerFichier(fichier);
            Attente($"Lecture par l'IA locale « {modele} »… Cela peut prendre plusieurs minutes sur ce PC. Pour un PDF, seule la première page est lue.");
            importer.IsEnabled = false;
            try
            {
                var (lu, verifier) = await PlanLocal.LireAppareils(fichier, modele);
                lu.name = nomPlan;
                etat.Children.Clear();
                MontrerFichier(fichier, "Relancer la lecture", avecIA: true);
                if (lu.appareils.Count == 0) { Bilan("L'IA n'a reconnu aucun appareil", "Ajoute les appareils à la main avec la case de recherche ou les boutons.", verifier); return; }
                Bilan($"{lu.appareils.Count} appareils proposés par l'IA locale", "Une petite IA locale se trompe souvent sur un plan : compare le tableau avec ton plan, appareil par appareil.", verifier);
                Remplir(lu);
            }
            catch (Exception e) { etat.Children.Clear(); MontrerFichier(fichier, "Relancer la lecture", avecIA: true); etat.Children.Add(Ui.Info(false, "Lecture impossible", e.Message)); }
            finally { importer.IsEnabled = true; }
            return;
        }

        if (!CleIA.Presente)
        {
            MontrerFichier(fichier, "Relancer la lecture", avecIA: true);
            var info = new InfoBar { IsOpen = true, IsClosable = false, Severity = InfoBarSeverity.Informational, Title = "Clé d'accès IA nécessaire",
                                     Message = "Ce plan n'a pas de repères lisibles sans IA. La lecture en ligne est payante à l'usage : ajoute ta clé d'accès dans ton profil, ou choisis l'IA locale en bas de page. Ton fichier est gardé." };
            var aller = new Button { Content = "Ouvrir mon profil" };
            aller.Click += (_, _) => fenetre.MontrerProfil();
            info.ActionButton = aller;
            etat.Children.Add(info);
            return;
        }
        MontrerFichier(fichier, "Relancer la lecture", avecIA: true);
        if (!await Dialogues.Confirmer(XamlRoot, "Envoyer ce plan à l'IA ?",
                $"« {Path.GetFileName(fichier)} » sera envoyé au service Claude d'Anthropic pour être lu. Ce service est payant à l'usage, facturé sur ta clé d'accès. Rien d'autre n'est envoyé.", "Envoyer"))
            return;
        etat.Children.Clear();
        MontrerFichier(fichier);
        Attente("Lecture du plan en cours… Cela peut prendre une minute.");
        importer.IsEnabled = false;
        try
        {
            var lue = await PlanPapier.Lire(fichier);
            etat.Children.Clear();
            MontrerFichier(fichier, "Relancer la lecture", avecIA: true);
            Bilan("Installation lue par Claude", lue.Description, lue.AVerifier);
            RemplirDepuisDescription(lue.Description);
        }
        catch (Exception e) { etat.Children.Clear(); MontrerFichier(fichier, "Relancer la lecture", avecIA: true); etat.Children.Add(Ui.Info(false, "Lecture impossible", e.Message)); }
        finally { importer.IsEnabled = true; }
    }

    // MARK: Exports

    /// Le schéma seul, sur une feuille A3 en paysage.
    async Task PlanPDF()
    {
        if (inst.appareils.Count == 0) return;
        var chemin = await Fichiers.Enregistrer(fenetre, Titre, "Document PDF", ".pdf");
        if (chemin == null) return;
        try
        {
            NotePdf.WritePlan(chemin, Titre, CablageDraw.Sketch(Titre, Cablage.compute(inst, Perso())));
            sortie.Children.Insert(0, Ui.Info(true, "Schéma enregistré", chemin, chemin));
        }
        catch (Exception e) { sortie.Children.Insert(0, Ui.Info(false, "PDF impossible", e.Message)); }
    }

    async Task NotePDF()
    {
        if (inst.appareils.Count == 0) return;
        var ctx = await Dialogues.Note(XamlRoot, "", "A", "", "");
        if (ctx == null) return;
        var chemin = await Fichiers.Enregistrer(fenetre, Titre + " - note", "Document PDF", ".pdf");
        if (chemin == null) return;
        try
        {
            var perso = Perso();
            NotePdf.Write(chemin, Titre, "Schémas électriques", Cablage.summary, [], Cablage.note(inst, perso), Cablage.references, Cablage.limits, ctx, Store.Header,
                          schema: CablageDraw.Sketch(Titre, Cablage.compute(inst, perso)));
            sortie.Children.Insert(0, Ui.Info(true, "Note de calcul enregistrée", chemin, chemin));
        }
        catch (Exception e) { sortie.Children.Insert(0, Ui.Info(false, "PDF impossible", e.Message)); }
    }

    // MARK: Contrôle en image (--snapshot)

    /// Ajoute des appareils comme le ferait un clic, pour le contrôle en image (plusieurs ajouts à la suite).
    internal void AjouterPourCapture(string type, string reference = "") => Ajouter(type, reference);

    /// Ouvre le catalogue à parcourir, pour la capture de l'écran.
    internal void OuvrirCataloguePourCapture(string marque)
    {
        catalogueOuvert = true;
        marqueChoisie = marque;
        ConstruireChoix();
        if (Page is Panel p) p.Children.Add(Ui.Card(choix));
    }
}
