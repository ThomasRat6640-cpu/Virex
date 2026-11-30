// Plan électrique : symboles IEC 60617 (en mm), arbre d'amont vérifié et mise en page en folios A3, avec cadre et cartouche.
// Une seule mise en page pour les trois vues (unifilaire, câblage de chaufferie, tableau réalisé), utilisée telle quelle par
// l'app Windows, l'app Mac (API elec.plan) et l'export DXF (blocs à attributs). Les interfaces ne calculent aucune position.
using System.Text.Json.Nodes;

namespace Virex.Core.Electrique;

public enum Symbole { Arrivee, Agcp, Differentiel, Disjoncteur, DisjDiff, Interrupteur, Parafoudre, Terre, Depart, Borne, Boite, Appareil,
    // Schéma développé (folios puissance et commande)
    ContactKM, RelaisThermique, Moteur, Fusible, ContactNO, ContactNF, Bobine, Bornier,
    // Multifilaire (folio puissance) : 3 = tripolaire (L1 L2 L3), 2 = phase + neutre ; pôles espacés de 4 mm
    Disj3, Disj2, KM3, KM2, Th3, Th2, Bornes4, Bornes3, Moteur3, Moteur1, Charge2 }

/// Primitive de dessin en mm, repère y vers le haut. type : line, dash, circle, solid (triangle plein), rect.
/// Pour « text » : p = position (ligne de base), r = hauteur, t = le texte (numéros de bornes dans les blocs).
public sealed record Prim(string type, double[] p, double r = 0, string t = "");

/// Texte d'un attribut : nom de l'attribut, décalage depuis l'objet, hauteur (mm), alignement (0 gauche, 1 centre, 2 droite), angle (degrés).
public sealed record Etiquette(string attribut, double dx, double dy, double h, int align = 0, double angle = 0, bool gras = false);

/// Un appareil posé : symbole, position, calque, attributs (valeurs du modèle) et place de leurs textes.
public sealed class Objet
{
    public Symbole symbole;
    public double x, y;
    public string calque = "ELEC-APPAREILS";
    public Dictionary<string, string> attributs = [];
    public List<Etiquette> etiquettes = [];
}

public sealed record Trait(double x1, double y1, double x2, double y2, string calque, bool pointille = false, double epaisseur = 0.35);
public sealed record Texte(string t, double x, double y, double h, string calque, int align = 0, double angle = 0, bool gras = false);

public sealed class Folio
{
    public int numero, total;
    public double largeur = 420, hauteur = 297;
    public string format = "A3";
    public List<Trait> traits = [];
    public List<Texte> textes = [];
    public List<Objet> objets = [];
}

public sealed class PlanElec
{
    public string titre = "", vue = "", objet = "";
    public List<Folio> folios = [];
    public List<string> alertes = [];
}

/// Un nœud de l'arbre d'amont : l'appareil et ce qu'il alimente.
public sealed class Noeud
{
    public Objet appareil = new();
    /// Ce qui est dessiné au bout du départ (départ, borne, terre), ou null pour un appareil de tête.
    public Objet? terminal;
    public List<Noeud> enfants = [];
    public double x, y;
    public int feuilles => enfants.Count == 0 ? 1 : enfants.Sum(e => e.feuilles);
}

public static partial class Plan
{
    public const string Lapp = "ELEC-APPAREILS", Lfil = "ELEC-CONDUCTEURS", Lterre = "ELEC-TERRE", Lrep = "ELEC-REPERES", Lcart = "ELEC-CARTOUCHE",
                        Ltbt = "ELEC-TBT", Lpuis = "ELEC-230V";
    /// Calques avec leur couleur AutoCAD (même charte que les P&ID : préfixe ELEC).
    public static readonly (string nom, int couleur)[] calques = [(Lapp, 7), (Lfil, 7), (Lterre, 3), (Lrep, 7), (Lcart, 7), (Ltbt, 5), (Lpuis, 1)];

    // MARK: Symboles (hauteur 10 mm : le conducteur entre en (0, 5) et sort en (0, −5))

    static Prim Li(params double[] p) => new("line", p);
    static readonly Prim[] Croix = [Li(-1, 1.5, 1, 3.5), Li(-1, 3.5, 1, 1.5)];
    static readonly Prim[] Contact = [Li(0, 5, 0, 2.5), Li(0, -2.5, -2.5, 2), Li(0, -2.5, 0, -5)];
    static readonly Prim[] Tore = [new("circle", [0, -3.6], 1.1), new("dash", [-1.1, -3.6, -3.6, -3.6, -3.6, -3.6, -3.6, 0, -3.6, 0, -1.3, 0])];

