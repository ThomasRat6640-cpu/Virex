// Briques de chauffage : production (générateur seul, cascade à pompes individuelles ou à pompe commune, sous-station, bois avec
// protection retour), découplage (bouteille, tampon 4 piquages, tampon 2 piquages en série), collecteurs, départs (radiateurs,
// plancher, batteries), retour et sécurité. Chaque brique applique ses règles (voir Regles.cs) et passe le vérificateur sans bloquant.
using static Virex.Core.PidGen;
using static Virex.Core.PidGen.SchemaGenerator;

namespace Virex.Core.Hydro;

/// Contexte d'une composition de chauffage (ou d'eau glacée avec bouteille, mêmes briques avec d'autres couleurs).
public sealed class Chaud
{
    public readonly B b; public readonly Comprehension c; public readonly Fiche f;
    public PipeRole A = PipeRole.aller, R = PipeRole.retour;
    public const double yA = 300, yR = 160, pasGen = 150;
    public List<Generateur> gens = [];
    public List<Circuit> circuits = [];
    public bool ecs, reseau, vapeurPrimaire, froid;
    public double dT, pTot;
    public SymbolKind? dec;            // découplage dessiné (bouteille, tampon 4 piquages, ou tampon 2 piquages en série)
    public bool decouple;              // vrai découplage (pompes des deux côtés)
    public bool serieRetour;           // tampon 2 piquages en série sur le retour
    public bool commune;               // cascade à pompe commune
    public bool ecsV3V;                // ECS d'une PAC par vanne 3 voies directionnelle en sortie de PAC
    public string? pompePrincipale;
    readonly List<UUID> aN = [], rN = [];
    public UUID? echangeur;
    double p0x;

    public Chaud(B b, Comprehension c, Fiche f) { this.b = b; this.c = c; this.f = f; }

    // MARK: - Symboles et noms des générateurs

    public static SymbolKind symbole(Generateur g) => g.estBois ? SymbolKind.chaudiereBois : g.estPac ? SymbolKind.pac : g.genre == TypeGen.groupeFroid ? SymbolKind.groupeFroid : SymbolKind.chaudiere;
    public static string nomType(Generateur g) => g.genre switch
    {
        TypeGen.condensation => "Chaudière condensation", TypeGen.classique => g.type.Contains("fioul") ? "Chaudière fioul" : "Chaudière", TypeGen.buches => "Chaudière bûches",
        TypeGen.plaquettes => "Chaudière plaquettes", TypeGen.granules => "Chaudière granulés", TypeGen.pacAirEau => "PAC air/eau", TypeGen.pacEauEau => "PAC eau/eau",
        TypeGen.groupeFroid => "Groupe froid", TypeGen.sousStation => "Échangeur", TypeGen.vapeur => "Échangeur vapeur/eau",
        _ => g.type.Contains("gaz") ? "Chaudière gaz" : g.type.Contains("fioul") ? "Chaudière fioul" : "Chaudière",
    };
    static string infoType(Generateur g) => g.genre switch { TypeGen.condensation => "condensation", TypeGen.buches => "bûches", TypeGen.plaquettes => "plaquettes", TypeGen.granules => "granulés", _ => "" };
    Org pompe(string label, bool dbl, bool clapetIntegre, string info = "")
    {
        if (!dbl) return new Org.o(SymbolKind.pompe, label);
        return new Org.o(SymbolKind.pompeDouble, label);
    }
    List<Org> pompeEtClapet(string label, bool dbl, bool clapetIntegre) => dbl && clapetIntegre ? [pompe(label, true, true)] : [pompe(label, dbl, false), new Org.o(SymbolKind.clapet)];

    // MARK: - Production

