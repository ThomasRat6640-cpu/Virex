// Vérificateur électrique : applique les règles de core/Elec/Regles.cs à une installation de logement, quelle que soit son origine
// (unifilaire décrit, tableau réalisé, câblage de chaufferie). Rend des constats : règle, gravité, repère, message, source.
// Une donnée absente ne déclenche jamais d'erreur : elle donne « contrôle impossible » et dit ce qui manque.
namespace Virex.Core.Electrique;

public enum Local { Logement, Tertiaire, Chaufferie, LocalFroid }

public sealed class Agcp
{
    public double calibre;
    /// Sensibilité en mA (0 = inconnue) et type (« S », « G », vide = inconnu).
    public double sensibilite;
    public string type = "";
    /// Section (mm²) et longueur (m) de la liaison AGCP → tableau ; 0 = inconnue.
    public double sectionAlim, longueurAlim;
}

public sealed class Ddr
{
    public string repere = "";
    public double calibre, sensibilite;
    /// AC, A, F, B (vide = inconnu).
    public string type = "";
}

public sealed class Circuit
{
    public string repere = "";
    /// Usage : eclairage, prises, specialise, chauffeeau, volets, vmc, plaque, convecteur, plancher, irve, pac, clim, moteur, autre…
    public string usage = "autre";
    public string application = "";
    /// Pièces desservies (vide = non dit).
    public string pieces = "";
    /// Puissance absorbée en W (null = inconnue). `plaque` : elle vient de la plaque signalétique.
    public double? puissance;
    public bool plaque;
    public bool tri;
    public double calibre, section;
    public string courbe = "";
    /// Repère du différentiel en tête (vide = aucun).
    public string ddr = "";
    /// Nombre de socles (circuits de prises), null = inconnu.
    public int? prises;
    /// Borne : mode de charge (« 1 », « 2 », « 3 », vide = inconnu), RDC-DD 6 mA présent.
    public string mode = "";
    /// RDC-DD 6 mA présent (souvent intégré à la borne) ; null = non dit.
    public bool? rdcdd;
    /// Moteur à variateur de vitesse (PAC, clim, piscine) : null = inconnu.
    public bool? variateur;
    /// Méthode de référence de pose (A1, B1…) et facteur de correction K ; vide = non dit.
    public string pose = "";
    public double k = 1;
    /// Circuit du parafoudre (seule exception au 30 mA).
    public bool parafoudre;
    /// Départ que Virex n'a pas dimensionné, avec le motif (« puissance non donnée », « au-delà du tableau 10-1F ») ; null sinon.
    public string? aCalculer;
}

public sealed class Installation
{
    public Local local = Local.Logement;
    /// Raccordement neuf (après 2009) ; null = non dit.
    public bool? neuf;
    public bool tri;
    public double abonnement;
    public Agcp agcp = new();
    public List<Ddr> ddrs = [];
    public List<Circuit> circuits = [];
    // Parafoudre : données de l'annexe 10A (null = non dit)
    public bool? paratonnerre, ligneAerienne, aq2, securitePersonnes, analyseRisque;
    public double? nk;
    /// Parafoudre posé : vide = aucun, « 1 » ou « 2 ».
    public string parafoudre = "";
    /// Modules occupés et modules du coffret ; 0 = inconnus.
    public double modules, modulesCoffret;
    /// Tableau relevé tel que posé : la puissance des circuits n'est pas connue, on ne la demande pas (VX-PUI-001 ne s'applique pas).
    public bool releve;
}

public sealed record Constat(string Regle, Gravite Gravite, string Repere, string Message, string Source, bool ACalculer = false);

public static class Verificateur
{

    public static List<Constat> verifier(Installation x)
    {
        var o = new List<Constat>();
        void C(string id, string rep, string msg, bool aCalculer = false) { var r = Regles.get(id); o.Add(new Constat(id, aCalculer ? Gravite.ControleImpossible : r.Gravite, rep, msg, r.Source, aCalculer)); }
        void Impossible(string id, string rep, string msg) { var r = Regles.get(id); o.Add(new Constat(id, Gravite.ControleImpossible, rep, msg, r.Source)); }

        if (x.local != Local.Logement)
        {
            C("VX-DOM-001", "", $"{x.local switch { Local.Tertiaire => "Tertiaire", Local.Chaufferie => "Chaufferie", _ => "Local froid" }} : non couvert. Virex ne vérifie que le logement.");
            return o;
        }
        Branchement(x, C, Impossible);
        Circuits(x, C, Impossible);
        Differentiels(x, C, Impossible);
        Parafoudre(x, C, Impossible);
        Schema(x, C, Impossible);
        return o.OrderBy(c => c.Gravite).ThenBy(c => c.Regle, StringComparer.Ordinal).ToList();
    }

