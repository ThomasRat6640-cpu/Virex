// Profil : la personne, et son entreprise si elle en a une. Ces informations forment l'en-tête des notes de calcul.
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace CalculLibre.Windows;

sealed class ProfilView : UserControl
{
    readonly MainWindow fenetre;
    readonly StackPanel blocEntreprise = new() { Spacing = 10 };
    readonly Image apercu = new() { MaxHeight = 70, MaxWidth = 220, HorizontalAlignment = HorizontalAlignment.Left };

    public ProfilView(MainWindow fenetre)
    {
        this.fenetre = fenetre;
        var p = Store.D.Profile; var c = Store.D.Company;
        var page = new StackPanel { Spacing = 10, Padding = new Thickness(32, 28, 32, 32), MaxWidth = 620, HorizontalAlignment = HorizontalAlignment.Left };
        page.Children.Add(Ui.Text("Mon profil", 28, bold: true));
        page.Children.Add(Ui.Text("Ces informations sont imprimées en en-tête de tes notes de calcul. Elles restent sur ton ordinateur.", 14, color: Ui.Secondaire));

        page.Children.Add(Sous("Moi"));
        page.Children.Add(Champ("Prénom", p.FirstName, v => p.FirstName = v));
        page.Children.Add(Champ("Nom", p.LastName, v => p.LastName = v));
        page.Children.Add(Champ("Fonction", p.JobTitle, v => p.JobTitle = v));
        page.Children.Add(Champ("E-mail", p.Email, v => p.Email = v));
        page.Children.Add(Champ("Téléphone", p.Phone, v => p.Phone = v));

        page.Children.Add(Sous("Mon entreprise"));
        var a = new ToggleSwitch { Header = "J'ai une entreprise (facultatif)", IsOn = p.HasCompany, OnContent = "Oui", OffContent = "Non" };
        a.Toggled += (_, _) => { p.HasCompany = a.IsOn; blocEntreprise.Visibility = a.IsOn ? Visibility.Visible : Visibility.Collapsed; Store.Save(); };
        page.Children.Add(a);

        blocEntreprise.Children.Add(Champ("Raison sociale", c.Name, v => c.Name = v));
        blocEntreprise.Children.Add(Champ("Activité", c.Trade, v => c.Trade = v));
        blocEntreprise.Children.Add(Champ("Adresse", c.Address, v => c.Address = v));
        blocEntreprise.Children.Add(Champ("Téléphone", c.Phone, v => c.Phone = v));
        blocEntreprise.Children.Add(Champ("E-mail", c.Email, v => c.Email = v));
        blocEntreprise.Children.Add(Champ("SIRET", c.Siret, v => c.Siret = v));
        blocEntreprise.Children.Add(Champ("Rédacteur des notes (vide = mon nom)", c.Author, v => c.Author = v));

        var logo = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var choisir = new Button { Content = "Choisir un logo (PNG ou JPEG)" };
        choisir.Click += async (_, _) =>
        {
            var octets = await Fichiers.Image(fenetre);
            if (octets == null) return;
            c.Logo = octets; Store.Save(); await MontrerLogo();
        };
        var retirer = new Button { Content = "Retirer le logo" };
        retirer.Click += async (_, _) => { c.Logo = null; Store.Save(); await MontrerLogo(); };
        logo.Children.Add(choisir); logo.Children.Add(retirer);
        blocEntreprise.Children.Add(logo);
        blocEntreprise.Children.Add(apercu);
        blocEntreprise.Visibility = p.HasCompany ? Visibility.Visible : Visibility.Collapsed;
        page.Children.Add(blocEntreprise);

        page.Children.Add(Sous("Mes cartouches"));
        page.Children.Add(Ui.Text("Crée autant de cartouches que tu veux. Sur chaque schéma, tu choisis lequel utiliser : il apparaît à l'écran, dans le PDF et dans l'export AutoCAD.", 13, color: Ui.Secondaire));
        page.Children.Add(cartouches);
        var nouveau = new Button { Content = "Nouveau cartouche" };
        nouveau.Click += async (_, _) => { if (await Dialogues.ModeleCartouche(XamlRoot, null) != null) ListerCartouches(); };
        page.Children.Add(nouveau);
        ListerCartouches();

        // Clé d'accès pour la lecture des plans papier (service en ligne, payant à l'usage)
        page.Children.Add(Sous("Clé d'accès IA (lecture de plan papier)"));
        page.Children.Add(Ui.Text("Pour lire une photo ou un PDF de plan, l'appli utilise le service Claude d'Anthropic, payant à l'usage. Chacun utilise sa propre clé. Elle est rangée dans le coffre d'identifiants de Windows, jamais dans un fichier.", 13, color: Ui.Secondaire));
        var etatCle = Ui.Text(CleIA.Presente ? "Une clé est enregistrée." : "Aucune clé enregistrée.", 13, bold: true);
        var cle = new PasswordBox { Header = "Nouvelle clé", PlaceholderText = "Colle ta clé ici", HorizontalAlignment = HorizontalAlignment.Stretch };
        var ligneCle = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var garder = new Button { Content = "Enregistrer la clé" };
        garder.Click += (_, _) =>
        {
            if (cle.Password.Trim().Length == 0) return;
            try { CleIA.Enregistrer(cle.Password); cle.Password = ""; etatCle.Text = "Une clé est enregistrée."; }
            catch (Exception e) { etatCle.Text = "Enregistrement impossible : " + e.Message; }
        };
        var effacer = new Button { Content = "Effacer la clé" };
        effacer.Click += (_, _) => { try { CleIA.Enregistrer(""); } catch (Exception) { } etatCle.Text = "Aucune clé enregistrée."; };
        ligneCle.Children.Add(garder); ligneCle.Children.Add(effacer);
        page.Children.Add(etatCle);
        page.Children.Add(cle);
        page.Children.Add(ligneCle);

        // Version et mises à jour
        // Affichage sur chantier
        page.Children.Add(Sous("Affichage"));
        var terrain = new ToggleSwitch
        {
            Header = "Mode terrain : textes plus grands et thème clair, lisible en plein jour et sur tablette",
            IsOn = Store.D.ModeTerrain, OnContent = "Activé", OffContent = "Désactivé",
        };
        terrain.Toggled += (_, _) => { if (terrain.IsOn != Store.D.ModeTerrain) fenetre.BasculerModeTerrain(); };
        page.Children.Add(terrain);
        page.Children.Add(Ui.Text("Aussi accessible en un clic en bas du menu de gauche.", 12, color: Ui.Secondaire));

        page.Children.Add(Sous("Version"));
        var etatMaj = new StackPanel { Spacing = 6 };
        var ligneMaj = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        ligneMaj.Children.Add(Ui.Text($"CalculLibre {Maj.CouranteTexte}", 14, bold: true));
        var verifier = new Button { Content = "Vérifier les mises à jour" };
        verifier.Click += async (_, _) =>
        {
            verifier.IsEnabled = false;
            etatMaj.Children.Clear();
            etatMaj.Children.Add(Ui.Text("Recherche…", 13, color: Ui.Secondaire));
            var n = await Maj.Chercher();
            etatMaj.Children.Clear();
            etatMaj.Children.Add(n != null ? Maj.Bandeau(n, fenetre) : Ui.Text("Aucune mise à jour trouvée. Tu as la dernière version publiée, ou la page des versions n'est pas joignable.", 13, color: Ui.Secondaire));
            verifier.IsEnabled = true;
        };
        ligneMaj.Children.Add(verifier);
        page.Children.Add(ligneMaj);
        page.Children.Add(etatMaj);

        var chemin = Ui.Text("Données enregistrées dans : " + Store.Fichier, 11, color: Ui.Secondaire);
        chemin.Margin = new Thickness(0, 18, 0, 0);
        page.Children.Add(chemin);
        Content = new ScrollViewer { Content = page };
        Loaded += async (_, _) => await MontrerLogo();
    }

