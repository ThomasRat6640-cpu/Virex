// Écrivain DXF commun (AutoCAD R12, ASCII, mm papier) : encodage des accents, primitives, blocs à attributs, en-tête, tables.
// Une seule chaîne pour les P&ID (PidDxf.cs) et les schémas électriques (Elec/DxfElec.cs).
using System.Globalization;
using System.Text;

namespace Virex.Core;

public sealed class DxfEcrivain
{
    static readonly CultureInfo inv = CultureInfo.InvariantCulture;
    public static string F(double v) => v.ToString("F3", inv);

    /// Texte DXF ASCII : les accents passent en \U+XXXX (lu par AutoCAD).
    public static string enc(string s)
    {
        var b = new StringBuilder();
        foreach (var ch in normaliser(s))
        {
            if (ch < 128) b.Append(ch); else b.Append("\\U+").Append(((int)ch).ToString("X4"));
        }
        return b.ToString();
    }

    /// Caractères que la police ISO d'AutoCAD n'a pas, remplacés : ce que l'on relira dans le DXF.
    public static string normaliser(string s) => s.Replace("×", "x").Replace("Δ", "d").Replace("θ", "t").Replace("−", "-").Replace("·", "-").Replace("’", "'").Replace("«", "\"").Replace("»", "\"");

    public readonly StringBuilder e = new();

    public void L(double x1, double y1, double x2, double y2, string layer) =>
        e.Append($"0\nLINE\n8\n{layer}\n10\n{F(x1)}\n20\n{F(y1)}\n30\n0.0\n11\n{F(x2)}\n21\n{F(y2)}\n31\n0.0\n");

    /// Trait pointillé en segments (sans type de ligne, lisible partout).
    public void Dash(double x1, double y1, double x2, double y2, string layer, double d, double g)
    {
        double len = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
        if (len < 1e-6) return;
        int n = Math.Max(1, (int)Math.Round((len + g) / (d + g)));
        double pas = (len + g) / n, plein = Math.Max(pas - g, pas * 0.5);
        for (int i = 0; i < n; i++)
        {
            double t0 = i * pas / len, t1 = Math.Min(1, (i * pas + plein) / len);
            L(x1 + (x2 - x1) * t0, y1 + (y2 - y1) * t0, x1 + (x2 - x1) * t1, y1 + (y2 - y1) * t1, layer);
        }
    }

    public void Circle(double x, double y, double r, string layer) => e.Append($"0\nCIRCLE\n8\n{layer}\n10\n{F(x)}\n20\n{F(y)}\n30\n0.0\n40\n{F(r)}\n");

    /// Triangle plein (SOLID : sommets 1, 2, 3, 3).
    public void Solid3(double x1, double y1, double x2, double y2, double x3, double y3, string layer) =>
        e.Append($"0\nSOLID\n8\n{layer}\n10\n{F(x1)}\n20\n{F(y1)}\n30\n0.0\n11\n{F(x2)}\n21\n{F(y2)}\n31\n0.0\n12\n{F(x3)}\n22\n{F(y3)}\n32\n0.0\n13\n{F(x3)}\n23\n{F(y3)}\n33\n0.0\n");

    /// Texte : `x, y` = point de la ligne de base ; align 0 gauche, 1 centre, 2 droite ; angle en degrés.
    public void Text(string str, double x, double y, double h, string layer, int align = 0, double angle = 0) =>
        e.Append($"0\nTEXT\n8\n{layer}\n10\n{F(x)}\n20\n{F(y)}\n30\n0.0\n40\n{F(h)}\n1\n{enc(str)}\n" + (angle != 0 ? $"50\n{F(angle)}\n" : "") + "7\nISO\n" +
                 (align == 0 ? "" : $"72\n{align}\n11\n{F(x)}\n21\n{F(y)}\n31\n0.0\n"));

    /// Définition d'attribut dans un bloc (invisible par défaut : la valeur vit dans l'INSERT).
    public void AttDef(string tag, string prompt, double h) =>
        e.Append($"0\nATTDEF\n8\n0\n10\n0.0\n20\n0.0\n30\n0.0\n40\n{F(h)}\n1\n\n3\n{enc(prompt)}\n2\n{tag}\n70\n1\n7\nISO\n");

    /// Insertion d'un bloc suivie de ses attributs.
    public void Insert(string bloc, double x, double y, string layer, IEnumerable<(string tag, string valeur, double x, double y, double h, int align, double angle, bool visible)> attributs)
    {
        var l = attributs.ToList();
        e.Append($"0\nINSERT\n8\n{layer}\n" + (l.Count > 0 ? "66\n1\n" : "") + $"2\n{bloc}\n10\n{F(x)}\n20\n{F(y)}\n30\n0.0\n");
        foreach (var a in l)
            e.Append($"0\nATTRIB\n8\n{layer}\n10\n{F(a.x)}\n20\n{F(a.y)}\n30\n0.0\n40\n{F(a.h)}\n1\n{enc(a.valeur)}\n2\n{a.tag}\n70\n{(a.visible ? 0 : 1)}\n" +
                     (a.angle != 0 ? $"50\n{F(a.angle)}\n" : "") + "7\nISO\n" + (a.align == 0 ? "" : $"72\n{a.align}\n11\n{F(a.x)}\n21\n{F(a.y)}\n31\n0.0\n"));
        if (l.Count > 0) e.Append($"0\nSEQEND\n8\n{layer}\n");
    }

    /// Fichier complet : en-tête (format W × H mm), tables (types de ligne, calques, style ISO), blocs, entités.
    public static string fichier(double W, double H, IEnumerable<(string nom, int couleur)> calques, string entites, string? blocs = null)
    {
        var c = calques.ToList();
        var o = new StringBuilder();
        o.Append("0\nSECTION\n2\nHEADER\n9\n$ACADVER\n1\nAC1009\n9\n$INSUNITS\n70\n4\n");
        o.Append($"9\n$EXTMIN\n10\n0.0\n20\n0.0\n30\n0.0\n9\n$EXTMAX\n10\n{F(W)}\n20\n{F(H)}\n30\n0.0\n9\n$LIMMIN\n10\n0.0\n20\n0.0\n9\n$LIMMAX\n10\n{F(W)}\n20\n{F(H)}\n0\nENDSEC\n");
        o.Append("0\nSECTION\n2\nTABLES\n");
        o.Append("0\nTABLE\n2\nLTYPE\n70\n1\n0\nLTYPE\n2\nCONTINUOUS\n70\n0\n3\nSolid line\n72\n65\n73\n0\n40\n0.0\n0\nENDTAB\n");
        o.Append($"0\nTABLE\n2\nLAYER\n70\n{c.Count}\n");
        foreach (var (n, col) in c) o.Append($"0\nLAYER\n2\n{n}\n70\n0\n62\n{col}\n6\nCONTINUOUS\n");
        o.Append("0\nENDTAB\n");
        o.Append("0\nTABLE\n2\nSTYLE\n70\n1\n0\nSTYLE\n2\nISO\n70\n0\n40\n0.0\n41\n1.0\n50\n0.0\n71\n0\n42\n2.5\n3\nisocp.shx\n4\n\n0\nENDTAB\n");
        o.Append("0\nENDSEC\n");
        if (blocs != null) o.Append("0\nSECTION\n2\nBLOCKS\n").Append(blocs).Append("0\nENDSEC\n");
        o.Append("0\nSECTION\n2\nENTITIES\n");
        o.Append(entites);
        o.Append("0\nENDSEC\n0\nEOF\n");
        return o.ToString();
    }
}
