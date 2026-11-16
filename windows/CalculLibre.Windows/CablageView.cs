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
    readonly StackPanel etat = new() { Spacing = 6 };
    readonly Button lire = new() { Content = "📂 Importer un schéma hydraulique (PDF)…" };
    Schema? schema;
    /// Schéma hydraulique importé depuis les fichiers du PC (gardé tant qu'il n'est pas lu).
    string? fichierChoisi;

    public CablageView(MainWindow fenetre, string? description = null)
    {
        this.fenetre = fenetre;
        var page = new StackPanel { Spacing = 12, Padding = new Thickness(32, 28, 32, 32), MaxWidth = 1150, HorizontalAlignment = HorizontalAlignment.Left };
        page.Children.Add(Ui.Text("Schémas électriques", 28, bold: true));
        page.Children.Add(ElecView.Onglets(fenetre, cablage: true));
        page.Children.Add(Ui.Text("Décris ta chaufferie comme pour un schéma P&ID, ou fais lire un schéma hydraulique en PDF. Le câblage électrique en est déduit : un câble par sonde, circulateur, vanne motorisée et générateur, avec ses bornes sur le régulateur.", 14, color: Ui.Secondaire));

        texte = new TextBox
        {
            PlaceholderText = "Exemple : chaudière gaz 24 kW, 2 circuits radiateurs, ballon ECS",
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 70,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        page.Children.Add(texte);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var generer = new Button { Content = "Dessiner le câblage", Style = (Style)Application.Current.Resources["AccentButtonStyle"] };
        generer.Click += (_, _) => Generer();
        lire.Click += async (_, _) => await LireSchema();
        actions.Children.Add(generer);
        actions.Children.Add(lire);
        // Qui lit le schéma : l'IA locale (Ollama, sur le PC) ou le service en ligne
        var lecteur = new ComboBox { ItemsSource = new[] { "avec l'IA locale (Ollama)", "avec Claude en ligne" }, SelectedIndex = Store.D.LecturePlans == "ollama" ? 0 : 1, MinWidth = 210 };
        lecteur.SelectionChanged += (_, _) => { Store.D.LecturePlans = lecteur.SelectedIndex == 0 ? "ollama" : "claude"; Store.Save(); etat.Children.Clear(); if (fichierChoisi != null) MontrerFichier(fichierChoisi, relancer: true); };
        actions.Children.Add(lecteur);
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

    /// Le bouton ouvre tout de suite les fichiers du PC : on choisit le schéma hydraulique (PDF, photo ou scan),
    /// puis il est lu par l'IA choisie dans la liste d'à côté et le câblage est dessiné.
    async Task LireSchema()
    {
        var fichier = await Fichiers.Choisir(fenetre, [".pdf", ".jpg", ".jpeg", ".png"]);
        if (fichier == null) return;
        fichierChoisi = fichier;
        await LireFichier();
    }

    /// Rappel du fichier importé, avec de quoi en changer ou relancer la lecture.
    void MontrerFichier(string fichier, bool relancer)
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
        if (relancer)
        {
            var encore = new Button { Content = "Relancer la lecture" };
            encore.Click += async (_, _) => await LireFichier();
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

    /// Lit le fichier importé avec l'IA choisie : locale (Ollama, rien ne sort du PC) ou Claude en ligne (même lecture que
    /// « Lire un plan papier » des schémas P&ID, avec la même clé d'accès). S'il manque quelque chose, le fichier reste choisi.
    async Task LireFichier()
    {
        etat.Children.Clear();
        if (fichierChoisi is not { } fichier) return;
        if (!File.Exists(fichier)) { etat.Children.Add(Ui.Info(false, "Fichier introuvable", fichier)); return; }

        if (Store.D.LecturePlans == "ollama")
        {
            var modeles = await PlanLocal.Modeles();
            if (modeles == null || modeles.Count == 0)
            {
                MontrerFichier(fichier, relancer: true);
                var aide = new StackPanel { Spacing = 4 };
                aide.Children.Add(Ui.Text(modeles == null ? "Ollama ne répond pas sur ce PC" : "Ollama n'a encore aucun modèle pour lire ce fichier", 14, bold: true));
                if (modeles == null) aide.Children.Add(Ui.Text("Installe Ollama (gratuit) depuis ollama.com, puis lance-le.", 13));
                aide.Children.Add(Ui.Text("Télécharge un modèle qui lit les images, dans PowerShell. Par exemple :", 13));
                aide.Children.Add(Ui.Text("ollama pull gemma3:4b", 13, mono: true));
                aide.Children.Add(Ui.Text("Puis clique sur « Relancer la lecture » : ton fichier est gardé. Tu peux aussi choisir « avec Claude en ligne » dans la liste.", 13));
                aide.Children.Add(Ui.Text("Sans carte graphique, la lecture d'un schéma peut prendre plusieurs minutes.", 12, color: Ui.Secondaire));
                etat.Children.Add(Ui.Card(aide, 12));
                return;
            }
            // Un seul modèle, ou celui déjà choisi : on lit tout de suite. Sinon on demande lequel, une fois.
            string? modele = modeles.Contains(Store.D.ModeleOllama) ? Store.D.ModeleOllama : modeles.Count == 1 ? modeles[0] : null;
            if (modele == null)
            {
                MontrerFichier(fichier, relancer: false);
                var choix = new ComboBox { Header = "Modèle local (il doit savoir lire les images)", ItemsSource = modeles, MinWidth = 280, SelectedIndex = 0 };
                var lancer = new Button { Content = "Lire avec ce modèle", VerticalAlignment = VerticalAlignment.Bottom };
                lancer.Click += async (_, _) => { Store.D.ModeleOllama = modeles[Math.Max(0, choix.SelectedIndex)]; Store.Save(); await LireFichier(); };
                var ligne = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                ligne.Children.Add(choix);
                ligne.Children.Add(lancer);
                etat.Children.Add(ligne);
                return;
            }
            Store.D.ModeleOllama = modele;
            Store.Save();
            MontrerFichier(fichier, relancer: false);
            Attente($"Lecture par « {modele} » sur ce PC… Cela peut prendre plusieurs minutes. Pour un PDF, seule la première page est lue.");
            lire.IsEnabled = false;
            try { Lu(fichier, await PlanLocal.Lire(fichier, modele)); }
            catch (Exception e) { etat.Children.Clear(); MontrerFichier(fichier, relancer: true); etat.Children.Add(Ui.Info(false, "Lecture impossible", e.Message)); }
            finally { lire.IsEnabled = true; }
            return;
        }

        if (!CleIA.Presente)
        {
            MontrerFichier(fichier, relancer: true);
            var info = new InfoBar { IsOpen = true, IsClosable = false, Severity = InfoBarSeverity.Informational, Title = "Clé d'accès IA nécessaire",
                                     Message = "La lecture en ligne est payante à l'usage. Ajoute ta clé d'accès dans ton profil, ou choisis « avec l'IA locale (Ollama) » dans la liste. Ton fichier est gardé." };
            var aller = new Button { Content = "Ouvrir mon profil" };
            aller.Click += (_, _) => fenetre.MontrerProfil();
            info.ActionButton = aller;
            etat.Children.Add(info);
            return;
        }
        MontrerFichier(fichier, relancer: true);
        if (!await Dialogues.Confirmer(XamlRoot, "Envoyer ce schéma à l'IA ?",
                $"« {Path.GetFileName(fichier)} » sera envoyé au service Claude d'Anthropic pour être lu. Ce service est payant à l'usage, facturé sur ta clé d'accès. Rien d'autre n'est envoyé.", "Envoyer"))
            return;
        etat.Children.Clear();
        MontrerFichier(fichier, relancer: false);
        Attente("Lecture du schéma en cours… Cela peut prendre une minute.");
        lire.IsEnabled = false;
        try { Lu(fichier, await PlanPapier.Lire(fichier)); }
        catch (Exception e) { etat.Children.Clear(); MontrerFichier(fichier, relancer: true); etat.Children.Add(Ui.Info(false, "Lecture impossible", e.Message)); }
        finally { lire.IsEnabled = true; }
    }

    /// Affiche ce qui a été lu, puis dessine le câblage.
    void Lu(string fichier, PlanPapier.Lecture lu)
    {
        {
            etat.Children.Clear();
            texte.Text = lu.Description;
            var bloc = new StackPanel { Spacing = 4 };
            bloc.Children.Add(Ui.Text($"Lu dans « {Path.GetFileName(fichier)} »", 13, bold: true));
            bloc.Children.Add(Ui.Text("La description lue est dans la case du haut. Corrige-la si besoin, puis clique sur « Dessiner le câblage ».", 13, color: Ui.Secondaire));
            if (lu.AVerifier.Count > 0)
            {
                var titre = Ui.Text("À vérifier sur le schéma (vu par l'IA, pas câblé)", 13, bold: true);
                titre.Margin = new Thickness(0, 6, 0, 0);
                bloc.Children.Add(titre);
                foreach (var l in lu.AVerifier) bloc.Children.Add(Ui.Text("• " + l, 13, color: Ui.Secondaire));
            }
            etat.Children.Add(Ui.Card(bloc, 12));
            Generer();
        }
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
