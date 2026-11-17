// Câblage électrique d'une chaufferie : une liste d'appareils (sondes, circulateurs, vannes motorisées, générateurs…),
// chacun avec sa référence du catalogue chaufferie, reliés à leur régulateur (fonction, câble, bornes).
// La liste se saisit à la main, ou se déduit d'un schéma P&ID. Les interfaces ne font que dessiner.
using System.Text.Json.Nodes;

namespace CalculLibre.Core;

/// Un type d'appareil que l'on sait câbler.
/// `bornes` : sonde, contact, relais, relais2 (vanne 3 points), sec (contact sec), serie, analog, relais+analog, bus.
/// `rang` : ordre d'affichage (0 sondes, 1 contacts, 2 sorties, 3 générateurs). `alim` : type de circuit du tableau (Elec.types), ou "".
public sealed record CablageType(string id, string nom, string prefixe, string famille, string fonction, string cable, bool puissance, int rang, string bornes, string alim = "");

/// Une référence du catalogue chaufferie : un matériel précis pour un type d'appareil.
/// `cable`, `bornes`, `fonction` vides : ceux du type. Les références « Générique » viennent du cœur, les autres sont saisies par l'utilisateur.
/// `source` : page du fournisseur où la référence a été relevée (vide pour les génériques et celles de l'utilisateur).
/// `designation` : ce qu'est le matériel, en clair (« servomoteur 230 V, 3 points ») ; `reference` : son code chez le fabricant.
public sealed record CablageReference(string id, string type, string marque, string reference, string cable = "", string bornes = "", string fonction = "", string source = "", string designation = "")
{
    public string libelle => string.Join(" — ", new[] { marque, reference, designation }.Where(x => x.Length > 0));
    /// Clé de classement dans le catalogue : la désignation, sinon la référence.
    public string tri => Assistant.norm(designation.Length > 0 ? designation : reference);
}

/// Un appareil de la chaufferie à câbler.
public sealed class CablageAppareil
{
    public string type = "sonde";
    public string repere = "";
    /// Identifiant de la référence choisie dans le catalogue ; vide = première référence générique du type.
    public string reference = "";
    public string regulateur = "Régulation";
    /// Identifiant de l'organe dans le schéma P&ID d'origine ; vide si l'appareil a été ajouté à la main.
    public string itemId = "";
    public CablageAppareil copy() => (CablageAppareil)MemberwiseClone();
}

public sealed class CablageInstallation
{
    public string name = "Chaufferie";
    public List<CablageAppareil> appareils = [];
}

/// Une liaison entre un régulateur et un appareil.
public sealed class CablageLiaison
{
    public string repere = "", itemId = "", appareil = "", nom = "", reference = "", fonction = "", cable = "", bornes = "";
    /// Document où la référence a été relevée ; vide pour une référence générique ou de l'utilisateur.
    public string source = "";
    /// Vrai : liaison en 230 V. Faux : très basse tension (sonde, contact, bus, signal).
    public bool puissance;
    /// Ordre d'affichage : 0 sondes, 1 contacts, 2 sorties, 3 générateurs.
    public int rang;
}

public sealed class CablageRegulateur
{
    public string label = "Régulation";
    public List<CablageLiaison> liaisons = [];
    public int entreesSonde, entreesContact, sortiesRelais, sortiesAnalogiques;
}

/// Une alimentation à prévoir au tableau électrique.
public sealed record CablageAlimentation(string appareil, string cable, string protection, string remarque);

public sealed class CablageResultats
{
    public List<CablageRegulateur> regulateurs = [];
    public List<CablageAlimentation> alimentations = [];
    public IEnumerable<CablageLiaison> liaisons => regulateurs.SelectMany(r => r.liaisons);
}

public static class Cablage
{
    const string Sonde = "Mesures", Secu = "Sécurités et contacts", Org = "Pompes et vannes", Prod = "Production", Div = "Divers";

    /// Tout ce que l'on sait câbler dans une chaufferie.
    public static readonly List<CablageType> types =
    [
        new("sonde", "Sonde", "S", Sonde, "Mesure de température (entrée sonde)", "2 × 0,75 mm²", false, 0, "sonde"),
        new("sondeExt", "Sonde extérieure", "SE", Sonde, "Température extérieure, pour la loi d'eau (entrée sonde)", "2 × 0,75 mm²", false, 0, "sonde"),
        new("sondeAmb", "Sonde d'ambiance", "SA", Sonde, "Température de la pièce (entrée sonde)", "2 × 0,75 mm²", false, 0, "sonde"),
        new("sondePression", "Sonde de pression", "SP", Sonde, "Mesure de pression (entrée 4-20 mA ou 0-10 V)", "2 × 0,75 mm² blindé", false, 0, "sonde"),
        new("thermostat", "Thermostat d'ambiance", "TA", Secu, "Demande de chauffage de la zone (entrée tout ou rien)", "2 × 0,75 mm²", false, 1, "contact"),
        new("flowSwitch", "Contrôleur de débit", "FS", Secu, "Contact de débit (entrée tout ou rien)", "2 × 0,75 mm²", false, 1, "contact"),
        new("pressostat", "Pressostat", "HP", Secu, "Contact de sécurité pression (entrée tout ou rien)", "2 × 0,75 mm²", false, 1, "contact"),
        new("manqueEau", "Sécurité manque d'eau", "ME", Secu, "Contact de sécurité manque d'eau (entrée tout ou rien)", "2 × 0,75 mm²", false, 1, "contact"),
        new("debitmetre", "Débitmètre", "D", Secu, "Impulsions de débit (entrée tout ou rien)", "2 × 0,75 mm²", false, 1, "contact"),
        new("compteur", "Compteur", "CE", Secu, "Impulsions de comptage (entrée tout ou rien)", "2 × 0,75 mm²", false, 1, "contact"),
        new("aquastat", "Aquastat", "AQ", Secu, "Sécurité : coupe le circulateur, câblé en série sur son alimentation", "3G1,5 mm²", true, 2, "serie"),
        new("pompe", "Circulateur", "P", Org, "Marche / arrêt du circulateur (sortie relais 230 V)", "3G1,5 mm²", true, 2, "relais"),
        new("vanne3V", "Vanne 3 voies", "V3V", Org, "Servomoteur 3 points : ouverture, fermeture (2 sorties relais 230 V)", "4G1,5 mm²", true, 2, "relais2"),
        new("vanne2V", "Vanne 2 voies", "V2V", Org, "Vanne motorisée tout ou rien (sortie relais 230 V)", "3G1,5 mm²", true, 2, "relais"),
        new("electrovanne", "Électrovanne", "EV", Org, "Bobine d'électrovanne (sortie relais 230 V)", "3G1,5 mm²", true, 2, "relais"),
        new("chaudiere", "Chaudière", "CH", Prod, "Demande de chauffe (contact sec ou bus, selon la notice)", "2 × 0,75 mm²", false, 3, "sec", "chaudiere"),
        new("pac", "Pompe à chaleur", "PAC", Prod, "Demande de marche (contact sec ou bus, selon la notice)", "2 × 0,75 mm²", false, 3, "sec", "pac"),
        new("groupeFroid", "Groupe froid", "GF", Prod, "Demande de marche (contact sec ou bus, selon la notice)", "2 × 0,75 mm²", false, 3, "sec", "pac"),
        new("compresseur", "Compresseur", "CP", Prod, "Commande du contacteur du compresseur (sortie relais 230 V)", "3G1,5 mm²", true, 3, "relais", "pac"),
        new("appoint", "Appoint électrique", "RE", Prod, "Commande du contacteur de la résistance d'appoint (sortie relais 230 V)", "3G1,5 mm²", true, 3, "relais", "chauffeeau"),
        new("alarme", "Report de défaut", "AL", Div, "Voyant ou alarme de synthèse (contact sec)", "2 × 0,75 mm²", false, 2, "sec"),
    ];