    public static List<Prim> symbole(Symbole s) => s switch
    {
        Symbole.Arrivee => [Li(0, 5, 0, -3), new("solid", [-1.3, -2, 1.3, -2, 0, -5])],
        Symbole.Disjoncteur => [.. Contact, .. Croix],
        Symbole.Differentiel => [.. Contact, .. Tore],
        Symbole.DisjDiff or Symbole.Agcp => [.. Contact, .. Croix, .. Tore],
        Symbole.Interrupteur => [.. Contact, Li(-1, 2.5, 1, 2.5)],
        Symbole.Parafoudre => [Li(0, 5, 0, 3), new("rect", [-1.5, -3, 3, 6]), Li(0, 2, 0, -1.5), new("solid", [-0.8, -0.8, 0.8, -0.8, 0, -2]), Li(0, -3, 0, -5)],
        Symbole.Terre => [Li(0, 5, 0, 0), Li(-2.5, 0, 2.5, 0), Li(-1.6, -1, 1.6, -1), Li(-0.7, -2, 0.7, -2)],
        Symbole.Depart => [Li(0, 5, 0, 0), new("solid", [-1, 1, 1, 1, 0, -1])],
        Symbole.Borne => [Li(0, 5, 0, 3.5), new("rect", [-3, -3.5, 6, 7]), Li(-1.8, 1.5, 0, -1.5), Li(0, -1.5, 1.8, 1.5)],
        Symbole.Boite => [Li(0, 5, 0, 3), new("rect", [-3, -3, 6, 6]), Li(0, -3, 0, -5)],
        Symbole.Appareil => [new("rect", [-6, -4, 12, 8])],
        // Contact principal de contacteur : contact à fermeture avec le demi-cercle de fonction contacteur
        Symbole.ContactKM => [Li(0, 5, 0, 2.5), Li(0, -2.5, -2.5, 2), Li(0, -2.5, 0, -5), new("circle", [0, 2.9], 0.5)],
        Symbole.RelaisThermique => [Li(0, 5, 0, 3), new("rect", [-2.5, -3, 5, 6]), Li(0, 3, 0, 1.2), Li(0, 1.2, 1.2, 1.2), Li(1.2, 1.2, 1.2, -1.2), Li(1.2, -1.2, 0, -1.2), Li(0, -1.2, 0, -3), Li(0, -3, 0, -5)],
        Symbole.Moteur => [Li(0, 5, 0, 3.5), new("circle", [0, 0], 3.5)],
        Symbole.Fusible => [Li(0, 5, 0, -5), new("rect", [-1.2, -3, 2.4, 6])],
        Symbole.ContactNO => [Li(0, 5, 0, 2.5), Li(0, -2.5, -2.5, 2), Li(0, -2.5, 0, -5)],
        Symbole.ContactNF => [Li(0, 5, 0, 2.5), Li(0, 2.5, 2.2, 2.5), Li(2.2, 2.5, -0.6, -2.5), Li(0, -2.5, 0, -5)],
        Symbole.Bobine => [Li(0, 5, 0, 2.5), new("rect", [-3, -2.5, 6, 5]), Li(0, -2.5, 0, -5)],
        Symbole.Bornier => [new("circle", [0, 0], 1)],
        Symbole.Disj3 => Poles([-4, 0, 4], "disj", ["1", "3", "5"], ["2", "4", "6"]),
        Symbole.Disj2 => Poles([-2, 2], "disj", ["1", "N"], ["2", "N"]),
        Symbole.KM3 => Poles([-4, 0, 4], "km", ["1", "3", "5"], ["2", "4", "6"]),
        Symbole.KM2 => Poles([-2, 2], "km", ["1", "3"], ["2", "4"]),
        Symbole.Th3 => Poles([-4, 0, 4], "th", ["1", "3", "5"], ["2", "4", "6"]),
        Symbole.Th2 => Poles([-2, 2], "th", ["1", "3"], ["2", "4"]),
        Symbole.Bornes4 => [.. new[] { -4.0, 0, 4, 10 }.SelectMany(x => new Prim[] { Li(x, 5, x, 1), new("circle", [x, 0], 1), Li(x, -1, x, -5) })],
        Symbole.Bornes3 => [.. new[] { -2.0, 2, 10 }.SelectMany(x => new Prim[] { Li(x, 5, x, 1), new("circle", [x, 0], 1), Li(x, -1, x, -5) })],
        Symbole.Moteur3 => [Li(-4, 5, -3, -0.5), Li(0, 5, 0, 1), Li(4, 5, 3, -0.5), new("circle", [0, -4], 5), new("text", [0, -3.6], 2.2, "M"), new("text", [0, -6.6], 1.6, "3~"),
                            Li(10, 5, 10, -4), Li(10, -4, 5, -4), new("text", [-5.5, 3.2], 1.2, "U1"), new("text", [-1.5, 3.2], 1.2, "V1"), new("text", [5.5, 3.2], 1.2, "W1"), new("text", [11.5, 1], 1.2, "PE")],
        Symbole.Moteur1 => [Li(-2, 5, -1.6, 1.6), Li(2, 5, 1.6, 1.6), new("circle", [0, -2], 4), new("text", [0, -1.6], 2.2, "M"), new("text", [0, -4.4], 1.5, "1~"),
                            Li(10, 5, 10, -2), Li(10, -2, 4, -2), new("text", [11.5, 1], 1.2, "PE")],
        Symbole.Charge2 => [Li(-2, 5, -2, 2), Li(2, 5, 2, 2), new("rect", [-4, -4, 8, 6]), new("text", [0, -2], 2, "R"), Li(10, 5, 10, -1), Li(10, -1, 4, -1), new("text", [11.5, 1], 1.2, "PE")],
        _ => [],
    };

