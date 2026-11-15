// Export DXF (AutoCAD R12, ASCII) : plan fini à l'échelle du papier (mm) — format choisi seul, cadre, cartouche,
// légende, nomenclature, calques de la charte HYDRO, ponts aux croisements, flèches de sens, repères sans chevauchement.
using System.Globalization;
using System.Text;
using static CalculLibre.Core.PidCalc;

namespace CalculLibre.Core;

/// Modèle de cartouche créé par l'utilisateur : son titre et ses 8 cases (2 rangées de 4).
/// Un titre vide garde le titre du cœur ; une case absente ou sans libellé garde la case du cœur.
/// Dans une valeur, ces mots entre accolades sont remplacés par les données du schéma :
/// {fluide}, {temperature} (ou le type en froid), {format}, {date}, {objet}.
public sealed class CartoucheModele
{
    public string titre = "";
    public List<(string titre, string valeur)> cases = [];
    /// Faux : plan sans cartouche (le cadre, la légende et la nomenclature restent).
    public bool visible = true;
    /// Faux : la mention « à valider par un professionnel » n'est pas écrite sur le plan.
    public bool mention = true;
    public CartoucheModele() { }
    public CartoucheModele(string titre, List<(string titre, string valeur)> cases) { this.titre = titre; this.cases = cases; }
}

public static class DXFExport
{
    static readonly (string nom, double w, double h)[] formats = [("A4", 297, 210), ("A3", 420, 297), ("A2", 594, 420), ("A1", 841, 594), ("A0", 1189, 841)];
    const double marge = 10, bande = 44, hRep = 2.0, hInfo = 1.6, largCartouche = 180;

    static readonly (string nom, int couleur)[] calques =
    [
        ("0-TUYAUX-CHAUD-PRIMAIRE", 1), ("0-TUYAUX-RETOUR-CHAUD", 30), ("0-TUYAUX-ECS-PRIMAIRE", 1), ("0-TUYAUX-EAU-FROIDE", 3),
        ("0-TUYAUX-EG-GLACEE", 202), ("0-TUYAUX-EG-RETOUR", 174), ("0-TUYAUX-FRIGO-ASPIRATION", 5), ("0-TUYAUX-FRIGO-REFOULEMENT", 1),
        ("0-TUYAUX-FRIGO-LIQUIDE", 30), ("0-IMPULSION", 8), ("0-EQUIPEMENTS", 7), ("0-ROBINETTERIE", 7), ("0-INSTRUMENTS", 7),
        ("0-REPERES", 7), ("0-CARTOUCHE", 7), ("0-LEGENDE", 7), ("0-NOMENCLATURE", 7),
    ];

    public static string calque(PipeRole r) => r.name switch
    {
        "aller" => "0-TUYAUX-CHAUD-PRIMAIRE", "retour" => "0-TUYAUX-RETOUR-CHAUD", "ecs" => "0-TUYAUX-ECS-PRIMAIRE", "ef" => "0-TUYAUX-EAU-FROIDE",
        "egAller" => "0-TUYAUX-EG-GLACEE", "egRetour" => "0-TUYAUX-EG-RETOUR", "aspiration" => "0-TUYAUX-FRIGO-ASPIRATION",
        "refoulement" => "0-TUYAUX-FRIGO-REFOULEMENT", "liquide" => "0-TUYAUX-FRIGO-LIQUIDE", _ => "0-IMPULSION",
    };
    static string calque(SymbolKind k) => k.famille switch
    {
        "Robinetterie" or "Raccords" => "0-ROBINETTERIE", "Sécurité et mesure" or "Régulation" => "0-INSTRUMENTS", _ => "0-EQUIPEMENTS",
    };

    /// Texte DXF ASCII : les accents passent en \U+XXXX (lu par AutoCAD).
    static string enc(string s)
    {
        var b = new StringBuilder();
        foreach (var ch in s.Replace("×", "x").Replace("Δ", "d").Replace("θ", "t").Replace("−", "-").Replace("·", "-").Replace("’", "'").Replace("«", "\"").Replace("»", "\""))
        {
            if (ch < 128) b.Append(ch); else b.Append("\\U+").Append(((int)ch).ToString("X4"));
        }
        return b.ToString();
    }

