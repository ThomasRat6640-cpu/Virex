// Briques vapeur et condensats : bâche alimentaire, pompe alimentaire avec clapet, chaudière vapeur et sa soupape, collecteur vapeur avec
// poste de purge (pot de purge et purgeur), poste de détente (vannes, filtre, détendeur, soupape aval), échangeur vapeur/eau avec purgeur,
// retour des condensats à la bâche, par gravité ou par pompe de relevage (R18, R19, R20).
using static Virex.Core.PidGen;
using static Virex.Core.PidGen.SchemaGenerator;

namespace Virex.Core.Hydro;

public static partial class Briques
{
    public static (Schema, Comprehension) vapeur(Fiche f, List<Generateur> chaudieres, List<Circuit> circuits, string nom, Comprehension c)
    {
        var b = new B(new Schema(nom));
        b.s.temperature = 90;
        var V = PipeRole.vapeur; var K = PipeRole.condensats;
        var g = chaudieres[0];
        if (chaudieres.Count > 1) c.questions.Add($"{chaudieres.Count} chaudières vapeur demandées : une est dessinée, les autres se raccordent au même collecteur.");
        var pression = f.pressionVapeurBar > 0 ? $"{Fmt.n(f.pressionVapeurBar, 1)} bar" : "pression à préciser";

        // 1. Bâche alimentaire et appoint d'eau traitée
        var bache = b.put(SymbolKind.bache, -60, 150, label: "Bâche alimentaire", info: "évent à l'air libre");
        // Appoint par le dessus de la bâche, en vertical
        var ap = b.put(SymbolKind.eauFroide, -60, 330, rot: 270, label: "Appoint eau traitée");
        var (fa, _, _) = b.chaine(new Ref(ap, 0), -60, 310, Dir.bas, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.compteurEau), new Org.o(SymbolKind.vanne)], PipeRole.ef, pas: 32);
        b.link(fa, new Ref(bache, 2), PipeRole.ef);

        // 2. Pompe alimentaire avec son clapet, puis la chaudière vapeur
        var ch = b.put(SymbolKind.chaudiereVapeur, 100, 300, rot: 90, label: "Chaudière vapeur" + (g.kW > 0 ? $" {Fmt.n(g.kW, 0)} kW" : ""), kW: g.kW, info: pression);
        var (fp, _, _) = b.chaine(new Ref(bache, 1), -36, 130, Dir.droite, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.filtre), new Org.o(SymbolKind.pompe, "P alim"), new Org.o(SymbolKind.clapet), new Org.o(SymbolKind.vanne)], K, pas: 34);
        b.link(fp, new Ref(ch, 0), K);

        // 3. Départ vapeur : soupape avant toute vanne, vanne, manomètre, collecteur
        var p1 = b.port(new Ref(ch, 1));
        var (fv, xv, _) = b.chaine(new Ref(ch, 1), p1.x, p1.y, Dir.droite, [soupape(f.pressionVapeurBar > 0 ? $"tarage > {pression}" : "tarage"), new Org.o(SymbolKind.vanne), new Org.pique(SymbolKind.manometre)], V, pas: 40);
        var xc = xv + 90;
        var col = b.put(SymbolKind.nourrice, xc, p1.y, label: "Collecteur vapeur");
        b.link(fv, new Ref(col, 0), V);
        // Poste de purge en bout de collecteur (R20 p. 1-2) : pot de purge, vanne, filtre, purgeur, vanne
        var pot = b.put(SymbolKind.potPurge, xc + 80, p1.y - 22, label: "Pot de purge");
        b.link(new Ref(col, 5), new Ref(pot, 0), V);
        var pp = b.port(new Ref(pot, 1));
        var (fpur, xpur, _) = b.chaine(new Ref(pot, 1), pp.x, pp.y, Dir.droite, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.filtre), new Org.o(SymbolKind.purgeurVapeur), new Org.o(SymbolKind.vanne)], K, pas: 36);
        var vd = b.put(SymbolKind.vanneNF, xc + 80, p1.y - 64, rot: 270, label: "Purge pot"); b.link(new Ref(pot, 2), new Ref(vd, 0), K);

        // 4. Consommateurs : piquages par le dessus du collecteur, montée puis conduite vers la colonne du poste, descente droite
        //    (vanne, filtre, détendeur, soupape aval, vanne 2 voies) jusqu'à l'entrée haute de l'échangeur ; condensats par le bas (R18).
        var conso = circuits.Count == 0 ? [new Circuit { nom = "Échangeur vapeur/eau", emetteur = "echangeur", nombre = 1 }] : circuits.Take(4).ToList();
        if (circuits.Count > 4) c.questions.Add($"{circuits.Count} départs vapeur demandés : 4 sont dessinés sur le collecteur.");
        int m = conso.Count;
        // Le piquage le plus à gauche dessert le poste le plus loin, par la conduite la plus haute : aucun croisement
        double yH(int j) => p1.y + 140 + 30 * (j - 1);
        var ey = yH(1) - 440;                         // tous les échangeurs à la même hauteur, l'utilisation sous les conduites vapeur
        var yK = Math.Min(ey - 18 - 150, 60);         // collecteur de condensats, sous tout le reste
        var nK0 = b.noeud(-120, yK);   // remonte à gauche de la bâche, puis entre par le dessus
        var nPur = b.noeud(b.port(fpur).x, yK); b.link(fpur, new Ref(nPur, 0), K);
        List<UUID> colK = [nPur];
        int j = 0;
        foreach (var ci in conso)
        {
            j++;
            var pj = m - j + 1;
            var pk0 = b.port(new Ref(col, pj));
            var xj = xc + 320 + (j - 1) * 580;
            var na = b.noeud(pk0.x, yH(j)); b.link(new Ref(col, pj), new Ref(na, 0), V);
            var nb = b.noeud(xj, yH(j)); b.link(new Ref(na, 0), new Ref(nb, 0), V);
            var nbC = b.s.items.Count;
            var (fd, _, _) = b.chaine(new Ref(nb, 0), xj, yH(j), Dir.bas,
                [new Org.espace(yH(j) - yH(1) + 182), new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.filtre), new Org.o(SymbolKind.detendeurVapeur, $"DV{j}"), soupape("aval détente"), new Org.o(SymbolKind.vanne2VMot, $"V2V vap {j}")], V, pas: 40);
            // Soupape aval tournée vers l'extérieur (à gauche) : le côté droit reste libre pour la régulation de la vanne 2 voies
            foreach (var it in b.s.items.Skip(nbC).Where(i => i.kind == SymbolKind.soupape)) { it.x = xj - (it.x - xj); it.rotation = 90; }
            var nE = b.noeud(xj, ey + 18); b.link(fd, new Ref(nE, 0), V);
            var nomC = ci.nom.Trim() == "" ? $"Échangeur {j}" : (ci.nom.Trim().Length > 22 ? ci.nom.Trim()[..22] : ci.nom.Trim());
            var ex = b.put(SymbolKind.echangeur, xj + 22, ey, label: nomC, info: "vapeur/eau", kW: 0);
            b.link(new Ref(nE, 0), new Ref(ex, 0), V);
            // Condensats : sortie basse, purgeur en point bas, descente jusqu'au collecteur de condensats
            var (fk, _, _) = b.chaine(new Ref(ex, 1), xj, ey - 18, Dir.bas, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.purgeurVapeur), new Org.o(SymbolKind.vanne)], K, pas: 34);
            var nk = b.noeud(xj, yK); b.link(fk, new Ref(nk, 0), K);
            colK.Add(nk);
            // Secondaire (eau) : boucle fermée (doctrine Thomas) — soupape et sonde à la sortie, pompe et clapet, l'utilisation, retour avec
            // vase jusqu'à l'échangeur (partie séparée par l'échangeur : sa soupape et son vase, De Dietrich MCA p. 28 §6.7)
            // Le circuit d'eau monte en chandelle droite jusqu'à l'utilisation, avec tous ses organes dessus ; le retour redescend à côté
            var p2 = b.port(new Ref(ex, 2));
            var xu = p2.x + 110;   // place pour le bloc de régulation entre la vanne 2 voies vapeur et la sonde
            var nU = b.noeud(xu, p2.y); b.link(new Ref(ex, 2), new Ref(nU, 0), PipeRole.aller);
            var nb0 = b.s.items.Count;
            var (fs, _, yS) = b.chaine(new Ref(nU, 0), xu, p2.y, Dir.haut, [soupape("3 bar"), new Org.pique(SymbolKind.sonde), new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.pompe, $"P sec {j}"), new Org.o(SymbolKind.clapet), new Org.o(SymbolKind.vanne)], PipeRole.aller, pas: 40);
            // Sonde tournée vers le poste de détente (côté de sa vanne 2 voies) : la régulation ne traverse pas la colonne d'eau
            foreach (var it in b.s.items.Skip(nb0).Where(i => i.kind == SymbolKind.sonde)) { it.x = xu - (it.x - xu); it.rotation = 90; }
            var xb = xu + 22; var yb = yS + 40 + 30;
            var ut = b.put(SymbolKind.batterieChaude, xb, yb, label: $"Process {j}", kW: ci.kW, dT: 20, info: ci.kW > 0 ? $"{Fmt.n(ci.kW, 0)} kW" : "puissance à calculer");
            b.link(fs, new Ref(ut, 0), PipeRole.aller);
            var (fr2, _, _) = b.chaine(new Ref(ut, 1), xb + 22, yb - 30, Dir.bas, [new Org.o(SymbolKind.vanne), new Org.pique(SymbolKind.vase, volumeVase(0, 0))], PipeRole.retour, pas: 40);
            var nRt = b.noeud(xb + 22, ey - 18); b.link(fr2, new Ref(nRt, 0), PipeRole.retour);
            var (fr3, _, _) = b.chaine(new Ref(nRt, 0), xb + 22, ey - 18, Dir.gauche, [new Org.espace(10), new Org.o(SymbolKind.vanne)], PipeRole.retour, pas: 30);
            b.link(fr3, new Ref(ex, 3), PipeRole.retour);
        }
        foreach (var v in b.s.items.Where(i => i.label.StartsWith("V2V vap"))) v.info = "régulation de la température secondaire";
        foreach (var d in b.s.items.Where(i => i.kind == SymbolKind.detendeurVapeur)) d.info = "réglage aval à préciser";
        // Collecteur de condensats : les piquages se suivent de droite à gauche jusqu'à la bâche
        // (la pompe de relevage est posée sur le collecteur, en ligne, avant la remontée verticale vers la bâche)
        var nK1 = b.noeud(260, yK);
        var suite = colK.Select(id => b.s.item(id)!).OrderByDescending(i => i.x).Select(i => i.id).Append(nK1).ToList();
        for (int i = 0; i + 1 < suite.Count; i++) b.link(new Ref(suite[i], 0), new Ref(suite[i + 1], 0), K);
        var relevage = f.condensats == Condensats.relevage;
        if (relevage)
        {
            var (fr, _, _) = b.chaine(new Ref(nK1, 0), 260, yK, Dir.gauche, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.pompeRelevage, "PR"), new Org.o(SymbolKind.clapet), new Org.o(SymbolKind.vanne)], K, pas: 44);
            b.link(fr, new Ref(nK0, 0), K);
        }
        else b.link(new Ref(nK1, 0), new Ref(nK0, 0), K);
        // Les condensats entrent par le dessus de la bâche (tube de dispersion sous le niveau d'eau) ; la pompe alimentaire aspire en bas
        // (Spirax Sarco, Learn about steam, « The feedtank and feedwater conditioning » : Condensate return, Feedpump take-off)
        var pB = b.port(new Ref(bache, 0));
        var nKh = b.noeud(-120, pB.y + 40); b.link(new Ref(nK0, 0), new Ref(nKh, 0), K);
        var nKd = b.noeud(pB.x, pB.y + 40); b.link(new Ref(nKh, 0), new Ref(nKd, 0), K);
        b.link(new Ref(nKd, 0), new Ref(bache, 0), K);
        if (f.condensats == Condensats.nonDit) c.questions.Add("Retour des condensats non dit : dessiné par gravité ; une pompe de relevage est nécessaire si la bâche est plus haute ou la contre-pression trop forte (R19 p. 1).");
        SchemaGenerator.cablerRegulation(b, x: xc + 330, y: p1.y - 170);
        finirPompes(b);
        foreach (var p in b.s.pipes.Where(p => p.role == V || p.role == K)) { p.materiau = "acier"; p.dn = "à calculer"; }

        c.lignes.Add($"Production : chaudière vapeur{(g.kW > 0 ? $" {Fmt.n(g.kW, 0)} kW" : "")}, {pression}, alimentée depuis la bâche par une pompe et son clapet");
        c.lignes.Add("Collecteur vapeur avec poste de purge (pot de purge, purgeur)");
        foreach (var ci in conso) c.lignes.Add($"Poste « {(ci.nom.Trim() == "" ? "échangeur" : ci.nom.Trim())} » : vanne, filtre, détendeur, soupape aval, vanne 2 voies de régulation, échangeur vapeur/eau, purgeur");
        c.lignes.Add(relevage ? "Condensats relevés par pompe vers la bâche" : "Condensats par gravité vers la bâche");
        c.hypotheses.Add("Diamètres vapeur et condensats : à calculer avec le débit de vapeur et la pression (non calculés par le moteur hydraulique).");
        return (b.s, c);
    }
}
