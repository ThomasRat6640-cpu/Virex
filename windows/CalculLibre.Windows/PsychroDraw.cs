// Tracé du diagramme de l'air humide (Carrier). Portage du rendu Mac (Sources/CalculLibre/Core/Psychro.swift).
// Les relations psychrométriques viennent du cœur (Psy) : ici, uniquement du dessin.
using CalculLibre.Core;
using Color = global::Windows.UI.Color;

namespace CalculLibre.Windows;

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
        string rosee = hr >= 99.5 ? "" : $" — rosée {Fmt.n(Psy.tRosee(w, c.pressure), 1)} °C";
        return $"{pt.label} : {Fmt.n(pt.t, 1)} °C — HR {Fmt.n(hr, 0)} % — W {Fmt.n(pt.w, 2)} g/kg — h {Fmt.n(Psy.h(pt.t, w), 1)} kJ/kg{rosee}";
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
        foreach (var ww in Pas(0, wMax, dw * (wMax > 30 ? 2 : 1))) sk.text(Fmt.n(ww, 0), new P(plot.maxX + 3, Y(ww) - 3), 6.5, ink);
        sk.text("Température sèche (°C)", new P(plot.midX, rect.minY + 6), 7.5, ink, bold: true, h: HA.center);
        sk.text("Humidité absolue W (g/kg air sec)", new P(rect.maxX - 8, plot.midY), 7.5, ink, bold: true, h: HA.center, angle: 90);

        // Étiquettes HR (bord droit ou sortie par le haut)
        double lastTopX = -1000;
        foreach (var hr in Pas(10, 100, 10))
        {
            double tt = t1;
            if (Psy.w(tt, hr, p) * 1000 > wMax)
            {
                double lo = t0, hi = t1;
                for (int k = 0; k < 40; k++) { double m = (lo + hi) / 2; if (Psy.w(m, hr, p) * 1000 < wMax) lo = m; else hi = m; }
                tt = lo;
                if (!(Math.Abs(X(tt) - lastTopX) > 26)) continue;
                lastTopX = X(tt);
                sk.text($"{Fmt.n(hr, 0)} %", new P(X(tt) - 2, plot.maxY + 2), 6, rh, h: HA.center);
            }
            else sk.text($"{Fmt.n(hr, 0)} %", new P(X(tt) - 2, Y(Psy.w(tt, hr, p) * 1000) + 1), 6, rh, h: HA.right);
        }
        // Étiquettes d'enthalpie le long de la saturation
        foreach (var hh in Pas(Math.Ceiling(hMin / 20) * 20, hMax, 20))
        {
            double tsat = Psy.tSatH(hh, p), wsat = Psy.wSat(tsat, p) * 1000;
            if (!(wsat < wMax * 0.97 && tsat > t0 + 1)) continue;
            sk.text(Fmt.n(Math.Abs(hh) < 0.5 ? 0 : hh, 0), new P(X(tsat) - 3, Y(wsat) + 2), 6, hC, h: HA.right);
        }
        sk.text("h (kJ/kg)", new P(plot.minX + 4, plot.maxY - 10), 6.5, hC, bold: true);
        sk.text("— HR   — h   ··· v (m³/kg)", new P(plot.minX + 4, plot.maxY - 19), 6, Sk.gray(0.4));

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
            if (s.label.Length > 0) sk.text(s.label, new P((pa.x + pb.x) / 2 + 4, (pa.y + pb.y) / 2 + 3), 6.5, col);
        }
        // Points
        for (int k = 0; k < c.points.Count; k++)
        {
            var pt = c.points[k];
            var pc = new P(X(pt.t), Y(pt.w));
            if (!plot.insetBy(-2, -2).contains(pc)) continue;
            var col = pointColors[k % pointColors.Length];
            sk.circle(pc, 3.2, col, Sk.white, 0.8);
            sk.text(pt.label, new P(pc.x + 5, pc.y + 3), 8, col, bold: true);
        }
    }
}