    /// Date du cartouche : celle du schéma (secondes depuis 2001, comme côté Swift).
    static string dateDe(Schema s) => new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(s.created).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    /// Contenu du cartouche, le même pour le plan DXF et pour les interfaces : titre, objet (1 ou 2 lignes), 8 cases (2 rangées de 4).
    /// `modele` : cartouche personnalisé (nul = cartouche standard, inchangé).
    public static (string titre, List<string> objet, List<(string titre, string valeur)> cases) cartouche(Schema s, string? date = null, string? format = null, CartoucheModele? modele = null)
    {
        bool hydro = s.kind == SchemaKind.hydraulique;
        string fluide = (hydro ? Fluides.hydrauliques : Fluides.frigorigenes).Where(f => f.id == s.fluide).Select(f => f.nom).FirstOrDefault() ?? s.fluide;
        var nom = s.name.Trim(); List<string> objet = [nom];
        if (nom.Length > 58)
        {
            int cut = nom.LastIndexOf(' ', 58); if (cut < 20) cut = 58;
            var l2 = nom[cut..].Trim(); if (l2.Length > 58) l2 = l2[..57] + "…";
            objet = [nom[..cut], l2];
        }
        string titre = hydro ? "SCHÉMA DE PRINCIPE HYDRAULIQUE" : "SCHÉMA DE PRINCIPE FRIGORIFIQUE";
        string temperature = hydro ? $"{Fmt.n(s.temperature, 0)} °C" : "Détente directe";
        string fmt = format ?? "Note de calcul", jour = date ?? dateDe(s);
        List<(string titre, string valeur)> cases =
        [
            ("Fluide", fluide), (hydro ? "Température moyenne" : "Type", temperature),
            ("Format", fmt), ("Échelle", "Sans (schéma)"),
            ("Date", jour), ("Dessiné avec", "CalculLibre"), ("N° de plan", "PID-01"), ("Indice / Folio", "A - 1/1"),
        ];
        if (modele != null)
        {
            if (modele.titre.Trim().Length > 0) titre = modele.titre.Trim();
            for (int k = 0; k < cases.Count && k < modele.cases.Count; k++)
            {
                var c = modele.cases[k];
                if (c.titre.Trim().Length == 0) continue;
                string v = c.valeur.Replace("{fluide}", fluide).Replace("{temperature}", temperature).Replace("{format}", fmt)
                                   .Replace("{date}", jour).Replace("{objet}", nom);
                cases[k] = (c.titre.Trim(), v.Trim());
            }
        }
        return (titre, objet, cases);
    }

