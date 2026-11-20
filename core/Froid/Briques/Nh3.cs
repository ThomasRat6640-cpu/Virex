// Brique « installation à l'ammoniac » (R717), noyée par pompes ou par thermosiphon (B5). Dessin : HP en haut, BP en bas ; salle des
// machines à gauche (compresseurs, séparateur et pot d'huile, condenseur évaporatif, réservoir HP, purgeur d'incondensables, détection,
// ventilation, arrêts d'urgence) ; bouteille séparatrice BP au centre ; enceintes à droite, sur trois rails : gaz chauds, alimentation
// en liquide, retour humide. Tuyauteries en acier (Danfoss Application Handbook AB13778641621700-000801, 2025.01, p. 10).
// Purge d'huile : deux vannes dont une à contrepoids, et captage (arrêté du 16/07/1997, art. 43). Détection, ventilation et arrêt
// d'urgence en au moins deux points (arrêté du 19/11/2009, annexe ; arrêté du 16/07/1997, art. 42). Dégivrage par gaz chauds : électrovanne
// liquide (1), électrovanne d'aspiration humide à ouverture douce (2), électrovanne gaz chauds (3), évacuation des condensats par un
// régulateur de pression de dégivrage (4) (Danfoss, même guide, p. 76-78).
using static Virex.Core.PidGen.SchemaGenerator;

namespace Virex.Core.Froid;

public static class BriqueNh3
{
    const double yHP = 560, yGC = 40, yL = 300, yA = 170;   // rail des gaz chauds sous les pompes ; ses colonnes montent vers les évaporateurs
    static readonly PipeRole HP = PipeRole.refoulement, L = PipeRole.liquide, BP = PipeRole.aspiration;

