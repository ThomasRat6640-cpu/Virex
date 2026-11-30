// Section Schémas électriques : on décrit le tableau en texte, le cœur en fait la liste des circuits et les calcule
// (disjoncteurs, sections, chutes de tension, différentiels). Ici : saisie, liste modifiable, dessin, exports. Aucun calcul.
using Virex.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Virex.Windows;

sealed class ElecView : UserControl
{
    internal static readonly string[] exemples =
    [
        "Tableau mono 9 kVA, chaudière gaz, 2 circulateurs, VMC, 8 prises, éclairage",
        "Tableau mono 12 kVA, pompe à chaleur 3 kW à 20 m, chauffe-eau 3 kW, plaque de cuisson, four, lave-linge, 20 prises, 12 points lumineux",
        "Tableau tri 18 kVA, pompe 3 kW tri à 30 m, ventilateur 1,5 kW tri, régulation, éclairage, 6 prises",
    ];

    readonly MainWindow fenetre;
    readonly TextBox texte;
    readonly StackPanel sortie = new() { Spacing = 14 };
    readonly StackPanel blocPlan = new() { Spacing = 6 };
    readonly StackPanel liste = new() { Spacing = 6 };
    readonly StackPanel resultats = new() { Spacing = 14 };
    TextBlock? titre;
    ElecTableau? tableau;

