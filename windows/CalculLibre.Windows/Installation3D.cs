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
    sealed record Face(V[] pts, Color couleur, bool ombree = true, Color? trait = null, double epaisseur = 0.6, int support = -1);

    const double W = 620, H = 380;
    // Maison (m) : longueur le long du faîtage, profondeur, hauteur des murs
    const double Longueur = 11, Profondeur = 8, Murs = 3;

    readonly ContentControl dessin = new();
    readonly TextBlock info = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap };
    readonly Slider rotation = new() { Minimum = -180, Maximum = 180, Value = -35, Width = 260, StepFrequency = 1, Header = "Tourner la vue" };
    double lacet = -35, tangage = 28;
    string orientation = "s";
    /// Lieu de l'installation : département choisi sur la carte (vide = aucun) et sa latitude, qui fixe la hauteur du soleil.
    string lieu = ""; double latitude = 46.5;
    double inclinaison = 30, surfacePanneau = 1.95;
    int panneaux = 8;
    bool glisse; double xDepart, lacetDepart;

    public Installation3D()
    {
        var corps = new StackPanel { Spacing = 8 };
        corps.Children.Add(Ui.Text("Installation en 3D", 14, bold: true));
        corps.Children.Add(Ui.Text("Une maison simple avec les panneaux du calcul, orientée et inclinée comme saisi. Fais glisser l'image ou utilise le curseur pour tourner autour.", 12, color: Ui.Secondaire));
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

    void Dessiner()
    {
        var sk = new Sk(W, H);
        var faces = Scene(out int poses, out double pente);
        // Caméra : lacet autour de la verticale, tangage vers le bas ; perspective légère
        double a = lacet * Math.PI / 180, b = tangage * Math.PI / 180;
        var oeil = new V(Math.Sin(a) * Math.Cos(b), -Math.Cos(a) * Math.Cos(b), Math.Sin(b));   // vers l'observateur
        var droite = new V(Math.Cos(a), Math.Sin(a), 0);
        var haut = oeil.Cross(droite).Unit();   // vertical de l'écran, vers le ciel (composante z positive)
        const double distance = 34, focale = 820;
        P Projeter(V p, out double prof)
        {
            var q = p - new V(0, 0, 2.5);
            prof = q.Dot(oeil);
            double k = focale / (distance - prof);
            return new P(W / 2 + q.Dot(droite) * k, H * 0.42 + q.Dot(haut) * k);   // le dessin (Sk) a son axe vertical vers le haut
        }
        // Soleil plein sud (vers -y) à midi, à sa hauteur des équinoxes à cette latitude : 90° − latitude
        double hauteurSoleil = (90 - latitude) * Math.PI / 180;
        var soleil = new V(0, -Math.Cos(hauteurSoleil), Math.Sin(hauteurSoleil)).Unit();
        var centreScene = new V(0, 0, 2.5);
        bool VueDeFace(Face f)
        {
            var n = (f.pts[1] - f.pts[0]).Cross(f.pts[2] - f.pts[0]);
            var c = new V(f.pts.Average(p => p.x), f.pts.Average(p => p.y), f.pts.Average(p => p.z));
            if (n.Dot(c - centreScene) < 0) n *= -1;          // normale vers l'extérieur de la maison
            return n.Dot(oeil) > 0;
        }
        var ordre = new List<Face>();
        var surSupport = faces.Where(f => f.support >= 0).ToList();
        foreach (var (f, k) in faces.Select((f, k) => (f, k)).Where(x => x.f.support < 0).OrderBy(x => x.f.pts.Average(p => p.Dot(oeil))))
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
        var centre = new V(Longueur / 2 + 3.5, -Profondeur / 2 - 4, 0);
        foreach (var (lettre, d) in new[] { ("N", new V(0, 1.6, 0)), ("S", new V(0, -1.6, 0)), ("E", new V(1.6, 0, 0)), ("O", new V(-1.6, 0, 0)) })
        {
            var p = Projeter(centre + d, out _);
            sk.text(lettre, p, lettre == "S" ? 11 : 9, lettre == "S" ? Sk.red : Sk.ink, bold: lettre == "S", h: HA.center, v: VA.middle);
        }
        sk.line(Projeter(centre + new V(0, -1.2, 0), out _), Projeter(centre + new V(0, 1.2, 0), out _), Sk.soft, 0.8);
        sk.line(Projeter(centre + new V(-1.2, 0, 0), out _), Projeter(centre + new V(1.2, 0, 0), out _), Sk.soft, 0.8);
        var ps = Projeter(soleil * 30, out _);
        if (ps.x > 10 && ps.x < W - 10 && ps.y > 10 && ps.y < H - 10) sk.circle(ps, 11, Color.FromArgb(255, 255, 208, 64), Color.FromArgb(255, 240, 160, 20), 1.2);
        dessin.Content = sk.canvas;

        string nomOrient = orientation switch { "seso" => "sud-est / sud-ouest", "eo" => "est / ouest", _ => "sud" };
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

    /// Contrôle en image (--snapshot) : met la vue dans un angle donné.
    internal void Angle(double degres) => rotation.Value = degres;
}
