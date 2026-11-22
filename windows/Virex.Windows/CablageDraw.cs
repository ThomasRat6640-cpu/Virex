// Dessin du câblage électrique d'une chaufferie : chaque régulateur, ses bornes, et un câble par appareil.
// Les liaisons viennent du cœur (Cablage.compute). Aucun calcul ici.
using Virex.Core;

namespace Virex.Windows;

static class CablageDraw
{
    const double Col = 78, Marge = 30, Ecart = 40, LargeurMin = 230, Haut = 500;
    // Niveaux, comptés depuis le haut de la feuille
    const double NAlim = 40, NRegHaut = 50, NRegBas = 104, NBoiteHaut = 296, NBoiteBas = 330;

    public static Sk Sketch(string titre, CablageResultats r)
    {
        var largeurs = r.regulateurs.Select(g => Math.Max(LargeurMin, g.liaisons.Count * Col)).ToList();
        var sk = new Sk(Math.Max(560, 2 * Marge + largeurs.Sum() + Ecart * Math.Max(0, largeurs.Count - 1)), Haut);
        try { Draw(sk, titre, r, largeurs); } catch (Exception) { }
        return sk;
    }

    static void Draw(Sk sk, string titre, CablageResultats r, List<double> largeurs)
    {
        double Y(double haut) => Haut - haut;
        sk.text(titre, new P(Marge, Y(14)), 11, Sk.ink, bold: true, v: VA.middle);

        double x0 = Marge;
        for (int n = 0; n < r.regulateurs.Count; n++)
        {
            var g = r.regulateurs[n];
            double large = g.liaisons.Count * Col;
            var alim = n < r.alimentations.Count ? r.alimentations[n] : null;
            if (alim != null) sk.text($"Alimentation 230 V · {alim.cable} · {alim.protection.Replace("Disjoncteur", "disjoncteur")}", new P(x0, Y(NAlim)), 7, Sk.soft, v: VA.middle);

            // Le régulateur : un boîtier, son nom, ses entrées et sorties, puis les bornes au-dessus de chaque câble
            var boitier = new R(x0, Y(NRegBas), Math.Max(large, LargeurMin), NRegBas - NRegHaut);
            sk.rect(boitier, Sk.gray(0.96), Sk.ink, 1.1, 4);
            sk.text(g.label, new P(x0 + 8, Y(NRegHaut + 12)), 9, Sk.ink, bold: true, v: VA.middle);
            sk.text($"{g.entreesSonde} entrée(s) sonde · {g.entreesContact} entrée(s) tout ou rien · {g.sortiesRelais} sortie(s) relais{(g.sortiesAnalogiques > 0 ? $" · {g.sortiesAnalogiques} sortie(s) analogique(s)" : "")}", new P(x0 + 8, Y(NRegHaut + 25)), 7, Sk.soft, v: VA.middle);

            for (int k = 0; k < g.liaisons.Count; k++)
            {
                var l = g.liaisons[k];
                double x = x0 + Col * (k + 0.5);
                var couleur = l.puissance ? Sk.red : Sk.blue;
                sk.text(Sk.fitted(l.bornes, Col - 4, 6), new P(x, Y(NRegBas - 9)), 6, Sk.ink, h: HA.center, v: VA.middle);
                sk.rect(new R(x - 3, Y(NRegBas) - 3, 6, 6), Sk.white, Sk.ink, 0.8);
                sk.line(new P(x, Y(NRegBas + 3)), new P(x, Y(NBoiteHaut)), couleur, l.puissance ? 1.4 : 1.1, l.puissance ? null : [4, 3]);
                sk.text($"{l.repere} · {l.cable}", new P(x - 7, Y(NRegBas + 14)), 7, Sk.ink, h: HA.right, v: VA.middle, angle: 90);

                // L'appareil au bout du câble
                var boite = new R(x - (Col - 10) / 2, Y(NBoiteBas), Col - 10, NBoiteBas - NBoiteHaut);
                sk.rect(boite, Sk.white, Sk.ink, 1, 3);
                sk.text(Sk.fitted(l.appareil, Col - 14, 7.5, true), new P(x, Y(NBoiteHaut + 11)), 7.5, Sk.ink, bold: true, h: HA.center, v: VA.middle);
                sk.text(Sk.fitted(l.nom, Col - 14, 6), new P(x, Y(NBoiteHaut + 24)), 6, Sk.soft, h: HA.center, v: VA.middle);
                // Sa référence du catalogue, écrite verticalement sous l'appareil
                // « Générique - » (cœur après la PR 35) ou « Générique — » (avant) : préfixe retiré dans les deux cas
                string reference = l.reference.StartsWith("Générique - ") || l.reference.StartsWith("Générique — ") ? l.reference["Générique - ".Length..] : l.reference;
                sk.text(Sk.fitted(reference, Haut - NBoiteBas - 50, 6.5), new P(x, Y(NBoiteBas + 6)), 6.5, Sk.soft, h: HA.right, v: VA.middle, angle: 90);
            }
            x0 += largeurs[n] + Ecart;
        }

        // Légende des traits
        double yl = Y(Haut - 22);
        sk.line(new P(Marge, yl), new P(Marge + 26, yl), Sk.red, 1.4);
        sk.text("230 V", new P(Marge + 32, yl), 7, Sk.soft, v: VA.middle);
        sk.line(new P(Marge + 70, yl), new P(Marge + 96, yl), Sk.blue, 1.1, [4, 3]);
        sk.text("Très basse tension : sondes, contacts, bus (à séparer du 230 V)", new P(Marge + 102, yl), 7, Sk.soft, v: VA.middle);
        sk.text("Schéma de principe - à faire valider par un électricien qualifié", new P(sk.bounds.maxX - Marge, Y(Haut - 10)), 7, Sk.soft, h: HA.right, v: VA.middle);
    }
}
