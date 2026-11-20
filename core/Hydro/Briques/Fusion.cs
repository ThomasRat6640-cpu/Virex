// Assemblage de sous-schémas : un schéma d'eau glacée et un schéma de chauffage dans la même feuille, une chaufferie vapeur et son réseau d'eau chaude.
namespace Virex.Core.Hydro;

public static partial class Briques
{
    /// Copie les organes et les conduites de `src` dans `dst`, décalés de (dx, dy). Les identifiants restent uniques.
    public static void fusionner(Schema dst, Schema src, double dx, double dy)
    {
        foreach (var it in src.items) { var c = it.copy(); c.x += dx; c.y += dy; dst.items.Add(c); }
        foreach (var p in src.pipes) { var c = p.copy(); if (c.bendX is double bx) c.bendX = bx + dx; dst.pipes.Add(c); }
    }

    /// Renumérote les repères automatiques (V1, V2…, T1, T2…) après un assemblage, pour qu'aucun repère ne soit en double.
    public static void renumeroter(Schema s)
    {
        foreach (var g in s.items.Where(i => i.kind != SymbolKind.noeud).GroupBy(i => i.kind))
        {
            var pre = g.Key.prefixe; int n = 0;
            foreach (var it in g)
            {
                var l = it.label;
                if (!it.sansFleche && l.StartsWith(pre) && l.Length > pre.Length && l[pre.Length..].All(char.IsDigit)) it.label = pre + (++n);
            }
        }
        int r = 0;
        foreach (var it in s.items.Where(i => i.kind == SymbolKind.regulateur && i.label.StartsWith("Rég ") && i.label[4..].All(char.IsDigit))) it.label = $"Rég {++r}";
        int k = 0;
        foreach (var p in s.pipes.Where(p => p.role != PipeRole.signal))
            if (p.label.StartsWith("T") && p.label.Length > 1 && p.label[1..].All(char.IsDigit)) p.label = "T" + (++k);
    }

    /// CTA 4 tubes : une batterie froide (schéma d'eau glacée) et une batterie chaude (schéma de chauffage) d'une même CTA, reconnues à
    /// leur nom (« CTA 1 froid » et « CTA 1 chaud »). Rend les paires (froide, chaude) dans l'ordre des abscisses.
    public static string cleCta(string l) => string.Join(" ", l.Split(' ').Where(m => m is not ("froid" or "chaud" or "froide" or "chaude" or "BF" or "BC")));
    public static List<(string froide, string chaude)> pairesCta4Tubes(Schema froid, Schema chaud)
    {
        var bf = froid.items.Where(i => i.kind == SymbolKind.batterieFroide).OrderBy(i => i.x).ToList();
        var bc = chaud.items.Where(i => i.kind == SymbolKind.batterieChaude).OrderBy(i => i.x).ToList();
        return bf.SelectMany(f => bc.Where(c => cleCta(c.label) == cleCta(f.label)).Take(1).Select(c => (f.id, c.id))).ToList();
    }
    /// Décalage du chauffage pour que chaque batterie chaude se pose à côté de sa batterie froide (écart 85, même pas de 180 entre CTA).
    /// Vers la droite : le départ de la CTA glisse seul (ses nœuds de rail suivent, les rails s'allongent). Vers la gauche : toute la partie
    /// chauffage glisse (la production reste à gauche). Rend le décalage de la partie entière.
    public static double alignerCta4Tubes(Schema froid, Schema chaud, List<(string froide, string chaude)> paires)
    {
        const double ecart = 140;   // place pour la régulation de la batterie chaude entre les deux
        var (f0, c0) = paires[0];
        // La production de chaud se place à droite de la production de froid
        // (production de froid = tout ce qui est à gauche du premier ballon froid : groupes, collecteurs, vase, remplissage)
        var xBallon = froid.items.Where(i => i.kind == SymbolKind.ballonTampon).Select(i => i.x).DefaultIfEmpty(double.MaxValue).Min();
        var xProdFroid = froid.items.Where(i => i.x < xBallon - 60).Select(i => i.x + SchemaGeo.extent(i).width).DefaultIfEmpty(0).Max();
        var dxProd = Math.Max(0, xProdFroid + 220 - chaud.items.Min(i => i.x - SchemaGeo.extent(i).width));
        var dx = froid.item(f0)!.x + ecart - (chaud.item(c0)!.x + dxProd);
        if (dx < 0) return dxProd + dx;
        // Chaque départ de CTA glisse vers la droite d'un bloc : tout ce qui est entre la batterie et les rails principaux, nœuds de rail compris
        var bouge = new HashSet<string>();
        foreach (var (_, c) in paires)
        {
            if (bouge.Contains(c)) continue;
            var file = new Queue<string>(); file.Enqueue(c); bouge.Add(c);
            while (file.Count > 0)
            {
                var id = file.Dequeue(); var it = chaud.item(id)!;
                if (it.kind == SymbolKind.noeud && (Math.Abs(it.y - Chaud.yA) < 0.5 || Math.Abs(it.y - Chaud.yR) < 0.5)) continue;   // nœud du rail principal : il suit, sans aller plus loin
                foreach (var p in chaud.pipes.Where(p => p.from == id || p.to == id))
                {
                    var autre = chaud.item(p.from == id ? p.to : p.from); if (autre == null || bouge.Contains(autre.id)) continue;
                    if (p.role == PipeRole.signal && !(autre.kind == SymbolKind.regulateur && autre.label.StartsWith("Rég ")) && autre.kind != SymbolKind.sonde) continue;
                    if (Topologie.estGenerateur(autre) || autre.kind == SymbolKind.bouteilleMelange || autre.kind == SymbolKind.ballonTampon) continue;
                    bouge.Add(autre.id); file.Enqueue(autre.id);
                }
            }
        }
        foreach (var it in chaud.items.Where(i => bouge.Contains(i.id))) it.x += dx;
        foreach (var p in chaud.pipes.Where(p => p.bendX != null && bouge.Contains(p.from) && bouge.Contains(p.to))) p.bendX += dx;
        return dxProd;
    }
    /// Pose les caissons : la batterie chaude monte à la hauteur de sa batterie froide (ses chandelles restent droites et s'allongent),
    /// un caisson de CTA entoure les deux.
    public static void caissonsCta4Tubes(Schema s, List<(string froide, string chaude)> paires)
    {
        int n = 0;
        foreach (var (f, c) in paires)
        {
            var bf = s.item(f)!; var bc = s.item(c)!;
            // La batterie chaude monte à côté de la froide avec les organes de ses chandelles (ils restent juste sous elle)
            var dy = bf.y - bc.y;
            var ch = chandelle(s, bc);
            foreach (var it in ch) it.y += dy;
            bc.y = bf.y;
            // Un seul titre par caisson ; dans le sens de l'air : batterie froide puis chaude, chacune à contre-courant (aller côté sortie d'air)
            n++;
            var nomC = paires.Count > 1 ? $"CTA {n}" : cleCta(bf.label).Trim().Split(' ').Where(m => !m.All(char.IsDigit)).DefaultIfEmpty("CTA").Aggregate((a, z) => a + " " + z);
            string kw(SchemaItem b) => b.puissance > 0 ? $"{Fmt.n(b.puissance, 0)} kW" : "puissance à calculer";
            s.items.Insert(0, new SchemaItem(SymbolKind.caissonCTA, (bf.x + bc.x) / 2, bf.y, label: $"{nomC} — froid {kw(bf)} / chaud {kw(bc)}"));
            bf.label = $"BF{n}"; bc.label = $"BC{n}"; bf.info = ""; bc.info = "";
            bf.sansFleche = true; bc.sansFleche = true; bf.mirror = true; bc.mirror = true;
        }
        // Les chandelles chaudes montent maintenant à travers le départ froid : la régulation locale des CTA est reposée en tenant compte d'elles
        var proches = s.items.Where(i => i.kind == SymbolKind.regulateur && i.label.StartsWith("Rég ") && paires.Any(pp => Math.Abs(s.item(pp.chaude)!.x - i.x) < 260 && Math.Abs(s.item(pp.chaude)!.y - i.y) < 400)).Select(i => i.id).ToHashSet();
        s.pipes.RemoveAll(p => p.role == PipeRole.signal && (proches.Contains(p.from) || proches.Contains(p.to)));
        s.items.RemoveAll(i => proches.Contains(i.id));
        PidGen.SchemaGenerator.cablerRegulation(new PidGen.SchemaGenerator.B(s), 0, 0);
    }