    public ElecView(MainWindow fenetre, string? description = null)
    {
        this.fenetre = fenetre;
        var page = new StackPanel { Spacing = 12, Padding = new Thickness(32, 28, 32, 32), MaxWidth = 1150, HorizontalAlignment = HorizontalAlignment.Left };
        page.Children.Add(Ui.Text("Schémas électriques", 28, bold: true));
        page.Children.Add(Onglets(fenetre, "unifilaire"));
        page.Children.Add(Ui.Text("Décris ton tableau électrique en quelques mots. Le schéma unifilaire est dessiné, puis calculé : disjoncteurs, sections des câbles, chutes de tension, interrupteurs différentiels. Tu peux ensuite corriger chaque circuit dans la liste.", 14, color: Ui.Secondaire));

        texte = new TextBox
        {
            PlaceholderText = "Exemple : tableau mono 9 kVA, chaudière, 2 circulateurs, 8 prises, éclairage",
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 70,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        page.Children.Add(texte);

        var generer = new Button { Content = "Dessiner le schéma", Style = (Style)Application.Current.Resources["AccentButtonStyle"] };
        generer.Click += (_, _) => Generer();
        page.Children.Add(generer);

        page.Children.Add(Ui.Text("Exemples", 13, bold: true, color: Ui.Secondaire));
        foreach (var e in exemples)
        {
            var b = new HyperlinkButton { Content = e, Padding = new Thickness(0, 2, 0, 2) };
            b.Click += (_, _) => { texte.Text = e; Generer(); };
            page.Children.Add(b);
        }

        page.Children.Add(sortie);
        Content = new ScrollViewer { Content = page };
        if (!string.IsNullOrWhiteSpace(description)) { texte.Text = description; Generer(); }
    }

    /// Les deux types de schéma électrique : celui qui est affiché est en couleur.
    internal static FrameworkElement Onglets(MainWindow fenetre, string actif)
    {
        var ligne = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        Button Onglet(string nom, bool actif, Action aller)
        {
            var b = new Button { Content = nom };
            if (actif) b.Style = (Style)Application.Current.Resources["AccentButtonStyle"];
            else b.Click += (_, _) => aller();
            return b;
        }
        ligne.Children.Add(Onglet("Unifilaire (étude)", actif == "unifilaire", () => fenetre.MontrerSchemasElectriques()));
        ligne.Children.Add(Onglet("Tableau réalisé", actif == "tableau", () => fenetre.MontrerSchemasElectriques(tableau: true)));
        ligne.Children.Add(Onglet("Câblage de chaufferie", actif == "cablage", () => fenetre.MontrerSchemasElectriques(cablage: true)));
        return ligne;
    }

    void Generer()
    {
        sortie.Children.Clear();
        tableau = null;
        if (string.IsNullOrWhiteSpace(texte.Text)) return;
        try
        {
            var (t, c) = Elec.generer(texte.Text);
            Montrer(t, c);
        }
        catch (Exception e) { sortie.Children.Add(Ui.Info(false, "Schéma impossible", e.Message)); }
    }

    void Montrer(ElecTableau t, ElecComprehension c)
    {
        sortie.Children.Clear();
        tableau = t;

        // Ce que la lecture du texte a compris
        var compris = new StackPanel { Spacing = 4 };
        compris.Children.Add(Ui.Text("Ce que j'ai compris", 14, bold: true));
        foreach (var l in c.lignes) compris.Children.Add(Ui.Text("• " + l, 13));
        void Liste(string nom, List<string> lignes)
        {
            if (lignes.Count == 0) return;
            var entete = Ui.Text(nom, 13, bold: true, color: Ui.Secondaire);
            entete.Margin = new Thickness(0, 6, 0, 0);
            compris.Children.Add(entete);
            foreach (var l in lignes) compris.Children.Add(Ui.Text("• " + l, 13, color: Ui.Secondaire));
        }
        Liste("Hypothèses prises", c.hypotheses);
        Liste("À préciser pour un schéma plus juste", c.questions);
        sortie.Children.Add(Ui.Card(compris));

        // Titre et exports
        titre = ResultsView.Titre(t.name);
        sortie.Children.Add(titre);
        var boutons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var plan = new Button { Content = "Plan PDF" };
        plan.Click += async (_, _) => await PlanPDF();
        var pdf = new Button { Content = "Note de calcul PDF" };
        pdf.Click += async (_, _) => await NotePDF();
        boutons.Children.Add(plan);
        boutons.Children.Add(pdf);
        var dxf = new Button { Content = "Plan AutoCAD (DXF)" };
        dxf.Click += async (_, _) => { if (tableau != null) await PlanDraw.Dxf(fenetre, tableau.name, Virex.Core.Electrique.Plan.unifilaire(tableau, Elec.compute(tableau)), sortie); };
        boutons.Children.Add(dxf);
        // Folios puissance et commande (schéma développé) : PDF et AutoCAD
        var pcPdf = new Button { Content = "Puissance et commande PDF" };
        pcPdf.Click += async (_, _) =>
        {
            if (tableau == null) return;
            var chemin = await Fichiers.Enregistrer(fenetre, tableau.name + " - puissance et commande", "Document PDF", ".pdf");
            if (chemin == null) return;
            var p = Virex.Core.Electrique.Plan.developpe(tableau, Elec.compute(tableau));
            if (p.folios.Count == 0) { sortie.Children.Insert(0, Ui.Info(false, "Rien à dessiner", string.Join(" ", p.alertes))); return; }
            PlanDraw.Pdf(chemin, p); sortie.Children.Insert(0, Ui.Info(true, "Folios enregistrés", chemin, chemin));
        };
        var pcDxf = new Button { Content = "Puissance et commande DXF" };
        pcDxf.Click += async (_, _) => { if (tableau != null) await PlanDraw.Dxf(fenetre, tableau.name + " - puissance et commande", Virex.Core.Electrique.Plan.developpe(tableau, Elec.compute(tableau)), sortie); };
        boutons.Children.Add(pcPdf);
        boutons.Children.Add(pcDxf);
        sortie.Children.Add(boutons);

        sortie.Children.Add(Ui.Card(blocPlan, 12));

        // Liste des circuits, modifiable
        var bloc = new StackPanel { Spacing = 10 };
        bloc.Children.Add(Ui.Text("Circuits du tableau", 16, bold: true));
        bloc.Children.Add(Ui.Text("Corrige ici le nom, le type, la puissance et la longueur de câble de chaque circuit. Le schéma et les calculs suivent.", 13, color: Ui.Secondaire));
        bloc.Children.Add(liste);
        sortie.Children.Add(Ui.Card(bloc));
        ConstruireListe();

        sortie.Children.Add(resultats);
        Recalculer();
    }

    /// Redessine le schéma et refait les calculs après une modification.
    void Recalculer()
    {
        if (tableau == null) return;
        tableau.name = $"Tableau électrique {(tableau.tri ? "triphasé" : "monophasé")} {Fmt.n(tableau.abonnement, 0)} kVA";
        if (titre != null) titre.Text = tableau.name;
        blocPlan.Children.Clear();
        var note = Elec.note(tableau);
        if (note.error == null)
        {
            blocPlan.Children.Add(PidDraw.Vue(ElecDraw.Sketch(tableau, Elec.compute(tableau))));
            blocPlan.Children.Add(Ui.Text("De haut en bas : arrivée du réseau, disjoncteur de branchement, interrupteurs différentiels 30 mA (ID), disjoncteurs (Q) et départs. En orange : section augmentée pour la chute de tension.", 12, color: Ui.Secondaire));
        }
        ResultsView.Fill(resultats, note, Elec.references, Elec.limits, figures: false);
    }

    void ConstruireListe()
    {
        liste.Children.Clear();
        if (tableau == null) return;
        var t = tableau;

        // Alimentation
        var alim = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        var reseau = new ComboBox { Header = "Réseau", ItemsSource = new[] { "Monophasé 230 V", "Triphasé 400 V" }, SelectedIndex = t.tri ? 1 : 0, MinWidth = 180 };
        reseau.SelectionChanged += (_, _) =>
        {
            t.tri = reseau.SelectedIndex == 1;
            if (!t.tri) foreach (var c in t.circuits) c.tri = false;
            ConstruireListe();
            Recalculer();
        };
        var abonnement = Nombre("Abonnement (kVA)", t.abonnement, 1, 250, 3, v => t.abonnement = v);
        alim.Children.Add(reseau);
        alim.Children.Add(abonnement);
        liste.Children.Add(alim);

        var noms = Elec.types.Select(x => x.label).ToList();
        foreach (var c in t.circuits)
        {
            var ligne = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var nom = new TextBox { Header = "Nom", Text = c.label, Width = 230 };
            nom.TextChanged += (_, _) => { c.label = nom.Text.Trim(); Recalculer(); };
            NumberBox? puissance = null;
            var type = new ComboBox { Header = "Type", ItemsSource = noms, SelectedIndex = Math.Max(0, Elec.types.FindIndex(x => x.id == c.type)), Width = 210 };
            type.SelectionChanged += (_, _) =>
            {
                var avant = Elec.type(c.type);
                var apres = Elec.types[Math.Max(0, type.SelectedIndex)];
                c.type = apres.id;
                // Le nom et la puissance suivent le type tant qu'ils n'ont pas été personnalisés
                if (c.label.Length == 0 || c.label.StartsWith(avant.label)) { c.label = apres.label; nom.Text = apres.label; }
                if (c.puissance == avant.puissance) { c.puissance = apres.puissance; if (puissance != null) puissance.Value = apres.puissance; }
                Recalculer();
            };
            puissance = Nombre("Puissance (W)", c.puissance, 1, 200000, 100, v => c.puissance = v);
            var longueur = Nombre("Câble (m)", c.longueur, 0, 1000, 1, v => c.longueur = v);
            ligne.Children.Add(nom);
            ligne.Children.Add(type);
            ligne.Children.Add(puissance);
            ligne.Children.Add(longueur);
            if (t.tri)
            {
                var tri = new CheckBox { Content = "Triphasé", IsChecked = c.tri, VerticalAlignment = VerticalAlignment.Bottom, MinWidth = 0 };
                tri.Click += (_, _) => { c.tri = tri.IsChecked == true; Recalculer(); };
                ligne.Children.Add(tri);
            }
            var retirer = new Button { Content = "Retirer", VerticalAlignment = VerticalAlignment.Bottom };
            retirer.Click += (_, _) => { t.circuits.Remove(c); ConstruireListe(); Recalculer(); };
            ligne.Children.Add(retirer);
            liste.Children.Add(ligne);
        }

        var ajouter = new Button { Content = "Ajouter un circuit" };
        ajouter.Click += (_, _) =>
        {
            var defaut = Elec.type("prises");
            t.circuits.Add(new ElecCircuit { type = defaut.id, label = defaut.label, puissance = defaut.puissance });
            ConstruireListe();
            Recalculer();
        };
        liste.Children.Add(ajouter);
    }

    /// Champ numérique : la valeur est prise à la sortie du champ ou avec Entrée.
    NumberBox Nombre(string entete, double valeur, double min, double max, double pas, Action<double> regler)
    {
        var n = new NumberBox { Header = entete, Value = valeur, Minimum = min, Maximum = max, SmallChange = pas, Width = 130,
                                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
        n.ValueChanged += (_, e) =>
        {
            if (double.IsNaN(e.NewValue)) { n.Value = e.OldValue; return; }
            regler(e.NewValue);
            Recalculer();
        };
        return n;
    }

    // MARK: Exports

    /// Le schéma seul, sur une feuille A3 en paysage.
    async Task PlanPDF()
    {
        if (tableau == null) return;
        var chemin = await Fichiers.Enregistrer(fenetre, tableau.name + " - schéma", "Document PDF", ".pdf");
        if (chemin == null) return;
        try
        {
            PlanDraw.Pdf(chemin, Virex.Core.Electrique.Plan.unifilaire(tableau, Elec.compute(tableau)));
            sortie.Children.Insert(0, Ui.Info(true, "Schéma enregistré", chemin, chemin));
        }
        catch (Exception e) { sortie.Children.Insert(0, Ui.Info(false, "PDF impossible", e.Message)); }
    }

    async Task NotePDF()
    {
        if (tableau == null) return;
        var ctx = await Dialogues.Note(XamlRoot, "", "A", "", "");
        if (ctx == null) return;
        var chemin = await Fichiers.Enregistrer(fenetre, tableau.name, "Document PDF", ".pdf");
        if (chemin == null) return;
        try
        {
            NotePdf.Write(chemin, tableau.name, "Schémas électriques", Elec.summary, [], Elec.note(tableau), Elec.references, Elec.limits, ctx, Store.Header,
                          schema: ElecDraw.Sketch(tableau, Elec.compute(tableau)));
            sortie.Children.Insert(0, Ui.Info(true, "Note de calcul enregistrée", chemin, chemin));
        }
        catch (Exception e) { sortie.Children.Insert(0, Ui.Info(false, "PDF impossible", e.Message)); }
    }
}
