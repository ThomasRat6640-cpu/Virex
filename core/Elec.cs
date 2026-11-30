// Schéma électrique unifilaire d'un tableau : modèle, lecture d'un texte, calculs (courant d'emploi, disjoncteur,
// section, chute de tension, interrupteurs différentiels, phases, modules). Les interfaces ne font que dessiner.
using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using static Virex.Core.Checks;
using Virex.Core.Electrique;

namespace Virex.Core;

/// Un type de circuit : valeurs usuelles prises quand le texte ne les donne pas.
/// `puissance` en W, `section` mini en mm², `calibre` usuel du disjoncteur en A, `chuteMax` en %.
public sealed record ElecType(string id, string label, double puissance, double cosPhi, double section, double calibre, bool typeA, double chuteMax, string[] mots);

public sealed class ElecCircuit
{
    public string type = "autre";
    public string label = "";
    /// Puissance électrique absorbée, en W.
    public double puissance;
    /// Longueur aller du câble, en m.
    public double longueur = 15;
    public bool tri;
    /// Pièces desservies (art. 10.1.8.2) ; vide = non dit.
    public string pieces = "";
    /// Puissance lue sur la plaque signalétique (exigée pour PAC, clim, compresseur, groupe froid).
    public bool plaque;
    /// Moteur à variateur de vitesse (PAC, clim) ; null = non dit.
    public bool? variateur;
    /// Borne : dispositif 6 mA continu (RDC-DD) intégré.
    public bool rdcdd;
    /// Nombre de socles d'un circuit de prises ; null = non dit.
    public int? prises;
    public ElecCircuit copy() => (ElecCircuit)MemberwiseClone();
}

public sealed class ElecTableau
{
    public string name = "Tableau électrique";
    public bool tri;
    /// Puissance de l'abonnement, en kVA.
    public double abonnement = 9;
    public List<ElecCircuit> circuits = [];
    /// Liaison AGCP → tableau (mm², m) ; 0 = non dite.
    public double sectionAlim, longueurAlim;
    /// Données du branchement et de l'annexe 10A ; null = non dit.
    public bool? neuf, paratonnerre, ligneAerienne, aq2, securitePersonnes;
    public double? nk;
}

/// Un circuit calculé.
public sealed class ElecLigne
{
    public ElecCircuit circuit;
    public ElecType type;
    public string repere = "", courbe = "C", cable = "", phase = "";
    public double ib, calibre, section, chute, chuteMax;
    /// Section augmentée au-delà du minimum pour tenir la chute de tension.
    public bool sectionAugmentee;
}

/// Un interrupteur différentiel 30 mA et ses circuits.
public sealed class ElecGroupe
{
    public string repere = "";
    public bool typeA, tetra;
    public double calibre;
    public List<ElecLigne> lignes = [];
    public string type => typeA ? "A" : "AC";
}

public sealed class ElecResultats
{
    public bool tri;
    /// Réglage du disjoncteur de branchement, en A.
    public double branchement;
    public double puissanceInstallee;
    /// Courant total par phase (une seule valeur en monophasé), sans foisonnement.
    public List<double> phases = [];
    public List<ElecGroupe> groupes = [];
    public double modules, modulesReserve, rangees, modulesLibres;
    public List<string> alertes = [];
    /// Parafoudre dessiné : vide = aucun, « 1 » ou « 2 ».
    public string parafoudre = "";
    /// Constats du vérificateur (core/Elec/Regles.cs), erreurs d'abord.
    public List<Constat> constats = [];
    public IEnumerable<ElecLigne> lignes => groupes.SelectMany(g => g.lignes);
}

/// Ce que la lecture du texte a compris (même forme que pour les schémas P&ID).
public sealed class ElecComprehension
{
    public List<string> lignes = [], hypotheses = [], questions = [];
}

public static class Elec
{
    public const int circuitsParDifferentiel = Normes.circuitsParDdr;
    public const double modulesParRangee = 13;

