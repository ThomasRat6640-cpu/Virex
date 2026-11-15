// Câblage électrique d'une chaufferie, déduit d'un schéma P&ID : chaque sonde, circulateur, vanne motorisée et
// générateur du schéma hydraulique reçoit sa liaison vers le régulateur (fonction, câble, bornes).
// Les interfaces ne font que dessiner.
using System.Text.Json.Nodes;

namespace CalculLibre.Core;

/// Une liaison entre un régulateur et un appareil du schéma.
public sealed class CablageLiaison
{
    public string repere = "", itemId = "", appareil = "", nom = "", fonction = "", cable = "", bornes = "";
    /// Vrai : liaison en 230 V. Faux : très basse tension (sonde, contact, bus).
    public bool puissance;
    /// Ordre d'affichage : 0 sondes, 1 contacts, 2 sorties 230 V, 3 générateur.
    public int rang;
}

public sealed class CablageRegulateur
{
    public string label = "Régulation";
    /// Identifiant du régulateur dans le schéma ; vide s'il n'est pas dessiné.
    public string itemId = "";
    public List<CablageLiaison> liaisons = [];
    public int entreesSonde, entreesContact, sortiesRelais;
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
    /// Ce qu'on sait câbler : nom court, fonction, câble, 230 V ou non, rang d'affichage.
    static (string nom, string fonction, string cable, bool puissance, int rang)? Regle(SymbolKind k)
    {
        if (k == SymbolKind.sonde) return ("Sonde", "Mesure de température (entrée sonde)", "2 × 0,75 mm²", false, 0);
        if (k == SymbolKind.sondePression) return ("Sonde de pression", "Mesure de pression (entrée 4-20 mA ou 0-10 V)", "2 × 0,75 mm² blindé", false, 0);
        if (k == SymbolKind.flowSwitch) return ("Contrôleur de débit", "Contact de débit (entrée tout ou rien)", "2 × 0,75 mm²", false, 1);
        if (k == SymbolKind.pressostat) return ("Pressostat", "Contact de sécurité pression (entrée tout ou rien)", "2 × 0,75 mm²", false, 1);
        if (k == SymbolKind.debitmetre) return ("Débitmètre", "Impulsions de débit (entrée tout ou rien)", "2 × 0,75 mm²", false, 1);
        if (k == SymbolKind.compteurCalo || k == SymbolKind.compteurEau) return ("Compteur", "Impulsions de comptage (entrée tout ou rien)", "2 × 0,75 mm²", false, 1);
        if (k == SymbolKind.aquastat) return ("Aquastat", "Sécurité : coupe le circulateur, câblé en série sur son alimentation", "3G1,5 mm²", true, 2);
        if (k == SymbolKind.pompe) return ("Circulateur", "Marche / arrêt du circulateur (sortie relais 230 V)", "3G1,5 mm²", true, 2);
        if (k == SymbolKind.vanne3V) return ("Vanne 3 voies", "Servomoteur 3 points : ouverture, fermeture (2 sorties relais 230 V)", "4G1,5 mm²", true, 2);
        if (k == SymbolKind.vanne2VMot) return ("Vanne 2 voies", "Vanne motorisée tout ou rien (sortie relais 230 V)", "3G1,5 mm²", true, 2);
        if (k == SymbolKind.electrovanne) return ("Électrovanne", "Bobine d'électrovanne (sortie relais 230 V)", "3G1,5 mm²", true, 2);
        if (k == SymbolKind.chaudiere) return ("Chaudière", "Demande de chauffe (contact sec ou bus, selon la notice)", "2 × 0,75 mm²", false, 3);
        if (k == SymbolKind.pac) return ("Pompe à chaleur", "Demande de marche (contact sec ou bus, selon la notice)", "2 × 0,75 mm²", false, 3);
        if (k == SymbolKind.groupeFroid) return ("Groupe froid", "Demande de marche (contact sec ou bus, selon la notice)", "2 × 0,75 mm²", false, 3);
        if (k == SymbolKind.compresseur) return ("Compresseur", "Commande du contacteur du compresseur (sortie relais 230 V)", "3G1,5 mm²", true, 3);
        return null;
    }

