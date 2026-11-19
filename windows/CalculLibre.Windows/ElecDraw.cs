// Dessin d'un schéma électrique unifilaire : arrivée, interrupteurs différentiels, disjoncteurs, départs.
// Le tableau et ses calculs viennent du cœur (Elec.compute). Aucun calcul ici.
using CalculLibre.Core;

namespace CalculLibre.Windows;

static class ElecDraw
{
    const double Col = 40, Marge = 30, Ecart = 26, LargeurMin = 130, Haut = 410;
    // Niveaux, comptés depuis le haut de la feuille
    const double NArrivee = 34, NBus = 96, NDiff = 124, NSousBus = 156, NDisj = 182, NDepart = 214, NTexte = 222;

    /// Le dessin seul (pour l'écran ou pour le PDF).
    public static Sk Sketch(ElecTableau t, ElecResultats r)
    {
        var largeurs = r.groupes.Select(g => Math.Max(LargeurMin, g.lignes.Count * Col)).ToList();
        double largeur = Math.Max(560, 2 * Marge + largeurs.Sum() + Ecart * Math.Max(0, largeurs.Count - 1));
        var sk = new Sk(largeur, Haut);
        try { Draw(sk, t, r, largeurs); } catch (Exception) { }
        return sk;
    }

    static void Draw(Sk sk, ElecTableau t, ElecResultats r, List<double> largeurs)
    {
        double Y(double haut) => Haut - haut;
        void Fil(double x, double h0, double h1) => sk.line(new P(x, Y(h0)), new P(x, Y(h1)), Sk.ink, 1.1);

        // Arrivée du réseau et disjoncteur de branchement
        double xa = Marge + Col / 2;
        sk.text(t.name, new P(Marge, Y(14)), 11, Sk.ink, bold: true, v: VA.middle);
        sk.arrow(new P(xa, Y(NArrivee - 8)), new P(xa, Y(NArrivee + 6)), Sk.ink, 1.1, 5);
        Fil(xa, NArrivee, NArrivee + 16);
        Disjoncteur(sk, new P(xa, Y(NArrivee + 31)));
        Fil(xa, NArrivee + 46, NBus);
        sk.text("Disjoncteur de branchement", new P(xa + 14, Y(NArrivee + 25)), 8, Sk.ink, bold: true, v: VA.middle);
        sk.text($"Réglage {Fmt.n(r.branchement, 0)} A · {(r.tri ? "triphasé 400 V" : "monophasé 230 V")} · abonnement {Fmt.n(t.abonnement, 0)} kVA",
                new P(xa + 14, Y(NArrivee + 37)), 7.5, Sk.soft, v: VA.middle);

        // Jeu de barres principal, puis un interrupteur différentiel par groupe
        double x0 = Marge, xDernier = xa;
        var departs = new List<(double x, ElecGroupe g)>();
        for (int k = 0; k < r.groupes.Count; k++)
        {
            departs.Add((x0, r.groupes[k]));
            xDernier = x0 + Col / 2;
            x0 += largeurs[k] + Ecart;
        }
        sk.line(new P(xa, Y(NBus)), new P(xDernier, Y(NBus)), Sk.ink, 1.8);

        foreach (var (gx, g) in departs)
        {
            double xi = gx + Col / 2;
            Fil(xi, NBus, NDiff - 15);
            sk.circle(new P(xi, Y(NBus)), 1.8, Sk.ink, null);
            Differentiel(sk, new P(xi, Y(NDiff)));
            Fil(xi, NDiff + 15, NSousBus);
            sk.text($"{g.repere} · {Fmt.n(g.calibre, 0)} A", new P(xi + 12, Y(NDiff - 6)), 8, Sk.ink, bold: true, v: VA.middle);
            sk.text($"30 mA · type {(g.typeA ? "A" : "AC")}{(g.tetra ? " · 4 pôles" : "")}", new P(xi + 12, Y(NDiff + 6)), 7.5, Sk.soft, v: VA.middle);
            sk.line(new P(xi, Y(NSousBus)), new P(gx + Col * (g.lignes.Count - 0.5), Y(NSousBus)), Sk.ink, 1.8);

            for (int k = 0; k < g.lignes.Count; k++)
            {
                var l = g.lignes[k];
                double x = gx + Col * (k + 0.5);
                sk.circle(new P(x, Y(NSousBus)), 1.8, Sk.ink, null);
                Fil(x, NSousBus, NDisj - 15);
                Disjoncteur(sk, new P(x, Y(NDisj)));
                Fil(x, NDisj + 15, NDepart);
                sk.path([new P(x - 3, Y(NDepart - 4)), new P(x, Y(NDepart + 1)), new P(x + 3, Y(NDepart - 4))], null, close: true, fill: Sk.ink);
                // Textes verticaux, lus de bas en haut : repère et nom, puis protection et câble
                sk.text(Sk.fitted($"{l.repere}  {Elec.nom(l)}", Haut - NTexte - 22, 8, true), new P(x - 7, Y(NTexte)), 8, Sk.ink, bold: true, h: HA.right, v: VA.middle, angle: 90);
                string detail = $"{Fmt.n(l.calibre, 0)} A {l.courbe} · {l.cable}" + (r.tri ? " · " + l.phase : "");
                sk.text(detail, new P(x + 7, Y(NTexte)), 7.5, l.sectionAugmentee ? Sk.orange : Sk.soft, h: HA.right, v: VA.middle, angle: 90);
            }
        }
        sk.text("Schéma de principe — à faire valider par un électricien qualifié", new P(sk.bounds.maxX - Marge, Y(Haut - 10)), 7, Sk.soft, h: HA.right, v: VA.middle);
    }

    /// Disjoncteur (vue unifilaire) : contact ouvert et croix, sur 30 de haut autour de `c`.
    internal static void Disjoncteur(Sk sk, P c)
    {
        sk.line(new P(c.x, c.y + 15), new P(c.x, c.y + 7), Sk.ink, 1.1);
        sk.line(new P(c.x - 2.6, c.y + 9.6), new P(c.x + 2.6, c.y + 4.4), Sk.ink, 1.1);
        sk.line(new P(c.x - 2.6, c.y + 4.4), new P(c.x + 2.6, c.y + 9.6), Sk.ink, 1.1);
        sk.line(new P(c.x, c.y - 7), new P(c.x - 7.5, c.y + 6), Sk.ink, 1.1);
        sk.line(new P(c.x, c.y - 7), new P(c.x, c.y - 15), Sk.ink, 1.1);
    }

    /// Interrupteur différentiel : contact ouvert, tore sur le conducteur et liaison en pointillé vers le contact.
    internal static void Differentiel(Sk sk, P c)
    {
        sk.line(new P(c.x, c.y + 15), new P(c.x, c.y + 7), Sk.ink, 1.1);
        sk.line(new P(c.x, c.y - 5), new P(c.x - 7.5, c.y + 7), Sk.ink, 1.1);
        sk.line(new P(c.x, c.y - 5), new P(c.x, c.y - 15), Sk.ink, 1.1);
        sk.circle(new P(c.x, c.y - 10.5), 3.4, null, Sk.ink, 1);
        sk.path([new P(c.x - 3.4, c.y - 10.5), new P(c.x - 10, c.y - 10.5), new P(c.x - 10, c.y + 1), new P(c.x - 3.75, c.y + 1)], Sk.ink, w: 0.7, dash: [2, 1.5]);
    }
}
