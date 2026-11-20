// Brique « CO2 transcritique booster » (R744, supermarché). Dessin : HP en haut, aspirations en bas ; compresseurs BT à gauche (ils
// refoulent dans l'aspiration MT), compresseurs MT, compresseur parallèle s'il est demandé ; séparateur d'huile, récupération de chaleur
// s'il y en a une, gas cooler, vanne haute pression (VHP), réservoir flash ; la vanne de gaz flash (VFG) renvoie la vapeur du réservoir
// vers l'aspiration MT (ou le compresseur parallèle l'aspire). Postes à détente électronique : meubles et chambres positifs sur
// l'aspiration MT, négatifs sur l'aspiration BT. Pression à l'arrêt : groupe de maintien et soupape du réservoir.
// Sources : Hussmann, système transcritique au CO2, 3182569_G (juin 2026), p. 6 et 8 ; Danfoss AK-PC 782A, BC245386497365fr-000101
// (2023.12), § 5.7 ; Danfoss Application Handbook AB13778641621700-000801 (2025.01), PDF p. 157 et 159.
using static Virex.Core.PidGen.SchemaGenerator;

namespace Virex.Core.Froid;

public static class BriqueCo2
{
    const double yHP = 600, yGaz = 500, yL = 300, yAM = 230, yAB = 60;
    static readonly PipeRole HP = PipeRole.refoulement, L = PipeRole.liquide, BP = PipeRole.aspiration;

    static bool negatif(Enceinte e) => e.type is TypeEnceinte.meubleNegatif or TypeEnceinte.negative or TypeEnceinte.tunnelSurgelation;