    /// Appareil multipolaire : un contact par pôle, liaison mécanique en pointillé, numéros de bornes (haut impair, bas pair).
    /// genre : disj (croix du pouvoir de coupure), km (demi-cercle du contacteur), th (élément thermique).
    static List<Prim> Poles(double[] xs, string genre, string[] haut, string[] bas)
    {
        var l = new List<Prim>();
        for (int k = 0; k < xs.Length; k++)
        {
            double x = xs[k];
            if (genre == "th") { l.AddRange([Li(x, 5, x, 2.5), Li(x, 2.5, x + 1.2, 2.5), Li(x + 1.2, 2.5, x + 1.2, -2.5), Li(x + 1.2, -2.5, x, -2.5), Li(x, -2.5, x, -5)]); }
            else
            {
                l.AddRange([Li(x, 5, x, 2.5), Li(x, -2.5, x - 2.2, 2), Li(x, -2.5, x, -5)]);
                if (genre == "disj") l.AddRange([Li(x - 0.8, 1.7, x + 0.8, 3.3), Li(x - 0.8, 3.3, x + 0.8, 1.7)]); else l.Add(new("circle", [x, 2.9], 0.45));
            }
            l.Add(new("text", [x - 1.4, 3.6], 1.2, haut[k]));
            l.Add(new("text", [x - 1.4, -4.6], 1.2, bas[k]));
        }
        if (genre == "th") l.Add(new("rect", [xs[0] - 1.5, -3.2, xs[^1] - xs[0] + 4, 6.4]));
        else l.Add(new("dash", [xs[0] - 1.1, -0.2, xs[^1] - 1.1, -0.2]));
        return l;
    }

    static Objet O(Symbole s, string calque = Lapp, params (string k, string v)[] att) => new() { symbole = s, calque = calque, attributs = att.Where(a => a.v.Length > 0).ToDictionary(a => a.k, a => a.v) };

    // MARK: Cadre et cartouche (mêmes cotes que le plan DXF des P&ID : marge 10, bande 44, cartouche de 180 mm)

    const double marge = DXFExport.margeCadre, bande = DXFExport.bandeCartouche, largCartouche = DXFExport.largeurCartouche;

    public static List<(string titre, string valeur)> casesCartouche(string vue, string date, int folio, int total, string plan, string installation = "Logement, basse tension") =>
    [
        ("Installation", installation), ("Vue", vue), ("Format", "A3"), ("Échelle", "Sans (schéma)"),
        ("Date", date), ("Dessiné avec", "Virex"), ("N° de plan", plan), ("Indice / Folio", $"A - {folio}/{total}"),
    ];

    static void Cadre(Folio f, string titre, string objet, List<(string titre, string valeur)> cases)
    {
        double W = f.largeur, H = f.hauteur;
        void R(double x, double y, double w, double h) { f.traits.Add(new(x, y, x + w, y, Lcart)); f.traits.Add(new(x + w, y, x + w, y + h, Lcart)); f.traits.Add(new(x + w, y + h, x, y + h, Lcart)); f.traits.Add(new(x, y + h, x, y, Lcart)); }
        R(marge, marge, W - 2 * marge, H - 2 * marge);
        f.traits.Add(new(marge, marge + bande, W - marge, marge + bande, Lcart));
        double xc0 = W - marge - largCartouche, yt = marge + bande;
        f.traits.Add(new(xc0, marge, xc0, yt, Lcart));
        f.textes.Add(new(titre, xc0 + largCartouche / 2, yt - 8, 3.5, Lcart, 1, 0, true));
        f.traits.Add(new(xc0, yt - 11, W - marge, yt - 11, Lcart));
        f.textes.Add(new("Objet", xc0 + 1.2, yt - 14.4, 1.3, Lcart));
        f.textes.Add(new(objet.Length > 60 ? objet[..59] + "…" : objet, xc0 + largCartouche / 2, yt - 21.5, 3.0, Lcart, 1));
        f.traits.Add(new(xc0, yt - 26, W - marge, yt - 26, Lcart));
        double cw = largCartouche / 4, ch = (bande - 26) / 2;
        for (int k = 0; k < cases.Count && k < 8; k++)
        {
            double x = xc0 + (k % 4) * cw, y = marge + (k < 4 ? ch : 0);
            R(x, y, cw, ch);
            f.textes.Add(new(cases[k].titre, x + 1.2, y + ch - 2.4, 1.3, Lcart));
            f.textes.Add(new(cases[k].valeur.Length > 22 ? cases[k].valeur[..21] + "…" : cases[k].valeur, x + 1.2, y + 1.6, 2.2, Lcart));
        }
        f.textes.Add(new("Schéma de principe proposé, à valider par un électricien qualifié avant exécution.", marge + 4, marge + 3, 1.6, Lcart));
    }

