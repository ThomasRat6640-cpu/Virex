// Tableau électrique « tel que réalisé » : la liste des appareils réellement posés, rangée par rangée
// (disjoncteurs, interrupteurs différentiels, contacteurs, parafoudre…), chacun avec son repère, son circuit et sa
// référence du catalogue électrique. On en tire le schéma unifilaire, les étiquettes de repères et des vérifications.
// La liste se compose à la main, ou se pré-remplit depuis une photo du tableau (texte lu, ou IA) : le tableau reste
// la référence, la photo n'est qu'une aide. Les interfaces ne font que dessiner.
using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace CalculLibre.Core;

/// Une famille d'appareil modulaire. `poles` : choix proposés, le premier par défaut. `modules` : largeur selon les pôles.
/// `amont` : peut alimenter d'autres appareils (interrupteur différentiel, interrupteur sectionneur).
public sealed record TableauFamille(string id, string nom, string prefixe, string groupe, string[] poles, Dictionary<string, double> modules,
                                     bool calibre, bool courbe, bool differentiel, bool amont);

/// Un appareil posé dans le tableau.
public sealed class TableauAppareil
{
    public string famille = "disjoncteur";
    public string repere = "";
    /// Ce que l'appareil protège ou commande (« Prises cuisine », « Éclairage séjour »).
    public string circuit = "";
    public string poles = "";
    /// Courant assigné, en A (0 = non renseigné).
    public double calibre;
    public string courbe = "";
    /// Sensibilité du différentiel, en mA (0 = non renseigné).
    public double sensibilite;
    /// Type du différentiel : AC, A, F, B, Hpi/Si…
    public string typeDiff = "";
    /// Repère de l'appareil qui l'alimente (un interrupteur différentiel, un interrupteur sectionneur) ; vide = l'arrivée.
    public string amont = "";
    /// Identifiant de la référence choisie dans le catalogue électrique ; vide = générique.
    public string reference = "";
    /// Section du câble de départ, telle que relevée (mm²) ; vide si inconnue (elle ne se voit pas sur une photo).
    public string section = "";
    public int rangee = 1;
    public TableauAppareil copy() => (TableauAppareil)MemberwiseClone();
}

public sealed class TableauReel
{
    public string name = "Tableau électrique";
    public bool tri;
    /// Modules par rangée du coffret (13 ou 18 le plus souvent).
    public int modulesParRangee = 13;
    public List<TableauAppareil> appareils = [];
}

/// Une référence du catalogue électrique : un matériel modulaire précis d'une marque.
/// `source` : document où le code a été relevé. `modules` : largeur, 0 = celle de la famille.
public sealed record TableauReference(string id, string famille, string marque, string reference, string designation, string poles = "",
                                      double calibre = 0, string courbe = "", double sensibilite = 0, string typeDiff = "", double modules = 0, string source = "", string image = "")
{
    public string libelle => string.Join(" — ", new[] { marque, reference, designation }.Where(x => x.Length > 0));
    public string tri => Assistant.norm(designation.Length > 0 ? designation : reference);
}

/// Un départ du tableau, une fois calculé : l'appareil, son amont réel et ce qu'on en dit.
public sealed class TableauDepart
{
    public TableauAppareil appareil = null!;
    public TableauFamille famille = null!;
    public double modules;
    public TableauAppareil? amont;
    /// Premier différentiel rencontré en remontant (lui-même s'il est différentiel), ou null.
    public TableauAppareil? protectionDiff;
}

public sealed class TableauResultats
{
    public List<TableauDepart> departs = [];
    public double modules;
    public int rangees;
    public double modulesLibres;
    public List<string> alertes = [];
    /// Les appareils amont (différentiels, sectionneurs) et ce qu'ils alimentent, dans l'ordre du tableau.
    public List<(TableauDepart tete, List<TableauDepart> aval)> groupes = [];
    public List<TableauDepart> directs = [];
}

public static class Tableau
{
    const string Prot = "Protection", Diff = "Protection différentielle", Cmd = "Commande", Div = "Divers";

