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
        var co2 = fluide?.Famille == Famille.CO2 || a(t, "r744") || (a(t, "co2") && !a(t, "epurat", "extraction co2", "epuration"));
        var cascadeNh3Co2 = a(t, "cascade") && fluide?.Famille == Famille.NH3 && co2;
        var booster = co2 && a(t, "transcritique", "booster");
        if (co2 && !cascadeNh3Co2 && !booster) manque.Add("CO2 hors cascade NH3/CO2 et hors transcritique booster");
        if (a(t, "cascade") && !cascadeNh3Co2) manque.Add("cascade autre que NH3/CO2");
        if (a(t, "ejecteur")) manque.Add("éjecteurs");
        if (fluide?.Famille != Famille.NH3 && (a(t, "surgelation", "entrepot") || (a(t, "tunnel") && !a(t, "tunnel de refroidissement")))) manque.Add("tunnel de surgélation ou entrepôt hors ammoniac");
        if (a(t, "spirale", "plaques")) manque.Add("congélateur à plaques ou spirale");
        if (fluide?.Famille != Famille.NH3 && a(t, "thermosiphon", "noye", "bouteille bp", "bouteille separatrice")) manque.Add("évaporateurs noyés ou pompés hors ammoniac");
        if (fluide?.Famille != Famille.NH3 && a(t, "gaz chauds")) manque.Add("dégivrage par gaz chauds hors ammoniac");
        if (fluide?.Famille != Famille.NH3 && a(t, "trois evaporateurs", "3 evaporateurs", "quatre evaporateurs", "4 evaporateurs", "six evaporateurs", "6 evaporateurs")) manque.Add("plus de deux évaporateurs par enceinte");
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
