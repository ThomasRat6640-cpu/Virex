// Propreté du dessin : un schéma juste peut être mal tracé. On compte ce qui gêne la lecture. Ce sont des remarques « dessin »,
// jamais des bloquants hydrauliques. Conventions : Siemens Hydronics p. 6-9, Caleffi idronics 20 §4, ONU Genève standard p. 5-6 ;
// doctrine Thomas (production à gauche, aller au-dessus, couleurs HYDRO).
namespace Virex.Core.Hydro;

public sealed record Proprete(int croisements, int croisementsSurPiquage, int tuyauxSurOrgane, int coudesExces, int diagonales, int chevauchements, int textesChevauches, int allersSousRetours)
{
    /// Note de gêne : plus elle est haute, plus le dessin est à reprendre.
    public int note => croisementsSurPiquage * 5 + tuyauxSurOrgane * 4 + diagonales * 5 + chevauchements * 3 + textesChevauches * 2 + allersSousRetours * 3 + coudesExces * 2 + croisements;
}

public static class Dessin
{
    /// Détail des défauts (pour corriger les briques) : une ligne par défaut.
    public static List<string> detail = [];

    record Seg(SchemaPipe p, double x0, double y0, double x1, double y1)
    {
        public bool h => Math.Abs(y0 - y1) < 0.5; public bool v => Math.Abs(x0 - x1) < 0.5;
        public double xmin => Math.Min(x0, x1); public double xmax => Math.Max(x0, x1); public double ymin => Math.Min(y0, y1); public double ymax => Math.Max(y0, y1);
        public double longueur => Math.Abs(x1 - x0) + Math.Abs(y1 - y0);
    }

    public static Proprete mesurer(Schema s)
    {
        var tuyaux = s.pipes.Where(p => p.role != PipeRole.signal).ToList();
        var segs = new List<Seg>(); int coudes = 0;
        foreach (var p in tuyaux)
        {
            var pts = SchemaGeo.route(s, p);
            if (pts.Count - 2 > 4) coudes++;
            for (int k = 0; k + 1 < pts.Count; k++) if (Math.Abs(pts[k].x - pts[k + 1].x) + Math.Abs(pts[k].y - pts[k + 1].y) > 0.5) segs.Add(new Seg(p, pts[k].x, pts[k].y, pts[k + 1].x, pts[k + 1].y));
        }
        // Points de raccord (ports reliés) : un croisement posé dessus se lit comme un piquage
        var raccords = new List<CGPoint>();
        foreach (var p in tuyaux) { var pts = SchemaGeo.route(s, p); if (pts.Count > 0) { raccords.Add(pts[0]); raccords.Add(pts[^1]); } }
        int croisements = 0, surPiquage = 0, chevauchements = 0;
        for (int a = 0; a < segs.Count; a++)
            for (int b = a + 1; b < segs.Count; b++)
            {
                var (u, w) = (segs[a], segs[b]);
                if (u.p.id == w.p.id) continue;
                if (u.h && w.v || u.v && w.h)
                {
                    var (hh, vv) = u.h ? (u, w) : (w, u);
                    var x = vv.x0; var y = hh.y0;
                    if (x > hh.xmin + 1 && x < hh.xmax - 1 && y > vv.ymin + 1 && y < vv.ymax - 1)
                    {
                        croisements++;
                        if (raccords.Any(r => Math.Abs(r.x - x) < 3 && Math.Abs(r.y - y) < 3)) surPiquage++;
                    }
                }
                else if ((u.h && w.h && Math.Abs(u.y0 - w.y0) < 2 && Math.Min(u.xmax, w.xmax) - Math.Max(u.xmin, w.xmin) > 4) || (u.v && w.v && Math.Abs(u.x0 - w.x0) < 2 && Math.Min(u.ymax, w.ymax) - Math.Max(u.ymin, w.ymin) > 4)) { chevauchements++; detail.Add($"chevauchement {u.p.label} / {w.p.label}"); }
            }
        int diagonales = segs.Count(g => !g.h && !g.v);
        // Tuyau qui traverse un organe qui n'est pas à ses bouts
        int surOrgane = 0;
        foreach (var g in segs)
        {
            foreach (var it in s.items.Where(i => i.kind != SymbolKind.noeud && i.id != g.p.from && i.id != g.p.to))
            {
                var e = SchemaGeo.extent(it); var (bx0, bx1, by0, by1) = (it.x - e.width + 3, it.x + e.width - 3, it.y - e.height + 3, it.y + e.height - 3);
                var coupe = g.h ? (g.y0 > by0 && g.y0 < by1 && g.xmax > bx0 && g.xmin < bx1) : g.v && (g.x0 > bx0 && g.x0 < bx1 && g.ymax > by0 && g.ymin < by1);
                if (coupe) { surOrgane++; detail.Add($"tuyau {g.p.label} sur {it.label} ({it.kind.rawValue})"); break; }
            }
        }
        // Textes (repères) qui se chevauchent : boîtes approchées comme dans SchemaGeo.bounds
        var boites = s.items.Where(i => i.kind != SymbolKind.noeud && i.label.Trim() != "").Select(it =>
        {
            var e = SchemaGeo.extent(it); var lw = it.label.Length * 5.2;
            return SchemaGeo.labelADroite(it) ? new CGRect(it.x + e.width + 8, it.y - 6, lw, 12) : new CGRect(it.x - lw / 2, it.y + e.height + 4, lw, 12);
        }).ToList();
        int textes = 0;
        for (int a = 0; a < boites.Count; a++) for (int b = a + 1; b < boites.Count; b++)
        {
            var (r, q) = (boites[a], boites[b]);
            if (r.minX < q.maxX - 2 && q.minX < r.maxX - 2 && r.minY < q.maxY - 2 && q.minY < r.maxY - 2) textes++;
        }
        // Aller sous un retour sur une même portion (longs collecteurs horizontaux)
        int inversions = 0;
        var allers = segs.Where(g => g.h && g.longueur >= 80 && Topologie.estFamilleAller(g.p.role) && g.p.role != PipeRole.ecs).ToList();
        var retours = segs.Where(g => g.h && g.longueur >= 80 && Topologie.estFamilleRetour(g.p.role)).ToList();
        foreach (var a in allers)
            if (retours.Any(r => Math.Min(a.xmax, r.xmax) - Math.Max(a.xmin, r.xmin) >= 80 && r.y0 > a.y0 && r.y0 - a.y0 < 160)) inversions++;
        return new Proprete(croisements, surPiquage, surOrgane, coudes, diagonales, chevauchements, textes, inversions);
    }
}
