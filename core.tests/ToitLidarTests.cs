// Forme du toit depuis le relief LiDAR : un toit à deux pans de synthèse doit donner ses deux pans, leur pente et leur orientation.
using Virex.Core;
using Xunit;

public class ToitLidarTests
{
    static (float[] mns, float[] mnt) Maison(int n, double demi, double pente, bool cheminee = false)
    {
        // Maison de 12 × 8 m centrée, faîtage est-ouest à 6 m + pente, sol à 100 m
        var mns = new float[n * n]; var mnt = new float[n * n]; double pas = 2 * demi / n, t = Math.Tan(pente * Math.PI / 180);
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
        {
            double x = -demi + (j + 0.5) * pas, y = demi - (i + 0.5) * pas;
            mnt[i * n + j] = 100;
            bool dedans = Math.Abs(x) < 6 && Math.Abs(y) < 4;
            double z = dedans ? 6 + t * (4 - Math.Abs(y)) : 0;
            if (cheminee && Math.Abs(x - 3) < 0.4 && Math.Abs(y + 2) < 0.4) z += 1.2;
            mns[i * n + j] = (float)(100 + z);
        }
        return (mns, mnt);
    }
    static readonly List<(double, double)> emprise = [(-6, -4), (6, -4), (6, 4), (-6, 4)];

    [Fact]
    public void DeuxPansTrouves()
    {
        var (mns, mnt) = Maison(96, 12, 30);
        var l = ToitLidar.analyser(mns, mnt, 96, 12, emprise, 1.13, 1.72, 8);
        Assert.Equal(100, l.sol, 1);
        var grands = l.pans.Where(p => p.surface > 15).ToList();
        Assert.Equal(2, grands.Count);
        Assert.All(grands, p => Assert.Equal(30, p.pente, 0));
        Assert.Contains(grands, p => Math.Abs(p.azimut) < 2);            // pan sud
        Assert.Contains(grands, p => Math.Abs(Math.Abs(p.azimut) - 180) < 2);   // pan nord
        Assert.Equal(8, l.modules.Count);
        Assert.All(l.modules, m => Assert.True(m.coins.All(c => c[1] < 0.5)));   // sur le pan sud seulement
        // Contour net du pan sud : un rectangle (4 à 6 sommets après simplification)
        var sud = grands.First(p => Math.Abs(p.azimut) < 2);
        Assert.InRange(l.contours[sud.id].Count, 4, 6);
    }

    [Fact]
    public void ObstacleEvite()
    {
        var (mns, mnt) = Maison(96, 12, 30, cheminee: true);
        var sans = ToitLidar.analyser(Maison(96, 12, 30).mns, mnt, 96, 12, emprise, 1.13, 1.72, 100);
        var avec = ToitLidar.analyser(mns, mnt, 96, 12, emprise, 1.13, 1.72, 100);
        Assert.True(avec.capacite < sans.capacite);
        Assert.Contains(-3, avec.classes);
        var o = Assert.Single(avec.obstacles);                                   // la cheminée, vue comme un obstacle net
        Assert.Equal(3, o.x, 0); Assert.Equal(-2, o.y, 0);
        // Aucun module ne couvre la cheminée (x = 3, y = −2)
        Assert.DoesNotContain(avec.modules, m => m.coins.Min(c => c[0]) < 3 && m.coins.Max(c => c[0]) > 3 && m.coins.Min(c => c[1]) < -2 && m.coins.Max(c => c[1]) > -2);
    }
}
