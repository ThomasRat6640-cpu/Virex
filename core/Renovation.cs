// Porté depuis Sources/CalculLibre/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace CalculLibre.Core;

public static partial class RenovationModules
{
    public static List<Calculator> all => [new RenoBeton(), new RenoRagreage(), new RenoOpusRomain(), new RenoFauxPlafondDalles(), new RenoPlafondPlaco(), new RenoPlafondAutoportant(), new RenoPeinture()];
    public static double renoCeil(double v) {
        return ceil(v - 1e-9);
    }
    public sealed class RenoBeton : Calculator {
        public override string id => "reno.beton-dosage";
        public override string title => "Dosage et quantité de béton";
        public override Category category => Cat.renovation;
        public override string summary => "Volume de béton d'un ouvrage et quantités de ciment, sable, gravier et eau selon le dosage, avec le nombre de sacs.";
        public override List<string> references => ["NF EN 206/CN (béton : spécification, performances), dosage minimal en liant selon la classe d'exposition (tableau NA.F.1)", "NF DTU 21 (exécution des ouvrages en béton)", "Dosages de chantier usuels (méthode « 1 sac / 2 seaux de sable / 3 seaux de gravier » pour 350 kg/m³)"];
        public override List<string> limits => ["Dosages volumiques de chantier, à titre indicatif : un béton de structure doit être un BPE ou faire l'objet d'une étude de formulation", "Granulats secs ; l'eau d'apport doit être diminuée si le sable est humide", "Masses volumiques apparentes : sable 1 600 kg/m³, gravier 1 500 kg/m³"];
        public static readonly Dictionary<string, (double ciment, double sable, double gravier, double eau, string usage)> dosages = new() { ["250"] = (250, 450, 850, 150, "béton de propreté, calage, fondation non armée"), ["300"] = (300, 420, 830, 160, "dallage léger, fondation faiblement armée"), ["350"] = (350, 400, 800, 175, "béton armé courant (poteaux, poutres, dalles)") };
        public override List<Field> fields => [Field.choice("forme", "Forme de l'ouvrage", [new Choice("dalle", "Dalle / radier (L × l × e)"), new Choice("semelle", "Semelle filante (L × b × h)"), new Choice("poteau", "Poteau rectangulaire (a × b × h × n)"), new Choice("volume", "Volume saisi")], "dalle", group: "Ouvrage"), Field.number("a", "Longueur", unit: "m", 4, min: 0, step: 0.1, group: "Ouvrage"), Field.number("b", "Largeur", unit: "m", 3, min: 0, step: 0.05, group: "Ouvrage"), Field.number("c", "Épaisseur / hauteur", unit: "m", 0.12, min: 0, step: 0.01, group: "Ouvrage"), Field.number("n", "Nombre d'éléments identiques", unit: "", 1, min: 1, step: 1, group: "Ouvrage"), Field.number("v", "Volume saisi", unit: "m³", 1, min: 0, step: 0.1, group: "Ouvrage"), Field.choice("dosage", "Dosage en ciment", [new Choice("250", "250 kg/m³"), new Choice("300", "300 kg/m³"), new Choice("350", "350 kg/m³")], "350", group: "Béton"), Field.number("pertes", "Majoration pour pertes", unit: "%", 5, min: 0, max: 30, step: 1, group: "Béton"), Field.number("sac", "Poids d'un sac de ciment", unit: "kg", 35, min: 1, step: 1, group: "Béton"), ];
        public override CalcResult compute(Inputs i) {
            var a = i.num("a");
            var b = i.num("b");
            var c = i.num("c");
            var n = max(1, i.num("n").rounded());
            double V0 = default;
            string form = default;
            switch (i.str("forme")) {
              case "volume":
                V0 = i.num("v");
                form = "V saisi";
                break;
              case "poteau":
                V0 = a * b * c * n;
                form = $"V = a × b × h × n = {(Fmt.n(a))} × {(Fmt.n(b))} × {(Fmt.n(c))} × {(Fmt.n(n, 0))}";
                break;
              default:
                V0 = a * b * c * n;
                form = $"V = L × l × e × n = {(Fmt.n(a))} × {(Fmt.n(b))} × {(Fmt.n(c))} × {(Fmt.n(n, 0))}";
                break;
            }
            if (!(V0 > 0)) {
                return CalcResult.failure("Le volume doit être positif : vérifier les dimensions.");
            }
            var sac = i.num("sac");
            if (!(sac > 0)) {
                return CalcResult.failure("Le poids du sac doit être positif.");
            }
            var pertes = max(0, i.num("pertes")) / 100;
            var V = V0 * (1 + pertes);
            if (!((dosages.getV(i.str("dosage"))) is {} d)) {
                return CalcResult.failure("Dosage inconnu.");
            }
            var ciment = d.ciment * V;
            var sacs = renoCeil(ciment / sac);
            var sableL = d.sable * V;
            var gravierL = d.gravier * V;
            var eauL = d.eau * V;
            var sableKg = sableL * 1.6;
            var gravierKg = gravierL * 1.5;
            var ec = d.eau / d.ciment;
            var seau = 10.0;
            var parSac = (sable: d.sable * sac / d.ciment / seau, gravier: d.gravier * sac / d.ciment / seau, eau: d.eau * sac / d.ciment);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Volume de béton à commander (pertes incluses)", value: Fmt.n(V, 3), unit: "m³", highlight: true), new KeyResult(label: "Ciment", value: Fmt.n(ciment, 0), unit: "kg"), new KeyResult(label: $"Sacs de ciment de {(Fmt.n(sac, 0))} kg", value: Fmt.n(sacs, 0), unit: "sacs"), new KeyResult(label: "Sable 0/4", value: $"{(Fmt.n(sableL, 0))} L ({(Fmt.n(sableKg / 1000, 2))} t)", unit: ""), new KeyResult(label: "Gravier 4/20", value: $"{(Fmt.n(gravierL, 0))} L ({(Fmt.n(gravierKg / 1000, 2))} t)", unit: ""), new KeyResult(label: "Eau", value: Fmt.n(eauL, 0), unit: "L"), new KeyResult(label: "Rapport E/C", value: Fmt.n(ec, 2), unit: ""), ];
            r.checks = [checkLE("Rapport eau/ciment (béton armé courant, XC1 à XC4 : E/C ≤ 0,60 à 0,65)", ec, 0.60, decimals: 2)];
            if (i.str("dosage") == "250") {
                r.checks.append(new Check(label: "Dosage 250 kg/m³ : insuffisant pour du béton armé (NF EN 206/CN, ciment ≥ 260 kg/m³ en XC1)", computed: "250 kg/m³", limit: "≥ 260 kg/m³ si armé", status: Status.warning));
            }
            r.steps = [new Step(label: "Volume géométrique", formula: form, substituted: "", result: $"V0 = {(Fmt.n(V0, 3))} m³"), new Step(label: "Volume avec pertes", formula: "V = V0 × (1 + pertes)", substituted: $"V = {(Fmt.n(V0, 3))} × {(Fmt.n(1 + pertes, 2))}", result: $"V = {(Fmt.n(V, 3))} m³"), new Step(label: "Ciment", formula: "C = dosage × V ; sacs = ⌈C / poids sac⌉", substituted: $"C = {(Fmt.n(d.ciment, 0))} × {(Fmt.n(V, 3))} ; ⌈{(Fmt.n(ciment, 1))} / {(Fmt.n(sac, 0))}⌉", result: $"C = {(Fmt.n(ciment, 0))} kg → {(Fmt.n(sacs, 0))} sacs"), new Step(label: "Granulats et eau (formule pour 1 m³)", formula: $"sable {(Fmt.n(d.sable, 0))} L ; gravier {(Fmt.n(d.gravier, 0))} L ; eau {(Fmt.n(d.eau, 0))} L par m³", substituted: $"× {(Fmt.n(V, 3))} m³", result: $"sable {(Fmt.n(sableL, 0))} L ; gravier {(Fmt.n(gravierL, 0))} L ; eau {(Fmt.n(eauL, 0))} L"), ];
            r.notes = [$"Usage du dosage choisi : {(d.usage)}.", $"Gâchée pour un sac de {(Fmt.n(sac, 0))} kg : {(Fmt.n(parSac.sable, 1))} seaux de sable, {(Fmt.n(parSac.gravier, 1))} seaux de gravier (seaux de 10 L), {(Fmt.n(parSac.eau, 0))} L d'eau.", "Au-delà de 1 m³ environ, le béton prêt à l'emploi (BPE) est généralement plus économique et de qualité garantie."];
            r.tables = [new ResultTable(title: "Formules de chantier pour 1 m³", headers: ["Dosage", "Ciment (kg)", "Sable (L)", "Gravier (L)", "Eau (L)"], rows: new[] { "250", "300", "350" }.ToList().compactMap(k => dosages.getV(k).map(a0 => new[] { k + " kg/m³", Fmt.n(a0.ciment, 0), Fmt.n(a0.sable, 0), Fmt.n(a0.gravier, 0), Fmt.n(a0.eau, 0) }.ToList())), highlightRow: new[] { "250", "300", "350" }.ToList().firstIndex(i.str("dosage")))];
            return r;
        }
    }
    public sealed class RenoRagreage : Calculator {
        public override string id => "reno.ragreage";
        public override string title => "Quantité de ragréage";
        public override Category category => Cat.renovation;
        public override string summary => "Masse d'enduit de lissage ou de ragréage autolissant et nombre de sacs pour une surface et une épaisseur données.";
        public override List<string> references => ["NF DTU 26.2 (chapes et dalles à base de liants hydrauliques) et NF DTU 52.10 (sous-couches)", "Cahier du CSTB 3634 (enduits de sol : classement P2/P3/P4S, épaisseurs d'emploi)", "Fiches techniques fabricants : consommation 1,5 à 1,8 kg/m²/mm"];
        public override List<string> limits => ["Consommation théorique sur support plan ; ajouter une marge pour les défauts de planéité", "Épaisseur limitée par le produit (souvent 1 à 10 mm en une passe, jusqu'à 30 mm pour les ragréages fibrés)"];
        public override List<Field> fields => [Field.number("s", "Surface", unit: "m²", 20, min: 0, step: 0.5, group: "Support"), Field.number("e", "Épaisseur moyenne", unit: "mm", 5, min: 0.5, step: 0.5, group: "Support"), Field.number("dens", "Consommation du produit", unit: "kg/m²/mm", 1.7, min: 1, max: 2.2, step: 0.05, group: "Produit", help: "1,5 à 1,8 kg/m²/mm selon fiche technique"), Field.number("sac", "Poids d'un sac", unit: "kg", 25, min: 1, step: 1, group: "Produit"), Field.number("epmax", "Épaisseur maximale du produit en une passe", unit: "mm", 10, min: 1, step: 1, group: "Produit"), Field.number("marge", "Marge", unit: "%", 10, min: 0, max: 50, step: 1, group: "Produit"), Field.number("eau", "Eau de gâchage par sac", unit: "L", 5.5, min: 0, step: 0.25, group: "Produit"), ];
        public override CalcResult compute(Inputs i) {
            var S = i.num("s");
            var e = i.num("e");
            var k = i.num("dens");
            var sac = i.num("sac");
            if (!((S > 0) && (e > 0) && (k > 0) && (sac > 0))) {
                return CalcResult.failure("Surface, épaisseur, consommation et poids du sac doivent être positifs.");
            }
            var marge = max(0, i.num("marge")) / 100;
            var M0 = S * e * k;
            var M = M0 * (1 + marge);
            var sacs = renoCeil(M / sac);
            var passes = renoCeil(e / max(0.1, i.num("epmax")));
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: $"Nombre de sacs de {(Fmt.n(sac, 0))} kg", value: Fmt.n(sacs, 0), unit: "sacs", highlight: true), new KeyResult(label: "Masse de produit (marge incluse)", value: Fmt.n(M, 1), unit: "kg"), new KeyResult(label: "Masse théorique", value: Fmt.n(M0, 1), unit: "kg"), new KeyResult(label: "Eau de gâchage", value: Fmt.n(sacs * i.num("eau"), 1), unit: "L"), new KeyResult(label: "Nombre de passes", value: Fmt.n(passes, 0), unit: ""), ];
            r.checks = [checkLE("Épaisseur par rapport au maximum du produit en une passe", e, i.num("epmax"), unit: "mm", decimals: 1)];
            r.steps = [new Step(label: "Masse théorique", formula: "M0 = S × e × k", substituted: $"M0 = {(Fmt.n(S))} × {(Fmt.n(e))} × {(Fmt.n(k))}", result: $"M0 = {(Fmt.n(M0, 1))} kg"), new Step(label: "Avec marge et conditionnement", formula: "N = ⌈M0 × (1 + marge) / sac⌉", substituted: $"N = ⌈{(Fmt.n(M0, 1))} × {(Fmt.n(1 + marge, 2))} / {(Fmt.n(sac, 0))}⌉", result: $"N = {(Fmt.n(sacs, 0))} sacs"), ];
            r.notes = ["Primaire d'accrochage obligatoire avant ragréage (consommation 0,1 à 0,2 L/m² selon support).", "Délai de recouvrement usuel : 24 h par tranche de 3 mm (voir fiche produit)."];
            return r;
        }
    }
    public sealed class RenoOpusRomain : Calculator {
        public override string id => "reno.opus-romain";
        public override string title => "Calepinage opus romain (4 formats)";
        public override Category category => Cat.renovation;
        public override string summary => "Nombre de dalles de chaque format pour un dallage en opus romain à 4 formats, selon les proportions en surface et les chutes.";
        public override List<string> references => ["NF DTU 52.1 (revêtements de sol scellés) et NF DTU 52.2 (pose collée)", "Calepinage opus romain usuel (module 4 formats : 1 grand, 2 moyens, 1 petit carré)"];
        public override List<string> limits => ["Répartition par proportion de surface ; le calepinage réel dépend de la trame (module) choisie par le fabricant", "Joints négligés dans le calcul de surface (influence < 2 % pour des joints de 3 à 5 mm sur grands formats)"];
        public override List<Field> fields => [Field.number("s", "Surface à daller", unit: "m²", 25, min: 0, step: 0.5, group: "Surface"), Field.number("chutes", "Chutes et casse", unit: "%", 10, min: 0, max: 40, step: 1, group: "Surface"), Field.number("l1", "Format 1 : longueur", unit: "cm", 60, min: 1, group: "Format 1"), Field.number("w1", "Format 1 : largeur", unit: "cm", 60, min: 1, group: "Format 1"), Field.number("p1", "Format 1 : part de surface", unit: "%", 44.4, min: 0, max: 100, step: 0.1, group: "Format 1"), Field.number("l2", "Format 2 : longueur", unit: "cm", 60, min: 1, group: "Format 2"), Field.number("w2", "Format 2 : largeur", unit: "cm", 40, min: 1, group: "Format 2"), Field.number("p2", "Format 2 : part de surface", unit: "%", 29.6, min: 0, max: 100, step: 0.1, group: "Format 2"), Field.number("l3", "Format 3 : longueur", unit: "cm", 40, min: 1, group: "Format 3"), Field.number("w3", "Format 3 : largeur", unit: "cm", 40, min: 1, group: "Format 3"), Field.number("p3", "Format 3 : part de surface", unit: "%", 19.8, min: 0, max: 100, step: 0.1, group: "Format 3"), Field.number("l4", "Format 4 : longueur", unit: "cm", 40, min: 1, group: "Format 4"), Field.number("w4", "Format 4 : largeur", unit: "cm", 20, min: 1, group: "Format 4"), Field.number("p4", "Format 4 : part de surface", unit: "%", 6.2, min: 0, max: 100, step: 0.1, group: "Format 4"), ];
        public override CalcResult compute(Inputs i) {
            var S = i.num("s");
            if (!(S > 0)) {
                return CalcResult.failure("La surface doit être positive.");
            }
            var ch = max(0, i.num("chutes")) / 100;
            List<(double l, double w, double p)> fmts = [];
            for (int k = 1; k <= 4; k++) {
                var l = i.num($"l{(k)}");
                var w = i.num($"w{(k)}");
                var p = i.num($"p{(k)}");
                if (!((l > 0) && (w > 0))) {
                    return CalcResult.failure($"Format {(k)} : dimensions positives requises.");
                }
                if (!(p >= 0)) {
                    return CalcResult.failure($"Format {(k)} : la part de surface ne peut pas être négative.");
                }
                fmts.append((l, w, p));
            }
            var somme = fmts.reduce(0.0, (a0, a1) => a0 + a1.p);
            if (!(somme > 0)) {
                return CalcResult.failure("La somme des parts de surface doit être positive.");
            }
            var Sc = S * (1 + ch);
            List<List<string>> rows = [];
            var total = 0.0;
            var sTot = 0.0;
            foreach (var (k, f) in fmts.enumerated()) {
                var a = f.l * f.w / 10000;
                var part = f.p / somme;
                var n = renoCeil(Sc * part / a);
                total += n;
                sTot += n * a;
                rows.append([$"Format {(k + 1)} — {(Fmt.n(f.l, 0))} × {(Fmt.n(f.w, 0))} cm", Fmt.pct(part * 100, 1), Fmt.n(a, 3), Fmt.n(Sc * part, 2), Fmt.n(n, 0)]);
            }
            rows.append(["Total", "100 %", "—", Fmt.n(Sc, 2), Fmt.n(total, 0)]);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Nombre total de dalles", value: Fmt.n(total, 0), unit: "u", highlight: true), new KeyResult(label: "Surface à commander (chutes incluses)", value: Fmt.n(Sc, 2), unit: "m²"), new KeyResult(label: "Surface réellement livrée", value: Fmt.n(sTot, 2), unit: "m²"), ];
            foreach (var (k, row) in rows.prefix(4).enumerated()) {
                r.keyResults.append(new KeyResult(label: $"Format {(k + 1)} ({(Fmt.n(fmts [k].l, 0))} × {(Fmt.n(fmts [k].w, 0))})", value: row [4], unit: "u"));
            }
            if (abs(somme - 100) > 0.5) {
                r.checks.append(new Check(label: "Somme des proportions (normalisée à 100 %)", computed: Fmt.pct(somme, 1), limit: "= 100 %", status: Status.warning));
            }
            r.tables = [new ResultTable(title: "Répartition par format", headers: ["Format", "Part", "Aire (m²)", "Surface (m²)", "Nombre"], rows: rows, highlightRow: rows.count() - 1)];
            r.steps = [new Step(label: "Surface avec chutes", formula: "Sc = S × (1 + chutes)", substituted: $"Sc = {(Fmt.n(S))} × {(Fmt.n(1 + ch, 2))}", result: $"Sc = {(Fmt.n(Sc, 2))} m²"), new Step(label: "Nombre de dalles par format", formula: "nk = ⌈Sc × pk / (lk × wk)⌉", substituted: fmts.map(a0 => $"⌈{(Fmt.n(Sc, 2))}×{(Fmt.n(a0.p / somme, 3))}/{(Fmt.n(a0.l * a0.w / 10000, 3))}⌉").joined(" ; "), result: $"N = {(Fmt.n(total, 0))} dalles"), ];
            r.notes = ["Proportions par défaut : module courant 60×60 / 60×40 / 40×40 / 40×20 cm en nombre 1 : 1 : 1 : 1 → parts de surface 44,4 / 29,6 / 19,8 / 6,2 %.", "Mélanger les dalles de plusieurs cartons pour homogénéiser la teinte (pierre naturelle)."];
            return r;
        }
    }
    public sealed class RenoFauxPlafondDalles : Calculator {
        public override string id => "reno.faux-plafond-dalles";
        public override string title => "Faux plafond démontable en dalles 600 × 600";
        public override Category category => Cat.renovation;
        public override string summary => "Nombre de dalles 600 × 600, porteurs, entretoises, cornières de rive et suspentes d'un faux plafond sur ossature apparente.";
        public override List<string> references => ["NF DTU 58.1 (plafonds suspendus : suspentes, entraxes, cornières de rive)", "NF EN 13964 (plafonds suspendus : exigences et méthodes d'essai)", "Trame 600 × 600 : porteurs de 3,60 m à 1,20 m d'entraxe, entretoises 1,20 m et 0,60 m"];
        public override List<string> limits => ["Pièce rectangulaire, porteurs parallèles à la longueur", "Suspentes à 1,20 m maxi le long des porteurs (charge ≤ 10 kg/m² ; à réduire pour luminaires lourds)", "Chutes : dalles de rive coupées comptées comme dalles entières"];
        public override List<Field> fields => [Field.number("L", "Longueur de la pièce", unit: "m", 6, min: 0.6, step: 0.1, group: "Pièce"), Field.number("l", "Largeur de la pièce", unit: "m", 4.8, min: 0.6, step: 0.1, group: "Pièce"), Field.number("pl", "Plénum (hauteur de suspente)", unit: "m", 0.4, min: 0.05, step: 0.05, group: "Pièce"), Field.number("esp", "Espacement des suspentes", unit: "m", 1.2, min: 0.3, max: 1.5, step: 0.1, group: "Ossature"), Field.number("lp", "Longueur des porteurs", unit: "m", 3.6, min: 1, step: 0.1, group: "Ossature"), Field.number("lc", "Longueur des cornières", unit: "m", 3, min: 1, step: 0.1, group: "Ossature"), Field.number("chutes", "Majoration dalles (casse)", unit: "%", 5, min: 0, max: 30, step: 1, group: "Ossature"), ];
        public override CalcResult compute(Inputs i) {
            var L = i.num("L");
            var l = i.num("l");
            var esp = i.num("esp");
            var lp = i.num("lp");
            var lc = i.num("lc");
            if (!((L > 0) && (l > 0) && (esp > 0) && (lp > 0) && (lc > 0))) {
                return CalcResult.failure("Dimensions et longueurs de profilés positives requises.");
            }
            var ch = max(0, i.num("chutes")) / 100;
            var S = L * l;
            var nx = renoCeil(L / 0.6);
            var ny = renoCeil(l / 0.6);
            var dalles = renoCeil(nx * ny * (1 + ch));
            var lignesP = max(1, renoCeil(l / 1.2 - 1));
            var mlPorteurs = lignesP * L;
            var nPorteurs = renoCeil(mlPorteurs / lp * 1.05);
            var nEnt120 = renoCeil((lignesP + 1) * (L / 0.6 + 1));
            var nEnt60 = renoCeil((lignesP + 1) * (L / 1.2 + 1));
            var perimetre = 2 * (L + l);
            var nCorn = renoCeil(perimetre / lc * 1.05);
            var suspParLigne = renoCeil(L / esp) + 1;
            var nSusp = lignesP * suspParLigne;
            var poidsMax = 10.0;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Dalles 600 × 600", value: Fmt.n(dalles, 0), unit: "u", highlight: true), new KeyResult(label: $"Porteurs de {(Fmt.n(lp, 2))} m", value: Fmt.n(nPorteurs, 0), unit: "u"), new KeyResult(label: "Entretoises 1,20 m", value: Fmt.n(nEnt120, 0), unit: "u"), new KeyResult(label: "Entretoises 0,60 m", value: Fmt.n(nEnt60, 0), unit: "u"), new KeyResult(label: $"Cornières de rive de {(Fmt.n(lc, 2))} m", value: Fmt.n(nCorn, 0), unit: "u"), new KeyResult(label: $"Suspentes (h = {(Fmt.n(i.num("pl"), 2))} m)", value: Fmt.n(nSusp, 0), unit: "u"), new KeyResult(label: "Surface", value: Fmt.n(S, 2), unit: "m²"), ];
            r.checks = [checkLE("Espacement des suspentes le long des porteurs (NF DTU 58.1)", esp, 1.2, unit: "m", decimals: 2)];
            r.steps = [new Step(label: "Dalles", formula: "N = ⌈L / 0,6⌉ × ⌈l / 0,6⌉ × (1 + casse)", substituted: $"N = {(Fmt.n(nx, 0))} × {(Fmt.n(ny, 0))} × {(Fmt.n(1 + ch, 2))}", result: $"N = {(Fmt.n(dalles, 0))}"), new Step(label: "Lignes de porteurs (entraxe 1,20 m)", formula: "np = ⌈l / 1,2 − 1⌉ ; ml = np × L", substituted: $"np = ⌈{(Fmt.n(l))} / 1,2 − 1⌉ ; ml = {(Fmt.n(lignesP, 0))} × {(Fmt.n(L))}", result: $"{(Fmt.n(mlPorteurs, 1))} ml → {(Fmt.n(nPorteurs, 0))} porteurs (+5 % de raccords)"), new Step(label: "Entretoises", formula: "E1,20 = (np + 1)(L/0,6 + 1) ; E0,60 = (np + 1)(L/1,2 + 1)", substituted: $"({(Fmt.n(lignesP, 0))} + 1) × …", result: $"{(Fmt.n(nEnt120, 0))} × 1,20 m ; {(Fmt.n(nEnt60, 0))} × 0,60 m"), new Step(label: "Cornières de rive", formula: "Nc = ⌈2 (L + l) / lc × 1,05⌉", substituted: $"Nc = ⌈{(Fmt.n(perimetre, 2))} / {(Fmt.n(lc))} × 1,05⌉", result: $"Nc = {(Fmt.n(nCorn, 0))}"), new Step(label: "Suspentes", formula: "Ns = np × (⌈L / e⌉ + 1)", substituted: $"Ns = {(Fmt.n(lignesP, 0))} × (⌈{(Fmt.n(L))} / {(Fmt.n(esp))}⌉ + 1)", result: $"Ns = {(Fmt.n(nSusp, 0))}"), ];
            r.notes = ["Première suspente à 0,60 m maxi du mur ; suspente supplémentaire au droit de chaque luminaire ou équipement > 3 kg.", $"Charge admissible usuelle de l'ossature apparente : ≈ {(Fmt.n(poidsMax, 0))} kg/m² (dalle + isolant éventuel)."];
            return r;
        }
    }
    public sealed class RenoPlafondPlaco : Calculator {
        public override string id => "reno.plafond-placo";
        public override string title => "Plafond en plaques de plâtre sur ossature";
        public override Category category => Cat.renovation;
        public override string summary => "Quantités pour un plafond suspendu en plaques de plâtre : fourrures F530 ou F47, suspentes, cornières, plaques et vis.";
        public override List<string> references => ["NF DTU 25.41 P1-1 § 6.5 (plafonds en plaques de plâtre : entraxe des fourrures 0,50 m ou 0,60 m selon plaque, suspentes)", "NF EN 14195 (profilés métalliques) — fourrures F530 et F47", "Documentations Placo / Knauf (portées entre suspentes, vis tous les 0,30 m)"];
        public override List<string> limits => ["Pièce rectangulaire, fourrures parallèles à la longueur", "Entraxe des suspentes : 1,20 m (F530) ou 1,20 m réduit à 1,00 m pour charges lourdes / 2 plaques (voir avis technique)", "BA13 standard : entraxe 0,50 m ; 0,60 m admis en pose perpendiculaire (vérifier le DTU / AT selon la plaque)"];
        public override List<Field> fields => [Field.number("L", "Longueur de la pièce", unit: "m", 5, min: 0.5, step: 0.1, group: "Pièce"), Field.number("l", "Largeur de la pièce", unit: "m", 4, min: 0.5, step: 0.1, group: "Pièce"), Field.choice("fourrure", "Fourrure", [new Choice("f530", "F530 (« Stil F530 »)"), new Choice("f47", "F47 (fourrure 47 mm)")], "f530", group: "Ossature"), Field.choice("entraxe", "Entraxe des fourrures", [new Choice("0.5", "0,50 m"), new Choice("0.6", "0,60 m")], "0.5", group: "Ossature"), Field.number("esp", "Entraxe des suspentes", unit: "m", 1.2, min: 0.3, max: 1.5, step: 0.05, group: "Ossature"), Field.number("lf", "Longueur des fourrures", unit: "m", 4, min: 1, step: 0.5, group: "Ossature"), Field.number("lc", "Longueur des cornières / lisses de rive", unit: "m", 3, min: 1, step: 0.5, group: "Ossature"), Field.choice("plis", "Plaques", [new Choice("1", "1 × BA13"), new Choice("2", "2 × BA13")], "1", group: "Plaques"), Field.choice("fp", "Format des plaques (1,20 × …)", [new Choice("2", "2,00 m"), new Choice("2.5", "2,50 m"), new Choice("3", "3,00 m")], "2.5", group: "Plaques"), ];
        public override CalcResult compute(Inputs i) {
            var L = i.num("L");
            var l = i.num("l");
            var esp = i.num("esp");
            var lf = i.num("lf");
            var lc = i.num("lc");
            var e = i.str("entraxe") == "0.6" ? 0.6 : 0.5;
            var plis = i.str("plis") == "2" ? 2.0 : 1.0;
            var fp = Double(i.str("fp")) ?? 2.5;
            if (!((L > 0) && (l > 0) && (esp > 0) && (lf > 0) && (lc > 0))) {
                return CalcResult.failure("Dimensions et longueurs positives requises.");
            }
            var S = L * l;
            var nLignes = renoCeil(l / e) + 1;
            var ml = nLignes * L;
            var nF = renoCeil(ml / lf * 1.05);
            var suspLigne = renoCeil(L / esp) + 1;
            var nSusp = nLignes * suspLigne;
            var nCorn = renoCeil(2 * (L + l) / lc * 1.05);
            var aP = 1.2 * fp;
            var nPlaques = renoCeil(S / aP * 1.10) * plis;
            var visM2 = (fp / 0.3 + 1) * (1.2 / e + 1) / aP;
            var nVis = renoCeil(visM2 * S * plis * 1.1);
            var nEclisses = max(0, renoCeil(L / lf) - 1) * nLignes;
            var charge = plis * 10 + 3;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: $"Plaques 1,20 × {(Fmt.n(fp, 2))} m", value: Fmt.n(nPlaques, 0), unit: "u", highlight: true), new KeyResult(label: $"Fourrures {(i.str("fourrure") == "f47" ? "F47" : "F530")} de {(Fmt.n(lf))} m", value: Fmt.n(nF, 0), unit: "u"), new KeyResult(label: "Suspentes", value: Fmt.n(nSusp, 0), unit: "u"), new KeyResult(label: "Cornières / lisses de rive", value: Fmt.n(nCorn, 0), unit: "u"), new KeyResult(label: "Éclisses de raccord", value: Fmt.n(nEclisses, 0), unit: "u"), new KeyResult(label: "Vis TTPC", value: Fmt.n(nVis, 0), unit: "u"), new KeyResult(label: "Bande à joint (≈ 2 m/m² par parement)", value: Fmt.n(renoCeil(2 * S * 1.1), 0), unit: "m"), new KeyResult(label: "Enduit à joint (≈ 0,35 kg/m²)", value: Fmt.n(0.35 * S * 1.1, 1), unit: "kg"), ];
            r.checks = [checkLE("Entraxe des suspentes", esp, plis == 2 ? 1.0 : 1.2, unit: "m", decimals: 2)];
            if (e == 0.6 && plis == 1) {
                r.checks.append(new Check(label: "Entraxe 0,60 m en 1 × BA13 : pose perpendiculaire obligatoire, vérifier le DTU / l'avis technique", computed: "0,60 m", limit: "0,50 m conseillé", status: Status.warning));
            }
            r.steps = [new Step(label: "Lignes de fourrures", formula: "nf = ⌈l / e⌉ + 1 ; ml = nf × L", substituted: $"nf = ⌈{(Fmt.n(l))} / {(Fmt.n(e, 2))}⌉ + 1 ; ml = {(Fmt.n(nLignes, 0))} × {(Fmt.n(L))}", result: $"{(Fmt.n(ml, 1))} ml → {(Fmt.n(nF, 0))} fourrures (+5 %)"), new Step(label: "Suspentes", formula: "Ns = nf × (⌈L / es⌉ + 1)", substituted: $"Ns = {(Fmt.n(nLignes, 0))} × (⌈{(Fmt.n(L))} / {(Fmt.n(esp, 2))}⌉ + 1)", result: $"Ns = {(Fmt.n(nSusp, 0))}"), new Step(label: "Plaques", formula: "Np = ⌈S / (1,2 × lp) × 1,10⌉ × plis", substituted: $"Np = ⌈{(Fmt.n(S, 2))} / {(Fmt.n(aP, 2))} × 1,10⌉ × {(Fmt.n(plis, 0))}", result: $"Np = {(Fmt.n(nPlaques, 0))}"), new Step(label: "Vis (pas 0,30 m sur chaque fourrure)", formula: "Nv = (lp/0,3 + 1)(1,2/e + 1)/(1,2 lp) × S × plis × 1,1", substituted: $"{(Fmt.n(visM2, 1))} vis/m² × {(Fmt.n(S, 2))} × {(Fmt.n(plis, 0))} × 1,1", result: $"Nv = {(Fmt.n(nVis, 0))}"), ];
            r.notes = [$"Charge du plafond ≈ {(Fmt.n(charge, 0))} kg/m² (hors isolant) : vérifier la charge admissible des suspentes et de leur fixation au support.", "Plaques posées perpendiculairement aux fourrures, joints d'about décalés d'au moins 0,40 m."];
            return r;
        }
    }
    public sealed class RenoPlafondAutoportant : Calculator {
        public override string id => "reno.plafond-autoportant";
        public override string title => "Plafond autoportant en plaques de plâtre";
        public override Category category => Cat.renovation;
        public override string summary => "Vérification de la portée d'un plafond autoportant (sans suspente) selon le type de montant, simple ou double, et l'entraxe.";
        public override List<string> references => ["NF DTU 25.41 (ouvrages en plaques de plâtre) : plafonds autoportants sous avis technique / documentation du fabricant", "Tableaux de portées Placo « Placostil plafonds autoportants » et Knauf « Plafonds autoportants » (1 × BA13, sans isolant lourd)"];
        public override List<string> limits => ["Portées indicatives (valeurs fabricants usuelles, 1 BA13, charge ≤ 15 kg/m², flèche ≤ 1/500) : se reporter à la documentation du système retenu", "Isolant ≤ 5 kg/m² posé sur les plaques ; aucune charge ponctuelle (luminaire suspendu) sans renfort", "Montants posés dans des rails fixés aux murs porteurs opposés"];
        public static readonly Dictionary<string, Dictionary<string, (double, double)>> portees = new() { ["m48"] = new() { ["0.6"] = (1.90, 2.40), ["0.4"] = (2.15, 2.70) }, ["m70"] = new() { ["0.6"] = (2.50, 3.15), ["0.4"] = (2.80, 3.55) }, ["m90"] = new() { ["0.6"] = (3.00, 3.80), ["0.4"] = (3.40, 4.25) } };
        public override List<Field> fields => [Field.number("portee", "Portée (largeur libre entre murs)", unit: "m", 2.8, min: 0.5, step: 0.05, group: "Pièce"), Field.number("L", "Longueur de la pièce (perpendiculaire aux montants)", unit: "m", 4, min: 0.5, step: 0.1, group: "Pièce"), Field.choice("montant", "Type de montant", [new Choice("m48", "M48"), new Choice("m70", "M70"), new Choice("m90", "M90")], "m70", group: "Ossature"), Field.choice("config", "Montants", [new Choice("simple", "Simples"), new Choice("double", "Doublés (dos à dos)")], "double", group: "Ossature"), Field.choice("entraxe", "Entraxe", [new Choice("0.6", "0,60 m"), new Choice("0.4", "0,40 m")], "0.6", group: "Ossature"), ];
        public override CalcResult compute(Inputs i) {
            var P = i.num("portee");
            var L = i.num("L");
            if (!((P > 0) && (L > 0))) {
                return CalcResult.failure("Portée et longueur doivent être positives.");
            }
            var ent = i.str("entraxe");
            var e = ent == "0.4" ? 0.4 : 0.6;
            if (!((portees [i.str("montant")] ? [ent]) is {} t)) {
                return CalcResult.failure("Configuration inconnue.");
            }
            var dbl = i.str("config") == "double";
            var Pmax = dbl ? t.Item2 : t.Item1;
            var nM = (renoCeil(L / e) + 1) * (dbl ? 2 : 1);
            var nPlaques = renoCeil(P * L / (1.2 * 2.5) * 1.1);
            List<List<string>> rows = [];
            int? hl = default;
            string? mini = default;
            foreach (var m in new[] { "m48", "m70", "m90" }.ToList()) {
                foreach (var en in new[] { "0.6", "0.4" }.ToList()) {
                    if (!((portees [m] ? [en]) is {} v)) {
                        continue;
                    }
                    foreach (var (cfg, pm) in new[] { ("Simples", v.Item1), ("Doublés", v.Item2) }.ToList()) {
                        if (m == i.str("montant") && en == ent && (cfg == "Doublés") == dbl) {
                            hl = rows.count();
                        }
                        var ok = pm >= P;
                        if (ok && mini == null) {
                            mini = $"{(m.uppercased())} {(cfg.lowercased())} à {(en == "0.4" ? "0,40" : "0,60")} m";
                        }
                        rows.append([m.uppercased(), en == "0.4" ? "0,40 m" : "0,60 m", cfg, Fmt.u(pm, "m"), ok ? "OK" : "Insuffisant"]);
                    }
                }
            }
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Portée maximale de la configuration", value: Fmt.n(Pmax, 2), unit: "m", highlight: true), new KeyResult(label: "Taux d'utilisation", value: Fmt.pct(100 * P / Pmax, 0), unit: ""), new KeyResult(label: $"Montants de {(Fmt.n(P + 0.05, 2))} m environ", value: Fmt.n(nM, 0), unit: "u"), new KeyResult(label: "Rails (2 rives)", value: Fmt.n(renoCeil(2 * L / 3), 0), unit: "× 3 m"), new KeyResult(label: "Plaques BA13 1,20 × 2,50", value: Fmt.n(nPlaques, 0), unit: "u"), new KeyResult(label: "Configuration minimale qui convient", value: mini ?? "aucune (portée trop grande)", unit: ""), ];
            r.checks = [checkLE("Portée par rapport au maximum du système", P, Pmax, unit: "m", decimals: 2, warnAbove: 0.95)];
            r.tables = [new ResultTable(title: "Portées maximales indicatives (1 × BA13)", headers: ["Montant", "Entraxe", "Montants", "Portée max", "Statut"], rows: rows, highlightRow: hl)];
            r.steps = [new Step(label: "Portée admissible", formula: "Pmax = f(montant, entraxe, simple/double)  (tableau fabricant)", substituted: $"{(i.choiceLabel("montant"))}, {(i.choiceLabel("config"))}, entraxe {(Fmt.n(e, 2))} m", result: $"Pmax = {(Fmt.n(Pmax, 2))} m"), new Step(label: "Vérification", formula: "P ≤ Pmax", substituted: $"{(Fmt.n(P, 2))} ≤ {(Fmt.n(Pmax, 2))}", result: P <= Pmax ? "Vérifié" : "Non vérifié"), new Step(label: "Nombre de montants", formula: "N = (⌈L / e⌉ + 1) × (2 si doublés)", substituted: $"N = (⌈{(Fmt.n(L))} / {(Fmt.n(e, 2))}⌉ + 1) × {(dbl ? 2 : 1)}", result: $"N = {(Fmt.n(nM, 0))}"), ];
            r.notes = ["Ces portées sont des ordres de grandeur : elles varient selon les gammes (épaisseur d'acier 0,6 mm, montants emboîtés ou dos à dos vissés). La documentation du fabricant fait foi.", "Au-delà de la portée maximale : plafond suspendu sur fourrures (calculateur « Plafond en plaques de plâtre sur ossature »)."];
            return r;
        }
    }
    public sealed class RenoPeinture : Calculator {
        public override string id => "reno.peinture";
        public override string title => "Quantité de peinture";
        public override Category category => Cat.renovation;
        public override string summary => "Surface à peindre d'une pièce (murs et plafond, ouvertures déduites), litres de peinture et nombre de pots.";
        public override List<string> references => ["NF DTU 59.1 (revêtements de peinture en feuil mince) : préparation, impression puis 2 couches de finition", "Rendements de fiches techniques fabricants (8 à 12 m²/L par couche pour une acrylique sur support préparé)"];
        public override List<string> limits => ["Rendement moyen sur support lisse : réduire de 20 à 30 % sur support poreux, crépi ou brut", "Ouvertures déduites forfaitairement : porte 1,6 m² (0,80 × 2,04), fenêtre saisie en surface"];
        public override List<Field> fields => [Field.number("L", "Longueur de la pièce", unit: "m", 4, min: 0, step: 0.1, group: "Pièce"), Field.number("l", "Largeur de la pièce", unit: "m", 3.5, min: 0, step: 0.1, group: "Pièce"), Field.number("h", "Hauteur sous plafond", unit: "m", 2.5, min: 0, step: 0.05, group: "Pièce"), Field.toggle("plafond", "Peindre le plafond", true, group: "Pièce"), Field.number("portes", "Nombre de portes", unit: "", 1, min: 0, step: 1, group: "Ouvertures"), Field.number("sfen", "Surface des fenêtres", unit: "m²", 2.5, min: 0, step: 0.1, group: "Ouvertures"), Field.number("couches", "Nombre de couches", unit: "", 2, min: 1, max: 5, step: 1, group: "Peinture"), Field.number("rend", "Rendement par couche", unit: "m²/L", 10, min: 1, max: 20, step: 0.5, group: "Peinture"), Field.number("pot", "Contenance d'un pot", unit: "L", 2.5, min: 0.25, step: 0.25, group: "Peinture"), Field.toggle("sous", "Sous-couche d'impression (1 couche)", true, group: "Peinture"), Field.number("rendSous", "Rendement de la sous-couche", unit: "m²/L", 10, min: 1, max: 20, step: 0.5, group: "Peinture"), ];
        public override CalcResult compute(Inputs i) {
            var L = i.num("L");
            var l = i.num("l");
            var h = i.num("h");
            var c = max(1, i.num("couches").rounded());
            var rend = i.num("rend");
            var pot = i.num("pot");
            if (!((L > 0) && (l > 0) && (h > 0))) {
                return CalcResult.failure("Les dimensions de la pièce doivent être positives.");
            }
            if (!((rend > 0) && (pot > 0) && (i.num("rendSous") > 0))) {
                return CalcResult.failure("Rendement et contenance doivent être positifs.");
            }
            var Smurs = 2 * (L + l) * h;
            var Souv = max(0, i.num("portes").rounded()) * 1.6 + max(0, i.num("sfen"));
            var Sm = Smurs - Souv;
            if (!(Sm >= 0)) {
                return CalcResult.failure("Les ouvertures dépassent la surface des murs.");
            }
            var Sp = i.@bool("plafond") ? L * l : 0;
            var S = Sm + Sp;
            if (!(S > 0)) {
                return CalcResult.failure("Aucune surface à peindre.");
            }
            var V = S * c / rend;
            var pots = renoCeil(V / pot);
            var Vs = i.@bool("sous") ? S / i.num("rendSous") : 0;
            var potsS = renoCeil(Vs / pot);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: $"Pots de finition de {(Fmt.n(pot))} L", value: Fmt.n(pots, 0), unit: "pots", highlight: true), new KeyResult(label: "Peinture de finition", value: Fmt.n(V, 1), unit: "L"), new KeyResult(label: "Surface à peindre", value: Fmt.n(S, 2), unit: "m²"), new KeyResult(label: "dont murs (ouvertures déduites)", value: Fmt.n(Sm, 2), unit: "m²"), new KeyResult(label: "dont plafond", value: Fmt.n(Sp, 2), unit: "m²"), ];
            if (i.@bool("sous")) {
                r.keyResults.append(new KeyResult(label: "Sous-couche", value: $"{(Fmt.n(Vs, 1))} L ({(Fmt.n(potsS, 0))} pot(s))", unit: ""));
            }
            if (c < 2) {
                r.checks.append(new Check(label: "Nombre de couches de finition (NF DTU 59.1 : 2 couches en finition courante)", computed: Fmt.n(c, 0), limit: "≥ 2", status: Status.warning));
            }
            r.steps = [new Step(label: "Surface des murs", formula: "Sm = 2 (L + l) h − S ouvertures", substituted: $"Sm = 2 × ({(Fmt.n(L))} + {(Fmt.n(l))}) × {(Fmt.n(h))} − {(Fmt.n(Souv, 2))}", result: $"Sm = {(Fmt.n(Sm, 2))} m²"), new Step(label: "Surface totale", formula: "S = Sm + Splafond", substituted: $"S = {(Fmt.n(Sm, 2))} + {(Fmt.n(Sp, 2))}", result: $"S = {(Fmt.n(S, 2))} m²"), new Step(label: "Volume de peinture", formula: "V = S × n couches / rendement", substituted: $"V = {(Fmt.n(S, 2))} × {(Fmt.n(c, 0))} / {(Fmt.n(rend))}", result: $"V = {(Fmt.n(V, 2))} L"), new Step(label: "Conditionnement", formula: "N = ⌈V / contenance⌉", substituted: $"N = ⌈{(Fmt.n(V, 2))} / {(Fmt.n(pot))}⌉", result: $"N = {(Fmt.n(pots, 0))} pots"), ];
            r.notes = ["Prévoir un fond de pot pour les retouches ; acheter tous les pots du même lot de teinte."];
            return r;
        }
    }
}
