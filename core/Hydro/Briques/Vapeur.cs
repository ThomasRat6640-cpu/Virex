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

        // 4. Retour des condensats : collecteur de condensats en haut, vers la bâche (gravité ou relevage)
        var yK = p1.y + 110;
        var nK0 = b.noeud(-90, yK);
        var nPur = b.noeud(xpur + 30, yK); b.link(fpur, new Ref(nPur, 0), K);
        List<UUID> colK = [nPur];

        // 5. Consommateurs : un poste par départ, sur les piquages du collecteur (4 au plus)
        var conso = circuits.Count == 0 ? [new Circuit { nom = "Échangeur vapeur/eau", emetteur = "echangeur", nombre = 1 }] : circuits.Take(4).ToList();
        if (circuits.Count > 4) c.questions.Add($"{circuits.Count} départs vapeur demandés : 4 sont dessinés sur le collecteur.");
        int j = 0;
        foreach (var ci in conso)
        {
            j++;
            // Chaque poste a sa colonne : montée courte, puis à droite jusqu'à sa colonne (hauteurs décroissantes : aucun croisement)
            var pk0 = b.port(new Ref(col, j));
            var yh = pk0.y + 110 - 18 * j; var xj = xc + 40 + j * 230;
            var na = b.noeud(pk0.x, yh); b.link(new Ref(col, j), new Ref(na, 0), V);
            var nb = b.noeud(xj, yh); b.link(new Ref(na, 0), new Ref(nb, 0), V);
            var pk = b.port(new Ref(nb, 0));
            var (fd, _, yd) = b.chaine(new Ref(nb, 0), pk.x, pk.y, Dir.haut,
                [new Org.espace(20), new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.filtre), new Org.o(SymbolKind.detendeurVapeur, $"DV{j}"), soupape("aval détente"), new Org.o(SymbolKind.vanne2VMot, $"V2V vap {j}")], V, pas: 40);
            var nomC = ci.nom.Trim() == "" ? $"Échangeur {j}" : (ci.nom.Trim().Length > 22 ? ci.nom.Trim()[..22] : ci.nom.Trim());
            var ex = b.put(SymbolKind.echangeur, pk.x + 70, yd + 90, label: nomC, info: "vapeur/eau", kW: 0);
            b.link(fd, new Ref(ex, 0), V);
            // Condensats : descente sous l'échangeur jusqu'au collecteur de condensats
            var p1e = b.port(new Ref(ex, 1));
            var (fk, _, _) = b.chaine(new Ref(ex, 1), p1e.x + 10, p1e.y, Dir.bas, [new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.purgeurVapeur), new Org.o(SymbolKind.vanne)], K, pas: 34);
            var nk = b.noeud(p1e.x + 10, yK); b.link(fk, new Ref(nk, 0), K);
            colK.Add(nk);
            // Secondaire : vers le circuit d'eau (process ou chauffage), avec sa sonde de départ
            var p2 = b.port(new Ref(ex, 2)); var p3 = b.port(new Ref(ex, 3));
            // Secondaire : partie séparée par l'échangeur → sa soupape et son vase (De Dietrich MCA p. 28 §6.7)
            b.chaine(new Ref(ex, 2), p2.x, p2.y, Dir.droite, [soupape("3 bar"), new Org.pique(SymbolKind.sonde), new Org.o(SymbolKind.vanne, $"Vers {nomC}".Length > 24 ? "Vers le circuit" : $"Vers {nomC}")], PipeRole.aller, pas: 40);
            var n3 = b.noeud(p3.x + 20, p3.y); b.link(new Ref(ex, 3), new Ref(n3, 0), PipeRole.retour);
            b.chaine(new Ref(n3, 0), p3.x + 20, p3.y, Dir.bas, [new Org.pique(SymbolKind.vase, volumeVase(0, 0)), new Org.o(SymbolKind.vanne, "Retour circuit")], PipeRole.retour, pas: 40);
        }
        foreach (var v in b.s.items.Where(i => i.label.StartsWith("V2V vap"))) v.info = "régulation de la température secondaire";
        foreach (var d in b.s.items.Where(i => i.kind == SymbolKind.detendeurVapeur)) d.info = "réglage aval à préciser";
        // Collecteur de condensats : les piquages se suivent de droite à gauche jusqu'à la bâche
        var suite = colK.Select(id => b.s.item(id)!).OrderByDescending(i => i.x).Select(i => i.id).Append(nK0).ToList();
        for (int i = 0; i + 1 < suite.Count; i++) b.link(new Ref(suite[i], 0), new Ref(suite[i + 1], 0), K);
        var relevage = f.condensats == Condensats.relevage;
        if (relevage)
        {
            var (fr, _, _) = b.chaine(new Ref(nK0, 0), -90, yK, Dir.bas, [new Org.espace(10), new Org.o(SymbolKind.vanne), new Org.o(SymbolKind.pompeRelevage, "PR"), new Org.o(SymbolKind.clapet), new Org.o(SymbolKind.vanne)], K, pas: 44);
            b.link(fr, new Ref(bache, 0), K);
        }
        else b.link(new Ref(nK0, 0), new Ref(bache, 0), K);
        if (f.condensats == Condensats.nonDit) c.questions.Add("Retour des condensats non dit : dessiné par gravité ; une pompe de relevage est nécessaire si la bâche est plus haute ou la contre-pression trop forte (R19 p. 1).");
        c.questions.Add("Circuits secondaires des échangeurs : soupape et vase dessinés à la sortie ; le reste du circuit d'eau est à compléter.");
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
