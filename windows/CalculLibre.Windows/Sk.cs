// Outils de dessin des schémas : même API que Sk côté Mac (Sources/CalculLibre/Core/Sketch.swift),
// pour que les figures se traduisent ligne à ligne. Repère du Mac : origine en bas à gauche, y vers le haut.
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using PdfSharp.Drawing;
using Color = global::Windows.UI.Color;
using WPoint = global::Windows.Foundation.Point;
using WSize = global::Windows.Foundation.Size;
using WRect = global::Windows.Foundation.Rect;

namespace CalculLibre.Windows;

readonly record struct P(double x, double y);

readonly record struct R(double x, double y, double width, double height)
{
    public double minX => x; public double maxX => x + width; public double midX => x + width / 2;
    public double minY => y; public double maxY => y + height; public double midY => y + height / 2;
    public R insetBy(double dx, double dy) => new(x + dx, y + dy, width - 2 * dx, height - 2 * dy);
    public bool contains(P p) => p.x >= minX && p.x <= maxX && p.y >= minY && p.y <= maxY;
    public P[] corners => [new(minX, minY), new(maxX, minY), new(maxX, maxY), new(minX, maxY)];
}

enum HA { left, center, right }
enum VA { bottom, middle, top }
enum Mat { insulation, metal, concrete, masonry, wood, plaster, bitumen, glass, membrane, generic }

sealed class Sk
{
    public static Color gray(double w, double a = 1) => rgb(w, w, w, a);
    public static Color rgb(double r, double g, double b, double a = 1)
        => Color.FromArgb((byte)Math.Round(a * 255), (byte)Math.Round(r * 255), (byte)Math.Round(g * 255), (byte)Math.Round(b * 255));
    public static Color alpha(Color c, double a) => Color.FromArgb((byte)Math.Round(a * 255), c.R, c.G, c.B);

    public static readonly Color white = gray(1);
    public static readonly Color ink = gray(0.13);
    public static readonly Color soft = gray(0.42);
    public static readonly Color faint = gray(0.80);
    public static readonly Color blue = rgb(0.10, 0.40, 0.78);
    public static readonly Color red = rgb(0.80, 0.18, 0.16);
    public static readonly Color green = rgb(0.10, 0.55, 0.32);
    public static readonly Color orange = rgb(0.88, 0.48, 0.08);
    public static readonly Color coldFill = rgb(0.87, 0.94, 1.0);
    public static readonly Color warmFill = rgb(1.0, 0.95, 0.90);

    public readonly Canvas canvas;
    public readonly R bounds;
    readonly double H;
    Canvas cible;
    /// Les mêmes tracés, rejouables dans un PDF (repère de conception, y vers le bas).
    public readonly List<Action<XGraphics>> pdf = [];
    /// Les mêmes tracés en entités DXF (repère de conception, y vers le haut), pour l'export AutoCAD de n'importe quel dessin.
    readonly List<string> dxf = [];

