// Dessins du tableau électrique tel que réalisé : le schéma unifilaire (plan du cœur), l'aperçu des étiquettes, et le PDF des
// étiquettes à l'échelle 1 (à imprimer et découper). Les appareils et leurs liens viennent du cœur (Tableau). Aucun calcul ici.
using Virex.Core;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace Virex.Windows;

static class TableauDraw
{
    /// Le schéma unifilaire tel que réalisé : arbre d'amont et mise en page du cœur (core/Elec/Plan.cs).
    public static Sk Unifilaire(TableauReel t, TableauResultats r) => PlanDraw.Sketch(Virex.Core.Electrique.Plan.tableauRealise(t, r));

    // MARK: Étiquettes

    /// Aperçu à l'écran : chaque rangée comme une bande de modules, une étiquette au-dessus de chaque appareil.
    public static Sk Apercu(TableauReel t, List<Tableau.Etiquette> etiquettes)
    {
        const double module = 24, hauteur = 46, marge = 16;
        int rangees = etiquettes.Select(e => e.rangee).DefaultIfEmpty(1).Max();
        double largeur = Math.Max(t.modulesParRangee, etiquettes.Select(e => e.debut + e.largeur).DefaultIfEmpty(0).Max()) * module;
        var sk = new Sk(largeur + 2 * marge + 60, rangees * (hauteur + 18) + 2 * marge);
        double H = sk.bounds.height;
        for (int n = 1; n <= rangees; n++)
        {
            double y = H - marge - n * (hauteur + 18) + 18;
            sk.text($"Rangée {n}", new P(marge, y + hauteur / 2), 8, Sk.soft, v: VA.middle);
            sk.rect(new R(marge + 60, y, t.modulesParRangee * module, hauteur), Sk.gray(0.97), Sk.faint, 0.6);
            foreach (var e in etiquettes.Where(e => e.rangee == n))
            {
                var r = new R(marge + 60 + e.debut * module, y, e.largeur * module, hauteur);
                sk.rect(r, Sk.white, Sk.ink, 0.9);
                sk.text(Sk.fitted(e.repere, r.width - 4, 9, true), new P(r.midX, r.maxY - 9), 9, Sk.ink, bold: true, h: HA.center, v: VA.middle);
                sk.text(Sk.fitted(e.texte, r.width - 4, 6.5), new P(r.midX, r.midY - 2), 6.5, Sk.ink, h: HA.center, v: VA.middle);
                sk.text(Sk.fitted(e.caracteristiques, r.width - 4, 6), new P(r.midX, r.minY + 7), 6, Sk.soft, h: HA.center, v: VA.middle);
            }
        }
        return sk;
    }

    /// PDF des étiquettes à l'échelle 1 : une bande par rangée, chaque étiquette aussi large que son appareil
    /// (modules × `pas` mm). Une ligne de contrôle de 100 mm permet de vérifier l'impression (à 100 %, sans ajustement).
    public static void EtiquettesPdf(string chemin, TableauReel t, List<Tableau.Etiquette> etiquettes, double pas, double hauteur = 14)
    {
        var doc = new PdfDocument();
        doc.Info.Title = "Étiquettes - " + t.name;
        doc.Info.Creator = "Virex";
        static double Mm(double mm) => XUnit.FromMillimeter(mm).Point;
        var noir = XBrushes.Black;
        var trait = new XPen(XColors.Black, 0.5);
        var gris = new XSolidBrush(XColor.FromArgb(110, 110, 110));
        PdfPage? page = null; XGraphics? g = null;
        double y = 0, largeurUtile = 0;
        void NouvellePage()
        {
            g?.Dispose();
            page = doc.AddPage();
            page.Size = PdfSharp.PageSize.A4;
            page.Orientation = PdfSharp.PageOrientation.Landscape;
            g = XGraphics.FromPdfPage(page);
            largeurUtile = page.Width.Millimeter - 20;
            y = 10;
            g.DrawString($"Étiquettes de repères - {t.name} - pas de {Fmt.n(pas, 1)} mm par module", PdfFonts.Get(9, true), noir, Mm(10), Mm(y) + 9);
            y += 9;
        }
        NouvellePage();
        foreach (var rangee in etiquettes.GroupBy(e => e.rangee).OrderBy(x => x.Key))
        {
            // Une rangée trop longue pour la page est coupée en plusieurs bandes
            var bandes = new List<List<Tableau.Etiquette>> { new() };
            double depuis = 0;
            foreach (var e in rangee)
            {
                if ((e.debut + e.largeur - depuis) * pas > largeurUtile && bandes[^1].Count > 0) { bandes.Add([]); depuis = e.debut; }
                bandes[^1].Add(e);
            }
            foreach (var bande in bandes)
            {
                if (y + hauteur + 12 > page!.Height.Millimeter - 22) NouvellePage();
                g!.DrawString($"Rangée {rangee.Key}", PdfFonts.Get(7), gris, Mm(10), Mm(y) + 8);
                y += 4;
                double origine = bande[0].debut;
                foreach (var e in bande)
                {
                    double x = 10 + (e.debut - origine) * pas, l = e.largeur * pas;
                    var r = new XRect(Mm(x), Mm(y), Mm(l), Mm(hauteur));
                    g.DrawRectangle(trait, r);
                    Ecrire(g, e.repere, r, Mm(1.2), 9, true, noir);
                    Ecrire(g, e.texte, new XRect(r.X, r.Y + Mm(5.2), r.Width, Mm(4.5)), 0, 6.5, false, noir);
                    Ecrire(g, e.caracteristiques, new XRect(r.X, r.Y + Mm(9.4), r.Width, Mm(4)), 0, 6, false, gris);
                }
                y += hauteur + 6;
            }
        }
        // Ligne de contrôle de l'échelle
        double yc = page!.Height.Millimeter - 14;
        g!.DrawLine(new XPen(XColors.Black, 0.8), Mm(10), Mm(yc), Mm(110), Mm(yc));
        g.DrawLine(trait, Mm(10), Mm(yc - 2), Mm(10), Mm(yc + 2));
        g.DrawLine(trait, Mm(110), Mm(yc - 2), Mm(110), Mm(yc + 2));
        g.DrawString("Cette ligne doit mesurer 100 mm. Sinon, réimprimer à 100 % (taille réelle), sans « ajuster à la page ».", PdfFonts.Get(7), gris, Mm(114), Mm(yc) + 3);
        g.Dispose();
        doc.Save(chemin);
    }

    /// Texte centré dans une case, réduit pour tenir sur sa largeur.
    static void Ecrire(XGraphics g, string texte, XRect r, double haut, double taille, bool gras, XBrush pinceau)
    {
        if (texte.Length == 0) return;
        double t = taille;
        var police = PdfFonts.Get(t, gras);
        while (t > 4 && g.MeasureString(texte, police).Width > r.Width - 2) { t -= 0.5; police = PdfFonts.Get(t, gras); }
        string s = texte;
        while (s.Length > 2 && g.MeasureString(s, police).Width > r.Width - 2) s = s[..^2] + "…";
        double w = g.MeasureString(s, police).Width;
        g.DrawString(s, police, pinceau, r.X + (r.Width - w) / 2, r.Y + haut + t);
    }
}