    public static readonly List<ElecType> types =
    [
        new("eclairage", "Éclairage", 800, 1, 1.5, 10, false, 3, ["eclairage", "lumiere", "luminaire", "lampe", "point lumineux", "points lumineux", "spot"]),
        new("prises", "Prises de courant", 3680, 1, 2.5, 20, false, 5, ["prise"]),
        new("chaudiere", "Chaudière", 150, 1, 1.5, 10, false, 5, ["chaudiere"]),
        new("pac", "Pompe à chaleur", 2000, 0.9, 2.5, 16, true, 5, ["pompe a chaleur", "pompes a chaleur", "pac"]),
        new("clim", "Climatisation", 1500, 0.9, 2.5, 16, true, 5, ["climatisation", "climatiseur", "clim", "split"]),
        new("circulateur", "Circulateur", 100, 0.8, 1.5, 10, false, 5, ["circulateur", "pompe de circulation", "pompe de charge", "pompe de bouclage"]),
        new("moteur", "Moteur / pompe", 1500, 0.8, 1.5, 10, false, 5, ["moteur", "pompe", "ventilateur", "compresseur", "surpresseur", "extracteur"]),
        new("vmc", "VMC", 50, 1, 1.5, 2, false, 5, ["vmc", "ventilation"]),
        new("chauffeeau", "Chauffe-eau électrique", 3000, 1, 2.5, 20, false, 5, ["chauffe eau", "cumulus", "ballon"]),
        new("chauffage", "Chauffage électrique", 2000, 1, 2.5, 20, false, 5, ["radiateur electrique", "radiateurs electriques", "convecteur", "chauffage electrique", "seche serviette", "seche serviettes", "panneau rayonnant", "panneaux rayonnants"]),
        new("plaque", "Plaque de cuisson", 7200, 1, 6, 32, true, 5, ["plaque", "cuisiniere"]),
        new("four", "Four", 3000, 1, 2.5, 20, false, 5, ["four"]),
        new("lavelinge", "Lave-linge", 2500, 1, 2.5, 20, true, 5, ["lave linge", "machine a laver"]),
        new("lavevaisselle", "Lave-vaisselle", 2500, 1, 2.5, 20, false, 5, ["lave vaisselle"]),
        new("sechelinge", "Sèche-linge", 2800, 1, 2.5, 20, false, 5, ["seche linge"]),
        new("congelateur", "Congélateur / réfrigérateur", 300, 1, 2.5, 20, false, 5, ["congelateur", "refrigerateur", "frigo"]),
        new("volets", "Volets roulants", 500, 1, 1.5, 16, false, 5, ["volet"]),
        new("ve", "Borne de recharge VE", 7400, 1, 10, 40, true, 5, ["borne", "vehicule electrique", "irve", "wallbox"]),
        new("regulation", "Régulation", 50, 1, 1.5, 2, false, 5, ["regulation", "regulateur", "automate", "thermostat"]),
        new("autre", "Autre circuit", 1000, 1, 2.5, 16, false, 5, []),
    ];

    public static ElecType type(string id) => types.FirstOrDefault(t => t.id == id) ?? types[^1];

    /// Calibres des disjoncteurs modulaires, en A.
    public static readonly List<double> calibres = [2, 6, 10, 16, 20, 25, 32, 40, 50, 63];
    /// Calibres des interrupteurs différentiels, en A.
    public static readonly List<double> calibresDifferentiel = [25, 40, 63, 80, 100, 125];
    /// Calibre maximal du disjoncteur selon la section du câble (cuivre), en A.
    public static readonly List<(double section, double calibre)> calibreMaxSection =
        [(1.5, 16), (2.5, 20), (4, 25), (6, 32), (10, 40), (16, 63), (25, 80), (35, 100), (50, 125)];

    /// Réglage du disjoncteur de branchement pour un abonnement en kVA (15 / 30 / 45 / 60 A en monophasé, 10 à 60 A par phase en triphasé).
    public static double branchement(double kVA, bool tri) => Math.Ceiling((tri ? kVA * 5 / 3 : kVA * 5) / 5 - 1e-9) * 5;

    /// Courant d'emploi d'un circuit, en A.
    public static double courant(double puissance, double cosPhi, bool tri)
        => puissance / ((tri ? Math.Sqrt(3) * 400 : 230) * Math.Max(cosPhi, 0.1));

    /// Chute de tension en % : k × ρ1 × L × I / S, rapportée à la tension (k = 2 en monophasé, √3 en triphasé).
    public static double chute(double longueur, double courant, double section, bool tri)
        => (tri ? Math.Sqrt(3) : 2) * ElectriciteModules.rho1("cuivre") * longueur * courant / section / (tri ? 400 : 230) * 100;

    static string S(double section) => Fmt.n(section);

    // MARK: Calcul