    static Dictionary<string, double> M(params (string p, double m)[] v) => v.ToDictionary(x => x.p, x => x.m);

    public static readonly List<TableauFamille> familles =
    [
        new("disjoncteur", "Disjoncteur", "Q", Prot, ["1P+N", "1P", "2P", "3P", "3P+N", "4P"], M(("1P+N", 1), ("1P", 1), ("2P", 2), ("3P", 3), ("3P+N", 4), ("4P", 4)), true, true, false, false),
        new("disjDiff", "Disjoncteur différentiel", "QF", Diff, ["1P+N", "3P+N", "4P"], M(("1P+N", 2), ("3P+N", 4), ("4P", 4)), true, true, true, false),
        new("interDiff", "Interrupteur différentiel", "ID", Diff, ["2P", "4P"], M(("2P", 2), ("4P", 4)), true, false, true, true),
        new("sectionneur", "Interrupteur sectionneur", "QS", Prot, ["2P", "4P"], M(("2P", 2), ("4P", 4)), true, false, false, true),
        new("parafoudre", "Parafoudre", "F", Prot, ["1P+N", "3P+N"], M(("1P+N", 2), ("3P+N", 4)), false, false, false, false),
        new("contacteur", "Contacteur", "KM", Cmd, ["2P", "4P"], M(("2P", 1), ("4P", 2)), true, false, false, false),
        new("telerupteur", "Télérupteur", "KA", Cmd, ["1P", "2P"], M(("1P", 1), ("2P", 1)), true, false, false, false),
        new("minuterie", "Minuterie", "KT", Cmd, ["1P"], M(("1P", 1)), false, false, false, false),
        new("horloge", "Interrupteur horaire", "KH", Cmd, ["1P"], M(("1P", 1)), false, false, false, false),
        new("delesteur", "Délesteur", "KD", Cmd, ["2P"], M(("2P", 2)), false, false, false, false),
        new("alimentation", "Transformateur / alimentation", "T", Div, ["2P"], M(("2P", 2)), false, false, false, false),
        new("voyant", "Voyant", "H", Div, ["1P"], M(("1P", 1)), false, false, false, false),
        new("prise", "Prise modulaire", "XP", Div, ["1P+N"], M(("1P+N", 2.5)), true, false, false, false),
    ];

    public static TableauFamille famille(string id) => familles.FirstOrDefault(f => f.id == id) ?? familles[0];

    static string Poles(TableauAppareil a) { var f = famille(a.famille); return f.poles.Contains(a.poles) ? a.poles : f.poles[0]; }

    /// Largeur d'un appareil en modules : celle de sa référence si elle la donne, sinon celle de sa famille et de ses pôles.
    public static double modules(TableauAppareil a, IEnumerable<TableauReference>? catalogue = null)
    {
        var r = (catalogue ?? Tableau.catalogue).FirstOrDefault(x => x.id == a.reference);
        if (r != null && r.modules > 0) return r.modules;
        var f = famille(a.famille);
        return f.modules.GetValueOrDefault(Poles(a), 1);
    }

    /// Repère suivant pour un nouvel appareil de cette famille : Q1, Q2, ID1…
    public static string repereSuivant(TableauReel t, string famille)
    {
        string p = Tableau.famille(famille).prefixe;
        for (int n = 1; ; n++) if (!t.appareils.Any(a => a.repere == p + n)) return p + n;
    }

