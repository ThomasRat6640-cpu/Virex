// Dessin d'un schéma P&ID : tuyaux (ponts aux croisements, flèche de sens) et symboles (SymbolKind.primitives).
// Portage de SchemaRenderer côté Mac (Sources/Virex/Core/Schema.swift). Le schéma et ses calculs viennent du cœur.
using Virex.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Color = global::Windows.UI.Color;

namespace Virex.Windows;

static class PidDraw
{
    static readonly SymbolKind[] fondBlanc =
    [
        SymbolKind.chaudiere, SymbolKind.pac, SymbolKind.ballon, SymbolKind.echangeur, SymbolKind.radiateur, SymbolKind.regulateur,
        SymbolKind.condenseur, SymbolKind.evaporateur, SymbolKind.bouteilleMelange, SymbolKind.vase,
    ];

    static Color Couleur(PipeRole r) => r.rgb.Count >= 3 ? Sk.rgb(r.rgb[0], r.rgb[1], r.rgb[2]) : Sk.ink;

    /// Le dessin seul (pour l'écran ou pour le PDF).
    public static Sk Sketch(Schema s, PidCalc.SchemaResults? results = null, double designWidth = 900)
    {
        var b = SchemaGeo.bounds(s).insetBy(-10, -10);
        double aspect = Math.Max(1.1, Math.Min(2.4, b.width / Math.Max(b.height, 1)));
        var sk = new Sk(designWidth, Math.Round(designWidth / aspect));
        try { Draw(sk, sk.bounds, s, results); } catch (Exception) { }
        return sk;
    }

    /// Plan : le schéma dans un cadre, avec le cartouche en bas à droite. Le contenu du cartouche vient du cœur
    /// (DXFExport.cartouche), le même que dans l'export AutoCAD. `modele` : cartouche personnalisé, nul = standard.
    /// `hauteur` : hauteur imposée (feuille) ; sinon elle suit les proportions du schéma.
    public static Sk Plan(Schema s, PidCalc.SchemaResults? results, CartoucheModele? modele, string format = "Note de calcul", double designWidth = 900, double? hauteur = null, byte[]? logo = null)
    {
        var b = SchemaGeo.bounds(s).insetBy(-10, -10);
        double aspect = Math.Max(1.1, Math.Min(2.4, b.width / Math.Max(b.height, 1)));
        double u = Math.Max(0.6, Math.Min(1.4, designWidth / 520));
        if (modele?.visible == false)
        {
            // Sans cartouche : le schéma seul, sans cadre
            var nu = new Sk(designWidth, hauteur ?? Math.Round(designWidth / aspect));
            try { Draw(nu, nu.bounds, s, results); } catch (Exception) { }
            return nu;
        }
        var sk = new Sk(designWidth, hauteur ?? Math.Round(designWidth / aspect + 4 * 14 * u + 14));
        try
        {
            var zone = Cartouche(sk, sk.bounds.insetBy(3, 3), DXFExport.cartouche(s, format: format, modele: modele), logo);
            Draw(sk, zone, s, results);
        }
        catch (Exception) { }
        return sk;
    }

