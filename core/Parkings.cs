// Parking réel autour d'un point (ombrière de parking) : contours des parkings d'OpenStreetMap (amenity=parking), lus dans une
// réponse Overpass. Le cœur garde le parking qui contient le point (sinon le plus proche) et son rectangle orienté : centre,
// sens de la grande longueur, longueur et largeur. L'ombrière de la maquette s'y aligne. Aucun accès réseau ici.
// Données © les contributeurs d'OpenStreetMap (licence ODbL).
using System.Globalization;
using System.Text.Json.Nodes;

namespace Virex.Core;

public static class Parkings
{
    public const string source = "Parking : © les contributeurs d'OpenStreetMap (licence ODbL)";

    /// Requête Overpass : parkings à moins de 150 m du point, avec leur contour.
    public static string requete(double lon, double lat) => string.Create(CultureInfo.InvariantCulture,
        $"[out:json][timeout:20];(way[\"amenity\"=\"parking\"](around:150,{lat:0.######},{lon:0.######}););out geom;");

    /// Parking retenu : contour (m autour du point), centre, angle de la grande longueur (° depuis l'est), longueur, largeur (m).
    public sealed record Parking(List<(double x, double y)> contour, double cx, double cy, double angle, double longueur, double largeur, bool dedans);

    /// Place de l'ombrière dans le parking : rectangle de `longueur` × `profondeur` m, rangées selon `angle` (° depuis l'est),
    /// entièrement dans le contour du parking et hors des bâtiments (contours en m, même repère). Rend le centre le plus proche
    /// du centre du parking, ou null si rien ne tient.
    public static (double x, double y)? placer(List<(double x, double y)> contour, List<List<(double x, double y)>> batiments, double longueur, double profondeur, double angle)
    {
        double a = angle * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
        double gx = contour.Average(p => p.x), gy = contour.Average(p => p.y);
        double xmin = contour.Min(p => p.x), xmax = contour.Max(p => p.x), ymin = contour.Min(p => p.y), ymax = contour.Max(p => p.y);
        (double x, double y)? best = null; double dmin = double.MaxValue;
        bool Libre(double x, double y) => AdresseSolaire.Contient(contour, x, y) && !batiments.Any(b => b.Count >= 3 && AdresseSolaire.Contient(b, x, y));
        for (double cx = xmin; cx <= xmax; cx += 1.5)
            for (double cy = ymin; cy <= ymax; cy += 1.5)
            {
                double d = (cx - gx) * (cx - gx) + (cy - gy) * (cy - gy);
                if (d >= dmin) continue;
                bool ok = true;
                // Points de contrôle tous les 2 m sur l'emprise de l'ombrière
                for (double u = -longueur / 2; u <= longueur / 2 + 1e-6 && ok; u += Math.Max(1, longueur / Math.Ceiling(longueur / 2)))
                    for (double v = -profondeur / 2; v <= profondeur / 2 + 1e-6; v += Math.Max(1, profondeur / Math.Ceiling(profondeur / 2)))
                        if (!Libre(cx + u * c - v * s, cy + u * s + v * c)) { ok = false; break; }
                if (ok) { best = (Math.Round(cx, 2), Math.Round(cy, 2)); dmin = d; }
            }
        return best;
    }

    public static Parking? lire(string json, double lon, double lat)
    {
        JsonNode? racine;
        try { racine = JsonNode.Parse(json); } catch { return null; }
        double kx = 111_320 * Math.Cos(lat * Math.PI / 180), ky = 110_574;
        Parking? meilleur = null; double distance = double.MaxValue;
        foreach (var w in (racine?["elements"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var pts = (w["geometry"] as JsonArray ?? []).OfType<JsonObject>().Select(g => ((g["lon"]!.GetValue<double>() - lon) * kx, (g["lat"]!.GetValue<double>() - lat) * ky)).ToList();
            if (pts.Count > 1 && pts[0] == pts[^1]) pts.RemoveAt(pts.Count - 1);
            if (pts.Count < 3 || Math.Abs(AdresseSolaire.Aire(pts)) < 50) continue;
            bool dedans = AdresseSolaire.Contient(pts, 0, 0);
            double d = dedans ? 0 : pts.Min(p => Math.Sqrt(p.Item1 * p.Item1 + p.Item2 * p.Item2));
            if (d >= distance) continue;
            // Rectangle orienté : axe des côtés (moyenne modulo 90°), étendues le long et en travers
            double sx = 0, sy = 0;
            for (int i = 0, j = pts.Count - 1; i < pts.Count; j = i++)
            {
                double dx = pts[i].Item1 - pts[j].Item1, dy = pts[i].Item2 - pts[j].Item2, l = Math.Sqrt(dx * dx + dy * dy), a = Math.Atan2(dy, dx);
                sx += l * Math.Cos(4 * a); sy += l * Math.Sin(4 * a);
            }
            double th = Math.Atan2(sy, sx) / 4;
            (double u0, double u1, double v0, double v1) Etendue(double ang)
            {
                double c = Math.Cos(ang), s = Math.Sin(ang);
                var us = pts.Select(p => p.Item1 * c + p.Item2 * s).ToList(); var vs = pts.Select(p => -p.Item1 * s + p.Item2 * c).ToList();
                return (us.Min(), us.Max(), vs.Min(), vs.Max());
            }
            var e = Etendue(th);
            if (e.v1 - e.v0 > e.u1 - e.u0) { th += Math.PI / 2; e = Etendue(th); }
            double um = (e.u0 + e.u1) / 2, vm = (e.v0 + e.v1) / 2;
            double cx = um * Math.Cos(th) - vm * Math.Sin(th), cy = um * Math.Sin(th) + vm * Math.Cos(th);
            meilleur = new Parking(pts, Math.Round(cx, 2), Math.Round(cy, 2), Math.Round((th * 180 / Math.PI + 360) % 180, 1), Math.Round(e.u1 - e.u0, 1), Math.Round(e.v1 - e.v0, 1), dedans);
            distance = d;
        }
        return meilleur;
    }
}
