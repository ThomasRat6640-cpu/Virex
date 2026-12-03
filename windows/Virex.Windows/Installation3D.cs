// Vue en 3D d'une installation photovoltaïque simple, pour se représenter le projet : une maison, son toit incliné
// comme les panneaux, tournée selon l'orientation choisie, et les panneaux posés sur le pan exposé.
// C'est une illustration, pas un plan : dimensions de maison fixes, panneaux posés en rangées sur le pan.
// Le nombre de panneaux vient du résultat du calcul (cœur) ; ici on ne fait que dessiner.
using Virex.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Color = global::Windows.UI.Color;

namespace Virex.Windows;

sealed class Installation3D : UserControl
{
    readonly record struct V(double x, double y, double z)
    {
        public static V operator +(V a, V b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
        public static V operator -(V a, V b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
        public static V operator *(V a, double k) => new(a.x * k, a.y * k, a.z * k);
        public double Dot(V b) => x * b.x + y * b.y + z * b.z;
        public V Cross(V b) => new(y * b.z - z * b.y, z * b.x - x * b.z, x * b.y - y * b.x);
        public V Unit() { double l = Math.Sqrt(Dot(this)); return l > 0 ? this * (1 / l) : this; }
    }

    /// Une face à peindre : ses sommets, sa couleur de base, et si elle reçoit l'éclairage du soleil.
    /// `support` : numéro de la face sur laquelle celle-ci est posée (panneau sur le toit, porte sur le mur) ; elle est dessinée
    /// juste après son support, et seulement s'il est vu de face (sinon le tri par profondeur la ferait passer derrière).
    /// `toiture` : face du toit du bâtiment réel, dessinée après tous les murs (vu d'en haut, un toit n'est jamais caché par ses propres murs).
    /// `photo` : face recouverte de la photo aérienne (sol et toits du bâtiment réel) ; `sol` : morceau du sol, dessiné en premier.
    sealed record Face(V[] pts, Color couleur, bool ombree = true, Color? trait = null, double epaisseur = 0.6, int support = -1, bool toiture = false,
                       bool photo = false, bool sol = false);

    // Photo aérienne plaquée sur le sol et les toits : carrée, centrée sur le centre du bâtiment, `photoDemi` m de chaque côté
    const int PixelsPhoto = 2048;   // photo du sol en haute définition (nette en plein écran)
    ImageSource? photoSol; string photoCle = ""; double photoDemi;

    /// Charge (une fois par bâtiment et par cadre) la photo aérienne centrée sur le bâtiment.
    void ChargerPhoto(string pays, double lon, double lat, double demi)
    {
        string cle = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{lon:0.0000000},{lat:0.0000000},{demi:0.0}");
        if (cle == photoCle) return;
        photoCle = cle; photoDemi = demi;
        var image = new BitmapImage { DecodePixelWidth = PixelsPhoto };
        image.ImageFailed += (_, _) => { if (photoSol == image) { photoSol = null; Dessiner(); } };
        image.UriSource = new Uri(AdresseSolaire.photoPays(pays, lon, lat, demi, PixelsPhoto).url);
        photoSol = image;
    }

    (double lon, double lat)? lieuP;
    /// Parking : photo satellite (Esri World Imagery) carrée, centrée sur le lieu posé sur la carte, `demi` m de chaque côté.
    static readonly System.Net.Http.HttpClient clientTuiles = ClientTuiles();
    static System.Net.Http.HttpClient ClientTuiles() { var c = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(20) }; c.DefaultRequestHeaders.UserAgent.ParseAdd("Virex/1.0 (application gratuite de calcul du batiment)"); return c; }
    /// Parking : photo satellite carrée centrée sur le lieu posé sur la carte, `demi` m de chaque côté. Assemblée à partir des
    /// tuiles Esri World Imagery (Web Mercator, 256 pixels) puis recadrée exactement sur le carré voulu.
    async void ChargerPhotoSatellite(double lon, double lat, double demi)
    {
        string cle = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"esri {lon:0.0000000},{lat:0.0000000},{demi:0.0}");
        if (cle == photoCle) return;
        photoCle = cle; photoDemi = demi; photoSol = null;
        try
        {
            double cosl = Math.Cos(lat * Math.PI / 180);
            int z = Math.Clamp((int)Math.Floor(Math.Log2(40075016.0 * cosl * 4 / (2 * demi))), 1, 19), n = 1 << z;
            double taille = 40075016.0 * cosl / n, h = demi / taille;   // demi-côté en tuiles (2 au plus)
            double fx = (lon + 180) / 360 * n, r = lat * Math.PI / 180, fy = (1 - Math.Log(Math.Tan(r) + 1 / Math.Cos(r)) / Math.PI) / 2 * n;
            int x0 = (int)Math.Floor(fx - h), x1 = (int)Math.Floor(fx + h), y0 = (int)Math.Floor(fy - h), y1 = (int)Math.Floor(fy + h);
            int nx = x1 - x0 + 1, ny = y1 - y0 + 1, W = nx * 256;
            var tout = new byte[W * ny * 256 * 4];
            var taches = new List<Task>();
            for (int ty = y0; ty <= y1; ty++)
                for (int tx = x0; tx <= x1; tx++)
                {
                    int cx = tx, cy = ty;
                    taches.Add(Task.Run(async () =>
                    {
                        var octets = await clientTuiles.GetByteArrayAsync($"https://server.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/{z}/{cy}/{((cx % n) + n) % n}");
                        using var flux = new global::Windows.Storage.Streams.InMemoryRandomAccessStream();
                        await flux.WriteAsync(System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsBuffer(octets));
                        flux.Seek(0);
                        var dec = await global::Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(flux);
                        var px = (await dec.GetPixelDataAsync(global::Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, global::Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied,
                            new global::Windows.Graphics.Imaging.BitmapTransform(), global::Windows.Graphics.Imaging.ExifOrientationMode.IgnoreExifOrientation,
                            global::Windows.Graphics.Imaging.ColorManagementMode.DoNotColorManage)).DetachPixelData();
                        int ox = (cx - x0) * 256, oy = (cy - y0) * 256;
                        for (int l = 0; l < 256 && l < dec.PixelHeight; l++)
                            Array.Copy(px, l * (int)dec.PixelWidth * 4, tout, ((oy + l) * W + ox) * 4, Math.Min(256, (int)dec.PixelWidth) * 4);
                    }));
                }
            await Task.WhenAll(taches);
            if (cle != photoCle) return;
            // Recadrage : carré de 2 h tuiles centré sur le lieu
            int S = Math.Max(16, (int)Math.Round(2 * h * 256)), dx = (int)Math.Round((fx - h - x0) * 256), dy = (int)Math.Round((fy - h - y0) * 256);
            var bmp = new WriteableBitmap(S, S);
            var sortie = new byte[S * S * 4];
            for (int l = 0; l < S; l++)
            {
                int sy = Math.Clamp(dy + l, 0, ny * 256 - 1);
                Array.Copy(tout, (sy * W + Math.Clamp(dx, 0, W - S)) * 4, sortie, l * S * 4, S * 4);
            }
            using (var s = System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsStream(bmp.PixelBuffer)) s.Write(sortie, 0, sortie.Length);
            bmp.Invalidate();
            photoSol = bmp;
            Dessiner();
        }
        catch { if (cle == photoCle) photoSol = null; }   // pas d'Internet : sol vert
    }

    /// Ajoute au dessin un triangle de la photo : `ecran` (repère du dessin, axe vertical vers le haut) et `plan` (m, autour du centre de la photo).
    /// La photo est posée par une transformation affine exacte aux trois sommets ; le polygone est tracé dans le repère de la photo
    /// avec deux pointes sans surface vers ses coins (0, 0) et (N, N), pour que l'image remplisse exactement son cadre.
    static void Triangle(Canvas toile, double hauteur, ImageSource photo, double demi, P[] ecran, (double x, double y)[] plan)
    {
        var uv = plan.Select(q => AdresseSolaire.versPhoto(q.x, q.y, demi, PixelsPhoto)).ToArray();
        var xy = ecran.Select(p => (x: p.x, y: hauteur - p.y)).ToArray();
        double du1 = uv[1].px - uv[0].px, dv1 = uv[1].py - uv[0].py, du2 = uv[2].px - uv[0].px, dv2 = uv[2].py - uv[0].py;
        double det = du1 * dv2 - du2 * dv1;
        if (Math.Abs(det) < 1e-6) return;
        double dx1 = xy[1].x - xy[0].x, dy1 = xy[1].y - xy[0].y, dx2 = xy[2].x - xy[0].x, dy2 = xy[2].y - xy[0].y;
        double m11 = (dx1 * dv2 - dx2 * dv1) / det, m21 = (du1 * dx2 - du2 * dx1) / det;
        double m12 = (dy1 * dv2 - dy2 * dv1) / det, m22 = (du1 * dy2 - du2 * dy1) / det;
        var matrice = new Matrix(m11, m12, m21, m22, xy[0].x - (uv[0].px * m11 + uv[0].py * m21), xy[0].y - (uv[0].px * m12 + uv[0].py * m22));
        // Petit débord (0,6 px de photo) pour cacher les joints entre triangles voisins
        double gx = uv.Average(q => q.px), gy = uv.Average(q => q.py);
        var pts = new PointCollection();
        var a = uv.Select(q => { double d = Math.Sqrt((q.px - gx) * (q.px - gx) + (q.py - gy) * (q.py - gy)); double k = d > 0 ? 1 + 0.6 / d : 1; return new global::Windows.Foundation.Point(gx + (q.px - gx) * k, gy + (q.py - gy) * k); }).ToArray();
        pts.Add(a[0]); pts.Add(new(0, 0)); pts.Add(a[0]); pts.Add(a[1]); pts.Add(a[2]); pts.Add(new(PixelsPhoto, PixelsPhoto)); pts.Add(a[2]);
        toile.Children.Add(new Polygon { Points = pts, Fill = new ImageBrush { ImageSource = photo, Stretch = Stretch.Fill }, RenderTransform = new MatrixTransform { Matrix = matrice }, IsHitTestVisible = false });
    }

    const double W = 620, H = 380;
    // Maison (m) : longueur le long du faîtage, profondeur, hauteur des murs
    const double Longueur = 11, Profondeur = 8, Murs = 3;

