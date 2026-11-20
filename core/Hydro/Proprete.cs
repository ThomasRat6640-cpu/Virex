// Propreté du dessin : un schéma juste peut être mal tracé. On compte ce qui gêne la lecture. Ce sont des remarques « dessin »,
// jamais des bloquants hydrauliques. Conventions : Caleffi idronics 20 §4 p. 20-27 ; Siemens Hydronics p. 8-9 et 12 ; Belimo UTA p. 10
// et 38 ; doctrine Thomas (production à gauche, aller au-dessus du retour, batteries raccordées par le dessous, couleurs HYDRO).
// Les croisements entre tuyaux sont dessinés avec un pont par les interfaces (sur le tuyau horizontal) : un croisement compte comme
// défaut seulement s'il tombe sur un point de raccordement (faux piquage) ou sur un symbole.
namespace Virex.Core.Hydro;

public sealed record Proprete(int croisements, int croisementsSurPiquage, int tuyauxSurOrgane, int coudesExces, int diagonales, int chevauchements,
    int textesChevauches, int allersSousRetours, int regulationSurTuyau = 0, int batteriesMalRaccordees = 0, int textesSurTrait = 0,
    int croisementsDepart = 0, int coudesBatterie = 0, int organesHorsChandelle = 0, int marches = 0, int etiquettesChevauchees = 0,
    int reperesDoubles = 0, int nomenclatureDoubles = 0, int regIncomplets = 0, int cta4TubesSepares = 0, int flechesCaisson = 0, int organesLoin = 0)
{
    /// Note de gêne : plus elle est haute, plus le dessin est à reprendre.
    public int note => croisementsSurPiquage * 5 + tuyauxSurOrgane * 4 + diagonales * 5 + chevauchements * 3 + textesChevauches * 2 + allersSousRetours * 3
        + coudesExces * 2 + regulationSurTuyau * 2 + batteriesMalRaccordees * 4 + textesSurTrait * 2 + croisements / 4
        + croisementsDepart * 4 + coudesBatterie * 3 + organesHorsChandelle * 2 + marches * 3 + etiquettesChevauchees * 2 + reperesDoubles * 2
        + nomenclatureDoubles + regIncomplets * 2 + cta4TubesSepares * 5 + flechesCaisson * 3 + organesLoin * 2;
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

    /// Chandelles des batteries : depuis chaque piquage de batterie, on descend le long des organes et des coudes jusqu'au premier vrai
    /// piquage (nœud à 3 tuyaux ou plus) ou un appareil (ballon, bouteille, collecteur, générateur). On compte : les croisements de ce
    /// chemin avec un tuyau de l'autre sens (aller / retour) ; plus d'un coude ; les organes posés après le premier coude.
    static (int croisements, int coudes, int horsChandelle) chandelles(Schema s, List<Seg> segs)
    {
        int cr = 0, cd = 0, hc = 0;
        int degre(SchemaItem n) => s.pipes.Count(p => p.role != PipeRole.signal && (p.from == n.id || p.to == n.id));
        foreach (var bt in s.items.Where(i => i.kind == SymbolKind.batterieChaude || i.kind == SymbolKind.batterieFroide))
            foreach (var port in new[] { 0, 1 })
            {
                var pts = new List<CGPoint>(); var orgs = new List<(SchemaItem it, int idx)>();
                var (cur, venu) = (bt, s.pipes.FirstOrDefault(p => p.role != PipeRole.signal && ((p.from == bt.id && p.fromPort == port) || (p.to == bt.id && p.toPort == port))));
                var famAller = venu != null && Topologie.estFamilleAller(venu.role);
                var venuRole = venu?.role ?? PipeRole.aller;
                for (int pas = 0; venu != null && pas < 40; pas++)
                {
                    var r = SchemaGeo.route(s, venu); if (venu.to == cur.id) r.Reverse();
                    foreach (var q in r) if (pts.Count == 0 || Math.Abs(pts[^1].x - q.x) + Math.Abs(pts[^1].y - q.y) > 0.5) pts.Add(q);
                    var suiv = s.item(venu.from == cur.id ? venu.to : venu.from); if (suiv == null) break;
                    var ouvert = suiv.kind == SymbolKind.noeud ? degre(suiv) == 2 : suiv.kind.ports.Count >= 2 && suiv.kind.ports.Count <= 4 && !Topologie.estGenerateur(suiv)
                        && suiv.kind != SymbolKind.ballonTampon && suiv.kind != SymbolKind.bouteilleMelange && suiv.kind != SymbolKind.nourrice && suiv.kind != SymbolKind.ballon && suiv.kind != SymbolKind.echangeur
                        && suiv.kind != SymbolKind.batterieChaude && suiv.kind != SymbolKind.batterieFroide;
                    if (!ouvert) break;
                    // Un coude qui débouche sur un rail (tuyau entre deux nœuds) : on est arrivé au collecteur, la chandelle s'arrête là
                    if (suiv.kind == SymbolKind.noeud && s.pipes.Any(p => p.id != venu.id && p.role != PipeRole.signal && (p.from == suiv.id || p.to == suiv.id) && s.item(p.from)?.kind == SymbolKind.noeud && s.item(p.to)?.kind == SymbolKind.noeud)) break;
                    if (suiv.kind != SymbolKind.noeud && suiv.kind != SymbolKind.caissonCTA && suiv.kind != SymbolKind.enceinte && suiv.kind != SymbolKind.salleMachines) orgs.Add((suiv, pts.Count - 1));
                    var ici = venu;
                    venu = s.pipes.FirstOrDefault(p => p.id != ici.id && p.role != PipeRole.signal && !Topologie.estExpansion(p) && (p.from == suiv.id || p.to == suiv.id)
                        && (suiv.kind == SymbolKind.noeud || (p.from == suiv.id ? p.fromPort : p.toPort) <= 1));
                    cur = suiv;
                }
                // Coudes le long du chemin
                var coudes = new List<int>();
                for (int k = 1; k + 1 < pts.Count; k++)
                {
                    var h1 = Math.Abs(pts[k - 1].y - pts[k].y) < 0.5; var h2 = Math.Abs(pts[k].y - pts[k + 1].y) < 0.5;
                    if (h1 != h2) coudes.Add(k);
                }
                if (coudes.Count > 1) { cd++; detail.Add($"chandelle de {bt.label} : {coudes.Count} coudes"); }
                if (coudes.Count > 0) { var n = orgs.Count(o => o.idx > coudes[0]); if (n > 0) { hc += n; detail.Add($"chandelle de {bt.label} : {n} organes hors de la ligne droite"); } }
                // Croisements avec l'autre sens. Un seul est admis, au niveau d'un rail (tuyau entre deux nœuds) : c'est le pont de la
                // chandelle retour sur le rail aller, inévitable quand plusieurs batteries partagent les mêmes rails
                int admis = 0;
                for (int k = 0; k + 1 < pts.Count; k++)
                {
                    var (a, z) = (pts[k], pts[k + 1]);
                    // Croisement à l'intérieur d'un même réseau seulement (chauffage avec chauffage, eau glacée avec eau glacée)
                    static int reseau(PipeRole r) => r == PipeRole.aller || r == PipeRole.retour ? 1 : r == PipeRole.egAller || r == PipeRole.egRetour ? 2 : r == PipeRole.vapeur || r == PipeRole.condensats ? 3 : 0;
                    foreach (var w in segs.Where(w => reseau(w.p.role) == reseau(venuRole) && (famAller ? Topologie.estFamilleRetour(w.p.role) : Topologie.estFamilleAller(w.p.role))))
                    {
                        bool x1 = Math.Abs(a.x - z.x) < 0.5 && w.h && w.y0 > Math.Min(a.y, z.y) + 1 && w.y0 < Math.Max(a.y, z.y) - 1 && a.x > w.xmin + 1 && a.x < w.xmax - 1;
                        bool x2 = Math.Abs(a.y - z.y) < 0.5 && w.v && w.x0 > Math.Min(a.x, z.x) + 1 && w.x0 < Math.Max(a.x, z.x) - 1 && a.y > w.ymin + 1 && a.y < w.ymax - 1;
                        if (!(x1 || x2)) continue;
                        var rail = s.item(w.p.from)?.kind == SymbolKind.noeud && s.item(w.p.to)?.kind == SymbolKind.noeud && w.h;
                        if (rail && admis++ == 0) continue;
                        cr++; detail.Add($"chandelle de {bt.label} croise {w.p.label}");
                    }
                }
            }
        return (cr, cd, hc);
    }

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
            foreach (var it in s.items.Where(i => i.kind != SymbolKind.noeud && i.kind != SymbolKind.caissonCTA && i.kind != SymbolKind.enceinte && i.kind != SymbolKind.salleMachines && i.id != g.p.from && i.id != g.p.to))
            {
                var e = SchemaGeo.extent(it);
                if (coupe(g, it.x - e.width + 3, it.x + e.width - 3, it.y - e.height + 3, it.y + e.height - 3)) { surOrgane++; detail.Add($"tuyau {g.p.label} sur {it.label} ({it.kind.rawValue})"); break; }
            }
        // Régulation : jamais par-dessus un tuyau ni un symbole
        int regul = 0;
        foreach (var g in sig)
        {
            // « Par-dessus un tuyau » : posée le long d'un tuyau. Un croisement à angle droit est permis (le régulateur central doit
            // atteindre des organes enfermés dans une boucle) ; il est seulement compté à part.
            var surTuyau = segs.Any(w => (g.h && w.h && Math.Abs(g.y0 - w.y0) < 2 && Math.Min(g.xmax, w.xmax) - Math.Max(g.xmin, w.xmin) > 4)
                || (g.v && w.v && Math.Abs(g.x0 - w.x0) < 2 && Math.Min(g.ymax, w.ymax) - Math.Max(g.ymin, w.ymin) > 4));
            var surSymbole = s.items.FirstOrDefault(it => it.kind != SymbolKind.noeud && it.kind != SymbolKind.caissonCTA && it.kind != SymbolKind.enceinte && it.kind != SymbolKind.salleMachines && it.id != g.p.from && it.id != g.p.to && coupe(g, it.x - SchemaGeo.extent(it).width + 2, it.x + SchemaGeo.extent(it).width - 2, it.y - SchemaGeo.extent(it).height + 2, it.y + SchemaGeo.extent(it).height - 2));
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
            var sy = s.items.Any(o => o.kind != SymbolKind.noeud && o.kind != SymbolKind.caissonCTA && o.kind != SymbolKind.enceinte && o.kind != SymbolKind.salleMachines && Math.Abs(o.x - r.midX) < SchemaGeo.extent(o).width + r.width / 2 - 1 && Math.Abs(o.y - r.midY) < SchemaGeo.extent(o).height + r.height / 2 - 1);
            if (t || sy) { surTrait++; detail.Add($"texte {it.label} sur {(t ? "un trait" : "un symbole")}"); }
        }
        // Aller sous un retour sur une même portion (longs collecteurs horizontaux). Exception justifiée : les piquages d'un ballon froid
        // (eau glacée : l'eau froide entre et sort en bas du ballon, stratification).
        var lignesBallons = s.items.Where(i => i.kind == SymbolKind.ballonTampon).SelectMany(i => Enumerable.Range(0, 4).Select(k => SchemaGeo.port(i, k).y)).ToList();
        bool ballonFroid(Seg g) => (g.p.role == PipeRole.egAller || g.p.role == PipeRole.egRetour) && (new[] { g.p.from, g.p.to }.Any(id => s.item(id)?.kind == SymbolKind.ballonTampon) || lignesBallons.Any(y => Math.Abs(y - g.y0) < 1));
        int inversions = 0;
        var allers = segs.Where(g => g.h && g.longueur >= 80 && Topologie.estFamilleAller(g.p.role) && g.p.role != PipeRole.ecs && !ballonFroid(g)).ToList();
        var retours = segs.Where(g => g.h && g.longueur >= 80 && Topologie.estFamilleRetour(g.p.role) && !ballonFroid(g)).ToList();
        foreach (var a in allers)
            if (retours.Any(r => Math.Min(a.xmax, r.xmax) - Math.Max(a.xmin, r.xmin) >= 80 && r.y0 > a.y0 && r.y0 - a.y0 < 160)) { inversions++; detail.Add($"aller {a.p.label} sous un retour"); }
        var (crDep, coudesBat, horsCh) = chandelles(s, segs);
        // Marches d'escalier : un tuyau qui entre dans une bouteille, un tampon ou un collecteur en faisant un décroché
        int marches = 0;
        foreach (var p in s.pipes.Where(p => p.role != PipeRole.signal && !Topologie.estExpansion(p)))
        {
            var bouts = new[] { s.item(p.from), s.item(p.to) };
            if (!bouts.Any(i => i != null && (i.kind == SymbolKind.bouteilleMelange || i.kind == SymbolKind.ballonTampon || i.kind == SymbolKind.nourrice))) continue;
            if (SchemaGeo.route(s, p).Count > 2) { marches++; detail.Add($"marche {p.label}"); }
        }
        // Étiquettes de tronçons : ni l'une sur l'autre, ni sur un repère ou un symbole
        var et = s.pipes.Select(p => (p, r: Reperes.boiteTroncon(p))).Where(x => x.r != null).Select(x => (x.p, r: x.r!.Value)).ToList();
        int etiq = 0;
        for (int a = 0; a < et.Count; a++)
        {
            var r = et[a].r;
            var touche = et.Skip(a + 1).Any(q => r.minX < q.r.maxX + 2 && q.r.minX < r.maxX + 2 && r.minY < q.r.maxY + 1 && q.r.minY < r.maxY + 1)
                || boites.Any(q => r.minX < q.r.maxX && q.r.minX < r.maxX && r.minY < q.r.maxY && q.r.minY < r.maxY)
                || s.items.Any(o => o.kind != SymbolKind.noeud && o.kind != SymbolKind.caissonCTA && o.kind != SymbolKind.enceinte && o.kind != SymbolKind.salleMachines && Math.Abs(o.x - r.midX) < SchemaGeo.extent(o).width + r.width / 2 - 1 && Math.Abs(o.y - r.midY) < SchemaGeo.extent(o).height + r.height / 2 - 1);
            if (touche) { etiq++; detail.Add($"étiquette {et[a].p.label} gênée"); }
        }
        // Repères uniques, nomenclature sans ligne en double
        var doubles = s.items.Where(i => i.kind != SymbolKind.noeud && i.kind != SymbolKind.caissonCTA && i.kind != SymbolKind.enceinte && i.kind != SymbolKind.salleMachines && i.label.Trim() != "").GroupBy(i => i.label.Trim()).Where(g => g.Count() > 1).ToList();
        foreach (var g in doubles) detail.Add($"repère en double : {g.Key}");
        var nom = Reperes.nomenclature(s);
        var nomDoubles = nom.Count - nom.Select(l => l.Split(" : ", 2).Last()).Distinct().Count();
        // Blocs « Rég » : reliés à leur sonde et à leur actionneur (au moins deux liaisons)
        int regInc = 0;
        foreach (var r in s.items.Where(i => i.kind == SymbolKind.regulateur))
            if (s.pipes.Count(p => p.role == PipeRole.signal && (p.from == r.id || p.to == r.id)) < 2) { regInc++; detail.Add($"{r.label} relié à moins de 2 éléments"); }
        // CTA 4 tubes : la batterie froide et la batterie chaude d'une même CTA sont dans le même caisson
        int cta = 0;
        static string cleCta(string l) => string.Join(" ", l.Split(' ').Where(m => m is not ("froid" or "chaud" or "froide" or "chaude" or "BF" or "BC")));
        var bats = s.items.Where(i => i.kind == SymbolKind.batterieChaude || i.kind == SymbolKind.batterieFroide).ToList();
        var caissons = s.items.Where(i => i.kind == SymbolKind.caissonCTA).ToList();
        foreach (var g in bats.GroupBy(b => cleCta(b.label)).Where(g => g.Any(b => b.kind == SymbolKind.batterieChaude) && g.Any(b => b.kind == SymbolKind.batterieFroide)))
            if (!caissons.Any(c => g.All(b => Math.Abs(b.x - c.x) <= SchemaGeo.extent(c).width && Math.Abs(b.y - c.y) <= SchemaGeo.extent(c).height))) { cta++; detail.Add($"CTA 4 tubes « {g.Key} » : batteries dans des caissons séparés"); }
        // Caisson de CTA : une seule flèche d'air (celle du caisson) et toutes les batteries à contre-courant dans le même sens
        int fleches = 0;
        foreach (var c in caissons)
        {
            var dedans = bats.Where(b => Math.Abs(b.x - c.x) <= SchemaGeo.extent(c).width && Math.Abs(b.y - c.y) <= SchemaGeo.extent(c).height).ToList();
            if (dedans.Any(b => !b.sansFleche) || dedans.Select(b => b.mirror).Distinct().Count() > 1) { fleches++; detail.Add($"caisson {c.label} : flèches d'air de sens différents"); }
        }
        // Organes d'une chandelle : juste sous leur batterie. Distance maxi 300 depuis le piquage : la chandelle la plus chargée (vanne, pompe,
        // clapet, vanne, équilibrage, vanne 2 voies, sonde) tient en 6 pas de 44 (264), plus une marge.
        int loin = 0;
        foreach (var b in bats)
        {
            var yPort = b.y - SchemaGeo.extent(b).height;
            foreach (var o in Briques.chandelle(s, b).Where(o => o.kind != SymbolKind.noeud && o.kind != SymbolKind.regulateur))
                if (Math.Abs(o.y - yPort) > 300) { loin++; detail.Add($"{o.label} à {Math.Abs(o.y - yPort):0} de sa batterie {b.label}"); }
        }
        return new Proprete(croisements, surPiquage, surOrgane, coudes, diagonales, chevauchements, textes, inversions, regul, batteries, surTrait,
            crDep, coudesBat, horsCh, marches, etiq, doubles.Count, nomDoubles, regInc, cta, fleches, loin);
    }
}
