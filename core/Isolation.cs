// Porté depuis Sources/CalculLibre/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace CalculLibre.Core;

public static partial class IsolationModules
{
    public sealed class Ligne { public string label; public double L, psi; public double H => L * psi; public Ligne(string label, double L, double psi) { this.label = label; this.L = L; this.psi = psi; } }
    public static List<Calculator> all => [new IsoParoiRU(), new IsoPlaco(), new IsoGlaser(), new IsoPontsThermiques()];
    public sealed class IsoMat {
        public string id;
        public string label;
        public double lambda;
        public double mu;
        public IsoMat(string id, string label, double lambda, double mu) {
            this.id = id;
            this.label = label;
            this.lambda = lambda;
            this.mu = mu;
        }
    }
    public static readonly List<IsoMat> isoMateriaux = [new IsoMat(id: "aucun", label: "— (couche inutilisée)", lambda: 0, mu: 0), new IsoMat(id: "beton_arme", label: "Béton armé (λ 2,3)", lambda: 2.3, mu: 130), new IsoMat(id: "beton", label: "Béton plein (λ 2,0)", lambda: 2.0, mu: 130), new IsoMat(id: "parpaing", label: "Parpaing creux béton (λ éq. 0,87 ; R 0,23 pour 20 cm)", lambda: 0.87, mu: 10), new IsoMat(id: "brique_creuse", label: "Brique creuse terre cuite (λ éq. 0,51)", lambda: 0.51, mu: 10), new IsoMat(id: "brique_pleine", label: "Brique pleine (λ 0,84)", lambda: 0.84, mu: 10), new IsoMat(id: "beton_cell", label: "Béton cellulaire (λ 0,11)", lambda: 0.11, mu: 6), new IsoMat(id: "pierre", label: "Pierre calcaire ferme (λ 1,7)", lambda: 1.7, mu: 40), new IsoMat(id: "enduit_ciment", label: "Enduit / mortier ciment (λ 1,0)", lambda: 1.0, mu: 10), new IsoMat(id: "enduit_platre", label: "Enduit plâtre (λ 0,40)", lambda: 0.40, mu: 10), new IsoMat(id: "ba13", label: "Plaque de plâtre BA13 (λ 0,25)", lambda: 0.25, mu: 10), new IsoMat(id: "ldv", label: "Laine de verre (λ 0,032)", lambda: 0.032, mu: 1), new IsoMat(id: "ldv35", label: "Laine de verre standard (λ 0,035)", lambda: 0.035, mu: 1), new IsoMat(id: "ldr", label: "Laine de roche (λ 0,035)", lambda: 0.035, mu: 1), new IsoMat(id: "pse", label: "Polystyrène expansé PSE (λ 0,038)", lambda: 0.038, mu: 60), new IsoMat(id: "pse_g", label: "PSE graphité (λ 0,032)", lambda: 0.032, mu: 60), new IsoMat(id: "xps", label: "Polystyrène extrudé XPS (λ 0,034)", lambda: 0.034, mu: 150), new IsoMat(id: "pu", label: "Polyuréthane PU/PIR (λ 0,022)", lambda: 0.022, mu: 60), new IsoMat(id: "fibre_bois", label: "Fibre de bois (λ 0,038)", lambda: 0.038, mu: 5), new IsoMat(id: "ouate", label: "Ouate de cellulose (λ 0,040)", lambda: 0.040, mu: 2), new IsoMat(id: "chanvre", label: "Laine de chanvre (λ 0,040)", lambda: 0.040, mu: 2), new IsoMat(id: "liege", label: "Liège expansé (λ 0,040)", lambda: 0.040, mu: 10), new IsoMat(id: "bois_res", label: "Bois résineux (λ 0,13)", lambda: 0.13, mu: 50), new IsoMat(id: "bois_feu", label: "Bois feuillu (λ 0,18)", lambda: 0.18, mu: 50), new IsoMat(id: "osb", label: "Panneau OSB (λ 0,13)", lambda: 0.13, mu: 50), new IsoMat(id: "pv", label: "Pare-vapeur polyéthylène (λ 0,33 ; μ 100 000)", lambda: 0.33, mu: 100000), new IsoMat(id: "frein", label: "Frein-vapeur (Sd ≈ 2 m pour 0,2 mm)", lambda: 0.33, mu: 10000), new IsoMat(id: "autre", label: "Autre (λ et μ saisis)", lambda: 0, mu: 0), ];
    public static IsoMat? isoMat(string id) {
        return isoMateriaux.first(a0 => a0.id == id);
    }
    public static List<Choice> isoMatChoices => isoMateriaux.map(a0 => new Choice(a0.id, a0.label));
    public sealed class IsoCouche {
        public string nom;
        public double e;
        public double lambda;
        public double mu;
        public double R => e / lambda;
        public double sd => e * mu;
        public IsoCouche(string nom, double e, double lambda, double mu) {
            this.nom = nom;
            this.e = e;
            this.lambda = lambda;
            this.mu = mu;
        }
    }
    public static (List<IsoCouche> couches, string? erreur) isoLireCouches(Inputs i, bool avecMu) {
        List<IsoCouche> res = [];
        for (int k = 1; k <= 6; k++) {
            var id = i.str($"mat{(k)}");
            if (!((id != "aucun") && ((isoMat(id)) is {} m))) {
                continue;
            }
            var e = i.num($"ep{(k)}") / 1000;
            if (e <= 0) {
                return ([], $"Couche {(k)} : l'épaisseur doit être positive.");
            }
            var lam = id == "autre" ? i.num($"lam{(k)}") : m.lambda;
            var mu = id == "autre" ? i.num($"mu{(k)}") : m.mu;
            if (lam <= 0) {
                return ([], $"Couche {(k)} : la conductivité λ doit être positive.");
            }
            if (avecMu && mu <= 0) {
                return ([], $"Couche {(k)} : le facteur μ doit être positif (μ ≥ 1).");
            }
            var nom = id == "autre" ? $"Matériau saisi (λ {(Fmt.n(lam, 3))})" : m.label;
            res.append(new IsoCouche(nom: nom, e: e, lambda: lam, mu: mu));
        }
        if (res.isEmpty()) {
            return ([], "Aucune couche définie : choisir au moins un matériau.");
        }
        return (res, null);
    }
    public static List<Field> isoChampsCouches(List<(string, double)> defs, bool avecMu) {
        List<Field> f = [];
        for (int k = 1; k <= 6; k++) {
            var d = k <= defs.count() ? defs [k - 1] : ("aucun", 0);
            var g = $"Couche {(k)}" + (k == 1 ? " (côté intérieur)" : "");
            f.append(Field.choice($"mat{(k)}", "Matériau", isoMatChoices, d.Item1, group: g));
            f.append(Field.number($"ep{(k)}", "Épaisseur", unit: "mm", d.Item2, min: 0, step: 1, group: g));
            f.append(Field.number($"lam{(k)}", "λ si « Autre »", unit: "W/(m·K)", 0.04, min: 0.001, step: 0.001, group: g));
            if (avecMu) {
                f.append(Field.number($"mu{(k)}", "μ si « Autre »", unit: "", 1, min: 1, step: 1, group: g));
            }
        }
        return f;
    }
    public static (double rsi, double rse, string label) isoRs(string flux) {
        switch (flux) {
          case "montant":
            return (0.10, 0.04, "flux ascendant (toiture, plafond)");
          case "descendant":
            return (0.17, 0.04, "flux descendant (plancher bas)");
          default:
            return (0.13, 0.04, "flux horizontal (mur)");
        }
    }
    public sealed class IsoParoiRU : Calculator {
        public override string id => "iso.paroi-r-u";
        public override string title => "Résistance thermique R et coefficient U d'une paroi";
        public override Category category => Cat.isolation;
        public override string summary => "R total et U d'une paroi multicouche (jusqu'à 6 couches) selon NF EN ISO 6946, comparés aux exigences réglementaires et aux seuils des aides.";
        public override List<string> references => ["NF EN ISO 6946:2017 § 6 (résistance thermique des parois, Rsi/Rse tableau 7)", "NF EN ISO 10456:2008 (valeurs thermiques de calcul des matériaux)", "Règles Th-Bât, fascicule Matériaux (λ utiles)", "Arrêté du 3 mai 2007 modifié par l'arrêté du 22 mars 2017 (RT existant élément par élément, art. 3)", "Arrêté du 13 avril 2022 / fiches CEE BAR-EN (R minimal de l'isolant pour les aides MaPrimeRénov' / CEE)"];
        public override List<string> limits => ["Couches homogènes uniquement : les couches hétérogènes (ossature, chevrons) nécessitent la méthode des limites haute et basse de l'ISO 6946 § 6.7", "Lames d'air, ponts thermiques intégrés et fixations mécaniques non pris en compte (ΔU = 0)", "Maçonneries creuses : λ équivalent issu de la résistance Th-U du bloc, valable pour l'épaisseur courante (20 cm)", "Les aides portent sur la résistance de l'isolant seul (couches de λ ≤ 0,065 W/(m·K))"];
        public override List<Field> fields => [Field.choice("paroi", "Type de paroi", [new Choice("mur", "Mur donnant sur l'extérieur"), new Choice("combles", "Plancher de combles perdus"), new Choice("rampants", "Rampants de toiture / plafond sous toiture"), new Choice("terrasse", "Toiture-terrasse"), new Choice("plancher", "Plancher bas sur local non chauffé / vide sanitaire")], "mur", group: "Paroi"), Field.choice("flux", "Sens du flux thermique", [new Choice("horizontal", "Horizontal (Rsi 0,13 / Rse 0,04)"), new Choice("montant", "Ascendant (Rsi 0,10 / Rse 0,04)"), new Choice("descendant", "Descendant (Rsi 0,17 / Rse 0,04)")], "horizontal", group: "Paroi"), .. isoChampsCouches([("ba13", 12.5), ("ldv", 120), ("parpaing", 200), ("enduit_ciment", 15)], avecMu: false)];
        public override CalcResult compute(Inputs i) {
            var lu = isoLireCouches(i, avecMu: false);
            if ((lu.erreur) is {} e) {
                return CalcResult.failure(e);
            }
            var couches = lu.couches;
            var rs = isoRs(i.str("flux"));
            var Rc = couches.reduce(0.0, (a0, a1) => a0 + a1.R);
            var Rt = rs.rsi + Rc + rs.rse;
            if (!(Rt > 0)) {
                return CalcResult.failure("Résistance totale nulle.");
            }
            var U = 1 / Rt;
            var Riso = couches.filter(a0 => a0.lambda <= 0.065).reduce(0.0, (a0, a1) => a0 + a1.R);
            var ep = couches.reduce(0.0, (a0, a1) => a0 + a1.e);
            var paroi = i.str("paroi");
            (double rt, double aide, string nom) seuils = iife<(double rt, double aide, string nom)>(() => { switch (paroi) { case "combles": return (4.8, 7.0, "plancher de combles perdus"); case "rampants": return (4.4, 6.0, "rampants / plafond de toiture"); case "terrasse": return (3.3, 4.5, "toiture-terrasse"); case "plancher": return (2.7, 3.0, "plancher bas"); default: return (2.9, 3.7, "mur extérieur"); } });
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Coefficient de transmission U", value: Fmt.n(U, 3), unit: "W/(m²·K)", highlight: true), new KeyResult(label: "Résistance totale RT (avec Rsi + Rse)", value: Fmt.n(Rt, 2), unit: "m²·K/W"), new KeyResult(label: "Résistance des couches R", value: Fmt.n(Rc, 2), unit: "m²·K/W"), new KeyResult(label: "Résistance de l'isolant seul", value: Fmt.n(Riso, 2), unit: "m²·K/W"), new KeyResult(label: "Épaisseur totale", value: Fmt.n(ep * 100, 1), unit: "cm"), ];
            r.checks = [checkGE($"RT existant élément par élément ({(seuils.nom)}) : R paroi", Rc, seuils.rt, unit: "m²·K/W", decimals: 2), checkGE($"Aides MaPrimeRénov' / CEE ({(seuils.nom)}) : R isolant", Riso, seuils.aide, unit: "m²·K/W", decimals: 2), ];
            List<List<string>> rows = [["Rsi", "—", "—", Fmt.n(rs.rsi, 2)]];
            foreach (var (k, c) in couches.enumerated()) {
                rows.append([$"{(k + 1)}. {(c.nom)}", Fmt.n(c.e * 1000, 1), Fmt.n(c.lambda, 3), Fmt.n(c.R, 3)]);
            }
            rows.append(["Rse", "—", "—", Fmt.n(rs.rse, 2)]);
            rows.append(["Total", Fmt.n(ep * 1000, 1), "—", Fmt.n(Rt, 3)]);
            r.tables = [new ResultTable(title: "Composition de la paroi (intérieur → extérieur)", headers: ["Couche", "e (mm)", "λ (W/(m·K))", "R (m²·K/W)"], rows: rows, highlightRow: rows.count() - 1)];
            r.steps = [new Step(label: "Résistance d'une couche homogène (ISO 6946 § 6.7.1)", formula: "Rj = ej / λj", substituted: couches.map(a0 => $"{(Fmt.n(a0.e, 4))}/{(Fmt.n(a0.lambda, 3))}").joined(" ; "), result: couches.map(a0 => Fmt.n(a0.R, 3)).joined(" ; ") + " m²·K/W"), new Step(label: $"Résistances superficielles (tableau 7, {(rs.label)})", formula: "Rsi ; Rse", substituted: "", result: $"Rsi = {(Fmt.n(rs.rsi, 2))} ; Rse = {(Fmt.n(rs.rse, 2))} m²·K/W"), new Step(label: "Résistance totale", formula: "RT = Rsi + Σ Rj + Rse", substituted: $"RT = {(Fmt.n(rs.rsi, 2))} + {(Fmt.n(Rc, 3))} + {(Fmt.n(rs.rse, 2))}", result: $"RT = {(Fmt.n(Rt, 3))} m²·K/W"), new Step(label: "Coefficient de transmission surfacique", formula: "U = 1 / RT", substituted: $"U = 1 / {(Fmt.n(Rt, 3))}", result: $"U = {(Fmt.n(U, 3))} W/(m²·K)"), ];
            r.figures = [Fig.wallProfile(title: "Coupe de la paroi (profil indicatif pour 20 °C dedans, 0 °C dehors)", layers: couches.map(a0 => new Fig.Layer(name: a0.nom, e: a0.e, r: a0.R)), rsi: rs.rsi, rse: rs.rse, ti: 20, te: 0)];
            r.notes = ["Seuils RT existant : murs 2,9 ; toiture-terrasse 3,3 ; rampants 4,4 ; combles perdus 4,8 ; planchers bas 2,7 m²·K/W (arrêté du 22 mars 2017).", "Seuils des aides (R de l'isolant) : murs 3,7 ; rampants 6 ; combles perdus 7 ; planchers bas 3 ; toiture-terrasse 4,5 m²·K/W.", "En construction neuve, la RE2020 n'impose pas de R par paroi : l'exigence porte sur le Bbio et le ratio de ponts thermiques ; U ≈ 0,20 à 0,25 W/(m²·K) pour un mur est un ordre de grandeur courant."];
            return r;
        }
    }
    public sealed class IsoPlaco : Calculator {
        public override string id => "iso.placo";
        public override string title => "Cloison et doublage en plaques de plâtre : quantités";
        public override Category category => Cat.isolation;
        public override string summary => "Nombre de plaques, rails, montants, vis, bandes et enduit pour une cloison ou un doublage sur ossature métallique.";
        public override List<string> references => ["NF DTU 25.41 (ouvrages en plaques de plâtre) : entraxe des montants 0,60 m ou 0,40 m, vissage tous les 0,30 m au plus en paroi verticale", "NF EN 520 (plaques de plâtre), NF EN 14195 (profilés métalliques)", "Documentations Placo / Knauf (consommations de bandes et d'enduit)"];
        public override List<string> limits => ["Hauteur limitée à la hauteur maximale de l'ossature choisie (voir tableaux de hauteurs limites des avis techniques)", "Ouvertures déduites en surface ; renforts d'huisserie comptés à 2 montants par ouverture", "Consommations de bandes et d'enduit : ratios moyens de fabricants (+10 % de pertes)"];
        public override List<Field> fields => [Field.choice("type", "Ouvrage", [new Choice("cloison", "Cloison (2 parements)"), new Choice("doublage", "Doublage sur ossature (1 parement)")], "cloison", group: "Ouvrage"), Field.number("longueur", "Longueur", unit: "m", 5, min: 0.1, step: 0.1, group: "Ouvrage"), Field.number("hauteur", "Hauteur", unit: "m", 2.5, min: 0.5, step: 0.05, group: "Ouvrage"), Field.number("nbOuv", "Nombre d'ouvertures (portes)", unit: "", 1, min: 0, step: 1, group: "Ouvrage"), Field.number("surfOuv", "Surface totale des ouvertures", unit: "m²", 1.6, min: 0, step: 0.1, group: "Ouvrage"), Field.choice("plis", "Plaques par parement", [new Choice("1", "1 plaque (BA13)"), new Choice("2", "2 plaques (2 × BA13)")], "1", group: "Ossature et plaques"), Field.choice("entraxe", "Entraxe des montants", [new Choice("0.6", "0,60 m"), new Choice("0.4", "0,40 m")], "0.6", group: "Ossature et plaques"), Field.choice("hp", "Hauteur des plaques (largeur 1,20 m)", [new Choice("2.5", "2,50 m"), new Choice("2.6", "2,60 m"), new Choice("2.7", "2,70 m"), new Choice("2.8", "2,80 m"), new Choice("3", "3,00 m")], "2.5", group: "Ossature et plaques"), Field.number("lRail", "Longueur des rails", unit: "m", 3, min: 1, step: 0.5, group: "Ossature et plaques"), ];
        public override CalcResult compute(Inputs i) {
            var L = i.num("longueur");
            var H = i.num("hauteur");
            var faces = i.str("type") == "doublage" ? 1.0 : 2.0;
            var plis = i.str("plis") == "2" ? 2.0 : 1.0;
            var e = i.str("entraxe") == "0.4" ? 0.4 : 0.6;
            var hp = Double(i.str("hp")) ?? 2.5;
            var nOuv = max(0, i.num("nbOuv").rounded());
            var Sov = max(0, i.num("surfOuv"));
            var lRail = i.num("lRail");
            if (!((L > 0) && (H > 0) && (lRail > 0) && (hp > 0))) {
                return CalcResult.failure("Longueur, hauteur et longueurs de profilés doivent être positives.");
            }
            var Sface = L * H - Sov;
            if (!(Sface > 0)) {
                return CalcResult.failure("La surface des ouvertures dépasse la surface de l'ouvrage.");
            }
            var nCol = ceil(L / 1.2 - 1e-9);
            var nRang = ceil(H / hp - 1e-9);
            var deduc = floor(Sov / (1.2 * hp));
            var plaquesPli = max(1, nCol * nRang - deduc);
            var nPlaques = plaquesPli * faces * plis;
            var nRails = ceil(2 * L / lRail - 1e-9);
            var nMontants = ceil(L / e - 1e-9) + 1 + 2 * nOuv;
            var fixRails = ceil(2 * L / 0.6 - 1e-9) + 2;
            var montantsParPlaque = 1.2 / e + 1;
            var visExt = montantsParPlaque * (hp / 0.30 + 1) / (1.2 * hp);
            var visInt = montantsParPlaque * (hp / 0.60 + 1) / (1.2 * hp);
            var nVis = ceil((visExt + (plis == 2 ? visInt : 0)) * Sface * faces * 1.10);
            var jointsFace = (nCol - 1) * H + (nRang - 1) * L;
            var bande = jointsFace * faces * 1.10;
            var enduit = (0.35 * Sface * faces + (plis == 2 ? 0.15 * Sface * faces : 0)) * 1.10;
            var isolantM2 = L * H - Sov;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: $"Plaques 1,20 × {(Fmt.n(hp, 2))} m", value: Fmt.n(nPlaques, 0), unit: "u", highlight: true), new KeyResult(label: "Montants (renforts inclus)", value: Fmt.n(nMontants, 0), unit: "u"), new KeyResult(label: $"Rails de {(Fmt.n(lRail, 2))} m", value: Fmt.n(nRails, 0), unit: "u"), new KeyResult(label: "Vis TTPC", value: Fmt.n(nVis, 0), unit: "u"), new KeyResult(label: "Bande à joint", value: Fmt.n(ceil(bande), 0), unit: "m"), new KeyResult(label: "Enduit à joint", value: Fmt.n(enduit, 1), unit: "kg"), new KeyResult(label: "Fixations de rails (chevilles)", value: Fmt.n(fixRails, 0), unit: "u"), new KeyResult(label: "Isolant (si cavité garnie)", value: Fmt.n(isolantM2, 1), unit: "m²"), ];
            if (H > hp) {
                r.checks.append(new Check(label: "Hauteur supérieure à la plaque : joints horizontaux à décaler et à traiter", computed: Fmt.u(H, "m"), limit: "≤ " + Fmt.u(hp, "m"), status: Status.warning));
            }
            if (faces == 2 && e == 0.6) {
                r.checks.append(checkLE("Hauteur de l'ouvrage (cloison 72/48 ou 98/48, entraxe 0,60)", H, plis == 2 ? 3.15 : 2.60, unit: "m", decimals: 2));
            }
            r.steps = [new Step(label: "Calepinage d'un pli", formula: "n = ⌈L / 1,20⌉ × ⌈H / hp⌉ − ⌊S ouv / (1,20 × hp)⌋", substituted: $"n = {(Fmt.n(nCol, 0))} × {(Fmt.n(nRang, 0))} − {(Fmt.n(deduc, 0))}", result: $"{(Fmt.n(plaquesPli, 0))} plaques par pli"), new Step(label: "Total des plaques", formula: "N = n × parements × plis", substituted: $"N = {(Fmt.n(plaquesPli, 0))} × {(Fmt.n(faces, 0))} × {(Fmt.n(plis, 0))}", result: $"N = {(Fmt.n(nPlaques, 0))}"), new Step(label: "Montants", formula: "Nm = ⌈L / e⌉ + 1 + 2 × n ouv", substituted: $"Nm = ⌈{(Fmt.n(L))} / {(Fmt.n(e, 2))}⌉ + 1 + 2 × {(Fmt.n(nOuv, 0))}", result: $"Nm = {(Fmt.n(nMontants, 0))}"), new Step(label: "Rails (haut et bas)", formula: "Nr = ⌈2 L / l rail⌉", substituted: $"Nr = ⌈2 × {(Fmt.n(L))} / {(Fmt.n(lRail))}⌉", result: $"Nr = {(Fmt.n(nRails, 0))}"), new Step(label: "Vis (pas 0,30 m pli de parement, 0,60 m pli intérieur, +10 %)", formula: "Nv = (1,2/e + 1)(hp/0,30 + 1)/(1,2 hp) × S × parements × 1,10", substituted: $"{(Fmt.n(visExt, 1))} vis/m²{(plis == 2 ? $" + {(Fmt.n(visInt, 1))} vis/m²" : "")} × {(Fmt.n(Sface, 2))} m² × {(Fmt.n(faces, 0))} × 1,10", result: $"Nv = {(Fmt.n(nVis, 0))}"), new Step(label: "Bande et enduit (+10 %)", formula: "bande = [(nc − 1) H + (nr − 1) L] × parements ; enduit = 0,35 kg/m² par parement (+0,15 kg/m² pli intérieur)", substituted: $"bande = [{(Fmt.n(nCol - 1, 0))} × {(Fmt.n(H))} + {(Fmt.n(nRang - 1, 0))} × {(Fmt.n(L))}] × {(Fmt.n(faces, 0))} × 1,10", result: $"{(Fmt.n(bande, 1))} m ; {(Fmt.n(enduit, 1))} kg"), ];
            r.notes = ["Joints du pli intérieur (2 plis) remplis d'enduit sans bande, décalés par rapport à ceux du parement.", "Bande : rouleaux usuels de 23, 75 ou 150 m ; enduit en seaux de 20 à 25 kg.", "Vérifier la hauteur limite selon le type de montant (M48, M70, M90), l'entraxe et le nombre de plaques dans l'avis technique du système."];
            return r;
        }
    }
    public static double isoPsat(double t) {
        return t >= 0 ? 610.5 * exp(17.269 * t / (237.3 + t)) : 610.5 * exp(21.875 * t / (265.5 + t));
    }
    public sealed class IsoGlaser : Calculator {
        public override string id => "iso.condensation-glaser";
        public override string title => "Risque de condensation dans une paroi";
        public override Category category => Cat.isolation;
        public override string summary => "Profil de température et de pression de vapeur dans une paroi multicouche, et détection de condensation interstitielle par la méthode de Glaser.";
        public override List<string> references => ["NF EN ISO 13788:2013 § 6 et annexe A (méthode de Glaser, condensation interstitielle)", "NF EN ISO 13788 annexe E (pression de vapeur saturante)", "NF EN ISO 10456:2008 (facteurs de résistance à la diffusion de vapeur μ)", "NF EN ISO 6946:2017 (résistances thermiques, Rsi/Rse)"];
        public override List<string> limits => ["Méthode de Glaser : régime permanent, diffusion unidirectionnelle, pas de transport capillaire ni d'eau liquide, pas d'hygroscopicité des matériaux", "Résultat à interpréter mois par mois : un calcul ponctuel ne remplace pas le bilan annuel de l'ISO 13788 (évaporation estivale)", "Résistances superficielles à la diffusion négligées (ISO 13788 § 6.2)", "Pour les parois à forte capacité hygroscopique (bois, ouate), préférer une simulation hygrothermique (EN 15026)"];
        public override List<Field> fields => [Field.choice("flux", "Sens du flux", [new Choice("horizontal", "Horizontal — mur (Rsi 0,13 / Rse 0,04)"), new Choice("montant", "Ascendant — toiture (Rsi 0,10 / Rse 0,04)"), new Choice("descendant", "Descendant — plancher (Rsi 0,17 / Rse 0,04)")], "horizontal", group: "Ambiances"), Field.number("tint", "Température intérieure", unit: "°C", 20, min: - 20, max: 60, step: 0.5, group: "Ambiances"), Field.number("hrint", "Humidité relative intérieure", unit: "%", 60, min: 1, max: 100, step: 1, group: "Ambiances", help: "Logement : 50 à 65 % (classe d'hygrométrie 3 de l'ISO 13788 pour un logement courant)"), Field.number("text", "Température extérieure", unit: "°C", 0, min: - 40, max: 50, step: 0.5, group: "Ambiances"), Field.number("hrext", "Humidité relative extérieure", unit: "%", 80, min: 1, max: 100, step: 1, group: "Ambiances"), .. isoChampsCouches([("ba13", 12.5), ("pv", 0.2), ("ldv", 120), ("parpaing", 200), ("enduit_ciment", 15)], avecMu: true)];
        public override CalcResult compute(Inputs i) {
            var lu = isoLireCouches(i, avecMu: true);
            if ((lu.erreur) is {} e) {
                return CalcResult.failure(e);
            }
            var c = lu.couches;
            var rs = isoRs(i.str("flux"));
            var Ti = i.num("tint");
            var Te = i.num("text");
            var hri = min(max(i.num("hrint"), 1), 100) / 100;
            var hre = min(max(i.num("hrext"), 1), 100) / 100;
            var Rt = rs.rsi + c.reduce(0.0, (a0, a1) => a0 + a1.R) + rs.rse;
            var sdT = c.reduce(0.0, (a0, a1) => a0 + a1.sd);
            if (!((Rt > 0) && (sdT > 0))) {
                return CalcResult.failure("Résistances ou épaisseurs de diffusion nulles.");
            }
            if (abs(Ti - Te) < 0.1) {
                return CalcResult.failure("Les températures intérieure et extérieure doivent différer d'au moins 0,1 K.");
            }
            var pi = hri * isoPsat(Ti);
            var pe = hre * isoPsat(Te);
            List<double> T = [];
            List<double> P = [];
            List<double> Psat = [];
            var Rcum = rs.rsi;
            var sdCum = 0.0;
            double temp(double R) {
                return Ti - (R / Rt) * (Ti - Te);
            }
            T.append(temp(Rcum));
            P.append(pi - 0 * (pi - pe));
            Psat.append(isoPsat(T [0]));
            foreach (var k in c.indices()) {
                Rcum += c [k].R;
                sdCum += c [k].sd;
                var t = temp(Rcum);
                T.append(t);
                P.append(pi - (sdCum / sdT) * (pi - pe));
                Psat.append(isoPsat(t));
            }
            var U = 1 / Rt;
            List<int> condenseIdx = [];
            foreach (var k in P.indices()) {
                if (!(P [k] > Psat [k] + 1e-6)) continue;
                condenseIdx.append(k);
            }
            var margeMin = zip(Psat, P).map(t_ => t_.Item1 - t_.Item2).minV() ?? 0;
            var hrSurf = Psat [0] > 0 ? pi / Psat [0] : 0;
            var fRsi = (Ti - Te) != 0 ? (T [0] - Te) / (Ti - Te) : 0;
            var tsiMoisi = Ti - (1 - fRsi) * (Ti - Te);
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Condensation interstitielle", value: condenseIdx.isEmpty() ? "Non" : $"Oui ({(condenseIdx.count())} interface(s))", unit: "", highlight: true), new KeyResult(label: "Marge minimale psat − p", value: Fmt.n(margeMin, 0), unit: "Pa"), new KeyResult(label: "Sd total de la paroi", value: Fmt.n(sdT, 2), unit: "m"), new KeyResult(label: "Coefficient U", value: Fmt.n(U, 3), unit: "W/(m²·K)"), new KeyResult(label: "Température de surface intérieure", value: Fmt.n(T [0], 1), unit: "°C"), new KeyResult(label: "HR à la surface intérieure", value: Fmt.pct(hrSurf * 100, 0), unit: ""), ];
            r.checks = [new Check(label: "Absence de condensation interstitielle (p ≤ psat à chaque interface)", computed: condenseIdx.isEmpty() ? "p < psat partout" : $"p > psat aux interfaces {(condenseIdx.map(a0 => Str(a0)).joined(", "))}", limit: "p ≤ psat", status: condenseIdx.isEmpty() ? (margeMin < 150 ? Status.warning : Status.ok) : Status.fail), checkLE("HR à la surface intérieure (risque de moisissure ISO 13788 § 5)", hrSurf * 100, 80, unit: "%", decimals: 0, warnAbove: 0.9), ];
            List<List<string>> rows = [];
            rows.append(["Surface int.", Fmt.n(T [0], 1), Fmt.n(Psat [0], 0), Fmt.n(P [0], 0), "0", P [0] > Psat [0] ? "Condensation" : "Sec"]);
            foreach (var k in c.indices()) {
                rows.append([$"Après {(k + 1)}. {(c [k].nom)}", Fmt.n(T [k + 1], 1), Fmt.n(Psat [k + 1], 0), Fmt.n(P [k + 1], 0), Fmt.n(c [k].sd, 2), P [k + 1] > Psat [k + 1] ? "Condensation" : "Sec"]);
            }
            r.tables = [new ResultTable(title: "Profil de Glaser (de l'intérieur vers l'extérieur)", headers: ["Interface", "θ (°C)", "psat (Pa)", "p (Pa)", "Sd couche (m)", "État"], rows: rows, highlightRow: condenseIdx.firstV()), ];
            r.steps = [new Step(label: "Résistance totale et flux (ISO 6946)", formula: "RT = Rsi + Σ ej/λj + Rse", substituted: $"RT = {(Fmt.n(rs.rsi, 2))} + {(Fmt.n(Rt - rs.rsi - rs.rse, 3))} + {(Fmt.n(rs.rse, 2))}", result: $"RT = {(Fmt.n(Rt, 3))} m²·K/W  →  U = {(Fmt.n(U, 3))} W/(m²·K)"), new Step(label: "Température à une interface", formula: "θj = θi − (ΣR de θi à j / RT) × (θi − θe)", substituted: $"θ1 = {(Fmt.n(Ti, 1))} − ({(Fmt.n(rs.rsi, 2))} / {(Fmt.n(Rt, 3))}) × ({(Fmt.n(Ti, 1))} − {(Fmt.n(Te, 1))})", result: $"θ surface int. = {(Fmt.n(T [0], 1))} °C"), new Step(label: "Pressions de vapeur des ambiances", formula: "p = HR × psat(θ) ; psat = 610,5 exp(17,269 θ/(237,3+θ))", substituted: $"pi = {(Fmt.pct(hri * 100, 0))} × {(Fmt.n(isoPsat(Ti), 0))} ; pe = {(Fmt.pct(hre * 100, 0))} × {(Fmt.n(isoPsat(Te), 0))}", result: $"pi = {(Fmt.n(pi, 0))} Pa ; pe = {(Fmt.n(pe, 0))} Pa"), new Step(label: "Épaisseur d'air équivalente", formula: "Sd = Σ μj × ej", substituted: c.map(a0 => $"{(Fmt.n(a0.mu, 0))}×{(Fmt.n(a0.e, 4))}").joined(" + "), result: $"Sd = {(Fmt.n(sdT, 2))} m"), new Step(label: "Pression partielle à une interface (linéaire en Sd)", formula: "pj = pi − (ΣSd de i à j / Sd total) × (pi − pe)", substituted: "profil tabulé ci-dessus", result: condenseIdx.isEmpty() ? "p < psat sur toutes les interfaces" : "p > psat : condensation"), ];
            var notes = new[] { $"Facteur de température de la surface intérieure fRsi = {(Fmt.n(fRsi, 2))} (θsi = {(Fmt.n(tsiMoisi, 1))} °C).", "Un pare-vapeur se place du côté chaud (intérieur) : règle usuelle Sd intérieur ≥ 5 × Sd extérieur pour les parois à ossature.", "Le calcul est fait pour un seul couple de conditions : refaire le calcul pour le mois le plus froid." }.ToList();
            if (!condenseIdx.isEmpty()) {
                notes.insert("Condensation prévue : renforcer le frein-vapeur côté intérieur, réduire l'humidité intérieure (ventilation) ou augmenter la perméance des couches extérieures.", at: 0);
            }
            r.notes = notes;
            return r;
        }
    }
    public static readonly List<(string id, string label, double iti, double ite)> isoPontsTypes = [("plancher_inter", "Plancher intermédiaire / mur (refend de dalle)", 0.75, 0.10), ("plancher_bas", "Plancher bas / mur (dalle sur terre-plein ou vide sanitaire)", 0.55, 0.15), ("plancher_haut", "Plancher haut / mur (toiture-terrasse ou plafond)", 0.60, 0.10), ("mur_refend", "Mur de refend / mur extérieur", 0.45, 0.05), ("angle_sortant", "Angle sortant de deux murs extérieurs", 0.10, - 0.05), ("menuiserie_tableau", "Liaison menuiserie / tableau de baie", 0.25, 0.10), ("menuiserie_appui", "Liaison menuiserie / appui de baie", 0.35, 0.12), ("menuiserie_linteau", "Liaison menuiserie / linteau (coffre de volet)", 0.40, 0.15), ("balcon", "Balcon ou loggia en console (dalle traversante)", 0.90, 0.60), ("acrotere", "Acrotère de toiture-terrasse", 0.70, 0.30), ("autre", "Autre liaison (Ψ saisi)", 0, 0), ];
    public static List<Choice> isoPontsChoices => isoPontsTypes.map(a0 => new Choice(a0.id, a0.label));
    public sealed class IsoPontsThermiques : Calculator {
        public override string id => "iso.ponts-thermiques";
        public override string title => "Ponts thermiques linéiques Ψ et ratio moyen";
        public override Category category => Cat.isolation;
        public override string summary => "Déperditions par ponts thermiques linéiques (jusqu'à 6 liaisons) et ratio de transmission thermique linéique moyen comparé à l'exigence RE2020.";
        public override List<string> references => ["Règles Th-Bât, fascicule 5 « Ponts thermiques » (valeurs par défaut de Ψ)", "Arrêté du 4 août 2021 (RE2020), exigences de moyens : ratio de transmission thermique linéique moyen global ratio_Ψ ≤ 0,33 W/(m²SRT·K) et Ψ9 moyen des liaisons plancher intermédiaire / mur ≤ 0,6 W/(m·K)", "NF EN ISO 10211:2017 (calcul numérique des ponts thermiques)", "NF EN ISO 14683:2017 (valeurs par défaut de Ψ)"];
        public override List<string> limits => ["Les Ψ par défaut sont majorants : un calcul ISO 10211 (ou un justificatif de système) donne des valeurs plus favorables", "Ponts thermiques ponctuels (χ) non comptés : négligeables si leur densité reste faible (ISO 14683)", "Ratio RE2020 calculé sur la surface de référence saisie (SRT) ; l'exigence réglementaire se vérifie sur la SRT du permis de construire"];
        public override List<Field> fields { get {
                List<Field> f = [Field.choice("iso", "Position de l'isolant", [new Choice("iti", "Isolation par l'intérieur (ITI)"), new Choice("ite", "Isolation par l'extérieur (ITE) ou répartie")], "ite", group: "Projet"), Field.number("srt", "Surface de référence SRT (ou surface habitable)", unit: "m²", 100, min: 1, step: 1, group: "Projet"), Field.number("dtbase", "Écart de température de base Δθ", unit: "K", 24, min: 1, step: 1, group: "Projet", help: "Par exemple 19 °C intérieur − (−5 °C) extérieur = 24 K"), ];
                List<(string, double, double)> defs = [("plancher_inter", 30, 0.75), ("plancher_bas", 36, 0.55), ("plancher_haut", 36, 0.60), ("menuiserie_tableau", 24, 0.25), ("autre", 0, 0.10), ("autre", 0, 0.10), ];
                for (int k = 1; k <= 6; k++) {
                    var g = $"Liaison {(k)}";
                    var d = defs [k - 1];
                    f.append(Field.choice($"type{(k)}", "Type de liaison", isoPontsChoices, d.Item1, group: g));
                    f.append(Field.number($"lg{(k)}", "Longueur", unit: "m", d.Item2, min: 0, step: 0.5, group: g));
                    f.append(Field.number($"psi{(k)}", "Ψ si « Autre »", unit: "W/(m·K)", d.Item3, min: 0, step: 0.01, group: g));
                }
                return f;
        } }
        public override CalcResult compute(Inputs i) {
            var ite = i.str("iso") == "ite";
            var srt = i.num("srt");
            var dt = i.num("dtbase");
            if (!(srt > 0)) {
                return CalcResult.failure("La surface de référence doit être positive.");
            }
            if (!(dt > 0)) {
                return CalcResult.failure("L'écart de température doit être positif.");
            }
            // (structure locale Swift « Ligne » → classe IsoLigne du module)
            List<Ligne> lignes = [];
            var psiPlancherInter = 0.0;
            for (int k = 1; k <= 6; k++) {
                var id = i.str($"type{(k)}");
                if (!((isoPontsTypes.firstV(a0 => a0.id == id)) is {} t)) {
                    continue;
                }
                var L = i.num($"lg{(k)}");
                if (L <= 0) {
                    continue;
                }
                var psi = id == "autre" ? i.num($"psi{(k)}") : (ite ? t.ite : t.iti);
                if (psi < - 1 || psi > 3) {
                    return CalcResult.failure($"Liaison {(k)} : valeur de Ψ hors plage plausible (−1 à 3 W/(m·K)).");
                }
                if (id == "plancher_inter") {
                    psiPlancherInter = max(psiPlancherInter, psi);
                }
                lignes.append(new Ligne(label: t.label, L: L, psi: psi));
            }
            if (lignes.isEmpty()) {
                return CalcResult.failure("Aucune liaison saisie : renseigner au moins une longueur positive.");
            }
            var Hpt = lignes.reduce(0.0, (a0, a1) => a0 + a1.H);
            var ratio = Hpt / srt;
            var longTot = lignes.reduce(0.0, (a0, a1) => a0 + a1.L);
            var psiMoyen = longTot > 0 ? Hpt / longTot : 0;
            var deperdition = Hpt * dt;
            var kwhAn = deperdition * 2400.0 / 1000;
            var r = new CalcResult();
            r.keyResults = [new KeyResult(label: "Ratio de ponts thermiques", value: Fmt.n(ratio, 3), unit: "W/(m²·K)", highlight: true), new KeyResult(label: "Déperdition linéique HΨ", value: Fmt.n(Hpt, 2), unit: "W/K"), new KeyResult(label: "Déperdition au Δθ de base", value: Fmt.n(deperdition, 0), unit: "W"), new KeyResult(label: "Ψ moyen pondéré", value: Fmt.n(psiMoyen, 3), unit: "W/(m·K)"), new KeyResult(label: "Longueur totale de liaisons", value: Fmt.n(longTot, 1), unit: "m"), new KeyResult(label: "Ordre de grandeur annuel", value: Fmt.n(kwhAn, 0), unit: "kWh/an"), ];
            r.checks = [checkLE("Ratio linéique moyen global ratio_Ψ (RE2020)", ratio, 0.33, unit: "W/(m²·K)", decimals: 3, warnAbove: 0.85), ];
            if (psiPlancherInter > 0) {
                r.checks.append(checkLE("Ψ9 liaison plancher intermédiaire / mur (RE2020)", psiPlancherInter, 0.60, unit: "W/(m·K)", decimals: 2, warnAbove: 0.85));
            }
            List<List<string>> rows = [];
            foreach (var l in lignes) {
                rows.append([l.label, Fmt.n(l.L, 1), Fmt.n(l.psi, 3), Fmt.n(l.H, 2), Fmt.pct(Hpt > 0 ? 100 * l.H / Hpt : 0, 0)]);
            }
            rows.append(["Total", Fmt.n(longTot, 1), "—", Fmt.n(Hpt, 2), "100 %"]);
            r.tables = [new ResultTable(title: $"Détail des liaisons ({(ite ? "ITE / isolation répartie" : "ITI")})", headers: ["Liaison", "L (m)", "Ψ (W/(m·K))", "L·Ψ (W/K)", "Part"], rows: rows, highlightRow: rows.count() - 1)];
            r.steps = [new Step(label: "Déperdition d'un pont thermique linéique", formula: "Hψ,j = Lj × Ψj", substituted: lignes.map(a0 => $"{(Fmt.n(a0.L, 1))}×{(Fmt.n(a0.psi, 3))}").joined(" + "), result: $"HΨ = {(Fmt.n(Hpt, 2))} W/K"), new Step(label: "Ratio de transmission thermique linéique moyen", formula: "ratioΨ = Σ (Lj × Ψj) / SRT", substituted: $"ratioΨ = {(Fmt.n(Hpt, 2))} / {(Fmt.n(srt, 1))}", result: $"ratioΨ = {(Fmt.n(ratio, 3))} W/(m²·K)"), new Step(label: "Déperdition au régime de base", formula: "Φ = HΨ × Δθ", substituted: $"Φ = {(Fmt.n(Hpt, 2))} × {(Fmt.n(dt, 0))}", result: $"Φ = {(Fmt.n(deperdition, 0))} W"), ];
            r.notes = ["Pour mémoire, exigence RT2012 : ratio_Ψ ≤ 0,28 W/(m²SRT·K). Valeurs par défaut Th-U fascicule 5 ; en ITE les Ψ chutent fortement (plancher intermédiaire 0,75 → 0,10 W/(m·K)).", "Les ponts thermiques représentent couramment 20 à 30 % des déperditions de l'enveloppe d'un bâtiment isolé par l'intérieur.", "L'estimation annuelle (2 400 h équivalentes pleine charge) n'est qu'un ordre de grandeur, non une méthode réglementaire."];
            return r;
        }
    }
}