    /// Ajoute un appareil, avec un repère libre, les caractéristiques de sa référence, et le dernier appareil amont comme amont.
    public static TableauAppareil ajouter(TableauReel t, string famille, string reference = "", IEnumerable<TableauReference>? catalogue = null)
    {
        var f = Tableau.famille(famille);
        var r = (catalogue ?? Tableau.catalogue).FirstOrDefault(x => x.id == reference);
        var a = new TableauAppareil { famille = f.id, repere = repereSuivant(t, f.id), reference = r?.id ?? "", poles = r?.poles is { Length: > 0 } p ? p : f.poles[0],
                                      calibre = r?.calibre ?? 0, courbe = r?.courbe ?? "", sensibilite = r?.sensibilite ?? 0, typeDiff = r?.typeDiff ?? "",
                                      rangee = t.appareils.LastOrDefault()?.rangee ?? 1 };
        if (f.courbe && a.courbe.Length == 0) a.courbe = "C";
        if (f.differentiel && a.sensibilite == 0) a.sensibilite = 30;
        if (!f.amont && f.id != "parafoudre") a.amont = t.appareils.LastOrDefault(x => Tableau.famille(x.famille).amont)?.repere ?? "";
        t.appareils.Add(a);
        return a;
    }

    /// Texte court des caractéristiques : « C16 », « 40 A 30 mA type A », « 2P 25 A ».
    public static string caracteristiques(TableauAppareil a)
    {
        var f = famille(a.famille);
        var p = new List<string>();
        if (f.courbe && a.calibre > 0) p.Add($"{a.courbe}{Fmt.n(a.calibre, 0)}");
        else if (a.calibre > 0) p.Add($"{Fmt.n(a.calibre, 0)} A");
        if (f.differentiel && a.sensibilite > 0) p.Add($"{Fmt.n(a.sensibilite, 0)} mA");
        if (f.differentiel && a.typeDiff.Length > 0) p.Add("type " + a.typeDiff);
        return string.Join(" ", p);
    }

    // MARK: Calcul

    public static TableauResultats compute(TableauReel t, IEnumerable<TableauReference>? perso = null)
    {
        var cat = catalogue.Concat(perso ?? []).ToList();
        var r = new TableauResultats();
        var parRepere = new Dictionary<string, TableauAppareil>();
        foreach (var a in t.appareils) if (a.repere.Length > 0) parRepere.TryAdd(a.repere, a);
        foreach (var a in t.appareils)
            r.departs.Add(new TableauDepart { appareil = a, famille = famille(a.famille), modules = modules(a, cat),
                                              amont = a.amont.Length > 0 && a.amont != a.repere ? parRepere.GetValueOrDefault(a.amont) : null });
        foreach (var d in r.departs)
        {
            // Premier différentiel en remontant les amonts (avec garde contre une boucle)
            var vus = new HashSet<TableauAppareil>();
            for (var x = d.appareil; x != null && vus.Add(x); x = r.departs.First(y => y.appareil == x).amont)
                if (famille(x.famille).differentiel) { d.protectionDiff = x; break; }
            if (d.appareil.amont.Length > 0 && d.amont == null) r.alertes.Add($"{d.appareil.repere} : l'appareil amont « {d.appareil.amont} » n'existe pas dans le tableau.");
        }

        r.modules = r.departs.Sum(d => d.modules);
        int parRangee = Math.Max(1, t.modulesParRangee);
        r.rangees = Math.Max(Math.Max(1, t.appareils.Select(a => a.rangee).DefaultIfEmpty(1).Max()), (int)Math.Ceiling(r.modules / parRangee - 1e-9));
        r.modulesLibres = r.rangees * parRangee - r.modules;

        foreach (var d in r.departs.Where(d => d.famille.amont))
            r.groupes.Add((d, r.departs.Where(x => x.amont == d.appareil).ToList()));
        r.directs = r.departs.Where(d => !d.famille.amont && d.amont == null).ToList();

        // Vérifications
        foreach (var (tete, aval) in r.groupes)
        {
            int circuits = aval.Count(x => x.famille.id is "disjoncteur" or "disjDiff");
            if (tete.famille.id == "interDiff" && circuits > Elec.circuitsParDifferentiel)
                r.alertes.Add($"{tete.appareil.repere} : {circuits} circuits en aval, au plus {Elec.circuitsParDifferentiel} par interrupteur différentiel.");
            foreach (var x in aval.Where(x => x.appareil.calibre > 0 && tete.appareil.calibre > 0 && x.appareil.calibre > tete.appareil.calibre))
                r.alertes.Add($"{x.appareil.repere} ({Fmt.n(x.appareil.calibre, 0)} A) a un calibre plus fort que son amont {tete.appareil.repere} ({Fmt.n(tete.appareil.calibre, 0)} A).");
        }
        foreach (var d in r.departs.Where(d => d.famille.id == "disjoncteur" && d.protectionDiff == null))
            r.alertes.Add($"{d.appareil.repere} {d.appareil.circuit} : aucun différentiel 30 mA en amont. À vérifier (sauf circuit volontairement non protégé).".Replace("  ", " "));
        foreach (var d in r.departs.Where(d => d.protectionDiff is { } p && p.typeDiff == "AC" && TypeA(d.appareil.circuit)))
            r.alertes.Add($"{d.appareil.repere} {d.appareil.circuit} : ce circuit demande un différentiel de type A, il est sous {d.protectionDiff!.repere} de type AC.");
        foreach (var g in t.appareils.Where(a => a.repere.Length > 0).GroupBy(a => a.repere).Where(g => g.Count() > 1))
            r.alertes.Add($"Repère « {g.Key} » utilisé {g.Count()} fois : chaque appareil doit avoir son propre repère.");
        return r;
    }