    public static CablageResultats compute(Schema s)
    {
        var r = new CablageResultats();
        foreach (var it in s.items.Where(i => i.kind == SymbolKind.regulateur))
            r.regulateurs.Add(new CablageRegulateur { label = it.label.Length > 0 ? it.label : "Régulation", itemId = it.id });
        var parId = r.regulateurs.ToDictionary(x => x.itemId);

        // Régulateur de chaque appareil : celui auquel une liaison de régulation le relie sur le schéma, sinon le premier.
        CablageRegulateur Pour(SchemaItem it)
        {
            foreach (var p in s.pipes.Where(p => p.role == PipeRole.signal && (p.from == it.id || p.to == it.id)))
                if (parId.TryGetValue(p.from == it.id ? p.to : p.from, out var relie)) return relie;
            if (r.regulateurs.Count == 0) r.regulateurs.Add(new CablageRegulateur());
            return r.regulateurs[0];
        }

        foreach (var it in s.items)
        {
            if (Regle(it.kind) is not { } regle) continue;
            Pour(it).liaisons.Add(new CablageLiaison { itemId = it.id, appareil = it.label.Length > 0 ? it.label : it.kind.prefixe, nom = regle.nom, fonction = regle.fonction,
                                                       cable = regle.cable, puissance = regle.puissance, rang = regle.rang });
        }
        r.regulateurs.RemoveAll(x => x.liaisons.Count == 0);

        // Repères des câbles et des bornes. Les noms de bornes sont génériques : la notice du régulateur donne les vrais.
        int w = 1;
        foreach (var rg in r.regulateurs)
        {
            rg.liaisons = rg.liaisons.OrderBy(l => l.rang).ToList();
            int relais = 0;
            foreach (var l in rg.liaisons)
            {
                l.repere = "W" + w++;
                var kind = s.item(l.itemId)?.kind;
                if (kind == SymbolKind.aquastat) l.bornes = "série circulateur";
                else if (l.rang == 0) l.bornes = $"B{++rg.entreesSonde} · M";
                else if (l.rang == 1) l.bornes = $"D{++rg.entreesContact} · M";
                else if (kind == SymbolKind.vanne3V) { l.bornes = $"Q{relais + 1} · Q{relais + 2} · N · PE"; relais += 2; }
                else if (l.puissance) l.bornes = $"Q{++relais} · N · PE";
                else l.bornes = $"Q{++relais} (contact sec)";
            }
            rg.sortiesRelais = relais;
        }

        // Alimentations depuis le tableau : mêmes valeurs usuelles que pour le schéma unifilaire (Elec.types).
        foreach (var rg in r.regulateurs)
        {
            var t = Elec.type("regulation");
            r.alimentations.Add(new($"{rg.label} (régulateur)", $"3G{Fmt.n(t.section)} mm²", $"Disjoncteur {Fmt.n(t.calibre, 0)} A", "Alimente aussi les circulateurs et les vannes par ses sorties relais"));
        }
        foreach (var it in s.items)
        {
            string? id = it.kind == SymbolKind.chaudiere ? "chaudiere" : it.kind == SymbolKind.pac || it.kind == SymbolKind.groupeFroid || it.kind == SymbolKind.compresseur ? "pac" : null;
            if (id == null) continue;
            var t = Elec.type(id);
            r.alimentations.Add(new(it.label.Length > 0 ? it.label : it.kind.nom, $"3G{Fmt.n(t.section)} mm²", $"Disjoncteur {Fmt.n(t.calibre, 0)} A",
                                    id == "pac" ? "À vérifier sur la plaque signalétique (intensité maximale)" : "Circuit spécialisé"));
        }
        return r;
    }

    public const string summary = "Câblage électrique de la chaufferie, déduit du schéma hydraulique : liaisons du régulateur vers les sondes, circulateurs, vannes motorisées et générateur.";
    public static readonly List<string> references =
    [
        "NF C 15-100 (installations électriques à basse tension)",
        "Notices du régulateur, du générateur et des servomoteurs : elles priment sur ce schéma",
    ];
    public static readonly List<string> limits =
    [
        "Schéma de principe : à faire valider par un électricien qualifié avant tout travail",
        "Repères de bornes génériques (B sonde, D contact, Q relais, M commun) : reprendre ceux de la notice du régulateur",
        "Sections usuelles pour des longueurs courantes en chaufferie ; pas de calcul de chute de tension ici",
        "Sorties relais : vérifier le courant admissible ; au-delà, commander le circulateur par un contacteur",
        "Thermostats d'ambiance et organes non dessinés sur le schéma hydraulique : non câblés ici",
    ];

