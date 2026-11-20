// Fluides frigorigènes : classe de sécurité selon l'ISO 817 et PRG (AR6), relevés dans Bitzer, Refrigerant Report Quick Guide
// (édition du 23/10/2023), tableaux p. 6 (R134a et remplaçants), p. 7 (R404A et remplaçants), p. 8 (R410A et remplaçants), p. 9 (R22 et
// remplaçants). Aucun fluide n'est refusé : un fluide fluoré est signalé (statut selon le règlement (UE) 2024/573 et l'usage : installation
// neuve, entretien, fluide régénéré, à vérifier). Aucun fluide par défaut : un fluide non dit reste « fluide à préciser ».
namespace Virex.Core.Froid;

public enum Famille { HFC, HFO, MelangeHfoHfc, HCFC, HC, NH3, CO2 }

public sealed record Fluide(string Id, string Nom, Famille Famille, string Classe, double? PrgAr6, string Source)
{
    /// Gaz fluoré : son statut dépend du règlement (UE) 2024/573 et de l'usage.
    public bool Fluore => Famille is Famille.HFC or Famille.HFO or Famille.MelangeHfoHfc or Famille.HCFC;
    public bool Inflammable => Classe.EndsWith("2L") || Classe.EndsWith('2') || Classe.EndsWith('3');
    public bool Toxique => Classe.StartsWith('B');
}

public static class Fluides
{
    const string b6 = "Bitzer Refrigerant Report Quick Guide (23/10/2023) p. 6", b7 = "Bitzer Refrigerant Report Quick Guide (23/10/2023) p. 7",
                 b8 = "Bitzer Refrigerant Report Quick Guide (23/10/2023) p. 8", b9 = "Bitzer Refrigerant Report Quick Guide (23/10/2023) p. 9";

    public static readonly List<Fluide> tous =
    [
        new("r134a", "R134a", Famille.HFC, "A1", null, b6),
        new("r1234yf", "R1234yf", Famille.HFO, "A2L", null, b6),
        new("r1234ze", "R1234ze(E)", Famille.HFO, "A2L", null, b6),
        new("r513a", "R513A", Famille.MelangeHfoHfc, "A1", null, b6),
        new("r450a", "R450A", Famille.MelangeHfoHfc, "A1", null, b6),
        new("r600a", "R600a (isobutane)", Famille.HC, "A3", null, b6),
        new("r404a", "R404A", Famille.HFC, "A1", 4728, b7),
        new("r448a", "R448A", Famille.MelangeHfoHfc, "A1", 1494, b7),
        new("r449a", "R449A", Famille.MelangeHfoHfc, "A1", 1504, b7),
        new("r454a", "R454A", Famille.MelangeHfoHfc, "A2L", 270, b7),
        new("r454c", "R454C", Famille.MelangeHfoHfc, "A2L", 166, b7),
        new("r455a", "R455A", Famille.MelangeHfoHfc, "A2L", 166, b7),
        new("r290", "R290 (propane)", Famille.HC, "A3", 0.02, b7),
        new("r1270", "R1270 (propylène)", Famille.HC, "A3", 1, b7),
        new("r744", "R744 (CO2)", Famille.CO2, "A1", 1, b7),
        new("r410a", "R410A", Famille.HFC, "A1", null, b8),
        new("r32", "R32", Famille.HFC, "A2L", null, b8),
        new("r452b", "R452B", Famille.MelangeHfoHfc, "A2L", null, b8),
        new("r454b", "R454B", Famille.MelangeHfoHfc, "A2L", null, b8),
        new("r22", "R22", Famille.HCFC, "A1", 1960, b9),
        new("r407c", "R407C", Famille.HFC, "A1", 1908, b9),
        new("r717", "R717 (ammoniac)", Famille.NH3, "B2L", null, b9),
    ];

    public static Fluide? get(string? id) => id == null ? null : tous.FirstOrDefault(f => f.Id == id);

    /// Fluide écrit dans un texte (normalisé) : « R449A », « r 449a », « ammoniac », « NH3 », « CO2 », « propane »… null s'il n'y en a pas.
    public static Fluide? dansTexte(string texteNormalise)
    {
        var t = " " + texteNormalise.Replace("-", " ") + " ";
        if (t.Contains("ammoniac") || t.Contains(" nh3")) return get("r717");
        if (t.Contains(" co2") && !t.Contains("extraction co2") && !t.Contains("epuration") && !t.Contains("epurateur")) return get("r744");
        if (t.Contains("propane")) return get("r290");
        if (t.Contains("propylene") && !t.Contains("glycol")) return get("r1270");
        if (t.Contains("isobutane")) return get("r600a");
        var m = System.Text.RegularExpressions.Regex.Match(t, @"\br ?(\d{2,4})\s?([a-z])?\b");
        while (m.Success)
        {
            var id = "r" + m.Groups[1].Value + (m.Groups[2].Success ? m.Groups[2].Value : "");
            if (get(id) is { } f) return f;
            if (get("r" + m.Groups[1].Value) is { } f2) return f2;
            m = m.NextMatch();
        }
        return null;
    }

    /// Code de fluide écrit (même inconnu de la table) : « R1336mzz » → null si rien ne ressemble à un fluide.
    public static string? codeDansTexte(string texteNormalise)
    {
        var m = System.Text.RegularExpressions.Regex.Match(" " + texteNormalise + " ", @"\br ?(\d{2,4}[a-z]{0,4})\b");
        return m.Success ? "R" + m.Groups[1].Value.ToUpperInvariant() : null;
    }

    /// Phrase de la compréhension pour un fluide fluoré (jamais un refus).
    public static string? remarque(Fluide f) => f.Famille == Famille.HCFC
        ? $"{f.Nom} : fluide ancien (HCFC) ; vérifier s'il est encore permis pour l'usage visé."
        : f.Fluore ? $"{f.Nom} : gaz fluoré ; statut selon le règlement (UE) 2024/573 et l'usage (installation neuve, entretien, fluide régénéré), à vérifier." : null;
}