    public static string data(Schema s, string? date = null, CartoucheModele? modele = null)
    {
        var inv = CultureInfo.InvariantCulture;
        string F(double v) => v.ToString("F3", inv);
        var e = new StringBuilder();
        var b = SchemaGeo.bounds(s);

        // Format de feuille : le plus petit qui garde des symboles lisibles (vanne ≈ 10 mm, jamais moins de 7 mm).
        string fmt = "A0"; double W = 1189, H = 841, k = 0.25;
        foreach (var (n, w, h) in formats)
        {
            fmt = n; W = w; H = h;
            k = Math.Min(0.25, Math.Min((w - 2 * marge - 12) / b.width, (h - 2 * marge - bande - 12) / b.height));
            if (k >= 0.17) break;
        }
        double aw = W - 2 * marge - 12, ah = H - 2 * marge - bande - 12;
        double ox = marge + 6 + (aw - b.width * k) / 2, oy = marge + bande + 6 + (ah - b.height * k) / 2;
        CGPoint P(CGPoint q) => new(ox + (q.x - b.minX) * k, oy + (q.y - b.minY) * k);

        // MARK: primitives DXF
        void L(CGPoint a, CGPoint c, string layer) =>
            e.Append($"0\nLINE\n8\n{layer}\n10\n{F(a.x)}\n20\n{F(a.y)}\n30\n0.0\n11\n{F(c.x)}\n21\n{F(c.y)}\n31\n0.0\n");
        void Dash(CGPoint a, CGPoint c, string layer, double d, double g)
        {
            double len = Math.Sqrt((c.x - a.x) * (c.x - a.x) + (c.y - a.y) * (c.y - a.y));
            if (len < 1e-6) return;
            int n = Math.Max(1, (int)Math.Round((len + g) / (d + g)));
            double pas = (len + g) / n, plein = Math.Max(pas - g, pas * 0.5);
            for (int i = 0; i < n; i++)
            {
                double t0 = i * pas / len, t1 = Math.Min(1, (i * pas + plein) / len);
                L(new(a.x + (c.x - a.x) * t0, a.y + (c.y - a.y) * t0), new(a.x + (c.x - a.x) * t1, a.y + (c.y - a.y) * t1), layer);
            }
        }
        void Rect(double x, double y, double w, double h, string layer)
        { L(new(x, y), new(x + w, y), layer); L(new(x + w, y), new(x + w, y + h), layer); L(new(x + w, y + h), new(x, y + h), layer); L(new(x, y + h), new(x, y), layer); }
        void Circle(CGPoint c, double r, string layer) => e.Append($"0\nCIRCLE\n8\n{layer}\n10\n{F(c.x)}\n20\n{F(c.y)}\n30\n0.0\n40\n{F(r)}\n");
        void Arc(CGPoint c, double r, double a0, double a1, string layer) =>
            e.Append($"0\nARC\n8\n{layer}\n10\n{F(c.x)}\n20\n{F(c.y)}\n30\n0.0\n40\n{F(r)}\n50\n{F(a0)}\n51\n{F(a1)}\n");
        void Solid(List<CGPoint> q, string layer)
        {
            if (q.Count < 3) return;
            var d = q.Count == 3 ? q[2] : q[3]; var c3 = q.Count == 3 ? q[2] : q[2];
            // SOLID : sommets dans l'ordre 1, 2, 4, 3
            e.Append($"0\nSOLID\n8\n{layer}\n10\n{F(q[0].x)}\n20\n{F(q[0].y)}\n30\n0.0\n11\n{F(q[1].x)}\n21\n{F(q[1].y)}\n31\n0.0\n12\n{F(d.x)}\n22\n{F(d.y)}\n32\n0.0\n13\n{F(c3.x)}\n23\n{F(c3.y)}\n33\n0.0\n");
        }
        void Disc(CGPoint c, double r, string layer) =>
            e.Append($"0\nPOLYLINE\n8\n{layer}\n66\n1\n10\n0.0\n20\n0.0\n30\n0.0\n70\n1\n40\n{F(r)}\n41\n{F(r)}\n" +
                     $"0\nVERTEX\n8\n{layer}\n10\n{F(c.x - r / 2)}\n20\n{F(c.y)}\n30\n0.0\n42\n1.0\n0\nVERTEX\n8\n{layer}\n10\n{F(c.x + r / 2)}\n20\n{F(c.y)}\n30\n0.0\n42\n1.0\n0\nSEQEND\n8\n{layer}\n");
        // Texte : `at` = point de la ligne de base ; align 0 gauche, 1 centre, 2 droite.
        void Text(string str, CGPoint at, double h, string layer, int align = 0) =>
            e.Append($"0\nTEXT\n8\n{layer}\n10\n{F(at.x)}\n20\n{F(at.y)}\n30\n0.0\n40\n{F(h)}\n1\n{enc(str)}\n7\nISO\n" +
                     (align == 0 ? "" : $"72\n{align}\n11\n{F(at.x)}\n21\n{F(at.y)}\n31\n0.0\n"));
        double tw(string str, double h) => str.Length * h * 0.66;

        // MARK: place occupée (symboles, conduites, textes déjà posés)
        var occ = new List<CGRect>();
        bool libre(CGRect r) => !occ.Any(q => q.minX < r.maxX && q.maxX > r.minX && q.minY < r.maxY && q.maxY > r.minY);
        bool Bloc(List<(string t, double h)> ls, double x, double yHaut, int align, bool force)
        {
            double w = ls.Max(l => tw(l.t, l.h)), hh = ls.Sum(l => l.h * 1.45);
            double x0 = align == 0 ? x : align == 1 ? x - w / 2 : x - w;
            var r = new CGRect(x0 - 0.5, yHaut - hh, w + 1.0, hh);
            if (!force && !libre(r)) return false;
            occ.Add(r);
            double y = yHaut;
            foreach (var l in ls) { y -= l.h * 1.45; Text(l.t, new(x, y + l.h * 0.25), l.h, "0-REPERES", align); }
            return true;
        }

        // MARK: conduites
        SchemaResults? res = null;
        try { res = SchemaCalc.compute(s); } catch { }
        var routes = s.pipes.Select(pp => (pp, pts: SchemaGeo.route(s, pp))).Where(r => r.pts.Count >= 2).ToList();
        var verticales = new List<(string id, double x, double y0, double y1)>();
        foreach (var (pp, pts) in routes)
        {
            if (pp.role == PipeRole.signal) continue;
            for (int i = 0; i < pts.Count - 1; i++)
                if (Math.Abs(pts[i].x - pts[i + 1].x) < 0.5) verticales.Add((pp.id, pts[i].x, Math.Min(pts[i].y, pts[i + 1].y), Math.Max(pts[i].y, pts[i + 1].y)));
        }
        const double rPont = 3.5;
        var etiquettes = new List<(SchemaPipe pp, CGPoint a, CGPoint c, double len)>();
        foreach (var (pp, pts) in routes)
        {
            string lay = calque(pp.role);
            int best = 0; double len = 0;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                CGPoint a = pts[i], c = pts[i + 1];
                double l = Math.Abs(c.x - a.x) + Math.Abs(c.y - a.y);
                if (l > len) { len = l; best = i; }
                var pa = P(a); var pc = P(c);
                occ.Add(new CGRect(Math.Min(pa.x, pc.x) - 0.15, Math.Min(pa.y, pc.y) - 0.15, Math.Abs(pc.x - pa.x) + 0.3, Math.Abs(pc.y - pa.y) + 0.3));
                if (pp.role == PipeRole.signal) { Dash(pa, pc, lay, 1.5, 1.0); continue; }
                if (Math.Abs(a.y - c.y) < 0.5 && Math.Abs(a.x - c.x) > 4 * rPont)
                {
                    // Pont (demi-cercle) là où une verticale croise sans raccordement
                    double sens = c.x > a.x ? 1 : -1, x0 = Math.Min(a.x, c.x), x1 = Math.Max(a.x, c.x);
                    var xs = verticales.Where(v => v.id != pp.id && v.x > x0 + rPont * 1.5 && v.x < x1 - rPont * 1.5 && v.y0 < a.y - 1 && v.y1 > a.y + 1)
                        .Select(v => v.x).Distinct().OrderBy(x => sens * x).ToList();
                    var cur = a;
                    foreach (var xc in xs)
                    {
                        L(P(cur), P(new(xc - sens * rPont, a.y)), lay);
                        Arc(P(new(xc, a.y)), rPont * k, 0, 180, lay);
                        cur = new(xc + sens * rPont, a.y);
                    }
                    L(P(cur), pc, lay);
                }
                else L(pa, pc, lay);
            }
            if (pp.role == PipeRole.signal) continue;
            CGPoint ba = pts[best], bc = pts[best + 1];
            PipeResult? pr = null; res?.pipes.TryGetValue(pp.id, out pr);
            if (len > 56 && (pr == null || pr.debit > 0))
            {
                // Flèche de sens au milieu du plus long segment
                var (p1, p2) = (pr?.sens ?? true) ? (P(ba), P(bc)) : (P(bc), P(ba));
                double ang = Math.Atan2(p2.y - p1.y, p2.x - p1.x), hd = 7 * k;
                var mid = new CGPoint((p1.x + p2.x) / 2, (p1.y + p2.y) / 2);
                var tip = new CGPoint(mid.x + Math.Cos(ang) * hd * 0.6, mid.y + Math.Sin(ang) * hd * 0.6);
                Solid([tip, new(tip.x - hd * Math.Cos(ang - 0.38), tip.y - hd * Math.Sin(ang - 0.38)), new(tip.x - hd * Math.Cos(ang + 0.38), tip.y - hd * Math.Sin(ang + 0.38))], lay);
            }
            if (pp.label.Length > 0 && len >= 60) etiquettes.Add((pp, P(ba), P(bc), len));
        }

