// Schémas électriques, câblage de chaufferie : on compose la liste des appareils à câbler avec les « + » (ou on la
// remplit depuis un schéma hydraulique), on choisit la référence de chacun dans le catalogue chaufferie, et le cœur
// en déduit le câblage (régulateur, bornes, câbles). Aucun calcul ici.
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
    readonly StackPanel liste = new() { Spacing = 6 };
    readonly StackPanel catalogue = new() { Spacing = 6 };
    readonly StackPanel choix = new() { Spacing = 4 };
    string filtre = "", marqueChoisie = "";
    readonly StackPanel sortie = new() { Spacing = 14 };
    readonly StackPanel blocPlan = new() { Spacing = 6 };
    readonly StackPanel resultats = new() { Spacing = 14 };
    readonly StackPanel etat = new() { Spacing = 6 };
    readonly Button lire = new() { Content = "📂 Importer un schéma hydraulique (PDF)…" };
    /// Le contenu entier de la page (pour le contrôle en image, --snapshot).
    internal FrameworkElement Page { get; private set; } = null!;
    readonly CablageInstallation inst = new();
    /// Description d'où vient la liste (pour revoir le schéma hydraulique) ; vide si elle a été saisie à la main.
    string origine = "";
    /// Schéma hydraulique importé depuis les fichiers du PC (gardé tant qu'il n'est pas lu).
    string? fichierChoisi;

    public CablageView(MainWindow fenetre, string? description = null)
    {
        this.fenetre = fenetre;
        var page = new StackPanel { Spacing = 12, Padding = new Thickness(32, 28, 32, 32), MaxWidth = 1150, HorizontalAlignment = HorizontalAlignment.Left };
        Page = page;
        page.Children.Add(Ui.Text("Schémas électriques", 28, bold: true));
        page.Children.Add(ElecView.Onglets(fenetre, cablage: true));
        page.Children.Add(Ui.Text("Compose ta chaufferie : ajoute chaque appareil à câbler avec les « + », par type ou en choisissant un matériel précis dans le catalogue. Le câblage est dessiné au fur et à mesure : un câble par appareil, avec ses bornes sur le régulateur.", 14, color: Ui.Secondaire));

        // 1. Tout ce qu'on peut câbler, par famille : un « + » par type d'appareil
        var palette = new StackPanel { Spacing = 8 };
        palette.Children.Add(Ui.Text("Ajouter un appareil", 16, bold: true));
        foreach (var famille in Cablage.types.Select(t => t.famille).Distinct())
        {
            palette.Children.Add(Ui.Text(famille, 13, bold: true, color: Ui.Secondaire));
            var grille = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 215, ItemHeight = 38, MaximumRowsOrColumns = 5 };
            foreach (var t in Cablage.types.Where(t => t.famille == famille))
            {
                var plus = new Button { Content = "＋  " + t.nom, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 6, 0) };
                ToolTipService.SetToolTip(plus, $"{t.fonction} — {t.cable}");
                plus.Click += (_, _) => Ajouter(t.id);
                grille.Children.Add(plus);
            }
            palette.Children.Add(grille);
        }
        page.Children.Add(Ui.Card(palette));

        // 1 bis. Choisir un matériel précis dans le catalogue chaufferie : un « + » par référence
        var selection = new StackPanel { Spacing = 8 };
        selection.Children.Add(Ui.Text("Le catalogue est rangé par marque, puis par désignation : références génériques, De Dietrich, Distech Controls, Grundfos, Sauter, Siemens, Thermador, Wilo et tes propres références. Un clic sur « + » ajoute le matériel au tableau, avec sa référence déjà choisie.", 13, color: Ui.Secondaire));
        var recherche = new TextBox { PlaceholderText = "Chercher : servomoteur, sonde extérieure, ALPHA2, 0-10 V, QAC22…", Width = 520 };
        recherche.TextChanged += (_, _) => { filtre = recherche.Text; ConstruireChoix(); };
        var marques = new List<string> { "Toutes les marques" };
        marques.AddRange(Cablage.parMarque(Perso()).Select(x => x.marque));
        var marque = new ComboBox { ItemsSource = marques, SelectedIndex = 0, MinWidth = 220 };
        marque.SelectionChanged += (_, _) => { marqueChoisie = marque.SelectedIndex > 0 ? marques[marque.SelectedIndex] : ""; ConstruireChoix(); };
        var filtres = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        filtres.Children.Add(marque);
        filtres.Children.Add(recherche);
        selection.Children.Add(filtres);
        selection.Children.Add(new ScrollViewer { Content = choix, MaxHeight = 380, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        selection.Children.Add(Ui.Text(Cablage.releveMarques, 12, color: Ui.Secondaire));
        page.Children.Add(new Expander { Header = $"Choisir un matériel dans le catalogue chaufferie ({Cablage.catalogue.Count} références fournies)", Content = selection, IsExpanded = true,
                                         HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch });

        // 2. Le tableau des appareils ajoutés
        var tableau = new StackPanel { Spacing = 10 };
        tableau.Children.Add(Ui.Text("Appareils de la chaufferie", 16, bold: true));
        tableau.Children.Add(liste);
        page.Children.Add(Ui.Card(tableau));

        // 3. Remplir la liste d'un coup : depuis un schéma hydraulique (PDF, photo) ou une description
        var import = new StackPanel { Spacing = 10 };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        lire.Click += async (_, _) => await LireSchema();
        actions.Children.Add(lire);
        var lecteur = new ComboBox { ItemsSource = new[] { "avec l'IA locale (Ollama)", "avec Claude en ligne" }, SelectedIndex = Store.D.LecturePlans == "ollama" ? 0 : 1, MinWidth = 210 };
        lecteur.SelectionChanged += (_, _) =>
        {
            Store.D.LecturePlans = lecteur.SelectedIndex == 0 ? "ollama" : "claude";
            Store.Save();
            etat.Children.Clear();
            if (fichierChoisi != null) MontrerFichier(fichierChoisi, relancer: true);
        };
        actions.Children.Add(lecteur);
        import.Children.Add(actions);
        import.Children.Add(etat);
        page.Children.Add(new Expander { Header = "Remplir la liste depuis un schéma hydraulique (fichier PDF ou photo)", Content = import, IsExpanded = true,
                                         HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch });

        // 4. Le catalogue chaufferie : les références proposées pour chaque type d'appareil
        page.Children.Add(new Expander { Header = "Ajouter mes propres références au catalogue chaufferie", Content = catalogue,
                                         HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch });

        page.Children.Add(sortie);
        Content = new ScrollViewer { Content = page };

        ConstruireCatalogue();
        ConstruireChoix();
        ConstruireListe();
        if (!string.IsNullOrWhiteSpace(description)) RemplirDepuisDescription(description);
    }

    string Titre => "Câblage électrique — " + inst.name;

    /// Références ajoutées par l'utilisateur, dans la forme du cœur (celles sans nom ne sont pas proposées).
    static List<CablageReference> Perso() => Store.D.CatalogueChaufferie.Where(x => x.Reference.Trim().Length > 0)
        .Select(x => new CablageReference(x.Id, x.Type, x.Marque.Trim(), x.Reference.Trim(), x.Cable.Trim())).ToList();

    // MARK: Liste des appareils

    /// Le catalogue où l'on choisit un matériel précis : rangé par marque, puis par désignation ; un « + » par référence.
    /// La recherche et le choix d'une marque le filtrent. Le classement vient du cœur (Cablage.parMarque).
    void ConstruireChoix()
    {
        choix.Children.Clear();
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
                foreach (double largeur in new double[] { 44, 400, 170, 150, 190 }) ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(largeur) });
                ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var plus = new Button { Content = "＋", Padding = new Thickness(10, 2, 10, 3) };
                ToolTipService.SetToolTip(plus, "Ajouter ce matériel à la chaufferie");
                plus.Click += (_, _) => Ajouter(t.id, r.id);
                void Case(FrameworkElement e, int colonne) { e.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(e, colonne); ligne.Children.Add(e); }
                Case(plus, 0);
                Case(Ui.Text(r.designation.Length > 0 ? r.designation : r.reference, 13), 1);          // désignation
                Case(Ui.Text(r.designation.Length > 0 ? r.reference : "", 13, bold: true), 2);        // référence du fabricant
                Case(Ui.Text(t.nom, 12, color: Ui.Secondaire), 3);                                    // type d'appareil
                Case(Ui.Text("câble " + (r.cable.Length > 0 ? r.cable : t.cable), 12, color: Ui.Secondaire), 4);
                if (r.source.Length > 0)
                {
                    var fiche = new HyperlinkButton { Content = "Source", Padding = new Thickness(4, 0, 4, 0) };
                    ToolTipService.SetToolTip(fiche, r.source);
                    fiche.Click += (_, _) => Fichiers.Ouvrir(r.source);
                    Case(fiche, 5);
                }
                choix.Children.Add(ligne);
            }
        }
        if (n == 0) choix.Children.Add(Ui.Text("Aucun matériel ne correspond à cette recherche.", 13, color: Ui.Secondaire));
    }

    void Ajouter(string type, string reference = "")
    {
        inst.appareils.Add(new CablageAppareil { type = type, reference = reference, repere = Cablage.repereSuivant(inst, type),
                                                 regulateur = inst.appareils.LastOrDefault()?.regulateur ?? "Régulation" });
        ConstruireListe();
        Recalculer();
    }

    void ConstruireListe()
    {
        liste.Children.Clear();
        if (inst.appareils.Count == 0)
        {
            liste.Children.Add(Ui.Text("Aucun appareil pour l'instant. Clique sur un « + » ci-dessus, ou importe un schéma hydraulique (fichier PDF ou photo).", 13, color: Ui.Secondaire));
            return;
        }
        var perso = Perso();
        foreach (var a in inst.appareils)
        {
            var type = Cablage.type(a.type);
            var ligne = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var repere = new TextBox { Header = "Repère", Text = a.repere, Width = 130 };
            repere.TextChanged += (_, _) => { a.repere = repere.Text.Trim(); Recalculer(); };
            var nom = new TextBox { Header = "Appareil", Text = type.nom, Width = 180, IsReadOnly = true };
            var refs = Cablage.referencesDe(type.id, perso);
            var reference = new ComboBox { Header = "Référence (catalogue chaufferie)", ItemsSource = refs.Select(x => x.libelle).ToList(), Width = 360,
                                           SelectedIndex = Math.Max(0, refs.FindIndex(x => x.id == a.reference)) };
            reference.SelectionChanged += (_, _) => { if (reference.SelectedIndex >= 0) { a.reference = refs[reference.SelectedIndex].id; Recalculer(); } };
            var regulateur = new TextBox { Header = "Régulateur", Text = a.regulateur, Width = 150 };
            regulateur.TextChanged += (_, _) => { a.regulateur = regulateur.Text; Recalculer(); };
            var retirer = new Button { Content = "Retirer", VerticalAlignment = VerticalAlignment.Bottom };
            retirer.Click += (_, _) => { inst.appareils.Remove(a); ConstruireListe(); Recalculer(); };
            foreach (var c in new FrameworkElement[] { repere, nom, reference, regulateur, retirer }) ligne.Children.Add(c);
            liste.Children.Add(ligne);
        }
        var vider = new HyperlinkButton { Content = "Tout retirer" };
        vider.Click += (_, _) => { inst.appareils.Clear(); origine = ""; ConstruireListe(); Recalculer(); };
        liste.Children.Add(vider);
    }

    /// Redessine le câblage et refait les tableaux après une modification.
    void Recalculer()
    {
        sortie.Children.Clear();
        if (inst.appareils.Count == 0) return;
        var perso = Perso();
        var note = Cablage.note(inst, perso);

        sortie.Children.Add(ResultsView.Titre(Titre));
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

        blocPlan.Children.Clear();
        blocPlan.Children.Add(PidDraw.Vue(CablageDraw.Sketch(Titre, Cablage.compute(inst, perso))));
        blocPlan.Children.Add(Ui.Text("En haut : le régulateur et ses bornes. En bas : les appareils, avec leur référence. Chaque trait est un câble, avec son repère (W) et son type.", 12, color: Ui.Secondaire));
        sortie.Children.Add(Ui.Card(blocPlan, 12));

        ResultsView.Fill(resultats, note, Cablage.references, Cablage.limits, figures: false);
        sortie.Children.Add(resultats);
    }

    /// Remplit la liste depuis ce que la lecture du schéma a compris : le cœur génère le schéma hydraulique, puis en tire les appareils à câbler.
    void RemplirDepuisDescription(string description)
    {
        if (string.IsNullOrWhiteSpace(description)) return;
        try
        {
            var (s, _) = PidGen.SchemaGenerator.generer(description);
            var lu = Cablage.depuisSchema(s);
            if (lu.appareils.Count == 0) { etat.Children.Add(Ui.Info(false, "Rien à câbler", "Ce schéma ne contient ni régulation, ni circulateur, ni sonde.")); return; }
            inst.name = lu.name;
            inst.appareils.Clear();
            inst.appareils.AddRange(lu.appareils);
            origine = description;
            ConstruireListe();
            Recalculer();
        }
        catch (Exception e) { etat.Children.Add(Ui.Info(false, "Schéma non compris", e.Message)); }
    }

    // MARK: Catalogue chaufferie

    void ConstruireCatalogue()
    {
        catalogue.Children.Clear();
        catalogue.Children.Add(Ui.Text("Ajoute ici le matériel que tu poses : il sera proposé dans la colonne « Référence » de chaque appareil. Laisse « Câble » vide pour garder le câble habituel du type.", 13, color: Ui.Secondaire));
        var noms = Cablage.types.Select(t => t.nom).ToList();
        foreach (var r in Store.D.CatalogueChaufferie)
        {
            var ligne = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var type = new ComboBox { Header = "Type d'appareil", ItemsSource = noms, SelectedIndex = Math.Max(0, Cablage.types.FindIndex(t => t.id == r.Type)), Width = 200 };
            type.SelectionChanged += (_, _) => { r.Type = Cablage.types[Math.Max(0, type.SelectedIndex)].id; Change(); };
            var marque = new TextBox { Header = "Marque", Text = r.Marque, Width = 170 };
            marque.TextChanged += (_, _) => { r.Marque = marque.Text; Change(); };
            var reference = new TextBox { Header = "Référence ou modèle", Text = r.Reference, Width = 250 };
            reference.TextChanged += (_, _) => { r.Reference = reference.Text; Change(); };
            var cable = new TextBox { Header = "Câble (facultatif)", Text = r.Cable, PlaceholderText = "ex. 3G1,5 mm²", Width = 160 };
            cable.TextChanged += (_, _) => { r.Cable = cable.Text; Change(); };
            var supprimer = new Button { Content = "Supprimer", VerticalAlignment = VerticalAlignment.Bottom };
            supprimer.Click += (_, _) => { Store.D.CatalogueChaufferie.Remove(r); Store.Save(); ConstruireCatalogue(); ConstruireChoix(); ConstruireListe(); Recalculer(); };
            foreach (var c in new FrameworkElement[] { type, marque, reference, cable, supprimer }) ligne.Children.Add(c);
            catalogue.Children.Add(ligne);
        }
        var ajouter = new Button { Content = "＋  Ajouter une référence au catalogue" };
        ajouter.Click += (_, _) => { Store.D.CatalogueChaufferie.Add(new RefChaufferie { Type = "pompe" }); Store.Save(); ConstruireCatalogue(); };
        catalogue.Children.Add(ajouter);

    }

    /// Une référence du catalogue a changé : on l'enregistre et on met à jour les listes de choix et le dessin.
    void Change()
    {
        Store.Save();
        ConstruireChoix();
        ConstruireListe();
        Recalculer();
    }

    // MARK: Schéma hydraulique importé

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

    /// Affiche ce qui a été lu sur le schéma, puis remplit la liste des appareils.
    void Lu(string fichier, PlanPapier.Lecture lu)
    {
        etat.Children.Clear();
        var bloc = new StackPanel { Spacing = 4 };
        bloc.Children.Add(Ui.Text($"Lu dans « {Path.GetFileName(fichier)} »", 13, bold: true));
        bloc.Children.Add(Ui.Text("Installation lue : " + lu.Description, 13));
        bloc.Children.Add(Ui.Text("Les appareils lus sont dans le tableau ci-dessus : ajoute avec les « + » ce qui manque, retire ce qui est en trop.", 13, color: Ui.Secondaire));
        if (lu.AVerifier.Count > 0)
        {
            var titre = Ui.Text("À vérifier sur le schéma (vu par l'IA, pas ajouté)", 13, bold: true);
            titre.Margin = new Thickness(0, 6, 0, 0);
            bloc.Children.Add(titre);
            foreach (var l in lu.AVerifier) bloc.Children.Add(Ui.Text("• " + l, 13, color: Ui.Secondaire));
        }
        etat.Children.Add(Ui.Card(bloc, 12));
        RemplirDepuisDescription(lu.Description);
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
}