    readonly StackPanel cartouches = new() { Spacing = 6 };

    void ListerCartouches()
    {
        cartouches.Children.Clear();
        if (Store.D.Cartouches.Count == 0)
        {
            cartouches.Children.Add(Ui.Text("Aucun cartouche personnalisé : les plans utilisent le cartouche standard.", 13, color: Ui.Secondaire));
            return;
        }
        foreach (var c in Store.D.Cartouches)
        {
            var ligne = new Grid { ColumnSpacing = 8 };
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var texte = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            texte.Children.Add(Ui.Text(c.Nom, 14, bold: true));
            texte.Children.Add(Ui.Text(string.Join("  ·  ", c.Cases.Where(x => x.Titre.Length > 0).Take(8).Select(x => $"{x.Titre} : {x.Valeur}")), 12, color: Ui.Secondaire));
            ligne.Children.Add(texte);
            var modifier = new Button { Content = "Modifier" };
            modifier.Click += async (_, _) => { if (await Dialogues.ModeleCartouche(XamlRoot, c) != null) ListerCartouches(); };
            Grid.SetColumn(modifier, 1);
            ligne.Children.Add(modifier);
            var supprimer = new Button { Content = "Supprimer" };
            supprimer.Click += async (_, _) =>
            {
                if (!await Dialogues.Confirmer(XamlRoot, "Supprimer ce cartouche ?", $"Le modèle « {c.Nom} » sera supprimé. Cette action est définitive.", "Supprimer")) return;
                Store.D.Cartouches.RemoveAll(x => x.Id == c.Id);
                if (Store.D.CartoucheChoisi == c.Id) Store.D.CartoucheChoisi = "";
                Store.Save();
                ListerCartouches();
            };
            Grid.SetColumn(supprimer, 2);
            ligne.Children.Add(supprimer);
            cartouches.Children.Add(Ui.Card(ligne, 12));
        }
    }

    static TextBlock Sous(string s)
    {
        var t = Ui.Text(s, 18, bold: true);
        t.Margin = new Thickness(0, 14, 0, 0);
        return t;
    }

    static TextBox Champ(string titre, string valeur, Action<string> ecrire)
    {
        var t = new TextBox { Header = titre, Text = valeur, HorizontalAlignment = HorizontalAlignment.Stretch };
        t.TextChanged += (_, _) => { ecrire(t.Text.Trim()); Store.Save(); };
        return t;
    }

    async Task MontrerLogo()
    {
        try
        {
            var octets = Store.D.Company.Logo;
            if (octets == null || octets.Length == 0) { apercu.Source = null; return; }
            var image = new BitmapImage();
            using var flux = new MemoryStream(octets);
            await image.SetSourceAsync(flux.AsRandomAccessStream());
            apercu.Source = image;
        }
        catch (Exception) { apercu.Source = null; }
    }
}