    // MARK: Branchement

    static void Branchement(Installation x, Action<string, string, string, bool> C, Action<string, string, string> I)
    {
        double kva = x.abonnement;
        if (kva > 36) C("VX-ABT-001", "AGCP", $"{Fmt.n(kva, 0)} kVA : au-delà de 36 kVA (branchement à puissance surveillée), non couvert.", true);
        else if (!x.tri && kva > 12)
        {
            if (kva > 18) C("VX-ABT-001", "AGCP", $"{Fmt.n(kva, 0)} kVA en monophasé : pas de raccordement monophasé au-delà de 12 kVA ; passer en triphasé.", false);
            else if (x.neuf == true) C("VX-ABT-001", "AGCP", $"{Fmt.n(kva, 0)} kVA en monophasé : un raccordement neuf est limité à 12 kVA ; passer en triphasé.", false);
            else if (x.neuf == null) I("VX-ABT-001", "AGCP", $"{Fmt.n(kva, 0)} kVA en monophasé : possible seulement pour un site raccordé avant 2009. Date du raccordement non dite.");
        }
        if (kva > 0 && kva <= 36 && x.agcp.calibre > 0)
        {
            double attendu = x.tri ? Math.Round(kva / 0.6) : Math.Round(kva / 0.2);
            if (Math.Abs(x.agcp.calibre - attendu) > 0.5)
                C("VX-ABT-002", "AGCP", $"AGCP réglé à {Fmt.n(x.agcp.calibre, 0)} A pour {Fmt.n(kva, 0)} kVA {(x.tri ? "triphasé" : "monophasé")} : réglage usuel {Fmt.n(attendu, 0)} A (le contrat peut être plus bas que le réglage).", false);
        }
        if (x.neuf == true)
        {
            if (x.agcp.sensibilite == 0 || x.agcp.type.Length == 0) I("VX-AGCP-001", "AGCP", "Sensibilité ou type de l'AGCP non dit : 500 mA type S attendu en raccordement neuf.");
            else if (x.agcp.sensibilite != 500 || x.agcp.type.ToUpperInvariant() != "S")
                C("VX-AGCP-001", "AGCP", $"AGCP {Fmt.n(x.agcp.sensibilite, 0)} mA type {x.agcp.type} : un raccordement neuf demande 500 mA type S.", false);
        }
        // Liaison AGCP → tableau
        double cal = x.agcp.calibre, s = x.agcp.sectionAlim;
        double? mini = cal <= 0 ? null : cal <= 45 ? 10 : cal <= 60 ? 16 : cal <= 90 ? 25 : null;
        if (cal > 0 && s > 0)
        {
            if (mini == null) C("VX-SEC-003", "Alimentation du tableau", $"AGCP {Fmt.n(cal, 0)} A : hors du tableau 10-1D, section à calculer.", true);
            else if (s < mini) C("VX-SEC-003", "Alimentation du tableau", $"AGCP {Fmt.n(cal, 0)} A avec {Fmt.n(s)} mm² : il faut au moins {Fmt.n(mini.Value)} mm².", false);
        }
        else if (cal > 0) I("VX-SEC-003", "Alimentation du tableau", "Section de la liaison AGCP → tableau non dite.");
        if (cal > 0 && s > 0 && x.agcp.longueurAlim > 0 && LongueurMax(s, cal, x.tri) is { } lmax && x.agcp.longueurAlim > lmax)
            C("VX-CDT-001", "Alimentation du tableau", $"{Fmt.n(x.agcp.longueurAlim, 0)} m en {Fmt.n(s)} mm² à {Fmt.n(cal, 0)} A : plus de 2 % de chute (au plus {Fmt.n(lmax, 0)} m).", false);
    }

