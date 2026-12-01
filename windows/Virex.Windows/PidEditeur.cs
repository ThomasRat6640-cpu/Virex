// Éditeur de schéma P&ID : déplacer un organe à la souris, en ajouter, en supprimer, les relier, changer repère, puissance,
// rotation, rôle d'un tuyau. Aucun calcul ici : à chaque modification, le cœur replace les repères (Reperes) et PidView
// recalcule le schéma (tronçons, HMT, vérificateur). Annuler remet l'état d'avant (30 niveaux).
using Virex.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Color = global::Windows.UI.Color;

namespace Virex.Windows;

sealed class PidEditeur : StackPanel
{
    enum Mode { Deplacer, Relier }

    readonly Schema s;
    readonly Action surChange;
    readonly Border surface = new() { Background = new SolidColorBrush(Sk.white), CornerRadius = new CornerRadius(6), Padding = new Thickness(4), HorizontalAlignment = HorizontalAlignment.Left };
    readonly StackPanel proprietes = new() { Spacing = 8 };
    readonly TextBlock aide = Ui.Text("", 12, color: Ui.Secondaire);
    readonly Button annuler = new() { Content = "Annuler" };
    readonly ComboBox typeSymbole = new() { PlaceholderText = "Organe à ajouter", MinWidth = 220 };
    readonly ComboBox roleTuyau = new() { MinWidth = 150 };
    readonly List<(List<SchemaItem> items, List<SchemaPipe> pipes)> pile = [];
    Mode mode = Mode.Deplacer;
    SchemaItem? choisi;
    SchemaPipe? tuyauChoisi;
    SchemaItem? premier;          // mode Relier : premier organe cliqué
    SchemaItem? tire;             // organe en cours de déplacement
    Rectangle? fantome;
    // Passage repère du schéma <-> pixel du dessin (même calcul que PidDraw.Draw sur sk.bounds)
    double scale, ox, oy;
    R zone;

    public PidEditeur(Schema schema, Action surChange)
    {
        s = schema;
        this.surChange = surChange;
        Spacing = 8;

        var barre = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var deplacer = new RadioButton { Content = "Déplacer / sélectionner", IsChecked = true, GroupName = "pidmode", MinWidth = 0 };
        var relier = new RadioButton { Content = "Relier deux organes", GroupName = "pidmode", MinWidth = 0 };
        deplacer.Checked += (_, _) => ChangerMode(Mode.Deplacer);
        relier.Checked += (_, _) => ChangerMode(Mode.Relier);
        barre.Children.Add(deplacer); barre.Children.Add(relier);
        roleTuyau.ItemsSource = PipeRole.pour(s.kind).Select(r => r.rawValue).ToList();
        roleTuyau.SelectedIndex = 0;
        roleTuyau.Header = null;
        barre.Children.Add(roleTuyau);
        Children.Add(barre);

        typeSymbole.ItemsSource = SymbolKind.allCases.Select(k => k.nom).ToList();
        var ajouter = new Button { Content = "Ajouter" };
        ajouter.Click += (_, _) => Ajouter();
        annuler.Click += (_, _) => Retour();
        annuler.IsEnabled = false;
        var ligne2 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        ligne2.Children.Add(typeSymbole); ligne2.Children.Add(ajouter); ligne2.Children.Add(annuler);
        Children.Add(ligne2);
        Children.Add(aide);
        Children.Add(surface);
        Children.Add(ancre);
        Children.Add(proprietes);
        ChangerMode(Mode.Deplacer);
        Dessiner();
        MontrerProprietes();
    }

    /// Point d'appui invisible du focus, juste sous le dessin. Quand le bouton qui a le focus disparaît (panneau reconstruit,
    /// Annuler grisé), WinUI donne le focus au premier champ de la page et la fait remonter tout en haut : on le pose ici avant.
    readonly Button ancre = new() { Width = 1, Height = 1, MinWidth = 0, MinHeight = 0, Padding = new Thickness(0), Opacity = 0, BorderThickness = new Thickness(0) };

