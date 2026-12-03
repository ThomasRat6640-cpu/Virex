// Maquette simple d'un bâtiment (photovoltaïque, solaire thermique) : des volumes nets, pas le relief brut.
// À partir de ce que l'on sait du bâtiment :
//  - son contour (BD TOPO), ramené à un ou quelques rectangles alignés sur ses murs ;
//  - ses hauteurs (égout et faîtage, BD TOPO ; mesure laser LiDAR HD si disponible) ;
//  - la forme du toit (deux pans, quatre pans, un pan, plat), son sens et sa pente : relevés sur les pans LiDAR, sinon lus par l'IA
//    sur la photo aérienne, sinon déduits des hauteurs ;
//  - les obstacles nets (cheminées : LiDAR et IA).
// Le cœur construit les faces (murs, pans, acrotères), puis pose les modules sur les pans les mieux exposés.
// C'est une représentation simplifiée, à vérifier sur place.
using System.Text.Json.Nodes;

namespace Virex.Core;

public static class MaquetteSimple
{
    /// Face à dessiner : nature (« mur », « toit », « terrasse », « acrotere ») et sommets (m, x est, y nord, z au-dessus du sol).
    public sealed record Face(string nature, List<double[]> pts);
    /// Pan de toit utilisable pour les modules : contour (sans débord), azimut (° depuis le sud, + vers l'ouest), pente (°).
    public sealed record Pan(List<double[]> pts, double azimut, double pente, double surface);
    public sealed record Modele(List<Face> faces, List<Pan> pans, List<(double x, double y, double dx, double dy, double bas, double haut)> obstacles,
                                List<double[][]> modules, int capacite, string forme, double pente, double egout, double faitage, double angleFaitage, string resume,
                                List<(double x0, double y0, double x1, double y1)> rectangles, double angle);

