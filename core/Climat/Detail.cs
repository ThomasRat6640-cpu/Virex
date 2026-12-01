// Détail des DJU de chauffage : résumé, mois par mois, année par année, et jour par jour avec le calcul écrit.
using System.Globalization;
using System.Text.Json.Nodes;

namespace Virex.Core.Climat;

public static class DetailDju
{
    static readonly string[] mois = ["Janvier", "Février", "Mars", "Avril", "Mai", "Juin", "Juillet", "Août", "Septembre", "Octobre", "Novembre", "Décembre"];

    /// Somme d'un mois d'une année, ramenée au mois entier ; null sous 95 % de jours connus.
    public static double? Mois(SerieClimat s, int annee, int m, MethodeDju methode, double baseT)
    {
        var jours = s.Jours();
        int attendus = DateTime.DaysInMonth(annee, m), n = 0;
        double somme = 0;
        for (int d = 1; d <= attendus; d++)
            if (jours.TryGetValue(new DateOnly(annee, m, d), out var j)) { somme += Dju.Jour(methode, j, baseT, false); n++; }
        return n >= 0.95 * attendus ? somme * attendus / n : null;
    }

    public static double MoyenneMois(SerieClimat s, int debut, int fin, int m, MethodeDju methode, double baseT)
    {
        var v = Enumerable.Range(debut, fin - debut + 1).Select(a => Mois(s, a, m, methode, baseT)).OfType<double>().ToList();
        return v.Count == 0 ? double.NaN : v.Average();
    }

    /// Calcul d'un jour, écrit avec ses chiffres.
    public static string Ecrit(MethodeDju methode, Jour j, double baseT)
    {
        string N(double v) => Fmt.n(v, 1);
        double tm = j.moyenneMinMax, v = Dju.Jour(methode, j, baseT, false);
        switch (methode)
        {
            case MethodeDju.horaire: return $"somme sur 24 h de ({N(baseT)} − T) quand T < {N(baseT)}, divisée par 24";
            case MethodeDju.costic:
                if (baseT >= j.tmax) return $"{N(baseT)} − {N(tm)}";
                if (baseT <= j.tmin) return "Tmin ≥ base : 0";
                return $"({N(baseT)} − ({N(j.tmin)})) × (0,08 + 0,42 × ({N(baseT)} − ({N(j.tmin)})) / ({N(j.tmax)} − ({N(j.tmin)})))";
            case MethodeDju.eurostat: return tm <= 15 ? $"18 − {N(tm)}" : "Tm > 15 °C : 0";
            default: return v > 0 ? $"{N(baseT)} − {N(tm)}" : "Tm ≥ base : 0";
        }
    }

    static JsonArray Textes(params string[] t) => new(t.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());

    static JsonObject Tableau(string id, string titre, JsonArray entetes, JsonArray lignes)
        => new() { ["id"] = id, ["titre"] = titre, ["entetes"] = entetes, ["lignes"] = lignes };

    static string N(double v, int d = 0) => double.IsNaN(v) ? "-" : Fmt.n(v, d);

