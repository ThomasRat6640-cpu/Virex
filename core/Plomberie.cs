// Porté depuis Sources/Virex/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace Virex.Core;

public static partial class PlomberieModules
{
    public static List<Calculator> all => [new AlimentationEau(), new BouclageECS(), new PerteChargeTroncon(), new PertesSingulieres(), new ProductionECS()];
    public sealed class Tube {
        public string label;
        public double di;
        public Tube(string label, double di) {
            this.label = label;
            this.di = di;
        }
    }
    public static readonly List<Tube> tubesCuivre = [new Tube(label: "12 × 1", di: 10), new Tube(label: "14 × 1", di: 12), new Tube(label: "16 × 1", di: 14), new Tube(label: "18 × 1", di: 16), new Tube(label: "22 × 1", di: 20), new Tube(label: "28 × 1", di: 26), new Tube(label: "35 × 1,2", di: 32.6), new Tube(label: "42 × 1,5", di: 39), new Tube(label: "54 × 2", di: 50), ];
    public static readonly List<Tube> tubesPER = [new Tube(label: "12 × 1,1", di: 9.8), new Tube(label: "16 × 1,5", di: 13), new Tube(label: "20 × 1,9", di: 16.2), new Tube(label: "25 × 2,3", di: 20.4), new Tube(label: "32 × 2,9", di: 26.2), ];
    public static readonly List<Tube> tubesMulti = [new Tube(label: "14 × 2", di: 10), new Tube(label: "16 × 2", di: 12), new Tube(label: "20 × 2", di: 16), new Tube(label: "26 × 3", di: 20), new Tube(label: "32 × 3", di: 26), new Tube(label: "40 × 3,5", di: 33), new Tube(label: "50 × 4", di: 42), new Tube(label: "63 × 4,5", di: 54), ];
    public static List<Tube> serie(string materiau) {
        switch (materiau) {
          case "per":
            return tubesPER;
          case "multi":
            return tubesMulti;
          default:
            return tubesCuivre;
        }
    }
    public static readonly Field champMateriau = Field.choice("materiau", "Matériau du tube", [new Choice("cuivre", "Cuivre (NF EN 1057)"), new Choice("per", "PER (NF EN ISO 15875)"), new Choice("multi", "Multicouche (NF EN ISO 21003)")], "cuivre", group: "Réseau");
    public static readonly double rugositeLisse = 0.01e-3;
    public static double darcyF(double re, double relRough) {
        if (re <= 0) {
            return 0;
        }
        if (re < 2300) {
            return 64 / re;
        }
        var f = 0.02;
        for (int _k = 0; _k < 60; _k++) {
            var rhs = - 2 * log10(relRough / 3.7 + 2.51 / (re * f.squareRoot()));
            if (!(rhs.isFinite() && (rhs != 0))) {
                break;
            }
            var fn = 1 / (rhs * rhs);
            if (abs(fn - f) < 1e-10) {
                f = fn;
                break;
            }
            f = fn;
        }
        return f;
    }
    public static (double v, double re, double f, double j) enCharge(double q, double diMm, double k = 0.01e-3, double nu = 1.3e-6) {
        var d = diMm / 1000;
        if (!(d > 0)) {
            return (0, 0, 0, 0);
        }
        var a = Math.PI * d * d / 4;
        var v = q / a;
        var re = abs(v) * d / nu;
        var f = darcyF(re: re, relRough: k / d);
        var j = f * v * v / (2 * 9.81 * d);
        return (v, re, f, j);
    }
    public static double flamant(double v, double diMm, double b) {
        var d = diMm / 1000;
        if (!((d > 0) && (v > 0))) {
            return 0;
        }
        return 4 * b * pow(v, 1.75) / pow(d, 1.25);
    }
    public static readonly List<(double ext, string dn, double primaire, double secondaire)> chutesEN = [(63, "DN 60", 0.5, 0.7), (75, "DN 70", 1.5, 2.0), (90, "DN 80", 2.0, 2.6), (100, "DN 100", 4.0, 5.6), (110, "DN 100", 4.0, 5.6), (125, "DN 125", 5.8, 7.6), (160, "DN 150", 9.5, 12.4), (200, "DN 200", 16.0, 21.0), ];
    public static double capaciteChute(double extMm, bool secondaire) {
        if (!((chutesEN.lastV(a0 => a0.ext <= extMm + 0.1)) is {} c)) {
            return 0;
        }
        return secondaire ? c.secondaire : c.primaire;
    }
    public static string dnEN(double extMm) {
        return chutesEN.lastV(a0 => a0.ext <= extMm + 0.1)?.dn ?? "-";
    }
    public sealed class AlimentationEau : Calculator {
        public override string id => "plomb.alimentation";
        public override string title => "Alimentation eau froide / eau chaude";
        public override Category category => Cat.plomberie;
        public override string summary => "Débit probable d'une antenne ou d'une colonne par les débits de base et le coefficient de simultanéité du DTU 60.11, puis diamètre et perte de charge.";
        public override List<string> references => ["NF DTU 60.11 P1-1 (2013) § 4 - débits de base des appareils et coefficient de simultanéité", "NF DTU 60.11 P1-1 § 5 - vitesses admissibles et calcul des diamètres", "NF EN 806-3 (méthode simplifiée de dimensionnement)", "Colebrook-White pour la perte de charge linéique"];
        public override List<string> limits => ["Coefficient y = 0,8/√(x−1) : formule du DTU, valable pour les appareils d'usage domestique ; le DTU prévoit une majoration pour les petites installations (moins de 5 appareils) et un traitement à part des robinets de chasse et appareils à usage simultané (collectivités, douches collectives).", "Le débit probable est borné au débit de base le plus élevé de l'antenne (jamais moins qu'un appareil seul).", "Pertes de charge singulières prises en compte par un pourcentage forfaitaire.", "Eau à 10 °C (ν = 1,3·10⁻⁶ m²/s), tubes lisses neufs (k = 0,01 mm)."];
        public static readonly List<(string id, string label, double qEF, double qECS)> appareils = [("evier", "Évier", 0.20, 0.20), ("lavabo", "Lavabo", 0.20, 0.20), ("lavemains", "Lave-mains", 0.10, 0.10), ("douche", "Douche", 0.20, 0.20), ("baignoire", "Baignoire", 0.33, 0.33), ("bidet", "Bidet", 0.20, 0.20), ("wc", "WC avec réservoir", 0.12, 0.00), ("lavelinge", "Lave-linge", 0.20, 0.00), ("lavevais", "Lave-vaisselle", 0.10, 0.00), ("urinoir", "Urinoir avec réservoir", 0.15, 0.00), ("puisage", "Robinet de puisage 1/2\"", 0.33, 0.00), ("posteeau", "Poste d'eau / bac à laver", 0.33, 0.33), ];
        public override List<Field> fields { get {
                List<Field> f = [Field.choice("reseau", "Réseau calculé", [new Choice("ef", "Eau froide (tous appareils)"), new Choice("ecs", "Eau chaude sanitaire seule")], "ef", group: "Réseau"), ];
                foreach (var a in appareils) {
                    f.append(Field.number("n_" + a.id, a.label, unit: "u", a.id == "evier" || a.id == "lavabo" || a.id == "douche" || a.id == "wc" ? 1 : 0, min: 0, max: 200, step: 1, group: "Appareils desservis", help: $"Débit de base DTU : {(Fmt.n(a.qEF, 2))} L/s en EF" + (a.qECS > 0 ? $", {(Fmt.n(a.qECS, 2))} L/s en ECS" : " (pas d'ECS)")));
                }
                f.AddRange([champMateriau, Field.number("vmax", "Vitesse maximale admise", unit: "m/s", 1.5, min: 0.3, max: 4, step: 0.1, group: "Réseau", help: "DTU 60.11 : 2 m/s en général, 1,5 m/s conseillé dans les logements et parties habitées"), Field.number("longueur", "Longueur du tronçon", unit: "m", 20, min: 0, step: 1, group: "Perte de charge"), Field.number("singulier", "Majoration pour singularités", unit: "%", 20, min: 0, max: 100, step: 5, group: "Perte de charge"), Field.number("pdispo", "Pression disponible à l'origine", unit: "bar", 3, min: 0, step: 0.1, group: "Perte de charge"), Field.number("hgeo", "Hauteur géométrique à desservir", unit: "m", 3, min: - 50, step: 0.5, group: "Perte de charge"), Field.number("pres", "Pression résiduelle exigée au robinet", unit: "bar", 1, min: 0, step: 0.1, group: "Perte de charge", help: "1 bar usuel ; vérifier la notice de l'appareil le plus défavorisé"), ]);
                return f;
        } }
        public override CalcResult compute(Inputs i) {
            var ecs = i.str("reseau") == "ecs";
            var x = 0.0;
            var qTotal = 0.0;
            var qMax = 0.0;
            List<List<string>> rows = [];
            foreach (var a in appareils) {
                var n = (i.num("n_" + a.id)).rounded();
                var qu = ecs ? a.qECS : a.qEF;
                if (!((n > 0) && (qu > 0))) {
                    continue;
                }
                x += n;
                qTotal += n * qu;
                qMax = max(qMax, qu);
                rows.append([a.label, Fmt.n(n, 0), Fmt.u(qu, "L/s", 2), Fmt.u(n * qu, "L/s", 2)]);
            }
            if (!((x > 0) && (qTotal > 0))) {
                return CalcResult.failure("Aucun appareil saisi pour ce réseau : indiquer au moins un appareil ayant un débit de base.");
            }
            var y = x >= 2 ? min(1, 0.8 / (x - 1).squareRoot()) : 1;
            var qProb = max(qTotal * y, qMax);
            var q = qProb / 1000;
            var vmax = i.num("vmax");
            if (!(vmax > 0)) {
                return CalcResult.failure("La vitesse maximale doit être positive.");
            }
            var dMin = 1000 * (4 * q / (Math.PI * vmax)).squareRoot();
            var tubes = serie(i.str("materiau"));
            if (!((tubes.first(a0 => a0.di >= dMin)) is {} choisi)) {
                return CalcResult.failure($"Débit trop élevé pour la série {(i.choiceLabel("materiau"))} : prévoir un tube de diamètre supérieur ou fractionner l'antenne.");
            }
            var h = enCharge(q: q, diMm: choisi.di);
            var L = i.num("longueur");
            var maj = 1 + i.num("singulier") / 100;
            var dpLin = h.j * L;
            var dpTot = dpLin * maj;
            var pdispo = i.num("pdispo");
            var hgeo = i.num("hgeo");
            var pres = i.num("pres");
            var dispoRestant = pdispo * 10.2 - hgeo - pres * 10.2;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Diamètre retenu", value: choisi.label + $" (int. {(Fmt.n(choisi.di, 1))} mm)", highlight: true), new KeyResult(label: "Débit probable", value: Fmt.n(qProb, 2), unit: "L/s"), new KeyResult(label: "Débit probable", value: Fmt.n(qProb * 3600, 0), unit: "L/h"), new KeyResult(label: "Coefficient de simultanéité y", value: Fmt.n(y, 3)), new KeyResult(label: "Vitesse dans le tube", value: Fmt.n(h.v, 2), unit: "m/s"), new KeyResult(label: "Perte de charge du tronçon", value: Fmt.n(dpTot, 2), unit: "mCE"), new KeyResult(label: "Diamètre intérieur mini théorique", value: Fmt.n(dMin, 1), unit: "mm"), ];
            r.checks = [checkLE("Vitesse ≤ vitesse admise saisie", h.v, vmax, unit: "m/s", decimals: 2), new Check(label: "Vitesse ≤ 2 m/s (DTU 60.11 P1-1)", computed: Fmt.u(h.v, "m/s", 2), limit: "≤ 2 m/s", status: h.v <= 2 ? Status.ok : Status.fail), new Check(label: "Vitesse ≤ 1,5 m/s (conseillé en logement, bruit)", computed: Fmt.u(h.v, "m/s", 2), limit: "≤ 1,5 m/s", status: h.v <= 1.5 ? Status.ok : Status.warning), checkLE("Perte de charge ≤ pression utile disponible", dpTot, max(dispoRestant, 0), unit: "mCE", decimals: 2, warnAbove: 0.85), ];
            r.steps = [new Step(label: "Débit total des appareils", formula: "ΣQb = Σ (n × débit de base)", substituted: $"x = {(Fmt.n(x, 0))} appareils", result: $"ΣQb = {(Fmt.n(qTotal, 2))} L/s"), new Step(label: "Coefficient de simultanéité (DTU 60.11 P1-1)", formula: "y = 0,8 / √(x − 1)", substituted: $"y = 0,8 / √({(Fmt.n(x, 0))} − 1)", result: $"y = {(Fmt.n(y, 3))}"), new Step(label: "Débit probable", formula: "Qp = ΣQb × y  (minoré au débit d'un appareil seul)", substituted: $"Qp = {(Fmt.n(qTotal, 2))} × {(Fmt.n(y, 3))}", result: $"Qp = {(Fmt.n(qProb, 2))} L/s = {(Fmt.n(qProb * 3600, 0))} L/h"), new Step(label: "Diamètre intérieur mini", formula: "D = √(4 Qp / (π × Vmax))", substituted: $"D = √(4 × {(Fmt.n(qProb / 1000, 5))} / (π × {(Fmt.n(vmax, 2))}))", result: $"D ≥ {(Fmt.n(dMin, 1))} mm → {(choisi.label)}"), new Step(label: "Perte de charge linéique (Colebrook-White)", formula: "j = f × V² / (2 g D)", substituted: $"Re = {(Fmt.n(h.re, 0))} ; f = {(Fmt.n(h.f, 4))} ; V = {(Fmt.n(h.v, 2))} m/s", result: $"j = {(Fmt.n(h.j * 1000, 1))} mmCE/m"), new Step(label: "Perte de charge du tronçon", formula: "ΔP = j × L × (1 + majoration singularités)", substituted: $"ΔP = {(Fmt.n(h.j * 1000, 1))} × {(Fmt.n(L, 1))} / 1000 × {(Fmt.n(maj, 2))}", result: $"ΔP = {(Fmt.n(dpTot, 2))} mCE = {(Fmt.n(dpTot / 10.2, 3))} bar"), new Step(label: "Pression utile disponible", formula: "Pu = Pdispo − Hgéo − Prés", substituted: $"Pu = {(Fmt.n(pdispo * 10.2, 1))} − {(Fmt.n(hgeo, 1))} − {(Fmt.n(pres * 10.2, 1))}", result: $"Pu = {(Fmt.n(dispoRestant, 2))} mCE"), ];
            rows.append(["Total", Fmt.n(x, 0), "-", Fmt.u(qTotal, "L/s", 2)]);
            r.tables = [new ResultTable(title: "Appareils desservis (débits de base DTU 60.11 P1-1)", headers: ["Appareil", "Nombre", "Débit de base", "Débit cumulé"], rows: rows, highlightRow: rows.count() - 1)];
            List<List<string>> cand = [];
            int? hl = default;
            foreach (var (k, t) in tubes.enumerated()) {
                var hh = enCharge(q: q, diMm: t.di);
                if (t.di == choisi.di) {
                    hl = k;
                }
                cand.append([t.label, Fmt.n(t.di, 1), Fmt.n(hh.v, 2), Fmt.n(hh.j * 1000, 1), hh.v <= vmax ? "OK" : "Vitesse excessive"]);
            }
            r.tables.append(new ResultTable(title: $"Série {(i.choiceLabel("materiau"))} au débit probable", headers: ["Tube", "ø int. (mm)", "V (m/s)", "j (mmCE/m)", "Statut"], rows: cand, highlightRow: hl));
            if (x < 5) {
                r.notes.append($"Moins de 5 appareils : la formule de simultanéité devient très pénalisante, le DTU 60.11 P1-1 admet de majorer y (jusqu'à y = 1 pour 2 appareils fortement sollicités). Vérifier avec le débit cumulé brut de {(Fmt.n(qTotal, 2))} L/s.");
            }
            if (dispoRestant <= 0) {
                r.notes.append("La pression disponible ne couvre pas la hauteur géométrique et la pression résiduelle : un surpresseur est nécessaire (voir « Surpresseur collectif »).");
            }
            r.notes.append("Diamètres minimaux d'alimentation du DTU 60.11 P1-1 à respecter en complément : 10/12 mm pour un lavabo, lave-mains, WC, bidet, lave-linge ou lave-vaisselle ; 12/14 mm pour un évier, une douche ou une baignoire ; 20 mm pour une colonne de logement.");
            return r;
        }
    }
    public sealed class BouclageECS : Calculator {
        public override string id => "plomb.bouclage-ecs";
        public override string title => "Bouclage ECS (maintien en température)";
        public override Category category => Cat.plomberie;
        public override string summary => "Débit de bouclage d'une boucle d'eau chaude sanitaire d'après les pertes thermiques linéiques, le ΔT admis, puis HMT et puissance du circulateur.";
        public override List<string> references => ["NF DTU 60.11 P1-1 (2013) § 5.3 - réseaux bouclés d'eau chaude sanitaire", "Arrêté du 30 novembre 2005 - ECS ≥ 50 °C aux points de puisage, ≥ 55 °C en tout point de la boucle", "Guide technique CSTB - maîtrise du risque légionelles dans les réseaux d'ECS", "NF EN 806-2 (conception des réseaux d'eau destinée à la consommation humaine)"];
        public override List<string> limits => ["Les pertes linéiques sont à saisir : 10 à 15 W/m pour une canalisation calorifugée (≈ 20 mm d'isolant), 25 à 40 W/m non calorifugée.", "Calcul en régime permanent, sans tenir compte des puisages.", "La perte de charge de la boucle est estimée par Colebrook-White sur la longueur totale aller + retour, majorée des singularités."];
        public override List<Field> fields => [Field.number("laller", "Longueur aller (départ)", unit: "m", 60, min: 0.1, step: 1, group: "Boucle"), Field.number("lretour", "Longueur retour", unit: "m", 60, min: 0, step: 1, group: "Boucle"), Field.number("pertelin", "Pertes thermiques linéiques", unit: "W/m", 12, min: 1, max: 100, step: 1, group: "Boucle", help: "Canalisation calorifugée : 10 à 15 W/m"), Field.number("dt", "Écart de température admis ΔT", unit: "K", 5, min: 1, max: 15, step: 0.5, group: "Boucle", help: "DTU : ΔT ≤ 5 K entre le départ et le retour de boucle"), Field.number("tdepart", "Température de départ", unit: "°C", 60, min: 40, max: 90, step: 1, group: "Boucle"), champMateriau, Field.number("vmaxb", "Vitesse maximale en boucle", unit: "m/s", 0.5, min: 0.1, max: 2, step: 0.1, group: "Retour de boucle", help: "0,2 à 0,5 m/s usuel au retour de boucle (érosion-corrosion du cuivre)"), Field.number("singulier", "Majoration pour singularités", unit: "%", 30, min: 0, max: 150, step: 5, group: "Retour de boucle"), Field.number("rendement", "Rendement du circulateur", unit: "%", 35, min: 5, max: 90, step: 5, group: "Retour de boucle"), ];
        public override CalcResult compute(Inputs i) {
            var L = i.num("laller") + i.num("lretour");
            var p = i.num("pertelin");
            var dt = i.num("dt");
            if (!((L > 0) && (p > 0) && (dt > 0))) {
                return CalcResult.failure("Longueurs, pertes linéiques et ΔT doivent être positifs.");
            }
            var P = p * L;
            var qLh = P / (1.163 * dt);
            var q = qLh / 3.6e6;
            var vmax = i.num("vmaxb");
            var dMin = 1000 * (4 * q / (Math.PI * vmax)).squareRoot();
            var tubes = serie(i.str("materiau"));
            if (!((tubes.first(a0 => a0.di >= dMin)) is {} t)) {
                return CalcResult.failure("Débit de bouclage trop élevé pour la série choisie : scinder la boucle.");
            }
            var h = enCharge(q: q, diMm: t.di, nu: 0.47e-6);
            var maj = 1 + i.num("singulier") / 100;
            var hmt = h.j * L * maj;
            var eta = i.num("rendement") / 100;
            var pElec = 1000 * 9.81 * q * hmt / max(eta, 0.01);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Débit de bouclage", value: Fmt.n(qLh, 0), unit: "L/h", highlight: true), new KeyResult(label: "Débit de bouclage", value: Fmt.n(qLh / 3600, 3), unit: "L/s"), new KeyResult(label: "Pertes thermiques de la boucle", value: Fmt.n(P, 0), unit: "W"), new KeyResult(label: "Diamètre du retour de boucle", value: t.label + $" (int. {(Fmt.n(t.di, 1))} mm)"), new KeyResult(label: "Vitesse au retour", value: Fmt.n(h.v, 2), unit: "m/s"), new KeyResult(label: "HMT du circulateur", value: Fmt.n(hmt, 2), unit: "mCE"), new KeyResult(label: "Puissance absorbée estimée", value: Fmt.n(pElec, 0), unit: "W"), new KeyResult(label: "Énergie perdue par la boucle", value: Fmt.n(P * 8760.0 / 1000, 0), unit: "kWh/an"), ];
            r.checks = [checkLE("Écart départ / retour ΔT", dt, 5, unit: "K", decimals: 1), checkGE("Température de départ (arrêté du 30/11/2005)", i.num("tdepart"), 55, unit: "°C", decimals: 0), checkGE("Température mini en boucle (départ − ΔT)", i.num("tdepart") - dt, 50, unit: "°C", decimals: 0), checkLE("Vitesse au retour de boucle", h.v, vmax, unit: "m/s", decimals: 2, warnAbove: 0.9), ];
            r.steps = [new Step(label: "Pertes thermiques de la boucle", formula: "P = pertes linéiques × longueur totale (aller + retour)", substituted: $"P = {(Fmt.n(p, 0))} × {(Fmt.n(L, 1))}", result: $"P = {(Fmt.n(P, 0))} W"), new Step(label: "Débit de bouclage", formula: "Qb = P / (ρ·c × ΔT) = 0,86 × P / ΔT   (L/h)", substituted: $"Qb = 0,86 × {(Fmt.n(P, 0))} / {(Fmt.n(dt, 1))}", result: $"Qb = {(Fmt.n(qLh, 0))} L/h"), new Step(label: "Diamètre du retour", formula: "D = √(4 Qb / (π Vmax))", substituted: $"D = √(4 × {(Fmt.n(q, 6))} / (π × {(Fmt.n(vmax, 2))}))", result: $"D ≥ {(Fmt.n(dMin, 1))} mm → {(t.label)}"), new Step(label: "HMT du circulateur", formula: "HMT = j × L × (1 + singularités)", substituted: $"HMT = {(Fmt.n(h.j * 1000, 1))} mmCE/m × {(Fmt.n(L, 1))} m × {(Fmt.n(maj, 2))}", result: $"HMT = {(Fmt.n(hmt, 2))} mCE"), new Step(label: "Puissance hydraulique / absorbée", formula: "Pélec = ρ g Q HMT / η", substituted: $"Pélec = 1000 × 9,81 × {(Fmt.n(q, 6))} × {(Fmt.n(hmt, 2))} / {(Fmt.n(eta, 2))}", result: $"Pélec ≈ {(Fmt.n(pElec, 0))} W"), ];
            List<List<string>> rows = [];
            int? hl = default;
            foreach (var (k, tt) in tubes.enumerated()) {
                var hh = enCharge(q: q, diMm: tt.di, nu: 0.47e-6);
                if (tt.di == t.di) {
                    hl = k;
                }
                rows.append([tt.label, Fmt.n(tt.di, 1), Fmt.n(hh.v, 2), Fmt.n(hh.j * 1000, 1)]);
            }
            r.tables = [new ResultTable(title: $"Retour de boucle - série {(i.choiceLabel("materiau"))}", headers: ["Tube", "ø int. (mm)", "V (m/s)", "j (mmCE/m)"], rows: rows, highlightRow: hl)];
            r.notes = ["Le calorifugeage de l'aller et du retour est la première économie : passer de 25 à 12 W/m divise par deux le débit de bouclage et les pertes annuelles.", "Équilibrer chaque colonne par un organe de réglage (vanne d'équilibrage ou té de réglage) : sans équilibrage le ΔT de 5 K n'est pas tenu sur les colonnes éloignées.", "Les antennes terminales non bouclées sont limitées à 3 L de volume entre la boucle et le point de puisage (risque légionelles).", ];
            return r;
        }
    }
    public sealed class PerteChargeTroncon : Calculator {
        public override string id => "plomb.perte-charge";
        public override string title => "Perte de charge d'un tronçon";
        public override Category category => Cat.plomberie;
        public override string summary => "Perte de charge linéique d'une canalisation en charge par Colebrook-White et par Flamant, avec majoration des singularités.";
        public override List<string> references => ["NF DTU 60.11 P1-1 (2013) § 5 - pertes de charge et vitesses admissibles", "Formule de Colebrook-White (régime turbulent, rugosité)", "Formule de Flamant : J = 4 b V^1,75 / D^1,25 (eau froide, tubes lisses)", "NF EN 806-3 (méthode simplifiée de dimensionnement)"];
        public override List<string> limits => ["Colebrook-White résolu par itérations ; en régime laminaire (Re < 2300) f = 64/Re.", "Flamant est une formule empirique valable pour l'eau froide en tube lisse de 10 à 100 mm environ.", "Les singularités sont prises en compte par un pourcentage forfaitaire ; pour un détail par coefficient K, utiliser « Pertes de charge singulières »."];
        public override List<Field> fields => [Field.choice("mode", "Donnée connue", [new Choice("debit", "Débit"), new Choice("vitesse", "Vitesse")], "debit", group: "Écoulement"), Field.number("debit", "Débit", unit: "L/s", 0.4, min: 0, step: 0.05, group: "Écoulement"), Field.number("vitesse", "Vitesse", unit: "m/s", 1.5, min: 0, step: 0.1, group: "Écoulement"), Field.number("di", "Diamètre intérieur", unit: "mm", 20, min: 2, max: 500, step: 1, group: "Canalisation"), Field.number("longueur", "Longueur développée", unit: "m", 25, min: 0, minMotif: "La longueur développée doit être positive ou nulle.", step: 1, group: "Canalisation"), Field.choice("materiautube", "Nature du tube", [new Choice("lisse", "Cuivre, PER, PVC, multicouche (lisse)"), new Choice("acier", "Acier galvanisé"), new Choice("fonte", "Fonte, acier ancien / entartré")], "lisse", group: "Canalisation"), Field.number("temperature", "Température de l'eau", unit: "°C", 10, min: 2, max: 90, step: 5, group: "Canalisation"), Field.number("singulier", "Majoration pour singularités", unit: "%", 20, min: 0, max: 150, step: 5, group: "Canalisation"), ];
        public override CalcResult compute(Inputs i) {
            var di = i.num("di");
            var L = i.num("longueur");
            if (!(di > 0)) {
                return CalcResult.failure("Le diamètre intérieur doit être positif.");
            }
            var a = Math.PI * pow(di / 1000, 2) / 4;
            var q = i.num("debit") / 1000;
            var v = i.num("vitesse");
            if (i.str("mode") == "debit") {
                v = q / a;
            } else {
                q = v * a;
            }
            if (!((q > 0) && (v > 0))) {
                return CalcResult.failure("Le débit (ou la vitesse) doit être positif.");
            }
            var nature = i.str("materiautube");
            double kAbs = nature == "fonte" ? 1.0e-3 : (nature == "acier" ? 0.15e-3 : rugositeLisse);
            double bFla = nature == "fonte" ? 0.000230 : (nature == "acier" ? 0.000185 : 0.000140);
            var t = i.num("temperature");
            var nu = max(0.28e-6, 1.79e-6 / (1 + 0.0337 * t + 0.000221 * t * t));
            var h = enCharge(q: q, diMm: di, k: kAbs, nu: nu);
            var jFla = flamant(v: v, diMm: di, b: bFla);
            var maj = 1 + i.num("singulier") / 100;
            var dp = h.j * L * maj;
            var dpFla = jFla * L * maj;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Perte de charge du tronçon (Colebrook)", value: Fmt.n(dp, 3), unit: "mCE", highlight: true), new KeyResult(label: "Perte de charge (Flamant)", value: Fmt.n(dpFla, 3), unit: "mCE"), new KeyResult(label: "En bar", value: Fmt.n(dp / 10.2, 3), unit: "bar"), new KeyResult(label: "Perte linéique j", value: Fmt.n(h.j * 1000, 2), unit: "mmCE/m"), new KeyResult(label: "Vitesse", value: Fmt.n(v, 2), unit: "m/s"), new KeyResult(label: "Débit", value: Fmt.n(q * 1000, 3), unit: "L/s"), new KeyResult(label: "Nombre de Reynolds", value: Fmt.n(h.re, 0)), new KeyResult(label: "Coefficient de frottement f", value: Fmt.n(h.f, 4)), ];
            r.checks = [new Check(label: "Vitesse (DTU 60.11 : ≤ 2 m/s, 1,5 m/s conseillé en logement)", computed: Fmt.u(v, "m/s", 2), limit: "≤ 2 m/s", status: v <= 1.5 ? Status.ok : (v <= 2 ? Status.warning : Status.fail)), new Check(label: "Perte linéique (usage courant ≤ 100 mmCE/m)", computed: Fmt.u(h.j * 1000, "mmCE/m", 1), limit: "≤ 100 mmCE/m", status: h.j * 1000 <= 100 ? Status.ok : Status.warning), new Check(label: "Régime d'écoulement", computed: h.re < 2300 ? "laminaire" : (h.re < 4000 ? "transitoire" : "turbulent"), limit: "turbulent attendu", status: h.re >= 4000 ? Status.ok : Status.info), ];
            if (L == 0) r.checks.append(new Check(label: "Longueur nulle. La perte de charge du tronçon et sa majoration pour singularités valent 0 mCE.", computed: "0 m", limit: "tronçon fictif", status: Status.info));
            r.steps = [new Step(label: "Vitesse", formula: "V = Q / A,  A = π D² / 4", substituted: $"A = π × {(Fmt.n(di / 1000, 4))}² / 4 = {(Fmt.n(a * 10000, 3))} cm²", result: $"V = {(Fmt.n(v, 2))} m/s"), new Step(label: "Nombre de Reynolds", formula: "Re = V D / ν", substituted: $"Re = {(Fmt.n(v, 2))} × {(Fmt.n(di / 1000, 4))} / {(Fmt.n(nu * 1e6, 2))}·10⁻⁶", result: $"Re = {(Fmt.n(h.re, 0))}"), new Step(label: "Coefficient de frottement (Colebrook-White)", formula: "1/√f = −2 log₁₀(k/(3,7 D) + 2,51/(Re √f))", substituted: $"k = {(Fmt.n(kAbs * 1000, 3))} mm ; k/D = {(Fmt.n(kAbs / (di / 1000), 6))}", result: $"f = {(Fmt.n(h.f, 4))}"), new Step(label: "Perte de charge linéique", formula: "j = f × V² / (2 g D)", substituted: $"j = {(Fmt.n(h.f, 4))} × {(Fmt.n(v, 2))}² / (2 × 9,81 × {(Fmt.n(di / 1000, 4))})", result: $"j = {(Fmt.n(h.j * 1000, 2))} mmCE/m"), new Step(label: "Vérification par Flamant", formula: $"J = 4 b V^1,75 / D^1,25   (b = {(Fmt.n(bFla, 6))})", substituted: $"J = 4 × {(Fmt.n(bFla, 6))} × {(Fmt.n(v, 2))}^1,75 / {(Fmt.n(di / 1000, 4))}^1,25", result: $"J = {(Fmt.n(jFla * 1000, 2))} mmCE/m"), new Step(label: "Perte de charge totale", formula: "ΔP = j × L × (1 + singularités)", substituted: $"ΔP = {(Fmt.n(h.j * 1000, 2))}/1000 × {(Fmt.n(L, 1))} × {(Fmt.n(maj, 2))}", result: $"ΔP = {(Fmt.n(dp, 3))} mCE = {(Fmt.n(dp / 10.2, 3))} bar"), ];
            List<List<string>> rows = [];
            foreach (var vv in new[] { 0.5, 0.75, 1.0, 1.25, 1.5, 2.0, 2.5 }.ToList()) {
                var hh = enCharge(q: vv * a, diMm: di, k: kAbs, nu: nu);
                rows.append([Fmt.n(vv, 2), Fmt.n(vv * a * 1000, 3), Fmt.n(hh.j * 1000, 2), Fmt.n(flamant(v: vv, diMm: di, b: bFla) * 1000, 2)]);
            }
            r.tables = [new ResultTable(title: $"Perte linéique selon la vitesse (ø int. {(Fmt.n(di, 1))} mm)", headers: ["V (m/s)", "Q (L/s)", "j Colebrook (mmCE/m)", "J Flamant (mmCE/m)"], rows: rows)];
            r.notes = ["1 bar = 10,2 mCE = 10 197 mmCE ; 1 mCE ≈ 0,098 bar.", "Flamant et Colebrook s'écartent peu en tube lisse aux vitesses usuelles ; l'écart grandit pour les tubes rugueux et les gros diamètres.", $"La majoration forfaitaire de {(Fmt.pct(i.num("singulier"), 0))} remplace le détail des coudes, tés et robinetteries : 10 à 15 % pour un tronçon droit, 30 à 40 % pour une distribution très accidentée.", ];
            return r;
        }
    }
    public sealed class PertesSingulieres : Calculator {
        public override string id => "plomb.pertes-singulieres";
        public override string title => "Pertes de charge singulières";
        public override Category category => Cat.plomberie;
        public override string summary => "Somme des coefficients K des accidents d'un tronçon, perte de charge correspondante et longueur droite équivalente.";
        public override List<string> references => ["NF DTU 60.11 P1-1 (2013) § 5 - prise en compte des pertes de charge singulières", "NF EN 806-3 annexe A (longueurs équivalentes)", "Idelchik / Memento des pertes de charge - coefficients K usuels de robinetterie et raccords"];
        public override List<string> limits => ["Les coefficients K sont des valeurs moyennes de la littérature ; se référer aux valeurs du fabricant pour les robinetteries (Kv, Zeta) quand elles existent.", "ΔH = K × V²/2g : valable en régime turbulent établi, V calculée sur le diamètre intérieur saisi.", "La longueur équivalente dépend du coefficient de frottement f, calculé ici par Colebrook-White."];
        public static readonly List<(string id, string label, double k)> acc = [("coude90", "Coude à 90° (rayon court)", 1.0), ("coude90l", "Coude à 90° (grand rayon)", 0.4), ("coude45", "Coude à 45°", 0.4), ("te_pass", "Té - passage direct", 0.3), ("te_der", "Té - dérivation / piquage", 1.3), ("vanne_op", "Vanne à opercule ouverte", 0.2), ("vanne_bo", "Vanne à boisseau sphérique", 0.1), ("robinet", "Robinet d'équerre / arrêt droit", 4.0), ("clapet", "Clapet anti-retour", 2.5), ("compteur", "Compteur d'eau (volumétrique)", 8.0), ("filtre", "Filtre à tamis", 3.0), ("retrecis", "Rétrécissement brusque", 0.5), ("elargis", "Élargissement brusque", 1.0), ("entree", "Entrée de canalisation", 0.5), ("sortie", "Sortie dans un réservoir", 1.0), ];
        public override List<Field> fields { get {
                List<Field> f = [Field.number("debit", "Débit du tronçon", unit: "L/s", 0.4, min: 0.001, step: 0.05, group: "Écoulement"), Field.number("di", "Diamètre intérieur", unit: "mm", 20, min: 2, max: 500, step: 1, group: "Écoulement"), ];
                foreach (var a in acc) {
                    double def = (a.id == "coude90" ? 4 : (a.id == "te_pass" ? 2 : (a.id == "vanne_bo" ? 2 : 0)));
                    f.append(Field.number("n_" + a.id, a.label, unit: "u", def, min: 0, max: 200, step: 1, group: "Accidents du tronçon", help: $"K = {(Fmt.n(a.k, 2))}"));
                }
                f.append(Field.number("ksup", "Coefficient K supplémentaire (fabricant)", unit: "", 0, min: 0, max: 100, step: 0.5, group: "Accidents du tronçon"));
                return f;
        } }
        public override CalcResult compute(Inputs i) {
            var di = i.num("di");
            var q = i.num("debit") / 1000;
            if (!((di > 0) && (q > 0))) {
                return CalcResult.failure("Diamètre et débit doivent être positifs.");
            }
            var h = enCharge(q: q, diMm: di);
            var sumK = i.num("ksup");
            List<List<string>> rows = [];
            if (i.num("ksup") > 0) {
                rows.append(["Coefficient supplémentaire", "1", Fmt.n(i.num("ksup"), 2), Fmt.n(i.num("ksup"), 2)]);
            }
            foreach (var a in acc) {
                var n = i.num("n_" + a.id).rounded();
                if (!(n > 0)) {
                    continue;
                }
                sumK += n * a.k;
                rows.append([a.label, Fmt.n(n, 0), Fmt.n(a.k, 2), Fmt.n(n * a.k, 2)]);
            }
            if (!(sumK > 0)) {
                return CalcResult.failure("Aucun accident saisi : indiquer au moins un coude, té, vanne ou coefficient K.");
            }
            var dh = sumK * h.v * h.v / (2 * 9.81);
            var leq = h.f > 0 ? sumK * (di / 1000) / h.f : 0;
            rows.append(["Total ΣK", "-", "-", Fmt.n(sumK, 2)]);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Perte de charge singulière", value: Fmt.n(dh, 3), unit: "mCE", highlight: true), new KeyResult(label: "En bar", value: Fmt.n(dh / 10.2, 4), unit: "bar"), new KeyResult(label: "Somme des coefficients ΣK", value: Fmt.n(sumK, 2)), new KeyResult(label: "Longueur droite équivalente", value: Fmt.n(leq, 2), unit: "m"), new KeyResult(label: "Vitesse", value: Fmt.n(h.v, 2), unit: "m/s"), new KeyResult(label: "Pression dynamique V²/2g", value: Fmt.n(h.v * h.v / (2 * 9.81) * 1000, 1), unit: "mmCE"), ];
            r.checks = [new Check(label: "Vitesse (DTU 60.11 : ≤ 2 m/s)", computed: Fmt.u(h.v, "m/s", 2), limit: "≤ 2 m/s", status: h.v <= 1.5 ? Status.ok : (h.v <= 2 ? Status.warning : Status.fail)), new Check(label: $"Part des singularités dans un tronçon de {(Fmt.n(leq, 1))} m", computed: Fmt.u(dh, "mCE", 3), limit: "à ajouter aux pertes linéiques", status: Status.info), ];
            r.steps = [new Step(label: "Vitesse dans le tronçon", formula: "V = Q / (π D² / 4)", substituted: $"V = {(Fmt.n(q * 1000, 3))} L/s dans ø {(Fmt.n(di, 1))} mm", result: $"V = {(Fmt.n(h.v, 2))} m/s"), new Step(label: "Somme des coefficients", formula: "ΣK = Σ (n × K accident)", substituted: $"{(rows.count() - 1)} types d'accidents", result: $"ΣK = {(Fmt.n(sumK, 2))}"), new Step(label: "Perte de charge singulière", formula: "ΔH = ΣK × V² / (2 g)", substituted: $"ΔH = {(Fmt.n(sumK, 2))} × {(Fmt.n(h.v, 2))}² / (2 × 9,81)", result: $"ΔH = {(Fmt.n(dh, 3))} mCE = {(Fmt.n(dh / 10.2, 4))} bar"), new Step(label: "Longueur droite équivalente", formula: "Leq = ΣK × D / f", substituted: $"Leq = {(Fmt.n(sumK, 2))} × {(Fmt.n(di / 1000, 4))} / {(Fmt.n(h.f, 4))}", result: $"Leq = {(Fmt.n(leq, 2))} m"), ];
            r.tables = [new ResultTable(title: "Détail des accidents", headers: ["Accident", "Nombre", "K unitaire", "ΣK"], rows: rows, highlightRow: rows.count() - 1)];
            r.notes = ["Le compteur général, le filtre et le réducteur de pression pèsent souvent plus lourd que toute la tuyauterie : relever la perte de charge réelle sur leur fiche technique au débit de calcul.", "Méthode rapide du DTU : majorer la perte linéique de 10 à 15 % (tronçon droit) à 30 ou 40 % (distribution très accidentée) au lieu de détailler les K.", "Un robinet d'équerre ou un robinet thermostatique de puisage peut dépasser K = 10 : préférer les valeurs du fabricant (Kv ou Zeta).", ];
            return r;
        }
    }
    public sealed class ProductionECS : Calculator {
        public override string id => "plomb.production-ecs";
        public override string title => "Production et stockage d'ECS";
        public override Category category => Cat.plomberie;
        public override string summary => "Besoins journaliers d'eau chaude à 60 °C, volume de ballon, puissance de réchauffage en accumulation ou semi-instantané et temps de chauffe.";
        public override List<string> references => ["NF DTU 60.11 P1-1 (2013) annexe - besoins en eau chaude sanitaire", "Guide AICVF « Production d'eau chaude sanitaire » - besoins de pointe et méthode accumulation / semi-accumulation", "Arrêté du 30 novembre 2005 - ECS stockée à 55 °C mini (60 °C conseillé) en sortie de production", "NF EN 12897 / NF EN 60379 (ballons d'ECS)"];
        public override List<string> limits => ["Besoins de référence : 50 L à 60 °C par personne et par jour en logement (40 à 60 L selon le standing), à adapter pour le tertiaire.", "Accumulation : tout le besoin de la journée (ou de la pointe) est stocké et réchauffé pendant la durée de chauffe saisie.", "Semi-instantané : la puissance couvre le débit de la pointe d'une durée donnée, le ballon n'amortit que le surplus.", "Pertes statiques du ballon et du bouclage non incluses (à ajouter)."];
        public override List<Field> fields => [Field.number("occupants", "Nombre d'occupants", unit: "", 4, min: 1, max: 2000, step: 1, group: "Besoins"), Field.number("besoinpers", "Besoin à 60 °C par personne et par jour", unit: "L", 50, min: 10, max: 150, step: 5, group: "Besoins"), Field.number("tef", "Température d'eau froide", unit: "°C", 10, min: 2, max: 25, step: 1, group: "Besoins"), Field.number("tstock", "Température de stockage", unit: "°C", 60, min: 50, max: 85, step: 1, group: "Besoins"), Field.choice("mode", "Mode de production", [new Choice("accu", "Accumulation (chauffe-eau, ballon)"), new Choice("semi", "Semi-instantané (échangeur + ballon tampon)")], "accu", group: "Production"), Field.number("tchauffe", "Durée de réchauffage (accumulation)", unit: "h", 8, min: 0.5, max: 24, step: 0.5, group: "Production", help: "8 h en heures creuses pour un chauffe-eau électrique"), Field.number("partpointe", "Part du besoin journalier dans la pointe", unit: "%", 30, min: 5, max: 100, step: 5, group: "Production", help: "Semi-instantané : fraction puisée pendant l'heure de pointe (25 à 40 % en logement)"), Field.number("dureepointe", "Durée de la pointe", unit: "min", 60, min: 5, max: 240, step: 5, group: "Production"), Field.number("marge", "Coefficient d'utilisation du ballon", unit: "", 0.9, min: 0.6, max: 1, step: 0.05, group: "Production", help: "Volume réellement utilisable (stratification) : 0,85 à 0,95"), ];
        public override CalcResult compute(Inputs i) {
            var n = i.num("occupants");
            var bp = i.num("besoinpers");
            var tef = i.num("tef");
            var ts = i.num("tstock");
            if (!((n > 0) && (bp > 0))) {
                return CalcResult.failure("Occupants et besoin par personne doivent être positifs.");
            }
            if (!(ts > tef + 5)) {
                return CalcResult.failure("La température de stockage doit dépasser nettement celle de l'eau froide.");
            }
            var cu = i.num("marge");
            if (!(cu > 0)) {
                return CalcResult.failure("Le coefficient d'utilisation doit être positif.");
            }
            var b60 = n * bp;
            var bTs = b60 * (60 - tef) / (ts - tef);
            var eJour = 1.163 * b60 * (60 - tef) / 1000;
            var semi = i.str("mode") == "semi";
            var vol = 0.0;
            var puissance = 0.0;
            List<Step> steps = [new Step(label: "Besoin journalier à 60 °C", formula: "B60 = n × besoin par personne", substituted: $"B60 = {(Fmt.n(n, 0))} × {(Fmt.n(bp, 0))}", result: $"B60 = {(Fmt.n(b60, 0))} L/j"), new Step(label: "Énergie journalière", formula: "E = 1,163 × B60 × (60 − Tef) / 1000", substituted: $"E = 1,163 × {(Fmt.n(b60, 0))} × (60 − {(Fmt.n(tef, 0))}) / 1000", result: $"E = {(Fmt.n(eJour, 2))} kWh/j"), ];
            var tc = i.num("tchauffe");
            if (!semi) {
                if (!(tc > 0)) {
                    return CalcResult.failure("La durée de réchauffage doit être positive.");
                }
                vol = bTs / cu;
                puissance = 1.163 * vol * (ts - tef) / (1000 * tc);
                steps.AddRange([new Step(label: "Volume de stockage (accumulation)", formula: "V = B60 × (60 − Tef)/(Ts − Tef) / Cu", substituted: $"V = {(Fmt.n(b60, 0))} × {(Fmt.n(60 - tef, 0))}/{(Fmt.n(ts - tef, 0))} / {(Fmt.n(cu, 2))}", result: $"V = {(Fmt.n(vol, 0))} L"), new Step(label: "Puissance de réchauffage", formula: "P = 1,163 × V × (Ts − Tef) / (1000 × t)", substituted: $"P = 1,163 × {(Fmt.n(vol, 0))} × {(Fmt.n(ts - tef, 0))} / (1000 × {(Fmt.n(tc, 1))})", result: $"P = {(Fmt.n(puissance, 2))} kW"), ]);
            } else {
                var part = i.num("partpointe") / 100;
                var dp = i.num("dureepointe") / 60;
                if (!((part > 0) && (dp > 0))) {
                    return CalcResult.failure("Part et durée de pointe doivent être positives.");
                }
                var bPointe = b60 * part;
                puissance = 1.163 * bPointe * (60 - tef) / (1000 * dp);
                vol = bPointe * (60 - tef) / (ts - tef) / 3 / cu;
                steps.AddRange([new Step(label: "Volume puisé pendant la pointe", formula: "Vp = B60 × part de pointe", substituted: $"Vp = {(Fmt.n(b60, 0))} × {(Fmt.n(part, 2))}", result: $"Vp = {(Fmt.n(bPointe, 0))} L à 60 °C en {(Fmt.n(dp * 60, 0))} min"), new Step(label: "Puissance semi-instantanée", formula: "P = 1,163 × Vp × (60 − Tef) / (1000 × durée de pointe)", substituted: $"P = 1,163 × {(Fmt.n(bPointe, 0))} × {(Fmt.n(60 - tef, 0))} / (1000 × {(Fmt.n(dp, 2))})", result: $"P = {(Fmt.n(puissance, 2))} kW"), new Step(label: "Ballon tampon", formula: "V = Vp × (60 − Tef)/(Ts − Tef) / 3 / Cu", substituted: $"V = {(Fmt.n(bPointe, 0))} × {(Fmt.n(60 - tef, 0))}/{(Fmt.n(ts - tef, 0))} / 3 / {(Fmt.n(cu, 2))}", result: $"V = {(Fmt.n(vol, 0))} L"), ]);
            }
            if (!(puissance > 0)) {
                return CalcResult.failure("Puissance nulle : vérifier les données.");
            }
            var tChauffe = 1.163 * vol * (ts - tef) / (1000 * puissance);
            steps.append(new Step(label: "Temps de chauffe complet du ballon", formula: "t = 1,163 × V × (Ts − Tef) / (1000 × P)", substituted: $"t = 1,163 × {(Fmt.n(vol, 0))} × {(Fmt.n(ts - tef, 0))} / (1000 × {(Fmt.n(puissance, 2))})", result: $"t = {(Fmt.n(tChauffe, 2))} h"));
            List<double> ballons = [50, 75, 100, 150, 200, 250, 300, 500, 750, 1000, 1500, 2000, 3000];
            var retenu = ballons.firstV(a0 => a0 >= vol);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Volume de ballon", value: Fmt.n(vol, 0), unit: "L", highlight: true), new KeyResult(label: "Ballon du commerce", value: retenu == null ? "> 3 000 L (plusieurs ballons)" : Fmt.n(retenu.Value, 0) + " L"), new KeyResult(label: "Puissance de réchauffage", value: Fmt.n(puissance, 2), unit: "kW"), new KeyResult(label: "Besoin journalier à 60 °C", value: Fmt.n(b60, 0), unit: "L/j"), new KeyResult(label: $"Besoin ramené à {(Fmt.n(ts, 0))} °C", value: Fmt.n(bTs, 0), unit: "L/j"), new KeyResult(label: "Énergie utile journalière", value: Fmt.n(eJour, 2), unit: "kWh/j"), new KeyResult(label: "Énergie utile annuelle", value: Fmt.n(eJour * 365, 0), unit: "kWh/an"), new KeyResult(label: "Temps de chauffe complet", value: Fmt.n(tChauffe, 1), unit: "h"), ];
            r.checks = [checkGE("Température de stockage (arrêté du 30/11/2005)", ts, 55, unit: "°C", decimals: 0), new Check(label: "Temps de chauffe", computed: Fmt.u(tChauffe, "h", 1), limit: semi ? "≤ 2 h conseillé en semi-instantané" : $"≤ durée de chauffe disponible ({(Fmt.n(tc, 1))} h)", status: semi ? (tChauffe <= 2 ? Status.ok : Status.warning) : (tChauffe <= tc + 0.01 ? Status.ok : Status.fail)), new Check(label: "Besoin par personne", computed: Fmt.u(bp, "L/j", 0), limit: "40 à 60 L/j à 60 °C en logement", status: bp >= 30 && bp <= 80 ? Status.ok : Status.warning), ];
            r.steps = steps;
            r.tables = [new ResultTable(title: "Ballons standards", headers: ["Volume (L)", $"Personnes couvertes à {(Fmt.n(bp, 0))} L/j", "Temps de chauffe (h)"], rows: ballons.prefix(10).map(v => new[] { Fmt.n(v, 0), Fmt.n(v * cu * (ts - tef) / (60 - tef) / bp, 1), Fmt.n(1.163 * v * (ts - tef) / (1000 * puissance), 1) }.ToList()), highlightRow: retenu == null ? null : ballons.firstIndex(a0 => a0 == retenu!))];
            r.notes = ["Repères logement (50 L à 60 °C/pers/j) : 100 L pour 1 à 2 personnes, 150 à 200 L pour 3 à 4, 250 à 300 L pour 5 à 6.", "Un mitigeur thermostatique en sortie de production ou aux points de puisage limite l'eau distribuée à 50 °C dans les pièces destinées à la toilette (arrêté du 30/11/2005).", "Ajouter les pertes statiques du ballon (Cr ≈ 0,15 à 0,25 kWh/24 h/K selon le volume) et celles du bouclage éventuel (voir « Bouclage ECS »).", ];
            return r;
        }
    }
}