    /// Circuits qui demandent un différentiel de type A (plaque, lave-linge, borne de recharge, pompe à chaleur…).
    static bool TypeA(string circuit)
    {
        string n = Assistant.norm(circuit);
        return new[] { "plaque", "cuisson", "lave linge", "borne", "vehicule", "pompe a chaleur", "pac", "clim" }.Any(n.Contains);
    }

    // MARK: Note

    public const string summary = "Schéma unifilaire et étiquettes de repères d'un tableau électrique tel que réalisé : appareils posés, rangée par rangée, avec leurs références.";
    public static readonly List<string> references =
    [
        "NF C 15-100 § 771.314 (8 circuits maximum en aval d'un DDR)",
        "NF C 15-100 partie 7-771 (locaux d'habitation : protections différentielles, types A et AC)",
        "NF C 15-100 § 514 (identification des circuits et des appareils de protection)",
    ];
    public static readonly List<string> limits =
    [
        "Schéma tel que relevé : il décrit ce qui est posé, il ne dimensionne rien. Les sections de câble ne se voient pas sur le tableau",
        "Appareils lus sur une photo : à vérifier un par un sur place, en particulier quel différentiel alimente quel disjoncteur",
        "Schéma de principe : à faire valider par un électricien qualifié avant tout travail",
    ];

    public static CalcResult note(TableauReel t, IEnumerable<TableauReference>? perso = null)
    {
        if (t.appareils.Count == 0) return CalcResult.failure("Ajoute au moins un appareil au tableau.");
        var x = compute(t, perso);
        var cat = catalogue.Concat(perso ?? []).ToList();
        var res = new CalcResult();
        res.keyResults =
        [
            new KeyResult("Appareils", Fmt.n(t.appareils.Count, 0), $"dont {Fmt.n(x.departs.Count(d => d.famille.id is "disjoncteur" or "disjDiff"), 0)} départ(s) protégé(s)", highlight: true),
            new KeyResult("Modules occupés", Fmt.n(x.modules, 1), $"sur {x.rangees} rangée(s) de {t.modulesParRangee}"),
            new KeyResult("Modules libres", Fmt.n(x.modulesLibres, 1), "modules"),
        ];
        res.checks =
        [
            Checks.checkGE("Réserve du tableau", x.modulesLibres / Math.Max(x.modules, 1) * 100, 20, unit: "%", decimals: 0),
            new Check("Points à vérifier", Fmt.n(x.alertes.Count, 0), "0", x.alertes.Count == 0 ? Status.ok : Status.warning),
        ];
        res.tables.Add(new ResultTable("Appareils du tableau", ["Rangée", "Repère", "Appareil", "Caractéristiques", "Pôles", "Circuit", "Amont", "Référence", "Câble"],
            x.departs.Select(d => new List<string> { d.appareil.rangee.ToString(CultureInfo.InvariantCulture), d.appareil.repere, d.famille.nom, caracteristiques(d.appareil), Poles(d.appareil),
                d.appareil.circuit, d.amont?.repere ?? "arrivée", cat.FirstOrDefault(r => r.id == d.appareil.reference)?.libelle ?? "", d.appareil.section.Length > 0 ? d.appareil.section + " mm²" : "" }).ToList()));
        res.tables.Add(new ResultTable("Nomenclature du matériel", ["Quantité", "Appareil", "Référence"],
            x.departs.GroupBy(d => (d.famille.nom, r: cat.FirstOrDefault(r => r.id == d.appareil.reference)?.libelle ?? "générique " + caracteristiques(d.appareil)))
                .Select(g => new List<string> { Fmt.n(g.Count(), 0), g.Key.nom, g.Key.r }).ToList()));
        res.notes.AddRange(x.alertes);
        if (x.departs.Any(d => d.appareil.reference.Length > 0 && cat.FirstOrDefault(r => r.id == d.appareil.reference)?.source.Length > 0)) res.notes.Add(releve);
        return res;
    }