    /// Couleur AutoCAD (ACI) la plus proche : noir/gris, rouge, orange, jaune, vert, cyan, bleu, magenta.
    static int Aci(Color c)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
        if (max - min < 0.15) return max > 0.6 ? 8 : 7;
        double h = max == r ? 60 * (((g - b) / (max - min) + 6) % 6) : max == g ? 60 * ((b - r) / (max - min) + 2) : 60 * ((r - g) / (max - min) + 4);
        return h < 15 || h >= 330 ? 1 : h < 45 ? 30 : h < 70 ? 2 : h < 160 ? 3 : h < 200 ? 4 : h < 260 ? 5 : 6;
    }
    static string N(double v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    static string TexteDxf(string s) => string.Concat(s.Select(ch => ch < 128 ? ch.ToString() : $"\\U+{(int)ch:X4}"));
    void DxfPoly(IList<P> pts, bool close, Color c)
    {
        var o = new System.Text.StringBuilder($"0\nPOLYLINE\n8\n0\n62\n{Aci(c)}\n66\n1\n70\n{(close ? 1 : 0)}\n");
        foreach (var p in pts) o.Append($"0\nVERTEX\n8\n0\n10\n{N(p.x)}\n20\n{N(p.y)}\n");
        o.Append("0\nSEQEND\n8\n0\n");
        dxf.Add(o.ToString());
    }
    void DxfSolid(IList<P> pts, Color c)
    {
        // SOLID : 3 ou 4 sommets, le 3e et le 4e croisés (convention DXF)
        P a = pts[0], b = pts[1], d = pts[2], e = pts.Count > 3 ? pts[3] : pts[2];
        dxf.Add($"0\nSOLID\n8\n0\n62\n{Aci(c)}\n10\n{N(a.x)}\n20\n{N(a.y)}\n11\n{N(b.x)}\n21\n{N(b.y)}\n12\n{N(e.x)}\n22\n{N(e.y)}\n13\n{N(d.x)}\n23\n{N(d.y)}\n");
    }

    /// Fichier DXF (R12) du dessin : un calque, couleurs proches de l'écran, textes avec accents (\U+).
    public string Dxf()
    {
        var o = new System.Text.StringBuilder();
        o.Append($"0\nSECTION\n2\nHEADER\n9\n$ACADVER\n1\nAC1009\n9\n$EXTMIN\n10\n0\n20\n0\n9\n$EXTMAX\n10\n{N(bounds.width)}\n20\n{N(bounds.height)}\n0\nENDSEC\n");
        o.Append("0\nSECTION\n2\nENTITIES\n");
        foreach (var e in dxf) o.Append(e);
        o.Append("0\nENDSEC\n0\nEOF\n");
        return o.ToString();
    }

    public Sk(double width, double height)
    {
        H = height;
        bounds = new R(0, 0, width, height);
        canvas = new Canvas { Width = width, Height = height, Background = new SolidColorBrush(white) };
        cible = canvas;
    }

    static SolidColorBrush B(Color c) => new(c);
    static XColor XC(Color c) => XColor.FromArgb(c.A, c.R, c.G, c.B);
    static XPen? Plume(Color? stroke, double w, double[]? dash)
    {
        if (stroke == null || !(w > 0)) return null;
        var p = new XPen(XC(stroke.Value), w) { LineJoin = XLineJoin.Round };
        if (dash != null && dash.Length > 0) p.DashPattern = dash.Select(x => x / w).ToArray();
        return p;
    }
    static XBrush? Fond(Color? fill) => fill == null ? null : new XSolidBrush(XC(fill.Value));
    WPoint W(P p) => new(p.x, H - p.y);

    void Trait(Shape s, Color? stroke, double w, double[]? dash)
    {
        if (stroke == null) return;
        s.Stroke = B(stroke.Value);
        s.StrokeThickness = w;
        s.StrokeLineJoin = PenLineJoin.Round;
        if (dash != null && dash.Length > 0 && w > 0)
        {
            var d = new DoubleCollection();
            foreach (var x in dash) d.Add(x / w);   // XAML compte les tirets en multiples de l'épaisseur
            s.StrokeDashArray = d;
        }
    }

    /// Dessine `dessin` en le limitant au rectangle `r`.
    public void clip(R r, Action dessin)
    {
        var sous = new Canvas { Width = canvas.Width, Height = H, Clip = new RectangleGeometry { Rect = new WRect(r.minX, H - r.maxY, Math.Max(0, r.width), Math.Max(0, r.height)) } };
        cible.Children.Add(sous);
        var avant = cible;
        cible = sous;
        XGraphicsState? etat = null;
        pdf.Add(g => { etat = g.Save(); g.IntersectClip(new XRect(r.minX, H - r.maxY, Math.Max(0, r.width), Math.Max(0, r.height))); });
        try { dessin(); } finally { cible = avant; pdf.Add(g => { if (etat != null) g.Restore(etat); }); }
    }

    public void line(P a, P b, Color? c = null, double w = 0.8, double[]? dash = null)
    {
        var l = new Line { X1 = a.x, Y1 = H - a.y, X2 = b.x, Y2 = H - b.y };
        Trait(l, c ?? ink, w, dash);
        cible.Children.Add(l);
        pdf.Add(g => { var pen = Plume(c ?? ink, w, dash); if (pen != null) g.DrawLine(pen, a.x, H - a.y, b.x, H - b.y); });
        dxf.Add($"0\nLINE\n8\n0\n62\n{Aci(c ?? ink)}\n10\n{N(a.x)}\n20\n{N(a.y)}\n11\n{N(b.x)}\n21\n{N(b.y)}\n");
    }

    /// Ligne brisée ou contour. `stroke` nul : pas de trait.
    public void path(IEnumerable<P> points, Color? stroke, bool close = false, Color? fill = null, double w = 0.8, double[]? dash = null)
    {
        var pts = points.Where(p => double.IsFinite(p.x) && double.IsFinite(p.y)).ToList();
        if (pts.Count < 2) return;
        var col = new PointCollection();
        foreach (var p in pts) col.Add(W(p));
        Shape s = close ? new Polygon { Points = col } : new Polyline { Points = col };
        if (fill != null) s.Fill = B(fill.Value);
        Trait(s, stroke, w, dash);
        cible.Children.Add(s);
        pdf.Add(g =>
        {
            var xp = pts.Select(p => new XPoint(p.x, H - p.y)).ToArray();
            var brush = Fond(fill); var pen = Plume(stroke, w, dash);
            if (brush != null && xp.Length >= 3) g.DrawPolygon(brush, xp, XFillMode.Alternate);
            if (pen != null) { if (close) g.DrawPolygon(pen, xp); else g.DrawLines(pen, xp); }
        });
        if (stroke != null) DxfPoly(pts, close, stroke.Value);
        else if (fill != null && close && pts.Count is 3 or 4) DxfSolid(pts, fill.Value);   // pointes de flèche, petits pleins
    }

    /// PDFsharp exige un flux dont le tampon est lisible (sinon UnauthorizedAccessException).
    static MemoryStream Flux(byte[] d) => new(d, 0, d.Length, false, true);

    /// Image (PNG ou JPEG, ex. logo) centrée dans `r` en gardant ses proportions. Image illisible : rien n'est dessiné.
    public void image(byte[] donnees, R r)
    {
        if (!(r.width > 0) || !(r.height > 0) || donnees.Length == 0) return;
        double lx, ly;
        try { using var x = XImage.FromStream(Flux(donnees)); lx = x.PixelWidth; ly = x.PixelHeight; }
        catch (Exception) { return; }
        double k = Math.Min(r.width / lx, r.height / ly), w = lx * k, h = ly * k;
        var zone = new R(r.midX - w / 2, r.midY - h / 2, w, h);
        var bmp = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage();
        try { bmp.SetSource(new MemoryStream(donnees).AsRandomAccessStream()); } catch (Exception) { }
        var img = new Image { Source = bmp, Width = w, Height = h, Stretch = Stretch.Uniform };
        Canvas.SetLeft(img, zone.minX); Canvas.SetTop(img, H - zone.maxY);
        cible.Children.Add(img);
        // Pas de « using » : PDFsharp lit l'image à l'enregistrement du document, après ce tracé.
        pdf.Add(g => g.DrawImage(XImage.FromStream(Flux(donnees)), zone.minX, H - zone.maxY, w, h));
    }

    public void rect(R r, Color? fill, Color? stroke, double w = 0.8, double radius = 0)
    {
        if (!(r.width > 0) || !(r.height > 0)) return;
        var s = new Rectangle { Width = r.width, Height = r.height, RadiusX = radius, RadiusY = radius };
        if (fill != null) s.Fill = B(fill.Value);
        Trait(s, stroke, w, null);
        Canvas.SetLeft(s, r.minX); Canvas.SetTop(s, H - r.maxY);
        cible.Children.Add(s);
        pdf.Add(g =>
        {
            var brush = Fond(fill); var pen = Plume(stroke, w, null);
            if (brush == null && pen == null) return;
            if (radius > 0)
            {
                if (brush != null) g.DrawRoundedRectangle(brush, r.minX, H - r.maxY, r.width, r.height, 2 * radius, 2 * radius);
                if (pen != null) g.DrawRoundedRectangle(pen, r.minX, H - r.maxY, r.width, r.height, 2 * radius, 2 * radius);
            }
            else
            {
                if (brush != null) g.DrawRectangle(brush, r.minX, H - r.maxY, r.width, r.height);
                if (pen != null) g.DrawRectangle(pen, r.minX, H - r.maxY, r.width, r.height);
            }
        });
        // DXF : contour seulement (les fonds pleins encombreraient le plan)
        if (stroke != null && w > 0) DxfPoly(r.corners, true, stroke.Value);
        // Plein sans contour (barres de graphique…) : aplat SOLID, sauf fond blanc ou fond qui couvre presque tout le dessin
        else if (fill is Color fc && Math.Min(fc.R, Math.Min(fc.G, fc.B)) < 235 && r.width * r.height < 0.6 * bounds.width * bounds.height)
            DxfSolid([r.corners[0], r.corners[1], r.corners[2], r.corners[3]], fc);
    }

    public void circle(P c, double r, Color? fill, Color? stroke, double w = 0.8)
    {
        if (!(r > 0)) return;
        var s = new Ellipse { Width = 2 * r, Height = 2 * r };
        if (fill != null) s.Fill = B(fill.Value);
        Trait(s, stroke, w, null);
        Canvas.SetLeft(s, c.x - r); Canvas.SetTop(s, H - c.y - r);
        cible.Children.Add(s);
        pdf.Add(g =>
        {
            var brush = Fond(fill); var pen = Plume(stroke, w, null);
            if (brush != null) g.DrawEllipse(brush, c.x - r, H - c.y - r, 2 * r, 2 * r);
            if (pen != null) g.DrawEllipse(pen, c.x - r, H - c.y - r, 2 * r, 2 * r);
        });
        if ((stroke ?? fill) is Color cc) dxf.Add($"0\nCIRCLE\n8\n0\n62\n{Aci(cc)}\n10\n{N(c.x)}\n20\n{N(c.y)}\n40\n{N(r)}\n");
    }

    static TextBlock Bloc(string s, double size, bool bold, Color color)
    {
        var t = new TextBlock { Text = s, FontSize = size, Foreground = B(color), TextWrapping = TextWrapping.NoWrap };
        if (bold) t.FontWeight = FontWeights.SemiBold;
        return t;
    }

    public static WSize textSize(string s, double size = 8, bool bold = false)
    {
        var t = Bloc(s, size, bold, ink);
        t.Measure(new WSize(double.PositiveInfinity, double.PositiveInfinity));
        return t.DesiredSize;
    }

    /// Texte ancré en `p`. `angle` en degrés, sens trigonométrique, autour du point d'ancrage.
    public void text(string s, P p, double size = 8, Color? color = null, bool bold = false, HA h = HA.left, VA v = VA.bottom, double angle = 0, Color? bg = null)
    {
        if (s.Length == 0) return;
        FrameworkElement e = Bloc(s, size, bold, color ?? ink);
        if (bg != null) e = new Border { Background = B(bg.Value), CornerRadius = new CornerRadius(2), Padding = new Thickness(2, 0, 2, 0), Child = e };
        e.Measure(new WSize(double.PositiveInfinity, double.PositiveInfinity));
        var sz = e.DesiredSize;
        double ox = h == HA.center ? -sz.Width / 2 : h == HA.right ? -sz.Width : 0;
        double oy = v == VA.middle ? -sz.Height / 2 : v == VA.top ? 0 : -sz.Height;
        Canvas.SetLeft(e, p.x + ox); Canvas.SetTop(e, H - p.y + oy);
        if (angle != 0) e.RenderTransform = new RotateTransform { Angle = -angle, CenterX = -ox, CenterY = -oy };
        cible.Children.Add(e);
        pdf.Add(g =>
        {
            var font = PdfFonts.Get(size, bold);
            var m = g.MeasureString(s, font);
            double ht = size * 1.3;
            double px = h == HA.center ? -m.Width / 2 : h == HA.right ? -m.Width : 0;
            double py = v == VA.middle ? -ht / 2 : v == VA.top ? 0 : -ht;
            var etat = g.Save();
            g.TranslateTransform(p.x, H - p.y);
            if (angle != 0) g.RotateTransform(-angle);
            if (bg != null) g.DrawRoundedRectangle(new XSolidBrush(XC(bg.Value)), px - 2, py, m.Width + 4, ht, 4, 4);
            g.DrawString(s, font, new XSolidBrush(XC(color ?? ink)), px, py + ht * 0.78);
            g.Restore(etat);
        });
        // DXF : hauteur des majuscules ≈ 0,7 × la taille ; ancrage horizontal (72) et vertical (73) repris de l'écran
        int ha = h == HA.center ? 1 : h == HA.right ? 2 : 0, va = v == VA.middle ? 2 : v == VA.top ? 3 : 1;
        dxf.Add($"0\nTEXT\n8\n0\n62\n{Aci(color ?? ink)}\n10\n{N(p.x)}\n20\n{N(p.y)}\n40\n{N(size * 0.7)}\n1\n{TexteDxf(s)}\n50\n{N(angle)}\n72\n{ha}\n11\n{N(p.x)}\n21\n{N(p.y)}\n73\n{va}\n");
    }

    /// Texte tronqué par « … » pour tenir dans `maxWidth`.
    public static string fitted(string s, double maxWidth, double size = 8, bool bold = false)
    {
        if (textSize(s, size, bold).Width <= maxWidth) return s;
        var t = s;
        while (t.Length > 3 && textSize(t + "…", size, bold).Width > maxWidth) t = t[..^1];
        return t.Trim() + "…";
    }

    /// Flèche de `a` vers `b` (pointe en `b`).
    public void arrow(P a, P b, Color? c = null, double w = 1, double head = 5.5)
    {
        var col = c ?? ink;
        double ang = Math.Atan2(b.y - a.y, b.x - a.x);
        line(a, new P(b.x - head * 0.8 * Math.Cos(ang), b.y - head * 0.8 * Math.Sin(ang)), col, w);
        path([b, new P(b.x - head * Math.Cos(ang - 0.38), b.y - head * Math.Sin(ang - 0.38)),
              new P(b.x - head * Math.Cos(ang + 0.38), b.y - head * Math.Sin(ang + 0.38))], null, close: true, fill: col);
    }

    /// Cote horizontale entre x1 et x2.
    public void dimH(double x1, double x2, double y, string label, Color? c = null, double size = 7.5, bool below = false)
    {
        var col = c ?? soft;
        line(new P(x1, y), new P(x2, y), col, 0.5);
        foreach (var x in new[] { x1, x2 })
        {
            line(new P(x, y - 3.5), new P(x, y + 3.5), col, 0.5);
            line(new P(x - 2, y - 2), new P(x + 2, y + 2), col, 0.9);
        }
        text(label, new P((x1 + x2) / 2, below ? y - 2.5 : y + 2), size, col, h: HA.center, v: below ? VA.top : VA.bottom);
    }

    /// Cote verticale entre y1 et y2. Le libellé est écrit verticalement.
    public void dimV(double y1, double y2, double x, string label, Color? c = null, double size = 7.5, bool left = true)
    {
        var col = c ?? soft;
        line(new P(x, y1), new P(x, y2), col, 0.5);
        foreach (var y in new[] { y1, y2 })
        {
            line(new P(x - 3.5, y), new P(x + 3.5, y), col, 0.5);
            line(new P(x - 2, y - 2), new P(x + 2, y + 2), col, 0.9);
        }
        text(label, new P(left ? x - 2.5 : x + 2.5 + size, (y1 + y2) / 2), size, col, h: HA.center, v: VA.bottom, angle: 90);
    }

    /// Hachures à 45° limitées au rectangle.
    public void hatch(R r, double spacing = 5, Color? c = null, double w = 0.35, bool rising = true)
        => hatchIn(r.corners, spacing, c, w, rising);

    /// Hachures limitées à un contour quelconque (les traits sont coupés au contour par le calcul).
    public void hatchIn(IList<P> poly, double spacing = 5, Color? c = null, double w = 0.35, bool rising = true)
    {
        if (poly.Count < 3) return;
        var col = c ?? soft;
        double x0 = poly.Min(p => p.x), x1 = poly.Max(p => p.x), y0 = poly.Min(p => p.y), y1 = poly.Max(p => p.y);
        double h = y1 - y0;
        if (!(h > 0) || !(x1 > x0)) return;
        spacing = Math.Max(0.5, spacing);
        for (double x = x0 - h; x < x1; x += spacing)
        {
            P a = rising ? new(x, y0) : new(x, y1), b = rising ? new(x + h, y1) : new(x + h, y0);
            var ts = new List<double>();
            for (int k = 0; k < poly.Count; k++)
            {
                P q = poly[k], e = poly[(k + 1) % poly.Count];
                double dx = b.x - a.x, dy = b.y - a.y, ex = e.x - q.x, ey = e.y - q.y;
                double det = dx * ey - dy * ex;
                if (Math.Abs(det) < 1e-12) continue;
                double t = ((q.x - a.x) * ey - (q.y - a.y) * ex) / det;
                double u = ((q.x - a.x) * dy - (q.y - a.y) * dx) / det;
                if (u >= 0 && u < 1 && t >= 0 && t <= 1) ts.Add(t);
            }
            ts.Sort();
            for (int k = 0; k + 1 < ts.Count; k += 2)
                line(new P(a.x + (b.x - a.x) * ts[k], a.y + (b.y - a.y) * ts[k]), new P(a.x + (b.x - a.x) * ts[k + 1], a.y + (b.y - a.y) * ts[k + 1]), col, w);
        }
    }

    // MARK: Matériaux (coupes de parois)

    public static Mat matFrom(string name)
    {
        var n = name.ToLowerInvariant();
        bool has(params string[] keys) => keys.Any(n.Contains);
        if (has("pare-vapeur", "frein-vapeur")) return Mat.membrane;
        if (has("laine", "polyst", "pse", "xps", "polyur", "mousse", "ouate", "chanvre", "liège", "liege", "fibre de bois", "pu/pir", "isolant")) return Mat.insulation;
        if (has("alu", "acier", "tôle", "tole", "métal", "metal")) return Mat.metal;
        if (has("bitume")) return Mat.bitumen;
        if (has("brique", "parpaing", "pierre", "granite", "pavage", "cellulaire")) return Mat.masonry;
        if (has("béton", "beton", "dalle", "chape", "chappe", "mortier", "ciment")) return Mat.concrete;
        if (has("bois", "osb")) return Mat.wood;
        if (has("plâtre", "platre", "ba13", "enduit")) return Mat.plaster;
        if (has("verre")) return Mat.glass;
        return Mat.generic;
    }

    /// Remplit une bande verticale avec le motif du matériau.
    public void material(Mat k, R r)
    {
        switch (k)
        {
            case Mat.insulation:
                rect(r, rgb(1.0, 0.93, 0.62), null);
                if (r.width >= 5)
                {
                    double step = Math.Max(4, Math.Min(r.width * 0.9, 9));
                    var pts = new List<P>();
                    int n = 0;
                    for (double y = r.minY; y <= r.maxY + step; y += step, n++)
                        pts.Add(new P(n % 2 == 0 ? r.minX + 1 : r.maxX - 1, Math.Min(y, r.maxY)));
                    path(pts, rgb(0.78, 0.58, 0.10), w: 0.5);
                }
                break;
            case Mat.metal: rect(r, gray(0.32), null); break;
            case Mat.concrete: rect(r, gray(0.84), null); hatch(r, 6, gray(0.55)); break;
            case Mat.masonry:
                rect(r, rgb(0.93, 0.82, 0.74), null);
                hatch(r, 7, rgb(0.62, 0.40, 0.30));
                hatch(r, 7, rgb(0.62, 0.40, 0.30), rising: false);
                break;
            case Mat.wood: rect(r, rgb(0.89, 0.75, 0.54), null); hatch(r, 4, rgb(0.60, 0.42, 0.20), rising: false); break;
            case Mat.plaster: rect(r, gray(0.95), null); break;
            case Mat.bitumen: rect(r, gray(0.10), null); break;
            case Mat.glass: rect(r, rgb(0.72, 0.88, 0.95), null); break;
            case Mat.membrane: rect(r, rgb(0.85, 0.25, 0.25), null); break;
            default: rect(r, gray(0.88), null); break;
        }
        rect(r, null, ink, 0.4);
    }

    /// Largeurs d'affichage de couches : proportionnelles à l'épaisseur, avec un minimum lisible.
    public static List<double> layerWidths(IList<double> e, double total, double minShare = 0.045)
    {
        double sum = e.Sum();
        if (!(sum > 0)) return e.Select(_ => total / Math.Max(1, e.Count)).ToList();
        var raw = e.Select(x => Math.Max(x / sum, minShare)).ToList();
        double s = raw.Sum();
        return raw.Select(x => x / s * total).ToList();
    }
}

