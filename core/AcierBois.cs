// Porté depuis Sources/Virex/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace Virex.Core;

public static partial class AcierBoisModules
{
    public static List<Calculator> all => [new OmbrierePV()];
    public static readonly double abE = 210000.0;
    public static readonly double abG = 81000.0;
    public static readonly double abGammaM0 = 1.0, abGammaM1 = 1.0;
    public static double abInterp(double x, List<double> xs, List<double> ys) {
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
    public sealed class Profil {
        public string nom;
        public double h;
        public double b;
        public double tw;
        public double tf;
        public double r;
        public double A;
        public double G;
        public double Iy;
        public double Wel;
        public double Wpl;
        public double Iz;
        public double It;
        public double Iw;
        public Profil(string nom, double h, double b, double tw, double tf, double r, double A, double G, double Iy, double Wel, double Wpl, double Iz, double It, double Iw) {
            this.nom = nom;
            this.h = h;
            this.b = b;
            this.tw = tw;
            this.tf = tf;
            this.r = r;
            this.A = A;
            this.G = G;
            this.Iy = Iy;
            this.Wel = Wel;
            this.Wpl = Wpl;
            this.Iz = Iz;
            this.It = It;
            this.Iw = Iw;
        }
        public int classe(double fy) {
            var eps = (235 / fy).squareRoot();
            var cf = (b - tw - 2 * r) / 2 / tf;
            var cw = (h - 2 * tf - 2 * r) / tw;
            var clF = cf <= 9 * eps ? 1 : (cf <= 10 * eps ? 2 : (cf <= 14 * eps ? 3 : 4));
            var clW = cw <= 72 * eps ? 1 : (cw <= 83 * eps ? 2 : (cw <= 124 * eps ? 3 : 4));
            return max(clF, clW);
        }
        public double w(double fy) {
            return classe(fy: fy) <= 2 ? Wpl : Wel;
        }
        public double av => max(A * 100 - 2 * b * tf + (tw + 2 * r) * tf, (h - 2 * tf) * tw) / 100;
        public double mcr(double L) {
            var Lm = L * 1000;
            var EIz = abE * Iz * 1e4;
            var GIt = abG * It * 1e4;
            var zg = h / 2;
            var c1 = 1.13;
            var c2 = 0.45;
            var p = Math.PI * Math.PI * EIz / (Lm * Lm);
            var racine = (Iw * 1e6 / (Iz * 1e4) + GIt / p + pow(c2 * zg, 2)).squareRoot();
            return c1 * p * (racine - c2 * zg) / 1e6;
        }
        public (double chi, double lambda, double mcr, string courbe) chiLT(double L, double fy) {
            var m = mcr(L: L);
            var lam = (w(fy: fy) * fy / 1000 / max(m, 1e-9)).squareRoot();
            var (alpha, courbe) = h / b <= 2 ? (0.21, "a") : (0.34, "b");
            var phi = 0.5 * (1 + alpha * (lam - 0.2) + lam * lam);
            var chi = min(1, 1 / (phi + (max(phi * phi - lam * lam, 0)).squareRoot()));
            return (lam <= 0.2 ? 1 : chi, lam, m, courbe);
        }
    }
    public static readonly List<Profil> profilsIPE = [new Profil(nom: "IPE 80", h: 80, b: 46, tw: 3.8, tf: 5.2, r: 5, A: 7.64, G: 6.0, Iy: 80.1, Wel: 20.0, Wpl: 23.2, Iz: 8.49, It: 0.70, Iw: 118), new Profil(nom: "IPE 100", h: 100, b: 55, tw: 4.1, tf: 5.7, r: 7, A: 10.3, G: 8.1, Iy: 171, Wel: 34.2, Wpl: 39.4, Iz: 15.9, It: 1.20, Iw: 351), new Profil(nom: "IPE 120", h: 120, b: 64, tw: 4.4, tf: 6.3, r: 7, A: 13.2, G: 10.4, Iy: 318, Wel: 53.0, Wpl: 60.7, Iz: 27.7, It: 1.74, Iw: 890), new Profil(nom: "IPE 140", h: 140, b: 73, tw: 4.7, tf: 6.9, r: 7, A: 16.4, G: 12.9, Iy: 541, Wel: 77.3, Wpl: 88.3, Iz: 44.9, It: 2.45, Iw: 1980), new Profil(nom: "IPE 160", h: 160, b: 82, tw: 5.0, tf: 7.4, r: 9, A: 20.1, G: 15.8, Iy: 869, Wel: 109, Wpl: 124, Iz: 68.3, It: 3.60, Iw: 3960), new Profil(nom: "IPE 180", h: 180, b: 91, tw: 5.3, tf: 8.0, r: 9, A: 23.9, G: 18.8, Iy: 1317, Wel: 146, Wpl: 166, Iz: 101, It: 4.79, Iw: 7430), new Profil(nom: "IPE 200", h: 200, b: 100, tw: 5.6, tf: 8.5, r: 12, A: 28.5, G: 22.4, Iy: 1943, Wel: 194, Wpl: 221, Iz: 142, It: 6.98, Iw: 12990), new Profil(nom: "IPE 220", h: 220, b: 110, tw: 5.9, tf: 9.2, r: 12, A: 33.4, G: 26.2, Iy: 2772, Wel: 252, Wpl: 285, Iz: 205, It: 9.07, Iw: 22670), new Profil(nom: "IPE 240", h: 240, b: 120, tw: 6.2, tf: 9.8, r: 15, A: 39.1, G: 30.7, Iy: 3892, Wel: 324, Wpl: 367, Iz: 284, It: 12.9, Iw: 37390), new Profil(nom: "IPE 270", h: 270, b: 135, tw: 6.6, tf: 10.2, r: 15, A: 45.9, G: 36.1, Iy: 5790, Wel: 429, Wpl: 484, Iz: 420, It: 15.9, Iw: 70580), new Profil(nom: "IPE 300", h: 300, b: 150, tw: 7.1, tf: 10.7, r: 15, A: 53.8, G: 42.2, Iy: 8356, Wel: 557, Wpl: 628, Iz: 604, It: 20.1, Iw: 125900), new Profil(nom: "IPE 330", h: 330, b: 160, tw: 7.5, tf: 11.5, r: 18, A: 62.6, G: 49.1, Iy: 11770, Wel: 713, Wpl: 804, Iz: 788, It: 28.2, Iw: 199100), new Profil(nom: "IPE 360", h: 360, b: 170, tw: 8.0, tf: 12.7, r: 18, A: 72.7, G: 57.1, Iy: 16270, Wel: 904, Wpl: 1019, Iz: 1043, It: 37.3, Iw: 313600), new Profil(nom: "IPE 400", h: 400, b: 180, tw: 8.6, tf: 13.5, r: 21, A: 84.5, G: 66.3, Iy: 23130, Wel: 1156, Wpl: 1307, Iz: 1318, It: 51.1, Iw: 490000), new Profil(nom: "IPE 450", h: 450, b: 190, tw: 9.4, tf: 14.6, r: 21, A: 98.8, G: 77.6, Iy: 33740, Wel: 1500, Wpl: 1702, Iz: 1676, It: 66.9, Iw: 791000), new Profil(nom: "IPE 500", h: 500, b: 200, tw: 10.2, tf: 16.0, r: 21, A: 116, G: 90.7, Iy: 48200, Wel: 1928, Wpl: 2194, Iz: 2142, It: 89.3, Iw: 1249000), new Profil(nom: "IPE 550", h: 550, b: 210, tw: 11.1, tf: 17.2, r: 24, A: 134, G: 106, Iy: 67120, Wel: 2441, Wpl: 2787, Iz: 2668, It: 123, Iw: 1884000), new Profil(nom: "IPE 600", h: 600, b: 220, tw: 12.0, tf: 19.0, r: 24, A: 156, G: 122, Iy: 92080, Wel: 3069, Wpl: 3512, Iz: 3387, It: 165, Iw: 2846000), ];
    public static readonly List<Profil> profilsHEA = [new Profil(nom: "HEA 100", h: 96, b: 100, tw: 5, tf: 8, r: 12, A: 21.2, G: 16.7, Iy: 349, Wel: 72.8, Wpl: 83.0, Iz: 134, It: 5.24, Iw: 2580), new Profil(nom: "HEA 120", h: 114, b: 120, tw: 5, tf: 8, r: 12, A: 25.3, G: 19.9, Iy: 606, Wel: 106, Wpl: 119, Iz: 231, It: 5.99, Iw: 6470), new Profil(nom: "HEA 140", h: 133, b: 140, tw: 5.5, tf: 8.5, r: 12, A: 31.4, G: 24.7, Iy: 1033, Wel: 155, Wpl: 173, Iz: 389, It: 8.13, Iw: 15060), new Profil(nom: "HEA 160", h: 152, b: 160, tw: 6, tf: 9, r: 15, A: 38.8, G: 30.4, Iy: 1673, Wel: 220, Wpl: 245, Iz: 616, It: 12.2, Iw: 31410), new Profil(nom: "HEA 180", h: 171, b: 180, tw: 6, tf: 9.5, r: 15, A: 45.3, G: 35.5, Iy: 2510, Wel: 294, Wpl: 325, Iz: 925, It: 14.8, Iw: 60210), new Profil(nom: "HEA 200", h: 190, b: 200, tw: 6.5, tf: 10, r: 18, A: 53.8, G: 42.3, Iy: 3692, Wel: 389, Wpl: 430, Iz: 1336, It: 21.0, Iw: 108000), new Profil(nom: "HEA 220", h: 210, b: 220, tw: 7, tf: 11, r: 18, A: 64.3, G: 50.5, Iy: 5410, Wel: 515, Wpl: 568, Iz: 1955, It: 28.5, Iw: 193300), new Profil(nom: "HEA 240", h: 230, b: 240, tw: 7.5, tf: 12, r: 21, A: 76.8, G: 60.3, Iy: 7763, Wel: 675, Wpl: 745, Iz: 2769, It: 41.6, Iw: 328500), new Profil(nom: "HEA 260", h: 250, b: 260, tw: 7.5, tf: 12.5, r: 24, A: 86.8, G: 68.2, Iy: 10450, Wel: 836, Wpl: 920, Iz: 3668, It: 52.4, Iw: 516400), new Profil(nom: "HEA 280", h: 270, b: 280, tw: 8, tf: 13, r: 24, A: 97.3, G: 76.4, Iy: 13670, Wel: 1013, Wpl: 1112, Iz: 4763, It: 62.1, Iw: 785400), new Profil(nom: "HEA 300", h: 290, b: 300, tw: 8.5, tf: 14, r: 27, A: 112.5, G: 88.3, Iy: 18260, Wel: 1260, Wpl: 1383, Iz: 6310, It: 85.2, Iw: 1200000), new Profil(nom: "HEA 320", h: 310, b: 300, tw: 9, tf: 15.5, r: 27, A: 124.4, G: 97.6, Iy: 22930, Wel: 1479, Wpl: 1628, Iz: 6985, It: 108, Iw: 1512000), new Profil(nom: "HEA 340", h: 330, b: 300, tw: 9.5, tf: 16.5, r: 27, A: 133.5, G: 105, Iy: 27690, Wel: 1678, Wpl: 1850, Iz: 7436, It: 127, Iw: 1824000), new Profil(nom: "HEA 360", h: 350, b: 300, tw: 10, tf: 17.5, r: 27, A: 142.8, G: 112, Iy: 33090, Wel: 1891, Wpl: 2088, Iz: 7887, It: 149, Iw: 2177000), new Profil(nom: "HEA 400", h: 390, b: 300, tw: 11, tf: 19, r: 27, A: 159.0, G: 125, Iy: 45070, Wel: 2311, Wpl: 2562, Iz: 8564, It: 189, Iw: 2942000), new Profil(nom: "HEA 450", h: 440, b: 300, tw: 11.5, tf: 21, r: 27, A: 178.0, G: 140, Iy: 63720, Wel: 2896, Wpl: 3216, Iz: 9465, It: 244, Iw: 4148000), new Profil(nom: "HEA 500", h: 490, b: 300, tw: 12, tf: 23, r: 27, A: 197.5, G: 155, Iy: 86970, Wel: 3550, Wpl: 3949, Iz: 10370, It: 309, Iw: 5643000), ];
    public static readonly List<Profil> tousProfils = [.. profilsIPE, .. profilsHEA];
    public static readonly List<Choice> choixNuances = [new Choice("235", "S235"), new Choice("275", "S275"), new Choice("355", "S355")];
    public static readonly List<(string id, double sk, string lettre)> neigeRegions = [("A1", 0.45, "A"), ("A2", 0.45, "A"), ("B1", 0.55, "B"), ("B2", 0.55, "B"), ("C1", 0.65, "C"), ("C2", 0.65, "C"), ("D", 0.90, "D"), ("E", 1.40, "E"), ];
    public static double deltaNeige(double alt, bool regionE) {
        if (alt <= 200) {
            return 0;
        }
        if (regionE) {
            if (alt <= 500) {
                return 0.15 * alt / 100 - 0.30;
            }
            if (alt <= 1000) {
                return 0.35 * alt / 100 - 1.30;
            }
            return 0.70 * min(alt, 2000) / 100 - 4.80;
        }
        if (alt <= 500) {
            return alt / 1000 - 0.20;
        }
        if (alt <= 1000) {
            return 1.5 * alt / 1000 - 0.45;
        }
        return 3.5 * min(alt, 2000) / 1000 - 2.45;
    }
    public static double sk(string region, double alt) {
        var r = neigeRegions.firstV(a0 => a0.id == region) ?? neigeRegions [1];
        return r.sk + deltaNeige(alt, regionE: r.lettre == "E");
    }
    public static double mu1(double pente) {
        if (pente <= 30) {
            return 0.8;
        }
        if (pente < 60) {
            return 0.8 * (60 - pente) / 30;
        }
        return 0;
    }
    public static readonly List<Choice> choixNeige = neigeRegions.map(a0 => new Choice(a0.id, $"Région {(a0.id)} — sk = {(Fmt.n(a0.sk, 2))} kN/m²"));
    public static readonly List<(string id, string label, double z0, double zmin)> abTerrains = [("0", "0 — mer, lac", 0.005, 1), ("II", "II — rase campagne", 0.05, 2), ("IIIa", "IIIa — bocage, campagne avec haies", 0.2, 5), ("IIIb", "IIIb — zone industrielle, urbaine dispersée", 0.5, 9), ("IV", "IV — zone urbaine dense", 1.0, 15), ];
    public static double abQp(double z, double vb, string terrain) {
        var t = abTerrains.firstV(a0 => a0.id == terrain) ?? abTerrains [2];
        var ze = max(z, t.zmin);
        var kr = 0.19 * pow(t.z0 / 0.05, 0.07);
        var vm = kr * log(ze / t.z0) * vb;
        var iv = 1 / log(ze / t.z0);
        return (1 + 7 * iv) * 0.5 * 1.225 * vm * vm / 1000;
    }
    public sealed class OmbrierePV : Calculator {
        public override string id => "ab.ombriere-pv";
        public override string title => "Ombrière photovoltaïque de parking";
        public override Category category => Cat.eclairage;
        public override string summary => "Prédimensionnement d'un portique d'ombrière à poteau unique et poutre en console, sous neige et vent.";
        public override List<string> references => ["NF EN 1991-1-3 et AN France (neige : régions, altitude, μ1)", "NF EN 1991-1-4 et AN France § 7.3 (toitures isolées à un versant, coefficients de force cf, φ = 0)", "NF EN 1993-1-1 (résistance des sections, flambement § 6.3.1)", "NF EN 1990 (combinaisons ELU)"];
        public override List<string> limits => ["Prédimensionnement : poteau encastré en pied, console encastrée en tête, efforts par portique selon l'entraxe", "Ombrière vide en dessous (φ = 0) ; véhicules stationnés → majoration à étudier", "Interaction N-M simplifiée N/(χ Npl) + M/Mpl ≤ 1, sans déversement ; assemblages, platine et fondations non vérifiés", "Flèche en bout de console limitée à L/150 (indicatif)"];
        public override List<Field> fields => [Field.number("hp", "Hauteur du poteau", unit: "m", 3, min: 1, step: 0.1, group: "Géométrie"), Field.number("lc", "Porte-à-faux de la console", unit: "m", 5, min: 0.5, step: 0.25, group: "Géométrie"), Field.number("e", "Entraxe des portiques", unit: "m", 5, min: 0.5, step: 0.25, group: "Géométrie"), Field.number("pente", "Pente des panneaux", unit: "°", 7, min: 0, max: 30, step: 1, group: "Géométrie"), Field.number("g", "Poids panneaux + pannes", unit: "kN/m²", 0.2, min: 0, step: 0.05, group: "Charges"), Field.choice("neige", "Région de neige", choixNeige, "A2", group: "Charges"), Field.number("alt", "Altitude", unit: "m", 100, min: 0, max: 2000, step: 50, group: "Charges"), Field.choice("vent", "Région de vent", [new Choice("1", "Région 1 — 22 m/s"), new Choice("2", "Région 2 — 24 m/s"), new Choice("3", "Région 3 — 26 m/s"), new Choice("4", "Région 4 — 28 m/s")], "2", group: "Charges"), Field.choice("terrain", "Catégorie de terrain", abTerrains.map(a0 => new Choice(a0.id, a0.label)), "IIIa", group: "Charges"), Field.choice("nuance", "Nuance d'acier", choixNuances, "275", group: "Acier"), Field.number("places", "Places par rangée", unit: "u", 20, min: 1, step: 1, group: "Parking", help: "Places de 2,5 × 5 m côte à côte sous la console ; un portique toutes les deux places avec l'entraxe de 5 m."), Field.number("rangees", "Nombre de rangées d'ombrières", unit: "u", 1, min: 1, max: 100, step: 1, group: "Parking", help: "Rangées de places parallèles, chacune sous sa propre ombrière, séparées par une allée de circulation de 6 m."), .. ChampsPV];
        /// Champs repris du calculateur photovoltaïque (lieu, orientation, panneaux), pour la production de l'ombrière.
        /// Places de parking (largeur d'une place, m).
        public const double LargeurPlace = 2.5;

        /// Panneaux posés sur l'ombrière d'un parking : file de places côte à côte, couverte sur la profondeur de la console.
        /// Le nombre de panneaux sort de la géométrie (longueur des places × porte-à-faux) ; la production vient du calcul photovoltaïque.
        public static (int portiques, int colonnes, int rangees, int panneaux) PoseParking(int places, double lc, double e, double pente, double surfacePanneau)
        {
            double longueur = places * LargeurPlace;
            int portiques = (int)Math.Ceiling(longueur / e) + 1;
            double l = 1.13, h = surfacePanneau / l, jeu = 0.02;
            double rampant = lc / Math.Cos(pente * Math.PI / 180);
            int colonnes = Math.Max(0, (int)Math.Floor((longueur + jeu) / (l + jeu)));
            int rangees = Math.Max(0, (int)Math.Floor((rampant + jeu) / (h + jeu)));
            return (portiques, colonnes, rangees, colonnes * rangees);
        }

        static void Parking(Inputs i, CalcResult r, double lc, double e, double pente)
        {
            int places = (int)Math.Max(1, Math.Round(i.num("places")));
            double pu = i.num("pu"), su = i.num("su");
            if (!(pu > 0 && su > 0)) return;
            int files = (int)Math.Clamp(Math.Round(i.num("rangees")), 1, 100);   // rangées d'ombrières (files de places)
            var (parFile, colonnes, rangees, parOmbriere) = PoseParking(places, lc, e, pente, su);
            int portiques = parFile * files, n = parOmbriere * files;
            r.keyResults.append(new KeyResult(label: "Places de parking couvertes", value: Fmt.n(places * files, 0), unit: files > 1 ? $"u — {files} rangées de {places} places ({Fmt.n(places * LargeurPlace, 1)} m)" : $"u — {Fmt.n(places * LargeurPlace, 1)} m de long"));
            r.keyResults.append(new KeyResult(label: "Nombre de portiques", value: Fmt.n(portiques, 0), unit: files > 1 ? $"u — {parFile} par rangée" : "u"));
            r.keyResults.append(new KeyResult(label: "Nombre de panneaux", value: Fmt.n(n, 0), unit: $"u — {colonnes} × {rangees} par ombrière" + (files > 1 ? $", {files} ombrières" : "")));
            if (n == 0) { r.notes.append("Aucun panneau ne tient sur la console : allonger le porte-à-faux."); return; }
            // Production : même calcul que le calculateur photovoltaïque (lieu, orientation, inclinaison = pente de l'ombrière)
            var pv = new EclairageModules.ProductionPV();
            var v = pv.defaults;
            foreach (var id in new[] { "dep", "region", "zone", "orient", "pu", "su", "pr" }) if (i.values.TryGetValue(id, out var x)) v[id] = x;
            v["tilt"] = Value.number(pente);
            v["pvise"] = Value.number((n - 0.5) * pu / 1000);   // le calcul PV arrondit au panneau supérieur : il retrouve n
            v["conso"] = Value.number(0);
            var rp = pv.compute(new Inputs(v, pv.fields));
            foreach (var label in new[] { "Puissance crête installée", "Production annuelle estimée" })
                if (rp.keyResults.FirstOrDefault(k => k.label == label) is { } k) r.keyResults.append(new KeyResult(label: label, value: k.value, unit: k.unit, highlight: label.StartsWith("Production")));
            r.checks.append(rp.checks.FirstOrDefault(c => c.label.StartsWith("Facteur d'orientation")) is { } c ? c : new Check(label: "Production", computed: "—", limit: "", status: Status.info));
            r.notes.append($"Parking : {files} rangée(s) de {places} places de {Fmt.n(LargeurPlace, 1)} m" + (files > 1 ? ", séparées par une allée de 6 m" : "") + $", couvertes par {portiques} portiques ; panneaux en portrait, {colonnes} par rangée de panneaux et {rangees} rangée(s) de panneaux sur chaque console de {Fmt.n(lc, 2)} m.");
            r.notes.append("Production : calcul du photovoltaïque avec l'inclinaison des panneaux égale à la pente de l'ombrière (souvent faible : production un peu réduite, mais moins de prise au vent).");
            foreach (var note in rp.notes.Where(t => t.StartsWith("Ensoleillement"))) r.notes.append(note);
        }

        static List<Field> ChampsPV => new EclairageModules.ProductionPV().fields.Where(f => f.id is "dep" or "region" or "zone" or "orient" or "pu" or "su" or "pr").ToList();
        public override bool isVisible(Field field, Inputs i) => field.id switch { "zone" => i.str("dep").Length == 0, "region" => i.str("dep").StartsWith("pays:"), _ => true };
        public override CalcResult compute(Inputs i) {
            var hp = i.num("hp");
            var lc = i.num("lc");
            var e = i.num("e");
            var pente = i.num("pente");
            var g = i.num("g");
            var fy = Double(i.str("nuance")) ?? 275;
            if (!((hp > 0) && (lc > 0) && (e > 0) && (g >= 0))) {
                return CalcResult.failure("Dimensions et charges doivent être positives.");
            }
            Dictionary<string, double> vents = new() { ["1"] = 22, ["2"] = 24, ["3"] = 26, ["4"] = 28 };
            double vb = vents.getV(i.str("vent")) ?? 24;
            var skv = sk(i.str("neige"), alt: i.num("alt"));
            var s = mu1(pente) * skv;
            var ztop = hp + lc * sin(pente * Math.PI / 180);
            var qp = abQp(z: ztop, vb: vb, terrain: i.str("terrain"));
            List<double> alphas = [0, 5, 10, 15, 20, 25, 30];
            var cfPlus = abInterp(pente, alphas, [0.2, 0.4, 0.5, 0.7, 0.8, 1.0, 1.2]);
            var cfMoins = abInterp(pente, alphas, [- 0.5, - 0.7, - 0.9, - 1.0, - 1.1, - 1.3, - 1.4]);
            var wPlus = cfPlus * qp;
            var wMoins = cfMoins * qp;
            var cosA = cos(pente * Math.PI / 180);
            var pDown = max(1.35 * g + 1.5 * s + 1.5 * 0.6 * wPlus, 1.35 * g + 1.5 * wPlus + 1.5 * 0.5 * s);
            var pUp = 1.0 * g + 1.5 * wMoins;
            var pDownS = g + s;
            double momentConsole(double p, double pp, double f) {
                return (p * e + f * pp) * lc * lc / 2;
            }
            (double med, double mrd, double fl, bool ok) verifPoutre(Profil pr) {
                var pp = pr.G * 9.81 / 1000;
                var med = max(momentConsole(pDown, pp: pp, f: 1.35), abs(momentConsole(pUp, pp: pp, f: 1.0)));
                var mrd = pr.w(fy: fy) * fy / abGammaM0 / 1000;
                var q = (pDownS * e + pp) / cosA;
                var fl = q * pow(lc * 1000, 4) / (8 * abE * pr.Iy * 1e4);
                return (med, mrd, fl, med <= mrd && fl <= lc * 1000.0 / 150 && pr.classe(fy: fy) <= 3);
            }
            if (!((profilsIPE.first(a0 => verifPoutre(a0).ok)) is {} poutre)) {
                return CalcResult.failure("Aucun IPE ne convient pour la console : réduire le porte-à-faux ou l'entraxe.");
            }
            var vp = verifPoutre(poutre);
            var ppPoutre = poutre.G * 9.81 / 1000;
            var ned = 1.35 * g * e * lc + 1.5 * s * e * lc + 1.35 * ppPoutre * lc;
            var medPot = vp.med;
            (double taux, double chi, bool ok) verifPoteau(Profil pr) {
                var npl = pr.A * 100 * fy / 1000;
                var lcr = 2 * hp * 1000;
                var iy = (pr.Iy / pr.A).squareRoot() * 10;
                var lam = lcr / iy / (93.9 * (235 / fy).squareRoot());
                var alpha = pr.h / pr.b > 1.2 ? 0.21 : 0.34;
                var phi = 0.5 * (1 + alpha * (lam - 0.2) + lam * lam);
                var chi = min(1, 1 / (phi + max(phi * phi - lam * lam, 0).squareRoot()));
                var mrd = pr.w(fy: fy) * fy / 1000;
                var taux = ned / (chi * npl) + medPot / mrd;
                return (taux, chi, taux <= 1 && pr.classe(fy: fy) <= 3);
            }
            if (!((profilsHEA.first(a0 => verifPoteau(a0).ok)) is {} poteau)) {
                return CalcResult.failure("Aucun HEA du catalogue ne convient pour le poteau.");
            }
            var vpo = verifPoteau(poteau);
            var surface = e * lc;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Poteau", value: poteau.nom, unit: $"{(i.choiceLabel("nuance"))} — taux {(Fmt.n(vpo.taux * 100, 0))} %", highlight: true), new KeyResult(label: "Poutre console", value: poutre.nom, unit: $"taux {(Fmt.n(vp.med / vp.mrd * 100, 0))} %", highlight: true), new KeyResult(label: "Charge de neige s", value: Fmt.n(s, 2), unit: "kN/m²"), new KeyResult(label: "Pression de pointe qp", value: Fmt.n(qp, 2), unit: "kN/m²"), new KeyResult(label: "Moment d'encastrement ELU", value: Fmt.n(vp.med, 1), unit: "kN·m"), new KeyResult(label: "Surface couverte par portique", value: Fmt.n(surface, 1), unit: "m²"), ];
            r.checks = [checkLE("Console : MEd ≤ Mc,Rd", vp.med, vp.mrd, unit: "kN·m", decimals: 1), checkLE("Console : flèche ≤ L/150", vp.fl, lc * 1000.0 / 150, unit: "mm", decimals: 0), checkLE("Poteau : N/(χ Npl) + M/Mpl", vpo.taux, 1, decimals: 2), ];
            if (pUp < 0) {
                r.notes.append($"Soulèvement au vent : charge nette {(Fmt.n(pUp, 2))} kN/m² ; le massif doit reprendre un moment de {(Fmt.n(abs(momentConsole(pUp, pp: ppPoutre, f: 1)), 1))} kN·m vers le haut.");
            }
            r.steps = [new Step(label: "Neige", formula: "s = μ1 × (sk + Δs)", substituted: $"s = {(Fmt.n(mu1(pente), 2))} × {(Fmt.n(skv, 2))}", result: $"s = {(Fmt.n(s, 2))} kN/m²"), new Step(label: "Vent", formula: "w = cf × qp(z)", substituted: $"z = {(Fmt.n(ztop, 2))} m ; qp = {(Fmt.n(qp, 3))} kN/m² ; cf = +{(Fmt.n(cfPlus, 2))} / {(Fmt.n(cfMoins, 2))}", result: $"w = +{(Fmt.n(wPlus, 2))} / {(Fmt.n(wMoins, 2))} kN/m²"), new Step(label: "Charge ELU descendante", formula: "max(1,35G + 1,5S + 0,9W+ ; 1,35G + 1,5W+ + 0,75S)", substituted: $"G = {(Fmt.n(g, 2))} ; S = {(Fmt.n(s, 2))} ; W+ = {(Fmt.n(wPlus, 2))}", result: $"p = {(Fmt.n(pDown, 2))} kN/m² ; soulèvement G + 1,5W− = {(Fmt.n(pUp, 2))} kN/m²"), new Step(label: "Moment d'encastrement de la console", formula: "MEd = (p × e + 1,35 pp) × Lc² / 2", substituted: $"MEd = ({(Fmt.n(pDown, 2))} × {(Fmt.n(e))} + 1,35 × {(Fmt.n(ppPoutre, 2))}) × {(Fmt.n(lc))}² / 2", result: $"MEd = {(Fmt.n(vp.med, 1))} kN·m"), new Step(label: $"Poteau (Lcr = 2 H, χ = {(Fmt.n(vpo.chi, 3))})", formula: "NEd / (χ Npl,Rd) + MEd / Mpl,Rd ≤ 1", substituted: $"NEd = {(Fmt.n(ned, 1))} kN ; MEd = {(Fmt.n(medPot, 1))} kN·m", result: $"{(Fmt.n(vpo.taux, 2))}"), ];
            r.notes.append($"Puissance PV indicative par portique : {(Fmt.n(surface * 0.21, 1))} kWc (≈ 210 Wc/m²).");
            Parking(i, r, lc, e, pente);
            return r;
        }
    }
    public static readonly List<(string id, string label, double q)> gcCharges = [("A", "Logement (cat. A) — 0,6 kN/m", 0.6), ("B", "Bureaux, ERP, locaux publics (cat. B, C1–C4, D) — 1,0 kN/m", 1.0), ("C5", "Lieux de foule (cat. C5) — 3,0 kN/m", 3.0), ];
    public sealed class BoisClasse {
        public string id;
        public double fmk;
        public double fvk;
        public double e0;
        public double rhok;
        public double rhom;
        public bool lamelle;
        public BoisClasse(string id, double fmk, double fvk, double e0, double rhok, double rhom, bool lamelle) {
            this.id = id;
            this.fmk = fmk;
            this.fvk = fvk;
            this.e0 = e0;
            this.rhok = rhok;
            this.rhom = rhom;
            this.lamelle = lamelle;
        }
    }
    public static readonly List<BoisClasse> boisClasses = [new BoisClasse(id: "C18", fmk: 18, fvk: 3.4, e0: 9000, rhok: 320, rhom: 380, lamelle: false), new BoisClasse(id: "C24", fmk: 24, fvk: 4.0, e0: 11000, rhok: 350, rhom: 420, lamelle: false), new BoisClasse(id: "C30", fmk: 30, fvk: 4.0, e0: 12000, rhok: 380, rhom: 460, lamelle: false), new BoisClasse(id: "GL24h", fmk: 24, fvk: 3.5, e0: 11500, rhok: 385, rhom: 420, lamelle: true), new BoisClasse(id: "GL28h", fmk: 28, fvk: 3.5, e0: 12600, rhok: 425, rhom: 460, lamelle: true), new BoisClasse(id: "GL32h", fmk: 32, fvk: 3.5, e0: 14200, rhok: 440, rhom: 490, lamelle: true), ];
    public static readonly List<Choice> choixBois = boisClasses.map(a0 => new Choice(a0.id, a0.id));
    public static BoisClasse bois(string id) {
        return boisClasses.first(a0 => a0.id == id) ?? boisClasses [1];
    }
    public static readonly Dictionary<int, List<double>> kmodTable = new() { [1] = [0.6, 0.7, 0.8, 0.9, 1.1], [2] = [0.6, 0.7, 0.8, 0.9, 1.1], [3] = [0.5, 0.55, 0.65, 0.7, 0.9] };
    public static readonly Dictionary<int, double> kdefTable = new() { [1] = 0.6, [2] = 0.8, [3] = 2.0 };
    public static readonly List<Choice> choixCS = [new Choice("1", "Classe 1 — intérieur chauffé"), new Choice("2", "Classe 2 — abrité, non chauffé"), new Choice("3", "Classe 3 — extérieur")];
    public sealed class VerifBois {
        public double sigma = 0.0, fmd = 0.0, tau = 0.0, fvd = 0.0, wInst = 0.0, wFin = 0.0, limInst = 0.0, limFin = 0.0;
        public double kmod = 0.0, kh = 1.0; public string combo = ""; public double qG = 0.0, qV = 0.0, med = 0.0, ved = 0.0;
        public double tauxMax => max(sigma / fmd, tau / fvd, wInst / limInst, wFin / limFin);
        public VerifBois() {
        }
    }
    public static VerifBois verifierBois(BoisClasse c, double b, double h, double L, double gk, double vk, int cs, int dureeV, double psi2, double limInst, double limFin) {
        var v = new VerifBois();
        var km = kmodTable.get(cs) ?? [0.6, 0.7, 0.8, 0.9, 1.1];
        var gM = c.lamelle ? 1.25 : 1.3;
        v.kh = c.lamelle ? min(pow(600 / h, 0.1), 1.1) : (h < 150 ? min(pow(150 / h, 0.2), 1.3) : 1);
        if (h >= 600 && c.lamelle) {
            v.kh = 1;
        }
        var q1 = 1.35 * gk;
        var q2 = 1.35 * gk + 1.5 * vk;
        var r1 = q1 / km [0];
        var r2 = q2 / km [dureeV];
        var (qd, kmod, combo) = r1 >= r2 ? (q1, km [0], "1,35 G (permanent)") : (q2, km [dureeV], "1,35 G + 1,5 V");
        v.kmod = kmod;
        v.combo = combo;
        v.qG = gk;
        v.qV = vk;
        var W = b * h * h / 6;
        v.med = qd * L * L / 8;
        v.ved = qd * L / 2;
        v.sigma = v.med * 1e6 / W;
        v.fmd = kmod * v.kh * c.fmk / gM;
        v.tau = 1.5 * v.ved * 1000 / (0.67 * b * h);
        v.fvd = kmod * c.fvk / gM;
        var I = b * pow(h, 3) / 12;
        var Lmm = L * 1000;
        var wG = 5 * gk * pow(Lmm, 4) / (384 * c.e0 * I);
        var wV = 5 * vk * pow(Lmm, 4) / (384 * c.e0 * I);
        var kdef = kdefTable.getV(cs) ?? 0.6;
        v.wInst = wV;
        v.wFin = wG * (1 + kdef) + wV * (1 + psi2 * kdef);
        v.limInst = Lmm / limInst;
        v.limFin = Lmm / limFin;
        return v;
    }
    public static List<Check> checksBois(VerifBois v, string instLabel, string finLabel) {
        return [checkLE("Flexion σm,d ≤ fm,d", v.sigma, v.fmd, unit: "MPa", decimals: 2), checkLE("Cisaillement τd ≤ fv,d (kcr = 0,67)", v.tau, v.fvd, unit: "MPa", decimals: 2), checkLE($"Flèche instantanée sous V ≤ {(instLabel)}", v.wInst, v.limInst, unit: "mm", decimals: 1), checkLE($"Flèche finale ≤ {(finLabel)}", v.wFin, v.limFin, unit: "mm", decimals: 1)];
    }
    public static List<Step> stepsBois(VerifBois v, BoisClasse c, double b, double h, double L, int cs) {
        var gM = c.lamelle ? 1.25 : 1.3;
        return [new Step(label: $"Combinaison déterminante : {(v.combo)}", formula: "qd ; MEd = qd L² / 8 ; VEd = qd L / 2", substituted: $"gk = {(Fmt.n(v.qG, 3))} kN/m ; vk = {(Fmt.n(v.qV, 3))} kN/m ; L = {(Fmt.n(L))} m", result: $"MEd = {(Fmt.n(v.med, 2))} kN·m ; VEd = {(Fmt.n(v.ved, 2))} kN"), new Step(label: "Résistance de calcul en flexion", formula: "fm,d = kmod × kh × fm,k / γM", substituted: $"fm,d = {(Fmt.n(v.kmod, 2))} × {(Fmt.n(v.kh, 3))} × {(Fmt.n(c.fmk, 0))} / {(Fmt.n(gM, 2))}", result: $"fm,d = {(Fmt.n(v.fmd, 2))} MPa"), new Step(label: "Contrainte de flexion", formula: "σm,d = 6 MEd / (b h²)", substituted: $"σm,d = 6 × {(Fmt.n(v.med * 1e6, 0))} / ({(Fmt.n(b, 0))} × {(Fmt.n(h, 0))}²)", result: $"σm,d = {(Fmt.n(v.sigma, 2))} MPa"), new Step(label: "Cisaillement", formula: "τd = 1,5 VEd / (kcr b h) ; fv,d = kmod fv,k / γM", substituted: $"τd = 1,5 × {(Fmt.n(v.ved * 1000, 0))} / (0,67 × {(Fmt.n(b, 0))} × {(Fmt.n(h, 0))})", result: $"τd = {(Fmt.n(v.tau, 2))} MPa ; fv,d = {(Fmt.n(v.fvd, 2))} MPa"), new Step(label: $"Flèches (classe de service {(cs)}, kdef = {(Fmt.n(kdefTable.getV(cs) ?? 0.6, 1))})", formula: "winst = 5 q L⁴ / (384 E0,mean I) ; wfin = wG (1 + kdef) + wV (1 + ψ2 kdef)", substituted: $"E0,mean = {(Fmt.n(c.e0, 0))} MPa ; I = {(Fmt.n(b * pow(h, 3) / 12 / 1e4, 0))} cm⁴", result: $"winst,V = {(Fmt.n(v.wInst, 1))} mm ; wfin = {(Fmt.n(v.wFin, 1))} mm"), ];
    }
}