    public static ElecResultats compute(ElecTableau t)
    {
        var r = new ElecResultats { tri = t.tri || t.circuits.Any(c => c.tri) };
        if (!t.tri && r.tri) r.alertes.Add("Un circuit triphasé demande une alimentation triphasée : le tableau est calculé en triphasé.");
        r.branchement = branchement(t.abonnement, r.tri);

        var lignes = new List<ElecLigne>();
        foreach (var c in t.circuits)
        {
            var ty = type(c.type);
            var l = new ElecLigne { circuit = c, type = ty, chuteMax = ty.chuteMax, courbe = ty.id == "moteur" ? "D" : "C" };
            l.ib = courant(c.puissance, ty.cosPhi, c.tri);
            double voulu = Math.Max(l.ib, ty.calibre);
            l.calibre = calibres.Cast<double?>().FirstOrDefault(x => x >= voulu - 1e-9) ?? ElectriciteModules.calibreSuperieur(voulu) ?? voulu;
            if (l.calibre > 63) r.alertes.Add($"{Nom(c, ty)} : {Fmt.n(l.calibre, 0)} A dépasse les disjoncteurs modulaires (63 A). Prévoir un départ séparé.");
            int k = calibreMaxSection.FindIndex(x => x.calibre >= l.calibre - 1e-9 && x.section >= ty.section - 1e-9);
            if (k < 0) k = calibreMaxSection.Count - 1;
            int mini = k;
            while (k < calibreMaxSection.Count - 1 && chute(c.longueur, l.ib, calibreMaxSection[k].section, c.tri) > l.chuteMax) k++;
            l.section = calibreMaxSection[k].section;
            l.sectionAugmentee = k > mini;
            l.chute = chute(c.longueur, l.ib, l.section, c.tri);
            if (l.chute > l.chuteMax + 1e-9) r.alertes.Add($"{Nom(c, ty)} : chute de tension de {Fmt.n(l.chute, 1)} % même en {S(l.section)} mm². Raccourcir le câble ou étudier ce départ à part.");
            l.cable = (c.tri ? "5G" : "3G") + S(l.section);
            lignes.Add(l);
        }
        r.puissanceInstallee = t.circuits.Sum(c => c.puissance);

        // Phases : les circuits triphasés chargent les trois, les monophasés vont sur la phase la moins chargée (les plus gros d'abord).
        if (r.tri)
        {
            var ph = new double[3];
            foreach (var l in lignes.Where(l => l.circuit.tri)) { l.phase = "L1-L2-L3"; for (int k = 0; k < 3; k++) ph[k] += l.ib; }
            foreach (var l in lignes.Where(l => !l.circuit.tri).OrderByDescending(l => l.ib))
            {
                int k = Array.IndexOf(ph, ph.Min());
                l.phase = "L" + (k + 1);
                ph[k] += l.ib;
            }
            r.phases = [.. ph];
        }
        else r.phases = [lignes.Sum(l => l.ib)];

        // Interrupteurs différentiels 30 mA : type AC d'abord, puis type A ; 8 circuits au plus par appareil, répartis également.
        double calibreID = calibresDifferentiel.Cast<double?>().FirstOrDefault(x => x >= r.branchement - 1e-9) ?? calibresDifferentiel[^1];
        foreach (bool typeA in new[] { false, true })
        {
            var lot = lignes.Where(l => l.type.typeA == typeA).ToList();
            int n = (int)Math.Ceiling(lot.Count / (double)circuitsParDifferentiel);
            for (int g = 0; g < n; g++)
            {
                int debut = (int)Math.Round(lot.Count * g / (double)n), fin = (int)Math.Round(lot.Count * (g + 1) / (double)n);
                r.groupes.Add(new ElecGroupe { typeA = typeA, tetra = r.tri, calibre = calibreID, lignes = lot.GetRange(debut, fin - debut) });
            }
        }
        int q = 1;
        for (int g = 0; g < r.groupes.Count; g++)
        {
            r.groupes[g].repere = "ID" + (g + 1);
            foreach (var l in r.groupes[g].lignes) l.repere = "Q" + q++;
        }

        // Modules : disjoncteur Ph+N 1 module, tétrapolaire 4 ; interrupteur différentiel 2 ou 4 ; réserve de 20 %.
        r.modules = lignes.Sum(l => l.circuit.tri ? 4.0 : 1.0) + r.groupes.Count * (r.tri ? 4.0 : 2.0);
        r.modulesReserve = Math.Ceiling(r.modules * 1.2 - 1e-9);
        r.rangees = Math.Max(1, Math.Ceiling(r.modulesReserve / modulesParRangee));
        r.modulesLibres = r.rangees * modulesParRangee - r.modules;

        r.constats = Verificateur.verifier(Adaptateurs.depuis(t, r));
        double charge = r.phases.Count > 0 ? r.phases.Max() : 0;
        if (charge > r.branchement + 1e-9)
            r.alertes.Add($"Tous les circuits à pleine puissance : {Fmt.n(charge, 0)} A pour un branchement réglé à {Fmt.n(r.branchement, 0)} A. Vérifier le foisonnement (tout ne marche pas en même temps) ou l'abonnement.");
        return r;
    }

