// Photovoltaïque : liste du matériel indispensable selon le nombre de panneaux, et ordre de grandeur du prix.
// Les prix sont des fourchettes indicatives (marché français, matériel et pose, hors taxes), à vérifier sur devis :
// ce n'est pas un devis, seulement une approximation pour préparer un projet.
namespace Virex.Core;

/// Une ligne de la liste : désignation, quantité, unité, prix total bas et haut (€ HT), remarque.
public sealed record LigneMateriel(string Poste, string Designation, double Quantite, string Unite, double PrixBas, double PrixHaut, string Remarque = "");

public sealed record EstimationPV(int Panneaux, double PuissanceKWc, List<LigneMateriel> Lignes, double TotalBas, double TotalHaut, List<string> Notes)
{
    public double ParWcBas => PuissanceKWc > 0 ? TotalBas / (PuissanceKWc * 1000) : 0;
    public double ParWcHaut => PuissanceKWc > 0 ? TotalHaut / (PuissanceKWc * 1000) : 0;
}

public static class MaterielPV
{
    /// Panneaux par rangée sur un toit (pour compter rails et pinces d'extrémité).
    public const int ParRangee = 10;
    /// Panneaux en série par chaîne (ordre de grandeur, la chaîne exacte se calcule avec la fiche de l'onduleur).
    public const int ParChaine = 12;
    /// Au-delà de cette puissance, onduleurs de chaîne plutôt que micro-onduleurs.
    public const double SeuilMicroKWc = 9;

