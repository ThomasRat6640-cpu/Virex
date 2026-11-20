// Brique « groupe de condensation et postes à détente directe » (B5). Règles de dessin : HP en haut, BP en bas ; production à gauche,
// enceintes à droite ; ligne liquide et ligne d'aspiration en deux rails parallèles (liquide au-dessus) ; chaque évaporateur raccordé par le
// dessous en deux chandelles droites (comme une batterie de CTA) ; enceinte dessinée comme un cadre autour de ses évaporateurs.
// Poste DX : vanne, électrovanne, détendeur ; bulbe sur l'aspiration juste après l'évaporateur et égalisation juste après le bulbe
// (Danfoss Fitters Notes DKRCC.PF.000.G1.02, 10-2006, p. 8-9) ; détendeur électronique : filtre mécanique en amont, capteurs de
// température et de pression juste après l'évaporateur (Carel E2V-C, notice +050000342, version 1.14, p. 1).
using static Virex.Core.PidGen.SchemaGenerator;

namespace Virex.Core.Froid;

public static class BriqueDx
{
    const double yHP = 440, yL = 300, yA = 170;
    static readonly PipeRole HP = PipeRole.refoulement, L = PipeRole.liquide, BP = PipeRole.aspiration;

    public static (Schema, PidGen.SchemaGenerator.Comprehension) dessiner(FicheFroid f, string nom, PidGen.SchemaGenerator.Comprehension c)
    {
        var b = new B(new Schema(nom) { kind = SchemaKind.frigorifique, fluide = f.fluide ?? "" });
        var ench = f.enceintes.Count > 0 ? f.enceintes : [new Enceinte()];
        var P = f.kW ?? 0;

        // 1. Production : un ou plusieurs compresseurs en parallèle (centrale : collecteurs d'aspiration et de refoulement, clapet au
        //    refoulement de chaque compresseur, séparateur d'huile et retour d'huile), condenseur, réservoir, filtre déshydrateur et voyant
        var centrale = f.architecture == Architecture.centrale;
        var nCp = Math.Max(1, f.compresseurs ?? (centrale ? 2 : 1));
        if (centrale && f.compresseurs == null) c.hypotheses.Add("Nombre de compresseurs de la centrale non dit : 2 dessinés (à préciser).");
        var cps = new List<UUID>(); var nRef = new List<UUID>(); var nAsp = new List<UUID>();
        for (int i = 0; i < nCp; i++)
        {
            var x = 80 + i * 90;
            var cpi = b.put(SymbolKind.compresseur, x, 230, rot: 90, label: nCp > 1 ? $"CP{i + 1}" : "CP");
            List<Org> refo = [new Org.pique(SymbolKind.pressostat, "haute pression")];
            if (nCp > 1) refo.Add(new Org.o(SymbolKind.clapet));
            refo.Add(new Org.o(SymbolKind.vanne));
            var (ri, _, _) = b.chaine(new Ref(cpi, 1), x, 250, Dir.haut, refo, HP, pas: 44);
            var nr = b.noeud(x, yHP); b.link(ri, new Ref(nr, 0), HP);
            var na = b.noeud(x, yA); b.link(new Ref(na, 0), new Ref(cpi, 0), BP);
            cps.Add(cpi); nRef.Add(nr); nAsp.Add(na);
        }
        for (int i = 0; i + 1 < nCp; i++) { b.link(new Ref(nRef[i], 0), new Ref(nRef[i + 1], 0), HP); b.link(new Ref(nAsp[i + 1], 0), new Ref(nAsp[i], 0), BP); }
        var cp = cps[0];
        double xProd = 80 + (nCp - 1) * 90;
        Ref sortieRef = new(nRef[^1], 0); UUID? nHuile = null;
        if (centrale || nCp > 1)
        {
            var (sh, xs, _) = b.chaine(sortieRef, xProd, yHP, Dir.droite, [new Org.o(SymbolKind.separateurHuile, "Séparateur d'huile")], HP, pas: 70);
            sortieRef = sh;
            // Retour d'huile du séparateur vers l'aspiration des compresseurs (Copeland AE-104, Oil Separators)
            var sep = b.s.items.Last(i => i.kind == SymbolKind.separateurHuile);
            var po = b.port(new Ref(sep.id, 2));
            var (fo, _, _) = b.chaine(new Ref(sep.id, 2), po.x, po.y, Dir.bas, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.voyant)], PipeRole.huile, pas: 40);
            var nh = b.noeud(po.x, yA); b.link(fo, new Ref(nh, 0), PipeRole.huile); nHuile = nh;
            b.link(new Ref(nh, 0), new Ref(nAsp[^1], 0), BP);
            xProd = xs;
        }
        var xCd = xProd + 160;
        var cd = b.put(SymbolKind.condenseur, xCd, yHP - 18, label: (f.condensation == Condensation.evaporatif ? "Condenseur évaporatif" : f.condensation == Condensation.eau ? "Condenseur à eau" : "Condenseur à air") + (f.hpFlottante == true ? " (HP flottante)" : ""));
        b.link(sortieRef, new Ref(cd, 0), HP);
        var p1 = b.port(new Ref(cd, 1));
        var nC = b.noeud(p1.x - 40, p1.y); b.link(new Ref(cd, 1), new Ref(nC, 0), L);
        var (rl, _, _) = b.chaine(new Ref(nC, 0), p1.x - 40, p1.y, Dir.bas, [new Org.o(SymbolKind.reservoirLiquide, "Réservoir")], L, pas: 42);
        var nL0 = b.noeud(p1.x - 40, yL); b.link(rl, new Ref(nL0, 0), L);
        var (lg, xg, _) = b.chaine(new Ref(nL0, 0), p1.x - 40, yL, Dir.droite, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.deshydrateur), new Org.o(SymbolKind.voyant)], L, pas: 44);
        // Aspiration vers les compresseurs (le rail arrive sur le retour d'huile s'il existe, sinon sur le dernier compresseur)
        var nA0 = nHuile ?? nAsp[^1];

        // 2. Postes : un par évaporateur, enceintes de gauche à droite
        var prevL = lg; var xPoste = xg + 120; var aspi = new List<UUID>();
        var regs = new List<(UUID enc, List<UUID> sondes, List<UUID> actionneurs)>();
        int k = 0, nSd = 0, nRd = 0;
        foreach (var e in ench)
        {
            k++;
            var xs = new List<double>();
            for (int j = 0; j < Math.Max(1, e.evaporateurs); j++) { xs.Add(xPoste); xPoste += 130; }   // deux évaporateurs tiennent dans le cadre
            xPoste += 130;   // les cadres des enceintes ne se touchent pas
            var nomE = nomEnceinte(e, k);
            var evaps = new List<UUID>(); var sondesD = new List<UUID>(); var act = new List<UUID>();
            double yEv = 0;
            foreach (var x in xs)
            {
                // Aller : tee sur le rail liquide, électrovanne, détendeur, entrée de l'évaporateur
                var nT = b.noeud(x, yL); b.link(prevL, new Ref(nT, 0), L); prevL = new Ref(nT, 0);
                List<Org> orgs = [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.electrovanne)];
                if (f.detente == Detente.electronique) orgs.AddRange([new Org.o(SymbolKind.filtre, "Filtre"), new Org.o(SymbolKind.detendeurElec)]);
                else orgs.Add(new Org.o(SymbolKind.detendeurThermo));
                var nb0 = b.s.items.Count;
                var (h, _, yFin) = b.chaine(new Ref(nT, 0), x, yL, Dir.haut, orgs, L, pas: 44);
                var det = b.s.items.Skip(nb0).Last(i => i.kind == SymbolKind.detendeurThermo || i.kind == SymbolKind.detendeurElec);
                yEv = yFin + 44 + 30;
                var ev = b.put(e.type == TypeEnceinte.salleTravail ? SymbolKind.evaporateurDoubleFlux : SymbolKind.evaporateurPlafonnier, x + 22, yEv, kW: (e.kW ?? 0) / xs.Count);
                b.link(h, new Ref(ev, 0), PipeRole.liquide);
                evaps.Add(ev);
                // Retour : sortie basse, bulbe ou capteurs juste après l'évaporateur, égalisation juste après le bulbe, vanne, rail d'aspiration
                var xr = x + 44; var yS = yEv - 30;
                var nBulbe = b.noeud(xr, yS - 22); b.link(new Ref(ev, 1), new Ref(nBulbe, 0), BP);
                Ref suite;
                if (det.kind == SymbolKind.detendeurThermo)
                {
                    b.link(new Ref(det.id, 2), new Ref(nBulbe, 0), PipeRole.signal);   // capillaire du bulbe
                    var nEg = b.noeud(xr, yS - 44); b.link(new Ref(nBulbe, 0), new Ref(nEg, 0), BP);
                    var eg = b.link(new Ref(det.id, 3), new Ref(nEg, 0), BP);           // égalisation externe
                    var pe = b.s.pipes.First(p => p.id == eg); pe.label = "Égalisation"; pe.longueur = 1; pe.indice = false;
                    suite = new Ref(nEg, 0);
                }
                else
                {
                    var (cap, _, _) = b.chaine(new Ref(nBulbe, 0), xr, yS - 22, Dir.bas, [new Org.pique(SymbolKind.sonde, "surchauffe"), new Org.pique(SymbolKind.sondePression)], BP, pas: 22);
                    suite = cap; act.Add(det.id);
                }
                var (fv, _, yv) = b.chaine(suite, xr, b.port(suite).y, Dir.bas, [new Org.o(SymbolKind.vanne)], BP, pas: 34);
                var nAs = b.noeud(xr, yA); b.link(fv, new Ref(nAs, 0), BP); aspi.Add(nAs);
                // Sonde de dégivrage dans l'évaporateur ; résistance de dégivrage si le dégivrage est électrique
                var sd = b.put(SymbolKind.sonde, x + 22 - 36, yEv + 6, rot: 90, label: $"SD{++nSd}", info: "sonde de dégivrage"); sondesD.Add(sd);
                if (f.degivrage == Degivrage.electrique) { var rd = b.put(SymbolKind.resistance, x + 22 + 4, yEv + 40, label: $"RD{++nRd}", info: "résistance de dégivrage"); act.Add(rd); }
            }
            // Enceinte : cadre autour des évaporateurs, sonde d'ambiance, accessoires des chambres négatives
            var xc = xs.Average() + 22; var yc = yEv + 34;
            // posée en premier : le cadre est dessiné sous les évaporateurs
            var encIt = new SchemaItem(SymbolKind.enceinte, xc, yc, label: nomE, info: e.kW is double kw ? $"{Fmt.n(kw, 1)} kW" : "puissance à calculer");
            b.s.items.Insert(0, encIt); var enc = encIt.id;
            var sa = b.put(SymbolKind.sonde, xc - 90, yc + 50, rot: 180, label: $"SA{k}", info: "sonde d'ambiance");
            var sondes = new List<UUID> { sa }; sondes.AddRange(sondesD);
            if (e.type == TypeEnceinte.negative)
            {
                b.put(SymbolKind.soupapeEquilibrage, xc + 110, yc + 40, label: $"SE{k}", info: "soupape d'équilibrage chauffée");
                var rs = b.put(SymbolKind.resistance, xc + 90, yc + 58, label: $"RSE{k}", info: "résistance de la soupape d'équilibrage"); act.Add(rs);
                b.put(SymbolKind.rechauffageSol, xc - 96, yc - 92, label: $"RS{k}", info: "réchauffage de sol");   // sous le sol, à gauche des chandelles
            }
            if (e.type == TypeEnceinte.atmosphereControlee)
            {
                // Cellule étanche (Storex, CA storage V1, PDF p. 9) : soupape de surpression, analyse O2 et CO2, générateur d'azote et épurateur
                // de CO2 raccordés (le process n'est pas détaillé)
                var wE = SymbolKind.enceinte.half.width;
                b.put(SymbolKind.soupapeEquilibrage, xc + 110, yc + 40, label: $"SE{k}", info: "soupape de surpression de la cellule étanche");
                var ag = b.put(SymbolKind.analyseurGaz, xc + 90, yc - 50, label: $"AG{k}", info: "analyseur O2 et CO2 de la cellule"); sondes.Add(ag);
                b.put(SymbolKind.equipementProcess, xc + 260, yc + 40, label: "Générateur d'azote", info: "raccordé, sans le détail du process");
                b.put(SymbolKind.equipementProcess, xc + 260, yc - 30, label: "Épurateur de CO2", info: "raccordé, sans le détail du process");
            }
            if (e.type is TypeEnceinte.negative or TypeEnceinte.positive or TypeEnceinte.salleTravail or TypeEnceinte.sas or TypeEnceinte.nonDit or TypeEnceinte.atmosphereControlee)   // pas d'alarme dans un meuble : on n'y entre pas
                b.put(SymbolKind.alarmePersonne, xc - 90, yc - 50, label: $"APE{k}", info: "alarme personne enfermée");
            regs.Add((enc, sondes, act));
        }
        // Rail d'aspiration : du dernier poste vers le compresseur, vanne et pressostat basse pression près du groupe
        for (int i = aspi.Count - 1; i > 0; i--) b.link(new Ref(aspi[i], 0), new Ref(aspi[i - 1], 0), BP);
        var (fa, _, _) = b.chaine(new Ref(aspi[0], 0), b.s.item(aspi[0])!.x, yA, Dir.gauche, [new Org.espace(40), new Org.o(SymbolKind.vanne), new Org.pique(SymbolKind.pressostat, "basse pression")], BP, pas: 44);
        b.link(fa, new Ref(nA0, 0), BP);
        foreach (var (n, ps) in b.s.items.Where(i => i.kind == SymbolKind.pressostat).Select((p, i) => (i, p))) ps.label = ps.info.Contains("haute") ? "HP" : "BP";   // numérotés ensuite s'il y en a plusieurs
        // Pump-down demandé : le pressostat BP arrête le compresseur
        if (f.pumpDown == true)
        {
            var bp = b.s.items.First(i => i.kind == SymbolKind.pressostat && i.label == "BP");
            b.link(new Ref(bp.id, 0), new Ref(cp, 2), PipeRole.signal, bend: b.s.item(bp.id)!.x);
        }
        // Sécurité haute pression : chaque pressostat HP coupe son compresseur
        foreach (var (hp, ci) in b.s.items.Where(i => i.kind == SymbolKind.pressostat && i.label == "HP").ToList().Zip(cps)) b.link(new Ref(hp.id, 0), new Ref(ci, 2), PipeRole.signal);
        // Régulateur de chaque enceinte : sondes et actionneurs
        foreach (var (enc, sondes, act) in regs)
        {
            var e = b.s.item(enc)!;
            var rg = b.put(SymbolKind.regulateur, e.x + 40, e.y + 56, label: $"Rég {regs.FindIndex(r => r.enc == enc) + 1}");
            foreach (var so in sondes) lier(b, rg, new Ref(so, 1));
            foreach (var a in act) lier(b, rg, new Ref(a, b.s.item(a)!.kind == SymbolKind.resistance ? 0 : 2));
        }
        foreach (var p in b.s.pipes.Where(p => p.role != PipeRole.signal)) { p.puissance = p.role == PipeRole.huile ? 0 : P; p.indice = true; p.materiau = f.Fluide?.Famille == Famille.NH3 ? "acier" : "cuivre"; }

        // Compréhension
        c.lignes.Add(centrale || nCp > 1
            ? $"{(centrale ? "Centrale" : "Groupe")} à {nCp} compresseurs en parallèle{(P > 0 ? $", {Fmt.n(P, 1)} kW" : ", puissance à calculer")} : collecteurs d'aspiration et de refoulement, clapet et pressostat HP par compresseur, séparateur d'huile avec retour d'huile, condenseur{(f.hpFlottante == true ? " (HP flottante)" : "")}, réservoir, filtre déshydrateur et voyant{(f.bpFlottante == true ? " ; BP flottante" : "")}"
            : $"Groupe de condensation à détente directe{(P > 0 ? $", {Fmt.n(P, 1)} kW" : ", puissance à calculer")} : compresseur, pressostats HP et BP, condenseur, réservoir, filtre déshydrateur et voyant");
        foreach (var (e, i) in ench.Select((e, i) => (e, i)))
            c.lignes.Add($"{nomEnceinte(e, i + 1)} : {Math.Max(1, e.evaporateurs)} évaporateur{(e.evaporateurs > 1 ? "s" : "")}, électrovanne, {(f.detente == Detente.electronique ? "détendeur électronique (filtre en amont, capteurs en sortie)" : "détendeur thermostatique (bulbe et égalisation après l'évaporateur)")}{(f.degivrage == Degivrage.electrique ? ", dégivrage électrique" : f.degivrage == Degivrage.naturel ? ", dégivrage naturel" : "")}{(e.type == TypeEnceinte.negative ? ", soupape d'équilibrage chauffée, réchauffage de sol" : "")}");
        if (ench.Any(e => e.type == TypeEnceinte.tunnelRefroidissement)) c.hypotheses.Add("Tunnel de refroidissement : un évaporateur par zone ; montage proposé, à valider (variante en froid indirect possible). Convoyeur non dessiné.");
        if (ench.Any(e => e.type == TypeEnceinte.atmosphereControlee)) c.lignes.Add("Atmosphère contrôlée : cellule étanche, soupape de surpression, analyseur O2 et CO2, générateur d'azote et épurateur de CO2 raccordés (process non détaillé)");
        if (f.pumpDown == true) c.lignes.Add("Pump-down : électrovanne liquide et pressostat BP qui arrête le compresseur");
        if (f.detente == Detente.nonDit) c.hypotheses.Add("Détente non dite : détendeur thermostatique dessiné (à confirmer).");
        if (f.degivrage == Degivrage.nonDit) c.hypotheses.Add("Dégivrage non dit : à préciser (naturel, électrique, gaz chauds).");
        return (b.s, c);
    }

    /// Liaison de régulation : le port du régulateur et le coude qui traversent le moins de tuyaux et de symboles.
    internal static void lier(B b, UUID rg, Ref cible)
    {
        var segs = b.s.pipes.SelectMany(p => { var r = SchemaGeo.route(b.s, p); return Enumerable.Range(0, Math.Max(0, r.Count - 1)).Select(k => (r[k], r[k + 1])); }).ToList();
        int gene(List<CGPoint> pts)
        {
            int g = 0;
            for (int k = 0; k + 1 < pts.Count; k++)
            {
                var (u, v) = (pts[k], pts[k + 1]); bool h = Math.Abs(u.y - v.y) < 0.5;
                foreach (var (a, z) in segs)
                {
                    bool wh = Math.Abs(a.y - z.y) < 0.5;
                    if (h && !wh && a.x > Math.Min(u.x, v.x) + 1 && a.x < Math.Max(u.x, v.x) - 1 && u.y > Math.Min(a.y, z.y) + 1 && u.y < Math.Max(a.y, z.y) - 1) g += 1;
                    if (!h && wh && a.y > Math.Min(u.y, v.y) + 1 && a.y < Math.Max(u.y, v.y) - 1 && u.x > Math.Min(a.x, z.x) + 1 && u.x < Math.Max(a.x, z.x) - 1) g += 1;
                    if (h && wh && Math.Abs(u.y - a.y) < 2 && Math.Min(Math.Max(u.x, v.x), Math.Max(a.x, z.x)) - Math.Max(Math.Min(u.x, v.x), Math.Min(a.x, z.x)) > 4) g += 10;
                    if (!h && !wh && Math.Abs(u.x - a.x) < 2 && Math.Min(Math.Max(u.y, v.y), Math.Max(a.y, z.y)) - Math.Max(Math.Min(u.y, v.y), Math.Min(a.y, z.y)) > 4) g += 10;
                }
                foreach (var o in b.s.items.Where(o => o.kind != SymbolKind.noeud && o.kind != SymbolKind.enceinte && o.kind != SymbolKind.salleMachines && o.id != rg && o.id != cible.id))
                {
                    var e = SchemaGeo.extent(o);
                    bool coupe = h ? u.y > o.y - e.height + 2 && u.y < o.y + e.height - 2 && Math.Max(u.x, v.x) > o.x - e.width + 2 && Math.Min(u.x, v.x) < o.x + e.width - 2
                                   : u.x > o.x - e.width + 2 && u.x < o.x + e.width - 2 && Math.Max(u.y, v.y) > o.y - e.height + 2 && Math.Min(u.y, v.y) < o.y + e.height - 2;
                    if (coupe) g += 10;
                }
            }
            return g;
        }
        var pz = b.port(cible); (int port, double? bend, int g) best = (1, null, int.MaxValue);
        foreach (var pr in new[] { 0, 1, 2, 3 })
        {
            var pa = b.port(new Ref(rg, pr));
            foreach (var bend in new double?[] { null, pa.x, pz.x, pa.x + 30, pa.x - 30, pz.x + 30, pz.x - 30 })
            {
                var pts = Math.Abs(pa.x - pz.x) < 1 || Math.Abs(pa.y - pz.y) < 1 ? new List<CGPoint> { pa, pz } : new List<CGPoint> { pa, new(bend ?? (pa.x + pz.x) / 2, pa.y), new(bend ?? (pa.x + pz.x) / 2, pz.y), pz };
                var g = gene(pts); if (g < best.g) best = (pr, bend, g);
            }
        }
        b.link(new Ref(rg, best.port), cible, PipeRole.signal, bend: best.bend);
    }

    internal static string nomEnceinte(Enceinte e, int k)
    {
        var ty = e.type switch { TypeEnceinte.positive => "Chambre positive", TypeEnceinte.negative => "Chambre négative", TypeEnceinte.meublePositif => $"Meuble positif {k}", TypeEnceinte.meubleNegatif => $"Meuble négatif {k}", TypeEnceinte.sas => "Sas", TypeEnceinte.salleTravail => "Salle de travail", TypeEnceinte.atmosphereControlee => "Atmosphère contrôlée", TypeEnceinte.tunnelRefroidissement => "Tunnel de refroidissement", TypeEnceinte.tunnelSurgelation => "Tunnel de surgélation", _ => "Chambre froide" };
        return e.temperature is double tc ? $"{ty} {(tc > 0 ? "+" : "")}{Fmt.n(tc, 0)} °C" : ty;
    }
}