    /// Une ligne de contrôle qui résume le vérificateur : en échec s'il y a une erreur, en alerte s'il y a un avertissement.
    public static Check ControleRegles(List<Constat> c)
    {
        int e = c.Count(k => k.Gravite == Gravite.Erreur), a = c.Count(k => k.Gravite == Gravite.Avertissement), i = c.Count(k => k.Gravite == Gravite.ControleImpossible);
        return new Check("Règles du logement (erreurs · avertissements · contrôles impossibles)", $"{e} · {a} · {i}", "0 erreur",
                         e > 0 ? Status.fail : a > 0 ? Status.warning : Status.ok);
    }

    public static ResultTable TableConstats(List<Constat> c) => new("Vérification des règles", ["Règle", "Niveau", "Repère", "Constat", "Source"],
        c.Select(k => new List<string> { k.Regle, k.ACalculer ? "À calculer" : k.Gravite switch { Gravite.Erreur => "Erreur", Gravite.Avertissement => "Avertissement", _ => "Contrôle impossible" },
                                         k.Repere, k.Message, k.Source }).ToList());

    public static JsonArray constatsJson(List<Constat> c) => new(c.Select(k => (JsonNode)new JsonObject
        { ["regle"] = k.Regle, ["gravite"] = k.Gravite.ToString(), ["repere"] = k.Repere, ["message"] = k.Message, ["source"] = k.Source, ["aCalculer"] = k.ACalculer }).ToArray());

    static string Nom(ElecCircuit c, ElecType ty) => c.label.Length > 0 ? c.label : ty.label;
    public static string nom(ElecLigne l) => Nom(l.circuit, l.type);

    // MARK: Note de calcul

    public const string summary = "Schéma unifilaire d'un tableau électrique : disjoncteurs, sections des câbles, chutes de tension et interrupteurs différentiels 30 mA.";
    public static readonly List<string> references =
    [
        "NF C 15-100 § 525 (chutes de tension : 3 % éclairage, 5 % autres usages)",
        "NF C 15-100 partie 7-771 (locaux d'habitation, sections et protections des circuits)",
        "NF C 15-100 § 771.314 (8 circuits maximum en aval d'un DDR)",
        "NF C 15-100 § 771.558 (réserve d'au moins 20 % dans le tableau)",
        "NF C 15-100 partie 7-722 (alimentation des véhicules électriques)",
        "UTE C 15-105 § C.5 (ρ1 = 1,25 ρ0)",
    ];
    public static readonly List<string> limits =
    [
        "Schéma de principe : à faire valider par un électricien qualifié avant tout travail",
        "Logement et petit tertiaire, câbles en cuivre, pose courante ; pas de facteur de correction (température, groupement)",
        "Chute de tension sans réactance, calculée depuis le tableau (la chute en amont n'est pas comptée)",
        "Pas de calcul de courant de court-circuit ni de sélectivité ; foisonnement non calculé",
        "Interrupteurs différentiels choisis au calibre du branchement ; le nombre minimal selon la surface du logement n'est pas vérifié",
    ];

