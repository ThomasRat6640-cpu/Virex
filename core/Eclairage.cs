// Porté depuis Sources/CalculLibre/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace CalculLibre.Core;

public static partial class EclairageModules
{
    public static List<Calculator> all => [new ProductionPV()];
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
    public static readonly List<(string id, string label, double h)> pvZones = [("nord", "Nord, Hauts-de-France, Normandie (Lille, Rouen)", 1150), ("idf", "Île-de-France, Centre, Grand Est (Paris, Orléans, Strasbourg)", 1250), ("ouest", "Bretagne, Pays de la Loire (Rennes, Nantes)", 1300), ("centre-est", "Bourgogne, Auvergne-Rhône-Alpes (Dijon, Lyon)", 1400), ("so", "Nouvelle-Aquitaine, Occitanie ouest (Bordeaux, Toulouse)", 1450), ("sud", "Provence, Languedoc, Côte d'Azur (Marseille, Montpellier, Nice)", 1700), ("corse", "Corse", 1700), ];
    public static readonly List<double> pvTilts = [0, 15, 30, 45, 60, 90];
    public static readonly List<(string id, string label, List<double> f)> pvOrient = [("s", "Sud", [0.88, 0.96, 1.00, 0.99, 0.94, 0.70]), ("seso", "Sud-Est / Sud-Ouest", [0.88, 0.93, 0.95, 0.92, 0.87, 0.65]), ("eo", "Est / Ouest", [0.88, 0.86, 0.83, 0.78, 0.72, 0.53]), ];
    public sealed class ProductionPV : Calculator {
        public override string id => "ecl.photovoltaique";
        public override string title => "Panneaux solaires photovoltaïques";
        public override Category category => Cat.eclairage;
        public override string summary => "Nombre de panneaux, surface et production annuelle estimée d'une installation photovoltaïque.";
        public override List<string> references => ["NF EN IEC 61724-1 (performance des systèmes PV, ratio de performance PR)", "Guide UTE C 15-712-1 (installations PV raccordées au réseau)", "Irradiation : ordre de grandeur PVGIS (Commission européenne, JRC)"];
        public override List<string> limits => ["Irradiation moyenne par grande zone : pour un projet, reprendre la valeur PVGIS de la commune", "Facteur d'orientation / inclinaison tiré d'une table simplifiée ; masques lointains et ombrages non pris en compte", "PR global (pertes câbles, onduleur, température, salissures) à saisir : 0,75 à 0,85 usuel"];
        public override List<Field> fields => [Field.choice("zone", "Zone géographique", pvZones.map(a0 => new Choice(a0.id, a0.label)), "idf", group: "Site"), Field.choice("orient", "Orientation", pvOrient.map(a0 => new Choice(a0.id, a0.label)), "s", group: "Site"), Field.number("tilt", "Inclinaison des panneaux", unit: "°", 30, min: 0, max: 90, step: 5, group: "Site"), Field.number("pvise", "Puissance crête visée", unit: "kWc", 3, min: 0.1, step: 0.5, group: "Installation"), Field.number("pu", "Puissance d'un panneau", unit: "Wc", 425, min: 10, step: 5, group: "Installation"), Field.number("su", "Surface d'un panneau", unit: "m²", 1.95, min: 0.1, step: 0.05, group: "Installation"), Field.number("pr", "Ratio de performance PR", unit: "", 0.8, min: 0.4, max: 1, step: 0.01, group: "Installation"), Field.number("conso", "Consommation annuelle du site", unit: "kWh/an", 4500, min: 0, step: 100, group: "Consommation", help: "0 si inconnue"), ];
        public override CalcResult compute(Inputs i) {
            var pv = i.num("pvise") * 1000;
            var pu = i.num("pu");
            var su = i.num("su");
            var pr = i.num("pr");
            if (!((pv > 0) && (pu > 0) && (su > 0) && (pr > 0))) {
                return CalcResult.failure("Puissances, surface et PR doivent être positifs.");
            }
            var z = pvZones.firstV(a0 => a0.id == i.str("zone")) ?? pvZones [1];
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
}