    // MARK: Étiquettes

    /// Une étiquette de repère : posée au-dessus d'un appareil, aussi large que lui.
    public sealed record Etiquette(int rangee, double debut, double largeur, string repere, string texte, string caracteristiques);

    /// Étiquettes du tableau, rangée par rangée, positionnées en modules depuis la gauche de chaque rangée.
    public static List<Etiquette> etiquettes(TableauReel t, IEnumerable<TableauReference>? perso = null)
    {
        var cat = catalogue.Concat(perso ?? []).ToList();
        var l = new List<Etiquette>();
        foreach (var rangee in t.appareils.GroupBy(a => a.rangee).OrderBy(g => g.Key))
        {
            double x = 0;
            foreach (var a in rangee)
            {
                double m = modules(a, cat);
                l.Add(new Etiquette(rangee.Key, x, m, a.repere, a.circuit, caracteristiques(a)));
                x += m;
            }
        }
        return l;
    }

    // MARK: Lecture d'une photo du tableau

    /// Lit un marquage d'appareil (« C16 », « 40A 30mA », « Type A », « 4P ») et en déduit la famille et les caractéristiques.
    /// Rien n'est inventé : ce qui n'est pas écrit reste vide.
    public static TableauAppareil? lireMarquage(string texte)
    {
        string n = Regex.Replace(Assistant.norm(texte).Replace(',', '.'), @"\s+", " ");
        // Confusions de la reconnaissance de texte : « CIO » pour C10, « C1G » pour C16, « 4OA » pour 40A
        n = Regex.Replace(n, @"\b([bcd])([0-9oils]{1,3})\b", m => m.Groups[1].Value + Chiffres(m.Groups[2].Value));
        n = Regex.Replace(n, @"\b([0-9oil]{2,3})(\s?m?a)\b", m => Chiffres(m.Groups[1].Value) + m.Groups[2].Value);
        var courbe = Regex.Match(n, @"\b([bcd])\s?(\d{1,3})\b");
        var ma = Regex.Match(n, @"\b(\d{2,3})\s?ma\b");
        var amp = Regex.Match(n, @"\b(\d{1,3})\s?a\b");
        var type = Regex.Match(n, @"\btype\s?(ac|a|f|b|hpi|si)\b|\b(ac|hpi|si)\b");
        var poles = Regex.Match(n, @"\b(1p\s?\+\s?n|3p\s?\+\s?n|[1-4]p)\b");
        bool contacteur = Regex.IsMatch(n, @"contacteur|jour.?nuit|\bhc\b|heures creuses");
        bool parafoudre = Regex.IsMatch(n, @"parafoudre|\bspd\b");
        bool telerupteur = Regex.IsMatch(n, @"telerupteur");
        bool interrupteur = Regex.IsMatch(n, @"interrupteur|\bid\b|\biid\b");
        string? famille = parafoudre ? "parafoudre" : telerupteur ? "telerupteur" : contacteur ? "contacteur"
            : ma.Success ? (courbe.Success ? "disjDiff" : "interDiff")
            : courbe.Success ? "disjoncteur"
            : interrupteur && amp.Success ? "sectionneur" : null;
        if (famille == null) return null;
        var a = new TableauAppareil { famille = famille };
        if (courbe.Success && Tableau.famille(famille).courbe) { a.courbe = courbe.Groups[1].Value.ToUpperInvariant(); a.calibre = double.Parse(courbe.Groups[2].Value, CultureInfo.InvariantCulture); }
        else if (amp.Success) a.calibre = double.Parse(amp.Groups[1].Value, CultureInfo.InvariantCulture);
        if (ma.Success) a.sensibilite = double.Parse(ma.Groups[1].Value, CultureInfo.InvariantCulture);
        if (type.Success) { string ty = (type.Groups[1].Success ? type.Groups[1].Value : type.Groups[2].Value).ToUpperInvariant(); a.typeDiff = ty is "HPI" or "SI" ? "Hpi/Si" : ty; }
        if (poles.Success) { string p = poles.Value.Replace(" ", "").ToUpperInvariant(); if (Tableau.famille(famille).poles.Contains(p)) a.poles = p; }
        return a;
    }

