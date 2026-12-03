// Dessin des schémas des notes de calcul à partir de FigureSpec (kind + args) fourni par le cœur.
// Portage des dessins Mac (Sources/Virex/Core/Figures.swift et FiguresSolaire.swift) : mêmes cotes, mêmes couleurs.
using System.Globalization;
using System.Text.Json.Nodes;
using Virex.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Virex.Windows;

static class FigureDraw
{
    const double DesignWidth = 500;

    /// Types de schémas que cette interface sait dessiner.
    public static bool Sait(string kind) => kind is "coldRoomPlan" or "wallCompositions" or "wallProfile" or "beam" or "section"
        or "stairProfile" or "gridPlan" or "deckPlan" or "glaser" or "bars" or "monthly" or "typicalDays" or "pid" or "solarSchema";

    /// Cadre blanc qui s'adapte à la largeur disponible.
    static FrameworkElement Cadre(Sk sk, double maxWidth) => new Border
    {
        Background = new SolidColorBrush(Sk.white),
        CornerRadius = new CornerRadius(6),
        Padding = new Thickness(4),
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top,
        Child = new Viewbox { Child = sk.canvas, Stretch = Stretch.Uniform, MaxWidth = maxWidth },
    };

    /// Le dessin seul (pour l'écran ou pour le PDF).
    public static Sk Sketch(FigureSpec f)
    {
        double aspect = f.aspect > 0.2 ? f.aspect : 1.7;
        var sk = new Sk(DesignWidth, Math.Round(DesignWidth / aspect));
        try { Draw(sk, sk.bounds, f.kind, f.args); }
        catch (Exception) { /* schéma incomplet : on garde ce qui a pu être tracé */ }
        return sk;
    }

    public static FrameworkElement View(FigureSpec f) => Cadre(Sketch(f), 760);

    public static FrameworkElement View(PsychroChart c)
    {
        var sk = new Sk(PsychroDraw.Width, PsychroDraw.Height);
        try { PsychroDraw.Draw(sk, c); } catch (Exception) { }
        var bouton = new Button { Content = "⛶ Plein écran", HorizontalAlignment = HorizontalAlignment.Left };
        bouton.Click += (_, _) => PsychroPleinEcran(c);
        var pile = new StackPanel { Spacing = 6 };
        pile.Children.Add(bouton);
        pile.Children.Add(Cadre(sk, 820));
        return pile;
    }

    /// Diagramme de l'air humide dans une fenêtre plein écran (un nouveau dessin : un élément n'a qu'un parent).
    static void PsychroPleinEcran(PsychroChart c)
    {
        var sk = new Sk(PsychroDraw.Width, PsychroDraw.Height);
        try { PsychroDraw.Draw(sk, c); } catch (Exception) { }
        var w = new Window { Title = c.title + " — plein écran" };
        var quitter = new Button { Content = "✕ Quitter le plein écran (Échap)", Margin = new Thickness(20, 12, 20, 8) };
        quitter.Click += (_, _) => w.Close();
        var fond = new Border { Child = sk.canvas, Background = new SolidColorBrush(Microsoft.UI.Colors.White), CornerRadius = new CornerRadius(8) };
        var grand = new Viewbox { Child = fond, Stretch = Stretch.Uniform, Margin = new Thickness(20, 0, 20, 20) };
        var grille = new Grid { Background = Ui.Res("SolidBackgroundFillColorBaseBrush") };
        grille.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grille.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(grand, 1);
        grille.Children.Add(quitter); grille.Children.Add(grand);
        var echap = new Microsoft.UI.Xaml.Input.KeyboardAccelerator { Key = global::Windows.System.VirtualKey.Escape };
        echap.Invoked += (_, e) => { e.Handled = true; w.Close(); };
        grille.KeyboardAccelerators.Add(echap);
        w.Content = grille;
        w.AppWindow.SetPresenter(Microsoft.UI.Windowing.AppWindowPresenterKind.FullScreen);
        w.Activate();
    }

    // MARK: Lecture des paramètres JSON

