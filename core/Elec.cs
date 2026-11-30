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
    /// Puissance de l'abonnement en kVA ; 0 = non dite (aucune valeur par défaut).
    public double abonnement;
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
    /// Motif quand le départ n'est pas dimensionné (« puissance non donnée », « au-delà du tableau 10-1F ») ; null sinon.
    public string? aCalculer;
}

/// Un interrupteur différentiel 30 mA et ses circuits.
public sealed class ElecGroupe
{
    public string repere = "";
    /// Type du différentiel : AC, A, F ou B.
    public string type = "AC";
    public bool typeA => type != "AC";
    public bool tetra;
    public double calibre;
    public List<ElecLigne> lignes = [];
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
        new("chauffeeau", "Chauffe-eau électrique", 3000, 1, 2.5, 20, false, 5, ["chauffe eau", "cumulus", "ballon electrique"]),
        new("chauffage", "Chauffage électrique", 2000, 1, 2.5, 20, false, 5, ["radiateur electrique", "radiateurs electriques", "convecteur", "chauffage electrique", "seche serviette", "seche serviettes", "panneau rayonnant", "panneaux rayonnants"]),
        new("plaque", "Plaque de cuisson", 7200, 1, 6, 32, true, 5, ["plaque", "table de cuisson", "table induction", "cuisiniere", "induction"]),
        new("four", "Four", 3000, 1, 2.5, 20, false, 5, ["four"]),
        new("lavelinge", "Lave-linge", 2500, 1, 2.5, 20, true, 5, ["lave linge", "machine a laver"]),
        new("lavevaisselle", "Lave-vaisselle", 2500, 1, 2.5, 20, false, 5, ["lave vaisselle"]),
        new("sechelinge", "Sèche-linge", 2800, 1, 2.5, 20, false, 5, ["seche linge"]),
        new("congelateur", "Congélateur / réfrigérateur", 300, 1, 2.5, 20, false, 5, ["congelateur", "refrigerateur", "frigo"]),
        new("volets", "Volets roulants", 500, 1, 1.5, 16, false, 5, ["volet"]),
        new("ve", "Borne de recharge VE", 7400, 1, 10, 40, true, 5, ["borne", "vehicule electrique", "irve", "wallbox", "ve", "recharge"]),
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
    public static double branchement(double kVA, bool tri) => kVA <= 0 ? 0 : Math.Ceiling((tri ? kVA * 5 / 3 : kVA * 5) / 5 - 1e-9) * 5;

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

