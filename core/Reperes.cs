// Placement des repères (textes) d'un schéma : un repère court par organe, posé à une place libre autour du symbole, sans toucher un
// autre texte, un symbole ou un tuyau. Les détails longs (« condamnée (cadenas) », « défaut, à vérifier », régime, puissance…) partent dans
// la nomenclature de la planche, en face du repère ; sur le dessin reste au plus une info très courte (« 3 bar », « 50 kW »).
// Conventions : Caleffi idronics 20 §4 p. 20-27 ; Siemens Hydronics p. 8-9. Les deux apps affichent le repère là où le cœur l'a posé.
namespace Virex.Core;

public static class Reperes
{
    /// Hauteur d'un repère et largeur d'un caractère, en unités du schéma (police 7,5 à l'échelle 1).
    public const double hauteur = 12, carac = 5.4;

    /// Info très courte gardée sur le dessin (10 caractères au plus) : le premier morceau d'une info « 3 bar · défaut, à vérifier ».
    public static string infoCourte(SchemaItem it)
    {
        var i = it.info.Trim();
        if (i == "") return "";
        var tete = i.Split(" · ")[0].Split(',')[0].Trim();
        return tete.Length <= 10 && (char.IsDigit(tete[0]) || tete.StartsWith("DN")) ? tete : "";
    }

    /// Texte posé sur le dessin : le repère, plus l'info courte.
    public static string texte(SchemaItem it)
    {
        var c = infoCourte(it);
        return c == "" ? it.label : $"{it.label} {c}";
    }

    /// L'info entière part-elle dans la nomenclature ?
    public static bool enNomenclature(SchemaItem it) => it.info.Trim() != "" && it.info.Trim() != infoCourte(it);

    /// Boîte du repère posé (centre, demi-largeur, demi-hauteur), ou null pour un nœud ou un organe sans repère.
    public static CGRect? boite(SchemaItem it)
    {
        if (it.kind == SymbolKind.noeud || it.label.Trim() == "" || it.repereX == null || it.repereY == null) return null;
        var w = texte(it).Length * carac;
        return new CGRect(it.x + it.repereX.Value - w / 2, it.y + it.repereY.Value - hauteur / 2, w, hauteur);
    }

    static CGRect boiteSymbole(SchemaItem it)
    {
        var e = SchemaGeo.extent(it);
        return new CGRect(it.x - e.width, it.y - e.height, 2 * e.width, 2 * e.height);
    }

    static bool coupe(CGRect a, CGRect b, double marge = 1) => a.minX < b.maxX - marge && b.minX < a.maxX - marge && a.minY < b.maxY - marge && b.minY < a.maxY - marge;

    static bool coupeSegment(CGRect r, CGPoint p, CGPoint q)
    {
        if (Math.Abs(p.y - q.y) < 0.5) return p.y > r.minY && p.y < r.maxY && Math.Max(p.x, q.x) > r.minX && Math.Min(p.x, q.x) < r.maxX;
        if (Math.Abs(p.x - q.x) < 0.5) return p.x > r.minX && p.x < r.maxX && Math.Max(p.y, q.y) > r.minY && Math.Min(p.y, q.y) < r.maxY;
        return false;
    }