    public static CablageType type(string id) => types.FirstOrDefault(t => t.id == id) ?? types[0];

    /// Références génériques du catalogue chaufferie : les variantes de technologie qui changent le câblage.
    /// La première de chaque type est celle prise par défaut. Les marques et références réelles s'ajoutent par l'utilisateur.
    public static readonly List<CablageReference> catalogue = Generiques();

    static List<CablageReference> Generiques()
    {
        const string G = "Générique";
        var l = new List<CablageReference>
        {
            new("g.sonde.ntc", "sonde", G, "Sonde NTC 10 kΩ, à plongeur ou d'applique"),
            new("g.sonde.pt1000", "sonde", G, "Sonde Pt1000"),
            new("g.sondeExt.ntc", "sondeExt", G, "Sonde extérieure NTC, façade nord"),
            new("g.sondeAmb.ntc", "sondeAmb", G, "Sonde d'ambiance NTC"),
            new("g.sondeAmb.bus", "sondeAmb", G, "Commande d'ambiance sur bus", bornes: "bus", fonction: "Température et réglages de la pièce, par le bus du régulateur"),
            new("g.sondePression.420", "sondePression", G, "Transmetteur 4-20 mA"),
            new("g.sondePression.010", "sondePression", G, "Transmetteur 0-10 V, alimenté 24 V", cable: "3 × 0,75 mm² blindé"),
            new("g.thermostat.sec", "thermostat", G, "Thermostat à contact sec"),
            new("g.thermostat.230", "thermostat", G, "Thermostat 230 V", cable: "3G1,5 mm²", fonction: "Demande de chauffage de la zone, thermostat alimenté en 230 V"),
            new("g.pompe.fixe", "pompe", G, "Circulateur 230 V, marche / arrêt"),
            new("g.pompe.pwm", "pompe", G, "Circulateur à vitesse variable, signal PWM ou 0-10 V", cable: "3G1,5 mm² + 2 × 0,75 mm²", bornes: "relais+analog",
                fonction: "Alimentation 230 V par relais, vitesse par signal PWM ou 0-10 V"),
            new("g.vanne3V.3pts", "vanne3V", G, "Servomoteur 3 points 230 V"),
            new("g.vanne3V.010", "vanne3V", G, "Servomoteur 0-10 V, alimenté 24 V", cable: "3 × 0,75 mm²", bornes: "analog", fonction: "Position de la vanne par signal 0-10 V (sortie analogique)"),
            new("g.vanne2V.tor", "vanne2V", G, "Vanne motorisée tout ou rien 230 V"),
            new("g.vanne2V.fin", "vanne2V", G, "Vanne tout ou rien 230 V avec contact de fin de course", cable: "5G1,5 mm²",
                fonction: "Vanne motorisée tout ou rien, le contact de fin de course autorise le circulateur"),
            new("g.chaudiere.sec", "chaudiere", G, "Commande par contact sec"),
            new("g.chaudiere.bus", "chaudiere", G, "Commande par bus de communication", bornes: "bus", fonction: "Demande de chauffe et consigne par le bus (protocole selon la notice)"),
            new("g.pac.sec", "pac", G, "Commande par contact sec"),
            new("g.pac.bus", "pac", G, "Commande par bus de communication", bornes: "bus", fonction: "Demande de marche et consigne par le bus (protocole selon la notice)"),
        };
        // Les autres types : une seule référence générique, celle du type
        foreach (var t in types.Where(t => !l.Any(x => x.type == t.id))) l.Add(new($"g.{t.id}", t.id, G, t.nom + " standard"));
        // Références de marques : « CODE — désignation » est séparé en référence et désignation, pour classer par désignation
        foreach (var r in Thermador().Concat(Fabricants()))
        {
            int k = r.reference.IndexOf(" — ", StringComparison.Ordinal);
            string d = k > 0 ? r.reference[(k + 3)..] : "";
            l.Add(k > 0 ? r with { reference = r.reference[..k], designation = char.ToUpperInvariant(d[0]) + d[1..] } : r);
        }
        return l;
    }

    public const string releveMarques = "Références de marques : sélection relevée le 16/11/2026 sur les sites et documents cités (fabricants et distributeurs), désignations abrégées. "
        + "Vérifier la référence, la disponibilité et la notice avant de commander ou de câbler.";

    /// Marque sous laquelle une référence est rangée dans le catalogue ; celles de l'utilisateur sans marque vont dans « Mes références ».
    public static string marqueDe(CablageReference r) => r.marque.Trim().Length > 0 ? r.marque.Trim() : "Mes références";

    /// Le catalogue rangé par marque (génériques d'abord, puis ordre alphabétique), et par désignation dans chaque marque.
    public static List<(string marque, List<CablageReference> references)> parMarque(IEnumerable<CablageReference>? perso = null)
        => catalogue.Concat(perso ?? []).GroupBy(marqueDe)
            .OrderBy(g => g.Key == "Générique" ? 0 : 1).ThenBy(g => Assistant.norm(g.Key), StringComparer.Ordinal)
            .Select(g => (g.Key, g.OrderBy(r => r.tri, StringComparer.Ordinal).ThenBy(r => r.reference, StringComparer.Ordinal).ToList())).ToList();

