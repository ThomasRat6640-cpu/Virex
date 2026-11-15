// Section Schémas P&ID : on décrit l'installation en texte, le cœur génère le schéma et le calcule
// (tronçons, HMT, vannes d'équilibrage). Ici : saisie, dessin, tableaux et export DXF. Aucun calcul.
using CalculLibre.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CalculLibre.Windows;

sealed class PidView : UserControl
{
    static readonly string[] exemples =
    [
        "Chaudière gaz 24 kW, 2 circuits radiateurs, 1 circuit plancher chauffant, ballon ECS",
        "Pompe à chaleur 12 kW, plancher chauffant, bouteille de découplage, ballon ECS",
        "Chauffe-eau solaire 4 m2 avec ballon et appoint électrique",
        "Chambre froide positive 6 kW au R32",
    ];

    readonly MainWindow fenetre;
    readonly TextBox texte;
    readonly StackPanel sortie = new() { Spacing = 14 };
    readonly StackPanel resultats = new() { Spacing = 14 };
    Schema? schema;

    /// `description` : texte à dessiner tout de suite (demande venue de la mini IA).
    public PidView(MainWindow fenetre, string? description = null)
    {
        this.fenetre = fenetre;
        var page = new StackPanel { Spacing = 12, Padding = new Thickness(32, 28, 32, 32), MaxWidth = 1150, HorizontalAlignment = HorizontalAlignment.Left };
        page.Children.Add(Ui.Text("Schémas P&ID", 28, bold: true));
        page.Children.Add(Ui.Text("Décris ton installation en quelques mots. Le schéma est dessiné, puis calculé : tronçons, pertes de charge, HMT des pompes, vannes d'équilibrage.", 14, color: Ui.Secondaire));

        texte = new TextBox
        {
            PlaceholderText = "Exemple : chaudière gaz 24 kW, 4 radiateurs, ballon ECS 200 L",
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 70,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        page.Children.Add(texte);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var generer = new Button { Content = "Dessiner le schéma", Style = (Style)Application.Current.Resources["AccentButtonStyle"] };
        generer.Click += (_, _) => Generer();
        actions.Children.Add(generer);
        page.Children.Add(actions);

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

    void Generer()
    {
        sortie.Children.Clear();
        schema = null;
        if (string.IsNullOrWhiteSpace(texte.Text)) return;
        try
        {
            var (s, c) = PidGen.SchemaGenerator.generer(texte.Text);
            schema = s;
            var calc = PidCalc.SchemaCalc.compute(s);

            // Ce que la mini IA a compris
            var compris = new StackPanel { Spacing = 4 };
            compris.Children.Add(Ui.Text("Ce que j'ai compris", 14, bold: true));
            foreach (var l in c.lignes) compris.Children.Add(Ui.Text("• " + l, 13));
            if (c.hypotheses.Count > 0)
            {
                var t = Ui.Text("Hypothèses prises", 13, bold: true, color: Ui.Secondaire);
                t.Margin = new Thickness(0, 6, 0, 0);
                compris.Children.Add(t);
                foreach (var l in c.hypotheses) compris.Children.Add(Ui.Text("• " + l, 13, color: Ui.Secondaire));
            }
            if (c.questions.Count > 0)
            {
                var t = Ui.Text("À préciser pour un schéma plus juste", 13, bold: true, color: Ui.Secondaire);
                t.Margin = new Thickness(0, 6, 0, 0);
                compris.Children.Add(t);
                foreach (var l in c.questions) compris.Children.Add(Ui.Text("• " + l, 13, color: Ui.Secondaire));
            }
            sortie.Children.Add(Ui.Card(compris));

            // Schéma
            var entete = new Grid();
            entete.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            entete.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            entete.Children.Add(ResultsView.Titre(s.name));
            var boutons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var pdf = new Button { Content = "Note de calcul PDF" };
            pdf.Click += async (_, _) => await NotePDF();
            var dxf = new Button { Content = "Exporter en DXF (AutoCAD)" };
            dxf.Click += async (_, _) => await ExporterDXF();
            boutons.Children.Add(pdf); boutons.Children.Add(dxf);
            Grid.SetColumn(boutons, 1);
            entete.Children.Add(boutons);
            sortie.Children.Add(entete);

            var bloc = new StackPanel { Spacing = 6 };
            bloc.Children.Add(PidDraw.View(s, calc));
            foreach (var l in SchemaGeo.figure(s).legend) bloc.Children.Add(Ui.Text(l, 12, color: Ui.Secondaire));
            sortie.Children.Add(Ui.Card(bloc, 12));

            // Calculs : mêmes données que la note du Mac (SchemaNote du cœur)
            var note = new PidCalc.SchemaNote(s);
            ResultsView.Fill(resultats, note.compute(new Inputs([], [])), note.references, note.limits, figures: false);
            sortie.Children.Add(resultats);
        }
        catch (Exception e)
        {
            sortie.Children.Add(new InfoBar { IsOpen = true, IsClosable = false, Severity = InfoBarSeverity.Error, Title = "Schéma impossible", Message = e.Message });
        }
    }

    async Task NotePDF()
    {
        if (schema == null) return;
        var ctx = await Dialogues.Note(XamlRoot, "", "A", "", "");
        if (ctx == null) return;
        var chemin = await Fichiers.Enregistrer(fenetre, schema.name, "Document PDF", ".pdf");
        if (chemin == null) return;
        try
        {
            var note = new PidCalc.SchemaNote(schema);
            NotePdf.Write(chemin, schema.name, "Schémas P&ID", note.summary, [], note.compute(new Inputs([], [])), note.references, note.limits, ctx, Store.Header,
                          schema: PidDraw.Sketch(schema, PidCalc.SchemaCalc.compute(schema)));
            sortie.Children.Insert(0, Ui.Info(true, "Note de calcul enregistrée", chemin, chemin));
        }
        catch (Exception e) { sortie.Children.Insert(0, Ui.Info(false, "PDF impossible", e.Message)); }
    }

    async Task ExporterDXF()
    {
        if (schema == null) return;
        var chemin = await Fichiers.Enregistrer(fenetre, schema.name, "Dessin DXF", ".dxf");
        if (chemin == null) return;
        try
        {
            File.WriteAllText(chemin, DXFExport.data(schema));
            sortie.Children.Insert(0, Ui.Info(true, "DXF enregistré", chemin));
        }
        catch (Exception e) { sortie.Children.Insert(0, Ui.Info(false, "Enregistrement impossible", e.Message)); }
    }
}
