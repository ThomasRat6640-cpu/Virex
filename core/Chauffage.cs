// Porté depuis Sources/Virex/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace Virex.Core;

public static partial class ChauffageModules
{
    public static List<Calculator> all => [new ChaufPuissancePiece(), new ChaufDeperditionsParois(), new ChaufDebit(), new ChaufDiametre(), new ChaufDebitMax(), new ChaufKvVanne(), new ChaufBouteille(), new ChaufRadiateur(), new ChaufPertesSingulieres(), new ChaufVaseExpansion(), new ChaufDilatation(), new ChaufLyre(), new ChaufPAC(), ];
    public static readonly List<(string code, string nom, double tb, double dju)> departements = [("01", "Ain", - 10, 2900), ("02", "Aisne", - 7, 2700), ("03", "Allier", - 8, 2700), ("04", "Alpes-de-Haute-Provence", - 8, 2600), ("05", "Hautes-Alpes", - 10, 3200), ("06", "Alpes-Maritimes", - 5, 1400), ("07", "Ardèche", - 6, 2300), ("08", "Ardennes", - 10, 3000), ("09", "Ariège", - 5, 2400), ("10", "Aube", - 10, 2800), ("11", "Aude", - 5, 1900), ("12", "Aveyron", - 8, 2700), ("13", "Bouches-du-Rhône", - 5, 1700), ("14", "Calvados", - 7, 2600), ("15", "Cantal", - 8, 3100), ("16", "Charente", - 5, 2200), ("17", "Charente-Maritime", - 5, 2100), ("18", "Cher", - 7, 2600), ("19", "Corrèze", - 8, 2700), ("2A", "Corse-du-Sud", - 2, 1500), ("2B", "Haute-Corse", - 2, 1600), ("21", "Côte-d'Or", - 10, 2900), ("22", "Côtes-d'Armor", - 4, 2400), ("23", "Creuse", - 8, 2900), ("24", "Dordogne", - 5, 2300), ("25", "Doubs", - 12, 3100), ("26", "Drôme", - 6, 2300), ("27", "Eure", - 7, 2700), ("28", "Eure-et-Loir", - 7, 2600), ("29", "Finistère", - 4, 2300), ("30", "Gard", - 5, 1800), ("31", "Haute-Garonne", - 5, 2100), ("32", "Gers", - 5, 2200), ("33", "Gironde", - 5, 2000), ("34", "Hérault", - 5, 1700), ("35", "Ille-et-Vilaine", - 4, 2400), ("36", "Indre", - 7, 2500), ("37", "Indre-et-Loire", - 7, 2400), ("38", "Isère", - 10, 2700), ("39", "Jura", - 10, 3100), ("40", "Landes", - 5, 2000), ("41", "Loir-et-Cher", - 7, 2500), ("42", "Loire", - 10, 2800), ("43", "Haute-Loire", - 8, 3100), ("44", "Loire-Atlantique", - 5, 2200), ("45", "Loiret", - 7, 2600), ("46", "Lot", - 6, 2400), ("47", "Lot-et-Garonne", - 5, 2100), ("48", "Lozère", - 8, 3200), ("49", "Maine-et-Loire", - 7, 2300), ("50", "Manche", - 4, 2500), ("51", "Marne", - 10, 2900), ("52", "Haute-Marne", - 12, 3100), ("53", "Mayenne", - 7, 2500), ("54", "Meurthe-et-Moselle", - 15, 3100), ("55", "Meuse", - 12, 3000), ("56", "Morbihan", - 4, 2300), ("57", "Moselle", - 15, 3100), ("58", "Nièvre", - 10, 2700), ("59", "Nord", - 9, 2800), ("60", "Oise", - 7, 2700), ("61", "Orne", - 7, 2700), ("62", "Pas-de-Calais", - 9, 2800), ("63", "Puy-de-Dôme", - 8, 2800), ("64", "Pyrénées-Atlantiques", - 5, 1900), ("65", "Hautes-Pyrénées", - 5, 2400), ("66", "Pyrénées-Orientales", - 5, 1600), ("67", "Bas-Rhin", - 15, 3100), ("68", "Haut-Rhin", - 15, 3000), ("69", "Rhône", - 10, 2600), ("70", "Haute-Saône", - 12, 3100), ("71", "Saône-et-Loire", - 10, 2800), ("72", "Sarthe", - 7, 2500), ("73", "Savoie", - 10, 2900), ("74", "Haute-Savoie", - 10, 3000), ("75", "Paris", - 7, 2400), ("76", "Seine-Maritime", - 7, 2700), ("77", "Seine-et-Marne", - 7, 2600), ("78", "Yvelines", - 7, 2600), ("79", "Deux-Sèvres", - 7, 2300), ("80", "Somme", - 9, 2800), ("81", "Tarn", - 5, 2300), ("82", "Tarn-et-Garonne", - 5, 2100), ("83", "Var", - 5, 1600), ("84", "Vaucluse", - 6, 1900), ("85", "Vendée", - 5, 2200), ("86", "Vienne", - 7, 2400), ("87", "Haute-Vienne", - 8, 2700), ("88", "Vosges", - 15, 3300), ("89", "Yonne", - 10, 2800), ("90", "Territoire de Belfort", - 15, 3200), ("91", "Essonne", - 7, 2500), ("92", "Hauts-de-Seine", - 7, 2400), ("93", "Seine-Saint-Denis", - 7, 2400), ("94", "Val-de-Marne", - 7, 2400), ("95", "Val-d'Oise", - 7, 2500), ];
    public static readonly List<Choice> choixDepartements = departements.map(a0 => new Choice(a0.code, $"{(a0.code)} — {(a0.nom)}"));
    public static readonly List<(double, double)> rhoEauTable = [(0, 999.84), (10, 999.70), (20, 998.21), (30, 995.65), (40, 992.22), (50, 988.03), (60, 983.20), (70, 977.76), (80, 971.79), (90, 965.31), (100, 958.35), (110, 950.95), (120, 943.11), ];
    public static readonly List<(double, double)> nuEauTable = [(0, 1.792), (10, 1.306), (20, 1.004), (30, 0.801), (40, 0.658), (50, 0.553), (60, 0.474), (70, 0.413), (80, 0.365), (90, 0.326), (100, 0.295), (110, 0.272), (120, 0.252), ];
    public static double interp(List<(double, double)> t, double x) {
        if (!(((t.firstV()) is {} first) && ((t.lastV()) is {} last))) {
            return 0;
        }
        if (x <= first.Item1) {
            return first.Item2;
        }
        if (x >= last.Item1) {
            return last.Item2;
        }
        for (int k = 1; k < t.count(); k++) {
            if (!(x <= t [k].Item1)) continue;
            var (x0, y0) = t [k - 1];
            var (x1, y1) = t [k];
            return y0 + (y1 - y0) * (x - x0) / (x1 - x0);
        }
        return last.Item2;
    }
    public static double rhoEau(double t) {
        return interp(rhoEauTable, t);
    }
    public static readonly List<Choice> choixFluides = [new Choice("eau", "Eau"), new Choice("meg30", "Eau + MEG 30 %"), new Choice("mpg30", "Eau + MPG 30 %")];
    public sealed class Fluide {
        public double rho;
        public double cp;
        public double nu;
        public Fluide(double rho, double cp, double nu) {
            this.rho = rho;
            this.cp = cp;
            this.nu = nu;
        }
    }
    public static Fluide fluide(string id, double t) {
        var rw = rhoEau(t);
        var nw = interp(nuEauTable, t) * 1e-6;
        switch (id) {
          case "meg30":
            return new Fluide(rho: rw * 1.040, cp: 3.70, nu: nw * 1.9);
          case "mpg30":
            return new Fluide(rho: rw * 1.025, cp: 3.85, nu: nw * 2.6);
          default:
            return new Fluide(rho: rw, cp: 4.19, nu: nw);
        }
    }
    public sealed class ChaufPuissancePiece : Calculator {
        public override string id => "chauf.puissance-piece";
        public override string title => "Puissance de chauffage d'une pièce";
        public override Category category => Cat.chauffage;
        public override string summary => "Déperditions par transmission et renouvellement d'air d'une pièce, puissance à installer, Gv et consommation annuelle estimée (DJU).";
        public override List<string> references => ["NF EN 12831-1:2017 (méthode de calcul de la charge thermique de conception)", "NF P 52-612/CN (complément national : températures extérieures de base)", "NF EN ISO 6946 (résistances superficielles Rsi/Rse)", "Règles Th-U (valeurs forfaitaires de U)"];
        public override List<string> limits => ["Méthode simplifiée : U forfaitaires, ponts thermiques par majoration ΔUtb, pas de déperditions vers locaux voisins chauffés", "T base et DJU départementaux arrondis ; correction d'altitude simple (−0,5 K et +70 DJU par 100 m)", "Consommation = besoins bruts Gv × DJU × 24 (sans apports gratuits ni intermittence), divisée par le rendement saisi", "Relance forfaitaire +20 % (EN 12831 : ΦRH selon le temps de relance)"];
        public static readonly List<Choice> uMurs = [new Choice("nonisole", "Non isolé (U = 2,0)"), new Choice("faible", "Faible, avant 1990 (U = 0,80)"), new Choice("moyen", "Moyen, RT 2000/2005 (U = 0,40)"), new Choice("bon", "Bon, RT 2012 (U = 0,25)"), new Choice("tresbon", "Très bon, BBC rénovation (U = 0,17)"), new Choice("perso", "R personnalisé")];
        public static readonly List<Choice> uToit = [new Choice("aucun", "Aucun (local chauffé au-dessus)"), new Choice("nonisole", "Non isolé (U = 2,5)"), new Choice("faible", "Faible (U = 0,60)"), new Choice("moyen", "Moyen (U = 0,30)"), new Choice("bon", "Bon (U = 0,18)"), new Choice("tresbon", "Très bon (U = 0,12)"), new Choice("perso", "R personnalisé")];
        public static readonly List<Choice> uSol = [new Choice("aucun", "Aucun (local chauffé en dessous)"), new Choice("nonisole", "Non isolé (U = 1,6)"), new Choice("faible", "Faible (U = 0,80)"), new Choice("moyen", "Moyen (U = 0,40)"), new Choice("bon", "Bon (U = 0,27)"), new Choice("tresbon", "Très bon (U = 0,20)"), new Choice("perso", "R personnalisé")];
        public static readonly Dictionary<string, double> uMursVal = new() { ["nonisole"] = 2.0, ["faible"] = 0.80, ["moyen"] = 0.40, ["bon"] = 0.25, ["tresbon"] = 0.17 };
        public static readonly Dictionary<string, double> uToitVal = new() { ["nonisole"] = 2.5, ["faible"] = 0.60, ["moyen"] = 0.30, ["bon"] = 0.18, ["tresbon"] = 0.12 };
        public static readonly Dictionary<string, double> uSolVal = new() { ["nonisole"] = 1.6, ["faible"] = 0.80, ["moyen"] = 0.40, ["bon"] = 0.27, ["tresbon"] = 0.20 };
        public static readonly Dictionary<string, double> uMen = new() { ["simple"] = 5.0, ["double-ancien"] = 2.9, ["double"] = 1.6, ["double-itr"] = 1.3, ["triple"] = 0.9 };
        public static readonly Dictionary<string, double> nVent = new() { ["naturelle"] = 0.8, ["autoreglable"] = 0.6, ["hygroB"] = 0.4, ["doubleflux"] = 0.1 };
        public override List<Field> fields => [Field.number("surface", "Surface au sol", unit: "m²", 20, min: 1, group: "Pièce"), Field.number("hauteur", "Hauteur sous plafond", unit: "m", 2.5, min: 1.8, max: 10, step: 0.1, group: "Pièce"), Field.number("perimetre", "Périmètre de murs extérieurs", unit: "m", 9, min: 0, group: "Pièce", help: "Longueur cumulée des murs donnant sur l'extérieur"), Field.number("tint", "Température intérieure de consigne", unit: "°C", 20, min: 10, max: 30, group: "Pièce"), Field.choice("modeVit", "Menuiseries saisies en", [new Choice("pct", "% de la surface des murs extérieurs"), new Choice("surf", "Surface (m²)")], "pct", group: "Menuiseries"), Field.number("pctVit", "Part de menuiseries", unit: "%", 15, min: 0, max: 90, group: "Menuiseries"), Field.number("surfVit", "Surface de menuiseries", unit: "m²", 3.4, min: 0, group: "Menuiseries"), Field.choice("menuiserie", "Type de menuiserie", [new Choice("simple", "Simple vitrage (Uw = 5,0)"), new Choice("double-ancien", "Double vitrage ancien (Uw = 2,9)"), new Choice("double", "Double vitrage 4/16/4 (Uw = 1,6)"), new Choice("double-itr", "Double vitrage ITR argon (Uw = 1,3)"), new Choice("triple", "Triple vitrage (Uw = 0,9)")], "double", group: "Menuiseries"), Field.choice("murs", "Isolation des murs", uMurs, "moyen", group: "Isolation"), Field.number("rMurs", "R murs (si personnalisé)", unit: "m²·K/W", 3, min: 0, group: "Isolation"), Field.choice("toit", "Plafond / toiture", uToit, "moyen", group: "Isolation"), Field.number("rToit", "R plafond (si personnalisé)", unit: "m²·K/W", 7, min: 0, group: "Isolation"), Field.choice("sol", "Plancher bas", uSol, "aucun", group: "Isolation"), Field.choice("bSol", "Plancher bas sur", [new Choice("vs", "Vide sanitaire (b = 0,8)"), new Choice("tp", "Terre-plein (b = 0,5)"), new Choice("lnc", "Local non chauffé (b = 0,6)"), new Choice("ext", "Extérieur (b = 1)")], "vs", group: "Isolation"), Field.number("rSol", "R plancher (si personnalisé)", unit: "m²·K/W", 3, min: 0, group: "Isolation"), Field.number("dUtb", "Majoration ponts thermiques ΔUtb", unit: "W/m²·K", 0.05, min: 0, max: 0.3, step: 0.01, group: "Isolation", help: "Forfait EN 12831 / EN ISO 13789 : 0,05 (bien traité) à 0,15 (non traité), appliqué aux parois verticales"), Field.choice("dept", "Département", choixDepartements, "75", group: "Climat"), Field.toggle("altOn", "Corriger selon l'altitude", false, group: "Climat"), Field.number("altitude", "Altitude du site", unit: "m", 0, min: 0, max: 2500, step: 50, group: "Climat"), Field.choice("ventil", "Ventilation", [new Choice("naturelle", "Naturelle (0,8 vol/h)"), new Choice("autoreglable", "VMC autoréglable (0,6 vol/h)"), new Choice("hygroB", "VMC hygro B (0,4 vol/h)"), new Choice("doubleflux", "VMC double flux (0,1 vol/h équivalent)")], "autoreglable", group: "Ventilation"), Field.number("prix", "Prix de l'énergie", unit: "€/kWh", 0.25, min: 0, step: 0.01, group: "Coût"), Field.number("rendement", "Rendement global de l'installation", unit: "%", 100, min: 10, max: 500, group: "Coût", help: "100 % pour l'effet Joule ; COP saisonnier × 100 pour une PAC"), ];
        public override CalcResult compute(Inputs i) {
            var S = i.num("surface");
            var h = i.num("hauteur");
            var P = i.num("perimetre");
            var ti = i.num("tint");
            if (!((S > 0) && (h > 0) && (P >= 0))) {
                return CalcResult.failure("Surface et hauteur doivent être positives.");
            }
            if (!((departements.firstV(a0 => a0.code == i.str("dept"))) is {} d)) {
                return CalcResult.failure("Département inconnu.");
            }
            var alt = i.@bool("altOn") ? max(0, i.num("altitude")) : 0;
            var tb = d.tb - 0.5 * alt / 100;
            var dju = d.dju + 70 * alt / 100;
            var dT = ti - tb;
            if (!(dT > 0)) {
                return CalcResult.failure($"La température intérieure doit dépasser la température de base ({(Fmt.n(tb, 1))} °C).");
            }
            var aMurBrut = P * h;
            var aVit = i.str("modeVit") == "pct" ? aMurBrut * min(max(i.num("pctVit"), 0), 90) / 100 : max(0, i.num("surfVit"));
            if (!(aVit <= aMurBrut + 1e-9)) {
                return CalcResult.failure($"La surface de menuiseries dépasse la surface des murs extérieurs ({(Fmt.n(aMurBrut, 1))} m²).");
            }
            var aMur = aMurBrut - aVit;
            double? uParoi(string choix, Dictionary<string, double> table, double r, double rs) {
                if (choix == "aucun") {
                    return 0;
                }
                if (choix == "perso") {
                    return r >= 0 ? 1 / (r + rs) : null;
                }
                return table [choix];
            }
            if (!(((uParoi(i.str("murs"), uMursVal, i.num("rMurs"), 0.17)) is {} uM) && ((uParoi(i.str("toit"), uToitVal, i.num("rToit"), 0.14)) is {} uT) && ((uParoi(i.str("sol"), uSolVal, i.num("rSol"), 0.21)) is {} uS))) {
                return CalcResult.failure("Résistance thermique invalide.");
            }
            var uW = uMen.getV(i.str("menuiserie")) ?? 1.6;
            double bS = new Dictionary<string, double> { ["vs"] = 0.8, ["tp"] = 0.5, ["lnc"] = 0.6, ["ext"] = 1.0 }.getV(i.str("bSol")) ?? 0.8;
            var dUtb = max(0, i.num("dUtb"));
            var aT = i.str("toit") == "aucun" ? 0 : S;
            var aS = i.str("sol") == "aucun" ? 0 : S;
            var hMur = (uM + dUtb) * aMur;
            var hVit = (uW + dUtb) * aVit;
            var hToit = uT * aT;
            var hSol = uS * aS * bS;
            var hT = hMur + hVit + hToit + hSol;
            var V = S * h;
            var n = nVent.getV(i.str("ventil")) ?? 0.6;
            var hV = 0.34 * n * V;
            var phiT = hT * dT;
            var phiV = hV * dT;
            var phi = phiT + phiV;
            var pInst = phi * 1.20;
            var Gv = hT + hV;
            var G = Gv / V;
            var C = Gv * dju * 24.0 / 1000;
            var eta = max(0.1, i.num("rendement") / 100);
            var Cf = C / eta;
            var cout = Cf * max(0, i.num("prix"));
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Puissance à installer (relance incluse)", value: Fmt.n(pInst, 0), unit: "W", highlight: true), new KeyResult(label: "Déperditions de base Φ", value: Fmt.n(phi, 0), unit: "W"), new KeyResult(label: "Ratio surfacique", value: Fmt.n(pInst / S, 0), unit: "W/m²"), new KeyResult(label: "Gv (déperditions par degré)", value: Fmt.n(Gv, 1), unit: "W/K"), new KeyResult(label: "Coefficient G", value: Fmt.n(G, 2), unit: "W/m³·K"), new KeyResult(label: "Consommation annuelle estimée", value: Fmt.n(Cf, 0), unit: "kWh/an"), new KeyResult(label: "Coût annuel estimé", value: Fmt.n(cout, 0), unit: "€/an"), ];
            r.checks = [new Check(label: "Ratio surfacique de la puissance installée", computed: Fmt.u(pInst / S, "W/m²", 0), limit: "repère 40–120 W/m²", status: (pInst / S) > 150 ? Status.warning : Status.info)];
            r.steps = [new Step(label: $"Conditions de base ({(d.code)} {(d.nom)}{(alt > 0 ? $", altitude {(Fmt.n(alt, 0))} m" : "")})", formula: "θe = θe,mer − 0,5 × alt/100 ; DJU = DJUmer + 70 × alt/100", substituted: $"θe = {(Fmt.n(d.tb, 0))} − 0,5 × {(Fmt.n(alt / 100, 2))} ; DJU = {(Fmt.n(d.dju, 0))} + 70 × {(Fmt.n(alt / 100, 2))}", result: $"θe = {(Fmt.n(tb, 1))} °C ; ΔT = {(Fmt.n(dT, 1))} K ; DJU = {(Fmt.n(dju, 0))}"), new Step(label: "Surfaces", formula: "Amur = P × h − Amen ; V = S × h", substituted: $"Amur = {(Fmt.n(P))} × {(Fmt.n(h))} − {(Fmt.n(aVit, 2))} ; V = {(Fmt.n(S))} × {(Fmt.n(h))}", result: $"Amur = {(Fmt.n(aMur, 2))} m² ; Amen = {(Fmt.n(aVit, 2))} m² ; V = {(Fmt.n(V, 1))} m³"), new Step(label: "Coefficient de transmission", formula: "HT = Σ (U + ΔUtb) × A × b", substituted: $"HT = ({(Fmt.n(uM, 2))} + {(Fmt.n(dUtb, 2))}) × {(Fmt.n(aMur, 2))} + ({(Fmt.n(uW, 2))} + {(Fmt.n(dUtb, 2))}) × {(Fmt.n(aVit, 2))} + {(Fmt.n(uT, 2))} × {(Fmt.n(aT))} + {(Fmt.n(uS, 2))} × {(Fmt.n(aS))} × {(Fmt.n(bS, 1))}", result: $"HT = {(Fmt.n(hT, 2))} W/K"), new Step(label: "Déperditions par transmission", formula: "ΦT = HT × (θi − θe)", substituted: $"ΦT = {(Fmt.n(hT, 2))} × {(Fmt.n(dT, 1))}", result: $"ΦT = {(Fmt.n(phiT, 0))} W"), new Step(label: "Déperditions par renouvellement d'air", formula: "ΦV = 0,34 × n × V × (θi − θe)", substituted: $"ΦV = 0,34 × {(Fmt.n(n, 1))} × {(Fmt.n(V, 1))} × {(Fmt.n(dT, 1))}", result: $"ΦV = {(Fmt.n(phiV, 0))} W"), new Step(label: "Puissance à installer", formula: "P = 1,20 × (ΦT + ΦV)", substituted: $"P = 1,20 × ({(Fmt.n(phiT, 0))} + {(Fmt.n(phiV, 0))})", result: $"P = {(Fmt.n(pInst, 0))} W"), new Step(label: "Déperditions spécifiques", formula: "Gv = HT + 0,34 × n × V ; G = Gv / V", substituted: $"Gv = {(Fmt.n(hT, 2))} + {(Fmt.n(hV, 2))} ; G = {(Fmt.n(Gv, 2))} / {(Fmt.n(V, 1))}", result: $"Gv = {(Fmt.n(Gv, 1))} W/K ; G = {(Fmt.n(G, 2))} W/m³·K"), new Step(label: "Consommation et coût annuels", formula: "C = Gv × DJU × 24 / 1000 / η ; coût = C × prix", substituted: $"C = {(Fmt.n(Gv, 1))} × {(Fmt.n(dju, 0))} × 24 / 1000 / {(Fmt.n(eta, 2))} ; coût = {(Fmt.n(Cf, 0))} × {(Fmt.n(i.num("prix"), 3))}", result: $"C = {(Fmt.n(Cf, 0))} kWh/an ; coût = {(Fmt.n(cout, 0))} €/an"), ];
            r.tables = [new ResultTable(title: "Détail des déperditions", headers: ["Poste", "A (m²)", "U·b (W/m²·K)", "H (W/K)", "Φ (W)"], rows: [["Murs extérieurs", Fmt.n(aMur, 2), Fmt.n(uM + dUtb, 2), Fmt.n(hMur, 2), Fmt.n(hMur * dT, 0)], ["Menuiseries", Fmt.n(aVit, 2), Fmt.n(uW + dUtb, 2), Fmt.n(hVit, 2), Fmt.n(hVit * dT, 0)], ["Plafond / toiture", Fmt.n(aT, 2), Fmt.n(uT, 2), Fmt.n(hToit, 2), Fmt.n(hToit * dT, 0)], ["Plancher bas", Fmt.n(aS, 2), Fmt.n(uS * bS, 2), Fmt.n(hSol, 2), Fmt.n(hSol * dT, 0)], ["Renouvellement d'air", "—", "—", Fmt.n(hV, 2), Fmt.n(phiV, 0)], ["Total", "—", "—", Fmt.n(Gv, 2), Fmt.n(phi, 0)], ], highlightRow: 5)];
            r.notes = [$"T base de {(d.nom)} au niveau de la mer : {(Fmt.n(d.tb, 0))} °C ; DJU base 18 : {(Fmt.n(d.dju, 0))}.", "Pour un dimensionnement réglementaire, utiliser les U réels (Th-U) et le calculateur « Déperditions par parois »."];
            return r;
        }
    }
    public sealed class ChaufDeperditionsParois : Calculator {
        public override string id => "chauf.deperditions-parois";
        public override string title => "Déperditions thermiques par parois";
        public override Category category => Cat.chauffage;
        public override string summary => "Charge thermique d'un local par la méthode EN 12831 : jusqu'à 6 parois (U, A, b), ponts thermiques forfaitaires et ventilation.";
        public override List<string> references => ["NF EN 12831-1:2017 § 6.3.2 (transmission), § 6.3.3 (renouvellement d'air), § 6.3.4 (relance)", "NF EN ISO 13789 (facteur b de réduction de température)", "NF P 52-612/CN (températures extérieures de base)"];
        public override List<string> limits => ["Ponts thermiques pris forfaitairement par ΔUtb appliqué à toutes les parois saisies", "Facteur b à saisir : 1 vers l'extérieur, 0 à 1 vers un local non chauffé ou le sol", "Débit d'air pris constant (pas de calcul d'infiltration n50)"];
        public static readonly List<(string, double, double, double)> paroisParDefaut = [("Murs extérieurs", 0.36, 30, 1), ("Fenêtres", 1.6, 6, 1), ("Plafond sur combles", 0.20, 40, 0.9), ("Plancher sur vide sanitaire", 0.30, 40, 0.8), ("Paroi 5", 0, 0, 1), ("Paroi 6", 0, 0, 1), ];
        public override List<Field> fields { get {
                List<Field> f = [Field.number("ti", "Température intérieure θint", unit: "°C", 20, min: 5, max: 35, group: "Températures"), Field.number("te", "Température extérieure de base θe", unit: "°C", - 7, min: - 40, max: 20, group: "Températures"), ];
                foreach (var (k, d) in paroisParDefaut.enumerated()) {
                    var g = $"Paroi {(k + 1)}";
                    f.append(Field.text($"nom{(k)}", "Désignation", d.Item1, group: g));
                    f.append(Field.number($"u{(k)}", "U", unit: "W/m²·K", d.Item2, min: 0, step: 0.01, group: g));
                    f.append(Field.number($"a{(k)}", "Surface A", unit: "m²", d.Item3, min: 0, group: g));
                    f.append(Field.number($"b{(k)}", "Facteur b", unit: "", d.Item4, min: 0, max: 1, step: 0.1, group: g));
                }
                f.AddRange([Field.choice("ptb", "Ponts thermiques forfaitaires ΔUtb", [new Choice("0", "Aucun / déjà inclus dans U (0)"), new Choice("0.05", "Bien traités (0,05 W/m²·K)"), new Choice("0.1", "Moyens (0,10 W/m²·K)"), new Choice("0.15", "Non traités (0,15 W/m²·K)")], "0.05", group: "Ponts thermiques"), Field.number("volume", "Volume du local", unit: "m³", 100, min: 0, group: "Ventilation"), Field.number("n", "Taux de renouvellement d'air n", unit: "vol/h", 0.5, min: 0, max: 10, step: 0.1, group: "Ventilation"), Field.number("eta", "Efficacité de récupération (double flux)", unit: "%", 0, min: 0, max: 95, group: "Ventilation"), Field.number("frh", "Facteur de relance fRH", unit: "W/m²", 0, min: 0, max: 30, group: "Relance", help: "EN 12831 annexe : 0 sans intermittence, 11 à 22 W/m² selon le temps de relance"), Field.number("sRelance", "Surface au sol pour la relance", unit: "m²", 40, min: 0, group: "Relance"), ]);
                return f;
        } }
        public override CalcResult compute(Inputs i) {
            var dT = i.num("ti") - i.num("te");
            if (!(dT > 0)) {
                return CalcResult.failure("θint doit être supérieure à θe.");
            }
            var dUtb = Double(i.str("ptb")) ?? 0;
            List<List<string>> rows = [];
            var hT = 0.0;
            var aTot = 0.0;
            List<string> detail = [];
            for (int k = 0; k < 6; k++) {
                var u = i.num($"u{(k)}");
                var a = i.num($"a{(k)}");
                var b = i.num($"b{(k)}");
                if (!((u >= 0) && (a >= 0) && (b >= 0) && (b <= 1))) {
                    return CalcResult.failure($"Paroi {(k + 1)} : U, A ≥ 0 et 0 ≤ b ≤ 1.");
                }
                if (!(a > 0)) {
                    continue;
                }
                var h = (u + dUtb) * a * b;
                hT += h;
                aTot += a;
                var nom = i.str($"nom{(k)}").isEmpty() ? $"Paroi {(k + 1)}" : i.str($"nom{(k)}");
                rows.append([nom, Fmt.n(u, 2), Fmt.n(a, 2), Fmt.n(b, 2), Fmt.n(h, 2), Fmt.n(h * dT, 0)]);
                detail.append($"({(Fmt.n(u, 2))} + {(Fmt.n(dUtb, 2))}) × {(Fmt.n(a, 1))} × {(Fmt.n(b, 2))}");
            }
            if (!(!rows.isEmpty())) {
                return CalcResult.failure("Saisir au moins une paroi de surface non nulle.");
            }
            var V = i.num("volume");
            var n = i.num("n");
            var eta = min(max(i.num("eta"), 0), 95) / 100;
            var hV = 0.34 * n * V * (1 - eta);
            var phiT = hT * dT;
            var phiV = hV * dT;
            var phiRH = max(0, i.num("frh")) * max(0, i.num("sRelance"));
            var phi = phiT + phiV + phiRH;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Charge thermique de conception ΦHL", value: Fmt.n(phi, 0), unit: "W", highlight: true), new KeyResult(label: "Déperditions par transmission ΦT", value: Fmt.n(phiT, 0), unit: "W"), new KeyResult(label: "Déperditions par ventilation ΦV", value: Fmt.n(phiV, 0), unit: "W"), new KeyResult(label: "Surpuissance de relance ΦRH", value: Fmt.n(phiRH, 0), unit: "W"), new KeyResult(label: "Coefficient global HT + HV", value: Fmt.n(hT + hV, 1), unit: "W/K"), ];
            r.steps = [new Step(label: "Coefficient de transmission", formula: "HT = Σ (Uk + ΔUtb) × Ak × bk", substituted: "HT = " + detail.joined(" + "), result: $"HT = {(Fmt.n(hT, 2))} W/K"), new Step(label: "Déperditions par transmission", formula: "ΦT = HT × (θint − θe)", substituted: $"ΦT = {(Fmt.n(hT, 2))} × {(Fmt.n(dT, 1))}", result: $"ΦT = {(Fmt.n(phiT, 0))} W"), new Step(label: "Déperditions par renouvellement d'air", formula: "ΦV = 0,34 × n × V × (1 − ηrec) × (θint − θe)", substituted: $"ΦV = 0,34 × {(Fmt.n(n, 2))} × {(Fmt.n(V, 1))} × {(Fmt.n(1 - eta, 2))} × {(Fmt.n(dT, 1))}", result: $"ΦV = {(Fmt.n(phiV, 0))} W"), new Step(label: "Relance", formula: "ΦRH = fRH × Asol", substituted: $"ΦRH = {(Fmt.n(i.num("frh")))} × {(Fmt.n(i.num("sRelance")))}", result: $"ΦRH = {(Fmt.n(phiRH, 0))} W"), new Step(label: "Charge thermique totale", formula: "ΦHL = ΦT + ΦV + ΦRH", substituted: $"ΦHL = {(Fmt.n(phiT, 0))} + {(Fmt.n(phiV, 0))} + {(Fmt.n(phiRH, 0))}", result: $"ΦHL = {(Fmt.n(phi, 0))} W"), ];
            rows.append(["Renouvellement d'air", "—", "—", "—", Fmt.n(hV, 2), Fmt.n(phiV, 0)]);
            rows.append(["Total", "—", Fmt.n(aTot, 1), "—", Fmt.n(hT + hV, 2), Fmt.n(phiT + phiV, 0)]);
            r.tables = [new ResultTable(title: "Détail par paroi", headers: ["Paroi", "U", "A (m²)", "b", "H (W/K)", "Φ (W)"], rows: rows, highlightRow: rows.count() - 1)];
            if (eta > 0) {
                r.notes.append($"Le rendement de récupération réduit le débit équivalent : n_eq = n × (1 − η) = {(Fmt.n(n * (1 - eta), 2))} vol/h.");
            }
            return r;
        }
    }
    public static readonly Dictionary<string, List<(string nom, double di)>> tubes = new() { ["acier"] = [("DN 10 (3/8\")", 12.5), ("DN 15 (1/2\")", 16.1), ("DN 20 (3/4\")", 21.7), ("DN 25 (1\")", 27.3), ("DN 32 (1\"1/4)", 36.0), ("DN 40 (1\"1/2)", 41.9), ("DN 50 (2\")", 53.1), ("DN 65 (2\"1/2)", 68.9), ("DN 80 (3\")", 80.9), ("DN 100 (4\")", 105.3), ("DN 125 (5\")", 129.7), ("DN 150 (6\")", 155.4)], ["cuivre"] = [("10 × 1", 8), ("12 × 1", 10), ("14 × 1", 12), ("16 × 1", 14), ("18 × 1", 16), ("22 × 1", 20), ("28 × 1", 26), ("35 × 1,2", 32.6), ("42 × 1,2", 39.6), ("54 × 1,5", 51), ("64 × 2", 60), ("76,1 × 2", 72.1), ("88,9 × 2", 84.9), ("108 × 2,5", 103)], ["per"] = [("12 × 1,1", 9.8), ("16 × 1,5", 13), ("20 × 1,9", 16.2), ("25 × 2,3", 20.4), ("32 × 2,9", 26.2), ("40 × 3,7", 32.6), ("50 × 4,6", 40.8), ("63 × 5,8", 51.4)], ["multicouche"] = [("14 × 2", 10), ("16 × 2", 12), ("20 × 2", 16), ("26 × 3", 20), ("32 × 3", 26), ("40 × 3,5", 33), ("50 × 4", 42), ("63 × 4,5", 54), ("75 × 5", 65)] };
    public static readonly Dictionary<string, double> rugosites = new() { ["acier"] = 0.045, ["cuivre"] = 0.0015, ["per"] = 0.007, ["multicouche"] = 0.007 };
    public static readonly List<Choice> choixMateriauxTube = [new Choice("acier", "Acier noir (NF EN 10255)"), new Choice("cuivre", "Cuivre (NF EN 1057)"), new Choice("per", "PER (NF EN ISO 15875)"), new Choice("multicouche", "Multicouche")];
    public static double lambdaFrottement(double re, double rugRel, bool colebrook) {
        if (!(re > 0)) {
            return 0;
        }
        if (re < 2300) {
            return 64 / re;
        }
        if (!colebrook) {
            return 0.3164 / pow(re, 0.25);
        }
        var l = 0.02;
        for (int _k = 0; _k < 50; _k++) {
            var x = - 2 * log10(rugRel / 3.7 + 2.51 / (re * l.squareRoot()));
            if (!(x > 0)) {
                break;
            }
            l = 1 / (x * x);
        }
        return l;
    }
    public static (double v, double re, double lam, double r) hydro(double qM3s, double diMm, Fluide f, double rugMm, bool colebrook) {
        var d = diMm / 1000;
        if (!(d > 0)) {
            return (0, 0, 0, 0);
        }
        var v = qM3s / (Math.PI * d * d / 4);
        var re = v * d / f.nu;
        var lam = lambdaFrottement(re: re, rugRel: rugMm / diMm, colebrook: colebrook);
        return (v, re, lam, lam / d * f.rho * v * v / 2);
    }
    public sealed class ChaufDebit : Calculator {
        public override string id => "chauf.debit";
        public override string title => "Débit de chauffage et de radiateur";
        public override Category category => Cat.chauffage;
        public override string summary => "Débit d'eau (ou d'eau glycolée) nécessaire pour transporter une puissance avec un écart départ/retour donné.";
        public override List<string> references => ["NF EN 12828 (conception des installations de chauffage à eau)", "Bilan énergétique Φ = qm × cp × ΔT (thermodynamique)"];
        public override List<string> limits => ["Propriétés du fluide prises à la température moyenne départ/retour", "Mélanges glycolés : propriétés moyennes indicatives (vérifier la fiche du fabricant)"];
        public override List<Field> fields => [Field.number("p", "Puissance à transporter", unit: "kW", 10, min: 0.01, group: "Besoin"), Field.number("tdep", "Température de départ", unit: "°C", 70, min: 5, max: 110, group: "Régime"), Field.number("tret", "Température de retour", unit: "°C", 50, min: 0, max: 110, group: "Régime"), Field.choice("fluide", "Fluide caloporteur", choixFluides, "eau", group: "Régime"), Field.number("nb", "Nombre d'émetteurs identiques", unit: "", 1, min: 1, step: 1, group: "Besoin", help: "Le débit par émetteur est le débit total divisé par ce nombre"), ];
        public override CalcResult compute(Inputs i) {
            var P = i.num("p") * 1000;
            var td = i.num("tdep");
            var tr = i.num("tret");
            var dT = td - tr;
            if (!(P > 0)) {
                return CalcResult.failure("La puissance doit être positive.");
            }
            if (!(dT > 0)) {
                return CalcResult.failure("Le départ doit être plus chaud que le retour (ΔT > 0).");
            }
            var nb = max(1, i.num("nb").rounded());
            var tm = (td + tr) / 2;
            var f = fluide(i.str("fluide"), tm);
            var qm = P / (f.cp * 1000 * dT);
            var qv = qm / f.rho;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Débit volumique", value: Fmt.n(qv * 3600, 3), unit: "m³/h", highlight: true), new KeyResult(label: "Débit volumique", value: Fmt.n(qv * 1000, 3), unit: "L/s"), new KeyResult(label: "Débit massique", value: Fmt.n(qm * 3600, 1), unit: "kg/h"), new KeyResult(label: "Débit par émetteur", value: Fmt.n(qv * 3600000 / nb, 1), unit: "L/h"), ];
            r.steps = [new Step(label: "Propriétés du fluide à θm = (θd + θr)/2", formula: $"θm = ({(Fmt.n(td))} + {(Fmt.n(tr))}) / 2", substituted: $"{(i.choiceLabel("fluide"))} : ρ = {(Fmt.n(f.rho, 1))} kg/m³ ; cp = {(Fmt.n(f.cp, 2))} kJ/kg·K", result: $"θm = {(Fmt.n(tm, 1))} °C"), new Step(label: "Débit massique", formula: "qm = Φ / (cp × ΔT)", substituted: $"qm = {(Fmt.n(P, 0))} / ({(Fmt.n(f.cp * 1000, 0))} × {(Fmt.n(dT, 1))})", result: $"qm = {(Fmt.n(qm, 4))} kg/s"), new Step(label: "Débit volumique", formula: "qv = qm / ρ", substituted: $"qv = {(Fmt.n(qm, 4))} / {(Fmt.n(f.rho, 1))}", result: $"qv = {(Fmt.n(qv * 3600, 3))} m³/h = {(Fmt.n(qv * 1000, 3))} L/s"), ];
            List<List<string>> rows = [];
            int? hl = default;
            foreach (var (k, d) in new[] { 5.0, 7, 10, 15, 20, 25, 30 }.ToList().enumerated()) {
                var ff = fluide(i.str("fluide"), td - d / 2);
                var q = P / (ff.cp * 1000 * d) / ff.rho;
                if (abs(d - dT) < 0.01) {
                    hl = k;
                }
                rows.append([Fmt.u(d, "K", 0), Fmt.n(q * 3600, 3), Fmt.n(q * 1000, 3)]);
            }
            r.tables = [new ResultTable(title: "Débit selon l'écart de température (même départ)", headers: ["ΔT", "m³/h", "L/s"], rows: rows, highlightRow: hl)];
            r.notes = ["Repère : 1 kW avec ΔT = 20 K ≈ 43 L/h d'eau ; plancher chauffant ΔT 5 à 7 K, radiateurs BT 10 K, radiateurs HT 15 à 20 K."];
            return r;
        }
    }
    public sealed class ChaufDiametre : Calculator {
        public override string id => "chauf.diametre";
        public override string title => "Diamètre de tuyauterie";
        public override Category category => Cat.chauffage;
        public override string summary => "Choix du diamètre d'une canalisation de chauffage selon la vitesse maximale et la perte de charge linéique admissible.";
        public override List<string> references => ["NF EN 12828 (conception des installations de chauffage à eau)", "Équation de Darcy-Weisbach, Colebrook-White / Blasius", "NF EN 10255, NF EN 1057, NF EN ISO 15875 (dimensions des tubes)"];
        public override List<string> limits => ["Écoulement isotherme, fluide à la température moyenne saisie", "Rugosités de tubes neufs ; prévoir une marge pour l'encrassement des réseaux acier", "Pertes de charge singulières non incluses (calculateur « Pertes singulières »)"];
        public override List<Field> fields => [Field.number("q", "Débit", unit: "m³/h", 0.86, min: 0.001, step: 0.01, group: "Débit"), Field.number("t", "Température moyenne du fluide", unit: "°C", 60, min: 0, max: 110, group: "Débit"), Field.choice("fluide", "Fluide", choixFluides, "eau", group: "Débit"), Field.choice("mat", "Matériau", choixMateriauxTube, "cuivre", group: "Tube"), Field.number("vmax", "Vitesse maximale", unit: "m/s", 1.0, min: 0.1, max: 3, step: 0.1, group: "Critères", help: "Repères : 0,5 m/s en terminal (bruit), 1 m/s en distribution, 1,5–2 m/s en chaufferie"), Field.number("rmax", "Perte de charge linéique maximale", unit: "Pa/m", 200, min: 10, step: 10, group: "Critères", help: "Usuel 100 à 200 Pa/m (1 à 2 mmCE/m)"), Field.choice("loi", "Loi de frottement", [new Choice("colebrook", "Colebrook-White"), new Choice("blasius", "Blasius (tube lisse)")], "colebrook", group: "Critères"), Field.number("longueur", "Longueur du tronçon", unit: "m", 20, min: 0, group: "Critères"), ];
        public override CalcResult compute(Inputs i) {
            var q = i.num("q") / 3600;
            var vmax = i.num("vmax");
            var rmax = i.num("rmax");
            var L = max(0, i.num("longueur"));
            if (!((q > 0) && (vmax > 0) && (rmax > 0))) {
                return CalcResult.failure("Débit, vitesse et perte de charge maximales doivent être positifs.");
            }
            var mat = i.str("mat");
            if (!(((tubes.get(mat)) is {} serie) && ((rugosites.getV(mat)) is {} rug))) {
                return CalcResult.failure("Matériau inconnu.");
            }
            var f = fluide(i.str("fluide"), i.num("t"));
            var cole = i.str("loi") == "colebrook";
            List<List<string>> rows = [];
            int? hl = default;
            (string nom, double di, (double v, double re, double lam, double r) h)? choisi = default;
            foreach (var t in serie) {
                var h = hydro(qM3s: q, diMm: t.di, f: f, rugMm: rug, colebrook: cole);
                var ok = h.v <= vmax && h.r <= rmax;
                if (ok && choisi == null) {
                    choisi = (t.nom, t.di, h);
                    hl = rows.count();
                }
                rows.append([t.nom, Fmt.n(t.di, 1), Fmt.n(h.v, 2), Fmt.n(h.re, 0), Fmt.n(h.r, 0), ok ? "OK" : (h.v > vmax ? "Vitesse" : "R trop fort")]);
            }
            if (!((choisi) is {} c)) {
                return CalcResult.failure("Aucun diamètre de la série ne convient : débit trop élevé pour ce matériau.");
            }
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Diamètre retenu", value: c.nom, unit: "", highlight: true), new KeyResult(label: "Diamètre intérieur", value: Fmt.n(c.di, 1), unit: "mm"), new KeyResult(label: "Vitesse", value: Fmt.n(c.h.v, 2), unit: "m/s"), new KeyResult(label: "Perte de charge linéique R", value: Fmt.n(c.h.r, 0), unit: "Pa/m"), new KeyResult(label: "Perte de charge du tronçon", value: Fmt.n(c.h.r * L / 1000, 2), unit: "kPa"), ];
            r.checks = [checkLE("Vitesse d'écoulement", c.h.v, vmax, unit: "m/s", decimals: 2), checkLE("Perte de charge linéique", c.h.r, rmax, unit: "Pa/m", decimals: 0)];
            var d = c.di / 1000;
            r.steps = [new Step(label: "Vitesse", formula: "v = 4 qv / (π d²)", substituted: $"v = 4 × {(Fmt.n(q, 6))} / (π × {(Fmt.n(d, 4))}²)", result: $"v = {(Fmt.n(c.h.v, 3))} m/s"), new Step(label: "Nombre de Reynolds", formula: "Re = v × d / ν", substituted: $"Re = {(Fmt.n(c.h.v, 3))} × {(Fmt.n(d, 4))} / {(Fmt.n(f.nu * 1e6, 3))}·10⁻⁶", result: $"Re = {(Fmt.n(c.h.re, 0))}"), new Step(label: "Coefficient de frottement", formula: c.h.re < 2300 ? "λ = 64 / Re (laminaire)" : (cole ? "1/√λ = −2 log(ε/(3,7 d) + 2,51/(Re √λ))" : "λ = 0,3164 / Re^0,25"), substituted: cole ? $"ε = {(Fmt.n(rug, 4))} mm ; ε/d = {(Fmt.n(rug / c.di, 6))}" : "", result: $"λ = {(Fmt.n(c.h.lam, 4))}"), new Step(label: "Perte de charge linéique (Darcy-Weisbach)", formula: "R = λ / d × ρ v² / 2", substituted: $"R = {(Fmt.n(c.h.lam, 4))} / {(Fmt.n(d, 4))} × {(Fmt.n(f.rho, 1))} × {(Fmt.n(c.h.v, 3))}² / 2", result: $"R = {(Fmt.n(c.h.r, 1))} Pa/m ; ΔP = R × L = {(Fmt.n(c.h.r * L, 0))} Pa"), ];
            r.tables = [new ResultTable(title: $"Diamètres candidats — {(i.choiceLabel("mat"))}", headers: ["Tube", "di (mm)", "v (m/s)", "Re", "R (Pa/m)", "Statut"], rows: rows, highlightRow: hl)];
            return r;
        }
    }
    public sealed class ChaufDebitMax : Calculator {
        public override string id => "chauf.debit-max";
        public override string title => "Débit maximal par diamètre";
        public override Category category => Cat.chauffage;
        public override string summary => "Débit et puissance transportables par chaque diamètre d'une série de tubes pour une vitesse et une perte de charge limites.";
        public override List<string> references => ["NF EN 12828", "Équation de Darcy-Weisbach, Colebrook-White", "NF EN 10255, NF EN 1057, NF EN ISO 15875 (dimensions des tubes)"];
        public override List<string> limits => ["Fluide : eau ou glycol à la température moyenne saisie ; tubes neufs", "Le débit maximal est le plus petit des deux critères (vitesse, perte de charge linéique)"];
        public override List<Field> fields => [Field.choice("mat", "Matériau", choixMateriauxTube, "cuivre", group: "Tube"), Field.number("vmax", "Vitesse maximale", unit: "m/s", 1.0, min: 0.1, max: 3, step: 0.1, group: "Critères"), Field.number("rmax", "Perte de charge linéique maximale", unit: "Pa/m", 200, min: 10, step: 10, group: "Critères"), Field.number("t", "Température moyenne", unit: "°C", 60, min: 0, max: 110, group: "Fluide"), Field.choice("fluide", "Fluide", choixFluides, "eau", group: "Fluide"), Field.number("dt", "Écart départ/retour (pour la puissance)", unit: "K", 20, min: 1, max: 60, group: "Fluide"), Field.number("di", "Diamètre intérieur à évaluer", unit: "mm", 20, min: 3, max: 400, group: "Tube", help: "Résultat principal pour ce diamètre (ex. cuivre 22 × 1 → 20 mm)"), ];
        public override CalcResult compute(Inputs i) {
            var vmax = i.num("vmax");
            var rmax = i.num("rmax");
            var dt = i.num("dt");
            if (!((vmax > 0) && (rmax > 0) && (dt > 0))) {
                return CalcResult.failure("Vitesse, perte de charge et écart de température doivent être positifs.");
            }
            var mat = i.str("mat");
            if (!(((tubes.get(mat)) is {} serie) && ((rugosites.getV(mat)) is {} rug))) {
                return CalcResult.failure("Matériau inconnu.");
            }
            var f = fluide(i.str("fluide"), i.num("t"));
            (double q, string crit) qmax(double di) {
                var d = di / 1000;
                var qv = vmax * Math.PI * d * d / 4;
                if (hydro(qM3s: qv, diMm: di, f: f, rugMm: rug, colebrook: true).r <= rmax) {
                    return (qv, "vitesse");
                }
                var lo = 0.0;
                var hi = qv;
                for (int _k = 0; _k < 60; _k++) {
                    var mid = (lo + hi) / 2;
                    if (hydro(qM3s: mid, diMm: di, f: f, rugMm: rug, colebrook: true).r <= rmax) {
                        lo = mid;
                    } else {
                        hi = mid;
                    }
                }
                return (lo, "perte de charge");
            }
            List<List<string>> rows = [];
            int? hl = default;
            foreach (var t in serie) {
                var m_ = qmax(t.di);
                if (abs(t.di - i.num("di")) < 0.05) {
                    hl = rows.count();
                }
                rows.append([t.nom, Fmt.n(t.di, 1), Fmt.n(m_.q * 3600, 3), Fmt.n(m_.q * 1000, 3), Fmt.n(m_.q * f.rho * f.cp * dt, 1), m_.crit]);
            }
            var di = i.num("di");
            if (!(di > 0)) {
                return CalcResult.failure("Diamètre intérieur invalide.");
            }
            var m = qmax(di);
            var h = hydro(qM3s: m.q, diMm: di, f: f, rugMm: rug, colebrook: true);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: $"Débit maximal (di = {(Fmt.n(di, 1))} mm)", value: Fmt.n(m.q * 3600, 3), unit: "m³/h", highlight: true), new KeyResult(label: "Débit maximal", value: Fmt.n(m.q * 1000, 3), unit: "L/s"), new KeyResult(label: $"Puissance transportable (ΔT {(Fmt.n(dt, 0))} K)", value: Fmt.n(m.q * f.rho * f.cp * dt, 1), unit: "kW"), new KeyResult(label: "Critère dimensionnant", value: m.crit, unit: ""), ];
            r.steps = [new Step(label: "Débit limité par la vitesse", formula: "qv = vmax × π d² / 4", substituted: $"qv = {(Fmt.n(vmax, 2))} × π × {(Fmt.n(di / 1000, 4))}² / 4", result: $"qv = {(Fmt.n(vmax * Math.PI * pow(di / 1000, 2) / 4 * 3600, 3))} m³/h"), new Step(label: "Vérification de la perte de charge (Darcy-Weisbach / Colebrook)", formula: "R = λ / d × ρ v² / 2 ≤ Rmax", substituted: $"v = {(Fmt.n(h.v, 3))} m/s ; λ = {(Fmt.n(h.lam, 4))}", result: $"R = {(Fmt.n(h.r, 0))} Pa/m (Rmax = {(Fmt.n(rmax, 0))})"), new Step(label: "Puissance transportable", formula: "Φ = qv × ρ × cp × ΔT", substituted: $"Φ = {(Fmt.n(m.q, 6))} × {(Fmt.n(f.rho, 1))} × {(Fmt.n(f.cp, 2))} × {(Fmt.n(dt, 0))}", result: $"Φ = {(Fmt.n(m.q * f.rho * f.cp * dt, 2))} kW"), ];
            r.tables = [new ResultTable(title: $"Débits maximaux — {(i.choiceLabel("mat"))}", headers: ["Tube", "di (mm)", "m³/h", "L/s", "kW", "Critère"], rows: rows, highlightRow: hl)];
            return r;
        }
    }
    public static readonly List<double> serieKvs = [0.63, 1, 1.6, 2.5, 4, 6.3, 10, 16, 25, 40];
    public sealed class ChaufKvVanne : Calculator {
        public override string id => "chauf.kv-vanne";
        public override string title => "Kv de vanne et autorité";
        public override Category category => Cat.chauffage;
        public override string summary => "Coefficient Kv d'une vanne de régulation, choix du Kvs normalisé et autorité de la vanne sur son circuit.";
        public override List<string> references => ["NF EN 60534-2-3 (vannes de régulation — coefficient de débit)", "NF EN 60534-1 (définitions Kv / Kvs)", "Guide AICVF / CIBSE : autorité de vanne a ≥ 0,5"];
        public override List<string> limits => ["Liquide incompressible, écoulement non cavitant, Kv = Q √(ρ/ρ0 / ΔP)", "Kvs choisi dans la série R5 (0,63 à 40 m³/h) au plus proche en échelle logarithmique"];
        public override List<Field> fields => [Field.number("q", "Débit nominal Q", unit: "m³/h", 1.5, min: 0.001, step: 0.1, group: "Circuit"), Field.number("dpv", "Perte de charge visée dans la vanne ΔPv", unit: "bar", 0.25, min: 0.001, step: 0.05, group: "Circuit"), Field.number("dpc", "Perte de charge du circuit à débit variable ΔPc", unit: "bar", 0.15, min: 0, step: 0.05, group: "Circuit", help: "Partie du circuit dont le débit varie avec l'ouverture de la vanne (hors vanne)"), Field.number("rho", "Masse volumique du fluide", unit: "kg/m³", 1000, min: 500, max: 1500, group: "Fluide"), ];
        public override CalcResult compute(Inputs i) {
            var Q = i.num("q");
            var dpv = i.num("dpv");
            var dpc = max(0, i.num("dpc"));
            var rho = i.num("rho");
            if (!((Q > 0) && (dpv > 0) && (rho > 0))) {
                return CalcResult.failure("Débit, ΔP vanne et masse volumique doivent être positifs.");
            }
            var sg = rho / 1000;
            var kv = Q * (sg / dpv).squareRoot();
            var kvs = serieKvs.min((a0, a1) => abs(log(a0 / kv)) < abs(log(a1 / kv))) ?? kv;
            var dpReel = sg * pow(Q / kvs, 2);
            var a = dpReel / (dpReel + dpc);
            var aTh = dpv / (dpv + dpc);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Kvs normalisé retenu", value: Fmt.n(kvs, 2), unit: "m³/h", highlight: true), new KeyResult(label: "Kv calculé", value: Fmt.n(kv, 2), unit: "m³/h"), new KeyResult(label: "ΔP réelle dans la vanne (Kvs)", value: Fmt.n(dpReel, 3), unit: "bar"), new KeyResult(label: "Autorité réelle a", value: Fmt.n(a, 2), unit: ""), ];
            Status st = a >= 0.5 ? Status.ok : (a >= 0.25 ? Status.warning : Status.fail);
            r.checks = [new Check(label: "Autorité de la vanne", computed: Fmt.n(a, 2), limit: "≥ 0,50 (0,25 mini)", status: st)];
            if (kv >(serieKvs.lastV() ?? 40) * 1.3 || kv < (serieKvs.firstV() ?? 0.63) / 1.3) {
                r.checks.append(new Check(label: "Kv dans la plage de la série R5", computed: Fmt.n(kv, 2), limit: "0,63 à 40 m³/h", status: Status.warning));
            }
            r.steps = [new Step(label: "Coefficient de débit", formula: "Kv = Q × √(ρ/ρ0 / ΔPv)", substituted: $"Kv = {(Fmt.n(Q, 3))} × √({(Fmt.n(sg, 3))} / {(Fmt.n(dpv, 3))})", result: $"Kv = {(Fmt.n(kv, 3))} m³/h"), new Step(label: "Choix du Kvs normalisé (série R5)", formula: "Kvs ≈ Kv", substituted: "", result: $"Kvs = {(Fmt.n(kvs, 2))} m³/h"), new Step(label: "Perte de charge réelle", formula: "ΔPv = ρ/ρ0 × (Q / Kvs)²", substituted: $"ΔPv = {(Fmt.n(sg, 3))} × ({(Fmt.n(Q, 3))} / {(Fmt.n(kvs, 2))})²", result: $"ΔPv = {(Fmt.n(dpReel, 3))} bar"), new Step(label: "Autorité", formula: "a = ΔPv / (ΔPv + ΔPc)", substituted: $"a = {(Fmt.n(dpReel, 3))} / ({(Fmt.n(dpReel, 3))} + {(Fmt.n(dpc, 3))})", result: $"a = {(Fmt.n(a, 2))} (visée : {(Fmt.n(aTh, 2))})"), ];
            List<List<string>> rows = [];
            int? hl = default;
            foreach (var (k, s) in serieKvs.enumerated()) {
                var dp = sg * pow(Q / s, 2);
                if (s == kvs) {
                    hl = k;
                }
                rows.append([Fmt.n(s, 2), Fmt.n(dp, 3), Fmt.n(dp * 100, 1), Fmt.n(dp / (dp + dpc), 2)]);
            }
            r.tables = [new ResultTable(title: "Série de Kvs", headers: ["Kvs (m³/h)", "ΔPv (bar)", "ΔPv (kPa)", "Autorité"], rows: rows, highlightRow: hl)];
            r.notes = ["En pratique on choisit souvent le Kvs immédiatement inférieur au Kv calculé pour garantir l'autorité, au prix d'une ΔP plus élevée."];
            return r;
        }
    }
    public sealed class ChaufBouteille : Calculator {
        public override string id => "chauf.bouteille-decouplage";
        public override string title => "Bouteille de découplage";
        public override Category category => Cat.chauffage;
        public override string summary => "Diamètre et hauteur d'une bouteille de découplage hydraulique (vitesse 0,1 m/s et règle des 3d), 1 à 4 circuits secondaires.";
        public override List<string> references => ["Règles de l'art (guides AICVF, Recknagel) : vitesse ≤ 0,1–0,2 m/s, règle des 3d", "NF EN 12828 (conception des installations de chauffage à eau)"];
        public override List<string> limits => ["Dimensionnement de pré-étude : vérifier avec la documentation du fabricant", "Règle des 3d : D = 3 × d (d = diamètre intérieur du plus gros piquage), piquages espacés d'au moins 3d en hauteur selon la pratique courante", "Diamètre des piquages estimé à 1 m/s s'il n'est pas saisi"];
        public override List<Field> fields => [Field.number("qp", "Débit primaire (générateurs)", unit: "m³/h", 3.5, min: 0, step: 0.1, group: "Primaire"), Field.number("nc", "Nombre de circuits secondaires", unit: "", 2, min: 1, max: 4, step: 1, group: "Secondaires"), Field.number("q1", "Débit circuit 1", unit: "m³/h", 2.0, min: 0, step: 0.1, group: "Secondaires"), Field.number("q2", "Débit circuit 2", unit: "m³/h", 1.5, min: 0, step: 0.1, group: "Secondaires"), Field.number("q3", "Débit circuit 3", unit: "m³/h", 0, min: 0, step: 0.1, group: "Secondaires"), Field.number("q4", "Débit circuit 4", unit: "m³/h", 0, min: 0, step: 0.1, group: "Secondaires"), Field.number("v", "Vitesse verticale admissible", unit: "m/s", 0.1, min: 0.02, max: 0.5, step: 0.01, group: "Critères"), Field.number("dpiq", "Diamètre intérieur du plus gros piquage (0 = calculé)", unit: "mm", 0, min: 0, group: "Critères"), ];
        public override CalcResult compute(Inputs i) {
            var nc = Int(min(max(i.num("nc").rounded(), 1), 4));
            var qs = (rangeC(1, nc)).map(a0 => max(0, i.num($"q{(a0)}")));
            var qsec = qs.reduce(0.0, (x_, y_) => x_ + y_);
            var qp = max(0, i.num("qp"));
            var v = i.num("v");
            var qmax = max(qp, qsec);
            var qPiq = max(qp, qs.maxV() ?? 0);
            if (!((qmax > 0) && (v > 0))) {
                return CalcResult.failure("Saisir des débits et une vitesse positifs.");
            }
            var dV = (4 * qmax / 3600 / (Math.PI * v)).squareRoot() * 1000;
            var dPiqCalc = (4 * qPiq / 3600 / (Math.PI * 1.0)).squareRoot() * 1000;
            var dPiq = i.num("dpiq") > 0 ? i.num("dpiq") : dPiqCalc;
            var d3 = 3 * dPiq;
            var D = max(dV, d3);
            List<(string, double)> dns = [("DN 50", 53.1), ("DN 65", 68.9), ("DN 80", 80.9), ("DN 100", 105.3), ("DN 125", 129.7), ("DN 150", 155.4), ("DN 200", 206.5), ("DN 250", 260.4), ("DN 300", 309.7), ("DN 350", 339.6), ("DN 400", 388.8)];
            var dn = dns.firstV(a0 => a0.Item2 >= D);
            var Dr = dn?.Item2 ?? D;
            var vReel = qmax / 3600 / (Math.PI * pow(Dr / 1000, 2) / 4);
            var nPiq = max(2, nc);
            var H = Double(nPiq - 1) * 3 * dPiq + 2 * Dr;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Diamètre de bouteille retenu", value: dn?.Item1 ?? $"Ø {(Fmt.n(D, 0))} mm (hors série)", unit: "", highlight: true), new KeyResult(label: "Diamètre intérieur minimal", value: Fmt.n(D, 0), unit: "mm"), new KeyResult(label: "Débit dimensionnant", value: Fmt.n(qmax, 2), unit: "m³/h"), new KeyResult(label: "Vitesse réelle dans la bouteille", value: Fmt.n(vReel, 3), unit: "m/s"), new KeyResult(label: "Hauteur indicative", value: Fmt.n(H, 0), unit: "mm"), ];
            r.checks = [checkLE("Vitesse verticale", vReel, v, unit: "m/s", decimals: 3)];
            if (qp < qsec) {
                r.checks.append(new Check(label: "Débit primaire ≥ Σ débits secondaires", computed: Fmt.u(qp, "m³/h", 2), limit: $"≥ {(Fmt.u(qsec, "m³/h", 2))}", status: Status.warning));
            }
            r.steps = [new Step(label: "Débit dimensionnant", formula: "Qmax = max(Qprim ; Σ Qsec)", substituted: $"Qmax = max({(Fmt.n(qp, 2))} ; " + qs.map(a0 => Fmt.n(a0, 2)).joined(" + ") + ")", result: $"Qmax = {(Fmt.n(qmax, 2))} m³/h"), new Step(label: "Critère de vitesse", formula: "D = √(4 Qmax / (π v))", substituted: $"D = √(4 × {(Fmt.n(qmax / 3600, 5))} / (π × {(Fmt.n(v, 2))}))", result: $"D = {(Fmt.n(dV, 0))} mm"), new Step(label: "Diamètre du plus gros piquage", formula: i.num("dpiq") > 0 ? "d saisi" : "d = √(4 Q / (π × 1 m/s))", substituted: i.num("dpiq") > 0 ? "" : $"d = √(4 × {(Fmt.n(qPiq / 3600, 5))} / π)", result: $"d = {(Fmt.n(dPiq, 1))} mm"), new Step(label: "Règle des 3d", formula: "D ≥ 3 × d", substituted: $"D ≥ 3 × {(Fmt.n(dPiq, 1))}", result: $"D ≥ {(Fmt.n(d3, 0))} mm"), new Step(label: "Hauteur indicative", formula: "H = (n − 1) × 3d + 2 D (n = piquages du côté le plus chargé)", substituted: $"H = {(nPiq - 1)} × 3 × {(Fmt.n(dPiq, 1))} + 2 × {(Fmt.n(Dr, 1))}", result: $"H ≈ {(Fmt.n(H, 0))} mm"), ];
            r.notes = ["Prévoir purgeur en partie haute et vidange / pot à boues en partie basse.", "Raccorder les départs en partie haute et les retours en partie basse ; décaler les piquages primaire/secondaire d'au moins 3d."];
            return r;
        }
    }
    public sealed class ChaufRadiateur : Calculator {
        public override string id => "chauf.radiateur";
        public override string title => "Puissance réelle d'un radiateur";
        public override Category category => Cat.chauffage;
        public override string summary => "Puissance émise par un radiateur hors des conditions nominales EN 442 (75/65/20, ΔT 50 K) selon le régime d'eau réel.";
        public override List<string> references => ["NF EN 442-2 (radiateurs et convecteurs — méthodes d'essai et d'évaluation), Φ = Φ50 × (ΔT/50)^n", "NF EN 442-2 § 5 : ΔT logarithmique, arithmétique admis si (θr − θi)/(θd − θi) ≥ 0,7"];
        public override List<string> limits => ["Exposant n à prendre sur la fiche du fabricant (1,25 à 1,35 pour les radiateurs, 1,4 à 1,5 pour les convecteurs)", "Conditions nominales EN 442 : 75/65/20 °C"];
        public override List<Field> fields => [Field.number("pnom", "Puissance nominale Φ50 (75/65/20)", unit: "W", 1500, min: 1, group: "Radiateur"), Field.number("n", "Exposant n", unit: "", 1.3, min: 1, max: 2, step: 0.01, group: "Radiateur"), Field.number("td", "Température de départ", unit: "°C", 55, min: 20, max: 110, group: "Régime réel"), Field.number("tr", "Température de retour", unit: "°C", 45, min: 15, max: 110, group: "Régime réel"), Field.number("ti", "Température ambiante", unit: "°C", 20, min: 5, max: 30, group: "Régime réel"), Field.choice("methode", "Écart de température", [new Choice("log", "Logarithmique (EN 442)"), new Choice("arith", "Arithmétique")], "log", group: "Régime réel"), Field.number("besoin", "Besoin de la pièce (0 = non vérifié)", unit: "W", 0, min: 0, group: "Vérification"), ];
        public override CalcResult compute(Inputs i) {
            var pn = i.num("pnom");
            var n = i.num("n");
            var td = i.num("td");
            var tr = i.num("tr");
            var ti = i.num("ti");
            if (!((pn > 0) && (n > 0))) {
                return CalcResult.failure("Puissance nominale et exposant doivent être positifs.");
            }
            if (!((td >= tr) && (tr > ti))) {
                return CalcResult.failure("Il faut θdépart ≥ θretour > θambiante.");
            }
            var dtA = (td + tr) / 2 - ti;
            var dtL = td == tr ? td - ti : (td - tr) / log((td - ti) / (tr - ti));
            var logm = i.str("methode") == "log";
            var dt = logm ? dtL : dtA;
            var f = pow(dt / 50, n);
            var p = pn * f;
            var ratio = (tr - ti) / (td - ti);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Puissance réelle émise", value: Fmt.n(p, 0), unit: "W", highlight: true), new KeyResult(label: "Facteur de correction", value: Fmt.n(f, 3), unit: ""), new KeyResult(label: "ΔT retenu", value: Fmt.n(dt, 2), unit: "K"), new KeyResult(label: "ΔT log / arithmétique", value: $"{(Fmt.n(dtL, 2))} / {(Fmt.n(dtA, 2))}", unit: "K"), new KeyResult(label: "Débit d'eau correspondant", value: Fmt.n(td > tr ? p / (4190 * (td - tr)) * 3600 : 0, 1), unit: "kg/h"), ];
            if (!logm && ratio < 0.7) {
                r.checks.append(new Check(label: "Validité de l'écart arithmétique", computed: Fmt.n(ratio, 2), limit: "≥ 0,70 (sinon ΔT log)", status: Status.warning));
            }
            if (i.num("besoin") > 0) {
                r.checks.append(checkGE("Puissance émise ≥ besoin", p, i.num("besoin"), unit: "W", decimals: 0));
                r.keyResults.append(new KeyResult(label: "Φ50 nécessaire pour le besoin", value: Fmt.n(i.num("besoin") / f, 0), unit: "W"));
            }
            r.steps = [new Step(label: "Écart logarithmique", formula: "ΔTlog = (θd − θr) / ln((θd − θi)/(θr − θi))", substituted: $"ΔTlog = ({(Fmt.n(td))} − {(Fmt.n(tr))}) / ln({(Fmt.n(td - ti))} / {(Fmt.n(tr - ti))})", result: $"ΔTlog = {(Fmt.n(dtL, 2))} K"), new Step(label: "Écart arithmétique", formula: "ΔTar = (θd + θr)/2 − θi", substituted: $"ΔTar = ({(Fmt.n(td))} + {(Fmt.n(tr))})/2 − {(Fmt.n(ti))}", result: $"ΔTar = {(Fmt.n(dtA, 2))} K"), new Step(label: "Puissance réelle", formula: "Φ = Φ50 × (ΔT / 50)^n", substituted: $"Φ = {(Fmt.n(pn, 0))} × ({(Fmt.n(dt, 2))} / 50)^{(Fmt.n(n, 2))}", result: $"Φ = {(Fmt.n(p, 0))} W"), ];
            List<List<string>> rows = [];
            foreach (var (d, rr) in new[] { (90.0, 70.0), (80, 60), (75, 65), (70, 50), (60, 40), (55, 45), (50, 40), (45, 35), (40, 30), (35, 30) }.ToList()) {
                if (!(rr > ti)) continue;
                var l = (d - rr) / log((d - ti) / (rr - ti));
                var dd = logm ? l : (d + rr) / 2 - ti;
                rows.append([$"{(Fmt.n(d, 0))}/{(Fmt.n(rr, 0))}/{(Fmt.n(ti, 0))}", Fmt.n(dd, 1), Fmt.n(pow(dd / 50, n), 3), Fmt.n(pn * pow(dd / 50, n), 0)]);
            }
            r.tables = [new ResultTable(title: "Puissance selon le régime", headers: ["Régime", "ΔT (K)", "Facteur", "Φ (W)"], rows: rows)];
            return r;
        }
    }
    public sealed class ChaufPertesSingulieres : Calculator {
        public override string id => "chauf.pertes-singulieres";
        public override string title => "Pertes de charge singulières";
        public override Category category => Cat.chauffage;
        public override string summary => "Somme des pertes de charge des accessoires d'un tronçon : ΔP = ΣK × ρv²/2.";
        public override List<string> references => ["Idel'cik, Mémento des pertes de charge (coefficients K)", "Recknagel, Manuel pratique du génie climatique (valeurs ζ usuelles)"];
        public override List<string> limits => ["Coefficients K moyens, indicatifs : utiliser les valeurs du fabricant (Kv) pour les robinetteries", "Vitesse de référence : celle du tube du tronçon"];
        public static readonly List<(string id, string nom, double k, double def)> accessoires = [("coude90", "Coude 90° standard (r/d ≈ 1)", 1.0, 6), ("coude90gr", "Coude 90° grand rayon (r/d ≥ 2)", 0.5, 0), ("coude45", "Coude 45°", 0.4, 0), ("teDir", "Té, passage direct", 0.5, 2), ("teDeriv", "Té, dérivation", 1.5, 1), ("vanneBoisseau", "Vanne à boisseau sphérique ouverte", 0.2, 2), ("robArret", "Robinet d'arrêt à soupape droit", 4.0, 0), ("clapet", "Clapet anti-retour", 2.5, 0), ("robRadiateur", "Robinet de radiateur", 4.0, 1), ("reduction", "Réduction / élargissement", 0.5, 0), ("chaudiere", "Traversée de chaudière / échangeur", 2.5, 0), ("radiateur", "Radiateur", 2.5, 1), ];
        public override List<Field> fields { get {
                List<Field> f = [Field.number("q", "Débit", unit: "m³/h", 0.5, min: 0.001, step: 0.05, group: "Tronçon"), Field.number("di", "Diamètre intérieur", unit: "mm", 16, min: 3, group: "Tronçon"), Field.number("rho", "Masse volumique", unit: "kg/m³", 983, min: 500, max: 1500, group: "Tronçon"), ];
                foreach (var a in accessoires) {
                    f.append(Field.number($"n_{(a.id)}", $"{(a.nom)} (K = {(Fmt.n(a.k, 1))})", unit: "u", a.def, min: 0, step: 1, group: "Accessoires"));
                }
                f.append(Field.number("kAutre", "Autres ΣK", unit: "", 0, min: 0, step: 0.1, group: "Accessoires"));
                return f;
        } }
        public override CalcResult compute(Inputs i) {
            var q = i.num("q") / 3600;
            var d = i.num("di") / 1000;
            var rho = i.num("rho");
            if (!((q > 0) && (d > 0) && (rho > 0))) {
                return CalcResult.failure("Débit, diamètre et masse volumique doivent être positifs.");
            }
            var v = q / (Math.PI * d * d / 4);
            var pd = rho * v * v / 2;
            List<List<string>> rows = [];
            var sk = 0.0;
            foreach (var a in accessoires) {
                var n = max(0, i.num($"n_{(a.id)}").rounded());
                if (!(n > 0)) {
                    continue;
                }
                sk += n * a.k;
                rows.append([a.nom, Fmt.n(n, 0), Fmt.n(a.k, 2), Fmt.n(n * a.k, 2), Fmt.n(n * a.k * pd, 0)]);
            }
            var ka = max(0, i.num("kAutre"));
            if (ka > 0) {
                sk += ka;
                rows.append(["Autres", "—", "—", Fmt.n(ka, 2), Fmt.n(ka * pd, 0)]);
            }
            var dp = sk * pd;
            rows.append(["Total", "—", "—", Fmt.n(sk, 2), Fmt.n(dp, 0)]);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Pertes de charge singulières", value: Fmt.n(dp / 1000, 2), unit: "kPa", highlight: true), new KeyResult(label: "Soit", value: Fmt.n(dp / 9806.65 * 1000, 0), unit: "mmCE"), new KeyResult(label: "Somme des coefficients ΣK", value: Fmt.n(sk, 2), unit: ""), new KeyResult(label: "Vitesse", value: Fmt.n(v, 2), unit: "m/s"), new KeyResult(label: "Pression dynamique ρv²/2", value: Fmt.n(pd, 0), unit: "Pa"), ];
            r.steps = [new Step(label: "Vitesse", formula: "v = 4 qv / (π d²)", substituted: $"v = 4 × {(Fmt.n(q, 6))} / (π × {(Fmt.n(d, 4))}²)", result: $"v = {(Fmt.n(v, 3))} m/s"), new Step(label: "Pression dynamique", formula: "pd = ρ v² / 2", substituted: $"pd = {(Fmt.n(rho, 0))} × {(Fmt.n(v, 3))}² / 2", result: $"pd = {(Fmt.n(pd, 1))} Pa"), new Step(label: "Pertes singulières", formula: "ΔP = ΣK × pd", substituted: $"ΔP = {(Fmt.n(sk, 2))} × {(Fmt.n(pd, 1))}", result: $"ΔP = {(Fmt.n(dp, 0))} Pa"), ];
            r.tables = [new ResultTable(title: "Détail des accessoires", headers: ["Accessoire", "Qté", "K", "n × K", "ΔP (Pa)"], rows: rows, highlightRow: rows.count() - 1)];
            return r;
        }
    }
    public static double coefDilatation(string fl, double tmax) {
        var eW = rhoEau(10) / rhoEau(tmax) - 1;
        var eW90 = rhoEau(10) / rhoEau(90) - 1;
        switch (fl) {
          case "meg30":
            return eW * 0.0457 / eW90;
          case "mpg30":
            return eW * 0.0489 / eW90;
          default:
            return eW * 0.0356 / eW90;
        }
    }
    public static readonly List<double> taillesVases = [8, 12, 18, 25, 35, 50, 80, 100, 140, 200, 250, 300, 400, 500, 600, 800, 1000, 1500];
    public sealed class ChaufVaseExpansion : Calculator {
        public override string id => "chauf.vase-expansion";
        public override string title => "Vase d'expansion";
        public override Category category => Cat.chauffage;
        public override string summary => "Volume nominal d'un vase d'expansion à membrane, pression de gonflage et pression de remplissage à froid d'une installation de chauffage fermée.";
        public override List<string> references => ["NF EN 12828+A1 § 4.6 et annexe D (vases d'expansion à membrane)", "NF EN 13831 (vases d'expansion fermés à membrane incorporée)", "DTU 65.11 (dispositifs de sécurité des installations de chauffage central)"];
        public override List<string> limits => ["Vase placé côté aspiration du circulateur, pression atmosphérique 1 bar", "Réserve d'eau mini VWR = max(0,5 % V ; 3 L) ; marge soupape max(0,5 bar ; 10 % psv)", "Coefficients de dilatation glycolés indicatifs (fiche fabricant à privilégier)", "Estimation du volume d'eau : ratios forfaitaires 11 L/kW (radiateurs) et 15 L/kW (plancher chauffant)"];
        public override List<Field> fields => [Field.choice("modeV", "Volume d'eau de l'installation", [new Choice("saisi", "Saisi"), new Choice("estime", "Estimé selon la puissance")], "saisi", group: "Installation"), Field.number("v", "Volume d'eau V", unit: "L", 150, min: 1, group: "Installation"), Field.number("pkw", "Puissance installée (estimation)", unit: "kW", 15, min: 0.1, group: "Installation"), Field.choice("emetteur", "Émetteurs (estimation)", [new Choice("rad", "Radiateurs (11 L/kW)"), new Choice("pc", "Plancher chauffant (15 L/kW)")], "rad", group: "Installation"), Field.choice("fluide", "Fluide", choixFluides, "eau", group: "Installation"), Field.number("tmax", "Température maximale de fonctionnement", unit: "°C", 90, min: 20, max: 110, group: "Installation"), Field.number("psv", "Pression de tarage de la soupape psv", unit: "bar", 3, min: 1, max: 10, step: 0.5, group: "Pressions"), Field.number("hst", "Hauteur statique Hst (vase → point haut)", unit: "m", 6, min: 0, max: 100, group: "Pressions"), Field.number("dh", "Dénivelé soupape au-dessus du vase Δh", unit: "m", 0, min: - 20, max: 20, group: "Pressions", help: "Positif si la soupape est plus haute que le vase (la pression au vase est alors supérieure)"), ];
        public override CalcResult compute(Inputs i) {
            var estime = i.str("modeV") == "estime";
            var ratio = i.str("emetteur") == "pc" ? 15.0 : 11.0;
            var V = estime ? i.num("pkw") * ratio : i.num("v");
            var tmax = i.num("tmax");
            var psv = i.num("psv");
            var hst = max(0, i.num("hst"));
            var dh = i.num("dh");
            if (!(V > 0)) {
                return CalcResult.failure("Le volume d'eau doit être positif.");
            }
            if (!(tmax > 10)) {
                return CalcResult.failure("La température maximale doit dépasser 10 °C.");
            }
            var e = coefDilatation(i.str("fluide"), tmax);
            var Vexp = V * e;
            var Vwr = max(0.005 * V, 3);
            var Ve = Vexp + Vwr;
            var p0 = max(0.5, 0.3 + hst / 10);
            var marge = max(0.5, 0.1 * psv);
            var pf = psv - marge + 0.098 * dh;
            if (!(pf > p0)) {
                return CalcResult.failure($"Pression finale ({(Fmt.n(pf, 2))} bar) ≤ pression de gonflage ({(Fmt.n(p0, 2))} bar) : augmenter la soupape ou réduire Hst.");
            }
            var EU = (pf - p0) / (pf + 1);
            var vmin = Ve / EU;
            if (!((taillesVases.firstV(a0 => a0 >= vmin - 1e-9)) is {} vn)) {
                return CalcResult.failure($"Volume minimal {(Fmt.n(vmin, 0))} L supérieur à 1500 L : prévoir plusieurs vases ou un maintien de pression.");
            }
            var gazChaud = vn * (p0 + 1) / (pf + 1);
            var eauFroid = vn - gazChaud - Vexp;
            var pi = (p0 + 1) * vn / (vn - eauFroid) - 1;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Volume nominal du vase", value: Fmt.n(vn, 0), unit: "L", highlight: true), new KeyResult(label: "Volume minimal calculé", value: Fmt.n(vmin, 1), unit: "L"), new KeyResult(label: "Pression de gonflage p0", value: Fmt.n(p0, 2), unit: "bar"), new KeyResult(label: "Pression de remplissage à froid", value: Fmt.n(pi, 2), unit: "bar"), new KeyResult(label: "Pression finale pe", value: Fmt.n(pf, 2), unit: "bar"), new KeyResult(label: "Volume d'expansion Ve", value: Fmt.n(Ve, 2), unit: "L"), new KeyResult(label: "Coefficient d'utilisation EU", value: Fmt.n(EU, 3), unit: ""), ];
            r.checks = [checkGE("Réserve d'eau à froid VWR", eauFroid, Vwr, unit: "L", decimals: 2), checkGE("Remplissage ≥ p0 + 0,2 bar", pi, p0 + 0.2, unit: "bar", decimals: 2), checkGE("Volume nominal ≥ volume minimal", vn, vmin, unit: "L", decimals: 1), ];
            List<Step> steps = [];
            if (estime) {
                steps.append(new Step(label: "Volume d'eau estimé", formula: "V = P × ratio", substituted: $"V = {(Fmt.n(i.num("pkw")))} × {(Fmt.n(ratio, 0))}", result: $"V = {(Fmt.n(V, 0))} L"));
            }
            steps.AddRange([new Step(label: "Coefficient de dilatation (10 °C → θmax)", formula: "e = ρ(10 °C) / ρ(θmax) − 1", substituted: $"{(i.choiceLabel("fluide"))}, θmax = {(Fmt.n(tmax, 0))} °C", result: $"e = {(Fmt.pct(e * 100, 2))}"), new Step(label: "Volume d'expansion", formula: "Ve = V × e + max(0,005 V ; 3 L)", substituted: $"Ve = {(Fmt.n(V, 1))} × {(Fmt.n(e, 4))} + {(Fmt.n(Vwr, 2))}", result: $"Ve = {(Fmt.n(Ve, 2))} L"), new Step(label: "Pression de gonflage", formula: "p0 = max(0,5 ; 0,3 + Hst/10)", substituted: $"p0 = max(0,5 ; 0,3 + {(Fmt.n(hst, 1))}/10)", result: $"p0 = {(Fmt.n(p0, 2))} bar"), new Step(label: "Pression finale au vase", formula: "pe = psv − max(0,5 ; 0,1 psv) + 0,098 × Δh", substituted: $"pe = {(Fmt.n(psv, 2))} − {(Fmt.n(marge, 2))} + 0,098 × {(Fmt.n(dh, 1))}", result: $"pe = {(Fmt.n(pf, 2))} bar"), new Step(label: "Coefficient d'utilisation", formula: "EU = (pe − p0) / (pe + 1)", substituted: $"EU = ({(Fmt.n(pf, 2))} − {(Fmt.n(p0, 2))}) / ({(Fmt.n(pf, 2))} + 1)", result: $"EU = {(Fmt.n(EU, 3))}"), new Step(label: "Volume nominal", formula: "Vn ≥ Ve / EU", substituted: $"Vn ≥ {(Fmt.n(Ve, 2))} / {(Fmt.n(EU, 3))} = {(Fmt.n(vmin, 1))} L", result: $"Vn = {(Fmt.n(vn, 0))} L (taille commerciale)"), new Step(label: "Pression de remplissage à froid", formula: "pi = (p0 + 1) × Vn / (Vn − VWR) − 1 avec VWR = Vn (1 − (p0+1)/(pe+1)) − V e", substituted: $"VWR = {(Fmt.n(vn, 0))} × (1 − {(Fmt.n(p0 + 1, 2))}/{(Fmt.n(pf + 1, 2))}) − {(Fmt.n(Vexp, 2))} = {(Fmt.n(eauFroid, 2))} L ; pi = {(Fmt.n(p0 + 1, 2))} × {(Fmt.n(vn, 0))} / {(Fmt.n(vn - eauFroid, 2))} − 1", result: $"pi = {(Fmt.n(pi, 2))} bar"), ]);
            r.steps = steps;
            List<List<string>> rows = [];
            int? hl = default;
            foreach (var t in new[] { 50.0, 60, 70, 80, 90, 100, 110 }.ToList()) {
                var ee = coefDilatation(i.str("fluide"), t);
                var vm = (V * ee + Vwr) / EU;
                if (abs(t - tmax) < 0.01) {
                    hl = rows.count();
                }
                rows.append([Fmt.u(t, "°C", 0), Fmt.pct(ee * 100, 2), Fmt.n(V * ee + Vwr, 2), Fmt.n(vm, 1), Fmt.n(taillesVases.firstV(a0 => a0 >= vm) ?? 0, 0)]);
            }
            r.tables = [new ResultTable(title: "Influence de la température maximale", headers: ["θmax", "e", "Ve (L)", "Vmin (L)", "Vn (L)"], rows: rows, highlightRow: hl)];
            r.notes = [$"Régler la pression de gonflage du vase à {(Fmt.n(p0, 2))} bar AVANT remplissage (vase isolé et vidé côté eau).", $"Remplir l'installation à froid (~10 °C) jusqu'à {(Fmt.n(pi, 2))} bar lus au niveau du vase."];
            return r;
        }
    }
    public static readonly List<(string id, string nom, double a)> alphas = [("acier", "Acier", 0.012), ("cuivre", "Cuivre", 0.017), ("inox", "Inox austénitique", 0.016), ("per", "PER", 0.19), ("pvc", "PVC", 0.08), ("multicouche", "Multicouche", 0.026), ];
    public static readonly List<Choice> choixAlphas = alphas.map(a0 => new Choice(a0.id, $"{(a0.nom)} (α = {(Fmt.n(a0.a, 3))} mm/m·K)"));
    public sealed class ChaufDilatation : Calculator {
        public override string id => "chauf.dilatation";
        public override string title => "Dilatation thermique des tuyauteries";
        public override Category category => Cat.chauffage;
        public override string summary => "Allongement d'une canalisation sous l'effet de l'écart entre température de pose et température de service : ΔL = α × L × ΔT.";
        public override List<string> references => ["NF DTU 60.1 et NF DTU 65.10 (canalisations : dilatation et points fixes)", "NF EN 806-4 (installation des canalisations d'eau)"];
        public override List<string> limits => ["Coefficients α moyens indicatifs ; multicouche selon fabricant (0,023 à 0,030 mm/m·K)", "Dilatation libre, sans prise en compte des contraintes en cas de blocage"];
        public override List<Field> fields => [Field.choice("mat", "Matériau", choixAlphas, "cuivre", group: "Tube"), Field.number("l", "Longueur entre points fixes L", unit: "m", 20, min: 0.01, group: "Tube"), Field.number("tpose", "Température de pose", unit: "°C", 10, min: - 20, max: 40, group: "Températures"), Field.number("tserv", "Température maximale de service", unit: "°C", 80, min: - 20, max: 150, group: "Températures"), ];
        public override CalcResult compute(Inputs i) {
            if (!((alphas.firstV(a0 => a0.id == i.str("mat"))) is {} m)) {
                return CalcResult.failure("Matériau inconnu.");
            }
            var L = i.num("l");
            var dT = i.num("tserv") - i.num("tpose");
            if (!(L > 0)) {
                return CalcResult.failure("La longueur doit être positive.");
            }
            var dL = m.a * L * dT;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Variation de longueur ΔL", value: Fmt.n(dL, 1), unit: "mm", highlight: true), new KeyResult(label: "Écart de température ΔT", value: Fmt.n(dT, 1), unit: "K"), new KeyResult(label: "Allongement par mètre", value: Fmt.n(m.a * dT, 2), unit: "mm/m"), ];
            r.steps = [new Step(label: "Dilatation linéique", formula: "ΔL = α × L × ΔT", substituted: $"ΔL = {(Fmt.n(m.a, 3))} × {(Fmt.n(L))} × {(Fmt.n(dT, 1))}", result: $"ΔL = {(Fmt.n(dL, 2))} mm")];
            r.tables = [new ResultTable(title: $"Comparaison des matériaux (L = {(Fmt.n(L))} m, ΔT = {(Fmt.n(dT, 0))} K)", headers: ["Matériau", "α (mm/m·K)", "ΔL (mm)"], rows: alphas.map(a0 => new[] { a0.nom, Fmt.n(a0.a, 3), Fmt.n(a0.a * L * dT, 1) }.ToList()), highlightRow: alphas.firstIndex(a0 => a0.id == m.id))];
            r.notes = [abs(dL) > 10 ? "Prévoir une compensation (bras de dilatation, lyre ou compensateur) : voir « Lyre de dilatation »." : "Dilatation faible : la souplesse des changements de direction suffit généralement."];
            if (dT < 0) {
                r.notes.append("ΔT négatif : la canalisation se rétracte.");
            }
            return r;
        }
    }
    public sealed class ChaufLyre : Calculator {
        public override string id => "chauf.lyre";
        public override string title => "Lyre et bras de dilatation";
        public override Category category => Cat.chauffage;
        public override string summary => "Longueur du bras de dilatation (coude en L ou Z) et dimensions d'une lyre en U pour absorber l'allongement d'une canalisation : L = C × √(D × ΔL).";
        public override List<string> references => ["Formule empirique des fabricants (Geberit, Uponor, KME…) : LB = C × √(De × ΔL)", "NF DTU 60.1 / NF DTU 65.10 (compensation des dilatations)"];
        public override List<string> limits => ["Constantes C indicatives par matériau (prendre celle du fabricant du tube)", "Lyre en U symétrique : bras total réparti en 2 jambes de hauteur H et un fond de largeur H/2", "Points fixes et guidages à placer selon les prescriptions du fabricant"];
        public static readonly Dictionary<string, double> cMat = new() { ["acier"] = 45, ["cuivre"] = 61, ["inox"] = 45, ["per"] = 12, ["pvc"] = 34, ["multicouche"] = 33 };
        public override List<Field> fields => [Field.choice("mat", "Matériau", choixAlphas, "cuivre", group: "Tube"), Field.number("de", "Diamètre extérieur De", unit: "mm", 28, min: 6, max: 600, group: "Tube"), Field.choice("modeDL", "Allongement", [new Choice("saisi", "Saisi"), new Choice("calcule", "Calculé (α L ΔT)")], "calcule", group: "Dilatation"), Field.number("dl", "Allongement ΔL", unit: "mm", 24, min: 0.1, group: "Dilatation"), Field.number("l", "Longueur entre points fixes", unit: "m", 20, min: 0.1, group: "Dilatation"), Field.number("dt", "Écart de température ΔT", unit: "K", 70, min: 1, max: 200, group: "Dilatation"), Field.number("c", "Constante C (0 = valeur du matériau)", unit: "", 0, min: 0, max: 200, group: "Dilatation"), ];
        public override CalcResult compute(Inputs i) {
            if (!((alphas.firstV(a0 => a0.id == i.str("mat"))) is {} m)) {
                return CalcResult.failure("Matériau inconnu.");
            }
            var de = i.num("de");
            var dL = i.str("modeDL") == "calcule" ? m.a * i.num("l") * i.num("dt") : i.num("dl");
            var C = i.num("c") > 0 ? i.num("c") : (cMat.getV(m.id) ?? 45);
            if (!((de > 0) && (dL > 0))) {
                return CalcResult.failure("Diamètre et allongement doivent être positifs.");
            }
            var lb = C * (de * dL).squareRoot();
            var lbU = C * (de * dL / 2).squareRoot();
            var H = lbU / 2;
            var largeur = max(H / 2, 6 * de);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Longueur du bras de dilatation LB", value: Fmt.n(lb / 1000, 2), unit: "m", highlight: true), new KeyResult(label: "Allongement à absorber ΔL", value: Fmt.n(dL, 1), unit: "mm"), new KeyResult(label: "Lyre en U : hauteur des jambes H", value: Fmt.n(H / 1000, 2), unit: "m"), new KeyResult(label: "Lyre en U : largeur du fond", value: Fmt.n(largeur / 1000, 2), unit: "m"), ];
            List<Step> st = [];
            if (i.str("modeDL") == "calcule") {
                st.append(new Step(label: "Allongement", formula: "ΔL = α × L × ΔT", substituted: $"ΔL = {(Fmt.n(m.a, 3))} × {(Fmt.n(i.num("l")))} × {(Fmt.n(i.num("dt")))}", result: $"ΔL = {(Fmt.n(dL, 1))} mm"));
            }
            st.AddRange([new Step(label: "Bras de dilatation (coude en L / Z)", formula: "LB = C × √(De × ΔL)", substituted: $"LB = {(Fmt.n(C, 0))} × √({(Fmt.n(de))} × {(Fmt.n(dL, 1))})", result: $"LB = {(Fmt.n(lb, 0))} mm"), new Step(label: "Lyre en U au milieu de la longueur", formula: "LU = C × √(De × ΔL/2) ; H = LU / 2 ; fond ≈ max(H/2 ; 6 De)", substituted: $"LU = {(Fmt.n(C, 0))} × √({(Fmt.n(de))} × {(Fmt.n(dL / 2, 1))})", result: $"LU = {(Fmt.n(lbU, 0))} mm ; H = {(Fmt.n(H, 0))} mm ; fond = {(Fmt.n(largeur, 0))} mm"), ]);
            r.steps = st;
            List<List<string>> rows = [];
            foreach (var k in new[] { 0.5, 1, 1.5, 2, 3 }.ToList()) {
                var d = dL * k;
                rows.append([Fmt.n(d, 1), Fmt.n(C * (de * d).squareRoot() / 1000, 2), Fmt.n(C * (de * d / 2).squareRoot() / 2000, 2)]);
            }
            r.tables = [new ResultTable(title: $"Sensibilité à l'allongement (De = {(Fmt.n(de))} mm, C = {(Fmt.n(C, 0))})", headers: ["ΔL (mm)", "LB (m)", "H lyre (m)"], rows: rows, highlightRow: 1)];
            r.notes = ["La lyre peut être précontrainte de ΔL/2 au montage (pose à froid tirée), ce qui réduit encore ses dimensions."];
            return r;
        }
    }
    public sealed class ChaufPAC : Calculator {
        public override string id => "chauf.pac";
        public override string title => "Dimensionnement d'une PAC air/eau";
        public override Category category => Cat.chauffage;
        public override string summary => "Besoin à la température de base, puissance de la PAC en fonction de la température extérieure, point de bivalence et taux de couverture annuel.";
        public override List<string> references => ["NF EN 12831-1 (charge thermique de conception)", "NF EN 14825 (performances saisonnières, point de bivalence, courbe de charge linéaire)", "NF EN 14511 (puissances calorifiques des PAC, points A7/W35 et A−7/W35)", "NF P 52-612/CN (températures de base)"];
        public override List<string> limits => ["Besoin supposé linéaire entre θbase et la température de non-chauffage", "Puissance PAC linéaire entre deux points catalogue (A7 et A−7 au régime d'eau choisi)", "Couverture estimée en énergie avec une distribution des températures extérieures simplifiée (triangulaire entre θbase et θnc)"];
        public override List<Field> fields => [Field.number("besoin", "Déperditions à la température de base", unit: "kW", 8, min: 0.1, group: "Bâtiment"), Field.choice("dept", "Département", choixDepartements, "75", group: "Bâtiment"), Field.number("tb", "Température de base (0 = celle du département)", unit: "°C", 0, min: - 30, max: 10, group: "Bâtiment"), Field.number("ti", "Température intérieure", unit: "°C", 20, min: 15, max: 25, group: "Bâtiment"), Field.number("tnc", "Température de non-chauffage", unit: "°C", 16, min: 10, max: 20, group: "Bâtiment"), Field.number("p7", "Puissance PAC à +7 °C extérieur", unit: "kW", 8, min: 0.1, group: "PAC (catalogue, régime d'eau retenu)"), Field.number("pm7", "Puissance PAC à −7 °C extérieur", unit: "kW", 5.8, min: 0, group: "PAC (catalogue, régime d'eau retenu)"), Field.number("tmin", "Température extérieure minimale de fonctionnement", unit: "°C", - 20, min: - 35, max: 0, group: "PAC (catalogue, régime d'eau retenu)"), Field.number("taux", "Taux de couverture de puissance visé à θbase", unit: "%", 70, min: 30, max: 120, group: "Objectif", help: "Usuel 60–80 % en relève (appoint), 100 % en monovalent"), ];
        public override CalcResult compute(Inputs i) {
            if (!((departements.firstV(a0 => a0.code == i.str("dept"))) is {} d)) {
                return CalcResult.failure("Département inconnu.");
            }
            var tb = i.num("tb") != 0 ? i.num("tb") : d.tb;
            var ti = i.num("ti");
            var tnc = i.num("tnc");
            var B = i.num("besoin");
            var p7 = i.num("p7");
            var pm7 = i.num("pm7");
            var tmin = i.num("tmin");
            if (!((B > 0) && (p7 > 0) && (pm7 >= 0))) {
                return CalcResult.failure("Besoin et puissances PAC doivent être positifs.");
            }
            if (!((tnc > tb) && (ti > tb) && (tnc <= ti))) {
                return CalcResult.failure("Il faut θbase < θnon-chauffage ≤ θintérieure.");
            }
            double besoin(double t) {
                return max(0, B * (tnc - t) / (tnc - tb));
            }
            var pente = (p7 - pm7) / 14;
            double pac(double t) {
                return t < tmin ? 0 : max(0, pm7 + pente * (t + 7));
            }
            var denom = pente + B / (tnc - tb);
            var tbiv = denom != 0 ? (B * tnc / (tnc - tb) - pm7 - 7 * pente) / denom : tb;
            if (pac(tb) >= besoin(tb)) {
                tbiv = tb;
            }
            tbiv = min(max(tbiv, tb), tnc);
            var tbivEff = max(tbiv, tmin);
            var pBase = pac(tb);
            var couvP = pBase / B;
            var appoint = max(0, B - pBase);
            var eTot = 0.0;
            var ePac = 0.0;
            var n = 400;
            for (int k = 0; k < n; k++) {
                var t_ = tb + (Double(k) + 0.5) / Double(n) * (tnc - tb);
                var w = (t_ - tb) / (tnc - tb);
                var b = besoin(t_);
                eTot += w * b;
                ePac += w * min(b, pac(t_));
            }
            var couvE = eTot > 0 ? ePac / eTot : 0;
            var pReco = B * i.num("taux") / 100;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Taux de couverture énergétique estimé", value: Fmt.n(couvE * 100, 0), unit: "%", highlight: true), new KeyResult(label: "Température de bivalence", value: Fmt.n(tbivEff, 1), unit: "°C"), new KeyResult(label: $"Puissance PAC à θbase ({(Fmt.n(tb, 0))} °C)", value: Fmt.n(pBase, 2), unit: "kW"), new KeyResult(label: "Taux de couverture de puissance à θbase", value: Fmt.n(couvP * 100, 0), unit: "%"), new KeyResult(label: "Appoint nécessaire à θbase", value: Fmt.n(appoint, 2), unit: "kW"), new KeyResult(label: "Puissance PAC visée à θbase", value: Fmt.n(pReco, 2), unit: "kW"), ];
            r.checks = [checkGE("Couverture de puissance à θbase", couvP * 100, i.num("taux"), unit: "%", decimals: 0), new Check(label: "Surdimensionnement à +7 °C (cycles courts)", computed: Fmt.u(p7 / max(besoin(7), 0.01), "", 2) + " × besoin", limit: "≤ 3 (repère PAC inverter)", status: p7 / max(besoin(7), 0.01) > 3 ? Status.warning : Status.ok), ];
            if (tmin > tb) {
                r.checks.append(new Check(label: "Fonctionnement PAC à θbase", computed: $"arrêt sous {(Fmt.n(tmin, 0))} °C", limit: $"θmin ≤ {(Fmt.n(tb, 0))} °C", status: Status.warning));
            }
            r.steps = [new Step(label: "Température de base", formula: i.num("tb") != 0 ? "θbase saisie" : $"θbase du département {(d.code)}", substituted: "", result: $"θbase = {(Fmt.n(tb, 1))} °C"), new Step(label: "Courbe de besoin (EN 14825)", formula: "Φ(θ) = Φbase × (θnc − θ) / (θnc − θbase)", substituted: $"Φ(θ) = {(Fmt.n(B, 2))} × ({(Fmt.n(tnc))} − θ) / {(Fmt.n(tnc - tb, 1))}", result: $"Φ(7 °C) = {(Fmt.n(besoin(7), 2))} kW"), new Step(label: "Courbe de puissance PAC", formula: "P(θ) = P−7 + (P7 − P−7) × (θ + 7) / 14", substituted: $"P(θ) = {(Fmt.n(pm7, 2))} + {(Fmt.n(pente, 4))} × (θ + 7)", result: $"P(θbase) = {(Fmt.n(pBase, 2))} kW"), new Step(label: "Point de bivalence", formula: "Φ(θbiv) = P(θbiv)", substituted: "θbiv = (Φbase θnc/(θnc − θbase) − P−7 − 7 pente) / (pente + Φbase/(θnc − θbase))", result: $"θbiv = {(Fmt.n(tbivEff, 1))} °C"), new Step(label: "Couverture de puissance", formula: "τP = P(θbase) / Φbase", substituted: $"τP = {(Fmt.n(pBase, 2))} / {(Fmt.n(B, 2))}", result: $"τP = {(Fmt.pct(couvP * 100, 0))}"), new Step(label: "Couverture énergétique", formula: "τE = ∫ min(Φ ; P) h(θ) dθ / ∫ Φ h(θ) dθ", substituted: "h(θ) triangulaire entre θbase et θnc", result: $"τE = {(Fmt.pct(couvE * 100, 0))}"), ];
            List<List<string>> rows = [];
            var t = (tb / 2).rounded(FloatingPointRoundingRule.down) * 2;
            while (t <= 16) {
                var b = besoin(t);
                var p = pac(t);
                rows.append([Fmt.u(t, "°C", 0), Fmt.n(b, 2), Fmt.n(p, 2), Fmt.n(max(0, b - p), 2)]);
                t += 2;
            }
            r.tables = [new ResultTable(title: "Besoin et puissance PAC selon la température extérieure", headers: ["θext", "Besoin (kW)", "PAC (kW)", "Appoint (kW)"], rows: rows)];
            r.notes = ["Saisir les puissances catalogue au régime d'eau réel (ex. W35 plancher, W45–W55 radiateurs) ; elles chutent fortement avec la température d'eau.", "Repère : bivalence vers −2 à −5 °C et couverture énergétique ≥ 90–95 % pour une PAC en relève bien dimensionnée."];
            return r;
        }
    }
}