    void GarderFocus()
    {
        if (XamlRoot == null || FocusManager.GetFocusedElement(XamlRoot) is not DependencyObject f) return;
        for (var d = f; d != null; d = VisualTreeHelper.GetParent(d))
            if (d == proprietes || d == annuler || d == surface) { ancre.Focus(FocusState.Programmatic); return; }
    }

    // MARK: Dessin et repère

    void Dessiner()
    {
        var sk = PidDraw.Sketch(s, null, 900);
        var b = SchemaGeo.bounds(s).insetBy(-10, -10);
        zone = sk.bounds;
        scale = Math.Min(Math.Min(zone.width / b.width, zone.height / b.height), 1.6);
        ox = b.midX - zone.width / 2 / scale; oy = b.midY - zone.height / 2 / scale;

        canvas = sk.canvas;
        marques.Clear();
        Marquer();
        sk.canvas.PointerPressed += Appuye;
        sk.canvas.PointerMoved += Bouge;
        sk.canvas.PointerReleased += Relache;
        sk.canvas.PointerCanceled += Annule;
        surface.Child = new Viewbox { Child = sk.canvas, Stretch = Stretch.Uniform, MaxWidth = 1100 };
    }

    // Le dessin (Sk) a l'axe y vers le haut ; l'écran l'a vers le bas : on retourne avec la hauteur du dessin.
    P Px(CGPoint q) => new(zone.minX + (q.x - ox) * scale, zone.height - (zone.minY + (q.y - oy) * scale));
    CGPoint Repere(P p) => new((p.x - zone.minX) / scale + ox, (zone.height - p.y - zone.minY) / scale + oy);

    Canvas? canvas;
    P appui;
    readonly List<UIElement> marques = [];

    /// Cadres de sélection posés sur le dessin actuel (sans le redessiner : un glisser en cours garde son canvas).
    void Marquer()
    {
        if (canvas == null) return;
        foreach (var m in marques) canvas.Children.Remove(m);
        marques.Clear();
        void Ajouter(UIElement u) { marques.Add(u); canvas.Children.Add(u); }
        if (choisi != null) Ajouter(Cadre(choisi, Sk.blue));
        if (premier != null) Ajouter(Cadre(premier, Sk.orange));
        if (tuyauChoisi != null)
        {
            var pts = SchemaGeo.route(s, tuyauChoisi).Select(Px).ToList();
            if (pts.Count >= 2)
                Ajouter(new Polyline { Points = [.. pts.Select(p => new global::Windows.Foundation.Point(p.x, p.y))], Stroke = new SolidColorBrush(Sk.alpha(Sk.blue, 0.55)), StrokeThickness = 7, IsHitTestVisible = false });
        }
    }

    Rectangle Cadre(SchemaItem it, Color c)
    {
        var e = SchemaGeo.extent(it); var p = Px(new CGPoint(it.x, it.y));
        double w = (e.width + 5) * 2 * scale, h = (e.height + 5) * 2 * scale;
        var r = new Rectangle { Width = w, Height = h, Stroke = new SolidColorBrush(c), StrokeThickness = 2, StrokeDashArray = [4, 3], IsHitTestVisible = false };
        Canvas.SetLeft(r, p.x - w / 2); Canvas.SetTop(r, p.y - h / 2);
        return r;
    }

    // MARK: Souris

    SchemaItem? OrganeEn(CGPoint q)
    {
        SchemaItem? best = null; double d = double.MaxValue;
        foreach (var it in s.items)
        {
            var e = SchemaGeo.extent(it);
            double dx = Math.Abs(q.x - it.x), dy = Math.Abs(q.y - it.y);
            if (dx > e.width + 6 || dy > e.height + 6) continue;
            double dd = dx * dx + dy * dy;
            if (dd < d) { d = dd; best = it; }
        }
        return best;
    }

    SchemaPipe? TuyauEn(CGPoint q)
    {
        SchemaPipe? best = null; double d = 8 / scale;
        foreach (var pp in s.pipes)
        {
            var r = SchemaGeo.route(s, pp);
            for (int i = 0; i < r.Count - 1; i++)
            {
                double dd = Distance(q, r[i], r[i + 1]);
                if (dd < d) { d = dd; best = pp; }
            }
        }
        return best;
    }