    /// Sélection de matériel de fabricants courants en chaufferie et en gestion technique du bâtiment.
    /// Chaque référence cite le document où elle a été relevée. Le câblage suit la tension et la commande indiquées par ce document.
    static List<CablageReference> Fabricants()
    {
        const string v24 = "Servomoteur 3 points alimenté en 24 V (2 sorties relais, par un transformateur 24 V)";
        const string v010 = "Position de la vanne par signal 0-10 V (sortie analogique), moteur alimenté en 24 V";
        const string actif = "Mesure de température par signal 0-10 V (entrée analogique), transmetteur alimenté en 24 V";
        const string siemensMall = "https://mall.industry.siemens.com/mall/en/uk/Catalog/Products/10521655";
        const string siemensSSB = "https://arbo.it/content/product_assets/03/e8/03e818e55f399e6b738d6366710b9241/schede_tecniche/SSB.pdf";
        const string sauter = "https://www.sauter-controls.com/";
        const string sauterAVM = "https://www.sauter-controls.com/wp-content/uploads/2019/04/1013804.pdf";
        const string ddRichardson = "https://www.richardson.fr/files/richardson/technical_document/339/357380_t9318d.pdf";
        const string wiloGuide = "https://wilo.com/za/en/Solutions-Finder/Selection-and-configuration/Replacement-guide/en/biral/biral-m/m-13?t=0";
        const string wiloDoc = "https://cms.media.wilo.com/cdndoc/wilo302720/3894573/wilo302720.pdf";
        return
        [
            // Siemens : sondes LG-Ni1000 et servomoteurs de vannes
            new("si.QAC22", "sondeExt", "Siemens", "QAC22 — sonde extérieure LG-Ni1000", source: siemensMall),
            new("si.QAE2120.010", "sonde", "Siemens", "QAE2120.010 — sonde à plongeur 100 mm LG-Ni1000, avec doigt de gant", source: siemensMall),
            new("si.QAD22", "sonde", "Siemens", "QAD22 — sonde d'applique LG-Ni1000", source: siemensMall),
            new("si.QAA24", "sondeAmb", "Siemens", "QAA24 — sonde d'ambiance LG-Ni1000 (remplacée par la QAA2120)", source: siemensMall),
            new("si.QAA2120", "sondeAmb", "Siemens", "QAA2120 — sonde d'ambiance LG-Ni1000", source: "https://sid.siemens.com/api/khub/documents/ZYWTv6J1QXaPS~JlyzifNA/content"),
            new("si.SAS31.00", "vanne3V", "Siemens", "SAS31.00 — servomoteur de vanne 230 V, 3 points, 400 N", source: "https://www.lemu.dk/en/product/sas3100-valve-actuator-400n-55mm-id-7826992502"),
            new("si.SSB31", "vanne3V", "Siemens", "SSB31 — servomoteur de petite vanne 230 V, 3 points, 200 N", source: siemensSSB),
            new("si.SSB81", "vanne3V", "Siemens", "SSB81 — servomoteur de petite vanne 24 V, 3 points", cable: "3 × 0,75 mm²", bornes: "relais2tbt", fonction: v24, source: siemensSSB),
            new("si.SSB61", "vanne3V", "Siemens", "SSB61 — servomoteur de petite vanne 24 V, 0-10 V", cable: "3 × 0,75 mm²", bornes: "analog", fonction: v010, source: siemensSSB),
            // Sauter : sondes Ni1000, transmetteurs 0-10 V, servomoteurs de vannes
            new("sa.EGT301F102", "sondeExt", "Sauter", "EGT301F102 — sonde extérieure Ni1000", source: sauter),
            new("sa.EGT301F031", "sondeExt", "Sauter", "EGT301F031 — transmetteur de température extérieure 0-10 V", cable: "3 × 0,75 mm²", fonction: actif, source: sauter),
            new("sa.EGT311F102", "sonde", "Sauter", "EGT311F102 — sonde d'applique Ni1000", source: sauter),
            new("sa.EGT311F031", "sonde", "Sauter", "EGT311F031 — transmetteur d'applique 0-10 V", cable: "3 × 0,75 mm²", fonction: actif, source: sauter),
            new("sa.EGT354F102", "sonde", "Sauter", "EGT354F102 — sonde à câble Ni1000, 50 mm", source: sauter),
            new("sa.AVM105F120", "vanne3V", "Sauter", "AVM105F120 — servomoteur de vanne 230 V, 250 N", source: sauterAVM),
            new("sa.AVM105SF132", "vanne3V", "Sauter", "AVM105SF132 — servomoteur de vanne 24 V, 250 N, 0-10 V", cable: "3 × 0,75 mm²", bornes: "analog", fonction: v010, source: sauterAVM),
            new("sa.AVM115SF132", "vanne3V", "Sauter", "AVM115SF132 — servomoteur de vanne 24 V, 500 N, 0-10 V", cable: "3 × 0,75 mm²", bornes: "analog", fonction: v010, source: sauterAVM),
            // Distech Controls : séries de sondes 10 kΩ (la référence exacte dépend de la longueur)
            new("di.TS-I", "sonde", "Distech Controls", "Série TS-I — sonde à immersion 10 kΩ NTC type 2, avec doigt de gant",
                source: "https://www.cochranesupply.com/media/assets/product/documents/Distech/TS-I Sensor Series_DS_11_EN.pdf"),
            new("di.TS-D", "sonde", "Distech Controls", "Série TS-D — sonde de gaine ou d'immersion, câble 3 m",
                source: "https://docs-be.distech-controls.com/bundle/TS-D-Sensor-Series_DS/raw/resource/enus/TS-D%20Sensor%20Series_DS.pdf"),
            // De Dietrich : sondes des régulations de chaudière (colis)
            new("dd.FM46", "sondeExt", "De Dietrich", "FM46 — sonde extérieure (colis)", source: ddRichardson),
            new("dd.AD212", "sonde", "De Dietrich", "AD212 — sonde d'eau chaude sanitaire pour préparateur (colis)", source: "https://manualslib.fr/manual/72452/De-Dietrich-Ad212.html?page=4"),
            new("dd.AD199", "sonde", "De Dietrich", "AD199 — sonde système 5 m, ballon tampon ou départ cascade (colis)", source: ddRichardson),
            // Grundfos : circulateurs monophasés 230 V
            new("gr.99411175", "pompe", "Grundfos", "99411175 — ALPHA2 25-60 180",
                source: "https://www.grundfos.com/content/dam/local/fr-fr/activity-assets/local-campaign/documents/DBS-HVAC-ALPHA2-Replacement-List-2021-GFD.pdf"),
            new("gr.99411424", "pompe", "Grundfos", "99411424 — ALPHA2 25-60 N 180", source: "https://res.cloudinary.com/sonepar-fr/raw/upload/s--OVI5umiA--/v1/documents/6879/99411424_Fiche.pdf"),
            new("gr.97924245", "pompe", "Grundfos", "97924245 — MAGNA3 25-60 180", source: "https://product-selection.grundfos.com/"),
            // Wilo : circulateurs monophasés 230 V
            new("wi.4215515", "pompe", "Wilo", "4215515 — Yonos PICO 25/1-6, entraxe 180 mm", source: wiloDoc),
            new("wi.4215516", "pompe", "Wilo", "4215516 — Yonos PICO 25/1-6-130, entraxe 130 mm", source: wiloGuide),
            new("wi.4244395", "pompe", "Wilo", "4244395 — Stratos PICO 25/0,5-6, entraxe 180 mm", source: wiloDoc),
            new("wi.4244396", "pompe", "Wilo", "4244396 — Stratos PICO 25/0,5-6-130, entraxe 130 mm", source: "https://pumpsalesdirect.co.uk/pub/media/data_sheets/4244396.pdf"),
            new("wi.2164573", "pompe", "Wilo", "2164573 — Stratos MAXO 30/0,5-6 PN10", source: wiloGuide),
        ];
    }