    public static (Schema, PidGen.SchemaGenerator.Comprehension) booster(FicheFroid f, string nom, PidGen.SchemaGenerator.Comprehension c)
    {
        var b = new B(new Schema(nom) { kind = SchemaKind.frigorifique, fluide = "r744" });
        var ench = f.enceintes.Count > 0 ? f.enceintes : [new Enceinte { type = TypeEnceinte.meublePositif }, new Enceinte { type = TypeEnceinte.meubleNegatif }];
        var P = f.kW ?? ench.Where(e => e.kW != null).Sum(e => e.kW!.Value);
        var aBT = ench.Any(negatif);
        int nBT = aBT ? 2 : 0, nMT = 2;
        c.hypotheses.Add($"Nombre de compresseurs non dit : {nMT} MT{(aBT ? $" et {nBT} BT" : "")} dessinés (à préciser).");

        // 1. Compresseurs BT : aspiration BT, refoulement dans l'aspiration MT (clapet au refoulement)
        var hps = new List<(UUID ps, UUID cp)>(); var nCollMT = new List<UUID>(); var nCollBT = new List<UUID>(); var nRef = new List<UUID>();
        for (int i = 0; i < nBT; i++)
        {
            var x = 80 + i * 90;
            var cpi = b.put(SymbolKind.compresseur, x, 140, rot: 90, label: $"CPB{i + 1}", info: "compresseur BT");
            var (ri, _, _) = b.chaine(new Ref(cpi, 1), x, 160, Dir.haut, [new Org.o(SymbolKind.clapet)], BP, pas: 36);
            var nm = b.noeud(x, yAM); b.link(ri, new Ref(nm, 0), BP); nCollMT.Add(nm);
            var na = b.noeud(x, yAB); b.link(new Ref(na, 0), new Ref(cpi, 0), BP); nCollBT.Add(na);
        }
        // Compresseurs MT : aspiration MT, refoulement vers le collecteur HP (pressostat HP, clapet, vanne)
        double x0 = 80 + nBT * 90 + (aBT ? 60 : 0);
        var xMT = new List<double>();
        for (int i = 0; i < nMT; i++)
        {
            var x = x0 + i * 90; xMT.Add(x);
            var cpi = b.put(SymbolKind.compresseur, x, 330, rot: 90, label: $"CPM{i + 1}", info: "compresseur MT");
            var nb0 = b.s.items.Count;
            var (ri, _, _) = b.chaine(new Ref(cpi, 1), x, 350, Dir.haut, [new Org.pique(SymbolKind.pressostat, "haute pression"), new Org.o(SymbolKind.clapet), new Org.o(SymbolKind.vanne)], HP, pas: 44);
            hps.Add((b.s.items.Skip(nb0).First(it => it.kind == SymbolKind.pressostat).id, cpi));
            var nr = b.noeud(x, yHP); b.link(ri, new Ref(nr, 0), HP); nRef.Add(nr);
            var na = b.noeud(x, yAM); b.link(new Ref(na, 0), new Ref(cpi, 0), BP); nCollMT.Add(na);
        }
        // Compresseur parallèle : aspire la vapeur du réservoir flash
        UUID? nAspPar = null;
        if (f.parallele)
        {
            var x = x0 + nMT * 90; xMT.Add(x);
            var cpi = b.put(SymbolKind.compresseur, x, 330, rot: 90, label: "CPP", info: "compresseur parallèle (aspiration au réservoir flash)");
            var nb0 = b.s.items.Count;
            var (ri, _, _) = b.chaine(new Ref(cpi, 1), x, 350, Dir.haut, [new Org.pique(SymbolKind.pressostat, "haute pression"), new Org.o(SymbolKind.clapet), new Org.o(SymbolKind.vanne)], HP, pas: 44);
            hps.Add((b.s.items.Skip(nb0).First(it => it.kind == SymbolKind.pressostat).id, cpi));
            var nr = b.noeud(x, yHP); b.link(ri, new Ref(nr, 0), HP); nRef.Add(nr);
            var na = b.noeud(x, 270); b.link(new Ref(na, 0), new Ref(cpi, 0), BP);
            var na2 = b.noeud(x + 45, 270); b.link(new Ref(na2, 0), new Ref(na, 0), BP); nAspPar = na2;
        }
        for (int i = 0; i + 1 < nRef.Count; i++) b.link(new Ref(nRef[i], 0), new Ref(nRef[i + 1], 0), HP);
        for (int i = nCollMT.Count - 1; i > 0; i--) b.link(new Ref(nCollMT[i], 0), new Ref(nCollMT[i - 1], 0), BP);
        for (int i = nCollBT.Count - 1; i > 0; i--) b.link(new Ref(nCollBT[i], 0), new Ref(nCollBT[i - 1], 0), BP);
        double xProd = xMT[^1] + (f.parallele ? 45 : 0);

        // 2. Séparateur d'huile et retour d'huile vers l'aspiration MT
        var (sh, xs, _) = b.chaine(new Ref(nRef[^1], 0), xMT[^1], yHP, Dir.droite, [new Org.espace(f.parallele ? 60 : 30), new Org.o(SymbolKind.separateurHuile, "Séparateur d'huile")], HP, pas: 70);
        var sep = b.s.items.Last(i => i.kind == SymbolKind.separateurHuile);
        var po = b.port(new Ref(sep.id, 2));
        var (fo, _, _) = b.chaine(new Ref(sep.id, 2), po.x, po.y, Dir.bas, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.voyant)], PipeRole.huile, pas: 40);
        var nh = b.noeud(po.x, yAM); b.link(fo, new Ref(nh, 0), PipeRole.huile); b.link(new Ref(nh, 0), new Ref(nCollMT[^1], 0), BP);

        // 3. Récupération de chaleur (si demandée), gas cooler, vanne HP, réservoir flash
        Ref versGc = sh; double xg = xs + 170;
        if (f.recuperation == true)
        {
            var rc = b.put(SymbolKind.echangeur, xs + 100, yHP - 18, label: "Récupération de chaleur", info: "récupération de chaleur sur l'eau chaude (côté eau à raccorder)");
            b.link(sh, new Ref(rc, 0), HP);
            var r1 = b.port(new Ref(rc, 1));
            var nR1 = b.noeud(r1.x - 30, r1.y); b.link(new Ref(rc, 1), new Ref(nR1, 0), HP);
            var nR2 = b.noeud(r1.x - 30, yHP - 70); b.link(new Ref(nR1, 0), new Ref(nR2, 0), HP);
            var nR3 = b.noeud(xs + 200, yHP - 70); b.link(new Ref(nR2, 0), new Ref(nR3, 0), HP);
            var nR4 = b.noeud(xs + 200, yHP); b.link(new Ref(nR3, 0), new Ref(nR4, 0), HP);
            versGc = new Ref(nR4, 0); xg = xs + 300;
        }
        var gc = b.put(SymbolKind.condenseur, xg, yHP - 18, label: "Gas cooler", info: "refroidisseur de gaz");
        b.link(versGc, new Ref(gc, 0), HP);
        var g1 = b.port(new Ref(gc, 1));
        var xV = g1.x - 30;
        var nG1 = b.noeud(xV, g1.y); b.link(new Ref(gc, 1), new Ref(nG1, 0), HP);
        var nb1 = b.s.items.Count;
        var (vh, _, _) = b.chaine(new Ref(nG1, 0), xV, g1.y, Dir.bas, [new Org.o(SymbolKind.detendeurElec, "VHP")], HP, pas: 40);
        foreach (var it in b.s.items.Skip(nb1).Where(i => i.label == "VHP")) it.info = "vanne haute pression (régulation de la pression du gas cooler)";
        var xR = xV + 190; const double yR = 400;
        var rf = b.put(SymbolKind.bouteilleBP, xR, yR, label: "Réservoir flash", info: "réservoir de détente (moyenne pression)");
        var r1p = b.port(new Ref(rf, 1));
        var nV = b.noeud(xV, r1p.y); b.link(vh, new Ref(nV, 0), L); b.link(new Ref(nV, 0), new Ref(rf, 1), L);
        // Vapeur du réservoir : vanne de gaz flash vers l'aspiration MT ; compresseur parallèle s'il existe ; soupape ; groupe de maintien
        var rt = b.port(new Ref(rf, 0));
        var nGp = b.noeud(xR, 480); b.link(new Ref(rf, 0), new Ref(nGp, 0), BP);
        var nGt = b.noeud(xR, yGaz); b.link(new Ref(nGp, 0), new Ref(nGt, 0), BP);
        var so = b.put(SymbolKind.soupape, xR + 50, yGaz + 40, label: "Soupape", info: "soupape du réservoir, côté vapeur, rejet direct à l'atmosphère");
        b.link(new Ref(nGt, 0), new Ref(so, 0), BP);
        var xF = xs + 40;
        var nb2 = b.s.items.Count;
        var (fg, _, _) = b.chaine(new Ref(nGt, 0), xR, yGaz, Dir.gauche, [new Org.espace(30), new Org.o(SymbolKind.detendeurElec, "VFG")], BP, pas: 50);
        foreach (var it in b.s.items.Skip(nb2).Where(i => i.label == "VFG")) it.info = "vanne de gaz flash (vers l'aspiration MT)";
        var nF1 = b.noeud(xF, yGaz); b.link(fg, new Ref(nF1, 0), BP);
        var nF2 = b.noeud(xF, yAM); b.link(new Ref(nF1, 0), new Ref(nF2, 0), BP); b.link(new Ref(nF2, 0), new Ref(nh, 0), BP);
        if (nAspPar is { } np)
        {
                        var xp = b.s.item(np)!.x;
            var nP2 = b.noeud(xp, 480); b.link(new Ref(nGp, 0), new Ref(nP2, 0), BP); b.link(new Ref(nP2, 0), new Ref(np, 0), BP);
        }
        b.put(SymbolKind.groupeMaintien, xR + 130, yR + 10, label: "Groupe de maintien", info: "groupe auxiliaire de maintien de la pression du CO2 à l'arrêt");
        b.put(SymbolKind.detecteurGaz, x0 - 30, 430, label: "DG1", info: "détecteur de CO2 avec alarme (salle des machines)");

        // 4. Liquide : du réservoir flash vers les postes
        var rb = b.port(new Ref(rf, 3));
        var nL0 = b.noeud(xR, yL); b.link(new Ref(rf, 3), new Ref(nL0, 0), L);
        var (lg, xl, _) = b.chaine(new Ref(nL0, 0), xR, yL, Dir.droite, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.deshydrateur), new Org.o(SymbolKind.voyant)], L, pas: 44);

        // 5. Postes à détente électronique ; retours sur l'aspiration MT (positif) ou BT (négatif)
        var prevL = lg; var xPoste = xl + 120; var aspMT = new List<UUID>(); var aspBT = new List<UUID>();
        var regs = new List<(UUID enc, List<UUID> sondes, List<UUID> act)>();
        int k = 0, nSd = 0;
        foreach (var e in ench.OrderBy(negatif))
        {
            k++;
            var xsP = new List<double>();
            for (int j = 0; j < Math.Max(1, e.evaporateurs); j++) { xsP.Add(xPoste); xPoste += 130; }
            xPoste += 130;
            var neg = negatif(e); var yRet = neg ? yAB : yAM;
            var sondesD = new List<UUID>(); var act = new List<UUID>(); double yEv = 0;
            foreach (var x in xsP)
            {
                var nT = b.noeud(x, yL); b.link(prevL, new Ref(nT, 0), L); prevL = new Ref(nT, 0);
                var nb0 = b.s.items.Count;
                var (h, _, yFin) = b.chaine(new Ref(nT, 0), x, yL, Dir.haut, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.electrovanne), new Org.o(SymbolKind.filtre, "Filtre"), new Org.o(SymbolKind.detendeurElec)], L, pas: 44);
                var det = b.s.items.Skip(nb0).Last(i => i.kind == SymbolKind.detendeurElec); act.Add(det.id);
                yEv = yFin + 44 + 30;
                var ev = b.put(SymbolKind.evaporateurPlafonnier, x + 22, yEv, kW: (e.kW ?? 0) / xsP.Count);
                b.link(h, new Ref(ev, 0), L);
                var xr = x + 44; var yS = yEv - 30;
                var nS = b.noeud(xr, yS - 22); b.link(new Ref(ev, 1), new Ref(nS, 0), BP);
                var (cap, _, _) = b.chaine(new Ref(nS, 0), xr, yS - 22, Dir.bas, [new Org.pique(SymbolKind.sonde, "surchauffe"), new Org.pique(SymbolKind.sondePression)], BP, pas: 22);
                var (fv, _, _) = b.chaine(cap, xr, b.port(cap).y, Dir.bas, [new Org.o(SymbolKind.vanne)], BP, pas: 34);
                var nAs = b.noeud(xr, yRet); b.link(fv, new Ref(nAs, 0), BP); (neg ? aspBT : aspMT).Add(nAs);
                var sd = b.put(SymbolKind.sonde, x + 22 - 36, yEv + 6, rot: 90, label: $"SD{++nSd}", info: "sonde de dégivrage"); sondesD.Add(sd);
            }
            var xc = xsP.Average() + 22; var yc = yEv + 34;
            var encIt = new SchemaItem(SymbolKind.enceinte, xc, yc, label: BriqueDx.nomEnceinte(e, k), info: e.kW is double kw ? $"{Fmt.n(kw, 1)} kW" : "puissance à calculer");
            b.s.items.Insert(0, encIt);
            var sa = b.put(SymbolKind.sonde, xc - 90, yc + 50, rot: 180, label: $"SA{k}", info: "sonde d'ambiance");
            var sondes = new List<UUID> { sa }; sondes.AddRange(sondesD);
            if (e.type is TypeEnceinte.negative or TypeEnceinte.positive or TypeEnceinte.nonDit) b.put(SymbolKind.alarmePersonne, xc - 90, yc - 50, label: $"APE{k}", info: "alarme personne enfermée");
            if (e.type == TypeEnceinte.negative)
            {
                b.put(SymbolKind.soupapeEquilibrage, xc + 110, yc + 40, label: $"SE{k}", info: "soupape d'équilibrage chauffée");
                act.Add(b.put(SymbolKind.resistance, xc + 90, yc + 58, label: $"RSE{k}", info: "résistance de la soupape d'équilibrage"));
                b.put(SymbolKind.rechauffageSol, xc - 96, yc - 92, label: $"RS{k}", info: "réchauffage de sol");
            }
            regs.Add((encIt.id, sondes, act));
        }
        // Rails d'aspiration : MT vers le collecteur MT (après le retour d'huile), BT vers le collecteur BT
        for (int i = aspMT.Count - 1; i > 0; i--) b.link(new Ref(aspMT[i], 0), new Ref(aspMT[i - 1], 0), BP);
        if (aspMT.Count > 0) b.link(new Ref(aspMT[0], 0), new Ref(nF2, 0), BP);
        for (int i = aspBT.Count - 1; i > 0; i--) b.link(new Ref(aspBT[i], 0), new Ref(aspBT[i - 1], 0), BP);
        if (aspBT.Count > 0 && nCollBT.Count > 0) b.link(new Ref(aspBT[0], 0), new Ref(nCollBT[^1], 0), BP);

        foreach (var ps in b.s.items.Where(i => i.kind == SymbolKind.pressostat)) ps.label = "HP";
        foreach (var (ps, cp) in hps) b.link(new Ref(ps, 0), new Ref(cp, 2), PipeRole.signal);
        foreach (var (enc, sondes, act) in regs)
        {
            var e = b.s.item(enc)!;
            var rg = b.put(SymbolKind.regulateur, e.x + 40, e.y + 56, label: $"Rég {regs.FindIndex(r => r.enc == enc) + 1}");
            foreach (var so2 in sondes) BriqueDx.lier(b, rg, new Ref(so2, 1));
            foreach (var a in act) BriqueDx.lier(b, rg, new Ref(a, b.s.item(a)!.kind == SymbolKind.resistance ? 0 : 2));
        }
        foreach (var p in b.s.pipes.Where(p => p.role != PipeRole.signal)) { p.puissance = p.role == PipeRole.huile ? 0 : P; p.materiau = "acier"; p.indice = true; }

        c.lignes.Add($"CO2 transcritique booster{(P > 0 ? $", {Fmt.n(P, 0)} kW" : ", puissance à calculer")} : compresseurs MT{(aBT ? ", compresseurs BT refoulant dans l'aspiration MT" : "")}{(f.parallele ? ", compresseur parallèle sur le réservoir flash" : "")}, séparateur d'huile, {(f.recuperation == true ? "récupération de chaleur, " : "")}gas cooler, vanne haute pression, réservoir flash et vanne de gaz flash vers l'aspiration MT");
        c.lignes.Add("Pression à l'arrêt : groupe de maintien et soupape du réservoir (côté vapeur) ; détecteur de CO2 avec alarme");
        foreach (var (e, i) in ench.OrderBy(negatif).Select((e, i) => (e, i))) c.lignes.Add($"{BriqueDx.nomEnceinte(e, i + 1)} : détente électronique (filtre, capteurs en sortie), retour sur l'aspiration {(negatif(e) ? "BT" : "MT")}");
        c.hypotheses.Add("Pressions de service et de calcul (gas cooler, réservoir, aspirations) : à définir avec le fabricant.");
        return (b.s, c);
    }
}
