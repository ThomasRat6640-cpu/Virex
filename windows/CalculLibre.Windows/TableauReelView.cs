// Schémas électriques, tableau réalisé : on compose la liste des appareils posés dans le tableau (recherche, boutons,
// catalogue électrique par marque) ou on la pré-remplit depuis une photo du tableau ; on en tire le schéma unifilaire
// et les étiquettes de repères à imprimer. Aucun calcul ici : tout vient du cœur (Tableau).
using CalculLibre.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace CalculLibre.Windows;

sealed class TableauReelView : UserControl
{
    static readonly string[] courants = ["disjoncteur", "interDiff", "disjDiff", "contacteur", "parafoudre", "telerupteur"];

    /// Proposition de la recherche : une famille d'appareil, ou un matériel du catalogue. Une classe (et non un record) :
    /// deux propositions identiques restent distinctes, sinon choisir deux fois le même article n'ajoute rien.
    sealed class Proposition(TableauFamille famille, TableauReference? reference)
    {
        public TableauFamille famille { get; } = famille;
        public TableauReference? reference { get; } = reference;
        public override string ToString() => reference == null ? $"＋ {famille.nom}" : $"＋ {reference.libelle}";
    }

    readonly MainWindow fenetre;
    readonly TableauReel tableau = new();
    readonly StackPanel liste = new() { Spacing = 4 };
    readonly StackPanel choix = new() { Spacing = 4 };
    readonly StackPanel sortie = new() { Spacing = 14 };
    readonly StackPanel etat = new() { Spacing = 6 };
    readonly Button importer = new() { Content = "📷  Lire une photo du tableau…" };
    string filtre = "", marqueChoisie = "";
    bool catalogueOuvert;
    string? photo;
    internal FrameworkElement Page { get; private set; } = null!;