    public static CalcResult note(ElecTableau t)
    {
        if (t.circuits.Count == 0) return CalcResult.failure("Ajoute au moins un circuit.");
        if (!(t.abonnement > 0)) return CalcResult.failure("La puissance de l'abonnement doit être positive.");
        if (t.circuits.Any(c => !(c.puissance > 0) || !(c.longueur >= 0))) return CalcResult.failure("Chaque circuit doit avoir une puissance positive.");
        var x = compute(t);
        var lignes = x.lignes.ToList();
        var pire = lignes.OrderByDescending(l => l.chute / l.chuteMax).First();
        double charge = x.phases.Max();
        var r = new CalcResult();
        r.keyResults =
        [
            new KeyResult("Circuits", Fmt.n(lignes.Count, 0), $"sur {Fmt.n(x.groupes.Count, 0)} différentiel(s) 30 mA", highlight: true),
            new KeyResult("Puissance installée", Fmt.n(x.puissanceInstallee / 1000, 1), "kW"),
            new KeyResult("Disjoncteur de branchement", Fmt.n(x.branchement, 0), x.tri ? "A par phase (triphasé 400 V)" : "A (monophasé 230 V)"),
            new KeyResult("Tableau", Fmt.n(x.rangees, 0), $"rangée(s) de {Fmt.n(modulesParRangee, 0)} modules ({Fmt.n(x.modules, 0)} occupés)"),
        ];
        r.checks =
        [
            checkLE($"Chute de tension la plus forte ({pire.repere} {nom(pire)})", pire.chute, pire.chuteMax, unit: "%", decimals: 1, warnAbove: 0.9),
            checkGE("Réserve du tableau", x.modulesLibres / Math.Max(x.modules, 1) * 100, 20, unit: "%", decimals: 0),
            new Check(x.tri ? "Courant de la phase la plus chargée, tout en marche" : "Courant total, tout en marche", Fmt.u(charge, "A", 0), "≤ " + Fmt.u(x.branchement, "A", 0),
                      charge <= x.branchement ? Status.ok : Status.warning),
        ];
        r.checks.Add(ControleRegles(x.constats));
        if (lignes.Any(l => l.calibre > 63)) r.checks.Add(new Check("Disjoncteurs modulaires", Fmt.u(lignes.Max(l => l.calibre), "A", 0), "≤ 63 A", Status.fail));

        var e = pire;
        bool tri = e.circuit.tri;
        r.steps =
        [
            new Step($"Courant d'emploi ({e.repere} {nom(e)})", tri ? "IB = P / (√3 × U × cos φ)" : "IB = P / (U × cos φ)",
                     tri ? $"IB = {Fmt.n(e.circuit.puissance, 0)} / (1,732 × 400 × {Fmt.n(e.type.cosPhi)})" : $"IB = {Fmt.n(e.circuit.puissance, 0)} / (230 × {Fmt.n(e.type.cosPhi)})", $"IB = {Fmt.n(e.ib, 2)} A"),
            new Step("Disjoncteur et section", "In ≥ IB, puis section dont le calibre maximal ≥ In", $"In = {Fmt.n(e.calibre, 0)} A", $"S = {S(e.section)} mm²"),
            new Step("Chute de tension (k = 2 en mono, √3 en tri)", "ΔU % = k × ρ1 × L × IB / S / U × 100",
                     $"ΔU = {(tri ? "1,732" : "2")} × 0,0225 × {Fmt.n(e.circuit.longueur)} × {Fmt.n(e.ib, 2)} / {S(e.section)} / {(tri ? 400 : 230)} × 100", $"ΔU = {Fmt.n(e.chute, 2)} %"),
            new Step("Modules et rangées", "N = ⌈1,2 × modules⌉ ; rangées = ⌈N / modules par rangée⌉",
                     $"N = ⌈1,2 × {Fmt.n(x.modules, 0)}⌉ = {Fmt.n(x.modulesReserve, 0)} ; ⌈{Fmt.n(x.modulesReserve, 0)} / {Fmt.n(modulesParRangee, 0)}⌉", $"{Fmt.n(x.rangees, 0)} rangée(s)"),
        ];

        var entetes = new List<string> { "Repère", "Circuit", "Puissance", "IB", "Disjoncteur", "Câble", "Longueur", "Chute", "Différentiel" };
        if (x.tri) entetes.Add("Phase");
        var rows = new List<List<string>>();
        foreach (var g in x.groupes)
            foreach (var l in g.lignes)
            {
                var row = new List<string> { l.repere, nom(l), Fmt.u(l.circuit.puissance, "W", 0), Fmt.u(l.ib, "A", 1), $"{Fmt.n(l.calibre, 0)} A courbe {l.courbe}",
                    l.cable + " mm²", Fmt.u(l.circuit.longueur, "m", 0), Fmt.u(l.chute, "%", 1), g.repere };
                if (x.tri) row.Add(l.phase);
                rows.Add(row);
            }
        r.tables.Add(new ResultTable("Circuits", entetes, rows, highlightRow: lignes.IndexOf(pire)));
        r.tables.Add(new ResultTable("Interrupteurs différentiels 30 mA", ["Repère", "Type", "Calibre", "Pôles", "Circuits"],
            x.groupes.Select(g => new List<string> { g.repere, g.typeA ? "Type A" : "Type AC", Fmt.u(g.calibre, "A", 0), g.tetra ? "4 (tétrapolaire)" : "2 (bipolaire)",
                string.Join(", ", g.lignes.Select(l => l.repere)) }).ToList()));
        if (x.tri)
            r.tables.Add(new ResultTable("Équilibrage des phases (tout en marche)", ["Phase", "Courant"],
                x.phases.Select((i, k) => new List<string> { "L" + (k + 1), Fmt.u(i, "A", 1) }).ToList()));

        if (x.constats.Count > 0) r.tables.Add(TableConstats(x.constats));
        r.notes.AddRange(x.alertes);
        foreach (var l in lignes.Where(l => l.sectionAugmentee))
            r.notes.Add($"{l.repere} {nom(l)} : section portée à {S(l.section)} mm² pour tenir la chute de tension sur {Fmt.n(l.circuit.longueur, 0)} m.");
        r.notes.Add("Type A : circuits avec électronique ou courant redressé (plaque, lave-linge, pompe à chaleur, climatisation, borne de recharge). Suivre la notice du fabricant quand elle demande un autre type.");
        r.notes.Add("Disjoncteurs courbe C par défaut, courbe D pour les moteurs (courant de démarrage).");
        return r;
    }