    /// Construit la maquette. `emprise` : contour (m autour du centre du bâtiment) ; `egout`, `faitageBd` : hauteurs BD TOPO (0 si inconnues) ;
    /// `lidar` : relief analysé (même repère) ; `ia` : lecture de la photo par l'IA (obstacles déjà en mètres autour du centre de la photo = du bâtiment) ;
    /// `largeur`, `hauteur` : module (m) ; `nombre` : modules demandés ; `penteModules`, `azimutModules` : pose sur toit plat (calcul).
    public static Modele construire(List<(double x, double y)> emprise, double egoutBd, double faitageBd, ToitLidar.Lecture? lidar, LectureToit.Lecture? ia,
                                    double largeur, double hauteur, int nombre, double penteModules = 30, double azimutModules = 0,
                                    List<List<(double x, double y)>>? mitoyens = null)
    {
        var faces = new List<Face>(); var pans = new List<Pan>();
        // 1. Axe des murs (moyenne des directions modulo 90°, pondérée par la longueur)
        double sx = 0, sy = 0;
        for (int i = 0, j = emprise.Count - 1; i < emprise.Count; j = i++)
        {
            double dx = emprise[i].x - emprise[j].x, dy = emprise[i].y - emprise[j].y, l = Math.Sqrt(dx * dx + dy * dy), a = Math.Atan2(dy, dx);
            sx += l * Math.Cos(4 * a); sy += l * Math.Sin(4 * a);
        }
        double th = Math.Atan2(sy, sx) / 4, ct = Math.Cos(th), st = Math.Sin(th);
        (double u, double v) VersLocal((double x, double y) p) => (p.x * ct + p.y * st, -p.x * st + p.y * ct);
        double[] VersMonde(double u, double v, double z) => [Math.Round(u * ct - v * st, 3), Math.Round(u * st + v * ct, 3), Math.Round(z, 3)];
        var local = emprise.Select(VersLocal).ToList();

        // 2. Rectangles : grille de 0,25 m dans le repère des murs, plus grands rectangles pleins (au plus 4, ≥ 6 m²)
        double umin = local.Min(p => p.u), umax = local.Max(p => p.u), vmin = local.Min(p => p.v), vmax = local.Max(p => p.v);
        double pas = Math.Max(0.25, Math.Max(umax - umin, vmax - vmin) / 300);
        int nu = Math.Max(1, (int)Math.Ceiling((umax - umin) / pas)), nv = Math.Max(1, (int)Math.Ceiling((vmax - vmin) / pas));
        var plein = new bool[nv, nu];
        for (int r = 0; r < nv; r++) for (int c = 0; c < nu; c++) plein[r, c] = AdresseSolaire.Contient(local, umin + (c + 0.5) * pas, vmin + (r + 0.5) * pas);
        double aireTotale = Math.Abs(AdresseSolaire.Aire(emprise));
        var rects = new List<(double u0, double v0, double u1, double v1)>();
        for (int essai = 0; essai < 4; essai++)
        {
            var (r0, c0, r1, c1, aire) = PlusGrandRectangle(plein, nv, nu);
            double a = aire * pas * pas;
            if (a < 6 || (rects.Count > 0 && a < 0.08 * aireTotale)) break;
            rects.Add((umin + c0 * pas, vmin + r0 * pas, umin + (c1 + 1) * pas, vmin + (r1 + 1) * pas));
            for (int r = r0; r <= r1; r++) for (int c = c0; c <= c1; c++) plein[r, c] = false;
        }
        if (rects.Count == 0) rects.Add((umin, vmin, umax, vmax));

        // Mitoyenneté : murs partagés avec un voisin (côtés parallèles à moins de 10°, à moins de 0,8 m, sur 2 m au moins).
        // Dans une rangée, le faîtage court le long de la rangée, donc perpendiculaire aux murs partagés.
        bool? faitageMitoyen = null;
        if (mitoyens != null && mitoyens.Count > 0)
        {
            double selonU = 0, selonV = 0;
            for (int i = 0, j = local.Count - 1; i < local.Count; j = i++)
            {
                var a = local[j]; var b = local[i];
                double ex = b.u - a.u, ey = b.v - a.v, l = Math.Sqrt(ex * ex + ey * ey); if (l < 2) continue;
                bool parU = Math.Abs(ey) < Math.Abs(ex) * Math.Tan(10 * Math.PI / 180), parV = Math.Abs(ex) < Math.Abs(ey) * Math.Tan(10 * Math.PI / 180);
                if (!parU && !parV) continue;
                // Part du côté longée par un voisin : points du côté tous les 0,5 m, à moins de 0,8 m d'un contour voisin
                int n = (int)(l / 0.5), proches = 0;
                for (int k = 0; k <= n; k++)
                {
                    double tt = (double)k / Math.Max(1, n);
                    var q = (x: (a.u + ex * tt) * ct - (a.v + ey * tt) * st, y: (a.u + ex * tt) * st + (a.v + ey * tt) * ct);
                    if (mitoyens.Any(m => m.Count >= 3 && DistanceContour(m, q.x, q.y) < 0.8)) proches++;
                }
                double partage = l * proches / (n + 1.0);
                if (partage < 2) continue;
                if (parU) selonU += partage; else selonV += partage;
            }
            if (selonU > 0 || selonV > 0) faitageMitoyen = selonV >= selonU;   // murs partagés parallèles à v → faîtage selon u
        }

        // 3. Forme du toit, pente, sens, hauteurs
        string forme = "deux pans"; double pente = 30; int quadrantFace = 3; bool faitageSelonU = true; string source = "";
        double egout = egoutBd > 0 ? egoutBd : 6, faitageMesure = faitageBd;
        var pansLidar = new List<(ToitLidar.Pan p, double aire, double cx, double cy)>();
        if (lidar != null && lidar.pans.Count > 0)
        {
            int n = lidar.n; double demi = n * lidar.pas / 2;
            foreach (var p in lidar.pans)
            {
                double ax = 0, ay = 0; int m = 0;
                for (int k = 0; k < n * n; k++) if (lidar.classes[k] == p.id) { ax += -demi + (k % n + 0.5) * lidar.pas; ay += demi - (k / n + 0.5) * lidar.pas; m++; }
                if (m == 0 || p.surface < 2 || p.pente > 65) continue;
                if (!AdresseSolaire.Contient(emprise, ax / m, ay / m)) continue;
                pansLidar.Add((p, p.surface, ax / m, ay / m));
            }
        }
        if (pansLidar.Count > 0)
        {
            source = "relief LiDAR de l'IGN";
            double total = pansLidar.Sum(x => x.aire), plats = pansLidar.Where(x => x.p.pente < 6).Sum(x => x.aire);
            var penchés = pansLidar.Where(x => x.p.pente >= 6).ToList();
            // Égout mesuré : bas des pans en pente (ou hauteur du toit plat)
            var hauteurs = pansLidar.Select(x => x.p.a * x.cx + x.p.b * x.cy + x.p.c).ToList();
            if (plats >= 0.55 * total || penchés.Count == 0)
            {
                forme = "plat"; pente = 0;
                egout = pansLidar.Where(x => x.p.pente < 6).OrderByDescending(x => x.aire).Select(x => x.p.a * x.cx + x.p.b * x.cy + x.p.c).FirstOrDefault(egout);
            }
            else
            {
                // Faces des pans en pente, par quart de tour dans le repère des murs (0 : +u, 1 : +v, 2 : −u, 3 : −v)
                var parQuadrant = new double[4];
                foreach (var x in penchés)
                {
                    double fx = -x.p.a, fy = -x.p.b, phi = Math.Atan2(fy, fx) - th;
                    int q = ((int)Math.Round(phi / (Math.PI / 2)) % 4 + 4) % 4; parQuadrant[q] += x.aire;
                }
                double tp = penchés.Sum(x => x.aire);
                pente = Math.Clamp(penchés.Sum(x => x.p.pente * x.aire) / tp, 8, 60);
                (forme, faitageSelonU, quadrantFace) = FormeParQuadrants(parQuadrant, tp);
                // Égout : 10 % les plus bas des hauteurs des pans en pente aux bords, au plus la hauteur BD TOPO + 1 m
                var basPans = penchés.Select(x => x.p.a * x.cx + x.p.b * x.cy + x.p.c).ToList();
                double hMoy = basPans.Average();
                double demiLargeur = Math.Min(rects[0].u1 - rects[0].u0, rects[0].v1 - rects[0].v0) / 4;   // le centre d'un pan est à mi-pente
                egout = Math.Max(2.2, hMoy - Math.Tan(pente * Math.PI / 180) * demiLargeur);
                if (egoutBd > 0 && Math.Abs(egout - egoutBd) > 2.5) egout = egoutBd;
            }
        }
        else if (ia != null && ia.forme is "deux pans" or "quatre pans" or "terrasse" or "un pan")
        {
            source = "lecture de la photo par l'IA";
            forme = ia.forme == "terrasse" ? "plat" : ia.forme; pente = forme == "plat" ? 0 : 30;
            if (ia.faitage is double fa)
            {
                double rel = ((fa * Math.PI / 180 - th) % Math.PI + Math.PI) % Math.PI;   // angle du faîtage dans le repère des murs
                faitageSelonU = rel < Math.PI / 4 || rel > 3 * Math.PI / 4;
            }
            else faitageSelonU = faitageMitoyen ?? rects[0].u1 - rects[0].u0 >= rects[0].v1 - rects[0].v0;
            if (faitageMesure > egout + 0.5)
            {
                double w = faitageSelonU ? rects[0].v1 - rects[0].v0 : rects[0].u1 - rects[0].u0;
                pente = Math.Clamp(Math.Atan((faitageMesure - egout) / (w / 2)) * 180 / Math.PI, 12, 55);
            }
        }
        else
        {
            source = "hauteurs de la BD TOPO";
            faitageSelonU = faitageMitoyen ?? rects[0].u1 - rects[0].u0 >= rects[0].v1 - rects[0].v0;
            if (faitageMesure <= egout + 0.7) { forme = "plat"; pente = 0; }
            else
            {
                double w = faitageSelonU ? rects[0].v1 - rects[0].v0 : rects[0].u1 - rects[0].u0;
                pente = Math.Clamp(Math.Atan((faitageMesure - egout) / (w / 2)) * 180 / Math.PI, 12, 55);
            }
        }
        if (ia != null && source != "lecture de la photo par l'IA") source += " et lecture de l'IA";
        double t = Math.Tan(pente * Math.PI / 180);

        // 4. Faces de chaque rectangle
        double faitageMax = egout;
        // Toit de chaque volume : décidé sur les pans LiDAR qui tombent dans ce rectangle (maison en L, aile, garage accolé),
        // sinon la forme générale. Faces des pans par quart de tour dans le repère des murs (0 : +u, 1 : +v, 2 : −u, 3 : −v).
        (string forme, bool selonU, int quadrant) DecisionVolume(double u0, double v0, double u1, double v1)
        {
            if (forme == "plat" || pansLidar.Count == 0) return (forme, faitageSelonU, quadrantFace);
            var parQ = new double[4]; double tot = 0, plats = 0;
            foreach (var x in pansLidar)
            {
                var (lu, lv) = VersLocal((x.cx, x.cy));
                if (lu < u0 - 0.5 || lu > u1 + 0.5 || lv < v0 - 0.5 || lv > v1 + 0.5) continue;
                if (x.p.pente < 6) { plats += x.aire; continue; }
                double phi = Math.Atan2(-x.p.b, -x.p.a) - th;
                int q = ((int)Math.Round(phi / (Math.PI / 2)) % 4 + 4) % 4; parQ[q] += x.aire; tot += x.aire;
            }
            if (plats > 1.5 * tot && plats >= 6) return ("plat", true, 3);
            if (tot < 4) return (forme == "un pan" ? "deux pans" : forme, faitageSelonU, quadrantFace);
            // Même règle que pour toute la maison (un pan de croupe caché par un arbre ne fait pas un toit à deux pans)
            return FormeParQuadrants(parQ, tot);
        }

        foreach (var (u0, v0, u1, v1) in rects)
        {
            double L = u1 - u0, W = v1 - v0;
            var (formeV, selonUV, quadrantV) = DecisionVolume(u0, v0, u1, v1);
            void Mur(double ua, double va, double ub, double vb, double za, double zb) =>
                faces.Add(new Face("mur", [VersMonde(ua, va, 0), VersMonde(ub, vb, 0), VersMonde(ub, vb, zb), VersMonde(ua, va, za)]));
            void Toit(string nature, params (double u, double v, double z)[] p) => faces.Add(new Face(nature, p.Select(q => VersMonde(q.u, q.v, q.z)).ToList()));
            void PanUtile(params (double u, double v, double z)[] p)
            {
                var pts = p.Select(q => VersMonde(q.u, q.v, q.z)).ToList();
                // Normale vers le haut, azimut de la face
                var (a, b, c) = (pts[1][0] - pts[0][0], pts[1][1] - pts[0][1], pts[1][2] - pts[0][2]);
                var (d, e, f) = (pts[2][0] - pts[0][0], pts[2][1] - pts[0][1], pts[2][2] - pts[0][2]);
                double nx = b * f - c * e, ny = c * d - a * f, nz = a * e - b * d; if (nz < 0) { nx = -nx; ny = -ny; nz = -nz; }
                double az = Math.Atan2(-nx, -ny) * 180 / Math.PI;
                double aire = Math.Abs(AdresseSolaire.Aire(pts.Select(q => (q[0], q[1])).ToList())) / Math.Max(0.1, Math.Cos(pente * Math.PI / 180));
                pans.Add(new Pan(pts, Math.Round(pente < 1 ? 0 : az, 1), Math.Round(pente, 1), Math.Round(aire, 1)));
            }
            const double o = 0.35;   // débord de toit
            if (formeV == "plat")
            {
                Mur(u0, v0, u1, v0, egout, egout); Mur(u1, v0, u1, v1, egout, egout); Mur(u1, v1, u0, v1, egout, egout); Mur(u0, v1, u0, v0, egout, egout);
                Toit("terrasse", (u0, v0, egout), (u1, v0, egout), (u1, v1, egout), (u0, v1, egout));
                // Acrotère de 0,4 m
                double e = 0.2, za = egout + 0.4;
                foreach (var (ua, va, ub, vb) in new[] { (u0, v0, u1, v0), (u1, v0, u1, v1), (u1, v1, u0, v1), (u0, v1, u0, v0) })
                    faces.Add(new Face("acrotere", [VersMonde(ua, va, egout), VersMonde(ub, vb, egout), VersMonde(ub, vb, za), VersMonde(ua, va, za)]));
                Toit("acrotere", (u0, v0, za), (u1, v0, za), (u1, v0 + e, za), (u0, v0 + e, za));
                Toit("acrotere", (u0, v1 - e, za), (u1, v1 - e, za), (u1, v1, za), (u0, v1, za));
                Toit("acrotere", (u0, v0, za), (u0 + e, v0, za), (u0 + e, v1, za), (u0, v1, za));
                Toit("acrotere", (u1 - e, v0, za), (u1, v0, za), (u1, v1, za), (u1 - e, v1, za));
                PanUtile((u0 + 0.5, v0 + 0.5, egout), (u1 - 0.5, v0 + 0.5, egout), (u1 - 0.5, v1 - 0.5, egout), (u0 + 0.5, v1 - 0.5, egout));
                continue;
            }
            if (formeV == "un pan")
            {
                // Pente vers le côté `quadrantV` : bas de pente de ce côté
                bool selonV = quadrantV is 1 or 3; double portee = selonV ? W : L;
                double zh = egout + t * portee;
                double Z(double u, double v) => quadrantV switch { 1 => egout + t * (v1 - v), 3 => egout + t * (v - v0), 0 => egout + t * (u1 - u), _ => egout + t * (u - u0) };
                Mur(u0, v0, u1, v0, Z(u0, v0), Z(u1, v0)); Mur(u1, v0, u1, v1, Z(u1, v0), Z(u1, v1));
                Mur(u1, v1, u0, v1, Z(u1, v1), Z(u0, v1)); Mur(u0, v1, u0, v0, Z(u0, v1), Z(u0, v0));
                Toit("toit", (u0, v0, Z(u0, v0)), (u1, v0, Z(u1, v0)), (u1, v1, Z(u1, v1)), (u0, v1, Z(u0, v1)));
                PanUtile((u0, v0, Z(u0, v0)), (u1, v0, Z(u1, v0)), (u1, v1, Z(u1, v1)), (u0, v1, Z(u0, v1)));
                faitageMax = Math.Max(faitageMax, zh);
                continue;
            }
            // Deux pans ou quatre pans : on travaille dans un repère (a le long du faîtage, b en travers)
            bool selonU = formeV == "quatre pans" ? L >= W : selonUV;
            double a0 = selonU ? u0 : v0, a1 = selonU ? u1 : v1, b0 = selonU ? v0 : u0, b1 = selonU ? v1 : u1;
            (double u, double v, double z) P(double a, double b, double z) => selonU ? (a, b, z) : (b, a, z);
            double bm = (b0 + b1) / 2, demiB = (b1 - b0) / 2, zf = egout + t * demiB;
            faitageMax = Math.Max(faitageMax, zf);
            if (formeV == "deux pans")
            {
                // Murs, pignons, deux pans avec débord
                foreach (var (pa, pb) in new[] { (P(a0, b0, 0), P(a1, b0, 0)), (P(a1, b1, 0), P(a0, b1, 0)) }) Mur(pa.u, pa.v, pb.u, pb.v, egout, egout);
                foreach (double a in new[] { a0, a1 })
                {
                    var q0 = P(a, b0, egout); var q1 = P(a, b1, egout); var qm = P(a, bm, zf);
                    faces.Add(new Face("mur", [VersMonde(q0.u, q0.v, 0), VersMonde(q1.u, q1.v, 0), VersMonde(q1.u, q1.v, egout), VersMonde(qm.u, qm.v, zf), VersMonde(q0.u, q0.v, egout)]));
                }
                double zo = egout - o * t;
                Toit("toit", P(a0 - o, b0 - o, zo), P(a1 + o, b0 - o, zo), P(a1 + o, bm, zf), P(a0 - o, bm, zf));
                Toit("toit", P(a1 + o, b1 + o, zo), P(a0 - o, b1 + o, zo), P(a0 - o, bm, zf), P(a1 + o, bm, zf));
                PanUtile(P(a0, b0, egout), P(a1, b0, egout), P(a1, bm, zf), P(a0, bm, zf));
                PanUtile(P(a1, b1, egout), P(a0, b1, egout), P(a0, bm, zf), P(a1, bm, zf));
            }
            else
            {
                // Quatre pans (croupes) : faîtage raccourci de la demi-largeur à chaque bout
                double aa = Math.Min(a0 + demiB, (a0 + a1) / 2), ab = Math.Max(a1 - demiB, (a0 + a1) / 2);
                foreach (var (pa, pb) in new[] { (P(a0, b0, 0), P(a1, b0, 0)), (P(a1, b0, 0), P(a1, b1, 0)), (P(a1, b1, 0), P(a0, b1, 0)), (P(a0, b1, 0), P(a0, b0, 0)) })
                    Mur(pa.u, pa.v, pb.u, pb.v, egout, egout);
                double zo = egout - o * t;
                Toit("toit", P(a0 - o, b0 - o, zo), P(a1 + o, b0 - o, zo), P(ab, bm, zf), P(aa, bm, zf));
                Toit("toit", P(a1 + o, b1 + o, zo), P(a0 - o, b1 + o, zo), P(aa, bm, zf), P(ab, bm, zf));
                Toit("toit", P(a0 - o, b1 + o, zo), P(a0 - o, b0 - o, zo), P(aa, bm, zf));
                Toit("toit", P(a1 + o, b0 - o, zo), P(a1 + o, b1 + o, zo), P(ab, bm, zf));
                PanUtile(P(a0, b0, egout), P(a1, b0, egout), P(ab, bm, zf), P(aa, bm, zf));
                PanUtile(P(a1, b1, egout), P(a0, b1, egout), P(aa, bm, zf), P(ab, bm, zf));
                PanUtile(P(a0, b1, egout), P(a0, b0, egout), P(aa, bm, zf));
                PanUtile(P(a1, b0, egout), P(a1, b1, egout), P(ab, bm, zf));
            }
        }

        // 5. Obstacles : LiDAR (nets) et IA, posés sur le toit simple
        double HauteurToit(double x, double y)
        {
            double best = egout;
            foreach (var p in pans)
            {
                var c = p.pts.Select(q => (q[0], q[1])).ToList();
                if (!AdresseSolaire.Contient(c, x, y)) continue;
                // Plan passant par les trois premiers sommets
                var (A, B, C) = (p.pts[0], p.pts[1], p.pts[2]);
                double ux = B[0] - A[0], uy = B[1] - A[1], uz = B[2] - A[2], vx = C[0] - A[0], vy = C[1] - A[1], vz = C[2] - A[2];
                double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
                if (Math.Abs(nz) < 1e-9) continue;
                best = Math.Max(best, A[2] - (nx * (x - A[0]) + ny * (y - A[1])) / nz);
            }
            return best;
        }
        var obstacles = new List<(double x, double y, double dx, double dy, double bas, double haut)>();
        if (lidar != null)
            foreach (var ob in lidar.obstacles.Where(ob => ob.haut - ob.bas >= 0.6 && 4 * ob.dx * ob.dy >= 0.2 && 4 * ob.dx * ob.dy <= 9 && AdresseSolaire.Contient(emprise, ob.x, ob.y))
                                                  .OrderByDescending(ob => ob.dx * ob.dy).Take(6))
            {
                double z = HauteurToit(ob.x, ob.y), d = Math.Clamp(Math.Max(ob.dx, ob.dy), 0.25, 0.7);
                obstacles.Add((ob.x, ob.y, d, d, z - 0.2, z + Math.Clamp(ob.haut - ob.bas, 0.6, 1.5)));
            }
        if (ia != null)
            foreach (var ob in ia.obstacles.Where(ob => ob.type is "cheminée" or "lucarne" && AdresseSolaire.Contient(emprise, ob.x, ob.y)))
            {
                if (obstacles.Any(x => Math.Abs(x.x - ob.x) < 1.2 && Math.Abs(x.y - ob.y) < 1.2)) continue;
                double z = HauteurToit(ob.x, ob.y); double d = ob.type == "cheminée" ? 0.35 : 0.6;
                obstacles.Add((ob.x, ob.y, d, d, z - 0.2, z + (ob.type == "cheminée" ? 1.0 : 0.8)));
            }
        var gardes = obstacles.Select(ob => (ob.x, ob.y, r: Math.Max(ob.dx, ob.dy) + 0.4)).ToList();
        if (ia != null) gardes.AddRange(ia.obstacles.Where(ob => ob.type is "fenêtre de toit" or "antenne" or "climatiseur" or "ventilation").Select(ob => (ob.x, ob.y, r: ob.rayon)));

        // 6. Modules : pans exposés (ni nord, ni trop raides), les mieux orientés d'abord ; toit plat : rangées inclinées vers l'orientation du calcul
        var poses = new List<double[][]>();
        foreach (var p in pans.Where(p => p.pente >= 1 && p.pente <= 60 && Math.Abs(p.azimut) <= 100).OrderBy(p => Math.Abs(p.azimut)))
            poses.AddRange(PoserSurPan(p, largeur, hauteur, gardes));
        if (forme == "plat")
            foreach (var p in pans.Where(p => p.pente < 1))
                poses.AddRange(PoserSurTerrasse(p, largeur, hauteur, penteModules, azimutModules, egout, gardes));
        string nomSens = (((th * 180 / Math.PI) + (faitageSelonU ? 0 : 90)) % 180 + 180) % 180 is var fd && (fd < 22.5 || fd >= 157.5) ? "est-ouest" : fd < 67.5 ? "nord-est / sud-ouest" : fd < 112.5 ? "nord-sud" : "nord-ouest / sud-est";
        string resume = forme == "plat" ? $"Toit plat à {egout:0.0} m" : $"Toit {(forme == "un pan" ? "à un pan" : $"à {forme}")}, pente {pente:0}°" + (forme == "deux pans" ? $", faîtage {nomSens}" : "") + $", égout à {egout:0.0} m";
        resume += $" (d'après : {source}).";
        return new Modele(faces, pans, obstacles, poses.Take(Math.Max(0, nombre)).ToList(), poses.Count, forme, Math.Round(pente, 1), Math.Round(egout, 1), Math.Round(faitageMax, 1),
                          Math.Round(((th * 180 / Math.PI) + (faitageSelonU ? 0 : 90) + 360) % 180, 1), resume, rects.Select(r => (r.u0, r.v0, r.u1, r.v1)).ToList(), Math.Round(th * 180 / Math.PI, 2));
    }