    // MARK: Arbre : mise en page récursive

    const double pas = 10, hautNiveau = 24, yBus = 250, xArrivee = 34, xDebut = 52, largeurUtile = 420 - marge - 6 - xDebut;
    const int feuillesParFolio = 30;

    /// Pose un sous-arbre : chaque feuille a sa colonne ; un parent est au-dessus de son premier enfant, sur un jeu de barres
    /// qui va du premier au dernier enfant. Profondeur libre.
    static double Poser(Noeud n, int prof, double x)
    {
        n.y = yBus - 12 - (prof - 1) * hautNiveau;
        if (n.enfants.Count == 0) { n.x = x; return x + pas; }
        double x0 = x;
        foreach (var e in n.enfants) x = Poser(e, prof + 1, x);
        n.x = n.enfants[0].x;
        return Math.Max(x, x0 + LargeurMini(n));
    }

    /// Place pour les textes horizontaux d'un appareil de tête (repère, calibre, sensibilité).
    static double LargeurMini(Noeud n) => n.appareil.etiquettes.Any(e => e.angle == 0) ? 34 : pas;

    static double PlusBas(Noeud n) => n.enfants.Count == 0 ? n.y : n.enfants.Min(PlusBas);

    static void Dessiner(Folio f, Noeud n, double yDepart)
    {
        n.appareil.x = n.x; n.appareil.y = n.y;
        f.objets.Add(n.appareil);
        if (n.enfants.Count == 0)
        {
            if (n.terminal != null)
            {
                f.traits.Add(new(n.x, n.y - 5, n.x, yDepart + 5, Lfil));
                n.terminal.x = n.x; n.terminal.y = yDepart;
                f.objets.Add(n.terminal);
            }
            return;
        }
        double yb = n.y - 12;
        f.traits.Add(new(n.x, n.y - 5, n.x, yb, Lfil));
        f.traits.Add(new(n.enfants[0].x, yb, n.enfants[^1].x, yb, Lfil, epaisseur: 0.7));
        foreach (var e in n.enfants)
        {
            f.traits.Add(new(e.x, yb, e.x, e.y + 5, Lfil));
            Dessiner(f, e, yDepart);
        }
    }

    /// Met en folios les enfants de la racine (une tête de groupe ne se coupe jamais entre deux folios).
    static List<List<Noeud>> Paquets(List<Noeud> tetes)
    {
        var l = new List<List<Noeud>> { new() };
        int n = 0;
        foreach (var t in tetes)
        {
            int k = Math.Max(t.feuilles, (int)Math.Ceiling(LargeurMini(t) / pas));
            if (n + k > feuillesParFolio && l[^1].Count > 0) { l.Add([]); n = 0; }
            l[^1].Add(t); n += k;
        }
        return l;
    }

    /// Plan d'un arbre : arrivée (et AGCP s'il est connu) en tête, puis les têtes réparties en folios.
    static PlanElec Arbre(string titre, string vue, string objet, string plan, Objet tete, string texteTete, List<Noeud> tetes, Objet? terre, string date)
    {
        var p = new PlanElec { titre = titre, vue = vue, objet = objet };
        var paquets = Paquets(tetes);
        for (int i = 0; i < paquets.Count; i++)
        {
            var f = new Folio { numero = i + 1, total = paquets.Count };
            double x = xDebut;
            foreach (var t in paquets[i]) x = Poser(t, 1, x) + 4;
            double yDepart = paquets[i].Select(PlusBas).DefaultIfEmpty(yBus - 12).Min() - 16;
            double xFin = paquets[i].Count > 0 ? paquets[i][^1].x : xArrivee;
            if (i == 0)
            {
                var arr = O(Symbole.Arrivee, Lapp, ("RESEAU", "Réseau 230/400 V"));
                arr.x = xArrivee; arr.y = 282; arr.etiquettes.Add(new("RESEAU", 3, 1, 2));
                f.objets.Add(arr);
                tete.x = xArrivee; tete.y = 266; tete.etiquettes.Add(new("REPERE", 4, 1.5, 2.2, 0, 0, true)); tete.etiquettes.Add(new("TEXTE", 4, -2, 1.8));
                tete.attributs["TEXTE"] = texteTete;
                f.objets.Add(tete);
                f.traits.Add(new(xArrivee, 277, xArrivee, 271, Lfil));
                f.traits.Add(new(xArrivee, 261, xArrivee, yBus, Lfil));
                if (terre != null)
                {
                    terre.x = xArrivee - 14; terre.y = yBus - 20; terre.etiquettes.Add(new("TEXTE", -3, -6, 1.6, 0));
                    f.objets.Add(terre);
                    f.traits.Add(new(xArrivee - 14, yBus - 15, xArrivee - 14, yBus - 4, Lterre, true));
                    f.traits.Add(new(xArrivee - 14, yBus - 4, xArrivee - 2, yBus - 4, Lterre, true));
                }
            }
            else
            {
                f.textes.Add(new($"Suite du folio {i}", xArrivee - 20, yBus + 2, 2, Lrep));
                f.traits.Add(new(xArrivee - 20, yBus, xArrivee, yBus, Lfil, epaisseur: 0.7));
            }
            f.traits.Add(new(xArrivee, yBus, Math.Max(xFin, xArrivee), yBus, Lfil, epaisseur: 0.7));
            if (i < paquets.Count - 1) f.textes.Add(new($"Suite au folio {i + 2}", xFin + 3, yBus + 2, 2, Lrep));
            foreach (var t in paquets[i]) { f.traits.Add(new(t.x, yBus, t.x, t.y + 5, Lfil)); Dessiner(f, t, yDepart); }
            Cadre(f, titre, objet, casesCartouche(vue, date, i + 1, paquets.Count, plan));
            p.folios.Add(f);
        }
        return p;
    }