    /// Cadre et cartouche du plan (même disposition que sur le Mac). Renvoie la zone laissée au dessin.
    static R Cartouche(Sk sk, R r, (string titre, List<string> objet, List<(string titre, string valeur)> cases) c, byte[]? logo = null)
    {
        double u = Math.Max(0.6, Math.Min(1.4, r.width / 520));
        double w = Math.Min(r.width, 300 * u), rang = 14 * u, h = 4 * rang;
        var box = new R(r.maxX - w, r.minY, w, h);
        sk.rect(r, null, Sk.ink, 0.8);
        sk.rect(box, Sk.white, Sk.ink, 0.8);
        sk.line(new P(r.minX, box.maxY), new P(box.minX, box.maxY), Sk.ink, 0.8);
        for (int k = 1; k <= 3; k++) sk.line(new P(box.minX, box.minY + k * rang), new P(box.maxX, box.minY + k * rang), Sk.ink, 0.5);
        // Logo : case Ã  gauche du titre et de l'objet (2 rangÃ©es) ; le texte se centre dans la place restante.
        double gauche = 0;
        if (logo is { Length: > 0 })
        {
            gauche = 2 * rang * 1.6;
            sk.line(new P(box.minX + gauche, box.minY + 2 * rang), new P(box.minX + gauche, box.maxY), Sk.ink, 0.5);
            sk.image(logo, new R(box.minX, box.minY + 2 * rang, gauche, 2 * rang).insetBy(2 * u, 2 * u));
        }
        double cx = box.midX + gauche / 2, lt = w - gauche - 8 * u;
        sk.text(Sk.fitted(c.titre, lt, 7 * u, true), new P(cx, box.maxY - rang / 2), 7 * u, Sk.ink, bold: true, h: HA.center, v: VA.middle);
        double to = (c.objet.Count > 1 ? 4.6 : 6) * u;
        sk.text(Sk.fitted(string.Join(" ", c.objet), lt, to), new P(cx, box.maxY - 1.5 * rang), to, Sk.ink, h: HA.center, v: VA.middle);
        double cw = w / 4;
        for (int k = 0; k < c.cases.Count && k < 8; k++)
        {
            double x = box.minX + (k % 4) * cw, y = box.minY + (k < 4 ? rang : 0);
            if (k % 4 > 0) sk.line(new P(x, y), new P(x, y + rang), Sk.ink, 0.5);
            sk.text(Sk.fitted(c.cases[k].titre, cw - 4 * u, 3.2 * u), new P(x + 2 * u, y + rang - 0.8 * u), 3.2 * u, Sk.soft, v: VA.top);
            string v = c.cases[k].valeur;
            double tv = (v.Length > 16 ? 4 : 5.2) * u;
            sk.text(Sk.fitted(v, cw - 4 * u, tv, true), new P(x + 2 * u, y + 0.8 * u), tv, Sk.ink, bold: true);
        }
        return new R(r.minX + 4, box.maxY + 4, r.width - 8, r.height - h - 8);
    }

    /// Vue du schéma, ajustée à la largeur disponible.
    public static FrameworkElement View(Schema s, PidCalc.SchemaResults? results = null, double designWidth = 900, double maxWidth = 1100)
        => Vue(Sketch(s, results, designWidth), maxWidth);

    /// Vue d'un dessin déjà fait (schéma seul ou plan avec cartouche).
    public static FrameworkElement Vue(Sk sk, double maxWidth = 1100)
    {
        return new Border
        {
            Background = new SolidColorBrush(Sk.white),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(4),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Child = new Viewbox { Child = sk.canvas, Stretch = Stretch.Uniform, MaxWidth = maxWidth },
        };
    }

