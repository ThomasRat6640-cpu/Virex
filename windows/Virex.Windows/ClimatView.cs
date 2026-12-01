// Calculateur DJU (même écran que ClimatView.swift sur Mac) : adresse de la maison, photo aérienne, réglages, puis le détail
// de ses degrés-jours (mois, jours, années) et sa température de base. Tout est calculé par le cœur (« climat.* ») ;
// internet ne sert qu'à l'adresse, à la photo et au téléchargement des températures ; ensuite le calcul marche hors ligne.
using System.Globalization;
using System.Text.Json.Nodes;
using Virex.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Color = global::Windows.UI.Color;

namespace Virex.Windows;

sealed class ClimatView : UserControl
{
    static readonly System.Net.Http.HttpClient client = Client();
    static System.Net.Http.HttpClient Client() { var c = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(25) }; c.DefaultRequestHeaders.UserAgent.ParseAdd("Virex/1.0 (application gratuite de calcul du batiment)"); return c; }

    static readonly (string id, string nom)[] methodes =
        [("minMax", "Tmin / Tmax (Europe)"), ("horaire", "Intégration horaire"), ("costic", "COSTIC (France)"), ("eurostat", "Eurostat (seuils 15 / 24 °C)")];
    static readonly string[] nomsMois = CultureInfo.GetCultureInfo("fr-FR").DateTimeFormat.MonthNames.Take(12).Select(m => char.ToUpper(m[0]) + m[1..]).ToArray();

    /// Cache d'essai (contrôle en image) : le lieu est lu dans le cache, rien n'est téléchargé.
    readonly string? fichierEssai;
    readonly StackPanel page = new() { Spacing = 14, Padding = new Thickness(32, 28, 32, 32), MaxWidth = 1000, HorizontalAlignment = HorizontalAlignment.Left };
    readonly TextBox saisie = new() { PlaceholderText = "Adresse de la maison (ex. 12 rue des Lilas 63000 Clermont-Ferrand, ou Plaza Mayor Madrid)", FontSize = 15, MinWidth = 520 };
    readonly StackPanel propositions = new() { Spacing = 2 };
    readonly StackPanel zoneLieu = new() { Spacing = 14 };
    StackPanel resultats = new() { Spacing = 14 };
    readonly TextBlock etat = Ui.Text("", 13, color: Ui.Secondaire);
    readonly Button telecharger = new() { Style = (Style)Application.Current.Resources["AccentButtonStyle"] };
    readonly Button arreter = new() { Content = "Arrêter", Visibility = Visibility.Collapsed };
    readonly ProgressRing roue = new() { Width = 18, Height = 18, IsActive = false, Visibility = Visibility.Collapsed };
    readonly ComboBox methode = new() { Header = "Méthode DJU", MinWidth = 260 };
    readonly NumberBox baseChaud = new() { Header = "Base chauffage (°C)", Value = 18, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact, MinWidth = 180 };
    readonly ComboBox baseFroid = new() { Header = "Base froid", MinWidth = 180 };
    readonly ComboBox niveau = new() { Header = "Percentile de la température de base", MinWidth = 260 };
    readonly NumberBox h = new() { Header = "Coefficient de déperdition H (W/K), 0 = non connu", Value = 0, Minimum = 0, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden, MinWidth = 260 };
    readonly NumberBox thetaI = new() { Header = "Température intérieure θi (°C)", Value = 20, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact, MinWidth = 180 };
    CancellationTokenSource? tache;
    int demande;
    /// Mois détaillé jour par jour (0 = dernier mois connu).
    int annee, mois, dernierAnnee;
    /// Vrai quand l'utilisateur a choisi le mois détaillé ; sinon il suit le dernier mois connu (qui avance pendant le téléchargement).
    bool moisChoisi;
    bool pret;

    public ClimatView(string? fichierEssai = null, double hEssai = 0)
    {
        this.fichierEssai = fichierEssai;
        if (hEssai > 0) h.Value = hEssai;
        page.Children.Add(Ui.Text("Calculateur DJU", 28, bold: true));
        page.Children.Add(Ui.Text("Degrés-jours d'une maison, pour tous les besoins de chauffage.", 14, color: Ui.Secondaire));

        // Recherche de l'adresse
        var ligne = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var chercher = new Button { Content = "Chercher", Style = (Style)Application.Current.Resources["AccentButtonStyle"], VerticalAlignment = VerticalAlignment.Bottom };
        chercher.Click += async (_, _) => await Valider();
        saisie.TextChanged += async (_, _) => await Proposer();
        saisie.KeyDown += async (_, e) => { if (e.Key == global::Windows.System.VirtualKey.Enter) await Valider(); };
        ligne.Children.Add(new FontIcon { Glyph = "", Foreground = Ui.Cuivre, VerticalAlignment = VerticalAlignment.Center });
        ligne.Children.Add(saisie); ligne.Children.Add(chercher);
        var bloc = new StackPanel { Spacing = 6 };
        bloc.Children.Add(ligne); bloc.Children.Add(propositions);
        page.Children.Add(Ui.Card(bloc));

        // Réglages : changer un réglage relance le calcul (hors ligne, avec le cache)
        foreach (var (_, nom) in methodes) methode.Items.Add(nom);
        methode.SelectedIndex = 0;
        baseFroid.Items.Add("18 °C"); baseFroid.Items.Add("21 °C"); baseFroid.SelectedIndex = 0;
        niveau.Items.Add("99,6 %"); niveau.Items.Add("99 %"); niveau.SelectedIndex = 0;
        methode.SelectionChanged += (_, _) => { baseChaud.Visibility = baseFroid.Visibility = Methode == "eurostat" ? Visibility.Collapsed : Visibility.Visible; Calculer(); };
        baseFroid.SelectionChanged += (_, _) => Calculer();
        niveau.SelectionChanged += (_, _) => Calculer();
        foreach (var n in new[] { baseChaud, h, thetaI }) n.ValueChanged += (_, _) => Calculer();

        telecharger.Click += (_, _) => { if (Lieu is { } l) _ = Telecharger(l); };
        arreter.Click += (_, _) => { tache?.Cancel(); tache = null; Occupe(false); etat.Text = "Téléchargement arrêté ; il reprendra où il en est."; Calculer(); };

        page.Children.Add(zoneLieu);
        page.Children.Add(Ui.Text("Contains modified Copernicus Climate Change Service information. Weather data by Open-Meteo.com (CC BY 4.0).", 11, color: Ui.Secondaire));
        Content = new ScrollViewer { Content = page };
        Unloaded += (_, _) => { tache?.Cancel(); tache = null; };

        saisie.Text = Lieu?.Libelle ?? "";
        pret = true;
        AfficherLieu();
    }

    string Methode => methodes[Math.Max(0, methode.SelectedIndex)].id;

    /// Contrôle en image (--snapshot) : fait défiler la page jusqu'à `y` pixels.
    internal void Defiler(double y) => (Content as ScrollViewer)?.ChangeView(null, y, null, true);

    /// Lieu de la maison : celui du cache d'essai, sinon l'adresse retenue (partagée avec les prochaines visites).
    LieuMaison? Lieu
    {
        get
        {
            if (fichierEssai != null && File.Exists(fichierEssai))
            {
                var l = Virex.Core.Climat.SerieClimat.Lire(File.ReadAllText(fichierEssai)).lieu;
                return new LieuMaison { Libelle = l.libelle, Lat = l.lat, Lon = l.lon, Pays = l.pays, Departement = l.departement };
            }
            return Store.D.Lieu;
        }
    }

    /// Un fichier de cache par adresse (comme sur Mac, hors projet).
    string Fichier(LieuMaison l) => fichierEssai ?? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Store.Fichier)!, "climat",
        string.Create(CultureInfo.InvariantCulture, $"hors-projet-{l.Lat:0.000}_{l.Lon:0.000}.json"));

    static JsonObject Appel(JsonObject q) => Api.Extensions[q["op"]!.GetValue<string>()](q) as JsonObject ?? new JsonObject { ["erreur"] = "le cœur ne répond pas" };

    // MARK: Adresse

    /// France (Base Adresse Nationale) d'abord, puis le reste de l'Europe (OpenStreetMap), comme sur Mac.
    static async Task<List<AdresseTrouvee>> Chercher(string t)
    {
        async Task<List<AdresseTrouvee>> Fr() { try { return AdresseSolaire.lireAdresses(await client.GetStringAsync(AdresseSolaire.urlRecherche(t))); } catch { return []; } }
        async Task<List<AdresseTrouvee>> Monde() { try { return AdresseSolaire.lireAdressesMonde(await client.GetStringAsync(AdresseSolaire.urlRechercheMonde(t))); } catch { return []; } }
        var fr = Fr(); var monde = Monde();
        await Task.WhenAll(fr, monde);
        return [.. fr.Result.Take(3), .. monde.Result.Where(a => !a.enFrance).Take(3)];
    }

    async Task Proposer()
    {
        if (!pret) return;
        var t = saisie.Text; int n = ++demande;
        if (t.Trim().Length < 4 || t == Lieu?.Libelle) { propositions.Children.Clear(); return; }
        await Task.Delay(350);   // fin de la frappe
        if (n != demande) return;
        var l = await Chercher(t);
        if (n == demande) MontrerPropositions(l);
    }

    void MontrerPropositions(List<AdresseTrouvee> l)
    {
        propositions.Children.Clear();
        foreach (var a in l)
        {
            var b = new HyperlinkButton { Content = "📍 " + a.libelle, Padding = new Thickness(4, 2, 4, 2) };
            b.Click += (_, _) => Retenir(a);
            propositions.Children.Add(b);
        }
    }

    async Task Valider()
    {
        var t = saisie.Text;
        if (t.Trim().Length == 0) return;
        int n = ++demande;
        etat.Text = "Recherche de l'adresse…";
        var l = await Chercher(t);
        if (n != demande) return;
        if (l.Count == 0) etat.Text = "Adresse introuvable (vérifiez l'orthographe, ajoutez la ville, ou la connexion internet).";
        else if (l.Count == 1) Retenir(l[0]);
        else { MontrerPropositions(l); etat.Text = ""; }   // plusieurs réponses : l'utilisateur choisit la bonne maison
    }

    /// Adresse choisie : elle devient la maison, la photo s'y place et le téléchargement part.
    void Retenir(AdresseTrouvee a)
    {
        tache?.Cancel(); tache = null;
        demande++; propositions.Children.Clear();
        Store.D.Lieu = new LieuMaison { Libelle = a.libelle, Lon = a.lon, Lat = a.lat, Pays = a.pays, Departement = a.departement };
        Store.Save();
        pret = false; saisie.Text = a.libelle; pret = true;
        annee = mois = 0; moisChoisi = false; etat.Text = "";
        saisie.Focus(FocusState.Programmatic);   // le lien cliqué disparaît : sans ça, le focus saute et la page défile
        AfficherLieu();
        _ = Telecharger(Store.D.Lieu);
    }

    // MARK: Lieu, photo et téléchargement

    void AfficherLieu()
    {
        zoneLieu.Children.Clear();
        if (Lieu is not { } l) { zoneLieu.Children.Add(Ui.Text("Tapez l'adresse de la maison ci-dessus.", 14, color: Ui.Secondaire)); return; }

        var carte = new StackPanel { Spacing = 8 };
        var titre = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        titre.Children.Add(new FontIcon { Glyph = "", Foreground = Ui.Brun });
        titre.Children.Add(Ui.Text(l.Libelle.Length > 0 ? l.Libelle : string.Create(CultureInfo.InvariantCulture, $"{l.Lat}, {l.Lon}"), 15, bold: true));
        carte.Children.Add(titre);
        carte.Children.Add(Photo(l));
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        etat.VerticalAlignment = roue.VerticalAlignment = VerticalAlignment.Center;
        foreach (var e in new UIElement[] { telecharger, roue, arreter, etat }) { if (e is FrameworkElement fe && fe.Parent is Panel p) p.Children.Remove(e); actions.Children.Add(e); }
        carte.Children.Add(actions);
        carte.Children.Add(Ui.Text("L'adresse part au service d'adresses, les coordonnées à Open-Meteo (gratuit, usage non commercial) ; la photo aérienne vient de l'IGN.", 12, color: Ui.Secondaire));
        zoneLieu.Children.Add(Ui.Card(carte));

        var reglages = new Grid { ColumnSpacing = 16, RowSpacing = 10 };
        reglages.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        reglages.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        reglages.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        UIElement[] champs = [methode, baseChaud, baseFroid, niveau, h, thetaI];
        for (int k = 0; k < champs.Length; k++)
        {
            if (champs[k] is FrameworkElement fe && fe.Parent is Panel p) p.Children.Remove(champs[k]);
            Grid.SetRow((FrameworkElement)champs[k], k / 3); Grid.SetColumn((FrameworkElement)champs[k], k % 3);
            reglages.Children.Add(champs[k]);
        }
        reglages.RowDefinitions.Add(new RowDefinition()); reglages.RowDefinitions.Add(new RowDefinition());
        zoneLieu.Children.Add(Ui.Card(reglages));

        resultats = new StackPanel { Spacing = 14 };
        zoneLieu.Children.Add(resultats);
        Occupe(tache != null);
        Calculer();
    }

    /// Photo aérienne de l'IGN centrée sur la maison (France), épingle au centre. Ailleurs : les coordonnées seulement.
    static FrameworkElement Photo(LieuMaison l)
    {
        const int Pixels = 640;
        var grille = new Grid { Width = Pixels, Height = 340, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(10), Background = Ui.Res("VirexChamp") };
        if (l.Pays != "FR")
        {
            grille.Children.Add(new TextBlock { Text = "Photo aérienne disponible pour les adresses en France.", Foreground = Ui.Secondaire, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            return grille;
        }
        var image = new Image { Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        try { image.Source = new BitmapImage(new Uri(AdresseSolaire.urlPhoto(l.Lon, l.Lat, 175, Pixels))); } catch { }
        grille.Children.Add(image);
        grille.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 16, Height = 16, Fill = Ui.Cuivre, Stroke = new SolidColorBrush(Microsoft.UI.Colors.White), StrokeThickness = 3, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        return grille;
    }

    void Occupe(bool oui)
    {
        // Le bouton qui a le focus va être caché : le focus passe à l'autre, sinon WinUI le donne au haut de la page et la fait défiler
        bool focusTelecharger = telecharger.FocusState != FocusState.Unfocused, focusArreter = arreter.FocusState != FocusState.Unfocused;
        telecharger.Content = resultats.Children.Count == 0 ? "Calculer les DJU" : "Actualiser les données";
        telecharger.Visibility = oui ? Visibility.Collapsed : Visibility.Visible;
        arreter.Visibility = roue.Visibility = oui ? Visibility.Visible : Visibility.Collapsed;
        roue.IsActive = oui;
        if (oui && focusTelecharger) arreter.Focus(FocusState.Programmatic);
        if (!oui && focusArreter) telecharger.Focus(FocusState.Programmatic);
    }

    /// Téléchargement par tranches (un an au plus), hors du fil de l'interface ; reprend où il en était.
    async Task Telecharger(LieuMaison l)
    {
        if (fichierEssai != null) return;
        tache?.Cancel();
        var ct = (tache = new CancellationTokenSource()).Token;
        var chemin = Fichier(l);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(chemin)!);
        Occupe(true);
        etat.Text = "Préparation (altitude de la maison)…";
        var requete = new JsonObject { ["op"] = "climat.preparer", ["fichier"] = chemin, ["lat"] = l.Lat, ["lon"] = l.Lon, ["pays"] = l.Pays, ["departement"] = l.Departement, ["libelle"] = l.Libelle };
        while (!ct.IsCancellationRequested)
        {
            var q = (JsonObject)requete.DeepClone();
            var r = await Task.Run(() => Appel(q));
            if (ct.IsCancellationRequested) return;
            if (r["attendre"]?.GetValue<int>() is int attente && attente <= 120)
            {
                etat.Text = $"Limite de débit du service : reprise dans {attente} s…";
                try { await Task.Delay(attente * 1000, ct); } catch { return; }
                continue;
            }
            if (r["erreur"]?.GetValue<string>() is string e) { etat.Text = $"Interrompu : {e}. Relancez plus tard, le téléchargement reprendra."; break; }
            if (requete["op"]!.GetValue<string>() == "climat.preparer") requete = new JsonObject { ["op"] = "climat.telecharger", ["fichier"] = chemin };
            else if (r["fini"]?.GetValue<bool>() == true) { etat.Text = "Données à jour."; break; }
            else etat.Text = $"Données reçues jusqu'au {r["jusqua"]?.GetValue<string>()}…";
            Calculer();   // les résultats se remplissent au fil des tranches
        }
        if (!ct.IsCancellationRequested) { tache = null; Occupe(false); Calculer(); }
    }

    // MARK: Résultats

    void Calculer()
    {
        if (!pret || Lieu is not { } l) return;
        var chemin = Fichier(l);
        // Les résultats sont reconstruits : on garde la position de défilement (sinon la page saute à chaque tranche reçue)
        var defilement = Content as ScrollViewer;
        double position = defilement?.VerticalOffset ?? 0;
        resultats.Children.Clear();
        if (!File.Exists(chemin)) { Occupe(tache != null); return; }
        if (!moisChoisi) annee = mois = 0;   // le cœur rend alors le dernier mois connu
        JsonObject r;
        try
        {
            r = Appel(new JsonObject
            {
                ["op"] = "climat.calculer", ["fichier"] = chemin, ["lat"] = l.Lat, ["lon"] = l.Lon, ["methode"] = Methode,
                ["baseChaud"] = Nombre(baseChaud, 18), ["baseFroid"] = baseFroid.SelectedIndex == 1 ? 21.0 : 18.0, ["niveau"] = niveau.SelectedIndex == 1 ? 99.0 : 99.6,
                ["H"] = Math.Max(0, Nombre(h, 0)), ["thetaI"] = Nombre(thetaI, 20), ["annee"] = (double)annee, ["mois"] = (double)mois,   // le cœur lit des nombres décimaux (comme le Mac)
            });
        }
        catch (Exception e) { resultats.Children.Add(Ui.Info(false, "Calcul impossible", e.Message)); return; }
        if (r["autreLieu"]?.GetValue<bool>() == true) { etat.Text = "Les données gardées sont celles d'une autre adresse : récupérez-les à nouveau."; Occupe(tache != null); return; }
        if (r["erreur"]?.GetValue<string>() is string err) etat.Text = err;
        if (r["mois"] is JsonObject m)
        {
            dernierAnnee = m["dernierAnnee"]?.GetValue<int>() ?? 0;
            if (annee == 0) annee = m["annee"]?.GetValue<int>() ?? 0;
            if (mois == 0) mois = m["mois"]?.GetValue<int>() ?? 0;
        }

        if (r["resume"] is JsonArray resume && resume.Count > 0) resultats.Children.Add(Chiffres(resume));
        if (r["graphique"] is JsonArray g && g.Count > 0) resultats.Children.Add(Graphique(g));
        var tableaux = (r["tableaux"] as JsonArray ?? []).OfType<JsonObject>().ToDictionary(t => t["id"]!.GetValue<string>());
        if (tableaux.TryGetValue("mensuel", out var mensuel)) resultats.Children.Add(Ui.Card(Tableau(mensuel)));
        if (tableaux.TryGetValue("jours", out var jours)) resultats.Children.Add(JourParJour(jours));
        if (tableaux.TryGetValue("annuel", out var annuel))
            resultats.Children.Add(new Expander { Header = "Année par année, de 1991 à aujourd'hui", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Content = Tableau(annuel) });
        foreach (var s in (r["sections"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var titre = s["titre"]?.GetValue<string>() ?? "";
            var contenu = Section(s);
            resultats.Children.Add(titre == "Traçabilité"
                ? new Expander { Header = "Traçabilité : source, méthode, données", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Content = contenu }
                : Ui.Card(contenu));
        }
        Occupe(tache != null);
        if (defilement != null) DispatcherQueue.TryEnqueue(() => defilement.ChangeView(null, position, null, true));
    }

    static double Nombre(NumberBox n, double defaut) => double.IsNaN(n.Value) ? defaut : n.Value;

    /// Les trois grands chiffres (normale, 10 dernières années, année en cours).
    static FrameworkElement Chiffres(JsonArray resume)
    {
        var grille = new Grid { ColumnSpacing = 12 };
        int k = 0;
        foreach (var c in resume.OfType<JsonObject>())
        {
            grille.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var p = new StackPanel { Spacing = 3 };
            p.Children.Add(Ui.Text(c["titre"]?.GetValue<string>() ?? "", 13, color: Ui.Secondaire));
            var valeur = Ui.Text($"{c["valeur"]?.GetValue<string>()} DJU", 28, bold: true);
            valeur.Foreground = Ui.Brun;
            p.Children.Add(valeur);
            p.Children.Add(Ui.Text(c["detail"]?.GetValue<string>() ?? "", 12, color: Ui.Secondaire));
            var carte = Ui.Card(p);
            Grid.SetColumn(carte, k++);
            grille.Children.Add(carte);
        }
        return grille;
    }

    /// DJU de chauffage par mois : normale 1991-2020 (brun) et 10 dernières années (cuivre), comme le graphique du Mac.
    static FrameworkElement Graphique(JsonArray g)
    {
        var mois = g.OfType<JsonObject>().Select(o => (nom: o["mois"]?.GetValue<string>() ?? "", n: o["normale"]?.GetValue<double>() ?? 0, r: o["recent"]?.GetValue<double>() ?? 0)).ToList();
        const double W = 880, H = 240, gauche = 40, bas = 24, haut = 10;
        var sk = new Sk(W, H);
        // Brun de la charte, éclairci en sombre comme Theme.brand sur Mac ; cuivre = Theme.accent
        Color brun = Ui.Brun is SolidColorBrush sb ? sb.Color : Sk.rgb(0.290, 0.220, 0.169), cuivre = Sk.rgb(0.690, 0.478, 0.290);
        double max = Math.Max(1, mois.Max(x => Math.Max(x.n, x.r)));
        double pas = max > 300 ? 100 : max > 120 ? 50 : 20, plafond = Math.Ceiling(max / pas) * pas;
        double Y(double v) => bas + v / plafond * (H - bas - haut);
        for (double v = 0; v <= plafond + 0.1; v += pas)
        {
            sk.line(new P(gauche, Y(v)), new P(W, Y(v)), Sk.faint, 0.6);
            sk.text(Fmt.n(v, 0), new P(gauche - 6, Y(v)), 9, Sk.soft, h: HA.right, v: VA.middle);
        }
        double colonne = (W - gauche) / Math.Max(1, mois.Count), barre = colonne * 0.32;
        for (int k = 0; k < mois.Count; k++)
        {
            double x = gauche + k * colonne + colonne / 2;
            if (mois[k].n > 0) sk.rect(new R(x - barre - 1, bas, barre, Y(mois[k].n) - bas), brun, null, 0, 3);
            if (mois[k].r > 0) sk.rect(new R(x + 1, bas, barre, Y(mois[k].r) - bas), cuivre, null, 0, 3);
            sk.text(mois[k].nom, new P(x, bas - 6), 10, Sk.soft, h: HA.center, v: VA.top);
        }
        var p = new StackPanel { Spacing = 8 };
        p.Children.Add(Ui.Text("DJU de chauffage par mois", 15, bold: true));
        sk.canvas.Background = null;   // sur la carte, en clair comme en sombre
        p.Children.Add(new Viewbox { Child = sk.canvas, Stretch = Stretch.Uniform, MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left });
        var legende = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18 };
        foreach (var (nom, c) in new[] { ("Normale 1991-2020", brun), ("10 dernières années", cuivre) })
        {
            var l = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            l.Children.Add(new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(c), VerticalAlignment = VerticalAlignment.Center });
            l.Children.Add(Ui.Text(nom, 12, color: Ui.Secondaire));
            legende.Children.Add(l);
        }
        p.Children.Add(legende);
        return Ui.Card(p);
    }

    /// Tableau du cœur : titre, en-têtes, lignes ; bandes alternées et ligne « Total » en gras, comme sur Mac.
    static FrameworkElement Tableau(JsonObject t)
    {
        var p = new StackPanel { Spacing = 8 };
        p.Children.Add(Ui.Text(t["titre"]?.GetValue<string>() ?? "", 15, bold: true));
        var entetes = (t["entetes"] as JsonArray ?? []).Select(x => x?.GetValue<string>() ?? "").ToList();
        var lignes = (t["lignes"] as JsonArray ?? []).OfType<JsonArray>().Select(l => l.Select(x => x?.GetValue<string>() ?? "").ToList()).ToList();
        if (lignes.Count == 0) { p.Children.Add(Ui.Text("Pas de donnée pour ce mois.", 13, color: Ui.Secondaire)); return p; }
        var grille = new Grid { ColumnSpacing = 18 };
        foreach (var _ in entetes) grille.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        void Ligne(int rang, List<string> cellules, bool entete, bool gras)
        {
            grille.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            if (!entete && rang % 2 == 0)
            {
                var bande = new Border { Background = Ui.Res("VirexChamp"), CornerRadius = new CornerRadius(4), Margin = new Thickness(-6, 0, -6, 0) };
                Grid.SetRow(bande, rang); Grid.SetColumnSpan(bande, Math.Max(1, entetes.Count));
                grille.Children.Add(bande);
            }
            for (int c = 0; c < cellules.Count && c < Math.Max(1, entetes.Count); c++)
            {
                var txt = Ui.Text(cellules[c], entete ? 12 : 13, bold: entete || gras, color: entete ? Ui.Secondaire : null);
                txt.Padding = new Thickness(0, 3, 0, 3);
                Microsoft.UI.Xaml.Documents.Typography.SetNumeralAlignment(txt, FontNumeralAlignment.Tabular);   // chiffres alignés
                Grid.SetRow(txt, rang); Grid.SetColumn(txt, c);
                grille.Children.Add(txt);
            }
        }
        Ligne(0, entetes, true, false);
        for (int k = 0; k < lignes.Count; k++) Ligne(k + 1, lignes[k], false, lignes[k].FirstOrDefault() == "Total");
        p.Children.Add(new ScrollViewer { Content = grille, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, HorizontalScrollMode = ScrollMode.Auto, VerticalScrollMode = ScrollMode.Disabled });
        return p;
    }

    /// Choix du mois et de l'année, puis le tableau jour par jour.
    FrameworkElement JourParJour(JsonObject jours)
    {
        var p = new StackPanel { Spacing = 10 };
        var choix = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        var listeMois = new ComboBox { Header = "Mois détaillé", MinWidth = 200, ItemsSource = nomsMois, SelectedIndex = Math.Clamp(mois - 1, 0, 11) };
        var annees = Enumerable.Range(1991, Math.Max(1, dernierAnnee - 1990)).Reverse().Select(a => a.ToString()).ToList();
        var listeAnnee = new ComboBox { Header = "Année", MinWidth = 140, ItemsSource = annees, SelectedItem = annee.ToString() };
        listeMois.SelectionChanged += (_, _) => { if (listeMois.SelectedIndex >= 0 && listeMois.SelectedIndex + 1 != mois) { mois = listeMois.SelectedIndex + 1; moisChoisi = true; Calculer(); } };
        listeAnnee.SelectionChanged += (_, _) => { if (listeAnnee.SelectedItem is string a && int.Parse(a) != annee) { annee = int.Parse(a); moisChoisi = true; Calculer(); } };
        choix.Children.Add(listeMois); choix.Children.Add(listeAnnee);
        p.Children.Add(choix);
        p.Children.Add(Tableau(jours));
        return Ui.Card(p);
    }

    /// Section du cœur : titre puis lignes « libellé : valeur ».
    static FrameworkElement Section(JsonObject s)
    {
        var p = new StackPanel { Spacing = 7 };
        p.Children.Add(Ui.Text(s["titre"]?.GetValue<string>() ?? "", 15, bold: true));
        foreach (var l in (s["lignes"] as JsonArray ?? []).OfType<JsonArray>())
        {
            var ligne = new Grid { ColumnSpacing = 10 };
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) });
            ligne.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var a = Ui.Text(l[0]?.GetValue<string>() ?? "", 13, color: Ui.Secondaire);
            var b = Ui.Text(l.Count > 1 ? l[1]?.GetValue<string>() ?? "" : "", 13);
            Grid.SetColumn(b, 1);
            ligne.Children.Add(a); ligne.Children.Add(b);
            p.Children.Add(ligne);
        }
        return p;
    }
}