        // MARK: symboles
        var nbLiaisons = new Dictionary<string, int>();
        foreach (var pp in s.pipes)
        {
            if (pp.role == PipeRole.signal) continue;
            nbLiaisons[pp.from] = nbLiaisons.GetValueOrDefault(pp.from) + 1;
            nbLiaisons[pp.to] = nbLiaisons.GetValueOrDefault(pp.to) + 1;
        }
        foreach (var it in s.items)
        {
            CGPoint T(CGPoint q) { var r = SchemaGeo.rotate(q, it.rotation, mirror: it.mirror); return P(new CGPoint(it.x + r.x, it.y + r.y)); }
            if (it.kind == SymbolKind.noeud)
            {
                // Un point seulement là où trois conduites se rejoignent (raccordement réel)
                if (nbLiaisons.GetValueOrDefault(it.id) >= 3) Disc(T(new(0, 0)), 2.6 * k, "0-ROBINETTERIE");
                continue;
            }
            string lay = calque(it.kind);
            foreach (var pr in it.kind.primitives)
            {
                switch (pr.t)
                {
                    case "line": L(T(pr.a), T(pr.b), lay); break;
                    case "dashed": Dash(T(pr.a), T(pr.b), lay, 0.7, 0.5); break;
                    case "poly":
                        var q = pr.pts.Select(T).ToList();
                        for (int i = 0; i < q.Count - 1; i++) L(q[i], q[i + 1], lay);
                        if (pr.closed && q.Count > 0) L(q[^1], q[0], lay);
                        if (pr.filled && q.Count is 3 or 4) Solid(q, lay);
                        break;
                    case "circle":
                        if (pr.filled) Disc(T(pr.c), pr.r * k, lay); else Circle(T(pr.c), pr.r * k, lay);
                        break;
                    case "arc":
                        double s0 = pr.a0, s1 = pr.a1;
                        if (it.mirror) { s0 = 180 - pr.a1; s1 = 180 - pr.a0; }
                        Arc(T(pr.c), pr.r * k, s0 + it.rotation, s1 + it.rotation, lay);
                        break;
                    case "text":
                        double h = pr.size * k * 0.85; var at = T(pr.at);
                        Text(pr.s, new(at.x, at.y - h / 2), h, lay, 1);
                        break;
                }
            }
            var ext = SchemaGeo.extent(it); var c0 = T(new(0, 0));
            occ.Add(new CGRect(c0.x - ext.width * k, c0.y - ext.height * k, 2 * ext.width * k, 2 * ext.height * k));
        }
        // Repères des symboles : place préférée, sinon l'autre côté
        foreach (var it in s.items)
        {
            if (it.kind == SymbolKind.noeud || (it.label.Length == 0 && it.info.Length == 0)) continue;
            var c0 = P(new CGPoint(it.x, it.y)); var ext = SchemaGeo.extent(it);
            double ew = ext.width * k, eh = ext.height * k;
            var ls = new List<(string, double)>();
            if (it.label.Length > 0) ls.Add((it.label, hRep));
            if (it.info.Length > 0) ls.Add((it.info, hInfo));
            double hh = ls.Sum(l => l.Item2 * 1.45);
            (double x, double y, int al) dessus = (c0.x, c0.y + eh + 0.8 + hh, 1), dessous = (c0.x, c0.y - eh - 0.8, 1),
                droite = (c0.x + ew + 1, c0.y + hh / 2, 0), gauche = (c0.x - ew - 1, c0.y + hh / 2, 2);
            (double x, double y, int al)[] coins = [(c0.x + ew + 0.5, c0.y + eh + hh, 0), (c0.x - ew - 0.5, c0.y + eh + hh, 2), (c0.x + ew + 0.5, c0.y - eh, 0), (c0.x - ew - 0.5, c0.y - eh, 2)];
            var cands = (SchemaGeo.labelADroite(it) ? new[] { droite, gauche, dessus, dessous } : new[] { dessus, dessous, droite, gauche }).Concat(coins).ToArray();
            if (!cands.Any(cd => Bloc(ls, cd.x, cd.y, cd.al, false))) Bloc(ls, cands[0].x, cands[0].y, cands[0].al, true);
        }
        // Repères des tronçons : seulement s'il y a la place (repère + diamètre sur les longs tronçons)
        foreach (var (pp, a, c, len) in etiquettes.OrderByDescending(x => x.len))
        {
            var ls = new List<(string, double)> { (len >= 120 ? $"{pp.label} - {pp.dn}" : pp.label, hInfo) };
            var mid = new CGPoint((a.x + c.x) / 2, (a.y + c.y) / 2);
            double hh = hInfo * 1.45;
            if (Math.Abs(a.x - c.x) < 0.01) { if (!Bloc(ls, mid.x - 1, mid.y + hh / 2, 2, false)) Bloc(ls, mid.x + 1, mid.y + hh / 2, 0, false); }
            else if (!Bloc(ls, mid.x, mid.y + 0.8 + hh, 1, false)) Bloc(ls, mid.x, mid.y - 0.8, 1, false);
        }

