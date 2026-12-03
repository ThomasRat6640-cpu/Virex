// Boîtes de dialogue (note de calcul, enregistrement, projet) et choix de fichiers.
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Virex.Windows;

static class Fichiers
{
    /// Demande où enregistrer un fichier. Rend null si l'utilisateur annule.
    public static async Task<string?> Enregistrer(Window fenetre, string nom, string type, string extension)
    {
        string propre = string.Concat(nom.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '-' : ch)).Trim();
        if (propre.Length == 0) propre = "Virex";
        try
        {
            var choix = new global::Windows.Storage.Pickers.FileSavePicker { SuggestedFileName = propre };
            choix.FileTypeChoices.Add(type, [extension]);
            WinRT.Interop.InitializeWithWindow.Initialize(choix, WinRT.Interop.WindowNative.GetWindowHandle(fenetre));
            var fichier = await choix.PickSaveFileAsync();
            return fichier?.Path;
        }
        catch (Exception)
        {
            // Sélecteur indisponible : on enregistre dans Documents\Virex
            string dossier = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Virex");
            Directory.CreateDirectory(dossier);
            return Path.Combine(dossier, propre + extension);
        }
    }

    /// Demande une image (logo). Rend son contenu, ou null si l'utilisateur annule.
    public static async Task<byte[]?> Image(Window fenetre)
    {
        try
        {
            var choix = new global::Windows.Storage.Pickers.FileOpenPicker();
            foreach (var e in new[] { ".png", ".jpg", ".jpeg" }) choix.FileTypeFilter.Add(e);
            WinRT.Interop.InitializeWithWindow.Initialize(choix, WinRT.Interop.WindowNative.GetWindowHandle(fenetre));
            var fichier = await choix.PickSingleFileAsync();
            return fichier == null ? null : await File.ReadAllBytesAsync(fichier.Path);
        }
        catch (Exception) { return null; }
    }

    /// Demande un fichier parmi les extensions données. Rend son chemin, ou null si l'utilisateur annule.
    public static async Task<string?> Choisir(Window fenetre, string[] extensions)
    {
        try
        {
            var choix = new global::Windows.Storage.Pickers.FileOpenPicker();
            foreach (var e in extensions) choix.FileTypeFilter.Add(e);
            WinRT.Interop.InitializeWithWindow.Initialize(choix, WinRT.Interop.WindowNative.GetWindowHandle(fenetre));
            return (await choix.PickSingleFileAsync())?.Path;
        }
        catch (Exception) { return null; }
    }

    /// Ouvre un fichier avec l'application associée de Windows.
    public static void Ouvrir(string chemin)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(chemin) { UseShellExecute = true }); } catch (Exception) { }
    }
}

static class Dialogues
{
    /// Choix dans une liste. Rend l'indice choisi, ou null si l'utilisateur annule.
    public static async Task<int?> Choisir(XamlRoot racine, string titre, string libelle, List<string> options, string ok = "Valider")
    {
        if (options.Count == 0) return null;
        var liste = new ComboBox { Header = libelle, ItemsSource = options, SelectedIndex = 0, MinWidth = 360 };
        return await Montrer(racine, titre, liste, ok) ? liste.SelectedIndex : null;
    }

    static async Task<bool> Montrer(XamlRoot racine, string titre, UIElement contenu, string ok = "Valider")
    {
        var d = new ContentDialog
        {
            XamlRoot = racine, Title = titre, PrimaryButtonText = ok, CloseButtonText = "Annuler", DefaultButton = ContentDialogButton.Primary,
            Content = new ScrollViewer { Content = contenu, MaxHeight = 520 },
            // Une boîte s'affiche hors de la fenêtre : elle ne suit pas le thème clair forcé du mode terrain sans ceci.
            RequestedTheme = Store.D.ModeTerrain ? ElementTheme.Light : ElementTheme.Default,
        };
        return await d.ShowAsync() == ContentDialogResult.Primary;
    }

    static TextBox Champ(string titre, string valeur, bool long_ = false) => new()
    {
        Header = titre, Text = valeur, MinWidth = 380,
        AcceptsReturn = long_, TextWrapping = long_ ? TextWrapping.Wrap : TextWrapping.NoWrap, MinHeight = long_ ? 80 : 0,
    };