/// Polices du PDF (Segoe UI de Windows, incorporée dans le fichier pour garder les lettres grecques et les signes).
static class PdfFonts
{
    static readonly Dictionary<(double, bool), XFont> cache = new();
    static PdfFonts() { try { PdfSharp.Fonts.GlobalFontSettings.FontResolver ??= new Polices(); } catch { } }

    /// Donne à PDFsharp les fichiers de police de Windows (Segoe UI, sinon Arial).
    sealed class Polices : PdfSharp.Fonts.IFontResolver
    {
        static readonly string dossier = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        static string Fichier(bool gras)
        {
            foreach (var nom in gras ? new[] { "segoeuib.ttf", "arialbd.ttf" } : new[] { "segoeui.ttf", "arial.ttf" })
                if (File.Exists(System.IO.Path.Combine(dossier, nom))) return nom;
            return gras ? "arialbd.ttf" : "arial.ttf";
        }
        public PdfSharp.Fonts.FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic) => new(Fichier(isBold));
        public byte[]? GetFont(string faceName) => File.ReadAllBytes(System.IO.Path.Combine(dossier, faceName));
    }
    public static XFont Get(double size, bool bold = false)
    {
        if (!cache.TryGetValue((size, bold), out var f))
            cache[(size, bold)] = f = new XFont("Segoe UI", Math.Max(1, size), bold ? XFontStyleEx.Bold : XFontStyleEx.Regular);
        return f;
    }
}