    readonly ContentControl dessin = new();
    readonly TextBlock info = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap };
    const string TexteMaisonType = "Une maison simple avec les panneaux du calcul, orientée et inclinée comme saisi. Fais glisser l'image ou utilise le curseur pour tourner autour.";
    readonly TextBlock sousTitre;
    readonly Slider rotation = new() { Minimum = -180, Maximum = 180, Value = -35, Width = 260, StepFrequency = 1, Header = "Tourner la vue" };
    double lacet = -35, tangage = 28;
    string orientation = "s";
    /// Lieu de l'installation : département choisi sur la carte (vide = aucun) et sa latitude, qui fixe la hauteur du soleil.
    string lieu = ""; double latitude = 46.5;
    double inclinaison = 30, surfacePanneau = 1.95;
    int panneaux = 8;
    bool glisse; double xDepart, lacetDepart;
    /// Adresse tapée sous la carte et bâtiment trouvé à cette adresse (null : maison type).
    AdresseTrouvee? adresse; Batiment? batiment;
    /// Centre de la vue (hauteur, m), recul de la caméra et demi-taille de la scène : réglés selon la taille du bâtiment.
    double centreZ = 2.5, recul = 34, rayon = 7.5;
    /// Appelé par le bouton « Prendre l'orientation de ce toit » avec l'orientation du calculateur (s, seso, eo).
    public Action<string>? OrientationDuToit;
    // Sens du toit : le faîtage est deviné le long des grands murs ; ce bouton le tourne de 90° si la pente n'est pas la bonne
    bool faitageTourne; Batiment? batimentInverse;
    readonly Button boutonInverser = new() { Content = "Inverser le sens du toit (pente pas dans le bon sens)", Visibility = Visibility.Collapsed };
    // Choix des pans équipés de panneaux (toit à deux pans) : [0] le mieux exposé, [1] l'autre
    readonly bool[] pansChoisis = [true, false];
    readonly CheckBox[] casesPans = [new(), new()];
    readonly StackPanel choixPans = new() { Spacing = 2 };
    bool majCases;

    /// Nom d'une direction (azimut depuis le sud, négatif à l'est), arrondie au huitième de tour.
    static string NomAzimut(double az)
    {
        string[] noms = ["sud", "sud-ouest", "ouest", "nord-ouest", "nord", "nord-est", "est", "sud-est"];
        int k = ((int)Math.Round(az / 45) % 8 + 8) % 8;
        return noms[k];
    }

    // Place sur le toit : nombre de panneaux du calcul qui tiennent ; au-delà, alerte et bouton pour limiter le calcul
    int capacite;
    readonly TextBlock alerte = new() { FontSize = 13, TextWrapping = TextWrapping.Wrap, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
    readonly Button boutonLimiter = new() { Visibility = Visibility.Collapsed };
    /// Appelé avec le nombre de panneaux qui tiennent sur le toit (bouton « Limiter le calcul »).
    public Action<int>? LimiterPanneaux;
    /// Résumé de la pose pour la note de calcul : « 16 sur 20 », pans équipés. Vide avant le premier dessin.
    public string PoseSurToit { get; private set; } = "";
    double Faitage(Batiment b) => (AdresseSolaire.directionFaitage(b) + (faitageTourne ? 90 : 0)) % 180;
    readonly Button boutonOrientation = new() { Content = "Prendre l'orientation de ce toit pour le calcul", Visibility = Visibility.Collapsed };

    // Course du soleil : jour (le 21 du mois) et heure solaire choisis avec la jauge
    double heure = 12; int mois = 6;
    readonly Slider jaugeHeure = new() { Minimum = 4, Maximum = 20, Value = 12, StepFrequency = 0.25, Width = 300, Header = "Heure solaire" };
    readonly ComboBox choixJour = new() { Header = "Jour" };
    readonly Button animer = new() { Content = "▶ Animer la journée", VerticalAlignment = VerticalAlignment.Bottom };
    readonly DispatcherTimer minuterie = new() { Interval = TimeSpan.FromMilliseconds(70) };
    readonly TextBlock flux = new() { FontSize = 13, TextWrapping = TextWrapping.Wrap, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
    // Zoom et déplacement de la vue : molette, glisser avec le bouton droit (ou Maj + glisser)
    double zoomVue = 1, decalX, decalY;
    bool deplace; double yDepart, tangageDepart, decalXDepart, decalYDepart;

    static readonly string[] nomsMois = ["janvier", "février", "mars", "avril", "mai", "juin", "juillet", "août", "septembre", "octobre", "novembre", "décembre"];

    public Installation3D()
    {
        var corps = new StackPanel { Spacing = 8 };
        corps.Children.Add(Ui.Text("Installation en 3D", 14, bold: true));
        sousTitre = Ui.Text(TexteMaisonType, 12, color: Ui.Secondaire);
        corps.Children.Add(sousTitre);
        var cadre = new Border { CornerRadius = new CornerRadius(8), Child = dessin, Background = new SolidColorBrush(Color.FromArgb(255, 214, 233, 248)), HorizontalAlignment = HorizontalAlignment.Left };
        Brancher(cadre);
        rotation.ValueChanged += (_, e) => { lacet = e.NewValue; if (enGlisse || glisse) DessinerBientot(); else Dessiner(); };
        corps.Children.Add(new Viewbox { Child = cadre, Stretch = Stretch.Uniform, MaxWidth = W, HorizontalAlignment = HorizontalAlignment.Left });
        var pleinEcran = new Button { Content = "⛶ Plein écran" };
        pleinEcran.Click += (_, _) => OuvrirPleinEcran();
        corps.Children.Add(pleinEcran);
        // Légende des couleurs du dessin
        var legende = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 150, ItemHeight = 24 };
        foreach (var (nom, couleur) in new[]
        {
            ("Toit en tuiles", Color.FromArgb(255, 176, 92, 70)), ("Toit-terrasse", Color.FromArgb(255, 170, 170, 165)),
            ("Murs et façades", Color.FromArgb(255, 238, 228, 210)), ("Fenêtres", Color.FromArgb(255, 96, 128, 150)),
            ("Panneaux solaires", Color.FromArgb(255, 32, 52, 110)), ("Ombre portée", Color.FromArgb(255, 70, 80, 95)),
            ("Rayons du soleil", Color.FromArgb(255, 255, 214, 110)), ("Course du soleil", Color.FromArgb(255, 240, 150, 20)),
        })
        {
            var ligne = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            ligne.Children.Add(new Border { Width = 16, Height = 12, CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(couleur),
                                            BorderBrush = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)), BorderThickness = new Thickness(0.5), VerticalAlignment = VerticalAlignment.Center });
            var t = Ui.Text(nom, 12); t.VerticalAlignment = VerticalAlignment.Center;
            ligne.Children.Add(t);
            legende.Children.Add(ligne);
        }
        corps.Children.Add(legende);
        // Nombre de panneaux du calcul posés sur le toit, et alerte si le toit est plein
        boutonLimiter.Click += (_, _) => { if (capacite > 0) LimiterPanneaux?.Invoke(capacite); };
        // Pans à équiper : cocher l'autre pan ajoute de la place pour les panneaux du calcul
        choixPans.Children.Add(Ui.Text("Pans du toit équipés de panneaux", 13, bold: true));
        for (int i = 0; i < 2; i++)
        {
            int k = i;
            void Changer()
            {
                if (majCases) return;
                pansChoisis[k] = casesPans[k].IsChecked == true;
                if (!pansChoisis[0] && !pansChoisis[1]) { pansChoisis[k] = true; majCases = true; casesPans[k].IsChecked = true; majCases = false; return; }   // au moins un pan
                Dessiner();
            }
            casesPans[i].Checked += (_, _) => Changer();
            casesPans[i].Unchecked += (_, _) => Changer();
            choixPans.Children.Add(casesPans[i]);
        }
        choixPans.Children.Add(Ui.Text("Le calcul garde l'orientation saisie : des panneaux sur un pan moins bien exposé produiront moins que prévu.", 12, color: Ui.Secondaire));
        corps.Children.Add(choixPans);
        corps.Children.Add(alerte);
        corps.Children.Add(boutonLimiter);
        // Zoom et recentrage
        var zoom = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var moins = new Button { Content = "−", MinWidth = 36 }; var plus = new Button { Content = "+", MinWidth = 36 }; var recentrer = new Button { Content = "Recentrer la vue" };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(moins, "Dézoomer la vue 3D"); Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(plus, "Zoomer la vue 3D");
        moins.Click += (_, _) => Zoomer(1 / 1.3); plus.Click += (_, _) => Zoomer(1.3);
        recentrer.Click += (_, _) => { zoomVue = 1; decalX = decalY = 0; tangage = 28; Dessiner(); };
        zoom.Children.Add(moins); zoom.Children.Add(plus); zoom.Children.Add(recentrer);
        zoom.Children.Add(Ui.Text("Molette : zoom. Glisser : tourner et monter / descendre. Clic droit + glisser (ou Maj) : se déplacer.", 12, color: Ui.Secondaire));
        corps.Children.Add(zoom);
        // Jauge horaire : le soleil suit sa course du jour choisi
        foreach (var m in nomsMois) choixJour.Items.Add("21 " + m);
        choixJour.SelectedIndex = mois - 1;
        choixJour.SelectionChanged += (_, _) => { mois = choixJour.SelectedIndex + 1; if (jourPE != null && jourPE.SelectedIndex != choixJour.SelectedIndex) jourPE.SelectedIndex = choixJour.SelectedIndex; Dessiner(); };
        jaugeHeure.ValueChanged += (_, e) => { heure = e.NewValue; if (heurePE != null && heurePE.Value != e.NewValue) heurePE.Value = e.NewValue; Dessiner(); };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(jaugeHeure, "Heure solaire");
        animer.Click += (_, _) => BasculerAnimation();
        minuterie.Tick += (_, _) =>
        {
            var (_, coucher) = Soleil.leverCoucher(adresse?.lat ?? latitude, Soleil.jour21(mois));
            if (heure + 0.1 > Math.Min(coucher, jaugeHeure.Maximum)) { minuterie.Stop(); animer.Content = "▶ Animer la journée"; return; }
            jaugeHeure.Value = heure + 0.1;
        };
        Unloaded += (_, _) => { minuterie.Stop(); fenetrePE?.Close(); };
        var soleilLigne = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        soleilLigne.Children.Add(choixJour); soleilLigne.Children.Add(jaugeHeure); soleilLigne.Children.Add(animer);
        corps.Children.Add(Ui.Text("Course du soleil", 14, bold: true));
        corps.Children.Add(soleilLigne);
        corps.Children.Add(flux);
        // « Tourner la vue » : le curseur, puis les vues toutes faites en dessous
        var vues = new StackPanel { Spacing = 6 };
        vues.Children.Add(rotation);
        var boutonsVues = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var (nom, angle) in new[] { ("Vue du sud", 0.0), ("Vue de trois quarts", -35.0), ("Vue de côté", -90.0) })
        {
            var b = new Button { Content = nom };
            b.Click += (_, _) => rotation.Value = angle;
            boutonsVues.Children.Add(b);
        }
        vues.Children.Add(boutonsVues);
        corps.Children.Add(vues);
        corps.Children.Add(info);
        boutonOrientation.Click += (_, _) => { if (batiment != null) OrientationDuToit?.Invoke(AdresseSolaire.orientationProche(AdresseSolaire.azimutPanExpose(Faitage(batiment)))); };
        corps.Children.Add(boutonOrientation);
        boutonInverser.Click += (_, _) => { faitageTourne = !faitageTourne; Dessiner(); };
        corps.Children.Add(boutonInverser);
        Content = corps;
        Dessiner();
    }

    /// Contrôle en image (--snapshot) : comme le bouton « Inverser le sens du toit ».
    internal void InverserToit() { faitageTourne = !faitageTourne; Dessiner(); }

    /// Contrôle en image (--snapshot) : comme les cases des pans.
    internal void Pans(bool expose, bool autre) { pansChoisis[0] = expose; pansChoisis[1] = autre; Dessiner(); }

    /// Souris sur un cadre de dessin (la vue de la page ou celle du plein écran) : tourner, monter / descendre, déplacer, zoomer.
    void Brancher(Border cadre)
    {
        cadre.PointerPressed += (_, e) =>
        {
            var p = e.GetCurrentPoint(cadre);
            // Bouton droit ou Maj : déplacer la vue ; bouton gauche : tourner autour (gauche-droite) et changer la hauteur de vue (haut-bas)
            deplace = p.Properties.IsRightButtonPressed || e.KeyModifiers.HasFlag(global::Windows.System.VirtualKeyModifiers.Shift);
            glisse = true; xDepart = p.Position.X; yDepart = p.Position.Y; lacetDepart = lacet; tangageDepart = tangage; decalXDepart = decalX; decalYDepart = decalY;
            cadre.CapturePointer(e.Pointer);
        };
        cadre.PointerMoved += (_, e) =>
        {
            if (!glisse) return;
            var p = e.GetCurrentPoint(cadre).Position;
            if (deplace) { decalX = decalXDepart + p.X - xDepart; decalY = decalYDepart + p.Y - yDepart; DessinerBientot(); return; }
            tangage = Math.Clamp(tangageDepart + (p.Y - yDepart) * 0.3, 8, 85);
            lacet = Normaliser(lacetDepart + (p.X - xDepart) * 0.6);
            enGlisse = true;
            if (rotation.Value != lacet) rotation.Value = lacet; else DessinerBientot();
            enGlisse = false;
        };
        cadre.PointerReleased += (_, e) => { glisse = false; cadre.ReleasePointerCapture(e.Pointer); };
        cadre.PointerWheelChanged += (_, e) => { zoomVue = Math.Clamp(zoomVue * (e.GetCurrentPoint(cadre).Properties.MouseWheelDelta > 0 ? 1.2 : 1 / 1.2), 0.4, 8); DessinerBientot(); e.Handled = true; };
    }

    // Fluidité : pendant un glissement ou un zoom à la molette, la souris envoie bien plus d'événements que l'écran
    // n'affiche d'images. On ne redessine qu'une fois par image affichée (le dernier état gagne), pas à chaque événement.
    bool dessinDemande, enGlisse;
    void DessinerBientot()
    {
        if (dessinDemande) return;
        dessinDemande = true;
        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += AuProchainAffichage;
    }
    void AuProchainAffichage(object? sender, object e)
    {
        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= AuProchainAffichage;
        dessinDemande = false;
        Dessiner();
    }

    void BasculerAnimation()
    {
        if (minuterie.IsEnabled) { minuterie.Stop(); animer.Content = "▶ Animer la journée"; Dessiner(); return; }
        var (lever, coucher) = Soleil.leverCoucher(adresse?.lat ?? latitude, Soleil.jour21(mois));
        if (heure >= coucher - 0.1) jaugeHeure.Value = Math.Max(jaugeHeure.Minimum, Math.Floor(lever * 4) / 4);
        minuterie.Start(); animer.Content = "⏸ Pause";
        Dessiner();
    }

    // Plein écran : une fenêtre à part, avec le dessin en grand et ses propres commandes (jour, heure, animation, zoom),
    // reliées à celles de la page
    Window? fenetrePE; ContentControl? hotePleinEcran; ComboBox? jourPE; Slider? heurePE; Button? animPE; TextBlock? fluxPE;

    void OuvrirPleinEcran()
    {
        if (fenetrePE != null) { fenetrePE.Activate(); return; }
        var w = new Window { Title = "Installation en 3D — plein écran" };
        var hote = new ContentControl();
        var cadre = new Border { Child = hote, CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(Color.FromArgb(255, 214, 233, 248)) };
        Brancher(cadre);
        var jour = new ComboBox { Header = "Jour", MinWidth = 150 };
        foreach (var m in nomsMois) jour.Items.Add("21 " + m);
        jour.SelectedIndex = mois - 1;
        jour.SelectionChanged += (_, _) => { if (jour.SelectedIndex >= 0) choixJour.SelectedIndex = jour.SelectedIndex; };
        var h = new Slider { Header = "Heure solaire", Minimum = jaugeHeure.Minimum, Maximum = jaugeHeure.Maximum, StepFrequency = 0.25, Width = 480, Value = heure };
        h.ValueChanged += (_, e) => { if (jaugeHeure.Value != e.NewValue) jaugeHeure.Value = e.NewValue; };
        var anim = new Button { Content = animer.Content, VerticalAlignment = VerticalAlignment.Bottom };
        anim.Click += (_, _) => BasculerAnimation();
        var moins = new Button { Content = "−", MinWidth = 40, VerticalAlignment = VerticalAlignment.Bottom }; var plus = new Button { Content = "+", MinWidth = 40, VerticalAlignment = VerticalAlignment.Bottom };
        moins.Click += (_, _) => Zoomer(1 / 1.3); plus.Click += (_, _) => Zoomer(1.3);
        var recentrer = new Button { Content = "Recentrer", VerticalAlignment = VerticalAlignment.Bottom };
        recentrer.Click += (_, _) => { zoomVue = 1; decalX = decalY = 0; tangage = 28; Dessiner(); };
        var quitter = new Button { Content = "✕ Quitter le plein écran (Échap)", VerticalAlignment = VerticalAlignment.Bottom };
        quitter.Click += (_, _) => w.Close();
        var barre = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Padding = new Thickness(20, 12, 20, 8) };
        foreach (var c in new FrameworkElement[] { jour, h, anim, moins, plus, recentrer, quitter }) barre.Children.Add(c);
        var texte = new TextBlock { FontSize = 15, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(20, 6, 20, 14), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
        var grille = new Grid { Background = Ui.Res("SolidBackgroundFillColorBaseBrush") };
        grille.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grille.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grille.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var grand = new Viewbox { Child = cadre, Stretch = Stretch.Uniform, Margin = new Thickness(20, 0, 20, 0) };
        Grid.SetRow(grand, 1); Grid.SetRow(texte, 2);
        grille.Children.Add(barre); grille.Children.Add(grand); grille.Children.Add(texte);
        var echap = new Microsoft.UI.Xaml.Input.KeyboardAccelerator { Key = global::Windows.System.VirtualKey.Escape };
        echap.Invoked += (_, e) => { e.Handled = true; w.Close(); };
        grille.KeyboardAccelerators.Add(echap);
        w.Content = grille;
        w.Closed += (_, _) => { fenetrePE = null; hotePleinEcran = null; jourPE = null; heurePE = null; animPE = null; fluxPE = null; Dessiner(); };
        (fenetrePE, hotePleinEcran, jourPE, heurePE, animPE, fluxPE) = (w, hote, jour, h, anim, texte);
        w.AppWindow.SetPresenter(Microsoft.UI.Windowing.AppWindowPresenterKind.FullScreen);
        Dessiner();
        w.Activate();
    }

    void Zoomer(double facteur) { zoomVue = Math.Clamp(zoomVue * facteur, 0.4, 8); Dessiner(); }

    /// Contrôle en image (--snapshot) : jour, heure, zoom.
    internal void Moment(int m, double h, double zoom = 1) { zoomVue = zoom; choixJour.SelectedIndex = m - 1; jaugeHeure.Value = h; Dessiner(); }

    static double Normaliser(double a) { while (a > 180) a -= 360; while (a < -180) a += 360; return a; }

    /// Met la vue à jour : orientation du pan (s, seso, eo), inclinaison (°), nombre et surface des panneaux.
    public void Mettre(string orientation, double inclinaison, int panneaux, double surfacePanneau, string lieu = "", double latitude = 46.5)
    {
        this.lieu = lieu; this.latitude = latitude > 0 ? latitude : 46.5;
        this.orientation = orientation; this.inclinaison = inclinaison;
        this.panneaux = Math.Clamp(panneaux, 0, 10000); this.surfacePanneau = surfacePanneau > 0.2 ? surfacePanneau : 1.95;
        Dessiner();
    }

    // Ombrière de parking : file de places sous des portiques à poteau unique et console (calculateur « Ombrière photovoltaïque de parking »)
    bool parking; int places = 20, files = 1; double hpP = 3, lcP = 5, eP = 5;

    /// Ombrière de parking : places, hauteur du poteau, porte-à-faux, entraxe, pente des panneaux, orientation, panneaux du calcul.
    public void MettreParking(int places, int rangees, double hp, double lc, double e, double pente, string orientation, int panneaux, double surfacePanneau, string lieu = "", double latitude = 46.5, (double lon, double lat)? lieuCarte = null)
    {
        lieuP = lieuCarte;
        parking = true; batiment = null;
        (this.places, files, hpP, lcP, eP) = (Math.Clamp(places, 1, 2000), Math.Clamp(rangees, 1, 100), Math.Max(1, hp), Math.Max(0.5, lc), Math.Max(0.5, e));
        pansChoisis[0] = true; pansChoisis[1] = false;
        sousTitre.Text = "L'ombrière du parking avec les panneaux du calcul, orientée et inclinée comme saisi. Fais glisser l'image ou utilise le curseur pour tourner autour.";
        Mettre(orientation, pente, panneaux, surfacePanneau, lieu, latitude);
    }

    /// Parking : sol en enrobé, places marquées, voitures, portiques (poteau et console) et panneaux sur chaque console.
    /// Une ombrière par rangée de places, rangées séparées par une allée de 6 m. Les poteaux sont du côté bas (sud),
    /// la console monte vers le nord : les panneaux regardent l'orientation saisie.
    List<Face> SceneParking(out int poses, out double pente)
    {
        pente = Math.Clamp(inclinaison, 0, 30);
        double t = Math.Tan(pente * Math.PI / 180), lp = AcierBoisModules.OmbrierePV.LargeurPlace, L = places * lp, demiL = L / 2, D = lcP;
        const double allee = 6;
        double pasFile = D + allee, profondeur = files * D + (files - 1) * allee;
        double rot = orientation switch { "seso" => 45, "eo" => 90, _ => 0 } * Math.PI / 180;
        V R(double x, double y, double z) => new(x * Math.Cos(rot) - y * Math.Sin(rot), x * Math.Sin(rot) + y * Math.Cos(rot), z);
        double sol = Math.Max(demiL, profondeur / 2) + 25;
        var faces = new List<Face>
        {
            new([new V(-sol, -sol, -0.01), new V(sol, -sol, -0.01), new V(sol, sol, -0.01), new V(-sol, sol, -0.01)], Color.FromArgb(255, 150, 190, 120), false, Color.FromArgb(255, 150, 190, 120)),
        };
        // Lieu posé sur la carte : photo satellite du lieu sous le parking (sol en 8 × 8 carreaux pour suivre la perspective)
        if (lieuP is { } lieuSat)
        {
            ChargerPhotoSatellite(lieuSat.lon, lieuSat.lat, sol);
            for (int i = 0; i < 8; i++)
                for (int j = 0; j < 8; j++)
                {
                    double xa = -sol + sol * i / 4, xb = -sol + sol * (i + 1) / 4, ya = -sol + sol * j / 4, yb = -sol + sol * (j + 1) / 4;
                    faces.Add(new([new V(xa, ya, -0.005), new V(xb, ya, -0.005), new V(xb, yb, -0.005), new V(xa, yb, -0.005)], Color.FromArgb(255, 150, 190, 120), false, null, 0, photo: true, sol: true));
                }
        }
        else { photoSol = null; photoCle = ""; }
        Color enrobe = Color.FromArgb(255, 92, 96, 102), blanc = Color.FromArgb(255, 235, 235, 235);
        // Enrobé de tout le parking, allée d'accès devant la première rangée comprise
        faces.Add(new([R(-demiL - 1.5, -profondeur / 2 - allee, 0), R(demiL + 1.5, -profondeur / 2 - allee, 0), R(demiL + 1.5, profondeur / 2 + 1, 0), R(-demiL - 1.5, profondeur / 2 + 1, 0)], enrobe, false, sol: true));
        bool voitures = places * files <= 400;   // au-delà, trop de détails : structure et panneaux seulement
        // Au plus 90 voitures dessinées (chacune compte une centaine de faces) : au-delà, une place sur `pasVoiture`
        int pasVoiture = Math.Max(1, (int)Math.Ceiling(places * files * 0.75 / 90));
        Color[] teintes = [Color.FromArgb(255, 178, 34, 34), Color.FromArgb(255, 30, 64, 140), Color.FromArgb(255, 228, 228, 232), Color.FromArgb(255, 35, 35, 40),
                           Color.FromArgb(255, 125, 135, 145), Color.FromArgb(255, 20, 95, 70), Color.FromArgb(255, 200, 150, 40)];
        Color acier = Color.FromArgb(255, 170, 175, 182), vitre = Color.FromArgb(255, 58, 78, 98), pneu = Color.FromArgb(255, 25, 25, 28);
        double l = 1.13, h = surfacePanneau / l, jeu = 0.02, cp = Math.Cos(pente * Math.PI / 180), sp = Math.Sin(pente * Math.PI / 180);
        double rampant = D / cp;
        int colonnes = Math.Max(0, (int)Math.Floor((L + jeu) / (l + jeu))), rangees = Math.Max(0, (int)Math.Floor((rampant + jeu) / (h + jeu)));
        int parOmbriere = colonnes * rangees;
        capacite = parOmbriere * files;
        poses = Math.Min(panneaux, capacite);
        int restants = poses;
        int portiques = (int)Math.Ceiling(L / eP) + 1;
        double pas = L / Math.Max(1, portiques - 1);

        void Quad(V a, V b, V c, V d, Color col, bool ombree = true) => faces.Add(new([a, b, c, d], col, ombree));
        void Boite(double x0, double x1, double y0, double y1, double z0, double z1, Color c)
        {
            Quad(R(x0, y0, z1), R(x1, y0, z1), R(x1, y1, z1), R(x0, y1, z1), c);
            Quad(R(x0, y0, z0), R(x1, y0, z0), R(x1, y0, z1), R(x0, y0, z1), c);
            Quad(R(x0, y1, z0), R(x1, y1, z0), R(x1, y1, z1), R(x0, y1, z1), c);
            Quad(R(x0, y0, z0), R(x0, y1, z0), R(x0, y1, z1), R(x0, y0, z1), c);
            Quad(R(x1, y0, z0), R(x1, y1, z0), R(x1, y1, z1), R(x1, y0, z1), c);
        }
        // Voiture garée, nez vers le fond de la place (+y), dessinée par profils extrudés : caisse galbée (coffre, capot
        // plongeant), habitacle vitré avec montants et toit, roues rondes avec jante, pare-chocs, rétroviseurs, phares et feux
        Color jante = Color.FromArgb(255, 190, 194, 200), noirMat = Color.FromArgb(255, 40, 42, 46);
        void Extruder((double y, double z)[] pr, double xa, double xb, double yo, Color cote, Func<int, Color> dessus)
        {
            faces.Add(new(pr.Select(p => R(xa, yo + p.y, p.z)).ToArray(), cote, true));
            faces.Add(new(pr.Select(p => R(xb, yo + p.y, p.z)).ToArray(), cote, true));
            for (int i = 0; i < pr.Length; i++)
            {
                var (a, b) = (pr[i], pr[(i + 1) % pr.Length]);
                Quad(R(xa, yo + a.y, a.z), R(xb, yo + a.y, a.z), R(xb, yo + b.y, b.z), R(xa, yo + b.y, b.z), dessus(i));
            }
        }
        void Roue(double xa, double xb, double yc, double ext)
        {
            const double rr = 0.33; const int nb = 8;
            var pr = Enumerable.Range(0, nb).Select(i => (yc + rr * Math.Cos(2 * Math.PI * i / nb), rr + rr * Math.Sin(2 * Math.PI * i / nb))).ToArray();
            Extruder(pr.Select(p => (p.Item1, p.Item2)).ToArray(), xa, xb, 0, pneu, _ => pneu);
            faces.Add(new(Enumerable.Range(0, nb).Select(i => R(ext, yc + 0.2 * Math.Cos(2 * Math.PI * i / nb), rr + 0.2 * Math.Sin(2 * Math.PI * i / nb))).ToArray(), jante, true));
        }
        void Voiture(double xc, double y0, Color c)
        {
            const double la = 1.8;
            double x0 = xc - la / 2, x1 = xc + la / 2;
            // Roues (avant et arrière), légèrement rentrées sous la caisse
            foreach (var yr in new[] { 0.85, 3.45 })
            {
                Roue(x0 + 0.04, x0 + 0.26, y0 + yr, x0 + 0.035);
                Roue(x1 - 0.26, x1 - 0.04, y0 + yr, x1 - 0.035);
            }
            // Caisse : profil de côté (y depuis l'arrière, z) avec passages de roue découpés, coffre et capot arrondis
            var caisse = new List<(double, double)> { (0.05, 0.34), (0.0, 0.55), (0.02, 0.72), (0.12, 0.84), (0.4, 0.9), (1.0, 0.93), (1.3, 0.97), (3.0, 0.97), (3.5, 0.92), (3.95, 0.84), (4.22, 0.74), (4.3, 0.6), (4.28, 0.42), (4.2, 0.34) };
            int basDebut = caisse.Count - 1;
            foreach (var yc in new[] { 3.45, 0.85 })
                for (int a = 0; a <= 180; a += 30)
                    caisse.Add((yc + 0.42 * Math.Cos(a * Math.PI / 180), 0.33 + 0.42 * Math.Sin(a * Math.PI / 180)));
            Extruder([.. caisse], x0, x1, y0, c, i => i >= basDebut ? noirMat : c);
            // Habitacle : vitres teintées (lunette, vitres latérales, pare-brise), toit couleur de caisse
            (double, double)[] cabine = [(1.05, 0.95), (1.55, 1.38), (1.8, 1.45), (2.7, 1.45), (3.05, 0.97)];
            Extruder(cabine, x0 + 0.1, x1 - 0.1, y0, vitre, i => i is 0 or 3 ? vitre : c);
            // Montants avant, milieu et arrière sur chaque côté, toit débordant légèrement
            foreach (var xm in new[] { x0 + 0.096, x1 - 0.096 })
                foreach (var montant in new (double, double)[][] { [(3.05, 0.97), (2.9, 0.97), (2.6, 1.45), (2.7, 1.45)], [(2.18, 0.97), (2.3, 0.97), (2.3, 1.45), (2.18, 1.45)], [(1.05, 0.95), (1.4, 0.95), (1.8, 1.45), (1.55, 1.38)] })
                    faces.Add(new(montant.Select(p => R(xm, y0 + p.Item1, p.Item2)).ToArray(), c, true));
            Boite(x0 + 0.12, x1 - 0.12, y0 + 1.78, y0 + 2.72, 1.45, 1.48, c);
            // Calandre
            Quad(R(x0 + 0.55, y0 + 4.305, 0.42), R(x1 - 0.55, y0 + 4.305, 0.42), R(x1 - 0.55, y0 + 4.305, 0.6), R(x0 + 0.55, y0 + 4.305, 0.6), noirMat, false);
            // Pare-chocs, rétroviseurs
            Boite(x0 + 0.02, x1 - 0.02, y0 - 0.05, y0 + 0.12, 0.3, 0.5, noirMat);
            Boite(x0 + 0.02, x1 - 0.02, y0 + 4.18, y0 + 4.35, 0.3, 0.5, noirMat);
            Boite(x0 - 0.16, x0, y0 + 2.95, y0 + 3.08, 0.98, 1.1, c);
            Boite(x1, x1 + 0.16, y0 + 2.95, y0 + 3.08, 0.98, 1.1, c);
            // Phares (avant, en biseau) et feux (arrière)
            foreach (var xf in new[] { x0 + 0.12, x1 - 0.52 })
            {
                Quad(R(xf, y0 + 4.23, 0.62), R(xf + 0.4, y0 + 4.23, 0.62), R(xf + 0.4, y0 + 4.18, 0.75), R(xf, y0 + 4.18, 0.75), Color.FromArgb(255, 250, 246, 220), false);
                Quad(R(xf, y0 - 0.005, 0.66), R(xf + 0.4, y0 - 0.005, 0.66), R(xf + 0.4, y0 + 0.03, 0.8), R(xf, y0 + 0.03, 0.8), Color.FromArgb(255, 210, 25, 25), false);
            }
        }

        for (int f = 0; f < files; f++)
        {
            // Rangée f : de yA (côté poteaux, bas) à yA + D (bout de console, haut)
            double yA = -profondeur / 2 + f * pasFile;
            double Z(double y) => hpP + (y - yA) * t;
            for (int k = 0; k <= places; k++)
            {
                double x = -demiL + k * lp;
                faces.Add(new([R(x - 0.06, yA, 0.005), R(x + 0.06, yA, 0.005), R(x + 0.06, yA + D, 0.005), R(x - 0.06, yA + D, 0.005)], blanc, false, sol: true));
            }
            if (voitures)
                for (int k = 0; k < places; k++)
                {
                    if ((k + 2 * f) % 4 == 3 || (k + f) % pasVoiture != 0) continue;   // quelques places libres
                    double xc = -demiL + (k + 0.5) * lp;
                    Voiture(xc, yA + Math.Max(0.3, (D - 4.3) / 2), teintes[(k * 5 + f * 3 + 2) % teintes.Length]);
                }
            for (int k = 0; k < portiques; k++)
            {
                double x = -demiL + k * pas, y = yA + 0.2;
                Boite(x - 0.15, x + 0.15, y - 0.15, y + 0.15, 0, Z(y) - 0.25, acier);
                Quad(R(x - 0.1, yA, Z(yA) - 0.25), R(x + 0.1, yA, Z(yA) - 0.25), R(x + 0.1, yA + D, Z(yA + D) - 0.25), R(x - 0.1, yA + D, Z(yA + D) - 0.25), acier);
            }
            // Panneaux de cette ombrière (le calcul les répartit ombrière par ombrière)
            int ici = Math.Min(restants, parOmbriere); restants -= ici;
            var u = new V(1, 0, 0); var v = new V(0, cp, sp);
            var origine = new V(-demiL, yA, Z(yA) + 0.05);
            double debut = (L - colonnes * (l + jeu) + jeu) / 2, marge = (rampant - rangees * (h + jeu) + jeu) / 2;
            for (int k = 0; k < ici; k++)
            {
                int r = k / Math.Max(1, colonnes), c = k % Math.Max(1, colonnes);
                var p0 = origine + u * (debut + c * (l + jeu)) + v * (marge + r * (h + jeu));
                V Tourne(V p) => R(p.x, p.y, p.z);
                faces.Add(new([Tourne(p0), Tourne(p0 + u * l), Tourne(p0 + u * l + v * h), Tourne(p0 + v * h)], Color.FromArgb(255, 32, 52, 110), true, Color.FromArgb(255, 200, 210, 225), 0.8, toiture: true));   // dessinés après les voitures (au-dessus)
            }
        }
        rayon = Math.Max(7.5, Math.Sqrt(demiL * demiL + profondeur * profondeur / 4));
        centreZ = hpP / 2;
        recul = 34 * rayon / 7.5;
        return faces;
    }

    /// Bâtiment réel à l'adresse tapée sous la carte (null, null : retour à la maison type).
    public void MettreBatiment(AdresseTrouvee? adresse, Batiment? batiment)
    {
        if (parking) { this.adresse = adresse; Dessiner(); return; }   // ombrière : seule la latitude de l'adresse sert
        this.adresse = adresse; this.batiment = batiment;
        if (batiment != this.batimentInverse) { faitageTourne = false; batimentInverse = batiment; pansChoisis[0] = true; pansChoisis[1] = false; }
        sousTitre.Text = batiment != null ? "Le bâtiment réel à l'adresse tapée sous la carte (épingle rouge), avec les panneaux du calcul. Fais glisser l'image ou utilise le curseur pour tourner autour." : TexteMaisonType;
        Dessiner();
    }

    void Dessiner()
    {
        var sk = new Sk(W, H);
        string forme = ""; int poses; double pente; List<Face> faces;
        if (parking) faces = SceneParking(out poses, out pente);
        else if (batiment != null) faces = SceneBatiment(batiment, out poses, out pente, out forme);
        else { centreZ = 2.5; recul = 34; rayon = 7.5; faces = Scene(out poses, out pente); }
        double latitude = adresse?.lat ?? this.latitude;
        // Caméra : lacet autour de la verticale, tangage vers le bas ; perspective légère
        double a = lacet * Math.PI / 180, b = tangage * Math.PI / 180;
        var oeil = new V(Math.Sin(a) * Math.Cos(b), -Math.Cos(a) * Math.Cos(b), Math.Sin(b));   // vers l'observateur
        var droite = new V(Math.Cos(a), Math.Sin(a), 0);
        var haut = oeil.Cross(droite).Unit();   // vertical de l'écran, vers le ciel (composante z positive)
        const double focale = 820;
        double distance = recul;
        P Projeter(V p, out double prof)
        {
            var q = p - new V(0, 0, centreZ);
            prof = q.Dot(oeil);
            double k = focale * zoomVue / Math.Max(distance - prof, 1);
            return new P(W / 2 + decalX + q.Dot(droite) * k, H * 0.36 - decalY + q.Dot(haut) * k);   // le dessin (Sk) a son axe vertical vers le haut
        }
        // Soleil au jour et à l'heure de la jauge (cœur : Soleil) ; direction vers le soleil : sud = −y, ouest = −x
        int jour = Soleil.jour21(mois);
        V Direction(double h)
        {
            var (hs, azs) = Soleil.position(latitude, jour, h);
            double hr = hs * Math.PI / 180, ar = azs * Math.PI / 180;
            return new V(-Math.Cos(hr) * Math.Sin(ar), -Math.Cos(hr) * Math.Cos(ar), Math.Sin(hr));
        }
        var soleil = Direction(heure);
        bool jourLe = soleil.z > 0;
        // La nuit, un éclairage doux venu du haut (pas d'ombre propre)
        var lumiere = jourLe ? soleil : new V(0, 0, 1);
        var centreScene = new V(0, 0, centreZ);
        bool VueDeFace(Face f)
        {
            var n = (f.pts[1] - f.pts[0]).Cross(f.pts[2] - f.pts[0]);
            var c = new V(f.pts.Average(p => p.x), f.pts.Average(p => p.y), f.pts.Average(p => p.z));
            if (n.Dot(c - centreScene) < 0) n *= -1;          // normale vers l'extérieur de la maison
            return n.Dot(oeil) > 0;
        }
        var ordre = new List<Face>();
        var surSupport = faces.Where(f => f.support >= 0).ToList();
        foreach (var (f, k) in faces.Select((f, k) => (f, k)).Where(x => x.f.support < 0).OrderBy(x => x.k == 0 ? -1 : x.f.sol ? 0 : x.f.toiture ? 2 : 1).ThenBy(x => x.f.pts.Average(p => p.Dot(oeil))))
        {
            ordre.Add(f);
            if (VueDeFace(f)) ordre.AddRange(surSupport.Where(x => x.support == k));
        }
        // Ombre portée du bâtiment au sol : sommets des murs et des toits projetés selon les rayons du soleil, puis leur enveloppe
        bool ombreFaite = false;
        void Ombre()
        {
            ombreFaite = true;
            if (!jourLe || soleil.z < 0.03) return;
            var pts = faces.Where((f, k) => k > 0 && !f.sol && f.support < 0).SelectMany(f => f.pts)
                           .Select(p => p.z > 0.01 ? p - soleil * (p.z / soleil.z) : p).Select(p => (p.x, p.y)).ToList();
            var env = Enveloppe(pts);
            if (env.Count >= 3)
                sk.path(env.Select(q => Projeter(new V(q.x, q.y, 0.01), out _)), null, close: true, fill: Color.FromArgb((byte)Math.Clamp((int)(120 * soleil.z + 50), 50, 120), 10, 20, 40), w: 0);
        }
        foreach (var f in ordre)
        {
            if (!ombreFaite && f != faces[0] && !f.sol) Ombre();
            var n = (f.pts[1] - f.pts[0]).Cross(f.pts[2] - f.pts[0]).Unit();
            if (n.Dot(oeil) < 0) n *= -1;   // faces vues des deux côtés : on éclaire la face tournée vers l'observateur
            double lum = f.ombree ? (jourLe ? 0.5 + 0.5 * Math.Max(0, n.Dot(lumiere)) : 0.45) : 1;
            var c = Color.FromArgb(255, (byte)(f.couleur.R * lum), (byte)(f.couleur.G * lum), (byte)(f.couleur.B * lum));
            // Panneaux : reflet bleu clair quand le soleil les frappe de face
            if (jourLe && f.couleur.R == 32 && f.couleur.G == 52 && f.couleur.B == 110)
            {
                double reflet = Math.Pow(Math.Max(0, n.Dot(soleil)), 3) * 0.55;
                c = Color.FromArgb(255, (byte)(c.R + (150 - c.R) * reflet), (byte)(c.G + (185 - c.G) * reflet), (byte)(c.B + (240 - c.B) * reflet));
            }
            var ecran = f.pts.Select(p => Projeter(p, out _)).ToArray();
            if (f.photo && photoSol != null)
            {
                // Photo aérienne : en éventail depuis le premier sommet si la face est convexe (sol, pans simples),
                // sinon une seule pose affine sur trois sommets éloignés
                sk.path(ecran, null, close: true, fill: c, w: 0);   // fond de couleur, visible tant que la photo charge
                var plan = f.pts.Select(p => (p.x, p.y)).ToArray();
                if (Convexe(plan))
                    for (int i = 1; i + 1 < plan.Length; i++)
                        Triangle(sk.canvas, H, photoSol, photoDemi, [ecran[0], ecran[i], ecran[i + 1]], [plan[0], plan[i], plan[i + 1]]);
                else
                {
                    int i1 = plan.Length / 3, i2 = 2 * plan.Length / 3;
                    var pts = new PointCollection();
                    foreach (var q in plan) { var (px, py) = AdresseSolaire.versPhoto(q.x, q.y, photoDemi, PixelsPhoto); pts.Add(new(px, py)); }
                    Triangle(sk.canvas, H, photoSol, photoDemi, [ecran[0], ecran[i1], ecran[i2]], [plan[0], plan[i1], plan[i2]]);
                    // On remplace le triangle par la face entière (même pose affine)
                    if (sk.canvas.Children[^1] is Polygon tri) { pts.Add(pts[0]); pts.Add(new(0, 0)); pts.Add(pts[0]); pts.Add(new(PixelsPhoto, PixelsPhoto)); pts.Add(pts[0]); tri.Points = pts; }
                }
                if (f.trait != null) sk.path(ecran, f.trait, close: true, w: f.epaisseur);
            }
            else sk.path(ecran, f.trait ?? Color.FromArgb(255, 60, 60, 60), close: true, fill: c, w: f.epaisseur);
        }
        // Rose des vents au sol et soleil au sud
        double e = rayon / 7.5;   // échelle des repères selon la taille de la scène
        var centre = new V(rayon * 0.73 + 3.5 * e, -rayon * 0.53 - 4 * e, 0);
        foreach (var (lettre, d) in new[] { ("N", new V(0, 1.6, 0)), ("S", new V(0, -1.6, 0)), ("E", new V(1.6, 0, 0)), ("O", new V(-1.6, 0, 0)) })
        {
            var p = Projeter(centre + d * e, out _);
            sk.text(lettre, p, lettre == "S" ? 11 : 9, lettre == "S" ? Sk.red : Sk.ink, bold: lettre == "S", h: HA.center, v: VA.middle);
        }
        sk.line(Projeter(centre + new V(0, -1.2, 0) * e, out _), Projeter(centre + new V(0, 1.2, 0) * e, out _), Sk.soft, 0.8);
        sk.line(Projeter(centre + new V(-1.2, 0, 0) * e, out _), Projeter(centre + new V(1.2, 0, 0) * e, out _), Sk.soft, 0.8);
        // Épingle rouge sur le point exact de l'adresse
        if (batiment != null)
        {
            var pied = Projeter(adressePos, out _); var tete = Projeter(adressePos + new V(0, 0, 2.2 * e), out _);
            sk.line(pied, tete, Color.FromArgb(255, 90, 20, 20), 1.4);
            sk.circle(tete, 4.5, Color.FromArgb(255, 214, 40, 40), Color.FromArgb(255, 255, 255, 255), 1);
        }
        // Course du soleil : arc pointillé du lever au coucher, heures marquées, soleil à l'heure de la jauge
        double rs = 9.5 * e;   // rayon de la course du soleil autour de la maison : assez petit pour rester dans le cadre
        var (lever, coucher) = Soleil.leverCoucher(latitude, jour);
        var arc = new List<P>();
        for (double t = lever; t <= coucher + 1e-6; t += 0.25) arc.Add(Projeter(Direction(Math.Min(t, coucher)) * rs, out _));
        if (arc.Count > 1) sk.path(arc, Color.FromArgb(255, 240, 150, 20), w: 1.4, dash: [5, 4]);
        for (int t = (int)Math.Ceiling(lever); t <= coucher; t++)
        {
            if (t % 2 != 0) continue;
            var pt = Projeter(Direction(t) * rs, out _);
            sk.circle(pt, 2.2, Color.FromArgb(255, 240, 150, 20), null, 0);
            sk.text($"{t} h", new P(pt.x, pt.y + 9), 9, Color.FromArgb(255, 150, 80, 0), h: HA.center, v: VA.middle);
        }
        if (jourLe)
        {
            var sp = Projeter(soleil * rs, out _);
            // Flux : le soleil est très loin, ses rayons arrivent parallèles (direction `soleil`). On trace des faisceaux qui
            // descendent du ciel vers les panneaux (ou le toit), de plus en plus lumineux jusqu'à l'impact, plus intenses
            // quand ils frappent le panneau de face (cosinus de l'angle d'incidence)
            var bleu = Color.FromArgb(255, 32, 52, 110);
            var impacts = new List<(V p, double cos)>();
            foreach (var pf in faces.Where(f => f.couleur == bleu || (f.toiture && !faces.Any(x => x.couleur == bleu))))
            {
                var nf = (pf.pts[1] - pf.pts[0]).Cross(pf.pts[2] - pf.pts[0]).Unit();
                if (nf.z < 0) nf *= -1;
                double cosI = nf.Dot(soleil);
                if (cosI <= 0.02) continue;   // face à contre-jour : pas de rayon direct
                var centreF = new V(pf.pts.Average(p => p.x), pf.pts.Average(p => p.y), pf.pts.Average(p => p.z));
                impacts.Add((centreF, cosI));
            }
            int saut = Math.Max(1, impacts.Count / 16);
            double longueurRayon = rs * 1.1;
            for (int i = 0; i < impacts.Count; i += saut)
            {
                var (cible, cosI) = impacts[i];
                // Quatre tronçons du ciel vers l'impact : transparents en haut, dorés en bas
                for (int t = 0; t < 4; t++)
                {
                    var p0 = cible + soleil * (longueurRayon * (1 - t / 4.0)); var p1 = cible + soleil * (longueurRayon * (1 - (t + 1) / 4.0));
                    byte alpha = (byte)(40 + 50 * t * (0.4 + 0.6 * cosI));
                    sk.line(Projeter(p0, out _), Projeter(p1, out _), Color.FromArgb(alpha, 255, 214, 110), 0.9 + 0.5 * t);
                }
                // Lueur à l'impact, plus forte si le rayon arrive de face
                var pi = Projeter(cible, out _);
                sk.circle(pi, 1.5 + 3 * cosI, Color.FromArgb((byte)(60 + 110 * cosI), 255, 236, 160), null, 0);
            }
            // Soleil avec son halo
            foreach (var (rh, ah) in new[] { (34.0, 30), (24.0, 50), (17.0, 80) }) sk.circle(sp, rh, Color.FromArgb((byte)ah, 255, 220, 90), null, 0);
            sk.circle(sp, 12, Color.FromArgb(255, 255, 226, 90), Color.FromArgb(255, 245, 170, 30), 1.4);
        }
        // Flux d'ensoleillement sur les panneaux à cette heure (ciel clair)
        double azPan = batiment != null && forme.StartsWith("toit à deux") ? AdresseSolaire.azimutPanExpose(Faitage(batiment))
                     : orientation switch { "seso" => -45, "eo" => -90, _ => 0 };
        var (hNow, azNow) = Soleil.position(latitude, jour, heure);
        double g = Soleil.eclairement(hNow, azNow, pente, azPan);
        // Pans équipables : [0] le mieux exposé, [1] l'autre (azimut + 180°) ; cases à cocher sous la vue (toit à deux pans seulement)
        bool deuxPans = !parking && (batiment == null || forme.StartsWith("toit à deux"));
        var azPans = new[] { azPan, Normaliser(azPan + 180) };
        choixPans.Visibility = deuxPans ? Visibility.Visible : Visibility.Collapsed;
        for (int i = 0; i < 2; i++)
        {
            casesPans[i].Content = $"Panneaux sur le pan {NomAzimut(azPans[i])} ({(Math.Abs(azPans[i]) < 0.5 ? "plein sud" : $"{Fmt.n(Math.Abs(azPans[i]), 0)}° {(azPans[i] < 0 ? "est" : "ouest")} depuis le sud")})";
            if (casesPans[i].IsChecked != pansChoisis[i]) { majCases = true; casesPans[i].IsChecked = pansChoisis[i]; majCases = false; }
        }
        string parPan = deuxPans && pansChoisis[0] && pansChoisis[1]
            ? $"pan {NomAzimut(azPans[0])} {Fmt.n(Soleil.eclairement(hNow, azNow, pente, azPans[0]), 0)} W/m², pan {NomAzimut(azPans[1])} {Fmt.n(Soleil.eclairement(hNow, azNow, pente, azPans[1]), 0)} W/m²"
            : $"{Fmt.n(Soleil.eclairement(hNow, azNow, pente, deuxPans && !pansChoisis[0] ? azPans[1] : azPan), 0)} W/m²";
        string ouSoleil = Math.Abs(azNow) < 2 ? "plein sud" : $"{Fmt.n(Math.Abs(azNow), 0)}° vers l'{(azNow < 0 ? "est" : "ouest")} depuis le sud";
        flux.Text = $"21 {nomsMois[mois - 1]}, {Soleil.heureTexte(heure)} (heure solaire) — lever {Soleil.heureTexte(lever)}, coucher {Soleil.heureTexte(coucher)}. "
                  + (jourLe ? $"Soleil à {Fmt.n(hNow, 0)}° de hauteur, {ouSoleil}. Éclairement par ciel clair sur les panneaux : {parPan}."
                            : "Nuit : le soleil est sous l'horizon, les panneaux ne produisent pas.");
        // Les triangles de photo débordent de leur cadre avant transformation : on coupe au cadre du dessin
        sk.canvas.Clip = new RectangleGeometry { Rect = new global::Windows.Foundation.Rect(0, 0, W, H) };
        // En plein écran, le dessin va dans la fenêtre plein écran (un élément n'a qu'un parent)
        if (hotePleinEcran != null) { dessin.Content = null; hotePleinEcran.Content = sk.canvas; if (fluxPE != null) fluxPE.Text = flux.Text; if (animPE != null) animPE.Content = animer.Content; }
        else dessin.Content = sk.canvas;
        // Compteur dans l'image : panneaux posés / panneaux du calcul (rouge si le toit est plein)
        bool plein = panneaux > capacite;
        PoseSurToit = $"{poses} panneau(x) posé(s) sur {panneaux} demandé(s), place pour {capacite} au maximum" + (plein ? " (toit plein)" : "");
        sk.text($"{poses} / {panneaux} panneaux", new P(12, H - 14), 13, plein ? Color.FromArgb(255, 200, 30, 30) : Color.FromArgb(255, 20, 90, 40), bold: true, v: VA.middle,
                bg: Color.FromArgb(225, 255, 255, 255));
        alerte.Foreground = new SolidColorBrush(plein ? Color.FromArgb(255, 210, 40, 40) : Color.FromArgb(255, 40, 150, 70));
        alerte.Text = plein
            ? $"Toit plein : le calcul demande {panneaux} panneaux, seuls {capacite} tiennent sur le toit. Les {panneaux - capacite} autres ne sont pas posés : réduis la puissance visée."
            : $"{panneaux} panneau(x) du calcul posé(s) {(parking ? "sur l'ombrière" : "sur le toit")} ; place restante pour {capacite - panneaux} panneau(x) de plus ({capacite} au maximum).";
        boutonLimiter.Content = $"Limiter le calcul à {capacite} panneaux (ce qui tient sur le toit)";
        boutonLimiter.Visibility = plein && capacite > 0 && LimiterPanneaux != null ? Visibility.Visible : Visibility.Collapsed;

        string nomOrient = orientation switch { "seso" => "sud-est / sud-ouest", "eo" => "est / ouest", _ => "sud" };
        boutonInverser.Visibility = batiment != null && forme.StartsWith("toit à deux") ? Visibility.Visible : Visibility.Collapsed;
        boutonOrientation.Visibility = Visibility.Collapsed;
        if (batiment != null)
        {
            double az = AdresseSolaire.azimutPanExpose(Faitage(batiment));
            string proche = AdresseSolaire.orientationProche(az);
            string nomProche = proche switch { "seso" => "sud-est / sud-ouest", "eo" => "est / ouest", _ => "sud" };
            string sens = Math.Abs(az) < 0.5 ? "plein sud" : $"{Fmt.n(Math.Abs(az), 0)}° vers l'{(az < 0 ? "est" : "ouest")} depuis le sud";
            boutonOrientation.Visibility = proche != orientation && OrientationDuToit != null ? Visibility.Visible : Visibility.Collapsed;
            info.Text = $"{adresse?.libelle}. "
                      + (batiment.usage.StartsWith("Dessiné") ? "Bâtiment dessiné sur la photo : " : "Bâtiment réel : ") + $"{Fmt.n(batiment.surface, 0)} m² au sol, {Fmt.n(batiment.hauteur, 1)} m de haut, {forme}. "
                      + (forme.StartsWith("toit à deux") ? $"Pan le mieux exposé tourné {sens} (orientation du calcul la plus proche : {nomProche}). " : "")
                      + $"{poses} panneau(x) dessiné(s) sur {panneaux}" + (poses < panneaux ? " : ils ne tiennent pas tous sur ce toit." : ".")
                      + " Forme au sol réelle ; pente du toit = inclinaison saisie (la vraie pente n'est pas connue). Ombre portée : celle du bâtiment seul (les voisins ne sont pas en relief).";
            return;
        }
        if (parking)
        {
            string lieuP = lieu.Length > 0 ? $"{lieu} (latitude {Fmt.n(latitude, 1)}°). " : "Aucun département choisi : soleil d'une latitude moyenne de France. ";
            info.Text = lieuP + $"{(files > 1 ? $"{files} ombrières de {places} places" : $"Ombrière de {places} places")} ({Fmt.n(places * AcierBoisModules.OmbrierePV.LargeurPlace, 1)} m), poteaux de {Fmt.n(hpP, 1)} m, console de {Fmt.n(lcP, 2)} m, panneaux inclinés à {Fmt.n(pente, 0)}° vers le {nomOrient}. {poses} panneau(x) dessiné(s) sur {panneaux}."
                      + " Illustration seulement : places de 2,5 × 5 m, ombre portée de l'ombrière.";
            return;
        }
        string ou = lieu.Length > 0 ? $"{lieu} (latitude {Fmt.n(latitude, 1)}°). " : "Aucun département choisi : soleil d'une latitude moyenne de France. ";
        info.Text = ou + $"Toit incliné à {Fmt.n(pente, 0)}°, pan exposé au {nomOrient}. {poses} panneau(x) dessiné(s) sur {panneaux}"
                  + (poses < panneaux ? " : ils ne tiennent pas tous sur ce toit de démonstration." : ".")
                  + (inclinaison > 60 ? " Inclinaison limitée à 60° pour le dessin du toit." : "")
                  + " Illustration seulement : maison de 11 × 8 m, ombre portée de la maison seule.";
    }

    /// Les faces de la scène : sol, murs, toit à deux pans, panneaux sur le pan exposé.
    List<Face> Scene(out int poses, out double pente)
    {
        pente = Math.Clamp(inclinaison, 0, 60);
        double t = Math.Tan(pente * Math.PI / 180), demi = Profondeur / 2, faitage = Murs + demi * t;
        // Le pan exposé regarde vers -y (le sud), puis toute la maison tourne selon l'orientation choisie
        double rot = orientation switch { "seso" => 45, "eo" => 90, _ => 0 } * Math.PI / 180;
        V R(double x, double y, double z) => new(x * Math.Cos(rot) - y * Math.Sin(rot), x * Math.Sin(rot) + y * Math.Cos(rot), z);
        double L = Longueur / 2;
        var faces = new List<Face>
        {
            new([new V(-11, -11, -0.01), new V(11, -11, -0.01), new V(11, 11, -0.01), new V(-11, 11, -0.01)], Color.FromArgb(255, 150, 190, 120), false, Color.FromArgb(255, 150, 190, 120)),
        };
        Color mur = Color.FromArgb(255, 238, 228, 210), toit = Color.FromArgb(255, 176, 92, 70);
        faces.Add(new([R(-L, -demi, 0), R(L, -demi, 0), R(L, -demi, Murs), R(-L, -demi, Murs)], mur));
        faces.Add(new([R(-L, demi, 0), R(L, demi, 0), R(L, demi, Murs), R(-L, demi, Murs)], mur));
        faces.Add(new([R(-L, -demi, 0), R(-L, demi, 0), R(-L, demi, Murs), R(-L, 0, faitage), R(-L, -demi, Murs)], mur));
        faces.Add(new([R(L, -demi, 0), R(L, demi, 0), R(L, demi, Murs), R(L, 0, faitage), R(L, -demi, Murs)], mur));
        int panExpose = faces.Count, facade = 1;
        faces.Add(new([R(-L, -demi, Murs), R(L, -demi, Murs), R(L, 0, faitage), R(-L, 0, faitage)], toit));   // pan exposé
        faces.Add(new([R(-L, demi, Murs), R(L, demi, Murs), R(L, 0, faitage), R(-L, 0, faitage)], toit));
        // Porte et fenêtre sur la façade exposée, pour lire l'échelle
        faces.Add(new([R(-3.2, -demi - 0.02, 0), R(-2.2, -demi - 0.02, 0), R(-2.2, -demi - 0.02, 2.1), R(-3.2, -demi - 0.02, 2.1)], Color.FromArgb(255, 120, 84, 60), support: facade));
        faces.Add(new([R(0.5, -demi - 0.02, 1), R(2.0, -demi - 0.02, 1), R(2.0, -demi - 0.02, 2.2), R(0.5, -demi - 0.02, 2.2)], Color.FromArgb(255, 170, 205, 230), support: facade));

        // Panneaux en portrait : largeur 1,13 m, longueur selon la surface saisie ; rangées du bas du pan vers le faîtage.
        // Pans cochés (pansChoisis) : d'abord le pan exposé, puis l'autre pan s'il est coché
        double l = 1.13, h = surfacePanneau / l, marge = 0.4, jeu = 0.03;
        double rampant = demi / Math.Cos(pente * Math.PI / 180), cp = Math.Cos(pente * Math.PI / 180), sp = Math.Sin(pente * Math.PI / 180);
        int colonnes = Math.Max(0, (int)((Longueur - 2 * marge + jeu) / (l + jeu))), rangees = Math.Max(0, (int)((rampant - 2 * marge + jeu) / (h + jeu)));
        var cotes = new[] { 1, -1 }.Where((_, i) => pansChoisis[i]).ToList();
        capacite = colonnes * rangees * cotes.Count;
        poses = Math.Min(panneaux, capacite);
        int restants = poses;
        foreach (int s in cotes)
        {
            int ici = Math.Min(restants, colonnes * rangees);
            restants -= ici;
            // Repère sur le pan : u le long du faîtage, v vers le faîtage, légèrement au-dessus des tuiles
            var u = new V(1, 0, 0); var v = new V(0, s * cp, sp); var nrm = new V(0, -s * sp, cp);
            var origine = new V(-L, -s * demi, Murs) + nrm * 0.08;
            int support = s == 1 ? panExpose : panExpose + 1;
            for (int k = 0; k < ici; k++)
            {
                int r = k / Math.Max(1, colonnes), c = k % Math.Max(1, colonnes);
                int dansRangee = Math.Min(colonnes, ici - r * colonnes);
                double debut = (Longueur - dansRangee * (l + jeu) + jeu) / 2;   // rangée centrée
                var p0 = origine + u * (debut + c * (l + jeu)) + v * (marge + r * (h + jeu));
                V Tourne(V p) => R(p.x, p.y, p.z);
                faces.Add(new([Tourne(p0), Tourne(p0 + u * l), Tourne(p0 + u * l + v * h), Tourne(p0 + v * h)], Color.FromArgb(255, 32, 52, 110), true, Color.FromArgb(255, 200, 210, 225), 0.8, support: support));
            }
        }
        return faces;
    }

    /// Point de l'adresse dans la scène du bâtiment réel (le bâtiment est centré sur l'origine).
    V adressePos;

    /// Scène du bâtiment réel : murs sur l'emprise au sol de la BD TOPO, hauteur réelle, puis
    /// - bâtiment bas : toit à deux pans, faîtage le long des grands murs, pente = inclinaison saisie, panneaux sur le pan le plus au sud ;
    /// - bâtiment haut ou grand : toit-terrasse, panneaux en rangées inclinées tournées selon l'orientation saisie.
    List<Face> SceneBatiment(Batiment b, out int poses, out double pente, out string forme)
    {
        // Centre de l'emprise à l'origine
        porteFaite = false;
        double cx = b.emprise.Average(p => p.x), cy = b.emprise.Average(p => p.y);
        var plan = b.emprise.Select(p => (x: p.x - cx, y: p.y - cy)).ToList();
        adressePos = new V(-cx, -cy, 0);
        rayon = Math.Max(7.5, plan.Max(p => Math.Sqrt(p.x * p.x + p.y * p.y)));
        double murs = Math.Max(2.5, b.hauteur);
        pente = Math.Clamp(inclinaison, 0, 60);
        double t = Math.Tan(pente * Math.PI / 180);
        Color mur = Color.FromArgb(255, 238, 228, 210), toit = Color.FromArgb(255, 176, 92, 70), terrasse = Color.FromArgb(255, 170, 170, 165);
        Color bleu = Color.FromArgb(255, 32, 52, 110), cadre = Color.FromArgb(255, 200, 210, 225);
        double sol = rayon * 1.5;
        // Photo aérienne centrée sur le centre du bâtiment, couvrant le sol de la scène
        if (adresse == null) { photoSol = null; photoCle = ""; }
        if (adresse != null)   // photo aérienne du pays (source nationale ou mosaïque européenne Copernicus)
        {
            double kx = 111_320 * Math.Cos(adresse.lat * Math.PI / 180), ky = 110_574;
            ChargerPhoto(adresse.pays, adresse.lon + cx / kx, adresse.lat + cy / ky, sol);
        }
        var faces = new List<Face>
        {
            new([new V(-sol, -sol, -0.01), new V(sol, -sol, -0.01), new V(sol, sol, -0.01), new V(-sol, sol, -0.01)], Color.FromArgb(255, 150, 190, 120), false, Color.FromArgb(255, 150, 190, 120)),
        };
        // Sol en 8 × 8 carreaux : la photo y est posée carreau par carreau, ce qui suit bien la perspective
        const int carreaux = 8;
        for (int i = 0; i < carreaux; i++)
            for (int j = 0; j < carreaux; j++)
            {
                double x0 = -sol + 2 * sol * i / carreaux, x1 = -sol + 2 * sol * (i + 1) / carreaux, y0 = -sol + 2 * sol * j / carreaux, y1 = -sol + 2 * sol * (j + 1) / carreaux;
                faces.Add(new([new V(x0, y0, -0.005), new V(x1, y0, -0.005), new V(x1, y1, -0.005), new V(x0, y1, -0.005)], Color.FromArgb(255, 150, 190, 120), false, null, 0, photo: true, sol: true));
            }
        double l = 1.13, h = surfacePanneau / l, marge = 0.4, jeu = 0.03;
        bool Libre(double x, double y) => AdresseSolaire.Contient(plan, x, y) && DistanceBord(plan, x, y) >= marge;
        poses = 0;

        if (AdresseSolaire.toitDeuxPans(b))
        {
            forme = "toit à deux pans";
            double ang = Faitage(b) * Math.PI / 180;
            var u = (x: Math.Cos(ang), y: Math.Sin(ang)); var n = (x: -Math.Sin(ang), y: Math.Cos(ang));
            double S((double x, double y) p) => p.x * n.x + p.y * n.y;
            double A((double x, double y) p) => p.x * u.x + p.y * u.y;
            double smin = plan.Min(S), smax = plan.Max(S), sr = (smin + smax) / 2, D = (smax - smin) / 2;
            double Z((double x, double y) p) => murs + t * Math.Max(0, D - Math.Abs(S(p) - sr));
            // Points du contour, avec ceux où il croise la ligne de faîtage (les murs pignons montent jusqu'au faîtage)
            var pts = new List<(double x, double y)>();
            for (int i = 0; i < plan.Count; i++)
            {
                var a = plan[i]; var c = plan[(i + 1) % plan.Count];
                pts.Add(a);
                double da = S(a) - sr, dc = S(c) - sr;
                if (da * dc < 0) { double k = da / (da - dc); pts.Add((a.x + k * (c.x - a.x), a.y + k * (c.y - a.y))); }
            }
            for (int i = 0; i < pts.Count; i++)
            {
                var a = pts[i]; var c = pts[(i + 1) % pts.Count];
                faces.Add(new([new V(a.x, a.y, 0), new V(c.x, c.y, 0), new V(c.x, c.y, Z(c)), new V(a.x, a.y, Z(a))], mur));
                Facade(faces, a, c, murs, b.etages);
            }
            // Le pan exposé est du côté où la normale horizontale regarde le plus vers le sud (y négatif)
            int sens = n.y < 0 ? 1 : -1;
            if (Math.Abs(n.y) < 1e-6) sens = n.x < 0 ? 1 : -1;   // faîtage nord-sud : pan est
            // Les deux pans : [0] le mieux exposé, [1] l'autre ; on retient l'indice de chaque face
            var indicePan = new[] { -1, -1 };
            foreach (var (cote, i) in new[] { (sens, 0), (-sens, 1) })
            {
                var pan = pts.Where(p => cote * (S(p) - sr) >= -1e-6).Select(p => new V(p.x, p.y, Z(p))).ToArray();
                if (pan.Length < 3) continue;
                indicePan[i] = faces.Count;
                faces.Add(new(pan, toit, toiture: true));   // toit en tuiles (couleur), sans la photo aérienne
            }
            // Panneaux : rangées depuis le bas du pan vers le faîtage, le long du faîtage ; on garde ceux entièrement sur le pan.
            // Pans cochés (pansChoisis) : d'abord le pan exposé, puis l'autre
            double cosp = Math.Cos(pente * Math.PI / 180), sinPan = Math.Sin(pente * Math.PI / 180);
            double amin = plan.Min(A), amax = plan.Max(A);
            var places = new List<(V[] coins, int support)>();
            double rampant = D / Math.Max(cosp, 0.05);
            foreach (var (cote, i) in new[] { (sens, 0), (-sens, 1) })
            {
                if (!pansChoisis[i] || indicePan[i] < 0) continue;
                (double x, double y) Plan(double a, double montee) { double s = sr + cote * (D - montee * cosp); return (a * u.x + s * n.x, a * u.y + s * n.y); }
                V Sur(double a, double montee) { var p = Plan(a, montee); return new V(p.x, p.y, murs + montee * sinPan + 0.08); }
                for (double m = marge; m + h <= rampant - marge + 1e-6; m += h + jeu)
                    for (double a = amin + marge; a + l <= amax - marge + 1e-6; a += l + jeu)
                        if (new[] { Plan(a, m), Plan(a + l, m), Plan(a + l, m + h), Plan(a, m + h) }.All(p => Libre(p.x, p.y)))
                            places.Add(([Sur(a, m), Sur(a + l, m), Sur(a + l, m + h), Sur(a, m + h)], indicePan[i]));
            }
            capacite = places.Count;
            poses = Math.Min(panneaux, capacite);
            foreach (var (coins, support) in places.Take(poses))
                faces.Add(new(coins, bleu, true, cadre, 0.8, support: support));
            centreZ = (murs + t * D) / 2;
        }
        else
        {
            forme = "toit-terrasse";
            for (int i = 0; i < plan.Count; i++)
            {
                var a = plan[i]; var c = plan[(i + 1) % plan.Count];
                faces.Add(new([new V(a.x, a.y, 0), new V(c.x, c.y, 0), new V(c.x, c.y, murs), new V(a.x, a.y, murs)], mur));
                Facade(faces, a, c, murs, b.etages);
            }
            int dessus = faces.Count;
            faces.Add(new(plan.Select(p => new V(p.x, p.y, murs)).ToArray(), terrasse, toiture: true));   // toit-terrasse en couleur, sans la photo aérienne
            // Rangées tournées vers l'orientation saisie, espacées pour ne pas se faire d'ombre (≈ 2 × la hauteur du panneau relevé)
            double rot = orientation switch { "seso" => 45, "eo" => 90, _ => 0 } * Math.PI / 180;
            (double x, double y) R(double x, double y) => (x * Math.Cos(rot) - y * Math.Sin(rot), x * Math.Sin(rot) + y * Math.Cos(rot));
            double sinp = Math.Sin(pente * Math.PI / 180), cosp = Math.Cos(pente * Math.PI / 180);
            double pas = h * cosp + 2 * h * sinp + 0.3;
            var places = new List<(double x, double y)>();
            for (double y = -rayon; y <= rayon; y += pas)
                for (double x = -rayon; x <= rayon; x += l + jeu)
                    if (new[] { R(x, y), R(x + l, y), R(x + l, y + h * cosp), R(x, y + h * cosp) }.All(p => Libre(p.x, p.y))) places.Add((x, y));
            capacite = places.Count;
            poses = Math.Min(panneaux, capacite);
            V P3(double x, double y, double z) { var p = R(x, y); return new V(p.x, p.y, z); }
            foreach (var (x, y) in places.Take(poses))
                faces.Add(new([P3(x, y, murs + 0.15), P3(x + l, y, murs + 0.15), P3(x + l, y + h * cosp, murs + 0.15 + h * sinp), P3(x, y + h * cosp, murs + 0.15 + h * sinp)],
                              bleu, true, cadre, 0.8, support: dessus));
            centreZ = murs / 2;
        }
        recul = 34 * rayon / 7.5 + Math.Max(0, centreZ - 2.5) * 1.5;
        return faces;
    }

    /// Façade d'un mur du bâtiment réel (a → c, contour dans le sens trigonométrique) : fenêtres à chaque niveau,
    /// espacées d'environ 3 m, et une porte au rez-de-chaussée du mur le plus long tourné vers la rue (le plus au sud).
    /// Les photos aériennes ne montrent pas les murs : c'est une façade type, posée à l'échelle réelle du bâtiment.
    void Facade(List<Face> faces, (double x, double y) a, (double x, double y) c, double hauteur, int etages)
    {
        int support = faces.Count - 1;
        double dx = c.x - a.x, dy = c.y - a.y, longueur = Math.Sqrt(dx * dx + dy * dy);
        if (longueur < 2.2) return;
        var u = new V(dx / longueur, dy / longueur, 0);
        var dehors = new V(u.y, -u.x, 0) * 0.04;   // contour trigonométrique : l'extérieur est à droite du sens de parcours
        int niveaux = etages > 0 ? etages : Math.Max(1, (int)Math.Round(hauteur / 2.8));
        double hn = hauteur / niveaux;
        int nb = Math.Max(1, (int)((longueur - 1.2) / 3.0));
        double pas = longueur / nb;
        var verre = Color.FromArgb(255, 96, 128, 150); var cadre = Color.FromArgb(255, 245, 245, 240);
        V Point(double s, double z) => new V(a.x, a.y, 0) + u * s + new V(0, 0, z) + dehors;
        for (int j = 0; j < niveaux; j++)
        {
            double z0 = j * hn + Math.Min(0.9, hn * 0.32), hf = Math.Min(1.35, hn * 0.48);
            if (z0 + hf > hauteur - 0.2) continue;
            for (int i = 0; i < nb; i++)
            {
                double s = (i + 0.5) * pas, lf = Math.Min(1.15, pas * 0.45);
                faces.Add(new([Point(s - lf / 2, z0), Point(s + lf / 2, z0), Point(s + lf / 2, z0 + hf), Point(s - lf / 2, z0 + hf)], verre, true, cadre, 1.1, support: support));
            }
        }
        // Porte : sur le mur long dont l'extérieur regarde le plus vers le sud (y négatif)
        if (longueur >= 5 && u.x > 0.7 && !porteFaite)   // u vers l'est : l'extérieur (à droite) regarde vers le sud
        {
            porteFaite = true;
            double s = longueur * 0.3, z = Math.Min(2.15, hn * 0.8);
            faces.Add(new([Point(s - 0.5, 0), Point(s + 0.5, 0), Point(s + 0.5, z), Point(s - 0.5, z)], Color.FromArgb(255, 110, 78, 56), true, Color.FromArgb(255, 70, 50, 36), 0.8, support: support));
        }
    }
    bool porteFaite;

    /// Enveloppe convexe de points du plan (chaîne monotone), dans le sens trigonométrique.
    static List<(double x, double y)> Enveloppe(List<(double x, double y)> pts)
    {
        var p = pts.Distinct().OrderBy(q => q.x).ThenBy(q => q.y).ToList();
        if (p.Count < 3) return p;
        static double Croix((double x, double y) o, (double x, double y) a, (double x, double y) b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
        var h = new List<(double x, double y)>();
        foreach (var q in p) { while (h.Count >= 2 && Croix(h[^2], h[^1], q) <= 0) h.RemoveAt(h.Count - 1); h.Add(q); }
        int bas = h.Count + 1;
        for (int i = p.Count - 2; i >= 0; i--) { var q = p[i]; while (h.Count >= bas && Croix(h[^2], h[^1], q) <= 0) h.RemoveAt(h.Count - 1); h.Add(q); }
        h.RemoveAt(h.Count - 1);
        return h;
    }

    /// Polygone convexe (tous les virages dans le même sens) ?
    static bool Convexe((double x, double y)[] p)
    {
        int signe = 0;
        for (int i = 0; i < p.Length; i++)
        {
            var a = p[i]; var b = p[(i + 1) % p.Length]; var c = p[(i + 2) % p.Length];
            double z = (b.x - a.x) * (c.y - b.y) - (b.y - a.y) * (c.x - b.x);
            if (Math.Abs(z) < 1e-9) continue;
            int s = Math.Sign(z);
            if (signe == 0) signe = s; else if (s != signe) return false;
        }
        return true;
    }

    static double DistanceBord(List<(double x, double y)> c, double x, double y)
    {
        double d = double.MaxValue;
        for (int i = 0, j = c.Count - 1; i < c.Count; j = i++)
        {
            double dx = c[i].x - c[j].x, dy = c[i].y - c[j].y, l2 = dx * dx + dy * dy;
            double k = l2 > 0 ? Math.Clamp(((x - c[j].x) * dx + (y - c[j].y) * dy) / l2, 0, 1) : 0;
            double ex = c[j].x + k * dx - x, ey = c[j].y + k * dy - y;
            d = Math.Min(d, Math.Sqrt(ex * ex + ey * ey));
        }
        return d;
    }

    /// Contrôle en image (--snapshot) : met la vue dans un angle donné.
    internal void Angle(double degres, double? plongee = null) { if (plongee is double p) tangage = p; rotation.Value = degres; Dessiner(); }
}
