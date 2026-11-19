// Course du soleil : valeurs connues à 45° de latitude.
using CalculLibre.Core;
using Xunit;

public class SoleilTests
{
    [Fact]
    public void HauteurAMidi()
    {
        // Midi solaire : hauteur = 90° − latitude + déclinaison ; soleil plein sud
        var juin = Soleil.position(45, Soleil.jour21(6), 12);
        Assert.Equal(90 - 45 + 23.45, juin.hauteur, 0);
        Assert.Equal(0, juin.azimut, 3);
        Assert.Equal(90 - 45 - 23.45, Soleil.position(45, Soleil.jour21(12), 12).hauteur, 0);
        Assert.Equal(45, Soleil.position(45, Soleil.jour21(3), 12).hauteur, 0);   // équinoxe : 90 − latitude
    }

    [Fact]
    public void MatinEtSoir()
    {
        // Le matin à l'est (azimut négatif), le soir à l'ouest, symétriques autour de midi
        var matin = Soleil.position(45, Soleil.jour21(6), 9);
        var soir = Soleil.position(45, Soleil.jour21(6), 15);
        Assert.True(matin.azimut < 0 && soir.azimut > 0);
        Assert.Equal(-matin.azimut, soir.azimut, 6);
        Assert.Equal(matin.hauteur, soir.hauteur, 6);
        // Équinoxe : lever 6 h, coucher 18 h (heure solaire) ; juin : jour plus long (≈ 15 h 30 à 45°)
        var (l, c) = Soleil.leverCoucher(45, Soleil.jour21(3));
        Assert.Equal(6, l, 0); Assert.Equal(18, c, 0);
        var (lj, cj) = Soleil.leverCoucher(45, Soleil.jour21(6));
        Assert.InRange(cj - lj, 15.2, 15.7);
        Assert.True(Soleil.position(45, Soleil.jour21(6), 3).hauteur < 0);   // nuit
        Assert.Equal("13 h 30", Soleil.heureTexte(13.5));
    }

    [Fact]
    public void EclairementCielClair()
    {
        // Midi en juin à 45°, panneau à 30° plein sud : de l'ordre de 900 à 1000 W/m² ; nul la nuit
        var (h, az) = Soleil.position(45, Soleil.jour21(6), 12);
        Assert.InRange(Soleil.eclairement(h, az, 30, 0), 850, 1050);
        Assert.Equal(0, Soleil.eclairement(-5, 0, 30, 0));
        // Le matin, un pan tourné à l'est reçoit plus qu'un pan tourné à l'ouest
        var (hm, azm) = Soleil.position(45, Soleil.jour21(6), 9);
        Assert.True(Soleil.eclairement(hm, azm, 30, -90) > Soleil.eclairement(hm, azm, 30, 90));
    }
}