    static double D(JsonNode? n, double def = 0)
        => n != null && double.TryParse(n.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : def;
    static double? DN(JsonNode? n) => n == null ? null : D(n);
    static int I(JsonNode? n) => (int)Math.Round(D(n));
    static string S(JsonNode? n) { try { return n?.GetValue<string>() ?? ""; } catch { return n?.ToString() ?? ""; } }
    static List<JsonNode?> A(JsonNode? n) => n is JsonArray a ? a.ToList() : [];
    static List<double> AD(JsonNode? n) => A(n).Select(x => D(x)).ToList();
    static List<string> AS(JsonNode? n) => A(n).Select(S).ToList();

    static void Draw(Sk sk, R r, string kind, JsonObject a)
    {
        switch (kind)
        {
            case "coldRoomPlan": ColdRoomPlan(sk, r, a); break;
            case "wallCompositions": WallCompositions(sk, r, a); break;
            case "wallProfile": WallProfile(sk, r, a); break;
            case "beam": Beam(sk, r, a); break;
            case "section": if (a["section"] is JsonObject sct) Section(sk, sct, new R(r.midX - 90, r.minY + 38, 180, r.height - 62)); break;
            case "stairProfile": StairProfile(sk, r, a); break;
            case "gridPlan": GridPlan(sk, r, a); break;
            case "deckPlan": DeckPlan(sk, r, a); break;
            case "glaser": Glaser(sk, r, a); break;
            case "bars": Bars(sk, r, a); break;
            case "monthly": Monthly(sk, r, a); break;
            case "typicalDays": TypicalDays(sk, r, a); break;
            // Schémas de principe : dessinés par le moteur P&ID
            case "pid": if (a["schema"] is JsonObject js) PidDraw.Draw(sk, r, Pid.fromJson(js)); break;
            case "solarSchema":
            {
                // Même description que Fig.solarSchema dans le cœur
                var (sch, _) = PidGen.SchemaGenerator.generer("ballon eau chaude sanitaire solaire " + Fmt.n(I(a["collectors"]) * 2.3, 1).Replace(",", ".") + " m2"
                                                              + (a["collective"]?.ToJsonString() == "true" ? " collectif" : ""));
                PidDraw.Draw(sk, r, sch);
                break;
            }
        }
    }

    // MARK: - Chambre froide : vue en plan (murs A haut, B droite, C bas, D gauche avec la porte)

    static void ColdRoomPlan(Sk sk, R r, JsonObject a)
    {
        double L = D(a["L"]), l = D(a["l"]), H = D(a["H"]), ti = D(a["ti"]), hri = D(a["hri"]), doorW = D(a["doorW"]), doorH = D(a["doorH"]);
        var sides = A(a["sides"]).Select(x => (name: S(x?["name"]), t: D(x?["t"]), q: DN(x?["q"]))).ToList();
        if (sides.Count != 4 || !(L > 0) || !(l > 0)) return;
        var box = new R(r.minX + 112, r.minY + 60, r.width - 224, r.height - 60 - 46);
        double s = Math.Min(box.width / L, box.height / l);
        double rw = L * s, rh = l * s;
        var room = new R(box.midX - rw / 2, box.midY - rh / 2, rw, rh);
        const double wt = 7;
        var outer = room.insetBy(-wt, -wt);
        sk.rect(outer, Sk.gray(0.80), null);
        sk.hatch(outer, 4, Sk.gray(0.52));
        sk.rect(room, Sk.coldFill, Sk.ink, 0.6);
        sk.rect(outer, null, Sk.ink, 0.9);

        // Porte (mur D)
        double dw = Math.Min(doorW * s, rh * 0.7);
        double dy = dw < rh * 0.45 ? room.minY + rh * 0.28 : room.midY;
        var gap = new R(outer.minX - 1, dy - dw / 2, wt + 2, dw);
        sk.rect(gap, Sk.white, null);
        foreach (var y in new[] { gap.minY, gap.maxY }) sk.line(new P(outer.minX, y), new P(room.minX, y), Sk.ink, 0.8);
        double rad = Math.Min(dw, 46);
        var hinge = new P(outer.minX, gap.minY);
        sk.line(hinge, new P(hinge.x - rad, hinge.y), Sk.ink, 1.3);
        var arc = new List<P>();
        for (int k = 0; k <= 18; k++) { double ang = (90 + 90.0 * k / 18) * Math.PI / 180; arc.Add(new P(hinge.x + rad * Math.Cos(ang), hinge.y + rad * Math.Sin(ang))); }
        sk.path(arc, Sk.soft, w: 0.5, dash: [2, 2]);
        sk.text($"Porte {Fmt.n(doorW, 2)} × {Fmt.n(doorH, 2)} m", new P(outer.minX - 4, gap.minY - 3), 7, Sk.soft, h: HA.right, v: VA.top);

        // Cotes
        sk.dimH(room.minX, room.maxX, outer.minY - 11, $"{Fmt.n(L, 2)} m", below: true);
        sk.dimV(room.minY, room.maxY, outer.maxX + 11, $"{Fmt.n(l, 2)} m", left: false);

        // Ambiances et flux
        string flux(double? q) => q == null ? "" : $"{Fmt.n(q.Value, 0)} W";
        string amb((string name, double t, double? q) sd) => $"{sd.name} · {Fmt.n(sd.t, 1)} °C";
        var (sa, sb, sc, sd) = (sides[0], sides[1], sides[2], sides[3]);
        sk.text(amb(sa), new P(room.midX, outer.maxY + 21), 8.5, bold: true, h: HA.center);
        if (sa.q != null) sk.arrow(new P(room.midX, outer.maxY + 18), new P(room.midX, room.maxY - 13), Sk.red, 1.4);
        sk.text(flux(sa.q), new P(room.midX + 6, room.maxY - 9), 8, Sk.red, bold: true, v: VA.top);
        double xc = room.minX + rw * 0.76;
        sk.text(amb(sc), new P(xc, outer.minY - 44), 8.5, bold: true, h: HA.center);
        if (sc.q != null) sk.arrow(new P(xc, outer.minY - 31), new P(xc, room.minY + 13), Sk.red, 1.4);
        sk.text(flux(sc.q), new P(xc - 6, room.minY + 8), 8, Sk.red, bold: true, h: HA.right);
        double yb = room.maxY - rh * 0.28;
        sk.text(amb(sb), new P(outer.maxX + 30, yb), 8.5, bold: true, v: VA.middle);
        if (sb.q != null) sk.arrow(new P(outer.maxX + 26, yb), new P(room.maxX - 13, yb), Sk.red, 1.4);
        sk.text(flux(sb.q), new P(room.maxX - 16, yb + 3), 8, Sk.red, bold: true, h: HA.right);
        sk.text(amb(sd), new P(outer.minX - 30, yb), 8.5, bold: true, h: HA.right, v: VA.middle);
        if (sd.q != null) sk.arrow(new P(outer.minX - 26, yb), new P(room.minX + 13, yb), Sk.red, 1.4);
        sk.text(flux(sd.q), new P(room.minX + 16, yb + 3), 8, Sk.red, bold: true);

        // Centre
        double cy = room.midY - (rh > 90 ? 4 : 0);
        if (rw > 105) sk.text("CHAMBRE FROIDE", new P(room.midX, cy + 12), 7.5, Sk.soft, bold: true, h: HA.center);
        sk.text($"{Fmt.n(ti, 1)} °C · {Fmt.n(hri, 0)} %", new P(room.midX, cy), rw > 105 ? 12 : 9, Sk.blue, bold: true, h: HA.center, v: VA.middle);
        if (rw > 105) sk.text($"H = {Fmt.n(H, 2)} m · V = {Fmt.n(L * l * H, 1)} m³", new P(room.midX, cy - 10), 7.5, Sk.soft, h: HA.center, v: VA.top);
        if (a["plafond"] is JsonObject pl)
        {
            sk.text($"Plafond {Fmt.n(D(pl["t"]), 1)} °C", new P(r.minX + 10, r.minY + 20), 7.5, bold: true);
            sk.text("→ " + flux(DN(pl["q"])), new P(r.minX + 78, r.minY + 20), 7.5, Sk.red, bold: true);
        }
        if (a["sol"] is JsonObject so)
        {
            sk.text($"Sol {Fmt.n(D(so["t"]), 1)} °C", new P(r.minX + 10, r.minY + 8), 7.5, bold: true);
            sk.text("→ " + flux(DN(so["q"])), new P(r.minX + 78, r.minY + 8), 7.5, Sk.red, bold: true);
        }
    }

    // MARK: - Compositions de parois (petites coupes côte à côte)

    static void WallCompositions(Sk sk, R r, JsonObject a)
    {
        var walls = A(a["walls"]);
        if (walls.Count == 0) return;
        int cols = walls.Count <= 1 ? 1 : 2;
        int rows = Math.Max(1, (int)Math.Ceiling((double)walls.Count / cols));
        double cw = (r.width - 12) / cols, ch = (r.height - 12) / rows;
        for (int k = 0; k < walls.Count; k++)
        {
            var wl = walls[k];
            var layers = A(wl?["layers"]).Select(x => (name: S(x?["name"]), e: D(x?["e"]))).ToList();
            string note = S(wl?["note"]);
            var cell = new R(r.minX + 6 + (k % cols) * cw, r.maxY - 6 - (k / cols + 1) * ch, cw, ch).insetBy(6, 5);
            sk.text(S(wl?["name"]), new P(cell.minX, cell.maxY), 9, bold: true, v: VA.top);
            sk.text($"U = {Fmt.n(D(wl?["u"]), 3)} W/(m²·K)", new P(cell.maxX, cell.maxY), 8, Sk.blue, bold: true, h: HA.right, v: VA.top);
            var sec = new R(cell.minX, cell.minY + 2, 56, cell.height - 24);
            var ws = Sk.layerWidths(layers.Select(x => x.e).ToList(), sec.width, 0.06);
            double x = sec.minX;
            for (int j = 0; j < layers.Count; j++) { sk.material(Sk.matFrom(layers[j].name), new R(x, sec.minY, ws[j], sec.height)); x += ws[j]; }
            sk.rect(sec, null, Sk.ink, 0.8);
            double tx = sec.maxX + 9, y = sec.maxY;
            for (int j = 0; j < layers.Count; j++)
            {
                var ly = layers[j];
                string ep = ly.e >= 0.01 ? $"{Fmt.n(ly.e * 100, 1)} cm" : $"{Fmt.n(ly.e * 1000, 1)} mm";
                sk.text(Sk.fitted($"{j + 1}. {ly.name}", cell.maxX - tx - 38, 7), new P(tx, y), 7, v: VA.top);
                sk.text(ep, new P(cell.maxX, y), 7, Sk.soft, h: HA.right, v: VA.top);
                y -= 10.5;
            }
            if (note.Length > 0 && layers.Count <= 4) sk.text(Sk.fitted(note, cell.maxX - tx, 6.5), new P(tx, sec.minY), 6.5, Sk.soft);
        }
    }

    // MARK: - Coupe de paroi avec profil de température

    static void WallProfile(Sk sk, R r, JsonObject a)
    {
        var layers = A(a["layers"]).Select(x => new Fig.Layer(S(x?["name"]), D(x?["e"]), D(x?["r"]))).ToList();
        if (layers.Count == 0) return;
        double ti = D(a["ti"]), te = D(a["te"]);
        double? dew = DN(a["dewPoint"]);
        var temps = Fig.wallTemperatures(layers, D(a["rsi"]), D(a["rse"]), ti, te);
        const double film = 20;
        var sec = new R(r.minX + 96, r.minY + 34, r.width - 192, r.height - 60);
        bool warm = ti >= te;
        sk.rect(new R(r.minX + 6, sec.minY, sec.minX - r.minX - 6, sec.height), warm ? Sk.warmFill : Sk.coldFill, null);
        sk.rect(new R(sec.maxX, sec.minY, r.maxX - 6 - sec.maxX, sec.height), warm ? Sk.coldFill : Sk.warmFill, null);
        var ws = Sk.layerWidths(layers.Select(x => x.e).ToList(), sec.width);
        var xs = new List<double> { sec.minX };
        for (int k = 0; k < layers.Count; k++)
        {
            sk.material(Sk.matFrom(layers[k].name), new R(xs[k], sec.minY, ws[k], sec.height));
            xs.Add(xs[k] + ws[k]);
        }
        sk.rect(sec, Sk.gray(1, 0.45), Sk.ink, 0.9);
        for (int k = 0; k < layers.Count; k++)
        {
            if (ws[k] < 11) continue;
            var c = new P(xs[k] + ws[k] / 2, sec.minY - 10);
            sk.circle(c, 5.5, Sk.white, Sk.soft, 0.6);
            sk.text($"{k + 1}", c, 7, bold: true, h: HA.center, v: VA.middle);
        }
        sk.dimH(sec.minX, sec.maxX, sec.minY - 22, $"épaisseur {Fmt.n(layers.Sum(x => x.e) * 100, 1)} cm", below: true);

        // Échelle des températures
        double lo = Math.Min(Math.Min(ti, te), dew ?? ti), hi = Math.Max(ti, te);
        double span = Math.Max(1, hi - lo);
        double Y(double t) => sec.minY + 14 + (t - lo) / span * (sec.height - 34);
        if (lo < 0 && hi > 0)
        {
            sk.line(new P(r.minX + 6, Y(0)), new P(r.maxX - 6, Y(0)), Sk.faint, 0.5, [3, 2]);
            sk.text("0 °C", new P(r.maxX - 8, Y(0) + 1.5), 6.5, Sk.soft, h: HA.right);
        }
        if (dew is double td)
        {
            sk.line(new P(sec.minX - film, Y(td)), new P(sec.maxX + film, Y(td)), Sk.blue, 0.7, [3, 2]);
            sk.text($"rosée {Fmt.n(td, 1)} °C", new P(sec.maxX + film + 3, Y(td)), 6.5, Sk.blue, v: VA.middle);
        }
        // Profil
        if (temps.Count < xs.Count + 2) return;
        var pts = new List<P> { new(r.minX + 10, Y(temps[0])), new(sec.minX - film, Y(temps[0])) };
        for (int k = 0; k < xs.Count; k++) pts.Add(new P(xs[k], Y(temps[k + 1])));
        pts.Add(new P(sec.maxX + film, Y(temps[^1])));
        pts.Add(new P(r.maxX - 10, Y(temps[^1])));
        sk.path(pts, Sk.red, w: 1.6);
        for (int k = 0; k < xs.Count; k++)
        {
            double y = Y(temps[k + 1]);
            sk.circle(new P(xs[k], y), 2.2, Sk.red, Sk.white, 0.6);
            bool first = k == 0, last = k == xs.Count - 1;
            if (first || last || (ws[k - 1] >= 30 && ws[k] >= 30))
            {
                bool up = warm ? !last : last;
                sk.text($"{Fmt.n(temps[k + 1], 1)} °C", new P(xs[k] + (first ? -3 : 3), y + (up ? 4 : -4)), 7, Sk.red, bold: true,
                        h: first ? HA.right : HA.left, v: up ? VA.bottom : VA.top, bg: Sk.gray(1, 0.8));
            }
        }
        sk.text("INTÉRIEUR", new P(r.minX + 12, sec.maxY - 4), 7.5, Sk.soft, bold: true, v: VA.top);
        sk.text($"{Fmt.n(ti, 1)} °C", new P(r.minX + 12, sec.maxY - 15), 11, bold: true, v: VA.top);
        sk.text("EXTÉRIEUR", new P(r.maxX - 12, sec.maxY - 4), 7.5, Sk.soft, bold: true, h: HA.right, v: VA.top);
        sk.text($"{Fmt.n(te, 1)} °C", new P(r.maxX - 12, sec.maxY - 15), 11, bold: true, h: HA.right, v: VA.top);
    }

    // MARK: - Poutre sur deux appuis + section

    static void Beam(Sk sk, R r, JsonObject a)
    {
        var section = a["section"] as JsonObject;
        string deflection = S(a["deflection"]);
        double x1 = r.minX + 40;
        double x2 = section == null ? r.maxX - 40 : r.minX + r.width * 0.60;
        double yb = r.maxY - 62;
        // Charge répartie
        double top = yb + 26;
        sk.line(new P(x1, top), new P(x2, top), Sk.blue, 1);
        const int n = 12;
        for (int k = 0; k <= n; k++)
        {
            double x = x1 + (x2 - x1) * k / n;
            sk.arrow(new P(x, top), new P(x, yb + 4.5), Sk.blue, 0.8, 4.5);
        }
        sk.text(S(a["load"]), new P((x1 + x2) / 2, top + 4), 8.5, Sk.blue, bold: true, h: HA.center);
        // Poutre et appuis
        sk.rect(new R(x1 - 7, yb - 3.5, x2 - x1 + 14, 7), Sk.gray(0.30), Sk.ink, 0.6);
        for (int k = 0; k < 2; k++)
        {
            double x = k == 0 ? x1 : x2;
            sk.path([new P(x, yb - 3.5), new P(x - 7.5, yb - 15), new P(x + 7.5, yb - 15)], Sk.ink, close: true, fill: Sk.white, w: 0.9);
            double gy = k == 0 ? yb - 15 : yb - 20;
            if (k == 1) foreach (var dx in new[] { -4.0, 4.0 }) sk.circle(new P(x + dx, yb - 17.5), 2.3, Sk.white, Sk.ink, 0.8);
            sk.line(new P(x - 12, gy), new P(x + 12, gy), Sk.ink, 0.9);
            sk.hatch(new R(x - 12, gy - 4, 24, 4), 3.5, Sk.soft, 0.5);
        }
        sk.dimH(x1, x2, yb - 32, S(a["span"]), below: true);
        // Diagramme des moments
        double ym = yb - 66, depth = 36;
        var pts = new List<P>();
        for (int k = 0; k <= 40; k++) { double t = k / 40.0; pts.Add(new P(x1 + (x2 - x1) * t, ym - depth * 4 * t * (1 - t))); }
        sk.path(pts, null, close: true, fill: Sk.alpha(Sk.red, 0.12));
        sk.path(pts, Sk.red, w: 1.2);
        sk.line(new P(x1, ym), new P(x2, ym), Sk.ink, 0.6);
        sk.text(S(a["moment"]), new P((x1 + x2) / 2, ym - depth - 4), 8.5, Sk.red, bold: true, h: HA.center, v: VA.top);
        sk.text(S(a["shear"]), new P(x1, ym + 3), 7, Sk.soft);
        if (deflection.Length > 0) sk.text(deflection, new P(x2, ym + 3), 7, Sk.soft, h: HA.right);
        if (section != null) Section(sk, section, new R(r.minX + r.width * 0.68, r.minY + 40, r.width * 0.32 - 34, r.height - 78));
    }

    static void Section(Sk sk, JsonObject sct, R box)
    {
        double h = D(sct["h"]), b = D(sct["b"]);
        if (!(h > 0) || !(b > 0)) return;
        double s = Math.Min((box.width - 24) / b, box.height / h);
        switch (S(sct["type"]))
        {
            case "i":
            {
                double tw = D(sct["tw"]), tf = D(sct["tf"]);
                double w = b * s, ht = h * s;
                double x0 = box.midX - w / 2 + 8, y0 = box.midY - ht / 2;
                double f = Math.Max(1.5, tf * s), wb = Math.Max(1.2, tw * s);
                double cx = x0 + w / 2;
                sk.path([new P(x0, y0), new P(x0 + w, y0), new P(x0 + w, y0 + f), new P(cx + wb / 2, y0 + f), new P(cx + wb / 2, y0 + ht - f),
                         new P(x0 + w, y0 + ht - f), new P(x0 + w, y0 + ht), new P(x0, y0 + ht), new P(x0, y0 + ht - f), new P(cx - wb / 2, y0 + ht - f),
                         new P(cx - wb / 2, y0 + f), new P(x0, y0 + f)], Sk.ink, close: true, fill: Sk.gray(0.72), w: 0.9);
                sk.dimV(y0, y0 + ht, x0 - 9, $"h = {Fmt.n(h, 0)}");
                sk.dimH(x0, x0 + w, y0 + ht + 8, $"b = {Fmt.n(b, 0)}");
                sk.text(S(sct["name"]), new P(cx, y0 - 8), 9.5, bold: true, h: HA.center, v: VA.top);
                sk.text($"âme {Fmt.n(tw, 1)} · semelle {Fmt.n(tf, 1)} mm", new P(cx, y0 - 20), 6.8, Sk.soft, h: HA.center, v: VA.top);
                break;
            }
            case "rect":
            {
                var rc = new R(box.midX - b * s / 2 + 8, box.midY - h * s / 2, b * s, h * s);
                sk.material(Mat.wood, rc);
                sk.rect(rc, null, Sk.ink, 0.9);
                sk.dimV(rc.minY, rc.maxY, rc.minX - 9, $"h = {Fmt.n(h, 0)}");
                sk.dimH(rc.minX, rc.maxX, rc.maxY + 8, $"b = {Fmt.n(b, 0)}");
                sk.text(S(sct["caption"]), new P(rc.midX, rc.minY - 8), 9, bold: true, h: HA.center, v: VA.top);
                break;
            }
            case "rc":
            {
                double cover = D(sct["cover"]), phi = D(sct["phi"]);
                int bars = I(sct["bars"]);
                var rc = new R(box.midX - b * s / 2 + 8, box.midY - h * s / 2, b * s, h * s);
                sk.rect(rc, Sk.gray(0.88), Sk.ink, 0.9);
                double c = cover * s;
                sk.rect(rc.insetBy(c, c), null, Sk.ink, 0.8, 3);
                double rad = Math.Max(2, phi * s / 2);
                double inset = c + 2 + rad;
                double avail = rc.width - 2 * inset;
                int perRow = Math.Max(2, (int)(avail / (rad * 3.2)) + 1);
                int left = Math.Max(0, bars), row = 0;
                while (left > 0)
                {
                    int nrow = Math.Min(left, perRow);
                    double y = rc.minY + inset + row * rad * 3;
                    for (int k = 0; k < nrow; k++)
                    {
                        double x = nrow == 1 ? rc.midX : rc.minX + inset + avail * k / (nrow - 1);
                        sk.circle(new P(x, y), rad, Sk.red, Sk.ink, 0.5);
                    }
                    left -= nrow; row++;
                }
                foreach (var x in new[] { rc.minX + c + 4, rc.maxX - c - 4 }) sk.circle(new P(x, rc.maxY - c - 4), 1.8, Sk.ink, null);
                sk.dimV(rc.minY, rc.maxY, rc.minX - 9, $"h = {Fmt.n(h / 10, 1)} cm");
                sk.dimH(rc.minX, rc.maxX, rc.maxY + 8, $"b = {Fmt.n(b / 10, 1)} cm");
                sk.text(S(sct["caption"]), new P(rc.midX, rc.minY - 8), 9, Sk.red, bold: true, h: HA.center, v: VA.top);
                break;
            }
        }
    }

    // MARK: - Escalier : profil

    static void StairProfile(Sk sk, R r, JsonObject a)
    {
        int n = I(a["n"]);
        double h = D(a["h"]), g = D(a["g"]), thickness = D(a["thickness"], 0.15);
        if (n < 2 || !(h > 0) || !(g > 0)) return;
        double run = (n - 1) * g, rise = n * h;
        const double pal = 0.7;
        var area = new R(r.minX + 18, r.minY + 36, r.width - 18 - 50, r.height - 36 - 16);
        double s = Math.Min(area.width / (run + 2 * pal), area.height / (rise + 0.3));
        double ox = area.minX + pal * s, oy = area.minY + 0.25 * s;
        double X(double x) => ox + x * s;
        double Y(double y) => oy + y * s;
        var prof = new List<P> { new(X(0), Y(0)) };
        for (int k = 0; k < n; k++)
        {
            prof.Add(new P(X(k * g), Y((k + 1) * h)));
            if (k < n - 1) prof.Add(new P(X((k + 1) * g), Y((k + 1) * h)));
        }
        double theta = Math.Atan2(h, g);
        double dv = thickness / Math.Cos(theta);
        const double slab = 0.20;
        double xTop = Math.Min(run, (rise - slab + dv) * g / h);
        double xFoot = Math.Min(run, dv * g / h);
        var poly = new List<P>(prof) { new(X(run + pal), Y(rise)), new(X(run + pal), Y(rise - slab)), new(X(xTop), Y(rise - slab)), new(X(xFoot), Y(0)) };
        sk.path(poly, null, close: true, fill: Sk.gray(0.86));
        sk.hatchIn(poly, 6, Sk.gray(0.58));
        sk.path(poly, Sk.ink, close: true, w: 1.0);
        // Sol bas
        sk.line(new P(X(-pal), Y(0)), new P(X(xFoot), Y(0)), Sk.ink, 1.2);
        sk.hatch(new R(X(-pal), Y(0) - 5, X(run + pal) - X(-pal), 5), 4, Sk.soft, 0.4);
        sk.line(new P(X(xFoot), Y(0)), new P(X(run + pal), Y(0)), Sk.soft, 0.6);
        // Ligne de pente
        sk.line(new P(X(0), Y(h)), new P(X(run), Y(rise)), Sk.blue, 0.6, [4, 3]);
        // Cotes
        sk.dimH(X(0), X(run), Y(0) - 16, $"Reculement {Fmt.n(run, 2)} m", below: true);
        sk.dimV(Y(0), Y(rise), X(run + pal) + 12, $"Hauteur à monter {Fmt.n(rise, 2)} m", left: false);
        // Détail d'une marche
        double dW = 62, dH = dW * (h / g);
        double dx = r.minX + 44, dyTop = r.maxY - 26;
        P p0 = new(dx, dyTop - dH), p1 = new(dx, dyTop), p2 = new(dx + dW, dyTop), p3 = new(dx + dW, dyTop + Math.Min(16, dH * 0.5));
        sk.path([new P(dx - 14, dyTop - dH), p0, p1, p2, p3], Sk.ink, w: 1.4);
        sk.dimV(p0.y, p1.y, dx - 9, $"h = {Fmt.n(h * 100, 1)} cm", Sk.red);
        sk.dimH(p1.x, p2.x, dyTop + 8, $"g = {Fmt.n(g * 100, 1)} cm", Sk.red);
        double ty = dyTop - dH - 12;
        foreach (var line in AS(a["infos"]))
        {
            sk.text(line, new P(r.minX + 18, ty), 7.5, Sk.ink, v: VA.top);
            ty -= 10.5;
        }
    }

    // MARK: - Implantation en quadrillage (luminaires)

    static void GridPlan(Sk sk, R r, JsonObject p)
    {
        double a = D(p["a"]), b = D(p["b"]);
        int nx = I(p["nx"]), ny = I(p["ny"]);
        if (!(a > 0) || !(b > 0) || nx <= 0 || ny <= 0) return;
        var box = new R(r.minX + 46, r.minY + 34, r.width - 92, r.height - 62);
        double s = Math.Min(box.width / a, box.height / b);
        var room = new R(box.midX - a * s / 2, box.midY - b * s / 2, a * s, b * s);
        sk.rect(room, Sk.gray(0.97), Sk.ink, 1.6);
        double ex = room.width / nx, ey = room.height / ny;
        double side = Math.Max(4, Math.Min(13, Math.Min(ex, ey) * 0.38));
        for (int i = 0; i < nx; i++) sk.line(new P(room.minX + ex * (i + 0.5), room.minY), new P(room.minX + ex * (i + 0.5), room.maxY), Sk.faint, 0.4, [3, 3]);
        for (int j = 0; j < ny; j++) sk.line(new P(room.minX, room.minY + ey * (j + 0.5)), new P(room.maxX, room.minY + ey * (j + 0.5)), Sk.faint, 0.4, [3, 3]);
        if (nx * ny <= 4000)
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                {
                    var c = new P(room.minX + ex * (i + 0.5), room.minY + ey * (j + 0.5));
                    sk.rect(new R(c.x - side / 2, c.y - side / 2, side, side), Sk.rgb(1.0, 0.84, 0.25), Sk.ink, 0.6, 1.5);
                }
        sk.dimH(room.minX, room.maxX, room.minY - 12, $"{Fmt.n(a, 2)} m", below: true);
        sk.dimV(room.minY, room.maxY, room.minX - 12, $"{Fmt.n(b, 2)} m");
        if (nx > 1) sk.dimH(room.minX + ex * 0.5, room.minX + ex * 1.5, room.maxY + 8, $"{Fmt.n(a / nx, 2)} m", Sk.blue);
        if (ny > 1) sk.dimV(room.minY + ey * 0.5, room.minY + ey * 1.5, room.maxX + 10, $"{Fmt.n(b / ny, 2)} m", Sk.blue, left: false);
        sk.text($"{nx} × {ny} = {nx * ny} {S(p["itemLabel"])}", new P(r.maxX - 10, r.maxY - 6), 8, bold: true, h: HA.right, v: VA.top);
    }

    // MARK: - Terrasse bois : plan de structure

    static void DeckPlan(Sk sk, R r, JsonObject a)
    {
        double lg = D(a["lg"]), la = D(a["la"]);
        int nLamb = I(a["nLamb"]), plots = I(a["plotsPerLamb"]);
        if (!(lg > 0) || !(la > 0) || nLamb < 2 || plots < 2) return;
        var box = new R(r.minX + 44, r.minY + 34, r.width - 92, r.height - 64);
        double s = Math.Min(box.width / lg, box.height / la);
        var deck = new R(box.midX - lg * s / 2, box.midY - la * s / 2, lg * s, la * s);
        sk.rect(deck, Sk.gray(0.96), null);
        var brown = Sk.rgb(0.50, 0.32, 0.14);
        double ex = deck.width / (nLamb - 1), ey = deck.height / (plots - 1);
        for (int i = 0; i < nLamb && i < 400; i++)
        {
            double x = deck.minX + ex * i;
            sk.rect(new R(x - 1.6, deck.minY, 3.2, deck.height), brown, null);
            for (int j = 0; j < plots && j < 400; j++) sk.circle(new P(x, deck.minY + ey * j), 3.2, Sk.gray(0.55), Sk.ink, 0.5);
        }
        // Lames posées sur la partie gauche
        var cover = new R(deck.minX, deck.minY, deck.width * 0.42, deck.height);
        sk.rect(cover, Sk.rgb(0.87, 0.72, 0.50), null);
        int nb = Math.Max(4, Math.Min(40, (int)(deck.height / 5)));
        for (int k = 1; k < nb; k++) sk.line(new P(cover.minX, cover.minY + cover.height * k / nb), new P(cover.maxX, cover.minY + cover.height * k / nb), brown, 0.4);
        sk.line(new P(cover.maxX, deck.minY), new P(cover.maxX, deck.maxY), Sk.ink, 0.6, [4, 2]);
        sk.rect(deck, null, Sk.ink, 1.2);
        sk.dimH(deck.minX, deck.maxX, deck.minY - 12, $"{Fmt.n(lg, 2)} m (sens des lames)", below: true);
        sk.dimV(deck.minY, deck.maxY, deck.minX - 12, $"{Fmt.n(la, 2)} m");
        sk.dimH(deck.maxX - ex, deck.maxX, deck.maxY + 8, $"{Fmt.n(lg / (nLamb - 1) * 100, 0)} cm", Sk.blue);
        sk.dimV(deck.maxY - ey, deck.maxY, deck.maxX + 10, $"{Fmt.n(la / (plots - 1) * 100, 0)} cm", Sk.blue, left: false);
    }

    // MARK: - Diagramme de Glaser (pressions de vapeur)

    static void Glaser(Sk sk, R r, JsonObject a)
    {
        var sd = AD(a["sd"]); var pv = AD(a["pv"]); var psat = AD(a["psat"]); var names = AS(a["names"]);
        if (sd.Count < 2 || sd.Count != pv.Count || sd.Count != psat.Count) return;
        double sMax = sd[^1];
        if (!(sMax > 0)) return;
        var plot = new R(r.minX + 52, r.minY + 36, r.width - 76, r.height - 58);
        double pMax = Math.Max(psat.Max(), pv.Max()) * 1.08;
        if (!(pMax > 0)) return;
        double X(double s) => plot.minX + Math.Sqrt(Math.Max(0, s / sMax)) * plot.width;
        double Y(double p) => plot.minY + p / pMax * plot.height;
        for (int k = 0; k < sd.Count - 1; k++)
        {
            var band = new R(X(sd[k]), plot.minY, X(sd[k + 1]) - X(sd[k]), plot.height);
            if (k % 2 == 0) sk.rect(band, Sk.gray(0.955), null);
            if (band.width >= 12 && k < names.Count) sk.text($"{k + 1}", new P(band.midX, plot.minY - 4), 7, bold: true, h: HA.center, v: VA.top);
            sk.line(new P(band.maxX, plot.minY), new P(band.maxX, plot.maxY), Sk.faint, 0.4);
        }
        double step = pMax > 2400 ? 500 : (pMax > 1200 ? 250 : 100);
        for (double p = 0; p <= pMax; p += step)
        {
            sk.line(new P(plot.minX, Y(p)), new P(plot.maxX, Y(p)), Sk.faint, 0.35);
            sk.text(Fmt.n(p, 0), new P(plot.minX - 4, Y(p)), 6.8, Sk.soft, h: HA.right, v: VA.middle);
        }
        sk.rect(plot, null, Sk.ink, 0.7);
        sk.path(sd.Select((x, k) => new P(X(x), Y(psat[k]))), Sk.red, w: 1.5);
        sk.path(sd.Select((x, k) => new P(X(x), Y(pv[k]))), Sk.blue, w: 1.5);
        for (int k = 0; k < sd.Count; k++)
        {
            sk.circle(new P(X(sd[k]), Y(psat[k])), 2, Sk.red, Sk.white, 0.5);
            sk.circle(new P(X(sd[k]), Y(pv[k])), 2, Sk.blue, Sk.white, 0.5);
        }
        sk.text("Pression (Pa)", new P(r.minX + 12, plot.midY), 7.5, bold: true, h: HA.center, angle: 90);
        sk.text("Intérieur", new P(plot.minX, plot.minY - 15), 7.5, Sk.soft, bold: true, v: VA.top);
        sk.text("Extérieur", new P(plot.maxX, plot.minY - 15), 7.5, Sk.soft, bold: true, h: HA.right, v: VA.top);
        sk.text("Résistance à la vapeur Sd cumulée", new P(plot.midX, plot.minY - 15), 7.5, bold: true, h: HA.center, v: VA.top);
    }

    // MARK: - Barres horizontales (répartition d'un bilan)

    static void Bars(Sk sk, R r, JsonObject a)
    {
        var items = A(a["items"]).Select(x => (label: S(x?["label"]), value: D(x?["value"]))).ToList();
        if (items.Count == 0) return;
        string unit = S(a["unit"]);
        int decimals = I(a["decimals"]);
        double vmax = Math.Max(items.Max(x => Math.Abs(x.value)), 1e-9);
        double total = items.Sum(x => Math.Max(0, x.value));
        var palette = new[] { Sk.blue, Sk.orange, Sk.green, Sk.red, Sk.rgb(0.50, 0.30, 0.72), Sk.rgb(0.10, 0.58, 0.62) };
        double x0 = r.minX + 150, wMax = r.width - 150 - 96;
        for (int k = 0; k < items.Count; k++)
        {
            var it = items[k];
            double y = r.maxY - 12 - (k + 1) * 24 + 5;
            sk.text(Sk.fitted(it.label, 136, 8.5), new P(x0 - 8, y + 7), 8.5, h: HA.right, v: VA.middle);
            double w = Math.Max(1.5, Math.Abs(it.value) / vmax * wMax);
            sk.rect(new R(x0, y, wMax, 14), Sk.gray(0.95), null, radius: 3);
            sk.rect(new R(x0, y, w, 14), palette[k % palette.Length], null, radius: 3);
            string pct = total > 0 && it.value > 0 ? $"  ({Fmt.n(it.value / total * 100, 0)} %)" : "";
            sk.text($"{Fmt.n(it.value, decimals)} {unit}{pct}", new P(x0 + wMax + 6, y + 7), 8, bold: true, v: VA.middle);
        }
    }

    // MARK: - Solaire : barres mensuelles et journées types

    static void Monthly(Sk sk, R r, JsonObject a)
    {
        var months = AS(a["months"]); var needs = AD(a["needs"]); var solar = AD(a["solar"]);
        if (months.Count != 12 || needs.Count != 12 || solar.Count != 12) return;
        var plot = new R(r.minX + 44, r.minY + 26, r.width - 60, r.height - 44);
        double vmax = Math.Max(needs.Max(), solar.Max()) * 1.1;
        if (!(vmax > 0)) return;
        double step = vmax > 1500 ? 500 : (vmax > 600 ? 200 : (vmax > 250 ? 100 : 50));
        for (double v = 0; v <= vmax; v += step)
        {
            double y = plot.minY + v / vmax * plot.height;
            sk.line(new P(plot.minX, y), new P(plot.maxX, y), Sk.faint, 0.4);
            sk.text(Fmt.n(v, 0), new P(plot.minX - 5, y), 7, Sk.soft, h: HA.right, v: VA.middle);
        }
        double bw = plot.width / 12;
        for (int k = 0; k < 12; k++)
        {
            double x = plot.minX + bw * k;
            double hN = needs[k] / vmax * plot.height, hS = solar[k] / vmax * plot.height;
            sk.rect(new R(x + bw * 0.14, plot.minY, bw * 0.36, hN), Sk.gray(0.78), null, radius: 1.5);
            sk.rect(new R(x + bw * 0.50, plot.minY, bw * 0.36, hS), Sk.orange, null, radius: 1.5);
            sk.text(months[k], new P(x + bw / 2, plot.minY - 5), 7, Sk.soft, h: HA.center, v: VA.top);
        }
        sk.line(new P(plot.minX, plot.minY), new P(plot.maxX, plot.minY), Sk.ink, 0.7);
        sk.text("kWh", new P(r.minX + 8, plot.maxY + 14), 7.5, Sk.soft, bold: true, v: VA.top);
    }

    static void TypicalDays(Sk sk, R r, JsonObject a)
    {
        List<(double g, double haut, double bas)> lire(JsonNode? n) => A(n).Select(x => (D(x?["g"]), D(x?["haut"]), D(x?["bas"]))).ToList();
        var winter = lire(a["winter"]); var summer = lire(a["summer"]);
        double consigne = D(a["consigne"]);
        if (winter.Count != 24 || summer.Count != 24) return;
        double half = (r.width - 30) / 2;
        var jours = new[] { ("Hiver", winter), ("Été", summer) };
        for (int k = 0; k < 2; k++)
        {
            var (titre, data) = jours[k];
            var plot = new R(r.minX + 34 + k * (half + 4), r.minY + 26, half - 44, r.height - 50);
            sk.text(titre, new P(plot.midX, plot.maxY + 6), 9, bold: true, h: HA.center);
            const double tmax = 100, gmax = 1100;
            for (double t = 0; t <= tmax; t += 20)
            {
                double y = plot.minY + t / tmax * plot.height;
                sk.line(new P(plot.minX, y), new P(plot.maxX, y), Sk.faint, 0.4);
                sk.text($"{(int)t}°", new P(plot.minX - 4, y), 6.5, Sk.soft, h: HA.right, v: VA.middle);
                sk.text($"{(int)(t / tmax * gmax)}", new P(plot.maxX + 3, y), 6, Sk.orange, v: VA.middle);
            }
            double X(int h) => plot.minX + h / 23.0 * plot.width;
            double yc = plot.minY + consigne / tmax * plot.height;
            sk.line(new P(plot.minX, yc), new P(plot.maxX, yc), Sk.soft, 0.6, [3, 2]);
            var g = new List<P> { new(X(0), plot.minY) };
            for (int h = 0; h < 24; h++) g.Add(new P(X(h), plot.minY + Math.Min(data[h].g, gmax) / gmax * plot.height));
            g.Add(new P(X(23), plot.minY));
            sk.path(g, Sk.orange, close: true, fill: Sk.alpha(Sk.orange, 0.22), w: 1);
            sk.path(Enumerable.Range(0, 24).Select(h => new P(X(h), plot.minY + Math.Min(data[h].haut, tmax) / tmax * plot.height)), Sk.red, w: 1.6);
            sk.path(Enumerable.Range(0, 24).Select(h => new P(X(h), plot.minY + Math.Min(data[h].bas, tmax) / tmax * plot.height)), Sk.blue, w: 1.6);
            sk.rect(plot, null, Sk.ink, 0.6);
            for (int h = 0; h <= 24; h += 6) sk.text($"{h} h", new P(plot.minX + h / 23.0 * plot.width, plot.minY - 4), 6.5, Sk.soft, h: HA.center, v: VA.top);
        }
    }
}