    /// Forme du toit d'après la surface des pans en pente par quart de tour (0 : +u, 1 : +v, 2 : −u, 3 : −v) : un quart présent
    /// s'il porte au moins 12 % des pans. Trois ou quatre quarts, ou deux quarts en équerre : quatre pans (croupes). Deux quarts
    /// opposés : deux pans, faîtage en travers des faces. Un seul : un pan, bas de pente de ce côté.
    static (string forme, bool selonU, int quadrant) FormeParQuadrants(double[] parQ, double tot)
    {
        var presents = Enumerable.Range(0, 4).Where(q => parQ[q] >= 0.12 * tot).ToList();
        if (presents.Count >= 3) return ("quatre pans", true, 3);
        if (presents.Count == 1) return ("un pan", true, presents[0]);
        if (presents.Count == 2 && (presents[1] - presents[0]) % 2 == 1) return ("quatre pans", true, 3);
        return ("deux pans", presents.Contains(1) || presents.Contains(3), 3);
    }

    static double DistanceContour(List<(double x, double y)> c, double x, double y)
    {
        double d = double.MaxValue;
        for (int i = 0, j = c.Count - 1; i < c.Count; j = i++)
        {
            double ex = c[i].x - c[j].x, ey = c[i].y - c[j].y, l2 = ex * ex + ey * ey;
            double k = l2 > 0 ? Math.Clamp(((x - c[j].x) * ex + (y - c[j].y) * ey) / l2, 0, 1) : 0;
            d = Math.Min(d, Math.Sqrt(Math.Pow(c[j].x + k * ex - x, 2) + Math.Pow(c[j].y + k * ey - y, 2)));
        }
        return d;
    }

