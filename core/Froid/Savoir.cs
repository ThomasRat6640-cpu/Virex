// Savoir de lecture du froid donné à l'IA (même principe que core/IaSavoir.cs pour l'hydraulique) : les règles de nature « lecture »
// de core/Froid/Regles.cs, le commun et seulement les sous-domaines de la demande (le modèle est petit).
namespace Virex.Core.Froid;

public static class SavoirFroid
{
    /// Sous-domaines du froid reconnus dans une demande. Vide si ce n'est pas du froid.
    public static List<SousDomaine> domaines(string texte)
    {
        var t = Assistant.norm(texte);
        var lf = Demande.lire(t);
        if (!lf.Froid) return [];
        bool a(params string[] mots) => mots.Any(t.Contains);
        var d = new List<SousDomaine> { SousDomaine.Commun };
        if (lf.Indirect) { d.Add(SousDomaine.Indirect); return d; }
        if (lf.Fluide?.Famille == Famille.NH3 || a("bouteille bp", "bouteille separatrice", "noye", "thermosiphon", "pompe de recirculation")) d.Add(SousDomaine.Nh3);
        if (lf.Fluide?.Famille == Famille.CO2 || a("transcritique", "booster", "r744") || (a("cascade") && a("co2"))) d.Add(SousDomaine.Co2);
        if (lf.Fluide?.Famille != Famille.NH3 && !d.Contains(SousDomaine.Co2)) d.Add(SousDomaine.DxCommercial);
        if (a("chambre", "meuble", "tunnel", "entrepot", "sas", "atmosphere controlee", "salle de travail")) d.Add(SousDomaine.ChambresFroides);
        return d;
    }

    /// Savoir de lecture des sous-domaines donnés, une ligne par règle.
    public static string pour(IEnumerable<SousDomaine> doms)
    {
        var set = doms.ToHashSet(); set.Add(SousDomaine.Commun);
        return "Ce qu'il faut savoir pour lire une installation de froid :\n" + string.Join("\n", ReglesFroid.toutes.Where(r => r.Nature == Hydro.Nature.Lecture && set.Contains(r.Domaine)).Select(r => "- " + r.Enonce));
    }
}
