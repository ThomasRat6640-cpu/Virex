// Tracé du diagramme de l'air humide (Carrier). Portage du rendu Mac (Sources/Virex/Core/Psychro.swift).
// Les relations psychrométriques viennent du cœur (Psy) : ici, uniquement du dessin.
using Virex.Core;
using Color = global::Windows.UI.Color;

namespace Virex.Windows;

static class PsychroDraw
{
    public const double Width = 640, Height = 410;

    static readonly Color ink = Sk.gray(0.15), grid = Sk.gray(0.86);
    static readonly Color rh = Sk.rgb(0.20, 0.45, 0.75), hC = Sk.rgb(0.78, 0.45, 0.15), vC = Sk.rgb(0.35, 0.62, 0.40);
    static readonly Color[] pointColors =
    [
        Sk.rgb(0.82, 0.16, 0.20), Sk.rgb(0.10, 0.45, 0.85), Sk.rgb(0.10, 0.60, 0.35),
        Sk.rgb(0.55, 0.25, 0.75), Sk.rgb(0.90, 0.50, 0.05), Sk.rgb(0.10, 0.60, 0.65),
    ];

    static IEnumerable<double> Pas(double from, double through, double by)
    {
        int n = (int)Math.Floor((through - from) / by + 1e-9);
        for (int k = 0; k <= n; k++) yield return from + k * by;
    }

    /// Légende : une ligne par point (comme sur le Mac).
    public static List<string> Legend(PsychroChart c) => c.points.Select(pt =>
    {
        double w = pt.w / 1000, hr = Math.Min(100, Psy.hr(pt.t, w, c.pressure));
        string rosee = hr >= 99.5 ? "" : $" - rosée {Fmt.n(Psy.tRosee(w, c.pressure), 1)} °C";
        return $"{pt.label} : {Fmt.n(pt.t, 1)} °C - HR {Fmt.n(hr, 0)} % - W {HumiditeAbsolue.AvecUnite(w)} - h {Fmt.n(Psy.h(pt.t, w), 1)} kJ/kg{rosee}";
    }).ToList();