    /// Lettres prises pour des chiffres par la reconnaissance de texte. Un groupe sans aucun vrai chiffre n'est pas converti (« col », « sil »).
    static string Chiffres(string s) => s.Any(char.IsDigit) || s.Length >= 2 && s.All(c => "oil".Contains(c)) && s[0] != 's'
        ? s.Replace('o', '0').Replace('i', '1').Replace('l', '1').Replace('s', '5') : s;

    /// Tableau pré-rempli depuis les marquages lus sur la photo, rangée par rangée et de gauche à droite.
    /// Chaque appareil reconnu est ajouté dans l'ordre ; ses amonts sont devinés par position (à faire confirmer).
    public static (TableauReel tableau, List<string> nonCompris) depuisMarquages(IEnumerable<IEnumerable<string>> rangees, string nom = "Tableau relevé sur photo")
    {
        var t = new TableauReel { name = nom };
        var reste = new List<string>();
        int numero = 0;
        foreach (var rangee in rangees)
        {
            numero++;
            foreach (string texte in rangee)
            {
                var lu = lireMarquage(texte);
                if (lu == null) { if (texte.Trim().Length > 1) reste.Add(texte.Trim()); continue; }
                var a = ajouter(t, lu.famille);
                a.rangee = numero;
                if (lu.poles.Length > 0) a.poles = lu.poles;
                if (lu.calibre > 0) a.calibre = lu.calibre;
                if (lu.courbe.Length > 0) a.courbe = lu.courbe;
                if (lu.sensibilite > 0) a.sensibilite = lu.sensibilite;
                if (lu.typeDiff.Length > 0) a.typeDiff = lu.typeDiff;
            }
        }
        return (t, reste.Distinct().ToList());
    }

    /// Consigne pour une IA qui lit la photo d'un tableau : la liste des appareils, en JSON.
    public static string consigneLecture
    {
        get
        {
            var b = new System.Text.StringBuilder();
            b.AppendLine("Tu es électricien. On te montre la photo d'un tableau électrique modulaire (rail DIN).");
            b.AppendLine("Relève chaque appareil, rangée par rangée de haut en bas, et dans chaque rangée de gauche à droite.");
            b.AppendLine("N'invente rien : si un marquage est illisible, laisse le champ vide. Familles autorisées (utilise exactement l'identifiant) :");
            foreach (var f in familles) b.AppendLine($"- {f.id} : {f.nom}");
            b.AppendLine("Réponds uniquement par un objet JSON de cette forme :");
            b.AppendLine("{\"appareils\":[{\"rangee\":1,\"famille\":\"interDiff\",\"poles\":\"2P\",\"calibre\":40,\"courbe\":\"\",\"sensibilite\":30,\"type\":\"AC\",\"etiquette\":\"\"},"
                       + "{\"rangee\":1,\"famille\":\"disjoncteur\",\"poles\":\"1P+N\",\"calibre\":16,\"courbe\":\"C\",\"sensibilite\":0,\"type\":\"\",\"etiquette\":\"Prises cuisine\"}],\"a_verifier\":[]}");
            b.Append("« etiquette » : le texte écrit sur l'étiquette au-dessus de l'appareil, s'il y en a une.");
            return b.ToString();
        }
    }

