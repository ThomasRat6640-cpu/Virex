// Export AutoCAD des schémas électriques : un DXF par folio, par l'écrivain commun des P&ID (core/Dxf.cs).
// Chaque appareil est un bloc IEC 60617 (ELEC_DISJONCTEUR, ELEC_DIFFERENTIEL…) inséré avec ses valeurs en attributs
// (REPERE, CALIBRE, COURBE, SENSIBILITE, TYPE, SECTION, CIRCUIT, PIECES…), jamais en texte libre.
namespace Virex.Core.Electrique;

public static class DxfElec
{
    public static string nomBloc(Symbole s) => "ELEC_" + s switch
    {
        Symbole.Arrivee => "ARRIVEE", Symbole.Agcp => "AGCP", Symbole.Differentiel => "DIFFERENTIEL", Symbole.Disjoncteur => "DISJONCTEUR",
        Symbole.DisjDiff => "DISJONCTEUR_DIFF", Symbole.Interrupteur => "INTERRUPTEUR", Symbole.Parafoudre => "PARAFOUDRE", Symbole.Terre => "TERRE",
        Symbole.Depart => "DEPART", Symbole.Borne => "BORNE_IRVE", Symbole.Boite => "APPAREIL_MODULAIRE",
        Symbole.ContactKM => "CONTACTEUR", Symbole.RelaisThermique => "RELAIS_THERMIQUE", Symbole.Moteur => "MOTEUR", Symbole.Fusible => "FUSIBLE",
        Symbole.ContactNO => "CONTACT_NO", Symbole.ContactNF => "CONTACT_NF", Symbole.Bobine => "BOBINE", Symbole.Bornier => "BORNIER",
        Symbole.Disj3 => "DISJONCTEUR_3P", Symbole.Disj2 => "DISJONCTEUR_1PN", Symbole.KM3 => "CONTACTEUR_3P", Symbole.KM2 => "CONTACTEUR_2P",
        Symbole.Th3 => "RELAIS_THERMIQUE_3P", Symbole.Th2 => "RELAIS_THERMIQUE_2P", Symbole.Bornes4 => "BORNIER_3P_PE", Symbole.Bornes3 => "BORNIER_LN_PE",
        Symbole.Moteur3 => "MOTEUR_3", Symbole.Moteur1 => "MOTEUR_1", Symbole.Charge2 => "CHARGE_1P", _ => "APPAREIL",
    };

    static void Primitives(DxfEcrivain w, List<Prim> prims, double ox, double oy, string layer)
    {
        foreach (var p in prims)
        {
            var q = p.p;
            switch (p.type)
            {
                case "line": w.L(ox + q[0], oy + q[1], ox + q[2], oy + q[3], layer); break;
                case "dash": for (int k = 0; k + 3 < q.Length; k += 2) w.Dash(ox + q[k], oy + q[k + 1], ox + q[k + 2], oy + q[k + 3], layer, 0.6, 0.4); break;
                case "circle": w.Circle(ox + q[0], oy + q[1], p.r, layer); break;
                case "solid": w.Solid3(ox + q[0], oy + q[1], ox + q[2], oy + q[3], ox + q[4], oy + q[5], layer); break;
                case "text": w.Text(p.t, ox + q[0], oy + q[1], p.r, layer, 1); break;
                case "rect":
                    double x = ox + q[0], y = oy + q[1], wd = q[2], h = q[3];
                    w.L(x, y, x + wd, y, layer); w.L(x + wd, y, x + wd, y + h, layer); w.L(x + wd, y + h, x, y + h, layer); w.L(x, y + h, x, y, layer); break;
            }
        }
    }

    /// Le DXF d'un folio.
    public static string folio(PlanElec p, Folio f)
    {
        // Blocs : un par symbole utilisé, géométrie sur le calque 0 (elle prend le calque de l'insertion), avec les attributs qu'il porte
        var blocs = new DxfEcrivain();
        foreach (var g in f.objets.GroupBy(o => o.symbole).OrderBy(g => g.Key))
        {
            string nom = nomBloc(g.Key);
            var tags = g.SelectMany(o => o.attributs.Keys).Distinct().OrderBy(t => t, StringComparer.Ordinal).ToList();
            blocs.e.Append($"0\nBLOCK\n8\n0\n2\n{nom}\n70\n{(tags.Count > 0 ? 2 : 0)}\n10\n0.0\n20\n0.0\n30\n0.0\n3\n{nom}\n");
            Primitives(blocs, Plan.symbole(g.Key), 0, 0, "0");
            foreach (var t in tags) blocs.AttDef(t, t, 2);
            blocs.e.Append("0\nENDBLK\n8\n0\n");
        }
        var w = new DxfEcrivain();
        foreach (var t in f.traits)
            if (t.pointille) w.Dash(t.x1, t.y1, t.x2, t.y2, t.calque, 1.5, 1.0); else w.L(t.x1, t.y1, t.x2, t.y2, t.calque);
        foreach (var t in f.textes) w.Text(t.t, t.x, t.y, t.h, t.calque, t.align, t.angle);
        foreach (var o in f.objets)
        {
            // Attribut affiché : à la place de son étiquette ; les autres restent attachés au bloc, invisibles
            var vus = new HashSet<string>();
            var att = new List<(string, string, double, double, double, int, double, bool)>();
            foreach (var e in o.etiquettes.Where(e => o.attributs.ContainsKey(e.attribut) && vus.Add(e.attribut)))
                att.Add((e.attribut, o.attributs[e.attribut], o.x + e.dx, o.y + e.dy, e.h, e.align, e.angle, true));
            foreach (var (k, v) in o.attributs.Where(a => !vus.Contains(a.Key)))
                att.Add((k, v, o.x, o.y, 2, 0, 0, false));
            w.Insert(nomBloc(o.symbole), o.x, o.y, o.calque, att);
        }
        return DxfEcrivain.fichier(f.largeur, f.hauteur, [("0", 7), .. Plan.calques], w.e.ToString(), blocs.e.ToString());
    }

    public static List<string> folios(PlanElec p) => p.folios.Select(f => folio(p, f)).ToList();
}