    // MARK: Texte → tableau

    static readonly (string mot, ElecType type)[] motsCles = types.SelectMany(t => t.mots.Select(m => (m, t))).OrderByDescending(x => x.m.Length).ToArray();
    static double Nombre(string s) => double.Parse(s, CultureInfo.InvariantCulture);

    /// Lit une description (« tableau mono 9 kVA, PAC 6 kW, 2 circulateurs, 8 prises, éclairage ») et en fait un tableau.
    public static (ElecTableau tableau, ElecComprehension compris) generer(string texte, string? nom = null)
    {
        var t = new ElecTableau();
        var c = new ElecComprehension();
        bool abonnementDonne = false, reseauDonne = false;
        string propre = Assistant.norm(texte);
        propre = Regex.Replace(propre, @"(\d),(\d)", "$1.$2");
        propre = Regex.Replace(propre, @"(\d)[\s  ](\d{3})\b", "$1$2");
        var ignores = new List<string>();

        foreach (var brut in Regex.Split(propre, @"[,;\n+]|\s+et\s+|\s+avec\s+|\s+puis\s+"))
        {
            string seg = " " + brut.Trim() + " ";
            if (seg.Trim().Length == 0) continue;
            bool tri = Regex.IsMatch(seg, @"\btri(phasee?s?)?\b|\b400\s*v\b"), mono = Regex.IsMatch(seg, @"\bmono(phasee?s?)?\b|\b230\s*v\b");

            // Alimentation : « tableau mono », « abonnement 9 kVA », « 12 kVA tri »
            var kva = Regex.Match(seg, @"(\d+(?:\.\d+)?)\s*kva\b");
            bool entete = kva.Success || Regex.IsMatch(seg, @"\b(tableau|abonnement|compteur|branchement|alimentation|reseau)\b");
            if (entete)
            {
                if (kva.Success) { t.abonnement = Nombre(kva.Groups[1].Value); abonnementDonne = true; }
                if (tri) { t.tri = true; reseauDonne = true; } else if (mono) { t.tri = false; reseauDonne = true; }
                seg = Regex.Replace(seg, @"(\d+(?:\.\d+)?)\s*kva\b", " ");
            }

            var trouve = motsCles.FirstOrDefault(m => Regex.IsMatch(seg, $@"\b{Regex.Escape(m.mot)}s?\b"));
            var puissance = Regex.Match(seg, @"(\d+(?:\.\d+)?)\s*(kw|w)\b");
            var longueur = Regex.Match(seg, @"(\d+(?:\.\d+)?)\s*m(etres?)?\b");
            ElecType? ty = trouve.type;
            if (ty == null)
            {
                if (!puissance.Success) { if (!entete) ignores.Add(brut.Trim()); continue; }
                ty = type("autre");
            }

            double? p = puissance.Success ? Nombre(puissance.Groups[1].Value) * (puissance.Groups[2].Value == "kw" ? 1000 : 1) : null;
            string reste = Regex.Replace(seg, @"(\d+(?:\.\d+)?)\s*(kw|w|m(etres?)?|a|v|mm2|l|litres?)\b", " ");
            var nb = Regex.Match(reste, @"\b(\d+)\b");
            int n = nb.Success ? Math.Clamp(int.Parse(nb.Groups[1].Value, CultureInfo.InvariantCulture), 1, 60) : 1;
            bool enCircuits = Regex.IsMatch(seg, @"\bcircuits?\b");

            int circuits = n;
            double parCircuit = p ?? ty.puissance;
            string label = ty.label;
            if (ty.id == "prises" && !enCircuits)
            {
                circuits = (int)Math.Ceiling(n / 12.0);
                if (nb.Success) c.hypotheses.Add($"{n} prises : {circuits} circuit(s) de 12 socles au plus, en 2,5 mm².");
            }
            else if (ty.id == "eclairage" && !enCircuits)
            {
                circuits = (int)Math.Ceiling(n / 8.0);
                if (nb.Success) c.hypotheses.Add($"{n} points lumineux : {circuits} circuit(s) de 8 points au plus.");
            }
            else if (ty.id == "chauffage" && !enCircuits)
            {
                double total = n * parCircuit;
                circuits = (int)Math.Ceiling(total / 4500 - 1e-9);
                parCircuit = total / circuits;
                c.hypotheses.Add($"Chauffage électrique : {Fmt.n(total, 0)} W répartis sur {circuits} circuit(s) de 4 500 W au plus.");
            }
            if (ty.id == "autre") label = Etiquette(brut);
            if (ty.id == "moteur") label = char.ToUpperInvariant(trouve.mot[0]) + trouve.mot[1..];   // « Pompe », « Ventilateur »…
            if (p == null && ty.id != "prises" && ty.id != "eclairage")
                c.hypotheses.Add($"{ty.label} : puissance non donnée, {Fmt.n(ty.puissance, 0)} W pris par défaut.");
            if (p != null && (ty.id == "pac" || ty.id == "clim"))
                c.hypotheses.Add($"{ty.label} : {Fmt.n(p.Value / 1000)} kW pris comme puissance électrique absorbée (côté sécurité). Mettre la valeur de la plaque signalétique.");
            if (ty.id == "chauffeeau" && seg.Contains(" ballon")) c.hypotheses.Add("Ballon : compté comme un chauffe-eau électrique.");
            if (tri) t.tri = true;

            for (int k = 0; k < circuits; k++)
                t.circuits.Add(new ElecCircuit { type = ty.id, label = circuits > 1 ? $"{label} {k + 1}" : label, puissance = parCircuit, tri = tri,
                                                 longueur = longueur.Success ? Nombre(longueur.Groups[1].Value) : 15 });
            c.lignes.Add($"{circuits} × {label} : {Fmt.n(parCircuit, 0)} W{(tri ? " en triphasé" : "")}");
        }

        if (t.circuits.Count == 0)
            throw new ArgumentException("Je n'ai reconnu aucun circuit. Exemple : « tableau mono 9 kVA, chaudière, 2 circulateurs, 8 prises, éclairage ».");
        // Deux circuits du même nom : on les numérote
        foreach (var memes in t.circuits.GroupBy(x => x.label).Where(g => g.Count() > 1 && !char.IsDigit(g.Key[^1])))
        {
            int k = 1;
            foreach (var x in memes) x.label = $"{x.label} {k++}";
        }
        if (!reseauDonne && !t.tri) c.hypotheses.Add("Alimentation monophasée 230 V.");
        if (!abonnementDonne)
        {
            t.abonnement = t.tri ? 12 : 9;
            c.hypotheses.Add($"Abonnement de {Fmt.n(t.abonnement, 0)} kVA pris par défaut.");
            c.questions.Add("Quelle est la puissance de l'abonnement (kVA) ?");
        }
        if (t.circuits.All(x => x.longueur == 15))
        {
            c.hypotheses.Add("Longueur de câble de 15 m pour chaque circuit.");
            c.questions.Add("Quelle est la longueur réelle des câbles les plus longs ?");
        }
        c.hypotheses = c.hypotheses.Distinct().ToList();
        if (ignores.Count > 0) c.questions.Add("Non compris : " + string.Join(" ; ", ignores.Select(x => $"« {x} »")));
        c.lignes.Insert(0, $"Tableau {(t.tri ? "triphasé 400 V" : "monophasé 230 V")}, abonnement {Fmt.n(t.abonnement, 0)} kVA");
        t.name = nom ?? $"Tableau électrique {(t.tri ? "triphasé" : "monophasé")} {Fmt.n(t.abonnement, 0)} kVA";
        return (t, c);
    }

