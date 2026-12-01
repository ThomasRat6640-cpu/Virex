// Forme réelle d'un toit à partir du relief LiDAR HD de l'IGN (photovoltaïque, solaire thermique, ombrière).
// L'app télécharge deux grilles carrées de hauteurs (Géoplateforme, données libres) centrées sur le bâtiment :
//   MNS (modèle numérique de surface : toits, arbres) et MNT (modèle numérique de terrain : le sol).
// Le cœur en tire : le sol, les pans du toit (plans ajustés : pente, orientation, surface), les obstacles (ce qui dépasse
// d'un pan : cheminée, lucarne, édicule), le relief des alentours (bâtiments voisins, arbres), et la pose des modules
// sur les pans les mieux exposés en évitant les obstacles. Aucun accès réseau ici.
using System.Text.Json.Nodes;

namespace Virex.Core;

public static class ToitLidar
{
    public const string source = "Relief : LiDAR HD de l'IGN (MNS et MNT, Géoplateforme, licence ouverte Etalab 2.0)";

    /// Adresse WMS d'une grille de hauteurs LiDAR HD (« mns » ou « mnt ») : carré de 2 × `demi` m centré sur le point, `n` × `n` valeurs
    /// en flottants 32 bits (format BIL, ligne du nord en premier).
    public static string url(string modele, double lon, double lat, double demi, int n)
    {
        double dlat = demi / 110_574, dlon = demi / (111_320 * Math.Cos(lat * Math.PI / 180));
        string couche = modele == "mnt" ? "IGNF_LIDAR-HD_MNT_ELEVATION.ELEVATIONGRIDCOVERAGE.WGS84G" : "IGNF_LIDAR-HD_MNS_ELEVATION.ELEVATIONGRIDCOVERAGE.WGS84G";
        string bbox = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{lat - dlat:0.0000000},{lon - dlon:0.0000000},{lat + dlat:0.0000000},{lon + dlon:0.0000000}");
        return $"https://data.geopf.fr/wms-r/wms?SERVICE=WMS&VERSION=1.3.0&REQUEST=GetMap&LAYERS={couche}&STYLES=normal&CRS=EPSG:4326&BBOX={bbox}&WIDTH={n}&HEIGHT={n}&FORMAT=image%2Fx-bil%3Bbits%3D32";
    }

    /// Pan du toit : plan z = a·x + b·y + c (m, x est, y nord), pente (°), azimut (° depuis le sud, positif vers l'ouest), surface (m²).
    public sealed record Pan(int id, double a, double b, double c, double pente, double azimut, double surface, string orientation);
    /// Module posé : ses 4 coins (m, hauteur au-dessus du sol) et le pan qui le porte.
    public sealed record Module(double[][] coins, int pan);
    /// Résultat : grille (n × n, cellule `pas` m), hauteur de chaque cellule au-dessus du sol (lissée sur les pans), sa classe
    /// (-1 sol, -2 alentours, -3 obstacle du toit, ≥ 0 numéro du pan), les pans, les modules posés et la place totale.
    public sealed record Lecture(int n, double pas, double sol, float[] hauteurs, int[] classes, List<Pan> pans, List<Module> modules, int capacite, double hauteurBatiment)
    {
        /// Contour net de chaque pan (m, polygone simplifié), pour dessiner le toit sans marches.
        public Dictionary<int, List<(double x, double y)>> contours { get; init; } = new();
        /// Obstacles du toit (cheminée, édicule) : centre, demi-côtés (m), base et sommet (m au-dessus du sol).
        public List<(double x, double y, double dx, double dy, double bas, double haut)> obstacles { get; init; } = new();
        /// Bâtiments voisins (contour simplifié, hauteur médiane) et arbres (centre, rayon de couronne, hauteur), pour les ombres et le décor.
        public List<(List<(double x, double y)> contour, double haut)> voisins { get; init; } = new();
        public List<(double x, double y, double r, double haut)> arbres { get; init; } = new();
    }

    public static float[] lireBil(byte[] b)
    {
        var v = new float[b.Length / 4];
        Buffer.BlockCopy(b, 0, v, 0, v.Length * 4);
        if (!BitConverter.IsLittleEndian) for (int i = 0; i < v.Length; i++) { var t = BitConverter.GetBytes(v[i]); Array.Reverse(t); v[i] = BitConverter.ToSingle(t); }
        return v;
    }