    /// Dessine le schéma entier, centré dans `rect`.
    public static void Draw(Sk sk, R rect, Schema s, PidCalc.SchemaResults? results = null)
    {
        var b = SchemaGeo.bounds(s).insetBy(-10, -10);
        double scale = Math.Min(Math.Min(rect.width / b.width, rect.height / b.height), 1.6);
        double ox = b.midX - rect.width / 2 / scale, oy = b.midY - rect.height / 2 / scale;
        P T(CGPoint q) => new(rect.minX + (q.x - ox) * scale, rect.minY + (q.y - oy) * scale);
        double k = Math.Max(scale, 0.6);

        // Tuyaux : ponts aux croisements, flèche de sens sur chaque branche
        var routes = s.pipes.Select(pp => (pp, pts: SchemaGeo.route(s, pp).Select(T).ToList())).ToList();
        var verticales = new List<(string id, double x, double y0, double y1)>();
        foreach (var (pp, pts) in routes)
        {
            if (pp.role == PipeRole.signal || pts.Count < 2) continue;
            for (int i = 0; i < pts.Count - 1; i++)
                if (Math.Abs(pts[i].x - pts[i + 1].x) < 0.5)
                    verticales.Add((pp.id, pts[i].x, Math.Min(pts[i].y, pts[i + 1].y), Math.Max(pts[i].y, pts[i + 1].y)));
        }
        double rPont = 3.5 * k;
        foreach (var (pp, pts) in routes)
        {
            if (pts.Count < 2) continue;
            var col = Couleur(pp.role);
            double w = (pp.role == PipeRole.signal ? 0.8 : 1.6) * k;
            if (pp.role == PipeRole.signal) { sk.path(pts, col, w: w, dash: [4, 3]); continue; }
            var trace = new List<P> { pts[0] };
            for (int i = 0; i < pts.Count - 1; i++)
            {
                P a = pts[i], bb = pts[i + 1];
                if (Math.Abs(a.y - bb.y) < 0.5 && Math.Abs(a.x - bb.x) > 4 * rPont)
                {
                    double sens = bb.x > a.x ? 1 : -1;
                    var xs = verticales.Where(v => v.id != pp.id && v.x > Math.Min(a.x, bb.x) + rPont * 1.5 && v.x < Math.Max(a.x, bb.x) - rPont * 1.5 && v.y0 < a.y - 1 && v.y1 > a.y + 1)
                                       .Select(v => v.x).OrderBy(x => sens > 0 ? x : -x);
                    foreach (var xc in xs)
                        for (int j = 0; j <= 8; j++)
                        {
                            double ang = (sens > 0 ? 180 - 180.0 * j / 8 : 180.0 * j / 8) * Math.PI / 180;
                            trace.Add(new P(xc + rPont * Math.Cos(ang), a.y + rPont * Math.Sin(ang)));
                        }
                }
                trace.Add(bb);
            }
            sk.path(trace, col, w: w);

            // Flèche et libellé sur le plus long segment
            int best = 0; double len = 0;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                double l = Math.Sqrt(Math.Pow(pts[i + 1].x - pts[i].x, 2) + Math.Pow(pts[i + 1].y - pts[i].y, 2));
                if (l > len) { len = l; best = i; }
            }
            P pa = pts[best], pb = pts[best + 1];
            PidCalc.PipeResult? res = null;
            results?.pipes.TryGetValue(pp.id, out res);
            bool versB = res?.sens ?? true;
            var (p1, p2) = versB ? (pa, pb) : (pb, pa);
            var mid = new P((pa.x + pb.x) / 2, (pa.y + pb.y) / 2);
            if (len > 56 * scale && (res?.debit ?? 1) > 0)
            {
                double ang = Math.Atan2(p2.y - p1.y, p2.x - p1.x), hd = 6 * k;
                var tip = new P(mid.x + Math.Cos(ang) * hd * 0.6, mid.y + Math.Sin(ang) * hd * 0.6);
                sk.path([tip, new P(tip.x - hd * Math.Cos(ang - 0.4), tip.y - hd * Math.Sin(ang - 0.4)), new P(tip.x - hd * Math.Cos(ang + 0.4), tip.y - hd * Math.Sin(ang + 0.4))],
                        null, close: true, fill: col);
            }
            if (pp.etiquette != null && pp.etiquetteX is { } ex && pp.etiquetteY is { } ey)
            {
                // Étiquette du tronçon posée par le cœur, à une place libre (même rendu que le Mac)
                sk.text(pp.etiquette, T(new CGPoint(ex, ey)), 6 * Math.Max(scale, 0.7), Sk.ink, h: HA.center, v: VA.middle, bg: Sk.gray(1, 0.85));
            }
            else if (len > 34 * scale)
            {
                string txt = pp.label;
                if (results != null && len > 90 * scale) txt += " · " + pp.dn;
                bool vertical = Math.Abs(pa.x - pb.x) < 0.5;
                var at = vertical ? new P(mid.x + 5, mid.y - 12 * scale) : new P(mid.x + 14 * scale, mid.y + 3);
                sk.text(txt, at, 6.5 * Math.Max(scale, 0.7), Sk.ink, bg: Sk.gray(1, 0.85));
            }
        }

        // Symboles et repères
        foreach (var it in s.items)
        {
            var c = T(new CGPoint(it.x, it.y));
            Symbol(sk, it.kind, c, it.rotation, it.mirror, scale, fond: true, sansDernieres: it.sansFleche ? 2 : 0);
            if (it.kind == SymbolKind.noeud) continue;
            var e = SchemaGeo.extent(it);
            if (it.repereX is { } rx && it.repereY is { } ry)
            {
                // Repère posé par le cœur, à une place libre ; trait de rappel fin s'il est loin du symbole (comme sur Mac)
                var at = T(new CGPoint(it.x + rx, it.y + ry));
                if (Math.Abs(ry) > e.height + 50)
                    sk.line(T(new CGPoint(it.x, it.y + (ry > 0 ? e.height : -e.height))), new P(at.x, at.y - (ry > 0 ? 6 : -6) * scale), Sk.soft, 0.5);
                sk.text(Reperes.texte(it), at, 7.5 * Math.Max(scale, 0.7), Sk.ink, bold: true, h: HA.center, v: VA.middle, bg: Sk.white);
                continue;
            }
            double fs = 7.5 * Math.Max(scale, 0.7), fi = 6.5 * Math.Max(scale, 0.7);
            if (SchemaGeo.labelADroite(it))
            {
                var at = new P(c.x + (e.width + 4) * scale, c.y);
                sk.text(it.label, at, fs, Sk.ink, bold: true, v: it.info.Length == 0 ? VA.middle : VA.bottom, bg: Sk.white);
                if (it.info.Length > 0) sk.text(it.info, at, fi, Sk.soft, v: VA.top);
            }
            else
            {
                var at = new P(c.x, c.y + (e.height + 3) * scale);
                if (it.info.Length > 0) { sk.text(it.info, at, fi, Sk.soft, h: HA.center); at = new P(at.x, at.y + fi * 1.25); }
                sk.text(it.label, at, fs, Sk.ink, bold: true, h: HA.center, bg: Sk.white);
            }
        }

