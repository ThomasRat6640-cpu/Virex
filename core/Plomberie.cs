// Porté depuis Sources/CalculLibre/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace CalculLibre.Core;

public static partial class PlomberieModules
{
    public static List<Calculator> all => [new AlimentationEau(), new BouclageECS(), new EvacuationEU(), new VentilationChute(), new EauxPluviales(), new PerteChargeTroncon(), new PenteEvacuation(), new PertesSingulieres(), new CuveEauPluie(), new SurpresseurCollectif(), new PompeRelevage(), new ProductionECS(), new Adoucisseur(), ];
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
        return chutesEN.lastV(a0 => a0.ext <= extMm + 0.1)?.dn ?? "—";
    }
    public sealed class AlimentationEau : Calculator {
        public override string id => "plomb.alimentation";
        public override string title => "Alimentation eau froide / eau chaude";
        public override Category category => Cat.plomberie;
        public override string summary => "Débit probable d'une antenne ou d'une colonne par les débits de base et le coefficient de simultanéité du DTU 60.11, puis diamètre et perte de charge.";
        public override List<string> references => ["NF DTU 60.11 P1-1 (2013) § 4 — débits de base des appareils et coefficient de simultanéité", "NF DTU 60.11 P1-1 § 5 — vitesses admissibles et calcul des diamètres", "NF EN 806-3 (méthode simplifiée de dimensionnement)", "Colebrook-White pour la perte de charge linéique"];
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
            rows.append(["Total", Fmt.n(x, 0), "—", Fmt.u(qTotal, "L/s", 2)]);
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
        public override List<string> references => ["NF DTU 60.11 P1-1 (2013) § 5.3 — réseaux bouclés d'eau chaude sanitaire", "Arrêté du 30 novembre 2005 — ECS ≥ 50 °C aux points de puisage, ≥ 55 °C en tout point de la boucle", "Guide technique CSTB — maîtrise du risque légionelles dans les réseaux d'ECS", "NF EN 806-2 (conception des réseaux d'eau destinée à la consommation humaine)"];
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
            r.tables = [new ResultTable(title: $"Retour de boucle — série {(i.choiceLabel("materiau"))}", headers: ["Tube", "ø int. (mm)", "V (m/s)", "j (mmCE/m)"], rows: rows, highlightRow: hl)];
            r.notes = ["Le calorifugeage de l'aller et du retour est la première économie : passer de 25 à 12 W/m divise par deux le débit de bouclage et les pertes annuelles.", "Équilibrer chaque colonne par un organe de réglage (vanne d'équilibrage ou té de réglage) : sans équilibrage le ΔT de 5 K n'est pas tenu sur les colonnes éloignées.", "Les antennes terminales non bouclées sont limitées à 3 L de volume entre la boucle et le point de puisage (risque légionelles).", ];
            return r;
        }
    }
    public sealed class EvacuationEU : Calculator {
        public override string id => "plomb.evacuation-eu";
        public override string title => "Évacuation eaux usées — diamètres et collecteur";
        public override Category category => Cat.plomberie;
        public override string summary => "Diamètres minimaux par appareil, débit d'eaux usées probable et choix du DN de chute et de collecteur selon le taux de remplissage et la pente.";
        public override List<string> references => ["NF DTU 60.11 P2 (2013) — évacuation des eaux usées et des eaux vannes : diamètres minimaux par appareil", "NF EN 12056-2 — débits d'eaux usées : Qww = K √ΣDU", "Manning-Strickler pour l'écoulement à surface libre du collecteur"];
        public override List<string> limits => ["Le débit probable est calculé avec la méthode NF EN 12056-2 (K = 0,5 habitat, 0,7 collectif/hôtel, 1,0 usage intensif).", "Collecteur dimensionné par Manning-Strickler (K = 100 m^(1/3)/s pour PVC et fonte lisse) au taux de remplissage choisi (h/D = 0,5 usuel, 0,7 maxi).", "Chute : capacités maximales du tableau 11 de la NF EN 12056-2 (système I, culottes à 87,5°) ; correspondance ø PVC → DN par le diamètre intérieur minimal.", "Ne traite pas les siphons, hauteurs de garde d'eau ni les postes de relevage (voir « Pompe de relevage »)."];
        public static readonly List<(string id, string label, double dnMin, double du)> appareils = [("lavabo", "Lavabo / lave-mains", 30, 0.5), ("bidet", "Bidet", 30, 0.5), ("douche", "Douche", 40, 0.6), ("baignoire", "Baignoire", 33, 0.8), ("evier", "Évier (1 ou 2 bacs)", 33, 0.8), ("lavelinge", "Lave-linge", 33, 0.8), ("lavevais", "Lave-vaisselle", 33, 0.8), ("urinoir", "Urinoir avec réservoir", 33, 0.5), ("siphon", "Siphon de sol DN 50", 40, 0.8), ("wc", "WC avec réservoir (6 L)", 80, 2.0), ];
        public static readonly List<(double ext, double @int)> dnEvac = [(32, 29), (40, 36), (50, 46), (63, 58), (75, 69), (90, 84), (100, 96), (110, 103), (125, 118), (160, 152), (200, 190), ];
        public override List<Field> fields { get {
                List<Field> f = [];
                foreach (var a in appareils) {
                    double def = (a.id == "wc" || a.id == "evier" || a.id == "lavabo" || a.id == "douche") ? 1 : 0;
                    f.append(Field.number("n_" + a.id, a.label, unit: "u", def, min: 0, max: 500, step: 1, group: "Appareils raccordés", help: $"ø mini DTU : {(Fmt.n(a.dnMin, 0))} mm — charge DU : {(Fmt.n(a.du, 1))} L/s"));
                }
                f.AddRange([Field.choice("usage", "Fréquence d'usage (K, NF EN 12056-2)", [new Choice("k05", "Logement, bureau — K = 0,5"), new Choice("k07", "Hôtel, hôpital, restaurant — K = 0,7"), new Choice("k10", "Usage intensif (vestiaires, douches collectives) — K = 1,0")], "k05", group: "Hypothèses"), Field.number("pente", "Pente du collecteur", unit: "%", 2, min: 0.2, max: 10, step: 0.1, group: "Collecteur"), Field.number("remplissage", "Taux de remplissage h/D visé", unit: "", 0.5, min: 0.2, max: 0.8, step: 0.05, group: "Collecteur"), Field.number("strickler", "Coefficient de Strickler K", unit: "m^(1/3)/s", 100, min: 50, max: 120, step: 5, group: "Collecteur", help: "100 pour PVC, PP et fonte lisse ; 70 à 80 pour grès ou béton"), ]);
                return f;
        } }
        public static (double q, double v) manning(double diMm, double pentePct, double hSurD, double ks) {
            var d = diMm / 1000;
            var p = pentePct / 100;
            var f = min(max(hSurD, 0.01), 0.99);
            if (!((d > 0) && (p > 0))) {
                return (0, 0);
            }
            var theta = 2 * acos(1 - 2 * f);
            var a = d * d / 8 * (theta - sin(theta));
            var pm = d * theta / 2;
            if (!((a > 0) && (pm > 0))) {
                return (0, 0);
            }
            var rh = a / pm;
            var v = ks * pow(rh, 2.0 / 3.0) * p.squareRoot();
            return (v * a * 1000, v);
        }
        public override CalcResult compute(Inputs i) {
            double K = i.str("usage") == "k10" ? 1.0 : (i.str("usage") == "k07" ? 0.7 : 0.5);
            var sumDU = 0.0;
            var dnAppareilMax = 0.0;
            var nTot = 0.0;
            List<List<string>> rows = [];
            foreach (var a in appareils) {
                var n = i.num("n_" + a.id).rounded();
                if (!(n > 0)) {
                    continue;
                }
                sumDU += n * a.du;
                nTot += n;
                dnAppareilMax = max(dnAppareilMax, a.dnMin);
                rows.append([a.label, Fmt.n(n, 0), Fmt.u(a.dnMin, "mm", 0), Fmt.u(a.du, "L/s", 1), Fmt.u(n * a.du, "L/s", 1)]);
            }
            if (!(sumDU > 0)) {
                return CalcResult.failure("Aucun appareil saisi : indiquer au moins un appareil raccordé.");
            }
            var qww = K * sumDU.squareRoot();
            var duMax = appareils.filter(a0 => i.num("n_" + a0.id) >= 1).map((a0 => a0.du)).maxV() ?? 0;
            var q = max(qww, duMax);
            var pente = i.num("pente");
            var f = i.num("remplissage");
            var ks = i.num("strickler");
            var wc = i.num("n_wc") >= 1;
            bool okMin((double ext, double @int) dn) {
                return dn.@int >= dnAppareilMax && (!wc || dn.ext >= 100);
            }
            (double ext, double @int)? collecteur = default;
            var vColl = 0.0;
            var qColl = 0.0;
            List<List<string>> rowsColl = [];
            int? hlColl = default;
            foreach (var (k, dn) in dnEvac.enumerated()) {
                var m = manning(diMm: dn.@int, pentePct: pente, hSurD: f, ks: ks);
                if ((collecteur == null) && (m.q >= q) && okMin(dn)) {
                    collecteur = dn;
                    vColl = m.v;
                    qColl = m.q;
                    hlColl = k;
                }
                rowsColl.append([Fmt.n(dn.ext, 0), Fmt.n(dn.@int, 0), Fmt.n(m.q, 2), Fmt.n(m.v, 2), m.q >= q && okMin(dn) ? "Convient" : "Insuffisant"]);
            }
            if (!((collecteur) is {} coll)) {
                return CalcResult.failure("Aucun DN jusqu'à 200 mm ne passe ce débit à cette pente : augmenter la pente ou dédoubler le collecteur.");
            }
            (double ext, double @int)? chuteDN = default;
            var qChute = 0.0;
            List<List<string>> rowsChute = [];
            int? hlChute = default;
            foreach (var dn in dnEvac) {
                if (!(dn.ext >= 63)) continue;
                var cap = capaciteChute(extMm: dn.ext, secondaire: false);
                var okDN = wc ? dn.ext >= 100 : dn.@int >= dnAppareilMax;
                if ((chuteDN == null) && (cap >= q) && okDN) {
                    chuteDN = dn;
                    qChute = cap;
                    hlChute = rowsChute.count();
                }
                rowsChute.append([Fmt.n(dn.ext, 0), Fmt.n(dn.@int, 0), dnEN(extMm: dn.ext), Fmt.n(cap, 1), cap >= q && okDN ? "Convient" : "Insuffisant"]);
            }
            if (!((chuteDN) is {} ch)) {
                return CalcResult.failure("Aucune chute jusqu'à DN 200 ne passe ce débit.");
            }
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Collecteur retenu", value: $"DN {(Fmt.n(coll.ext, 0))} (int. {(Fmt.n(coll.@int, 0))} mm)", highlight: true), new KeyResult(label: "Chute retenue", value: $"DN {(Fmt.n(ch.ext, 0))}"), new KeyResult(label: "Débit d'eaux usées probable Qww", value: Fmt.n(q, 2), unit: "L/s"), new KeyResult(label: "Somme des charges ΣDU", value: Fmt.n(sumDU, 1), unit: "L/s"), new KeyResult(label: $"Capacité du collecteur à h/D = {(Fmt.n(f, 2))}", value: Fmt.n(qColl, 2), unit: "L/s"), new KeyResult(label: "Vitesse d'auto-curage dans le collecteur", value: Fmt.n(vColl, 2), unit: "m/s"), new KeyResult(label: "Capacité de la chute (ventilation primaire)", value: Fmt.n(qChute, 2), unit: "L/s"), new KeyResult(label: "ø mini imposé par les appareils", value: Fmt.n(dnAppareilMax, 0), unit: "mm"), ];
            r.checks = [checkGE("Capacité du collecteur ≥ débit probable", qColl, q, unit: "L/s", decimals: 2), checkGE("Vitesse ≥ 0,7 m/s (auto-curage)", vColl, 0.7, unit: "m/s", decimals: 2), checkLE("Vitesse ≤ 4 m/s (érosion, bruit)", vColl, 4, unit: "m/s", decimals: 2), new Check(label: "Pente du collecteur (DTU 60.11 P2 : 1 à 3 %)", computed: Fmt.pct(pente), limit: "1 % ≤ p ≤ 3 %", status: pente >= 1 && pente <= 3 ? Status.ok : (pente >= 0.5 && pente <= 5 ? Status.warning : Status.fail)), checkGE("Capacité de la chute ≥ débit probable", qChute, q, unit: "L/s", decimals: 2), ];
            r.steps = [new Step(label: "Somme des charges d'évacuation", formula: "ΣDU = Σ (n × DU appareil)", substituted: $"{(Fmt.n(nTot, 0))} appareils", result: $"ΣDU = {(Fmt.n(sumDU, 1))} L/s"), new Step(label: "Débit probable (NF EN 12056-2)", formula: "Qww = K × √ΣDU", substituted: $"Qww = {(Fmt.n(K, 1))} × √{(Fmt.n(sumDU, 1))}", result: $"Qww = {(Fmt.n(qww, 2))} L/s → retenu {(Fmt.n(q, 2))} L/s (mini : plus gros appareil = {(Fmt.n(duMax, 1))} L/s)"), new Step(label: "Capacité du collecteur (Manning-Strickler)", formula: "Q = K × A × Rh^(2/3) × √p", substituted: $"DN {(Fmt.n(coll.ext, 0))} ; h/D = {(Fmt.n(f, 2))} ; p = {(Fmt.pct(pente))} ; K = {(Fmt.n(ks, 0))}", result: $"Q = {(Fmt.n(qColl, 2))} L/s ; V = {(Fmt.n(vColl, 2))} m/s"), new Step(label: "Capacité de la chute (NF EN 12056-2 tableau 11)", formula: "Qmax chute ≥ Qww", substituted: $"ø {(Fmt.n(ch.ext, 0))} → {(dnEN(extMm: ch.ext))}, ventilation primaire", result: $"Qmax = {(Fmt.n(qChute, 1))} L/s ≥ {(Fmt.n(q, 2))} L/s"), ];
            r.tables = [new ResultTable(title: "Appareils et diamètres minimaux (NF DTU 60.11 P2)", headers: ["Appareil", "Nombre", "ø mini", "DU", "DU cumulé"], rows: rows), new ResultTable(title: $"Collecteur à {(Fmt.pct(pente))} et h/D = {(Fmt.n(f, 2))}", headers: ["DN ext.", "ø int.", "Q (L/s)", "V (m/s)", "Statut"], rows: rowsColl, highlightRow: hlColl), new ResultTable(title: "Chute à ventilation primaire (NF EN 12056-2 tableau 11)", headers: ["ø ext.", "ø int.", "DN EN", "Qmax (L/s)", "Statut"], rows: rowsChute, highlightRow: hlChute), ];
            r.notes = ["Règle du DTU 60.11 P2 : une chute recevant des eaux vannes (WC) est au minimum en DN 100 et n'est jamais réduite de section sur sa hauteur.", $"Le collecteur reçoit les WC : son diamètre ne peut pas être inférieur au plus grand diamètre d'appareil raccordé ({(Fmt.n(dnAppareilMax, 0))} mm ici).", "Prévoir un regard ou un tampon de visite à chaque changement de direction et au pied de chute, et respecter une pente régulière de 1 à 3 %.", "La ventilation de la chute est à vérifier séparément (voir « Ventilation de chute EU »).", ];
            return r;
        }
    }
    public sealed class VentilationChute : Calculator {
        public override string id => "plomb.ventilation-chute";
        public override string title => "Ventilation de chute EU/EV";
        public override Category category => Cat.plomberie;
        public override string summary => "Choix entre ventilation primaire, ventilation secondaire et clapet équilibreur de pression, avec diamètres de l'évent selon le DTU 60.11 P2.";
        public override List<string> references => ["NF DTU 60.11 P1-2 / P2 (2013) — ventilation primaire et secondaire des chutes", "NF EN 12056-2 § 6 — systèmes de ventilation des chutes, capacités", "NF EN 12380 — clapets équilibreurs de pression (aérateurs à membrane)", "Règlement sanitaire départemental type, art. 42 et 44 (prolongement des chutes en toiture)"];
        public override List<string> limits => ["Les capacités de chute proviennent du tableau 11 de la NF EN 12056-2 (système I, culottes à 87,5°).", "Le clapet équilibreur ne remplace jamais la ventilation primaire en tête du réseau : la chute principale doit rester ventilée en toiture (une seule chute d'un bâtiment ne peut pas être équipée d'un seul clapet sans évent).", "Ne traite pas le dimensionnement d'un collecteur ventilé ni les chutes uniques d'eaux pluviales."];
        public override List<Field> fields => [Field.number("qww", "Débit d'eaux usées de la chute", unit: "L/s", 2.5, min: 0.1, step: 0.1, group: "Chute", help: "Résultat du calculateur « Évacuation eaux usées »"), Field.number("extchute", "Diamètre extérieur de la chute", unit: "mm", 100, min: 50, max: 200, step: 10, group: "Chute"), Field.number("hauteur", "Hauteur développée de la chute", unit: "m", 12, min: 0.5, step: 1, group: "Chute"), Field.number("etages", "Nombre de niveaux raccordés", unit: "", 4, min: 1, max: 40, step: 1, group: "Chute"), Field.choice("type", "Système de ventilation envisagé", [new Choice("primaire", "Ventilation primaire (prolongement en toiture)"), new Choice("secondaire", "Ventilation secondaire (évent parallèle)"), new Choice("clapet", "Clapet équilibreur de pression (NF EN 12380)")], "primaire", group: "Ventilation"), Field.toggle("deviation", "Déviation de la chute supérieure à 2 m à moins de 45°", false, group: "Ventilation"), Field.toggle("toiture", "Prolongement possible en toiture hors zone habitée", true, group: "Ventilation", help: "Sortie à 0,40 m au-dessus de la couverture et à plus de 8 m de toute prise d'air ou fenêtre"), ];
        public override CalcResult compute(Inputs i) {
            var q = i.num("qww");
            var ext = i.num("extchute");
            var h = i.num("hauteur");
            var n = i.num("etages").rounded();
            if (!((q > 0) && (ext >= 50) && (h > 0))) {
                return CalcResult.failure("Débit, diamètre et hauteur de chute doivent être positifs.");
            }
            var type = i.str("type");
            var capPrim = capaciteChute(extMm: ext, secondaire: false);
            var capSec = capaciteChute(extMm: ext, secondaire: true);
            if (!(capPrim > 0)) {
                return CalcResult.failure("Diamètre de chute hors du tableau 11 (ø 63 à 200 mm).");
            }
            var cap = type == "secondaire" ? capSec : capPrim;
            var dEventPrim = ext;
            var dEventSec = max(50, (ext / 2.0 / 10).rounded(FloatingPointRoundingRule.up) * 10);
            var r = new CalcResult();
            var recommande = type;
            if (q > capPrim && type == "primaire") {
                recommande = "secondaire";
            }
            if (!i.@bool("toiture") && type == "primaire") {
                recommande = "clapet";
            }
            var libelles = new Dictionary<string, string> { ["primaire"] = "ventilation primaire", ["secondaire"] = "ventilation secondaire", ["clapet"] = "clapet équilibreur NF EN 12380" };
            r.keyResults = [new KeyResult(label: "Système retenu", value: libelles.get(recommande) ?? recommande, highlight: true), new KeyResult(label: "Capacité de la chute en ventilation primaire", value: Fmt.n(capPrim, 1), unit: "L/s"), new KeyResult(label: "Capacité avec ventilation secondaire", value: Fmt.n(capSec, 1), unit: "L/s"), new KeyResult(label: "Taux d'utilisation de la chute", value: Fmt.pct(100 * q / cap)), new KeyResult(label: "Diamètre de l'évent primaire", value: Fmt.n(dEventPrim, 0), unit: "mm"), new KeyResult(label: "Diamètre de l'évent secondaire", value: Fmt.n(dEventSec, 0), unit: "mm"), ];
            r.checks = [checkLE($"Débit ≤ capacité de la chute (système {(libelles.get(type) ?? type)})", q, cap, unit: "L/s", decimals: 2, warnAbove: 0.9), new Check(label: "Prolongement de la chute en toiture (ventilation primaire)", computed: i.@bool("toiture") ? "possible" : "impossible", limit: "exigé pour la chute principale", status: i.@bool("toiture") ? Status.ok : Status.fail), new Check(label: "Déviation de chute (> 2 m à moins de 45°)", computed: i.@bool("deviation") ? "oui" : "non", limit: "ventilation secondaire exigée en cas de déviation", status: i.@bool("deviation") ? (recommande == "secondaire" ? Status.ok : Status.fail) : Status.ok), new Check(label: "Clapet équilibreur : hauteur de chute desservie", computed: Fmt.u(h, "m", 1), limit: type == "clapet" ? "usage limité aux antennes et chutes secondaires" : "sans objet", status: type == "clapet" ? (n <= 2 ? Status.warning : Status.fail) : Status.info), ];
            r.steps = [new Step(label: "Capacité de la chute (NF EN 12056-2 tableau 11)", formula: "Qmax = f(ø chute, type de ventilation)", substituted: $"ø {(Fmt.n(ext, 0))} mm → {(dnEN(extMm: ext))}", result: $"primaire : {(Fmt.n(capPrim, 1))} L/s — secondaire : {(Fmt.n(capSec, 1))} L/s"), new Step(label: "Vérification du débit", formula: "Qww ≤ Qmax", substituted: $"{(Fmt.n(q, 2))} L/s ≤ {(Fmt.n(cap, 1))} L/s", result: q <= cap ? "chute suffisante" : "chute insuffisante : augmenter le ø ou ventiler en secondaire"), new Step(label: "Évent de ventilation secondaire (DTU 60.11 P2)", formula: "ø évent ≥ ø chute / 2, minimum 50 mm", substituted: $"{(Fmt.n(ext, 0))} / 2 = {(Fmt.n(ext / 2, 0))} mm", result: $"ø évent ≥ {(Fmt.n(dEventSec, 0))} mm"), ];
            List<List<string>> rows = [];
            int? hl = default;
            foreach (var (k, c) in chutesEN.enumerated()) {
                if (abs(c.ext - ext) < 0.5) {
                    hl = k;
                }
                rows.append([Fmt.n(c.ext, 0), c.dn, Fmt.n(c.primaire, 1), Fmt.n(c.secondaire, 1)]);
            }
            r.tables = [new ResultTable(title: "Capacités des chutes (NF EN 12056-2 tableau 11, système I)", headers: ["ø ext. PVC", "DN", "Vent. primaire (L/s)", "Vent. secondaire (L/s)"], rows: rows, highlightRow: hl)];
            r.notes = ["Ventilation primaire : la chute est prolongée hors toiture, en conservant son diamètre, sortie à 0,40 m au moins au-dessus de la couverture et éloignée des ouvrants et prises d'air (≥ 8 m).", $"Ventilation secondaire : évent parallèle raccordé en pied et en tête de chute, et sur les niveaux où les raccordements sont nombreux ; obligatoire pour une chute déviée de plus de 2 m ou au-delà de {(Fmt.n(capPrim, 1))} L/s pour ce diamètre.", "Clapet équilibreur (NF EN 12380) : admet l'air mais ne permet pas la décompression ; réservé aux antennes et chutes secondaires, interdit en point haut unique de l'installation et à proscrire en local non accessible pour l'entretien.", "Une chute non ventilée désiphonne les appareils : la garde d'eau des siphons (50 mm mini) ne doit pas descendre sous 25 mm.", ];
            return r;
        }
    }
    public sealed class EauxPluviales : Calculator {
        public override string id => "plomb.eaux-pluviales";
        public override string title => "Eaux pluviales — descentes et gouttières";
        public override Category category => Cat.plomberie;
        public override string summary => "Surface en plan recueillie, débit pluvial, section des descentes et développé de gouttière selon le NF DTU 60.11 P3.";
        public override List<string> references => ["NF DTU 60.11 P3 (2013) — dimensionnement des évacuations d'eaux pluviales : base 3 L/min/m² de surface en plan", "NF DTU 60.11 P3 § 5 — section intérieure minimale des descentes : 1 cm² par m² de surface en plan desservie (majorée de 10 % pour les descentes rectangulaires)", "NF DTU 60.11 P3 — majoration pour surfaces verticales attenantes (50 % de la surface verticale la plus grande)", "NF EN 12056-3 — évacuation des eaux de toiture"];
        public override List<string> limits => ["Pluviométrie de base du DTU : 3 L/min/m² (soit 180 mm/h, période de retour usuelle). Les régions à forte pluviométrie ou les toitures sans trop-plein imposent une intensité plus élevée (saisie possible).", "Règle de section du DTU : 1 cm² par m² de surface en plan à 3 L/min/m², proportionnée ici à l'intensité saisie si elle diffère.", "Gouttière pendante : capacités par développé = valeurs usuelles de fabricants (zinc, PVC) à 3 L/min/m² et pente ≥ 5 mm/m, indicatives ; un chéneau encaissé se calcule à part.", "Ne traite ni les toitures-terrasses à évacuation siphoïde, ni les noues, ni les rétentions de toiture."];
        public override List<Field> fields => [Field.number("surface", "Surface de toiture en plan", unit: "m²", 80, min: 0.5, step: 1, group: "Surface recueillie", help: "Projection horizontale de la toiture, pas la surface rampante"), Field.number("surfvert", "Surface verticale attenante la plus grande", unit: "m²", 0, min: 0, step: 1, group: "Surface recueillie", help: "Mur ou pignon dominant la toiture : 50 % de cette surface s'ajoute (DTU 60.11 P3)"), Field.number("intensite", "Intensité pluviale", unit: "L/min/m²", 3, min: 0.5, max: 10, step: 0.5, group: "Surface recueillie", help: "3 L/min/m² = valeur de base du DTU 60.11 P3"), Field.number("ndescentes", "Nombre de descentes", unit: "", 2, min: 1, max: 50, step: 1, group: "Descentes"), Field.choice("forme", "Forme des descentes", [new Choice("ronde", "Circulaire"), new Choice("carre", "Rectangulaire / carrée")], "ronde", group: "Descentes"), Field.number("longgout", "Longueur de gouttière par descente", unit: "m", 10, min: 0.5, step: 1, group: "Gouttière"), ];
        public static readonly List<(double d, double s)> descentes = [(50, 19.6), (60, 28.3), (63, 31.2), (80, 50.3), (90, 63.6), (100, 78.5), (110, 95.0), (125, 122.7), (150, 176.7), ];
        public static readonly List<(double dev, double s)> gouttieres = [(250, 21), (333, 40), (400, 63), (500, 100), (600, 150), ];
        public override CalcResult compute(Inputs i) {
            var sPlan = i.num("surface");
            var sVert = i.num("surfvert");
            var @int = i.num("intensite");
            var nd = max(1, i.num("ndescentes").rounded());
            if (!((sPlan > 0) && (@int > 0))) {
                return CalcResult.failure("Surface et intensité pluviale doivent être positives.");
            }
            var sTotale = sPlan + 0.5 * sVert;
            var qTot = sTotale * @int / 60;
            var qDesc = qTot / nd;
            var sParDesc = sTotale / nd;
            var rect = i.str("forme") == "carre";
            var sectionMini = sParDesc * (@int / 3) * (rect ? 1.1 : 1.0);
            var sectionRonde = sParDesc * (@int / 3);
            var dMini = (4 * sectionRonde / Math.PI).squareRoot() * 10;
            (double d, double s)? choisie = default;
            List<List<string>> rows = [];
            int? hl = default;
            foreach (var (k, dd) in descentes.enumerated()) {
                if ((choisie == null) && (dd.s >= sectionRonde)) {
                    choisie = dd;
                    hl = k;
                }
                rows.append([Fmt.n(dd.d, 0), Fmt.n(dd.s, 1), Fmt.n(dd.s * (3 / @int), 0), dd.s >= sectionRonde ? "Convient" : "Insuffisant"]);
            }
            if (!((choisie) is {} desc)) {
                return CalcResult.failure($"Surface par descente trop importante (section requise {(Fmt.n(sectionMini, 1))} cm²) : augmenter le nombre de descentes.");
            }
            var gout = gouttieres.firstV(a0 => a0.s >= sParDesc * (@int / 3));
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: i.str("forme") == "ronde" ? "Descente circulaire" : "Section de descente", value: i.str("forme") == "ronde" ? $"ø {(Fmt.n(desc.d, 0))} mm" : $"{(Fmt.n(sectionMini, 1))} cm² mini", highlight: true), new KeyResult(label: "Surface recueillie équivalente", value: Fmt.n(sTotale, 1), unit: "m²"), new KeyResult(label: "Débit pluvial total", value: Fmt.n(qTot, 2), unit: "L/s"), new KeyResult(label: "Débit par descente", value: Fmt.n(qDesc, 2), unit: "L/s"), new KeyResult(label: "Surface par descente", value: Fmt.n(sParDesc, 1), unit: "m²"), new KeyResult(label: "Section minimale par descente", value: Fmt.n(sectionMini, 1), unit: "cm²"), new KeyResult(label: "Section réelle de la descente retenue", value: Fmt.n(desc.s, 1), unit: "cm²"), new KeyResult(label: "Gouttière demi-ronde", value: gout == null ? "> 600 mm de développé" : $"développé {(Fmt.n(gout.Value.dev, 0))} mm"), ];
            r.checks = [rect ? new Check(label: "Section rectangulaire ≥ 1,1 × section requise", computed: Fmt.u(sectionMini, "cm²", 1), limit: "section intérieure à choisir ≥ cette valeur", status: Status.info) : checkGE("Section de descente ≥ section requise", desc.s, sectionRonde, unit: "cm²", decimals: 1), new Check(label: "Surface desservie par descente (usage courant ≤ 100 m²)", computed: Fmt.u(sParDesc, "m²", 1), limit: "≤ 100 m² conseillé", status: sParDesc <= 100 ? Status.ok : Status.warning), new Check(label: "Gouttière : capacité de la section retenue", computed: Fmt.u(sParDesc * (@int / 3), "m² équivalents", 1), limit: gout == null ? "> 150 m² : chéneau à calculer" : $"≤ {(Fmt.n(gout.Value.s, 0))} m² (développé {(Fmt.n(gout.Value.dev, 0))} mm)", status: gout == null ? Status.warning : Status.ok), new Check(label: "Intensité pluviale retenue", computed: Fmt.u(@int, "L/min/m²", 1), limit: "3 L/min/m² = base DTU 60.11 P3", status: @int >= 3 ? Status.ok : Status.warning), ];
            r.steps = [new Step(label: "Surface recueillie (DTU 60.11 P3)", formula: "S = S plan + 0,5 × S verticale attenante", substituted: $"S = {(Fmt.n(sPlan, 1))} + 0,5 × {(Fmt.n(sVert, 1))}", result: $"S = {(Fmt.n(sTotale, 1))} m²"), new Step(label: "Débit pluvial", formula: "Q = S × i / 60   (i en L/min/m², Q en L/s)", substituted: $"Q = {(Fmt.n(sTotale, 1))} × {(Fmt.n(@int, 1))} / 60", result: $"Q = {(Fmt.n(qTot, 2))} L/s, soit {(Fmt.n(qDesc, 2))} L/s par descente"), new Step(label: "Section de descente (DTU 60.11 P3 : 1 cm² par m² en plan)", formula: "s = (S / n) × (i / 3)" + (rect ? " × 1,1 (rectangulaire)" : ""), substituted: $"s = ({(Fmt.n(sTotale, 1))} / {(Fmt.n(nd, 0))}) × ({(Fmt.n(@int, 1))} / 3)" + (rect ? " × 1,1" : ""), result: $"s ≥ {(Fmt.n(sectionMini, 1))} cm² → ø {(Fmt.n(dMini, 0))} mm théorique, ø {(Fmt.n(desc.d, 0))} mm retenu"), ];
            r.tables = [new ResultTable(title: "Descentes circulaires — section et surface desservie", headers: ["ø (mm)", "Section (cm²)", "Surface max (m²)", "Statut"], rows: rows, highlightRow: hl), new ResultTable(title: "Gouttières pendantes demi-rondes (valeurs usuelles, 3 L/min/m²)", headers: ["Développé (mm)", "Surface en plan desservie (m²)"], rows: gouttieres.map(a0 => new[] { Fmt.n(a0.dev, 0), Fmt.n(a0.s, 0) }.ToList()), highlightRow: gout == null ? null : gouttieres.firstIndex(a0 => a0.dev == gout.Value.dev)), ];
            r.notes = ["Pente de gouttière : 5 mm/m minimum vers la descente, 2 mm/m toléré pour les grands développés avec trop-plein.", "Prévoir un trop-plein ou un dauphin de sécurité dès que la toiture ne peut pas déborder librement, et une crapaudine sur chaque entrée d'eau.", $"Collecteur enterré d'eaux pluviales : à dimensionner comme un collecteur à surface libre (voir « Évacuation eaux usées », Manning-Strickler) avec le débit de {(Fmt.n(qTot, 2))} L/s.", "En zone à forte pluviométrie (Méditerranée, outre-mer) ou pour une toiture-terrasse sans exutoire de secours, retenir une intensité supérieure à 3 L/min/m².", ];
            return r;
        }
    }
    public sealed class PerteChargeTroncon : Calculator {
        public override string id => "plomb.perte-charge";
        public override string title => "Perte de charge d'un tronçon";
        public override Category category => Cat.plomberie;
        public override string summary => "Perte de charge linéique d'une canalisation en charge par Colebrook-White et par Flamant, avec majoration des singularités.";
        public override List<string> references => ["NF DTU 60.11 P1-1 (2013) § 5 — pertes de charge et vitesses admissibles", "Formule de Colebrook-White (régime turbulent, rugosité)", "Formule de Flamant : J = 4 b V^1,75 / D^1,25 (eau froide, tubes lisses)", "NF EN 806-3 (méthode simplifiée de dimensionnement)"];
        public override List<string> limits => ["Colebrook-White résolu par itérations ; en régime laminaire (Re < 2300) f = 64/Re.", "Flamant est une formule empirique valable pour l'eau froide en tube lisse de 10 à 100 mm environ.", "Les singularités sont prises en compte par un pourcentage forfaitaire ; pour un détail par coefficient K, utiliser « Pertes de charge singulières »."];
        public override List<Field> fields => [Field.choice("mode", "Donnée connue", [new Choice("debit", "Débit"), new Choice("vitesse", "Vitesse")], "debit", group: "Écoulement"), Field.number("debit", "Débit", unit: "L/s", 0.4, min: 0, step: 0.05, group: "Écoulement"), Field.number("vitesse", "Vitesse", unit: "m/s", 1.5, min: 0, step: 0.1, group: "Écoulement"), Field.number("di", "Diamètre intérieur", unit: "mm", 20, min: 2, max: 500, step: 1, group: "Canalisation"), Field.number("longueur", "Longueur développée", unit: "m", 25, min: 0, step: 1, group: "Canalisation"), Field.choice("materiautube", "Nature du tube", [new Choice("lisse", "Cuivre, PER, PVC, multicouche (lisse)"), new Choice("acier", "Acier galvanisé"), new Choice("fonte", "Fonte, acier ancien / entartré")], "lisse", group: "Canalisation"), Field.number("temperature", "Température de l'eau", unit: "°C", 10, min: 2, max: 90, step: 5, group: "Canalisation"), Field.number("singulier", "Majoration pour singularités", unit: "%", 20, min: 0, max: 150, step: 5, group: "Canalisation"), ];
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
    public sealed class PenteEvacuation : Calculator {
        public override string id => "plomb.pente";
        public override string title => "Pente d'évacuation";
        public override Category category => Cat.plomberie;
        public override string summary => "Conversion pente en %, mm/m et dénivelé total d'une canalisation d'évacuation, avec vérification de la plage 1 à 3 % du DTU et de la vitesse d'auto-curage.";
        public override List<string> references => ["NF DTU 60.11 P2 (2013) — pente des canalisations d'évacuation : 1 à 3 % recommandé, 1 % minimum pour les collecteurs", "NF EN 12056-2 § 7 — pentes et vitesses d'écoulement (0,5 à 4 m/s)", "NF DTU 60.1 — mise en œuvre des canalisations d'évacuation"];
        public override List<string> limits => ["La vitesse est estimée par Manning-Strickler au taux de remplissage saisi (écoulement uniforme établi).", "Les pentes inférieures à 1 % sont réservées aux grands diamètres avec contrôle de l'auto-curage ; au-delà de 3 % le liquide se sépare des solides (risque d'engravement).", "Ne traite pas les contre-pentes ni les tolérances de pose."];
        public override List<Field> fields => [Field.choice("mode", "Donnée connue", [new Choice("pct", "Pente en %"), new Choice("mmm", "Pente en mm/m"), new Choice("deniv", "Dénivelé total et longueur")], "pct", group: "Pente"), Field.number("pentepct", "Pente", unit: "%", 2, min: 0, max: 20, step: 0.1, group: "Pente"), Field.number("pentemmm", "Pente", unit: "mm/m", 20, min: 0, max: 200, step: 1, group: "Pente"), Field.number("deniveleSaisi", "Dénivelé total", unit: "mm", 200, min: 0, step: 10, group: "Pente"), Field.number("longueur", "Longueur de la canalisation", unit: "m", 10, min: 0.1, step: 0.5, group: "Pente"), Field.number("di", "Diamètre intérieur", unit: "mm", 96, min: 20, max: 400, step: 1, group: "Canalisation"), Field.number("remplissage", "Taux de remplissage h/D", unit: "", 0.5, min: 0.1, max: 0.9, step: 0.05, group: "Canalisation"), Field.number("strickler", "Coefficient de Strickler K", unit: "m^(1/3)/s", 100, min: 50, max: 120, step: 5, group: "Canalisation"), Field.number("altdepart", "Altitude (fil d'eau) au départ", unit: "m", 0, min: - 50, step: 0.05, group: "Implantation"), ];
        public override CalcResult compute(Inputs i) {
            var L = i.num("longueur");
            if (!(L > 0)) {
                return CalcResult.failure("La longueur doit être positive.");
            }
            var pct = 0.0;
            switch (i.str("mode")) {
              case "mmm":
                pct = i.num("pentemmm") / 10;
                break;
              case "deniv":
                pct = 100 * (i.num("deniveleSaisi") / 1000) / L;
                break;
              default:
                pct = i.num("pentepct");
                break;
            }
            if (!(pct > 0)) {
                return CalcResult.failure("La pente doit être strictement positive (une évacuation gravitaire ne peut pas être horizontale).");
            }
            var mmm = pct * 10;
            var deniv = pct / 100 * L;
            var di = i.num("di");
            var f = i.num("remplissage");
            var ks = i.num("strickler");
            var m = EvacuationEU.manning(diMm: di, pentePct: pct, hSurD: f, ks: ks);
            var altFin = i.num("altdepart") - deniv;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Pente", value: Fmt.n(pct, 2), unit: "%", highlight: true), new KeyResult(label: "Pente", value: Fmt.n(mmm, 1), unit: "mm/m"), new KeyResult(label: "Pente", value: "1/" + Fmt.n(100 / pct, 0)), new KeyResult(label: $"Dénivelé total sur {(Fmt.n(L, 1))} m", value: Fmt.n(deniv * 1000, 0), unit: "mm"), new KeyResult(label: "Fil d'eau à l'arrivée", value: Fmt.n(altFin, 3), unit: "m"), new KeyResult(label: $"Vitesse d'écoulement à h/D = {(Fmt.n(f, 2))}", value: Fmt.n(m.v, 2), unit: "m/s"), new KeyResult(label: "Débit capable", value: Fmt.n(m.q, 2), unit: "L/s"), ];
            r.checks = [new Check(label: "Pente dans la plage recommandée (DTU 60.11 P2)", computed: Fmt.pct(pct, 2), limit: "1 % ≤ p ≤ 3 %", status: pct >= 1 && pct <= 3 ? Status.ok : (pct >= 0.5 && pct <= 5 ? Status.warning : Status.fail)), checkGE("Vitesse ≥ 0,7 m/s (auto-curage)", m.v, 0.7, unit: "m/s", decimals: 2), checkLE("Vitesse ≤ 4 m/s (NF EN 12056-2)", m.v, 4, unit: "m/s", decimals: 2), ];
            r.steps = [new Step(label: "Conversion de pente", formula: "p (%) = 100 × dénivelé / longueur = pente (mm/m) / 10", substituted: $"p = {(Fmt.n(mmm, 1))} mm/m / 10", result: $"p = {(Fmt.n(pct, 2))} % (soit 1/{(Fmt.n(100 / pct, 0))})"), new Step(label: "Dénivelé total", formula: "Δh = p × L", substituted: $"Δh = {(Fmt.n(pct, 2))} % × {(Fmt.n(L, 1))} m", result: $"Δh = {(Fmt.n(deniv * 1000, 0))} mm = {(Fmt.n(deniv, 3))} m"), new Step(label: "Vitesse d'écoulement (Manning-Strickler)", formula: "V = K × Rh^(2/3) × √p", substituted: $"ø {(Fmt.n(di, 0))} mm ; h/D = {(Fmt.n(f, 2))} ; K = {(Fmt.n(ks, 0))} ; p = {(Fmt.n(pct / 100, 4))}", result: $"V = {(Fmt.n(m.v, 2))} m/s ; Q = {(Fmt.n(m.q, 2))} L/s"), ];
            List<List<string>> rows = [];
            int? hl = default;
            List<double> pentes = [0.5, 1, 1.5, 2, 2.5, 3, 4, 5];
            foreach (var (k, p) in pentes.enumerated()) {
                var mm = EvacuationEU.manning(diMm: di, pentePct: p, hSurD: f, ks: ks);
                if (abs(p - pct) < 0.26 && hl == null) {
                    hl = k;
                }
                rows.append([Fmt.pct(p, 1), Fmt.n(p * 10, 0), Fmt.n(p / 100 * L * 1000, 0), Fmt.n(mm.v, 2), Fmt.n(mm.q, 2)]);
            }
            r.tables = [new ResultTable(title: $"Pentes usuelles (ø {(Fmt.n(di, 0))} mm, L = {(Fmt.n(L, 1))} m)", headers: ["Pente", "mm/m", "Dénivelé (mm)", "V (m/s)", "Q (L/s)"], rows: rows, highlightRow: hl)];
            r.notes = ["Pentes usuelles : 1 à 3 % pour les collecteurs intérieurs, 2 à 3 % pour les branchements d'appareils, 1 % mini pour un collecteur enterré en ø 100 et plus.", $"Vérifier la compatibilité du dénivelé avec la hauteur disponible sous dalle ou sous plancher : {(Fmt.n(deniv * 1000, 0))} mm pour ce tronçon, hors épaisseur de la canalisation et des supports.", "Une pente excessive (> 5 %) laisse les solides en arrière du flux liquide et finit par engraver la canalisation.", ];
            return r;
        }
    }
    public sealed class PertesSingulieres : Calculator {
        public override string id => "plomb.pertes-singulieres";
        public override string title => "Pertes de charge singulières";
        public override Category category => Cat.plomberie;
        public override string summary => "Somme des coefficients K des accidents d'un tronçon, perte de charge correspondante et longueur droite équivalente.";
        public override List<string> references => ["NF DTU 60.11 P1-1 (2013) § 5 — prise en compte des pertes de charge singulières", "NF EN 806-3 annexe A (longueurs équivalentes)", "Idelchik / Memento des pertes de charge — coefficients K usuels de robinetterie et raccords"];
        public override List<string> limits => ["Les coefficients K sont des valeurs moyennes de la littérature ; se référer aux valeurs du fabricant pour les robinetteries (Kv, Zeta) quand elles existent.", "ΔH = K × V²/2g : valable en régime turbulent établi, V calculée sur le diamètre intérieur saisi.", "La longueur équivalente dépend du coefficient de frottement f, calculé ici par Colebrook-White."];
        public static readonly List<(string id, string label, double k)> acc = [("coude90", "Coude à 90° (rayon court)", 1.0), ("coude90l", "Coude à 90° (grand rayon)", 0.4), ("coude45", "Coude à 45°", 0.4), ("te_pass", "Té — passage direct", 0.3), ("te_der", "Té — dérivation / piquage", 1.3), ("vanne_op", "Vanne à opercule ouverte", 0.2), ("vanne_bo", "Vanne à boisseau sphérique", 0.1), ("robinet", "Robinet d'équerre / arrêt droit", 4.0), ("clapet", "Clapet anti-retour", 2.5), ("compteur", "Compteur d'eau (volumétrique)", 8.0), ("filtre", "Filtre à tamis", 3.0), ("retrecis", "Rétrécissement brusque", 0.5), ("elargis", "Élargissement brusque", 1.0), ("entree", "Entrée de canalisation", 0.5), ("sortie", "Sortie dans un réservoir", 1.0), ];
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
            rows.append(["Total ΣK", "—", "—", Fmt.n(sumK, 2)]);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Perte de charge singulière", value: Fmt.n(dh, 3), unit: "mCE", highlight: true), new KeyResult(label: "En bar", value: Fmt.n(dh / 10.2, 4), unit: "bar"), new KeyResult(label: "Somme des coefficients ΣK", value: Fmt.n(sumK, 2)), new KeyResult(label: "Longueur droite équivalente", value: Fmt.n(leq, 2), unit: "m"), new KeyResult(label: "Vitesse", value: Fmt.n(h.v, 2), unit: "m/s"), new KeyResult(label: "Pression dynamique V²/2g", value: Fmt.n(h.v * h.v / (2 * 9.81) * 1000, 1), unit: "mmCE"), ];
            r.checks = [new Check(label: "Vitesse (DTU 60.11 : ≤ 2 m/s)", computed: Fmt.u(h.v, "m/s", 2), limit: "≤ 2 m/s", status: h.v <= 1.5 ? Status.ok : (h.v <= 2 ? Status.warning : Status.fail)), new Check(label: $"Part des singularités dans un tronçon de {(Fmt.n(leq, 1))} m", computed: Fmt.u(dh, "mCE", 3), limit: "à ajouter aux pertes linéiques", status: Status.info), ];
            r.steps = [new Step(label: "Vitesse dans le tronçon", formula: "V = Q / (π D² / 4)", substituted: $"V = {(Fmt.n(q * 1000, 3))} L/s dans ø {(Fmt.n(di, 1))} mm", result: $"V = {(Fmt.n(h.v, 2))} m/s"), new Step(label: "Somme des coefficients", formula: "ΣK = Σ (n × K accident)", substituted: $"{(rows.count() - 1)} types d'accidents", result: $"ΣK = {(Fmt.n(sumK, 2))}"), new Step(label: "Perte de charge singulière", formula: "ΔH = ΣK × V² / (2 g)", substituted: $"ΔH = {(Fmt.n(sumK, 2))} × {(Fmt.n(h.v, 2))}² / (2 × 9,81)", result: $"ΔH = {(Fmt.n(dh, 3))} mCE = {(Fmt.n(dh / 10.2, 4))} bar"), new Step(label: "Longueur droite équivalente", formula: "Leq = ΣK × D / f", substituted: $"Leq = {(Fmt.n(sumK, 2))} × {(Fmt.n(di / 1000, 4))} / {(Fmt.n(h.f, 4))}", result: $"Leq = {(Fmt.n(leq, 2))} m"), ];
            r.tables = [new ResultTable(title: "Détail des accidents", headers: ["Accident", "Nombre", "K unitaire", "ΣK"], rows: rows, highlightRow: rows.count() - 1)];
            r.notes = ["Le compteur général, le filtre et le réducteur de pression pèsent souvent plus lourd que toute la tuyauterie : relever la perte de charge réelle sur leur fiche technique au débit de calcul.", "Méthode rapide du DTU : majorer la perte linéique de 10 à 15 % (tronçon droit) à 30 ou 40 % (distribution très accidentée) au lieu de détailler les K.", "Un robinet d'équerre ou un robinet thermostatique de puisage peut dépasser K = 10 : préférer les valeurs du fabricant (Kv ou Zeta).", ];
            return r;
        }
    }
    public sealed class CuveEauPluie : Calculator {
        public override string id => "plomb.cuve-pluie";
        public override string title => "Cuve de récupération d'eau de pluie";
        public override Category category => Cat.plomberie;
        public override string summary => "Volume de cuve par la méthode simplifiée NF EN 16941-1 : apport annuel, besoins et jours de réserve.";
        public override List<string> references => ["NF EN 16941-1 (2018) — systèmes d'utilisation d'eau non potable in situ : eau de pluie, § 6 dimensionnement", "Arrêté du 21 août 2008 — usages autorisés de l'eau de pluie à l'intérieur des bâtiments", "NF DTU 60.11 P3 — collecte des eaux pluviales de toiture", "Coefficients de perte par filtration et de ruissellement : NF EN 16941-1 tableau 1"];
        public override List<string> limits => ["Méthode simplifiée : volume = min(apport journalier moyen, besoin journalier) × nombre de jours de réserve. Elle ne remplace pas une simulation au pas de temps journalier pour les gros systèmes.", "Pluviométrie annuelle à saisir selon la station météo locale (650 à 1 100 mm en France métropolitaine).", "L'arrêté du 21 août 2008 limite les usages intérieurs aux WC, au lavage des sols et, sous conditions déclaratives, au lavage du linge ; l'eau de pluie est interdite pour la boisson, la cuisine, l'hygiène corporelle et la vaisselle.", "Ne traite pas la disconnexion du réseau potable, le comptage ni la signalisation obligatoire (à prévoir en tout état de cause)."];
        public override List<Field> fields => [Field.number("surface", "Surface de toiture en plan", unit: "m²", 100, min: 1, step: 1, group: "Apport"), Field.number("pluvio", "Pluviométrie annuelle", unit: "mm/an", 750, min: 100, max: 3000, step: 10, group: "Apport"), Field.choice("couverture", "Nature de la couverture", [new Choice("tuile", "Tuile, ardoise, bac acier — Cr = 0,9"), new Choice("etanch", "Toiture-terrasse étanchée — Cr = 0,8"), new Choice("gravier", "Terrasse gravillonnée — Cr = 0,6"), new Choice("vegetal", "Toiture végétalisée — Cr = 0,3")], "tuile", group: "Apport"), Field.number("filtration", "Rendement du filtre", unit: "", 0.9, min: 0.5, max: 1, step: 0.05, group: "Apport", help: "0,9 pour un filtre autonettoyant (NF EN 16941-1)"), Field.number("occupants", "Nombre d'occupants", unit: "", 4, min: 0, max: 500, step: 1, group: "Besoins"), Field.number("chasses", "Volume de chasse WC", unit: "L", 6, min: 2, max: 12, step: 0.5, group: "Besoins"), Field.number("nbchasses", "Chasses par personne et par jour", unit: "", 4, min: 0, max: 15, step: 0.5, group: "Besoins"), Field.toggle("linge", "Lave-linge alimenté en eau de pluie", false, group: "Besoins", help: "Soumis à déclaration ; 25 L/pers/jour retenu"), Field.number("menage", "Lavage des sols", unit: "L/j", 10, min: 0, step: 1, group: "Besoins"), Field.number("jardin", "Arrosage et usages extérieurs", unit: "L/j", 50, min: 0, step: 5, group: "Besoins", help: "Moyenne annuelle ; un arrosage estival de 3 L/m²/j sur 100 m² représente 300 L/j en saison"), Field.number("reserve", "Jours de réserve", unit: "j", 21, min: 3, max: 60, step: 1, group: "Dimensionnement", help: "NF EN 16941-1 : 18 à 21 jours usuels en climat tempéré"), ];
        public override CalcResult compute(Inputs i) {
            var s = i.num("surface");
            var pluvio = i.num("pluvio");
            double cr = iife<double>(() => { switch (i.str("couverture")) { case "etanch": return 0.8; case "gravier": return 0.6; case "vegetal": return 0.3; default: return 0.9; } });
            var ff = i.num("filtration");
            if (!((s > 0) && (pluvio > 0) && (ff > 0))) {
                return CalcResult.failure("Surface, pluviométrie et rendement du filtre doivent être positifs.");
            }
            var apportAn = s * pluvio * cr * ff / 1000;
            var apportJour = apportAn * 1000.0 / 365;
            var occ = i.num("occupants");
            var bWC = occ * i.num("chasses") * i.num("nbchasses");
            var bLinge = i.@bool("linge") ? occ * 25 : 0;
            var bMenage = i.num("menage");
            var bJardin = i.num("jardin");
            var besoinJour = bWC + bLinge + bMenage + bJardin;
            if (!(besoinJour > 0)) {
                return CalcResult.failure("Aucun besoin saisi : indiquer au moins un usage (WC, ménage, arrosage…).");
            }
            var besoinAn = besoinJour * 365.0 / 1000;
            var jours = i.num("reserve");
            var vol = min(apportJour, besoinJour) * jours / 1000;
            var couverture = min(1, apportAn / besoinAn);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Volume de cuve", value: Fmt.n(vol, 2), unit: "m³", highlight: true), new KeyResult(label: "Volume de cuve", value: Fmt.n(vol * 1000, 0), unit: "L"), new KeyResult(label: "Apport annuel récupérable", value: Fmt.n(apportAn, 1), unit: "m³/an"), new KeyResult(label: "Besoin annuel", value: Fmt.n(besoinAn, 1), unit: "m³/an"), new KeyResult(label: "Apport journalier moyen", value: Fmt.n(apportJour, 0), unit: "L/j"), new KeyResult(label: "Besoin journalier", value: Fmt.n(besoinJour, 0), unit: "L/j"), new KeyResult(label: "Taux de couverture des besoins", value: Fmt.pct(100 * couverture)), new KeyResult(label: "Économie d'eau potable estimée", value: Fmt.n(min(apportAn, besoinAn), 1), unit: "m³/an"), ];
            r.checks = [new Check(label: "Dimensionnant (NF EN 16941-1 : le plus faible de l'apport et du besoin)", computed: apportJour < besoinJour ? $"apport ({(Fmt.n(apportJour, 0))} L/j)" : $"besoin ({(Fmt.n(besoinJour, 0))} L/j)", limit: "volume = min(apport, besoin) × jours de réserve", status: Status.info), new Check(label: "Jours de réserve retenus", computed: Fmt.u(jours, "j", 0), limit: "18 à 21 j usuels", status: jours >= 15 && jours <= 30 ? Status.ok : Status.warning), new Check(label: "Équilibre apport / besoin", computed: Fmt.pct(100 * couverture), limit: "cuve efficace entre 40 % et 100 %", status: couverture >= 0.4 ? Status.ok : Status.warning), new Check(label: "Volume par m² de toiture (ordre de grandeur)", computed: Fmt.u(vol * 1000 / s, "L/m²", 1), limit: "20 à 60 L/m² usuel", status: vol * 1000 / s >= 10 && vol * 1000 / s <= 80 ? Status.ok : Status.warning), ];
            r.steps = [new Step(label: "Apport annuel récupérable", formula: "Va = S × P × Cr × ηfiltre", substituted: $"Va = {(Fmt.n(s, 1))} × {(Fmt.n(pluvio, 0))}/1000 × {(Fmt.n(cr, 2))} × {(Fmt.n(ff, 2))}", result: $"Va = {(Fmt.n(apportAn, 1))} m³/an, soit {(Fmt.n(apportJour, 0))} L/j"), new Step(label: "Besoin journalier", formula: "Bj = WC + linge + ménage + extérieur", substituted: $"Bj = {(Fmt.n(bWC, 0))} + {(Fmt.n(bLinge, 0))} + {(Fmt.n(bMenage, 0))} + {(Fmt.n(bJardin, 0))}", result: $"Bj = {(Fmt.n(besoinJour, 0))} L/j, soit {(Fmt.n(besoinAn, 1))} m³/an"), new Step(label: "Volume de cuve (méthode simplifiée NF EN 16941-1)", formula: "V = min(apport journalier ; besoin journalier) × n jours de réserve", substituted: $"V = min({(Fmt.n(apportJour, 0))} ; {(Fmt.n(besoinJour, 0))}) × {(Fmt.n(jours, 0))} / 1000", result: $"V = {(Fmt.n(vol, 2))} m³ → cuve normalisée immédiatement supérieure"), ];
            List<double> volumes = [1, 1.5, 2, 3, 4, 5, 6, 7.5, 10, 15, 20];
            var retenu = volumes.firstV(a0 => a0 >= vol);
            r.tables = [new ResultTable(title: "Répartition des besoins", headers: ["Usage", "L/j", "m³/an", "Part"], rows: [["WC", Fmt.n(bWC, 0), Fmt.n(bWC * 0.365, 1), Fmt.pct(100 * bWC / besoinJour)], ["Lave-linge", Fmt.n(bLinge, 0), Fmt.n(bLinge * 0.365, 1), Fmt.pct(100 * bLinge / besoinJour)], ["Lavage des sols", Fmt.n(bMenage, 0), Fmt.n(bMenage * 0.365, 1), Fmt.pct(100 * bMenage / besoinJour)], ["Extérieur", Fmt.n(bJardin, 0), Fmt.n(bJardin * 0.365, 1), Fmt.pct(100 * bJardin / besoinJour)], ["Total", Fmt.n(besoinJour, 0), Fmt.n(besoinAn, 1), "100 %"]], highlightRow: 4), new ResultTable(title: "Cuves du commerce", headers: ["Volume (m³)", "Jours d'autonomie au besoin saisi"], rows: volumes.map(a0 => new[] { Fmt.n(a0, 1), Fmt.n(a0 * 1000 / besoinJour, 0) }.ToList()), highlightRow: retenu == null ? null : volumes.firstIndex(a0 => a0 == retenu!)), ];
            r.notes = [$"Cuve normalisée conseillée : {(retenu == null ? "supérieure à 20 m³ — à étudier spécifiquement" : Fmt.n(retenu.Value, 1) + " m³")} (autonomie {(retenu == null ? "—" : Fmt.n(retenu.Value * 1000 / besoinJour, 0))} jours).", "Obligations de l'arrêté du 21 août 2008 : réseau d'eau de pluie entièrement séparé et repéré, robinets de puisage verrouillables avec plaque de signalisation « eau non potable », pas de retour possible vers le réseau public (disconnexion par surverse totale), carnet d'entretien et déclaration en mairie si rejet à l'égout.", "Prévoir une surverse dimensionnée comme la descente d'alimentation, un trop-plein siphoïde, un filtre amont autonettoyant et une arrivée tranquillisée au fond de cuve.", "Une cuve enterrée maintient l'eau sous 20 °C et limite le développement bactérien ; une cuve aérienne doit être opaque et protégée du gel.", ];
            return r;
        }
    }
    public sealed class SurpresseurCollectif : Calculator {
        public override string id => "plomb.surpresseur";
        public override string title => "Surpresseur collectif";
        public override Category category => Cat.plomberie;
        public override string summary => "Débit de pointe, hauteur manométrique totale et volume du réservoir à vessie d'un surpresseur d'immeuble.";
        public override List<string> references => ["NF DTU 60.11 P1-1 (2013) § 5 — débits probables et pressions de service", "NF EN 806-2 § 6 — pression minimale aux points de puisage (100 kPa usuel) et pression maximale 500 kPa", "NF EN 12845 / règles de l'art pour le dimensionnement des réservoirs à vessie (loi de Boyle-Mariotte)", "Arrêté du 30 novembre 2005 (pression maximale de 3 bar aux points de puisage recommandée en logement)"];
        public override List<string> limits => ["Le débit de pointe est à saisir : il provient du calcul de simultanéité (voir « Alimentation eau froide / chaude »).", "Volume du réservoir à vessie par la formule classique V = Q/(4·Z) × (Pmax+1)(Pmin+1) / [(Pmax−Pmin)(P0+1)] (Boyle-Mariotte, Z démarrages horaires, pressions relatives en bar, P0 = pré-gonflage = Pmin − 0,3 bar).", "La pression d'enclenchement doit couvrir la hauteur géométrique et les pertes de charge ; vérifier la NPSH et la pression amont admissible de la pompe.", "Ne traite pas les surpresseurs à vitesse variable sans réservoir (volume tampon réduit à la valeur constructeur)."];
        public override List<Field> fields => [Field.number("qpointe", "Débit de pointe", unit: "L/s", 2.5, min: 0.05, step: 0.1, group: "Débit"), Field.number("nlogements", "Nombre de logements desservis", unit: "", 20, min: 0, max: 1000, step: 1, group: "Débit", help: "Pour information et contrôle du débit de pointe saisi"), Field.number("hgeo", "Hauteur géométrique (point le plus haut)", unit: "m", 18, min: 0, step: 0.5, group: "Hauteur manométrique"), Field.number("pertes", "Pertes de charge du réseau", unit: "mCE", 6, min: 0, step: 0.5, group: "Hauteur manométrique"), Field.number("presid", "Pression résiduelle au point le plus défavorisé", unit: "bar", 1, min: 0.3, max: 3, step: 0.1, group: "Hauteur manométrique"), Field.number("preseau", "Pression du réseau à l'aspiration", unit: "bar", 2.5, min: 0, max: 8, step: 0.1, group: "Hauteur manométrique"), Field.number("demarrages", "Démarrages admissibles par heure", unit: "1/h", 15, min: 4, max: 60, step: 1, group: "Réservoir"), Field.number("pmin", "Pression d'enclenchement Pmin", unit: "bar", 3.5, min: 0.5, step: 0.1, group: "Réservoir"), Field.number("pmax", "Pression de déclenchement Pmax", unit: "bar", 4.5, min: 1, step: 0.1, group: "Réservoir"), Field.number("rendement", "Rendement global du groupe", unit: "%", 55, min: 20, max: 85, step: 5, group: "Réservoir"), ];
        public override CalcResult compute(Inputs i) {
            var qLs = i.num("qpointe");
            var q = qLs / 1000;
            var hgeo = i.num("hgeo");
            var pertes = i.num("pertes");
            var presid = i.num("presid");
            var preseau = i.num("preseau");
            var pmin = i.num("pmin");
            var pmax = i.num("pmax");
            var z = i.num("demarrages");
            if (!(qLs > 0)) {
                return CalcResult.failure("Le débit de pointe doit être positif.");
            }
            if (!(pmax > pmin)) {
                return CalcResult.failure("La pression de déclenchement doit être supérieure à la pression d'enclenchement.");
            }
            if (!(z > 0)) {
                return CalcResult.failure("Le nombre de démarrages par heure doit être positif.");
            }
            var hmt = hgeo + pertes + presid * 10.2 - preseau * 10.2;
            if (!(hmt > 0)) {
                return CalcResult.failure($"La pression du réseau suffit : HMT calculée négative ({(Fmt.n(hmt, 1))} mCE), un surpresseur n'est pas nécessaire.");
            }
            var eta = i.num("rendement") / 100;
            var pElec = 1000 * 9.81 * q * hmt / eta;
            var vUtile = qLs * 3600 / (4 * z);
            var pGonflage = max(0.3, pmin - 0.3);
            var vResa = vUtile * (pmax + 1) * (pmin + 1) / ((pmax - pmin) * (pGonflage + 1));
            var pRefoul = (hgeo + pertes) / 10.2 + presid;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Hauteur manométrique totale", value: Fmt.n(hmt, 1), unit: "mCE", highlight: true), new KeyResult(label: "HMT en bar", value: Fmt.n(hmt / 10.2, 2), unit: "bar"), new KeyResult(label: "Débit de pointe", value: Fmt.n(qLs, 2), unit: "L/s"), new KeyResult(label: "Débit de pointe", value: Fmt.n(qLs * 3.6, 1), unit: "m³/h"), new KeyResult(label: "Volume du réservoir à vessie", value: Fmt.n(vResa, 0), unit: "L"), new KeyResult(label: "Volume utile par cycle", value: Fmt.n(vUtile, 1), unit: "L"), new KeyResult(label: "Pression de refoulement requise", value: Fmt.n(pRefoul, 2), unit: "bar"), new KeyResult(label: "Pression de pré-gonflage de la vessie", value: Fmt.n(pGonflage, 1), unit: "bar"), new KeyResult(label: "Puissance électrique absorbée", value: Fmt.n(pElec / 1000, 2), unit: "kW"), ];
            var pointHaut = pmin - (hgeo + pertes) / 10.2;
            r.checks = [checkGE("Pression d'enclenchement Pmin ≥ pression de refoulement requise", pmin, pRefoul, unit: "bar", decimals: 2), new Check(label: "Pression résiduelle au point le plus défavorisé (à Pmin)", computed: Fmt.u(pointHaut, "bar", 2), limit: $"≥ {(Fmt.n(presid, 1))} bar", status: pointHaut >= presid ? Status.ok : Status.fail), checkLE("Pression maximale en pied de colonne (NF EN 806-2 : 5 bar)", pmax, 5, unit: "bar", decimals: 1, warnAbove: 0.9), new Check(label: "Différentiel Pmax − Pmin", computed: Fmt.u(pmax - pmin, "bar", 1), limit: "1 à 1,5 bar usuel", status: (pmax - pmin) >= 0.8 && (pmax - pmin) <= 2 ? Status.ok : Status.warning), checkLE("Démarrages par heure", z, 20, unit: "1/h", decimals: 0), ];
            r.steps = [new Step(label: "Hauteur manométrique totale", formula: "HMT = Hgéo + ΔP réseau + Prés − Préseau", substituted: $"HMT = {(Fmt.n(hgeo, 1))} + {(Fmt.n(pertes, 1))} + {(Fmt.n(presid * 10.2, 1))} − {(Fmt.n(preseau * 10.2, 1))}", result: $"HMT = {(Fmt.n(hmt, 1))} mCE = {(Fmt.n(hmt / 10.2, 2))} bar"), new Step(label: "Pression de refoulement requise", formula: "Pref = (Hgéo + ΔP) / 10,2 + Prés", substituted: $"Pref = ({(Fmt.n(hgeo, 1))} + {(Fmt.n(pertes, 1))}) / 10,2 + {(Fmt.n(presid, 1))}", result: $"Pref = {(Fmt.n(pRefoul, 2))} bar ≤ Pmin = {(Fmt.n(pmin, 1))} bar"), new Step(label: "Puissance absorbée", formula: "P = ρ g Q HMT / η", substituted: $"P = 1000 × 9,81 × {(Fmt.n(q, 5))} × {(Fmt.n(hmt, 1))} / {(Fmt.n(eta, 2))}", result: $"P ≈ {(Fmt.n(pElec / 1000, 2))} kW"), new Step(label: "Volume utile par cycle", formula: "Vu = Q × 3600 / (4 × Z)", substituted: $"Vu = {(Fmt.n(qLs, 2))} × 3600 / (4 × {(Fmt.n(z, 0))})", result: $"Vu = {(Fmt.n(vUtile, 1))} L"), new Step(label: "Volume du réservoir à vessie (Boyle-Mariotte)", formula: "V = Vu × (Pmax+1)(Pmin+1) / [(Pmax−Pmin)(P0+1)]", substituted: $"V = {(Fmt.n(vUtile, 1))} × ({(Fmt.n(pmax, 1))}+1)({(Fmt.n(pmin, 1))}+1) / [({(Fmt.n(pmax - pmin, 1))})({(Fmt.n(pGonflage, 1))}+1)]", result: $"V = {(Fmt.n(vResa, 0))} L"), ];
            List<double> std = [8, 18, 24, 50, 80, 100, 200, 300, 500, 750, 1000];
            var retenu = std.firstV(a0 => a0 >= vResa);
            r.tables = [new ResultTable(title: "Volumes de réservoirs normalisés", headers: ["Volume (L)", "Démarrages/h résultants"], rows: std.map(v => { var vu = v * (pmax - pmin) * (pGonflage + 1) / ((pmax + 1) * (pmin + 1)); return new[] { Fmt.n(v, 0), vu > 0 ? Fmt.n(qLs * 3600 / (4 * vu), 0) : "—" }.ToList(); }), highlightRow: retenu == null ? null : std.firstIndex(a0 => a0 == retenu!))];
            if (i.num("nlogements") >= 1) {
                r.notes.append($"Contrôle : {(Fmt.n(qLs * 3.6 / i.num("nlogements"), 2))} m³/h par logement (ordre de grandeur usuel 0,1 à 0,25 m³/h par logement en pointe).");
            }
            r.notes.AddRange([$"Réservoir conseillé : {(retenu == null ? "> 1 000 L, à répartir sur plusieurs ballons" : Fmt.n(retenu.Value, 0) + " L")}.", $"Pré-gonfler la vessie à Pmin − 0,2 à 0,3 bar, soit {(Fmt.n(pGonflage, 1))} bar, et contrôler la pression de gonflage une fois par an.", "Deux pompes en parallèle (dont une de secours) et une permutation automatique sont la règle en habitat collectif ; un variateur de fréquence réduit le volume du réservoir et les coups de bélier.", "Si la pression dépasse 5 bar en pied de colonne, installer un réducteur de pression par étage ou par zone (NF EN 806-2, confort et usure des robinetteries).", ]);
            return r;
        }
    }
    public sealed class PompeRelevage : Calculator {
        public override string id => "plomb.relevage";
        public override string title => "Pompe de relevage eaux usées";
        public override Category category => Cat.plomberie;
        public override string summary => "Débit, hauteur manométrique et volume utile de la bâche d'un poste de relevage d'eaux usées ou vannes selon NF EN 12050 et NF EN 12056-4.";
        public override List<string> references => ["NF EN 12056-4 (2000) — stations de relevage d'effluents : conception et calcul", "NF EN 12050-1 / -2 — stations de relevage d'eaux vannes / d'eaux usées sans matières fécales", "NF DTU 60.11 P2 — raccordement des postes de relevage", "NF EN 12056-4 § 5 — vitesse de refoulement 0,7 à 2,3 m/s, conduite ø 80 mini (eaux vannes, broyeur excepté)"];
        public override List<string> limits => ["Volume utile par la formule de cyclage V = Qp × 3600 / (4 × Z) : volume entre niveau d'arrêt et de démarrage, hors volume mort et réserve de sécurité.", "Le débit de pompage est au moins égal au débit entrant de pointe et à celui qui assure la vitesse mini de 0,7 m/s dans la conduite de refoulement.", "Perte de charge du refoulement par Colebrook-White (k = 0,1 mm, effluent assimilé à l'eau) majorée des singularités : clapet, vanne, coudes.", "Les broyeurs-pompes individuels (NF EN 12050-3) sont hors champ : appliquer la notice du fabricant."];
        public override List<Field> fields => [Field.number("qentrant", "Débit d'eaux usées entrant (pointe)", unit: "L/s", 2, min: 0.05, step: 0.1, group: "Débit", help: "Résultat du calculateur « Évacuation eaux usées » (Qww)"), Field.choice("effluent", "Effluent", [new Choice("ev", "Eaux vannes (avec matières fécales) — NF EN 12050-1"), new Choice("eu", "Eaux usées sans matières fécales — NF EN 12050-2")], "ev", group: "Débit"), Field.number("hgeo", "Hauteur géométrique de refoulement", unit: "m", 3.5, min: 0, step: 0.1, group: "Refoulement", help: "Du niveau d'arrêt de la pompe au point haut de la boucle anti-retour"), Field.number("longueur", "Longueur de la conduite de refoulement", unit: "m", 15, min: 0.5, step: 1, group: "Refoulement"), Field.number("di", "Diamètre intérieur du refoulement", unit: "mm", 80, min: 25, max: 300, step: 1, group: "Refoulement"), Field.number("ksing", "Somme des coefficients K singuliers", unit: "", 6, min: 0, max: 50, step: 0.5, group: "Refoulement", help: "Clapet à boule ≈ 2,5, vanne ≈ 0,2, coude 90° ≈ 0,5 à 1, sortie ≈ 1"), Field.number("demarrages", "Démarrages admissibles par heure", unit: "1/h", 15, min: 4, max: 60, step: 1, group: "Bâche"), Field.number("rendement", "Rendement de la pompe", unit: "%", 40, min: 15, max: 80, step: 5, group: "Bâche"), ];
        public override CalcResult compute(Inputs i) {
            var qe = i.num("qentrant");
            var di = i.num("di");
            var L = i.num("longueur");
            var z = i.num("demarrages");
            if (!((qe > 0) && (di > 0) && (z > 0))) {
                return CalcResult.failure("Débit, diamètre de refoulement et démarrages doivent être positifs.");
            }
            var ev = i.str("effluent") == "ev";
            var a = Math.PI * pow(di / 1000, 2) / 4;
            var vCible = 0.8;
            var qVmin = vCible * a * 1000;
            var qp = max(qe, qVmin);
            var q = qp / 1000;
            var h = enCharge(q: q, diMm: di, k: 0.1e-3);
            var dpLin = h.j * L;
            var dpSing = i.num("ksing") * h.v * h.v / (2 * 9.81);
            var hmt = i.num("hgeo") + dpLin + dpSing;
            var vUtile = qp * 3600 / (4 * z);
            var eta = i.num("rendement") / 100;
            var pAbs = 1000 * 9.81 * q * hmt / max(eta, 0.01);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Point de fonctionnement", value: $"{(Fmt.n(qp * 3.6, 1))} m³/h à {(Fmt.n(hmt, 1))} mCE", highlight: true), new KeyResult(label: "Débit de pompage", value: Fmt.n(qp, 2), unit: "L/s"), new KeyResult(label: "Hauteur manométrique totale", value: Fmt.n(hmt, 2), unit: "mCE"), new KeyResult(label: "Volume utile de la bâche", value: Fmt.n(vUtile, 0), unit: "L"), new KeyResult(label: "Vitesse dans le refoulement", value: Fmt.n(h.v, 2), unit: "m/s"), new KeyResult(label: "Pertes de charge linéiques", value: Fmt.n(dpLin, 2), unit: "mCE"), new KeyResult(label: "Pertes de charge singulières", value: Fmt.n(dpSing, 2), unit: "mCE"), new KeyResult(label: "Puissance absorbée", value: Fmt.n(pAbs / 1000, 2), unit: "kW"), ];
            r.checks = [checkGE("Vitesse de refoulement ≥ 0,7 m/s (auto-curage)", h.v, 0.7, unit: "m/s", decimals: 2), checkLE("Vitesse de refoulement ≤ 2,3 m/s", h.v, 2.3, unit: "m/s", decimals: 2), new Check(label: "Diamètre du refoulement (eaux vannes : ø int. ≥ 80 mm)", computed: Fmt.u(di, "mm", 0), limit: ev ? "≥ 80 mm" : "≥ 32 mm", status: di >= (ev ? 80 : 32) ? Status.ok : Status.fail), checkLE("Démarrages par heure", z, 30, unit: "1/h", decimals: 0), checkGE("Débit de pompage ≥ débit entrant", qp, qe, unit: "L/s", decimals: 2), ];
            r.steps = [new Step(label: "Débit assurant l'auto-curage du refoulement", formula: "Qv = Vcible × π D² / 4   (Vcible = 0,8 m/s)", substituted: $"Qv = 0,8 × π × {(Fmt.n(di / 1000, 3))}² / 4", result: $"Qv = {(Fmt.n(qVmin, 2))} L/s"), new Step(label: "Débit de pompage", formula: "Qp = max(Q entrant ; Qv)", substituted: $"Qp = max({(Fmt.n(qe, 2))} ; {(Fmt.n(qVmin, 2))})", result: $"Qp = {(Fmt.n(qp, 2))} L/s = {(Fmt.n(qp * 3.6, 1))} m³/h"), new Step(label: "Hauteur manométrique totale", formula: "HMT = Hgéo + j × L + ΣK × V²/2g", substituted: $"HMT = {(Fmt.n(i.num("hgeo"), 2))} + {(Fmt.n(h.j * 1000, 1))}/1000 × {(Fmt.n(L, 1))} + {(Fmt.n(i.num("ksing"), 1))} × {(Fmt.n(h.v, 2))}² / 19,62", result: $"HMT = {(Fmt.n(hmt, 2))} mCE"), new Step(label: "Volume utile de la bâche (cyclage)", formula: "Vu = Qp × 3600 / (4 × Z)", substituted: $"Vu = {(Fmt.n(qp, 2))} × 3600 / (4 × {(Fmt.n(z, 0))})", result: $"Vu = {(Fmt.n(vUtile, 0))} L"), new Step(label: "Puissance absorbée", formula: "P = ρ g Q HMT / η", substituted: $"P = 1000 × 9,81 × {(Fmt.n(q, 5))} × {(Fmt.n(hmt, 2))} / {(Fmt.n(eta, 2))}", result: $"P ≈ {(Fmt.n(pAbs / 1000, 2))} kW"), ];
            r.notes = [$"Choisir la pompe dont la courbe passe au-dessus du point {(Fmt.n(qp * 3.6, 1))} m³/h / {(Fmt.n(hmt, 1))} mCE, avec passage libre ≥ 40 mm (eaux vannes) ou roue vortex / dilacératrice.", "Le refoulement s'élève au-dessus du niveau de reflux (en général la voirie) avant de redescendre vers le collecteur gravitaire : boucle anti-retour obligatoire (NF EN 12056-4).", "Clapet anti-retour et vanne d'isolement sur le refoulement, ventilation de la bâche hors toiture (ø 50 mini, NF EN 12050-1) ; doublement de la pompe si l'interruption du relevage n'est pas admissible.", "Prévoir en plus du volume utile une réserve de sécurité (temps d'intervention) au-dessus du niveau de démarrage, et une alarme de niveau haut.", ];
            return r;
        }
    }
    public sealed class ProductionECS : Calculator {
        public override string id => "plomb.production-ecs";
        public override string title => "Production et stockage d'ECS";
        public override Category category => Cat.plomberie;
        public override string summary => "Besoins journaliers d'eau chaude à 60 °C, volume de ballon, puissance de réchauffage en accumulation ou semi-instantané et temps de chauffe.";
        public override List<string> references => ["NF DTU 60.11 P1-1 (2013) annexe — besoins en eau chaude sanitaire", "Guide AICVF « Production d'eau chaude sanitaire » — besoins de pointe et méthode accumulation / semi-accumulation", "Arrêté du 30 novembre 2005 — ECS stockée à 55 °C mini (60 °C conseillé) en sortie de production", "NF EN 12897 / NF EN 60379 (ballons d'ECS)"];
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
    public sealed class Adoucisseur : Calculator {
        public override string id => "plomb.adoucisseur";
        public override string title => "Adoucisseur d'eau";
        public override Category category => Cat.plomberie;
        public override string summary => "Volume de résine, autonomie entre deux régénérations et consommation de sel d'un adoucisseur selon la dureté de l'eau et la consommation.";
        public override List<string> references => ["NF EN 14743 (2007) — adoucisseurs pour le traitement de l'eau à l'intérieur des bâtiments", "NF DTU 60.11 P1-1 — traitement de l'eau, dureté résiduelle de 8 à 15 °f recommandée", "Arrêté du 11 janvier 2007 — limites et références de qualité de l'eau distribuée", "DTU 60.1 / règles de l'art : by-pass et mitigeur de dureté, interdiction d'adoucir l'eau de boisson sous 8 °f"];
        public override List<string> limits => ["Capacité d'échange de la résine cationique forte : 5 à 6 °f·m³ par litre de résine selon la dose de sel (saisie).", "L'eau adoucie est mélangée à l'eau brute pour obtenir la dureté résiduelle visée (vanne de mitigeage).", "Consommation de sel indicative : 120 à 200 g de NaCl par litre de résine et par régénération.", "Ne traite pas la déferrisation ni les eaux à fort taux de fer/manganèse (prétraitement nécessaire)."];
        public override List<Field> fields => [Field.number("thin", "Dureté de l'eau brute TH", unit: "°f", 35, min: 1, max: 100, step: 1, group: "Eau"), Field.number("thout", "Dureté résiduelle visée", unit: "°f", 12, min: 0, max: 30, step: 1, group: "Eau", help: "8 à 15 °f recommandé ; jamais moins de 8 °f sur l'eau de boisson"), Field.number("occupants", "Nombre d'occupants", unit: "", 4, min: 1, max: 500, step: 1, group: "Consommation"), Field.number("conso", "Consommation par personne", unit: "L/j", 150, min: 20, max: 500, step: 10, group: "Consommation"), Field.number("partadoucie", "Part de l'eau traitée", unit: "%", 100, min: 10, max: 100, step: 5, group: "Consommation", help: "Inférieur à 100 % si l'arrosage ou un robinet d'eau brute contourne l'adoucisseur"), Field.number("autonomie", "Autonomie visée entre régénérations", unit: "j", 3, min: 1, max: 30, step: 1, group: "Résine"), Field.number("capacite", "Capacité d'échange de la résine", unit: "°f·m³/L", 5, min: 3, max: 7, step: 0.5, group: "Résine", help: "≈ 5 °f·m³/L à 120–150 g de sel par litre de résine"), Field.number("sel", "Dose de sel par régénération", unit: "g/L résine", 150, min: 80, max: 300, step: 10, group: "Résine"), ];
        public override CalcResult compute(Inputs i) {
            var thin = i.num("thin");
            var thout = i.num("thout");
            if (!(thin > 0)) {
                return CalcResult.failure("La dureté de l'eau brute doit être positive.");
            }
            if (!(thout < thin)) {
                return CalcResult.failure("La dureté résiduelle doit être inférieure à la dureté de l'eau brute.");
            }
            var cap = i.num("capacite");
            if (!(cap > 0)) {
                return CalcResult.failure("La capacité d'échange doit être positive.");
            }
            var qJour = i.num("occupants") * i.num("conso") * i.num("partadoucie") / 100.0 / 1000;
            if (!(qJour > 0)) {
                return CalcResult.failure("La consommation journalière doit être positive.");
            }
            var x = (thin - thout) / thin;
            var qResine = qJour * x;
            var chargeJour = qResine * thin;
            var aut = i.num("autonomie");
            var vResCalc = chargeJour * aut / cap;
            List<double> resines = [8, 10, 12, 15, 20, 25, 30, 40, 50, 60, 75, 100, 125, 150, 200];
            var vRes = resines.firstV(a0 => a0 >= vResCalc) ?? vResCalc;
            var capCycle = vRes * cap;
            var volCycle = capCycle / thin;
            var volDistribue = volCycle / max(x, 1e-6);
            var autReelle = capCycle / max(chargeJour, 1e-9);
            var selCycle = vRes * i.num("sel") / 1000;
            var selAn = selCycle * 365 / max(autReelle, 0.1);
            var eauRegen = vRes * 6.0 / 1000;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Volume de résine", value: Fmt.n(vRes, 0), unit: "L", highlight: true), new KeyResult(label: "Volume de résine calculé", value: Fmt.n(vResCalc, 1), unit: "L"), new KeyResult(label: "Autonomie réelle", value: Fmt.n(autReelle, 1), unit: "j"), new KeyResult(label: "Volume distribué entre régénérations", value: Fmt.n(volDistribue, 2), unit: "m³"), new KeyResult(label: "Consommation d'eau traitée", value: Fmt.n(qJour * 1000, 0), unit: "L/j"), new KeyResult(label: "Fraction passant par la résine", value: Fmt.pct(100 * x, 0)), new KeyResult(label: "Sel par régénération", value: Fmt.n(selCycle, 2), unit: "kg"), new KeyResult(label: "Consommation annuelle de sel", value: Fmt.n(selAn, 0), unit: "kg/an"), new KeyResult(label: "Eau de régénération par cycle", value: Fmt.n(eauRegen * 1000, 0), unit: "L"), ];
            r.checks = [new Check(label: "Dureté résiduelle (DTU 60.11 / bonnes pratiques)", computed: Fmt.u(thout, "°f", 0), limit: "8 à 15 °f", status: thout >= 8 && thout <= 15 ? Status.ok : (thout < 8 ? Status.fail : Status.warning)), new Check(label: "Intérêt de l'adoucissement", computed: Fmt.u(thin, "°f", 0), limit: "> 25 °f (eau dure)", status: thin > 25 ? Status.ok : Status.info), checkGE("Autonomie réelle ≥ autonomie visée", autReelle, aut, unit: "j", decimals: 1), new Check(label: "Régénérations par an", computed: Fmt.n(365 / max(autReelle, 0.1), 0), limit: "≥ 1 tous les 4 jours conseillé pour l'hygiène de la résine", status: autReelle <= 4 ? Status.ok : Status.warning), ];
            r.steps = [new Step(label: "Consommation traitée", formula: "Q = n × conso × part traitée", substituted: $"Q = {(Fmt.n(i.num("occupants"), 0))} × {(Fmt.n(i.num("conso"), 0))} × {(Fmt.n(i.num("partadoucie") / 100, 2))}", result: $"Q = {(Fmt.n(qJour * 1000, 0))} L/j"), new Step(label: "Fraction adoucie (mitigeage)", formula: "x = (THe − THs) / THe", substituted: $"x = ({(Fmt.n(thin, 0))} − {(Fmt.n(thout, 0))}) / {(Fmt.n(thin, 0))}", result: $"x = {(Fmt.n(x, 3))}"), new Step(label: "Charge en dureté à fixer", formula: "C = Q × x × THe", substituted: $"C = {(Fmt.n(qJour, 3))} × {(Fmt.n(x, 3))} × {(Fmt.n(thin, 0))}", result: $"C = {(Fmt.n(chargeJour, 2))} °f·m³/j"), new Step(label: "Volume de résine", formula: "Vr = C × autonomie / capacité d'échange", substituted: $"Vr = {(Fmt.n(chargeJour, 2))} × {(Fmt.n(aut, 0))} / {(Fmt.n(cap, 1))}", result: $"Vr = {(Fmt.n(vResCalc, 1))} L → {(Fmt.n(vRes, 0))} L"), new Step(label: "Autonomie réelle", formula: "A = Vr × capacité / C", substituted: $"A = {(Fmt.n(vRes, 0))} × {(Fmt.n(cap, 1))} / {(Fmt.n(chargeJour, 2))}", result: $"A = {(Fmt.n(autReelle, 1))} j"), new Step(label: "Consommation de sel", formula: "S = Vr × dose × 365 / A", substituted: $"S = {(Fmt.n(vRes, 0))} × {(Fmt.n(i.num("sel") / 1000, 3))} × 365 / {(Fmt.n(autReelle, 1))}", result: $"S = {(Fmt.n(selAn, 0))} kg/an"), ];
            r.notes = ["1 °f = 10 mg/L de CaCO₃ = 4 mg/L de Ca ; 1 °dH (allemand) = 1,79 °f.", "Installer un by-pass, un disconnecteur ou clapet contrôlable (NF EN 1717) et un robinet de prise d'eau brute pour la boisson si la dureté résiduelle est faible.", $"La régénération est déclenchée au volume (vanne volumétrique) de préférence au temps : programmer {(Fmt.n(volDistribue, 2))} m³ entre deux régénérations.", "Une régénération au moins tous les 4 jours limite la prolifération bactérienne dans la résine (recommandation NF EN 14743).", ];
            return r;
        }
    }
}
