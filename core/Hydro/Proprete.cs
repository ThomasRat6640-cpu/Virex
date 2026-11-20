// Propreté du dessin : un schéma juste peut être mal tracé. On compte ce qui gêne la lecture. Ce sont des remarques « dessin »,
// jamais des bloquants hydrauliques. Conventions : Caleffi idronics 20 §4 p. 20-27 ; Siemens Hydronics p. 8-9 et 12 ; Belimo UTA p. 10
// et 38 ; doctrine Thomas (production à gauche, aller au-dessus du retour, batteries raccordées par le dessous, couleurs HYDRO).
// Les croisements entre tuyaux sont dessinés avec un pont par les interfaces (sur le tuyau horizontal) : un croisement compte comme
// défaut seulement s'il tombe sur un point de raccordement (faux piquage) ou sur un symbole.
namespace Virex.Core.Hydro;

public sealed record Proprete(int croisements, int croisementsSurPiquage, int tuyauxSurOrgane, int coudesExces, int diagonales, int chevauchements,
    int textesChevauches, int allersSousRetours, int regulationSurTuyau = 0, int batteriesMalRaccordees = 0, int textesSurTrait = 0)
{
    /// Note de gêne : plus elle est haute, plus le dessin est à reprendre.
    public int note => croisementsSurPiquage * 5 + tuyauxSurOrgane * 4 + diagonales * 5 + chevauchements * 3 + textesChevauches * 2 + allersSousRetours * 3
        + coudesExces * 2 + regulationSurTuyau * 2 + batteriesMalRaccordees * 4 + textesSurTrait * 2 + croisements / 4;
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

    static bool coupe(Seg g, double bx0, double bx1, double by0, double by1) =>
        g.h ? g.y0 > by0 && g.y0 < by1 && g.xmax > bx0 && g.xmin < bx1 : g.v && g.x0 > bx0 && g.x0 < bx1 && g.ymax > by0 && g.ymin < by1;

    public static Proprete mesurer(Schema s)
    {
        detail = [];
        var segs = new List<Seg>(); var sig = new List<Seg>(); int coudes = 0;
        foreach (var p in s.pipes)
        {
            var pts = SchemaGeo.route(s, p);
            if (p.role != PipeRole.signal && pts.Count - 2 > 2) { coudes++; detail.Add($"coudes {p.label} : {pts.Count - 2}"); }
            for (int k = 0; k + 1 < pts.Count; k++)
                if (Math.Abs(pts[k].x - pts[k + 1].x) + Math.Abs(pts[k].y - pts[k + 1].y) > 0.5)
                    (p.role == PipeRole.signal ? sig : segs).Add(new Seg(p, pts[k].x, pts[k].y, pts[k + 1].x, pts[k + 1].y));
        }
        // Points de raccordement : un croisement posé dessus se lit comme un piquage (faux piquage)
        var raccords = s.items.Where(i => i.kind == SymbolKind.noeud).Select(i => new CGPoint(i.x, i.y)).ToList();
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
                        if (raccords.Any(r => Math.Abs(r.x - x) < 3 && Math.Abs(r.y - y) < 3)) { surPiquage++; detail.Add($"faux piquage {hh.p.label} / {vv.p.label}"); }
                    }
                }
                else if ((u.h && w.h && Math.Abs(u.y0 - w.y0) < 2 && Math.Min(u.xmax, w.xmax) - Math.Max(u.xmin, w.xmin) > 4) || (u.v && w.v && Math.Abs(u.x0 - w.x0) < 2 && Math.Min(u.ymax, w.ymax) - Math.Max(u.ymin, w.ymin) > 4)) { chevauchements++; detail.Add($"chevauchement {u.p.label} / {w.p.label}"); }
            }
        int diagonales = segs.Count(g => !g.h && !g.v);
        // Tuyau qui traverse un organe qui n'est pas à ses bouts
        int surOrgane = 0;
        foreach (var g in segs)
            foreach (var it in s.items.Where(i => i.kind != SymbolKind.noeud && i.id != g.p.from && i.id != g.p.to))
            {
                var e = SchemaGeo.extent(it);
                if (coupe(g, it.x - e.width + 3, it.x + e.width - 3, it.y - e.height + 3, it.y + e.height - 3)) { surOrgane++; detail.Add($"tuyau {g.p.label} sur {it.label} ({it.kind.rawValue})"); break; }
            }
        // Régulation : jamais par-dessus un tuyau ni un symbole
        int regul = 0;
        foreach (var g in sig)
        {
            var surTuyau = segs.Any(w => (g.h && w.v && w.x0 > g.xmin + 1 && w.x0 < g.xmax - 1 && g.y0 > w.ymin + 1 && g.y0 < w.ymax - 1)
                || (g.v && w.h && w.y0 > g.ymin + 1 && w.y0 < g.ymax - 1 && g.x0 > w.xmin + 1 && g.x0 < w.xmax - 1)
                || (g.h && w.h && Math.Abs(g.y0 - w.y0) < 2 && Math.Min(g.xmax, w.xmax) - Math.Max(g.xmin, w.xmin) > 4)
                || (g.v && w.v && Math.Abs(g.x0 - w.x0) < 2 && Math.Min(g.ymax, w.ymax) - Math.Max(g.ymin, w.ymin) > 4));
            var surSymbole = s.items.FirstOrDefault(it => it.kind != SymbolKind.noeud && it.id != g.p.from && it.id != g.p.to && coupe(g, it.x - SchemaGeo.extent(it).width + 2, it.x + SchemaGeo.extent(it).width - 2, it.y - SchemaGeo.extent(it).height + 2, it.y + SchemaGeo.extent(it).height - 2));
            if (surTuyau || surSymbole != null) { regul++; detail.Add($"régulation {s.item(g.p.from)?.label}→{s.item(g.p.to)?.label} sur {(surTuyau ? "un tuyau" : surSymbole!.label + " " + surSymbole.kind.rawValue)}"); }
        }
        // Batteries : aller et retour arrivent par le dessous, en vertical
        int batteries = 0;
        foreach (var bt in s.items.Where(i => i.kind == SymbolKind.batterieChaude || i.kind == SymbolKind.batterieFroide))
            foreach (var p in s.pipes.Where(p => p.role != PipeRole.signal && (p.from == bt.id || p.to == bt.id)))
            {
                var pts = SchemaGeo.route(s, p);
                if (p.to == bt.id) pts.Reverse();
                if (pts.Count < 2 || Math.Abs(pts[0].x - pts[1].x) > 0.5 || pts[1].y >= pts[0].y) { batteries++; detail.Add($"batterie {bt.label} : {p.label} pas par le dessous"); }
            }
        // Textes : repères posés par le cœur ; ni l'un sur l'autre, ni sur un tuyau, ni sur un symbole
        var boites = s.items.Select(i => (it: i, r: Reperes.boite(i))).Where(x => x.r != null).Select(x => (x.it, r: x.r!.Value)).ToList();
        int textes = 0, surTrait = 0;
        for (int a = 0; a < boites.Count; a++) for (int b = a + 1; b < boites.Count; b++)
        {
            var (r, q) = (boites[a].r, boites[b].r);
            if (r.minX < q.maxX - 1 && q.minX < r.maxX - 1 && r.minY < q.maxY - 1 && q.minY < r.maxY - 1) { textes++; detail.Add($"textes {boites[a].it.label} / {boites[b].it.label}"); }
        }
        foreach (var (it, r) in boites)
        {
            var t = segs.Concat(sig).Any(g => coupe(g, r.minX, r.maxX, r.minY, r.maxY));
            var sy = s.items.Any(o => o.kind != SymbolKind.noeud && Math.Abs(o.x - r.midX) < SchemaGeo.extent(o).width + r.width / 2 - 1 && Math.Abs(o.y - r.midY) < SchemaGeo.extent(o).height + r.height / 2 - 1);
            if (t || sy) { surTrait++; detail.Add($"texte {it.label} sur {(t ? "un trait" : "un symbole")}"); }
        }
        // Aller sous un retour sur une même portion (longs collecteurs horizontaux). Exception justifiée : les piquages d'un ballon froid
        // (eau glacée : l'eau froide entre et sort en bas du ballon, stratification).
        bool ballonFroid(Seg g) => (g.p.role == PipeRole.egAller || g.p.role == PipeRole.egRetour) && new[] { g.p.from, g.p.to }.Any(id => s.item(id)?.kind == SymbolKind.ballonTampon);
        int inversions = 0;
        var allers = segs.Where(g => g.h && g.longueur >= 80 && Topologie.estFamilleAller(g.p.role) && g.p.role != PipeRole.ecs && !ballonFroid(g)).ToList();
        var retours = segs.Where(g => g.h && g.longueur >= 80 && Topologie.estFamilleRetour(g.p.role) && !ballonFroid(g)).ToList();
        foreach (var a in allers)
            if (retours.Any(r => Math.Min(a.xmax, r.xmax) - Math.Max(a.xmin, r.xmin) >= 80 && r.y0 > a.y0 && r.y0 - a.y0 < 160)) { inversions++; detail.Add($"aller {a.p.label} sous un retour"); }
        return new Proprete(croisements, surPiquage, surOrgane, coudes, diagonales, chevauchements, textes, inversions, regul, batteries, surTrait);
    }
}
