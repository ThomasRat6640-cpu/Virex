// Mini IA de l'accueil : comprend une demande écrite en français et propose des actions.
// Fonctionne sans connexion : mots-clés, synonymes et tolérance aux fautes de frappe.
// Portage de Sources/Virex/Core/Assistant.swift. Quand les mots-clés ne suffisent pas, l'accueil demande à l'IA de Virex (core/Ia.cs).
using Virex.Core;

namespace Virex.Windows;

enum ActionIA { ouvrir, nouveauProjet, categorie, profil, schema, schemas }

sealed record Suggestion(string Titre, string Detail, string Emoji, ActionIA Action, string Arg = "");

static class MiniIA
{
    /// Exemples affichés sous la barre.
    public static readonly string[] Exemples =
    [
        "Dimensionner une chambre froide",
        "Tracer l'évolution de l'air sur le diagramme de l'air humide",
        "Créer un projet",
        "Dessine le schéma : chaudière gaz, 2 circuits radiateurs, ballon ECS",
        "Section de câble pour 32 A",
        "Vase d'expansion",
    ];

    /// Intentions reconnues : mots déclencheurs → calculateurs.
    static readonly (string[] cles, string[] ids)[] intentions =
    [
        (["chambre froide", "chambre frigo", "frigorifique", "congel", "froid positif", "froid negatif", "bilan frigo"], ["froid.chambre-detail", "froid.chambre-rapide", "vent.chambre-froide"]),
        (["air humide", "diagramme", "psychro", "carrier", "mollier", "evolution de l air", "traitement d air", "humidification", "melange d air"], ["vent.evolutions-air", "vent.air-humide", "vent.batterie-froide"]),
        (["batterie froide", "deshumidif", "adp", "bypass"], ["vent.batterie-froide"]),
        (["batterie chaude"], ["vent.batterie-chaude"]),
        (["clim", "climatisation", "rafraich"], ["vent.climatisation", "vent.batterie-froide"]),
        (["rosee", "condensation"], ["don.point-rosee", "iso.condensation-glaser"]),
        (["cable", "section", "fil electrique"], ["elec.section-cable", "elec.longueur-max", "elec.section-industrie"]),
        (["chute de tension"], ["elec.chute-tension"]),
        (["court circuit", "icc"], ["elec.icc"]),
        (["moteur"], ["elec.moteur"]),
        (["tableau electrique", "differentiel"], ["elec.tableau", "elec.selectivite-ddr"]),
        (["vase", "expansion"], ["chauf.vase-expansion"]),
        (["deperdition", "puissance chauffage", "chauffer une piece"], ["chauf.puissance-piece", "chauf.deperditions-parois"]),
        (["radiateur"], ["chauf.radiateur", "chauf.debit"]),
        (["pompe a chaleur", "pac"], ["chauf.pac"]),
        (["isolation", "isolant", "mur", "paroi", "valeur u", "resistance thermique"], ["iso.paroi-r-u", "iso.condensation-glaser", "iso.ponts-thermiques"]),
        (["acoustique", "bruit", "isolement", "reverberation", "affaiblissement"], ["acou.loi-masse", "acou.double-paroi", "acou.salle"]),
        (["photovolt", "panneau", "pv", "ombriere"], ["ecl.photovoltaique", "ab.ombriere-pv", "elec.batterie-solaire"]),
        (["vmc", "ventilation"], ["vent.vmc-logement", "vent.conduit", "vent.debit-air"]),
        (["gaine", "conduit"], ["vent.conduit"]),
        (["piscine"], ["vent.piscine"]),
        (["solaire thermique", "cesi", "capteur solaire", "chauffe eau solaire"], ["sol.cesi", "sol.simulation", "sol.circuit-primaire"]),
        (["eau chaude", "ecs", "ballon"], ["plomb.production-ecs", "plomb.bouclage-ecs"]),
        (["gaz"], ["gaz.tuyauterie", "gaz.conversion-gpl"]),
    ];

    static readonly HashSet<string> vides =
    [
        "un", "une", "le", "la", "les", "de", "des", "du", "d", "l", "sur", "pour", "en", "a", "au", "et", "je", "veux", "faire",
        "calculer", "dimensionner", "dimentionner", "tracer", "calcul",
        // Mots d'une conversation (« bonjour, qui es-tu ? ») : ils ne désignent aucun calcul, la question part à l'IA
        "bonjour", "salut", "merci", "qui", "quoi", "que", "qu", "est", "es", "tu", "toi", "vous", "il", "elle", "ce", "c", "ca",
        "comment", "pourquoi", "quel", "quelle", "quels", "quelles", "peux", "peut", "sais", "explique", "moi", "me", "mon", "ma",
    ];

    /// Mots de la phrase, sans accents ni ponctuation (« bonjour, » → « bonjour ») ; le « & » reste pour « p&id ».
    static string[] Mots(string s) => Assistant.norm(s).Split([' ', ',', ';', ':', '.', '!', '?', '(', ')', '"', '«', '»', ' ', ' '], StringSplitOptions.RemoveEmptyEntries);