    /// Ajoute « resume », « graphique », « tableaux » et le mois détaillé (`annee`, `m` : 0 = dernier mois connu).
    public static void Ajouter(JsonObject r, SerieClimat s, MethodeDju methode, double baseT, int annee, int m)
    {
        if (s.DernierJour() is not { } dernier) return;
        var (d10, f10) = Dju.DixDernieres(dernier);
        var normale = Dju.Moyenne(s, 1991, 2020, methode, baseT, false);
        var dix = Dju.Moyenne(s, d10, f10, methode, baseT, false);
        var cours = Dju.EnCours(s, dernier.Year, methode, baseT, false);

        var resume = new JsonArray();
        void Chiffre(string titre, double v, string detail) => resume.Add((JsonNode)new JsonObject { ["titre"] = titre, ["valeur"] = N(v), ["detail"] = detail });
        Chiffre("Normale 1991-2020", normale.valeur, $"moyenne de {normale.anneesRetenues} sommes annuelles");
        Chiffre($"10 dernières années", dix.valeur, $"{d10} à {f10}");
        if (cours != null) Chiffre($"Année {cours.annee}", cours.total,
            cours.coupure < new DateOnly(cours.annee, 12, 31) ? $"réalisé {N(cours.realise)} au {cours.coupure.ToString("dd/MM", CultureInfo.InvariantCulture)} + reste {N(cours.reste)}" : "année terminée");

        var graphique = new JsonArray(); var lignes = new JsonArray();
        double totalN = 0, totalD = 0, totalC = 0;
        for (int k = 1; k <= 12; k++)
        {
            double n = MoyenneMois(s, 1991, 2020, k, methode, baseT), d = MoyenneMois(s, d10, f10, k, methode, baseT);
            var connus = s.Jours().Values.Where(j => j.date.Year == dernier.Year && j.date.Month == k).ToList();
            double? c = connus.Count > 0 ? connus.Sum(j => Dju.Jour(methode, j, baseT, false)) : null;
            bool partiel = c != null && connus.Count < DateTime.DaysInMonth(dernier.Year, k);
            totalN += n; totalD += d; totalC += c ?? 0;
            graphique.Add((JsonNode)new JsonObject { ["mois"] = mois[k - 1][..3], ["normale"] = double.IsNaN(n) ? 0 : Math.Round(n, 1), ["recent"] = double.IsNaN(d) ? 0 : Math.Round(d, 1) });
            lignes.Add((JsonNode)Textes(mois[k - 1], N(n), N(d), c == null ? "-" : N(c.Value) + (partiel ? $" ({connus.Count} j)" : ""),
                                        double.IsNaN(n) || totalN == 0 ? "-" : N(totalN)));
        }
        lignes.Add((JsonNode)Textes("Total", N(totalN), N(totalD), N(totalC), ""));

        var annees = new JsonArray();
        for (int a = 1991; a <= dernier.Year; a++)
        {
            var an = Dju.Annee(s, a, methode, baseT, false);
            bool finie = new DateOnly(a, 12, 31) <= dernier;
            double v = finie && an.utilisable ? an.valeur : double.NaN;
            annees.Add((JsonNode)Textes(a.ToString(), finie ? N(v) : N(an.brut) + " (en cours)",
                double.IsNaN(v) || !(normale.valeur > 0) ? "-" : (v >= normale.valeur ? "+" : "") + N(100 * (v / normale.valeur - 1), 1) + " %",
                finie ? an.manquants.ToString() : "-"));
        }

        if (annee < 1991 || annee > dernier.Year || m < 1 || m > 12) { annee = dernier.Year; m = dernier.Month; }
        var jours = new JsonArray(); double cumul = 0;
        for (int d = 1; d <= DateTime.DaysInMonth(annee, m); d++)
        {
            if (!s.Jours().TryGetValue(new DateOnly(annee, m, d), out var j)) continue;
            double v = Dju.Jour(methode, j, baseT, false); cumul += v;
            jours.Add((JsonNode)Textes($"{d:00}/{m:00}", N(j.tmin, 1), N(j.tmax, 1), N(j.moyenneMinMax, 1), Ecrit(methode, j, baseT), N(v, 1), N(cumul, 1)));
        }

        r["resume"] = resume;
        r["graphique"] = graphique;
        r["mois"] = new JsonObject { ["annee"] = annee, ["mois"] = m, ["dernierAnnee"] = dernier.Year };
        r["tableaux"] = new JsonArray(
            Tableau("mensuel", $"Mois par mois, chauffage base {Fmt.n(baseT, 1)} °C",
                    Textes("Mois", "Normale 1991-2020", $"Moyenne {d10}-{f10}", $"Année {dernier.Year}", "Cumul normale"), lignes),
            Tableau("jours", $"Jour par jour : {mois[m - 1].ToLowerInvariant()} {annee}, total {N(cumul, 1)} DJU",
                    Textes("Jour", "Tmin °C", "Tmax °C", "Tm °C", "Calcul", "DJU", "Cumul"), jours),
            Tableau("annuel", "Année par année", Textes("Année", "DJU chauffage", "Écart à la normale", "Jours manquants"), annees));
    }
}