    /// Tableau 10-1E (2 % de chute) ; null si la case n'existe pas.
    static double? LongueurMax(double section, double agcp, bool tri)
    {
        var t = new Dictionary<double, Dictionary<double, double>>
        {
            [10] = new() { [30] = 33, [45] = 22 },
            [16] = new() { [30] = 53, [45] = 36, [60] = 27 },
            [25] = new() { [30] = 83, [45] = 56, [60] = 42, [90] = 28 },
        };
        if (!t.TryGetValue(section, out var l) || !l.TryGetValue(agcp, out var m)) return null;
        return tri && agcp is 30 or 60 ? 2 * m : m;
    }

    // MARK: Circuits (tableau 10-1F)


    static void Circuits(Installation x, Action<string, string, string, bool> C, Action<string, string, string> I)
    {
        foreach (var c in x.circuits.Where(c => !c.parafoudre))
        {
            string r = c.repere;
            if (c.aCalculer != null)
            {
                C(c.aCalculer.Contains("tableau") ? "VX-SEC-006" : "VX-PUI-001", r, $"{Nom(c)} : {c.aCalculer}, départ à calculer.", true);
                continue;
            }
            bool plaqueSig = Normes.plaqueSignaletique.Contains(c.usage);
            if (c.puissance is not > 0 && x.releve && c.usage is "convecteur" or "chauffage" or "plancher")
            { I("VX-SEC-005", r, $"{Nom(c)} : puissance non relevée, section du chauffage non vérifiée."); continue; }
            if (c.puissance is not > 0 && !x.releve && !Normes.ligneFixe(c.usage))
            { C("VX-PUI-001", r, $"{Nom(c)} : puissance non donnée, départ à calculer.", true); continue; }
            if (plaqueSig && !c.plaque && !x.releve) { C("VX-PUI-001", r, $"{Nom(c)} : puissance de la plaque signalétique non donnée, départ à calculer.", true); continue; }
            if (c.calibre <= 0 || c.section <= 0) continue;   // le contenu du schéma (VX-SCH-001) le signale

            // Plaque de cuisson
            if (c.usage == "plaque")
            {
                (double s, double i) = c.tri ? (2.5, 20.0) : (6.0, 32.0);
                if (c.section < s || c.calibre > i) C("VX-SEC-002", r, $"Plaque {(c.tri ? "triphasée" : "monophasée")} en {Fmt.n(c.section)} mm² / {Fmt.n(c.calibre, 0)} A : il faut {Fmt.n(s)} mm² et {Fmt.n(i, 0)} A au plus.", false);
                continue;
            }
            // Convecteurs et plancher : la puissance fixe la section
            if (c.usage is "convecteur" or "chauffage" or "plancher")
            {
                var lignes = c.usage == "plancher" ? Normes.plancher : Normes.convecteurs;
                var l = lignes.FirstOrDefault(z => c.puissance <= z.Item1 + 1e-9);
                if (l == default) { C("VX-SEC-006", r, $"{Nom(c)} : {Fmt.n(c.puissance!.Value, 0)} W dépasse le tableau 10-1F, départ à calculer.", true); continue; }
                if (c.section < l.Item2 || c.calibre > l.Item3)
                    C("VX-SEC-005", r, $"{Nom(c)} {Fmt.n(c.puissance!.Value, 0)} W en {Fmt.n(c.section)} mm² / {Fmt.n(c.calibre, 0)} A : il faut {Fmt.n(l.Item2)} mm² et {Fmt.n(l.Item3, 0)} A au plus.", false);
                continue;
            }
            // Borne de recharge : 16 A → 2,5 / 20 ; 32 A → 10 / 40
            if (c.usage == "irve")
            {
                double? s = c.calibre <= 20 ? 2.5 : c.calibre <= 40 ? 10 : null;
                string id = c.tri ? "VX-IRVE-003" : "VX-SEC-001";
                if (s == null) C("VX-SEC-006", r, $"Borne {Fmt.n(c.calibre, 0)} A : hors du tableau 10-1F, départ à calculer.", true);
                else if (c.section < s) C(id, r, $"Borne en {Fmt.n(c.section)} mm² / {Fmt.n(c.calibre, 0)} A : il faut au moins {Fmt.n(s.Value)} mm².", false);
                continue;
            }
            // Prises : 16 A → 1,5 mm², 8 socles ; 20 A → 2,5 mm², 12 socles
            if (c.usage == "prises")
            {
                if (c.calibre > 20) C("VX-SEC-001", r, $"{Nom(c)} : {Fmt.n(c.calibre, 0)} A sur un circuit de prises, 20 A au plus.", false);
                else if (c.section < (c.calibre <= 16 ? 1.5 : 2.5)) C("VX-SEC-001", r, $"{Nom(c)} : {Fmt.n(c.calibre, 0)} A en {Fmt.n(c.section)} mm², il faut {(c.calibre <= 16 ? "1,5" : "2,5")} mm².", false);
                int max = Normes.prisesMax(c.calibre);
                if (c.prises is int n && n > max) C("VX-SEC-004", r, $"{Nom(c)} : {n} prises sur un circuit {Fmt.n(c.calibre, 0)} A, {max} au plus.", false);
                continue;
            }
            double calMax = Normes.calibreMax(c.usage);
            if (c.calibre > calMax)
            {
                if (calMax == 32) C("VX-SEC-006", r, $"{Nom(c)} : {Fmt.n(c.calibre, 0)} A dépasse le tableau 10-1F, départ à calculer.", true);
                else C("VX-SEC-001", r, $"{Nom(c)} : {Fmt.n(c.calibre, 0)} A, {Fmt.n(calMax, 0)} A au plus pour cet usage.", false);
                continue;
            }
            if (Normes.sectionAutres(c.calibre) is double mini && c.section < mini)
                C("VX-SEC-001", r, $"{Nom(c)} : {Fmt.n(c.calibre, 0)} A en {Fmt.n(c.section)} mm², il faut au moins {Fmt.n(mini)} mm².", false);
        }

        // Courant admissible : seulement la méthode A1 (triphasé, PVC, 3 conducteurs chargés) a été lue
        var a1 = new Dictionary<double, double> { [1.5] = 13.5, [2.5] = 18, [4] = 24, [6] = 31, [10] = 42, [16] = 56, [25] = 73, [35] = 89, [50] = 108, [70] = 136, [95] = 164 };
        foreach (var c in x.circuits.Where(c => c.pose.Length > 0 && c.calibre > 0 && c.section > 0))
        {
            if (c.pose.ToUpperInvariant() == "A1" && c.tri && a1.TryGetValue(c.section, out var iz))
            {
                if (c.calibre > iz * c.k + 1e-9) C("VX-IZ-001", c.repere, $"{Nom(c)} : In {Fmt.n(c.calibre, 0)} A > Iz {Fmt.n(iz * c.k, 1)} A ({Fmt.n(c.section)} mm² en A1, K = {Fmt.n(c.k, 2)}).", false);
            }
            else I("VX-IZ-002", c.repere, $"{Nom(c)} : pose {c.pose}{(c.tri ? "" : " en monophasé")}, courant admissible non lu dans la norme. À vérifier par la partie 5-52.");
        }
    }

