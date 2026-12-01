// Degrés-jours unifiés (chauffage et froid). Le calcul ne dépend que des jours de la série, pas de leur source.
namespace Virex.Core.Climat;

public enum MethodeDju { minMax, horaire, costic, eurostat }

/// Somme d'une année. `brut` : somme des jours connus ; `valeur` : ramenée à l'année entière quand il manque des jours.
public sealed record AnneeDju(int annee, double brut, int jours, int attendus)
{
    public int manquants => attendus - jours;
    public bool utilisable => jours >= 0.95 * attendus;
    public double valeur => jours == 0 ? double.NaN : brut * attendus / jours;
}

/// Moyenne des sommes annuelles d'une période (jamais un calcul sur des moyennes mensuelles).
public sealed record MoyenneDju(double valeur, int debut, int fin, int anneesRetenues, int manquants, List<AnneeDju> annees)
{
    public bool complete => anneesRetenues == fin - debut + 1;
}

/// Année en cours : réalisé jusqu'à `coupure`, puis climatologie 1991-2020 des jours restants.
public sealed record AnneeEnCours(int annee, DateOnly coupure, double realise, int manquants, double reste, double total);

public static class Dju
{
    public static string nom(MethodeDju m) => m switch
    {
        MethodeDju.minMax => "Tmin / Tmax : base − (Tmin + Tmax) / 2",
        MethodeDju.horaire => "Intégration horaire : somme des écarts heure par heure, divisée par 24",
        MethodeDju.costic => "COSTIC (France), à partir de Tmin et Tmax",
        _ => "Eurostat : chauffage 18 − Tm si Tm ≤ 15 °C ; froid Tm − 21 si Tm ≥ 24 °C",
    };

    /// Degrés-jours d'un jour. `froid` : degrés au-dessus de la base.
    public static double Jour(MethodeDju m, Jour j, double baseT, bool froid)
    {
        switch (m)
        {
            case MethodeDju.horaire:
                double s = 0;
                foreach (var t in j.heures) s += Math.Max(0, froid ? t - baseT : baseT - t);
                return s / 24;
            case MethodeDju.costic:
                return Costic(j.tmin, j.tmax, baseT, froid);
            case MethodeDju.eurostat:
                double tm = j.moyenneMinMax;
                return froid ? (tm >= 24 ? tm - 21 : 0) : (tm <= 15 ? 18 - tm : 0);
            default:
                return Math.Max(0, froid ? j.moyenneMinMax - baseT : baseT - j.moyenneMinMax);
        }
    }

    public static double Costic(double tmin, double tmax, double s, bool froid)
    {
        // Le froid est le symétrique du chauffage : on retourne l'axe des températures.
        if (froid) return Costic(-tmax, -tmin, -s, false);
        if (s >= tmax) return s - (tmin + tmax) / 2;
        if (s <= tmin) return 0;
        return (s - tmin) * (0.08 + 0.42 * (s - tmin) / (tmax - tmin));
    }

    public static AnneeDju Annee(SerieClimat serie, int annee, MethodeDju m, double baseT, bool froid)
    {
        var jours = serie.Jours();
        double somme = 0; int n = 0, attendus = DateTime.IsLeapYear(annee) ? 366 : 365;
        for (var d = new DateOnly(annee, 1, 1); d.Year == annee; d = d.AddDays(1))
            if (jours.TryGetValue(d, out var j)) { somme += Jour(m, j, baseT, froid); n++; }
        return new AnneeDju(annee, somme, n, attendus);
    }

    public static MoyenneDju Moyenne(SerieClimat serie, int debut, int fin, MethodeDju m, double baseT, bool froid)
    {
        var l = Enumerable.Range(debut, fin - debut + 1).Select(a => Annee(serie, a, m, baseT, froid)).ToList();
        var ok = l.Where(a => a.utilisable).ToList();
        return new MoyenneDju(ok.Count == 0 ? double.NaN : ok.Average(a => a.valeur), debut, fin, ok.Count, l.Sum(a => a.manquants), l);
    }

    /// Dix dernières années civiles terminées avant la dernière donnée connue.
    public static (int debut, int fin) DixDernieres(DateOnly dernier)
    {
        int fin = dernier is { Month: 12, Day: 31 } ? dernier.Year : dernier.Year - 1;
        return (fin - 9, fin);
    }

    public static AnneeEnCours? EnCours(SerieClimat serie, int annee, MethodeDju m, double baseT, bool froid)
    {
        var jours = serie.Jours();
        var connus = jours.Keys.Where(d => d.Year == annee).ToList();
        if (connus.Count == 0) return null;
        var coupure = connus.Max();
        double realise = connus.Sum(d => Jour(m, jours[d], baseT, froid));
        int ecoules = coupure.DayOfYear, manquants = ecoules - connus.Count;
        if (manquants > 0.05 * ecoules) return null;
        realise *= (double)ecoules / connus.Count;
        // Climatologie : pour chaque jour du calendrier restant, la moyenne de ce même jour sur 1991-2020.
        double reste = 0;
        for (var d = coupure.AddDays(1); d.Year == annee; d = d.AddDays(1))
        {
            double somme = 0; int n = 0;
            for (int a = 1991; a <= 2020; a++)
            {
                if (d.Month == 2 && d.Day == 29 && !DateTime.IsLeapYear(a)) continue;
                if (jours.TryGetValue(new DateOnly(a, d.Month, d.Day), out var j)) { somme += Jour(m, j, baseT, froid); n++; }
            }
            if (n == 0) return null;
            reste += somme / n;
        }
        return new AnneeEnCours(annee, coupure, realise, manquants, reste, realise + reste);
    }

    /// Besoin annuel (kWh) à partir du coefficient de déperdition H (W/K). Ce n'est pas un dimensionnement de puissance.
    public static double BesoinAnnuel(double H, double dju) => H * dju * 24 / 1000;
}