        // MARK: cadre, cartouche, légende, nomenclature
        const string LC = "0-CARTOUCHE";
        Rect(0, 0, W, H, LC);
        Rect(marge, marge, W - 2 * marge, H - 2 * marge, LC);
        double yb = marge, yt = marge + bande, xc0 = W - marge - largCartouche;
        L(new(marge, yt), new(W - marge, yt), LC);
        bool avecCartouche = modele?.visible != false;
        if (avecCartouche) L(new(xc0, yb), new(xc0, yt), LC);
        void Case(double x, double y, double w, double h, string titre, string valeur, double hv = 2.4)
        {
            Rect(x, y, w, h, LC);
            Text(titre, new(x + 1.2, y + h - 2.4), 1.3, LC);
            Text(valeur, new(x + 1.2, y + 1.6), hv, LC);
        }
        var ct = cartouche(s, date, fmt, modele);
        if (avecCartouche)
        {
        Rect(xc0, yt - 12, largCartouche, 12, LC);
        Text(ct.titre, new(xc0 + largCartouche / 2, yt - 8), 3.5, LC, 1);
        Rect(xc0, yt - 26, largCartouche, 14, LC);
        Text("Objet", new(xc0 + 1.2, yt - 14.4), 1.3, LC);
        if (ct.objet.Count == 1) Text(ct.objet[0], new(xc0 + largCartouche / 2, yt - 21.5), 3.0, LC, 1);
        else { Text(ct.objet[0], new(xc0 + largCartouche / 2, yt - 19), 2.6, LC, 1); Text(ct.objet[1], new(xc0 + largCartouche / 2, yt - 24), 2.6, LC, 1); }
        double cw = largCartouche / 4;
        for (int i = 0; i < ct.cases.Count; i++)
            Case(xc0 + (i % 4) * cw, yb + (i < 4 ? 9 : 0), cw, 9, ct.cases[i].titre, ct.cases[i].valeur, ct.cases[i].valeur.Length > 22 ? 1.6 : 2.2);
        }

