// Course du soleil et éclairement par ciel clair, pour la vue 3D du calculateur photovoltaïque (jauge horaire).
// Formules classiques d'astronomie solaire (déclinaison de Cooper, angle horaire) et modèle de ciel clair simple
// (rayonnement direct de Meinel, masse d'air 1 / sin h, diffus pris à 10 % du direct). C'est une illustration
// heure par heure : le productible annuel du calculateur reste celui de PVGIS.
namespace CalculLibre.Core;

public static class Soleil
{
    public const string source = "Position du soleil : déclinaison de Cooper et angle horaire (heure solaire) ; éclairement par ciel clair : modèle de Meinel (constante solaire 1361 W/m², diffus ≈ 10 % du direct)";

    /// Jour de l'année (1 à 365) du 21 de chaque mois : solstices et équinoxes tombent près du 21.
    public static int jour21(int mois) => new DateTime(2025, Math.Clamp(mois, 1, 12), 21).DayOfYear;

    /// Déclinaison du soleil (°) le jour `jour` de l'année.
    public static double declinaison(int jour) => 23.45 * Math.Sin(2 * Math.PI * (284 + jour) / 365);

    /// Hauteur du soleil au-dessus de l'horizon (°, négative la nuit) et azimut (° depuis le sud, négatif vers l'est,
    /// positif vers l'ouest) à la latitude donnée, le jour `jour`, à l'heure solaire `heure` (12 = midi solaire).
    public static (double hauteur, double azimut) position(double latitude, int jour, double heure)
    {
        double phi = Rad(latitude), d = Rad(declinaison(jour)), w = Rad(15 * (heure - 12));
        double sinh = Math.Sin(phi) * Math.Sin(d) + Math.Cos(phi) * Math.Cos(d) * Math.Cos(w);
        double h = Math.Asin(Math.Clamp(sinh, -1, 1));
        double az = Math.Atan2(Math.Sin(w), Math.Cos(w) * Math.Sin(phi) - Math.Tan(d) * Math.Cos(phi));
        return (Deg(h), Deg(az));
    }

    /// Heures solaires du lever et du coucher (le soleil passe l'horizon). Jour polaire : (0, 24) ; nuit polaire : (12, 12).
    public static (double lever, double coucher) leverCoucher(double latitude, int jour)
    {
        double c = -Math.Tan(Rad(latitude)) * Math.Tan(Rad(declinaison(jour)));
        if (c <= -1) return (0, 24);
        if (c >= 1) return (12, 12);
        double h0 = Deg(Math.Acos(c)) / 15;
        return (12 - h0, 12 + h0);
    }

    /// Éclairement par ciel clair sur un plan incliné de `inclinaison` (°) tourné vers `azimutPlan` (° depuis le sud,
    /// négatif à l'est), soleil à (hauteur, azimut). W/m² ; 0 la nuit.
    public static double eclairement(double hauteur, double azimut, double inclinaison, double azimutPlan)
    {
        if (hauteur <= 0) return 0;
        double h = Rad(hauteur), b = Rad(inclinaison);
        double masseAir = 1 / Math.Max(Math.Sin(h), 0.03);
        double direct = 1361 * Math.Pow(0.7, Math.Pow(masseAir, 0.678));
        double cosIncidence = Math.Sin(h) * Math.Cos(b) + Math.Cos(h) * Math.Sin(b) * Math.Cos(Rad(azimut - azimutPlan));
        return direct * Math.Max(0, cosIncidence) + 0.1 * direct * (1 + Math.Cos(b)) / 2;
    }

    /// Texte d'une heure : 13,5 → « 13 h 30 ».
    public static string heureTexte(double heure)
    {
        int minutes = (int)Math.Round(heure * 60);
        return $"{minutes / 60} h {minutes % 60:00}";
    }

    static double Rad(double d) => d * Math.PI / 180;
    static double Deg(double r) => r * 180 / Math.PI;
}