    // MARK: Différentiels

    static void Differentiels(Installation x, Action<string, string, string, bool> C, Action<string, string, string> I)
    {
        var terminaux = x.circuits.Where(c => !c.parafoudre).ToList();
        var ddr = x.ddrs.ToDictionary(d => d.repere, d => d);
        Ddr? De(Circuit c) => ddr.GetValueOrDefault(c.ddr);
        var trente = x.ddrs.Where(d => d.sensibilite is > 0 and <= 30).ToList();

        if (trente.Count < Normes.ddrMini) C("VX-DDR-001", "", $"{trente.Count} différentiel(s) 30 mA : il en faut au moins {Normes.ddrMini}.", false);
        foreach (var d in x.ddrs)
        {
            int n = terminaux.Count(c => c.ddr == d.repere);
            if (n > Normes.circuitsParDdr) C("VX-DDR-001", d.repere, $"{d.repere} : {n} circuits en aval, {Normes.circuitsParDdr} au plus.", false);
        }
        foreach (var c in terminaux)
        {
            var d = De(c);
            if (d == null) C("VX-DDR-004", c.repere, $"{Nom(c)} : aucun différentiel 30 mA en tête.", false);
            else if (d.sensibilite <= 0) I("VX-DDR-004", c.repere, $"{Nom(c)} : sensibilité de {d.repere} non dite.");
            else if (d.sensibilite > 30) C("VX-DDR-004", c.repere, $"{Nom(c)} : sous {d.repere} {Fmt.n(d.sensibilite, 0)} mA ; un 300 mA ne remplace pas le 30 mA.", false);
        }
        // Type A
        foreach (var c in terminaux.Where(c => Normes.typeAExige(c.usage)))
        {
            var d = De(c);
            if (d == null) continue;
            if (d.type.Length == 0) I("VX-DDR-002", c.repere, $"{Nom(c)} : type de {d.repere} non dit, type A au moins attendu.");
            else if (d.type.ToUpperInvariant() == "AC") C("VX-DDR-002", c.repere, $"{Nom(c)} : sous {d.repere} de type AC, il faut un type A au moins.", false);
        }
        // Type F (mono) ou B (tri) en tête d'un moteur à variateur
        foreach (var c in terminaux.Where(c => Normes.typeFouB(c.usage)))
        {
            var d = De(c);
            if (d == null) continue;
            if (c.variateur == null) { I("VX-DDR-006", c.repere, $"{Nom(c)} : variateur de vitesse non dit, type F ou B à vérifier."); continue; }
            if (c.variateur == false) continue;
            string attendu = c.tri ? "B" : "F";
            string t = d.type.ToUpperInvariant();
            bool ok = c.tri ? t == "B" : t is "F" or "B";
            if (!ok) C("VX-DDR-006", c.repere, $"{Nom(c)} à variateur : sous {d.repere} de type {(t.Length > 0 ? t : "non dit")}, type {attendu} attendu.", false);
        }
        // Calibre du différentiel (tableau 10-1G)
        foreach (var d in x.ddrs.Where(d => d.calibre > 0))
        {
            var aval = terminaux.Where(c => c.ddr == d.repere).ToList();
            if (aval.Count == 0 || aval.Any(c => c.calibre <= 0)) continue;
            double somme = aval.Sum(c => (Normes.chargeDirecte.Contains(c.usage) ? 1 : 0.5) * c.calibre);
            bool parAmont = x.agcp.calibre > 0 && d.calibre >= x.agcp.calibre - 1e-9;
            if (!parAmont && d.calibre < somme - 1e-9)
                C("VX-DDR-003", d.repere, $"{d.repere} {Fmt.n(d.calibre, 0)} A : moins que l'AGCP ({(x.agcp.calibre > 0 ? Fmt.n(x.agcp.calibre, 0) + " A" : "non dit")}) et que la somme pondérée en aval ({Fmt.n(somme, 1)} A).", false);
        }
        // Répartition des prises et de l'éclairage
        foreach (var (usage, nom) in new[] { ("prises", "prises"), ("eclairage", "éclairage") })
        {
            var l = terminaux.Where(c => c.usage == usage).ToList();
            if (l.Count >= 2 && l.All(c => c.ddr.Length > 0) && l.Select(c => c.ddr).Distinct().Count() < 2)
                C("VX-DDR-005", "", $"Les {l.Count} circuits d'{nom} sont tous sous {l[0].ddr} : les répartir sous au moins 2 différentiels.".Replace("d'prises", "de prises"), false);
        }
        // Borne : différentiel dédié, type A au moins, mode 3
        foreach (var c in terminaux.Where(c => c.usage == "irve"))
        {
            var d = De(c);
            if (d == null) continue;
            int autres = terminaux.Count(z => z != c && z.ddr == d.repere);
            if (autres > 0) C("VX-IRVE-001", c.repere, $"{Nom(c)} : {d.repere} protège aussi {autres} autre(s) circuit(s) ; un différentiel dédié par point de charge.", false);
            if (d.type.ToUpperInvariant() == "AC") C("VX-IRVE-001", c.repere, $"{Nom(c)} : {d.repere} de type AC, type A au moins.", false);
            if (c.mode.Length == 0) I("VX-IRVE-002", c.repere, $"{Nom(c)} : mode de charge non dit ; en mode 3, type B ou type A avec RDC-DD 6 mA.");
            else if (c.mode == "3" && d.type.ToUpperInvariant() != "B" && c.rdcdd == null)
                I("VX-IRVE-002", c.repere, $"{Nom(c)} en mode 3 sous {d.repere} de type {(d.type.Length > 0 ? d.type : "non dit")} : dispositif 6 mA continu (RDC-DD) non dit, à vérifier sur la notice de la borne.");
            else if (c.mode == "3" && d.type.ToUpperInvariant() != "B" && c.rdcdd == false)
                C("VX-IRVE-002", c.repere, $"{Nom(c)} en mode 3 : {d.repere} de type {(d.type.Length > 0 ? d.type : "non dit")} sans RDC-DD 6 mA ; il faut un type B, ou un dispositif 6 mA continu.", false);
        }
    }