        // Légende : couleurs des fluides présents, puis conventions de dessin
        const string LL = "0-LEGENDE";
        double xl = marge + 3, yl = yt - 5;
        Text("LÉGENDE", new(xl, yl), 2.4, LL);
        var roles = PipeRole.allCases.Where(r => s.pipes.Any(p => p.role == r)).ToList();
        double y1 = yl - 4.5;
        foreach (var r in roles.Take(8))
        {
            if (r == PipeRole.signal) Dash(new(xl, y1 + 0.7), new(xl + 12, y1 + 0.7), calque(r), 1.5, 1.0); else L(new(xl, y1 + 0.7), new(xl + 12, y1 + 0.7), calque(r));
            Text(r.rawValue, new(xl + 14, y1), 1.7, LL);
            y1 -= 4;
        }
        double xv = xl + 58, yv = yl - 4.5;
        void Papillon(double x, double y, bool plein)
        {
            var g = new List<CGPoint> { new(x, y + 1.3), new(x, y - 1.3), new(x + 2.5, y) }; var d = new List<CGPoint> { new(x + 5, y + 1.3), new(x + 5, y - 1.3), new(x + 2.5, y) };
            foreach (var tr in new[] { g, d }) { L(tr[0], tr[1], LL); L(tr[1], tr[2], LL); L(tr[2], tr[0], LL); if (plein) Solid(tr, LL); }
        }
        Papillon(xv + 3.5, yv + 0.7, false); Text("Vanne ouverte en service", new(xv + 14, yv), 1.7, LL); yv -= 4;
        Papillon(xv + 3.5, yv + 0.7, true); Text("Vanne fermée en service", new(xv + 14, yv), 1.7, LL); yv -= 4;
        L(new(xv, yv + 0.7), new(xv + 12, yv + 0.7), LL); Solid([new(xv + 7.2, yv + 0.7), new(xv + 5, yv + 1.5), new(xv + 5, yv - 0.1)], LL);
        Text("Sens du fluide", new(xv + 14, yv), 1.7, LL); yv -= 4;
        L(new(xv, yv + 0.7), new(xv + 12, yv + 0.7), LL); L(new(xv + 6, yv + 0.7), new(xv + 6, yv + 2.6), LL); Disc(new(xv + 6, yv + 0.7), 0.65, LL);
        Text("Raccordement", new(xv + 14, yv), 1.7, LL); yv -= 4;
        L(new(xv, yv + 0.7), new(xv + 5.1, yv + 0.7), LL); Arc(new(xv + 6, yv + 0.7), 0.9, 0, 180, LL); L(new(xv + 6.9, yv + 0.7), new(xv + 12, yv + 0.7), LL);
        L(new(xv + 6, yv - 1), new(xv + 6, yv + 2.8), LL);
        Text("Croisement sans raccordement", new(xv + 14, yv), 1.7, LL); yv -= 4;
        if (modele?.mention != false) Text("Schéma de principe : à valider par un professionnel avant exécution.", new(xl, yb + 1.6), 1.4, LL);

