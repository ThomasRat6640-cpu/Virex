using static Virex.Core.PidCalc;
// Porté depuis Sources/Virex/Modules (Swift). Les calculs se corrigent ici, pas dans les interfaces.
namespace Virex.Core;

public static partial class PidGen
{
    public static class SchemaGenerator {
        public sealed class Production {
            public readonly string rawValue; Production(string r) { rawValue = r; }
            public static readonly Production chaudiere = new("chaudière"), pac = new("pompe à chaleur"), reseau = new("réseau de chaleur (échangeur)"), groupeFroid = new("groupe froid");
        }
        public sealed class Emetteur {
            public string nom;
            public double kW;
            public Emetteur(string nom, double kW) {
                this.nom = nom;
                this.kW = kW;
            }
        }
        public sealed class Comprehension {
            public bool frigo = false;
            /// Lecture de la demande de froid (Froid/Demande.cs) : fluide, montage reconnu ou non.
            public Froid.Lecture? froid = null;
            public Production? production = null;
            public string combustible = "";
            public double? puissance = null;
            /// Faux si la puissance n'est pas dans le texte : elle se calcule (déperditions, besoins), on ne l'affiche pas.
            public bool puissanceDonnee = true;
            public List<Emetteur> radiateurs = [];
            public List<Emetteur> planchers = [];
            public List<Emetteur> batteries = [];
            public int etages = 1;
            public bool v3v = false;
            public SymbolKind? decouplage = null;
            public bool echangeur = false;
            public bool ecs = false;
            public double ballonL = 200;
            public bool bouclageECS = false;
            public bool solaire = false;
            public double surfaceSolaire = 4.6;
            /// Solaire autovidangeable : sans vase, purgeur, manomètre ni clapet ; réservoir de vidange (R14 p. 15-18).
            public bool solaireAutovidangeable = false;
            public double regimeDepart = 70.0, regimeRetour = 55.0;
            public List<string> lignes = [];
            public List<string> hypotheses = [];
            public List<string> questions = [];
            public Comprehension() { }
        }
        public static readonly Dictionary<string, int> chiffres = new() { ["un"] = 1, ["une"] = 1, ["deux"] = 2, ["trois"] = 3, ["quatre"] = 4, ["cinq"] = 5, ["six"] = 6, ["sept"] = 7, ["huit"] = 8, ["neuf"] = 9, ["dix"] = 10, ["douze"] = 12 };
        public static readonly List<string> pieces = ["sejour", "salon", "salle a manger", "cuisine", "chambre", "ch", "sdb", "salle de bain", "salle d eau", "wc", "bureau", "entree", "couloir", "palier", "dressing", "buanderie", "cellier", "garage", "veranda", "mezzanine", "atelier"];
        /// Consigne donnée à l'IA en ligne qui lit un plan papier (photo, scan, PDF) : elle rend une description
        /// dans les mots que le générateur comprend. La même consigne sert au Mac et à Windows.
        public static readonly string consigneLecturePlan = """
            Tu es hydraulicien en génie climatique. On te montre un schéma hydraulique ou frigorifique : croquis à la main, photo de plan ou schéma de fabricant.
            Lis-le et décris l'installation en français, sur UNE seule ligne, avec uniquement les mots de cette liste, séparés par des virgules :
            - production : « chaudière gaz », « chaudière fioul », « chaudière granulés », « pompe à chaleur », « sous-station réseau de chaleur », « groupe froid eau glacée » ;
            - découplage : « bouteille de découplage », « ballon tampon » ;
            - émetteurs : « N radiateurs » ou un par un « séjour 2500 W », « N circuits plancher chauffant », « CTA nom 30 kW », « aérotherme nom 20 kW », « batterie nom 15 kW » ;
            - eau chaude : « ballon ECS 300 L », « bouclage », « solaire 4 m2 » ;
            - régime de température : « 70/50 » ;
            - froid à détente directe : « chambre froide 6 kW au R32 » (ou R290, R410A, R134a, R744).
            Règles : n'écris une puissance, un volume ou un régime que s'il est lisible sur le plan. N'invente aucune valeur : une puissance se calcule, elle ne se devine pas. Compte les émetteurs réellement dessinés.
            Après cette ligne, ajoute au plus 6 lignes qui commencent par « À vérifier : » pour ce que tu vois sur le plan et que la liste ne permet pas de dire (plusieurs chaudières, vanne particulière, échangeur, pompe double, texte illisible…).
            N'écris rien d'autre : pas d'introduction, pas de titre, pas de mise en forme.
            """ + "\n\n" + SavoirHydro.lecture;
        /// Mots du métier reconnus : une faute de frappe proche est ramenée au bon mot (« radiatuer », « balon », « chiler »).
        public static readonly List<string> vocabulaire = ["chaudiere", "chaudieres", "radiateur", "radiateurs", "plancher", "planchers", "chauffant", "ballon", "ballons", "tampon", "bouteille", "decouplage", "echangeur", "solaire", "capteur", "capteurs", "circuit", "circuits", "batterie", "batteries", "groupe", "froid", "froide", "glacee", "chambre", "compresseur", "pompe", "chaleur", "sanitaire", "bouclage", "vanne", "voies", "etage", "etages", "niveau", "niveaux", "condensation", "granule", "granules", "fioul", "chiller", "refroidisseur", "ventilo", "aerotherme", "frigorifique", "melange", "reseau", "boucle"];
        /// Mots courants corrects, à ne jamais « corriger ».
        public static readonly List<string> motsSurs = ["chauffage", "chauffe", "distribution", "production", "installation", "appartement", "batiment", "maison", "logement", "positive", "negative", "electrique", "appoint", "thermostatique", "collecteur", "primaire", "secondaire", "depart", "retour", "puissance", "besoin", "total", "station", "avec", "pour", "dans"];
        static int distance(string a, string b) {
            var d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++)
                for (int j = 1; j <= b.Length; j++) {
                    int c = a[i - 1] == b[j - 1] ? 0 : 1;
                    d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + c);
                    if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
                }
            return d[a.Length, b.Length];
        }
        /// Texte normalisé dont les fautes de frappe sur les mots du métier sont corrigées (1 lettre, 2 pour les mots de 9 lettres et plus).
        public static string corriger(string t) {
            return string.Join(" ", t.Split(' ').Select(m => {
                if (m.Length < 5 || !m.All(char.IsLetter) || vocabulaire.Contains(m) || motsSurs.Contains(m) || pieces.Contains(m)) return m;
                var racine = m.EndsWith('s') || m.EndsWith('x') ? m[..^1] : m;
                if (vocabulaire.Contains(racine) || motsSurs.Contains(racine) || pieces.Contains(racine)) return m;
                int seuil = m.Length >= 9 ? 2 : 1;
                var proches = vocabulaire.Where(v => v[0] == m[0] && Math.Abs(v.Length - m.Length) <= seuil).Select(v => (v, d: distance(m, v))).Where(x => x.d <= seuil).OrderBy(x => x.d).ToList();
                return proches.Count > 0 && (proches.Count == 1 || proches[0].d < proches[1].d || proches[0].v + "s" == proches[1].v || proches[1].v + "s" == proches[0].v) ? proches[0].v : m;
            }));
        }
        public static Comprehension analyser(string texte) {
            var t = corriger(Assistant.norm(texte).replacingOccurrences(",", " , ").replacingOccurrences(";", " ; "));
            var w = t.split(" ").map(a0 => Str(a0).trimmingCharacters(@in: new CharacterSet(charactersIn: ".:!?()"))).filter(a0 => !a0.isEmpty());
            var c = new Comprehension();
            bool has(params string[] k) {
                return k.contains(a0 => t.contains(a0));
            }
            double? nombre(string s) {
                return Double(s.replacingOccurrences(",", ".")) ?? chiffres.getV(s).map(x => (double)x);
            }
            int? nombreAvant(List<string> mots) {
                foreach (var (k, mot) in w.enumerated()) {
                    if (!(mots.contains(a0 => mot.hasPrefix(a0)))) continue;
                    foreach (var j in stride(k - 1, max(0, k - 3), - 1)) {
                        if ((nombre(w [j])) is {} n) {
                            return Int(n);
                        }
                    }
                }
                return null;
            }
            double? valeur(List<string> unites) {
                foreach (var (k, mot) in w.enumerated()) {
                    foreach (var u in unites) {
                        if ((mot == u) && (k > 0) && ((Double(w [k - 1].replacingOccurrences(",", "."))) is {} v)) {
                            return v;
                        }
                        if (mot.hasSuffix(u) && ((Double(mot.dropLast(u.count()))) is {} v2)) {
                            return v2;
                        }
                    }
                }
                return null;
            }
            // Froid (décision Thomas) : une demande de froid ne part jamais dans l'hydraulique ; aucun fluide ni puissance par défaut
            var lf = Froid.Demande.lire(t);
            if (lf.Froid && !lf.Indirect) {
                c.frigo = true; c.froid = lf;
                c.puissance = valeur(["kw"]); c.puissanceDonnee = c.puissance != null;
                var pTxt = c.puissance is double pk ? $"{Fmt.n(pk, 1)} kW" : "puissance à calculer (bilan frigorifique)";
                c.lignes = [Froid.Demande.ligneFluide(lf)];
                if (!lf.Reconnu) c.questions.Add(Froid.Demande.nonReconnu(lf));
                if (lf.Fluide is { } ff && Froid.Fluides.remarque(ff) is { } rq) c.hypotheses.Add(rq);
                if (c.puissance == null) c.hypotheses.Add("Puissance frigorifique non donnée : à calculer avec le bilan de la chambre (calculateur « Chambre froide ») ; ni débit ni diamètre sans elle.");
                return c;
            }
            if (lf.Froid && lf.Indirect) {
                c.froid = lf;
                if (lf.Fluide != null || lf.CodeInconnu != null) c.hypotheses.Add($"Froid indirect : seul le réseau d'eau glacée ou glycolée est dessiné ; le circuit frigorifique interne du groupe ({Froid.Demande.ligneFluide(lf)}) ne l'est pas.");
            }
            if (has("groupe froid", "eau glacee", "eau glycolee", "glycol", "frigoporteur", "refroidisseur", "batterie froide", "chiller", "groupe d eau", "production de froid")) {
                c.production = Production.groupeFroid;
                c.regimeDepart = 7;
                c.regimeRetour = 12;
            } else if (has("pompe a chaleur", "pac", "aerothermie", "geothermie")) {
                c.production = Production.pac;
                c.regimeDepart = 45;
                c.regimeRetour = 38;
            } else if (has("reseau de chaleur", "sous station", "sous-station")) {
                c.production = Production.reseau;
                c.echangeur = true;
            } else if (has("chaudiere", "gaz", "fioul", "granule", "bois", "condensation")) {
                c.production = Production.chaudiere;
            }
            if (has("gaz")) {
                c.combustible = "gaz";
            } else if (has("fioul")) {
                c.combustible = "fioul";
            } else if (has("granule", "bois")) {
                c.combustible = "granulés";
            }
            if ((w.first(a0 => a0.contains("/") && a0.split("/").count() == 2)) is {} r) {
                var p_ = r.split("/").compactMapV(a0 => Double(a0));
                if ((p_.count() == 2) && (p_ [0] > p_ [1]) && (p_ [0] <= 95)) {
                    c.regimeDepart = p_ [0];
                    c.regimeRetour = p_ [1];
                }
            }
            var unitesW = new[] { "w", "watt", "watts" }.ToList();
            var unitesKW = new[] { "kw", "kilowatt", "kilowatts" }.ToList();
            double? puissanceSeg(List<string> m) {
                foreach (var (k, mot) in m.enumerated()) {
                    if (((Double(mot.replacingOccurrences(",", "."))) is {} v) && (k + 1 < m.count())) {
                        if (unitesKW.contains(m [k + 1])) {
                            return v;
                        }
                        if ((unitesW.contains(m [k + 1])) && (v >= 50)) {
                            return v / 1000;
                        }
                    }
                    if (mot.hasSuffix("kw") && ((Double(mot.dropLast(2))) is {} v3)) {
                        return v3;
                    }
                    if (mot.hasSuffix("w") && ((Double(mot.dropLast(1))) is {} v4) && (v4 >= 50)) {
                        return v4 / 1000;
                    }
                }
                return null;
            }
            string nomSeg(List<string> m, List<string> sans) {
                List<string> @out = [];
                foreach (var (k, mot) in m.enumerated()) {
                    if (unitesW.contains(mot) || unitesKW.contains(mot) || sans.contains(mot)) {
                        continue;
                    }
                    if ((Double(mot) != null) && (k + 1 < m.count()) && (unitesW.contains(m [k + 1]) || unitesKW.contains(m [k + 1]))) {
                        continue;
                    }
                    if ((mot.hasSuffix("kw") && Double(mot.dropLast(2)) != null) || (mot.hasSuffix("w") && Double(mot.dropLast(1)) != null)) {
                        continue;
                    }
                    if (mot.contains("/") || mot.hasSuffix("l") && Double(mot.dropLast(1)) != null) {
                        continue;
                    }
                    @out.append(mot);
                }
                return @out.prefix(4).joined(" ").capitalized();
            }
            var motsProd = new[] { "chaudiere", "pac", "pompe a chaleur", "groupe froid", "refroidisseur", "reseau", "sous station", "sous-station", "gaz", "fioul", "granule", "aerothermie", "geothermie", "maison", "batiment", "appartement", "besoin", "deperdition", "puissance", "total" }.ToList();
            double? pProd = default;
            var segments = t.components(separatedBy: new CharacterSet(charactersIn: ",;")).flatMap(a0 => a0.components(separatedBy: " et "));
            foreach (var sg in segments) {
                var m = sg.split(" ").map(a0 => Str(a0).trimmingCharacters(@in: new CharacterSet(charactersIn: ".:!?()"))).filter(a0 => !a0.isEmpty());
                if (!((puissanceSeg(m)) is {} kw)) {
                    continue;
                }
                var estPlancher = sg.contains("plancher") || sg.contains("sol chauffant") || sg.contains("boucle");
                var estBatterie = sg.contains("batterie") || sg.contains("cta") || sg.contains("ventilo") || sg.contains("aerotherme");
                if (!estPlancher && !estBatterie && motsProd.contains(a0 => sg.contains(a0))) {
                    if (pProd == null) {
                        pProd = kw;
                    }
                    continue;
                }
                if (sg.contains("ballon") || sg.contains("ecs") || sg.contains("solaire")) {
                    continue;
                }
                if (estPlancher) {
                    var n = nomSeg(m, sans: ["plancher", "chauffant", "sol", "boucle", "circuit", "de", "du", "en"]);
                    c.planchers.append(new Emetteur(nom: "Plancher" + (n.isEmpty() ? $" {(c.planchers.count() + 1)}" : " " + n), kW: kw));
                } else if (estBatterie) {
                    var n = nomSeg(m, sans: ["batterie", "chaude", "froide", "de", "du", "la", "le"]);
                    c.batteries.append(new Emetteur(nom: n.isEmpty() ? $"Batterie {(c.batteries.count() + 1)}" : n, kW: kw));
                } else {
                    var n = nomSeg(m, sans: ["radiateur", "radiateurs", "rad", "de", "du", "la", "le", "dans"]);
                    c.radiateurs.append(new Emetteur(nom: n.isEmpty() ? $"R{(c.radiateurs.count() + 1)}" : n, kW: kw));
                }
            }
            c.puissance = pProd;
            var nRad = nombreAvant(["radiateur"]);
            var nPC = nombreAvant(["plancher", "boucle"]);
            var nCirc = nombreAvant(["circuit"]);
            var nBat = nombreAvant(["batterie", "cta"]);
            if (has("radiateur") && c.radiateurs.isEmpty()) {
                var n = nRad ?? (has("plancher") ? 1 : (nCirc ?? 6));
                c.radiateurs = (rangeC(1, max(1, min(n, 30)))).map(a0 => new Emetteur(nom: $"R{(a0)}", kW: 0));
            }
            if (has("plancher") && c.planchers.isEmpty()) {
                var n = nCirc != null && !has("radiateur") ? nCirc.Value : (nPC.map(a0 => a0 > 6 ? 1 : a0) ?? 1);
                c.planchers = (rangeC(1, max(1, min(n, 6)))).map(a0 => new Emetteur(nom: $"Plancher {(a0)}", kW: 0));
            }
            if ((c.production == Production.groupeFroid || has("batterie") || has("cta")) && c.batteries.isEmpty()) {
                c.batteries = (rangeC(1, max(1, min(nBat ?? 2, 8)))).map(a0 => new Emetteur(nom: $"Batterie {(a0)}", kW: 0));
            }
            var nEt = nombreAvant(["etage"]);
            var nNiv = nombreAvant(["niveau"]);
            var surEt = t.contains($"sur {(nEt ?? - 1)} etage");
            c.etages = min(3, max(1, nNiv ?? (nEt.map(a0 => surEt ? a0 : a0 + 1)) ?? (has("etage", "r+1") ? 2 : (c.radiateurs.count() > 5 ? 2 : 1))));
            c.v3v = has("vanne 3 voies", "v3v", "trois voies", "melange");
            if (has("bouteille", "decouplage", "casse pression")) {
                c.decouplage = SymbolKind.bouteilleMelange;
            }
            if (has("ballon tampon", "tampon")) {
                c.decouplage = SymbolKind.ballonTampon;
            }
            c.echangeur = c.echangeur || has("echangeur");
            c.ecs = has("ballon", "ecs", "eau chaude sanitaire", "sanitaire", "chauffe eau", "preparateur") && !(has("ballon tampon") && !has("ecs", "sanitaire"));
            if (((valeur(["l", "litres"])) is {} v) && (v >= 50)) {
                c.ballonL = v;
            }
            if (c.production == Production.groupeFroid && !has("ecs", "sanitaire", "eau chaude")) {
                c.ecs = false;
            }
            c.bouclageECS = has("bouclage");
            c.solaire = has("solaire", "capteur") && c.production != Production.groupeFroid;
            if (c.solaire) {
                c.ecs = true;
            }
            if ((valeur(["m2", "m²"])) is {} a) {
                c.surfaceSolaire = a;
            }
            if (c.production == null && (c.radiateurs.count() + c.planchers.count() > 0 || (c.ecs && !c.solaire))) {
                c.production = Production.chaudiere;
                c.hypotheses.append("Production non précisée : chaudière.");
            }
            if (c.decouplage == null && c.production != Production.groupeFroid) {
                if (c.production == Production.pac) {
                    c.decouplage = SymbolKind.ballonTampon;
                    c.hypotheses.append("Pompe à chaleur : ballon tampon 4 piquages pour garantir le débit minimal et découpler.");
                } else if (!c.planchers.isEmpty() || c.v3v) {
                    c.decouplage = SymbolKind.bouteilleMelange;
                    c.hypotheses.append("Circuits à températures différentes : bouteille de découplage, une pompe par circuit.");
                }
            }
            if (c.production == Production.groupeFroid && c.decouplage == null) {
                c.decouplage = SymbolKind.ballonTampon;
            }
            var nTerm = c.radiateurs.count() + c.planchers.count() + c.batteries.count();
            var pTot = c.puissance ?? max(Double(max(nTerm, 1)) * 1.5 + (c.ecs ? 6 : 0), 10);
            if ((c.puissance == null) && (c.production != null)) {
                c.puissanceDonnee = false;
                c.hypotheses.append($"Puissance de production non donnée : elle se calcule (déperditions, besoins d'eau chaude). Débits provisoires établis avec {(Fmt.n(pTot, 0))} kW.");
            }
            c.puissance = pTot;
            var sansP = c.radiateurs.filter(a0 => a0.kW == 0).count();
            if (sansP > 0) {
                var reste = max(0, pTot - (c.ecs && c.production != Production.pac ? 0 : 0) - c.radiateurs.reduce(0.0, (a0, a1) => a0 + a1.kW));
                var partRad = c.planchers.isEmpty() ? reste : reste * 0.5;
                var v_ = max(0.5, min(2.5, partRad / Double(sansP)));
                foreach (var i in c.radiateurs.indices()) {
                    if (!(c.radiateurs [i].kW == 0)) continue;
                    c.radiateurs [i].kW = v_;
                }
                c.hypotheses.append($"Puissance des radiateurs non donnée : {(Fmt.n(v_ * 1000, 0))} W chacun en attendant le calcul des déperditions (écrire « séjour 2500 W, chambre 1200 W… » pour des valeurs réelles).");
            }
            var pcSansP = c.planchers.filter(a0 => a0.kW == 0).count();
            if (pcSansP > 0) {
                var reste = pTot - c.radiateurs.reduce(0.0, (a0, a1) => a0 + a1.kW) - c.planchers.reduce(0.0, (a0, a1) => a0 + a1.kW);
                var v_ = max(1, reste / Double(pcSansP) * 0.9);
                foreach (var i in c.planchers.indices()) {
                    if (!(c.planchers [i].kW == 0)) continue;
                    c.planchers [i].kW = v_;
                }
                c.hypotheses.append($"Puissance des planchers non précisée : {(Fmt.n(v_, 1))} kW par circuit.");
            }
            var batSansP = c.batteries.filter(a0 => a0.kW == 0).count();
            if (batSansP > 0) {
                var reste = max(pTot * 0.3, pTot - c.batteries.reduce(0.0, (a0, a1) => a0 + a1.kW));
                foreach (var i in c.batteries.indices()) {
                    if (!(c.batteries [i].kW == 0)) continue;
                    c.batteries [i].kW = reste / Double(batSansP);
                }
                c.hypotheses.append("Puissance des batteries non précisée : réparties sur la puissance de production.");
            }
            if ((c.production) is {} p) {
                c.lignes.append($"Production : {(p.rawValue)}{(c.combustible.isEmpty() ? "" : $" {(c.combustible)}")}{(c.puissanceDonnee ? $" de {(Fmt.n(pTot, 0))} kW" : " (puissance à calculer)")}, régime {(Fmt.n(c.regimeDepart, 0))}/{(Fmt.n(c.regimeRetour, 0))} °C");
            }
            if ((c.decouplage) is {} d) {
                c.lignes.append($"Découplage : {(d.nom.lowercased())}");
            }
            if (!c.radiateurs.isEmpty()) {
                c.lignes.append($"{(c.radiateurs.count())} radiateur{(c.radiateurs.count() > 1 ? "s" : "")} ({(Fmt.n(c.radiateurs.reduce(0.0, (a0, a1) => a0 + a1.kW) * 1000, 0))} W) en colonnes bitube sur {(c.etages)} niveau{(c.etages > 1 ? "x" : "")} : robinet thermostatique à l'entrée, té de réglage à la sortie de chaque radiateur (c'est lui qui équilibre), vanne d'isolement au pied de chaque colonne");
            }
            if (!c.planchers.isEmpty()) {
                c.lignes.append($"{(c.planchers.count())} circuit{(c.planchers.count() > 1 ? "s" : "")} plancher chauffant : pompe, clapet, vanne 3 voies, sonde de départ, aquastat de sécurité");
            }
            if (!c.batteries.isEmpty()) {
                c.lignes.append($"{(c.batteries.count())} batterie{(c.batteries.count() > 1 ? "s" : "")} {(c.production == Production.groupeFroid ? "froide" : "chaude")}{(c.batteries.count() > 1 ? "s" : "")} : vanne + vanne d'équilibrage à l'aller, vanne 2 voies motorisée + thermomètre + vanne au retour");
            }
            if (c.ecs) {
                c.lignes.append($"Ballon ECS de {(Fmt.n(c.ballonL, 0))} L : groupe de sécurité 7 bar, réducteur de pression, mitigeur thermostatique en sortie{(c.bouclageECS ? ", bouclage" : "")}");
            }
            if (c.solaire) {
                c.lignes.append($"Boucle solaire de {(Fmt.n(c.surfaceSolaire, 1))} m² : station (vanne, circulateur, clapet, débitmètre, vase, soupape 6 bar, manomètre), purgeur en point haut, régulateur différentiel avec sondes capteur et ballon");
            }
            if (c.production == Production.groupeFroid && ((nombreAvant(["ballon", "tampon"])) is {} nBal) && nBal > 1) {
                c.questions.append($"{nBal} ballons demandés : un seul ballon tampon est dessiné. Précisez leur rôle (tampons en série, un ballon par circuit…) puis ajoutez-les dans l'éditeur.");
            }
            if (c.production == null && c.ecs) {
                c.hypotheses.append("Pas de générateur demandé : chauffe-eau seul, appoint électrique dans le ballon.");
            }
            if (c.ecs && c.production != null) {
                c.questions.append("Logique ECS dessinée selon la pratique courante (priorité par pompe de charge) : à valider avant chantier.");
            }
            if (c.lignes.isEmpty()) {
                c.lignes.append("Rien de reconnu : décrivez la production, les émetteurs, l'eau chaude sanitaire…");
            }
            return c;
        }
        public sealed class Dir {
            public readonly int rot; public readonly (double, double) v;
            Dir(int rot, (double, double) v) { this.rot = rot; this.v = v; }
            public static readonly Dir droite = new(0, (1, 0)), gauche = new(180, (-1, 0)), haut = new(90, (0, 1)), bas = new(270, (0, -1));
        }
        public sealed class Ref {
            public UUID id;
            public int port;
            public Ref(UUID id, int port) {
                this.id = id;
                this.port = port;
            }
        }
        /// Organe d'une chaîne : en ligne (repère, Kvs), sur piquage (indication), ou espace.
        public abstract record Org {
            public sealed record o(SymbolKind k, string? lab = null, double? kv = null) : Org;
            public sealed record pique(SymbolKind k, string info = "") : Org;
            public sealed record espace(double e) : Org;
            /// Té nommé posé sur la chaîne (point de départ d'une dérivation dessinée ensuite).
            public sealed record te(string nom) : Org;
        }
        public sealed class B {
            public Schema s;
            public UUID? piquageVase;
            public Dictionary<string, UUID> tes = new();
            public B(Schema s) {
                this.s = s;
            }
            public UUID put(SymbolKind k, double x, double y, int rot = 0, string? label = null, double kW = 0, double dT = 0, string info = "", double? kvs = null) {
                var it = new SchemaItem(kind: k, x: x, y: y, rotation: rot, label: label ?? (k == SymbolKind.noeud ? "" : s.nextLabel(k)), dp: k.dpDefaut, kvs: kvs ?? k.kvsDefaut);
                it.puissance = kW;
                it.deltaT = dT;
                it.info = info;
                s.items.append(it);
                return it.id;
            }
            public UUID noeud(double x, double y) {
                return put(SymbolKind.noeud, x, y);
            }
            public UUID link(Ref a, Ref b, PipeRole role, double? bend = null) {
                var pp = new SchemaPipe(a.id, fromPort: a.port, b.id, toPort: b.port, label: role == PipeRole.signal ? "" : s.nextPipeLabel(), role: role);
                pp.bendX = bend;
                pp.indice = false;
                pp.puissance = 0;
                var pts = SchemaGeo.route(s, pp);
                double len = 0;
                for (int k = 0; k < max(0, pts.count() - 1); k++) {
                    len += hypot(pts [k + 1].x - pts [k].x, pts [k + 1].y - pts [k].y);
                }
                pp.longueur = max(0.5, (Double(len) / 25).rounded() / 2 * 2.0 / 2);
                pp.coudes = max(0, pts.count() - 2);
                s.pipes.append(pp);
                return pp.id;
            }
            public (Ref, double, double) chaine(Ref depuis, double x0, double y0, Dir d, List<Org> orgs, PipeRole role, double pas = 42) {
                var prev = depuis;
                var x = x0;
                var y = y0;
                foreach (var o in orgs) {
                    if (o is Org.espace es_) {
                        x += d.v.Item1 * es_.e;
                        y += d.v.Item2 * es_.e;
                        continue;
                    }
                    x += d.v.Item1 * pas;
                    y += d.v.Item2 * pas;
                    switch (o) {
                      case Org.o(var k, var lab, var kv): {
                        var id = put(k, x, y, rot: d.rot, label: lab, kvs: kv);
                        link(prev, new Ref(id: id, port: 0), role);
                        prev = new Ref(id: id, port: 1);
                        break; }
                      case Org.te(var nom): {
                        var n = noeud(x, y);
                        link(prev, new Ref(id: n, port: 0), role);
                        prev = new Ref(id: n, port: 0);
                        tes[nom] = n;
                        break; }
                      case Org.pique(var k, var info): {
                        var n = noeud(x, y);
                        link(prev, new Ref(id: n, port: 0), role);
                        prev = new Ref(id: n, port: 0);
                        var horiz = d == Dir.droite || d == Dir.gauche;
                        if (k == SymbolKind.vase) { piquageVase = n; vase(n, x, y, horiz, info, role); break; }
                        var h = Double(k == SymbolKind.soupape ? 20 : k.half.height);
                        var (ix, iy, r) = horiz ? (x, y + h, 0) : (x + h, y, 270);
                        var id = put(k, ix, iy, rot: r, info: info);
                        link(new Ref(id: n, port: 0), new Ref(id: id, port: 0), role);
                        break; }
                    }
                }
                return (prev, x, y);
            }
            /// Vase d'expansion piqué sur un té : vanne condamnée (cadenas), puis le vase et son robinet de purge pour contrôler le gonflage
            /// sans dépose (R1 p. 61). Le volume vient du calculateur, sinon « à calculer ».
            public UUID vase(UUID n, double x, double y, bool horiz, string info, PipeRole role) {
                var v = put(SymbolKind.vanne, horiz ? x : x + 30, horiz ? y + 30 : y, rot: horiz ? 90 : 0, info: "condamnée (cadenas)");
                link(new Ref(id: n, port: 0), new Ref(id: v, port: 0), role);
                var m = noeud(horiz ? x : x + 54, horiz ? y + 54 : y);
                link(new Ref(id: v, port: 1), new Ref(id: m, port: 0), role);
                var pg = put(SymbolKind.vanneNF, horiz ? x + 30 : x + 54, horiz ? y + 54 : y - 30, rot: horiz ? 0 : 270, label: "Purge VE", info: "contrôle du gonflage");
                link(new Ref(id: m, port: 0), new Ref(id: pg, port: 0), role);
                var (ix, iy, r) = horiz ? (x, y + 88, 0) : (x + 88, y, 270);
                var id = put(SymbolKind.vase, ix, iy, rot: r, info: info);
                link(new Ref(id: m, port: 0), new Ref(id: id, port: 0), role);
                return id;
            }
            public CGPoint port(Ref r) {
                return SchemaGeo.port(s.item(r.id)!, r.port);
            }
        }
        public static (Schema, Comprehension) generer(string texte, string? nom = null) {
            var c = analyser(texte);
            // Froid indirect : fiche hydraulique dessinée par les briques d'eau glacée (core/Froid/Indirect.cs)
            if (c.froid is { Indirect: true } li && Froid.Indirect.compte(Assistant.norm(texte))) {
                var (si, ci) = PidCompose.composer(PidCompose.lire(Froid.Indirect.fiche(Assistant.norm(texte))), nom ?? Str(texte.prefix(60)));
                ci.lignes.Insert(0, "Froid indirect : réseau d'eau " + (Assistant.norm(texte).Contains("glycol") ? "glycolée" : "glacée") + " dessiné par les briques hydrauliques ; le circuit frigorifique interne du groupe n'est pas dessiné");
                if (li.Fluide is { } fl) {
                    ci.lignes.Insert(1, "Groupe : " + Froid.Demande.ligneFluide(li));
                    if (fl.Inflammable) ci.hypotheses.Add($"Groupe au {fl.Nom} ({fl.Classe}) : fluide inflammable, implantation du groupe et charge à vérifier selon les règles des fluides inflammables.");
                    if (Froid.Fluides.remarque(fl) is { } rq) ci.hypotheses.Add(rq);
                }
                if (Assistant.norm(texte).Contains("convoyeur")) ci.hypotheses.Add("Convoyeur : hors du réseau d'eau, non dessiné.");
                return (si, ci);
            }
            var b = new B(new Schema(name: nom ?? Str(texte.prefix(60))));
            if (c.frigo) {
                b.s.kind = SchemaKind.frigorifique;
                // Plus aucun fluide par défaut : fluide reconnu, sinon chaîne vide (« fluide à préciser »)
                b.s.fluide = c.froid?.Fluide?.Id ?? "";
                // Groupe de condensation et postes à détente directe (core/Froid/Briques/Dx.cs)
                if (c.froid?.Reconnu == true)
                {
                    var ff = Froid.FicheFroid.depuisTexte(Assistant.norm(System.Text.RegularExpressions.Regex.Replace(texte, @"(?<![\w])-\s?(\d)", "moins$1")));
                    b.s = ff.architecture == Froid.Architecture.booster ? Froid.BriqueCo2.booster(ff, b.s.name, c).Item1 : ff.Fluide?.Famille == Froid.Famille.NH3 || ff.architecture == Froid.Architecture.cascade ? Froid.BriqueNh3.dessiner(ff, b.s.name, c).Item1 : Froid.BriqueDx.dessiner(ff, b.s.name, c).Item1;
                }
            } else if (c.production == Production.groupeFroid) {
                b.s.fluide = "mpg30";
                b.s.temperature = 9;
                eauGlacee(b, c);
            } else {
                b.s.temperature = (c.regimeDepart + c.regimeRetour) / 2;
                chauffage(b, c);
            }
            elaguer(b.s);
            autoTes(b.s);
            autoDN(b.s);
            autoKvs(b.s);
            // Ammoniac : tuyauteries en acier (le dimensionnement automatique propose du cuivre par défaut)
            if (b.s.kind == SchemaKind.frigorifique && b.s.fluide == "r717") foreach (var p in b.s.pipes.Where(p => p.role != PipeRole.signal)) p.materiau = "acier";
            c.questions.AddRange(controler(b.s));
            Reperes.numeroter(b.s); Reperes.placer(b.s); Reperes.placerTroncons(b.s);
            return (b.s, c);
        }
        /// Contrôle d'un schéma selon la doctrine hydraulique : renvoie les points à corriger (liste vide = rien à signaler).
        /// Retire les tés restés en bout de conduite (aucun départ n'y est piqué) : une conduite s'arrête au dernier piquage.
        static void elaguer(Schema s) {
            while (s.items.FirstOrDefault(i => i.kind == SymbolKind.noeud && s.pipes.Count(p => p.role != PipeRole.signal && (p.from == i.id || p.to == i.id)) <= 1) is {} n) {
                s.pipes.RemoveAll(p => p.from == n.id || p.to == n.id);
                s.items.Remove(n);
            }
        }
        /// Contrôle d'un schéma : textes des bloquants et des avertissements du vérificateur hydraulique (core/Hydro/Verificateur.cs).
        /// Liste vide = rien à signaler. La liste structurée (règle, gravité, organe, source) : Hydro.Verificateur.verifier.
        public static List<string> controler(Schema s) => Hydro.Verificateur.textes(s);
        public static void chauffage(B b, Comprehension c) {
            var yA = 300.0;
            var yR = 160.0;
            if (c.production == null && c.ecs) {
                // Chauffe-eau seul : ballon, sanitaire et boucle solaire, sans générateur
                var seul = b.put(SymbolKind.ballon, 300, yA - 32, label: $"ECS {(Fmt.n(c.ballonL, 0))} L", info: $"{(Fmt.n(c.ballonL, 0))} L, appoint électrique");
                sanitaire(b, seul, 300, c);
                if (c.solaire) {
                    solaire(b, seul, c);
                    cablerRegulation(b, 0, 0);
                }
                return;
            }
            var dT = max(5, c.regimeDepart - c.regimeRetour);
            Ref departProd = default;
            Ref retourProd = default;
            var xCollecteur = 320.0;
            if (c.production == Production.reseau || c.echangeur) {
                var e = b.put(SymbolKind.echangeur, 60, 230, label: "Échangeur");
                departProd = new Ref(id: e, port: 2);
                retourProd = new Ref(id: e, port: 3);
                var ea = b.put(SymbolKind.vanne, - 40, 248, rot: 180, label: null);
                b.link(new Ref(id: ea, port: 1), new Ref(id: e, port: 0), PipeRole.aller);
                var er = b.put(SymbolKind.vanne, - 40, 212, rot: 180);
                b.link(new Ref(id: e, port: 1), new Ref(id: er, port: 0), PipeRole.retour);
            } else {
                SymbolKind k = c.production == Production.pac ? SymbolKind.pac : SymbolKind.chaudiere;
                var g = b.put(k, 40, yA - 12, rot: 90, label: (c.production == Production.pac ? "PAC" : "Chaudière") + (c.puissanceDonnee ? $" {(Fmt.n(c.puissance ?? 0, 0))} kW" : ""));
                departProd = new Ref(id: g, port: 1);
                retourProd = new Ref(id: g, port: 0);
            }
            var p0 = b.port(departProd);
            List<Org> orgsDep = [Hydro.Briques.soupape("3 bar"), new Org.o(SymbolKind.vanne), new Org.pique(SymbolKind.manometre), new Org.pique(SymbolKind.purgeur)];
            if (c.decouplage != null) {
                orgsDep.AddRange([new Org.o(SymbolKind.pompe, "P prim"), new Org.o(SymbolKind.clapet), new Org.o(SymbolKind.vanne)]);
            } else {
                orgsDep.AddRange([new Org.o(SymbolKind.pompe, "P1"), new Org.o(SymbolKind.clapet), new Org.o(SymbolKind.vanne)]);
            }
            var (finDep, xd, _) = b.chaine(departProd, p0.x, yA, Dir.droite, orgsDep, PipeRole.aller, pas: 38);
            xCollecteur = xd + 60;
            var collA = finDep;
            Ref collR = default;
            (Ref, double) retourDebut = default;
            if ((c.decouplage) is {} d) {
                var bx = xd + 80;
                var dec = b.put(d, bx, (yA + yR) / 2, label: d == SymbolKind.ballonTampon ? "Tampon" : "Bouteille");
                b.link(finDep, new Ref(id: dec, port: 0), PipeRole.aller);
                collA = new Ref(id: dec, port: 2);
                collR = new Ref(id: dec, port: 3);
                retourDebut = (new Ref(id: dec, port: 1), bx - 40);
                if (d == SymbolKind.ballonTampon) {
                    var pv_ = b.put(SymbolKind.vanne, bx, (yA + yR) / 2 + 82, rot: 90);
                    b.link(new Ref(id: dec, port: 4), new Ref(id: pv_, port: 0), PipeRole.aller);
                    var pu = b.put(SymbolKind.purgeur, bx, (yA + yR) / 2 + 122);
                    b.link(new Ref(id: pv_, port: 1), new Ref(id: pu, port: 0), PipeRole.aller);
                    var vd = b.put(SymbolKind.vanneNF, bx, (yA + yR) / 2 - 82, rot: 270, label: "Vidange");
                    b.link(new Ref(id: dec, port: 5), new Ref(id: vd, port: 0), PipeRole.retour);
                    // Vannes sur les piquages secondaires du tampon (vanne collée à chaque équipement)
                    var (a1, _, _) = b.chaine(collA, bx + 24, (yA + yR) / 2 + 34, Dir.droite, [new Org.o(SymbolKind.vanne)], PipeRole.aller, pas: 36);
                    var vr = b.put(SymbolKind.vanne, bx + 60, (yA + yR) / 2 - 34, rot: 180);
                    b.link(new Ref(id: vr, port: 1), collR, PipeRole.retour);
                    collA = a1; collR = new Ref(id: vr, port: 0);
                }
                xCollecteur = bx + 90;
            } else {
                collR = new Ref(id: Pid.newUUID(), port: 0);
                retourDebut = (finDep, 0);
            }
            List<UUID> aNoeuds = [];
            List<UUID> rNoeuds = [];
            var x = xCollecteur;
            var nA0 = b.noeud(x, yA);
            b.link(collA, new Ref(id: nA0, port: 0), PipeRole.aller);
            var nR0 = b.noeud(x, yR);
            aNoeuds.append(nA0);
            rNoeuds.append(nR0);
            if (c.decouplage == null && (!c.radiateurs.isEmpty() || !c.batteries.isEmpty())) {
                var sd = b.put(SymbolKind.soupapeDiff, x, (yA + yR) / 2 + 20, rot: 270, label: "SD", info: "réglée au ΔP nominal");
                b.link(new Ref(id: nA0, port: 0), new Ref(id: sd, port: 0), PipeRole.aller);
                b.link(new Ref(id: sd, port: 1), new Ref(id: nR0, port: 0), PipeRole.retour);
            }
            x += 60;
            var largeur = 170.0;
            var pasEtage = 100.0;
            var colonnes = c.radiateurs.isEmpty() ? new List<List<Emetteur>>() : stride(0, c.radiateurs.count(), c.etages).map(a0 => c.radiateurs.Skip(a0).Take(min(a0 + c.etages, c.radiateurs.count()) - a0).ToList());
            var pompeParCircuit = c.decouplage != null;
            foreach (var (k, col) in colonnes.enumerated()) {
                var cx = x;
                var nA = b.noeud(cx, yA);
                b.link(new Ref(id: aNoeuds.last()!, port: 0), new Ref(id: nA, port: 0), PipeRole.aller);
                aNoeuds.append(nA);
                List<Org> orgs = [new Org.o(SymbolKind.vanne)];
                if (pompeParCircuit) {
                    // Derrière un découplage, chaque colonne est un circuit avec sa pompe et son clapet
                    orgs = [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.pompe, colonnes.count() > 1 ? $"P rad {(k + 1)}" : "P rad"), new Org.o(SymbolKind.clapet), new Org.o(SymbolKind.vanne)];
                }
                var (bas, _, yb) = b.chaine(new Ref(id: nA, port: 0), cx, yA, Dir.haut, orgs, PipeRole.aller, pas: 40);
                var prevA = bas;
                List<UUID> nRet = [];
                foreach (var (f, r) in col.enumerated()) {
                    var yF = yb + 60 + Double(f) * pasEtage;
                    var na = b.noeud(cx, yF + 10);
                    b.link(prevA, new Ref(id: na, port: 0), PipeRole.aller);
                    prevA = new Ref(id: na, port: 0);
                    var rt = b.put(SymbolKind.robinetThermo, cx + 22, yF + 10);
                    b.link(new Ref(id: na, port: 0), new Ref(id: rt, port: 0), PipeRole.aller);
                    var rad = b.put(SymbolKind.radiateur, cx + largeur / 2, yF, label: r.nom, kW: r.kW, dT: dT, info: $"{(Fmt.n(r.kW * 1000, 0))} W");
                    b.link(new Ref(id: rt, port: 1), new Ref(id: rad, port: 0), PipeRole.aller);
                    var tr = b.put(SymbolKind.teReglage, cx + largeur - 22, yF - 10);
                    b.link(new Ref(id: rad, port: 1), new Ref(id: tr, port: 0), PipeRole.retour);
                    var nr = b.noeud(cx + largeur, yF - 10);
                    b.link(new Ref(id: tr, port: 1), new Ref(id: nr, port: 0), PipeRole.retour);
                    nRet.append(nr);
                }
                foreach (var i in stride(nRet.count() - 1, 0, - 1)) {
                    b.link(new Ref(id: nRet [i], port: 0), new Ref(id: nRet [i - 1], port: 0), PipeRole.retour);
                }
                var (pied, _, _) = b.chaine(new Ref(id: nRet [0], port: 0), cx + largeur, yA - 4, Dir.bas, [new Org.espace(42), new Org.o(SymbolKind.vanne)], PipeRole.retour, pas: 42);
                var nR = b.noeud(cx + largeur, yR);
                b.link(pied, new Ref(id: nR, port: 0), PipeRole.retour);
                rNoeuds.append(nR);
                x += largeur + 40;
            }
            foreach (var (k, pc) in c.planchers.enumerated()) {
                var cx = x;
                var nA = b.noeud(cx, yA);
                b.link(new Ref(id: aNoeuds.last()!, port: 0), new Ref(id: nA, port: 0), PipeRole.aller);
                aNoeuds.append(nA);
                var (v3Out, _, yv) = b.chaine(new Ref(id: nA, port: 0), cx, yA, Dir.haut, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.vanne3V, $"V3V {(k + 1)}")], PipeRole.aller, pas: 42);
                var v3 = v3Out.id;
                var (sortie, _, ys) = b.chaine(v3Out, cx, yv, Dir.haut, [new Org.o(SymbolKind.pompe, $"P PC{(k + 1)}"), new Org.o(SymbolKind.clapet), new Org.pique(SymbolKind.sonde), new Org.pique(SymbolKind.aquastat, $"55 °C · {Hydro.Briques.defaut}"), new Org.o(SymbolKind.vanne)], PipeRole.aller, pas: 40);
                var pl = b.put(SymbolKind.plancher, cx + 24, ys + 40 + 18, label: pc.nom, kW: pc.kW, dT: 5, info: $"{(Fmt.n(pc.kW, 1))} kW");
                b.link(sortie, new Ref(id: pl, port: 0), PipeRole.aller);
                var xr = cx + 48;
                var vpl = b.put(SymbolKind.vanne, xr, ys, rot: 270);
                b.link(new Ref(id: pl, port: 1), new Ref(id: vpl, port: 0), PipeRole.retour);
                var ta = b.put(SymbolKind.vanneTA, xr, ys - 40, rot: 270);
                b.link(new Ref(id: vpl, port: 1), new Ref(id: ta, port: 0), PipeRole.retour);
                var nb = b.noeud(xr, yv);
                b.link(new Ref(id: ta, port: 1), new Ref(id: nb, port: 0), PipeRole.retour);
                b.link(new Ref(id: nb, port: 0), new Ref(id: v3, port: 2), PipeRole.retour);
                var vr = b.put(SymbolKind.vanne, xr, yv - 50, rot: 270);
                b.link(new Ref(id: nb, port: 0), new Ref(id: vr, port: 0), PipeRole.retour);
                var nR = b.noeud(xr, yR);
                b.link(new Ref(id: vr, port: 1), new Ref(id: nR, port: 0), PipeRole.retour);
                rNoeuds.append(nR);
                x += 130;
            }
            foreach (var bat in c.batteries) {
                // Batterie chaude : vanne + vanne d'équilibrage à l'aller, vanne 2 voies motorisée + thermomètre + vanne au retour
                var cx = x;
                var nA = b.noeud(cx, yA);
                b.link(new Ref(id: aNoeuds.last()!, port: 0), new Ref(id: nA, port: 0), PipeRole.aller);
                aNoeuds.append(nA);
                List<Org> orgsBat = pompeParCircuit ? [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.pompe, "P bat"), new Org.o(SymbolKind.clapet), new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.vanneTA)] : [new Org.espace(40), new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.vanneTA)];
                var (h, _, yh) = b.chaine(new Ref(id: nA, port: 0), cx, yA, Dir.haut, orgsBat, PipeRole.aller, pas: 40);
                var bt = b.put(SymbolKind.batterieChaude, cx + 40, yh + 70, label: bat.nom, kW: bat.kW, dT: dT, info: $"{(Fmt.n(bat.kW, 1))} kW");
                b.link(h, new Ref(id: bt, port: 0), PipeRole.aller);
                var (r, _, _) = b.chaine(new Ref(id: bt, port: 1), cx + 80, yh + 30, Dir.bas, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.vanne2VMot), new Org.pique(SymbolKind.thermometre), new Org.o(SymbolKind.vanne)], PipeRole.retour, pas: 34);
                var nR = b.noeud(cx + 80, yR);
                b.link(r, new Ref(id: nR, port: 0), PipeRole.retour);
                rNoeuds.append(nR);
                x += 190;
            }
            UUID? ballon = default;
            if (c.ecs) {
                var cx = x;
                var nA = b.noeud(cx, yA);
                b.link(new Ref(id: aNoeuds.last()!, port: 0), new Ref(id: nA, port: 0), PipeRole.aller);
                aNoeuds.append(nA);
                List<Org> orgsECS = c.decouplage != null ? [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.pompe, "P ECS"), new Org.o(SymbolKind.clapet), new Org.o(SymbolKind.vanne)] : [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.vanne2VMot, "Priorité ECS"), new Org.o(SymbolKind.clapet), new Org.o(SymbolKind.vanne)];
                var (fin, xf, _) = b.chaine(new Ref(id: nA, port: 0), cx, yA, Dir.droite, orgsECS, PipeRole.aller, pas: 40);
                var bx = xf + 70;
                var bal_ = b.put(SymbolKind.ballon, bx, yA - 32, label: $"ECS {(Fmt.n(c.ballonL, 0))} L", kW: min(c.puissance ?? 20, 20) * 0.8, dT: 15, info: $"{(Fmt.n(c.ballonL, 0))} L");
                ballon = bal_;
                b.link(fin, new Ref(id: bal_, port: 0), PipeRole.aller);
                var pr = b.port(new Ref(id: bal_, port: 1));
                var nh = b.noeud(xf - 10, pr.y);
                b.link(new Ref(id: bal_, port: 1), new Ref(id: nh, port: 0), PipeRole.retour);
                var (pied, _, _) = b.chaine(new Ref(id: nh, port: 0), xf - 10, pr.y, Dir.bas, [new Org.o(SymbolKind.vanneTA), new Org.o(SymbolKind.vanne)], PipeRole.retour, pas: 34);
                var nR = b.noeud(xf - 10, yR);
                b.link(pied, new Ref(id: nR, port: 0), PipeRole.retour);
                rNoeuds.append(nR);
                sanitaire(b, bal_, bx, c);
                x = bx + 340;
            }
            if (c.solaire && ((ballon) is {} bal)) {
                solaire(b, bal, c);
            }
            foreach (var i in stride(rNoeuds.count() - 1, 0, - 1)) {
                var a = b.s.item(rNoeuds [i])!;
                var bb = b.s.item(rNoeuds [i - 1])!;
                if (a.x != bb.x) {
                    b.link(new Ref(id: rNoeuds [i], port: 0), new Ref(id: rNoeuds [i - 1], port: 0), PipeRole.retour);
                } else {
                    b.link(new Ref(id: rNoeuds [i], port: 0), new Ref(id: rNoeuds [i - 1], port: 0), PipeRole.retour);
                }
            }
            List<Org> retourOrgs = [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.desembouer), new Org.te("vidange"), new Org.pique(SymbolKind.manometre), new Org.o(SymbolKind.vanne), new Org.pique(SymbolKind.vase, Hydro.Briques.volumeVase(0, c.regimeDepart))];
            if (c.decouplage != null) {
                b.link(new Ref(id: nR0, port: 0), collR, PipeRole.retour);
                var (finR, _, _) = b.chaine(retourDebut.Item1, retourDebut.Item2 + 40, yR, Dir.gauche, retourOrgs, PipeRole.retour, pas: 38);
                b.link(finR, retourProd, PipeRole.retour);
            } else {
                var (finR, _, _) = b.chaine(new Ref(id: nR0, port: 0), xCollecteur, yR, Dir.gauche, retourOrgs, PipeRole.retour, pas: 38);
                b.link(finR, retourProd, PipeRole.retour);
            }
            if (b.tes.TryGetValue("vidange", out var tv) && b.s.item(tv) is {} nvd) {
                var vdg = b.put(SymbolKind.vanneNF, nvd.x, nvd.y - 32, rot: 270, label: "Vidange");
                b.link(new Ref(id: tv, port: 0), new Ref(id: vdg, port: 0), PipeRole.retour);
            }
            if ((b.piquageVase) is {} pv) Hydro.Briques.remplissage(b, pv, yR - 70);
            Hydro.Briques.cablerAquastats(b);
            cablerRegulation(b, x: xCollecteur + 60, y: yR - 120);
            Hydro.Briques.finirPompes(b);
        }
        /// Régulation locale (doctrine Thomas ; Siemens Hydronics p. 12) : un petit bloc « Rég » à côté de chaque vanne motorisée, relié en ligne
        /// droite à son servomoteur et à la sonde la plus proche. Les générateurs et la sonde extérieure vont à un régulateur central posé
        /// en périphérie (en haut), en faisceau vertical : aucune grande boucle ne traverse la planche. x et y sont gardés pour l'appel (inutilisés).
        public static void cablerRegulation(B b, double x, double y) {
            var dejaCables = new HashSet<string>(b.s.pipes.Where(p => p.role == PipeRole.signal).SelectMany(p => new[] { p.from, p.to }));
            var libres = b.s.items.Where(it => !dejaCables.Contains(it.id)).ToList();
            var sondes = libres.Where(it => it.kind == SymbolKind.sonde).ToList();
            // Obstacles : segments des tuyaux et boîtes des symboles (mis à jour à chaque pose)
            List<(CGPoint a, CGPoint z)> traits() => b.s.pipes.SelectMany(p => { var pts = SchemaGeo.route(b.s, p); return Enumerable.Range(0, Math.Max(0, pts.Count - 1)).Select(k => (pts[k], pts[k + 1])); }).ToList();
            bool coupeRect(double x0, double x1, double y0, double y1, IEnumerable<(CGPoint a, CGPoint z)> segs) => segs.Any(g =>
                Math.Abs(g.a.y - g.z.y) < 0.5 ? g.a.y > y0 && g.a.y < y1 && Math.Max(g.a.x, g.z.x) > x0 && Math.Min(g.a.x, g.z.x) < x1
                : Math.Abs(g.a.x - g.z.x) < 0.5 && g.a.x > x0 && g.a.x < x1 && Math.Max(g.a.y, g.z.y) > y0 && Math.Min(g.a.y, g.z.y) < y1);
            bool placeLibre(double cx, double cy) {
                var h = SymbolKind.regulateur.half;
                if (coupeRect(cx - h.width - 4, cx + h.width + 4, cy - h.height - 4, cy + h.height + 4, traits())) return false;
                return !b.s.items.Any(o => o.kind != SymbolKind.noeud && Math.Abs(o.x - cx) < SchemaGeo.extent(o).width + h.width + 4 && Math.Abs(o.y - cy) < SchemaGeo.extent(o).height + h.height + 4);
            }
            // Une liaison n'est tracée que si elle ne passe sur aucun tuyau ni symbole
            bool liaisonLibre(Ref a, Ref z, double? bend) {
                var pa = b.port(a); var pz = b.port(z);
                var pts = Math.Abs(pa.x - pz.x) < 1 || Math.Abs(pa.y - pz.y) < 1 ? new List<CGPoint> { pa, pz } : new List<CGPoint> { pa, new(bend ?? (pa.x + pz.x) / 2, pa.y), new(bend ?? (pa.x + pz.x) / 2, pz.y), pz };
                var segs = Enumerable.Range(0, pts.Count - 1).Select(k => (pts[k], pts[k + 1])).ToList();
                foreach (var g in segs) {
                    // posé le long d'un tuyau (même ligne) : refusé aussi
                    if (traits().Any(w => (Math.Abs(g.Item1.y - g.Item2.y) < 0.5 && Math.Abs(w.a.y - w.z.y) < 0.5 && Math.Abs(g.Item1.y - w.a.y) < 2 && Math.Min(Math.Max(g.Item1.x, g.Item2.x), Math.Max(w.a.x, w.z.x)) - Math.Max(Math.Min(g.Item1.x, g.Item2.x), Math.Min(w.a.x, w.z.x)) > 4)
                        || (Math.Abs(g.Item1.x - g.Item2.x) < 0.5 && Math.Abs(w.a.x - w.z.x) < 0.5 && Math.Abs(g.Item1.x - w.a.x) < 2 && Math.Min(Math.Max(g.Item1.y, g.Item2.y), Math.Max(w.a.y, w.z.y)) - Math.Max(Math.Min(g.Item1.y, g.Item2.y), Math.Min(w.a.y, w.z.y)) > 4))) return false;
                    if (traits().Any(w => (Math.Abs(g.Item1.y - g.Item2.y) < 0.5 && Math.Abs(w.a.x - w.z.x) < 0.5 && w.a.x > Math.Min(g.Item1.x, g.Item2.x) + 1 && w.a.x < Math.Max(g.Item1.x, g.Item2.x) - 1 && g.Item1.y > Math.Min(w.a.y, w.z.y) + 1 && g.Item1.y < Math.Max(w.a.y, w.z.y) - 1)
                        || (Math.Abs(g.Item1.x - g.Item2.x) < 0.5 && Math.Abs(w.a.y - w.z.y) < 0.5 && w.a.y > Math.Min(g.Item1.y, g.Item2.y) + 1 && w.a.y < Math.Max(g.Item1.y, g.Item2.y) - 1 && g.Item1.x > Math.Min(w.a.x, w.z.x) + 1 && g.Item1.x < Math.Max(w.a.x, w.z.x) - 1))) return false;
                    foreach (var o in b.s.items.Where(o => o.kind != SymbolKind.noeud && o.id != a.id && o.id != z.id)) {
                        var e = SchemaGeo.extent(o);
                        if (coupeRect(o.x - e.width + 2, o.x + e.width - 2, o.y - e.height + 2, o.y + e.height - 2, [g])) return false;
                    }
                }
                return true;
            }
            // Gêne d'une liaison : symbole traversé ou tuyau longé (10 chacun), croisement à angle droit (1)
            int gene(Ref a, Ref z, double? bend) {
                var pa = b.port(a); var pz = b.port(z);
                var pts = Math.Abs(pa.x - pz.x) < 1 || Math.Abs(pa.y - pz.y) < 1 ? new List<CGPoint> { pa, pz } : new List<CGPoint> { pa, new(bend ?? (pa.x + pz.x) / 2, pa.y), new(bend ?? (pa.x + pz.x) / 2, pz.y), pz };
                int g = 0; var tr = traits();
                for (int k = 0; k + 1 < pts.Count; k++) {
                    var (u, v) = (pts[k], pts[k + 1]); bool h = Math.Abs(u.y - v.y) < 0.5;
                    foreach (var w in tr) {
                        bool wh = Math.Abs(w.a.y - w.z.y) < 0.5, wv = Math.Abs(w.a.x - w.z.x) < 0.5;
                        if (h && wh && Math.Abs(u.y - w.a.y) < 2 && Math.Min(Math.Max(u.x, v.x), Math.Max(w.a.x, w.z.x)) - Math.Max(Math.Min(u.x, v.x), Math.Min(w.a.x, w.z.x)) > 4) g += 10;
                        else if (!h && wv && Math.Abs(u.x - w.a.x) < 2 && Math.Min(Math.Max(u.y, v.y), Math.Max(w.a.y, w.z.y)) - Math.Max(Math.Min(u.y, v.y), Math.Min(w.a.y, w.z.y)) > 4) g += 10;
                        else if (h && wv && w.a.x > Math.Min(u.x, v.x) + 1 && w.a.x < Math.Max(u.x, v.x) - 1 && u.y > Math.Min(w.a.y, w.z.y) + 1 && u.y < Math.Max(w.a.y, w.z.y) - 1) g += 1;
                        else if (!h && wh && w.a.y > Math.Min(u.y, v.y) + 1 && w.a.y < Math.Max(u.y, v.y) - 1 && u.x > Math.Min(w.a.x, w.z.x) + 1 && u.x < Math.Max(w.a.x, w.z.x) - 1) g += 1;
                    }
                    foreach (var o in b.s.items.Where(o => o.kind != SymbolKind.noeud && o.kind != SymbolKind.caissonCTA && o.kind != SymbolKind.enceinte && o.kind != SymbolKind.salleMachines && o.id != a.id && o.id != z.id)) {
                        var e = SchemaGeo.extent(o);
                        if (coupeRect(o.x - e.width + 2, o.x + e.width - 2, o.y - e.height + 2, o.y + e.height - 2, [(u, v)])) g += 10;
                    }
                }
                return g;
            }
            // Pose un bloc « Rég » à côté d'un raccord (direction du raccord, puis de côté), relié en ligne droite
            UUID? poserRegPres(Ref cible, string label) {
                var it = b.s.item(cible.id)!; var q = b.port(cible);
                var (dx, dy) = (q.x - it.x, q.y - it.y); var l = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
                var (ux, uy) = (Math.Round(dx / l), Math.Round(dy / l));
                foreach (var d in new[] { 30.0, 50.0, 75.0, 100.0 }) {
                    var (cx, cy) = (q.x + ux * (d + (ux != 0 ? 16 : 0)), q.y + uy * (d + (uy != 0 ? 10 : 0)));
                    if (!placeLibre(cx, cy)) continue;
                    var rg = b.put(SymbolKind.regulateur, cx, cy, label: label);
                    var pr = Enumerable.Range(0, 4).OrderBy(k => { var pp = b.port(new Ref(rg, k)); return Math.Abs(pp.x - q.x) + Math.Abs(pp.y - q.y); }).First();
                    if (!liaisonLibre(new Ref(rg, pr), cible, null)) { b.s.items.RemoveAll(o => o.id == rg); continue; }
                    b.link(new Ref(rg, pr), cible, PipeRole.signal);
                    return rg;
                }
                return null;
            }
            // Un bloc « Rég » qui ne commande qu'un organe (pas de sonde à côté) est un module : relié au régulateur le plus proche
            // (« Rég sol » entre eux, les autres au régulateur central), par le chemin libre trouvé parmi plusieurs coudes possibles
            void relier() {
                int liaisons(SchemaItem r) => b.s.pipes.Count(p => p.role == PipeRole.signal && (p.from == r.id || p.to == r.id));
                var regs = b.s.items.Where(i => i.kind == SymbolKind.regulateur).ToList();
                foreach (var r in regs.Where(r => liaisons(r) < 2).ToList()) {
                    var autres = regs.Where(o => o.id != r.id && (r.label.StartsWith("Rég sol") ? o.label.StartsWith("Rég sol") : o.label == "Régulation")).ToList();
                    if (autres.Count == 0) autres = regs.Where(o => o.id != r.id).ToList();
                    var libresR = Enumerable.Range(0, 4).Where(k => !b.s.pipes.Any(p => (p.from == r.id && p.fromPort == k) || (p.to == r.id && p.toPort == k))).ToList();
                    (Ref a, Ref z, double? bend)? l = null; int best = int.MaxValue;
                    foreach (var o in autres.OrderBy(o => Math.Abs(o.x - r.x) + Math.Abs(o.y - r.y)).Take(3))
                        foreach (var pr in libresR) foreach (var po in Enumerable.Range(0, 4)) {
                            var pa = b.port(new Ref(r.id, pr)); var pz = b.port(new Ref(o.id, po));
                            foreach (var bend in new double?[] { null, pa.x, pz.x, pa.x - 30, pa.x + 30, pz.x - 30, pz.x + 30, pa.x - 70, pa.x + 70 }) {
                                var g = gene(new Ref(r.id, pr), new Ref(o.id, po), bend);
                                if (g < best) { best = g; l = (new Ref(r.id, pr), new Ref(o.id, po), bend); }
                            }
                        }
                    if (l is { } ll) b.link(ll.a, ll.z, PipeRole.signal, bend: ll.bend);
                }
            }
            int n = 0; var aCentral = new List<Ref>();
            // Solaire : la pompe et les sondes capteur et ballon vont au même régulateur différentiel, un bloc local chacune
            foreach (var ps in libres.Where(it => it.label == "P sol").ToList()) poserRegPres(new Ref(ps.id, 2), "Rég sol");
            foreach (var so in sondes.Where(s => s.label == "S1 capteur" || (s.label == "S ballon" && libres.Any(p => p.label == "P sol"))).ToList()) if (poserRegPres(new Ref(so.id, 1), "Rég sol") != null) sondes.Remove(so);
            foreach (var v in libres.Where(it => it.kind == SymbolKind.vanne2VMot || it.kind == SymbolKind.vanne3V).ToList()) {
                var lab = $"Rég {++n}";
                var cible = new Ref(v.id, v.kind == SymbolKind.vanne3V ? 3 : 2);
                var q = b.port(cible);
                // Sa sonde (la plus proche) : le bloc se pose entre la sonde et le servomoteur, relié aux deux par des pointillés courts
                var so = sondes.OrderBy(s => Math.Abs(b.port(new Ref(s.id, 1)).x - q.x) + Math.Abs(b.port(new Ref(s.id, 1)).y - q.y)).FirstOrDefault(s => Math.Abs(b.port(new Ref(s.id, 1)).x - q.x) + Math.Abs(b.port(new Ref(s.id, 1)).y - q.y) < 320);
                if (so != null) {
                    var ps = b.port(new Ref(so.id, 1)); var cs = b.s.item(so.id)!;
                    var (ox, oy) = (Math.Round((ps.x - cs.x) / 16), Math.Round((ps.y - cs.y) / 16));
                    var mx = (ps.x + q.x) / 2; var my = (ps.y + q.y) / 2;
                    var places = new List<CGPoint>();
                    foreach (var k in new[] { 38.0, 22, 26, 30, 34, 46, 54, 70 }) foreach (var dyy in new[] { 0.0, -11, -22 }) places.Add(new(ps.x + ox * k, ps.y + oy * k * 0.8 + dyy));
                    places.Add(new(mx, my));
                    foreach (var dx in new[] { 0.0, 40, -40, 80, -80, 120, -120 }) foreach (var dy in new[] { 0.0, 30, -30, 60, -60, 90, -90 }) places.Add(new(mx + dx, my + dy));
                    // Première place libre où les deux liaisons (sonde, servomoteur) ne passent sur rien ; sinon la première place libre
                    (UUID rg, int pS, int pV)? choix = null; CGPoint? repli = null;
                    foreach (var c in places.Where(c => placeLibre(c.x, c.y))) {
                        repli ??= c;
                        var rgT = b.put(SymbolKind.regulateur, c.x, c.y, label: lab);
                        int pvT(CGPoint z, int sauf) => Enumerable.Range(0, 4).Where(k => k != sauf).OrderBy(k => { var pp = b.port(new Ref(rgT, k)); return Math.Abs(pp.x - z.x) + Math.Abs(pp.y - z.y); }).First();
                        var s1 = pvT(ps, -1); var v1 = pvT(q, s1);
                        if (liaisonLibre(new Ref(rgT, s1), new Ref(so.id, 1), null) && liaisonLibre(new Ref(rgT, v1), cible, null)) { choix = (rgT, s1, v1); break; }
                        b.s.items.RemoveAll(o => o.id == rgT);
                    }
                    if (choix == null) {
                        var c = repli ?? places[0];
                        var rgT = b.put(SymbolKind.regulateur, c.x, c.y, label: lab);
                        int pvT(CGPoint z, int sauf) => Enumerable.Range(0, 4).Where(k => k != sauf).OrderBy(k => { var pp = b.port(new Ref(rgT, k)); return Math.Abs(pp.x - z.x) + Math.Abs(pp.y - z.y); }).First();
                        var s1 = pvT(ps, -1); choix = (rgT, s1, pvT(q, s1));
                    }
                    b.link(new Ref(choix.Value.rg, choix.Value.pS), new Ref(so.id, 1), PipeRole.signal);
                    b.link(new Ref(choix.Value.rg, choix.Value.pV), cible, PipeRole.signal);
                    sondes.Remove(so);
                } else { aCentral.Add(cible); n--; }   // pas de sonde à côté : commandé par le régulateur central
            }
            // Sondes restantes (ballon, départ) : leur bloc local
            var gens = libres.Where(it => (it.kind == SymbolKind.chaudiere || it.kind == SymbolKind.pac || it.kind == SymbolKind.groupeFroid) && it.kind.ports.Count > 2).ToList();
            if (gens.Count == 0 && sondes.Count == 0 && aCentral.Count == 0) { relier(); return; }
            // Régulateur central en périphérie, au-dessus de tout ; la sonde extérieure à sa droite ; faisceau par la gauche des générateurs
            var tous = gens.Concat(sondes).Concat(aCentral.Select(r => b.s.item(r.id)!)).ToList();
            // Régulateur central en périphérie gauche, à la hauteur du générateur le plus haut (il n'allonge pas le schéma vers le haut)
            var gauche = b.s.items.Min(i => i.x - SchemaGeo.extent(i).width);
            var xg = Math.Min(tous.Min(g => g.x - SchemaGeo.extent(g).width), gauche) - 30;
            var haut = (gens.Count > 0 ? gens.Max(g => g.y + SchemaGeo.extent(g).height) : tous.Max(g => g.y)) + 20;
            var rc = b.put(SymbolKind.regulateur, xg - 40, haut, label: "Régulation");
            // Sonde extérieure au-dessus du régulateur : les liaisons vers le schéma partent par les autres côtés sans la croiser
            var se = b.put(SymbolKind.sonde, xg - 40, haut + 60, rot: 180, label: "S ext");
            b.link(new Ref(rc, 3), new Ref(se, 1), PipeRole.signal);
            int k2 = 0;
            foreach (var g in tous.OrderBy(g => g.y)) {
                var port = g.kind == SymbolKind.sonde ? 1 : g.kind == SymbolKind.vanne3V ? 3 : 2;
                var cib = new Ref(g.id, port); var q = b.port(cib);
                // Le premier chemin libre parmi plusieurs coudes, sinon un couloir à gauche des générateurs
                double bd = xg - 10 * k2; var porte = 1; int best = int.MaxValue;
                foreach (var pr in new[] { 0, 1, 2 }) {
                    var pa = b.port(new Ref(rc, pr));
                    foreach (var bend in new double[] { q.x, pa.x, q.x - 40, q.x + 40, q.x - 90, q.x + 90, xg - 10 * k2, pa.x - 60, pa.x + 60 }) {
                        var gg = gene(new Ref(rc, pr), cib, bend);
                        if (gg < best) { best = gg; bd = bend; porte = pr; }
                    }
                }
                if (Math.Abs(bd - (xg - 10 * k2)) < 0.5) k2++;
                b.link(new Ref(rc, porte), cib, PipeRole.signal, bend: bd);
            }
            relier();
        }
        public static void sanitaire(B b, UUID bal, double bx, Comprehension c) => Hydro.Briques.sanitaire(b, bal, bx, c, c.bouclageECS);
        public static void solaire(B b, UUID bal, Comprehension c) {
            var pIn = b.port(new Ref(id: bal, port: 4));
            var pOut = b.port(new Ref(id: bal, port: 5));
            var ps = c.surfaceSolaire * 0.55;
            // Station solaire sous le reste du schéma : rien ne passe dans les circuits de chauffage
            var yS = pOut.y - 450;
            var xa = pOut.x - 20;
            var n0 = b.noeud(xa, pOut.y);
            b.link(new Ref(id: bal, port: 5), new Ref(id: n0, port: 0), PipeRole.retour);
            var n1 = b.noeud(xa, yS);
            b.link(new Ref(id: n0, port: 0), new Ref(id: n1, port: 0), PipeRole.retour);
            List<Org> sta = c.solaireAutovidangeable
                ? [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.pompe, "P sol"), new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.reservoirLiquide, "Réservoir de vidange"), new Org.o(SymbolKind.debitmetre), new Org.te("vidsol"), Hydro.Briques.soupape("6 bar")]
                : null!;
            var (fin, xf, _) = sta != null ? b.chaine(new Ref(id: n1, port: 0), xa, yS, Dir.gauche, sta, PipeRole.retour, pas: 36) : b.chaine(new Ref(id: n1, port: 0), xa, yS, Dir.gauche, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.pompe, "P sol"), new Org.o(SymbolKind.clapet), new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.debitmetre), new Org.te("vidsol"), new Org.pique(SymbolKind.vase, Hydro.Briques.volumeVase(0, 0)), Hydro.Briques.soupape("6 bar"), new Org.pique(SymbolKind.manometre)], PipeRole.retour, pas: 36);
            if (b.tes.TryGetValue("vidsol", out var tvs) && b.s.item(tvs) is { } nvs) {
                var vds = b.put(SymbolKind.vanneNF, nvs.x, nvs.y - 32, rot: 270, label: "Vidange solaire");
                b.link(new Ref(id: tvs, port: 0), new Ref(id: vds, port: 0), PipeRole.retour);
            }
            var cs = b.put(SymbolKind.capteurSolaire, xf - 80, yS + 170, label: $"Capteurs {(Fmt.n(c.surfaceSolaire, 1))} m²", kW: ps, dT: 10);
            if (c.solaireAutovidangeable) {
                b.s.item(cs)!.info = "autovidangeable";
                foreach (var ps2 in b.s.items.Where(i => i.label == "P sol")) ps2.info = "autovidangeable : sans clapet (la boucle se vide dans le réservoir)";
            }
            b.link(fin, new Ref(id: cs, port: 0), PipeRole.retour);
            var top = b.port(new Ref(id: cs, port: 1));
            var np = b.noeud(top.x + 40, top.y);
            b.link(new Ref(id: cs, port: 1), new Ref(id: np, port: 0), PipeRole.aller);
            if (!c.solaireAutovidangeable) {
                var pu = b.put(SymbolKind.purgeur, top.x + 40, top.y + 22);
                b.link(new Ref(id: np, port: 0), new Ref(id: pu, port: 0), PipeRole.aller);
            }
            // Vanne au raccord du ballon (R14 p. 13), sur une descente qui ne croise pas le retour du serpentin
            var vb = b.put(SymbolKind.vanne, pIn.x - 36, pIn.y - 32, rot: 90);
            b.link(new Ref(id: np, port: 0), new Ref(id: vb, port: 0), PipeRole.aller, bend: Double(pIn.x - 36));
            b.link(new Ref(id: vb, port: 1), new Ref(id: bal, port: 4), PipeRole.aller, bend: Double(pIn.x - 12));
            var s1 = b.put(SymbolKind.sonde, top.x + 10, top.y + 30, label: "S1 capteur");
            // Régulation solaire différentielle : sonde capteur, sonde ballon et pompe ont chacune leur bloc local « Rég sol » (cablerRegulation)
        }
        public static void eauGlacee(B b, Comprehension c) {
            var yBas = 160.0;
            var yHaut = 300.0;
            var tx = 460.0;
            var ty = (yBas + yHaut) / 2;
            // Groupe froid à gauche, raccords vers la droite : retour en haut (ligne ty + 34), départ froid en bas (ligne ty - 34)
            var gf = b.put(SymbolKind.groupeFroid, 40, ty, rot: 90, label: "Groupe froid" + (c.puissanceDonnee ? $" {(Fmt.n(c.puissance ?? 0, 0))} kW" : ""));
            b.s.items.last()!.mirror = true;
            var tp = b.put(SymbolKind.ballonTampon, tx, ty, label: "Tampon EG");
            var pg = b.port(new Ref(id: gf, port: 1));
            var (d1, _, _) = b.chaine(new Ref(id: gf, port: 1), pg.x + 10, ty - 34, Dir.droite, [Hydro.Briques.soupape("3 bar"), new Org.o(SymbolKind.vanne), new Org.pique(SymbolKind.thermometre)], PipeRole.egAller, pas: 46);
            b.link(d1, new Ref(id: tp, port: 1), PipeRole.egAller);
            var (r1, _, _) = b.chaine(new Ref(id: tp, port: 0), tx - 24, ty + 34, Dir.gauche, [new Org.o(SymbolKind.vanne), new Org.pique(SymbolKind.manometre), new Org.o(SymbolKind.filtre), new Org.o(SymbolKind.pompe, "P prim"), new Org.o(SymbolKind.clapet), new Org.pique(SymbolKind.manometre), new Org.o(SymbolKind.vanne), new Org.te("exp")], PipeRole.egRetour, pas: 36);
            b.link(r1, new Ref(id: gf, port: 0), PipeRole.egRetour);
            var (s1, xs, _) = b.chaine(new Ref(id: tp, port: 3), tx + 24, ty - 34, Dir.droite, [new Org.o(SymbolKind.vanne), new Org.pique(SymbolKind.manometre), new Org.o(SymbolKind.filtre), new Org.o(SymbolKind.pompe, "P sec"), new Org.o(SymbolKind.clapet), new Org.pique(SymbolKind.manometre), new Org.o(SymbolKind.vanne)], PipeRole.egAller, pas: 36);
            var prevA = s1;
            List<UUID> rNodes = [];
            var x = xs + 60;
            foreach (var bat in c.batteries) {
                var nA = b.noeud(x, ty - 34);
                b.link(prevA, new Ref(id: nA, port: 0), PipeRole.egAller);
                prevA = new Ref(id: nA, port: 0);
                var (h, _, yh) = b.chaine(new Ref(id: nA, port: 0), x, ty - 34, Dir.haut, [new Org.espace(120), new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.vanneTA)], PipeRole.egAller, pas: 40);
                var bt = b.put(SymbolKind.batterieFroide, x + 40, yh + 70, label: bat.nom, kW: bat.kW, dT: 5, info: $"{(Fmt.n(bat.kW, 0))} kW");
                b.link(h, new Ref(id: bt, port: 0), PipeRole.egAller);
                var (r, _, _) = b.chaine(new Ref(id: bt, port: 1), x + 80, yh + 30, Dir.bas, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.vanne2VMot), new Org.pique(SymbolKind.thermometre), new Org.o(SymbolKind.vanne)], PipeRole.egRetour, pas: 34);
                var nR = b.noeud(x + 80, ty + 34);
                b.link(r, new Ref(id: nR, port: 0), PipeRole.egRetour);
                rNodes.append(nR);
                x += 190;
            }
            foreach (var i in stride(rNodes.count() - 1, 0, - 1)) {
                b.link(new Ref(id: rNodes [i], port: 0), new Ref(id: rNodes [i - 1], port: 0), PipeRole.egRetour);
            }
            if ((rNodes.first()) is {} f) {
                var vr = b.put(SymbolKind.vanne, tx + 50, ty + 34, rot: 180);
                b.link(new Ref(id: f, port: 0), new Ref(id: vr, port: 0), PipeRole.egRetour);
                b.link(new Ref(id: vr, port: 1), new Ref(id: tp, port: 2), PipeRole.egRetour);
            }
            // Ballon : purgeur derrière sa vanne, vidange ; le groupe reste relié au vase par une conduite d'expansion (décision Thomas)
            var nT = b.noeud(tx, ty + 76);
            b.link(new Ref(id: tp, port: 4), new Ref(id: nT, port: 0), PipeRole.egRetour);
            var pv = b.put(SymbolKind.vanne, tx, ty + 106, rot: 90);
            b.link(new Ref(id: nT, port: 0), new Ref(id: pv, port: 0), PipeRole.egRetour);
            var pu = b.put(SymbolKind.purgeur, tx, ty + 142);
            b.link(new Ref(id: pv, port: 1), new Ref(id: pu, port: 0), PipeRole.egRetour);
            var vd = b.put(SymbolKind.vanneNF, tx, ty - 84, rot: 270, label: "Vidange");
            b.link(new Ref(id: tp, port: 5), new Ref(id: vd, port: 0), PipeRole.egAller);
            Hydro.Briques.vaseCommun(b, [b.tes["exp"]], Hydro.Briques.volumeVase(0, 0), PipeRole.egRetour);
            Hydro.Briques.remplissage(b, b.piquageVase!, b.s.item(b.piquageVase!)!.y - 70);
            Hydro.Briques.finirPompes(b);
        }
        public static void frigo(B b, Comprehension c) {
            var P = c.puissance ?? 0;   // pas de puissance inventée : sans elle, ni débit ni diamètre
            var cp = b.put(SymbolKind.compresseur, 120, 300);
            var (r1, _, _) = b.chaine(new Ref(id: cp, port: 1), 140, 300, Dir.droite, [new Org.pique(SymbolKind.pressostat, "haute pression"), new Org.o(SymbolKind.separateurHuile)], PipeRole.refoulement, pas: 50);
            var cd = b.put(SymbolKind.condenseur, 360, 262);
            b.link(r1, new Ref(id: cd, port: 0), PipeRole.refoulement);
            var (l1, _, _) = b.chaine(new Ref(id: cd, port: 1), 338, 140, Dir.gauche, [new Org.o(SymbolKind.reservoirLiquide), new Org.o(SymbolKind.deshydrateur), new Org.o(SymbolKind.voyant), new Org.o(SymbolKind.electrovanne), new Org.o(SymbolKind.detendeurFrigo)], PipeRole.liquide, pas: 52);
            var ev = b.put(SymbolKind.evaporateur, - 40, 222);
            b.link(l1, new Ref(id: ev, port: 3), PipeRole.liquide);
            var (a1, _, _) = b.chaine(new Ref(id: ev, port: 2), - 18, 300, Dir.droite, [new Org.pique(SymbolKind.sonde), new Org.pique(SymbolKind.pressostat, "basse pression")], PipeRole.aspiration, pas: 44);
            b.link(a1, new Ref(id: cp, port: 0), PipeRole.aspiration);
            foreach (var (n, ps) in b.s.items.filter(a0 => a0.kind == SymbolKind.pressostat).enumerated()) {
                ps.label = n == 0 ? "HP" : "BP";
            }
            foreach (var k in b.s.pipes.indices()) {
                b.s.pipes [k].puissance = P;
                b.s.pipes [k].indice = true;
            }
        }
        public static void autoTes(Schema s) {
            foreach (var k in s.pipes.indices()) {
                if (!(s.pipes [k].role != PipeRole.signal)) continue;
                var pp = s.pipes [k];
                if (!(((s.item(pp.from)) is {} n) && (n.kind == SymbolKind.noeud))) {
                    continue;
                }
                var autres = s.pipes.filter(a0 => (a0.from == n.id || a0.to == n.id) && a0.role != PipeRole.signal && a0.id != pp.id);
                if (!(autres.count() >= 2)) {
                    continue;
                }
                CGPoint direction(SchemaPipe q) {
                    var pts = SchemaGeo.route(s, q);
                    if (!(pts.count() >= 2)) {
                        return new CGPoint(0, 0);
                    }
                    var (a, b) = q.from == n.id ? (pts [0], pts [1]) : (pts [pts.count() - 1], pts [pts.count() - 2]);
                    var l = max(hypot(b.x - a.x, b.y - a.y), 0.001);
                    return new CGPoint(x: (b.x - a.x) / l, y: (b.y - a.y) / l);
                }
                var d = direction(pp);
                var aligne = autres.contains(a0 => { var o = direction(a0); return abs(o.x + d.x) < 0.1 && abs(o.y + d.y) < 0.1; });
                if (aligne) {
                    s.pipes [k].tesPassage = 1;
                } else {
                    s.pipes [k].tesDerivation = 1;
                }
            }
        }
        public static void autoKvs(Schema s) {
            if (!(s.kind == SchemaKind.hydraulique)) {
                return;
            }
            var serie = new[] { 0.25, 0.4, 0.63, 1, 1.6, 2.5, 4, 6.3, 10, 16, 25, 40, 63, 100, 160 }.ToList();
            var res = SchemaCalc.compute(s);
            foreach (var k in s.items.indices()) {
                if (!(new[] { SymbolKind.vanne2VMot, SymbolKind.vanne3V, SymbolKind.vanneTA }.ToList().contains(s.items [k].kind))) continue;
                var id = s.items [k].id;
                var cs = res.chemins.filter(a0 => a0.items.contains(id));
                var q = max(cs.filter(a0 => !a0.terminal.label.isEmpty()).reduce(0.0, (a0, a1) => a0 + a1.debit), 0) / 1000;
                if (!(q > 0)) {
                    continue;
                }
                var lim = s.items [k].kind == SymbolKind.vanneTA ? 8.0 : 25.0;
                s.items [k].kvs = serie.firstV(a0 => pow(q / a0, 2) * 100 <= lim) ?? 160;
            }
        }
        public static void autoDN(Schema s) {
            var res = SchemaCalc.compute(s);
            var fl = Fluides.eau(s.fluide, t: s.temperature);
            foreach (var k in s.pipes.indices()) {
                if (!(s.pipes [k].role != PipeRole.signal)) continue;
                var hydro = s.kind == SchemaKind.hydraulique;
                var q = res.pipes [s.pipes [k].id]?.debit ?? 0;
                var mat = hydro ? (q > 4000 ? "acier" : "cuivre") : "cuivre";
                s.pipes [k].materiau = mat;
                if (!((Tubes.liste.get(mat)) is {} liste)) {
                    continue;
                }
                var choix = liste.last()?.nom ?? s.pipes [k].dn;
                foreach (var t in liste) {
                    var pp = s.pipes [k];
                    pp.dn = t.nom;
                    pp.materiau = mat;
                    var r = SchemaCalc.tuyau(pp, debit: q, s, fl: fl);
                    var cible = hydro ? r.vMax : (r.vMin + r.vMax) / 2;
                    if ((hydro && q <= 0) || (r.vitesse <= cible && (!hydro || r.r <= 150))) {
                        choix = t.nom;
                        break;
                    }
                }
                s.pipes [k].dn = choix;
            }
        }
    }
}
