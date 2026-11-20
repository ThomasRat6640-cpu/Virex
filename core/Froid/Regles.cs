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
    const string arr1997 = "arrêté du 16 juillet 1997 (installations de réfrigération à l'ammoniac, autorisation), version AIDA consultée le 20/11/2026";
    const string arr2009 = "arrêté du 19 novembre 2009 (rubrique 4735, déclaration), version AIDA consultée le 20/11/2026";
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
        new("FR-DX-BULBE", SousDomaine.DxCommercial, "détendeur thermostatique",
            "Le bulbe se fixe sur l'aspiration juste après l'évaporateur : jamais après un échangeur, sur un collecteur ou loin de l'évaporateur.",
            Hydro.Nature.Controle, Niveau.ErreurCertaine, NatureSource.Fabricant, null, Froid.Architecture.detenteDirecte, [Phase.Production],
            danfossFn + " p. 8-9", "FroidTests.DxBulbe"),
        new("FR-DX-EGALISATION", SousDomaine.DxCommercial, "détendeur thermostatique à égalisation externe",
            "L'égalisation externe se raccorde sur l'aspiration juste après le bulbe (obligatoire avec un distributeur de liquide).",
            Hydro.Nature.Controle, Niveau.ErreurCertaine, NatureSource.Fabricant, null, Froid.Architecture.detenteDirecte, [Phase.Production],
            danfossFn + " p. 6 et 8", "FroidTests.DxEgalisation"),
        new("FR-EEV-FILTRE-CAPTEURS", SousDomaine.DxCommercial, "détendeur électronique (règle de ce modèle de vanne)",
            "Détendeur électronique : un filtre mécanique en amont ; capteurs de température et de pression juste après l'évaporateur, avant toute vanne ou échangeur.",
            Hydro.Nature.Controle, Niveau.Avertissement, NatureSource.Fabricant, null, Froid.Architecture.detenteDirecte, [Phase.Production],
            "Carel, détendeur électronique E2V-C, notice +050000342 version 1.14, p. 1 (règle liée à ce modèle)", "FroidTests.EevFiltreCapteurs"),
        new("FR-CH-SONDES", SousDomaine.ChambresFroides, "chambre froide avec régulateur",
            "Chaque évaporateur a sa sonde de dégivrage, placée dans l'évaporateur ; la sonde d'ambiance est dans le volume de la chambre, pas sur l'évaporateur.",
            Hydro.Nature.Controle, Niveau.Avertissement, NatureSource.Fabricant, null, null, [Phase.Production, Phase.DegivrageChauffe],
            "AKO, bonnes pratiques et incidents, 3516524A33 Ed. 01 (2022) p. 1-2", "FroidTests.ChambreSondes"),
        new("FR-NEG-EQUILIBRAGE-SOL", SousDomaine.ChambresFroides, "chambre froide négative",
            "Chambre négative : soupape d'équilibrage de pression chauffée (pour qu'elle ne gèle pas) et réchauffage du sol (contre le gel du sol).",
            Hydro.Nature.Controle, Niveau.Avertissement, NatureSource.Recommandation, null, null, [Phase.Production],
            "Énergie Plus, « Choisir l'enveloppe de la chambre froide » (article de 2007, note de mise à jour de juin 2026), parties sol et porte", "FroidTests.NegativeEquilibrageSol"),
        new("FR-ALARME-PERSONNE", SousDomaine.ChambresFroides, "chambre où une personne peut entrer",
            "Une alarme « personne enfermée » équipe la chambre ; seuil (taille, température) à vérifier : aucun texte relu ne le fixe.",
            Hydro.Nature.Controle, Niveau.Avertissement, NatureSource.Recommandation, null, null, [Phase.Production],
            "prompt de Thomas B6 (affirmation de fabricant, seuil non confirmé par un texte : à vérifier)", "FroidTests.AlarmePersonne"),
        new("FR-HUILE-RETOUR", SousDomaine.Commun, "séparateur d'huile",
            "L'huile recueillie par le séparateur retourne aux compresseurs (ligne d'huile vers l'aspiration ou les carters).",
            Hydro.Nature.Controle, Niveau.ErreurCertaine, NatureSource.Fabricant, null, null, [Phase.Production],
            "Copeland, AE-104 System Design, section « Oil Separators », PDF p. 10 (© 2024)", "FroidTests.HuileRetour"),
        new("FR-HUILE-SEPARATEUR-OBLIGATOIRE", SousDomaine.Commun, "évaporateurs noyés à flotteur, installations biétagées ou en cascade",
            "Un séparateur d'huile est obligatoire sur les installations à évaporateurs noyés réglés par flotteur, biétagées ou en cascade.",
            Hydro.Nature.Controle, Niveau.ErreurCertaine, NatureSource.Fabricant, null, null, [Phase.Production],
            "Copeland, AE-104 System Design, section « Oil Separators », PDF p. 10 (© 2024)", "FroidTests.SeparateurObligatoire"),
        new("FR-NH3-PURGE", SousDomaine.Nh3, "point de purge d'une installation à l'ammoniac (huile, liquide)",
            "Chaque point de purge a deux vannes, dont une à contrepoids (ou équivalent), et un point de captage vers un dispositif de neutralisation.",
            Hydro.Nature.Controle, Niveau.ErreurCertaine, NatureSource.Reglementaire, "r717", null, tousEtats, arr1997 + ", article 43", "FroidTests.Nh3Purge"),
        new("FR-NH3-DETECTION", SousDomaine.Nh3, "salle des machines à l'ammoniac",
            "Détecteurs d'ammoniac dans la salle des machines : premier seuil, alarme et ventilation additionnelle ; second seuil, mise à l'arrêt en sécurité.",
            Hydro.Nature.Controle, Niveau.ErreurCertaine, NatureSource.Reglementaire, "r717", null, tousEtats, arr1997 + ", article 42 ; " + arr2009 + ", annexe I point 4.3.1", "FroidTests.Nh3Detection"),
        new("FR-NH3-VENTILATION", SousDomaine.Nh3, "salle des machines à l'ammoniac",
            "La salle des machines a une ventilation mécanique, rejet loin des habitations et des sources de chaleur.",
            Hydro.Nature.Controle, Niveau.ErreurCertaine, NatureSource.Reglementaire, "r717", null, tousEtats, arr1997 + ", article 3", "FroidTests.Nh3Ventilation"),
        new("FR-NH3-ARRET-URGENCE", SousDomaine.Nh3, "installation à l'ammoniac",
            "Arrêt d'urgence indépendant de la conduite ; la mise en sécurité se commande à la main en au moins deux points opposés et signalés.",
            Hydro.Nature.Controle, Niveau.ErreurCertaine, NatureSource.Reglementaire, "r717", null, tousEtats, arr1997 + ", article 39 ; " + arr2009 + ", annexe I point 2.12.2 C", "FroidTests.Nh3ArretUrgence"),
        new("FR-NH3-ICPE-4735", SousDomaine.Nh3, "installation à l'ammoniac",
            "Le régime de la rubrique 4735 (déclaration avec contrôle, autorisation) dépend de la quantité d'ammoniac et de la capacité unitaire des récipients.",
            Hydro.Nature.Controle, Niveau.ControleImpossible, NatureSource.Reglementaire, "r717", null, tousEtats, "nomenclature ICPE, rubrique 4735 (décret n° 2014-285 du 3 mars 2014, art. 4), relevé sur AIDA (Ineris)", "FroidTests.Nh3Icpe"),
        new("FR-GC-STRUCTURE", SousDomaine.Nh3, "dégivrage par gaz chauds d'un évaporateur noyé",
            "Dégivrage par gaz chauds : électrovanne liquide, électrovanne d'aspiration (ouverture douce), électrovanne gaz chauds, et évacuation du condensat par un régulateur de pression.",
            Hydro.Nature.Controle, Niveau.ErreurCertaine, NatureSource.Fabricant, null, null, [Phase.DegivrageVidange, Phase.DegivrageChauffe, Phase.DegivrageEgouttage],
            danfossHb + " p. 76-78", "FroidTests.GazChaudsStructure"),
        new("FR-CO2-ARRET-PRESSION", SousDomaine.Co2, "circuit au CO2 (cascade ou transcritique)",
            "À l'arrêt, le CO2 se réchauffe et sa pression monte (environ 57 bar à 20 °C) : un groupe auxiliaire maintient la pression, ou l'installation est calculée pour cette pression.",
            Hydro.Nature.Controle, Niveau.Avertissement, NatureSource.Fabricant, "r744", null, [Phase.Arret], danfossHb + ", § 10.3.3, PDF p. 157 ; Hussmann, système transcritique au CO2, 3182569_G (juin 2026) p. 6", "FroidTests.Co2ArretPression"),
        new("FR-CO2-SOUPAPE", SousDomaine.Co2, "soupape d'un circuit au CO2",
            "Neige carbonique : une soupape côté vapeur rejette sans conduite, directement à l'atmosphère ; une soupape côté liquide se décharge dans le circuit, au-dessus de 5,2 bar.",
            Hydro.Nature.Controle, Niveau.Avertissement, NatureSource.Fabricant, "r744", null, [Phase.Arret, Phase.Production], danfossHb + ", § 10.4.1, PDF p. 159", "FroidTests.Co2Soupape"),
        new("FR-CO2-DETECTION", SousDomaine.Co2, "circuit au CO2",
            "Le CO2 est inodore, plus lourd que l'air et asphyxiant : un détecteur de fuite permanent avec alarme.",
            Hydro.Nature.Controle, Niveau.Avertissement, NatureSource.Fabricant, "r744", null, tousEtats, "Hussmann, système transcritique au CO2, 3182569_G (juin 2026) p. 6", "FroidTests.Co2Detection"),
        new("FR-TC-STRUCTURE", SousDomaine.Co2, "CO2 transcritique booster",
            "Transcritique : gas cooler, vanne haute pression, réservoir flash ; la vapeur du réservoir repart par une vanne de gaz flash vers l'aspiration MT ou par un compresseur parallèle.",
            Hydro.Nature.Controle, Niveau.ErreurCertaine, NatureSource.Fabricant, "r744", Froid.Architecture.booster, [Phase.Production],
            "Hussmann, système transcritique au CO2, 3182569_G (juin 2026) p. 8 ; Danfoss, AK-PC 782A, BC245386497365fr-000101 (2023.12), § 5.7.6 et 5.7.9", "FroidTests.TranscritiqueStructure"),
        new("FR-AC-CELLULE", SousDomaine.ChambresFroides, "chambre à atmosphère contrôlée",
            "Cellule étanche : soupape de surpression (le rinçage à l'azote chasse le CO2 par elle) et mesure régulière de l'oxygène et du CO2.",
            Hydro.Nature.Controle, Niveau.Avertissement, NatureSource.Fabricant, null, null, [Phase.Production],
            "Storex (Hundredrex b.v.), « Explanation of CA storage » V1, PDF p. 9 (page 8 sur 23)", "FroidTests.AtmosphereControleeCellule"),
        // Lecture : savoir donné à l'IA pour lire une demande ou un plan de froid (une ligne chacune, sans nom de chantier)
        new("FRL-COULEURS", SousDomaine.Commun, "schéma frigorifique de Virex",
            "Couleurs de Virex : refoulement haute pression en rouge, liquide en orange, aspiration en bleu, huile en jaune ; un trait pointillé est une liaison de régulation.",
            Hydro.Nature.Lecture, Niveau.Conseil, NatureSource.DoctrineThomas, null, null, tousEtats, "convention de couleurs de Virex (à trancher par Thomas)", "FroidTests.SavoirFroid"),
        new("FRL-CYCLE", SousDomaine.Commun, "circuit à détente directe",
            "Le circuit se lit dans l'ordre : compresseur, condenseur, réservoir, filtre déshydrateur et voyant, électrovanne, détendeur, évaporateur, puis retour par l'aspiration.",
            Hydro.Nature.Lecture, Niveau.Conseil, NatureSource.Fabricant, null, null, tousEtats, danfossFn + " p. 4-9", "FroidTests.SavoirFroid"),
        new("FRL-DX-BULBE", SousDomaine.DxCommercial, "détendeur thermostatique",
            "Un détendeur thermostatique a son bulbe sur l'aspiration juste après l'évaporateur, et son égalisation externe juste après le bulbe.",
            Hydro.Nature.Lecture, Niveau.Conseil, NatureSource.Fabricant, null, null, tousEtats, danfossFn + " p. 6 et 8-9", "FroidTests.SavoirFroid"),
        new("FRL-DX-CENTRALE", SousDomaine.DxCommercial, "centrale frigorifique",
            "Une centrale : plusieurs compresseurs en parallèle entre deux collecteurs, un séparateur d'huile avec retour d'huile, un réservoir commun, puis un poste par meuble ou par chambre.",
            Hydro.Nature.Lecture, Niveau.Conseil, NatureSource.Fabricant, null, null, tousEtats, "Copeland, AE-104 System Design, section « Oil Separators », PDF p. 10 (© 2024)", "FroidTests.SavoirFroid"),
        new("FRL-NH3-NOYE", SousDomaine.Nh3, "installation à l'ammoniac noyée",
            "Ammoniac noyé : une bouteille séparatrice BP (elle sépare le liquide de la vapeur à basse pression : vapeur vers les compresseurs, liquide vers les évaporateurs), du liquide envoyé aux évaporateurs par des pompes (ou par gravité en thermosiphon), un retour humide vers la bouteille.",
            Hydro.Nature.Lecture, Niveau.Conseil, NatureSource.Fabricant, null, null, tousEtats, danfossHb, "FroidTests.SavoirFroid"),
        new("FRL-NH3-SALLE", SousDomaine.Nh3, "installation à l'ammoniac",
            "Compresseurs, réservoir HP et bouteille sont dans la salle des machines (détection, ventilation, arrêts d'urgence) ; les tuyauteries sont en acier.",
            Hydro.Nature.Lecture, Niveau.Conseil, NatureSource.Fabricant, null, null, tousEtats, danfossHb + " p. 10 ; " + arr1997 + ", articles 3, 39 et 42", "FroidTests.SavoirFroid"),
        new("FRL-CO2-CASCADE", SousDomaine.Co2, "cascade NH3/CO2",
            "Cascade NH3/CO2 : l'échangeur cascade est l'évaporateur de l'ammoniac et le condenseur du CO2 ; l'ammoniac reste dans la salle des machines.",
            Hydro.Nature.Lecture, Niveau.Conseil, NatureSource.Fabricant, null, null, tousEtats, danfossHb + ", PDF p. 18", "FroidTests.SavoirFroid"),
        new("FRL-CO2-BOOSTER", SousDomaine.Co2, "CO2 transcritique booster",
            "Booster transcritique : compresseurs BT qui refoulent dans l'aspiration MT, gas cooler, vanne haute pression, réservoir flash et vanne de gaz flash.",
            Hydro.Nature.Lecture, Niveau.Conseil, NatureSource.Fabricant, null, null, tousEtats, "Hussmann, système transcritique au CO2, 3182569_G (juin 2026) p. 8", "FroidTests.SavoirFroid"),
        new("FRL-CH-SONDES", SousDomaine.ChambresFroides, "chambre froide",
            "Une chambre froide a une sonde d'ambiance dans le volume et une sonde de dégivrage dans l'évaporateur ; une chambre négative a une soupape d'équilibrage chauffée et un sol réchauffé.",
            Hydro.Nature.Lecture, Niveau.Conseil, NatureSource.Recommandation, null, null, tousEtats, "AKO, 3516524A33 Ed. 01 (2022) p. 1-2 ; Énergie Plus, « Choisir l'enveloppe de la chambre froide »", "FroidTests.SavoirFroid"),
        new("FRL-INDIRECT", SousDomaine.Indirect, "froid indirect",
            "Froid indirect : le groupe refroidit de l'eau glacée ou glycolée ; le réseau d'eau se lit comme un schéma hydraulique (batteries, vannes 2 voies, découplage).",
            Hydro.Nature.Lecture, Niveau.Conseil, NatureSource.DoctrineThomas, null, null, tousEtats, "doctrine de Thomas (froid indirect dessiné par les briques hydrauliques)", "FroidTests.SavoirFroid"),
    ];

    const string danfossFn = "Danfoss, Fitters Notes, DKRCC.PF.000.G1.02 (10-2006)";
    public static List<RegleFroid> toutes => liste;
    public static RegleFroid get(string id) => liste.First(r => r.Id == id);

    /// QLMV et QLAV (kg/m³) relevés dans Tecumseh A2L (©2020) p. 16 (base 20 % et 50 % de la LII), pour les fluides qui y figurent.
    public static readonly Dictionary<string, (double qlmv, double qlav)> limitesA2L = new() { ["r455a"] = (0.086, 0.215), ["r454c"] = (0.058, 0.146), ["r1234yf"] = (0.06, 0.14) };
}