    /// Matériel et prix pour `panneaux` panneaux de `puissancePanneau` Wc.
    /// `portiques` > 0 : ombrière de parking (structure acier et fondations à la place des fixations de toit).
    public static EstimationPV estimer(int panneaux, double puissancePanneau, int portiques = 0)
    {
        panneaux = Math.Max(0, panneaux);
        double kwc = panneaux * puissancePanneau / 1000;
        var l = new List<LigneMateriel>();
        var notes = new List<string>();
        if (panneaux == 0) return new(0, 0, l, 0, 0, ["Aucun panneau : rien à chiffrer."]);

        int rangees = (int)Math.Ceiling(panneaux / (double)ParRangee);
        int chaines = (int)Math.Ceiling(panneaux / (double)ParChaine);
        double wc = kwc * 1000;

        // Production
        l.Add(new("Production", $"Panneau photovoltaïque {Fmt.n(puissancePanneau, 0)} Wc", panneaux, "u", wc * 0.22, wc * 0.38));

        // Conversion
        bool micro = kwc <= SeuilMicroKWc;
        int onduleurs = 0;
        if (micro)
        {
            l.Add(new("Conversion", "Micro-onduleur (un par panneau)", panneaux, "u", panneaux * 110, panneaux * 190));
            l.Add(new("Conversion", "Câble de liaison des micro-onduleurs (bus AC)", panneaux, "u", panneaux * 15, panneaux * 30));
            l.Add(new("Conversion", "Passerelle de suivi de production", 1, "u", 100, 250));
        }
        else
        {
            // Onduleurs de chaîne : un appareil de 10 kW jusqu'à 36 kWc, puis des appareils d'environ 50 kW
            double taille = kwc <= 36 ? 10 : 50;
            onduleurs = (int)Math.Ceiling(kwc / 1.1 / taille);
            l.Add(new("Conversion", $"Onduleur de chaîne d'environ {Fmt.n(taille, 0)} kW", onduleurs, "u", wc * 0.07, wc * 0.14, "puissance AC d'environ 0,9 × la puissance crête"));
            l.Add(new("Protection DC", "Coffret DC (sectionneur, parafoudre) par onduleur", onduleurs, "u", onduleurs * 180, onduleurs * 400));
            l.Add(new("Câblage DC", "Paire de connecteurs MC4", chaines * 2 + 2, "paires", (chaines * 2 + 2) * 4, (chaines * 2 + 2) * 9));
            l.Add(new("Câblage DC", "Câble solaire 6 mm² (rouge et noir)", Math.Round(chaines * 2 * 25.0), "m", chaines * 50 * 1.2, chaines * 50 * 2.2));
        }

        if (portiques > 0)
        {
            // Ombrière : portiques acier (poteau et console), pannes, fondations, bac de récupération des eaux, éclairage sous ombrière
            l.Add(new("Structure", "Portique acier galvanisé (poteau HEA et poutre console IPE, voir le calcul)", portiques, "u", portiques * 1800, portiques * 3500));
            double pannes = Math.Ceiling(panneaux * 1.15 * 2);
            l.Add(new("Structure", "Panne acier (support des panneaux)", pannes, "m", pannes * 12, pannes * 25));
            l.Add(new("Fondations", "Massif béton armé par portique (étude de sol à prévoir)", portiques, "u", portiques * 900, portiques * 2500));
            l.Add(new("Fixation", "Bride et visserie inox de fixation des panneaux", panneaux * 4, "u", panneaux * 4 * 1.5, panneaux * 4 * 3.5));
            l.Add(new("Structure", "Gouttière et descente des eaux pluviales", Math.Ceiling(panneaux * 1.15), "m", panneaux * 1.15 * 15, panneaux * 1.15 * 35));
            l.Add(new("Parking", "Éclairage LED sous ombrière (un luminaire par portique)", portiques, "u", portiques * 150, portiques * 400));
            l.Add(new("Parking", "Protection de poteau (butée de roue ou fourreau)", portiques, "u", portiques * 60, portiques * 200));
        }
        else
        {
        // Fixation (toit en pente, ordre de grandeur)
        double rails = Math.Ceiling(panneaux * 1.15 * 2);
        l.Add(new("Fixation", "Rail aluminium", rails, "m", rails * 7, rails * 14));
        int crochets = (int)Math.Ceiling(panneaux * 2.5);
        l.Add(new("Fixation", "Crochet de toit (ou patte selon la couverture)", crochets, "u", crochets * 6, crochets * 14));
        l.Add(new("Fixation", "Pince intermédiaire", Math.Max(0, 2 * (panneaux - rangees)), "u", 2 * (panneaux - rangees) * 1.5, 2 * (panneaux - rangees) * 3.5));
        l.Add(new("Fixation", "Pince d'extrémité", 4 * rangees, "u", 4 * rangees * 1.5, 4 * rangees * 3.5));
        l.Add(new("Fixation", "Éclisse de jonction de rails", 2 * rangees, "u", 2 * rangees * 3, 2 * rangees * 7));
        }

        // Protection et raccordement AC
        l.Add(new("Protection AC", "Coffret AC (disjoncteur, différentiel 30 mA, parafoudre)", Math.Max(1, onduleurs), "u", Math.Max(1, onduleurs) * 150, Math.Max(1, onduleurs) * 450));
        double ac = 15 + 5 * Math.Max(1, onduleurs);
        l.Add(new("Câblage AC", "Câble AC jusqu'au tableau (section à calculer)", ac, "m", ac * 3, ac * 10));

        // Terre
        double terre = Math.Ceiling(15 + panneaux * 1.0);
        l.Add(new("Terre", "Conducteur de terre vert-jaune 6 mm² et cosses (masses des cadres et rails)", terre, "m", terre * 1.5, terre * 3));

        // Signalétique et dossier
        l.Add(new("Sécurité", "Étiquettes de signalisation (« courant continu, ne pas manœuvrer en charge »)", 1, "lot", 20, 60));

        // Pose et démarches (ordres de grandeur)
        l.Add(new("Pose", portiques > 0 ? "Main-d'œuvre : montage de la structure, pose et mise en service" : "Main-d'œuvre de pose et mise en service", kwc, "kWc", wc * (portiques > 0 ? 0.35 : 0.25), wc * (portiques > 0 ? 0.70 : 0.55)));
        if (kwc <= 36) l.Add(new("Démarches", "Attestation de conformité (Consuel)", 1, "u", 150, 250, "obligatoire avant raccordement"));
        l.Add(new("Démarches", "Raccordement au réseau", 1, "u", kwc <= 36 ? 0 : 1500, kwc <= 36 ? 1200 : 15000, "dépend du gestionnaire de réseau et de la distance"));

        double bas = l.Sum(x => x.PrixBas), haut = l.Sum(x => x.PrixHaut);
        notes.Add("Fourchettes indicatives hors taxes (matériel et pose, marché français), à vérifier sur devis : ce n'est pas un devis.");
        notes.Add(micro ? $"Jusqu'à {Fmt.n(SeuilMicroKWc, 0)} kWc : micro-onduleurs, un par panneau." : $"Au-delà de {Fmt.n(SeuilMicroKWc, 0)} kWc : onduleurs de chaîne ; environ {chaines} chaîne(s) de {ParChaine} panneaux, à recalculer avec les tensions de l'onduleur choisi.");
        notes.Add(portiques > 0 ? $"Ombrière de parking : {portiques} portiques acier sur massifs béton ; profils et charges dans le calcul de l'ombrière, fondations selon l'étude de sol." : "Fixation comptée pour un toit en pente avec des rangées d'environ " + ParRangee + " panneaux ; toit-terrasse ou sol : supports lestés, autre chiffrage.");
        notes.Add("Sections des câbles et calibres des protections : à calculer (calculateurs de la catégorie Électricité).");
        return new(panneaux, kwc, l, bas, haut, notes);
    }
}
