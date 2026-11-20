// États d'un circuit frigorifique (B1, couche 3). Beaucoup d'erreurs ne se voient pas sur un schéma figé : on décrit, pour chaque phase,
// l'état de chaque organe commandé, et le vérificateur contrôle chaque phase. Table par défaut d'un circuit à détente directe ; les
// briques (NH3, CO2, gaz chauds) fourniront leurs propres phases et états.
namespace Virex.Core.Froid;

public enum EtatOrgane { Ouvert, Ferme, Regule, Marche, Arret }

public static class Etats
{
    /// Phases qui existent pour ce schéma (le dégivrage selon la fiche ; le pump-down s'il est demandé ou si le circuit le permet).
    public static List<Phase> phases(Schema s, FicheFroid? f)
    {
        var l = new List<Phase> { Phase.Production, Phase.Arret };
        var pumpDown = f?.pumpDown ?? false;
        if (pumpDown) l.Insert(1, Phase.PumpDown);
        if (f?.degivrage is Degivrage.electrique or Degivrage.gazChauds or Degivrage.eau or Degivrage.frigoporteurChaud)
            l.AddRange([Phase.DegivrageVidange, Phase.DegivrageChauffe, Phase.DegivrageEgouttage, Phase.RemiseEnFroid]);
        return l;
    }

    /// État de chaque organe commandé dans une phase (organes absents du dictionnaire : passifs, toujours ouverts).
    public static Dictionary<string, EtatOrgane> table(Schema s, Phase ph)
    {
        var d = new Dictionary<string, EtatOrgane>();
        foreach (var it in s.items)
        {
            if (it.kind == SymbolKind.compresseur)
                d[it.id] = ph is Phase.Production or Phase.PumpDown or Phase.RemiseEnFroid ? EtatOrgane.Marche : EtatOrgane.Arret;
            else if (it.kind == SymbolKind.electrovanne)
                // électrovanne liquide : fermée pendant le pump-down, à l'arrêt et pendant le dégivrage (vidange, chauffe, égouttage)
                d[it.id] = ph is Phase.Production or Phase.RemiseEnFroid ? EtatOrgane.Ouvert : EtatOrgane.Ferme;
            else if (it.kind == SymbolKind.detendeurFrigo)
                d[it.id] = ph is Phase.Production or Phase.RemiseEnFroid ? EtatOrgane.Regule : EtatOrgane.Ferme;
            else if (it.kind == SymbolKind.vanne || it.kind == SymbolKind.vanneNF)
                d[it.id] = it.kind == SymbolKind.vanneNF ? EtatOrgane.Ferme : (ph == Phase.Secours ? EtatOrgane.Ferme : EtatOrgane.Ouvert);
        }
        return d;
    }

    /// Organes fermés dans une phase (pour la topologie et la vue par état).
    public static HashSet<string> fermes(Schema s, Phase ph) => table(s, ph).Where(kv => kv.Value == EtatOrgane.Ferme).Select(kv => kv.Key).ToHashSet();

    public static string nom(Phase p) => p switch
    {
        Phase.Production => "production", Phase.PumpDown => "pump-down", Phase.Arret => "arrêt", Phase.DegivrageVidange => "dégivrage : vidange",
        Phase.DegivrageChauffe => "dégivrage : chauffe", Phase.DegivrageEgouttage => "dégivrage : égouttage", Phase.RemiseEnFroid => "remise en froid", _ => "secours",
    };
}