    /// Organes des chandelles d'une batterie : en descendant de ses piquages par les organes, les coudes et les piquages d'instruments,
    /// jusqu'au rail (nœud où se rejoignent plus de deux conduites). Les blocs de régulation reliés suivent.
    public static List<SchemaItem> chandelle(Schema s, SchemaItem bat)
    {
        bool impasse(SchemaItem x) => x.kind != SymbolKind.noeud && (x.kind.ports.Count == 1 || x.kind == SymbolKind.sonde);
        var vus = new HashSet<string> { bat.id }; var file = new Queue<SchemaItem>(); file.Enqueue(bat); var res = new List<SchemaItem>();
        while (file.Count > 0)
        {
            var it = file.Dequeue();
            foreach (var p in s.pipes.Where(p => p.from == it.id || p.to == it.id))
            {
                var o = s.item(p.from == it.id ? p.to : p.from); if (o == null || vus.Contains(o.id)) continue;
                if (p.role == PipeRole.signal) { if (o.kind == SymbolKind.regulateur && o.label.StartsWith("Rég ")) { vus.Add(o.id); res.Add(o); } continue; }
                // On ne suit que la verticale de la chandelle (le rail et les lignes horizontales n'en font pas partie), sauf vers un instrument
                var rt = SchemaGeo.route(s, p);
                if (!impasse(o) && !(rt.Count == 2 && Math.Abs(rt[0].x - rt[1].x) < 0.5)) continue;
                if (o.kind == SymbolKind.noeud)
                {
                    var enLigne = s.pipes.Count(q => q.role != PipeRole.signal && (q.from == o.id || q.to == o.id) && !impasse(s.item(q.from == o.id ? q.to : q.from)!));
                    if (enLigne > 2) continue;   // le rail
                    // piquage sur le rail : une autre conduite en ligne repart à l'horizontale
                    if (s.pipes.Any(q => q.id != p.id && q.role != PipeRole.signal && (q.from == o.id || q.to == o.id) && !impasse(s.item(q.from == o.id ? q.to : q.from)!)
                        && SchemaGeo.route(s, q) is var rq && !(rq.Count == 2 && Math.Abs(rq[0].x - rq[1].x) < 0.5))) continue;
                }
                else if (!impasse(o) && (o.kind.ports.Count < 2 || Topologie.estGenerateur(o) || o.kind == SymbolKind.ballonTampon || o.kind == SymbolKind.bouteilleMelange)) continue;
                vus.Add(o.id); res.Add(o);
                if (!impasse(o)) file.Enqueue(o);
                else file.Enqueue(o);   // sonde : son bloc de régulation suit
            }
        }
        return res;
    }

    /// Bornes verticales d'un schéma (pour poser le suivant dessous).
    public static (double bas, double haut) hauteur(Schema s) { var b = SchemaGeo.bounds(s); return (b.minY, b.maxY); }
}