    public static (TableauReel tableau, List<string> aVerifier) depuisLecture(string reponse, string nom = "Tableau relevé sur photo")
    {
        var t = new TableauReel { name = nom };
        var verifier = new List<string>();
        int debut = (reponse ?? "").IndexOf('{'), fin = (reponse ?? "").LastIndexOf('}');
        JsonObject? o = null;
        if (debut >= 0 && fin > debut) try { o = JsonNode.Parse(reponse![debut..(fin + 1)]) as JsonObject; } catch (Exception) { }
        if (o == null) return (t, ["Réponse illisible : rien n'a été ajouté."]);
        static string S(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : "";
        static double D(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var d) ? d : 0;
        foreach (var x in (o["appareils"] as JsonArray ?? []).OfType<JsonObject>().Take(150))
        {
            string fam = S(x["famille"]);
            if (!familles.Any(f => f.id == fam)) { if (fam.Length > 0) verifier.Add($"Appareil non reconnu : {fam}"); continue; }
            var a = ajouter(t, fam);
            a.rangee = Math.Clamp((int)D(x["rangee"]), 1, 20);
            string p = S(x["poles"]).ToUpperInvariant().Replace(" ", "");
            if (famille(fam).poles.Contains(p)) a.poles = p;
            if (D(x["calibre"]) is > 0 and < 1000 and var c) a.calibre = c;
            string cb = S(x["courbe"]).ToUpperInvariant();
            if (famille(fam).courbe && cb is "B" or "C" or "D") a.courbe = cb;
            if (famille(fam).differentiel && D(x["sensibilite"]) is > 0 and var s) a.sensibilite = s;
            if (famille(fam).differentiel) a.typeDiff = S(x["type"]).ToUpperInvariant() switch { "AC" => "AC", "A" => "A", "F" => "F", "B" => "B", "HPI" or "SI" or "HPI/SI" => "Hpi/Si", _ => a.typeDiff };
            a.circuit = S(x["etiquette"]);
        }
        foreach (var n in o["a_verifier"] as JsonArray ?? []) if (S(n) is { Length: > 0 } s) verifier.Add(s);
        return (t, verifier);
    }

    // MARK: Catalogue électrique

    public const string releve = "Références de marques relevées sur les documents cités (fabricants et distributeurs). Vérifier la référence, la disponibilité et la notice avant de commander.";

    /// Références génériques (sans marque) et références de marques : un fichier JSON par marque dans core/catalogue-elec/.
    public static readonly List<TableauReference> catalogue = Charger();

    static List<TableauReference> Charger()
    {
        var l = new List<TableauReference>();
        foreach (var c in new[] { 10, 16, 20, 32 }) l.Add(new($"g.disj.C{c}", "disjoncteur", "Générique", $"C{c}", $"Disjoncteur phase + neutre {c} A courbe C", "1P+N", c, "C"));
        foreach (var (c, ty) in new[] { (40, "AC"), (40, "A"), (63, "AC"), (63, "A") }) l.Add(new($"g.id.{c}{ty}", "interDiff", "Générique", $"{c} A 30 mA {ty}", $"Interrupteur différentiel 2P {c} A 30 mA type {ty}", "2P", c, "", 30, ty));
        l.Add(new("g.contacteur.25", "contacteur", "Générique", "25 A", "Contacteur heures creuses 2P 25 A", "2P", 25));
        l.Add(new("g.parafoudre", "parafoudre", "Générique", "Type 2", "Parafoudre type 2 phase + neutre", "1P+N"));
        var asm = typeof(Tableau).Assembly;
        foreach (string nom in asm.GetManifestResourceNames().Where(n => n.Contains(".catalogue_elec.") && n.EndsWith(".json")).OrderBy(n => n, StringComparer.Ordinal))
        {
            using var flux = asm.GetManifestResourceStream(nom);
            if (flux == null || JsonNode.Parse(flux) is not JsonObject o) continue;
            string marque = o["marque"]?.GetValue<string>() ?? "";
            static string S(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";
            static double D(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var d) ? d : 0;
            foreach (var r in (o["references"] as JsonArray ?? []).OfType<JsonObject>())
            {
                string id = S(r["id"]), fam = S(r["famille"]);
                if (id.Length == 0 || marque.Length == 0 || !familles.Any(f => f.id == fam) || l.Any(x => x.id == id)) continue;
                l.Add(new(id, fam, marque, S(r["reference"]), S(r["designation"]), S(r["poles"]), D(r["calibre"]), S(r["courbe"]), D(r["sensibilite"]), S(r["type"]),
                          D(r["modules"]), S(r["source"]), S(r["image"])));
            }
        }
        return l;
    }

    public static List<TableauReference> referencesDe(string famille, IEnumerable<TableauReference>? perso = null)
        => catalogue.Concat(perso ?? []).Where(r => r.famille == famille).ToList();

    public static List<(string marque, List<TableauReference> references)> parMarque(IEnumerable<TableauReference>? perso = null)
        => catalogue.Concat(perso ?? []).GroupBy(r => r.marque.Length > 0 ? r.marque : "Mes références")
            .OrderBy(g => g.Key == "Générique" ? 0 : 1).ThenBy(g => Assistant.norm(g.Key), StringComparer.Ordinal)
            .Select(g => (g.Key, g.OrderBy(r => r.tri, StringComparer.Ordinal).ThenBy(r => r.reference, StringComparer.Ordinal).ToList())).ToList();

    // MARK: JSON

    public static JsonObject toJson(TableauReel t) => new()
    {
        ["name"] = t.name, ["tri"] = t.tri, ["modulesParRangee"] = t.modulesParRangee,
        ["appareils"] = new JsonArray(t.appareils.Select(a => (JsonNode)new JsonObject
        {
            ["famille"] = a.famille, ["repere"] = a.repere, ["circuit"] = a.circuit, ["poles"] = a.poles, ["calibre"] = a.calibre, ["courbe"] = a.courbe,
            ["sensibilite"] = a.sensibilite, ["type"] = a.typeDiff, ["amont"] = a.amont, ["reference"] = a.reference, ["section"] = a.section, ["rangee"] = a.rangee,
        }).ToArray()),
    };

    public static TableauReel fromJson(JsonObject o)
    {
        static string S(JsonNode? n, string d = "") => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : d;
        static double D(JsonNode? n, double d = 0) => n is JsonValue v && v.TryGetValue<double>(out var x) ? x : d;
        var t = new TableauReel { name = S(o["name"], "Tableau électrique"), tri = o["tri"] is JsonValue b && b.TryGetValue<bool>(out var tri) && tri, modulesParRangee = (int)D(o["modulesParRangee"], 13) };
        foreach (var x in (o["appareils"] as JsonArray ?? []).OfType<JsonObject>())
            t.appareils.Add(new TableauAppareil { famille = famille(S(x["famille"])).id, repere = S(x["repere"]), circuit = S(x["circuit"]), poles = S(x["poles"]), calibre = D(x["calibre"]),
                courbe = S(x["courbe"]), sensibilite = D(x["sensibilite"]), typeDiff = S(x["type"]), amont = S(x["amont"]), reference = S(x["reference"]), section = S(x["section"]), rangee = Math.Max(1, (int)D(x["rangee"], 1)) });
        return t;
    }
}
