// Reconnaissance d'une demande de froid (décision Thomas du 20/11/2026) : une demande de froid ne part jamais dans l'hydraulique.
// Le froid indirect (groupe d'eau glacée ou glycolée, frigoporteur) reste dessiné par les briques hydrauliques : c'est un réseau d'eau.
// Tant que les briques de froid ne savent pas dessiner un montage, il n'est pas dessiné : « montage de froid non reconnu », sans calcul.
namespace Virex.Core.Froid;

public sealed record Lecture(bool Froid, bool Indirect, bool Reconnu, Fluide? Fluide, string? CodeInconnu, List<string> NonDessine);

public static class Demande
{
    static bool a(string t, params string[] mots) => mots.Any(t.Contains);

    /// Lit un texte normalisé (minuscules, sans accents).
    public static Lecture lire(string t)
    {
        var fluide = Fluides.dansTexte(t);
        var code = fluide == null ? Fluides.codeDansTexte(t) : null;
        var indirect = a(t, "eau glycolee", "glycol", "frigoporteur", "froid indirect", "eau glacee", "groupe d eau", "refroidisseur", "chiller");
        var motsFroid = a(t, "chambre froide", "chambre positive", "chambre negative", "chambres positives", "chambres negatives", "frigorifique", "detente directe",
            "compresseur", "evaporateur", "detendeur", "condenseur", "groupe de condensation", "centrale positive", "centrale negative", "centrale frigorifique",
            "meuble frigorifique", "meubles frigorifiques", "meubles positifs", "meubles negatifs", "pump down", "pump-down", "degivrage", "salle de travail",
            "atmosphere controlee", "surgelation", "congelation", "congelateur", "tunnel de refroidissement", "entrepot frigorifique", "transcritique",
            "cascade", "bouteille bp", "thermosiphon", "sas")
            || fluide != null || code != null;
        if (!motsFroid && !indirect) return new(false, false, false, null, null, []);
        // Froid indirect : le réseau d'eau est hydraulique ; le circuit frigorifique interne du groupe n'est pas dessiné
        var dx = a(t, "detente directe", "detendeur", "evaporateur", "groupe de condensation", "centrale", "pump down", "pump-down");
        if (indirect && !dx) return new(true, true, true, fluide, code, []);
        // Ce que le générateur de froid ne sait pas encore dessiner (briques à venir : DX multi-postes, NH3, CO2, tunnels…)
        var manque = new List<string>();
        if (fluide?.Famille == Famille.NH3) manque.Add("ammoniac (noyé, pompé, bouteille BP)");
        if (fluide?.Famille == Famille.CO2) manque.Add("CO2");
        if (a(t, "cascade")) manque.Add("cascade");
        if (a(t, "transcritique", "booster", "flash gas", "compression parallele", "ejecteur")) manque.Add("CO2 transcritique, booster");
        if (a(t, "centrale", "meubles", "multi compresseurs", "deux compresseurs", "2 compresseurs", "quatre compresseurs", "4 compresseurs")) manque.Add("centrale ou plusieurs compresseurs");
        if (a(t, "tunnel", "surgelation", "entrepot", "spirale", "plaques")) manque.Add("tunnel ou entrepôt");
        if (a(t, "thermosiphon", "pompe", "noye", "bouteille bp", "bouteille separatrice")) manque.Add("évaporateurs noyés ou pompés");
        if (a(t, "atmosphere controlee")) manque.Add("atmosphère contrôlée");
        if (a(t, "double flux")) manque.Add("évaporateurs double flux");
        if (a(t, "gaz chauds")) manque.Add("dégivrage par gaz chauds");
        if (a(t, " sas", "trois enceintes", "3 enceintes", "deux evaporateurs", "2 evaporateurs", "trois evaporateurs", "3 evaporateurs", "quatre evaporateurs", "4 evaporateurs", "six evaporateurs", "6 evaporateurs")
            || (a(t, "positive") && a(t, "negative")))
            manque.Add("plusieurs enceintes ou évaporateurs");
        if (indirect) manque.Add("froid indirect et détente directe dans la même demande");
        return new(true, false, manque.Count == 0, fluide, code, manque);
    }

    /// Texte d'avertissement quand le montage n'est pas reconnu.
    public static string nonReconnu(Lecture l) =>
        $"Montage de froid non reconnu : {(l.NonDessine.Count > 0 ? string.Join(", ", l.NonDessine) : "description insuffisante")}. Rien n'est dessiné ni calculé (pas de HMT, pas de diamètre) : ces montages arrivent avec les briques de froid.";

    /// Ligne de la compréhension sur le fluide (jamais de fluide par défaut).
    public static string ligneFluide(Lecture l) =>
        l.Fluide is { } f ? $"Fluide : {f.Nom}, classe de sécurité {f.Classe} ({f.Source})"
        : l.CodeInconnu is { } c ? $"Fluide : {c} (inconnu de la table interne) : contrôles liés au fluide impossibles"
        : "Fluide à préciser : contrôles liés au fluide impossibles (fluide non dit)";
}