    /// Plus grand rectangle plein d'une grille (méthode des histogrammes) : lignes r0..r1, colonnes c0..c1, nombre de cellules.
    static (int r0, int c0, int r1, int c1, int aire) PlusGrandRectangle(bool[,] g, int nv, int nu)
    {
        var hauteurs = new int[nu]; (int, int, int, int, int) best = (0, 0, -1, -1, 0);
        for (int r = 0; r < nv; r++)
        {
            for (int c = 0; c < nu; c++) hauteurs[c] = g[r, c] ? hauteurs[c] + 1 : 0;
            var pile = new Stack<int>();
            for (int c = 0; c <= nu; c++)
            {
                int hc = c < nu ? hauteurs[c] : 0;
                while (pile.Count > 0 && hauteurs[pile.Peek()] >= hc)
                {
                    int hh = hauteurs[pile.Pop()]; int gauche = pile.Count == 0 ? 0 : pile.Peek() + 1; int aire = hh * (c - gauche);
                    if (aire > best.Item5) best = (r - hh + 1, gauche, r, c - 1, aire);
                }
                pile.Push(c);
            }
        }
        return best;
    }

    /// Modules en portrait sur un pan (repère du pan : u horizontal, v dans la pente), à 0,3 m des bords et loin des obstacles.
    static List<double[][]> PoserSurPan(Pan p, double largeur, double hauteur, List<(double x, double y, double r)> gardes)
    {
        var res = new List<double[][]>();
        var P = p.pts;
        // Bas du pan : arête la plus basse
        int ib = 0; double zb = double.MaxValue;
        for (int k = 0; k < P.Count; k++) { double z = (P[k][2] + P[(k + 1) % P.Count][2]) / 2; if (z < zb - 1e-6) { zb = z; ib = k; } }
        var A = P[ib]; var B = P[(ib + 1) % P.Count];
        double ux = B[0] - A[0], uy = B[1] - A[1], uz = B[2] - A[2], lu = Math.Sqrt(ux * ux + uy * uy + uz * uz); if (lu < 0.5) return res;
        ux /= lu; uy /= lu; uz /= lu;
        // Vecteur dans la pente : du bas vers le sommet le plus haut, rendu perpendiculaire à u
        var H = P.OrderByDescending(q => q[2]).First();
        double wx = H[0] - A[0], wy = H[1] - A[1], wz = H[2] - A[2], dot = wx * ux + wy * uy + wz * uz;
        double vx = wx - dot * ux, vy = wy - dot * uy, vz = wz - dot * uz, lv = Math.Sqrt(vx * vx + vy * vy + vz * vz); if (lv < 0.5) return res;
        vx /= lv; vy /= lv; vz /= lv;
        var plan = P.Select(q => (u: (q[0] - A[0]) * ux + (q[1] - A[1]) * uy + (q[2] - A[2]) * uz, v: (q[0] - A[0]) * vx + (q[1] - A[1]) * vy + (q[2] - A[2]) * vz)).ToList();
        double Dist((double u, double v) q) { double d = double.MaxValue; for (int i = 0, j = plan.Count - 1; i < plan.Count; j = i++) { var a = plan[j]; var b = plan[i]; double ex = b.u - a.u, ey = b.v - a.v, l2 = ex * ex + ey * ey; double k = l2 > 0 ? Math.Clamp(((q.u - a.u) * ex + (q.v - a.v) * ey) / l2, 0, 1) : 0; d = Math.Min(d, Math.Sqrt(Math.Pow(a.u + k * ex - q.u, 2) + Math.Pow(a.v + k * ey - q.v, 2))); } return d; }
        bool Dans((double u, double v) q) => AdresseSolaire.Contient(plan, q.u, q.v) && Dist(q) >= 0.3;
        double[] Monde(double u, double v) => [Math.Round(A[0] + u * ux + v * vx, 3), Math.Round(A[1] + u * uy + v * vy, 3), Math.Round(A[2] + u * uz + v * vz + 0.12, 3)];
        bool Libre(double u, double v) { var m = Monde(u, v); return gardes.All(g => Math.Sqrt(Math.Pow(m[0] - g.x, 2) + Math.Pow(m[1] - g.y, 2)) >= g.r); }
        double umin = plan.Min(q => q.u), umax = plan.Max(q => q.u), vmax = plan.Max(q => q.v);
        for (double v = 0.3; v + hauteur <= vmax - 0.3 + 1e-6; v += hauteur + 0.02)
        {
            // Rangée : positions libres, puis rangée centrée sur la place disponible
            var cols = new List<double>();
            for (double u = umin + 0.3; u + largeur <= umax - 0.3 + 1e-6; u += largeur + 0.02)
                if (Dans((u, v)) && Dans((u + largeur, v)) && Dans((u + largeur, v + hauteur)) && Dans((u, v + hauteur))
                    && Libre(u, v) && Libre(u + largeur, v) && Libre(u + largeur, v + hauteur) && Libre(u, v + hauteur) && Libre(u + largeur / 2, v + hauteur / 2)) cols.Add(u);
            if (cols.Count == 0) continue;
            double decal = 0;
            if (cols.Count == (int)Math.Round((cols[^1] - cols[0]) / (largeur + 0.02)) + 1)
            {
                double libreG = cols[0] - (umin + 0.3), libreD = (umax - 0.3) - (cols[^1] + largeur);
                decal = (libreD - libreG) / 2;
                if (!(Dans((cols[0] + decal, v)) && Dans((cols[^1] + largeur + decal, v)) && Dans((cols[0] + decal, v + hauteur)) && Dans((cols[^1] + largeur + decal, v + hauteur)))) decal = 0;
            }
            foreach (var u in cols) res.Add([Monde(u + decal, v), Monde(u + decal + largeur, v), Monde(u + decal + largeur, v + hauteur), Monde(u + decal, v + hauteur)]);
        }
        return res;
    }