    /// Étiquettes verticales d'un départ (lues de bas en haut), sous le symbole terminal.
    static void Vertical(Objet o, params string[] attributs)
    {
        for (int k = 0; k < attributs.Length; k++) o.etiquettes.Add(new(attributs[k], -0.8 + k * 3.4, -7, 2, 2, 90, k == 0));
    }

    static string Date() => DateTime.Now.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);

    // MARK: Unifilaire

    public static PlanElec unifilaire(ElecTableau t, ElecResultats r, string? date = null)
    {
        var tete = O(Symbole.Agcp, Lapp, ("REPERE", "AGCP"), ("CALIBRE", r.branchement > 0 ? Fmt.n(r.branchement, 0) + " A" : "à préciser"),
                     ("SENSIBILITE", "500 mA"), ("TYPE", "S"), ("ABONNEMENT", t.abonnement > 0 ? Fmt.n(t.abonnement, 0) + " kVA" : "non dit"));
        string texteTete = $"{tete.attributs["CALIBRE"]} · 500 mA type S · {(r.tri ? "triphasé 400 V" : "monophasé 230 V")} · abonnement {tete.attributs["ABONNEMENT"]}";
        var tetes = new List<Noeud>();
        if (r.parafoudre.Length > 0)
        {
            var pf = O(Symbole.Parafoudre, Lapp, ("REPERE", "F1"), ("TYPE", "Type " + r.parafoudre), ("CIRCUIT", "Parafoudre"));
            var n = new Noeud { appareil = pf, terminal = O(Symbole.Terre, Lterre, ("REPERE", "F1"), ("CIRCUIT", "Parafoudre type " + r.parafoudre)) };
            Vertical(n.terminal, "CIRCUIT");
            tetes.Add(n);
        }
        foreach (var g in r.groupes)
        {
            var id = O(Symbole.Differentiel, Lapp, ("REPERE", g.repere), ("CALIBRE", Fmt.n(g.calibre, 0) + " A"), ("SENSIBILITE", "30 mA"), ("TYPE", g.type), ("POLES", g.tetra ? "4P" : "2P"));
            id.attributs["TEXTE"] = $"30 mA · type {g.type} · {id.attributs["POLES"]}";
            id.etiquettes.Add(new("REPERE", 4, 1.5, 2.2, 0, 0, true)); id.etiquettes.Add(new("CALIBRE", 4 + 2.2 * 0.66 * (g.repere.Length + 1), 1.5, 2.2)); id.etiquettes.Add(new("TEXTE", 4, -2, 1.8));
            var grp = new Noeud { appareil = id };
            foreach (var l in g.lignes)
            {
                bool ok = l.aCalculer == null;
                var q = O(Symbole.Disjoncteur, Lapp, ("REPERE", l.repere), ("CALIBRE", ok ? Fmt.n(l.calibre, 0) + " A" : "à calculer"), ("COURBE", l.courbe));
                string detail = ok ? $"{q.attributs["CALIBRE"]} {l.courbe} · {l.cable} mm²" + (r.tri ? " · " + l.phase : "") : "à calculer : " + l.aCalculer;
                var term = O(l.type.id == "ve" ? Symbole.Borne : Symbole.Depart, Lapp, ("REPERE", l.repere), ("CIRCUIT", nomCourt(l)), ("PIECES", l.circuit.pieces.Length > 0 ? l.circuit.pieces : "pièces à préciser"),
                             ("SECTION", ok ? Fmt.n(l.section) + " mm²" : "à calculer"), ("CABLE", ok ? l.cable : "à calculer"), ("DETAIL", detail));
                if (l.type.id == "ve") term.attributs["MODE"] = "Mode 3 : RDC-DD 6 mA à vérifier";
                term.attributs["LIBELLE"] = $"{l.repere}  {nomCourt(l)} — {term.attributs["PIECES"]}";
                Vertical(term, "LIBELLE", "DETAIL");
                grp.enfants.Add(new Noeud { appareil = q, terminal = term });
            }
            tetes.Add(grp);
        }
        var terre = O(Symbole.Terre, Lterre, ("REPERE", "PE"), ("TEXTE", "Prise de terre, barrette principale"));
        string nom = t.name.Length > 0 ? t.name : "Tableau électrique";
        return Arbre("SCHÉMA UNIFILAIRE DE TABLEAU", "Unifilaire", nom, "ELEC-01", tete, texteTete, tetes, terre, date ?? Date());
    }

    static string nomCourt(ElecLigne l) => Elec.nom(l);

    // MARK: Tableau réalisé (arbre d'amont relevé)

    /// Familles qui peuvent alimenter d'autres appareils (amont autorisé).
    static bool AmontPossible(string famille) => famille is "interDiff" or "sectionneur" or "disjoncteur" or "disjDiff" or "contacteur";

    /// Arbre d'amont vérifié : sans boucle, amont existant et autorisé ; sinon l'appareil part de l'arrivée et une alerte le dit.
    public static (List<Noeud> tetes, List<string> alertes) arbre(TableauReel t, TableauResultats r)
    {
        var alertes = new List<string>();
        var parRep = r.departs.Where(d => d.appareil.repere.Length > 0).GroupBy(d => d.appareil.repere).ToDictionary(g => g.Key, g => g.First());
        var parent = new Dictionary<TableauDepart, TableauDepart?>();
        foreach (var d in r.departs)
        {
            TableauDepart? p = null;
            if (d.appareil.amont.Length > 0 && parRep.TryGetValue(d.appareil.amont, out var a) && a != d)
            {
                if (!AmontPossible(a.famille.id)) alertes.Add($"{d.appareil.repere} : un {a.famille.nom.ToLowerInvariant()} ne peut pas alimenter d'autres appareils ; dessiné depuis l'arrivée.");
                else p = a;
            }
            parent[d] = p;
        }
        // Boucles : on remonte ; un appareil déjà vu coupe la boucle
        foreach (var d in r.departs)
        {
            var vus = new HashSet<TableauDepart> { d };
            for (var p = parent[d]; p != null; p = parent[p])
                if (!vus.Add(p)) { parent[d] = null; alertes.Add($"{d.appareil.repere} : boucle d'amont coupée ; dessiné depuis l'arrivée."); break; }
        }
        var noeuds = r.departs.ToDictionary(d => d, d => NoeudDe(d));
        foreach (var d in r.departs) if (parent[d] is { } p) noeuds[p].enfants.Add(noeuds[d]);
        var tetes = r.departs.Where(d => parent[d] == null).Select(d => noeuds[d]).ToList();
        foreach (var n in noeuds.Values.Where(n => n.enfants.Count > 0)) n.terminal = null;   // un appareil qui alimente n'a pas de départ propre
        return (tetes, alertes);
    }

    static Noeud NoeudDe(TableauDepart d)
    {
        var a = d.appareil;
        var s = d.famille.id switch
        {
            "disjoncteur" => Symbole.Disjoncteur, "disjDiff" => Symbole.DisjDiff, "interDiff" => Symbole.Differentiel, "sectionneur" => Symbole.Interrupteur,
            "parafoudre" => Symbole.Parafoudre, _ => Symbole.Boite,
        };
        string car = Tableau.caracteristiques(a);
        var o = O(s, Lapp, ("REPERE", a.repere), ("FAMILLE", d.famille.nom), ("PREFIXE", s == Symbole.Boite ? d.famille.prefixe : ""),
                  ("CALIBRE", a.calibre > 0 ? Fmt.n(a.calibre, 0) + " A" : ""), ("COURBE", a.courbe), ("SENSIBILITE", a.sensibilite > 0 ? Fmt.n(a.sensibilite, 0) + " mA" : ""),
                  ("TYPE", a.typeDiff), ("POLES", a.poles), ("TEXTE", car.Length > 0 ? car : d.famille.nom));
        if (s == Symbole.Boite) o.etiquettes.Add(new("PREFIXE", 0, -0.8, 1.8, 1));
        var n = new Noeud { appareil = o };
        if (d.famille.amont) { o.etiquettes.Add(new("REPERE", 4, 1.5, 2.2, 0, 0, true)); o.etiquettes.Add(new("TEXTE", 4, -2, 1.8)); }
        Objet T(Symbole ts, string calque) => O(ts, calque, ("REPERE", a.repere), ("CIRCUIT", a.circuit.Length > 0 ? a.circuit : d.famille.nom),
            ("SECTION", a.section.Length > 0 ? a.section + " mm²" : "section non relevée"), ("LIBELLE", $"{a.repere}  {(a.circuit.Length > 0 ? a.circuit : d.famille.nom)}"),
            ("DETAIL", car + (a.section.Length > 0 ? " · " + a.section + " mm²" : "")));
        if (d.famille.id is "disjoncteur" or "disjDiff") n.terminal = T(Normes.usageDuTexte(a.circuit) == "irve" ? Symbole.Borne : Symbole.Depart, Lapp);
        else if (d.famille.id == "parafoudre") n.terminal = T(Symbole.Terre, Lterre);
        else n.terminal = T(Symbole.Depart, Lapp);
        Vertical(n.terminal, "LIBELLE", "DETAIL");
        return n;
    }

    public static PlanElec tableauRealise(TableauReel t, TableauResultats r, string? date = null)
    {
        var (tetes, alertes) = arbre(t, r);
        var arrivee = O(Symbole.Interrupteur, Lapp, ("REPERE", "Arrivée"), ("TEXTE", "AGCP non relevé"));
        var p = Arbre("SCHÉMA UNIFILAIRE TEL QUE RÉALISÉ", "Tableau réalisé", t.name, "ELEC-03", arrivee, "AGCP non relevé (à compléter)", tetes, null, date ?? Date());
        p.alertes.AddRange(alertes);
        return p;
    }

    // MARK: Câblage de chaufferie

    public static PlanElec cablage(CablageInstallation inst, CablageResultats r, string? date = null) => cablage(inst.name, r, date);

    public static PlanElec cablage(string nom, CablageResultats r, string? date = null)
    {
        const double col = 16, yRegHaut = 272, yRegBas = 248, yApp = 150;
        var p = new PlanElec { titre = "SCHÉMA DE CÂBLAGE DE CHAUFFERIE", vue = "Câblage", objet = nom };
        // Colonnes : une par liaison, sauf l'aquastat qui se pose en série sur le câble de son circulateur (audit C3)
        var colonnes = new List<(CablageRegulateur reg, List<CablageLiaison> lia)>();
        foreach (var g in r.regulateurs)
        {
            var l = g.liaisons.Where(x => x.serieDe.Length == 0).ToList();
            for (int k = 0; k < l.Count; k += 22) colonnes.Add((g, l.Skip(k).Take(22).ToList()));
        }
        var folios = new List<List<(CablageRegulateur reg, List<CablageLiaison> lia)>> { new() };
        int n = 0;
        foreach (var c in colonnes) { if (n + c.lia.Count > 22 && folios[^1].Count > 0) { folios.Add([]); n = 0; } folios[^1].Add(c); n += c.lia.Count + 1; }
        string jour = date ?? Date();
        for (int i = 0; i < folios.Count; i++)
        {
            var f = new Folio { numero = i + 1, total = folios.Count };
            double x0 = xDebut - 20;
            foreach (var (reg, lia) in folios[i])
            {
                double large = Math.Max(lia.Count * col, 70);
                var boite = O(Symbole.Appareil, Lapp, ("REPERE", reg.label), ("TEXTE", $"{reg.entreesSonde} entrée(s) sonde · {reg.entreesContact} tout ou rien · {reg.sortiesRelais} relais" + (reg.sortiesAnalogiques > 0 ? $" · {reg.sortiesAnalogiques} analogique(s)" : "")));
                // Le régulateur est dessiné à sa taille : cadre en traits, objet au coin pour ses attributs
                f.traits.Add(new(x0, yRegBas, x0 + large, yRegBas, Lapp)); f.traits.Add(new(x0 + large, yRegBas, x0 + large, yRegHaut, Lapp));
                f.traits.Add(new(x0 + large, yRegHaut, x0, yRegHaut, Lapp)); f.traits.Add(new(x0, yRegHaut, x0, yRegBas, Lapp));
                boite.symbole = Symbole.Boite; boite.x = x0 + 4; boite.y = yRegHaut - 5; boite.attributs["PREFIXE"] = "RÉG";
                boite.etiquettes.Add(new("PREFIXE", 0, -0.8, 1.6, 1)); boite.etiquettes.Add(new("REPERE", 9, 0.5, 2.4, 0, 0, true)); boite.etiquettes.Add(new("TEXTE", 9, -3.5, 1.7));
                f.objets.Add(boite);
                for (int k = 0; k < lia.Count; k++)
                {
                    var l = lia[k];
                    double x = x0 + col * (k + 0.5);
                    string calque = l.puissance ? Lpuis : Ltbt;
                    f.textes.Add(new(l.bornes, x, yRegBas + 1.5, 1.4, Lrep, 1));
                    f.traits.Add(new(x, yRegBas, x, yApp + 4, calque, !l.puissance));
                    var cab = O(Symbole.Depart, calque, ("REPERE", l.repere), ("CABLE", l.cable), ("BORNES", l.bornes), ("TENSION", l.puissance ? "230 V" : "TBT"));
                    cab.symbole = Symbole.Depart; cab.x = x; cab.y = yRegBas - 10; cab.attributs["LIBELLE"] = $"{l.repere} · {l.cable}";
                    cab.etiquettes.Add(new("LIBELLE", -1.2, -6, 1.8, 2, 90));
                    f.objets.Add(cab);
                    // Aquastat en série sur ce circulateur
                    foreach (var aq in reg.liaisons.Where(a => a.serieDe.Length > 0 && a.serieDe == l.appareil))
                    {
                        var o = O(Symbole.Boite, Lpuis, ("REPERE", aq.appareil), ("PREFIXE", "AQ"), ("TEXTE", "en série, coupe " + l.appareil), ("REFERENCE", aq.reference));
                        o.x = x; o.y = yApp + 30; o.etiquettes.Add(new("PREFIXE", 0, -0.8, 1.8, 1)); o.etiquettes.Add(new("REPERE", 4, 1, 2, 0, 0, true)); o.etiquettes.Add(new("TEXTE", 4, -2, 1.5));
                        f.objets.Add(o);
                    }
                    var app = O(Symbole.Appareil, Lapp, ("REPERE", l.appareil), ("NOM", l.nom), ("REFERENCE", l.reference.StartsWith("Générique — ") ? l.reference["Générique — ".Length..] : l.reference));
                    app.x = x; app.y = yApp;
                    app.etiquettes.Add(new("REPERE", 0, 0.6, Math.Min(2, 11 / (0.66 * Math.Max(1, l.appareil.Length))), 1, 0, true)); app.etiquettes.Add(new("NOM", 0, -2.6, 1.4, 1)); app.etiquettes.Add(new("REFERENCE", -0.6, -6, 1.6, 2, 90));
                    f.objets.Add(app);
                }
                x0 += large + 14;
            }
            f.traits.Add(new(xDebut, 70, xDebut + 14, 70, Lpuis)); f.textes.Add(new("230 V", xDebut + 16, 69.4, 1.8, Lrep));
            f.traits.Add(new(xDebut + 40, 70, xDebut + 54, 70, Ltbt, true)); f.textes.Add(new("Très basse tension : sondes, contacts, bus (à séparer du 230 V)", xDebut + 56, 69.4, 1.8, Lrep));
            Cadre(f, p.titre, nom, casesCartouche("Câblage", jour, i + 1, folios.Count, "ELEC-02", "Chaufferie (non vérifiée)"));
            p.folios.Add(f);
        }
        p.alertes.AddRange(r.liaisons.Where(l => l.nom == "Aquastat" && l.serieDe.Length == 0).Select(l => $"{l.appareil} : circulateur coupé par l'aquastat à préciser."));
        return p;
    }

    // MARK: JSON (pour l'app Mac)

    public static JsonObject json(PlanElec p) => new()
    {
        ["titre"] = p.titre, ["vue"] = p.vue, ["objet"] = p.objet,
        ["alertes"] = new JsonArray(p.alertes.Select(a => (JsonNode)JsonValue.Create(a)!).ToArray()),
        ["symboles"] = new JsonObject(Enum.GetValues<Symbole>().Select(s => KeyValuePair.Create(s.ToString(), (JsonNode?)new JsonArray(symbole(s).Select(pr =>
            (JsonNode)new JsonObject { ["type"] = pr.type, ["p"] = new JsonArray(pr.p.Select(v => (JsonNode)JsonValue.Create(v)!).ToArray()), ["r"] = pr.r, ["t"] = pr.t }).ToArray())))),
        ["folios"] = new JsonArray(p.folios.Select(f => (JsonNode)new JsonObject
        {
            ["numero"] = f.numero, ["total"] = f.total, ["largeur"] = f.largeur, ["hauteur"] = f.hauteur,
            ["traits"] = new JsonArray(f.traits.Select(t => (JsonNode)new JsonObject { ["x1"] = t.x1, ["y1"] = t.y1, ["x2"] = t.x2, ["y2"] = t.y2, ["calque"] = t.calque, ["pointille"] = t.pointille, ["epaisseur"] = t.epaisseur }).ToArray()),
            ["textes"] = new JsonArray(f.textes.Select(t => (JsonNode)new JsonObject { ["t"] = t.t, ["x"] = t.x, ["y"] = t.y, ["h"] = t.h, ["calque"] = t.calque, ["align"] = t.align, ["angle"] = t.angle, ["gras"] = t.gras }).ToArray()),
            ["objets"] = new JsonArray(f.objets.Select(o => (JsonNode)new JsonObject
            {
                ["symbole"] = o.symbole.ToString(), ["x"] = o.x, ["y"] = o.y, ["calque"] = o.calque,
                ["attributs"] = new JsonObject(o.attributs.Select(a => KeyValuePair.Create(a.Key, (JsonNode?)JsonValue.Create(a.Value)))),
                ["etiquettes"] = new JsonArray(o.etiquettes.Where(e => o.attributs.ContainsKey(e.attribut)).Select(e => (JsonNode)new JsonObject
                    { ["texte"] = o.attributs[e.attribut], ["dx"] = e.dx, ["dy"] = e.dy, ["h"] = e.h, ["align"] = e.align, ["angle"] = e.angle, ["gras"] = e.gras }).ToArray()),
            }).ToArray()),
        }).ToArray()),
    };
}