    public static async Task<bool> Confirmer(XamlRoot racine, string titre, string message, string ok)
        => await Montrer(racine, titre, new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, MaxWidth = 380 }, ok);

    /// Demande un texte court (un nom). Rend null si annulé ou vide.
    public static async Task<string?> Nom(XamlRoot racine, string titre, string libelle, string valeur = "")
    {
        var champ = Champ(libelle, valeur);
        if (!await Montrer(racine, titre, champ, "Enregistrer")) return null;
        return champ.Text.Trim().Length > 0 ? champ.Text.Trim() : null;
    }

    /// Renseignements de la note de calcul avant l'export PDF.
    public static async Task<NoteContext?> Note(XamlRoot racine, string affaire, string indice, string client, string observations)
    {
        var a = Champ("Affaire", affaire); var i = Champ("Indice", indice); var c = Champ("Client", client); var o = Champ("Observations du rédacteur", observations, true);
        var p = new StackPanel { Spacing = 10 };
        foreach (var x in new[] { a, i, c, o }) p.Children.Add(x);
        // Cartouche de la note : standard, ou un des modèles créés dans le profil
        var noms = new List<string> { "Cartouche standard" };
        noms.AddRange(Store.D.Cartouches.Select(x => x.Nom));
        var choix = new ComboBox { Header = "Cartouche de la note", ItemsSource = noms, MinWidth = 380, SelectedIndex = 1 + Store.D.Cartouches.FindIndex(x => x.Id == Store.D.CartoucheNote) };
        if (Store.D.Cartouches.Count > 0) p.Children.Add(choix);
        if (!Store.D.Profile.IsComplete && !Store.D.Profile.HasCompany)
            p.Children.Add(new TextBlock { Text = "Astuce : remplis ton profil pour que ton nom ou ton entreprise figure en en-tête de la note.", TextWrapping = TextWrapping.Wrap, MaxWidth = 380, FontSize = 12, Foreground = Ui.Secondaire });
        if (!await Montrer(racine, "Note de calcul PDF", p, "Créer le PDF")) return null;
        int k = choix.SelectedIndex - 1;
        var modele = k >= 0 && k < Store.D.Cartouches.Count ? Store.D.Cartouches[k] : null;
        if (Store.D.CartoucheNote != (modele?.Id ?? "")) { Store.D.CartoucheNote = modele?.Id ?? ""; Store.Save(); }
        return new NoteContext(a.Text.Trim(), i.Text.Trim().Length > 0 ? i.Text.Trim() : "A", c.Text.Trim(), o.Text, modele);
    }

    /// Création ou modification d'un projet. Rend null si annulé.
    public static async Task<Project?> Projet(XamlRoot racine, Project? existant, string genre = "")
    {
        var pr = existant ?? new Project { Kind = genre.Length > 0 ? genre : "industriel" };
        var nom = Champ("Nom du projet", pr.Name);
        var type = new ComboBox { Header = "Type de projet", ItemsSource = Project.Kinds.Select(k => $"{k.emoji}  {k.label}").ToList(), MinWidth = 380,
                                  SelectedIndex = Math.Max(0, Array.FindIndex(Project.Kinds, k => k.id == pr.Kind)) };
        var societe = Champ("Entreprise cliente", pr.ClientCompany);
        var contact = Champ("Responsable ou nom du client", pr.ContactName);
        var role = Champ("Fonction", pr.ContactRole);
        var tel = Champ("Téléphone", pr.ContactPhone);
        var mail = Champ("E-mail", pr.ContactEmail);
        var site = Champ("Site, adresse du chantier", pr.Site);
        var bien = Champ("Bien concerné (maison, appartement…)", pr.Property);
        void Adapter()
        {
            bool particulier = type.SelectedIndex >= 0 && Project.Kinds[type.SelectedIndex].id == "particulier";
            societe.Visibility = role.Visibility = particulier ? Visibility.Collapsed : Visibility.Visible;
            bien.Visibility = particulier ? Visibility.Visible : Visibility.Collapsed;
        }
        type.SelectionChanged += (_, _) => Adapter();
        Adapter();
        var p = new StackPanel { Spacing = 10 };
        foreach (var x in new FrameworkElement[] { nom, type, societe, contact, role, tel, mail, site, bien }) p.Children.Add(x);
        if (!await Montrer(racine, existant == null ? "Nouveau projet" : "Modifier le projet", p, existant == null ? "Créer" : "Enregistrer")) return null;
        pr.Name = nom.Text.Trim().Length > 0 ? nom.Text.Trim() : "Projet sans nom";
        pr.Kind = Project.Kinds[Math.Max(0, type.SelectedIndex)].id;
        pr.ClientCompany = societe.Text.Trim(); pr.ContactName = contact.Text.Trim(); pr.ContactRole = role.Text.Trim();
        pr.ContactPhone = tel.Text.Trim(); pr.ContactEmail = mail.Text.Trim(); pr.Site = site.Text.Trim(); pr.Property = bien.Text.Trim();
        if (existant == null) Store.D.Projects.Add(pr);
        Store.Save();
        return pr;
    }

    /// Création ou modification d'un modèle de cartouche. Rend null si annulé.
    public static async Task<Cartouche?> ModeleCartouche(XamlRoot racine, Cartouche? existant)
    {
        var c = existant ?? new Cartouche { Cases = Cartouche.CasesStandard(Store.Header.Author) };
        while (c.Cases.Count < 8) c.Cases.Add(new CaseCartouche());
        var nom = Champ("Nom du modèle (pour le retrouver dans la liste)", c.Nom);
        var titre = Champ("Titre du cartouche (vide = titre standard du schéma)", c.Titre);
        var p = new StackPanel { Spacing = 10 };
        p.Children.Add(nom);
        p.Children.Add(titre);
        p.Children.Add(new TextBlock
        {
            Text = "Les 8 cases (2 rangées de 4). Dans une valeur, ces mots sont remplacés par les données du schéma : {fluide}, {temperature}, {format}, {date}, {objet}.",
            TextWrapping = TextWrapping.Wrap, MaxWidth = 440, FontSize = 12, Foreground = Ui.Secondaire,
        });
        var lignes = new List<(TextBox titre, TextBox valeur)>();
        for (int k = 0; k < 8; k++)
        {
            var g = new Grid { ColumnSpacing = 8 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
            var t = new TextBox { Header = k == 0 ? "Libellé" : null, Text = c.Cases[k].Titre, PlaceholderText = $"Case {k + 1}" };
            var v = new TextBox { Header = k == 0 ? "Valeur" : null, Text = c.Cases[k].Valeur };
            Grid.SetColumn(v, 1);
            g.Children.Add(t); g.Children.Add(v);
            p.Children.Add(g);
            lignes.Add((t, v));
        }
        p.MinWidth = 440;
        if (!await Montrer(racine, existant == null ? "Nouveau cartouche" : "Modifier le cartouche", p, "Enregistrer")) return null;
        c.Nom = nom.Text.Trim().Length > 0 ? nom.Text.Trim() : "Cartouche sans nom";
        c.Titre = titre.Text.Trim();
        for (int k = 0; k < 8; k++) { c.Cases[k].Titre = lignes[k].titre.Text.Trim(); c.Cases[k].Valeur = lignes[k].valeur.Text.Trim(); }
        if (existant == null) Store.D.Cartouches.Add(c);
        Store.Save();
        return c;
    }

    /// Choix du projet et du titre pour enregistrer un schéma. Rend le projet et le schéma (sans son contenu), ou null si annulé.
    public static async Task<(Project projet, SavedSchema schema)?> EnregistrerSchema(XamlRoot racine, string titreDefaut, Project? projet, SavedSchema? existant)
    {
        var noms = Store.D.Projects.Select(x => $"{x.KindEmoji}  {Store.NomDistinct(x)}").ToList();   // homonymes distingués (V-11)
        noms.Add("➕  Nouveau projet…");
        // Destination proposée : l'affaire d'où vient le calcul, sinon aucune (V-24)
        var choix = new ComboBox { Header = "Projet", ItemsSource = noms, MinWidth = 380, PlaceholderText = "Choisir un projet…",
                                   SelectedIndex = Store.IndexDestinationInitiale(projet, Store.D.Projects) };
        var nouveau = Champ("Nom du nouveau projet", "");
        var titre = Champ("Titre du schéma", existant?.Titre ?? titreDefaut);
        void Adapter() => nouveau.Visibility = choix.SelectedIndex == noms.Count - 1 ? Visibility.Visible : Visibility.Collapsed;
        choix.SelectionChanged += (_, _) => Adapter();
        Adapter();
        var p = new StackPanel { Spacing = 10 };
        foreach (var x in new FrameworkElement[] { choix, nouveau, titre }) p.Children.Add(x);
        if (!await Montrer(racine, existant == null ? "Enregistrer le schéma" : "Mettre à jour le schéma", p, "Enregistrer")) return null;

        if (choix.SelectedIndex < 0) return null;   // aucun projet choisi : rien n'est enregistré (plus de « Projet sans nom » créé d'office)
        Project cible;
        if (choix.SelectedIndex == noms.Count - 1)
        {
            cible = new Project { Name = nouveau.Text.Trim().Length > 0 ? nouveau.Text.Trim() : "Projet sans nom" };
            Store.D.Projects.Add(cible);
        }
        else cible = Store.D.Projects[choix.SelectedIndex];
        // Changement de projet : le schéma quitte l'ancien
        if (existant != null && projet != null && projet.Id != cible.Id) projet.Schemas.RemoveAll(c => c.Id == existant.Id);
        var schema = existant ?? new SavedSchema();
        schema.Titre = titre.Text.Trim().Length > 0 ? titre.Text.Trim() : titreDefaut;
        schema.Date = DateTime.Now;
        return (cible, schema);
    }

    /// Choix du projet et du titre pour enregistrer un calcul. Rend le projet et le calcul (sans ses valeurs), ou null si annulé.
    public static async Task<(Project projet, SavedCalc calcul)?> EnregistrerCalcul(XamlRoot racine, string titreDefaut, string calculatorId, Project? projet, SavedCalc? existant)
    {
        var noms = Store.D.Projects.Select(x => $"{x.KindEmoji}  {Store.NomDistinct(x)}").ToList();   // homonymes distingués (V-11)
        noms.Add("➕  Nouveau projet…");
        // Destination proposée : l'affaire d'où vient le calcul, sinon aucune (V-24)
        var choix = new ComboBox { Header = "Projet", ItemsSource = noms, MinWidth = 380, PlaceholderText = "Choisir un projet…",
                                   SelectedIndex = Store.IndexDestinationInitiale(projet, Store.D.Projects) };
        var nouveau = Champ("Nom du nouveau projet", "");
        var titre = Champ("Titre du calcul", existant?.Title ?? titreDefaut);
        var indice = Champ("Indice", existant?.Indice ?? "A");
        var obs = Champ("Observations", existant?.Comment ?? "", true);
        void Adapter() => nouveau.Visibility = choix.SelectedIndex == noms.Count - 1 ? Visibility.Visible : Visibility.Collapsed;
        choix.SelectionChanged += (_, _) => Adapter();
        Adapter();
        var p = new StackPanel { Spacing = 10 };
        foreach (var x in new FrameworkElement[] { choix, nouveau, titre, indice, obs }) p.Children.Add(x);
        if (!await Montrer(racine, existant == null ? "Enregistrer le calcul" : "Mettre à jour le calcul", p, "Enregistrer")) return null;

        if (choix.SelectedIndex < 0) return null;   // aucun projet choisi : rien n'est enregistré (plus de « Projet sans nom » créé d'office)
        Project cible;
        if (choix.SelectedIndex == noms.Count - 1)
        {
            cible = new Project { Name = nouveau.Text.Trim().Length > 0 ? nouveau.Text.Trim() : "Projet sans nom" };
            Store.D.Projects.Add(cible);
        }
        else cible = Store.D.Projects[choix.SelectedIndex];
        // Changement de projet : le calcul quitte l'ancien
        if (existant != null && projet != null && projet.Id != cible.Id) projet.Calcs.RemoveAll(c => c.Id == existant.Id);
        var calcul = existant ?? new SavedCalc { CalculatorId = calculatorId };
        calcul.Title = titre.Text.Trim().Length > 0 ? titre.Text.Trim() : titreDefaut;
        calcul.Indice = indice.Text.Trim().Length > 0 ? indice.Text.Trim() : "A";
        calcul.Comment = obs.Text;
        calcul.Date = DateTime.Now;
        return (cible, calcul);
    }
}