    /// Pose tous les repères. Les grands appareils d'abord (ils ont le moins de places), puis les organes.
    public static void placer(Schema s)
    {
        var segs = new List<(CGPoint, CGPoint)>();
        foreach (var p in s.pipes)
        {
            var pts = SchemaGeo.route(s, p);
            for (int k = 0; k + 1 < pts.Count; k++) segs.Add((pts[k], pts[k + 1]));
        }
        var symboles = s.items.Where(i => i.kind != SymbolKind.noeud && i.kind != SymbolKind.enceinte && i.kind != SymbolKind.salleMachines).Select(i => (i.id, r: boiteSymbole(i))).ToList();   // le caisson aussi : aucun repère étranger dedans
        // Enceinte froide : les repères de ce qu'elle contient restent dedans ; seules ses parois sont un obstacle
        foreach (var en in s.items.Where(i => i.kind == SymbolKind.enceinte))
        {
            var ex = SchemaGeo.extent(en); var (x0, x1, y0, y1) = (en.x - ex.width, en.x + ex.width, en.y - ex.height, en.y + ex.height);
            segs.AddRange([(new CGPoint(x0, y0), new CGPoint(x1, y0)), (new CGPoint(x1, y0), new CGPoint(x1, y1)), (new CGPoint(x1, y1), new CGPoint(x0, y1)), (new CGPoint(x0, y1), new CGPoint(x0, y0))]);
        }
        var poses = new List<CGRect>();
        foreach (var it in s.items) { it.repereX = null; it.repereY = null; }
        var ordre = s.items.Where(i => i.kind != SymbolKind.noeud && i.label.Trim() != "")
            .OrderByDescending(i => i.kind.half.width * i.kind.half.height).ThenBy(i => i.x).ToList();
        foreach (var it in ordre)
        {
            var e = SchemaGeo.extent(it);
            var w = texte(it).Length * carac; var h = hauteur;
            // Places autour du symbole, de la plus naturelle à la plus lointaine : dessus, droite, dessous, gauche, puis les coins, puis plus loin
            var places = new List<(double dx, double dy)>();
            // Générateur, ballon, bouteille : le texte va dessous, jamais sur un tuyau
            var gros = Hydro.Topologie.estGenerateur(it) || it.kind == SymbolKind.ballon || it.kind == SymbolKind.ballonTampon || it.kind == SymbolKind.bouteilleMelange || it.kind == SymbolKind.bache || it.kind == SymbolKind.echangeur;
            if (gros) foreach (var d in new[] { 6.0, 18.0, 32.0 }) places.Add((0, -(e.height + d + h / 2)));
            foreach (var d in new[] { 4.0, 14.0, 28.0, 46.0 })
            {
                places.Add((0, e.height + d + h / 2));
                places.Add((e.width + d + w / 2, 0));
                places.Add((0, -(e.height + d + h / 2)));
                places.Add((-(e.width + d + w / 2), 0));
                places.Add((e.width + d + w / 2, e.height + d));
                places.Add((e.width + d + w / 2, -(e.height + d)));
                places.Add((-(e.width + d + w / 2), e.height + d));
                places.Add((-(e.width + d + w / 2), -(e.height + d)));
            }
            (double, double)? choisi = null;
            // Batterie dans un caisson de CTA : son repère court se pose dans le caisson, juste sous elle, entre ses deux piquages
            if (it.sansFleche) { it.repereX = 0; it.repereY = -(e.height + 8); poses.Add(boite(it)!.Value); continue; }
            foreach (var (dx, dy) in places)
            {
                var r = new CGRect(it.x + dx - w / 2 - 2, it.y + dy - h / 2 - 1, w + 4, h + 2);
                if (poses.Any(q => coupe(q, r))) continue;
                if (symboles.Any(sy => coupe(sy.r, r, 0))) continue;
                if (segs.Any(g => coupeSegment(r, g.Item1, g.Item2))) continue;
                choisi = (dx, dy); break;
            }
            // Aucune place libre : au-dessus, le plus haut possible sans rien toucher (trait de rappel dessiné par l'interface)
            if (choisi == null)
            {
                for (double dy = e.height + 60; dy < 400 && choisi == null; dy += 12)
                {
                    var r = new CGRect(it.x - w / 2, it.y + dy - h / 2, w, h);
                    if (!poses.Any(q => coupe(q, r)) && !symboles.Any(sy => coupe(sy.r, r, 0)) && !segs.Any(g => coupeSegment(r, g.Item1, g.Item2))) choisi = (0, dy);
                }
                choisi ??= (0, e.height + 4 + h / 2);
            }
            it.repereX = choisi.Value.Item1; it.repereY = choisi.Value.Item2;
            poses.Add(boite(it)!.Value);
        }
    }

    /// Repères uniques : un repère porté par plusieurs organes est numéroté (Purge VE → PVE1, PVE2… ; Vidange → VD1…).
    static readonly Dictionary<string, string> prefixes = new() { ["Purge VE"] = "PVE", ["Vidange"] = "VD", ["Remplissage"] = "RE", ["Retour circuit"] = "RC", ["Purge pot"] = "PP", ["EF"] = "EF" };
    public static void numeroter(Schema s)
    {
        foreach (var g in s.items.Where(i => i.kind != SymbolKind.noeud && i.label.Trim() != "").GroupBy(i => i.label.Trim()).Where(g => g.Count() > 1).ToList())
        {
            var pre = prefixes.TryGetValue(g.Key, out var p) ? p : g.Key + " ";
            int k = 0;
            foreach (var it in g.OrderByDescending(i => i.y).ThenBy(i => i.x)) it.label = $"{pre}{++k}";
        }
    }