    // MARK: Parafoudre (annexe 10A)

    static void Parafoudre(Installation x, Action<string, string, string, bool> C, Action<string, string, string> I)
    {
        bool pose = x.parafoudre.Length > 0;
        if (x.paratonnerre == true)
        {
            if (x.parafoudre != "1") C("VX-SPD-001", "Parafoudre", $"Bâtiment avec paratonnerre : parafoudre de type 1 obligatoire{(pose ? $" (type {x.parafoudre} posé)" : "")}.", false);
            return;
        }
        if (pose) return;
        if (x.securitePersonnes == true && x.aq2 != false) { C("VX-SPD-001", "Parafoudre", "La sécurité des personnes dépend de l'installation : parafoudre obligatoire.", false); return; }
        if (x.ligneAerienne == false) return;   // souterrain : pas obligatoire
        if (x.ligneAerienne == true && x.nk is double nk && x.aq2 != null)
        {
            if (nk > 25 && x.aq2 == true && x.analyseRisque != true)
                C("VX-SPD-001", "Parafoudre", $"Ligne aérienne et Nk = {Fmt.n(nk, 0)} en AQ2 : parafoudre de type 2 obligatoire (sauf analyse de risque).", false);
            return;
        }
        I("VX-SPD-001", "Parafoudre", "Paratonnerre, ligne aérienne ou souterraine, Nk ou AQ2 non dits : obligation du parafoudre non vérifiée.");
    }