        // Protection et section : tableau 10-1F seulement (Normes.dimensionner). Hors tableau ou sans puissance : « à calculer », rien n'est inventé.
        var lignes = new List<ElecLigne>();
        foreach (var c in t.circuits)
        {
            var ty = type(c.type);
            string usage = Normes.usageDe(ty.id);
            var l = new ElecLigne { circuit = c, type = ty, chuteMax = ty.chuteMax, courbe = ty.id == "moteur" ? "D" : "C" };
            l.ib = c.puissance > 0 ? courant(c.puissance, ty.cosPhi, c.tri) : 0;
            var (cal, sec, motif) = Normes.dimensionner(usage, c.tri, c.puissance > 0 ? c.puissance : null, l.ib, c.plaque);
            l.calibre = cal; l.section = sec; l.aCalculer = motif;
            if (motif != null) { l.courbe = ""; l.cable = "à calculer"; lignes.Add(l); continue; }
            l.chute = l.ib > 0 ? chute(c.longueur, l.ib, l.section, c.tri) : 0;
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

        r.groupes = Grouper(lignes, r.tri);
        int q = 1;
        for (int g = 0; g < r.groupes.Count; g++)
        {
            var gr = r.groupes[g];
            gr.repere = "ID" + (g + 1);
            foreach (var l in gr.lignes) l.repere = "Q" + q++;
            // Calibre (tableau 10-1G) : au moins l'AGCP, ou au moins 1 × ΣIn (chauffage, borne, chauffe-eau) + 0,5 × ΣIn (autres)
            double somme = gr.lignes.Sum(l => (Normes.chargeDirecte.Contains(Normes.usageDe(l.type.id)) ? 1 : 0.5) * l.calibre);
            double voulu = r.branchement > 0 ? Math.Min(r.branchement, somme) : somme;
            gr.calibre = calibresDifferentiel.Cast<double?>().FirstOrDefault(x => x >= voulu - 1e-9) ?? calibresDifferentiel[^1];
        }

        // Parafoudre (annexe 10A) : type 1 si paratonnerre ; type 2 si ligne aérienne et Nk > 25 en AQ2, ou si la sécurité des personnes en dépend
        if (t.paratonnerre == true) r.parafoudre = "1";
        else if (t.securitePersonnes == true || t.ligneAerienne == true && t.nk > 25 && t.aq2 == true) r.parafoudre = "2";

        // Modules : disjoncteur Ph+N 1 module, tétrapolaire 4 ; interrupteur différentiel 2 ou 4 ; parafoudre 2 ou 4 ; réserve de 20 %.
        r.modules = lignes.Sum(l => l.circuit.tri ? 4.0 : 1.0) + r.groupes.Count * (r.tri ? 4.0 : 2.0) + (r.parafoudre.Length > 0 ? (r.tri ? 4 : 2) : 0);
        r.modulesReserve = Math.Ceiling(r.modules * (1 + Normes.reserveMini / 100) - 1e-9);
        r.rangees = Math.Max(1, Math.Ceiling(r.modulesReserve / modulesParRangee));
        r.modulesLibres = r.rangees * modulesParRangee - r.modules;

        r.constats = Verificateur.verifier(Adaptateurs.depuis(t, r));
        double charge = r.phases.Count > 0 ? r.phases.Max() : 0;
        if (r.branchement > 0 && charge > r.branchement + 1e-9)
            r.alertes.Add($"Tous les circuits à pleine puissance : {Fmt.n(charge, 0)} A pour un branchement réglé à {Fmt.n(r.branchement, 0)} A. Vérifier le foisonnement (tout ne marche pas en même temps) ou l'abonnement.");
        return r;
    }

    /// Répartition sous les interrupteurs différentiels 30 mA (règles VX-DDR-001, 002, 005, 006 et VX-IRVE-001) :
    /// chaque borne a le sien (type A) ; plaque et lave-linge sous un type A ; PAC et clim à variateur sous un type F (B en triphasé) ;
    /// prises et éclairage répartis sous au moins 2 différentiels ; 8 circuits au plus ; au moins 2 différentiels en tout.
    static List<ElecGroupe> Grouper(List<ElecLigne> lignes, bool tri)
    {
        var groupes = new List<ElecGroupe>();
        string Exige(ElecLigne l)
        {
            string u = Normes.usageDe(l.type.id);
            if (Normes.typeFouB(u) && l.circuit.variateur == true) return l.circuit.tri ? "B" : "F";
            return Normes.typeAExige(u) ? "A" : "AC";
        }
        static bool Accepte(string groupe, string exige) => exige == "AC" ? groupe is "AC" or "A" : groupe == exige;
        ElecGroupe Nouveau(string type) { var g = new ElecGroupe { type = type, tetra = tri }; groupes.Add(g); return g; }

        foreach (var b in lignes.Where(l => l.type.id == "ve")) Nouveau("A").lignes.Add(b);
        var bornes = groupes.ToList();
        var reste = lignes.Where(l => l.type.id != "ve").ToList();
        int nA = reste.Count(l => Exige(l) == "A"), nAC = reste.Count(l => Exige(l) == "AC");
        for (int k = 0; k < (int)Math.Ceiling(nA / (double)Normes.circuitsParDdr); k++) Nouveau("A");
        int communs = groupes.Count - bornes.Count;
        for (int k = 0; k < Math.Max((int)Math.Ceiling(nAC / (double)Normes.circuitsParDdr), Normes.ddrMini - communs); k++) Nouveau("AC");

        // Les circuits exigeants d'abord, puis éclairage et prises (répartis), puis le reste
        int Ordre(ElecLigne l) => Exige(l) != "AC" ? 0 : l.type.id == "eclairage" ? 1 : l.type.id == "prises" ? 2 : 3;
        foreach (var l in reste.OrderBy(Ordre))
        {
            string ex = Exige(l);
            var g = groupes.Where(g => !bornes.Contains(g) && Accepte(g.type, ex) && g.lignes.Count < Normes.circuitsParDdr)
                           .OrderBy(g => g.lignes.Count(x => x.type.id == l.type.id)).ThenBy(g => g.type == "AC" ? 0 : 1).ThenBy(g => g.lignes.Count).FirstOrDefault()
                    ?? Nouveau(ex);
            g.lignes.Add(l);
        }
        // Différentiels restés vides : retirés, sauf s'il faut les garder pour en avoir 2 (VX-DDR-001 ; ils servent alors de réserve)
        foreach (var vide in groupes.Where(g => g.lignes.Count == 0).ToList())
            if (groupes.Count > Normes.ddrMini) groupes.Remove(vide);
        // Ordre du tableau : AC, A, F, B, puis les bornes ; l'ordre des circuits garde celui de la saisie
        var rang = lignes.Select((l, i) => (l, i)).ToDictionary(x => x.l, x => x.i);
        foreach (var g in groupes) g.lignes = g.lignes.OrderBy(l => rang[l]).ToList();
        return groupes.OrderBy(g => bornes.Contains(g) ? 9 : g.type switch { "AC" => 0, "A" => 1, "F" => 2, _ => 3 }).ToList();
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
        "NF C 15-100-10 (août 2024), tableau 10-1F (sections et calibres des circuits)",
        "NF C 15-100-10 (août 2024), art. 10.1.7.7.3 et tableau 10-1G (interrupteurs différentiels)",
        "NF C 15-100-7-722 (août 2024) (borne de recharge)",
        "NF C 15-100-10 (août 2024), annexe 10A (parafoudre) ; art. 10.1.8.2 (contenu du schéma)",
        "Règles vérifiées et leurs sources : core/Elec/Regles.cs (docs/elec/nf-c-15-100-regles-virex.md)",
    ];
    public static readonly List<string> limits =
    [
        "Schéma de principe : à faire valider par un électricien qualifié avant tout travail",
        "Logement seulement ; câbles en cuivre ; départs du tableau 10-1F seulement, les autres sont « à calculer »",
        "Pas de puissance par défaut : un départ sans puissance (ou sans plaque signalétique pour une PAC) est « à calculer »",
        "Chute de tension pour information, sans seuil ; pas de calcul de courant de court-circuit ni de sélectivité ; foisonnement non calculé",
    ];