    public (Ref finDep, double xd) production()
    {
        var n = gens.Count;
        Ref finDep; double xd;
        List<Ref> departs = [];
        if (reseau)
        {
            var e = b.put(SymbolKind.echangeur, 60, 230, label: vapeurPrimaire ? "Échangeur vapeur/eau" : "Échangeur", info: vapeurPrimaire ? "sous-station vapeur/eau" : "sous-station");
            echangeur = e;
            departs.Add(new Ref(e, 2));
            if (!vapeurPrimaire) primaireSousStation(e);
        }
        else for (int i = 0; i < n; i++)
        {
            var g = gens[i];
            var id = b.put(symbole(g), 40, yA - 12 + i * pasGen, rot: 90, label: nomType(g) + (n > 1 ? $" {i + 1}" : "") + (g.kW > 0 ? $" {Fmt.n(g.kW, 0)} kW" : ""), kW: g.kW, info: infoType(g));
            departs.Add(new Ref(id, 1));
            if (g.genre == TypeGen.buches) dechargeThermique(id);
        }
        p0x = b.port(departs[0]).x;
        var bois = gens.Any(g => g.estBois);
        var g0 = gens[0];
        var labelP = dec != null && decouple ? (froid ? "P prim" : "P prim") : "P1";
        if (n == 1)
        {
            List<Org> o = [Briques.soupape(froid ? "4 bar" : "3 bar"), new Org.o(SymbolKind.vanne)];
            if (reseau) o.Add(new Org.pique(SymbolKind.sonde));
            o.AddRange([new Org.pique(SymbolKind.manometre), new Org.pique(SymbolKind.purgeur)]);
            o.AddRange(pompeEtClapet(labelP, g0.pompeDouble, g0.clapetIntegre));
            if (ecsV3V) o.Add(new Org.o(SymbolKind.vanne3V, "V3V ECS"));
            o.Add(new Org.o(SymbolKind.vanne));
            if (bois) o.AddRange([new Org.te("bypass"), new Org.o(SymbolKind.vanne)]);
            (finDep, xd, _) = b.chaine(departs[0], p0x, yA, Dir.droite, o, A, pas: 38);
        }
        else
        {
            // Cascade : chaque générateur a sa soupape (avant toute vanne), ses vannes, sa vanne d'équilibrage, et sa pompe avec clapet (pompes individuelles)
            // ou sa vanne 2 voies tout ou rien (pompe commune, R1 p. 94-95). Les départs se rejoignent sur une colonne à droite.
            List<(Ref fin, double x)> fins = [];
            for (int i = 0; i < n; i++)
            {
                List<Org> o = [new Org.espace(100), Briques.soupape("3 bar"), new Org.o(SymbolKind.vanne)];
                if (commune) o.AddRange([new Org.o(SymbolKind.vanne2VMot, $"V2V G{i + 1}"), new Org.o(SymbolKind.vanneTA)]);
                else o.AddRange([.. pompeEtClapet($"P ch{i + 1}", gens[i].pompeDouble, gens[i].clapetIntegre), new Org.o(SymbolKind.vanneTA), new Org.o(SymbolKind.vanne)]);
                var (fin, x, _) = b.chaine(departs[i], p0x, yA + i * pasGen, Dir.droite, o, A, pas: 36);
                fins.Add((fin, x));
            }
            foreach (var v in b.s.items.Where(i => i.kind == SymbolKind.vanne2VMot && i.label.StartsWith("V2V G"))) v.info = "tout ou rien, séquence des générateurs";
            var xj = fins.Max(z => z.x) + 40;
            var prec = new Ref(b.noeud(xj, yA + (n - 1) * pasGen), 0);
            b.link(fins[n - 1].fin, prec, A);
            for (int i = n - 2; i >= 0; i--)
            {
                var nj = new Ref(b.noeud(xj, yA + i * pasGen), 0);
                b.link(fins[i].fin, nj, A); b.link(prec, nj, A); prec = nj;
            }
            List<Org> co = [new Org.pique(SymbolKind.manometre), new Org.pique(SymbolKind.purgeur), new Org.pique(SymbolKind.sonde)];
            if (ecsV3V && !commune) co.Add(new Org.o(SymbolKind.vanne3V, "V3V ECS"));
            co.Add(new Org.o(SymbolKind.vanne));
            if (commune) co.AddRange([.. pompeEtClapet("P1", g0.pompeDouble, g0.clapetIntegre), .. (ecsV3V ? new List<Org> { new Org.o(SymbolKind.vanne3V, "V3V ECS") } : []), new Org.o(SymbolKind.vanne)]);
            if (bois) co.AddRange([new Org.te("bypass"), new Org.o(SymbolKind.vanne)]);
            (finDep, xd, _) = b.chaine(prec, xj, yA, Dir.droite, co, A, pas: 38);
        }
        pompePrincipale = b.s.items.FirstOrDefault(i => Topologie.estPompe(i))?.id;
        return (finDep, xd);
    }

