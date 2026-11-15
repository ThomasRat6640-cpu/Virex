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

        var chemin = Ui.Text("Données enregistrées dans : " + Store.Fichier, 11, color: Ui.Secondaire);
        chemin.Margin = new Thickness(0, 18, 0, 0);
        page.Children.Add(chemin);
        Content = new ScrollViewer { Content = page };
        Loaded += async (_, _) => await MontrerLogo();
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