    /// Analyse. `mns`, `mnt` : grilles n × n ; `demi` : demi-côté (m) ; `emprise` : contour du bâtiment (m autour du centre ; vide = ombrière, pas de bâtiment) ;
    /// `module` : largeur et hauteur d'un module (m) ; `nombre` : modules demandés par le calcul.
    /// Adresse de la carte des classes du LiDAR HD (couleurs : bâtiment rouge, végétation verte), même carré, en Web Mercator.
    public static string urlClasses(double lon, double lat, double demi, int n)
    {
        double x = lon * 20037508.34 / 180, y = Math.Log(Math.Tan((90 + lat) * Math.PI / 360)) * 6378137, r = demi / Math.Cos(lat * Math.PI / 180);
        string bbox = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{x - r:0.##},{y - r:0.##},{x + r:0.##},{y + r:0.##}");
        return $"https://data.geopf.fr/wms-r/wms?SERVICE=WMS&VERSION=1.3.0&REQUEST=GetMap&LAYERS=IGNF_LIDAR-HD_CLASS&STYLES=cartes-classes&CRS=EPSG:3857&BBOX={bbox}&WIDTH={n}&HEIGHT={n}&FORMAT=image/png";
    }

    /// Classe IGN d'un pixel de la carte des classes (légende LiDAR HD) : 1 végétation, 2 bâtiment, 0 autre.
    public static byte classeCouleur(byte r, byte g, byte b) =>
        g > r + 30 && g > b + 30 ? (byte)1 : r > 140 && g < 60 && b < 60 ? (byte)2 : (byte)0;

    public static Lecture analyser(float[] mns, float[] mnt, int n, double demi, List<(double x, double y)> emprise, double largeur, double hauteur, int nombre, byte[]? classesIgn = null)
    {
        bool Vegetation(int k) => classesIgn != null && classesIgn.Length == n * n && classesIgn[k] == 1;
        bool Bati(int k) => classesIgn != null && classesIgn.Length == n * n && classesIgn[k] == 2;
        double pas = 2 * demi / n;
        (double x, double y) Centre(int i, int j) => (-demi + (j + 0.5) * pas, demi - (i + 0.5) * pas);
        // Sol : médiane du MNT (valeurs aberrantes du LiDAR écartées)
        var solValeurs = mnt.Where(z => z > -100 && z < 5000).OrderBy(z => z).ToList();
        double sol = solValeurs.Count > 0 ? solValeurs[solValeurs.Count / 2] : 0;
        var h = new float[n * n];
        for (int k = 0; k < n * n; k++)
        {
            double s = mns[k] > -100 && mns[k] < 5000 ? mns[k] : sol, t = mnt[k] > -100 && mnt[k] < 5000 ? mnt[k] : sol;
            h[k] = (float)Math.Max(0, s - Math.Min(t, s));
        }
        var classes = new int[n * n];
        bool batiment = emprise.Count >= 3;
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                var (x, y) = Centre(i, j);
                bool dans = batiment && AdresseSolaire.Contient(emprise, x, y);
                classes[i * n + j] = dans ? -4 : h[i * n + j] > 1.2 ? -2 : -1;   // -4 : toit pas encore rangé dans un pan
            }
        // Lissage léger du toit (médiane 3 × 3 entre cellules du toit) : retire le bruit du LiDAR sans arrondir les arêtes
        var brut = (float[])h.Clone();
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                int k = i * n + j; if (classes[k] != -4) continue;
                var vals = new List<float>(9);
                for (int di = -1; di <= 1; di++) for (int dj = -1; dj <= 1; dj++)
                {
                    int ii = i + di, jj = j + dj; if (ii < 0 || jj < 0 || ii >= n || jj >= n) continue;
                    if (classes[ii * n + jj] == -4) vals.Add(brut[ii * n + jj]);
                }
                vals.Sort(); h[k] = vals[vals.Count / 2];
            }
        // Normales (différences centrées) sur les cellules du toit
        double Z(int i, int j) => h[Math.Clamp(i, 0, n - 1) * n + Math.Clamp(j, 0, n - 1)];
        var pans = new List<Pan>();
        var dejaVu = new bool[n * n];
        // Ordre des graines : cellules les plus « planes » d'abord (faible courbure locale)
        var graines = Enumerable.Range(0, n * n).Where(k => classes[k] == -4).OrderBy(k =>
        {
            int i = k / n, j = k % n;
            return Math.Abs(Z(i - 1, j) + Z(i + 1, j) - 2 * Z(i, j)) + Math.Abs(Z(i, j - 1) + Z(i, j + 1) - 2 * Z(i, j));
        }).ToList();
        foreach (var g in graines)
        {
            if (dejaVu[g] || classes[g] != -4) continue;
            // Croissance de région : voisins proches du plan courant (ajusté au fil de la croissance)
            var region = new List<int> { g }; dejaVu[g] = true;
            int gi = g / n, gj = g % n;
            double a = (Z(gi, gj + 1) - Z(gi, gj - 1)) / (2 * pas), b = (Z(gi - 1, gj) - Z(gi + 1, gj)) / (2 * pas);
            var (gx, gy) = Centre(gi, gj); double c = Z(gi, gj) - a * gx - b * gy;
            var file = new Queue<int>(); file.Enqueue(g);
            int depuisAjustement = 0;
            while (file.Count > 0)
            {
                int k = file.Dequeue(), i = k / n, j = k % n;
                foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int ii = i + di, jj = j + dj; if (ii < 0 || jj < 0 || ii >= n || jj >= n) continue;
                    int kk = ii * n + jj; if (dejaVu[kk] || classes[kk] != -4) continue;
                    var (x, y) = Centre(ii, jj);
                    if (Math.Abs(h[kk] - (a * x + b * y + c)) > 0.22) continue;
                    dejaVu[kk] = true; region.Add(kk); file.Enqueue(kk);
                    if (++depuisAjustement >= 12 && region.Count >= 9) { (a, b, c) = Ajuster(region, h, Centre, n); depuisAjustement = 0; }
                }
            }
            if (region.Count * pas * pas < 3) { foreach (var k in region) dejaVu[k] = false; continue; }   // trop petit : peut-être un obstacle
            (a, b, c) = Ajuster(region, brut, Centre, n);   // plan final ajusté sur les hauteurs mesurées (non lissées)
            double pente = Math.Atan(Math.Sqrt(a * a + b * b)) * 180 / Math.PI;
            double azimut = pente < 3 ? 0 : Math.Atan2(a, b) * 180 / Math.PI;     // face vers (−a, −b) ; depuis le sud, + vers l'ouest
            int id = pans.Count;
            foreach (var k in region) classes[k] = id;
            pans.Add(new Pan(id, a, b, c, Math.Round(pente, 1), Math.Round(azimut, 1), Math.Round(region.Count * pas * pas / Math.Cos(pente * Math.PI / 180), 1),
                             pente < 3 ? "terrasse" : AdresseSolaire.orientationProche(azimut)));
        }
        // Fusion des pans voisins presque identiques (normales à moins de 12°, plans à moins de 0,35 m l'un de l'autre au joint)
        for (bool fusion = true; fusion;)
        {
            fusion = false;
            var voisinsPan = new HashSet<(int, int)>();
            for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
            {
                int c = classes[i * n + j]; if (c < 0) continue;
                if (j + 1 < n) { int d = classes[i * n + j + 1]; if (d >= 0 && d != c) voisinsPan.Add((Math.Min(c, d), Math.Max(c, d))); }
                if (i + 1 < n) { int d = classes[(i + 1) * n + j]; if (d >= 0 && d != c) voisinsPan.Add((Math.Min(c, d), Math.Max(c, d))); }
            }
            foreach (var (p1, p2) in voisinsPan.OrderBy(x => x.Item1))
            {
                var A = pans[p1]; var B = pans[p2];
                double na = Math.Sqrt(A.a * A.a + A.b * A.b + 1), nb = Math.Sqrt(B.a * B.a + B.b * B.b + 1);
                double cos = (A.a * B.a + A.b * B.b + 1) / (na * nb);
                if (cos < Math.Cos(12 * Math.PI / 180)) continue;
                // Écart des plans le long du joint
                double ecart = 0; int m = 0;
                for (int i = 0; i < n && m < 400; i++) for (int j = 0; j + 1 < n; j++)
                {
                    int c = classes[i * n + j], d = classes[i * n + j + 1];
                    if (!((c == p1 && d == p2) || (c == p2 && d == p1))) continue;
                    var (x, y) = Centre(i, j); ecart += Math.Abs(A.a * x + A.b * y + A.c - (B.a * x + B.b * y + B.c)); m++;
                }
                if (m > 0 && ecart / m > 0.35) continue;
                var region = new List<int>();
                for (int k = 0; k < n * n; k++) if (classes[k] == p1 || classes[k] == p2) { classes[k] = p1; region.Add(k); }
                var (a, b, c2) = Ajuster(region, brut, Centre, n);
                double pente = Math.Atan(Math.Sqrt(a * a + b * b)) * 180 / Math.PI, azimut = pente < 3 ? 0 : Math.Atan2(a, b) * 180 / Math.PI;
                pans[p1] = new Pan(p1, a, b, c2, Math.Round(pente, 1), Math.Round(azimut, 1), Math.Round(region.Count * pas * pas / Math.Cos(pente * Math.PI / 180), 1),
                                   pente < 3 ? "terrasse" : AdresseSolaire.orientationProche(azimut));
                pans[p2] = pans[p2] with { surface = 0 };
                fusion = true; break;
            }
        }
        // Renumérotation : pans vides retirés
        {
            var garder = pans.Where(p => p.surface > 0).ToList(); var nouveau = new Dictionary<int, int>();
            for (int q = 0; q < garder.Count; q++) { nouveau[garder[q].id] = q; garder[q] = garder[q] with { id = q }; }
            for (int k = 0; k < n * n; k++) if (classes[k] >= 0) classes[k] = nouveau.TryGetValue(classes[k], out var nv) ? nv : -4;
            pans = garder;
        }
        // Le reste du toit : obstacles (plus haut que le pan voisin) ou petits morceaux rattachés au pan voisin
        for (int k = 0; k < n * n; k++)
        {
            if (classes[k] != -4) continue;
            int i = k / n, j = k % n; int voisin = -1;
            for (int r = 1; r <= 3 && voisin < 0; r++)
                foreach (var (di, dj) in new[] { (r, 0), (-r, 0), (0, r), (0, -r) })
                {
                    int ii = i + di, jj = j + dj; if (ii < 0 || jj < 0 || ii >= n || jj >= n) continue;
                    if (classes[ii * n + jj] >= 0) { voisin = classes[ii * n + jj]; break; }
                }
            if (voisin < 0) { classes[k] = -3; continue; }
            var p = pans[voisin]; var (x, y) = Centre(i, j);
            classes[k] = brut[k] - (p.a * x + p.b * y + p.c) > 0.3 ? -3 : voisin;
        }
        // Hauteurs lissées : chaque cellule d'un pan prend la hauteur de son plan (toit net, sans le bruit du LiDAR)
        var lisse = (float[])h.Clone();
        for (int k = 0; k < n * n; k++) if (classes[k] >= 0) { var p = pans[classes[k]]; var (x, y) = Centre(k / n, k % n); lisse[k] = (float)(p.a * x + p.b * y + p.c); }
        double hauteurBat = batiment ? Enumerable.Range(0, n * n).Where(k => classes[k] >= 0 || classes[k] == -3).Select(k => (double)lisse[k]).DefaultIfEmpty(6).Max() : 0;

        // Pose des modules : pans exposés (ni nord, ni trop raides), les mieux orientés d'abord ; un module tient si ses coins
        // et son centre sont sur le pan, à 0,3 m au moins du bord et des obstacles
        int ClasseEn(double x, double y)
        {
            int j = (int)Math.Floor((x + demi) / pas), i = (int)Math.Floor((demi - y) / pas);
            return i < 0 || j < 0 || i >= n || j >= n ? -9 : classes[i * n + j];
        }
        var modules = new List<Module>(); int capacite = 0;
        var poses = new List<(Module m, double score)>();
        foreach (var p in pans.Where(p => p.surface >= 4 && p.pente <= 60 && Math.Abs(p.azimut) <= 100).OrderBy(p => Math.Abs(p.azimut) + Math.Abs(p.pente - 30) * 0.3))
        {
            // Repère du pan : u horizontal le long du pan, v dans la pente vers le haut (projetés au sol)
            double gx = p.a, gy = p.b, g = Math.Sqrt(gx * gx + gy * gy);
            (double x, double y) v2 = g > 1e-6 ? (gx / g, gy / g) : (0, 1);   // vers le haut de pente
            (double x, double y) u2 = (v2.y, -v2.x);
            double cosp = Math.Cos(p.pente * Math.PI / 180);
            var cellules = Enumerable.Range(0, n * n).Where(k => classes[k] == p.id).Select(k => Centre(k / n, k % n)).ToList();
            double umin = cellules.Min(q => q.x * u2.x + q.y * u2.y), umax = cellules.Max(q => q.x * u2.x + q.y * u2.y);
            double vmin = cellules.Min(q => q.x * v2.x + q.y * v2.y), vmax = cellules.Max(q => q.x * v2.x + q.y * v2.y);
            double pu = largeur + 0.02, pv = hauteur * cosp + 0.02 * cosp;            // pas au sol
            bool Libre(double uu, double vv)
            {
                double x = uu * u2.x + vv * v2.x, y = uu * u2.y + vv * v2.y;
                if (ClasseEn(x, y) != p.id) return false;
                foreach (var (dx, dy) in new[] { (0.3, 0.0), (-0.3, 0.0), (0.0, 0.3), (0.0, -0.3) }) if (ClasseEn(x + dx, y + dy) != p.id) return false;
                return true;
            }
            for (double vv = vmin + 0.3; vv + hauteur * cosp <= vmax - 0.3 + 1e-6; vv += pv)
                for (double uu = umin + 0.3; uu + largeur <= umax - 0.3 + 1e-6; uu += pu)
                {
                    double ub = uu + largeur, vb = vv + hauteur * cosp;
                    if (!(Libre(uu, vv) && Libre(ub, vv) && Libre(ub, vb) && Libre(uu, vb) && Libre((uu + ub) / 2, (vv + vb) / 2))) continue;
                    double[] Coin(double cu, double cv) { double x = cu * u2.x + cv * v2.x, y = cu * u2.y + cv * v2.y; return [Math.Round(x, 3), Math.Round(y, 3), Math.Round(p.a * x + p.b * y + p.c + 0.12, 3)]; }
                    poses.Add((new Module([Coin(uu, vv), Coin(ub, vv), Coin(ub, vb), Coin(uu, vb)], p.id), Math.Abs(p.azimut)));
                }
        }
        capacite = poses.Count;
        modules = poses.Take(Math.Max(0, nombre)).Select(x => x.m).ToList();
        // Contours des pans : bords des cellules, chaînés en boucles, simplifiés (Douglas-Peucker, 0,3 m)
        var contours = new Dictionary<int, List<(double x, double y)>>();
        foreach (var p in pans) { var c = Contour(classes, n, pas, demi, p.id); if (c.Count >= 3) contours[p.id] = c; }
        // Obstacles : groupes de cellules « -3 » entourés de pans, de moins de 6 m²
        var obstacles = new List<(double, double, double, double, double, double)>();
        var vu = new bool[n * n];
        for (int k0 = 0; k0 < n * n; k0++)
        {
            if (classes[k0] != -3 || vu[k0]) continue;
            var groupe = new List<int>(); var pile = new Stack<int>(); pile.Push(k0); vu[k0] = true; int bordPan = 0, bordAutre = 0;
            while (pile.Count > 0)
            {
                int k = pile.Pop(); groupe.Add(k); int i = k / n, j = k % n;
                foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int ii = i + di, jj = j + dj; if (ii < 0 || jj < 0 || ii >= n || jj >= n) { bordAutre++; continue; }
                    int kk = ii * n + jj, c = classes[kk];
                    if (c == -3) { if (!vu[kk]) { vu[kk] = true; pile.Push(kk); } } else if (c >= 0) bordPan++; else bordAutre++;
                }
            }
            if (groupe.Count * pas * pas > 6 || bordPan < 2 * bordAutre) continue;
            var pts = groupe.Select(k => Centre(k / n, k % n)).ToList();
            double x0 = pts.Min(q => q.x) - pas / 2, x1 = pts.Max(q => q.x) + pas / 2, y0 = pts.Min(q => q.y) - pas / 2, y1 = pts.Max(q => q.y) + pas / 2;
            double haut = groupe.Max(k => (double)brut[k]);
            // Base : le plan du pan voisin le plus bas
            double bas = haut;
            foreach (var k in groupe) { int i = k / n, j = k % n; foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { int ii = i + di, jj = j + dj; if (ii >= 0 && jj >= 0 && ii < n && jj < n && classes[ii * n + jj] >= 0) bas = Math.Min(bas, lisse[ii * n + jj]); } }
            if (haut - bas < 0.3) continue;
            obstacles.Add(((x0 + x1) / 2, (y0 + y1) / 2, (x1 - x0) / 2, (y1 - y0) / 2, bas - 0.1, haut));
        }
        // Alentours : groupes de cellules hautes hors du bâtiment ; dessus régulier (peu de dispersion) = bâtiment voisin, sinon arbres
        var voisins = new List<(List<(double x, double y)>, double)>(); var arbres = new List<(double, double, double, double)>();
        var vuA = new bool[n * n];
        for (int k0 = 0; k0 < n * n; k0++)
        {
            if (classes[k0] != -2 || vuA[k0] || h[k0] < 1.5) continue;
            bool veg0 = Vegetation(k0);
            var groupe = new List<int>(); var pile = new Stack<int>(); pile.Push(k0); vuA[k0] = true;
            while (pile.Count > 0)
            {
                int k = pile.Pop(); groupe.Add(k); int i = k / n, j = k % n;
                foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int ii = i + di, jj = j + dj; if (ii < 0 || jj < 0 || ii >= n || jj >= n) continue;
                    int kk = ii * n + jj;
                    // Bâtiments voisins séparés à chaque marche de plus de 1,5 m (un bloc par hauteur de toit)
                    if (!vuA[kk] && classes[kk] == -2 && h[kk] >= 1.5 && Vegetation(kk) == veg0 && (veg0 || Math.Abs(h[kk] - h[k]) < 1.5)) { vuA[kk] = true; pile.Push(kk); }
                }
            }
            double aire = groupe.Count * pas * pas;
            if (aire < 1) continue;
            var hs = groupe.Select(k => (double)h[k]).OrderBy(z => z).ToList();
            double med = hs[hs.Count / 2], q1 = hs[hs.Count / 4], q3 = hs[3 * hs.Count / 4];
            // Rugosité : écart moyen entre voisines (un toit est lisse, un feuillage est rugueux)
            double rug = groupe.Average(k => { int i = k / n, j = k % n; return Math.Abs(h[k] - h[i * n + Math.Min(n - 1, j + 1)]) + Math.Abs(h[k] - h[Math.Min(n - 1, i + 1) * n + j]); });
            var membres = new HashSet<int>(groupe);
            // Avec la carte des classes de l'IGN : végétation = arbres, le reste = bâtiments ; sans elle, la rugosité décide
            bool estBati = classesIgn != null && classesIgn.Length == n * n ? !veg0 && (groupe.Count(Bati) * 3 >= groupe.Count || rug < 0.9) : rug < 0.9;
            if (aire >= 6 && estBati && med >= 2.2)
            {
                var c = Contour((i, j) => i >= 0 && j >= 0 && i < n && j < n && membres.Contains(i * n + j), n, pas, demi, 1.0);   // voisins : contour simplifié à 1 m
                if (c.Count >= 3) voisins.Add((c, Math.Round(Math.Min(q3, med + 1), 1)));
            }
            else if (!estBati || classesIgn == null)
            {
                // Arbres : maxima locaux (fenêtre de 2,5 m), une couronne par sommet
                int w = Math.Max(2, (int)Math.Round(1.25 / pas));
                foreach (var k in groupe)
                {
                    int i = k / n, j = k % n; bool sommet = true;
                    for (int di = -w; di <= w && sommet; di++) for (int dj = -w; dj <= w; dj++)
                    {
                        int ii = i + di, jj = j + dj; if (ii < 0 || jj < 0 || ii >= n || jj >= n || (di == 0 && dj == 0)) continue;
                        int kk = ii * n + jj; if (membres.Contains(kk) && h[kk] > h[k]) { sommet = false; break; }
                    }
                    if (!sommet || h[k] < 3) continue;
                    var (x, y) = Centre(i, j);
                    if (arbres.Any(a => Math.Pow(a.Item1 - x, 2) + Math.Pow(a.Item2 - y, 2) < 12.25)) continue;   // une couronne tous les 3,5 m au plus
                    arbres.Add((Math.Round(x, 2), Math.Round(y, 2), Math.Round(Math.Clamp(h[k] * 0.3, 1.2, 4.5), 2), Math.Round(h[k], 1)));
                }
            }
        }
        return new Lecture(n, pas, sol, lisse, classes, pans, modules, capacite, Math.Round(hauteurBat, 1)) { contours = contours, obstacles = obstacles, voisins = voisins, arbres = arbres };
    }

    /// Contour extérieur (le plus long) d'une classe de cellules, simplifié.
    static List<(double x, double y)> Contour(int[] classes, int n, double pas, double demi, int id) =>
        Contour((i, j) => i >= 0 && j >= 0 && i < n && j < n && classes[i * n + j] == id, n, pas, demi);

    static List<(double x, double y)> Contour(Func<int, int, bool> dansMasque, int n, double pas, double demi, double tolerance = 0)
    {
        // Arêtes orientées (sens trigonométrique autour de la région) entre une cellule de la classe et une voisine qui n'en est pas
        var suivant = new Dictionary<(int, int), List<(int, int)>>();
        void Arete((int, int) a, (int, int) b) { if (!suivant.TryGetValue(a, out var l)) suivant[a] = l = new(); l.Add(b); }
        bool Dans(int i, int j) => dansMasque(i, j);
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
        {
            if (!Dans(i, j)) continue;
            // Coins (ligne, colonne) de la grille des sommets ; y vers le nord = ligne décroissante
            if (!Dans(i + 1, j)) Arete((i + 1, j), (i + 1, j + 1));   // bord sud, vers l'est
            if (!Dans(i, j + 1)) Arete((i + 1, j + 1), (i, j + 1));   // bord est, vers le nord
            if (!Dans(i - 1, j)) Arete((i, j + 1), (i, j));           // bord nord, vers l'ouest
            if (!Dans(i, j - 1)) Arete((i, j), (i + 1, j));           // bord ouest, vers le sud
        }
        var meilleure = new List<(int, int)>();
        while (suivant.Count > 0)
        {
            var depart = suivant.Keys.First(); var boucle = new List<(int, int)>(); var cur = depart;
            for (int garde = 0; garde < 100000; garde++)
            {
                boucle.Add(cur);
                if (!suivant.TryGetValue(cur, out var l) || l.Count == 0) break;
                var nx = l[^1]; l.RemoveAt(l.Count - 1); if (l.Count == 0) suivant.Remove(cur);
                cur = nx; if (cur == depart) break;
            }
            if (boucle.Count > meilleure.Count) meilleure = boucle;
        }
        var pts = meilleure.Select(v => (x: -demi + v.Item2 * pas, y: demi - v.Item1 * pas)).ToList();
        return Simplifier(pts, Math.Max(tolerance, Math.Max(0.3, pas * 0.8)));
    }

    /// Douglas-Peucker sur une boucle fermée.
    static List<(double x, double y)> Simplifier(List<(double x, double y)> p, double tol)
    {
        if (p.Count < 4) return p;
        int loin = 0; double dmax = 0;
        for (int i = 1; i < p.Count; i++) { double d = Math.Pow(p[i].x - p[0].x, 2) + Math.Pow(p[i].y - p[0].y, 2); if (d > dmax) { dmax = d; loin = i; } }
        var a = DP(p.GetRange(0, loin + 1), tol); var b = DP(p.GetRange(loin, p.Count - loin).Append(p[0]).ToList(), tol);
        return a.Take(a.Count - 1).Concat(b.Take(b.Count - 1)).ToList();
    }
    static List<(double x, double y)> DP(List<(double x, double y)> p, double tol)
    {
        if (p.Count < 3) return p;
        var (ax, ay) = p[0]; var (bx, by) = p[^1]; double lx = bx - ax, ly = by - ay, l = Math.Sqrt(lx * lx + ly * ly);
        int idx = 0; double dmax = 0;
        for (int i = 1; i < p.Count - 1; i++)
        {
            double d = l < 1e-9 ? Math.Sqrt(Math.Pow(p[i].x - ax, 2) + Math.Pow(p[i].y - ay, 2)) : Math.Abs(lx * (ay - p[i].y) - ly * (ax - p[i].x)) / l;
            if (d > dmax) { dmax = d; idx = i; }
        }
        if (dmax <= tol) return [p[0], p[^1]];
        var g = DP(p.GetRange(0, idx + 1), tol); var dr = DP(p.GetRange(idx, p.Count - idx), tol);
        return g.Take(g.Count - 1).Concat(dr).ToList();
    }

    /// Plan des moindres carrés z = a·x + b·y + c sur une région.
    static (double a, double b, double c) Ajuster(List<int> region, float[] h, Func<int, int, (double x, double y)> centre, int n)
    {
        double sxx = 0, sxy = 0, syy = 0, sx = 0, sy = 0, sz = 0, sxz = 0, syz = 0; int m = region.Count;
        foreach (var k in region)
        {
            var (x, y) = centre(k / n, k % n); double z = h[k];
            sxx += x * x; sxy += x * y; syy += y * y; sx += x; sy += y; sz += z; sxz += x * z; syz += y * z;
        }
        // Système 3 × 3 (règle de Cramer)
        double[,] A = { { sxx, sxy, sx }, { sxy, syy, sy }, { sx, sy, m } }; double[] B = { sxz, syz, sz };
        double Det(double[,] M) => M[0, 0] * (M[1, 1] * M[2, 2] - M[1, 2] * M[2, 1]) - M[0, 1] * (M[1, 0] * M[2, 2] - M[1, 2] * M[2, 0]) + M[0, 2] * (M[1, 0] * M[2, 1] - M[1, 1] * M[2, 0]);
        double d = Det(A); if (Math.Abs(d) < 1e-9) return (0, 0, sz / Math.Max(1, m));
        double[] r = new double[3];
        for (int col = 0; col < 3; col++) { var M = (double[,])A.Clone(); for (int row = 0; row < 3; row++) M[row, col] = B[row]; r[col] = Det(M) / d; }
        return (r[0], r[1], r[2]);
    }

    public static JsonObject json(Lecture l) => new()
    {
        ["n"] = l.n, ["pas"] = l.pas, ["sol"] = l.sol, ["hauteurBatiment"] = l.hauteurBatiment, ["capacite"] = l.capacite,
        ["hauteurs"] = Convert.ToBase64String(l.hauteurs.SelectMany(BitConverter.GetBytes).ToArray()),
        ["classes"] = new JsonArray(l.classes.Select(c => (JsonNode)c).ToArray()),
        ["pans"] = new JsonArray(l.pans.Select(p => (JsonNode)new JsonObject
            { ["id"] = p.id, ["a"] = p.a, ["b"] = p.b, ["c"] = p.c, ["pente"] = p.pente, ["azimut"] = p.azimut, ["surface"] = p.surface, ["orientation"] = p.orientation }).ToArray()),
        ["modules"] = new JsonArray(l.modules.Select(m => (JsonNode)new JsonObject
            { ["pan"] = m.pan, ["coins"] = new JsonArray(m.coins.Select(c => (JsonNode)new JsonArray(c[0], c[1], c[2])).ToArray()) }).ToArray()),
        ["contours"] = new JsonObject(l.contours.Select(kv => new KeyValuePair<string, JsonNode?>(kv.Key.ToString(),
            new JsonArray(kv.Value.Select(q => (JsonNode)new JsonArray(Math.Round(q.x, 3), Math.Round(q.y, 3))).ToArray())))),
        ["voisins"] = new JsonArray(l.voisins.Select(v => (JsonNode)new JsonObject { ["haut"] = v.haut,
            ["contour"] = new JsonArray(v.contour.Select(q => (JsonNode)new JsonArray(Math.Round(q.x, 2), Math.Round(q.y, 2))).ToArray()) }).ToArray()),
        ["arbres"] = new JsonArray(l.arbres.Select(a => (JsonNode)new JsonObject { ["x"] = a.x, ["y"] = a.y, ["r"] = a.r, ["haut"] = a.haut }).ToArray()),
        ["obstacles"] = new JsonArray(l.obstacles.Select(o => (JsonNode)new JsonObject { ["x"] = o.x, ["y"] = o.y, ["dx"] = o.dx, ["dy"] = o.dy, ["bas"] = o.bas, ["haut"] = o.haut }).ToArray()),
        ["source"] = source,
    };
}