    public static void Draw(Sk sk, PsychroChart c)
    {
        var rect = sk.bounds;
        double p = c.pressure;
        var ts = c.points.Select(x => x.t).ToList(); var ws = c.points.Select(x => x.w).ToList();
        double t0 = Math.Max(Math.Min(-10, Math.Floor(((ts.Count > 0 ? ts.Min() : 0) - 5) / 5) * 5), -30);
        double t1 = Math.Min(Math.Max(45, Math.Ceiling(((ts.Count > 0 ? ts.Max() : 0) + 5) / 5) * 5), 80);
        double wMax = Math.Min(Math.Max(25, Math.Ceiling(((ws.Count > 0 ? ws.Max() : 0) + 3) / 5) * 5), 80);

        var plot = new R(rect.minX + 30, rect.minY + 30, rect.width - 76, rect.height - 44);
        double X(double t) => plot.minX + (t - t0) / (t1 - t0) * plot.width;
        double Y(double w) => plot.minY + w / wMax * plot.height;
        const double step = 0.25;
        double dw = wMax > 40 ? 5 : 2;
        double hMin = Psy.h(t0, 0), hMax = Psy.h(t1, Psy.wSat(t1, p));

        // Courbe de saturation, bornée au cadre
        var sat = new List<P>();
        for (double t = t0; t <= t1 + 1e-9; t += step) sat.Add(new P(X(t), Math.Min(Y(Psy.wSat(t, p) * 1000), plot.maxY + 2)));

        sk.clip(plot, () =>
        {
            // Zone sous la saturation
            sk.path(new[] { new P(plot.minX, plot.minY) }.Concat(sat).Append(new P(plot.maxX, plot.minY)), null, close: true, fill: Sk.rgb(0.97, 0.98, 1));
            // Quadrillage
            foreach (var tt in Pas(Math.Ceiling(t0 / 5) * 5, t1, 5)) sk.line(new P(X(tt), plot.minY), new P(X(tt), plot.maxY), grid, 0.4);
            foreach (var ww in Pas(dw, wMax, dw)) sk.line(new P(plot.minX, Y(ww)), new P(plot.maxX, Y(ww)), grid, 0.4);
            // Zone de confort (20–26 °C, 40–60 % HR)
            if (c.comfort)
            {
                var poly = new List<P>();
                foreach (var tt in Pas(20, 26, 0.5)) poly.Add(new P(X(tt), Y(Psy.w(tt, 40, p) * 1000)));
                foreach (var tt in Pas(20, 26, 0.5).Reverse()) poly.Add(new P(X(tt), Y(Psy.w(tt, 60, p) * 1000)));
                sk.path(poly, null, close: true, fill: Sk.rgb(0.2, 0.7, 0.35, 0.16));
            }
            // Isenthalpes tous les 10 kJ/kg
            foreach (var hh in Pas(Math.Ceiling(hMin / 10) * 10, hMax, 10))
            {
                double tsat = Psy.tSatH(hh, p), wsat = Psy.wSat(tsat, p);
                sk.line(new P(X(tsat), Y(wsat * 1000)), new P(X(Psy.tFromH(hh, 0)), Y(0)), Sk.alpha(hC, 0.55), 0.45);
            }
            // Volumes spécifiques tous les 0,05 m³/kg
            foreach (var vv in Pas(0.75, 1.0, 0.05))
            {
                double tA = vv * p / 1000 / 0.287042 - 273.15;
                var pts = new List<P>();
                for (double tt = tA; tt >= t0 - 1; tt -= 0.5)
                {
                    double ww = (vv * p / 1000 / (0.287042 * (tt + 273.15)) - 1) / 1.607858;
                    pts.Add(new P(X(tt), Y(ww * 1000)));
                    if (ww > Psy.wSat(tt, p)) break;
                }
                sk.path(pts, Sk.alpha(vC, 0.6), w: 0.4, dash: [2, 2]);
            }
            // Courbes d'humidité relative 10 à 90 %
            foreach (var hr in Pas(10, 90, 10))
            {
                var pts = new List<P>();
                for (double tt = t0; tt <= t1 + 1e-9; tt += step) pts.Add(new P(X(tt), Y(Psy.w(tt, hr, p) * 1000)));
                sk.path(pts, Sk.alpha(rh, 0.55), w: 0.5);
            }
            // Au-dessus de la saturation : rien (zone de brouillard masquée)
            sk.path(sat.Append(new P(plot.maxX, plot.maxY + 4)).Append(new P(plot.minX, plot.maxY + 4)), null, close: true, fill: Sk.white);
            sk.path(sat, rh, w: 1.3);
        });

        // Cadre et axes
        sk.rect(plot, null, ink, 0.6);
        foreach (var tt in Pas(Math.Ceiling(t0 / 5) * 5, t1, 5)) sk.text(Fmt.n(tt, 0), new P(X(tt), plot.minY - 10), 6.5, ink, h: HA.center);
        foreach (var ww in Pas(0, wMax, dw * (wMax > 30 ? 2 : 1))) sk.text(Fmt.n(ww, 0), new P(plot.maxX + 3, Y(ww) - 3), 6.5, ink);   // axe en g d'eau/kg d'air sec (points du diagramme déjà en g/kg)
        sk.text("Température sèche (°C)", new P(plot.midX, rect.minY + 6), 7.5, ink, bold: true, h: HA.center);
        sk.text($"Humidité absolue W ({HumiditeAbsolue.Unite})", new P(rect.maxX - 8, plot.midY), 7.5, ink, bold: true, h: HA.center, angle: 90);

        // Étiquettes posées sans chevauchement : chaque texte réserve sa place ; un texte qui ne trouve pas de place libre n'est pas écrit.
        var occupe = new List<R>();
        R Boite(string s, P q, double size, HA h)
        {
            double w = s.Length * size * 0.56 + 4, ht = size * 1.35;
            double x = h == HA.center ? q.x - w / 2 : h == HA.right ? q.x - w : q.x;
            return new R(x - 1, q.y - 1, w + 2, ht + 2);
        }
        bool Libre(R r) => occupe.All(o => r.maxX < o.minX || r.minX > o.maxX || r.maxY < o.minY || r.minY > o.maxY);
        bool Poser(string s, IEnumerable<P> candidats, double size, Color col, HA h = HA.left, bool fond = false, bool gras = false, R? dans = null)
        {
            foreach (var q in candidats)
            {
                var r = Boite(s, q, size, h);
                if (dans is R d && !(r.minX >= d.minX && r.maxX <= d.maxX && r.minY >= d.minY && r.maxY <= d.maxY)) continue;
                if (!Libre(r)) continue;
                occupe.Add(r);
                sk.text(s, q, size, col, bold: gras, h: h, bg: fond ? Sk.alpha(Sk.white, 0.85) : null);
                return true;
            }
            return false;
        }

        // Places réservées : points et leurs noms, légende
        var pc0 = c.points.Select(pt => new P(X(pt.t), Y(pt.w))).ToList();
        foreach (var q in pc0) occupe.Add(new R(q.x - 5, q.y - 5, 10, 10));
        for (int k = 0; k < c.points.Count; k++)
        {
            if (!plot.insetBy(-2, -2).contains(pc0[k])) continue;
            var q = pc0[k]; var lab = c.points[k].label; var col = pointColors[k % pointColors.Length];
            Poser(lab, [new P(q.x + 7, q.y + 3), new P(q.x - 7 - lab.Length * 5, q.y + 3), new P(q.x + 7, q.y - 15), new P(q.x - 7 - lab.Length * 5, q.y - 15)], 8, col,
                  h: HA.left, gras: true);
        }
        sk.text("h (kJ/kg)", new P(plot.minX + 4, plot.maxY - 10), 6.5, hC, bold: true);
        sk.text("— HR   — h   ··· v (m³/kg)", new P(plot.minX + 4, plot.maxY - 19), 6, Sk.gray(0.4));
        occupe.Add(new R(plot.minX, plot.maxY - 22, 110, 22));

        // Étiquettes HR (bord droit ou sortie par le haut)
        foreach (var hr in Pas(10, 100, 10))
        {
            double tt = t1;
            if (Psy.w(tt, hr, p) * 1000 > wMax)
            {
                double lo = t0, hi = t1;
                for (int k = 0; k < 40; k++) { double m = (lo + hi) / 2; if (Psy.w(m, hr, p) * 1000 < wMax) lo = m; else hi = m; }
                Poser($"{Fmt.n(hr, 0)} %", [new P(X(lo) - 2, plot.maxY + 2)], 6, rh, h: HA.center);
            }
            else Poser($"{Fmt.n(hr, 0)} %", [new P(X(tt) - 2, Y(Psy.w(tt, hr, p) * 1000) + 1)], 6, rh, h: HA.right, fond: true);
        }
        // Étiquettes d'enthalpie le long de la saturation
        foreach (var hh in Pas(Math.Ceiling(hMin / 20) * 20, hMax, 20))
        {
            double tsat = Psy.tSatH(hh, p), wsat = Psy.wSat(tsat, p) * 1000;
            if (!(wsat < wMax * 0.97 && tsat > t0 + 1)) continue;
            Poser(Fmt.n(Math.Abs(hh) < 0.5 ? 0 : hh, 0), [new P(X(tsat) - 3, Y(wsat) + 2)], 6, hC, h: HA.right);
        }

        // Courbes qui passent par chaque point (calculées par le cœur), sous les évolutions
        var etiquettes = new List<(string s, List<P> pts, Color col)>();
        for (int k = 0; k < c.points.Count; k++)
        {
            var col = pointColors[k % pointColors.Length];
            foreach (var cb in PsychroCourbes.passantPar(c.points[k], p))
            {
                var pts = cb.trace.Select(q => new P(X(q.t), Y(q.w))).ToList();
                sk.clip(plot, () => sk.path(pts, Sk.alpha(col, 0.6), w: 0.55, dash: [4, 2]));
                etiquettes.Add((cb.libelle, pts, col));
            }
        }

        // Évolutions
        foreach (var s in c.segments)
        {
            if (s.from < 0 || s.to < 0 || s.from >= c.points.Count || s.to >= c.points.Count) continue;
            var a = c.points[s.from]; var b = c.points[s.to];
            P pa = new(X(a.t), Y(a.w)), pb = new(X(b.t), Y(b.w));
            var col = s.dashed ? Sk.gray(0.45) : ink;
            sk.line(pa, pb, col, s.dashed ? 0.8 : 1.6, s.dashed ? [3, 2] : null);
            double ang = Math.Atan2(pb.y - pa.y, pb.x - pa.x), len = 6;
            if (!s.dashed && Math.Sqrt(Math.Pow(pb.x - pa.x, 2) + Math.Pow(pb.y - pa.y, 2)) > 12)
            {
                var tip = new P((pa.x + pb.x) / 2 + Math.Cos(ang) * 3, (pa.y + pb.y) / 2 + Math.Sin(ang) * 3);
                sk.path([tip, new P(tip.x - len * Math.Cos(ang - 0.4), tip.y - len * Math.Sin(ang - 0.4)),
                         new P(tip.x - len * Math.Cos(ang + 0.4), tip.y - len * Math.Sin(ang + 0.4))], null, close: true, fill: col);
            }
            if (s.label.Length > 0)
            {
                var m = new P((pa.x + pb.x) / 2, (pa.y + pb.y) / 2);
                Poser(s.label, [new P(m.x + 4, m.y + 3), new P(m.x - 4, m.y + 3), new P(m.x + 4, m.y - 11)], 6.5, col,
                      h: HA.left, fond: true);
            }
        }

        // Valeurs lues sur les courbes du point : de l'extrémité vers le point, à la première place libre
        var zone = plot.insetBy(2, 2);
        foreach (var (s, pts, col) in etiquettes)
        {
            var cands = new List<P>();
            for (int i = pts.Count - 1; i >= 0; i -= Math.Max(1, pts.Count / 24))
            {
                cands.Add(new P(pts[i].x + 3, pts[i].y + 2));
                cands.Add(new P(pts[i].x - 3, pts[i].y + 2));
            }
            if (pts.Count == 2)   // droite : on essaie aussi le long du segment
                for (double u = 0.9; u >= 0.1; u -= 0.1)
                    cands.Add(new P(pts[0].x + (pts[1].x - pts[0].x) * u + 3, pts[0].y + (pts[1].y - pts[0].y) * u + 2));
            Poser(s, cands, 6, col, fond: true, dans: zone);
        }

        // Points
        for (int k = 0; k < c.points.Count; k++)
        {
            var pc = pc0[k];
            if (!plot.insetBy(-2, -2).contains(pc)) continue;
            sk.circle(pc, 3.2, pointColors[k % pointColors.Length], Sk.white, 0.8);
        }
    }
}
