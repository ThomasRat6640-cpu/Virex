// Câblage électrique d'une chaufferie : une liste d'appareils (sondes, circulateurs, vannes motorisées, générateurs…),
// chacun avec sa référence du catalogue chaufferie, reliés à leur régulateur (fonction, câble, bornes).
// La liste se saisit à la main, ou se déduit d'un schéma P&ID. Les interfaces ne font que dessiner.
using System.Text.Json.Nodes;

namespace Virex.Core;

/// Un type d'appareil que l'on sait câbler.
/// `bornes` : sonde, contact, relais, relais2 (vanne 3 points), sec (contact sec), serie, analog, relais+analog, bus.
/// `rang` : ordre d'affichage (0 sondes, 1 contacts, 2 sorties, 3 générateurs). `alim` : type de circuit du tableau (Elec.types), ou "".
public sealed record CablageType(string id, string nom, string prefixe, string famille, string fonction, string cable, bool puissance, int rang, string bornes, string alim = "");

/// Une référence du catalogue chaufferie : un matériel précis pour un type d'appareil.
/// `cable`, `bornes`, `fonction` vides : ceux du type. Les références « Générique » viennent du cœur, les autres sont saisies par l'utilisateur.
/// `source` : page du fournisseur où la référence a été relevée (vide pour les génériques et celles de l'utilisateur).
/// `image` : adresse de la photo du produit, si elle est connue (sinon l'interface la cherche sur la page `source`, ou dessine un pictogramme).
/// `designation` : ce qu'est le matériel, en clair (« servomoteur 230 V, 3 points ») ; `reference` : son code chez le fabricant.
public sealed record CablageReference(string id, string type, string marque, string reference, string cable = "", string bornes = "", string fonction = "", string source = "", string designation = "", string image = "")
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
    /// Aquastat : repère du circulateur qu'il coupe (câblé en série sur son alimentation) ; vide = à préciser.
    public string serieDe = "";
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
    /// Aquastat : repère du circulateur sur le câble duquel il est posé en série ; vide sinon.
    public string serieDe = "";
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
        l.AddRange(Marques());
        return l;
    }

    /// Références de marques : un fichier JSON par marque dans core/catalogue/, embarqué dans le cœur.
    /// Ajouter du matériel = ajouter une ligne dans le fichier de la marque, sans toucher au code.
    /// Chaque ligne : id, type (Cablage.types), reference (code du fabricant), designation, source (page où elle a été relevée),
    /// et au besoin cable, bornes, fonction (quand la tension ou la commande change le câblage), image (adresse de la photo).
    static List<CablageReference> Marques()
    {
        var l = new List<CablageReference>();
        var asm = typeof(Cablage).Assembly;
        foreach (string nom in asm.GetManifestResourceNames().Where(n => n.Contains(".catalogue.") && n.EndsWith(".json")).OrderBy(n => n, StringComparer.Ordinal))
        {
            using var flux = asm.GetManifestResourceStream(nom);
            if (flux == null || JsonNode.Parse(flux) is not JsonObject o) continue;
            string marque = T(o["marque"], "");
            foreach (var r in (o["references"] as JsonArray ?? []).OfType<JsonObject>())
            {
                string id = T(r["id"], ""), type = T(r["type"], "");
                if (id.Length == 0 || marque.Length == 0 || !types.Any(t => t.id == type) || l.Any(x => x.id == id)) continue;   // ligne incomplète ou en double : ignorée
                l.Add(new CablageReference(id, type, marque, T(r["reference"], ""), T(r["cable"], ""), T(r["bornes"], ""), T(r["fonction"], ""),
                                           T(r["source"], ""), T(r["designation"], ""), T(r["image"], "")));
            }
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
        if (k == SymbolKind.pompe || k == SymbolKind.pompeDouble) return "pompe";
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
        // Les blocs « Rég n » posés à côté des vannes motorisées sont des modules de la même régulation : un seul régulateur au tableau
        var regs = s.items.Where(i => i.kind == SymbolKind.regulateur).ToDictionary(i => i.id, i => i.label.StartsWith("Rég sol") ? "Régulation solaire" : i.label.Length > 0 && !i.label.StartsWith("Rég ") ? i.label : "Régulation");
        string defaut = regs.Values.Contains("Régulation") || regs.Count == 0 ? "Régulation" : regs.Values.First();
        foreach (var it in s.items)
        {
            if (TypeDe(it) is not { } ty) continue;
            string reg = defaut;
            foreach (var p in s.pipes.Where(p => p.role == PipeRole.signal && (p.from == it.id || p.to == it.id)))
                if (regs.TryGetValue(p.from == it.id ? p.to : p.from, out var relie)) { reg = relie; break; }
            inst.appareils.Add(new CablageAppareil { type = ty, repere = it.label.Length > 0 ? it.label : it.kind.prefixe, regulateur = reg, itemId = it.id });
        }
        // Aquastat : il coupe le circulateur le plus proche sur le schéma (audit C3)
        foreach (var aq in inst.appareils.Where(a => a.type == "aquastat"))
        {
            var it = s.items.First(i => i.id == aq.itemId);
            var pompe = s.items.Where(i => i.kind == SymbolKind.pompe || i.kind == SymbolKind.pompeDouble).OrderBy(i => Math.Abs(i.x - it.x) + Math.Abs(i.y - it.y)).FirstOrDefault();
            if (pompe != null) aq.serieDe = inst.appareils.First(a => a.itemId == pompe.id).repere;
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

    /// Repères qu'on trouve écrits sur un schéma hydraulique, et le type d'appareil qu'ils désignent.
    /// L'ordre compte : le premier motif qui convient l'emporte. Les repères ambigus (EV, VE, T, M…) ne sont pas reconnus.
    static readonly (string motif, string type)[] reperes =
    [
        (@"^(s|sonde|t) ?ext\b|^se ?\d*$|^sonde exterieure", "sondeExt"),
        (@"^sa ?\d*$|^sonde d ?ambiance|^s ?amb", "sondeAmb"),
        (@"^(sp|pt) ?\d+$|^sonde de pression", "sondePression"),
        (@"^s ?\d+\b|^s (ballon|depart|retour|ecs|bouclage|tampon|chaudiere|capteur|plancher|melange)|^sonde\b|^tt ?\d+$", "sonde"),
        (@"^aq ?\d*$|^aquastat|^thermostat de securite|^ts ?\d+$", "aquastat"),
        (@"^thermostat d ?ambiance", "thermostat"),   // « TA » n'est pas reconnu : c'est le repère des vannes d'équilibrage
        (@"^fs ?\d*$|^flussostat|^controleur de debit", "flowSwitch"),
        (@"^(hp|bp|ps) ?\d*$|^pressostat", "pressostat"),
        (@"^me ?\d*$|^manque d ?eau", "manqueEau"),
        (@"^v3v ?\d*\b|^vanne 3 voies|^vanne melangeuse", "vanne3V"),
        (@"^v2v ?\d*\b|^vanne 2 voies", "vanne2V"),
        (@"^pac\b|^pompe a chaleur", "pac"),
        (@"^p ?\d+$|^pp ?\d+$|^p (prim|rad|pc|ecs|sol|ch|charge|bouclage|recyclage|plancher|radiateur|chauffage|circuit)\w* ?\d*$|^circulateur|^pompe\b", "pompe"),
        (@"^ch ?\d*$|^chaudiere", "chaudiere"),
        (@"^gf ?\d*$|^groupe froid", "groupeFroid"),
        (@"^cp ?\d+$|^compresseur", "compresseur"),
        (@"^d ?\d+$|^debitmetre", "debitmetre"),
        (@"^ce ?\d+$|^cpt ?\d*$|^compteur", "compteur"),
        (@"^re ?\d+$|^appoint electrique|^resistance", "appoint"),
    ];

    /// Type d'appareil désigné par un repère écrit sur un plan (« P rad 1 », « V3V 2 », « S ext »), ou null.
    public static string? typeDuRepere(string repere)
    {
        string n = System.Text.RegularExpressions.Regex.Replace(Assistant.norm(repere), @"[.:]", " ");
        n = System.Text.RegularExpressions.Regex.Replace(n, @"\s+", " ").Trim();
        if (n.Length == 0 || n.Length > 40) return null;
        foreach (var (motif, type) in reperes)
            if (System.Text.RegularExpressions.Regex.IsMatch(n, motif)) return type;
        return null;
    }

    /// Liste des appareils à câbler d'après les textes écrits sur un plan (les repères d'un PDF, lus sans IA).
    /// Chaque repère reconnu donne un appareil ; un même repère écrit deux fois (plan et nomenclature) ne compte qu'une fois.
    /// Un texte contenant « régul » nomme un régulateur : s'il n'y en a qu'un, tous les appareils lui sont raccordés.
    public static CablageInstallation depuisReperes(IEnumerable<string> textes, string nom = "Chaufferie lue sur le plan")
    {
        var inst = new CablageInstallation { name = nom };
        var vus = new HashSet<string>();
        var regulateurs = new List<string>();
        foreach (string brut in textes)
        {
            string texte = brut.Trim();
            string cle = Assistant.norm(texte);
            if (texte.Length == 0 || !vus.Add(cle)) continue;
            if (cle.StartsWith("regul") && texte.Length <= 30) { regulateurs.Add(texte); continue; }
            if (typeDuRepere(texte) is { } type) inst.appareils.Add(new CablageAppareil { type = type, repere = texte });
        }
        // Un sigle seul (« CH », « AQ », « PAC ») est souvent la lettre dessinée dans le symbole, à côté du vrai repère
        // (« Chaudière 24 kW », « AQ1 ») : il ne compte que si aucun autre appareil de ce type n'a été trouvé.
        static bool Sigle(string repere) => System.Text.RegularExpressions.Regex.IsMatch(repere.Trim(), @"^[A-Za-z]{1,3}$");
        inst.appareils.RemoveAll(a => Sigle(a.repere) && inst.appareils.Any(b => b.type == a.type && !Sigle(b.repere)));
        if (regulateurs.Count == 1) foreach (var a in inst.appareils) a.regulateur = regulateurs[0];
        return inst;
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
                // Aquastat sans circulateur dit : s'il n'y en a qu'un, c'est lui
                serieDe = ty.id != "aquastat" ? "" : a.serieDe.Length > 0 ? a.serieDe
                        : inst.appareils.Count(x => x.type == "pompe") == 1 ? inst.appareils.First(x => x.type == "pompe").repere : "",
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

        // Alimentations depuis le tableau : aucune valeur par défaut (décision du 30/11/2026). La puissance vient de la notice ou de la plaque signalétique,
        // et une chaufferie n'est pas couverte par les règles du logement (VX-DOM-001) : chaque protection est « à calculer ».
        foreach (var rg in r.regulateurs)
            r.alimentations.Add(new($"{rg.label} (régulateur)", "à calculer", "à calculer", "Puissance de la notice du régulateur ; il alimente aussi les circulateurs et les vannes par ses sorties relais"));
        foreach (var a in inst.appareils)
        {
            var ty = type(a.type);
            if (ty.alim.Length == 0) continue;
            r.alimentations.Add(new(a.repere.Length > 0 ? a.repere : ty.nom, "à calculer", "à calculer",
                                    ty.alim == "chaudiere" ? "Puissance électrique de la notice du générateur" : "Puissance absorbée de la plaque signalétique (intensité maximale, calibre conseillé)"));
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
        // Même vérificateur que l'unifilaire et le tableau réalisé : une chaufferie est hors du domaine vérifié (logement seul)
        foreach (var c in Electrique.Verificateur.verifier(Electrique.Adaptateurs.depuis(inst))) r.notes.Add($"{c.Message} ({c.Regle})");
        if (x.liaisons.Any(l => l.source.Length > 0)) r.notes.Add(releveMarques);
        foreach (var aq in x.liaisons.Where(l => l.nom == "Aquastat"))
            r.notes.Add(aq.serieDe.Length > 0 ? $"Aquastat {aq.appareil} : câblé en série sur l'alimentation du circulateur {aq.serieDe}, il le coupe directement, sans passer par le régulateur."
                                              : $"Aquastat {aq.appareil} : circulateur coupé à préciser (câblé en série sur son alimentation).");
        return r;
    }

    // MARK: Lien avec le tableau électrique

    /// Texte du tableau électrique de cette chaufferie, à donner à Elec.generer (schéma unifilaire).
    public static string texteTableau(Schema s) => texteTableau(depuisSchema(s));

    public static string texteTableau(CablageInstallation inst)
    {
        // Pas d'abonnement ni de puissance inventés : le tableau les demandera (audit B9).
        // Un compresseur n'est compté à part que s'il n'y a pas de PAC (souvent le compresseur de la PAC elle-même).
        var mots = new List<string> { "Tableau" };
        bool pac = inst.appareils.Any(a => a.type == "pac");
        foreach (var a in inst.appareils)
        {
            if (a.type == "chaudiere") mots.Add("chaudière chaufferie");
            else if (a.type == "pac") mots.Add("pompe à chaleur");
            else if (a.type == "groupeFroid" || a.type == "compresseur" && !pac) mots.Add("compresseur");
            else if (a.type == "appoint") mots.Add("chauffe-eau électrique chaufferie");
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
            { ["type"] = a.type, ["repere"] = a.repere, ["reference"] = a.reference, ["regulateur"] = a.regulateur, ["item"] = a.itemId, ["serieDe"] = a.serieDe }).ToArray()),
    };

    static string T(JsonNode? n, string d) => n is JsonValue v && v.TryGetValue<string>(out var x) ? x : d;

    public static CablageInstallation fromJson(JsonObject o)
    {
        var inst = new CablageInstallation { name = T(o["name"], "Chaufferie") };
        foreach (var n in o["appareils"] as JsonArray ?? [])
            if (n is JsonObject a)
                inst.appareils.Add(new CablageAppareil { type = type(T(a["type"], "sonde")).id, repere = T(a["repere"], ""), reference = T(a["reference"], ""),
                                                         regulateur = T(a["regulateur"], "Régulation"), itemId = T(a["item"], ""), serieDe = T(a["serieDe"], "") });
        return inst;
    }

    public static JsonNode referenceJson(CablageReference r) => new JsonObject
        { ["id"] = r.id, ["type"] = r.type, ["marque"] = r.marque, ["reference"] = r.reference, ["cable"] = r.cable, ["bornes"] = r.bornes, ["fonction"] = r.fonction, ["source"] = r.source, ["designation"] = r.designation, ["image"] = r.image };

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
                ["bornes"] = l.bornes, ["puissance"] = l.puissance, ["rang"] = l.rang, ["serieDe"] = l.serieDe,
            }).ToArray()),
        }).ToArray()),
        ["alimentations"] = new JsonArray(r.alimentations.Select(a => (JsonNode)new JsonObject
            { ["appareil"] = a.appareil, ["cable"] = a.cable, ["protection"] = a.protection, ["remarque"] = a.remarque }).ToArray()),
    };
}