        // Nomenclature : quantités par type d'organe, si la feuille est assez large
        const string LN = "0-NOMENCLATURE";
        double xn = xl + 118, largN = xc0 - xn - 2;
        if (largN >= 62)
        {
            L(new(xn - 3, yb), new(xn - 3, yt), LN);
            Text("NOMENCLATURE", new(xn, yl), 2.4, LN);
            var lignes = SymbolKind.allCases.Where(kd => kd != SymbolKind.noeud).Select(kd => (kd, n: s.items.Count(i => i.kind == kd))).Where(x => x.n > 0).ToList();
            const double pasN = 2.9, largCol = 48;
            int parCol = (int)((bande - 9) / pasN), cols = Math.Max(1, (int)(largN / largCol)), kk = 0;
            foreach (var (kd, n) in lignes.Take(parCol * cols))
            {
                double x = xn + (kk / parCol) * largCol, y = yl - 4.2 - (kk % parCol) * pasN;
                var nomK = kd.nom.Split(" (")[0].Split(", ")[0];
                Text(n.ToString(inv), new(x + 3.5, y), 1.5, LN, 2);
                Text(kd.prefixe, new(x + 5, y), 1.5, LN);
                Text(nomK.Length > 30 ? nomK[..29] + "…" : nomK, new(x + 12.5, y), 1.5, LN);
                kk++;
            }
        }

        // MARK: fichier
        var o = new StringBuilder();
        o.Append("0\nSECTION\n2\nHEADER\n9\n$ACADVER\n1\nAC1009\n9\n$INSUNITS\n70\n4\n");
        o.Append($"9\n$EXTMIN\n10\n0.0\n20\n0.0\n30\n0.0\n9\n$EXTMAX\n10\n{F(W)}\n20\n{F(H)}\n30\n0.0\n9\n$LIMMIN\n10\n0.0\n20\n0.0\n9\n$LIMMAX\n10\n{F(W)}\n20\n{F(H)}\n0\nENDSEC\n");
        o.Append("0\nSECTION\n2\nTABLES\n");
        o.Append("0\nTABLE\n2\nLTYPE\n70\n1\n0\nLTYPE\n2\nCONTINUOUS\n70\n0\n3\nSolid line\n72\n65\n73\n0\n40\n0.0\n0\nENDTAB\n");
        o.Append($"0\nTABLE\n2\nLAYER\n70\n{calques.Length}\n");
        foreach (var (n, c) in calques) o.Append($"0\nLAYER\n2\n{n}\n70\n0\n62\n{c}\n6\nCONTINUOUS\n");
        o.Append("0\nENDTAB\n");
        o.Append("0\nTABLE\n2\nSTYLE\n70\n1\n0\nSTYLE\n2\nISO\n70\n0\n40\n0.0\n41\n1.0\n50\n0.0\n71\n0\n42\n2.5\n3\nisocp.shx\n4\n\n0\nENDTAB\n");
        o.Append("0\nENDSEC\n0\nSECTION\n2\nENTITIES\n");
        o.Append(e);
        o.Append("0\nENDSEC\n0\nEOF\n");
        return o.ToString();
    }
}
