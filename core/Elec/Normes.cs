// Valeurs de la norme partagées par tout le cœur électrique (unifilaire, tableau réalisé, câblage, calculateur « Tableau électrique »)
// et par le vérificateur. Une valeur ne s'écrit qu'ici ; la règle qui la porte est citée à côté.
namespace Virex.Core.Electrique;

public static class Normes
{
    /// VX-DDR-001 : au moins 2 différentiels 30 mA, 8 circuits au plus par différentiel (sans seuil de surface).
    public const int ddrMini = 2, circuitsParDdr = 8;
    /// VX-RES-001 : réserve de modules libres, en %.
    public const double reserveMini = 20;
    /// VX-SEC-004 : socles par circuit de prises selon le calibre.
    public static int prisesMax(double calibre) => calibre <= 16 ? 8 : 12;

    /// Usages dont la puissance vient de la plaque signalétique (VX-PUI-001).
    public static readonly string[] plaqueSignaletique = ["pac", "clim", "compresseur", "groupeFroid"];
    /// Circuits « spécialisés » du tableau 10-1F : 2,5 mm² / 20 A.
    public static readonly string[] specialises = ["specialise", "lavelinge", "lavevaisselle", "sechelinge", "four", "congelateur", "chauffeeau"];
    /// Circuits comptés à 1 × In dans le tableau 10-1G (VX-DDR-003) ; les autres à 0,5 × In.
    public static readonly string[] chargeDirecte = ["convecteur", "plancher", "chauffage", "irve", "chauffeeau"];
    /// VX-DDR-002 : circuits sous différentiel de type A au moins.
    public static bool typeAExige(string usage) => usage is "plaque" or "lavelinge" or "irve";
    /// VX-DDR-006 : moteurs à variateur (type F en mono, B en tri, si variateur).
    public static bool typeFouB(string usage) => usage is "pac" or "clim" or "piscine";

    /// Ligne « autres circuits » du tableau 10-1F : section minimale pour un calibre ; null au-delà de 32 A (VX-SEC-006).
    public static double? sectionAutres(double calibre) => calibre <= 16 ? 1.5 : calibre <= 20 ? 2.5 : calibre <= 25 ? 4 : calibre <= 32 ? 6 : null;

    /// Calibre maximal d'un usage (tableau 10-1F), hors plaque, chauffage, borne et prises qui ont leurs propres lignes.
    public static double calibreMax(string usage) => usage switch { "eclairage" or "volets" or "vmc" => 16, _ when specialises.Contains(usage) => 20, _ => 32 };

    /// Convecteurs et plancher chauffant (VX-SEC-005) : (puissance maxi W, section mm², calibre A).
    public static readonly (double p, double s, double i)[] convecteurs = [(3500, 1.5, 16), (4500, 2.5, 20), (5750, 4, 25), (7250, 6, 32)];
    public static readonly (double p, double s, double i)[] plancher = [(1700, 1.5, 16), (3400, 2.5, 25), (4200, 4, 32), (5400, 6, 40), (7500, 10, 50)];

    /// Usages dont le tableau 10-1F fixe la protection sans regarder la puissance (la puissance n'est donc pas exigée).
    public static bool ligneFixe(string usage) => usage is "eclairage" or "prises" or "volets" or "vmc" or "plaque" || specialises.Contains(usage);

    /// Calibres normalisés pris pour la ligne « autres circuits ».
    static readonly double[] calibresAutres = [10, 16, 20, 25, 32];

    /// Protection et section d'un départ de logement, d'après le tableau 10-1F seulement.
    /// Rend un motif (et calibre = section = 0) quand le départ est « à calculer » : puissance absente, plaque signalétique absente, hors tableau.
    public static (double calibre, double section, string? aCalculer) dimensionner(string usage, bool tri, double? puissance, double ib, bool plaque)
    {
        if (usage is "eclairage" or "volets") return (16, 1.5, null);
        if (usage == "vmc") return (2, 1.5, null);
        if (usage == "prises") return (20, 2.5, null);
        if (usage == "plaque") return tri ? (20, 2.5, null) : (32, 6, null);
        if (specialises.Contains(usage)) return (20, 2.5, null);
        if (puissance is not > 0) return (0, 0, "puissance non donnée");
        if (plaqueSignaletique.Contains(usage) && !plaque) return (0, 0, "puissance de la plaque signalétique non donnée");
        if (usage is "convecteur" or "chauffage" or "plancher")
        {
            var l = (usage == "plancher" ? plancher : convecteurs).FirstOrDefault(z => puissance <= z.p + 1e-9);
            return l == default ? (0, 0, "au-delà du tableau 10-1F") : (l.i, l.s, null);
        }
        // Borne : courant assigné 16 ou 32 A ; les puissances nominales (3,7 / 7,4 / 11 / 22 kW) donnent 16,1 ou 32,2 A, d'où la tolérance d'un demi-ampère
        if (usage == "irve") return ib <= 16.5 ? (20, 2.5, null) : ib <= 32.5 ? (40, 10, null) : (0, 0, "au-delà du tableau 10-1F");
        double c = calibresAutres.FirstOrDefault(x => x >= ib - 1e-9);
        return c == 0 ? (0, 0, "au-delà du tableau 10-1F") : (c, sectionAutres(c)!.Value, null);
    }

    /// Usage du vérificateur pour un type de circuit de l'unifilaire (Elec.types).
    public static string usageDe(string typeElec) => typeElec switch
    {
        "chauffage" => "convecteur", "ve" => "irve", "circulateur" or "regulation" or "chaudiere" => "autre",
        _ => typeElec,
    };

    /// Usage deviné d'après le libellé d'un circuit relevé (« Prises cuisine », « Borne garage ») ; « autre » si rien ne correspond.
    /// Les mots entiers seulement : « espace repas » ne contient pas la PAC.
    public static string usageDuTexte(string texte)
    {
        string n = " " + System.Text.RegularExpressions.Regex.Replace(Assistant.norm(texte), @"[^a-z0-9]+", " ") + " ";
        bool M(params string[] mots) => mots.Any(m => n.Contains(" " + m + " ") || n.Contains(" " + m + "s "));
        if (M("plaque", "cuisson", "cuisiniere")) return "plaque";
        if (M("lave linge", "machine a laver")) return "lavelinge";
        if (M("borne", "irve", "wallbox", "vehicule electrique", "ve")) return "irve";
        if (M("pompe a chaleur", "pac")) return "pac";
        if (M("clim", "climatisation", "climatiseur")) return "clim";
        if (M("prise", "pc")) return "prises";
        if (M("eclairage", "lumiere", "luminaire", "ecl")) return "eclairage";
        if (M("chauffe eau", "cumulus", "ecs")) return "chauffeeau";
        if (M("plancher chauffant")) return "plancher";
        if (M("convecteur", "radiateur", "chauffage", "seche serviette")) return "convecteur";
        if (M("volet", "volets roulants")) return "volets";
        if (M("vmc")) return "vmc";
        if (M("lave vaisselle")) return "lavevaisselle";
        if (M("seche linge")) return "sechelinge";
        if (M("four")) return "four";
        if (M("congelateur", "refrigerateur", "frigo")) return "congelateur";
        return "autre";
    }
}