    /// Primaire d'une sous-station : vanne et filtre à l'arrivée, vanne 2 voies de régulation et compteur d'énergie au retour (R4 p. 36, R32 p. 3).
    void primaireSousStation(UUID e)
    {
        var (fa, _, _) = b.chaine(new Ref(e, 0), 38, 248, Dir.gauche, [new Org.o(SymbolKind.filtre), new Org.o(SymbolKind.vanne, "V arrivée")], A, pas: 40);
        var (fr, _, _) = b.chaine(new Ref(e, 1), 38, 212, Dir.gauche, [new Org.o(SymbolKind.vanne2VMot, "V2V primaire"), new Org.o(SymbolKind.compteurCalo), new Org.o(SymbolKind.vanne, "V retour")], R, pas: 40);
        foreach (var v in b.s.items.Where(i => i.label == "V2V primaire")) v.info = "régulation de la température secondaire";
        // Débit primaire : régime du réseau s'il est donné, sinon écart du secondaire (annoncé)
        var dtp = f.departPrimaire > 0 ? Math.Abs(f.departPrimaire - f.retourPrimaire) : dT;
        if (f.departPrimaire <= 0) c.hypotheses.Add($"Régime primaire non dit : débit primaire établi avec l'écart du secondaire ({Fmt.n(dT, 0)} K), à reprendre avec le régime du réseau.");
        var q = pTot * 3600 / (4.186 * Math.Max(dtp, 1));
        var prim = new HashSet<string>(b.s.items.Where(i => i.label is "V arrivée" or "V retour" or "V2V primaire" || (i.kind == SymbolKind.filtre && i.x < 40) || (i.kind == SymbolKind.compteurCalo && i.x < 40)).Select(i => i.id)) { e };
        foreach (var p in b.s.pipes.Where(p => prim.Contains(p.from) && prim.Contains(p.to) && (p.from != e || p.fromPort <= 1) && (p.to != e || p.toPort <= 1))) p.debitManuel = q;
    }

