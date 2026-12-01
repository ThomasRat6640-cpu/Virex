// Base de règles électriques de Virex (logement, NF C 15-100 série août 2024). Même méthode que core/Hydro et core/Froid :
// une règle = une ligne, avec son identifiant, sa source exacte, sa certitude et le test qui la prouve.
// Source de la recherche : docs/elec/nf-c-15-100-regles-virex.md (30/11/2026). Le texte AFNOR n'a pas été lu (payant) :
// les articles viennent des guides fabricants qui les citent.
// La gravité découle de la certitude : confirmé = erreur ; probable = avertissement ; non confirmé = « contrôle impossible »,
// et aucune valeur non confirmée n'est codée.
namespace Virex.Core.Electrique;

public enum Certitude { Confirme, Probable, NonConfirme }
public enum Gravite { Erreur, Avertissement, ControleImpossible }

/// Une règle : id stable (VX-…), énoncé en une ligne, contexte, certitude, source exacte (norme, édition, article ou tableau), test.
public sealed record Regle(string Id, string Contexte, string Enonce, Certitude Certitude, string Source, string Test)
{
    public Gravite Gravite => Certitude switch { Certitude.Confirme => Gravite.Erreur, Certitude.Probable => Gravite.Avertissement, _ => Gravite.ControleImpossible };
}

public static class Regles
{
    const string P10 = "NF C 15-100-10 (août 2024)";
    const string P1 = "NF C 15-100-1 (août 2024)";
    const string P722 = "NF C 15-100-7-722 (août 2024)";
    /// Le tableau 10-1F est numéroté différemment selon les guides : la source le dit.
    const string T10_1F = P10 + ", tableau 10-1F (art. 10.1.7.7.2 selon Hager 2024 ; 10.1.4.7.2 selon Nexans, numéro à vérifier)";

    static Regle R(string id, string ctx, string enonce, Certitude c, string src, string test) => new(id, ctx, enonce, c, src, test);