        // Nomenclature (détails renvoyés hors du dessin par le cœur), dans son cadre à droite : même calcul que le Mac
        if (SchemaGeo.cadreNomenclature(s) is { } n)
        {
            var lignes = Reperes.nomenclature(s);
            P a = T(new CGPoint(n.minX, n.minY)), bb2 = T(new CGPoint(n.maxX, n.maxY));
            sk.rect(new R(a.x, a.y, bb2.x - a.x, bb2.y - a.y), Sk.white, Sk.ink, 0.6);
            double y = n.maxY - 10;
            sk.text("NOMENCLATURE", T(new CGPoint(n.minX + 6, y)), 6.5 * Math.Max(scale, 0.7), Sk.ink, bold: true, v: VA.middle);
            foreach (var l in lignes) { y -= 11; sk.text(l, T(new CGPoint(n.minX + 6, y)), 6 * Math.Max(scale, 0.7), Sk.ink, v: VA.middle); }
        }
    }

    /// Un symbole, à partir de ses primitives (repère local, y vers le haut). `sansDernieres` : primitives de fin non dessinées
    /// (batterie dans un caisson de CTA : sans sa flèche d'air), comme sur le Mac.
    public static void Symbol(Sk sk, SymbolKind kind, P c, int rotation, bool mirror, double scale, bool fond = false, int sansDernieres = 0)
    {
        P T(CGPoint q) { var r = SchemaGeo.rotate(q, rotation, mirror: mirror); return new P(c.x + r.x * scale, c.y + r.y * scale); }
        double w = 1.1 * Math.Max(scale, 0.5);
        if (fond && fondBlanc.Contains(kind))
        {
            var h = kind.half;
            sk.path(new[] { new CGPoint(-h.width, -h.height), new CGPoint(h.width, -h.height), new CGPoint(h.width, h.height), new CGPoint(-h.width, h.height) }.Select(T),
                    null, close: true, fill: Sk.white);
        }
        foreach (var pr in kind.primitives.Take(Math.Max(0, kind.primitives.Count - sansDernieres)))
        {
            switch (pr.t)
            {
                case "line": sk.line(T(pr.a), T(pr.b), Sk.ink, w); break;
                case "dashed": sk.line(T(pr.a), T(pr.b), Sk.ink, w * 0.8, [2, 2]); break;
                case "poly": sk.path(pr.pts.Select(T), Sk.ink, close: pr.closed, fill: pr.filled ? Sk.ink : (pr.closed ? Sk.white : null), w: w); break;
                case "circle": sk.circle(T(pr.c), pr.r * scale, pr.filled ? Sk.ink : Sk.white, Sk.ink, w); break;
                case "arc":
                {
                    double s0 = pr.a0, s1 = pr.a1;
                    if (mirror) { s0 = 180 - pr.a1; s1 = 180 - pr.a0; }
                    s0 += rotation; s1 += rotation;
                    while (s1 < s0) s1 += 360;
                    var ctr = T(pr.c);
                    int n = Math.Max(6, (int)Math.Ceiling((s1 - s0) / 10));
                    var pts = new List<P>();
                    for (int j = 0; j <= n; j++)
                    {
                        double ang = (s0 + (s1 - s0) * j / n) * Math.PI / 180;
                        pts.Add(new P(ctr.x + pr.r * scale * Math.Cos(ang), ctr.y + pr.r * scale * Math.Sin(ang)));
                    }
                    sk.path(pts, Sk.ink, w: w);
                    break;
                }
                case "text": sk.text(pr.s, T(pr.at), pr.size * Math.Max(scale, 0.6), Sk.ink, bold: true, h: HA.center, v: VA.middle); break;
            }
        }
    }
}
