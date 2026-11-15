// Schémas électriques, câblage de chaufferie : on décrit l'installation comme pour un schéma P&ID, le cœur génère
// le schéma hydraulique puis en déduit le câblage (régulateur, sondes, circulateurs, vannes). Aucun calcul ici.
using CalculLibre.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CalculLibre.Windows;

sealed class CablageView : UserControl
{
    internal static readonly string[] exemples =
    [
        "Chaudière gaz 24 kW, 2 circuits radiateurs, 1 circuit plancher chauffant, ballon ECS",
        "Pompe à chaleur 12 kW, plancher chauffant, bouteille de découplage, ballon ECS",
        "Chauffe-eau solaire 4 m2 avec ballon et appoint électrique",
    ];

    readonly MainWindow fenetre;
    readonly TextBox texte;
    readonly StackPanel sortie = new() { Spacing = 14 };
    readonly StackPanel resultats = new() { Spacing = 14 };
    Schema? schema;

    public CablageView(MainWindow fenetre, string? description = null)
    {
        this.fenetre = fenetre;
        var page = new StackPanel { Spacing = 12, Padding = new Thickness(32, 28, 32, 32), MaxWidth = 1150, HorizontalAlignment = HorizontalAlignment.Left };
        page.Children.Add(Ui.Text("Schémas électriques", 28, bold: true));
        page.Children.Add(ElecView.Onglets(fenetre, cablage: true));
        page.Children.Add(Ui.Text("Décris ta chaufferie comme pour un schéma P&ID. Le câblage électrique en est déduit : un câble par sonde, circulateur, vanne motorisée et générateur, avec ses bornes sur le régulateur.", 14, color: Ui.Secondaire));

        texte = new TextBox
        {
            PlaceholderText = "Exemple : chaudière gaz 24 kW, 2 circuits radiateurs, ballon ECS",
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 70,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        page.Children.Add(texte);

        var generer = new Button { Content = "Dessiner le câblage", Style = (Style)Application.Current.Resources["AccentButtonStyle"] };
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

    static string Titre(Schema s) => "Câblage électrique — " + s.name;

    void Generer()
    {
        sortie.Children.Clear();
        schema = null;
        if (string.IsNullOrWhiteSpace(texte.Text)) return;
        try
        {
            var (s, _) = PidGen.SchemaGenerator.generer(texte.Text);
            var note = Cablage.note(s);
            if (note.error != null) { sortie.Children.Add(Ui.Info(false, "Câblage impossible", note.error)); return; }
            schema = s;

            sortie.Children.Add(ResultsView.Titre(Titre(s)));
            var boutons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var plan = new Button { Content = "Schéma PDF" };
            plan.Click += async (_, _) => await PlanPDF();
            var pdf = new Button { Content = "Note de calcul PDF" };
            pdf.Click += async (_, _) => await NotePDF();
            var hydraulique = new Button { Content = "Voir le schéma hydraulique" };
            hydraulique.Click += (_, _) => fenetre.MontrerSchemas(texte.Text);
            var tableau = new Button { Content = "Faire le tableau électrique" };
            tableau.Click += (_, _) => fenetre.MontrerSchemasElectriques(Cablage.texteTableau(s));
            foreach (var b in new[] { plan, pdf, hydraulique, tableau }) boutons.Children.Add(b);
            sortie.Children.Add(boutons);

            var bloc = new StackPanel { Spacing = 6 };
            bloc.Children.Add(PidDraw.Vue(CablageDraw.Sketch(Titre(s), Cablage.compute(s))));
            bloc.Children.Add(Ui.Text("En haut : le régulateur et ses bornes. En bas : les appareils du schéma hydraulique. Chaque trait est un câble, avec son repère (W) et son type.", 12, color: Ui.Secondaire));
            sortie.Children.Add(Ui.Card(bloc, 12));

            ResultsView.Fill(resultats, note, Cablage.references, Cablage.limits, figures: false);
            sortie.Children.Add(resultats);
        }
        catch (Exception e) { sortie.Children.Add(Ui.Info(false, "Câblage impossible", e.Message)); }
    }

    /// Le schéma seul, sur une feuille A3 en paysage.
    async Task PlanPDF()
    {
        if (schema == null) return;
        var chemin = await Fichiers.Enregistrer(fenetre, Titre(schema), "Document PDF", ".pdf");
        if (chemin == null) return;
        try
        {
            NotePdf.WritePlan(chemin, Titre(schema), CablageDraw.Sketch(Titre(schema), Cablage.compute(schema)));
            sortie.Children.Insert(0, Ui.Info(true, "Schéma enregistré", chemin, chemin));
        }
        catch (Exception e) { sortie.Children.Insert(0, Ui.Info(false, "PDF impossible", e.Message)); }
    }

    async Task NotePDF()
    {
        if (schema == null) return;
        var ctx = await Dialogues.Note(XamlRoot, "", "A", "", "");
        if (ctx == null) return;
        var chemin = await Fichiers.Enregistrer(fenetre, Titre(schema) + " - note", "Document PDF", ".pdf");
        if (chemin == null) return;
        try
        {
            NotePdf.Write(chemin, Titre(schema), "Schémas électriques", Cablage.summary, [], Cablage.note(schema), Cablage.references, Cablage.limits, ctx, Store.Header,
                          schema: CablageDraw.Sketch(Titre(schema), Cablage.compute(schema)));
            sortie.Children.Insert(0, Ui.Info(true, "Note de calcul enregistrée", chemin, chemin));
        }
        catch (Exception e) { sortie.Children.Insert(0, Ui.Info(false, "PDF impossible", e.Message)); }
    }
}