    public static (Schema, PidGen.SchemaGenerator.Comprehension) dessiner(FicheFroid f, string nom, PidGen.SchemaGenerator.Comprehension c)
    {
        var cascade = f.architecture == Architecture.cascade;   // cascade NH3/CO2 : l'ammoniac condense le CO2 dans l'échangeur cascade
        var b = new B(new Schema(nom) { kind = SchemaKind.frigorifique, fluide = "r717" });
        var ench = f.enceintes.Count > 0 ? f.enceintes : [new Enceinte()];
        var pompe = f.architecture != Architecture.noyeThermosiphon;
        var gazChauds = f.degivrage == Degivrage.gazChauds && !cascade;   // pas de gaz chauds d'ammoniac dans les évaporateurs à CO2
        var P = f.kW ?? 0;
        var nCp = Math.Max(1, f.compresseurs ?? 2);
        if (f.compresseurs == null) c.hypotheses.Add("Nombre de compresseurs non dit : 2 dessinés (à préciser).");

        // 1. Compresseurs en parallèle entre le collecteur d'aspiration sèche et le collecteur de refoulement
        var cps = new List<UUID>(); var nRef = new List<UUID>(); var nAsp = new List<UUID>();
        for (int i = 0; i < nCp; i++)
        {
            var x = 80 + i * 90;
            var cpi = b.put(SymbolKind.compresseur, x, 330, rot: 90, label: $"CP{i + 1}", info: "compresseur (technologie à préciser)");
            var (ri, _, _) = b.chaine(new Ref(cpi, 1), x, 350, Dir.haut, [new Org.pique(SymbolKind.pressostat, "haute pression"), new Org.o(SymbolKind.clapet), new Org.o(SymbolKind.vanne)], HP, pas: 44);
            var nr = b.noeud(x, yHP); b.link(ri, new Ref(nr, 0), HP);
            var (ai, _, _) = b.chaine(new Ref(cpi, 0), x, 310, Dir.bas, [new Org.o(SymbolKind.vanne)], BP, pas: 44);
            var na = b.noeud(x, yA - 60); b.link(ai, new Ref(na, 0), BP);
            cps.Add(cpi); nRef.Add(nr); nAsp.Add(na);
        }
        for (int i = 0; i + 1 < nCp; i++) { b.link(new Ref(nRef[i], 0), new Ref(nRef[i + 1], 0), HP); b.link(new Ref(nAsp[i + 1], 0), new Ref(nAsp[i], 0), BP); }
        double xProd = 80 + (nCp - 1) * 90;
        // Séparateur d'huile, pot d'huile, purge à deux vannes (dont une à contrepoids) vers le captage
        var (sh, xs, _) = b.chaine(new Ref(nRef[^1], 0), xProd, yHP, Dir.droite, [new Org.o(SymbolKind.separateurHuile, "Séparateur d'huile")], HP, pas: 70);
        var sep = b.s.items.Last(i => i.kind == SymbolKind.separateurHuile);
        var po = b.port(new Ref(sep.id, 2));
        var (fo, _, yo) = b.chaine(new Ref(sep.id, 2), po.x, po.y, Dir.bas, [new Org.o(SymbolKind.vanne)], PipeRole.huile, pas: 40);
        var pot = b.put(SymbolKind.potPurge, po.x, yo - 60, label: "Pot d'huile");
        b.link(fo, new Ref(pot, 0), PipeRole.huile);
        var pp = b.port(new Ref(pot, 2));
        var (fp, _, ypp) = b.chaine(new Ref(pot, 2), pp.x, pp.y, Dir.bas, [new Org.o(SymbolKind.vanne, "Purge 1"), new Org.o(SymbolKind.vanneNF, "Purge 2")], PipeRole.huile, pas: 40);
        var cap = b.put(SymbolKind.egout, pp.x, ypp - 50, label: "Captage", info: "captage vers neutralisation");
        b.link(fp, new Ref(cap, 0), PipeRole.huile);
        foreach (var v in b.s.items.Where(i => i.label == "Purge 2")) v.info = "vanne à contrepoids (fermeture automatique)";
        // Condenseur évaporatif, purgeur d'incondensables, réservoir HP avec double soupape vers le rejet
        var cd = b.put(SymbolKind.condenseurEvaporatif, xs + 130, yHP - 14, label: "Condenseur évaporatif");
        var nApres = b.noeud(xs + 40, yHP); b.link(sh, new Ref(nApres, 0), HP);   // piquage des gaz chauds, après le séparateur d'huile
        b.link(new Ref(nApres, 0), new Ref(cd, 0), HP);
        var pi = b.put(SymbolKind.purgeurIncondensables, xs + 130, yHP + 60, label: "Purgeur d'incondensables");
        b.link(new Ref(pi, 0), new Ref(cd, 0), HP);
        var p1 = b.port(new Ref(cd, 1));
        var nC = b.noeud(p1.x - 30, p1.y); b.link(new Ref(cd, 1), new Ref(nC, 0), L);
        var (rh, _, _) = b.chaine(new Ref(nC, 0), p1.x - 30, p1.y, Dir.bas, [new Org.o(SymbolKind.reservoirLiquide, "Réservoir HP")], L, pas: 46);
        var res = b.s.items.Last(i => i.kind == SymbolKind.reservoirLiquide);
        var ds = b.put(SymbolKind.doubleSoupape, res.x + 50, res.y + 10, label: "Double soupape", info: "avec inverseur, rejet vers un endroit sûr");
        var nDs = b.noeud(res.x + 50, res.y - 30); b.link(rh, new Ref(nDs, 0), L); b.link(new Ref(nDs, 0), new Ref(ds, 0), L);
        // Liquide HP vers la bouteille BP par la vanne à flotteur (détente)
        var (lv, xl, _) = b.chaine(new Ref(nDs, 0), res.x + 50, res.y - 30, Dir.droite, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.vanneFlotteur, "Vanne de niveau")], L, pas: 46);

        // 2. Bouteille séparatrice BP : gaz vers les compresseurs, liquide vers les pompes (ou par gravité), retour humide
        double xb, xSalle; UUID bt;
        if (!cascade)
        {
            xb = xl + 120; xSalle = xb;
            bt = b.put(SymbolKind.bouteilleBP, xb, 250, label: "Bouteille BP");
            var pin = b.port(new Ref(bt, 1));
            var nIn = b.noeud(pin.x - 30, pin.y); b.link(lv, new Ref(nIn, 0), L); b.link(new Ref(nIn, 0), new Ref(bt, 1), PipeRole.liquide);
            var ptop = b.port(new Ref(bt, 0));
            var nTop = b.noeud(ptop.x, 415); b.link(new Ref(bt, 0), new Ref(nTop, 0), BP);   // gaz de la bouteille vers les compresseurs, au-dessus du pot d'huile
            var nTopG = b.noeud(xProd + 30, 415); b.link(new Ref(nTop, 0), new Ref(nTopG, 0), BP);
            var nTopB = b.noeud(xProd + 30, yA - 60); b.link(new Ref(nTopG, 0), new Ref(nTopB, 0), BP); b.link(new Ref(nTopB, 0), new Ref(nAsp[^1], 0), BP);
        }
        else
        {
            // Échangeur cascade : l'ammoniac s'évapore côté gauche (entrée liquide en bas, vapeur en haut vers les compresseurs),
            // le CO2 se condense côté droit (vapeur en haut, liquide en bas vers le séparateur CO2)
            var xe = xl + 110; xSalle = xe;
            var ec = b.put(SymbolKind.echangeur, xe, 330, label: "Échangeur cascade", info: "évaporateur de l'ammoniac, condenseur du CO2");
            var e1 = b.port(new Ref(ec, 1));
            var nE1 = b.noeud(e1.x - 40, e1.y); b.link(lv, new Ref(nE1, 0), L, bend: e1.x - 40); b.link(new Ref(nE1, 0), new Ref(ec, 1), L);
            var e0 = b.port(new Ref(ec, 0));
            var nE0 = b.noeud(e0.x - 15, e0.y); b.link(new Ref(ec, 0), new Ref(nE0, 0), BP);
            var nTop = b.noeud(e0.x - 15, 415); b.link(new Ref(nE0, 0), new Ref(nTop, 0), BP);
            var nTopG = b.noeud(xProd + 30, 415); b.link(new Ref(nTop, 0), new Ref(nTopG, 0), BP);
            var nTopB = b.noeud(xProd + 30, yA - 60); b.link(new Ref(nTopG, 0), new Ref(nTopB, 0), BP); b.link(new Ref(nTopB, 0), new Ref(nAsp[^1], 0), BP);
            xb = xe + 170;
            bt = b.put(SymbolKind.bouteilleBP, xb, 250, label: "Séparateur CO2", info: "séparateur de liquide du CO2 (côté utilisation)");
            var e3 = b.port(new Ref(ec, 3)); var pin = b.port(new Ref(bt, 1));
            var nE3 = b.noeud(e3.x + 30, e3.y); b.link(new Ref(ec, 3), new Ref(nE3, 0), L);
            var nE3b = b.noeud(e3.x + 30, pin.y); b.link(new Ref(nE3, 0), new Ref(nE3b, 0), L); b.link(new Ref(nE3b, 0), new Ref(bt, 1), L);
            var e2 = b.port(new Ref(ec, 2)); var ptop = b.port(new Ref(bt, 0));
            var nV1 = b.noeud(ptop.x, 400); b.link(new Ref(bt, 0), new Ref(nV1, 0), BP);
            var nV2 = b.noeud(e2.x + 60, 400); b.link(new Ref(nV1, 0), new Ref(nV2, 0), BP);
            var nV3 = b.noeud(e2.x + 60, e2.y); b.link(new Ref(nV2, 0), new Ref(nV3, 0), BP); b.link(new Ref(nV3, 0), new Ref(ec, 2), BP);
            // Pression à l'arrêt : groupe de maintien ; soupape côté vapeur, rejet direct à l'atmosphère (Danfoss 2025.01, PDF p. 157 et 159)
            var so = b.put(SymbolKind.soupape, ptop.x + 50, 440, label: "Soupape CO2", info: "côté vapeur, rejet direct à l'atmosphère");
            b.link(new Ref(nV1, 0), new Ref(so, 0), BP);
            b.put(SymbolKind.groupeMaintien, xb + 110, 420, label: "Groupe de maintien", info: "groupe auxiliaire de maintien de la pression du CO2 à l'arrêt");
            b.put(SymbolKind.detecteurGaz, xb + 70, 330, label: "DG2", info: "détecteur de CO2 avec alarme");
        }
        var pbas = b.port(new Ref(bt, 3));
        var nBas = b.noeud(pbas.x, pbas.y - 60); b.link(new Ref(bt, 3), new Ref(nBas, 0), L);
        Ref alim;
        if (pompe)
        {
            // Deux pompes de recirculation en parallèle, chacune avec ses vannes et son clapet
            var n1 = b.noeud(pbas.x + 60, pbas.y - 60); b.link(new Ref(nBas, 0), new Ref(n1, 0), L);
            var nTop1 = b.noeud(pbas.x + 60, pbas.y - 100); b.link(new Ref(n1, 0), new Ref(nTop1, 0), L);
            var sorties = new List<Ref>();
            foreach (var (yy, k) in new[] { (pbas.y - 60, 1), (pbas.y - 100, 2) })
            {
                var depart = k == 1 ? n1 : nTop1;
                var (pf, _, _) = b.chaine(new Ref(depart, 0), pbas.x + 60, yy, Dir.droite, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.pompe, $"PR{k}"), new Org.o(SymbolKind.clapet), new Org.o(SymbolKind.vanne)], L, pas: 40);
                sorties.Add(pf);
            }
            var xc = pbas.x + 60 + 4 * 40 + 40;
            var nc1 = b.noeud(xc, pbas.y - 60); b.link(sorties[0], new Ref(nc1, 0), L);
            var nc2 = b.noeud(xc, pbas.y - 100); b.link(sorties[1], new Ref(nc2, 0), L); b.link(new Ref(nc2, 0), new Ref(nc1, 0), L);
            var nUp = b.noeud(xc, yL); b.link(new Ref(nc1, 0), new Ref(nUp, 0), L);
            alim = new Ref(nUp, 0);
            foreach (var pr in b.s.items.Where(i => i.label.StartsWith("PR"))) pr.info = "pompe de recirculation de fluide frigorigène";
        }
        else
        {
            // Thermosiphon : la bouteille est au-dessus des évaporateurs, le liquide descend par gravité
            var nUp = b.noeud(pbas.x + 80, pbas.y - 60); b.link(new Ref(nBas, 0), new Ref(nUp, 0), L);
            var nUp2 = b.noeud(pbas.x + 80, yL); b.link(new Ref(nUp, 0), new Ref(nUp2, 0), L);
            alim = new Ref(nUp2, 0);
        }
        // Retour humide vers la bouteille
        var pret = b.port(new Ref(bt, 2));
        var nRet = b.noeud(pret.x + 30, pret.y); b.link(new Ref(nRet, 0), new Ref(bt, 2), PipeRole.aspiration);
        var nRetB = b.noeud(pret.x + 30, yA); b.link(new Ref(nRetB, 0), new Ref(nRet, 0), PipeRole.aspiration);
        // Gaz chauds : piqués sur le collecteur de refoulement, rail au-dessus de l'alimentation
        Ref? gc = null;
        if (gazChauds)
        {
            var nG1 = b.noeud(xs + 40, yGC); b.link(new Ref(nApres, 0), new Ref(nG1, 0), HP);
            gc = new Ref(nG1, 0);
        }

        // 3. Postes noyés : alimentation (1), évaporateur, retour humide (2) ; gaz chauds (3) et évacuation des condensats (4)
        var xPoste = b.port(alim).x + 160; var retours = new List<UUID>(); int k2 = 0, nSd = 0;
        var prevL = alim; var prevG = gc;
        foreach (var e in ench)
        {
            for (int j = 0; j < Math.Max(1, e.evaporateurs); j++) {
            k2++;
            var x = xPoste; xPoste += 280;
            var nT = b.noeud(x, yL); b.link(prevL, new Ref(nT, 0), L); prevL = new Ref(nT, 0);
            var nb0 = b.s.items.Count;
            var (h, _, yFin) = b.chaine(new Ref(nT, 0), x, yL, Dir.haut, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.electrovanne, $"EV{k2}.1"), new Org.o(SymbolKind.vanne, $"VR{k2}"), new Org.te($"drain{k2}")], L, pas: 44);
            foreach (var it in b.s.items.Skip(nb0)) { if (it.label == $"EV{k2}.1") it.info = "électrovanne d'alimentation en liquide"; if (it.label == $"VR{k2}") it.info = "vanne de réglage"; }
            var yEv = yFin + 44 + 30;
            var ev = b.put(SymbolKind.evaporateurPlafonnier, x + 22, yEv, kW: (e.kW ?? 0) / Math.Max(1, e.evaporateurs));
            b.link(h, new Ref(ev, 0), L);
            var xr = x + 44;
            var nO = b.noeud(xr, yEv - 30 - 30); b.link(new Ref(ev, 1), new Ref(nO, 0), PipeRole.aspiration);
            var (fr, _, _) = b.chaine(new Ref(nO, 0), xr, yEv - 60, Dir.bas, [new Org.o(SymbolKind.electrovanne, $"EV{k2}.2"), new Org.o(SymbolKind.vanne)], PipeRole.aspiration, pas: 40);
            foreach (var it in b.s.items.Where(i => i.label == $"EV{k2}.2")) it.info = "électrovanne d'aspiration humide, ouverture douce en deux temps";
            var nRr = b.noeud(xr, yA); b.link(fr, new Ref(nRr, 0), PipeRole.aspiration); retours.Add(nRr);
            if (gazChauds && prevG is { } pg)
            {
                var nG = b.noeud(xr + 40, yGC); b.link(pg, new Ref(nG, 0), HP); prevG = new Ref(nG, 0);
                var (gv, _, _) = b.chaine(new Ref(nG, 0), xr + 40, yGC, Dir.haut, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.electrovanne, $"EV{k2}.3")], HP, pas: 36);
                b.link(gv, new Ref(nO, 0), HP);
                foreach (var it in b.s.items.Where(i => i.label == $"EV{k2}.3")) it.info = "électrovanne gaz chauds, ouverture douce";
                var nd = b.tes[$"drain{k2}"];
                var dx0 = b.s.item(nd)!;
                var nD1 = b.noeud(x - 40, dx0.y); b.link(new Ref(nd, 0), new Ref(nD1, 0), L);
                var (dv, _, _) = b.chaine(new Ref(nD1, 0), x - 40, dx0.y, Dir.bas, [new Org.o(SymbolKind.regulateurPression, $"RPD{k2}"), new Org.o(SymbolKind.vanne)], L, pas: 44);
                foreach (var it in b.s.items.Where(i => i.label == $"RPD{k2}")) it.info = "régulateur de pression de dégivrage (évacuation des condensats)";
                var nD2 = b.noeud(x - 40, yA); b.link(dv, new Ref(nD2, 0), PipeRole.aspiration); retours.Add(nD2);
            }
            var sd = b.put(SymbolKind.sonde, x + 22 - 36, yEv + 6, rot: 90, label: $"SD{++nSd}", info: "sonde de dégivrage");
            var xc = x + 22; var yc = yEv + 34;
            var nomE = BriqueDx.nomEnceinte(e, k2) + (e.evaporateurs > 1 ? $" — évaporateur {j + 1}" : "");
            b.s.items.Insert(0, new SchemaItem(SymbolKind.enceinte, xc, yc, label: nomE, info: e.kW is double kw ? $"{Fmt.n(kw / Math.Max(1, e.evaporateurs), 1)} kW" : "puissance à calculer"));
            var sa = b.put(SymbolKind.sonde, xc - 90, yc + 50, rot: 180, label: $"SA{k2}", info: "sonde d'ambiance");
            if (e.type is not (TypeEnceinte.meublePositif or TypeEnceinte.meubleNegatif)) b.put(SymbolKind.alarmePersonne, xc - 90, yc - 50, label: $"APE{k2}", info: "alarme personne enfermée");
            if (e.type is TypeEnceinte.negative or TypeEnceinte.tunnelSurgelation)
            {
                b.put(SymbolKind.soupapeEquilibrage, xc + 110, yc + 40, label: $"SE{k2}", info: "soupape d'équilibrage chauffée");
                b.put(SymbolKind.resistance, xc + 90, yc + 58, label: $"RSE{k2}", info: "résistance de la soupape d'équilibrage");
                b.put(SymbolKind.rechauffageSol, xc - 96, yc - 92, label: $"RS{k2}", info: "réchauffage de sol");
            }
            var rg = b.put(SymbolKind.regulateur, xc + 40, yc + 56, label: $"Rég {k2}");
            BriqueDx.lier(b, rg, new Ref(sa, 1)); BriqueDx.lier(b, rg, new Ref(sd, 1));
            }
        }
        // Rail de retour humide : de droite à gauche jusqu'à la bouteille
        var tri = retours.Select(id => b.s.item(id)!).OrderByDescending(i => i.x).Select(i => i.id).Append(nRetB).ToList();
        for (int i = 0; i + 1 < tri.Count; i++) b.link(new Ref(tri[i], 0), new Ref(tri[i + 1], 0), PipeRole.aspiration);

        // 4. Salle des machines : cadre, détection d'ammoniac, ventilation, deux arrêts d'urgence
        var xm = (80 + xSalle) / 2; var wm = SymbolKind.salleMachines.half.width;
        b.s.items.Insert(0, new SchemaItem(SymbolKind.salleMachines, xm, 360, label: "Salle des machines", info: "limite de la salle des machines"));
        b.put(SymbolKind.detecteurGaz, xm - 60, 470, label: "DG1", info: "détecteur d'ammoniac : alarme, ventilation additionnelle, mise en sécurité");
        b.put(SymbolKind.extracteur, xm + 60, 470, label: "EXT1", info: "extracteur de ventilation de la salle des machines");
        b.put(SymbolKind.arretUrgence, xm - 140, 250, label: "AU1", info: "arrêt d'urgence (point 1)");
        b.put(SymbolKind.arretUrgence, xm + 140, 250, label: "AU2", info: "arrêt d'urgence (point 2, opposé)");
        foreach (var ps in b.s.items.Where(i => i.kind == SymbolKind.pressostat)) ps.label = "HP";
        foreach (var (hp, ci) in b.s.items.Where(i => i.kind == SymbolKind.pressostat).ToList().Zip(cps)) b.link(new Ref(hp.id, 0), new Ref(ci, 2), PipeRole.signal);
        foreach (var p in b.s.pipes.Where(p => p.role != PipeRole.signal)) { p.puissance = p.role == PipeRole.huile ? 0 : P; p.materiau = "acier"; p.indice = true; }

        c.lignes.Add($"Installation à l'ammoniac, {(pompe ? "noyée par pompes de recirculation" : "noyée par thermosiphon")}{(P > 0 ? $", {Fmt.n(P, 0)} kW" : ", puissance à calculer")} : {nCp} compresseurs en parallèle, séparateur d'huile et pot d'huile (purge à deux vannes dont une à contrepoids, captage), condenseur évaporatif, purgeur d'incondensables, réservoir HP avec double soupape, vanne de niveau, bouteille séparatrice BP");
        c.lignes.Add("Salle des machines : détection d'ammoniac, ventilation, deux arrêts d'urgence ; tuyauteries en acier");
        foreach (var (e, i) in ench.Select((e, i) => (e, i))) c.lignes.Add($"{BriqueDx.nomEnceinte(e, i + 1)} : évaporateur noyé, électrovanne de liquide, vanne de réglage, électrovanne d'aspiration humide{(gazChauds ? ", gaz chauds (électrovanne à ouverture douce) et évacuation des condensats par régulateur de pression de dégivrage" : "")}");
        if (cascade) c.lignes.Add("Cascade : l'ammoniac reste dans la salle des machines et condense le CO2 dans l'échangeur cascade ; le CO2 est pompé vers les évaporateurs ; groupe de maintien de pression à l'arrêt, soupape CO2 côté vapeur, détecteur de CO2");
        c.hypotheses.Add("Compresseurs : technologie à préciser (vis, piston) ; économiseur non dessiné.");
        return (b.s, c);
    }
}