    /// Sélection de références du distributeur Thermador utiles en chaufferie, avec la page où chacune a été relevée.
    /// Seules figurent les références dont la tension et le type de commande sont écrits sur le site.
    static List<CablageReference> Thermador()
    {
        const string T = "Thermador", U = "https://www.thermador.fr/fr/";
        const string v24 = "Servomoteur 3 points alimenté en 24 V (2 sorties relais, par un transformateur 24 V)";
        const string v010 = "Position de la vanne par signal 0-10 V (sortie analogique), moteur alimenté en 24 V";
        return
        [
            // Servomoteurs et moteurs de vannes mélangeuses
            new("th.SME130", "vanne3V", T, "SME130 — servomoteur 230 V, 3 points", source: U + "sme130-servomoteur-electrique-230-v.html"),
            new("th.MVDB2303P", "vanne3V", T, "MVDB2303P — moteur 230 V, 3 points, pour vanne de régulation", source: U + "moteur-230-v-a-3-points-pour-vanne-de-regulation.html"),
            new("th.SM24S", "vanne3V", T, "SM24S — servomoteur 24 V, 3 points", cable: "3 × 0,75 mm²", bornes: "relais2tbt", fonction: v24, source: U + "servomoteur-24v-pour-vanne-motorisee-3-points.html"),
            new("th.SM24010S", "vanne3V", T, "SM24010S — servomoteur 24 V, 5 Nm, 0-10 V", cable: "3 × 0,75 mm²", bornes: "analog", fonction: v010,
                source: U + "servomoteur-24v-5nm-ouverture-90degres-en-120-s-pour-vanne-melangeuse.html"),
            new("th.MVDB24PROP", "vanne3V", T, "MVDB24PROP — moteur 24 V proportionnel 0-10 V", cable: "3 × 0,75 mm²", bornes: "analog", fonction: v010, source: U + "moteur-24-v-proportionnel-0-10v.html"),
            // Circulateurs électroniques EVOSTA 3, monophasés 230 V
            new("th.EVA34013026A", "pompe", T, "EVA34013026A — EVOSTA 3 40/130, 1\"", source: U + "evosta-3-circulateurs-electroniques-a-raccords-union-domestique.html"),
            new("th.EVA36013026A", "pompe", T, "EVA36013026A — EVOSTA 3 60/130, 1\"", source: U + "evosta-3-circulateurs-electroniques-a-raccords-union-domestique.html"),
            new("th.EVA360180A", "pompe", T, "EVA360180A — EVOSTA 3 60/180, 1\"1/2", source: U + "evosta-3-circulateurs-electroniques-a-raccords-union-domestique.html"),
            new("th.EVA38013026A", "pompe", T, "EVA38013026A — EVOSTA 3 80/130, 1\"", source: U + "evosta-3-circulateurs-electroniques-a-raccords-union-domestique.html"),
            // Aquastats et contrôleurs de débit
            new("th.AARM", "aquastat", T, "AARM — aquastat d'applique à réarmement manuel", source: U + "aquastat-d-applique-a-ressort-avec-rearmement-manuel-aquanorm.html"),
            new("th.AAR", "aquastat", T, "AAR — aquastat de contrôle, réglage externe", source: U + "aquastat-de-controle-avec-reglage-externe.html"),
            new("th.TH542286", "aquastat", T, "TH542286 — aquastat de sécurité", source: U + "aquastat-de-securite.html"),
            new("th.FLUS", "flowSwitch", T, "FLUS — flussostat chauffage et eau chaude sanitaire", source: U + "flussostat-pour-chauffage-et-eau-chaude-sanitaire.html"),
            new("th.FLUSD", "flowSwitch", T, "FLUSD — flussostat chauffage seul", source: U + "flussostat-modele-chauffage-seul.html"),
            // Thermostats d'ambiance mécaniques
            new("th.TA2", "thermostat", T, "TA2 — thermostat simple mécanique", source: U + "thermostat-simple-mecanique.html"),
            new("th.TA2EH", "thermostat", T, "TA2EH — thermostat simple mécanique été-hiver", source: U + "thermostat-simple-mecanique-ete-hiver.html"),
            // Sondes des régulations AUTOMIX
            new("th.ZSEA30", "sondeExt", T, "ZSEA30 — sonde extérieure pour AUTOMIX 30", source: U + "sonde-exterieure-t2-pour-automix-30.html"),
            new("th.ZSDA30", "sonde", T, "ZSDA30 — sonde de départ pour AUTOMIX 30", source: U + "sonde-de-depart-t1-pour-automix-30.html"),
            new("th.ZSRA130", "sonde", T, "ZSRA130 — sonde de départ pour régulation RA130", source: U + "sonde-de-depart-pour-regulation-ra130.html"),
            new("th.ZSARA40", "sondeAmb", T, "ZSARA40 — sonde d'ambiance, premier circuit", source: U + "sonde-d-ambiance-pour-premier-circuit.html"),
            new("th.ZSA2RA40", "sondeAmb", T, "ZSA2RA40 — sonde d'ambiance, deuxième circuit", source: U + "sonde-d-ambiance-pour-deuxieme-circuit.html"),
        ];
    }