    public static readonly List<Regle> toutes =
    [
        // Domaine
        R("VX-DOM-001", "toute installation", "Virex ne vérifie que le logement : tertiaire, chaufferie et local froid sont « non couverts ».", Certitude.NonConfirme,
          P1 + ", domaine d'application ; aucune partie 7-xxx chaufferie trouvée (recherche §1)", "ElecReglesTests.DomaineNonCouvert"),
        R("VX-PUI-001", "tout départ", "Sans puissance connue (ou sans plaque signalétique pour une PAC, une clim, un compresseur, un groupe froid), le départ est refusé : « à calculer ».",
          Certitude.NonConfirme, "décision Thomas (30/11/2026) ; aucune valeur par défaut dans la norme (recherche §6)", "ElecReglesTests.PuissanceACalculer"),

        // Sections et protections (tableau 10-1F, 10-1D, 10-1E)
        R("VX-SEC-001", "circuit terminal de logement", "Section minimale et calibre maximal selon l'usage du circuit (éclairage 1,5/16 ; prises 1,5/16 ou 2,5/20 ; spécialisé et chauffe-eau 2,5/20 ; volets 1,5/16 ; VMC 1,5 ; autres 16→1,5, 20→2,5, 25→4, 32→6 ; borne 2,5/20 ou 10/40).",
          Certitude.Confirme, T10_1F, "ElecReglesTests.SectionParCalibre"),
        R("VX-SEC-002", "plaque de cuisson", "Plaque monophasée : 6 mm² et 32 A ; plaque triphasée : 2,5 mm² et 20 A.", Certitude.Confirme, T10_1F, "ElecReglesTests.Plaque"),
        R("VX-SEC-003", "liaison AGCP → tableau", "Section de l'alimentation du tableau selon l'AGCP : 30 et 45 A → 10 mm² ; 60 A → 16 mm² ; 90 A → 25 mm².", Certitude.Confirme,
          P10 + ", art. 10.1.7.3.2, tableau 10-1D", "ElecReglesTests.AlimentationTableau"),
        R("VX-SEC-004", "circuit de prises", "8 prises au plus sur un circuit 16 A (1,5 mm²), 12 au plus sur un circuit 20 A (2,5 mm²).", Certitude.Confirme, T10_1F, "ElecReglesTests.PrisesParCircuit"),
        R("VX-SEC-005", "convecteurs, plancher chauffant", "Puissance maximale par section : convecteurs 3 500 / 4 500 / 5 750 / 7 250 W pour 1,5 / 2,5 / 4 / 6 mm² ; plancher 1 700 / 3 400 / 4 200 / 5 400 / 7 500 W pour 1,5 / 2,5 / 4 / 6 / 10 mm².",
          Certitude.Confirme, T10_1F, "ElecReglesTests.Chauffage"),
        R("VX-SEC-006", "départ hors du tableau 10-1F", "Un départ que le tableau 10-1F ne couvre pas (au-delà de 32 A hors chauffage au sol et borne) n'est pas dimensionné : « à calculer » par la partie 5-52.",
          Certitude.NonConfirme, P1 + ", art. 523, tableaux 52.8A à 52.8H.2 (valeurs Iz non lues, recherche §2.2) ; décision Thomas (30/11/2026)", "ElecReglesTests.HorsTableau"),
        R("VX-CDT-001", "liaison AGCP → tableau", "Longueur maximale pour 2 % de chute : 10 mm² 33 m à 30 A, 22 m à 45 A ; 16 mm² 53/36/27 m à 30/45/60 A ; 25 mm² 83/56/42/28 m à 30/45/60/90 A (doublé en triphasé pour 30 et 60 A).",
          Certitude.Probable, P10 + ", tableau 10-1E (Éduscol 2018, avant la série 2024)", "ElecReglesTests.ChuteAlimentation"),
        R("VX-IZ-001", "départ triphasé posé en méthode A1, PVC", "In ≤ Iz corrigé : Iz du tableau 52.8A (1,5 → 13,5 A … 95 → 164 A) multiplié par le facteur K.",
          Certitude.Probable, P1 + ", art. 523, tableau 52.8A (extrait ETAP) ; art. 433 (numéro non vérifié)", "ElecReglesTests.IzMethodeA1"),
        R("VX-IZ-002", "départ posé autrement qu'en A1", "Courant admissible des autres méthodes (B1 à G, nappe 52.8F, D2 52.8H.2 sans tolérance de 5 %) : valeurs non lues, contrôle impossible.",
          Certitude.NonConfirme, P1 + ", art. 523.1.2, tableaux 52.8B à 52.8H.2 (recherche §2.2)", "ElecReglesTests.IzAutreMethode"),

        // Différentiels
        R("VX-DDR-001", "tableau de logement", "Au moins 2 interrupteurs différentiels 30 mA, et 8 circuits au plus par différentiel, quelle que soit la surface.", Certitude.Confirme,
          P10 + ", art. 10.1.7.7.3.2", "ElecReglesTests.NombreDeDifferentiels"),
        R("VX-DDR-002", "plaque, cuisinière, lave-linge, borne de recharge", "Ces circuits sont sous un différentiel de type A au moins (le type AC est refusé).", Certitude.Confirme,
          P10 + ", art. 10.1.7.7.3.2", "ElecReglesTests.TypeA"),
        R("VX-DDR-003", "interrupteur différentiel", "Calibre du différentiel ≥ calibre de l'AGCP, ou ≥ 1 × ΣIn (chauffage direct, borne, chauffe-eau) + 0,5 × ΣIn (autres circuits) en aval.",
          Certitude.Confirme, P10 + ", art. 10.1.7.7.3.2, tableau 10-1G", "ElecReglesTests.CalibreDifferentiel"),
        R("VX-DDR-004", "circuit terminal de logement", "Tout circuit terminal est sous un différentiel de 30 mA au plus ; un 300 mA ne le remplace pas (sauf le circuit du parafoudre).", Certitude.Confirme,
          P10 + ", art. 10.1.7.7.3.1 ; arrêté du 3 août 2016, art. 2", "ElecReglesTests.Trente_mA"),
        R("VX-DDR-005", "circuits de prises, circuits d'éclairage", "Les circuits de prises, et ceux d'éclairage, sont répartis chacun sous au moins 2 différentiels (dès qu'il y en a 2 ou plus).",
          Certitude.Confirme, P10 + ", art. 10.1.7.7.3.2", "ElecReglesTests.Repartition"),
        R("VX-DDR-006", "PAC, climatisation, pompe de piscine à variateur", "En tête du circuit : différentiel de type F en monophasé, de type B en triphasé.", Certitude.Probable,
          P1 + ", art. 553.2.6.1 (obligatoire selon Legrand, recommandé selon Hager et Schneider : contradiction n°6)", "ElecReglesTests.TypeFouB"),

        // Borne de recharge
        R("VX-IRVE-001", "point de charge", "Un circuit dédié et un différentiel 30 mA dédié par point de charge, de type A au moins.", Certitude.Confirme,
          P722 + ", art. 722.314.101, 722.411 et 722.531.3", "ElecReglesTests.BorneDediee"),
        R("VX-IRVE-002", "borne en mode 3", "Mode 3 : différentiel de type B, ou type A (ou F) avec un dispositif qui coupe au-delà de 6 mA continu (RDC-DD).", Certitude.Confirme,
          P722 + ", art. 722.531.3", "ElecReglesTests.BorneMode3"),
        R("VX-IRVE-003", "borne triphasée", "Borne triphasée 16 A (11 kW) : 2,5 mm² / 20 A ; 32 A (22 kW) : 10 mm² / 40 A, par la ligne « borne » du tableau 10-1F.", Certitude.Probable,
          T10_1F + " ; application au triphasé déduite (recherche §4)", "ElecReglesTests.BorneTriphasee"),

        // Branchement
        R("VX-ABT-001", "abonnement", "Raccordement monophasé neuf : 12 kVA au plus ; 15 et 18 kVA monophasés seulement pour un site raccordé avant 2009 ; au-delà de 36 kVA : non couvert.",
          Certitude.Confirme, "Enedis NMO-RAC_001E v2 (24/03/2025) § 3.1.1 ; Enedis, contrat CARD-S", "ElecReglesTests.Abonnement"),
        R("VX-ABT-002", "AGCP", "Réglage de l'AGCP : 0,2 kVA par ampère en monophasé (9 kVA → 45 A), 0,6 kVA par ampère en triphasé (36 kVA → 60 A).", Certitude.Probable,
          "Enedis NMO-RAC_001E v2 ; SéQuélec GP 05 (2012) (rapport déduit des exemples)", "ElecReglesTests.ReglageAgcp"),
        R("VX-AGCP-001", "raccordement neuf", "L'AGCP est différentiel 500 mA de type S (sélectif avec les 30 mA en aval).", Certitude.Confirme,
          "NF C 14-100 ; Enedis/SéQuélec, fiche n°2", "ElecReglesTests.AgcpTypeS"),

        // Parafoudre
        R("VX-SPD-001", "logement", "Parafoudre obligatoire : type 1 si paratonnerre ; type 2 si ligne aérienne et Nk > 25 en AQ2 (sauf analyse de risque) ou si la sécurité des personnes en dépend.",
          Certitude.Confirme, P10 + ", art. 10.1.7.7.4, annexe 10A", "ElecReglesTests.Parafoudre"),

        // Schéma et tableau
        R("VX-SCH-001", "schéma d'un tableau de logement", "Le schéma donne pour chaque circuit : protection, calibre, sensibilité, section, application et pièces desservies.", Certitude.Confirme,
          P10 + ", art. 10.1.8.2", "ElecReglesTests.ContenuDuSchema"),
        R("VX-RES-001", "tableau de logement", "Le tableau garde au moins 20 % de modules libres.", Certitude.Probable, P10 + ", art. 10.1.7.6 (valeur d'une source secondaire, Schneider 2024)",
          "ElecReglesTests.Reserve"),
    ];

    public static Regle get(string id) => toutes.First(r => r.Id == id);
}