    static double Distance(CGPoint p, CGPoint a, CGPoint b)
    {
        double vx = b.x - a.x, vy = b.y - a.y, l2 = vx * vx + vy * vy;
        double t = l2 == 0 ? 0 : Math.Max(0, Math.Min(1, ((p.x - a.x) * vx + (p.y - a.y) * vy) / l2));
        double cx = a.x + t * vx, cy = a.y + t * vy;
        return Math.Sqrt((p.x - cx) * (p.x - cx) + (p.y - cy) * (p.y - cy));
    }

    static P Pos(object sender, PointerRoutedEventArgs e)
    {
        var p = e.GetCurrentPoint((UIElement)sender).Position;
        return new P(p.X, p.Y);
    }

    void Appuye(object sender, PointerRoutedEventArgs e)
    {
        var q = Repere(Pos(sender, e));
        var it = OrganeEn(q);
        if (mode == Mode.Relier)
        {
            if (it == null) { premier = null; aide.Text = "Clique le premier organe, puis le second."; Dessiner(); return; }
            if (premier == null) { premier = it; aide.Text = $"{Nom(it)} choisi : clique l'organe à relier."; Dessiner(); return; }
            if (premier != it) { Relier(premier, it); return; }
            premier = null; Dessiner(); return;
        }
        choisi = it; tuyauChoisi = it == null ? TuyauEn(q) : null;
        appui = Pos(sender, e);
        if (it != null)
        {
            tire = it;
            ((UIElement)sender).CapturePointer(e.Pointer);
            var ex = SchemaGeo.extent(it); var c = Px(new CGPoint(it.x, it.y));
            fantome = new Rectangle { Width = (ex.width + 5) * 2 * scale, Height = (ex.height + 5) * 2 * scale, Stroke = new SolidColorBrush(Sk.blue), StrokeThickness = 2, Fill = new SolidColorBrush(Sk.alpha(Sk.blue, 0.15)), IsHitTestVisible = false };
            Canvas.SetLeft(fantome, c.x - fantome.Width / 2); Canvas.SetTop(fantome, c.y - fantome.Height / 2);
            ((Canvas)sender).Children.Add(fantome);
        }
        Marquer();
        MontrerProprietes();
    }

    void Bouge(object sender, PointerRoutedEventArgs e)
    {
        if (tire == null || fantome == null) return;
        // Bouton relâché sans qu'on ait reçu l'événement (clic injecté, fenêtre perdue) : on termine le glisser ici.
        if (!e.GetCurrentPoint((UIElement)sender).Properties.IsLeftButtonPressed) { Relache(sender, e); return; }
        var p = Pos(sender, e);
        Canvas.SetLeft(fantome, p.x - fantome.Width / 2); Canvas.SetTop(fantome, p.y - fantome.Height / 2);
    }

    void Annule(object sender, PointerRoutedEventArgs e)
    {
        if (tire == null) return;
        tire = null; fantome = null;
        Dessiner();
    }

    void Relache(object sender, PointerRoutedEventArgs e)
    {
        if (tire == null) return;
        var it = tire; tire = null; fantome = null;
        try { ((UIElement)sender).ReleasePointerCapture(e.Pointer); } catch (Exception) { }
        var fin = Pos(sender, e);
        if (Math.Abs(fin.x - appui.x) < 4 && Math.Abs(fin.y - appui.y) < 4) { Dessiner(); return; }   // simple clic : on ne bouge rien
        var q = Repere(fin);
        double x = Math.Round(q.x / 5) * 5, y = Math.Round(q.y / 5) * 5;
        Empiler();
        it.x = x; it.y = y;
        Changer();
    }

    // MARK: Actions

    void ChangerMode(Mode m)
    {
        mode = m; premier = null;
        aide.Text = m == Mode.Deplacer
            ? "Glisse un organe pour le déplacer (calé sur 5). Clique un organe ou un tuyau pour le modifier."
            : "Choisis le type de tuyau, puis clique le premier organe et le second.";
        roleTuyau.Visibility = m == Mode.Relier ? Visibility.Visible : Visibility.Collapsed;
        if (surface.Child != null) Dessiner();
    }