    // MARK: Schéma et réserve

    static void Schema(Installation x, Action<string, string, string, bool> C, Action<string, string, string> I)
    {
        // Un constat par donnée manquante, avec la liste des circuits concernés (lisible même sur un gros tableau)
        var manques = new Dictionary<string, List<string>>();
        void M(string quoi, Circuit c) { if (!manques.TryGetValue(quoi, out var l)) manques[quoi] = l = []; l.Add(c.repere); }
        foreach (var c in x.circuits.Where(c => !c.parafoudre))
        {
            if (c.calibre <= 0 && c.aCalculer == null) M("le calibre", c);
            if (c.section <= 0 && c.aCalculer == null) M("la section", c);
            if (c.application.Trim().Length == 0 && c.usage == "autre") M("l'application", c);
            if (c.pieces.Trim().Length == 0) M("les pièces desservies", c);
            if (x.ddrs.FirstOrDefault(d => d.repere == c.ddr) is { sensibilite: <= 0 }) M("la sensibilité du différentiel", c);
        }
        foreach (var (quoi, l) in manques)
            C("VX-SCH-001", l.Count == 1 ? l[0] : "", $"Le schéma ne donne pas {quoi} : {string.Join(", ", l)}.", false);
        if (x.modules > 0 && x.modulesCoffret > 0)
        {
            double libres = (x.modulesCoffret - x.modules) / x.modules * 100;
            if (libres < Normes.reserveMini - 1e-9) C("VX-RES-001", "Tableau", $"Réserve de {Fmt.n(libres, 0)} % : au moins {Fmt.n(Normes.reserveMini, 0)} % de modules libres.", false);
        }
        else I("VX-RES-001", "Tableau", "Modules occupés ou taille du coffret non dits : réserve non vérifiée.");
    }

    static string Nom(Circuit c) => (c.repere + " " + (c.application.Length > 0 ? c.application : c.usage)).Trim();
}