    public static CalcResult note(ElecTableau t)
    {
        if (t.circuits.Count == 0) return CalcResult.failure("Ajoute au moins un circuit.");
        if (t.abonnement < 0) return CalcResult.failure("La puissance de l'abonnement ne peut pas être négative.");
        if (t.circuits.Any(c => c.puissance < 0 || !(c.longueur >= 0))) return CalcResult.failure("Une puissance ou une longueur est négative.");
        var x = compute(t);
        var lignes = x.lignes.ToList();
        var dimensionnes = lignes.Where(l => l.aCalculer == null && l.ib > 0).ToList();
        var pire = dimensionnes.OrderByDescending(l => l.chute).FirstOrDefault() ?? lignes[0];
        double charge = x.phases.Max();
        var r = new CalcResult();
        r.keyResults =
        [
            new KeyResult("Circuits", Fmt.n(lignes.Count, 0), $"sur {Fmt.n(x.groupes.Count, 0)} différentiel(s) 30 mA", highlight: true),
            new KeyResult("Puissance installée", Fmt.n(x.puissanceInstallee / 1000, 1), "kW"),
            x.branchement > 0 ? new KeyResult("Disjoncteur de branchement", Fmt.n(x.branchement, 0), x.tri ? "A par phase (triphasé 400 V)" : "A (monophasé 230 V)")
                              : new KeyResult("Disjoncteur de branchement", "à préciser", "abonnement non dit"),
            new KeyResult("Tableau", Fmt.n(x.rangees, 0), $"rangée(s) de {Fmt.n(modulesParRangee, 0)} modules ({Fmt.n(x.modules, 0)} occupés)"),
        ];
        r.checks =
        [
            checkGE("Réserve du tableau", x.modulesLibres / Math.Max(x.modules, 1) * 100, Normes.reserveMini, unit: "%", decimals: 0),
            new Check(x.tri ? "Courant de la phase la plus chargée, tout en marche" : "Courant total, tout en marche", Fmt.u(charge, "A", 0), x.branchement > 0 ? "≤ " + Fmt.u(x.branchement, "A", 0) : "abonnement non dit",
                      x.branchement <= 0 || charge <= x.branchement ? Status.ok : Status.warning),
        ];
        r.checks.Add(ControleRegles(x.constats));
        if (lignes.Any(l => l.aCalculer != null))
            r.checks.Add(new Check("Départs à calculer", Fmt.n(lignes.Count(l => l.aCalculer != null), 0), "0", Status.warning));

        var e = pire;
        bool tri = e.circuit.tri;
        r.steps = pire.aCalculer != null || pire.ib <= 0 ? [] :
        [
            new Step($"Courant d'emploi ({e.repere} {nom(e)})", tri ? "IB = P / (√3 × U × cos φ)" : "IB = P / (U × cos φ)",
                     tri ? $"IB = {Fmt.n(e.circuit.puissance, 0)} / (1,732 × 400 × {Fmt.n(e.type.cosPhi)})" : $"IB = {Fmt.n(e.circuit.puissance, 0)} / (230 × {Fmt.n(e.type.cosPhi)})", $"IB = {Fmt.n(e.ib, 2)} A"),
            new Step("Disjoncteur et section (tableau 10-1F)", "In ≥ IB ; section de la ligne du tableau pour cet usage", $"In = {Fmt.n(e.calibre, 0)} A", $"S = {S(e.section)} mm²"),
            new Step("Chute de tension, pour information (k = 2 en mono, √3 en tri)", "ΔU % = k × ρ1 × L × IB / S / U × 100",
                     $"ΔU = {(tri ? "1,732" : "2")} × 0,0225 × {Fmt.n(e.circuit.longueur)} × {Fmt.n(e.ib, 2)} / {S(e.section)} / {(tri ? 400 : 230)} × 100", $"ΔU = {Fmt.n(e.chute, 2)} %"),
            new Step("Modules et rangées", "N = ⌈1,2 × modules⌉ ; rangées = ⌈N / modules par rangée⌉",
                     $"N = ⌈1,2 × {Fmt.n(x.modules, 0)}⌉ = {Fmt.n(x.modulesReserve, 0)} ; ⌈{Fmt.n(x.modulesReserve, 0)} / {Fmt.n(modulesParRangee, 0)}⌉", $"{Fmt.n(x.rangees, 0)} rangée(s)"),
        ];

        var entetes = new List<string> { "Repère", "Circuit", "Pièces", "Puissance", "IB", "Disjoncteur", "Câble", "Longueur", "Chute", "Différentiel" };
        if (x.tri) entetes.Add("Phase");
        var rows = new List<List<string>>();
        foreach (var g in x.groupes)
            foreach (var l in g.lignes)
            {
                bool ok = l.aCalculer == null;
                var row = new List<string> { l.repere, nom(l), l.circuit.pieces.Length > 0 ? l.circuit.pieces : "à préciser", l.circuit.puissance > 0 ? Fmt.u(l.circuit.puissance, "W", 0) : "—",
                    l.ib > 0 ? Fmt.u(l.ib, "A", 1) : "—", ok ? $"{Fmt.n(l.calibre, 0)} A courbe {l.courbe}" : "à calculer (" + l.aCalculer + ")",
                    ok ? l.cable + " mm²" : "à calculer", Fmt.u(l.circuit.longueur, "m", 0), ok && l.ib > 0 ? Fmt.u(l.chute, "%", 1) : "—", g.repere };
                if (x.tri) row.Add(l.phase);
                rows.Add(row);
            }
        r.tables.Add(new ResultTable("Circuits", entetes, rows));
        r.tables.Add(new ResultTable("Interrupteurs différentiels 30 mA", ["Repère", "Type", "Calibre", "Pôles", "Circuits"],
            x.groupes.Select(g => new List<string> { g.repere, "Type " + g.type, Fmt.u(g.calibre, "A", 0), g.tetra ? "4 (tétrapolaire)" : "2 (bipolaire)",
                string.Join(", ", g.lignes.Select(l => l.repere)) }).ToList()));
        if (x.tri)
            r.tables.Add(new ResultTable("Équilibrage des phases (tout en marche)", ["Phase", "Courant"],
                x.phases.Select((i, k) => new List<string> { "L" + (k + 1), Fmt.u(i, "A", 1) }).ToList()));

        if (x.constats.Count > 0) r.tables.Add(TableConstats(x.constats));
        r.notes.AddRange(x.alertes);
        foreach (var l in lignes.Where(l => l.aCalculer != null))
            r.notes.Add($"{l.repere} {nom(l)} : à calculer ({l.aCalculer}). Virex ne dimensionne que les départs du tableau 10-1F, avec une puissance connue.");
        if (x.groupes.Any(g => g.lignes.Any(l => l.type.id == "ve")))
            r.notes.Add("Borne de recharge en mode 3 : son différentiel de type A doit être complété par un dispositif 6 mA continu (RDC-DD), souvent intégré à la borne ; sinon un différentiel de type B.");
        r.notes.Add("Chute de tension donnée pour information : les seuils de la partie 1 de la norme n'ont pas été vérifiés.");
        r.notes.Add("Disjoncteurs courbe C, courbe D pour les moteurs (courant de démarrage, conseil de fabricant).");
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
            // « pas de clim », « sans VMC » : rien à ajouter (audit B2)
            if (Regex.IsMatch(seg, @"^\s*(pas d|pas de|sans|aucun|aucune|ni)\b")) { c.hypotheses.Add($"« {brut.Trim()} » : rien ajouté (négation)."); continue; }
            // Ballon tampon ou ballon d'ECS chauffé par la chaudière : pas un circuit électrique (audit B3)
            if (Regex.IsMatch(seg, @"\b(tampon|ballon)\b") && !Regex.IsMatch(seg, @"\b(electrique|cumulus|chauffe eau|resistance)\b"))
            { c.questions.Add($"« {brut.Trim()} » : pas de circuit électrique compté. Dire s'il a une résistance électrique (puissance)."); continue; }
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

            // « PAC 4 kW plaque » : le mot « plaque » parle alors de la plaque signalétique, pas d'une plaque de cuisson
            bool machine = Regex.IsMatch(seg, @"\b(pac|pompes? a chaleur|clim\w*|split|compresseur)\b");
            var trouve = motsCles.FirstOrDefault(m => !(machine && m.type.id == "plaque") && Regex.IsMatch(seg, $@"\b{Regex.Escape(m.mot)}s?\b"));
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
            double parCircuit = p ?? 0;   // aucune puissance par défaut : sans elle, le départ est « à calculer »
            string usage = Electrique.Normes.usageDe(ty.id);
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
            else if (ty.id == "chauffage" && !enCircuits && p != null)
            {
                double total = n * parCircuit;
                circuits = (int)Math.Ceiling(total / 4500 - 1e-9);
                parCircuit = total / circuits;
                c.hypotheses.Add($"Chauffage électrique : {Fmt.n(total, 0)} W répartis sur {circuits} circuit(s) de 4 500 W au plus.");
            }
            if (ty.id == "autre") label = Etiquette(brut);
            if (ty.id == "moteur") label = char.ToUpperInvariant(trouve.mot[0]) + trouve.mot[1..];   // « Pompe », « Ventilateur »…
            if (ty.id == "chauffage" && p == null) circuits = 1;
            bool plaque = Regex.IsMatch(seg, @"\b(plaque|absorbee|signaletique)\b");
            bool? variateur = Regex.IsMatch(seg, @"\b(inverter|variateur|vitesse variable)\b") ? true : null;
            if (p == null && !Electrique.Normes.ligneFixe(usage))
                c.questions.Add($"{ty.label} : puissance non donnée, départ à calculer. Quelle est sa puissance ?");
            if (Electrique.Normes.plaqueSignaletique.Contains(usage) && p != null && !plaque)
                c.questions.Add($"{ty.label} : {Fmt.n(p.Value / 1000)} kW, est-ce la puissance absorbée de la plaque signalétique ? Sans elle, le départ est à calculer (écrire « {Fmt.n(p.Value / 1000)} kW plaque »).");
            string pieces = Pieces(seg);
            bool rdc = Regex.IsMatch(seg, @"\b(rdc dd|rdcdd|rdc|6 ma)\b");
            if (tri) t.tri = true;

            for (int k = 0; k < circuits; k++)
                t.circuits.Add(new ElecCircuit { type = ty.id, label = circuits > 1 ? $"{label} {k + 1}" : label, puissance = parCircuit, tri = tri,
                                                 longueur = longueur.Success ? Nombre(longueur.Groups[1].Value) : 15, pieces = pieces, plaque = plaque, variateur = variateur, rdcdd = rdc,
                                                 prises = ty.id == "prises" && nb.Success && !enCircuits ? (int)Math.Ceiling(n / (double)circuits) : null });
            c.lignes.Add($"{circuits} × {label}{(parCircuit > 0 ? $" : {Fmt.n(parCircuit, 0)} W" : "")}{(tri ? " en triphasé" : "")}{(pieces.Length > 0 ? " (" + pieces + ")" : "")}");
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
        if (!abonnementDonne) c.questions.Add("Quelle est la puissance de l'abonnement (kVA) ? Sans elle, le disjoncteur de branchement n'est pas réglé.");
        if (t.circuits.Any(x => x.pieces.Length == 0)) c.questions.Add("Quelles pièces dessert chaque circuit ? Le schéma doit les donner (ex. « prises cuisine »).");
        if (t.circuits.All(x => x.longueur == 15))
        {
            c.hypotheses.Add("Longueur de câble de 15 m pour chaque circuit.");
            c.questions.Add("Quelle est la longueur réelle des câbles les plus longs ?");
        }
        c.hypotheses = c.hypotheses.Distinct().ToList();
        if (ignores.Count > 0) c.questions.Add("Non compris : " + string.Join(" ; ", ignores.Select(x => $"« {x} »")));
        string abo = t.abonnement > 0 ? $"{Fmt.n(t.abonnement, 0)} kVA" : "";
        c.lignes.Insert(0, $"Tableau {(t.tri ? "triphasé 400 V" : "monophasé 230 V")}{(abo.Length > 0 ? ", abonnement " + abo : ", abonnement non dit")}");
        t.name = nom ?? $"Tableau électrique {(t.tri ? "triphasé" : "monophasé")}{(abo.Length > 0 ? " " + abo : "")}";
        return (t, c);
    }

