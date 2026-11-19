// Savoir de lecture des schémas hydrauliques, appris avec Thomas sur ses plans (méthode HYDRO, doctrine, charte NF E 04-051).
// Une règle de lecture = une ligne, rangée dans core/Hydro/Regles.cs (nature « lecture ») avec son domaine. Le modèle est petit :
// on ne lui donne que le savoir commun et celui du domaine de la demande. Une règle apprise sur un plan s'ajoute là-bas, sans nom de chantier.
using Virex.Core.Hydro;

namespace Virex.Core;

public static class SavoirHydro
{
    /// Domaines reconnus dans une demande (mots du métier). Vide si rien de précis.
    public static List<Domaine> domaines(string texte)
    {
        var t = Assistant.norm(texte);
        var d = new List<Domaine>();
        bool a(params string[] mots) => mots.Any(t.Contains);
        if (a("froid", "glacee", "chiller", "gf ", "refroidisseur", "tunnel", "ventilo")) d.Add(Domaine.EauGlacee);
        if (a("vapeur", "condensat", "bache", "purgeur vapeur")) d.Add(Domaine.Vapeur);
        if (a("pompe a chaleur", "pac", "geotherm")) d.Add(Domaine.Pac);
        if (a("bois", "buche", "granul", "plaquette", "hydroaccumulation")) d.Add(Domaine.Bois);
        if (a("sous-station", "sous station", "reseau de chaleur", "echangeur")) d.Add(Domaine.SousStation);
        if (a("solaire", "capteur")) d.Add(Domaine.Solaire);
        if (a("chaudiere", "radiateur", "plancher", "aerotherme", "cta", "bouteille", "chauffage")) d.Add(Domaine.Chauffage);
        if (a("ecs", "eau chaude", "ballon", "cumulus", "bouclage")) d.Add(Domaine.Ecs);
        return d;
    }

    /// Savoir de lecture : les règles communes et celles des domaines demandés, une ligne chacune.
    public static string pour(IEnumerable<Domaine> doms, bool plan = false)
    {
        var set = doms.ToHashSet(); set.Add(Domaine.Commun);
        var lignes = Regles.toutes.Where(r => r.Nature == Nature.Lecture && set.Contains(r.Domaine) && (plan || r.Id != "LIRE-SYMBOLES")).Select(r => "- " + r.Enonce);
        return (plan ? "Comment lire le plan (méthode d'un hydraulicien) :\n" : "Ce qu'il faut savoir pour ranger la description :\n") + string.Join("\n", lignes);
    }

    /// Savoir complet pour lire un plan (tous domaines). Gardé pour les appels qui ne connaissent pas le domaine.
    public static string lecture => pour(Enum.GetValues<Domaine>(), plan: true);
}
