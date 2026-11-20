// Règles de froid. Même principe que core/Hydro/Regles.cs : une règle n'est jamais « toujours vraie » ; elle porte son contexte, son
// fluide ou sa famille, son architecture, l'état concerné, sa nature (obligation réglementaire, prescription d'un fabricant pour son
// matériel, recommandation, doctrine Thomas), sa source avec l'édition exacte et la page, et le test qui la prouve. Rien n'est recopié :
// chaque énoncé est reformulé en une ligne. Sources hors dépôt : ~/Virex-sources/froid/ (liste dans collab/thomas/AUDIT-FROID.md).
namespace Virex.Core.Froid;

public enum SousDomaine { Commun, DxCommercial, Nh3, Co2, ChambresFroides, Indirect }
public enum NatureSource { Reglementaire, Fabricant, Recommandation, DoctrineThomas }
public enum Phase { Production, PumpDown, Arret, DegivrageVidange, DegivrageChauffe, DegivrageEgouttage, RemiseEnFroid, Secours }

public sealed record RegleFroid(string Id, SousDomaine Domaine, string Contexte, string Enonce, Hydro.Nature Nature, Niveau Niveau, NatureSource NatureSource,
    string? Fluide, Architecture? Architecture, Phase[] Etats, string Source, string Test);

public enum Niveau { ErreurCertaine, Avertissement, ControleImpossible, Conseil }

public static class ReglesFroid
{
    static readonly Phase[] tousEtats = Enum.GetValues<Phase>();
    const string danfossHb = "Danfoss, Industrial Refrigeration Application Handbook Ammonia and CO2, AB13778641621700-000801 (2025.01)";

    static readonly List<RegleFroid> liste =
    [
        new("FR-FLUIDE-DIT", SousDomaine.Commun, "tout circuit frigorifique",
            "Le fluide frigorigène est dit ; sans lui, le schéma écrit « fluide à préciser » et les contrôles qui en dépendent sont impossibles.",
            Hydro.Nature.Controle, Niveau.ControleImpossible, NatureSource.DoctrineThomas, null, null, tousEtats, "décision Thomas (20/11/2026)", "FroidTests.FluideDit"),
        new("FR-PUMPDOWN", SousDomaine.DxCommercial, "circuit à détendeur thermostatique avec pump-down demandé",
            "Pump-down : une électrovanne sur la ligne liquide ferme, le compresseur vide l'évaporateur et s'arrête sur un pressostat basse pression.",
            Hydro.Nature.Controle, Niveau.ErreurCertaine, NatureSource.Fabricant, null, Froid.Architecture.detenteDirecte, [Phase.PumpDown, Phase.Arret],
            "Copeland, AE-104 System Design, section « Pumpdown System Control », PDF p. 11 (© 2024)", "FroidTests.PumpDown"),
        new("FR-NH3-CUIVRE", SousDomaine.Nh3, "circuit à l'ammoniac (R717)",
            "L'ammoniac n'est pas compatible avec le cuivre : tuyauteries et composants en acier.",
            Hydro.Nature.Controle, Niveau.ErreurCertaine, NatureSource.Fabricant, "r717", null, tousEtats, danfossHb + " p. 10", "FroidTests.Nh3Cuivre"),
        new("FR-LIQUIDE-EMPRISONNE", SousDomaine.Commun, "tronçon de liquide fermable des deux côtés",
            "Du liquide enfermé entre deux vannes fermées monte en pression en se réchauffant : le tronçon a sa soupape (ou une décharge vers un volume protégé).",
            Hydro.Nature.Controle, Niveau.Avertissement, NatureSource.Fabricant, null, null, [Phase.PumpDown, Phase.Arret, Phase.DegivrageChauffe],
            danfossHb + " p. 127", "FroidTests.LiquideEmprisonne"),
        new("FR-A2L-CHARGE", SousDomaine.Commun, "fluide inflammable (A2L, A2, A3) dans un local",
            "La charge rapportée au volume du local fixe les mesures de sécurité (ventilation, détection avec vannes d'isolement) ; sans charge ni volume, la limite n'est pas vérifiable.",
            Hydro.Nature.Controle, Niveau.ControleImpossible, NatureSource.Fabricant, null, null, tousEtats,
            "Tecumseh, charge des fluides A2L (©2020) p. 16 ; valeurs QLMV et QLAV données pour R455A et R454C seulement", "FroidTests.ChargeA2L"),
    ];

    public static List<RegleFroid> toutes => liste;
    public static RegleFroid get(string id) => liste.First(r => r.Id == id);

    /// QLMV et QLAV (kg/m³) relevés dans Tecumseh A2L (©2020) p. 16 (base 20 % et 50 % de la LII), pour les fluides qui y figurent.
    public static readonly Dictionary<string, (double qlmv, double qlav)> limitesA2L = new() { ["r455a"] = (0.086, 0.215), ["r454c"] = (0.058, 0.146), ["r1234yf"] = (0.06, 0.14) };
}
