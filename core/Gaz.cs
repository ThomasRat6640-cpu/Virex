// Porté depuis Sources/CalculLibre/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace CalculLibre.Core;

public static partial class GazModules
{
    public static List<Calculator> all => [new GazTuyauterie(), new GazCapaciteTampon(), new GazConversionGPL(), new GazConvertisseurDebit()];
    public sealed class GazType {
        public string id;
        public string nom;
        public double pcs;
        public double pci;
        public double d;
        public double rho => d * 1.2255;
        public double pcsMasse => pcs / rho;
        public double pciMasse => pci / rho;
        public double ws => pcs / d.squareRoot();
        public double wi => pci / d.squareRoot();
        public GazType(string id, string nom, double pcs, double pci, double d) {
            this.id = id;
            this.nom = nom;
            this.pcs = pcs;
            this.pci = pci;
            this.d = d;
        }
    }
    public static readonly List<GazType> gazTypes = [new GazType(id: "g20", nom: "G20 — gaz naturel type H (méthane)", pcs: 37.78, pci: 34.02, d: 0.555), new GazType(id: "g25", nom: "G25 — gaz naturel type L (86 % CH₄ / 14 % N₂)", pcs: 32.49, pci: 29.25, d: 0.612), new GazType(id: "g31", nom: "G31 — propane", pcs: 95.65, pci: 88.00, d: 1.550), new GazType(id: "g30", nom: "G30 — butane", pcs: 125.81, pci: 116.09, d: 2.075), ];
    public static GazType gaz(string id) {
        return gazTypes.first(a0 => a0.id == id) ?? gazTypes [0];
    }
    public static readonly List<Choice> choixGaz = gazTypes.map(a0 => new Choice(a0.id, a0.nom));
    public static readonly double f15vers0 = 273.15 / 288.15;
    public sealed class Tube {
        public string fam;
        public string nom;
        public double di;
        public Tube(string fam, string nom, double di) {
            this.fam = fam;
            this.nom = nom;
            this.di = di;
        }
    }
    public static readonly List<Tube> tubes = [new Tube(fam: "cuivre", nom: "Cu 10 × 1", di: 8), new Tube(fam: "cuivre", nom: "Cu 12 × 1", di: 10), new Tube(fam: "cuivre", nom: "Cu 14 × 1", di: 12), new Tube(fam: "cuivre", nom: "Cu 16 × 1", di: 14), new Tube(fam: "cuivre", nom: "Cu 18 × 1", di: 16), new Tube(fam: "cuivre", nom: "Cu 22 × 1", di: 20), new Tube(fam: "cuivre", nom: "Cu 28 × 1", di: 26), new Tube(fam: "cuivre", nom: "Cu 35 × 1,5", di: 32), new Tube(fam: "cuivre", nom: "Cu 42 × 1,5", di: 39), new Tube(fam: "cuivre", nom: "Cu 54 × 2", di: 50), new Tube(fam: "acier", nom: "Acier DN 15 (21,3 × 2,6)", di: 16.1), new Tube(fam: "acier", nom: "Acier DN 20 (26,9 × 2,6)", di: 21.7), new Tube(fam: "acier", nom: "Acier DN 25 (33,7 × 3,2)", di: 27.3), new Tube(fam: "acier", nom: "Acier DN 32 (42,4 × 3,2)", di: 36.0), new Tube(fam: "acier", nom: "Acier DN 40 (48,3 × 3,2)", di: 41.9), new Tube(fam: "acier", nom: "Acier DN 50 (60,3 × 3,6)", di: 53.1), new Tube(fam: "acier", nom: "Acier DN 65 (76,1 × 3,6)", di: 68.9), new Tube(fam: "acier", nom: "Acier DN 80 (88,9 × 4,0)", di: 80.9), new Tube(fam: "pe", nom: "PE 20 × 2 (SDR 11)", di: 16), new Tube(fam: "pe", nom: "PE 25 × 2,3 (SDR 11)", di: 20.4), new Tube(fam: "pe", nom: "PE 32 × 3 (SDR 11)", di: 26), new Tube(fam: "pe", nom: "PE 40 × 3,7 (SDR 11)", di: 32.6), new Tube(fam: "pe", nom: "PE 50 × 4,6 (SDR 11)", di: 40.8), new Tube(fam: "pe", nom: "PE 63 × 5,8 (SDR 11)", di: 51.4), ];
    public sealed class GazTuyauterie : Calculator {
        public override string id => "gaz.tuyauterie";
        public override string title => "Tuyauterie gaz";
        public override Category category => Cat.gaz;
        public override string summary => "Diamètre d'une canalisation de gaz selon le débit, la longueur et la perte de pression admissible, par la formule de Renouard linéaire (basse pression) ou quadratique (moyenne pression).";
        public override List<string> references => ["NF DTU 61.1 P4 (installations de gaz — calcul des diamètres, formule de Renouard)", "Arrêté du 23 février 2018 relatif aux règles techniques et de sécurité applicables aux installations de gaz combustible", "NF EN 1057 (cuivre), NF EN 10255 (acier), NF EN 1555 (polyéthylène)", "NF EN 437 (gaz d'essai : densités relatives)"];
        public override List<string> limits => ["Formule de Renouard valable pour Q/D ≤ 150 (régime turbulent lisse, exposant 1,82)", "Longueur à saisir en longueur équivalente : ajouter l'équivalent des coudes, tés et robinets (usuellement +10 à +20 %)", "Renouard linéaire : pressions de service jusqu'à 400 mbar avec une perte faible ; au-delà, forme quadratique obligatoire", "Tube droit sans compteur ni détendeur : leurs pertes propres sont à retrancher de la perte admissible"];
        public override List<Field> fields => [Field.choice("gaz", "Gaz distribué", choixGaz, "g20", group: "Gaz"), Field.choice("mode", "Je connais", [new Choice("q", "Le débit en m³/h"), new Choice("p", "La puissance en kW")], "p", group: "Gaz"), Field.number("q", "Débit", unit: "m³/h", 3, min: 0.01, group: "Gaz"), Field.number("pkw", "Puissance utile des appareils", unit: "kW", 30, min: 0.1, group: "Gaz"), Field.number("sim", "Coefficient de simultanéité", unit: "", 1, min: 0.3, max: 1, step: 0.05, group: "Gaz"), Field.number("l", "Longueur équivalente", unit: "m", 15, min: 0.1, group: "Canalisation"), Field.choice("fam", "Nature du tube", [new Choice("cuivre", "Cuivre (NF EN 1057)"), new Choice("acier", "Acier (NF EN 10255)"), new Choice("pe", "Polyéthylène SDR 11 (NF EN 1555)")], "cuivre", group: "Canalisation"), Field.choice("regime", "Régime de calcul", [new Choice("bp", "Renouard linéaire (basse pression)"), new Choice("mp", "Renouard quadratique (moyenne pression)")], "bp", group: "Pression"), Field.number("pserv", "Pression de service", unit: "mbar", 21, min: 1, max: 4000, group: "Pression", help: "21 mbar gaz naturel BP, 37 mbar propane, 300 mbar réseau MPB"), Field.number("dpadm", "Perte de pression admissible", unit: "mbar", 1, min: 0.05, group: "Pression", help: "NF DTU 61.1 : 1 mbar en gaz naturel 21 mbar, usuellement 1,5 à 2 mbar en propane 37 mbar"), ];
        public double renouardBP(double s, double l, double q, double d) {
            return 23200 * s * l * pow(q, 1.82) / pow(d, 4.82);
        }
        public double renouardMP(double s, double l, double q, double d) {
            return 51.8 * s * l * pow(q, 1.82) / pow(d, 4.82);
        }
        public override CalcResult compute(Inputs i) {
            var g = gaz(i.str("gaz"));
            var L = i.num("l");
            var dpAdm = i.num("dpadm");
            var pServ = i.num("pserv");
            if (!((L > 0) && (dpAdm > 0) && (pServ > 0))) {
                return CalcResult.failure("Longueur, perte admissible et pression de service doivent être positives.");
            }
            double q = default;
            if (i.str("mode") == "p") {
                var pkw = i.num("pkw") * min(1, max(0.1, i.num("sim")));
                if (!(pkw > 0)) {
                    return CalcResult.failure("Puissance invalide.");
                }
                q = pkw * 3.6 / g.pci;
            } else {
                q = i.num("q") * min(1, max(0.1, i.num("sim")));
            }
            if (!(q > 0)) {
                return CalcResult.failure("Débit invalide.");
            }
            var mp = i.str("regime") == "mp";
            var pAbs1 = pServ / 1000 + 1.01325;
            if (!(dpAdm / 1000 < pAbs1)) {
                return CalcResult.failure("Perte admissible supérieure à la pression absolue de service.");
            }
            var pAbs2 = pAbs1 - dpAdm / 1000;
            var cible = mp ? pAbs1 * pAbs1 - pAbs2 * pAbs2 : dpAdm;
            double perte(double d) {
                return mp ? renouardMP(s: g.d, l: L, q: q, d: d) : renouardBP(s: g.d, l: L, q: q, d: d);
            }
            double dpMbar(double d) {
                if (!mp) {
                    return perte(d);
                }
                var p2c = pAbs1 * pAbs1 - perte(d);
                return p2c <= 0 ? double.PositiveInfinity : (pAbs1 - p2c.squareRoot()) * 1000;
            }
            var dispo = tubes.filter(a0 => a0.fam == i.str("fam"));
            if (!(!dispo.isEmpty())) {
                return CalcResult.failure("Famille de tube inconnue.");
            }
            var dTh = pow(23200 * g.d * L * pow(q, 1.82) / (mp ? cible / 51.8 * 23200 : cible), 1 / 4.82);
            List<List<string>> rows = [];
            Tube? choisi = default;
            int? hl = default;
            foreach (var t_ in dispo) {
                var dp_ = dpMbar(t_.di);
                var v_ = q / 3600 / (Math.PI * pow(t_.di / 1000, 2) / 4);
                var qd = q / t_.di;
                var ok = dp_ <= dpAdm && qd <= 150;
                if (choisi == null && ok) {
                    choisi = t_;
                    hl = rows.count();
                }
                rows.append([t_.nom, Fmt.u(t_.di, "mm", 1), dp_.isFinite() ? Fmt.u(dp_, "mbar", 3) : "—", Fmt.u(v_, "m/s", 1), Fmt.n(qd, 1), ok ? "OK" : (qd > 150 ? "Q/D > 150" : "ΔP trop forte")]);
            }
            if (!((choisi) is {} t)) {
                return CalcResult.failure("Aucun tube de cette famille ne convient : augmenter la perte admissible, fractionner le réseau ou passer en moyenne pression.");
            }
            var dp = dpMbar(t.di);
            var v = q / 3600 / (Math.PI * pow(t.di / 1000, 2) / 4);
            var vLim = pServ > 100 ? 20.0 : 6.0;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Tube retenu", value: t.nom, unit: "", highlight: true), new KeyResult(label: "Diamètre intérieur", value: Fmt.n(t.di, 1), unit: "mm"), new KeyResult(label: "Perte de pression", value: Fmt.n(dp, 3), unit: "mbar", highlight: true), new KeyResult(label: "Débit de calcul", value: Fmt.n(q, 2), unit: "m³/h"), new KeyResult(label: "Puissance correspondante (PCI)", value: Fmt.n(q * g.pci / 3.6, 1), unit: "kW"), new KeyResult(label: "Vitesse du gaz", value: Fmt.n(v, 1), unit: "m/s"), new KeyResult(label: "Diamètre intérieur théorique", value: Fmt.n(dTh, 1), unit: "mm"), ];
            r.checks = [checkLE("Perte de pression ΔP", dp, dpAdm, unit: "mbar", decimals: 3, warnAbove: 0.9), checkLE("Domaine de validité de Renouard (Q/D)", q / t.di, 150, decimals: 2), checkLE("Vitesse du gaz (critère usuel)", v, vLim, unit: "m/s", decimals: 1), ];
            r.steps = [new Step(label: "Débit de calcul", formula: i.str("mode") == "p" ? "Q = P × 3,6 / PCI × ks" : "Q = Q_appareils × ks", substituted: i.str("mode") == "p" ? $"Q = {(Fmt.n(i.num("pkw")))} × 3,6 / {(Fmt.n(g.pci))} × {(Fmt.n(i.num("sim"), 2))}" : $"Q = {(Fmt.n(i.num("q")))} × {(Fmt.n(i.num("sim"), 2))}", result: $"Q = {(Fmt.n(q, 2))} m³/h"), new Step(label: mp ? "Renouard quadratique (moyenne pression)" : "Renouard linéaire (basse pression)", formula: mp ? "P1² − P2² = 51,8 × s × L × Q^1,82 / D^4,82   (P en bar abs, L en m, Q en m³/h, D en mm)" : "ΔP = 23 200 × s × L × Q^1,82 / D^4,82   (ΔP en mbar, L en m, Q en m³/h, D en mm)", substituted: mp ? $"P1² − P2² = 51,8 × {(Fmt.n(g.d, 3))} × {(Fmt.n(L))} × {(Fmt.n(q, 2))}^1,82 / {(Fmt.n(t.di, 1))}^4,82" : $"ΔP = 23 200 × {(Fmt.n(g.d, 3))} × {(Fmt.n(L))} × {(Fmt.n(q, 2))}^1,82 / {(Fmt.n(t.di, 1))}^4,82", result: $"ΔP = {(Fmt.n(dp, 3))} mbar"), new Step(label: "Diamètre intérieur minimal", formula: "D = [23 200 × s × L × Q^1,82 / ΔP_adm]^(1/4,82)", substituted: $"ΔP_adm = {(Fmt.n(dpAdm, 2))} mbar", result: $"D ≥ {(Fmt.n(dTh, 1))} mm → {(t.nom)}"), new Step(label: "Vitesse du gaz", formula: "v = Q / (3600 × π D² / 4)", substituted: $"v = {(Fmt.n(q, 2))} / (3600 × π × {(Fmt.n(t.di / 1000, 4))}² / 4)", result: $"v = {(Fmt.n(v, 1))} m/s"), new Step(label: "Domaine de validité", formula: "Q / D ≤ 150", substituted: $"{(Fmt.n(q, 2))} / {(Fmt.n(t.di, 1))}", result: Fmt.n(q / t.di, 2)), ];
            r.tables = [new ResultTable(title: $"Tubes de la famille retenue (L = {(Fmt.n(L))} m, Q = {(Fmt.n(q, 2))} m³/h)", headers: ["Tube", "D intérieur", "ΔP", "Vitesse", "Q/D", "Statut"], rows: rows, highlightRow: hl)];
            r.notes = [$"Gaz : {(g.nom)}, densité relative s = {(Fmt.n(g.d, 3))}, PCI = {(Fmt.n(g.pci))} MJ/m³ (15 °C, 1013,25 mbar).", "Longueur équivalente : compter environ 0,5 à 1 m par coude et 1 à 2 m par robinet de dimension courante, ou majorer la longueur développée de 10 à 20 %.", "Vitesses usuelles : ≤ 6 m/s en basse pression (bruit), jusqu'à 20 m/s en moyenne pression."];
            if (i.str("fam") == "pe") {
                r.notes.append("Le polyéthylène n'est admis qu'en partie enterrée extérieure, avec transition acier avant pénétration dans le bâtiment (arrêté du 23 février 2018).");
            }
            return r;
        }
    }
    public sealed class GazCapaciteTampon : Calculator {
        public override string id => "gaz.capacite-tampon";
        public override string title => "Capacité tampon d'un réseau gaz";
        public override Category category => Cat.gaz;
        public override string summary => "Volume de capacité tampon à interposer entre la détente et les appareils : 1/500 du débit horaire jusqu'à 50 mbar, 1/1000 de 50 à 400 mbar, comparé au volume propre de la tuyauterie.";
        public override List<string> references => ["NF DTU 61.1 P1 et P4 (installations de gaz dans les bâtiments d'habitation)", "Arrêté du 23 février 2018 (installations de gaz combustible — organes de détente et de régulation)", "Règle professionnelle : volume tampon ≥ Q/500 (P ≤ 50 mbar) et ≥ Q/1000 (50 < P ≤ 400 mbar)"];
        public override List<string> limits => ["Règle de proportion interprétée comme : V[m³] ≥ Q[m³/h] / 500 (ou / 1000), c'est-à-dire 2 L (ou 1 L) de volume par m³/h de débit horaire", "La règle visant la stabilisation de la détente, le volume propre des tuyauteries situées en aval du détendeur est comptabilisé", "Ne remplace pas les prescriptions du constructeur du détendeur ni les exigences propres aux appareils à brûleur modulant", "Au-delà de 400 mbar, dimensionnement spécifique hors du champ de cette règle"];
        public override List<Field> fields => [Field.choice("gaz", "Gaz distribué", choixGaz, "g20", group: "Installation"), Field.choice("mode", "Je connais", [new Choice("q", "Le débit horaire en m³/h"), new Choice("p", "La puissance en kW")], "p", group: "Installation"), Field.number("q", "Débit horaire", unit: "m³/h", 5, min: 0.01, group: "Installation"), Field.number("pkw", "Puissance utile installée", unit: "kW", 50, min: 0.1, group: "Installation"), Field.number("pserv", "Pression en aval de la détente", unit: "mbar", 21, min: 1, max: 400, group: "Installation"), Field.number("l", "Longueur de tuyauterie en aval", unit: "m", 25, min: 0, group: "Tuyauterie existante"), Field.number("di", "Diamètre intérieur de cette tuyauterie", unit: "mm", 26, min: 4, group: "Tuyauterie existante"), ];
        public override CalcResult compute(Inputs i) {
            var g = gaz(i.str("gaz"));
            var pServ = i.num("pserv");
            if (!((pServ > 0) && (pServ <= 400))) {
                return CalcResult.failure("La règle du 1/500 — 1/1000 s'applique jusqu'à 400 mbar.");
            }
            double q = default;
            if (i.str("mode") == "p") {
                var pkw = i.num("pkw");
                if (!(pkw > 0)) {
                    return CalcResult.failure("Puissance invalide.");
                }
                q = pkw * 3.6 / g.pci;
            } else {
                q = i.num("q");
            }
            if (!(q > 0)) {
                return CalcResult.failure("Débit invalide.");
            }
            double ratio = pServ <= 50 ? 500 : 1000;
            var vMini = q / ratio;
            var di = i.num("di") / 1000;
            var L = max(0, i.num("l"));
            if (!(di > 0)) {
                return CalcResult.failure("Diamètre intérieur invalide.");
            }
            var vTuy = Math.PI * di * di / 4 * L;
            var manque = max(0, vMini - vTuy);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Volume tampon minimal", value: Fmt.n(vMini * 1000, 1), unit: "L", highlight: true), new KeyResult(label: "Règle appliquée", value: pServ <= 50 ? "1/500" : "1/1000", unit: ""), new KeyResult(label: "Débit horaire de calcul", value: Fmt.n(q, 2), unit: "m³/h"), new KeyResult(label: "Volume propre de la tuyauterie", value: Fmt.n(vTuy * 1000, 1), unit: "L"), new KeyResult(label: "Volume complémentaire à prévoir", value: Fmt.n(manque * 1000, 1), unit: "L", highlight: manque > 0), ];
            r.checks = [checkGE("Volume disponible en aval ≥ volume tampon minimal", vTuy * 1000, vMini * 1000, unit: "L", decimals: 1)];
            r.steps = [new Step(label: "Débit horaire", formula: i.str("mode") == "p" ? "Q = P × 3,6 / PCI" : "Q saisi", substituted: i.str("mode") == "p" ? $"Q = {(Fmt.n(i.num("pkw")))} × 3,6 / {(Fmt.n(g.pci))}" : "", result: $"Q = {(Fmt.n(q, 2))} m³/h"), new Step(label: "Volume tampon minimal", formula: pServ <= 50 ? "V ≥ Q / 500   (P ≤ 50 mbar)" : "V ≥ Q / 1000   (50 < P ≤ 400 mbar)", substituted: $"V ≥ {(Fmt.n(q, 2))} / {(Fmt.n(ratio, 0))}", result: $"V ≥ {(Fmt.n(vMini, 5))} m³ = {(Fmt.n(vMini * 1000, 1))} L"), new Step(label: "Volume propre de la tuyauterie aval", formula: "Vt = π D² / 4 × L", substituted: $"Vt = π × {(Fmt.n(di, 4))}² / 4 × {(Fmt.n(L))}", result: $"Vt = {(Fmt.n(vTuy * 1000, 1))} L"), new Step(label: "Complément", formula: "Vc = max(0 ; V − Vt)", substituted: $"Vc = {(Fmt.n(vMini * 1000, 1))} − {(Fmt.n(vTuy * 1000, 1))}", result: $"Vc = {(Fmt.n(manque * 1000, 1))} L"), ];
            if (manque > 0) {
                List<List<string>> rows = [];
                foreach (var t in tubes) {
                    if (!(new[] { "cuivre", "acier" }.ToList().contains(t.fam))) continue;
                    var sec = Math.PI * pow(t.di / 1000, 2) / 4;
                    if (!(sec > 0)) {
                        continue;
                    }
                    rows.append([t.nom, Fmt.u(sec * 1000 * 1000, "L/m", 3), Fmt.u(manque / sec, "m", 1)]);
                }
                r.tables = [new ResultTable(title: "Longueur de tube équivalente au volume complémentaire", headers: ["Tube", "Volume linéique", "Longueur"], rows: rows)];
            }
            List<List<string>> rows2 = [];
            foreach (var qq in new[] { 1.0, 2, 5, 10, 20, 50, 100 }.ToList()) {
                rows2.append([Fmt.u(qq, "m³/h", 0), Fmt.u(qq / 500 * 1000, "L", 1), Fmt.u(qq / 1000 * 1000, "L", 1)]);
            }
            r.tables.append(new ResultTable(title: "Volume tampon selon le débit", headers: ["Débit horaire", "≤ 50 mbar (1/500)", "50 à 400 mbar (1/1000)"], rows: rows2));
            r.notes = ["Interprétation retenue : la capacité tampon exprimée en m³ vaut au minimum le débit horaire en m³/h divisé par 500 (jusqu'à 50 mbar) ou par 1000 (de 50 à 400 mbar), soit 2 L ou 1 L par m³/h.", "Le volume peut être constitué par la tuyauterie elle-même (tronçon de diamètre supérieur) ou par une capacité dédiée placée immédiatement en aval du détendeur.", $"Gaz : {(g.nom)}, PCI = {(Fmt.n(g.pci))} MJ/m³."];
            return r;
        }
    }
    public sealed class GazConversionGPL : Calculator {
        public override string id => "gaz.conversion-gpl";
        public override string title => "Conversion GPL / gaz naturel";
        public override Category category => Cat.gaz;
        public override string summary => "Équivalences entre gaz naturel, propane et butane : PCS, PCI, débits volumiques et massiques à puissance égale, indices de Wobbe et interchangeabilité.";
        public override List<string> references => ["NF EN 437:2021 (gaz d'essai — pouvoirs calorifiques, densités, indices de Wobbe)", "NF EN 16726 / NF EN 589 et NF EN 437 (familles et groupes de gaz)", "Arrêté du 23 février 2018 (installations de gaz combustible)", "NF EN 203-1 (appareils de cuisson : adaptation au gaz et aux pressions de raccordement)"];
        public override List<string> limits => ["Valeurs des gaz de référence NF EN 437 à 15 °C et 1013,25 mbar, gaz sec : un gaz distribué réel s'en écarte de quelques pour cent", "Équivalence de débit établie à puissance utile identique (même rendement d'appareil)", "L'interchangeabilité par l'indice de Wobbe suppose la même pression d'alimentation et le même injecteur : le changement de famille de gaz exige le kit constructeur"];
        public override List<Field> fields => [Field.choice("source", "Gaz de départ", choixGaz, "g20", group: "Conversion"), Field.choice("cible", "Gaz d'arrivée", choixGaz, "g31", group: "Conversion"), Field.choice("base", "Base de calcul", [new Choice("pci", "PCI (pouvoir calorifique inférieur)"), new Choice("pcs", "PCS (pouvoir calorifique supérieur)")], "pci", group: "Conversion"), Field.choice("ref", "Conditions de référence", [new Choice("t15", "15 °C, 1013,25 mbar (NF EN 437)"), new Choice("t0", "0 °C, 1013,25 mbar (normal)")], "t15", group: "Conversion"), Field.choice("mode", "Donnée connue", [new Choice("q", "Débit du gaz de départ (m³/h)"), new Choice("p", "Puissance (kW)")], "q", group: "Quantité"), Field.number("q", "Débit du gaz de départ", unit: "m³/h", 3, min: 0.001, group: "Quantité"), Field.number("pkw", "Puissance", unit: "kW", 25, min: 0.01, group: "Quantité"), ];
        public override CalcResult compute(Inputs i) {
            var a = gaz(i.str("source"));
            var b = gaz(i.str("cible"));
            var pcs = i.str("base") == "pcs";
            var fRef = i.str("ref") == "t0" ? f15vers0 : 1.0;
            var ha = (pcs ? a.pcs : a.pci) / fRef;
            var hb = (pcs ? b.pcs : b.pci) / fRef;
            var rhoA = a.rho / fRef;
            var rhoB = b.rho / fRef;
            if (!((ha > 0) && (hb > 0))) {
                return CalcResult.failure("Pouvoir calorifique nul : gaz invalide.");
            }
            double P = default;
            double qa = default;
            if (i.str("mode") == "p") {
                P = i.num("pkw");
                if (!(P > 0)) {
                    return CalcResult.failure("Puissance invalide.");
                }
                qa = P * 3.6 / ha;
            } else {
                qa = i.num("q");
                if (!(qa > 0)) {
                    return CalcResult.failure("Débit invalide.");
                }
                P = qa * ha / 3.6;
            }
            var qb = P * 3.6 / hb;
            var ma = qa * rhoA;
            var mb = qb * rhoB;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: $"Débit équivalent en {(b.id.uppercased())}", value: Fmt.n(qb, 3), unit: "m³/h", highlight: true), new KeyResult(label: "Rapport des débits volumiques", value: Fmt.n(qb / qa, 3), unit: "", highlight: true), new KeyResult(label: "Puissance", value: Fmt.n(P, 2), unit: "kW"), new KeyResult(label: "Débit massique gaz de départ", value: Fmt.n(ma, 3), unit: "kg/h"), new KeyResult(label: "Débit massique gaz d'arrivée", value: Fmt.n(mb, 3), unit: "kg/h"), new KeyResult(label: "Indices de Wobbe (sup.) départ / arrivée", value: $"{(Fmt.n(a.ws, 2))} / {(Fmt.n(b.ws, 2))}", unit: "MJ/m³"), ];
            var ecart = 100 * (b.ws - a.ws) / a.ws;
            r.checks = [new Check(label: "Écart d'indice de Wobbe (interchangeabilité sans réglage)", computed: Fmt.pct(ecart, 1), limit: "|écart| ≤ 5 % (sinon injecteurs et réglages à changer)", status: abs(ecart) <= 5 ? Status.ok : Status.warning)];
            r.steps = [new Step(label: "Pouvoir calorifique volumique", formula: pcs ? "PCS du gaz (NF EN 437)" : "PCI du gaz (NF EN 437)", substituted: $"{(a.id.uppercased())} : {(Fmt.n(ha, 2))} MJ/m³ — {(b.id.uppercased())} : {(Fmt.n(hb, 2))} MJ/m³", result: $"soit {(Fmt.n(ha / 3.6, 3))} et {(Fmt.n(hb / 3.6, 3))} kWh/m³"), new Step(label: "Puissance", formula: "P = Q × H / 3,6", substituted: $"P = {(Fmt.n(qa, 3))} × {(Fmt.n(ha, 2))} / 3,6", result: $"P = {(Fmt.n(P, 2))} kW"), new Step(label: "Débit équivalent à puissance égale", formula: "Q₂ = Q₁ × H₁ / H₂", substituted: $"Q₂ = {(Fmt.n(qa, 3))} × {(Fmt.n(ha, 2))} / {(Fmt.n(hb, 2))}", result: $"Q₂ = {(Fmt.n(qb, 3))} m³/h"), new Step(label: "Débits massiques", formula: "qm = Q × ρ", substituted: $"ρ({(a.id.uppercased())}) = {(Fmt.n(rhoA, 4))} kg/m³ ; ρ({(b.id.uppercased())}) = {(Fmt.n(rhoB, 4))} kg/m³", result: $"{(Fmt.n(ma, 3))} kg/h → {(Fmt.n(mb, 3))} kg/h"), new Step(label: "Indice de Wobbe", formula: "W = PCS / √d", substituted: $"W({(a.id.uppercased())}) = {(Fmt.n(a.pcs, 2))} / √{(Fmt.n(a.d, 3))} ; W({(b.id.uppercased())}) = {(Fmt.n(b.pcs, 2))} / √{(Fmt.n(b.d, 3))}", result: $"{(Fmt.n(a.ws, 2))} → {(Fmt.n(b.ws, 2))} MJ/m³ (écart {(Fmt.pct(ecart, 1))})"), ];
            List<List<string>> rows = [];
            int? hl = default;
            foreach (var (k, g) in gazTypes.enumerated()) {
                var hv = (pcs ? g.pcs : g.pci) / fRef;
                if (g.id == b.id) {
                    hl = k;
                }
                rows.append([g.nom, Fmt.u(g.pcs, "MJ/m³"), Fmt.u(g.pci, "MJ/m³"), Fmt.u(g.pcsMasse, "MJ/kg"), Fmt.n(g.d, 3), Fmt.u(g.rho / fRef, "kg/m³", 3), Fmt.u(g.ws, "MJ/m³"), Fmt.u(P * 3.6 / hv, "m³/h", 3)]);
            }
            r.tables = [new ResultTable(title: $"Caractéristiques des gaz de référence NF EN 437 et débit pour {(Fmt.n(P, 2))} kW", headers: ["Gaz", "PCS vol.", "PCI vol.", "PCS mass.", "d", "ρ", "Wobbe sup.", "Débit"], rows: rows, highlightRow: hl)];
            r.notes = [$"Conditions de référence : {(i.str("ref") == "t0" ? "0 °C" : "15 °C")}, 1013,25 mbar — le passage de 15 °C à 0 °C majore les valeurs volumiques de 5,5 %.", "Pressions de raccordement usuelles : 20 à 25 mbar en gaz naturel, 37 mbar en propane, 28 à 30 mbar en butane (NF EN 437).", $"1 kg de propane ≈ {(Fmt.n(1 / gaz("g31").rho, 3))} m³ de gaz à 15 °C ; 1 kg de butane ≈ {(Fmt.n(1 / gaz("g30").rho, 3))} m³."];
            return r;
        }
    }
    public sealed class GazConvertisseurDebit : Calculator {
        public override string id => "gaz.convertisseur-debit";
        public override string title => "Convertisseur de débits de gaz";
        public override Category category => Cat.gaz;
        public override string summary => "Passage entre puissance (kW), débit volumique (m³/h) et débit massique (kg/h) pour G20, G25, propane et butane, sur PCI ou PCS.";
        public override List<string> references => ["NF EN 437:2021 (gaz d'essai — pouvoirs calorifiques et densités de référence)", "NF EN 12405-1 (conversion de volume de gaz)", "Arrêté du 23 février 2018 (installations de gaz combustible)"];
        public override List<string> limits => ["Valeurs de référence des gaz d'essai NF EN 437 à 15 °C, 1013,25 mbar, gaz sec", "Conversion de volume limitée au passage 15 °C ↔ 0 °C (facteur 273,15/288,15) : pas de correction de pression ni de compressibilité", "Puissance = puissance thermique du gaz consommé (avant rendement de l'appareil)"];
        public override List<Field> fields => [Field.choice("gaz", "Gaz", choixGaz, "g20", group: "Gaz"), Field.choice("base", "Base", [new Choice("pci", "PCI"), new Choice("pcs", "PCS")], "pci", group: "Gaz"), Field.choice("ref", "Conditions de référence du volume", [new Choice("t15", "15 °C, 1013,25 mbar"), new Choice("t0", "0 °C, 1013,25 mbar (normal)")], "t0", group: "Gaz"), Field.choice("mode", "Donnée connue", [new Choice("kw", "Puissance (kW)"), new Choice("m3h", "Débit volumique (m³/h)"), new Choice("kgh", "Débit massique (kg/h)")], "kw", group: "Quantité"), Field.number("val", "Valeur", unit: "", 24, min: 0.0001, group: "Quantité"), Field.number("rend", "Rendement de l'appareil", unit: "%", 100, min: 10, max: 110, group: "Quantité", help: "100 % : on raisonne sur la puissance du gaz ; sinon la puissance utile en sortie est indiquée en complément"), ];
        public override CalcResult compute(Inputs i) {
            var g = gaz(i.str("gaz"));
            var pcs = i.str("base") == "pcs";
            var fRef = i.str("ref") == "t0" ? f15vers0 : 1.0;
            var hv = (pcs ? g.pcs : g.pci) / fRef;
            var hm = pcs ? g.pcsMasse : g.pciMasse;
            var rho = g.rho / fRef;
            var val = i.num("val");
            if (!(val > 0)) {
                return CalcResult.failure("La valeur doit être strictement positive.");
            }
            if (!((hv > 0) && (hm > 0) && (rho > 0))) {
                return CalcResult.failure("Caractéristiques de gaz invalides.");
            }
            var P = 0.0;
            var qv = 0.0;
            var qm = 0.0;
            switch (i.str("mode")) {
              case "m3h":
                qv = val;
                P = qv * hv / 3.6;
                qm = qv * rho;
                break;
              case "kgh":
                qm = val;
                P = qm * hm / 3.6;
                qv = qm / rho;
                break;
              default:
                P = val;
                qv = P * 3.6 / hv;
                qm = P * 3.6 / hm;
                break;
            }
            var eta = min(1.1, max(0.1, i.num("rend") / 100));
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: $"Puissance du gaz ({(pcs ? "PCS" : "PCI")})", value: Fmt.n(P, 2), unit: "kW", highlight: i.str("mode") != "kw"), new KeyResult(label: "Débit volumique", value: Fmt.n(qv, 3), unit: i.str("ref") == "t0" ? "m³(n)/h" : "m³/h (15 °C)", highlight: i.str("mode") == "kw"), new KeyResult(label: "Débit massique", value: Fmt.n(qm, 3), unit: "kg/h"), new KeyResult(label: "Consommation énergétique", value: Fmt.n(P, 2), unit: "kWh/h"), new KeyResult(label: $"Puissance utile (η = {(Fmt.pct(eta * 100, 0))})", value: Fmt.n(P * eta, 2), unit: "kW"), new KeyResult(label: "Pouvoir calorifique retenu", value: $"{(Fmt.n(hv / 3.6, 3))} kWh/m³ — {(Fmt.n(hm / 3.6, 3))}", unit: "kWh/kg"), ];
            r.steps = [new Step(label: "Pouvoir calorifique du gaz", formula: pcs ? "PCS volumique et massique" : "PCI volumique et massique", substituted: $"{(g.nom)} — {(Fmt.n(pcs ? g.pcs : g.pci, 2))} MJ/m³ à 15 °C" + (i.str("ref") == "t0" ? ", ramené à 0 °C : × 288,15/273,15" : ""), result: $"H = {(Fmt.n(hv, 2))} MJ/m³ = {(Fmt.n(hv / 3.6, 3))} kWh/m³ ; {(Fmt.n(hm, 2))} MJ/kg = {(Fmt.n(hm / 3.6, 3))} kWh/kg"), new Step(label: "Masse volumique", formula: "ρ = d × ρ_air", substituted: $"ρ = {(Fmt.n(g.d, 3))} × 1,2255" + (i.str("ref") == "t0" ? " × 288,15/273,15" : ""), result: $"ρ = {(Fmt.n(rho, 4))} kg/m³"), new Step(label: "Puissance et débits", formula: "P = Q_v × H_v / 3,6 = Q_m × H_m / 3,6 ;  Q_m = Q_v × ρ", substituted: $"P = {(Fmt.n(qv, 3))} × {(Fmt.n(hv, 2))} / 3,6", result: $"P = {(Fmt.n(P, 2))} kW ; Qv = {(Fmt.n(qv, 3))} m³/h ; Qm = {(Fmt.n(qm, 3))} kg/h"), ];
            List<List<string>> rows = [];
            int? hl = default;
            foreach (var (k, x) in gazTypes.enumerated()) {
                var h = (pcs ? x.pcs : x.pci) / fRef;
                var hmx = pcs ? x.pcsMasse : x.pciMasse;
                if (x.id == g.id) {
                    hl = k;
                }
                rows.append([x.nom, Fmt.u(h / 3.6, "kWh/m³", 3), Fmt.u(hmx / 3.6, "kWh/kg", 3), Fmt.u(x.rho / fRef, "kg/m³", 3), Fmt.u(P * 3.6 / h, "m³/h", 3), Fmt.u(P * 3.6 / hmx, "kg/h", 3)]);
            }
            r.tables = [new ResultTable(title: $"Équivalences pour {(Fmt.n(P, 2))} kW (base {(pcs ? "PCS" : "PCI")})", headers: ["Gaz", "Pouvoir cal. vol.", "Pouvoir cal. mass.", "ρ", "Débit vol.", "Débit mass."], rows: rows, highlightRow: hl)];
            r.notes = ["Les compteurs de gaz naturel comptent un volume brut ; la facturation applique un coefficient de conversion (PCS du gaz distribué et correction altitude/température).", "Ordres de grandeur : 1 m³ de gaz naturel ≈ 10,5 kWh PCS ; 1 kg de propane ≈ 14,0 kWh PCS ; 1 kg de butane ≈ 13,7 kWh PCS."];
            return r;
        }
    }
}