    /// Étiquettes des tronçons : sur le plus long segment s'il est assez long, à une place libre (ni sur une autre étiquette, ni sur un
    /// repère, un symbole ou un autre tuyau) ; le diamètre seulement s'il y a la place, sinon il reste dans la note. Pas de place : pas d'étiquette.
    public static void placerTroncons(Schema s)
    {
        var segs = new List<(SchemaPipe p, CGPoint a, CGPoint z)>();
        foreach (var p in s.pipes) { var pts = SchemaGeo.route(s, p); for (int k = 0; k + 1 < pts.Count; k++) segs.Add((p, pts[k], pts[k + 1])); }
        var obstacles = s.items.Select(boite).Where(r => r != null).Select(r => r!.Value).Concat(s.items.Where(i => i.kind != SymbolKind.noeud && i.kind != SymbolKind.caissonCTA && i.kind != SymbolKind.enceinte && i.kind != SymbolKind.salleMachines).Select(boiteSymbole)).ToList();
        var poses = new List<CGRect>();
        foreach (var p in s.pipes)
        {
            p.etiquette = null; p.etiquetteX = null; p.etiquetteY = null;
            if (p.role == PipeRole.signal || p.label.Trim() == "") continue;
            var mes = segs.Where(g => g.p.id == p.id).Select(g => (g.a, g.z, l: Math.Abs(g.a.x - g.z.x) + Math.Abs(g.a.y - g.z.y))).OrderByDescending(g => g.l).ToList();
            if (mes.Count == 0 || mes[0].l < 70) continue;
            var (a, z, l) = mes[0];
            var horiz = Math.Abs(a.y - z.y) < 0.5;
            var textes = new List<string>();
            if (l >= 130 && p.dn.Trim() != "") textes.Add($"{p.label} · {p.dn}");
            textes.Add(p.label);
            foreach (var txt in textes)
            {
                var w = txt.Length * carac * 0.85; var h = hauteur * 0.85;
                foreach (var f in new[] { 0.5, 0.3, 0.7, 0.2, 0.8 })
                    foreach (var cote in new[] { 1.0, -1.0 })
                    {
                        var (mx, my) = (a.x + (z.x - a.x) * f, a.y + (z.y - a.y) * f);
                        var c = horiz ? new CGPoint(mx, my + cote * (h / 2 + 3)) : new CGPoint(mx + cote * (w / 2 + 4), my);
                        var r = new CGRect(c.x - w / 2, c.y - h / 2, w, h);
                        if (poses.Concat(obstacles).Any(q => coupe(q, r, 0))) continue;
                        if (segs.Any(g => coupeSegment(r, g.a, g.z))) continue;
                        p.etiquette = txt; p.etiquetteX = c.x; p.etiquetteY = c.y; poses.Add(r);
                        goto pose;
                    }
            }
            pose:;
        }
    }

    /// Boîte d'une étiquette de tronçon posée (null s'il n'y en a pas).
    public static CGRect? boiteTroncon(SchemaPipe p) => p.etiquette == null || p.etiquetteX == null || p.etiquetteY == null ? null
        : new CGRect(p.etiquetteX.Value - p.etiquette.Length * carac * 0.85 / 2, p.etiquetteY.Value - hauteur * 0.85 / 2, p.etiquette.Length * carac * 0.85, hauteur * 0.85);

    /// Lignes de la nomenclature : une par détail, les repères qui ont le même détail regroupés (« PVE1, PVE2 : contrôle du gonflage »),
    /// triées par famille d'organes puis par repère.
    public static List<string> nomenclature(Schema s)
    {
        static (string, int) cle(string l) => (new string(l.TakeWhile(ch => !char.IsDigit(ch)).ToArray()), int.TryParse(new string(l.SkipWhile(ch => !char.IsDigit(ch)).TakeWhile(char.IsDigit).ToArray()), out var n) ? n : 0);
        return s.items.Where(i => i.kind != SymbolKind.noeud && i.label.Trim() != "" && enNomenclature(i))
            .GroupBy(i => i.info.Trim())
            .Select(g => (fam: g.Min(i => i.kind.famille), prem: g.OrderBy(i => cle(i.label)).First(), txt: $"{string.Join(", ", g.OrderBy(i => cle(i.label)).Select(i => i.label))} : {g.Key}"))
            .OrderBy(x => x.fam).ThenBy(x => cle(x.prem.label)).Select(x => x.txt).ToList();
    }
}
