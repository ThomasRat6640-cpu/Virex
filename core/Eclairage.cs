// Porté depuis Sources/CalculLibre/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace CalculLibre.Core;

public static partial class EclairageModules
{
    public static List<Calculator> all => [new EclairageInterieur(), new ProductionPV(), new MatEclairage()];
    public static double eclInterp(double x, List<double> xs, List<double> ys) {
        if (!(!xs.isEmpty() && (xs.count() == ys.count()))) {
            return 0;
        }
        if (x <= xs [0]) {
            return ys [0];
        }
        for (int k = 1; k < xs.count(); k++) {
            if (!(x <= xs [k])) continue;
            var t = (x - xs [k - 1]) / (xs [k] - xs [k - 1]);
            return ys [k - 1] + t * (ys [k] - ys [k - 1]);
        }
        return ys [ys.count() - 1];
    }
    public static readonly List<(string id, string label, double em, double u0, double ugr, double ra)> eclLocaux = [("bureau", "Bureau — écriture, lecture, informatique", 500, 0.60, 19, 80), ("reunion", "Salle de réunion", 500, 0.60, 19, 80), ("classe", "Salle de classe", 300, 0.60, 19, 80), ("atelier", "Atelier — travaux moyens", 300, 0.60, 22, 80), ("vente", "Commerce — zone de vente", 300, 0.40, 22, 80), ("sanitaires", "Sanitaires, vestiaires", 200, 0.40, 25, 80), ("couloir", "Circulations, couloirs", 100, 0.40, 28, 40), ("stockage", "Entrepôt, stockage", 100, 0.40, 25, 60), ("parking", "Parc de stationnement intérieur (voies)", 75, 0.40, 25, 40), ("libre", "Valeur saisie", 0, 0.40, 0, 0), ];
    public static readonly List<double> eclK = [0.6, 0.8, 1.0, 1.25, 1.5, 2.0, 2.5, 3.0, 4.0, 5.0];
    public static readonly Dictionary<string, List<double>> eclFU = new() { ["752"] = [0.45, 0.53, 0.59, 0.65, 0.69, 0.75, 0.79, 0.82, 0.86, 0.88], ["531"] = [0.38, 0.46, 0.52, 0.58, 0.62, 0.69, 0.73, 0.76, 0.81, 0.84], ["311"] = [0.34, 0.42, 0.48, 0.54, 0.58, 0.65, 0.69, 0.72, 0.77, 0.80] };
    public sealed class EclairageInterieur : Calculator {
        public override string id => "ecl.interieur";
        public override string title => "Éclairage intérieur";
        public override Category category => Cat.eclairage;
        public override string summary => "Nombre de luminaires pour atteindre l'éclairement moyen exigé dans un local, par la méthode du facteur d'utilisation.";
        public override List<string> references => ["NF EN 12464-1 (éclairage des lieux de travail intérieurs) : Em, U0, UGR, Ra", "Méthode du facteur d'utilisation (CIE 52) : E = N × Φ × FU × MF / A", "Code du travail art. R. 4223-4 (valeurs minimales d'éclairement)"];
        public override List<string> limits => ["Facteur d'utilisation tiré d'une table générique (luminaire direct type dalle LED) : utiliser la valeur du fabricant si elle est connue", "Éclairement moyen uniquement : l'uniformité U0 et l'éblouissement UGR se vérifient par une étude photométrique (logiciel type DIALux)", "Exigences par local indicatives : vérifier la version de la norme applicable au marché (révision 2021)"];
        public override List<Field> fields => [Field.number("a", "Longueur du local a", unit: "m", 8, min: 0.5, step: 0.5, group: "Local"), Field.number("b", "Largeur du local b", unit: "m", 6, min: 0.5, step: 0.5, group: "Local"), Field.number("hsp", "Hauteur sous plafond", unit: "m", 2.7, min: 1.5, step: 0.1, group: "Local"), Field.number("hpu", "Hauteur du plan utile", unit: "m", 0.8, min: 0, step: 0.05, group: "Local", help: "0,80 m pour un bureau, 0 m pour une circulation"), Field.number("susp", "Suspension des luminaires", unit: "m", 0, min: 0, step: 0.1, group: "Local"), Field.choice("refl", "Réflexions plafond / murs / sol", [new Choice("752", "70 / 50 / 20 % (clair)"), new Choice("531", "50 / 30 / 10 % (moyen)"), new Choice("311", "30 / 10 / 10 % (sombre)")], "752", group: "Local"), Field.choice("local", "Type de local", eclLocaux.map(a0 => new Choice(a0.id, a0.label)), "bureau", group: "Exigence"), Field.number("emLibre", "Éclairement visé (si « valeur saisie »)", unit: "lx", 300, min: 1, step: 50, group: "Exigence"), Field.number("flux", "Flux lumineux d'un luminaire Φ", unit: "lm", 3600, min: 1, step: 100, group: "Luminaire"), Field.number("puissance", "Puissance d'un luminaire", unit: "W", 30, min: 0.1, step: 1, group: "Luminaire"), Field.number("mf", "Facteur de maintenance MF", unit: "", 0.8, min: 0.3, max: 1, step: 0.05, group: "Luminaire", help: "0,80 local propre, LED ; 0,67 local poussiéreux"), ];
        public override CalcResult compute(Inputs i) {
            var a = i.num("a");
            var b = i.num("b");
            var h = i.num("hsp") - i.num("hpu") - i.num("susp");
            var phi = i.num("flux");
            var P = i.num("puissance");
            var mf = i.num("mf");
            if (!((a > 0) && (b > 0) && (phi > 0) && (P > 0) && (mf > 0))) {
                return CalcResult.failure("Dimensions, flux, puissance et facteur de maintenance doivent être positifs.");
            }
            if (!(h > 0.2)) {
                return CalcResult.failure("La hauteur utile (plafond − plan utile − suspension) doit dépasser 0,20 m.");
            }
            var loc = eclLocaux.firstV(a0 => a0.id == i.str("local")) ?? eclLocaux [0];
            var em = loc.id == "libre" ? i.num("emLibre") : loc.em;
            if (!(em > 0)) {
                return CalcResult.failure("L'éclairement visé doit être positif.");
            }
            var A = a * b;
            var K = a * b / (h * (a + b));
            var fu = eclInterp(K, eclK, eclFU.get(i.str("refl")) ?? eclFU.get("752") ?? []);
            var nCalc = em * A / (phi * fu * mf);
            if (!(nCalc.isFinite() && (nCalc <= 2000))) {
                return CalcResult.failure("Plus de 2 000 luminaires nécessaires : vérifier le flux lumineux et les dimensions du local.");
            }
            var N = max(1, nCalc.rounded(FloatingPointRoundingRule.up));
            var E = N * phi * fu * mf / A;
            var pS = N * P / A;
            var pS100 = pS / E * 100;
            var efficacite = phi / P;
            var best = (nx: N, ny: 1.0, total: N);
            var ecart = double.PositiveInfinity;
            for (int ny = 1; ny <= Int(N); ny++) {
                var nx = (N / Double(ny)).rounded(FloatingPointRoundingRule.up);
                var tot = nx * Double(ny);
                var e = abs(nx / Double(ny) - a / b) + (tot - N) * 0.5;
                if (e < ecart) {
                    ecart = e;
                    best = (nx, Double(ny), tot);
                }
            }
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Nombre de luminaires", value: Fmt.n(N, 0), unit: "u", highlight: true), new KeyResult(label: "Éclairement moyen obtenu", value: Fmt.n(E, 0), unit: "lx"), new KeyResult(label: "Implantation suggérée", value: $"{(Fmt.n(best.nx, 0))} × {(Fmt.n(best.ny, 0))} = {(Fmt.n(best.total, 0))}", unit: $"(entraxes {(Fmt.n(a / best.nx, 2))} × {(Fmt.n(b / best.ny, 2))} m)"), new KeyResult(label: "Indice du local K", value: Fmt.n(K, 2)), new KeyResult(label: "Facteur d'utilisation FU", value: Fmt.n(fu, 2)), new KeyResult(label: "Puissance surfacique", value: Fmt.n(pS, 1), unit: "W/m²"), ];
            r.checks = [checkGE("Éclairement moyen à maintenir Em", E, em, unit: "lx", decimals: 0), new Check(label: "Puissance surfacique normalisée (repère ≤ 2,5 W/m²/100 lx)", computed: Fmt.u(pS100, "W/m²/100 lx", 2), limit: "≤ 2,5 W/m²/100 lx", status: pS100 <= 2.5 ? Status.ok : Status.warning), ];
            r.steps = [new Step(label: "Hauteur utile", formula: "h = HSP − plan utile − suspension", substituted: $"h = {(Fmt.n(i.num("hsp")))} − {(Fmt.n(i.num("hpu")))} − {(Fmt.n(i.num("susp")))}", result: $"h = {(Fmt.n(h, 2))} m"), new Step(label: "Indice du local", formula: "K = a × b / (h × (a + b))", substituted: $"K = {(Fmt.n(a))} × {(Fmt.n(b))} / ({(Fmt.n(h, 2))} × ({(Fmt.n(a))} + {(Fmt.n(b))}))", result: $"K = {(Fmt.n(K, 2))} → FU = {(Fmt.n(fu, 2))}"), new Step(label: "Nombre de luminaires", formula: "N = Em × A / (Φ × FU × MF)", substituted: $"N = {(Fmt.n(em, 0))} × {(Fmt.n(A, 1))} / ({(Fmt.n(phi, 0))} × {(Fmt.n(fu, 2))} × {(Fmt.n(mf, 2))})", result: $"N = {(Fmt.n(nCalc, 2))} → {(Fmt.n(N, 0))} luminaires"), new Step(label: "Éclairement obtenu", formula: "E = N × Φ × FU × MF / A", substituted: $"E = {(Fmt.n(N, 0))} × {(Fmt.n(phi, 0))} × {(Fmt.n(fu, 2))} × {(Fmt.n(mf, 2))} / {(Fmt.n(A, 1))}", result: $"E = {(Fmt.n(E, 0))} lx"), ];
            if (loc.id != "libre") {
                r.tables = [new ResultTable(title: "Exigences NF EN 12464-1 du local", headers: ["Em", "U0", "UGR max", "Ra min"], rows: [[Fmt.u(loc.em, "lx", 0), Fmt.n(loc.u0, 2), Fmt.n(loc.ugr, 0), Fmt.n(loc.ra, 0)]])];
            }
            r.figures = [Fig.gridPlan(title: "Implantation des luminaires", a: a, b: b, nx: Int(best.nx), ny: Int(best.ny), itemLabel: "luminaires")];
            r.notes = [$"Efficacité lumineuse du luminaire : {(Fmt.n(efficacite, 0))} lm/W.", "Distance des luminaires aux murs : environ la moitié de l'entraxe."];
            return r;
        }
    }
    public static readonly List<(string id, string label, double h)> pvZones = [("nord", "Nord, Hauts-de-France, Normandie (Lille, Rouen)", 1150), ("idf", "Île-de-France, Centre, Grand Est (Paris, Orléans, Strasbourg)", 1250), ("ouest", "Bretagne, Pays de la Loire (Rennes, Nantes)", 1300), ("centre-est", "Bourgogne, Auvergne-Rhône-Alpes (Dijon, Lyon)", 1400), ("so", "Nouvelle-Aquitaine, Occitanie ouest (Bordeaux, Toulouse)", 1450), ("sud", "Provence, Languedoc, Côte d'Azur (Marseille, Montpellier, Nice)", 1700), ("corse", "Corse", 1700), ];
    public static readonly List<double> pvTilts = [0, 15, 30, 45, 60, 90];
    public static readonly List<(string id, string label, List<double> f)> pvOrient = [("s", "Sud", [0.88, 0.96, 1.00, 0.99, 0.94, 0.70]), ("seso", "Sud-Est / Sud-Ouest", [0.88, 0.93, 0.95, 0.92, 0.87, 0.65]), ("eo", "Est / Ouest", [0.88, 0.86, 0.83, 0.78, 0.72, 0.53]), ];
    public sealed class ProductionPV : Calculator {
        public override string id => "ecl.photovoltaique";
        public override string title => "Panneaux solaires photovoltaïques";
        public override Category category => Cat.eclairage;
        public override string summary => "Nombre de panneaux, surface et production annuelle estimée d'une installation photovoltaïque.";
        public override List<string> references => ["NF EN IEC 61724-1 (performance des systèmes PV, ratio de performance PR)", "Guide UTE C 15-712-1 (installations PV raccordées au réseau)", "Irradiation : ordre de grandeur PVGIS (Commission européenne, JRC)"];
        public override List<string> limits => ["Irradiation : PVGIS au centre du département (sans masque de relief), ou moyenne par grande zone ; pour un projet, reprendre la valeur PVGIS de l'adresse exacte", "Facteur d'orientation / inclinaison tiré d'une table simplifiée ; masques lointains et ombrages non pris en compte", "PR global (pertes câbles, onduleur, température, salissures) à saisir : 0,75 à 0,85 usuel"];
        public override List<Field> fields => [Field.choice("dep", "Département ou pays", new List<Choice> { new Choice("", "— Par grande zone —") }.Concat(CarteSolaire.departements.Select(d => new Choice(d.code, $"{d.code} — {d.nom}"))).Concat(CarteSolaire.paysCalculables.Select(p => new Choice(p.choix, $"{p.nom} (pays)"))).ToList(), "", group: "Site", help: "Ensoleillement du département ou du pays européen (PVGIS). Laisser « Par grande zone » pour l'ancienne méthode."), Field.text("region", "Région du pays", "", group: "Site", help: "Province, canton ou comté du pays choisi (code rempli par la carte ou l'adresse) ; vide = valeur du pays entier."), Field.choice("zone", "Zone géographique", pvZones.map(a0 => new Choice(a0.id, a0.label)), "idf", group: "Site"), Field.choice("orient", "Orientation", pvOrient.map(a0 => new Choice(a0.id, a0.label)), "s", group: "Site"), Field.number("tilt", "Inclinaison des panneaux", unit: "°", 30, min: 0, max: 90, step: 5, group: "Site"), Field.number("pvise", "Puissance crête visée", unit: "kWc", 3, min: 0.1, step: 0.5, group: "Installation"), Field.number("pu", "Puissance d'un panneau", unit: "Wc", 425, min: 10, step: 5, group: "Installation"), Field.number("su", "Surface d'un panneau", unit: "m²", 1.95, min: 0.1, step: 0.05, group: "Installation"), Field.number("pr", "Ratio de performance PR", unit: "", 0.8, min: 0.4, max: 1, step: 0.01, group: "Installation"), Field.number("conso", "Consommation annuelle du site", unit: "kWh/an", 4500, min: 0, step: 100, group: "Consommation", help: "0 si inconnue"), ];
        /// La grande zone ne sert que si aucun département n'est choisi.
        public override bool isVisible(Field field, Inputs i) => field.id switch { "zone" => i.str("dep").Length == 0, "region" => i.str("dep").StartsWith("pays:"), _ => true };
        public override CalcResult compute(Inputs i) {
            var pv = i.num("pvise") * 1000;
            var pu = i.num("pu");
            var su = i.num("su");
            var pr = i.num("pr");
            if (!((pv > 0) && (pu > 0) && (su > 0) && (pr > 0))) {
                return CalcResult.failure("Puissances, surface et PR doivent être positifs.");
            }
            var z = pvZones.firstV(a0 => a0.id == i.str("zone")) ?? pvZones [1];
            // Département choisi : son irradiation PVGIS remplace la moyenne de la grande zone
            var dep = CarteSolaire.departements.FirstOrDefault(d => d.code == i.str("dep") && d.hOptimale > 0);
            if (dep != null) z = (dep.code, $"{dep.nom} ({dep.code})", dep.hOptimale);
            // Pays européen choisi : son irradiation PVGIS (une valeur par pays, au point de repère du pays)
            var paysChoisi = CarteSolaire.paysDuChoix(i.str("dep"));
            if (paysChoisi != null) z = (paysChoisi.code, paysChoisi.nom, paysChoisi.hOptimale);
            // Région du pays (province, canton…) : sa propre valeur PVGIS, plus précise que celle du pays entier
            var region = paysChoisi != null ? CarteSolaire.regionDuCode(i.str("region"), paysChoisi.code) : null;
            if (region != null && paysChoisi != null) z = (region.id, $"{region.nom} ({paysChoisi.nom})", region.hOptimale);
            var o = pvOrient.firstV(a0 => a0.id == i.str("orient")) ?? pvOrient [0];
            var tilt = min(max(i.num("tilt"), 0), 90);
            var f = eclInterp(tilt, pvTilts, o.f);
            var n = (pv / pu).rounded(FloatingPointRoundingRule.up);
            var pc = n * pu / 1000;
            var S = n * su;
            var prod = pc * z.h * f * pr;
            var specif = prod / pc;
            var conso = i.num("conso");
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Production annuelle estimée", value: Fmt.n(prod, 0), unit: "kWh/an", highlight: true), new KeyResult(label: "Nombre de panneaux", value: Fmt.n(n, 0), unit: "u"), new KeyResult(label: "Puissance crête installée", value: Fmt.n(pc, 2), unit: "kWc"), new KeyResult(label: "Surface de capteurs", value: Fmt.n(S, 1), unit: "m²"), new KeyResult(label: "Productible spécifique", value: Fmt.n(specif, 0), unit: "kWh/kWc/an"), new KeyResult(label: "Production moyenne journalière", value: Fmt.n(prod / 365, 1), unit: "kWh/j"), ];
            if (conso > 0) {
                r.keyResults.append(new KeyResult(label: "Production / consommation", value: Fmt.n(prod / conso * 100, 0), unit: "%"));
            }
            r.checks = [new Check(label: "Facteur d'orientation / inclinaison", computed: Fmt.n(f, 2), limit: "≥ 0,90 conseillé", status: f >= 0.9 ? Status.ok : Status.warning), ];
            r.steps = [new Step(label: "Nombre de panneaux", formula: "n = ⌈P visée / P panneau⌉", substituted: $"n = ⌈{(Fmt.n(pv, 0))} / {(Fmt.n(pu, 0))}⌉", result: $"n = {(Fmt.n(n, 0))} → Pc = {(Fmt.n(pc, 2))} kWc"), new Step(label: "Facteur d'orientation", formula: "f = table(orientation ; inclinaison)", substituted: $"{(o.label)}, {(Fmt.n(tilt, 0))}°", result: $"f = {(Fmt.n(f, 2))}"), new Step(label: "Production annuelle", formula: "E = Pc × H opt × f × PR", substituted: $"E = {(Fmt.n(pc, 2))} × {(Fmt.n(z.h, 0))} × {(Fmt.n(f, 2))} × {(Fmt.n(pr, 2))}", result: $"E = {(Fmt.n(prod, 0))} kWh/an"), ];
            r.tables = [new ResultTable(title: "Facteur d'orientation et d'inclinaison", headers: ["Orientation", .. pvTilts.map(a0 => Fmt.u(a0, "°", 0))], rows: pvOrient.map(a0 => new List<string> { a0.label }.Concat(a0.f.map(a1 => Fmt.n(a1, 2))).ToList()), highlightRow: pvOrient.firstIndex(a0 => a0.id == o.id))];
            r.notes = ["Répartition mensuelle indicative : environ 70 % de la production d'avril à septembre."];
            if (dep != null)
            {
                r.keyResults.append(new KeyResult(label: "Inclinaison optimale du département", value: Fmt.n(dep.penteOptimale, 0), unit: "°"));
                r.notes.append($"Ensoleillement de {dep.nom} : {Fmt.n(dep.hOptimale, 0)} kWh/m²/an plein sud à {Fmt.n(dep.penteOptimale, 0)}° (PVGIS, base SARAH-2, au centre du département, sans masque de relief).");
            }
            if (paysChoisi != null)
            {
            if (region != null)
            {
                r.keyResults.append(new KeyResult(label: "Inclinaison optimale de la région", value: Fmt.n(region.penteOptimale, 0), unit: "°"));
                r.notes.append($"Ensoleillement de la région ({region.nom}, {paysChoisi.nom}) : {Fmt.n(region.hOptimale, 0)} kWh/m²/an plein sud à {Fmt.n(region.penteOptimale, 0)}° (PVGIS au point de repère de la région, sans masque de relief).");
            }
            else
            {
                r.keyResults.append(new KeyResult(label: "Inclinaison optimale du pays", value: Fmt.n(paysChoisi.penteOptimale, 0), unit: "°"));
                r.notes.append($"Ensoleillement du pays ({paysChoisi.nom}) : {Fmt.n(paysChoisi.hOptimale, 0)} kWh/m²/an plein sud à {Fmt.n(paysChoisi.penteOptimale, 0)}° (PVGIS, une seule valeur pour le pays, au point {Fmt.n(paysChoisi.latPvgis, 2)}° N, {Fmt.n(paysChoisi.lonPvgis, 2)}° E, sans masque de relief) : ordre de grandeur, à reprendre avec PVGIS à l'adresse exacte.");
            }
            }
            return r;
        }
    }
    public static readonly List<(string id, string label, double z0, double zmin)> eclTerrains = [("0", "0 — mer, lac", 0.005, 1), ("II", "II — rase campagne", 0.05, 2), ("IIIa", "IIIa — campagne avec haies, bocage", 0.2, 5), ("IIIb", "IIIb — zone industrielle, urbaine dispersée", 0.5, 9), ("IV", "IV — zone urbaine dense", 1.0, 15), ];
    public static (double qp, double vm, double iv) eclQp(double z, double vb, double z0, double zmin) {
        var ze = max(z, zmin);
        var kr = 0.19 * pow(z0 / 0.05, 0.07);
        var cr = kr * log(ze / z0);
        var vm = cr * vb;
        var iv = 1 / log(ze / z0);
        return ((1 + 7 * iv) * 0.5 * 1.225 * vm * vm, vm, iv);
    }
    public sealed class MatEclairage : Calculator {
        public override string id => "ecl.mat";
        public override string title => "Mât d'éclairage au vent";
        public override Category category => Cat.eclairage;
        public override string summary => "Vérification simplifiée d'un mât tubulaire en acier encastré en pied, soumis au vent sur le fût et la lanterne.";
        public override List<string> references => ["NF EN 40-3-1 et NF EN 40-3-3 (candélabres : charges et vérification)", "NF EN 1991-1-4 et son Annexe nationale (vent : vb,0 par région, catégories de terrain)", "NF EN 1993-1-1 (résistance des sections acier, γM0 = 1,0)"];
        public override List<string> limits => ["Fût cylindrique de section constante (pour un mât conique, saisir le diamètre moyen et vérifier le pied séparément)", "Pression de pointe calculée en tête et appliquée sur toute la hauteur (conservatif) ; cs·cd = 1", "Pas de vérification dynamique (détachement tourbillonnaire), ni de la platine, des tiges d'ancrage et du massif", "Flèche limitée à 4 % de la hauteur : critère indicatif, la classe de déformation EN 40-3-3 est à fixer au marché"];
        public override List<Field> fields => [Field.number("h", "Hauteur du mât", unit: "m", 6, min: 1, step: 0.5, group: "Mât"), Field.number("d", "Diamètre extérieur du fût", unit: "mm", 114.3, min: 20, step: 1, group: "Mât"), Field.number("t", "Épaisseur du tube", unit: "mm", 4, min: 1, step: 0.5, group: "Mât"), Field.choice("acier", "Nuance d'acier", [new Choice("235", "S235"), new Choice("275", "S275"), new Choice("355", "S355")], "235", group: "Mât"), Field.number("cfm", "Coefficient de force du fût cf", unit: "", 1.0, min: 0.5, max: 2, step: 0.05, group: "Mât", help: "0,7 à 1,2 pour un cylindre selon Reynolds"), Field.number("al", "Surface au vent de la lanterne", unit: "m²", 0.15, min: 0, step: 0.01, group: "Lanterne"), Field.number("cfl", "Coefficient de force de la lanterne", unit: "", 1.0, min: 0.3, max: 2, step: 0.05, group: "Lanterne"), Field.number("ml", "Masse de la lanterne et crosse", unit: "kg", 15, min: 0, step: 1, group: "Lanterne"), Field.choice("zone", "Région de vent", [new Choice("1", "Région 1 — 22 m/s"), new Choice("2", "Région 2 — 24 m/s"), new Choice("3", "Région 3 — 26 m/s"), new Choice("4", "Région 4 — 28 m/s")], "2", group: "Vent"), Field.choice("terrain", "Catégorie de terrain", eclTerrains.map(a0 => new Choice(a0.id, a0.label)), "IIIa", group: "Vent"), ];
        public override CalcResult compute(Inputs i) {
            var H = i.num("h");
            var D = i.num("d") / 1000;
            var t = i.num("t") / 1000;
            var fy = Double(i.str("acier")) ?? 235;
            if (!((H > 0) && (D > 0) && (t > 0) && (2 * t < D))) {
                return CalcResult.failure("Hauteur, diamètre et épaisseur doivent être positifs (épaisseur < rayon).");
            }
            Dictionary<string, double> vents = new() { ["1"] = 22, ["2"] = 24, ["3"] = 26, ["4"] = 28 };
            double vb = vents.getV(i.str("zone")) ?? 24;
            var ter = eclTerrains.firstV(a0 => a0.id == i.str("terrain")) ?? eclTerrains [2];
            var (qp, vm, iv) = eclQp(z: H, vb: vb, z0: ter.z0, zmin: ter.zmin);
            var Fl = i.num("cfl") * i.num("al") * qp;
            var wm = i.num("cfm") * D * qp;
            var Fm = wm * H;
            var Mser = Fl * H + wm * H * H / 2;
            var Med = 1.5 * Mser;
            var di = D - 2 * t;
            var I = Math.PI * (pow(D, 4) - pow(di, 4)) / 64;
            var W = I / (D / 2);
            var A = Math.PI * (D * D - di * di) / 4;
            var masse = A * 7850 * H + i.num("ml");
            var Ned = 1.35 * masse * 9.81;
            var sigma = Med / W / 1e6 + Ned / A / 1e6;
            var E = 210e9;
            var fl = Fl * pow(H, 3) / (3 * E * I) + wm * pow(H, 4) / (8 * E * I);
            var flLim = 0.04 * H;
            var classeOK = D / t <= 70 * pow(235 / fy, 1);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Taux de travail en pied", value: Fmt.n(sigma / fy * 100, 0), unit: "%", highlight: true), new KeyResult(label: "Moment ELU en pied MEd", value: Fmt.n(Med / 1000, 2), unit: "kN·m"), new KeyResult(label: "Contrainte σ", value: Fmt.n(sigma, 0), unit: "MPa"), new KeyResult(label: "Flèche en tête (ELS)", value: Fmt.n(fl * 1000, 0), unit: "mm"), new KeyResult(label: "Pression dynamique de pointe qp(h)", value: Fmt.n(qp, 0), unit: "Pa"), new KeyResult(label: "Masse du mât équipé", value: Fmt.n(masse, 0), unit: "kg"), ];
            r.checks = [checkLE("Contrainte en pied σ ≤ fy / γM0", sigma, fy, unit: "MPa", decimals: 0, warnAbove: 0.9), checkLE("Flèche en tête (indicatif 4 % H)", fl * 1000, flLim * 1000, unit: "mm", decimals: 0), new Check(label: "Élancement de paroi d/t (classe 1-2 : ≤ 70 ε²)", computed: Fmt.n(D / t, 1), limit: "≤ " + Fmt.n(70 * 235 / fy, 1), status: classeOK ? Status.ok : Status.warning), ];
            r.steps = [new Step(label: "Vitesse moyenne et turbulence en tête", formula: "vm = kr × ln(z/z0) × vb ; Iv = 1 / ln(z/z0)", substituted: $"z = {(Fmt.n(max(H, ter.zmin)))} m, z0 = {(Fmt.n(ter.z0, 3))} m, vb = {(Fmt.n(vb, 0))} m/s", result: $"vm = {(Fmt.n(vm, 1))} m/s ; Iv = {(Fmt.n(iv, 3))}"), new Step(label: "Pression dynamique de pointe", formula: "qp = (1 + 7 Iv) × ½ ρ vm²", substituted: $"qp = (1 + 7 × {(Fmt.n(iv, 3))}) × 0,5 × 1,225 × {(Fmt.n(vm, 1))}²", result: $"qp = {(Fmt.n(qp, 0))} Pa"), new Step(label: "Efforts de vent", formula: "Fl = cf × Al × qp ; w = cf × D × qp", substituted: $"Fl = {(Fmt.n(i.num("cfl")))} × {(Fmt.n(i.num("al")))} × {(Fmt.n(qp, 0))} ; w = {(Fmt.n(i.num("cfm")))} × {(Fmt.n(D, 4))} × {(Fmt.n(qp, 0))}", result: $"Fl = {(Fmt.n(Fl, 0))} N ; w = {(Fmt.n(wm, 1))} N/m (Ffût = {(Fmt.n(Fm, 0))} N)"), new Step(label: "Moment ELU en pied", formula: "MEd = 1,5 × (Fl × H + w × H² / 2)", substituted: $"MEd = 1,5 × ({(Fmt.n(Fl, 0))} × {(Fmt.n(H))} + {(Fmt.n(wm, 1))} × {(Fmt.n(H))}² / 2)", result: $"MEd = {(Fmt.n(Med / 1000, 2))} kN·m"), new Step(label: "Contrainte en pied", formula: "σ = MEd / Wel + NEd / A", substituted: $"Wel = {(Fmt.n(W * 1e6, 1))} cm³ ; A = {(Fmt.n(A * 1e4, 2))} cm² ; NEd = {(Fmt.n(Ned / 1000, 2))} kN", result: $"σ = {(Fmt.n(sigma, 0))} MPa"), new Step(label: "Flèche en tête", formula: "f = Fl H³ / (3 E I) + w H⁴ / (8 E I)", substituted: $"I = {(Fmt.n(I * 1e8, 1))} cm⁴", result: $"f = {(Fmt.n(fl * 1000, 0))} mm"), ];
            r.notes = [$"Moment de service à reprendre par la platine et le massif : {(Fmt.n(Mser / 1000, 2))} kN·m (ELU : {(Fmt.n(Med / 1000, 2))} kN·m)."];
            return r;
        }
    }
}