    /// Distance d'édition bornée (tolérance aux fautes de frappe).
    static bool Proche(string a, string b)
    {
        if (a == b) return true;
        if (a.Length < 4 || b.Length < 4 || Math.Abs(a.Length - b.Length) > 2) return false;
        var prev = Enumerable.Range(0, b.Length + 1).ToArray();
        for (int i = 1; i <= a.Length; i++)
        {
            var cur = new int[b.Length + 1];
            cur[0] = i;
            for (int j = 1; j <= b.Length; j++)
                cur[j] = Math.Min(Math.Min(prev[j] + 1, cur[j - 1] + 1), prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            prev = cur;
        }
        return prev[b.Length] <= (a.Length >= 7 ? 2 : 1);
    }

    /// La phrase contient-elle la clé (mot à mot, avec tolérance) ?
    static bool Contient(string[] q, string cle)
    {
        var k = Mots(cle);
        if (k.Length == 0 || q.Length < k.Length) return false;
        for (int debut = 0; debut <= q.Length - k.Length; debut++)
        {
            bool ok = true;
            for (int j = 0; j < k.Length && ok; j++) ok = q[debut + j].StartsWith(k[j]) || Proche(q[debut + j], k[j]);
            if (ok) return true;
        }
        return false;
    }

    static Suggestion De(Calculator c) => new(c.title, c.summary, Ui.Emoji(c.category), ActionIA.ouvrir, c.id);

    /// Une question pour l'IA (« à quoi sert… ? », « comment ça marche… ? », « bonjour ») plutôt qu'une demande d'action
    /// (calculer, dimensionner, dessiner, créer un projet).
    public static bool EstQuestion(string demande)
    {
        var t = " " + string.Join(' ', Mots(demande)) + " ";
        bool action = new[] { " calcul", " dimension", " combien ", " trace", " dessine", " schema", " p&id", " pid ", " projet", " ouvr" }.Any(t.Contains);
        if (action) return false;
        bool question = demande.Contains('?') || new[] { " comment ", " pourquoi ", " explique", " c est quoi ", " qu est ce ", " a quoi sert ", " a quoi servent ",
                                                         " est ce que ", " tu peux ", " peux tu ", " qui es ", " bonjour ", " salut " }.Any(t.Contains);
        return question;
    }

    /// Ce que fait la touche Entrée à l'accueil : une question part à l'IA (null), sinon la première suggestion ; rien à proposer : l'IA aussi.
    public static Suggestion? Entree(string demande) => EstQuestion(demande) ? null : Suggestions(demande).FirstOrDefault();

    public static List<Suggestion> Suggestions(string demande)
    {
        var q = Mots(demande);
        var res = new List<Suggestion>();
        if (q.Length == 0) return res;
        void Ajouter(Suggestion s) { if (!res.Any(x => x.Action == s.Action && x.Arg == s.Arg)) res.Add(s); }

        // Schéma P&ID
        if (q.Any(m => Proche(m, "schema") || m.StartsWith("p&id") || m == "pid" || m.StartsWith("dessin") || m.StartsWith("synoptique")))
        {
            string desc = demande;
            int k = desc.IndexOf("dessine le schéma", StringComparison.OrdinalIgnoreCase);
            if (k >= 0) desc = desc.Remove(k, "dessine le schéma".Length);
            desc = desc.Trim(' ', ':');
            Ajouter(new Suggestion("Dessiner le P&ID" + (desc.Length > 3 ? " : " + desc : ""),
                                   "L'assistant dessine le schéma complet, avec sécurité et régulation, puis calcule les tronçons", "🧩",
                                   desc.Length > 3 ? ActionIA.schema : ActionIA.schemas, desc.Length > 3 ? desc : ""));
        }
        // Créer un projet
        if (q.Any(m => Proche(m, "projet") || Proche(m, "project") || m.StartsWith("affaire") || m.StartsWith("client")))
        {
            string genre = Contient(q, "particulier") || Contient(q, "maison") ? "particulier"
                : Contient(q, "commerc") || Contient(q, "magasin") ? "commercial"
                : Contient(q, "industri") || Contient(q, "usine") ? "industriel" : "";
            string nom = Project.Kinds.FirstOrDefault(x => x.id == genre).label ?? "";
            Ajouter(new Suggestion("Créer un projet" + (nom.Length > 0 ? " - " + nom.ToLowerInvariant() : ""),
                                   "Client, site, responsable : tous vos calculs d'une affaire au même endroit", "📁", ActionIA.nouveauProjet, genre));
        }
        if (Contient(q, "profil") || Contient(q, "mes infos"))
            Ajouter(new Suggestion("Modifier mon profil", "Nom, fonction, entreprise", "👤", ActionIA.profil));

        // Intentions
        foreach (var (cles, ids) in intentions)
        {
            if (!cles.Any(c => Contient(q, c))) continue;
            foreach (var id in ids) if (Catalog.calculator(id) is { } c) Ajouter(De(c));
        }
        // Domaine nommé
        foreach (var c in Cat.all)
        {
            if (res.Count >= 3) break;
            if (Contient(q, c.name.Split(' ')[0]))
                Ajouter(new Suggestion($"Voir tous les calculs : {c.name}", $"{Catalog.inCategory(c).Count} calculateurs", Ui.Emoji(c), ActionIA.categorie, c.id));
        }
        // Recherche plein texte
        var mots = q.Where(m => !vides.Contains(m) && m.Length > 1).ToList();
        if (mots.Count > 0 && !res.Any(s => s.Action == ActionIA.ouvrir))
        {
            var notes = Catalog.all.Select(c =>
            {
                var tout = Mots($"{c.title} {c.summary} {c.category.name}");
                var titre = Mots(c.title);
                // Un mot de moins de 3 lettres doit être un mot entier : sinon « tu » trouverait « tuyauterie »
                bool Va(string t, string m) => m.Length < 3 ? t == m : t.StartsWith(m) || Proche(t, m);
                int score = mots.Sum(m => titre.Any(t => Va(t, m)) ? 3 : (tout.Any(t => Va(t, m)) ? 1 : 0));
                return (score, c);
            }).Where(x => x.score > 0).OrderByDescending(x => x.score).Take(6);
            foreach (var (_, c) in notes) Ajouter(De(c));
        }
        return res.Take(7).ToList();
    }
}