    /// Rangées de modules inclinés sur un toit plat, tournées vers l'azimut du calcul, espacées pour ne pas se faire d'ombre.
    static List<double[][]> PoserSurTerrasse(Pan p, double largeur, double hauteur, double pente, double azimut, double z0, List<(double x, double y, double r)> gardes)
    {
        var res = new List<double[][]>();
        var c = p.pts.Select(q => (q[0], q[1])).ToList();
        double rot = -azimut * Math.PI / 180;   // azimut depuis le sud (+ ouest) → rotation du repère (rangées face au sud tournées)
        (double x, double y) R(double x, double y) => (x * Math.Cos(rot) - y * Math.Sin(rot), x * Math.Sin(rot) + y * Math.Cos(rot));
        double sp = Math.Sin(pente * Math.PI / 180), cp = Math.Cos(pente * Math.PI / 180), pasRangee = hauteur * cp + 2 * hauteur * sp + 0.3;
        double r = c.Max(q => Math.Sqrt(q.Item1 * q.Item1 + q.Item2 * q.Item2)) + 2;
        for (double y = -r; y <= r; y += pasRangee)
            for (double x = -r; x <= r; x += largeur + 0.02)
            {
                var coins = new[] { R(x, y), R(x + largeur, y), R(x + largeur, y + hauteur * cp), R(x, y + hauteur * cp) };
                if (!coins.All(q => AdresseSolaire.Contient(c, q.x, q.y))) continue;
                if (!coins.All(q => gardes.All(g => Math.Sqrt(Math.Pow(q.x - g.x, 2) + Math.Pow(q.y - g.y, 2)) >= g.r))) continue;
                double[] M((double x, double y) q, double dz) => [Math.Round(q.x, 3), Math.Round(q.y, 3), Math.Round(z0 + 0.25 + dz, 3)];
                res.Add([M(coins[0], 0), M(coins[1], 0), M(coins[2], hauteur * sp), M(coins[3], hauteur * sp)]);
            }
        return res;
    }

