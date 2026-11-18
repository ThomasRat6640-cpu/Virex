// Vue en 3D d'une installation photovoltaïque simple, pour se représenter le projet : une maison, son toit incliné
// comme les panneaux, tournée selon l'orientation choisie, et les panneaux posés sur le pan exposé.
// C'est une illustration, pas un plan : dimensions de maison fixes, panneaux posés en rangées sur le pan.
// Le nombre de panneaux vient du résultat du calcul (cœur) ; ici on ne fait que dessiner.
using CalculLibre.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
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
    sealed record Face(V[] pts, Color couleur, bool ombree = true, Color? trait = null, double epaisseur = 0.6, int support = -1, bool toiture = false);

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
        foreach (var (f, k) in faces.Select((f, k) => (f, k)).Where(x => x.f.support < 0).OrderBy(x => x.k == 0 ? 0 : x.f.toiture ? 2 : 1).ThenBy(x => x.f.pts.Average(p => p.Dot(oeil))))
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
            sk.path(f.pts.Select(p => Projeter(p, out _)), f.trait ?? Color.FromArgb(255, 60, 60, 60), close: true, fill: c, w: f.epaisseur);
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
                      + $"Bâtiment réel : {Fmt.n(batiment.surface, 0)} m² au sol, {Fmt.n(batiment.hauteur, 1)} m de haut, {forme}. "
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
        var faces = new List<Face>
        {
            new([new V(-sol, -sol, -0.01), new V(sol, -sol, -0.01), new V(sol, sol, -0.01), new V(-sol, sol, -0.01)], Color.FromArgb(255, 150, 190, 120), false, Color.FromArgb(255, 150, 190, 120)),
        };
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
                faces.Add(new(pan, toit, toiture: true));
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
            faces.Add(new(plan.Select(p => new V(p.x, p.y, murs)).ToArray(), terrasse, toiture: true));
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
