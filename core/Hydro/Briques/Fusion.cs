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
        int k = 0;
        foreach (var p in s.pipes.Where(p => p.role != PipeRole.signal))
            if (p.label.StartsWith("T") && p.label.Length > 1 && p.label[1..].All(char.IsDigit)) p.label = "T" + (++k);
    }

    /// Bornes verticales d'un schéma (pour poser le suivant dessous).
    public static (double bas, double haut) hauteur(Schema s) { var b = SchemaGeo.bounds(s); return (b.minY, b.maxY); }
}