    /// Nom d'un circuit non reconnu : le texte sans les chiffres ni les unités.
    static string Etiquette(string brut)
    {
        string s = Regex.Replace(brut, @"(\d+(?:\.\d+)?)\s*(kw|w|m|a|v)?\b", " ");
        s = Regex.Replace(s, @"\b(tri(phasee?s?)?|mono(phasee?s?)?|de|en|d)\b", " ");
        s = Regex.Replace(s, @"\s+", " ").Trim();
        return s.Length == 0 ? "Autre circuit" : char.ToUpperInvariant(s[0]) + s[1..];
    }

    // MARK: JSON

    public static JsonObject toJson(ElecTableau t) => new()
    {
        ["name"] = t.name, ["tri"] = t.tri, ["abonnement"] = t.abonnement, ["sectionAlim"] = t.sectionAlim, ["longueurAlim"] = t.longueurAlim,
        ["neuf"] = t.neuf, ["paratonnerre"] = t.paratonnerre, ["ligneAerienne"] = t.ligneAerienne, ["aq2"] = t.aq2, ["securitePersonnes"] = t.securitePersonnes, ["nk"] = t.nk,
        ["circuits"] = new JsonArray(t.circuits.Select(c => (JsonNode)new JsonObject
            { ["type"] = c.type, ["label"] = c.label, ["puissance"] = c.puissance, ["longueur"] = c.longueur, ["tri"] = c.tri,
              ["pieces"] = c.pieces, ["plaque"] = c.plaque, ["variateur"] = c.variateur, ["rdcdd"] = c.rdcdd, ["prises"] = c.prises }).ToArray()),
    };

