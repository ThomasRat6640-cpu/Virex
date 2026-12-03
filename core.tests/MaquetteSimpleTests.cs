// Maquette simple : une maison à deux pans relevée au LiDAR doit redevenir un volume net (deux pans, pente, faîtage, égout),
// avec les modules sur le pan sud ; sans relief, les hauteurs BD TOPO suffisent ; le parking réel est lu dans OpenStreetMap.
using Virex.Core;
using Xunit;

public class MaquetteSimpleTests
{
    static readonly List<(double, double)> emprise = [(-6, -4), (6, -4), (6, 4), (-6, 4)];

    static (float[] mns, float[] mnt) Maison(int n, double demi, double pente)
    {
        var mns = new float[n * n]; var mnt = new float[n * n]; double pas = 2 * demi / n, t = Math.Tan(pente * Math.PI / 180);
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
        {
            double x = -demi + (j + 0.5) * pas, y = demi - (i + 0.5) * pas;
            mnt[i * n + j] = 100;
            mns[i * n + j] = (float)(100 + (Math.Abs(x) < 6 && Math.Abs(y) < 4 ? 6 + t * (4 - Math.Abs(y)) : 0));
        }
        return (mns, mnt);
    }

    [Fact]
    public void MaisonDeuxPansReconstruite()
    {
        var (mns, mnt) = Maison(96, 12, 30);
        var lidar = ToitLidar.analyser(mns, mnt, 96, 12, emprise, 1.13, 1.72, 0);
        var m = MaquetteSimple.construire(emprise, 6, 8.3, lidar, null, 1.13, 1.72, 8);
        Assert.Equal("deux pans", m.forme);
        Assert.Equal(30, m.pente, 0);
        Assert.Equal(6, m.egout, 0);
        Assert.True(m.angleFaitage < 10 || m.angleFaitage > 170);              // faîtage est-ouest
        Assert.Equal(8, m.modules.Count);
        Assert.All(m.modules, q => Assert.True(q.All(c => c[1] < 0.2)));       // pan sud
        Assert.Contains(m.faces, f => f.nature == "toit");
    }

    [Fact]
    public void SansReliefLesHauteursBdTopoSuffisent()
    {
        var plat = MaquetteSimple.construire(emprise, 9, 9.3, null, null, 1.13, 1.72, 4);
        Assert.Equal("plat", plat.forme);
        Assert.Contains(plat.faces, f => f.nature == "acrotere");
        var pente = MaquetteSimple.construire(emprise, 6, 8.3, null, null, 1.13, 1.72, 4);
        Assert.Equal("deux pans", pente.forme);
        Assert.InRange(pente.pente, 25, 35);                                   // atan(2,3 / 4) ≈ 30°
    }

    [Fact]
    public void MaisonEnLChaqueAileSonFaitage()
    {
        // Corps de bâtiment est-ouest (16 × 6 m, faîtage est-ouest) et aile au sud-ouest (6 × 10 m, faîtage nord-sud), pente 30°
        int n = 128; double demi = 16, pas = 2 * demi / n, t = Math.Tan(30 * Math.PI / 180);
        var mns = new float[n * n]; var mnt = new float[n * n];
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
        {
            double x = -demi + (j + 0.5) * pas, y = demi - (i + 0.5) * pas, z = 0;
            if (x > -8 && x < 8 && y > 0 && y < 6) z = 5 + t * (3 - Math.Abs(y - 3));
            if (x > -8 && x < -2 && y > -10 && y <= 0) z = Math.Max(z, 5 + t * (3 - Math.Abs(x + 5)));
            mnt[i * n + j] = 50; mns[i * n + j] = (float)(50 + z);
        }
        List<(double, double)> l = [(-8, -10), (-2, -10), (-2, 0), (8, 0), (8, 6), (-8, 6)];
        var lidar = ToitLidar.analyser(mns, mnt, n, demi, l, 1.13, 1.72, 0);
        var m = MaquetteSimple.construire(l, 5, 6.7, lidar, null, 1.13, 1.72, 0);
        Assert.True(m.rectangles.Count >= 2);
        // Pans du modèle : des faces vers le sud ou le nord (corps) ET des faces vers l'est ou l'ouest (aile)
        Assert.Contains(m.pans, p => Math.Abs(p.azimut) < 15 || Math.Abs(Math.Abs(p.azimut) - 180) < 15);
        Assert.Contains(m.pans, p => Math.Abs(Math.Abs(p.azimut) - 90) < 15);
    }

    [Fact]
    public void MaisonDeRangee()
    {
        // Maison de 12 m (est-ouest) sur 10 m, collée au sud à la maison voisine : rangée nord-sud, faîtage nord-sud malgré la longueur est-ouest
        List<(double, double)> maison = [(-6, -5), (6, -5), (6, 5), (-6, 5)];
        List<(double, double)> voisine = [(-6, -15), (6, -15), (6, -5), (-6, -5)];
        var m = MaquetteSimple.construire(maison, 6, 8.5, null, null, 1.13, 1.72, 0, mitoyens: [voisine]);
        Assert.Equal("deux pans", m.forme);
        Assert.InRange(m.angleFaitage, 80, 100);
        var seule = MaquetteSimple.construire(maison, 6, 8.5, null, null, 1.13, 1.72, 0);
        Assert.True(seule.angleFaitage < 10 || seule.angleFaitage > 170);      // seule : faîtage dans la longueur
    }

    [Fact]
    public void ParkingLuDansOpenStreetMap()
    {
        // Parking de 60 × 20 m tourné de 30°, centré à 10 m à l'est du point
        double lat = 45, lon = 5, kx = 111_320 * Math.Cos(lat * Math.PI / 180), ky = 110_574, a = 30 * Math.PI / 180;
        var coins = new[] { (-30.0, -10.0), (30.0, -10.0), (30.0, 10.0), (-30.0, 10.0), (-30.0, -10.0) }
            .Select(p => (x: 10 + p.Item1 * Math.Cos(a) - p.Item2 * Math.Sin(a), y: p.Item1 * Math.Sin(a) + p.Item2 * Math.Cos(a)));
        string geom = string.Join(",", coins.Select(c => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{{\"lat\":{lat + c.y / ky},\"lon\":{lon + c.x / kx}}}")));
        var p = Parkings.lire($"{{\"elements\":[{{\"type\":\"way\",\"geometry\":[{geom}]}}]}}", lon, lat);
        Assert.NotNull(p);
        Assert.Equal(30, p!.angle, 0); Assert.Equal(60, p.longueur, 0); Assert.Equal(20, p.largeur, 0);
        Assert.Equal(10, p.cx, 0); Assert.Equal(0, p.cy, 0);
    }

    [Fact]
    public void OmbriereHorsDesBatiments()
    {
        // Parking de 60 × 30 m ; un bâtiment occupe sa moitié ouest : l'ombrière (50 × 5 m) ne peut tenir qu'au nord ou au sud, hors du bâtiment
        List<(double, double)> parking = [(-30, -15), (30, -15), (30, 15), (-30, 15)];
        List<(double, double)> magasin = [(-30, -8), (0, -8), (0, 8), (-30, 8)];
        var c = Parkings.placer(parking, [magasin], 50, 5, 0);
        Assert.NotNull(c);
        Assert.True(Math.Abs(c!.Value.y) >= 10.5);
        Assert.Null(Parkings.placer(parking, [magasin], 70, 5, 0));        // trop long : rien ne tient
    }
}
