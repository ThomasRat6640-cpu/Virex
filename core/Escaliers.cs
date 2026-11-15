// Porté depuis Sources/CalculLibre/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace CalculLibre.Core;

public static partial class EscaliersModules
{
    public static List<Calculator> all => [new EscalierDroit(), new EscalierQuartTournant(), new EscalierDemiTournant(), new EscalierHelicoidal(), new RampePMR(), new EffectifERP()];
    public static double blondel(double h, double g) {
        return 2 * h * 100 + g * 100;
    }
    public static Status statutBlondel(double b) {
        if (b >= 60 && b <= 64) {
            return Status.ok;
        }
        if (b >= 58 && b <= 66) {
            return Status.warning;
        }
        return Status.fail;
    }
    public static Check checkEntre(string label, double v, double lo, double hi, string unit, int? decimals = null, double tol = 0) {
        Status st = default;
        if (v >= lo && v <= hi) {
            st = Status.ok;
        } else if (v >= lo - tol && v <= hi + tol) {
            st = Status.warning;
        } else {
            st = Status.fail;
        }
        return new Check(label: label, computed: Fmt.u(v, unit, decimals), limit: $"de {(Fmt.n(lo, decimals))} à {(Fmt.u(hi, unit, decimals))}", status: st);
    }
    public static List<Field> champsCommuns(double hauteur = 2.70, double giron = 0.27, double emmarchement = 1.00) {
        return [Field.number("H", "Hauteur à monter (sol fini à sol fini)", unit: "m", hauteur, min: 0.2, max: 8, step: 0.05, group: "Géométrie"), Field.number("hCible", "Hauteur de marche souhaitée", unit: "cm", 17.5, min: 12, max: 22, step: 0.5, group: "Géométrie", help: "16 à 18 cm en habitation, 16 cm maxi en ERP pour le public"), Field.number("emmarchement", "Emmarchement (largeur utile)", unit: "m", emmarchement, min: 0.5, max: 4, step: 0.05, group: "Géométrie"), Field.number("ep", "Épaisseur du plancher haut", unit: "m", 0.22, min: 0.05, max: 1, step: 0.01, group: "Trémie"), ];
    }
    public sealed class EscalierDroit : Calculator {
        public override string id => "esc.droit";
        public override string title => "Escalier droit";
        public override Category category => Cat.escaliers;
        public override string summary => "Nombre de marches, hauteur, giron, reculement et échappée d'un escalier droit vérifiés par la relation de Blondel.";
        public override List<string> references => ["Relation de Blondel : 60 cm ≤ 2h + g ≤ 64 cm", "NF P 01-011 et NF P 01-012 (escaliers, garde-corps)", "Arrêté du 20 avril 2017, art. 7-1 (escaliers ERP : h ≤ 16 cm, g ≥ 28 cm, emmarchement ≥ 1,20 m)", "DTU 31.1 / NF DTU 36.3 (escaliers en bois)", ];
        public override List<string> limits => ["Escalier à volée droite, marches de hauteur et giron constants", "Échappée estimée par un calcul simplifié (nez de marche sous la rive de trémie)", "La vérification réglementaire ERP ou habitation reste à faire selon l'usage réel", ];
        public override List<Field> fields => [.. champsCommuns(), Field.choice("usage", "Usage", [new Choice("logement", "Logement / maison individuelle"), new Choice("collectif", "Escalier commun d'habitation collective"), new Choice("erp", "ERP — partie accessible au public")], "logement", group: "Géométrie"), Field.number("lTremie", "Longueur de trémie", unit: "m", 3.30, min: 0.3, max: 12, step: 0.05, group: "Trémie", help: "Mesurée horizontalement depuis la rive du plancher d'arrivée"), Field.number("gImpose", "Giron imposé (0 = calculé)", unit: "cm", 0, min: 0, max: 45, step: 0.5, group: "Options")];
        public override CalcResult compute(Inputs i) {
            var H = i.num("H");
            var hCible = i.num("hCible") / 100;
            var emm = i.num("emmarchement");
            var ep = i.num("ep");
            var Lt = i.num("lTremie");
            if (!((H > 0.1) && (hCible > 0.05) && (emm > 0))) {
                return CalcResult.failure("Hauteur, hauteur de marche et emmarchement doivent être positifs.");
            }
            var n = max(2.0, (H / hCible).rounded());
            var h = H / n;
            var gImp = i.num("gImpose") / 100;
            var g = gImp > 0 ? gImp : max(0.21, min(0.35, 0.63 - 2 * h));
            var b = blondel(h, g);
            var nbGirons = n - 1;
            var reculement = nbGirons * g;
            var pente = atan(h / g) * 180 / Math.PI;
            var longueurPente = (reculement * reculement + H * H).squareRoot();
            var mRisers = max(0, (Lt / g).rounded(FloatingPointRoundingRule.down));
            var echappee = mRisers * h - ep;
            var ligneFoulee = max(0.0, min(emm - 0.50, emm / 2));
            var usage = i.str("usage");
            var hMax = usage == "erp" ? 0.16 : (usage == "collectif" ? 0.17 : 0.18);
            var gMin = usage == "erp" ? 0.28 : 0.24;
            var emmMin = usage == "erp" ? 1.20 : (usage == "collectif" ? 1.00 : 0.80);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Nombre de marches", value: Fmt.n(n, 0), unit: "", highlight: true), new KeyResult(label: "Hauteur de marche h", value: Fmt.n(h * 100, 1), unit: "cm"), new KeyResult(label: "Giron g", value: Fmt.n(g * 100, 1), unit: "cm"), new KeyResult(label: "2h + g (Blondel)", value: Fmt.n(b, 1), unit: "cm"), new KeyResult(label: "Reculement (longueur au sol)", value: Fmt.n(reculement, 2), unit: "m"), new KeyResult(label: "Pente", value: Fmt.n(pente, 1), unit: "°"), new KeyResult(label: "Échappée estimée", value: Fmt.n(echappee, 2), unit: "m"), new KeyResult(label: "Longueur de limon (développé)", value: Fmt.n(longueurPente, 2), unit: "m"), ];
            r.checks = [new Check(label: "Relation de Blondel 2h + g", computed: Fmt.u(b, "cm", 1), limit: "de 60 à 64 cm", status: statutBlondel(b)), checkLE("Hauteur de marche h", (h * 1000).rounded() / 10, hMax * 100, unit: "cm", decimals: 1), checkGE("Giron g", g * 100, gMin * 100, unit: "cm", decimals: 1), checkGE("Emmarchement", emm, emmMin, unit: "m", decimals: 2), checkGE("Échappée (hauteur libre)", echappee, 1.90, unit: "m", decimals: 2), ];
            r.steps = [new Step(label: "Nombre de marches", formula: "n = arrondi(H / h_souhaitée)", substituted: $"n = arrondi({(Fmt.n(H, 2))} / {(Fmt.n(hCible, 3))})", result: $"n = {(Fmt.n(n, 0))} marches"), new Step(label: "Hauteur réelle de marche", formula: "h = H / n", substituted: $"h = {(Fmt.n(H, 2))} / {(Fmt.n(n, 0))}", result: $"h = {(Fmt.n(h * 100, 1))} cm"), new Step(label: gImp > 0 ? "Giron imposé" : "Giron par Blondel (visé à 63 cm)", formula: gImp > 0 ? "g = valeur saisie" : "g = 63 − 2 h", substituted: gImp > 0 ? $"g = {(Fmt.n(g * 100, 1))} cm" : $"g = 63 − 2 × {(Fmt.n(h * 100, 1))}", result: $"g = {(Fmt.n(g * 100, 1))} cm"), new Step(label: "Contrôle de Blondel", formula: "60 ≤ 2 h + g ≤ 64 (cm)", substituted: $"2 × {(Fmt.n(h * 100, 1))} + {(Fmt.n(g * 100, 1))}", result: $"2h + g = {(Fmt.n(b, 1))} cm"), new Step(label: "Reculement", formula: "L = (n − 1) × g", substituted: $"L = ({(Fmt.n(n, 0))} − 1) × {(Fmt.n(g, 3))}", result: $"L = {(Fmt.n(reculement, 2))} m"), new Step(label: "Échappée sous la rive de trémie", formula: "E = m × h − e,  m = partie entière de (L_trémie / g)", substituted: $"E = {(Fmt.n(mRisers, 0))} × {(Fmt.n(h, 3))} − {(Fmt.n(ep, 2))}", result: $"E = {(Fmt.n(echappee, 2))} m"), ];
            List<List<string>> rows = [];
            int? hl = default;
            foreach (var k in strideThrough(max(2.0, n - 3), n + 3, 1)) {
                var hk = H / k;
                var gk = gImp > 0 ? gImp : max(0.21, min(0.35, 0.63 - 2 * hk));
                var bk = blondel(hk, gk);
                if (k == n) {
                    hl = rows.count();
                }
                rows.append([Fmt.n(k, 0), Fmt.n(hk * 100, 1), Fmt.n(gk * 100, 1), Fmt.n(bk, 1), Fmt.n((k - 1) * gk, 2), statutBlondel(bk).label()]);
            }
            r.tables = [new ResultTable(title: "Variantes de découpage", headers: ["n marches", "h (cm)", "g (cm)", "2h+g (cm)", "Reculement (m)", "Blondel"], rows: rows, highlightRow: hl)];
            r.notes = [$"Ligne de foulée à {(Fmt.n(ligneFoulee, 2))} m du jour (50 cm pour un emmarchement courant) : c'est là que le giron se mesure.", "Échappée minimale usuelle : 1,90 m, 2,00 m recommandé ; une échappée insuffisante s'améliore en allongeant la trémie.", usage == "erp" ? "ERP accessible : h ≤ 16 cm, g ≥ 28 cm, emmarchement ≥ 1,20 m (1,40 m sans mur ni garde-corps), main courante des deux côtés, nez de marche contrastés et première/dernière marche visuellement contrastées (arrêté du 20 avril 2017, art. 7-1)." : "Habitation : h ≈ 17 à 18 cm et g ≈ 25 à 28 cm donnent un escalier confortable ; garde-corps ≥ 1,00 m (NF P 01-012).", ];
            r.figures = [Fig.stairProfile(n: Int(n), h: h, g: g, thickness: ep, infos: [$"{(Int(n))} hauteurs de {(Fmt.n(h * 100, 1))} cm", $"Blondel 2h + g = {(Fmt.n((2 * h + g) * 100, 1))} cm"])];
            return r;
        }
    }
    public sealed class EscalierQuartTournant : Calculator {
        public override string id => "esc.quart-tournant";
        public override string title => "Escalier quart tournant";
        public override Category category => Cat.escaliers;
        public override string summary => "Découpage d'un escalier à un quart tournant, avec marches balancées ou palier, et encombrement des deux volées.";
        public override List<string> references => ["Relation de Blondel : 60 cm ≤ 2h + g ≤ 64 cm", "NF P 01-011 (dimensions des escaliers), NF P 01-012 (garde-corps)", "Arrêté du 20 avril 2017, art. 7-1 (escaliers ERP)", ];
        public override List<string> limits => ["Balancement simplifié : giron constant mesuré sur la ligne de foulée (arc de cercle à 50 cm du jour)", "Ne remplace pas le tracé géométrique du balancement (collet ≥ 5 cm imposé par la mise en œuvre)", "Quart tournant à 90°, marches de hauteur constante", ];
        public override List<Field> fields => [.. champsCommuns(), Field.choice("tournant", "Type de tournant", [new Choice("balance", "Marches balancées"), new Choice("palier", "Palier carré d'angle")], "balance", group: "Tournant"), Field.number("jour", "Distance ligne de foulée / jour", unit: "m", 0.50, min: 0.2, max: 1.2, step: 0.05, group: "Tournant"), Field.number("nAvant", "Marches droites avant le tournant", unit: "", 3, min: 0, max: 30, step: 1, group: "Tournant"), Field.choice("position", "Position du tournant", [new Choice("bas", "En bas de l'escalier"), new Choice("haut", "En haut de l'escalier")], "bas", group: "Tournant")];
        public override CalcResult compute(Inputs i) {
            var H = i.num("H");
            var hCible = i.num("hCible") / 100;
            var emm = i.num("emmarchement");
            if (!((H > 0.1) && (hCible > 0.05) && (emm > 0.3))) {
                return CalcResult.failure("Hauteur, hauteur de marche et emmarchement doivent être positifs.");
            }
            var n = max(3.0, (H / hCible).rounded());
            var h = H / n;
            var g = max(0.21, min(0.35, 0.63 - 2 * h));
            var b = blondel(h, g);
            var d = min(max(i.num("jour"), 0.1), emm);
            var balance = i.str("tournant") == "balance";
            var arc = Math.PI / 2 * d;
            var nTournant = balance ? max(1.0, (arc / g).rounded()) : 0.0;
            var nDroites = max(0.0, n - 1 - nTournant);
            var nAvant = min(max(i.num("nAvant"), 0), nDroites);
            var nApres = nDroites - nAvant;
            var volee1 = nAvant * g + emm;
            var volee2 = nApres * g + emm;
            var angleParMarche = balance && nTournant > 0 ? 90 / nTournant : 0;
            var girontournant = balance && nTournant > 0 ? arc / nTournant : 0;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Nombre de marches", value: Fmt.n(n, 0), unit: "", highlight: true), new KeyResult(label: "Hauteur de marche h", value: Fmt.n(h * 100, 1), unit: "cm"), new KeyResult(label: "Giron g (ligne de foulée)", value: Fmt.n(g * 100, 1), unit: "cm"), new KeyResult(label: "2h + g (Blondel)", value: Fmt.n(b, 1), unit: "cm"), new KeyResult(label: balance ? "Marches balancées" : "Palier d'angle", value: balance ? Fmt.n(nTournant, 0) : "1 palier", unit: ""), new KeyResult(label: "Encombrement volée 1", value: Fmt.n(volee1, 2), unit: "m"), new KeyResult(label: "Encombrement volée 2", value: Fmt.n(volee2, 2), unit: "m"), ];
            r.checks = [new Check(label: "Relation de Blondel 2h + g", computed: Fmt.u(b, "cm", 1), limit: "de 60 à 64 cm", status: statutBlondel(b)), checkGE("Giron sur la ligne de foulée", (balance ? girontournant : g) * 100, 24, unit: "cm", decimals: 1), checkGE("Emmarchement", emm, 0.80, unit: "m", decimals: 2), checkGE("Girons droits disponibles", nDroites, 1, unit: "", decimals: 0), ];
            r.steps = [new Step(label: "Découpage vertical", formula: "n = arrondi(H / h_souhaitée) ; h = H / n", substituted: $"n = arrondi({(Fmt.n(H, 2))} / {(Fmt.n(hCible, 3))})", result: $"n = {(Fmt.n(n, 0))} marches, h = {(Fmt.n(h * 100, 1))} cm"), new Step(label: "Giron par Blondel", formula: "g = 63 − 2 h", substituted: $"g = 63 − 2 × {(Fmt.n(h * 100, 1))}", result: $"g = {(Fmt.n(g * 100, 1))} cm"), balance ? new Step(label: "Marches balancées dans le quart tournant", formula: "n_t = arrondi( (π/2 × d) / g ),  d = distance ligne de foulée / jour", substituted: $"n_t = arrondi( (1,571 × {(Fmt.n(d, 2))}) / {(Fmt.n(g, 3))} ) = arrondi({(Fmt.n(arc / g, 2))})", result: $"n_t = {(Fmt.n(nTournant, 0))} marches balancées, soit {(Fmt.n(angleParMarche, 1))}° par marche") : new Step(label: "Palier d'angle", formula: "palier carré de côté = emmarchement", substituted: "", result: $"palier de {(Fmt.n(emm, 2))} × {(Fmt.n(emm, 2))} m"), new Step(label: "Encombrement en plan", formula: "L1 = n1 × g + emmarchement ; L2 = n2 × g + emmarchement", substituted: $"L1 = {(Fmt.n(nAvant, 0))} × {(Fmt.n(g, 3))} + {(Fmt.n(emm, 2))} ; L2 = {(Fmt.n(nApres, 0))} × {(Fmt.n(g, 3))} + {(Fmt.n(emm, 2))}", result: $"L1 = {(Fmt.n(volee1, 2))} m, L2 = {(Fmt.n(volee2, 2))} m"), ];
            r.tables = [new ResultTable(title: "Répartition des marches", headers: ["Zone", "Nombre de girons", "Longueur en plan"], rows: [[$"Volée {(i.str("position") == "bas" ? "après" : "avant")} le tournant — droite", Fmt.n(nAvant, 0), Fmt.u(nAvant * g, "m", 2)], [balance ? "Quart tournant balancé" : "Palier d'angle", balance ? Fmt.n(nTournant, 0) : "0", Fmt.u(emm, "m", 2)], ["Seconde volée — droite", Fmt.n(nApres, 0), Fmt.u(nApres * g, "m", 2)], ])];
            r.notes = [$"Tournant situé {(i.str("position") == "bas" ? "en bas" : "en haut")} de l'escalier : la volée courte est du côté du tournant.", balance ? "Le balancement réel doit laisser un collet (giron au départ de la marche côté jour) d'au moins 5 cm ; vérifier le tracé géométrique." : "Le palier d'angle consomme une hauteur de marche sans giron : il simplifie la fabrication mais allonge l'encombrement.", "Échappée à vérifier avec le calculateur « Escalier droit » (même formule) sur la volée qui passe sous la trémie.", ];
            return r;
        }
    }
    public sealed class EscalierDemiTournant : Calculator {
        public override string id => "esc.demi-tournant";
        public override string title => "Escalier demi-tournant";
        public override Category category => Cat.escaliers;
        public override string summary => "Escalier à deux volées parallèles avec palier intermédiaire ou marches balancées à 180°, et trémie nécessaire.";
        public override List<string> references => ["Relation de Blondel : 60 cm ≤ 2h + g ≤ 64 cm", "NF P 01-011 (dimensions des escaliers)", "Arrêté du 20 avril 2017, art. 7-1 (ERP : palier de repos de 1,20 m hors débattement de porte)", ];
        public override List<string> limits => ["Deux volées droites parallèles, rotation totale de 180°", "Balancement simplifié : giron constant sur la ligne de foulée", "Palier intermédiaire supposé de profondeur égale à l'emmarchement (mini 1,00 m)", ];
        public override List<Field> fields => [.. champsCommuns(), Field.choice("tournant", "Demi-tour réalisé par", [new Choice("palier", "Palier intermédiaire"), new Choice("balance", "Marches balancées (180°)")], "palier", group: "Tournant"), Field.number("jour", "Jour entre volées", unit: "m", 0.10, min: 0, max: 2, step: 0.05, group: "Tournant", help: "Vide central entre les deux volées")];
        public override CalcResult compute(Inputs i) {
            var H = i.num("H");
            var hCible = i.num("hCible") / 100;
            var emm = i.num("emmarchement");
            var jour = i.num("jour");
            if (!((H > 0.1) && (hCible > 0.05) && (emm > 0.3))) {
                return CalcResult.failure("Hauteur, hauteur de marche et emmarchement doivent être positifs.");
            }
            var n = max(4.0, (H / hCible).rounded());
            var h = H / n;
            var g = max(0.21, min(0.35, 0.63 - 2 * h));
            var b = blondel(h, g);
            var palier = i.str("tournant") == "palier";
            var dFoulee = jour / 2 + 0.50;
            var arc = Math.PI * dFoulee;
            var nTournant = palier ? 0.0 : max(2.0, (arc / g).rounded());
            var nDroites = max(0.0, n - 1 - nTournant);
            var n1 = (nDroites / 2).rounded();
            var n2 = nDroites - n1;
            var profPalier = palier ? max(emm, 1.00) : 0;
            var longueur = max(n1, n2) * g + profPalier;
            var largeur = 2 * emm + jour;
            var hPalier = palier ? (n1 + 1) * h : 0;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Nombre de marches", value: Fmt.n(n, 0), unit: "", highlight: true), new KeyResult(label: "Hauteur de marche h", value: Fmt.n(h * 100, 1), unit: "cm"), new KeyResult(label: "Giron g", value: Fmt.n(g * 100, 1), unit: "cm"), new KeyResult(label: "2h + g (Blondel)", value: Fmt.n(b, 1), unit: "cm"), new KeyResult(label: "Trémie — longueur", value: Fmt.n(longueur, 2), unit: "m"), new KeyResult(label: "Trémie — largeur", value: Fmt.n(largeur, 2), unit: "m"), new KeyResult(label: palier ? "Hauteur du palier intermédiaire" : "Marches balancées à 180°", value: palier ? Fmt.n(hPalier, 2) : Fmt.n(nTournant, 0), unit: palier ? "m" : ""), ];
            r.checks = [new Check(label: "Relation de Blondel 2h + g", computed: Fmt.u(b, "cm", 1), limit: "de 60 à 64 cm", status: statutBlondel(b)), checkGE("Emmarchement", emm, 0.80, unit: "m", decimals: 2), palier ? checkGE("Profondeur du palier intermédiaire", profPalier, 1.00, unit: "m", decimals: 2) : checkGE("Giron sur la ligne de foulée (balancement)", (nTournant > 0 ? arc / nTournant : g) * 100, 24, unit: "cm", decimals: 1), checkGE("Marches par volée", min(n1, n2), 2, unit: "", decimals: 0), ];
            r.steps = [new Step(label: "Découpage vertical", formula: "n = arrondi(H / h_souhaitée) ; h = H / n", substituted: $"n = arrondi({(Fmt.n(H, 2))} / {(Fmt.n(hCible, 3))})", result: $"n = {(Fmt.n(n, 0))}, h = {(Fmt.n(h * 100, 1))} cm"), new Step(label: "Giron par Blondel", formula: "g = 63 − 2 h", substituted: $"g = 63 − 2 × {(Fmt.n(h * 100, 1))}", result: $"g = {(Fmt.n(g * 100, 1))} cm"), palier ? new Step(label: "Répartition des volées", formula: "n1 + n2 = n − 1 (girons), palier à mi-hauteur", substituted: $"n1 = {(Fmt.n(n1, 0))}, n2 = {(Fmt.n(n2, 0))}", result: $"palier à {(Fmt.n(hPalier, 2))} m du sol de départ") : new Step(label: "Marches balancées sur 180°", formula: "n_t = arrondi( π × d / g ),  d = jour/2 + 0,50 m", substituted: $"n_t = arrondi( 3,1416 × {(Fmt.n(dFoulee, 2))} / {(Fmt.n(g, 3))} )", result: $"n_t = {(Fmt.n(nTournant, 0))} marches balancées"), new Step(label: "Trémie", formula: "L = max(n1, n2) × g + profondeur de palier ; B = 2 × emmarchement + jour", substituted: $"L = {(Fmt.n(max(n1, n2), 0))} × {(Fmt.n(g, 3))} + {(Fmt.n(profPalier, 2))} ; B = 2 × {(Fmt.n(emm, 2))} + {(Fmt.n(jour, 2))}", result: $"L = {(Fmt.n(longueur, 2))} m, B = {(Fmt.n(largeur, 2))} m"), ];
            r.tables = [new ResultTable(title: "Répartition", headers: ["Zone", "Girons", "Hauteur montée"], rows: [["Volée 1", Fmt.n(n1, 0), Fmt.u((n1 + 1) * h, "m", 2)], [palier ? "Palier intermédiaire" : "Demi-tour balancé", palier ? "0" : Fmt.n(nTournant, 0), palier ? "0 m" : Fmt.u(nTournant * h, "m", 2)], ["Volée 2", Fmt.n(n2, 0), Fmt.u(H - (n1 + 1) * h - (palier ? 0 : nTournant * h), "m", 2)], ])];
            r.notes = [$"Le demi-tournant est l'escalier le plus compact : il demande environ {(Fmt.n(longueur, 2))} × {(Fmt.n(largeur, 2))} m de trémie pour {(Fmt.n(H, 2))} m de hauteur.", "En ERP accessible, un palier de repos horizontal de 1,20 m de longueur est exigé en haut et en bas de chaque volée (arrêté du 20 avril 2017).", "Échappée : la volée basse passe sous la volée haute ; vérifier la hauteur libre ≥ 1,90 m au nez des premières marches.", ];
            return r;
        }
    }
    public sealed class EscalierHelicoidal : Calculator {
        public override string id => "esc.helicoidal";
        public override string title => "Escalier hélicoïdal (colimaçon)";
        public override Category category => Cat.escaliers;
        public override string summary => "Diamètre, nombre de marches, angle par marche et giron à la ligne de foulée d'un escalier hélicoïdal.";
        public override List<string> references => ["Relation de Blondel : 60 cm ≤ 2h + g ≤ 64 cm (mesurée sur la ligne de foulée)", "NF P 01-011 et NF P 01-012 (escaliers et garde-corps)", "NF EN 1090-2 (exécution des structures en acier) pour la fabrication", ];
        public override List<string> limits => ["Marches rayonnantes identiques autour d'un fût central, hauteur constante", "Giron mesuré sur la ligne de foulée placée à la distance saisie de l'axe", "Un escalier hélicoïdal n'est pas accessible aux personnes handicapées et n'est pas admis comme dégagement normal en ERP", ];
        public override List<Field> fields => [Field.number("H", "Hauteur à monter", unit: "m", 2.70, min: 0.5, max: 8, step: 0.05, group: "Géométrie"), Field.number("hCible", "Hauteur de marche souhaitée", unit: "cm", 19, min: 14, max: 23, step: 0.5, group: "Géométrie"), Field.number("D", "Diamètre hors tout", unit: "m", 1.60, min: 0.8, max: 4, step: 0.05, group: "Géométrie"), Field.number("dFut", "Diamètre du fût central", unit: "m", 0.14, min: 0, max: 1.5, step: 0.02, group: "Géométrie"), Field.number("rotation", "Rotation totale", unit: "°", 360, min: 90, max: 1080, step: 15, group: "Géométrie", help: "270° pour une sortie à 90° du départ, 360° pour un tour complet"), Field.number("rFoulee", "Ligne de foulée (rayon depuis l'axe)", unit: "m", 0.50, min: 0.2, max: 2, step: 0.05, group: "Options"), Field.number("ep", "Épaisseur du plancher haut", unit: "m", 0.22, min: 0.05, max: 1, step: 0.01, group: "Options"), ];
        public override CalcResult compute(Inputs i) {
            var H = i.num("H");
            var hCible = i.num("hCible") / 100;
            var D = i.num("D");
            var dFut = i.num("dFut");
            var rot = i.num("rotation");
            var ep = i.num("ep");
            if (!((H > 0.1) && (hCible > 0.05) && (D > dFut) && (D > 0.5) && (rot > 0))) {
                return CalcResult.failure("Vérifier la hauteur, le diamètre (supérieur au fût) et la rotation.");
            }
            var R = D / 2;
            var rF = min(max(i.num("rFoulee"), dFut / 2 + 0.05), R - 0.05);
            var n = max(2.0, (H / hCible).rounded());
            var h = H / n;
            var nGirons = n - 1;
            var angle = rot / max(1, nGirons);
            var g = angle * Math.PI / 180 * rF;
            var b = blondel(h, g);
            var emm = R - dFut / 2;
            var gExt = angle * Math.PI / 180 * (R - 0.05);
            var gInt = angle * Math.PI / 180 * max(0.01, dFut / 2 + 0.05);
            var marchesParTour = 360 / angle;
            var echappee = marchesParTour * h - ep;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Nombre de marches", value: Fmt.n(n, 0), unit: "", highlight: true), new KeyResult(label: "Hauteur de marche h", value: Fmt.n(h * 100, 1), unit: "cm"), new KeyResult(label: "Angle par marche", value: Fmt.n(angle, 1), unit: "°"), new KeyResult(label: "Giron à la ligne de foulée", value: Fmt.n(g * 100, 1), unit: "cm"), new KeyResult(label: "2h + g (Blondel)", value: Fmt.n(b, 1), unit: "cm"), new KeyResult(label: "Largeur utile de marche", value: Fmt.n(emm, 2), unit: "m"), new KeyResult(label: "Échappée (hauteur libre)", value: Fmt.n(echappee, 2), unit: "m"), ];
            r.checks = [new Check(label: "Relation de Blondel 2h + g", computed: Fmt.u(b, "cm", 1), limit: "de 60 à 64 cm", status: statutBlondel(b)), checkEntre("Giron à la ligne de foulée", g * 100, 20, 32, unit: "cm", decimals: 1, tol: 2), checkGE("Giron au collet (côté fût)", gInt * 100, 5, unit: "cm", decimals: 1), checkGE("Échappée", echappee, 1.90, unit: "m", decimals: 2), checkLE("Hauteur de marche", h * 100, 21, unit: "cm", decimals: 1), ];
            r.steps = [new Step(label: "Découpage vertical", formula: "n = arrondi(H / h_souhaitée) ; h = H / n", substituted: $"n = arrondi({(Fmt.n(H, 2))} / {(Fmt.n(hCible, 3))})", result: $"n = {(Fmt.n(n, 0))} marches, h = {(Fmt.n(h * 100, 1))} cm"), new Step(label: "Angle par marche", formula: "α = rotation / (n − 1)", substituted: $"α = {(Fmt.n(rot, 0))} / {(Fmt.n(nGirons, 0))}", result: $"α = {(Fmt.n(angle, 1))}°"), new Step(label: "Giron sur la ligne de foulée", formula: "g = α(rad) × r_foulée", substituted: $"g = {(Fmt.n(angle * Math.PI / 180, 4))} × {(Fmt.n(rF, 2))}", result: $"g = {(Fmt.n(g * 100, 1))} cm"), new Step(label: "Contrôle de Blondel", formula: "60 ≤ 2 h + g ≤ 64 (cm)", substituted: $"2 × {(Fmt.n(h * 100, 1))} + {(Fmt.n(g * 100, 1))}", result: $"2h + g = {(Fmt.n(b, 1))} cm"), new Step(label: "Échappée", formula: "E = (360 / α) × h − e", substituted: $"E = {(Fmt.n(marchesParTour, 1))} × {(Fmt.n(h, 3))} − {(Fmt.n(ep, 2))}", result: $"E = {(Fmt.n(echappee, 2))} m"), ];
            r.tables = [new ResultTable(title: "Giron selon le rayon", headers: ["Position", "Rayon", "Giron"], rows: [["Collet (côté fût)", Fmt.u(max(0.01, dFut / 2 + 0.05), "m", 2), Fmt.u(gInt * 100, "cm", 1)], ["Ligne de foulée", Fmt.u(rF, "m", 2), Fmt.u(g * 100, "cm", 1)], ["Extrémité de marche", Fmt.u(R - 0.05, "m", 2), Fmt.u(gExt * 100, "cm", 1)], ], highlightRow: 1)];
            r.notes = [$"Trémie circulaire conseillée : diamètre hors tout + 2 à 5 cm de jeu, soit environ {(Fmt.n(D + 0.05, 2))} m.", $"Développé de la main courante extérieure ≈ {(Fmt.n((pow(rot * Math.PI / 180 * (R - 0.05), 2) + H * H).squareRoot(), 2))} m.", "Un escalier hélicoïdal ne peut pas servir d'escalier accessible PMR, et le giron au collet rend la descente délicate.", ];
            return r;
        }
    }
    public sealed class RampePMR : Calculator {
        public override string id => "esc.rampe-pmr";
        public override string title => "Rampe d'accès PMR";
        public override Category category => Cat.escaliers;
        public override string summary => "Longueur, pente et paliers de repos d'un plan incliné accessible, selon le référentiel neuf ou existant.";
        public override List<string> references => ["Arrêté du 20 avril 2017, art. 2 et annexe 2 (ERP neufs et IOP) : pente ≤ 5 %, tolérances 8 % sur ≤ 2 m et 10 % sur ≤ 0,50 m", "Arrêté du 8 décembre 2014, art. 2 (ERP existants) : pente ≤ 6 %, tolérances 10 % sur ≤ 2 m et 12 % sur ≤ 0,50 m", "Arrêté du 24 décembre 2015 (bâtiments d'habitation collectifs neufs) : mêmes exigences de cheminement", "Palier de repos 1,20 m × 1,40 m, en haut et en bas de chaque plan incliné et tous les 10 m si pente ≥ 4 %", ];
        public override List<string> limits => ["Rampe fixe rectiligne ; les rampes amovibles relèvent des dérogations pour l'existant", "Les garde-corps, ressauts et dévers (≤ 2 %) ne sont pas calculés ici", "La largeur minimale de cheminement retenue est 1,20 m (1,40 m recommandé)", ];
        public override List<Field> fields => [Field.choice("referentiel", "Référentiel", [new Choice("neuf", "ERP neuf / IOP — arrêté du 20/04/2017"), new Choice("existant", "ERP existant — arrêté du 08/12/2014"), new Choice("habitation", "Habitation collective neuve — arrêté du 24/12/2015")], "neuf", group: "Contexte"), Field.choice("mode", "Je connais", [new Choice("longueur", "La longueur disponible"), new Choice("pente", "La pente visée")], "longueur", group: "Contexte"), Field.number("hauteur", "Dénivelé à franchir", unit: "m", 0.40, min: 0.01, max: 5, step: 0.01, group: "Géométrie"), Field.number("longueur", "Longueur disponible (hors paliers)", unit: "m", 8.00, min: 0.1, max: 100, step: 0.1, group: "Géométrie"), Field.number("penteVisee", "Pente visée", unit: "%", 5, min: 0.5, max: 20, step: 0.5, group: "Géométrie"), Field.number("largeur", "Largeur de la rampe", unit: "m", 1.40, min: 0.5, max: 5, step: 0.05, group: "Géométrie"), ];
        public override CalcResult compute(Inputs i) {
            var h = i.num("hauteur");
            var largeur = i.num("largeur");
            if (!((h > 0) && (largeur > 0))) {
                return CalcResult.failure("Le dénivelé et la largeur doivent être positifs.");
            }
            var @ref = i.str("referentiel");
            var existant = @ref == "existant";
            var pMax = existant ? 6.0 : 5.0;
            var p8 = existant ? 10.0 : 8.0;
            var p10 = existant ? 12.0 : 10.0;
            double L = default;
            double p = default;
            if (i.str("mode") == "longueur") {
                L = i.num("longueur");
                if (!(L > 0)) {
                    return CalcResult.failure("La longueur doit être positive.");
                }
                p = 100 * h / L;
            } else {
                p = max(0.1, i.num("penteVisee"));
                L = 100 * h / p;
            }
            var Lmini = 100 * h / pMax;
            var rampant = (L * L + h * h).squareRoot();
            Status statutPente = Status.fail;
            var regle = "";
            if (p <= pMax) {
                statutPente = Status.ok;
                regle = $"pente nominale ≤ {(Fmt.n(pMax, 0))} %";
            } else if (p <= p8 && L <= 2.0) {
                statutPente = Status.warning;
                regle = $"tolérance ≤ {(Fmt.n(p8, 0))} % sur 2 m maxi";
            } else if (p <= p10 && L <= 0.50) {
                statutPente = Status.warning;
                regle = $"tolérance ≤ {(Fmt.n(p10, 0))} % sur 0,50 m maxi";
            } else {
                regle = $"hors tolérances : pente {(Fmt.pct(p))} sur {(Fmt.n(L, 2))} m";
            }
            var seuilPalier = 4.0;
            var nIntermediaires = p >= seuilPalier ? max(0.0, ((L - 0.001) / 10).rounded(FloatingPointRoundingRule.down)) : 0;
            var longueurTotale = L + (2 + nIntermediaires) * 1.40;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Pente", value: Fmt.n(p, 2), unit: "%", highlight: true), new KeyResult(label: "Longueur de rampe (projection)", value: Fmt.n(L, 2), unit: "m"), new KeyResult(label: "Longueur du rampant", value: Fmt.n(rampant, 2), unit: "m"), new KeyResult(label: $"Longueur mini pour {(Fmt.n(pMax, 0))} %", value: Fmt.n(Lmini, 2), unit: "m"), new KeyResult(label: "Paliers de repos intermédiaires", value: Fmt.n(nIntermediaires, 0), unit: ""), new KeyResult(label: "Encombrement total avec paliers", value: Fmt.n(longueurTotale, 2), unit: "m"), new KeyResult(label: "Angle", value: Fmt.n(atan(h / max(L, 0.001)) * 180 / Math.PI, 2), unit: "°"), ];
            r.checks = [new Check(label: "Pente du plan incliné", computed: Fmt.pct(p, 2), limit: $"≤ {(Fmt.n(pMax, 0))} % (ou {(Fmt.n(p8, 0))} % sur 2 m, {(Fmt.n(p10, 0))} % sur 0,50 m)", status: statutPente), checkGE("Largeur de cheminement", largeur, 1.20, unit: "m", decimals: 2), new Check(label: "Paliers de repos (1,20 × 1,40 m) en haut et en bas", computed: $"2 paliers + {(Fmt.n(nIntermediaires, 0))} intermédiaire(s)", limit: "obligatoires, et tous les 10 m si pente ≥ 4 %", status: Status.info), ];
            r.steps = [new Step(label: i.str("mode") == "longueur" ? "Pente résultante" : "Longueur nécessaire", formula: i.str("mode") == "longueur" ? "p = 100 × h / L" : "L = 100 × h / p", substituted: i.str("mode") == "longueur" ? $"p = 100 × {(Fmt.n(h, 2))} / {(Fmt.n(L, 2))}" : $"L = 100 × {(Fmt.n(h, 2))} / {(Fmt.n(p, 1))}", result: i.str("mode") == "longueur" ? $"p = {(Fmt.pct(p, 2))}" : $"L = {(Fmt.n(L, 2))} m"), new Step(label: "Longueur minimale réglementaire", formula: "L_mini = 100 × h / p_max", substituted: $"L_mini = 100 × {(Fmt.n(h, 2))} / {(Fmt.n(pMax, 0))}", result: $"L_mini = {(Fmt.n(Lmini, 2))} m"), new Step(label: "Paliers de repos", formula: "1 palier tous les 10 m de plan incliné si p ≥ 4 %", substituted: $"{(Fmt.n(L, 2))} m / 10 m", result: $"{(Fmt.n(nIntermediaires, 0))} palier(s) intermédiaire(s)"), new Step(label: "Longueur du rampant (développé)", formula: "L_r = √(L² + h²)", substituted: $"L_r = √({(Fmt.n(L, 2))}² + {(Fmt.n(h, 2))}²)", result: $"L_r = {(Fmt.n(rampant, 2))} m"), ];
            r.tables = [new ResultTable(title: "Longueur de rampe selon la pente", headers: ["Pente", "Longueur", "Admissible"], rows: new[] { 4, 5, 6, 8, 10, 12 }.ToList().map(pp => { var ll = 100 * h / Double(pp); string adm = default; if (Double(pp) <= pMax) { adm = "Oui"; } else if (Double(pp) <= p8) { adm = "Oui si ≤ 2 m"; } else if (Double(pp) <= p10) { adm = "Oui si ≤ 0,50 m"; } else { adm = "Non"; } return new[] { Fmt.pct(Double(pp), 0), Fmt.u(ll, "m", 2), adm }.ToList(); }))];
            r.notes = [$"Règle appliquée : {(regle)}.", existant ? "Référentiel « existant » : ces valeurs ne s'appliquent qu'aux ERP situés dans un cadre bâti existant (arrêté du 8 décembre 2014)." : "Référentiel « neuf » : pente nominale 5 %, les tolérances sont des exceptions à justifier, pas une règle de conception.", "Prévoir un palier de repos horizontal de 1,20 × 1,40 m en haut et en bas, un garde-corps préhensible si rupture de niveau > 0,40 m, un dévers ≤ 2 % et un revêtement non glissant.", "Si la rampe dépasse 10 % de pente ou 0,50 m de longueur hors tolérance, un ascenseur ou élévateur (ou une dérogation) devient nécessaire.", ];
            return r;
        }
    }
    public sealed class EffectifERP : Calculator {
        public override string id => "esc.effectif-erp";
        public override string title => "Effectif ERP et dégagements";
        public override Category category => Cat.escaliers;
        public override string summary => "Effectif théorique d'un local ERP selon son type, puis nombre de dégagements et d'unités de passage exigés par l'article CO 38.";
        public override List<string> references => ["Arrêté du 25 juin 1980 modifié, art. CO 36 (largeur d'une unité de passage : 1 UP = 0,90 m, 2 UP = 1,40 m, au-delà n × 0,60 m)", "Art. CO 38 (nombre et largeur des dégagements)", "Art. L 2, M 2, N 2, O 2, R 2, W 2 (effectif du public par type d'établissement)", "Art. PE 11 pour les établissements de 5e catégorie", ];
        public override List<string> limits => ["Ratios d'effectif donnés pour quelques types courants (L, M, N, O, R, W) : se reporter au règlement pour les autres cas", "CO 38 s'applique aux ERP de 1re à 4e catégorie ; la 5e catégorie relève de l'article PE 11", "Les dégagements accessoires, de secours et les escaliers encloisonnés ne sont pas dimensionnés ici", "Le personnel n'est compté dans l'effectif que selon les règles propres à chaque type", ];
        public static readonly List<(string, string, double)> ratios = [("L_sieges", "L — salle à sièges (1 personne par siège)", 0), ("L_debout", "L — salle de réunion sans sièges (1,5 pers./m²)", 1.5), ("L_polyvalente", "L — salle polyvalente (1 pers./m²)", 1.0), ("M_rdc", "M — magasin, rez-de-chaussée (2 pers./m² de vente)", 2.0), ("M_etage1", "M — magasin, 1er étage (1 pers./m²)", 1.0), ("M_ss_et2", "M — magasin, sous-sol ou 2e étage (1 pers./2 m²)", 0.5), ("M_et3", "M — magasin, 3e étage et au-dessus (1 pers./5 m²)", 0.2), ("N_assis", "N — restaurant, places assises (1 pers./m²)", 1.0), ("N_debout", "N — débit de boissons debout (2 pers./m²)", 2.0), ("O_chambres", "O — hôtel (2 personnes par chambre)", 0), ("R_classe", "R — salle de classe (1 pers./m²)", 1.0), ("R_atelier", "R — atelier d'enseignement (1 pers./2 m²)", 0.5), ("W_bureaux", "W — bureaux (1 pers./10 m²)", 0.1), ];
        public override List<Field> fields => [Field.choice("type", "Type d'exploitation", ratios.map(a0 => new Choice(a0.Item1, a0.Item2)), "M_rdc", group: "Effectif"), Field.number("surface", "Surface prise en compte", unit: "m²", 200, min: 0, max: 100000, step: 10, group: "Effectif", help: "Surface accessible au public (surface de vente en type M)"), Field.number("unites", "Sièges / chambres / effectif déclaré", unit: "", 0, min: 0, max: 20000, step: 1, group: "Effectif", help: "Utilisé pour les types à effectif déclaré (sièges, chambres)"), Field.number("personnel", "Personnel à ajouter", unit: "", 0, min: 0, max: 5000, step: 1, group: "Effectif"), Field.number("etages", "Effectif des niveaux desservis en plus", unit: "", 0, min: 0, max: 20000, step: 10, group: "Dégagements", help: "CO 38 § 2 : un escalier reçoit l'effectif de son niveau et de tous ceux situés au-dessus (ou au-dessous en sous-sol)"), Field.number("largeurProjet", "Largeur de chaque dégagement prévu", unit: "m", 1.80, min: 0, max: 20, step: 0.1, group: "Dégagements"), Field.number("nbProjet", "Nombre de dégagements prévus", unit: "", 2, min: 0, max: 50, step: 1, group: "Dégagements"), ];
        public double largeurUP(double up) {
            if (up <= 1) {
                return 0.90;
            }
            if (up <= 2) {
                return 1.40;
            }
            return up * 0.60;
        }
        public override CalcResult compute(Inputs i) {
            var typeId = i.str("type");
            if (!((ratios.firstV(a0 => a0.Item1 == typeId) ?? ratios.firstV()) is {} t)) {
                return CalcResult.failure("Type d'exploitation inconnu.");
            }
            var S = max(0, i.num("surface"));
            var unites = max(0, i.num("unites"));
            var declare = t.Item3 == 0;
            var effectifLocal = declare ? unites : (S * t.Item3).rounded(FloatingPointRoundingRule.up);
            if (declare && unites > 0 && typeId == "O_chambres") {
                effectifLocal = (unites * 2).rounded(FloatingPointRoundingRule.up);
            }
            effectifLocal += max(0, i.num("personnel"));
            var effectif = effectifLocal + max(0, i.num("etages"));
            if (!(effectif > 0)) {
                return CalcResult.failure("Renseigner une surface ou un nombre de sièges/chambres pour obtenir un effectif.");
            }
            double nbDeg = default;
            double upTotal = default;
            string regle = default;
            if (effectif <= 19) {
                nbDeg = 1;
                upTotal = 1;
                regle = "Effectif de 1 à 19 personnes : 1 dégagement de 1 UP.";
            } else if (effectif <= 50) {
                nbDeg = 2;
                upTotal = 1;
                regle = "Effectif de 20 à 50 personnes : 1 dégagement de 1 UP + 1 dégagement accessoire (ou 2 dégagements dont l'un peut être accessoire).";
            } else if (effectif <= 100) {
                nbDeg = 2;
                upTotal = 2;
                regle = "Effectif de 51 à 100 personnes : 2 dégagements de 1 UP, ou 1 dégagement de 2 UP + 1 dégagement accessoire.";
            } else {
                upTotal = (effectif / 100).rounded(FloatingPointRoundingRule.up) + (effectif < 501 ? 1 : 0);
                nbDeg = 2 + (effectif > 500 ? ((effectif - 500) / 500).rounded(FloatingPointRoundingRule.up) : 0);
                regle = "Effectif > 100 personnes : 2 dégagements jusqu'à 500 personnes, puis 1 de plus par 500 ou fraction de 500 ; total des UP = effectif/100 arrondi au supérieur" + (effectif < 501 ? ", majoré de 1 UP car l'effectif est inférieur à 501." : ".");
            }
            var largeurTotale = largeurUP(upTotal);
            string categorie = default;
            if (effectif > 1500) {
                categorie = "1re catégorie";
            } else if (effectif > 700) {
                categorie = "2e catégorie";
            } else if (effectif > 300) {
                categorie = "3e catégorie";
            } else {
                categorie = "4e ou 5e catégorie (selon le seuil d'assujettissement du type)";
            }
            var nbProjet = i.num("nbProjet");
            var lProjet = i.num("largeurProjet");
            var upProjet = lProjet >= 1.40 ? (lProjet / 0.60).rounded(FloatingPointRoundingRule.down) : (lProjet >= 0.90 ? 1 : 0);
            var upProjetTotal = nbProjet * upProjet;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Effectif à prendre en compte", value: Fmt.n(effectif, 0), unit: "pers.", highlight: true), new KeyResult(label: "Nombre de dégagements", value: Fmt.n(nbDeg, 0), unit: ""), new KeyResult(label: "Unités de passage totales", value: Fmt.n(upTotal, 0), unit: "UP"), new KeyResult(label: "Largeur cumulée de dégagement", value: Fmt.n(largeurTotale, 2), unit: "m"), new KeyResult(label: "Effectif du local seul", value: Fmt.n(effectifLocal, 0), unit: "pers."), new KeyResult(label: "Catégorie d'établissement", value: categorie, unit: ""), ];
            r.checks = [checkGE("Nombre de dégagements prévus", nbProjet, nbDeg, unit: "", decimals: 0), checkGE("Unités de passage prévues", upProjetTotal, upTotal, unit: "UP", decimals: 0), new Check(label: "Largeur d'un dégagement prévu", computed: Fmt.u(lProjet, "m", 2), limit: "≥ 0,90 m (1 UP) ; 1,40 m pour 2 UP", status: lProjet >= 0.90 ? Status.ok : Status.fail), ];
            r.steps = [new Step(label: $"Effectif du public ({(t.Item2)})", formula: declare ? "N = nombre déclaré (sièges, lits…)" : "N = surface × ratio", substituted: declare ? $"N = {(Fmt.n(unites, 0))}{(typeId == "O_chambres" ? " chambres × 2" : "")}" : $"N = {(Fmt.n(S, 0))} × {(Fmt.n(t.Item3, 2))}", result: $"N = {(Fmt.n(effectifLocal, 0))} personnes (personnel inclus)"), new Step(label: "Effectif cumulé (CO 38 § 2)", formula: "N_total = N_niveau + effectif des niveaux desservis", substituted: $"N_total = {(Fmt.n(effectifLocal, 0))} + {(Fmt.n(i.num("etages"), 0))}", result: $"N_total = {(Fmt.n(effectif, 0))} personnes"), new Step(label: "Dégagements exigés (CO 38 § 1)", formula: regle, substituted: $"N = {(Fmt.n(effectif, 0))}", result: $"{(Fmt.n(nbDeg, 0))} dégagement(s), {(Fmt.n(upTotal, 0))} UP"), new Step(label: "Largeur (CO 36)", formula: "1 UP = 0,90 m ; 2 UP = 1,40 m ; n UP = n × 0,60 m", substituted: $"{(Fmt.n(upTotal, 0))} UP", result: $"largeur cumulée = {(Fmt.n(largeurTotale, 2))} m"), ];
            r.tables = [new ResultTable(title: "Barème CO 38", headers: ["Effectif", "Dégagements", "Unités de passage"], rows: [["1 à 19", "1", "1 UP (0,90 m)"], ["20 à 50", "1 + 1 accessoire (ou 2)", "1 UP"], ["51 à 100", "2", "2 UP (1,40 m)"], ["101 à 200", "2", "3 UP (1,80 m)"], ["201 à 300", "2", "4 UP (2,40 m)"], ["301 à 400", "2", "5 UP (3,00 m)"], ["401 à 500", "2", "6 UP (3,60 m)"], ["501 à 1000", "3", "6 à 10 UP"], ]), new ResultTable(title: "Largeurs d'unités de passage (CO 36)", headers: ["UP", "Largeur"], rows: [["1 UP", "0,90 m"], ["2 UP", "1,40 m"], ["3 UP", "1,80 m"], ["4 UP", "2,40 m"], ["5 UP", "3,00 m"]]), ];
            r.notes = [regle, "Deux dégagements doivent être judicieusement répartis (distance entre portes la plus grande possible) et ne pas conduire dans un cul-de-sac.", "Un dégagement accessoire peut être un escalier, une échelle fixe, un balcon filant ou une fenêtre ; il ne compte pas dans le total des UP.", "Pour un établissement de 5e catégorie, appliquer l'article PE 11 (règles allégées) et non CO 38.", ];
            return r;
        }
    }
}