    public static JsonObject json(Modele m)
    {
        JsonArray Pts(IEnumerable<double[]> p) => new(p.Select(q => (JsonNode)new JsonArray(q.Select(x => (JsonNode)x).ToArray())).ToArray());
        return new JsonObject
        {
            ["forme"] = m.forme, ["pente"] = m.pente, ["egout"] = m.egout, ["faitage"] = m.faitage, ["angleFaitage"] = m.angleFaitage, ["resume"] = m.resume,
            ["capacite"] = m.capacite,
            ["faces"] = new JsonArray(m.faces.Select(f => (JsonNode)new JsonObject { ["nature"] = f.nature, ["pts"] = Pts(f.pts) }).ToArray()),
            ["pans"] = new JsonArray(m.pans.Select(p => (JsonNode)new JsonObject { ["pts"] = Pts(p.pts), ["azimut"] = p.azimut, ["pente"] = p.pente, ["surface"] = p.surface,
                ["orientation"] = p.pente < 1 ? "terrasse" : AdresseSolaire.orientationProche(p.azimut) }).ToArray()),
            ["obstacles"] = new JsonArray(m.obstacles.Select(o => (JsonNode)new JsonObject { ["x"] = o.x, ["y"] = o.y, ["dx"] = o.dx, ["dy"] = o.dy, ["bas"] = o.bas, ["haut"] = o.haut }).ToArray()),
            ["modules"] = new JsonArray(m.modules.Select(q => (JsonNode)Pts(q)).ToArray()),
        };
    }
}
