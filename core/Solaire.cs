// Porté depuis Sources/CalculLibre/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace CalculLibre.Core;

public static partial class SolaireModules
{
    public static List<Calculator> all => [new SolSimulation(), new SolCESI(), new SolCircuitPrimaire(), new SolVaseExpansion()];
    public sealed class SiteSol {
        public string id;
        public string nom;
        public double lat;
        public List<double> h;
        public List<double> ta;
        public SiteSol(string id, string nom, double lat, List<double> h, List<double> ta) {
            this.id = id;
            this.nom = nom;
            this.lat = lat;
            this.h = h;
            this.ta = ta;
        }
    }
    public static readonly List<SiteSol> sitesSol = [new SiteSol(id: "lille", nom: "Lille — Nord", lat: 50.6, h: [0.8, 1.5, 2.5, 3.9, 4.8, 5.1, 5.1, 4.4, 3.1, 1.8, 0.9, 0.6], ta: [3.5, 4, 7, 10, 13.5, 16.5, 18.5, 18.5, 15.5, 11.5, 7, 4]), new SiteSol(id: "paris", nom: "Paris — Île-de-France, Centre", lat: 48.8, h: [0.95, 1.7, 2.8, 4.1, 5.0, 5.5, 5.5, 4.7, 3.4, 2.0, 1.1, 0.75], ta: [4.5, 5.5, 9, 11.5, 15.5, 18.5, 20.5, 20.5, 17, 13, 8, 5]), new SiteSol(id: "strasbourg", nom: "Strasbourg — Grand Est", lat: 48.6, h: [0.9, 1.7, 2.8, 4.1, 5.1, 5.6, 5.7, 4.9, 3.5, 2.0, 1.0, 0.7], ta: [1.5, 3, 7, 11, 15, 18.5, 20.5, 20, 16, 11, 5.5, 2.5]), new SiteSol(id: "rennes", nom: "Rennes, Brest — Bretagne", lat: 48.1, h: [1.0, 1.8, 2.9, 4.3, 5.2, 5.6, 5.6, 4.8, 3.6, 2.1, 1.2, 0.8], ta: [6, 6.5, 8.5, 10.5, 13.5, 16.5, 18, 18, 16, 12.5, 9, 6.5]), new SiteSol(id: "lyon", nom: "Lyon — Rhône-Alpes", lat: 45.7, h: [1.2, 2.1, 3.4, 4.5, 5.4, 6.1, 6.4, 5.5, 4.1, 2.5, 1.4, 1.0], ta: [3.5, 5, 9, 12, 16, 20, 22.5, 22, 18, 13.5, 8, 4.5]), new SiteSol(id: "bordeaux", nom: "Bordeaux — Nouvelle-Aquitaine", lat: 44.8, h: [1.4, 2.3, 3.5, 4.6, 5.5, 6.1, 6.3, 5.5, 4.3, 2.7, 1.6, 1.2], ta: [6.5, 7.5, 10.5, 13, 16.5, 20, 22, 22, 19, 15, 10, 7]), new SiteSol(id: "toulouse", nom: "Toulouse — Occitanie ouest", lat: 43.6, h: [1.6, 2.5, 3.8, 4.8, 5.6, 6.3, 6.6, 5.7, 4.5, 2.9, 1.8, 1.4], ta: [6, 7.5, 10.5, 13, 16.5, 20.5, 23, 23, 19.5, 15.5, 10, 7]), new SiteSol(id: "marseille", nom: "Marseille, Nice — Méditerranée", lat: 43.3, h: [2.0, 2.9, 4.3, 5.6, 6.6, 7.3, 7.4, 6.4, 4.9, 3.3, 2.2, 1.7], ta: [7.5, 8.5, 11.5, 14, 18, 22, 25, 24.5, 21, 16.5, 11.5, 8]), new SiteSol(id: "montagne", nom: "Altitude (1 000 m, Alpes)", lat: 45.5, h: [1.6, 2.6, 3.9, 4.9, 5.6, 6.2, 6.5, 5.6, 4.4, 2.9, 1.8, 1.3], ta: [- 1, 0, 3.5, 7, 11, 14.5, 17, 16.5, 13, 9, 3.5, 0]), ];
    public static readonly List<double> joursMois = [31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31];
    public static readonly List<string> nomsMois = ["janv.", "févr.", "mars", "avr.", "mai", "juin", "juil.", "août", "sept.", "oct.", "nov.", "déc."];
    public static double facteurIncline(int mois, double lat, double h, double pente, double azimut, double albedo = 0.2) {
        var m = mois;
        var rad = Math.PI / 180;
        var jour = new[] { 17, 47, 75, 105, 135, 162, 198, 228, 258, 288, 318, 344 }[m];
        var d = 23.45 * sin(rad * 360 * Double(284 + jour) / 365) * rad;
        var phi = lat * rad;
        var b = pente * rad;
        var ws = acos(max(- 1, min(1, - tan(phi) * tan(d))));
        var h0 = 24 / Math.PI * 1.367 * (1 + 0.033 * cos(rad * 360 * Double(jour) / 365)) * (cos(phi) * cos(d) * sin(ws) + ws * sin(phi) * sin(d));
        if (!((h0 > 0) && (h > 0))) {
            return 1;
        }
        var kt = min(0.8, h / h0);
        var fd = max(0.1, min(1, 1.391 - 3.560 * kt + 4.189 * kt * kt - 2.137 * pow(kt, 3)));
        var wsp = min(ws, acos(max(- 1, min(1, - tan(phi - b) * tan(d)))));
        var rb = (cos(phi - b) * cos(d) * sin(wsp) + wsp * sin(phi - b) * sin(d)) / (cos(phi) * cos(d) * sin(ws) + ws * sin(phi) * sin(d));
        var r = (1 - fd) * max(0, rb) + fd * (1 + cos(b)) / 2 + albedo * (1 - cos(b)) / 2;
        var corrAz = 1 - 0.18 * (1 - cos(azimut * rad)) * min(1, pente / 45);
        return r * corrAz;
    }
    public static double eauFroide(int m) {
        return 12 + 4 * cos(2 * Math.PI * (Double(m) - 7.5) / 12);
    }
    public sealed class Capteur {
        public string id;
        public string nom;
        public double eta0;
        public double a1;
        public double a2;
        public double surface;
        public double contenance;
        public bool ancien;
        public Capteur(string id, string nom, double eta0, double a1, double a2, double surface, double contenance, bool ancien) {
            this.id = id;
            this.nom = nom;
            this.eta0 = eta0;
            this.a1 = a1;
            this.a2 = a2;
            this.surface = surface;
            this.contenance = contenance;
            this.ancien = ancien;
        }
    }
    public static readonly List<Capteur> capteurs = [new Capteur(id: "plan", nom: "Plan vitré sélectif (actuel)", eta0: 0.78, a1: 3.6, a2: 0.014, surface: 2.3, contenance: 1.7, ancien: false), new Capteur(id: "plan_hp", nom: "Plan vitré haute performance (double vitrage AR)", eta0: 0.80, a1: 2.9, a2: 0.012, surface: 2.5, contenance: 1.9, ancien: false), new Capteur(id: "tsv_dir", nom: "Tubes sous vide, flux direct", eta0: 0.72, a1: 1.4, a2: 0.006, surface: 2.0, contenance: 1.4, ancien: false), new Capteur(id: "tsv_calo", nom: "Tubes sous vide à caloduc", eta0: 0.64, a1: 1.2, a2: 0.008, surface: 2.0, contenance: 0.9, ancien: false), new Capteur(id: "plan_ancien", nom: "Plan vitré non sélectif (ancienne génération)", eta0: 0.75, a1: 6.0, a2: 0.025, surface: 2.0, contenance: 1.6, ancien: true), new Capteur(id: "moquette", nom: "Non vitré, moquette (piscine d'été)", eta0: 0.85, a1: 15, a2: 0.0, surface: 2.0, contenance: 3.0, ancien: false), new Capteur(id: "autre", nom: "Autre (coefficients saisis)", eta0: 0.78, a1: 3.6, a2: 0.014, surface: 2.0, contenance: 1.5, ancien: false), ];
    public sealed class SolCESI : Calculator {
        public override string id => "sol.cesi";
        public override string title => "Chauffe-eau solaire — production et couverture";
        public override Category category => Cat.solaire;
        public override string summary => "Production solaire mois par mois d'un chauffe-eau solaire individuel ou collectif, taux de couverture des besoins, surface de capteurs et volume de ballon.";
        public override List<string> references => ["Méthode f-chart (Klein, Beckman, Duffie) : dimensionnement mensuel des installations solaires à eau", "NF EN ISO 9806 (caractérisation des capteurs : η0, a1, a2) ; NF EN 12976 et 12977 (systèmes solaires)", "NF DTU 65.12 (installations solaires thermiques avec capteurs vitrés)", "Guide SOCOL et Solar Keymark (pratiques actuelles : ratios de stockage, débits)"];
        public override List<string> limits => ["Climat : moyennes mensuelles approchées par grande zone ; pour un projet, reprendre PVGIS ou les données Météo-France de la commune", "Méthode f-chart mensuelle (le logiciel d'origine utilisait une simulation horaire) : écart usuel ±5 points sur la couverture annuelle", "Masques et ombrages non pris en compte ; orientation hors sud corrigée de façon approchée", "Pertes de stockage et de distribution forfaitaires (saisies en %)"];
        public override List<Field> fields => [Field.choice("type", "Installation", [new Choice("cesi", "Individuelle (CESI)"), new Choice("cesc", "Collective (CESC)")], "cesi", group: "Besoins d'eau chaude"), Field.number("npers", "Nombre de personnes (ou de logements × occupants)", unit: "pers.", 4, min: 1, step: 1, group: "Besoins d'eau chaude"), Field.number("lpers", "Consommation par personne", unit: "L/j", 50, min: 5, max: 200, step: 5, group: "Besoins d'eau chaude", help: "Usuel : 40 à 60 L/j à 55–60 °C par personne"), Field.number("tecs", "Température de l'eau chaude", unit: "°C", 55, min: 40, max: 70, step: 5, group: "Besoins d'eau chaude"), Field.number("pertes", "Pertes de stockage et de distribution", unit: "%", 10, min: 0, max: 60, step: 5, group: "Besoins d'eau chaude", help: "CESI : 5 à 15 % ; collectif avec bouclage : 20 à 40 %"), Field.choice("site", "Site", sitesSol.map(a0 => new Choice(a0.id, a0.nom)), "lyon", group: "Site et orientation"), Field.number("pente", "Inclinaison des capteurs", unit: "°", 45, min: 0, max: 90, step: 5, group: "Site et orientation", help: "Optimum ECS annuel ≈ latitude ; 45 à 60° favorise l'hiver"), Field.number("azimut", "Écart d'orientation par rapport au sud", unit: "°", 0, min: 0, max: 90, step: 5, group: "Site et orientation"), Field.choice("capteur", "Type de capteur", capteurs.map(a0 => new Choice(a0.id, a0.nom)), "plan", group: "Capteurs"), Field.number("eta0", "η0 si « Autre »", unit: "", 0.78, min: 0.3, max: 0.95, step: 0.01, group: "Capteurs"), Field.number("a1", "a1 si « Autre »", unit: "W/(m²·K)", 3.6, min: 0.5, max: 20, step: 0.1, group: "Capteurs"), Field.number("a2", "a2 si « Autre »", unit: "W/(m²·K²)", 0.014, min: 0, max: 0.1, step: 0.001, group: "Capteurs"), Field.number("surface", "Surface de capteurs installée", unit: "m²", 4.6, min: 0.5, step: 0.1, group: "Capteurs"), Field.number("ballon", "Volume du ballon solaire", unit: "L", 300, min: 50, step: 50, group: "Stockage"), Field.choice("pratique", "Pratique de dimensionnement", [new Choice("actuelle", "Actuelle : 1,2 à 2 fois la consommation journalière"), new Choice("ancienne", "Ancienne : 50 à 75 L par m² de capteur")], "actuelle", group: "Stockage"), ];
        public override bool isVisible(Field f, Inputs i) {
            if (new[] { "eta0", "a1", "a2" }.ToList().contains(f.id)) {
                return i.str("capteur") == "autre";
            }
            return true;
        }
        public override CalcResult compute(Inputs i) {
            var n = i.num("npers");
            var lp = i.num("lpers");
            var tecs = i.num("tecs");
            var A = i.num("surface");
            var V = i.num("ballon");
            var pertes = i.num("pertes") / 100;
            if (!((n > 0) && (lp > 0) && (A > 0) && (V > 0))) {
                return CalcResult.failure("Besoins, surface et volume doivent être positifs.");
            }
            if (!((sitesSol.first(a0 => a0.id == i.str("site")) ?? sitesSol.first()) is {} site)) {
                return CalcResult.failure("Site inconnu.");
            }
            var c = capteurs.first(a0 => a0.id == i.str("capteur")) ?? capteurs [0];
            var eta0 = c.id == "autre" ? i.num("eta0") : c.eta0;
            var a1 = c.id == "autre" ? i.num("a1") : c.a1;
            var a2 = c.id == "autre" ? i.num("a2") : c.a2;
            var vj = n * lp;
            var frta = eta0 * 0.94 * 0.97;
            var frul = (a1 + 40 * a2) * 0.97;
            var M = V / A;
            var corrStock = pow(max(M, 20) / 75, - 0.25);
            List<List<string>> rows = [];
            var besoinAn = 0.0;
            var solaireAn = 0.0;
            var irrAn = 0.0;
            List<(string, double, double)> mois = [];
            for (int m = 0; m < 12; m++) {
                var N = joursMois [m];
                var tef = eauFroide(m);
                var ta = site.ta [m];
                var besoin = vj * N * 4.186 * (tecs - tef) / 3600 * (1 + pertes);
                var ht = site.h [m] * facteurIncline(mois: m, lat: site.lat, h: site.h [m], pente: i.num("pente"), azimut: i.num("azimut"));
                var L = besoin * 3.6e6;
                var X = A * frul * (100 - ta) * N * 86400 / L;
                X *= corrStock * (11.6 + 1.18 * tecs + 3.86 * tef - 2.32 * ta) / (100 - ta);
                var Y = A * frta * ht * 3.6e6 * N / L;
                var f = 1.029 * Y - 0.065 * X - 0.245 * Y * Y + 0.0018 * X * X + 0.0215 * pow(Y, 3);
                f = min(1, max(0, f));
                var sol = f * besoin;
                besoinAn += besoin;
                solaireAn += sol;
                irrAn += ht * N;
                mois.append((nomsMois [m], besoin, sol));
                rows.append([nomsMois [m], Fmt.n(ht, 2), Fmt.n(tef, 1), Fmt.n(besoin, 0), Fmt.n(sol, 0), Fmt.pct(f * 100, 0)]);
            }
            var fAn = besoinAn > 0 ? solaireAn / besoinAn : 0;
            var productivite = solaireAn / A;
            var vReco = i.str("pratique") == "ancienne" ? (rangeC(50 * A, 75 * A)) : (rangeC(1.2 * vj, 2.0 * vj));
            var aReco = vj / (i.str("type") == "cesc" ? 60 : 50);
            var nbCapteurs = (A / c.surface).rounded(FloatingPointRoundingRule.up);
            var cible = i.str("type") == "cesc" ? (lowerBound: 0.40, upperBound: 0.60) : (lowerBound: 0.50, upperBound: 0.70);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Taux de couverture solaire annuel", value: Fmt.n(fAn * 100, 0), unit: "%", highlight: true), new KeyResult(label: "Énergie solaire utile", value: Fmt.n(solaireAn, 0), unit: "kWh/an"), new KeyResult(label: "Besoins annuels (pertes incluses)", value: Fmt.n(besoinAn, 0), unit: "kWh/an"), new KeyResult(label: "Productivité des capteurs", value: Fmt.n(productivite, 0), unit: "kWh/m²/an"), new KeyResult(label: "Appoint annuel", value: Fmt.n(besoinAn - solaireAn, 0), unit: "kWh/an"), new KeyResult(label: "Capteurs", value: $"{(Fmt.n(nbCapteurs, 0))} × {(Fmt.n(c.surface, 1))} m²", unit: c.nom), ];
            r.checks = [new Check(label: $"Taux de couverture ({(i.str("type") == "cesc" ? "collectif : 40 à 60 %" : "individuel : 50 à 70 %")})", computed: Fmt.pct(fAn * 100, 0), limit: $"{(Fmt.n(cible.lowerBound * 100, 0))} à {(Fmt.n(cible.upperBound * 100, 0))} %", status: (fAn >= cible.lowerBound && fAn <= cible.upperBound) ? Status.ok : Status.warning), new Check(label: $"Volume du ballon (pratique {(i.str("pratique"))})", computed: Fmt.u(V, "L", 0), limit: $"{(Fmt.n(vReco.lowerBound, 0))} à {(Fmt.n(vReco.upperBound, 0))} L", status: vReco.contains(V) ? Status.ok : Status.warning), new Check(label: "Surchauffe estivale : couverture en juillet", computed: Fmt.pct((mois [6].Item3 / max(mois [6].Item2, 1)) * 100, 0), limit: "< 100 %", status: mois [6].Item3 < mois [6].Item2 * 0.999 ? Status.ok : Status.warning), ];
            if (c.ancien) {
                r.notes.append("Capteur d'ancienne génération : encore conforme, mais un capteur sélectif actuel produit environ 20 à 30 % de plus à surface égale.");
            }
            r.steps = [new Step(label: "Besoin journalier", formula: "V = personnes × litres par personne", substituted: $"V = {(Fmt.n(n, 0))} × {(Fmt.n(lp, 0))}", result: $"V = {(Fmt.n(vj, 0))} L/j"), new Step(label: "Besoin mensuel", formula: "B = V × N × 4,186 × (T ecs − T ef) / 3 600 × (1 + pertes)", substituted: $"T ecs = {(Fmt.n(tecs, 0))} °C ; T ef de {(Fmt.n(eauFroide(1), 1))} à {(Fmt.n(eauFroide(7), 1))} °C", result: $"B annuel = {(Fmt.n(besoinAn, 0))} kWh"), new Step(label: "Paramètres du capteur", formula: "FR(τα) ≈ η0 × 0,94 × 0,97 ; FR·UL ≈ (a1 + 40 a2) × 0,97", substituted: $"η0 = {(Fmt.n(eta0, 2))} ; a1 = {(Fmt.n(a1, 2))} ; a2 = {(Fmt.n(a2, 3))}", result: $"FR(τα) = {(Fmt.n(frta, 3))} ; FR·UL = {(Fmt.n(frul, 2))} W/(m²·K)"), new Step(label: "Variables f-chart (chaque mois)", formula: "X = A FR UL (100 − Ta) Δt / L × corrections ; Y = A FR(τα) Ht N / L", substituted: $"A = {(Fmt.n(A, 1))} m² ; stockage {(Fmt.n(M, 0))} L/m² (correction {(Fmt.n(corrStock, 3))})", result: "voir le tableau mensuel"), new Step(label: "Couverture mensuelle", formula: "f = 1,029 Y − 0,065 X − 0,245 Y² + 0,0018 X² + 0,0215 Y³", substituted: "", result: $"f annuel = Σ f B / Σ B = {(Fmt.n(fAn * 100, 1))} %"), ];
            r.tables = [new ResultTable(title: "Bilan mois par mois", headers: ["Mois", "Ht (kWh/m²/j)", "T eau froide", "Besoins (kWh)", "Solaire (kWh)", "Couverture"], rows: [.. rows, ["Année", Fmt.n(irrAn / 365, 2), "—", Fmt.n(besoinAn, 0), Fmt.n(solaireAn, 0), Fmt.pct(fAn * 100, 0)]], highlightRow: 12)];
            r.figures = [Fig.monthly(title: "Besoins et apport solaire par mois", months: mois.map((a0 => a0.Item1)), needs: mois.map((a0 => a0.Item2)), solar: mois.map((a0 => a0.Item3))), Fig.solarSchema(collectors: Int(nbCapteurs), tank: V, collective: i.str("type") == "cesc")];
            r.notes.AddRange([$"Pour viser 50 à 60 % de couverture, l'ordre de grandeur est d'environ {(Fmt.n(aReco, 1))} m² de capteurs plans pour {(Fmt.n(vj, 0))} L/j.", $"Irradiation annuelle sur le plan des capteurs : {(Fmt.n(irrAn, 0))} kWh/m²."]);
            return r;
        }
    }
    public static readonly List<(string nom, double di)> tubesCuivre = [("12 × 1", 10), ("14 × 1", 12), ("16 × 1", 14), ("18 × 1", 16), ("22 × 1", 20), ("28 × 1", 26), ("35 × 1", 33), ("42 × 1,2", 39.6), ("54 × 1,5", 51)];
    public static readonly List<(string nom, double di)> tubesInox = [("DN 12 annelé", 12), ("DN 16 annelé", 16), ("DN 20 annelé", 20), ("DN 25 annelé", 25), ("DN 32 annelé", 32)];
    public sealed class SolCircuitPrimaire : Calculator {
        public override string id => "sol.circuit-primaire";
        public override string title => "Circuit primaire solaire et circulateur";
        public override Category category => Cat.solaire;
        public override string summary => "Débit du champ de capteurs, diamètre des tuyauteries, pertes de charge et hauteur manométrique du circulateur d'une installation solaire.";
        public override List<string> references => ["NF DTU 65.12 (circuits primaires solaires)", "Pertes de charge linéaires : Darcy-Weisbach et Colebrook-White", "Aide-mémoire de robinetterie : HMT = pertes linéaires + singulières + différence de hauteur (circuit fermé : hauteur nulle)"];
        public override List<string> limits => ["Fluide : eau glycolée (propylène glycol) à 50 °C ; viscosité tabulée approchée", "Pertes singulières forfaitaires en % des pertes linéaires (coudes, tés, vannes, clapet)", "Débit « high-flow » : ancienne pratique encore conforme ; « low-flow » : pratique actuelle des grands champs et des ballons stratifiés"];
        public override List<Field> fields => [Field.number("surface", "Surface de capteurs", unit: "m²", 4.6, min: 0.5, step: 0.1, group: "Champ de capteurs"), Field.choice("regime", "Débit spécifique", [new Choice("high", "High-flow : 40 L/h par m² (pratique ancienne)"), new Choice("match", "Matched-flow : 25 L/h par m²"), new Choice("low", "Low-flow : 15 L/h par m² (pratique actuelle, stratification)"), new Choice("libre", "Valeur saisie")], "match", group: "Champ de capteurs"), Field.number("qspec", "Débit spécifique saisi", unit: "L/(h·m²)", 30, min: 5, max: 100, step: 1, group: "Champ de capteurs"), Field.number("dpcapt", "Perte de charge des capteurs (catalogue)", unit: "kPa", 3, min: 0, step: 0.5, group: "Champ de capteurs"), Field.choice("glycol", "Antigel", [new Choice("0", "Eau seule (hors gel)"), new Choice("30", "Propylène glycol 30 % (−14 °C)"), new Choice("40", "Propylène glycol 40 % (−21 °C)")], "40", group: "Fluide"), Field.choice("tube", "Tuyauterie", [new Choice("cuivre", "Cuivre (pratique classique)"), new Choice("inox", "Inox annelé pré-isolé (pratique actuelle)")], "cuivre", group: "Réseau"), Field.number("longueur", "Longueur aller + retour", unit: "m", 25, min: 1, step: 1, group: "Réseau"), Field.number("sing", "Pertes singulières", unit: "% des linéaires", 50, min: 0, max: 200, step: 10, group: "Réseau"), Field.number("dpech", "Perte de charge de l'échangeur (serpentin ou plaques)", unit: "kPa", 2, min: 0, step: 0.5, group: "Réseau"), ];
        public override bool isVisible(Field f, Inputs i) {
            return f.id == "qspec" ? i.str("regime") == "libre" : true;
        }
        public override CalcResult compute(Inputs i) {
            var A = i.num("surface");
            var L = i.num("longueur");
            if (!((A > 0) && (L > 0))) {
                return CalcResult.failure("Surface et longueur doivent être positives.");
            }
            double qs = new Dictionary<string, double> { ["high"] = 40, ["match"] = 25, ["low"] = 15 }.getV(i.str("regime")) ?? i.num("qspec");
            var q = qs * A;
            var gl = i.str("glycol");
            (double rho, double nu, double cp) = gl == "40" ? (1035, 2.6e-6, 3.7) : (gl == "30" ? (1028, 1.9e-6, 3.8) : (988, 0.56e-6, 4.18));
            var tubes = i.str("tube") == "inox" ? tubesInox : tubesCuivre;
            var eps = i.str("tube") == "inox" ? 0.15e-3 : 0.0015e-3;
            (double v, double j, double re) perte(double di) {
                var d = di / 1000;
                var v = q / 3.6e6 / (Math.PI * d * d / 4);
                var re = v * d / nu;
                var lam = 0.02;
                if (re < 2300) {
                    lam = 64 / max(re, 1);
                } else {
                    for (int _k = 0; _k < 30; _k++) {
                        lam = pow(- 2 * log10(eps / (3.7 * d) + 2.51 / (re * lam.squareRoot())), - 2);
                    }
                }
                return (v, lam / d * rho * v * v / 2, re);
            }
            if (!((tubes.firstV(a0 => { var p = perte(a0.di); return p.v <= 1.0 && p.j <= 250; }) ?? tubes.lastV()) is {} tube)) {
                return CalcResult.failure("Aucun tube.");
            }
            var p = perte(tube.di);
            var dpLin = p.j * L / 1000;
            var dpSing = dpLin * i.num("sing") / 100;
            var dpTot = dpLin + dpSing + i.num("dpcapt") + i.num("dpech");
            var hmt = dpTot * 1000 / (rho * 9.81);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Débit du circuit primaire", value: Fmt.n(q, 0), unit: "L/h", highlight: true), new KeyResult(label: "Tuyauterie retenue", value: tube.nom, unit: i.str("tube") == "inox" ? "inox" : "cuivre", highlight: true), new KeyResult(label: "Hauteur manométrique (HMT)", value: Fmt.n(hmt, 2), unit: "mCE"), new KeyResult(label: "Pertes de charge totales", value: Fmt.n(dpTot, 1), unit: "kPa"), new KeyResult(label: "Vitesse dans le tube", value: Fmt.n(p.v, 2), unit: "m/s"), new KeyResult(label: "Puissance transportée (ΔT 10 K)", value: Fmt.n(q / 3600 * rho / 1000 * cp * 10, 2), unit: "kW"), ];
            r.checks = [new Check(label: "Vitesse (0,2 à 1 m/s : pas de bruit, entraînement de l'air vers le purgeur)", computed: Fmt.u(p.v, "m/s", 2), limit: "0,2 à 1 m/s", status: (rangeC(0.2, 1.0)).contains(p.v) ? Status.ok : Status.warning), checkLE("Perte de charge linéaire", p.j, 250, unit: "Pa/m", decimals: 0), ];
            r.steps = [new Step(label: "Débit", formula: "q = débit spécifique × surface", substituted: $"q = {(Fmt.n(qs, 0))} × {(Fmt.n(A, 1))}", result: $"q = {(Fmt.n(q, 0))} L/h"), new Step(label: $"Vitesse et Reynolds ({(tube.nom)}, di = {(Fmt.n(tube.di, 1))} mm)", formula: "v = q / (π d² / 4) ; Re = v d / ν", substituted: $"ν = {(Fmt.n(nu * 1e6, 2))} mm²/s", result: $"v = {(Fmt.n(p.v, 2))} m/s ; Re = {(Fmt.n(p.re, 0))}"), new Step(label: "Pertes linéaires (Colebrook)", formula: "j = λ / d × ρ v² / 2", substituted: $"L = {(Fmt.n(L, 0))} m", result: $"j = {(Fmt.n(p.j, 0))} Pa/m → {(Fmt.n(dpLin, 2))} kPa"), new Step(label: "HMT du circulateur", formula: "HMT = (Δp lin + Δp sing + Δp capteurs + Δp échangeur) / (ρ g)", substituted: $"{(Fmt.n(dpLin, 2))} + {(Fmt.n(dpSing, 2))} + {(Fmt.n(i.num("dpcapt"), 1))} + {(Fmt.n(i.num("dpech"), 1))} kPa", result: $"HMT = {(Fmt.n(hmt, 2))} mCE"), ];
            r.tables = [new ResultTable(title: "Comparaison des diamètres", headers: ["Tube", "di (mm)", "Vitesse", "j (Pa/m)", "Δp réseau"], rows: tubes.map(t => { var x = perte(t.di); return new[] { t.nom, Fmt.n(t.di, 1), Fmt.u(x.v, "m/s", 2), Fmt.n(x.j, 0), Fmt.u(x.j * L / 1000 * (1 + i.num("sing") / 100), "kPa", 1) }.ToList(); }), highlightRow: tubes.firstIndex(a0 => a0.nom == tube.nom))];
            r.notes = [$"Puissance transportée à 10 K d'écart : {(Fmt.n(q / 3600 * rho / 1000 * cp * 10, 2))} kW.", $"Point de fonctionnement à choisir sur la courbe du circulateur solaire : {(Fmt.n(q / 1000, 2))} m³/h sous {(Fmt.n(hmt, 1))} mCE ; prévoir un débitmètre de réglage."];
            return r;
        }
    }
    public sealed class SolVaseExpansion : Calculator {
        public override string id => "sol.vase";
        public override string title => "Vase d'expansion solaire";
        public override Category category => Cat.solaire;
        public override string summary => "Volume du vase d'expansion d'un circuit solaire, avec ou sans prise en compte de la vaporisation dans les capteurs à l'arrêt.";
        public override List<string> references => ["NF DTU 65.12 (installations solaires thermiques : vase dimensionné pour la vaporisation des capteurs)", "VDI 6002-1 (dimensionnement des vases solaires, volume de vapeur)", "NF EN 12828 (vase d'expansion : pression de gonflage et volume utile)"];
        public override List<string> limits => ["Coefficient de dilatation de l'eau glycolée pris à 0,09 entre −20 et 120 °C (propylène glycol 40 %)", "Vapeur dans les tuyauteries proches des capteurs non comptée (ajouter leur contenance au volume des capteurs si le champ se vide par le haut)", "Ancienne pratique (dilatation seule) : encore rencontrée sur les petits CESI, mais le vase ne protège pas d'une vaporisation"];
        public override List<Field> fields => [Field.choice("methode", "Méthode", [new Choice("actuelle", "Actuelle : dilatation + vaporisation des capteurs"), new Choice("ancienne", "Ancienne : dilatation seule")], "actuelle", group: "Méthode"), Field.number("vcapt", "Contenance des capteurs", unit: "L", 3.4, min: 0, step: 0.1, group: "Volumes"), Field.number("vtube", "Contenance des tuyauteries", unit: "L", 6, min: 0, step: 0.5, group: "Volumes", help: "Cuivre 22 × 1 : 0,31 L/m ; 18 × 1 : 0,20 L/m"), Field.number("vech", "Contenance de l'échangeur", unit: "L", 8, min: 0, step: 0.5, group: "Volumes"), Field.number("hstat", "Hauteur entre le vase et le point haut des capteurs", unit: "m", 8, min: 0, step: 0.5, group: "Pressions"), Field.number("psoup", "Pression de tarage de la soupape", unit: "bar", 6, min: 2, max: 10, step: 0.5, group: "Pressions"), ];
        public override CalcResult compute(Inputs i) {
            var vc = i.num("vcapt");
            var vt = i.num("vtube");
            var ve = i.num("vech");
            var h = i.num("hstat");
            var ps = i.num("psoup");
            var vinst = vc + vt + ve;
            if (!(vinst > 0)) {
                return CalcResult.failure("Le volume de l'installation doit être positif.");
            }
            var e = 0.09;
            var pi = h / 10 + 1.5;
            var pf = ps * 0.9;
            if (!(pf > pi + 0.3)) {
                return CalcResult.failure("Pression de soupape trop faible pour cette hauteur : augmenter le tarage ou réduire la hauteur.");
            }
            var actuelle = i.str("methode") == "actuelle";
            var vres = max(3, 0.005 * vinst);
            var vdil = e * vinst;
            var vutile = vdil + vres + (actuelle ? vc * 1.1 : 0);
            var vn = vutile * (pf + 1) / (pf - pi);
            List<double> tailles = [8, 12, 18, 25, 35, 50, 80, 100, 140, 200, 300];
            var choisi = tailles.firstV(a0 => a0 >= vn) ?? (vn / 50).rounded(FloatingPointRoundingRule.up) * 50;
            var pRemp = pi + 0.3;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Volume nominal du vase", value: Fmt.n(choisi, 0), unit: "L", highlight: true), new KeyResult(label: "Volume calculé", value: Fmt.n(vn, 1), unit: "L"), new KeyResult(label: "Pression de gonflage", value: Fmt.n(pi, 1), unit: "bar"), new KeyResult(label: "Pression de remplissage à froid", value: Fmt.n(pRemp, 1), unit: "bar"), new KeyResult(label: "Volume de l'installation", value: Fmt.n(vinst, 1), unit: "L"), ];
            r.checks = [new Check(label: "Méthode", computed: actuelle ? "vaporisation prise en compte" : "dilatation seule", limit: "vaporisation prise en compte", status: actuelle ? Status.ok : Status.warning)];
            r.steps = [new Step(label: "Volume de dilatation", formula: "Vdil = e × V installation", substituted: $"Vdil = 0,09 × {(Fmt.n(vinst, 1))}", result: $"Vdil = {(Fmt.n(vdil, 2))} L"), new Step(label: "Réserve de fluide", formula: "Vrés = max(3 L ; 0,5 % V installation)", substituted: "", result: $"Vrés = {(Fmt.n(vres, 1))} L"), new Step(label: "Volume utile", formula: actuelle ? "Vu = Vdil + Vrés + 1,1 × V capteurs" : "Vu = Vdil + Vrés", substituted: actuelle ? $"Vu = {(Fmt.n(vdil, 2))} + {(Fmt.n(vres, 1))} + 1,1 × {(Fmt.n(vc, 1))}" : "", result: $"Vu = {(Fmt.n(vutile, 2))} L"), new Step(label: "Pressions", formula: "Pi = H / 10 + 1,5 ; Pf = 0,9 × P soupape", substituted: $"H = {(Fmt.n(h, 1))} m ; P soupape = {(Fmt.n(ps, 1))} bar", result: $"Pi = {(Fmt.n(pi, 2))} bar ; Pf = {(Fmt.n(pf, 2))} bar"), new Step(label: "Volume nominal", formula: "Vn = Vu × (Pf + 1) / (Pf − Pi)", substituted: $"Vn = {(Fmt.n(vutile, 2))} × {(Fmt.n(pf + 1, 2))} / {(Fmt.n(pf - pi, 2))}", result: $"Vn = {(Fmt.n(vn, 1))} L → vase de {(Fmt.n(choisi, 0))} L"), ];
            r.notes = ["Monter le vase sur le retour froid, avec un vase tampon si la température au point de raccordement peut dépasser 70 °C.", $"Régler la pression de gonflage à vide, avant raccordement : {(Fmt.n(pi, 1))} bar."];
            return r;
        }
    }
    public sealed class Appoint {
        public string id;
        public string nom;
        public double rendement;
        public double prix;
        public double co2;
        public Appoint(string id, string nom, double rendement, double prix, double co2) {
            this.id = id;
            this.nom = nom;
            this.rendement = rendement;
            this.prix = prix;
            this.co2 = co2;
        }
    }
    public static readonly List<Appoint> appoints = [new Appoint(id: "elec", nom: "Résistance électrique", rendement: 1.0, prix: 0.25, co2: 0.065), new Appoint(id: "gaz", nom: "Chaudière gaz à condensation", rendement: 0.92, prix: 0.12, co2: 0.227), new Appoint(id: "pac", nom: "Pompe à chaleur (COP saisonnier 3)", rendement: 3.0, prix: 0.25, co2: 0.065), new Appoint(id: "granules", nom: "Chaudière à granulés", rendement: 0.88, prix: 0.09, co2: 0.030), new Appoint(id: "fioul", nom: "Chaudière fioul (ancienne installation)", rendement: 0.85, prix: 0.13, co2: 0.324), ];
    public static double clarteJour(int j) {
        // Arithmétique 64 bits avec débordement, comme &* et &+ en Swift
        ulong x = unchecked((ulong)((long)j * 2654435761L + 97));
        x ^= x >> 13;
        x = unchecked(x * 0x5bd1e995UL);
        x ^= x >> 15;
        var u = (double)(x % 10000) / 10000;
        return 0.35 + 1.3 * u;
    }
    public static readonly List<double> profilPuisage = iife(() => { List<double> p = [0, 0, 0, 0, 0, 0, 3, 10, 9, 4, 2, 3, 6, 4, 2, 2, 2, 3, 6, 10, 9, 7, 3, 1]; var s = p.reduce(0.0, (x_, y_) => x_ + y_); return p.map(a0 => a0 / s); });
    public sealed class ResultatSim {
        public (double besoinECS, double besoinChauf, double solaire, double appoint, double capteurs, double irr)[] mois = Enumerable.Repeat((besoinECS: 0.0, besoinChauf: 0.0, solaire: 0.0, appoint: 0.0, capteurs: 0.0, irr: 0.0), 12).ToArray();
        public int heuresStagnation = 0;
        public double tMax = 0.0;
        public List<(double g, double haut, double bas)> jourHiver = [];
        public List<(double g, double haut, double bas)> jourEte = [];
        public double pertesBallon = 0.0;
        public ResultatSim() { }
    }
    public sealed class SolSimulation : Calculator {
        public override string id => "sol.simulation";
        public override string title => "Simulation solaire heure par heure";
        public override Category category => Cat.solaire;
        public override string summary => "Simulation annuelle heure par heure d'un chauffe-eau solaire ou d'un système combiné chauffage + eau chaude : ballon stratifié, régulation différentielle, appoint, surchauffe, économies d'énergie et de CO2.";
        public override List<string> references => ["Modèle de simulation horaire inspiré de SimSol (CSTB) et de TRNSYS : capteur NF EN ISO 9806, ballon stratifié à 8 couches, régulation différentielle", "NF EN 12976 et NF EN 12977 (performances des systèmes solaires), NF DTU 65.12 (mise en œuvre)", "Rayonnement horaire : Collares-Pereira et Rabl, fraction diffuse d'Erbs, ciel isotrope de Liu et Jordan", "Facteurs d'émission : base carbone ADEME (valeurs arrondies)"];
        public override List<string> limits => ["Année type reconstituée à partir de moyennes mensuelles et d'une alternance de jours clairs et couverts : pour un dossier, comparer avec un fichier météo horaire réel", "Échangeur solaire en bas de ballon, appoint dans le tiers haut, mitigeur thermostatique en sortie", "Chauffage (système combiné) : déperditions proportionnelles à l'écart à 18 °C, émetteurs alimentés par le ballon dès qu'il est assez chaud", "Prix et émissions indicatifs, à adapter au contrat d'énergie"];
        public override List<string> collapsedGroups => ["Économie", "Ballon et régulation"];
        public override List<Field> fields => [Field.choice("systeme", "Système", [new Choice("cesi", "Chauffe-eau solaire (eau chaude seule)"), new Choice("ssc", "Système solaire combiné (chauffage + eau chaude)")], "cesi", group: "Installation"), Field.choice("site", "Site", sitesSol.map(a0 => new Choice(a0.id, a0.nom)), "lyon", group: "Installation"), Field.number("npers", "Nombre de personnes", unit: "pers.", 4, min: 1, step: 1, group: "Eau chaude"), Field.number("lpers", "Consommation par personne", unit: "L/j", 50, min: 5, max: 200, step: 5, group: "Eau chaude"), Field.number("tecs", "Température de l'eau chaude au robinet", unit: "°C", 50, min: 40, max: 65, step: 5, group: "Eau chaude"), Field.number("deper", "Déperditions du logement", unit: "W/K", 120, min: 20, max: 1000, step: 10, group: "Chauffage (système combiné)", help: "Maison RT 2012 ≈ 80 à 120 W/K ; maison des années 1980 ≈ 200 à 300 W/K"), Field.choice("emetteur", "Émetteurs", [new Choice("pc", "Plancher chauffant (35 °C)"), new Choice("bt", "Radiateurs basse température (45 °C)"), new Choice("rad", "Radiateurs classiques (60 °C)")], "pc", group: "Chauffage (système combiné)"), Field.choice("capteur", "Type de capteur", capteurs.map(a0 => new Choice(a0.id, a0.nom)), "plan", group: "Capteurs"), Field.number("eta0", "η0 si « Autre »", unit: "", 0.78, min: 0.3, max: 0.95, step: 0.01, group: "Capteurs"), Field.number("a1", "a1 si « Autre »", unit: "W/(m²·K)", 3.6, min: 0.5, max: 20, step: 0.1, group: "Capteurs"), Field.number("a2", "a2 si « Autre »", unit: "W/(m²·K²)", 0.014, min: 0, max: 0.1, step: 0.001, group: "Capteurs"), Field.number("surface", "Surface de capteurs", unit: "m²", 4.6, min: 0.5, step: 0.1, group: "Capteurs"), Field.number("pente", "Inclinaison", unit: "°", 45, min: 0, max: 90, step: 5, group: "Capteurs"), Field.number("azimut", "Écart par rapport au sud", unit: "°", 0, min: 0, max: 90, step: 5, group: "Capteurs"), Field.number("ballon", "Volume du ballon", unit: "L", 300, min: 80, step: 50, group: "Ballon et régulation"), Field.number("consigne", "Consigne d'appoint (haut du ballon)", unit: "°C", 55, min: 45, max: 70, step: 5, group: "Ballon et régulation"), Field.number("tlocal", "Température du local du ballon", unit: "°C", 15, min: 0, max: 25, step: 1, group: "Ballon et régulation"), Field.number("tmax", "Température maximale du ballon", unit: "°C", 85, min: 60, max: 95, step: 5, group: "Ballon et régulation"), Field.choice("appoint", "Énergie d'appoint", appoints.map(a0 => new Choice(a0.id, a0.nom)), "elec", group: "Économie"), Field.number("cout", "Coût de l'installation solaire (aides déduites)", unit: "€", 4500, min: 0, step: 500, group: "Économie"), ];
        public override bool isVisible(Field f, Inputs i) {
            if (new[] { "eta0", "a1", "a2" }.ToList().contains(f.id)) {
                return i.str("capteur") == "autre";
            }
            if (new[] { "deper", "emetteur" }.ToList().contains(f.id)) {
                return i.str("systeme") == "ssc";
            }
            return true;
        }
        public ResultatSim simuler(SiteSol site, double A, double eta0, double a1, double a2, double pente, double azimut, double V, double vj, double tecs, double consigne, double tlocal, double tmax, bool ssc, double H, double tDepart) {
            var res = new ResultatSim();
            var nN = 8;
            var mN = V / Double(nN);
            var T = repeating(20.0, nN);
            var ua = (0.8 + 0.0035 * V) / Double(nN);
            var rad = Math.PI / 180;
            var phi = site.lat * rad;
            var b = pente * rad;
            var gam = azimut * rad;
            var cp = 4186.0;
            var debitCapt = 25.0 * A / 3600;
            var nHaut = nN - 3;
            var jour = 0;
            for (int m = 0; m < 12; m++) {
                for (int _k = 0; _k < Int(joursMois [m]); _k++) {
                    var n = jour + 1;
                    var d = 23.45 * sin(rad * 360 * Double(284 + n) / 365) * rad;
                    var ws = acos(max(- 1, min(1, - tan(phi) * tan(d))));
                    var i0 = 1367 * (1 + 0.033 * cos(rad * 360 * Double(n) / 365));
                    var h0 = 24 / Math.PI * i0 / 1000 * (cos(phi) * cos(d) * sin(ws) + ws * sin(phi) * sin(d));
                    var kt = min(0.78, max(0.05, site.h [m] / max(h0, 0.01) * clarteJour(jour)));
                    var hJour = kt * h0;
                    var fdJ = kt < 0.715 ? max(0.25, 1 - 2.272 * kt + 9.473 * kt * kt - 21.856 * pow(kt, 3) + 14.648 * pow(kt, 4)) : 0.18;
                    var aCP = 0.409 + 0.5016 * sin(ws - 1.047);
                    var bCP = 0.6609 - 0.4767 * sin(ws - 1.047);
                    for (int h = 0; h < 24; h++) {
                        var w = (Double(h) + 0.5 - 12) * 15 * rad;
                        var G = 0.0;
                        var Gh = 0.0;
                        if (abs(w) < ws) {
                            var denom = sin(ws) - ws * cos(ws);
                            var rt = Math.PI / 24 * (aCP + bCP * cos(w)) * (cos(w) - cos(ws)) / denom;
                            var rd = Math.PI / 24 * (cos(w) - cos(ws)) / denom;
                            Gh = max(0, rt * hJour * 1000);
                            var gd = min(Gh, rd * fdJ * hJour * 1000);
                            var cz = cos(phi) * cos(d) * cos(w) + sin(phi) * sin(d);
                            var sinz = (1 - cz * cz).squareRoot();
                            var azs = sinz > 1e-6 ? (w > 0 ? 1.0 : - 1.0) * acos(max(- 1, min(1, (cz * sin(phi) - sin(d)) / (sinz * cos(phi))))) : 0;
                            var ct = cz * cos(b) + sinz * sin(b) * cos(azs - gam);
                            var rb = cz > 0.087 ? max(0, ct) / cz : 0;
                            G = (Gh - gd) * rb + gd * (1 + cos(b)) / 2 + Gh * 0.2 * (1 - cos(b)) / 2;
                        }
                        var ta = site.ta [m] + 4.5 * cos(2 * Math.PI * (Double(h) - 15) / 24);
                        var tef = eauFroide(m);
                        res.mois [m].irr += G / 1000;
                        var qCapt = 0.0;
                        if (G > 50 && T [nN - 1] < tmax) {
                            var tin = T [0];
                            var tm = tin + 3;
                            for (int _k_ = 0; _k_ < 3; _k_++) {
                                var eta = eta0 - a1 * (tm - ta) / G - a2 * pow(tm - ta, 2) / G;
                                qCapt = max(0, eta * G * A) * 0.95;
                                tm = tin + qCapt / (2 * debitCapt * cp);
                            }
                            if (qCapt < 20) {
                                qCapt = 0;
                            }
                        } else if (G > 300 && T [nN - 1] >= tmax) {
                            res.heuresStagnation += 1;
                        }
                        if (qCapt > 0) {
                            var tout = T [0] + qCapt / (debitCapt * cp);
                            _ = tout;
                            var reste = 0.0;
                            T [0] += qCapt * 3600 / (mN * cp);
                            res.mois [m].capteurs += (qCapt * 3600 - reste) / 3.6e6;
                        }
                        var vDraw = vj * profilPuisage [h];
                        var besoinECS = vDraw * cp * (tecs - tef) / 3.6e6;
                        res.mois [m].besoinECS += besoinECS;
                        if (vDraw > 0) {
                            var vChaud = T [nN - 1] > tecs ? vDraw * (tecs - tef) / (T [nN - 1] - tef) : vDraw;
                            while (vChaud > 1e-6) {
                                var part = min(vChaud, mN);
                                foreach (var k in stride(nN - 1, 0, - 1)) {
                                    T [k] = (T [k] * (mN - part) + T [k - 1] * part) / mN;
                                }
                                T [0] = (T [0] * (mN - part) + tef * part) / mN;
                                vChaud -= part;
                            }
                        }
                        var besoinCh = 0.0;
                        if (ssc && (ta < 16) && (new[] { 9, 10, 11, 0, 1, 2, 3, 4 }.ToList().contains(m))) {
                            besoinCh = H * (18 - ta) / 1000;
                            res.mois [m].besoinChauf += besoinCh;
                            var dispo = 0.0;
                            for (int k = 2; k < nHaut; k++) {
                                if (!(T [k] > tDepart + 3)) continue;
                                dispo += (T [k] - (tDepart - 5)) * mN * cp / 3.6e6;
                            }
                            var pris = min(dispo, besoinCh);
                            if (dispo > 0) {
                                var ratio = pris / dispo;
                                for (int k = 2; k < nHaut; k++) {
                                    if (!(T [k] > tDepart + 3)) continue;
                                    T [k] -= (T [k] - (tDepart - 5)) * ratio;
                                }
                            }
                            res.mois [m].appoint += besoinCh - pris;
                        }
                        for (int k = 0; k < nN; k++) {
                            var dq = ua * (T [k] - tlocal) * 3600;
                            T [k] -= dq / (mN * cp);
                            res.pertesBallon += dq / 3.6e6;
                        }
                        for (int k = nHaut; k < nN; k++) {
                            if (!(T [k] < consigne)) continue;
                            var dq = (consigne - T [k]) * mN * cp;
                            T [k] = consigne;
                            res.mois [m].appoint += dq / 3.6e6;
                        }
                        var change = true;
                        while (change) {
                            change = false;
                            for (int k = 0; k < (nN - 1); k++) {
                                if (!(T [k] > T [k + 1] + 0.01)) continue;
                                var moy = (T [k] + T [k + 1]) / 2;
                                T [k] = moy;
                                T [k + 1] = moy;
                                change = true;
                            }
                        }
                        res.tMax = max(res.tMax, T [nN - 1]);
                        if (jour == 16) {
                            res.jourHiver.append((G, T [nN - 1], T [0]));
                        }
                        if (jour == 196) {
                            res.jourEte.append((G, T [nN - 1], T [0]));
                        }
                    }
                    jour += 1;
                }
            }
            var uaTot = 0.8 + 0.0035 * V;
            for (int m = 0; m < 12; m++) {
                var @ref = res.mois [m].besoinECS + res.mois [m].besoinChauf + uaTot * (consigne - tlocal) * joursMois [m] * 24.0 / 1000;
                res.mois [m].solaire = max(0, @ref - res.mois [m].appoint);
            }
            return res;
        }
        public override CalcResult compute(Inputs i) {
            var n = i.num("npers");
            var lp = i.num("lpers");
            var tecs = i.num("tecs");
            var A = i.num("surface");
            var V = i.num("ballon");
            var consigne = max(i.num("consigne"), tecs);
            if (!((n > 0) && (lp > 0) && (A > 0) && (V > 0))) {
                return CalcResult.failure("Besoins, surface et volume doivent être positifs.");
            }
            if (!((sitesSol.first(a0 => a0.id == i.str("site")) ?? sitesSol.first()) is {} site)) {
                return CalcResult.failure("Site inconnu.");
            }
            var c = capteurs.first(a0 => a0.id == i.str("capteur")) ?? capteurs [0];
            var eta0 = c.id == "autre" ? i.num("eta0") : c.eta0;
            var a1 = c.id == "autre" ? i.num("a1") : c.a1;
            var a2 = c.id == "autre" ? i.num("a2") : c.a2;
            var ssc = i.str("systeme") == "ssc";
            double tDep = new Dictionary<string, double> { ["pc"] = 35, ["bt"] = 45, ["rad"] = 60 }.getV(i.str("emetteur")) ?? 35;
            var vj = n * lp;
            var s = simuler(site: site, A: A, eta0: eta0, a1: a1, a2: a2, pente: i.num("pente"), azimut: i.num("azimut"), V: V, vj: vj, tecs: tecs, consigne: consigne, tlocal: i.num("tlocal"), tmax: i.num("tmax"), ssc: ssc, H: i.num("deper"), tDepart: tDep);
            var besoinECS = s.mois.reduce(0.0, (a0, a1) => a0 + a1.besoinECS);
            var besoinCh = s.mois.reduce(0.0, (a0, a1) => a0 + a1.besoinChauf);
            var besoin = besoinECS + besoinCh;
            var solaire = s.mois.reduce(0.0, (a0, a1) => a0 + a1.solaire);
            var appointTot = s.mois.reduce(0.0, (a0, a1) => a0 + a1.appoint);
            var capt = s.mois.reduce(0.0, (a0, a1) => a0 + a1.capteurs);
            var irr = s.mois.reduce(0.0, (a0, a1) => a0 + a1.irr);
            var sansSolaire = besoin + (0.8 + 0.0035 * V) * (consigne - i.num("tlocal")) * 8.76;
            var f = sansSolaire > 0 ? min(1, solaire / sansSolaire) : 0;
            var rendCapt = irr > 0 ? capt / (irr * A) : 0;
            var ap = appoints.first(a0 => a0.id == i.str("appoint")) ?? appoints [0];
            var evite = max(0, sansSolaire - appointTot);
            var finalEvite = evite / ap.rendement;
            var euros = finalEvite * ap.prix;
            var co2 = finalEvite * ap.co2;
            var retour = euros > 0 ? i.num("cout") / euros : double.PositiveInfinity;
            double? fchart = default;
            if (!ssc) {
                var cesi = new SolCESI();
                var vals = cesi.defaults;
                foreach (var k in new[] { "npers", "lpers", "site", "pente", "azimut", "capteur", "eta0", "a1", "a2", "surface", "ballon" }.ToList()) {
                    if ((i.values.get(k)) is {} v_) {
                        vals [k] = v_;
                    }
                }
                vals ["tecs"] = Value.number(tecs);
                vals ["pertes"] = Value.number(10);
                var rr = cesi.compute(new Inputs(values: vals, fields: cesi.fields));
                if ((rr.keyResults.first()?.value) is {} v) {
                    fchart = parseNombre(v);
                }
            }
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: ssc ? "Couverture solaire (chauffage + eau chaude)" : "Couverture solaire de l'eau chaude", value: Fmt.n(f * 100, 0), unit: "%", highlight: true), new KeyResult(label: "Énergie solaire utile", value: Fmt.n(solaire, 0), unit: "kWh/an"), new KeyResult(label: "Énergie d'appoint", value: Fmt.n(appointTot, 0), unit: "kWh/an"), new KeyResult(label: "Économie", value: Fmt.n(euros, 0), unit: "€/an"), new KeyResult(label: "CO2 évité", value: Fmt.n(co2, 0), unit: "kg/an"), new KeyResult(label: "Temps de retour", value: retour.isFinite() ? Fmt.n(retour, 1) : "—", unit: "ans"), new KeyResult(label: "Rendement moyen des capteurs", value: Fmt.n(rendCapt * 100, 0), unit: "%"), new KeyResult(label: "Productivité", value: Fmt.n(capt / A, 0), unit: "kWh/m²/an"), ];
            r.checks = [new Check(label: "Heures de surchauffe (capteurs à l'arrêt, ballon plein)", computed: $"{(s.heuresStagnation)} h/an", limit: "≤ 150 h/an conseillé", status: s.heuresStagnation <= 150 ? Status.ok : Status.warning), new Check(label: "Température maximale atteinte dans le ballon", computed: Fmt.u(s.tMax, "°C", 0), limit: "≤ " + Fmt.u(i.num("tmax"), "°C", 0), status: s.tMax <= i.num("tmax") + 0.5 ? Status.ok : Status.warning), ];
            if ((fchart) is {} fc) {
                r.checks.append(new Check(label: "Écart avec la méthode mensuelle f-chart", computed: $"{(Fmt.n(f * 100, 0))} % / {(Fmt.n(fc, 0))} %", limit: "écart ≤ 15 points (la méthode mensuelle ignore la zone d'appoint)", status: abs(f * 100 - fc) <= 15 ? Status.ok : Status.warning));
            }
            r.tables = [new ResultTable(title: "Bilan mensuel simulé", headers: ssc ? ["Mois", "Eau chaude", "Chauffage", "Solaire", "Appoint", "Couverture"] : ["Mois", "Besoins", "Solaire", "Appoint", "Couverture"], rows: s.mois.enumerated().map(kx_ => { var (k, x) = kx_; var b = x.besoinECS + x.besoinChauf; var @ref = b + (0.8 + 0.0035 * V) * (consigne - i.num("tlocal")) * joursMois [k] * 24.0 / 1000; var fc = @ref > 0 ? min(100, x.solaire / @ref * 100) : 0; return ssc ? new List<string> { nomsMois [k], Fmt.n(x.besoinECS, 0), Fmt.n(x.besoinChauf, 0), Fmt.n(x.solaire, 0), Fmt.n(x.appoint, 0), Fmt.pct(fc, 0) } : new List<string> { nomsMois [k], Fmt.n(b, 0), Fmt.n(x.solaire, 0), Fmt.n(x.appoint, 0), Fmt.pct(fc, 0) }; }).Concat([ssc ? new List<string> { "Année", Fmt.n(besoinECS, 0), Fmt.n(besoinCh, 0), Fmt.n(solaire, 0), Fmt.n(appointTot, 0), Fmt.pct(f * 100, 0) } : new List<string> { "Année", Fmt.n(besoin, 0), Fmt.n(solaire, 0), Fmt.n(appointTot, 0), Fmt.pct(f * 100, 0) }]).ToList(), highlightRow: 12)];
            r.figures = [Fig.monthly(title: "Besoins et apport solaire simulés", months: nomsMois, needs: s.mois.map(a0 => a0.besoinECS + a0.besoinChauf), solar: s.mois.map(a0 => min(a0.solaire, a0.besoinECS + a0.besoinChauf))), Fig.typicalDays(winter: s.jourHiver, summer: s.jourEte, consigne: consigne), Fig.solarSchema(collectors: Int((A / c.surface).rounded(FloatingPointRoundingRule.up)), tank: V, collective: false), ];
            r.steps = [new Step(label: "Année type", formula: "8 760 pas horaires ; irradiation journalière = moyenne du mois × indice de clarté du jour", substituted: $"{(site.nom)}, capteurs {(Fmt.n(i.num("pente"), 0))}°, écart au sud {(Fmt.n(i.num("azimut"), 0))}°", result: $"irradiation sur les capteurs : {(Fmt.n(irr, 0))} kWh/m²/an"), new Step(label: "Capteur (chaque heure)", formula: "Q = A × (η0 G − a1 (Tm − Ta) − a2 (Tm − Ta)²) × 0,95, si Q > 0 et ballon < Tmax", substituted: $"η0 = {(Fmt.n(eta0, 2))} ; a1 = {(Fmt.n(a1, 2))} ; a2 = {(Fmt.n(a2, 3))} ; A = {(Fmt.n(A, 1))} m²", result: $"énergie captée : {(Fmt.n(capt, 0))} kWh/an"), new Step(label: "Ballon stratifié", formula: "8 couches ; échangeur en bas, appoint dans les 3 couches hautes, puisage en haut, eau froide en bas", substituted: $"V = {(Fmt.n(V, 0))} L ; consigne {(Fmt.n(consigne, 0))} °C ; pertes {(Fmt.n(0.8 + 0.0035 * V, 2))} W/K", result: $"pertes du ballon : {(Fmt.n(s.pertesBallon, 0))} kWh/an"), new Step(label: "Couverture", formula: "f = énergie solaire utile / besoins", substituted: $"{(Fmt.n(solaire, 0))} / {(Fmt.n(besoin, 0))}", result: $"f = {(Fmt.n(f * 100, 1))} %"), new Step(label: $"Économie ({(ap.nom.lowercased())})", formula: "énergie finale évitée = appoint évité / rendement ; € = énergie × prix ; CO2 = énergie × facteur", substituted: $"rendement {(Fmt.n(ap.rendement, 2))} ; {(Fmt.n(ap.prix, 2))} €/kWh ; {(Fmt.n(ap.co2, 3))} kg/kWh", result: $"{(Fmt.n(euros, 0))} €/an ; {(Fmt.n(co2, 0))} kg CO2/an"), ];
            r.notes = ["Ce calcul refait le principe de SimSol avec des équipements actuels : capteurs selon NF EN ISO 9806, ballon stratifié, appoints modernes (PAC, granulés) et système combiné.", "Le cas d'origine est toujours possible : choisir « plan vitré non sélectif » et un appoint électrique ou fioul."];
            if (ssc && tDep >= 60) {
                r.notes.append("Radiateurs classiques à 60 °C : le solaire couvre peu le chauffage. Un plancher chauffant à 35 °C double environ l'apport sur le chauffage.");
            }
            return r;
        }
    }
}