    /// Décharge thermique d'une chaudière à bûches : eau froide, vanne, vanne de décharge thermique, serpentin, égout (R16 p. 49).
    void dechargeThermique(UUID ch)
    {
        var it = b.s.item(ch)!;
        var pin = b.port(new Ref(ch, 3)); var pout = b.port(new Ref(ch, 4));
        var ef = b.put(SymbolKind.eauFroide, pin.x - 150, pin.y - 40, label: "EF décharge");
        var (fin, _, _) = b.chaine(new Ref(ef, 0), pin.x - 130, pin.y - 40, Dir.droite, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.soupapeThermique, "VDT", null)], PipeRole.ef, pas: 40);
        b.link(fin, new Ref(ch, 3), PipeRole.ef);
        var eg = b.put(SymbolKind.egout, pout.x - 40, pout.y + 40, label: "Égout");
        b.link(new Ref(ch, 4), new Ref(eg, 0), PipeRole.ef);
        foreach (var v in b.s.items.Where(i => i.kind == SymbolKind.soupapeThermique)) v.info = "bulbe dans la chaudière, " + Briques.defaut;
    }

    // MARK: - Découplage

    /// Pose le découplage et rend le départ des collecteurs, le retour, et l'abscisse des collecteurs.
    public (Ref collA, Ref? collR, Ref retourDebut, double xRetour, double xCollecteur) decouplage(Ref finDep, double xd)
    {
        if (dec is not { } d) return (finDep, null, finDep, 0, xd + 60);
        var bx = xd + 80; var ym = (yA + yR) / 2;
        var serie = !decouple;
        // Tampon 2 piquages en série : posé pour que ses piquages tombent sur les lignes (aller en bas sur le départ, retour en haut sur le retour)
        if (serie && d == SymbolKind.ballonTampon) ym = serieRetour ? yR - 70 : yA + 70;
        var label = d == SymbolKind.ballonTampon ? (serie ? "Tampon 2 piquages" : (froid ? "Ballon" : "Tampon")) : "Bouteille";
        var di = b.put(d, bx, ym, label: label, info: serie ? (serieRetour ? "en série sur le retour" : "en série sur le départ") : "");
        if (serie && !serieRetour)
        {
            // Tampon 2 piquages en série sur le départ : entrée en bas, sortie en haut (R1 p. 55)
            b.link(finDep, new Ref(di, 1), A);
            var (s1, _, _) = b.chaine(new Ref(di, 2), bx + 24, ym + 70, Dir.droite, [new Org.o(SymbolKind.vanne)], A, pas: 38);
            accessoiresTampon(di, bx, ym);
            // La sortie haute redescend en ligne droite sur le rail aller des collecteurs
            var nS = b.noeud(bx + 110, ym + 70); b.link(s1, new Ref(nS, 0), A);
            return (new Ref(nS, 0), null, finDep, 0, bx + 110);
        }
        if (serie && serieRetour)
        {
            accessoiresTampon(di, bx, ym);
            return (finDep, new Ref(di, 2), new Ref(di, 1), bx - 40, bx + 110);
        }
        b.link(finDep, new Ref(di, 0), A);
        Ref collA = new(di, 2), collR = new(di, 3);
        if (d == SymbolKind.ballonTampon)
        {
            accessoiresTampon(di, bx, ym);
            // Vannes sur les piquages secondaires du tampon (vanne collée à chaque équipement)
            var (a1, _, _) = b.chaine(collA, bx + 24, ym + 70, Dir.droite, [new Org.o(SymbolKind.vanne)], A, pas: 36);
            var vr = b.put(SymbolKind.vanne, bx + 60, ym - 70, rot: 180);
            b.link(new Ref(vr, 1), collR, R);
            collA = a1; collR = new Ref(vr, 0);
        }
        return (collA, collR, new Ref(di, 1), bx - 40, bx + 110);
    }
    void accessoiresTampon(UUID di, double bx, double ym)
    {
        var pv = b.put(SymbolKind.vanne, bx, ym + 118, rot: 90); b.link(new Ref(di, 4), new Ref(pv, 0), A);
        var pu = b.put(SymbolKind.purgeur, bx, ym + 158); b.link(new Ref(pv, 1), new Ref(pu, 0), A);
        // Vidange droite sous le tampon (les lignes partent des piquages latéraux, rien ne passe dessous)
        var vd = b.put(SymbolKind.vanneNF, bx, ym - 120, rot: 270, label: "Vidange"); b.link(new Ref(di, 5), new Ref(vd, 0), R);
    }

    // MARK: - Collecteurs et départs

    public double collecteurs(Ref collA, double x0, bool sd, bool prioriteEcs)
    {
        var nA0 = b.noeud(x0, yA); b.link(collA, new Ref(nA0, 0), A);
        var nR0 = b.noeud(x0, yR);
        aN.Add(nA0); rN.Add(nR0);
        if (sd)
        {
            var s = b.put(SymbolKind.soupapeDiff, x0, (yA + yR) / 2 + 20, rot: 270, label: "SD", info: "réglée au ΔP nominal, " + Briques.defaut);
            b.link(new Ref(nA0, 0), new Ref(s, 0), A); b.link(new Ref(s, 1), new Ref(nR0, 0), R);
        }
        if (!prioriteEcs) return x0 + 60;
        // Priorité ECS sans découplage : la branche du ballon part en tête, puis une vanne 2 voies coupe le chauffage pendant la charge
        var nE = b.noeud(x0 + 24, yA); b.link(new Ref(nA0, 0), new Ref(nE, 0), A);
        teEcs = nE;
        var v = b.put(SymbolKind.vanne2VMot, x0 + 56, yA, label: "V2V chauffage", info: "fermée pendant la priorité ECS");
        b.link(new Ref(nE, 0), new Ref(v, 0), A);
        var nX = b.noeud(x0 + 88, yA); b.link(new Ref(v, 1), new Ref(nX, 0), A);
        aN.Add(nX);
        return x0 + 130;
    }
    UUID? teEcs;
    public UUID nR0 => rN[0];

    Ref piquer(double cx) { var nA = b.noeud(cx, yA); b.link(new Ref(aN[^1], 0), new Ref(nA, 0), A); aN.Add(nA); return new Ref(nA, 0); }
    void rendre(Ref pied, double xr) { var nR = b.noeud(xr, yR); b.link(pied, new Ref(nR, 0), R); rN.Add(nR); }

    enum Genre { radiateur, plancher, batterie }
    static Genre genre(Circuit ci) => ci.emetteur.Contains("plancher") || ci.emetteur.Contains("sol chauffant") ? Genre.plancher
        : (ci.emetteur.Contains("radiateur") || ci.emetteur == "" ? Genre.radiateur : Genre.batterie);
    public static bool estPlancher(Circuit ci) => genre(ci) == Genre.plancher;
    public static bool estRadiateur(Circuit ci) => genre(ci) == Genre.radiateur;
    public static bool aDebitVariable(Circuit ci) => genre(ci) != Genre.plancher;   // robinets thermostatiques ou vannes 2 voies

    static (List<Org> aller, List<Org> retour) organesEnPlus(Circuit ci, bool sansTA)
    {
        List<Org> a = [], r = [];
        foreach (var p in ci.plus)
        {
            if (p.Contains("filtre")) a.Add(new Org.o(SymbolKind.filtre));
            else if (p.Contains("thermo")) a.Add(new Org.pique(SymbolKind.thermometre));
            else if (p.Contains("mano")) a.Add(new Org.pique(SymbolKind.manometre));
            else if (p.Contains("compteur")) r.Add(new Org.o(SymbolKind.compteurCalo));
            else if (p.Contains("desemb") || p.Contains("boue")) r.Add(new Org.o(SymbolKind.desembouer));
            else if (p.Contains("equilibrage") && !sansTA) r.Add(new Org.o(SymbolKind.vanneTA));
        }
        return (a.Take(3).ToList(), r.Take(3).ToList());
    }
    static string court(string s, string defaut) { s = s.Trim(); return s == "" ? defaut : (s.Length > 22 ? s[..22] : s); }

    public double departs(double xc)
    {
        int k = 0;
        foreach (var ci in circuits)
        {
            k++;
            var g = genre(ci);
            var (plusA, plusR) = organesEnPlus(ci, sansTA: g != Genre.radiateur);
            var nom = court(ci.nom, $"Circuit {k}");
            xc = g switch
            {
                Genre.radiateur => radiateurs(ci, nom, k, xc, plusA, plusR),
                Genre.plancher => plancher(ci, nom, k, xc, plusA, plusR),
                _ => batteries(ci, nom, k, xc, plusA, plusR),
            };
        }
        return xc;
    }

    /// Radiateurs en colonnes bitube de 4 au plus : robinet thermostatique à l'entrée, té de réglage à la sortie (règle RADIATEUR-TE-REGLAGE).
    /// Pompe du départ à vitesse variable : les robinets thermostatiques font varier le débit (R1 p. 33, R16 p. 16).
    double radiateurs(Circuit ci, string nom, int k, double cx, List<Org> plusA, List<Org> plusR)
    {
        const double largeur = 170.0, pasEtage = 100.0;
        var dep = piquer(cx);
        List<Org> bas = [new Org.o(SymbolKind.vanne), .. plusA.Where(o => o is Org.o)];
        Ref? v3 = null; double yv = 0;
        var (haut, _, yb) = (dep, cx, yA);
        if (ci.v3v)
        {
            bas.Add(new Org.o(SymbolKind.vanne3V, $"V3V {k}"));
            (haut, _, yb) = b.chaine(dep, cx, yA, Dir.haut, bas, A, pas: 42);
            v3 = haut; yv = yb; bas = [];
        }
        if (ci.pompe == true) bas.AddRange([.. pompeEtClapet($"P {k}", ci.pompeDouble, false), new Org.o(SymbolKind.vanne)]);
        bas.AddRange(plusA.Where(o => o is Org.pique));
        var yRetour = yA - 60 + 34.0 * (plusR.Count + 1);
        var prevu = yb + 40.0 * bas.Count(o => o is not Org.espace);
        if (prevu < yRetour) bas.Add(new Org.espace(yRetour - prevu));
        (haut, _, yb) = b.chaine(haut, cx, yb, Dir.haut, bas, A, pas: 40);

        var cols = (ci.nombre + 3) / 4;
        var rangs = (ci.nombre + cols - 1) / cols;
        var kWun = ci.kW / ci.nombre;
        var prevA = haut; UUID? retourPrec = null; UUID retour0 = "";
        int r = 0;
        for (int j = 0; j < cols; j++)
        {
            var x = cx + j * (largeur + 40);
            var tete = prevA;
            if (cols > 1) { var h = b.noeud(x, yb + 30); b.link(prevA, new Ref(h, 0), A); prevA = new Ref(h, 0); tete = prevA; }
            List<UUID> nRet = [];
            for (int e = 0; e < rangs && r < ci.nombre; e++, r++)
            {
                var yF = yb + 90 + e * pasEtage;
                var na = b.noeud(x, yF + 10); b.link(tete, new Ref(na, 0), A); tete = new Ref(na, 0);
                var rt = b.put(SymbolKind.robinetThermo, x + 22, yF + 10); b.link(new Ref(na, 0), new Ref(rt, 0), A);
                var rad = b.put(SymbolKind.radiateur, x + largeur / 2, yF, label: ci.nombre > 1 ? $"R{k}.{r + 1}" : nom, kW: kWun, dT: dT, info: kWun > 0 ? $"{Fmt.n(kWun * 1000, 0)} W" : "puissance à calculer");
                b.link(new Ref(rt, 1), new Ref(rad, 0), A);
                var tr = b.put(SymbolKind.teReglage, x + largeur - 22, yF - 10); b.link(new Ref(rad, 1), new Ref(tr, 0), R);
                var nr = b.noeud(x + largeur, yF - 10); b.link(new Ref(tr, 1), new Ref(nr, 0), R);
                nRet.Add(nr);
            }
            for (int i = nRet.Count - 1; i > 0; i--) b.link(new Ref(nRet[i], 0), new Ref(nRet[i - 1], 0), R);
            var pied = b.noeud(x + largeur, yb + 10); b.link(new Ref(nRet[0], 0), new Ref(pied, 0), R);
            if (j == 0) retour0 = pied;
            if (retourPrec != null) b.link(new Ref(pied, 0), new Ref(retourPrec, 0), R);
            retourPrec = pied;
        }
        var xr = cx + largeur;
        var depuis = new Ref(retour0, 0);
        if (v3 != null)
        {
            var nb = b.noeud(xr, yv); b.link(depuis, new Ref(nb, 0), R);
            b.link(new Ref(nb, 0), new Ref(v3.id, 2), R);
            depuis = new Ref(nb, 0);
        }
        List<Org> ro = [.. plusR, new Org.o(SymbolKind.vanne)];
        var (finR, _, _) = b.chaine(depuis, xr, yRetour, Dir.bas, ro, R, pas: 34);
        rendre(finR, xr);
        return cx + cols * (largeur + 40);
    }

    /// Plancher chauffant : vanne 3 voies si la production sort trop chaud, pompe et clapet, sonde de départ, thermostat de sécurité à réarmement manuel
    /// qui coupe la pompe (R16 p. 15), vanne et vanne d'équilibrage au retour.
    double plancher(Circuit ci, string nom, int k, double cx, List<Org> plusA, List<Org> plusR)
    {
        var dep = piquer(cx);
        Ref haut = dep; double yv = yA; UUID? v3 = null;
        if (ci.v3v)
        {
            List<Org> bas = [new Org.o(SymbolKind.vanne), .. plusA.Where(o => o is Org.o), new Org.o(SymbolKind.vanne3V, $"V3V {k}")];
            (haut, _, yv) = b.chaine(dep, cx, yA, Dir.haut, bas, A, pas: 42);
            v3 = haut.id;
        }
        List<Org> o = ci.v3v ? [] : [new Org.o(SymbolKind.vanne), .. plusA.Where(x => x is Org.o)];
        if (ci.pompe == true || ci.v3v) o.AddRange(pompeEtClapet($"P {k}", ci.pompeDouble, false));
        o.AddRange([new Org.pique(SymbolKind.sonde), new Org.pique(SymbolKind.aquastat, $"55 °C · {Briques.defaut}"), .. plusA.Where(x => x is Org.pique), new Org.o(SymbolKind.vanne)]);
        var (sortie, _, ys) = b.chaine(haut, cx, yv, Dir.haut, o, A, pas: 40);
        var pl = b.put(SymbolKind.plancher, cx + 24, ys + 58, label: nom, kW: ci.kW, dT: 5, info: ci.kW > 0 ? $"{Fmt.n(ci.kW, 1)} kW" : "puissance à calculer");
        b.link(sortie, new Ref(pl, 0), A);
        var xr = cx + 48;
        var (rr, _, yr) = b.chaine(new Ref(pl, 1), xr, ys + 40, Dir.bas, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.vanneTA)], R, pas: 40);
        Ref depuis = rr;
        if (v3 != null)
        {
            var nb = b.noeud(xr, yv); b.link(rr, new Ref(nb, 0), R);
            b.link(new Ref(nb, 0), new Ref(v3, 2), R);
            depuis = new Ref(nb, 0); yr = yv;
        }
        // Organes du retour entre la ligne aller et la ligne retour, jamais posés sur une conduite
        List<Org> ro = [.. plusR, new Org.o(SymbolKind.vanne)];
        var (finR, _, _) = b.chaine(depuis, xr, yA - 6, Dir.bas, ro, R, pas: 30);
        rendre(finR, xr);
        return cx + 130;
    }

    /// Batteries (CTA, aérotherme, ventilo-convecteur) : UNE pompe par départ (vitesse variable), puis chaque batterie avec vanne et vanne
    /// d'équilibrage à l'aller, vanne, vanne 2 voies et thermomètre au retour.
    double batteries(Circuit ci, string nom, int k, double cx, List<Org> plusA, List<Org> plusR)
    {
        var kWun = ci.kW / ci.nombre;
        if (ci.nombre == 1)
        {
            // Une seule batterie : chaque chandelle monte droit du rail à la batterie, avec tous les organes du départ dessus
            var dep1 = piquer(cx + Briques.entraxeBatterie);   // aller à droite, retour à gauche : la paire tient dans la place du départ
            List<Org> av = [new Org.o(SymbolKind.vanne)];
            if (ci.pompe == true) av.AddRange([.. pompeEtClapet($"P {k}", ci.pompeDouble, false), new Org.o(SymbolKind.vanne)]);
            av.AddRange(plusA);
            var (_, nR1) = Briques.batterie(b, froid, cx + Briques.entraxeBatterie / 2, yA, yR, A, R, nom, kWun, froid ? 5 : dT, kWun > 0 ? $"{Fmt.n(kWun, 1)} kW" : "puissance à calculer",
                avant: av, apresRetour: plusR, depuisAller: dep1, allerADroite: true);
            rN.Add(nR1);
            return cx + Briques.entraxeBatterie + 110;
        }
        var dep = piquer(cx);
        List<Org> o = [new Org.o(SymbolKind.vanne)];
        if (ci.pompe == true) o.AddRange([.. pompeEtClapet($"P {k}", ci.pompeDouble, false), new Org.o(SymbolKind.vanne)]);
        o.AddRange(plusA);
        var (tronc, _, yH) = b.chaine(dep, cx, yA, Dir.haut, o, A, pas: 40);
        // Rails du départ : aller au-dessus, retour juste en dessous ; la descente du retour longe le tronc aller (deux chandelles)
        var yRA = yH + 70; var yRR = yRA - 30;
        var nT = b.noeud(cx, yRA); b.link(tronc, new Ref(nT, 0), A);
        var prevA = new Ref(nT, 0);
        var xD = cx + 44;
        var nD = b.noeud(xD, yRR);
        var prevR = nD;
        double xb = cx + 110;
        List<UUID> rails = [];
        for (int i = 0; i < ci.nombre; i++)
        {
            var (nA, nR) = Briques.batterie(b, froid, xb, yRA, yRR, A, R, ci.nombre > 1 ? $"{nom} {i + 1}" : nom, kWun, froid ? 5 : dT, kWun > 0 ? $"{Fmt.n(kWun, 1)} kW" : "puissance à calculer", allerADroite: true);
            b.link(prevA, new Ref(nA, 0), A); prevA = new Ref(nA, 0);
            rails.Add(nR);
            xb += 300;
        }
        // Retour : du dernier piquage vers la descente (les piquages se suivent de droite à gauche)
        for (int i = rails.Count - 1; i > 0; i--) b.link(new Ref(rails[i], 0), new Ref(rails[i - 1], 0), R);
        b.link(new Ref(rails[0], 0), new Ref(nD, 0), R);
        var (finR, _, _) = b.chaine(new Ref(nD, 0), xD, (yA + yR) / 2 + 40, Dir.bas, [.. plusR, new Org.o(SymbolKind.vanne)], R, pas: 30);
        rendre(finR, xD);
        return xb + 20;
    }

    // MARK: - Eau chaude sanitaire

    public double ecsBallon(double xc)
    {
        var ballonL = f.ballonL > 0 ? f.ballonL : 200;
        Ref fin; double xf;
        var v3e = ecsV3V ? b.s.items.FirstOrDefault(i => i.label == "V3V ECS") : null;
        if (v3e != null)
        {
            // Branche du ballon sur la voie directionnelle de la vanne 3 voies, sous la ligne retour, puis vers le ballon
            v3e.info = "directionnelle : chauffage ou ECS (priorité ECS)";
            xf = xc + 120;
            var y0 = yR - 70;   // sous la ligne retour et sous la vidange du tampon
            var p2 = b.port(new Ref(v3e.id, 2));
            var n1 = b.noeud(p2.x, y0); b.link(new Ref(v3e.id, 2), new Ref(n1, 0), A);
            var n2 = b.noeud(xf - 70, y0); b.link(new Ref(n1, 0), new Ref(n2, 0), A);
            (fin, _, _) = b.chaine(new Ref(n2, 0), xf - 70, y0, Dir.haut, [new Org.espace(60), new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.clapet), new Org.o(SymbolKind.vanne)], A, pas: 36);
        }
        else if (decouple || teEcs == null)
        {
            var dep = piquer(xc);
            (fin, xf, _) = b.chaine(dep, xc, yA, Dir.droite, [new Org.o(SymbolKind.vanne), .. pompeEtClapet("P ECS", false, false), new Org.o(SymbolKind.vanne)], A, pas: 36);
        }
        else
        {
            // Branche du ballon depuis la tête du collecteur, sous le retour, puis vanne de priorité
            xf = xc + 120;
            var y0 = yR - 70;   // sous la ligne retour et sous la vidange du tampon
            var n1 = b.noeud(b.s.item(teEcs)!.x, y0); b.link(new Ref(teEcs, 0), new Ref(n1, 0), A);
            var n2 = b.noeud(xf - 70, y0); b.link(new Ref(n1, 0), new Ref(n2, 0), A);
            (fin, _, _) = b.chaine(new Ref(n2, 0), xf - 70, y0, Dir.haut, [new Org.espace(60), new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.vanne2VMot, "Priorité ECS"), new Org.o(SymbolKind.clapet)], A, pas: 36);
            foreach (var v in b.s.items.Where(i => i.label == "Priorité ECS")) v.info = "ouverte pendant la priorité ECS";
        }
        var bx = xf + 70;
        var kW = f.ecsKW;
        if (kW <= 0) c.hypotheses.Add("Puissance d'échange du ballon : à calculer (besoins d'ECS) ; pas de débit de charge sans elle.");
        var bal = b.put(SymbolKind.ballon, bx, yA - 32, label: $"ECS {Fmt.n(ballonL, 0)} L", kW: kW, dT: 15, info: $"{Fmt.n(ballonL, 0)} L");
        b.link(fin, new Ref(bal, 0), A);
        var pr = b.port(new Ref(bal, 1));
        var nh = b.noeud(xf - 10, pr.y); b.link(new Ref(bal, 1), new Ref(nh, 0), R);
        var (pied, _, _) = b.chaine(new Ref(nh, 0), xf - 10, pr.y, Dir.bas, [new Org.o(SymbolKind.vanneTA), new Org.o(SymbolKind.vanne)], R, pas: 34);
        rendre(pied, xf - 10);
        Briques.sanitaire(b, bal, bx, c, f.bouclage);
        if (c.solaire) SchemaGenerator.solaire(b, bal, c);
        return bx + 380;
    }

    // MARK: - Retour et sécurité

    public void retour(Ref? collR, Ref retourDebut, double xRetour, double xCollecteur)
    {
        for (int i = rN.Count - 1; i > 0; i--) b.link(new Ref(rN[i], 0), new Ref(rN[i - 1], 0), R);
        var bois = gens.Any(g => g.estBois);
        var n = gens.Count;
        var vaseInfo = Briques.volumeVase(f.volumeEauL, froid ? 40 : c.regimeDepart, froid ? 4 : 3);
        List<Org> ro = [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.desembouer), new Org.te("vidange"), new Org.pique(SymbolKind.manometre)];
        if (bois) ro.Add(new Org.o(SymbolKind.vanne3V, "V3V anti-retour"));
        if (n == 1) ro.AddRange([new Org.o(SymbolKind.vanne), new Org.pique(SymbolKind.vase, vaseInfo)]);
        Ref finR;
        if (collR != null) { b.link(new Ref(nR0, 0), collR, R); (finR, _, _) = b.chaine(retourDebut, xRetour + 40, b.port(retourDebut).y, Dir.gauche, ro, R, pas: bois ? 46 : 38); }
        else (finR, _, _) = b.chaine(new Ref(nR0, 0), xCollecteur, yR, Dir.gauche, ro, R, pas: bois ? 46 : 38);
        var retours = reseau ? [new Ref(echangeur!, 3)] : b.s.items.Where(i => Topologie.estGenerateur(i) && i.kind != SymbolKind.capteurSolaire).Select(i => new Ref(i.id, 0)).ToList();
        if (n == 1) b.link(finR, retours[0], R);
        else retourCascade(finR, retours, vaseInfo);
        foreach (var v in b.s.items.Where(i => i.label == "V3V anti-retour")) v.info = "anti-retour froid, retour chaudière au-dessus de 60 °C";
        // Dérivation de la protection retour : du té du départ vers la voie B de la vanne 3 voies
        if (bois && b.tes.TryGetValue("bypass", out var te) && b.s.items.FirstOrDefault(i => i.label == "V3V anti-retour") is { } v3)
            b.link(new Ref(te, 0), new Ref(v3.id, 2), A, bend: b.s.item(te)!.x);
        // Vidange au point bas du retour
        if (b.tes.TryGetValue("vidange", out var tv) && b.s.item(tv) is { } nvd)
        {
            var vd = b.put(SymbolKind.vanneNF, nvd.x, nvd.y - 32, rot: 270, label: "Vidange");
            b.link(new Ref(tv, 0), new Ref(vd, 0), R);
        }
        if (b.piquageVase is { } pv) Briques.remplissage(b, pv, (b.s.item(pv)!.y) - 90);
    }

    /// Retour d'une cascade : une vanne par générateur, et une conduite d'expansion qu'aucune vanne ne coupe entre chaque générateur et le
    /// vase commun (décision Thomas) ; en option, un vase par générateur côté générateur.
    void retourCascade(Ref finR, List<Ref> retours, string vaseInfo)
    {
        // Vanne de retour de chaque générateur posée en vertical, sous son raccord : son repère ne tombe pas sur la ligne de départ
        var xm = p0x + 85; var xe = p0x + 20; var xv = p0x + 44;
        var prec = new Ref(b.noeud(xm, yR), 0);
        b.link(finR, prec, R);
        var basColonne = prec.id;
        List<UUID> es = [];
        for (int i = 0; i < retours.Count; i++)
        {
            var pr = b.port(retours[i]);
            var e = b.noeud(xe, pr.y); b.link(new Ref(e, 0), retours[i], R);
            var fn = b.noeud(xv, pr.y); b.link(new Ref(e, 0), new Ref(fn, 0), R);
            var v = b.put(SymbolKind.vanne, xv, pr.y - 32, rot: 90);
            b.link(new Ref(v, 1), new Ref(fn, 0), R);
            var nj = new Ref(b.noeud(xm, pr.y - 52), 0);
            b.link(prec, nj, R); prec = nj;
            b.link(nj, new Ref(v, 0), R);
            es.Add(e);
            if (f.vaseParGenerateur) { var info = Briques.volumeVase(0, 0); b.vase(e, xe, pr.y, horiz: true, info, R); b.piquageVase ??= e; }
        }
        if (f.vaseParGenerateur) return;
        Briques.vaseCommun(b, es, vaseInfo, R, basColonne);
    }

    // MARK: - Fin

    public void finir(double xRegul)
    {
        Briques.cablerAquastats(b);
        SchemaGenerator.cablerRegulation(b, x: xRegul, y: yR - 120);
        Briques.finirPompes(b);
    }
}