    public TableauReelView(MainWindow fenetre)
    {
        this.fenetre = fenetre;
        var page = new StackPanel { Spacing = 12, Padding = new Thickness(32, 28, 32, 32), MaxWidth = 1150, HorizontalAlignment = HorizontalAlignment.Left };
        Page = page;
        page.Children.Add(Ui.Text("Schémas électriques", 28, bold: true));
        page.Children.Add(ElecView.Onglets(fenetre, "tableau"));

        // 1. Ajouter : recherche, photo, boutons courants
        var ajout = new StackPanel { Spacing = 10 };
        var ligne = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var recherche = new AutoSuggestBox { PlaceholderText = "Ajouter un appareil : disjoncteur, Hager, R9PRC240, 40A 30mA…", Width = 620, QueryIcon = new SymbolIcon(Symbol.Add), UpdateTextOnSelect = false };
        recherche.TextChanged += (box, e) => { if (e.Reason == AutoSuggestionBoxTextChangeReason.UserInput) box.ItemsSource = Chercher(box.Text); };
        recherche.QuerySubmitted += (box, e) =>
        {
            var p = e.ChosenSuggestion as Proposition ?? Chercher(e.QueryText).FirstOrDefault();
            if (p == null) return;
            Ajouter(p.famille.id, p.reference?.id ?? "");
            box.ItemsSource = null;
            DispatcherQueue.TryEnqueue(() => { box.Text = ""; box.Focus(FocusState.Programmatic); });
        };
        importer.Click += async (_, _) => await LirePhoto();
        ligne.Children.Add(recherche);
        ligne.Children.Add(importer);
        ajout.Children.Add(ligne);
        var rapides = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        foreach (string id in courants)
        {
            var f = Tableau.famille(id);
            var b = new Button { Content = f.nom, Padding = new Thickness(10, 4, 10, 5) };
            b.Click += (_, _) => Ajouter(f.id);
            rapides.Children.Add(b);
        }
        var autres = new MenuFlyout();
        foreach (var f in Tableau.familles) { var item = new MenuFlyoutItem { Text = f.nom }; item.Click += (_, _) => Ajouter(f.id); autres.Items.Add(item); }
        rapides.Children.Add(new DropDownButton { Content = "Tous les appareils", Flyout = autres });
        ajout.Children.Add(rapides);

        // Réglages du coffret
        var reglages = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        var parRangee = new ComboBox { Header = "Modules par rangée", ItemsSource = new[] { "13", "18", "24" }, SelectedIndex = 0, MinWidth = 140 };
        parRangee.SelectionChanged += (_, _) => { tableau.modulesParRangee = int.Parse(parRangee.SelectedItem as string ?? "13"); Recalculer(); };
        var pas = new ComboBox { Header = "Largeur d'un module (étiquettes)", ItemsSource = new[] { "17,5 mm", "18 mm" }, SelectedIndex = Store.D.PasModule < 17.9 ? 0 : 1, MinWidth = 200 };
        pas.SelectionChanged += (_, _) => { Store.D.PasModule = pas.SelectedIndex == 0 ? 17.5 : 18; Store.Save(); };
        reglages.Children.Add(parRangee);
        reglages.Children.Add(pas);
        ajout.Children.Add(reglages);
        ajout.Children.Add(etat);
        ajout.Children.Add(liste);
        page.Children.Add(Ui.Card(ajout));

        page.Children.Add(sortie);

        // Repliés : le catalogue électrique à parcourir
        var parcourir = new StackPanel { Spacing = 8 };
        var chercher = new TextBox { PlaceholderText = "Chercher : interrupteur différentiel, type A, MFN716…", Width = 420 };
        chercher.TextChanged += (_, _) => { filtre = chercher.Text; ConstruireChoix(); };
        var marques = new List<string> { "Toutes les marques" };
        marques.AddRange(Tableau.parMarque().Select(x => x.marque));
        var marque = new ComboBox { ItemsSource = marques, SelectedIndex = 0, MinWidth = 220 };
        marque.SelectionChanged += (_, _) => { marqueChoisie = marque.SelectedIndex > 0 ? marques[marque.SelectedIndex] : ""; ConstruireChoix(); };
        var filtres = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        filtres.Children.Add(marque);
        filtres.Children.Add(chercher);
        parcourir.Children.Add(filtres);
        parcourir.Children.Add(new ScrollViewer { Content = choix, MaxHeight = 460, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        parcourir.Children.Add(Ui.Text(Tableau.releve + " Les photos sont affichées depuis la page du distributeur quand elle en donne une.", 12, color: Ui.Secondaire));
        var catalogue = new Expander { Header = $"Parcourir le catalogue électrique ({Tableau.catalogue.Count(r => r.marque != "Générique")} références de marques)", Content = parcourir,
                                       HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
        catalogue.Expanding += (_, _) => { catalogueOuvert = true; ConstruireChoix(); };
        catalogue.Collapsed += (_, _) => catalogueOuvert = false;
        page.Children.Add(catalogue);

        Content = new ScrollViewer { Content = page };
        ConstruireListe();
    }

    // MARK: Ajouter

    List<Proposition> Chercher(string texte)
    {
        var mots = Assistant.norm(texte).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (mots.Length == 0) return [];
        var l = Tableau.familles.Where(f => mots.All(m => Assistant.norm($"{f.nom} {f.groupe} {f.prefixe}").Contains(m))).Select(f => new Proposition(f, null)).ToList();
        foreach (var r in Tableau.catalogue)
            if (r.marque != "Générique" && mots.All(m => Assistant.norm($"{r.marque} {Tableau.famille(r.famille).nom} {r.reference} {r.designation}").Contains(m)))
                l.Add(new Proposition(Tableau.famille(r.famille), r));
        return l.Take(14).ToList();
    }

    void Ajouter(string famille, string reference = "")
    {
        Tableau.ajouter(tableau, famille, reference);
        ConstruireListe();
        Recalculer();
    }

    internal void AjouterPourCapture(string famille, string reference = "") => Ajouter(famille, reference);

    // MARK: Tableau des appareils

    static readonly double[] colonnes = [40, 56, 76, 150, 120, 170, 260, 92];

    static Grid Ligne()
    {
        var g = new Grid { ColumnSpacing = 6 };
        foreach (double l in colonnes) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(l) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        return g;
    }

    static void Case(Grid g, FrameworkElement e, int c) { e.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(e, c); g.Children.Add(e); }

    static TextBox Champ(string texte, Action<string> regler, string? aide = null)
    {
        var t = new TextBox { Text = texte, PlaceholderText = aide ?? "" };
        t.LostFocus += (_, _) => regler(t.Text.Trim());
        t.KeyDown += (_, e) => { if (e.Key == global::Windows.System.VirtualKey.Enter) regler(t.Text.Trim()); };
        return t;
    }

    void ConstruireListe()
    {
        liste.Children.Clear();
        if (tableau.appareils.Count == 0)
        {
            liste.Children.Add(Ui.Text("Aucun appareil pour l'instant. Ajoute-les dans l'ordre du tableau, de gauche à droite et rangée par rangée, ou lis une photo du tableau.", 13, color: Ui.Secondaire));
            return;
        }
        var entetes = Ligne();
        string[] titres = ["", "Rangée", "Repère", "Appareil", "Caractéristiques", "Circuit", "Référence", "Amont"];
        for (int k = 1; k < titres.Length; k++) Case(entetes, Ui.Text(titres[k], 12, bold: true, color: Ui.Secondaire), k);
        liste.Children.Add(entetes);

        var amonts = new List<string> { "arrivée" };
        amonts.AddRange(tableau.appareils.Where(x => Tableau.famille(x.famille).amont && x.repere.Length > 0).Select(x => x.repere));
        foreach (var a in tableau.appareils)
        {
            var f = Tableau.famille(a.famille);
            var refs = Tableau.referencesDe(f.id);
            var g = Ligne();
            Case(g, Vignette(f, refs.FirstOrDefault(r => r.id == a.reference)), 0);
            var rangee = new ComboBox { ItemsSource = Enumerable.Range(1, 8).Select(n => n.ToString()).ToList(), SelectedIndex = Math.Clamp(a.rangee - 1, 0, 7) };
            rangee.SelectionChanged += (_, _) => { a.rangee = rangee.SelectedIndex + 1; Recalculer(); };
            Case(g, rangee, 1);
            Case(g, Champ(a.repere, v => { if (v != a.repere && v.Length > 0) { string ancien = a.repere; a.repere = v; foreach (var x in tableau.appareils.Where(x => x.amont == ancien)) x.amont = v; ConstruireListe(); Recalculer(); } }), 2);
            Case(g, Ui.Text(f.nom, 13), 3);
            // Caractéristiques tapées comme sur l'appareil : « C16 », « 40A 30mA A »
            Case(g, Champ(Tableau.caracteristiques(a), v =>
            {
                if (v == Tableau.caracteristiques(a)) return;
                var lu = Tableau.lireMarquage(v);
                if (lu != null) { if (lu.calibre > 0) a.calibre = lu.calibre; if (lu.courbe.Length > 0) a.courbe = lu.courbe; if (lu.sensibilite > 0) a.sensibilite = lu.sensibilite; if (lu.typeDiff.Length > 0) a.typeDiff = lu.typeDiff; }
                else if (double.TryParse(new string(v.Where(char.IsDigit).ToArray()), out var c) && c > 0) a.calibre = c;
                Recalculer();
            }, f.courbe ? "C16" : f.differentiel ? "40A 30mA A" : "25A"), 4);
            Case(g, Champ(a.circuit, v => { if (v != a.circuit) { a.circuit = v; Recalculer(); } }, "Prises cuisine…"), 5);
            var noms = new List<string> { "(générique)" };
            noms.AddRange(refs.Where(r => r.marque != "Générique").Select(r => r.libelle));
            var refsMarques = refs.Where(r => r.marque != "Générique").ToList();
            var reference = new ComboBox { ItemsSource = noms, SelectedIndex = Math.Max(0, refsMarques.FindIndex(r => r.id == a.reference) + 1), HorizontalAlignment = HorizontalAlignment.Stretch };
            reference.SelectionChanged += (_, _) =>
            {
                if (reference.SelectedIndex <= 0) { a.reference = ""; Recalculer(); return; }
                var r = refsMarques[reference.SelectedIndex - 1];
                a.reference = r.id;
                if (r.calibre > 0) a.calibre = r.calibre;
                if (r.courbe.Length > 0) a.courbe = r.courbe;
                if (r.sensibilite > 0) a.sensibilite = r.sensibilite;
                if (r.typeDiff.Length > 0) a.typeDiff = r.typeDiff;
                if (r.poles.Length > 0) a.poles = r.poles;
                ConstruireListe(); Recalculer();
            };
            Case(g, reference, 6);
            if (!f.amont)
            {
                var amont = new ComboBox { ItemsSource = amonts, SelectedIndex = Math.Max(0, amonts.IndexOf(a.amont)), HorizontalAlignment = HorizontalAlignment.Stretch };
                amont.SelectionChanged += (_, _) => { a.amont = amont.SelectedIndex <= 0 ? "" : amonts[amont.SelectedIndex]; Recalculer(); };
                Case(g, amont, 7);
            }
            var retirer = new Button { Content = "✕", Padding = new Thickness(9, 3, 9, 4) };
            ToolTipService.SetToolTip(retirer, "Retirer cet appareil");
            retirer.Click += (_, _) => { tableau.appareils.Remove(a); ConstruireListe(); Recalculer(); };
            Case(g, retirer, 8);
            liste.Children.Add(g);
        }
        var bas = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        bas.Children.Add(Ui.Text($"{tableau.appareils.Count} appareil(s)", 12, color: Ui.Secondaire));
        var vider = new HyperlinkButton { Content = "Tout retirer", Padding = new Thickness(0) };
        vider.Click += (_, _) => { tableau.appareils.Clear(); ConstruireListe(); Recalculer(); };
        bas.Children.Add(vider);
        liste.Children.Add(bas);
    }

    static FrameworkElement Vignette(TableauFamille f, TableauReference? r)
    {
        var cadre = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(6), Background = Ui.Res("SubtleFillColorSecondaryBrush") };
        cadre.Child = new TextBlock { Text = f.prefixe, FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (r != null && r.image.StartsWith("https://"))
        {
            var image = new Image { Stretch = Stretch.Uniform, Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(r.image)) { DecodePixelWidth = 72 } };
            var lettres = cadre.Child;
            image.ImageFailed += (_, _) => { cadre.Child = lettres; };
            cadre.Background = new SolidColorBrush(Microsoft.UI.Colors.White);
            cadre.Child = image;
        }
        return cadre;
    }

    /// Schéma, étiquettes et tableaux, refaits à chaque modification (panneaux neufs : un élément ne peut pas changer de parent).
    void Recalculer()
    {
        sortie.Children.Clear();
        if (tableau.appareils.Count == 0) return;
        var r = Tableau.compute(tableau);
        var boutons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var schema = new Button { Content = "Schéma unifilaire PDF" };
        schema.Click += async (_, _) => await SchemaPdf();
        var etiquettes = new Button { Content = "Étiquettes PDF (à l'échelle)", Style = (Style)Application.Current.Resources["AccentButtonStyle"] };
        etiquettes.Click += async (_, _) => await EtiquettesPdf();
        var note = new Button { Content = "Note PDF" };
        note.Click += async (_, _) => await NotePdf_();
        foreach (var b in new[] { schema, etiquettes, note }) boutons.Children.Add(b);
        sortie.Children.Add(boutons);

        var bloc = new StackPanel { Spacing = 6 };
        bloc.Children.Add(PidDraw.Vue(TableauDraw.Unifilaire(tableau, r)));
        sortie.Children.Add(Ui.Card(bloc, 12));
        var apercu = new StackPanel { Spacing = 6 };
        apercu.Children.Add(Ui.Text("Étiquettes de repères (aperçu)", 15, bold: true));
        apercu.Children.Add(PidDraw.Vue(TableauDraw.Apercu(tableau, Tableau.etiquettes(tableau))));
        apercu.Children.Add(Ui.Text("Le PDF « Étiquettes » est à l'échelle 1 : imprime-le à 100 %, découpe les bandes et colle-les au-dessus des appareils.", 12, color: Ui.Secondaire));
        sortie.Children.Add(Ui.Card(apercu, 12));
        var resultats = new StackPanel { Spacing = 14 };
        ResultsView.Fill(resultats, Tableau.note(tableau), Tableau.references, Tableau.limits, figures: false);
        sortie.Children.Add(resultats);
    }

    // MARK: Catalogue à parcourir

    void ConstruireChoix()
    {
        choix.Children.Clear();
        if (!catalogueOuvert) return;
        var mots = Assistant.norm(filtre).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (var (marque, refs) in Tableau.parMarque())
        {
            if (marque == "Générique" || (marqueChoisie.Length > 0 && marque != marqueChoisie)) continue;
            var l = refs.Where(r => mots.All(m => Assistant.norm($"{marque} {Tableau.famille(r.famille).nom} {r.reference} {r.designation}").Contains(m))).ToList();
            if (l.Count == 0) continue;
            var titre = Ui.Text($"{marque} ({l.Count})", 15, bold: true);
            titre.Margin = new Thickness(0, 10, 0, 2);
            choix.Children.Add(titre);
            foreach (var r in l)
            {
                var g = new Grid { ColumnSpacing = 10 };
                foreach (double w in new double[] { 44, 40, 420, 150, 160 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var plus = new Button { Content = "＋", Padding = new Thickness(10, 2, 10, 3) };
                plus.Click += (_, _) => Ajouter(r.famille, r.id);
                Case(g, plus, 0);
                Case(g, Vignette(Tableau.famille(r.famille), r), 1);
                Case(g, Ui.Text(r.designation, 13), 2);
                Case(g, Ui.Text(r.reference, 13, bold: true), 3);
                Case(g, Ui.Text(Tableau.famille(r.famille).nom, 12, color: Ui.Secondaire), 4);
                var source = new HyperlinkButton { Content = "Source", Padding = new Thickness(4, 0, 4, 0) };
                ToolTipService.SetToolTip(source, r.source);
                source.Click += (_, _) => Fichiers.Ouvrir(r.source);
                Case(g, source, 5);
                choix.Children.Add(g);
            }
        }
    }

    // MARK: Photo du tableau

    void Bilan(string titre, string detail, List<string>? reste = null)
    {
        var bloc = new StackPanel { Spacing = 4 };
        bloc.Children.Add(Ui.Text(titre, 13, bold: true));
        bloc.Children.Add(Ui.Text(detail, 13, color: Ui.Secondaire));
        if (reste is { Count: > 0 })
        {
            var t = Ui.Text("Lu sur la photo mais pas compris (à vérifier)", 13, bold: true);
            t.Margin = new Thickness(0, 6, 0, 0);
            bloc.Children.Add(t);
            bloc.Children.Add(Ui.Text(string.Join(" · ", reste.Take(30)), 12, color: Ui.Secondaire));
        }
        etat.Children.Add(Ui.Card(bloc, 12));
    }

    void Remplir(TableauReel lu)
    {
        tableau.appareils.Clear();
        tableau.appareils.AddRange(lu.appareils);
        tableau.name = lu.name;
        ConstruireListe();
        Recalculer();
    }

    async Task LirePhoto()
    {
        var fichier = await Fichiers.Choisir(fenetre, [".jpg", ".jpeg", ".png", ".pdf"]);
        if (fichier == null) return;
        photo = fichier;
        await Lire(avecIA: false);
    }

    void Rappel(bool relireIA)
    {
        if (photo == null) return;
        var l = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var nom = Ui.Text("📷 " + Path.GetFileName(photo), 13, bold: true);
        nom.VerticalAlignment = VerticalAlignment.Center;
        l.Children.Add(nom);
        var ouvrir = new HyperlinkButton { Content = "Ouvrir" };
        ouvrir.Click += (_, _) => Fichiers.Ouvrir(photo);
        l.Children.Add(ouvrir);
        if (relireIA)
        {
            var ia = new Button { Content = "Relire avec l'IA" };
            ia.Click += async (_, _) => await Lire(avecIA: true);
            l.Children.Add(ia);
        }
        etat.Children.Add(l);
    }

    /// D'abord la reconnaissance de texte de Windows (hors ligne) ; l'IA réglée dans « Lecture des plans » sur demande ou en secours.
    async Task Lire(bool avecIA)
    {
        etat.Children.Clear();
        if (photo == null) return;
        string nom = "Tableau — " + Path.GetFileNameWithoutExtension(photo);
        importer.IsEnabled = false;
        try
        {
            if (!avecIA)
            {
                var rangees = await PhotoTableau.Rangees(photo);
                var (lu, reste) = Tableau.depuisMarquages(rangees, nom);
                if (lu.appareils.Count >= 2)
                {
                    Rappel(relireIA: true);
                    Bilan($"{lu.appareils.Count} appareils lus sur la photo, sans IA",
                          "Lu par la reconnaissance de texte de Windows (marquages « C16 », « 40A 30mA »…). Vérifie chaque ligne : rangée, caractéristiques, et surtout quel différentiel alimente quel disjoncteur (colonne « Amont »).", reste);
                    Remplir(lu);
                    return;
                }
            }
            string reponse;
            etat.Children.Add(new ProgressRing { IsActive = true, Width = 20, Height = 20, HorizontalAlignment = HorizontalAlignment.Left });
            if (Store.D.LecturePlans == "ollama")
            {
                var modeles = await PlanLocal.Modeles();
                if (modeles == null || modeles.Count == 0) { etat.Children.Clear(); Rappel(false); Bilan("Lecture impossible", "La photo n'a pas de marquages lisibles sans IA, et Ollama ne répond pas ou n'a pas de modèle. Ajoute les appareils à la main : c'est le plus sûr."); return; }
                string modele = modeles.Contains(Store.D.ModeleOllama) ? Store.D.ModeleOllama : modeles[0];
                reponse = await PlanLocal.Demander(photo, modele, Tableau.consigneLecture, "Voici la photo du tableau. Relève les appareils.", null, cote: 3000);
            }
            else
            {
                if (!CleIA.Presente) { etat.Children.Clear(); Rappel(false); Bilan("Clé d'accès IA nécessaire", "La photo n'a pas de marquages lisibles sans IA. Ajoute ta clé dans « Mon profil », ou choisis l'IA locale dans l'onglet Câblage de chaufferie (« Lecture des plans »)."); return; }
                if (!await Dialogues.Confirmer(XamlRoot, "Envoyer cette photo à l'IA ?", $"« {Path.GetFileName(photo)} » sera envoyée au service Claude d'Anthropic. Ce service est payant à l'usage. Évite une photo où l'on voit un nom ou une adresse.", "Envoyer"))
                { etat.Children.Clear(); Rappel(false); return; }
                reponse = await PlanPapier.Demander(photo, Tableau.consigneLecture, "Voici la photo du tableau. Relève les appareils.");
            }
            var (luIA, verifier) = Tableau.depuisLecture(reponse, nom);
            etat.Children.Clear();
            Rappel(relireIA: true);
            if (luIA.appareils.Count == 0) { Bilan("L'IA n'a reconnu aucun appareil", "Ajoute les appareils à la main avec la recherche ou les boutons.", verifier); return; }
            Bilan($"{luIA.appareils.Count} appareils proposés par l'IA", "Une IA se trompe souvent sur une photo de tableau : compare chaque ligne avec le tableau réel.", verifier);
            Remplir(luIA);
        }
        catch (Exception e) { etat.Children.Clear(); Rappel(true); etat.Children.Add(Ui.Info(false, "Lecture impossible", e.Message)); }
        finally { importer.IsEnabled = true; }
    }

    // MARK: Exports

    async Task SchemaPdf()
    {
        var chemin = await Fichiers.Enregistrer(fenetre, tableau.name + " - unifilaire", "Document PDF", ".pdf");
        if (chemin == null) return;
        try { NotePdf.WritePlan(chemin, tableau.name, TableauDraw.Unifilaire(tableau, Tableau.compute(tableau))); sortie.Children.Insert(0, Ui.Info(true, "Schéma enregistré", chemin, chemin)); }
        catch (Exception e) { sortie.Children.Insert(0, Ui.Info(false, "PDF impossible", e.Message)); }
    }

    async Task EtiquettesPdf()
    {
        var chemin = await Fichiers.Enregistrer(fenetre, tableau.name + " - étiquettes", "Document PDF", ".pdf");
        if (chemin == null) return;
        try { TableauDraw.EtiquettesPdf(chemin, tableau, Tableau.etiquettes(tableau), Store.D.PasModule); sortie.Children.Insert(0, Ui.Info(true, "Étiquettes enregistrées", chemin, chemin)); }
        catch (Exception e) { sortie.Children.Insert(0, Ui.Info(false, "PDF impossible", e.Message)); }
    }

    async Task NotePdf_()
    {
        var ctx = await Dialogues.Note(XamlRoot, "", "A", "", "");
        if (ctx == null) return;
        var chemin = await Fichiers.Enregistrer(fenetre, tableau.name + " - note", "Document PDF", ".pdf");
        if (chemin == null) return;
        try
        {
            NotePdf.Write(chemin, tableau.name, "Schémas électriques", Tableau.summary, [], Tableau.note(tableau), Tableau.references, Tableau.limits, ctx, Store.Header,
                          schema: TableauDraw.Unifilaire(tableau, Tableau.compute(tableau)));
            sortie.Children.Insert(0, Ui.Info(true, "Note enregistrée", chemin, chemin));
        }
        catch (Exception e) { sortie.Children.Insert(0, Ui.Info(false, "PDF impossible", e.Message)); }
    }
}