    public static ElecTableau fromJson(JsonObject o)
    {
        static double D(JsonNode? n, double d) => n is JsonValue v && v.TryGetValue<double>(out var x) ? x : d;
        static bool B(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var x) && x;
        static string T(JsonNode? n, string d) => n is JsonValue v && v.TryGetValue<string>(out var x) ? x : d;
        static bool? NB(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var x) ? x : null;
        static double? ND(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var x) ? x : null;
        var t = new ElecTableau { name = T(o["name"], "Tableau électrique"), tri = B(o["tri"]), abonnement = D(o["abonnement"], 9), sectionAlim = D(o["sectionAlim"], 0), longueurAlim = D(o["longueurAlim"], 0),
                                  neuf = NB(o["neuf"]), paratonnerre = NB(o["paratonnerre"]), ligneAerienne = NB(o["ligneAerienne"]), aq2 = NB(o["aq2"]), securitePersonnes = NB(o["securitePersonnes"]), nk = ND(o["nk"]) };
        foreach (var n in o["circuits"] as JsonArray ?? [])
            if (n is JsonObject c)
                t.circuits.Add(new ElecCircuit { type = type(T(c["type"], "autre")).id, label = T(c["label"], ""), puissance = D(c["puissance"], 0), longueur = D(c["longueur"], 15), tri = B(c["tri"]),
                                                 pieces = T(c["pieces"], ""), plaque = B(c["plaque"]), variateur = NB(c["variateur"]), rdcdd = B(c["rdcdd"]), prises = ND(c["prises"]) is double np ? (int)np : null });
        return t;
    }

    public static JsonObject resultsJson(ElecResultats r) => new()
    {
        ["tri"] = r.tri, ["branchement"] = r.branchement, ["puissanceInstallee"] = r.puissanceInstallee,
        ["phases"] = new JsonArray(r.phases.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray()),
        ["constats"] = constatsJson(r.constats), ["parafoudre"] = r.parafoudre,
        ["modules"] = r.modules, ["modulesReserve"] = r.modulesReserve, ["rangees"] = r.rangees, ["modulesLibres"] = r.modulesLibres,
        ["alertes"] = new JsonArray(r.alertes.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray()),
        ["groupes"] = new JsonArray(r.groupes.Select(g => (JsonNode)new JsonObject
        {
            ["repere"] = g.repere, ["typeA"] = g.typeA, ["tetra"] = g.tetra, ["calibre"] = g.calibre,
            ["lignes"] = new JsonArray(g.lignes.Select(l => (JsonNode)new JsonObject
            {
                ["repere"] = l.repere, ["nom"] = nom(l), ["type"] = l.type.id, ["tri"] = l.circuit.tri, ["ib"] = l.ib, ["calibre"] = l.calibre, ["courbe"] = l.courbe,
                ["section"] = l.section, ["cable"] = l.cable, ["chute"] = l.chute, ["chuteMax"] = l.chuteMax, ["phase"] = l.phase, ["sectionAugmentee"] = l.sectionAugmentee,
            }).ToArray()),
        }).ToArray()),
    };
}
