// Dessins du tableau électrique tel que réalisé : le schéma unifilaire, l'aperçu des étiquettes, et le PDF des
// étiquettes à l'échelle 1 (à imprimer et découper). Les appareils et leurs liens viennent du cœur (Tableau). Aucun calcul ici.
using CalculLibre.Core;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace CalculLibre.Windows;

static class TableauDraw
{
    const double Col = 40, Marge = 30, Ecart = 22, Haut = 430;
    const double NArrivee = 34, NBus = 96, NTete = 124, NSousBus = 156, NApp = 182, NDepart = 214, NTexte = 222;

    /// Colonnes du schéma : chaque appareil amont (différentiel, sectionneur) avec ce qu'il alimente, et les appareils
    /// raccordés directement à l'arrivée, dans l'ordre du tableau.
    static List<(TableauDepart? tete, List<TableauDepart> aval)> Colonnes(TableauResultats r)
    {
        var l = new List<(TableauDepart?, List<TableauDepart>)>();
        foreach (var d in r.departs)
        {
            if (d.famille.amont) l.Add((d, r.groupes.First(g => g.tete == d).aval));
            else if (d.amont == null) l.Add((null, [d]));
        }
        return l;
    }

    public static Sk Unifilaire(TableauReel t, TableauResultats r)
    {
        var colonnes = Colonnes(r);
        var largeurs = colonnes.Select(c => Math.Max(c.tete != null ? 110 : Col, Math.Max(1, c.aval.Count) * Col)).ToList();
        double largeur = Math.Max(560, 2 * Marge + largeurs.Sum() + Ecart * Math.Max(0, largeurs.Count - 1));
        var sk = new Sk(largeur, Haut);
        try { Dessiner(sk, t, colonnes, largeurs); } catch (Exception) { }
        return sk;
    }

    static void Dessiner(Sk sk, TableauReel t, List<(TableauDepart? tete, List<TableauDepart> aval)> colonnes, List<double> largeurs)
    {
        double Y(double h) => Haut - h;
        void Fil(double x, double h0, double h1) => sk.line(new P(x, Y(h0)), new P(x, Y(h1)), Sk.ink, 1.1);
        double xa = Marge + Col / 2;
        sk.text(t.name, new P(Marge, Y(14)), 11, Sk.ink, bold: true, v: VA.middle);
        sk.arrow(new P(xa, Y(NArrivee - 8)), new P(xa, Y(NArrivee + 6)), Sk.ink, 1.1, 5);
        Fil(xa, NArrivee, NBus);
        sk.text("Arrivée (disjoncteur de branchement)", new P(xa + 12, Y(NArrivee + 12)), 8, Sk.ink, bold: true, v: VA.middle);
        sk.text("Schéma tel que relevé — les appareils sont ceux posés dans le tableau", new P(xa + 12, Y(NArrivee + 24)), 7, Sk.soft, v: VA.middle);

        double x0 = Marge, xDernier = xa;
        var positions = new List<double>();
        foreach (var l in largeurs) { positions.Add(x0); xDernier = x0 + Col / 2; x0 += l + Ecart; }
        sk.line(new P(xa, Y(NBus)), new P(xDernier, Y(NBus)), Sk.ink, 1.8);

        for (int k = 0; k < colonnes.Count; k++)
        {
            var (tete, aval) = colonnes[k];
            double gx = positions[k], xi = gx + Col / 2;
            sk.circle(new P(xi, Y(NBus)), 1.8, Sk.ink, null);
            if (tete != null)
            {
                Fil(xi, NBus, NTete - 15);
                if (tete.famille.differentiel) ElecDraw.Differentiel(sk, new P(xi, Y(NTete))); else ElecDraw.Disjoncteur(sk, new P(xi, Y(NTete)));
                Fil(xi, NTete + 15, NSousBus);
                sk.text($"{tete.appareil.repere} · {Tableau.caracteristiques(tete.appareil)}", new P(xi + 12, Y(NTete - 6)), 8, Sk.ink, bold: true, v: VA.middle);
                sk.text(tete.famille.nom + (tete.appareil.circuit.Length > 0 ? " · " + tete.appareil.circuit : ""), new P(xi + 12, Y(NTete + 6)), 7, Sk.soft, v: VA.middle);
                if (aval.Count > 0) sk.line(new P(xi, Y(NSousBus)), new P(gx + Col * (aval.Count - 0.5), Y(NSousBus)), Sk.ink, 1.8);
                for (int j = 0; j < aval.Count; j++) Depart(sk, aval[j], gx + Col * (j + 0.5), NSousBus, Y);
                if (aval.Count == 0) sk.text("(rien en aval)", new P(xi + 12, Y(NSousBus + 12)), 7, Sk.soft, v: VA.middle);
            }
            else Depart(sk, aval[0], xi, NBus, Y);
        }
        sk.text("Schéma de principe — à vérifier sur place et à faire valider par un électricien qualifié", new P(sk.bounds.maxX - Marge, Y(Haut - 10)), 7, Sk.soft, h: HA.right, v: VA.middle);
    }

    /// Un appareil sous son jeu de barres : symbole, départ, repère et caractéristiques écrits verticalement.
    static void Depart(Sk sk, TableauDepart d, double x, double barre, Func<double, double> Y)
    {
        void Fil(double h0, double h1) => sk.line(new P(x, Y(h0)), new P(x, Y(h1)), Sk.ink, 1.1);
        if (barre == NSousBus) sk.circle(new P(x, Y(NSousBus)), 1.8, Sk.ink, null);
        Fil(barre, NApp - 15);
        switch (d.famille.id)
        {
            case "disjoncteur": ElecDraw.Disjoncteur(sk, new P(x, Y(NApp))); break;
            case "disjDiff": ElecDraw.Differentiel(sk, new P(x, Y(NApp))); sk.text("×", new P(x + 3, Y(NApp - 10)), 8, Sk.ink, bold: true, v: VA.middle); break;
            default:
                Fil(NApp - 15, NApp - 9);
                sk.rect(new R(x - 9, Y(NApp + 9), 18, 18), Sk.white, Sk.ink, 1);
                sk.text(d.famille.prefixe, new P(x, Y(NApp)), 6.5, Sk.ink, bold: true, h: HA.center, v: VA.middle);
                Fil(NApp + 9, NApp + 15);
                break;
        }
        Fil(NApp + 15, NDepart);
        if (d.famille.id is "disjoncteur" or "disjDiff")
            sk.path([new P(x - 3, Y(NDepart - 4)), new P(x, Y(NDepart + 1)), new P(x + 3, Y(NDepart - 4))], null, close: true, fill: Sk.ink);
        string nom = d.appareil.circuit.Length > 0 ? d.appareil.circuit : d.famille.nom;
        sk.text(Sk.fitted($"{d.appareil.repere}  {nom}", Haut - NTexte - 22, 8, true), new P(x - 7, Y(NTexte)), 8, Sk.ink, bold: true, h: HA.right, v: VA.middle, angle: 90);
        string detail = Tableau.caracteristiques(d.appareil) + (d.appareil.section.Length > 0 ? " · " + d.appareil.section + " mm²" : "");
        if (detail.Length > 0) sk.text(detail, new P(x + 7, Y(NTexte)), 7.5, Sk.soft, h: HA.right, v: VA.middle, angle: 90);
    }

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
        doc.Info.Title = "Étiquettes — " + t.name;
        doc.Info.Creator = "CalculLibre";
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
            g.DrawString($"Étiquettes de repères — {t.name} — pas de {Fmt.n(pas, 1)} mm par module", PdfFonts.Get(9, true), noir, Mm(10), Mm(y) + 9);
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