    public static CalcResult note(Schema s)
    {
        var x = compute(s);
        if (!x.liaisons.Any()) return CalcResult.failure("Ce schéma n'a ni régulation, ni circulateur, ni sonde à câbler.");
        var r = new CalcResult();
        r.keyResults =
        [
            new KeyResult("Liaisons à câbler", Fmt.n(x.liaisons.Count(), 0), $"sur {Fmt.n(x.regulateurs.Count, 0)} régulateur(s)", highlight: true),
            new KeyResult("Entrées sonde", Fmt.n(x.regulateurs.Sum(g => g.entreesSonde), 0)),
            new KeyResult("Entrées tout ou rien", Fmt.n(x.regulateurs.Sum(g => g.entreesContact), 0)),
            new KeyResult("Sorties relais", Fmt.n(x.regulateurs.Sum(g => g.sortiesRelais), 0)),
        ];
        foreach (var g in x.regulateurs)
            r.tables.Add(new ResultTable($"Liaisons — {g.label} ({g.entreesSonde} entrée(s) sonde, {g.entreesContact} entrée(s) tout ou rien, {g.sortiesRelais} sortie(s) relais)",
                ["Câble", "Appareil", "Type", "Fonction", "Câble conseillé", "Bornes", "Tension"],
                g.liaisons.Select(l => new List<string> { l.repere, l.appareil, l.nom, l.fonction, l.cable, l.bornes, l.puissance ? "230 V" : "Très basse tension" }).ToList()));
        r.tables.Add(new ResultTable("Alimentations à prévoir au tableau électrique", ["Appareil", "Câble", "Protection", "Remarque"],
            x.alimentations.Select(a => new List<string> { a.appareil, a.cable, a.protection, a.remarque }).ToList()));
        r.notes =
        [
            "Séparer les câbles de sonde (très basse tension) des câbles 230 V : goulottes ou conduits distincts.",
            "Aquastat de plancher chauffant : il coupe directement le circulateur du plancher, sans passer par le régulateur.",
            "Le choix du régulateur se fait sur le nombre d'entrées et de sorties ci-dessus, avec une réserve.",
        ];
        return r;
    }

    /// Texte du tableau électrique de cette chaufferie, à donner à Elec.generer (schéma unifilaire).
    public static string texteTableau(Schema s)
    {
        var mots = new List<string> { "Tableau mono 9 kVA" };
        foreach (var it in s.items)
        {
            if (it.kind == SymbolKind.chaudiere) mots.Add("chaudière");
            else if (it.kind == SymbolKind.pac || it.kind == SymbolKind.groupeFroid) mots.Add("pompe à chaleur");
        }
        int pompes = s.items.Count(i => i.kind == SymbolKind.pompe);
        if (pompes > 0) mots.Add($"{pompes} circulateur{(pompes > 1 ? "s" : "")}");
        int regulateurs = Math.Max(1, s.items.Count(i => i.kind == SymbolKind.regulateur));
        mots.Add(regulateurs > 1 ? $"{regulateurs} régulations" : "régulation");
        return string.Join(", ", mots);
    }

    public static JsonObject resultsJson(CablageResultats r) => new()
    {
        ["regulateurs"] = new JsonArray(r.regulateurs.Select(g => (JsonNode)new JsonObject
        {
            ["label"] = g.label, ["item"] = g.itemId, ["entreesSonde"] = g.entreesSonde, ["entreesContact"] = g.entreesContact, ["sortiesRelais"] = g.sortiesRelais,
            ["liaisons"] = new JsonArray(g.liaisons.Select(l => (JsonNode)new JsonObject
            {
                ["repere"] = l.repere, ["item"] = l.itemId, ["appareil"] = l.appareil, ["nom"] = l.nom, ["fonction"] = l.fonction, ["cable"] = l.cable,
                ["bornes"] = l.bornes, ["puissance"] = l.puissance, ["rang"] = l.rang,
            }).ToArray()),
        }).ToArray()),
        ["alimentations"] = new JsonArray(r.alimentations.Select(a => (JsonNode)new JsonObject
            { ["appareil"] = a.appareil, ["cable"] = a.cable, ["protection"] = a.protection, ["remarque"] = a.remarque }).ToArray()),
    };
}