    string Nom(SchemaItem it) => it.label.Length > 0 ? it.label : it.kind.nom;

    void Ajouter()
    {
        int i = typeSymbole.SelectedIndex;
        if (i < 0) { aide.Text = "Choisis d'abord l'organe à ajouter."; return; }
        var k = SymbolKind.allCases[i];
        Empiler();
        var d = SchemaGeo.dessin(s);
        var it = new SchemaItem(k, Math.Round(d.midX / 5) * 5, Math.Round((d.maxY - 10) / 5) * 5, 0, s.nextLabel(k), k.dpDefaut, k.kvsDefaut);
        s.items.Add(it);
        choisi = it; tuyauChoisi = null;
        aide.Text = $"{k.nom} ajouté en haut du schéma : glisse-le à sa place, puis relie-le.";
        Changer();
    }

    void Relier(SchemaItem a, SchemaItem b)
    {
        Empiler();
        var role = PipeRole.from(roleTuyau.SelectedItem as string ?? "") ?? PipeRole.aller;
        // Ports les plus proches l'un de l'autre
        int pa = 0, pb = 0; double best = double.MaxValue;
        for (int i = 0; i < a.kind.ports.Count; i++)
            for (int j = 0; j < b.kind.ports.Count; j++)
            {
                var qa = SchemaGeo.port(a, i); var qb = SchemaGeo.port(b, j);
                double dd = Math.Pow(qa.x - qb.x, 2) + Math.Pow(qa.y - qb.y, 2);
                if (dd < best) { best = dd; pa = i; pb = j; }
            }
        var pp = new SchemaPipe(a.id, pa, b.id, pb, role == PipeRole.signal ? "" : s.nextPipeLabel(), role) { indice = false, puissance = 0 };
        var pts = SchemaGeo.route(s, pp);
        double len = 0;
        for (int k = 0; k < pts.Count - 1; k++) len += Math.Sqrt(Math.Pow(pts[k + 1].x - pts[k].x, 2) + Math.Pow(pts[k + 1].y - pts[k].y, 2));
        pp.longueur = Math.Max(0.5, Math.Round(len / 25 * 2) / 2);
        pp.coudes = Math.Max(0, pts.Count - 2);
        s.pipes.Add(pp);
        premier = null; tuyauChoisi = pp; choisi = null;
        aide.Text = $"{a.kind.nom} relié à {b.kind.nom} ({role.rawValue}).";
        Changer();
    }

    void Supprimer()
    {
        if (choisi != null)
        {
            Empiler();
            var id = choisi.id;
            s.items.Remove(choisi);
            s.pipes.RemoveAll(p => p.from == id || p.to == id);
            choisi = null;
        }
        else if (tuyauChoisi != null)
        {
            Empiler();
            s.pipes.Remove(tuyauChoisi);
            tuyauChoisi = null;
        }
        else return;
        Changer();
    }

    // MARK: Annuler

    void Empiler()
    {
        pile.Add(([.. s.items.Select(i => i.copy())], [.. s.pipes.Select(p => p.copy())]));
        if (pile.Count > 30) pile.RemoveAt(0);
        annuler.IsEnabled = true;
    }

    void Retour()
    {
        if (pile.Count == 0) return;
        var (items, pipes) = pile[^1];
        pile.RemoveAt(pile.Count - 1);
        s.items.Clear(); s.items.AddRange(items);
        s.pipes.Clear(); s.pipes.AddRange(pipes);
        choisi = null; tuyauChoisi = null; premier = null;
        GarderFocus();
        annuler.IsEnabled = pile.Count > 0;
        Changer(replacer: false);
    }

    /// Après chaque modification : le cœur replace repères et étiquettes, on redessine, PidView recalcule.
    void Changer(bool replacer = true)
    {
        if (replacer)
        {
            try { Reperes.numeroter(s); Reperes.placer(s); Reperes.placerTroncons(s); } catch (Exception) { }
        }
        Dessiner();
        MontrerProprietes();
        surChange();
    }

    // MARK: Propriétés de la sélection