    /// Références proposées pour un type : les génériques, puis celles de l'utilisateur.
    public static List<CablageReference> referencesDe(string type, IEnumerable<CablageReference>? perso = null)
        => catalogue.Where(r => r.type == type).Concat((perso ?? []).Where(r => r.type == type)).ToList();

    /// Repère suivant pour un nouvel appareil de ce type : S1, S2, P1…
    public static string repereSuivant(CablageInstallation inst, string type)
    {
        string p = Cablage.type(type).prefixe;
        for (int n = 1; ; n++) if (!inst.appareils.Any(a => a.repere == p + n)) return p + n;
    }

    // MARK: Depuis un schéma P&ID

    static string? TypeDe(SchemaItem it)
    {
        var k = it.kind;
        if (k == SymbolKind.sonde) return Assistant.norm(it.label).Contains("ext") ? "sondeExt" : "sonde";
        if (k == SymbolKind.sondePression) return "sondePression";
        if (k == SymbolKind.flowSwitch) return "flowSwitch";
        if (k == SymbolKind.pressostat) return "pressostat";
        if (k == SymbolKind.debitmetre) return "debitmetre";
        if (k == SymbolKind.compteurCalo || k == SymbolKind.compteurEau) return "compteur";
        if (k == SymbolKind.aquastat) return "aquastat";
        if (k == SymbolKind.pompe) return "pompe";
        if (k == SymbolKind.vanne3V) return "vanne3V";
        if (k == SymbolKind.vanne2VMot) return "vanne2V";
        if (k == SymbolKind.electrovanne) return "electrovanne";
        if (k == SymbolKind.chaudiere) return "chaudiere";
        if (k == SymbolKind.pac) return "pac";
        if (k == SymbolKind.groupeFroid) return "groupeFroid";
        if (k == SymbolKind.compresseur) return "compresseur";
        return null;
    }

    /// Liste des appareils à câbler d'un schéma P&ID. Le régulateur de chacun est celui auquel une liaison de
    /// régulation le relie sur le schéma, sinon le premier.
    public static CablageInstallation depuisSchema(Schema s)
    {
        var inst = new CablageInstallation { name = s.name };
        var regs = s.items.Where(i => i.kind == SymbolKind.regulateur).ToDictionary(i => i.id, i => i.label.Length > 0 ? i.label : "Régulation");
        string defaut = regs.Count > 0 ? regs.Values.First() : "Régulation";
        foreach (var it in s.items)
        {
            if (TypeDe(it) is not { } ty) continue;
            string reg = defaut;
            foreach (var p in s.pipes.Where(p => p.role == PipeRole.signal && (p.from == it.id || p.to == it.id)))
                if (regs.TryGetValue(p.from == it.id ? p.to : p.from, out var relie)) { reg = relie; break; }
            inst.appareils.Add(new CablageAppareil { type = ty, repere = it.label.Length > 0 ? it.label : it.kind.prefixe, regulateur = reg, itemId = it.id });
        }
        return inst;
    }

    public static CablageResultats compute(Schema s) => compute(depuisSchema(s));

    // MARK: Depuis la lecture d'un plan par une IA

    /// Indices donnés à l'IA pour reconnaître chaque type sur un schéma hydraulique.
    static readonly Dictionary<string, string> indices = new()
    {
        ["sonde"] = "sonde de température sur une tuyauterie ou un ballon (repère S, T, TT, sonde départ, sonde ECS)",
        ["sondeExt"] = "sonde de température extérieure (repère S ext, SE, façade)",
        ["sondeAmb"] = "sonde de température d'ambiance dans une pièce",
        ["sondePression"] = "sonde ou transmetteur de pression (repère PT, SP)",
        ["thermostat"] = "thermostat d'ambiance",
        ["flowSwitch"] = "contrôleur de débit, flussostat (repère FS)",
        ["pressostat"] = "pressostat (repère PS, HP, BP)",
        ["manqueEau"] = "sécurité manque d'eau",
        ["debitmetre"] = "débitmètre",
        ["compteur"] = "compteur d'énergie ou compteur d'eau",
        ["aquastat"] = "aquastat, thermostat de sécurité sur une tuyauterie (repère AQ, TS)",
        ["pompe"] = "circulateur ou pompe : cercle avec un triangle (repère P)",
        ["vanne3V"] = "vanne 3 voies motorisée, vanne mélangeuse avec moteur (repère V3V)",
        ["vanne2V"] = "vanne 2 voies motorisée (repère V2V)",
        ["electrovanne"] = "électrovanne (repère EV)",
        ["chaudiere"] = "chaudière (repère CH)",
        ["pac"] = "pompe à chaleur (repère PAC)",
        ["groupeFroid"] = "groupe froid, refroidisseur d'eau",
        ["compresseur"] = "compresseur frigorifique",
        ["appoint"] = "résistance électrique d'appoint, thermoplongeur",
        ["alarme"] = "voyant ou report de défaut",
    };

    /// Consigne donnée à l'IA qui lit un schéma hydraulique : elle rend la liste des appareils à câbler, en JSON.
    public static string consigneLecture
    {
        get
        {
            var b = new System.Text.StringBuilder();
            b.AppendLine("Tu es électricien en génie climatique. On te montre un schéma hydraulique de chaufferie.");
            b.AppendLine("Relève uniquement les appareils qui reçoivent un câble électrique, et compte-les un par un en parcourant le schéma de gauche à droite.");
            b.AppendLine("Ne compte pas les vannes manuelles, clapets, filtres, purgeurs, soupapes, vases d'expansion, radiateurs, planchers chauffants, ballons ni manomètres.");
            b.AppendLine("N'invente rien : si tu ne vois pas un appareil, ne le mets pas. Types autorisés (utilise exactement l'identifiant) :");
            foreach (var t in types) b.AppendLine($"- {t.id} : {indices.GetValueOrDefault(t.id, t.nom)}");
            b.AppendLine("Réponds uniquement par un objet JSON de cette forme, sans texte autour :");
            b.AppendLine("{\"appareils\":[{\"type\":\"pompe\",\"repere\":\"P1\"},{\"type\":\"sonde\",\"repere\":\"S1\"}],\"a_verifier\":[\"ce que tu vois mal ou qui ne rentre dans aucun type\"]}");
            b.Append("Une ligne par appareil : 3 circulateurs donnent 3 lignes. Reprends le repère écrit sur le schéma s'il y en a un, sinon laisse \"repere\" vide.");
            return b.ToString();
        }
    }

