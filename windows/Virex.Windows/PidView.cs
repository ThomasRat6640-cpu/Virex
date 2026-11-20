// Section Schémas P&ID : on décrit l'installation en texte (ou on fait lire un plan papier), le cœur génère
// le schéma et le calcule (tronçons, HMT, vannes d'équilibrage). Ici : saisie, dessin, tableaux, exports,
// enregistrement dans un projet. Aucun calcul.
using System.Text.Json.Nodes;
using Virex.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Virex.Windows;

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
    readonly StackPanel etat = new() { Spacing = 6 };
    readonly StackPanel sortie = new() { Spacing = 14 };
    StackPanel resultats = new() { Spacing = 14 };
    /// Recréés à chaque dessin : un élément d'interface ne peut avoir qu'un parent, et l'ancien cadre le garderait sinon.
    StackPanel blocPlan = new() { Spacing = 6 };
    readonly Button lire = new() { Content = "Lire un plan papier…" };
    /// L'IA de Virex range la description dans une fiche, le cœur compose le schéma pièce par pièce.
    readonly Button composer = new() { Content = "Composer avec l'IA" };
    ComboBox? choix;
    Button? boutonEnregistrer;
    Schema? schema;
    Project? projet;
    SavedSchema? enregistre;
    PidGen.SchemaGenerator.Comprehension? compris;

    /// Schéma dessiné, gardé pour le redessiner tel quel quand la page est reconstruite (mode terrain).
    public sealed record EtatPid(string Texte, Schema Schema, PidGen.SchemaGenerator.Comprehension? Compris, Project? Projet, SavedSchema? Enregistre);
    public EtatPid? Etat() => schema == null ? null : new(texte.Text, schema, compris, projet, enregistre);

    /// `description` : texte à dessiner tout de suite (demande venue de la mini IA).
    /// `projet` et `enregistre` : schéma rouvert depuis un projet. `reprise` : schéma déjà dessiné, remis tel quel.
    public PidView(MainWindow fenetre, string? description = null, Project? projet = null, SavedSchema? enregistre = null, EtatPid? reprise = null)
    {
        this.fenetre = fenetre;
        this.projet = reprise?.Projet ?? projet;
        this.enregistre = reprise?.Enregistre ?? enregistre;
        var page = new StackPanel { Spacing = 12, Padding = new Thickness(32, 28, 32, 32), MaxWidth = 1150, HorizontalAlignment = HorizontalAlignment.Left };
        page.Children.Add(Ui.Text("Schémas P&ID", 28, bold: true));
        page.Children.Add(Ui.Text("Décris ton installation en quelques mots, ou fais lire un plan papier. Le schéma est dessiné, puis calculé : tronçons, pertes de charge, HMT des pompes, vannes d'équilibrage.", 14, color: Ui.Secondaire));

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
        Ui.Raccourci(generer, global::Windows.System.VirtualKey.Enter);
        generer.Click += (_, _) => Generer();
        lire.Click += async (_, _) => await LirePlan();
        composer.Click += async (_, _) => await ComposerTexte();
        actions.Children.Add(generer);
        if (PlanPapier.Disponible) actions.Children.Add(composer);
        actions.Children.Add(lire);
        page.Children.Add(actions);
        page.Children.Add(etat);

        page.Children.Add(Ui.Text("Exemples", 13, bold: true, color: Ui.Secondaire));
        foreach (var e in exemples)
        {
            var b = new HyperlinkButton { Content = e, Padding = new Thickness(0, 2, 0, 2) };
            b.Click += (_, _) => { texte.Text = e; Generer(); };
            page.Children.Add(b);
        }

        page.Children.Add(sortie);
        Content = new ScrollViewer { Content = page };

        if (reprise != null) { texte.Text = reprise.Texte; Montrer(reprise.Schema, reprise.Compris); }
        else if (enregistre != null)
        {
            // Schéma enregistré : on le rouvre tel qu'il a été gardé, sans le régénérer.
            texte.Text = enregistre.Texte;
            try { Montrer(Pid.fromJson((JsonObject)JsonNode.Parse(enregistre.Json)!), null); }
            catch (Exception e) { sortie.Children.Add(Ui.Info(false, "Schéma illisible", e.Message)); }
        }
        else if (!string.IsNullOrWhiteSpace(description)) { texte.Text = description; Generer(); }
    }

    void Generer()
    {
        sortie.Children.Clear();
        schema = null;
        if (string.IsNullOrWhiteSpace(texte.Text)) return;
        try
        {
            var (s, c) = PidGen.SchemaGenerator.generer(texte.Text);
            Montrer(s, c);
        }
        catch (Exception e) { sortie.Children.Add(Ui.Info(false, "Schéma impossible", e.Message)); }
    }

    void Montrer(Schema s, PidGen.SchemaGenerator.Comprehension? c)
    {
        sortie.Children.Clear();
        blocPlan = new StackPanel { Spacing = 6 };
        resultats = new StackPanel { Spacing = 14 };
        schema = s;
        compris = c;
        var calc = PidCalc.SchemaCalc.compute(s);

        if (c != null)
        {
            // Ce que la mini IA a compris
            var compris = new StackPanel { Spacing = 4 };
            compris.Children.Add(Ui.Text("Ce que j'ai compris", 14, bold: true));
            foreach (var l in c.lignes) compris.Children.Add(Ui.Text("• " + l, 13));
            void Liste(string titre, List<string> lignes)
            {
                if (lignes.Count == 0) return;
                var t = Ui.Text(titre, 13, bold: true, color: Ui.Secondaire);
                t.Margin = new Thickness(0, 6, 0, 0);
                compris.Children.Add(t);
                foreach (var l in lignes) compris.Children.Add(Ui.Text("• " + l, 13, color: Ui.Secondaire));
            }
            Liste("Hypothèses prises", c.hypotheses);
            Liste("À préciser pour un schéma plus juste", c.questions);
            sortie.Children.Add(Ui.Card(compris));
        }

        // Titre et actions
        sortie.Children.Add(ResultsView.Titre(s.name));
        var boutons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        boutonEnregistrer = new Button { Content = enregistre != null ? "Mettre à jour dans le projet" : "Enregistrer dans un projet" };
        boutonEnregistrer.Click += async (_, _) => await Enregistrer();
        var plan = new Button { Content = "Plan PDF" };
        plan.Click += async (_, _) => await PlanPDF();
        var pdf = new Button { Content = "Note de calcul PDF" };
        pdf.Click += async (_, _) => await NotePDF();
        var dxf = new Button { Content = "Exporter en DXF (AutoCAD)" };
        dxf.Click += async (_, _) => await ExporterDXF();
        Ui.Raccourci(pdf, global::Windows.System.VirtualKey.P);
        Ui.Raccourci(boutonEnregistrer, global::Windows.System.VirtualKey.S);
        foreach (var b in new[] { boutonEnregistrer, plan, pdf, dxf }) boutons.Children.Add(b);
        sortie.Children.Add(boutons);
        if (projet != null && enregistre != null) sortie.Children.Add(Ui.Text($"📁 {projet.Name} — {enregistre.Titre}", 12, color: Ui.Secondaire));

        // Choix du cartouche : le même à l'écran, dans les PDF et dans l'export AutoCAD
        var noms = new List<string> { "Cartouche standard", "Sans cartouche" };
        noms.AddRange(Store.D.Cartouches.Select(x => x.Nom));
        string voulu = enregistre?.Cartouche ?? Store.D.CartoucheChoisi;
        int deja = Store.D.Cartouches.FindIndex(x => x.Id == voulu);
        choix = new ComboBox { Header = "Cartouche du plan (facultatif)", ItemsSource = noms, MinWidth = 280, SelectedIndex = deja >= 0 ? deja + 2 : (voulu == "aucun" ? 1 : 0) };
        choix.SelectionChanged += (_, _) =>
        {
            Store.D.CartoucheChoisi = CartoucheChoisi();
            Store.Save();
            DessinerPlan(calc);
        };
        var ligneCartouche = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        ligneCartouche.Children.Add(choix);
        var gerer = new HyperlinkButton { Content = "Créer ou modifier mes cartouches", VerticalAlignment = VerticalAlignment.Bottom };
        gerer.Click += (_, _) => fenetre.MontrerProfil();
        ligneCartouche.Children.Add(gerer);
        sortie.Children.Add(ligneCartouche);

        sortie.Children.Add(Ui.Card(blocPlan, 12));
        DessinerPlan(calc);
        // Contrôle hydraulique du cœur (Hydro.Verificateur), sous le plan, comme sur Mac ; refait à chaque nouveau schéma
        if (s.kind == SchemaKind.hydraulique) sortie.Children.Add(ControleHydro(s));

        // Calculs : mêmes données que la note du Mac (SchemaNote du cœur)
        var note = new PidCalc.SchemaNote(s);
        ResultsView.Fill(resultats, note.compute(new Inputs([], [])), note.references, note.limits, figures: false);
        sortie.Children.Add(resultats);
    }

    /// Bloc « Contrôle hydraulique » : bilan (rouge s'il y a un bloquant, orange un avertissement, vert sinon), puis chaque constat
    /// du vérificateur du cœur (pastille de gravité, message, organe, source), bloquants d'abord. Rien n'est calculé ici.
    internal static FrameworkElement ControleHydro(Schema s)
    {
        List<Virex.Core.Hydro.Constat> v;
        try { v = Virex.Core.Hydro.Verificateur.verifier(s); }
        catch (Exception e) { return Ui.Info(false, "Contrôle hydraulique impossible", e.Message); }
        int nb = v.Count(c => c.Gravite == Virex.Core.Hydro.Gravite.Bloquant), na = v.Count(c => c.Gravite == Virex.Core.Hydro.Gravite.Avertissement), nc = v.Count - nb - na;
        var etat = nb > 0 ? Status.fail : na > 0 ? Status.warning : Status.ok;
        var bloc = new StackPanel { Spacing = 6 };
        var titre = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        titre.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 12, Height = 12, Fill = Ui.StatusBrush(etat), VerticalAlignment = VerticalAlignment.Center });
        string Pluriel(int n, string mot) => $"{n} {mot}{(n > 1 ? "s" : "")}";
        titre.Children.Add(Ui.Text(nb + na == 0 ? "Contrôle hydraulique : rien à corriger" : $"Contrôle hydraulique : {Pluriel(nb, "bloquant")}, {Pluriel(na, "avertissement")}", 15, bold: true, color: Ui.StatusBrush(etat)));
        if (nc > 0) { var t = Ui.Text(Pluriel(nc, "conseil"), 13, color: Ui.Secondaire); t.VerticalAlignment = VerticalAlignment.Center; titre.Children.Add(t); }
        bloc.Children.Add(titre);
        foreach (var c in v)
        {
            var ligne = new Grid { ColumnSpacing = 8 };
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var g = c.Gravite switch { Virex.Core.Hydro.Gravite.Bloquant => Status.fail, Virex.Core.Hydro.Gravite.Avertissement => Status.warning, _ => Status.info };
            var pastille = new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 8, Height = 8, Fill = Ui.StatusBrush(g), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 6, 0, 0) };
            var texte = new StackPanel { Spacing = 1 };
            texte.Children.Add(Ui.Text(c.Organe.Length > 0 ? $"{c.Organe} : {c.Message}" : c.Message, 13));
            if (c.Source.Length > 0) texte.Children.Add(Ui.Text(c.Source, 11, color: Ui.Secondaire));
            Grid.SetColumn(texte, 1);
            ligne.Children.Add(pastille); ligne.Children.Add(texte);
            bloc.Children.Add(ligne);
        }
        bloc.Children.Add(Ui.Text("Schéma de principe proposé, à valider avant exécution.", 12, color: Ui.Secondaire));
        return Ui.Card(bloc);
    }

    /// Identifiant du cartouche choisi : "" standard, "aucun", ou l'identifiant d'un modèle.
    string CartoucheChoisi()
    {
        int i = choix?.SelectedIndex ?? 0, k = i - 2;
        return k >= 0 && k < Store.D.Cartouches.Count ? Store.D.Cartouches[k].Id : (i == 1 ? "aucun" : "");
    }

    /// Cartouche choisi dans la liste : standard, aucun, ou un modèle personnalisé.
    CartoucheModele Modele()
    {
        string id = CartoucheChoisi();
        var perso = Store.D.Cartouches.FirstOrDefault(x => x.Id == id);
        return perso != null ? perso.VersCoeur() : (id == "aucun" ? Cartouche.Aucun : Cartouche.Standard);
    }

    void DessinerPlan(PidCalc.SchemaResults calc)
    {
        blocPlan.Children.Clear();
        if (schema == null) return;
        blocPlan.Children.Add(PidDraw.Vue(PidDraw.Plan(schema, calc, Modele(), logo: Store.Header.Logo)));
        foreach (var l in SchemaGeo.figure(schema).legend) blocPlan.Children.Add(Ui.Text(l, 12, color: Ui.Secondaire));
    }

    // MARK: Plan papier

    /// Fait lire une photo, un scan ou un PDF de plan par l'IA de Virex (sans internet), qui compose le schéma pièce par pièce.
    async Task LirePlan()
    {
        etat.Children.Clear();
        if (!PlanPapier.Disponible) { etat.Children.Add(Ui.Info(false, "IA absente", PlanPapier.Absente)); return; }
        var fichier = await Fichiers.Choisir(fenetre, [".jpg", ".jpeg", ".png", ".pdf"]);
        if (fichier == null) return;
        var attente = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        attente.Children.Add(new ProgressRing { IsActive = true, Width = 20, Height = 20 });
        attente.Children.Add(Ui.Text("L'IA lit le plan et compose le schéma… Cela prend une à deux minutes.", 13));
        etat.Children.Add(attente);
        lire.IsEnabled = false;
        try
        {
            var (s, c) = await PlanPapier.Composer(fichier);
            etat.Children.Clear();
            Montrer(s, c);
        }
        catch (Exception e) { etat.Children.Clear(); etat.Children.Add(Ui.Info(false, "Lecture impossible", e.Message)); }
        finally { lire.IsEnabled = true; }
    }

    /// Range la description écrite dans une fiche (générateurs, départs, émetteurs) et compose le schéma pièce par pièce.
    async Task ComposerTexte()
    {
        var t = texte.Text.Trim();
        if (t.Length < 4) return;
        etat.Children.Clear();
        if (!PlanPapier.Disponible) { etat.Children.Add(Ui.Info(false, "IA absente", PlanPapier.Absente)); return; }
        var attente = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        attente.Children.Add(new ProgressRing { IsActive = true, Width = 20, Height = 20 });
        attente.Children.Add(Ui.Text("L'IA compose le schéma… (10 à 30 secondes)", 13));
        etat.Children.Add(attente);
        composer.IsEnabled = false;
        try
        {
            var (s, c) = await PlanPapier.ComposerTexte(t);
            etat.Children.Clear();
            Montrer(s, c);
        }
        catch (Exception e) { etat.Children.Clear(); etat.Children.Add(Ui.Info(false, "Composition impossible", e.Message)); }
        finally { composer.IsEnabled = true; }
    }

    // MARK: Enregistrement et exports

    async Task Enregistrer()
    {
        if (schema == null) return;
        var res = await Dialogues.EnregistrerSchema(XamlRoot, schema.name, projet, enregistre);
        if (res == null) return;
        (projet, enregistre) = res.Value;
        enregistre.Texte = texte.Text;
        enregistre.Json = Pid.toJson(schema).ToJsonString();
        enregistre.Cartouche = CartoucheChoisi();
        Store.SaveSchema(enregistre, projet.Id);
        if (boutonEnregistrer != null) boutonEnregistrer.Content = "Mettre à jour dans le projet";
        sortie.Children.Insert(0, Ui.Info(true, "Schéma enregistré", $"« {enregistre.Titre} » dans le projet « {projet.Name} »."));
    }

    /// Le plan seul, sur une feuille A3 en paysage, avec son cadre et son cartouche.
    async Task PlanPDF()
    {
        if (schema == null) return;
        var chemin = await Fichiers.Enregistrer(fenetre, schema.name + " - plan", "Document PDF", ".pdf");
        if (chemin == null) return;
        try
        {
            NotePdf.WritePlan(chemin, schema.name, PidDraw.Plan(schema, PidCalc.SchemaCalc.compute(schema), Modele(), format: "A3", designWidth: 1150, hauteur: 800, logo: Store.Header.Logo));
            sortie.Children.Insert(0, Ui.Info(true, "Plan enregistré", chemin, chemin));
        }
        catch (Exception e) { sortie.Children.Insert(0, Ui.Info(false, "PDF impossible", e.Message)); }
    }

    async Task NotePDF()
    {
        if (schema == null) return;
        var ctx = await Dialogues.Note(XamlRoot, projet?.Name ?? "", "A", projet?.ClientLine ?? "", "");
        if (ctx == null) return;
        var chemin = await Fichiers.Enregistrer(fenetre, schema.name, "Document PDF", ".pdf");
        if (chemin == null) return;
        try
        {
            var note = new PidCalc.SchemaNote(schema);
            NotePdf.Write(chemin, schema.name, "Schémas P&ID", note.summary, [], note.compute(new Inputs([], [])), note.references, note.limits, ctx, Store.Header,
                          schema: PidDraw.Plan(schema, PidCalc.SchemaCalc.compute(schema), Modele(), logo: Store.Header.Logo));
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
            File.WriteAllText(chemin, DXFExport.data(schema, modele: Modele()));
            sortie.Children.Insert(0, Ui.Info(true, "DXF enregistré", chemin));
        }
        catch (Exception e) { sortie.Children.Insert(0, Ui.Info(false, "Enregistrement impossible", e.Message)); }
    }
}
