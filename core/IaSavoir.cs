// Savoir de lecture des schémas hydrauliques, appris avec Thomas sur ses plans (méthode HYDRO, doctrine, charte NF E 04-051).
// Une règle de lecture = une ligne, rangée dans core/Hydro/Regles.cs (nature « lecture ») avec son domaine. Le modèle est petit :
// on ne lui donne que le savoir commun et celui du domaine de la demande. Une règle apprise sur un plan s'ajoute là-bas, sans nom de chantier.
// Le rôle des organes (nature « rôle ») sert à l'assistant et à la conversation de l'accueil : seulement les organes nommés dans la question.
using System.Text.RegularExpressions;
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
        if (a("pompe a chaleur", "geotherm") || Regex.IsMatch(t, @"\bpacs?\b")) d.Add(Domaine.Pac);   // « pac » seul : pas dans « capacité » ni « impact »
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

    /// Mots qui nomment l'organe d'une règle de rôle : son contexte, découpé aux virgules, sans accents ni majuscules.
    static IEnumerable<string> mots(Regle r) => r.Contexte.Split(',').Select(m => Assistant.norm(m).Trim()).Where(m => m != "");

    /// Règles de rôle utiles à une question : les organes qu'elle nomme (le nom le plus précis gagne : « purgeur vapeur » écarte
    /// « purgeur », « soupape différentielle » écarte « soupape »), puis le rôle propre aux domaines reconnus. 6 au plus : le modèle est petit.
    public static List<Regle> roles(string question)
    {
        var t = Assistant.norm(question);
        var toutes = Regles.toutes.Where(r => r.Nature == Nature.Role).ToList();
        var touches = toutes.Select(r => (r, mot: mots(r).Where(m => Regex.IsMatch(t, @"(?<![a-z0-9])" + Regex.Escape(m))).OrderByDescending(m => m.Length).FirstOrDefault()))
                            .Where(x => x.mot != null).ToList();
        var nommes = touches.Where(x => !touches.Any(y => y.mot!.Length > x.mot!.Length && y.mot.Contains(x.mot))).Select(x => x.r);
        var doms = domaines(question);
        var duDomaine = toutes.Where(r => r.Domaine != Domaine.Commun && doms.Contains(r.Domaine));
        return nommes.Concat(duDomaine).Distinct().Take(6).ToList();
    }

    /// Savoir donné à l'assistant et à la conversation de l'accueil pour une question. Chaîne vide si la question ne nomme aucun organe ni domaine connu.
    public static string pourQuestion(string question)
    {
        var r = roles(question);
        return r.Count == 0 ? "" : "Savoir du métier pour cette question (juste, tiré des guides) : ta réponse explique ce rôle avec des mots simples. "
                                   + "N'ajoute aucun autre rôle ni aucun chiffre ; si ce savoir suffit, réponds en 2 à 4 phrases.\n"
                                   + string.Join("\n", r.Select(x => "- " + x.Enonce));
    }
}