    /// Pièces nommées dans un morceau de texte (« prises cuisine et séjour »), pour le schéma (art. 10.1.8.2).
    static string Pieces(string seg)
    {
        var mots = new (string m, string nom)[] { ("cuisine", "Cuisine"), ("sejour", "Séjour"), ("salon", "Salon"), ("salle a manger", "Salle à manger"), ("chambres", "Chambres"),
            ("chambre", "Chambre"), ("salle de bains?", "Salle de bain"), ("sdb", "Salle de bain"), ("wc", "WC"), ("garage", "Garage"), ("chaufferie", "Chaufferie"), ("local technique", "Local technique"), ("cellier", "Cellier"),
            ("buanderie", "Buanderie"), ("entree", "Entrée"), ("couloir", "Couloir"), ("bureau", "Bureau"), ("exterieur", "Extérieur"), ("jardin", "Jardin"), ("grenier", "Grenier"), ("cave", "Cave") };
        var l = new List<string>();
        foreach (var (m, n) in mots) if (Regex.IsMatch(seg, $@"\b{m}\b") && !l.Contains(n) && !(n == "Chambre" && l.Contains("Chambres"))) l.Add(n);
        return string.Join(", ", l);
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
        var t = new ElecTableau { name = T(o["name"], "Tableau électrique"), tri = B(o["tri"]), abonnement = D(o["abonnement"], 0), sectionAlim = D(o["sectionAlim"], 0), longueurAlim = D(o["longueurAlim"], 0),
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
            ["repere"] = g.repere, ["typeA"] = g.typeA, ["type"] = g.type, ["tetra"] = g.tetra, ["calibre"] = g.calibre,
            ["lignes"] = new JsonArray(g.lignes.Select(l => (JsonNode)new JsonObject
            {
                ["repere"] = l.repere, ["nom"] = nom(l), ["type"] = l.type.id, ["tri"] = l.circuit.tri, ["ib"] = l.ib, ["calibre"] = l.calibre, ["courbe"] = l.courbe,
                ["section"] = l.section, ["cable"] = l.cable, ["chute"] = l.chute, ["chuteMax"] = l.chuteMax, ["phase"] = l.phase, ["sectionAugmentee"] = l.sectionAugmentee, ["aCalculer"] = l.aCalculer,
            }).ToArray()),
        }).ToArray()),
    };
}
