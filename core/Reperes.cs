// Placement des repères (textes) d'un schéma : un repère court par organe, posé à une place libre autour du symbole, sans toucher un
// autre texte, un symbole ou un tuyau. Les détails longs (« condamnée (cadenas) », « défaut, à vérifier », régime, puissance…) partent dans
// la nomenclature de la planche, en face du repère ; sur le dessin reste au plus une info très courte (« 3 bar », « 50 kW »).
// Conventions : Caleffi idronics 20 §4 p. 20-27 ; Siemens Hydronics p. 8-9. Les deux apps affichent le repère là où le cœur l'a posé.
namespace Virex.Core;

public static class Reperes
{
    /// Hauteur d'un repère et largeur d'un caractère, en unités du schéma (police 7,5 à l'échelle 1).
    public const double hauteur = 11, carac = 5.0;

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
        var symboles = s.items.Where(i => i.kind != SymbolKind.noeud).Select(i => (i.id, r: boiteSymbole(i))).ToList();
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
            foreach (var (dx, dy) in places)
            {
                var r = new CGRect(it.x + dx - w / 2, it.y + dy - h / 2, w, h);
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

    /// Lignes de la nomenclature : « repère : détail », triées par repère.
    public static List<string> nomenclature(Schema s) =>
        s.items.Where(i => i.kind != SymbolKind.noeud && i.label.Trim() != "" && enNomenclature(i))
            .OrderBy(i => new string(i.label.TakeWhile(ch => !char.IsDigit(ch)).ToArray())).ThenBy(i => int.TryParse(new string(i.label.SkipWhile(ch => !char.IsDigit(ch)).TakeWhile(char.IsDigit).ToArray()), out var n) ? n : 0)
            .Select(i => $"{i.label} : {i.info}").ToList();
}
