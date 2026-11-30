// Dessin d'un plan électrique mis en page par le cœur (core/Elec/Plan.cs) : folios, traits, textes, symboles et attributs.
// Aucune position n'est calculée ici : l'écran, le PDF et le DXF montrent le même plan.
using Virex.Core.Electrique;
using Color = global::Windows.UI.Color;

namespace Virex.Windows;

static class PlanDraw
{
    /// Pixels par millimètre de papier.
    const double k = 2.4;

    /// Tous les folios du plan, l'un sous l'autre (le folio 1 en haut).
    public static Sk Sketch(PlanElec p)
    {
        int n = Math.Max(1, p.folios.Count);
        double W = 420 * k, Hf = 297 * k;
        var sk = new Sk(W, Hf * n);
        try { for (int i = 0; i < p.folios.Count; i++) Folio(sk, p.folios[i], (n - 1 - i) * Hf); } catch (Exception) { }
        return sk;
    }

    /// Un folio seul (une page de PDF).
    public static Sk SketchFolio(Folio f)
    {
        var sk = new Sk(420 * k, 297 * k);
        try { Folio(sk, f, 0); } catch (Exception) { }
        return sk;
    }

    /// Plan PDF : une page A3 par folio, à la même place que dans le DXF.
    public static void Pdf(string chemin, PlanElec p) => NotePdf.WritePlan(chemin, p.objet, p.folios.Select(SketchFolio).ToList());

    static Color Couleur(string calque) => calque switch { Plan.Lterre => Sk.green, Plan.Lpuis => Sk.red, Plan.Ltbt => Sk.blue, _ => Sk.ink };

    static void Folio(Sk sk, Folio f, double oy)
    {
        P Pt(double x, double y) => new(x * k, y * k + oy);
        foreach (var t in f.traits) sk.line(Pt(t.x1, t.y1), Pt(t.x2, t.y2), Couleur(t.calque), Math.Max(0.6, t.epaisseur * k), t.pointille ? [4, 3] : null);
        foreach (var t in f.textes) Texte(sk, t.t, Pt(t.x, t.y), t.h, t.align, t.angle, t.gras, Couleur(t.calque));
        foreach (var o in f.objets)
        {
            var c = Couleur(o.calque);
            foreach (var pr in Plan.symbole(o.symbole))
            {
                var q = pr.p;
                switch (pr.type)
                {
                    case "line": sk.line(Pt(o.x + q[0], o.y + q[1]), Pt(o.x + q[2], o.y + q[3]), c, 1.1); break;
                    case "dash": sk.path(Enumerable.Range(0, q.Length / 2).Select(i => Pt(o.x + q[2 * i], o.y + q[2 * i + 1])), c, w: 0.7, dash: [2, 1.5]); break;
                    case "circle": sk.circle(Pt(o.x + q[0], o.y + q[1]), pr.r * k, null, c, 1); break;
                    case "solid": sk.path([Pt(o.x + q[0], o.y + q[1]), Pt(o.x + q[2], o.y + q[3]), Pt(o.x + q[4], o.y + q[5])], null, close: true, fill: c); break;
                    case "text": Texte(sk, pr.t, Pt(o.x + q[0], o.y + q[1]), pr.r, 1, 0, false, c); break;
                    case "rect": var a = Pt(o.x + q[0], o.y + q[1]); sk.rect(new R(a.x, a.y, q[2] * k, q[3] * k), Sk.white, c, 1); break;
                }
            }
            foreach (var e in o.etiquettes.Where(e => o.attributs.ContainsKey(e.attribut)))
                Texte(sk, o.attributs[e.attribut], Pt(o.x + e.dx, o.y + e.dy), e.h, e.align, e.angle, e.gras, Sk.ink);
        }
    }

    /// Export AutoCAD : un DXF par folio (blocs à attributs, calques ELEC-*), par l'écrivain commun des P&ID. Le folio 1 au nom choisi, les suivants « -2 », « -3 »…
    public static async Task Dxf(Microsoft.UI.Xaml.Window fenetre, string nom, PlanElec p, Microsoft.UI.Xaml.Controls.StackPanel sortie)
    {
        var chemin = await Fichiers.Enregistrer(fenetre, nom + " - plan", "Plan AutoCAD (DXF)", ".dxf");
        if (chemin == null) return;
        try
        {
            var dxf = DxfElec.folios(p);
            for (int i = 0; i < dxf.Count; i++)
                File.WriteAllText(i == 0 ? chemin : System.IO.Path.Combine(System.IO.Path.GetDirectoryName(chemin)!, System.IO.Path.GetFileNameWithoutExtension(chemin) + $"-{i + 1}.dxf"), dxf[i]);
            sortie.Children.Insert(0, Ui.Info(true, dxf.Count > 1 ? $"Plan enregistré ({dxf.Count} folios)" : "Plan enregistré", chemin, chemin));
        }
        catch (Exception e) { sortie.Children.Insert(0, Ui.Info(false, "DXF impossible", e.Message)); }
    }

    /// Texte posé sur sa ligne de base, comme dans le DXF (hauteur des majuscules ≈ 0,7 × la taille de police).
    static void Texte(Sk sk, string s, P p, double h, int align, double angle, bool gras, Color c) =>
        sk.text(s, p, h * k / 0.7, c, gras, align == 1 ? HA.center : align == 2 ? HA.right : HA.left, VA.bottom, angle);
}
