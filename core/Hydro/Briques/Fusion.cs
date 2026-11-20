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
                if (l.StartsWith(pre) && l.Length > pre.Length && l[pre.Length..].All(char.IsDigit)) it.label = pre + (++n);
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
        const double ecart = 85;
        var (f0, c0) = paires[0];
        var dx = froid.item(f0)!.x + ecart - chaud.item(c0)!.x;
        if (dx < 0) return dx;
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
        return 0;
    }
    /// Pose les caissons : la batterie chaude monte à la hauteur de sa batterie froide (ses chandelles restent droites et s'allongent),
    /// un caisson de CTA entoure les deux.
    public static void caissonsCta4Tubes(Schema s, List<(string froide, string chaude)> paires)
    {
        foreach (var (f, c) in paires)
        {
            var bf = s.item(f)!; var bc = s.item(c)!;
            bc.y = bf.y;
            var m = cleCta(bf.label).Trim().Split(' ');
            var nomC = m.Length >= 2 && m[^1].All(char.IsDigit) && m[^2].All(char.IsDigit) ? string.Join(" ", m[..^1]) + "." + m[^1] : string.Join(" ", m);
            // Posé en premier : il est dessiné sous les batteries
            s.items.Insert(0, new SchemaItem(SymbolKind.caissonCTA, (bf.x + bc.x) / 2, bf.y, label: nomC, info: "CTA 4 tubes : batterie froide et batterie chaude dans le même caisson"));
        }
        // Les chandelles chaudes montent maintenant à travers le départ froid : la régulation locale des CTA est reposée en tenant compte d'elles
        var proches = s.items.Where(i => i.kind == SymbolKind.regulateur && i.label.StartsWith("Rég ") && paires.Any(pp => Math.Abs(s.item(pp.chaude)!.x - i.x) < 260 && Math.Abs(s.item(pp.chaude)!.y - i.y) < 400)).Select(i => i.id).ToHashSet();
        s.pipes.RemoveAll(p => p.role == PipeRole.signal && (proches.Contains(p.from) || proches.Contains(p.to)));
        s.items.RemoveAll(i => proches.Contains(i.id));
        PidGen.SchemaGenerator.cablerRegulation(new PidGen.SchemaGenerator.B(s), 0, 0);
    }

    /// Bornes verticales d'un schéma (pour poser le suivant dessous).
    public static (double bas, double haut) hauteur(Schema s) { var b = SchemaGeo.bounds(s); return (b.minY, b.maxY); }
}