    void MontrerProprietes()
    {
        GarderFocus();
        proprietes.Children.Clear();
        if (choisi is { } it)
        {
            proprietes.Children.Add(Ui.Text($"Organe : {it.kind.nom}", 14, bold: true));
            var repere = new TextBox { Header = "Repère", Text = it.label, Width = 160 };
            repere.LostFocus += (_, _) => { if (repere.Text != it.label) { Empiler(); it.label = repere.Text; Changer(); } };
            var info = new TextBox { Header = "Information (marque, DN, réglage…)", Text = it.info, Width = 300 };
            info.LostFocus += (_, _) => { if (info.Text != it.info) { Empiler(); it.info = info.Text; Changer(); } };
            var champs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            champs.Children.Add(repere); champs.Children.Add(info);
            if (it.estTerminal || it.puissance > 0 || it.kind == SymbolKind.chaudiere || it.kind == SymbolKind.pac || it.kind == SymbolKind.radiateur || it.kind == SymbolKind.plancher
                || it.kind == SymbolKind.ballon || it.kind == SymbolKind.echangeur || it.kind == SymbolKind.batterieChaude || it.kind == SymbolKind.batterieFroide)
            {
                var puis = new NumberBox { Header = "Puissance (kW)", Value = it.puissance, Minimum = 0, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden, Width = 130 };
                puis.ValueChanged += (_, a) => { if (!double.IsNaN(a.NewValue) && Math.Abs(a.NewValue - it.puissance) > 1e-9) { Empiler(); it.puissance = a.NewValue; Changer(); } };
                champs.Children.Add(puis);
            }
            proprietes.Children.Add(champs);
            var b = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var pivoter = new Button { Content = "Pivoter de 90°" };
            pivoter.Click += (_, _) => { Empiler(); it.rotation = (it.rotation + 90) % 360; Changer(); };
            var miroir = new Button { Content = "Miroir" };
            miroir.Click += (_, _) => { Empiler(); it.mirror = !it.mirror; Changer(); };
            var dupliquer = new Button { Content = "Dupliquer" };
            dupliquer.Click += (_, _) =>
            {
                Empiler();
                var c = it.copy(); c.id = Pid.newUUID(); c.x += 30; c.y += 30; c.label = s.nextLabel(it.kind); c.repereX = null; c.repereY = null;
                s.items.Add(c); choisi = c; Changer();
            };
            var suppr = new Button { Content = "Supprimer (et ses tuyaux)" };
            suppr.Click += (_, _) => Supprimer();
            foreach (var x in new[] { pivoter, miroir, dupliquer, suppr }) b.Children.Add(x);
            proprietes.Children.Add(b);
        }
        else if (tuyauChoisi is { } pp)
        {
            proprietes.Children.Add(Ui.Text($"Tuyau {pp.label} : {s.item(pp.from)?.kind.nom} → {s.item(pp.to)?.kind.nom}", 14, bold: true));
            var roles = PipeRole.pour(s.kind).Select(r => r.rawValue).ToList();
            if (!roles.Contains(pp.role.rawValue)) roles.Add(pp.role.rawValue);
            var role = new ComboBox { Header = "Type de tuyau", ItemsSource = roles, SelectedItem = pp.role.rawValue, MinWidth = 180 };
            role.SelectionChanged += (_, _) =>
            {
                var r = PipeRole.from(role.SelectedItem as string ?? "");
                if (r != null && r != pp.role) { Empiler(); pp.role = r; Changer(); }
            };
            var lon = new NumberBox { Header = "Longueur (m)", Value = pp.longueur, Minimum = 0, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden, Width = 130 };
            lon.ValueChanged += (_, a) => { if (!double.IsNaN(a.NewValue) && Math.Abs(a.NewValue - pp.longueur) > 1e-9) { Empiler(); pp.longueur = a.NewValue; Changer(replacer: false); } };
            var champs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            champs.Children.Add(role); champs.Children.Add(lon);
            proprietes.Children.Add(champs);
            var suppr = new Button { Content = "Supprimer ce tuyau" };
            suppr.Click += (_, _) => Supprimer();
            proprietes.Children.Add(suppr);
        }
    }
}
