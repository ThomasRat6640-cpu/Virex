// Porté depuis Sources/CalculLibre/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace CalculLibre.Core;

public static partial class FroidModules
{
    public static List<Calculator> all => [new FroidChambreRapide(), new FroidChambreDetail()];
    public static class AirF {
        public static readonly double p = 100000.0;
        public static double psat(double t) {
            if (t >= - 0.1) {
                return 611 * exp(0.07257 * t - 0.0002937 * t * t + 9.81e-7 * pow(t, 3) - 1.901e-9 * pow(t, 4));
            }
            if (t > - 10.1) {
                return 614.97 * exp(0.086 * t);
            }
            return 261.42 * exp(0.0927 * (t + 10));
        }
    }
    public sealed class EtatF {
        public double t;
        public double hr;
        public double w;
        public double h;
        public double rho;
        public EtatF(double t, double hr, bool tableur = false) {
            this.t = t;
            this.hr = hr;
            var pv = min(max(hr, 0), 100) / 100 * AirF.psat(t);
            w = 0.622 * pv / (AirF.p - pv);
            h = (1.006 * t + w * (2501 + 1.83 * t)) * (tableur ? 860 * 4.18 / 3600 : 1);
            rho = w <= 0 ? 1.293 * 273 / (273 + t) : (AirF.p / 287 - 132 * w / (0.622 + w)) / (273 + t);
        }
    }
    public static double apportPorte(EtatF ext, EtatF @int, double largeur, double hauteur, double secondesParHeure, double c, bool tableur) {
        var dRho = 1 - ext.rho / @int.rho;
        if (!((dRho > 0) && (ext.h > @int.h) && (largeur > 0) && (hauteur > 0) && (secondesParHeure > 0))) {
            return 0;
        }
        var @base = (8 + 0.067 * (ext.t - @int.t)) * secondesParHeure / 60 * @int.rho * largeur * hauteur;
        if (tableur) {
            return @base * (hauteur * dRho * c).squareRoot() / 3600 * (ext.h - @int.h) * 1000;
        }
        return @base * (hauteur * dRho).squareRoot() * (ext.h - @int.h) * c;
    }
    public static readonly List<(string id, string nom, double c)> dispositifsPorte = [("aucun", "Aucun dispositif", 1), ("souple", "Rideau souple à lanières (peu efficace)", 0.5), ("air", "Rideau d'air (très efficace)", 0.25), ];
    public sealed class FroidChambreRapide : Calculator {
        public override string id => "froid.chambre-rapide";
        public override string title => "Chambre froide — estimation rapide";
        public override Category category => Cat.froid;
        public override string summary => "Puissance frigorifique estimée d'après le volume de la chambre, avec l'apport par ouverture de porte.";
        public override List<string> references => ["Méthode de pré-dimensionnement par ratio au volume : P = a × V^b (tableur de cours « Détermination de la puissance frigorifique », feuille « Calcul rapide »)", "Apport par ouverture de porte : formule du Formulaire du froid (P. Rapin, P. Jacquard)"];
        public override List<string> limits => ["Estimation d'avant-projet : elle ne tient pas compte de l'isolation réelle, des denrées ni de l'occupation", "Pour un chiffrage, utiliser le bilan détaillé par parois", "Apport de porte calculé en W avec le temps d'ouverture en min/h ; le tableur de cours divise ce terme par 3,6"];
        public static readonly List<(string id, string nom, double a, double b)> types = [("pos", "Chambre froide positive", 300, 0.66), ("neg", "Chambre froide négative", 185, 0.73), ("loc", "Local réfrigéré", 350, 0.70), ];
        public override List<Field> fields => [Field.choice("type", "Type d'installation", types.map(a0 => new Choice(a0.id, a0.nom)), "pos", group: "Installation"), Field.number("L", "Longueur", unit: "m", 10, min: 0.5, step: 0.5, group: "Dimensions de la pièce"), Field.number("l", "Largeur", unit: "m", 5, min: 0.5, step: 0.5, group: "Dimensions de la pièce"), Field.number("H", "Hauteur", unit: "m", 4, min: 0.5, step: 0.1, group: "Dimensions de la pièce"), Field.number("ti", "Température intérieure", unit: "°C", 4, min: - 40, max: 20, step: 1, group: "Intérieur de la pièce"), Field.number("hri", "Hygrométrie intérieure", unit: "%", 20, min: 1, max: 100, step: 5, group: "Intérieur de la pièce"), Field.number("te", "Température extérieure", unit: "°C", 16, min: - 20, max: 50, step: 1, group: "Extérieur de la pièce"), Field.number("hre", "Hygrométrie extérieure", unit: "%", 50, min: 1, max: 100, step: 5, group: "Extérieur de la pièce"), Field.number("dh", "Hauteur de la porte", unit: "m", 3, min: 0.5, step: 0.1, group: "Porte"), Field.number("dl", "Largeur de la porte", unit: "m", 1.5, min: 0.3, step: 0.1, group: "Porte"), Field.number("dt", "Temps d'ouverture de la porte", unit: "s/h", 5, min: 0, max: 3600, step: 5, group: "Porte", help: "Durée cumulée d'ouverture pendant une heure"), ];
        public override CalcResult compute(Inputs i) {
            var L = i.num("L");
            var l = i.num("l");
            var H = i.num("H");
            var ti = i.num("ti");
            var te = i.num("te");
            if (!((L > 0) && (l > 0) && (H > 0))) {
                return CalcResult.failure("Les dimensions de la pièce doivent être positives.");
            }
            if (!(te >= ti)) {
                return CalcResult.failure("La température extérieure doit être supérieure à la température intérieure.");
            }
            var V = L * l * H;
            var ty = types.firstV(a0 => a0.id == i.str("type")) ?? types [0];
            var ext = new EtatF(te, i.num("hre"));
            var @int = new EtatF(ti, i.num("hri"));
            var pVol = ty.a * pow(V, ty.b);
            var pPorte = apportPorte(ext: ext, @int: @int, largeur: i.num("dl"), hauteur: i.num("dh"), secondesParHeure: i.num("dt"), c: 1, tableur: false);
            var P = (pVol + pPorte) / 1000;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Puissance frigorifique", value: Fmt.n(P, 2), unit: "kW", highlight: true), new KeyResult(label: "Dont ouverture de porte", value: Fmt.n(pPorte, 0), unit: "W"), new KeyResult(label: "Volume de la pièce", value: Fmt.n(V, 1), unit: "m³"), new KeyResult(label: "Ratio", value: Fmt.n(P * 1000 / V, 0), unit: "W/m³"), ];
            r.steps = [new Step(label: $"Puissance selon le volume ({(ty.nom.lowercased())})", formula: $"P = {(Fmt.n(ty.a, 0))} × V^{(Fmt.n(ty.b, 2))}", substituted: $"P = {(Fmt.n(ty.a, 0))} × {(Fmt.n(V, 1))}^{(Fmt.n(ty.b, 2))}", result: $"P = {(Fmt.n(pVol, 0))} W"), new Step(label: "Air extérieur et intérieur", formula: "W = 0,622 pv / (p − pv) ; h = 1,006 T + W (2501 + 1,83 T)", substituted: $"ext. {(Fmt.n(te, 1))} °C / {(Fmt.n(ext.hr, 0))} % ; int. {(Fmt.n(ti, 1))} °C / {(Fmt.n(@int.hr, 0))} %", result: $"he = {(Fmt.n(ext.h, 1))} kJ/kg, ρe = {(Fmt.n(ext.rho, 3))} kg/m³ ; hi = {(Fmt.n(@int.h, 1))} kJ/kg, ρi = {(Fmt.n(@int.rho, 3))} kg/m³"), new Step(label: "Ouverture de la porte", formula: "Q = [8 + 0,067 ΔT] × τ × ρi × l × h × √(h (1 − ρe/ρi)) × (he − hi)", substituted: $"ΔT = {(Fmt.n(te - ti, 1))} K ; τ = {(Fmt.n(i.num("dt") / 60, 3))} min/h ; porte {(Fmt.n(i.num("dl"), 2))} × {(Fmt.n(i.num("dh"), 2))} m", result: $"Q = {(Fmt.n(pPorte, 0))} W"), new Step(label: "Puissance frigorifique", formula: "P totale = P volume + Q porte", substituted: $"{(Fmt.n(pVol, 0))} + {(Fmt.n(pPorte, 0))}", result: $"P = {(Fmt.n(P, 2))} kW"), ];
            r.tables = [new ResultTable(title: $"Comparaison des types d'installation pour {(Fmt.n(V, 1))} m³", headers: ["Type", "Formule", "Puissance", "Ratio"], rows: types.map(t => { var p = t.a * pow(V, t.b) + pPorte; return new[] { t.nom, $"{(Fmt.n(t.a, 0))} × V^{(Fmt.n(t.b, 2))}", Fmt.u(p / 1000, "kW", 2), Fmt.u(p / V, "W/m³", 0) }.ToList(); }), highlightRow: types.firstIndex(a0 => a0.id == ty.id))];
            var amb = new Fig.Side(name: "Ext.", t: te);
            r.figures = [Fig.coldRoomPlan(L: L, l: l, H: H, ti: ti, hri: @int.hr, sides: [new Fig.Side(name: "Extérieur", t: te), amb, amb, amb], doorW: i.num("dl"), doorH: i.num("dh"))];
            r.notes = ["Ordre de grandeur usuel : 40 à 80 W/m³ en chambre positive, 60 à 120 W/m³ en négative, selon le volume."];
            return r;
        }
    }
    public sealed class MatF {
        public string id;
        public string nom;
        public double lambda;
        public MatF(string id, string nom, double lambda) {
            this.id = id;
            this.nom = nom;
            this.lambda = lambda;
        }
    }
    public static readonly List<MatF> materiauxF = [new MatF(id: "alu", nom: "Aluminium", lambda: 230), new MatF(id: "acier", nom: "Acier", lambda: 50), new MatF(id: "pu", nom: "Mousse de polyuréthane", lambda: 0.029), new MatF(id: "pir", nom: "Mousse PU/PIR récente", lambda: 0.023), new MatF(id: "pse", nom: "Polystyrène expansé", lambda: 0.043), new MatF(id: "xps", nom: "Polystyrène extrudé", lambda: 0.032), new MatF(id: "pvc", nom: "Mousse de PVC", lambda: 0.032), new MatF(id: "beton", nom: "Béton plein", lambda: 1.5), new MatF(id: "dalle", nom: "Dalle béton", lambda: 1.279), new MatF(id: "predalle", nom: "Pré-dalle béton", lambda: 1.279), new MatF(id: "chape", nom: "Chape", lambda: 1.924), new MatF(id: "pavage", nom: "Pavage", lambda: 1.05), new MatF(id: "bitume", nom: "Bitume", lambda: 0.16), new MatF(id: "platre", nom: "Plâtre", lambda: 0.35), new MatF(id: "bois_r", nom: "Bois résineux", lambda: 0.15), new MatF(id: "bois_f", nom: "Bois feuillu", lambda: 0.23), new MatF(id: "granite", nom: "Granite", lambda: 3.5), new MatF(id: "verre", nom: "Verre", lambda: 1.15), ];
    public static readonly List<Choice> choixMateriauxF = [new Choice("none", "— (pas de couche)"), .. materiauxF.map(a0 => new Choice(a0.id, $"{(a0.nom)} (λ {(Fmt.n(a0.lambda, 3))})"))];
    public sealed class ParoiDef {
        public string key;
        public string nom;
        public string groupe;
        public bool sol;
        public string ext;
        public List<(string, double)> couches;
        public ParoiDef(string key, string nom, string groupe, bool sol, string ext, List<(string, double)> couches) {
            this.key = key;
            this.nom = nom;
            this.groupe = groupe;
            this.sol = sol;
            this.ext = ext;
            this.couches = couches;
        }
    }
    public static readonly List<(string, double)> sandwichPSE = [("alu", 0.3), ("pse", 100), ("alu", 0.3)];
    public static readonly List<ParoiDef> paroisF = [new ParoiDef(key: "a", nom: "Mur A", groupe: "Mur A — composition", sol: false, ext: "air", couches: [("alu", 0.3), ("pu", 100), ("alu", 0.3)]), new ParoiDef(key: "b", nom: "Mur B", groupe: "Mur B — composition", sol: false, ext: "air", couches: sandwichPSE), new ParoiDef(key: "c", nom: "Mur C", groupe: "Mur C — composition", sol: false, ext: "air", couches: sandwichPSE), new ParoiDef(key: "d", nom: "Mur D", groupe: "Mur D (porte) — composition", sol: false, ext: "air", couches: sandwichPSE), new ParoiDef(key: "p", nom: "Plafond", groupe: "Plafond — composition", sol: false, ext: "local", couches: sandwichPSE), new ParoiDef(key: "s", nom: "Plancher", groupe: "Plancher — composition", sol: true, ext: "sol", couches: [("chape", 50), ("dalle", 100), ("xps", 100), ("bitume", 15), ("predalle", 150)]), ];
    public sealed class DenreeF {
        public string id;
        public string nom;
        public double tc;
        public double cp1;
        public double lf;
        public double cp2;
        public DenreeF(string id, string nom, double tc, double cp1, double lf, double cp2) {
            this.id = id;
            this.nom = nom;
            this.tc = tc;
            this.cp1 = cp1;
            this.lf = lf;
            this.cp2 = cp2;
        }
    }
    public static readonly List<DenreeF> denreesF = [new DenreeF(id: "agneau", nom: "Agneau", tc: - 1.5, cp1: 3.0, lf: 215, cp2: 1.8), new DenreeF(id: "bananes", nom: "Bananes", tc: - 1, cp1: 3.47, lf: 251, cp2: 1.76), new DenreeF(id: "beurre", nom: "Beurre", tc: 15.5, cp1: 2.3, lf: 197, cp2: 1.42), new DenreeF(id: "boeuf", nom: "Bœuf", tc: - 1.5, cp1: 3.25, lf: 225, cp2: 1.7), new DenreeF(id: "carottes", nom: "Carottes", tc: - 1.4, cp1: 3.77, lf: 276, cp2: 1.93), new DenreeF(id: "chouxfleurs", nom: "Choux-fleurs", tc: - 1.06, cp1: 3.89, lf: 307, cp2: 1.97), new DenreeF(id: "epinards", nom: "Épinards", tc: - 0.75, cp1: 3.94, lf: 307, cp2: 2.01), new DenreeF(id: "lait", nom: "Lait", tc: - 0.56, cp1: 3.85, lf: 293, cp2: 1.93), new DenreeF(id: "oeufs", nom: "Œufs", tc: - 1, cp1: 3.18, lf: 226, cp2: 1.67), new DenreeF(id: "pommes", nom: "Pommes", tc: - 2, cp1: 3.85, lf: 281, cp2: 1.88), new DenreeF(id: "porc", nom: "Porc", tc: - 1.5, cp1: 2.15, lf: 123, cp2: 1.32), new DenreeF(id: "tomates", nom: "Tomates", tc: - 0.56, cp1: 3.98, lf: 311, cp2: 2.01), new DenreeF(id: "veau", nom: "Veau", tc: - 1.5, cp1: 3.08, lf: 222, cp2: 1.68), new DenreeF(id: "volaille", nom: "Volaille", tc: - 2.8, cp1: 3.15, lf: 247, cp2: 1.71), ];
    public sealed class FroidChambreDetail : Calculator {
        public override string id => "froid.chambre-detail";
        public override string title => "Chambre froide — bilan détaillé par parois";
        public override Category category => Cat.froid;
        public override string summary => "Bilan thermique complet d'une chambre froide : six parois multicouches, renouvellement d'air, porte, éclairage, personnel, machines et denrées. Donne l'énergie sur 24 h et la puissance frigorifique à installer.";
        public override List<string> references => ["Tableur de cours « Détermination de la puissance frigorifique d'une chambre froide », feuille « Calcul précis »", "Formulaire du froid (P. Rapin, P. Jacquard) : bilan frigorifique, apport par ouverture de porte", "Transmission par les parois : k = 1 / (1/hi + Σ e/λ + 1/he)", "Règle usuelle d'isolation : flux ≤ 8 W/m² en chambre positive, ≤ 6 W/m² en chambre négative"];
        public override List<string> limits => ["Conductivités et propriétés des denrées reprises du tableur de cours : à confronter aux fiches des fabricants et aux tables ASHRAE pour un dossier réel", "Chaleur de respiration des fruits et légumes, dégivrage et ventilateurs d'évaporateur non détaillés : ils sont couverts par la marge", "Calcul corrigé : trois écarts avec le tableur de cours (denrées, porte, temps de marche), listés dans les remarques", "Air humide à la pression de 1 000 hPa"];
        public override List<string> collapsedGroups => paroisF.dropFirst().map((a0 => a0.groupe));
        public override List<Field> fields { get {
                List<Field> f = [Field.number("L", "Longueur", unit: "m", 10, min: 0.5, step: 0.5, group: "Chambre froide", help: "Côté des murs A et C"), Field.number("l", "Largeur", unit: "m", 5, min: 0.5, step: 0.5, group: "Chambre froide", help: "Côté des murs B et D"), Field.number("H", "Hauteur", unit: "m", 4, min: 0.5, step: 0.1, group: "Chambre froide"), Field.number("ti", "Température de la chambre", unit: "°C", 6, min: - 40, max: 20, step: 1, group: "Chambre froide"), Field.number("hri", "Hygrométrie de la chambre", unit: "%", 80, min: 1, max: 100, step: 5, group: "Chambre froide"), Field.number("ta", "Température côté mur A", unit: "°C", 25, min: - 30, max: 60, step: 1, group: "Ambiances autour de la chambre"), Field.number("tb", "Température côté mur B", unit: "°C", 21, min: - 30, max: 60, step: 1, group: "Ambiances autour de la chambre"), Field.number("tc", "Température côté mur C", unit: "°C", 20, min: - 30, max: 60, step: 1, group: "Ambiances autour de la chambre"), Field.number("td", "Température côté mur D (porte)", unit: "°C", 20, min: - 30, max: 60, step: 1, group: "Ambiances autour de la chambre"), Field.number("hrd", "Hygrométrie côté porte", unit: "%", 70, min: 1, max: 100, step: 5, group: "Ambiances autour de la chambre"), Field.number("tp", "Température au-dessus du plafond", unit: "°C", 16, min: - 30, max: 70, step: 1, group: "Ambiances autour de la chambre"), Field.number("ts", "Température du sol", unit: "°C", 15, min: - 10, max: 30, step: 1, group: "Ambiances autour de la chambre"), ];
                foreach (var p in paroisF) {
                    if (!p.sol) {
                        f.append(Field.choice($"ext_{(p.key)}", "Côté extérieur", [new Choice("air", "Au contact de l'air extérieur (h = 30)"), new Choice("local", "Au contact d'un autre local (h = 8)")], p.ext, group: p.groupe));
                    }
                    f.append(Field.choice($"int_{(p.key)}", "Côté chambre", [new Choice("nat", "Convection naturelle (h = 8)"), new Choice("meca", "Ventilation mécanique (h = 17)")], "nat", group: p.groupe));
                    for (int k = 1; k <= 5; k++) {
                        var d = k <= p.couches.count() ? p.couches [k - 1] : ("none", 0);
                        f.append(Field.choice($"m_{(p.key)}{(k)}", $"Couche {(k)}" + (k == 1 ? " (côté chambre)" : ""), choixMateriauxF, d.Item1, group: p.groupe));
                        f.append(Field.number($"e_{(p.key)}{(k)}", $"Épaisseur couche {(k)}", unit: "mm", d.Item2, min: 0, step: 1, group: p.groupe));
                    }
                }
                f.AddRange([Field.number("tan", "Température de l'air neuf", unit: "°C", 16, min: - 30, max: 50, step: 1, group: "Renouvellement d'air"), Field.number("hran", "Hygrométrie de l'air neuf", unit: "%", 70, min: 1, max: 100, step: 5, group: "Renouvellement d'air"), Field.number("nvol", "Renouvellements par jour (0 = automatique)", unit: "vol/j", 0, min: 0, max: 300, step: 1, group: "Renouvellement d'air", help: "Automatique : n = 70 / √V"), Field.number("dl", "Largeur de la porte", unit: "m", 1.5, min: 0.3, step: 0.1, group: "Porte"), Field.number("dh", "Hauteur de la porte", unit: "m", 3, min: 0.5, step: 0.1, group: "Porte"), Field.number("dt", "Temps d'ouverture", unit: "s/h", 5, min: 0, max: 3600, step: 5, group: "Porte", help: "Durée cumulée d'ouverture pendant une heure"), Field.choice("disp", "Dispositif contre les pertes", dispositifsPorte.map(a0 => new Choice(a0.id, a0.nom)), "aucun", group: "Porte"), Field.number("en", "Éclairage normal", unit: "W/m²", 6, min: 0, step: 0.5, group: "Éclairage"), Field.number("hn", "Durée de l'éclairage normal", unit: "h/j", 10, min: 0, max: 24, step: 1, group: "Éclairage"), Field.number("er", "Éclairage réduit", unit: "W/m²", 0.6, min: 0, step: 0.1, group: "Éclairage"), Field.number("hrd2", "Durée de l'éclairage réduit", unit: "h/j", 14, min: 0, max: 24, step: 1, group: "Éclairage"), Field.number("np", "Nombre de personnes", unit: "", 3, min: 0, step: 1, group: "Personnel et matériel"), Field.number("hp", "Présence du personnel", unit: "h/j", 10, min: 0, max: 24, step: 1, group: "Personnel et matériel"), Field.number("pm", "Puissance dégagée par les machines", unit: "W", 500, min: 0, step: 50, group: "Personnel et matériel", help: "Chariots, moteurs, appareils dans la chambre"), Field.number("hm", "Fonctionnement des machines", unit: "h/j", 10, min: 0, max: 24, step: 1, group: "Personnel et matériel"), ]);
                List<(string, double, double)> defs = [("beurre", 200, 10), ("carottes", 100, 4), ("tomates", 150, 3), ("none", 0, 10), ("none", 0, 10)];
                for (int k = 1; k <= 5; k++) {
                    f.append(Field.choice($"pn{(k)}", $"Produit {(k)}", [new Choice("none", "— (aucun)"), .. denreesF.map(a0 => new Choice(a0.id, a0.nom))], defs [k - 1].Item1, group: "Produits entrants"));
                    f.append(Field.number($"pq{(k)}", $"Quantité produit {(k)}", unit: "kg/j", defs [k - 1].Item2, min: 0, step: 10, group: "Produits entrants"));
                    f.append(Field.number($"pt{(k)}", $"Température d'entrée produit {(k)}", unit: "°C", defs [k - 1].Item3, min: - 40, max: 80, step: 1, group: "Produits entrants"));
                }
                f.AddRange([Field.choice("methode", "Méthode de calcul", [new Choice("physique", "Calcul corrigé (recommandé)"), new Choice("tableur", "Identique au tableur de cours")], "physique", group: "Groupe frigorifique"), Field.number("marche", "Temps de marche du compresseur", unit: "h/j", 18, min: 4, max: 24, step: 1, group: "Groupe frigorifique", help: "Usuel : 16 à 18 h en chambre positive, 18 à 20 h en négative"), Field.number("marge", "Marge (dégivrage, ventilateurs)", unit: "%", 10, min: 0, max: 50, step: 5, group: "Groupe frigorifique"), ]);
                return f;
        } }
        public override bool isVisible(Field field, Inputs i) {
            var id = field.id;
            if (id.hasPrefix("m_") || id.hasPrefix("e_")) {
                var rest = id.dropFirst(2);
                if (!(((rest.firstV()) is {} key) && ((Int(Str(rest.dropFirst()))) is {} k_))) {
                    return true;
                }
                bool choisi(int j) {
                    return i.str($"m_{(key)}{(j)}") != "none";
                }
                var visible = k_ == 1 || (range(1, k_)).allSatisfy(choisi);
                return id.hasPrefix("m_") ? visible : visible && choisi(k_);
            }
            if ((id.hasPrefix("pn") || id.hasPrefix("pq") || id.hasPrefix("pt")) && ((Int(Str(id.dropFirst(2)))) is {} k)) {
                bool choisi(int j) {
                    return i.str($"pn{(j)}") != "none";
                }
                var visible = k == 1 || (range(1, k)).allSatisfy(choisi);
                return id.hasPrefix("pn") ? visible : visible && choisi(k);
            }
            if (id == "marche" || id == "marge") {
                return i.str("methode") != "tableur";
            }
            return true;
        }
        public sealed class Paroi {
            public string nom;
            public double aire;
            public double tExt;
            public double k;
            public List<(string nom, double e, double lambda)> couches;
            public double hint;
            public double? hext;
            public string extNom;
            public double q;
            public Paroi(string nom, double aire, double tExt, double k, List<(string nom, double e, double lambda)> couches, double hint, double? hext, string extNom, double q) {
                this.nom = nom;
                this.aire = aire;
                this.tExt = tExt;
                this.k = k;
                this.couches = couches;
                this.hint = hint;
                this.hext = hext;
                this.extNom = extNom;
                this.q = q;
            }
        }
        public override CalcResult compute(Inputs i) {
            var L = i.num("L");
            var l = i.num("l");
            var H = i.num("H");
            var ti = i.num("ti");
            if (!((L > 0) && (l > 0) && (H > 0))) {
                return CalcResult.failure("Les dimensions de la chambre doivent être positives.");
            }
            var tableur = i.str("methode") == "tableur";
            var V = L * l * H;
            Dictionary<string, double> aires = new() { ["a"] = L * H, ["b"] = l * H, ["c"] = L * H, ["d"] = l * H, ["p"] = L * l, ["s"] = L * l };
            Dictionary<string, double> temps = new() { ["a"] = i.num("ta"), ["b"] = i.num("tb"), ["c"] = i.num("tc"), ["d"] = i.num("td"), ["p"] = i.num("tp"), ["s"] = i.num("ts") };
            List<Paroi> parois = [];
            foreach (var p in paroisF) {
                List<(string nom, double e, double lambda)> couches = [];
                for (int k_ = 1; k_ <= 5; k_++) {
                    var mid = i.str($"m_{(p.key)}{(k_)}");
                    if (!((mid != "none") && ((materiauxF.first(a0 => a0.id == mid)) is {} m))) {
                        break;
                    }
                    var e = i.num($"e_{(p.key)}{(k_)}") / 1000;
                    if (!(e > 0)) {
                        return CalcResult.failure($"{(p.nom)}, couche {(k_)} : l'épaisseur doit être positive.");
                    }
                    couches.append((m.nom, e, m.lambda));
                }
                if (!(!couches.isEmpty())) {
                    return CalcResult.failure($"{(p.nom)} : choisir au moins une couche.");
                }
                var hint = i.str($"int_{(p.key)}") == "meca" ? 17.0 : 8.0;
                var extId = i.str($"ext_{(p.key)}");
                double? hext = p.sol ? null : (extId == "local" ? 8.0 : 30.0);
                var R = 1 / hint + (hext.map(a0 => 1 / a0) ?? 0) + couches.reduce(0.0, (a0, a1) => a0 + a1.e / a1.lambda);
                var k = 1 / R;
                var aire = aires.getV(p.key) ?? 0;
                var tExt = temps.getV(p.key) ?? ti;
                parois.append(new Paroi(nom: p.nom, aire: aire, tExt: tExt, k: k, couches: couches, hint: hint, hext: hext, extNom: p.sol ? "contact avec le sol" : (extId == "local" ? "autre local" : "air extérieur"), q: k * aire * (tExt - ti)));
            }
            var qParois = parois.reduce(0.0, (a0, a1) => a0 + a1.q);
            var @int = new EtatF(ti, i.num("hri"), tableur: tableur);
            var neuf = new EtatF(i.num("tan"), i.num("hran"), tableur: tableur);
            var nUser = i.num("nvol");
            var nVol = nUser > 0 ? nUser : 70 / V.squareRoot();
            var debit = nVol * V;
            var qAir = debit / 86400 * neuf.rho * (neuf.h - @int.h) * 1000;
            if (!tableur) {
                qAir = max(0, qAir);
            }
            var porteExt = new EtatF(i.num("td"), i.num("hrd"), tableur: tableur);
            var disp = dispositifsPorte.firstV(a0 => a0.id == i.str("disp")) ?? dispositifsPorte [0];
            var qPorte = apportPorte(ext: porteExt, @int: @int, largeur: i.num("dl"), hauteur: i.num("dh"), secondesParHeure: i.num("dt"), c: disp.c, tableur: tableur);
            var sol = L * l;
            var pEclN = max(0, i.num("en")) * sol;
            var pEclR = max(0, i.num("er")) * sol;
            var eEcl = (pEclN * i.num("hn") + pEclR * i.num("hrd2")) / 1000;
            var parPers = max(0, 270 - 6 * ti);
            var pPers = max(0, i.num("np")) * parPers;
            var pMach = max(0, i.num("pm"));
            var ePers = (pPers * i.num("hp") + pMach * i.num("hm")) / 1000;
            var qProd = 0.0;
            List<List<string>> rowsProd = [];
            List<Step> stepsProd = [];
            for (int k = 1; k <= 5; k++) {
                var pid = i.str($"pn{(k)}");
                if (!((pid != "none") && ((denreesF.first(a0 => a0.id == pid)) is {} d))) {
                    break;
                }
                var m = max(0, i.num($"pq{(k)}"));
                var tin = i.num($"pt{(k)}");
                var q = 0.0;
                var txt = "";
                if (tableur) {
                    if (tin < d.tc) {
                        q = d.cp2 * (tin - ti);
                        txt = "cp congelé × (Te − Ti)";
                    } else if (tin == d.tc) {
                        q = d.lf + d.cp2 * (d.tc - ti);
                        txt = "L + cp congelé × (Tc − Ti)";
                    } else {
                        q = d.cp1 * (tin - d.tc) + d.lf + d.cp2 * (d.tc - ti);
                        txt = "cp × (Te − Tc) + L + cp congelé × (Tc − Ti)";
                    }
                } else if (tin <= ti) {
                    q = 0;
                    txt = "produit déjà à la température de la chambre : aucun apport";
                } else if (ti >= d.tc) {
                    if (tin <= d.tc) {
                        q = d.cp2 * (tin - ti);
                        txt = "cp congelé × (Te − Ti)";
                    } else {
                        q = d.cp1 * (tin - ti);
                        txt = "cp × (Te − Ti), sans congélation";
                    }
                } else {
                    if (tin > d.tc) {
                        q = d.cp1 * (tin - d.tc) + d.lf + d.cp2 * (d.tc - ti);
                        txt = "cp × (Te − Tc) + L + cp congelé × (Tc − Ti)";
                    } else {
                        q = d.cp2 * (tin - ti);
                        txt = "cp congelé × (Te − Ti)";
                    }
                }
                var pw = m / 86400 * q * 1000;
                qProd += pw;
                rowsProd.append([d.nom, Fmt.u(m, "kg/j", 0), Fmt.u(tin, "°C", 1), Fmt.u(d.tc, "°C", 1), Fmt.u(q, "kJ/kg", 1), Fmt.u(pw, "W", 0)]);
                stepsProd.append(new Step(label: $"Denrée {(k)} : {(d.nom)}", formula: $"q = {(txt)} ; P = m × q / 86 400", substituted: $"m = {(Fmt.n(m, 0))} kg/j ; Te = {(Fmt.n(tin, 1))} °C ; Tc = {(Fmt.n(d.tc, 1))} °C ; q = {(Fmt.n(q, 1))} kJ/kg", result: $"P = {(Fmt.n(pw, 0))} W"));
            }
            List<(string nom, double w, double kwh)> postes = [("Transmission par les parois", qParois, qParois * 24.0 / 1000), ("Renouvellement d'air", qAir, qAir * 24.0 / 1000), ("Ouverture de la porte", qPorte, qPorte * 24.0 / 1000), ("Éclairage", pEclN + pEclR, eEcl), ("Personnel et machines", pPers + pMach, ePers), ("Denrées", qProd, qProd * 24.0 / 1000), ];
            var E = postes.reduce(0.0, (a0, a1) => a0 + a1.kwh);
            var p24 = E / 24;
            var marche = tableur ? 24 : i.num("marche");
            var marge = tableur ? 0 : i.num("marge") / 100;
            if (!(marche > 0)) {
                return CalcResult.failure("Le temps de marche du compresseur doit être positif.");
            }
            var pInst = E / marche * (1 + marge);
            var fluxMax = parois.map(a0 => a0.aire > 0 ? abs(a0.q) / a0.aire : 0).maxV() ?? 0;
            var limFlux = ti >= 0 ? 8.0 : 6.0;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Puissance frigorifique à installer", value: Fmt.n(pInst, 2), unit: "kW", highlight: true), new KeyResult(label: "Charge moyenne sur 24 h", value: Fmt.n(p24, 2), unit: "kW"), new KeyResult(label: "Énergie à évacuer par jour", value: Fmt.n(E, 1), unit: "kWh/j"), new KeyResult(label: "Ratio au volume", value: Fmt.n(pInst * 1000 / V, 0), unit: "W/m³"), new KeyResult(label: "Volume de la chambre", value: Fmt.n(V, 1), unit: "m³"), new KeyResult(label: "Renouvellement d'air", value: Fmt.n(nVol, 1), unit: "vol/j"), ];
            r.checks = [new Check(label: "Flux le plus fort à travers une paroi (isolation)", computed: Fmt.u(fluxMax, "W/m²", 1), limit: "≤ " + Fmt.u(limFlux, "W/m²", 0), status: fluxMax <= limFlux ? Status.ok : Status.warning), ];
            r.tables = [new ResultTable(title: "Bilan sur 24 h", headers: ["Poste", "Puissance", "Énergie", "Part"], rows: [.. postes.map(a0 => new[] { a0.nom, Fmt.u(a0.w, "W", 0), Fmt.u(a0.kwh, "kWh/j", 2), E > 0 ? Fmt.pct(a0.kwh / E * 100, 0) : "—" }.ToList()), ["Total", "—", Fmt.u(E, "kWh/j", 2), "100 %"]], highlightRow: postes.count()), new ResultTable(title: "Transmission par les parois", headers: ["Paroi", "Surface", "k (W/m²·K)", "ΔT", "Flux", "Apport"], rows: [.. parois.map(a0 => new[] { a0.nom, Fmt.u(a0.aire, "m²", 1), Fmt.n(a0.k, 3), Fmt.u(a0.tExt - ti, "K", 1), Fmt.u(a0.aire > 0 ? a0.q / a0.aire : 0, "W/m²", 1), Fmt.u(a0.q, "W", 0) }.ToList()), ["Total", "—", "—", "—", "—", Fmt.u(qParois, "W", 0)]], highlightRow: parois.count()), ];
            if (!rowsProd.isEmpty()) {
                r.tables.append(new ResultTable(title: "Denrées entrantes", headers: ["Produit", "Quantité", "T entrée", "T congél.", "Chaleur", "Apport"], rows: rowsProd));
            }
            var pA = parois [0];
            r.steps = [new Step(label: $"Coefficient de transmission d'une paroi (exemple : {(pA.nom)})", formula: "k = 1 / (1/hi + Σ e/λ + 1/he)", substituted: $"k = 1 / (1/{(Fmt.n(pA.hint, 0))} + " + pA.couches.map(a0 => $"{(Fmt.n(a0.e, 4))}/{(Fmt.n(a0.lambda, 3))}").joined(" + ") + (pA.hext.map(a0 => $" + 1/{(Fmt.n(a0, 0))}") ?? "") + ")", result: $"k = {(Fmt.n(pA.k, 3))} W/(m²·K)"), new Step(label: $"Apport par une paroi (exemple : {(pA.nom)})", formula: "Q = k × S × (Text − Tint)", substituted: $"Q = {(Fmt.n(pA.k, 3))} × {(Fmt.n(pA.aire, 1))} × ({(Fmt.n(pA.tExt, 1))} − {(Fmt.n(ti, 1))})", result: $"Q = {(Fmt.n(pA.q, 0))} W ; total des six parois = {(Fmt.n(qParois, 0))} W"), new Step(label: "Renouvellement d'air", formula: "débit = n × V, n = 70 / √V ; Q = débit / 86 400 × ρ air neuf × (h neuf − h chambre)", substituted: $"n = {(Fmt.n(nVol, 2))} vol/j ; débit = {(Fmt.n(debit, 0))} m³/j ; ρ = {(Fmt.n(neuf.rho, 3))} kg/m³ ; h = {(Fmt.n(neuf.h, 1))} et {(Fmt.n(@int.h, 1))} kJ/kg", result: $"Q = {(Fmt.n(qAir, 0))} W"), new Step(label: $"Ouverture de la porte ({(disp.nom.lowercased())}, C = {(Fmt.n(disp.c, 2))})", formula: tableur ? "Q = [8 + 0,067 ΔT] × τ × ρi × l × h × √(h (1 − ρe/ρi) C) × (he − hi) / 3,6" : "Q = [8 + 0,067 ΔT] × τ × ρi × l × h × √(h (1 − ρe/ρi)) × (he − hi) × C", substituted: $"ΔT = {(Fmt.n(porteExt.t - ti, 1))} K ; τ = {(Fmt.n(i.num("dt") / 60, 3))} min/h ; ρe = {(Fmt.n(porteExt.rho, 3))}, ρi = {(Fmt.n(@int.rho, 3))} kg/m³ ; he − hi = {(Fmt.n(porteExt.h - @int.h, 1))} kJ/kg", result: $"Q = {(Fmt.n(qPorte, 0))} W"), new Step(label: "Éclairage", formula: "E = (p normal × h normal + p réduit × h réduit) × surface au sol", substituted: $"E = ({(Fmt.n(i.num("en"), 1))} × {(Fmt.n(i.num("hn"), 0))} + {(Fmt.n(i.num("er"), 1))} × {(Fmt.n(i.num("hrd2"), 0))}) × {(Fmt.n(sol, 1))} / 1 000", result: $"E = {(Fmt.n(eEcl, 2))} kWh/j"), new Step(label: "Personnel et machines", formula: "P personne = 270 − 6 × Tint ; E = (n × P × h + P machines × h machines) / 1 000", substituted: $"P personne = {(Fmt.n(parPers, 0))} W ; E = ({(Fmt.n(pPers, 0))} × {(Fmt.n(i.num("hp"), 0))} + {(Fmt.n(pMach, 0))} × {(Fmt.n(i.num("hm"), 0))}) / 1 000", result: $"E = {(Fmt.n(ePers, 2))} kWh/j"), .. stepsProd, new Step(label: "Puissance frigorifique à installer", formula: "P = E 24 h / temps de marche × (1 + marge)", substituted: $"P = {(Fmt.n(E, 2))} / {(Fmt.n(marche, 0))} × {(Fmt.n(1 + marge, 2))}", result: $"P = {(Fmt.n(pInst, 2))} kW")];
            Fig.Side side(int k) {
                return new Fig.Side(name: parois [k].nom, t: parois [k].tExt, q: parois [k].q);
            }
            r.figures = [Fig.coldRoomPlan(L: L, l: l, H: H, ti: ti, hri: @int.hr, sides: [side(0), side(1), side(2), side(3)], plafond: side(4), sol: side(5), doorW: i.num("dl"), doorH: i.num("dh")), Fig.bars(title: "Répartition de l'énergie sur 24 h", items: postes.map(a0 => (a0.nom, a0.kwh)), unit: "kWh", decimals: 1), Fig.wallCompositions(parois.map(p => new Fig.Wall(name: p.nom, layers: p.couches.map(a0 => (a0.nom, a0.e)), u: p.k, note: $"Extérieur : {(p.extNom)}"))), ];
            r.charts = [new PsychroChart(title: "Diagramme de l'air humide — airs en présence", points: [new PsychroPoint("Chambre", t: ti, w: @int.w * 1000), new PsychroPoint("Air neuf", t: neuf.t, w: neuf.w * 1000), new PsychroPoint("Côté porte", t: porteExt.t, w: porteExt.w * 1000)], segments: [new PsychroSegment(1, 0, label: "air neuf"), new PsychroSegment(2, 0, dashed: true)], pressure: AirF.p)];
            if (tableur) {
                r.notes = ["Mode « identique au tableur » : il sert à comparer avec le fichier de cours. Le compresseur est supposé tourner 24 h sur 24, sans marge.", "Dans ce mode, toute denrée est comptée comme congelée, même en chambre positive, et l'apport de la porte est divisé par 3,6."];
            } else {
                r.notes = ["Écart 1 avec le tableur de cours : la chaleur de congélation des denrées n'est comptée que si la chambre est plus froide que leur point de congélation. Une denrée qui entre plus froide que la chambre n'apporte rien.", "Écart 2 : l'apport par la porte suit la formule publiée (résultat en W, coefficient du dispositif hors de la racine). Le tableur le divise par 3,6.", "Écart 3 : la puissance à installer tient compte du temps de marche du compresseur et d'une marge. Le tableur divise l'énergie par 24 h.", "Flux visé à travers les parois : 8 W/m² au plus en chambre positive, 6 W/m² en négative. Au-delà, augmenter l'épaisseur d'isolant."];
            }
            return r;
        }
    }
}