    /// Schéma JSON de la réponse attendue, pour les IA qui savent s'y contraindre.
    public static JsonObject schemaLecture() => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["appareils"] = new JsonObject
            {
                ["type"] = "array",
                ["items"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject
                    {
                        ["type"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray(types.Select(t => (JsonNode)JsonValue.Create(t.id)!).ToArray()) },
                        ["repere"] = new JsonObject { ["type"] = "string" },
                    },
                    ["required"] = new JsonArray("type", "repere"),
                },
            },
            ["a_verifier"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" } },
        },
        ["required"] = new JsonArray("appareils", "a_verifier"),
    };

    /// Mots qui désignent un type quand l'IA n'a pas repris l'identifiant exact.
    static readonly (string mot, string type)[] synonymes =
    [
        ("sonde ext", "sondeExt"), ("exterieur", "sondeExt"), ("ambiance", "sondeAmb"), ("sonde de pression", "sondePression"), ("transmetteur de pression", "sondePression"),
        ("thermostat de securite", "aquastat"), ("aquastat", "aquastat"), ("thermostat", "thermostat"), ("flussostat", "flowSwitch"), ("controleur de debit", "flowSwitch"),
        ("pressostat", "pressostat"), ("manque d eau", "manqueEau"), ("debitmetre", "debitmetre"), ("compteur", "compteur"),
        ("pompe a chaleur", "pac"), ("pac", "pac"), ("circulateur", "pompe"), ("pompe", "pompe"), ("3 voies", "vanne3V"), ("v3v", "vanne3V"), ("melangeuse", "vanne3V"),
        ("2 voies", "vanne2V"), ("v2v", "vanne2V"), ("electrovanne", "electrovanne"), ("chaudiere", "chaudiere"), ("groupe froid", "groupeFroid"),
        ("compresseur", "compresseur"), ("appoint", "appoint"), ("resistance", "appoint"), ("alarme", "alarme"), ("defaut", "alarme"), ("sonde", "sonde"),
    ];

    static string? TypeLu(string texte)
    {
        string t = texte.Trim();
        var exact = types.FirstOrDefault(x => string.Equals(x.id, t, StringComparison.OrdinalIgnoreCase));
        if (exact != null) return exact.id;
        string n = Assistant.norm(t);
        foreach (var (mot, type) in synonymes) if (n.Contains(mot)) return type;
        return null;
    }

    /// Transforme la réponse de l'IA en liste d'appareils. Lecture tolérante : texte autour du JSON, types écrits en clair,
    /// quantités. Ce qui n'est pas reconnu va dans « à vérifier » : rien n'est inventé.
    public static (CablageInstallation installation, List<string> aVerifier) depuisLecture(string reponse, string nom = "Chaufferie lue sur le schéma")
    {
        var inst = new CablageInstallation { name = nom };
        var verifier = new List<string>();
        string texte = System.Text.RegularExpressions.Regex.Replace(reponse ?? "", @"<think>.*?</think>", "", System.Text.RegularExpressions.RegexOptions.Singleline);
        JsonObject? o = null;
        int debut = texte.IndexOf('{'), fin = texte.LastIndexOf('}');
        if (debut >= 0 && fin > debut)
            try { o = JsonNode.Parse(texte[debut..(fin + 1)]) as JsonObject; } catch (Exception) { }

        void Ajouter(string type, string repere, int quantite)
        {
            for (int k = 0; k < Math.Clamp(quantite, 1, 40) && inst.appareils.Count < 120; k++)
            {
                string r = repere.Trim();
                if (r.Length == 0 || r.Length > 24 || quantite > 1 || inst.appareils.Any(a => a.repere == r)) r = repereSuivant(inst, type);
                inst.appareils.Add(new CablageAppareil { type = type, repere = r });
            }
        }

        if (o != null)
        {
            foreach (var n in o["appareils"] as JsonArray ?? [])
            {
                if (n is not JsonObject a) continue;
                string brut = T(a["type"], ""), repere = T(a["repere"], "");
                int q = a["quantite"] is JsonValue v && v.TryGetValue<double>(out var d) ? (int)d : 1;
                if (TypeLu(brut) is { } ty) Ajouter(ty, repere, q);
                else if (brut.Trim().Length > 0) verifier.Add($"{brut.Trim()} {repere}".Trim());
            }
            foreach (var n in o["a_verifier"] as JsonArray ?? [])
                if (T(n, "").Trim() is { Length: > 0 } s) verifier.Add(s);
        }
        else
        {
            // Pas de JSON : une ligne par appareil, « 3 circulateurs », « pompe : P1 »…
            foreach (var ligne in texte.Split('\n').Select(l => l.Trim().TrimStart('-', '*', '•', ' ')).Where(l => l.Length > 0))
            {
                var m = System.Text.RegularExpressions.Regex.Match(ligne, @"^(\d+)\s*[x×]?\s*(.+)$");
                string corps = m.Success ? m.Groups[2].Value : ligne;
                if (TypeLu(corps) is { } ty) Ajouter(ty, "", m.Success ? int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : 1);
                else verifier.Add(ligne);
            }
        }
        return (inst, verifier.Distinct().ToList());
    }

    /// Compare une lecture à la liste attendue, type par type : appareils trouvés, manqués, en trop.
    public static (int trouves, int manques, int enTrop) comparer(CablageInstallation attendu, CablageInstallation lu)
    {
        int trouves = 0, manques = 0, enTrop = 0;
        foreach (var t in types)
        {
            int a = attendu.appareils.Count(x => x.type == t.id), l = lu.appareils.Count(x => x.type == t.id);
            trouves += Math.Min(a, l); manques += Math.Max(0, a - l); enTrop += Math.Max(0, l - a);
        }
        return (trouves, manques, enTrop);
    }

    // MARK: Calcul

    /// `perso` : références ajoutées par l'utilisateur au catalogue chaufferie.
    public static CablageResultats compute(CablageInstallation inst, IEnumerable<CablageReference>? perso = null)
    {
        var r = new CablageResultats();
        var persos = (perso ?? []).ToList();
        var modes = new Dictionary<CablageLiaison, string>();
        foreach (var a in inst.appareils)
        {
            var ty = type(a.type);
            var refs = referencesDe(ty.id, persos);
            var rf = refs.FirstOrDefault(x => x.id == a.reference) ?? refs.FirstOrDefault();
            string nomReg = a.regulateur.Trim().Length > 0 ? a.regulateur.Trim() : "Régulation";
            var rg = r.regulateurs.FirstOrDefault(x => x.label == nomReg);
            if (rg == null) r.regulateurs.Add(rg = new CablageRegulateur { label = nomReg });
            string mode = rf != null && rf.bornes.Length > 0 ? rf.bornes : ty.bornes;
            var l = new CablageLiaison
            {
                itemId = a.itemId, appareil = a.repere.Length > 0 ? a.repere : ty.prefixe, nom = ty.nom, reference = rf?.libelle ?? "", source = rf?.source ?? "",
                fonction = rf != null && rf.fonction.Length > 0 ? rf.fonction : ty.fonction, cable = rf != null && rf.cable.Length > 0 ? rf.cable : ty.cable,
                rang = ty.rang,
            };
            l.puissance = mode is "relais" or "relais2" or "serie" or "relais+analog" || l.cable.Contains('G');   // « 3G… » : câble avec terre, donc 230 V
            modes[l] = mode;
            rg.liaisons.Add(l);
        }

        // Repères des câbles et des bornes. Les noms de bornes sont génériques : la notice du régulateur donne les vrais.
        int w = 1;
        foreach (var rg in r.regulateurs)
        {
            rg.liaisons = rg.liaisons.OrderBy(l => l.rang).ToList();
            foreach (var l in rg.liaisons)
            {
                l.repere = "W" + w++;
                switch (modes[l])
                {
                    case "sonde": l.bornes = $"B{++rg.entreesSonde} · M"; break;
                    case "contact": l.bornes = $"D{++rg.entreesContact} · M"; break;
                    case "serie": l.bornes = "série circulateur"; break;
                    case "relais2": l.bornes = $"Q{rg.sortiesRelais + 1} · Q{rg.sortiesRelais + 2} · N · PE"; rg.sortiesRelais += 2; break;
                    case "relais2tbt": l.bornes = $"Q{rg.sortiesRelais + 1} · Q{rg.sortiesRelais + 2} · 24 V"; rg.sortiesRelais += 2; break;
                    case "relais": l.bornes = $"Q{++rg.sortiesRelais} · N · PE"; break;
                    case "relais+analog": l.bornes = $"Q{++rg.sortiesRelais} · N · PE + Y{++rg.sortiesAnalogiques} · M"; break;
                    case "analog": l.bornes = $"Y{++rg.sortiesAnalogiques} · M · 24 V"; break;
                    case "bus": l.bornes = "bus"; break;
                    default: l.bornes = $"Q{++rg.sortiesRelais} (contact sec)"; break;
                }
            }
        }

        // Alimentations depuis le tableau : mêmes valeurs usuelles que pour le schéma unifilaire (Elec.types).
        var regul = Elec.type("regulation");
        foreach (var rg in r.regulateurs)
            r.alimentations.Add(new($"{rg.label} (régulateur)", $"3G{Fmt.n(regul.section)} mm²", $"Disjoncteur {Fmt.n(regul.calibre, 0)} A", "Alimente aussi les circulateurs et les vannes par ses sorties relais"));
        foreach (var a in inst.appareils)
        {
            var ty = type(a.type);
            if (ty.alim.Length == 0) continue;
            var t = Elec.type(ty.alim);
            r.alimentations.Add(new(a.repere.Length > 0 ? a.repere : ty.nom, $"3G{Fmt.n(t.section)} mm²", $"Disjoncteur {Fmt.n(t.calibre, 0)} A",
                                    ty.alim == "chaudiere" ? "Circuit spécialisé" : "À vérifier sur la plaque signalétique (intensité maximale)"));
        }
        return r;
    }

    public const string summary = "Câblage électrique de la chaufferie : liaisons du régulateur vers les sondes, circulateurs, vannes motorisées et générateurs, avec les références du catalogue chaufferie.";
    public static readonly List<string> references =
    [
        "NF C 15-100 (installations électriques à basse tension)",
        "Notices du régulateur, du générateur et des servomoteurs : elles priment sur ce schéma",
    ];
    public static readonly List<string> limits =
    [
        "Schéma de principe : à faire valider par un électricien qualifié avant tout travail",
        "Repères de bornes génériques (B sonde, D contact, Q relais, Y signal, M commun) : reprendre ceux de la notice du régulateur",
        "Sections usuelles pour des longueurs courantes en chaufferie ; pas de calcul de chute de tension ici",
        "Sorties relais : vérifier le courant admissible ; au-delà, commander le circulateur par un contacteur",
        "Références génériques : elles décrivent une technologie, pas un produit. Vérifier le câblage sur la notice du matériel réellement posé",
    ];

    public static CalcResult note(Schema s) => note(depuisSchema(s));

    public static CalcResult note(CablageInstallation inst, IEnumerable<CablageReference>? perso = null)
    {
        var x = compute(inst, perso);
        if (!x.liaisons.Any()) return CalcResult.failure("Ajoute au moins un appareil à câbler : une sonde, un circulateur, une vanne motorisée, un générateur…");
        var r = new CalcResult();
        r.keyResults =
        [
            new KeyResult("Liaisons à câbler", Fmt.n(x.liaisons.Count(), 0), $"sur {Fmt.n(x.regulateurs.Count, 0)} régulateur(s)", highlight: true),
            new KeyResult("Entrées sonde", Fmt.n(x.regulateurs.Sum(g => g.entreesSonde), 0)),
            new KeyResult("Entrées tout ou rien", Fmt.n(x.regulateurs.Sum(g => g.entreesContact), 0)),
            new KeyResult("Sorties relais", Fmt.n(x.regulateurs.Sum(g => g.sortiesRelais), 0)),
        ];
        if (x.regulateurs.Any(g => g.sortiesAnalogiques > 0)) r.keyResults.Add(new KeyResult("Sorties analogiques", Fmt.n(x.regulateurs.Sum(g => g.sortiesAnalogiques), 0)));
        foreach (var g in x.regulateurs)
            r.tables.Add(new ResultTable($"Liaisons — {g.label} ({g.entreesSonde} entrée(s) sonde, {g.entreesContact} entrée(s) tout ou rien, {g.sortiesRelais} sortie(s) relais"
                    + (g.sortiesAnalogiques > 0 ? $", {g.sortiesAnalogiques} sortie(s) analogique(s))" : ")"),
                ["Câble", "Appareil", "Type", "Référence", "Fonction", "Câble conseillé", "Bornes", "Tension"],
                g.liaisons.Select(l => new List<string> { l.repere, l.appareil, l.nom, l.reference, l.fonction, l.cable, l.bornes, l.puissance ? "230 V" : "Très basse tension" }).ToList()));
        r.tables.Add(new ResultTable("Alimentations à prévoir au tableau électrique", ["Appareil", "Câble", "Protection", "Remarque"],
            x.alimentations.Select(a => new List<string> { a.appareil, a.cable, a.protection, a.remarque }).ToList()));
        // Nomenclature : combien de chaque référence
        r.tables.Add(new ResultTable("Nomenclature du matériel", ["Quantité", "Type", "Référence", "Repères"],
            x.liaisons.GroupBy(l => (l.nom, l.reference)).Select(g => new List<string> { Fmt.n(g.Count(), 0), g.Key.nom, g.Key.reference, string.Join(", ", g.Select(l => l.appareil)) }).ToList()));
        r.notes =
        [
            "Séparer les câbles de sonde (très basse tension) des câbles 230 V : goulottes ou conduits distincts.",
            "Le choix du régulateur se fait sur le nombre d'entrées et de sorties ci-dessus, avec une réserve.",
        ];
        if (x.liaisons.Any(l => l.source.Length > 0)) r.notes.Add(releveMarques);
        if (x.liaisons.Any(l => l.nom == "Aquastat")) r.notes.Add("Aquastat de plancher chauffant : il coupe directement le circulateur du plancher, sans passer par le régulateur.");
        return r;
    }

    // MARK: Lien avec le tableau électrique

    /// Texte du tableau électrique de cette chaufferie, à donner à Elec.generer (schéma unifilaire).
    public static string texteTableau(Schema s) => texteTableau(depuisSchema(s));

    public static string texteTableau(CablageInstallation inst)
    {
        var mots = new List<string> { "Tableau mono 9 kVA" };
        foreach (var a in inst.appareils)
        {
            if (a.type == "chaudiere") mots.Add("chaudière");
            else if (a.type is "pac" or "groupeFroid" or "compresseur") mots.Add("pompe à chaleur");
            else if (a.type == "appoint") mots.Add("chauffe-eau");
        }
        int pompes = inst.appareils.Count(a => a.type == "pompe");
        if (pompes > 0) mots.Add($"{pompes} circulateur{(pompes > 1 ? "s" : "")}");
        int regulateurs = Math.Max(1, inst.appareils.Select(a => a.regulateur.Trim()).Distinct().Count());
        mots.Add(regulateurs > 1 ? $"{regulateurs} régulations" : "régulation");
        return string.Join(", ", mots);
    }

    // MARK: JSON

    public static JsonObject toJson(CablageInstallation inst) => new()
    {
        ["name"] = inst.name,
        ["appareils"] = new JsonArray(inst.appareils.Select(a => (JsonNode)new JsonObject
            { ["type"] = a.type, ["repere"] = a.repere, ["reference"] = a.reference, ["regulateur"] = a.regulateur, ["item"] = a.itemId }).ToArray()),
    };

    static string T(JsonNode? n, string d) => n is JsonValue v && v.TryGetValue<string>(out var x) ? x : d;

    public static CablageInstallation fromJson(JsonObject o)
    {
        var inst = new CablageInstallation { name = T(o["name"], "Chaufferie") };
        foreach (var n in o["appareils"] as JsonArray ?? [])
            if (n is JsonObject a)
                inst.appareils.Add(new CablageAppareil { type = type(T(a["type"], "sonde")).id, repere = T(a["repere"], ""), reference = T(a["reference"], ""),
                                                         regulateur = T(a["regulateur"], "Régulation"), itemId = T(a["item"], "") });
        return inst;
    }

    public static JsonNode referenceJson(CablageReference r) => new JsonObject
        { ["id"] = r.id, ["type"] = r.type, ["marque"] = r.marque, ["reference"] = r.reference, ["cable"] = r.cable, ["bornes"] = r.bornes, ["fonction"] = r.fonction, ["source"] = r.source, ["designation"] = r.designation };

    public static List<CablageReference> referencesFromJson(JsonNode? n)
        => (n as JsonArray ?? []).OfType<JsonObject>().Select(r => new CablageReference(T(r["id"], Guid.NewGuid().ToString()), type(T(r["type"], "sonde")).id,
            T(r["marque"], ""), T(r["reference"], ""), T(r["cable"], ""), T(r["bornes"], ""), T(r["fonction"], ""))).ToList();

    /// Types d'appareils et références génériques, pour remplir le tableau et le catalogue d'une interface.
    public static JsonObject catalogueJson() => new()
    {
        ["types"] = new JsonArray(types.Select(t => (JsonNode)new JsonObject { ["id"] = t.id, ["nom"] = t.nom, ["prefixe"] = t.prefixe, ["famille"] = t.famille,
            ["fonction"] = t.fonction, ["cable"] = t.cable, ["puissance"] = t.puissance }).ToArray()),
        ["references"] = new JsonArray(catalogue.Select(referenceJson).ToArray()),
    };

    public static JsonObject resultsJson(CablageResultats r) => new()
    {
        ["regulateurs"] = new JsonArray(r.regulateurs.Select(g => (JsonNode)new JsonObject
        {
            ["label"] = g.label, ["entreesSonde"] = g.entreesSonde, ["entreesContact"] = g.entreesContact, ["sortiesRelais"] = g.sortiesRelais, ["sortiesAnalogiques"] = g.sortiesAnalogiques,
            ["liaisons"] = new JsonArray(g.liaisons.Select(l => (JsonNode)new JsonObject
            {
                ["repere"] = l.repere, ["item"] = l.itemId, ["appareil"] = l.appareil, ["nom"] = l.nom, ["reference"] = l.reference, ["fonction"] = l.fonction, ["cable"] = l.cable,
                ["bornes"] = l.bornes, ["puissance"] = l.puissance, ["rang"] = l.rang,
            }).ToArray()),
        }).ToArray()),
        ["alimentations"] = new JsonArray(r.alimentations.Select(a => (JsonNode)new JsonObject
            { ["appareil"] = a.appareil, ["cable"] = a.cable, ["protection"] = a.protection, ["remarque"] = a.remarque }).ToArray()),
    };
}
