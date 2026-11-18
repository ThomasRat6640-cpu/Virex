// Vue en 3D d'une installation photovoltaïque simple, pour se représenter le projet : une maison, son toit incliné
// comme les panneaux, tournée selon l'orientation choisie, et les panneaux posés sur le pan exposé.
// C'est une illustration, pas un plan : dimensions de maison fixes, panneaux posés en rangées sur le pan.
// Le nombre de panneaux vient du résultat du calcul (cœur) ; ici on ne fait que dessiner.
using CalculLibre.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Color = global::Windows.UI.Color;

namespace CalculLibre.Windows;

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
    const int PixelsPhoto = 1024;
    BitmapImage? photoSol; string photoCle = ""; double photoDemi;

    /// Charge (une fois par bâtiment et par cadre) la photo aérienne centrée sur le bâtiment.
    void ChargerPhoto(double lon, double lat, double demi)
    {
        string cle = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{lon:0.0000000},{lat:0.0000000},{demi:0.0}");
        if (cle == photoCle) return;
        photoCle = cle; photoDemi = demi;
        var image = new BitmapImage { DecodePixelWidth = PixelsPhoto };
        image.ImageFailed += (_, _) => { if (photoSol == image) { photoSol = null; Dessiner(); } };
        image.UriSource = new Uri(AdresseSolaire.urlPhoto(lon, lat, demi, PixelsPhoto));
        photoSol = image;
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
    readonly Button boutonOrientation = new() { Content = "Prendre l'orientation de ce toit pour le calcul", Visibility = Visibility.Collapsed };

    public Installation3D()
    {
        var corps = new StackPanel { Spacing = 8 };
        corps.Children.Add(Ui.Text("Installation en 3D", 14, bold: true));
        sousTitre = Ui.Text(TexteMaisonType, 12, color: Ui.Secondaire);
        corps.Children.Add(sousTitre);
        var cadre = new Border { CornerRadius = new CornerRadius(8), Child = dessin, Background = new SolidColorBrush(Color.FromArgb(255, 214, 233, 248)), HorizontalAlignment = HorizontalAlignment.Left };
        cadre.PointerPressed += (_, e) => { glisse = true; xDepart = e.GetCurrentPoint(cadre).Position.X; lacetDepart = lacet; cadre.CapturePointer(e.Pointer); };
        cadre.PointerMoved += (_, e) => { if (!glisse) return; lacet = Normaliser(lacetDepart + (e.GetCurrentPoint(cadre).Position.X - xDepart) * 0.6); rotation.Value = lacet; };
        cadre.PointerReleased += (_, e) => { glisse = false; cadre.ReleasePointerCapture(e.Pointer); };
        rotation.ValueChanged += (_, e) => { lacet = e.NewValue; Dessiner(); };
        corps.Children.Add(new Viewbox { Child = cadre, Stretch = Stretch.Uniform, MaxWidth = W, HorizontalAlignment = HorizontalAlignment.Left });
        var vues = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        vues.Children.Add(rotation);
        foreach (var (nom, angle) in new[] { ("Vue du sud", 0.0), ("Vue de trois quarts", -35.0), ("Vue de côté", -90.0) })
        {
            var b = new Button { Content = nom, VerticalAlignment = VerticalAlignment.Bottom };
            b.Click += (_, _) => rotation.Value = angle;
            vues.Children.Add(b);
        }
        corps.Children.Add(vues);
        corps.Children.Add(info);
        boutonOrientation.Click += (_, _) => { if (batiment != null) OrientationDuToit?.Invoke(AdresseSolaire.orientationProche(AdresseSolaire.azimutPanExpose(AdresseSolaire.directionFaitage(batiment)))); };
        corps.Children.Add(boutonOrientation);
        Content = corps;
        Dessiner();
    }

    static double Normaliser(double a) { while (a > 180) a -= 360; while (a < -180) a += 360; return a; }

    /// Met la vue à jour : orientation du pan (s, seso, eo), inclinaison (°), nombre et surface des panneaux.
    public void Mettre(string orientation, double inclinaison, int panneaux, double surfacePanneau, string lieu = "", double latitude = 46.5)
    {
        this.lieu = lieu; this.latitude = latitude > 0 ? latitude : 46.5;
        this.orientation = orientation; this.inclinaison = inclinaison;
        this.panneaux = Math.Clamp(panneaux, 0, 200); this.surfacePanneau = surfacePanneau > 0.2 ? surfacePanneau : 1.95;
        Dessiner();
    }

    /// Bâtiment réel à l'adresse tapée sous la carte (null, null : retour à la maison type).
    public void MettreBatiment(AdresseTrouvee? adresse, Batiment? batiment)
    {
        this.adresse = adresse; this.batiment = batiment;
        sousTitre.Text = batiment != null ? "Le bâtiment réel à l'adresse tapée sous la carte (épingle rouge), avec les panneaux du calcul. Fais glisser l'image ou utilise le curseur pour tourner autour." : TexteMaisonType;
        Dessiner();
    }

    void Dessiner()
    {
        var sk = new Sk(W, H);
        string forme = ""; int poses; double pente; List<Face> faces;
        if (batiment != null) faces = SceneBatiment(batiment, out poses, out pente, out forme);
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
            double k = focale / (distance - prof);
            return new P(W / 2 + q.Dot(droite) * k, H * 0.42 + q.Dot(haut) * k);   // le dessin (Sk) a son axe vertical vers le haut
        }
        // Soleil plein sud (vers -y) à midi, à sa hauteur des équinoxes à cette latitude : 90° − latitude
        double hauteurSoleil = (90 - latitude) * Math.PI / 180;
        var soleil = new V(0, -Math.Cos(hauteurSoleil), Math.Sin(hauteurSoleil)).Unit();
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
        foreach (var f in ordre)
        {
            var n = (f.pts[1] - f.pts[0]).Cross(f.pts[2] - f.pts[0]).Unit();
            if (n.Dot(oeil) < 0) n *= -1;   // faces vues des deux côtés : on éclaire la face tournée vers l'observateur
            double lum = f.ombree ? 0.55 + 0.45 * Math.Max(0, n.Dot(soleil)) : 1;
            var c = Color.FromArgb(255, (byte)(f.couleur.R * lum), (byte)(f.couleur.G * lum), (byte)(f.couleur.B * lum));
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
        var ps = Projeter(soleil * (30 * e) + new V(0, 0, centreZ - 2.5), out _);
        if (ps.x > 10 && ps.x < W - 10 && ps.y > 10 && ps.y < H - 10) sk.circle(ps, 11, Color.FromArgb(255, 255, 208, 64), Color.FromArgb(255, 240, 160, 20), 1.2);
        // Les triangles de photo débordent de leur cadre avant transformation : on coupe au cadre du dessin
        sk.canvas.Clip = new RectangleGeometry { Rect = new global::Windows.Foundation.Rect(0, 0, W, H) };
        dessin.Content = sk.canvas;

        string nomOrient = orientation switch { "seso" => "sud-est / sud-ouest", "eo" => "est / ouest", _ => "sud" };
        boutonOrientation.Visibility = Visibility.Collapsed;
        if (batiment != null)
        {
            double az = AdresseSolaire.azimutPanExpose(AdresseSolaire.directionFaitage(batiment));
            string proche = AdresseSolaire.orientationProche(az);
            string nomProche = proche switch { "seso" => "sud-est / sud-ouest", "eo" => "est / ouest", _ => "sud" };
            string sens = Math.Abs(az) < 0.5 ? "plein sud" : $"{Fmt.n(Math.Abs(az), 0)}° vers l'{(az < 0 ? "est" : "ouest")} depuis le sud";
            boutonOrientation.Visibility = proche != orientation && OrientationDuToit != null ? Visibility.Visible : Visibility.Collapsed;
            info.Text = $"{adresse?.libelle} : soleil à {Fmt.n(90 - latitude, 0)}° au-dessus de l'horizon à midi aux équinoxes. "
                      + (batiment.usage.StartsWith("Dessiné") ? "Bâtiment dessiné sur la photo : " : "Bâtiment réel : ") + $"{Fmt.n(batiment.surface, 0)} m² au sol, {Fmt.n(batiment.hauteur, 1)} m de haut, {forme}. "
                      + (forme.StartsWith("toit à deux") ? $"Pan le mieux exposé tourné {sens} (orientation du calcul la plus proche : {nomProche}). " : "")
                      + $"{poses} panneau(x) dessiné(s) sur {panneaux}" + (poses < panneaux ? " : ils ne tiennent pas tous sur ce toit." : ".")
                      + " Forme au sol réelle ; pente du toit = inclinaison saisie (la vraie pente n'est pas connue). Ombres des voisins non calculées.";
            return;
        }
        string ou = lieu.Length > 0 ? $"{lieu} : soleil à {Fmt.n(90 - latitude, 0)}° au-dessus de l'horizon à midi aux équinoxes (latitude {Fmt.n(latitude, 1)}°). " : "Aucun département choisi : soleil d'une latitude moyenne de France. ";
        info.Text = ou + $"Toit incliné à {Fmt.n(pente, 0)}°, pan exposé au {nomOrient}. {poses} panneau(x) dessiné(s) sur {panneaux}"
                  + (poses < panneaux ? " : ils ne tiennent pas tous sur ce toit de démonstration." : ".")
                  + (inclinaison > 60 ? " Inclinaison limitée à 60° pour le dessin du toit." : "")
                  + " Illustration seulement : maison de 11 × 8 m, ombres non calculées.";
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

        // Panneaux en portrait : largeur 1,13 m, longueur selon la surface saisie ; rangées du bas du pan vers le faîtage
        double l = 1.13, h = surfacePanneau / l, marge = 0.4, jeu = 0.03;
        double rampant = demi / Math.Cos(pente * Math.PI / 180);
        int colonnes = Math.Max(0, (int)((Longueur - 2 * marge + jeu) / (l + jeu))), rangees = Math.Max(0, (int)((rampant - 2 * marge + jeu) / (h + jeu)));
        poses = Math.Min(panneaux, colonnes * rangees);
        // Repère sur le pan : u le long du faîtage, v vers le faîtage, légèrement au-dessus des tuiles
        var u = new V(1, 0, 0); var v = new V(0, Math.Cos(pente * Math.PI / 180), Math.Sin(pente * Math.PI / 180)); var nrm = new V(0, -v.z, v.y);
        var origine = new V(-L, -demi, Murs) + nrm * 0.08;
        int parRangee = colonnes;
        for (int k = 0; k < poses; k++)
        {
            int r = k / Math.Max(1, parRangee), c = k % Math.Max(1, parRangee);
            int dansRangee = Math.Min(parRangee, poses - r * parRangee);
            double debut = (Longueur - dansRangee * (l + jeu) + jeu) / 2;   // rangée centrée
            var p0 = origine + u * (debut + c * (l + jeu)) + v * (marge + r * (h + jeu));
            V Tourne(V p) => R(p.x, p.y, p.z);
            faces.Add(new([Tourne(p0), Tourne(p0 + u * l), Tourne(p0 + u * l + v * h), Tourne(p0 + v * h)], Color.FromArgb(255, 32, 52, 110), true, Color.FromArgb(255, 200, 210, 225), 0.8, support: panExpose));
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
        if (adresse != null)
        {
            double kx = 111_320 * Math.Cos(adresse.lat * Math.PI / 180), ky = 110_574;
            ChargerPhoto(adresse.lon + cx / kx, adresse.lat + cy / ky, sol);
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
            double ang = AdresseSolaire.directionFaitage(b) * Math.PI / 180;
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
            }
            // Le pan exposé est du côté où la normale horizontale regarde le plus vers le sud (y négatif)
            int sens = n.y < 0 ? 1 : -1;
            if (Math.Abs(n.y) < 1e-6) sens = n.x < 0 ? 1 : -1;   // faîtage nord-sud : pan est
            int panExpose = -1;
            foreach (int cote in new[] { sens, -sens })
            {
                var pan = pts.Where(p => cote * (S(p) - sr) >= -1e-6).Select(p => new V(p.x, p.y, Z(p))).ToArray();
                if (pan.Length < 3) continue;
                if (cote == sens) panExpose = faces.Count;
                faces.Add(new(pan, toit, toiture: true, photo: true));
            }
            // Panneaux : rangées depuis le bas du pan vers le faîtage, le long du faîtage ; on garde ceux entièrement sur le pan
            double cosp = Math.Cos(pente * Math.PI / 180), sinPan = Math.Sin(pente * Math.PI / 180);
            double amin = plan.Min(A), amax = plan.Max(A);
            (double x, double y) Plan(double a, double montee) { double s = sr + sens * (D - montee * cosp); return (a * u.x + s * n.x, a * u.y + s * n.y); }
            V Sur(double a, double montee) { var p = Plan(a, montee); return new V(p.x, p.y, murs + montee * sinPan + 0.08); }
            var places = new List<(double a, double m)>();
            double rampant = D / Math.Max(cosp, 0.05);
            for (double m = marge; m + h <= rampant - marge + 1e-6; m += h + jeu)
            {
                var rangee = new List<(double a, double m)>();
                for (double a = amin + marge; a + l <= amax - marge + 1e-6; a += l + jeu)
                    if (new[] { Plan(a, m), Plan(a + l, m), Plan(a + l, m + h), Plan(a, m + h) }.All(p => Libre(p.x, p.y))) rangee.Add((a, m));
                places.AddRange(rangee);
            }
            poses = Math.Min(panneaux, places.Count);
            if (panExpose >= 0)
                foreach (var (a, m) in places.Take(poses))
                    faces.Add(new([Sur(a, m), Sur(a + l, m), Sur(a + l, m + h), Sur(a, m + h)], bleu, true, cadre, 0.8, support: panExpose));
            centreZ = (murs + t * D) / 2;
        }
        else
        {
            forme = "toit-terrasse";
            for (int i = 0; i < plan.Count; i++)
            {
                var a = plan[i]; var c = plan[(i + 1) % plan.Count];
                faces.Add(new([new V(a.x, a.y, 0), new V(c.x, c.y, 0), new V(c.x, c.y, murs), new V(a.x, a.y, murs)], mur));
            }
            int dessus = faces.Count;
            faces.Add(new(plan.Select(p => new V(p.x, p.y, murs)).ToArray(), terrasse, toiture: true, photo: true));
            // Rangées tournées vers l'orientation saisie, espacées pour ne pas se faire d'ombre (≈ 2 × la hauteur du panneau relevé)
            double rot = orientation switch { "seso" => 45, "eo" => 90, _ => 0 } * Math.PI / 180;
            (double x, double y) R(double x, double y) => (x * Math.Cos(rot) - y * Math.Sin(rot), x * Math.Sin(rot) + y * Math.Cos(rot));
            double sinp = Math.Sin(pente * Math.PI / 180), cosp = Math.Cos(pente * Math.PI / 180);
            double pas = h * cosp + 2 * h * sinp + 0.3;
            var places = new List<(double x, double y)>();
            for (double y = -rayon; y <= rayon; y += pas)
                for (double x = -rayon; x <= rayon; x += l + jeu)
                    if (new[] { R(x, y), R(x + l, y), R(x + l, y + h * cosp), R(x, y + h * cosp) }.All(p => Libre(p.x, p.y))) places.Add((x, y));
            poses = Math.Min(panneaux, places.Count);
            V P3(double x, double y, double z) { var p = R(x, y); return new V(p.x, p.y, z); }
            foreach (var (x, y) in places.Take(poses))
                faces.Add(new([P3(x, y, murs + 0.15), P3(x + l, y, murs + 0.15), P3(x + l, y + h * cosp, murs + 0.15 + h * sinp), P3(x, y + h * cosp, murs + 0.15 + h * sinp)],
                              bleu, true, cadre, 0.8, support: dessus));
            centreZ = murs / 2;
        }
        recul = 34 * rayon / 7.5 + Math.Max(0, centreZ - 2.5) * 1.5;
        return faces;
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
